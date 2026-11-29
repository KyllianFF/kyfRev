using System.Text.RegularExpressions;
using KyfRev.Rendering;

namespace KyfRev.Presentation.Wpf.Editing;

/// <summary>
/// « À réviser dans l'ordre » dans le code Markdown (rangée 33C) : la ligne <c>&lt;!-- kyfrev liste ordre --&gt;</c> juste
/// au-dessus de la liste numérotée du curseur, posée ou retirée. Seule une liste du premier niveau de la fiche est
/// concernée, comme dans le texte mis en forme : une liste rangée dans une autre change celle du dehors, et sous une
/// liste à puces, rien.
/// </summary>
internal static partial class MarkdownEdits
{
    /// <summary>La liste numérotée du curseur se révise dans l'ordre ; rien hors d'une liste numérotée du premier niveau.</summary>
    public static bool? InOrderAt(string text, int position) =>
        OrderedListAt(text, position) is { } list ? list.Mark is not null : null;

    /// <summary>Pose ou retire la ligne au-dessus de la liste numérotée du curseur ; rien hors d'une telle liste.</summary>
    public static TextChange? InOrder(string text, int start, int end)
    {
        if (OrderedListAt(text, start) is not { } list)
        {
            return null;
        }
        if (list.Mark is { } mark)
        {
            // La ligne s'en va avec les lignes vides qui la séparaient de la liste.
            var removed = list.Start - mark;
            return new TextChange(mark, removed, string.Empty, start - removed, end - start);
        }
        var (_, firstEnd) = LineAround(text, list.Start);
        var first = text[list.Start..firstEnd];
        // Sous un paragraphe, la ligne en serait la suite ; collée à une liste qui ne peut pas interrompre un paragraphe
        // (elle ne commence pas à 1, ou son premier point est vide), la liste en serait la suite.
        var above = list.Start == 0 ? null : text[LineAround(text, list.Start - 1).Start..(list.Start - 1)];
        var before = above is null || above.Trim().Length == 0 || HeadingPrefix().IsMatch(above) ? string.Empty : "\n";
        var item = OrderedItem().Match(first);
        var after = item.Groups[1].Value.TrimStart('0') == "1" && first[item.Length..].Trim().Length > 0 ? "\n" : "\n\n";
        var written = before + ReviewMarks.InOrderLine + after;
        return new TextChange(list.Start, 0, written, start + written.Length, end - start);
    }

    /// <summary>
    /// La liste numérotée du premier niveau où est <paramref name="position"/> : le début de sa première ligne, et celui
    /// de la ligne « liste ordre » au-dessus d'elle s'il y en a une. Les lignes se lisent comme CommonMark les lirait, au
    /// plus près : un point numéroté au bord, ce qui est en retrait (suite d'un point, liste rangée dedans), les lignes
    /// vides entre deux points, et la suite paresseuse d'un paragraphe.
    /// </summary>
    private static (int Start, int? Mark)? OrderedListAt(string text, int position)
    {
        var (lineStart, lineEnd) = LineAround(text, position);
        if (text.AsSpan(lineStart, lineEnd - lineStart).IsWhiteSpace())
        {
            return null;
        }
        int? first = null;
        int? current = lineStart;
        while (current is { } start)
        {
            var line = text[start..LineAround(text, start).End];
            (int Start, int End)? above = start == 0 ? null : LineAround(text, start - 1);
            // Une ligne vide d'une liste lâche ne dit rien : celle d'au-dessus décidera. Une barrière de code au bord
            // arrête la liste.
            if (line.Trim().Length > 0)
            {
                if (BulletItem().IsMatch(line) || (!OrderedItem().IsMatch(line) && !char.IsWhiteSpace(line[0]) && !IsLazy(text, line, above)))
                {
                    break;
                }
                if (OrderedItem().IsMatch(line))
                {
                    first = start;
                }
            }
            current = above?.Start;
        }
        // Dans un bloc de code au bord de la fiche, « 1. » n'est que du code ; celui d'un point de liste est en retrait.
        // Le chemin d'ici au premier point n'a passé aucune barrière : il suffit de regarder ses deux bouts.
        if (first is not { } found || (text.Contains("```", StringComparison.Ordinal) || text.Contains("~~~", StringComparison.Ordinal))
            && MarkdownLines.Fences(text).Exists(fence => (text[fence.Start] is '`' or '~') && (Inside(fence, lineStart) || Inside(fence, found))))
        {
            return null;
        }
        return WithMark(text, found);
    }

    private static bool Inside(MarkdownLines.Fence fence, int offset) => fence.Start <= offset && offset <= fence.End;

    /// <summary>Une ligne au bord qui continue le paragraphe de la ligne d'au-dessus.</summary>
    private static bool IsLazy(string text, string line, (int Start, int End)? above) =>
        above is { } previous && text.AsSpan(previous.Start, previous.End - previous.Start).Trim().Length > 0 && !BlockStart().IsMatch(line);

    /// <summary>La liste qui commence à <paramref name="first"/>, et sa ligne « liste ordre » si elle en a une.</summary>
    private static (int Start, int? Mark) WithMark(string text, int first)
    {
        var current = first;
        while (current > 0)
        {
            var (start, end) = LineAround(text, current - 1);
            var line = text[start..end];
            if (line.Trim().Length > 0)
            {
                // La ligne fait un paragraphe à elle seule : au bord de la fiche, sous une ligne vide ou sous un titre.
                var alone = start == 0 || LineAround(text, start - 1) is var (aboveStart, aboveEnd)
                    && (text.AsSpan(aboveStart, aboveEnd - aboveStart).Trim().Length == 0 || HeadingPrefix().IsMatch(text[aboveStart..aboveEnd]));
                return (first, ReviewMarks.IsInOrderLine(line) && alone ? start : null);
            }
            current = start;
        }
        return (first, null);
    }

    /// <summary>
    /// Un point numéroté au bord de la fiche. Plus en retrait, c'est, en pratique, un point rangé dans un autre : CommonMark
    /// en décide d'après la largeur du point d'au-dessus, qu'on n'a pas besoin de mesurer pour s'en approcher.
    /// </summary>
    [GeneratedRegex(@"^ ?(\d{1,9})[.)](?:[ \t]|$)")]
    private static partial Regex OrderedItem();

    [GeneratedRegex(@"^ ?[-*+](?:[ \t]|$)")]
    private static partial Regex BulletItem();

    /// <summary>Ce qui commence un autre bloc, et ne peut donc pas continuer un paragraphe.</summary>
    [GeneratedRegex(@"^ {0,3}(?:#{1,6}(?:[ \t]|$)|>|`{3,}|~{3,}|(?:[-*_][ \t]*){3,}$|\||<div align=)")]
    private static partial Regex BlockStart();
}
