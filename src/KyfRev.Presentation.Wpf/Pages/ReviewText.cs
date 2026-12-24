using System.Globalization;
using System.Resources;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Textes de la révision d'une fiche ou d'un passage, ceux de la 0.x, lus dans les ressources (<c>Resources/ReviewText.resx</c>).</summary>
public static class ReviewText
{
    private static readonly ResourceManager Resources = new("KyfRev.Presentation.Wpf.Resources.ReviewText", typeof(ReviewText).Assembly);

    /// <summary>« La position de ce passage dans la fiche est à vérifier : le texte ci-dessus reste celui que vous aviez surligné. ».</summary>
    public static string AnchorNeedsReview => Text(nameof(AnchorNeedsReview));

    /// <summary>« La position de ce passage dans la fiche est introuvable : le texte ci-dessus reste celui que vous aviez surligné. ».</summary>
    public static string AnchorNotFound => Text(nameof(AnchorNotFound));

    /// <summary>« Archiver… ».</summary>
    public static string ArchiveAction => Text(nameof(ArchiveAction));

    /// <summary>« Archiver ».</summary>
    public static string ArchiveConfirm => Text(nameof(ArchiveConfirm));

    /// <summary>« Elle quitte les révisions actives mais reste consultable dans « Archives ». Rien n'est supprimé, et ses passages annotés gardent leur propre calendrier. ».</summary>
    public static string ArchiveMessage => Text(nameof(ArchiveMessage));

    /// <summary>« Archiver la fiche ? ».</summary>
    public static string ArchiveTitle => Text(nameof(ArchiveTitle));

    /// <summary>« Fiche archivée. Elle reste consultable dans « Archives ». ».</summary>
    public static string ArchivedMessage => Text(nameof(ArchivedMessage));

    /// <summary>« le … ».</summary>
    public static string ArchivedOnOf(object day) => Format("ArchivedOn", day);

    /// <summary>« Retour ».</summary>
    public static string Back => Text(nameof(Back));

    /// <summary>« Annuler ».</summary>
    public static string CancelDay => Text(nameof(CancelDay));

    /// <summary>« Reporter à une date… ».</summary>
    public static string ChoosePostponeDay => Text(nameof(ChoosePostponeDay));

    /// <summary>« Valider à une date passée… ».</summary>
    public static string ChooseValidationDay => Text(nameof(ChooseValidationDay));

    /// <summary>« Cette révision est prévue …. La valider au … fera repartir le calendrier de ce jour-là. ».</summary>
    public static string EarlyOnDayMessageOf(object due, object day) => Format("EarlyOnDayMessage", due, day);

    /// <summary>« Date du report ».</summary>
    public static string PostponeDay => Text(nameof(PostponeDay));

    /// <summary>« Reporter à cette date ».</summary>
    public static string PostponeOnThatDay => Text(nameof(PostponeOnThatDay));

    /// <summary>« Valider à cette date ».</summary>
    public static string ValidateOnThatDay => Text(nameof(ValidateOnThatDay));

    /// <summary>« … validée au …. Prochaine étape : …, …. ».</summary>
    public static string ValidatedOnDayOf(object step, object day, object next, object due) => Format("ValidatedOnDay", step, day, next, due);

    /// <summary>« Date de la révision ».</summary>
    public static string ValidationDay => Text(nameof(ValidationDay));

    /// <summary>« … cycle(s) terminé(s) ».</summary>
    public static string CyclesCompletedOf(object count) => Format("CyclesCompleted", count);

    /// <summary>« Définition ».</summary>
    public static string Definition => Text(nameof(Definition));

    /// <summary>« archivée ».</summary>
    public static string DefinitionArchivedStep => Text(nameof(DefinitionArchivedStep));

    /// <summary>« en retard de … j (prévue …) ».</summary>
    public static string DueLateOf(object days, object day) => Format("DueLate", days, day);

    /// <summary>« prévue … ».</summary>
    public static string DueOnOf(object day) => Format("DueOn", day);

    /// <summary>« prévue aujourd'hui ».</summary>
    public static string DueToday => Text(nameof(DueToday));

    /// <summary>« … j de retard » : l'échéance, dans la bande étroite.</summary>
    public static string CompactLateOf(object days) => Format("CompactLate", days);

    /// <summary>« aujourd'hui » : l'échéance, dans la bande étroite.</summary>
    public static string CompactToday => Text(nameof(CompactToday));

    /// <summary>« Révisée » : à la place de « Valider », dans la bande étroite, où il ne doit pas être plus large que lui.</summary>
    public static string ReviewedNarrow => Text(nameof(ReviewedNarrow));

    /// <summary>Ce que fait le bouton de l'étape, dans la bande étroite.</summary>
    public static string StepsToggleHelp => Text(nameof(StepsToggleHelp));

    /// <summary>« Valider J3 » : le bouton, dans la bande étroite.</summary>
    public static string ValidateShortOf(object step) => Format("ValidateShort", step);

    /// <summary>« Valider maintenant ».</summary>
    public static string EarlyConfirm => Text(nameof(EarlyConfirm));

    /// <summary>« Cette révision est prévue …. La valider maintenant fera repartir le calendrier d'aujourd'hui. ».</summary>
    public static string EarlyMessageOf(object day) => Format("EarlyMessage", day);

    /// <summary>« Réviser en avance ? ».</summary>
    public static string EarlyTitle => Text(nameof(EarlyTitle));

    /// <summary>« prochain rappel possible à partir du … ».</summary>
    public static string EligibleOnOf(object day) => Format("EligibleOn", day);

    /// <summary>« à revoir le …, veille de l'examen » : une fiche archivée, à la place du prochain rappel.</summary>
    public static string EveOnOf(object day) => Format("EveOn", day);

    /// <summary>« Veille d'examen » : la bande, à la place de l'étape attendue.</summary>
    public static string EveTitle => Text(nameof(EveTitle));

    /// <summary>« prévue aujourd'hui · Concours blanc » : l'échéance, puis l'examen.</summary>
    public static string EveDetailOf(object due, object exam) => Format("EveDetail", due, exam);

    /// <summary>« la fiche reste archivée » : en séance, la veille faite.</summary>
    public static string EveStaysArchived => Text(nameof(EveStaysArchived));

    /// <summary>« revient le …, veille de l'examen » : en séance, la dernière étape faite.</summary>
    public static string EveComesBackOf(object day) => Format("EveComesBack", day);

    /// <summary>« cycle terminé, fiche archivée ».</summary>
    public static string CycleEndedSheet => Text(nameof(CycleEndedSheet));

    /// <summary>« cycle terminé, passage archivé ».</summary>
    public static string CycleEndedPassage => Text(nameof(CycleEndedPassage));

    /// <summary>« Valider la révision ».</summary>
    public static string EveValidate => Text(nameof(EveValidate));

    /// <summary>« Valider » : le même bouton, dans la bande étroite.</summary>
    public static string EveValidateShort => Text(nameof(EveValidateShort));

    /// <summary>« La révision compte, et l'oubli est noté. La fiche reste archivée. ».</summary>
    public static string EveForgotHelp => Text(nameof(EveForgotHelp));

    /// <summary>« Révision de la veille enregistrée. La fiche reste archivée. ».</summary>
    public static string EveDone => Text(nameof(EveDone));

    /// <summary>« Oubli noté. La fiche reste archivée ; vous pouvez la reprendre à J0. ».</summary>
    public static string EveForgotDone => Text(nameof(EveForgotDone));

    /// <summary>« Exclure des rappels ».</summary>
    public static string ExcludeFromReminders => Text(nameof(ExcludeFromReminders));

    /// <summary>« Fiche exclue des rappels de consolidation. ».</summary>
    public static string Excluded => Text(nameof(Excluded));

    /// <summary>« exclue des rappels ».</summary>
    public static string ExcludedFromReminders => Text(nameof(ExcludedFromReminders));

    /// <summary>« Étape attendue ».</summary>
    public static string ExpectedStep => Text(nameof(ExpectedStep));

    /// <summary>« passage caché : … ».</summary>
    public static string HiddenPassageOf(object words) => Format("HiddenPassage", words);

    /// <summary>« … mots ».</summary>
    public static string HiddenWordsManyOf(object count) => Format("HiddenWordsMany", count);

    /// <summary>« … mot ».</summary>
    public static string HiddenWordsOneOf(object count) => Format("HiddenWordsOne", count);

    /// <summary>« Réinclure dans les rappels ».</summary>
    public static string IncludeInReminders => Text(nameof(IncludeInReminders));

    /// <summary>« Fiche réincluse dans les rappels de consolidation. ».</summary>
    public static string Included => Text(nameof(Included));

    /// <summary>« Autres actions de révision ».</summary>
    public static string MoreActions => Text(nameof(MoreActions));

    /// <summary>« Mon commentaire : ».</summary>
    public static string MyComment => Text(nameof(MyComment));

    /// <summary>« Prochaine étape ».</summary>
    public static string NextStep => Text(nameof(NextStep));

    /// <summary>« Ouverture du passage… ».</summary>
    public static string OpeningPassage => Text(nameof(OpeningPassage));

    /// <summary>« Ouverture de la fiche… ».</summary>
    public static string OpeningSheet => Text(nameof(OpeningSheet));

    /// <summary>« Passage ».</summary>
    public static string Passage => Text(nameof(Passage));

    /// <summary>« Passage archivé ».</summary>
    public static string PassageArchived => Text(nameof(PassageArchived));

    /// <summary>« archivé ».</summary>
    public static string PassageArchivedStep => Text(nameof(PassageArchivedStep));

    /// <summary>« Ce passage est introuvable. ».</summary>
    public static string PassageNotFound => Text(nameof(PassageNotFound));

    /// <summary>« Reporter de 3 jours ».</summary>
    public static string PostponeThreeDays => Text(nameof(PostponeThreeDays));

    /// <summary>« Reporter ».</summary>
    public static string Postpone => Text(nameof(Postpone));

    /// <summary>« Reporter à demain ».</summary>
    public static string PostponeTomorrow => Text(nameof(PostponeTomorrow));

    /// <summary>« … reportée au …. ».</summary>
    public static string PostponedOf(object step, object day) => Format("Postponed", step, day);

    /// <summary>« Rappelez-vous sa définition, puis vérifiez. ».</summary>
    public static string RecallDefinition => Text(nameof(RecallDefinition));

    /// <summary>« Rappelez-vous le passage surligné, puis vérifiez. ».</summary>
    public static string RecallPassage => Text(nameof(RecallPassage));

    /// <summary>« rappel en attente ».</summary>
    public static string ReminderPending => Text(nameof(ReminderPending));

    /// <summary>« Recommencer à J0… ».</summary>
    public static string RestartAction => Text(nameof(RestartAction));

    /// <summary>« Remettre en révision (J0) ».</summary>
    public static string RestartArchived => Text(nameof(RestartArchived));

    /// <summary>« Recommencer ».</summary>
    public static string RestartConfirm => Text(nameof(RestartConfirm));

    /// <summary>« Le cycle en cours du passage sera interrompu et un nouveau cycle commencera aujourd'hui. L'historique est conservé. ».</summary>
    public static string RestartPassageMessage => Text(nameof(RestartPassageMessage));

    /// <summary>« Un nouveau cycle commencera aujourd'hui pour ce passage. L'historique est conservé. » : son cycle est fini.</summary>
    public static string RestartEndedPassageMessage => Text(nameof(RestartEndedPassageMessage));

    /// <summary>« Le cycle en cours de la fiche sera interrompu et un nouveau cycle commencera aujourd'hui. L'historique est conservé. ».</summary>
    public static string RestartSheetMessage => Text(nameof(RestartSheetMessage));

    /// <summary>« Recommencer à J0 ? ».</summary>
    public static string RestartTitle => Text(nameof(RestartTitle));

    /// <summary>« Nouveau cycle : J0 validé aujourd'hui, … …. ».</summary>
    public static string RestartedOf(object step, object day) => Format("Restarted", step, day);

    /// <summary>« Révision ».</summary>
    public static string Review => Text(nameof(Review));

    /// <summary>« Révision du jour enregistrée ».</summary>
    public static string ReviewedToday => Text(nameof(ReviewedToday));

    /// <summary>« Révisée aujourd'hui » : à la place de « Valider », une fois la révision faite, hors séance.</summary>
    public static string ReviewedTodayShort => Text(nameof(ReviewedTodayShort));

    /// <summary>« J3 validée » : la bande, juste après la validation.</summary>
    public static string ValidatedTitleOf(object step) => Format("ValidatedTitle", step);

    /// <summary>« J3 : oubli noté » : la bande, juste après « J'avais oublié ».</summary>
    public static string ForgottenTitleOf(object step) => Format("ForgottenTitle", step);

    /// <summary>« prochaine : J7, lundi 30 novembre ».</summary>
    public static string NextOnOf(object step, object day) => Format("NextOn", step, day);

    /// <summary>« Voir dans la fiche ».</summary>
    public static string SeeInSheet => Text(nameof(SeeInSheet));

    /// <summary>« Fiche archivée ».</summary>
    public static string SheetArchived => Text(nameof(SheetArchived));

    /// <summary>« Fiche ».</summary>
    public static string SheetPage => Text(nameof(SheetPage));

    /// <summary>« Afficher la définition ».</summary>
    public static string ShowDefinition => Text(nameof(ShowDefinition));

    /// <summary>« Afficher le passage ».</summary>
    public static string ShowPassage => Text(nameof(ShowPassage));

    /// <summary>« … : validée le … ».</summary>
    public static string StepDoneOf(object step, object day) => Format("StepDone", step, day);

    /// <summary>« … : validée le … (… j en avance) ».</summary>
    public static string StepDoneEarlyOf(object step, object day, object days) => Format("StepDoneEarly", step, day, days);

    /// <summary>« … : validée le … (… j de retard) ».</summary>
    public static string StepDoneLateOf(object step, object day, object days) => Format("StepDoneLate", step, day, days);

    /// <summary>« … : étape attendue ».</summary>
    public static string StepExpectedOf(object step) => Format("StepExpected", step);

    /// <summary>« … : étape attendue, prévue … ».</summary>
    public static string StepExpectedOnOf(object step, object day) => Format("StepExpectedOn", step, day);

    /// <summary>« … : à venir ».</summary>
    public static string StepUpcomingOf(object step) => Format("StepUpcoming", step);

    /// <summary>« Étapes du cycle ».</summary>
    public static string Steps => Text(nameof(Steps));

    /// <summary>« Suspendre ».</summary>
    public static string SuspendAction => Text(nameof(SuspendAction));

    /// <summary>« Reprendre ».</summary>
    public static string ResumeAction => Text(nameof(ResumeAction));

    /// <summary>« L'élément garde son étape et son échéance, mais ne se présente plus à réviser tant qu'il n'est pas repris. ».</summary>
    public static string SuspendHelp => Text(nameof(SuspendHelp));

    /// <summary>« suspendue depuis le {0} : elle ne se présente plus à réviser ».</summary>
    public static string SuspendedSinceOf(object day) => Format("SuspendedSince", day);

    /// <summary>« Fiche suspendue. Elle attend dans « Suspendues », sur Aujourd'hui. ».</summary>
    public static string SuspendedSheet => Text(nameof(SuspendedSheet));

    /// <summary>« Passage suspendu. Il attend dans « Suspendues », sur Aujourd'hui. ».</summary>
    public static string SuspendedPassage => Text(nameof(SuspendedPassage));

    /// <summary>« Reprise à l'étape {0} : {1}. ».</summary>
    public static string ResumedOf(object step, object due) => Format("Resumed", step, due);

    /// <summary>Le curseur du zoom de la fiche, pour un lecteur d'écran.</summary>
    public const string SheetZoom = "Zoom de la fiche";

    /// <summary>Le bouton qui rétrécit la fiche.</summary>
    public const string SheetZoomOut = "Rétrécir la fiche";

    /// <summary>Le bouton qui agrandit la fiche.</summary>
    public const string SheetZoomIn = "Agrandir la fiche";

    /// <summary>« A4 portrait · marges de 2 cm » : le format, l'orientation, les marges.</summary>
    public const string PageSummary = "{0} {1} · marges de {2} cm";

    /// <summary>« Papier » : l'entrée de « ⋯ » et du volet du zoom qui ouvre le choix de la feuille (rangée 43G).</summary>
    public const string Paper = "Papier";

    /// <summary>Ce que fait le choix du papier : il vaut pour cette fiche.</summary>
    public const string PaperHelp = "Changer la feuille de cette fiche : son format et son sens.";

    /// <summary>« Feuille sans fin ».</summary>
    public const string PaperEndless = "Feuille sans fin";

    /// <summary>« Portrait », dans le choix du papier.</summary>
    public const string PaperPortrait = "Portrait";

    /// <summary>« Paysage », dans le choix du papier.</summary>
    public const string PaperLandscape = "Paysage";

    /// <summary>L'orientation en hauteur, dans la ligne d'état.</summary>
    public const string PagePortrait = "portrait";

    /// <summary>L'orientation en largeur, dans la ligne d'état.</summary>
    public const string PageLandscape = "paysage";

    /// <summary>La ligne d'état d'une fiche d'une seule page.</summary>
    public const string PageStatusOne = "{0} · 1 page";

    /// <summary>La ligne d'état d'une fiche de plusieurs pages.</summary>
    public const string PageStatusMany = "{0} · {1} pages";

    /// <summary>La page où l'on est, dans la barre d'état d'Écrire et de Lire (rangée 36B).</summary>
    public const string PagePosition = "Page {0} sur {1}";

    /// <summary>L'aide du numéro de page : un clic ouvre « Aller à la page ».</summary>
    public const string PagePositionHelp = "{0} : aller à une autre page";

    /// <summary>Le titre de la petite fenêtre qui va à une page.</summary>
    public const string GoToPageTitle = "Aller à la page";

    /// <summary>Après le numéro tapé : « sur 7 ».</summary>
    public const string GoToPageOf = "sur {0}";

    /// <summary>Le bouton qui y va.</summary>
    public const string GoToPageGo = "Aller";

    /// <summary>Ce que font les touches dans « Aller à la page ».</summary>
    public const string GoToPageHelp = "Entrée y va, Échap ferme.";

    /// <summary>Le champ du numéro, pour le lecteur d'écran.</summary>
    public const string GoToPageNumber = "Numéro de la page";

    /// <summary>Sous un bloc coupé par la fin d'une page.</summary>
    public const string PageContinues = "suite page suivante";

    /// <summary>Au-dessus d'un bloc qui reprend en haut d'une page.</summary>
    public const string PageContinued = "suite";

    /// <summary>Le bouton qui règle le zoom pour que la feuille tienne dans la largeur.</summary>
    public const string PageFitWidth = "Ajuster à la largeur";

    /// <summary>Le volet du pourcentage, en révision : le zoom, l'ajustement et le papier (rangée 43C).</summary>
    public const string ZoomFlyout = "Zoom et papier";

    /// <summary>Dans le menu « ⋯ » de la bande étroite : ouvre le même volet.</summary>
    public const string ZoomFlyoutInMenu = "Zoom et papier…";

    /// <summary>Dans le volet : montre ou cache le papier de la feuille.</summary>
    public const string ShowPaper = "Montrer le papier";

    /// <summary>Le pourcentage, qui ramène à 100 % d'un clic.</summary>
    public const string SheetZoomReset = "Revenir à 100 %";

    /// <summary>« En faire une note ».</summary>
    public static string MakeNoteAction => Text(nameof(MakeNoteAction));

    /// <summary>« La fiche reste dans le coffre, mais sort des révisions. « Mettre en révision » l'y remet. ».</summary>
    public static string MakeNoteHelp => Text(nameof(MakeNoteHelp));

    /// <summary>« Mettre en révision ».</summary>
    public static string PutInReviewAction => Text(nameof(PutInReviewAction));

    /// <summary>« Note : elle n'entre pas dans les révisions. ».</summary>
    public static string NoteStatus => Text(nameof(NoteStatus));

    /// <summary>« C'est maintenant une note : elle n'entre plus dans les révisions. ».</summary>
    public static string MadeNote => Text(nameof(MadeNote));

    /// <summary>« En révision à l'étape {0} : {1}. ».</summary>
    public static string PutInReviewOf(object step, object due) => Format("PutInReview", step, due);

    /// <summary>« J'avais oublié ».</summary>
    public static string Forgot => Text(nameof(Forgot));

    /// <summary>« La révision compte, et l'étape recule d'un cran au lieu d'avancer. ».</summary>
    public static string ForgotHelp => Text(nameof(ForgotHelp));

    /// <summary>« … revue, oubli noté. Elle reviendra à l'étape …, …. ».</summary>
    public static string ForgotDoneOf(object done, object step, object day) => Format("ForgotDone", done, step, day);

    /// <summary>« Valider la révision … ».</summary>
    public static string ValidateOf(object step) => Format("Validate", step);

    /// <summary>« … validée. Prochaine étape : …, …. ».</summary>
    public static string ValidatedOf(object done, object step, object day) => Format("Validated", done, step, day);

    /// <summary>« … validée : cycle terminé. Le passage est archivé. ».</summary>
    public static string ValidatedLastPassageOf(object done) => Format("ValidatedLastPassage", done);

    /// <summary>« … validée : cycle terminé. La fiche est archivée ; elle reviendra le …, veille de l'examen. ».</summary>
    public static string ValidatedLastSheetEveOf(object done, object day) => Format("ValidatedLastSheetEve", done, day);

    /// <summary>« … validée : cycle terminé. La fiche est archivée ; un rappel de consolidation viendra dans deux mois. ».</summary>
    public static string ValidatedLastSheetOf(object done) => Format("ValidatedLastSheet", done);

    /// <summary>« Revoir toute la fiche ? ».</summary>
    public static string EntirelyTitle => Text(nameof(EntirelyTitle));

    /// <summary>« Elle redevient active : … ».</summary>
    public static string EntirelyMessage => Text(nameof(EntirelyMessage));

    /// <summary>« Remettre en révision ».</summary>
    public static string EntirelyConfirm => Text(nameof(EntirelyConfirm));

    /// <summary>« La fiche est de nouveau en révision : J1 …. ».</summary>
    public static string EntirelyDoneOf(object day) => Format("EntirelyDone", day);

    /// <summary>« Annuler ».</summary>
    public static string CancelMarking => Text(nameof(CancelMarking));

    /// <summary>« Terminer ».</summary>
    public static string FinishMarking => Text(nameof(FinishMarking));

    /// <summary>« Fiche connue : elle reste archivée. ».</summary>
    public static string KnownDone => Text(nameof(KnownDone));

    /// <summary>« Remis à J0 ».</summary>
    public static string Marked => Text(nameof(Marked));

    /// <summary>« 1 passage marqué ».</summary>
    public static string MarkedOneOf(object count) => Format("MarkedOne", count);

    /// <summary>« 2 passages marqués ».</summary>
    public static string MarkedManyOf(object count) => Format("MarkedMany", count);

    /// <summary>« Remettre à J0 ».</summary>
    public static string MarkPassage => Text(nameof(MarkPassage));

    /// <summary>« Prochain rappel possible à partir du …. ».</summary>
    public static string NextReminderOf(object day) => Format("NextReminder", day);

    /// <summary>« Aucun passage marqué ».</summary>
    public static string NoMarkTitle => Text(nameof(NoMarkTitle));

    /// <summary>« « Certains points sont à revoir » demande … ».</summary>
    public static string NoMarkMessage => Text(nameof(NoMarkMessage));

    /// <summary>« Passage remis à J0 : à revoir dès demain. ».</summary>
    public static string PassageMarked => Text(nameof(PassageMarked));

    /// <summary>« Fiche à revoir entièrement… ».</summary>
    public static string ReminderEntirely => Text(nameof(ReminderEntirely));

    /// <summary>« Fiche archivée le …. Relisez-la, puis dites ce qu'il en reste. ».</summary>
    public static string ReminderIntroOf(object day) => Format("ReminderIntro", day);

    /// <summary>« Fiche connue ».</summary>
    public static string ReminderKnown => Text(nameof(ReminderKnown));

    /// <summary>« Remettez à J0 les passages à revoir… ».</summary>
    public static string ReminderMarking => Text(nameof(ReminderMarking));

    /// <summary>« Cette fiche n'a aucun passage annoté. ».</summary>
    public static string ReminderNoPassage => Text(nameof(ReminderNoPassage));

    /// <summary>« Certains points sont à revoir ».</summary>
    public static string ReminderSomePoints => Text(nameof(ReminderSomePoints));

    /// <summary>« Rappel de consolidation ».</summary>
    public static string ReminderTitle => Text(nameof(ReminderTitle));

    /// <summary>« 1 passage à revoir dès demain (J1). La fiche reste archivée. ».</summary>
    public static string SomeDoneOneOf(object count) => Format("SomeDoneOne", count);

    /// <summary>« 2 passages à revoir dès demain (J1). La fiche reste archivée. ».</summary>
    public static string SomeDoneManyOf(object count) => Format("SomeDoneMany", count);

    private static string Format(string name, params object[] values) => string.Format(CultureInfo.CurrentCulture, Text(name), values);

    private static string Text(string name) =>
        Resources.GetString(name, CultureInfo.CurrentUICulture) ?? throw new MissingManifestResourceException($"Texte « {name} » absent des ressources.");
}
