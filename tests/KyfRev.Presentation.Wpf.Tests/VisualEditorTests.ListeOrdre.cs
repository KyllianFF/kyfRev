using System.Windows;
using System.Windows.Controls.Primitives;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Editing;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 33C en écriture : « À réviser dans l'ordre », dans le groupe Paragraphe du ruban, pose ou retire la ligne
/// <c>&lt;!-- kyfrev liste ordre --&gt;</c> au-dessus de la liste numérotée du curseur, et une petite flèche le montre
/// dans la marge des numéros. Avec <c>KYFREV_CAPTURES</c> (un dossier), chaque essai y écrit les images qu'il a regardées.
/// </summary>
public sealed partial class VisualEditorTests
{
    private const string Layers = "## Les sept couches, de bas en haut\n\n1. Physique\n2. Liaison de données\n3. Réseau\n4. Transport\n\nAprès la liste.\n";

    [EngineTest]
    [DataRow(1280, ThemeKind.Light)]
    [DataRow(470, ThemeKind.Dark)]
    [DataRow(1280, ThemeKind.HighContrast)]
    public void The_ribbon_marks_a_numbered_list_to_review_in_order(int width, ThemeKind theme)
    {
        using var scene = new Scene(Layers, width, theme);
        UiThread.Until(() => scene.Shown.Contains("Physique", StringComparison.Ordinal));
        var ribbon = scene.SheetPage.Ribbon;
        var name = $"liste-ordre-{width}-{theme switch { ThemeKind.Dark => "sombre", ThemeKind.HighContrast => "contraste", _ => "clair" }}";

        scene.PlaceCaretIn("Après la liste.");
        UiThread.Until(() => scene.Editor.Tools is { InOrder: null });
        Assert.IsFalse(scene.Editor.ToggleInOrderCommand.CanExecute(null), "hors d'une liste numérotée, le bouton ne peut rien");
        Assert.IsFalse(ribbon.InOrderBox.IsEnabled);

        scene.PlaceCaretIn("Réseau");
        UiThread.Until(() => scene.Editor.Tools is { InOrder: false });
        Assert.IsTrue(ribbon.InOrderBox.IsEnabled);
        Assert.IsFalse(ribbon.InOrderBox.IsChecked);
        var before = Box(scene, ".ProseMirror ol");

        scene.Editor.ToggleInOrderCommand.Execute(null);
        UiThread.Until(() => scene.Editor.Tools is { InOrder: true });
        UiThread.Until(() => scene.OnDisk == Layers.Replace("\n\n1. ", "\n\n<!-- kyfrev liste ordre -->\n1. ", StringComparison.Ordinal));
        Assert.IsTrue(ribbon.InOrderBox.IsChecked);
        Assert.AreEqual("true", scene.Script("document.querySelector('.ProseMirror ol').hasAttribute('data-ordre')"));
        Assert.AreEqual("false", scene.Script("document.querySelector('.ProseMirror').innerText.includes('kyfrev')"), "la ligne n'est pas dans le texte");
        Assert.AreEqual("0", scene.Script("document.querySelectorAll('.ProseMirror .bloc-brut').length"), "ni en bloc Markdown");
        Assert.AreNotEqual("\"rgba(0, 0, 0, 0)\"", scene.Script("getComputedStyle(document.querySelector('.ProseMirror ol'), '::before').borderLeftColor"), "la flèche se voit");
        CollectionAssert.AreEqual(before, Box(scene, ".ProseMirror ol"), "la marque ne déplace rien");
        Snap(scene, name);

        if (width < EditorRibbon.CompactWidth)
        {
            // À l'étroit, la barre courte : « Mise en forme » ouvre le volet de l'Accueil, où le bouton est coché.
            Assert.IsTrue(ribbon.IsCompact);
            ribbon.FormatToggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            TestShell.Flush();
            Assert.IsTrue(ribbon.IsPanelOpen);
            Assert.IsTrue(ribbon.InOrderBox.IsVisible && ribbon.InOrderBox.IsChecked == true);
            Snap(scene, name + "-volet");
            ribbon.FormatToggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            TestShell.Flush();
        }

        // Ctrl+Z la retire : la fiche redevient celle d'avant, à l'octet.
        scene.Editor.UndoCommand.Execute(null);
        UiThread.Until(() => scene.Editor.Tools is { InOrder: false });
        UiThread.Until(() => scene.OnDisk == Layers);
        Assert.AreEqual("false", scene.Script("document.querySelector('.ProseMirror ol').hasAttribute('data-ordre')"));
    }

    /// <summary>Une fiche qui a déjà la ligne s'ouvre avec la liste marquée, et le bouton la retire sans toucher au reste.</summary>
    [EngineTest]
    public void A_list_already_in_order_opens_marked_and_the_ribbon_takes_the_line_away()
    {
        const string marked = "## DHCP\n<!-- kyfrev liste ordre -->\n1. Discover — le client cherche\n2. Offer\n\nFin.\n";
        using var scene = new Scene(marked, 1280);
        UiThread.Until(() => scene.Shown.Contains("Discover", StringComparison.Ordinal));
        Assert.AreEqual("true", scene.Script("document.querySelector('.ProseMirror ol').hasAttribute('data-ordre')"));
        Assert.AreEqual("false", scene.Script("document.querySelector('.ProseMirror').innerText.includes('kyfrev')"));
        Assert.AreEqual("\"À réviser dans l'ordre\"", scene.Script("document.querySelector('.ProseMirror ol').getAttribute('aria-description')"), "le lecteur d'écran le dit");

        scene.PlaceCaretIn("Offer");
        UiThread.Until(() => scene.Editor.Tools is { InOrder: true });
        scene.Editor.ToggleInOrderCommand.Execute(null);
        UiThread.Until(() => scene.OnDisk == "## DHCP\n1. Discover — le client cherche\n2. Offer\n\nFin.\n");
        UiThread.Until(() => scene.Editor.Tools is { InOrder: false });
    }
}
