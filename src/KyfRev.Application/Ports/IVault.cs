using System.Collections.Immutable;
using KyfRev.Application.Model;
using KyfRev.Domain.Calendar;
using KyfRev.Domain.Reviews;

namespace KyfRev.Application.Ports;

/// <summary>
/// Le coffre ouvert, tel que les cas d'usage le voient. Chaque refus est une
/// <see cref="OperationException"/> qui porte le message de la version 0.x. Le fermer libère son
/// verrou.
/// </summary>
public interface IVault :
    IDisposable,
    ISheetStore,
    ISearchStore,
    ISheetEditor,
    IFolderStore,
    ITrashStore,
    IReviewStore,
    IAnnotationStore,
    IReminderStore,
    IExamStore,
    ISettingsStore,
    IHealthStore,
    IBackupWriter,
    IExporter,
    ITemplateStore,
    IQuoteStore,
    ISchemaStore,
    IExtensionDataStore,
    IRootNoteStore
{
    /// <summary>Dossier du coffre.</summary>
    string Root { get; }

    /// <summary>Identifiant du coffre (<c>coffre.json</c>) : graine des tirages du jour.</summary>
    string Id { get; }

    /// <summary>Ouvert en lecture seule, parce qu'un autre poste l'a ouvert : rien ne s'y écrit.</summary>
    bool IsReadOnly { get; }

    /// <summary>
    /// Le dossier du coffre est toujours là : faux quand son disque a été débranché, ou son partage réseau coupé. Ne sert qu'à
    /// comprendre un échec ; il se lit sur le disque, de n'importe quel fil, et même une fois le coffre fermé.
    /// </summary>
    bool IsReachable { get; }

    /// <summary>
    /// Ce poste a toujours le coffre ouvert : il le redit (rien en lecture seule), et rend les autres postes qui l'ont
    /// ouvert, dans un dossier synchronisé.
    /// </summary>
    IReadOnlyList<OtherComputer> Heartbeat(DateTimeOffset now);

    /// <summary>
    /// Relit ce que la synchronisation vient de changer sur le disque (<paramref name="paths"/>, relatifs au dossier du
    /// coffre, ou <see cref="IDiskWatcher.Everything"/>) : le suivi changé ailleurs est repris sans perdre une révision faite
    /// ici, et les fiches dont le texte a changé sont nommées pour que la vue qui les montre les relise.
    /// </summary>
    DiskChanges Reread(IReadOnlyList<string> paths);
}

/// <summary>Fiches : création, lecture, titre, étiquettes, rangement, adoption, import et partage.</summary>
public interface ISheetStore
{
    /// <summary>Crée une fiche dans <paramref name="folder"/> (relatif à <c>fiches/</c>, rien : la racine) ; sa création vaut J0.</summary>
    /// <returns>Son identifiant.</returns>
    string CreateSheet(string? folder, string title, string body, Moment now);

    /// <summary>Ouvre une fiche présente pour la lire ou la réviser.</summary>
    OpenedSheet OpenSheet(string id, DateOnly day);

    /// <summary>Identifiant de la fiche située à <paramref name="path"/> (chemin dans le coffre) ; rien s'il n'y en a pas.</summary>
    string? SheetIdAt(string path);

    /// <summary>Toutes les fiches, par dossier puis par titre.</summary>
    IReadOnlyList<VaultSheet> SheetList();

    /// <summary>Les fiches qui mènent à la fiche <paramref name="id"/>, par titre.</summary>
    /// <exception cref="OperationCanceledException">La demande a été annulée.</exception>
    IReadOnlyList<Backlink> Backlinks(string id, CancellationToken cancellation);

    /// <summary>Le début de la fiche située à <paramref name="path"/> (chemin dans le coffre) ; rien s'il n'y en a pas.</summary>
    SheetPreview? PreviewOf(string path, DateOnly day);

    /// <summary>Le glossaire : les définitions hors corbeille, par dossier, puis par terme.</summary>
    IReadOnlyList<VaultDefinition> Definitions(DateOnly day);

    /// <summary>Change le titre : en-tête mis à jour, fichier renommé, liens réécrits.</summary>
    void ChangeTitle(string id, string title, Moment now);

    /// <summary>Remplace les étiquettes ; rend celles réellement enregistrées.</summary>
    IReadOnlyList<string> SetTags(string id, IReadOnlyList<string> tags, Moment now);

    /// <summary>Range la fiche dans <paramref name="folder"/> (rien : la racine).</summary>
    void MoveSheet(string id, string? folder, Moment now);

    /// <summary>Adopte un fichier <c>.md</c> sans identifiant (« Suivre cette fiche ») ; ce jour vaut J0.</summary>
    /// <returns>Son identifiant.</returns>
    string TrackFile(string path, Moment now);

    /// <summary>Importe un dossier de notes dans <c>fiches/&lt;nom&gt;</c>.</summary>
    ImportReport ImportFolder(string source, string name, bool track, Moment now);

    /// <summary>
    /// « Ajouter au coffre… » (rangée 35C) : copie le fichier <paramref name="source"/>, pris hors du coffre, dans
    /// <paramref name="folder"/> (relatif à <c>fiches/</c>, rien : la racine), avec ses images si on le veut, en fiche de
    /// révision ou en simple note. Copié, l'original n'est pas touché ; déplacé (<paramref name="move"/>), c'est lui qui entre.
    /// </summary>
    OutsideFileAdded AddOutsideFile(string source, string? folder, bool withImages, bool asNote, bool move, Moment now);

    /// <summary>Écrit la fiche au format demandé dans un dossier hors du coffre ; rend le fichier écrit.</summary>
    string ShareSheet(string id, ShareFormat format, string folder, string? content);

    /// <summary>Écrit le PDF de la fiche, préparé par l'interface, dans un dossier hors du coffre ; rend le fichier écrit.</summary>
    string ShareSheetAsPdf(string id, string folder, ReadOnlyMemory<byte> pdf);

    /// <summary>Une page préparée pour le partage, ses images du coffre intégrées : rien d'autre n'en sort.</summary>
    string EmbedSharedImages(string page);
}

/// <summary>
/// Recherche dans le coffre : une lecture de bout en bout, par le stockage du coffre, en clair comme chiffré. Aucun index
/// n'est écrit, et rien de ce qui est cherché ou trouvé ne quitte le coffre. Annulée, une recherche rend ce qu'elle a déjà trouvé.
/// </summary>
public interface ISearchStore
{
    /// <summary>Les fiches qui contiennent tous les mots, dans leur titre, leurs étiquettes ou leur texte, par identifiant.</summary>
    IReadOnlyList<SheetHit> SearchSheets(string query, CancellationToken cancellationToken);

    /// <summary>Les passages et les définitions hors corbeille qui contiennent tous les mots, par titre de fiche, puis par terme ; rien sans mot.</summary>
    IReadOnlyList<AnnotationHit> SearchAnnotations(string query, CancellationToken cancellationToken);

    /// <summary>Les citations hors corbeille qui contiennent tous les mots, par auteur, puis par texte ; rien sans mot.</summary>
    IReadOnlyList<QuoteHit> SearchQuotes(string query, CancellationToken cancellationToken);
}

/// <summary>Édition : enregistrement avec détection de conflit, versions, ressources.</summary>
public interface ISheetEditor
{
    /// <summary>Enregistre le corps (l'en-tête est conservé), sauf si la fiche a changé depuis sa lecture.</summary>
    SaveResult SaveBody(string id, string body, string expectedFingerprint, ulong session, Moment now);

    /// <summary>
    /// Ajoute une note prise à la volée à la fiche « Boîte de réception », créée et suspendue au besoin ; rend son
    /// identifiant.
    /// </summary>
    string CaptureToInbox(string text, Moment now);

    /// <summary>Range un texte dans les versions de la fiche, sans toucher au fichier.</summary>
    void KeepAsVersion(string id, string body, Moment now);

    /// <summary>
    /// Garde à part, dans le coffre, un texte qui n'a pas pu être enregistré dans sa fiche, avec l'empreinte dont il est parti.
    /// La fiche n'est pas touchée ; un texte déjà gardé pour elle est remplacé, et va d'abord dans ses versions si ce n'est ni celui
    /// que cette session a gardé, ni <paramref name="known"/>, que l'écriture connaît.
    /// </summary>
    void KeepApart(string id, string body, string fingerprint, Moment now, string? known = null);

    /// <summary>Vrai si ce texte est bien gardé à part, relu sur le disque, et que la prochaine ouverture saura le rendre à sa fiche.</summary>
    bool HoldsKept(string id, string body, string fingerprint);

    /// <summary>Efface le texte gardé à part de la fiche : il est enregistré, ou il n'y a plus rien à en garder.</summary>
    void ForgetKept(string id, string? known = null);

    /// <summary>
    /// Écarte un texte de la fiche : il va dans ses versions, et ce qui en était gardé à part est effacé, pour ne pas revenir.
    /// </summary>
    void SetKeptAside(string id, string body, Moment now, string? known = null);

    /// <summary>
    /// À l'ouverture : chaque texte gardé à part dont la fiche n'a pas changé est enregistré (l'ancien va dans les versions) ;
    /// les autres restent gardés, et sont rendus.
    /// </summary>
    KeptReturn ReturnKept(Moment now);

    /// <summary>Les textes gardés à part qui attendent encore, du plus récent au plus ancien.</summary>
    IReadOnlyList<KeptText> KeptToChoose();

    /// <summary>Versions gardées, de la plus récente à la plus ancienne.</summary>
    IReadOnlyList<SheetVersion> Versions(string id);

    /// <summary>Corps d'une version.</summary>
    string ReadVersion(string id, string name);

    /// <summary>Remet une version, sauf si la fiche a changé depuis sa lecture.</summary>
    SaveResult RestoreVersion(string id, string name, string expectedFingerprint, Moment now);

    /// <summary>Copie une ressource à côté de la fiche ; rend le lien relatif à insérer.</summary>
    string AddResource(string id, string name, ReadOnlySpan<byte> content);

    /// <summary>Contenu d'une ressource du dossier des fiches (une image), pour l'affichage.</summary>
    byte[] ReadResource(string path);
}

/// <summary>Dossiers de fiches.</summary>
public interface IFolderStore
{
    /// <summary>Dossiers, relatifs à <c>fiches/</c>.</summary>
    IReadOnlyList<string> Folders();

    /// <summary>Crée un dossier ; rend son chemin.</summary>
    string CreateFolder(string folder);

    /// <summary>Renomme ou déplace un dossier, ses fiches et leurs liens ; rend son nouveau chemin.</summary>
    string MoveFolder(string folder, string destination, Moment now);
}

/// <summary>Corbeille : rien n'y est jamais purgé, tout se restaure.</summary>
public interface ITrashStore
{
    /// <summary>Met une fiche, ses ressources, son suivi et ses annotations à la corbeille.</summary>
    void TrashSheet(string id, Moment now);

    /// <summary>Remet une fiche de la corbeille à sa place (ou à côté).</summary>
    void RestoreSheet(string id, Moment now);

    /// <summary>Fiches à la corbeille.</summary>
    IReadOnlyList<TrashedSheet> TrashedSheets();

    /// <summary>Met un dossier entier à la corbeille ; rend le nombre de fiches rangées.</summary>
    int TrashFolder(string folder, Moment now);

    /// <summary>Annotations à la corbeille, les plus récentes d'abord.</summary>
    IReadOnlyList<TrashedAnnotation> TrashedAnnotations();

    /// <summary>Efface pour de bon une fiche déjà à la corbeille, avec ses images, son suivi et ses annotations.</summary>
    void PurgeSheet(string id);

    /// <summary>Efface pour de bon un dossier et tout ce qu'il contient ; rend le nombre de fiches effacées.</summary>
    int PurgeFolder(string folder, Moment now);
}

/// <summary>Méthode des J d'une fiche ou d'un passage.</summary>
public interface IReviewStore
{
    /// <summary>
    /// Valide la révision attendue (une seule par élément et par jour). <paramref name="reviewDate"/> antidate la
    /// révision (« je l'ai révisée hier ») ; rien : aujourd'hui. Avec <see cref="ReviewRecall.Forgotten"/>, l'étape
    /// recule d'un cran au lieu d'avancer. <paramref name="confidence"/>, dit avant de voir (rangée 32D), s'inscrit dans
    /// la révision sans rien changer au calendrier.
    /// </summary>
    ReviewOutcome ValidateReview(ItemKind kind, string id, Moment now, DateOnly? reviewDate = null, ReviewRecall recall = ReviewRecall.Remembered, ReviewConfidence? confidence = null);

    /// <summary>Reporte l'échéance au jour <paramref name="newDueDate"/>.</summary>
    void Postpone(ItemKind kind, string id, Moment now, DateOnly newDueDate);

    /// <summary>Recommence le cycle à J0, avec la séquence du coffre.</summary>
    void Restart(ItemKind kind, string id, Moment now);

    /// <summary>Suspend un élément actif : il garde son étape et son échéance, mais ne se présente plus à réviser.</summary>
    void Suspend(ItemKind kind, string id, Moment now);

    /// <summary>Reprend un élément suspendu, là où il en était.</summary>
    void ResumeReview(ItemKind kind, string id);

    /// <summary>Fait d'une fiche active une simple note, tenue hors des révisions.</summary>
    void MakeNote(string id, Moment now);

    /// <summary>Met une note en révision : à J0 si elle n'a jamais été révisée, sinon là où elle en était.</summary>
    void PutInReview(string id, Moment now);

    /// <summary>Archive une fiche à la main.</summary>
    void ArchiveSheet(string id, Moment now);

    /// <summary>Où en est l'élément, au jour donné.</summary>
    ReviewState ReviewStateOf(ItemKind kind, string id, DateOnly day);

    /// <summary>Tableau de bord du jour donné.</summary>
    Dashboard Dashboard(DateOnly day);

    /// <summary>
    /// Tableau de bord du jour donné ; sans <paramref name="countsDisk"/>, ses problèmes de santé laissent de côté ceux
    /// qu'il faut chercher sur le disque (<see cref="DiskProblems"/>).
    /// </summary>
    Dashboard Dashboard(DateOnly day, bool countsDisk);

    /// <summary>
    /// Les problèmes de santé qu'il faut chercher sur le disque : liens cassés, copies en conflit, fichiers d'un coffre chiffré
    /// revenus à une version plus ancienne.
    /// </summary>
    int DiskProblems();

    /// <summary>Statistiques de régularité au jour donné.</summary>
    Statistics Statistics(DateOnly day);

    /// <summary>L'historique de toutes les révisions au jour donné, pour les mesures de la révision (rangée 32) ; rien n'est écrit.</summary>
    ReviewHistory ReviewHistory(DateOnly day);

    /// <summary>La forme d'une fiche présente, lue dans son texte ; rien si elle ne se lit pas.</summary>
    SheetShape? SheetShapeOf(string id);

    /// <summary>Les parties d'une fiche présente, et celles qui ne peuvent pas la quitter (rangée 32B).</summary>
    ImmutableArray<SheetSplitPart> SplitPlanOf(string id);

    /// <summary>Fait une fiche de chacune des parties données, qui garde l'étape de la fiche ; rend leurs identifiants.</summary>
    ImmutableArray<string> SplitSheet(string id, IReadOnlyCollection<int> moved, Moment now);

    /// <summary>Fait une fiche de chaque groupe de parties, avec son titre et son dossier, qui garde l'étape (rangée 48B) ; rend leurs identifiants.</summary>
    ImmutableArray<string> SplitSheetInto(string id, IReadOnlyList<SheetSplitGroup> groups, Moment now);
}

/// <summary>Passages annotés et définitions.</summary>
public interface IAnnotationStore
{
    /// <summary>Surligne un passage (commentaire facultatif) ; sa création vaut J0.</summary>
    string CreateAnnotation(string sheetId, Anchor anchor, string? comment, Moment now);

    /// <summary>Pose une définition sur un passage ; sa création vaut J0.</summary>
    string CreateDefinition(string sheetId, Anchor anchor, Definition definition, Moment now);

    /// <summary>Change le terme ou l'explication d'une définition.</summary>
    void ModifyDefinition(string id, Definition definition, Moment now);

    /// <summary>Marque le terme d'une définition dans toutes les fiches, ou seulement à sa place ; l'historique ne change pas.</summary>
    void MarkDefinitionEverywhere(string id, bool everywhere);

    /// <summary>Change ou retire le commentaire.</summary>
    void ModifyComment(string id, string? comment, Moment now);

    /// <summary>Enregistre un ancrage recalculé.</summary>
    void Reanchor(string id, Anchor anchor, AnchorState state, Moment now);

    /// <summary>Passage changé par l'utilisateur ; <paramref name="restart"/> repart de J0.</summary>
    void ModifyPassage(string id, Anchor anchor, bool restart, Moment now);

    /// <summary>Met une annotation à la corbeille.</summary>
    void TrashAnnotation(string id, Moment now);

    /// <summary>Remet une annotation de la corbeille.</summary>
    void RestoreAnnotation(string id, Moment now);

    /// <summary>Efface pour de bon une annotation déjà à la corbeille.</summary>
    void PurgeAnnotation(string id);
}

/// <summary>Rappels de consolidation.</summary>
public interface IReminderStore
{
    /// <summary>Enregistre la réponse à un rappel.</summary>
    void HandleReminder(string sheetId, ReminderOutcome outcome, Moment now);

    /// <summary>Exclut une fiche archivée des rappels, ou l'y réinclut.</summary>
    void IncludeInReminders(string sheetId, bool include, Moment now);

    /// <summary>Tirage du jour, fait une seule fois par jour.</summary>
    DayPreparation PrepareDay(Moment now);

    /// <summary>Fiches archivées, les plus récemment archivées d'abord.</summary>
    IReadOnlyList<ArchivedSheetEntry> Archives(DateOnly day);
}

/// <summary>Examens par dossier.</summary>
public interface IExamStore
{
    /// <summary>Fixe ou remplace l'examen d'un dossier (vide : tout le coffre).</summary>
    void DefineExam(string folder, string name, DateOnly day);

    /// <summary>Retire l'examen d'un dossier ; les calendriers ne changent pas.</summary>
    void WithdrawExam(string folder);

    /// <summary>Ramène avant l'examen les échéances qui tombent après ; rend leur nombre.</summary>
    int TightenBeforeExam(string folder, Moment now);

    /// <summary>Remet en révision les fiches archivées du dossier d'un examen ; rend leur nombre.</summary>
    int RestartArchivedBeforeExam(string folder, Moment now);

    /// <summary>
    /// Étale un retard sur les jours suivants, ou libère des jours de pause. Sans <paramref name="apply"/>, rien n'est
    /// écrit : c'est le plan. Appliqué, chaque échéance déplacée est un report ordinaire.
    /// </summary>
    SpreadPlan SpreadDueDates(SpreadRequest request, Moment now, bool apply);
}

/// <summary>Réglages du coffre.</summary>
public interface ISettingsStore
{
    /// <summary>Réglages tels que l'écran Paramètres les montre.</summary>
    VaultPreferences Preferences { get; }

    /// <summary>Enregistre les réglages, après vérification.</summary>
    void ChangePreferences(VaultPreferences preferences);
}

/// <summary>Santé du coffre et réparations.</summary>
public interface IHealthStore
{
    /// <summary>Rapport complet, liens cassés compris.</summary>
    HealthDetails HealthDetails();

    /// <summary>Analyse complète du coffre.</summary>
    void Analyze(Moment now);

    /// <summary>Recrée le suivi d'un fichier qui porte un identifiant sans fichier de suivi ; rend l'identifiant.</summary>
    string RecreateTracking(string path, Moment now);

    /// <summary>
    /// Garde comme dernière version d'un fichier revenu à une version plus ancienne (voir
    /// <see cref="HealthDetails.OlderVersions"/>) celle qui est sur le disque : le coffre chiffré cesse de le signaler.
    /// </summary>
    void KeepCurrentVersion(string path);

    /// <summary>Doublon : <paramref name="original"/> garde l'identifiant, les copies en reçoivent un neuf ; rend ceux-ci.</summary>
    IReadOnlyList<string> KeepOriginal(string id, string original, Moment now);

    /// <summary>Recopie une fiche manquante depuis une sauvegarde ; rend le chemin où elle a été remise.</summary>
    string RestoreSheetFromBackup(string id, string backup, Moment now);

    /// <summary>Lit une fiche et sa copie de conflit, située à <paramref name="copyPath"/>, pour les fusionner.</summary>
    SheetConflict ReadSheetConflict(string copyPath);

    /// <summary>
    /// Écrit la fiche fusionnée <paramref name="merged"/>, si aucune des deux copies n'a changé depuis leur lecture ; la fiche
    /// garde son identifiant et son suivi, la copie et la fiche d'avant vont dans la corbeille.
    /// </summary>
    SheetMergeDone MergeSheetConflict(string copyPath, string merged, string hereFingerprint, string copyFingerprint, Moment now);

    /// <summary>Fusionne seuls les suivis en conflit qui peuvent l'être sans rien perdre ; rend ce qui a été fusionné.</summary>
    IReadOnlyList<MergedTrackingNotice> MergeTrackingCopies(Moment now);

    /// <summary>Garde la copie de conflit d'un schéma ou d'une citation (<paramref name="keepCopy"/>), ou l'original ; l'autre va dans la corbeille.</summary>
    string KeepConflictSide(string copyPath, bool keepCopy, Moment now);

    /// <summary>Défait un conflit réglé : ce qu'il avait mis dans la corbeille reprend sa place.</summary>
    void UndoSettledConflict(string record, Moment now);

    /// <summary>Les conflits réglés qui se défont encore, les plus récents d'abord.</summary>
    IReadOnlyList<SettledConflict> SettledConflicts();
}

/// <summary>Sauvegarde du coffre ouvert.</summary>
public interface IBackupWriter
{
    /// <summary>Sauvegarde tout le coffre dans <paramref name="folder"/>, hors du coffre, puis la vérifie.</summary>
    BackupFile Backup(string folder, DateTime timestamp);
}

/// <summary>Exports, écrits hors du coffre sans jamais rien écraser.</summary>
public interface IExporter
{
    /// <summary>Écrit l'export dans <paramref name="folder"/> ; rend les fichiers créés.</summary>
    IReadOnlyList<string> Export(ExportKind kind, string folder, DateTime timestamp, TimeZoneInfo zone);
}

/// <summary>Modèles de fiche.</summary>
public interface ITemplateStore
{
    /// <summary>Modèles du coffre, puis les intégrés.</summary>
    IReadOnlyList<SheetTemplate> Templates();

    /// <summary>Corps d'une nouvelle fiche d'après un modèle (vide s'il est inconnu).</summary>
    string TemplateBody(string name, string title, string folder, DateOnly day);

    /// <summary>Enregistre le corps d'une fiche comme modèle du coffre ; rend le nom retenu.</summary>
    string SaveAsTemplate(string id, string name);
}

/// <summary>Une note posée à la racine du coffre, hors des fiches : son nom et son texte.</summary>
/// <param name="Name">Le nom du fichier.</param>
/// <param name="Text">Son texte.</param>
public sealed record RootNote(string Name, string Text);

/// <summary>
/// Les notes posées à la racine du coffre, hors des fiches : <c>Aujourd'hui.md</c> (rangée 35D) et ses copies de conflit. Ce ne
/// sont pas des fiches : ni suivi, ni révision.
/// </summary>
public interface IRootNoteStore
{
    /// <summary>Le coffre est chiffré : une note écrite à sa racine le serait en clair, à côté de lui.</summary>
    bool IsEncrypted { get; }

    /// <summary>
    /// Les fichiers Markdown de la racine dont le nom commence par <paramref name="prefix"/>, sans égard à la casse, par nom ;
    /// ceux qui ne se lisent pas sont passés.
    /// </summary>
    IReadOnlyList<RootNote> RootNotes(string prefix);

    /// <summary>Écrit, ou remplace, le fichier <paramref name="name"/> à la racine, en UTF-8, d'un coup.</summary>
    void WriteRootNote(string name, string text);
}

/// <summary>Données des extensions dans le coffre : le coffre ne connaît pas leur contenu.</summary>
public interface IExtensionDataStore
{
    /// <summary>Les données d'une extension, en JSON ; rien si elle n'en a pas.</summary>
    string? ExtensionData(string id);

    /// <summary>Remplace les données d'une extension : du JSON valide, 1 Mo au plus.</summary>
    void SaveExtensionData(string id, string json);

    /// <summary>Le journal de ce qu'une extension a écrit dans le coffre, une ligne JSON par écriture ; rien s'il est vide.</summary>
    string? ExtensionJournal(string id);

    /// <summary>Ajoute une ligne au journal d'une extension ; les plus anciennes partent au-delà de mille.</summary>
    void AppendExtensionJournal(string id, string line);
}

/// <summary>Schémas réseau du coffre (module Schémas réseau) : le coffre ne connaît pas leur modèle.</summary>
public interface ISchemaStore
{
    /// <summary>Les schémas lisibles, par titre, avec les fiches qui les insèrent.</summary>
    IReadOnlyList<SchemaSummary> Schemas();

    /// <summary>Les schémas archivés et ceux de la corbeille, par titre.</summary>
    IReadOnlyList<SchemaSummary> SchemasAside();

    /// <summary>Range un schéma : l'archive, le met à la corbeille, ou le remet dans la liste. Rien n'est effacé.</summary>
    void MoveSchema(string id, SchemaPlace place);

    /// <summary>Lit un schéma.</summary>
    SchemaDocument ReadSchema(string id);

    /// <summary>Crée un schéma (nouveau, importé) : vérifié, il reçoit un identifiant neuf.</summary>
    SchemaDocument CreateSchema(string text);

    /// <summary>Enregistre un schéma, s'il est toujours celui qui a été lu ; sinon, rend ce qu'il est devenu.</summary>
    SaveResult SaveSchema(string id, string text, string expectedFingerprint);

    /// <summary>Copie indépendante d'un schéma, titrée « … (copie) ».</summary>
    SchemaDocument DuplicateSchema(string id);

    /// <summary>Écrit un export (JSON, SVG, PNG, CSV, draw.io, bibliothèque draw.io ou configuration en texte) hors du coffre, sans rien écraser ; rend le fichier créé.</summary>
    string ExportSchema(string folder, string name, string extension, ReadOnlySpan<byte> content);

    /// <summary>Écrit la page web du dossier technique d'un schéma (35A) hors du coffre, sans rien écraser ; rend le fichier créé.</summary>
    string ExportSchemaPage(string folder, string title, ReadOnlySpan<byte> html);

    /// <summary>
    /// Écrit le dossier technique d'un schéma en Markdown (35A) dans un nouveau dossier hors du coffre : le texte et ses images
    /// PNG (« images/schema-1.png »…) ; rien n'est écrasé. Rend le dossier créé.
    /// </summary>
    string ExportSchemaDossier(string folder, string title, string markdown, IReadOnlyList<KeyValuePair<string, byte[]>> images);

    /// <summary>Lit un fichier choisi pour l'import : rien n'est écrit dans le coffre.</summary>
    string ReadSchemaToImport(string path);

    /// <summary>Les modèles de schéma de l'utilisateur, par nom : rangés à part, ils ne sont pas des schémas du coffre.</summary>
    IReadOnlyList<SchemaDocument> SchemaTemplates();

    /// <summary>Enregistre un modèle de schéma : vérifié comme un schéma, il reçoit un identifiant neuf.</summary>
    SchemaDocument CreateSchemaTemplate(string text);

    /// <summary>Retire un modèle de schéma : il n'est plus proposé ; son fichier est rangé à part, pas effacé.</summary>
    void SetSchemaTemplateAside(string id);

    /// <summary>Les configurations jointes à un équipement d'un schéma, de la plus récente à la plus ancienne.</summary>
    IReadOnlyList<SchemaConfig> SchemaConfigs(string schemaId, string deviceId);

    /// <summary>Joint une configuration à un équipement : un nouveau fichier texte, daté ; rien n'est jamais remplacé.</summary>
    SchemaConfig AttachSchemaConfig(string schemaId, string deviceId, string label, string origin, string text, DateTime at);

    /// <summary>Le texte d'une configuration jointe.</summary>
    string ReadSchemaConfig(string schemaId, string deviceId, string name);

    /// <summary>Lit un fichier texte choisi pour être joint comme configuration : rien n'est écrit ici.</summary>
    string ReadConfigToAttach(string path);

    /// <summary>
    /// Ajoute une image de schéma (37C) dans <c>schemas/images/</c>, nommée d'après <paramref name="wanted"/> ; rien n'est
    /// remplacé. Rend son nom. Seuls des PNG, JPEG et SVG sans script sont acceptés.
    /// </summary>
    string AddSchemaImage(string wanted, byte[] bytes);

    /// <summary>Lit une image de schéma : son type MIME et ses octets.</summary>
    (string Type, byte[] Bytes) ReadSchemaImage(string name);

    /// <summary>Lit une image choisie pour un schéma (PNG, JPEG, SVG), vérifiée : rien n'est écrit ici.</summary>
    byte[] ReadImageToAdd(string path);

    /// <summary>Lit un fichier Visio (.vsdx) choisi pour l'import (37B), au plus 32 Mo : rien n'est écrit dans le coffre.</summary>
    byte[] ReadVisioToImport(string path);
}

/// <summary>Citations du coffre (module Citations).</summary>
public interface IQuoteStore
{
    /// <summary>Toutes les citations, celles de la corbeille à part, et les fichiers illisibles.</summary>
    QuoteList Quotes();

    /// <summary>Ajoute une citation ; seul le texte est obligatoire.</summary>
    Quote AddQuote(QuoteContent content, Moment now);

    /// <summary>Modifie la citation <paramref name="path"/> ; les champs d'autres outils sont conservés.</summary>
    Quote ModifyQuote(string path, QuoteContent content, Moment now);

    /// <summary>Range la citation dans la corbeille ; rend son nouveau chemin.</summary>
    string TrashQuote(string path);

    /// <summary>Remet une citation de la corbeille ; rend son nouveau chemin.</summary>
    string RestoreQuote(string path);

    /// <summary>Efface pour de bon une citation déjà à la corbeille.</summary>
    void PurgeQuote(string path);

    /// <summary>
    /// Retient la citation du jour parmi celles trouvées sur la page <paramref name="page"/> : une
    /// citation pas encore dans le coffre, tirée au hasard du jour. Rien si la page n'apporte
    /// rien de nouveau.
    /// </summary>
    Quote? KeepOnlineQuote(string page, IReadOnlyList<QuoteContent> found, Moment now);

    /// <summary>La citation trouvée en ligne ce jour-là, si elle est toujours là (hors corbeille).</summary>
    Quote? OnlineQuoteOf(DateOnly day);

    /// <summary>Jour où une citation a été trouvée en ligne pour la dernière fois ; rien si aucune.</summary>
    DateOnly? OnlineQuoteDay();
}
