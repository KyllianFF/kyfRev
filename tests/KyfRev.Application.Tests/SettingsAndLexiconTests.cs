using KyfRev.Application.Model;
using KyfRev.Application.Tests.Support;
using KyfRev.Application.Text;
using KyfRev.Application.UseCases;

namespace KyfRev.Application.Tests;

/// <summary>
/// Les réglages de la rangée 36C (durée de garde des sauvegardes, dossier par poste, réglages portables), la mise en page
/// écrite dans la fiche et rangée dans le coffre (36E), et le lexique (36D).
/// </summary>
[TestClass]
public sealed class SettingsAndLexiconTests
{
    private static readonly string[] AroundApoptose = ["## Lexique", "- **Anaphase** : Les chromatides se séparent.", "- **Apoptose** : Mort cellulaire.", "- **Centromère** : Point."];

    private static readonly string[] LastTwo = ["c39", "c38"];

    [TestMethod]
    public void The_page_line_is_written_read_and_removed_in_first_place()
    {
        var a5 = new PageLayout(PageFormat.A5, Landscape: true, MarginCm: 1.27);
        Assert.AreEqual("<!-- kyfrev page A5 paysage marges=1,27 -->", SheetPageLine.Of(a5));
        Assert.AreEqual("<!-- kyfrev page sans-fin -->", SheetPageLine.Of(PageLayout.Default));
        Assert.AreEqual(a5, SheetPageLine.Parse("<!-- kyfrev page A5 paysage marges=1,27 -->"));
        Assert.AreEqual(a5, SheetPageLine.Parse("   <!--kyfrev page a5 PAYSAGE marges=1.27 futur=1-->  "));
        Assert.AreEqual(PageLayout.Default, SheetPageLine.Parse("<!-- kyfrev page -->"));
        Assert.AreEqual(new PageLayout(PageFormat.A4), SheetPageLine.Parse("<!-- kyfrev page A4 marges=x 12 Endless -->"));
        Assert.IsNull(SheetPageLine.Parse("<!-- kyfrev page-blanche -->"), "la page blanche reste une page blanche");
        Assert.IsNull(SheetPageLine.Parse("<!-- kyfrev saut-de-page -->"));
        Assert.IsNull(SheetPageLine.Parse("texte <!-- kyfrev page A4 -->"));

        const string body = "# La mitose\n\nTexte.\n";
        var written = SheetPageLine.With(body, a5);
        Assert.AreEqual("<!-- kyfrev page A5 paysage marges=1,27 -->\n\n# La mitose\n\nTexte.\n", written);
        Assert.AreEqual(a5, SheetPageLine.Read(written));
        Assert.AreEqual(body, SheetPageLine.Without(written));
        Assert.AreEqual(body, SheetPageLine.With(written, null), "sans mise en page, la ligne s'en va avec sa ligne vide");
        Assert.AreEqual(body, SheetPageLine.Without(body), "un texte sans ligne reste le même");
        Assert.IsNull(SheetPageLine.Read(body));
        var replaced = SheetPageLine.With(written, new PageLayout(PageFormat.A4));
        Assert.AreEqual("<!-- kyfrev page A4 portrait marges=2 -->\n\n# La mitose\n\nTexte.\n", replaced, "une seule ligne de mise en page, remplacée");
        Assert.AreEqual("<!-- kyfrev page A4 portrait marges=2 -->\r\n\r\nUn\r\n", SheetPageLine.With("Un\r\n", new PageLayout(PageFormat.A4)), "les fins de ligne suivent");
        Assert.AreEqual("Un\r\n", SheetPageLine.Without("<!-- kyfrev page A4 -->\r\n\r\nUn\r\n"));
        Assert.AreEqual(string.Empty, SheetPageLine.Without("<!-- kyfrev page A4 -->"));
        Assert.AreEqual("Suite", SheetPageLine.Without("<!-- kyfrev page A4 -->\nSuite"));
    }

    [TestMethod]
    public void A_term_is_written_in_alphabetical_order_under_the_lexicon_heading()
    {
        Assert.AreEqual("- **Apoptose** : Mort cellulaire programmée.", Lexicon.Line(" Apoptose ", "Mort cellulaire\nprogrammée."));
        Assert.AreEqual("## Lexique\n\n- **Fuseau** : Fibres.\n", Lexicon.NewBody("Fuseau", "Fibres."));
        Assert.AreEqual("Anaphase", Lexicon.TermOf("  - **Anaphase** : …"));
        Assert.IsNull(Lexicon.TermOf("- Anaphase"));
        Assert.IsNull(Lexicon.TermOf("- ****"));

        const string lexicon = "## Lexique\n\n- **Anaphase** : Les chromatides se séparent.\n- **Centromère** : Point.\n";
        var middle = Lexicon.Insert(lexicon, "Apoptose", "Mort cellulaire.");
        Assert.AreEqual("## Lexique\n\n- **Anaphase** : Les chromatides se séparent.\n- **Apoptose** : Mort cellulaire.\n- **Centromère** : Point.\n", middle.Body);
        CollectionAssert.AreEqual(AroundApoptose, middle.Around.Select(line => line.Text).ToArray());
        Assert.IsTrue(middle.Around.Single(line => line.IsNew).Text.Contains("Apoptose", StringComparison.Ordinal));

        Assert.AreEqual("## Lexique\n\n- **Anaphase** : Les chromatides se séparent.\n- **anaphase** : a.\n- **Centromère** : Point.\n", Lexicon.Insert(lexicon, "anaphase", "a.").Body, "sans égard à la casse : après son égal");
        Assert.AreEqual("## Lexique\n\n- **Anaphase** : Les chromatides se séparent.\n- **Centromère** : Point.\n- **Zygote** : z.\n", Lexicon.Insert(lexicon, "Zygote", "z.").Body, "à la fin");
        Assert.AreEqual("## Lexique\n\n- **Éclosion** : é.\n- **Fuseau** : f.\n", Lexicon.Insert("## Lexique\n\n- **Fuseau** : f.\n", "Éclosion", "é.").Body, "sans égard aux accents");

        var section = Lexicon.Insert("# Mitose\n\nTexte.\n\n", "Apoptose", "Mort.");
        Assert.AreEqual("# Mitose\n\nTexte.\n\n## Lexique\n\n- **Apoptose** : Mort.\n", section.Body, "la section se crée à la fin de la fiche");
        Assert.HasCount(2, section.Around);
        Assert.AreEqual("## Lexique\n\n- **Apoptose** : Mort.\n", Lexicon.Insert(string.Empty, "Apoptose", "Mort.").Body);

        Assert.AreEqual("# Mitose\r\n\r\n## Lexique\r\n\r\n- **Apoptose** : Mort.\r\n\r\n## Suite\r\n", Lexicon.Insert("# Mitose\r\n\r\n## Lexique\r\n## Suite\r\n", "Apoptose", "Mort.").Body, "un titre sans liste reçoit la sienne, les fins de ligne suivent");
        Assert.AreEqual("## Lexique\n\n- **Apoptose** : Mort.\n", Lexicon.Insert("## Lexique\n\n", "Apoptose", "Mort.").Body);
    }

    [TestMethod]
    public void The_lexicon_of_a_folder_is_created_as_a_note_then_filled_in_order()
    {
        using var folder = new TestFolder();
        using var test = Opened(folder);
        var sheets = test.App.Sheets;
        Assert.IsNull(sheets.LexiconOf("Biologie").Value);
        Assert.AreEqual("## Lexique\n\n- **Apoptose** : Mort.\n", sheets.PreviewLexicon(new LexiconTarget("Biologie"), "Apoptose", "Mort.").Value.Body);

        var id = sheets.WriteInLexicon(new LexiconTarget("Biologie"), "Fuseau", "Fibres.").Value.SheetId;
        var opened = sheets.Open(id).Value;
        Assert.AreEqual(("Lexique", "Biologie"), (opened.Title, opened.Folder));
        Assert.IsTrue(opened.Review.IsNote, "simple note : elle ne se révise pas");
        Assert.AreEqual(id, sheets.LexiconOf("Biologie").Value);

        Assert.AreEqual(id, sheets.WriteInLexicon(new LexiconTarget("Biologie"), "Apoptose", "Mort.").Value.SheetId, "la même fiche reçoit les suivants");
        StringAssert.Contains(sheets.Open(id).Value.Body, "- **Apoptose** : Mort.\n- **Fuseau** : Fibres.", StringComparison.Ordinal);
        Assert.HasCount(4, sheets.PreviewLexicon(new LexiconTarget("Biologie"), "Cytokinèse", "Partage.").Value.Around);

        var root = sheets.WriteInLexicon(new LexiconTarget(string.Empty), "Gène", "Un segment.").Value.SheetId;
        Assert.AreNotEqual(id, root, "la racine a son propre lexique");
        Assert.AreEqual(string.Empty, sheets.Open(root).Value.Folder);

        var mitose = sheets.Create("Biologie", "Mitose", null).Value;
        Assert.AreEqual(mitose, sheets.WriteInLexicon(new LexiconTarget(string.Empty, mitose), "Prophase", "Début.").Value.SheetId);
        StringAssert.EndsWith(sheets.Open(mitose).Value.Body, "## Lexique\n\n- **Prophase** : Début.\n", StringComparison.Ordinal);
        Assert.IsFalse(sheets.Open(mitose).Value.Review.IsNote, "une fiche choisie garde ses révisions");
        Assert.IsFalse(sheets.WriteInLexicon(new LexiconTarget(string.Empty, "f_inconnue"), "X", "Y").Succeeded);
    }

    [TestMethod]
    public void A_page_line_is_written_in_a_sheet_and_the_common_layout_in_the_vault()
    {
        using var folder = new TestFolder();
        using var test = Opened(folder);
        var app = test.App;
        var id = app.Sheets.Create("Biologie", "Mitose", null).Value;
        var a5 = new PageLayout(PageFormat.A5, Landscape: true, MarginCm: 1.27);

        Assert.IsTrue(app.Editing.WritePage(id, a5).Value);
        Assert.AreEqual(a5, SheetPageLine.Read(app.Sheets.Open(id).Value.Body));
        Assert.IsFalse(app.Editing.WritePage(id, a5).Value, "rien ne change : rien ne s'écrit");
        Assert.IsTrue(app.Editing.WritePage(id, null).Value);
        Assert.IsNull(SheetPageLine.Read(app.Sheets.Open(id).Value.Body));

        var settings = File.ReadAllText(Path.Combine(folder.Vault, ".suivi", "coffre.json"));
        Assert.AreEqual(PageLayout.Default, app.Settings.Get().Value.Page);
        Assert.IsTrue(app.Settings.Update(preferences => preferences with { Page = new PageLayout(PageFormat.A4, MarginCm: 1.27) }).Succeeded);
        Assert.AreEqual(new PageLayout(PageFormat.A4, MarginCm: 1.27), app.Settings.Get().Value.Page);
        StringAssert.Contains(File.ReadAllText(Path.Combine(folder.Vault, ".suivi", "coffre.json")), "\"miseEnPage\": \"a4 portrait 1.27\"", StringComparison.Ordinal);
        Assert.IsTrue(app.Settings.Update(preferences => preferences with { Page = PageLayout.Default }).Succeeded);
        Assert.AreEqual(settings, File.ReadAllText(Path.Combine(folder.Vault, ".suivi", "coffre.json")), "sans mise en page, le fichier redevient le même à l'octet");
    }

    [TestMethod]
    public void The_backup_keep_is_set_in_the_vault_and_shortening_shows_what_would_leave()
    {
        using var folder = new TestFolder();
        using var test = Opened(folder);
        var app = test.App;
        Assert.AreEqual(RotationPolicy.Default, app.Backups.List().Value.Keep);
        Assert.IsFalse(app.Backups.List().Value.IsChosenFolder);
        Assert.AreEqual(folder.Backups, app.Backups.DefaultFolder().Value);
        for (var day = 0; day < 3; day++)
        {
            test.Time.Advance(TimeSpan.FromDays(1));
            app.Backups.BackupNow();
        }
        Assert.HasCount(4, app.Backups.List().Value.Backups);
        var shorter = new RotationPolicy(1, 1, 1);
        Assert.HasCount(3, app.Backups.Leaving(shorter).Value, "les plus anciennes partiraient");
        Assert.HasCount(4, app.Backups.List().Value.Backups, "rien n'est retiré pour le dire");
        Assert.IsEmpty(app.Backups.Rotate().Value, "avec la durée enregistrée, rien ne part");

        StringAssert.EndsWith(app.Settings.Update(preferences => preferences with { Keep = new RotationPolicy(0, 8, 24) }).Error, "chaque durée de garde des sauvegardes va de 1 à 999.", StringComparison.Ordinal);
        Assert.IsTrue(app.Settings.Update(preferences => preferences with { Keep = shorter }).Succeeded);
        Assert.AreEqual(shorter, app.Backups.List().Value.Keep);
        StringAssert.Contains(File.ReadAllText(Path.Combine(folder.Vault, ".suivi", "coffre.json")), "\"garder\"", StringComparison.Ordinal);
        Assert.HasCount(3, app.Backups.Rotate().Value);
        Assert.HasCount(1, app.Backups.List().Value.Backups);

        Assert.IsTrue(app.Settings.Update(preferences => preferences with { BackupRotation = false }).Succeeded);
        Assert.IsEmpty(app.Backups.Leaving(shorter).Value, "sans rotation, rien ne part jamais");
        Assert.IsEmpty(app.Backups.Rotate().Value);
    }

    [TestMethod]
    public void The_backup_folder_chosen_on_this_computer_receives_the_backups()
    {
        using var folder = new TestFolder();
        using var test = Opened(folder);
        var app = test.App;
        var elsewhere = folder.PathOf("Disque D", "Sauvegardes");
        app.Host.ChosenBackupFolder = root => root == folder.Vault ? elsewhere : null;

        Assert.AreEqual(elsewhere, app.Host.BackupFolderOf(folder.Vault));
        Assert.AreEqual(folder.Backups, app.Host.BackupFolderOf(folder.PathOf("Autre")), "un autre coffre garde le sien");
        var list = app.Backups.List().Value;
        Assert.AreEqual((elsewhere, true), (list.Folder, list.IsChosenFolder));
        app.Backups.BackupNow();
        Assert.HasCount(1, Directory.GetFiles(elsewhere, "*.zip"));
        app.Host.ChosenBackupFolder = _ => "relatif";
        Assert.AreEqual(folder.Backups, app.Host.BackupFolderOf(folder.Vault), "un chemin qui n'est pas complet ne vaut rien");
    }

    [TestMethod]
    public void The_policy_keeps_the_latest_of_each_day_week_and_month()
    {
        var backups = Enumerable.Range(0, 40).Select(day => (new DateTime(2026, 1, 1).AddDays(day), $"c{day:00}")).ToList();
        var kept = new RotationPolicy(2, 1, 1).ToKeep(backups);
        CollectionAssert.AreEquivalent(LastTwo, kept.ToArray());
        Assert.IsEmpty(RotationPolicy.Default.ToKeep([]));
        Assert.IsTrue(RotationPolicy.Default.IsValid);
        Assert.IsFalse(new RotationPolicy(1, 1, 1000).IsValid);
        Assert.IsFalse(new RotationPolicy(1, 0, 1).IsValid);
        CollectionAssert.Contains(RotationPolicy.DayChoices.ToList(), 14);
        CollectionAssert.Contains(RotationPolicy.WeekChoices.ToList(), 8);
        CollectionAssert.Contains(RotationPolicy.MonthChoices.ToList(), 24);
    }

    [TestMethod]
    public void Only_what_belongs_to_this_computer_and_its_vaults_stays_out_of_an_export()
    {
        var mine = new MachinePreferences
        {
            Theme = ThemePreference.Dark,
            SheetPages = SheetPageLayouts.None.With("f_1", new PageLayout(PageFormat.A5)),
            SheetModes = NamedValues.None.With("f_1", "ecrire"),
            BackupFolders = NamedValues.None.With(@"C:\Coffre", @"D:\Sauvegardes"),
            LastView = "fiches",
            FirstUse = "pas-masques",
            TrayTipShown = true,
            AssistantEnabled = true,
            AssistantVaults = NamedValues.None.With(@"C:\Coffre", AssistantAccess.Allowed),
            SpellLanguages = SpellingLanguages.FrenchAndEnglish,
            ConversionLeftovers = ConversionLeftovers.None.With(new ConversionLeftover(@"C:\.Coffre (en clair).conversion-abcdefgh.ijk", @"C:\Coffre (en clair)", ConversionKind.Decryption, DateTimeOffset.UnixEpoch)),
        };
        var portable = mine.Portable();
        Assert.AreEqual(new MachinePreferences { Theme = ThemePreference.Dark, SpellLanguages = SpellingLanguages.FrenchAndEnglish }, portable);

        var imported = new MachinePreferences { Theme = ThemePreference.Light, Print = new PrintDefaults(PrintDuplex.LongEdge) }.KeepingLocal(mine);
        Assert.AreEqual(ThemePreference.Light, imported.Theme);
        Assert.AreEqual(PrintDuplex.LongEdge, imported.Print.Duplex);
        Assert.AreEqual(SpellingLanguages.French, imported.SpellLanguages, "ce que le fichier dit remplace ce poste");
        Assert.AreEqual((mine.SheetPages, mine.SheetModes, mine.BackupFolders, mine.LastView, mine.FirstUse, mine.TrayTipShown), (imported.SheetPages, imported.SheetModes, imported.BackupFolders, imported.LastView, imported.FirstUse, imported.TrayTipShown));
        Assert.AreEqual((true, mine.AssistantVaults), (imported.AssistantEnabled, imported.AssistantVaults), "l'accord donné à l'assistant ne vaut que sur ce poste");
        Assert.AreEqual(mine.ConversionLeftovers, imported.ConversionLeftovers, "les dossiers de conversion restés sont des chemins de ce poste");
    }

    [TestMethod]
    public void Named_values_compare_by_content_and_forget_an_empty_value()
    {
        var one = NamedValues.None.With("b", "2").With("a", "1");
        Assert.AreEqual(NamedValues.None.With("a", "1").With("b", "2"), one);
        Assert.AreEqual(one.GetHashCode(), NamedValues.None.With("a", "1").With("b", "2").GetHashCode());
        Assert.AreSame(one, one.With("a", "1"), "rien ne change");
        Assert.AreSame(one, one.With("c", null));
        Assert.AreEqual(NamedValues.None.With("b", "2"), one.With("a", string.Empty));
        Assert.AreEqual("a", one.Items.First().Key);
        Assert.AreEqual("1", one.Of("a"));
        Assert.IsNull(one.Of("z"));
        Assert.IsFalse(one.Equals(null));
        Assert.IsFalse(one.Equals((object)"a"));
        Assert.ThrowsExactly<ArgumentException>(() => one.With(string.Empty, "x"));
        var full = Enumerable.Range(0, NamedValues.Maximum).Aggregate(NamedValues.None, (values, index) => values.With($"k{index:0000}", "v"));
        Assert.HasCount(NamedValues.Maximum, full.With("nouveau", "v").Items, "au-delà, un nouveau nom n'est plus retenu");
        Assert.AreEqual("w", full.With("k0000", "w").Of("k0000"), "un nom déjà là change encore");
        Assert.AreEqual(PrintDefaults.Default, new PrintDefaults());
    }

    private static TestApplication Opened(TestFolder folder)
    {
        var test = new TestApplication(FakeTime.AtLocal(2026, 10, 1, 9, 0));
        Assert.IsNull(test.App.Vaults.Create(folder.Vault).OpenError);
        return test;
    }
}
