using System.Collections.Frozen;
using System.Windows;
using System.Windows.Media;

namespace KyfRev.DesignSystem.Tokens;

/// <summary>Les thèmes de kyfRev.</summary>
public enum ThemeKind
{
    /// <summary>Thème clair.</summary>
    Light,

    /// <summary>Thème sombre.</summary>
    Dark,

    /// <summary>Contraste élevé de Windows : les couleurs choisies par l'utilisateur dans Windows.</summary>
    HighContrast,

    /// <summary>Thème sombre « Ardoise » : un sombre neutre, le saphir pour ce qui est choisi (planche 53A).</summary>
    Slate,
}

/// <summary>
/// Couleurs de Windows reprises en contraste élevé. Windows garantit le contraste de leurs paires
/// (texte sur fenêtre, texte mis en évidence sur mise en évidence, lien sur fenêtre).
/// </summary>
public enum SystemColor
{
    /// <summary>Fond de fenêtre.</summary>
    Window,

    /// <summary>Texte de fenêtre.</summary>
    WindowText,

    /// <summary>Fond mis en évidence (sélection, élément actif).</summary>
    Highlight,

    /// <summary>Texte mis en évidence.</summary>
    HighlightText,

    /// <summary>Lien.</summary>
    HotTrack,
}

/// <summary>D'où le contraste élevé prend ses couleurs.</summary>
public enum HighContrastPalette
{
    /// <summary>Celles que l'utilisateur a choisies dans Windows, qui est en contraste élevé.</summary>
    Windows,

    /// <summary>Celles de kyfRev, claires : le contraste est forcé dans kyfRev, avec le thème clair.</summary>
    Light,

    /// <summary>Celles de kyfRev, sombres : le contraste est forcé dans kyfRev, avec le thème sombre.</summary>
    Dark,
}

/// <summary>Les cinq couleurs d'un contraste élevé, celles que Windows y donne.</summary>
/// <param name="Window">Fond de fenêtre.</param>
/// <param name="WindowText">Texte de fenêtre.</param>
/// <param name="Highlight">Fond mis en évidence.</param>
/// <param name="HighlightText">Texte mis en évidence.</param>
/// <param name="HotTrack">Lien.</param>
public sealed record HighContrastSet(TokenColor Window, TokenColor WindowText, TokenColor Highlight, TokenColor HighlightText, TokenColor HotTrack)
{
    /// <summary>La couleur de ce rôle de Windows.</summary>
    public TokenColor this[SystemColor color] => color switch
    {
        SystemColor.Window => Window,
        SystemColor.WindowText => WindowText,
        SystemColor.Highlight => Highlight,
        SystemColor.HighlightText => HighlightText,
        _ => HotTrack,
    };
}

/// <summary>La couleur de chaque rôle, selon le thème.</summary>
public static class ThemeColors
{
    private static readonly FrozenDictionary<ColorRole, TokenColor> LightColors = Build(ThemeKind.Light, Palette.Light, Palette.Forest);
    private static readonly FrozenDictionary<ColorRole, TokenColor> DarkColors = Build(ThemeKind.Dark, Palette.Dark, Palette.Forest);

    // « Ardoise » : le saphir à la place du vert forêt. En texte (liens, boutons discrets, mots-clés du code), il prend sa nuance 200 :
    // la 300, la couleur principale, ne tient pas 4,5:1 sur le fond secondaire.
    private static readonly FrozenDictionary<ColorRole, TokenColor> SlateColors = Build(ThemeKind.Slate, Palette.Slate, Palette.Sapphire, darkTextShade: 200);

    /// <summary>
    /// Couleurs système du contraste élevé, par rôle : le texte et les fonds suivent la fenêtre,
    /// ce qui est actif suit la mise en évidence, les liens leur couleur propre. Les couleurs
    /// fonctionnelles s'effacent : l'icône et le libellé suffisent.
    /// </summary>
    private static readonly FrozenDictionary<ColorRole, SystemColor> HighContrastColors = new Dictionary<ColorRole, SystemColor>
    {
        [ColorRole.Background] = SystemColor.Window,
        [ColorRole.Surface] = SystemColor.Window,
        [ColorRole.SurfaceAlt] = SystemColor.Window,
        [ColorRole.Divider] = SystemColor.WindowText,
        [ColorRole.Hairline] = SystemColor.WindowText,
        [ColorRole.ControlBorder] = SystemColor.WindowText,
        [ColorRole.Text] = SystemColor.WindowText,
        [ColorRole.TextSecondary] = SystemColor.WindowText,
        [ColorRole.Primary] = SystemColor.Highlight,
        [ColorRole.PrimaryHover] = SystemColor.Highlight,
        [ColorRole.PrimaryPressed] = SystemColor.Highlight,
        [ColorRole.OnPrimary] = SystemColor.HighlightText,
        [ColorRole.PrimaryText] = SystemColor.Highlight,
        [ColorRole.Link] = SystemColor.HotTrack,
        [ColorRole.Focus] = SystemColor.WindowText,
        [ColorRole.MarkerSheet] = SystemColor.WindowText,
        [ColorRole.MarkerPassage] = SystemColor.WindowText,
        [ColorRole.MarkerReminder] = SystemColor.WindowText,
        [ColorRole.PillSheetBackground] = SystemColor.Window,
        [ColorRole.PillSheetText] = SystemColor.WindowText,
        [ColorRole.PillPassageBackground] = SystemColor.Window,
        [ColorRole.PillPassageText] = SystemColor.WindowText,
        [ColorRole.PillReminderBackground] = SystemColor.Window,
        [ColorRole.PillReminderText] = SystemColor.WindowText,
        [ColorRole.Selection] = SystemColor.Highlight,
        [ColorRole.OnSelection] = SystemColor.HighlightText,
        [ColorRole.Highlight] = SystemColor.Highlight,
        [ColorRole.HighlightActive] = SystemColor.Highlight,
        [ColorRole.OnHighlight] = SystemColor.HighlightText,
        [ColorRole.NavigationActiveBackground] = SystemColor.Highlight,
        [ColorRole.NavigationActiveText] = SystemColor.HighlightText,
        [ColorRole.Critical] = SystemColor.WindowText,
        [ColorRole.CriticalBackground] = SystemColor.Window,
        [ColorRole.Warning] = SystemColor.WindowText,
        [ColorRole.WarningBackground] = SystemColor.Window,
        [ColorRole.Success] = SystemColor.WindowText,
        [ColorRole.SuccessBackground] = SystemColor.Window,
        [ColorRole.Info] = SystemColor.WindowText,
        [ColorRole.CodeKeyword] = SystemColor.WindowText,
        [ColorRole.CodeString] = SystemColor.WindowText,
        [ColorRole.CodeNumber] = SystemColor.WindowText,
        [ColorRole.CodeTitle] = SystemColor.WindowText,
        [ColorRole.InfoBackground] = SystemColor.Window,
        [ColorRole.Scrim] = SystemColor.Window,
        [ColorRole.TableSoberBand] = SystemColor.Window,
        [ColorRole.TableForestHeader] = SystemColor.Window,
        [ColorRole.TableForestHeaderText] = SystemColor.WindowText,
        [ColorRole.TableForestBand] = SystemColor.Window,
        [ColorRole.TableForestLine] = SystemColor.WindowText,
        [ColorRole.TableAmberHeader] = SystemColor.Window,
        [ColorRole.TableAmberHeaderText] = SystemColor.WindowText,
        [ColorRole.TableAmberBand] = SystemColor.Window,
        [ColorRole.TableAmberLine] = SystemColor.WindowText,
        [ColorRole.TableSlateHeader] = SystemColor.Window,
        [ColorRole.TableSlateHeaderText] = SystemColor.WindowText,
        [ColorRole.TableSlateBand] = SystemColor.Window,
        [ColorRole.TableSlateLine] = SystemColor.WindowText,
        [ColorRole.TablePlumHeader] = SystemColor.Window,
        [ColorRole.TablePlumHeaderText] = SystemColor.WindowText,
        [ColorRole.TablePlumBand] = SystemColor.Window,
        [ColorRole.TablePlumLine] = SystemColor.WindowText,
        [ColorRole.TableInkHeader] = SystemColor.Window,
        [ColorRole.TableInkHeaderText] = SystemColor.WindowText,
        [ColorRole.TableInkBand] = SystemColor.Window,
        [ColorRole.TableInkLine] = SystemColor.WindowText,
    }.ToFrozenDictionary();

    /// <summary>Les couleurs du thème clair, sombre ou ardoise.</summary>
    /// <exception cref="ArgumentException">Le contraste élevé n'a pas de couleurs fixes : voir <see cref="HighContrast"/>.</exception>
    public static IReadOnlyDictionary<ColorRole, TokenColor> For(ThemeKind theme) => theme switch
    {
        ThemeKind.Light => LightColors,
        ThemeKind.Dark => DarkColors,
        ThemeKind.Slate => SlateColors,
        _ => throw new ArgumentException("Le contraste élevé prend les couleurs de Windows.", nameof(theme)),
    };

    /// <summary>Couleur système de Windows employée pour <paramref name="role"/> en contraste élevé.</summary>
    public static SystemColor HighContrast(ColorRole role) => HighContrastColors[role];

    private static FrozenDictionary<ColorRole, TokenColor> Build(ThemeKind theme, ThemeNeutrals neutrals, ColorRamp accent, int darkTextShade = 300)
    {
        var light = theme == ThemeKind.Light;
        // « forest » est l'accent du thème : le vert forêt, ou le saphir de l'ardoise.
        var (forest, amber) = (accent, Palette.Amber);
        // Thème clair : la nuance 700 pour ce qui se détache sur fond clair, les nuances 100 en
        // fond de pastille ; thème sombre : les nuances claires sur fond sombre, et l'inverse.
        int Pick(int lightShade, int darkShade) => light ? lightShade : darkShade;
        var colors = new Dictionary<ColorRole, TokenColor>
        {
            [ColorRole.Background] = neutrals.Background,
            [ColorRole.Surface] = neutrals.Surface,
            [ColorRole.SurfaceAlt] = neutrals.SurfaceAlt,
            [ColorRole.Divider] = neutrals.Divider,
            [ColorRole.Hairline] = neutrals.Hairline,
            [ColorRole.ControlBorder] = neutrals.ControlBorder,
            [ColorRole.Text] = neutrals.Text,
            [ColorRole.TextSecondary] = neutrals.TextSecondary,
            [ColorRole.Primary] = forest[Pick(700, 300)],
            [ColorRole.PrimaryHover] = forest[Pick(800, 200)],
            [ColorRole.PrimaryPressed] = forest[Pick(900, 100)],
            [ColorRole.OnPrimary] = neutrals.OnPrimary,
            [ColorRole.PrimaryText] = forest[Pick(700, darkTextShade)],
            [ColorRole.Link] = forest[Pick(700, darkTextShade)],
            [ColorRole.Focus] = forest[Pick(700, 300)],
            [ColorRole.MarkerSheet] = forest[Pick(700, 300)],
            [ColorRole.MarkerPassage] = amber[Pick(700, 300)],
            [ColorRole.MarkerReminder] = neutrals.TextSecondary,
            [ColorRole.PillSheetBackground] = forest[Pick(100, 900)],
            [ColorRole.PillSheetText] = forest[Pick(800, 100)],
            [ColorRole.PillPassageBackground] = amber[Pick(100, 900)],
            [ColorRole.PillPassageText] = amber[Pick(800, 100)],
            [ColorRole.PillReminderBackground] = neutrals.SurfaceAlt,
            [ColorRole.PillReminderText] = neutrals.Text,
            [ColorRole.Selection] = forest[Pick(200, 800)],
            [ColorRole.OnSelection] = neutrals.Text,
            [ColorRole.Highlight] = amber[Pick(200, 800)],
            [ColorRole.HighlightActive] = amber[Pick(300, 700)],
            [ColorRole.OnHighlight] = neutrals.Text,
            [ColorRole.NavigationActiveBackground] = forest[Pick(100, 900)],
            [ColorRole.NavigationActiveText] = neutrals.Text,
            [ColorRole.Critical] = neutrals.Critical,
            [ColorRole.CriticalBackground] = neutrals.CriticalBackground,
            [ColorRole.Warning] = neutrals.Warning,
            [ColorRole.WarningBackground] = neutrals.WarningBackground,
            [ColorRole.Success] = neutrals.Success,
            [ColorRole.SuccessBackground] = neutrals.SuccessBackground,
            [ColorRole.Info] = forest[Pick(800, 100)],
            [ColorRole.InfoBackground] = forest[Pick(100, 900)],
            [ColorRole.CodeKeyword] = forest[Pick(700, darkTextShade)],
            [ColorRole.CodeString] = amber[Pick(800, 200)],
            [ColorRole.CodeNumber] = theme switch
            {
                ThemeKind.Light => Palette.CodeNumberLight,
                ThemeKind.Slate => Palette.CodeNumberSlate,
                _ => Palette.CodeNumberDark,
            },
            [ColorRole.CodeTitle] = light ? Palette.CodeTitleLight : Palette.CodeTitleDark,
            [ColorRole.Scrim] = neutrals.Scrim,
            [ColorRole.TableSoberBand] = neutrals.Background,
        };
        foreach (var table in Palette.TableThemes)
        {
            var shades = theme switch
            {
                ThemeKind.Light => table.Light,
                ThemeKind.Slate => table.Slate ?? table.Dark,
                _ => table.Dark,
            };
            colors[Enum.Parse<ColorRole>($"Table{table.Name}Header")] = shades.Header;
            colors[Enum.Parse<ColorRole>($"Table{table.Name}HeaderText")] = shades.HeaderText;
            colors[Enum.Parse<ColorRole>($"Table{table.Name}Band")] = shades.Band;
            colors[Enum.Parse<ColorRole>($"Table{table.Name}Line")] = shades.Line;
        }
        return colors.ToFrozenDictionary();
    }

    /// <summary>Couleur de <paramref name="color"/> en contraste élevé : celle de Windows, ou celle de kyfRev, claire ou sombre.</summary>
    public static Color Current(SystemColor color, HighContrastPalette palette) => palette switch
    {
        HighContrastPalette.Light => Palette.HighContrastLight[color].ToColor(),
        HighContrastPalette.Dark => Palette.HighContrastDark[color].ToColor(),
        _ => Current(color),
    };

    /// <summary>Couleur actuelle de Windows pour <paramref name="color"/>.</summary>
    public static Color Current(SystemColor color) => color switch
    {
        SystemColor.Window => SystemColors.WindowColor,
        SystemColor.WindowText => SystemColors.WindowTextColor,
        SystemColor.Highlight => SystemColors.HighlightColor,
        SystemColor.HighlightText => SystemColors.HighlightTextColor,
        _ => SystemColors.HotTrackColor,
    };
}
