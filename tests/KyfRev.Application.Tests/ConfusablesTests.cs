using KyfRev.Application.Model;
using KyfRev.Application.Tests.Support;
using KyfRev.Application.Text;
using KyfRev.Application.UseCases;

namespace KyfRev.Application.Tests;

/// <summary>
/// Les notions à ne pas confondre (rangée 33E) : la fiche des groupes, lue et écrite comme une fiche ordinaire, les membres
/// retrouvés par leurs liens, la séance rangée pour que les notions d'un groupe se suivent, et leur comparaison.
/// </summary>
[TestClass]
public sealed class ConfusablesTests
{
    private const string Written = "## Routage dynamique\n- [[OSPF]]\n- [[EIGRP]]\n- [[RIP]]\n\n## Ports d'un switch\n- [[Port d'accès]]\n- [[Port trunk]]\n";

    private static readonly string[] Routing = ["OSPF", "EIGRP", "RIP"];

    private static readonly string[] Compared = ["OSPF", "EIGRP", "« Protocole de routage RIP »"];

    [TestMethod]
    public void The_groups_sheet_is_read_as_written()
    {
        var groups = ConfusableGroups.Read(Written);
        Assert.HasCount(2, groups);
        Assert.AreEqual("Routage dynamique", groups[0].Name);
        CollectionAssert.AreEqual(Routing, groups[0].Links.Select(link => link.Target).ToArray());
        Assert.IsTrue(groups[0].BringsOthers);
        Assert.AreEqual("Port trunk", groups[1].Links[1].Target);

        var mixed = ConfusableGroups.Read("# Notions\n\nIntro.\n\n## Mitose\r\n<!-- kyfrev seulement-dues -->\r\n* [[Biologie/Mitose|la mitose]]\r\n- [[Méiose#Prophase]] « la  prophase\tI »\r\n- pas un lien\r\n## Vide\n\n### Sous-titre\n- [[X]]\n");
        Assert.HasCount(1, mixed, "un titre sans lien n'est pas un groupe ; un sous-titre ne commence rien");
        Assert.IsFalse(mixed[0].BringsOthers);
        Assert.AreEqual("Biologie/Mitose", mixed[0].Links[0].Target);
        Assert.IsNull(mixed[0].Links[0].Passage);
        Assert.AreEqual(("Méiose", "la prophase I"), (mixed[0].Links[1].Target, mixed[0].Links[1].Passage));
        Assert.IsNull(ConfusableGroups.LinkOf("- [[ ]]"));
        Assert.AreEqual("- [[Mitose]] « la prophase I »", ConfusableGroups.LineOf("Mitose", "la prophase\nI"));
        Assert.AreEqual("- [[OSPF]]", ConfusableGroups.LineOf(" OSPF ", null));
    }

    [TestMethod]
    public void A_group_is_written_in_its_place_and_nothing_else_changes()
    {
        string[] two = ["- [[A]]", "- [[B]]"];
        Assert.AreEqual("## G\n- [[A]]\n- [[B]]\n", ConfusableGroups.WithGroup(string.Empty, null, "G", two, bringsOthers: true));
        Assert.AreEqual("Intro\n\n## G\n<!-- kyfrev seulement-dues -->\n- [[A]]\n- [[B]]\n", ConfusableGroups.WithGroup("Intro\n", null, "G", two, bringsOthers: false));
        Assert.AreEqual("Intro\n\n## G\n- [[A]]\n- [[B]]\n", ConfusableGroups.WithGroup("Intro", null, "G", two, bringsOthers: true));
        Assert.AreEqual("Intro\n\n## G\n- [[A]]\n- [[B]]\n", ConfusableGroups.WithGroup("Intro\n\n", null, "G", two, bringsOthers: true));

        var replaced = ConfusableGroups.WithGroup(Written, "Routage dynamique", "Routage", ["- [[OSPF]]", "- [[RIP]]"], bringsOthers: true);
        Assert.AreEqual("## Routage\n- [[OSPF]]\n- [[RIP]]\n\n## Ports d'un switch\n- [[Port d'accès]]\n- [[Port trunk]]\n", replaced, "le groupe change à sa place, la ligne vide qui le suit reste");
        var last = ConfusableGroups.WithGroup(Written, null, "ports d'un switch", two, bringsOthers: false);
        Assert.AreEqual("## Routage dynamique\n- [[OSPF]]\n- [[EIGRP]]\n- [[RIP]]\n\n## ports d'un switch\n<!-- kyfrev seulement-dues -->\n- [[A]]\n- [[B]]\n", last, "le même titre, sans égard à la casse : remplacé");
        Assert.AreEqual("## G\r\n- [[A]]\r\n- [[B]]\r\n## H\r\n- [[C]]", ConfusableGroups.WithGroup("## G\r\n- [[X]]\r\n## H\r\n- [[C]]", null, "G", two, bringsOthers: true), "les fins de ligne suivent");
        Assert.AreEqual("## G\n- [[A]]\n- [[B]]\n", ConfusableGroups.WithGroup("## G\n- [[X]]", null, "G", two, bringsOthers: true));
    }

    [TestMethod]
    public void A_group_is_declared_in_an_ordinary_note_and_its_links_lead_to_sheets_passages_and_definitions()
    {
        using var folder = new TestFolder();
        using var test = Opened(folder);
        var app = test.App;
        var (ospf, eigrp, rip, access) = Network(app);
        Assert.IsEmpty(app.Confusables.Groups().Value, "pas de fiche : pas de groupe");
        Assert.IsNull(app.Confusables.GroupsSheet().Value);

        var members = new[] { ospf, eigrp, rip };
        var sheet = app.Confusables.Save(null, " Routage dynamique ", members, bringsOthers: true).Value;
        var opened = app.Sheets.Open(sheet).Value;
        Assert.AreEqual((ConfusableGroups.SheetTitle, string.Empty), (opened.Title, opened.Folder), "à la racine des fiches");
        Assert.IsTrue(opened.Review.IsNote, "une simple note : elle ne se révise pas");
        Assert.AreEqual("## Routage dynamique\n- [[OSPF]]\n- [[EIGRP]]\n- [[Routage]] « Protocole de routage RIP »\n", opened.Body.TrimStart('\n'));
        Assert.AreEqual(sheet, app.Confusables.GroupsSheet().Value);

        var groups = app.Confusables.Groups().Value;
        Assert.HasCount(1, groups);
        CollectionAssert.AreEqual(members, groups[0].Members.ToArray(), "chaque lien mène à son membre");
        Assert.AreEqual("Routage dynamique", app.Confusables.GroupOf(ItemKind.Passage, eigrp.Id).Value!.Name);
        Assert.IsNull(app.Confusables.GroupOf(ItemKind.Sheet, access.Id).Value);

        // Un second groupe, avec une fiche ; puis le premier renommé, à sa place.
        var trunk = app.Sheets.Create("Réseau", "Port trunk", null).Value;
        var trunkMember = app.Confusables.Member(ItemKind.Sheet, trunk, trunk).Value!;
        Assert.AreEqual(new ConfusableMember(ConfusableKind.Sheet, trunk, trunk, "Port trunk", "Réseau"), trunkMember);
        Assert.AreEqual(sheet, app.Confusables.Save(null, "Ports", [access, trunkMember], bringsOthers: false).Value);
        Assert.AreEqual(sheet, app.Confusables.Save("Routage dynamique", "Routage", [ospf, rip], bringsOthers: true).Value);
        Assert.AreEqual("## Routage\n- [[OSPF]]\n- [[Routage]] « Protocole de routage RIP »\n\n## Ports\n<!-- kyfrev seulement-dues -->\n- [[Port d'accès]]\n- [[Port trunk]]\n", app.Sheets.Open(sheet).Value.Body.TrimStart('\n'));

        // Une ligne écrite à la main qui ne mène à rien reste écrite.
        var body = app.Sheets.Open(sheet).Value;
        Assert.IsTrue(app.Editing.Save(sheet, body.Body.Replace("- [[OSPF]]\n", "- [[OSPF]]\n- [[Fiche disparue]]\n", StringComparison.Ordinal), body.Fingerprint, 1).Succeeded);
        var routing = app.Confusables.Groups().Value[0];
        Assert.AreEqual("- [[Fiche disparue]]", routing.Unresolved.Single());
        Assert.AreEqual(sheet, app.Confusables.Save("Routage", "Routage", [ospf, eigrp], bringsOthers: true).Value);
        StringAssert.StartsWith(app.Sheets.Open(sheet).Value.Body.TrimStart('\n'), "## Routage\n- [[OSPF]]\n- [[EIGRP]]\n- [[Fiche disparue]]\n", StringComparison.Ordinal);

        Assert.IsFalse(app.Confusables.Save(null, "Seul", [ospf], bringsOthers: true).Succeeded, "deux notions au moins");
        Assert.IsFalse(app.Confusables.Save(null, "  ", members, bringsOthers: true).Succeeded, "un nom");
        Assert.IsNull(app.Confusables.Member(ItemKind.Sheet, "f_inconnue", "f_inconnue").Value);
        Assert.IsNull(app.Confusables.Member(ItemKind.Passage, "a_inconnue", access.Id).Value);
    }

    [TestMethod]
    public void Candidates_come_from_definitions_sheets_and_passages()
    {
        using var folder = new TestFolder();
        using var test = Opened(folder);
        var app = test.App;
        var (_, eigrp, rip, _) = Network(app);
        Assert.IsEmpty(app.Confusables.Candidates("  ", CancellationToken.None).Value);
        var found = app.Confusables.Candidates("eigrp", CancellationToken.None).Value;
        Assert.AreEqual(eigrp, found[0], "la définition d'abord");
        var routing = app.Confusables.Candidates("routage", CancellationToken.None).Value;
        Assert.IsTrue(routing.Any(member => member.Kind == ConfusableKind.Sheet && member.Label == "Routage"));
        Assert.IsTrue(routing.Any(member => member == rip), "un passage, cité");
        Assert.AreEqual("« Protocole de routage RIP »", rip.Label);
    }

    [TestMethod]
    public void A_session_keeps_the_notions_of_a_group_together_and_compares_them()
    {
        using var folder = new TestFolder();
        using var test = Opened(folder);
        var app = test.App;
        var (ospf, eigrp, rip, access) = Network(app);
        app.Confusables.Save(null, "Routage dynamique", [ospf, eigrp, rip], bringsOthers: true).Value.ToString();

        var other = new SessionItem(ItemKind.Sheet, access.Id, access.Id);
        var dueRip = new SessionItem(ItemKind.Passage, rip.Id, rip.SheetId);
        var dueOspf = new SessionItem(ItemKind.Passage, ospf.Id, ospf.SheetId);
        var arranged = app.Confusables.Arrange([other, dueRip, dueOspf]).Value;
        Assert.HasCount(5, arranged);
        Assert.AreEqual(other, arranged[0], "hors groupe : rien ne change");
        Assert.AreEqual(dueOspf with { Group = "Routage dynamique" }, arranged[1], "dans l'ordre du groupe");
        Assert.AreEqual(new SessionItem(ItemKind.Passage, eigrp.Id, eigrp.SheetId) { Group = "Routage dynamique", Companion = true }, arranged[2], "EIGRP n'est pas due : elle vient sans compter");
        Assert.AreEqual(dueRip with { Group = "Routage dynamique" }, arranged[3]);
        Assert.AreEqual(SessionItem.ComparisonOf("Routage dynamique"), arranged[4]);
        Assert.AreEqual(dueRip, arranged[3].Plain);

        var compared = app.Confusables.Compare("routage DYNAMIQUE").Value;
        Assert.AreEqual(("Routage dynamique", "Réseau"), (compared.Group, compared.Folder));
        CollectionAssert.AreEqual(Compared, compared.Notions.Select(notion => notion.Label).ToArray());
        Assert.AreEqual("Protocole à état de liens.", compared.Notions[0].Text);
        Assert.AreEqual("Protocole de routage RIP\nSauts, 15 au plus.", compared.Notions[2].Text, "un passage et son commentaire");
        Assert.IsFalse(app.Confusables.Compare("Inconnu").Succeeded);
    }

    [TestMethod]
    public void Only_the_due_notions_follow_one_another_when_the_group_says_so()
    {
        var a = new ConfusableMember(ConfusableKind.Sheet, "a", "a", "A", string.Empty);
        var b = new ConfusableMember(ConfusableKind.Sheet, "b", "b", "B", string.Empty);
        var c = new ConfusableMember(ConfusableKind.Sheet, "c", "c", "C", string.Empty);
        var onlyDue = new ConfusableGroup("G", [a, b, c], BringsOthers: false);
        static SessionItem Item(string id) => new(ItemKind.Sheet, id, id);
        var x = Item("x");

        var arranged = ConfusableUseCases.Arrange([Item("c"), x, Item("a")], [onlyDue]);
        CollectionAssert.AreEqual(new[] { Item("a") with { Group = "G" }, Item("c") with { Group = "G" }, SessionItem.ComparisonOf("G"), x }, arranged.ToArray());
        CollectionAssert.AreEqual(new[] { Item("a"), x }, ConfusableUseCases.Arrange([Item("a"), x], [onlyDue]).ToArray(), "seule dans la séance : rien ne change");
        CollectionAssert.AreEqual(new[] { Item("a"), x }, ConfusableUseCases.Arrange([Item("a"), x, Item("a")], []).ToArray(), "un élément ne vient qu'une fois");

        // Un élément de deux groupes vient avec le premier ; le second groupe se range avec ce qui reste.
        var second = new ConfusableGroup("H", [a, c], BringsOthers: true);
        var both = ConfusableUseCases.Arrange([Item("a"), Item("b")], [onlyDue, second]);
        CollectionAssert.AreEqual(new[] { Item("a") with { Group = "G" }, Item("b") with { Group = "G" }, SessionItem.ComparisonOf("G") }, both.ToArray());
    }

    /// <summary>Rangée 32C : le réglage de ce poste, borné, et ce qui reste à faire d'une séance qui revoit ses oublis.</summary>
    [TestMethod]
    public void Relearning_follows_the_computer_and_counts_what_comes_back()
    {
        Assert.AreEqual(RelearnRules.Default, RelearnRules.Of(new MachinePreferences()));
        Assert.IsFalse(RelearnRules.Off.Enabled);
        Assert.AreEqual(new RelearnRules(false, 5, 1), RelearnRules.Of(new MachinePreferences { RelearnInSession = false, RelearnReturns = 12, RelearnMaximum = -3 }));
        Assert.ThrowsExactly<ArgumentNullException>(() => RelearnRules.Of(null!));

        var item = new SessionItem(ItemKind.Passage, "p", "f") { Group = "G", Companion = true };
        var session = new StudySession("C", new DateOnly(2026, 10, 1), [item], 1, 1, 0, 0, TimeSpan.Zero, ActiveRecall: true);
        Assert.IsFalse(session.HasMore);
        Assert.IsTrue((session with { ToRelearn = [new RelearnItem(item.Plain, 1)] }).HasMore);
        Assert.AreEqual(new SessionItem(ItemKind.Passage, "p", "f"), item.Plain);
    }

    private static (ConfusableMember Ospf, ConfusableMember Eigrp, ConfusableMember Rip, ConfusableMember Access) Network(KyfRevApplication app)
    {
        var routing = app.Sheets.Create("Réseau", "Routage", null).Value;
        var ospf = app.Annotations.CreateDefinition(routing, Anchor("OSPF"), new Definition("OSPF", "Protocole à état de liens.")).Value;
        var eigrp = app.Annotations.CreateDefinition(routing, Anchor("EIGRP"), new Definition("EIGRP", "Vecteur de distance avancé.")).Value;
        var rip = app.Annotations.Create(routing, Anchor("Protocole de routage RIP"), "Sauts, 15 au plus.").Value;
        var access = app.Sheets.Create("Réseau", "Port d'accès", null).Value;
        return (
            new ConfusableMember(ConfusableKind.Definition, ospf, routing, "OSPF", "Réseau"),
            new ConfusableMember(ConfusableKind.Definition, eigrp, routing, "EIGRP", "Réseau"),
            new ConfusableMember(ConfusableKind.Passage, rip, routing, "« Protocole de routage RIP »", "Réseau"),
            new ConfusableMember(ConfusableKind.Sheet, access, access, "Port d'accès", "Réseau"));
    }

    private static Anchor Anchor(string exact) => new(exact, string.Empty, string.Empty, 0, exact.Length, [], 1, "sha256:aa");

    private static TestApplication Opened(TestFolder folder)
    {
        var test = new TestApplication(FakeTime.AtLocal(2026, 10, 1, 9, 0));
        Assert.IsNull(test.App.Vaults.Create(folder.Vault).OpenError);
        return test;
    }
}
