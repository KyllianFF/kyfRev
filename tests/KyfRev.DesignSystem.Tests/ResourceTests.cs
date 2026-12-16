using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.DesignSystem.Tests;

/// <summary>
/// Les ressources : chaque clé que les styles nomment existe, les thèmes changent sans recharger
/// l'interface, aucune couleur n'est écrite en dur hors des jetons.
/// </summary>
[TestClass]
public sealed partial class ResourceTests
{
    private static readonly string[] UiFaces = ["Bold Italic", "Bold Normal", "Normal Italic", "Normal Normal", "SemiBold Italic", "SemiBold Normal"];
    private static readonly string[] Islands = ["schema-editor", "visual-editor"];


    /// <summary>
    /// Ce qui prend la couleur principale au premier plan sans être un texte à lire, nommé un par un : tout autre emploi fait
    /// échouer l'essai, même dans le même fichier.
    /// </summary>
    private static readonly string[] MainColorSigns =
    [
        // Le chevron d'un dossier du Carnet, une icône.
        "SheetsPage.xaml : FolderChevron",
        // « Rev », dans le nom de kyfRev : un logo, pas un texte (WCAG 1.4.3).
        "Logotype.cs : rev",
        "OpeningView.cs : rev",
        // La case cochée d'une tâche, une icône.
        "DocumentBuilder.cs : box",
        // Les îlots : une épingle, une flèche, une coche, le dessin d'une tuile.
        "CarteAccueil.svelte : .epingle",
        "ListeSchemas.svelte : .epingle",
        "EditeurTopologie.svelte : .detail-branchement .fleche",
        "MenuEquipement.svelte : .coche",
        "Plateau.svelte : .tuile svg.trait",
        // Sur le plan, des formes : le cadre d'une cible, le fond d'une pastille, le rond d'un numéro, le bout d'un fil.
        "Canevas.svelte : .equipement.cible .pave",
        "Canevas.svelte : .pastille-fond rect",
        "Canevas.svelte : .repere circle",
        "Canevas.svelte : .accroche-du-fil",
    ];

    private static readonly string[] CodeFaces = ["Normal Normal", "SemiBold Normal"];
    private static readonly string[] Licences = ["OFL-AtkinsonHyperlegibleNext.txt", "OFL-AtkinsonHyperlegibleMono.txt"];

    [STATestMethod]
    public void Every_key_named_by_the_styles_exists()
    {
        var resources = new DesignResources(ThemeKind.Light, reducedMotion: false).Dictionary;
        var xaml = Directory.GetFiles(Path.Combine(Repository.Root, "src", "KyfRev.DesignSystem", "Styles"), "*.xaml");
        Assert.HasCount(7, xaml);
        var keys = xaml.SelectMany(file => ResourceReference().Matches(File.ReadAllText(file)).Select(match => match.Groups["key"].Value)).ToHashSet(StringComparer.Ordinal);
        Assert.IsGreaterThan(40, keys.Count);
        var missing = keys.Where(key => !resources.Contains(key)).ToList();
        Assert.IsEmpty(missing, string.Join(", ", missing));
    }

    [STATestMethod]
    public void Each_role_has_a_color_and_a_frozen_brush()
    {
        var resources = new DesignResources(ThemeKind.Dark, reducedMotion: false).Dictionary;
        foreach (var role in Enum.GetValues<ColorRole>())
        {
            var brush = (SolidColorBrush)resources[DesignKeys.Brush(role)];
            Assert.IsTrue(brush.IsFrozen, role.ToString());
            Assert.AreEqual(ThemeColors.For(ThemeKind.Dark)[role].ToColor(), brush.Color, role.ToString());
            Assert.AreEqual(brush.Color, (Color)resources[DesignKeys.Color(role)]);
        }
        Assert.AreEqual(Typography.Body.Size, (double)resources[DesignKeys.FontSize(Typography.Body)]);
        Assert.AreEqual(Typography.Title.LineHeight, (double)resources[DesignKeys.LineHeight(Typography.Title)]);
        Assert.AreEqual(new CornerRadius(Radii.Card), (CornerRadius)resources[DesignKeys.CardRadius]);
        Assert.IsNotNull(resources[DesignKeys.Shadow(Elevation.Dialog)]);
        Assert.IsNull(resources[DesignKeys.Shadow(Elevation.Card)], "en thème sombre, une carte se détache par sa surface et son filet");
    }

    [STATestMethod]
    public void The_theme_changes_without_reloading_the_interface()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        var button = new Button { Content = "Valider", Style = (Style)design.Dictionary["Kyf.Button.Primary"] };
        var host = Host.Of(design, button);

        Assert.AreEqual(Palette.Forest[700].ToColor(), ((SolidColorBrush)button.Background).Color);
        design.Theme = ThemeKind.Dark;
        Assert.AreEqual(ThemeKind.Dark, design.Theme);
        Assert.AreEqual(Palette.Forest[300].ToColor(), ((SolidColorBrush)button.Background).Color);
        design.Theme = ThemeKind.HighContrast;
        Assert.AreEqual(SystemColors.HighlightColor, ((SolidColorBrush)button.Background).Color);
        Assert.IsNull(design.Dictionary[DesignKeys.Shadow(Elevation.Flyout)]);
        Assert.AreSame(design.Dictionary, host.Resources);
    }

    [STATestMethod]
    public void The_atkinson_fonts_ship_with_their_licence()
    {
        // Les ressources « pack://application » se lisent une fois WPF initialisé, comme dans l'application.
        RuntimeHelpers.RunClassConstructor(typeof(Application).TypeHandle);
        var resources = new DesignResources(ThemeKind.Light, reducedMotion: false).Dictionary;
        Assert.AreEqual(Typography.UiFamily, ((FontFamily)resources[DesignKeys.UiFont]).Source);
        Assert.AreEqual(Typography.CodeFamily, ((FontFamily)resources[DesignKeys.CodeFont]).Source);

        // Les obliques sont simulées par WPF : seuls comptent les fichiers livrés.
        static List<string> Faces(string family) =>
        [
            .. new FontFamily(Typography.FontsBase, $"./#{family}").GetTypefaces()
                .Where(typeface => typeface.Style != FontStyles.Oblique && typeface.TryGetGlyphTypeface(out _))
                .Select(typeface => $"{typeface.Weight} {typeface.Style}")
                .Order(StringComparer.Ordinal),
        ];
        CollectionAssert.AreEqual(UiFaces, Faces("Atkinson Hyperlegible Next"));
        CollectionAssert.AreEqual(CodeFaces, Faces("Atkinson Hyperlegible Mono"));
        foreach (var licence in Licences)
        {
            StringAssert.Contains(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fonts", licence)), "SIL Open Font License, Version 1.1", StringComparison.Ordinal);
        }
    }

    [STATestMethod]
    public void Reduced_motion_stops_every_animation()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        Assert.IsTrue((bool)design.Dictionary[DesignKeys.AnimationsEnabled]);
        Assert.AreEqual(new Duration(Motion.Normal), design.Dictionary[DesignKeys.NormalDuration]);

        design.ReducedMotion = true;

        Assert.IsTrue(design.ReducedMotion);
        Assert.IsFalse((bool)design.Dictionary[DesignKeys.AnimationsEnabled]);
        Assert.AreEqual(new Duration(TimeSpan.Zero), design.Dictionary[DesignKeys.FastDuration]);
        Assert.AreEqual(new Duration(TimeSpan.Zero), design.Dictionary[DesignKeys.NormalDuration]);
    }

    [STATestMethod]
    public void Larger_targets_replace_the_small_heights()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        Assert.IsFalse(design.LargerTargets);
        Assert.AreEqual(28.0, design.Dictionary[DesignKeys.CompactTarget]);
        Assert.AreEqual(30.0, design.Dictionary[DesignKeys.TabTarget]);

        design.LargerTargets = true;

        Assert.IsTrue(design.LargerTargets);
        Assert.AreEqual(40.0, design.Dictionary[DesignKeys.CompactTarget]);
        Assert.AreEqual(40.0, design.Dictionary[DesignKeys.TabTarget]);
    }

    /// <summary>
    /// Aucune couleur écrite en dur dans l'interface : les valeurs ne s'écrivent que dans
    /// <c>Tokens/Palette.cs</c>, et seul <c>Tokens/TokenColor.cs</c> fabrique une couleur WPF.
    /// </summary>
    [TestMethod]
    public void No_color_is_written_outside_the_tokens()
    {
        var src = Path.Combine(Repository.Root, "src");
        var files = Directory.GetDirectories(src)
            .Where(folder => Path.GetFileName(folder) is "KyfRev.DesignSystem" || Path.GetFileName(folder).StartsWith("KyfRev.Presentation", StringComparison.Ordinal) || Path.GetFileName(folder) is "KyfRev.App")
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories))
            .Where(file => file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".xaml", StringComparison.Ordinal))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(file => (Relative: Path.GetRelativePath(src, file).Replace('\\', '/'), Text: File.ReadAllText(file)))
            .ToList();
        Assert.IsGreaterThan(20, files.Count);
        var namedColors = typeof(Colors).GetProperties().Select(property => property.Name).Where(name => name != nameof(Colors.Transparent)).ToHashSet(StringComparer.Ordinal);
        foreach (var (relative, text) in files)
        {
            if (relative != "KyfRev.DesignSystem/Tokens/Palette.cs")
            {
                Assert.IsFalse(HexColor().IsMatch(text), $"Couleur écrite en dur dans {relative}");
            }
            if (relative != "KyfRev.DesignSystem/Tokens/TokenColor.cs")
            {
                Assert.IsFalse(MadeColor().IsMatch(text), $"Couleur fabriquée dans {relative}");
            }
            if (relative.EndsWith(".xaml", StringComparison.Ordinal))
            {
                var named = XamlValue().Matches(text).Select(match => match.Groups["value"].Value).Where(namedColors.Contains).ToList();
                Assert.IsEmpty(named, $"Couleur nommée dans {relative} : {string.Join(", ", named)}");
            }
        }
    }

    /// <summary>
    /// Un texte dans la couleur principale prend <c>Kyf.Brush.PrimaryText</c> (dans les îlots, <c>--principale-texte</c>) : en
    /// « Ardoise », la couleur principale ne se lit pas sur un bouton survolé. Seuls les icônes et les signes la prennent
    /// (<see cref="MainColorSigns"/>). L'essai lit les sources : il voit les styles, le code et les dessins qui nomment la couleur
    /// là où ils l'emploient, pas une couleur qui passerait par une constante.
    /// </summary>
    [TestMethod]
    public void No_text_takes_the_main_color_meant_for_lines_and_grounds()
    {
        var found = new List<string>();
        var sources = Islands.Select(tool => Path.Combine(Repository.Root, "tools", tool, "src"))
            .Prepend(Path.Combine(Repository.Root, "src"))
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) && !file.Contains($"{Path.DirectorySeparatorChar}Web{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
        foreach (var file in sources)
        {
            var name = Path.GetFileName(file);
            found.AddRange((Path.GetExtension(file) switch
            {
                ".xaml" => InXaml(File.ReadAllText(file)),
                ".cs" => PrimaryInCode().Matches(File.ReadAllText(file)).Select(match => match.Groups["target"] is { Success: true, Value: var target } ? target : match.Value),
                ".svelte" or ".css" => InStyles(File.ReadAllText(file)),
                ".ts" when !name.EndsWith(".test.ts", StringComparison.Ordinal) => PrimaryFill().Matches(File.ReadAllText(file)).Select(match => match.Value),
                _ => [],
            }).Select(place => $"{name} : {place}"));
        }
        var texts = found.Except(MainColorSigns).ToList();
        Assert.IsEmpty(texts, string.Join('\n', texts));
        // Une exception qui ne sert plus en couvrirait une autre, plus tard, sans qu'on le voie.
        var unused = MainColorSigns.Except(found).ToList();
        Assert.IsEmpty(unused, string.Join('\n', unused));
        Assert.HasCount(MainColorSigns.Length, found, "une exception vaut pour un seul endroit");

        static IEnumerable<string> InXaml(string text) =>
        [
            .. PrimaryElement().Matches(text)
                .Where(match => match.Groups["tag"].Value != "kyf:Icon" && !match.Value.Contains("Kyf.Font.Icons", StringComparison.Ordinal))
                .Select(match => $"<{match.Groups["tag"].Value}>"),
            // Par un style ou un déclencheur : le nom du style où il est écrit.
            .. PrimarySetter().Matches(text).Select(match => ResourceName().Matches(text[..match.Index]).LastOrDefault()?.Groups["key"].Value ?? "un style sans nom"),
        ];

        // La couleur d'un texte, et le remplissage d'un texte SVG : les formes remplies sont nommées dans les exceptions.
        static IEnumerable<string> InStyles(string text) =>
        [
            .. PrimaryRule().Matches(text).SelectMany(match => StyleComment().Replace(match.Groups["selector"].Value, string.Empty).Split(',', StringSplitOptions.TrimEntries)),
            .. PrimaryFill().Matches(text).Select(match => match.Value),
        ];
    }

    [TestMethod]
    public void The_design_system_depends_on_no_other_layer()
    {
        var ours = typeof(DesignResources).Assembly.GetReferencedAssemblies().Where(reference => reference.Name!.StartsWith("KyfRev.", StringComparison.Ordinal)).ToList();
        Assert.IsEmpty(ours, string.Join(", ", ours));
    }

    [GeneratedRegex(@"\{(?:Dynamic|Static)Resource (?<key>Kyf\.[A-Za-z.]+)\}")]
    private static partial Regex ResourceReference();

    [GeneratedRegex(@"<(?<tag>[\w:.]+)[^<>]*Foreground=""\{DynamicResource Kyf\.Brush\.Primary\}""[^<>]*>")]
    private static partial Regex PrimaryElement();

    [GeneratedRegex(@"Property=""(?:TextElement\.)?Foreground"" Value=""\{DynamicResource Kyf\.Brush\.Primary\}""")]
    private static partial Regex PrimarySetter();

    [GeneratedRegex(@"x:Key=""(?<key>[^""]+)""")]
    private static partial Regex ResourceName();

    /// <summary>Le premier plan d'un élément, en C# : par <c>SetResourceReference</c>, ou affecté.</summary>
    [GeneratedRegex(@"(?:(?<target>\w+)\.SetResourceReference\(\s*)?[\w.]*\bForeground(?:Property)?\b[^;{}]*?(?:""Kyf\.Brush\.Primary""|ColorRole\.Primary\b)")]
    private static partial Regex PrimaryInCode();

    [GeneratedRegex(@"(?<selector>[^{};]+)\{[^{}]*(?<![-\w])(?:color|fill):\s*var\(--principale\)")]
    private static partial Regex PrimaryRule();

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex StyleComment();

    /// <summary>Un remplissage écrit dans un dessin (<c>dessin.ts</c>) ou dans une balise : aucune forme ne s'y remplit ainsi, ce serait un texte.</summary>
    [GeneratedRegex(@"(?<![-\w])fill=""(?:\$\{PRINCIPALE\}|var\(--principale[,)])")]
    private static partial Regex PrimaryFill();

    [GeneratedRegex(@"#[0-9A-Fa-f]{6}(?:[0-9A-Fa-f]{2})?\b")]
    private static partial Regex HexColor();

    [GeneratedRegex(@"Color\.From(?:Rgb|Argb|ScRgb)|\bColors\.(?!Transparent)\w+|\bBrushes\.\w+")]
    private static partial Regex MadeColor();

    [GeneratedRegex(@"=""(?<value>[A-Za-z]+)""")]
    private static partial Regex XamlValue();
}
