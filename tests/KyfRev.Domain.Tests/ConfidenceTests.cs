using CsCheck;
using KyfRev.Domain.Reviews;
using static KyfRev.Domain.Tests.Support.Dates;

namespace KyfRev.Domain.Tests;

/// <summary>Sûr ou hésitant, avant de voir (rangée 32D) : c'est inscrit dans la révision, et le calendrier n'en dépend pas.</summary>
[TestClass]
public sealed class ConfidenceTests
{
    private static readonly ReminderRules Rules = ReminderRules.Default;

    [TestMethod]
    public void What_was_said_is_written_in_the_review()
    {
        var sheet = SheetCreatedOn(D(2026, 10, 9));

        var sure = sheet.ValidateReview(At(D(2026, 10, 10)), null, Rules, ReviewRecall.Remembered, confidence: ReviewConfidence.Sure).Ok();
        var hesitant = sheet.ValidateReview(At(D(2026, 10, 10)), null, Rules, ReviewRecall.Forgotten, confidence: ReviewConfidence.Hesitant).Ok();
        var silent = sheet.ValidateReview(At(D(2026, 10, 10)), null, Rules).Ok();

        Assert.AreEqual(ReviewConfidence.Sure, ((ReviewEvent)sure.History[^1]).Confidence);
        Assert.AreEqual(ReviewConfidence.Hesitant, ((ReviewEvent)hesitant.History[^1]).Confidence);
        Assert.IsNull(((ReviewEvent)silent.History[^1]).Confidence);
        Assert.IsNull(sure.Verify());
    }

    /// <summary>Quelle que soit la confiance dite, l'étape et l'échéance sont celles d'une révision sans elle.</summary>
    [TestMethod]
    public void The_calendar_does_not_depend_on_confidence()
    {
        Gen.Select(Gen.Int[0, 5], Gen.Int[0, 30], Gen.Bool, Gen.Int[0, 2]).Sample((steps, late, forgotten, said) =>
        {
            var sheet = SheetCreatedOn(D(2026, 10, 9));
            for (var step = 0; step < steps; step++)
            {
                sheet = sheet.ReviewedOnTime(Rules);
            }
            if (sheet.Cycle is not { } cycle)
            {
                return;
            }
            var day = cycle.DueDate.AddDays(late);
            var recall = forgotten ? ReviewRecall.Forgotten : ReviewRecall.Remembered;
            ReviewConfidence? confidence = said switch
            {
                0 => null,
                1 => ReviewConfidence.Sure,
                _ => ReviewConfidence.Hesitant,
            };

            var with = sheet.ValidateReview(At(day), null, Rules, recall, confidence: confidence);
            var without = sheet.ValidateReview(At(day), null, Rules, recall);

            Assert.AreEqual(without.Outcome, with.Outcome);
            Assert.AreEqual(without.Ok().State, with.Ok().State);
            Assert.AreEqual(without.Ok().Counters, with.Ok().Counters);
            var review = without.Ok().History.OfType<ReviewEvent>().Last();
            Assert.AreEqual(review with { Confidence = confidence }, with.Ok().History.OfType<ReviewEvent>().Last());
        });
    }
}
