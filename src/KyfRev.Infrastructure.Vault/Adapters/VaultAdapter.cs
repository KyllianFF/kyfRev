using System.Collections.Immutable;
using System.Globalization;
using KyfRev.Application.Ports;
using KyfRev.Domain.Calendar;
using KyfRev.Domain.Reviews;
using KyfRev.Infrastructure.Vault.Format;
using KyfRev.Infrastructure.Vault.Paths;
using KyfRev.Infrastructure.Vault.Sheets;

namespace KyfRev.Infrastructure.Vault.Adapters;

/// <summary>
/// Le port <see cref="IVault"/> sur une <see cref="VaultSession"/> : les chemins reçus en texte
/// sont validés (refus avec le message de la 0.x), les repères des passages convertis, et la vue
/// d'une fiche ouverte composée comme le fait la 0.x (<c>lecture.rs</c>).
/// </summary>
/// <param name="inner">La session, que l'adaptateur fermera.</param>
/// <param name="owned">Ce que l'adaptateur libère après la session : le stockage chiffré qu'il a pris, et sa clé.</param>
public sealed class VaultAdapter(VaultSession inner, IDisposable? owned = null) : IVault
{
    /// <inheritdoc/>
    public string Root => inner.Root;

    /// <inheritdoc/>
    public VaultPreferences Preferences => inner.Preferences;

    /// <inheritdoc/>
    public string Id => inner.Settings.Id;

    /// <inheritdoc/>
    public bool IsReadOnly => inner.IsReadOnly;

    /// <inheritdoc/>
    public bool IsReachable => inner.IsReachable;

    /// <inheritdoc/>
    public IReadOnlyList<OtherComputer> Heartbeat(DateTimeOffset now) => inner.Heartbeat(now);

    /// <inheritdoc/>
    public DiskChanges Reread(IReadOnlyList<string> paths) => inner.Reread(paths);

    /// <summary>Ferme la session (son verrou est libéré), puis libère ce qu'elle avait pris : le stockage chiffré et sa clé.</summary>
    public void Dispose()
    {
        try
        {
            inner.Dispose();
        }
        finally
        {
            owned?.Dispose();
        }
    }

    /// <inheritdoc/>
    public string CreateSheet(string? folder, string title, string body, Moment now) => inner.CreateSheet(folder, title, body, now);

    /// <inheritdoc/>
    public OpenedSheet OpenSheet(string id, DateOnly day)
    {
        var content = inner.ReadSheet(id);
        var sheet = inner.Sheet(id).Sheet;
        var bodyStart = FrontMatter.Split(content.Text).BodyStart;
        var parent = sheet.Path.Parent?.Value ?? string.Empty;
        var folder = parent.StartsWith(VaultLayout.Sheets, StringComparison.Ordinal) ? parent[VaultLayout.Sheets.Length..].TrimStart('/') : string.Empty;
        var created = FrontMatter.Read(content.Text) is { IsSuccess: true, Header.Created: { } text }
            && DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var createdOn)
                ? createdOn
                : (DateOnly?)null;
        var annotations = inner.Annotations(id).Select(annotation => new AnnotationView(
            annotation.Id,
            annotation.Comment,
            annotation.Definition is { } definition ? new Definition(definition.Term, definition.Explanation) { Everywhere = definition.Everywhere } : null,
            ToAnchor(annotation.Anchor),
            annotation.AnchorState,
            annotation.TrashedAt is not null,
            ReviewState.Of(annotation.Tracking, day)));
        return new OpenedSheet(
            id,
            sheet.Title,
            sheet.Path.Value,
            folder,
            sheet.Tags,
            content.Text[bodyStart..],
            content.Text.AsSpan(0, bodyStart).Count('\n') + 1,
            content.Fingerprint,
            created,
            sheet.ModifiedAt,
            ReviewState.Of(sheet.Tracking, day, inner.EveOf(id, day)),
            [.. annotations])
        {
            Kept = inner.KeptOf(id, content),
        };
    }

    /// <inheritdoc/>
    public IReadOnlyList<VaultSheet> SheetList() => inner.SheetList();

    /// <inheritdoc/>
    public IReadOnlyList<SheetHit> SearchSheets(string query, CancellationToken cancellationToken) => inner.SearchSheets(query, cancellationToken);

    /// <inheritdoc/>
    public IReadOnlyList<AnnotationHit> SearchAnnotations(string query, CancellationToken cancellationToken) => inner.SearchAnnotations(query, cancellationToken);

    /// <inheritdoc/>
    public IReadOnlyList<QuoteHit> SearchQuotes(string query, CancellationToken cancellationToken) => inner.SearchQuotes(query, cancellationToken);

    /// <inheritdoc/>
    public string? SheetIdAt(string path) => inner.Sheets.FirstOrDefault(entry => entry.Sheet.Path.Value == path)?.Sheet.Id;

    /// <inheritdoc/>
    public IReadOnlyList<Backlink> Backlinks(string id, CancellationToken cancellation) => inner.Backlinks(id, cancellation);

    /// <inheritdoc/>
    public SheetPreview? PreviewOf(string path, DateOnly day) => inner.PreviewAt(path, day);

    /// <inheritdoc/>
    public void ChangeTitle(string id, string title, Moment now) => inner.ChangeTitle(id, title, now);

    /// <inheritdoc/>
    public IReadOnlyList<string> SetTags(string id, IReadOnlyList<string> tags, Moment now) => inner.SetTags(id, tags, now);

    /// <inheritdoc/>
    public void MoveSheet(string id, string? folder, Moment now) => inner.MoveSheet(id, folder, now);

    /// <inheritdoc/>
    public string TrackFile(string path, Moment now) => inner.TrackFile(VaultPath.Create(path), now);

    /// <inheritdoc/>
    public ImportReport ImportFolder(string source, string name, bool track, Moment now) => inner.ImportFolder(source, name, track, now);

    /// <inheritdoc/>
    public OutsideFileAdded AddOutsideFile(string source, string? folder, bool withImages, bool asNote, bool move, Moment now) =>
        inner.AddOutsideFile(source, folder, withImages, asNote, move, now);

    /// <inheritdoc/>
    public string ShareSheet(string id, ShareFormat format, string folder, string? content) => inner.ShareSheet(id, format, folder, content);

    /// <inheritdoc/>
    public string ShareSheetAsPdf(string id, string folder, ReadOnlyMemory<byte> pdf) => inner.ShareSheetAsPdf(id, folder, pdf);

    /// <inheritdoc/>
    public string EmbedSharedImages(string page) => inner.EmbedSharedImages(page);

    /// <inheritdoc/>
    public string CaptureToInbox(string text, Moment now) => inner.CaptureToInbox(text, now);

    /// <inheritdoc/>
    public SaveResult SaveBody(string id, string body, string expectedFingerprint, ulong session, Moment now) =>
        inner.SaveBody(id, body, expectedFingerprint, session, now);

    /// <inheritdoc/>
    public void KeepAsVersion(string id, string body, Moment now) => inner.KeepAsVersion(id, body, now);

    /// <inheritdoc/>
    public void KeepApart(string id, string body, string fingerprint, Moment now, string? known = null) => inner.KeepApart(id, body, fingerprint, now, known);

    /// <inheritdoc/>
    public bool HoldsKept(string id, string body, string fingerprint) => inner.HoldsKept(id, body, fingerprint);

    /// <inheritdoc/>
    public void ForgetKept(string id, string? known = null) => inner.ForgetKept(id, known);

    /// <inheritdoc/>
    public void SetKeptAside(string id, string body, Moment now, string? known = null) => inner.SetKeptAside(id, body, now, known);

    /// <inheritdoc/>
    public KeptReturn ReturnKept(Moment now) => inner.ReturnKept(now);

    /// <inheritdoc/>
    public IReadOnlyList<KeptText> KeptToChoose() => inner.KeptToChoose();

    /// <inheritdoc/>
    public IReadOnlyList<SheetVersion> Versions(string id) => inner.Versions(id);

    /// <inheritdoc/>
    public string ReadVersion(string id, string name) => inner.ReadVersion(id, name);

    /// <inheritdoc/>
    public SaveResult RestoreVersion(string id, string name, string expectedFingerprint, Moment now) => inner.RestoreVersion(id, name, expectedFingerprint, now);

    /// <inheritdoc/>
    public string AddResource(string id, string name, ReadOnlySpan<byte> content) => inner.AddResource(id, name, content);

    /// <inheritdoc/>
    public byte[] ReadResource(string path) => inner.ReadResource(path);

    /// <inheritdoc/>
    public IReadOnlyList<string> Folders() => inner.Folders();

    /// <inheritdoc/>
    public string CreateFolder(string folder) => inner.CreateFolder(folder);

    /// <inheritdoc/>
    public string MoveFolder(string folder, string destination, Moment now) => inner.MoveFolder(folder, destination, now);

    /// <inheritdoc/>
    public void TrashSheet(string id, Moment now) => inner.TrashSheet(id, now);

    /// <inheritdoc/>
    public void RestoreSheet(string id, Moment now) => inner.RestoreSheet(id, now);

    /// <inheritdoc/>
    public IReadOnlyList<TrashedSheet> TrashedSheets() => inner.TrashedSheets();

    /// <inheritdoc/>
    public IReadOnlyList<VaultDefinition> Definitions(DateOnly day)
    {
        var sheets = SheetList().ToDictionary(sheet => sheet.Id, StringComparer.Ordinal);
        var french = CultureInfo.GetCultureInfo("fr-FR").CompareInfo;
        return [.. inner.AllAnnotations
            .Where(annotation => annotation is { TrashedAt: null, Definition: not null })
            .Select(annotation =>
            {
                var sheet = sheets.GetValueOrDefault(annotation.SheetId);
                var review = ReviewState.Of(annotation.Tracking, day);
                return new VaultDefinition(
                    annotation.Id,
                    annotation.SheetId,
                    sheet?.Title ?? string.Empty,
                    sheet?.Folder ?? string.Empty,
                    annotation.Definition!.Term,
                    annotation.Definition.Explanation,
                    ToAnchor(annotation.Anchor).Section,
                    annotation.AnchorState,
                    review.Step,
                    review.DueDate)
                {
                    Everywhere = annotation.Definition.Everywhere,
                };
            })
            .OrderBy(definition => definition.Folder, StringComparer.Ordinal)
            .ThenBy(definition => definition.Term, Comparer<string>.Create((left, right) => french.Compare(left, right, CompareOptions.IgnoreCase)))];
    }

    /// <inheritdoc/>
    public int TrashFolder(string folder, Moment now) => inner.TrashFolder(folder, now);

    /// <inheritdoc/>
    public IReadOnlyList<TrashedAnnotation> TrashedAnnotations() => inner.TrashedAnnotations();

    /// <inheritdoc/>
    public void PurgeSheet(string id) => inner.PurgeSheet(id);

    /// <inheritdoc/>
    public int PurgeFolder(string folder, Moment now) => inner.PurgeFolder(folder, now);

    /// <summary>Valide la révision attendue : avec les règles de rappel du coffre pour une fiche, aucune pour un passage.</summary>
    public ReviewOutcome ValidateReview(ItemKind kind, string id, Moment now, DateOnly? reviewDate = null, ReviewRecall recall = ReviewRecall.Remembered, ReviewConfidence? confidence = null)
    {
        // La prochaine étape ne dépasse pas la veille d'un examen à venir, et se lisse si le coffre le demande.
        var eve = inner.ExamEve(kind, id, reviewDate ?? now.Day);
        var load = inner.SmoothingLoad();
        return kind == ItemKind.Sheet
            // Le suivi vient d'être relu : si l'autre poste a déjà fait cette veille d'examen, elle n'est plus à valider.
            ? inner.ApplyReview(id, tracking => inner.EveOf(id, now.Day) is { } back
                ? tracking.ValidateEve(now, reviewDate, back.Day, recall, confidence)
                : tracking.ValidateReview(now, reviewDate, inner.Settings.Reminders, recall, load, eve, confidence))
            : inner.ApplyAnnotationReview(id, tracking => tracking.ValidateReview(now, reviewDate, null, recall, load, eve, confidence));
    }

    /// <inheritdoc/>
    public void Postpone(ItemKind kind, string id, Moment now, DateOnly newDueDate) =>
        inner.ApplyTo(kind, id, (tracking, _) => tracking.Postpone(now, newDueDate));

    /// <inheritdoc/>
    public void Restart(ItemKind kind, string id, Moment now) =>
        inner.ApplyTo(kind, id, (tracking, _) => tracking.Restart(now, inner.Settings.Sequence));

    /// <inheritdoc/>
    public void Suspend(ItemKind kind, string id, Moment now) => inner.ApplyTo(kind, id, (tracking, _) => tracking.Suspend(now));

    /// <inheritdoc/>
    public void ResumeReview(ItemKind kind, string id) => inner.ApplyTo(kind, id, (tracking, _) => tracking.Resume());

    /// <inheritdoc/>
    public void MakeNote(string id, Moment now) => inner.ApplyTo(ItemKind.Sheet, id, (tracking, _) => tracking.MakeNote(now));

    /// <inheritdoc/>
    public void PutInReview(string id, Moment now) =>
        inner.ApplyTo(ItemKind.Sheet, id, (tracking, _) => tracking.PutInReview(now, inner.Settings.Sequence));

    /// <inheritdoc/>
    public void ArchiveSheet(string id, Moment now) =>
        inner.ApplyTo(ItemKind.Sheet, id, (tracking, rules) => tracking.ArchiveManually(now, rules));

    /// <inheritdoc/>
    public ReviewState ReviewStateOf(ItemKind kind, string id, DateOnly day) => kind == ItemKind.Sheet
        ? ReviewState.Of(inner.Sheet(id).Sheet.Tracking, day, inner.EveOf(id, day))
        : ReviewState.Of(inner.Annotation(id).Tracking, day);

    /// <inheritdoc/>
    public Dashboard Dashboard(DateOnly day) => inner.Dashboard(day);

    /// <inheritdoc/>
    public Dashboard Dashboard(DateOnly day, bool countsDisk) => inner.Dashboard(day, countsDisk);

    /// <inheritdoc/>
    public int DiskProblems() => inner.DiskProblems();

    /// <inheritdoc/>
    public Statistics Statistics(DateOnly day) => inner.Statistics(day);

    /// <inheritdoc/>
    public ReviewHistory ReviewHistory(DateOnly day) => inner.ReviewHistory(day);

    /// <inheritdoc/>
    public SheetShape? SheetShapeOf(string id) => inner.SheetShapeOf(id);

    /// <inheritdoc/>
    public ImmutableArray<SheetSplitPart> SplitPlanOf(string id) => inner.SplitPlanOf(id);

    /// <inheritdoc/>
    public ImmutableArray<string> SplitSheet(string id, IReadOnlyCollection<int> moved, Moment now) => inner.SplitSheet(id, moved, now);

    /// <inheritdoc />
    public ImmutableArray<string> SplitSheetInto(string id, IReadOnlyList<SheetSplitGroup> groups, Moment now) => inner.SplitSheetInto(id, groups, now);

    /// <inheritdoc/>
    public string CreateAnnotation(string sheetId, Anchor anchor, string? comment, Moment now) =>
        inner.CreateAnnotation(sheetId, ToStored(anchor), comment, now);

    /// <inheritdoc/>
    public string CreateDefinition(string sheetId, Anchor anchor, Definition definition, Moment now) =>
        inner.CreateDefinition(sheetId, ToStored(anchor), ToStored(definition), now);

    /// <inheritdoc/>
    public void ModifyDefinition(string id, Definition definition, Moment now) => inner.ModifyDefinition(id, ToStored(definition), now);

    /// <inheritdoc/>
    public void MarkDefinitionEverywhere(string id, bool everywhere) => inner.MarkDefinitionEverywhere(id, everywhere);

    /// <inheritdoc/>
    public void ModifyComment(string id, string? comment, Moment now) => inner.ModifyComment(id, comment, now);

    /// <inheritdoc/>
    public void Reanchor(string id, Anchor anchor, AnchorState state, Moment now) => inner.Reanchor(id, ToStored(anchor), state, now);

    /// <inheritdoc/>
    public void ModifyPassage(string id, Anchor anchor, bool restart, Moment now) => inner.ModifyPassage(id, ToStored(anchor), restart, now);

    /// <inheritdoc/>
    public void TrashAnnotation(string id, Moment now) => inner.TrashAnnotation(id, now);

    /// <inheritdoc/>
    public void RestoreAnnotation(string id, Moment now) => inner.RestoreAnnotation(id, now);

    /// <inheritdoc/>
    public void PurgeAnnotation(string id) => inner.PurgeAnnotation(id);

    /// <inheritdoc/>
    public void HandleReminder(string sheetId, ReminderOutcome outcome, Moment now) => inner.HandleReminder(sheetId, outcome, now);

    /// <inheritdoc/>
    public void IncludeInReminders(string sheetId, bool include, Moment now) => inner.IncludeInReminders(sheetId, include, now);

    /// <inheritdoc/>
    public DayPreparation PrepareDay(Moment now) => inner.PrepareDay(now);

    /// <inheritdoc/>
    public IReadOnlyList<ArchivedSheetEntry> Archives(DateOnly day) => inner.Archives(day);

    /// <inheritdoc/>
    public void DefineExam(string folder, string name, DateOnly day) => inner.DefineExam(folder, name, day);

    /// <inheritdoc/>
    public void WithdrawExam(string folder) => inner.WithdrawExam(folder);

    /// <inheritdoc/>
    public int TightenBeforeExam(string folder, Moment now) => inner.TightenBeforeExam(folder, now);

    /// <inheritdoc/>
    public int RestartArchivedBeforeExam(string folder, Moment now) => inner.RestartArchivedBeforeExam(folder, now);

    /// <inheritdoc/>
    public SpreadPlan SpreadDueDates(SpreadRequest request, Moment now, bool apply) => inner.SpreadDueDates(request, now, apply);

    /// <inheritdoc/>
    public void ChangePreferences(VaultPreferences preferences) => inner.ChangePreferences(preferences);

    /// <inheritdoc/>
    public HealthDetails HealthDetails() => inner.HealthDetails();

    /// <inheritdoc/>
    public void Analyze(Moment now) => inner.Analyze(now);

    /// <inheritdoc/>
    public string RecreateTracking(string path, Moment now) => inner.RecreateTracking(VaultPath.Create(path), now);

    /// <inheritdoc/>
    public void KeepCurrentVersion(string path) => inner.KeepCurrentVersion(VaultPath.Create(path));

    /// <inheritdoc/>
    public IReadOnlyList<string> KeepOriginal(string id, string original, Moment now) => inner.KeepOriginal(id, VaultPath.Create(original), now);

    /// <inheritdoc/>
    public string RestoreSheetFromBackup(string id, string backup, Moment now) => inner.RestoreSheetFromBackup(id, backup, now).Value;

    /// <inheritdoc/>
    public SheetConflict ReadSheetConflict(string copyPath) => inner.ReadSheetConflict(VaultPath.Create(copyPath));

    /// <inheritdoc/>
    public SheetMergeDone MergeSheetConflict(string copyPath, string merged, string hereFingerprint, string copyFingerprint, Moment now) =>
        inner.MergeSheetConflict(VaultPath.Create(copyPath), merged, hereFingerprint, copyFingerprint, now);

    /// <inheritdoc/>
    public IReadOnlyList<MergedTrackingNotice> MergeTrackingCopies(Moment now) => inner.MergeTrackingCopies(now);

    /// <inheritdoc/>
    public string KeepConflictSide(string copyPath, bool keepCopy, Moment now) => inner.KeepConflictSide(VaultPath.Create(copyPath), keepCopy, now);

    /// <inheritdoc/>
    public void UndoSettledConflict(string record, Moment now) => inner.UndoSettledConflict(record, now);

    /// <inheritdoc/>
    public IReadOnlyList<SettledConflict> SettledConflicts() => inner.SettledConflicts();

    /// <inheritdoc/>
    public BackupFile Backup(string folder, DateTime timestamp) => inner.Backup(folder, timestamp);

    /// <inheritdoc/>
    public IReadOnlyList<string> Export(ExportKind kind, string folder, DateTime timestamp, TimeZoneInfo zone) => inner.Export(kind, folder, timestamp, zone);

    /// <inheritdoc/>
    public IReadOnlyList<SheetTemplate> Templates() => inner.Templates();

    /// <inheritdoc/>
    public string TemplateBody(string name, string title, string folder, DateOnly day) => inner.TemplateBody(name, title, folder, day);

    /// <inheritdoc/>
    public string SaveAsTemplate(string id, string name) => inner.SaveAsTemplate(id, name);

    /// <inheritdoc/>
    public IReadOnlyList<SchemaSummary> Schemas() => inner.Schemas();

    /// <inheritdoc/>
    public SchemaDocument ReadSchema(string id) => Document(inner.ReadSchema(id));

    /// <inheritdoc/>
    public IReadOnlyList<SchemaSummary> SchemasAside() => inner.SchemasAside();

    /// <inheritdoc/>
    public void MoveSchema(string id, SchemaPlace place) => inner.MoveSchema(id, place);

    /// <inheritdoc/>
    public SchemaDocument CreateSchema(string text) => Document(inner.CreateSchema(text));

    /// <inheritdoc/>
    public SaveResult SaveSchema(string id, string text, string expectedFingerprint)
    {
        try
        {
            return new SheetSaved(inner.SaveSchema(id, text, expectedFingerprint));
        }
        catch (VaultException exception) when (exception.Kind == VaultErrorKind.Conflict)
        {
            var disk = inner.ReadSchema(id);
            return new SaveConflict(disk.Fingerprint, disk.Text);
        }
    }

    /// <inheritdoc/>
    public SchemaDocument DuplicateSchema(string id) => Document(inner.DuplicateSchema(id));

    /// <inheritdoc/>
    public string ExportSchema(string folder, string name, string extension, ReadOnlySpan<byte> content) => inner.ExportSchema(folder, name, extension, content);

    /// <inheritdoc/>
    public string ExportSchemaPage(string folder, string title, ReadOnlySpan<byte> html) => inner.ExportSchemaPage(folder, title, html);

    /// <inheritdoc/>
    public string ExportSchemaDossier(string folder, string title, string markdown, IReadOnlyList<KeyValuePair<string, byte[]>> images) =>
        inner.ExportSchemaDossier(folder, title, markdown, images);

    /// <inheritdoc/>
    public string ReadSchemaToImport(string path) => VaultSession.ReadSchemaToImport(path);

    /// <inheritdoc/>
    public IReadOnlyList<SchemaDocument> SchemaTemplates() => [.. inner.SchemaTemplates().Select(Document)];

    /// <inheritdoc/>
    public SchemaDocument CreateSchemaTemplate(string text) => Document(inner.CreateSchemaTemplate(text));

    /// <inheritdoc/>
    public void SetSchemaTemplateAside(string id) => inner.SetSchemaTemplateAside(id);

    /// <inheritdoc/>
    public IReadOnlyList<SchemaConfig> SchemaConfigs(string schemaId, string deviceId) => inner.SchemaConfigs(schemaId, deviceId);

    /// <inheritdoc/>
    public SchemaConfig AttachSchemaConfig(string schemaId, string deviceId, string label, string origin, string text, DateTime at) =>
        inner.AttachSchemaConfig(schemaId, deviceId, label, origin, text, at);

    /// <inheritdoc/>
    public string ReadSchemaConfig(string schemaId, string deviceId, string name) => inner.ReadSchemaConfig(schemaId, deviceId, name);

    /// <inheritdoc/>
    public string ReadConfigToAttach(string path) => VaultSession.ReadConfigToAttach(path);

    /// <inheritdoc/>
    public string AddSchemaImage(string wanted, byte[] bytes) => inner.AddSchemaImage(wanted, bytes);

    /// <inheritdoc/>
    public (string Type, byte[] Bytes) ReadSchemaImage(string name) => inner.ReadSchemaImage(name);

    /// <inheritdoc/>
    public byte[] ReadImageToAdd(string path) => VaultSession.ReadImageToAdd(path);

    /// <inheritdoc/>
    public byte[] ReadVisioToImport(string path) => VaultSession.ReadVisioToImport(path);

    /// <inheritdoc/>
    public string? ExtensionData(string id) => inner.ExtensionData(id);

    /// <inheritdoc/>
    public void SaveExtensionData(string id, string json) => inner.SaveExtensionData(id, json);

    /// <inheritdoc/>
    public bool IsEncrypted => inner.IsEncrypted;

    /// <inheritdoc/>
    public IReadOnlyList<RootNote> RootNotes(string prefix) => inner.RootNotes(prefix);

    /// <inheritdoc/>
    public void WriteRootNote(string name, string text) => inner.WriteRootNote(name, text);

    /// <inheritdoc/>
    public string? ExtensionJournal(string id) => inner.ExtensionJournal(id);

    /// <inheritdoc/>
    public void AppendExtensionJournal(string id, string line) => inner.AppendExtensionJournal(id, line);

    private static SchemaDocument Document(SchemaContent content) => new(content.Id, content.Text, content.Fingerprint);

    /// <inheritdoc/>
    public QuoteList Quotes() => inner.Quotes();

    /// <inheritdoc/>
    public Quote AddQuote(QuoteContent content, Moment now) => inner.AddQuote(content, now);

    /// <inheritdoc/>
    public Quote ModifyQuote(string path, QuoteContent content, Moment now) => inner.ModifyQuote(path, content, now);

    /// <inheritdoc/>
    public string TrashQuote(string path) => inner.TrashQuote(path);

    /// <inheritdoc/>
    public string RestoreQuote(string path) => inner.RestoreQuote(path);

    /// <inheritdoc/>
    public void PurgeQuote(string path) => inner.PurgeQuote(path);

    /// <inheritdoc/>
    public Quote? KeepOnlineQuote(string page, IReadOnlyList<QuoteContent> found, Moment now) => inner.KeepOnlineQuote(page, found, now);

    /// <inheritdoc/>
    public Quote? OnlineQuoteOf(DateOnly day) => inner.OnlineQuoteOf(day);

    /// <inheritdoc/>
    public DateOnly? OnlineQuoteDay() => inner.OnlineQuoteDay();

    private static Anchor ToAnchor(StoredAnchor anchor) =>
        new(anchor.Exact, anchor.Before, anchor.After, anchor.Start, anchor.End, anchor.Section, anchor.SourceLine, anchor.SheetFingerprint);

    private static StoredAnchor ToStored(Anchor anchor)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        return new StoredAnchor(
            anchor.Exact, anchor.Before, anchor.After, anchor.Start, anchor.End, anchor.Section, anchor.SourceLine, anchor.SheetFingerprint, UnknownProperties.None);
    }

    private static StoredDefinition ToStored(Definition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return new StoredDefinition(definition.Term, definition.Explanation) { Everywhere = definition.Everywhere };
    }
}
