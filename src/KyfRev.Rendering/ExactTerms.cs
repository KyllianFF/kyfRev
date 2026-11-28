using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace KyfRev.Rendering;

/// <summary>Un nom à chercher tel quel dans une fiche : un équipement, son nom d'hôte, une adresse, un VLAN (rangée 34D).</summary>
/// <param name="Key">Ce qu'il désigne, pour qui le cherche.</param>
/// <param name="Text">Le nom, tel qu'il doit être écrit ; pour un VLAN, son numéro.</param>
/// <param name="IsVlan">Un VLAN : il se trouve écrit « VLAN 30 » ou « vlan 30 », jamais « 30 » seul.</param>
public sealed record ExactTerm(string Key, string Text, bool IsVlan = false);

/// <summary>Un nom trouvé dans le texte affiché d'une fiche, avec tout ce qu'il désigne.</summary>
/// <param name="Keys">Ce qu'il désigne : une adresse peut se trouver dans deux schémas.</param>
/// <param name="Start">Son début dans le texte affiché.</param>
/// <param name="End">Sa fin.</param>
public sealed record ExactOccurrence(IReadOnlyList<string> Keys, int Start, int End);

/// <summary>
/// Les noms exacts d'une fiche : rien n'est deviné. Un nom se trouve écrit tel quel, majuscules comprises, et entier : ni collé
/// à une lettre ou un chiffre, ni suivi d'un point, d'un tiret ou d'une barre qui le prolongerait (« 10.0.99.1 » n'est pas dans
/// « 10.0.99.12 », « SW-1 » pas dans « SW-1-bis »). Comme les mots définis, il n'est marqué qu'à sa première apparition dans
/// chaque partie, ni dans un titre, ni dans du code, ni dans un lien, ni sur ce qui est déjà marqué.
/// </summary>
public static class ExactTerms
{
    /// <summary>Un nom plus court ne se cherche pas : il se trouverait partout.</summary>
    public const int MinimumLength = 2;

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    /// <summary>Les apparitions des noms dans le texte affiché, dans l'ordre du texte.</summary>
    /// <param name="map">Le texte affiché de la fiche.</param>
    /// <param name="terms">Les noms ; un même nom donné pour plusieurs clés les désigne toutes.</param>
    /// <param name="taken">Ce qui est déjà marqué dans la fiche.</param>
    public static IReadOnlyList<ExactOccurrence> Find(TextMap map, IReadOnlyList<ExactTerm> terms, IReadOnlyList<(int Start, int End)> taken)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(terms);
        ArgumentNullException.ThrowIfNull(taken);
        var grouped = terms
            .Select(term => term with { Text = term.Text.Trim() })
            .Where(term => term.IsVlan ? term.Text.Length > 0 && term.Text.All(char.IsAsciiDigit) : term.Text.Length >= MinimumLength)
            .GroupBy(term => (term.Text, term.IsVlan))
            .Select(group => (group.Key.Text, group.Key.IsVlan, Keys: (IReadOnlyList<string>)[.. group.Select(term => term.Key).Distinct(StringComparer.Ordinal)]))
            .OrderByDescending(group => group.Text.Length)
            .ToList();
        if (grouped.Count == 0 || map.Text.Length == 0)
        {
            return [];
        }
        var pattern = new StringBuilder(@"(?<![\p{L}\p{N}_])(?:");
        for (var i = 0; i < grouped.Count; i++)
        {
            var (text, isVlan, _) = grouped[i];
            var body = isVlan ? $@"(?i:vlan)[\p{{Zs}}\t]*{Regex.Escape(text)}" : Regex.Escape(text);
            pattern.Append(i == 0 ? string.Empty : "|").Append("(?<t").Append(i.ToString(CultureInfo.InvariantCulture)).Append('>').Append(body).Append(')');
        }
        pattern.Append(@")(?![\p{L}\p{N}_])(?![.\-/][\p{L}\p{N}])");
        var regex = new Regex(pattern.ToString(), RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, Patience);
        var sections = DefinedWords.SectionStarts(map);
        var seen = new HashSet<(int Term, int Section)>();
        var found = new List<ExactOccurrence>();
        foreach (Match match in regex.Matches(map.Text))
        {
            var index = Enumerable.Range(0, grouped.Count).First(i => match.Groups["t" + i.ToString(CultureInfo.InvariantCulture)].Success);
            var (start, end) = (match.Index, match.Index + match.Length);
            if (taken.Any(range => range.Start < end && range.End > start) || !DefinedWords.IsPlainText(map, start, end))
            {
                continue;
            }
            if (seen.Add((index, DefinedWords.SectionOf(sections, start))))
            {
                found.Add(new ExactOccurrence(grouped[index].Keys, start, end));
            }
        }
        return found;
    }
}
