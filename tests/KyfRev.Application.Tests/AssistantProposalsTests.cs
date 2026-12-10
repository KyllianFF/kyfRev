using KyfRev.Application.Model;

namespace KyfRev.Application.Tests;

[TestClass]
public sealed class AssistantProposalsTests
{
    private const string Sheet = "# Routage\n\nLe routage inter-VLAN c'est quand on fait passer le trafic.\n\nOn utilise l'encapsulation 802.1Q et des SVI.\n";

    private static string Answer(params (string Kind, string Excerpt, string Text, string Reason)[] entries) =>
        "{\"propositions\":[" + string.Join(",", entries.Select(entry =>
            $"{{\"famille\":{Json(entry.Kind)},\"extrait\":{Json(entry.Excerpt)},\"propose\":{Json(entry.Text)},\"raison\":{Json(entry.Reason)}}}")) + "]}";

    private static string Json(string text) => System.Text.Json.JsonSerializer.Serialize(text);

    [TestMethod]
    public void The_request_carries_the_instructions_the_format_the_schema_and_the_sheet_as_data()
    {
        var custom = AssistantContexts.With(NamedValues.None, AssistantContextKind.AboutMe, "Je débute.");

        var request = AssistantProposals.Request(custom, "Routage", Sheet);

        StringAssert.StartsWith(request.Instructions, AssistantContexts.Instructions(custom, AssistantContextKind.Sheet), StringComparison.Ordinal);
        StringAssert.EndsWith(request.Instructions, AssistantProposals.Format, StringComparison.Ordinal);
        Assert.AreEqual("Titre de la fiche : Routage\n\n<fiche>\n" + Sheet + "\n</fiche>", request.Content);
        Assert.AreEqual(AssistantProposals.Schema, request.Schema);
        using var schema = System.Text.Json.JsonDocument.Parse(AssistantProposals.Schema);
        Assert.AreEqual("object", schema.RootElement.GetProperty("type").GetString());
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantProposals.Request(custom, null!, Sheet));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantProposals.Request(custom, "Routage", null!));
    }

    [TestMethod]
    public void The_four_families_are_read_and_each_gives_its_text_once_accepted()
    {
        var read = AssistantProposals.Read(
            Answer(
                ("reformulation", "c'est quand on fait passer le trafic", "fait passer le trafic", "Plus court.\nSans répétition."),
                ("masquer", "l'encapsulation 802.1Q", "l'encapsulation ==802.1Q==", "À retrouver."),
                ("definir", " SVI ", "interface virtuelle d'un switch de niveau 3", "Jamais expliqué."),
                ("manque", "des SVI.", "Limite : un seul lien.", "À vérifier.")),
            Sheet)!;

        CollectionAssert.AreEqual(
            new[] { AssistantProposalKind.Rewrite, AssistantProposalKind.Mask, AssistantProposalKind.Define, AssistantProposalKind.Gap },
            read.Select(proposal => proposal.Kind).ToArray());
        Assert.AreEqual("Plus court. Sans répétition.", read[0].Reason);
        Assert.AreEqual("SVI", read[2].Excerpt);

        Assert.AreEqual(Sheet.Replace("c'est quand on fait passer le trafic", "fait passer le trafic", StringComparison.Ordinal), AssistantProposals.Apply(Sheet, read[0]));
        Assert.AreEqual(Sheet.Replace("802.1Q", "**802.1Q**", StringComparison.Ordinal), AssistantProposals.Apply(Sheet, read[1]));
        StringAssert.EndsWith(AssistantProposals.Apply(Sheet, read[2])!, "## Lexique\n\n- **SVI** : interface virtuelle d'un switch de niveau 3\n", StringComparison.Ordinal);
        Assert.AreEqual(Sheet.Replace("des SVI.", "des SVI.\n\nLimite : un seul lien.", StringComparison.Ordinal), AssistantProposals.Apply(Sheet, read[3]));
        Assert.AreEqual("des SVI.\n\nLimite : un seul lien.", AssistantProposals.Replacement(read[3]));
        Assert.AreEqual(read[0].Text, AssistantProposals.Replacement(read[0]));
    }

    [TestMethod]
    public void What_does_not_point_at_the_sheet_is_left_out()
    {
        var read = AssistantProposals.Read(
            Answer(
                ("reformulation", "absent de la fiche", "x", "r"),
                ("reformulation", "le trafic", "le trafic", "identique"),
                ("reformulation", "  ", "x", "extrait vide"),
                ("reformulation", "le trafic", " ", "texte vide"),
                ("autre", "le trafic", "x", "famille inconnue"),
                ("definir", "Le routage inter-VLAN c'est quand on fait passer le trafic.\n\nOn utilise l'encapsulation 802.1Q et des SVI", "x", "trop long"),
                ("definir", "Routage\n\nLe", "x", "sur deux lignes"),
                ("masquer", "des SVI", "des ==interfaces==", "change les mots : une reformulation"),
                ("reformulation", "des SVI", "encore", "en double"),
                ("manque", "des SVI.", "des SVI.", "un ajout peut répéter"),
                ("reformulation", "le trafic", "les trames", new string('r', 400))),
            Sheet)!;

        Assert.HasCount(3, read);
        Assert.AreEqual((AssistantProposalKind.Rewrite, "des SVI", "des **interfaces**"), (read[0].Kind, read[0].Excerpt, read[0].Text));
        Assert.AreEqual(AssistantProposalKind.Gap, read[1].Kind);
        Assert.AreEqual(300, read[2].Reason.Length);
    }

    [TestMethod]
    public void Only_bold_hides_so_a_highlight_from_the_assistant_becomes_bold()
    {
        const string marked = "Texte avec a == b et ==déjà== ici.\n\nLe routage fait passer le trafic.\n";
        var read = AssistantProposals.Read(
            Answer(
                ("masquer", "fait passer le trafic", "fait passer le ==trafic==", "r"),
                ("reformulation", "Le routage", "Le ==routage== inter-VLAN, si a == b", "r"),
                ("reformulation", "avec a == b et ==déjà== ici", "avec ==déjà== là", "l'extrait a déjà ces signes : rien n'est changé")),
            marked)!;

        Assert.AreEqual((AssistantProposalKind.Mask, "fait passer le **trafic**"), (read[0].Kind, read[0].Text));
        Assert.AreEqual("Le **routage** inter-VLAN, si a == b", read[1].Text);
        Assert.AreEqual("avec ==déjà== là", read[2].Text);
        StringAssert.Contains(AssistantProposals.Format, "**…**", StringComparison.Ordinal);
        Assert.DoesNotContain("==", AssistantProposals.Format + AssistantContexts.DefaultOf(AssistantContextKind.Common));
    }

    [TestMethod]
    public void At_most_eight_proposals_are_kept()
    {
        var sheet = string.Join("\n\n", Enumerable.Range(0, 12).Select(rank => $"Paragraphe {rank:00}."));
        var answer = Answer([.. Enumerable.Range(0, 12).Select(rank => ("reformulation", $"Paragraphe {rank:00}.", $"Bloc {rank}.", "r"))]);

        Assert.HasCount(AssistantProposals.Maximum, AssistantProposals.Read(answer, sheet)!);
    }

    [TestMethod]
    [DataRow("pas du JSON")]
    [DataRow("[]")]
    [DataRow("{}")]
    [DataRow("{\"propositions\":3}")]
    public void An_answer_of_another_shape_is_not_read(string answer) => Assert.IsNull(AssistantProposals.Read(answer, Sheet));

    [TestMethod]
    public void Odd_entries_are_skipped_and_a_changed_sheet_refuses_the_proposal()
    {
        var read = AssistantProposals.Read("{\"propositions\":[3,{\"famille\":7,\"extrait\":null},{\"famille\":\"reformulation\",\"extrait\":\"le trafic\",\"propose\":\"les trames\",\"raison\":4}]}", Sheet)!;

        Assert.HasCount(1, read);
        Assert.AreEqual(string.Empty, read[0].Reason);
        Assert.IsNull(AssistantProposals.Apply("Une autre fiche.", read[0]), "l'extrait n'y est plus");
        Assert.IsNull(AssistantProposals.Apply(Sheet, read[0] with { Excerpt = string.Empty }));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantProposals.Read(null!, Sheet));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantProposals.Read("{}", null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantProposals.Apply(null!, read[0]));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantProposals.Apply(Sheet, null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantProposals.Replacement(null!));
    }

    [TestMethod]
    public void The_window_before_sending_shows_until_the_person_says_not_to_ask_again()
    {
        var allowed = new MachinePreferences { AssistantEnabled = true, AssistantVaults = NamedValues.None.With(@"C:\Coffre", AssistantAccess.Allowed) };
        var silent = allowed with { AssistantVaults = allowed.AssistantVaults.With(@"C:\Coffre", AssistantAccess.Silent) };

        Assert.IsTrue(AssistantAccess.AsksBeforeSending(allowed, @"C:\Coffre"));
        Assert.IsFalse(AssistantAccess.AsksBeforeSending(silent, @"C:\Coffre"));
        Assert.IsTrue(AssistantAccess.IsAllowed(silent, @"C:\Coffre"), "ne plus demander n'ôte pas l'accord");
        Assert.IsTrue(AssistantAccess.AsksBeforeSending(silent, string.Empty));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantAccess.AsksBeforeSending(null!, @"C:\Coffre"));
    }
}
