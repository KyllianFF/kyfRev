using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using KyfRev.DesignSystem.Controls;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.DesignSystem.Tests;

/// <summary>
/// Les animations restantes de la rangée 19 : un dossier qui s'ouvre fait arriver ses lignes en cascade et, refermé, les
/// efface pendant que la suite remonte ; un bloc qui paraît monte en fondu ; un contenu qui change arrive en fondu.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class FoldsAndSwapsTests
{
    private sealed record Folder(string Path);

    private static Folder[] Folders(params string[] paths) => [.. paths.Select(path => new Folder(path))];

    private static FrameworkElement RowOf(ItemsControl list, int index) => (FrameworkElement)list.ItemContainerGenerator.ContainerFromIndex(index);

    private static void Wait(Func<bool> done, int milliseconds = 3000)
    {
        var limit = DateTime.UtcNow.AddMilliseconds(milliseconds);
        var frame = new System.Windows.Threading.DispatcherFrame();
        var timer = new System.Windows.Threading.DispatcherTimer(
            TimeSpan.FromMilliseconds(15),
            System.Windows.Threading.DispatcherPriority.Background,
            (_, _) => frame.Continue = !done() && DateTime.UtcNow < limit,
            System.Windows.Threading.Dispatcher.CurrentDispatcher);
        timer.Start();
        System.Windows.Threading.Dispatcher.PushFrame(frame);
        timer.Stop();
    }

    [STATestMethod]
    public void A_folder_that_opens_lets_its_rows_arrive_and_one_that_closes_lets_them_fade()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var list = new ItemsControl { ItemsSource = Folders("Bio", "Chimie", "Maths") };
        Transitions.SetNewcomerKey(list, "Path");
        Transitions.SetFolds(list, true);
        var host = Host.Of(design, new AdornerDecorator { Child = list });
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 400 }) { RootVisual = host };
        Host.Layout(host);
        Transitions.Welcome(list);
        Host.Flush();
        Assert.IsTrue(Transitions.GetFolds(list));
        Assert.AreEqual(MotionKinds.Panels, Transitions.LeavingKind(list), "un dossier replié est de la famille « Menu et volets »");

        // « Bio » s'ouvre : ses cinq sous-dossiers, plus que trois, arrivent quand même, en cascade, déjà vus ou non.
        var opened = Folders("Bio", "Bio/1", "Bio/2", "Bio/3", "Bio/4", "Bio/5", "Chimie", "Maths");
        list.ItemsSource = opened;
        Host.Layout(host);
        Assert.AreEqual(5, Transitions.Welcome(list));
        Assert.IsTrue(RowOf(list, 1).HasAnimatedProperties);
        Assert.IsFalse(RowOf(list, 0).HasAnimatedProperties, "le dossier lui-même ne bouge pas");
        Wait(() => RowOf(list, 5).Opacity >= 1);
        Host.Flush();

        // Il se referme : les cinq s'effacent à leur place, la suite remonte en glissant.
        var layer = AdornerLayer.GetAdornerLayer(list)!;
        list.ItemsSource = Folders("Bio", "Chimie", "Maths");
        Host.Layout(host);
        Assert.AreEqual(0, Transitions.Welcome(list));
        Assert.HasCount(5, layer.GetAdorners(list)!);
        Assert.IsInstanceOfType<TranslateTransform>(RowOf(list, 1).RenderTransform, "« Chimie » repart d'où elle était");
        Wait(() => layer.GetAdorners(list) is null);

        // Rouvert de nouveau : même déjà vus, ils arrivent (ce n'est pas une ligne nouvelle, c'est un dossier qui s'ouvre).
        list.ItemsSource = opened;
        Host.Layout(host);
        Assert.AreEqual(5, Transitions.Welcome(list));
        Host.Flush();

        // Une liste qui n'est pas un dépliage (autant de lignes, autres clés ; ou trop de lignes) : rien de plus qu'avant.
        list.ItemsSource = Folders("Bio", "Physique", "Bio/2", "Bio/3", "Bio/4", "Bio/5", "Chimie", "Maths");
        Host.Layout(host);
        Assert.AreEqual(0, Transitions.Unfold(list, "Path"));
        Transitions.SetFolds(list, false);
        Assert.AreEqual(0, Transitions.Unfold(list, "Path"));
        Assert.AreEqual(MotionKinds.Lists, Transitions.LeavingKind(list));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.GetFolds(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.SetFolds(null!, true));
    }

    [STATestMethod]
    public void A_list_made_again_by_a_wider_window_is_not_a_row_taken_away()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var list = new ItemsControl { ItemsSource = Folders("a", "b", "c", "d"), Width = 300 };
        Transitions.SetNewcomerKey(list, "Path");
        var host = Host.Of(design, new AdornerDecorator { Child = list });
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };
        Host.Layout(host);
        Transitions.Welcome(list);
        Host.Flush();

        // La fenêtre s'élargit, la page met une partie des lignes dans une autre colonne : rien ne s'anime (plan, règle 8).
        list.Width = 400;
        list.ItemsSource = Folders("a", "b", "c");
        Host.Layout(host);
        Assert.AreEqual(0, Transitions.Close(list));
    }

    [STATestMethod]
    public void A_block_that_shows_rises_and_a_content_that_changes_fades_in()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var summary = new Border { Height = 40 };
        var preview = new Border { Height = 40 };
        var state = new Border { Height = 20 };
        Transitions.SetAppears(summary, false);
        Transitions.SetSwapKey(preview, "Mitose");
        Transitions.SetSwapKind(preview, MotionKinds.Lists);
        Transitions.SetSwapKey(state, "Saved");
        Transitions.SetSwapKind(state, MotionKinds.Feedback);
        var host = Host.Of(design, new StackPanel { Children = { summary, preview, state } });
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };
        Host.Layout(host);
        Host.Flush();
        Assert.AreEqual(Visibility.Collapsed, summary.Visibility, "posé avant d'être à l'écran : caché d'un coup");
        Assert.AreEqual(0, Transitions.SwapsOf(summary));

        // Le bilan paraît : il monte en fondu.
        Transitions.SetAppears(summary, true);
        Assert.AreEqual(Visibility.Visible, summary.Visibility);
        Assert.AreEqual(1, Transitions.SwapsOf(summary));
        Wait(() => summary.Opacity >= 1 && summary.RenderTransform is TranslateTransform { Y: 0 });
        Assert.IsTrue(summary.RenderTransform is TranslateTransform { Y: 0 } || summary.RenderTransform == Transform.Identity);
        Transitions.SetAppears(summary, true);
        Assert.AreEqual(1, Transitions.SwapsOf(summary), "déjà là, il ne recommence pas");
        Transitions.SetAppears(summary, false);
        Assert.AreEqual(Visibility.Collapsed, summary.Visibility, "caché, il part d'un coup");
        Transitions.SetAppears(summary, null);
        Assert.AreEqual(Visibility.Collapsed, summary.Visibility, "sans valeur, rien n'est décidé");

        // Une autre fiche dans l'aperçu : il arrive en fondu ; la même, ou rien, ne bouge pas.
        Transitions.SetSwapKey(preview, "Méiose");
        Assert.AreEqual(1, Transitions.SwapsOf(preview));
        Assert.AreEqual(MotionKinds.Lists, Transitions.GetSwapKind(preview));
        Transitions.SetSwapKey(preview, "Méiose");
        Transitions.SetSwapKey(preview, null);
        Transitions.SetSwapKey(preview, "Mitose");
        Assert.AreEqual(1, Transitions.SwapsOf(preview));
        Assert.AreEqual("Mitose", Transitions.GetSwapKey(preview));
        Wait(() => preview.Opacity >= 1);

        // « Enregistré » : un retour au toucher, sur la durée courte.
        Transitions.SetSwapKey(state, "Saving");
        Assert.AreEqual(1, Transitions.SwapsOf(state));
        Wait(() => state.Opacity >= 1);

        // Animations réduites : tout change d'un coup.
        design.ReducedMotion = true;
        Transitions.SetSwapKey(preview, "Rome");
        Transitions.SetAppears(summary, true);
        Assert.AreEqual(1, Transitions.SwapsOf(preview));
        Assert.AreEqual(1, Transitions.SwapsOf(summary));
        Assert.AreEqual(Visibility.Visible, summary.Visibility);
        Transitions.SetAppears(new TextElementHolder(), true);
        Transitions.SetSwapKey(new TextElementHolder(), "x");
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.GetAppears(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.SetAppears(null!, true));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.GetSwapKey(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.SetSwapKey(null!, 1));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.GetSwapKind(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.SetSwapKind(null!, MotionKinds.Views));
        Assert.IsNull(Transitions.GetAppears(new Border()));
    }

    /// <summary>Un objet de dépendance qui n'est pas un élément : les propriétés n'y font rien.</summary>
    private sealed class TextElementHolder : DependencyObject;
}
