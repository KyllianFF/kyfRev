using System.Text.RegularExpressions;

namespace KyfRev.Infrastructure.Vault.Analysis;

/// <summary>
/// Les copies de conflit qu'un outil de synchronisation pose à côté d'un fichier quand deux postes l'ont modifié sans se
/// voir : « Fiche (conflicted copy 2026-11-10).md », « Fiche.sync-conflict-20261110-101500-ABCDEFG.md »,
/// « f_….-PORTABLE.json ». kyfRev ne les lit pas comme les siennes : la plus ancienne des deux versions resterait
/// oubliée là. Les reconnaître à leur nom, sans rien ouvrir, suffit à les signaler.
/// </summary>
internal static partial class ConflictCopies
{
    /// <summary>
    /// Ce que les outils courants écrivent dans le nom d'une copie de conflit : Dropbox et Nextcloud, en anglais et en
    /// français ; Syncthing ; OneDrive Entreprise.
    /// </summary>
    private static readonly string[] Markers =
    [
        "conflicted copy",
        "copie en conflit",
        "copie conflictuelle",
        "conflit de",
        ".sync-conflict-",
        "_conflict-",
        "-conflict-",
    ];

    /// <summary>Longueur d'un identifiant de fiche : « f_ » et les 26 caractères de son ULID.</summary>
    private const int SheetIdLength = 28;

    /// <summary>Le nom porte la marque d'une copie de conflit.</summary>
    public static bool IsConflictName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Array.Exists(Markers, marker => name.Contains(marker, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Le nom du fichier dont <paramref name="name"/> est la copie de conflit, et le poste d'où elle vient quand son nom le
    /// dit : « Fiche (copie en conflit de PORTABLE 2026-11-27).md » → « Fiche.md », « PORTABLE » ; « Fiche (PORTABLE's
    /// conflicted copy 2026-11-27).md » ; « Fiche.sync-conflict-20261127-184000-ABCDEFG.md » (l'appareil Syncthing) ;
    /// « f_….-PORTABLE.json » (OneDrive). Rien si le nom n'en est pas une.
    /// </summary>
    public static (string Original, string? Source)? Parse(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (Bracketed().Match(name) is { Success: true } bracketed)
        {
            var inside = bracketed.Groups["inside"].Value;
            var source = PossessiveSource().Match(inside) is { Success: true } possessive ? possessive.Groups["who"].Value
                : FromSource().Match(inside) is { Success: true } from ? from.Groups["who"].Value
                : null;
            return (bracketed.Groups["stem"].Value.TrimEnd() + bracketed.Groups["ext"].Value, source);
        }
        if (Syncthing().Match(name) is { Success: true } syncthing)
        {
            return (syncthing.Groups["stem"].Value + syncthing.Groups["ext"].Value, syncthing.Groups["who"].Value);
        }
        if (Suffixed().Match(name) is { Success: true } suffixed)
        {
            return (suffixed.Groups["stem"].Value + suffixed.Groups["ext"].Value, null);
        }
        if (IsTrackingCopy(name))
        {
            var stem = name[..^".json".Length];
            var rest = stem[SheetIdLength..].TrimStart('-', '_', ' ');
            return (stem[..SheetIdLength] + ".json", rest.Length > 0 && rest.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') ? rest : null);
        }
        return null;
    }

    [GeneratedRegex(@"^(?<stem>.*?)\s*\((?<inside>[^()]*(?:conflicted copy|copie en conflit|copie conflictuelle|conflit de)[^()]*)\)(?<ext>\.[^.]*)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Bracketed();

    [GeneratedRegex(@"^(?<who>[^\s']+)'s conflicted copy", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PossessiveSource();

    [GeneratedRegex(@"(?:conflit|conflictuelle) de (?<who>(?![0-9]{4}-)[^\s()]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FromSource();

    [GeneratedRegex(@"^(?<stem>.*)\.sync-conflict-[0-9]{8}-[0-9]{6}-(?<who>[A-Z0-9]{7})(?<ext>\.[^.]*)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Syncthing();

    [GeneratedRegex(@"^(?<stem>.*?)[_-]conflict-[^.]*(?<ext>\.[^.]*)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Suffixed();

    /// <summary>
    /// Un fichier de suivi ou d'annotations dont le nom commence par un identifiant de fiche, puis continue : kyfRev les
    /// nomme « identifiant.json », exactement. OneDrive, lui, ajoute le nom du poste (« f_…-PORTABLE.json ») sans autre
    /// marque : c'est le seul endroit où un suffixe suffit à le reconnaître, parce que le nom attendu est connu.
    /// </summary>
    public static bool IsTrackingCopy(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        const string extension = ".json";
        if (!name.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        var stem = name[..^extension.Length];
        return stem.Length > SheetIdLength && VaultIds.IsSheetId(stem[..SheetIdLength]);
    }
}
