using System.Security.Cryptography;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Infrastructure.Crypto;
using KyfRev.Infrastructure.Vault.Files;

namespace KyfRev.Conversion;

/// <summary>
/// La conversion des coffres pour l'application (<see cref="IVaultConversion"/>), par <see cref="VaultConversion"/> : chiffrer
/// un coffre en clair en deux temps (préparer, puis écrire), déchiffrer un coffre chiffré, renouveler ses clés, toujours vers
/// un nouveau dossier. Chaque conversion note son dossier temporaire sur ce poste dès sa création (rangée 61) ; quand elle
/// rend la main, réussie, refusée ou sur une erreur imprévue, elle regarde s'il reste : parti, il est oublié ; resté, ou
/// injoignable, la note est gardée pour le lancement suivant.
/// </summary>
/// <param name="parameters">
/// Les réglages de la dérivation du mot de passe ; chaque préparation tire son propre sel. Rien : Argon2id, calibré sur ce
/// poste à chaque préparation.
/// </param>
/// <param name="notes">
/// Ce que ce poste retient des dossiers temporaires ; rien : rien n'est noté. La note s'écrit sur le fil de la conversion,
/// jamais sur celui de l'interface, qui peut l'attendre.
/// </param>
public sealed class VaultConversions(PasswordParameters? parameters = null, IConversionNotes? notes = null) : IVaultConversion
{
    /// <summary>Prépare le chiffrement du coffre en clair <paramref name="source"/> (<see cref="VaultConversion.Prepare"/>).</summary>
    /// <exception cref="VaultCryptoException">Ce n'est pas un coffre en clair, il ne se lit pas, ou le mot de passe est trop court : rien n'est préparé.</exception>
    public EncryptionDraft PrepareEncryption(string source, string password)
    {
        EncryptionPreparation prepared;
        try
        {
            prepared = VaultConversion.Prepare(source, password, Parameters());
        }
        catch (Exception exception) when (exception is not VaultCryptoException && VaultConversion.IsRefusal(exception))
        {
            // Le coffre ne se lit plus (un disque retiré, un dossier interdit) : un refus, pas une panne de l'application.
            throw new VaultCryptoException($"Le coffre ne se lit pas ({exception.Message}) : rien n'a été préparé.", exception);
        }
        return prepared.Plan ?? throw new VaultCryptoException(prepared.Refusal);
    }

    /// <inheritdoc/>
    public string FreeDestination(string parent, string name) => VaultConversion.FreeDestination(parent, name);

    /// <summary>Chiffre le coffre préparé dans le nouveau dossier <paramref name="destination"/>.</summary>
    /// <param name="draft">Le chiffrement préparé par <see cref="PrepareEncryption"/>.</param>
    /// <param name="destination">Un nouveau dossier.</param>
    /// <param name="progress">Les fichiers écrits, puis relus ; rien : rien n'est dit.</param>
    /// <param name="sessionEnd">La fin de la session Windows : la conversion s'arrête et efface ce qu'elle a écrit.</param>
    /// <exception cref="ArgumentException">Le chiffrement n'a pas été préparé par cette conversion.</exception>
    public ConversionReport Encrypt(EncryptionDraft draft, string destination, IProgress<ConversionProgress>? progress = null, CancellationToken sessionEnd = default)
    {
        ArgumentNullException.ThrowIfNull(draft);
        if (draft is not EncryptionPlan plan)
        {
            throw new ArgumentException("Ce chiffrement n'a pas été préparé par cette conversion.", nameof(draft));
        }
        return Noted(ConversionKind.Encryption, destination, created => VaultConversion.Encrypt(plan, destination, progress, sessionEnd: sessionEnd, created: created));
    }

    /// <inheritdoc/>
    public ConversionReport Decrypt(string source, string destination, VaultSecret secret, IProgress<ConversionProgress>? progress = null, CancellationToken sessionEnd = default)
    {
        ArgumentNullException.ThrowIfNull(secret);
        return Noted(ConversionKind.Decryption, destination, created => VaultConversion.Decrypt(source, destination, secret.Text, progress: progress, isRecoveryKey: secret.IsRecoveryKey, sessionEnd: sessionEnd, created: created));
    }

    /// <inheritdoc/>
    public EncryptionDraft PrepareRenewal(string source, VaultSecret current, string password)
    {
        ArgumentNullException.ThrowIfNull(current);
        var prepared = VaultConversion.PrepareRenewal(source, current.Text, current.IsRecoveryKey, password, Parameters());
        return prepared.Plan ?? throw new VaultCryptoException(prepared.Refusal);
    }

    /// <inheritdoc/>
    public ConversionReport Renew(EncryptionDraft draft, VaultSecret current, string destination, IProgress<ConversionProgress>? progress = null, CancellationToken sessionEnd = default)
    {
        ArgumentNullException.ThrowIfNull(current);
        if (draft is not EncryptionPlan plan)
        {
            throw new ArgumentException("Ce renouvellement n'a pas été préparé par cette conversion.", nameof(draft));
        }
        return Noted(ConversionKind.Renewal, destination, created => VaultConversion.Renew(plan, current.Text, current.IsRecoveryKey, destination, progress, sessionEnd: sessionEnd, created: created));
    }

    /// <inheritdoc/>
    public ConversionReport Swap(string source, string renewed)
    {
        var (retired, refusal) = VaultConversion.Swap(source, renewed);
        return retired is null
            ? ConversionReport.Refused(refusal ?? string.Empty, renewed)
            : new ConversionReport(true, $"L'ancien coffre est maintenant « {retired} ».", retired);
    }

    private static ConversionReport Report(ConversionResult result, string destination) =>
        new(result.Succeeded, result.Message, destination, result.Files) { LeftBehind = result.LeftBehind };

    /// <summary>
    /// La conversion <paramref name="convert"/>, son dossier temporaire noté dès sa création, puis réglé quand elle rend la
    /// main, même sur une erreur imprévue (<see cref="Settle"/>). Le rapport dit que le lancement suivant le signalera
    /// seulement s'il est resté et que la note est écrite. Une note qui échoue n'arrête pas la conversion : elle n'est pas
    /// écrite, le journal le dit, et le dossier se règle par le chemin que la conversion a donné.
    /// </summary>
    private ConversionReport Noted(ConversionKind kind, string destination, Func<Action<string>?, ConversionResult> convert)
    {
        if (notes is null)
        {
            return Report(convert(null), destination);
        }
        string? folder = null;
        var written = false;
        bool stayed;
        ConversionResult result;
        try
        {
            result = convert(created =>
            {
                folder = created;
                try
                {
                    // Le chemin réel, liens résolus : le retrait vérifiera que le chemin noté mène toujours à ce dossier.
                    var real = DiskStorage.Instance.RealPath(created);
                    var beside = Path.Combine(Path.GetDirectoryName(real)!, Path.GetFileName(Path.GetFullPath(destination)));
                    // Son identifiant, pour qu'un autre dossier qui prendrait ce nom ne soit jamais pris pour lui.
                    var identity = OperatingSystem.IsWindows() ? HeldFolders.TryIdentity(real) : null;
                    written = notes.Note(real, beside, kind, identity);
                    folder = real;
                }
                catch (Exception exception) when (exception is not OutOfMemoryException)
                {
                    // La note n'est qu'un signalement à venir : la conversion se fait sans elle. Le type de l'erreur, jamais son
                    // message, qui dirait le chemin.
                    written = false;
                    notes.Unnoted($"pas noté, erreur {exception.GetType().Name}");
                }
            });
        }
        finally
        {
            stayed = folder is not null && Settle(notes, folder);
        }
        return Report(result, destination) with { NotedForNextLaunch = stayed && written };
    }

    /// <summary>
    /// Règle la note du dossier <paramref name="folder"/>, une fois la conversion finie : parti, son dossier parent répondant,
    /// il est oublié ; resté, la note est gardée ; le disque ne répond pas (une clé débranchée), rien n'est sûr et la note est
    /// gardée sans rien dire. Vrai s'il est resté.
    /// </summary>
    private static bool Settle(IConversionNotes notes, string folder)
    {
        var presence = Presences.Of(folder);
        if (presence == Presence.Gone)
        {
            notes.Forget(folder);
        }
        return presence == Presence.Here;
    }

    /// <summary>Les réglages d'une préparation : ceux donnés, avec un sel neuf ; à défaut, ceux que ce poste calibre.</summary>
    private PasswordParameters Parameters() =>
        parameters is null
            ? PasswordKeys.Calibrated()
            : parameters with { Salt = new ImmutableBytes(RandomNumberGenerator.GetBytes(PasswordKeys.SaltBytes)) };
}
