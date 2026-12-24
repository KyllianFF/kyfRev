namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Les mots des mesures de la révision (rangée 32) : ce qui reste à chaque étape, et ce qui résiste.</summary>
public static class MeasuresText
{
    /// <summary>Le titre de la carte de la rétention.</summary>
    public const string RetentionTitle = "Ce qui reste à chaque étape";

    /// <summary>La phrase d'en-tête des statistiques, avec la rétention.</summary>
    public const string Summary = "Votre régularité, et ce qui reste de vos révisions.";

    /// <summary>« Tout le coffre ».</summary>
    public const string ScopeVault = "Tout le coffre";

    /// <summary>« Coffre », à l'étroit.</summary>
    public const string ScopeVaultShort = "Coffre";

    /// <summary>« Dossier ».</summary>
    public const string ScopeFolder = "Dossier";

    /// <summary>« Étiquette ».</summary>
    public const string ScopeTag = "Étiquette";

    /// <summary>Le nom du choix de la portée, pour le lecteur d'écran.</summary>
    public const string ScopeName = "Mesurer";

    /// <summary>Le nom de la liste des dossiers ou des étiquettes.</summary>
    public const string ChoiceName = "Dossier ou étiquette mesuré";

    /// <summary>Le nom du choix de la période.</summary>
    public const string PeriodName = "Période";

    /// <summary>« 4 semaines », pour le lecteur d'écran.</summary>
    public const string FourWeeks = "4 semaines";

    /// <summary>« 12 semaines », pour le lecteur d'écran.</summary>
    public const string TwelveWeeks = "12 semaines";

    /// <summary>« 52 semaines », pour le lecteur d'écran.</summary>
    public const string Year = "52 semaines";

    /// <summary>« 12 semaines ».</summary>
    public static string WeeksOf(int weeks) => $"{weeks} semaines";

    /// <summary>« 12 sem. », à l'étroit.</summary>
    public static string WeeksShortOf(int weeks) => $"{weeks} sem.";

    /// <summary>« Sans dossier » : la racine du coffre.</summary>
    public const string NoFolder = "Sans dossier";

    /// <summary>L'en-tête de la colonne des étapes.</summary>
    public const string StepColumn = "Étape";

    /// <summary>L'en-tête de la colonne de la part retrouvée.</summary>
    public const string ValidatedColumn = "Validées";

    /// <summary>L'en-tête de la colonne de la part oubliée.</summary>
    public const string ForgottenColumn = "« J'avais oublié »";

    /// <summary>L'en-tête de la colonne de la part oubliée, à l'étroit.</summary>
    public const string ForgottenColumnShort = "Oublis";

    /// <summary>L'en-tête de la colonne du nombre de révisions.</summary>
    public const string ReviewsColumn = "Révisions";

    /// <summary>L'en-tête de la colonne de la barre.</summary>
    public const string ShareColumn = "Répartition";

    /// <summary>Une étape sans chiffre.</summary>
    public static readonly string TooFew = $"trop peu pour un chiffre (moins de {KyfRev.Application.Model.Retention.Threshold})";

    /// <summary>Une étape sans chiffre, à l'étroit.</summary>
    public static readonly string TooFewShort = $"trop peu (moins de {KyfRev.Application.Model.Retention.Threshold})";

    /// <summary>« trop peu (14) », dans le tableau de tous les dossiers.</summary>
    public static string TooFewOf(int reviews) => $"trop peu ({reviews})";

    /// <summary>« sur 64 ».</summary>
    public static string OverOf(int reviews) => $"sur {reviews}";

    /// <summary>La légende de la part retrouvée.</summary>
    public const string LegendValidated = "Validées";

    /// <summary>La légende de la part oubliée.</summary>
    public const string LegendForgotten = "« J'avais oublié »";

    /// <summary>La note sous le tableau.</summary>
    public static readonly string Note = $"Rien n'est chiffré sous {KyfRev.Application.Model.Retention.Threshold} révisions.";

    /// <summary>La note sous le tableau, à l'étroit : la colonne des oublis y est raccourcie.</summary>
    public static readonly string NoteShort = $"Oublis : « J'avais oublié ». Rien n'est chiffré sous {KyfRev.Application.Model.Retention.Threshold} révisions.";

    /// <summary>« À J14 en Anglais : » ; à l'étape « Veille », « À la veille d'un examen en Anglais : ».</summary>
    public static string FragilePlaceOf(string step, string? place)
    {
        var at = step == KyfRev.Domain.Reviews.ExamEve.Label ? "la veille d'un examen" : step;
        return place is null ? $"À {at} : " : $"À {at} {place} : ";
    }

    /// <summary>« en Anglais ».</summary>
    public static string InFolderOf(string folder) => $"en {folder}";

    /// <summary>« avec l'étiquette bac ».</summary>
    public static string WithTagOf(string tag) => $"avec l'étiquette {tag}";

    /// <summary>« 41 % d'oublis sur 32 révisions. ».</summary>
    public static string FragileFiguresOf(string percent, int reviews) => $"{percent} d'oublis sur {reviews} révisions.";

    /// <summary>« C'est l'étape la plus fragile de ce dossier. ».</summary>
    public static string FragileTailOf(KyfRev.Application.Model.RetentionScope scope) => scope switch
    {
        KyfRev.Application.Model.RetentionScope.Folder => " C'est l'étape la plus fragile de ce dossier.",
        KyfRev.Application.Model.RetentionScope.Tag => " C'est l'étape la plus fragile de cette étiquette.",
        _ => " C'est l'étape la plus fragile du coffre.",
    };

    /// <summary>Aucune étape n'a assez de révisions.</summary>
    public static string NotEnoughOf(int weeks) =>
        $"Pas encore de chiffre : aucune étape n'a {KyfRev.Application.Model.Retention.Threshold} révisions sur ces {weeks} semaines.";

    /// <summary>Rien d'oublié.</summary>
    public static string NothingForgottenOf(int weeks) => $"Aucun « J'avais oublié » sur ces {weeks} semaines.";

    /// <summary>« Ce qui reste à chaque étape, dossier Anglais, 12 semaines. 6 lignes, 5 colonnes. ».</summary>
    public static string TableNameOf(string scope, int weeks) => $"{RetentionTitle}, {scope}, {weeks} semaines";

    /// <summary>« dossier Anglais ».</summary>
    public static string FolderScopeOf(string folder) => $"dossier {folder}";

    /// <summary>« étiquette bac ».</summary>
    public static string TagScopeOf(string tag) => $"étiquette {tag}";

    /// <summary>« tout le coffre ».</summary>
    public const string VaultScope = "tout le coffre";

    /// <summary>Le titre du tableau de tous les dossiers.</summary>
    public const string AllFoldersTitle = "Tous les dossiers d'un coup";

    /// <summary>Le titre du tableau de toutes les étiquettes.</summary>
    public const string AllTagsTitle = "Toutes les étiquettes d'un coup";

    /// <summary>« · part d'oublis, sur 12 semaines ».</summary>
    public static string AllPeriodOf(int weeks) => $" · part d'oublis, sur {weeks} semaines";

    /// <summary>L'en-tête de la colonne des dossiers.</summary>
    public const string FolderColumn = "Dossier";

    /// <summary>L'en-tête de la colonne des étiquettes.</summary>
    public const string TagColumn = "Étiquette";

    /// <summary>La note sous le tableau de tous les dossiers.</summary>
    public const string AllNote = "Une ligne par dossier ou par étiquette ; un clic sur une ligne la choisit en haut.";

    /// <summary>Rien à montrer dans le tableau de tous les dossiers.</summary>
    public const string AllEmpty = "Aucune révision sur cette période.";

    /// <summary>« Choisir Anglais en haut ».</summary>
    public static string ChooseRowOf(string name) => $"Choisir {name} en haut";
}

/// <summary>Les mots de la liste « Qui résistent » (rangée 32B) : neutres, jamais « échecs » ni « points faibles ».</summary>
public static class ResistanceText
{
    /// <summary>Le titre de la carte.</summary>
    public const string Title = "Qui résistent";

    /// <summary>« Signalés après 4 oublis ».</summary>
    public static string ThresholdOf(int threshold) => $"Signalés après {threshold} oublis";

    /// <summary>Le lien vers le réglage.</summary>
    public const string Settings = "Régler";

    /// <summary>Ce que fait le lien vers le réglage.</summary>
    public const string SettingsHelp = "Ouvre Paramètres › Révisions, où se règle le nombre d'oublis.";

    /// <summary>La phrase sous le titre.</summary>
    public static string IntroOf(int threshold) =>
        $"Ces éléments ont été oubliés au moins {threshold} fois. Rien n'est suspendu ni changé : voici des pistes pour les rendre plus faciles à retenir, à prendre ou non.";

    /// <summary>« Fiche ».</summary>
    public const string Sheet = "Fiche";

    /// <summary>« Passage ».</summary>
    public const string Passage = "Passage";

    /// <summary>« Définition ».</summary>
    public const string Definition = "Définition";

    /// <summary>« 5 oublis sur 9 révisions ».</summary>
    public static string CountsOf(int forgotten, int reviews) => $"{forgotten} oublis sur {reviews} révisions";

    /// <summary>« le dernier à J7, le 24 nov. ».</summary>
    public static string LastOf(string step, string day) => $"le dernier à {step}, {day}";

    /// <summary>« aujourd'hui ».</summary>
    public const string Today = "aujourd'hui";

    /// <summary>« hier ».</summary>
    public const string Yesterday = "hier";

    /// <summary>« le 24 nov. ».</summary>
    public static string OnDayOf(string day) => $"le {day}";

    /// <summary>« Longue : 7 parties, 1 150 mots. ».</summary>
    public static string LongOf(int parts, string words) => $"Longue : {(parts > 1 ? $"{parts} parties" : "une partie")}, {words} mots.";

    /// <summary>« Une liste de 12 lignes. ».</summary>
    public static string ListOf(int items) => $"Une liste de {items} lignes.";

    /// <summary>« Oubliée 3 fois le même jour que « EIGRP ». ».</summary>
    public static string TogetherOf(bool feminine, int times, string other) => $"{(feminine ? "Oubliée" : "Oublié")} {times} fois le même jour que « {other} ».";

    /// <summary>Un passage sans commentaire.</summary>
    public const string NoComment = "Passage sans commentaire : rien ne le situe.";

    /// <summary>« Découper la fiche… ».</summary>
    public const string Split = "Découper la fiche…";

    /// <summary>Ce que fait « Découper la fiche… ».</summary>
    public const string SplitHelp = "Chaque partie devient une fiche, qui garde l'étape.";

    /// <summary>« Découper « Le subjonctif présent » ».</summary>
    public static string SplitTitleOf(string title) => $"Découper « {title} »";

    /// <summary>Ce que fait le découpage, en tête de la fenêtre.</summary>
    public const string SplitIntro = "Chaque partie cochée devient une fiche du même dossier, avec les mêmes étiquettes, qui garde l'étape où en est la fiche. Le reste demeure dans la fiche ; son texte d'avant est gardé dans ses versions.";

    /// <summary>« Découper ».</summary>
    public const string SplitConfirm = "Découper";

    /// <summary>Le début de la fiche, avant son premier titre.</summary>
    public const string Beginning = "Début de la fiche";

    /// <summary>« 120 mots · reste dans la fiche ».</summary>
    public static string PartNoteOf(int words, bool first, bool anchored) =>
        first ? $"{words} mots · reste dans la fiche"
        : anchored ? $"{words} mots · porte un passage annoté ou une définition : reste dans la fiche"
        : $"{words} mots";

    /// <summary>« 3 fiches faites de « Le subjonctif présent » ».</summary>
    public static string SplitDoneOf(int count, string title) =>
        count > 1 ? $"{count} fiches faites de {title}, chacune à la même étape." : $"Une fiche faite de {title}, à la même étape.";

    /// <summary>« Ajouter une question ».</summary>
    public const string AddQuestion = "Ajouter une question";

    /// <summary>Ce que fait « Ajouter une question ».</summary>
    public const string AddQuestionHelp = "Ouvre Écrire, pour y ajouter une question à masquer.";

    /// <summary>« Ajouter une image ».</summary>
    public const string AddImage = "Ajouter une image";

    /// <summary>Ce que fait « Ajouter une image ».</summary>
    public const string AddImageHelp = "Ouvre Écrire, pour y ajouter une image.";

    /// <summary>« Autres pistes ».</summary>
    public const string Others = "Autres pistes";

    /// <summary>Le nom du bouton « ⋯ ».</summary>
    public static string MoreOf(string title) => $"Pistes pour {title}";

    /// <summary>« Ne plus la signaler ».</summary>
    public const string Dismiss = "Ne plus la signaler";

    /// <summary>« Ne plus le signaler », pour un passage.</summary>
    public const string DismissMasculine = "Ne plus le signaler";

    /// <summary>« 4 éléments résistent ».</summary>
    public static string CountOf(int count) => count > 1 ? $"{count} éléments résistent" : "1 élément résiste";

    /// <summary>« Voir les pistes ».</summary>
    public const string SeePaths = "Voir les pistes";

    /// <summary>Le titre du réglage dans Paramètres › Révisions.</summary>
    public const string SettingTitle = "Les éléments qui résistent";

    /// <summary>« Signaler un élément après ».</summary>
    public const string ThresholdSetting = "Signaler un élément après";

    /// <summary>L'aide du seuil.</summary>
    public const string ThresholdHelp = "Oublis comptés depuis sa création. Les pistes viennent dans Statistiques.";

    /// <summary>« oublis », après le nombre.</summary>
    public const string ThresholdUnit = "oublis";

    /// <summary>« Le dire aussi sur Aujourd'hui ».</summary>
    public const string OnToday = "Le dire aussi sur Aujourd'hui";

    /// <summary>L'aide de la ligne sur Aujourd'hui.</summary>
    public const string OnTodayHelp = "Une ligne dans la colonne de droite, seulement s'il y en a.";

    /// <summary>Ces réglages sont retenus sur l'ordinateur.</summary>
    public const string OnThisComputer = "Retenus sur cet ordinateur dès qu'ils changent ; rien n'est écrit dans le coffre.";

    /// <summary>« Signaler de nouveau les 2 éléments écartés ».</summary>
    public static string RestoreDismissedOf(int count) => count > 1 ? $"Signaler de nouveau les {count} éléments écartés" : "Signaler de nouveau l'élément écarté";
}
