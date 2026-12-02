using KyfRev.Domain.Calendar;
using KyfRev.Domain.Reviews;
using static KyfRev.Domain.Tests.Support.Dates;

namespace KyfRev.Domain.Tests;

/// <summary>
/// Rangée 37A : le suivi d'une fiche écrit sur deux postes qui ne se voyaient pas se réunit seul. Chaque révision des deux
/// postes est gardée une fois, et l'étape attendue se recalcule ; quand les deux histoires ne s'accordent pas, rien n'est
/// réuni.
/// </summary>
[TestClass]
public sealed class TrackingMergeTests
{
    private static readonly ReminderRules Rules = ReminderRules.Default;
    private static readonly ReviewSequence Sequence = ReviewSequence.Default;

    /// <summary>Le jour donné, à l'heure donnée (temps universel) : deux postes ne valident pas au même instant.</summary>
    private static Moment AtHour(DateOnly day, int hour) => new(day, new DateTimeOffset(day.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.Zero));

    private static Tracking Review(Tracking tracking, DateOnly day, int hour = 12, ReviewRecall recall = ReviewRecall.Remembered) =>
        tracking.ValidateReview(AtHour(day, hour), null, Rules, recall).Ok();

    /// <summary>J0 le 12/11, J1 le 13/11, J3 le 15/11 : J7 est attendu le 22/11.</summary>
    private static Tracking Common() => Review(Review(SheetCreatedOn(D(2026, 11, 12)), D(2026, 11, 13)), D(2026, 11, 15));

    [TestMethod]
    public void When_the_copy_holds_everything_here_and_more_its_state_is_taken()
    {
        var here = Common();
        var portable = Review(here, D(2026, 11, 22), hour: 9);

        var merged = TrackingMerge.Merge(here, portable, Sequence, Rules);

        Assert.AreSame(portable, merged);
        Assert.AreEqual(("J14", D(2026, 12, 6)), (merged!.Cycle!.StepLabel, merged.DueDate()));
        Assert.AreSame(here, TrackingMerge.Merge(here, here, Sequence, Rules), "rien de nouveau : rien ne change");
        Assert.AreSame(portable, TrackingMerge.Merge(portable, here, Sequence, Rules), "ici, déjà tout : ici reste");
    }

    [TestMethod]
    public void Reviews_made_on_both_computers_are_each_kept_once_and_the_step_is_recalculated()
    {
        var common = Common();
        // Ici, J7 le 22 ; sur l'autre poste, J7 aussi le 23 (il ne voyait pas celle d'ici), puis J14 n'est pas encore fait.
        var here = Review(common, D(2026, 11, 22), hour: 8);
        var portable = Review(common, D(2026, 11, 23), hour: 18);

        var merged = TrackingMerge.Merge(here, portable, Sequence, Rules)!;

        Assert.AreEqual(here.History.Length + 1, merged.History.Length, "les deux J7 sont inscrites, une fois chacune");
        Assert.AreEqual("J14", merged.Cycle!.StepLabel, "la même étape ne compte qu'une fois");
        Assert.AreEqual(D(2026, 11, 22), merged.Cycle.LastReview);
        Assert.AreEqual(here.DueDate(), merged.DueDate(), "l'échéance d'ici est gardée, au même point");
        Assert.IsNull(merged.Verify());
        CollectionAssert.AreEqual(merged.History.ToArray(), TrackingMerge.Merge(portable, here, Sequence, Rules)!.History.ToArray(), "l'ordre des instants, d'un côté comme de l'autre");
    }

    [TestMethod]
    public void A_review_only_on_the_other_computer_moves_the_step_forward_from_there()
    {
        var common = Common();
        // Ici, un report de J7 ; là-bas, J7 validé : l'étape avance d'après la révision.
        var here = common.Postpone(AtHour(D(2026, 11, 16), 7), D(2026, 11, 25)).Ok();
        var portable = Review(common, D(2026, 11, 22), hour: 9);

        var merged = TrackingMerge.Merge(here, portable, Sequence, Rules)!;

        Assert.AreEqual(("J14", D(2026, 12, 6)), (merged.Cycle!.StepLabel, merged.DueDate()));
        Assert.HasCount(here.History.Length + 1, merged.History);
        Assert.IsInstanceOfType<PostponementEvent>(merged.History[^2]);
    }

    [TestMethod]
    public void A_postponement_on_the_current_step_is_replayed()
    {
        var common = Common();
        var here = Review(common, D(2026, 11, 22), hour: 8);
        var portable = common.Postpone(AtHour(D(2026, 11, 22), 20), D(2026, 11, 28)).Ok();
        // Le report vise J7, déjà validé ici : il ne compte plus.
        var merged = TrackingMerge.Merge(here, portable, Sequence, Rules)!;
        Assert.AreEqual(("J14", D(2026, 12, 6)), (merged.Cycle!.StepLabel, merged.DueDate()));

        // Un report de l'étape attendue, lui, compte.
        var later = here.Postpone(AtHour(D(2026, 11, 23), 9), D(2026, 12, 10)).Ok();
        var other = Review(common, D(2026, 11, 22), hour: 8).ValidateReview(AtHour(D(2026, 11, 22), 10), D(2026, 11, 22), Rules).Refused();
        Assert.IsNotNull(other);
        var withModification = here.RecordModification(AtHour(D(2026, 11, 23), 11), ModifiedObject.Comment);
        var replayed = TrackingMerge.Merge(later, withModification, Sequence, Rules)!;
        Assert.AreEqual(("J14", D(2026, 12, 10)), (replayed.Cycle!.StepLabel, replayed.DueDate()));
    }

    [TestMethod]
    public void A_forgotten_review_steps_back_in_the_replay()
    {
        var common = Common();
        var here = Review(common, D(2026, 11, 22), hour: 8, ReviewRecall.Forgotten);
        var portable = common.RecordModification(AtHour(D(2026, 11, 20), 9), ModifiedObject.Passage);

        var merged = TrackingMerge.Merge(here, portable, Sequence, Rules)!;

        Assert.AreEqual(("J3", D(2026, 11, 25)), (merged.Cycle!.StepLabel, merged.DueDate()));
    }

    [TestMethod]
    public void A_suspension_kept_on_one_computer_is_kept()
    {
        var common = Common();
        var here = common.Suspend(AtHour(D(2026, 11, 16), 9)).Ok();
        var portable = common.RecordModification(AtHour(D(2026, 11, 17), 9), ModifiedObject.Comment);

        var merged = TrackingMerge.Merge(here, portable, Sequence, Rules)!;

        Assert.IsTrue(merged.IsSuspended);
        Assert.AreEqual(here.DueDate(), merged.DueDate());

        // Une révision faite là-bas fait avancer l'étape ; la suspension d'ici reste.
        var reviewed = Review(common, D(2026, 11, 22), hour: 9);
        var both = TrackingMerge.Merge(here.RecordModification(AtHour(D(2026, 11, 17), 9), ModifiedObject.Comment), reviewed, Sequence, Rules)!;
        Assert.AreEqual("J14", both.Cycle!.StepLabel);
        Assert.IsTrue(both.IsSuspended);
    }

    [TestMethod]
    public void Restarting_on_both_computers_counts_two_cycles()
    {
        var common = Common();
        var here = common.Restart(AtHour(D(2026, 11, 16), 8), Sequence).Ok();
        var portable = common.Restart(AtHour(D(2026, 11, 17), 8), Sequence).Ok();

        var merged = TrackingMerge.Merge(here, portable, Sequence, Rules)!;

        Assert.AreEqual(new CycleCounters(3, 0, 2), merged.Counters);
        Assert.AreEqual((3, D(2026, 11, 17)), (merged.Cycle!.Number, merged.Cycle.StartedOn));
        Assert.IsNull(merged.Verify());
    }

    [TestMethod]
    public void A_cycle_ended_on_one_computer_and_a_review_on_the_other_ends_archived()
    {
        var here = SheetCreatedOn(D(2026, 1, 1));
        while (here.Cycle!.Step < Sequence.LastStep)
        {
            here = here.ReviewedOnTime(Rules);
        }
        var common = here;
        var ended = common.ReviewedOnTime(Rules);
        Assert.AreEqual(TrackingStatus.Archived, ended.Status);
        var portable = common.RecordModification(new Moment(common.DueDate(), new DateTimeOffset(common.DueDate().ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)), ModifiedObject.Comment);

        var merged = TrackingMerge.Merge(ended, portable, Sequence, Rules)!;

        Assert.AreEqual(TrackingStatus.Archived, merged.Status);
        Assert.AreEqual(ended.Archive, merged.Archive);
        Assert.AreEqual(ended.Counters, merged.Counters);
    }

    [TestMethod]
    public void The_same_cycle_ended_on_both_computers_is_not_merged()
    {
        var here = SheetCreatedOn(D(2026, 1, 1));
        while (here.Cycle!.Step < Sequence.LastStep)
        {
            here = here.ReviewedOnTime(Rules);
        }
        var mine = here.ValidateReview(AtHour(here.DueDate(), 8), null, Rules).Ok();
        var theirs = here.ValidateReview(AtHour(here.DueDate().AddDays(1), 8), null, Rules).Ok();

        Assert.IsNull(TrackingMerge.Merge(mine, theirs, Sequence, Rules), "deux fins pour un cycle : rien n'est réuni, rien n'est perdu");
    }

    [TestMethod]
    public void Reminders_and_inclusions_are_replayed_on_the_archive()
    {
        var archived = Common().ArchiveManually(AtHour(D(2026, 11, 16), 9), Rules).Ok();
        Assert.IsTrue(archived.Archive!.IncludedInReminders);
        var drawn = archived.MarkDrawn(archived.Archive.EligibleOn).Ok();
        var known = drawn.HandleReminder(AtHour(archived.Archive.EligibleOn, 10), ReminderAnswer.Known, Rules, Sequence).Ok();
        var excluded = archived.IncludeInReminders(AtHour(D(2026, 11, 20), 9), include: false).Ok();

        var merged = TrackingMerge.Merge(known, excluded, Sequence, Rules)!;

        Assert.IsFalse(merged.Archive!.IncludedInReminders, "l'exclusion vient après le rappel");
        Assert.AreEqual(1, merged.Archive.RestLevel);
        Assert.IsNull(merged.Verify());

        // Le tirage n'est pas dans l'historique : il se reprend du poste qui l'a fait.
        var note = drawn.RecordModification(AtHour(archived.Archive.EligibleOn, 11), ModifiedObject.Comment);
        var kept = TrackingMerge.Merge(note, archived.RecordModification(AtHour(D(2026, 11, 17), 9), ModifiedObject.Passage), Sequence, Rules)!;
        Assert.AreEqual(archived.Archive.EligibleOn, kept.Archive!.ReminderDrawnOn);

        // « À revoir entièrement » : un nouveau cycle commence.
        var again = drawn.HandleReminder(AtHour(archived.Archive.EligibleOn, 10), ReminderAnswer.ReviewEntirely, Rules, Sequence).Ok();
        var reopened = TrackingMerge.Merge(again, archived.RecordModification(AtHour(D(2026, 11, 17), 9), ModifiedObject.Passage), Sequence, Rules)!;
        Assert.AreEqual(TrackingStatus.Active, reopened.Status);
        Assert.AreEqual(2, reopened.Cycle!.Number);

        // « Certains points à revoir » : le repos repart au premier niveau.
        var some = drawn.HandleReminder(AtHour(archived.Archive.EligibleOn, 10), ReminderAnswer.SomePointsToReview(1), Rules, Sequence).Ok();
        var rested = TrackingMerge.Merge(some, archived.RecordModification(AtHour(D(2026, 11, 17), 9), ModifiedObject.Passage), Sequence, Rules)!;
        Assert.AreEqual(0, rested.Archive!.RestLevel);

        // Sans règles de rappel, un rappel ne se relit pas.
        Assert.IsNull(TrackingMerge.Merge(known, excluded, Sequence, rules: null));
    }

    [TestMethod]
    public void Without_rules_an_archive_has_no_reminder()
    {
        var archived = Common().ArchiveManually(AtHour(D(2026, 11, 16), 9), rules: null).Ok();
        var other = Common().RecordModification(AtHour(D(2026, 11, 17), 9), ModifiedObject.Comment);

        var merged = TrackingMerge.Merge(archived, other, Sequence, rules: null)!;

        Assert.IsFalse(merged.Archive!.IncludedInReminders);
        Assert.AreEqual(D(2026, 11, 16), merged.Archive.EligibleOn);
        Assert.IsFalse(TrackingMerge.Merge(archived, other, Sequence, Rules with { IncludeManualArchiving = false })!.Archive!.IncludedInReminders);
    }

    [TestMethod]
    public void A_restart_after_an_archive_on_the_other_computer_opens_the_next_cycle()
    {
        var archived = Common().ArchiveManually(AtHour(D(2026, 11, 16), 9), Rules).Ok();
        var restarted = archived.Restart(AtHour(D(2026, 11, 18), 9), Sequence).Ok();
        var other = archived.IncludeInReminders(AtHour(D(2026, 11, 17), 9), include: false).Ok();

        var merged = TrackingMerge.Merge(restarted, other, Sequence, Rules)!;

        Assert.AreEqual((TrackingStatus.Active, 2, "J1"), (merged.Status, merged.Cycle!.Number, merged.Cycle.StepLabel));
    }

    [TestMethod]
    public void Histories_that_do_not_hold_together_are_not_merged()
    {
        var common = Common();
        var archivedHere = common.ArchiveManually(AtHour(D(2026, 11, 16), 9), Rules).Ok();
        var archivedThere = common.ArchiveManually(AtHour(D(2026, 11, 17), 9), Rules).Ok();
        Assert.IsNull(TrackingMerge.Merge(archivedHere, archivedThere, Sequence, Rules), "un cycle interrompu deux fois");

        var restartedHere = archivedHere.Restart(AtHour(D(2026, 11, 18), 9), Sequence).Ok();
        var restartedThere = archivedHere.Restart(AtHour(D(2026, 11, 19), 9), Sequence).Ok();
        Assert.IsNull(TrackingMerge.Merge(restartedHere, restartedThere, Sequence, Rules), "deux cycles ouverts à la fois");

        var drawn = archivedHere.MarkDrawn(archivedHere.Archive!.EligibleOn).Ok();
        var again = drawn.HandleReminder(AtHour(archivedHere.Archive.EligibleOn, 10), ReminderAnswer.Known, Rules, Sequence).Ok();
        Assert.IsNull(TrackingMerge.Merge(again, restartedHere, Sequence, Rules), "un rappel sur une fiche remise en révision");
    }

    [TestMethod]
    public void Everything_is_checked()
    {
        var common = Common();
        Assert.ThrowsExactly<ArgumentNullException>(() => TrackingMerge.Merge(null!, common, Sequence, Rules));
        Assert.ThrowsExactly<ArgumentNullException>(() => TrackingMerge.Merge(common, null!, Sequence, Rules));
        Assert.ThrowsExactly<ArgumentNullException>(() => TrackingMerge.Merge(common, common, null!, Rules));
        Assert.HasCount(common.History.Length, TrackingMerge.Union(common.History, common.History));
    }
}
