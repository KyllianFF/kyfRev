using KyfRev.Application.Model;
using KyfRev.Domain.Calendar;
using KyfRev.Domain.Reviews;

namespace KyfRev.Application.Tests;

/// <summary>Ce que la barre de révision sait d'une fiche archivée qui revient la veille d'un examen.</summary>
[TestClass]
public sealed class ReviewStateEveTests
{
    private static readonly DateOnly Eve = new(2026, 12, 9);
    private static readonly ExamEve Coming = new(Eve, "Concours blanc");
    private static readonly string[] CycleOnly = ["J0", "J1", "J3", "J7", "J14", "J30"];
    private static readonly string[] CycleThenEve = [.. CycleOnly, "Veille"];

    [TestMethod]
    public void Before_its_day_the_eve_is_only_announced()
    {
        var state = ReviewState.Of(Finished(), Eve.AddDays(-1), Coming);

        Assert.AreEqual((ReviewStatus.Archived, Coming, false), (state.Status, state.Eve, state.IsEveDue));
        Assert.AreEqual((null, null), (state.Step, state.DueDate));
        CollectionAssert.AreEqual(CycleOnly, state.Steps.Select(step => step.Label).ToArray());
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    public void From_its_day_on_the_eve_is_the_step_to_do(int late)
    {
        var state = ReviewState.Of(Finished(), Eve.AddDays(late), Coming);

        Assert.AreEqual((ReviewStatus.Archived, true), (state.Status, state.IsEveDue), "elle reste archivée");
        Assert.AreEqual(("Veille", (DateOnly?)Eve, late), (state.Step, state.DueDate, state.DaysLate));
        CollectionAssert.AreEqual(CycleThenEve, state.Steps.Select(step => step.Label).ToArray());
        Assert.IsNull(state.Steps[^1].DoneOn);
    }

    [TestMethod]
    public void An_eve_already_done_is_shown_once_until_the_next_one()
    {
        var done = Finished().ValidateEve(On(Eve), null, Eve).Tracking!;

        var after = ReviewState.Of(done, Eve);
        Assert.IsFalse(after.IsEveDue);
        CollectionAssert.AreEqual(CycleThenEve, after.Steps.Select(step => step.Label).ToArray());
        Assert.AreEqual(Eve, after.Steps[^1].DoneOn);

        var next = ReviewState.Of(done, Eve.AddDays(10), new ExamEve(Eve.AddDays(10), "Oral"));
        CollectionAssert.AreEqual(CycleThenEve, next.Steps.Select(step => step.Label).ToArray());
        Assert.IsNull(next.Steps[^1].DoneOn, "celle qui reste à faire");
    }

    private static Moment On(DateOnly day) => new(day, new DateTimeOffset(day, new TimeOnly(8, 0), TimeSpan.Zero));

    private static Tracking Finished()
    {
        var tracking = Tracking.Start(On(new DateOnly(2026, 9, 1)), ReviewSequence.Default, StartOrigin.Creation).Tracking!;
        while (tracking.Cycle is { } cycle)
        {
            tracking = tracking.ValidateReview(On(cycle.DueDate), null, ReminderRules.Default).Tracking!;
        }
        return tracking;
    }
}
