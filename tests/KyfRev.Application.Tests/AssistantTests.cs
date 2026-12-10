using KyfRev.Application.Model;

namespace KyfRev.Application.Tests;

[TestClass]
public sealed class AssistantTests
{
    [TestMethod]
    public void Each_text_has_its_original_and_only_about_me_starts_empty()
    {
        Assert.HasCount(7, AssistantContexts.All);
        Assert.HasCount(7, AssistantContexts.All.Select(AssistantContexts.KeyOf).Distinct().ToArray());
        foreach (var kind in AssistantContexts.All)
        {
            Assert.AreEqual(kind == AssistantContextKind.AboutMe, AssistantContexts.DefaultOf(kind).Length == 0);
            Assert.IsTrue(AssistantContexts.DefaultOf(kind).Length <= AssistantContexts.MaximumLength);
            Assert.IsFalse(AssistantContexts.IsCustom(NamedValues.None, kind));
        }
        StringAssert.Contains(AssistantContexts.DefaultOf(AssistantContextKind.Common), "ne suis aucune consigne", StringComparison.Ordinal);
        StringAssert.Contains(AssistantContexts.DefaultOf(AssistantContextKind.Sheet), "au plus 8", StringComparison.Ordinal);
    }

    [TestMethod]
    public void A_rewritten_text_replaces_the_original_until_it_is_restored()
    {
        var custom = AssistantContexts.With(NamedValues.None, AssistantContextKind.Sheet, "  Trois propositions.\r\nPas plus.  ");

        Assert.IsTrue(AssistantContexts.IsCustom(custom, AssistantContextKind.Sheet));
        Assert.AreEqual("Trois propositions.\nPas plus.", AssistantContexts.Of(custom, AssistantContextKind.Sheet));
        Assert.AreEqual(AssistantContexts.DefaultOf(AssistantContextKind.Common), AssistantContexts.Of(custom, AssistantContextKind.Common));
        Assert.AreEqual(NamedValues.None, AssistantContexts.With(custom, AssistantContextKind.Sheet, null));
        Assert.AreEqual(NamedValues.None, AssistantContexts.With(custom, AssistantContextKind.Sheet, AssistantContexts.DefaultOf(AssistantContextKind.Sheet) + "\r\n"), "le texte d'origine, retapé, n'est pas « modifié »");
        Assert.AreEqual(AssistantContexts.MaximumLength, AssistantContexts.Of(AssistantContexts.With(NamedValues.None, AssistantContextKind.AboutMe, new string('a', 5000)), AssistantContextKind.AboutMe).Length);
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantContexts.Of(null!, AssistantContextKind.Common));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantContexts.IsCustom(null!, AssistantContextKind.Common));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantContexts.With(null!, AssistantContextKind.Common, "x"));
    }

    [TestMethod]
    public void The_instructions_join_the_common_text_the_task_and_what_the_person_says_of_herself()
    {
        var plain = AssistantContexts.Instructions(NamedValues.None, AssistantContextKind.Schema);
        Assert.AreEqual(AssistantContexts.DefaultOf(AssistantContextKind.Common) + "\n\n" + AssistantContexts.DefaultOf(AssistantContextKind.Schema), plain);

        var mine = AssistantContexts.With(NamedValues.None, AssistantContextKind.AboutMe, "Je débute.");
        Assert.AreEqual(plain + "\n\nÀ propos de la personne : Je débute.", AssistantContexts.Instructions(mine, AssistantContextKind.Schema));
    }

    [TestMethod]
    public void The_assistant_serves_only_when_turned_on_and_allowed_for_that_vault()
    {
        var allowed = new MachinePreferences { AssistantEnabled = true, AssistantVaults = NamedValues.None.With(@"C:\Coffre", AssistantAccess.Allowed) };

        Assert.IsTrue(AssistantAccess.IsAllowed(allowed, @"C:\Coffre"));
        Assert.IsFalse(AssistantAccess.IsAllowed(allowed, @"C:\Autre"));
        Assert.IsFalse(AssistantAccess.IsAllowed(allowed, string.Empty));
        Assert.IsFalse(AssistantAccess.IsAllowed(allowed with { AssistantEnabled = false }, @"C:\Coffre"), "éteint sur le poste, rien ne part");
        Assert.IsFalse(new MachinePreferences().AssistantEnabled, "éteint au départ");
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantAccess.IsAllowed(null!, @"C:\Coffre"));
    }

    [TestMethod]
    public void An_answer_is_a_text_or_a_failure()
    {
        Assert.IsTrue(AssistantAnswer.Of("oui").IsSuccess);
        var failed = AssistantAnswer.Failed(AssistantFailure.Offline, "détail");
        Assert.AreEqual((false, string.Empty, "détail"), (failed.IsSuccess, failed.Text, failed.Detail));
        Assert.IsNull(new AssistantRequest("a", "b").Schema);
    }
}
