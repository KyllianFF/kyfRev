using KyfRev.Application.Tests.Support;
using KyfRev.Application.Text;

namespace KyfRev.Application.Tests;

/// <summary>
/// Rangée 37A : deux copies d'une fiche, coupées en parties à leurs titres, rapprochées par titre ; la fiche fusionnée se
/// compose avec ce qui est choisi pour chacune ; les mots qui changent se voient. Puis les cas d'usage, sur un vrai coffre.
/// </summary>
[TestClass]
public sealed class SheetMergeTests
{
    private const string Header = "---\nid: f_01M69JFV54D3MA7W49Z91KQBM7\ntitre: La mitose\n---\n";
    private const string Here = Header + "# La mitose\n\nUne division.\n\n## Prophase\n\nCondensation.\n\n## Métaphase\n\nAlignement sur la plaque.\n\n## Anaphase\n\nSéparation.\n\n## À retenir\n\nQuatre phases.\n";
    private const string Copy = Header + "# La mitose\n\nUne division.\n\n## Prophase\n\nCondensation des chromosomes.\n\n## Métaphase\n\nAlignement sur la plaque équatoriale.\n\n## Anaphase\n\nSéparation.\n\n## Télophase\n\nDeux noyaux.\n\n## À retenir\n\nCinq phases.\n";

    [TestMethod]
    public void The_parts_are_matched_by_their_title()
    {
        var parts = SheetMerge.Parts(Here, Copy);

        Assert.AreEqual("|Same, La mitose|Same, Prophase|Different, Métaphase|Different, Anaphase|Same, Télophase|OnlyCopy, À retenir|Different", Shape(parts));
        Assert.IsTrue(parts[0].IsHeader);
        Assert.AreEqual(4, SheetMerge.Differences(Here, Copy));
        Assert.AreEqual("Alignement sur la plaque équatoriale.", parts[3].Copy!.Body);
        Assert.AreEqual("0123456", string.Concat(parts.Select(part => part.Index)));
    }

    private static string Shape(IEnumerable<MergePart> parts) => string.Join(", ", parts.Select(part => $"{part.Title}|{part.Kind}"));

    [TestMethod]
    public void The_merged_sheet_takes_what_was_chosen_part_by_part()
    {
        var parts = SheetMerge.Parts(Here, Copy);
        var choices = parts.Select(part => part.DefaultChoice).ToArray();
        Assert.AreEqual("Here Here Unresolved Unresolved Here Copy Unresolved", string.Join(' ', choices));
        var hands = new string?[parts.Length];
        choices[2] = MergeChoice.BothHereFirst;
        choices[3] = MergeChoice.Copy;
        choices[6] = MergeChoice.Hand;
        hands[6] = "Quatre ou cinq phases, selon le livre.";

        var merged = SheetMerge.Compose(parts, choices, hands);

        Assert.AreEqual(
            Header + "# La mitose\n\nUne division.\n\n## Prophase\n\nCondensation.\n\nCondensation des chromosomes.\n\n## Métaphase\n\nAlignement sur la plaque équatoriale.\n\n## Anaphase\n\nSéparation.\n\n## Télophase\n\nDeux noyaux.\n\n## À retenir\n\nQuatre ou cinq phases, selon le livre.\n",
            merged);
        choices[2] = MergeChoice.BothCopyFirst;
        StringAssert.Contains(SheetMerge.Compose(parts, choices, hands), "Condensation des chromosomes.\n\nCondensation.\n", StringComparison.Ordinal);
        choices[5] = MergeChoice.Leave;
        Assert.DoesNotContain("Télophase", SheetMerge.Compose(parts, choices, hands), "laissée de côté");
        choices[3] = MergeChoice.Unresolved;
        Assert.DoesNotContain("Métaphase", SheetMerge.Compose(parts, choices, hands), "une partie sans choix n'y est pas encore");
    }

    [TestMethod]
    public void Each_part_allows_only_the_choices_that_make_sense()
    {
        var parts = SheetMerge.Parts(Here, Copy.Replace("titre: La mitose", "titre: La mitose\ntags: [bio]", StringComparison.Ordinal));
        var header = parts[0];
        Assert.AreEqual(MergePartKind.Different, header.Kind);
        Assert.IsTrue(header.Allows(MergeChoice.Copy));
        Assert.IsFalse(header.Allows(MergeChoice.BothHereFirst), "l'en-tête n'a qu'un identifiant");
        Assert.AreEqual("---\nid: x\n---\n", header.TextOf(MergeChoice.Hand, "---\nid: x\n---"));
        Assert.IsTrue(parts[1].Allows(MergeChoice.Here));
        Assert.IsFalse(parts[1].Allows(MergeChoice.Copy), "identique : rien à choisir");
        var only = parts.Single(part => part.Kind == MergePartKind.OnlyCopy);
        Assert.IsTrue(only.Allows(MergeChoice.Leave));
        Assert.IsFalse(only.Allows(MergeChoice.Here));
        Assert.AreEqual("## Télophase\n\nÀ la main.\n\n", only.TextOf(MergeChoice.Hand, "À la main."));
        Assert.AreEqual(string.Empty, only.TextOf(MergeChoice.Leave));
        var different = parts.Single(part => part.Title == "Métaphase");
        Assert.IsTrue(different.Allows(MergeChoice.BothCopyFirst));
        Assert.IsFalse(different.Allows(MergeChoice.Leave));
        Assert.IsFalse(different.Allows(MergeChoice.Unresolved));
        Assert.AreEqual("## Métaphase\n\n", different.TextOf(MergeChoice.Hand));

        var onlyHere = SheetMerge.Parts(Copy, Here).Single(part => part.Kind == MergePartKind.OnlyHere);
        Assert.AreEqual((MergeChoice.Here, true, false), (onlyHere.DefaultChoice, onlyHere.Allows(MergeChoice.Leave), onlyHere.Allows(MergeChoice.Copy)));
    }

    [TestMethod]
    public void Renamed_parts_face_each_other_and_texts_without_titles_are_one_part()
    {
        var renamed = SheetMerge.Parts("## A\n\nun\n\n## B\n\ndeux\n", "## A\n\nun\n\n## Bis\n\ndeux bis\n");
        Assert.AreEqual("|Same, A|Same, B|Different", Shape(renamed));
        Assert.AreEqual("Bis", renamed[2].Copy!.Title);

        var uneven = SheetMerge.Parts("## A\n\nun\n\n## B\n\ndeux\n", "## A\n\nun\n\n## C\n\ntrois\n\n## D\n\nquatre\n");
        Assert.AreEqual("|Same, A|Same, B|OnlyHere, C|OnlyCopy, D|OnlyCopy", Shape(uneven));

        var plain = SheetMerge.Parts("Un texte.\n", "Un autre texte.\n");
        Assert.AreEqual("|Same, |Different", Shape(plain));
        Assert.AreEqual(string.Empty, plain[0].Here!.Text, "sans en-tête");

        var titled = SheetMerge.Parts("# Titre\n\nUn texte.\n", "# Titre\n\nUn texte.\r\n");
        Assert.AreEqual(MergePartKind.Same, titled[1].Kind, "les fins de ligne ne comptent pas");
        Assert.AreEqual("Titre", titled[1].Title);

        var unclosed = SheetMerge.Parts("---\nid: x\nsans fin\n", "---\nid: x\nsans fin\n");
        Assert.AreEqual(string.Empty, unclosed[0].Here!.Text, "un en-tête sans fin n'en est pas un");

        var fenced = SheetMerge.Parts("## A\n\n```\n## pas un titre\n```\n\n## B\n\nb\n", "## A\n\n```\n## pas un titre\n```\n\n## B\n\nb2\n");
        Assert.AreEqual("|Same, A|Same, B|Different", Shape(fenced));

        var oneSided = SheetMerge.Parts("Début.\n\n## A\n\na\n\n## B\n\nb\n", "## A\n\na\n\n## B\n\nb\n");
        Assert.AreEqual(MergePartKind.Different, oneSided[1].Kind, "le début n'est qu'ici");
        Assert.AreEqual(string.Empty, oneSided[1].Copy!.Text);

        var noTitlesThere = SheetMerge.Parts("\n## A\n\na\n\n## B\n\nb\n", "\n");
        Assert.HasCount(4, noTitlesThere);
    }

    [TestMethod]
    public void Everything_is_checked()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => SheetMerge.Parts(null!, ""));
        Assert.ThrowsExactly<ArgumentNullException>(() => SheetMerge.Parts("", null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => SheetMerge.Compose(null!, [], []));
        Assert.ThrowsExactly<ArgumentNullException>(() => SheetMerge.Compose([], null!, []));
        Assert.ThrowsExactly<ArgumentNullException>(() => SheetMerge.Compose([], [], null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => WordDiff.Of(null!, ""));
        Assert.ThrowsExactly<ArgumentNullException>(() => WordDiff.Of("", null!));
        Assert.AreEqual("a\n\n", SheetMerge.Join("a\n\n", string.Empty));
        Assert.AreEqual(("b\n", string.Empty, "a\n"), (SheetMerge.Join(string.Empty, "b"), SheetMerge.Join(string.Empty, string.Empty), SheetMerge.Join("a", string.Empty)));
    }

    [TestMethod]
    public void The_words_that_change_are_marked_on_each_side()
    {
        var (left, right) = WordDiff.Of(
            "Chaque chromatide est reliée à un pôle par les microtubules.",
            "Les kinétochores des chromatides sœurs s'attachent aux microtubules des deux pôles.");

        Assert.AreEqual("Chaque chromatide est reliée à un pôle par les", string.Concat(left.Where(run => run.Changed).Select(run => run.Text)));
        Assert.IsTrue(right.Any(run => run.Changed && run.Text == "Les kinétochores des chromatides sœurs s'attachent aux"));
        Assert.AreEqual(" microtubules.", string.Concat(left.Where(run => !run.Changed).Select(run => run.Text)));

        var (same, also) = WordDiff.Of("Un texte.", "Un texte.");
        Assert.IsFalse(same.Any(run => run.Changed) || also.Any(run => run.Changed));
        var (empty, full) = WordDiff.Of(string.Empty, "Nouveau");
        Assert.IsEmpty(empty);
        Assert.IsTrue(full.Single().Changed);

        var long1 = string.Join(' ', Enumerable.Range(0, 1100).Select(i => $"m{i}"));
        var long2 = long1 + " fin";
        var (big, bigger) = WordDiff.Of(long1, long2);
        Assert.IsTrue(big.All(run => run.Changed) && bigger.All(run => run.Changed), "trop long : tout est montré changé");
        var (bigSame, _) = WordDiff.Of(long1, long1);
        Assert.IsFalse(bigSame.Any(run => run.Changed));
    }

    [TestMethod]
    public void The_use_cases_read_merge_and_undo_on_a_real_vault()
    {
        using var folder = new TestFolder();
        using var test = new TestApplication(FakeTime.AtLocal(2026, 11, 27, 9, 0));
        Assert.IsNull(test.App.Vaults.Create(folder.Vault).OpenError);
        var app = test.App;
        var id = app.Sheets.Create("Biologie", "La mitose", null).Value;
        var path = Path.Combine(folder.Vault, "fiches", "Biologie", "La mitose.md");
        var copyPath = Path.Combine(folder.Vault, "fiches", "Biologie", "La mitose (copie en conflit de PORTABLE 2026-11-27).md");
        File.WriteAllText(copyPath, File.ReadAllText(path) + "\nAjout.\n");
        File.WriteAllText(Path.Combine(folder.Vault, "citations", "C.md"), "c\n");
        File.WriteAllText(Path.Combine(folder.Vault, "citations", "C (conflicted copy).md"), "c2\n");

        var health = app.Maintenance.Analyze().Value;
        var summary = health.SheetConflicts.Single();
        Assert.AreEqual((id, 1), (summary.Id, summary.Differences));
        Assert.AreEqual("citations/C (conflicted copy).md", health.KeepableConflicts.Single().CopyPath);

        var conflict = app.Maintenance.ReadConflict(summary.CopyPath).Value;
        var done = app.Maintenance.MergeConflict(conflict, conflict.CopyText).Value;
        Assert.AreEqual(conflict.CopyText, File.ReadAllText(path));
        Assert.HasCount(1, app.Maintenance.SettledConflicts().Value);
        Assert.IsTrue(app.Maintenance.UndoConflict(done.Record).Succeeded);
        Assert.IsTrue(File.Exists(copyPath));
        Assert.IsFalse(app.Maintenance.UndoConflict(done.Record).Succeeded);
        Assert.IsTrue(app.Maintenance.KeepConflictSide("citations/C (conflicted copy).md", keepCopy: false).Succeeded);
        Assert.ThrowsExactly<ArgumentNullException>(() => app.Maintenance.MergeConflict(null!, ""));
        Assert.IsFalse(app.Maintenance.ReadConflict("fiches/absente.md").Succeeded);
    }
}
