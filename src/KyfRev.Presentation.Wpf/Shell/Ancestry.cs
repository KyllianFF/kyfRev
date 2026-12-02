using System.Windows;
using System.Windows.Media;

namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>Ce qui contient un élément, de lui jusqu'à la fenêtre : par l'arbre visuel, ou l'arbre logique là où le visuel s'arrête.</summary>
internal static class Ancestry
{
    /// <summary>L'élément, puis ce qui le contient, jusqu'en haut.</summary>
    public static IEnumerable<DependencyObject> Of(DependencyObject? node)
    {
        while (node is not null)
        {
            yield return node;
            node = (node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : null) ?? LogicalTreeHelper.GetParent(node);
        }
    }
}
