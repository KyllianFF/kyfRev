using System.Text.RegularExpressions;

namespace KyfRev.Rendering;

/// <summary>
/// Les lignes qui disent comment réviser un bloc, écrites juste au-dessus de lui comme un commentaire que les autres outils
/// Markdown n'affichent pas : <c>&lt;!-- kyfrev liste ordre --&gt;</c> sur une liste numérotée, qui se révise alors élément
/// par élément, dans l'ordre (rangée 33C) ; <c>&lt;!-- kyfrev abreviations --&gt;</c> sur le tableau des abréviations des
/// commandes (rangée 33B). Elles quittent le texte affiché, comme la ligne d'apparence d'un tableau.
/// </summary>
public static partial class ReviewMarks
{
    /// <summary>La ligne d'une liste à réviser dans l'ordre, telle qu'elle s'écrit.</summary>
    public const string InOrderLine = "<!-- kyfrev liste ordre -->";

    /// <summary>La ligne de la table des abréviations, telle qu'elle s'écrit.</summary>
    public const string AbbreviationsLine = "<!-- kyfrev abreviations -->";

    /// <summary>Les langues des blocs de code dont chaque ligne est une commande à taper, en révision.</summary>
    public static IReadOnlyList<string> CommandLanguages { get; } = ["commandes", "ios"];

    /// <summary>La ligne est celle d'une liste à réviser dans l'ordre.</summary>
    public static bool IsInOrderLine(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return InOrder().IsMatch(line);
    }

    /// <summary>La ligne est celle de la table des abréviations.</summary>
    public static bool IsAbbreviationsLine(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return Abbreviations().IsMatch(line);
    }

    /// <summary>Un bloc de code de cette langue se révise ligne par ligne, en tapant chaque commande.</summary>
    public static bool IsCommands(string? language) =>
        language is not null && CommandLanguages.Contains(language, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Ce qui est à taper dans une ligne de commandes : tout ce qui suit l'invite de l'équipement (<c>R1#</c>,
    /// <c>R1(config-if)#</c>, <c>Switch&gt;</c>), qui reste en vue ; rien pour une ligne vide ou un commentaire (<c>!</c>).
    /// </summary>
    /// <param name="line">La ligne, sans son saut de ligne.</param>
    /// <returns>Le début et la longueur de la commande dans la ligne ; rien s'il n'y a rien à taper.</returns>
    public static (int Start, int Length)? CommandOf(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        // L'invite est facultative : toute ligne sans saut de ligne a une commande, éventuellement vide.
        var command = Command().Match(line).Groups["commande"];
        var text = command.Value.TrimEnd();
        return text.Length == 0 || text.StartsWith('!') ? null : (command.Index, text.Length);
    }

    [GeneratedRegex(@"^\s{0,3}<!--\s*kyfrev liste ordre\s*-->\s*$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex InOrder();

    [GeneratedRegex(@"^\s{0,3}<!--\s*kyfrev abreviations\s*-->\s*$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Abbreviations();

    [GeneratedRegex(@"^\s*(?:[\w.\-]+(?:\([\w\-]+\))?[#>]\s*)?(?<commande>.*)$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Command();
}
