using System.Collections.Immutable;

namespace KyfRev.DesignSystem.Tokens;

/// <summary>Une couleur et son nom, pour la choisir.</summary>
/// <param name="Name">Son nom.</param>
/// <param name="Color">La couleur.</param>
public sealed record NamedColor(string Name, TokenColor Color);

/// <summary>
/// Toutes les couleurs de kyfRev, et le seul endroit où elles s'écrivent : l'identité « Veillée »,
/// choisie en novembre 2026. Deux gammes, le vert forêt (l'action, ce qui est fait) et l'ambre
/// (le retard, les passages surlignés), puis les neutres de chaque thème : « Jour », clair et
/// teinté de sauge, et « Veillée », sombre et chaud. Les composants n'emploient que des rôles
/// (<see cref="ColorRole"/>), jamais ces valeurs.
/// </summary>
public static class Palette
{
    /// <summary>
    /// Le papier à l'impression : blanc, quel que soit le thème. On n'imprime pas un fond teinté ; l'aperçu de la fenêtre
    /// « Imprimer » montre ce même blanc.
    /// </summary>
    public static TokenColor PrintPaper { get; } = TokenColor.FromHex("#ffffff");

    /// <summary>L'encre d'une impression en noir et blanc : du noir, sans teinte, quel que soit le thème.</summary>
    public static TokenColor PrintInk { get; } = TokenColor.FromHex("#000000");

    /// <summary>Vert forêt : la couleur principale (700 en thème clair, 300 en thème sombre).</summary>
    public static ColorRamp Forest { get; } = new(
        "forêt", "#f1f6f1", "#dde8df", "#c1daca", "#86c7a1", "#5eaa80", "#418c64", "#357a57", "#2e6a4e", "#234f3b", "#2a3a30");

    /// <summary>
    /// Saphir : l'accent du thème « Ardoise » (planche 53A). Sa nuance 300, #3b82f6, est la couleur principale ; les
    /// nuances claires servent au survol et au texte, les foncées aux fonds de ce qui est choisi.
    /// </summary>
    public static ColorRamp Sapphire { get; } = new(
        "saphir", "#eff6ff", "#93c5fd", "#60a5fa", "#3b82f6", "#2f6fe0", "#2a5fc4", "#234f9f", "#1f3f7a", "#1d3359", "#1b2a47");

    /// <summary>Ambre : le retard, l'avertissement et les passages surlignés.</summary>
    public static ColorRamp Amber { get; } = new(
        "ambre", "#fbf5ec", "#f4e8d6", "#f0d3a8", "#eba458", "#d88a33", "#b9701c", "#a36114", "#93540f", "#6b3d0c", "#3a2e1f");

    /// <summary>
    /// Les couleurs proposées pour le texte des fiches : des teintes franches, de clarté moyenne. Le texte les prend
    /// par <see cref="TokenColor.ReadableOn"/>, qui en fait une couleur lisible sur le fond du thème.
    /// </summary>
    public static ImmutableArray<NamedColor> TextColors { get; } =
    [
        new("Rouge", TokenColor.FromHex("#d0021b")),
        new("Orange", TokenColor.FromHex("#b85c00")),
        new("Or", TokenColor.FromHex("#8a7300")),
        new("Vert", TokenColor.FromHex("#2e7d32")),
        new("Émeraude", TokenColor.FromHex("#00796b")),
        new("Cyan", TokenColor.FromHex("#00708c")),
        new("Bleu", TokenColor.FromHex("#1565c0")),
        new("Indigo", TokenColor.FromHex("#4338ca")),
        new("Violet", TokenColor.FromHex("#7b1fa2")),
        new("Rose", TokenColor.FromHex("#c2185b")),
        new("Brun", TokenColor.FromHex("#6d4c41")),
        new("Gris", TokenColor.FromHex("#616161")),
    ];

    /// <summary>
    /// Le contraste élevé clair, quand kyfRev le force sans que Windows l'active : noir sur blanc, ce qui est actif en vert
    /// forêt très sombre, les liens en bleu nuit. Chaque paire dépasse 7:1 (WCAG AAA).
    /// </summary>
    public static HighContrastSet HighContrastLight { get; } = new(
        Window: TokenColor.FromHex("#ffffff"),
        WindowText: TokenColor.FromHex("#000000"),
        Highlight: TokenColor.FromHex("#14402b"),
        HighlightText: TokenColor.FromHex("#ffffff"),
        HotTrack: TokenColor.FromHex("#0b3d91"));

    /// <summary>
    /// Le contraste élevé sombre, quand kyfRev le force avec le thème sombre : blanc sur noir, ce qui est actif en vert menthe,
    /// les liens en jaune, comme les thèmes de contraste de Windows. Chaque paire dépasse 7:1 (WCAG AAA).
    /// </summary>
    public static HighContrastSet HighContrastDark { get; } = new(
        Window: TokenColor.FromHex("#000000"),
        WindowText: TokenColor.FromHex("#ffffff"),
        Highlight: TokenColor.FromHex("#9ef0c0"),
        HighlightText: TokenColor.FromHex("#000000"),
        HotTrack: TokenColor.FromHex("#ffe066"));

    /// <summary>Couleur des ombres portées, dans les deux thèmes (leur opacité vient de l'élévation).</summary>
    public static TokenColor Shadow { get; } = TokenColor.FromHex("#000000");

    /// <summary>Les nombres d'un bloc de code, sur fond clair.</summary>
    public static TokenColor CodeNumberLight { get; } = TokenColor.FromHex("#1f5f99");

    /// <summary>Les nombres d'un bloc de code, sur fond sombre.</summary>
    public static TokenColor CodeNumberDark { get; } = TokenColor.FromHex("#8fbce8");

    /// <summary>Les nombres d'un bloc de code en « Ardoise » : un turquoise, les mots-clés y étant déjà bleus.</summary>
    public static TokenColor CodeNumberSlate { get; } = TokenColor.FromHex("#5fd3c4");

    /// <summary>Les noms de fonction d'un bloc de code, sur fond clair.</summary>
    public static TokenColor CodeTitleLight { get; } = TokenColor.FromHex("#6a3f9e");

    /// <summary>Les noms de fonction d'un bloc de code, sur fond sombre.</summary>
    public static TokenColor CodeTitleDark { get; } = TokenColor.FromHex("#c4a8ea");

    /// <summary>
    /// Les thèmes de tableau, en clair puis en sombre : fond et texte de l'en-tête, bande, traits. L'en-tête tient le
    /// contraste d'un texte ; la bande aussi, sous le texte du thème. « Encre » est fait des neutres du thème : il a ses
    /// couleurs en « Ardoise », là où l'ivoire et le brun de « Sombre » détonnent.
    /// </summary>
    public static ImmutableArray<TableColors> TableThemes { get; } =
    [
        new("Forest", new("#2e6a4e", "#ffffff", "#eef5ef", "#c1daca"), new("#86c7a1", "#13201a", "#28322b", "#3d5446")),
        new("Amber", new("#93540f", "#ffffff", "#fbf3e6", "#f0d3a8"), new("#eba458", "#1d1a14", "#30291e", "#5c4426")),
        new("Slate", new("#1f5f99", "#ffffff", "#ecf2f8", "#c9d8e8"), new("#8fbce8", "#12202e", "#232a31", "#37495b")),
        new("Plum", new("#6a3f9e", "#ffffff", "#f4eefa", "#ddd0ec"), new("#c4a8ea", "#1e1430", "#2b2533", "#4a3d5c")),
        new("Ink", new("#1d2822", "#ffffff", "#e3e8e0", "#1d2822"), new("#efe9dc", "#191714", "#2e2a24", "#efe9dc"), new("#e6e9ef", "#0f1115", "#1e222b", "#e6e9ef")),
    ];

    /// <summary>Neutres et couleurs fonctionnelles du thème clair, « Jour ».</summary>
    public static ThemeNeutrals Light { get; } = new(
        Background: TokenColor.FromHex("#edefe9"),
        Surface: TokenColor.FromHex("#fafbf7"),
        SurfaceAlt: TokenColor.FromHex("#e3e8e0"),
        Divider: TokenColor.FromHex("#d3d9d0"),
        Hairline: TokenColor.FromHex("#1a1d2822"),
        ControlBorder: TokenColor.FromHex("#77837a"),
        Text: TokenColor.FromHex("#1d2822"),
        TextSecondary: TokenColor.FromHex("#4f5c54"),
        OnPrimary: TokenColor.FromHex("#ffffff"),
        Critical: TokenColor.FromHex("#a33a2b"),
        CriticalBackground: TokenColor.FromHex("#f8e4df"),
        Warning: TokenColor.FromHex("#93540f"),
        WarningBackground: TokenColor.FromHex("#f4e8d6"),
        Success: TokenColor.FromHex("#2e6a4e"),
        SuccessBackground: TokenColor.FromHex("#dde8df"),
        Scrim: TokenColor.FromHex("#731d2822"));

    /// <summary>Neutres et couleurs fonctionnelles du thème sombre, « Veillée » : chaud plutôt que bleuté.</summary>
    public static ThemeNeutrals Dark { get; } = new(
        Background: TokenColor.FromHex("#191714"),
        Surface: TokenColor.FromHex("#24211c"),
        SurfaceAlt: TokenColor.FromHex("#2e2a24"),
        Divider: TokenColor.FromHex("#38332b"),
        Hairline: TokenColor.FromHex("#1aefe9dc"),
        ControlBorder: TokenColor.FromHex("#877e70"),
        Text: TokenColor.FromHex("#efe9dc"),
        TextSecondary: TokenColor.FromHex("#b4ab9b"),
        OnPrimary: TokenColor.FromHex("#13201a"),
        Critical: TokenColor.FromHex("#f0a090"),
        CriticalBackground: TokenColor.FromHex("#3b2420"),
        Warning: TokenColor.FromHex("#eba458"),
        WarningBackground: TokenColor.FromHex("#3a2e1f"),
        Success: TokenColor.FromHex("#86c7a1"),
        SuccessBackground: TokenColor.FromHex("#2a3a30"),
        Scrim: TokenColor.FromHex("#99000000"));

    /// <summary>
    /// Neutres et couleurs fonctionnelles du thème « Ardoise » (planche 53A) : un sombre neutre, tirant sur le bleu.
    /// L'émeraude dit « prévu » et « réussi », l'ambre avertit, le corail alerte (assez clair pour se lire sur un bouton
    /// survolé ou enfoncé). Le contour des contrôles est plus clair
    /// que le filet de la planche (#262b36), qui ne se voit pas comme bord de champ.
    /// </summary>
    public static ThemeNeutrals Slate { get; } = new(
        Background: TokenColor.FromHex("#0f1115"),
        Surface: TokenColor.FromHex("#161920"),
        SurfaceAlt: TokenColor.FromHex("#1e222b"),
        Divider: TokenColor.FromHex("#262b36"),
        Hairline: TokenColor.FromHex("#1ae6e9ef"),
        ControlBorder: TokenColor.FromHex("#6b7586"),
        Text: TokenColor.FromHex("#e6e9ef"),
        TextSecondary: TokenColor.FromHex("#a3acba"),
        OnPrimary: TokenColor.FromHex("#0f1115"),
        Critical: TokenColor.FromHex("#f87171"),
        CriticalBackground: TokenColor.FromHex("#281416"),
        Warning: TokenColor.FromHex("#f59e0b"),
        WarningBackground: TokenColor.FromHex("#33280f"),
        Success: TokenColor.FromHex("#10b981"),
        SuccessBackground: TokenColor.FromHex("#0f2e24"),
        Scrim: TokenColor.FromHex("#99000000"));
}

/// <summary>Les couleurs d'un thème de tableau, dans un thème de l'application.</summary>
/// <param name="Header">Fond de l'en-tête.</param>
/// <param name="HeaderText">Texte de l'en-tête.</param>
/// <param name="Band">Fond d'une bande.</param>
/// <param name="Line">Traits.</param>
public sealed record TableShades(TokenColor Header, TokenColor HeaderText, TokenColor Band, TokenColor Line)
{
    internal TableShades(string header, string headerText, string band, string line)
        : this(TokenColor.FromHex(header), TokenColor.FromHex(headerText), TokenColor.FromHex(band), TokenColor.FromHex(line))
    {
    }
}

/// <summary>Un thème de tableau : son nom (celui des rôles <c>Table…</c>), en clair et en sombre.</summary>
/// <param name="Name">Son nom.</param>
/// <param name="Light">En thème clair.</param>
/// <param name="Dark">En thème sombre.</param>
/// <param name="Slate">En « Ardoise » ; rien quand ce sont celles du thème sombre.</param>
public sealed record TableColors(string Name, TableShades Light, TableShades Dark, TableShades? Slate = null);

/// <summary>Une gamme de dix nuances, de 50 (la plus claire) à 900 (la plus foncée).</summary>
public sealed class ColorRamp
{
    /// <summary>Les nuances, dans l'ordre.</summary>
    public static ImmutableArray<int> Shades { get; } = [50, 100, 200, 300, 400, 500, 600, 700, 800, 900];

    private readonly ImmutableArray<TokenColor> _colors;

    internal ColorRamp(string name, params string[] hex)
    {
        Name = name;
        _colors = [.. hex.Select(TokenColor.FromHex)];
    }

    /// <summary>Nom de la gamme (« forêt », « ambre »).</summary>
    public string Name { get; }

    /// <summary>La nuance <paramref name="shade"/> (50, 100… 900).</summary>
    /// <exception cref="ArgumentOutOfRangeException">Ce n'est pas l'une des dix nuances.</exception>
    public TokenColor this[int shade] => Shades.IndexOf(shade) is var index and >= 0
        ? _colors[index]
        : throw new ArgumentOutOfRangeException(nameof(shade), shade, "Nuance attendue : 50, 100, 200… 900.");
}

/// <summary>Neutres et couleurs fonctionnelles d'un thème.</summary>
/// <param name="Background">Fond de la fenêtre.</param>
/// <param name="Surface">Fond des cartes et des champs.</param>
/// <param name="SurfaceAlt">Fond secondaire : survol, blocs de code, squelettes.</param>
/// <param name="Divider">Séparateurs décoratifs.</param>
/// <param name="Hairline">Filet discret : le texte du thème à 10 %, qui prend la teinte de n'importe quel fond.</param>
/// <param name="ControlBorder">Contour des contrôles (au moins 3:1 sur tous les fonds).</param>
/// <param name="Text">Texte.</param>
/// <param name="TextSecondary">Texte secondaire.</param>
/// <param name="OnPrimary">Texte sur la couleur principale.</param>
/// <param name="Critical">Erreur.</param>
/// <param name="CriticalBackground">Fond des messages d'erreur.</param>
/// <param name="Warning">Retard et avertissement.</param>
/// <param name="WarningBackground">Fond des retards et des avertissements.</param>
/// <param name="Success">Réussite.</param>
/// <param name="SuccessBackground">Fond des réussites.</param>
/// <param name="Scrim">Voile sous les dialogues (transparent).</param>
public sealed record ThemeNeutrals(
    TokenColor Background,
    TokenColor Surface,
    TokenColor SurfaceAlt,
    TokenColor Divider,
    TokenColor Hairline,
    TokenColor ControlBorder,
    TokenColor Text,
    TokenColor TextSecondary,
    TokenColor OnPrimary,
    TokenColor Critical,
    TokenColor CriticalBackground,
    TokenColor Warning,
    TokenColor WarningBackground,
    TokenColor Success,
    TokenColor SuccessBackground,
    TokenColor Scrim);
