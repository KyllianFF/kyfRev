using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ICSharpCode.AvalonEdit.Rendering;
using KyfRev.Application.Model;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Reading;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>L'écriture d'une fiche, dans une vraie fenêtre : le ruban, le champ, le rendu, l'enregistrement et les conflits.</summary>
[TestClass]
public sealed class WritingTests
{
    private const string Body = "# Mitose\n\nUn premier paragraphe.\n";

    /// <summary>Une fiche ouverte en écriture, dans une fenêtre.</summary>
    private sealed class Scene : IDisposable
    {
        private readonly UiThread _ui = new();

        public Scene(string body = Body, double width = 1400, ThemeKind theme = ThemeKind.Light, PrintViewModel? print = null, Action? back = null)
        {
            Vault = new ReadingVault(body, passage: false);
            Test = new TestShell();
            Test.Design.Theme = theme;
            Page = Vault.Page(print: print, back: back);
            Page.LoadCommand.Execute(null);
            UiThread.Until(() => !Page.IsLoading);
            SheetPage = new SheetPage { DataContext = Page, Width = width, Height = 900 };
            Window = new Window { Content = new Canvas { Children = { SheetPage } }, Left = -10000, Top = -10000, Width = 800, Height = 600, ShowActivated = false, ShowInTaskbar = false };
            Window.Resources.MergedDictionaries.Add(Test.Design.Dictionary);
            Window.Show();
            TestShell.Flush();
            Page.ToggleWritingCommand.Execute(null);
            UiThread.Until(() => Page.Editor is not null);
            TestShell.Flush();
            Editor.SaveDelay = TimeSpan.FromMilliseconds(10);
            Editor.PreviewDelay = TimeSpan.FromMilliseconds(10);
            UiThread.Until(() => Editor.Preview is not null);
            TestShell.Flush();
        }

        public ReadingVault Vault { get; }

        public TestShell Test { get; }

        public SheetPageViewModel Page { get; }

        public SheetPage SheetPage { get; }

        public Window Window { get; }

        public SheetEditorViewModel Editor => Page.Editor!;

        public SheetEditorView View => SheetPage.EditorView;

        public MarkdownEditor Source => View.Source;

        public EditorRibbon Ribbon => SheetPage.Ribbon;

        public string OnDisk => Vault.App.Sheets.Open(Vault.SheetId).Value.Body;

        public void Type(string text)
        {
            Source.TextArea.Selection.ReplaceSelectionWithText(text);
            TestShell.Flush();
        }

        public void Select(int start, int length)
        {
            Source.Select(start, length);
            Source.TextArea.Caret.Offset = start + length;
            TestShell.Flush();
        }

        public void WaitSaved() => UiThread.Until(() => Editor.State == SaveState.Saved && ((IEditorSurface)Source).Text == OnDisk);

        public void Dispose()
        {
            Window.Close();
            Vault.Dispose();
            _ui.Dispose();
        }
    }

    /// <summary>
    /// Le champ du code est partagé d'une fiche à l'autre : l'éditeur de la fiche d'avant ne doit plus rien en écrire. Il
    /// enregistrait le texte de la fiche suivante dans la sienne.
    /// </summary>
    [STATestMethod]
    public void Writing_another_sheet_in_the_same_view_never_writes_it_into_the_first()
    {
        using var scene = new Scene();
        scene.Type("A seulement. ");
        scene.WaitSaved();
        var first = scene.Editor;
        var firstBody = scene.OnDisk;

        // Une autre fiche s'ouvre dans la même vue (un lien, Ctrl+K…) et s'écrit, en Markdown elle aussi.
        var other = scene.Vault.App.Sheets.Create(string.Empty, "Méiose", null).Value;
        var otherPage = scene.Vault.Page(sheet: other);
        otherPage.LoadCommand.Execute(null);
        UiThread.Until(() => !otherPage.IsLoading);
        scene.SheetPage.DataContext = otherPage;
        TestShell.Flush();
        otherPage.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => otherPage.Editor is not null);
        TestShell.Flush();
        otherPage.Editor!.SaveDelay = TimeSpan.FromMilliseconds(10);
        scene.Type("B seulement. ");
        UiThread.Until(() => otherPage.Editor.State == SaveState.Saved);
        var later = DateTime.UtcNow.AddMilliseconds(400);
        UiThread.Until(() => DateTime.UtcNow > later);

        Assert.AreEqual(firstBody, scene.OnDisk, "la première fiche garde son texte");
        StringAssert.Contains(scene.Vault.App.Sheets.Open(other).Value.Body, "B seulement.", StringComparison.Ordinal);
        Assert.IsFalse(first.HasConflict);
        Assert.IsFalse(otherPage.Editor.HasConflict);
    }

    /// <summary>Le fichier de la fiche de la scène.</summary>
    private static string SheetFile(Scene scene) => Path.Combine(scene.Vault.Root, "fiches", "Biologie", "Mitose.md");

    /// <summary>
    /// Une autre fiche s'ouvre dans la même vue (un lien, Ctrl+K…), en écriture, puis « Retour » ramène la première : la même
    /// page, dont l'éditeur avait quitté le champ du code.
    /// </summary>
    private static void OpenAnotherThenComeBack(Scene scene)
    {
        var other = scene.Vault.App.Sheets.Create(string.Empty, "Méiose", null).Value;
        var otherPage = scene.Vault.Page(sheet: other);
        otherPage.LoadCommand.Execute(null);
        UiThread.Until(() => !otherPage.IsLoading);
        scene.SheetPage.DataContext = otherPage;
        TestShell.Flush();
        otherPage.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => otherPage.Editor is not null);
        TestShell.Flush();
        scene.SheetPage.DataContext = scene.Page;
        TestShell.Flush();
    }

    /// <summary>
    /// Revenue sur la fiche, l'écriture reprend : ce qui se tape ensuite s'enregistre, et « Enregistré » revient. L'éditeur
    /// relâché au départ ne l'était plus jamais : en Markdown, il enregistrait sans fin le texte laissé au départ.
    /// </summary>
    [STATestMethod]
    public void Writing_goes_on_after_coming_back_from_another_sheet()
    {
        using var scene = new Scene();
        scene.Type("Avant. ");
        scene.WaitSaved();

        OpenAnotherThenComeBack(scene);
        Assert.AreEqual(scene.OnDisk, ((IEditorSurface)scene.Source).Text, "le texte de la fiche revient");
        scene.Type("Après. ");

        UiThread.Until(() => scene.OnDisk.Contains("Après.", StringComparison.Ordinal), TimeSpan.FromSeconds(10));
        scene.WaitSaved();
        StringAssert.Contains(scene.OnDisk, "Avant. ", StringComparison.Ordinal);
    }

    /// <summary>
    /// L'enregistrement du départ avait échoué (la fiche tenue par un autre programme) : au retour, les derniers mots sont à
    /// l'écran, et ils s'enregistrent dès que la fiche est libre. Le champ montrait le texte du disque, sans eux.
    /// </summary>
    [STATestMethod]
    public void The_last_words_of_a_failed_departure_are_shown_and_saved_on_coming_back()
    {
        using var scene = new Scene();
        using (new FileStream(SheetFile(scene), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            scene.Type("Derniers mots. ");
            UiThread.Until(() => scene.Editor.State == SaveState.Failed);
            var other = scene.Vault.App.Sheets.Create(string.Empty, "Méiose", null).Value;
            var otherPage = scene.Vault.Page(sheet: other);
            otherPage.LoadCommand.Execute(null);
            UiThread.Until(() => !otherPage.IsLoading);
            scene.SheetPage.DataContext = otherPage;
            TestShell.Flush();
            var later = DateTime.UtcNow.AddMilliseconds(400);
            UiThread.Until(() => DateTime.UtcNow > later);
            UiThread.Until(() => scene.Editor.State == SaveState.Failed);
            Assert.DoesNotContain("Derniers mots.", scene.OnDisk, "la fiche est tenue");
        }

        scene.SheetPage.DataContext = scene.Page;
        TestShell.Flush();

        StringAssert.Contains(((IEditorSurface)scene.Source).Text, "Derniers mots. ", StringComparison.Ordinal);
        UiThread.Until(() => scene.OnDisk.Contains("Derniers mots.", StringComparison.Ordinal), TimeSpan.FromSeconds(10));
        scene.WaitSaved();
        Assert.IsFalse(scene.Editor.HasProblem);
    }

    /// <summary>
    /// La même page revient dans une nouvelle vue (après l'onglet Schéma du ruban, ou l'éditeur d'un schéma), son
    /// enregistrement au départ ayant échoué : les derniers mots sont à l'écran, et ils s'enregistrent. Le nouveau champ
    /// montrait le texte du disque, sans eux.
    /// </summary>
    [STATestMethod]
    public void The_last_words_of_a_failed_departure_come_back_in_a_new_view_of_the_same_page()
    {
        using var scene = new Scene();
        var canvas = (Canvas)scene.Window.Content;
        using (new FileStream(SheetFile(scene), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            scene.Type("Derniers mots. ");
            UiThread.Until(() => scene.Editor.State == SaveState.Failed);
            canvas.Children.Remove(scene.SheetPage);
            TestShell.Flush();
            var later = DateTime.UtcNow.AddMilliseconds(400);
            UiThread.Until(() => DateTime.UtcNow > later);
            UiThread.Until(() => scene.Editor.State == SaveState.Failed);
            Assert.DoesNotContain("Derniers mots.", scene.OnDisk, "la fiche est tenue");
        }

        var again = new SheetPage { DataContext = scene.Page, Width = 1400, Height = 900 };
        canvas.Children.Add(again);
        TestShell.Flush();
        UiThread.Until(() => scene.Editor.Surface is not null && ReferenceEquals(scene.Editor.Surface, again.EditorView.Source));

        StringAssert.Contains(((IEditorSurface)again.EditorView.Source).Text, "Derniers mots. ", StringComparison.Ordinal);
        UiThread.Until(() => scene.OnDisk.Contains("Derniers mots.", StringComparison.Ordinal) && scene.Editor.State == SaveState.Saved, TimeSpan.FromSeconds(10));
        Assert.IsFalse(scene.Editor.HasProblem);
    }

    /// <summary>
    /// L'enregistrement du départ finit pendant que la fiche d'après occupe le champ du code : il se compare au texte de l'autre
    /// fiche, et dit « Modifié ». Au « Retour », un enregistrement le règle : « Modifié » ne reste pas.
    /// </summary>
    [STATestMethod]
    public void Modified_does_not_stay_after_coming_back_when_the_departure_was_saved_behind_the_next_sheet()
    {
        using var scene = new Scene();
        scene.Editor.SaveDelay = TimeSpan.FromHours(1);
        scene.Type("Vite. ");
        var other = scene.Vault.App.Sheets.Create(string.Empty, "Méiose", null).Value;
        var otherPage = scene.Vault.Page(sheet: other);
        otherPage.LoadCommand.Execute(null);
        UiThread.Until(() => !otherPage.IsLoading);
        otherPage.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => otherPage.Editor is not null);
        scene.SheetPage.DataContext = otherPage;
        TestShell.Flush();
        UiThread.Until(() => scene.OnDisk.Contains("Vite.", StringComparison.Ordinal) && scene.Editor.State != SaveState.Saving);
        Assert.AreEqual(SaveState.Modified, scene.Editor.State, "comparé au texte de l'autre fiche");

        scene.Editor.SaveDelay = TimeSpan.FromMilliseconds(10);
        scene.SheetPage.DataContext = scene.Page;
        TestShell.Flush();

        UiThread.Until(() => scene.Editor.State == SaveState.Saved, TimeSpan.FromSeconds(5));
        Assert.AreEqual(scene.OnDisk, ((IEditorSurface)scene.Source).Text);
    }

    /// <summary>
    /// Critère 17, de bout en bout par « Imprimer » (Ctrl+P) : un texte tapé puis repris est celui du disque, et l'aperçu s'ouvre
    /// sur « Enregistré », sans rien réécrire ; de même après un échec, réglé en reprenant le texte, la fiche toujours tenue : le
    /// bandeau de l'échec s'en va avec lui.
    /// </summary>
    [STATestMethod]
    public void Printing_a_text_typed_then_taken_back_says_saved_even_after_a_failure()
    {
        using var scene = new Scene(print: new PrintViewModel());
        var print = scene.Page.Print!;
        var document = scene.Source.Document;
        scene.Editor.SaveDelay = TimeSpan.FromHours(1);

        document.Insert(0, "Ajout. ");
        document.Remove(0, "Ajout. ".Length);
        Assert.AreEqual(SaveState.Modified, scene.Editor.State);
        scene.Page.RequestPrintCommand.Execute(null);
        UiThread.Until(() => print.IsOpen);
        Assert.AreEqual(SaveState.Saved, scene.Editor.State, "« Enregistré »");
        Assert.IsFalse(scene.Editor.HasChanged, "rien n'a été réécrit");
        print.Close();

        using (new FileStream(SheetFile(scene), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            document.Insert(0, "Ajout. ");
            var saving = scene.Editor.SaveAsync();
            UiThread.Until(() => saving.IsCompleted);
            Assert.AreEqual(SaveState.Failed, scene.Editor.State);
            Assert.IsTrue(scene.Editor.HasProblem);

            document.Remove(0, "Ajout. ".Length);
            scene.Page.RequestPrintCommand.Execute(null);
            UiThread.Until(() => print.IsOpen);
        }

        Assert.AreEqual(SaveState.Saved, scene.Editor.State, "« Enregistré »");
        Assert.IsFalse(scene.Editor.HasProblem, "le bandeau de l'échec s'en va");
        Assert.AreEqual(Body, scene.OnDisk);
    }

    /// <summary>
    /// Critère 48 (Q2) : pendant un échec, Ctrl+P n'ouvre pas l'impression, et le bandeau dit pourquoi, même refermé juste avant ; la
    /// fiche libérée, l'aperçu s'ouvre avec les derniers mots.
    /// </summary>
    [STATestMethod]
    public void Printing_during_a_failure_does_not_open_and_the_banner_says_why()
    {
        using var scene = new Scene(print: new PrintViewModel());
        var print = scene.Page.Print!;
        scene.Editor.SaveDelay = TimeSpan.FromHours(1);
        scene.Source.Document.Insert(0, "Derniers mots. ");

        using (new FileStream(SheetFile(scene), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var printing = scene.Page.RequestPrintCommand.ExecuteAsync(null);
            UiThread.Until(() => printing.IsCompleted);
            Assert.IsFalse(print.IsOpen);
            Assert.AreEqual(SaveState.Failed, scene.Editor.State);
            var why = scene.Editor.Problem;
            Assert.IsNotNull(why);
            TestShell.Flush();
            Assert.IsTrue(scene.SheetPage.WritingProblem.IsVisible);

            scene.Editor.DismissProblemCommand.Execute(null);
            printing = scene.Page.RequestPrintCommand.ExecuteAsync(null);
            UiThread.Until(() => printing.IsCompleted);
            Assert.IsFalse(print.IsOpen);
            Assert.AreEqual(why, scene.Editor.Problem, "refermé, il revient");
        }

        scene.Page.RequestPrintCommand.Execute(null);
        UiThread.Until(() => print.IsOpen);
        StringAssert.Contains(scene.OnDisk, "Derniers mots.", StringComparison.Ordinal);
        Assert.IsFalse(scene.Editor.HasProblem);
    }

    /// <summary>
    /// La mise en page écrite en tête de la fiche (rangée 36E) : le champ ne la montre pas, chaque enregistrement la garde,
    /// et le ruban la change ou la retire comme une frappe.
    /// </summary>
    [STATestMethod]
    public void The_page_line_stays_out_of_the_field_and_is_kept_on_every_save()
    {
        using var scene = new Scene("<!-- kyfrev page A5 paysage marges=1,27 -->\n\n" + Body);
        var a5 = new KyfRev.Application.Model.PageLayout(KyfRev.Application.Model.PageFormat.A5, Landscape: true, MarginCm: 1.27);
        var source = (IEditorSurface)scene.Source;
        Assert.AreEqual(Body, source.Text, "le champ ne la montre pas");
        Assert.AreEqual(a5, scene.Editor.OwnPage);
        Assert.IsNull(scene.Page.Reading!.Map.Text.Contains("kyfrev", StringComparison.Ordinal) ? "visible" : null, "la lecture ne la montre pas");

        scene.Type("Ajout. ");
        UiThread.Until(() => scene.Editor.State == SaveState.Saved && scene.OnDisk.Contains("Ajout.", StringComparison.Ordinal));
        Assert.AreEqual(a5, KyfRev.Application.Model.SheetPageLine.Read(scene.OnDisk), "l'enregistrement la garde en tête");

        var a4 = new KyfRev.Application.Model.PageLayout(KyfRev.Application.Model.PageFormat.A4);
        scene.Editor.SetOwnPage(a4);
        UiThread.Until(() => KyfRev.Application.Model.SheetPageLine.Read(scene.OnDisk) == a4 && scene.Editor.State == SaveState.Saved);
        scene.Editor.SetOwnPage(a4);
        scene.Editor.SetOwnPage(null);
        UiThread.Until(() => KyfRev.Application.Model.SheetPageLine.Read(scene.OnDisk) is null && scene.Editor.State == SaveState.Saved);
        Assert.AreEqual(source.Text, scene.OnDisk, "sans mise en page, le fichier est le texte du champ");
    }

    /// <summary>Lire puis écrire de nouveau la même fiche : l'éditeur d'avant n'enregistre plus, aucun faux conflit.</summary>
    [STATestMethod]
    public void Writing_again_the_same_sheet_raises_no_false_conflict()
    {
        using var scene = new Scene();
        scene.Type("Avant. ");
        scene.WaitSaved();
        var first = scene.Editor;
        scene.Page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => scene.Page.Editor is null);
        TestShell.Flush();
        scene.Page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => scene.Page.Editor is not null && !ReferenceEquals(scene.Page.Editor, first));
        TestShell.Flush();
        scene.Editor.SaveDelay = TimeSpan.FromMilliseconds(10);
        scene.Type("Après. ");
        scene.WaitSaved();
        var later = DateTime.UtcNow.AddMilliseconds(400);
        UiThread.Until(() => DateTime.UtcNow > later);

        Assert.IsFalse(scene.Editor.HasConflict, "pas de conflit avec son propre texte");
        Assert.IsFalse(first.HasConflict);
        StringAssert.Contains(scene.OnDisk, "Après.", StringComparison.Ordinal);
    }

    private static T Run<T>(Task<T> task)
    {
        UiThread.Until(() => task.IsCompleted, TimeSpan.FromSeconds(20));
        return task.Result;
    }

    private static void Click(ButtonBase button)
    {
        Assert.IsTrue(button.IsEnabled, button.Name);
        if (button is ToggleButton toggle)
        {
            ((IToggleProvider)new ToggleButtonAutomationPeer(toggle).GetPattern(PatternInterface.Toggle)).Toggle();
        }
        else
        {
            ((IInvokeProvider)new ButtonAutomationPeer((Button)button).GetPattern(PatternInterface.Invoke)).Invoke();
        }
        TestShell.Flush();
    }

    private static void Choose(ContextMenu menu, string header)
    {
        var item = menu.Items.OfType<MenuItem>().First(candidate => (string)candidate.Header == header);
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        TestShell.Flush();
    }

    private static void PressKey(UIElement target, Key key)
    {
        var source = PresentationSource.FromVisual(target)!;
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        TestShell.Flush();
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var deeper in Descendants(child))
            {
                yield return deeper;
            }
        }
    }

    private static string Written(Scene scene) => ((IEditorSurface)scene.Source).Text;

    [STATestMethod]
    public void Writing_shows_the_code_on_the_left_and_its_rendering_on_the_right()
    {
        using var scene = new Scene();

        Assert.AreEqual(Body, Written(scene));
        Assert.IsTrue(scene.Page.IsWriting);
        Assert.IsFalse(scene.Page.IsReading);
        Assert.AreEqual(Visibility.Visible, scene.View.Visibility);
        var code = scene.View.SourcePane.TranslatePoint(default, scene.View);
        var text = scene.View.PreviewPane.TranslatePoint(default, scene.View);
        Assert.IsLessThan(text.X, code.X, "Le code est à gauche.");
        Assert.Contains("Un premier paragraphe.", scene.Editor.Preview!.Map.Text);
        // L'état est une icône, à gauche des volets, à toutes les largeurs : un lecteur d'écran la lit et l'annonce.
        var icon = scene.SheetPage.SaveStateIconHost;
        Assert.IsTrue(icon.IsVisible);
        Assert.Contains("Enregistré", scene.Editor.StateLabel);
        Assert.AreEqual(scene.Editor.StateLabel, icon.ToolTip);
        var outline = scene.SheetPage.OutlineToggle;
        if (outline.IsVisible)
        {
            Assert.IsLessThan(outline.TranslatePoint(default, scene.SheetPage).X, icon.TranslatePoint(default, scene.SheetPage).X, "à gauche de « Plan »");
        }
        scene.SheetPage.Width = 600;
        scene.SheetPage.UpdateLayout();
        TestShell.Flush();
        Assert.IsTrue(icon.IsVisible, "en fenêtre étroite aussi");
        var peer = System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(icon);
        Assert.AreEqual("SaveStateText", peer.GetAutomationId());
        Assert.AreEqual(scene.Editor.StateLabel, peer.GetName());
        Assert.AreEqual(System.Windows.Automation.AutomationLiveSetting.Polite, System.Windows.Automation.AutomationProperties.GetLiveSetting(icon));
        Assert.IsTrue(scene.SheetPage.WriteToggle.IsChecked);
        Assert.IsFalse(scene.SheetPage.ReadToggle.IsChecked);
    }

    [STATestMethod]
    public void A_key_stroke_is_saved_after_a_pause_with_one_version_kept_per_session()
    {
        using var scene = new Scene();
        var title = scene.Vault.App.Sheets.Open(scene.Vault.SheetId).Value.Title;
        var versions = scene.Vault.App.Editing.Versions(scene.Vault.SheetId).Value.Count;

        // Une longue pause le temps de regarder l'état : à dix millisecondes, l'enregistrement pouvait passer avant.
        scene.Editor.SaveDelay = TimeSpan.FromHours(1);
        scene.Select(Body.Length, 0);
        scene.Type("Une suite.");
        Assert.AreNotEqual(SaveState.Saved, scene.Editor.State);
        scene.Editor.SaveDelay = TimeSpan.FromMilliseconds(10);
        scene.WaitSaved();
        scene.Type(" Encore.");
        scene.WaitSaved();

        Assert.AreEqual(Body + "Une suite. Encore.", scene.OnDisk);
        Assert.AreEqual(title, scene.Vault.App.Sheets.Open(scene.Vault.SheetId).Value.Title);
        Assert.HasCount(versions + 1, scene.Vault.App.Editing.Versions(scene.Vault.SheetId).Value);
        Assert.IsTrue(scene.Editor.HasChanged);
    }

    [STATestMethod]
    public void Saves_run_one_at_a_time_and_the_last_text_wins()
    {
        using var scene = new Scene();
        scene.Editor.SaveDelay = TimeSpan.FromHours(1);

        scene.Select(0, 0);
        scene.Type("A");
        var first = scene.Editor.SaveAsync();
        Assert.AreSame(first, scene.Editor.SaveAsync(), "une écriture en cours n'en lance pas une autre");

        // Taper laisse tourner le fil de l'interface : la première écriture peut déjà être finie.
        scene.Type("B");
        var last = scene.Editor.SaveAsync();

        UiThread.Until(() => first.IsCompleted && last.IsCompleted);
        Assert.AreEqual("AB" + Body, scene.OnDisk);
        Assert.AreEqual(SaveState.Saved, scene.Editor.State);
    }

    [STATestMethod]
    public void Windows_line_endings_stay_on_disk_and_the_field_only_sees_new_lines()
    {
        using var scene = new Scene("# Titre\r\n\r\nTexte\r\n");

        Assert.AreEqual("# Titre\n\nTexte\n", Written(scene));
        scene.Select(0, 0);
        scene.Type("A");
        UiThread.Until(() => scene.Editor.State == SaveState.Saved && scene.OnDisk.StartsWith('A'));

        Assert.AreEqual("A# Titre\r\n\r\nTexte\r\n", scene.OnDisk);
    }

    [STATestMethod]
    public void An_untouched_sheet_is_never_written()
    {
        using var scene = new Scene();
        var before = scene.Vault.App.Sheets.Open(scene.Vault.SheetId).Value.Fingerprint;

        scene.Page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => scene.Page.Editor is null);

        Assert.AreEqual(before, scene.Vault.App.Sheets.Open(scene.Vault.SheetId).Value.Fingerprint);
        Assert.IsTrue(scene.Page.IsReading);
    }

    [STATestMethod]
    public void Going_back_to_reading_saves_then_shows_the_new_text()
    {
        using var scene = new Scene();
        scene.Editor.SaveDelay = TimeSpan.FromHours(1);

        scene.Select(Body.Length, 0);
        scene.Type("Une toute nouvelle phrase.");
        Click(scene.SheetPage.ReadToggle);
        UiThread.Until(() => scene.Page.Editor is null && !scene.Page.IsLoading && scene.Page.Reading!.Map.Text.Contains("nouvelle phrase", StringComparison.Ordinal));

        Assert.AreEqual(Body + "Une toute nouvelle phrase.", scene.OnDisk);
        Assert.IsTrue(scene.SheetPage.ReadToggle.IsChecked);
        Assert.IsFalse(scene.SheetPage.WriteToggle.IsChecked);

        Click(scene.SheetPage.ReadToggle);
        Assert.IsTrue(scene.SheetPage.ReadToggle.IsChecked, "Le mode en cours reste choisi.");
        Assert.IsTrue(scene.Page.IsReading);
        Click(scene.SheetPage.WriteToggle);
        UiThread.Until(() => scene.Page.IsWriting);
        Click(scene.SheetPage.WriteToggle);
        Assert.IsTrue(scene.SheetPage.WriteToggle.IsChecked, "Le mode en cours reste choisi.");
        Assert.IsFalse(scene.SheetPage.ReadToggle.IsChecked);
    }

    [STATestMethod]
    public void The_text_menu_of_reading_offers_to_edit_the_sheet()
    {
        using var scene = new Scene();
        scene.Page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => scene.Page.Editor is null);

        // « Écrire », en tête du menu de la fiche, comme partout (rangée 23A).
        var item = scene.SheetPage.TextMenuItems(null).OfType<MenuItem>().Single(entry => (string)entry.Header == EditingText.Write);
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        UiThread.Until(() => scene.Page.Editor is not null);
    }

    [STATestMethod]
    public void Back_saves_first_then_leaves()
    {
        Action? back = null;
        using var scene = new Scene(back: () => back!());
        var (shell, from) = Shown(scene, out back);
        scene.Editor.SaveDelay = TimeSpan.FromHours(1);

        scene.Select(0, 0);
        scene.Type("A");
        scene.Page.BackCommand.Execute(null);
        UiThread.Until(() => ReferenceEquals(shell.Current, from));

        Assert.AreEqual("A" + Body, scene.OnDisk, "le texte est sur le disque quand la vue d'avant paraît");
    }

    /// <summary>
    /// La page de la scène, affichée dans une coquille qui sait quitter une page (rangée 60, lot 2) : « Retour » ramène à la vue
    /// d'avant, après l'avoir enregistrée.
    /// </summary>
    private static (ShellViewModel Shell, NavigationItem From) Shown(Scene scene, out Action back)
    {
        var shell = scene.Test.Shell;
        shell.ShowWorkspace();
        var from = shell.Current;
        shell.GoTo(new NavigationItem(CorePages.Sheet, "Fiche", string.Empty, int.MaxValue, scene.Page));
        shell.Leaving = new LeavingFlow(shell);
        back = () => shell.GoTo(from);
        return (shell, from);
    }

    [STATestMethod]
    public void Leaving_the_view_or_closing_kyfRev_saves_the_last_stroke_before_the_window_closes()
    {
        using var scene = new Scene();
        scene.Editor.SaveDelay = TimeSpan.FromHours(1);

        scene.Select(0, 0);
        scene.Type("A");
        ((Canvas)scene.Window.Content).Children.Remove(scene.SheetPage);
        UiThread.Until(() => scene.OnDisk == "A" + Body);

        ((Canvas)scene.Window.Content).Children.Add(scene.SheetPage);
        TestShell.Flush();
        scene.Select(0, 0);
        scene.Type("B");
        // La fermeture de kyfRev demande d'abord la dernière frappe ; la fenêtre ne se ferme qu'ensuite (rangée 60).
        Assert.IsTrue(ClosingFlowTests.ClosesAfterSaving(scene.Page), "tout est enregistré : la fenêtre peut se fermer");
        Assert.AreEqual("BA" + Body, scene.OnDisk);
        scene.Window.Close();
    }

    [STATestMethod]
    public void The_history_compares_a_version_with_the_text_and_restores_it()
    {
        using var scene = new Scene("Première\n");
        scene.Select(0, 0);
        scene.Type("Ajout. ");
        UiThread.Until(() => scene.OnDisk.StartsWith("Ajout. ", StringComparison.Ordinal));

        scene.Editor.OpenHistoryCommand.Execute(null);
        UiThread.Until(() => scene.Editor.IsHistoryOpen);
        TestShell.Flush();

        var history = scene.Editor.History!;
        Assert.IsTrue(scene.SheetPage.HistoryDialog.IsOpen);
        Assert.IsTrue(history.HasVersions);
        Assert.IsFalse(history.IsEmpty);
        var kept = history.Entries.Count;
        Assert.IsGreaterThanOrEqualTo(1, kept);
        Assert.AreSame(history.Entries[0], history.Selected);
        Assert.Contains("version", history.Summary);
        Assert.StartsWith("Version du ", history.VersionLabel);
        Assert.AreEqual(DiffKind.Changed, history.Rows![0].Kind);
        Assert.AreEqual("Première", history.Rows[0].Left);
        Assert.AreEqual("Ajout. Première", history.Rows[0].Right);
        Assert.AreSame(history.Rows, scene.SheetPage.HistoryDiff.Rows);

        history.AskRestoreCommand.Execute(null);
        Assert.IsTrue(history.IsConfirming);
        history.CancelRestoreCommand.Execute(null);
        Assert.IsTrue(history.IsNotConfirming);
        Assert.Contains("Ajout.", Written(scene), "Rien n'a changé.");

        history.AskRestoreCommand.Execute(null);
        history.RestoreCommand.Execute(null);
        UiThread.Until(() => !scene.Editor.IsHistoryOpen);

        Assert.AreEqual("Première\n", Written(scene));
        Assert.AreEqual("Première\n", scene.OnDisk);
        Assert.AreEqual(SaveState.Saved, scene.Editor.State);
        var versions = scene.Vault.App.Editing.Versions(scene.Vault.SheetId).Value;
        Assert.HasCount(kept + 1, versions);
        Assert.IsTrue(versions.Any(version => scene.Vault.App.Editing.ReadVersion(scene.Vault.SheetId, version.Name).Value.StartsWith("Ajout. ", StringComparison.Ordinal)));
    }

    [STATestMethod]
    public void A_sheet_without_a_version_says_so()
    {
        using var scene = new Scene("Première\n");
        var fresh = scene.Vault.App.Sheets.Create("Biologie", "Neuve", null).Value;

        var history = new VersionsViewModel(scene.Vault.App.Editing, fresh, string.Empty, (_, _) => Task.FromResult(false));

        Assert.IsTrue(history.IsEmpty);
        Assert.IsFalse(history.HasVersions);
        Assert.IsNull(history.Selected);
        Assert.IsNull(history.Rows);
        Assert.AreEqual(string.Empty, history.VersionLabel);
    }

    [STATestMethod]
    public void The_history_closes_by_its_button_and_opens_again()
    {
        using var scene = new Scene("Première\n");
        scene.Editor.OpenHistoryCommand.Execute(null);
        UiThread.Until(() => scene.Editor.IsHistoryOpen);
        TestShell.Flush();
        Assert.IsTrue(scene.SheetPage.HistoryDialog.IsOpen);

        scene.SheetPage.HistoryDialog.Close(KyfRev.DesignSystem.Controls.DialogChoice.Primary);
        TestShell.Flush();
        Assert.IsFalse(scene.Editor.IsHistoryOpen);

        scene.Editor.OpenHistoryCommand.Execute(null);
        UiThread.Until(() => scene.Editor.IsHistoryOpen);
        TestShell.Flush();
        Assert.IsTrue(scene.SheetPage.HistoryDialog.IsOpen);
    }

    [STATestMethod]
    public void A_version_that_cannot_be_read_is_said()
    {
        using var scene = new Scene("Première\n");
        scene.Editor.OpenHistoryCommand.Execute(null);
        UiThread.Until(() => scene.Editor.IsHistoryOpen);
        var history = scene.Editor.History!;
        history.Selected = new VersionEntry(new KyfRev.Application.Model.SheetVersion("inconnue", DateTimeOffset.UnixEpoch, 2048));

        Assert.IsTrue(history.HasProblem);
        Assert.IsNull(history.Rows);
        Assert.AreEqual("2 ko", history.Selected.Size);

        history.RestoreCommand.Execute(null);
        Assert.IsTrue(scene.Editor.IsHistoryOpen);
    }

    [STATestMethod]
    public void Restoring_stops_at_a_conflict_and_nothing_is_lost()
    {
        using var scene = new Scene("Première\n");
        scene.Select(0, 0);
        scene.Type("Ajout. ");
        UiThread.Until(() => scene.OnDisk.StartsWith("Ajout. ", StringComparison.Ordinal));
        scene.Editor.OpenHistoryCommand.Execute(null);
        UiThread.Until(() => scene.Editor.IsHistoryOpen);
        var history = scene.Editor.History!;
        Assert.IsTrue(scene.Vault.App.Editing.Save(scene.Vault.SheetId, "Sur le disque.", scene.Vault.App.Sheets.Open(scene.Vault.SheetId).Value.Fingerprint, 99).Succeeded);

        history.RestoreCommand.Execute(null);
        UiThread.Until(() => history.HasProblem);

        Assert.AreEqual(EditingText.VersionNotRestored, history.Problem);
        Assert.IsTrue(history.IsNotConfirming);
        Assert.AreEqual(SaveState.Conflict, scene.Editor.State);
        Assert.AreEqual("Sur le disque.", scene.OnDisk);
        Assert.Contains("Ajout.", Written(scene));
    }

    [STATestMethod]
    public void Keeping_my_version_after_a_refused_restore_writes_it()
    {
        using var scene = new Scene("Première\n");
        scene.Select(0, 0);
        scene.Type("Ajout. ");
        UiThread.Until(() => scene.OnDisk.StartsWith("Ajout. ", StringComparison.Ordinal));
        scene.WaitSaved();
        scene.Editor.OpenHistoryCommand.Execute(null);
        UiThread.Until(() => scene.Editor.IsHistoryOpen);
        var history = scene.Editor.History!;

        // Un autre programme change la fiche : la version n'est pas remise, et rien n'attend de s'écrire.
        Assert.IsTrue(scene.Vault.App.Editing.Save(scene.Vault.SheetId, "Sur le disque.\n", scene.Vault.App.Sheets.Open(scene.Vault.SheetId).Value.Fingerprint, 99).Succeeded);
        history.AskRestoreCommand.Execute(null);
        history.RestoreCommand.Execute(null);
        UiThread.Until(() => scene.Editor.State == SaveState.Conflict);

        scene.Editor.KeepMineCommand.Execute(null);

        UiThread.Until(() => scene.Editor.State == SaveState.Saved);
        Assert.StartsWith("Ajout. ", scene.OnDisk, "ma version est écrite, et non seulement annoncée");
    }

    [TestMethod]
    public void Changing_the_model_keeps_what_is_written()
    {
        var existing = DiagramEditorViewModel.ForExisting("smartart cycle", "Mes\nÉléments", 3)!;

        existing.SelectedModel = existing.Models.First(item => item.Id == "pyramide");

        Assert.AreEqual(("smartart pyramide", "Mes\nÉléments"), existing.Source(), "c'est ce que propose Office");
        Assert.AreEqual(3, existing.Position);
    }

    [STATestMethod]
    public void A_conflict_compares_the_disk_with_my_text_and_closes()
    {
        using var scene = new Scene("Commun\nPremière\n");
        Assert.IsTrue(scene.Vault.App.Editing.Save(scene.Vault.SheetId, "Commun\nSur le disque\n", scene.Vault.App.Sheets.Open(scene.Vault.SheetId).Value.Fingerprint, 99).Succeeded);
        scene.Select(0, 0);
        scene.Type("Ma ");
        UiThread.Until(() => scene.Editor.State == SaveState.Conflict);

        scene.Editor.CompareConflictCommand.Execute(null);
        UiThread.Until(() => scene.Editor.IsComparingConflict);
        TestShell.Flush();

        Assert.IsTrue(scene.SheetPage.ConflictDialog.IsOpen);
        var rows = scene.Editor.ConflictRows!;
        Assert.AreEqual("Commun", rows[0].Left);
        Assert.AreEqual("Ma Commun", rows[0].Right);
        Assert.AreEqual("Sur le disque", rows[1].Left);
        Assert.AreEqual("Première", rows[1].Right);

        scene.SheetPage.ConflictDialog.Close(KyfRev.DesignSystem.Controls.DialogChoice.Primary);
        TestShell.Flush();
        UiThread.Until(() => !scene.Editor.IsComparingConflict);

        scene.Editor.CompareConflictCommand.Execute(null);
        UiThread.Until(() => scene.Editor.IsComparingConflict);
        scene.Editor.KeepMineCommand.Execute(null);
        UiThread.Until(() => scene.Editor.State == SaveState.Saved);
        Assert.IsFalse(scene.Editor.IsComparingConflict);
    }

    [STATestMethod]
    public void A_change_on_disk_is_a_conflict_that_writes_nothing()
    {
        Action? back = null;
        using var scene = new Scene(back: () => back!());
        var (shell, _) = Shown(scene, out back);
        var shown = shell.Current;
        Assert.IsTrue(scene.Vault.App.Editing.Save(scene.Vault.SheetId, "Sur le disque.", scene.Vault.App.Sheets.Open(scene.Vault.SheetId).Value.Fingerprint, 99).Succeeded);

        scene.Select(0, 0);
        scene.Type("Ma frappe. ");
        UiThread.Until(() => scene.Editor.State == SaveState.Conflict);

        Assert.AreEqual("Sur le disque.", scene.OnDisk);
        Assert.AreEqual(Visibility.Visible, scene.SheetPage.ConflictPanel.Visibility);
        Assert.AreEqual(EditingText.InConflict, scene.Editor.StateLabel);

        scene.Type("Encore. ");
        Assert.AreEqual(SaveState.Conflict, scene.Editor.State, "Écrire ne le tranche pas.");
        scene.Page.StopWritingCommand.Execute(null);
        TestShell.Flush();
        UiThread.Until(() => !scene.Page.StopWritingCommand.IsRunning);
        Assert.IsTrue(scene.Page.IsWriting, "On ne quitte pas sans trancher.");
        // « Retour » ne quitte pas sans trancher non plus : le message des deux versions s'ouvre, et la fiche reste.
        scene.Page.BackCommand.Execute(null);
        var flow = shell.Leaving!;
        UiThread.Until(() => flow.IsDialogOpen);
        Assert.AreSame(shown, shell.Current);
        Assert.AreEqual(ClosingText.Of(new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.Conflict), new Departure(null)).Close, flow.DialogClose);
        flow.Answer(KyfRev.DesignSystem.Controls.DialogChoice.Primary);
        TestShell.Flush();
        Assert.AreSame(shown, shell.Current);
        Assert.AreEqual("Sur le disque.", scene.OnDisk);
    }

    [STATestMethod]
    public void A_sheet_changed_by_another_computer_reloads_while_nothing_was_typed_here()
    {
        using var scene = new Scene();
        var id = scene.Vault.SheetId;
        Assert.AreEqual(SyncedSheet.Untouched, Run(scene.Page.OnDiskChangedAsync(new DiskChanges([id], []))), "le disque dit ce que l'éditeur a lu");
        Assert.AreEqual(SyncedSheet.Untouched, Run(scene.Page.OnDiskChangedAsync(new DiskChanges(["f_autre"], ["f_autre"]))), "une autre fiche");
        Assert.AreEqual(SyncedSheet.Untouched, Run(scene.Page.OnDiskChangedAsync(new DiskChanges([], [id]))), "son suivi seul ne change rien à l'écriture");

        // L'autre poste réécrit la fiche ; la synchronisation l'apporte.
        Assert.IsTrue(scene.Vault.App.Editing.Save(id, "# Mitose\n\nÉcrit sur l'autre poste.\n", scene.Vault.App.Sheets.Open(id).Value.Fingerprint, 99).Succeeded);

        Assert.AreEqual(SyncedSheet.Reloaded, Run(scene.Page.OnDiskChangedAsync(new DiskChanges([id], []))));
        Assert.AreEqual("# Mitose\n\nÉcrit sur l'autre poste.\n", ((IEditorSurface)scene.Source).Text, "le texte du disque remplace celui de l'éditeur");
        Assert.AreEqual(SaveState.Saved, scene.Editor.State);
        Assert.AreEqual(Visibility.Collapsed, scene.SheetPage.ConflictPanel.Visibility);

        // Une frappe ensuite s'enregistre sur la nouvelle version, sans conflit.
        scene.Select(0, 0);
        scene.Type("Ici. ");
        scene.WaitSaved();
        Assert.AreEqual("Ici. # Mitose\n\nÉcrit sur l'autre poste.\n", scene.OnDisk);
    }

    [STATestMethod]
    public void A_sheet_changed_by_another_computer_while_typing_here_shows_the_usual_conflict()
    {
        using var scene = new Scene();
        var id = scene.Vault.SheetId;
        scene.Editor.SaveDelay = TimeSpan.FromMinutes(5);
        scene.Select(0, 0);
        scene.Type("Ma frappe. ");
        Assert.IsTrue(scene.Vault.App.Editing.Save(id, "Sur l'autre poste.", scene.Vault.App.Sheets.Open(id).Value.Fingerprint, 99).Succeeded);

        Assert.AreEqual(SyncedSheet.InConflict, Run(scene.Page.OnDiskChangedAsync(new DiskChanges([id], []))));

        Assert.AreEqual(SaveState.Conflict, scene.Editor.State);
        TestShell.Flush();
        Assert.AreEqual(Visibility.Visible, scene.SheetPage.ConflictPanel.Visibility, "comparer, garder ma version, recharger");
        Assert.AreEqual("Sur l'autre poste.", scene.OnDisk, "rien n'est écrit sans trancher");
        Assert.AreEqual(SyncedSheet.Untouched, Run(scene.Page.OnDiskChangedAsync(new DiskChanges([id], []))), "un conflit attend déjà");

        // Garder ma version : celle de l'autre poste va dans l'historique.
        Click(scene.SheetPage.KeepMineButton);
        scene.WaitSaved();
        Assert.AreEqual("Ma frappe. " + Body, scene.OnDisk);
    }

    [STATestMethod]
    public void A_sheet_read_here_rereads_what_another_computer_wrote()
    {
        using var scene = new Scene();
        var id = scene.Vault.SheetId;
        scene.Page.StopWritingCommand.Execute(null);
        UiThread.Until(() => !scene.Page.IsWriting && scene.Page.Reading is not null && !scene.Page.IsLoading);
        Assert.AreEqual(SyncedSheet.Untouched, Run(scene.Page.OnDiskChangedAsync(new DiskChanges([id], []))), "ce que la vue a déjà lu ne se relit pas");
        Assert.IsTrue(scene.Vault.App.Editing.Save(id, "# Mitose\n\nRelu depuis l'autre poste.\n", scene.Vault.App.Sheets.Open(id).Value.Fingerprint, 99).Succeeded);

        Assert.AreEqual(SyncedSheet.Reloaded, Run(scene.Page.OnDiskChangedAsync(new DiskChanges([id], []))));
        StringAssert.Contains(scene.Page.Reading!.Map.Text, "Relu depuis l'autre poste.", StringComparison.Ordinal);

        // Son suivi changé ailleurs, ou tout à la fois : elle se relit aussi.
        Assert.AreEqual(SyncedSheet.Reloaded, Run(scene.Page.OnDiskChangedAsync(new DiskChanges([], [], Everything: true))));
        Assert.AreEqual(SyncedSheet.Reloaded, Run(scene.Page.OnDiskChangedAsync(new DiskChanges([], [id]))));
    }

    [STATestMethod]
    public void Keeping_my_version_puts_the_disk_one_in_the_history()
    {
        using var scene = new Scene();
        Assert.IsTrue(scene.Vault.App.Editing.Save(scene.Vault.SheetId, "Sur le disque.", scene.Vault.App.Sheets.Open(scene.Vault.SheetId).Value.Fingerprint, 99).Succeeded);
        scene.Select(0, 0);
        scene.Type("Ma frappe. ");
        UiThread.Until(() => scene.Editor.State == SaveState.Conflict);
        var versions = scene.Vault.App.Editing.Versions(scene.Vault.SheetId).Value.Count;

        Click(scene.SheetPage.KeepMineButton);
        scene.WaitSaved();

        Assert.AreEqual("Ma frappe. " + Body, scene.OnDisk);
        Assert.IsGreaterThanOrEqualTo(versions, scene.Vault.App.Editing.Versions(scene.Vault.SheetId).Value.Count);
        Assert.AreEqual(Visibility.Collapsed, scene.SheetPage.ConflictPanel.Visibility);
    }

    [STATestMethod]
    public void Reloading_the_disk_keeps_my_text_in_the_history()
    {
        using var scene = new Scene();
        Assert.IsTrue(scene.Vault.App.Editing.Save(scene.Vault.SheetId, "Sur le disque.", scene.Vault.App.Sheets.Open(scene.Vault.SheetId).Value.Fingerprint, 99).Succeeded);
        scene.Select(0, 0);
        scene.Type("Ma frappe. ");
        UiThread.Until(() => scene.Editor.State == SaveState.Conflict);

        Click(scene.SheetPage.ReloadDiskButton);
        UiThread.Until(() => scene.Editor.State == SaveState.Saved);

        Assert.AreEqual("Sur le disque.", Written(scene));
        Assert.AreEqual("Sur le disque.", scene.OnDisk);
        var versions = scene.Vault.App.Editing.Versions(scene.Vault.SheetId).Value;
        Assert.IsTrue(versions.Any(version => scene.Vault.App.Editing.ReadVersion(scene.Vault.SheetId, version.Name).Value.Contains("Ma frappe.", StringComparison.Ordinal)));
    }

    [STATestMethod]
    public void Without_a_conflict_its_answers_do_nothing()
    {
        using var scene = new Scene();

        scene.Editor.KeepMineCommand.Execute(null);
        scene.Editor.ReloadDiskCommand.Execute(null);
        TestShell.Flush();

        Assert.AreEqual(SaveState.Saved, scene.Editor.State);
        Assert.AreEqual(Body, Written(scene));
    }

    [STATestMethod]
    public void A_refused_save_is_shown_and_can_be_retried()
    {
        using var scene = new Scene();
        var sheet = scene.Vault.App.Sheets.Open(scene.Vault.SheetId).Value;
        var editor = new SheetEditorViewModel(sheet with { Id = "inconnue" }, scene.Vault.App.Editing, scene.Vault.App.Sheets, FakeEnvironment.Markdown())
        {
            SaveDelay = TimeSpan.FromMilliseconds(10),
        };
        var surface = new MarkdownEditor();
        editor.Attach(surface, () => null);

        surface.Document.Insert(0, "A");
        UiThread.Until(() => editor.State == SaveState.Failed);

        Assert.IsTrue(editor.HasFailed);
        Assert.IsTrue(editor.HasProblem);
        Assert.AreEqual(EditingText.SaveFailed, editor.StateLabel);
        editor.RetryCommand.Execute(null);
        UiThread.Until(() => editor.State == SaveState.Failed);
        surface.Document.Insert(0, "B");
        Assert.AreEqual(SaveState.Modified, editor.State);
        Assert.AreEqual(EditingText.Modified, editor.StateLabel);
        UiThread.Until(() => editor.State == SaveState.Failed);
        editor.DismissProblemCommand.Execute(null);
        Assert.IsFalse(editor.HasProblem);
        var finished = editor.FinishAsync();
        UiThread.Until(() => finished.IsCompleted);
        Assert.IsFalse(finished.Result);
    }

    [STATestMethod]
    public void The_marks_of_the_ribbon_wrap_the_selection_and_undo_takes_them_back()
    {
        using var scene = new Scene("un mot ici");
        var ribbon = scene.Ribbon;
        scene.Select(3, 3);
        Assert.IsFalse(scene.Editor.UndoCommand.CanExecute(null));

        Click(ribbon.BoldButton);
        Assert.AreEqual("un **mot** ici", Written(scene));
        Assert.AreEqual(5, scene.Source.SelectionStart);
        Assert.AreEqual(3, scene.Source.SelectionLength);

        Click(ribbon.ItalicButton);
        Assert.AreEqual("un ***mot*** ici", Written(scene));
        Click(ribbon.UnderlineButton);
        Assert.AreEqual("un ***<u>mot</u>*** ici", Written(scene));
        Click(ribbon.StrikeButton);
        Assert.AreEqual("un ***<u>~~mot~~</u>*** ici", Written(scene));
        Click(ribbon.SuperscriptButton);
        Assert.AreEqual("un ***<u>~~<sup>mot</sup>~~</u>*** ici", Written(scene));
        Click(ribbon.SubscriptButton);
        Assert.AreEqual("un ***<u>~~<sup><sub>mot</sub></sup>~~</u>*** ici", Written(scene));

        Assert.IsTrue(scene.Editor.UndoCommand.CanExecute(null));
        Click(ribbon.UndoButton);
        Assert.AreEqual("un ***<u>~~<sup>mot</sup>~~</u>*** ici", Written(scene));
        Assert.IsTrue(scene.Editor.RedoCommand.CanExecute(null));
        Click(ribbon.RedoButton);
        Assert.AreEqual("un ***<u>~~<sup><sub>mot</sub></sup>~~</u>*** ici", Written(scene));
    }

    [STATestMethod]
    public void The_style_list_and_case_menus_act_on_the_text()
    {
        using var scene = new Scene("un mot");
        var ribbon = scene.Ribbon;
        scene.Select(3, 0);
        Assert.AreEqual(EditingText.NormalText, scene.Editor.StyleLabel);

        Choose(ribbon.StyleMenu, EditingText.Heading(2));
        Assert.AreEqual("## un mot", Written(scene));
        Assert.AreEqual(EditingText.Heading(2), scene.Editor.StyleLabel);
        Choose(ribbon.StyleMenu, EditingText.NormalText);
        Assert.AreEqual("un mot", Written(scene));
        Assert.AreEqual(EditingText.NormalText, scene.Editor.StyleLabel);

        Click(ribbon.BulletsButton);
        Assert.AreEqual("- un mot", Written(scene));
        Click(ribbon.NumbersButton);
        Assert.AreEqual("1. un mot", Written(scene));
        Click(ribbon.NumbersButton);
        Assert.AreEqual("un mot", Written(scene));

        scene.Select(0, 6);
        Choose(ribbon.CaseMenu, EditingText.CaseUpper);
        Assert.AreEqual("UN MOT", Written(scene));
        Choose(ribbon.CaseMenu, EditingText.CaseInvert);
        Assert.AreEqual("un mot", Written(scene));
        Choose(ribbon.CaseMenu, EditingText.CaseAlternate);
        Assert.AreEqual("Un MoT", Written(scene));
        Choose(ribbon.CaseMenu, EditingText.CaseWords);
        Assert.AreEqual("Un Mot", Written(scene));
        Choose(ribbon.CaseMenu, EditingText.CaseLower);
        Assert.AreEqual("un mot", Written(scene));
        Choose(ribbon.CaseMenu, EditingText.CaseSentence);
        Assert.AreEqual("Un mot", Written(scene));
    }

    [STATestMethod]
    public void The_ribbon_menus_open_under_their_button()
    {
        using var scene = new Scene();
        var ribbon = scene.Ribbon;

        ribbon.CaseButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        TestShell.Flush();

        Assert.IsTrue(ribbon.CaseMenu.IsOpen);
        Assert.AreSame(ribbon.CaseButton, ribbon.CaseMenu.PlacementTarget);
        ribbon.CaseMenu.IsOpen = false;
    }

    [STATestMethod]
    public void The_insert_tab_shows_its_tools_and_the_home_tab_comes_back()
    {
        using var scene = new Scene();
        var ribbon = scene.Ribbon;
        Assert.AreEqual(Visibility.Visible, ribbon.HomePanel.Visibility);
        Assert.AreEqual(Visibility.Collapsed, ribbon.InsertPanel.Visibility);

        ribbon.InsertTab.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.AreEqual(Visibility.Collapsed, ribbon.HomePanel.Visibility);
        Assert.AreEqual(Visibility.Visible, ribbon.InsertPanel.Visibility);
        Assert.IsFalse(ribbon.HomeTab.IsChecked);
        Assert.IsTrue(ribbon.InsertTab.IsChecked);

        ribbon.HomeTab.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.AreEqual(Visibility.Visible, ribbon.HomePanel.Visibility);
        Assert.IsTrue(ribbon.HomeTab.IsChecked);
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void The_body_that_follows_the_ribbon_uncovers_it_instead_of_letting_it_show_through(ThemeKind theme)
    {
        // Du plus étroit au très large : le ruban ne doit se voir nulle part sous le corps de la page pendant qu'il le suit.
        foreach (var width in new[] { 470d, 760d, 1000d, 1400d, 2200d })
        {
            using var scene = new Scene("# Mitose\n\nUn premier paragraphe.\n\n## Prophase\n\nLa suite.\n", width, theme);
            var page = scene.SheetPage;
            TestShell.Flush();
            Assert.AreEqual(Visibility.Visible, page.RibbonRow.Visibility);
            var push = page.RibbonRow.ActualHeight + page.RibbonRow.Margin.Bottom;
            Assert.IsGreaterThan(20, push);

            // À mi-chemin de son trajet : le corps couvre encore la moitié basse du ruban.
            page.Body.RenderTransform = new System.Windows.Media.TranslateTransform(0, -push / 2);
            page.UpdateLayout();
            // Deux images de la page : avec le ruban, puis sans lui. Là où le corps le couvre, elles sont les mêmes : rien du
            // ruban ne transparaît dans les vides du corps, à gauche et à droite de la fiche.
            byte[] Pixels(System.Windows.Media.Imaging.BitmapSource image)
            {
                var all = new byte[image.PixelWidth * 4 * image.PixelHeight];
                image.CopyPixels(all, image.PixelWidth * 4, 0);
                return all;
            }
            var withRibbon = page.Capture($"entree-ecriture-{theme}-{width:0}");
            var shown = Pixels(withRibbon);
            page.RibbonRow.Opacity = 0;
            page.UpdateLayout();
            var hidden = Pixels(page.Capture($"entree-ecriture-{theme}-{width:0}-sans-ruban"));
            page.RibbonRow.Opacity = 1;
            var stride = withRibbon.PixelWidth * 4;
            int Different(int top, int bottom)
            {
                var count = 0;
                for (var y = Math.Max(0, top); y < Math.Min(withRibbon.PixelHeight, bottom); y++)
                {
                    for (var x = 0; x < withRibbon.PixelWidth; x++)
                    {
                        var at = (y * stride) + (x * 4);
                        if (Math.Abs(shown[at] - hidden[at]) > 2 || Math.Abs(shown[at + 1] - hidden[at + 1]) > 2 || Math.Abs(shown[at + 2] - hidden[at + 2]) > 2 || Math.Abs(shown[at + 3] - hidden[at + 3]) > 2)
                        {
                            count++;
                        }
                    }
                }
                return count;
            }

            var ribbon = page.RibbonRow.TranslatePoint(default, page);
            var body = page.Body.TranslatePoint(default, page);
            Assert.AreEqual(ribbon.Y + (push / 2), body.Y, 1.5, "le corps est à mi-hauteur du ruban");
            var edge = (int)Math.Ceiling(body.Y) + 1;
            Assert.IsGreaterThan(8, (int)(ribbon.Y + push) - edge, $"{width:0} : la bande couverte est assez haute pour être regardée");
            Assert.AreEqual(0, Different(edge, (int)Math.Ceiling(ribbon.Y + push) + 4), $"{theme}, {width:0} px : le ruban ne se voit pas sous le corps qui le couvre");
            Assert.IsGreaterThan(50, Different((int)ribbon.Y, edge - 2), $"{theme}, {width:0} px : au-dessus du corps, le ruban se voit");
            page.Body.ClearValue(UIElement.RenderTransformProperty);
        }
    }

    [STATestMethod]
    public void Beside_a_pane_that_comes_or_goes_the_sheet_read_glides_with_it()
    {
        using var scene = new Scene("# Mitose\n\nUn premier paragraphe.\n\n## Prophase\n\nLa suite.\n\n## Métaphase\n\nLa fin.\n");
        var page = scene.SheetPage;
        // En écriture, rien ne glisse : la fenêtre de l'éditeur ne se déplace pas ainsi.
        Assert.IsTrue(scene.Page.IsWriting);
        Assert.IsFalse(page.FollowPane(scene.Page));
        scene.Page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => !scene.Page.IsWriting);
        TestShell.Flush();
        Assert.IsTrue(scene.Page.ShowsOutline, "la fenêtre est assez large pour le plan en colonne");
        var head = page.SheetHead;
        var centered = page.Centered().ToList();
        Assert.IsGreaterThanOrEqualTo(3, centered.Count, "les feuilles, le texte, les écarts, l'en-tête ; pas la barre de défilement");
        CollectionAssert.DoesNotContain(centered, page.SheetText);
        Assert.IsFalse(page.FollowPane(scene.Page), "rien n'a changé");
        // Les essais coupent les transitions ; celui-ci les rend, le temps de les voir.
        KyfRev.DesignSystem.Controls.Transitions.Skip = false;
        try
        {
            // Le plan s'en va : il ne rend sa place qu'une fois parti, et la fiche glisse d'avance vers celle qu'elle aura.
            var freed = page.OutlinePane.ActualWidth + page.OutlinePane.Margin.Right;
            var middle = page.SheetArea.TranslatePoint(new Point(page.SheetArea.ActualWidth / 2, 0), page.Body).X;
            scene.Page.IsOutlineOn = false;
            Assert.IsFalse(scene.Page.ShowsOutline);
            Assert.IsInstanceOfType<System.Windows.Media.TranslateTransform>(head.RenderTransform, "la fiche part vers sa future place");
            var move = (System.Windows.Media.TranslateTransform)head.RenderTransform;
            var furthest = 0.0;
            UiThread.AsSoonAs(() =>
            {
                furthest = Math.Min(furthest, move.X);
                return page.OutlinePane.Visibility == Visibility.Collapsed;
            });
            page.UpdateLayout();
            Assert.AreEqual(System.Windows.Media.Transform.Identity, head.RenderTransform, "le plan parti, la mise en page lui donne cette place : plus de décalage");
            Assert.IsLessThan(-1, furthest, "elle a glissé vers la gauche pendant que le plan s'en allait");
            Assert.IsGreaterThanOrEqualTo((-freed / 2) - 0.5, furthest, "pas plus loin que sa future place");
            var recentred = page.SheetArea.TranslatePoint(new Point(page.SheetArea.ActualWidth / 2, 0), page.Body).X;
            Assert.AreEqual(middle - (freed / 2), recentred, 0.5);
            foreach (var element in centered)
            {
                Assert.AreEqual(System.Windows.Media.Transform.Identity, element.RenderTransform);
            }

            // Il revient : la mise en page déplace la fiche tout de suite, et elle repart de là où elle était.
            scene.Page.IsOutlineOn = true;
            page.UpdateLayout();
            Assert.IsInstanceOfType<System.Windows.Media.TranslateTransform>(head.RenderTransform);
            Assert.AreEqual(-freed / 2, ((System.Windows.Media.TranslateTransform)head.RenderTransform).X, 0.5, "elle n'a pas encore bougé à l'écran");
            UiThread.Until(() => head.RenderTransform == System.Windows.Media.Transform.Identity);
            foreach (var element in centered)
            {
                Assert.AreEqual(System.Windows.Media.Transform.Identity, element.RenderTransform, "arrivée, plus rien n'est décalé");
            }

            // Une page qu'on redimensionne ne fait rien glisser, même si le modèle annonce de nouveau ses volets.
            page.Width -= 60;
            page.UpdateLayout();
            TestShell.Flush();
            Assert.AreEqual(System.Windows.Media.Transform.Identity, head.RenderTransform);
            Assert.IsFalse(page.FollowCenter(), "la mise en page n'a rien déplacé depuis");

            // Le plan rappelé pendant qu'il s'en va : la fiche reprend sa place.
            scene.Page.IsOutlineOn = false;
            Assert.IsInstanceOfType<System.Windows.Media.TranslateTransform>(head.RenderTransform);
            scene.Page.IsOutlineOn = true;
            Assert.AreEqual(System.Windows.Media.Transform.Identity, head.RenderTransform);
            TestShell.Flush();
        }
        finally
        {
            KyfRev.DesignSystem.Controls.Transitions.Skip = true;
        }
    }

    [STATestMethod]
    public void Changing_mode_moves_nothing_between_reading_and_revising_and_brings_the_ribbon_in_when_writing()
    {
        using var scene = new Scene();
        var page = scene.SheetPage;
        Assert.IsFalse(page.ShowMode(scene.Page), "le même mode : rien ne bouge");
        // Les essais coupent les transitions ; celui-ci les rend, le temps de les voir.
        KyfRev.DesignSystem.Controls.Transitions.Skip = false;
        try
        {
            // D'Écrire à Lire : l'image de l'éditeur reste, puis s'efface en fondu sur la lecture, qui ne paraît pas depuis rien.
            // Le ruban part d'un coup, avec l'éditeur qu'il montrait : les barres de la lecture prennent sa rangée au même instant.
            scene.Page.ToggleWritingCommand.Execute(null);
            UiThread.AsSoonAs(() => !scene.Page.IsWriting);
            // En Markdown, tout s'est enregistré sans attendre : la suite se fait avant l'image suivante, que l'on attend ici.
            // La fiche part avec le ruban, au plus tôt (rangée 42C) : on la voit glisser avant que la lecture ne se range.
            UiThread.AsSoonAs(() => page.Body.RenderTransform is System.Windows.Media.TranslateTransform);
            Assert.IsTrue(page.IsCovered, "l'image de l'éditeur, le temps que la lecture se mette en place");
            TestShell.Flush();
            Assert.IsFalse(page.SheetText.HasAnimatedProperties, "la lecture ne paraît pas en fondu depuis rien");
            Assert.AreEqual(Visibility.Collapsed, page.RibbonRow.Visibility, "le ruban ne reste pas par-dessus les barres de la lecture");
            Assert.IsNull(page.RibbonRow.DataContext, "ni lié à un éditeur qui n'existe plus");
            UiThread.Until(() => !page.IsCovered);
            TestShell.Flush();
            Assert.IsNotInstanceOfType<System.Windows.Media.TranslateTransform>(page.SheetText.RenderTransform, "le texte qu'on lit ne bouge pas");

            // De Lire à Réviser, et retour : le même texte, au même endroit. Rien ne s'estompe, rien ne bouge.
            page.SheetText.BeginAnimation(UIElement.OpacityProperty, null);
            scene.Page.IsReviseOn = true;
            TestShell.Flush();
            Assert.IsTrue(scene.Page.IsRevising);
            Assert.IsFalse(page.SheetText.HasAnimatedProperties, "de Lire à Réviser, pas de saut");
            scene.Page.IsReadOn = true;
            TestShell.Flush();
            Assert.IsFalse(page.SheetText.HasAnimatedProperties, "ni de Réviser à Lire");

            // De Lire à Écrire : le ruban descend en fondu, une fois l'éditeur ouvert.
            scene.Page.ToggleWritingCommand.Execute(null);
            UiThread.Until(() => scene.Page.IsWriting);
            Assert.AreEqual(Visibility.Visible, page.RibbonRow.Visibility);
            Assert.IsTrue(page.Ribbon.HasAnimatedProperties, "le ruban est tenu invisible, puis paraît");
            Assert.AreSame(scene.Page.Editor, page.RibbonRow.DataContext, "il montre le nouvel éditeur");
            // Le corps de la page a le fond de la fenêtre : en glissant, il découvre le ruban au lieu de le laisser voir
            // d'avance dans ses vides, à gauche et à droite de la fiche.
            Assert.AreSame(page.FindResource("Kyf.Brush.Background"), page.Body.Background);
            UiThread.AsSoonAs(() => page.Ribbon.RenderTransform is System.Windows.Media.TranslateTransform);
            Assert.IsInstanceOfType<System.Windows.Media.TranslateTransform>(page.Ribbon.RenderTransform, "en descendant");

            // En Markdown, sans moteur à attendre, la fiche lue laisse la place aussitôt.
            UiThread.Until(() => page.SheetText.Visibility == Visibility.Collapsed);
            Assert.IsTrue(page.SheetText.IsHitTestVisible, "de retour en lecture, le texte répondra de nouveau");

            // Le cadre du mode choisi a glissé sous Écrire, et la barre de révision descend avant de céder sa place.
            var modes = (KyfRev.DesignSystem.Controls.SlidingSelectionPanel)System.Windows.Media.VisualTreeHelper.GetParent(page.WriteToggle);
            Assert.AreEqual(page.WriteToggle.TransformToAncestor(modes).Transform(default).X, modes.Selection!.Value.Left, 0.5, "le cadre est sous le mode choisi");
            Assert.AreEqual(Dock.Bottom, KyfRev.DesignSystem.Controls.Transitions.GetShownFrom(page.ReviewHost));
            Assert.IsFalse(KyfRev.DesignSystem.Controls.Transitions.GetShown(page.ReviewHost), "en écriture, la barre de révision s'en va");
            UiThread.Until(() => page.ReviewHost.Visibility == Visibility.Collapsed);
            Assert.IsNull(page.ReviewHost.Clip, "partie, il ne reste rien de son trajet");

            // Les volets viennent de leur bord, et suivent ce que la page décide de montrer.
            Assert.AreEqual(Dock.Left, KyfRev.DesignSystem.Controls.Transitions.GetShownFrom(page.OutlinePane));
            Assert.AreEqual(Dock.Right, KyfRev.DesignSystem.Controls.Transitions.GetShownFrom(page.PassagesPane));
            Assert.AreEqual(Dock.Right, KyfRev.DesignSystem.Controls.Transitions.GetShownFrom(page.BacklinksPane));
            Assert.AreEqual(Dock.Left, KyfRev.DesignSystem.Controls.Transitions.GetShownFrom(page.OutlineOverlay));
            Assert.AreEqual(Dock.Right, KyfRev.DesignSystem.Controls.Transitions.GetShownFrom(page.PassagesOverlay));
            Assert.AreEqual(Dock.Right, KyfRev.DesignSystem.Controls.Transitions.GetShownFrom(page.BacklinksOverlay));
            Assert.AreEqual(scene.Page.ShowsOutline, KyfRev.DesignSystem.Controls.Transitions.GetShown(page.OutlinePane));
            Assert.AreEqual(scene.Page.ShowsPassages, KyfRev.DesignSystem.Controls.Transitions.GetShown(page.PassagesPane));
        }
        finally
        {
            KyfRev.DesignSystem.Controls.Transitions.Skip = true;
        }
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light, 470d)]
    [DataRow(ThemeKind.Dark, 470d)]
    [DataRow(ThemeKind.Light, 900d)]
    [DataRow(ThemeKind.Dark, 900d)]
    [DataRow(ThemeKind.Light, 1200d)]
    [DataRow(ThemeKind.Dark, 1200d)]
    [DataRow(ThemeKind.Light, 2560d)]
    [DataRow(ThemeKind.Dark, 2560d)]
    public void From_revising_writing_opens_in_one_gesture_and_the_reading_takes_over_through_the_sheet(ThemeKind theme, double width)
    {
        using var scene = new Scene(width: width, theme: theme);
        var page = scene.SheetPage;
        scene.Page.IsReviseOn = true;
        UiThread.Until(() => scene.Page.IsReading && scene.Page.IsRevising && !page.IsCovered);
        TestShell.Flush();
        var modes = new List<(bool Writing, bool Revising)>();
        scene.Page.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(SheetPageViewModel.IsWriting) or nameof(SheetPageViewModel.IsRevising))
            {
                modes.Add((scene.Page.IsWriting, scene.Page.IsRevising));
            }
        };
        KyfRev.DesignSystem.Controls.Transitions.Skip = false;
        try
        {
            // De Réviser à Écrire (rangée 42A) : un seul geste. L'éditeur est demandé tout de suite, sans arrêt en Lire, et
            // le ruban descend pendant que l'image de la fiche à trous s'efface.
            scene.Page.IsWriteOn = true;
            UiThread.Until(() => scene.Page.IsWriting);
            CollectionAssert.DoesNotContain(modes, (false, false), "jamais en Lire entre les deux");
            Assert.IsFalse(scene.Page.IsRevising);
            Assert.IsTrue(scene.Page.IsWriteOn);
            Assert.AreEqual(Visibility.Visible, page.RibbonRow.Visibility);
            Assert.IsTrue(page.Ribbon.HasAnimatedProperties, "le ruban part avec le clic, tenu invisible puis descendant");
            // Aucune image ne reste posée : ni celle de la fiche à trous, ni celle des barres de la révision.
            UiThread.Until(() => !page.IsCovered && !page.AreBarsCovered, SheetPage.CoverPatience + TimeSpan.FromSeconds(2));
            UiThread.Until(() => page.SheetText.Visibility == Visibility.Collapsed);
            Assert.IsFalse(page.IsTextArriving);

            // D'Écrire à Lire (rangées 42B et 42C) : l'image du ruban remonte avec la fiche, puis l'image de l'éditeur
            // s'efface sur la feuille et le texte lu n'y paraît qu'ensuite ; jamais les deux textes ensemble.
            scene.Page.IsReadOn = true;
            UiThread.AsSoonAs(() => !scene.Page.IsWriting);
            UiThread.AsSoonAs(() => page.Body.RenderTransform is System.Windows.Media.TranslateTransform || !page.IsCovered);
            Assert.AreEqual(Visibility.Collapsed, page.RibbonRow.Visibility, "le ruban a cédé sa place");
            var text = page.SheetText.TextOnly;
            Assert.IsNotNull(text, "la lecture a son texte à part de sa feuille");
            var together = false;
            var arrived = false;
            // Relevé à chaque image dessinée : tant que l'image de l'éditeur se voit, le texte lu ne se voit pas.
            void Look(object? sender, EventArgs e) => together |= page.IsTextArriving && page.IsCovered && page.ModeCover.Opacity > 0.05 && text.Opacity > 0.05;
            System.Windows.Media.CompositionTarget.Rendering += Look;
            UiThread.AsSoonAs(() =>
            {
                arrived |= page.IsTextArriving;
                return !page.IsCovered && !page.IsTextArriving;
            }, SheetPage.CoverPatience + TimeSpan.FromSeconds(2));
            System.Windows.Media.CompositionTarget.Rendering -= Look;
            Assert.IsTrue(arrived, "le relais est passé par la feuille");
            Assert.IsFalse(together, "les deux textes ne se sont pas vus l'un sur l'autre");
            Assert.AreEqual(1d, text.Opacity, "le texte lu est là, entier");
            Assert.IsFalse(text.HasAnimatedProperties, "et rien ne reste de son arrivée");
            Assert.IsFalse(page.AreBarsCovered, "l'image du ruban est partie");
            Assert.IsTrue(scene.Page.IsReadOn);
        }
        finally
        {
            KyfRev.DesignSystem.Controls.Transitions.Skip = true;
        }
    }

    [STATestMethod]
    public void Asking_to_write_again_while_writing_is_being_left_keeps_the_editor()
    {
        using var scene = new Scene();
        var page = scene.SheetPage;
        var editor = scene.Page.Editor;
        var kept = 0;
        scene.Page.WritingKept += (_, _) => kept++;
        var modes = new List<(bool Writing, bool Revising)>();
        scene.Page.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(SheetPageViewModel.IsWriting) or nameof(SheetPageViewModel.IsRevising))
            {
                modes.Add((scene.Page.IsWriting, scene.Page.IsRevising));
            }
        };

        // « Réviser » puis « Écrire » pendant l'enregistrement (rangée 42D) : le dernier clic gagne. L'éditeur n'est jamais
        // parti, et la vue n'avait encore rien posé pour son départ : elle n'a rien à retirer.
        scene.Type("\n\nUne suite.");
        scene.Page.IsReviseOn = true;
        scene.Page.IsWriteOn = true;
        Assert.IsTrue(scene.Page.IsWriteOn, "le cadre revient sous Écrire tout de suite");
        Assert.IsFalse(scene.Page.IsReviseOn);
        UiThread.Until(() => scene.OnDisk.Contains("Une suite.", StringComparison.Ordinal));
        TestShell.Flush();
        Assert.AreSame(editor, scene.Page.Editor, "le même éditeur");
        Assert.IsTrue(scene.Page.IsWriting);
        Assert.IsFalse(scene.Page.IsRevising);
        Assert.IsEmpty(modes, "ni Lire ni Réviser n'ont paru");
        Assert.AreEqual(0, kept);
        Assert.IsFalse(page.IsCovered);

        // « Écrire » redemandé plus tard, l'image de l'éditeur et celle du ruban déjà prises : la vue les retire.
        var leaving = scene.Page.LeavingWriting!;
        scene.Page.LeavingWriting = async () =>
        {
            await leaving().ConfigureAwait(true);
            scene.Page.IsWriteOn = true;
        };
        scene.Page.IsReadOn = true;
        UiThread.Until(() => kept == 1);
        TestShell.Flush();
        scene.Page.LeavingWriting = leaving;
        Assert.AreSame(editor, scene.Page.Editor, "toujours le même éditeur");
        Assert.IsTrue(scene.Page.IsWriting);
        Assert.IsEmpty(modes);
        Assert.IsFalse(page.IsCovered, "pas d'image de l'éditeur par-dessus lui");
        Assert.IsFalse(page.AreBarsCovered, "ni d'image du ruban");
        Assert.AreEqual(Visibility.Visible, page.RibbonRow.Visibility);

        // Et l'on peut encore le quitter, cette fois pour de bon.
        scene.Page.IsReadOn = true;
        UiThread.Until(() => scene.Page.IsReading && !scene.Page.IsLoading);
        Assert.AreEqual(1, kept);
        Assert.IsNull(scene.Page.Editor);
        Assert.IsFalse(scene.Page.IsRevising);
    }

    [STATestMethod]
    public void From_writing_reading_and_revising_wait_for_the_save_and_the_last_one_wins()
    {
        using var scene = new Scene();
        var modes = new List<(bool Writing, bool Revising)>();
        scene.Page.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(SheetPageViewModel.IsWriting) or nameof(SheetPageViewModel.IsRevising))
            {
                modes.Add((scene.Page.IsWriting, scene.Page.IsRevising));
            }
        };

        // « Réviser » depuis Écrire : l'éditeur s'efface d'abord sur la lecture, en Lire, puis la révision s'y pose. Fondre
        // l'éditeur directement dans la fiche à trous montrait deux mises en page qui ne se ressemblent pas.
        scene.Page.IsReviseOn = true;
        UiThread.Until(() => scene.Page.IsReading && scene.Page.IsRevising);
        Assert.AreEqual((false, false), modes[0], "l'éditeur s'en va sur la lecture, en Lire");
        Assert.AreEqual((false, true), modes[^1], "puis la révision s'y pose");
        CollectionAssert.DoesNotContain(modes, (true, true), "jamais la révision sous l'éditeur");
        Assert.IsTrue(scene.Page.IsReviseOn);

        // « Réviser » puis « Lire » pendant l'enregistrement : la lecture paraît en Lire, sans passer par Réviser, et relue.
        scene.Page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => scene.Page.IsWriting && scene.Page.Editor?.Preview is not null);
        TestShell.Flush();
        Assert.IsFalse(scene.Page.IsRevising, "en écriture, la révision est quittée");
        scene.Type("\n\nUne suite.");
        modes.Clear();
        scene.Page.IsReviseOn = true;
        scene.Page.IsReadOn = true;
        UiThread.Until(() => scene.Page.IsReading && !scene.Page.IsLoading);
        TestShell.Flush();
        Assert.IsFalse(scene.Page.IsRevising);
        Assert.IsTrue(scene.Page.IsReadOn);
        CollectionAssert.DoesNotContain(modes, (false, true), "jamais en révision à l'écran");
        Assert.Contains("Une suite.", scene.OnDisk);
        Assert.IsFalse(scene.Page.ShowsOpening, "relue au retour, la fiche ne dit pas qu'elle s'ouvre");

        // Ctrl+E depuis Réviser (d'un seul geste), puis Ctrl+E : le retour se fait en Réviser, par Lire.
        scene.Page.IsReviseOn = true;
        UiThread.Until(() => scene.Page.IsRevising);
        scene.Page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => scene.Page.IsWriting && scene.Page.Editor?.Preview is not null);
        Assert.IsFalse(scene.Page.IsRevising);
        scene.Page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => scene.Page.IsReading && scene.Page.IsRevising);
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void One_line_marks_the_chosen_ribbon_tab_and_follows_it(ThemeKind theme)
    {
        using var scene = new Scene(theme: theme);
        var ribbon = scene.Ribbon;
        var tabs = ribbon.RibbonTabs;
        Assert.IsTrue(KyfRev.DesignSystem.Controls.Transitions.GetHasSharedIndicator(ribbon.HomeTab), "les onglets laissent le trait au panneau");
        // Le trait est un ornement : sa couche est dans le ruban, pour paraître et descendre avec lui.
        Assert.IsTrue(System.Windows.Documents.AdornerLayer.GetAdornerLayer(tabs).IsDescendantOf(ribbon));
        Rect Under(FrameworkElement tab) => tab.TransformToAncestor(tabs).TransformBounds(new Rect(tab.RenderSize));
        Assert.AreEqual(Under(ribbon.HomeTab), KyfRev.DesignSystem.Controls.Transitions.IndicatedTab(tabs), "un trait commun, sous l'Accueil");

        ribbon.InsertTab.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        TestShell.Flush();

        Assert.AreEqual(Under(ribbon.InsertTab), KyfRev.DesignSystem.Controls.Transitions.IndicatedTab(tabs), "il suit l'onglet choisi");
        // Le trait est dessiné au-dessus de la page : l'image est celle de toute la fenêtre.
        RuledPaperPixels.Capture((FrameworkElement)VisualTreeHelper.GetChild(scene.Window, 0), $"ruban-trait-commun-{(theme == ThemeKind.Dark ? "sombre" : "clair")}");
        // Le cadre du mode choisi, dessiné par la rangée : à regarder dans les captures.
        RuledPaperPixels.Capture(scene.SheetPage.ModeSwitch, $"modes-{(theme == ThemeKind.Dark ? "sombre" : "clair")}");
    }

    [STATestMethod]
    public void The_table_grid_follows_the_keyboard_and_inserts()
    {
        using var scene = new Scene("|");
        var ribbon = scene.Ribbon;
        ribbon.InsertTab.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        TestShell.Flush();
        scene.Select(1, 0);

        ribbon.TableButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        TestShell.Flush();
        Assert.IsTrue(ribbon.TablePopup.IsOpen);
        var chooser = ribbon.Chooser;
        Assert.AreEqual("3 colonnes × 3 lignes", chooser.Label);
        foreach (var key in new[] { Key.Right, Key.Down, Key.Down, Key.Left, Key.Up, Key.Right })
        {
            PressKey(chooser, key);
        }
        Assert.AreEqual(4, chooser.Rows);
        Assert.AreEqual(4, chooser.Columns);
        PressKey(chooser, Key.A);
        Assert.AreEqual(4, chooser.Rows);
        for (var i = 0; i < 6; i++)
        {
            PressKey(chooser, Key.Up);
            PressKey(chooser, Key.Left);
        }
        Assert.AreEqual("1 colonne × 1 ligne", chooser.Label);
        PressKey(chooser, Key.Right);
        PressKey(chooser, Key.Enter);

        Assert.IsFalse(ribbon.TablePopup.IsOpen);
        Assert.AreEqual("|\n\n| Colonne 1 | Colonne 2 |\n| --- | --- |\n|   |   |\n", Written(scene));
    }

    [STATestMethod]
    public void The_table_grid_follows_the_mouse()
    {
        using var scene = new Scene(string.Empty);
        var ribbon = scene.Ribbon;
        var chooser = ribbon.Chooser;
        ribbon.TablePopup.IsOpen = true;
        TestShell.Flush();
        var cells = Descendants(chooser).OfType<UniformGrid>().Single().Children.OfType<Border>().ToList();
        var cell = cells[(1 * TableChooser.Maximum) + 3];

        cell.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });
        Assert.AreEqual(2, chooser.Rows);
        Assert.AreEqual(4, chooser.Columns);
        cell.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.MouseUpEvent, Source = cell });
        cell.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
        TestShell.Flush();

        Assert.Contains("Colonne 4", Written(scene));
        ribbon.TablePopup.IsOpen = false;
    }

    [STATestMethod]
    public void The_code_menu_creates_a_block_then_changes_its_language()
    {
        using var scene = new Scene(string.Empty);
        var ribbon = scene.Ribbon;

        Choose(ribbon.CodeMenu, "Python");
        Assert.AreEqual("```python\n\n```\n", Written(scene));
        Assert.AreEqual("```python\n".Length, scene.Source.TextArea.Caret.Offset, "Le curseur est dans le bloc.");

        Choose(ribbon.CodeMenu, "C#");
        Assert.AreEqual("```csharp\n\n```\n", Written(scene));
        Choose(ribbon.CodeMenu, EditingText.PlainCode);
        Assert.AreEqual("```\n\n```\n", Written(scene));
    }

    [STATestMethod]
    public void Rule_and_formula_are_written_as_markdown()
    {
        using var scene = new Scene("texte");
        var ribbon = scene.Ribbon;
        ribbon.InsertTab.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        TestShell.Flush();

        scene.Select(0, 5);
        Click(ribbon.FormulaButton);
        Assert.AreEqual("$texte$", Written(scene));
        scene.Select(7, 0);
        Click(ribbon.RuleButton);
        Assert.AreEqual("$texte$\n\n---\n", Written(scene));
    }

    [STATestMethod]
    public void An_example_of_formula_fills_the_field()
    {
        using var scene = new Scene("texte");

        scene.Editor.UseFormulaExampleCommand.Execute(SheetEditorViewModel.FormulaExamples[1]);

        Assert.AreEqual("\\frac{a}{b}", scene.Editor.FormulaTex);
    }

    [STATestMethod]
    public void The_preview_draws_a_formula_and_shows_what_it_cannot_draw()
    {
        var preview = new FormulaPreview();
        Assert.IsNull(preview.Content);

        preview.Tex = "\\frac{a}{b}";
        Assert.IsInstanceOfType<Viewbox>(preview.Content);

        preview.Tex = "\\nope{y}";
        Assert.AreEqual("$$\\nope{y}$$", ((TextBlock)preview.Content).Text, "ce qui ne se dessine pas reste lisible");

        preview.Tex = "   ";
        Assert.IsNull(preview.Content);
    }

    [STATestMethod]
    public void A_link_is_asked_with_the_selection_as_its_text()
    {
        using var scene = new Scene("voir la page ici");
        var ribbon = scene.Ribbon;
        ribbon.InsertTab.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        TestShell.Flush();
        scene.Select(5, 7);

        Click(ribbon.LinkButton);
        Assert.IsTrue(scene.Editor.IsLinkOpen);
        Assert.AreEqual("la page", scene.Editor.LinkLabel);

        scene.Editor.LinkAddress = "https://exemple.org";
        scene.Editor.AnswerLinkCommand.Execute(true);
        Assert.IsFalse(scene.Editor.IsLinkOpen);
        Assert.AreEqual("voir [la page](https://exemple.org) ici", Written(scene));

        scene.Editor.StartLinkCommand.Execute(null);
        scene.Editor.LinkLabel = string.Empty;
        scene.Editor.LinkAddress = "https://a.org";
        scene.Editor.AnswerLinkCommand.Execute(true);
        Assert.Contains("[https://a.org](https://a.org)", Written(scene));

        var before = Written(scene);
        scene.Editor.StartLinkCommand.Execute(null);
        scene.Editor.AnswerLinkCommand.Execute(false);
        Assert.AreEqual(before, Written(scene));
        scene.Editor.StartLinkCommand.Execute(null);
        scene.Editor.LinkAddress = "https://b.org";
        scene.SheetPage.LinkDialog.IsOpen = false;
        TestShell.Flush();
        Assert.AreEqual(before, Written(scene));
    }

    private static DataObject Files(params string[] paths) => new(DataFormats.FileDrop, paths);

    private static string TemporaryImage(string name, int size = 16)
    {
        var folder = Directory.CreateTempSubdirectory("kyfrev-image").FullName;
        var path = Path.Combine(folder, name);
        File.WriteAllBytes(path, new byte[size]);
        return path;
    }

    [STATestMethod]
    public void Chosen_images_go_next_to_the_sheet_and_their_links_into_the_text()
    {
        using var scene = new Scene("texte\n");
        scene.Select(6, 0);
        var path = TemporaryImage("Schéma [1].png");
        scene.View.PickImages = () => [path];

        scene.Ribbon.ImagesButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        UiThread.Until(() => Written(scene).Contains("![Schéma 1]", StringComparison.Ordinal));

        Assert.IsFalse(scene.Editor.HasProblem);
        Assert.StartsWith("texte\n![Schéma 1](", Written(scene));
        Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);

        scene.View.PickImages = () => [];
        var before = Written(scene);
        scene.Ribbon.ImagesButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        TestShell.Flush();
        Assert.AreEqual(before, Written(scene));
    }

    [STATestMethod]
    public void An_image_refused_or_too_large_is_said_and_the_text_stays()
    {
        using var scene = new Scene("texte");
        var wrong = TemporaryImage("notes.txt");
        var huge = TemporaryImage("grande.png");
        using (var stream = new FileStream(huge, FileMode.Open))
        {
            stream.SetLength(SheetEditorViewModel.MaximumImage + 1);
        }

        var refused = scene.Editor.InsertImageFilesAsync([wrong]);
        UiThread.Until(() => refused.IsCompleted);
        Assert.Contains("notes.txt", scene.Editor.Problem!);
        var tooLarge = scene.Editor.InsertImageFilesAsync([huge]);
        UiThread.Until(() => tooLarge.IsCompleted);
        Assert.AreEqual(EditingText.ImageTooLarge("grande.png"), scene.Editor.Problem);
        var missing = scene.Editor.InsertImageFilesAsync([Path.Combine(Path.GetDirectoryName(huge)!, "absente.png")]);
        UiThread.Until(() => missing.IsCompleted);
        Assert.IsTrue(scene.Editor.HasProblem);

        Assert.AreEqual("texte", Written(scene));
        Directory.Delete(Path.GetDirectoryName(wrong)!, recursive: true);
        Directory.Delete(Path.GetDirectoryName(huge)!, recursive: true);
    }

    [STATestMethod]
    public void Pasted_text_keeps_new_lines_and_a_pasted_image_goes_next_to_the_sheet()
    {
        using var scene = new Scene("x");
        scene.Select(1, 0);

        scene.Source.Paste(new DataObject(DataFormats.UnicodeText, "un\r\ndeux\rtrois"));
        Assert.AreEqual("xun\ndeux\ntrois", Written(scene));

        var bitmap = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[4], 4);
        scene.Source.Paste(new DataObject(DataFormats.Bitmap, bitmap));
        UiThread.Until(() => Written(scene).Contains("![image](", StringComparison.Ordinal));

        var path = TemporaryImage("collee.png");
        var files = Files(path, "notes.txt");
        scene.Source.Paste(files);
        UiThread.Until(() => Written(scene).Contains("![collee](", StringComparison.Ordinal));
        Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);

        var before = Written(scene);
        scene.Source.Paste(new DataObject(DataFormats.Html, "<b>rien</b>"));
        Assert.AreEqual(before, Written(scene));
    }

    [STATestMethod]
    public void A_busy_clipboard_is_said_and_nothing_is_pasted()
    {
        using var scene = new Scene("x");

        scene.Editor.Report(EditingText.ClipboardBusy);

        Assert.AreEqual(EditingText.ClipboardBusy, scene.Editor.Problem);
        Assert.IsTrue(scene.SheetPage.DismissButton.Command.CanExecute(null));
        Assert.IsTrue(System.Windows.Input.ApplicationCommands.Paste.CanExecute(null, scene.Source.TextArea), "Vérifier le collage n'ouvre pas le presse-papiers, qu'un autre programme peut tenir.");
        scene.SheetPage.DismissButton.Command.Execute(null);
        Assert.IsFalse(scene.Editor.HasProblem);
    }

    [STATestMethod]
    public void The_gallery_shows_its_models_by_category_and_previews_the_chosen_one()
    {
        var gallery = DiagramGalleryViewModel.For(GalleryKind.SmartArt);

        Assert.AreEqual(EditingText.GallerySmartArtTitle, gallery.Title);
        Assert.AreEqual(EditingText.GalleryAll, gallery.Categories[0]);
        Assert.HasCount(17, gallery.Items);
        Assert.IsTrue(gallery.Items.All(item => item.Thumbnail.Shapes.Length > 0));
        Assert.AreEqual(gallery.Items[0], gallery.SelectedItem);

        gallery.SelectedCategory = "Cycle";
        Assert.AreEqual("cycle radial", string.Join(' ', gallery.Items.Select(item => item.Id)));
        Assert.AreEqual("cycle", gallery.SelectedItem!.Id, "Le modèle choisi n'est plus montré : le premier le remplace.");

        var previews = new List<string?>();
        gallery.PropertyChanged += (_, e) => previews.Add(e.PropertyName);
        gallery.SelectedItem = gallery.Items[1];
        Assert.Contains(nameof(DiagramGalleryViewModel.Preview), previews);
        Assert.AreEqual(KyfRev.Rendering.Diagrams.SmartArt.Draw("radial", gallery.Items[1].Sample)!.Description, gallery.Preview!.Description);
        Assert.IsNull(gallery.MermaidCode);

        gallery.SelectedCategory = EditingText.GalleryAll;
        Assert.AreEqual("radial", gallery.SelectedItem!.Id, "Toujours montré : il reste choisi.");
    }

    [STATestMethod]
    [DataRow(GalleryKind.Schema, EditingText.GallerySchemaTitle, 9)]
    [DataRow(GalleryKind.Chart, EditingText.GalleryChartTitle, 6)]
    public void The_gallery_of_schemas_and_charts_shows_mermaid(GalleryKind kind, string title, int count)
    {
        var gallery = DiagramGalleryViewModel.For(kind);

        Assert.AreEqual(title, gallery.Title);
        Assert.HasCount(count, gallery.Items);
        Assert.IsTrue(gallery.IsMermaid);
        Assert.IsFalse(gallery.IsDrawn);
        Assert.IsNull(gallery.Preview);
        Assert.IsNotNull(gallery.MermaidCode);
    }

    [STATestMethod]
    public void The_gallery_opens_on_schemas_from_the_ribbon_and_reads_as_code_without_the_hidden_page()
    {
        using var scene = new Scene("Avant\n");

        scene.Editor.OpenGalleryCommand.Execute(GalleryKind.Schema);
        TestShell.Flush();

        var view = scene.SheetPage.GalleryContent;
        Assert.AreEqual(Visibility.Visible, view.MermaidPreview.IsVisible ? Visibility.Visible : Visibility.Collapsed);
        Assert.IsFalse(view.PreviewView.IsVisible);
        Assert.IsTrue(view.MermaidPreview.ShowsCode);
        Assert.AreEqual(scene.Editor.Gallery!.MermaidCode, view.MermaidPreview.Code);

        scene.Editor.AnswerGalleryCommand.Execute(true);
        TestShell.Flush();

        var editor = scene.SheetPage.DiagramEditorContent;
        Assert.AreEqual(scene.Editor.DiagramEditor, editor.DataContext);
        Assert.IsTrue(editor.MermaidPreview.IsVisible);
        Assert.IsFalse(editor.PreviewView.IsVisible);
        scene.Editor.DiagramEditor!.ShowsCode = true;
        TestShell.Flush();
        Assert.IsTrue(editor.CodeBox.IsVisible);
        Assert.AreEqual(scene.Editor.DiagramEditor.MermaidCode, editor.CodeBox.Text);

        scene.Editor.AnswerDiagramEditorCommand.Execute(true);
        Assert.Contains("```mermaid\n%% kyfrev etapes\n", scene.Source.Text);
        Assert.Contains("\nflowchart LR\n", scene.Source.Text);
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_check_box_takes_the_text_color_of_the_theme(ThemeKind theme)
    {
        using var scene = new Scene("Avant\n");
        scene.Test.Design.Theme = theme;
        TestShell.Flush();
        scene.Editor.OpenGalleryCommand.Execute(GalleryKind.Schema);
        scene.Editor.AnswerGalleryCommand.Execute(true);
        TestShell.Flush();

        var box = scene.SheetPage.DiagramEditorContent.CodeToggle;
        box.ApplyTemplate();
        var text = (System.Windows.Media.SolidColorBrush)box.Foreground;
        var ground = ThemeColors.For(theme)[ColorRole.Surface];

        Assert.IsGreaterThanOrEqualTo(4.5, new TokenColor(text.Color.A, text.Color.R, text.Color.G, text.Color.B).ContrastWith(ground));
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_combo_box_draws_its_chevron_in_the_text_color_of_the_theme(ThemeKind theme)
    {
        using var scene = new Scene("Avant\n");
        scene.Test.Design.Theme = theme;
        TestShell.Flush();
        scene.Editor.OpenGalleryCommand.Execute(GalleryKind.Schema);
        scene.Editor.AnswerGalleryCommand.Execute(true);
        TestShell.Flush();

        var choice = scene.SheetPage.DiagramEditorContent.ModelChoice;
        choice.ApplyTemplate();
        var toggle = (System.Windows.Controls.Primitives.ToggleButton)choice.Template.FindName("Toggle", choice);
        var text = (System.Windows.Media.SolidColorBrush)toggle.Foreground;
        var ground = ThemeColors.For(theme)[ColorRole.Surface];

        Assert.IsGreaterThanOrEqualTo(4.5, new TokenColor(text.Color.A, text.Color.R, text.Color.G, text.Color.B).ContrastWith(ground));
    }

    [STATestMethod]
    public void The_gallery_has_nothing_to_show_without_a_model()
    {
        using var scene = new Scene("Avant\n");
        var drawn = DiagramGalleryViewModel.For(GalleryKind.SmartArt);
        drawn.SelectedItem = null;
        var written = DiagramGalleryViewModel.For(GalleryKind.Chart);
        written.SelectedItem = null;

        Assert.IsNull(drawn.Preview);
        Assert.IsNull(written.MermaidCode);

        scene.Editor.OpenGalleryCommand.Execute(GalleryKind.SmartArt);
        scene.Editor.Gallery!.SelectedItem = null;
        scene.Editor.AnswerGalleryCommand.Execute(true);

        Assert.IsFalse(scene.Editor.IsGalleryOpen);
        Assert.IsFalse(scene.Editor.IsDiagramEditorOpen, "Aucun modèle choisi : il n'y a rien à composer.");
    }

    [TestMethod]
    [DataRow("smartart cycle", "a\nb", "cycle")]
    [DataRow("smartart  matrice", "a", "matrice")]
    public void The_editor_opens_on_a_smartart_of_the_sheet(string info, string code, string layout)
    {
        var editor = DiagramEditorViewModel.ForExisting(info, code, 12)!;

        Assert.AreEqual(layout, editor.SelectedModel.Id);
        Assert.AreEqual(code, editor.Source()!.Value.Code);
        Assert.AreEqual(12, editor.Position);
    }

    [TestMethod]
    [DataRow("python")]
    [DataRow("smartart")]
    [DataRow("smartart inconnu")]
    [DataRow("mermaid")]
    public void The_editor_stays_closed_on_anything_else(string info) =>
        Assert.IsNull(DiagramEditorViewModel.ForExisting(info, "x", 0));

    [STATestMethod]
    public void The_gallery_writes_a_code_block_in_the_markdown()
    {
        using var scene = new Scene("Avant\n");
        scene.Editor.OpenGalleryCommand.Execute(GalleryKind.SmartArt);
        Assert.IsTrue(scene.Editor.IsGalleryOpen);

        scene.Editor.AnswerGalleryCommand.Execute(false);
        Assert.IsFalse(scene.Editor.IsGalleryOpen);
        Assert.IsFalse(scene.Editor.IsDiagramEditorOpen);
        Assert.DoesNotContain("smartart", scene.Source.Text);

        scene.Editor.OpenGalleryCommand.Execute(GalleryKind.SmartArt);
        scene.Editor.AnswerGalleryCommand.Execute(true);
        var editor = scene.Editor.DiagramEditor!;
        foreach (var node in editor.Nodes)
        {
            node.Text = string.Empty;
        }
        editor.Nodes[0].Text = "Un";
        editor.Nodes[1].Text = "Deux";
        scene.Editor.AnswerDiagramEditorCommand.Execute(true);
        Assert.Contains("```smartart blocs\nUn\nDeux\n```", scene.Source.Text);
    }

    [STATestMethod]
    public void The_gallery_is_a_list_of_drawings_with_their_names()
    {
        using var scene = new Scene("Avant\n");
        scene.Editor.OpenGalleryCommand.Execute(GalleryKind.SmartArt);
        TestShell.Flush();

        var view = scene.SheetPage.GalleryContent;
        Assert.AreEqual(scene.Editor.Gallery, view.DataContext);
        Assert.IsTrue(scene.SheetPage.GalleryDialog.IsOpen);
        Assert.HasCount(17, view.ItemList.Items);
        Assert.AreEqual(scene.Editor.Gallery!.Categories.Count, view.CategoryList.Items.Count);
        Assert.AreEqual(scene.Editor.Gallery.Preview!.Description, view.PreviewView.Scene!.Description);
    }

    [STATestMethod]
    public void A_dropped_image_lands_where_it_is_dropped()
    {
        using var scene = new Scene("début\n\nfin");
        var path = TemporaryImage("posee.png");

        Assert.IsTrue(scene.Source.DropImages(Files(path), 6));
        UiThread.Until(() => Written(scene).Contains("![posee](", StringComparison.Ordinal));
        Assert.StartsWith("début\n![posee](", Written(scene));
        Assert.IsFalse(scene.Source.DropImages(Files("notes.txt"), 0));
        Assert.IsFalse(scene.Source.DropImages(new DataObject(DataFormats.UnicodeText, "texte"), 0));
        Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
    }

    [STATestMethod]
    public void Double_brackets_propose_the_other_sheets_and_a_choice_writes_an_ordinary_link()
    {
        using var scene = new Scene("Voir ");
        var app = scene.Vault.App;
        app.Sheets.Create("Biologie", "Méiose", null);
        app.Sheets.Create("Histoire", "Révolution", null);
        scene.Select(5, 0);

        scene.Type("[[me");
        UiThread.Until(() => scene.Editor.HasProposals);
        Assert.HasCount(1, scene.Editor.Proposals);
        Assert.IsTrue(scene.View.ProposalsPopup.IsOpen);
        Assert.AreEqual("Méiose", scene.Editor.ActiveProposal!.Title);

        Assert.IsTrue(scene.Editor.TakeKey(Key.Enter, ModifierKeys.None));
        Assert.AreEqual("Voir [Méiose](M%C3%A9iose.md)".Replace("M%C3%A9iose.md", "Méiose.md", StringComparison.Ordinal), Written(scene));
        Assert.IsFalse(scene.Editor.HasProposals);
        Assert.IsFalse(scene.View.ProposalsPopup.IsOpen);
    }

    [STATestMethod]
    public void The_list_of_sheets_takes_its_keys_and_stays_closed_after_escape()
    {
        using var scene = new Scene("Voir ");
        var app = scene.Vault.App;
        app.Sheets.Create("Biologie", "Méiose", null);
        app.Sheets.Create("Histoire", "Révolution", null);
        scene.Select(5, 0);
        scene.Type("[[");
        UiThread.Until(() => scene.Editor.Proposals.Count == 2);
        var first = scene.Editor.ActiveProposal!;

        Assert.IsTrue(scene.Editor.TakeKey(Key.Down, ModifierKeys.None));
        Assert.AreNotEqual(first, scene.Editor.ActiveProposal);
        Assert.IsTrue(scene.Editor.TakeKey(Key.Up, ModifierKeys.None));
        Assert.AreEqual(first, scene.Editor.ActiveProposal);
        Assert.IsTrue(scene.Editor.TakeKey(Key.Up, ModifierKeys.None));
        Assert.AreNotEqual(first, scene.Editor.ActiveProposal);
        Assert.IsFalse(scene.Editor.TakeKey(Key.A, ModifierKeys.None));

        Assert.IsTrue(scene.Editor.TakeKey(Key.Escape, ModifierKeys.None));
        Assert.IsFalse(scene.Editor.HasProposals);
        scene.Type("m");
        Assert.IsFalse(scene.Editor.HasProposals, "Échap vaut pour cette saisie.");
        Assert.IsFalse(scene.Editor.TakeKey(Key.Escape, ModifierKeys.None));

        scene.Type(" [[");
        Assert.IsTrue(scene.Editor.HasProposals, "Une nouvelle saisie rouvre la liste.");
        scene.Type("zzz");
        Assert.IsFalse(scene.Editor.HasProposals);
        Assert.IsFalse(scene.Editor.TakeKey(Key.Enter, ModifierKeys.None));
        scene.Editor.ChooseProposalCommand.Execute(first);
    }

    [STATestMethod]
    public void A_choice_also_replaces_closing_brackets_and_a_click_chooses()
    {
        using var scene = new Scene("[[]]");
        scene.Vault.App.Sheets.Create("Biologie", "Méiose", null);
        scene.Select(2, 0);
        UiThread.Until(() => scene.Editor.HasProposals);

        var item = (ListBoxItem)scene.View.ProposalsList.ItemContainerGenerator.ContainerFromIndex(0);
        Assert.IsNotNull(item);
        item.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseLeftButtonUpEvent });
        TestShell.Flush();

        Assert.AreEqual("[Méiose](Méiose.md)", Written(scene));
    }

    [STATestMethod]
    [DataRow("`[[")]
    [DataRow("```\n[[")]
    public void No_list_of_sheets_in_code(string text)
    {
        using var scene = new Scene(string.Empty);
        scene.Vault.App.Sheets.Create("Biologie", "Méiose", null);

        scene.Type(text);
        TestShell.Flush();

        Assert.IsFalse(scene.Editor.HasProposals);
    }

    [STATestMethod]
    public void The_keys_of_the_text_act_on_it()
    {
        using var scene = new Scene("un mot");
        scene.Select(3, 3);

        Assert.IsTrue(scene.Editor.TakeKey(Key.B, ModifierKeys.Control));
        Assert.AreEqual("un **mot**", Written(scene));
        Assert.IsTrue(scene.Editor.TakeKey(Key.I, ModifierKeys.Control));
        Assert.AreEqual("un ***mot***", Written(scene));
        Assert.IsTrue(scene.Editor.TakeKey(Key.U, ModifierKeys.Control));
        Assert.AreEqual("un ***<u>mot</u>***", Written(scene));
        Assert.IsTrue(scene.Editor.TakeKey(Key.F3, ModifierKeys.Shift));
        Assert.AreEqual("un ***<u>MOT</u>***", Written(scene));
        Assert.IsTrue(scene.Editor.TakeKey(Key.S, ModifierKeys.Control));
        scene.WaitSaved();
        Assert.IsFalse(scene.Editor.TakeKey(Key.Q, ModifierKeys.Control));
    }

    [STATestMethod]
    public void Enter_keeps_new_lines_and_the_indent_and_tab_leaves_the_field()
    {
        using var scene = new Scene("  liste");
        scene.Select(7, 0);
        scene.Source.TextArea.Focus();

        PressKey(scene.Source, Key.Enter);
        Assert.AreEqual("  liste\n  ", Written(scene));
        Assert.AreEqual(10, scene.Source.TextArea.Caret.Offset);

        PressKey(scene.Source, Key.Tab);
        Assert.AreEqual("  liste\n  ", Written(scene), "Tab n'écrit rien : ce n'est pas un piège pour le clavier.");
    }

    [STATestMethod]
    public void A_key_taken_by_the_list_does_not_reach_the_field()
    {
        using var scene = new Scene("[[");
        scene.Vault.App.Sheets.Create("Biologie", "Méiose", null);
        scene.Select(2, 0);
        UiThread.Until(() => scene.Editor.HasProposals);

        PressKey(scene.Source, Key.Escape);

        Assert.IsFalse(scene.Editor.HasProposals);
        Assert.AreEqual("[[", Written(scene));
    }

    [STATestMethod]
    public void A_stray_carriage_return_never_reaches_the_disk()
    {
        using var scene = new Scene(string.Empty);

        scene.Source.Document.Insert(0, "a\r\nb\rc");

        Assert.AreEqual("a\nb\nc", Written(scene));
    }

    [STATestMethod]
    public void A_wrong_word_is_underlined_except_in_code_and_under_the_caret()
    {
        using var scene = new Scene("Une ékole ici.\n\n`ékole` et [lien](ékole.md)\n\n```\nékole\n```\n");
        var layer = scene.Source.SpellingLayer;

        UiThread.Until(() => layer.MistakesOf("Une ékole ici.") is not null);
        Assert.HasCount(1, layer.MistakesOf("Une ékole ici.")!);
        UiThread.Until(() => layer.MistakesOf("`ékole` et [lien](ékole.md)") is not null);
        Assert.IsEmpty(layer.MistakesOf("`ékole` et [lien](ékole.md)")!);
        Assert.IsNull(layer.MistakesOf("ékole"), "Le code n'est pas soumis au correcteur.");

        scene.Select(0, 0);
        var image = new RenderTargetBitmap(1400, 900, 96, 96, PixelFormats.Pbgra32);
        image.Render(scene.Source);
        Assert.AreEqual(1400, image.PixelWidth);
    }

    [STATestMethod]
    public void The_menu_of_a_wrong_word_offers_its_replacements()
    {
        using var scene = new Scene("l'ékole ici");

        var items = scene.Source.MenuItemsAt(3);
        Assert.AreEqual(EditingText.Paste, ((MenuItem)items[2]).Header);
        Assert.IsInstanceOfType<Separator>(items[3]);
        var first = (MenuItem)items[4];
        Assert.AreEqual("école", first.Header);
        Assert.AreEqual("écoles", ((MenuItem)items[5]).Header);
        Assert.AreEqual(EditingText.AddToDictionary, ((MenuItem)items[6]).Header);

        first.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.AreEqual("l'école ici", Written(scene));
        Assert.HasCount(3, scene.Source.MenuItemsAt(3), "Un mot juste n'a que le presse-papiers.");
    }

    [STATestMethod]
    public void A_word_added_to_the_dictionary_is_no_longer_a_mistake()
    {
        using var scene = new Scene("Une ékole ici.");
        var layer = scene.Source.SpellingLayer;
        UiThread.Until(() => layer.MistakesOf("Une ékole ici.") is { Count: 1 });

        var add = scene.Source.MenuItemsAt(5).OfType<MenuItem>().First(item => (string)item.Header == EditingText.AddToDictionary);
        add.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

        UiThread.Until(() => scene.Vault.Spelling.Added.Count == 1);
        Assert.AreEqual("ékole", scene.Vault.Spelling.Added[0]);
        UiThread.Until(() => layer.MistakesOf("Une ékole ici.") is { Count: 0 });
    }

    [STATestMethod]
    public void On_an_encrypted_vault_the_menu_says_the_word_lasts_until_closing()
    {
        using var scene = new Scene("Une ékole ici.");
        scene.Vault.Spelling.AddsUntilClosing = true;

        var headers = scene.Source.MenuItemsAt(5).OfType<MenuItem>().Select(item => (string)item.Header).ToList();

        Assert.Contains(EditingText.AcceptUntilClosing, headers);
        Assert.DoesNotContain(EditingText.AddToDictionary, headers);
    }

    [STATestMethod]
    public void In_code_and_outside_a_word_the_menu_only_offers_the_clipboard()
    {
        using var scene = new Scene("```\nékole\n```\n\n  ");

        Assert.HasCount(3, scene.Source.MenuItemsAt(5));
        Assert.HasCount(3, scene.Source.MenuItemsAt(Written(scene).Length));
    }

    [STATestMethod]
    public void The_rendering_follows_the_writing()
    {
        using var scene = new Scene();

        scene.Select(Body.Length, 0);
        scene.Type("**Nouvelle** phrase.");
        UiThread.Until(() => scene.Editor.Preview!.Map.Text.Contains("Nouvelle phrase.", StringComparison.Ordinal));

        Assert.IsEmpty(scene.Editor.Preview!.Passages);
    }

    [STATestMethod]
    public void Remaking_the_rendering_keeps_the_place()
    {
        var body = string.Join("\n\n", Enumerable.Range(1, 400).Select(i => $"Paragraphe numéro {i}."));
        using var scene = new Scene(body);
        var scroller = Descendants(scene.View.PreviewText).OfType<ScrollViewer>().First();
        UiThread.Until(() => !scene.View.PreviewText.HasPendingWork);
        scroller.ScrollToVerticalOffset(2000);
        TestShell.Flush();
        var before = scroller.VerticalOffset;
        Assert.IsGreaterThan(0, before);

        scene.Select(0, 0);
        scene.Type("A");
        UiThread.Until(() => scene.Editor.Preview!.Map.Text.StartsWith('A') && !scene.View.PreviewText.HasPendingWork);
        UiThread.Until(() => Math.Abs(scroller.VerticalOffset - before) < 1);
    }

    [STATestMethod]
    public void Without_the_room_the_rendering_takes_the_place_of_the_code()
    {
        using var scene = new Scene(width: 700);

        Assert.IsFalse(scene.Editor.PreviewFits);
        Assert.AreEqual(Visibility.Visible, scene.View.SourcePane.Visibility);
        Assert.AreEqual(Visibility.Collapsed, scene.View.PreviewPane.Visibility);
        Assert.IsFalse(scene.Ribbon.PreviewToggle.IsChecked);

        scene.Editor.IsPreviewOn = true;
        TestShell.Flush();
        Assert.AreEqual(Visibility.Collapsed, scene.View.SourcePane.Visibility);
        Assert.AreEqual(Visibility.Visible, scene.View.PreviewPane.Visibility);

        scene.Editor.IsPreviewOn = false;
        TestShell.Flush();
        Assert.AreEqual(Visibility.Visible, scene.View.SourcePane.Visibility);
    }

    [STATestMethod]
    public void With_the_room_the_rendering_can_be_hidden()
    {
        using var scene = new Scene();
        Assert.IsTrue(scene.Ribbon.PreviewToggle.IsChecked);

        scene.Editor.IsPreviewOn = false;
        TestShell.Flush();

        Assert.AreEqual(Visibility.Visible, scene.View.SourcePane.Visibility);
        Assert.AreEqual(Visibility.Collapsed, scene.View.PreviewPane.Visibility);
    }

    [STATestMethod]
    public void In_markdown_a_click_in_the_outline_brings_the_heading_to_the_top()
    {
        var text = "# Mitose\n\n" + string.Concat(Enumerable.Range(1, 80).Select(index => $"Ligne {index}\n")) + "## Conclusion\n\n" + string.Concat(Enumerable.Range(1, 80).Select(index => $"Suite {index}\n"));
        var surface = new MarkdownEditor { Text = text, Width = 600, Height = 300 };
        var window = new Window { Content = surface, Left = -10000, Top = -10000, SizeToContent = SizeToContent.WidthAndHeight, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        try
        {
            TestShell.Flush();
            ((IEditorSurface)surface).GoToHeading("Conclusion", 0);
            TestShell.Flush();
            var line = surface.Document.GetLineByOffset(surface.CaretOffset);
            Assert.AreEqual("## Conclusion", surface.Document.GetText(line), "le curseur est sur le titre");
            Assert.AreEqual(surface.TextArea.TextView.GetVisualTopByDocumentLine(line.LineNumber), surface.VerticalOffset, 1, "le titre est en haut de la vue");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void An_editor_comes_back_on_its_text_when_attached_again()
    {
        using var scene = new Scene();
        var other = new MarkdownEditor();

        scene.Editor.Attach(other, () => null);
        other.Document.Insert(0, "A");
        Assert.AreEqual(SaveState.Modified, scene.Editor.State);

        // Rattaché à son premier champ, il y revient avec le texte laissé dans l'autre, non enregistré : rien ne se perd (rangée 60, 2A).
        scene.Editor.Attach(scene.Source, () => null);
        Assert.AreEqual("A" + Body, Written(scene));
    }

    [STATestMethod]
    public void A_new_page_opening_on_a_missing_sheet_says_why()
    {
        using var scene = new Scene();
        scene.Page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => scene.Page.Editor is null);
        Assert.IsTrue(scene.Vault.App.Trash.TrashSheet(scene.Vault.SheetId).Succeeded);

        scene.Page.StartWritingCommand.Execute(null);
        UiThread.Until(() => scene.Page.HasProblem);

        Assert.IsTrue(scene.Page.IsReading);
    }

    private static DocumentLineStyle StyleOf(MarkdownEditor source, int number)
    {
        var view = source.TextArea.TextView;
        var visual = view.GetOrConstructVisualLine(source.Document.GetLineByNumber(number));
        return new DocumentLineStyle(visual);
    }

    private sealed class DocumentLineStyle(VisualLine line)
    {
        public Brush? At(int column) => line.Elements.First(element => element.RelativeTextOffset <= column && column < element.RelativeTextOffset + element.DocumentLength).TextRunProperties.ForegroundBrush;

        public FontWeight WeightAt(int column) => line.Elements.First(element => element.RelativeTextOffset <= column && column < element.RelativeTextOffset + element.DocumentLength).TextRunProperties.Typeface.Weight;
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    [DataRow(ThemeKind.HighContrast)]
    public void The_text_and_its_syntax_take_the_colors_of_the_theme(ThemeKind theme)
    {
        using var scene = new Scene("# Titre\n\nTexte **gras** et <u>mot</u> [lien](a.md)\n\n- liste\n\n```\ncode\n```\n", theme: theme);
        var source = scene.Source;
        var text = (SolidColorBrush)source.Foreground;
        var emphasis = source.EmphasisBrush;
        var syntax = source.SyntaxBrush;

        var heading = StyleOf(source, 1);
        Assert.AreEqual(emphasis, heading.At(2));
        Assert.AreEqual(FontWeights.SemiBold, heading.WeightAt(2));
        var plain = StyleOf(source, 3);
        Assert.AreEqual(text.Color, ((SolidColorBrush)plain.At(0)!).Color, "Le texte suit le thème : jamais noir sur sombre.");
        Assert.AreEqual(syntax, plain.At(6));
        Assert.AreEqual(source.TagBrush, plain.At("Texte **gras** et ".Length));
        Assert.AreEqual(emphasis, plain.At("Texte **gras** et <u>mot</u> [".Length));
        Assert.AreEqual(syntax, plain.At("Texte **gras** et <u>mot</u> [lien](".Length));
        Assert.AreEqual(syntax, StyleOf(source, 5).At(0));
        Assert.AreEqual(syntax, StyleOf(source, 8).At(0));
        Assert.AreEqual(text.Color, ((SolidColorBrush)source.TextArea.Caret.CaretBrush).Color);
        Assert.AreEqual(((SolidColorBrush)scene.Window.TryFindResource("Kyf.Brush.Surface")).Color, ((SolidColorBrush)source.Background).Color);
    }

    private static Color Ground(DependencyObject element)
    {
        for (var current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            var brush = current switch
            {
                Border border => border.Background,
                Panel panel => panel.Background,
                Control control => control.Background,
                _ => null,
            };
            if (brush is SolidColorBrush { Color.A: 255 } solid)
            {
                return solid.Color;
            }
        }
        return Colors.White;
    }

    private static double Contrast(Color first, Color second)
    {
        static double Luminance(Color color) => new TokenColor(255, color.R, color.G, color.B).RelativeLuminance;
        var (light, dark) = (Math.Max(Luminance(first), Luminance(second)), Math.Min(Luminance(first), Luminance(second)));
        return (light + 0.05) / (dark + 0.05);
    }

    /// <summary>Le texte visible et actif atteint 4,5:1 sur son fond, calculé élément par élément.</summary>
    private static List<string> ContrastFaults(DependencyObject root)
    {
        var faults = new List<string>();
        foreach (var block in Descendants(root).OfType<TextBlock>().Where(block => block is { IsVisible: true, IsEnabled: true } && block.Text.Length > 0))
        {
            var foreground = ((SolidColorBrush)block.Foreground).Color;
            var ratio = Contrast(foreground, Ground(block));
            if (ratio < 4.5)
            {
                faults.Add($"{block.Text} : {ratio:0.00}");
            }
        }
        return faults;
    }

    /// <summary>En contraste élevé, les couleurs sont celles de Windows, qui garantit leurs paires ; sur ce poste, elles ne sont pas celles d'un vrai thème.</summary>
    private static List<string> Faults(ThemeKind theme, DependencyObject root) => theme == ThemeKind.HighContrast ? [] : ContrastFaults(root);

    /// <summary>Rien ne dépasse du ruban : ses groupes passent à la ligne, jamais de défilement horizontal.</summary>
    private static List<string> OverflowFaults(FrameworkElement ribbon)
    {
        var faults = new List<string>();
        foreach (var element in Descendants(ribbon).OfType<FrameworkElement>().Where(element => element.IsVisible && element is Button or TextBlock or ToggleButton))
        {
            var bounds = element.TransformToAncestor(ribbon).TransformBounds(new Rect(element.RenderSize));
            if (bounds.Left < -0.5 || bounds.Right > ribbon.ActualWidth + 0.5)
            {
                faults.Add($"{element.GetType().Name} {element.Name} : {bounds.Right:0} > {ribbon.ActualWidth:0}");
            }
        }
        return faults;
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light, 1400)]
    [DataRow(ThemeKind.Dark, 1400)]
    [DataRow(ThemeKind.HighContrast, 1400)]
    [DataRow(ThemeKind.Light, 420)]
    [DataRow(ThemeKind.Dark, 420)]
    [DataRow(ThemeKind.HighContrast, 420)]
    [DataRow(ThemeKind.Dark, 800)]
    public void The_ribbon_is_readable_and_stays_in_its_frame(ThemeKind theme, int width)
    {
        using var scene = new Scene(width: width, theme: theme);
        var ribbon = scene.Ribbon;

        foreach (var tab in new[] { ribbon.HomeTab, ribbon.InsertTab })
        {
            tab.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            TestShell.Flush();
            var contrast = Faults(theme, ribbon);
            Assert.IsEmpty(contrast, string.Join(", ", contrast));
            var overflow = OverflowFaults(ribbon);
            Assert.IsEmpty(overflow, string.Join(", ", overflow));
        }
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    [DataRow(ThemeKind.HighContrast)]
    public void The_list_of_sheets_and_the_table_grid_are_readable(ThemeKind theme)
    {
        using var scene = new Scene("[[", theme: theme);
        scene.Vault.App.Sheets.Create("Biologie", "Méiose", null);
        scene.Select(2, 0);
        UiThread.Until(() => scene.Editor.HasProposals);
        TestShell.Flush();

        var list = Faults(theme, scene.View.ProposalsList);
        Assert.IsEmpty(list, string.Join(", ", list));
        Assert.IsNotEmpty(Descendants(scene.View.ProposalsList).OfType<TextBlock>().ToList());

        scene.Ribbon.TablePopup.IsOpen = true;
        TestShell.Flush();
        var grid = Faults(theme, scene.Ribbon.Chooser);
        Assert.IsEmpty(grid, string.Join(", ", grid));
        scene.Ribbon.TablePopup.IsOpen = false;
    }

    /// <summary>
    /// Rangée 33C dans le code Markdown : « À réviser dans l'ordre » écrit ou retire la ligne au-dessus de la liste
    /// numérotée du curseur, comme une frappe ; hors d'une telle liste, il ne peut rien.
    /// </summary>
    [STATestMethod]
    public void In_the_markdown_the_ribbon_writes_the_in_order_line_above_the_list()
    {
        const string layers = "## Couches\n1. Physique\n2. Liaison\n\nAprès.\n";
        using var scene = new Scene(layers, 1280);
        var ribbon = scene.Ribbon;
        scene.Select(layers.IndexOf("Après", StringComparison.Ordinal), 0);
        Assert.IsNull(scene.Editor.Tools?.InOrder);
        Assert.IsFalse(ribbon.InOrderBox.IsEnabled, "hors d'une liste numérotée");

        scene.Select(layers.IndexOf("Liaison", StringComparison.Ordinal), 0);
        Assert.IsFalse(scene.Editor.Tools?.InOrder);
        Assert.IsTrue(ribbon.InOrderBox.IsEnabled);
        ribbon.InOrderBox.Command.Execute(null);
        Assert.AreEqual("## Couches\n<!-- kyfrev liste ordre -->\n1. Physique\n2. Liaison\n\nAprès.\n", Written(scene));
        Assert.IsTrue(scene.Editor.Tools?.InOrder);
        Assert.IsTrue(ribbon.InOrderBox.IsChecked);
        Assert.AreEqual("Liaison", Written(scene).Substring(scene.Source.CaretOffset, "Liaison".Length), "le curseur reste dans son texte");
        scene.WaitSaved();
        scene.SheetPage.Capture("liste-ordre-markdown-1280-clair");

        scene.Editor.UndoCommand.Execute(null);
        TestShell.Flush();
        Assert.AreEqual(layers, Written(scene));
        ribbon.InOrderBox.Command.Execute(null);
        ribbon.InOrderBox.Command.Execute(null);
        Assert.AreEqual(layers, Written(scene), "deux fois, la ligne s'en va");
        scene.WaitSaved();
    }

    [STATestMethod]
    public void The_ribbon_is_extended_until_its_corner_button_reduces_it_to_one_row()
    {
        using var scene = new Scene("un mot ici");
        var ribbon = scene.Ribbon;
        Assert.IsFalse(ribbon.IsReduced, "étendu au départ, comme il l'a toujours été");
        Assert.AreEqual(Visibility.Collapsed, ribbon.MoreGroup.Visibility);
        Assert.AreEqual(Orientation.Vertical, ribbon.FontRows.Orientation);
        Assert.IsTrue(ribbon.StrikeButton.IsVisible && ribbon.AlignJustifyButton.IsVisible && ribbon.CaseButton.IsVisible && ribbon.GrowButton.IsVisible);
        Assert.IsNotEmpty(Captions(ribbon), "chaque groupe a son nom");
        var extended = ribbon.ActualHeight;

        // Le bouton d'affichage : petit, en bas à droite du ruban, avec les deux affichages.
        var display = ribbon.DisplayButton;
        Assert.AreEqual(EditingText.RibbonDisplay, System.Windows.Automation.AutomationProperties.GetName(display));
        var corner = display.TranslatePoint(new Point(display.ActualWidth, display.ActualHeight), ribbon);
        Assert.IsGreaterThan(ribbon.ActualWidth - 12, corner.X, "à droite");
        Assert.IsGreaterThan(ribbon.ActualHeight - 12, corner.Y, "en bas");
        Click(display);
        Assert.IsTrue(ribbon.DisplayMenu.IsOpen);
        Assert.AreSame(display, ribbon.DisplayMenu.PlacementTarget);
        Assert.AreEqual(
            $"{EditingText.RibbonReduced}|{EditingText.RibbonExtended}",
            string.Join('|', ribbon.DisplayMenu.Items.OfType<MenuItem>().Select(item => (string)item.Header)));
        Assert.IsTrue(ribbon.ExtendedItem.IsChecked && !ribbon.ReducedItem.IsChecked, "l'affichage en cours est coché");
        ribbon.DisplayMenu.IsOpen = false;

        Choose(ribbon.DisplayMenu, EditingText.RibbonReduced);
        scene.SheetPage.UpdateLayout();
        TestShell.Flush();

        Assert.IsTrue(ribbon.IsReduced);
        Assert.IsTrue(scene.Page.IsRibbonReduced, "la page le retient");
        Assert.IsTrue(ribbon.ReducedItem.IsChecked && !ribbon.ExtendedItem.IsChecked);
        Assert.IsEmpty(Captions(ribbon), "plus de nom sous les groupes");
        Assert.IsLessThan(extended - 30, ribbon.ActualHeight, "une rangée et les légendes en moins : le texte de la fiche gagne cette hauteur");
        foreach (var kept in new ButtonBase[] { ribbon.UndoButton, ribbon.RedoButton, ribbon.StyleButton, ribbon.SizeButton, ribbon.ColorButton, ribbon.BoldButton, ribbon.ItalicButton, ribbon.UnderlineButton, ribbon.BulletsButton, ribbon.NumbersButton, ribbon.TasksButton, ribbon.QuoteButton, ribbon.AlignLeftButton, ribbon.AlignCenterButton, ribbon.MoreButton })
        {
            Assert.IsTrue(kept.IsVisible, kept.Name);
        }
        foreach (var ranged in new ButtonBase[] { ribbon.GrowButton, ribbon.ShrinkButton, ribbon.CaseButton, ribbon.StrikeButton, ribbon.SuperscriptButton, ribbon.SubscriptButton, ribbon.InlineCodeButton, ribbon.AlignRightButton, ribbon.AlignJustifyButton, ribbon.InOrderBox })
        {
            Assert.IsFalse(ranged.IsVisible, ranged.Name);
        }
        var rows = Descendants(ribbon.HomePanel).OfType<ButtonBase>().Where(button => button.IsVisible)
            .Select(button => Math.Round(button.TranslatePoint(new Point(0, button.ActualHeight / 2), ribbon).Y)).Distinct().ToList();
        Assert.HasCount(1, rows, "tous les outils de l'Accueil sur une seule rangée");
        Assert.IsEmpty(OverflowFaults(ribbon));

        // « Plus » : ce qui a quitté la rangée, coché selon le texte sous le curseur, et qui agit comme les boutons.
        scene.Select(3, 3);
        Click(ribbon.MoreButton);
        Assert.IsTrue(ribbon.MoreMenu.IsOpen);
        Assert.AreSame(ribbon.MoreButton, ribbon.MoreMenu.PlacementTarget);
        Assert.AreEqual(
            string.Join('|', EditingText.Strike, EditingText.Superscript, EditingText.Subscript, EditingText.InlineCode, EditingText.FontGrow, EditingText.FontShrink, EditingText.CaseMenuTitle, EditingText.AlignRight, EditingText.AlignJustify, EditingText.InOrder),
            string.Join('|', ribbon.MoreMenu.Items.OfType<MenuItem>().Select(item => (string)item.Header)));
        var strike = ribbon.MoreMenu.Items.OfType<MenuItem>().First();
        Assert.IsTrue(strike.IsCheckable && !strike.IsChecked && strike.IsEnabled);
        ribbon.MoreMenu.IsOpen = false;
        Choose(ribbon.MoreMenu, EditingText.Strike);
        Assert.AreEqual("un ~~mot~~ ici", Written(scene));
        var cases = ribbon.MoreMenu.Items.OfType<MenuItem>().Single(item => (string)item.Header == EditingText.CaseMenuTitle);
        Assert.AreEqual(ribbon.CaseMenu.Items.Count, cases.Items.Count, "toutes les casses");
        cases.Items.OfType<MenuItem>().First(item => (string)item.Header == EditingText.CaseUpper).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        TestShell.Flush();
        Assert.AreEqual("un ~~MOT~~ ici", Written(scene));

        // Les autres onglets suivent : une rangée, de la hauteur de l'Accueil, les grands boutons couchés.
        var home = ribbon.ActualHeight;
        Click(ribbon.InsertTab);
        scene.SheetPage.UpdateLayout();
        TestShell.Flush();
        Assert.AreEqual(home, ribbon.ActualHeight, 1, "le texte ne bouge pas d'un onglet à l'autre");
        Assert.AreEqual(Orientation.Horizontal, ((StackPanel)ribbon.TableButton.Content).Orientation);
        Assert.IsEmpty(OverflowFaults(ribbon));
        Click(ribbon.HomeTab);

        // Et retour : tout revient, sans rien perdre.
        Choose(ribbon.DisplayMenu, EditingText.RibbonExtended);
        scene.SheetPage.UpdateLayout();
        TestShell.Flush();
        Assert.IsFalse(scene.Page.IsRibbonReduced);
        Assert.AreEqual(extended, ribbon.ActualHeight, 1);
        Assert.IsTrue(ribbon.StrikeButton.IsVisible && ribbon.CaseButton.IsVisible);
        Assert.AreEqual(Visibility.Collapsed, ribbon.MoreGroup.Visibility);
        Assert.AreEqual(Orientation.Vertical, ((StackPanel)ribbon.TableButton.Content).Orientation);
        Assert.IsNotEmpty(Captions(ribbon));

        // Recliquer l'affichage en cours ne le décoche pas.
        Choose(ribbon.DisplayMenu, EditingText.RibbonExtended);
        Assert.IsTrue(ribbon.ExtendedItem.IsChecked && !ribbon.ReducedItem.IsChecked);
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light, 1400)]
    [DataRow(ThemeKind.Dark, 1400)]
    [DataRow(ThemeKind.Dark, 1000)]
    [DataRow(ThemeKind.Light, 800)]
    [DataRow(ThemeKind.HighContrast, 1400)]
    [DataRow(ThemeKind.Light, 470)]
    [DataRow(ThemeKind.Dark, 470)]
    [DataRow(ThemeKind.Light, 2600)]
    public void The_reduced_ribbon_is_readable_and_stays_in_its_frame(ThemeKind theme, int width)
    {
        using var scene = new Scene(width: width, theme: theme);
        var ribbon = scene.Ribbon;
        var name = $"{width}-{(theme == ThemeKind.Dark ? "sombre" : theme == ThemeKind.HighContrast ? "contraste" : "clair")}";
        if (ribbon.IsCompact)
        {
            // Fenêtre étroite : la barre courte, et le volet de la mise en forme ouvert.
            ribbon.FormatToggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.IsTrue(ribbon.IsPanelOpen);
        }
        scene.SheetPage.UpdateLayout();
        TestShell.Flush();
        ribbon.Capture($"ruban-etendu-{name}");

        scene.Page.IsRibbonReduced = true;
        scene.SheetPage.UpdateLayout();
        TestShell.Flush();
        Assert.IsTrue(ribbon.IsReduced, "la page commande le ruban");

        foreach (var (tab, tabName) in new[] { (ribbon.HomeTab, "accueil"), (ribbon.InsertTab, "insertion"), (ribbon.PageTab, "mise-en-page") })
        {
            if (!tab.IsVisible)
            {
                continue;
            }
            tab.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            scene.SheetPage.UpdateLayout();
            TestShell.Flush();
            ribbon.Capture($"ruban-reduit-{name}-{tabName}");
            var contrast = Faults(theme, ribbon);
            Assert.IsEmpty(contrast, string.Join(", ", contrast));
            var overflow = OverflowFaults(ribbon);
            Assert.IsEmpty(overflow, string.Join(", ", overflow));
            Assert.IsEmpty(Captions(ribbon), tabName);
        }
        Assert.IsTrue(ribbon.DisplayButton.IsVisible, "le bouton d'affichage reste à portée");
        Assert.IsGreaterThanOrEqualTo(28, ribbon.DisplayButton.ActualWidth);
    }

    /// <summary>Les noms de groupe que le ruban montre.</summary>
    private static List<string> Captions(EditorRibbon ribbon) =>
        [.. Descendants(ribbon).OfType<TextBlock>().Where(text => text.Name == "Caption" && text.IsVisible).Select(text => text.Text)];

    [TestMethod]
    public void The_table_size_reads_in_french()
    {
        Assert.AreEqual("4 colonnes × 3 lignes", EditingText.TableSize(3, 4));
        Assert.AreEqual("1 colonne × 1 ligne", EditingText.TableSize(1, 1));
    }

    [TestMethod]
    public void Plain_text_comes_first_among_the_code_languages()
    {
        Assert.AreEqual(string.Empty, CodeLanguages.All[0].Id);
        Assert.AreEqual(CodeLanguages.All.Count, CodeLanguages.All.Select(language => language.Id).Distinct().Count());
    }
}
