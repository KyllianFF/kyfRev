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

    /// <summary>
    /// Sûr ou hésitant (rangée 32D) : « confiance » ne s'écrit que si elle est dite, se relit dans l'historique et l'état, et un
    /// « sûr mais oublié » se signale à la révision suivante, pas le jour même.
    /// </summary>
    [TestMethod]
    public void Confidence_is_written_only_when_said_and_read_back()
    {
        using var folder = TemporaryVault.Empty(storage);
        var store = new VaultStore(storage: folder.Storage);
        string silent;
        string sure;
        string hesitant;
        using (var vault = store.Initialize(folder.Root, On(October(1))))
        {
            silent = vault.CreateSheet(null, "Sans rien dire", "Texte.\n", On(October(1)));
            sure = vault.CreateSheet(null, "Sûr", "Texte.\n", On(October(1)));
            hesitant = vault.CreateSheet(null, "Hésitant", "Texte.\n", On(October(1)));
            vault.ValidateReview(ItemKind.Sheet, silent, On(October(2)));
            vault.ValidateReview(ItemKind.Sheet, sure, On(October(2)), recall: ReviewRecall.Forgotten, confidence: ReviewConfidence.Sure);
            vault.ValidateReview(ItemKind.Sheet, hesitant, On(October(2)), confidence: ReviewConfidence.Hesitant);
            Assert.IsNull(vault.ReviewStateOf(ItemKind.Sheet, sure, October(2)).LastSureButForgotten, "pas le jour même");
        }

        Assert.IsFalse(folder.ReadText($".suivi/fiches/{silent}.json").Contains("confiance", StringComparison.Ordinal), "rien n'est écrit sans elle");
        StringAssert.Contains(folder.ReadText($".suivi/fiches/{sure}.json"), "\"confiance\": \"sur\"", StringComparison.Ordinal);
        StringAssert.Contains(folder.ReadText($".suivi/fiches/{hesitant}.json"), "\"confiance\": \"hesitant\"", StringComparison.Ordinal);
        using var reopened = store.Open(folder.Root, On(October(3)));
        var history = reopened.ReviewHistory(October(3));
        Assert.IsNull(history.Items.Single(item => item.Id == silent).Marks.Single().Confidence);
        Assert.AreEqual(ReviewConfidence.Sure, history.Items.Single(item => item.Id == sure).Marks.Single().Confidence);
        Assert.AreEqual(ReviewConfidence.Hesitant, history.Items.Single(item => item.Id == hesitant).Marks.Single().Confidence);
        Assert.AreEqual(new SureButForgotten("J1", October(2)), reopened.ReviewStateOf(ItemKind.Sheet, sure, October(3)).LastSureButForgotten);
        Assert.IsNull(reopened.ReviewStateOf(ItemKind.Sheet, hesitant, October(3)).LastSureButForgotten);
        Assert.IsNull(reopened.ReviewStateOf(ItemKind.Sheet, silent, October(3)).LastSureButForgotten);

        // Révisé de nouveau, ce n'est plus sa dernière révision : rien ne se signale plus.
        reopened.ValidateReview(ItemKind.Sheet, sure, On(October(3)));
        Assert.IsNull(reopened.ReviewStateOf(ItemKind.Sheet, sure, October(4)).LastSureButForgotten);
    }

    [TestMethod]
    public void An_unknown_confidence_is_refused()
    {
        using var folder = TemporaryVault.Empty(storage);
        var store = new VaultStore(storage: folder.Storage);
        string sheet;
        using (var vault = store.Initialize(folder.Root, On(October(1))))
        {
            sheet = vault.CreateSheet(null, "Sûr", "Texte.\n", On(October(1)));
            vault.ValidateReview(ItemKind.Sheet, sheet, On(October(2)), confidence: ReviewConfidence.Sure);
        }
        var file = $".suivi/fiches/{sheet}.json";
        folder.Write(file, folder.ReadText(file).Replace("\"confiance\": \"sur\"", "\"confiance\": \"peut-etre\"", StringComparison.Ordinal));

        using var reopened = store.Open(folder.Root, On(October(3)));

        Assert.IsFalse(reopened.ReviewHistory(October(3)).Items.Any(item => item.Id == sheet && item.Marks.Length > 0), "un suivi illisible n'est pas lu");
    }
}

/// <summary>Découper une fiche (rangée 32B) : chaque partie choisie devient une fiche qui garde l'étape.</summary>
public abstract class SplitTests(StorageKind storage)
{
    private const string Body = "Le subjonctif.\n\n## Les verbes\n\nHablar, comer.\n\n## Les exceptions\n\nSer, ir.\n\n## Les emplois\n\nLe souhait.\n";

    private static DateOnly October(int day) => new(2026, 10, day);

    private static Moment On(DateOnly day) => new(day, new DateTimeOffset(day, new TimeOnly(12, 0), TimeSpan.Zero));

    [TestMethod]
    public void Each_chosen_part_becomes_a_sheet_at_the_same_step()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, On(October(1)));
        var sheet = vault.CreateSheet("Espagnol", "Le subjonctif", Body, On(October(1)));
        vault.SetTags(sheet, ["bac"], On(October(1)));
        vault.ValidateReview(ItemKind.Sheet, sheet, On(October(2)));
        vault.ValidateReview(ItemKind.Sheet, sheet, On(October(5)));
        var exception = new Anchor("Ser, ir.", "\n\n", "\n", 0, 8, ["Les exceptions"], 0, "sha256:aa");
        vault.CreateAnnotation(sheet, exception, null, On(October(5)));

        var plan = vault.SplitPlanOf(sheet);

        Assert.AreEqual("|Les verbes|Les exceptions|Les emplois", string.Join("|", plan.Select(part => part.Title)));
        Assert.AreEqual("False True False True", string.Join(" ", plan.Select(part => part.CanMove)), "le début reste, la partie annotée aussi");
        Assert.IsTrue(plan[2].IsAnchored);
        Assert.AreEqual(4, plan[1].Words);

        var before = vault.ReviewStateOf(ItemKind.Sheet, sheet, October(5));
        var created = vault.SplitSheet(sheet, [3, 1], On(October(6)));

        Assert.HasCount(2, created);
        var verbs = vault.OpenSheet(created[0], October(6)).Body;
        StringAssert.Contains(verbs, "Hablar, comer.", StringComparison.Ordinal);
        Assert.DoesNotContain("## Les verbes", verbs, "le titre de la partie devient celui de la fiche");
        var state = vault.ReviewStateOf(ItemKind.Sheet, created[0], October(6));
        Assert.AreEqual(before.Step, state.Step, "la partie garde l'étape");
        Assert.AreEqual(before.DueDate, state.DueDate);
        var history = vault.ReviewHistory(October(6));
        var item = history.Items.Single(found => found.Id == created[1]);
        Assert.AreEqual("Les emplois", item.Title);
        Assert.AreEqual("Espagnol", item.Folder);
        Assert.AreEqual("bac", item.Tags.Single());
        var rest = vault.OpenSheet(sheet, October(6)).Body;
        StringAssert.Contains(rest, "## Les exceptions", StringComparison.Ordinal);
        Assert.DoesNotContain("Hablar", rest);
        Assert.DoesNotContain("Le souhait", rest);
        Assert.IsNotEmpty(vault.Versions(sheet), "l'ancien texte est gardé dans les versions");

        Assert.ThrowsExactly<VaultException>(() => vault.SplitSheet(sheet, [0], On(October(6))));
        Assert.ThrowsExactly<VaultException>(() => vault.SplitSheet(sheet, [], On(October(6))));
        Assert.ThrowsExactly<VaultException>(() => vault.SplitSheet(sheet, [9], On(October(6))));
    }

    [TestMethod]
    public void Parts_grouped_into_one_sheet_take_its_title_and_its_folder()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, On(October(1)));
        var sheet = vault.CreateSheet("Espagnol", "Le subjonctif", Body, On(October(1)));
        vault.ValidateReview(ItemKind.Sheet, sheet, On(October(2)));
        var before = vault.ReviewStateOf(ItemKind.Sheet, sheet, October(5));

        var created = vault.SplitSheetInto(sheet, [new KyfRev.Application.Model.SheetSplitGroup("Verbes et emplois", "Espagnol/Grammaire/", [3, 1])], On(October(6))).Single();

        var made = vault.OpenSheet(created, October(6)).Body;
        Assert.IsTrue(made.IndexOf("## Les verbes", StringComparison.Ordinal) is >= 0 and var verbs && made.IndexOf("## Les emplois", StringComparison.Ordinal) > verbs, "les parties gardent leurs titres, dans l'ordre de la fiche");
        var item = vault.ReviewHistory(October(6)).Items.Single(found => found.Id == created);
        Assert.AreEqual(("Verbes et emplois", "Espagnol/Grammaire"), (item.Title, item.Folder));
        Assert.AreEqual(before.Step, vault.ReviewStateOf(ItemKind.Sheet, created, October(6)).Step, "la fiche créée garde l'étape");
        CollectionAssert.Contains(vault.Folders().ToList(), "Espagnol/Grammaire", "le dossier qui manquait est créé");
        var rest = vault.OpenSheet(sheet, October(6)).Body;
        StringAssert.Contains(rest, "## Les exceptions", StringComparison.Ordinal);
        Assert.DoesNotContain("Hablar", rest);

        const string three = "## Un\n\nA.\n\n## Deux\n\nB.\n\n## Trois\n\nC.\n";
        var other = vault.CreateSheet("Espagnol", "Autre", three, On(October(1)));
        Assert.ThrowsExactly<VaultException>(() => vault.SplitSheetInto(other, [new("a", null, [1]), new("b", null, [1])], On(October(6))), "une partie ne part pas deux fois");
        Assert.ThrowsExactly<VaultException>(() => vault.SplitSheetInto(other, [new("a", null, [1]), new("b", null, [])], On(October(6))));
        Assert.ThrowsExactly<ArgumentNullException>(() => vault.SplitSheetInto(other, null!, On(October(6))));
        Assert.HasCount(3, vault.SplitPlanOf(other), "refusé, le découpage n'a rien écrit");

        var two = vault.SplitSheetInto(other, [new(string.Empty, string.Empty, [1]), new(" ", null, [2])], On(October(6)));
        var items = vault.ReviewHistory(October(6)).Items;
        var (atRoot, beside) = (items.Single(found => found.Id == two[0]), items.Single(found => found.Id == two[1]));
        Assert.AreEqual(("Deux", string.Empty), (atRoot.Title, atRoot.Folder), "un dossier vide est la racine ; sans titre, celui de la partie");
        Assert.AreEqual(("Trois", "Espagnol"), (beside.Title, beside.Folder), "sans dossier, celui de la fiche d'origine");
    }

    [TestMethod]
    public void A_passage_found_twice_keeps_every_part_and_a_note_starts_its_parts_at_j0()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, On(October(1)));
        var sheet = vault.CreateSheet(null, "Révolution", "## 1789\n\nLa date.\n\n## 1792\n\nLa date.\n", On(October(1)));
        vault.CreateAnnotation(sheet, new Anchor("La date.", "\n\n", "\n", 0, 8, ["1789"], 0, "sha256:aa"), null, On(October(1)));
        Assert.IsTrue(vault.SplitPlanOf(sheet).All(part => !part.CanMove), "on ne sait pas laquelle le porte");

        var note = vault.CreateSheet(null, "Notes", "## Un\n\nA.\n\n## Deux\n\nB.\n", On(October(1)));
        vault.MakeNote(note, On(October(1)));
        var created = vault.SplitSheet(note, [1], On(October(2))).Single();
        Assert.AreEqual("J1", vault.ReviewStateOf(ItemKind.Sheet, created, October(2)).Step, "une note n'a pas d'étape à donner : la partie part de J0");
    }
}

/// <summary>Découper, sur le disque tel quel.</summary>
[TestClass]
public sealed class SplitOnDiskTests() : SplitTests(StorageKind.Disk);

/// <summary>Découper, sur un coffre chiffré.</summary>
[TestClass]
public sealed class SplitEncryptedTests() : SplitTests(StorageKind.Encrypted);

/// <summary>Sur le disque tel quel.</summary>
[TestClass]
public sealed class MeasuresOnDiskTests() : MeasuresTests(StorageKind.Disk);

/// <summary>Sur un coffre chiffré.</summary>
[TestClass]
public sealed class MeasuresEncryptedTests() : MeasuresTests(StorageKind.Encrypted);
