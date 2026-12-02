using System.Windows;

namespace KyfRev.DesignSystem.Controls;

/// <summary>
/// Ce qui paraît, et ce qui change de contenu (rangée 19 des maquettes, plan des animations) : un bloc qui se montre
/// (le bilan de fin de séance) monte de quelques pixels en fondu ; un bloc dont le contenu est remplacé (l'aperçu d'une
/// fiche, l'élément suivant de la séance, la section des Paramètres avec son titre) arrive en fondu. Rien ne bouge la
/// première fois que la vue s'affiche : seul un changement, une fois à l'écran, s'anime.
/// </summary>
public static partial class Transitions
{
    /// <summary>De combien un bloc monte en paraissant (<see cref="AppearsProperty"/>).</summary>
    public const double AppearRise = 8;

    /// <summary>
    /// Montre (vrai) ou cache (faux) l'élément, à la place d'une liaison sur <see cref="UIElement.Visibility"/>. Montré une
    /// fois la vue à l'écran, il monte de <see cref="AppearRise"/> pixels en fondu ; caché, il part d'un coup.
    /// </summary>
    public static readonly DependencyProperty AppearsProperty =
        DependencyProperty.RegisterAttached("Appears", typeof(bool?), typeof(Transitions), new PropertyMetadata(null, OnAppears));

    /// <summary>
    /// Sur un bloc dont le contenu change : ce qui le distingue (la fiche montrée, l'élément en cours, la section choisie).
    /// Quand la valeur change, une fois le bloc à l'écran, il arrive en fondu avec son nouveau contenu.
    /// </summary>
    public static readonly DependencyProperty SwapKeyProperty =
        DependencyProperty.RegisterAttached("SwapKey", typeof(object), typeof(Transitions), new PropertyMetadata(null, OnSwapKey));

    /// <summary>
    /// La famille de l'animation de <see cref="SwapKeyProperty"/> et de <see cref="AppearsProperty"/> : un changement de vue par défaut. Un retour
    /// au toucher (l'état « Enregistré ») change sur la durée courte.
    /// </summary>
    public static readonly DependencyProperty SwapKindProperty =
        DependencyProperty.RegisterAttached("SwapKind", typeof(MotionKinds), typeof(Transitions), new PropertyMetadata(MotionKinds.Views));

    // Combien de fois l'élément a paru ou changé en fondu (pour les essais).
    private static readonly DependencyProperty SwapsProperty =
        DependencyProperty.RegisterAttached("Swaps", typeof(int), typeof(Transitions), new PropertyMetadata(0));

    /// <summary>Lit <see cref="AppearsProperty"/>.</summary>
    public static bool? GetAppears(DependencyObject element) => (bool?)(element ?? throw new ArgumentNullException(nameof(element))).GetValue(AppearsProperty);

    /// <summary>Écrit <see cref="AppearsProperty"/>.</summary>
    public static void SetAppears(DependencyObject element, bool? value) => (element ?? throw new ArgumentNullException(nameof(element))).SetValue(AppearsProperty, value);

    /// <summary>Lit <see cref="SwapKeyProperty"/>.</summary>
    public static object? GetSwapKey(DependencyObject element) => (element ?? throw new ArgumentNullException(nameof(element))).GetValue(SwapKeyProperty);

    /// <summary>Écrit <see cref="SwapKeyProperty"/>.</summary>
    public static void SetSwapKey(DependencyObject element, object? value) => (element ?? throw new ArgumentNullException(nameof(element))).SetValue(SwapKeyProperty, value);

    /// <summary>Lit <see cref="SwapKindProperty"/>.</summary>
    public static MotionKinds GetSwapKind(DependencyObject element) => (MotionKinds)(element ?? throw new ArgumentNullException(nameof(element))).GetValue(SwapKindProperty);

    /// <summary>Écrit <see cref="SwapKindProperty"/>.</summary>
    public static void SetSwapKind(DependencyObject element, MotionKinds value) => (element ?? throw new ArgumentNullException(nameof(element))).SetValue(SwapKindProperty, value);

    /// <summary>Combien de fois l'élément a paru ou changé en fondu (pour les essais).</summary>
    internal static int SwapsOf(FrameworkElement element) => (int)element.GetValue(SwapsProperty);

    private static void OnAppears(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        if (target is not FrameworkElement element || e.NewValue is not bool shown)
        {
            return;
        }
        var was = element.Visibility == Visibility.Visible;
        element.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        // La vue qui s'ouvre montre tout d'un coup ; seul un bloc qui paraît, la vue déjà à l'écran, monte en fondu.
        if (shown && !was && element.IsLoaded && EnterOnceShown(element, DesignKeys.NormalDuration, rise: AppearRise, kind: GetSwapKind(element)))
        {
            element.SetValue(SwapsProperty, SwapsOf(element) + 1);
        }
    }

    private static void OnSwapKey(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        // Un contenu qui paraît (rien avant) n'est pas un contenu qui change ; une vue pas encore à l'écran ne bouge pas.
        if (target is FrameworkElement element && e.OldValue is not null && e.NewValue is not null && !Equals(e.OldValue, e.NewValue)
            && element.IsLoaded && element.IsVisible
            && EnterOnceShown(element, GetSwapKind(element) == MotionKinds.Feedback ? DesignKeys.FastDuration : DesignKeys.NormalDuration, kind: GetSwapKind(element)))
        {
            element.SetValue(SwapsProperty, SwapsOf(element) + 1);
        }
    }
}
