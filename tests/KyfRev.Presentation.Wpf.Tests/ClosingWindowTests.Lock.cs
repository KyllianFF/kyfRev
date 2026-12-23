using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 60, lot 2C, dans la fenêtre : la pastille et l'avis du verrouillage, la citation inachevée, le bandeau d'un éditeur figé,
/// le changement de coffre, à 470 × 540 et 1280 × 800, en clair, Ardoise et contraste élevé ; et ce qui répond pendant une attente
/// (agrandir, zoomer).
/// </summary>
public sealed partial class ClosingWindowTests
{
    /// <summary>Une frappe, puis deux clics.</summary>
    private static readonly bool[] KeyThenClicks = [true, false, false];

    /// <summary>S1 et T1 : la pastille du verrouillage, puis l'avis quand il reste à faire.</summary>
    [STATestMethod]
    [DataRow(470, 540, Look.Clair)]
    [DataRow(470, 540, Look.Ardoise)]
    [DataRow(470, 540, Look.Contraste)]
    [DataRow(1280, 800, Look.Clair)]
    [DataRow(1280, 800, Look.Ardoise)]
    [DataRow(1280, 800, Look.Contraste)]
    public void A_lock_that_waits_shows_its_pill_then_its_notice(int width, int height, Look look)
    {
        using var scene = new WindowScene(width, height, look);

        scene.Flow.CoverLock();
        TestShell.Flush();
        var pill = scene.Window.ClosingPill;
        Assert.IsTrue(pill.IsOpen);
        Assert.AreEqual(ClosingText.WaitingLock, pill.Message);
        Assert.AreEqual(ClosingText.WaitingLock, System.Windows.Automation.AutomationProperties.GetName(scene.Window.ClosingVeil));
        Assert.AreSame(scene.Window.ClosingVeil, FocusManager.GetFocusedElement(scene.Window), "la saisie s'arrête");
        Assert.IsTrue(Typed(scene.Window, "a"));
        Capture(scene.Window, $"verrouillage-pastille-{width}-{Name(look)}", Part<FrameworkElement>(pill, Notification.ToastPillPart));

        Assert.IsTrue(scene.Flow.UncoverLock());
        Assert.IsFalse(scene.Flow.UncoverLock(), "une seule fois");
        scene.Shell.Notice = ShellText.LockPending;
        TestShell.Flush();
        Assert.IsFalse(pill.IsOpen || scene.Window.ClosingVeil.IsVisible);
        var notice = scene.Window.NoticeMessage;
        Assert.IsTrue(notice.IsOpen);
        Assert.AreEqual(ShellText.LockPending, notice.Message);
        Capture(scene.Window, $"verrouillage-avis-{width}-{Name(look)}", Part<FrameworkElement>(notice, Notification.ToastPillPart));
    }

    /// <summary>U1 : la citation inachevée, à la croix, par-dessus son formulaire ; « Revenir » y ramène le clavier.</summary>
    [STATestMethod]
    [DataRow(470, 540, Look.Clair)]
    [DataRow(470, 540, Look.Ardoise)]
    [DataRow(470, 540, Look.Contraste)]
    [DataRow(1280, 800, Look.Clair)]
    [DataRow(1280, 800, Look.Ardoise)]
    [DataRow(1280, 800, Look.Contraste)]
    public void Closing_on_an_unfinished_quote_says_so_over_its_form(int width, int height, Look look)
    {
        using var vaults = new TestVaults(KyfRev.Application.Model.AppMode.Development);
        vaults.App.Vaults.Create(vaults.PathOf("Coffre"));
        using var scene = new WindowScene(width, height, look);
        var quotes = new QuotesPageViewModel(QuotesTests.QuotesOf(vaults.App), new RecordingLinks());
        scene.Shell.GoTo(new NavigationItem("citations", "Citations", Icons.Quote, int.MaxValue, quotes));
        quotes.NewQuoteCommand.Execute(null);
        quotes.Author = "Voltaire";
        TestShell.Flush();

        scene.Window.Close();
        scene.Pass(TimeSpan.Zero);

        var dialog = scene.Window.ClosingDialog;
        Assert.IsTrue(dialog.IsVisible, "sans attente");
        Assert.AreEqual(ClosingText.Of(new Unsaved(UnsavedKind.Quote, string.Empty, UnsavedCause.Incomplete)), new ClosingMessage(dialog.Title, scene.Window.ClosingDialogMessage.Text, (string)Part<Button>(dialog, Dialog.PrimaryButtonPart).Content, (string)Part<Button>(dialog, Dialog.SecondaryButtonPart).Content));
        AssertWhole(scene.Window, dialog);
        AssertFits(scene.Window, dialog);
        AssertCardWidth(scene.Window, dialog);
        Capture(scene.Window, $"citation-pas-finie-{width}-{Name(look)}");

        dialog.Close(DialogChoice.Primary);
        scene.Pass(TimeSpan.Zero);
        var page = Descendants(scene.Window).OfType<QuotesPage>().Single();
        Assert.IsTrue(page.Form.IsOpen);
        Assert.AreEqual("Voltaire", page.AuthorBox.Text);
        Assert.AreSame(page.TextBox, FocusManager.GetFocusedElement(scene.Window), "le clavier est dans le texte de la citation");
        quotes.AnswerFormCommand.Execute(false);
    }

    /// <summary>V1 : changer de coffre, un schéma tenu : la même carte qu'un départ, avec le nom de l'autre coffre.</summary>
    [STATestMethod]
    [DataRow(470, 540, Look.Clair)]
    [DataRow(470, 540, Look.Ardoise)]
    [DataRow(470, 540, Look.Contraste)]
    [DataRow(1280, 800, Look.Clair)]
    [DataRow(1280, 800, Look.Ardoise)]
    [DataRow(1280, 800, Look.Contraste)]
    public void Changing_vaults_on_a_held_schema_names_the_other_vault(int width, int height, Look look)
    {
        using var scene = new WindowScene(width, height, look);
        var held = new Unsaved(UnsavedKind.Schema, "Réseau du site", UnsavedCause.Held);
        scene.Draft.Left.Add(held);

        var leaving = scene.Flow.DepartAsync("Cours de réseau", everything: true);
        scene.Pass(LeavingFlow.HeldPatience);

        var dialog = scene.Window.ClosingDialog;
        Assert.IsTrue(dialog.IsVisible);
        Assert.AreEqual(ClosingText.Of(held, new Departure("Cours de réseau")).Text, scene.Window.ClosingDialogMessage.Text);
        AssertWhole(scene.Window, dialog);
        AssertFits(scene.Window, dialog);
        Capture(scene.Window, $"coffre-schema-tenu-{width}-{Name(look)}");

        dialog.Close(DialogChoice.None);
        scene.Pass(TimeSpan.Zero);
        Assert.IsTrue(leaving.IsCompleted);
        Assert.IsFalse(leaving.Result);
    }

    /// <summary>M1 : le bandeau d'un éditeur figé, là où l'écriture dit déjà ses échecs, sans « Réessayer ».</summary>
    [STATestMethod]
    [DataRow(470, 540, Look.Clair)]
    [DataRow(470, 540, Look.Ardoise)]
    [DataRow(470, 540, Look.Contraste)]
    [DataRow(1280, 800, Look.Clair)]
    [DataRow(1280, 800, Look.Ardoise)]
    [DataRow(1280, 800, Look.Contraste)]
    public void A_silent_editor_is_told_in_the_writing_banner(int width, int height, Look look)
    {
        using var vault = new ReadingVault("# Mitose\n\nUn paragraphe.\n", passage: false);
        using var scene = new WindowScene(width, height, look);
        var sheet = vault.Page();
        scene.Shell.GoTo(new NavigationItem("fiche", "Mitose", Icons.Document, int.MaxValue, sheet));
        sheet.LoadCommand.Execute(null);
        UiThread.Until(() => !sheet.IsLoading);
        sheet.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => sheet.Editor is not null);

        sheet.Editor!.Report(EditingText.VisualSilent);
        TestShell.Flush();

        var page = Descendants(scene.Window).OfType<SheetPage>().Single();
        Assert.IsTrue(page.WritingProblem.IsVisible);
        Assert.AreEqual(EditingText.VisualSilent, page.WritingProblem.Message);
        Assert.IsFalse(page.RetryButton.IsVisible, "rien n'a échoué : seul un nouveau clic sert");
        AssertFits(scene.Window, page.WritingProblem);
        Capture(scene.Window, $"markdown-editeur-fige-{width}-{Name(look)}");
    }

    /// <summary>Critère 35 : pendant la pastille comme sous le message, la fenêtre s'agrandit et l'interface se zoome.</summary>
    [STATestMethod]
    public void The_window_still_maximizes_and_zooms_during_the_wait_and_the_message()
    {
        using var scene = new WindowScene(1280, 800, Look.Clair);
        var (page, destination) = Departing(scene);
        page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        scene.Shell.GoTo(destination);
        scene.Pass(TimeSpan.FromSeconds(0.5));
        Assert.IsTrue(scene.Flow.IsWaiting);
        AssertMaximizesAndZooms(scene);

        scene.Pass(TimeSpan.FromSeconds(4.5));
        Assert.IsTrue(scene.Window.ClosingDialog.IsVisible);
        AssertMaximizesAndZooms(scene);
        Assert.IsTrue(scene.Window.ClosingDialog.IsVisible, "le message reste");
        page.Left.Clear();
    }

    private static void AssertMaximizesAndZooms(WindowScene scene)
    {
        Press(scene.Window.MaximizeButton);
        TestShell.Flush();
        Assert.AreEqual(WindowState.Maximized, scene.Window.WindowState);
        Press(scene.Window.MaximizeButton);
        TestShell.Flush();
        Assert.AreEqual(WindowState.Normal, scene.Window.WindowState);

        // Les raccourcis du zoom passent le voile ; sans la touche Ctrl, la même touche s'y arrête.
        foreach (var key in new[] { Key.OemPlus, Key.Add, Key.OemMinus, Key.Subtract, Key.D0, Key.NumPad0 })
        {
            Assert.IsTrue(ShellWindow.IsZoomKey(key, ModifierKeys.Control), key.ToString());
            Assert.IsFalse(ShellWindow.IsZoomKey(key, ModifierKeys.None), key.ToString());
        }
        Assert.IsFalse(ShellWindow.IsZoomKey(Key.D2, ModifierKeys.Control), "Ctrl+2 change de vue : il s'arrête");
        foreach (var binding in scene.Window.InputBindings.OfType<KeyBinding>().Where(binding => ShellWindow.IsZoomKey(binding.Key, binding.Modifiers)).ToList())
        {
            binding.Command.Execute(binding.CommandParameter);
        }
        scene.Shell.ResetZoomCommand.Execute(null);
        scene.Shell.ZoomInCommand.Execute(null);
        TestShell.Flush();
        Assert.AreEqual(1.1, scene.Shell.Zoom, 0.001);
        scene.Shell.ResetZoomCommand.Execute(null);
    }

    /// <summary>N1 : une frappe ou un clic dans la fenêtre se disent à la coquille ; pas une touche arrêtée par le voile.</summary>
    [STATestMethod]
    public void A_key_or_a_click_in_the_window_is_told()
    {
        using var scene = new WindowScene(1280, 800, Look.Clair);
        var touched = new List<bool>();
        scene.Shell.Touched += (_, byKey) => touched.Add(byKey);

        Pressed(scene.Window, Key.A);
        scene.Window.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent });
        scene.Window.MenuPeekCard.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent });
        CollectionAssert.AreEqual(KeyThenClicks, touched.Take(3).ToArray());

        // Le clavier entre dans un éditeur web : ses frappes ne passent pas par la fenêtre, qui le dit à part.
        var entered = 0;
        scene.Shell.WebEntered += (_, _) => entered++;
        using var web = new WebStandIn();
        scene.Window.WarmHost.Content = web;
        TestShell.Flush();
        touched.Clear();
        web.RaiseEvent(new RoutedEventArgs(UIElement.GotFocusEvent, web));
        Assert.AreEqual(1, entered);
        Assert.IsEmpty(touched, "de lui-même peut-être : ce n'est pas un clic");
        Assert.IsFalse(scene.Shell.WebHoldsKeyboard!(), "la fenêtre d'essai n'est pas au premier plan");
        scene.Window.CloseButton.RaiseEvent(new RoutedEventArgs(UIElement.GotFocusEvent, scene.Window.CloseButton));
        Assert.AreEqual(1, entered, "le clavier qui passe d'un bouton à l'autre ne dit rien de plus que la frappe");
        scene.Window.WarmHost.Content = null;

        scene.Flow.CoverLock();
        TestShell.Flush();
        touched.Clear();
        Pressed(scene.Window, Key.A);
        Assert.IsEmpty(touched, "la pastille affichée, la touche s'arrête au voile");
        scene.Flow.UncoverLock();
    }

    /// <summary>
    /// La croix de l'avis d'un verrouillage à faire : l'appui l'annule, le clic ferme l'avis, et celui d'un coffre resté ouvert paraît.
    /// Fermé à son tour, il ne revient pas.
    /// </summary>
    [STATestMethod]
    public void The_cross_of_the_lock_notice_cancels_the_lock_and_shows_that_it_did()
    {
        using var vaults = new TestVaults(KyfRev.Application.Model.AppMode.Portable);
        vaults.CreateEncryptedVault(vaults.Planned);
        vaults.App.Vaults.Unlock(vaults.Planned, KyfRev.Application.Ports.VaultSecret.Password(TestVaults.Password), false);
        using var scene = new WindowScene(1280, 800, Look.Clair);
        scene.Shell.CanLock = true;
        var locking = new VaultLocking(scene.Shell, vaults.App.Vaults, vaults.Picker, () => { }, drafts: () => [scene.Draft]) { Time = scene.Time };
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Schema, "Réseau du site", UnsavedCause.Held));
        _ = locking.LockAsync();
        scene.Pass(LeavingFlow.HeldPatience);
        var notice = scene.Window.NoticeMessage;
        Assert.AreEqual((true, ShellText.LockPending), (notice.IsOpen, notice.Message));
        void ClickTheCross()
        {
            var cross = Part<Button>(notice, Notification.CloseButtonPart);
            cross.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent });
            scene.Pass(TimeSpan.FromSeconds(0.1));
            cross.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, cross));
            scene.Pass(TimeSpan.FromSeconds(0.1));
        }

        ClickTheCross();
        Assert.AreEqual((true, ShellText.LockKeptOpen), (notice.IsOpen, notice.Message));

        ClickTheCross();
        Assert.IsFalse(notice.IsOpen);
        Assert.IsNull(scene.Shell.Notice);
    }

    /// <summary>Une fenêtre native vide, à la place d'un éditeur web.</summary>
    private sealed class WebStandIn : System.Windows.Interop.HwndHost
    {
        private System.Windows.Interop.HwndSource? _source;

        protected override System.Runtime.InteropServices.HandleRef BuildWindowCore(System.Runtime.InteropServices.HandleRef hwndParent)
        {
            // Une fenêtre enfant (WS_CHILD), sans contenu.
            _source = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("éditeur web") { ParentWindow = hwndParent.Handle, WindowStyle = 0x40000000 });
            return new(this, _source.Handle);
        }

        protected override void DestroyWindowCore(System.Runtime.InteropServices.HandleRef hwnd) => _source?.Dispose();

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            _source?.Dispose();
        }
    }
}
