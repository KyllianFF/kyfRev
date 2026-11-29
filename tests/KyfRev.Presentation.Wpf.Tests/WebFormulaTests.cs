using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Printing;
using KyfRev.Presentation.Wpf.Reading;
using WpfMath.Parsers;
using XamlMath.Exceptions;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Le repli des formules (plan §2.6) : ce que WpfMath ne sait pas dessiner, la page cachée le compose avec KaTeX, à la taille
/// et dans la couleur du texte, dans chaque thème et à l'impression ; une formule fausse garde sa source et son avis. Avec
/// <c>KYFREV_CAPTURES</c> (un dossier), les essais y écrivent les images qu'ils ont regardées.
/// </summary>
[TestClass]
public sealed class WebFormulaTests
{
    /// <summary>Deux commandes de KaTeX que WpfMath ne connaît pas.</summary>
    private const string Boxed = "\\boxed{E=mc^2}";

    private const string Arrow = "a \\xrightarrow{f} b";

    private const string Body = $"Une énergie ${Boxed}$ dans le texte, à côté de $E=mc^2$ par WpfMath, et une fausse $\\frac{{1}}{{$.\n\n$$\n{Arrow}\n$$\n\n$$\na \\to b\n$$\n";

    [TestMethod]
    public void The_samples_are_formulas_wpfmath_does_not_know()
    {
        foreach (var sample in new[] { Boxed, Arrow })
        {
            Assert.Throws<TexException>(() => WpfTeXFormulaParser.Instance.Parse(DocumentBuilder.Drawable(sample)), sample);
        }
    }

    [EngineTest]
    public void The_hidden_page_draws_a_formula_at_the_size_and_in_the_color_asked()
    {
        using var engine = new MermaidEngine(FakeEnvironment.WebData);

        var small = Draw(engine, Boxed, block: false, 16, "#c03020");
        var large = Draw(engine, Boxed, block: false, 32, "#c03020");
        var display = Draw(engine, Arrow, block: true, 19.2, "#2050c0");

        Assert.IsNotNull(small, "une formule que WpfMath ne connaît pas se dessine");
        Assert.IsNotNull(large);
        Assert.IsNotNull(display);
        Assert.IsGreaterThan(small.Height * 1.7, large.Height, "deux fois la taille du texte, deux fois plus haute");
        Assert.IsLessThan(small.Height * 2.3, large.Height);
        Assert.IsGreaterThan(16, small.Height, "au moins la hauteur du texte, cadre compris");
        Assert.IsLessThan(48, small.Height, "pas l'agrandissement de 21 % de KaTeX, ni une page entière");
        var ink = InkOf(small);
        Assert.IsGreaterThan(40, ink.Count, "les glyphes sont dessinés : les polices de KaTeX sont dans l'image");
        Assert.IsTrue(ink.All(pixel => pixel.R > pixel.B && pixel.R > pixel.G), "dans la couleur demandée");
        Assert.IsTrue(InkOf(display).All(pixel => pixel.B > pixel.R), "chaque formule dans la sienne");
        Save(large, "formule-page-cachee-boxed");
        Save(display, "formule-page-cachee-fleche");
    }

    /// <summary>L'image rendue par la page cachée, telle quelle, dans le dossier des captures.</summary>
    private static void Save(MermaidPicture picture, string name)
    {
        if (Environment.GetEnvironmentVariable("KYFREV_CAPTURES") is { Length: > 0 } folder && Directory.Exists(folder))
        {
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.Png.ToArray());
        }
    }

    [EngineTest]
    public void A_wrong_formula_draws_nothing_and_the_engine_answers_the_next()
    {
        using var engine = new MermaidEngine(FakeEnvironment.WebData);

        Assert.IsNull(Draw(engine, "\\frac{1}{", block: false, 16, "#000000"), "fausse, elle ne se compose pas");
        Assert.IsNull(Draw(engine, "\\nope{x}", block: false, 16, "#000000"), "une commande inconnue de KaTeX aussi");
        Assert.IsNotNull(Draw(engine, Boxed, block: false, 16, "#000000"), "et la suivante se dessine");
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    [DataRow(ThemeKind.HighContrast)]
    public void The_reading_draws_what_wpfmath_does_not_know_in_the_color_of_the_text(ThemeKind theme)
    {
        using var engine = new MermaidEngine(FakeEnvironment.WebData);
        var test = new TestShell();
        test.Design.Theme = theme;
        var viewer = new SheetDocumentViewer();
        var page = new Border { Child = viewer, Padding = new Thickness(16) };
        page.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Surface");
        var window = new Window { Content = page, Left = -10000, Top = -10000, Width = 720, Height = 400, ShowActivated = false, ShowInTaskbar = false };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Resources[MermaidEngine.ResourceKey] = engine;
        window.SetResourceReference(Window.BackgroundProperty, "Kyf.Brush.Surface");
        window.Show();
        try
        {
            viewer.Reading = Reading(Body);
            TestShell.Flush();
            var all = new List<WebFormula>();
            UiThread.Until(() =>
            {
                all = [.. Logical(viewer.Document!).OfType<WebFormula>()];
                return all.Count == 3 && all.All(formula => formula.Drawn.IsCompleted) && all.Count(formula => formula.ShowsPicture) == 2;
            }, TimeSpan.FromSeconds(25));
            var formulas = all.Where(formula => formula.ShowsPicture).ToList();
            var text = WebFormula.ColorOf((Brush)window.FindResource("Kyf.Brush.Text"));
            Assert.IsTrue(formulas.All(formula => formula.Color == text), "dans la couleur du texte du thème");
            var wrong = Logical(all.Single(formula => !formula.ShowsPicture)).OfType<TextBlock>().Single();
            Assert.AreEqual("$\\frac{1}{$", wrong.Text);
            Assert.AreEqual(ReadingText.FormulaAsText, wrong.ToolTip, "une formule fausse garde sa source et son avis");
            TestShell.Flush();
            page.Capture($"formules-repli-{theme switch { ThemeKind.Dark => "sombre", ThemeKind.HighContrast => "contraste", _ => "clair" }}");

            if (theme == ThemeKind.Light)
            {
                // Un autre thème : la formule se redessine dans la couleur de son texte.
                test.Design.Theme = ThemeKind.Dark;
                var dark = WebFormula.ColorOf((Brush)window.FindResource("Kyf.Brush.Text"));
                UiThread.Until(() => formulas.All(formula => formula.Color == dark && formula.ShowsPicture), TimeSpan.FromSeconds(25));
                TestShell.Flush();
                page.Capture("formules-repli-clair-puis-sombre");
            }
        }
        finally
        {
            window.Close();
        }
    }

    [EngineTest]
    public void A_printed_sheet_waits_for_the_formulas_of_the_hidden_page_and_prints_them_in_the_light_theme()
    {
        using var engine = new MermaidEngine(FakeEnvironment.WebData);
        var test = new TestShell(dark: true);
        var print = new PrintViewModel(new FakePrinting());
        var view = new PrintView { DataContext = print, Width = 900, Height = 700 };
        var host = new Border { Child = view, Width = 900, Height = 700 };
        host.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        host.Resources[MermaidEngine.ResourceKey] = engine;
        host.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Surface");
        var window = new Window { Content = new Canvas { Children = { host } }, Left = -10000, Top = -10000, Width = 400, Height = 300, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        try
        {
            // Plus de formules que n'en dessine le premier tour : l'impression les attend toutes.
            var many = string.Concat(Enumerable.Range(1, 8).Select(i => $"$x_{{{i}}}$ ")) + "\n\n" + Body;
            print.Open(Reading(many), new PageLayout(PageFormat.A5));
            UiThread.Until(() => !print.IsPreparing && print.TotalPages > 0, TimeSpan.FromSeconds(30));
            var all = Logical(view.Viewer.Document!).OfType<WebFormula>().ToList();
            var formulas = all.Where(formula => formula.ShowsPicture).ToList();

            Assert.HasCount(3, all);
            Assert.IsTrue(all.All(formula => formula.Drawn.IsCompleted), "l'aperçu n'est prêt qu'avec elles");
            Assert.HasCount(2, formulas, "la fausse reste en texte");
            var light = WebFormula.ColorOf(new KyfRev.DesignSystem.DesignResources(ThemeKind.Light, reducedMotion: true).Dictionary["Kyf.Brush.Text"] as Brush);
            Assert.IsTrue(formulas.All(formula => formula.Color == light), "imprimées comme en thème clair, quel que soit celui de l'application");
            TestShell.Flush();
            host.Capture("formules-repli-impression");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void Without_the_engine_a_formula_wpfmath_does_not_know_stays_readable_and_the_builder_waits_for_nothing()
    {
        var builder = new DocumentBuilder(Reading(Body), _ => { }, opensLinks: false, showsHeader: false);
        var document = builder.Build();

        Assert.IsFalse(Logical(document).OfType<WebFormula>().Any());
        Assert.IsTrue(Logical(document).OfType<TextBlock>().Any(block => block.Text == $"${Boxed}$"));
        Assert.IsTrue(builder.Images.IsCompleted);
    }

    [STATestMethod]
    public void A_printed_sheet_draws_every_formula_at_once_and_its_pictures_wait_for_the_engine()
    {
        using var ui = new UiThread();
        var engine = new GatedFormulas();
        var body = string.Concat(Enumerable.Range(1, 10).Select(i => $"$x_{{{i}}}$ ")) + $"${Boxed}$";
        var builder = new DocumentBuilder(Reading(body), _ => { }, opensLinks: false, showsHeader: false, key => key == "Kyf.Brush.Text" ? Brushes.Black : null) { Pictures = engine };
        var document = builder.Build();

        Assert.IsTrue(builder.HasPendingWork, "la onzième attend son tour");
        builder.Complete(drawsFormulas: true);

        Assert.IsFalse(builder.HasPendingWork);
        var formula = Logical(document).OfType<WebFormula>().Single();
        Assert.AreEqual(("\\boxed{E=mc^2}", "#000000"), (engine.Asked.Single().Tex, engine.Asked.Single().Color));
        Assert.IsFalse(builder.Images.IsCompleted, "les images attendent la page cachée");
        Assert.IsFalse(formula.ShowsPicture, "sa source se lit en attendant");

        engine.Answer(Png(4, 2));
        UiThread.Until(() => builder.Images.IsCompleted);
        Assert.IsTrue(formula.ShowsPicture);

        // Sans couleur connue, rien n'est demandé avant que la formule ne se pose ; une image illisible garde la source.
        var unknown = new WebFormula(engine, Boxed, block: false, 16, new TextBlock(), color: null);
        Assert.IsTrue(unknown.Drawn.IsCompleted);
        Assert.HasCount(1, engine.Asked);
        var broken = new WebFormula(new BrokenFormulas(), Boxed, block: true, 16, new TextBlock(), "#000000");
        UiThread.Until(() => broken.Drawn.IsCompleted);
        Assert.IsFalse(broken.ShowsPicture);
        Assert.IsNull(WebFormula.ColorOf(new LinearGradientBrush()));
    }

    [STATestMethod]
    public void The_preview_of_the_formula_dialog_falls_back_on_the_hidden_page_too()
    {
        using var ui = new UiThread();
        var engine = new GatedFormulas();
        var preview = new FormulaPreview();
        preview.Resources[MermaidEngine.ResourceKey] = engine;
        preview.Resources["Kyf.Brush.Text"] = Brushes.White;

        preview.Tex = Boxed;

        Assert.IsInstanceOfType<WebFormula>(preview.Content);
        Assert.AreEqual("#ffffff", engine.Asked.Single().Color);
        preview.Tex = "x^2";
        Assert.IsNotInstanceOfType<WebFormula>(preview.Content, "WpfMath d'abord");
        preview.Tex = " ";
        Assert.IsNull(preview.Content);
    }

    private static MermaidPicture? Draw(MermaidEngine engine, string tex, bool block, double size, string color)
    {
        var drawing = engine.DrawFormulaAsync(tex, block, size, color);
        UiThread.Until(() => drawing.IsCompleted, TimeSpan.FromSeconds(25));
        return drawing.Result;
    }

    /// <summary>Les pixels peints de l'image (assez opaques et assez saturés pour ne pas être un bord adouci).</summary>
    private static List<Color> InkOf(MermaidPicture picture)
    {
        using var stream = new MemoryStream(picture.Png.ToArray());
        var image = new FormatConvertedBitmap(BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad), PixelFormats.Bgra32, null, 0);
        var stride = image.PixelWidth * 4;
        var pixels = new byte[stride * image.PixelHeight];
        image.CopyPixels(pixels, stride, 0);
        var ink = new List<Color>();
        for (var i = 0; i < pixels.Length; i += 4)
        {
            if (pixels[i + 3] > 200)
            {
                ink.Add(Color.FromArgb(pixels[i + 3], pixels[i + 2], pixels[i + 1], pixels[i]));
            }
        }
        return ink;
    }

    private static byte[] Png(int width, int height)
    {
        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, new byte[width * height * 4], width * 4);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    private static SheetReading Reading(string body) => SheetReading.Of(
        new OpenedSheet("f_1", "Énergie", "fiches/Physique/Énergie.md", "Physique", [], body, 1, "sha256:essai", null, DateTimeOffset.UnixEpoch, null!, []),
        _ => Outcome.Refused<byte[]>("non"));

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

    /// <summary>Une page cachée qui répond quand l'essai le dit.</summary>
    private sealed class GatedFormulas : IMermaidEngine
    {
        private readonly TaskCompletionSource<MermaidPicture?> _answer = new();

        public List<(string Tex, string Color)> Asked { get; } = [];

        public void Answer(byte[] png) => _answer.SetResult(new MermaidPicture(png, "data:image/png;base64,", 2, 1));

        public Task<MermaidPicture?> DrawAsync(string code, IReadOnlyDictionary<string, string> theme) => Task.FromResult<MermaidPicture?>(null);

        public Task<MermaidPicture?> DrawSvgAsync(ReadOnlyMemory<byte> svg) => Task.FromResult<MermaidPicture?>(null);

        public Task<MermaidPicture?> DrawNetworkAsync(string schema, IReadOnlyDictionary<string, string> colors) => Task.FromResult<MermaidPicture?>(null);

        public Task<MermaidPicture?> DrawFormulaAsync(string tex, bool block, double size, string color)
        {
            Asked.Add((tex, color));
            return _answer.Task;
        }
    }

    private sealed class FakePrinting : IPrintService
    {
        public IReadOnlyList<PrinterInfo> Printers() => [new("Bureau", true)];

        public string? Print(PrintJob job, DocumentPaginator pages) => null;
    }

    /// <summary>Une page cachée qui rend une image illisible.</summary>
    private sealed class BrokenFormulas : IMermaidEngine
    {
        public Task<MermaidPicture?> DrawAsync(string code, IReadOnlyDictionary<string, string> theme) => Task.FromResult<MermaidPicture?>(null);

        public Task<MermaidPicture?> DrawSvgAsync(ReadOnlyMemory<byte> svg) => Task.FromResult<MermaidPicture?>(null);

        public Task<MermaidPicture?> DrawNetworkAsync(string schema, IReadOnlyDictionary<string, string> colors) => Task.FromResult<MermaidPicture?>(null);

        public Task<MermaidPicture?> DrawFormulaAsync(string tex, bool block, double size, string color) =>
            Task.FromResult<MermaidPicture?>(new MermaidPicture(new byte[] { 1, 2, 3 }, "data:,", 2, 1));
    }
}
