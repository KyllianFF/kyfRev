using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KyfRev.Application.Model;
using KyfRev.DesignSystem.Controls;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// L'assistant dans la page d'une fiche en écriture (rangées 47A et 47E), sur un faux moteur : rien ne part de ces essais.
/// Avec <c>KYFREV_CAPTURES</c> (un dossier), chaque essai y écrit les images qu'il a regardées.
/// </summary>
[TestClass]
public sealed class AssistantSheetPageTests
{
    private const string Sheet = AssistantSheetTests.Sheet;

    private const string Answer = AssistantSheetTests.Answer;

    /// <summary>La page d'une fiche en écriture (code Markdown), avec son assistant sur le faux moteur.</summary>
    private sealed class Scene : IDisposable
    {
        private readonly UiThread _ui = new();

        public Scene(double width, ThemeKind theme, bool silent = true)
        {
            Vault = new ReadingVault(Sheet, passage: false);
            Store.Stored = new MachinePreferences
            {
                AssistantEnabled = true,
                AssistantVaults = NamedValues.None.With(Vault.Root, silent ? AssistantAccess.Silent : AssistantAccess.Allowed),
            };
            Machine = new MachineSettings(Store);
            Test = new TestShell();
            Test.Design.Theme = theme;
            Page = Vault.Page(assistant: page => new AssistantSheetViewModel(
                Machine,
                Engine,
                new AssistantSheetTarget(
                    () => Vault.Root,
                    () => page()?.Reading?.Title ?? string.Empty,
                    () => page()?.Editor is { } editor ? editor.CurrentTextAsync() : Task.FromResult<string?>(null),
                    (excerpt, text) => page()?.Editor is { } editor ? editor.ReplaceExcerptAsync(excerpt, text) : Task.FromResult(false),
                    () => page()?.Editor?.UndoCommand.Execute(null))));
            Page.LoadCommand.Execute(null);
            UiThread.Until(() => !Page.IsLoading);
            SheetPage = new SheetPage { DataContext = Page, Width = width, Height = 760 };
            Window = new Window { Content = new Canvas { Children = { SheetPage } }, Left = -10000, Top = -10000, Width = 800, Height = 600, ShowActivated = false, ShowInTaskbar = false };
            Window.Resources.MergedDictionaries.Add(Test.Design.Dictionary);
            Window.Show();
            TestShell.Flush();
            Page.ToggleWritingCommand.Execute(null);
            UiThread.Until(() => Page.Editor is not null);
            TestShell.Flush();
            Page.Editor!.SaveDelay = TimeSpan.FromMilliseconds(10);
            Page.Editor.PreviewDelay = TimeSpan.FromMilliseconds(10);
            UiThread.Until(() => Page.Editor.Preview is not null);
            TestShell.Flush();
        }

        public ReadingVault Vault { get; }

        public MemoryMachinePreferences Store { get; } = new();

        public MachineSettings Machine { get; }

        public FakeAssistantEngine Engine { get; } = new();

        public TestShell Test { get; }

        public SheetPageViewModel Page { get; }

        public SheetPage SheetPage { get; }

        public Window Window { get; }

        public AssistantSheetViewModel Assistant => Page.Assistant!;

        public string Text => ((IEditorSurface)SheetPage.EditorView.Source).Text;

        public void Capture(string name)
        {
            TestShell.Flush();
            if (Environment.GetEnvironmentVariable("KYFREV_CAPTURES") is not { Length: > 0 } folder || !Directory.Exists(folder))
            {
                return;
            }
            var bitmap = new RenderTargetBitmap((int)SheetPage.ActualWidth, (int)SheetPage.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(SheetPage);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(Path.Combine(folder, name + ".png"));
            encoder.Save(file);
        }

        public void Dispose()
        {
            Window.Close();
            Assistant.Dispose();
            Vault.Dispose();
            _ui.Dispose();
        }
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void The_ribbon_button_opens_the_pane_beside_the_sheet_and_accept_writes_through_the_editor(ThemeKind theme)
    {
        using var scene = new Scene(1280, theme);
        var name = "assistant-fiche-1280-" + (theme == ThemeKind.Dark ? "sombre" : "clair");
        var toggle = scene.SheetPage.Ribbon.AssistantToggle;
        Assert.IsTrue(toggle.IsVisible, "le bouton est au bout du ruban");
        Assert.IsFalse(scene.SheetPage.AssistantSide.IsVisible || scene.SheetPage.AssistantDrawer.IsVisible);

        toggle.IsChecked = true;
        TestShell.Flush();

        Assert.IsTrue(scene.Assistant.IsAsking);
        Assert.IsTrue(scene.Page.ShowsAssistantSide && scene.SheetPage.AssistantSide.IsVisible);
        Assert.IsFalse(scene.SheetPage.AssistantDrawer.IsVisible);
        Assert.IsTrue(scene.SheetPage.AssistantSide.AskingPanel.IsVisible && scene.SheetPage.AssistantSide.StopButton.IsVisible);
        StringAssert.Contains(scene.Engine.Asked.Single().Content, Sheet, StringComparison.Ordinal);
        scene.Capture(name + "-en-cours");

        scene.Engine.Answers(AssistantAnswer.Of(Answer));
        TestShell.Flush();
        var pane = scene.SheetPage.AssistantSide;
        Assert.AreEqual(4, pane.CardsList.Items.Count);
        Assert.IsTrue(pane.CardsScroll.IsVisible && pane.Foot.IsVisible && pane.FiltersList.IsVisible);
        Assert.IsFalse(pane.StepButtons.IsVisible);
        Assert.IsTrue(pane.AskAgainIcon.IsVisible, "« Redemander » est dans l'en-tête dès qu'une réponse est là");
        Assert.AreEqual(AssistantText.Header(4), pane.HeaderLine.Text);
        var proposed = new TextBlock();
        AssistantPane.SetMarked(proposed, "l'encapsulation **802.1Q**");
        Assert.AreEqual("l'encapsulation **802.1Q**", AssistantPane.GetMarked(proposed));
        Assert.HasCount(2, proposed.Inlines, "ce qui sera masqué ressort, sans ses signes");
        Assert.IsTrue(pane.ActualWidth <= SheetPageViewModel.AssistantWidth && scene.SheetPage.EditorView.ActualWidth > 400, "le volet est à côté de la fiche, qui garde sa place");
        scene.Capture(name);

        scene.Assistant.AcceptCommand.Execute(scene.Assistant.Cards.Single(card => card.Kind == AssistantProposalKind.Mask));
        TestShell.Flush();
        Assert.AreEqual(Sheet.Replace("802.1Q", "**802.1Q**", StringComparison.Ordinal), scene.Text);
        scene.Assistant.AcceptCommand.Execute(scene.Assistant.Cards.Single(card => card.Kind == AssistantProposalKind.Define));
        TestShell.Flush();
        StringAssert.EndsWith(scene.Text, "## Lexique\n\n- **SVI** : interface virtuelle d'un switch de niveau 3\n", StringComparison.Ordinal);
        scene.Capture(name + "-accepte");

        scene.Assistant.UndoLastCommand.Execute(null);
        TestShell.Flush();
        Assert.AreEqual(Sheet.Replace("802.1Q", "**802.1Q**", StringComparison.Ordinal), scene.Text, "Annuler défait le dernier geste de l'éditeur");

        pane.CloseButton.Command.Execute(null);
        TestShell.Flush();
        Assert.IsFalse(toggle.IsChecked == true || pane.IsVisible);

        // Rouvert, le volet montre ce qu'il avait trouvé : rien ne repart.
        toggle.IsChecked = true;
        TestShell.Flush();
        Assert.IsTrue(pane.IsVisible && scene.Assistant.IsProposing);
        Assert.HasCount(1, scene.Engine.Asked);
        toggle.IsChecked = false;
        TestShell.Flush();
        Assert.IsFalse(pane.IsVisible);

        scene.Page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => scene.Page.Editor is null);
        Assert.IsFalse(scene.Assistant.IsOpen);
        Assert.IsTrue(scene.Assistant.IsProposing, "en quittant l'écriture, ce qui a été trouvé reste pour le retour");
        Assert.IsFalse(scene.Assistant.CanUndoLast);
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void In_a_narrow_window_the_pane_is_a_drawer_under_the_sheet(ThemeKind theme)
    {
        using var scene = new Scene(470, theme);
        var name = "assistant-fiche-470-" + (theme == ThemeKind.Dark ? "sombre" : "clair");
        Assert.IsTrue(scene.Assistant.IsNarrow);
        Assert.IsFalse(scene.SheetPage.Ribbon.AssistantToggle.IsVisible, "en barre courte, l'assistant est sous « ⋯ »");
        var entry = scene.SheetPage.Ribbon.ViewMenu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, AssistantText.Button));
        Assert.AreEqual(Visibility.Visible, entry.Visibility);

        entry.IsChecked = true;
        scene.Engine.Answers(AssistantAnswer.Of(Answer));
        TestShell.Flush();

        var drawer = scene.SheetPage.AssistantDrawer;
        Assert.IsTrue(scene.Page.ShowsAssistantDrawer && drawer.IsVisible);
        Assert.IsFalse(scene.SheetPage.AssistantSide.IsVisible);
        Assert.AreEqual(1, drawer.CardsList.Items.Count);
        Assert.IsTrue(drawer.StepButtons.IsVisible);
        Assert.IsFalse(drawer.Foot.IsVisible || drawer.FiltersList.IsVisible, "en tiroir, la place va à la carte");
        Assert.AreEqual(AssistantText.HeaderAt(1, 4), drawer.HeaderLine.Text);
        Assert.IsTrue(drawer.ActualWidth <= 470 && scene.SheetPage.EditorView.ActualHeight > 120, "le tiroir est sous la fiche, qui reste en vue");
        scene.Capture(name);

        drawer.StepNextButton.Command.Execute(drawer.StepNextButton.CommandParameter);
        TestShell.Flush();
        Assert.AreEqual(AssistantText.HeaderAt(2, 4), drawer.HeaderLine.Text);
    }

    [STATestMethod]
    public void The_window_before_the_first_sending_covers_the_sheet_and_send_starts_the_request()
    {
        using var scene = new Scene(1280, ThemeKind.Light, silent: false);

        scene.Assistant.IsOpen = true;
        TestShell.Flush();

        var dialog = scene.SheetPage.AssistantConfirm;
        Assert.IsTrue(dialog.IsOpen);
        Assert.IsTrue(scene.SheetPage.EditorView.PageCovered, "la fenêtre se pose sur le texte : l'éditeur le sait");
        Assert.AreEqual(AssistantText.ConfirmSheet(scene.Page.Reading!.Title), scene.SheetPage.ConfirmSheetLine.Text);
        Assert.AreEqual(Visibility.Collapsed, scene.SheetPage.ConfirmAbout.Visibility);
        Assert.AreEqual(Visibility.Collapsed, scene.SheetPage.ConfirmExactBox.Visibility);
        Assert.AreNotEqual(true, scene.SheetPage.ConfirmSilence.IsChecked);
        scene.SheetPage.ConfirmExactToggle.IsChecked = true;
        TestShell.Flush();
        StringAssert.Contains(scene.SheetPage.ConfirmExactBox.Text, Sheet, StringComparison.Ordinal);
        scene.Capture("assistant-premier-envoi-1280-clair");
        Assert.IsEmpty(scene.Engine.Asked);

        dialog.Close(DialogChoice.Primary);
        TestShell.Flush();
        Assert.IsTrue(scene.Assistant.IsAsking);
        Assert.IsFalse(scene.SheetPage.EditorView.PageCovered);
        Assert.HasCount(1, scene.Engine.Asked);

        scene.Engine.Answers(AssistantAnswer.Failed(AssistantFailure.Offline));
        TestShell.Flush();
        var pane = scene.SheetPage.AssistantSide;
        Assert.IsTrue(pane.FailedPanel.IsVisible && pane.RetryButton.IsVisible);
        Assert.AreEqual(AssistantText.FailureTitle(AssistantFailure.Offline), pane.FailureLine.Text);
        Assert.IsFalse(pane.SettingsButton.IsVisible);
        scene.Capture("assistant-panne-1280-clair");

        pane.RetryButton.Command.Execute(null);
        TestShell.Flush();
        Assert.IsTrue(dialog.IsOpen, "sans la case, la fenêtre revient");
        dialog.Close(DialogChoice.Secondary);
        TestShell.Flush();
        Assert.IsFalse(scene.Assistant.IsOpen);
        Assert.HasCount(1, scene.Engine.Asked);
    }

    [STATestMethod]
    public void The_code_editor_replaces_an_excerpt_as_one_typing()
    {
        using var scene = new Scene(1280, ThemeKind.Light);
        var source = scene.SheetPage.EditorView.Source;

        Assert.IsTrue(source.ReplaceExcerptAsync("le trafic", "les trames").Result);
        Assert.AreEqual(Sheet.Replace("le trafic", "les trames", StringComparison.Ordinal), scene.Text);
        Assert.AreEqual("les trames", source.SelectedText);
        Assert.IsFalse(source.ReplaceExcerptAsync("absent", "x").Result);
        Assert.IsFalse(source.ReplaceExcerptAsync(string.Empty, "x").Result);
        Assert.IsFalse(source.ReplaceExcerptAsync("les trames", "les trames").Result);
        Assert.ThrowsExactly<ArgumentNullException>(() => source.ReplaceExcerptAsync("les trames", null!));
        source.Undo();
        Assert.AreEqual(Sheet, scene.Text);

        // Un texte entier récrit : seules les lignes qui changent sont échangées, les autres ne bougent pas.
        const string lexicon = "\n## Lexique\n\n- **SVI** : interface\n";
        var whole = Sheet + lexicon;
        Assert.IsTrue(source.ReplaceExcerptAsync(Sheet, whole).Result);
        Assert.AreEqual((whole, lexicon), (scene.Text, source.SelectedText));
        var middle = whole.Replace("On utilise l'encapsulation 802.1Q et des SVI.", "On utilise 802.1Q.", StringComparison.Ordinal);
        Assert.IsTrue(source.ReplaceExcerptAsync(whole, middle).Result);
        Assert.AreEqual((middle, "On utilise 802.1Q."), (scene.Text, source.SelectedText));
    }
}
