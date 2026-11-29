using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using KyfRev.DesignSystem.Controls;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Vue de l'étape « Qu'est-ce qui les distingue ? » d'une séance (rangée 33E).</summary>
internal sealed partial class ConfusableComparisonPage : UserControl
{
    /// <summary>Propriété <see cref="NotionColumns"/>.</summary>
    public static readonly DependencyProperty NotionColumnsProperty =
        DependencyProperty.Register(nameof(NotionColumns), typeof(int), typeof(ConfusableComparisonPage), new PropertyMetadata(1));

    /// <summary>Sous cette largeur, les notions passent l'une sous l'autre.</summary>
    internal const double SideBySideFrom = 520;

    /// <summary>Au plus autant de notions par ligne.</summary>
    internal const int MostPerRow = 3;

    public ConfusableComparisonPage()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is ConfusableComparisonViewModel previous)
            {
                previous.PropertyChanged -= OnComparisonChanged;
            }
            if (e.NewValue is ConfusableComparisonViewModel comparison)
            {
                comparison.PropertyChanged += OnComparisonChanged;
            }
            Arrange(Notions.ActualWidth);
        };
    }

    private void OnComparisonChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ConfusableComparisonViewModel.Notions))
        {
            Arrange(Notions.ActualWidth);
        }
    }

    /// <summary>Les notions par ligne : une à l'étroit, jusqu'à trois quand la place le permet.</summary>
    public int NotionColumns
    {
        get => (int)GetValue(NotionColumnsProperty);
        set => SetValue(NotionColumnsProperty, value);
    }

    /// <summary>Le champ prend la main, une fois la page montrée : on peut écrire tout de suite.</summary>
    private void OnLoaded(object sender, RoutedEventArgs e) => Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
    {
        if (IsVisible && KeyboardFocus.IsLost())
        {
            Answer.Focus();
        }
    });

    private void OnNotionsSizeChanged(object sender, SizeChangedEventArgs e) => Arrange(e.NewSize.Width);

    /// <summary>Range les notions selon la largeur.</summary>
    internal void Arrange(double width)
    {
        var count = Math.Max(1, (DataContext as ConfusableComparisonViewModel)?.Notions.Count ?? 1);
        var columns = width < SideBySideFrom ? 1 : Math.Min(count, MostPerRow);
        if (NotionColumns != columns)
        {
            NotionColumns = columns;
        }
    }
}
