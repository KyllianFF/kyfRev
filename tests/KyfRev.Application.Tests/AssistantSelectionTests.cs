using KyfRev.Application.Model;

namespace KyfRev.Application.Tests;

/// <summary>Un passage choisi (rangée 47B) : ce qui part, la lecture de la réponse, et ce qu'elle donne une fois prise.</summary>
[TestClass]
public sealed class AssistantSelectionTests
{
    private const string Paragraph = "Avec la méthode router-on-a-stick, un seul port du routeur est relié au switch en trunk.";

    [TestMethod]
    public void The_passage_is_the_selection_when_it_stands_once_in_its_paragraph()
    {
        var chosen = AssistantSelection.Of(" un seul port ", Paragraph + "\r\n");
        Assert.AreEqual(("un seul port", Paragraph, false), (chosen!.Text, chosen.Paragraph, chosen.IsWhole));

        Assert.IsTrue(AssistantSelection.Of(null, Paragraph)!.IsWhole, "sans sélection : le paragraphe du curseur");
        Assert.IsTrue(AssistantSelection.Of("le", "le chat et le chien")!.IsWhole, "deux occurrences : rien ne dit laquelle");
        Assert.IsTrue(AssistantSelection.Of("absent", Paragraph)!.IsWhole, "une sélection que le paragraphe n'écrit pas ainsi");
        Assert.IsNull(AssistantSelection.Of("x", " \n"));
        Assert.IsNull(AssistantSelection.Of("x", null));
    }

    [TestMethod]
    public void Defining_is_for_one_to_three_words()
    {
        Assert.IsTrue(AssistantSelection.CanDefine(AssistantSelection.Of("**router-on-a-stick**", "Avec **router-on-a-stick**, un port.")!));
        Assert.AreEqual("router-on-a-stick", AssistantSelection.Term(AssistantSelection.Of("**router-on-a-stick**", "Avec **router-on-a-stick**, un port.")!));
        Assert.IsTrue(AssistantSelection.CanDefine(new AssistantPassage("switch de niveau", Paragraph)));
        Assert.IsFalse(AssistantSelection.CanDefine(new AssistantPassage("un seul port du routeur", Paragraph)));
        Assert.IsFalse(AssistantSelection.CanDefine(new AssistantPassage("deux\nlignes", Paragraph)));
        Assert.IsFalse(AssistantSelection.CanDefine(new AssistantPassage(new string('a', 81), Paragraph)));
        Assert.IsFalse(AssistantSelection.CanDefine(new AssistantPassage("**", Paragraph)));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSelection.CanDefine(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSelection.Term(null!));
    }

    [TestMethod]
    public void The_request_carries_the_passage_its_paragraph_and_the_action_only()
    {
        var passage = AssistantSelection.Of("un seul port", Paragraph)!;
        var request = AssistantSelection.Request(NamedValues.None, AssistantSelectionAction.Rephrase, passage);

        StringAssert.StartsWith(request.Instructions, AssistantContexts.Instructions(NamedValues.None, AssistantContextKind.Selection), StringComparison.Ordinal);
        StringAssert.Contains(request.Instructions, "« texte »", StringComparison.Ordinal);
        Assert.AreEqual("Action : reformuler le passage\n\n<passage>\nun seul port\n</passage>\n\n<paragraphe>\n" + Paragraph + "\n</paragraphe>", request.Content);
        Assert.AreEqual(AssistantSelection.Schema, request.Schema);

        var whole = AssistantSelection.Request(NamedValues.None, AssistantSelectionAction.Free, AssistantSelection.Of(null, Paragraph)!, " En deux\nphrases " + new string('x', 600));
        StringAssert.StartsWith(whole.Content, "Action : la demande ci-dessous, appliquée au passage\n\n<demande>\nEn deux phrases xxx", StringComparison.Ordinal);
        Assert.IsFalse(whole.Content.Contains("<paragraphe>", StringComparison.Ordinal), "le passage est tout le paragraphe : il ne part qu'une fois");
        Assert.IsTrue(whole.Content.Length < 700 + Paragraph.Length);

        var formats = AssistantSelection.All.Select(action => AssistantSelection.Request(NamedValues.None, action, passage)).ToList();
        Assert.HasCount(7, formats);
        Assert.HasCount(7, formats.Select(asked => asked.Content.Split('\n')[0]).Distinct().ToList());
        StringAssert.Contains(formats[(int)AssistantSelectionAction.Mask].Instructions, "**…**", StringComparison.Ordinal);
        StringAssert.Contains(formats[(int)AssistantSelectionAction.Define].Instructions, "définition", StringComparison.Ordinal);
        StringAssert.Contains(formats[(int)AssistantSelectionAction.Correct].Instructions, "corrigé", StringComparison.Ordinal);
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSelection.Request(NamedValues.None, AssistantSelectionAction.Rephrase, null!));
    }

    [TestMethod]
    public void The_answer_is_read_as_a_text_or_not_at_all()
    {
        Assert.AreEqual("Un port,\nun trunk.", AssistantSelection.Read("{\"texte\":\"\\nUn port,\\r\\nun trunk.\\n\"}", AssistantSelectionAction.Rephrase));
        Assert.AreEqual("Une ligne, une autre.", AssistantSelection.Read("{\"texte\":\" Une ligne,\\nune autre. \"}", AssistantSelectionAction.Define));
        Assert.IsNull(AssistantSelection.Read("{\"texte\":\" \\n\"}", AssistantSelectionAction.Rephrase));
        Assert.IsNull(AssistantSelection.Read("{\"texte\":3}", AssistantSelectionAction.Rephrase));
        Assert.IsNull(AssistantSelection.Read("{\"autre\":\"x\"}", AssistantSelectionAction.Rephrase));
        Assert.IsNull(AssistantSelection.Read("[]", AssistantSelectionAction.Rephrase));
        Assert.IsNull(AssistantSelection.Read("du texte", AssistantSelectionAction.Rephrase));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSelection.Read(null!, AssistantSelectionAction.Rephrase));
    }

    [TestMethod]
    public void A_taken_answer_replaces_the_passage_in_its_paragraph_or_goes_below()
    {
        var passage = AssistantSelection.Of("un seul port", Paragraph)!;

        Assert.AreEqual(Paragraph.Replace("un seul port", "**un seul port**", StringComparison.Ordinal), AssistantSelection.Replaced(passage, "**un seul port**"));
        Assert.AreEqual("Tout.", AssistantSelection.Replaced(AssistantSelection.Of(null, Paragraph)!, "Tout."));
        Assert.AreEqual(Paragraph + "\n\nEn plus.", AssistantSelection.Below(passage, "En plus."));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSelection.Replaced(null!, "x"));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSelection.Replaced(passage, null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSelection.Below(null!, "x"));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSelection.Below(passage, null!));
    }
}
