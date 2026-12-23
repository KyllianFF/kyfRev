using System.Text;
using KyfRev.Application.Ports;
using KyfRev.Domain.Calendar;
using KyfRev.Infrastructure.Vault.Files;
using KyfRev.Infrastructure.Vault.Format;
using KyfRev.Infrastructure.Vault.Json;
using KyfRev.Infrastructure.Vault.Paths;
using KyfRev.Infrastructure.Vault.Sheets;

namespace KyfRev.Infrastructure.Vault;

/// <remarks>
/// Le texte d'une fiche qui n'a pas pu être enregistré (un autre programme la tient, elle a changé ailleurs) est gardé à part,
/// dans <c>.suivi/en-attente/&lt;id&gt;.json</c>, jusqu'à ce qu'il le soit ou que l'utilisateur l'écarte. Il passe par le
/// stockage du coffre : dans un coffre chiffré, il l'est aussi. Aucun autre endroit n'en a de trace.
/// </remarks>
public sealed partial class VaultSession
{
    /// <summary>
    /// Les copies que cette session a écrites, par leur empreinte. Avec celle dont l'écriture a repris le texte, ce sont les seules
    /// qu'on connaisse : une autre, venue d'un autre poste, n'est ni écrasée ni effacée sans que son texte soit rangé.
    /// </summary>
    private readonly Dictionary<string, string> _keptPrints = new(StringComparer.Ordinal);

    /// <summary>Ce que Santé du coffre dit d'une copie, ou de leur dossier, remplacé par un lien.</summary>
    private const string LinkRefused = "lien symbolique refusé";

    /// <summary>Ce qu'elle dit d'une copie de plus de <see cref="KeptTextFile.MaximumLength"/>.</summary>
    private const string TooLarge = "plus de 50 Mo";

    private static readonly VaultPath KeptFolder = VaultPath.Create(VaultLayout.Kept);

    private static VaultPath KeptPath(string id) => VaultPath.Create($"{VaultLayout.Kept}/{id}.json");

    /// <summary>
    /// Garde <paramref name="body"/> à part, avec l'empreinte de la fiche dont il est parti. La fiche elle-même n'est ni lue ni
    /// touchée : c'est souvent elle qui ne répond pas.
    /// </summary>
    /// <param name="id">Identifiant de la fiche.</param>
    /// <param name="body">Le corps à garder.</param>
    /// <param name="fingerprint">Empreinte de la fiche dont il est parti.</param>
    /// <param name="now">Instant présent.</param>
    /// <param name="known">Le texte de la copie que l'écriture a reprise ou fait garder ; rien si elle n'en connaît pas.</param>
    public void KeepApart(string id, string body, string fingerprint, Moment now, string? known = null)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(fingerprint);
        _ = Sheet(id);
        CheckReachable();
        var absolute = Confine(KeptPath(id));
        var bytes = new KeptTextFile(VaultLayout.SupportedFormat, id, fingerprint, now.Instant, body, UnknownProperties.None).Write();
        if (bytes.Length > KeptTextFile.MaximumLength)
        {
            throw VaultException.UnreadableTracking(KeptPath(id).Value, TooLarge);
        }
        if (ReadKept(id) is { } other && !IsKnown(id, other, known) && other.File.Body != body && !IsSetAside(other.File))
        {
            // Une copie d'ailleurs : son texte va dans les versions avant de céder la place.
            KeepInVersions(id, other.File.Body, now.Instant);
        }
        CreateDirectory(Confine(VaultPath.Create(VaultLayout.Kept)));
        ReplaceFile(absolute, bytes);
        _keptPrints[id] = Fingerprint.Of(bytes);
    }

    /// <summary>
    /// Vrai si la copie est là, sur le disque, avec ce texte et cette empreinte, et que la prochaine ouverture saura la rendre : la
    /// fiche est à sa place, et seule à porter son identifiant. C'est ce qui permet de fermer sans rien demander ; dans le doute, faux.
    /// </summary>
    public bool HoldsKept(string id, string body, string fingerprint) =>
        IsReachable && TryReadKept(id) is { } kept && kept.File.Body == body && kept.File.From == fingerprint && !IsSetAside(kept.File) && WillBeFound(id);

    /// <summary>
    /// L'analyse de la prochaine ouverture trouvera cette fiche : son fichier est là, et porte son identifiant. Tenu au point de ne
    /// pas se lire, il est là aussi.
    /// </summary>
    private bool WillBeFound(string id)
    {
        try
        {
            var path = AvailableSheet(id).Sheet.Path;
            return ReadHeader(Decode(ReadAllBytes(Confine(path)), path), path).Id == id;
        }
        catch (VaultException exception)
        {
            return exception.Cause == KyfRev.Application.RefusalCause.Held;
        }
    }

    /// <summary>Une copie que cette session a écrite, ou dont l'écriture tient déjà le texte.</summary>
    private bool IsKnown(string id, (KeptTextFile File, byte[] Bytes) kept, string? known) =>
        IsKnown(_keptPrints, id, kept.Bytes) || kept.File.Body == known;

    /// <summary>
    /// Efface la copie de la fiche, si c'est bien celle que l'on connaît (<paramref name="known"/>, ou celle que cette session a
    /// écrite) ; rien à faire s'il n'y en a pas. Si le disque refuse l'effacement, son texte va dans les versions : c'est ce qui
    /// l'empêchera de revenir (<see cref="IsSetAside"/>).
    /// </summary>
    public void ForgetKept(string id, string? known = null)
    {
        CheckReachable();
        if (ReadKept(id) is not { } kept || !IsKnown(id, kept, known))
        {
            return;
        }
        try
        {
            // Ce qui reste sur le disque d'un coffre chiffré n'est plus au coffre, et ne se lit pas : la copie est bien effacée.
            Erase(KeptPath(id), []);
            _keptPrints.Remove(id);
        }
        catch (VaultException exception) when (exception.Kind == VaultErrorKind.Io)
        {
            if (!IsSetAside(kept.File))
            {
                KeepInVersions(id, kept.File.Body, kept.File.At);
            }
        }
    }

    /// <summary>
    /// Écarte <paramref name="body"/> : il va dans les versions, et la copie de la fiche est effacée. Les versions d'abord : si
    /// l'effacement échoue ensuite, elles suffisent à dire que ce texte a été écarté (<see cref="IsSetAside"/>).
    /// </summary>
    public void SetKeptAside(string id, string body, Moment now, string? known = null)
    {
        ArgumentNullException.ThrowIfNull(body);
        _ = Sheet(id);
        CheckReachable();
        KeepInVersions(id, body, now.Instant);
        _ = TryForgetKept(id, body) && TryForgetKept(id, known);
    }

    /// <summary>
    /// À l'ouverture : la fiche qui n'a pas changé reçoit son texte (l'ancien va dans les versions), et la copie est effacée ;
    /// celle qui le porte déjà, ou dont le texte a été écarté, perd sa copie en silence. Les autres copies restent. L'échec de
    /// l'une n'arrête pas les suivantes ; en lecture seule, rien n'est touché.
    /// </summary>
    public KeptReturn ReturnKept(Moment now)
    {
        var saved = new List<string>();
        var toChoose = new List<KeptText>();
        foreach (var (kept, content) in KeptFiles())
        {
            var settled = IsSettled(kept, content);
            if (!settled && content?.Fingerprint == kept.From && TryPutBack(kept, content, now))
            {
                saved.Add(Sheet(kept.Sheet).Sheet.Title);
                settled = true;
            }
            if (settled)
            {
                _ = TryForgetKept(kept.Sheet, kept.Body);
            }
            else
            {
                toChoose.Add(ToKept(kept, content));
            }
        }
        return new KeptReturn(saved, toChoose);
    }

    /// <summary>
    /// Écrit le texte dans sa fiche ; faux si elle ne le prend pas. Un seul essai, sans insister : kyfRev s'ouvre, et le fil de
    /// l'interface attend. Encore tenue, elle garde sa copie, la ligne d'Aujourd'hui le dit, et les autres fiches n'en pâtissent
    /// pas. Son ancien texte n'est rangé dans les versions que s'il n'y est pas déjà en dernier, et n'y reste que si elle s'est écrite.
    /// </summary>
    private bool TryPutBack(KeptTextFile kept, SheetContent content, Moment now)
    {
        var id = kept.Sheet;
        try
        {
            if (!_storage.IsFree(Confine(Sheet(id).Sheet.Path)))
            {
                return false;
            }
            if (Versions(id) is [var last, ..] && ReadVersion(id, last.Name) == BodyOf(content))
            {
                _keptBeforeWriting[id] = (content.Fingerprint, VersionsFolder(id).Join(last.Name));
            }
        }
        catch (VaultException)
        {
            return false;
        }
        var before = _keptBeforeWriting.GetValueOrDefault(id).Version;
        try
        {
            return ReplaceBody(id, kept.Body, kept.From, session: null, now) is SheetSaved;
        }
        catch (VaultException)
        {
            if (_keptBeforeWriting.TryGetValue(id, out var added) && added.Version != before && TryReadSheet(id)?.Fingerprint == content.Fingerprint)
            {
                TakeBack(id, added.Version);
            }
            return false;
        }
    }

    /// <summary>Retire des versions le texte que la fiche porte toujours ; s'il y reste, l'écriture suivante s'en servira.</summary>
    private void TakeBack(string id, VaultPath version)
    {
        try
        {
            Erase(version, []);
        }
        catch (VaultException exception) when (exception.Kind == VaultErrorKind.Io)
        {
            // Elle reste, et on s'en souvient : l'écriture suivante ne rangera pas ce texte une seconde fois.
            return;
        }
        _keptBeforeWriting.Remove(id);
    }

    /// <summary>Comme <see cref="ForgetKept"/> ; <see langword="false"/> si elle ne s'efface pas : la prochaine ouverture verra que rien n'attend plus.</summary>
    private bool TryForgetKept(string id, string? known)
    {
        try
        {
            ForgetKept(id, known);
            return true;
        }
        catch (VaultException)
        {
            return false;
        }
    }

    /// <summary>Les copies qui attendent encore, de la plus récente à la plus ancienne ; aucune en lecture seule.</summary>
    public IReadOnlyList<KeptText> KeptToChoose() =>
        [.. KeptFiles().Where(kept => !IsSettled(kept.File, kept.Content)).Select(kept => ToKept(kept.File, kept.Content))];

    /// <summary>
    /// La copie de la fiche qui vient d'être lue, si elle attend encore. La montrer n'est pas la reprendre : elle ne devient pas
    /// connue pour autant.
    /// </summary>
    internal KeptText? KeptOf(string id, SheetContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        // Une copie qui ne se lit pas n'empêche jamais d'ouvrir la fiche.
        return IsReadOnly || TryReadKept(id) is not { } kept || IsSettled(kept.File, content) ? null : ToKept(kept.File, content);
    }

    /// <summary>Santé du coffre liste les copies illisibles, comme les autres fichiers de suivi : elles ne sont jamais effacées.</summary>
    private void CheckKept(HealthReport report)
    {
        if (IsLinked(KeptFolder))
        {
            report.UnreadableList.Add(new UnreadableFile(KeptFolder.Value, LinkRefused));
            return;
        }
        foreach (var id in KeptNames())
        {
            try
            {
                if (WhyNotRead(id) is { } reason)
                {
                    report.UnreadableList.Add(new UnreadableFile(KeptPath(id).Value, reason));
                }
                else if (KeptTextFile.Read(_storage.ReadAllBytes(KeptPath(id).ToAbsolute(Root))).Sheet != id)
                {
                    report.UnreadableList.Add(new UnreadableFile(KeptPath(id).Value, "le nom du fichier ne correspond pas à l'identifiant"));
                }
            }
            catch (Exception exception) when (exception is VaultFormatException || IsIo(exception))
            {
                report.UnreadableList.Add(new UnreadableFile(KeptPath(id).Value, exception.Message));
            }
        }
    }

    /// <summary>
    /// Les copies lisibles dont la fiche est là, avec le texte de la fiche (rien si elle ne se lit pas pour l'instant, ou si deux
    /// fichiers la portent). Une fiche à la corbeille ou absente garde la sienne, sans rien en dire : elle peut revenir.
    /// </summary>
    private List<(KeptTextFile File, SheetContent? Content)> KeptFiles()
    {
        var found = new List<(KeptTextFile File, SheetContent? Content)>();
        if (IsReadOnly)
        {
            return found;
        }
        foreach (var id in KeptNames())
        {
            if (_sheets.TryGetValue(id, out var entry) && entry.Presence != FilePresence.Missing && TryReadKept(id) is { } kept)
            {
                found.Add((kept.File, TryReadSheet(id)));
            }
        }
        return [.. found.OrderByDescending(kept => kept.File.At)];
    }

    /// <summary>
    /// Les fiches qui ont un fichier <c>&lt;id&gt;.json</c> dans le dossier, un lien compris, que Santé du coffre signale ; une copie de
    /// conflit de la synchronisation n'en est pas un.
    /// </summary>
    private List<string> KeptNames() =>
        [.. KeptEntries()
            .Where(entry => (!entry.IsDirectory || entry.IsLink) && Extension(entry.Name) == "json" && VaultIds.IsSheetId(entry.Name[..^".json".Length]))
            .Select(entry => entry.Name[..^".json".Length])
            .Order(StringComparer.Ordinal)];

    /// <summary>La copie de cette fiche, et celles qu'un conflit de synchronisation a posées à côté : ce qui part avec elle.</summary>
    private List<VaultPath> KeptCopies(string id)
    {
        var name = $"{id}.json";
        return [.. KeptEntries()
            .Where(entry => !entry.IsDirectory && !entry.IsLink
                && (entry.Name == name || string.Equals(Analysis.ConflictCopies.Parse(entry.Name)?.Original, name, StringComparison.OrdinalIgnoreCase)))
            .Select(entry => VaultPath.TryFromAbsolute(Root, entry.FullName, out var path, out _) ? path : null)
            .OfType<VaultPath>()];
    }

    /// <summary>Ce que contient le dossier des copies ; rien s'il n'existe pas, ou si un lien a pris sa place.</summary>
    private IReadOnlyList<StorageEntry> KeptEntries()
    {
        var folder = KeptFolder.ToAbsolute(Root);
        return !_storage.DirectoryExists(folder) || IsLinked(KeptFolder) ? [] : Io(folder, () => _storage.Entries(folder));
    }

    /// <summary>
    /// Un lien ou une jonction a pris la place de ce dossier ou de ce fichier, où qu'il mène, même dans le coffre : il ne se suit pas.
    /// </summary>
    private bool IsLinked(VaultPath path)
    {
        var relative = path.Value.Replace('/', Path.DirectorySeparatorChar);
        try
        {
            return _storage.Exists(path.ToAbsolute(Root))
                && !string.Equals(_storage.RealPathBelow(_realRoot, relative), Path.Combine(_realRoot, relative), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception exception) when (IsIo(exception))
        {
            // Des liens qui tournent en rond.
            return true;
        }
    }

    /// <summary>Pourquoi la copie de la fiche ne se lit pas, sans même l'ouvrir ; rien sinon.</summary>
    private string? WhyNotRead(string id)
    {
        var path = KeptPath(id);
        var absolute = path.ToAbsolute(Root);
        return IsLinked(KeptFolder) || IsLinked(path) ? LinkRefused
            : _storage.FileExists(absolute) && _storage.LengthOf(absolute) > KeptTextFile.MaximumLength ? TooLarge
            : null;
    }

    /// <summary>La copie de la fiche, et ses octets ; rien s'il n'y en a pas.</summary>
    /// <exception cref="VaultException">Elle est là, mais ne se lit pas : ni remplacée, ni effacée.</exception>
    private (KeptTextFile File, byte[] Bytes)? ReadKept(string id)
    {
        var path = KeptPath(id);
        var absolute = path.ToAbsolute(Root);
        if (Io(absolute, () => WhyNotRead(id)) is { } reason)
        {
            throw VaultException.UnreadableTracking(path.Value, reason);
        }
        if (!_storage.FileExists(absolute))
        {
            return null;
        }
        var bytes = ReadAllBytes(absolute);
        return TryReadKept(id, bytes) is { } file ? (file, bytes) : throw VaultException.UnreadableTracking(path.Value, "un texte en attente y est déjà");
    }

    /// <summary>La copie de la fiche, si elle est là et se lit.</summary>
    private (KeptTextFile File, byte[] Bytes)? TryReadKept(string id)
    {
        try
        {
            return ReadKept(id);
        }
        catch (VaultException)
        {
            // Illisible, ou tenue : Santé du coffre signale la première, et l'autre se relira.
            return null;
        }
    }

    private static KeptTextFile? TryReadKept(string id, byte[] bytes)
    {
        try
        {
            return KeptTextFile.Read(bytes) is { } file && file.Sheet == id ? file : null;
        }
        catch (VaultFormatException)
        {
            // Illisible : l'analyse l'a signalée dans Santé du coffre.
            return null;
        }
    }

    private SheetContent? TryReadSheet(string id)
    {
        try
        {
            return ReadSheet(id);
        }
        catch (VaultException)
        {
            // Tenue par un autre programme, ou plus en UTF-8 : sa copie attend, et la ligne d'Aujourd'hui le dit.
            return null;
        }
    }

    /// <summary>Plus rien n'attend : la fiche porte déjà ce texte, ou il a été écarté.</summary>
    private bool IsSettled(KeptTextFile kept, SheetContent? content) =>
        (content is not null && BodyOf(content) == kept.Body) || IsSetAside(kept);

    /// <summary>
    /// Ce texte est dans les versions depuis qu'il a été gardé : l'utilisateur l'a écarté, ou la fiche l'a porté puis en a changé.
    /// Sa copie n'est restée que parce qu'elle n'a pas pu être effacée ; elle ne revient pas.
    /// </summary>
    private bool IsSetAside(KeptTextFile kept)
    {
        // L'heure d'une version est à la seconde.
        var since = DateTimeOffset.FromUnixTimeSeconds(kept.At.ToUnixTimeSeconds());
        try
        {
            return Versions(kept.Sheet).Any(version => version.SavedAt >= since && ReadVersion(kept.Sheet, version.Name) == kept.Body);
        }
        catch (VaultException)
        {
            // Dans le doute, le texte attend toujours.
            return false;
        }
    }

    private KeptText ToKept(KeptTextFile kept, SheetContent? content) =>
        new(kept.Sheet, Sheet(kept.Sheet).Sheet.Title, kept.Body, kept.From, kept.At, content is not null && content.Fingerprint != kept.From);

    private static string BodyOf(SheetContent content) => content.Text[FrontMatter.Split(content.Text).BodyStart..];

    /// <summary>Range un corps dans les versions sans lire la fiche, qui peut être tenue : l'en-tête est refait d'après son suivi.</summary>
    private void KeepInVersions(string id, string body, DateTimeOffset at)
    {
        var now = new Moment(DateOnly.FromDateTime(at.DateTime), at);
        SaveVersion(id, Encoding.UTF8.GetBytes(HeaderPart(FrontMatter.Compose(id, Sheet(id).Sheet.Title, now.Day)) + body), now);
    }

    /// <summary>
    /// Le dossier du coffre n'est plus là (une clé retirée, un partage coupé) : rien n'est écrit, plutôt que d'en refaire un
    /// morceau à sa place, et rien n'est tenu pour effacé.
    /// </summary>
    private void CheckReachable()
    {
        if (!IsReachable)
        {
            throw VaultException.Io(Root, new DirectoryNotFoundException());
        }
    }
}
