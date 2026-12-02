using System.Collections.Immutable;
using KyfRev.Application.Text;
using KyfRev.Domain.Calendar;
using KyfRev.Domain.Reviews;
using KyfRev.Infrastructure.Vault.Files;
using KyfRev.Infrastructure.Vault.Format;
using KyfRev.Infrastructure.Vault.Json;
using KyfRev.Infrastructure.Vault.Paths;

namespace KyfRev.Infrastructure.Vault;

/// <remarks>
/// Les copies de conflit d'un outil de synchronisation (rangée 37A). Une fiche se compare et se fusionne avec sa copie ; son
/// suivi en conflit se fusionne seul quand rien ne s'y perd ; d'un schéma ou d'une citation, on garde l'une ou l'autre.
/// Rien ne s'efface : ce qu'un règlement met de côté va dans la corbeille des conflits, et le défaire le remet en place.
/// <code>
/// .suivi/corbeille/conflits/&lt;ulid&gt;/conflit.json   ce qui a été fait (ConflictRecordFile)
/// .suivi/corbeille/conflits/&lt;ulid&gt;/avant.md        le fichier gardé, tel qu'il était avant (.json pour un suivi)
/// .suivi/corbeille/conflits/&lt;ulid&gt;/copie.md       la copie de conflit
/// </code>
/// </remarks>
public sealed partial class VaultSession
{
    private const string ConflictsTrash = VaultLayout.TrashTracking + "/conflits";
    private const string RecordName = "conflit.json";

    /// <summary>Un suivi fusionné seul reste dit dans Santé du coffre pendant ce temps, tant qu'il se défait.</summary>
    private static readonly TimeSpan NoticeAge = TimeSpan.FromDays(30);

    /// <summary>Le nombre de révisions d'ici dites dans le compte rendu d'un suivi fusionné.</summary>
    private const int HereReviewsShown = 4;

    /// <summary>Une fiche et sa copie de conflit, lues pour la fusion.</summary>
    public SheetConflict ReadSheetConflict(VaultPath copyPath)
    {
        ArgumentNullException.ThrowIfNull(copyPath);
        var id = SheetConflictOf(copyPath);
        var sheet = AvailableSheet(id).Sheet;
        var (here, copy) = (Confine(sheet.Path), Confine(copyPath));
        var (hereBytes, copyBytes) = (ReadAllBytes(here), ReadAllBytes(copy));
        return new SheetConflict(
            id,
            sheet.Title,
            sheet.Path.Value,
            copyPath.Value,
            SourceOf(copyPath),
            LastWrite(here),
            LastWrite(copy),
            Decode(hereBytes, sheet.Path),
            Decode(copyBytes, copyPath),
            Fingerprint.Of(hereBytes),
            Fingerprint.Of(copyBytes));
    }

    /// <summary>
    /// Écrit la fiche fusionnée, si ni elle ni sa copie n'ont changé depuis leur lecture : la fiche garde son identifiant et
    /// son suivi ; sa version d'avant (gardée aussi dans son historique) et la copie vont dans la corbeille des conflits.
    /// </summary>
    public SheetMergeDone MergeSheetConflict(VaultPath copyPath, string merged, string hereFingerprint, string copyFingerprint, Moment now)
    {
        ArgumentNullException.ThrowIfNull(copyPath);
        ArgumentNullException.ThrowIfNull(merged);
        var id = SheetConflictOf(copyPath);
        RefreshTracking(id);
        var sheet = AvailableSheet(id).Sheet;
        var copyBytes = ReadAllBytes(Confine(copyPath));
        if (Fingerprint.Of(copyBytes) != copyFingerprint)
        {
            throw VaultException.Conflict(Fingerprint.Of(copyBytes));
        }
        var before = ReadAllBytes(Confine(sheet.Path));
        if (Fingerprint.Of(before) != hereFingerprint)
        {
            throw VaultException.Conflict(Fingerprint.Of(before));
        }
        if (ReadHeader(merged, sheet.Path).Id != id)
        {
            throw VaultException.IdentifierChanged();
        }
        var folder = NewConflictFolder();
        CreateFile(Confine(folder.Join("avant.md")), before);
        var after = WriteText(id, merged, hereFingerprint, session: null, now);
        MoveUnderJournal($"fusion de {copyPath}", [new PlannedMove(copyPath, folder.Join("copie.md"))]);
        var title = Sheet(id).Sheet.Title;
        WriteRecord(folder, new ConflictRecordFile(1, ConflictRecordKind.Sheet, title, id, sheet.Path, copyPath, SourceOf(copyPath), now.Instant, after, copyFingerprint, false, null, [], [], null, null, UnknownProperties.None));
        Analyze(now);
        return new SheetMergeDone(folder.Name, sheet.Path.Value, now.Instant);
    }

    /// <summary>
    /// Fusionne seuls les suivis en conflit (<c>.suivi/fiches</c>) quand leur réunion ne perd rien : chaque révision des deux
    /// postes gardée une fois, l'étape attendue recalculée (<see cref="TrackingMerge"/>). La copie et le suivi d'avant vont
    /// dans la corbeille des conflits. Une copie illisible, qui ne se réunit pas, ou dont la fusion a été défaite reste où
    /// elle est, et Santé du coffre la signale.
    /// </summary>
    /// <returns>Les suivis fusionnés.</returns>
    public IReadOnlyList<MergedTrackingNotice> MergeTrackingCopies(Moment now)
    {
        var merged = new List<MergedTrackingNotice>();
        var folder = VaultLayout.Absolute(Root, VaultLayout.SheetTracking);
        if (IsReadOnly || !_storage.DirectoryExists(folder))
        {
            return merged;
        }
        var undone = Records().Where(record => record.File is { Kind: ConflictRecordKind.Tracking, UndoneAt: not null }).Select(record => record.File.CopyFingerprint).ToHashSet(StringComparer.Ordinal);
        var names = Io(folder, () => _storage.Entries(folder).Where(entry => !entry.IsDirectory && !entry.IsLink).Select(entry => entry.Name).Order(StringComparer.Ordinal).ToList());
        foreach (var name in names)
        {
            if (TrackingCopyOf(name) is not { } id || !_sheets.ContainsKey(id))
            {
                continue;
            }
            var copyPath = VaultPath.Create($"{VaultLayout.SheetTracking}/{name}");
            try
            {
                if (MergeTracking(id, copyPath, undone, now) is { } notice)
                {
                    merged.Add(notice);
                }
            }
            catch (Exception exception) when (exception is VaultException or VaultFormatException)
            {
                // Cette copie reste où elle est : Santé du coffre la signale, et rien n'est perdu.
                continue;
            }
        }
        return merged;
    }

    /// <summary>
    /// Garde la copie de conflit d'un schéma ou d'une citation (<paramref name="keepCopy"/>, elle prend la place de
    /// l'original), ou l'original ; l'autre va dans la corbeille des conflits.
    /// </summary>
    /// <returns>Le conflit réglé, pour le défaire.</returns>
    public string KeepConflictSide(VaultPath copyPath, bool keepCopy, Moment now)
    {
        ArgumentNullException.ThrowIfNull(copyPath);
        var original = KeepableOriginal(copyPath) ?? throw VaultException.InvalidPath(copyPath.Value, "ce fichier n'est pas une copie de conflit d'un schéma ou d'une citation");
        var copyFingerprint = Fingerprint.Of(ReadAllBytes(Confine(copyPath)));
        var extension = Path.GetExtension(original.Name);
        var folder = NewConflictFolder();
        List<PlannedMove> moves = keepCopy
            ? [new PlannedMove(original, folder.Join("avant" + extension)), new PlannedMove(copyPath, original)]
            : [new PlannedMove(copyPath, folder.Join("copie" + extension))];
        MoveUnderJournal($"conflit réglé de {copyPath}", moves);
        var after = Fingerprint.Of(ReadAllBytes(Confine(original)));
        WriteRecord(folder, new ConflictRecordFile(1, ConflictRecordKind.File, original.Name, null, original, copyPath, SourceOf(copyPath), now.Instant, after, copyFingerprint, keepCopy, null, [], [], null, null, UnknownProperties.None));
        return folder.Name;
    }

    /// <summary>
    /// Défait un conflit réglé, tant que le fichier gardé n'a pas changé depuis : la fiche, le suivi ou le fichier reprend
    /// ce qu'il était avant (ce qu'il est devenu reste dans l'historique d'une fiche), et la copie revient à sa place.
    /// </summary>
    public void UndoSettledConflict(string record, Moment now)
    {
        ArgumentNullException.ThrowIfNull(record);
        var (folder, file) = Records().FirstOrDefault(item => item.Folder.Name == record && item.File.UndoneAt is null);
        if (file is null)
        {
            throw new VaultException("Ce conflit réglé est introuvable, ou déjà défait.");
        }
        if (_storage.Exists(Confine(file.CopyPath)))
        {
            throw VaultException.AlreadyExists(Confine(file.CopyPath));
        }
        switch (file.Kind)
        {
            case ConflictRecordKind.Sheet:
                UndoSheet(folder, file, now);
                break;
            case ConflictRecordKind.Tracking:
                UndoTracking(folder, file);
                break;
            default:
                UndoFile(folder, file);
                break;
        }
        ReplaceFile(Confine(folder.Join(RecordName)), (file with { UndoneAt = now.Instant }).Write());
        Analyze(now);
    }

    /// <summary>Les conflits réglés qui se défont encore, les plus récents d'abord.</summary>
    public IReadOnlyList<SettledConflict> SettledConflicts() =>
    [
        .. Records()
            .Where(record => record.File.UndoneAt is null)
            .Select(record => new SettledConflict(
                record.Folder.Name,
                record.File.Kind switch
                {
                    ConflictRecordKind.Sheet => SettledConflictKind.Sheet,
                    ConflictRecordKind.Tracking => SettledConflictKind.Tracking,
                    _ => SettledConflictKind.File,
                },
                record.File.Title,
                record.File.Path.Value,
                record.File.CopyPath.Value,
                record.File.Source,
                record.File.At,
                record.File.KeptCopy))
            .OrderByDescending(record => record.At),
    ];

    /// <summary>Les fiches qui ont une copie de conflit, à fusionner : la fiche est là, seule à porter son identifiant.</summary>
    private List<SheetConflictSummary> SheetConflictSummaries()
    {
        var summaries = new List<SheetConflictSummary>();
        foreach (var conflict in Health.SheetConflicts)
        {
            if (!_sheets.TryGetValue(conflict.Id, out var entry) || entry.Presence != FilePresence.Present || !_storage.Exists(Confine(conflict.Path)))
            {
                continue;
            }
            int differences;
            try
            {
                var read = ReadSheetConflict(conflict.Path);
                differences = SheetMerge.Differences(read.HereText, read.CopyText);
            }
            catch (VaultException)
            {
                // Illisible pour l'instant : la copie reste dite parmi les autres, sans fusion proposée.
                continue;
            }
            summaries.Add(new SheetConflictSummary(conflict.Id, entry.Sheet.Title, conflict.Path.Value, SourceOf(conflict.Path), LastWrite(Confine(conflict.Path)), differences));
        }
        return summaries;
    }

    /// <summary>Les copies de schéma ou de citation dont l'original est là.</summary>
    private List<KeepableConflict> KeepableConflicts(IEnumerable<string> paths) =>
    [
        .. paths
            .Select(path => VaultPath.TryParse(path, out var parsed, out _) && KeepableOriginal(parsed) is { } original ? new KeepableConflict(path, original.Value) : null)
            .OfType<KeepableConflict>(),
    ];

    /// <summary>Les suivis fusionnés seuls depuis moins d'un mois, qui se défont encore (leur suivi n'a pas changé depuis).</summary>
    private List<MergedTrackingNotice> MergedTrackingNotices()
    {
        var notices = new List<MergedTrackingNotice>();
        foreach (var (folder, file) in Records())
        {
            if (file is not { Kind: ConflictRecordKind.Tracking, UndoneAt: null, SheetId: { } id }
                || TryReadAllBytes(Confine(VaultPath.Create($"{VaultLayout.SheetTracking}/{id}.json"))) is not { } current
                || Fingerprint.Of(current) != file.After)
            {
                continue;
            }
            notices.Add(new MergedTrackingNotice(
                folder.Name,
                id,
                TitleOf(id),
                file.At,
                file.Source,
                [.. file.Here.Select(review => new ReviewMark(review.Step, review.Day))],
                [.. file.Copy.Select(review => new ReviewMark(review.Step, review.Day))],
                file.NextStep,
                file.NextDue));
        }
        // L'âge se compte depuis le dernier instant où ce poste a dit avoir le coffre ouvert.
        return [.. notices.Where(notice => _lastSeen - notice.At <= NoticeAge).OrderByDescending(notice => notice.At)];
    }

    private MergedTrackingNotice? MergeTracking(string id, VaultPath copyPath, HashSet<string> undone, Moment now)
    {
        var copyBytes = ReadAllBytes(Confine(copyPath));
        var copyFingerprint = Fingerprint.Of(copyBytes);
        var copy = TrackedSheetFile.Read(copyBytes);
        if (undone.Contains(copyFingerprint) || copy.Id != id)
        {
            return null;
        }
        RefreshTracking(id);
        var here = Sheet(id).Sheet.Tracking;
        if (TrackingMerge.Merge(here, copy.Tracking, Settings.Sequence, Settings.Reminders) is not { } merged)
        {
            return null;
        }
        var before = ReadAllBytes(Confine(TrackingPathOf(id)));
        return RecordTrackingMerge(id, here, copy.Tracking, merged, before, copyFingerprint, copyPath, now.Instant, folder =>
            MoveUnderJournal($"fusion du suivi {copyPath}", [new PlannedMove(copyPath, folder.Join("copie.json"))]));
    }

    /// <summary>
    /// Écrit le suivi réuni et le compte rendu de la fusion : le suivi d'avant de ce poste (<paramref name="before"/>) va dans
    /// la corbeille des conflits, et <paramref name="placeCopy"/> y met l'autre. La défaire les remet : celui d'ici en place,
    /// l'autre en copie de conflit à <paramref name="copyPath"/>.
    /// </summary>
    private MergedTrackingNotice RecordTrackingMerge(string id, Tracking here, Tracking theirs, Tracking merged, byte[] before, string copyFingerprint, VaultPath copyPath, DateTimeOffset at, Action<VaultPath> placeCopy)
    {
        var trackingPath = TrackingPathOf(id);
        var folder = NewConflictFolder();
        CreateFile(Confine(folder.Join("avant.json")), before);
        placeCopy(folder);
        // Le suivi réuni s'écrit, sauf s'il est déjà, tel quel, sur le disque.
        if (!ReferenceEquals(merged, here) || Fingerprint.Of(ReadAllBytes(Confine(trackingPath))) != Fingerprint.Of(before))
        {
            StoreTracking(id, merged);
        }
        var after = Fingerprint.Of(ReadAllBytes(Confine(trackingPath)));
        var cycle = here.Cycle?.Number;
        ImmutableArray<RecordedReview> mine = [.. here.History.OfType<ReviewEvent>().Where(review => review.CycleNumber == cycle).TakeLast(HereReviewsShown).Select(review => new RecordedReview(review.StepLabel, review.Day))];
        var known = here.History.ToHashSet();
        ImmutableArray<RecordedReview> other = [.. theirs.History.OfType<ReviewEvent>().Where(review => !known.Contains(review)).Select(review => new RecordedReview(review.StepLabel, review.Day))];
        var record = new ConflictRecordFile(1, ConflictRecordKind.Tracking, Sheet(id).Sheet.Title, id, trackingPath, copyPath, SourceOf(copyPath), at, after, copyFingerprint, false, null, mine, other, merged.Cycle?.StepLabel, merged.Cycle?.DueDate, UnknownProperties.None);
        WriteRecord(folder, record);
        return new MergedTrackingNotice(folder.Name, id, record.Title, at, record.Source, [.. mine.Select(review => new ReviewMark(review.Step, review.Day))], [.. other.Select(review => new ReviewMark(review.Step, review.Day))], record.NextStep, record.NextDue);
    }

    private static VaultPath TrackingPathOf(string id) => VaultPath.Create($"{VaultLayout.SheetTracking}/{id}.json");

    private void UndoSheet(VaultPath folder, ConflictRecordFile file, Moment now)
    {
        var id = file.SheetId ?? throw new VaultException("Ce conflit réglé ne dit pas sa fiche.");
        RefreshTracking(id);
        var sheet = AvailableSheet(id).Sheet;
        var current = Fingerprint.Of(ReadAllBytes(Confine(sheet.Path)));
        if (current != file.After)
        {
            throw new VaultException("La fiche a changé depuis la fusion : elle ne se défait plus. Sa version d'avant reste dans son historique.");
        }
        var avant = folder.Join("avant.md");
        WriteText(id, Decode(ReadAllBytes(Confine(avant)), avant), current, session: null, now);
        MoveUnderJournal($"fusion défaite de {file.CopyPath}", [new PlannedMove(folder.Join("copie.md"), file.CopyPath)]);
    }

    private void UndoTracking(VaultPath folder, ConflictRecordFile file)
    {
        var id = file.SheetId ?? throw new VaultException("Ce conflit réglé ne dit pas sa fiche.");
        if (TryReadAllBytes(Confine(file.Path)) is not { } current || Fingerprint.Of(current) != file.After)
        {
            throw new VaultException("Le suivi a changé depuis la fusion : elle ne se défait plus.");
        }
        var before = TrackedSheetFile.Read(ReadAllBytes(Confine(folder.Join("avant.json"))));
        RefreshTracking(id);
        StoreTracking(id, before.Tracking);
        MoveUnderJournal($"fusion du suivi défaite de {file.CopyPath}", [new PlannedMove(folder.Join("copie.json"), file.CopyPath)]);
    }

    private void UndoFile(VaultPath folder, ConflictRecordFile file)
    {
        var extension = Path.GetExtension(file.Path.Name);
        if (!file.KeptCopy)
        {
            MoveUnderJournal($"conflit défait de {file.CopyPath}", [new PlannedMove(folder.Join("copie" + extension), file.CopyPath)]);
            return;
        }
        if (TryReadAllBytes(Confine(file.Path)) is not { } current || Fingerprint.Of(current) != file.After)
        {
            throw new VaultException("Le fichier a changé depuis : le conflit ne se défait plus.");
        }
        MoveUnderJournal($"conflit défait de {file.CopyPath}", [new PlannedMove(file.Path, file.CopyPath), new PlannedMove(folder.Join("avant" + extension), file.Path)]);
    }

    /// <summary>L'identifiant de la fiche dont <paramref name="copyPath"/> est la copie de conflit.</summary>
    private string SheetConflictOf(VaultPath copyPath) =>
        Health.SheetConflicts.FirstOrDefault(conflict => conflict.Path == copyPath)?.Id
            ?? throw VaultException.InvalidPath(copyPath.Value, "ce fichier n'est pas une copie de conflit d'une fiche");

    /// <summary>L'identifiant de fiche d'un nom de copie de conflit d'un suivi (« f_….-PORTABLE.json »).</summary>
    private static string? TrackingCopyOf(string name) =>
        (Analysis.ConflictCopies.IsConflictName(name) || Analysis.ConflictCopies.IsTrackingCopy(name))
        && Analysis.ConflictCopies.Parse(name) is { } parsed
        && parsed.Original.EndsWith(".json", StringComparison.Ordinal)
        && parsed.Original[..^".json".Length] is var id && VaultIds.IsSheetId(id)
            ? id
            : null;

    /// <summary>L'original d'une copie de conflit d'un schéma ou d'une citation, s'il est là.</summary>
    private VaultPath? KeepableOriginal(VaultPath copyPath)
    {
        var within = copyPath.Value.StartsWith(VaultLayout.Schemas + "/", StringComparison.Ordinal) || copyPath.Value.StartsWith(VaultLayout.Quotes + "/", StringComparison.Ordinal);
        if (!within || !Analysis.ConflictCopies.IsConflictName(copyPath.Name) || Analysis.ConflictCopies.Parse(copyPath.Name) is not { } parsed || copyPath.Parent is not { } parent
            || !parent.TryCombine(parsed.Original, out var original, out _))
        {
            return null;
        }
        return _storage.FileExists(Confine(original)) && _storage.FileExists(Confine(copyPath)) ? original : null;
    }

    private static string? SourceOf(VaultPath copyPath) => Analysis.ConflictCopies.Parse(copyPath.Name)?.Source;

    private VaultPath NewConflictFolder()
    {
        var folder = VaultPath.Create($"{ConflictsTrash}/{_ids.Next()}");
        CreateDirectory(Confine(folder));
        return folder;
    }

    private void WriteRecord(VaultPath folder, ConflictRecordFile record) => CreateFile(Confine(folder.Join(RecordName)), record.Write());

    /// <summary>Les conflits réglés, lisibles ; un dossier sans compte rendu lisible est laissé tel quel.</summary>
    private List<(VaultPath Folder, ConflictRecordFile File)> Records()
    {
        var root = VaultLayout.Absolute(Root, ConflictsTrash);
        var records = new List<(VaultPath, ConflictRecordFile)>();
        if (!_storage.DirectoryExists(root))
        {
            return records;
        }
        foreach (var entry in Io(root, () => _storage.Entries(root)).Where(entry => entry.IsDirectory && !entry.IsLink).OrderBy(entry => entry.Name, StringComparer.Ordinal))
        {
            var folder = VaultPath.Create($"{ConflictsTrash}/{entry.Name}");
            if (TryReadAllBytes(Confine(folder.Join(RecordName))) is not { } bytes)
            {
                continue;
            }
            try
            {
                records.Add((folder, ConflictRecordFile.Read(bytes)));
            }
            catch (VaultFormatException)
            {
                // Un compte rendu illisible n'est jamais réécrit : ce conflit ne se défait plus d'ici.
                continue;
            }
        }
        return records;
    }
}
