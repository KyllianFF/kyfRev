using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Vue « Statistiques ».</summary>
internal sealed partial class StatisticsPage : UserControl
{
    private StatisticsPageViewModel? _page;

    public StatisticsPage()
    {
        InitializeComponent();
        SizeChanged += (_, e) =>
        {
            _page?.PageWidth = e.NewSize.Width;
        };
        DataContextChanged += (_, e) =>
        {
            _page?.PropertyChanged -= OnPageChanged;
            _page?.Retention.PropertyChanged -= OnRetentionChanged;
            _page = e.NewValue as StatisticsPageViewModel;
            _page?.PropertyChanged += OnPageChanged;
            _page?.Retention.PropertyChanged += OnRetentionChanged;
            UpdateDetails();
            UpdateRetention();
        };
    }

    /// <summary>D'autres étapes : la largeur du tableau de tous les dossiers, à l'étroit, les suit.</summary>
    private void OnRetentionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RetentionViewModel.Columns))
        {
            UpdateRetention();
        }
    }

    private void OnPageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(StatisticsPageViewModel.IsSideBySide))
        {
            UpdateDetails();
        }
        if (e.PropertyName is nameof(StatisticsPageViewModel.IsRetentionBeside) or nameof(StatisticsPageViewModel.PageWidth))
        {
            UpdateRetention();
        }
    }

    /// <summary>
    /// Ce qui reste à chaque étape (rangées 32A et 32F) : très large, tous les dossiers à côté de la carte, qui garde 900 px
    /// au plus ; à l'étroit, le tableau perd sa barre et les réglages passent sur deux lignes.
    /// </summary>
    private void UpdateRetention()
    {
        var beside = _page?.IsRetentionBeside ?? false;
        var compact = _page?.Retention.IsCompact ?? false;
        RetentionColumn.Width = new GridLength(beside ? 3 : 1, GridUnitType.Star);
        AllFoldersColumn.Width = beside ? new GridLength(2, GridUnitType.Star) : new GridLength(0);
        // Le tableau de tous les dossiers ne défile de côté qu'à l'étroit : ailleurs, ses cases passent à la ligne.
        AllFoldersScroller.HorizontalScrollBarVisibility = compact ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        // Quand il défile, chaque étape garde de quoi tenir « 41 % sur 32 » à distance de sa voisine, et le dossier son nom.
        AllFoldersTable.MinWidth = compact ? AllFoldersNameWidth + (AllFoldersStepWidth * Math.Max(1, _page?.Retention.Columns.Count ?? 1)) : 480;
        DockPanel.SetDock(ResistHeaderRight, compact ? Dock.Bottom : Dock.Right);
        ResistHeaderRight.Margin = compact ? new Thickness(0, 4, 0, 0) : new Thickness(12, 0, 0, 0);
        RetentionCard.MaxWidth = beside ? 900 : double.PositiveInfinity;
        RetentionCard.Margin = beside ? new Thickness(0, 0, 8, 8) : new Thickness(0, 0, 0, 8);
        Grid.SetColumn(AllFoldersCard, beside ? 1 : 0);
        Grid.SetRow(AllFoldersCard, beside ? 0 : 1);
        // Sûr ou hésitant (32D) : très large, sous tous les dossiers, à côté des étapes ; ailleurs, dessous.
        Grid.SetRowSpan(RetentionCard, beside ? 3 : 1);
        Grid.SetColumn(CalibrationCard, beside ? 1 : 0);
        Grid.SetRow(CalibrationCard, beside ? 1 : 2);
        RetentionLines.ItemTemplate = (DataTemplate)Resources[compact ? "RetentionCompactLine" : "RetentionWideLine"];
        WideHeader.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        CompactHeader.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
        LegendBars.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        Grid.SetRow(PeriodChoice, compact ? 1 : 0);
        Grid.SetColumn(PeriodChoice, compact ? 0 : 2);
        Grid.SetColumnSpan(PeriodChoice, compact ? 3 : 1);
        PeriodChoice.HorizontalAlignment = compact ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        PeriodChoice.Margin = compact ? new Thickness(0, 8, 0, 0) : new Thickness(8, 0, 0, 0);
    }

    /// <summary>La place du nom du dossier, quand le tableau de tous les dossiers défile.</summary>
    private const double AllFoldersNameWidth = 150;

    /// <summary>La place d'une étape, quand le tableau de tous les dossiers défile.</summary>
    private const double AllFoldersStepWidth = 104;

    /// <summary>« ⋯ » ou « Autres pistes » : toutes les pistes de la ligne, puis « Ne plus la signaler ».</summary>
    private void OnPathsMenu(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: ResistRow row } button || _page is not { } page)
        {
            return;
        }
        var menu = new ContextMenu { PlacementTarget = button, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (var path in row.Paths)
        {
            menu.Items.Add(PathItem(path.Label, path.Help, () => page.Resisting.TakeCommand.Execute(path)));
        }
        menu.Items.Add(new Separator());
        menu.Items.Add(ActionMenus.Item(row.DismissLabel, () => page.Resisting.DismissCommand.Execute(row)));
        menu.IsOpen = true;
    }

    /// <summary>« Découper » ou « Annuler », dans la fenêtre « Découper la fiche ».</summary>
    private void OnSplitClosed(object sender, KyfRev.DesignSystem.Controls.DialogClosedEventArgs e) =>
        _page?.Resisting.AnswerSplitCommand.Execute(e.Choice == KyfRev.DesignSystem.Controls.DialogChoice.Primary);

    /// <summary>Une piste du menu : son nom, et dessous ce qu'elle fait.</summary>
    internal static MenuItem PathItem(string label, string help, Action action)
    {
        var header = new StackPanel();
        header.Children.Add(new TextBlock { Text = label });
        var caption = new TextBlock { Text = help, TextWrapping = TextWrapping.Wrap, MaxWidth = 280 };
        caption.SetResourceReference(StyleProperty, "Kyf.Text.Caption");
        header.Children.Add(caption);
        var item = new MenuItem { Header = header };
        AutomationProperties.SetName(item, label);
        AutomationProperties.SetHelpText(item, help);
        item.Click += (_, _) => action();
        return item;
    }

    /// <summary>Les deux détails côte à côte quand la place le permet, l'un sous l'autre sinon.</summary>
    private void UpdateDetails()
    {
        var sideBySide = _page?.IsSideBySide ?? true;
        RightColumn.Width = sideBySide ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        Grid.SetColumn(FoldersCard, sideBySide ? 1 : 0);
        Grid.SetRow(FoldersCard, sideBySide ? 0 : 1);
        MonthsCard.Margin = sideBySide ? new Thickness(0, 0, 8, 8) : new Thickness(0, 0, 0, 8);
    }

    private void OnCalendarSized(object sender, SizeChangedEventArgs e) => _page?.CalendarWidth = e.NewSize.Width;
}

/// <summary>
/// Le calendrier d'activité : une seule image pour le lecteur d'écran, et non 371 cases à parcourir. Son nom le résume, et
/// les détails par mois et par dossier donnent les chiffres.
/// </summary>
internal sealed class ActivityCalendar : ItemsControl
{
    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new ActivityCalendarPeer(this);

    private sealed class ActivityCalendarPeer(ActivityCalendar owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;

        protected override List<AutomationPeer>? GetChildrenCore() => null;
    }
}

/// <summary>Des libellés qui répètent ce que disent déjà les détails : le lecteur d'écran n'a pas à les parcourir.</summary>
internal sealed class DecorativeItems : ItemsControl
{
    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new DecorativeItemsPeer(this);

    private sealed class DecorativeItemsPeer(DecorativeItems owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override bool IsControlElementCore() => false;

        protected override bool IsContentElementCore() => false;

        protected override List<AutomationPeer>? GetChildrenCore() => null;
    }
}
