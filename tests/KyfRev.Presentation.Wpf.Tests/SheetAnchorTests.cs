using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KyfRev.DesignSystem.Controls;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Reading;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// L'ancre de position (<see cref="SheetAnchor"/>) : la même clé que la page de l'éditeur, le bloc du haut relevé, retrouvé
/// par son texte ou son rang ; et la bascule entre Lire et Réviser, qui garde le texte au même endroit de la fenêtre.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class SheetAnchorTests
{
    /// <summary>Les exemples communs à la page de l'éditeur (ancre.test.ts) et à l'application.</summary>
    private static IEnumerable<(string Text, string Key)> SharedKeys()
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repository.Root, "tests", "fixtures", "ancre-de-position", "cles.json")));
        return [.. file.RootElement.EnumerateArray().Select(example => (example.GetProperty("texte").GetString()!, example.GetProperty("cle").GetString()!))];
    }

    [TestMethod]
    public void The_key_of_a_block_is_the_one_the_editor_page_computes()
    {
        var examples = SharedKeys().ToList();

        Assert.IsGreaterThan(10, examples.Count);
        foreach (var (text, key) in examples)
        {
            Assert.AreEqual(key, SheetAnchor.KeyOf(text), text);
        }
        Assert.AreEqual(new string('e', SheetAnchor.KeyLength), SheetAnchor.KeyOf(new string('é', 100)));
        Assert.AreEqual(string.Empty, SheetAnchor.KeyOf(null));
    }

    [TestMethod]
    public void The_anchor_is_the_text_block_whose_top_is_nearest_the_reading_line()
    {
        (string, double)[] blocks = [("titre", -300), (string.Empty, -120), ("premier", -40), ("repete", 30), ("repete", 90), ("fin", 700)];

        Assert.AreEqual(new SheetAnchor("repete", 1, 3, 90), SheetAnchor.Pick(blocks, 600), "le plus près du tiers de la vue (200)");
        Assert.AreEqual(new SheetAnchor("milieu", 0, 1, 230), SheetAnchor.Pick([("haut", 10), ("milieu", 230), ("bas", 500)], 600), "pas le premier : celui où l'on regarde");
        Assert.AreEqual(new SheetAnchor("a", 0, 0, 150), SheetAnchor.Pick([("a", 150), ("b", 250)], 600), "à égalité, le premier");
        Assert.AreEqual(new SheetAnchor("a", 0, 0, -0.5), SheetAnchor.Pick([("a", -0.5), ("b", 700)], 600), "tout juste au-dessus compte comme dans la vue");
        Assert.AreEqual(new SheetAnchor("a", 0, 0, 800), SheetAnchor.Pick([("a", 800), ("b", 900)], 600), "tous dessous : le premier");
        Assert.AreEqual(new SheetAnchor("long", 0, 0, -900), SheetAnchor.Pick([("long", -900), ("suite", 900)], 600), "le suivant commence sous la vue");
        Assert.AreEqual(new SheetAnchor("a", 1, 1, -400), SheetAnchor.Pick([("a", -900), ("a", -400)], 600), "tous au-dessus : le dernier");
        Assert.AreEqual(new SheetAnchor("vu", 0, 1, 10), SheetAnchor.Pick([("replie", double.NaN), ("vu", 10)], 600), "pas encore mis en page, il garde son rang");
        Assert.IsNull(SheetAnchor.Pick([], 600));
        Assert.IsNull(SheetAnchor.Pick([(string.Empty, 0)], 600));
        Assert.IsNull(SheetAnchor.Pick([("x", double.NaN)], 600));
    }

    [TestMethod]
    public void The_block_is_found_by_its_text_then_by_its_rank()
    {
        string[] keys = ["titre", "repete", "milieu", "repete", "fin"];

        Assert.AreEqual(3, new SheetAnchor("repete", 1, 0, 0).FindIn(keys), "même texte, même occurrence");
        Assert.AreEqual(2, new SheetAnchor("milieu", 0, 4, 0).FindIn(keys));
        Assert.AreEqual(3, new SheetAnchor("repete", 5, 4, 0).FindIn(keys), "l'occurrence manque : le plus proche de son rang");
        Assert.AreEqual(1, new SheetAnchor("repete", 5, 0, 0).FindIn(keys));
        Assert.AreEqual(2, new SheetAnchor("change", 0, 2, 0).FindIn(keys), "le texte a changé : son rang");
        Assert.AreEqual(4, new SheetAnchor("change", 0, 99, 0).FindIn(keys));
        Assert.AreEqual(0, new SheetAnchor("change", 0, -3, 0).FindIn(keys));
        Assert.AreEqual(-1, new SheetAnchor("a", 0, 0, 0).FindIn([]));
        Assert.AreEqual(new SheetAnchor("a", 0, 0, 12), new SheetAnchor("a", 0, 0, 3).At(12));
    }

    /// <summary>Une longue fiche, avec des titres, du gras (des trous en révision), une liste, un tableau et du code.</summary>
    internal static string LongBody { get; } = "# Réseau\n\n" + string.Concat(Enumerable.Range(1, 48).Select(index => index switch
    {
        _ when index % 12 == 0 => $"## Partie {index / 12}\n\n",
        _ when index % 12 == 5 => $"- Point {index} de la liste\n- Le **suivant** du point {index}\n\n",
        _ when index % 12 == 7 => $"| Commande | Effet |\n|---|---|\n| show {index} | Montre la **table** {index} |\n\n",
        _ when index % 12 == 9 => $"```\nip route 10.0.{index}.0 255.255.255.0\n```\n\n",
        _ => $"Paragraphe {index} avec un **mot {index}** à retenir, et une phrase assez longue pour passer à la ligne dans la colonne de lecture.\n\n",
    }));

    [STATestMethod]
    public void The_reader_finds_its_anchor_in_paragraphs_lists_tables_and_code()
    {
        using var scene = new ReadingScene(LongBody, 1280, ThemeKind.Light);
        var viewer = scene.SheetPage.SheetText;
        var keys = viewer.TextBlocks().Select(block => block.Key).ToList();

        CollectionAssert.Contains(keys, SheetAnchor.KeyOf("Paragraphe 1 avec un mot 1 à retenir, et une phrase"));
        CollectionAssert.Contains(keys, SheetAnchor.KeyOf("Point 5 de la liste"), "les éléments de liste");
        CollectionAssert.Contains(keys, SheetAnchor.KeyOf("Montre la table 7"), "les cases de tableau");
        CollectionAssert.Contains(keys, SheetAnchor.KeyOf("ip route 10.0.9.0 255.255.255.0"), "le code");
        CollectionAssert.Contains(keys, SheetAnchor.KeyOf("Partie 1"), "les titres");
        var header = viewer.Document.Blocks.FirstBlock;
        Assert.AreSame(SheetDocumentViewer.SheetHeaderMark, header.Tag);
        Assert.IsFalse(viewer.TextBlocks().Any(block => ReferenceEquals(block.Block, header)), "pas l'en-tête de la fiche, que l'éditeur n'a pas");

        // Amené à un bloc du milieu, au haut voulu : il y est, et c'est lui que la vue relève.
        var middle = new SheetAnchor(SheetAnchor.KeyOf("Paragraphe 30 avec un mot 30 à retenir, et une phrase"), 0, 0, 120);
        var reached = viewer.GoToAnchor(middle);
        Assert.IsNotNull(reached);
        Assert.AreEqual(120, reached.Value, 1);
        Assert.AreEqual(reached.Value, viewer.TopOfAnchor(middle)!.Value, 0.01, "relu sans défiler, il est là");
        var anchor = viewer.AnchorAt();
        Assert.IsNotNull(anchor);
        Assert.IsGreaterThanOrEqualTo(-1, anchor.Offset);
        // Le bloc relevé est celui qui est le plus près du tiers de la vue : au moins aussi près que celui qu'on a amené.
        var line = viewer.ActualHeight * SheetAnchor.ReadingLine;
        Assert.IsLessThanOrEqualTo(Math.Abs(120 - line) + 0.5, Math.Abs(anchor.Offset - line), "le bloc où l'on regarde");

        // Un texte qui ne se retrouve pas : son rang.
        Assert.IsNotNull(viewer.GoToAnchor(new SheetAnchor("introuvable", 0, 3, 0)));
        // En haut de la fiche, la vue ne peut pas remonter plus haut que le début : le premier bloc s'arrête plus haut que voulu.
        var first = new SheetAnchor(keys[0], 0, 0, 2000);
        Assert.IsLessThan(2000, viewer.GoToAnchor(first)!.Value);
    }

    [STATestMethod]
    public void A_hidden_or_empty_reader_has_no_anchor()
    {
        var viewer = new SheetDocumentViewer();
        Assert.IsNull(viewer.AnchorAt());
        Assert.IsNull(viewer.GoToAnchor(new SheetAnchor("a", 0, 0, 0)));
        Assert.IsNull(viewer.TopOfAnchor(new SheetAnchor("a", 0, 0, 0)));
        Assert.IsEmpty(viewer.TextBlocks());
    }

    [STATestMethod]
    public void Between_reading_and_revising_the_text_stays_at_the_same_place_of_the_window()
    {
        foreach (var (width, theme) in new[] { (1280.0, ThemeKind.Light), (470.0, ThemeKind.Dark) })
        {
            using var scene = new ReadingScene(LongBody, width, theme);
            var page = scene.SheetPage;
            scene.ScrollTo(1600);
            var anchor = page.ReadingAnchor();
            Assert.IsNotNull(anchor);
            var before = scene.WindowTopOf(anchor);

            // Les essais coupent les transitions ; celui-ci les rend, le temps de voir l'image posée pendant la bascule.
            Transitions.Skip = false;
            try
            {
                scene.Page.IsReviseOn = true;
                Assert.IsTrue(page.IsCovered, "l'image de la lecture est posée avant que rien ne bouge");
                UiThread.AsSoonAs(() => page.IsPinned);
                Assert.IsTrue(scene.Page.Holes.HasHoles, "la barre des trous paraît et pousse la fiche");
                Assert.AreEqual(before, scene.WindowTopOf(anchor), 1, "en révision, le bloc du haut n'a pas bougé dans la fenêtre");
                if (scene.Page.ShowsOutline)
                {
                    Assert.IsInstanceOfType<TranslateTransform>(page.OutlinePane.RenderTransform, "le plan, à côté, glisse avec la barre au lieu de sauter");
                    var start = ((TranslateTransform)page.OutlinePane.RenderTransform).Y;
                    Assert.IsLessThan(0, start, "il part de plus haut, là où il était");
                    Assert.IsFalse(page.BodyClip.ClipToBounds, "le corps de la page n'est plus rogné à son bord haut pendant le trajet");
                    var open = Assert.IsInstanceOfType<RectangleGeometry>(page.BodyClip.Clip);
                    Assert.IsLessThanOrEqualTo(start + 0.5, open.Rect.Y, "sa découpe s'ouvre d'autant vers le haut : le plan reste entier sous la barre qui paraît");
                    Assert.AreEqual(page.BodyClip.ActualHeight, open.Rect.Bottom, 0.5, "et reste à son bord bas");
                }
                scene.Capture($"bascule-reviser-{width}-{theme}");
                UiThread.Until(() => !page.IsCovered);
                UiThread.Until(() => page.BodyClip.ClipToBounds);
                Assert.IsNull(page.BodyClip.Clip, "le trajet fini, le corps est de nouveau rogné à ses bords");
                Assert.AreEqual(before, scene.WindowTopOf(anchor), 1);

                scene.Page.IsReadOn = true;
                Assert.IsTrue(page.IsCovered);
                TestShell.Flush();
                Assert.AreEqual(before, scene.WindowTopOf(anchor), 1, "de retour en lecture, non plus");
                Assert.IsTrue(page.BodyClip.ClipToBounds, "la barre partie, le plan remonte : rien à découvrir au-dessus");
                Assert.IsNull(page.BodyClip.Clip);
                UiThread.Until(() => !page.IsCovered);
                Assert.AreEqual(before, scene.WindowTopOf(anchor), 1);
                scene.Capture($"bascule-lire-{width}-{theme}");
            }
            finally
            {
                Transitions.Skip = true;
            }
        }
    }

    [STATestMethod]
    public void At_the_top_of_the_sheet_the_text_glides_where_the_bar_of_holes_leaves_it()
    {
        using var scene = new ReadingScene(LongBody, 1280, ThemeKind.Light, revising: true);
        var page = scene.SheetPage;
        Assert.IsTrue(scene.Page.Holes.HasHoles);
        var anchor = page.ReadingAnchor()!;
        var before = scene.WindowTopOf(anchor);
        Transitions.Skip = false;
        try
        {
            scene.Page.IsReadOn = true;
            // La barre des trous cède sa place d'un coup : c'est son image, prise avant, qui part. Son contenu change dès que
            // la révision s'arrête ; il ne se voit pas (essai à l'écran : la barre rapetissait d'un coup, puis glissait).
            Assert.AreEqual(Visibility.Collapsed, page.HolesBar.Visibility);
            Assert.IsTrue(page.AreBarsCovered, "l'image des barres est à leur place");
            UiThread.AsSoonAs(() => page.IsPinned);
            // La lecture ne peut pas remonter plus haut que le début : le texte part de sa place d'avant et glisse jusqu'à la
            // sienne, en même temps que l'image de la barre monte (et non plus après elle).
            UiThread.AsSoonAs(() => page.SheetArea.RenderTransform is TranslateTransform);
            Assert.IsInstanceOfType<TranslateTransform>(page.BarCover.RenderTransform, "l'image de la barre part en même temps");
            // L'image de la bascule glisse avec le texte : le bloc y est toujours là où il est dans la lecture, sans quoi le
            // fondu montre le texte deux fois (essai à l'écran).
            for (var look = 0; look < 5 && page.IsCovered; look++)
            {
                Assert.AreEqual(anchor.Offset, scene.WindowTopOf(anchor) - page.ModeCover.TranslatePoint(default, page).Y, 1, "le bloc, dans l'image et dans la lecture");
                TestShell.Flush();
            }
            UiThread.Until(() => !page.IsCovered && !page.AreBarsCovered && page.SheetArea.RenderTransform == Transform.Identity);
            Assert.IsLessThan(before - 10, scene.WindowTopOf(anchor), "arrivé à la place que la barre a laissée");
        }
        finally
        {
            Transitions.Skip = true;
        }

        // Animations coupées : pas de fondu, pas de glissement ; la bascule est nette, et le texte au même endroit.
        var again = page.ReadingAnchor()!;
        var top = scene.WindowTopOf(again);
        scene.Page.IsReviseOn = true;
        TestShell.Flush();
        UiThread.Until(() => !page.IsCovered);
        Assert.AreEqual(Transform.Identity, page.SheetArea.RenderTransform);
        Assert.IsFalse(page.ModeCover.HasAnimatedProperties);
        Assert.AreEqual(top, scene.WindowTopOf(again), 1);
    }

    [STATestMethod]
    public void A_gesture_in_the_page_gives_the_text_back_to_the_user()
    {
        using var scene = new ReadingScene(LongBody, 1280, ThemeKind.Light);
        var page = scene.SheetPage;
        scene.ScrollTo(900);

        scene.Page.IsReviseOn = true;
        TestShell.Flush();
        Assert.IsTrue(page.IsPinned, "après la bascule, la lecture tient le texte en place");
        page.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, -120) { RoutedEvent = UIElement.PreviewMouseWheelEvent });
        Assert.IsFalse(page.IsPinned, "la molette la lui reprend");

        scene.Page.IsReadOn = true;
        TestShell.Flush();
        Assert.IsTrue(page.IsPinned);
        page.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(page)!, 0, System.Windows.Input.Key.Down) { RoutedEvent = UIElement.PreviewKeyDownEvent });
        Assert.IsFalse(page.IsPinned, "une touche aussi");

        // Une autre fiche dans la même page : rien de la bascule d'avant ne reste.
        scene.Page.IsReviseOn = true;
        page.DataContext = scene.Vault.Page();
        Assert.IsFalse(page.IsCovered);
        Assert.IsFalse(page.IsPinned);
    }

    [STATestMethod]
    [DataRow(800)]
    [DataRow(1280)]
    public void A_picture_of_the_text_row_has_its_size_and_the_page_background(int width)
    {
        using var scene = new ReadingScene("## Un\n\nUn texte court.\n\n## Deux\n\nUn autre.", width, ThemeKind.Dark);
        var page = scene.SheetPage;
        // À 1280, le plan est à gauche de la fiche : la zone du texte ne commence pas au bord de la page (essai à l'écran :
        // l'image de bascule était décalée d'autant vers la droite).
        Assert.AreEqual(width > 1000, VisualTreeHelper.GetOffset(page.SheetArea).X > 0);
        // Une marque à un endroit connu de la zone du texte : l'image la montre au même endroit.
        var mark = new System.Windows.Shapes.Rectangle { Fill = Brushes.Lime, Width = 10, Height = 10, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(300, 60, 0, 0) };
        Grid.SetRow(mark, 1);
        page.SheetArea.Children.Add(mark);
        page.UpdateLayout();
        // L'image du moteur, rouge, posée à sa place sur celle de la zone du texte.
        var red = Enumerable.Repeat(new byte[] { 0, 0, 255, 255 }, 16).SelectMany(pixel => pixel).ToArray();
        var engine = BitmapSource.Create(4, 4, 96, 96, PixelFormats.Pbgra32, null, red, 16);

        var picture = page.PictureOfTextRow(engine, new Rect(10, page.SheetArea.RowDefinitions[1].Offset + 10, 40, 40));

        Assert.IsNotNull(picture);
        Assert.IsGreaterThanOrEqualTo(page.SheetArea.ActualWidth, picture.PixelWidth);
        Assert.IsTrue(picture.IsFrozen);
        var scale = picture.PixelWidth / page.SheetArea.ActualWidth;
        var pixel = new byte[4];
        picture.CopyPixels(new Int32Rect((int)(30 * scale), (int)(30 * scale), 1, 1), pixel, 4, 0);
        CollectionAssert.AreEqual(new byte[] { 0, 0, 255, 255 }, pixel, "l'image du moteur est dans celle de la zone");
        picture.CopyPixels(new Int32Rect((int)(200 * scale), (int)(5 * scale), 1, 1), pixel, 4, 0);
        Assert.AreEqual(255, pixel[3], "le fond de la page : l'image est opaque");
        picture.CopyPixels(new Int32Rect((int)(305 * scale), (int)(65 * scale), 1, 1), pixel, 4, 0);
        CollectionAssert.AreEqual(new byte[] { 0, 255, 0, 255 }, pixel, "ce qui est dans la zone est à sa place dans l'image");
        page.SheetArea.Height = 0;
        page.UpdateLayout();
        Assert.IsNull(page.PictureOfTextRow(), "sans place, pas d'image");
    }

    /// <summary>Une fiche en lecture, dans une fenêtre, avec le rappel actif : en révision, le gras fait des trous.</summary>
    internal sealed class ReadingScene : IDisposable
    {
        private readonly UiThread _ui = new();

        public ReadingScene(string body, double width, ThemeKind theme, bool revising = false)
        {
            Vault = new ReadingVault(body, passage: false);
            Test = new TestShell();
            Test.Design.Theme = theme;
            Page = Vault.Page(revising: revising, activeRecall: () => true);
            Page.LoadCommand.Execute(null);
            UiThread.Until(() => !Page.IsLoading);
            SheetPage = new SheetPage { DataContext = Page, Width = width, Height = 800 };
            Window = new Window { Content = new Canvas { Children = { SheetPage } }, Left = -10000, Top = -10000, Width = 800, Height = 600, ShowActivated = false, ShowInTaskbar = false };
            Window.Resources.MergedDictionaries.Add(Test.Design.Dictionary);
            Window.Show();
            TestShell.Flush();
            UiThread.Until(() => !SheetPage.SheetText.HasPendingWork);
            TestShell.Flush();
        }

        public ReadingVault Vault { get; }

        public TestShell Test { get; }

        public SheetPageViewModel Page { get; }

        public SheetPage SheetPage { get; }

        public Window Window { get; }

        /// <summary>Fait défiler la lecture jusque-là.</summary>
        public void ScrollTo(double offset)
        {
            var scroller = (ScrollViewer)SheetPage.SheetText.Template.FindName("PART_ContentHost", SheetPage.SheetText);
            scroller.ScrollToVerticalOffset(offset);
            SheetPage.UpdateLayout();
            TestShell.Flush();
        }

        /// <summary>Où est le bloc de l'ancre dans la page, de haut en bas.</summary>
        public double WindowTopOf(SheetAnchor anchor)
        {
            SheetPage.UpdateLayout();
            var local = SheetPage.SheetText.TopOfAnchor(anchor) ?? double.NaN;
            return SheetPage.SheetText.TranslatePoint(new Point(0, local), SheetPage).Y;
        }

        /// <summary>L'image de la page, écrite dans le dossier des captures s'il est donné.</summary>
        public void Capture(string name)
        {
            if (Environment.GetEnvironmentVariable("KYFREV_CAPTURES") is { Length: > 0 } folder && Directory.Exists(folder))
            {
                var picture = new RenderTargetBitmap((int)SheetPage.ActualWidth, (int)SheetPage.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                picture.Render(SheetPage);
                var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } };
                using var file = File.Create(Path.Combine(folder, name + ".png"));
                png.Save(file);
            }
        }

        public void Dispose()
        {
            Window.Close();
            Vault.Dispose();
            _ui.Dispose();
        }
    }
}
