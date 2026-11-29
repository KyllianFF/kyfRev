using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.DesignSystem;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Reading;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Une image est toujours entière dans sa feuille, en lecture et en révision, sur un papier réglé ou non : seule en tête de
/// fiche, rognée ou non, avec ou sans masques, au milieu du texte, à cheval sur une fin de page. Plus haute qu'une page,
/// elle y est réduite, comme dans un traitement de texte.
/// </summary>
/// <remarks>
/// Avec la variable d'environnement <c>KYFREV_CAPTURES</c> (un dossier), chaque essai y écrit l'image qu'il a regardée.
/// </remarks>
[TestClass]
[DoNotParallelize]
public sealed class ImagesOnSheetTests
{
    private const string Text = "Un paragraphe de texte ordinaire, assez long pour passer à la ligne dans la colonne de lecture et montrer où elle commence et où elle finit.";

    /// <summary>Une photo en portrait, plus large que le texte d'une feuille A4 : elle y est réduite à sa largeur.</summary>
    private static readonly byte[] Portrait = Picture(900, 1200);

    /// <summary>Une bande bien plus haute qu'une page.</summary>
    private static readonly byte[] Tower = Picture(500, 2400);

    public static IEnumerable<object[]> Cases()
    {
        foreach (var paper in new[] { PaperStyle.Lines, PaperStyle.LargeSquares, PaperStyle.Plain })
        {
            yield return [paper, "rognee-masquee", "![Photo](photo.png \"kyfrev-cadre:0,40,100,60 kyfrev-masques:10,20,30,15;50,50,20,10\")\n"];
            yield return [paper, "rognee", "![Photo](photo.png \"kyfrev-cadre:0,40,100,60\")\n"];
            yield return [paper, "entiere", "![Photo](photo.png)\n"];
            yield return [paper, "au-milieu", $"{Text}\n\n![Photo](photo.png \"kyfrev-cadre:0,40,100,60\")\n\n{Text}\n"];
            yield return [paper, "fin-de-page", string.Join("\n\n", Enumerable.Repeat(Text, 7)) + "\n\n![Photo](photo.png \"kyfrev-masques:10,20,30,15\")\n\n" + Text + "\n"];
            yield return [paper, "plus-haute-qu-une-page", $"{Text}\n\n![Tour](tour.png)\n\n{Text}\n"];
            yield return [paper, "centree", $"{Text}\n\n![Photo](photo.png \"kyfrev-position:centre kyfrev-cadre:0,40,100,60\")\n\n{Text}\n"];
            yield return [paper, "dans-le-texte", $"Avant ![Photo](photo.png \"kyfrev-largeur:40\") après.\n\n{Text}\n"];
        }
    }

    [STATestMethod]
    [DynamicData(nameof(Cases))]
    public void In_reading_an_image_stays_whole_on_its_page(PaperStyle paper, string name, string body)
    {
        using var ui = new UiThread();
        using var shown = new Shown(body, paper, new PageLayout(PageFormat.A4));
        shown.WaitForPictures();
        shown.Capture($"image-feuille-a4-{PaperStyles.Name(paper)}-{name}");
        shown.AssertPicturesOnTheirSheets(name);
    }

    [STATestMethod]
    [DataRow(PaperStyle.Lines, ThemeKind.Light)]
    [DataRow(PaperStyle.Lines, ThemeKind.Dark)]
    [DataRow(PaperStyle.Graph, ThemeKind.Dark)]
    [DataRow(PaperStyle.Plain, ThemeKind.Light)]
    public void In_review_a_cropped_masked_image_stays_on_its_sheet(PaperStyle paper, ThemeKind theme)
    {
        using var ui = new UiThread();
        using var shown = new Shown("![Photo](photo.png \"kyfrev-cadre:0,40,100,60 kyfrev-masques:10,20,30,15;50,50,20,10\")\n\n" + Text + "\n", paper, new PageLayout(PageFormat.A4), theme);
        shown.WaitForPictures();
        shown.Viewer.Holes = new TextHoles { IsActive = true };
        shown.Settle();
        Assert.IsTrue(shown.Viewer.Holes.HasHoles, "les masques de l'image sont des trous");
        shown.Capture($"image-revision-a4-{PaperStyles.Name(paper)}-{theme}");
        shown.AssertPicturesOnTheirSheets("révision");
    }

    /// <summary>
    /// À l'impression, la barre de défilement est cachée : le texte n'en prenait pas moins sa place, et une image à la largeur
    /// du texte passait dans la marge de droite.
    /// </summary>
    [STATestMethod]
    [DataRow("rognee", "![Photo](photo.png \"kyfrev-cadre:0,40,100,60\")\n")]
    [DataRow("plus-haute-qu-une-page", $"{Text}\n\n![Tour](tour.png)\n\n{Text}\n")]
    public void In_print_an_image_stays_whole_on_its_page(string name, string body)
    {
        using var ui = new UiThread();
        using var shown = new Shown(body, PaperStyle.Lines, new PageLayout(PageFormat.A4), printing: true);
        shown.WaitForPictures();
        Assert.IsTrue(shown.Viewer.ShowsWhole);
        shown.Capture($"image-impression-a4-{name}");
        shown.AssertPicturesOnTheirSheets($"impression {name}");
    }

    [STATestMethod]
    [DataRow(470)]
    [DataRow(900)]
    [DataRow(2560)]
    public void On_an_endless_ruled_sheet_an_image_stays_between_the_text_around_it(double width)
    {
        using var ui = new UiThread();
        using var shown = new Shown($"{Text}\n\n![Photo](photo.png \"kyfrev-cadre:0,40,100,60\")\n\n{Text}\n", PaperStyle.Lines, null, width: width);
        shown.WaitForPictures();
        shown.Capture($"image-sans-fin-lignes-{width.ToString(CultureInfo.InvariantCulture)}");
        var picture = shown.Pictures().Single();
        var paragraphs = shown.Viewer.Document!.Blocks.OfType<Paragraph>().Where(paragraph => paragraph.Tag is null).ToList();
        var before = shown.Lines(paragraphs[0]).Last();
        var after = shown.Lines(paragraphs[^1]).First();
        Assert.IsGreaterThanOrEqualTo(before.Bottom - 0.5, picture.Top, $"l'image commence sous le texte d'avant ({picture.Top:0.0} < {before.Bottom:0.0})");
        Assert.IsLessThanOrEqualTo(after.Top + 0.5, picture.Bottom, $"le texte d'après commence sous l'image ({after.Top:0.0} < {picture.Bottom:0.0})");
    }

    internal static byte[] Picture(int width, int height)
    {
        var pixels = new byte[width * height];
        for (var index = 0; index < pixels.Length; index++)
        {
            pixels[index] = (byte)(64 + (index / width * 128 / height));
        }
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(width, height, 96, 96, PixelFormats.Gray8, null, pixels, width)));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    private static IEnumerable<DependencyObject> Visuals(DependencyObject root)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            yield return child;
            foreach (var deeper in Visuals(child))
            {
                yield return deeper;
            }
        }
    }

    /// <summary>Une fiche montrée par la vue de lecture, sur sa feuille, avec ses images lues dans le coffre.</summary>
    private sealed class Shown : IDisposable
    {
        private readonly Window _window;
        private readonly Border _host;

        public Shown(string body, PaperStyle paper, PageLayout? layout, ThemeKind theme = ThemeKind.Light, double? width = null, bool printing = false)
        {
            var design = new DesignResources(theme, reducedMotion: false);
            var choices = new PaperChoices(IsOn: paper != PaperStyle.Plain, Endless: paper, A4: paper, A5: paper, A6: paper);
            // À l'impression, comme dans sa vue : la largeur de la feuille et de la barre, cachée, et le texte entier, sans papier.
            var wide = width ?? (layout is { IsPaged: true } ? layout.WidthPixels + SystemParameters.VerticalScrollBarWidth + (printing ? 0 : 8) : 900);
            Viewer = printing
                ? new SheetDocumentViewer { Width = wide, ShowsWhole = true, DrawsPaper = false, Paper = new SheetPaper(choices, PageLayout.Default, SheetPageLayouts.None), PageLayout = layout }
                : new SheetDocumentViewer { Width = wide, Height = 2600, Paper = new SheetPaper(choices, PageLayout.Default, SheetPageLayouts.None), PageLayout = layout, ShowsSheet = true };
            _host = new Border { Child = Viewer, Width = wide, Height = 2600, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            _host.Resources.MergedDictionaries.Add(design.Dictionary);
            _host.Resources[ReadingComfort.ResourceKey] = ReadingComfort.Of(new MachinePreferences { Font = ReadingFont.Serif });
            _host.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Background");
            _window = new Window { Content = new Canvas { Children = { _host } }, Left = -10000, Top = -10000, Width = 400, Height = 300, ShowActivated = false, ShowInTaskbar = false };
            _window.Show();
            Viewer.Reading = SheetReading.Of(
                new OpenedSheet("f_1", "Voiture", "fiches/Photos/Voiture.md", "Photos", [], body.ReplaceLineEndings("\n"), 1, "sha256:essai", null, DateTimeOffset.UnixEpoch, null!, []),
                path => path.EndsWith("tour.png", StringComparison.Ordinal) ? Outcome.Of(Tower) : Outcome.Of(Portrait));
            Settle();
        }

        public SheetDocumentViewer Viewer { get; }

        public void Settle()
        {
            Viewer.CompleteDocument();
            for (var pass = 0; pass < 16; pass++)
            {
                TestShell.Flush();
                Viewer.UpdateLayout();
            }
        }

        /// <summary>Les images se lisent hors du fil de l'interface : la vue les attend, puis se recale.</summary>
        public void WaitForPictures()
        {
            UiThread.Until(() => Visuals(Viewer).OfType<Image>().Any(image => image.Source is not null));
            Settle();
        }

        public RenderTargetBitmap Capture(string name) => _host.Capture(name);

        /// <summary>Les images montrées, là où elles sont dans la vue.</summary>
        public List<Rect> Pictures() =>
            [.. Visuals(Viewer).OfType<Image>().Where(image => image.Source is not null && image.IsDescendantOf(Viewer)).Select(image => image.TransformToAncestor(Viewer).TransformBounds(new Rect(image.RenderSize)))];

        /// <summary>Les lignes d'un paragraphe, dans la vue : haut et bas.</summary>
        public IEnumerable<(double Top, double Bottom)> Lines(Paragraph paragraph)
        {
            var scope = Visuals(Viewer).OfType<ScrollViewer>().First().Content as UIElement ?? Viewer;
            var pointer = paragraph.ContentStart.GetInsertionPosition(LogicalDirection.Forward);
            for (var guard = 0; pointer is not null && pointer.CompareTo(paragraph.ContentEnd) < 0 && guard < 200; guard++)
            {
                var rect = pointer.GetCharacterRect(LogicalDirection.Forward);
                if (rect.IsEmpty || double.IsInfinity(rect.Top))
                {
                    yield break;
                }
                var origin = scope.TranslatePoint(new Point(rect.Left, rect.Top), Viewer);
                yield return (origin.Y, origin.Y + rect.Height);
                pointer = pointer.GetLineStartPosition(1);
            }
        }

        /// <summary>Chaque image est entière dans la zone de texte d'une feuille.</summary>
        public void AssertPicturesOnTheirSheets(string name)
        {
            var page = Viewer.Layout!;
            var sheets = Viewer.PageRects().Select(rect => rect.Sheet).ToList();
            var pictures = Pictures();
            Assert.IsNotEmpty(pictures, "l'image est montrée");
            Assert.IsNotEmpty(sheets, "la fiche a ses feuilles");
            foreach (var picture in pictures)
            {
                var zones = sheets.Select(sheet => new Rect(sheet.Left + page.MarginPixels, sheet.Top + page.MarginPixels, sheet.Width - (2 * page.MarginPixels), sheet.Height - (2 * page.MarginPixels))).ToList();
                var found = zones.Any(zone => picture.Top >= zone.Top - 1 && picture.Bottom <= zone.Bottom + 1 && picture.Left >= zone.Left - 1 && picture.Right <= zone.Right + 1);
                Assert.IsTrue(found, string.Create(CultureInfo.InvariantCulture, $"{name} : l'image ({picture.Left:0},{picture.Top:0} → {picture.Right:0},{picture.Bottom:0}) sort de sa feuille ; zones de texte : {string.Join(" ; ", zones.Select(zone => $"{zone.Left:0},{zone.Top:0} → {zone.Right:0},{zone.Bottom:0}"))}"));
            }
        }

        public void Dispose() => _window.Close();
    }
}
