namespace KyfRev.Application.Model;

/// <summary>Thème choisi par l'utilisateur.</summary>
public enum ThemePreference
{
    /// <summary>Comme Windows : clair, ou « Ardoise » quand Windows est en sombre.</summary>
    System,

    /// <summary>Toujours clair.</summary>
    Light,

    /// <summary>Toujours sombre, en « Sombre » : le sombre chaud, le vert pour ce qui est choisi.</summary>
    Dark,

    /// <summary>
    /// Toujours sombre, en « Ardoise » : un sombre neutre, le bleu pour ce qui est choisi. C'est le sombre par défaut, celui
    /// de « comme Windows » et du bouton de thème tant qu'on n'a pas choisi « Sombre ».
    /// </summary>
    Slate,
}

/// <summary>Largeur du texte d'une fiche.</summary>
public enum ReadingWidth
{
    /// <summary>Des lignes de longueur reposante.</summary>
    Comfortable,

    /// <summary>Toute la place disponible, tableaux larges compris.</summary>
    Full,
}

/// <summary>La colonne de texte d'une fiche lue sans mise en page : la longueur de ses lignes.</summary>
public enum ReadingColumn
{
    /// <summary>Des lignes courtes, environ 80 caractères à la taille normale.</summary>
    Narrow,

    /// <summary>Des lignes de longueur reposante, environ 95 caractères.</summary>
    Comfortable,

    /// <summary>Des lignes longues, environ 115 caractères : la largeur d'avant ce réglage.</summary>
    Wide,
}

/// <summary>Taille du texte d'une fiche.</summary>
public enum ReadingTextSize
{
    /// <summary>12 points, comme le corps d'un traitement de texte.</summary>
    Normal,

    /// <summary>14 points.</summary>
    Large,

    /// <summary>16 points.</summary>
    ExtraLarge,
}

/// <summary>Interligne du texte d'une fiche.</summary>
public enum ReadingLineSpacing
{
    /// <summary>1,65 fois la taille du texte.</summary>
    Normal,

    /// <summary>1,9 fois la taille du texte.</summary>
    Airy,
}

/// <summary>Police du texte d'une fiche.</summary>
public enum ReadingFont
{
    /// <summary>Sans empattements : celle de l'application.</summary>
    Sans,

    /// <summary>Avec empattements : Georgia.</summary>
    Serif,

    /// <summary>Manuscrite, comme au stylo : Segoe Print.</summary>
    Handwriting,

    /// <summary>Au feutre, plus libre : Ink Free.</summary>
    Marker,

    /// <summary>À chasse fixe, comme à la machine : Consolas.</summary>
    Typewriter,
}

/// <summary>Ce qui est retenu sur cet ordinateur, jamais dans le coffre : l'apparence, le confort de lecture et la voix.</summary>
public sealed record MachinePreferences
{
    /// <summary>Mode concentration : le menu est masqué, et le texte des fiches garde la largeur de lecture.</summary>
    public bool FocusMode { get; init; }

    /// <summary>Thème d'affichage.</summary>
    public ThemePreference Theme { get; init; } = ThemePreference.System;

    /// <summary>Taille de l'interface (1 : taille normale).</summary>
    public double Zoom { get; init; } = 1;

    /// <summary>
    /// Zoom de la fiche (1 : taille normale), en lecture, en révision et en écriture. Il ne touche pas au reste de
    /// l'interface, qui a sa propre taille.
    /// </summary>
    public double SheetZoom { get; init; } = 1;

    /// <summary>La mise en page de toutes les fiches : la feuille sans fin, ou un format de page.</summary>
    public PageLayout Page { get; init; } = PageLayout.Default;

    /// <summary>Le papier montré derrière le texte, par type de feuille. Il ne s'imprime jamais.</summary>
    public PaperChoices Paper { get; init; } = PaperChoices.Default;

    /// <summary>Les fiches qui ont leur propre mise en page.</summary>
    public SheetPageLayouts SheetPages { get; init; } = SheetPageLayouts.None;

    /// <summary>L'ordre choisi des vues du menu : leurs identifiants séparés par des virgules ; vide pour l'ordre d'origine.</summary>
    public string MenuOrder { get; init; } = string.Empty;

    /// <summary>
    /// Les vues masquées du menu : leurs identifiants séparés par des virgules ; vide si toutes s'y montrent. Une vue masquée
    /// s'ouvre encore par la recherche (Ctrl+K) et par son raccourci.
    /// </summary>
    public string HiddenMenu { get; init; } = string.Empty;

    /// <summary>Les raccourcis changés : « imprimer=Ctrl+Shift+I;partager=Ctrl+J » ; vide si aucun.</summary>
    public string Shortcuts { get; init; } = string.Empty;

    /// <summary>
    /// Ce que la première utilisation a déjà montré, ou qu'on lui a demandé de ne plus montrer : « pas-masques;aide-revision » ;
    /// vide au départ.
    /// </summary>
    public string FirstUse { get; init; } = string.Empty;

    /// <summary>
    /// L'ancienne largeur du texte des fiches : gardée pour relire les anciennes préférences, elle n'a plus d'effet. La largeur
    /// en vigueur est <see cref="Column"/>.
    /// </summary>
    public ReadingWidth Width { get; init; } = ReadingWidth.Comfortable;

    /// <summary>La colonne de texte des fiches lues sans mise en page.</summary>
    public ReadingColumn Column { get; init; } = ReadingColumn.Comfortable;

    /// <summary>
    /// Le ruban d'écriture est réduit : une seule rangée d'outils, sans le nom des groupes, les outils rares sous « Plus ».
    /// Étendu au départ.
    /// </summary>
    public bool RibbonReduced { get; init; }

    /// <summary>
    /// La colonne de droite d'« Aujourd'hui » (rappels, jours à venir, semaine, encarts) est repliée : la liste et l'aperçu
    /// prennent sa place. Ouverte au départ.
    /// </summary>
    public bool TodaySideFolded { get; init; }

    /// <summary>Taille du texte des fiches.</summary>
    public ReadingTextSize TextSize { get; init; } = ReadingTextSize.Normal;

    /// <summary>Interligne du texte des fiches.</summary>
    public ReadingLineSpacing LineSpacing { get; init; } = ReadingLineSpacing.Normal;

    /// <summary>Police du texte des fiches.</summary>
    public ReadingFont Font { get; init; } = ReadingFont.Sans;

    /// <summary>Un mot défini dans le coffre se marque dans toutes les fiches qui le contiennent, hors révision.</summary>
    public bool MarkDefinedWords { get; init; } = true;

    /// <summary>
    /// Le raccourci global de la capture rapide (Ctrl+Alt+N) est demandé à Windows : il ouvre la capture même quand une
    /// autre application est au premier plan. Coupé par défaut : un raccourci global se choisit.
    /// </summary>
    public bool GlobalCapture { get; init; }

    /// <summary>
    /// La croix de la fenêtre réduit kyfRev dans la barre d'état au lieu de le fermer : la capture rapide et les rappels
    /// restent prêts. Coupé par défaut : fermer ferme.
    /// </summary>
    public bool CloseToTray { get; init; }

    /// <summary>kyfRev se lance à l'ouverture de la session Windows. Coupé par défaut.</summary>
    public bool StartWithSession { get; init; }

    /// <summary>Lancé par Windows, kyfRev reste dans la barre d'état au lieu d'ouvrir sa fenêtre. Oui par défaut.</summary>
    public bool StartInTray { get; init; } = true;

    /// <summary>La bulle qui dit que kyfRev reste dans la barre d'état a déjà été montrée : elle ne l'est qu'une fois.</summary>
    public bool TrayTipShown { get; init; }

    /// <summary>
    /// Le rappel du jour (rangée 32E) : une notification de Windows, une fois par jour au plus, à l'heure choisie, s'il y a
    /// quelque chose à réviser ; seulement quand kyfRev tourne. Coupé par défaut.
    /// </summary>
    public bool DailyReminder { get; init; }

    /// <summary>L'heure du rappel du jour : 8 h 30 au départ.</summary>
    public TimeOnly DailyReminderTime { get; init; } = DefaultReminderTime;

    /// <summary>Le dernier jour où le rappel du jour a été donné (ou n'avait rien à dire) ; rien avant le premier.</summary>
    public DateOnly? DailyReminderDay { get; init; }

    /// <summary>L'heure du rappel du jour au départ.</summary>
    public static readonly TimeOnly DefaultReminderTime = new(8, 30);

    /// <summary>Un élément entre dans « Qui résistent » après ce nombre d'oublis, depuis sa création (rangée 32B).</summary>
    public int ResistThreshold { get; init; } = Resistance.DefaultThreshold;

    /// <summary>« Aujourd'hui » dit aussi combien d'éléments résistent, s'il y en a. Oui par défaut.</summary>
    public bool ResistOnToday { get; init; } = true;

    /// <summary>
    /// <c>Aujourd'hui.md</c> à la racine du coffre (rangée 35D) : réécrit à l'ouverture et chaque matin à 7 h, tant que kyfRev
    /// tourne. Coupé par défaut ; jamais pour un coffre chiffré.
    /// </summary>
    public bool TodayFile { get; init; }

    /// <summary>Les cases cochées ailleurs dans <c>Aujourd'hui.md</c> sont relues à l'ouverture suivante. Oui par défaut.</summary>
    public bool TodayFileReadsChecks { get; init; } = true;

    /// <summary>Le jour du dernier fichier « Aujourd'hui » dont les cases ont eu leur réponse ; rien avant la première.</summary>
    public DateOnly? TodayFileAnswered { get; init; }

    /// <summary>Après « J'avais oublié », l'élément revient en fin de séance (rangée 32C). Oui par défaut.</summary>
    public bool RelearnInSession { get; init; } = true;

    /// <summary>Retours en fin de séance par élément, au plus.</summary>
    public int RelearnReturns { get; init; } = RelearnRules.DefaultReturns;

    /// <summary>Éléments revus en fin de séance, au plus.</summary>
    public int RelearnMaximum { get; init; } = RelearnRules.DefaultMaximum;

    /// <summary>Les éléments à ne plus signaler : leurs identifiants séparés par des virgules ; vide au départ.</summary>
    public string ResistDismissed { get; init; } = string.Empty;

    /// <summary>Les éléments à ne plus signaler, en ensemble.</summary>
    public IReadOnlySet<string> ResistDismissedSet =>
        ResistDismissed.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// kyfRev cherche une mise à jour à chaque démarrage, et propose de l'installer. Coupé par défaut : sans lui, rien ne
    /// part sur le réseau tant qu'on ne le demande pas.
    /// </summary>
    public bool CheckUpdatesAtStartup { get; init; }

    /// <summary>Animations réduites, même si Windows ne le demande pas.</summary>
    public bool ReducedMotion { get; init; }

    /// <summary>Les familles d'animations coupées une à une, quand les animations ne sont pas toutes réduites.</summary>
    public MotionFamilies MotionOff { get; init; }

    /// <summary>Contraste élevé, même si Windows ne l'active pas.</summary>
    public bool HighContrast { get; init; }

    /// <summary>Les petits boutons sont agrandis.</summary>
    public bool LargerTargets { get; init; }

    /// <summary>Voix de la lecture à voix haute ; rien pour la première installée.</summary>
    public string? Voice { get; init; }

    /// <summary>Vitesse de la lecture à voix haute (1 : normale).</summary>
    public double Rate { get; init; } = 1;

    /// <summary>La vue qui s'ouvre avec kyfRev : Aujourd'hui au départ.</summary>
    public StartView FirstView { get; init; } = StartView.Today;

    /// <summary>La dernière vue du menu ouverte (son identifiant), retenue quand <see cref="FirstView"/> la demande.</summary>
    public string LastView { get; init; } = string.Empty;

    /// <summary>Le mode dans lequel s'ouvre une fiche choisie dans le Carnet, Aujourd'hui ou la recherche : Lire au départ.</summary>
    public SheetOpening SheetOpening { get; init; } = SheetOpening.Read;

    /// <summary>
    /// Le mode quitté en dernier, fiche par fiche (« lire », « reviser », « ecrire ») : retenu quand
    /// <see cref="SheetOpening"/> vaut « comme la dernière fois ».
    /// </summary>
    public NamedValues SheetModes { get; init; } = NamedValues.None;

    /// <summary>Le correcteur d'orthographe souligne les fautes en écriture. Oui au départ.</summary>
    public bool SpellCheck { get; init; } = true;

    /// <summary>Les langues du correcteur : le français seul au départ.</summary>
    public SpellingLanguages SpellLanguages { get; init; } = SpellingLanguages.French;

    /// <summary>Ce que la fenêtre « Imprimer » propose d'abord.</summary>
    public PrintDefaults Print { get; init; } = PrintDefaults.Default;

    /// <summary>
    /// Le dossier des sauvegardes choisi pour un coffre, par dossier de coffre : un chemin de cet ordinateur. Un coffre qui
    /// n'y est pas range les siennes dans « Sauvegardes », à côté de lui.
    /// </summary>
    public NamedValues BackupFolders { get; init; } = NamedValues.None;

    /// <summary>L'assistant est activé sur ce poste : éteint au départ, kyfRev n'envoie alors jamais rien.</summary>
    public bool AssistantEnabled { get; init; }

    /// <summary>
    /// Les coffres où l'assistant est autorisé, par dossier : un accord donné sur ce poste, qui ne suit pas le coffre.
    /// </summary>
    public NamedValues AssistantVaults { get; init; } = NamedValues.None;

    /// <summary>Les textes de l'assistant que la personne a récrits (<see cref="AssistantContexts"/>).</summary>
    public NamedValues AssistantTexts { get; init; } = NamedValues.None;

    /// <summary>
    /// Les dossiers temporaires de conversion notés sur ce poste (rangée 61) : chacun l'est dès sa création, et oublié quand
    /// la conversion rend la main sans le laisser. Ce qui reste est signalé au lancement suivant. Des chemins de ce poste,
    /// jamais exportés.
    /// </summary>
    public ConversionLeftovers ConversionLeftovers { get; init; } = ConversionLeftovers.None;

    /// <summary>
    /// Les réglages qui passent d'un poste à l'autre par « Exporter » : tout, sauf ce qui ne vaut que pour un coffre de ce
    /// poste (les fiches qui ont leur mise en page ou leur mode, les dossiers de sauvegardes, la dernière vue, les dossiers de
    /// conversion restés) et ce que la première utilisation y a retenu.
    /// </summary>
    public MachinePreferences Portable() => this with
    {
        SheetPages = SheetPageLayouts.None,
        SheetModes = NamedValues.None,
        BackupFolders = NamedValues.None,
        LastView = string.Empty,
        FirstUse = string.Empty,
        TrayTipShown = false,
        AssistantEnabled = false,
        AssistantVaults = NamedValues.None,
        ConversionLeftovers = ConversionLeftovers.None,
    };

    /// <summary>Ces réglages, importés d'un autre poste, avec ce que <paramref name="local"/> garde de propre à ce poste.</summary>
    public MachinePreferences KeepingLocal(MachinePreferences local)
    {
        ArgumentNullException.ThrowIfNull(local);
        return this with
        {
            SheetPages = local.SheetPages,
            SheetModes = local.SheetModes,
            BackupFolders = local.BackupFolders,
            LastView = local.LastView,
            FirstUse = local.FirstUse,
            TrayTipShown = local.TrayTipShown,
            AssistantEnabled = local.AssistantEnabled,
            AssistantVaults = local.AssistantVaults,
            ConversionLeftovers = local.ConversionLeftovers,
        };
    }
}
