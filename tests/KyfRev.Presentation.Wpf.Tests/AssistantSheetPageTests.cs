using System.IO;
using System.Text.Json;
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
using KyfRev.Rendering;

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

        public Scene(double width, ThemeKind theme, bool silent = true, string sheet = Sheet, bool splits = false)
        {
            Vault = new ReadingVault(sheet, passage: false);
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
                    () => page()?.Editor?.UndoCommand.Execute(null))
                {
                    Split = splits ? AssistantSplitting.Target(page, Vault.App.Sheets, Vault.App.Folders) : null,
                    OpenAddress = address => page()?.OpenLinkCommand.Execute(new ExternalLink(address)),
                }));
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

        var choices = scene.SheetPage.AssistantSide;
        Assert.IsTrue(scene.Assistant.IsChoosing && choices.ChoicesPanel.IsVisible && choices.ChoicePropose.IsVisible && choices.ChoiceRewrite.IsVisible);
        Assert.IsFalse(choices.ChooseAgainButton.IsVisible || choices.AskAgainIcon.IsVisible);
        Assert.IsEmpty(scene.Engine.Asked, "rien ne part avant le choix");
        scene.Capture(name + "-choix");
        choices.ChoicePropose.Command.Execute(null);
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
        TestShell.Flush();
        Assert.IsTrue(scene.SheetPage.AssistantDrawer.ChoicesPanel.IsVisible);
        scene.Capture(name + "-choix");
        scene.Assistant.ProposeCommand.Execute(null);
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

        scene.Assistant.Open();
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

    private const string Long =
        "# Routage inter-VLAN\n\nLe routage inter-VLAN c'est quand on fait passer le trafic d'un VLAN à un autre VLAN, vu que sinon les VLAN peuvent pas se parler entre eux.\n\n"
        + "Avec la méthode router-on-a-stick, un seul port du routeur est relié au switch en trunk, et on crée une sous-interface par VLAN avec l'encapsulation 802.1Q.\n\n"
        + "| Commande | Rôle |\n|---|---|\n| encapsulation dot1Q 10 | VLAN 10 |\n\nLimite : ça marche mais c'est pas terrible quand y a beaucoup de trafic.\n";

    private const string First = "Le routage inter-VLAN fait passer le trafic d'un VLAN à un autre : **sans lui, deux VLAN ne communiquent pas**.";

    private const string Second = "Router-on-a-stick : un seul port du routeur rejoint le switch en **trunk** ; chaque VLAN y reçoit une sous-interface, encapsulée en **802.1Q**.";

    private const string Third = "Limite : tout le trafic entre VLAN passe par un seul lien, qui sature vite.";

    private const string LongRewritten =
        "# Routage inter-VLAN\n\n" + First + "\n\n" + Second + "\n\n| Commande | Rôle |\n|---|---|\n| encapsulation dot1Q 10 | VLAN 10 |\n\n" + Third;

    [STATestMethod]
    [DataRow(1280, ThemeKind.Light)]
    [DataRow(1280, ThemeKind.Dark)]
    [DataRow(470, ThemeKind.Light)]
    [DataRow(470, ThemeKind.Dark)]
    public void The_rewritten_sheet_compares_in_place_of_the_editor_and_validating_writes_once(int width, ThemeKind theme)
    {
        using var scene = new Scene(width, theme, sheet: Long);
        var name = "assistant-reecrire-" + width + "-" + (theme == ThemeKind.Dark ? "sombre" : "clair");
        var narrow = width < 880;
        var compare = scene.SheetPage.AssistantCompareView;
        Assert.IsFalse(compare.IsVisible);

        scene.Assistant.IsOpen = true;
        TestShell.Flush();
        scene.Assistant.RewriteCommand.Execute(null);
        scene.Engine.Answers(AssistantAnswer.Of(JsonSerializer.Serialize(new { fiche = LongRewritten })));
        TestShell.Flush();

        Assert.IsTrue(scene.Page.ShowsAssistantCompare && compare.IsVisible);
        Assert.IsTrue(scene.SheetPage.EditorView.PageCovered, "la comparaison se pose sur le texte : l'éditeur le sait");
        Assert.IsFalse(scene.SheetPage.AssistantSide.IsVisible || scene.SheetPage.AssistantDrawer.IsVisible, "le temps du choix, la comparaison a toute la place");
        Assert.AreEqual(5, compare.RowsList.Items.Count);
        Assert.AreEqual("3 blocs changés sur 5 · 3 pris", compare.SummaryLine.Text);
        Assert.AreEqual((!narrow, !narrow, narrow, narrow), (compare.WideActions.IsVisible, compare.Columns.IsVisible, compare.NarrowActions.IsVisible, compare.NarrowTakeAll.IsVisible));
        var validate = narrow ? compare.NarrowValidate : compare.ValidateRewriteButton;
        Assert.AreEqual("Valider la bascule · 3", validate.Content);
        Assert.IsTrue(compare.ActualWidth <= width && compare.ActualHeight > 300);
        scene.Capture(name);

        scene.Assistant.RewriteRows[1].IsTaken = false;
        TestShell.Flush();
        Assert.AreEqual("Valider la bascule · 2", validate.Content);
        scene.Capture(name + "-un-garde");
        validate.Command.Execute(null);
        TestShell.Flush();

        var expected = Long.Replace(Long.Split("\n\n")[2], Second, StringComparison.Ordinal).Replace(Long.Split("\n\n")[4].TrimEnd('\n'), Third, StringComparison.Ordinal);
        Assert.AreEqual(expected, scene.Text, "les blocs pris sont écrits, le bloc gardé et le tableau ne bougent pas");
        Assert.IsFalse(compare.IsVisible || scene.SheetPage.EditorView.PageCovered);
        var pane = narrow ? scene.SheetPage.AssistantDrawer : scene.SheetPage.AssistantSide;
        Assert.IsTrue(pane.IsVisible && pane.RewrittenPanel.IsVisible && pane.ChooseAgainButton.IsVisible);
        Assert.AreEqual(AssistantText.Rewritten(2), pane.RewrittenLine.Text);
        scene.Capture(name + "-recrite");

        pane.UndoRewriteButton.Command.Execute(null);
        TestShell.Flush();
        Assert.AreEqual(Long, scene.Text, "un seul Annuler défait toute la bascule");
        Assert.IsTrue(pane.ChoicesPanel.IsVisible);

        scene.Assistant.RewriteCommand.Execute(null);
        scene.Engine.Answers(AssistantAnswer.Of(JsonSerializer.Serialize(new { fiche = LongRewritten })));
        TestShell.Flush();
        (narrow ? compare.NarrowCancel : compare.CancelRewriteButton).Command.Execute(null);
        TestShell.Flush();
        Assert.IsFalse(compare.IsVisible);
        Assert.AreEqual(Long, scene.Text);
    }

    private const string Wide = "Le routage.\n\n## Router-on-a-stick\n\nUn seul port.\n\n## Pannes fréquentes\n\nTrunk absent.\n\n## Commandes\n\nshow vlan.\n";

    [STATestMethod]
    [DataRow(1280, ThemeKind.Light)]
    [DataRow(1280, ThemeKind.Dark)]
    [DataRow(470, ThemeKind.Light)]
    [DataRow(470, ThemeKind.Dark)]
    public void Splitting_creates_the_sheets_in_their_folders_and_the_page_reads_what_is_left(int width, ThemeKind theme)
    {
        using var scene = new Scene(width, theme, sheet: Wide, splits: true);
        var name = "assistant-decouper-" + width + "-" + (theme == ThemeKind.Dark ? "sombre" : "clair");
        var pane = width < 880 ? scene.SheetPage.AssistantDrawer : scene.SheetPage.AssistantSide;
        var folder = string.Join('/', scene.Vault.App.Sheets.Open(scene.Page.SheetId).Value.Path.Split('/').Skip(1).SkipLast(1));

        scene.Assistant.IsOpen = true;
        TestShell.Flush();
        Assert.IsTrue(pane.ChoiceSplit.IsVisible);
        scene.Assistant.SplitCommand.Execute(null);
        UiThread.Until(() => scene.Engine.Asked.Count == 1);

        var asked = scene.Engine.Asked.Single().Content;
        StringAssert.Contains(asked, "0. (début de la fiche) (reste)\n1. Router-on-a-stick\n2. Pannes fréquentes\n3. Commandes\n", StringComparison.Ordinal);
        StringAssert.Contains(asked, "Dossier actuel : " + AssistantSplit.NameOf(folder) + "\n", StringComparison.Ordinal);
        StringAssert.Contains(asked, "Dossiers existants :", StringComparison.Ordinal);
        scene.Engine.Answers(AssistantAnswer.Of("{\"fiches\":[{\"titre\":\"Dépanner le routage\",\"parties\":[2,3],\"dossier\":\"Réseau/Dépannage\"}],\"dossier\":" + JsonSerializer.Serialize(folder) + "}"));
        TestShell.Flush();

        Assert.IsTrue(pane.SplitPanel.IsVisible && pane.SplitApplyButton.IsVisible && pane.SplitCancelButton.IsVisible);
        Assert.AreEqual(2, pane.SplitCardsList.Items.Count);
        Assert.AreEqual("Découper · 1 fiche", pane.SplitApplyButton.Content);
        Assert.AreEqual(AssistantText.SplitIntro(2), pane.SplitIntroLine.Text);
        scene.Capture(name);

        pane.SplitApplyButton.Command.Execute(null);
        UiThread.Until(() => scene.Page.Done is not null || scene.Page.Problem is not null);

        Assert.AreEqual(AssistantText.SplitDone(1, null), scene.Page.Done);
        Assert.IsFalse(scene.Page.IsWriting || scene.Assistant.IsOpen, "la page est revenue à la lecture de ce qui reste");
        var rest = scene.Vault.App.Sheets.Open(scene.Page.SheetId).Value.Body;
        StringAssert.Contains(rest, "Un seul port.", StringComparison.Ordinal);
        Assert.DoesNotContain("Trunk absent", rest);
        Assert.DoesNotContain("show vlan", rest);
        CollectionAssert.Contains(scene.Vault.App.Folders.Folders().Value.ToList(), "Réseau/Dépannage", "le dossier à créer l'a été");
        scene.Capture(name + "-fait");
    }

    /// <summary>La largeur que le texte prendrait sans rien pour le serrer : au-dessous, il est coupé.</summary>
    private static double Natural(TextBlock line, string text)
    {
        var alone = new TextBlock { Text = text, FontFamily = line.FontFamily, FontSize = line.FontSize, FontWeight = line.FontWeight };
        alone.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return alone.DesiredSize.Width;
    }

    private static double LeftOf(FrameworkElement element, UIElement pane) => element.TranslatePoint(default, pane).X;

    [STATestMethod]
    [DataRow(1280, ThemeKind.Light)]
    [DataRow(1280, ThemeKind.Slate)]
    [DataRow(1280, ThemeKind.HighContrast)]
    [DataRow(470, ThemeKind.Light)]
    [DataRow(470, ThemeKind.Slate)]
    [DataRow(470, ThemeKind.HighContrast)]
    public void What_the_assistant_wrote_can_be_reported_from_the_foot_or_from_the_header_of_the_drawer(int width, ThemeKind theme)
    {
        using var scene = new Scene(width, theme, sheet: Wide, splits: true);
        var narrow = width < 880;
        var pane = narrow ? scene.SheetPage.AssistantDrawer : scene.SheetPage.AssistantSide;
        var name = "signaler-" + width + "-" + theme switch { ThemeKind.Slate => "ardoise", ThemeKind.HighContrast => "contraste", _ => "clair" };

        void ShowsTheLink(bool refuses)
        {
            TestShell.Flush();
            Assert.AreEqual((!narrow, narrow, refuses && !narrow), (pane.Foot.IsVisible, pane.ReportIcon.IsVisible, pane.RefuseAllButton.IsVisible));
            if (narrow)
            {
                Assert.IsGreaterThanOrEqualTo(LeftOf(pane.HeaderLine, pane) + Natural(pane.HeaderLine, pane.HeaderLine.Text), LeftOf(pane.ReportIcon, pane), "l'icône ne coupe pas le titre");
                return;
            }
            Assert.IsGreaterThanOrEqualTo(Natural(pane.EngineLine, AssistantText.ClaudeCode) - 0.5, pane.EngineLine.ActualWidth, "le moteur est entier");
            Assert.IsGreaterThanOrEqualTo(Natural(pane.ReportLine, AssistantText.Report) - 0.5, pane.ReportLine.ActualWidth, "le lien est entier");
            Assert.AreEqual(LeftOf(pane.EngineLine, pane) + pane.EngineLine.ActualWidth + 12, LeftOf(pane.ReportLine, pane), 1, "le lien suit le moteur");
            Assert.AreEqual(LeftOf(pane.Foot, pane) + pane.Foot.ActualWidth, LeftOf(pane.ReportLine, pane) + pane.ReportLine.ActualWidth + (refuses ? pane.RefuseAllButton.ActualWidth : 0), 1, "« Tout refuser » reste à droite");
        }

        scene.Assistant.IsOpen = true;
        TestShell.Flush();
        Assert.IsFalse(pane.Foot.IsVisible || pane.ReportIcon.IsVisible, "les choix ne sont pas de l'assistant");
        scene.Assistant.ProposeCommand.Execute(null);
        UiThread.Until(() => scene.Engine.Asked.Count == 1);
        scene.Engine.Answers(AssistantAnswer.Of("""{"propositions":[{"famille":"reformulation","extrait":"Un seul port.","propose":"Un port unique.","raison":"Plus court."},{"famille":"masquer","extrait":"Trunk absent.","propose":"**Trunk** absent.","raison":"Un terme à retrouver."}]}"""));
        UiThread.Until(() => scene.Assistant.IsProposing);
        ShowsTheLink(refuses: true);
        scene.Capture(name + "-propositions");

        Assert.AreEqual((AssistantText.ReportName, AssistantText.ReportHelp, true), (System.Windows.Automation.AutomationProperties.GetName(pane.ReportLink), pane.ReportLink.ToolTip, pane.ReportLink.Focusable));
        Assert.AreEqual((AssistantText.ReportName, AssistantText.ReportHelp, true), (System.Windows.Automation.AutomationProperties.GetName(pane.ReportIcon), pane.ReportIcon.ToolTip, pane.ReportIcon.Focusable));
        Assert.AreEqual(((SolidColorBrush)pane.FindResource("Kyf.Brush.Link")).Color, ((SolidColorBrush)pane.ReportLink.Foreground).Color, "le lien a la couleur des liens");
        void Report()
        {
            if (narrow)
            {
                pane.ReportIcon.Command.Execute(null);
            }
            else
            {
                pane.ReportLink.DoClick();
            }
            TestShell.Flush();
        }
        Report();
        Assert.AreEqual(AssistantSheetTests.ReportAddress, scene.Vault.Links.Opened.Single());
        Assert.IsFalse(scene.Page.HasProblem);

        scene.Assistant.ChooseAgainCommand.Execute(null);
        scene.Assistant.SplitCommand.Execute(null);
        UiThread.Until(() => scene.Engine.Asked.Count == 2);
        scene.Engine.Answers(AssistantAnswer.Of("""{"fiches":[{"titre":"Dépanner le routage","parties":[2,3],"dossier":"Réseau/Dépannage"}],"dossier":"Réseau"}"""));
        UiThread.Until(() => scene.Assistant.IsSplitting);
        ShowsTheLink(refuses: false);
        scene.Capture(name + "-decouper");

        scene.Assistant.CancelSplitCommand.Execute(null);
        scene.Assistant.RewriteCommand.Execute(null);
        UiThread.Until(() => scene.Engine.Asked.Count == 3);
        scene.Engine.Answers(AssistantAnswer.Of(JsonSerializer.Serialize(new { fiche = Wide.Replace("Un seul port.", "Un port unique du routeur.", StringComparison.Ordinal) })));
        UiThread.Until(() => scene.Assistant.IsComparing);
        scene.Assistant.ValidateRewriteCommand.Execute(null);
        UiThread.Until(() => scene.Assistant.IsRewritten);
        ShowsTheLink(refuses: false);
        scene.Capture(name + "-recrite");

        scene.Vault.Links.Works = false;
        Report();
        Assert.AreEqual(ReadingText.CannotOpenAddress, scene.Page.Problem, "un refus se dit comme pour un lien de la fiche");
        scene.Capture(name + "-refus");
    }

    [STATestMethod]
    public void One_subject_only_moves_the_sheet_to_the_advised_folder()
    {
        using var scene = new Scene(1280, ThemeKind.Light, silent: false, sheet: Wide, splits: true);
        var pane = scene.SheetPage.AssistantSide;
        scene.Assistant.IsOpen = true;
        TestShell.Flush();

        scene.Assistant.SplitCommand.Execute(null);
        UiThread.Until(() => scene.Assistant.IsConfirming);
        TestShell.Flush();
        Assert.IsTrue(scene.SheetPage.ConfirmFoldersRow.IsVisible, "la fenêtre dit que les noms des dossiers partent aussi");
        Assert.AreEqual(scene.Assistant.ConfirmFolders, scene.SheetPage.ConfirmFoldersCount.Text);
        scene.Capture("assistant-decouper-premier-envoi-1280-clair");
        scene.SheetPage.AssistantConfirm.Close(DialogChoice.Primary);
        UiThread.Until(() => scene.Engine.Asked.Count == 1);
        scene.Engine.Answers(AssistantAnswer.Of("{\"fiches\":[],\"dossier\":\"Réseau\"}"));
        TestShell.Flush();

        Assert.AreEqual(1, pane.SplitCardsList.Items.Count);
        Assert.IsFalse(pane.SplitFootLine.IsVisible || scene.Assistant.SplitCards[0].HasPartsNote, "un seul sujet : rien à dire des parties");
        Assert.AreEqual((AssistantText.SplitMove, AssistantText.SplitLeave), (pane.SplitApplyButton.Content, pane.SplitCancelButton.Content));
        scene.Capture("assistant-decouper-un-sujet-1280-clair");
        pane.SplitApplyButton.Command.Execute(null);
        UiThread.Until(() => scene.Page.Done is not null || scene.Page.Problem is not null);

        Assert.AreEqual(AssistantText.SplitDone(0, "Réseau"), scene.Page.Done);
        StringAssert.Contains(scene.Vault.App.Sheets.Open(scene.Page.SheetId).Value.Path, "/Réseau/", StringComparison.Ordinal);
    }

    private const string Routing =
        "# Routage\n\nLe routage inter-VLAN c'est quand on fait passer le trafic d'un VLAN à un autre VLAN, vu que sinon les VLAN peuvent pas se parler entre eux.\n\n"
        + "Avec la méthode router-on-a-stick, un seul port du routeur est relié au switch en trunk,\net on crée une sous-interface par VLAN.\n\n```\nshow vlan\n```\n";

    private const string Chosen = "un seul port du routeur est relié au switch en trunk";

    private static readonly string?[] PassageMenu = ["Reformuler", "Simplifier", "Développer", "Corriger l'orthographe", "Masquer l'essentiel", null, "Demander autre chose…"];

    private static void Click(Control item) => item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

    [STATestMethod]
    [DataRow(1280, ThemeKind.Light)]
    [DataRow(1280, ThemeKind.Dark)]
    [DataRow(470, ThemeKind.Light)]
    [DataRow(470, ThemeKind.Dark)]
    public void The_answer_on_a_chosen_passage_sits_under_the_text_until_it_is_taken(int width, ThemeKind theme)
    {
        using var scene = new Scene(width, theme, sheet: Routing);
        var name = "assistant-passage-" + width + "-" + (theme == ThemeKind.Dark ? "sombre" : "clair");
        var source = scene.SheetPage.EditorView.Source;
        var card = scene.SheetPage.AssistantPassage;
        Assert.AreSame(scene.Assistant, source.Assistant);
        Assert.IsFalse(card.IsVisible);

        source.Select(Routing.IndexOf(Chosen, StringComparison.Ordinal), Chosen.Length);
        var menu = source.MenuItemsAt(source.SelectionStart + 4);
        var entry = (MenuItem)menu[^1];
        Assert.IsInstanceOfType<Separator>(menu[^2]);
        Assert.AreEqual((AssistantText.MenuEntry, AssistantText.MenuKey), (entry.Header, entry.InputGestureText));
        CollectionAssert.AreEqual(PassageMenu, entry.Items.Cast<Control>().Select(item => (item as MenuItem)?.Header as string).ToArray());

        Click((Control)entry.Items[0]!);
        UiThread.Until(() => scene.Engine.Asked.Count == 1);
        TestShell.Flush();
        StringAssert.Contains(scene.Engine.Asked.Single().Content, "<passage>\n" + Chosen + "\n</passage>\n\n<paragraphe>\nAvec la méthode router-on-a-stick, " + Chosen + ",\net on crée une sous-interface par VLAN.\n</paragraphe>", StringComparison.Ordinal);
        Assert.IsFalse(scene.Engine.Asked.Single().Content.Contains("inter-VLAN", StringComparison.Ordinal), "le reste de la fiche ne part pas");
        Assert.IsTrue(card.IsVisible && card.AskingPanel.IsVisible && card.StopButton.IsVisible && !card.AnswerPanel.IsVisible);
        Assert.AreEqual("Reformuler", card.TitleLine.Text);
        scene.Capture(name + "-demande");

        scene.Engine.Answers(AssistantAnswer.Of("{\"texte\":\"un seul port du routeur rejoint le switch en **trunk**\"}"));
        TestShell.Flush();
        Assert.IsTrue(card.AnswerPanel.IsVisible && card.ReplaceButton.IsVisible && card.AnotherButton.IsVisible && card.CancelButton.IsVisible && !card.AskingPanel.IsVisible);
        Assert.AreEqual((AssistantText.Replace, width >= 880), (card.ReplaceButton.Content, card.InsertBelowButton.IsVisible));
        Assert.IsTrue(card.ActualWidth <= scene.SheetPage.ActualWidth && card.ActualHeight < 300, "la carte laisse le texte visible au-dessus");
        Assert.AreEqual(Routing, scene.Text, "rien n'est écrit sans « Remplacer »");
        scene.Capture(name);

        card.ReplaceButton.Command.Execute(null);
        UiThread.Until(() => !scene.Assistant.IsOnPassage);
        TestShell.Flush();
        Assert.AreEqual(Routing.Replace(Chosen, "un seul port du routeur rejoint le switch en **trunk**", StringComparison.Ordinal), scene.Text);
        Assert.IsFalse(scene.Page.ShowsAssistantPassage);
        source.Undo();
        Assert.AreEqual(Routing, scene.Text, "Annuler rend le passage");
    }

    [STATestMethod]
    public void The_passage_is_the_selection_or_the_paragraph_of_the_caret_and_never_code()
    {
        using var scene = new Scene(1280, ThemeKind.Light, sheet: Routing);
        var source = scene.SheetPage.EditorView.Source;
        var card = scene.SheetPage.AssistantPassage;
        var inSecond = Routing.IndexOf("router-on-a-stick", StringComparison.Ordinal);

        Assert.AreEqual((null, "Avec la méthode router-on-a-stick, " + Chosen + ",\net on crée une sous-interface par VLAN."), source.PassageAt(inSecond));
        Assert.AreEqual((null, (string?)null), source.PassageAt(Routing.IndexOf("show vlan", StringComparison.Ordinal)));
        Assert.IsEmpty(source.AssistantItemsAt(Routing.IndexOf("show vlan", StringComparison.Ordinal)));
        Assert.IsNull(source.OpenAssistantMenu() is { } none && none.Items.Count == 0 ? none : null);

        // Une sélection à cheval sur deux paragraphes : les deux partent, entiers.
        var from = Routing.IndexOf("entre eux", StringComparison.Ordinal);
        source.Select(from, inSecond - from);
        var both = source.PassageAt(from + 2);
        StringAssert.StartsWith(both.Paragraph, "Le routage inter-VLAN", StringComparison.Ordinal);
        StringAssert.EndsWith(both.Paragraph, "par VLAN.", StringComparison.Ordinal);
        // Hors de la sélection, c'est l'endroit visé qui compte.
        Assert.IsNull(source.PassageAt(2).Selection);
        Assert.AreEqual("# Routage", source.PassageAt(2).Paragraph);

        // Un mot : « Définir ce mot » paraît. Ctrl+Espace ouvre les mêmes actions, en menu.
        source.Select(inSecond, "router-on-a-stick".Length);
        source.TextArea.Caret.Offset = inSecond + 3;
        var opened = source.OpenAssistantMenu()!;
        var define = opened.Items.OfType<MenuItem>().Single(item => item.Header as string == "Définir ce mot");
        Assert.HasCount(8, opened.Items);
        Click(define);
        opened.IsOpen = false;
        UiThread.Until(() => scene.Engine.Asked.Count == 1);
        scene.Engine.Answers(AssistantAnswer.Of("{\"texte\":\"Routage entre VLAN par un seul lien.\"}"));
        TestShell.Flush();
        Assert.AreEqual((AssistantText.AcceptOf(AssistantProposalKind.Define), false, "Définir ce mot"), (card.ReplaceButton.Content, card.InsertBelowButton.IsVisible, card.TitleLine.Text));
        scene.Capture("assistant-passage-definir-1280-clair");
        card.ReplaceButton.Command.Execute(null);
        UiThread.Until(() => !scene.Assistant.IsOnPassage);
        StringAssert.Contains(scene.Text, "router-on-a-stick** : Routage entre VLAN par un seul lien.", StringComparison.Ordinal);

        // « Demander autre chose… » : la demande s'écrit dans la carte ; Échap la ferme.
        source.Select(0, 0);
        Click(source.AssistantItemsAt(inSecond)[^1]);
        TestShell.Flush();
        Assert.IsTrue(card.FreePanel.IsVisible && card.FreeBox.IsVisible && !card.FreeSendButton.IsEnabled);
        card.FreeBox.Text = "En deux phrases";
        TestShell.Flush();
        Assert.IsTrue(card.FreeSendButton.IsEnabled);
        scene.Capture("assistant-passage-libre-1280-clair");
        card.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(card)!, 0, System.Windows.Input.Key.Escape) { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent });
        Assert.IsFalse(scene.Assistant.IsOnPassage);
        card.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(card)!, 0, System.Windows.Input.Key.Escape) { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent });

        // Une panne se dit dans la carte, avec « Réessayer ».
        Click(source.AssistantItemsAt(inSecond)[0]);
        UiThread.Until(() => scene.Engine.Asked.Count == 2);
        scene.Engine.Answers(AssistantAnswer.Failed(AssistantFailure.Offline));
        TestShell.Flush();
        Assert.IsTrue(card.FailedPanel.IsVisible && card.RetryButton.IsVisible && card.FailedCancelButton.IsVisible);
        Assert.AreEqual(AssistantText.FailureTitle(AssistantFailure.Offline), card.ProblemLine.Text);
        scene.Capture("assistant-passage-panne-1280-clair");

        // Quitter l'écriture referme la carte.
        scene.Page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => !scene.Page.IsWriting);
        Assert.IsFalse(scene.Assistant.IsOnPassage || scene.Page.ShowsAssistantPassage);
    }

    [STATestMethod]
    public void The_first_sending_of_a_passage_goes_through_the_same_window()
    {
        using var scene = new Scene(1280, ThemeKind.Light, silent: false, sheet: Routing);
        var source = scene.SheetPage.EditorView.Source;

        Click(source.AssistantItemsAt(Routing.IndexOf("router-on-a-stick", StringComparison.Ordinal))[1]);
        UiThread.Until(() => scene.Assistant.IsConfirming);
        TestShell.Flush();
        Assert.IsFalse(scene.SheetPage.AssistantPassage.IsVisible || scene.SheetPage.ConfirmFoldersRow.IsVisible);
        Assert.AreEqual(AssistantText.ConfirmPassage(scene.Page.Reading!.Title), scene.Assistant.ConfirmSheet);
        scene.Capture("assistant-passage-premier-envoi-1280-clair");
        scene.SheetPage.AssistantConfirm.Close(DialogChoice.Primary);
        UiThread.Until(() => scene.Engine.Asked.Count == 1);
        TestShell.Flush();
        Assert.IsTrue(scene.SheetPage.AssistantPassage.IsVisible && scene.Assistant.IsAskingPassage);
        StringAssert.StartsWith(scene.Engine.Asked.Single().Content, "Action : simplifier le passage", StringComparison.Ordinal);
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
