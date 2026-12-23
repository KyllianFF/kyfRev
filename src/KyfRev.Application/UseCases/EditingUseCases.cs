using System.Text;
using KyfRev.Application.Model;

namespace KyfRev.Application.UseCases;

/// <summary>
/// Édition : enregistrement du corps (l'en-tête est conservé) avec détection des conflits,
/// versions et images. Rien n'est jamais perdu : en cas de conflit, rien n'est écrit et le
/// contenu du disque est rendu pour comparer.
/// </summary>
public sealed class EditingUseCases(VaultHost host, TimeProvider time)
{
    private static readonly string[] ImageExtensions = ["png", "jpg", "jpeg", "gif", "webp", "avif", "bmp", "svg"];

    /// <summary>Enregistre le corps de la fiche, sauf si elle a changé sur le disque depuis sa lecture.</summary>
    /// <param name="id">Identifiant de la fiche.</param>
    /// <param name="body">Nouveau corps.</param>
    /// <param name="fingerprint">Empreinte du contenu chargé.</param>
    /// <param name="session">Session d'édition : l'ancien contenu est gardé en version une fois par session.</param>
    [ZeroXCommand("enregistrer_fiche")]
    public Outcome<SaveResult> Save(string id, string body, string fingerprint, ulong session)
    {
        var now = Present.Of(time).Now;
        return host.Use(vault => vault.SaveBody(id, body, fingerprint, session, now));
    }

    /// <summary>
    /// Écrit la mise en page propre à une fiche en première ligne de son texte, ou l'en retire (rien), hors de l'écriture :
    /// c'est ainsi qu'une mise en page retenue sur un poste passe dans la fiche (rangée 36E). Vrai si la fiche a changé ; une
    /// fiche modifiée entre sa lecture et son écriture n'est pas touchée.
    /// </summary>
    public Outcome<bool> WritePage(string id, PageLayout? layout)
    {
        var now = Present.Of(time).Now;
        return host.Use(vault =>
        {
            var sheet = vault.OpenSheet(id, now.Day);
            var body = SheetPageLine.With(sheet.Body, layout);
            return body != sheet.Body && vault.SaveBody(id, body, sheet.Fingerprint, NewSession(), now) is SheetSaved;
        });
    }

    /// <summary>Une session d'écriture neuve : l'ancien texte est gardé en version.</summary>
    internal static ulong NewSession() => BitConverter.ToUInt64(System.Security.Cryptography.RandomNumberGenerator.GetBytes(sizeof(ulong))) >> 16;

    /// <summary>
    /// Capture rapide : ajoute une ligne datée à la fiche « Boîte de réception », créée et suspendue au besoin ; rend son
    /// identifiant. Refusé sans coffre ouvert, ou sur un coffre verrouillé.
    /// </summary>
    public Outcome<string> Capture(string text)
    {
        var now = Present.Of(time).Now;
        return host.Use(vault => vault.CaptureToInbox(text, now));
    }

    /// <summary>Range le texte en cours d'édition dans les versions, avant de recharger celui du disque.</summary>
    [ZeroXCommand("garder_en_version")]
    public Outcome<Done> KeepAsVersion(string id, string body)
    {
        var now = Present.Of(time).Now;
        return host.Use(vault => vault.KeepAsVersion(id, body, now));
    }

    /// <summary>
    /// Garde à part, dans le coffre, un texte que la fiche n'a pas pu prendre : la fermeture n'a plus à le retenir, et il revient
    /// au lancement suivant.
    /// </summary>
    /// <param name="id">Identifiant de la fiche.</param>
    /// <param name="body">Le corps, tel qu'il irait dans la fiche.</param>
    /// <param name="fingerprint">Empreinte du contenu dont il est parti.</param>
    /// <param name="known">Le texte de la copie que l'écriture connaît déjà ; toute autre va dans les versions avant de céder la place.</param>
    /// <param name="wanted">Redemandé une fois le coffre obtenu : faux, rien ne s'écrit, l'utilisateur s'est passé de ce texte entre-temps.</param>
    /// <returns>Vrai si la copie est là, relue sur le disque, et que le lancement suivant saura la rendre. Déjà bonne, elle n'est pas récrite.</returns>
    public Outcome<bool> KeepApart(string id, string body, string fingerprint, string? known = null, Func<bool>? wanted = null)
    {
        var now = Present.Of(time).Now;
        return host.Use(vault =>
        {
            if (wanted?.Invoke() == false)
            {
                return false;
            }
            if (vault.HoldsKept(id, body, fingerprint))
            {
                return true;
            }
            vault.KeepApart(id, body, fingerprint, now, known);
            return vault.HoldsKept(id, body, fingerprint);
        });
    }

    /// <summary>
    /// Efface le texte gardé à part de la fiche : elle porte maintenant ce qu'il faut. Une copie que l'on ne connaît pas, venue d'un
    /// autre poste, reste.
    /// </summary>
    public Outcome<Done> ForgetKept(string id, string? known = null) => host.Use(vault => vault.ForgetKept(id, known));

    /// <summary>
    /// Écarte un texte de la fiche : il va dans ses versions, et ce qui en était gardé à part ne revient plus. Promis au coffre
    /// (<see cref="VaultHost.UseSoonAsync"/>) : il se fait même si l'on part sans l'attendre.
    /// </summary>
    /// <param name="id">Identifiant de la fiche.</param>
    /// <param name="body">Le texte dont l'utilisateur se passe.</param>
    /// <param name="known">Le texte de la copie que l'écriture connaît.</param>
    /// <param name="mustKeep">Faux : si les versions refusent ce texte, la copie s'efface quand même, puisqu'on part sans lui.</param>
    public Task<Outcome<Done>> SetKeptAsideAsync(string id, string body, string? known, bool mustKeep)
    {
        var now = Present.Of(time).Now;
        return host.UseSoonAsync(vault =>
        {
            try
            {
                vault.SetKeptAside(id, body, now, known);
            }
            catch (OperationException) when (!mustKeep)
            {
                vault.ForgetKept(id, known);
            }
        });
    }

    /// <summary>À l'ouverture du coffre : enregistre les textes gardés à part qui peuvent l'être, et rend les autres.</summary>
    public Outcome<KeptReturn> ReturnKept()
    {
        var now = Present.Of(time).Now;
        return host.Use(vault => vault.ReturnKept(now));
    }

    /// <summary>Les textes gardés à part qui attendent encore, du plus récent au plus ancien.</summary>
    public Outcome<IReadOnlyList<KeptText>> KeptToChoose() => host.Use(vault => vault.KeptToChoose());

    /// <summary>Versions gardées de la fiche.</summary>
    [ZeroXCommand("versions")]
    public Outcome<IReadOnlyList<SheetVersion>> Versions(string id) => host.Use(vault => vault.Versions(id));

    /// <summary>Corps d'une version.</summary>
    [ZeroXCommand("lire_version")]
    public Outcome<string> ReadVersion(string id, string name) => host.Use(vault => vault.ReadVersion(id, name));

    /// <summary>Remet une version, sauf si la fiche a changé sur le disque depuis sa lecture.</summary>
    [ZeroXCommand("restaurer_version")]
    public Outcome<SaveResult> RestoreVersion(string id, string name, string fingerprint)
    {
        var now = Present.Of(time).Now;
        return host.Use(vault => vault.RestoreVersion(id, name, fingerprint, now));
    }

    /// <summary>
    /// Copie une image (glissée, collée ou choisie) à côté de la fiche ; rend le lien relatif à
    /// insérer. Seuls les types d'image affichables sont acceptés.
    /// </summary>
    [ZeroXCommand("ajouter_image")]
    public Outcome<string> AddImage(string sheetId, string name, ReadOnlyMemory<byte> content)
    {
        ArgumentNullException.ThrowIfNull(name);
        var dot = name.LastIndexOf('.');
        var extension = dot < 0 ? null : name[(dot + 1)..];
        return extension is not null && ImageExtensions.Any(known => Ascii.EqualsIgnoreCase(extension, known))
            ? host.Use(vault => vault.AddResource(sheetId, name, content.Span))
            : Outcome.Refused<string>($"« {name} » n'est pas une image reconnue (PNG, JPEG, GIF, WebP, AVIF, BMP ou SVG).");
    }
}
