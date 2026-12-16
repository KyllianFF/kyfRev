using KyfRev.DesignSystem.Tokens;

namespace KyfRev.DesignSystem.Tests;

/// <summary>
/// Les jetons : les couleurs validées de l'identité Veillée, contraste de chaque paire de rôles
/// employée dans chaque thème (WCAG 2.1), échelles régulières.
/// </summary>
[TestClass]
public sealed class TokenTests
{
    /// <summary>Chaque rôle en « Clair », puis en « Sombre », tels que validés : retoucher « Ardoise » n'y change rien.</summary>
    private const string LightAndDark = """
        Background #edefe9 #191714
        Surface #fafbf7 #24211c
        SurfaceAlt #e3e8e0 #2e2a24
        Divider #d3d9d0 #38332b
        Hairline #1a1d2822 #1aefe9dc
        ControlBorder #77837a #877e70
        Text #1d2822 #efe9dc
        TextSecondary #4f5c54 #b4ab9b
        Primary #2e6a4e #86c7a1
        PrimaryHover #234f3b #c1daca
        PrimaryPressed #2a3a30 #dde8df
        OnPrimary #ffffff #13201a
        PrimaryText #2e6a4e #86c7a1
        Link #2e6a4e #86c7a1
        Focus #2e6a4e #86c7a1
        MarkerSheet #2e6a4e #86c7a1
        MarkerPassage #93540f #eba458
        MarkerReminder #4f5c54 #b4ab9b
        PillSheetBackground #dde8df #2a3a30
        PillSheetText #234f3b #dde8df
        PillPassageBackground #f4e8d6 #3a2e1f
        PillPassageText #6b3d0c #f4e8d6
        PillReminderBackground #e3e8e0 #2e2a24
        PillReminderText #1d2822 #efe9dc
        Selection #c1daca #234f3b
        OnSelection #1d2822 #efe9dc
        Highlight #f0d3a8 #6b3d0c
        HighlightActive #eba458 #93540f
        OnHighlight #1d2822 #efe9dc
        NavigationActiveBackground #dde8df #2a3a30
        NavigationActiveText #1d2822 #efe9dc
        Critical #a33a2b #f0a090
        CriticalBackground #f8e4df #3b2420
        Warning #93540f #eba458
        WarningBackground #f4e8d6 #3a2e1f
        Success #2e6a4e #86c7a1
        SuccessBackground #dde8df #2a3a30
        Info #234f3b #dde8df
        InfoBackground #dde8df #2a3a30
        CodeKeyword #2e6a4e #86c7a1
        CodeString #6b3d0c #f0d3a8
        CodeNumber #1f5f99 #8fbce8
        CodeTitle #6a3f9e #c4a8ea
        Scrim #731d2822 #99000000
        TableSoberBand #edefe9 #191714
        TableForestHeader #2e6a4e #86c7a1
        TableForestHeaderText #ffffff #13201a
        TableForestBand #eef5ef #28322b
        TableForestLine #c1daca #3d5446
        TableAmberHeader #93540f #eba458
        TableAmberHeaderText #ffffff #1d1a14
        TableAmberBand #fbf3e6 #30291e
        TableAmberLine #f0d3a8 #5c4426
        TableSlateHeader #1f5f99 #8fbce8
        TableSlateHeaderText #ffffff #12202e
        TableSlateBand #ecf2f8 #232a31
        TableSlateLine #c9d8e8 #37495b
        TablePlumHeader #6a3f9e #c4a8ea
        TablePlumHeaderText #ffffff #1e1430
        TablePlumBand #f4eefa #2b2533
        TablePlumLine #ddd0ec #4a3d5c
        TableInkHeader #1d2822 #efe9dc
        TableInkHeaderText #ffffff #191714
        TableInkBand #e3e8e0 #2e2a24
        TableInkLine #1d2822 #efe9dc
        """;

    [TestMethod]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    [DataRow(ThemeKind.Slate)]
    public void Any_chosen_color_becomes_readable_on_the_ground_of_the_theme(ThemeKind theme)
    {
        var ground = ThemeColors.For(theme)[ColorRole.Background];
        var extremes = new[] { "#000000", "#ffffff", "#ffff00", "#0000ff", "#ff0000", "#00ff00", "#00ffff", "#ff00ff", "#808080" };
        foreach (var color in Palette.TextColors.Select(choice => choice.Color).Concat(extremes.Select(TokenColor.FromHex)))
        {
            Assert.IsGreaterThanOrEqualTo(4.5, color.ReadableOn(ground).ContrastWith(ground), color.ToString());
        }
    }

    [TestMethod]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    [DataRow(ThemeKind.Slate)]
    public void Text_stays_readable_on_what_marks_a_difference(ThemeKind theme)
    {
        var colors = ThemeColors.For(theme);

        Assert.IsGreaterThanOrEqualTo(4.5, colors[ColorRole.Text].ContrastWith(colors[ColorRole.CriticalBackground]));
        Assert.IsGreaterThanOrEqualTo(4.5, colors[ColorRole.Text].ContrastWith(colors[ColorRole.SuccessBackground]));
        Assert.IsGreaterThanOrEqualTo(4.5, colors[ColorRole.Text].ContrastWith(colors[ColorRole.PillSheetBackground]), "le bloc lu à voix haute");
    }

    [TestMethod]
    public void A_color_that_is_already_readable_stays_the_same()
    {
        var dark = ThemeColors.For(ThemeKind.Dark)[ColorRole.Background];
        var pale = TokenColor.FromHex("#a0d0ff");

        var result = pale.ReadableOn(dark);

        Assert.IsLessThanOrEqualTo(1, Math.Abs(pale.R - result.R));
        Assert.IsLessThanOrEqualTo(1, Math.Abs(pale.G - result.G));
        Assert.IsLessThanOrEqualTo(1, Math.Abs(pale.B - result.B));
    }

    [TestMethod]
    public void The_proposed_text_colors_remain_distinct_in_each_theme()
    {
        foreach (var theme in new[] { ThemeKind.Light, ThemeKind.Dark, ThemeKind.Slate })
        {
            var ground = ThemeColors.For(theme)[ColorRole.Background];
            var shown = Palette.TextColors.Select(choice => choice.Color.ReadableOn(ground)).ToList();
            foreach (var (first, second) in shown.SelectMany((color, rank) => shown.Skip(rank + 1).Select(other => (color, other))))
            {
                var distance = Math.Abs(first.R - second.R) + Math.Abs(first.G - second.G) + Math.Abs(first.B - second.B);
                Assert.IsGreaterThan(30, distance, $"{first} et {second} se confondent.");
            }
        }
    }

    [TestMethod]
    public void The_validated_veillee_colors_keep_their_place()
    {
        Assert.AreEqual("#2e6a4e", Palette.Forest[700].ToString());
        Assert.AreEqual("#86c7a1", Palette.Forest[300].ToString());
        Assert.AreEqual("#93540f", Palette.Amber[700].ToString());
        Assert.AreEqual("#eba458", Palette.Amber[300].ToString());
        Assert.AreEqual("#edefe9", Palette.Light.Background.ToString());
        Assert.AreEqual("#191714", Palette.Dark.Background.ToString());
        Assert.AreEqual(Palette.Forest[700], ThemeColors.For(ThemeKind.Light)[ColorRole.Primary]);
        Assert.AreEqual(Palette.Forest[300], ThemeColors.For(ThemeKind.Dark)[ColorRole.Primary]);
    }

    [TestMethod]
    public void Each_ramp_goes_from_light_to_dark()
    {
        foreach (var ramp in new[] { Palette.Forest, Palette.Amber })
        {
            var luminances = ColorRamp.Shades.Select(shade => ramp[shade].RelativeLuminance).ToList();
            CollectionAssert.AreEqual(luminances.OrderDescending().ToList(), luminances, ramp.Name);
        }
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Palette.Forest[650]);
    }

    [TestMethod]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    [DataRow(ThemeKind.Slate)]
    public void Every_pair_of_roles_reaches_its_contrast(ThemeKind theme)
    {
        var colors = ThemeColors.For(theme);
        CollectionAssert.AreEquivalent(Enum.GetValues<ColorRole>(), colors.Keys.ToList());
        var failures = ContrastRequirements.All.Concat(ContrastRequirements.OwnThemes)
            .Select(pair => (pair, ratio: colors[pair.Foreground].ContrastWith(colors[pair.Background])))
            .Where(check => check.ratio < check.pair.Minimum)
            .Select(check => $"{check.pair.Foreground} sur {check.pair.Background} : {check.ratio:0.00} < {check.pair.Minimum}")
            .ToList();
        Assert.IsEmpty(failures, string.Join('\n', failures));
    }

    [TestMethod]
    public void The_light_and_dark_themes_keep_every_color()
    {
        var (light, dark) = (ThemeColors.For(ThemeKind.Light), ThemeColors.For(ThemeKind.Dark));
        var written = Enum.GetValues<ColorRole>().Select(role => $"{role} {light[role]} {dark[role]}");
        Assert.AreEqual(LightAndDark.ReplaceLineEndings("\n"), string.Join('\n', written));
    }

    [TestMethod]
    public void A_text_in_the_main_color_is_the_main_color_but_in_slate_where_it_gets_lighter()
    {
        foreach (var theme in new[] { ThemeKind.Light, ThemeKind.Dark })
        {
            Assert.AreEqual(ThemeColors.For(theme)[ColorRole.Primary], ThemeColors.For(theme)[ColorRole.PrimaryText], theme.ToString());
        }
        Assert.AreEqual(ThemeColors.HighContrast(ColorRole.Primary), ThemeColors.HighContrast(ColorRole.PrimaryText), "en contraste élevé aussi : la mise en évidence, pas la couleur des liens");
        var slate = ThemeColors.For(ThemeKind.Slate);
        Assert.AreEqual(Palette.Sapphire[200], slate[ColorRole.PrimaryText]);
        Assert.AreEqual(Palette.Sapphire[300], slate[ColorRole.Primary], "les traits et les fonds ne changent pas");
        // Un bouton discret enfoncé a le fond des séparateurs.
        Assert.IsGreaterThanOrEqualTo(ContrastRequirements.Text, slate[ColorRole.PrimaryText].ContrastWith(slate[ColorRole.Divider]));
    }

    [TestMethod]
    public void In_slate_the_ink_table_takes_the_neutrals_and_the_numbers_leave_the_blue_of_the_keywords()
    {
        var slate = ThemeColors.For(ThemeKind.Slate);
        Assert.AreEqual(slate[ColorRole.Text], slate[ColorRole.TableInkHeader]);
        Assert.AreEqual(slate[ColorRole.Background], slate[ColorRole.TableInkHeaderText]);
        Assert.AreEqual(slate[ColorRole.SurfaceAlt], slate[ColorRole.TableInkBand]);
        Assert.AreEqual(slate[ColorRole.Text], slate[ColorRole.TableInkLine]);
        Assert.AreEqual(ThemeColors.For(ThemeKind.Dark)[ColorRole.TableForestHeader], slate[ColorRole.TableForestHeader], "les autres tableaux gardent leurs couleurs du sombre");

        ColorRole[] code = [ColorRole.CodeKeyword, ColorRole.CodeString, ColorRole.CodeNumber, ColorRole.CodeTitle];
        foreach (var (first, second) in code.SelectMany((role, rank) => code.Skip(rank + 1).Select(other => (role, other))))
        {
            var (a, b) = (slate[first], slate[second]);
            Assert.IsGreaterThan(100, Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B), $"{first} et {second} se confondent.");
        }
    }

    [TestMethod]
    public void Every_role_but_the_decorative_ones_is_checked()
    {
        var checkedRoles = ContrastRequirements.All.SelectMany(pair => new[] { pair.Foreground, pair.Background }).ToHashSet();
        var exempt = Enum.GetValues<ColorRole>().Where(role => !checkedRoles.Contains(role)).ToList();
        CollectionAssert.AreEquivalent(ContrastRequirements.Decorative.ToList(), exempt);
        Assert.HasCount(ContrastRequirements.All.Length, ContrastRequirements.All.Distinct());
    }

    [TestMethod]
    public void Control_borders_stay_visible_and_dividers_stay_discreet()
    {
        var light = ThemeColors.For(ThemeKind.Light);
        Assert.IsLessThan(1.5, light[ColorRole.Divider].ContrastWith(light[ColorRole.Surface]));
        Assert.IsGreaterThanOrEqualTo(3.0, light[ColorRole.ControlBorder].ContrastWith(light[ColorRole.SurfaceAlt]));
        Assert.AreEqual(6.39, Math.Round(Palette.Forest[700].ContrastWith(light[ColorRole.OnPrimary]), 2));
    }

    [TestMethod]
    public void The_high_contrast_of_kyfrev_reads_at_seven_to_one_in_light_and_dark()
    {
        foreach (var set in new[] { Palette.HighContrastLight, Palette.HighContrastDark })
        {
            Assert.IsGreaterThanOrEqualTo(7.0, set.WindowText.ContrastWith(set.Window));
            Assert.IsGreaterThanOrEqualTo(7.0, set.HighlightText.ContrastWith(set.Highlight));
            Assert.IsGreaterThanOrEqualTo(7.0, set.HotTrack.ContrastWith(set.Window));
            Assert.IsGreaterThanOrEqualTo(7.0, set.Highlight.ContrastWith(set.Window));
            foreach (var color in Enum.GetValues<SystemColor>())
            {
                Assert.AreEqual(set[color].ToColor(), ThemeColors.Current(color, set == Palette.HighContrastLight ? HighContrastPalette.Light : HighContrastPalette.Dark));
            }
        }
        Assert.IsLessThan(0.1, Palette.HighContrastDark.Window.RelativeLuminance);
        Assert.IsGreaterThan(0.9, Palette.HighContrastLight.Window.RelativeLuminance);
        Assert.AreEqual(ThemeColors.Current(SystemColor.HotTrack), ThemeColors.Current(SystemColor.HotTrack, HighContrastPalette.Windows));

        // Changée en contraste élevé, la palette s'applique tout de suite ; hors contraste, elle attend.
        var design = new DesignResources(ThemeKind.Dark, reducedMotion: false);
        design.HighContrastPalette = HighContrastPalette.Light;
        Assert.IsTrue(design.IsDark, "le thème sombre reste sombre");
        design.Theme = ThemeKind.HighContrast;
        Assert.IsFalse(design.IsDark);
        design.HighContrastPalette = HighContrastPalette.Dark;
        Assert.IsTrue(design.IsDark);
        design.HighContrastPalette = HighContrastPalette.Dark;
        Assert.AreEqual(HighContrastPalette.Dark, design.HighContrastPalette);
    }

    [TestMethod]
    public void High_contrast_uses_only_the_pairs_windows_guarantees()
    {
        (SystemColor, SystemColor)[] guaranteed =
        [
            (SystemColor.WindowText, SystemColor.Window),
            (SystemColor.HighlightText, SystemColor.Highlight),
            (SystemColor.HotTrack, SystemColor.Window),
            (SystemColor.Highlight, SystemColor.Window),
        ];
        foreach (var pair in ContrastRequirements.All)
        {
            var used = (ThemeColors.HighContrast(pair.Foreground), ThemeColors.HighContrast(pair.Background));
            CollectionAssert.Contains(guaranteed, used, $"{pair.Foreground} sur {pair.Background}");
        }
        Assert.ThrowsExactly<ArgumentException>(() => ThemeColors.For(ThemeKind.HighContrast));
        foreach (var color in Enum.GetValues<SystemColor>())
        {
            Assert.AreEqual(byte.MaxValue, ThemeColors.Current(color).A, color.ToString());
        }
    }

    [TestMethod]
    public void Colors_are_written_and_compared_as_in_wcag()
    {
        Assert.AreEqual(new TokenColor(255, 0x7f, 0x4e, 0xa8), TokenColor.FromHex("#7f4ea8"));
        Assert.AreEqual(new TokenColor(0x73, 0x22, 0x1d, 0x2e), TokenColor.FromHex("#73221d2e"));
        Assert.AreEqual("#73221d2e", TokenColor.FromHex("#73221d2e").ToString());
        Assert.AreEqual(21.0, TokenColor.FromHex("#000000").ContrastWith(TokenColor.FromHex("#ffffff")), 1e-9);
        Assert.AreEqual(1.0, Palette.Forest[700].ContrastWith(Palette.Forest[700]), 1e-9);
        Assert.AreEqual(System.Windows.Media.Color.FromArgb(0x73, 0x22, 0x1d, 0x2e), TokenColor.FromHex("#73221d2e").ToColor());
        foreach (var wrong in new[] { "7f4ea8", "#7f4ea", "#7f4ea8z", "#gggggg", "" })
        {
            Assert.ThrowsExactly<FormatException>(() => TokenColor.FromHex(wrong), wrong);
        }
        Assert.ThrowsExactly<ArgumentNullException>(() => TokenColor.FromHex(null!));
        Assert.ThrowsExactly<InvalidOperationException>(() => Palette.Light.Scrim.ContrastWith(Palette.Light.Surface));
    }

    [TestMethod]
    public void Scales_are_regular()
    {
        Assert.IsTrue(Spacing.Scale.All(space => space % Spacing.Unit == 0));
        Assert.IsTrue(Typography.Ramp.All(style => style.LineHeight % Spacing.Unit == 0 && style.LineHeight > style.Size));
        CollectionAssert.AreEqual(Typography.Ramp.Select(style => style.Size).Order().ToList(), Typography.Ramp.Select(style => style.Size).ToList());
        Assert.HasCount(Typography.Ramp.Length, Typography.Ramp.Select(style => style.Name).Distinct());
        Assert.IsTrue(new[] { Radii.Control, Radii.Card, Radii.Dialog }.All(radius => radius % Spacing.Unit == 0));
        Assert.AreEqual(System.Windows.FontWeights.SemiBold, Typography.Title.Weight);
        Assert.AreEqual(System.Windows.FontWeights.Normal, Typography.Body.Weight);
        CollectionAssert.AreEqual(new double[] { 17, 19, 21 }, Typography.ReadingSizes.ToList());
        Assert.IsGreaterThan(Elevation.Flyout.BlurRadius, Elevation.Dialog.BlurRadius);
    }

    [TestMethod]
    public void Animations_last_260_ms_at_most_and_none_when_reduced()
    {
        Assert.IsLessThanOrEqualTo(TimeSpan.FromMilliseconds(260), Motion.Normal);
        Assert.IsLessThan(Motion.Normal, Motion.Fast);
        // Une exception, voulue : la page qui arrive a la durée des pages de Windows. Sa courbe fait presque tout le chemin dans
        // le premier tiers ; le reste n'est que la page qui se pose.
        Assert.AreEqual(TimeSpan.FromMilliseconds(300), Motion.Page);
        Assert.AreEqual(TimeSpan.Zero, Motion.Effective(Motion.Normal, reducedMotion: true));
        Assert.AreEqual(Motion.Fast, Motion.Effective(Motion.Fast, reducedMotion: false));
        Assert.AreEqual(!System.Windows.SystemParameters.ClientAreaAnimation, Motion.SystemPrefersReducedMotion);
    }
}
