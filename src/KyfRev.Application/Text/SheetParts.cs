using System.Collections.Immutable;
using System.Text.RegularExpressions;
using KyfRev.Application.Model;

namespace KyfRev.Application.Text;

/// <summary>Une partie d'une fiche : son titre, et son texte, titre compris.</summary>
/// <param name="Title">Le titre de la partie ; vide pour un début de fiche sans titre.</param>
/// <param name="Text">Son texte, du début de son titre au début de la partie suivante.</param>
/// <param name="HeadingLength">La longueur de sa ligne de titre, fin de ligne comprise (0 sans titre).</param>
public sealed record SheetPart(string Title, string Text, int HeadingLength)
{
    /// <summary>Le texte sans la ligne de titre ni les lignes vides qui la suivent : le corps d'une fiche faite de cette partie.</summary>
    public string Body => Text[HeadingLength..].TrimStart('\r', '\n');
}

/// <summary>
/// Les parties d'une fiche, lues dans son corps (rangée 32B) : ses titres au premier niveau qui en compte au moins deux, hors
/// des blocs de code. Le texte avant le premier titre va avec la première partie.
/// </summary>
public static partial class SheetParts
{
    /// <summary>Les parties du corps <paramref name="body"/> ; une seule s'il n'a pas deux titres de même niveau.</summary>
    public static ImmutableArray<SheetPart> Split(string body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var lines = Lines(body);
        var headings = lines.Where(line => line.Level > 0).ToList();
        var level = Enumerable.Range(1, 6).FirstOrDefault(candidate => headings.Count(heading => heading.Level == candidate) >= 2);
        List<Line> bounds = level == 0 ? [] : [.. headings.Where(heading => heading.Level == level)];
        if (bounds.Count < 2)
        {
            return [new SheetPart(headings.FirstOrDefault()?.Title ?? string.Empty, body, 0)];
        }
        var parts = ImmutableArray.CreateBuilder<SheetPart>(bounds.Count + 1);
        // Le début, avant le premier titre : une partie à lui s'il dit quelque chose, sinon il va avec la première.
        var preamble = body[..bounds[0].Start];
        var ownPreamble = !string.IsNullOrWhiteSpace(preamble);
        if (ownPreamble)
        {
            parts.Add(new SheetPart(string.Empty, preamble, 0));
        }
        for (var i = 0; i < bounds.Count; i++)
        {
            var start = i == 0 && !ownPreamble ? 0 : bounds[i].Start;
            var end = i == bounds.Count - 1 ? body.Length : bounds[i + 1].Start;
            parts.Add(new SheetPart(bounds[i].Title, body[start..end], bounds[i].Start - start + bounds[i].Length));
        }
        return parts.ToImmutable();
    }

    /// <summary>La forme du corps <paramref name="body"/> : ses parties, ses mots, ses lignes de liste.</summary>
    public static SheetShape ShapeOf(string body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var lines = Lines(body);
        var words = WordCount(body);
        var items = lines.Count(line => line.IsListItem);
        var parts = Split(body);
        // Le début sans titre n'est pas une partie de plus.
        return new SheetShape(parts.Length > 1 && parts[0].Title.Length == 0 ? parts.Length - 1 : parts.Length, words, items);
    }

    /// <summary>Les mots d'un texte : des lettres ou des chiffres, avec leurs apostrophes et leurs traits d'union.</summary>
    public static int WordCount(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Word().Count(text);
    }

    private static List<Line> Lines(string body)
    {
        var lines = new List<Line>();
        char? fence = null;
        for (var start = 0; start < body.Length;)
        {
            var end = body.IndexOf('\n', start);
            var next = end < 0 ? body.Length : end + 1;
            var text = body[start..(end < 0 ? body.Length : end)].TrimEnd('\r');
            var trimmed = text.TrimStart();
            if (trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal))
            {
                fence = fence is null ? trimmed[0] : fence == trimmed[0] ? null : fence;
                lines.Add(new Line(start, next - start, 0, string.Empty, false));
            }
            else if (fence is null && Heading().Match(text) is { Success: true } heading)
            {
                lines.Add(new Line(start, next - start, heading.Groups[1].Length, heading.Groups[2].Value.Trim(), false));
            }
            else
            {
                lines.Add(new Line(start, next - start, 0, string.Empty, fence is null && ListItem().IsMatch(text)));
            }
            start = next;
        }
        return lines;
    }

    [GeneratedRegex(@"^ {0,3}(#{1,6})[ \t]+(.*?)(?:[ \t]+#+)?[ \t]*$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^\s*(?:[-*+]|\d{1,3}[.)])\s+\S")]
    private static partial Regex ListItem();

    [GeneratedRegex(@"[\p{L}\p{N}][\p{L}\p{N}'’\-]*")]
    private static partial Regex Word();

    private sealed record Line(int Start, int Length, int Level, string Title, bool IsListItem);
}
