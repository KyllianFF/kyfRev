using System.Collections.Immutable;
using System.Text.RegularExpressions;

namespace KyfRev.Domain.Answers;

/// <summary>
/// La table des abréviations des commandes (rangée 33B) : ce que vaut « sh », « int », « g »… C'est une fiche ordinaire du
/// coffre, que l'utilisateur complète ; une ligne <c>&lt;!-- kyfrev abreviations --&gt;</c> au-dessus de son tableau la
/// désigne. La première colonne est l'abrégé, la seconde la forme complète ; la ligne d'en-tête ne compte pas. Rien n'est
/// deviné : un début de mot absent de la table n'est pas une abréviation.
/// </summary>
public sealed partial class CommandAbbreviations
{
    /// <summary>La ligne qui désigne la table.</summary>
    public const string MarkerLine = "<!-- kyfrev abreviations -->";

    /// <summary>Le titre de la fiche que kyfRev crée quand on le lui demande.</summary>
    public const string SheetTitle = "Abréviations des commandes";

    private readonly Dictionary<string, string> _full;

    private CommandAbbreviations(ImmutableArray<UsedAbbreviation> entries)
    {
        Entries = entries;
        _full = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            _full.TryAdd(Key(entry.Abbreviated), entry.Full);
        }
        LongestShort = entries.IsEmpty ? 0 : entries.Max(entry => Split(entry.Abbreviated).Length);
    }

    /// <summary>Une table vide : les commandes se tapent en entier.</summary>
    public static CommandAbbreviations Empty { get; } = new([]);

    /// <summary>Les lignes de la table, dans l'ordre de la fiche.</summary>
    public ImmutableArray<UsedAbbreviation> Entries { get; }

    /// <summary>Le plus grand nombre de mots d'un abrégé (« conf t » en a deux).</summary>
    internal int LongestShort { get; }

    /// <summary>La table pour Cisco IOS, telle que kyfRev l'écrit dans la fiche qu'on lui demande de créer.</summary>
    public static string CiscoIosSheet { get; } = string.Join('\n',
    [
        "kyfRev s'en sert pour comparer les commandes tapées. Ajoutez une ligne quand il en manque une.",
        string.Empty,
        MarkerLine,
        "| Abrégé | Complet |",
        "| --- | --- |",
        "| `sh` | `show` |",
        "| `run` | `running-config` |",
        "| `start` | `startup-config` |",
        "| `int` | `interface` |",
        "| `g` | `GigabitEthernet` |",
        "| `gi` | `GigabitEthernet` |",
        "| `fa` | `FastEthernet` |",
        "| `f` | `FastEthernet` |",
        "| `e` | `Ethernet` |",
        "| `s` | `Serial` |",
        "| `lo` | `Loopback` |",
        "| `vl` | `Vlan` |",
        "| `conf t` | `configure terminal` |",
        "| `ip add` | `ip address` |",
        "| `ip ro` | `ip route` |",
        "| `no shut` | `no shutdown` |",
        "| `br` | `brief` |",
        "| `wr` | `write memory` |",
        "| `en` | `enable` |",
        "| `ex` | `exit` |",
        "| `desc` | `description` |",
        "| `sw` | `switchport` |",
        "| `nei` | `neighbors` |",
        "| `ver` | `version` |",
        string.Empty,
    ]);

    /// <summary>
    /// La table que désigne la ligne <see cref="MarkerLine"/> dans le texte d'une fiche ; rien si la fiche n'en a pas. La ligne
    /// est suivie du tableau, une ligne d'apparence (<c>kyfrev tableau</c>) ou des lignes vides pouvant les séparer.
    /// </summary>
    /// <param name="markdown">Le texte de la fiche.</param>
    public static CommandAbbreviations? Read(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        var lines = markdown.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var marker = Array.FindIndex(lines, line => Marker().IsMatch(line));
        if (marker < 0)
        {
            return null;
        }
        var at = marker + 1;
        while (at < lines.Length && (string.IsNullOrWhiteSpace(lines[at]) || lines[at].TrimStart().StartsWith("<!--", StringComparison.Ordinal)))
        {
            at++;
        }
        var entries = ImmutableArray.CreateBuilder<UsedAbbreviation>();
        var row = 0;
        for (; at < lines.Length && lines[at].Contains('|', StringComparison.Ordinal); at++)
        {
            var cells = Cells(lines[at]);
            row++;
            if (row == 1 || cells.All(cell => Separator().IsMatch(cell)))
            {
                continue;
            }
            if (cells is [var shortForm, var full, ..] && shortForm.Length > 0 && full.Length > 0)
            {
                entries.Add(new UsedAbbreviation(shortForm, full));
            }
        }
        return new CommandAbbreviations(entries.ToImmutable());
    }

    /// <summary>La forme complète d'un abrégé de un ou plusieurs mots ; rien s'il n'est pas dans la table.</summary>
    internal string? FullOf(IEnumerable<string> words) => _full.GetValueOrDefault(string.Join(' ', words.Select(word => word.ToUpperInvariant())));

    private static string Key(string shortForm) => string.Join(' ', Split(shortForm).Select(word => word.ToUpperInvariant()));

    internal static string[] Split(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static List<string> Cells(string line)
    {
        var trimmed = line.Trim();
        if (trimmed.StartsWith('|'))
        {
            trimmed = trimmed[1..];
        }
        if (trimmed.EndsWith('|'))
        {
            trimmed = trimmed[..^1];
        }
        return [.. trimmed.Split('|').Select(cell => Spaces().Replace(cell.Trim().Trim('`').Trim(), " "))];
    }

    [GeneratedRegex(@"^\s{0,3}<!--\s*kyfrev abreviations\s*-->\s*$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Marker();

    [GeneratedRegex(@"^:?-+:?$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Separator();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Spaces();
}
