using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;

namespace KyfRev.Application.Text;

/// <summary>Un morceau de texte, et s'il change d'une version à l'autre.</summary>
/// <param name="Text">Le morceau.</param>
/// <param name="Changed">Il n'est pas dans l'autre version.</param>
public sealed record WordRun(string Text, bool Changed);

/// <summary>
/// Les mots qui changent entre deux versions d'un texte (rangée 37A) : la plus longue suite de mots communs, comme
/// <c>diff</c>, mot par mot. Un blanc entre deux mots changés change avec eux, pour qu'un groupe de mots se lise d'un trait.
/// </summary>
public static partial class WordDiff
{
    /// <summary>Au-delà, comparer mot à mot coûterait trop : tout le texte est montré comme changé.</summary>
    private const long MaximumCells = 1_000_000;

    /// <summary>Les morceaux des deux versions, chacun marqué s'il manque à l'autre.</summary>
    public static (ImmutableArray<WordRun> Left, ImmutableArray<WordRun> Right) Of(string left, string right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        var a = Tokens(left);
        var b = Tokens(right);
        var (keptLeft, keptRight) = Common(a, b);
        if (left == right)
        {
            Array.Fill(keptLeft, true);
            Array.Fill(keptRight, true);
        }
        return (Runs(a, keptLeft), Runs(b, keptRight));
    }

    /// <summary>Les mots communs, par la plus longue suite commune ; les blancs n'y comptent pas, ils suivent leurs voisins.</summary>
    private static (bool[] Left, bool[] Right) Common(List<string> a, List<string> b)
    {
        var (left, right) = (new bool[a.Count], new bool[b.Count]);
        var (wordsA, wordsB) = (Words(a, left), Words(b, right));
        if ((long)wordsA.Count * wordsB.Count > MaximumCells)
        {
            return (left, right);
        }
        var lengths = SheetMerge.Table(wordsA.Count + 1, wordsB.Count + 1);
        for (var i = wordsA.Count - 1; i >= 0; i--)
        {
            for (var j = wordsB.Count - 1; j >= 0; j--)
            {
                lengths[i][j] = a[wordsA[i]] == b[wordsB[j]] ? lengths[i + 1][j + 1] + 1 : Math.Max(lengths[i + 1][j], lengths[i][j + 1]);
            }
        }
        var (x, y) = (0, 0);
        while (x < wordsA.Count && y < wordsB.Count)
        {
            if (a[wordsA[x]] == b[wordsB[y]])
            {
                left[wordsA[x++]] = true;
                right[wordsB[y++]] = true;
            }
            else if (lengths[x + 1][y] >= lengths[x][y + 1])
            {
                x++;
            }
            else
            {
                y++;
            }
        }
        return (left, right);
    }

    /// <summary>Les places des mots ; les blancs sont gardés d'office.</summary>
    private static List<int> Words(List<string> tokens, bool[] kept)
    {
        var words = new List<int>();
        for (var i = 0; i < tokens.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(tokens[i]))
            {
                kept[i] = true;
            }
            else
            {
                words.Add(i);
            }
        }
        return words;
    }

    private static ImmutableArray<WordRun> Runs(List<string> tokens, bool[] kept)
    {
        var changed = new bool[tokens.Count];
        for (var i = 0; i < tokens.Count; i++)
        {
            changed[i] = !kept[i];
        }
        // Un blanc change s'il est entre deux mots changés ; sinon il ne compte pas.
        for (var i = 0; i < tokens.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(tokens[i]))
            {
                changed[i] = i > 0 && i < tokens.Count - 1 && !kept[i - 1] && !kept[i + 1];
            }
        }
        var runs = ImmutableArray.CreateBuilder<WordRun>();
        var text = new StringBuilder();
        for (var i = 0; i < tokens.Count; i++)
        {
            if (i > 0 && changed[i] != changed[i - 1])
            {
                runs.Add(new WordRun(text.ToString(), changed[i - 1]));
                text.Clear();
            }
            text.Append(tokens[i]);
        }
        if (text.Length > 0)
        {
            runs.Add(new WordRun(text.ToString(), changed[^1]));
        }
        return runs.ToImmutable();
    }

    private static List<string> Tokens(string text) => [.. Token().Matches(text).Select(match => match.Value)];

    [GeneratedRegex(@"[\p{L}\p{N}]+|\s+|[^\p{L}\p{N}\s]")]
    private static partial Regex Token();
}
