using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using KyfRev.Application.Model;
using KyfRev.DesignSystem.Controls;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Vue « Aujourd'hui » : le tableau de bord.</summary>
internal sealed partial class DashboardPage : UserControl
{
    /// <summary>Les actions d'un examen, ouvertes sous sa ligne ou son bouton.</summary>
    private readonly ContextMenu _examMenu = new();

    public DashboardPage()
    {
        InitializeComponent();
        // Un clic sur une ligne l'ouvre, même si la liste a déjà traité le clic pour la sélectionner.
        Items.AddHandler(MouseUpEvent, new MouseButtonEventHandler(OnItemsMouseUp), handledEventsToo: true);
        SecondItems.AddHandler(MouseUpEvent, new MouseButtonEventHandler(OnItemsMouseUp), handledEventsToo: true);
        SortMenu.AddHandler(MenuItem.ClickEvent, new RoutedEventHandler(OnSortChosen));
        foreach (var list in new ListBox[] { Items, SecondItems })
        {
            list.ContextMenu = new ContextMenu();
            list.ContextMenuOpening += OnRowMenu;
        }
        // L'aperçu a le menu de sa ligne (rangée 23B).
        PreviewCard.AddHandler(ContextMenuOpeningEvent, new ContextMenuEventHandler((_, e) => PreviewMenus.Open(e, () => RowMenuItems(Live?.Preview?.Row))));
        // La disposition suit la largeur de la page, zoom et menu déjà comptés.
        SizeChanged += (_, e) => Live?.PageWidth = e.NewSize.Width;
    }

    private DashboardPageViewModel Page => (DashboardPageViewModel)DataContext;

    /// <summary>
    /// La page quittée n'a plus de modèle, mais un clic, une touche ou une fermeture de fenêtre déjà en route peut encore
    /// lui arriver : il ne fait alors rien. Un clic rapide après l'ouverture d'une fiche arrêtait l'application ici.
    /// </summary>
    private DashboardPageViewModel? Live => DataContext as DashboardPageViewModel;

    /// <summary>
    /// Entrée ou Espace sur l'en-tête d'un groupe le replie ou le déplie (la liste est alors
    /// reconstruite : le focus est rendu à l'en-tête) ; Entrée sur une ligne l'ouvre.
    /// </summary>
    private void OnItemsKeyDown(object sender, KeyEventArgs e)
    {
        if (Live is null)
        {
            return;
        }
        var list = (ListBox)sender;
        if (e.Key is not (Key.Enter or Key.Space) || Keyboard.FocusedElement is not ListBoxItem { DataContext: var row })
        {
            return;
        }
        if (row is DashboardGroup group)
        {
            group.ToggleCommand.Execute(null);
            list.ScrollIntoView(group);
            list.UpdateLayout();
            (list.ItemContainerGenerator.ContainerFromItem(group) as ListBoxItem)?.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && row is DueItemRow or ReminderRow)
        {
            Page.OpenCommand.Execute(row);
            e.Handled = true;
        }
        else if (row is ExamRow exam)
        {
            // Les boutons de la ligne ne prennent pas le focus : ses actions passent par ce menu.
            OpenExamMenu(exam, (UIElement)Keyboard.FocusedElement);
            e.Handled = true;
        }
    }

    /// <summary>
    /// La suite de la liste (les jours à venir, la semaine, les encarts) se lit mais ne se choisit pas ;
    /// une ligne choisie s'affiche dans l'aperçu.
    /// </summary>
    private void OnItemsSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Live is null)
        {
            return;
        }
        // La page qu'on quitte perd son contexte, puis sa liste se vide : il n'y a plus rien à choisir.
        if (DataContext is not DashboardPageViewModel)
        {
            return;
        }
        // SetCurrentValue : la liaison de SelectedItem à la ligne choisie doit survivre.
        var list = (ListBox)sender;
        if (list.SelectedItem is DashboardExtras)
        {
            list.SetCurrentValue(Selector.SelectedItemProperty, null);
        }
        else if (Page.HasPreview && list.SelectedItem is DueItemRow or ReminderRow)
        {
            Page.SelectedRow = list.SelectedItem;
            (ReferenceEquals(list, Items) ? SecondItems : Items).SetCurrentValue(Selector.SelectedItemProperty, null);
        }
    }

    /// <summary>Avec l'aperçu, un clic choisit la ligne ; un double clic l'ouvre.</summary>
    private void OnItemsDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Live is null)
        {
            return;
        }
        if (Page.HasPreview && ((ListBox)sender).SelectedItem is (DueItemRow or ReminderRow) and var row)
        {
            Page.OpenCommand.Execute(row);
        }
    }

    /// <summary>« Trier » : les tris proposés, dans un menu ouvert sous le bouton.</summary>
    private void OnSortClick(object sender, RoutedEventArgs e)
    {
        SortMenu.PlacementTarget = SortButton;
        SortMenu.Placement = PlacementMode.Bottom;
        SortMenu.IsOpen = true;
    }

    private void OnSortChosen(object sender, RoutedEventArgs e)
    {
        if (Live is null)
        {
            return;
        }
        if (e.OriginalSource is MenuItem { DataContext: Choice<DashboardSort> choice })
        {
            Page.SelectedSort = choice;
        }
    }

    /// <summary>Un clic gauche sur une ligne (pas sur un en-tête) l'ouvre.</summary>
    private void OnItemsMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (Live is null)
        {
            return;
        }
        if (!Page.HasPreview && e.ChangedButton == MouseButton.Left && ContainerOf(e.OriginalSource as DependencyObject) is { DataContext: DueItemRow or ReminderRow } container)
        {
            Page.OpenCommand.Execute(container.DataContext);
        }
    }

    /// <summary>Le menu d'une ligne : ce qu'on peut en faire d'ici.</summary>
    private void OnRowMenu(object sender, ContextMenuEventArgs e)
    {
        if (Live is null)
        {
            return;
        }
        var list = (ListBox)sender;
        ActionMenus.Fill(list.ContextMenu!, RowMenuItems(ContainerOf(e.OriginalSource as DependencyObject)?.DataContext), e);
    }

    /// <summary>Les entrées du menu de cette ligne ; aucune pour un en-tête.</summary>
    internal IReadOnlyList<Control> RowMenuItems(object? row)
    {
        if (Live is not { } page)
        {
            return [];
        }
        switch (row)
        {
            // Une fiche à réviser ou un rappel : le menu d'une fiche, le même que partout (rangée 23A).
            case DueItemRow { Item.Kind: ItemKind.Sheet } sheet:
                return SheetMenu.Items(
                    new SheetTarget(sheet.Item.SheetId, sheet.Item.Title) { Folder = sheet.Item.Folder },
                    page.SheetMenuHost(read: _ => page.OpenSheetOf(sheet), revise: _ => page.OpenCommand.Execute(sheet)));
            case ReminderRow reminder:
                return SheetMenu.Items(
                    new SheetTarget(reminder.Reminder.SheetId, reminder.Reminder.Title) { IsArchived = true, IsExcludedFromReminders = false, Folder = reminder.Reminder.Folder },
                    page.SheetMenuHost(read: _ => page.OpenCommand.Execute(reminder)));
            case DueItemRow item:
                List<Control> items =
                [
                    ActionMenus.Quick(DashboardText.ReviewAction, Icons.Review, () => page.OpenCommand.Execute(item)),
                    ActionMenus.Quick(DashboardText.OpenSheet, Icons.Document, () => page.OpenChosenSheetOf(item)),
                ];
                items.Add(ActionMenus.Item(PrintText.PrintAction, () => page.PrintSheetOf(item)));
                if (page.CanAct)
                {
                    items.Add(new Separator());
                    items.Add(ActionMenus.Item(ReviewText.PostponeTomorrow, () => _ = page.PostponeTomorrowAsync(item)));
                    items.Add(ActionMenus.Item(ReviewText.ArchiveAction, () => page.RequestArchive(item)));
                }
                return items;
            case ExamRow exam when page.Exams is { IsBusy: false } exams:
                // Rangée 23C : Modifier et Resserrer en tête, Retirer l'examen à part.
                List<Control> entries = [ActionMenus.Quick(ExamText.EditAction, Icons.Edit, () => exams.EditCommand.Execute(exam))];
                if (exam.CanTighten)
                {
                    entries.Add(ActionMenus.Quick(ExamText.TightenAction, Icons.Calendar, () => exams.RequestTighten(exam)));
                }
                entries.Add(new Separator());
                entries.Add(ActionMenus.Item(ExamText.WithdrawAction, () => exams.RequestWithdraw(exam)));
                return entries;
            default:
                return [];
        }
    }

    /// <summary>« Resserrer… », sur la ligne d'un examen.</summary>
    private void OnTightenClick(object sender, RoutedEventArgs e) => Live?.Exams?.RequestTighten((ExamRow)((FrameworkElement)sender).DataContext);

    /// <summary>« ⋯ », sur la ligne d'un examen : ses actions, sous le bouton.</summary>
    private void OnExamMenuClick(object sender, RoutedEventArgs e) => OpenExamMenu((ExamRow)((FrameworkElement)sender).DataContext, (UIElement)sender);

    private void OpenExamMenu(ExamRow exam, UIElement target)
    {
        _examMenu.Items.Clear();
        foreach (var item in RowMenuItems(exam))
        {
            _examMenu.Items.Add(item);
        }
        _examMenu.PlacementTarget = target;
        _examMenu.Placement = PlacementMode.Bottom;
        _examMenu.IsOpen = _examMenu.Items.Count > 0;
    }

    /// <summary>La réponse à la fenêtre « Nouvelle fiche ».</summary>
    private void OnNewSheetClosed(object sender, DialogClosedEventArgs e) => _ = Live?.AnswerNewSheetCommand.ExecuteAsync(e.Choice == DialogChoice.Primary);

    /// <summary>Échap vide le filtre écrit ; vide, il laisse passer la touche.</summary>
    private void OnFilterKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && Live is { Query.Length: > 0 } page)
        {
            page.Query = string.Empty;
            e.Handled = true;
        }
    }

    /// <summary>
    /// Rend le focus à l'action d'une section (« Étaler… », « Examen… ») qui porte <paramref name="command"/> ; vrai si elle
    /// est à l'écran.
    /// </summary>
    private bool FocusGroupAction(ICommand? command)
    {
        if (command is null || Items.ItemsSource is not IEnumerable<object> rows || rows.OfType<DashboardGroup>().FirstOrDefault(group => ReferenceEquals(group.Action?.Command, command)) is not { } group)
        {
            return false;
        }
        Items.ScrollIntoView(group);
        Items.UpdateLayout();
        return Items.ItemContainerGenerator.ContainerFromItem(group) is DependencyObject container
            && Descendants(container).OfType<Button>().FirstOrDefault(button => button.Name == "GroupAction") is { } action
            && action.Focus();
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var below in Descendants(child))
            {
                yield return below;
            }
        }
    }

    /// <summary>La réponse à la fenêtre d'étalement ; le focus revient au bouton qui l'a ouverte.</summary>
    private void OnSpreadClosed(object sender, DialogClosedEventArgs e)
    {
        if (Live is null)
        {
            return;
        }
        _ = Page.Spread!.AnswerCommand.ExecuteAsync(e.Choice == DialogChoice.Primary);
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (IsVisible && KeyboardFocus.IsLost() && !FocusGroupAction(Page.Spread?.OpenCommand))
            {
                FilterBox.Focus();
            }
        });
    }

    /// <summary>La réponse au formulaire d'un examen part vers les examens.</summary>
    private void OnExamEditorClosed(object sender, DialogClosedEventArgs e)
    {
        if (Live?.Exams is { } exams)
        {
            _ = FocusExamAfterAsync(exams.AnswerEditorCommand.ExecuteAsync(e.Choice == DialogChoice.Primary));
        }
    }

    /// <summary>La réponse à la confirmation d'un examen part vers les examens.</summary>
    private void OnExamConfirmationClosed(object sender, DialogClosedEventArgs e)
    {
        if (Live?.Exams is { } exams)
        {
            _ = FocusExamAfterAsync(exams.AnswerCommand.ExecuteAsync(e.Choice == DialogChoice.Primary));
        }
    }

    /// <summary>La réponse relit le tableau de bord, ce qui refait les lignes : le focus attend qu'elle ait fini.</summary>
    private async Task FocusExamAfterAsync(Task answer)
    {
        await answer.ConfigureAwait(true);
        await Dispatcher.InvokeAsync(FocusExam, DispatcherPriority.Input);
    }

    /// <summary>
    /// Le focus perdu avec la ligne refaite (il remonte alors à la liste) revient à l'examen ; retiré, à l'en-tête de son
    /// groupe, ou au bouton qui en crée un.
    /// </summary>
    private void FocusExam()
    {
        var lost = KeyboardFocus.IsLost() || ReferenceEquals(Keyboard.FocusedElement, Items);
        if (!IsVisible || !lost || DataContext is not DashboardPageViewModel { Exams: { IsEditing: false, IsConfirming: false } } page)
        {
            return;
        }
        if (page.ExamRowToFocus() is not { } row)
        {
            FocusGroupAction(page.Exams.NewCommand);
            return;
        }
        Items.ScrollIntoView(row);
        Items.UpdateLayout();
        (Items.ItemContainerGenerator.ContainerFromItem(row) as ListBoxItem)?.Focus();
    }

    /// <summary>La réponse à la mise aux archives part vers la vue.</summary>
    private void OnArchiveClosed(object sender, DialogClosedEventArgs e) => Live?.AnswerArchiveCommand.Execute(e.Choice == DialogChoice.Primary);

    private static ListBoxItem? ContainerOf(DependencyObject? element)
    {
        for (; element is not null; element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element))
        {
            if (element is ListBoxItem item)
            {
                return item;
            }
        }
        return null;
    }
}
