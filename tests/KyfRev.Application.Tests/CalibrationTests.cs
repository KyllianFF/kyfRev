using System.Collections.Immutable;
using KyfRev.Application.Model;
using KyfRev.Domain.Reviews;

namespace KyfRev.Application.Tests;

/// <summary>Sûr ou hésitant, avant de voir (rangée 32D) : le tableau de Statistiques, lu dans l'historique.</summary>
[TestClass]
public sealed class CalibrationTests
{
    private static readonly DateOnly Today = new(2026, 11, 28);

    private static readonly ImmutableArray<string> Sequence = ["J1", "J3", "J7", "J14", "J30"];

    private static MeasuredItem Item(string id, string title, params RecallMark[] marks) =>
        new(MeasuredKind.Sheet, id, id, title, string.Empty, [], InReview: true, HasComment: true, [.. marks]);

    private static RecallMark Said(int daysAgo, string? step, bool forgotten, ReviewConfidence? confidence) =>
        new(Today.AddDays(daysAgo), step, forgotten) { Confidence = confidence };

    private static IEnumerable<RecallMark> Many(int count, bool forgotten, ReviewConfidence confidence) =>
        Enumerable.Range(1, count).Select(day => Said(-(day % 60), "J7", forgotten, confidence));

    [TestMethod]
    public void Sure_and_hesitant_count_what_was_found_and_what_was_forgotten()
    {
        var first = Item("a", "Mitochondrie", [.. Many(21, forgotten: false, ReviewConfidence.Sure), Said(-3, "J7", true, ReviewConfidence.Sure), Said(-10, "J3", true, ReviewConfidence.Sure)]);
        var second = Item("b", "OSPF", [.. Many(11, forgotten: false, ReviewConfidence.Hesitant), .. Many(9, forgotten: true, ReviewConfidence.Hesitant)]);
        var third = Item("c", "ARP", Said(-1, "J1", true, ReviewConfidence.Sure), Said(-1, "J1", false, null), Said(-200, "J1", true, ReviewConfidence.Sure));
        var history = new ReviewHistory(Today, Sequence, [first, second, third]);

        var table = Calibration.Of(history, 12);

        Assert.IsTrue(table.HasAny);
        Assert.AreEqual((ReviewConfidence.Sure, 21, 3), (table.Sure.Confidence, table.Sure.Found, table.Sure.Forgotten));
        Assert.AreEqual(24, table.Sure.Total);
        Assert.IsTrue(table.Sure.IsEnough);
        Assert.AreEqual(21.0 / 24, table.Sure.FoundShare, 1e-9);
        Assert.AreEqual((11, 9), (table.Hesitant.Found, table.Hesitant.Forgotten));
        Assert.IsTrue(table.Hesitant.IsEnough, "20 révisions : assez");
        Assert.AreEqual("ARP Mitochondrie", string.Join(" ", table.SureButForgotten.Select(entry => entry.Item.Title)), "du plus récent au plus ancien ; l'oubli d'il y a 200 jours est hors de la période");
        Assert.AreEqual(Today.AddDays(-3), table.SureButForgotten[1].Last.Day, "le dernier « sûr mais oublié » de l'élément");
        Assert.AreEqual(25, Calibration.Of(history, 52).Sure.Total, "sur 52 semaines, l'ancien oubli compte");
    }

    [TestMethod]
    public void Without_anything_said_the_table_is_empty()
    {
        var history = new ReviewHistory(Today, Sequence, [Item("a", "Sans rien dire", Said(-1, "J1", true, null), Said(-2, null, false, null))]);

        var table = Calibration.Of(history, 12);

        Assert.IsFalse(table.HasAny);
        Assert.AreEqual(0, table.Sure.Total);
        Assert.AreEqual(0.0, table.Hesitant.FoundShare);
        Assert.IsFalse(table.Sure.IsEnough);
        Assert.IsEmpty(table.SureButForgotten);
        Assert.ThrowsExactly<ArgumentNullException>(() => Calibration.Of(null!, 12));
    }
}
