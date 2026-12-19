using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Application.UseCases;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;
using Look = KyfRev.Presentation.Wpf.Tests.ClosingWindowTests.Look;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 61 : le dossier de conversion resté, dans la fenêtre. La bande au-dessus du déverrouillage, de l'accueil et de l'espace
/// de travail, la fenêtre qui le retire (sa confirmation, « Retrait… », l'échec sous son texte) et ses pastilles, de 470 × 540 à
/// l'ultra-large, en clair, sombre, Ardoise et contraste élevé clair et sombre ; le focus, qui ne se perd pas quand la bande ou
/// sa fenêtre s'en va, et l'annonce, refaite quand la fenêtre paraît. Avec <c>KYFREV_CAPTURES</c> (un dossier), chaque essai y
/// écrit l'image qu'il a regardée. Les chemins sont inventés.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class LeftoverConversionsWindowTests
{
    [STATestMethod]
    [DataRow(470, 540, Look.Clair, false)]
    [DataRow(470, 540, Look.Sombre, false)]
    [DataRow(470, 540, Look.Ardoise, false)]
    [DataRow(470, 540, Look.Contraste, false)]
    [DataRow(470, 540, Look.ContrasteSombre, false)]
    [DataRow(470, 540, Look.Clair, true)]
    [DataRow(470, 540, Look.Sombre, true)]
    [DataRow(470, 540, Look.Ardoise, true)]
    [DataRow(470, 540, Look.Contraste, true)]
    [DataRow(470, 540, Look.ContrasteSombre, true)]
    [DataRow(1280, 720, Look.Clair, false)]
    [DataRow(1280, 720, Look.Sombre, false)]
    [DataRow(1280, 720, Look.Ardoise, false)]
    [DataRow(1280, 720, Look.Contraste, false)]
    [DataRow(1280, 720, Look.ContrasteSombre, false)]
    [DataRow(1280, 720, Look.Clair, true)]
    [DataRow(1280, 720, Look.Sombre, true)]
    [DataRow(1280, 720, Look.Ardoise, true)]
    [DataRow(1280, 720, Look.Contraste, true)]
    [DataRow(1280, 720, Look.ContrasteSombre, true)]
    [DataRow(3440, 1440, Look.Clair, false)]
    [DataRow(3440, 1440, Look.Sombre, false)]
    [DataRow(3440, 1440, Look.Ardoise, false)]
    [DataRow(3440, 1440, Look.Contraste, false)]
    [DataRow(3440, 1440, Look.ContrasteSombre, false)]
    [DataRow(3440, 1440, Look.Clair, true)]
    [DataRow(3440, 1440, Look.Sombre, true)]
    [DataRow(3440, 1440, Look.Ardoise, true)]
    [DataRow(3440, 1440, Look.Contraste, true)]
    [DataRow(3440, 1440, Look.ContrasteSombre, true)]
    public void The_banner_reads_whole_above_the_page_and_narrow_its_buttons_go_under_the_text_on_the_right(int width, int height, Look look, bool welcome)
    {
        using var scene = new Scene(width, height, look, welcome);
        var window = scene.Window;

        var banner = window.LeftoverBanner;
        Assert.IsTrue(banner.IsVisible, "au-dessus de toute page");
        Assert.AreEqual(welcome, scene.Shell.IsWelcome);
        var content = (FrameworkElement)window.Content;
        Assert.IsLessThanOrEqualTo(window.Page.TranslatePoint(default, content).Y + 0.5, banner.TranslatePoint(new Point(0, banner.ActualHeight), content).Y, "la bande passe avant la page");
        Assert.AreEqual(window.FindResource("Kyf.Brush.WarningBackground"), banner.Background, "le fond d'avertissement");
        Assert.AreEqual(window.FindResource("Kyf.Brush.Warning"), window.LeftoverGlyph.Foreground);
        Assert.AreEqual(Icons.Warning, window.LeftoverGlyph.Text);

        // Le texte, « en clair » en gras.
        var runs = window.LeftoverBannerText.Inlines.OfType<Run>().ToList();
        var sentence = LeftoverText.BannerOf(LeftoverConversionsTests.Decrypted);
        CollectionAssert.AreEqual(new[] { sentence.Before, sentence.Strong, sentence.After }, runs.Select(run => run.Text).ToList());
        Assert.AreEqual(FontWeights.SemiBold, runs[1].FontWeight);
        Assert.AreEqual(FontWeights.Normal, runs[0].FontWeight);

        // Les boutons, entiers, libellé complet.
        foreach (var button in new ButtonBase[] { window.LeftoverRevealButton, window.LeftoverRetireButton, window.LeftoverLaterButton })
        {
            Assert.IsTrue(button.IsVisible);
            Assert.IsGreaterThanOrEqualTo(button.DesiredSize.Width - button.Margin.Left - button.Margin.Right - 0.5, button.ActualWidth, $"« {button.Content} » entier");
        }
        Assert.AreEqual(LeftoverText.Reveal, window.LeftoverRevealButton.Content);
        Assert.AreEqual(LeftoverText.Ask, window.LeftoverRetireButton.Content);
        AssertFits(window, banner);

        // Étroite, le texte au-dessus, les boutons dessous, à droite ; large, sur une ligne.
        var row = window.LeftoverRow;
        var text = window.LeftoverBannerText;
        var actions = window.LeftoverActions;
        var textBottom = text.TranslatePoint(new Point(0, text.ActualHeight), row).Y;
        var actionsTop = actions.TranslatePoint(default, row).Y;
        if (width < 600)
        {
            Assert.IsTrue(row.IsStacked);
            Assert.IsGreaterThanOrEqualTo(textBottom - 0.5, actionsTop, "les boutons sous le texte");
            Assert.AreEqual(row.ActualWidth, actions.TranslatePoint(new Point(actions.ActualWidth, 0), row).X, 0.5, "calés à droite");
            Assert.AreEqual(VerticalAlignment.Top, window.LeftoverGlyphHost.VerticalAlignment, "l'icône contre la première ligne");
        }
        else
        {
            Assert.IsFalse(row.IsStacked);
            Assert.IsLessThan(textBottom, actionsTop, "sur la même ligne que le texte");
            Assert.IsLessThan(actions.TranslatePoint(default, row).X, text.TranslatePoint(new Point(text.ActualWidth, 0), row).X + 0.5, "à droite du texte");
            Assert.AreEqual(VerticalAlignment.Center, window.LeftoverGlyphHost.VerticalAlignment);
        }
        Capture(window, $"61-bande-{width}-{Name(look)}-{(welcome ? "accueil" : "espace")}");
    }

    [STATestMethod]
    public void The_banner_does_not_take_the_focus_comes_before_the_page_and_tells_the_screen_reader_once()
    {
        using var scene = new Scene(1280, 720, Look.Clair, welcome: true, activated: true);
        var window = scene.Window;

        Assert.IsFalse(window.LeftoverBanner.IsKeyboardFocusWithin, "elle ne prend pas le focus");
        var panel = (Panel)window.LeftoverBanner.Parent;
        Assert.IsLessThan(panel.Children.IndexOf((UIElement)window.Page.Parent), panel.Children.IndexOf(window.LeftoverBanner), "avant la page, au clavier comme pour le lecteur d'écran");

        // Tab : « Afficher dans l'Explorateur », « Retirer… », la croix, puis la page.
        Assert.IsTrue(window.LeftoverRevealButton.Focus());
        Assert.IsTrue(window.LeftoverRevealButton.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
        Assert.AreSame(window.LeftoverRetireButton, Keyboard.FocusedElement);
        Assert.IsTrue(window.LeftoverRetireButton.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
        Assert.AreSame(window.LeftoverLaterButton, Keyboard.FocusedElement);
        Assert.IsTrue(window.LeftoverLaterButton.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
        Assert.IsTrue(window.Page.IsKeyboardFocusWithin, "puis la page");

        // La croix : « Plus tard », pour le lecteur d'écran comme au survol.
        Assert.AreEqual(LeftoverText.Later, AutomationProperties.GetName(window.LeftoverLaterButton));
        Assert.AreEqual(LeftoverText.Later, window.LeftoverLaterButton.ToolTip);

        // Le chemin complet : au survol du texte, et pour le lecteur d'écran.
        var folder = LeftoverConversionsTests.Decrypted.Folder;
        Assert.AreEqual(folder, window.LeftoverBannerText.ToolTip);
        Assert.AreEqual(folder, AutomationProperties.GetHelpText(window.LeftoverBannerText));

        // Annoncée une fois, poliment, sans prendre de place.
        var announce = window.LeftoverAnnounce;
        Assert.AreEqual(LeftoverText.BannerOf(LeftoverConversionsTests.Decrypted).Text, announce.Text);
        Assert.AreEqual(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(announce));
        Assert.AreEqual(0, announce.DesiredSize.Height, "elle ne prend aucune place dans la bande");

        // La fenêtre de retrait : pendant l'effacement, le focus attend sur « Annuler ».
        using var gate = new ManualResetEventSlim();
        scene.Disk.PurgeGate = gate;
        Press(window.LeftoverRetireButton);
        Settle();
        var dialog = window.LeftoverDialog;
        Press(Part<Button>(dialog, Dialog.PrimaryButtonPart));
        UiThread.Until(() => scene.Disk.Purges == 1);
        Settle();
        Assert.AreSame(Part<Button>(dialog, Dialog.SecondaryButtonPart), Keyboard.FocusedElement, "le focus attend sur « Annuler »");

        // Échap ferme la fenêtre et arrête l'effacement entre deux éléments : la bande reste.
        Part<Button>(dialog, Dialog.SecondaryButtonPart).RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), 0, Key.Escape) { RoutedEvent = Keyboard.KeyDownEvent });
        gate.Set();
        UiThread.Until(() => !scene.Leftovers.IsWorking);
        Settle();
        Assert.IsFalse(dialog.IsOpen);
        Assert.IsTrue(scene.Disk.WasCancelled);
        Assert.IsTrue(window.LeftoverBanner.IsVisible);

        // « Plus tard » : la bande se ferme.
        Press(window.LeftoverLaterButton);
        Settle();
        Assert.IsFalse(window.LeftoverBanner.IsVisible);
    }

    [STATestMethod]
    public void After_a_failure_enter_does_not_erase_again_the_focus_waits_on_cancel()
    {
        using var scene = new Scene(1280, 720, Look.Clair, welcome: true, activated: true);
        using var gate = new ManualResetEventSlim();
        scene.Disk.PurgeGate = gate;
        scene.Disk.Outcomes.Enqueue(new LeftoverPurge(LeftoverOutcome.Held, @"objets\3f\9a1c0e"));
        var window = scene.Window;
        var dialog = window.LeftoverDialog;
        var closings = new List<DialogChoice>();
        dialog.Closed += (_, e) => closings.Add(e.Choice);
        Assert.IsTrue(window.LeftoverRetireButton.Focus());
        Press(window.LeftoverRetireButton);
        Settle();
        var (primary, secondary) = (Part<Button>(dialog, Dialog.PrimaryButtonPart), Part<Button>(dialog, Dialog.SecondaryButtonPart));
        Press(primary);
        UiThread.Until(() => scene.Disk.Purges == 1);
        gate.Set();
        UiThread.Until(() => !scene.Leftovers.IsWorking);
        Settle();
        Assert.IsTrue(dialog.IsOpen);
        Assert.AreEqual(LeftoverText.Retry, primary.Content);

        Assert.AreSame(secondary, Keyboard.FocusedElement, "le travail fini, le focus reste sur « Annuler »");
        // Entrée, là où est le focus : elle annule, elle ne relance pas l'effacement.
        ((UIElement)Keyboard.FocusedElement).RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), 0, Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent });
        Settle();

        CollectionAssert.AreEqual(new[] { DialogChoice.Primary, DialogChoice.Secondary }, closings, "pas de second « Réessayer »");
        Assert.AreEqual(1, scene.Disk.Purges);
        Assert.IsFalse(dialog.IsOpen);
        Assert.IsTrue(window.LeftoverBanner.IsVisible, "la bande reste");
        Assert.AreSame(window.LeftoverRetireButton, Keyboard.FocusedElement, "le focus revient à « Retirer… »");
    }

    [STATestMethod]
    public void When_the_last_banner_goes_the_focus_it_held_goes_to_the_page()
    {
        // « Plus tard », au clavier, sur la seule bande.
        using (var scene = new Scene(1280, 720, Look.Clair, welcome: true, activated: true))
        {
            var window = scene.Window;
            Assert.IsTrue(window.LeftoverLaterButton.Focus());
            Press(window.LeftoverLaterButton);
            Settle();
            Assert.IsFalse(window.LeftoverBanner.IsVisible);
            Assert.IsTrue(window.Page.IsKeyboardFocusWithin, "le focus va à la page, pas nulle part");
        }

        // « Plus tard » sur la première de deux : la suivante paraît, le focus reste sur la croix.
        using (var scene = new Scene(1280, 720, Look.Clair, welcome: true, activated: true, noted: [LeftoverConversionsTests.Decrypted, LeftoverConversionsTests.Encrypted]))
        {
            var window = scene.Window;
            Assert.IsTrue(window.LeftoverLaterButton.Focus());
            Press(window.LeftoverLaterButton);
            Settle();
            Assert.AreSame(LeftoverConversionsTests.Encrypted, scene.Leftovers.Current);
            Assert.AreSame(window.LeftoverLaterButton, Keyboard.FocusedElement, "la bande est encore là : le focus aussi");
        }

        // Retiré, depuis la fenêtre, avec le focus : la fenêtre se ferme, la bande s'en va, le focus va à la page.
        using (var scene = new Scene(1280, 720, Look.Clair, welcome: true, activated: true))
        {
            var window = scene.Window;
            Assert.IsTrue(window.LeftoverRetireButton.Focus());
            Press(window.LeftoverRetireButton);
            Settle();
            Assert.IsTrue(window.LeftoverDialog.IsKeyboardFocusWithin);
            Press(Part<Button>(window.LeftoverDialog, Dialog.PrimaryButtonPart));
            UiThread.Until(() => !scene.Leftovers.IsConfirming);
            Settle();
            Assert.IsFalse(window.LeftoverBanner.IsVisible);
            Assert.IsTrue(scene.Leftovers.HasRemoved);
            Assert.IsTrue(window.Page.IsKeyboardFocusWithin, "le focus va à la page, pas nulle part");
        }

        // Le focus ailleurs, dans la page : il y reste.
        using (var scene = new Scene(1280, 720, Look.Clair, welcome: true, activated: true))
        {
            var window = scene.Window;
            Assert.IsTrue(window.Page.MoveFocus(new TraversalRequest(FocusNavigationDirection.Last)));
            var kept = Keyboard.FocusedElement;
            Press(window.LeftoverLaterButton);
            Settle();
            Assert.AreSame(kept, Keyboard.FocusedElement);
        }
    }

    [STATestMethod]
    public void Escape_while_erasing_gives_the_focus_back_to_Retire_once_the_stop_is_seen()
    {
        using var scene = new Scene(1280, 720, Look.Clair, welcome: true, activated: true);
        using var gate = new ManualResetEventSlim();
        scene.Disk.PurgeGate = gate;
        var window = scene.Window;
        var dialog = window.LeftoverDialog;
        Assert.IsTrue(window.LeftoverRetireButton.Focus());
        Press(window.LeftoverRetireButton);
        Settle();
        Press(Part<Button>(dialog, Dialog.PrimaryButtonPart));
        UiThread.Until(() => scene.Disk.Purges == 1);
        Settle();
        Assert.IsFalse(window.LeftoverRetireButton.IsEnabled, "« Retirer… » ne répond pas pendant l'effacement");

        // Échap : la fenêtre se ferme, mais « Retirer… », éteint, ne peut pas encore reprendre le focus.
        ((UIElement)Keyboard.FocusedElement).RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), 0, Key.Escape) { RoutedEvent = Keyboard.KeyDownEvent });
        Settle();
        Assert.IsFalse(dialog.IsOpen);
        Assert.IsFalse(window.LeftoverRetireButton.IsEnabled);

        // L'arrêt vu : « Retirer… » répond, et reprend le focus.
        gate.Set();
        UiThread.Until(() => !scene.Leftovers.IsWorking);
        Settle();
        Assert.IsTrue(window.LeftoverRetireButton.IsEnabled);
        Assert.AreSame(window.LeftoverRetireButton, Keyboard.FocusedElement);
        Assert.IsTrue(window.LeftoverBanner.IsVisible);
    }

    [STATestMethod]
    public void Launched_in_the_tray_the_banner_is_announced_again_once_when_the_window_appears()
    {
        using var scene = new Scene(1280, 720, Look.Clair, welcome: true, shown: false);
        var window = scene.Window;
        Assert.IsFalse(window.IsVisible);
        Assert.IsTrue(scene.Leftovers.HasBanner, "la bande est là, fenêtre cachée");
        var texts = new List<string>();
        System.ComponentModel.DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(LiveText)).AddValueChanged(window.LeftoverAnnounce, (_, _) => texts.Add(window.LeftoverAnnounce.Text));
        var sentence = LeftoverText.BannerOf(LeftoverConversionsTests.Decrypted).Text;

        window.Show();
        Settle();

        CollectionAssert.AreEqual(new[] { string.Empty, sentence }, texts, "vidée puis redite : annoncée de nouveau, fenêtre visible");

        // Cachée puis remontrée : une fois suffit.
        window.Hide();
        window.Show();
        Settle();
        Assert.HasCount(2, texts);
    }

    [STATestMethod]
    public void Shown_at_once_the_banner_is_announced_only_once()
    {
        using var scene = new Scene(1280, 720, Look.Clair, welcome: true);
        var window = scene.Window;
        var texts = new List<string>();
        System.ComponentModel.DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(LiveText)).AddValueChanged(window.LeftoverAnnounce, (_, _) => texts.Add(window.LeftoverAnnounce.Text));

        window.Hide();
        window.Show();
        Settle();

        Assert.IsEmpty(texts, "annoncée fenêtre visible : rien à redire");
    }

    [STATestMethod]
    [DataRow(1280, 720, Look.Clair)]
    [DataRow(470, 540, Look.Ardoise)]
    public void On_the_unlock_screen_the_banner_reads_above_the_page_and_leaves_the_password_its_focus(int width, int height, Look look)
    {
        using var scene = new Scene(width, height, look, welcome: false, unlock: true);
        var window = scene.Window;
        Assert.IsInstanceOfType<UnlockPageViewModel>(scene.Shell.Current.Page, "le déverrouillage, comme sur la maquette 61A");
        var password = Descendants(window).OfType<PasswordBox>().Single(box => box.Name == "PasswordBox");
        UiThread.Until(() => password.IsFocused);

        var banner = window.LeftoverBanner;
        Assert.IsTrue(banner.IsVisible, "au-dessus du déverrouillage aussi");
        var content = (FrameworkElement)window.Content;
        Assert.IsLessThanOrEqualTo(window.Page.TranslatePoint(default, content).Y + 0.5, banner.TranslatePoint(new Point(0, banner.ActualHeight), content).Y, "la bande passe avant la page");
        Assert.IsTrue(password.IsFocused, "elle ne prend pas le focus : on tape son mot de passe d'abord");
        Assert.IsFalse(banner.IsKeyboardFocusWithin);
        Assert.AreEqual(width < 600, window.LeftoverRow.IsStacked, "étroite, les boutons passent sous le texte");
        foreach (var button in new ButtonBase[] { window.LeftoverRevealButton, window.LeftoverRetireButton, window.LeftoverLaterButton })
        {
            Assert.IsGreaterThanOrEqualTo(button.DesiredSize.Width - button.Margin.Left - button.Margin.Right - 0.5, button.ActualWidth, $"« {button.Content} » entier");
        }
        AssertFits(window, banner);
        AssertFits(window, window.Page);
        Capture(window, $"61-bande-deverrouillage-{width}-{Name(look)}");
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
    [DataRow(3440, 1440, Look.ContrasteSombre)]
    public void The_confirmation_stays_open_while_it_erases_says_what_resists_under_its_text_then_a_pill_says_it_is_gone(int width, int height, Look look)
    {
        using var scene = new Scene(width, height, look, welcome: false);
        using var gate = new ManualResetEventSlim();
        scene.Disk.PurgeGate = gate;
        scene.Disk.Outcomes.Enqueue(new LeftoverPurge(LeftoverOutcome.Held, @"objets\3f\9a1c0e"));
        var window = scene.Window;
        var dialog = window.LeftoverDialog;
        var closings = new List<DialogChoice>();
        dialog.Closed += (_, e) => closings.Add(e.Choice);

        // La confirmation : le dossier, son chemin en police de code, ce qu'il contient ; « Retirer » est rouge, Entrée ne le
        // déclenche pas.
        Press(window.LeftoverRetireButton);
        UiThread.Until(() => scene.Leftovers.HasContents);
        Settle();
        var (primary, secondary) = (Part<Button>(dialog, Dialog.PrimaryButtonPart), Part<Button>(dialog, Dialog.SecondaryButtonPart));
        Assert.IsTrue(dialog.IsVisible);
        Assert.AreEqual("Retirer ce dossier ?", dialog.Title);
        Assert.IsTrue(dialog.IsDestructive);
        Assert.IsFalse(primary.IsDefault, "Entrée ne déclenche pas « Retirer »");
        Assert.AreEqual(window.FindResource("Kyf.Button.Danger"), primary.Style, "rouge");
        Assert.AreEqual(("Retirer", "Annuler"), (primary.Content, secondary.Content));
        Assert.AreEqual(LeftoverConversionsTests.Decrypted.Name, window.LeftoverName.Text);
        Assert.AreEqual(LeftoverConversionsTests.Decrypted.Folder, window.LeftoverPath.Text);
        Assert.AreEqual(window.FindResource("Kyf.Font.Code"), window.LeftoverPath.FontFamily, "le chemin en police de code");
        Assert.AreEqual("714 fichiers · 179,6 Mo", window.LeftoverContents.Text);
        Assert.IsTrue(window.LeftoverContents.IsVisible);
        Assert.AreEqual(LeftoverText.ConfirmOf(ConversionKind.Decryption), window.LeftoverConfirmText.Text);
        Assert.IsFalse(window.LeftoverError.IsVisible);
        AssertWhole(window, dialog);
        AssertFits(window, dialog);
        Capture(window, $"61-confirmation-{width}-{Name(look)}");

        // « Retirer » : la fenêtre reste ouverte, « Retrait… », le bouton ne répond plus.
        Press(primary);
        UiThread.Until(() => scene.Disk.Purges == 1);
        Settle();
        CollectionAssert.AreEqual(new[] { DialogChoice.Primary }, closings);
        Assert.IsTrue(dialog.IsOpen, "la fenêtre reste ouverte pendant l'effacement");
        Assert.IsTrue(dialog.IsVisible);
        Assert.IsTrue(dialog.IsWorking);
        Assert.AreEqual("Retrait…", primary.Content);
        Assert.IsFalse(primary.IsEnabled);
        Assert.IsTrue(secondary.IsEnabled, "« Annuler » reste");
        AssertWhole(window, dialog);
        Capture(window, $"61-retrait-{width}-{Name(look)}");

        // Un fichier tenu : la fenêtre reste, l'échec sous le texte et au-dessus des boutons, « Réessayer ».
        gate.Set();
        UiThread.Until(() => !scene.Leftovers.IsWorking);
        Settle();
        var error = window.LeftoverError;
        Assert.IsTrue(dialog.IsOpen);
        Assert.IsTrue(error.IsVisible);
        Assert.AreEqual((NotificationSeverity.Critical, "Le dossier n'a pas pu être retiré entièrement"), (error.Severity, error.Title));
        Assert.AreEqual(LeftoverText.HeldOf(@"objets\3f\9a1c0e"), error.Message);
        Assert.AreEqual("Réessayer", primary.Content);
        Assert.IsTrue(primary.IsEnabled);
        // Après l'échec non plus, Entrée ne déclenche pas « Réessayer » : il n'est pas le bouton par défaut, et le focus, rendu à
        // la fin du travail, reste sur « Annuler ».
        Assert.IsFalse(primary.IsDefault, "Entrée ne déclenche pas « Réessayer »");
        Assert.AreSame(secondary, FocusManager.GetFocusedElement(FocusManager.GetFocusScope(dialog)), "le focus reste sur « Annuler »");
        CollectionAssert.AreEqual(new[] { DialogChoice.Primary }, closings, "rien d'autre n'a fermé la fenêtre");
        var confirmBottom = window.LeftoverConfirmText.TranslatePoint(new Point(0, window.LeftoverConfirmText.ActualHeight), dialog).Y;
        Assert.IsGreaterThanOrEqualTo(confirmBottom, error.TranslatePoint(default, dialog).Y, "sous le texte");
        Assert.IsLessThanOrEqualTo(primary.TranslatePoint(default, dialog).Y, error.TranslatePoint(new Point(0, error.ActualHeight), dialog).Y, "au-dessus des boutons");
        Assert.IsTrue(window.LeftoverBanner.IsVisible, "la bande reste");
        AssertWhole(window, dialog);
        AssertFits(window, dialog);
        Capture(window, $"61-echec-{width}-{Name(look)}");

        // « Réessayer » : retiré. La fenêtre se ferme, la bande s'en va, une pastille le dit.
        Press(primary);
        UiThread.Until(() => !scene.Leftovers.IsConfirming);
        Settle();
        Assert.IsFalse(dialog.IsOpen);
        Assert.IsFalse(window.LeftoverBanner.IsVisible);
        var pill = window.LeftoverRemovedMessage;
        Assert.IsTrue(pill.IsOpen);
        Assert.IsTrue(pill.IsToast, "en pastille, au bas de la page");
        Assert.AreEqual((NotificationSeverity.Success, "Dossier retiré."), (pill.Severity, pill.Message));
        Capture(window, $"61-pastille-{width}-{Name(look)}", Part<FrameworkElement>(pill, Notification.ToastPillPart));
        pill.Close();
        Assert.IsFalse(scene.Leftovers.HasRemoved);
    }

    [STATestMethod]
    [DataRow(1280, 720, Look.Clair)]
    [DataRow(470, 540, Look.Ardoise)]
    public void A_folder_changed_since_the_conversion_is_not_touched_and_a_warning_pill_says_so(int width, int height, Look look)
    {
        using var scene = new Scene(width, height, look, welcome: false);
        scene.Disk.Outcomes.Enqueue(new LeftoverPurge(LeftoverOutcome.Changed));
        var window = scene.Window;

        Press(window.LeftoverRetireButton);
        Settle();
        Press(Part<Button>(window.LeftoverDialog, Dialog.PrimaryButtonPart));
        UiThread.Until(() => !scene.Leftovers.IsConfirming);
        Settle();

        Assert.IsFalse(window.LeftoverDialog.IsOpen);
        Assert.IsFalse(window.LeftoverBanner.IsVisible, "oublié : la bande s'en va");
        Assert.IsFalse(window.LeftoverRemovedMessage.IsOpen);
        var pill = window.LeftoverChangedMessage;
        Assert.IsTrue(pill.IsOpen);
        Assert.IsTrue(pill.IsToast);
        Assert.AreEqual((NotificationSeverity.Warning, LeftoverText.Changed), (pill.Severity, pill.Message));
        Capture(window, $"61-pastille-change-{width}-{Name(look)}", Part<FrameworkElement>(pill, Notification.ToastPillPart));

        // Sa croix la ferme.
        pill.Close();
        Assert.IsFalse(scene.Leftovers.HasChanged);
    }

    [STATestMethod]
    public void Show_in_the_explorer_selects_the_folder_and_keeps_the_banner()
    {
        using var scene = new Scene(1280, 720, Look.Clair, welcome: false);

        Press(scene.Window.LeftoverRevealButton);
        Settle();

        CollectionAssert.AreEqual(new[] { LeftoverConversionsTests.Decrypted.Folder }, scene.Revealed);
        Assert.IsTrue(scene.Window.LeftoverBanner.IsVisible);
    }

    [STATestMethod]
    public void Without_a_folder_left_nothing_shows()
    {
        using var scene = new Scene(1280, 720, Look.Clair, welcome: false, noted: []);

        Assert.IsFalse(scene.Window.LeftoverBanner.IsVisible);
        Assert.IsFalse(scene.Window.LeftoverDialog.IsVisible);
        Assert.IsFalse(scene.Window.LeftoverRemovedMessage.IsOpen || scene.Window.LeftoverChangedMessage.IsOpen);
        Assert.AreEqual(string.Empty, scene.Window.LeftoverAnnounce.Text);
    }

    private static string Name(Look look) => look switch
    {
        Look.Sombre => "sombre",
        Look.Ardoise => "ardoise",
        Look.Contraste => "contraste",
        Look.ContrasteSombre => "contraste-sombre",
        _ => "clair",
    };

    /// <summary>La fenêtre n'est coupée nulle part : sa carte est dans la fenêtre, son titre passe à la ligne, ses boutons sont entiers.</summary>
    private static void AssertWhole(Window window, Dialog dialog)
    {
        var card = Part<FrameworkElement>(dialog, "CardFrame");
        var content = (FrameworkElement)window.Content;
        var top = card.TranslatePoint(default, content).Y;
        Assert.IsGreaterThanOrEqualTo(-0.5, top, "la carte commence dans la fenêtre");
        Assert.IsLessThanOrEqualTo(content.ActualHeight + 0.5, top + card.ActualHeight, "et y finit");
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
    /// L'image de la fenêtre, rendue point pour point ; avec une pastille, posée au bas de la page comme sa fenêtre flottante l'y
    /// pose. Écrite dans le dossier que donne <c>KYFREV_CAPTURES</c>, s'il est donné.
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

    /// <summary>Le fil de l'interface fait ce qui attendait : la mise en page, puis le focus, posé à son tour par le dialogue.</summary>
    private static void Settle()
    {
        TestShell.Flush();
        TestShell.Flush();
    }

    private static T Part<T>(Control control, string name)
        where T : class => (T)control.Template.FindName(name, control);

    /// <summary>Comme un clic, ou un lecteur d'écran : le bouton est invoqué.</summary>
    private static void Press(ButtonBase button) =>
        ((IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke)).Invoke();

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
    /// La fenêtre de kyfRev sur l'accueil ou sur l'espace de travail (« Aujourd'hui »), le dossier d'un déchiffrement coupé noté
    /// sur ce poste, un disque simulé, et la tournée du lancement faite.
    /// </summary>
    private sealed class Scene : IDisposable
    {
        private readonly UiThread _ui = new();
        private readonly TestVaults? _vaults;

        /// <param name="width">La largeur de la fenêtre.</param>
        /// <param name="height">Sa hauteur.</param>
        /// <param name="look">Son thème.</param>
        /// <param name="welcome">L'accueil ; sinon l'espace de travail, sur « Aujourd'hui ».</param>
        /// <param name="activated">La fenêtre est au premier plan : le clavier y est.</param>
        /// <param name="noted">Les dossiers notés ; celui d'un déchiffrement coupé si rien n'est dit.</param>
        /// <param name="unlock">Le déverrouillage d'un coffre chiffré, comme sur la maquette 61A, au lieu de l'accueil.</param>
        /// <param name="shown">
        /// La fenêtre se montre avant la tournée du lancement ; sinon elle reste cachée, comme lancée dans la barre d'état, et
        /// l'essai la montre.
        /// </param>
        public Scene(int width, int height, Look look, bool welcome, bool activated = false, IReadOnlyList<ConversionLeftover>? noted = null, bool unlock = false, bool shown = true)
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
            Leftovers = LeftoverConversionsTests.Model(new LeftoverNotes([.. noted ?? [LeftoverConversionsTests.Decrypted]]), Disk, Revealed.Add);
            Shell.Leftovers = Leftovers;
            if (unlock)
            {
                _vaults = new TestVaults(AppMode.Portable);
                _vaults.CreateEncryptedVault(_vaults.Planned);
                VaultStartup.Run(Shell, _vaults.App.Vaults, _vaults.Picker);
            }
            else if (welcome)
            {
                _vaults = new TestVaults(AppMode.Development);
                Shell.ShowWelcome(new WelcomePageViewModel(_vaults.App.Vaults, _vaults.Picker, new AppState("1.0.0-essai", AppMode.Development, null, null, null), _ => { }));
            }
            Window = new ShellWindow(Shell) { ShowActivated = activated, Left = -10000, Top = -10000, Width = width, Height = height, WindowStartupLocation = WindowStartupLocation.Manual };
            Window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
            if (shown)
            {
                Window.Show();
            }
            else
            {
                // Cachée dans la barre d'état : elle existe, sans paraître.
                new System.Windows.Interop.WindowInteropHelper(Window).EnsureHandle();
            }
            if (activated)
            {
                Window.Activate();
            }
            TestShell.Flush();
            LeftoverConversionsTests.Run(Leftovers.StartAsync());
            LeftoverConversionsWindowTests.Settle();
        }

        public ShellViewModel Shell { get; }

        public ShellWindow Window { get; }

        public LeftoverDisk Disk { get; } = new();

        public LeftoverConversionsViewModel Leftovers { get; }

        public List<string> Revealed { get; } = [];

        public void Dispose()
        {
            if (Window.IsLoaded)
            {
                Window.Close();
            }
            _vaults?.Dispose();
            _ui.Dispose();
        }
    }
}
