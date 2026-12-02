using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using KyfRev.DesignSystem.Controls;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.DesignSystem.Tests;

/// <summary>
/// La fluidité (rangée 20 des maquettes) : une liste qui paraît en cascade, une ligne retirée qui s'efface pendant que les
/// suivantes remontent, un défilement accompagné, un squelette qui s'efface sous le contenu, un texte qui glisse avec le
/// volet d'à côté. Rien ne bouge quand les animations sont réduites.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class FluidityTests
{
    private sealed record Sheet(string Id);

    private sealed record Row(Sheet Card);

    private static Row Line(string id) => new(new Sheet(id));

    private static Row[] Lines(params string[] ids) => [.. ids.Select(Line)];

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
    public void A_list_seen_for_the_first_time_arrives_in_a_short_cascade()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var model = new object();
        var list = new ItemsControl { DataContext = model, ItemsSource = Lines("a", "b", "c", "d", "e", "f", "g", "h") };
        Transitions.SetNewcomerKey(list, "Card.Id");
        var host = Host.Of(design, list);
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };
        Host.Layout(host);

        // La liste qu'on trouve en arrivant : aucune ligne n'est « nouvelle », mais toutes arrivent, les six premières l'une
        // après l'autre et les suivantes avec la sixième : aucune n'est là avant celles du haut.
        Assert.AreEqual(0, Transitions.Welcome(list));
        for (var index = 0; index < Transitions.CascadeRows; index++)
        {
            Assert.IsTrue(RowOf(list, index).HasAnimatedProperties, $"la ligne {index + 1} arrive");
            Assert.IsInstanceOfType<TranslateTransform>(RowOf(list, index).RenderTransform, "en montant un peu");
        }
        var following = RowOf(list, Transitions.CascadeRows + 1);
        Assert.IsTrue(following.HasAnimatedProperties, "les suivantes arrivent aussi");
        var last = RowOf(list, Transitions.CascadeRows - 1);
        Assert.IsTrue(last.HasAnimatedProperties, "la dernière a son arrivée, qui la tient invisible en attendant son tour");
        // Une arrivée qui attend son tour tient l'élément à son point de départ, puis fait le même trajet : le bas de la liste
        // n'est donc pas là avant le haut. Vérifié sur le trajet lui-même, pas à un instant de son déroulement.
        var waiting = (System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames)Transitions.Arrival(0, 1, TimeSpan.FromMilliseconds(220), TimeSpan.FromMilliseconds(175));
        Assert.HasCount(3, waiting.KeyFrames);
        Assert.AreEqual(0.0, waiting.KeyFrames[0].Value);
        Assert.AreEqual(TimeSpan.Zero, waiting.KeyFrames[0].KeyTime.TimeSpan);
        Assert.AreEqual(0.0, waiting.KeyFrames[1].Value, "invisible jusqu'à son tour");
        Assert.AreEqual(TimeSpan.FromMilliseconds(175), waiting.KeyFrames[1].KeyTime.TimeSpan);
        Assert.AreEqual(1.0, waiting.KeyFrames[2].Value);
        Assert.AreEqual(TimeSpan.FromMilliseconds(395), waiting.KeyFrames[2].KeyTime.TimeSpan);
        Assert.IsInstanceOfType<System.Windows.Media.Animation.DoubleAnimation>(Transitions.Arrival(0, 1, TimeSpan.FromMilliseconds(220), TimeSpan.Zero), "sans attente, un trajet simple");
        Wait(() => last.Opacity >= 1);
        Assert.AreEqual(1.0, last.Opacity, "puis elle arrive");
        Assert.AreEqual(1.0, RowOf(list, 0).Opacity);
        Wait(() => following.Opacity >= 1);
        Assert.AreEqual(1.0, following.Opacity);
        Assert.AreEqual(8, Transitions.Cascade(list), "les huit lignes de la liste");
        Assert.AreEqual(0, ((TranslateTransform)last.RenderTransform).Y, "à sa place");

        // La même vue, une autre liste : la cascade est passée.
        list.ItemsSource = Lines("a", "b", "c", "d", "e", "f", "g", "h");
        Host.Layout(host);
        Assert.AreEqual(0, Transitions.Welcome(list));
        Assert.IsFalse(RowOf(list, 0).HasAnimatedProperties);

        // Une vue neuve du même modèle (on revient sur la page) : la cascade de nouveau ; sauf si une fiche créée entre-temps
        // y arrive, qui est alors seule à bouger.
        var again = new ItemsControl { DataContext = model, ItemsSource = Lines("a", "b", "c") };
        Transitions.SetNewcomerKey(again, "Card.Id");
        host.Child = again;
        Host.Layout(host);
        Assert.AreEqual(0, Transitions.Welcome(again));
        Assert.IsTrue(RowOf(again, 2).HasAnimatedProperties);
        var withNew = new ItemsControl { DataContext = model, ItemsSource = Lines("a", "nouvelle", "b") };
        Transitions.SetNewcomerKey(withNew, "Card.Id");
        host.Child = withNew;
        Host.Layout(host);
        Assert.AreEqual(1, Transitions.Welcome(withNew));
        Assert.IsFalse(RowOf(withNew, 0).HasAnimatedProperties, "la fiche créée arrive seule");
        Assert.IsTrue(RowOf(withNew, 1).HasAnimatedProperties);

        // Cachée, ou animations réduites : pas de cascade.
        var hidden = new ItemsControl { ItemsSource = Lines("a", "b"), Visibility = Visibility.Collapsed };
        Transitions.SetNewcomerKey(hidden, "Card.Id");
        host.Child = hidden;
        Host.Layout(host);
        Assert.AreEqual(0, Transitions.Cascade(hidden));
        design.ReducedMotion = true;
        host.Child = list;
        Host.Layout(host);
        Assert.AreEqual(0, Transitions.Cascade(list));
        Host.Flush();
    }

    [STATestMethod]
    public void Rows_without_a_key_or_with_the_same_key_do_not_stop_a_list_from_closing()
    {
        // Des dossiers du Carnet n'ont pas d'identifiant : leur clé est vide, et deux lignes la portent. Le retrait d'une ligne
        // ne doit pas planter ; les lignes à la clé ambiguë ne glissent pas, les autres glissent.
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var list = new ItemsControl { ItemsSource = Lines("a", "", "", "b", "b", "c") };
        Transitions.SetNewcomerKey(list, "Card.Id");
        var host = Host.Of(design, new AdornerDecorator { Child = list });
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };
        Host.Layout(host);
        Transitions.Welcome(list);
        Host.Flush();
        Assert.AreEqual(6, Transitions.Place(list));
        list.ItemsSource = Lines("", "", "b", "b", "c");
        Host.Layout(host);
        Assert.AreEqual(1, Transitions.Close(list), "seule « c », à la clé unique, glisse");
        Wait(() => RowOf(list, 4).RenderTransform == Transform.Identity);
    }

    [STATestMethod]
    public void A_row_taken_away_fades_where_it_was_and_those_below_glide_up()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var list = new ItemsControl { ItemsSource = Lines("a", "b", "c", "d") };
        Transitions.SetNewcomerKey(list, "Card.Id");
        var host = Host.Of(design, new AdornerDecorator { Child = list });
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };
        Host.Layout(host);
        Assert.AreEqual(0, Transitions.Welcome(list));
        var height = RowOf(list, 0).ActualHeight;
        Assert.IsGreaterThan(0, height);
        var layer = AdornerLayer.GetAdornerLayer(list)!;

        // « b » retirée, la liste reconstruite : son image s'efface à sa place, « c » et « d » repartent de là où elles étaient.
        list.ItemsSource = Lines("a", "c", "d");
        Host.Layout(host);
        Assert.AreEqual(0, Transitions.Welcome(list), "aucune ligne nouvelle");
        var ghosts = layer.GetAdorners(list);
        Assert.IsNotNull(ghosts, "l'image de la ligne retirée");
        Assert.HasCount(1, ghosts);
        Assert.IsInstanceOfType<Transitions.LeaverAdorner>(ghosts[0]);
        Assert.IsFalse(ghosts[0].IsHitTestVisible);
        Assert.AreEqual(height, ((TranslateTransform)RowOf(list, 1).RenderTransform).Y, 0.5, "« c » repart d'une ligne plus bas");
        Assert.AreEqual(height, ((TranslateTransform)RowOf(list, 2).RenderTransform).Y, 0.5);
        Assert.IsFalse(RowOf(list, 0).RenderTransform is TranslateTransform { Y: > 7 }, "« a », au-dessus, ne repart pas d'une ligne plus bas");
        Wait(() => layer.GetAdorners(list) is null && RowOf(list, 1).RenderTransform == Transform.Identity && RowOf(list, 2).RenderTransform == Transform.Identity);
        Assert.IsNull(layer.GetAdorners(list), "effacée, l'image est retirée");
        Assert.AreEqual(Transform.Identity, RowOf(list, 1).RenderTransform, "arrivées, les lignes sont à leur place");

        // La dernière ligne retirée : rien à remonter, son image s'efface.
        list.ItemsSource = Lines("a", "c");
        Host.Layout(host);
        Transitions.Welcome(list);
        Assert.IsNotNull(layer.GetAdorners(list));
        Wait(() => layer.GetAdorners(list) is null);

        // Plus de trois lignes en moins, ou une autre liste : ce n'est pas un retrait, rien ne s'anime.
        list.ItemsSource = Lines("a", "c", "d", "e", "f", "g");
        Host.Layout(host);
        Transitions.Welcome(list);
        Host.Flush();
        list.ItemsSource = Lines("a", "g");
        Host.Layout(host);
        Assert.AreEqual(0, Transitions.Portray(list));
        Assert.AreEqual(0, Transitions.Close(list));
        Assert.AreEqual(2, Transitions.Place(list));
        list.ItemsSource = Lines("a", "x");
        Host.Layout(host);
        Assert.AreEqual(0, Transitions.Close(list), "autant de lignes, mais pas les mêmes");
        Assert.AreEqual(2, Transitions.Place(list));

        // La liste n'est plus où on l'a vue (ses lignes ont grandi) : remonter les suivantes ne ferait que la secouer.
        list.ItemsSource = Lines("a", "x", "y", "z");
        Host.Layout(host);
        Assert.AreEqual(4, Transitions.Place(list));
        list.FontSize *= 3;
        list.ItemsSource = Lines("a", "y", "z");
        Host.Layout(host);
        Assert.AreEqual(0, Transitions.Close(list));
        Assert.AreEqual(Transform.Identity, RowOf(list, 1).RenderTransform);
        // Une fois le calme revenu, elle est regardée de nouveau (elle a changé de taille) : le retrait suivant s'anime.
        Host.Flush();
        list.ItemsSource = Lines("a", "z");
        Host.Layout(host);
        Assert.AreEqual(1, Transitions.Close(list));
        Wait(() => RowOf(list, 1).RenderTransform == Transform.Identity);

        // Animations réduites, liste cachée ou jamais regardée : rien.
        Transitions.Place(list);
        design.ReducedMotion = true;
        list.ItemsSource = Lines("a");
        Host.Layout(host);
        Assert.AreEqual(0, Transitions.Portray(list));
        Assert.AreEqual(0, Transitions.Close(list));
        design.ReducedMotion = false;
        Assert.AreEqual(0, Transitions.Close(new ItemsControl()));
        Assert.AreEqual(0, Transitions.Portray(new ItemsControl()));
        Transitions.SetNewcomerKey(list, string.Empty);
        Host.Flush();
    }

    [STATestMethod]
    public void Going_to_a_place_the_view_glides_there()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var scroller = new ScrollViewer { Content = new Border { Height = 3000 } };
        var host = Host.Of(design, scroller);
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };
        Host.Layout(host);
        Host.Flush();
        var view = scroller.ViewportHeight;
        Assert.IsGreaterThan(0, view);

        // Tout près : la vue y glisse, et prévient une fois arrivée.
        var arrived = 0;
        Assert.IsTrue(Transitions.ScrollTo(scroller, 200, () => arrived++));
        Assert.AreEqual(0, arrived, "elle est en route");
        Wait(() => arrived == 1);
        Assert.AreEqual(1, arrived);
        Assert.AreEqual(200, scroller.VerticalOffset, 0.5);

        // De loin : elle saute d'abord tout près, puis glisse ; on ne voit pas défiler toute la fiche.
        Assert.IsTrue(Transitions.ScrollTo(scroller, 2400, () => arrived++));
        Wait(() => scroller.VerticalOffset > 201 || arrived == 2);
        Assert.IsGreaterThanOrEqualTo(2400 - (view * Transitions.MostScrolledViews) - 1, scroller.VerticalOffset);
        Wait(() => arrived == 2);
        Assert.AreEqual(2400, scroller.VerticalOffset, 0.5);

        // Au-delà de la fin : jusqu'à la fin. Déjà sur place : rien à faire, la suite est prévenue tout de suite.
        Assert.IsTrue(Transitions.ScrollTo(scroller, 9000, () => arrived++));
        Wait(() => arrived == 3);
        Assert.AreEqual(scroller.ScrollableHeight, scroller.VerticalOffset, 0.5);
        Assert.IsFalse(Transitions.ScrollTo(scroller, scroller.ScrollableHeight, () => arrived++));
        Assert.AreEqual(4, arrived);

        // La molette ou la barre reprennent la main : le trajet s'arrête là où il en est.
        var end = scroller.VerticalOffset;
        Assert.IsTrue(Transitions.ScrollTo(scroller, 0, () => arrived++));
        Transitions.StopScroll(scroller);
        Wait(() => false, 300);
        Assert.AreEqual(4, arrived, "arrêté, il n'arrive pas");
        Assert.IsGreaterThan(0, scroller.VerticalOffset);
        Assert.IsLessThanOrEqualTo(end, scroller.VerticalOffset);

        // Animations réduites : d'un coup.
        design.ReducedMotion = true;
        Assert.IsFalse(Transitions.ScrollTo(scroller, 100, () => arrived++));
        Host.Layout(host);
        Assert.AreEqual(5, arrived);
        Assert.AreEqual(100, scroller.VerticalOffset, 0.5);
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.ScrollTo(null!, 0));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.StopScroll(null!));
    }

    [STATestMethod]
    public void A_skeleton_gives_its_place_and_fades_under_the_content_that_appears()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var header = new Border { Height = 20 };
        var skeleton = new Border { Height = 100, Margin = new Thickness(0, 12, 0, 0) };
        var content = new Border { Height = 50 };
        var absent = new Border { Height = 50, Visibility = Visibility.Collapsed };
        var footer = new Border { Height = 10 };
        var panel = new StackPanel { Children = { header, skeleton, content, absent, footer } };
        var host = Host.Of(design, panel);
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };
        Host.Layout(host);
        Host.Flush();
        Assert.IsTrue(Transitions.GetStandsIn(skeleton), "il tient la place tant qu'on ne dit rien");
        Assert.AreEqual(132, content.TranslatePoint(default, panel).Y, 0.5);
        Assert.AreEqual(0, Transitions.Reveal(skeleton), "tant qu'il tient la place, rien ne paraît");

        // Le contenu est là : le squelette rend sa place tout de suite, et s'efface encore sous lui, sans plus rien recevoir.
        Transitions.SetStandsIn(skeleton, false);
        Host.Layout(host);
        Assert.AreEqual(Visibility.Visible, skeleton.Visibility, "il s'efface encore");
        Assert.IsTrue(skeleton.HasAnimatedProperties);
        Assert.IsFalse(skeleton.IsHitTestVisible);
        Assert.AreEqual(20, content.TranslatePoint(default, panel).Y, 0.5, "le contenu a déjà sa place");
        // Ce qui le suit, et se voit, paraît en fondu ; pas ce qui le précède.
        Assert.AreEqual(2, Transitions.Reveal(skeleton));
        Assert.IsTrue(content.HasAnimatedProperties);
        Assert.IsTrue(footer.HasAnimatedProperties);
        Assert.IsFalse(header.HasAnimatedProperties);
        Assert.IsFalse(absent.HasAnimatedProperties);
        Wait(() => skeleton.Visibility == Visibility.Collapsed);
        Assert.AreEqual(Visibility.Collapsed, skeleton.Visibility);
        Assert.AreEqual(new Thickness(0, 12, 0, 0), skeleton.Margin, "parti, il retrouve sa marge");
        Assert.IsTrue(skeleton.IsHitTestVisible);
        Assert.IsFalse(skeleton.HasAnimatedProperties);

        // On relit : il reprend sa place ; et s'il la reprend pendant qu'il s'effaçait, il est là, entier.
        Transitions.SetStandsIn(skeleton, true);
        Host.Layout(host);
        Assert.AreEqual(Visibility.Visible, skeleton.Visibility);
        Assert.AreEqual(132, content.TranslatePoint(default, panel).Y, 0.5);
        Transitions.SetStandsIn(skeleton, false);
        Transitions.SetStandsIn(skeleton, true);
        Host.Layout(host);
        Assert.AreEqual(Visibility.Visible, skeleton.Visibility);
        Assert.AreEqual(new Thickness(0, 12, 0, 0), skeleton.Margin);
        Assert.IsFalse(skeleton.HasAnimatedProperties);
        Assert.IsTrue(skeleton.IsHitTestVisible);
        Wait(() => false, 250);
        Assert.AreEqual(Visibility.Visible, skeleton.Visibility, "le départ arrêté ne le retire pas");

        // Animations réduites, ou pas encore à l'écran : d'un coup.
        design.ReducedMotion = true;
        Transitions.SetStandsIn(skeleton, false);
        Assert.AreEqual(Visibility.Collapsed, skeleton.Visibility);
        Assert.AreEqual(0, Transitions.Reveal(skeleton));
        design.ReducedMotion = false;
        var loose = new Border();
        Transitions.SetStandsIn(loose, false);
        Assert.AreEqual(Visibility.Collapsed, loose.Visibility);
        Assert.AreEqual(0, Transitions.Reveal(loose), "hors d'un panneau, rien à faire paraître");
        Transitions.SetStandsIn(new Run(), false);
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.GetStandsIn(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.SetStandsIn(null!, true));
        Host.Flush();
    }

    [STATestMethod]
    public void Beside_a_pane_that_comes_or_goes_the_text_glides_with_it()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var text = new Border { Width = 200, Height = 100 };
        var host = Host.Of(design, text);
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };
        Host.Layout(host);
        Host.Flush();

        // Un volet a paru : la mise en page a déjà déplacé le texte, qui repart de là où il était et rejoint sa place.
        Assert.IsTrue(Transitions.FollowAsideOnceShown(text, -60));
        Assert.AreEqual(-60, ((TranslateTransform)text.RenderTransform).X, "il n'a pas encore bougé à l'écran");
        Wait(() => text.RenderTransform == Transform.Identity);
        Assert.AreEqual(Transform.Identity, text.RenderTransform, "arrivé, il n'est plus décalé");
        Assert.IsFalse(Transitions.FollowAsideOnceShown(text, 0.2), "un rien : pas de trajet");

        // Un volet s'en va : le texte glisse d'avance vers la place qu'il lui rendra, et y reste jusqu'à ce qu'il l'ait.
        Assert.IsTrue(Transitions.ShiftAsideOnceShown(text, 40));
        var move = (TranslateTransform)text.RenderTransform;
        Wait(() => Math.Abs(move.X - 40) < 0.01);
        Assert.AreEqual(40, move.X, 0.01);
        Wait(() => false, 100);
        Assert.AreSame(move, text.RenderTransform, "il y reste");
        Transitions.Rest(text);
        Assert.AreEqual(Transform.Identity, text.RenderTransform);
        Assert.IsFalse(Transitions.ShiftAsideOnceShown(text, 0));

        // Un trajet remplacé avant d'avoir commencé ne part pas.
        Assert.IsTrue(Transitions.ShiftAsideOnceShown(text, 40));
        var replaced = (TranslateTransform)text.RenderTransform;
        Assert.IsTrue(Transitions.FollowAsideOnceShown(text, 30));
        Assert.IsTrue(Transitions.ShiftAsideOnceShown(text, -20));
        Wait(() => text.RenderTransform is TranslateTransform { X: < -19.99 });
        Assert.AreEqual(0, replaced.X, "le premier n'est jamais parti");
        Transitions.Rest(text);

        // Une arrivée qui attend son tour : tenue invisible, puis le même trajet.
        Assert.IsTrue(Transitions.Enter(text, DesignKeys.FastDuration, rise: 6, delay: TimeSpan.FromMilliseconds(60)));
        Assert.IsTrue(text.HasAnimatedProperties);
        Wait(() => text.Opacity >= 1);
        Assert.AreEqual(1.0, text.Opacity);

        // Animations réduites : rien ne glisse.
        design.ReducedMotion = true;
        Assert.IsFalse(Transitions.FollowAsideOnceShown(text, -60));
        Assert.IsFalse(Transitions.ShiftAsideOnceShown(text, 40));
        Assert.AreEqual(Transform.Identity, text.RenderTransform);
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.FollowAsideOnceShown(null!, 1));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.ShiftAsideOnceShown(null!, 1));
    }

    [STATestMethod]
    public void A_bar_that_leaves_at_once_lets_its_picture_fade_away_with_what_rises()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var bar = new Border { Width = 200, Height = 30 };
        var picture = new Border { Width = 200, Height = 30 };
        var host = Host.Of(design, new StackPanel { Children = { bar, picture } });
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };
        Host.Layout(host);
        Host.Flush();

        // Montrée, la barre glisse en paraissant ; cachée, elle cède sa place d'un coup, sans glisser.
        Transitions.SetLeavesAtOnce(bar, true);
        Assert.IsTrue(Transitions.GetLeavesAtOnce(bar));
        Transitions.SetShown(bar, true);
        Host.Flush();
        Transitions.SetShown(bar, false);
        Assert.AreEqual(Visibility.Collapsed, bar.Visibility, "d'un coup");

        // Son image part en même temps que ce qui remonte : vers le haut, en s'effaçant, puis elle le dit.
        var gone = false;
        Assert.IsTrue(Transitions.FadeAwayOnceShown(picture, -30, done: () => gone = true));
        var move = (TranslateTransform)picture.RenderTransform;
        Assert.AreEqual(0, move.Y, "elle n'a pas encore bougé à l'écran");
        Wait(() => gone);
        Assert.AreEqual(-30, move.Y, 0.01);
        Assert.AreEqual(0, picture.Opacity, 0.01);

        // Animations réduites : elle part d'un coup.
        design.ReducedMotion = true;
        var now = false;
        Assert.IsFalse(Transitions.FadeAwayOnceShown(picture, -30, done: () => now = true));
        Assert.IsTrue(now);
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.FadeAwayOnceShown(null!, 1));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.GetLeavesAtOnce(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.SetLeavesAtOnce(null!, true));
    }

    [STATestMethod]
    public void A_gauge_told_again_and_again_keeps_one_course_and_is_never_taken_for_a_loop()
    {
        // Le journal du 22/11 : « Animation relancée en boucle : ProgressBar « UpdateDialogBar » (Kyf.Duration.Normal,
        // Feedback) », dix-huit fois pendant un téléchargement. Chaque morceau reçu changeait la jauge sans que l'application
        // reprenne la main, et chaque changement lançait une course de plus.
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var gauge = new ProgressBar { Name = "UpdateDialogBar", Maximum = 100, Value = 1, Width = 200 };
        var fill = new Border { Height = 4, Width = 200 };
        var count = new TextBlock();
        Transitions.SetFill(fill, 0.1);
        Transitions.SetRollingText(count, "1");
        var host = Host.Of(design, new StackPanel { Children = { gauge, fill, count } });
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };
        Host.Layout(host);
        Host.Flush();
        var cut = new List<string>();
        void Note(object? sender, LoopCutEventArgs e) => cut.Add(e.Element);
        Transitions.LoopCut += Note;
        try
        {
            var indicator = Host.Part<FrameworkElement>(gauge, "PART_Indicator");
            for (var received = 2; received <= 100; received++)
            {
                gauge.Value = received;
                Transitions.SetFill(fill, received / 100.0);
                Transitions.SetRollingText(count, received.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            Assert.IsEmpty(cut, "une rafale de valeurs n'est pas une boucle");
            Assert.IsTrue(Transitions.IsAdvancing(gauge), "la barre glisse encore, dans sa course");
            Assert.AreEqual("100", count.Text, "le compte montre la dernière valeur");
            var stretch = (ScaleTransform)indicator.RenderTransform;
            Wait(() => !Transitions.IsAdvancing(gauge));
            Assert.AreEqual(1.0, stretch.ScaleX, "et la barre arrive à la dernière");
            Assert.AreEqual(1.0, ((ScaleTransform)fill.RenderTransform).ScaleX);

            // Au repos, la valeur suivante lance une course nouvelle, comptée comme les autres.
            gauge.Value = 50;
            gauge.Value = 60;
            Assert.IsTrue(Transitions.IsAdvancing(gauge));
            Assert.IsEmpty(cut);
            // Remise à zéro en pleine course : la barre est au repos tout de suite.
            gauge.Value = 0;
            Assert.IsFalse(Transitions.IsAdvancing(gauge));
            Assert.AreEqual(Transform.Identity, indicator.RenderTransform);
        }
        finally
        {
            Transitions.LoopCut -= Note;
        }
    }

    [STATestMethod]
    public void A_gauge_advances_and_a_count_rolls()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var gauge = new ProgressBar { Maximum = 100, Value = 20, Width = 200 };
        var count = new TextBlock();
        var fresh = new TextBlock();
        Transitions.SetRollingText(count, "17");
        var host = Host.Of(design, new StackPanel { Children = { gauge, count, fresh } });
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };
        Host.Layout(host);
        Host.Flush();

        // Une jauge qui avance : sa barre a déjà sa nouvelle longueur, et repart de l'ancienne.
        Assert.IsTrue(Transitions.GetAdvances(gauge), "le style des jauges le demande");
        var indicator = Host.Part<FrameworkElement>(gauge, "PART_Indicator");
        gauge.Value = 60;
        Assert.IsInstanceOfType<ScaleTransform>(indicator.RenderTransform);
        var stretch = (ScaleTransform)indicator.RenderTransform;
        Assert.AreEqual(new Point(0, 0.5), indicator.RenderTransformOrigin, "elle grandit depuis son début");
        Assert.IsTrue(stretch.HasAnimatedProperties, "elle repart de l'ancienne longueur en glissant");
        Wait(() => stretch.ScaleX >= 1);
        Assert.AreEqual(1.0, stretch.ScaleX, "et arrive à la nouvelle");

        // Remise à zéro, ou repartie de zéro : elle ne glisse pas.
        gauge.Value = 0;
        Assert.AreEqual(Transform.Identity, indicator.RenderTransform);
        gauge.Value = 30;
        Assert.AreEqual(Transform.Identity, indicator.RenderTransform);
        // Animations réduites, jauge qui n'en veut plus, jauge sans modèle : rien.
        design.ReducedMotion = true;
        gauge.Value = 80;
        Assert.AreEqual(Transform.Identity, indicator.RenderTransform);
        design.ReducedMotion = false;
        Transitions.SetAdvances(gauge, false);
        gauge.Value = 90;
        Assert.AreEqual(Transform.Identity, indicator.RenderTransform);
        Assert.IsFalse(Transitions.Advance(new ProgressBar(), 10, 20));
        Transitions.SetAdvances(new Border(), true);

        // Un compte qui change : la nouvelle valeur arrive par le bas, en fondu.
        Assert.AreEqual("17", count.Text);
        Assert.AreEqual("17", Transitions.GetRollingText(count));
        Assert.IsFalse(count.HasAnimatedProperties, "posé avant d'être à l'écran, il ne bouge pas");
        Transitions.SetRollingText(count, "16");
        Assert.AreEqual("16", count.Text);
        Assert.IsTrue(count.HasAnimatedProperties);
        Assert.IsInstanceOfType<TranslateTransform>(count.RenderTransform);
        Wait(() => count.Opacity >= 1 && ((TranslateTransform)count.RenderTransform).Y == 0);
        Assert.AreEqual(1.0, count.Opacity);

        // Un compte qui paraît, ou qui s'en va, n'est pas un compte qui change ; animations réduites : rien.
        Transitions.SetRollingText(fresh, "3");
        Assert.AreEqual("3", fresh.Text);
        Assert.IsFalse(fresh.HasAnimatedProperties);
        Transitions.SetRollingText(fresh, null);
        Assert.AreEqual(string.Empty, fresh.Text);
        Assert.IsFalse(fresh.HasAnimatedProperties);
        Transitions.SetRollingText(fresh, "4");
        design.ReducedMotion = true;
        Transitions.SetRollingText(fresh, "5");
        Assert.AreEqual("5", fresh.Text);
        Assert.IsFalse(fresh.HasAnimatedProperties);
        Transitions.SetRollingText(new Border(), "sans effet");
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.GetAdvances(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.SetAdvances(null!, true));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.GetRollingText(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.SetRollingText(null!, "x"));
    }

    [STATestMethod]
    public void A_bar_grows_from_its_edge_and_a_share_done_advances()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var bar = new Border { Width = 20, Height = 40, VerticalAlignment = VerticalAlignment.Bottom };
        Transitions.SetGrowsFrom(bar, Dock.Bottom);
        Assert.AreEqual(Dock.Bottom, Transitions.GetGrowsFrom(bar));
        var row = new Border { Height = 8, Width = 100, HorizontalAlignment = HorizontalAlignment.Left };
        Transitions.SetGrowsFrom(row, Dock.Left);
        var share = new Border { Height = 4 };
        Transitions.SetFill(share, 0.25);
        var host = Host.Of(design, new StackPanel { Children = { new Grid { Height = 80, Children = { bar } }, row, share } });
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };
        Host.Layout(host);

        // Une barre qui arrive pousse depuis son pied ; une barre horizontale, depuis la gauche.
        var grown = (ScaleTransform)bar.RenderTransform;
        Assert.AreEqual(new Point(0.5, 1), bar.RenderTransformOrigin);
        Assert.AreEqual(new Point(0, 0.5), row.RenderTransformOrigin);
        Assert.IsInstanceOfType<ScaleTransform>(row.RenderTransform);
        Assert.IsTrue(grown.HasAnimatedProperties, "elle pousse");
        Assert.AreEqual(1.0, grown.ScaleX, "en hauteur seulement");
        Wait(() => grown.ScaleY >= 1);
        Assert.AreEqual(1.0, grown.ScaleY);

        // Sa valeur change : elle repart de son ancienne taille. Une taille qui ne change pas ne fait rien.
        bar.Height = 80;
        Host.Layout(host);
        var taller = (ScaleTransform)bar.RenderTransform;
        Assert.AreNotSame(grown, taller);
        Assert.IsTrue(taller.HasAnimatedProperties, "elle grandit depuis son ancienne hauteur");
        Wait(() => taller.ScaleY >= 1);
        bar.Width = 24;
        Host.Layout(host);
        Assert.AreSame(taller, bar.RenderTransform, "plus large, pas plus haute : rien ne pousse");

        // Les autres bords, et les valeurs qui ne disent rien.
        Assert.IsTrue(Transitions.Stretch(bar, 0.5, Dock.Top));
        Assert.AreEqual(new Point(0.5, 0), bar.RenderTransformOrigin);
        Assert.IsTrue(Transitions.Stretch(bar, 0.5, Dock.Right));
        Assert.AreEqual(new Point(1, 0.5), bar.RenderTransformOrigin);
        Assert.IsFalse(Transitions.Stretch(bar, 1, Dock.Left), "déjà à sa taille");
        Assert.IsFalse(Transitions.Stretch(bar, double.NaN, Dock.Left));
        Assert.IsFalse(Transitions.Stretch(bar, double.PositiveInfinity, Dock.Left));

        // La part faite d'une progression : étirée à sa valeur d'emblée, elle avance en glissant ensuite.
        var done = (ScaleTransform)share.RenderTransform;
        Assert.AreEqual(0.25, done.ScaleX, "posée avant d'être à l'écran : d'un coup");
        Assert.AreEqual(new Point(0, 0.5), share.RenderTransformOrigin);
        Assert.AreEqual(0.25, Transitions.GetFill(share));
        Transitions.SetFill(share, 0.75);
        Assert.AreSame(done, share.RenderTransform);
        Assert.IsTrue(done.HasAnimatedProperties, "elle avance en glissant");
        Wait(() => done.ScaleX >= 0.75);
        Assert.AreEqual(0.75, done.ScaleX);
        Transitions.SetFill(share, double.NaN);
        Assert.AreEqual(0.75, done.ScaleX, "une valeur qui ne dit rien est ignorée");

        // Animations réduites, ou barre qui n'en veut plus : rien ne bouge.
        design.ReducedMotion = true;
        Transitions.SetFill(share, 0.5);
        Assert.AreEqual(0.5, done.ScaleX);
        Assert.IsFalse(Transitions.Stretch(bar, 0.5, Dock.Bottom));
        design.ReducedMotion = false;
        Transitions.SetGrowsFrom(bar, null);
        var kept = bar.RenderTransform;
        bar.Height = 20;
        Host.Layout(host);
        Assert.AreSame(kept, bar.RenderTransform);
        Transitions.SetGrowsFrom(new System.Windows.Documents.Run(), Dock.Left);
        Transitions.SetFill(new System.Windows.Documents.Run(), 0.5);
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.Stretch(null!, 0, Dock.Left));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.GetGrowsFrom(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.SetGrowsFrom(null!, Dock.Left));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.GetFill(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.SetFill(null!, 1));
    }

    [STATestMethod]
    public void What_replaces_something_fades_in_and_a_colour_laid_on_text_fades()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var skip = new Button { Content = "Passer" };
        var next = new Button { Content = "Suivant" };
        Transitions.SetSwappedIn(skip, true);
        Transitions.SetSwappedIn(next, false);
        Assert.IsFalse(Transitions.GetSwappedIn(next));
        Assert.AreEqual(Visibility.Collapsed, next.Visibility, "il laisse la place");
        var word = new System.Windows.Documents.Run("mitose");
        var text = new TextBlock();
        text.Inlines.Add(word);
        var count = new TextBlock { Width = 80, TextAlignment = TextAlignment.Right };
        Transitions.SetRollingText(count, "3 / 14");
        var host = Host.Of(design, new AdornerDecorator { Child = new StackPanel { Children = { skip, next, text, count } } });
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };
        Host.Layout(host);
        Host.Flush();
        Assert.IsFalse(skip.HasAnimatedProperties, "la vue qui s'ouvre montre tout d'un coup");

        // « Passer » devient « Suivant » : celui qui se montre paraît en fondu.
        Transitions.SetSwappedIn(skip, false);
        Transitions.SetSwappedIn(next, true);
        Assert.AreEqual(Visibility.Collapsed, skip.Visibility, "celui qui s'en va part d'un coup");
        Assert.IsFalse(skip.HasAnimatedProperties);
        Assert.AreEqual(Visibility.Visible, next.Visibility);
        Assert.IsTrue(next.HasAnimatedProperties);
        Wait(() => next.Opacity >= 1);
        Transitions.SetSwappedIn(next, null);
        Assert.AreEqual(Visibility.Visible, next.Visibility, "sans valeur, rien ne change");

        // Un fond posé sur un mot, un texte qui reprend sa couleur : en fondu, depuis la couleur d'avant.
        var marker = new SolidColorBrush(new TokenColor(255, 250, 220, 120).ToColor());
        word.Background = marker;
        Assert.IsTrue(Transitions.FadeBrush(text, word, System.Windows.Documents.TextElement.BackgroundProperty, null));
        Assert.IsTrue(word.HasAnimatedProperties);
        Wait(() => word.Background is SolidColorBrush { Color.A: 255 });
        Assert.AreEqual(marker.Color, ((SolidColorBrush)word.Background).Color, "arrivé, c'est la couleur posée");
        // D'une couleur vers rien, ou de rien vers une couleur : seule l'opacité change.
        var leaving = (SolidColorBrush)BrushTransition.Between(marker, null, 0.5)!;
        Assert.AreEqual(marker.Color.R, leaving.Color.R);
        Assert.IsLessThan(marker.Color.A, leaving.Color.A);
        var coming = (SolidColorBrush)BrushTransition.Between(null, marker, 0.5)!;
        Assert.AreEqual(marker.Color.G, coming.Color.G);
        Assert.IsNull(BrushTransition.Between(marker, null, 1));
        Assert.IsNull(BrushTransition.Between(null, null, 0.3));

        // Un compte qui change : l'ancienne valeur sort par le haut, dessinée là où elle était, la nouvelle arrive par le bas.
        var layer = AdornerLayer.GetAdornerLayer(count)!;
        var panel = (UIElement)VisualTreeHelper.GetParent(count);
        Transitions.SetRollingText(count, "4 / 14");
        Assert.AreEqual("4 / 14", count.Text);
        var ghosts = layer.GetAdorners(panel);
        Assert.IsNotNull(ghosts, "l'ancienne valeur a son image");
        Assert.HasCount(1, ghosts);
        var former = (Transitions.FormerTextAdorner)ghosts[0];
        Assert.IsFalse(former.IsHitTestVisible);
        Assert.IsTrue(former.HasAnimatedProperties, "elle monte en s'effaçant");
        Wait(() => layer.GetAdorners(panel) is null);
        Assert.IsNull(layer.GetAdorners(panel), "sortie, elle est retirée");
        // Le même compte redit ne roule pas ; sans couche d'ornements, seule la nouvelle valeur arrive.
        Transitions.SetRollingText(count, "4 / 14");
        Assert.IsNull(layer.GetAdorners(panel));
        var alone = new TextBlock { Text = "1" };
        var bare = Host.Of(design, alone);
        using var other = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 200, Height = 100 }) { RootVisual = bare };
        Host.Layout(bare);
        Assert.IsFalse(Transitions.Roll(alone, "0"));
        Assert.IsTrue(alone.HasAnimatedProperties, "la nouvelle arrive quand même");

        // Animations réduites : rien.
        design.ReducedMotion = true;
        Assert.IsFalse(Transitions.FadeBrush(text, word, System.Windows.Documents.TextElement.BackgroundProperty, marker));
        Assert.IsFalse(Transitions.Roll(count, "3 / 14"));
        Transitions.SetSwappedIn(new System.Windows.Documents.Run(), true);
        Transitions.SetSwappedIn(skip, true);
        Assert.IsFalse(skip.HasAnimatedProperties, "animations réduites : il est là d'un coup");
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.FadeBrush(null!, word, System.Windows.Documents.TextElement.BackgroundProperty, null));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.FadeBrush(text, null!, System.Windows.Documents.TextElement.BackgroundProperty, null));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.FadeBrush(text, word, null!, null));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.GetSwappedIn(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.SetSwappedIn(null!, true));
    }

    [STATestMethod]
    public void A_check_that_shows_by_itself_grows_in()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var already = new Border { Width = 18, Height = 18 };
        var check = new Border { Width = 18, Height = 18, Visibility = Visibility.Collapsed };
        Transitions.SetGrowsIn(already, true);
        Transitions.SetGrowsIn(check, true);
        Assert.IsTrue(Transitions.GetGrowsIn(check));
        var view = new StackPanel { Children = { already, check } };
        var window = new Window { Content = view, Resources = design.Dictionary, Left = -10000, Top = -10000, Width = 300, Height = 200, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        try
        {
            Host.Flush();
            Assert.IsFalse(already.HasAnimatedProperties, "la vue qui s'ouvre montre ses coches d'un coup");

            // L'étape vient d'être faite : sa coche paraît en grandissant.
            check.Visibility = Visibility.Visible;
            Assert.IsTrue(check.HasAnimatedProperties);
            Assert.IsInstanceOfType<ScaleTransform>(check.RenderTransform);
            Assert.AreEqual(new Point(0.5, 0.5), check.RenderTransformOrigin);
            Wait(() => check.Opacity >= 1 && ((ScaleTransform)check.RenderTransform).ScaleX >= 1);

            // La vue cachée puis revenue : la coche déjà là ne rejoue pas son arrivée.
            var shown = (ScaleTransform)check.RenderTransform;
            view.Visibility = Visibility.Collapsed;
            view.Visibility = Visibility.Visible;
            Assert.AreEqual(1.0, shown.ScaleX, "elle revient telle quelle");
            Assert.AreEqual(1.0, check.Opacity);

            // Décochée puis recochée : elle grandit de nouveau. Animations réduites, ou coche qui n'en veut plus : d'un coup.
            check.Visibility = Visibility.Collapsed;
            check.Visibility = Visibility.Visible;
            Assert.IsTrue(shown.HasAnimatedProperties);
            Wait(() => shown.ScaleX >= 1);
            design.ReducedMotion = true;
            check.Visibility = Visibility.Collapsed;
            check.Visibility = Visibility.Visible;
            Assert.AreEqual(1.0, shown.ScaleX);
            design.ReducedMotion = false;
            Transitions.SetGrowsIn(check, false);
            check.Visibility = Visibility.Collapsed;
            check.Visibility = Visibility.Visible;
            Assert.AreEqual(1.0, shown.ScaleX);
            Transitions.SetGrowsIn(new System.Windows.Documents.Run(), true);
            Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.GetGrowsIn(null!));
            Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.SetGrowsIn(null!, true));
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_page_that_arrives_rises_a_little_and_nothing_else_moves_meanwhile()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        Assert.AreEqual(new Duration(Motion.Page), design.Dictionary[DesignKeys.PageDuration]);
        var list = new ItemsControl { ItemsSource = Lines("a", "b", "c") };
        Transitions.SetNewcomerKey(list, "Card.Id");
        var page = new ContentControl { Content = list };
        var host = Host.Of(design, page);
        using var source = new HwndSource(new HwndSourceParameters("kyfRev essai") { Width = 480, Height = 320 }) { RootVisual = host };
        Host.Layout(host);

        // La page arrive : invisible le temps de se mettre en page, puis elle monte de quelques pixels et se pose.
        Assert.IsTrue(Transitions.Arrive(page));
        Assert.IsTrue(Transitions.GetIsArriving(page));
        Assert.IsTrue(Transitions.GetIsArriving(list), "ce qu'elle contient le sait");
        Assert.IsTrue(page.HasAnimatedProperties, "tenue invisible en attendant");
        Assert.AreEqual(Transform.Identity, page.RenderTransform, "pas encore partie");
        // Sa liste, vue pour la première fois, ne fait pas sa cascade par-dessus : un seul mouvement à l'écran.
        Assert.AreEqual(0, Transitions.Welcome(list));
        Assert.IsFalse(RowOf(list, 0).HasAnimatedProperties);
        Assert.AreEqual(0, Transitions.Cascade(list));
        Assert.AreEqual(0, Transitions.RisesOf(page));
        Wait(() => !Transitions.GetIsArriving(page));
        Assert.AreEqual(1, Transitions.RisesOf(page), "elle est montée, une fois");
        Assert.AreEqual(Transform.Identity, page.RenderTransform, "posée, elle n'est plus décalée");
        Assert.AreEqual(1.0, page.Opacity);
        Assert.IsFalse(Transitions.GetIsArriving(list));
        // La courbe des pages de Windows : les deux tiers du chemin dans le premier dixième du temps.
        Assert.AreEqual(new Point(0.1, 0.9), Transitions.PageEase.ControlPoint1);
        Assert.AreEqual(new Point(0.2, 1), Transitions.PageEase.ControlPoint2);
        Assert.IsGreaterThan(0.6, Transitions.PageEase.GetSplineProgress(0.11));

        // Une arrivée remplacée par une autre ne touche plus à rien ; la dernière finit à sa place.
        Assert.IsTrue(Transitions.Arrive(page));
        Assert.IsTrue(Transitions.Arrive(page));
        Wait(() => !Transitions.GetIsArriving(page));
        Assert.AreEqual(2, Transitions.RisesOf(page), "une seule montée de plus, pas deux");
        Assert.AreEqual(Transform.Identity, page.RenderTransform);
        Assert.AreEqual(1.0, page.Opacity);

        // Une page qui montre une fenêtre native ne bouge pas : elle est montrée telle quelle.
        Assert.IsTrue(Transitions.Arrive(page, () => true));
        Wait(() => !Transitions.GetIsArriving(page));
        Assert.AreEqual(2, Transitions.RisesOf(page), "elle n'est pas montée");
        Assert.AreEqual(Transform.Identity, page.RenderTransform);
        Assert.AreEqual(1.0, page.Opacity);
        Assert.IsFalse(page.HasAnimatedProperties && page.Opacity < 1);

        // Animations réduites : la page est là d'un coup.
        design.ReducedMotion = true;
        Assert.AreEqual(new Duration(TimeSpan.Zero), design.Dictionary[DesignKeys.PageDuration]);
        Assert.IsFalse(Transitions.Arrive(page));
        Assert.IsFalse(Transitions.GetIsArriving(page));
        Assert.AreEqual(1.0, page.Opacity);
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.Arrive(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => Transitions.GetIsArriving(null!));
    }
}
