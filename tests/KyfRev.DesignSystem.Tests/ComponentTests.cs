using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using KyfRev.DesignSystem.Controls;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.DesignSystem.Tests;

/// <summary>Les composants, mis en page sans fenêtre : modèle appliqué, comportement, accessibilité.</summary>
[TestClass]
public sealed class ComponentTests
{
    [STATestMethod]
    public void A_pill_shows_an_icon_and_its_label_never_the_color_alone()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var pill = new Pill { Kind = PillKind.Overdue, Text = "Retard 4 j" };
        Host.Of(design, pill);

        Assert.AreEqual(Icons.Clock, pill.Glyph);
        Assert.AreEqual("Retard 4 j", Peer(pill).GetName());
        Assert.AreEqual(AutomationControlType.Text, Peer(pill).GetAutomationControlType());
        Assert.AreEqual(nameof(Pill), Peer(pill).GetClassName());
        // Un retard est ambre (avertissement) : le rouge brique est réservé aux erreurs.
        Assert.AreEqual(ThemeColors.For(ThemeKind.Light)[ColorRole.Warning].ToColor(), ((SolidColorBrush)pill.Foreground).Color);
        var glyphs = Enum.GetValues<PillKind>().Select(kind =>
        {
            pill.Kind = kind;
            return pill.Glyph;
        }).ToList();
        Assert.HasCount(glyphs.Count, glyphs.Distinct());
        pill.Kind = PillKind.Reminder;
        Assert.AreEqual(ThemeColors.For(ThemeKind.Light)[ColorRole.PillReminderBackground].ToColor(), ((SolidColorBrush)pill.Background).Color);
    }

    [STATestMethod]
    public void A_card_shows_the_marker_of_what_it_presents()
    {
        var design = new DesignResources(ThemeKind.Dark, reducedMotion: false);
        var card = new Card { Content = "Mitose" };
        Host.Of(design, card);
        var marker = Host.Part<Border>(card, "Marker");
        Assert.AreEqual(Visibility.Collapsed, marker.Visibility);

        foreach (var (kind, role) in new[] { (ItemMarker.Sheet, ColorRole.MarkerSheet), (ItemMarker.Passage, ColorRole.MarkerPassage), (ItemMarker.Reminder, ColorRole.MarkerReminder) })
        {
            card.Marker = kind;
            Assert.AreEqual(Visibility.Visible, marker.Visibility);
            Assert.AreEqual(ThemeColors.For(ThemeKind.Dark)[role].ToColor(), ((SolidColorBrush)marker.Background).Color);
        }
        Assert.AreEqual(ItemMarker.Reminder, card.Marker);
    }

    [STATestMethod]
    public void A_status_text_is_announced_each_time_it_appears_with_its_text_in_place()
    {
        var text = new RecordingStatus { Text = "Avant", Visibility = Visibility.Collapsed };
        var window = InWindow(text);
        try
        {
            Host.Flush();
            Assert.IsEmpty(text.Announced, "caché, il ne dit rien");

            text.Visibility = Visibility.Visible;
            text.Text = "Rien ne correspond.";
            Assert.IsEmpty(text.Announced, "pas avant la mise en page");
            Host.Flush();
            Assert.AreEqual("Rien ne correspond.", text.Announced.Single());

            text.Visibility = Visibility.Collapsed;
            Host.Flush();
            text.Visibility = Visibility.Visible;
            Host.Flush();
            Assert.HasCount(2, text.Announced, "il reparaît : il se redit");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_status_text_that_only_flashes_is_not_announced()
    {
        var text = new RecordingStatus { Text = "Rien ne correspond.", Visibility = Visibility.Collapsed };
        var window = InWindow(text);
        try
        {
            Host.Flush();

            text.Visibility = Visibility.Visible;
            text.Visibility = Visibility.Collapsed;
            Host.Flush();
            Assert.IsEmpty(text.Announced, "le temps qu'une réponse s'installe");

            text.Visibility = Visibility.Visible;
            text.Visibility = Visibility.Collapsed;
            text.Visibility = Visibility.Visible;
            Host.Flush();
            Assert.HasCount(1, text.Announced, "une seule fois, même paru deux fois avant la mise en page");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_status_text_is_a_polite_text_that_keeps_its_style()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var text = new StatusText { Text = "Citation trouvée.", Style = (Style)design.Dictionary["Kyf.Text.Secondary"] };
        var window = InWindow(text);
        try
        {
            Host.Flush();

            Assert.AreEqual(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(text));
            Assert.AreEqual("Citation trouvée.", Peer(text).GetName());
            Assert.AreEqual(AutomationLiveSetting.Polite, Peer(text).GetLiveSetting());
            Assert.AreEqual(AutomationControlType.Text, Peer(text).GetAutomationControlType());
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_notification_is_announced_and_closes()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var notification = new Notification { Title = "Sauvegarde faite", Message = "Le coffre est sauvegardé." };
        Host.Of(design, notification);
        Assert.AreEqual(Icons.Info, notification.Glyph);
        Assert.AreEqual(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(notification));
        Assert.AreEqual("Sauvegarde faite", Peer(notification).GetName());
        Assert.AreEqual("Le coffre est sauvegardé.", Peer(notification).GetHelpText());
        Assert.AreEqual(AutomationControlType.Group, Peer(notification).GetAutomationControlType());
        Assert.AreEqual(nameof(Notification), Peer(notification).GetClassName());

        notification.Severity = NotificationSeverity.Critical;
        Assert.AreEqual(Icons.Error, notification.Glyph);
        Assert.AreEqual(AutomationLiveSetting.Assertive, AutomationProperties.GetLiveSetting(notification));
        notification.Severity = NotificationSeverity.Success;
        Assert.AreEqual(Icons.Success, notification.Glyph);
        notification.Severity = NotificationSeverity.Warning;
        Assert.AreEqual(Icons.Warning, notification.Glyph);

        var closed = 0;
        notification.Closed += (_, _) => closed++;
        var close = Host.Part<Button>(notification, Notification.CloseButtonPart);
        Assert.AreEqual(DesignText.Close, AutomationProperties.GetName(close));
        close.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

        Assert.IsFalse(notification.IsOpen);
        Assert.AreEqual(1, closed);
        Assert.AreEqual(Visibility.Collapsed, notification.Visibility);
        notification.IsClosable = false;
        notification.IsOpen = true;
        Host.Layout((FrameworkElement)notification.Parent);
        Assert.AreEqual(Visibility.Collapsed, close.Visibility);
        Assert.IsFalse(notification.IsClosable);
        Assert.AreEqual("Le coffre est sauvegardé.", notification.Message);
        notification.Title = string.Empty;
        Assert.AreEqual("Le coffre est sauvegardé.", Peer(notification).GetName());
        AutomationProperties.SetName(notification, "Alerte");
        Assert.AreEqual("Alerte", Peer(notification).GetName());
    }

    [STATestMethod]
    public void An_open_dialog_gives_the_focus_to_its_content_then_to_its_buttons()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var field = new TextBox();
        var dialog = new Dialog { Title = "Renommer la fiche", Content = field };
        var host = Host.Of(design, dialog);
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };

        dialog.IsOpen = true;
        Host.Layout(host);
        Host.Flush();

        Assert.AreSame(field, FocusedIn(field), "le premier champ du contenu, pas « Annuler »");
        var secondary = Host.Part<Button>(dialog, Dialog.SecondaryButtonPart);
        var primary = Host.Part<Button>(dialog, Dialog.PrimaryButtonPart);
        Assert.IsTrue(field.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
        Assert.AreSame(secondary, FocusedIn(field), "puis les boutons, dans l'ordre où ils se lisent");
        Assert.IsTrue(secondary.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
        Assert.AreSame(primary, FocusedIn(field));
        Assert.IsTrue(primary.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
        Assert.AreSame(field, FocusedIn(field), "le focus reste dans le dialogue");
        Assert.IsTrue(secondary.TranslatePoint(default, host).Y > field.TranslatePoint(default, host).Y, "les boutons restent sous le contenu");
    }

    [STATestMethod]
    public void Enter_on_a_check_box_does_not_tick_it()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var box = new CheckBox { Content = "Effacer pour de bon" };
        var host = Host.Of(design, box);
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };
        Host.Flush();

        Assert.IsFalse(KeyboardNavigation.GetAcceptsReturn(box), "Entrée va au bouton par défaut");
        box.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent });
        Assert.IsFalse(box.IsChecked, "Entrée ne coche rien par mégarde");
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    [DataRow(ThemeKind.Slate)]
    public void What_cannot_be_undone_shows_and_enter_does_not_trigger_it(ThemeKind theme)
    {
        var design = new DesignResources(theme, reducedMotion: false);
        var dialog = new Dialog { Title = "Supprimer définitivement ?", IsOpen = true };
        Host.Of(design, dialog);
        Host.Flush();
        var button = Host.Part<Button>(dialog, Dialog.PrimaryButtonPart);
        Assert.IsTrue(button.IsDefault);
        Assert.IsFalse(dialog.IsDestructive);

        dialog.IsDestructive = true;
        Host.Flush();

        Assert.IsTrue(dialog.IsDestructive);
        Assert.IsFalse(button.IsDefault);
        var text = (SolidColorBrush)button.Foreground;
        var ground = (SolidColorBrush)button.Background;
        Assert.IsGreaterThanOrEqualTo(4.5, new TokenColor(text.Color.A, text.Color.R, text.Color.G, text.Color.B).ContrastWith(new TokenColor(ground.Color.A, ground.Color.R, ground.Color.G, ground.Color.B)));
        Assert.AreEqual(ThemeColors.For(theme)[ColorRole.CriticalBackground], new TokenColor(ground.Color.A, ground.Color.R, ground.Color.G, ground.Color.B));

        dialog.IsDestructive = false;
        Host.Flush();

        Assert.IsTrue(button.IsDefault);
    }

    [STATestMethod]
    public void The_primary_button_of_a_dialog_can_wait()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var dialog = new Dialog { Title = "Importer", IsOpen = true };
        Host.Of(design, dialog);
        Host.Flush();
        var button = Host.Part<Button>(dialog, Dialog.PrimaryButtonPart);
        Assert.IsTrue(dialog.IsPrimaryEnabled);
        Assert.IsTrue(button.IsEnabled);

        dialog.IsPrimaryEnabled = false;
        Host.Flush();

        Assert.IsFalse(button.IsEnabled);
        Assert.IsTrue(Host.Part<Button>(dialog, Dialog.SecondaryButtonPart).IsEnabled, "on peut toujours renoncer");
    }

    [STATestMethod]
    public void While_a_dialog_works_the_focus_waits_where_enter_does_nothing_and_comes_back_at_the_end()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var field = new TextBox();
        var dialog = new Dialog { Title = "Importer", Content = field };
        var host = Host.Of(design, dialog);
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };
        dialog.IsOpen = true;
        Host.Layout(host);
        Host.Flush();
        var secondary = Host.Part<Button>(dialog, Dialog.SecondaryButtonPart);
        var primary = Host.Part<Button>(dialog, Dialog.PrimaryButtonPart);
        Assert.AreSame(field, FocusedIn(field));
        var closed = new List<DialogChoice>();
        dialog.Closed += (_, e) => closed.Add(e.Choice);

        dialog.IsWorking = true;
        field.IsEnabled = false;
        dialog.IsPrimaryEnabled = false;
        Host.Flush();

        Assert.AreSame(secondary, FocusedIn(secondary), "ce qui avait le focus est désactivé : il reste dans le dialogue");
        Press(secondary, source, Key.Enter);
        Assert.IsEmpty(closed, "un second appui sur Entrée ne met pas fin au dialogue");
        Assert.IsTrue(dialog.IsOpen);

        dialog.IsWorking = false;
        field.IsEnabled = true;
        dialog.IsPrimaryEnabled = true;
        Host.Flush();

        Assert.AreSame(primary, FocusedIn(primary), "le travail fini, Entrée vaut de nouveau le bouton principal");
        Press(primary, source, Key.Enter);
        CollectionAssert.AreEqual(new[] { DialogChoice.Primary }, closed);
    }

    [STATestMethod]
    public void When_the_work_of_a_destructive_dialog_ends_the_focus_stays_on_cancel_and_enter_does_not_erase()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var dialog = new Dialog { Title = "Retirer ce dossier ?", Content = "Ses fichiers seront effacés pour de bon.", PrimaryButtonText = "Retirer", IsDestructive = true };
        var host = Host.Of(design, dialog);
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };
        dialog.IsOpen = true;
        Host.Layout(host);
        Host.Flush();
        var secondary = Host.Part<Button>(dialog, Dialog.SecondaryButtonPart);
        Assert.AreSame(secondary, FocusedIn(secondary), "à l'ouverture, « Annuler » : rien d'autre ne prend le focus");
        var closed = new List<DialogChoice>();
        dialog.Closed += (_, e) => closed.Add(e.Choice);

        // Un essai qui échoue : le travail commence, puis finit, la fenêtre restant ouverte.
        dialog.IsWorking = true;
        dialog.IsPrimaryEnabled = false;
        Host.Flush();
        Assert.AreSame(secondary, FocusedIn(secondary));
        dialog.IsWorking = false;
        dialog.IsPrimaryEnabled = true;
        Host.Flush();

        Assert.AreSame(secondary, FocusedIn(secondary), "le travail fini, le focus reste sur « Annuler », pas sur ce qui efface");
        Press((UIElement)FocusedIn(secondary)!, source, Key.Enter);
        CollectionAssert.DoesNotContain(closed, DialogChoice.Primary, "Entrée ne relance pas l'effacement");
    }

    [STATestMethod]
    public void A_dialog_that_cannot_give_the_focus_to_its_button_gives_it_to_its_content()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var field = new TextBox();
        var dialog = new Dialog { Title = "Importer", Content = field, IsPrimaryEnabled = false, IsWorking = true, SecondaryButtonText = string.Empty };
        var host = Host.Of(design, dialog);
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };
        dialog.IsOpen = true;
        Host.Layout(host);
        Host.Flush();
        var other = Host.Part<Button>(dialog, Dialog.PrimaryButtonPart);
        Assert.IsFalse(other.IsEnabled);

        dialog.IsWorking = false;
        Host.Flush();

        Assert.AreSame(field, FocusedIn(field));

        dialog.IsOpen = false;
        dialog.IsWorking = true;
        dialog.IsOpen = true;
        dialog.IsOpen = false;
        Host.Flush();
        Assert.IsFalse(dialog.IsOpen, "fermé entre-temps, il ne reprend pas le focus");
    }

    [STATestMethod]
    public void A_notification_asked_to_is_brought_into_view_when_it_appears()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var plain = new Notification { Message = "Sans plus.", IsOpen = false };
        var result = new Notification { Message = "Fichier créé.", IsOpen = false, ScrollsIntoView = true };
        var content = new StackPanel { Children = { new Border { Height = 900 }, plain, new Border { Height = 900 }, result } };
        var scroller = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var host = Host.Of(design, scroller);
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };
        Host.Layout(host);
        Host.Flush();

        plain.IsOpen = true;
        Host.Flush();
        Assert.AreEqual(0, scroller.VerticalOffset, "seulement si elle le demande");

        result.IsOpen = true;
        Host.Flush();
        var top = result.TranslatePoint(default, scroller).Y;
        Assert.IsGreaterThanOrEqualTo(-0.5, top);
        Assert.IsLessThanOrEqualTo(scroller.ViewportHeight + 0.5, top + result.ActualHeight);

        result.IsOpen = false;
        result.IsOpen = true;
        result.IsOpen = false;
        Host.Flush();
        Wait(() => !result.IsLeaving);
        Assert.IsFalse(result.IsVisible, "refermée entre-temps, elle ne fait plus rien");
    }

    [STATestMethod]
    public void A_dialog_closes_with_the_chosen_button_or_escape()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var dialog = new Dialog { Title = "Mettre à la corbeille ?", Content = "La fiche reste récupérable.", PrimaryButtonText = "Mettre à la corbeille" };
        Host.Of(design, dialog);
        Assert.AreEqual(Visibility.Collapsed, dialog.Visibility);
        Assert.AreEqual(DesignText.Cancel, dialog.SecondaryButtonText);
        Assert.AreEqual("Mettre à la corbeille ?", Peer(dialog).GetName());
        Assert.AreEqual(AutomationControlType.Pane, Peer(dialog).GetAutomationControlType());
        Assert.AreEqual(nameof(Dialog), Peer(dialog).GetClassName());
        Assert.IsTrue(Peer(dialog).IsDialog());

        var choices = new List<DialogChoice>();
        dialog.Closed += (_, e) => choices.Add(e.Choice);
        dialog.IsOpen = true;
        Host.Flush();
        Assert.AreEqual(Visibility.Visible, dialog.Visibility);
        Host.Part<Button>(dialog, Dialog.PrimaryButtonPart).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.IsFalse(dialog.IsOpen);

        dialog.IsOpen = true;
        Host.Part<Button>(dialog, Dialog.SecondaryButtonPart).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

        dialog.IsOpen = true;
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai"));
        dialog.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Escape) { RoutedEvent = Keyboard.KeyDownEvent });
        dialog.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Escape) { RoutedEvent = Keyboard.KeyDownEvent });

        CollectionAssert.AreEqual(new[] { DialogChoice.Primary, DialogChoice.Secondary, DialogChoice.None }, choices);
        Assert.AreEqual("Mettre à la corbeille", dialog.PrimaryButtonText);
        Assert.AreEqual("Mettre à la corbeille ?", dialog.Title);
        dialog.SecondaryButtonText = string.Empty;
        dialog.IsOpen = true;
        Host.Layout((FrameworkElement)dialog.Parent);
        Assert.AreEqual(Visibility.Collapsed, Host.Part<Button>(dialog, Dialog.SecondaryButtonPart).Visibility);
    }

    [STATestMethod]
    public void Closing_keeps_a_one_way_binding_of_is_open()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var source = new Switch { IsOn = true };
        var dialog = new Dialog { Title = "Recommencer à J0 ?", PrimaryButtonText = "Recommencer", DataContext = source };
        var notification = new Notification { Message = "Fiche archivée.", DataContext = source };
        foreach (var (control, property) in new (FrameworkElement, DependencyProperty)[] { (dialog, Dialog.IsOpenProperty), (notification, Notification.IsOpenProperty) })
        {
            control.SetBinding(property, new System.Windows.Data.Binding(nameof(Switch.IsOn)) { Mode = System.Windows.Data.BindingMode.OneWay });
        }
        Host.Of(design, dialog);
        Host.Of(design, notification);

        dialog.Close(DialogChoice.Primary);
        notification.Close();
        Assert.IsFalse(dialog.IsOpen);
        Assert.IsFalse(notification.IsOpen);

        // La source dit encore « ouvert » ; quand elle change, la liaison suit toujours.
        source.IsOn = false;
        source.IsOn = true;
        Assert.IsTrue(dialog.IsOpen);
        Assert.IsTrue(notification.IsOpen);
    }

    [STATestMethod]
    public void An_empty_state_offers_its_action()
    {
        var action = new Button { Content = "Créer une fiche" };
        var empty = new EmptyState { Title = "Aucune fiche", Description = "Créez votre première fiche.", Action = action, Glyph = Icons.Document };
        Host.Of(new DesignResources(ThemeKind.Light, reducedMotion: false), empty);

        Assert.AreSame(action, empty.Action);
        Assert.AreEqual("Aucune fiche", Peer(empty).GetName());
        Assert.AreEqual("Créez votre première fiche.", Peer(empty).GetHelpText());
        Assert.AreEqual(AutomationControlType.Group, Peer(empty).GetAutomationControlType());
        Assert.AreEqual(nameof(EmptyState), Peer(empty).GetClassName());
        Assert.IsTrue(action.IsVisible || action.ActualWidth > 0);
        Assert.AreEqual("Aucune fiche", empty.Title);
        Assert.AreEqual("Créez votre première fiche.", empty.Description);
        Assert.AreEqual(Icons.Document, empty.Glyph);
    }

    [STATestMethod]
    public void A_skeleton_stays_still_when_animations_are_reduced()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var skeleton = new Skeleton { Height = 16 };
        Host.Of(design, skeleton);
        Assert.IsTrue(skeleton.IsAnimated);
        Assert.AreEqual(DesignText.Loading, Peer(skeleton).GetName());
        Assert.AreEqual(AutomationControlType.Text, Peer(skeleton).GetAutomationControlType());
        Assert.AreEqual(nameof(Skeleton), Peer(skeleton).GetClassName());

        design.ReducedMotion = true;

        Assert.IsFalse(skeleton.IsAnimated);
    }

    [STATestMethod]
    public void A_hidden_skeleton_stops_pulsing()
    {
        var skeleton = new Skeleton { Height = 16 };
        var window = new Window { Content = Host.Of(new DesignResources(ThemeKind.Light, reducedMotion: false), skeleton), Left = -10000, Top = -10000, Width = 500, Height = 400, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        try
        {
            Host.Flush();
            var block = (Border)skeleton.Template.FindName("Block", skeleton);
            Assert.IsTrue(block.HasAnimatedProperties, "à l'écran, il pulse");

            // Caché une fois la lecture finie : son horloge s'arrête, et le rendu avec elle.
            skeleton.Visibility = Visibility.Collapsed;
            Host.Flush();
            Assert.IsFalse(block.HasAnimatedProperties);

            skeleton.Visibility = Visibility.Visible;
            Host.Flush();
            Assert.IsTrue(block.HasAnimatedProperties, "montré de nouveau, il reprend");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_long_check_box_label_wraps_instead_of_being_cut()
    {
        var label = new TextBlock { Text = "Un libellé assez long pour ne pas tenir sur une seule ligne de cette largeur", TextWrapping = TextWrapping.Wrap };
        var box = new CheckBox { Content = label };
        Host.Of(new DesignResources(ThemeKind.Light, reducedMotion: false), box, width: 200);

        Assert.IsLessThanOrEqualTo(200, box.ActualWidth);
        Assert.IsLessThan(200, label.ActualWidth, "le libellé garde la place de la case");
        Assert.IsGreaterThan(label.FontSize * 2, label.ActualHeight, "il passe à la ligne");
    }

    [STATestMethod]
    public void A_field_of_several_lines_keeps_its_text_off_the_edge()
    {
        var single = new TextBox();
        var several = new TextBox { AcceptsReturn = true };
        Host.Of(new DesignResources(ThemeKind.Light, reducedMotion: false), new StackPanel { Children = { single, several } });

        Assert.AreEqual(0, single.Padding.Top);
        Assert.AreEqual(8, several.Padding.Top);
    }

    [STATestMethod]
    public void Typed_text_starts_where_the_placeholder_does()
    {
        var field = new TextBox();
        Field.SetPlaceholder(field, "Rechercher une fiche");
        var host = Host.Of(new DesignResources(ThemeKind.Light, reducedMotion: false), field);
        var placeholder = Host.Part<TextBlock>(field, "Placeholder");
        var start = placeholder.TranslatePoint(new Point(placeholder.Padding.Left, 0), field).X;

        field.Text = "Mitose";
        Host.Layout(host);

        Assert.AreEqual(start, field.GetRectFromCharacterIndex(0).Left, 1, "le texte ne saute pas à la première frappe");
    }

    [STATestMethod]
    public void A_field_shows_its_placeholder_while_empty()
    {
        var field = new TextBox();
        Field.SetPlaceholder(field, "Rechercher une fiche");
        Host.Of(new DesignResources(ThemeKind.Light, reducedMotion: false), field);
        var placeholder = Host.Part<TextBlock>(field, "Placeholder");

        Assert.AreEqual(Visibility.Visible, placeholder.Visibility);
        Assert.AreEqual("Rechercher une fiche", placeholder.Text);
        Assert.AreEqual("Rechercher une fiche", AutomationProperties.GetHelpText(field));
        field.Text = "Mitose";
        Assert.AreEqual(Visibility.Collapsed, placeholder.Visibility);
        Assert.AreEqual("Rechercher une fiche", Field.GetPlaceholder(field));
        Assert.ThrowsExactly<ArgumentNullException>(() => Field.GetPlaceholder(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => Field.SetPlaceholder(null!, "x"));
    }

    [STATestMethod]
    public void A_closed_dialog_gives_the_focus_back_to_what_held_it()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var opener = new Button { Content = "Ouvrir" };
        var other = new Button { Content = "Autre" };
        var dialog = new Dialog { Title = "Renommer", Content = new TextBox() };
        var content = new Grid { Children = { new StackPanel { Children = { opener, other } }, dialog } };
        var window = new Window { Content = content, Resources = design.Dictionary, ShowActivated = true, Left = -10000, Top = -10000, Width = 480, Height = 320, WindowStartupLocation = WindowStartupLocation.Manual };
        window.Show();
        window.Activate();
        Host.Flush();
        try
        {
            Assert.IsTrue(opener.Focus());
            dialog.IsOpen = true;
            Host.Flush();
            Assert.IsTrue(dialog.IsKeyboardFocusWithin);

            // Un refus referme puis rouvre aussitôt : ce d'où l'on vient reste retenu.
            dialog.Close(DialogChoice.Primary);
            dialog.IsOpen = true;
            Host.Flush();
            Assert.IsTrue(dialog.IsKeyboardFocusWithin);

            dialog.Close(DialogChoice.Primary);
            Host.Flush();
            Assert.IsTrue(opener.IsKeyboardFocused);

            // Le focus déjà ailleurs y reste.
            dialog.IsOpen = true;
            Host.Flush();
            dialog.IsOpen = false;
            Assert.IsTrue(other.Focus());
            Host.Flush();
            Assert.IsTrue(other.IsKeyboardFocused);

            // Ce qui tenait le focus a disparu : rien à lui rendre, sans erreur.
            Assert.IsTrue(other.Focus());
            dialog.IsOpen = true;
            Host.Flush();
            other.Visibility = Visibility.Collapsed;
            dialog.Close(DialogChoice.None);
            Host.Flush();
            Assert.IsFalse(other.IsKeyboardFocused);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_live_text_declares_itself_to_the_screen_reader()
    {
        var text = new LiveText { Text = "Ce jour-là : 3 révisions." };
        Host.Of(new DesignResources(ThemeKind.Light, reducedMotion: false), text);

        Assert.AreEqual(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(text));
        Assert.AreEqual(AutomationLiveSetting.Polite, Peer(text).GetLiveSetting());
        Assert.AreEqual("Ce jour-là : 3 révisions.", Peer(text).GetName());
        Assert.AreEqual(nameof(LiveText), Peer(text).GetClassName());
        Assert.IsTrue(Peer(text).IsControlElement());

        text.Text = "Un autre jour.";
        Assert.AreEqual("Un autre jour.", Peer(text).GetName());
    }

    private static AutomationPeer Peer(UIElement element) => UIElementAutomationPeer.CreatePeerForElement(element);

    /// <summary>Une fenêtre hors de l'écran : seul un élément dans une vraie fenêtre est visible.</summary>
    private static Window InWindow(UIElement element)
    {
        var window = new Window { Content = element, Left = -10000, Top = -10000, Width = 300, Height = 200, ShowActivated = false };
        window.Show();
        return window;
    }

    /// <summary>Note ce qui serait annoncé : sans lecteur d'écran, UI Automation n'écoute rien.</summary>
    private sealed class RecordingStatus : StatusText
    {
        public List<string> Announced { get; } = [];

        protected override void Announce()
        {
            base.Announce();
            Announced.Add(Text);
        }
    }

    /// <summary>L'élément qui a le focus dans la portée de <paramref name="element"/>.</summary>
    private static IInputElement? FocusedIn(DependencyObject element) => FocusManager.GetFocusedElement(FocusManager.GetFocusScope(element));

    private static void Press(UIElement element, PresentationSource source, Key key) =>
        element.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });

    [STATestMethod]
    public void A_selected_list_item_is_filled_and_bold_never_the_color_alone()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var list = new ListBox { ItemsSource = new[] { "Aujourd'hui", "Fiches" } };
        Host.Of(design, list);
        var item = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(1);
        var row = Host.Part<Border>(item, "Row");
        Assert.AreEqual(FontWeights.Normal, item.FontWeight);

        list.SelectedIndex = 1;

        Assert.AreEqual(FontWeights.SemiBold, item.FontWeight);
        Assert.AreEqual(ThemeColors.For(ThemeKind.Light)[ColorRole.NavigationActiveBackground].ToColor(), ((SolidColorBrush)row.Background).Color);
        Assert.AreEqual(ThemeColors.For(ThemeKind.Light)[ColorRole.NavigationActiveText].ToColor(), ((SolidColorBrush)item.Foreground).Color);
        Assert.AreSame(design.Dictionary["Kyf.FocusVisual.Inset"], item.FocusVisualStyle);
        Assert.IsGreaterThanOrEqualTo(44.0, item.MinHeight);
    }

    [STATestMethod]
    public void A_decorative_icon_stays_out_of_the_screen_reader()
    {
        var icon = new Icon { Text = Icons.Search };
        Host.Of(new DesignResources(ThemeKind.Light, reducedMotion: false), icon);

        Assert.IsFalse(Peer(icon).IsControlElement());
        Assert.IsFalse(Peer(icon).IsContentElement());
        Assert.AreEqual(16.0, icon.FontSize);
    }

    [STATestMethod]
    public void Every_control_shows_its_focus()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var ring = (Style)design.Dictionary["Kyf.FocusVisual"];
        var inset = (Style)design.Dictionary["Kyf.FocusVisual.Inset"];
        var button = new Button { Content = "Valider" };
        var item = new MenuItem { Header = "Ouvrir" };
        var panel = new StackPanel { Children = { button, new Menu { Items = { item } } } };
        Host.Of(design, panel);

        Assert.AreSame(ring, button.FocusVisualStyle);
        Assert.AreSame(inset, item.FocusVisualStyle);
        Assert.AreEqual(40.0, button.MinHeight);
    }

    [STATestMethod]
    public void An_adaptive_row_keeps_its_text_readable_or_stacks_it_first()
    {
        var leading = new Border { Width = 200, Height = 20 };
        var main = new TextBlock { Text = "Étape attendue : J3, en retard de dix jours", TextWrapping = TextWrapping.Wrap };
        var trailing = new Border { Width = 300, Height = 30 };
        AdaptiveRow.SetPart(leading, AdaptiveRowPart.Leading);
        AdaptiveRow.SetPart(trailing, AdaptiveRowPart.Trailing);
        var row = new AdaptiveRow { MainMinWidth = 200 };
        row.Children.Add(leading);
        row.Children.Add(main);
        row.Children.Add(trailing);
        Assert.AreEqual(AdaptiveRowPart.Main, AdaptiveRow.GetPart(main), "le texte par défaut");

        void Lay(double width)
        {
            row.Measure(new Size(width, double.PositiveInfinity));
            row.Arrange(new Rect(0, 0, width, row.DesiredSize.Height));
        }

        Lay(1000);
        Assert.IsFalse(row.IsStacked);
        Assert.AreEqual(1000 - 200 - 300 - 32, main.ActualWidth, 0.5, "le texte prend ce qui reste");
        Assert.AreEqual(700, VisualTreeHelper.GetOffset(trailing).X, 0.5, "ce qui suit est calé à droite");

        Lay(700);
        Assert.IsTrue(row.IsStacked, "168 pixels pour le texte : moins que les 200 qu'il doit garder");
        Assert.AreEqual(0, VisualTreeHelper.GetOffset(main).Y, "le texte d'abord");
        Assert.AreEqual(main.DesiredSize.Height + 12, VisualTreeHelper.GetOffset(leading).Y, 0.5);
        Assert.IsGreaterThan(VisualTreeHelper.GetOffset(leading).Y, VisualTreeHelper.GetOffset(trailing).Y);
        Assert.AreEqual(700, main.ActualWidth, 0.5);

        trailing.Visibility = Visibility.Collapsed;
        Lay(700);
        Assert.IsFalse(row.IsStacked, "sans ce qui suit, le texte a de nouveau sa place");

        row.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Assert.IsFalse(row.IsStacked, "sans limite de largeur, tout tient sur une ligne");
    }

    [STATestMethod]
    public void The_quick_actions_share_a_row_above_the_list()
    {
        var panel = new ActionMenuPanel();
        var (first, second) = (new Border { Width = 60, Height = 50, HorizontalAlignment = HorizontalAlignment.Left }, new Border { Width = 100, Height = 40, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top });
        ActionMenuPanel.SetIsQuick(first, true);
        ActionMenuPanel.SetIsQuick(second, true);
        var hidden = new Border { Width = 500, Height = 500, Visibility = Visibility.Collapsed };
        ActionMenuPanel.SetIsQuick(hidden, true);
        var (rule, entry) = (new Border { Height = 1 }, new Border { Width = 120, Height = 40 });
        foreach (var child in new[] { first, rule, second, hidden, entry })
        {
            panel.Children.Add(child);
        }

        panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

        Assert.AreEqual(new Size(200, 91), panel.DesiredSize, "deux cases de la largeur de la plus grande, puis la liste");

        panel.Arrange(new Rect(new Size(300, 91)));

        Assert.AreEqual(new Point(0, 0), first.TranslatePoint(new Point(0, 0), panel));
        Assert.AreEqual(150, second.TranslatePoint(new Point(0, 0), panel).X, 0.01);
        Assert.AreEqual(0, second.TranslatePoint(new Point(0, 0), panel).Y, 0.01, "dans la même rangée, quel que soit l'ordre");
        Assert.AreEqual(50, rule.TranslatePoint(new Point(0, 0), panel).Y, 0.01);
        Assert.AreEqual(51, entry.TranslatePoint(new Point(0, 0), panel).Y, 0.01);
        Assert.ThrowsExactly<ArgumentNullException>(() => ActionMenuPanel.GetIsQuick(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => ActionMenuPanel.SetIsQuick(null!, true));
    }

    [STATestMethod]
    public void A_menu_without_quick_action_is_a_plain_pile()
    {
        var panel = new ActionMenuPanel();
        var (first, second) = (new Border { Width = 60, Height = 30 }, new Border { Width = 100, Height = 40 });
        panel.Children.Add(first);
        panel.Children.Add(second);

        panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        panel.Arrange(new Rect(panel.DesiredSize));

        Assert.AreEqual(new Size(100, 70), panel.DesiredSize);
        Assert.AreEqual(30, second.TranslatePoint(new Point(0, 0), panel).Y, 0.01);
    }

    [STATestMethod]
    public void A_text_field_has_its_own_menu_with_the_clipboard_on_top()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var (one, two) = (new TextBox(), new TextBox());
        Host.Of(design, new StackPanel { Children = { one, two } });
        Assert.IsNull(one.ContextMenu, "un menu n'existe que pour un champ chargé");
        foreach (var field in new[] { one, two })
        {
            field.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        }

        var menu = one.ContextMenu;

        Assert.IsNotNull(menu);
        Assert.IsNotNull(two.ContextMenu);
        Assert.AreNotSame(menu, two.ContextMenu, "à chaque champ le sien");
        menu.Resources.MergedDictionaries.Add(design.Dictionary);
        var items = menu.Items.OfType<MenuItem>().ToList();
        CollectionAssert.AreEqual(new[] { DesignText.Cut, DesignText.Copy, DesignText.Paste, DesignText.SelectAll }, items.Select(item => (string)item.Header).ToList());
        Assert.AreEqual(ApplicationCommands.Cut, items[0].Command);
        Assert.AreEqual(ApplicationCommands.Copy, items[1].Command);
        Assert.AreEqual(ApplicationCommands.Paste, items[2].Command);
        Assert.AreEqual(ApplicationCommands.SelectAll, items[3].Command);
        Assert.IsTrue(ActionMenuPanel.GetIsQuick(items[0]));
        Assert.IsFalse(ActionMenuPanel.GetIsQuick(items[3]));
    }

    [STATestMethod]
    public void A_password_field_has_a_menu_that_only_pastes()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var password = new PasswordBox();
        Host.Of(design, password);
        Assert.IsNull(password.ContextMenu, "un menu n'existe que pour un champ chargé");

        password.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));

        var item = password.ContextMenu!.Items.OfType<MenuItem>().Single();
        Assert.AreEqual(ApplicationCommands.Paste, item.Command, "rien ne se coupe ni ne se copie d'un mot de passe");
        Assert.AreEqual(DesignText.Paste, item.Header);

        // Un menu donné reste.
        var own = new ContextMenu();
        var given = new PasswordBox { ContextMenu = own };
        Host.Of(design, given);
        given.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        Assert.AreSame(own, given.ContextMenu);
    }

    [STATestMethod]
    public void A_field_keeps_the_menu_it_was_given()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var own = new ContextMenu();
        var field = new TextBox { ContextMenu = own };
        Host.Of(design, field);

        field.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));

        Assert.AreSame(own, field.ContextMenu);
    }

    [STATestMethod]
    public void The_tools_have_their_own_row_under_the_quick_actions()
    {
        var panel = new ActionMenuPanel();
        var (quick, tool, otherTool, entry) = (new Border { Height = 50 }, new Border { Width = 40, Height = 36 }, new Border { Width = 40, Height = 36 }, new Border { Height = 40 });
        ActionMenuPanel.SetIsQuick(quick, true);
        ActionMenuPanel.SetIsTool(tool, true);
        ActionMenuPanel.SetIsTool(otherTool, true);
        foreach (var child in new[] { entry, tool, quick, otherTool })
        {
            panel.Children.Add(child);
        }

        panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        panel.Arrange(new Rect(new Size(200, panel.DesiredSize.Height)));

        Assert.AreEqual(126d, panel.DesiredSize.Height);
        Assert.AreEqual(0, quick.TranslatePoint(new Point(0, 0), panel).Y, 0.01);
        Assert.AreEqual(50, tool.TranslatePoint(new Point(0, 0), panel).Y, 0.01);
        Assert.AreEqual(50, otherTool.TranslatePoint(new Point(0, 0), panel).Y, 0.01);
        Assert.AreEqual(86, entry.TranslatePoint(new Point(0, 0), panel).Y, 0.01);
        Assert.IsTrue(ActionMenuPanel.GetIsTool(tool));
        Assert.ThrowsExactly<ArgumentNullException>(() => ActionMenuPanel.GetIsTool(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => ActionMenuPanel.SetIsTool(null!, true));
    }

    [STATestMethod]
    public void What_can_be_clicked_shows_the_hand()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var tab = new ToggleButton();
        tab.SetResourceReference(FrameworkElement.StyleProperty, "Kyf.Button.Tab");
        var tool = new MenuItem { Icon = new Icon { Text = Icons.Bold } };
        tool.SetResourceReference(FrameworkElement.StyleProperty, "Kyf.MenuItem.Tool");
        var quick = new MenuItem { Header = "Ouvrir" };
        quick.SetResourceReference(FrameworkElement.StyleProperty, "Kyf.MenuItem.Quick");
        var clickable = new Control[] { new Button(), new ToggleButton(), tab, new CheckBox(), new ComboBox(), new ListBoxItem(), new MenuItem(), tool, quick };
        var host = new StackPanel();
        foreach (var control in clickable)
        {
            host.Children.Add(control);
        }
        Host.Of(design, host);

        foreach (var control in clickable)
        {
            Assert.AreEqual(Cursors.Hand, control.Cursor, control.GetType().Name);
        }

        // Un outil du menu dont la mise en forme est déjà là ressort : son fond et sa couleur changent.
        tool.ApplyTemplate();
        var cell = (Border)tool.Template.FindName("Cell", tool);
        var (restBackground, restText) = (cell.Background, tool.Foreground);
        tool.IsChecked = true;
        Assert.AreSame(design.Dictionary["Kyf.Brush.NavigationActiveBackground"], cell.Background);
        Assert.AreSame(design.Dictionary["Kyf.Brush.NavigationActiveText"], tool.Foreground);
        tool.IsChecked = false;
        Assert.AreSame(restBackground, cell.Background);
        Assert.AreSame(restText, tool.Foreground);
    }

    [STATestMethod]
    public void A_tab_has_a_rounded_hover_and_a_straight_line()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var tab = new ToggleButton { Content = "Général", IsChecked = true };
        tab.SetResourceReference(FrameworkElement.StyleProperty, "Kyf.Button.Tab");
        Host.Of(design, tab);
        var colors = ThemeColors.For(ThemeKind.Light);

        var chrome = Host.Part<Border>(tab, "Chrome");
        var line = Host.Part<Border>(tab, "Line");

        Assert.AreEqual(new CornerRadius(Radii.Control), chrome.CornerRadius, "comme tous les survols de l'application");
        Assert.AreEqual(new CornerRadius(0), line.CornerRadius);
        Assert.AreEqual(colors[ColorRole.Primary].ToColor(), ((SolidColorBrush)line.Background).Color);
        tab.IsEnabled = false;
        Host.Layout(tab.Parent as FrameworkElement ?? tab);
        Assert.AreEqual(0.5, Host.Part<Grid>(tab, "Root").Opacity, 0.01);
    }

    [STATestMethod]
    public void A_quick_action_shows_its_icon_and_label_and_answers_the_pointer()
    {
        var design = new DesignResources(ThemeKind.Dark, reducedMotion: false);
        var quick = new MenuItem { Header = "Ouvrir", Icon = new Icon { Text = Icons.Document } };
        quick.SetResourceReference(FrameworkElement.StyleProperty, "Kyf.MenuItem.Quick");
        var host = Host.Of(design, quick);

        Assert.IsTrue(ActionMenuPanel.GetIsQuick(quick));
        quick.IsEnabled = false;
        Host.Layout(host);
        Assert.AreEqual(0.5, ((Border)VisualTreeHelper.GetChild(quick, 0)).Opacity, 0.01);
    }

    [STATestMethod]
    public void A_choice_list_shows_the_member_it_is_told_to()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var choices = new ComboBox { ItemsSource = new[] { new KeyValuePair<int, string>(1, "Clair") }, DisplayMemberPath = "Value", SelectedIndex = 0 };
        Host.Of(design, choices);

        CollectionAssert.Contains(Texts(choices).Select(text => text.Text).ToList(), "Clair");

        static IEnumerable<TextBlock> Texts(DependencyObject root)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is TextBlock text)
                {
                    yield return text;
                }
                foreach (var nested in Texts(child))
                {
                    yield return nested;
                }
            }
        }
    }

    [STATestMethod]
    public void A_choice_list_follows_the_dark_theme()
    {
        var design = new DesignResources(ThemeKind.Dark, reducedMotion: false);
        var choices = new ComboBox { ItemsSource = new[] { "Hortense", "Zira" }, SelectedIndex = 0 };
        Host.Of(design, choices);
        var colors = ThemeColors.For(ThemeKind.Dark);

        var frame = Host.Part<Border>(Host.Part<ToggleButton>(choices, "Toggle"), "Frame");

        Assert.AreEqual(colors[ColorRole.Surface].ToColor(), ((SolidColorBrush)frame.Background).Color);
        Assert.AreEqual(colors[ColorRole.Text].ToColor(), ((SolidColorBrush)choices.Foreground).Color);
        Assert.AreSame(design.Dictionary["Kyf.FocusVisual"], choices.FocusVisualStyle);
        Assert.IsGreaterThanOrEqualTo(40.0, choices.MinHeight);
    }

    [STATestMethod]
    public void The_focus_ring_of_a_row_stays_inside_the_row()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var ring = new Control { Style = (Style)design.Dictionary["Kyf.FocusVisual.Inset"] };
        Host.Of(design, ring);

        var drawn = (FrameworkElement)VisualTreeHelper.GetChild(ring, 0);

        Assert.AreEqual(default, drawn.Margin);
        Assert.AreEqual(design.Dictionary["Kyf.Radius.Control"], ((Border)drawn).CornerRadius);
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    [DataRow(ThemeKind.Slate)]
    public void An_active_tool_is_outlined_so_it_shows_on_the_ribbon_in_both_themes(ThemeKind theme)
    {
        var design = new DesignResources(theme, reducedMotion: false);
        var tool = new Button { Content = "G", Tag = true };
        var toggle = new ToggleButton { Content = "Plan", IsChecked = true };
        var resting = new Button { Content = "I", Tag = false };
        var panel = new StackPanel { Children = { tool, toggle, resting } };
        Host.Of(design, panel);
        foreach (var button in new ButtonBase[] { tool, toggle, resting })
        {
            button.Style = (Style)design.Dictionary["Kyf.Button.Tool"];
        }
        Host.Flush();

        var colors = ThemeColors.For(theme);
        var ribbon = colors[ColorRole.SurfaceAlt];
        foreach (var active in new ButtonBase[] { tool, toggle })
        {
            var outline = ((SolidColorBrush)active.BorderBrush).Color;
            Assert.AreEqual(colors[ColorRole.Primary].ToColor(), outline, "le contour de la couleur principale");
            Assert.AreEqual(new Thickness(1), active.BorderThickness);
            Assert.IsGreaterThanOrEqualTo(ContrastRequirements.Graphic, colors[ColorRole.Primary].ContrastWith(ribbon), "il se voit sur le fond du ruban");
            Assert.AreEqual(colors[ColorRole.NavigationActiveBackground].ToColor(), ((SolidColorBrush)active.Background).Color);
        }
        // Le fond seul ne suffisait pas : en clair, il est presque celui du ruban.
        Assert.IsLessThan(ContrastRequirements.Graphic, colors[ColorRole.NavigationActiveBackground].ContrastWith(ribbon));
        Assert.AreEqual(Colors.Transparent, ((SolidColorBrush)resting.BorderBrush).Color, "au repos, rien");
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    [DataRow(ThemeKind.Slate)]
    public void A_switch_and_a_row_of_choices_show_their_state_in_both_themes(ThemeKind theme)
    {
        var design = new DesignResources(theme, reducedMotion: false);
        var off = new CheckBox();
        var on = new CheckBox { IsChecked = true, Content = "Papier" };
        var choices = new ListBox { ItemsSource = new[] { "Comme Windows", "Clair", "Sombre" }, SelectedIndex = 1 };
        var panel = new StackPanel { Width = 600, Children = { off, on, choices } };
        Host.Of(design, panel);
        off.Style = (Style)design.Dictionary["Kyf.Switch"];
        on.Style = (Style)design.Dictionary["Kyf.Switch"];
        choices.Style = (Style)design.Dictionary["Kyf.ListBox.Choices"];
        Host.Flush();

        var colors = ThemeColors.For(theme);
        static (Border Track, System.Windows.Shapes.Ellipse Knob, UIElement Label) Parts(CheckBox box) =>
            ((Border)box.Template.FindName("Track", box), (System.Windows.Shapes.Ellipse)box.Template.FindName("Knob", box), (UIElement)box.Template.FindName("Label", box));

        // Éteinte : le bouton à gauche, dans la couleur du contour, qui se voit sur le fond de la piste.
        var resting = Parts(off);
        Assert.AreEqual((44d, 24d), (resting.Track.ActualWidth, resting.Track.ActualHeight));
        Assert.AreEqual(HorizontalAlignment.Left, resting.Knob.HorizontalAlignment);
        Assert.AreEqual(colors[ColorRole.ControlBorder].ToColor(), ((SolidColorBrush)resting.Knob.Fill).Color);
        Assert.IsGreaterThanOrEqualTo(ContrastRequirements.Graphic, colors[ColorRole.ControlBorder].ContrastWith(colors[ColorRole.Surface]));
        Assert.AreEqual(Visibility.Collapsed, resting.Label.Visibility, "sans nom, la piste seule");

        // Allumée : la piste à la couleur principale, le bouton à droite ; son nom la précède.
        var lit = Parts(on);
        Assert.AreEqual(HorizontalAlignment.Right, lit.Knob.HorizontalAlignment);
        Assert.AreEqual(colors[ColorRole.Primary].ToColor(), ((SolidColorBrush)lit.Track.Background).Color);
        Assert.AreEqual(colors[ColorRole.OnPrimary].ToColor(), ((SolidColorBrush)lit.Knob.Fill).Color);
        Assert.IsGreaterThanOrEqualTo(ContrastRequirements.Graphic, colors[ColorRole.OnPrimary].ContrastWith(colors[ColorRole.Primary]));
        Assert.AreEqual(Visibility.Visible, lit.Label.Visibility);
        Assert.IsLessThan(lit.Track.TranslatePoint(default, on).X, lit.Label.TranslatePoint(default, on).X);

        // Les choix : côte à côte, celui qui est retenu au contour de la couleur principale, en gras.
        var items = Enumerable.Range(0, 3).Select(index => (ListBoxItem)choices.ItemContainerGenerator.ContainerFromIndex(index)).ToList();
        Assert.AreEqual(1, items.Select(item => item.TranslatePoint(default, choices).Y).Distinct().Count(), "sur une ligne");
        Assert.AreEqual(colors[ColorRole.Primary].ToColor(), ((SolidColorBrush)items[1].BorderBrush).Color);
        Assert.AreEqual(FontWeights.SemiBold, items[1].FontWeight);
        Assert.AreEqual(colors[ColorRole.ControlBorder].ToColor(), ((SolidColorBrush)items[0].BorderBrush).Color);
        Assert.AreEqual(FontWeights.Normal, items[0].FontWeight);
        var width = items[0].ActualWidth;
        choices.SelectedIndex = 0;
        Host.Flush();
        Assert.AreEqual(width, items[0].ActualWidth, 0.01, "le bouton choisi garde sa largeur");
        Assert.AreEqual(colors[ColorRole.ControlBorder].ToColor(), ((SolidColorBrush)items[1].BorderBrush).Color);
    }

    [STATestMethod]
    public void A_confirmation_floats_at_the_bottom_of_the_page_takes_no_room_and_its_countdown_stops_under_the_mouse()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var above = new TextBlock { Text = "Carnet" };
        var done = new Notification { Severity = NotificationSeverity.Success, Message = "Déplacé dans Réseau › Layer 3", Margin = new Thickness(0, 0, 0, 12), Lifetime = TimeSpan.FromMilliseconds(700) };
        var warning = new Notification { Severity = NotificationSeverity.Warning, Message = "Pas de sauvegarde depuis 9 jours", Placement = NotificationPlacement.Toast, IsClosable = false };
        var error = new Notification { Severity = NotificationSeverity.Critical, Message = "Le dossier est introuvable." };
        var inline = new Notification { Severity = NotificationSeverity.Success, Message = "Gardée à sa place.", Placement = NotificationPlacement.Inline };
        var below = new TextBlock { Text = "La liste" };
        var page = new StackPanel { Children = { above, done, warning, error, inline, below } };
        var area = new Border { Child = page, Width = 800, Height = 500 };
        Notification.SetToastArea(area, area);
        var window = new Window { Content = area, Resources = design.Dictionary, SizeToContent = SizeToContent.WidthAndHeight, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None };
        var foreground = Notification.IsForeground;
        Notification.IsForeground = _ => true;
        window.Show();
        try
        {
            Host.Flush();
            Wait(() => Notification.Toasts.Count == 2);

            // Une confirmation et un avertissement demandé en pastille : par-dessus la page. Une erreur, et une confirmation
            // gardée à sa place, restent dans la page.
            Assert.IsTrue(done.IsToast);
            Assert.IsTrue(warning.IsToast);
            Assert.IsFalse(error.IsToast);
            Assert.IsFalse(inline.IsToast);
            Assert.AreEqual(default, done.Margin, "pas même sa marge");
            Assert.AreEqual(0, done.ActualHeight, "elle ne prend aucune place");
            Assert.AreEqual(0, warning.ActualHeight);
            Assert.IsGreaterThan(0, error.ActualHeight);
            CollectionAssert.AreEqual(new[] { done, warning }, Notification.Toasts.ToArray(), "dans l'ordre où elles ont paru");

            // Au bas de la page, au milieu ; la plus récente au-dessus de l'autre.
            var donePill = Host.Part<FrameworkElement>(done, Notification.ToastPillPart);
            var warningPill = Host.Part<FrameworkElement>(warning, Notification.ToastPillPart);
            Assert.IsTrue(Host.Part<System.Windows.Controls.Primitives.Popup>(done, Notification.ToastPart).IsOpen);
            // (Le placement se vérifie sur son calcul : hors de l'écran, Windows ramène toute fenêtre flottante à l'écran.)
            var doneSize = new Size(300 * 1.5, donePill.DesiredSize.Height * 1.5);
            var room = new Size(800 * 1.5, 500 * 1.5);
            var first = done.PlaceToast(doneSize, room, default)[0].Point;
            Assert.AreEqual((room.Width - doneSize.Width) / 2, first.X, 0.01, "au milieu de la page");
            Assert.AreEqual(room.Height - doneSize.Height, first.Y, 0.01, "au bas de la page (sa marge garde l'écart)");
            var second = warning.PlaceToast(new Size(380 * 1.5, warningPill.DesiredSize.Height * 1.5), room, default)[0].Point;
            Assert.AreEqual(room.Height - (warningPill.DesiredSize.Height * 1.5) - ((donePill.DesiredSize.Height - Notification.ToastGap) * 1.5), second.Y, 0.01, "la plus récente au-dessus de l'autre, à l'échelle de l'écran");

            // La confirmation : pas de ✕, un trait qui raccourcit ; l'avertissement : son ✕, et pas de trait.
            Assert.AreEqual(Visibility.Collapsed, Host.Part<Button>(done, Notification.CloseButtonPart).Visibility);
            Assert.AreEqual(Visibility.Visible, Host.Part<FrameworkElement>(done, Notification.CountdownPart).Visibility);
            Assert.AreEqual(Visibility.Visible, Host.Part<Button>(warning, Notification.CloseButtonPart).Visibility, "un avertissement en pastille se ferme toujours");
            Assert.AreEqual(Visibility.Collapsed, Host.Part<FrameworkElement>(warning, Notification.CountdownPart).Visibility);

            // Sous la souris, le temps s'arrête ; il reprend à la sortie.
            done.Hold(true);
            Pause(1000);
            Assert.IsFalse(done.IsExpired, "son temps est arrêté");
            done.Hold(false);
            Wait(() => done.IsExpired && !done.IsLeaving);
            Assert.IsFalse(done.IsVisible);
            Assert.IsFalse(Host.Part<System.Windows.Controls.Primitives.Popup>(done, Notification.ToastPart).IsOpen, "partie, sa fenêtre flottante se ferme");
            CollectionAssert.AreEqual(new[] { warning }, Notification.Toasts.ToArray());

            // Échap ferme la plus récente ; plus rien ensuite.
            Assert.IsTrue(Notification.CloseNewestToast());
            Assert.IsFalse(warning.IsOpen);
            Host.Flush();
            Assert.IsFalse(Notification.CloseNewestToast(), "aucune pastille : Échap sert à autre chose");

            // Le temps d'une confirmation en pastille : trois secondes, quatre si elle est longue.
            Assert.AreEqual(TimeSpan.FromSeconds(3), Notification.ToastLifetimeOf("Déplacé."));
            Assert.AreEqual(TimeSpan.FromSeconds(4), Notification.ToastLifetimeOf(new string('a', 61)));
        }
        finally
        {
            Notification.IsForeground = foreground;
            window.Close();
        }
    }

    [STATestMethod]
    public void A_confirmation_does_not_change_its_template_while_its_page_is_leaving_the_window()
    {
        // Paramètres › Révisions puis une autre section : la page qui part emporte sa confirmation, dont la page où poser la
        // pastille devient « aucune ». Changer de modèle à ce moment-là, au milieu du retrait, laissait toute la page peinte à
        // l'écran, par-dessus la suivante. Le changement attend la fin du retrait.
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var saved = new Notification { Severity = NotificationSeverity.Success, Message = "Réglages enregistrés." };
        var page = new StackPanel { Children = { saved, new TextBlock { Text = "Révisions" } } };
        var host = new ContentControl { Content = page };
        var area = new Border { Child = host, Width = 600, Height = 400 };
        Notification.SetToastArea(area, area);
        var window = new Window { Content = area, Resources = design.Dictionary, SizeToContent = SizeToContent.WidthAndHeight, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None };
        window.Show();
        try
        {
            Host.Flush();
            Assert.IsTrue(saved.IsToast, "dans sa page, une confirmation est une pastille");

            host.Content = new TextBlock { Text = "Feuilles" };
            Assert.IsTrue(saved.IsToast, "pendant le retrait, rien ne change encore");
            Host.Flush();
            Assert.IsFalse(saved.IsToast, "une fois partie, elle n'a plus de page où se poser");

            // Revenue dans une page, elle redevient pastille.
            host.Content = page;
            Host.Flush();
            Assert.IsTrue(saved.IsToast);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_success_goes_away_by_itself_and_comes_back_with_the_next_message()
    {
        var done = new Notification { Severity = NotificationSeverity.Success, Message = "Supprimé définitivement.", Lifetime = TimeSpan.FromMilliseconds(600) };
        var error = new Notification { Severity = NotificationSeverity.Critical, Message = "Le dossier est introuvable.", Lifetime = TimeSpan.FromMilliseconds(600) };
        var busy = new Notification { Severity = NotificationSeverity.Info, Message = "Chiffrement en cours…", Lifetime = TimeSpan.FromMilliseconds(600) };
        var kept = new Notification { Severity = NotificationSeverity.Success, Message = "Coffre chiffré.", StaysOpen = true, Lifetime = TimeSpan.FromMilliseconds(600) };
        var panel = new StackPanel();
        foreach (var notification in new[] { done, error, busy, kept })
        {
            panel.Children.Add(notification);
        }
        var host = Host.Of(new DesignResources(ThemeKind.Light, reducedMotion: false), panel);
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };
        Host.Layout(host);
        Host.Flush();
        Assert.IsTrue(done.IsVisible && error.IsVisible && busy.IsVisible && kept.IsVisible);

        Wait(() => done.IsExpired);
        Assert.IsFalse(done.IsHitTestVisible, "lue, elle ne reçoit plus rien pendant qu'elle s'efface");
        Wait(() => !done.IsLeaving);
        Assert.IsFalse(done.IsVisible, "lue, la réussite s'efface et ne garde pas sa place");
        Assert.IsTrue(done.IsOpen, "sans toucher à ce qui l'a ouverte : la liaison de la page tient toujours");
        Assert.IsTrue(error.IsVisible && busy.IsVisible && kept.IsVisible, "une erreur, un travail en cours et un résultat à garder restent");
        Assert.IsFalse(error.IsExpired || busy.IsExpired || kept.IsExpired);

        // Le message suivant reparaît, et son temps repart.
        done.Message = "Déplacé.";
        Host.Flush();
        Assert.IsTrue(done.IsVisible);
        Assert.IsFalse(done.IsExpired);
        Wait(() => done.IsExpired && !done.IsLeaving);
        Assert.IsFalse(done.IsVisible);

        // Fermée puis rouverte avec le même message : elle reparaît aussi.
        done.IsOpen = false;
        done.IsOpen = true;
        Host.Flush();
        Assert.IsTrue(done.IsVisible);

        // Une réussite devenue erreur ne s'efface plus.
        done.Severity = NotificationSeverity.Critical;
        Pause(900);
        Assert.IsTrue(done.IsVisible);

        // Le temps de lire suit la longueur du message, entre cinq et douze secondes.
        Assert.AreEqual(Notification.ShortestLifetime, Notification.LifetimeOf("Déplacé."));
        Assert.AreEqual(Notification.ShortestLifetime, Notification.LifetimeOf(null));
        Assert.AreEqual(TimeSpan.FromSeconds(8), Notification.LifetimeOf(new string('a', 60)));
        Assert.AreEqual(Notification.LongestLifetime, Notification.LifetimeOf(new string('a', 400)));
    }

    private static void Pause(int milliseconds)
    {
        var until = DateTime.UtcNow.AddMilliseconds(milliseconds);
        while (DateTime.UtcNow < until)
        {
            var frame = new System.Windows.Threading.DispatcherFrame();
            var timer = new System.Windows.Threading.DispatcherTimer(TimeSpan.FromMilliseconds(15), System.Windows.Threading.DispatcherPriority.Background, (_, _) => frame.Continue = false, System.Windows.Threading.Dispatcher.CurrentDispatcher);
            System.Windows.Threading.Dispatcher.PushFrame(frame);
            timer.Stop();
        }
    }

    private static void Wait(Func<bool> done)
    {
        var until = DateTime.UtcNow.AddSeconds(5);
        while (!done() && DateTime.UtcNow < until)
        {
            Pause(20);
        }
        Assert.IsTrue(done(), "attendu en cinq secondes");
    }
}

/// <summary>Une source de liaison qui signale ses changements.</summary>
internal sealed class Switch : System.ComponentModel.INotifyPropertyChanged
{
    private bool _isOn;

    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

    public bool IsOn
    {
        get => _isOn;
        set
        {
            _isOn = value;
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(IsOn)));
        }
    }
}
