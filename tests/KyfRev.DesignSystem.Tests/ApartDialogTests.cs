using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KyfRev.DesignSystem.Controls;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.DesignSystem.Tests;

/// <summary>
/// Rangée 60A : le dialogue au bouton secondaire écarté (fermer sans enregistrer), et la pastille d'une attente qu'on ne ferme
/// pas. Les autres dialogues et les autres pastilles ne changent pas.
/// </summary>
[TestClass]
public sealed class ApartDialogTests
{
    private const string Return = "Revenir à la fiche";
    private const string Leave = "Fermer sans enregistrer";

    [STATestMethod]
    [DataRow(ThemeKind.Light, HighContrastPalette.Windows)]
    [DataRow(ThemeKind.Dark, HighContrastPalette.Windows)]
    [DataRow(ThemeKind.Slate, HighContrastPalette.Windows)]
    [DataRow(ThemeKind.HighContrast, HighContrastPalette.Light)]
    [DataRow(ThemeKind.HighContrast, HighContrastPalette.Dark)]
    public void Wide_the_secondary_goes_left_without_color_and_the_keyboard_waits_on_the_primary(ThemeKind theme, HighContrastPalette palette)
    {
        var design = Design(theme, palette);
        var dialog = Apart();
        var host = Host.Of(design, dialog, 900, 540);
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 900, Height = 540 }) { RootVisual = host };

        dialog.IsOpen = true;
        Host.Layout(host);
        Host.Flush();

        Assert.AreSame(dialog.FindResource("Kyf.Template.DialogApart"), dialog.Template);
        Assert.IsFalse(dialog.IsStacked);
        var secondary = Host.Part<Button>(dialog, Dialog.SecondaryButtonPart);
        var primary = Host.Part<Button>(dialog, Dialog.PrimaryButtonPart);
        Assert.AreSame(primary, FocusedIn(primary), "le clavier va au bouton plein, pas à celui qui ferme");
        Assert.AreEqual(secondary.TranslatePoint(default, host).Y, primary.TranslatePoint(default, host).Y, 0.5, "sur la même ligne");
        // Le contenu de la carte commence après son filet et sa marge : 1 + 24 de chaque côté.
        var card = Host.Part<FrameworkElement>(dialog, "CardFrame");
        var cardLeft = card.TranslatePoint(default, host).X;
        Assert.AreEqual(cardLeft + 25, secondary.TranslatePoint(default, host).X, 0.5, "écarté à gauche, contre la marge de la carte");
        Assert.AreEqual(cardLeft + card.ActualWidth - 25, primary.TranslatePoint(default, host).X + primary.ActualWidth, 0.5, "le principal contre la marge de droite");
        Assert.IsGreaterThanOrEqualTo(secondary.TranslatePoint(default, host).X + secondary.ActualWidth + 16, primary.TranslatePoint(default, host).X, "16 px au moins les séparent");
        Assert.AreEqual(560, Host.Part<FrameworkElement>(dialog, "Card").ActualWidth, 0.5, "la carte prend la largeur permise, pas celle de sa phrase");
        Assert.AreEqual(Apart().Content is TextBlock text ? text.Text : null, UIElementAutomationPeer.CreatePeerForElement(dialog).GetHelpText(), "le lecteur d'écran lit la phrase après le titre");
        Assert.AreEqual(dialog.FindResource("Kyf.Button.Primary"), primary.Style, "le seul bouton plein");
        Assert.AreNotEqual(dialog.FindResource("Kyf.Button.Primary"), secondary.Style, "sans couleur");
        Assert.IsTrue(primary.IsDefault && primary.IsCancel, "Entrée et Échap le valent");
        Assert.IsFalse(secondary.IsCancel, "Échap ne ferme jamais sans enregistrer");
        Assert.IsFalse(KeyboardNavigation.GetAcceptsReturn(secondary));
        Capture(host, $"dialogue-ecarte-900-{Look(theme, palette)}");
        CaptureFocused(host, primary, $"dialogue-ecarte-anneau-900-{Look(theme, palette)}");
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light, HighContrastPalette.Windows)]
    [DataRow(ThemeKind.Dark, HighContrastPalette.Windows)]
    [DataRow(ThemeKind.Slate, HighContrastPalette.Windows)]
    [DataRow(ThemeKind.HighContrast, HighContrastPalette.Light)]
    [DataRow(ThemeKind.HighContrast, HighContrastPalette.Dark)]
    public void Narrow_the_buttons_stack_full_width_44_high_the_primary_above(ThemeKind theme, HighContrastPalette palette)
    {
        var design = Design(theme, palette);
        var dialog = Apart();
        var host = Host.Of(design, dialog, 470, 540);
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 470, Height = 540 }) { RootVisual = host };

        dialog.IsOpen = true;
        Host.Layout(host);
        Host.Flush();

        Assert.IsTrue(dialog.IsStacked);
        var secondary = Host.Part<Button>(dialog, Dialog.SecondaryButtonPart);
        var primary = Host.Part<Button>(dialog, Dialog.PrimaryButtonPart);
        Assert.IsLessThan(secondary.TranslatePoint(default, host).Y, primary.TranslatePoint(default, host).Y, "« Revenir » au-dessus");
        Assert.AreEqual(primary.ActualWidth, secondary.ActualWidth, 0.5, "sur toute la largeur, tous les deux");
        Assert.AreEqual(Host.Part<FrameworkElement>(dialog, "Buttons").ActualWidth, primary.ActualWidth, 0.5);
        Assert.IsGreaterThanOrEqualTo(44, primary.ActualHeight);
        Assert.IsGreaterThanOrEqualTo(44, secondary.ActualHeight);
        Assert.AreSame(primary, FocusedIn(primary));
        Assert.IsTrue(primary.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
        Assert.AreSame(secondary, FocusedIn(primary), "au clavier, dans l'ordre où ils se lisent");
        var buttons = Host.Part<Panel>(dialog, "Buttons");
        Assert.IsLessThan(buttons.Children.IndexOf(secondary), buttons.Children.IndexOf(primary), "le lecteur d'écran trouve aussi « Revenir » en premier");
        Assert.AreEqual(470 - 32, Host.Part<FrameworkElement>(dialog, "Card").ActualWidth, 0.5, "la carte prend la largeur de la fenêtre, moins ses marges");
        Capture(host, $"dialogue-ecarte-470-{Look(theme, palette)}");
        CaptureFocused(host, primary, $"dialogue-ecarte-anneau-470-{Look(theme, palette)}");

        // Élargie, la fenêtre les remet côte à côte.
        host.Width = 900;
        Host.Layout(host);
        Host.Flush();
        Assert.IsFalse(dialog.IsStacked);
    }

    [STATestMethod]
    public void Enter_and_escape_always_return_even_from_the_secondary_which_only_a_click_triggers()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var dialog = Apart();
        var host = Host.Of(design, dialog, 900, 540);
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 900, Height = 540 }) { RootVisual = host };
        var closed = new List<DialogChoice>();
        dialog.Closed += (_, e) => closed.Add(e.Choice);

        dialog.IsOpen = true;
        Host.Layout(host);
        Host.Flush();
        var secondary = Host.Part<Button>(dialog, Dialog.SecondaryButtonPart);
        Assert.IsTrue(secondary.Focus());
        Press(secondary, source, Key.Enter);
        Assert.IsFalse(dialog.IsOpen);

        dialog.IsOpen = true;
        Host.Flush();
        Assert.IsTrue(secondary.Focus());
        Press(secondary, source, Key.Escape);

        dialog.IsOpen = true;
        Host.Flush();
        secondary.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

        CollectionAssert.AreEqual(new[] { DialogChoice.Primary, DialogChoice.None, DialogChoice.Secondary }, closed, "seul un clic ferme sans enregistrer");
    }

    [STATestMethod]
    public void A_primary_that_waits_leaves_the_keyboard_in_the_dialog()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: true);
        var dialog = Apart();
        dialog.IsPrimaryEnabled = false;
        var host = Host.Of(design, dialog, 900, 540);
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 900, Height = 540 }) { RootVisual = host };

        dialog.IsOpen = true;
        Host.Layout(host);
        Host.Flush();

        var secondary = Host.Part<Button>(dialog, Dialog.SecondaryButtonPart);
        Assert.AreSame(secondary, FocusedIn(secondary), "le principal ne répond pas : le clavier reste dans le dialogue");
    }

    [STATestMethod]
    public void A_dialog_without_a_secondary_apart_keeps_its_buttons_in_a_row_even_narrow()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var dialog = new Dialog { Title = "Renommer", Content = "Le nom change partout.", IsOpen = true };
        var host = Host.Of(design, dialog, 470, 540);
        Host.Flush();

        Assert.AreNotSame(dialog.FindResource("Kyf.Template.DialogApart"), dialog.Template);
        Assert.IsFalse(dialog.IsStacked);
        var secondary = Host.Part<Button>(dialog, Dialog.SecondaryButtonPart);
        Assert.IsInstanceOfType<StackPanel>(VisualTreeHelper.GetParent(secondary));
        Assert.IsTrue(secondary.IsCancel);
        Assert.AreEqual(secondary.TranslatePoint(default, host).Y, Host.Part<Button>(dialog, Dialog.PrimaryButtonPart).TranslatePoint(default, host).Y, 0.5);
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light, HighContrastPalette.Windows)]
    [DataRow(ThemeKind.Dark, HighContrastPalette.Windows)]
    [DataRow(ThemeKind.Slate, HighContrastPalette.Windows)]
    [DataRow(ThemeKind.HighContrast, HighContrastPalette.Light)]
    [DataRow(ThemeKind.HighContrast, HighContrastPalette.Dark)]
    public void A_waiting_pill_has_no_close_button_while_a_warning_keeps_its_own(ThemeKind theme, HighContrastPalette palette)
    {
        var design = Design(theme, palette);
        var waiting = new Notification { Severity = NotificationSeverity.Info, Placement = NotificationPlacement.Toast, IsClosable = false, Message = "Enregistrement avant de fermer…" };
        var warning = new Notification { Severity = NotificationSeverity.Warning, Placement = NotificationPlacement.Toast, IsClosable = false, Message = "Pas de sauvegarde depuis 9 jours" };
        var area = new Border { Child = new StackPanel { Children = { waiting, warning } }, Width = 800, Height = 400 };
        Notification.SetToastArea(area, area);
        var window = new Window { Content = area, Resources = design.Dictionary, SizeToContent = SizeToContent.WidthAndHeight, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None };
        var foreground = Notification.IsForeground;
        Notification.IsForeground = _ => true;
        window.Show();
        try
        {
            Host.Flush();
            Assert.IsTrue(waiting.IsToast);
            Assert.AreEqual(Visibility.Collapsed, Host.Part<Button>(waiting, Notification.CloseButtonPart).Visibility, "une attente qui finit d'elle-même : rien à fermer");
            Assert.AreEqual(Visibility.Collapsed, Host.Part<FrameworkElement>(waiting, Notification.CountdownPart).Visibility, "ni trait qui raccourcit");
            Assert.AreEqual(Visibility.Visible, Host.Part<Button>(warning, Notification.CloseButtonPart).Visibility, "un avertissement en pastille se ferme toujours");
            Assert.IsFalse(waiting.IsExpired);
            // Le cadre visible de la pastille, sans la marge de son ombre ; entier, rien n'y est coupé.
            var frame = (FrameworkElement)VisualTreeHelper.GetChild(Host.Part<FrameworkElement>(waiting, Notification.ToastPillPart), 1);
            Assert.IsGreaterThanOrEqualTo(frame.DesiredSize.Width - 0.5, frame.ActualWidth);
            // Sans ✕, la même marge de chaque côté : 16 avant l'icône, 16 après le texte.
            var border = (Border)frame;
            var words = Host.Part<FrameworkElement>(waiting, "PillWords");
            var glyph = Host.Part<FrameworkElement>(waiting, "SeverityGlyph");
            Assert.AreEqual(17, glyph.TranslatePoint(default, border).X, 0.5, "le filet, puis 16");
            Assert.AreEqual(17, border.ActualWidth - (words.TranslatePoint(default, border).X + words.ActualWidth), 0.5, "16, puis le filet");
            Assert.AreEqual(new Thickness(12, 0, 8, 0), (Host.Part<Border>(warning, "PillFrame")).Padding, "un avertissement garde les siennes, et son ✕");
            Capture(frame, $"pastille-attente-{Look(theme, palette)}");
        }
        finally
        {
            Notification.IsForeground = foreground;
            window.Close();
        }
    }

    /// <summary>Les couleurs d'un thème ; en contraste élevé, celles de kyfRev, claires ou sombres : jamais celles du poste.</summary>
    private static DesignResources Design(ThemeKind theme, HighContrastPalette palette) =>
        new(theme, reducedMotion: true) { HighContrastPalette = palette };

    private static string Look(ThemeKind theme, HighContrastPalette palette) => theme == ThemeKind.HighContrast ? $"{theme}-{palette}" : theme.ToString();

    private static Dialog Apart() => new()
    {
        Title = "Votre texte n'est pas enregistré",
        Content = new TextBlock { Text = "Un autre programme utilise la fiche « Routage OSPF », peut-être la synchronisation ou l'antivirus.", TextWrapping = TextWrapping.Wrap },
        PrimaryButtonText = Return,
        SecondaryButtonText = Leave,
        IsSecondaryApart = true,
    };

    private static IInputElement? FocusedIn(DependencyObject element) => FocusManager.GetFocusedElement(FocusManager.GetFocusScope(element));

    private static void Press(UIElement element, PresentationSource source, Key key) =>
        element.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });

    /// <summary>
    /// L'image de l'hôte, avec l'anneau du clavier sur ce bouton, tel que WPF le pose quand le focus y arrive au clavier : son style
    /// (<c>Kyf.FocusVisual</c>), à sa place. Le bouton a le focus logique ; l'anneau, lui, ne se dessine qu'après une touche.
    /// </summary>
    private static void CaptureFocused(FrameworkElement host, Button button, string name)
    {
        if (Environment.GetEnvironmentVariable("KYFREV_CAPTURES") is not { Length: > 0 } folder || !Directory.Exists(folder))
        {
            return;
        }
        var ring = new Control { Style = button.FocusVisualStyle, Width = button.ActualWidth, Height = button.ActualHeight, Resources = host.Resources };
        ring.Measure(new Size(button.ActualWidth, button.ActualHeight));
        ring.Arrange(new Rect(0, 0, button.ActualWidth, button.ActualHeight));
        ring.UpdateLayout();
        var at = button.TranslatePoint(default, host);
        var (width, height) = ((int)host.ActualWidth, (int)host.ActualHeight);
        var picture = new DrawingVisual();
        using (var drawing = picture.RenderOpen())
        {
            drawing.DrawRectangle(new VisualBrush(host) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, width, height) }, null, new Rect(0, 0, width, height));
            var around = new Rect(-4, -4, button.ActualWidth + 8, button.ActualHeight + 8);
            drawing.DrawRectangle(new VisualBrush(ring) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = around }, null, new Rect(at.X - 4, at.Y - 4, around.Width, around.Height));
        }
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(picture);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }

    /// <summary>L'image de l'élément ; écrite dans le dossier que donne <c>KYFREV_CAPTURES</c>, s'il est donné, pour la regarder.</summary>
    private static void Capture(FrameworkElement element, string name)
    {
        if (Environment.GetEnvironmentVariable("KYFREV_CAPTURES") is not { Length: > 0 } folder || !Directory.Exists(folder))
        {
            return;
        }
        var (width, height) = (Math.Max(1, (int)Math.Ceiling(element.ActualWidth)), Math.Max(1, (int)Math.Ceiling(element.ActualHeight)));
        var picture = new DrawingVisual();
        using (var drawing = picture.RenderOpen())
        {
            drawing.DrawRectangle((Brush)element.FindResource("Kyf.Brush.Background"), null, new Rect(0, 0, width, height));
            drawing.DrawRectangle(new VisualBrush(element) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, width, height) }, null, new Rect(0, 0, width, height));
        }
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(picture);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }
}
