using System.Collections.Immutable;
using KyfRev.Application.Model;
using KyfRev.Application.Tests.Support;
using KyfRev.Application.Text;
using KyfRev.Domain.Reviews;

namespace KyfRev.Application.Tests;

/// <summary>Les mesures de la révision (rangée 32) : ce qui reste à chaque étape, et ce qui résiste.</summary>
[TestClass]
public sealed class ReviewMeasuresTests
{
    private static readonly DateOnly Today = new(2026, 11, 28);

    private static readonly ImmutableArray<string> Sequence = ["J1", "J3", "J7", "J14", "J30"];

    private static readonly HashSet<string> Nobody = [];

    [TestMethod]
    public void Each_step_counts_what_was_found_and_what_was_forgotten_over_the_period()
    {
        var english = Item("a", "Anglais", marks: [.. Many(30, "J14", forgotten: false), .. Many(12, "J14", forgotten: true), .. Many(5, "J30", forgotten: false), Mark(-200, "J1", true)]);
        var biology = Item("b", "Biologie", tags: ["bac"], marks: [.. Many(25, "J1", forgotten: false), Reminder(-1, forgotten: true), Reminder(-2, forgotten: false)]);
        var history = new ReviewHistory(Today, Sequence, [english, biology]);

        var rows = Retention.Rows(history, Retention.Filter(RetentionScope.Vault, null), 12);

        Assert.AreEqual("J1 J3 J7 J14 J30 Rappels", string.Join(" ", rows.Select(row => row.Label)));
        var j14 = rows[3];
        Assert.AreEqual(30, j14.Validated);
        Assert.AreEqual(12, j14.Forgotten);
        Assert.AreEqual(42, j14.Total);
        Assert.IsTrue(j14.IsEnough);
        Assert.AreEqual(12.0 / 42, j14.ForgottenShare, 1e-9);
        Assert.AreEqual(25, rows[0].Total, "l'oubli d'il y a 200 jours est hors de la période");
        Assert.IsFalse(rows[4].IsEnough, "5 révisions : trop peu pour un chiffre");
        Assert.AreEqual(0.0, rows[1].ForgottenShare, "sans révision, pas de part");
        var reminders = rows[^1];
        Assert.IsTrue(reminders.IsReminders);
        Assert.AreEqual(1, reminders.Validated);
        Assert.AreEqual(1, reminders.Forgotten);
        Assert.AreSame(j14, Retention.Fragile(rows));

        Assert.AreEqual(26, Retention.Rows(history, _ => true, 52)[0].Total, "sur 52 semaines, l'ancien oubli compte");
        Assert.AreEqual(42, Retention.Rows(history, Retention.Filter(RetentionScope.Folder, "Anglais"), 12)[3].Total);
        Assert.AreEqual(0, Retention.Rows(history, Retention.Filter(RetentionScope.Tag, "bac"), 12)[3].Total);
        Assert.AreEqual(25, Retention.Rows(history, Retention.Filter(RetentionScope.Tag, "bac"), 12)[0].Total);
    }

    [TestMethod]
    public void The_most_fragile_step_needs_enough_reviews_and_reminders_are_not_a_step()
    {
        RetentionRow[] rows =
        [
            new("J1", false, 18, 2),
            new("J7", false, 15, 5),
            new("J14", false, 15, 5),
            new("J30", false, 1, 9),
            new(Retention.RemindersLabel, true, 10, 20),
        ];

        Assert.AreEqual("J14", Retention.Fragile(rows)?.Label, "à égalité, la plus lointaine");
        Assert.IsNull(Retention.Fragile([new("J1", false, 20, 0), new("J3", false, 2, 2)]), "rien d'oublié, ou trop peu");
        Assert.ThrowsExactly<ArgumentNullException>(() => Retention.Fragile(null!));
    }

    [TestMethod]
    public void Steps_of_an_older_sequence_stay_in_the_order_of_their_days()
    {
        var item = Item("a", string.Empty, marks: [Mark(-1, "J2", false), Mark(-2, "Jx", false), Mark(-3, "J60", false)]);

        var steps = Retention.StepsOf(new ReviewHistory(Today, Sequence, [item]));

        Assert.AreEqual("J1 J2 J3 J7 J14 J30 J60 Jx", string.Join(" ", steps));
        Assert.ThrowsExactly<ArgumentNullException>(() => Retention.StepsOf(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => Retention.Rows(null!, _ => true, 4));
        Assert.ThrowsExactly<ArgumentNullException>(() => Retention.Rows(new ReviewHistory(Today, Sequence, []), null!, 4));
    }

    [TestMethod]
    public void Folders_take_their_subfolders_and_the_root_stays_alone()
    {
        Assert.IsTrue(Retention.InFolder("Sciences/Biologie", "Sciences"));
        Assert.IsTrue(Retention.InFolder("Sciences", "Sciences"));
        Assert.IsFalse(Retention.InFolder("Sciences2", "Sciences"));
        Assert.IsTrue(Retention.InFolder(string.Empty, string.Empty));
        Assert.IsFalse(Retention.InFolder("Sciences", string.Empty));
        Assert.ThrowsExactly<ArgumentNullException>(() => Retention.InFolder(null!, "a"));
        Assert.ThrowsExactly<ArgumentNullException>(() => Retention.InFolder("a", null!));

        var history = new ReviewHistory(Today, Sequence,
        [
            Item("a", "Sciences/Biologie", tags: ["bac", "SVT"], marks: [Mark(-1, "J1", false)]),
            Item("b", string.Empty, marks: [Mark(-1, "J1", false)]),
            Item("c", "Histoire", tags: ["oral"], marks: []),
        ]);
        Assert.AreEqual("|Sciences|Sciences/Biologie", string.Join("|", Retention.Folders(history)), "un dossier sans révision n'est pas proposé");
        Assert.AreEqual("|Sciences", string.Join("|", Retention.TopFolders(history)));
        Assert.AreEqual("bac SVT", string.Join(" ", Retention.Tags(history)));
        Assert.AreEqual(new DateOnly(2026, 11, 1), Retention.PeriodStart(Today, 4));
        Assert.IsTrue(Retention.Filter(RetentionScope.Folder, null)(history.Items[2]), "sans choix, tout est gardé");
        Assert.ThrowsExactly<ArgumentNullException>(() => Retention.Folders(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => Retention.Tags(null!));
    }

    [TestMethod]
    public void An_item_resists_after_the_threshold_of_forgettings_since_its_creation()
    {
        var subjunctive = Item("f_sub", "Espagnol", marks: [Mark(-60, "J1", true), Mark(-50, "J1", true), Mark(-40, "J3", false), Mark(-30, "J3", true), Mark(-20, "J1", true), Mark(-4, "J7", true), Mark(-3, "J1", false), Reminder(-1, forgotten: true)]);
        var ospf = Item("p_ospf", "Réseau", kind: MeasuredKind.Definition, marks: [Mark(-30, "J1", true), Mark(-20, "J1", true), Mark(-10, "J3", true), Mark(-2, "J3", true)]);
        var eigrp = Item("p_eigrp", "Réseau", kind: MeasuredKind.Definition, marks: [Mark(-30, "J1", true), Mark(-20, "J1", true), Mark(-10, "J3", true)]);
        var archived = Item("f_old", "Histoire", inReview: false, marks: [.. Enumerable.Range(1, 6).Select(day => Mark(-day, "J1", true))]);
        var dismissed = Item("f_tu", "Latin", marks: [.. Enumerable.Range(1, 6).Select(day => Mark(-day, "J1", true))]);
        var history = new ReviewHistory(Today, Sequence, [subjunctive, ospf, eigrp, archived, dismissed]);
        var asked = new List<string>();

        var resisting = Resistance.Find(history, Resistance.DefaultThreshold, new HashSet<string> { "f_tu" }, id =>
        {
            asked.Add(id);
            return new SheetShape(7, 1150, 0);
        });

        Assert.AreEqual("f_sub p_ospf", string.Join(" ", resisting.Select(item => item.Item.Id)), "les plus oubliés d'abord ; ni archivé, ni écarté");
        var first = resisting[0];
        Assert.AreEqual(5, first.Forgotten);
        Assert.AreEqual(7, first.Reviews, "les rappels ne sont pas des révisions");
        Assert.AreEqual(Mark(-4, "J7", true), first.Last);
        Assert.AreEqual(new SheetShape(7, 1150, 0), first.Shape);
        Assert.AreEqual("f_sub", asked.Single(), "seule une fiche a une forme à lire");
        var second = resisting[1];
        Assert.IsNull(second.Shape);
        Assert.AreSame(eigrp, second.ForgottenWith, "oubliée trois fois le même jour qu'EIGRP");
        Assert.AreEqual(3, second.ForgottenTogether);
        Assert.IsNull(first.ForgottenWith);
        Assert.AreEqual(0, first.ForgottenTogether);

        Assert.HasCount(4, Resistance.Find(history, 1, Nobody, _ => null), "le seuil ne descend pas sous deux : EIGRP en est, et celui qu.on avait écarté revient");
        Assert.IsEmpty(Resistance.Find(history, 99, Nobody, _ => null), "ni au-dessus de vingt");
        Assert.ThrowsExactly<ArgumentNullException>(() => Resistance.Find(null!, 4, Nobody, _ => null));
        Assert.ThrowsExactly<ArgumentNullException>(() => Resistance.Find(history, 4, null!, _ => null));
        Assert.ThrowsExactly<ArgumentNullException>(() => Resistance.Find(history, 4, Nobody, null!));
    }

    [TestMethod]
    public void A_sheet_splits_at_the_first_heading_level_that_has_two_headings()
    {
        const string body = "Avant tout.\n\n# Mitose\n\n## Prophase\n\nLa chromatine.\n\n```\n## pas un titre\n```\n\n## Métaphase ##\n\n- un\n- deux\n\n## Anaphase\n";

        var parts = SheetParts.Split(body);

        Assert.AreEqual("|Prophase|Métaphase|Anaphase", string.Join("|", parts.Select(part => part.Title)), "un début qui dit quelque chose est une partie à lui");
        Assert.AreEqual("Avant tout.\n\n# Mitose\n\n", parts[0].Text);
        Assert.AreEqual(0, parts[0].HeadingLength, "le début de la fiche n'a pas de titre à lui");
        Assert.AreEqual("## Métaphase ##\n\n- un\n- deux\n\n", parts[2].Text);
        Assert.AreEqual("- un\n- deux\n\n", parts[2].Body);
        var blank = SheetParts.Split("\n\n## Un\nA\n## Deux\nB");
        Assert.HasCount(2, blank, "un début vide va avec la première partie");
        Assert.AreEqual(8, blank[0].HeadingLength);
        Assert.AreEqual(2, SheetParts.ShapeOf("Intro.\n\n## A\n\nx\n\n## B\n\ny").Parts, "le début n'est pas une partie de plus");
        Assert.AreEqual(3, SheetParts.WordCount("l'état, c'est 1789"));
        Assert.ThrowsExactly<ArgumentNullException>(() => SheetParts.WordCount(null!));
        Assert.AreEqual(body, string.Concat(parts.Select(part => part.Text)), "rien ne se perd");

        var plain = SheetParts.Split("# Seul titre\n\nDu texte.");
        Assert.AreEqual("Seul titre", plain.Single().Title);
        Assert.AreEqual(string.Empty, SheetParts.Split("Sans titre.").Single().Title);
        var titled = SheetParts.Split("## Un\r\nA\r\n## Deux\r\nB");
        Assert.AreEqual(7, titled[0].HeadingLength, "une première partie qui commence par son titre");
        Assert.AreEqual("B", titled[1].Body);
        Assert.ThrowsExactly<ArgumentNullException>(() => SheetParts.Split(null!));
    }

    [TestMethod]
    public void The_shape_of_a_sheet_says_if_it_is_long_or_a_list()
    {
        var shape = SheetParts.ShapeOf("## Un\n\n1. a\n2) b\n* c\n+ d\n- e\n- f\n\n## Deux\n\n```\n- pas une ligne de liste\n```\n");

        Assert.AreEqual(2, shape.Parts);
        Assert.AreEqual(6, shape.ListItems);
        Assert.IsTrue(shape.IsList);
        Assert.IsTrue(shape.CanSplit);
        Assert.IsFalse(shape.IsLong);
        Assert.IsTrue(new SheetShape(1, SheetShape.LongWords, 0).IsLong);
        Assert.IsTrue(new SheetShape(SheetShape.ManyParts, 10, 0).IsLong);
        Assert.IsFalse(new SheetShape(1, 10, 0).CanSplit);
        Assert.ThrowsExactly<ArgumentNullException>(() => SheetParts.ShapeOf(null!));
    }

    [TestMethod]
    public void The_use_cases_measure_an_open_vault_without_writing()
    {
        using var folder = new TestFolder();
        using var test = new TestApplication(FakeTime.AtLocal(2026, 10, 1, 9, 0));
        Assert.IsNull(test.App.Vaults.Create(folder.Vault).OpenError);
        var app = test.App;
        var id = app.Sheets.Create("Espagnol", "Le subjonctif", null).Value;
        for (var day = 0; day < 4; day++)
        {
            test.Time.Advance(TimeSpan.FromDays(1));
            Assert.IsTrue(app.Reviews.Validate(ItemKind.Sheet, id, recall: ReviewRecall.Forgotten).Succeeded);
        }

        var measures = app.Reminders.Measures(Resistance.DefaultThreshold, Nobody).Value;

        Assert.AreEqual(4, measures.History.Items.Single().Marks.Length);
        var resisting = measures.Resisting.Single();
        Assert.AreEqual(new SheetShape(1, 0, 0), resisting.Shape, "une fiche vide, lue dans son texte");
        Assert.AreEqual(1, app.Reminders.ResistingCount(Resistance.DefaultThreshold, Nobody).Value);
        Assert.AreEqual(0, app.Reminders.ResistingCount(Resistance.DefaultThreshold, new HashSet<string> { id }).Value);
        Assert.ThrowsExactly<ArgumentNullException>(() => app.Reminders.Measures(4, null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => app.Reminders.ResistingCount(4, null!));
    }

    private static MeasuredItem Item(string id, string folder, MeasuredKind kind = MeasuredKind.Sheet, bool inReview = true, ImmutableArray<string> tags = default, ImmutableArray<RecallMark> marks = default) =>
        new(kind, id, id, id, folder, tags.IsDefault ? [] : tags, inReview, HasComment: true, marks.IsDefault ? [] : marks);

    private static RecallMark Mark(int daysAgo, string step, bool forgotten) => new(Today.AddDays(daysAgo), step, forgotten);

    private static RecallMark Reminder(int daysAgo, bool forgotten) => new(Today.AddDays(daysAgo), null, forgotten);

    private static IEnumerable<RecallMark> Many(int count, string step, bool forgotten) => Enumerable.Range(1, count).Select(day => Mark(-(day % 50), step, forgotten));
}
