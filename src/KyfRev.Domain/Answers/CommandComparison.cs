using System.Collections.Immutable;

namespace KyfRev.Domain.Answers;

/// <summary>
/// La comparaison d'une ligne de commande tapée (rangée 33B), comme sur l'équipement : les mots de la table des abréviations
/// valent leur forme complète, des deux côtés (« sh run » vaut « show running-config », « int g0/1 » vaut « interface
/// GigabitEthernet0/1 »), les majuscules ne comptent pas, les numéros et les adresses comptent toujours. Un mot qui a l'air
/// d'une abréviation du mot attendu sans être dans la table donne « presque », et la réponse le dit.
/// </summary>
public static class CommandComparison
{
    /// <summary>Compare la commande <paramref name="typed"/> à <paramref name="expected"/>.</summary>
    /// <param name="expected">La commande masquée.</param>
    /// <param name="typed">Ce qui a été tapé.</param>
    /// <param name="table">La table des abréviations du coffre.</param>
    public static AnswerCheck Compare(string expected, string typed, CommandAbbreviations table)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(typed);
        ArgumentNullException.ThrowIfNull(table);
        var shown = typed.Trim();
        var typedTokens = Tokens(shown);
        var (want, _) = Expand(Tokens(expected), table);
        var (got, used) = Expand(typedTokens, table);
        var found = AnswerComparison.Common(want, got, word => word.Key);
        if (want.Count == got.Count && want.Zip(got).All(pair => pair.First.Key == pair.Second.Key))
        {
            return new AnswerCheck(used.IsEmpty ? AnswerVerdict.Identical : AnswerVerdict.Accepted, AnswerComparison.Plain(shown), null, null, found, want.Count) { Used = used };
        }
        if (want.Count == got.Count && Enumerable.Range(0, want.Count).Where(i => want[i].Key != got[i].Key).ToList() is [var only])
        {
            var token = typedTokens[got[only].Token];
            var word = new AnswerComparison.Word(got[only].Key, token.Start, token.Text.Length);
            var wanted = new AnswerComparison.Word(want[only].Key, 0, want[only].Text.Length);
            // Seul un mot tapé tel quel a une lettre d'écart ou l'air d'une abréviation : une abréviation de la table est déjà remplacée.
            var asTyped = got[only].Key.Length == token.Text.Length;
            if (asTyped && AnswerComparison.Almost(want[only].Text, wanted, shown, word) is { } almost)
            {
                return almost with { FoundWords = found, ExpectedWords = want.Count, Used = used };
            }
            if (asTyped && StartsWithoutTable(want[only].Key, got[only].Key))
            {
                return new AnswerCheck(AnswerVerdict.Almost, AnswerComparison.Marked(shown, token.Start, token.Text.Length), null, new WordGap(WordSlip.NotInTable, token.Text, want[only].Text), found, want.Count) { Used = used };
            }
            return new AnswerCheck(AnswerVerdict.Different, AnswerComparison.Marked(shown, token.Start, token.Text.Length), null, new WordGap(WordSlip.Changed, token.Text, want[only].Text), found, want.Count) { Used = used };
        }
        if (got.Count == want.Count + 1 && AnswerComparison.OneMore(got, want, word => word.Key) is { } extra)
        {
            var token = typedTokens[got[extra].Token];
            return new AnswerCheck(AnswerVerdict.Different, AnswerComparison.Marked(shown, token.Start, token.Text.Length), null, new WordGap(WordSlip.Extra, token.Text, null), found, want.Count) { Used = used };
        }
        if (want.Count == got.Count + 1 && AnswerComparison.OneMore(want, got, word => word.Key) is { } missing)
        {
            return new AnswerCheck(AnswerVerdict.Different, AnswerComparison.Plain(shown), null, new WordGap(WordSlip.Missing, null, want[missing].Text), found, want.Count) { Used = used };
        }
        return new AnswerCheck(AnswerVerdict.Different, AnswerComparison.Plain(shown), null, null, found, want.Count) { Used = used };
    }

    /// <summary>Un mot de la commande, tel qu'il est écrit, et sa place.</summary>
    internal readonly record struct Token(string Text, int Start);

    /// <summary>Un mot de la commande une fois les abréviations remplacées : sa forme comparée, son texte et le mot tapé d'où il vient.</summary>
    internal readonly record struct Expanded(string Key, string Text, int Token);

    internal static List<Token> Tokens(string text)
    {
        var tokens = new List<Token>();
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
            if (i > start)
            {
                tokens.Add(new Token(text[start..i], start));
            }
        }
        return tokens;
    }

    /// <summary>
    /// Les mots d'une commande, les abréviations de la table remplacées par leur forme complète : d'abord les plus longues
    /// (« conf t » avant « conf »), puis le nom d'une interface collé à son numéro (« g0/1 »).
    /// </summary>
    internal static (List<Expanded> Words, ImmutableArray<UsedAbbreviation> Used) Expand(List<Token> tokens, CommandAbbreviations table)
    {
        var words = new List<Expanded>();
        var used = ImmutableArray.CreateBuilder<UsedAbbreviation>();
        var i = 0;
        while (i < tokens.Count)
        {
            var taken = 0;
            for (var count = Math.Min(table.LongestShort, tokens.Count - i); count > 0 && taken == 0; count--)
            {
                var shortForm = tokens.Skip(i).Take(count).Select(token => token.Text).ToList();
                if (table.FullOf(shortForm) is { } full)
                {
                    words.AddRange(CommandAbbreviations.Split(full).Select(word => new Expanded(word.ToUpperInvariant(), word, i)));
                    used.Add(new UsedAbbreviation(string.Join(' ', shortForm), full));
                    taken = count;
                }
            }
            if (taken == 0 && Glued(tokens[i].Text) is var (letters, rest) && table.FullOf([letters]) is { } name)
            {
                words.Add(new Expanded((name + rest).ToUpperInvariant(), name + rest, i));
                used.Add(new UsedAbbreviation(tokens[i].Text, name + rest));
                taken = 1;
            }
            if (taken == 0)
            {
                words.Add(new Expanded(tokens[i].Text.ToUpperInvariant(), tokens[i].Text, i));
                taken = 1;
            }
            i += taken;
        }
        return (words, used.ToImmutable());
    }

    /// <summary>Un nom suivi d'un numéro, collés (« g0/1 ») : le nom et le numéro ; rien pour un autre mot.</summary>
    internal static (string Letters, string Number)? Glued(string token)
    {
        var at = 0;
        while (at < token.Length && char.IsAsciiLetter(token[at]))
        {
            at++;
        }
        return at > 0 && at < token.Length && char.IsAsciiDigit(token[at]) ? (token[..at], token[at..]) : null;
    }

    /// <summary>
    /// Le mot tapé a l'air d'une abréviation du mot attendu, sans être dans la table : plus court, de la même initiale, ses
    /// lettres dans l'ordre du mot (« bre » pour « brief », « gi0/1 » pour « GigabitEthernet0/1 »), le même numéro.
    /// </summary>
    private static bool StartsWithoutTable(string want, string got)
    {
        var (wantLetters, wantRest) = Glued(want) ?? (want, string.Empty);
        var (gotLetters, gotRest) = Glued(got) ?? (got, string.Empty);
        return gotLetters.Length > 0 && gotLetters.Length < wantLetters.Length && !AnswerComparison.HasDigit(gotLetters) && gotLetters[0] == wantLetters[0]
            && InOrder(wantLetters, gotLetters) && string.Equals(wantRest, gotRest, StringComparison.Ordinal);
    }

    /// <summary>Les lettres de <paramref name="part"/> se trouvent dans <paramref name="word"/>, dans le même ordre.</summary>
    private static bool InOrder(string word, string part)
    {
        var at = 0;
        foreach (var letter in word)
        {
            if (at < part.Length && part[at] == letter)
            {
                at++;
            }
        }
        return at == part.Length;
    }
}
