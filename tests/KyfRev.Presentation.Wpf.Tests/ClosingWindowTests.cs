using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KyfRev.Application.Model;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 60 : la fermeture dans la fenêtre. La croix, la pastille et le voile, le message (60A, 60B, 60D) de 470 × 540 à
/// l'ultra-large, en clair, sombre, Ardoise et contraste élevé clair et sombre, avec un titre de fiche très long. Avec
/// <c>KYFREV_CAPTURES</c> (un dossier), chaque essai y écrit l'image qu'il a regardée. Les titres sont inventés.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed partial class ClosingWindowTests
{
    private const string Ospf = "Routage OSPF";

    /// <summary>Le dernier essai de la fin de session n'a pas pu enregistrer.</summary>
    private static readonly bool[] NotSaved = [false];

    /// <summary>Un titre de fiche très long : 120 signes, coupé là dans les phrases, vers 50 dans les titres.</summary>
    private const string LongTitle = "Routage OSPF : zones, coût des liens, élection du routeur désigné et de son suppléant, avec trois exemples commentés pas à pas";

    /// <summary>Les apparences regardées.</summary>
    public enum Look
    {
        Clair,
        Sombre,
        Ardoise,
        Contraste,
        ContrasteSombre,
    }

    [STATestMethod]
    public void A_window_with_nothing_left_closes_at_once()
    {
        using var scene = new WindowScene(1280, 720, Look.Clair);
        var closed = false;
        scene.Window.Closed += (_, _) => closed = true;

        scene.Window.Close();

        Assert.IsTrue(closed, "sans pastille ni message");
        Assert.IsFalse(scene.Shell.IsLeaving);
    }

    [STATestMethod]
    [DataRow(470, 540, Look.Clair)]
    [DataRow(470, 540, Look.Sombre)]
    [DataRow(470, 540, Look.Ardoise)]
    [DataRow(470, 540, Look.Contraste)]
    [DataRow(470, 540, Look.ContrasteSombre)]
    [DataRow(1280, 720, Look.Clair)]
    [DataRow(1280, 720, Look.Sombre)]
    [DataRow(1280, 720, Look.Ardoise)]
    [DataRow(1280, 720, Look.Contraste)]
    [DataRow(1280, 720, Look.ContrasteSombre)]
    [DataRow(3440, 1440, Look.Clair)]
    [DataRow(3440, 1440, Look.Sombre)]
    [DataRow(3440, 1440, Look.Ardoise)]
    [DataRow(3440, 1440, Look.Contraste)]
    public void The_message_reads_whole_with_a_very_long_title_and_its_buttons_fit(int width, int height, Look look)
    {
        using var scene = new WindowScene(width, height, look);
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, LongTitle, UnsavedCause.Held));

        scene.Window.Close();
        scene.Pass(TimeSpan.FromSeconds(5));

        var dialog = scene.Window.ClosingDialog;
        Assert.IsTrue(dialog.IsVisible);
        Assert.IsTrue(dialog.IsSecondaryApart);
        Assert.AreEqual(width < Dialog.NarrowWidth, dialog.IsStacked, "à moins de 600 px, les boutons s'empilent");
        Assert.AreEqual(ClosingText.Of(new Unsaved(UnsavedKind.Sheet, LongTitle, UnsavedCause.Held)).Text, scene.Window.ClosingDialogMessage.Text);
        var (primary, secondary) = (Part<Button>(dialog, Dialog.PrimaryButtonPart), Part<Button>(dialog, Dialog.SecondaryButtonPart));
        Assert.AreEqual(("Revenir à la fiche", "Fermer sans enregistrer"), (primary.Content, secondary.Content));
        AssertWhole(scene.Window, dialog);
        AssertFits(scene.Window, dialog);
        AssertCardWidth(scene.Window, dialog);
        if (dialog.IsStacked)
        {
            Assert.IsLessThan(secondary.TranslatePoint(default, dialog).Y, primary.TranslatePoint(default, dialog).Y, "« Revenir » au-dessus");
        }
        else
        {
            Assert.IsLessThan(primary.TranslatePoint(default, dialog).X, secondary.TranslatePoint(default, dialog).X, "« Fermer sans enregistrer » écarté à gauche");
        }
        Capture(scene.Window, $"fermeture-message-{width}-{Name(look)}");

        // Revenu, puis refermé sur deux versions de la même fiche : le titre coupe le nom vers 50 signes, et tient.
        scene.Window.ClosingDialog.Close(DialogChoice.None);
        scene.Pass(TimeSpan.Zero);
        scene.Draft.Left.Clear();
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, LongTitle, UnsavedCause.Conflict));
        scene.Window.Close();
        scene.Pass(TimeSpan.Zero);

        Assert.IsTrue(dialog.IsVisible);
        Assert.AreEqual(ClosingText.Of(new Unsaved(UnsavedKind.Sheet, LongTitle, UnsavedCause.Conflict)).Title, dialog.Title);
        AssertWhole(scene.Window, dialog);
        AssertFits(scene.Window, dialog);
        Assert.AreEqual(2, Lines(Part<TextBlock>(dialog, "TitleText")), "le titre tient sur deux lignes, de 470 px à l'ultra-large");
        Capture(scene.Window, $"fermeture-titre-long-{width}-{Name(look)}");
    }

    [STATestMethod]
    [DataRow(1280, 720)]
    [DataRow(470, 540)]
    public void A_short_sentence_does_not_narrow_the_card_nor_bring_the_buttons_together(int width, int height)
    {
        using var scene = new WindowScene(width, height, Look.Clair);
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Definition, "Aire", UnsavedCause.Incomplete));

        scene.Window.Close();
        scene.Pass(TimeSpan.Zero);

        var dialog = scene.Window.ClosingDialog;
        Assert.AreEqual("Cette définition n'est pas finie", dialog.Title);
        AssertCardWidth(scene.Window, dialog);
        if (!dialog.IsStacked)
        {
            var (primary, secondary) = (Part<Button>(dialog, Dialog.PrimaryButtonPart), Part<Button>(dialog, Dialog.SecondaryButtonPart));
            Assert.IsGreaterThanOrEqualTo(16, primary.TranslatePoint(default, dialog).X - (secondary.TranslatePoint(default, dialog).X + secondary.ActualWidth), "16 px au moins entre les deux boutons");
        }
        Capture(scene.Window, $"fermeture-definition-pas-finie-{width}");
    }

    [STATestMethod]
    public void A_name_written_right_to_left_stays_inside_its_quotation_marks()
    {
        using var scene = new WindowScene(1280, 720, Look.Clair);
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, "שלום 12", UnsavedCause.DiskFull));

        scene.Window.Close();
        scene.Pass(TimeSpan.Zero);

        StringAssert.Contains(scene.Window.ClosingDialogMessage.Text, "« " + (char)0x2068 + "שלום 12" + (char)0x2069 + " »", StringComparison.Ordinal);
        Capture(scene.Window, "fermeture-nom-hebreu-1280");
    }

    [STATestMethod]
    [DataRow(1280, 720, Look.Clair)]
    [DataRow(470, 540, Look.Ardoise)]
    public void While_kyfRev_waits_the_pill_sits_at_the_bottom_of_the_page_and_the_cross_keys_and_typing_do_nothing(int width, int height, Look look)
    {
        using var scene = new WindowScene(width, height, look);
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));

        scene.Window.Close();
        scene.Pass(TimeSpan.FromSeconds(0.4));
        Assert.IsFalse(scene.Window.ClosingPill.IsOpen);
        scene.Pass(TimeSpan.FromSeconds(0.1));

        var pill = scene.Window.ClosingPill;
        Assert.IsTrue(pill.IsOpen);
        var layers = ((Panel)scene.Window.Content).Children;
        Assert.IsGreaterThan(layers.IndexOf(scene.Window.SharingHost), layers.IndexOf(scene.Window.ClosingVeil), "le voile passe devant les fenêtres du partage et des actions");
        Assert.IsGreaterThan(layers.IndexOf(scene.Window.SheetActionsHost), layers.IndexOf(scene.Window.ClosingVeil));
        Assert.IsGreaterThan(layers.IndexOf(scene.Window.ClosingVeil), layers.IndexOf(scene.Window.ClosingDialog), "et le message devant lui");
        Assert.IsTrue(pill.IsToast, "en pastille, au bas de la page");
        Assert.AreEqual((ClosingText.Waiting, NotificationSeverity.Info, false), (pill.Message, pill.Severity, pill.IsClosable));
        Assert.AreEqual(Visibility.Collapsed, Part<Button>(pill, Notification.CloseButtonPart).Visibility, "rien à fermer");
        Assert.IsTrue(scene.Window.ClosingVeil.IsVisible, "le voile prend la souris");
        Assert.AreSame(scene.Window.ClosingVeil, FocusManager.GetFocusedElement(scene.Window), "et le clavier");
        Capture(scene.Window, $"fermeture-pastille-{width}-{Name(look)}", Part<FrameworkElement>(pill, Notification.ToastPillPart));

        // Un second clic sur la croix, la commande « Fermer » de Windows (Alt+F4, le menu de la fenêtre), Échap, une touche, une
        // lettre : rien.
        var leaves = scene.Draft.Leaves;
        scene.Window.Close();
        SystemCommands.CloseWindow(scene.Window);
        TestShell.Flush();
        Assert.AreEqual(leaves, scene.Draft.Leaves, "aucun nouvel essai, aucune erreur");
        Assert.IsTrue(scene.Window.IsVisible);
        Assert.IsTrue(Pressed(scene.Window, Key.Escape), "Échap ne ferme pas la pastille");
        Assert.IsTrue(Pressed(scene.Window, Key.F1), "ni l'aide, ni aucun raccourci");
        Assert.IsTrue(Pressed(scene.Window, Key.System), "ni une touche avec Alt");
        Assert.IsTrue(Typed(scene.Window, "a"));
        Assert.IsFalse(scene.Shell.IsHelpOpen);
        Assert.IsTrue(pill.IsOpen);

        // Le message ouvert reçoit les touches : Échap y revient.
        scene.Pass(TimeSpan.FromSeconds(4.5));
        Assert.IsTrue(scene.Window.ClosingDialog.IsVisible);
        Assert.IsFalse(pill.IsOpen, "la pastille s'efface sous le message");
        var primary = Part<Button>(scene.Window.ClosingDialog, Dialog.PrimaryButtonPart);
        Assert.IsFalse(Pressed(scene.Window, Key.Escape), "la fenêtre laisse passer les touches au message");
        primary.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(scene.Window), 0, Key.Escape) { RoutedEvent = Keyboard.KeyDownEvent });
        scene.Pass(TimeSpan.Zero);
        Assert.IsFalse(scene.Flow.IsBusy || scene.Window.ClosingDialog.IsOpen, "Échap : revenu");
        Assert.IsTrue(scene.Window.IsVisible);
    }

    [STATestMethod]
    public void The_menu_shown_on_hover_cannot_leave_the_sheet_while_kyfRev_waits_to_close()
    {
        using var scene = new WindowScene(1280, 720, Look.Clair);
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        var sheet = new NavigationItem("fiche", Ospf, Icons.Document, int.MaxValue, scene.Draft);
        scene.Shell.Navigate(sheet);
        scene.Shell.IsFocusMode = true;
        TestShell.Flush();
        var closed = false;
        scene.Window.Closed += (_, _) => closed = true;
        Hover(scene.Window.ExitFocusButton);
        Assert.IsTrue(scene.Window.IsMenuPeekOpen, "menu masqué : le survol le montre");

        scene.Window.Close();
        scene.Pass(TimeSpan.FromSeconds(0.5));

        Assert.IsFalse(scene.Window.IsMenuPeekOpen, "l'attente le referme");
        Hover(scene.Window.ExitFocusButton);
        Assert.IsFalse(scene.Window.IsMenuPeekOpen, "et le survol ne le rouvre pas");
        scene.Window.PeekMainNavigation.SelectedItem = scene.Shell.MainNavigation[1];
        scene.Window.MainNavigation.SelectedItem = scene.Shell.MainNavigation[2];
        scene.Pass(TimeSpan.FromSeconds(10));
        Assert.AreSame(sheet, scene.Shell.Current, "la fiche n'est pas quittée");
        Assert.IsFalse(closed, "kyfRev ne se ferme pas tant qu'elle n'est pas écrite");

        scene.Draft.Left.Clear();
        scene.Pass(TimeSpan.FromSeconds(2));
        Assert.IsTrue(closed);
    }

    [STATestMethod]
    public void Quit_from_the_tray_brings_the_hidden_window_back_with_the_message()
    {
        using var scene = new WindowScene(1280, 720, Look.Clair);
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        scene.Window.Hide();
        // L'application ramène la fenêtre par App.Bring ; ici, elle se montre.
        scene.Flow.Summon = scene.Window.Show;

        scene.Window.Quit();
        scene.Pass(TimeSpan.FromSeconds(4.9));
        Assert.IsFalse(scene.Window.IsVisible, "cachée tant que rien n'est à dire");
        scene.Pass(TimeSpan.FromSeconds(0.1));

        Assert.IsTrue(scene.Window.IsVisible, "elle revient avec le message");
        Assert.IsTrue(scene.Window.ClosingDialog.IsVisible);
    }

    [STATestMethod]
    public void Quit_tells_whether_kyfRev_closed_or_stayed_open_and_then_the_cross_hides_it_again()
    {
        using var scene = new WindowScene(1280, 720, Look.Clair);
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused));
        var hidden = 0;
        scene.Window.ClosesToTray = () => true;
        scene.Window.HiddenToTray += (_, _) => hidden++;

        // « Quitter » : la croix ne cache plus kyfRev, elle le ferme ; ici, un texte le retient, et l'on revient.
        var quitting = scene.Window.QuitAsync();
        scene.Pass(TimeSpan.Zero);
        Assert.IsTrue(scene.Window.ClosingDialog.IsVisible);
        Press(Part<Button>(scene.Window.ClosingDialog, Dialog.PrimaryButtonPart));
        scene.Pass(TimeSpan.Zero);
        Assert.IsTrue(quitting.IsCompleted);
        Assert.AreEqual(CloseOutcome.Kept, quitting.Result);
        Assert.AreEqual(0, hidden);

        // Revenu : la croix reprend son réglage, et cache kyfRev dans la barre d'état, sans rien demander.
        scene.Window.Close();
        Assert.AreEqual(1, hidden);
        Assert.IsFalse(scene.Flow.IsBusy);
        scene.Window.Show();

        // « Quitter », puis le coffre qui se verrouille pendant que le message attend : kyfRev reste ouvert, sans qu'un texte le
        // retienne ; la croix reprend aussi son réglage.
        quitting = scene.Window.QuitAsync();
        scene.Pass(TimeSpan.Zero);
        Assert.IsTrue(scene.Window.ClosingDialog.IsVisible);
        scene.Flow.Abandon();
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual(CloseOutcome.Locked, quitting.Result);
        scene.Window.Close();
        Assert.AreEqual(2, hidden);
        scene.Window.Show();

        // « Quitter » de nouveau, puis « Fermer sans enregistrer » : la fenêtre se ferme.
        quitting = scene.Window.QuitAsync();
        scene.Pass(TimeSpan.Zero);
        var closed = false;
        scene.Window.Closed += (_, _) => closed = true;
        Press(Part<Button>(scene.Window.ClosingDialog, Dialog.SecondaryButtonPart));
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual(CloseOutcome.Closed, quitting.Result);
        Assert.IsTrue(closed);
    }

    [STATestMethod]
    public void The_end_of_the_session_closes_the_window_after_one_last_bounded_attempt_even_with_a_text_left()
    {
        using var scene = new WindowScene(1280, 720, Look.Clair);
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused));
        scene.Window.ClosesToTray = () => true;
        var closed = false;
        scene.Window.Closed += (_, _) => closed = true;
        var ended = new List<bool>();
        scene.Window.SessionEnded = ended.Add;

        // La session se termine pour de bon (« … quand même ») : un dernier essai, puis la fenêtre se ferme sans rien demander.
        scene.Window.EndSession(ending: true);
        Assert.AreEqual(1, scene.Draft.Leaves, "un dernier essai");
        CollectionAssert.AreEqual(NotSaved, ended, "le texte qui ne s'écrit pas est perdu : c'est dit au journal");
        scene.Window.Close();

        Assert.IsTrue(closed, "la croix ne cache plus kyfRev");
        Assert.IsFalse(scene.Window.ClosingDialog.IsVisible);
    }

    private static string Name(Look look) => look switch
    {
        Look.Sombre => "sombre",
        Look.Ardoise => "ardoise",
        Look.Contraste => "contraste",
        Look.ContrasteSombre => "contraste-sombre",
        _ => "clair",
    };

    /// <summary>La carte prend la largeur que la place permet : 560 au plus, la fenêtre moins 32 sinon.</summary>
    private static void AssertCardWidth(Window window, Dialog dialog)
    {
        var card = Part<FrameworkElement>(dialog, "Card");
        Assert.AreEqual(Math.Min(560, ((FrameworkElement)window.Content).ActualWidth - 32), card.ActualWidth, 1);
    }

    /// <summary>Le nombre de lignes d'un texte, d'après sa hauteur.</summary>
    private static int Lines(TextBlock text) => (int)Math.Round(text.ActualHeight / text.LineHeight);

    /// <summary>Le message n'est coupé nulle part : son titre et ses boutons sont entiers dans la carte, sa phrase y défile au besoin.</summary>
    private static void AssertWhole(Window window, Dialog dialog)
    {
        var card = Part<FrameworkElement>(dialog, "CardFrame");
        var title = Part<TextBlock>(dialog, "TitleText");
        var content = (FrameworkElement)window.Content;
        var top = card.TranslatePoint(default, content).Y;
        Assert.IsGreaterThanOrEqualTo(-0.5, top, "la carte commence dans la fenêtre");
        Assert.IsLessThanOrEqualTo(content.ActualHeight + 0.5, top + card.ActualHeight, "et y finit");
        Assert.IsLessThanOrEqualTo(card.ActualWidth, title.ActualWidth, "le titre passe à la ligne au lieu de sortir");
        foreach (var button in new[] { Part<Button>(dialog, Dialog.PrimaryButtonPart), Part<Button>(dialog, Dialog.SecondaryButtonPart) })
        {
            Assert.IsGreaterThanOrEqualTo(button.DesiredSize.Width - button.Margin.Left - button.Margin.Right - 0.5, button.ActualWidth, $"« {button.Content} » entier");
        }
    }

    /// <summary>Rien de visible ne dépasse à droite de la fenêtre.</summary>
    private static void AssertFits(Window window, FrameworkElement root)
    {
        var content = (FrameworkElement)window.Content;
        foreach (var element in Descendants(root).OfType<FrameworkElement>().Where(element => element.IsVisible && element is Control or TextBlock))
        {
            var right = element.TranslatePoint(new Point(element.ActualWidth, 0), content).X;
            Assert.IsLessThanOrEqualTo(content.ActualWidth + 0.5, right, $"{element.Name} « {(element as TextBlock)?.Text ?? (element as ContentControl)?.Content} » dépasse à droite");
        }
    }

    /// <summary>
    /// L'image de la fenêtre, rendue point pour point (un pinceau perd en netteté au-delà de 2 048 points) ; avec la pastille, posée
    /// au bas de la page comme sa fenêtre flottante l'y pose. Écrite dans le dossier que donne <c>KYFREV_CAPTURES</c>, s'il est donné.
    /// </summary>
    private static void Capture(Window window, string name, FrameworkElement? pill = null)
    {
        var content = (FrameworkElement)window.Content;
        if (content is Panel { Background: null } root)
        {
            // La fenêtre peint le fond de l'application ; la capture ne prend que son contenu, qui le reçoit ici.
            root.SetResourceReference(Panel.BackgroundProperty, "Kyf.Brush.Background");
            TestShell.Flush();
        }
        var (width, height) = ((int)Math.Ceiling(content.ActualWidth), (int)Math.Ceiling(content.ActualHeight));
        var shot = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        shot.Render(content);
        BitmapSource picture = shot;
        if (pill is not null && window is ShellWindow shell)
        {
            // Fermée hors de l'écran, la fenêtre flottante n'a pas d'image : la pastille est mise en page à part, puis posée.
            pill.Measure(new Size(560, double.PositiveInfinity));
            pill.Arrange(new Rect(pill.DesiredSize));
            pill.UpdateLayout();
            var page = shell.Page.TranslatePoint(default, content);
            var at = new Point(page.X + ((shell.Page.ActualWidth - pill.DesiredSize.Width) / 2), page.Y + shell.Page.ActualHeight - pill.DesiredSize.Height);
            var drawing = new DrawingVisual();
            using (var context = drawing.RenderOpen())
            {
                context.DrawImage(shot, new Rect(0, 0, width, height));
                // Cadré sur la pastille et ses marges, où tombe son ombre : son image ne glisse pas de la largeur de l'ombre.
                var around = new Rect(-pill.Margin.Left, -pill.Margin.Top, pill.DesiredSize.Width, pill.DesiredSize.Height);
                context.DrawRectangle(new VisualBrush(pill) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = around }, null, new Rect(at, pill.DesiredSize));
            }
            var composed = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            composed.Render(drawing);
            picture = composed;
        }
        if (Environment.GetEnvironmentVariable("KYFREV_CAPTURES") is { Length: > 0 } folder && Directory.Exists(folder))
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(picture));
            using var file = File.Create(Path.Combine(folder, name + ".png"));
            encoder.Save(file);
        }
    }

    private static T Part<T>(Control control, string name)
        where T : class => (T)control.Template.FindName(name, control);

    /// <summary>Comme un clic, ou un lecteur d'écran : le bouton est invoqué.</summary>
    private static void Press(ButtonBase button) =>
        ((IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke)).Invoke();

    /// <summary>La souris arrive sur l'élément, sans toucher à la vraie souris.</summary>
    private static void Hover(UIElement element)
    {
        element.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });
        TestShell.Flush();
    }

    /// <summary>Une touche, telle que la fenêtre la reçoit d'abord ; vrai si elle s'y arrête.</summary>
    private static bool Pressed(Window window, Key key)
    {
        var target = Keyboard.FocusedElement as UIElement ?? window;
        var down = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        target.RaiseEvent(down);
        return down.Handled;
    }

    /// <summary>Une lettre tapée, telle que la fenêtre la reçoit d'abord ; vrai si elle s'y arrête.</summary>
    private static bool Typed(Window window, string text)
    {
        var target = Keyboard.FocusedElement as UIElement ?? window;
        var typed = new TextCompositionEventArgs(Keyboard.PrimaryDevice, new TextComposition(InputManager.Current, target, text)) { RoutedEvent = TextCompositionManager.PreviewTextInputEvent };
        target.RaiseEvent(typed);
        return typed.Handled;
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }

    /// <summary>
    /// La fenêtre de kyfRev sur « Aujourd'hui », une vue de brouillon simulée hors de l'écran (comme les définitions), et la
    /// fermeture sur une horloge à la main.
    /// </summary>
    private sealed class WindowScene : IDisposable
    {
        private readonly UiThread _ui = new();

        public WindowScene(int width, int height, Look look)
        {
            var test = new TestShell(look is Look.Sombre or Look.ContrasteSombre);
            if (look == Look.Ardoise)
            {
                test.Appearance.Preference = ThemePreference.Slate;
            }
            if (look is Look.Contraste or Look.ContrasteSombre)
            {
                // Forcé dans kyfRev : ses couleurs de contraste élevé, claires ou sombres selon le thème choisi, et non celles du poste.
                test.Appearance.ForcesHighContrast = true;
            }
            Shell = test.Shell;
            Flow = new LeavingFlow(Shell, () => [Draft], Time);
            Shell.Leaving = Flow;
            Window = new ShellWindow(Shell) { ShowActivated = false, Left = -10000, Top = -10000, Width = width, Height = height, WindowStartupLocation = WindowStartupLocation.Manual };
            Window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
            Window.Show();
            TestShell.Flush();
        }

        public ShellViewModel Shell { get; }

        public LeavingFlow Flow { get; }

        public ShellWindow Window { get; }

        public ManualTime Time { get; } = new(ClosingFlowTests.Scene.Start);

        public ClosingFlowTests.FakeView Draft { get; } = new();

        /// <summary>Le temps passe, par dixièmes de seconde ; le fil de l'interface fait ce qui attendait après chacun.</summary>
        public void Pass(TimeSpan duration)
        {
            TestShell.Flush();
            for (var left = duration; left > TimeSpan.Zero; left -= TimeSpan.FromMilliseconds(100))
            {
                Time.Advance(left < TimeSpan.FromMilliseconds(100) ? left : TimeSpan.FromMilliseconds(100));
                TestShell.Flush();
            }
        }

        public void Dispose()
        {
            // Plus rien à enregistrer : la fenêtre se ferme sans rien demander.
            Draft.Left.Clear();
            if (Flow.IsDialogOpen)
            {
                Flow.Answer(DialogChoice.None);
                TestShell.Flush();
            }
            Window.ClosesToTray = null;
            if (Window.IsLoaded)
            {
                Window.Close();
            }
            _ui.Dispose();
        }
    }
}
