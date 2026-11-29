using System.Collections.Immutable;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using KyfRev.Application.Text;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Le côté d'une version : ce poste ou la copie.</summary>
public enum MergeSideKind
{
    /// <summary>Ce poste : les mots qui changent sont barrés.</summary>
    Here,

    /// <summary>La copie : ils sont soulignés.</summary>
    Copy,
}

/// <summary>
/// Les mots d'une version dans un <see cref="TextBlock"/> : ceux qui changent sur fond ambre, barrés de ce côté-ci et
/// soulignés dans la copie ; le trait dit ce que la couleur dit, pour qui ne la voit pas.
/// </summary>
public static class MergeInlines
{
    /// <summary>Les morceaux à montrer.</summary>
    public static readonly DependencyProperty RunsProperty =
        DependencyProperty.RegisterAttached("Runs", typeof(ImmutableArray<WordRun>), typeof(MergeInlines), new PropertyMetadata(default(ImmutableArray<WordRun>), (target, _) => Fill(target)));

    /// <summary>Le côté.</summary>
    public static readonly DependencyProperty SideProperty =
        DependencyProperty.RegisterAttached("Side", typeof(MergeSideKind), typeof(MergeInlines), new PropertyMetadata(MergeSideKind.Here, (target, _) => Fill(target)));

    /// <summary>Les morceaux montrés.</summary>
    public static ImmutableArray<WordRun> GetRuns(DependencyObject target) => (ImmutableArray<WordRun>)(target ?? throw new ArgumentNullException(nameof(target))).GetValue(RunsProperty);

    /// <summary>Montre ces morceaux.</summary>
    public static void SetRuns(DependencyObject target, ImmutableArray<WordRun> value) => (target ?? throw new ArgumentNullException(nameof(target))).SetValue(RunsProperty, value);

    /// <summary>Le côté montré.</summary>
    public static MergeSideKind GetSide(DependencyObject target) => (MergeSideKind)(target ?? throw new ArgumentNullException(nameof(target))).GetValue(SideProperty);

    /// <summary>Change le côté.</summary>
    public static void SetSide(DependencyObject target, MergeSideKind value) => (target ?? throw new ArgumentNullException(nameof(target))).SetValue(SideProperty, value);

    private static void Fill(DependencyObject target)
    {
        if (target is not TextBlock text)
        {
            return;
        }
        text.Inlines.Clear();
        var runs = GetRuns(text);
        if (runs.IsDefaultOrEmpty)
        {
            text.Visibility = Visibility.Collapsed;
            return;
        }
        text.ClearValue(UIElement.VisibilityProperty);
        var decorations = GetSide(text) == MergeSideKind.Here ? TextDecorations.Strikethrough : TextDecorations.Underline;
        foreach (var piece in runs)
        {
            var run = new Run(piece.Text);
            if (piece.Changed)
            {
                run.SetResourceReference(TextElement.BackgroundProperty, "Kyf.Brush.WarningBackground");
                run.TextDecorations = decorations;
            }
            text.Inlines.Add(run);
        }
    }
}

/// <summary>Vue « Fusionner deux copies de conflit » (rangée 37A).</summary>
internal sealed partial class ConflictMergeView : UserControl
{
    /// <summary>En dessous de cette largeur, la vue passe à l'étroit : une liste déroulante et les versions l'une sous l'autre.</summary>
    internal const double NarrowWidth = 760;

    private ConflictMergeViewModel? _merge;

    public ConflictMergeView()
    {
        InitializeComponent();
        SizeChanged += (_, _) => Adapt();
        DataContextChanged += (_, e) =>
        {
            _merge?.PropertyChanged -= OnMergeChanged;
            _merge = e.NewValue as ConflictMergeViewModel;
            _merge?.PropertyChanged += OnMergeChanged;
            Adapt();
        };
    }

    /// <summary>« Les deux ▾ » : le menu de l'ordre s'ouvre sous le bouton.</summary>
    private void OnBothMenu(object sender, RoutedEventArgs e)
    {
        if (sender is Button { ContextMenu: { } menu } button)
        {
            menu.PlacementTarget = button;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        }
    }

    private void Adapt()
    {
        if (_merge is not null && ActualWidth > 0)
        {
            _merge.IsNarrow = ActualWidth < NarrowWidth;
        }
    }

    /// <summary>La partie regardée change : sa carte vient à la vue.</summary>
    private void OnMergeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ConflictMergeViewModel.Current) && _merge?.Current is { } current)
        {
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
            {
                if (Cards.ItemContainerGenerator.ContainerFromItem(current) is FrameworkElement card)
                {
                    card.BringIntoView();
                }
            });
        }
    }

    /// <summary>La carte d'une partie, pour les essais.</summary>
    internal FrameworkElement? CardOf(MergePartViewModel part) => Cards.ItemContainerGenerator.ContainerFromItem(part) as FrameworkElement;

}
