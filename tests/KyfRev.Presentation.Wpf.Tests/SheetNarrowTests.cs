using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using KyfRev.Application.Model;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Une fiche dans une fenêtre plus étroite que sa feuille (rangée 41C) : la feuille s'ajuste à la place, entière, au lieu
/// de ranger son texte autrement ; un zoom choisi à la main est tenu, et la feuille se fait alors défiler de côté ;
/// l'en-tête et la bande de révision tiennent chacun sur une ligne. Avec <c>KYFREV_CAPTURES</c> (un dossier), chaque essai
/// y écrit les images qu'il a regardées.
/// </summary>
[TestClass]
public sealed class SheetNarrowTests
{
    private static string Body() => "# Mitose\n\n" + string.Join("\n\n", Enumerable.Range(1, 40).Select(part =>
        $"## Partie {part}\n\nUn paragraphe avec un **mot{part}** à retenir, assez long pour remplir une ligne de la feuille et un peu plus encore, jusqu'à la suivante."));

    /// <summary>La largeur qu'il faut à la lecture pour montrer une feuille A4 entière.</summary>
    private static double SheetWidth => new PageLayout(PageFormat.A4).WidthPixels + SystemParameters.VerticalScrollBarWidth + 8;

    [STATestMethod]
    [DataRow(ThemeKind.Light, 470d, 540d)]
    [DataRow(ThemeKind.Dark, 470d, 540d)]
    [DataRow(ThemeKind.Light, 900d, 700d)]
    [DataRow(ThemeKind.Dark, 900d, 700d)]
    [DataRow(ThemeKind.Light, 1200d, 740d)]
    [DataRow(ThemeKind.Dark, 1200d, 740d)]
    [DataRow(ThemeKind.Light, 2560d, 900d)]
    [DataRow(ThemeKind.Dark, 2560d, 900d)]
    public void A_sheet_wider_than_its_place_is_shown_whole_at_the_scale_that_fits(ThemeKind theme, double width, double height)
    {
        using var ui = new UiThread();
        using var scene = new SheetOpeningTests.Scene(Body(), theme, width, height, paged: true);
        var view = scene.View;
        var page = scene.Page;
        scene.Load();

        var room = view.SheetArea.ActualWidth;
        var fits = room >= SheetWidth;
        Assert.AreEqual(fits, page.FitZoom >= 1, $"place {room:0}, feuille {SheetWidth:0}");
        Assert.AreEqual(!fits, page.IsFitted);
        Assert.IsTrue(page.FollowsFit);
        Assert.AreEqual(1d, page.SheetZoom, "le zoom choisi n'est pas touché");
        Assert.AreEqual(Math.Min(1, page.FitZoom), page.ShownSheetZoom);
        Assert.IsGreaterThanOrEqualTo(SheetWidth - 0.5, view.SheetText.ActualWidth, "la feuille garde toute sa largeur : ses sauts de page sont ceux de la fenêtre large");
        Assert.IsLessThanOrEqualTo(room + 0.5, view.SheetText.ActualWidth * page.ShownSheetZoom, "et elle tient dans sa place");
        Assert.AreEqual(ScrollBarVisibility.Disabled, view.SheetScroll.HorizontalScrollBarVisibility, "ajustée, pas de barre de côté");
        Assert.AreEqual($"{Math.Round(page.ShownSheetZoom * 100):0} %", page.SheetZoomLabel, "l'étiquette dit l'échelle montrée");

        // L'en-tête : sous 600 points, « Retour » n'est plus que sa flèche, nommée pour l'infobulle et le lecteur d'écran.
        Assert.AreEqual(width < SheetPage.NarrowHeaderWidth ? Visibility.Collapsed : Visibility.Visible, view.BackLabel.Visibility);
        Assert.AreEqual(ReviewText.Back, view.BackButton.ToolTip);
        Assert.AreEqual(ReviewText.Back, System.Windows.Automation.AutomationProperties.GetName(view.BackButton));

        // La bande de révision : étroite, l'étape et son échéance sur une ligne, la frise repliée.
        var bar = Bar(view);
        var narrow = bar.BandContent.ActualWidth < ReviewBar.NarrowBand;
        Assert.AreEqual(narrow ? Visibility.Collapsed : Visibility.Visible, bar.StepsHolder.Visibility);
        Assert.AreEqual(narrow ? Visibility.Visible : Visibility.Collapsed, bar.StepsToggle.Visibility);
        Assert.AreEqual(narrow ? Visibility.Collapsed : Visibility.Visible, bar.CycleLines.Visibility);
        Assert.AreEqual(narrow ? Visibility.Visible : Visibility.Collapsed, bar.ValidateShortText.Visibility);
        Assert.AreEqual(narrow ? Visibility.Collapsed : Visibility.Visible, bar.ValidateText.Visibility);
        view.Capture($"etroit-lire-{theme}-{width:0}");
    }

    [STATestMethod]
    public void The_pages_of_a_narrow_window_are_those_of_a_wide_one()
    {
        using var ui = new UiThread();
        int Pages(double width, double height)
        {
            using var scene = new SheetOpeningTests.Scene(Body(), ThemeKind.Light, width, height, paged: true);
            scene.Load();
            UiThread.Until(() => !scene.View.SheetText.IsCounting && scene.View.SheetText.PageCount > 0);
            return scene.View.SheetText.PageCount;
        }

        var wide = Pages(1200, 740);
        Assert.IsGreaterThan(1, wide);
        Assert.AreEqual(wide, Pages(470, 540), "la feuille ajustée garde ses sauts de page");
    }

    [STATestMethod]
    public void A_zoom_chosen_by_hand_is_kept_and_the_sheet_scrolls_sideways()
    {
        using var ui = new UiThread();
        using var scene = new SheetOpeningTests.Scene(Body(), ThemeKind.Light, 470, 540, paged: true);
        var view = scene.View;
        var page = scene.Page;
        scene.Load();
        var fit = page.FitZoom;
        Assert.IsTrue(fit is > 0.5 and < 0.6, $"ajustée à {fit}");

        // « + » part de l'échelle montrée : de 55 % à 60 %. La feuille dépasse, elle se fait défiler de côté.
        page.ZoomSheetInCommand.Execute(null);
        TestShell.Flush();
        Assert.AreEqual(0.6, page.SheetZoom, 1e-9);
        Assert.IsFalse(page.FollowsFit);
        Assert.IsFalse(page.IsFitted);
        Assert.AreEqual("60 %", page.SheetZoomLabel);
        Assert.AreEqual(ScrollBarVisibility.Auto, view.SheetScroll.HorizontalScrollBarVisibility);
        Assert.AreEqual(SheetWidth, view.SheetText.Width, 0.5, "la feuille garde sa largeur");
        view.UpdateLayout();
        Assert.IsGreaterThan(view.SheetScroll.ViewportWidth, view.SheetScroll.ExtentWidth);

        // « 100 % » : tenu, même trop large pour la fenêtre.
        page.ResetSheetZoomCommand.Execute(null);
        TestShell.Flush();
        Assert.AreEqual(1d, page.SheetZoom);
        Assert.AreEqual(1d, page.ShownSheetZoom);
        Assert.AreEqual("100 %", page.SheetZoomLabel);
        view.UpdateLayout();
        view.Capture("etroit-zoom-a-la-main");

        // « − » depuis une feuille ajustée descend au cran du dessous.
        view.PageFitButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        TestShell.Flush();
        Assert.IsTrue(page.FollowsFit, "« Ajuster à la largeur » rend la main à l'ajustement");
        Assert.AreEqual(fit, page.ShownSheetZoom);
        Assert.AreEqual(ScrollBarVisibility.Disabled, view.SheetScroll.HorizontalScrollBarVisibility);
        Assert.IsTrue(double.IsNaN(view.SheetText.Width));
        page.ZoomSheetOutCommand.Execute(null);
        Assert.AreEqual(0.5, page.SheetZoom, 1e-9);
        Assert.IsFalse(page.ZoomSheetOutCommand.CanExecute(null));

        // Le curseur aussi choisit à la main.
        page.FollowFit();
        page.SheetZoomPercent = 80;
        Assert.AreEqual(0.8, page.SheetZoom, 1e-9);
        Assert.IsFalse(page.FollowsFit);

        // La fenêtre élargie : la feuille tient à 80 %, et s'ajustera de nouveau la prochaine fois.
        view.Width = 1200;
        scene.Window.Width = 1240;
        TestShell.Flush();
        view.UpdateLayout();
        TestShell.Flush();
        Assert.AreEqual(1d, page.FitZoom);
        Assert.IsTrue(page.FollowsFit);
        Assert.AreEqual(0.8, page.ShownSheetZoom, 1e-9);
    }

    [STATestMethod]
    public void A_place_narrower_than_the_editor_bar_stops_at_the_smallest_fit()
    {
        using var ui = new UiThread();
        using var scene = new SheetOpeningTests.Scene(Body(), ThemeKind.Light, 470, 540, paged: true);
        var page = scene.Page;
        var view = scene.View;
        scene.Load();
        Assert.IsTrue(page.IsFitted);

        // Presque plus de place (un volet ouvert dans une fenêtre minuscule) : l'échelle calculée serait négative. La
        // feuille s'arrête à son minimum, et la mesure se termine.
        view.SheetArea.Width = SheetPage.EditorBarRoom / 2;
        TestShell.Flush();
        view.UpdateLayout();
        view.FitSheet();
        Assert.AreEqual(SheetPageViewModel.MinimumFitZoom, page.FitZoom);
        Assert.AreEqual(SheetPageViewModel.MinimumFitZoom, page.ShownSheetZoom);

        // La place revenue, la feuille s'ajuste de nouveau.
        view.SheetArea.ClearValue(FrameworkElement.WidthProperty);
        TestShell.Flush();
        view.UpdateLayout();
        view.FitSheet();
        Assert.IsGreaterThan(SheetPageViewModel.MinimumFitZoom, page.FitZoom);
    }

    [STATestMethod]
    public void The_fit_has_bounds_and_an_endless_sheet_has_none()
    {
        using var ui = new UiThread();
        using var scene = new SheetOpeningTests.Scene(Body(), ThemeKind.Light, 470, 540, paged: false);
        var page = scene.Page;
        scene.Load();
        Assert.AreEqual(1d, page.FitZoom, "une fiche sans fin range son texte dans la place");
        Assert.IsFalse(page.IsFitted);
        Assert.IsTrue(double.IsNaN(scene.View.SheetText.Width));

        // La suite ne regarde que le modèle : la vue, elle, remesurerait la place.
        scene.View.DataContext = null;

        // Les bornes : jamais plus de 1, jamais si petit que rien ne se lit.
        page.FitZoom = 3;
        Assert.AreEqual(1d, page.FitZoom);
        page.FitZoom = 0;
        Assert.AreEqual(SheetPageViewModel.MinimumFitZoom, page.FitZoom);

        // Sous le minimum du curseur, l'ajustement descend quand même ; « − » n'a plus rien à faire.
        page.FitZoom = 0.4;
        Assert.AreEqual(0.4, page.ShownSheetZoom);
        Assert.AreEqual("40 %", page.SheetZoomLabel);
        Assert.IsFalse(page.ZoomSheetOutCommand.CanExecute(null));
        page.ZoomSheetInCommand.Execute(null);
        Assert.AreEqual(0.5, page.SheetZoom, 1e-9);
        Assert.IsFalse(page.FollowsFit);
    }

    [STATestMethod]
    public void The_narrow_review_band_says_the_step_on_one_line_and_unfolds_its_steps()
    {
        using var ui = new UiThread();
        using var scene = new SheetOpeningTests.Scene(Body(), ThemeKind.Light, 470, 540, paged: true);
        scene.Load();
        var bar = Bar(scene.View);
        var review = (ReviewBarViewModel)bar.DataContext;
        Assert.IsLessThan(ReviewBar.NarrowBand, bar.BandContent.ActualWidth);
        Assert.IsTrue(review.ShowsCycle && review.ShowsSteps);

        // Une ligne : « J1 · … », puis les boutons, à la même hauteur.
        Assert.AreEqual(review.State.Step, review.CompactStep);
        Assert.AreEqual(ReviewText.ValidateShortOf(review.State.Step!), review.ValidateShortLabel);
        Assert.AreEqual(review.CompactStep, bar.CompactStep.Text);
        Assert.AreEqual(review.CompactDue, bar.CompactDue.Text);
        Assert.AreEqual(review.StatusTitle, System.Windows.Automation.AutomationProperties.GetName(bar.StepsToggle));
        Assert.AreEqual(ReviewBar.NarrowStatusWidth, bar.Layout.MainMinWidth);
        var line = bar.StepsToggle.TranslatePoint(default, bar).Y;
        Assert.IsLessThan(bar.StepsToggle.ActualHeight, Math.Abs(line - bar.ValidateSlot.TranslatePoint(default, bar).Y), "sur la même ligne que « Valider »");
        var folded = bar.ActualHeight;

        // Le bouton déplie la frise au-dessus de la ligne, et la replie.
        bar.StepsToggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        scene.View.UpdateLayout();
        Assert.AreEqual(Visibility.Visible, bar.StepsHolder.Visibility);
        Assert.AreEqual(Dock.Top, DockPanel.GetDock(bar.StepsHolder));
        Assert.IsGreaterThan(folded, bar.ActualHeight);
        Assert.AreEqual(ReviewText.Steps, System.Windows.Automation.AutomationProperties.GetItemStatus(bar.StepsToggle));
        scene.View.Capture("etroit-bande-frise-ouverte");
        bar.StepsToggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        scene.View.UpdateLayout();
        Assert.AreEqual(Visibility.Collapsed, bar.StepsHolder.Visibility);
        Assert.AreEqual(folded, bar.ActualHeight, 0.5);

        // Élargie, la bande retrouve sa frise à gauche et ses deux lignes.
        scene.View.Width = 1200;
        scene.Window.Width = 1240;
        TestShell.Flush();
        scene.View.UpdateLayout();
        TestShell.Flush();
        Assert.AreEqual(Visibility.Visible, bar.StepsHolder.Visibility);
        Assert.AreEqual(Dock.Left, DockPanel.GetDock(bar.StepsHolder));
        Assert.AreEqual(Visibility.Collapsed, bar.StepsToggle.Visibility);
        Assert.AreEqual(Visibility.Visible, bar.CycleLines.Visibility);
        Assert.AreEqual(ReviewBar.WideStatusWidth, bar.Layout.MainMinWidth);
    }

    /// <summary>La bande de révision montrée sous la fiche.</summary>
    private static ReviewBar Bar(SheetPage view)
    {
        view.UpdateLayout();
        return Descendants(view).OfType<ReviewBar>().First();
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            yield return child;
            foreach (var descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }
}
