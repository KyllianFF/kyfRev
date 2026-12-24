using System.Globalization;
using System.Resources;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Textes du tableau de bord, ceux de la 0.x, lus dans les ressources (<c>Resources/DashboardText.resx</c>).</summary>
public static class DashboardText
{
    private static readonly ResourceManager Resources = new("KyfRev.Presentation.Wpf.Resources.DashboardText", typeof(DashboardText).Assembly);

    /// <summary>« Tout ».</summary>
    public static string All => Text(nameof(All));

    /// <summary>« Toutes vos fiches sont archivées ; les rappels de consolidation apparaîtront ici. ».</summary>
    public static string AllArchived => Text(nameof(AllArchived));

    /// <summary>« Archivée le … ».</summary>
    public static string ArchivedOnOf(object day) => Format("ArchivedOn", day);

    /// <summary>« Commentaire : … ».</summary>
    public static string CommentHintOf(object comment) => Format("CommentHint", comment);

    /// <summary>« cycle … ».</summary>
    public static string CycleOf(object cycle) => Format("Cycle", cycle);

    /// <summary>« veille de l'examen « … » » : à la place du cycle, pour une fiche archivée qui y revient.</summary>
    public static string ExamEveOf(object exam) => Format("ExamEve", exam);

    /// <summary>« … j de retard ».</summary>
    public static string DaysLateOf(object days) => Format("DaysLate", days);

    /// <summary>« Définition ».</summary>
    public static string Definition => Text(nameof(Definition));

    /// <summary>« Rien à réviser aujourd'hui ».</summary>
    public static string EmptyTitle => Text(nameof(EmptyTitle));

    /// <summary>« fichier introuvable ».</summary>
    public static string FileMissing => Text(nameof(FileMissing));

    /// <summary>« 1er rappel ».</summary>
    public static string FirstReminder => Text(nameof(FirstReminder));

    /// <summary>« Créez votre première fiche : sa révision J1 sera due demain. ».</summary>
    public static string FirstSheet => Text(nameof(FirstSheet));

    /// <summary>« … points à vérifier dans le coffre (fichier manquant, lien à revoir…). ».</summary>
    public static string HealthWarningManyOf(object count) => Format("HealthWarningMany", count);

    /// <summary>« Voir dans Santé du coffre ».</summary>
    public static string SeeHealth => Text(nameof(SeeHealth));

    /// <summary>« … point à vérifier dans le coffre (fichier manquant, lien à revoir…). ».</summary>
    public static string HealthWarningOneOf(object count) => Format("HealthWarningOne", count);

    /// <summary>« Éléments à réviser ».</summary>
    public static string Items => Text(nameof(Items));

    /// <summary>« … éléments à réviser ».</summary>
    public static string ItemsToReviewManyOf(object count) => Format("ItemsToReviewMany", count);

    /// <summary>« … élément à réviser ».</summary>
    public static string ItemsToReviewOneOf(object count) => Format("ItemsToReviewOne", count);

    /// <summary>« dernière révision … ».</summary>
    public static string LastReviewOf(object day) => Format("LastReview", day);

    /// <summary>« Chargement du tableau de bord ».</summary>
    public static string Loading => Text(nameof(Loading));

    /// <summary>« prochaine échéance … ».</summary>
    public static string NextDueOf(object day) => Format("NextDue", day);

    /// <summary>« Prochaine révision : …. ».</summary>
    public static string NextReviewOf(object day) => Format("NextReview", day);

    /// <summary>« rien à réviser ».</summary>
    public static string NothingToReview => Text(nameof(NothingToReview));

    /// <summary>« …e rappel ».</summary>
    public static string NthReminderOf(object rank) => Format("NthReminder", rank);

    /// <summary>« En retard ».</summary>
    public static string Overdue => Text(nameof(Overdue));

    /// <summary>« Passage ».</summary>
    public static string Passage => Text(nameof(Passage));

    /// <summary>« Passage à retrouver ».</summary>
    public static string PassageToRecall => Text(nameof(PassageToRecall));

    /// <summary>« Passages ».</summary>
    public static string Passages => Text(nameof(Passages));

    /// <summary>« … fiches attendent un rappel depuis plus de 30 jours : augmentez le nombre de rappels quotidiens. ».</summary>
    public static string PriorityWarningManyOf(object count) => Format("PriorityWarningMany", count);

    /// <summary>« … fiche attend un rappel depuis plus de 30 jours : augmentez le nombre de rappels quotidiens. ».</summary>
    public static string PriorityWarningOneOf(object count) => Format("PriorityWarningOne", count);

    /// <summary>« Rappel ».</summary>
    public static string Reminder => Text(nameof(Reminder));

    /// <summary>« Rappels de consolidation ».</summary>
    public static string Reminders => Text(nameof(Reminders));

    /// <summary>« Fiche ».</summary>
    public static string Sheet => Text(nameof(Sheet));

    /// <summary>« Réviser ».</summary>
    public static string ReviewAction => Text(nameof(ReviewAction));

    /// <summary>« Ouvrir la fiche ».</summary>
    public static string OpenSheet => Text(nameof(OpenSheet));

    /// <summary>« Fiches ».</summary>
    public static string Sheets => Text(nameof(Sheets));

    /// <summary>« … fiches actives ».</summary>
    public static string SheetsActiveManyOf(object count) => Format("SheetsActiveMany", count);

    /// <summary>« … fiche active ».</summary>
    public static string SheetsActiveOneOf(object count) => Format("SheetsActiveOne", count);

    /// <summary>« … fiches archivées ».</summary>
    public static string SheetsArchivedManyOf(object count) => Format("SheetsArchivedMany", count);

    /// <summary>« … fiche archivée ».</summary>
    public static string SheetsArchivedOneOf(object count) => Format("SheetsArchivedOne", count);

    /// <summary>« Afficher ».</summary>
    public static string Show => Text(nameof(Show));

    /// <summary>« Trier par ».</summary>
    public static string SortBy => Text(nameof(SortBy));

    /// <summary>« nombre de cycles ».</summary>
    public static string SortCycle => Text(nameof(SortCycle));

    /// <summary>« échéance ».</summary>
    public static string SortDueDate => Text(nameof(SortDueDate));

    /// <summary>« dernière révision ».</summary>
    public static string SortLastReview => Text(nameof(SortLastReview));

    /// <summary>« étape J ».</summary>
    public static string SortStep => Text(nameof(SortStep));

    /// <summary>« titre ».</summary>
    public static string SortTitle => Text(nameof(SortTitle));

    /// <summary>« Étape du calendrier ».</summary>
    public static string StepTooltip => Text(nameof(StepTooltip));

    /// <summary>« Aujourd'hui ».</summary>
    public static string Today => Text(nameof(Today));

    /// <summary>« À venir — 7 jours ».</summary>
    public static string Upcoming => Text(nameof(Upcoming));

    /// <summary>« À venir ».</summary>
    public static string Forecast => Text(nameof(Forecast));

    /// <summary>« Historique ».</summary>
    public static string History => Text(nameof(History));

    /// <summary>« Historique · {0} ».</summary>
    public static string HistoryCountOf(object count) => Format("HistoryCount", count);

    /// <summary>« Aperçu de l'élément choisi ».</summary>
    public static string Preview => Text(nameof(Preview));

    /// <summary>« Réviser maintenant ».</summary>
    public static string ReviewNow => Text(nameof(ReviewNow));

    /// <summary>« mardi 3 novembre : 1 élément ».</summary>
    public static string ForecastDayOneOf(object day, object count) => Format("ForecastDayOne", day, count);

    /// <summary>« mardi 3 novembre : 3 éléments ».</summary>
    public static string ForecastDayManyOf(object day, object count) => Format("ForecastDayMany", day, count);

    /// <summary>« 2 points d'attention ».</summary>
    public static string WarningsOf(object count) => Format("Warnings", count);

    /// <summary>« Replier la colonne ».</summary>
    public static string FoldSide => Text(nameof(FoldSide));

    /// <summary>« Afficher la colonne ».</summary>
    public static string ShowSide => Text(nameof(ShowSide));

    /// <summary>« élément à réviser ».</summary>
    public static string ReviewNounOne => Text(nameof(ReviewNounOne));

    /// <summary>« éléments à réviser ».</summary>
    public static string ReviewNounMany => Text(nameof(ReviewNounMany));

    /// <summary>« Cette semaine ».</summary>
    public static string ThisWeek => Text(nameof(ThisWeek));

    /// <summary>« mardi 27 octobre : 1 révision validée ».</summary>
    public static string WeekDayOneOf(object day, object count) => Format("WeekDayOne", day, count);

    /// <summary>« mardi 27 octobre : 4 révisions validées ».</summary>
    public static string WeekDayManyOf(object day, object count) => Format("WeekDayMany", day, count);

    /// <summary>« révision validée ».</summary>
    public static string WeekNounOne => Text(nameof(WeekNounOne));

    /// <summary>« révisions validées ».</summary>
    public static string WeekNounMany => Text(nameof(WeekNounMany));

    /// <summary>« Suspendues ».</summary>
    public static string Suspended => Text(nameof(Suspended));

    /// <summary>« Tous les dossiers ».</summary>
    public static string AllScopes => Text(nameof(AllScopes));

    /// <summary>« Rappels » : la tuile des rappels de consolidation.</summary>
    public static string RemindersShort => Text(nameof(RemindersShort));

    /// <summary>« Filtrer : fiche, passage, dossier, étiquette… ».</summary>
    public static string FilterPlaceholder => Text(nameof(FilterPlaceholder));

    /// <summary>« Filtrer la liste : fiche, passage, un dossier, une étiquette ou un mot du titre ».</summary>
    public static string FilterName => Text(nameof(FilterName));

    /// <summary>« 1 sur 5 fait ».</summary>
    public static string ProgressOneOf(object done, object day) => Format("ProgressOne", done, day);

    /// <summary>« 3 sur 5 faits ».</summary>
    public static string ProgressManyOf(object done, object day) => Format("ProgressMany", done, day);

    /// <summary>« prochain : … ».</summary>
    public static string NextOf(object title) => Format("Next", title);

    /// <summary>« tout est fait pour aujourd'hui ».</summary>
    public static string DayDone => Text(nameof(DayDone));

    /// <summary>« Rien à réviser pour l'instant… » : l'infobulle de « Commencer », grisé.</summary>
    public static string NothingToStart => Text(nameof(NothingToStart));

    /// <summary>« Rien de dû ne correspond au filtre… » : l'état vide quand le filtre cache tout.</summary>
    public static string NothingMatches => Text(nameof(NothingMatches));

    /// <summary>« Ne montrer que » : le nom des tuiles.</summary>
    public static string Tiles => Text(nameof(Tiles));

    /// <summary>« Ouvrir la charge des 30 prochains jours » : le titre « À venir », qui y mène.</summary>
    public static string SeeWorkload => Text(nameof(SeeWorkload));

    /// <summary>« Dossier : {0} ».</summary>
    public static string FolderScopeOf(object folder) => Format("FolderScope", folder);

    /// <summary>« Étiquette : {0} ».</summary>
    public static string TagScopeOf(object tag) => Format("TagScope", tag);

    /// <summary>« Nouvelle fiche ».</summary>
    public static string NewSheet => Text(nameof(NewSheet));

    /// <summary>« Titre ».</summary>
    public static string NewSheetTitleLabel => Text(nameof(NewSheetTitleLabel));

    /// <summary>« Créer et écrire ».</summary>
    public static string NewSheetCreate => Text(nameof(NewSheetCreate));

    /// <summary>« Elle sera créée à la racine des fiches, et entre en révision aujourd'hui (J0). ».</summary>
    public static string NewSheetAtRoot => Text(nameof(NewSheetAtRoot));

    /// <summary>« Elle sera créée dans « {0} », et entre en révision aujourd'hui (J0). ».</summary>
    public static string NewSheetInOf(object folder) => Format("NewSheetIn", folder);

    /// <summary>« « X » a un texte en attente, et la fiche a changé depuis. ».</summary>
    public static string KeptChangedOf(object sheet) => Format("KeptChanged", sheet);

    /// <summary>« « X » a un texte en attente. » : la fiche est encore tenue par un autre programme.</summary>
    public static string KeptWaitingOf(object sheet) => Format("KeptWaiting", sheet);

    /// <summary>« « X » et une autre fiche ont un texte en attente. ».</summary>
    public static string KeptAndOneOf(object sheet) => Format("KeptAndOne", sheet);

    /// <summary>« « X » et 3 autres fiches ont un texte en attente. ».</summary>
    public static string KeptAndOthersOf(object sheet, object others) => Format("KeptAndOthers", sheet, others);

    /// <summary>« Le texte de « X », resté en attente à la fermeture, est maintenant enregistré. ».</summary>
    public static string KeptSavedOf(object sheet) => Format("KeptSaved", sheet);

    /// <summary>« Le texte de « X » et d'une autre fiche, resté en attente à la fermeture, est maintenant enregistré. ».</summary>
    public static string KeptSavedAndOneOf(object sheet) => Format("KeptSavedAndOne", sheet);

    /// <summary>« Le texte de « X » et de 3 autres fiches, resté en attente à la fermeture, est maintenant enregistré. ».</summary>
    public static string KeptSavedAndOthersOf(object sheet, object others) => Format("KeptSavedAndOthers", sheet, others);

    private static string Format(string name, params object[] values) => string.Format(CultureInfo.CurrentCulture, Text(name), values);

    private static string Text(string name) =>
        Resources.GetString(name, CultureInfo.CurrentUICulture) ?? throw new MissingManifestResourceException($"Texte « {name} » absent des ressources.");
}
