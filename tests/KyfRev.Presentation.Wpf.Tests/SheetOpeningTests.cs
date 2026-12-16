using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KyfRev.Application.Model;
using KyfRev.DesignSystem.Controls;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// L'ouverture d'une fiche (rangée 41) : son cadre et une feuille en attente dès la première image, le texte ensuite ; un volet
/// trouvé ouvert posé sans glisser ; le nombre de pages et de trous écrit une seule fois. Avec <c>KYFREV_CAPTURES</c> (un
/// dossier), chaque essai y écrit les images qu'il a regardées.
/// </summary>
[TestClass]
public sealed class SheetOpeningTests
{
    /// <summary>Une fiche assez longue pour se construire en plusieurs morceaux, avec un plan et des mots en gras.</summary>
    private static string Body() => "# Mitose\n\n" + string.Join("\n\n", Enumerable.Range(1, 220).Select(part =>
        $"## Partie {part}\n\nUn paragraphe avec un **mot{part}** à retenir, assez long pour remplir une ligne de la feuille et un peu plus encore, jusqu'à la suivante."));

    [STATestMethod]
    [DataRow(ThemeKind.Light, 470d, 500d)]
    [DataRow(ThemeKind.Dark, 470d, 500d)]
    [DataRow(ThemeKind.Light, 900d, 700d)]
    [DataRow(ThemeKind.Dark, 900d, 700d)]
    [DataRow(ThemeKind.Light, 1200d, 740d)]
    [DataRow(ThemeKind.Dark, 1200d, 740d)]
    [DataRow(ThemeKind.Light, 2560d, 900d)]
    [DataRow(ThemeKind.Dark, 2560d, 900d)]
    public void A_sheet_shows_its_frame_and_a_waiting_sheet_at_once_then_its_text(ThemeKind theme, double width, double height)
    {
        using var ui = new UiThread();
        using var scene = new Scene(Body(), theme, width, height, paged: true);
        var view = scene.View;
        var loading = view.Loading;

        // Avant d'avoir rien lu : le cadre est là, et la feuille en attente tient la place du texte.
        Assert.IsTrue(scene.Page.ShowsOpening);
        Assert.IsTrue(scene.Page.IsSettling);
        Assert.IsTrue(Transitions.GetSettling(view.SheetText), "tout ce que la page contient sait qu'elle se pose");
        Assert.AreEqual(Visibility.Visible, loading.Visibility);
        Assert.IsGreaterThan(100, loading.ActualHeight, "elle occupe la place du texte");
        Assert.AreEqual(Visibility.Visible, view.OpeningColumn.Visibility);
        Assert.AreEqual(Visibility.Collapsed, view.OpeningText.Visibility);
        Assert.IsNotNull(view.OpeningPaper.Background, "une feuille de papier, puisque la mise en page en a une");
        Assert.IsGreaterThan(0, view.OpeningPaper.Padding.Left, "ses traits sont dans les marges de la feuille");
        Assert.IsLessThanOrEqualTo(view.SheetArea.ActualWidth + 0.5, view.OpeningColumn.ActualWidth, "elle tient dans la vue");
        Assert.IsTrue(view.OpeningLines.Children.OfType<Skeleton>().All(line => !line.IsAnimated), "ses traits ne pulsent pas");
        Assert.IsFalse(loading.IsHitTestVisible);
        Assert.AreEqual(ReviewText.OpeningSheet, System.Windows.Automation.AutomationProperties.GetName(loading));
        view.Capture($"ouverture-attente-{theme}-{width:0}");

        // Lue : la feuille en attente a rendu sa place, la fiche est posée.
        scene.Load();
        Assert.IsFalse(scene.Page.ShowsOpening);
        Assert.IsFalse(scene.Page.IsSettling);
        Assert.IsFalse(Transitions.GetSettling(view.SheetText));
        Assert.AreEqual(Visibility.Collapsed, loading.Visibility);
        Assert.AreEqual(1d, view.SheetText.Opacity);
        Assert.IsNotNull(view.SheetText.Document);
        view.Capture($"ouverture-lue-{theme}-{width:0}");
    }

    [STATestMethod]
    public void The_waiting_sheet_takes_the_shape_of_the_sheet_to_come()
    {
        using var ui = new UiThread();
        // Sans fin : des traits sur le fond, sans feuille ni marges.
        using (var endless = new Scene(Body(), ThemeKind.Light, 1200, 700, paged: false))
        {
            Assert.AreEqual(0d, endless.View.ShowOpening(endless.Page));
            Assert.IsNull(endless.View.OpeningPaper.Background);
            Assert.AreEqual(default, endless.View.OpeningPaper.BorderThickness);
            Assert.AreEqual(Visibility.Visible, endless.View.OpeningColumn.Visibility);
            endless.View.Capture("ouverture-attente-sans-fin");
        }

        // Une feuille : ses marges, réduites avec elle quand la vue est plus étroite.
        double wide;
        using (var paged = new Scene(Body(), ThemeKind.Light, 1400, 700, paged: true))
        {
            wide = paged.View.ShowOpening(paged.Page);
            Assert.AreEqual(Math.Round(paged.Page.PageSetup!.Layout.MarginPixels), wide);
            Assert.AreEqual(new Thickness(wide, 0, wide, 0), paged.View.OpeningHead.Margin);
            Assert.AreEqual(new Thickness(1, 1, 1, 0), paged.View.OpeningPaper.BorderThickness);
            // Revenue sans fin, elle perd sa feuille.
            paged.Page.PageSetup.SetFormatCommand.Execute("endless");
            Assert.AreEqual(0d, paged.View.ShowOpening(paged.Page));
            Assert.IsNull(paged.View.OpeningPaper.Background);
        }
        using (var narrow = new Scene(Body(), ThemeKind.Light, 300, 500, paged: true))
        {
            var inset = narrow.View.ShowOpening(narrow.Page);
            Assert.IsGreaterThan(0, inset);
            Assert.IsLessThan(wide, inset, "dans une vue très étroite, la marge laisse leur place aux traits");
        }

        // En contraste élevé : pas de traits gris, une ligne de texte.
        using var contrast = new Scene(Body(), ThemeKind.HighContrast, 900, 700, paged: true);
        Assert.AreEqual(Visibility.Collapsed, contrast.View.OpeningColumn.Visibility);
        Assert.AreEqual(Visibility.Visible, contrast.View.OpeningText.Visibility);
        Assert.AreEqual(ReviewText.OpeningSheet, contrast.View.OpeningText.Text);
        contrast.View.Capture("ouverture-attente-contraste");
    }

    [STATestMethod]
    public void An_outline_found_open_takes_its_place_at_once_and_still_slides_when_asked()
    {
        using var ui = new UiThread();
        using var scene = new Scene(Body(), ThemeKind.Light, 1500, 760, paged: false);
        var pane = scene.View.OutlinePane;
        var slid = false;
        // Les essais coupent les transitions ; celui-ci les rend, le temps de les voir.
        Transitions.Skip = false;
        try
        {
            Assert.AreEqual(Visibility.Collapsed, pane.Visibility, "rien de lu : la fiche ne sait pas encore qu'elle a un plan");
            scene.Page.LoadCommand.Execute(null);
            UiThread.Until(() =>
            {
                slid |= pane.Clip is RectangleGeometry;
                return !scene.Page.IsSettling;
            });
            Assert.IsTrue(scene.Page.ShowsOutline);
            Assert.AreEqual(Visibility.Visible, pane.Visibility);
            Assert.IsFalse(slid, "trouvé ouvert, le plan est à sa place d'un coup : il ne pousse pas le texte");
            Assert.IsFalse(scene.View.FollowPane(scene.Page), "et le texte n'a rien à suivre");
            Assert.IsFalse(scene.View.Centered().Any(element => element.RenderTransform is TranslateTransform { X: not 0 }));

            // Fermé puis rouvert à la main : il glisse comme avant.
            scene.Page.IsOutlineOn = false;
            UiThread.AsSoonAs(() =>
            {
                slid |= pane.Clip is RectangleGeometry;
                return pane.Visibility == Visibility.Collapsed;
            });
            Assert.IsTrue(slid, "refermé à la main, il glisse");
            slid = false;
            scene.Page.IsOutlineOn = true;
            UiThread.AsSoonAs(() =>
            {
                slid |= pane.Clip is RectangleGeometry;
                return slid && pane.Clip is null;
            });
            Assert.IsTrue(slid, "rouvert à la main, il glisse");
        }
        finally
        {
            Transitions.Skip = true;
        }
    }

    [STATestMethod]
    public void The_text_fades_in_over_the_waiting_sheet()
    {
        using var ui = new UiThread();
        using var scene = new Scene(Body(), ThemeKind.Dark, 1200, 740, paged: true);
        var view = scene.View;
        Transitions.Skip = false;
        try
        {
            var faded = false;
            var crossed = false;
            var empty = false;
            scene.Page.LoadCommand.Execute(null);
            UiThread.AsSoonAs(() =>
            {
                var waiting = view.Loading.Visibility == Visibility.Visible ? view.Loading.Opacity : 0;
                faded |= view.SheetText.Opacity < 1;
                crossed |= waiting is > 0 and < 1 && view.SheetText.Opacity > 0;
                empty |= waiting <= 0 && view.SheetText.Opacity <= 0;
                return !scene.Page.IsSettling && view.Loading.Visibility == Visibility.Collapsed && faded && view.SheetText.Opacity >= 1;
            });
            Assert.IsTrue(faded, "le texte paraît en fondu");
            Assert.IsTrue(crossed, "la feuille en attente s'efface pendant que le texte paraît");
            Assert.IsFalse(empty, "jamais de page vide entre la feuille en attente et le texte");
            Assert.AreEqual(1d, view.SheetText.Opacity);
            Assert.AreEqual(1d, view.Loading.Opacity, "la feuille en attente a rendu sa place, entière pour la fois suivante");
        }
        finally
        {
            Transitions.Skip = true;
        }
    }

    [STATestMethod]
    public void Pages_and_holes_are_written_once_the_sheet_is_built()
    {
        using var ui = new UiThread();
        using var scene = new Scene(Body(), ThemeKind.Light, 1200, 740, paged: true, revising: true);
        var setup = scene.Page.PageSetup!;
        var viewer = scene.View.SheetText;
        var changes = 0;
        viewer.CountingChanged += (_, _) => changes++;
        var totals = new List<string>();
        scene.Page.Holes.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TextHoles.SummaryAfter))
            {
                totals.Add(scene.Page.Holes.SummaryAfter);
            }
        };

        scene.Page.LoadCommand.Execute(null);
        UiThread.Until(() => scene.Page.Reading is not null && viewer.Document is not null);
        // La fiche se construit encore : ses comptes s'écrivent « … ».
        Assert.IsTrue(viewer.HasPendingWork, "la fiche d'essai est assez longue pour venir en plusieurs morceaux");
        Assert.IsTrue(viewer.IsCounting);
        Assert.IsTrue(setup.IsCounting);
        Assert.IsTrue(scene.Page.Holes.IsCounting);
        Assert.AreEqual(" sur … affichés.", scene.Page.Holes.SummaryAfter);
        Assert.EndsWith(" " + PageSetupViewModel.Counting, setup.PagePosition);
        Assert.EndsWith("/" + PageSetupViewModel.Counting, setup.PagePositionShort);
        Assert.Contains(PageSetupViewModel.Counting, setup.PagePositionHelp);

        // Construite et mise en pages : ils se posent, une fois.
        UiThread.Until(() => !viewer.IsCounting && !scene.Page.IsLoading);
        TestShell.Flush();
        Assert.IsFalse(viewer.HasPendingWork);
        Assert.IsFalse(setup.IsCounting);
        Assert.IsFalse(scene.Page.Holes.IsCounting);
        Assert.AreEqual(" sur 220 affichés.", scene.Page.Holes.SummaryAfter);
        Assert.AreEqual(" sur … affichés. | sur 220 affichés.", string.Join(" |", totals.Distinct()), "aucun compte intermédiaire n'a été écrit");
        Assert.IsGreaterThan(1, viewer.PageCount);
        Assert.AreEqual(viewer.PageCount, setup.Pages);
        Assert.IsFalse(setup.PagePosition.Contains(PageSetupViewModel.Counting, StringComparison.Ordinal));
        Assert.IsGreaterThanOrEqualTo(2, changes, "annoncé au début et à la fin");

        // Sans document, rien ne se compte.
        viewer.Reading = null;
        Assert.IsFalse(viewer.IsCounting);
    }

    [STATestMethod]
    public void The_counts_say_they_are_still_changing()
    {
        var setup = new PageSetupViewModel(new PageLayout(PageFormat.A4)) { Pages = 6, CurrentPage = 2 };
        var told = new List<string?>();
        setup.PropertyChanged += (_, e) => told.Add(e.PropertyName);
        Assert.AreEqual("Page 2 sur 6", setup.PagePosition);
        setup.IsCounting = true;
        Assert.AreEqual("Page 2 sur …", setup.PagePosition);
        Assert.AreEqual("2/…", setup.PagePositionShort);
        Assert.IsTrue(told.Contains(nameof(PageSetupViewModel.PagePosition)) && told.Contains(nameof(PageSetupViewModel.PagePositionShort)) && told.Contains(nameof(PageSetupViewModel.PagePositionHelp)));
        setup.Pages = 12;
        setup.IsCounting = false;
        Assert.AreEqual("Page 2 sur 12", setup.PagePosition);
        Assert.AreEqual("2/12", setup.PagePositionShort);

        // En révision le numéro de page ne se montre pas : la ligne d'état dit le nombre de pages, une seule fois.
        setup.ShowsPagePosition = false;
        Assert.EndsWith("12 pages", setup.Status);
        setup.IsCounting = true;
        Assert.AreEqual(setup.Summary, setup.Status, "pas de nombre tant qu'il change");
        setup.IsCounting = false;
        Assert.EndsWith("12 pages", setup.Status);

        Assert.AreEqual(("Texte à trous : ", " sur 3 affichés."), ReadingText.HolesSummaryAround(3));
        Assert.AreEqual(" sur … affichés.", ReadingText.HolesSummaryAround(PageSetupViewModel.Counting).After);
        Assert.AreEqual(" sur 4 affichées.", ReadingText.SectionsSummaryAround(4).After);
        Assert.AreEqual(" sur … affichées.", ReadingText.SectionsSummaryAround(PageSetupViewModel.Counting).After);
        var holes = new TextHoles { IsActive = true };
        Assert.AreEqual(" sur 0 affichés.", holes.SummaryAfter);
        holes.IsCounting = true;
        Assert.AreEqual(" sur … affichés.", holes.SummaryAfter);
    }

    /// <summary>La page d'une fiche, montrée avant d'avoir rien lu.</summary>
    internal sealed class Scene : IDisposable
    {
        private readonly ReadingVault _vault;

        public Scene(string body, ThemeKind theme, double width, double height, bool paged, bool revising = false)
        {
            _vault = new ReadingVault(body, passage: false);
            Page = _vault.Page(revising: revising, activeRecall: () => true, pageSetup: new PageSetupViewModel(paged ? new PageLayout(PageFormat.A4) : new PageLayout()));
            var test = new TestShell();
            test.Design.Theme = theme;
            View = new SheetPage { DataContext = Page, Width = width, Height = height };
            Window = new Window { ShowActivated = false, Left = -10000, Top = -10000, Width = Math.Max(width, 800), Height = height + 40, WindowStartupLocation = WindowStartupLocation.Manual, Content = new Canvas { Children = { View } } };
            Window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
            Window.Resources.Add(new DataTemplateKey(typeof(ReviewBarViewModel)), new DataTemplate(typeof(ReviewBarViewModel)) { VisualTree = new FrameworkElementFactory(typeof(ReviewBar)) });
            Window.Show();
            TestShell.Flush();
            View.UpdateLayout();
        }

        public SheetPageViewModel Page { get; }

        public SheetPage View { get; }

        public Window Window { get; }

        /// <summary>Lit la fiche, et attend qu'elle soit construite et posée.</summary>
        public void Load()
        {
            Page.LoadCommand.Execute(null);
            UiThread.Until(() => Page.Reading is not null && !Page.IsLoading && !Page.IsSettling && Page.Review is not null);
            View.SheetText.CompleteDocument();
            for (var pass = 0; pass < 6; pass++)
            {
                TestShell.Flush();
                View.UpdateLayout();
            }
        }

        public void Dispose()
        {
            Window.Close();
            _vault.Dispose();
        }
    }
}
