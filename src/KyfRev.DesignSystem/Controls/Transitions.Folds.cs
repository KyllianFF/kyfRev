using System.Windows;
using System.Windows.Controls;

namespace KyfRev.DesignSystem.Controls;

/// <summary>
/// Les lignes d'un dossier ou d'un groupe qui se replient (rangée 19, « Menu et volets ») : dans une liste qui se reconnaît
/// à ses clés (<see cref="NewcomerKeyProperty"/>), les lignes d'un dossier qu'on ouvre arrivent en courte cascade, même déjà
/// vues ; celles d'un dossier qu'on referme s'effacent à leur place pendant que la suite remonte. Jusqu'à
/// <see cref="MostFolded"/> lignes, toutes à l'écran ; au-delà, ou dans une liste qui défile hors de la vue, tout change d'un
/// coup comme avant.
/// </summary>
public static partial class Transitions
{
    /// <summary>Combien de lignes un dossier qui s'ouvre ou se referme anime au plus.</summary>
    public const int MostFolded = 40;

    /// <summary>
    /// Sur une liste à clés (<see cref="NewcomerKeyProperty"/>) dont les lignes se replient : les lignes qui paraissent ou
    /// partent ensemble (un dossier ouvert ou refermé) s'animent, et non trois au plus.
    /// </summary>
    public static readonly DependencyProperty FoldsProperty =
        DependencyProperty.RegisterAttached("Folds", typeof(bool), typeof(Transitions), new PropertyMetadata(false));

    /// <summary>Lit <see cref="FoldsProperty"/>.</summary>
    public static bool GetFolds(DependencyObject element) => (bool)(element ?? throw new ArgumentNullException(nameof(element))).GetValue(FoldsProperty);

    /// <summary>Écrit <see cref="FoldsProperty"/>.</summary>
    public static void SetFolds(DependencyObject element, bool value) => (element ?? throw new ArgumentNullException(nameof(element))).SetValue(FoldsProperty, value);

    /// <summary>La famille des lignes qui partent : celle des dossiers repliés pour une liste qui se replie, celle des listes sinon.</summary>
    internal static MotionKinds LeavingKind(ItemsControl list) => GetFolds(list) ? MotionKinds.Panels : MotionKinds.Lists;

    /// <summary>
    /// Une liste qui se replie vient de gagner des lignes qu'elle ne montrait pas juste avant (un dossier ouvert) : elles
    /// arrivent en courte cascade, de haut en bas.
    /// </summary>
    /// <returns>Combien de lignes arrivent ; aucune si ce n'est pas un dépliage.</returns>
    internal static int Unfold(ItemsControl list, string path)
    {
        if (!GetFolds(list) || !list.IsVisible || !Places.TryGetValue(list, out var before) || before.Rows.Count == 0)
        {
            return 0;
        }
        var shown = before.Rows.Select(place => place.Key).ToHashSet();
        var opened = Keyed(list.Items, path).Where(entry => !shown.Contains(entry.Key)).ToList();
        if (opened.Count == 0 || opened.Count > MostFolded || list.Items.Count - opened.Count != before.Items)
        {
            return 0;
        }
        var arrived = 0;
        foreach (var (item, _) in opened)
        {
            if (list.ItemContainerGenerator.ContainerFromItem(item) is FrameworkElement row
                && Enter(row, DesignKeys.NormalDuration, rise: NewcomerRise, kind: MotionKinds.Panels, delay: CascadeStep * Math.Min(arrived, CascadeRows - 1)))
            {
                arrived++;
            }
        }
        return arrived;
    }
}
