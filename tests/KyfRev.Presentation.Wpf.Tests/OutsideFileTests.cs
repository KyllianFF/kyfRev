using System.IO;
using System.Windows;
using System.Windows.Controls;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Application.UseCases;
using KyfRev.DesignSystem;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Infrastructure.Vault.Files;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;
using KyfRev.Rendering;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Ouvrir un fichier Markdown d'ailleurs (rangée 35C) : le bandeau, la lecture et l'écriture à sa place, « Réviser » qui attend
/// le coffre, « Ajouter au coffre… », ses liens et ses images qui restent dans son dossier, le réglage des fichiers .md.
/// Avec <c>KYFREV_CAPTURES</c>, chaque essai y écrit l'image qu'il a regardée.
/// </summary>
[TestClass]
public sealed class OutsideFileTests
{
    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    private const string Course = "# OSPF en zone unique\n\nChaque routeur annonce ses liens à ses voisins ; tous construisent la même carte et calculent le plus court chemin (Dijkstra).\n\n## Configuration minimale\n\n```\nrouter ospf 1\n router-id 1.1.1.1\n network 10.0.0.0 0.0.255.255 area 0\n```\n\nLa zone 0 est l'épine dorsale : toute autre zone s'y raccorde.\n\n## Rôles des routeurs\n\n- DR et BDR : élus sur chaque réseau à accès multiple.\n- ABR : entre la zone 0 et une autre zone.\n- ASBR : importe des routes d'ailleurs (statiques, autre protocole).\n";

    private string _root = string.Empty;

    [TestInitialize]
    public void Prepare()
    {
        _root = Path.Combine(Path.GetTempPath(), "kyfrev-35c-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(Downloads, "img"));
    }

    [TestCleanup]
    public void Clean() => Directory.Delete(_root, recursive: true);

    private string Downloads => Path.Combine(_root, "Users", "lecteur", "Téléchargements");

    private string WriteCourse(string text = Course)
    {
        var path = Path.Combine(Downloads, "cours-ospf.md");
        File.WriteAllText(path, text);
        return path;
    }

    private OutsideFileServices Services(RecordingLinks? links = null) =>
        new(new OutsideFileUseCases(new OutsideFiles()), FakeEnvironment.Markdown(), links ?? new RecordingLinks(), Path.Combine(_root, "Poste", "ailleurs"))
        {
            FolderName = folder => Path.GetFileName(folder),
        };

    [STATestMethod]
    public void A_file_from_elsewhere_reads_with_its_images_and_its_links_stay_in_its_folder()
    {
        using var ui = new UiThread();
        File.WriteAllBytes(Path.Combine(Downloads, "img", "ospf-zones.png"), Png);
        File.WriteAllText(Path.Combine(Downloads, "tp.md"), "# TP\n");
        var path = WriteCourse(Course + "\n![zones](img/ospf-zones.png)\n");
        var links = new RecordingLinks();
        var others = new List<string>();
        var page = new OutsideFilePageViewModel(path, Services(links) with { OpenOther = others.Add });

        Assert.IsTrue(page.IsLoading);
        Assert.AreEqual("cours-ospf", page.Title, "avant la lecture, le nom du fichier");
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);

        Assert.AreEqual("OSPF en zone unique", page.Reading!.Title);
        Assert.AreEqual(string.Empty, page.Reading.Folder, "son dossier est la racine de ce qu'il peut lire");
        Assert.IsTrue(page.Reading.IsNote, "il ne se révise pas");
        Assert.IsTrue(page.HasImages);
        Assert.AreEqual("Copier aussi son image (img/ospf-zones.png)", page.ImagesLabel);
        CollectionAssert.AreEqual(Png, page.ReadImage("img/ospf-zones.png").Value);
        Assert.IsFalse(page.ReadImage("../../secret.png").Succeeded, "rien hors de son dossier");

        page.OpenLinkCommand.Execute(new ExternalLink("https://exemple.fr"));
        Assert.AreEqual("https://exemple.fr", links.Opened.Single());
        links.Works = false;
        page.OpenLinkCommand.Execute(new ExternalLink("https://exemple.fr"));
        Assert.AreEqual(ReadingText.CannotOpenAddress, page.Problem);
        page.OpenLinkCommand.Execute(new SheetLink("tp.md"));
        Assert.AreEqual(Path.Combine(Downloads, "tp.md"), others.Single(), "un .md de son dossier s'ouvre ici");
        Assert.IsNull(page.Problem);
        foreach (var outside in new[] { "../secret.md", "C:/Windows/win.md", "/racine.md", "absent.md", "img/ospf-zones.png" })
        {
            page.OpenLinkCommand.Execute(new SheetLink(outside));
            Assert.AreEqual(OutsideText.LinkOutside, page.Problem, outside);
        }
        page.DismissProblemCommand.Execute(null);
        Assert.IsFalse(page.HasProblem);

        var refused = new OutsideFilePageViewModel(Path.Combine(Downloads, "absent.md"), Services());
        refused.LoadCommand.Execute(null);
        UiThread.Until(() => !refused.IsLoading);
        Assert.IsTrue(refused.HasError);
    }

    [STATestMethod]
    public void A_file_from_elsewhere_is_written_in_place_and_never_gets_vault_things()
    {
        using var ui = new UiThread();
        var path = WriteCourse("# Cours\n");
        var page = new OutsideFilePageViewModel(path, Services());
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);

        page.IsWriteOn = true;
        UiThread.Until(() => page.IsWriting);
        Assert.IsFalse(page.IsReadOn);
        var editor = page.Editor!;
        Assert.AreEqual(string.Empty, editor.Folder);

        var outside = new OutsideEditedFile(path, new OutsideFileUseCases(new OutsideFiles()), Path.Combine(_root, "Poste", "ailleurs"));
        Assert.IsNull(outside.Versions, "pas d'historique hors du coffre");
        Assert.AreEqual(EditingText.NoImageOutside, outside.AddImage("a.png", Png).Error);
        Assert.AreEqual(EditingText.NoHistoryOutside, outside.RestoreVersion("v", "x").Error);
        Assert.IsEmpty(outside.Sheets().Value);
        Assert.IsTrue(outside.LetGoAsync("# Mien\n", known: null, mustKeep: true).Result.Succeeded);
        Assert.AreEqual("# Mien\n", File.ReadAllText(Directory.GetFiles(Path.Combine(_root, "Poste", "ailleurs")).Single()), "le texte tapé est gardé sur ce poste");
        var opened = new OutsideFileUseCases(new OutsideFiles()).Open(path).Value;
        Assert.IsInstanceOfType<SheetSaved>(outside.Save("# Cours\n\nSuite.\n", opened.Fingerprint, 1).Value);
        Assert.AreEqual("# Cours\n\nSuite.\n", File.ReadAllText(path), "écrit à sa place");

        Assert.IsTrue(page.LeaveAsync().Result);
        page.IsReadOn = true;
        UiThread.Until(() => page.IsReading && !page.IsLoading);
        Assert.Contains("Suite.", page.File!.Body, "relu après l'écriture");
        page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => page.IsWriting);
        page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => page.IsReading);

        var blocked = Path.Combine(_root, "Poste", "bloqué");
        File.WriteAllText(blocked, "x");
        Assert.IsFalse(new OutsideEditedFile(path, new OutsideFileUseCases(new OutsideFiles()), blocked).KeepAsVersion("x").Succeeded);
    }

    [STATestMethod]
    public void Adding_to_the_vault_copies_by_default_and_opens_the_sheet()
    {
        using var ui = new UiThread();
        File.WriteAllBytes(Path.Combine(Downloads, "img", "ospf-zones.png"), Png);
        File.WriteAllBytes(Path.Combine(Downloads, "img", "dr.png"), Png);
        var path = WriteCourse(Course + "\n![](img/ospf-zones.png) ![](img/dr.png)\n");
        var calls = new List<(string Source, string? Folder, bool Images, bool Note, bool Move)>();
        var opened = new List<string>();
        var told = new List<string>();
        var vaultOpen = false;
        var encrypted = false;
        var page = new OutsideFilePageViewModel(path, Services() with
        {
            VaultOpen = () => vaultOpen,
            VaultEncrypted = () => encrypted,
            Folders = () => ["Réseau", "Réseau/Routage"],
            Add = (source, folder, images, note, move) =>
            {
                calls.Add((source, folder, images, note, move));
                return folder == "Réseau" ? Outcome.Refused<OutsideFileAdded>("refusé") : Outcome.Of(new OutsideFileAdded("f_1", images ? 2 : 0));
            },
            OpenSheet = opened.Add,
            Tell = told.Add,
        });
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);

        page.RequestAddCommand.Execute(null);
        Assert.AreEqual(OutsideText.NoVault, page.Problem, "sans coffre ouvert, rien ne s'y ajoute");
        Assert.IsFalse(page.IsAdding);

        vaultOpen = true;
        page.RequestAddCommand.Execute(null);
        Assert.IsTrue(page.IsAdding);
        Assert.AreEqual(OutsideText.RootFolder, page.AddFolder!.Label);
        Assert.AreEqual("Réseau › Routage", page.AddFolders[2].Label);
        Assert.AreEqual("Réseau › Routage", page.AddFolders[2].ToString());
        Assert.IsTrue(page.Copies, "copier, par défaut");
        Assert.IsTrue(page.AddsImages);
        Assert.IsTrue(page.AddsAsSheet);
        Assert.AreEqual("Copier aussi ses 2 images (img/ospf-zones.png…)", page.ImagesLabel);
        Assert.AreEqual("L'original reste dans Téléchargements.", page.CopyHelp);
        Assert.AreEqual("Il quitte Téléchargements (une seule copie).", page.MoveHelp);

        page.AddFolder = page.AddFolders[2];
        page.ConfirmAddCommand.Execute(null);
        UiThread.Until(() => opened.Count == 1);
        Assert.AreEqual((path, "Réseau/Routage", true, false, false), calls.Single());
        Assert.AreEqual("f_1", opened.Single());
        Assert.AreEqual(OutsideText.Added("OSPF en zone unique"), told.Single());
        Assert.IsFalse(page.IsAdding);

        // Déplacé, en note, sans ses images, à la racine.
        page.RequestAddCommand.Execute(null);
        page.Moves = true;
        Assert.IsFalse(page.Copies);
        page.AddsImages = false;
        page.AddsAsSheet = false;
        page.ConfirmAddCommand.Execute(null);
        UiThread.Until(() => opened.Count == 2);
        Assert.AreEqual((path, (string?)null, false, true, true), calls[1]);
        Assert.AreEqual(OutsideText.AddedAndMoved("OSPF en zone unique", "Téléchargements"), told[1]);

        // Un refus du coffre se dit ; un coffre chiffré ne reçoit qu'une copie.
        page.RequestAddCommand.Execute(null);
        page.AddFolder = page.AddFolders[1];
        page.ConfirmAddCommand.Execute(null);
        UiThread.Until(() => calls.Count == 3);
        UiThread.Until(() => page.Problem == "refusé");
        encrypted = true;
        page.RequestAddCommand.Execute(null);
        Assert.IsFalse(page.CanMove);
        Assert.AreEqual(OutsideText.MoveEncrypted, page.MoveHelp);
        page.Moves = true;
        page.ConfirmAddCommand.Execute(null);
        UiThread.Until(() => calls.Count == 4);
        Assert.IsFalse(calls[3].Move, "jamais déplacé dans un coffre chiffré");
        page.RequestAddCommand.Execute(null);
        page.CancelAddCommand.Execute(null);
        Assert.IsFalse(page.IsAdding);
        Assert.HasCount(4, calls);
    }

    /// <summary>
    /// « Ajouter au coffre… » d'un fichier tenu par un autre programme (lot 2C) : le message s'ouvre au lieu d'un refus muet.
    /// « Revenir » referme la fenêtre sans rien ajouter ; « Continuer sans enregistrer » ajoute le fichier du disque et ouvre la fiche,
    /// sans redemander.
    /// </summary>
    [STATestMethod]
    public void Adding_a_file_that_cannot_be_saved_says_so_instead_of_doing_nothing()
    {
        using var ui = new UiThread();
        var path = WriteCourse("# Cours\n");
        var time = new ManualTime(ClosingFlowTests.Scene.Start);
        var shell = new TestShell().Shell;
        var flow = new LeavingFlow(shell, time: time);
        shell.Leaving = flow;
        shell.ShowWorkspace();
        var added = 0;
        var refusal = false;
        var sheet = new NavigationItem("fiche", "Cours", string.Empty, int.MaxValue, new object());
        new OutsideFileOpener(shell, Services() with
        {
            VaultOpen = () => true,
            Add = (_, _, _, _, _) =>
            {
                added++;
                return refusal ? Outcome.Refused<OutsideFileAdded>("refusé") : Outcome.Of(new OutsideFileAdded("f_1", 0));
            },
            OpenSheet = _ => shell.GoTo(sheet),
        }).Open(path);
        var page = (OutsideFilePageViewModel)shell.Current.Page;
        UiThread.Until(() => !page.IsLoading);
        page.IsWriteOn = true;
        UiThread.Until(() => page.IsWriting);
        var source = new MarkdownEditor();
        page.Editor!.SaveDelay = TimeSpan.FromHours(1);
        page.Editor.Attach(source, () => null);
        source.Document.Text = "# Cours\n\nSuite.\n";

        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            page.RequestAddCommand.Execute(null);
            page.ConfirmAddCommand.Execute(null);
            time.Until(() => flow.IsDialogOpen);
            Assert.AreEqual(("Revenir au fichier", "Continuer sans enregistrer"), (flow.DialogReturn, flow.DialogClose));
            StringAssert.EndsWith(flow.DialogMessage, "et quittera le fichier dès que ce sera fait.", StringComparison.Ordinal);
            flow.Answer(KyfRev.DesignSystem.Controls.DialogChoice.Primary);
            time.Until(() => !page.ConfirmAddCommand.IsRunning);
            Assert.IsFalse(page.IsAdding);
            Assert.AreEqual(0, added);
            Assert.AreSame(page, shell.Current.Page);

            // Le coffre refuse l'ajout : le texte est encore là, et encore à enregistrer.
            refusal = true;
            page.RequestAddCommand.Execute(null);
            page.ConfirmAddCommand.Execute(null);
            time.Until(() => flow.IsDialogOpen);
            flow.Answer(KyfRev.DesignSystem.Controls.DialogChoice.Secondary);
            time.Until(() => page.Problem == "refusé");
            Assert.IsNotEmpty(page.Unsaved);

            refusal = false;
            page.RequestAddCommand.Execute(null);
            page.ConfirmAddCommand.Execute(null);
            time.Until(() => flow.IsDialogOpen);
            flow.Answer(KyfRev.DesignSystem.Controls.DialogChoice.Secondary);
            time.Until(() => ReferenceEquals(shell.Current, sheet));
            Assert.IsFalse(flow.IsBusy, "une seule question");
            Assert.AreEqual(2, added);
        }

        // Un essai laissé en route finit d'écrire avant que le dossier ne s'efface.
        var finishing = page.LeaveAsync();
        UiThread.Until(() => finishing.IsCompleted);
    }

    [STATestMethod]
    public void Without_a_vault_the_file_shows_over_the_welcome_and_closes_back_to_it()
    {
        using var ui = new UiThread();
        var path = WriteCourse();
        var test = new TestShell();
        var welcome = new object();
        test.Shell.ShowWelcome(welcome);
        var revealed = new List<string>();
        var opener = new OutsideFileOpener(test.Shell, Services() with { Reveal = revealed.Add });

        opener.Open(path);

        var page = (OutsideFilePageViewModel)test.Shell.Current.Page;
        Assert.AreEqual(CorePages.Outside, test.Shell.Current.Id);
        Assert.IsTrue(page.CanClose);
        page.ShowInExplorerCommand.Execute(null);
        Assert.AreEqual(path, revealed.Single());
        page.CloseFileCommand.Execute(null);
        UiThread.Until(() => ReferenceEquals(test.Shell.Current.Page, welcome));

        // Dans l'espace de travail, le menu suffit pour en sortir.
        test.Shell.ShowWorkspace();
        opener.Open(path);
        var inWorkspace = (OutsideFilePageViewModel)test.Shell.Current.Page;
        Assert.IsFalse(inWorkspace.CanClose);
        Assert.IsNull(test.Shell.ShowOutside(test.Shell.Current));
    }

    [TestMethod]
    public void A_long_path_is_shortened_in_its_middle()
    {
        static string Name(string folder) => folder.EndsWith("Downloads", StringComparison.Ordinal) ? "Téléchargements" : Path.GetFileName(folder);
        Assert.AreEqual(@"C:\Users\…\Téléchargements\cours-ospf.md", OutsideFilePageViewModel.Shorten(@"C:\Users\lecteur\Downloads\cours-ospf.md", Name));
        Assert.AreEqual(@"C:\Users\lecteur\cours.md", OutsideFilePageViewModel.Shorten(@"C:\Users\lecteur\cours.md", Name));
        Assert.AreEqual(@"C:\Cours\cours.md", OutsideFilePageViewModel.Shorten(@"C:\Cours\cours.md", Name));
        Assert.AreEqual(@"C:\cours.md", OutsideFilePageViewModel.Shorten(@"C:\cours.md", Name));
    }

    [STATestMethod]
    public void Markdown_files_are_offered_to_kyfrev_only_when_asked_in_startup_settings()
    {
        var machine = new MachineSettings(new MemoryMachinePreferences());
        Assert.IsFalse(new ShortcutsSettingsViewModel(machine).HasAssociation, "sans association, le réglage ne se montre pas");
        var association = new FakeAssociation();
        var page = new ShortcutsSettingsViewModel(machine) { Association = association };

        Assert.IsTrue(page.HasAssociation);
        Assert.IsFalse(page.OpensMarkdown, "jamais imposé");
        page.OpensMarkdown = true;
        Assert.IsTrue(association.IsOffered);
        page.OpensMarkdown = false;
        Assert.IsFalse(association.IsOffered);
        Assert.AreEqual(2, association.Changes);
        association.Offer(true);
        Assert.IsTrue(new ShortcutsSettingsViewModel(machine) { Association = association }.OpensMarkdown, "l'état vient de Windows");
    }

    [STATestMethod]
    [DataRow(620, false, "ailleurs-620-clair")]
    [DataRow(470, true, "ailleurs-470-sombre")]
    [DataRow(1440, true, "ailleurs-1440-sombre")]
    public void The_file_from_elsewhere_fits_every_width_in_both_themes(double width, bool dark, string picture)
    {
        using var ui = new UiThread();
        var path = WriteCourse();
        var page = new OutsideFilePageViewModel(path, Services() with { FolderName = _ => "Téléchargements" });
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var (window, frame) = Show(page, width, dark);
        try
        {
            UiThread.Until(() => ReviewMeasuresTests.Named<FrameworkElement>(window, "SheetText").ActualHeight > 100);
            TestShell.Flush();
            frame.Capture(picture);
            var compact = width < OutsideFilePageViewModel.CompactBelow;
            Assert.AreEqual(compact, page.IsCompact);
            Assert.AreEqual(!compact, ReviewMeasuresTests.Named<Button>(window, "RevealButton").IsVisible);
            Assert.AreEqual(compact ? Visibility.Visible : Visibility.Collapsed, ReviewMeasuresTests.Named<Button>(window, "MoreButton").Visibility);
            Assert.AreEqual(compact ? OutsideText.OnlyInVaultShort : OutsideText.OnlyInVault, ReviewMeasuresTests.Named<TextBlock>(window, "OnlyInVault").Text);
            Assert.IsFalse(ReviewMeasuresTests.Named<FrameworkElement>(window, "ReviseToggle").IsEnabled, "Réviser attend le coffre");
            var banner = ReviewMeasuresTests.Named<FrameworkElement>(window, "Banner");
            Assert.IsLessThanOrEqualTo(width - 31, banner.ActualWidth, "le bandeau tient dans la largeur");
            Assert.IsLessThan(100, banner.ActualHeight, "le bandeau reste court");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    [DataRow(620, false, "ajouter-620-clair")]
    [DataRow(470, true, "ajouter-470-sombre")]
    public void Adding_to_the_vault_asks_where_and_how(double width, bool dark, string picture)
    {
        using var ui = new UiThread();
        File.WriteAllBytes(Path.Combine(Downloads, "img", "ospf-zones.png"), Png);
        File.WriteAllBytes(Path.Combine(Downloads, "img", "dr.png"), Png);
        var path = WriteCourse(Course + "\n![](img/ospf-zones.png) ![](img/dr.png)\n");
        var page = new OutsideFilePageViewModel(path, Services() with
        {
            FolderName = _ => "Téléchargements",
            VaultOpen = () => true,
            Folders = () => ["Réseau", "Réseau/Routage"],
            Add = (_, _, _, _, _) => Outcome.Of(new OutsideFileAdded("f_1", 2)),
        });
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var (window, frame) = Show(page, width, dark);
        try
        {
            page.RequestAddCommand.Execute(null);
            page.AddFolder = page.AddFolders[2];
            var view = (OutsideFilePage)frame.Child;
            UiThread.Until(() => view.FindName("SheetChoice") is FrameworkElement { ActualHeight: > 0 });
            TestShell.Flush();
            frame.Capture(picture);
            Assert.AreEqual(Visibility.Visible, ((FrameworkElement)view.FindName("ImagesChoice")).Visibility);
            Assert.IsTrue(((RadioButton)view.FindName("CopyChoice")).IsChecked);
            Assert.IsTrue(((RadioButton)view.FindName("MoveChoice")).IsEnabled);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    [DataRow(1300, false, "demarrage-md-1300-clair")]
    [DataRow(470, true, "demarrage-md-470-sombre")]
    public void The_markdown_setting_sits_in_startup_in_both_themes(double width, bool dark, string picture)
    {
        using var ui = new UiThread();
        var page = new ShortcutsSettingsViewModel(new MachineSettings(new MemoryMachinePreferences())) { Association = new FakeAssociation() };
        var design = new DesignResources(dark ? ThemeKind.Dark : ThemeKind.Light, reducedMotion: true);
        var frame = new Border { Width = width, Padding = new Thickness(16), Child = new ShortcutsSettingsPage { DataContext = page } };
        frame.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Background");
        var window = new Window { Content = new Canvas { Children = { frame } }, ShowActivated = false, Left = -10000, Top = -10000, Width = 800, Height = 600 };
        window.Resources.MergedDictionaries.Add(design.Dictionary);
        window.Show();
        try
        {
            TestShell.Flush();
            var box = ReviewMeasuresTests.Named<CheckBox>(window, "OpensMarkdownBox");
            Assert.IsTrue(box.IsVisible);
            Assert.IsFalse(box.IsChecked, "jamais coché d'office");
            Assert.IsLessThanOrEqualTo(width - 32 + 0.5, box.ActualWidth);
            frame.Capture(picture);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    [DataRow(620, false, "ecrire-620-clair")]
    [DataRow(470, true, "ecrire-470-sombre")]
    public void Writing_a_file_from_elsewhere_shows_the_ribbon_under_the_banner(double width, bool dark, string picture)
    {
        using var ui = new UiThread();
        var path = WriteCourse();
        var page = new OutsideFilePageViewModel(path, Services() with { FolderName = _ => "Téléchargements" });
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var (window, frame) = Show(page, width, dark);
        try
        {
            page.IsWriteOn = true;
            UiThread.Until(() => page.IsWriting && ReviewMeasuresTests.Named<FrameworkElement>(window, "Ribbon").ActualHeight > 0);
            UiThread.Until(() => ReviewMeasuresTests.Named<FrameworkElement>(window, "EditorView").ActualHeight > 100);
            TestShell.Flush();
            frame.Capture(picture);
            Assert.IsTrue(ReviewMeasuresTests.Named<FrameworkElement>(window, "Banner").IsVisible, "le bandeau reste en écriture");
            Assert.IsFalse(ReviewMeasuresTests.Named<FrameworkElement>(window, "SheetText").IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    private static (Window Window, Border Frame) Show(OutsideFilePageViewModel page, double width, bool dark)
    {
        var design = new DesignResources(dark ? ThemeKind.Dark : ThemeKind.Light, reducedMotion: true);
        var frame = new Border { Width = width, Height = width < 700 ? 760 : 820, Child = new OutsideFilePage { DataContext = page } };
        frame.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Background");
        var window = new Window { Content = new Canvas { Children = { frame } }, ShowActivated = false, Left = -10000, Top = -10000, Width = 800, Height = 600 };
        window.Resources.MergedDictionaries.Add(design.Dictionary);
        window.Show();
        TestShell.Flush();
        return (window, frame);
    }

    private sealed class FakeAssociation : IFileAssociation
    {
        public bool IsOffered { get; private set; }

        public int Changes { get; private set; }

        public void Offer(bool offered)
        {
            IsOffered = offered;
            Changes++;
        }
    }
}
