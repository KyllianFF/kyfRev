using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Application.UseCases;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;
using KyfRev.Rendering;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Ce que chaque vue dit de ce qu'elle n'a pas pu enregistrer : quoi, sous quel nom, et pourquoi. C'est ce que la fermeture lira
/// pour attendre, réessayer ou demander. Ni le texte ni un chemin complet n'y figurent.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class UnsavedTests
{
    private const string Body = "# Mitose\n\n## Partie\n\nUn premier paragraphe avec un mot.\n\nLe second paragraphe, puis la fin.\n";

    private const string CellBody = "# La mitose\n\nLa prophase précède la métaphase.\n";

    private static readonly Anchor Passage = new("La prophase", "", " précède", 0, 11, ["Mitose", "Étapes"], 5, "sha256:aa");

    private static bool Wait(Task<bool> task)
    {
        UiThread.Until(() => task.IsCompleted, TimeSpan.FromSeconds(30));
        return task.Result;
    }

    /// <summary>Un autre programme lit ce fichier, et ne laisse personne le remplacer tant qu'il n'a pas fini.</summary>
    private static FileStream Hold(string file) => new(file, FileMode.OpenOrCreate, FileAccess.Read, FileShare.Read);

    private static string SheetFile(ReadingVault vault) => Path.Combine(vault.Root, "fiches", "Biologie", "Mitose.md");

    private static string AnnotationsFile(ReadingVault vault) => Path.Combine(vault.Root, ".suivi", "annotations", vault.SheetId + ".json");

    private static TextPosition PositionOf(SheetPageViewModel page, string exact)
    {
        var start = page.Reading!.Map.Text.IndexOf(exact, StringComparison.Ordinal);
        Assert.IsGreaterThanOrEqualTo(0, start, exact);
        return new TextPosition(start, start + exact.Length);
    }

    private static SheetPageViewModel Loaded(ReadingVault vault)
    {
        var page = vault.Page();
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading && !page.LoadCommand.IsRunning);
        return page;
    }

    /// <summary>La fiche en écriture, dans le code Markdown, sans vue.</summary>
    private static (SheetPageViewModel Page, MarkdownEditor Surface) Writing(ReadingVault vault)
    {
        var page = Loaded(vault);
        page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => page.Editor is not null);
        var surface = new MarkdownEditor();
        page.Editor!.SaveDelay = TimeSpan.FromHours(1);
        page.Editor.Attach(surface, () => null);
        return (page, surface);
    }

    private static Window Show(UIElement view)
    {
        var window = new Window { Content = new Canvas { Children = { view } }, Left = -10000, Top = -10000, Width = 1300, Height = 900, ShowActivated = false, ShowInTaskbar = false };
        window.Resources.MergedDictionaries.Add(new TestShell().Design.Dictionary);
        window.Show();
        TestShell.Flush();
        return window;
    }

    private static IInputElement? FocusedIn(DependencyObject element) => FocusManager.GetFocusedElement(FocusManager.GetFocusScope(element));

    /// <summary>Un fichier qui répond ce qu'on lui dit de répondre.</summary>
    private sealed class AnsweringFile(Func<Outcome<SaveResult>> save) : IEditedFile
    {
        public EditingUseCases? Versions => null;

        public Outcome<SaveResult> Save(string body, string fingerprint, ulong session) => save();

        public Outcome<string> AddImage(string name, ReadOnlyMemory<byte> content) => Outcome.Refused<string>("non");

        public Task<Outcome<Done>> LetGoAsync(string body, string? known, bool mustKeep) => Task.FromResult(Outcome.Done());

        public Outcome<SaveResult> RestoreVersion(string name, string fingerprint) => Outcome.Refused<SaveResult>("non");

        public Outcome<byte[]> ReadResource(string path) => Outcome.Refused<byte[]>("non");

        public Outcome<IReadOnlyList<VaultSheet>> Sheets() => Outcome.Of<IReadOnlyList<VaultSheet>>([]);
    }

    private sealed class QuietView : ILeaving
    {
        public Task<bool> LeaveAsync() => Task.FromResult(true);
    }

    [TestMethod]
    public void A_view_that_says_nothing_more_has_nothing_left()
    {
        ILeaving view = new QuietView();

        Assert.IsEmpty(view.Unsaved);
        Assert.IsFalse(view.HasUnsavedDraft);
        view.ReturnTo(new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.Held));
    }

    [STATestMethod]
    [DataRow(RefusalCause.Held, true, UnsavedCause.Held)]
    [DataRow(RefusalCause.DiskFull, true, UnsavedCause.DiskFull)]
    [DataRow(RefusalCause.Unreachable, true, UnsavedCause.Unreachable)]
    [DataRow(RefusalCause.Refused, true, UnsavedCause.Refused)]
    [DataRow(RefusalCause.Refused, false, UnsavedCause.Refused)]
    public void A_refused_text_keeps_the_cause_of_the_refusal_until_it_is_saved(RefusalCause refused, bool isRule, UnsavedCause expected)
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var answer = Outcome.Refused<SaveResult>("Ce coffre est ouvert en lecture seule.", refused, isRule);
        var editor = new SheetEditorViewModel(vault.App.Sheets.Open(vault.SheetId).Value, new AnsweringFile(() => answer), FakeEnvironment.Markdown()) { SaveDelay = TimeSpan.FromHours(1) };
        Assert.IsNull(editor.Remaining(UnsavedKind.Sheet, "Mitose"), "pas encore de champ : rien n'a pu être tapé");
        var surface = new MarkdownEditor();
        editor.Attach(surface, () => null);
        Assert.IsNull(editor.Remaining(UnsavedKind.Sheet, "Mitose"));

        surface.Document.Insert(0, "A");
        Assert.IsFalse(Wait(editor.FinishAsync()));

        var reason = refused == RefusalCause.Refused && isRule ? "Ce coffre est ouvert en lecture seule." : null;
        Assert.AreEqual(new Unsaved(UnsavedKind.Sheet, "Mitose", expected, reason), editor.Remaining(UnsavedKind.Sheet, "Mitose"), "la raison ne se dit que si elle apprend quelque chose, et jamais si elle vient du disque");

        answer = Outcome.Of<SaveResult>(new SheetSaved("sha256:neuve"));
        Assert.IsTrue(Wait(editor.FinishAsync()));
        Assert.IsNull(editor.Remaining(UnsavedKind.Sheet, "Mitose"));
    }

    private static string? ReasonOf(string? reason) => new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.Refused, reason).Reason;

    [TestMethod]
    [DataRow(@"Impossible d'accéder à « D:\Cours\Coffre\fiches\Mitose.md » : refusé.")]
    [DataRow("Impossible d'accéder à « D:/Cours/Coffre » : refusé.")]
    [DataRow(@"Access to the path '\\serveur\partage\Coffre' is denied.")]
    [DataRow("« //serveur/partage » ne répond pas.")]
    [DataRow("file:Cours.md est introuvable.")]
    [DataRow(@"« AppData\..\users\prenom » est introuvable.")]
    [DataRow("« ../Users/prenom » est introuvable.")]
    [DataRow("« fiches/Biologie/Mitose.md » n'est pas encodé en UTF-8.")]
    [DataRow(@"« Schemas\s_01.json » est introuvable.")]
    [DataRow(".suivi/coffre.json est illisible.")]
    [DataRow("« Mitose.ressources/a.png » est refusée.")]
    [DataRow("« D:\u202E\\Cours » est refusé.", DisplayName = "un chemin coupé par une marque invisible")]
    public void A_reason_that_would_name_a_path_is_left_out(string reason) => Assert.IsNull(ReasonOf(reason));

    [TestMethod]
    public void A_reason_without_a_path_is_kept_for_a_refusal_only()
    {
        const string plain = "Ce coffre est ouvert en lecture seule : rien ne s'y écrit. Passez en écriture pour le modifier.";
        Assert.AreEqual(plain, ReasonOf(plain));
        foreach (var kept in new[] { "Le terme « a:b » est trop long.", "Le profil: rien.", "Les fiches et/ou schémas, 3 km/h.", "Les sous-fiches/annexes." })
        {
            Assert.AreEqual(kept, ReasonOf(kept));
        }
        Assert.IsNull(ReasonOf(null));
        Assert.IsNull(ReasonOf(" \n"));
        Assert.IsNull(new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.Held, plain).Reason, "les autres causes se disent d'elles-mêmes");
    }

    [TestMethod]
    public void A_name_is_shown_on_one_line_and_never_upside_down()
    {
        static string NameOf(string name) => new Unsaved(UnsavedKind.Sheet, name, UnsavedCause.Held).Name;

        Assert.AreEqual("Mitose", NameOf("Mitose"));
        Assert.AreEqual(string.Empty, NameOf(" \r\n\t"));
        Assert.AreEqual("Cours 1 la mitose", NameOf("\tCours 1 \r\n\u2028 la\u0007 mitose\u0085"));
        Assert.AreEqual("cours.md", NameOf("\u202Ecours\u202C.\u2066m\u2069\u200Fd\u061C"), "ni marque de sens d'écriture, ni ce qu'elle ferait de la suite");
        Assert.AreEqual("Réseau\u00A0: 👨‍👩‍👧 et é", NameOf("Réseau\u00A0: 👨‍👩‍👧 et é"), "l'espace insécable, l'émoji composé et l'accent à part restent");

        // Coupé vers 120 caractères, entre deux signes.
        Assert.AreEqual(new string('a', 120), NameOf(new string('a', 120)));
        Assert.AreEqual(new string('a', 120) + "…", NameOf(new string('a', 121)));
        Assert.AreEqual(new string('a', 115) + "…", NameOf(new string('a', 115) + "👨‍👩‍👧 la suite"), "une famille coupée n'en serait plus une");
        Assert.AreEqual("e\u0301\u0301\u0301", NameOf("e" + new string('\u0301', 200)), "trois accents au plus par lettre");
        var reason = ReasonOf(string.Concat(Enumerable.Repeat("un mot, ", 40)))!;
        Assert.AreEqual(string.Concat(Enumerable.Repeat("un mot, ", 15)).TrimEnd() + "…", reason, "une phrase aussi");
    }

    [TestMethod]
    public void A_name_keeps_no_invisible_sign_but_those_of_an_emoji()
    {
        static string NameOf(string name) => new Unsaved(UnsavedKind.Sheet, name, UnsavedCause.Held).Name;

        // Ce qui ne se voit pas ferait passer deux noms pour un, ou un nom vide pour un nom.
        Assert.AreEqual("Mitose", NameOf("\u200BMi\u2060to\u00ADse\uFEFF\u034F"));
        foreach (var blank in new[] { "\u3164", "\u115F\u1160\uFFA0", "\u200B \u2060", "\u0301\u200D", "\uFE0F", "\u00AD", "\U000E0001" })
        {
            Assert.AreEqual(string.Empty, NameOf(blank), "un nom sans signe visible est vide");
        }

        // Les émojis gardent ce qui les compose : liant, sélecteur de variante, cabochon, teinte, marques d'un drapeau.
        foreach (var emoji in new[] { "👨\u200D👩\u200D👧", "❤\uFE0F", "1\uFE0F\u20E3", "👍🏽", "🏴\U000E0067\U000E0062\U000E0073\U000E0063\U000E0074\U000E007F", "🇫🇷" })
        {
            Assert.AreEqual(emoji, NameOf(emoji));
        }
        Assert.AreEqual("a\u0301\u0302\u0303 b\u0301", NameOf("a\u0301\u0302\u0303\u0304\u0305 b\u0301"), "chaque lettre compte ses accents");
    }

    [TestMethod]
    public void Tags_stay_only_in_a_flag_and_neither_annotations_nor_the_blank_braille_cell_make_a_name()
    {
        static string NameOf(string name) => new Unsaved(UnsavedKind.Sheet, name, UnsavedCause.Held).Name;

        // Des étiquettes hors d'un drapeau écriraient un texte caché dans le nom.
        Assert.AreEqual("Mitose", NameOf("Mi\U000E0068\U000E0069to\U000E007Fse"));
        Assert.AreEqual(string.Empty, NameOf("\U000E0041\U000E0042"));
        Assert.AreEqual("\U0001F3F4\U000E0067\U000E0062\U000E0077\U000E006C\U000E0073\U000E007F OSPF", NameOf("\U0001F3F4\U000E0067\U000E0062\U000E0077\U000E006C\U000E0073\U000E007F OSPF"), "le drapeau du pays de Galles reste");
        Assert.AreEqual("\U0001F3F4 OSPF", NameOf("\U0001F3F4 \U000E0067\U000E0062 OSPF"), "une étiquette séparée du drapeau ne le suit plus");
        Assert.AreEqual("\U0001F3F4\U000E0067\U000E007F x", NameOf("\U0001F3F4\U000E0067\U000E007F\U000E0062 x"), "après l'étiquette de fin, la suite n'est plus du drapeau");

        // Après un drapeau, 32 étiquettes au plus, la fin comprise : sans fin à temps, aucune ne reste.
        static string Tags(int count) => string.Concat(Enumerable.Repeat("\U000E0061", count));
        Assert.AreEqual("\U0001F3F4 x", NameOf("\U0001F3F4" + Tags(5) + " x"), "sans étiquette de fin");
        Assert.AreEqual("\U0001F3F4" + Tags(31) + "\U000E007F x", NameOf("\U0001F3F4" + Tags(31) + "\U000E007F x"), "la fin à la 32e");
        Assert.AreEqual("\U0001F3F4 x", NameOf("\U0001F3F4" + Tags(32) + "\U000E007F x"), "la fin à la 33e : trop tard");
        Assert.AreEqual("\U0001F3F4x", NameOf("\U0001F3F4" + Tags(40) + "x"));

        // Annotations interlinéaires, case vide du braille : rien de visible.
        Assert.AreEqual("Mitose", NameOf("\ufff9Mi\ufffato\ufffbse"));
        Assert.AreEqual(string.Empty, NameOf("\u2800\u2800"));
        Assert.AreEqual("a\u2800b", NameOf("a\u2800b"), "parmi des lettres, elle reste ce qu'elle est");
    }

    [TestMethod]
    [DataRow("« Ｃ：＼Ｃｏｕｒｓ » est refusé.", DisplayName = "en pleine largeur")]
    [DataRow("« C:\u200B\\Cours » est refusé.", DisplayName = "coupé par une espace de largeur nulle")]
    [DataRow("« ﬁches/Mitose.md » est refusé.", DisplayName = "en ligature")]
    [DataRow("« ／／serveur／partage » ne répond pas.", DisplayName = "en barres pleine largeur")]
    public void A_path_written_with_lookalike_signs_is_still_a_path(string reason) => Assert.IsNull(ReasonOf(reason));

    [TestMethod]
    public void What_is_left_never_tells_its_name_when_it_is_written_down()
    {
        var left = new Unsaved(UnsavedKind.Definition, "Apoptose", UnsavedCause.Refused, "La fiche « Mitose » est introuvable.");
        Assert.AreEqual("Definition, Refused", left.ToString());
        Assert.AreEqual("Definition, Refused", $"{left}");

        var refusal = Refusal.Of(Outcome.Refused<int>("La fiche « Mitose » est tenue.", RefusalCause.Held));
        Assert.AreEqual("Held", refusal.ToString());
        Assert.AreEqual("La fiche « Mitose » est tenue.", refusal!.Value.Error, "son message reste, pour qui l'a demandé");
        Assert.IsNull(Refusal.Of(Outcome.Of(3)));
    }

    [STATestMethod]
    public void A_sheet_held_or_changed_elsewhere_is_named_by_its_title()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (page, surface) = Writing(vault);
        surface.Document.Insert(0, "Ajout. ");
        Assert.AreEqual(UnsavedCause.Refused, page.Unsaved.Single().Cause, "pas encore tenté : rien ne dit pourquoi");

        using (Hold(SheetFile(vault)))
        {
            Assert.IsFalse(Wait(page.LeaveAsync()));
            Assert.AreEqual(new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.Held), page.Unsaved.Single());
        }

        // Changée ailleurs entre-temps : les deux versions attendent un choix.
        File.AppendAllText(SheetFile(vault), "Ailleurs.\n");
        Assert.IsFalse(Wait(page.LeaveAsync()));
        Assert.AreEqual(new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.Conflict), page.Unsaved.Single());
        Assert.IsFalse(Wait(page.LeaveAsync()), "réessayer ne tranche pas à sa place");

        page.Editor!.KeepMineCommand.Execute(null);
        UiThread.Until(() => page.Editor.State == SaveState.Saved);
        Assert.IsTrue(Wait(page.LeaveAsync()));
        Assert.IsEmpty(page.Unsaved);
        page.ReturnTo(new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.Held));
    }

    [STATestMethod]
    public void A_text_whose_page_is_silent_says_so_unless_it_is_refused_first()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        using var visual = new VisualEditor(string.Empty, _ => Outcome.Refused<byte[]>("non"), new FakeSpelling(), FakeEnvironment.WebData);
        var refused = true;
        var file = new AnsweringFile(() => refused ? Outcome.Refused<SaveResult>("Plus de place.", RefusalCause.DiskFull) : Outcome.Of<SaveResult>(new SheetSaved("sha256:neuve")));
        var editor = new SheetEditorViewModel(vault.App.Sheets.Open(vault.SheetId).Value, file, new EditorEnvironment(new FakeSpelling(), FakeEnvironment.WebData)) { SaveDelay = TimeSpan.FromHours(1) };
        editor.Attach(new MarkdownEditor(), () => visual);
        visual.Receive(new ReadyEvent());
        visual.Receive(new TextLoadedEvent());
        visual.Receive(new TextEvent(null, Body + "Suite.\n"));
        visual.Receive(new EditedEvent());

        Assert.IsFalse(Wait(editor.FinishAsync()));
        Assert.IsTrue(visual.IsSilent);
        Assert.AreEqual(UnsavedCause.DiskFull, editor.Remaining(UnsavedKind.Sheet, "Mitose")!.Cause, "ce que kyfRev a reçu n'est même pas enregistré");

        refused = false;
        Assert.IsFalse(Wait(editor.FinishAsync()));
        Assert.AreEqual(new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.Silent), editor.Remaining(UnsavedKind.Sheet, "Mitose"));

        visual.Receive(new TextEvent(1, Body + "Suite et fin.\n"));
        Assert.IsFalse(visual.IsSilent);
        Assert.IsTrue(Wait(editor.FinishAsync()));
        Assert.IsNull(editor.Remaining(UnsavedKind.Sheet, "Mitose"));
    }

    [STATestMethod]
    public void An_open_input_is_left_with_the_text_and_keeps_its_own_cause()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: true);
        var page = Loaded(vault);
        var asked = 0;
        page.InputFocusAsked += (_, _) => asked++;

        page.StartAnnotatingCommand.Execute(PositionOf(page, "premier"));
        Assert.IsEmpty(page.Unsaved, "ouverte, mais vide");
        page.EditorComment = "Pourquoi ?";
        using (Hold(AnnotationsFile(vault)))
        {
            Assert.IsFalse(Wait(page.LeaveAsync()));
            Assert.AreEqual(new Unsaved(UnsavedKind.Comment, "Mitose", UnsavedCause.Held), page.Unsaved.Single());
            page.ReturnTo(page.Unsaved[0]);
            Assert.AreEqual(1, asked);
        }
        Assert.IsTrue(Wait(page.LeaveAsync()));
        Assert.IsEmpty(page.Unsaved);

        page.StartDefiningCommand.Execute(PositionOf(page, "second"));
        page.EditorTerm = string.Empty;
        page.EditorExplanation = "Ce qui se dit.";
        Assert.IsFalse(Wait(page.LeaveAsync()));
        Assert.AreEqual(new Unsaved(UnsavedKind.Definition, "Mitose", UnsavedCause.Incomplete), page.Unsaved.Single(), "sans terme, le nom est celui de la fiche");
        page.EditorTerm = " Second ";
        page.EditorExplanation = " ";
        Assert.IsFalse(Wait(page.LeaveAsync()));
        Assert.AreEqual(new Unsaved(UnsavedKind.Definition, "Second", UnsavedCause.Incomplete), page.Unsaved.Single());

        page.EditorExplanation = "Ce qui suit le premier.";
        Assert.IsTrue(Wait(page.LeaveAsync()));
        Assert.IsFalse(page.IsEditing);
        var created = vault.App.Sheets.Open(vault.SheetId).Value.Annotations.Single(annotation => annotation.Anchor.Exact == "second");
        Assert.AreEqual(new Definition("Second", "Ce qui suit le premier."), created.Definition);
    }

    [STATestMethod]
    public void What_is_typed_while_an_input_is_saved_goes_to_the_same_passage()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var page = Loaded(vault);
        page.StartAnnotatingCommand.Execute(PositionOf(page, "premier"));
        page.EditorComment = "Pourquoi";

        // L'enregistrement attend le coffre, occupé : on écrit encore, et « Enregistrer » est cliqué par-dessus.
        Task<bool> leaving;
        using (new VaultHold(vault.App))
        {
            leaving = page.LeaveAsync();
            TestShell.Flush();
            Assert.IsTrue(page.IsEditing, "la saisie reste ouverte pendant qu'elle s'enregistre");
            page.EditorComment = "Pourquoi ?";
            page.AnswerEditorCommand.Execute(true);
        }
        Assert.IsTrue(Wait(leaving));
        UiThread.Until(() => !page.AnswerEditorCommand.IsRunning);

        Assert.IsFalse(page.IsEditing);
        Assert.AreEqual("Pourquoi ?", vault.App.Sheets.Open(vault.SheetId).Value.Annotations.Single().Comment, "un seul passage, avec tout ce qui a été écrit");
    }

    [STATestMethod]
    public void An_input_asked_while_the_one_before_is_saved_opens_once_it_is()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var page = Loaded(vault);
        page.StartAnnotatingCommand.Execute(PositionOf(page, "premier"));
        page.EditorComment = "Le premier.";

        using (new VaultHold(vault.App))
        {
            page.AnswerEditorCommand.Execute(true);
            Assert.IsFalse(page.IsEditing);
            page.StartAnnotatingCommand.Execute(PositionOf(page, "second"));
            page.StartDefiningCommand.Execute(PositionOf(page, "mot"));
            Assert.IsFalse(page.IsEditing, "la place est encore à la première");
            Assert.AreEqual("Le premier.", page.EditorComment);
        }
        UiThread.Until(() => page.IsEditing);
        Assert.HasCount(1, page.Passages);
        Assert.AreEqual((string.Empty, false), (page.EditorComment, page.EditsDefinition), "la première demandée, vide ; l'autre ne prend pas sa place");
        page.EditorComment = "Le second.";
        Assert.IsTrue(Wait(page.LeaveAsync()));

        var comments = vault.App.Sheets.Open(vault.SheetId).Value.Annotations.ToDictionary(annotation => annotation.Anchor.Exact, annotation => annotation.Comment);
        Assert.AreEqual(("Le premier.", "Le second."), (comments["premier"], comments["second"]));

        // Redemandée avant la fin de son propre enregistrement, une annotation se rouvre sur ce qu'elle est devenue.
        var entry = page.Passages.Single(passage => passage.Annotation.Anchor.Exact == "premier");
        page.StartEditingCommand.Execute(entry);
        page.EditorComment = "Le premier, retouché.";
        using (new VaultHold(vault.App))
        {
            page.AnswerEditorCommand.Execute(true);
            page.StartEditingCommand.Execute(entry);
        }
        UiThread.Until(() => page.IsEditing);
        Assert.AreEqual("Le premier, retouché.", page.EditorComment);
    }

    [STATestMethod]
    public void A_refused_input_keeps_its_place_when_another_was_asked_meanwhile()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: true);
        var page = Loaded(vault);
        page.StartAnnotatingCommand.Execute(PositionOf(page, "premier"));
        page.EditorComment = "Le premier.";

        using (Hold(AnnotationsFile(vault)))
        {
            page.AnswerEditorCommand.Execute(true);
            page.StartAnnotatingCommand.Execute(PositionOf(page, "second"));
            UiThread.Until(() => !page.AnswerEditorCommand.IsRunning && !page.StartAnnotatingCommand.IsRunning);

            // Refusée, elle se rouvre avec son texte : une autre par-dessus l'aurait perdu.
            Assert.IsTrue(page.IsEditing && page.HasEditorProblem);
            Assert.AreEqual("Le premier.", page.EditorComment);
            Assert.AreEqual(new Unsaved(UnsavedKind.Comment, "Mitose", UnsavedCause.Held), page.Unsaved.Single());
        }

        Assert.IsTrue(Wait(page.LeaveAsync()));
        Assert.AreEqual("premier", vault.App.Sheets.Open(vault.SheetId).Value.Annotations.Single(annotation => annotation.Comment == "Le premier.").Anchor.Exact);
    }

    [STATestMethod]
    public void Leaving_waits_for_the_answer_already_given_to_an_input()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: true);
        var page = Loaded(vault);
        page.StartAnnotatingCommand.Execute(PositionOf(page, "premier"));
        page.EditorComment = "Pourquoi ?";

        using (Hold(AnnotationsFile(vault)))
        {
            page.AnswerEditorCommand.Execute(true);
            Assert.IsFalse(page.IsEditing, "la fenêtre s'est refermée au clic");
            Assert.IsFalse(Wait(page.LeaveAsync()), "son enregistrement a échoué : il n'est pas oublié");
            Assert.IsTrue(page.IsEditing);
        }

        Assert.IsTrue(Wait(page.LeaveAsync()));
        Assert.AreEqual(1, vault.App.Sheets.Open(vault.SheetId).Value.Annotations.Count(annotation => annotation.Comment == "Pourquoi ?"));
    }

    [STATestMethod]
    public void The_keyboard_comes_back_to_the_open_input()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var page = Loaded(vault);
        var sheet = new SheetPage { DataContext = page, Width = 1200, Height = 800 };
        var window = Show(sheet);
        try
        {
            page.StartAnnotatingCommand.Execute(PositionOf(page, "premier"));
            TestShell.Flush();
            page.ReturnTo(new Unsaved(UnsavedKind.Comment, "Mitose", UnsavedCause.Held));
            Assert.AreSame(sheet.CommentBox, FocusedIn(sheet.CommentBox));

            page.AnswerEditorCommand.Execute(false);
            page.StartDefiningCommand.Execute(PositionOf(page, "second"));
            TestShell.Flush();
            page.ReturnTo(new Unsaved(UnsavedKind.Definition, "second", UnsavedCause.Incomplete));
            Assert.AreSame(sheet.TermBox, FocusedIn(sheet.TermBox));
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_file_from_elsewhere_and_the_item_of_a_session_say_what_they_keep()
    {
        using var ui = new UiThread();
        using var vaults = new TestVaults(AppMode.Development);
        var path = vaults.PathOf("cours-ospf.md");
        File.WriteAllText(path, "# Cours OSPF\n");
        var services = new OutsideFileServices(new OutsideFileUseCases(new KyfRev.Infrastructure.Vault.Files.OutsideFiles()), FakeEnvironment.Markdown(), new RecordingLinks(), vaults.PathOf("Versions"));
        var page = new OutsideFilePageViewModel(path, services);
        Assert.IsEmpty(page.Unsaved);
        page.StartWritingCommand.Execute(null);
        UiThread.Until(() => page.Editor is not null);
        var surface = new MarkdownEditor();
        page.Editor!.SaveDelay = TimeSpan.FromHours(1);
        page.Editor.Attach(surface, () => null);
        surface.Document.Insert(0, "Ajout. ");

        // Une séance ouverte sur lui : ce qu'il garde est ce qu'elle garde.
        var session = new StudySession(vaults.Planned, new DateOnly(2026, 12, 17), [new SessionItem(ItemKind.Sheet, "a", "a")], 0, 0, 0, 0, TimeSpan.Zero, true);
        var study = new StudySessionViewModel(session, new MemorySessions(), TimeProvider.System, (_, _) => page, () => { }, () => { });
        study.Begin();
        using (Hold(path))
        {
            Assert.IsFalse(Wait(study.LeaveAsync()));
            Assert.AreEqual(new Unsaved(UnsavedKind.OutsideFile, "Cours OSPF", UnsavedCause.Held), page.Unsaved.Single());
            CollectionAssert.AreEqual(page.Unsaved.ToArray(), study.Unsaved.ToArray());
            study.ReturnTo(study.Unsaved[0]);
        }

        Assert.IsTrue(Wait(study.LeaveAsync()));
        Assert.IsEmpty(study.Unsaved);
        Assert.AreEqual("Ajout. # Cours OSPF\n", File.ReadAllText(path));

        var other = new StudySessionViewModel(session, new MemorySessions(), TimeProvider.System, (_, _) => new object(), () => { }, () => { });
        other.Begin();
        Assert.IsEmpty(other.Unsaved);
        other.ReturnTo(new Unsaved(UnsavedKind.Sheet, "a", UnsavedCause.Held));
    }

    [STATestMethod]
    public void The_definitions_say_which_ones_are_left_and_why()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(CellBody, passage: false);
        foreach (var (term, explanation) in new[] { ("Mitose", "Division."), ("Noyau", "Il renferme l'ADN."), ("Gène", "Un segment."), ("Zygote", "Une cellule.") })
        {
            Assert.IsTrue(vault.App.Annotations.CreateDefinition(vault.SheetId, Passage, new Definition(term, explanation)).Succeeded);
        }
        var page = new DefinitionsPageViewModel(vault.App.Annotations, new FakeOpener(), vault.App.Sheets) { PlacesPause = TimeSpan.Zero };
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.LoadCommand.IsRunning);
        void Edit(string term, string explanation)
        {
            var row = page.Rows.Single(row => row.Term == term);
            row.EditCommand.Execute(null);
            row.EditedExplanation = explanation;
        }
        Edit("Mitose", " ");
        Edit("Noyau", "Le brouillon d'ici.");
        Edit("Gène", "Un segment d'ADN.");
        Edit("Zygote", "Une cellule.");
        string Stored(string term) => vault.App.Annotations.Definitions().Value.Single(stored => stored.Term == term).Explanation;
        var nucleus = vault.App.Annotations.Definitions().Value.Single(stored => stored.Term == "Noyau");
        Assert.IsTrue(vault.App.Annotations.ModifyDefinition(nucleus.Id, new Definition("Noyau", "Changée dans la fiche.")).Succeeded);
        page.StartNewCommand.Execute(null);
        page.Draft!.Explanation = "Sans terme.";

        using (Hold(AnnotationsFile(vault)))
        {
            Assert.IsTrue(Wait(page.LeaveAsync()), "un brouillon ne garde pas le coffre ouvert ; la fermeture, elle, lira ce qui reste");
        }
        var left = page.Unsaved.ToDictionary(item => item.Name, item => item.Cause);
        Assert.HasCount(4, left);
        Assert.AreEqual((UnsavedCause.Incomplete, UnsavedCause.Conflict, UnsavedCause.Held, UnsavedCause.Incomplete), (left["Mitose"], left["Noyau"], left["Gène"], left[string.Empty]));
        Assert.IsTrue(page.Unsaved.All(item => item.Kind == UnsavedKind.Definition));

        // Retour à l'une d'elles, que la recherche cachait ; puis à la nouvelle.
        var asked = new List<DefinitionRow?>();
        page.InputFocusAsked += (_, row) => asked.Add(row);
        page.Search = "zygote";
        Assert.HasCount(1, page.Rows);
        page.ReturnTo(page.Unsaved.Single(item => item.Name == "Gène"));
        Assert.AreEqual("Gène", asked.Single()!.Term);
        Assert.Contains(asked[0]!, page.Rows);
        page.ReturnTo(page.Unsaved.Single(item => item.Name.Length == 0));
        Assert.IsNull(asked[1]);

        // Rendu : ce qui peut s'enregistrer l'est, le reste attend toujours.
        Assert.IsTrue(Wait(page.LeaveAsync()));
        Assert.HasCount(3, page.Unsaved);
        Assert.AreEqual("Un segment d'ADN.", Stored("Gène"));
        Assert.AreEqual("Changée dans la fiche.", Stored("Noyau"), "rien n'écrase la plus récente");
    }

    [STATestMethod]
    public void A_changed_definition_is_not_written_while_the_glossary_cannot_be_read()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(CellBody, passage: false);
        Assert.IsTrue(vault.App.Annotations.CreateDefinition(vault.SheetId, Passage, new Definition("Mitose", "Division.")).Succeeded);
        var page = new DefinitionsPageViewModel(vault.App.Annotations, new FakeOpener());
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.LoadCommand.IsRunning);
        var row = page.Rows.Single();
        row.EditCommand.Execute(null);
        row.EditedExplanation = "Division de la cellule.";

        // Plus de coffre ouvert : rien ne dit que la définition n'a pas changé ailleurs.
        vault.App.Host.Dispose();
        Assert.IsTrue(Wait(page.LeaveAsync()));

        Assert.AreEqual(new Unsaved(UnsavedKind.Definition, "Mitose", UnsavedCause.Refused, VaultHost.NoVaultOpen), page.Unsaved.Single());
        Assert.AreEqual(VaultHost.NoVaultOpen, page.Error);
        Assert.IsTrue(row.IsEditing);
    }

    [STATestMethod]
    public void A_vault_locked_while_a_definition_is_checked_writes_nothing()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(CellBody, passage: false);
        Assert.IsTrue(vault.App.Annotations.CreateDefinition(vault.SheetId, Passage, new Definition("Mitose", "Division.")).Succeeded);
        var page = new DefinitionsPageViewModel(vault.App.Annotations, new FakeOpener());
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.LoadCommand.IsRunning);
        page.Rows.Single().EditCommand.Execute(null);
        page.Rows.Single().EditedExplanation = "Division de la cellule.";

        Task<bool> leaving;
        using (new VaultHold(vault.App))
        {
            leaving = page.LeaveAsync();
            page.Forget();
        }

        Assert.IsTrue(Wait(leaving));
        Assert.IsEmpty(page.Unsaved, "oublié avec le reste");
        Assert.AreEqual("Division.", vault.App.Annotations.Definitions().Value.Single().Explanation);
    }

    [STATestMethod]
    public void A_complete_definition_with_nowhere_to_hang_says_so()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(CellBody, passage: false);
        var page = new DefinitionsPageViewModel(vault.App.Annotations, new FakeOpener()) { PlacesPause = TimeSpan.Zero };
        page.Search = "Apoptose";
        page.StartNewCommand.Execute(null);
        Assert.IsEmpty(page.Unsaved, "le terme vient de la recherche : rien n'a été écrit");
        page.Draft!.Explanation = "Mort cellulaire programmée.";

        Assert.IsTrue(Wait(page.LeaveAsync()));

        Assert.AreEqual(new Unsaved(UnsavedKind.Definition, "Apoptose", UnsavedCause.Refused, "Ce terme n'est écrit dans aucune fiche."), page.Unsaved.Single());
    }

    [STATestMethod]
    public void A_new_definition_refused_by_the_disk_says_why_until_it_is_changed()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(CellBody, passage: false);
        Assert.IsTrue(vault.App.Annotations.CreateDefinition(vault.SheetId, Passage, new Definition("Mitose", "Division.")).Succeeded);
        var page = new DefinitionsPageViewModel(vault.App.Annotations, new FakeOpener(), vault.App.Sheets) { PlacesPause = TimeSpan.Zero };
        page.StartNewCommand.Execute(null);
        var draft = page.Draft!;
        draft.Term = "métaphase";
        draft.Explanation = "La deuxième étape.";
        using (Hold(AnnotationsFile(vault)))
        {
            Assert.IsTrue(Wait(page.LeaveAsync()));
            Assert.AreEqual(new Unsaved(UnsavedKind.Definition, "métaphase", UnsavedCause.Held), page.Unsaved.Single());
        }
        draft.Explanation = "La deuxième étape, quand les chromosomes s'alignent.";
        Assert.AreEqual(UnsavedCause.Refused, page.Unsaved.Single().Cause, "pas encore retentée");

        Assert.IsTrue(Wait(page.LeaveAsync()));
        Assert.IsEmpty(page.Unsaved);
        Assert.AreEqual("La deuxième étape, quand les chromosomes s'alignent.", vault.App.Annotations.Definitions().Value.Single(stored => stored.Term == "métaphase").Explanation);
    }

    [STATestMethod]
    public void The_keyboard_comes_back_to_the_definition_being_written()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(CellBody, passage: false);
        Assert.IsTrue(vault.App.Annotations.CreateDefinition(vault.SheetId, Passage, new Definition("Mitose", "Division.")).Succeeded);
        var page = new DefinitionsPageViewModel(vault.App.Annotations, new FakeOpener(), vault.App.Sheets) { PlacesPause = TimeSpan.Zero };
        var view = new DefinitionsPage { DataContext = page, Width = 1200, Height = 800 };
        var window = Show(view);
        try
        {
            UiThread.Until(() => page.Rows.Count == 1 && !page.LoadCommand.IsRunning);
            var row = page.Rows.Single();
            row.EditCommand.Execute(null);
            row.EditedExplanation = string.Empty;
            TestShell.Flush();
            page.ReturnTo(page.Unsaved.Single());
            Assert.AreEqual("Mitose", (FocusedIn(view) as TextBox)?.Text, "le terme de la carte en cours");

            row.CancelCommand.Execute(null);
            page.StartNewCommand.Execute(null);
            page.Draft!.Explanation = "Sans terme.";
            TestShell.Flush();
            page.ReturnTo(page.Unsaved.Single());
            Assert.AreSame(view.DraftTerm, FocusedIn(view));
            view.DataContext = null;
        }
        finally
        {
            window.Close();
        }
    }
}
