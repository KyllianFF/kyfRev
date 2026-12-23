using System.IO;
using System.Text;
using KyfRev.Application.Model;

namespace KyfRev.Infrastructure.Windows.Tests;

/// <summary>Les préférences de ce poste (<c>preferences.json</c>), hors du coffre.</summary>
[TestClass]
public sealed class MachinePreferencesFileTests
{
    /// <summary>Les dossiers notés lisibles du fichier d'essai, du plus ancien au plus récent.</summary>
    private static readonly string[] ReadInOrder = [@"C:\A\.x.conversion-aaaaaaaa.aaa", @"C:\B\.x.conversion-bbbbbbbb.bbb"];

    private static readonly MachinePreferences Chosen = new()
    {
        Theme = ThemePreference.Dark,
        Zoom = 1.25,
        Width = ReadingWidth.Full,
        Column = ReadingColumn.Narrow,
        TextSize = ReadingTextSize.ExtraLarge,
        LineSpacing = ReadingLineSpacing.Airy,
        Font = ReadingFont.Serif,
        FocusMode = true,
        RibbonReduced = true,
        TodaySideFolded = true,
        MarkDefinedWords = false,
        ReducedMotion = true,
        MotionOff = MotionFamilies.Views | MotionFamilies.Opening,
        HighContrast = true,
        LargerTargets = true,
        CheckUpdatesAtStartup = true,
        CloseToTray = true,
        StartWithSession = true,
        StartInTray = false,
        TrayTipShown = true,
        DailyReminder = true,
        DailyReminderTime = new TimeOnly(7, 45),
        DailyReminderDay = new DateOnly(2026, 11, 28),
        ResistThreshold = 6,
        ResistOnToday = false,
        ResistDismissed = "f_a,p_b",
        RelearnInSession = false,
        RelearnReturns = 3,
        RelearnMaximum = 20,
        TodayFile = true,
        TodayFileReadsChecks = false,
        TodayFileAnswered = new DateOnly(2026, 11, 28),
        Voice = "Microsoft Hortense Desktop",
        Rate = 1.5,
    };

    [TestMethod]
    public void The_measures_of_the_revision_are_written_only_once_chosen()
    {
        using var folder = new Folder();
        var store = new MachinePreferencesFile(folder.Path);
        Assert.IsTrue(store.Save(new MachinePreferences()));

        var text = File.ReadAllText(Path.Combine(folder.Path, "preferences.json"));

        foreach (var key in new[] { "rappelDuJour", "rappelHeure", "rappelDonneLe", "resistentApres", "resistentSurAujourdhui", "resistentEcartes", "revoirEnFinDeSeance", "retoursParElement", "revusEnFinAuPlus", "direSiSur", "signalerSurMaisOublie", "aujourdhuiEnFichier", "aujourdhuiLireCases", "aujourdhuiRelu" })
        {
            Assert.DoesNotContain(key, text, "un fichier qui ne s'en sert pas reste tel qu'il était");
        }
        File.WriteAllText(Path.Combine(folder.Path, "preferences.json"), "{\"rappelHeure\": \"25:00\", \"rappelDonneLe\": \"hier\", \"resistentApres\": 99, \"retoursParElement\": 9, \"revusEnFinAuPlus\": 500, \"aujourdhuiRelu\": \"jamais\", \"direSiSur\": true}");
        // « direSiSur » (Sûr ou hésitant en option, jusqu'au 29/11) se lit encore sans gêner : la question est toujours posée.
        var odd = store.Load();
        Assert.AreEqual(MachinePreferences.DefaultReminderTime, odd.DailyReminderTime);
        Assert.IsNull(odd.DailyReminderDay);
        Assert.AreEqual(Resistance.MaximumThreshold, odd.ResistThreshold);
        Assert.AreEqual((RelearnRules.MaximumReturns, RelearnRules.MaximumMaximum), (odd.RelearnReturns, odd.RelearnMaximum));
        Assert.IsTrue(odd.RelearnInSession, "activé au départ");
        Assert.IsNull(odd.TodayFileAnswered);
        Assert.IsTrue(odd.TodayFileReadsChecks, "les cases se relisent au départ");
        Assert.IsFalse(odd.TodayFile, "coupé au départ");
        Assert.AreEqual(new RelearnRules(true, 5, 50), RelearnRules.Of(odd));
        Assert.IsEmpty(new MachinePreferences { ResistDismissed = " a , ,b" }.ResistDismissedSet.Except(["a", "b"]));
    }

    [TestMethod]
    public void The_assistant_is_written_only_once_turned_on_or_rewritten()
    {
        using var folder = new Folder();
        var store = new MachinePreferencesFile(folder.Path);
        Assert.IsTrue(store.Save(new MachinePreferences()));
        Assert.DoesNotContain("assistant", File.ReadAllText(Path.Combine(folder.Path, "preferences.json")), "un fichier qui ne s'en sert pas reste tel qu'il était");

        var chosen = new MachinePreferences
        {
            AssistantEnabled = true,
            AssistantVaults = NamedValues.None.With(@"C:\Coffre", AssistantAccess.Allowed),
            AssistantTexts = AssistantContexts.With(NamedValues.None, AssistantContextKind.AboutMe, "Je prépare un examen de réseau."),
        };
        Assert.IsTrue(store.Save(chosen));

        var kept = new MachinePreferencesFile(folder.Path).Load();
        Assert.AreEqual(chosen, kept);
        Assert.IsTrue(AssistantAccess.IsAllowed(kept, @"C:\Coffre"));
        Assert.AreEqual("Je prépare un examen de réseau.", AssistantContexts.Of(kept.AssistantTexts, AssistantContextKind.AboutMe));
    }

    [TestMethod]
    public void The_slate_theme_is_kept_under_its_name()
    {
        using var folder = new Folder();
        var store = new MachinePreferencesFile(folder.Path);

        Assert.IsTrue(store.Save(new MachinePreferences { Theme = ThemePreference.Slate }));

        Assert.Contains("\"theme\": \"ardoise\"", File.ReadAllText(Path.Combine(folder.Path, "preferences.json")));
        Assert.AreEqual(ThemePreference.Slate, new MachinePreferencesFile(folder.Path).Load().Theme);
    }

    [TestMethod]
    public void Nothing_kept_gives_the_defaults()
    {
        using var folder = new Folder();

        Assert.AreEqual(new MachinePreferences(), new MachinePreferencesFile(folder.Path).Load());
    }

    [TestMethod]
    [DataRow(ReadingFont.Sans, "sans")]
    [DataRow(ReadingFont.Serif, "serif")]
    [DataRow(ReadingFont.Handwriting, "manuscrite")]
    [DataRow(ReadingFont.Marker, "feutre")]
    [DataRow(ReadingFont.Typewriter, "machine")]
    public void The_font_of_the_sheets_is_kept_under_its_name(ReadingFont font, string name)
    {
        using var folder = new Folder();
        var store = new MachinePreferencesFile(folder.Path);
        Assert.IsTrue(store.Save(new MachinePreferences { Font = font }));

        StringAssert.Contains(File.ReadAllText(Path.Combine(folder.Path, "preferences.json")), $"\"police\": \"{name}\"", StringComparison.Ordinal);
        Assert.AreEqual(font, new MachinePreferencesFile(folder.Path).Load().Font);
    }

    [TestMethod]
    public void The_page_layout_is_kept_for_all_sheets_and_for_each_sheet_that_has_its_own()
    {
        using var folder = new Folder();
        var store = new MachinePreferencesFile(folder.Path);
        Assert.IsTrue(store.Save(new MachinePreferences()));
        Assert.DoesNotContain("miseEnPage", File.ReadAllText(Path.Combine(folder.Path, "preferences.json")), "rien ne s'écrit tant que rien n'est choisi");
        Assert.DoesNotContain("misesEnPage", File.ReadAllText(Path.Combine(folder.Path, "preferences.json")));

        var chosen = new MachinePreferences
        {
            Page = new PageLayout(PageFormat.A4, MarginCm: 1.27),
            SheetPages = SheetPageLayouts.None.With("f_2", new PageLayout(PageFormat.A5, Landscape: true, MarginCm: 1.5)).With("f_1", PageLayout.Default),
        };
        Assert.IsTrue(store.Save(chosen));

        Assert.AreEqual(chosen, new MachinePreferencesFile(folder.Path).Load());
        var written = File.ReadAllText(Path.Combine(folder.Path, "preferences.json"));
        StringAssert.Contains(written, "\"miseEnPage\": \"a4 portrait 1.27\"", StringComparison.Ordinal);
        StringAssert.Contains(written, "\"f_2\": \"a5 paysage 1.5\"", StringComparison.Ordinal);
        StringAssert.Contains(written, "\"f_1\": \"sans-fin\"", StringComparison.Ordinal);

        // Un fichier abîmé à cet endroit laisse la feuille sans fin, et garde le reste.
        File.WriteAllText(Path.Combine(folder.Path, "preferences.json"), "{\"format\": 1, \"zoom\": 1.25, \"miseEnPage\": 7, \"misesEnPage\": [\"a4\"]}");
        Assert.AreEqual(new MachinePreferences { Zoom = 1.25 }, new MachinePreferencesFile(folder.Path).Load());
    }

    [TestMethod]
    public void The_paper_the_menu_order_and_the_changed_shortcuts_are_kept()
    {
        using var folder = new Folder();
        var store = new MachinePreferencesFile(folder.Path);
        var chosen = new MachinePreferences
        {
            Paper = new PaperChoices(IsOn: true, Endless: PaperStyle.Lines, A4: PaperStyle.LargeSquares, A6: PaperStyle.Graph),
            MenuOrder = "fiches,aujourd-hui",
            HiddenMenu = "archives,statistiques",
            Shortcuts = "imprimer=Ctrl+Shift+I",
            FirstUse = "aide-revision;pas-masques",
        };
        Assert.IsTrue(store.Save(chosen));

        Assert.AreEqual(chosen, new MachinePreferencesFile(folder.Path).Load());
        var written = File.ReadAllText(Path.Combine(folder.Path, "preferences.json"));
        StringAssert.Contains(written, "\"papier\": true", StringComparison.Ordinal);
        StringAssert.Contains(written, "\"sans-fin\": \"lignes\"", StringComparison.Ordinal);
        StringAssert.Contains(written, "\"a4\": \"grands-carreaux\"", StringComparison.Ordinal);
        StringAssert.Contains(written, "\"a6\": \"millimetre\"", StringComparison.Ordinal);
        StringAssert.Contains(written, "\"menu\": \"fiches,aujourd-hui\"", StringComparison.Ordinal);
        StringAssert.Contains(written, "\"menuMasque\": \"archives,statistiques\"", StringComparison.Ordinal);
        StringAssert.Contains(written, "\"premiereUtilisation\": \"aide-revision;pas-masques\"", StringComparison.Ordinal);

        // Rien de choisi : rien d'écrit. Un papier inconnu est une feuille unie.
        Assert.IsTrue(store.Save(new MachinePreferences()));
        Assert.DoesNotContain("papier", File.ReadAllText(Path.Combine(folder.Path, "preferences.json")));
        Assert.DoesNotContain("menuMasque", File.ReadAllText(Path.Combine(folder.Path, "preferences.json")));
        Assert.DoesNotContain("raccourcis", File.ReadAllText(Path.Combine(folder.Path, "preferences.json")));
        Assert.DoesNotContain("premiereUtilisation", File.ReadAllText(Path.Combine(folder.Path, "preferences.json")));
        File.WriteAllText(Path.Combine(folder.Path, "preferences.json"), "{\"format\": 1, \"papier\": true, \"papiers\": {\"a5\": \"velin\", \"a4\": 3}, \"menu\": 7}");
        Assert.AreEqual(new MachinePreferences { Paper = new PaperChoices(IsOn: true) }, new MachinePreferencesFile(folder.Path).Load());
    }

    [TestMethod]
    public void The_preferences_are_kept_and_read_back()
    {
        using var folder = new Folder();
        var store = new MachinePreferencesFile(Path.Combine(folder.Path, "v1"));

        Assert.IsTrue(store.Save(Chosen));

        Assert.AreEqual(Chosen, store.Load());
        Assert.AreEqual(Chosen, new MachinePreferencesFile(Path.Combine(folder.Path, "v1")).Load(), "au prochain démarrage");
        StringAssert.Contains(File.ReadAllText(Path.Combine(folder.Path, "v1", "preferences.json")), "\"theme\": \"sombre\"", StringComparison.Ordinal);
        StringAssert.Contains(File.ReadAllText(Path.Combine(folder.Path, "v1", "preferences.json")), "\"motsDefinis\": false", StringComparison.Ordinal);
        Assert.IsTrue(new MachinePreferences().MarkDefinedWords, "les mots définis se marquent tant qu'on ne l'a pas coupé");
        StringAssert.Contains(File.ReadAllText(Path.Combine(folder.Path, "v1", "preferences.json")), "\"majAuDemarrage\": true", StringComparison.Ordinal);
        Assert.IsFalse(new MachinePreferences().CheckUpdatesAtStartup, "rien ne part sur le réseau au démarrage tant qu'on ne l'a pas choisi");
        StringAssert.Contains(File.ReadAllText(Path.Combine(folder.Path, "v1", "preferences.json")), "\"fermerDansBarre\": true", StringComparison.Ordinal);
        Assert.IsFalse(new MachinePreferences().CloseToTray, "fermer ferme, tant qu'on ne l'a pas choisi");
        Assert.IsFalse(new MachinePreferences().StartWithSession, "rien ne se lance avec Windows tant qu'on ne l'a pas choisi");
        Assert.IsTrue(new MachinePreferences().StartInTray, "lancé par Windows, il reste discret");
    }

    [TestMethod]
    [DataRow(ThemePreference.System, ReadingTextSize.Normal)]
    [DataRow(ThemePreference.Light, ReadingTextSize.Large)]
    public void Each_choice_keeps_its_name(ThemePreference theme, ReadingTextSize size)
    {
        using var folder = new Folder();
        var store = new MachinePreferencesFile(folder.Path);
        var preferences = new MachinePreferences { Theme = theme, TextSize = size };

        Assert.IsTrue(store.Save(preferences));

        Assert.AreEqual(preferences, store.Load());
        Assert.DoesNotContain("\"voix\"", File.ReadAllText(Path.Combine(folder.Path, "preferences.json")), "pas de voix choisie, pas de voix écrite");
    }

    [TestMethod]
    [DataRow("pas du json")]
    [DataRow("[1, 2]")]
    public void An_unreadable_file_gives_the_defaults(string content)
    {
        using var folder = new Folder();
        File.WriteAllText(Path.Combine(folder.Path, "preferences.json"), content, Encoding.UTF8);

        Assert.AreEqual(new MachinePreferences(), new MachinePreferencesFile(folder.Path).Load());
    }

    [TestMethod]
    public void An_unknown_value_gives_its_default_without_touching_the_others()
    {
        using var folder = new Folder();
        File.WriteAllText(
            Path.Combine(folder.Path, "preferences.json"),
            """{ "theme": "fuchsia", "zoom": -3, "largeur": 12, "taille": "grande", "animationsReduites": "oui", "animationsCoupees": 4096, "contrasteEleve": true, "voix": 4, "vitesse": "vite" }""",
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        var preferences = new MachinePreferencesFile(folder.Path).Load();

        Assert.AreEqual(new MachinePreferences { TextSize = ReadingTextSize.Large, HighContrast = true }, preferences);
    }

    [TestMethod]
    public void A_folder_that_cannot_be_written_says_so()
    {
        using var folder = new Folder();
        var file = Path.Combine(folder.Path, "un-fichier");
        File.WriteAllText(file, "x", Encoding.UTF8);

        Assert.IsFalse(new MachinePreferencesFile(file).Save(Chosen));
    }

    [TestMethod]
    public void The_arguments_are_required()
    {
        using var folder = new Folder();
        Assert.ThrowsExactly<ArgumentNullException>(() => new MachinePreferencesFile(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => new MachinePreferencesFile(folder.Path).Save(null!));
    }

    [TestMethod]
    public void The_settings_of_row_36_are_written_only_when_chosen_and_read_back()
    {
        using var folder = new Folder();
        var store = new MachinePreferencesFile(folder.Path);
        Assert.IsTrue(store.Save(new MachinePreferences()));
        var plain = File.ReadAllText(System.IO.Path.Combine(folder.Path, "preferences.json"));
        foreach (var key in new[] { "vueOuverture", "derniereVue", "ouvertureFiche", "modesFiches", "correcteur", "langues", "impression", "dossiersSauvegardes" })
        {
            Assert.DoesNotContain(key, plain, "rien ne s'écrit tant que rien n'est choisi");
        }

        var chosen = new MachinePreferences
        {
            FirstView = StartView.Last,
            LastView = "fiches",
            SheetOpening = SheetOpening.ReviseIfDue,
            SheetModes = NamedValues.None.With("f_1", "ecrire"),
            SpellCheck = false,
            SpellLanguages = SpellingLanguages.FrenchAndEnglish,
            Print = new PrintDefaults(PrintDuplex.ShortEdge, Numbers: false, PrintMarginChoice.Wide, PageFormat.A5),
            BackupFolders = NamedValues.None.With(@"C:\Coffre", @"D:\Sauvegardes"),
        };
        Assert.IsTrue(store.Save(chosen));
        Assert.AreEqual(chosen, new MachinePreferencesFile(folder.Path).Load());
        var written = File.ReadAllText(System.IO.Path.Combine(folder.Path, "preferences.json"));
        StringAssert.Contains(written, "\"vueOuverture\": \"derniere\"", StringComparison.Ordinal);
        StringAssert.Contains(written, "\"ouvertureFiche\": \"reviser-si-due\"", StringComparison.Ordinal);
        StringAssert.Contains(written, "\"langues\": \"fr,en\"", StringComparison.Ordinal);
        StringAssert.Contains(written, "\"rectoVerso\": \"bord-court\"", StringComparison.Ordinal);
        StringAssert.Contains(written, "\"sansFin\": \"a5\"", StringComparison.Ordinal);

        File.WriteAllText(System.IO.Path.Combine(folder.Path, "preferences.json"), """{ "vueOuverture": "ailleurs", "impression": { "rectoVerso": 3, "sansFin": "a3" }, "modesFiches": { "f_1": 2, "": "lire" } }""");
        var odd = new MachinePreferencesFile(folder.Path).Load();
        Assert.AreEqual((StartView.Today, PrintDefaults.Default, NamedValues.None), (odd.FirstView, odd.Print, odd.SheetModes), "une valeur inconnue rend la sienne");
    }

    [TestMethod]
    public void The_settings_of_this_computer_are_exported_without_what_belongs_to_its_vaults_then_imported()
    {
        using var folder = new Folder();
        var store = new MachinePreferencesFile(folder.Path);
        var mine = Chosen with { SheetModes = NamedValues.None.With("f_1", "lire"), LastView = "fiches", FirstUse = "pas-masques" };
        var file = System.IO.Path.Combine(folder.Path, "export", "reglages.json");

        Assert.IsTrue(store.Export(mine, file));
        Assert.DoesNotContain("modesFiches", File.ReadAllText(file));
        Assert.DoesNotContain("pas-masques", File.ReadAllText(file));
        Assert.AreEqual(mine.Portable(), store.Import(file));

        File.WriteAllText(file, """{ "theme": "sombre" }""");
        Assert.IsNull(store.Import(file), "un fichier .json sans format n'est pas un fichier de réglages");
        File.WriteAllText(file, "[1]");
        Assert.IsNull(store.Import(file));
        File.WriteAllText(file, "pas du json");
        Assert.IsNull(store.Import(file));
        Assert.IsNull(store.Import(System.IO.Path.Combine(folder.Path, "absent.json")));
        File.WriteAllBytes(file, new byte[(4 * 1024 * 1024) + 1]);
        Assert.IsNull(store.Import(file), "trop lourd pour être des réglages");
        Assert.IsFalse(store.Export(mine, folder.Path), "un dossier ne s'écrase pas");
        Assert.ThrowsExactly<ArgumentNullException>(() => store.Export(null!, file));
        Assert.ThrowsExactly<ArgumentException>(() => store.Export(mine, string.Empty));
        Assert.ThrowsExactly<ArgumentException>(() => store.Import(string.Empty));
    }

    [TestMethod]
    public void The_folders_left_by_a_conversion_are_written_only_when_noted_and_read_back_in_order()
    {
        using var folder = new Folder();
        var store = new MachinePreferencesFile(folder.Path);
        var file = Path.Combine(folder.Path, "preferences.json");
        Assert.IsTrue(store.Save(new MachinePreferences()));
        Assert.DoesNotContain("conversionsRestees", File.ReadAllText(file), "un poste qui n'en a pas garde le même fichier");

        var decrypted = new ConversionLeftover(@"C:\Coffres\.Coffre (en clair).conversion-abcdefgh.ijk", @"C:\Coffres\Coffre (en clair)", ConversionKind.Decryption, new DateTimeOffset(2026, 12, 19, 10, 42, 7, TimeSpan.FromHours(1)).AddTicks(1234567));
        var encrypted = new ConversionLeftover(@"D:\Clé\.Coffre chiffré.conversion-01234567.89a", @"D:\Clé\Coffre chiffré", ConversionKind.Encryption, new DateTimeOffset(2026, 12, 18, 9, 0, 0, TimeSpan.Zero));
        var renewed = new ConversionLeftover(@"C:\Coffres\.Coffre (nouvelles clés).conversion-zzzzzzzz.zzz", @"C:\Coffres\Coffre (nouvelles clés)", ConversionKind.Renewal, new DateTimeOffset(2026, 12, 19, 11, 0, 0, TimeSpan.FromHours(1)));
        var noted = new MachinePreferences { ConversionLeftovers = ConversionLeftovers.Of([decrypted, encrypted, renewed]) };

        Assert.IsTrue(store.Save(noted));

        Assert.AreEqual(noted, new MachinePreferencesFile(folder.Path).Load());
        var written = File.ReadAllText(file);
        StringAssert.Contains(written, "\"conversionsRestees\": [", StringComparison.Ordinal);
        StringAssert.Contains(written, "\"dossier\": \"C:\\\\Coffres\\\\.Coffre (en clair).conversion-abcdefgh.ijk\"", StringComparison.Ordinal);
        StringAssert.Contains(written, "\"sorte\": \"dechiffrement\"", StringComparison.Ordinal);
        StringAssert.Contains(written, "\"sorte\": \"chiffrement\"", StringComparison.Ordinal);
        StringAssert.Contains(written, "\"sorte\": \"renouvellement\"", StringComparison.Ordinal);
        StringAssert.Contains(written, "\"le\": \"2026-12-19T10:42:07.1234567+01:00\"", StringComparison.Ordinal);
        StringAssert.Contains(written, $"\"poste\": \"{Environment.MachineName}\"", StringComparison.Ordinal);
        Assert.IsLessThan(written.IndexOf("conversion-abcdefgh", StringComparison.Ordinal), written.IndexOf("conversion-01234567", StringComparison.Ordinal), "du plus ancien au plus récent");
    }

    [TestMethod]
    public void A_noted_folder_that_does_not_read_is_passed_without_touching_the_others()
    {
        using var folder = new Folder();
        File.WriteAllText(
            Path.Combine(folder.Path, "preferences.json"),
            """
            {
              "format": 1,
              "theme": "sombre",
              "conversionsRestees": [
                { "dossier": "C:\\B\\.x.conversion-bbbbbbbb.bbb", "destination": "C:\\B\\x", "sorte": "chiffrement", "le": "2026-12-19T10:00:00.0000000+01:00" },
                { "dossier": "C:\\A\\.x.conversion-aaaaaaaa.aaa", "destination": "C:\\A\\x", "sorte": "dechiffrement", "le": "2026-12-18T10:00:00.0000000+01:00" },
                { "dossier": "c:\\a\\.X.conversion-aaaaaaaa.aaa", "destination": "C:\\A\\x", "sorte": "dechiffrement", "le": "2026-12-19T12:00:00.0000000+01:00" },
                { "destination": "C:\\C\\x", "sorte": "chiffrement", "le": "2026-12-19T10:00:00.0000000+01:00" },
                { "dossier": "C:\\C\\.x.conversion-cccccccc.ccc", "destination": "C:\\C\\x", "sorte": "copie", "le": "2026-12-19T10:00:00.0000000+01:00" },
                { "dossier": "C:\\C\\.x.conversion-cccccccc.ccc", "destination": "C:\\C\\x", "sorte": "chiffrement", "le": "hier" },
                { "dossier": ".x.conversion-cccccccc.ccc", "destination": "C:\\C\\x", "sorte": "chiffrement", "le": "2026-12-19T10:00:00.0000000+01:00" },
                { "dossier": "C:\\C\\.x.conversion-cccccccc.ccc", "destination": "x", "sorte": "chiffrement", "le": "2026-12-19T10:00:00.0000000+01:00" },
                { "dossier": 4, "destination": "C:\\C\\x", "sorte": "chiffrement", "le": "2026-12-19T10:00:00.0000000+01:00" },
                "pas une entrée"
              ]
            }
            """,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        var preferences = new MachinePreferencesFile(folder.Path).Load();

        Assert.AreEqual(ThemePreference.Dark, preferences.Theme);
        CollectionAssert.AreEqual(ReadInOrder, preferences.ConversionLeftovers.Items.Select(leftover => leftover.Folder).ToList(), "triés, le doublon et les entrées illisibles passés");
        Assert.AreEqual(ConversionKind.Decryption, preferences.ConversionLeftovers.Items[0].Kind);

        File.WriteAllText(Path.Combine(folder.Path, "preferences.json"), """{ "conversionsRestees": { "dossier": "C:\\A" } }""");
        Assert.AreEqual(ConversionLeftovers.None, new MachinePreferencesFile(folder.Path).Load().ConversionLeftovers, "pas une liste : rien");
    }

    [TestMethod]
    public void Each_noted_folder_keeps_the_computer_that_noted_it_and_an_older_one_belongs_to_this_one()
    {
        using var folder = new Folder();
        File.WriteAllText(
            Path.Combine(folder.Path, "preferences.json"),
            """
            {
              "conversionsRestees": [
                { "dossier": "C:\\A\\.x.conversion-aaaaaaaa.aaa", "destination": "C:\\A\\x", "sorte": "chiffrement", "le": "2026-12-18T10:00:00.0000000+01:00" },
                { "dossier": "E:\\B\\.x.conversion-bbbbbbbb.bbb", "destination": "E:\\B\\x", "sorte": "dechiffrement", "le": "2026-12-19T10:00:00.0000000+01:00", "poste": "POSTE-DU-BUREAU" },
                { "dossier": "E:\\C\\.x.conversion-cccccccc.ccc", "destination": "E:\\C\\x", "sorte": "dechiffrement", "le": "2026-12-19T11:00:00.0000000+01:00", "poste": "" }
              ]
            }
            """,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        var store = new MachinePreferencesFile(folder.Path);

        var leftovers = store.Load().ConversionLeftovers.Items;

        CollectionAssert.AreEqual(new[] { Environment.MachineName, "POSTE-DU-BUREAU", Environment.MachineName }, leftovers.Select(leftover => leftover.Machine).ToList(), "sans poste écrit : celui-ci");
        Assert.IsFalse(leftovers[1].IsOnThisMachine);
        Assert.IsTrue(store.Save(store.Load()));
        StringAssert.Contains(File.ReadAllText(Path.Combine(folder.Path, "preferences.json")), "\"poste\": \"POSTE-DU-BUREAU\"", StringComparison.Ordinal);
        Assert.AreEqual("POSTE-DU-BUREAU", store.Load().ConversionLeftovers.Items[1].Machine, "relu tel quel");
    }

    [TestMethod]
    public void The_identity_of_a_noted_folder_is_kept_and_an_ill_formed_one_is_never_taken_for_none()
    {
        using var folder = new Folder();
        var store = new MachinePreferencesFile(folder.Path);
        var file = Path.Combine(folder.Path, "preferences.json");
        var without = new ConversionLeftover(@"C:\A\.x.conversion-aaaaaaaa.aaa", @"C:\A\x", ConversionKind.Encryption, DateTimeOffset.UnixEpoch);
        var with = new ConversionLeftover(@"C:\B\.x.conversion-bbbbbbbb.bbb", @"C:\B\x", ConversionKind.Decryption, DateTimeOffset.UnixEpoch) { Identity = new FolderIdentity(0x0123456789abcdef, 0x2a) };
        var noted = new MachinePreferences { ConversionLeftovers = ConversionLeftovers.Of([without, with]) };

        Assert.IsTrue(store.Save(noted));

        const string written = "\"identifiant\": \"0123456789abcdef-0000000000000000000000000000002a\"";
        var text = File.ReadAllText(file);
        Assert.AreEqual(noted, store.Load());
        StringAssert.Contains(text, written, StringComparison.Ordinal);
        Assert.HasCount(2, text.Split("\"identifiant\""), "écrit seulement s'il a été lu");

        // Présent mais illisible : l'entrée est passée, et son dossier n'est donc jamais proposé ni effacé ; l'autre reste.
        foreach (var illFormed in new[] { "\"\"", "\"0123\"", "\"0123456789abcdef-0000000000000000000000000000002g\"", "null", "42", "{}" })
        {
            File.WriteAllText(file, text.Replace(written, $"\"identifiant\": {illFormed}", StringComparison.Ordinal));
            CollectionAssert.AreEqual(new[] { without }, store.Load().ConversionLeftovers.Items.ToList(), illFormed);
        }
    }

    [TestMethod]
    public void No_more_than_a_hundred_noted_folders_are_read()
    {
        using var folder = new Folder();
        var entries = Enumerable.Range(0, ConversionLeftovers.Maximum + 20)
            .Select(i => $$"""{ "dossier": "C:\\D\\.x.conversion-{{i:D8}}.aaa", "destination": "C:\\D\\x", "sorte": "chiffrement", "le": "{{new DateTimeOffset(2026, 12, 19, 0, 0, 0, TimeSpan.Zero).AddMinutes(i):O}}" }""");
        File.WriteAllText(Path.Combine(folder.Path, "preferences.json"), $$"""{ "conversionsRestees": [{{string.Join(",", entries)}}] }""");

        var leftovers = new MachinePreferencesFile(folder.Path).Load().ConversionLeftovers;

        Assert.HasCount(ConversionLeftovers.Maximum, leftovers.Items);
        Assert.AreEqual(@"C:\D\.x.conversion-00000020.aaa", leftovers.Items[0].Folder, "les plus récents : les plus anciens laissent la place");
        Assert.AreEqual(@"C:\D\.x.conversion-00000119.aaa", leftovers.Items[^1].Folder);
    }

    [TestMethod]
    public void The_folders_left_by_a_conversion_never_leave_this_computer()
    {
        using var folder = new Folder();
        var store = new MachinePreferencesFile(folder.Path);
        var leftover = new ConversionLeftover(@"C:\Coffres\.Coffre (en clair).conversion-abcdefgh.ijk", @"C:\Coffres\Coffre (en clair)", ConversionKind.Decryption, DateTimeOffset.UnixEpoch);
        var mine = Chosen with { ConversionLeftovers = ConversionLeftovers.None.With(leftover) };
        var file = Path.Combine(folder.Path, "export", "reglages.json");

        Assert.IsTrue(store.Export(mine, file));
        Assert.DoesNotContain("conversionsRestees", File.ReadAllText(file));
        Assert.DoesNotContain("conversion-abcdefgh", File.ReadAllText(file));

        // Un fichier qui en contiendrait quand même ne les apporte pas sur ce poste.
        Assert.IsTrue(store.Save(mine));
        File.Copy(Path.Combine(folder.Path, "preferences.json"), file, overwrite: true);
        Assert.AreEqual(ConversionLeftovers.None, store.Import(file)!.ConversionLeftovers);
    }

    private sealed class Folder : IDisposable
    {
        public string Path { get; } = Directory.CreateDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kyfrev-preferences", Guid.NewGuid().ToString("N"))).FullName;

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
