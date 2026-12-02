using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;

namespace KyfRev.Application.Text;

/// <summary>Ce qui distingue une partie d'une copie à l'autre.</summary>
public enum MergePartKind
{
    /// <summary>La même sur les deux postes : gardée sans rien demander.</summary>
    Same,

    /// <summary>Elle diffère : à régler.</summary>
    Different,

    /// <summary>Seulement sur ce poste.</summary>
    OnlyHere,

    /// <summary>Seulement dans la copie.</summary>
    OnlyCopy,
}

/// <summary>Ce qu'on garde d'une partie.</summary>
public enum MergeChoice
{
    /// <summary>Rien n'est encore choisi : « Fusionner » attend.</summary>
    Unresolved,

    /// <summary>Celle de ce poste (« gardée » pour une partie qui n'est qu'ici).</summary>
    Here,

    /// <summary>Celle de la copie (« reprise » pour une partie qui n'est que dans la copie).</summary>
    Copy,

    /// <summary>Les deux : celle de ce poste, puis le texte de la copie.</summary>
    BothHereFirst,

    /// <summary>Les deux : celle de la copie, puis le texte de ce poste.</summary>
    BothCopyFirst,

    /// <summary>Un texte écrit à la main.</summary>
    Hand,

    /// <summary>Laissée de côté : une partie qui n'est que d'un côté ne passe pas dans la fiche.</summary>
    Leave,
}

/// <summary>Une partie d'un côté : son titre, son texte (titre compris) et la longueur de sa ligne de titre.</summary>
/// <param name="Title">Le titre ; vide pour un début sans titre.</param>
/// <param name="Text">Le texte, de son titre au début de la partie suivante.</param>
/// <param name="HeadingLength">La longueur de la ligne de titre, fin de ligne comprise (0 sans titre).</param>
public sealed record MergeSide(string Title, string Text, int HeadingLength)
{
    /// <summary>Le texte sans la ligne de titre, ni les blancs autour : ce qu'on compare et ce qu'on montre.</summary>
    public string Body => Text[HeadingLength..].Trim('\r', '\n', ' ', '\t');
}

/// <summary>Une partie de la fiche à fusionner, avec ses deux côtés.</summary>
/// <param name="Index">Sa place, à partir de 0 (l'en-tête).</param>
/// <param name="Title">Son titre, celui de ce poste s'il existe.</param>
/// <param name="Kind">Ce qui la distingue.</param>
/// <param name="Here">Elle, sur ce poste ; rien si elle n'y est pas.</param>
/// <param name="Copy">Elle, dans la copie ; rien si elle n'y est pas.</param>
/// <param name="IsHeader">L'en-tête de la fiche (identifiant, titre, étiquettes) : ni « les deux », ni « laisser ».</param>
public sealed record MergePart(int Index, string Title, MergePartKind Kind, MergeSide? Here, MergeSide? Copy, bool IsHeader = false)
{
    /// <summary>Ce qui est choisi sans rien demander : la partie identique, ou celle qui n'est que d'un côté ; une différence attend.</summary>
    public MergeChoice DefaultChoice => Kind switch
    {
        MergePartKind.Same or MergePartKind.OnlyHere => MergeChoice.Here,
        MergePartKind.OnlyCopy => MergeChoice.Copy,
        _ => MergeChoice.Unresolved,
    };

    /// <summary>Ce choix a un sens pour cette partie.</summary>
    public bool Allows(MergeChoice choice) => (Kind, choice) switch
    {
        (_, MergeChoice.Unresolved) => false,
        (MergePartKind.Same, _) => choice == MergeChoice.Here,
        (MergePartKind.OnlyHere, _) => choice is MergeChoice.Here or MergeChoice.Leave or MergeChoice.Hand,
        (MergePartKind.OnlyCopy, _) => choice is MergeChoice.Copy or MergeChoice.Leave or MergeChoice.Hand,
        _ when IsHeader => choice is MergeChoice.Here or MergeChoice.Copy or MergeChoice.Hand,
        _ => choice != MergeChoice.Leave,
    };

    /// <summary>Le texte de la partie dans la fiche fusionnée, pour ce choix ; <paramref name="hand"/> est celui écrit à la main.</summary>
    public string TextOf(MergeChoice choice, string? hand = null)
    {
        var side = Here ?? Copy!;
        return choice switch
        {
            MergeChoice.Here => Here!.Text,
            MergeChoice.Copy => Copy!.Text,
            MergeChoice.BothHereFirst => SheetMerge.Join(Here!.Text, Copy!.Body),
            MergeChoice.BothCopyFirst => SheetMerge.Join(Copy!.Text, Here!.Body),
            MergeChoice.Hand when IsHeader => SheetMerge.Line(hand ?? string.Empty),
            MergeChoice.Hand => SheetMerge.Join(side.Text[..side.HeadingLength], (hand ?? string.Empty).Trim('\r', '\n'), side.Text),
            _ => string.Empty,
        };
    }
}

/// <summary>
/// Fusionner deux copies d'une fiche (rangée 37A) : l'en-tête, puis les parties que font ses titres (comme pour « Découper la
/// fiche ») ; les parties se retrouvent d'une copie à l'autre par leur titre. La fiche fusionnée se compose partie par partie,
/// dans l'ordre, avec ce qui a été choisi pour chacune.
/// </summary>
public static partial class SheetMerge
{
    /// <summary>Les parties des deux copies, rapprochées : l'en-tête d'abord, puis le corps dans l'ordre.</summary>
    public static ImmutableArray<MergePart> Parts(string here, string copy)
    {
        ArgumentNullException.ThrowIfNull(here);
        ArgumentNullException.ThrowIfNull(copy);
        var (hereHeader, hereBody) = SplitHeader(here);
        var (copyHeader, copyBody) = SplitHeader(copy);
        var parts = ImmutableArray.CreateBuilder<MergePart>();
        parts.Add(Pair(0, new MergeSide(string.Empty, hereHeader, 0), new MergeSide(string.Empty, copyHeader, 0), header: true));
        var level = CommonLevel(hereBody, copyBody);
        var mine = SplitAt(hereBody, level);
        var theirs = SplitAt(copyBody, level);
        // Le début, avant le premier titre : une partie à lui si l'un des deux côtés y dit quelque chose.
        if (!string.IsNullOrWhiteSpace(mine[0].Text) || !string.IsNullOrWhiteSpace(theirs[0].Text))
        {
            parts.Add(Pair(parts.Count, mine[0], theirs[0]));
        }
        else if (mine.Count > 1 && theirs.Count > 1)
        {
            mine[1] = Prefixed(mine[0].Text, mine[1]);
            theirs[1] = Prefixed(theirs[0].Text, theirs[1]);
        }
        else
        {
            parts.Add(Pair(parts.Count, mine[0], theirs[0]));
        }
        foreach (var (left, right) in Align([.. mine.Skip(1)], [.. theirs.Skip(1)]))
        {
            parts.Add(Pair(parts.Count, left, right));
        }
        return parts.ToImmutable();
    }

    /// <summary>La fiche fusionnée : chaque partie, dans l'ordre, avec ce qui a été choisi ; une partie sans choix n'y est pas encore.</summary>
    public static string Compose(IReadOnlyList<MergePart> parts, IReadOnlyList<MergeChoice> choices, IReadOnlyList<string?> hands)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(hands);
        var text = new StringBuilder();
        for (var index = 0; index < parts.Count; index++)
        {
            var piece = parts[index].TextOf(choices[index], hands[index]);
            if (piece.Length == 0)
            {
                continue;
            }
            if (text.Length > 0 && text[^1] != '\n')
            {
                text.Append('\n');
            }
            text.Append(piece);
        }
        return text.ToString();
    }

    /// <summary>Le nombre de parties qui diffèrent d'une copie à l'autre.</summary>
    public static int Differences(string here, string copy) => Parts(here, copy).Count(part => part.Kind != MergePartKind.Same);

    /// <summary>
    /// Un texte suivi d'un autre, séparés d'une ligne vide ; la fin garde les lignes vides de <paramref name="ending"/> (le
    /// premier texte, par défaut), pour que la partie suivante reste détachée.
    /// </summary>
    internal static string Join(string first, string then, string? ending = null)
    {
        var start = first.TrimEnd('\r', '\n', ' ', '\t');
        var model = ending ?? first;
        var tail = model[model.TrimEnd('\r', '\n', ' ', '\t').Length..];
        tail = tail.Contains('\n', StringComparison.Ordinal) ? tail.TrimStart(' ', '\t') : "\n";
        if (then.Length == 0)
        {
            return start.Length == 0 ? string.Empty : start + tail;
        }
        return start.Length == 0 ? then.TrimEnd('\r', '\n') + tail : $"{start}\n\n{then.TrimEnd('\r', '\n')}{tail}";
    }

    /// <summary>Le texte, terminé par une fin de ligne.</summary>
    internal static string Line(string text) => text.Length == 0 || text.EndsWith('\n') ? text : text + "\n";

    private static MergeSide Prefixed(string start, MergeSide side) => side with { Text = start + side.Text, HeadingLength = side.HeadingLength + start.Length };

    private static MergePart Pair(int index, MergeSide? here, MergeSide? copy, bool header = false)
    {
        var kind = (here, copy) switch
        {
            (null, _) => MergePartKind.OnlyCopy,
            (_, null) => MergePartKind.OnlyHere,
            _ when Normalized(here.Text) == Normalized(copy.Text) => MergePartKind.Same,
            _ => MergePartKind.Different,
        };
        var title = here is { Title.Length: > 0 } ? here.Title : copy?.Title ?? string.Empty;
        return new MergePart(index, title, kind, here, copy, header);
    }

    /// <summary>Deux textes qui ne diffèrent que par leurs fins de ligne et les blancs en fin de partie sont les mêmes.</summary>
    private static string Normalized(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n', ' ', '\t');

    /// <summary>
    /// Les parties des deux côtés, face à face : celles qui ont le même titre, dans l'ordre (la plus longue suite commune) ;
    /// entre deux rencontres, autant de parties de chaque côté se font face (un titre changé), le reste n'est que d'un côté.
    /// </summary>
    private static List<(MergeSide? Here, MergeSide? Copy)> Align(List<MergeSide> mine, List<MergeSide> theirs)
    {
        var lengths = Table(mine.Count + 1, theirs.Count + 1);
        for (var i = mine.Count - 1; i >= 0; i--)
        {
            for (var j = theirs.Count - 1; j >= 0; j--)
            {
                lengths[i][j] = mine[i].Title == theirs[j].Title ? lengths[i + 1][j + 1] + 1 : Math.Max(lengths[i + 1][j], lengths[i][j + 1]);
            }
        }
        var pairs = new List<(MergeSide?, MergeSide?)>();
        var (onlyMine, onlyTheirs) = (new List<MergeSide>(), new List<MergeSide>());
        void Flush()
        {
            if (onlyMine.Count == onlyTheirs.Count)
            {
                pairs.AddRange(onlyMine.Zip(onlyTheirs, (left, right) => ((MergeSide?)left, (MergeSide?)right)));
            }
            else
            {
                pairs.AddRange(onlyMine.Select(left => ((MergeSide?)left, (MergeSide?)null)));
                pairs.AddRange(onlyTheirs.Select(right => ((MergeSide?)null, (MergeSide?)right)));
            }
            onlyMine.Clear();
            onlyTheirs.Clear();
        }
        var (a, b) = (0, 0);
        while (a < mine.Count || b < theirs.Count)
        {
            if (a < mine.Count && b < theirs.Count && mine[a].Title == theirs[b].Title)
            {
                Flush();
                pairs.Add((mine[a++], theirs[b++]));
            }
            else if (b >= theirs.Count || (a < mine.Count && lengths[a + 1][b] >= lengths[a][b + 1]))
            {
                onlyMine.Add(mine[a++]);
            }
            else
            {
                onlyTheirs.Add(theirs[b++]);
            }
        }
        Flush();
        return pairs;
    }

    /// <summary>Un tableau de longueurs, en tableaux de tableaux.</summary>
    internal static int[][] Table(int rows, int columns)
    {
        var table = new int[rows][];
        for (var row = 0; row < rows; row++)
        {
            table[row] = new int[columns];
        }
        return table;
    }

    /// <summary>L'en-tête YAML (entre deux lignes « --- », fins de ligne comprises) et le corps.</summary>
    private static (string Header, string Body) SplitHeader(string text)
    {
        var first = text.IndexOf('\n', StringComparison.Ordinal);
        if (first < 0 || text[..first].TrimEnd('\r') != "---")
        {
            return (string.Empty, text);
        }
        for (var start = first + 1; start < text.Length;)
        {
            var end = text.IndexOf('\n', start);
            var next = end < 0 ? text.Length : end + 1;
            if (text[start..(end < 0 ? text.Length : end)].TrimEnd('\r') == "---")
            {
                return (text[..next], text[next..]);
            }
            start = next;
        }
        return (string.Empty, text);
    }

    /// <summary>Le premier niveau de titre qu'au moins un des deux corps emploie deux fois : les deux se coupent au même niveau.</summary>
    private static int CommonLevel(string here, string copy)
    {
        var (mine, theirs) = (Headings(here), Headings(copy));
        return Enumerable.Range(1, 6).FirstOrDefault(level => mine.Count(heading => heading.Level == level) >= 2 || theirs.Count(heading => heading.Level == level) >= 2);
    }

    /// <summary>Le corps coupé à ses titres de ce niveau : le début (avant le premier titre) puis une partie par titre.</summary>
    private static List<MergeSide> SplitAt(string body, int level)
    {
        var bounds = level == 0 ? [] : Headings(body).Where(heading => heading.Level == level).ToList();
        if (bounds.Count == 0)
        {
            return [new MergeSide(Headings(body).FirstOrDefault()?.Title ?? string.Empty, body, 0)];
        }
        var start = body[..bounds[0].Start];
        var parts = new List<MergeSide> { new(Headings(start).FirstOrDefault()?.Title ?? string.Empty, start, 0) };
        for (var i = 0; i < bounds.Count; i++)
        {
            var end = i == bounds.Count - 1 ? body.Length : bounds[i + 1].Start;
            parts.Add(new MergeSide(bounds[i].Title, body[bounds[i].Start..end], bounds[i].Length));
        }
        return parts;
    }

    /// <summary>Les titres d'un texte, hors des blocs de code.</summary>
    private static List<Heading> Headings(string body)
    {
        var headings = new List<Heading>();
        char? fence = null;
        for (var start = 0; start < body.Length;)
        {
            var end = body.IndexOf('\n', start);
            var next = end < 0 ? body.Length : end + 1;
            var line = body[start..(end < 0 ? body.Length : end)].TrimEnd('\r');
            var trimmed = line.TrimStart();
            if (trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal))
            {
                fence = fence is null ? trimmed[0] : fence == trimmed[0] ? null : fence;
            }
            else if (fence is null && HeadingLine().Match(line) is { Success: true } match)
            {
                headings.Add(new Heading(start, next - start, match.Groups[1].Length, match.Groups[2].Value.Trim()));
            }
            start = next;
        }
        return headings;
    }

    [GeneratedRegex(@"^ {0,3}(#{1,6})[ \t]+(.*?)(?:[ \t]+#+)?[ \t]*$")]
    private static partial Regex HeadingLine();

    private sealed record Heading(int Start, int Length, int Level, string Title);
}
