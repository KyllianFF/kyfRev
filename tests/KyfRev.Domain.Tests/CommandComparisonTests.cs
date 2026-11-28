using CsCheck;
using KyfRev.Domain.Answers;

namespace KyfRev.Domain.Tests;

/// <summary>Les commandes abrégées, comparées avec la table du coffre (rangée 33B), et les listes dans l'ordre (rangée 33C).</summary>
[TestClass]
public sealed class CommandComparisonTests
{
    private static readonly CommandAbbreviations Ios = CommandAbbreviations.Read(CommandAbbreviations.CiscoIosSheet)!;

    private static string Shown(AnswerCheck check) =>
        string.Concat(check.Typed.Select(piece => piece.Mark == AnswerMark.Extra ? $"[{piece.Text}]" : piece.Text));

    [TestMethod]
    public void The_table_is_read_under_its_line_and_its_header_does_not_count()
    {
        Assert.AreEqual(24, Ios.Entries.Length);
        Assert.AreEqual(new UsedAbbreviation("sh", "show"), Ios.Entries[0]);
        Assert.AreEqual(new UsedAbbreviation("conf t", "configure terminal"), Ios.Entries.Single(entry => entry.Full == "configure terminal"));
        Assert.AreEqual(2, Ios.LongestShort);

        var table = CommandAbbreviations.Read("# Mes abréviations\r\n\r\n  <!--kyfrev abreviations-->\r\n<!-- kyfrev tableau theme=foret -->\r\n\r\n| Court | Long |\r\n|:--|--:|\r\n| sh | show |\r\n| | vide |\r\n| seul |\r\n| `sh` | `doublon` |\r\n\r\n| x | y |\r\n")!;
        Assert.HasCount(2, table.Entries, "la ligne vide et la case seule ne comptent pas ; le tableau s'arrête à la ligne vide");
        Assert.AreEqual("show", CommandComparison.Expand(CommandComparison.Tokens("SH"), table).Words.Single().Text, "le premier abrégé l'emporte");

        Assert.IsNull(CommandAbbreviations.Read("| sh | show |\n"), "sans la ligne, ce n'est pas la table");
        Assert.IsNull(CommandAbbreviations.Read("Texte <!-- kyfrev abreviations -->\n| a | b |\n|---|---|\n| sh | show |"));
        Assert.IsEmpty(CommandAbbreviations.Read("<!-- kyfrev abreviations -->\n\nPas de tableau.")!.Entries);
        Assert.IsEmpty(CommandAbbreviations.Empty.Entries);
        Assert.AreEqual(0, CommandAbbreviations.Empty.LongestShort);
    }

    [TestMethod]
    [DataRow("show running-config", "sh run", "sh=show|run=running-config")]
    [DataRow("configure terminal", "conf t", "conf t=configure terminal")]
    [DataRow("interface GigabitEthernet0/1", "int g0/1", "int=interface|g0/1=GigabitEthernet0/1")]
    [DataRow("ip address 10.0.0.1 255.255.255.0", "ip add 10.0.0.1 255.255.255.0", "ip add=ip address")]
    [DataRow("show ip interface brief", "SH IP INT BR", "SH=show|INT=interface|BR=brief")]
    [DataRow("int g0/1", "interface GigabitEthernet0/1", "")]
    public void An_abbreviation_of_the_table_is_accepted_and_said(string expected, string typed, string used)
    {
        var check = CommandComparison.Compare(expected, typed, Ios);

        Assert.AreEqual(used.Length == 0 ? AnswerVerdict.Identical : AnswerVerdict.Accepted, check.Verdict);
        Assert.IsTrue(check.IsFound);
        Assert.AreEqual(used, string.Join('|', check.Used.Select(entry => $"{entry.Abbreviated}={entry.Full}")));
        Assert.AreEqual(typed, check.TypedText);
    }

    [TestMethod]
    public void A_command_typed_in_full_is_identical_whatever_the_case()
    {
        var check = CommandComparison.Compare("show running-config", "Show Running-Config", Ios);

        Assert.AreEqual(AnswerVerdict.Identical, check.Verdict);
        Assert.IsEmpty(check.Used);
    }

    [TestMethod]
    public void Numbers_and_addresses_always_count()
    {
        var check = CommandComparison.Compare("interface GigabitEthernet0/1", "int g0/2", Ios);

        Assert.AreEqual(AnswerVerdict.Different, check.Verdict);
        Assert.AreEqual(new WordGap(WordSlip.Changed, "g0/2", "GigabitEthernet0/1"), check.Word);
        Assert.AreEqual("int [g0/2]", Shown(check));
        Assert.AreEqual(AnswerVerdict.Different, CommandComparison.Compare("ip address 10.0.0.1 255.255.255.0", "ip add 10.0.0.2 255.255.255.0", Ios).Verdict);
    }

    [TestMethod]
    public void A_word_too_many_is_struck_through()
    {
        var check = CommandComparison.Compare("no shutdown", "no shut g0/1", Ios);

        Assert.AreEqual(AnswerVerdict.Different, check.Verdict);
        Assert.AreEqual(new WordGap(WordSlip.Extra, "g0/1", null), check.Word);
        Assert.AreEqual("no shut [g0/1]", Shown(check));

        var missing = CommandComparison.Compare("ip address 10.0.0.1 255.255.255.0", "ip add 10.0.0.1", Ios);
        Assert.AreEqual(new WordGap(WordSlip.Missing, null, "255.255.255.0"), missing.Word);
        Assert.AreEqual(AnswerVerdict.Different, CommandComparison.Compare("show ip interface brief", "sh run conf", Ios).Verdict);
    }

    [TestMethod]
    public void An_abbreviation_missing_from_the_table_is_almost()
    {
        var check = CommandComparison.Compare("show ip interface brief", "sh ip int bre", Ios);

        Assert.AreEqual(AnswerVerdict.Almost, check.Verdict);
        Assert.IsTrue(check.IsFound);
        Assert.AreEqual(new WordGap(WordSlip.NotInTable, "bre", "brief"), check.Word);
        Assert.AreEqual("sh ip int [bre]", Shown(check));

        Assert.AreEqual(AnswerVerdict.Different, CommandComparison.Compare("show ip interface brief", "sh ip int rb", Ios).Verdict, "pas la même initiale");
        Assert.AreEqual(AnswerVerdict.Different, CommandComparison.Compare("show ip interface brief", "sh ip int bz", Ios).Verdict, "une lettre qui n'est pas dans le mot");
        var glued = CommandComparison.Compare("interface GigabitEthernet0/1", "interface gig0/1", Ios);
        Assert.AreEqual(AnswerVerdict.Almost, glued.Verdict);
        Assert.AreEqual(AnswerVerdict.Different, CommandComparison.Compare("interface GigabitEthernet0/1", "interface gig0/2", Ios).Verdict, "le numéro compte");
        Assert.AreEqual(new WordGap(WordSlip.NotInTable, "sh", "show"), CommandComparison.Compare("show", "sh", CommandAbbreviations.Empty).Word, "sans table, un abrégé n'est pas accepté");
    }

    [TestMethod]
    public void A_letter_slip_in_a_long_keyword_is_almost_too()
    {
        var check = CommandComparison.Compare("interface GigabitEthernet0/1", "interfce g0/1", Ios);

        Assert.AreEqual(AnswerVerdict.Almost, check.Verdict);
        Assert.AreEqual(new LetterGap(LetterSlip.Missing, null, 'a'), check.Letter);
        Assert.AreEqual(AnswerVerdict.Different, CommandComparison.Compare("show ip interface briefs", "sh ip int br", Ios).Verdict, "une abréviation remplacée n'a pas de lettre d'écart");
    }

    [TestMethod]
    public void Any_command_typed_as_written_is_identical_and_any_entry_of_the_table_is_accepted()
    {
        var word = Gen.Char["abcdefghijklmnopqrstuvwxyz0123456789-/."].Array[1, 10].Select(letters => new string(letters));
        word.Array[1, 6].Sample(words =>
        {
            var command = string.Join(' ', words);
            var check = CommandComparison.Compare(command, command, Ios);
            Assert.IsTrue(check.Verdict is AnswerVerdict.Identical or AnswerVerdict.Accepted, command);
            Assert.AreEqual(check.ExpectedWords, check.FoundWords);
        });
        foreach (var entry in Ios.Entries)
        {
            var check = CommandComparison.Compare(entry.Full, entry.Abbreviated, Ios);
            Assert.IsTrue(check.Verdict is AnswerVerdict.Accepted or AnswerVerdict.Identical, entry.Abbreviated);
        }
    }

    [TestMethod]
    public void A_glued_name_is_cut_before_its_number()
    {
        Assert.AreEqual(("g", "0/1"), CommandComparison.Glued("g0/1"));
        Assert.IsNull(CommandComparison.Glued("show"));
        Assert.IsNull(CommandComparison.Glued("0/1"));
        Assert.IsNull(CommandComparison.Glued("g-1"));
    }

    [TestMethod]
    [DataRow("Discover — le client cherche un serveur", "Discover")]
    [DataRow("Offer – un serveur propose une adresse", "Offer")]
    [DataRow("Request - le client la demande", "Request")]
    [DataRow("Physique", "Physique")]
    [DataRow("Liaison de données", "Liaison de données")]
    [DataRow(" — seulement une explication", " — seulement une explication")]
    [DataRow("Un tiret-court ne coupe pas", "Un tiret-court ne coupe pas")]
    public void Only_what_comes_before_the_dash_is_asked(string text, string asked)
    {
        Assert.AreEqual(asked.Trim(), OrderedItem.Asked(text));
        Assert.AreEqual(asked.Length == text.Length ? text.Length : asked.Length, OrderedItem.AskedLength(text));
    }
}
