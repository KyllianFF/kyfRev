using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using KyfRev.DesignSystem;
using KyfRev.DesignSystem.Controls;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Vue de la séance d'étude.</summary>
internal sealed partial class StudySessionPage : UserControl
{
    public StudySessionPage()
    {
        InitializeComponent();
        PreviewKeyDown += OnPreviewKeyDown;
        Item.PreviewMouseDown += (_, e) => StayUnlessNext(e.OriginalSource as DependencyObject);
        Item.PreviewMouseWheel += (_, _) => StayUnlessNext(null);
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is StudySessionViewModel previous)
            {
                previous.PropertyChanging -= OnSessionChanging;
                previous.PropertyChanged -= OnSessionChanged;
            }
            DropLeaving();
            if (e.NewValue is StudySessionViewModel session)
            {
                session.PropertyChanging += OnSessionChanging;
                session.PropertyChanged += OnSessionChanged;
            }
        };
    }

    /// <summary>De combien la fiche quittée glisse vers la gauche, et de combien la suivante vient de la droite (rangée 43D).</summary>
    internal const double NextShift = 28;

    /// <summary>L'image de la fiche quittée est posée : la suivante attend son départ pour arriver.</summary>
    internal bool IsLeavingShown => Leaving.Visibility == Visibility.Visible;

    /// <summary>Combien de fois une fiche a suivi l'autre en glissant (pour les essais).</summary>
    internal int Slides { get; private set; }

    /// <summary>L'élément en cours va changer : son image est prise, pour partir pendant que le suivant s'installe dessous.</summary>
    private void OnSessionChanging(object? sender, System.ComponentModel.PropertyChangingEventArgs e)
    {
        if (e.PropertyName != nameof(StudySessionViewModel.Current) || sender is not StudySessionViewModel { Current: not null })
        {
            return;
        }
        DropLeaving();
        // Animations des vues réduites ou coupées, ou la séance pas encore à l'écran : d'un coup, sans image.
        if (!IsLoaded || !Item.IsVisible || Transitions.DurationOf(Item, DesignKeys.FastDuration, MotionKinds.Views) <= TimeSpan.Zero)
        {
            return;
        }
        var (_, height) = MovingParts();
        var width = Item.ActualWidth;
        if (width < 1 || height < 1)
        {
            return;
        }
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var drawing = new DrawingVisual();
        using (var context = drawing.RenderOpen())
        {
            var zone = new Rect(0, 0, width, height);
            // Le fond de la page d'abord : l'image cache la fiche suivante tant qu'elle n'est pas partie.
            context.DrawRectangle(TryFindResource("Kyf.Brush.Background") as Brush, null, zone);
            context.DrawRectangle(new VisualBrush(Item) { Viewbox = zone, ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, zone);
        }
        var picture = new RenderTargetBitmap(Math.Max(1, (int)Math.Ceiling(width * scale)), Math.Max(1, (int)Math.Ceiling(height * scale)), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        picture.Render(drawing);
        picture.Freeze();
        Leaving.Source = picture;
        Leaving.Width = width;
        Leaving.Height = height;
        Leaving.Visibility = Visibility.Visible;
    }

    /// <summary>L'élément suivant est là : une fois mis en page, l'image part vers la gauche, puis il arrive de la droite.</summary>
    private void OnSessionChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(StudySessionViewModel.Current) || !IsLeavingShown)
        {
            return;
        }
        if (sender is not StudySessionViewModel { Current: not null })
        {
            // Le bilan : il a sa propre arrivée, rien ne glisse.
            DropLeaving();
            return;
        }
        var picture = Leaving.Source;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (!ReferenceEquals(Leaving.Source, picture))
            {
                return;
            }
            var wait = Transitions.DurationOf(Item, DesignKeys.FastDuration, MotionKinds.Views);
            if (!Transitions.Exit(Leaving, DropLeaving, DesignKeys.FastDuration, shift: -NextShift, kind: MotionKinds.Views))
            {
                return;
            }
            Slides++;
            // Les deux ne se croisent pas : la suivante reste effacée, à 28 px, le temps que l'image parte.
            foreach (var part in MovingParts().Parts)
            {
                Transitions.Enter(part, DesignKeys.NormalDuration, shift: NextShift, kind: MotionKinds.Views, delay: wait);
            }
        });
    }

    /// <summary>Retire l'image de la fiche quittée.</summary>
    private void DropLeaving()
    {
        Leaving.Visibility = Visibility.Collapsed;
        Leaving.Source = null;
    }

    /// <summary>
    /// Ce qui bouge d'un élément à l'autre, et sa hauteur depuis le haut : tout ce qui est au-dessus de la bande de révision,
    /// qui reste en place. Sans bande à l'écran, l'élément entier.
    /// </summary>
    internal (IReadOnlyList<FrameworkElement> Parts, double Height) MovingParts()
    {
        if (Named(Item, "ReviewHost") is { IsVisible: true } band && VisualTreeHelper.GetParent(band) is Panel rows)
        {
            var row = Grid.GetRow(band);
            var parts = rows.Children.OfType<FrameworkElement>().Where(part => Grid.GetRow(part) < row && part.IsVisible).ToList();
            return (parts, Math.Clamp(band.TranslatePoint(default, Item).Y, 0, Item.ActualHeight));
        }
        return (VisualTreeHelper.GetChildrenCount(Item) > 0 && VisualTreeHelper.GetChild(Item, 0) is FrameworkElement whole ? [whole] : [], Item.ActualHeight);
    }

    /// <summary>Le premier élément de ce nom sous <paramref name="root"/>, lui compris.</summary>
    private static FrameworkElement? Named(DependencyObject root, string name)
    {
        if (root is FrameworkElement element && element.Name == name)
        {
            return element;
        }
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            if (Named(VisualTreeHelper.GetChild(root, index), name) is { } found)
            {
                return found;
            }
        }
        return null;
    }

    private StudySessionViewModel? Session => DataContext as StudySessionViewModel;

    /// <summary>Pendant que la séance avance seule, Échap fait rester sur l'élément validé.</summary>
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && Session is { IsAdvancing: true } session)
        {
            session.StayCommand.Execute(null);
            e.Handled = true;
        }
    }

    /// <summary>
    /// Un clic ou la molette dans l'élément, pendant que la séance avance seule : on y reste, sauf sur le bouton qui mène à
    /// la suite, qui y va tout de suite.
    /// </summary>
    private void StayUnlessNext(DependencyObject? source)
    {
        if (Session is not { IsAdvancing: true } session)
        {
            return;
        }
        for (var element = source; element is not null; element = element is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element))
        {
            if (element is Button { Name: "NextButton" })
            {
                return;
            }
        }
        session.StayCommand.Execute(null);
    }
}
