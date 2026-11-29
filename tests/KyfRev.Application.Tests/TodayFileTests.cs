using KyfRev.Application.Model;
using KyfRev.Application.Tests.Support;
using KyfRev.Application.Text;
using KyfRev.Application.UseCases;
using KyfRev.Domain.Reviews;

namespace KyfRev.Application.Tests;

/// <summary>
/// <c>Aujourd'hui.md</c> (rangée 35D) : le fichier tel qu'il s'écrit, ses cases relues, ses copies de conflit réunies sans perte,
/// et rien d'enregistré sans réponse.
/// </summary>
[TestClass]
public sealed class TodayFileTests
{
    private static readonly DateOnly Saturday = new(2026, 11, 28);

    private const string Written = """
        # Aujourd'hui, samedi 28 novembre
        <!-- kyfrev aujourdhui 2026-11-28 -->
        3 à réviser · écrit par kyfRev à 7 h 02

        ## Fiches
        - [ ] Fiche 12 — VLAN et trunks · J3 <!-- kyfrev fiche f_12 -->

        ## Passages
        - [ ] « le natif doit être le même… » · Fiche 12 · J1 <!-- kyfrev passage a_1 -->

        <details><summary>Définitions (1)</summary>

        - [ ] **trunk** : lien qui porte plusieurs VLAN · J3 <!-- kyfrev passage a_2 -->

        </details>

        Cochez ce que vous avez révisé : kyfRev le lira à sa prochaine ouverture. Une case barrée, [-], dit « J'avais oublié ».

        """;

    [TestMethod]
    public void The_file_is_written_as_the_board_shows_it()
    {
        var text = TodayFile.Write(
            Saturday,
            new TimeOnly(7, 2),
            [new TodayLine(ItemKind.Sheet, "f_12", "Fiche 12 — VLAN et trunks", "J3")],
            [new TodayLine(ItemKind.Passage, "a_1", "« le natif doit être le même… » · Fiche 12", "J1")],
            [new TodayLine(ItemKind.Passage, "a_2", "**trunk** : lien qui porte plusieurs VLAN", "J3")]);
        Assert.AreEqual(Written.ReplaceLineEndings("\n"), text);
        Assert.AreEqual("# Aujourd'hui, dimanche 29 novembre\n<!-- kyfrev aujourdhui 2026-11-29 -->\n0 à réviser · écrit par kyfRev à 18 h 30\n\nRien à réviser aujourd'hui.\n", TodayFile.Write(Saturday.AddDays(1), new TimeOnly(18, 30), [], [], []));
        Assert.IsTrue(TodayFile.SameContent(text, text.Replace("7 h 02", "9 h 15", StringComparison.Ordinal)), "seule l'heure change");
        Assert.IsFalse(TodayFile.SameContent(text, text.Replace("J3", "J7", StringComparison.Ordinal)));
        Assert.IsFalse(TodayFile.SameContent(null, text));
        Assert.AreEqual("a -> b <!- c d", TodayFile.Clean("a --> b\n <!-- c\r\n d "));
    }

    [TestMethod]
    public void Checked_and_crossed_boxes_are_read_and_nothing_else()
    {
        var phone = Written
            .Replace("- [ ] Fiche 12", "* [x] Fiche 12", StringComparison.Ordinal)
            .Replace("- [ ] « le natif", "- [-] « le natif", StringComparison.Ordinal)
            .Replace("- [ ] **trunk**", "- [/] **trunk**", StringComparison.Ordinal)
            + "- [x] une ligne ajoutée sur le téléphone\n- [X] Rangée ailleurs <!-- kyfrev fiche f_7 -->\n";
        var read = TodayFile.Read(phone)!;
        Assert.AreEqual(Saturday, read.Day);
        CollectionAssert.AreEqual(
            new[]
            {
                new TodayCheck(ItemKind.Sheet, "f_12", "Fiche 12 — VLAN et trunks · J3", Saturday, ReviewRecall.Remembered),
                new TodayCheck(ItemKind.Passage, "a_1", "« le natif doit être le même… » · Fiche 12 · J1", Saturday, ReviewRecall.Forgotten),
                new TodayCheck(ItemKind.Sheet, "f_7", "Rangée ailleurs", Saturday, ReviewRecall.Remembered),
            },
            read.Checks.ToArray());
        Assert.IsEmpty(TodayFile.Read(Written)!.Checks, "rien de coché");
        Assert.IsNull(TodayFile.Read("# Une note\n- [x] Fiche <!-- kyfrev fiche f_1 -->"), "pas un fichier de kyfRev");
        Assert.IsNull(TodayFile.Read("<!-- kyfrev aujourdhui 2026-13-45 -->"));
        Assert.IsNull(TodayFile.Read(null));
    }

    [TestMethod]
    public void The_copies_of_a_conflict_join_without_loss()
    {
        var friday = Saturday.AddDays(-1);
        var merged = TodayFile.Merge(
        [
            new TodayFileContent(friday, [new(ItemKind.Sheet, "f_1", "A", friday, ReviewRecall.Remembered), new(ItemKind.Sheet, "f_2", "B", friday, ReviewRecall.Forgotten)]),
            new TodayFileContent(Saturday, [new(ItemKind.Sheet, "f_1", "A", Saturday, ReviewRecall.Forgotten), new(ItemKind.Sheet, "f_2", "B", Saturday, ReviewRecall.Remembered), new(ItemKind.Passage, "f_1", "C", Saturday, ReviewRecall.Remembered)]),
        ]);
        CollectionAssert.AreEqual(
            new[]
            {
                new TodayCheck(ItemKind.Sheet, "f_1", "A", Saturday, ReviewRecall.Forgotten),
                new TodayCheck(ItemKind.Sheet, "f_2", "B", Saturday, ReviewRecall.Forgotten),
                new TodayCheck(ItemKind.Passage, "f_1", "C", Saturday, ReviewRecall.Remembered),
            },
            merged.ToArray());
        Assert.ThrowsExactly<ArgumentNullException>(() => TodayFile.Merge(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => TodayFile.Clean(null!));
    }

    [TestMethod]
    public void Checked_elsewhere_the_revisions_wait_for_an_answer_then_are_recorded_on_their_day()
    {
        using var folder = new TestFolder();
        using var test = new TestApplication(FakeTime.AtLocal(2026, 11, 25, 9, 0));
        Assert.IsNull(test.App.Vaults.Create(folder.Vault).OpenError);
        var app = test.App;
        var vlan = app.Sheets.Create("Réseau", "Fiche 12 — VLAN et trunks", null).Value;
        var plan = app.Sheets.Create("Réseau", "Fiche 07 — Plan d'adressage", null).Value;
        var file = Path.Combine(folder.Vault, TodayFile.FileName);
        Assert.IsFalse(app.TodayFile.IsEncrypted().Value);
        Assert.IsFalse(File.Exists(file), "rien tant qu'on ne le demande pas");

        // Le lendemain, à 7 h : les deux fiches sont dues (J1).
        test.Time.Advance(TimeSpan.FromHours(22));
        Assert.AreEqual(TodayFileWrite.Written, app.TodayFile.Write(null, keepsChecks: true).Value);
        var text = File.ReadAllText(file);
        StringAssert.StartsWith(text, "# Aujourd'hui, jeudi 26 novembre\n<!-- kyfrev aujourdhui 2026-11-26 -->\n2 à réviser · écrit par kyfRev à 7 h 00\n", StringComparison.Ordinal);
        StringAssert.Contains(text, $"- [ ] Fiche 12 — VLAN et trunks · J1 <!-- kyfrev fiche {vlan} -->", StringComparison.Ordinal);
        Assert.AreEqual(TodayFileWrite.Unchanged, app.TodayFile.Write(null, keepsChecks: true).Value, "le même contenu n'est pas réécrit");
        Assert.IsEmpty(app.TodayFile.Pending(null).Value);

        // Sur le téléphone : la première cochée, la seconde barrée. Le fichier attend sa réponse, il ne se réécrit pas.
        File.WriteAllText(file, text.Replace("- [ ] Fiche 12", "- [x] Fiche 12", StringComparison.Ordinal).Replace("- [ ] Fiche 07", "- [-] Fiche 07", StringComparison.Ordinal));
        test.Time.Advance(TimeSpan.FromDays(1));
        var pending = app.TodayFile.Pending(null).Value;
        CollectionAssert.AreEquivalent(new[] { (vlan, ReviewRecall.Remembered), (plan, ReviewRecall.Forgotten) }, pending.Select(check => (check.Id, check.Recall)).ToArray());
        Assert.IsTrue(pending.All(check => check.Day == new DateOnly(2026, 11, 26)));
        Assert.AreEqual(TodayFileWrite.Waiting, app.TodayFile.Write(null, keepsChecks: true).Value);
        Assert.IsEmpty(app.TodayFile.Pending(new DateOnly(2026, 11, 26)).Value, "déjà répondu : rien ne revient");

        // Enregistrées : au jour du fichier, la veille ; puis le fichier est réécrit pour aujourd'hui.
        Assert.AreEqual(2, app.TodayFile.Record(pending).Value);
        Assert.AreEqual(new DateOnly(2026, 11, 26), app.Sheets.Open(vlan).Value.Review.LastReview);
        Assert.IsEmpty(app.TodayFile.Pending(null).Value, "revues depuis : plus rien à enregistrer");
        Assert.AreEqual(0, app.TodayFile.Record(pending).Value, "une seconde fois, rien");
        Assert.AreEqual(TodayFileWrite.Written, app.TodayFile.Write(null, keepsChecks: true).Value);
        StringAssert.Contains(File.ReadAllText(file), "<!-- kyfrev aujourdhui 2026-11-27 -->", StringComparison.Ordinal);
        Assert.ThrowsExactly<ArgumentNullException>(() => app.TodayFile.Record(null!));
    }

    [TestMethod]
    public void A_copy_left_by_the_synchronisation_is_read_too_and_kept()
    {
        using var folder = new TestFolder();
        using var test = new TestApplication(FakeTime.AtLocal(2026, 11, 25, 9, 0));
        Assert.IsNull(test.App.Vaults.Create(folder.Vault).OpenError);
        var app = test.App;
        var sheet = app.Sheets.Create(null, "OSPF", null).Value;
        var term = Definitions(app, sheet);
        test.Time.Advance(TimeSpan.FromDays(1));
        Assert.AreEqual(TodayFileWrite.Written, app.TodayFile.Write(null, keepsChecks: false).Value);
        var file = Path.Combine(folder.Vault, TodayFile.FileName);
        var text = File.ReadAllText(file);
        StringAssert.Contains(text, "<details><summary>Définitions (1)</summary>", StringComparison.Ordinal);
        StringAssert.Contains(text, $"- [ ] **zone 0** : l'épine dorsale · J1 <!-- kyfrev passage {term} -->", StringComparison.Ordinal);

        // Le téléphone a coché la définition dans une copie ; l'original ne dit rien. Les deux sont lus, aucun n'est effacé.
        var copy = Path.Combine(folder.Vault, "Aujourd'hui (conflicted copy 2026-11-26).md");
        File.WriteAllText(copy, text.Replace("- [ ] **zone 0**", "- [x] **zone 0**", StringComparison.Ordinal));
        File.WriteAllText(Path.Combine(folder.Vault, "Aujourd'hui — notes.md"), "# Mes notes\n- [x] rien à voir\n");
        File.WriteAllBytes(Path.Combine(folder.Vault, "Aujourd'hui illisible.md"), [0xC3, 0x28]);
        Assert.AreEqual(term, app.TodayFile.Pending(null).Value.Single().Id);
        Assert.AreEqual(TodayFileWrite.Waiting, app.TodayFile.Write(null, keepsChecks: true).Value);
        Assert.AreEqual(TodayFileWrite.Unchanged, app.TodayFile.Write(null, keepsChecks: false).Value, "sans relire les cases, il se réécrit (ici, rien n'a changé)");
        Assert.IsTrue(File.Exists(copy));
    }

    [TestMethod]
    public void Without_an_open_vault_nothing_is_read_or_written()
    {
        using var test = new TestApplication(FakeTime.AtLocal(2026, 11, 25, 9, 0));
        Assert.IsFalse(test.App.TodayFile.Write(null, keepsChecks: true).Succeeded);
        Assert.IsFalse(test.App.TodayFile.Pending(null).Succeeded);
        Assert.IsFalse(test.App.TodayFile.IsEncrypted().Succeeded);
        Assert.AreEqual(VaultHost.NoVaultOpen, test.App.TodayFile.Record([new TodayCheck(ItemKind.Sheet, "f_1", "A", Saturday, ReviewRecall.Remembered)]).Error);
    }

    /// <summary>Une définition dans la fiche : « zone 0 », l'épine dorsale.</summary>
    private static string Definitions(KyfRevApplication app, string sheet) =>
        app.Annotations.CreateDefinition(sheet, new Anchor("zone 0", string.Empty, string.Empty, 0, 6, [], 1, "sha256:aa"), new Definition("zone 0", "l'épine dorsale")).Value;
}
