using KyfRev.Domain.Calendar;
using KyfRev.Domain.Reviews;
using KyfRev.Infrastructure.Vault.Adapters;
using KyfRev.Infrastructure.Vault.Tests.Support;

namespace KyfRev.Infrastructure.Vault.Tests;

/// <summary>Les mesures de la révision (rangée 32) : l'historique de chaque élément, lu sans rien écrire.</summary>
public abstract class MeasuresTests(StorageKind storage)
{
    private static readonly Anchor Passage = new("La prophase", "", " précède", 0, 11, ["Mitose"], 5, "sha256:aa");

    private static readonly Anchor Term = new("prophase", "La ", " précède", 3, 11, ["Mitose"], 5, "sha256:aa");

    private static DateOnly October(int day) => new(2026, 10, day);

    private static Moment On(DateOnly day) => new(day, new DateTimeOffset(day, new TimeOnly(12, 0), TimeSpan.Zero));

    [TestMethod]
    public void The_history_holds_every_review_and_forgets_the_starts()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, On(October(1)));
        var sheet = vault.CreateSheet("Sciences/Biologie", "Mitose", "La prophase précède.\n", On(October(1)));
        vault.SetTags(sheet, ["bac"], On(October(1)));
        var passage = vault.CreateAnnotation(sheet, Passage, null, On(October(1)));
        var definition = vault.CreateDefinition(sheet, Term, new Definition("prophase", "La première phase."), On(October(1)));
        vault.ValidateReview(ItemKind.Sheet, sheet, On(October(2)));
        vault.ValidateReview(ItemKind.Passage, passage, On(October(2)), recall: ReviewRecall.Forgotten);
        vault.ValidateReview(ItemKind.Passage, definition, On(October(2)));
        vault.ValidateReview(ItemKind.Sheet, sheet, On(October(5)), recall: ReviewRecall.Forgotten);

        var history = vault.ReviewHistory(October(5));

        Assert.AreEqual(October(5), history.Day);
        Assert.AreEqual("J1 J3 J7 J14 J30", string.Join(" ", history.Steps));
        var mitosis = history.Items.Single(item => item.Id == sheet);
        Assert.AreEqual(MeasuredKind.Sheet, mitosis.Kind);
        Assert.AreEqual("Mitose", mitosis.Title);
        Assert.AreEqual("Sciences/Biologie", mitosis.Folder);
        Assert.AreEqual("bac", mitosis.Tags.Single());
        Assert.IsTrue(mitosis.InReview);
        CollectionAssert.AreEqual(new[] { new RecallMark(October(2), "J1", false), new RecallMark(October(5), "J3", true) }, mitosis.Marks.ToArray(), "le J0 de la création n'est pas une révision");
        var highlighted = history.Items.Single(item => item.Id == passage);
        Assert.AreEqual(MeasuredKind.Passage, highlighted.Kind);
        Assert.AreEqual(sheet, highlighted.SheetId);
        Assert.AreEqual("La prophase", highlighted.Title);
        Assert.IsFalse(highlighted.HasComment, "un passage sans commentaire");
        Assert.AreEqual("bac", highlighted.Tags.Single(), "les étiquettes de sa fiche");
        Assert.IsTrue(highlighted.Marks.Single().Forgotten);
        var defined = history.Items.Single(item => item.Id == definition);
        Assert.AreEqual(MeasuredKind.Definition, defined.Kind);
        Assert.AreEqual("prophase", defined.Title);
        Assert.IsTrue(defined.HasComment);
    }

    [TestMethod]
    public void A_reminder_counts_as_found_only_when_the_sheet_was_known()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, On(October(1)));
        var sheet = vault.CreateSheet(null, "Mitose", "La prophase.\n", On(October(1)));
        vault.ArchiveSheet(sheet, On(October(2)));
        var day = new DateOnly(2027, 2, 1);
        vault.PrepareDay(On(day));
        vault.HandleReminder(sheet, ReminderOutcome.ReviewEntirely, On(day));

        var item = vault.ReviewHistory(day).Items.Single();

        Assert.AreEqual(new RecallMark(day, null, true), item.Marks.Single());
        Assert.IsTrue(item.Marks.Single().IsReminder);
        Assert.IsTrue(item.InReview, "à revoir entièrement, elle repart à J0");
        Assert.AreEqual(string.Empty, item.Folder);
    }

    [TestMethod]
    public void A_trashed_passage_and_a_note_are_not_in_review()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, On(October(1)));
        var sheet = vault.CreateSheet(null, "Mitose", "La prophase.\n", On(October(1)));
        var passage = vault.CreateAnnotation(sheet, Passage, "Le début.", On(October(1)));
        vault.TrashAnnotation(passage, On(October(2)));
        vault.MakeNote(sheet, On(October(2)));

        var history = vault.ReviewHistory(October(2));

        Assert.IsTrue(history.Items.All(item => !item.InReview));
        Assert.IsTrue(history.Items.Single(item => item.Id == passage).HasComment);
    }

    [TestMethod]
    public void The_shape_of_a_sheet_comes_from_its_text()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, On(October(1)));
        var sheet = vault.CreateSheet(null, "Révolution", "## 1789\n\n- La Bastille\n- Les états généraux\n\n## 1792\n\nLa République.\n", On(October(1)));

        var shape = vault.SheetShapeOf(sheet);

        Assert.AreEqual(new SheetShape(2, 9, 2), shape);
        Assert.IsNull(vault.SheetShapeOf("f_inconnue"));
    }
}

/// <summary>Sur le disque tel quel.</summary>
[TestClass]
public sealed class MeasuresOnDiskTests() : MeasuresTests(StorageKind.Disk);

/// <summary>Sur un coffre chiffré.</summary>
[TestClass]
public sealed class MeasuresEncryptedTests() : MeasuresTests(StorageKind.Encrypted);
