using System.Windows;
using System.Windows.Input;
using KyfRev.Application;
using KyfRev.Presentation.Wpf.Editing;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Le dernier texte avant de quitter l'écriture, ou de verrouiller le coffre : un champ qui n'a pas répondu ne passe pas pour
/// enregistré, car il tient peut-être des frappes plus récentes que ce que l'application en connaît.
/// </summary>
[TestClass]
public sealed class UnansweredSyncTests
{
    private const string Body = "# Mitose\n\nUn premier paragraphe.\n";

    /// <summary>
    /// Un champ comme le texte mis en forme : ce qui s'y tape n'arrive à l'application qu'à la demande, et seulement quand
    /// il répond.
    /// </summary>
    internal sealed class SlowSurface : IEditorSurface
    {
        public event EventHandler? TextEdited;

        event EventHandler<EditorTools>? IEditorSurface.ToolsChanged
        {
            add { }
            remove { }
        }

        event EventHandler<LinkInput?>? IEditorSurface.LinkInputChanged
        {
            add { }
            remove { }
        }

        event EventHandler<LinkQuestion>? IEditorSurface.LinkAsked
        {
            add { }
            remove { }
        }

        event EventHandler<FormulaQuestion>? IEditorSurface.FormulaAsked
        {
            add { }
            remove { }
        }

        event EventHandler<DiagramQuestion>? IEditorSurface.DiagramAsked
        {
            add { }
            remove { }
        }

        event EventHandler? IEditorSurface.SaveAsked
        {
            add { }
            remove { }
        }

        event EventHandler? IEditorSurface.ExerciseSettingsAsked
        {
            add { }
            remove { }
        }

        event EventHandler<Key>? IEditorSurface.ListKeyPressed
        {
            add { }
            remove { }
        }

        /// <summary>Le champ répond aux demandes du texte.</summary>
        public bool Answers { get; set; } = true;

        /// <summary>Ce que le champ tient vraiment.</summary>
        public string Written { get; private set; } = string.Empty;

        /// <summary>Ce que l'application en connaît.</summary>
        public string Text { get; private set; } = string.Empty;

        Point IEditorSurface.InputPoint => default;

        /// <summary>Une frappe dans le champ : l'application ne la connaît qu'à la prochaine demande qui reçoit sa réponse.</summary>
        public void Type(string text)
        {
            Written += text;
            TextEdited?.Invoke(this, EventArgs.Empty);
        }

        public Task<bool> ReplaceExcerptAsync(string excerpt, string text) => Task.FromResult(false);

        /// <summary>Sa réponse est partie, et l'application ne l'a pas encore reprise ; rien : elle la reprend aussitôt.</summary>
        public TaskCompletionSource? OnItsWay { get; set; }

        /// <summary>Combien de fois l'application a demandé son texte, et l'a attendu.</summary>
        public int Asked { get; private set; }

        public bool IsUpToDate => Text == Written;

        /// <summary>Le champ envoie son texte de lui-même, sans qu'on le lui demande.</summary>
        public void Give() => Text = Written;

        /// <summary>Sa réponse n'arrive qu'avec <see cref="OnItsWay"/> : d'ici là, l'application ne connaît que son texte d'avant.</summary>
        public bool AnswersLate { get; set; }

        public async Task<bool> SyncAsync()
        {
            Asked++;
            var answers = Answers;
            var written = Written;
            if (answers && !AnswersLate)
            {
                Text = written;
            }
            if (OnItsWay is { } way)
            {
                await way.Task.ConfigureAwait(true);
            }
            if (answers && AnswersLate)
            {
                Text = written;
            }
            return answers;
        }

        public void ReplaceAll(string text)
        {
            Written = text;
            Text = text;
        }

        void IEditorSurface.ToggleMark(InlineMark mark)
        {
        }

        void IEditorSurface.SetHeading(int level)
        {
        }

        void IEditorSurface.ToggleList(ListKind kind)
        {
        }

        void IEditorSurface.ToggleQuote()
        {
        }

        void IEditorSurface.ToggleInOrder()
        {
        }

        void IEditorSurface.InsertDiagram(string info, string code, int? position)
        {
        }

        void IEditorSurface.ShowDrawingCode(int position)
        {
        }

        void IEditorSurface.SetColor(string? color)
        {
        }

        void IEditorSurface.SetFontSize(string? size)
        {
        }

        void IEditorSurface.SetAlign(TextAlign align)
        {
        }

        void IEditorSurface.ChangeCase(CaseStyle? style)
        {
        }

        void IEditorSurface.InsertTable(int rows, int columns)
        {
        }

        void IEditorSurface.SetTableLook(string change, string? value)
        {
        }

        void IEditorSurface.SetImageLook(string change, string? value)
        {
        }

        bool IEditorSurface.Crop(string action, string? value) => false;

        void IEditorSurface.InsertCode(string language)
        {
        }

        void IEditorSurface.InsertRule()
        {
        }

        void IEditorSurface.InsertPageBreak(bool blank)
        {
        }

        void IEditorSurface.AskFormula()
        {
        }

        void IEditorSurface.InsertFormula(string tex, bool block, int? position)
        {
        }

        void IEditorSurface.AskLink()
        {
        }

        void IEditorSurface.InsertLink(string label, string address)
        {
        }

        void IEditorSurface.InsertImage(string link, string alternative, int? position)
        {
        }

        void IEditorSurface.InsertSheetLink(string label, string address)
        {
        }

        void IEditorSurface.SetProposalsOpen(bool open)
        {
        }

        void IEditorSurface.GoToHeading(string title, int occurrence)
        {
        }

        void IEditorSurface.Undo()
        {
        }

        void IEditorSurface.Redo()
        {
        }

        void IEditorSurface.Focus()
        {
        }

        void IEditorSurface.InsertExercise(string type)
        {
        }

        void IEditorSurface.SetExercise(string change, string? value)
        {
        }
    }

    /// <summary>Laisse tourner le fil de l'interface jusqu'à la fin de la tâche, et rend sa réponse.</summary>
    private static bool Wait(Task<bool> task)
    {
        UiThread.Until(() => task.IsCompleted);
        return task.Result;
    }

    private static string OnDisk(ReadingVault vault) => vault.App.Sheets.Open(vault.SheetId).Value.Body;

    [STATestMethod]
    public void Writing_is_not_finished_while_the_field_keeps_its_last_keystrokes()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var before = OnDisk(vault);
        var editor = new SheetEditorViewModel(vault.App.Sheets.Open(vault.SheetId).Value, vault.App.Editing, vault.App.Sheets, FakeEnvironment.Markdown());
        var surface = new SlowSurface();
        editor.Attach(surface, () => null);

        surface.Answers = false;
        surface.Type("Suite.\n");

        Assert.IsFalse(Wait(editor.FinishAsync()), "Le champ n'a pas donné ses dernières frappes : rien ne dit qu'elles sont enregistrées.");
        Assert.AreEqual(before, OnDisk(vault));
        Assert.AreEqual(SaveState.Modified, editor.State);

        surface.Answers = true;

        Assert.IsTrue(Wait(editor.FinishAsync()));
        Assert.AreEqual(surface.Written, OnDisk(vault));
        Assert.AreEqual(SaveState.Saved, editor.State);
    }

    /// <summary>
    /// L'enregistrement du départ attend encore la réponse du texte mis en forme quand on revient sur la fiche, dans un nouveau
    /// champ : c'est le texte de celui à qui il a été demandé qui s'enregistre, avec ses derniers mots, et non celui du nouveau
    /// champ, qui ne les a pas.
    /// </summary>
    [STATestMethod]
    public void The_departure_save_keeps_the_answer_of_the_field_it_asked_even_after_coming_back()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var environment = new EditorEnvironment(new FakeSpelling(), FakeEnvironment.WebData, StartsInMarkdown: false);
        var editor = new SheetEditorViewModel(vault.App.Sheets.Open(vault.SheetId).Value, vault.App.Editing, vault.App.Sheets, environment) { SaveDelay = TimeSpan.FromHours(1) };
        var source = new SlowSurface();
        var visual = new SlowSurface();
        editor.Attach(source, () => visual);
        Assert.AreSame(visual, editor.Surface);
        visual.Type("Derniers mots.\n");
        var way = new TaskCompletionSource();
        visual.OnItsWay = way;
        visual.AnswersLate = true;

        // La fiche est quittée : son texte est demandé, puis elle revient avant la réponse, dans un nouveau texte mis en forme.
        var saving = editor.SaveAsync();
        editor.Release();
        var again = new SlowSurface();
        editor.Attach(source, () => again);
        Assert.AreSame(again, editor.Surface);
        way.SetResult();
        UiThread.Until(() => saving.IsCompleted);

        Assert.AreEqual(Body + "Derniers mots.\n", OnDisk(vault));
    }

    [STATestMethod]
    public void A_field_that_says_nothing_is_waited_for_once_in_a_call_and_again_in_the_next()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var editor = new SheetEditorViewModel(vault.App.Sheets.Open(vault.SheetId).Value, vault.App.Editing, vault.App.Sheets, FakeEnvironment.Markdown()) { SaveDelay = TimeSpan.FromHours(1) };
        var surface = new SlowSurface();
        editor.Attach(surface, () => null);

        // Il a envoyé un texte, puis il se tait sur une frappe de plus : l'essai, l'enregistrement et sa vérification ne
        // l'attendent pas chacun à leur tour.
        surface.Type("Suite.\n");
        surface.Give();
        surface.Type("Fin.\n");
        surface.Answers = false;
        Assert.IsFalse(Wait(editor.FinishAsync()), "il manque peut-être les derniers mots");
        Assert.AreEqual(1, surface.Asked, "une seule attente");
        Assert.AreEqual(Body + "Suite.\n", OnDisk(vault), "ce qu'il avait envoyé est enregistré");
        Assert.AreEqual(SaveState.Modified, editor.State);

        Assert.IsFalse(Wait(editor.FinishAsync()));
        Assert.AreEqual(2, surface.Asked, "redemandé à l'appel suivant : lent, et non figé, il aurait répondu");

        // Il répond enfin.
        surface.Type("Encore.\n");
        surface.Answers = true;
        Assert.IsTrue(Wait(editor.FinishAsync()));
        Assert.AreEqual(surface.Written, OnDisk(vault));
        Assert.AreEqual(SaveState.Saved, editor.State);
    }

    [STATestMethod]
    public void A_field_that_answers_while_the_known_text_is_saved_loses_nothing()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var editor = new SheetEditorViewModel(vault.App.Sheets.Open(vault.SheetId).Value, vault.App.Editing, vault.App.Sheets, FakeEnvironment.Markdown()) { SaveDelay = TimeSpan.FromHours(1) };
        var surface = new SlowSurface();
        editor.Attach(surface, () => null);
        surface.Type("Suite.\n");
        surface.Give();
        surface.Type("Fin.\n");
        surface.Answers = false;
        editor.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(editor.State) && editor.State == SaveState.Saving)
            {
                surface.Give();
            }
        };

        Assert.IsTrue(Wait(editor.FinishAsync()));
        Assert.AreEqual(1, surface.Asked);
        Assert.AreEqual(surface.Written, OnDisk(vault));
        Assert.AreEqual(SaveState.Saved, editor.State);
    }

    [STATestMethod]
    public void A_save_asked_while_the_field_answers_is_not_forgotten()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var editor = new SheetEditorViewModel(vault.App.Sheets.Open(vault.SheetId).Value, vault.App.Editing, vault.App.Sheets, FakeEnvironment.Markdown());
        var surface = new SlowSurface();
        editor.Attach(surface, () => null);

        // Rien de neuf : le champ répond son texte, et l'application ne l'a pas encore repris.
        var way = new TaskCompletionSource();
        surface.OnItsWay = way;
        var first = editor.SaveAsync();
        // Une frappe arrive là, et l'enregistrement qu'elle demande : ce texte-là ne l'a pas.
        surface.Type("Suite.\n");
        var second = editor.SaveAsync();
        surface.OnItsWay = null;
        way.SetResult();
        UiThread.Until(() => first.IsCompleted && second.IsCompleted);

        Assert.AreEqual(surface.Written, OnDisk(vault), "L'enregistrement demandé entre-temps n'a pas eu lieu.");
        Assert.AreEqual(SaveState.Saved, editor.State);
    }

    [STATestMethod]
    public void A_field_that_answers_too_late_is_asked_again()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var before = OnDisk(vault);
        var editor = new SheetEditorViewModel(vault.App.Sheets.Open(vault.SheetId).Value, vault.App.Editing, vault.App.Sheets, FakeEnvironment.Markdown()) { SaveDelay = TimeSpan.FromMilliseconds(20) };
        var surface = new SlowSurface();
        editor.Attach(surface, () => null);

        surface.Answers = false;
        surface.Type("Suite.\n");
        var saving = editor.SaveAsync();
        UiThread.Until(() => saving.IsCompleted);

        Assert.AreEqual(before, OnDisk(vault));
        Assert.AreEqual(SaveState.Modified, editor.State, "Sans réponse du champ, rien ne dit que tout est enregistré.");

        // Le champ répond enfin : sans autre frappe, son texte s'enregistre.
        surface.Answers = true;
        UiThread.Until(() => OnDisk(vault) == surface.Written);
        UiThread.Until(() => editor.State == SaveState.Saved);
    }

    [STATestMethod]
    public void The_visual_text_says_whether_its_page_gave_the_last_keystrokes()
    {
        using var ui = new UiThread();
        using var visual = new VisualEditor(string.Empty, _ => Outcome.Refused<byte[]>("non"), new FakeSpelling(), FakeEnvironment.WebData);
        visual.ReplaceAll(Body);
        visual.Receive(new ReadyEvent());

        Assert.IsTrue(Wait(visual.SyncAsync()), "Rien de tapé : le texte connu est le dernier.");

        visual.Receive(new EditedEvent());

        Assert.IsFalse(Wait(visual.SyncAsync()), "Une frappe, et la page se tait : le texte connu est peut-être en retard.");
        Assert.AreEqual(Body, visual.Text);

        // La page répond à la demande suivante : la deuxième.
        var answered = visual.SyncAsync();
        visual.Receive(new TextEvent(2, Body + "Suite.\n"));

        Assert.IsTrue(Wait(answered));
        Assert.AreEqual(Body + "Suite.\n", visual.Text);

        // Sans répondre, la page envoie d'elle-même son texte après la dernière frappe : il vaut autant.
        visual.Receive(new EditedEvent());
        var sent = visual.SyncAsync();
        visual.Receive(new TextEvent(null, Body + "Suite et fin.\n"));

        Assert.IsTrue(Wait(sent));
        Assert.AreEqual(Body + "Suite et fin.\n", visual.Text);
    }

    [STATestMethod]
    public void An_insertion_is_not_in_the_text_until_the_page_gives_it_back()
    {
        using var ui = new UiThread();
        using var visual = new VisualEditor(string.Empty, _ => Outcome.Refused<byte[]>("non"), new FakeSpelling(), FakeEnvironment.WebData);
        visual.ReplaceAll(Body);

        // La page n'est pas prête : la formule attend, le texte connu ne l'a pas.
        visual.InsertFormula("E=mc^2", block: false, position: null);
        Assert.IsFalse(Wait(visual.SyncAsync()), "une insertion en attente n'est pas encore dans le texte");

        // Prête, elle reçoit la formule ; tant qu'elle n'a pas rendu son texte, il est en retard.
        visual.Receive(new ReadyEvent());
        Assert.IsFalse(Wait(visual.SyncAsync()));
        var answered = visual.SyncAsync();
        visual.Receive(new TextEvent(3, Body + "$E=mc^2$\n"));
        Assert.IsTrue(Wait(answered));

        // Une demande qui ne change rien au texte (son chargement) ne le rend pas en retard.
        visual.ReplaceAll(Body);
        Assert.IsTrue(Wait(visual.SyncAsync()));
    }

    [STATestMethod]
    public void What_never_changes_the_text_does_not_make_it_late()
    {
        using var ui = new UiThread();
        using var visual = new VisualEditor(string.Empty, _ => Outcome.Refused<byte[]>("non"), new FakeSpelling(), FakeEnvironment.WebData);
        IEditorSurface surface = visual;
        visual.ReplaceAll(Body);

        // À peine ouverte, rien de tapé : le focus, un titre, une page, une ancre attendent la page, pas le texte.
        void Move()
        {
            surface.Focus();
            visual.GoToHeading("Mitose", 0);
            visual.GoToPage(2);
            visual.GoToAnchor(new KyfRev.Presentation.Wpf.Reading.SheetAnchor("mitose", 0, 0, 12));
            visual.Unveil();
        }
        Move();
        var starting = visual.SyncAsync();
        Assert.IsTrue(starting.IsCompleted);
        Assert.IsTrue(starting.Result, "le texte connu est le dernier qu'il y aura");

        visual.Receive(new ReadyEvent());
        Move();
        _ = visual.AnchorAsync();
        var ready = visual.SyncAsync();
        Assert.IsTrue(ready.IsCompleted, "rien à redemander à la page");
        Assert.IsTrue(ready.Result);

        // Une frappe compte, quoi qu'il se soit demandé autour.
        visual.Receive(new EditedEvent());
        Move();
        var typed = visual.SyncAsync();
        Assert.IsFalse(typed.IsCompleted);
        visual.Receive(new TextEvent(1, Body + "Suite.\n"));
        Assert.IsTrue(Wait(typed));
    }

    /// <summary>
    /// Tout le reste compte comme une modification, même ce qui n'en est pas toujours une : mieux vaut relire un texte pour rien
    /// que le croire enregistré.
    /// </summary>
    [STATestMethod]
    public void Whatever_else_waits_for_the_page_counts_as_a_change()
    {
        using var ui = new UiThread();
        var changes = new (string Name, Action<VisualEditor> Do)[]
        {
            ("formule", visual => visual.InsertFormula("E=mc^2", block: false, position: null)),
            ("image", visual => visual.InsertImage("a.png", "a", null)),
            ("lien", visual => visual.InsertLink("cours", "https://exemple.org")),
            ("lien vers une fiche", visual => visual.InsertSheetLink("Mitose", "Mitose.md")),
            ("tableau", visual => visual.InsertTable(2, 2)),
            ("dessin", visual => visual.InsertDiagram("mermaid", "pie", null)),
            ("exercice", visual => visual.InsertExercise("sous-reseau")),
            ("saut de page", visual => visual.InsertPageBreak(blank: false)),
            ("ligne", visual => visual.InsertRule()),
            ("code", visual => visual.InsertCode("csharp")),
            ("gras", visual => visual.ToggleMark(InlineMark.Bold)),
            ("titre", visual => visual.SetHeading(2)),
            ("liste", visual => visual.ToggleList(ListKind.Bullets)),
            ("casse", visual => visual.ChangeCase(null)),
            ("annuler", visual => visual.Undo()),
            ("rétablir", visual => visual.Redo()),
            ("rognage", visual => visual.Crop("keep", null)),
            ("titre d'image", visual => visual.SetImageTitle(0, "largeur=50")),
            ("code d'un dessin", visual => visual.ShowDrawingCode(0)),
            ("liste des fiches", visual => visual.SetProposalsOpen(true)),
            ("saisie d'un lien", visual => visual.AskLink()),
            ("saisie d'une formule", visual => visual.AskFormula()),
        };
        foreach (var (name, change) in changes)
        {
            using var visual = new VisualEditor(string.Empty, _ => Outcome.Refused<byte[]>("non"), new FakeSpelling(), FakeEnvironment.WebData);
            visual.ReplaceAll(Body);
            ((IEditorSurface)visual).Focus();
            change(visual);
            ((IEditorSurface)visual).Focus();

            var waiting = visual.SyncAsync();
            Assert.IsTrue(waiting.IsCompleted);
            Assert.IsFalse(waiting.Result, $"{name} : en attente, ce n'est pas encore dans le texte");

            visual.Receive(new ReadyEvent());
            var asked = visual.SyncAsync();
            Assert.IsFalse(asked.IsCompleted, $"{name} : envoyé à la page, le texte se redemande");
            visual.Receive(new TextEvent(1, Body + name));
            Assert.IsTrue(Wait(asked));
            Assert.AreEqual(Body + name, visual.Text);
        }
    }

    [STATestMethod]
    public void A_text_sent_before_an_insertion_does_not_stand_for_it()
    {
        using var ui = new UiThread();
        using var visual = new VisualEditor(string.Empty, _ => Outcome.Refused<byte[]>("non"), new FakeSpelling(), FakeEnvironment.WebData);
        visual.ReplaceAll(Body);
        visual.Receive(new ReadyEvent());

        // La page a envoyé d'elle-même son texte ; il arrive après la demande d'insertion, et ne l'a pas.
        visual.Receive(new EditedEvent());
        visual.InsertFormula("E=mc^2", block: false, position: null);
        visual.Receive(new TextEvent(null, Body + "Suite.\n"));

        var asked = visual.SyncAsync();
        Assert.IsFalse(asked.IsCompleted, "La formule n'est pas dans ce texte : il se redemande.");
        visual.Receive(new TextEvent(1, Body + "Suite.$E=mc^2$\n"));
        Assert.IsTrue(Wait(asked));
        Assert.AreEqual(Body + "Suite.$E=mc^2$\n", visual.Text);
    }

    [STATestMethod]
    public void A_late_answer_to_the_request_before_is_not_lost()
    {
        using var ui = new UiThread();
        using var visual = new VisualEditor(string.Empty, _ => Outcome.Refused<byte[]>("non"), new FakeSpelling(), FakeEnvironment.WebData);
        visual.ReplaceAll(Body);
        visual.Receive(new ReadyEvent());
        visual.Receive(new TextLoadedEvent());
        visual.Receive(new EditedEvent());
        Assert.IsFalse(Wait(visual.SyncAsync()));
        Assert.IsTrue(visual.IsSilent);

        // Lente, et non figée : elle est attendue de nouveau. Sa réponse à la première demande ne répond pas à la seconde (une
        // frappe a pu venir entre les deux) ; seule, au bout de l'attente, elle n'est pas perdue pour autant.
        var again = visual.SyncAsync();
        Assert.IsFalse(again.IsCompleted, "une page qui s'est tue est redemandée et attendue, pas tenue pour perdue");
        visual.Receive(new TextEvent(1, Body + "Collage.\n"));
        Assert.IsFalse(again.IsCompleted, "la seconde demande attend sa propre réponse");
        Assert.IsTrue(Wait(again), "rien n'a été tapé depuis : ce texte est le dernier");
        Assert.IsFalse(visual.IsSilent);
        Assert.AreEqual(Body + "Collage.\n", visual.Text);

        // Une insertion partie entre les deux n'y est pas : seule la réponse à la seconde la comprend.
        visual.Receive(new EditedEvent());
        _ = visual.SyncAsync();
        visual.InsertRule();
        var after = visual.SyncAsync();
        visual.Receive(new TextEvent(3, Body + "Collage.\n"));
        Assert.IsFalse(visual.IsUpToDate, "la ligne n'est pas dans ce texte");
        Assert.IsFalse(after.IsCompleted);
        visual.Receive(new TextEvent(4, Body + "Collage.\n\n---\n"));
        Assert.IsTrue(Wait(after));
        Assert.IsTrue(visual.IsUpToDate);
    }

    [STATestMethod]
    public void What_the_page_still_says_of_the_text_before_does_not_come_over_the_new_one()
    {
        using var ui = new UiThread();
        using var visual = new VisualEditor(string.Empty, _ => Outcome.Refused<byte[]>("non"), new FakeSpelling(), FakeEnvironment.WebData);
        visual.ReplaceAll(Body);
        visual.Receive(new ReadyEvent());
        visual.Receive(new TextLoadedEvent());
        visual.Receive(new EditedEvent());
        Assert.IsFalse(Wait(visual.SyncAsync()));

        // Deux textes de suite (la version du disque, puis une plus récente) : tant que la page n'a pas pris le dernier, ce
        // qu'elle envoie est celui d'avant, demandé ou non.
        visual.ReplaceAll("Du disque.\n");
        visual.Receive(new TextEvent(1, Body + "Le mien.\n"));
        visual.ReplaceAll("Du disque, encore.\n");
        visual.Receive(new TextLoadedEvent());
        visual.Receive(new TextEvent(null, "Du disque.\n"));
        Assert.AreEqual("Du disque, encore.\n", visual.Text);
        visual.Receive(new TextLoadedEvent());

        visual.Receive(new EditedEvent());
        visual.Receive(new TextEvent(null, "Du disque, encore, et la suite.\n"));
        Assert.AreEqual("Du disque, encore, et la suite.\n", visual.Text, "ce qui s'écrit ensuite compte");
        Assert.IsTrue(visual.IsUpToDate);

        // La page n'a pas pu dire qu'elle a pris un texte : sa réponse à une demande partie après lui le dit pour elle.
        visual.ReplaceAll("Une version.\n");
        visual.Receive(new EditedEvent());
        var asked = visual.SyncAsync();
        visual.Receive(new TextEvent(2, "Une version, retouchée.\n"));
        Assert.IsTrue(Wait(asked));
        Assert.AreEqual("Une version, retouchée.\n", visual.Text);
        visual.Receive(new TextEvent(null, "Une version, retouchée deux fois.\n"));
        Assert.AreEqual("Une version, retouchée deux fois.\n", visual.Text);
    }
}
