using System.Collections.Immutable;
using KyfRev.Application.Text;
using KyfRev.Domain.Calendar;
using KyfRev.Domain.Reviews;

namespace KyfRev.Infrastructure.Vault;

/// <summary>
/// Tableau de bord « Aujourd'hui » et vue Archives, comme dans la 0.x (<c>tableau.rs</c>,
/// <c>archives.rs</c>) : mêmes listes, mêmes tris (titres en minuscules de Rust, comparés octet
/// par octet), même charge des 30 jours.
/// </summary>
public sealed partial class VaultSession
{
    /// <summary>Longueur au-delà de laquelle un passage ou un commentaire est abrégé.</summary>
    private const int ExcerptLength = 160;

    /// <summary>Tableau de bord du jour <paramref name="day"/>.</summary>
    /// <exception cref="VaultException">Le journal des tirages est illisible.</exception>
    public Dashboard Dashboard(DateOnly day) => Dashboard(day, countsDisk: true);

    /// <summary>
    /// Tableau de bord du jour <paramref name="day"/> ; sans <paramref name="countsDisk"/>, les problèmes de santé ne
    /// comptent pas ceux qu'il faut chercher sur le disque (<see cref="DiskProblems"/>), le plus long à lire.
    /// </summary>
    /// <exception cref="VaultException">Le journal des tirages est illisible.</exception>
    public Dashboard Dashboard(DateOnly day, bool countsDisk)
    {
        var horizon = day.AddDays(Application.Model.Dashboard.UpcomingDays);
        var workloadEnd = day.AddDays(Application.Model.Dashboard.WorkloadDays);
        var items = new List<DueItem>();
        var suspended = new List<DueItem>();
        var projected = new List<(DateOnly Date, ProjectedItem Item)>();
        void ProjectStep(DueItem item, DateOnly date, string step) =>
            projected.Add((date, new ProjectedItem(item.Kind, item.Id, item.SheetId, item.Title, item.Excerpt, item.Term, item.Section, step)));
        void Project(DueItem item, Cycle cycle, SheetEntry? sheet)
        {
            var comesBack = item.Kind == ItemKind.Sheet && item.FilePresent;
            foreach (var step in cycle.ProjectedSteps(day, workloadEnd, sheet is null ? [] : ExamsOf(sheet), comesBack))
            {
                ProjectStep(item, step.Date, cycle.LabelOf(step));
            }
        }
        void AddEve(SheetEntry entry)
        {
            var exams = ExamsOf(entry);
            if (EveOf(entry, day, exams) is not { } eve)
            {
                return;
            }
            var (sheet, tracking) = (entry.Sheet, entry.Sheet.Tracking);
            var item = new DueItem(
                ItemKind.Sheet, sheet.Id, sheet.Id, sheet.Title, null, null, [], null, DisplayFolder(sheet.Path), sheet.Tags,
                Domain.Reviews.ExamEve.Label, eve.Day, Math.Max(CivilCalendar.DaysBetween(eve.Day, day), 0), tracking.LastSeen, tracking.Counters.Started, FilePresent: true)
            {
                ExamName = eve.ExamName,
            };
            items.Add(item);
            // Un autre examen plus loin : elle y revient aussi, une fois celle-ci faite.
            foreach (var later in Domain.Reviews.ExamEve.After(eve.Day > day ? eve.Day : day, exams).TakeWhile(later => later.Day <= workloadEnd))
            {
                ProjectStep(item, later.Day, Domain.Reviews.ExamEve.Label);
            }
        }

        foreach (var entry in _sheets.Values)
        {
            if (entry.Sheet.Tracking.Cycle is not { } cycle)
            {
                AddEve(entry);
                continue;
            }
            var sheet = entry.Sheet;
            var item = new DueItem(
                ItemKind.Sheet, sheet.Id, sheet.Id, sheet.Title, null, null, [], null, DisplayFolder(sheet.Path), sheet.Tags,
                cycle.StepLabel, cycle.DueDate, cycle.DaysLate(day), cycle.LastReview, cycle.Number, entry.Presence == FilePresence.Present);
            if (cycle.IsNote)
            {
                // Une note : hors des révisions, et rien à reprendre.
                continue;
            }
            if (cycle.SuspendedOn is not null)
            {
                // Suspendue : ni due, ni dans la charge ; elle attend d'être reprise.
                suspended.Add(item);
                continue;
            }
            items.Add(item);
            Project(item, cycle, entry);
        }
        foreach (var annotation in AllAnnotations.Where(a => a.TrashedAt is null))
        {
            if (annotation.Tracking.Cycle is not { } cycle)
            {
                continue;
            }
            var sheet = _sheets.GetValueOrDefault(annotation.SheetId);
            var item = new DueItem(
                ItemKind.Passage,
                annotation.Id,
                annotation.SheetId,
                sheet?.Sheet.Title ?? "Fiche introuvable",
                Abbreviate(annotation.Anchor.Exact),
                annotation.Definition?.Term,
                annotation.Anchor.Section,
                annotation.Comment is { } comment ? Abbreviate(comment) : null,
                sheet is null ? string.Empty : DisplayFolder(sheet.Sheet.Path),
                sheet?.Sheet.Tags ?? [],
                cycle.StepLabel,
                cycle.DueDate,
                cycle.DaysLate(day),
                cycle.LastReview,
                cycle.Number,
                sheet?.Presence == FilePresence.Present);
            if (cycle.SuspendedOn is not null)
            {
                suspended.Add(item);
                continue;
            }
            items.Add(item);
            Project(item, cycle, sheet);
        }

        var next = items.Where(item => item.DueDate > day).Select(item => (DateOnly?)item.DueDate).Min();
        var workload = Enumerable.Range(0, Application.Model.Dashboard.WorkloadDays + 1)
            .Select(offset => (Day: day.AddDays(offset), Due: new List<DueItem>(), Projected: new List<ProjectedItem>()))
            .ToList();
        int? Slot(DateOnly date)
        {
            var offset = CivilCalendar.DaysBetween(day, date > day ? date : day);
            return offset <= Application.Model.Dashboard.WorkloadDays ? offset : null;
        }
        foreach (var item in items)
        {
            if (Slot(item.DueDate) is { } slot)
            {
                workload[slot].Due.Add(item);
            }
        }
        foreach (var (date, item) in projected)
        {
            if (Slot(date) is { } slot)
            {
                workload[slot].Projected.Add(item);
            }
        }

        var overdue = items.Where(item => item.DueDate < day).OrderBy(item => item.DueDate).ThenBy(item => item, TitleOrder.Instance);
        var today = items.Where(item => item.DueDate == day).OrderBy(item => item.Kind == ItemKind.Passage).ThenBy(item => item, TitleOrder.Instance);
        var upcoming = items.Where(item => item.DueDate > day && item.DueDate <= horizon).OrderBy(item => item.DueDate).ThenBy(item => item, TitleOrder.Instance);

        var reminders = new List<PendingReminder>();
        var (active, archived) = (0, 0);
        foreach (var entry in _sheets.Values)
        {
            var tracking = entry.Sheet.Tracking;
            if (tracking.Archive is not { } archive)
            {
                active++;
                continue;
            }
            archived++;
            if (archive.ReminderDrawnOn is { } drawnOn)
            {
                reminders.Add(new PendingReminder(
                    entry.Sheet.Id, entry.Sheet.Title, DisplayFolder(entry.Sheet.Path), entry.Sheet.Tags, archive.ArchivedOn, drawnOn,
                    tracking.History.Count(e => e is ReminderEvent)));
            }
        }

        return new Dashboard(
            day,
            [.. overdue],
            [.. today],
            [.. reminders.OrderBy(r => r.DrawnOn).ThenBy(r => RustText.ToLowercase(r.Title), Utf8Order.Instance)],
            [.. upcoming],
            [.. workload.Select(slot => new WorkloadDay(
                slot.Day,
                [.. slot.Due.OrderBy(item => item.Kind == ItemKind.Passage).ThenBy(item => item, TitleOrder.Instance)],
                [.. slot.Projected.OrderBy(item => item.Kind == ItemKind.Passage).ThenBy(item => RustText.ToLowercase(item.Title), Utf8Order.Instance)]))],
            RecentReviews(day),
            Settings.Reminders.MaxPerDay,
            Settings.ActiveRecall,
            UpcomingExams(day),
            next,
            active,
            archived,
            Health.Problems + AnnotationsToCheck + (countsDisk ? DiskProblems() : 0),
            ReadDraws().Draws is { Length: > 0 } draws ? (int)draws[^1].UnservedPriority : 0,
            Settings.Quotes.Active,
            SchemasActive)
        {
            Suspended = [.. suspended.OrderBy(item => item.Kind == ItemKind.Passage).ThenBy(item => item, TitleOrder.Instance)],
        };
    }

    /// <summary>
    /// Les problèmes de santé qu'il faut chercher en parcourant tout le dossier du coffre : liens cassés et copies en
    /// conflit laissées par un service de synchronisation, fichiers d'un coffre chiffré revenus à une version plus ancienne.
    /// </summary>
    public int DiskProblems() => BrokenLinks().Count + ConflictCopyPaths().Count + OlderVersionPaths().Count;

    /// <summary>
    /// Révisions validées chacun des sept derniers jours, sur les fiches (archivées comprises) et
    /// leurs passages. Le J0 ouvre un cycle : il ne compte pas comme une révision.
    /// </summary>
    private ImmutableArray<ReviewDay> RecentReviews(DateOnly day)
    {
        var counts = new int[Application.Model.Dashboard.RecentDays];
        void Count(Tracking tracking)
        {
            foreach (var entry in tracking.History)
            {
                if (entry is ReviewEvent { Origin: null } review
                    && CivilCalendar.DaysBetween(review.Day, day) is >= 0 and < Application.Model.Dashboard.RecentDays and var age)
                {
                    counts[age]++;
                }
            }
        }
        foreach (var entry in _sheets.Values)
        {
            Count(entry.Sheet.Tracking);
        }
        foreach (var annotation in AllAnnotations.Where(a => a.TrashedAt is null))
        {
            Count(annotation.Tracking);
        }
        return [.. Enumerable.Range(0, counts.Length).Reverse().Select(age => new ReviewDay(day.AddDays(-age), counts[age]))];
    }

    /// <summary>Toutes les fiches, par dossier puis par titre, sans tenir compte des majuscules.</summary>
    public IReadOnlyList<VaultSheet> SheetList() =>
    [
        .. _sheets.Values
            .Select(entry => new VaultSheet(
                entry.Sheet.Id,
                entry.Sheet.Title,
                entry.Sheet.Path.ToString(),
                DisplayFolder(entry.Sheet.Path),
                entry.Sheet.Tags,
                entry.Sheet.Tracking.Archive is not null,
                entry.Presence == FilePresence.Present,
                entry.Sheet.Tracking.Cycle?.StepLabel,
                entry.Sheet.Tracking.Cycle?.DueDate)
            { IsNote = entry.Sheet.Tracking.IsNote })
            .OrderBy(sheet => RustText.ToLowercase(sheet.Folder), Utf8Order.Instance)
            .ThenBy(sheet => RustText.ToLowercase(sheet.Title), Utf8Order.Instance),
    ];

    /// <summary>Fiches archivées, les plus récemment archivées d'abord.</summary>
    public IReadOnlyList<ArchivedSheetEntry> Archives(DateOnly day) =>
    [
        .. _sheets.Values
            .Where(entry => entry.Sheet.Tracking.Archive is not null)
            .Select(entry =>
            {
                var tracking = entry.Sheet.Tracking;
                var archive = tracking.Archive!;
                var status = !archive.IncludedInReminders ? ReminderStatus.Excluded
                    : archive.ReminderDrawnOn is not null ? ReminderStatus.Pending
                    : archive.EligibleOn <= day ? ReminderStatus.Eligible
                    : ReminderStatus.Resting;
                var reminders = tracking.History.OfType<ReminderEvent>().ToList();
                return new ArchivedSheetEntry(
                    entry.Sheet.Id,
                    entry.Sheet.Title,
                    DisplayFolder(entry.Sheet.Path),
                    entry.Sheet.Tags,
                    archive.ArchivedOn,
                    archive.Reason == ArchiveReason.Manual,
                    status,
                    archive.EligibleOn,
                    archive.ReminderDrawnOn,
                    tracking.Counters.Completed,
                    reminders.Count,
                    reminders.Count > 0 ? reminders[^1].Day : null,
                    reminders.Count > 0 ? reminders[^1].Outcome : null,
                    entry.Presence == FilePresence.Present);
            })
            .OrderByDescending(archived => archived.ArchivedOn)
            .ThenBy(archived => RustText.ToLowercase(archived.Title), Utf8Order.Instance),
    ];

    /// <summary>Blancs réduits à une espace ; au-delà de 160 caractères, coupé et terminé par « … ».</summary>
    internal static string Abbreviate(string text)
    {
        var clean = RustText.CollapseWhitespace(text);
        return RustText.CharCount(clean) <= ExcerptLength ? clean : RustText.Take(clean, ExcerptLength - 1) + "…";
    }

    /// <summary>Ordre des éléments à réviser de la 0.x : titre en minuscules, puis passage abrégé (aucun d'abord).</summary>
    private sealed class TitleOrder : IComparer<DueItem>
    {
        public static readonly TitleOrder Instance = new();

        public int Compare(DueItem? x, DueItem? y)
        {
            var byTitle = Utf8Order.Instance.Compare(RustText.ToLowercase(x!.Title), RustText.ToLowercase(y!.Title));
            if (byTitle != 0)
            {
                return byTitle;
            }
            return (x.Excerpt, y.Excerpt) switch
            {
                (null, null) => 0,
                (null, _) => -1,
                (_, null) => 1,
                var (a, b) => Utf8Order.Instance.Compare(a, b),
            };
        }
    }
}
