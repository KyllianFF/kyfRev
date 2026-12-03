using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using KyfRev.Application.Model;
using KyfRev.DesignSystem.Controls;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Reading;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Réviser plus doux (rangée 43, planches A à C) : les trous en pilules de deux teintes, qui s'effacent une à une ; la bulle
/// « Avant de voir » et ses trois réponses de même poids ; le bas de la fiche, qui ne garde que la décision et le pourcentage.
/// Avec <c>KYFREV_CAPTURES</c> (un dossier), chaque essai y écrit les images qu'il a regardées.
/// </summary>
[TestClass]
public sealed class RevisingLookTests
{
    /// <summary>Du gras, et un passage surligné (« autre », posé par le coffre d'essai).</summary>
    private const string Body = "# Mitose\n\nUn **mot** et un autre ici, puis **un second repère** plus loin dans la phrase.\n\nUn **dernier** pour finir.\n";

    [STATestMethod]
    [DataRow(ThemeKind.Light, 470d, 540d)]
    [DataRow(ThemeKind.Dark, 470d, 540d)]
    [DataRow(ThemeKind.Light, 900d, 700d)]
    [DataRow(ThemeKind.Dark, 900d, 700d)]
    [DataRow(ThemeKind.Light, 1200d, 780d)]
    [DataRow(ThemeKind.Dark, 1200d, 780d)]
    [DataRow(ThemeKind.Light, 2560d, 900d)]
    [DataRow(ThemeKind.Dark, 2560d, 900d)]
    public void Hidden_holes_are_pills_in_two_tints_and_the_footer_keeps_only_the_decision(ThemeKind theme, double width, double height)
    {
        using var ui = new UiThread();
        using var scene = new Scene(Body, theme, width, height);
        var text = scene.View.SheetText;
        var layer = text.HolePills;
        var hidden = scene.Page.Holes.Hidden;
        var name = FormattableString.Invariant($"reviser-43-{width}-{(theme == ThemeKind.Dark ? "sombre" : "clair")}");
        scene.View.Capture(name);

        // 43A : une pilule par trou caché, à la place de son texte, qui ne se voit plus dessous.
        Assert.IsTrue(layer.IsVisible);
        Assert.IsFalse(layer.IsHitTestVisible, "le texte dessous répond comme avant");
        CollectionAssert.AreEquivalent(hidden.Select(hole => hole.Key).ToList(), layer.Pills.Select(pill => pill.Key).Distinct().ToList());
        foreach (var pill in layer.Pills)
        {
            Assert.IsGreaterThan(4, pill.Place.Width, "de la largeur du texte caché");
            Assert.IsGreaterThan(8, pill.Place.Height);
            Assert.IsTrue(new Rect(layer.RenderSize).Contains(pill.Place), "dans la feuille montrée");
        }
        var bold = layer.Pills.First(pill => !pill.IsPassage);
        var passage = layer.Pills.First(pill => pill.IsPassage);
        Assert.AreSame(scene.Window.FindResource("Kyf.Brush.PillSheetBackground"), layer.FillOf(bold), "le gras : vert pâle");
        Assert.AreSame(scene.Window.FindResource("Kyf.Brush.PillPassageBackground"), layer.FillOf(passage), "un passage : ambre pâle");
        var word = Runs(text).Single(run => run.Text == "mot");
        Assert.AreEqual(TextLayer.HiddenInk, word.Foreground, "le texte caché garde sa place, sans se voir");
        Assert.AreEqual(DependencyProperty.UnsetValue, word.ReadLocalValue(TextElement.BackgroundProperty), "son fond est la pilule");

        // Le prochain trou au clavier porte l'anneau.
        Assert.AreEqual(hidden[0].Key, layer.Next);

        // 43C : la ligne du pied est repliée ; il reste le pourcentage au bout de la bande, sauf à l'étroit.
        Assert.IsTrue(scene.View.IsFooterCalm);
        Assert.IsFalse(Named<Grid>(scene.View, "FooterLine").IsVisible, "ni papier ni zoom sous la bande");
        var chip = Named<Button>(scene.View, "ZoomChip");
        var band = Named<Grid>(scene.View, "BandContent");
        Assert.AreEqual(band.ActualWidth >= ReviewBar.NarrowBand, chip.IsVisible, "le pourcentage tient sur la ligne, ou passe dans « ⋯ »");
        if (chip.IsVisible)
        {
            Assert.AreEqual(scene.Page.SheetZoomLabel, chip.Content);
            Assert.IsLessThanOrEqualTo(scene.View.ActualWidth, chip.TranslatePoint(new Point(chip.ActualWidth, 0), scene.View).X, "dans la fenêtre");
        }

        // En lecture, la ligne revient, et le pourcentage quitte la bande.
        scene.Page.IsReadOn = true;
        scene.Settle();
        Assert.IsFalse(scene.View.IsFooterCalm);
        Assert.IsTrue(Named<Grid>(scene.View, "FooterLine").IsVisible);
        Assert.IsFalse(chip.IsVisible);
        Assert.IsEmpty(layer.Pills, "sans trou, pas de pilule");
        Assert.AreNotEqual(TextLayer.HiddenInk, Runs(text).Single(run => run.Text == "mot").Foreground);
    }

    [STATestMethod]
    public void Showing_a_hole_removes_its_pill_and_the_ring_moves_on()
    {
        using var ui = new UiThread();
        using var scene = new Scene(Body, ThemeKind.Light, 1200, 780);
        var text = scene.View.SheetText;
        var layer = text.HolePills;
        var holes = scene.Page.Holes;
        var first = holes.Hidden[0];
        var second = holes.Hidden[1];

        // Les animations coupées (comme dans tous les essais) : d'un coup, rien ne s'efface.
        Assert.AreSame(first, holes.RevealNext());
        scene.Settle();
        Assert.IsFalse(layer.Pills.Any(pill => pill.Key == first.Key));
        Assert.IsFalse(text.ArePillsLeaving, "animations coupées : pas de fondu");
        Assert.AreEqual(second.Key, layer.Next, "l'anneau passe au suivant");

        // La bulle ouverte : son trou porte l'anneau, où qu'il soit.
        var last = holes.Hidden[^1];
        Assert.IsTrue(text.Ask(last));
        Assert.AreEqual(last.Key, layer.Next);
        text.CloseAsk(refocus: false);
        Assert.AreEqual(second.Key, layer.Next);

        // Le survol : le filet du trou pointé change.
        text.PointAt(Runs(text).First(run => run.Foreground == TextLayer.HiddenInk));
        Assert.IsNotNull(layer.Pointed);
        text.PointAt(null);
        Assert.IsNull(layer.Pointed);

        // Avec les animations : la pilule part en fondu sur une couche à elle (120 ms), puis cette couche s'en va.
        Transitions.Skip = false;
        try
        {
            Assert.AreSame(second, holes.RevealNext());
            Assert.IsTrue(text.ArePillsLeaving, "la pilule s'efface");
            Assert.IsFalse(layer.Pills.Any(pill => pill.Key == second.Key), "elle n'est plus parmi les trous cachés");
            UiThread.Until(() => !text.ArePillsLeaving);

            // « Tout afficher » : toutes ensemble, sur la même couche.
            var before = layer.Pills.Count;
            Assert.IsGreaterThan(0, before);
            scene.Page.Holes.RevealAllCommand.Execute(null);
            Assert.IsTrue(text.ArePillsLeaving);
            Assert.IsEmpty(layer.Pills);
            UiThread.Until(() => !text.ArePillsLeaving);
        }
        finally
        {
            Transitions.Skip = true;
        }

        // « Remasquer » : elles reviennent.
        scene.Page.Holes.HideAllCommand.Execute(null);
        scene.Settle();
        Assert.HasCount(holes.Hidden.Count, layer.Pills.Select(pill => pill.Key).Distinct().ToList());
    }

    [STATestMethod]
    public void Pills_follow_the_text_when_it_scrolls_and_when_the_zoom_changes()
    {
        using var ui = new UiThread();
        var body = Body + string.Concat(Enumerable.Range(1, 60).Select(part => $"\nUn paragraphe {part} assez long pour remplir une ligne de la feuille, sans rien de caché.\n"));
        using var scene = new Scene(body, ThemeKind.Dark, 900, 700);
        var text = scene.View.SheetText;
        var layer = text.HolePills;
        var key = scene.Page.Holes.Hidden[0].Key;
        var before = layer.Pills.First(pill => pill.Key == key).Place;
        var shown = layer.TransformToAncestor(scene.View).TransformBounds(before);

        var scroller = Descendants(text).OfType<ScrollViewer>().First();
        scroller.ScrollToVerticalOffset(40);
        scene.Settle();
        var scrolled = layer.Pills.First(pill => pill.Key == key).Place;
        Assert.AreEqual(before.Top - 40, scrolled.Top, 1, "la pilule monte avec le texte");
        Assert.AreEqual(before.Left, scrolled.Left, 1);

        scroller.ScrollToVerticalOffset(0);
        scene.Page.SheetZoomPercent = 150;
        scene.Settle();
        var zoomed = layer.TransformToAncestor(scene.View).TransformBounds(layer.Pills.First(pill => pill.Key == key).Place);
        Assert.IsGreaterThan(shown.Width * 1.2, zoomed.Width, "et grandit avec lui");
        scene.View.Capture("reviser-43-zoom-150-sombre");
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light, 1200d)]
    [DataRow(ThemeKind.Dark, 1200d)]
    [DataRow(ThemeKind.Light, 470d)]
    [DataRow(ThemeKind.Dark, 470d)]
    public void The_bubble_has_three_answers_of_the_same_weight_and_the_hint_takes_their_place(ThemeKind theme, double width)
    {
        using var ui = new UiThread();
        using var scene = new Scene(Body, theme, width, 700);
        var text = scene.View.SheetText;
        var holes = scene.Page.Holes;
        var hole = holes.Hidden.First(candidate => candidate.PassageId is null && candidate.Expected.Length > 4);
        var suffix = FormattableString.Invariant($"{width}-{(theme == ThemeKind.Dark ? "sombre" : "clair")}");
        Assert.IsTrue(text.Ask(hole));
        var bubble = (FrameworkElement)text.AskBubble!.Child;
        bubble.UpdateLayout();
        bubble.Capture("bulle-43-" + suffix);

        // Trois boutons de même largeur, sur une ligne, chacun avec sa touche ; « Sûr » reste le bouton principal.
        var buttons = Descendants(bubble).OfType<Button>().ToList();
        Assert.AreEqual($"{ConfidenceText.Sure}|{ConfidenceText.Hesitant}|{ConfidenceText.Write}", string.Join('|', buttons.Select(button => button.Content)));
        Assert.AreEqual("1|2|O", string.Join('|', buttons.Select(button => button.Tag)));
        Assert.AreEqual(buttons[0].ActualWidth, buttons[1].ActualWidth, 0.6);
        Assert.AreEqual(buttons[1].ActualWidth, buttons[2].ActualWidth, 0.6);
        Assert.AreEqual(1, buttons.Select(button => Math.Round(button.TranslatePoint(default, bubble).Y)).Distinct().Count(), "sur une ligne");
        Assert.AreSame(scene.Window.FindResource("Kyf.Button.Primary"), buttons[0].Style);
        Assert.AreSame(buttons[1].Style, buttons[2].Style, "« Hésitant » et « L'écrire » ont le même contour");
        foreach (var button in buttons)
        {
            var label = Descendants(button).OfType<TextBlock>().First();
            Assert.IsLessThanOrEqualTo(button.ActualWidth, label.TranslatePoint(new Point(label.ActualWidth, 0), button).X + 18, "le nom et sa touche tiennent dans le bouton");
            Assert.AreEqual(ConfidenceText.BubbleSpoken(holes.All.ToList().IndexOf(hole) + 1, holes.All.Count), System.Windows.Automation.AutomationProperties.GetHelpText(button));
        }
        Assert.AreEqual(ConfidenceText.WriteName, System.Windows.Automation.AutomationProperties.GetName(buttons[2]));
        var texts = Descendants(bubble).OfType<TextBlock>().Where(block => block.IsVisible).Select(block => block.Text).ToList();
        CollectionAssert.Contains(texts, ConfidenceText.Question);
        CollectionAssert.Contains(texts, ConfidenceText.EnterShows, "la ligne du dessous dit ce qui n'a pas de bouton");
        Assert.IsLessThanOrEqualTo(SheetDocumentViewer.AskWidth + 16.5, bubble.ActualWidth, "la largeur de la bulle ne change pas");
        Assert.IsLessThanOrEqualTo(text.ActualWidth + 0.5, bubble.ActualWidth, "et tient dans le texte");

        // « Hésitant » : la bulle change de titre ; les trois réponses laissent la place à l'indice.
        buttons[1].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        bubble.UpdateLayout();
        bubble.Capture("bulle-43-indice-" + suffix);
        Assert.AreEqual(1, text.HintTier);
        Assert.IsFalse(buttons.Any(button => button.IsVisible), "les trois réponses s'en vont");
        texts = [.. Descendants(bubble).OfType<TextBlock>().Where(block => block.IsVisible).Select(block => block.Text)];
        CollectionAssert.Contains(texts, ConfidenceText.HintTitle);
        CollectionAssert.DoesNotContain(texts, ConfidenceText.Question);
        CollectionAssert.Contains(texts, ConfidenceText.HintStatusOf(1, 3));
        var pair = Descendants(bubble).OfType<Button>().Where(button => button.IsVisible).ToList();
        Assert.AreEqual($"{ConfidenceText.MoreHint}|{ConfidenceText.HintSee}", string.Join('|', pair.Select(button => button.Content)));
        Assert.AreEqual($"{ConfidenceText.MoreHintKey}|{ConfidenceText.SeeKey}", string.Join('|', pair.Select(button => button.Tag)));
        Assert.AreEqual(pair[0].ActualWidth, pair[1].ActualWidth, 0.6, "côte à côte, de même largeur");

        // Les lettres sont dans de petites pilules, de la teinte du trou : pleines tant qu'elles sont cachées.
        var cells = Descendants(bubble).OfType<Border>().Where(cell => cell.CornerRadius == new CornerRadius(6)).ToList();
        Assert.HasCount(hole.Expected.Count(char.IsLetterOrDigit), cells);
        Assert.IsTrue(cells.Any(cell => cell.Child is TextBlock), "une part des lettres se voit");
        var covered = cells.First(cell => cell.Child is null);
        Assert.AreSame(scene.Window.FindResource("Kyf.Brush.PillSheetBackground"), covered.Background);

        // Au dernier palier, il n'y a plus d'indice à donner : il reste « Voir ».
        pair[0].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Assert.AreEqual(2, text.HintTier);
        Assert.IsTrue(pair[0].IsEnabled);
        text.MoreHint();
        Assert.AreEqual(3, text.HintTier);
        Assert.IsFalse(pair[0].IsEnabled);
        CollectionAssert.Contains(Descendants(bubble).OfType<TextBlock>().Select(block => block.Text).ToList(), ConfidenceText.HintStatusOf(3, 3));

        // « Voir » : le trou s'affiche, noté « hésitant ».
        pair[1].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Assert.IsNull(text.AskBubble);
        Assert.IsFalse(holes.Hidden.Contains(hole));
        Assert.AreEqual(KyfRev.Domain.Reviews.ReviewConfidence.Hesitant, holes.SaidOf(hole.Key));

        // Un passage surligné : ses lettres ont la teinte ambre de sa pilule.
        var marked = holes.Hidden.First(candidate => candidate.PassageId is not null);
        Assert.IsTrue(text.Ask(marked));
        text.Hesitate(marked);
        var amber = Descendants(text.AskBubble!.Child).OfType<Border>().First(cell => cell.CornerRadius == new CornerRadius(6) && cell.Child is null);
        Assert.AreSame(scene.Window.FindResource("Kyf.Brush.PillPassageBackground"), amber.Background);
        text.CloseAsk(refocus: false);
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light, 1200d)]
    [DataRow(ThemeKind.Dark, 470d)]
    public void The_percentage_opens_a_flyout_with_what_the_footer_held(ThemeKind theme, double width)
    {
        using var ui = new UiThread();
        using var scene = new Scene(Body, theme, width, 700);
        var view = scene.View;
        var pane = view.ZoomPane;
        var chip = Named<Button>(view, "ZoomChip");
        var more = Named<Button>(view, "MoreButton");
        var inMenu = more.ContextMenu.Items.OfType<MenuItem>().Single(item => item.Name == "ZoomInMore");

        // À l'étroit, le volet s'ouvre depuis « ⋯ » ; sinon depuis le pourcentage.
        more.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Assert.AreEqual(!chip.IsVisible, inMenu.Visibility == Visibility.Visible);
        Assert.AreEqual(ReviewText.ZoomFlyoutInMenu, inMenu.Header);
        more.ContextMenu.IsOpen = false;
        var opener = chip.IsVisible ? (UIElement)chip : inMenu;
        opener.RaiseEvent(new RoutedEventArgs(chip.IsVisible ? System.Windows.Controls.Primitives.ButtonBase.ClickEvent : MenuItem.ClickEvent));
        Assert.IsTrue(pane.IsOpen);
        Assert.AreSame(chip.IsVisible ? chip : more, pane.PlacementTarget);
        var content = (FrameworkElement)pane.Child;
        content.UpdateLayout();
        content.Capture(FormattableString.Invariant($"volet-43-{width}-{(theme == ThemeKind.Dark ? "sombre" : "clair")}"));

        // Le zoom, l'ajustement, le papier, et le format en clair.
        var zoom = scene.Page.SheetZoomPercent;
        Named<Button>(content, "FlyoutZoomIn").Command.Execute(null);
        Assert.AreNotEqual(zoom, scene.Page.SheetZoomPercent, "le zoom se règle d'ici");
        Assert.IsFalse(scene.Page.IsFitted, "tenu à la main, il n'est plus ajusté à la place");
        Assert.AreEqual(scene.Page.SheetZoomLabel, Named<Button>(content, "FlyoutZoomReset").Content);
        Assert.AreEqual(scene.Page.SheetZoomPercent, Named<Slider>(content, "FlyoutZoomSlider").Value);
        Assert.AreEqual(ReviewText.PageFitWidth, Named<Button>(content, "FlyoutFit").Content);
        var paper = scene.Page.PageSetup!.IsPaperOn;
        Named<Button>(content, "FlyoutPaper").Command.Execute(null);
        Assert.AreNotEqual(paper, scene.Page.PageSetup.IsPaperOn);
        Assert.AreEqual(scene.Page.PageSetup.Status, Named<TextBlock>(content, "FlyoutStatus").Text);

        // Échap le ferme.
        var escape = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(content)!, 0, Key.Escape) { RoutedEvent = Keyboard.KeyDownEvent };
        Named<Slider>(content, "FlyoutZoomSlider").RaiseEvent(escape);
        Assert.IsTrue(escape.Handled);
        Assert.IsFalse(pane.IsOpen);

        // Quitter la révision le ferme aussi : la ligne du pied est revenue.
        view.OpenZoomFlyout(more);
        Assert.IsTrue(pane.IsOpen);
        scene.Page.IsReadOn = true;
        scene.Settle();
        Assert.IsFalse(pane.IsOpen);
    }

    private static IEnumerable<Run> Runs(SheetDocumentViewer viewer) => Logical(viewer.Document!).OfType<Run>();

    private static IEnumerable<DependencyObject> Logical(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            yield return child;
            foreach (var descendant in Logical(child))
            {
                yield return descendant;
            }
        }
    }

    private static T Named<T>(DependencyObject root, string name)
        where T : FrameworkElement =>
        Descendants(root).Prepend(root).OfType<T>().First(element => element.Name == name);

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

    /// <summary>La page d'une fiche en révision, avec du gras et un passage surligné, sur une feuille A4.</summary>
    private sealed class Scene : IDisposable
    {
        private readonly ReadingVault _vault;

        public Scene(string body, ThemeKind theme, double width, double height)
        {
            _vault = new ReadingVault(body, passage: true);
            Page = _vault.Page(revising: true, activeRecall: () => true, pageSetup: new PageSetupViewModel(new PageLayout(PageFormat.A4)));
            var test = new TestShell();
            test.Design.Theme = theme;
            View = new SheetPage { DataContext = Page, Width = width, Height = height };
            Window = new Window { ShowActivated = false, Left = -10000, Top = -10000, Width = Math.Max(width, 800), Height = height + 40, WindowStartupLocation = WindowStartupLocation.Manual, Content = new Canvas { Children = { View } } };
            Window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
            Window.Resources.Add(new DataTemplateKey(typeof(ReviewBarViewModel)), new DataTemplate(typeof(ReviewBarViewModel)) { VisualTree = new FrameworkElementFactory(typeof(ReviewBar)) });
            Window.Show();
            Page.LoadCommand.Execute(null);
            UiThread.Until(() => Page.Reading is not null && !Page.IsLoading && !Page.IsSettling && Page.Review is not null);
            View.SheetText.CompleteDocument();
            Settle();
            Assert.IsTrue(Page.Holes.HasHoles);
            Assert.IsTrue(Page.Holes.Hidden.Any(hole => hole.PassageId is not null), "un passage surligné est caché");
        }

        public SheetPageViewModel Page { get; }

        public SheetPage View { get; }

        public Window Window { get; }

        /// <summary>Laisse la vue se remettre en page et se redessiner.</summary>
        public void Settle()
        {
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
