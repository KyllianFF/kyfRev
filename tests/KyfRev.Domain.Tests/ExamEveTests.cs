using KyfRev.Domain.Reviews;
using KyfRev.Domain.Tests.Support;
using static KyfRev.Domain.Tests.Support.Dates;

namespace KyfRev.Domain.Tests;

/// <summary>La règle de la veille d'examen, sans coffre : quelle fiche terminée revient, quel jour, et ce que sa validation inscrit.</summary>
[TestClass]
public sealed class ExamEveTests
{
    private static readonly ReminderRules Rules = ReminderRules.Default;
    private static readonly DateOnly Start = D(2026, 9, 1);

    /// <summary>Le jour du J30, chaque étape faite à son échéance.</summary>
    private static readonly DateOnly End = D(2026, 10, 26);
    private static readonly DateOnly Exam = D(2026, 12, 10);
    private static readonly DateOnly Eve = D(2026, 12, 9);
    private static readonly ExamDate[] Exams = [new("Concours blanc", Exam)];
    private static readonly string[] ToTheEve = ["J3", "J7", "J14", "J30", "Veille"];

    [TestMethod]
    public void A_finished_sheet_comes_back_the_day_before_the_exam()
    {
        var tracking = Finished();

        Assert.AreEqual(new ExamEve(Eve, "Concours blanc"), tracking.EveFor(End, Exams));
        Assert.AreEqual(new ExamEve(Eve, "Concours blanc"), tracking.EveFor(Exam, Exams), "le jour de l'examen, elle est encore à faire");
        Assert.IsNull(tracking.EveFor(Exam.AddDays(1), Exams), "l'examen passé, elle ne l'est plus");
        Assert.IsNull(tracking.EveFor(End, []));
    }

    [TestMethod]
    [DataRow(1, DisplayName = "l'examen le lendemain du J30")]
    [DataRow(0, DisplayName = "l'examen le jour du J30")]
    public void A_sheet_finished_on_the_eve_or_the_day_of_the_exam_does_not_come_back(int daysLater) =>
        Assert.IsNull(Finished().EveFor(End, [new("Concours blanc", End.AddDays(daysLater))]));

    [TestMethod]
    public void Two_days_after_the_last_step_are_enough() =>
        Assert.AreEqual(End.AddDays(1), Finished().EveFor(End, [new("Concours blanc", End.AddDays(2))])?.Day);

    [TestMethod]
    public void Only_a_finished_cycle_included_in_the_reminders_comes_back()
    {
        var finished = Finished();
        var active = SheetCreatedOn(Start);
        var byHand = active.ArchiveManually(At(Start), Rules).Ok();

        Assert.IsNull(active.EveFor(End, Exams), "active : ses étapes suivent leur cours");
        Assert.IsNull(active.Suspend(At(Start)).Ok().EveFor(End, Exams), "suspendue");
        Assert.IsNull(active.MakeNote(At(Start)).Ok().EveFor(End, Exams), "simple note");
        Assert.IsNull(byHand.EveFor(End, Exams), "archivée à la main");
        Assert.IsNull(byHand.IncludeInReminders(At(Start), include: true).Ok().EveFor(End, Exams), "archivée à la main, puis remise dans les rappels");

        var excluded = finished.IncludeInReminders(At(End), include: false).Ok();
        Assert.IsNull(excluded.EveFor(End, Exams), "exclue des rappels");
        Assert.AreEqual(Eve, excluded.IncludeInReminders(At(End), include: true).Ok().EveFor(End, Exams)?.Day);
    }

    [TestMethod]
    public void A_pending_reminder_stands_for_the_eve_and_a_handled_one_counts_as_seen()
    {
        // Deux mois de repos après le J30 : elle est tirée le 27 décembre, pour un examen en janvier.
        var (drawnOn, eve) = (D(2026, 12, 27), D(2027, 1, 14));
        ExamDate[] exams = [new("Concours blanc", eve.AddDays(1))];
        var drawn = Finished().MarkDrawn(drawnOn).Ok();
        Assert.IsNull(drawn.EveFor(eve, exams), "un rappel l'attend déjà");

        var before = drawn.HandleReminder(At(eve.AddDays(-1)), ReminderAnswer.Known, Rules, ReviewSequence.Default).Ok();
        Assert.AreEqual(eve.AddDays(-1), before.LastSeen);
        Assert.AreEqual(eve, before.EveFor(eve, exams)?.Day, "traité avant la veille, il ne la remplace pas");

        var onEve = drawn.HandleReminder(At(eve), ReminderAnswer.Known, Rules, ReviewSequence.Default).Ok();
        Assert.IsNull(onEve.EveFor(eve, exams), "traité la veille, il compte comme vue");
    }

    [TestMethod]
    public void Each_exam_has_its_eve_and_two_on_the_same_day_share_one()
    {
        var tracking = Finished();
        ExamDate[] exams = [new("Concours", Exam.AddDays(10)), new("Partiel", Exam), new("Oral", Exam)];

        CollectionAssert.AreEqual(
            new[] { new ExamEve(Eve, "Partiel"), new ExamEve(Eve.AddDays(10), "Concours") },
            ExamEve.After(End, exams).ToArray());

        var done = tracking.ValidateEve(At(Eve), null, Eve).Ok();
        Assert.AreEqual(new ExamEve(Eve.AddDays(10), "Concours"), done.EveFor(Eve, exams));

        // Pas faite le 9 ; le lendemain de l'examen, c'est la veille du suivant qui l'attend.
        Assert.AreEqual(new ExamEve(Eve.AddDays(10), "Concours"), tracking.EveFor(Exam.AddDays(1), exams));
    }

    [TestMethod]
    public void Exams_two_days_in_a_row_bring_the_sheet_back_for_the_second_only_if_it_was_done_for_the_first()
    {
        ExamDate[] exams = [new("Écrit", Exam), new("Oral", Exam.AddDays(1))];
        var done = Finished().ValidateEve(At(Eve), null, Eve).Ok();

        Assert.AreEqual(new ExamEve(Exam, "Oral"), done.EveFor(Eve, exams));

        // Faite en retard, le jour de l'écrit : c'est aussi la veille de l'oral.
        var late = Finished().ValidateEve(At(Exam), null, Eve).Ok();
        Assert.IsNull(late.EveFor(Exam, exams));
    }

    [TestMethod]
    [DataRow(ReviewRecall.Remembered)]
    [DataRow(ReviewRecall.Forgotten)]
    public void Validating_the_eve_adds_a_review_and_nothing_else(ReviewRecall recall)
    {
        var tracking = Finished();

        var result = tracking.ValidateEve(At(Eve), null, Eve, recall, ReviewConfidence.Sure);

        var done = result.Ok();
        Assert.AreEqual(new EveReviewed(Eve), result.Outcome);
        Assert.AreEqual(tracking.State, done.State, "elle reste archivée, repos compris");
        Assert.AreEqual(tracking.Counters, done.Counters);
        Assert.HasCount(tracking.History.Length + 1, done.History);
        var review = (ReviewEvent)done.History[^1];
        Assert.AreEqual(("Veille", Eve, Eve, 0, 1), (review.StepLabel, review.Day, review.PlannedOn, review.DaysLate, review.CycleNumber));
        Assert.AreEqual((recall == ReviewRecall.Forgotten, (ReviewConfidence?)ReviewConfidence.Sure, (StartOrigin?)null), (review.Forgotten, review.Confidence, review.Origin));
        Assert.IsNull(done.EveFor(Eve, Exams), "faite ou oubliée, elle ne revient pas pour cet examen");
        Assert.IsTrue(Tracking.Restore(done.State, done.Counters, done.History).IsSuccess, "le fichier de suivi se relit");
    }

    [TestMethod]
    public void On_the_day_of_the_exam_the_eve_is_one_day_late_or_dated_the_day_before()
    {
        var tracking = Finished();

        Assert.AreEqual(1, ((ReviewEvent)tracking.ValidateEve(At(Exam), null, Eve).Ok().History[^1]).DaysLate);
        var dated = (ReviewEvent)tracking.ValidateEve(At(Exam), Eve, Eve).Ok().History[^1];
        Assert.AreEqual((Eve, 0), (dated.Day, dated.DaysLate));
    }

    [TestMethod]
    public void The_eve_is_refused_before_its_day_in_the_future_or_twice()
    {
        var tracking = Finished();

        var early = tracking.ValidateEve(At(Exam), Eve.AddDays(-1), Eve).Refused();
        Assert.AreEqual(TrackingErrorCode.BeforeExamEve, early.Code);
        Assert.AreEqual("Cette fiche revient la veille de l'examen : choisissez le 2026-12-09 ou après.", early.Message);
        Assert.AreEqual(TrackingErrorCode.FutureDate, tracking.ValidateEve(At(Eve), Exam, Eve).Refused().Code);
        Assert.AreEqual(TrackingErrorCode.BeforeLastReview, tracking.ValidateEve(At(Eve), End.AddDays(-1), Eve).Refused().Code);
        Assert.AreEqual(TrackingErrorCode.NotArchived, SheetCreatedOn(Start).ValidateEve(At(Eve), null, Eve).Refused().Code);

        var done = tracking.ValidateEve(At(Eve), null, Eve).Ok();
        Assert.AreEqual(TrackingErrorCode.AlreadyReviewed, done.ValidateEve(At(Eve), null, Eve).Refused().Code);
        Assert.AreEqual(TrackingErrorCode.AlreadyReviewed, done.ValidateReview(At(Eve), null, Rules).Refused().Code);
        Assert.AreEqual(TrackingErrorCode.NotActive, tracking.ValidateReview(At(Eve), null, Rules).Refused().Code);
    }

    [TestMethod]
    public void A_restarted_sheet_has_its_steps_again_after_an_eve()
    {
        var done = Finished().ValidateEve(At(Eve), null, Eve).Ok();

        var restarted = done.Restart(At(Exam), ReviewSequence.Default).Ok();

        Assert.AreEqual((2, "J1", Exam.AddDays(1)), (restarted.Cycle!.Number, restarted.Cycle.StepLabel, restarted.Cycle.DueDate));
        Assert.IsNull(restarted.EveFor(Exam, Exams));
    }

    [TestMethod]
    public void Two_computers_that_validated_the_same_eve_keep_both_reviews()
    {
        var tracking = Finished();
        var here = tracking.ValidateEve(At(Eve), null, Eve).Ok();
        var there = tracking.ValidateEve(new(Eve, At(Eve).Instant.AddHours(2)), null, Eve, ReviewRecall.Forgotten).Ok();

        var merged = TrackingMerge.Merge(here, there, ReviewSequence.Default, Rules);

        Assert.IsNotNull(merged);
        Assert.HasCount(2, merged.History.OfType<ReviewEvent>().Where(review => review.StepLabel == ExamEve.Label).ToList());
        Assert.AreEqual(tracking.Archive, merged.Archive);
        Assert.IsNull(merged.EveFor(Eve, Exams));
    }

    [TestMethod]
    public void The_projection_stops_at_the_eve_and_adds_it_once_the_cycle_is_over()
    {
        var cycle = SheetCreatedOn(Start).Cycle!;

        var steps = cycle.ProjectedSteps(Start, Exam, Exams, comesBack: true);
        CollectionAssert.AreEqual(ToTheEve, steps.Select(cycle.LabelOf).ToArray());
        Assert.AreEqual((End, Eve), (steps[^2].Date, steps[^1].Date));
        Assert.HasCount(4, cycle.ProjectedSteps(Start, Exam, Exams), "un passage n'y revient pas");
        Assert.HasCount(4, cycle.ProjectedSteps(Start, Eve.AddDays(-1), Exams, comesBack: true), "au-delà de la période");

        // L'examen avant la fin du cycle : le J14 est ramené à la veille ; le J30, après l'examen, suit son cours.
        ExamDate[] sooner = [new("Partiel", D(2026, 9, 20))];
        CollectionAssert.AreEqual(
            new[] { D(2026, 9, 5), D(2026, 9, 12), D(2026, 9, 19), D(2026, 10, 19) },
            cycle.ProjectedSteps(Start, Exam, sooner, comesBack: true).Select(step => step.Date).ToArray());
    }

    [TestMethod]
    public void A_custom_sequence_follows_the_same_rule()
    {
        var tracking = Tracking.Start(At(Start), ReviewSequence.Create([0, 1]).Sequence!, StartOrigin.Creation).Ok().ReviewedOnTime(Rules);

        Assert.AreEqual(ArchiveReason.EndOfCycle, tracking.Archive?.Reason);
        Assert.AreEqual(Eve, tracking.EveFor(Eve, Exams)?.Day);
    }

    [TestMethod]
    public void A_step_forgotten_at_the_end_still_leaves_the_sheet_time_to_come_back()
    {
        var tracking = SheetCreatedOn(Start);
        while (tracking.Cycle!.Step < tracking.Cycle.Sequence.LastStep)
        {
            tracking = tracking.ReviewedOnTime(Rules);
        }

        // Oubliée au J30, elle garde son cycle ; ce n'est qu'une fois terminé qu'elle reviendra la veille.
        tracking = tracking.ValidateReview(At(tracking.DueDate()), null, Rules, ReviewRecall.Forgotten).Ok();
        Assert.IsNotNull(tracking.Cycle);
        Assert.IsNull(tracking.EveFor(End, Exams));
        while (tracking.Cycle is not null)
        {
            tracking = tracking.ReviewedOnTime(Rules);
        }
        // J14 le 9 novembre, J30 le 9 décembre : la veille d'un examen le 10, elle vient d'être vue.
        Assert.AreEqual(Eve, tracking.LastSeen);
        Assert.IsNull(tracking.EveFor(Eve, Exams));
        Assert.AreEqual(Exam, tracking.EveFor(Eve, [new("Concours blanc", Exam.AddDays(1))])?.Day);
    }

    private static Tracking Finished()
    {
        var tracking = SheetCreatedOn(Start);
        while (tracking.Cycle is not null)
        {
            tracking = tracking.ReviewedOnTime(Rules);
        }
        return tracking;
    }
}
