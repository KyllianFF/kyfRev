using System.IO;
using System.Windows;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Application.UseCases;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Infrastructure.Windows;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;
using Microsoft.Win32;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Les sept réglages gardés de la 8A (rangée 36C) : la première vue, le mode d'ouverture d'une fiche, le correcteur,
/// l'impression, le dossier et la durée de garde des sauvegardes, l'export des réglages de ce poste ; et la mise en page
/// versée dans le coffre (36E).
/// </summary>
[TestClass]
public sealed class NewSettingsTests
{
    [STATestMethod]
    public void The_first_view_opens_with_kyfrev_and_the_last_one_is_remembered_only_when_asked()
    {
        var test = new TestShell();
        var machine = new MachineSettings(new MemoryMachinePreferences());
        machine.Follow(test.Appearance, test.Shell);
        var shell = test.Shell;
        var archives = shell.AllNavigation.Concat(shell.HiddenNavigation).First(item => item.Id == CorePages.Archives);

        shell.ShowWorkspace();
        Assert.AreSame(shell.Home, shell.Current, "Aujourd'hui, comme avant");
        shell.Navigate(archives);
        Assert.AreEqual(string.Empty, machine.Current.LastView, "la dernière vue ne se retient que si on la demande");

        var startup = new ShortcutsSettingsViewModel(machine);
        Assert.AreEqual(StartView.Today, startup.FirstView!.Value);
        startup.FirstView = ShortcutsSettingsViewModel.FirstViews.Single(choice => choice.Value == StartView.Sheets);
        Assert.AreEqual(StartView.Sheets, machine.Current.FirstView);
        shell.ShowWorkspace();
        Assert.AreEqual(CorePages.Sheets, shell.Current.Id);

        startup.FirstView = ShortcutsSettingsViewModel.FirstViews.Single(choice => choice.Value == StartView.Last);
        shell.Navigate(archives);
        Assert.AreEqual(CorePages.Archives, machine.Current.LastView);
        shell.Navigate(shell.Home);
        shell.Navigate(archives);
        shell.ShowWorkspace();
        Assert.AreSame(archives, shell.Current, "on rouvre là où on s'était arrêté");

        machine.Update(preferences => preferences with { LastView = "vue-disparue" });
        shell.ShowWorkspace();
        Assert.AreSame(shell.Home, shell.Current, "une vue qui n'est plus là : la première du menu");

        startup.FirstView = ShortcutsSettingsViewModel.FirstViews[0];
        Assert.AreEqual((StartView.Today, string.Empty), (machine.Current.FirstView, machine.Current.LastView), "choisir autre chose oublie la dernière vue");
        machine.Update(preferences => preferences with { FirstView = StartView.Sheets });
        startup.OnNavigatedTo();
        Assert.AreEqual(StartView.Sheets, startup.FirstView!.Value, "Rétablir, un import : la section relit le choix");
    }

    [STATestMethod]
    public void A_sheet_opens_in_the_chosen_mode_from_the_lists_and_the_search()
    {
        using var ui = new UiThread();
        using var vault = new OpeningVault();
        var (machine, navigation, shell) = vault.Navigation();
        SheetPageViewModel Opened(string id)
        {
            // D'une autre vue, comme depuis une liste : la fiche déjà à l'écran, elle, reste comme elle est.
            shell.GoTo(shell.Home);
            navigation.OpenSheetAsChosen(id);
            var page = (SheetPageViewModel)shell.Current.Page;
            UiThread.Until(() => !page.IsLoading && (page.Review is not null || page.Error is not null));
            TestShell.Flush();
            return page;
        }

        Assert.IsFalse(Opened(vault.Due).IsRevising, "Lire, comme avant");

        var general = new GeneralSettingsViewModel(machine, new FakeVoices());
        general.OpensReviseIfDue = true;
        Assert.AreEqual(SheetOpening.ReviseIfDue, machine.Current.SheetOpening);
        Assert.IsTrue(general.OpensReviseIfDue && !general.OpensRead && !general.OpensWrite && !general.OpensLast);
        Assert.IsTrue(Opened(vault.Due).IsRevising, "due : elle s'ouvre en révision");
        Assert.IsFalse(Opened(vault.NotDue).IsRevising, "pas encore due : elle se lit");

        general.OpensWrite = true;
        var written = Opened(vault.NotDue);
        UiThread.Until(() => written.IsWriting);

        general.OpensLast = true;
        Assert.IsTrue(general.OpensLast);
        var first = Opened(vault.NotDue);
        Assert.IsTrue(first.IsReading && !first.IsRevising, "jamais ouverte depuis ce choix : Lire");
        first.IsReviseOn = true;
        Assert.AreEqual("reviser", machine.Current.SheetModes.Of(vault.NotDue));
        Assert.IsTrue(Opened(vault.NotDue).IsRevising, "comme la dernière fois");
        machine.Update(preferences => preferences with { SheetModes = preferences.SheetModes.With(vault.NotDue, "ecrire") });
        var again = Opened(vault.NotDue);
        UiThread.Until(() => again.IsWriting);

        general.OpensRead = true;
        Assert.AreEqual(NamedValues.None, machine.Current.SheetModes, "les modes retenus s'oublient avec ce choix");
        var read = Opened(vault.NotDue);
        read.IsReviseOn = true;
        Assert.AreEqual(NamedValues.None, machine.Current.SheetModes, "rien ne se retient sans le demander");

        // Sans préférences de poste, comme avant ; et la liste qui ne connaît pas ce choix ouvre en lecture.
        var opener = new FakeOpener();
        ((IReviewOpener)opener).OpenSheetAsChosen("f_1");
        CollectionAssert.AreEqual(new object[] { "f_1" }, opener.Opened);
        Assert.AreEqual("lire", SheetModeNames.Name(SheetMode.Read));
        Assert.IsNull(SheetModeNames.Name(SheetMode.None));
        Assert.AreEqual(SheetMode.Read, SheetModeNames.Parse("inconnu"));
    }

    [STATestMethod]
    public void The_writing_and_printing_cards_keep_their_choices_on_this_computer()
    {
        var store = new MemoryMachinePreferences();
        var machine = new MachineSettings(store);
        var sheets = new SheetsSettingsViewModel(machine);
        Assert.IsTrue(sheets.SpellCheck && sheets.IsOneSided && sheets.PrintNumbers);
        Assert.AreEqual((SpellingLanguages.French, PrintMarginChoice.Sheet, PageFormat.A4), (sheets.SpellLanguages!.Value, sheets.PrintMargins!.Value, sheets.EndlessFormat!.Value));
        Assert.AreEqual(0, store.Saves, "rien ne s'écrit avant un choix");

        sheets.SpellCheck = false;
        sheets.SpellLanguages = SheetsSettingsViewModel.SpellingChoices[1];
        sheets.IsLongEdge = true;
        sheets.IsLongEdge = false;
        sheets.PrintNumbers = false;
        sheets.PrintMargins = SheetsSettingsViewModel.PrintMarginChoices[3];
        sheets.EndlessFormat = SheetsSettingsViewModel.EndlessFormats[1];
        Assert.AreEqual((false, SpellingLanguages.FrenchAndEnglish), (store.Stored.SpellCheck, store.Stored.SpellLanguages));
        Assert.AreEqual(new PrintDefaults(PrintDuplex.LongEdge, false, PrintMarginChoice.Wide, PageFormat.A5), store.Stored.Print);
        sheets.IsShortEdge = true;
        Assert.IsTrue(sheets.IsShortEdge && !sheets.IsLongEdge);
        sheets.IsOneSided = true;
        Assert.AreEqual(PrintDuplex.None, store.Stored.Print.Duplex);

        // La fenêtre Imprimer part de ces choix ; une fiche sans fin s'imprime sur le papier choisi.
        var print = new PrintViewModel { Defaults = () => machine.Current.Print };
        var reading = SheetReadingOf("# Mitose\n\nTexte.\n");
        print.Open(reading, null);
        Assert.AreEqual((PageFormat.A5, false, PrintMargin.Wide), (print.Format.Format, print.ShowsNumbers, print.Margin.Kind));
        machine.Update(preferences => preferences with { Print = new PrintDefaults(PrintDuplex.ShortEdge, true, PrintMarginChoice.Narrow, PageFormat.A6) });
        print.Open(reading, new PageLayout(PageFormat.A4));
        Assert.AreEqual((PageFormat.A4, Printing.PrintSides.ShortEdge, PrintMargin.Narrow), (print.Format.Format, print.Sides, print.Margin.Kind), "une fiche paginée garde sa feuille");
        machine.Update(preferences => preferences with { Print = PrintDefaults.Default with { Duplex = PrintDuplex.LongEdge, Margins = PrintMarginChoice.Normal } });
        print.Open(reading, null);
        Assert.AreEqual((Printing.PrintSides.LongEdge, PrintMargin.Normal), (print.Sides, print.Margin.Kind));
        new PrintViewModel().Open(reading, null);
    }

    [TestMethod]
    public void The_chosen_spelling_underlines_only_what_is_wrong_in_every_chosen_language()
    {
        var preferences = new MachinePreferences();
        var french = new WordSpelling("kitchen", "ékole");
        var english = new WordSpelling("ékole", "maison");
        var spelling = new ChosenSpelling(french, english, () => preferences);
        const string text = "maison kitchen ékole";

        Assert.HasCount(2, spelling.Check(text), "le français seul, comme avant");
        Assert.IsNotNull(spelling.Correct("kitchen"));
        preferences = preferences with { SpellLanguages = SpellingLanguages.FrenchAndEnglish };
        Assert.AreEqual(new SpellingMistake(15, 5), spelling.Check(text).Single(), "juste en anglais : pas soulignée");
        Assert.IsNull(spelling.Correct("kitchen"));
        Assert.IsNotNull(spelling.Correct("ékole"));
        preferences = preferences with { SpellLanguages = SpellingLanguages.English };
        Assert.HasCount(2, spelling.Check(text));
        Assert.IsNotNull(spelling.Correct("maison"));
        Assert.IsTrue(spelling.Add("mot"));
        Assert.AreEqual("mot", english.Added.Single());
        preferences = preferences with { SpellCheck = false };
        Assert.IsEmpty(spelling.Check(text), "coupé : rien n'est souligné");
        Assert.IsNull(spelling.Correct("ékole"));
        preferences = preferences with { SpellLanguages = SpellingLanguages.French };
        Assert.IsTrue(spelling.Add("autre"));
        Assert.AreEqual("autre", french.Added.Single());
        french.AddsUntilClosing = true;
        Assert.IsTrue(spelling.AddsUntilClosing);
        Assert.ThrowsExactly<ArgumentNullException>(() => new ChosenSpelling(null!, english, () => preferences));
        Assert.ThrowsExactly<ArgumentNullException>(() => new ChosenSpelling(french, null!, () => preferences));
        Assert.ThrowsExactly<ArgumentNullException>(() => new ChosenSpelling(french, english, null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => spelling.Check(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => spelling.Correct(null!));
    }

    [STATestMethod]
    public void The_new_badges_show_for_six_weeks_from_the_first_launch()
    {
        var memory = new FirstUse(new MachineSettings(new MemoryMachinePreferences()));
        var first = new DateOnly(2026, 11, 28);
        Assert.IsTrue(NewSettings.AreShown(memory, first));
        Assert.AreEqual(NewSettings.Mark + "2026-11-28", memory.Starting(NewSettings.Mark));
        Assert.IsTrue(NewSettings.AreShown(memory, first.AddDays(NewSettings.ShownDays - 1)));
        Assert.IsFalse(NewSettings.AreShown(memory, first.AddDays(NewSettings.ShownDays)));
        Assert.IsNull(memory.Starting("autre-"));

        var odd = new FirstUse();
        odd.Remember(NewSettings.Mark + "illisible");
        Assert.IsFalse(NewSettings.AreShown(odd, first), "un jour illisible : plus de pastille");

        var resources = new ResourceDictionary();
        NewSettings.Show(resources, shown: false);
        Assert.AreEqual(Visibility.Collapsed, resources[NewSettings.ResourceKey]);
        NewSettings.Show(resources, shown: true);
        Assert.AreEqual(Visibility.Visible, resources[NewSettings.ResourceKey]);
        Assert.ThrowsExactly<ArgumentNullException>(() => NewSettings.AreShown(null!, first));
        Assert.ThrowsExactly<ArgumentNullException>(() => NewSettings.Show(null!, true));
    }

    /// <summary>Le sombre par défaut est « Ardoise » ; ce qui était déjà retenu sur ce poste ne change pas pour autant.</summary>
    [STATestMethod]
    [DataRow("sombre", ThemePreference.Dark, ThemeKind.Dark)]
    [DataRow("ardoise", ThemePreference.Slate, ThemeKind.Slate)]
    [DataRow("clair", ThemePreference.Light, ThemeKind.Light)]
    [DataRow("systeme", ThemePreference.System, ThemeKind.Slate)]
    public void The_theme_already_kept_is_found_again_after_a_restart(string written, ThemePreference preference, ThemeKind theme)
    {
        using var folder = new TempFolder();
        new MachineSettings(new MachinePreferencesFile(folder.Path)).Update(_ => new MachinePreferences { Theme = preference, Zoom = 1.25 });
        var file = Path.Combine(folder.Path, "preferences.json");
        var before = File.ReadAllText(file);
        StringAssert.Contains(before, $"\"theme\": \"{written}\"", StringComparison.Ordinal);

        // kyfRev s'ouvre de nouveau, Windows en sombre.
        var test = new TestShell(darkWindows: true);
        var machine = new MachineSettings(new MachinePreferencesFile(folder.Path));
        machine.Follow(test.Appearance, test.Shell);

        Assert.AreEqual((preference, theme), (test.Appearance.Preference, test.Design.Theme));
        Assert.AreEqual(preference, machine.Current.Theme);
        Assert.AreEqual(before, File.ReadAllText(file), "l'ouverture ne récrit pas le choix");
    }

    [STATestMethod]
    public void The_settings_of_this_computer_are_exported_and_an_import_can_be_undone()
    {
        using var folder = new TempFolder();
        using var vaults = new TestVaults(AppMode.Development);
        var store = new MachinePreferencesFile(folder.Path);
        var machine = new MachineSettings(store);
        machine.Update(preferences => preferences with { Theme = ThemePreference.Dark, CheckUpdatesAtStartup = true, SheetModes = NamedValues.None.With("f_1", "lire") });
        var files = new FakeFiles();
        var about = new AboutSettingsViewModel(vaults.App.Vaults, machine: machine) { Files = files };
        Assert.IsTrue(about.CanMoveSettings);
        Assert.IsFalse(new AboutSettingsViewModel(vaults.App.Vaults, machine: machine).CanMoveSettings, "sans choix de fichier, rien n'est proposé");

        about.ExportSettingsCommand.Execute(null);
        Assert.IsNull(about.MachineNote, "on a renoncé");
        var exported = Path.Combine(folder.Path, "reglages.json");
        files.Answers.Enqueue(exported);
        about.ExportSettingsCommand.Execute(null);
        Assert.AreEqual(NewSettingsText.Exported(exported), about.MachineNote);
        Assert.IsTrue(File.Exists(exported));
        files.Answers.Enqueue(folder.Path);
        about.ExportSettingsCommand.Execute(null);
        Assert.AreEqual(NewSettingsText.ExportFailed, about.MachineNote);

        machine.Update(preferences => preferences with { Theme = ThemePreference.Light, CheckUpdatesAtStartup = false, Zoom = 1.25 });
        files.Answers.Enqueue(exported);
        about.ImportSettingsCommand.Execute(null);
        Assert.AreEqual(NewSettingsText.Imported, about.MachineNote);
        Assert.AreEqual((ThemePreference.Dark, 1d), (machine.Current.Theme, machine.Current.Zoom), "les réglages du fichier remplacent ceux du poste");
        Assert.IsTrue(about.CheckAtStartup);
        Assert.AreEqual("lire", machine.Current.SheetModes.Of("f_1"), "ce qui ne vaut que pour ce poste reste");
        Assert.IsTrue(about.CanUndoImport && about.UndoImportCommand.CanExecute(null));
        // Une conversion note son dossier temporaire entre l'import et « Annuler » (rangée 61).
        var leftover = Path.Combine(folder.Path, ".Coffre (en clair).conversion-abcdefgh.ijk");
        Assert.IsTrue(new MachineConversionNotes(machine, TimeProvider.System).Note(leftover, Path.Combine(folder.Path, "Coffre (en clair)"), ConversionKind.Decryption));

        about.UndoImportCommand.Execute(null);
        Assert.AreEqual((ThemePreference.Light, 1.25), (machine.Current.Theme, machine.Current.Zoom), "« Annuler » rend les réglages d'avant");
        Assert.IsTrue(machine.Current.ConversionLeftovers.Contains(leftover), "mais pas la liste des dossiers notés d'avant : celui-ci reste noté");
        Assert.IsTrue(new MachinePreferencesFile(folder.Path).Load().ConversionLeftovers.Contains(leftover), "et écrit");
        Assert.IsFalse(about.CanUndoImport || about.HasMachineNote);

        File.WriteAllText(exported, "{}");
        files.Answers.Enqueue(exported);
        about.ImportSettingsCommand.Execute(null);
        Assert.AreEqual(NewSettingsText.ImportFailed, about.MachineNote);
        Assert.IsFalse(about.CanUndoImport);
        about.ImportSettingsCommand.Execute(null);
        Assert.AreEqual(NewSettingsText.ImportFailed, about.MachineNote, "on a renoncé : rien ne change");
    }

    [TestMethod]
    public void The_file_pickers_answer_the_chosen_file_or_nothing()
    {
        var shown = new List<FileDialog>();
        var picker = new FilePicker(dialog =>
        {
            shown.Add(dialog);
            dialog.FileName = @"C:\choisi.json";
            return shown.Count == 1;
        });
        Assert.AreEqual(@"C:\choisi.json", picker.Save("Exporter", "Réglages (*.json)|*.json", "reglages.json"));
        Assert.IsNull(picker.Open("Importer", "Réglages (*.json)|*.json"));
        Assert.IsInstanceOfType<SaveFileDialog>(shown[0]);
        Assert.IsInstanceOfType<OpenFileDialog>(shown[1]);
        Assert.AreEqual("Importer", shown[1].Title);
    }

    [STATestMethod]
    public void The_backup_folder_is_chosen_here_and_shortening_the_keep_asks_first()
    {
        using var ui = new UiThread();
        var time = new FakeTime(new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.Zero));
        using var vaults = new TestVaults(AppMode.Development, time);
        var root = vaults.PathOf("Coffre");
        Assert.IsNotNull(vaults.App.Vaults.Create(root).Vault);
        var machine = new MachineSettings(new MemoryMachinePreferences());
        vaults.App.Host.ChosenBackupFolder = vault => machine.Current.BackupFolders.Of(vault);
        var opened = new List<string>();
        var app = vaults.App;
        var page = new DataSettingsViewModel(app.Vaults, app.Backups, app.Trash, app.Annotations, app.Exports, app.Settings, vaults.Picker, new FakeOpener(), () => { })
        {
            Machine = machine,
            OpenFolderIn = opened.Add,
        };
        Pump(page.ReloadCommand.ExecuteAsync(null));
        Assert.IsTrue(page.CanChangeFolder && page.CanOpenFolder);
        Assert.AreEqual(vaults.PathOf("Sauvegardes"), page.BackupFolder);
        Assert.IsFalse(page.IsChosenFolder);
        StringAssert.Contains(page.KeepHelp, "Aujourd'hui : 1 sauvegarde", StringComparison.Ordinal);
        page.OpenFolderCommand.Execute(null);
        Assert.AreEqual(page.BackupFolder, opened.Single());

        // Un dossier du coffre est refusé ; un autre reçoit les prochaines sauvegardes, les anciennes restent.
        vaults.Picker.Answers.Enqueue(Path.Combine(root, "fiches"));
        Pump(page.ChangeFolderCommand.ExecuteAsync(null));
        Assert.AreEqual(NewSettingsText.FolderInsideVault, page.Error);
        // Depuis le Microsoft Store, les données d'application aussi : le choix ne change pas.
        vaults.Locations.Diverted = vaults.PathOf("AppData");
        vaults.Picker.Answers.Enqueue(vaults.Folder(@"AppData\Copies"));
        Pump(page.ChangeFolderCommand.ExecuteAsync(null));
        Assert.AreEqual(app.Vaults.RefusalToBackUpIn(vaults.PathOf(@"AppData\Copies")), page.Error);
        Assert.IsNotNull(page.Error);
        Assert.IsNull(machine.Current.BackupFolders.Of(root));
        var elsewhere = vaults.Folder("Disque");
        vaults.Picker.Answers.Enqueue(elsewhere);
        Pump(page.ChangeFolderCommand.ExecuteAsync(null));
        Assert.IsNull(page.Error);
        Assert.AreEqual((elsewhere, true), (page.BackupFolder, page.IsChosenFolder));
        Assert.AreEqual(NewSettingsText.FolderChanged(vaults.PathOf("Sauvegardes")), page.Message);
        Assert.AreEqual(elsewhere, machine.Current.BackupFolders.Of(root));
        Assert.IsTrue(page.HasNoBackup, "les anciennes sont restées où elles étaient");
        Pump(page.BackupNowCommand.ExecuteAsync(null));
        Assert.HasCount(1, Directory.GetFiles(elsewhere, "*.zip"));
        vaults.Picker.Answers.Enqueue(null);
        Pump(page.ChangeFolderCommand.ExecuteAsync(null));
        Pump(page.UseDefaultFolderCommand.ExecuteAsync(null));
        Assert.AreEqual((vaults.PathOf("Sauvegardes"), false), (page.BackupFolder, page.IsChosenFolder));
        Assert.IsNull(machine.Current.BackupFolders.Of(root));

        // Plus longue, la durée s'enregistre ; plus courte, la liste de ce qui partirait vient d'abord.
        for (var day = 0; day < 12; day++)
        {
            time.AdvanceDays(1);
            Pump(page.BackupNowCommand.ExecuteAsync(null));
        }
        var before = page.Backups.Count;
        Assert.AreEqual(13, before);
        page.KeepDays = page.DayChoices.Single(choice => choice.Value == 60);
        Assert.AreEqual(60, app.Settings.Get().Value.Keep.Days);
        Assert.IsFalse(page.IsConfirmingShorter, "plus longue : rien ne partirait");
        page.KeepDays = page.DayChoices.Single(choice => choice.Value == 14);

        page.KeepDays = page.DayChoices.Single(choice => choice.Value == 7);
        Assert.IsTrue(page.IsConfirmingShorter);
        Assert.IsNotEmpty(page.Leaving);
        Assert.AreEqual(NewSettingsText.ShortenMessage(page.Leaving.Count), page.ShorterMessage);
        // La question se pose dans la vue : on y renonce, puis on accepte.
        var view = new DataSettingsPage { DataContext = page };
        var design = new DesignSystem.DesignResources(DesignSystem.Tokens.ThemeKind.Light, reducedMotion: false);
        var window = new Window { Content = view, Left = -10000, Top = -10000, Width = 900, Height = 700, ShowActivated = false, ShowInTaskbar = false };
        window.Resources.MergedDictionaries.Add(design.Dictionary);
        window.Show();
        TestShell.Flush();
        view.ShorterConfirmation.Close(DesignSystem.Controls.DialogChoice.None);
        TestShell.Flush();
        Assert.IsFalse(page.IsConfirmingShorter);
        Assert.AreEqual(14, page.KeepDays!.Value, "on renonce : la durée reste");
        Assert.AreEqual(14, app.Settings.Get().Value.Keep.Days);
        Assert.HasCount(before, app.Backups.List().Value.Backups, "rien n'est retiré");

        page.KeepDays = page.DayChoices.Single(choice => choice.Value == 7);
        var leaving = page.Leaving.Count;
        TestShell.Flush();
        view.ShorterConfirmation.Close(DesignSystem.Controls.DialogChoice.Primary);
        UiThread.Until(() => page.Message == NewSettingsText.Shortened(leaving));
        window.Close();
        Assert.AreEqual(7, app.Settings.Get().Value.Keep.Days);
        Assert.HasCount(before - leaving, page.Backups);
        Assert.AreEqual(NewSettingsText.Shortened(leaving), page.Message);
        Pump(page.ConfirmShorterCommand.ExecuteAsync(null));

        // « Tout garder » : la rotation est coupée.
        page.KeepAll = true;
        page.SaveRotationCommand.Execute(null);
        Assert.IsFalse(app.Settings.Get().Value.BackupRotation);
        Assert.IsFalse(page.Rotation);
        page.KeepAll = false;
        page.SaveRotationCommand.Execute(null);
        Pump(page.ReloadCommand.ExecuteAsync(null));
        page.KeepDays = new SettingChoice<int>(page.KeepDays!.Value, "la même");
        Assert.IsFalse(page.IsConfirmingShorter, "la même durée : rien à faire");

        // Le coffre fermé entre-temps : la durée reste celle d'avant, et la vue dit pourquoi.
        app.Vaults.Close();
        page.KeepDays = page.DayChoices.Single(choice => choice.Value == 14);
        Assert.IsNotNull(page.Error);
        Assert.AreEqual(7, page.KeepDays!.Value);
        Pump(page.UseDefaultFolderCommand.ExecuteAsync(null));
        Pump(new DataSettingsViewModel(app.Vaults, app.Backups, app.Trash, app.Annotations, app.Exports, app.Settings, vaults.Picker, new FakeOpener(), () => { }).UseDefaultFolderCommand.ExecuteAsync(null));
        page.Forget();
        Assert.AreEqual((string.Empty, string.Empty), (page.BackupFolder, page.KeepHelp));
    }

    [STATestMethod]
    public void The_layouts_of_this_computer_go_once_into_the_vault_and_the_sheets_which_win_a_disagreement()
    {
        using var vault = new OpeningVault();
        var app = vault.App;
        var root = app.Vaults.State().Vault!;
        var a5 = new PageLayout(PageFormat.A5, Landscape: true);
        var a6 = new PageLayout(PageFormat.A6);
        Assert.IsTrue(app.Editing.WritePage(vault.Due, a6).Value, "un autre poste a déjà écrit la sienne");
        var store = new MemoryMachinePreferences
        {
            Stored = new MachinePreferences
            {
                Page = new PageLayout(PageFormat.A4),
                SheetPages = SheetPageLayouts.None.With(vault.NotDue, a5).With(vault.Due, PageLayout.Default).With("f_ailleurs", a5),
            },
        };
        var machine = new MachineSettings(store);
        var memory = new FirstUse(machine);

        var said = VaultPageLayouts.Open(root, machine, app.Settings, app.Sheets, app.Editing, memory);

        Assert.AreEqual(NewSettingsText.LayoutsMoved(1, true), said);
        Assert.AreEqual(new PageLayout(PageFormat.A4), app.Settings.Get().Value.Page);
        Assert.AreEqual(new PageLayout(PageFormat.A4), machine.VaultPage);
        Assert.AreEqual(a5, SheetPageLine.Read(app.Sheets.Open(vault.NotDue).Value.Body));
        Assert.AreEqual(a6, SheetPageLine.Read(app.Sheets.Open(vault.Due).Value.Body), "la fiche l'emporte, sans question");
        Assert.AreEqual("f_ailleurs", machine.Current.SheetPages.Items.Single().Key, "une fiche d'un autre coffre attend le sien");

        // Une seule fois par poste et par coffre ; ensuite, la mise en page du coffre est lue, c'est tout.
        app.Settings.Update(preferences => preferences with { Page = a6 });
        Assert.IsNull(VaultPageLayouts.Open(root, machine, app.Settings, app.Sheets, app.Editing, memory));
        Assert.AreEqual(a6, machine.VaultPage);

        // Rien à verser : rien à dire ; un coffre qui a déjà la sienne la garde.
        var other = new MachineSettings(new MemoryMachinePreferences { Stored = new MachinePreferences { Page = new PageLayout(PageFormat.A5) } });
        Assert.IsNull(VaultPageLayouts.Open(root, other, app.Settings, app.Sheets, app.Editing, new FirstUse(other)));
        Assert.AreEqual(a6, other.VaultPage);
        Assert.AreEqual(NewSettingsText.LayoutsMoved(0, true), NewSettingsText.LayoutsMoved(0, false));
        StringAssert.Contains(NewSettingsText.LayoutsMoved(1, false), "d'une fiche", StringComparison.Ordinal);
        StringAssert.Contains(NewSettingsText.LayoutsMoved(3, false), "3 fiches", StringComparison.Ordinal);

        // Une fiche dont le fichier manque ne reçoit rien : ce poste réessaiera à la prochaine ouverture.
        var lost = app.Sheets.Create("Biologie", "Perdue", null).Value;
        var lostPath = Path.Combine(root, app.Sheets.Open(lost).Value.Path.Replace('/', Path.DirectorySeparatorChar));
        File.Delete(lostPath);
        var retry = new MachineSettings(new MemoryMachinePreferences { Stored = new MachinePreferences { SheetPages = SheetPageLayouts.None.With(lost, a5) } });
        var retryMemory = new FirstUse(retry);
        Assert.IsNull(VaultPageLayouts.Open(root, retry, app.Settings, app.Sheets, app.Editing, retryMemory));
        Assert.IsNull(retryMemory.Starting(VaultPageLayouts.Mark), "rien n'est noté comme versé");
        Assert.AreEqual(a5, retry.Current.SheetPages.Of(lost));

        // L'avis de la coquille se ferme.
        var shell = new TestShell().Shell;
        shell.Notice = "avis";
        Assert.IsTrue(shell.HasNotice);
        shell.CloseNoticeCommand.Execute(null);
        Assert.IsFalse(shell.HasNotice);

        // Sans coffre ouvert : la feuille sans fin.
        app.Vaults.Close();
        Assert.IsNull(VaultPageLayouts.Open(root, other, app.Settings, app.Sheets, app.Editing, new FirstUse(other)));
        Assert.AreEqual(PageLayout.Default, other.VaultPage);
        Assert.ThrowsExactly<ArgumentNullException>(() => VaultPageLayouts.Open(null!, other, app.Settings, app.Sheets, app.Editing, new FirstUse()));
    }

    [STATestMethod]
    public void The_ribbon_writes_the_layout_of_a_sheet_in_the_sheet_and_that_of_all_sheets_in_the_vault()
    {
        using var ui = new UiThread();
        using var vault = new OpeningVault();
        var (machine, navigation, shell) = vault.Navigation();
        var a5 = new PageLayout(PageFormat.A5);
        navigation.OpenSheet(vault.NotDue);
        var page = (SheetPageViewModel)shell.Current.Page;
        UiThread.Until(() => !page.IsLoading && page.Review is not null);
        var setup = page.PageSetup!;
        Assert.IsTrue(setup.AppliesToAll && setup.IsEndless);

        // À cette fiche, hors écriture : la ligne est écrite dans la fiche.
        setup.SetScopeCommand.Execute("sheet");
        setup.SetFormatCommand.Execute("A5");
        Assert.AreEqual(a5, SheetPageLine.Read(vault.App.Sheets.Open(vault.NotDue).Value.Body));
        Assert.IsNull(machine.Current.SheetPages.Of(vault.NotDue), "rien n'en reste sur le poste");

        // Rouverte, elle la montre ; et la lecture, qui la porte, la prend avant celle de toutes les fiches.
        shell.GoTo(shell.Home);
        navigation.OpenSheet(vault.NotDue);
        var reopened = (SheetPageViewModel)shell.Current.Page;
        UiThread.Until(() => !reopened.IsLoading && reopened.Reading is not null);
        Assert.IsTrue(reopened.PageSetup!.AppliesToSheet && reopened.PageSetup.IsA5);
        Assert.AreEqual(a5, Reading.SheetPaper.Of(machine.Current).LayoutOf(reopened.Reading!));

        // À toutes les fiches : le coffre la range, la fiche perd la sienne.
        reopened.PageSetup.SetScopeCommand.Execute("all");
        Assert.AreEqual(a5, vault.App.Settings.Get().Value.Page);
        Assert.AreEqual(a5, machine.VaultPage);
        Assert.IsNull(SheetPageLine.Read(vault.App.Sheets.Open(vault.NotDue).Value.Body));
        navigation.OpenSheet(vault.Due);
        var other = (SheetPageViewModel)shell.Current.Page;
        UiThread.Until(() => !other.IsLoading && other.Reading is not null);
        Assert.IsTrue(other.PageSetup!.AppliesToAll && other.PageSetup.IsA5, "les autres fiches la suivent");
        Assert.AreEqual(a5, Reading.SheetPaper.Of(machine.Current, machine.VaultPage).LayoutOf(other.Reading!));

        // En écriture, le choix passe par l'écriture en cours, qui l'enregistrera en tête de la fiche.
        navigation.WriteSheet(vault.Due);
        var writing = (SheetPageViewModel)shell.Current.Page;
        UiThread.Until(() => writing.Editor is not null);
        writing.PageSetup!.SetScopeCommand.Execute("sheet");
        Assert.AreEqual(a5, writing.Editor!.OwnPage);
        writing.PageSetup.SetScopeCommand.Execute("all");
        Assert.IsNull(writing.Editor.OwnPage);
    }

    [STATestMethod]
    public void A_paper_chosen_while_reading_is_our_own_writing_and_is_not_announced_as_another_computer()
    {
        using var ui = new UiThread();
        using var vault = new OpeningVault();
        var (_, navigation, shell) = vault.Navigation();
        navigation.OpenSheet(vault.NotDue);
        var page = (SheetPageViewModel)shell.Current.Page;
        UiThread.Until(() => !page.IsLoading && page.Review is not null);
        var text = new DiskChanges([vault.NotDue], []);

        // En Lire : la fiche se relit en silence, et la surveillance du disque, qui passe ensuite, ne trouve rien de neuf.
        var before = page.Reading!;
        page.PageSetup!.SetSheetFormatCommand.Execute("A5");
        UiThread.Until(() => !page.IsLoading && !ReferenceEquals(page.Reading, before));
        Assert.AreEqual(new PageLayout(PageFormat.A5), page.Reading!.OwnPage);
        Assert.IsFalse(page.IsRevising, "on y lisait : elle ne passe pas en révision");
        var done = KyfRev.App.Composition.RereadShownSheetAsync(shell, text);
        UiThread.Until(() => done.IsCompleted);
        Assert.IsFalse(shell.HasNotice, "notre propre écriture n'est pas celle d'un autre poste");
        Assert.IsTrue(page.PageSetup.IsA5 && page.PageSetup.AppliesToSheet);

        // En Réviser : rien ne se relit sous les trous ; la fiche se relit en revenant à Lire.
        page.IsReviseOn = true;
        UiThread.Until(() => page.IsRevising);
        var revised = page.Reading;
        page.PageSetup.SetSheetOrientationCommand.Execute("landscape");
        var seen = page.OnDiskChangedAsync(text);
        UiThread.Until(() => seen.IsCompleted);
        Assert.AreSame(revised, page.Reading);
        page.IsReadOn = true;
        UiThread.Until(() => !page.IsRevising && !page.IsLoading && !ReferenceEquals(page.Reading, revised));
        Assert.AreEqual(new PageLayout(PageFormat.A5, Landscape: true), page.Reading!.OwnPage);
        var after = KyfRev.App.Composition.RereadShownSheetAsync(shell, text);
        UiThread.Until(() => after.IsCompleted);
        Assert.IsFalse(shell.HasNotice);

        // Un autre poste, lui, s'annonce toujours.
        Assert.IsTrue(vault.App.Editing.WritePage(vault.NotDue, new PageLayout(PageFormat.A6)).Value);
        var other = KyfRev.App.Composition.RereadShownSheetAsync(shell, text);
        UiThread.Until(() => other.IsCompleted);
        Assert.IsTrue(shell.HasNotice);

        // Sans lecture, ou pendant l'écriture, il n'y a rien à relire.
        navigation.WriteSheet(vault.Due);
        var writing = (SheetPageViewModel)shell.Current.Page;
        UiThread.Until(() => writing.Editor is not null);
        var nothing = writing.OnWrittenHereAsync();
        UiThread.Until(() => nothing.IsCompleted);
        Assert.IsNotNull(writing.Editor);
    }

    [STATestMethod]
    public void The_layout_of_all_sheets_is_set_in_the_vault_from_the_sheets_section()
    {
        using var vault = new OpeningVault();
        var machine = new MachineSettings(new MemoryMachinePreferences());
        var sheets = new SheetsSettingsViewModel(machine, vault.App.Settings);
        sheets.Format = SheetsSettingsViewModel.Formats.Single(choice => choice.Value == PageFormat.A4);
        Assert.AreEqual(PageFormat.A4, vault.App.Settings.Get().Value.Page.Format);
        Assert.AreEqual(PageFormat.A4, machine.VaultPage.Format);
        Assert.AreEqual(PageLayout.Default, machine.Current.Page, "rien sur le poste");
        sheets.CustomMargin = "1,5";
        Assert.AreEqual(1.5, vault.App.Settings.Get().Value.Page.MarginCm);

        // Sans coffre pour la ranger, la mise en page ne change pas : la section remontre celle en vigueur.
        var alone = new SheetsSettingsViewModel(machine);
        alone.Format = SheetsSettingsViewModel.Formats.Single(choice => choice.Value == PageFormat.A6);
        Assert.AreEqual(PageFormat.A4, alone.Format.Value);
        Assert.AreEqual(PageFormat.A4, machine.VaultPage.Format);
    }

    [STATestMethod]
    [DataRow(false, 1300)]
    [DataRow(true, 1300)]
    [DataRow(true, 470)]
    [DataRow(false, 2560)]
    public void The_new_settings_stand_in_their_sections_and_the_search_finds_them(bool dark, int width)
    {
        using var ui = new UiThread();
        var time = new FakeTime(new DateTimeOffset(2026, 11, 28, 8, 0, 0, TimeSpan.Zero));
        using var vaults = new TestVaults(AppMode.Development, time);
        Assert.IsNotNull(vaults.App.Vaults.Create(vaults.PathOf("Coffre")).Vault);
        var app = vaults.App;
        var machine = new MachineSettings(new MemoryMachinePreferences());
        app.Host.ChosenBackupFolder = vault => machine.Current.BackupFolders.Of(vault);
        var data = new DataSettingsViewModel(app.Vaults, app.Backups, app.Trash, app.Annotations, app.Exports, app.Settings, vaults.Picker, new FakeOpener(), () => { }) { Machine = machine, OpenFolderIn = _ => { } };
        var hub = new SettingsHubViewModel(
            new GeneralSettingsViewModel(machine, new FakeVoices("Microsoft Hortense Desktop")),
            new SettingsPageViewModel(app.Settings, TimeProvider.System),
            new ModulesSettingsViewModel(app.Settings, _ => { }, FakeExtensions.Settings()),
            data,
            new AboutSettingsViewModel(app.Vaults, machine: machine) { Files = new FakeFiles() },
            new SheetsSettingsViewModel(machine, app.Settings),
            new ShortcutsSettingsViewModel(machine),
            machine);
        var design = new DesignSystem.DesignResources(dark ? DesignSystem.Tokens.ThemeKind.Dark : DesignSystem.Tokens.ThemeKind.Light, reducedMotion: false);
        var view = new SettingsHubPage { DataContext = hub };
        var host = new System.Windows.Controls.Border { Width = width, Height = width < 600 ? 3000 : 1900, Child = view };
        host.Resources.MergedDictionaries.Add(design.Dictionary);
        host.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, "Kyf.Brush.Background");
        var window = new Window { Content = new System.Windows.Controls.Canvas { Children = { host } }, Left = -10000, Top = -10000, Width = 800, Height = 600, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        try
        {
            var theme = dark ? "sombre" : "clair";
            foreach (var label in new[] { "Démarrage et barre d'état", "Lecture", "Feuilles", "Sauvegardes et exports", "À propos" })
            {
                hub.Tabs.Single(tab => tab.Label == label).IsSelected = true;
                UiThread.Until(() => label != "Sauvegardes et exports" || data.KeepHelp.Length > 0, TimeSpan.FromSeconds(20));
                TestShell.Flush();
                host.UpdateLayout();
                TestShell.Flush();
                host.Capture($"reglages-36-{width}-{theme}-{label.Replace(' ', '-').Replace('\'', '-')}");
            }
            hub.Query = "ouvr";
            TestShell.Flush();
            Assert.IsTrue(hub.Results.Any(hit => hit.IsNew && hit.Label == NewSettingsText.FirstView && hit.Place == "Démarrage et barre d'état · Sur cet ordinateur"));
            Assert.IsTrue(hub.Results.Any(hit => hit.IsNew && hit.Label == NewSettingsText.SheetOpening));
            host.UpdateLayout();
            TestShell.Flush();
            host.Capture($"reglages-36-{width}-{theme}-recherche");
            hub.Query = "lecture";
            Assert.IsTrue(hub.Results.Any(hit => !hit.IsSetting && hit.Place == hit.Where), "une section dit son groupe, sans plus");
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Attend une commande en laissant tourner le fil de l'interface, où elle finit.</summary>
    private static void Pump(Task task) => UiThread.Until(() => task.IsCompleted, TimeSpan.FromSeconds(30));

    private static Pages.SheetReading SheetReadingOf(string body)
    {
        using var vaults = new TestVaults(AppMode.Development);
        vaults.App.Vaults.Create(vaults.PathOf("Coffre"));
        var id = vaults.App.Sheets.Create(string.Empty, "Mitose", null).Value;
        var opened = vaults.App.Sheets.Open(id).Value with { Body = body };
        return Pages.SheetReading.Of(opened, vaults.App.Sheets);
    }

    /// <summary>Un correcteur simulé : les mots qu'on lui donne sont fautifs, les autres justes.</summary>
    private sealed class WordSpelling(params string[] wrong) : ISpelling
    {
        public List<string> Added { get; } = [];

        public bool AddsUntilClosing { get; set; }

        public IReadOnlyList<SpellingMistake> Check(string text) =>
            [.. wrong.SelectMany(word => Enumerable.Range(0, Math.Max(0, text.Length - word.Length + 1)).Where(at => string.CompareOrdinal(text, at, word, 0, word.Length) == 0).Select(at => new SpellingMistake(at, word.Length)))];

        public SpellingCorrection? Correct(string word) => wrong.Contains(word) ? new SpellingCorrection(0, word.Length, ["juste"]) : null;

        public bool Add(string word)
        {
            Added.Add(word);
            return true;
        }
    }

    /// <summary>Les fichiers choisis, dans l'ordre des demandes ; rien : l'utilisateur renonce.</summary>
    private sealed class FakeFiles : IFilePicker
    {
        public Queue<string?> Answers { get; } = new();

        public string? Save(string title, string filter, string name) => Answers.Count > 0 ? Answers.Dequeue() : null;

        public string? Open(string title, string filter) => Answers.Count > 0 ? Answers.Dequeue() : null;
    }

    private sealed class TempFolder : IDisposable
    {
        public string Path { get; } = Directory.CreateDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kyfrev-reglages-36", Guid.NewGuid().ToString("N"))).FullName;

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }

    /// <summary>Un coffre de deux fiches : l'une due aujourd'hui, l'autre pas encore.</summary>
    private sealed class OpeningVault : IDisposable
    {
        private readonly TestVaults _vaults;

        public OpeningVault()
        {
            Time = new FakeTime(new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.Zero));
            _vaults = new TestVaults(AppMode.Development, Time);
            Assert.IsNotNull(App.Vaults.Create(_vaults.PathOf("Coffre")).Vault);
            Due = App.Sheets.Create("Biologie", "Mitose", null).Value;
            Time.AdvanceDays(2);
            NotDue = App.Sheets.Create("Biologie", "Méiose", null).Value;
        }

        public FakeTime Time { get; }

        public KyfRevApplication App => _vaults.App;

        public string Due { get; }

        public string NotDue { get; }

        public (MachineSettings Machine, ReviewNavigation Navigation, ShellViewModel Shell) Navigation()
        {
            var test = new TestShell();
            var machine = new MachineSettings(new MemoryMachinePreferences());
            var navigation = new ReviewNavigation(App.Sheets, App.Annotations, App.Reviews, App.Reminders, App.Vaults, new MemorySessions(), Time, new RecordingLinks(), App.Editing, FakeEnvironment.Markdown(), App.Settings, machine: machine);
            navigation.Attach(test.Shell);
            test.Shell.ShowWorkspace();
            return (machine, navigation, test.Shell);
        }

        public void Dispose() => _vaults.Dispose();
    }
}
