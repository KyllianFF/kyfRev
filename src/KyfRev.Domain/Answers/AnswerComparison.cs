using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace KyfRev.Domain.Answers;

/// <summary>
/// La comparaison d'une réponse tapée avec ce qui était masqué (rangée 33A). Ne comptent pas : les majuscules, les accents,
/// les espaces en trop, l'apostrophe droite ou courbe, l'article en tête (« la », « l' »), la ponctuation autour des mots et le
/// point final. Comptent : chaque mot, leur ordre, les chiffres. « Presque » : une seule lettre en trop, en moins ou changée,
/// dans un mot d'au moins cinq lettres, jamais dans un nombre. La comparaison aide à décider ; elle ne décide de rien.
/// </summary>
public static class AnswerComparison
{
    /// <summary>Un mot plus court que cela n'a pas de « presque » : une lettre y change le mot.</summary>
    public const int AlmostMinimumLetters = 5;

    private static readonly FrozenSet<string> Articles = new[] { "LE", "LA", "LES", "UN", "UNE", "DES" }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Compare <paramref name="typed"/> à <paramref name="expected"/>.</summary>
    /// <param name="expected">Ce qui était masqué.</param>
    /// <param name="typed">Ce qui a été tapé.</param>
    public static AnswerCheck Compare(string expected, string typed)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(typed);
        var shown = typed.Trim();
        var want = Words(expected, dropArticle: true);
        var got = Words(shown, dropArticle: true);
        var found = Common(want, got);
        if (Same(want, got))
        {
            return new AnswerCheck(AnswerVerdict.Identical, Plain(shown), null, null, found, want.Count)
            {
                DiffersInForm = !string.Equals(Spaced(shown), Spaced(expected.Trim()), StringComparison.Ordinal),
            };
        }
        if (want.Count == got.Count && Differing(want, got) is [var only])
        {
            if (Almost(expected, want[only], shown, got[only]) is { } almost)
            {
                return almost with { FoundWords = found, ExpectedWords = want.Count };
            }
            return new AnswerCheck(AnswerVerdict.Different, Marked(shown, got[only]), null, new WordGap(WordSlip.Changed, got[only].In(shown), want[only].In(expected)), found, want.Count);
        }
        return Different(expected, want, shown, got, found);
    }

    /// <summary>Une réponse tapée qui n'a pas le même nombre de mots, ou plus d'un mot à part.</summary>
    internal static AnswerCheck Different(string expected, List<Word> want, string shown, List<Word> got, int found)
    {
        if (got.Count == want.Count + 1 && OneMore(got, want) is { } extra)
        {
            return new AnswerCheck(AnswerVerdict.Different, Marked(shown, got[extra]), null, new WordGap(WordSlip.Extra, got[extra].In(shown), null), found, want.Count);
        }
        if (want.Count == got.Count + 1 && OneMore(want, got) is { } missing)
        {
            return new AnswerCheck(AnswerVerdict.Different, Plain(shown), null, new WordGap(WordSlip.Missing, null, want[missing].In(expected)), found, want.Count);
        }
        return new AnswerCheck(AnswerVerdict.Different, Plain(shown), null, null, found, want.Count);
    }

    /// <summary>Le « presque » d'un mot : une seule lettre d'écart, dans un mot assez long et sans chiffre.</summary>
    internal static AnswerCheck? Almost(string expected, Word want, string shown, Word got)
    {
        if (want.Folded.Count(char.IsLetter) < AlmostMinimumLetters || HasDigit(want.Folded) || HasDigit(got.Folded) || SlipOf(want.Folded, got.Folded) is not var (slip, at))
        {
            return null;
        }
        var typedAt = got.Start + at;
        var expectedLetter = at < want.Length ? expected[want.Start + at] : (char?)null;
        var pieces = ImmutableArray.CreateBuilder<AnswerPiece>();
        Add(pieces, shown[..typedAt], AnswerMark.None);
        LetterGap gap;
        switch (slip)
        {
            case LetterSlip.Extra:
                Add(pieces, shown[typedAt].ToString(), AnswerMark.Extra);
                Add(pieces, shown[(typedAt + 1)..], AnswerMark.None);
                gap = new LetterGap(slip, shown[typedAt], null);
                break;
            case LetterSlip.Missing:
                Add(pieces, expectedLetter.ToString()!, AnswerMark.Missing);
                Add(pieces, shown[typedAt..], AnswerMark.None);
                gap = new LetterGap(slip, null, expectedLetter);
                break;
            default:
                Add(pieces, shown[typedAt].ToString(), AnswerMark.Extra);
                Add(pieces, expectedLetter.ToString()!, AnswerMark.Missing);
                Add(pieces, shown[(typedAt + 1)..], AnswerMark.None);
                gap = new LetterGap(slip, shown[typedAt], expectedLetter);
                break;
        }
        return new AnswerCheck(AnswerVerdict.Almost, pieces.ToImmutable(), gap, null, 0, 0);
    }

    /// <summary>L'écart d'une seule lettre entre deux mots, et où il est ; rien s'il y en a plus d'une.</summary>
    internal static (LetterSlip Slip, int At)? SlipOf(string want, string got)
    {
        var at = 0;
        while (at < want.Length && at < got.Length && want[at] == got[at])
        {
            at++;
        }
        if (got.Length == want.Length + 1)
        {
            return string.Equals(got.Remove(at, 1), want, StringComparison.Ordinal) ? (LetterSlip.Extra, at) : null;
        }
        if (got.Length + 1 == want.Length)
        {
            return string.Equals(want.Remove(at, 1), got, StringComparison.Ordinal) ? (LetterSlip.Missing, at) : null;
        }
        return got.Length == want.Length && at < want.Length && string.Equals(want[(at + 1)..], got[(at + 1)..], StringComparison.Ordinal) ? (LetterSlip.Changed, at) : null;
    }

    /// <summary>Un mot de la réponse : sa forme comparée, et sa place dans le texte d'où il vient.</summary>
    /// <param name="Folded">Sans majuscules ni accents, apostrophe droite.</param>
    /// <param name="Start">Son début dans le texte.</param>
    /// <param name="Length">Sa longueur dans le texte.</param>
    internal readonly record struct Word(string Folded, int Start, int Length)
    {
        /// <summary>Le mot tel qu'il est écrit dans <paramref name="text"/>.</summary>
        public string In(string text) => text.Substring(Start, Length);
    }

    /// <summary>Les mots d'un texte, sans la ponctuation qui les entoure ; l'article en tête ne compte pas.</summary>
    internal static List<Word> Words(string text, bool dropArticle)
    {
        var words = new List<Word>();
        var i = 0;
        while (i < text.Length)
        {
            while (i < text.Length && char.IsWhiteSpace(text[i]))
            {
                i++;
            }
            var start = i;
            while (i < text.Length && !char.IsWhiteSpace(text[i]))
            {
                i++;
            }
            var (from, to) = (start, i);
            while (from < to && IsEdge(text[from]))
            {
                from++;
            }
            while (to > from && IsEdge(text[to - 1]))
            {
                to--;
            }
            if (to > from)
            {
                words.Add(new Word(Fold(text.AsSpan(from, to - from)), from, to - from));
            }
        }
        if (dropArticle && words.Count > 1 && Articles.Contains(words[0].Folded))
        {
            words.RemoveAt(0);
        }
        else if (dropArticle && words.Count > 0 && words[0].Folded is ['L', '\'', _, ..])
        {
            words[0] = new Word(words[0].Folded[2..], words[0].Start + 2, words[0].Length - 2);
        }
        return words;
    }

    /// <summary>Un texte sans majuscules ni accents, à l'apostrophe droite : de même longueur, lettre pour lettre.</summary>
    internal static string Fold(ReadOnlySpan<char> text)
    {
        var folded = new StringBuilder(text.Length);
        foreach (var letter in text)
        {
            folded.Append(Fold(letter));
        }
        return folded.ToString();
    }

    private static char Fold(char letter)
    {
        if (letter is '’' or '‘' or 'ʼ' or '`' or '´')
        {
            return '\'';
        }
        var upper = char.ToUpperInvariant(letter);
        if (upper < 128 || char.IsSurrogate(upper))
        {
            return upper;
        }
        var decomposed = upper.ToString().Normalize(NormalizationForm.FormD);
        return decomposed.Length > 0 && CharUnicodeInfo.GetUnicodeCategory(decomposed[0]) != UnicodeCategory.NonSpacingMark ? decomposed[0] : upper;
    }

    /// <summary>La ponctuation qui entoure un mot sans en faire partie.</summary>
    private static bool IsEdge(char letter) => letter is '.' or ',' or ';' or ':' or '!' or '?' or '…' or '«' or '»' or '"' or '“' or '”'
        or '(' or ')' or '[' or ']' or '{' or '}' or ' ' or ' ';

    internal static bool HasDigit(string word) => word.Any(char.IsDigit);

    private static bool Same(List<Word> want, List<Word> got) =>
        want.Count == got.Count && want.Zip(got).All(pair => string.Equals(pair.First.Folded, pair.Second.Folded, StringComparison.Ordinal));

    private static List<int> Differing(List<Word> want, List<Word> got) =>
        [.. Enumerable.Range(0, want.Count).Where(i => !string.Equals(want[i].Folded, got[i].Folded, StringComparison.Ordinal))];

    /// <summary>La place du seul mot de <paramref name="longer"/> qui n'est pas dans <paramref name="shorter"/> ; rien s'il n'y en a pas un seul.</summary>
    internal static int? OneMore<T>(List<T> longer, List<T> shorter, Func<T, string> key)
    {
        var at = 0;
        while (at < shorter.Count && string.Equals(key(longer[at]), key(shorter[at]), StringComparison.Ordinal))
        {
            at++;
        }
        for (var i = at; i < shorter.Count; i++)
        {
            if (!string.Equals(key(longer[i + 1]), key(shorter[i]), StringComparison.Ordinal))
            {
                return null;
            }
        }
        return at;
    }

    private static int? OneMore(List<Word> longer, List<Word> shorter) => OneMore(longer, shorter, word => word.Folded);

    /// <summary>Les mots attendus retrouvés dans la réponse, dans leur ordre : la plus longue suite commune.</summary>
    internal static int Common<T>(IReadOnlyList<T> want, IReadOnlyList<T> got, Func<T, string> key)
    {
        var previous = new int[got.Count + 1];
        var current = new int[got.Count + 1];
        for (var i = 1; i <= want.Count; i++)
        {
            for (var j = 1; j <= got.Count; j++)
            {
                current[j] = string.Equals(key(want[i - 1]), key(got[j - 1]), StringComparison.Ordinal) ? previous[j - 1] + 1 : Math.Max(previous[j], current[j - 1]);
            }
            (previous, current) = (current, previous);
        }
        return previous[got.Count];
    }

    private static int Common(List<Word> want, List<Word> got) => Common(want, got, word => word.Folded);

    /// <summary>Un texte aux espaces resserrés.</summary>
    private static string Spaced(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    internal static ImmutableArray<AnswerPiece> Plain(string shown) => shown.Length == 0 ? [] : [new AnswerPiece(shown, AnswerMark.None)];

    /// <summary>La réponse, le mot qui fait l'écart barré et encadré.</summary>
    internal static ImmutableArray<AnswerPiece> Marked(string shown, Word word) => Marked(shown, word.Start, word.Length);

    internal static ImmutableArray<AnswerPiece> Marked(string shown, int start, int length)
    {
        var pieces = ImmutableArray.CreateBuilder<AnswerPiece>();
        Add(pieces, shown[..start], AnswerMark.None);
        Add(pieces, shown.Substring(start, length), AnswerMark.Extra);
        Add(pieces, shown[(start + length)..], AnswerMark.None);
        return pieces.ToImmutable();
    }

    private static void Add(ImmutableArray<AnswerPiece>.Builder pieces, string text, AnswerMark mark)
    {
        if (text.Length > 0)
        {
            pieces.Add(new AnswerPiece(text, mark));
        }
    }
}
