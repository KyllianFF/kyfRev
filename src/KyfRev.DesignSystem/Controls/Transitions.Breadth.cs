using System.Windows;
using System.Windows.Media.Animation;

namespace KyfRev.DesignSystem.Controls;

/// <summary>
/// Une colonne qui prend ou rend de la place à ce qui la longe : sa largeur glisse de l'ancienne à la nouvelle, et son
/// voisin, que la mise en page étire, grandit ou rétrécit avec elle, à l'aller comme au retour. Au contraire de
/// <see cref="Resize"/>, la mise en page est refaite à chaque image : c'est le seul moyen pour que le voisin change de
/// largeur peu à peu au lieu de sauter. À garder pour des vues légères (une liste d'une dizaine de lignes), jamais à côté
/// d'une longue fiche.
/// </summary>
public static partial class Transitions
{
    /// <summary>
    /// La largeur que l'élément doit avoir, à la place de <see cref="FrameworkElement.Width"/> : quand elle change, la vue à
    /// l'écran, il y glisse. Avant d'être à l'écran, caché, ou les animations coupées, il la prend d'un coup.
    /// </summary>
    public static readonly DependencyProperty BreadthProperty =
        DependencyProperty.RegisterAttached("Breadth", typeof(double), typeof(Transitions), new PropertyMetadata(double.NaN, OnBreadth));

    /// <summary>
    /// Voile (vrai) ou dévoile (faux) l'élément : il s'efface en fondu puis ne se voit ni ne s'atteint plus, tout en gardant
    /// sa place ; dévoilé, il revient en fondu. Le contenu d'une colonne qui se replie par <see cref="BreadthProperty"/> :
    /// il part et revient dans le même temps qu'elle.
    /// </summary>
    public static readonly DependencyProperty VeiledProperty =
        DependencyProperty.RegisterAttached("Veiled", typeof(bool?), typeof(Transitions), new PropertyMetadata(null, OnVeiled));

    // Combien de fois l'élément a glissé vers une largeur, ou changé de voile en fondu (pour les essais).
    private static readonly DependencyProperty BreadthGlidesProperty =
        DependencyProperty.RegisterAttached("BreadthGlides", typeof(int), typeof(Transitions), new PropertyMetadata(0));

    // Le numéro du dernier changement de voile : la fin d'un fondu plus ancien ne décide plus de rien.
    private static readonly DependencyProperty VeilRunProperty =
        DependencyProperty.RegisterAttached("VeilRun", typeof(int), typeof(Transitions), new PropertyMetadata(0));

    /// <summary>Lit <see cref="BreadthProperty"/>.</summary>
    public static double GetBreadth(DependencyObject element) => (double)(element ?? throw new ArgumentNullException(nameof(element))).GetValue(BreadthProperty);

    /// <summary>Écrit <see cref="BreadthProperty"/>.</summary>
    public static void SetBreadth(DependencyObject element, double value) => (element ?? throw new ArgumentNullException(nameof(element))).SetValue(BreadthProperty, value);

    /// <summary>Lit <see cref="VeiledProperty"/>.</summary>
    public static bool? GetVeiled(DependencyObject element) => (bool?)(element ?? throw new ArgumentNullException(nameof(element))).GetValue(VeiledProperty);

    /// <summary>Écrit <see cref="VeiledProperty"/>.</summary>
    public static void SetVeiled(DependencyObject element, bool? value) => (element ?? throw new ArgumentNullException(nameof(element))).SetValue(VeiledProperty, value);

    /// <summary>Combien de fois l'élément a glissé vers une largeur, ou changé de voile en fondu (pour les essais).</summary>
    internal static int BreadthGlidesOf(FrameworkElement element) => (int)element.GetValue(BreadthGlidesProperty);

    private static void OnBreadth(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        if (target is not FrameworkElement element)
        {
            return;
        }
        var to = (double)e.NewValue;
        var from = element.ActualWidth;
        // La largeur de maintenant, glissement en cours compris, est le point de départ du suivant.
        element.BeginAnimation(FrameworkElement.WidthProperty, null);
        element.Width = to;
        if (double.IsNaN(to) || !element.IsLoaded || !element.IsVisible || Math.Abs(from - to) < 0.5
            || !Moves(element, DesignKeys.NormalDuration, out var duration, MotionKinds.Panels))
        {
            return;
        }
        element.SetValue(BreadthGlidesProperty, BreadthGlidesOf(element) + 1);
        element.BeginAnimation(FrameworkElement.WidthProperty, new DoubleAnimation(from, to, duration) { EasingFunction = Ease, FillBehavior = FillBehavior.Stop });
    }

    private static void OnVeiled(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        if (target is not FrameworkElement element || e.NewValue is not bool veiled)
        {
            return;
        }
        var run = (int)element.GetValue(VeilRunProperty) + 1;
        element.SetValue(VeilRunProperty, run);
        var was = element.Visibility == Visibility.Visible ? element.Opacity : 0;
        element.BeginAnimation(UIElement.OpacityProperty, null);
        var duration = TimeSpan.Zero;
        // La première valeur est un point de départ, pas un changement.
        var moves = e.OldValue is bool && element.IsLoaded && Moves(element, DesignKeys.NormalDuration, out duration, MotionKinds.Panels);
        if (!moves)
        {
            element.Visibility = veiled ? Visibility.Hidden : Visibility.Visible;
            return;
        }
        element.SetValue(BreadthGlidesProperty, BreadthGlidesOf(element) + 1);
        // Il reste à l'écran le temps de s'effacer ; voilé, il ne prend plus ni le clavier ni le lecteur d'écran.
        element.Visibility = Visibility.Visible;
        var fade = new DoubleAnimation(was, veiled ? 0 : 1, duration) { EasingFunction = Ease, FillBehavior = FillBehavior.Stop };
        fade.Completed += (_, _) =>
        {
            if (veiled && (int)element.GetValue(VeilRunProperty) == run)
            {
                element.Visibility = Visibility.Hidden;
            }
        };
        element.BeginAnimation(UIElement.OpacityProperty, fade);
    }
}
