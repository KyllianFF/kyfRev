using KyfRev.Application.Ports;
using KyfRev.Domain.Calendar;
using KyfRev.Domain.Reviews;
using KyfRev.Infrastructure.Vault.Adapters;
using KyfRev.Infrastructure.Vault.Tests.Support;

namespace KyfRev.Infrastructure.Vault.Tests;

/// <summary>
/// La veille d'un examen, dans le coffre : une fiche dont le cycle est terminé y revient une dernière fois. Rien n'est
/// inscrit d'avance ; tout se déduit de l'examen fixé et de l'historique de la fiche.
/// </summary>
[TestClass]
public sealed class ExamEveTests
{
    /// <summary>Créée ce jour et révisée à chaque échéance, une fiche finit son cycle (J30) le 26 octobre.</summary>
    private static readonly DateOnly Start = new(2026, 9, 1);
    private static readonly DateOnly LastStep = new(2026, 10, 26);
    private static readonly DateOnly Exam = new(2026, 12, 10);
    private static readonly DateOnly Eve = new(2026, 12, 9);

    [TestMethod]
    public void A_finished_sheet_is_due_again_the_day_before_the_exam()
    {
        using var folder = TemporaryVault.Empty();
        using var vault = NewVault(folder);
        vault.DefineExam(string.Empty, "Concours blanc", Exam);
        var id = Finished(vault, "Poésie", "Le sonnet");

        Assert.IsEmpty(DueOn(vault, LastStep));
        Assert.IsEmpty(DueOn(vault, Eve.AddDays(-1)));
        CollectionAssert.AreEqual(new[] { (id, "Veille") }, DueOn(vault, Eve));
    }

    [TestMethod]
    public void An_exam_set_after_the_end_of_the_cycle_brings_the_sheet_back()
    {
        using var folder = TemporaryVault.Empty();
        using var vault = NewVault(folder);
        var id = Finished(vault, "Poésie", "Le sonnet");
        Assert.IsEmpty(DueOn(vault, Eve), "sans examen, rien ne revient");

        vault.DefineExam("Poésie", "Concours blanc", Exam);

        CollectionAssert.AreEqual(new[] { (id, "Veille") }, DueOn(vault, Eve));
    }

    [TestMethod]
    public void A_sheet_archived_by_hand_stays_put_even_included_in_the_reminders()
    {
        using var folder = TemporaryVault.Empty();
        using var vault = NewVault(folder);
        vault.DefineExam(string.Empty, "Concours blanc", Exam);
        var finished = Finished(vault, "Poésie", "Le sonnet");
        var byHand = vault.CreateSheet("Poésie", "L'alexandrin", "Texte.\n", On(Start));
        vault.ArchiveSheet(byHand, On(Start));
        vault.IncludeInReminders(byHand, include: true, On(Start));

        CollectionAssert.AreEqual(new[] { (finished, "Veille") }, DueOn(vault, Eve));
    }

    [TestMethod]
    public void An_exam_put_back_brings_the_sheet_back_at_its_new_eve()
    {
        using var folder = TemporaryVault.Empty();
        using var vault = NewVault(folder);
        vault.DefineExam(string.Empty, "Concours blanc", Exam);
        var id = Finished(vault, "Poésie", "Le sonnet");
        vault.ValidateReview(ItemKind.Sheet, id, On(Eve));
        Assert.IsEmpty(DueOn(vault, Eve));

        vault.DefineExam(string.Empty, "Concours blanc", Exam.AddDays(7));

        Assert.IsEmpty(DueOn(vault, Exam));
        CollectionAssert.AreEqual(new[] { (id, "Veille") }, DueOn(vault, Eve.AddDays(7)));
    }

    [TestMethod]
    public void Two_exams_bring_the_sheet_back_before_each()
    {
        using var folder = TemporaryVault.Empty();
        using var vault = NewVault(folder);
        vault.DefineExam("Poésie", "Partiel", Exam);
        vault.DefineExam(string.Empty, "Concours", Exam.AddDays(10));
        var id = Finished(vault, "Poésie", "Le sonnet");

        CollectionAssert.AreEqual(new[] { (id, "Veille") }, DueOn(vault, Eve));
        vault.ValidateReview(ItemKind.Sheet, id, On(Eve));
        Assert.IsEmpty(DueOn(vault, Exam));
        CollectionAssert.AreEqual(new[] { (id, "Veille") }, DueOn(vault, Eve.AddDays(10)));
    }

    [TestMethod]
    public void The_eve_not_done_goes_away_after_the_exam_and_no_file_changes()
    {
        using var folder = TemporaryVault.Empty();
        var id = string.Empty;
        using (var vault = NewVault(folder))
        {
            vault.DefineExam(string.Empty, "Concours blanc", Exam);
            id = Finished(vault, "Poésie", "Le sonnet");
        }
        var before = Written(folder);

        using (var vault = Reopened(folder, LastStep))
        {
            for (var day = LastStep; day <= Exam.AddDays(1); day = day.AddDays(1))
            {
                _ = vault.Dashboard(day);
                _ = vault.ReviewStateOf(ItemKind.Sheet, id, day);
                _ = vault.OpenSheet(id, day);
            }

            var late = vault.Dashboard(Exam).Overdue.Single();
            Assert.AreEqual(("Veille", 1), (late.Step, late.DaysLate), "le jour de l'examen, un jour de retard");
            Assert.IsEmpty(DueOn(vault, Exam.AddDays(1)));
            Assert.IsNull(vault.ReviewStateOf(ItemKind.Sheet, id, Exam.AddDays(1)).Eve);
        }

        var after = Written(folder);
        Assert.IsTrue(before.Keys.Any(path => path.StartsWith(VaultLayout.SheetTracking, StringComparison.Ordinal)), "le suivi est bien comparé");
        CollectionAssert.AreEqual(before.Keys.ToArray(), after.Keys.ToArray());
        foreach (var (path, bytes) in before)
        {
            CollectionAssert.AreEqual(bytes, after[path], path);
        }
    }

    [TestMethod]
    [DataRow(ReviewRecall.Remembered)]
    [DataRow(ReviewRecall.Forgotten)]
    public void The_eve_done_keeps_the_sheet_archived_and_a_second_time_is_refused(ReviewRecall recall)
    {
        using var folder = TemporaryVault.Empty();
        var id = string.Empty;
        using (var vault = NewVault(folder))
        {
            vault.DefineExam(string.Empty, "Concours blanc", Exam);
            id = Finished(vault, "Poésie", "Le sonnet");
            var archive = vault.ReviewStateOf(ItemKind.Sheet, id, Eve);

            var outcome = vault.ValidateReview(ItemKind.Sheet, id, On(Eve), recall: recall);

            Assert.AreEqual(new EveReviewed(Eve), outcome);
            var refused = Assert.ThrowsExactly<VaultException>(() => vault.ValidateReview(ItemKind.Sheet, id, On(Eve)));
            Assert.AreEqual("Une révision est déjà enregistrée le 2026-12-09.", refused.Message);
            var state = vault.ReviewStateOf(ItemKind.Sheet, id, Eve);
            Assert.AreEqual((ReviewStatus.Archived, archive.EligibleOn), (state.Status, state.EligibleOn));
            Assert.IsNull(state.Eve);
        }

        // Le coffre rouvert dit la même chose : l'événement est dans le suivi, avec l'étape « Veille ».
        using var again = Reopened(folder, Exam);
        Assert.IsEmpty(DueOn(again, Exam));
        var written = folder.ReadText($"{VaultLayout.SheetTracking}/{id}.json");
        StringAssert.Contains(written, "\"Veille\"", StringComparison.Ordinal);
        Assert.AreEqual(recall == ReviewRecall.Forgotten, written.Contains("\"oublie\"", StringComparison.Ordinal), written);
    }

    [TestMethod]
    public void The_eve_is_dated_from_its_day_and_never_before()
    {
        using var folder = TemporaryVault.Empty();
        using var vault = NewVault(folder);
        vault.DefineExam(string.Empty, "Concours blanc", Exam);
        var id = Finished(vault, "Poésie", "Le sonnet");

        var early = Assert.ThrowsExactly<VaultException>(() => vault.ValidateReview(ItemKind.Sheet, id, On(Exam), Eve.AddDays(-1)));
        Assert.AreEqual("Cette fiche revient la veille de l'examen : choisissez le 2026-12-09 ou après.", early.Message);
        Assert.IsNotEmpty(DueOn(vault, Exam), "un refus ne change rien");

        Assert.AreEqual(new EveReviewed(Eve), vault.ValidateReview(ItemKind.Sheet, id, On(Exam), Eve));
        Assert.IsEmpty(DueOn(vault, Exam));
    }

    [TestMethod]
    public void The_eve_follows_the_exam_and_the_folder_of_the_sheet()
    {
        using var folder = TemporaryVault.Empty();
        using var vault = NewVault(folder);
        vault.CreateFolder("Théâtre");
        vault.DefineExam("Poésie", "Partiel", Exam);
        var id = Finished(vault, "Poésie", "Le sonnet");

        vault.DefineExam("Poésie", "Partiel", Exam.AddDays(-5));
        CollectionAssert.AreEqual(new[] { (id, "Veille") }, DueOn(vault, Eve.AddDays(-5)), "avancé");
        vault.DefineExam("Poésie", "Partiel", Exam.AddDays(5));
        Assert.IsEmpty(DueOn(vault, Eve), "repoussé");
        CollectionAssert.AreEqual(new[] { (id, "Veille") }, DueOn(vault, Eve.AddDays(5)));

        vault.DefineExam("Théâtre", "Oral", Exam);
        vault.MoveSheet(id, "Théâtre", On(LastStep));
        CollectionAssert.AreEqual(new[] { (id, "Veille") }, DueOn(vault, Eve), "déplacée, elle suit l'examen de son nouveau dossier");
        Assert.IsEmpty(DueOn(vault, Eve.AddDays(5)));

        vault.WithdrawExam("Théâtre");
        Assert.IsEmpty(DueOn(vault, Eve), "l'examen retiré");
    }

    [TestMethod]
    public void A_sheet_out_of_the_reminders_or_whose_file_is_missing_does_not_come_back()
    {
        using var folder = TemporaryVault.Empty();
        var missing = string.Empty;
        using (var vault = NewVault(folder))
        {
            vault.DefineExam(string.Empty, "Concours blanc", Exam);
            var excluded = Finished(vault, "Poésie", "Le sonnet");
            missing = Finished(vault, "Poésie", "L'alexandrin");
            Assert.HasCount(2, DueOn(vault, Eve));
            vault.IncludeInReminders(excluded, include: false, On(LastStep));
            CollectionAssert.AreEqual(new[] { (missing, "Veille") }, DueOn(vault, Eve));
        }
        folder.Delete("fiches/Poésie/L'alexandrin.md");

        using var again = Reopened(folder, Eve);
        Assert.IsEmpty(DueOn(again, Eve));
        Assert.IsNull(again.ReviewStateOf(ItemKind.Sheet, missing, Eve).Eve);
    }

    [TestMethod]
    public void The_eve_is_counted_ahead_in_the_workload_the_exam_and_the_calendar()
    {
        using var folder = TemporaryVault.Empty();
        using var outside = TemporaryVault.Empty();
        using var vault = NewVault(folder);
        vault.DefineExam("Poésie", "Partiel", Exam);
        vault.DefineExam(string.Empty, "Concours", Exam.AddDays(10));
        var id = Finished(vault, "Poésie", "Le sonnet");
        var byHand = vault.CreateSheet("Poésie", "L'alexandrin", "Texte.\n", On(Start));
        vault.ArchiveSheet(byHand, On(Start));
        var today = Eve.AddDays(-3);

        var board = vault.Dashboard(today);

        Assert.AreEqual(Eve, board.NextDueDate);
        var item = board.Upcoming.Single();
        Assert.AreEqual((id, "Veille", Eve, 0, LastStep, 1, "Partiel"), (item.Id, item.Step, item.DueDate, item.DaysLate, item.LastReview, item.Cycle, item.ExamName));
        Assert.AreEqual(id, board.Workload.Single(slot => slot.Day == Eve).Due.Single().Id);
        Assert.AreEqual((id, "Veille"), board.Workload.Single(slot => slot.Day == Eve.AddDays(10)).Projected.Select(step => (step.Id, step.Step)).Single(), "l'examen suivant");
        CollectionAssert.AreEqual(new[] { (1, 2), (1, 2) }, board.Exams.Select(exam => (exam.EveReviews, exam.Archived)).ToArray());
        Assert.AreEqual((ReviewStatus.Archived, new ExamEve(Eve, "Partiel"), false), (vault.ReviewStateOf(ItemKind.Sheet, id, today).Status, vault.ReviewStateOf(ItemKind.Sheet, id, today).Eve, vault.ReviewStateOf(ItemKind.Sheet, id, today).IsEveDue));

        var file = vault.Export(ExportKind.Calendar, outside.Root, today.ToDateTime(new TimeOnly(9, 0)), TimeZoneInfo.Utc).Single();
        var calendar = File.ReadAllText(file).Replace("\r\n ", string.Empty, StringComparison.Ordinal);
        StringAssert.Contains(calendar, "DTSTART;VALUE=DATE:20261209\r\nDTEND;VALUE=DATE:20261210\r\nSUMMARY:kyfRev : 1 révision\r\nDESCRIPTION:Veille · Le sonnet\r\n", StringComparison.Ordinal);
    }

    [TestMethod]
    public void The_steps_to_come_stop_at_the_eve_then_the_sheet_comes_back()
    {
        using var folder = TemporaryVault.Empty();
        using var vault = NewVault(folder);
        vault.DefineExam(string.Empty, "Partiel", new DateOnly(2026, 9, 20));
        var id = vault.CreateSheet("Poésie", "Le sonnet", "Le sonnet a quatorze vers.\n", On(Start));
        vault.CreateAnnotation(id, new Anchor("quatorze", string.Empty, string.Empty, 12, 20, [], null, "sha256:0"), null, On(Start));

        var projected = vault.Dashboard(Start).Workload
            .SelectMany(slot => slot.Projected.Select(step => (slot.Day, step.Kind, step.Step))).ToArray();

        CollectionAssert.AreEquivalent(
            new[]
            {
                (new DateOnly(2026, 9, 5), ItemKind.Sheet, "J3"), (new DateOnly(2026, 9, 5), ItemKind.Passage, "J3"),
                (new DateOnly(2026, 9, 12), ItemKind.Sheet, "J7"), (new DateOnly(2026, 9, 12), ItemKind.Passage, "J7"),
                (new DateOnly(2026, 9, 19), ItemKind.Sheet, "J14"), (new DateOnly(2026, 9, 19), ItemKind.Passage, "J14"),
            },
            projected);

        // Le J30 validé le 27, l'examen le 29 : la charge dit déjà qu'elle revient le 28, une fois ; le passage, non.
        vault.DefineExam(string.Empty, "Partiel", LastStep.AddDays(3));
        var beforeLast = new DateOnly(2026, 9, 26);
        foreach (var kind in new[] { (ItemKind.Sheet, id), (ItemKind.Passage, vault.OpenSheet(id, Start).Annotations.Single().Id) })
        {
            while (vault.ReviewStateOf(kind.Item1, kind.Item2, Start).DueDate is { } due && due <= beforeLast)
            {
                vault.ValidateReview(kind.Item1, kind.Item2, On(due));
            }
        }
        var ahead = vault.Dashboard(new DateOnly(2026, 10, 1));
        Assert.AreEqual((LastStep.AddDays(2), ItemKind.Sheet, "Veille"), ahead.Workload.SelectMany(slot => slot.Projected.Select(step => (slot.Day, step.Kind, step.Step))).Single());
    }

    [TestMethod]
    public void Spreading_says_when_only_the_eves_stay_behind()
    {
        using var folder = TemporaryVault.Empty();
        using var vault = NewVault(folder);
        vault.DefineExam("Poésie", "Partiel", Exam);
        vault.DefineExam(string.Empty, "Concours", Exam.AddDays(10));
        Finished(vault, "Poésie", "Le sonnet");
        var before = Eve.AddDays(-3);

        SpreadPlan Late(DateOnly day) => vault.SpreadDueDates(new SpreadRequest(1), On(day), apply: false);
        bool InPause(DateOnly from, DateOnly to) => vault.SpreadDueDates(new SpreadRequest(1, from, to), On(before), apply: false).OnlyEves;

        Assert.AreEqual(new SpreadPlan(0, 0, null), Late(before), "la veille n'est pas encore là");
        Assert.AreEqual(new SpreadPlan(0, 0, null) { OnlyEves = true }, Late(Eve));
        Assert.IsTrue(Late(Exam).OnlyEves, "en retard, le jour de l'examen");
        Assert.IsFalse(Late(Exam.AddDays(1)).OnlyEves, "l'examen passé");
        Assert.IsFalse(InPause(before.AddDays(1), Eve.AddDays(-1)), "la pause finit avant la veille");
        Assert.IsTrue(InPause(before.AddDays(1), Eve));
        Assert.IsTrue(InPause(Eve, Eve));
        Assert.IsFalse(InPause(Exam, Eve.AddDays(9)), "entre les deux veilles");
        Assert.IsTrue(InPause(Exam, Eve.AddDays(10)), "la veille du second examen");

        // Une échéance ordinaire bouge : le plan la compte, et ne parle pas des veilles.
        foreach (var title in new[] { "L'alexandrin", "La rime" })
        {
            vault.CreateSheet("Poésie", title, "Texte.\n", On(Eve.AddDays(-1)));
        }
        var moving = Late(Eve);
        Assert.AreEqual((1, 1, false), (moving.Kept, moving.Moved, moving.OnlyEves));
    }

    [TestMethod]
    public void A_reminder_drawn_before_the_eve_takes_its_place_until_it_is_answered()
    {
        // Le premier rappel vient deux mois après le J30 : l'examen est donc en janvier.
        var exam = new DateOnly(2027, 1, 15);
        using var folder = TemporaryVault.Empty();
        using var vault = NewVault(folder);
        vault.DefineExam(string.Empty, "Concours blanc", exam);
        var id = Finished(vault, "Poésie", "Le sonnet");
        Assert.AreEqual(exam.AddDays(-1), vault.ReviewStateOf(ItemKind.Sheet, id, LastStep).Eve?.Day);

        var day = LastStep;
        while (!vault.ReviewStateOf(ItemKind.Sheet, id, day).ReminderPending && day < exam)
        {
            day = day.AddDays(1);
            vault.PrepareDay(On(day));
        }

        Assert.IsLessThan(exam.AddDays(-1), day, "le rappel est tiré avant la veille");
        Assert.IsNull(vault.ReviewStateOf(ItemKind.Sheet, id, exam.AddDays(-1)).Eve, "un rappel attend : la fiche n'est pas demandée deux fois");
        Assert.IsEmpty(DueOn(vault, exam.AddDays(-1)));

        vault.HandleReminder(id, ReminderOutcome.Known, On(day));

        CollectionAssert.AreEqual(new[] { (id, "Veille") }, DueOn(vault, exam.AddDays(-1)), "le rappel fait, elle revient la veille");
    }

    private static Moment On(DateOnly day) => new(day, new DateTimeOffset(day, new TimeOnly(8, 0), TimeSpan.Zero));

    private static VaultAdapter NewVault(TemporaryVault folder) => new(folder.Initialize(On(Start)));

    private static IVault Reopened(TemporaryVault folder, DateOnly day) => new VaultStore(storage: folder.Storage).Open(folder.Root, On(day));

    /// <summary>Une fiche dont chaque étape est validée le jour de son échéance, jusqu'à la dernière.</summary>
    private static string Finished(VaultAdapter vault, string? folder, string title)
    {
        var id = vault.CreateSheet(folder, title, "Texte.\n", On(Start));
        while (vault.ReviewStateOf(ItemKind.Sheet, id, Start) is { Status: ReviewStatus.Active, DueDate: { } due })
        {
            vault.ValidateReview(ItemKind.Sheet, id, On(due));
        }
        return id;
    }

    /// <summary>Tous les fichiers du coffre fermé, sauf ce qu'une ouverture écrit d'elle-même : le verrou et la présence du poste.</summary>
    private static SortedDictionary<string, byte[]> Written(TemporaryVault folder) => new(
        folder.Files().Where(file => file.Key != ".suivi/verrou-info.json" && !file.Key.StartsWith(VaultLayout.Presence, StringComparison.Ordinal)).ToDictionary(),
        StringComparer.Ordinal);

    /// <summary>Ce qui est à réviser ce jour-là : retards, puis dû le jour même.</summary>
    private static (string Id, string Step)[] DueOn(IVault vault, DateOnly day)
    {
        var board = vault.Dashboard(day);
        return [.. board.Overdue.Concat(board.Today).Select(item => (item.Id, item.Step))];
    }
}
