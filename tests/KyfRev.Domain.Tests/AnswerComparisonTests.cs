using CsCheck;
using KyfRev.Domain.Answers;

namespace KyfRev.Domain.Tests;

/// <summary>La comparaison d'une réponse tapée (rangées 33A à 33C).</summary>
[TestClass]
public sealed class AnswerComparisonTests
{
    private static readonly Gen<string> Letters = Gen.Char["abcdefghijklmnopqrstuvwxyzéèàçôû"].Array[1, 9].Select(letters => new string(letters));

    private static readonly Gen<string> Phrase = Letters.Array[1, 6].Select(words => string.Join(' ', words));

    private static string Shown(AnswerCheck check) =>
        string.Concat(check.Typed.Select(piece => piece.Mark switch
        {
            AnswerMark.Extra => $"[{piece.Text}]",
            AnswerMark.Missing => $"_{piece.Text}_",
            _ => piece.Text,
        }));

    [TestMethod]
    [DataRow("la membrane plasmique", "membrane plasmique")]
    [DataRow("Noyau", "noyau")]
    [DataRow("l'ADN", "adn")]
    [DataRow("l’ADN", "l'adn")]
    [DataRow("L'acide désoxyribonucléique.", "  acide   desoxyribonucleique ")]
    [DataRow("une mitochondrie", "Mitochondrie.")]
    [DataRow("« Physique »", "physique")]
    [DataRow("Transport, puis session", "transport puis session")]
    public void What_does_not_count_leaves_the_answer_identical(string expected, string typed)
    {
        var check = AnswerComparison.Compare(expected, typed);

        Assert.AreEqual(AnswerVerdict.Identical, check.Verdict);
        Assert.IsTrue(check.IsFound);
        Assert.IsNull(check.Letter);
        Assert.IsNull(check.Word);
        Assert.AreEqual(typed.Trim(), check.TypedText);
        Assert.AreEqual(check.ExpectedWords, check.FoundWords);
    }

    [TestMethod]
    public void Identical_says_whether_it_was_typed_another_way()
    {
        Assert.IsTrue(AnswerComparison.Compare("Noyau", "noyau").DiffersInForm);
        Assert.IsFalse(AnswerComparison.Compare("Noyau", "  Noyau ").DiffersInForm);
        Assert.IsFalse(AnswerComparison.Compare("la  membrane", "la membrane").DiffersInForm, "les espaces en trop ne se signalent pas");
    }

    [TestMethod]
    public void A_letter_too_many_is_almost_and_is_struck_through()
    {
        var check = AnswerComparison.Compare("la membrane plasmique", "membranne plasmique");

        Assert.AreEqual(AnswerVerdict.Almost, check.Verdict);
        Assert.IsTrue(check.IsFound, "« presque » compte comme retrouvé");
        Assert.AreEqual(new LetterGap(LetterSlip.Extra, 'n', null), check.Letter);
        Assert.AreEqual("membran[n]e plasmique", Shown(check));
        Assert.AreEqual("membranne plasmique", check.TypedText);
        Assert.AreEqual(1, check.FoundWords);
        Assert.AreEqual(2, check.ExpectedWords);
    }

    [TestMethod]
    public void A_missing_or_changed_letter_is_almost_and_shows_the_letter_expected()
    {
        var missing = AnswerComparison.Compare("Mitochondrie", "Mitochndrie");
        Assert.AreEqual(AnswerVerdict.Almost, missing.Verdict);
        Assert.AreEqual(new LetterGap(LetterSlip.Missing, null, 'o'), missing.Letter);
        Assert.AreEqual("Mitoch_o_ndrie", Shown(missing));
        Assert.AreEqual("Mitochndrie", missing.TypedText, "la lettre montrée n'a pas été tapée");

        var changed = AnswerComparison.Compare("Transport", "Transpert");
        Assert.AreEqual(AnswerVerdict.Almost, changed.Verdict);
        Assert.AreEqual(new LetterGap(LetterSlip.Changed, 'e', 'o'), changed.Letter);
        Assert.AreEqual("Transp[e]_o_rt", Shown(changed));

        var last = AnswerComparison.Compare("Physique", "Physiqu");
        Assert.AreEqual(new LetterGap(LetterSlip.Missing, null, 'e'), last.Letter);
        Assert.AreEqual("Physiqu_e_", Shown(last));
    }

    [TestMethod]
    [DataRow("Rein", "Reins", "moins de cinq lettres")]
    [DataRow("Réseau", "Résaux", "deux écarts")]
    [DataRow("Transport", "Tarnsport", "deux lettres échangées")]
    [DataRow("255.255.255.0", "255.255.255.1", "jamais dans un nombre")]
    [DataRow("couche3x", "couche4x", "jamais dans un mot qui a un chiffre")]
    [DataRow("Session", "Présentation", "un autre mot")]
    public void Anything_else_is_different(string expected, string typed, string why)
    {
        Assert.AreEqual(AnswerVerdict.Different, AnswerComparison.Compare(expected, typed).Verdict, why);
    }

    [TestMethod]
    public void A_word_too_many_or_too_few_is_said()
    {
        var extra = AnswerComparison.Compare("membrane plasmique", "membrane très plasmique");
        Assert.AreEqual(new WordGap(WordSlip.Extra, "très", null), extra.Word);
        Assert.AreEqual("membrane [très] plasmique", Shown(extra));

        var missing = AnswerComparison.Compare("membrane plasmique externe", "membrane externe");
        Assert.AreEqual(new WordGap(WordSlip.Missing, null, "plasmique"), missing.Word);
        Assert.AreEqual("membrane externe", Shown(missing));

        var changed = AnswerComparison.Compare("acide désoxyribonucléique", "acide ribonucléique");
        Assert.AreEqual(AnswerVerdict.Different, changed.Verdict);
        Assert.AreEqual(new WordGap(WordSlip.Changed, "ribonucléique", "désoxyribonucléique"), changed.Word);

        var order = AnswerComparison.Compare("organite qui produit l'énergie", "qui organite produit énergie");
        Assert.IsNull(order.Word, "plus d'un mot à part : la phrase compte les mots");
        Assert.AreEqual(4, order.ExpectedWords);
        Assert.AreEqual(2, order.FoundWords, "l'ordre compte");
    }

    [TestMethod]
    public void A_sentence_counts_its_words_found()
    {
        var check = AnswerComparison.Compare("organite qui produit l'énergie de la cellule par respiration", "organite qui fabrique l'énergie de la cellule");

        Assert.AreEqual(AnswerVerdict.Different, check.Verdict);
        Assert.AreEqual(9, check.ExpectedWords);
        Assert.AreEqual(6, check.FoundWords);
    }

    [TestMethod]
    public void An_empty_answer_is_different_and_has_nothing_to_show()
    {
        var check = AnswerComparison.Compare("noyau", "   ");

        Assert.AreEqual(AnswerVerdict.Different, check.Verdict);
        Assert.IsEmpty(check.Typed);
        Assert.AreEqual(string.Empty, check.TypedText);
        Assert.AreEqual(AnswerVerdict.Identical, AnswerComparison.Compare(string.Empty, " ").Verdict);
        Assert.AreEqual(AnswerVerdict.Identical, AnswerComparison.Compare("la", "La").Verdict, "un article seul reste un mot");
        Assert.AreEqual(AnswerVerdict.Identical, AnswerComparison.Compare("l'", "l'").Verdict);
        Assert.AreEqual(AnswerVerdict.Different, AnswerComparison.Compare("l'eau", "lo").Verdict);
    }

    [TestMethod]
    public void Any_text_is_identical_to_itself_however_it_is_cased_or_spaced()
    {
        Phrase.Sample(text =>
        {
            Assert.AreEqual(AnswerVerdict.Identical, AnswerComparison.Compare(text, text).Verdict);
            Assert.AreEqual(AnswerVerdict.Identical, AnswerComparison.Compare(text, $"  {text.ToUpperInvariant().Replace(" ", "   ", StringComparison.Ordinal)}. ").Verdict);
        });
    }

    [TestMethod]
    public void Any_answer_keeps_what_was_typed_and_never_finds_more_than_expected()
    {
        Gen.Select(Phrase, Phrase).Sample((expected, typed) =>
        {
            var check = AnswerComparison.Compare(expected, typed);
            Assert.AreEqual(typed.Trim(), check.TypedText);
            Assert.IsLessThanOrEqualTo(check.ExpectedWords, check.FoundWords);
            Assert.AreNotEqual(AnswerVerdict.Accepted, check.Verdict, "seule une commande est acceptée par la table");
            Assert.AreEqual(check.Verdict == AnswerVerdict.Almost, check.Letter is not null);
        });
    }

    [TestMethod]
    public void One_letter_added_removed_or_changed_in_a_long_word_is_always_almost()
    {
        var word = Gen.Char['a', 'z'].Array[5, 12].Select(letters => new string(letters));
        Gen.Select(word, Gen.Int[0, 12], Gen.Char['a', 'z'], Gen.Int[0, 2]).Sample((expected, at, letter, slip) =>
        {
            var place = at % expected.Length;
            var typed = slip switch
            {
                0 => expected.Insert(place, letter.ToString()),
                1 => expected.Remove(place, 1),
                _ => expected[..place] + letter + expected[(place + 1)..],
            };
            var check = AnswerComparison.Compare(expected, typed);
            var same = string.Equals(typed, expected, StringComparison.Ordinal);
            Assert.AreEqual(same ? AnswerVerdict.Identical : AnswerVerdict.Almost, check.Verdict, $"{expected} / {typed}");
            Assert.AreEqual(typed, check.TypedText);
        });
    }

    [TestMethod]
    public void A_changed_digit_is_never_almost()
    {
        Gen.Select(Gen.Int[0, 255].Array[4], Gen.Int[0, 3], Gen.Int[1, 9]).Sample((bytes, at, change) =>
        {
            var expected = string.Join('.', bytes);
            var other = (int[])bytes.Clone();
            other[at] = (other[at] + change) % 256;
            var typed = string.Join('.', other);
            Assert.AreEqual(string.Equals(typed, expected, StringComparison.Ordinal) ? AnswerVerdict.Identical : AnswerVerdict.Different, AnswerComparison.Compare(expected, typed).Verdict);
        });
    }

    [TestMethod]
    public void The_slip_of_two_words_is_found_where_it_is()
    {
        Assert.AreEqual((LetterSlip.Extra, 7), AnswerComparison.SlipOf("MEMBRANE", "MEMBRANNE"));
        Assert.AreEqual((LetterSlip.Missing, 7), AnswerComparison.SlipOf("MEMBRANE", "MEMBRAN"));
        Assert.IsNull(AnswerComparison.SlipOf("ABCDE", "ABCDE"));
        Assert.IsNull(AnswerComparison.SlipOf("ABCDE", "ABXDY"));
        Assert.IsNull(AnswerComparison.SlipOf("ABCDE", "ABC"));
        Assert.IsNull(AnswerComparison.SlipOf("ABCDE", "ABXCDE1"));
        Assert.IsNull(AnswerComparison.SlipOf("ABCDE", "AXCD"));
    }

    [TestMethod]
    public void Folding_keeps_one_letter_for_one_letter()
    {
        Assert.AreEqual("ELEVE'S ŒUF", AnswerComparison.Fold("élève’s œuf"));
        Gen.String.Sample(text => Assert.AreEqual(text.Length, AnswerComparison.Fold(text).Length));
    }
}
