using System.IO;
using System.Windows;
using System.Windows.Controls;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Application.UseCases;
using KyfRev.Modules.Schemas;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;
using KyfRev.Rendering;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Avant de quitter l'écriture ou de verrouiller le coffre, ce qui n'a pas pu s'enregistrer est retenté, aussi souvent qu'on le
/// demande : rien ne se perd, rien ne s'écrit deux fois, et une page figée ne fait pas attendre plus que de raison.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class RetriedSaveTests
{
    private const string Body = "# Mitose\n\n## Partie\n\nUn premier paragraphe avec un mot.\n\nLe second paragraphe, puis la fin.\n";

    /// <summary>Laisse tourner le fil de l'interface jusqu'à la fin de la tâche, et rend sa réponse.</summary>
    private static bool Wait(Task<bool> task)
    {
        UiThread.Until(() => task.IsCompleted, TimeSpan.FromSeconds(30));
        return task.Result;
    }

    private static string OnDisk(ReadingVault vault) => vault.App.Sheets.Open(vault.SheetId).Value.Body;

    private static string SheetFile(ReadingVault vault) => Path.Combine(vault.Root, "fiches", "Biologie", "Mitose.md");

    private static string AnnotationsFile(ReadingVault vault) => Path.Combine(vault.Root, ".suivi", "annotations", vault.SheetId + ".json");

    /// <summary>Un autre programme lit ce fichier, et ne laisse personne le remplacer tant qu'il n'a pas fini.</summary>
    private static FileStream Hold(string file) => new(file, FileMode.OpenOrCreate, FileAccess.Read, FileShare.Read);

    private static (SheetEditorViewModel Editor, MarkdownEditor Surface) Writing(ReadingVault vault)
    {
        var editor = new SheetEditorViewModel(vault.App.Sheets.Open(vault.SheetId).Value, vault.App.Editing, vault.App.Sheets, FakeEnvironment.Markdown()) { SaveDelay = TimeSpan.FromHours(1) };
        var surface = new MarkdownEditor();
        editor.Attach(surface, () => null);
        return (editor, surface);
    }

    private static TextPosition PositionOf(SheetPageViewModel page, string exact)
    {
        var start = page.Reading!.Map.Text.IndexOf(exact, StringComparison.Ordinal);
        Assert.IsGreaterThanOrEqualTo(0, start, exact);
        return new TextPosition(start, start + exact.Length);
    }

    [STATestMethod]
    public void A_save_that_failed_is_tried_again_when_the_writing_is_finished()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (editor, surface) = Writing(vault);
        surface.Document.Insert(0, "Ajout. ");

        using (Hold(SheetFile(vault)))
        {
            var saving = editor.SaveAsync();
            UiThread.Until(() => saving.IsCompleted);
            Assert.AreEqual(SaveState.Failed, editor.State);
            Assert.IsTrue(editor.HasProblem);
            Assert.IsFalse(Wait(editor.FinishAsync()), "toujours tenue");
            Assert.AreEqual(SaveState.Failed, editor.State);
            Assert.AreEqual(Body, OnDisk(vault));
        }

        Assert.IsTrue(Wait(editor.FinishAsync()), "rendue : l'échec d'avant est retenté");
        Assert.AreEqual("Ajout. " + Body, OnDisk(vault));
        Assert.AreEqual(SaveState.Saved, editor.State);
        Assert.IsFalse(editor.HasProblem);
    }

    [STATestMethod]
    public void A_text_that_is_the_one_on_the_disk_is_told_as_saved()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (editor, surface) = Writing(vault);

        // Tapé, puis repris : le texte est de nouveau celui du disque. « Imprimer » ou « Lire » demandent alors de finir.
        surface.Document.Insert(0, "Ajout. ");
        surface.Document.Remove(0, "Ajout. ".Length);
        Assert.AreEqual(SaveState.Modified, editor.State);
        Assert.IsTrue(Wait(editor.FinishAsync()));
        Assert.AreEqual(SaveState.Saved, editor.State);
        Assert.IsFalse(editor.HasChanged, "rien n'a été réécrit");

        // De même après un échec : il ne reste rien à enregistrer, et plus rien à réessayer.
        surface.Document.Insert(0, "Ajout. ");
        using (Hold(SheetFile(vault)))
        {
            var saving = editor.SaveAsync();
            UiThread.Until(() => saving.IsCompleted);
        }
        Assert.AreEqual(SaveState.Failed, editor.State);
        surface.Document.Remove(0, "Ajout. ".Length);
        Assert.IsTrue(Wait(editor.FinishAsync()));
        Assert.AreEqual(SaveState.Saved, editor.State);
        Assert.IsFalse(editor.HasProblem, "« Enregistré » et « Impossible d'accéder… » ne se disent pas ensemble");
    }

    [STATestMethod]
    public void Keeping_my_version_is_not_forgotten_when_its_save_fails()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (editor, surface) = Writing(vault);
        surface.Document.Insert(0, "Ajout. ");
        var header = File.ReadAllText(SheetFile(vault))[..^Body.Length];
        File.WriteAllText(SheetFile(vault), header + "Ailleurs.\n");
        var saving = editor.SaveAsync();
        UiThread.Until(() => saving.IsCompleted);
        Assert.IsTrue(editor.HasConflict);

        // Ma version redevient celle que j'avais lue : elle n'en est pas moins celle que je veux garder.
        surface.Document.Remove(0, "Ajout. ".Length);
        using (Hold(SheetFile(vault)))
        {
            editor.KeepMineCommand.Execute(null);
            UiThread.Until(() => editor.State == SaveState.Failed);
            Assert.IsFalse(Wait(editor.FinishAsync()), "le disque porte encore l'autre version");
        }

        Assert.IsTrue(Wait(editor.FinishAsync()));
        Assert.AreEqual(Body, OnDisk(vault));
        Assert.AreEqual(SaveState.Saved, editor.State);
    }

    [STATestMethod]
    public void An_input_tried_again_neither_closes_nor_opens_until_it_is_saved_once()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: true);
        var page = vault.Page();
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading && !page.LoadCommand.IsRunning);
        page.StartAnnotatingCommand.Execute(PositionOf(page, "premier"));
        page.EditorComment = "Pourquoi ?";
        var moves = new List<string>();
        page.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(page.IsEditing) or nameof(page.HasProblem))
            {
                moves.Add($"{e.PropertyName} : {(e.PropertyName == nameof(page.IsEditing) ? page.IsEditing : page.HasProblem)}");
            }
        };

        using (Hold(AnnotationsFile(vault)))
        {
            for (var attempt = 0; attempt < 3; attempt++)
            {
                Assert.IsFalse(Wait(page.LeaveAsync()));
                Assert.IsTrue(page.IsEditing);
                Assert.IsTrue(page.HasEditorProblem);
            }
        }
        CollectionAssert.AreEqual(new List<string> { "HasProblem : True" }, moves, "trois essais ratés : la saisie reste ouverte, le refus affiché ne clignote pas");

        Assert.IsTrue(Wait(page.LeaveAsync()));
        Assert.IsFalse(page.IsEditing);
        Assert.AreEqual(1, vault.App.Sheets.Open(vault.SheetId).Value.Annotations.Count(annotation => annotation.Comment == "Pourquoi ?"), "enregistrée une seule fois");
    }

    private const string CellBody = "# La mitose\n\nLa prophase précède la métaphase.\n";

    private static DefinitionsPageViewModel Glossary(ReadingVault vault) => new(vault.App.Annotations, new FakeOpener(), vault.App.Sheets) { PlacesPause = TimeSpan.Zero };

    [STATestMethod]
    public void A_definition_bound_for_the_lexicon_is_saved_before_the_lock_and_its_term_written_once()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(CellBody, passage: false);
        var page = Glossary(vault);
        page.StartNewCommand.Execute(null);
        var draft = page.Draft!;
        draft.Term = "Apoptose";
        draft.Explanation = "Mort cellulaire programmée.";
        draft.IsMarkedEverywhere = false;
        UiThread.Until(() => draft.OffersLexicon);

        // Le terme est dans le lexique, et la définition y est refusée : un essai de plus ne réécrit pas le terme.
        var lexicon = vault.App.Sheets.WriteInLexicon(draft.Target!, "Apoptose", "Mort cellulaire programmée.").Value.SheetId;
        var annotations = Path.Combine(vault.Root, ".suivi", "annotations", lexicon + ".json");
        using (Hold(annotations))
        {
            for (var attempt = 0; attempt < 3; attempt++)
            {
                _ = Wait(page.LeaveAsync());
                Assert.AreSame(draft, page.Draft, "la définition n'est pas enregistrée : elle reste");
            }
        }
        // Le fichier tenu n'était pas encore celui du coffre : il s'en va avec qui le tenait.
        File.Delete(annotations);

        Assert.IsTrue(Wait(page.LeaveAsync()));
        Assert.IsNull(page.Draft);
        var saved = vault.App.Annotations.Definitions().Value.Single();
        Assert.AreEqual(("Apoptose", "Mort cellulaire programmée.", false), (saved.Term, saved.Explanation, saved.Everywhere));
        var body = vault.App.Sheets.Open(lexicon).Value.Body;
        Assert.AreEqual(2, body.Split("**Apoptose**").Length, $"le terme est écrit une seule fois : {body}");
    }

    [STATestMethod]
    public void An_explanation_retouched_after_a_refusal_replaces_the_line_already_in_the_lexicon()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(CellBody, passage: false);
        // Le lexique existe déjà, avec un autre terme.
        var lexicon = vault.App.Sheets.WriteInLexicon(new LexiconTarget(string.Empty), "Gène", "Un segment d'ADN.").Value.SheetId;
        string Lines() => vault.App.Sheets.Open(lexicon).Value.Body.Trim();
        var page = Glossary(vault);
        page.StartNewCommand.Execute(null);
        var draft = page.Draft!;
        draft.Term = "Zygote";
        draft.Explanation = "Une cellule.";
        UiThread.Until(() => draft.OffersLexicon);

        var annotations = Path.Combine(vault.Root, ".suivi", "annotations", lexicon + ".json");
        using (Hold(annotations))
        {
            draft.SaveCommand.Execute(null);
            UiThread.Until(() => !draft.SaveCommand.IsRunning);
            Assert.IsTrue(draft.HasProblem);
            Assert.AreEqual("## Lexique\n\n- **Gène** : Un segment d'ADN.\n- **Zygote** : Une cellule.", Lines(), "le terme est écrit, sa définition est refusée");

            // Retouchée, l'explication prend la place de celle qu'il a écrite, et l'aperçu le montre.
            draft.Explanation = "La première cellule.";
            UiThread.Until(() => draft.PreviewLines.Any(line => line.IsNew && line.Text.Contains("première", StringComparison.Ordinal)));
            Assert.IsFalse(draft.PreviewLines.Any(line => line.Text.Contains("Une cellule", StringComparison.Ordinal)));
            draft.SaveCommand.Execute(null);
            UiThread.Until(() => !draft.SaveCommand.IsRunning);
            Assert.AreEqual("## Lexique\n\n- **Gène** : Un segment d'ADN.\n- **Zygote** : La première cellule.", Lines());
        }
        File.Delete(annotations);

        draft.Explanation = "La première cellule d'un être.";
        Assert.IsTrue(Wait(page.LeaveAsync()));
        Assert.IsNull(page.Draft);
        Assert.AreEqual("## Lexique\n\n- **Gène** : Un segment d'ADN.\n- **Zygote** : La première cellule d'un être.", Lines());
        Assert.AreEqual("La première cellule d'un être.", vault.App.Annotations.Definitions().Value.Single().Explanation);
    }

    [STATestMethod]
    public void A_search_that_does_not_end_is_not_waited_for_forever_before_the_lock()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(CellBody, passage: false);
        var page = Glossary(vault);
        page.SearchPatience = TimeSpan.FromMilliseconds(50);
        page.StartNewCommand.Execute(null);
        var draft = page.Draft!;
        UiThread.Until(() => !draft.IsSearching);
        draft.Explanation = "Une étape de la mitose.";

        using (new VaultHold(vault.App))
        {
            // Le coffre est occupé ailleurs : la recherche de l'endroit l'attend, et le verrouillage ne l'attend pas sans fin.
            draft.Term = "prophase";
            Assert.IsFalse(Wait(page.LeaveAsync()), "elle n'est ni incomplète ni refusée : le coffre reste ouvert pour elle");
            Assert.AreSame(draft, page.Draft);
            Assert.AreEqual(new Unsaved(UnsavedKind.Definition, "prophase", UnsavedCause.Refused), page.Unsaved.Single());
        }

        page.SearchPatience = TimeSpan.FromSeconds(20);
        Assert.IsTrue(Wait(page.LeaveAsync()));
        Assert.IsEmpty(page.Unsaved);
        Assert.AreEqual("prophase", vault.App.Sheets.Open(vault.SheetId).Value.Annotations.Single().Anchor.Exact);
    }

    [STATestMethod]
    public void A_search_that_fails_ends_like_a_refusal_and_keeps_the_definition()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(CellBody, passage: false);
        using var searching = new ManualResetEventSlim();
        var page = Glossary(vault);
        page.PlacesFinder = (term, cancellation) =>
        {
            searching.Wait(TimeSpan.FromSeconds(10), cancellation);
            return term.Contains("prophase", StringComparison.Ordinal) ? throw new InvalidOperationException("Panne de la recherche") : [];
        };
        page.StartNewCommand.Execute(null);
        var draft = page.Draft!;
        draft.Term = "méta";
        searching.Set();
        UiThread.Until(() => draft.Searched == "méta" && !draft.IsSearching);
        searching.Reset();

        // « Enregistrer » est cliqué pendant la recherche du terme suivant, qui échoue : l'erreur ne remonte pas, rien ne s'écrit.
        draft.Explanation = "La première étape.";
        draft.Term = "prophase";
        UiThread.Until(() => draft.IsSearching);
        draft.SaveCommand.Execute(null);
        searching.Set();
        UiThread.Until(() => !draft.SaveCommand.IsRunning && !draft.IsSearching);

        Assert.AreSame(draft, page.Draft, "la définition reste là");
        Assert.AreEqual(("prophase", "La première étape."), (draft.Term, draft.Explanation), "avec son texte");
        Assert.IsNull(draft.Problem, "et sans texte neuf à l'écran");
        Assert.IsNull(draft.ChosenPlace, "les endroits du terme d'avant s'en vont");
        Assert.IsFalse(draft.OffersLexicon, "rien ne dit qu'il n'est écrit nulle part");
        Assert.IsFalse(draft.SaveCommand.CanExecute(null));
        Assert.IsEmpty(vault.App.Annotations.Definitions().Value);
        Assert.HasCount(1, vault.App.Sheets.List().Value, "aucun lexique n'est né");

        // Au verrouillage, elle se nomme comme toute définition refusée, sans garder le coffre ouvert.
        Assert.IsTrue(Wait(page.LeaveAsync()));
        Assert.AreEqual(new Unsaved(UnsavedKind.Definition, "prophase", UnsavedCause.Refused), page.Unsaved.Single());
    }

    [STATestMethod]
    public void A_definition_just_typed_is_saved_where_its_term_is_written()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(CellBody, passage: false);
        var page = Glossary(vault);
        page.PlacesPause = TimeSpan.FromMilliseconds(200);
        page.StartNewCommand.Execute(null);
        var draft = page.Draft!;
        draft.Term = "prophase";
        UiThread.Until(() => draft.Searched == "prophase" && !draft.IsSearching);

        // Le terme vient de changer : l'endroit trouvé pour celui d'avant ne vaut pas pour lui.
        draft.Term = "métaphase";
        draft.Explanation = "La deuxième étape.";
        Assert.IsTrue(Wait(page.LeaveAsync()));

        Assert.IsNull(page.Draft);
        Assert.AreEqual("métaphase", vault.App.Sheets.Open(vault.SheetId).Value.Annotations.Single().Anchor.Exact);
    }

    [STATestMethod]
    public void Saving_a_definition_just_after_changing_its_term_hangs_it_on_the_new_one()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(CellBody, passage: false);
        var page = Glossary(vault);
        page.PlacesPause = TimeSpan.FromMilliseconds(200);
        page.StartNewCommand.Execute(null);
        var draft = page.Draft!;
        draft.Term = "prophase";
        draft.Explanation = "Une étape de la mitose.";
        UiThread.Until(() => draft.Searched == "prophase" && !draft.IsSearching);

        draft.Term = "métaphase";
        Assert.IsTrue(draft.SaveCommand.CanExecute(null), "le bouton répond encore : l'endroit d'avant est toujours choisi");
        draft.SaveCommand.Execute(null);
        UiThread.Until(() => !draft.SaveCommand.IsRunning);

        Assert.IsNull(page.Draft);
        var saved = vault.App.Sheets.Open(vault.SheetId).Value.Annotations.Single();
        Assert.AreEqual(("métaphase", "métaphase"), (saved.Anchor.Exact, saved.Definition!.Term));
    }

    [STATestMethod]
    public void Saving_a_term_that_turns_out_to_be_written_nowhere_first_shows_the_lexicon()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(CellBody, passage: false);
        var page = Glossary(vault);
        page.PlacesPause = TimeSpan.FromMilliseconds(200);
        page.StartNewCommand.Execute(null);
        var draft = page.Draft!;
        draft.Term = "prophase";
        draft.Explanation = "Une étape de la mitose.";
        UiThread.Until(() => draft.Searched == "prophase" && !draft.IsSearching);

        // « Enregistrer » ne promettait pas d'écrire dans un lexique : la vue le propose, et n'écrit rien d'ici là.
        draft.Term = "Apoptose";
        draft.SaveCommand.Execute(null);
        UiThread.Until(() => !draft.SaveCommand.IsRunning);
        Assert.AreSame(draft, page.Draft);
        Assert.IsTrue(draft.OffersLexicon);
        Assert.IsEmpty(vault.App.Annotations.Definitions().Value);
        Assert.HasCount(1, vault.App.Sheets.List().Value, "aucune fiche « Lexique » n'est née");

        // Proposé, « Écrire et définir » l'écrit.
        draft.SaveCommand.Execute(null);
        UiThread.Until(() => page.Draft is null && !draft.SaveCommand.IsRunning);
        Assert.AreEqual("Apoptose", vault.App.Annotations.Definitions().Value.Single().Term);

        // Refermée pendant l'attente, une définition ne s'enregistre plus.
        page.StartNewCommand.Execute(null);
        var closed = page.Draft!;
        closed.Term = "prophase";
        closed.Explanation = "Une étape de la mitose.";
        UiThread.Until(() => closed.Searched == "prophase" && !closed.IsSearching);
        closed.Term = "métaphase";
        closed.SaveCommand.Execute(null);
        closed.CancelCommand.Execute(null);
        UiThread.Until(() => !closed.SaveCommand.IsRunning);
        Assert.HasCount(1, vault.App.Annotations.Definitions().Value);
    }

    [STATestMethod]
    public void A_term_still_being_typed_is_waited_for()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(CellBody, passage: false);
        var page = Glossary(vault);
        page.PlacesPause = TimeSpan.FromMilliseconds(200);
        page.StartNewCommand.Execute(null);
        var draft = page.Draft!;
        draft.Explanation = "Une étape de la mitose.";
        draft.Term = "prophase";

        // Une frappe de plus pendant l'attente : c'est le dernier terme écrit qui compte.
        var leaving = page.LeaveAsync();
        draft.Term = "métaphase";

        Assert.IsTrue(Wait(leaving));
        Assert.AreEqual("métaphase", vault.App.Sheets.Open(vault.SheetId).Value.Annotations.Single().Anchor.Exact);
    }

    [STATestMethod]
    public void A_term_taken_from_the_search_is_not_a_draft()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(CellBody, passage: false);
        var page = Glossary(vault);
        page.Search = "prophase";
        page.StartNewCommand.Execute(null);
        Assert.AreEqual("prophase", page.Draft!.Term);

        Assert.IsFalse(page.HasUnsavedDraft, "l'utilisateur n'a rien écrit ici");
        page.Draft.Term = "prophases";
        Assert.IsTrue(page.HasUnsavedDraft);
        page.Draft.Term = string.Empty;
        Assert.IsFalse(page.HasUnsavedDraft);
        page.Draft.Explanation = "La première étape.";
        Assert.IsTrue(page.HasUnsavedDraft);
    }

    /// <summary>
    /// L'écriture dans le texte mis en forme, sans moteur : l'essai parle à la place de la page, qui a pris le texte de la fiche.
    /// </summary>
    private static (SheetEditorViewModel Editor, VisualEditor Page, MarkdownEditor Source) WritingInPage(ReadingVault vault)
    {
        var page = new VisualEditor(string.Empty, _ => Outcome.Refused<byte[]>("non"), new FakeSpelling(), FakeEnvironment.WebData);
        var editor = new SheetEditorViewModel(vault.App.Sheets.Open(vault.SheetId).Value, vault.App.Editing, vault.App.Sheets, new EditorEnvironment(new FakeSpelling(), FakeEnvironment.WebData)) { SaveDelay = TimeSpan.FromHours(1) };
        var source = new MarkdownEditor();
        editor.Attach(source, () => page);
        page.Receive(new ReadyEvent());
        page.Receive(new TextLoadedEvent());
        return (editor, page, source);
    }

    private static void Wait(Task task) => UiThread.Until(() => task.IsCompleted, TimeSpan.FromSeconds(30));

    /// <summary>Un gros collage : la page dit que le texte change, puis calcule sans répondre à la première demande, qui expire.</summary>
    private static void PasteALot(SheetEditorViewModel editor, VisualEditor page)
    {
        page.Receive(new EditedEvent());
        Wait(editor.SaveAsync());
        Assert.IsTrue(page.IsSilent);
        Assert.AreEqual(SaveState.Modified, editor.State);
    }

    [STATestMethod]
    public void A_slow_page_that_answers_while_it_is_waited_for_again_loses_nothing()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (editor, page, _) = WritingInPage(vault);
        using (page)
        {
            PasteALot(editor, page);
            Assert.IsFalse(Wait(editor.FinishAsync()), "elle calcule encore");

            // Elle répond pendant l'attente d'après, à la toute première demande : c'est ce texte-là qui s'enregistre.
            var finishing = editor.FinishAsync();
            Assert.IsFalse(finishing.IsCompleted, "elle est attendue, même si elle s'est déjà tue");
            page.Receive(new TextEvent(1, Body + "COLLAGE\n"));
            Assert.IsTrue(Wait(finishing));
            Assert.AreEqual(Body + "COLLAGE\n", OnDisk(vault));
            Assert.AreEqual(SaveState.Saved, editor.State);
        }
    }

    /// <summary>Laisse tourner le fil de l'interface ce temps-là, sans rien attendre d'autre.</summary>
    private static void Pump(TimeSpan time)
    {
        var until = DateTime.UtcNow + time;
        UiThread.Until(() => DateTime.UtcNow > until, time + TimeSpan.FromSeconds(10));
    }

    [STATestMethod]
    public void An_old_answer_does_not_stand_for_keystrokes_the_page_takes_after_it()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (editor, page, _) = WritingInPage(vault);
        using (page)
        {
            PasteALot(editor, page);

            // Elle répond à la première demande pendant que l'on attend la seconde, puis prend une frappe, puis répond à la
            // seconde. Le temps laissé ici suffit à un FinishAsync qui prendrait la première réponse pour la sienne.
            var finishing = editor.FinishAsync();
            page.Receive(new TextEvent(1, Body + "k1\n"));
            Pump(TimeSpan.FromSeconds(1));
            var saidDone = finishing.IsCompleted;
            page.Receive(new EditedEvent());
            page.Receive(new TextEvent(2, Body + "k1k2\n"));

            Assert.IsTrue(Wait(finishing));
            Assert.IsFalse(saidDone, "dit enregistré avant la seconde frappe");
            Assert.AreEqual(Body + "k1k2\n", OnDisk(vault));
        }
    }

    [STATestMethod]
    public void Switching_to_the_code_waits_for_a_slow_page_and_stays_if_its_text_does_not_come()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (editor, page, source) = WritingInPage(vault);
        using (page)
        {
            PasteALot(editor, page);

            // Sans réponse, on reste dans le texte mis en forme : le code s'ouvrirait sans le collage, et le remplacerait.
            Wait(editor.ShowMarkdownAsync(true));
            Assert.IsFalse(editor.IsMarkdownShown);
            Assert.AreSame(page, editor.Surface);
            Assert.AreEqual("L'éditeur ne répond pas encore : vous restez dans le texte mis en forme, pour ne pas perdre vos derniers mots. Réessayez dans un instant.", editor.Problem, "et le bandeau le dit (M1)");
            Assert.IsFalse(editor.IsMarkdownOn, "le bouton est relâché");
            Assert.AreEqual(string.Empty, source.Document.Text);

            // Elle répond pendant l'attente : le code s'ouvre avec tout ce qui a été collé.
            var switching = editor.ShowMarkdownAsync(true);
            Assert.IsFalse(switching.IsCompleted);
            page.Receive(new TextEvent(1, Body + "COLLAGE\n"));
            Wait(switching);
            Assert.IsTrue(editor.IsMarkdownShown);
            Assert.IsFalse(editor.HasProblem, "l'éditeur a répondu : son message s'en va");
            Assert.AreEqual(Body + "COLLAGE\n", source.Document.Text);
            Assert.IsTrue(Wait(editor.FinishAsync()));
            Assert.AreEqual(Body + "COLLAGE\n", OnDisk(vault));
        }
    }

    /// <summary>L'éditeur figé finit par répondre, sans que l'on redemande le Markdown : enregistré, son message s'en va aussi.</summary>
    [STATestMethod]
    public void The_message_of_a_silent_page_goes_away_once_it_is_saved()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (editor, page, _) = WritingInPage(vault);
        using (page)
        {
            PasteALot(editor, page);
            Wait(editor.ShowMarkdownAsync(true));
            Assert.AreEqual(EditingText.VisualSilent, editor.Problem);

            page.Receive(new TextEvent(null, Body));
            Assert.IsTrue(Wait(editor.FinishAsync()));

            Assert.IsFalse(editor.HasProblem, "même sans rien avoir écrit : le texte est celui du disque");
        }
    }

    /// <summary>Ctrl+P, l'éditeur figé : l'impression n'aurait pas les derniers mots ; elle ne s'ouvre pas, et le bandeau le dit.</summary>
    [STATestMethod]
    public void Printing_with_a_silent_page_does_not_open_and_says_so()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var print = new PrintViewModel();
        var sheet = vault.Page(markdown: false, print: print);
        Wait(sheet.LoadCommand.ExecuteAsync(null));
        sheet.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => sheet.Editor is not null);
        using var page = new VisualEditor(string.Empty, _ => Outcome.Refused<byte[]>("non"), new FakeSpelling(), FakeEnvironment.WebData);
        sheet.Editor!.SaveDelay = TimeSpan.FromHours(1);
        sheet.Editor.Attach(new MarkdownEditor(), () => page);
        page.Receive(new ReadyEvent());
        page.Receive(new TextLoadedEvent());
        page.Receive(new EditedEvent());

        Wait(sheet.RequestPrintCommand.ExecuteAsync(null));
        Assert.IsFalse(print.IsOpen);
        Assert.AreEqual(EditingText.VisualSilent, sheet.Editor.Problem);

        page.Receive(new TextEvent(null, Body + "Suite.\n"));
        Wait(sheet.RequestPrintCommand.ExecuteAsync(null));
        Assert.IsTrue(print.IsOpen);
        Assert.IsFalse(sheet.Editor.HasProblem);
    }

    /// <summary>La fiche quittée sans que l'éditeur ait rendu ses derniers mots : au retour, jamais « Rien n'est perdu ».</summary>
    [STATestMethod]
    public void A_page_left_before_it_gave_its_last_words_never_says_nothing_is_lost()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (editor, page, source) = WritingInPage(vault);
        using (page)
        {
            page.Receive(new EditedEvent());
            var saving = editor.SaveAsync();
            editor.Release();
            Wait(saving);

            Assert.AreEqual(EditingText.VisualStoppedEarly, editor.Problem);
            Assert.AreEqual(SaveState.Modified, editor.State);

            // Rouverte en Markdown, le bandeau dit vrai ; dans le texte mis en forme, il n'a plus de sens.
            editor.Attach(source, () => null);
            Assert.IsTrue(editor.IsMarkdownShown);
            Assert.AreEqual(EditingText.VisualStoppedEarly, editor.Problem);
        }
    }

    /// <summary>La même, au retour dans le texte mis en forme : le bandeau ne dit pas que la fiche s'écrit en Markdown.</summary>
    [STATestMethod]
    public void A_page_left_early_and_opened_again_does_not_speak_of_markdown()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (editor, page, source) = WritingInPage(vault);
        using (page)
        {
            page.Receive(new EditedEvent());
            var saving = editor.SaveAsync();
            editor.Release();
            Wait(saving);
            Assert.AreEqual(EditingText.VisualStoppedEarly, editor.Problem);

            using var again = new VisualEditor(string.Empty, _ => Outcome.Refused<byte[]>("non"), new FakeSpelling(), FakeEnvironment.WebData);
            editor.Attach(source, () => again);

            Assert.IsTrue(editor.IsVisualShown);
            Assert.IsFalse(editor.HasProblem);
        }
    }

    /// <summary>
    /// Critère 46 : arrêté avec une frappe qu'il n'a pas rendue, l'éditeur laisse le Markdown, et le bandeau dit que les derniers mots
    /// peuvent manquer, même une fois enregistré ce qu'il avait donné ; sans rien en attente, « Rien n'est perdu ».
    /// </summary>
    [STATestMethod]
    [DataRow(true, "Le texte mis en forme s'est arrêté : la fiche s'écrit ici en Markdown. Les tout derniers mots peuvent manquer : relisez la fin de ce que vous écriviez.")]
    [DataRow(false, "Le texte mis en forme s'est arrêté : la fiche s'écrit ici en Markdown. Rien n'est perdu.")]
    public void A_page_that_stops_says_whether_the_last_words_may_be_missing(bool typed, string said)
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (editor, page, source) = WritingInPage(vault);
        using (page)
        {
            page.Receive(new EditedEvent());
            page.Receive(new TextEvent(null, Body + "Suite.\n"));
            if (typed)
            {
                page.Receive(new EditedEvent());
            }

            Wait(editor.VisualFailedAsync(opened: page.IsReady));

            Assert.IsTrue(editor.IsMarkdownShown);
            Assert.AreEqual(said, editor.Problem);
            Assert.AreEqual(Body + "Suite.\n", source.Document.Text);
            Assert.IsTrue(Wait(editor.FinishAsync()));
            Assert.AreEqual(Body + "Suite.\n", OnDisk(vault));
            Assert.AreEqual(said, editor.Problem, "l'enregistrement ne l'efface pas : il reste la fin à relire");

            // Le moteur redit toutes les quelques secondes que la page ne répond pas : déjà dit, et le bandeau fermé le reste.
            Wait(editor.VisualFailedAsync(opened: true));
            Assert.AreEqual(said, editor.Problem);
            editor.DismissProblemCommand.Execute(null);
            Wait(editor.VisualFailedAsync(opened: true));
            Assert.IsFalse(editor.HasProblem);
        }
    }

    /// <summary>Arrêté pendant que l'on écrivait déjà en Markdown : il avait tout donné en le quittant.</summary>
    [STATestMethod]
    public void A_page_that_stops_behind_the_code_says_nothing_is_lost()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (editor, page, _) = WritingInPage(vault);
        using (page)
        {
            Wait(editor.ShowMarkdownAsync(true));
            Assert.IsTrue(editor.IsMarkdownShown);

            Wait(editor.VisualFailedAsync(opened: true));

            Assert.AreEqual(EditingText.VisualStopped, editor.Problem);
        }
    }

    [STATestMethod]
    public void A_page_that_stopped_leaves_the_code_with_what_it_had_given()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (editor, page, source) = WritingInPage(vault);
        using (page)
        {
            page.Receive(new EditedEvent());
            page.Receive(new TextEvent(null, Body + "Suite.\n"));
            page.Receive(new EditedEvent());

            // Arrêtée, elle ne donnera plus rien : l'écriture continue dans le code, avec ce qu'on en a. Demandé deux fois (le
            // moteur s'arrête pendant que l'on passe au code), il ne s'ouvre qu'une : ce qui s'y tape n'est pas remplacé.
            var switching = editor.ShowMarkdownAsync(true);
            var failing = editor.VisualFailedAsync();
            Wait(switching);
            source.Document.Insert(0, "Tapé. ");
            Wait(failing);
            Assert.IsTrue(editor.IsMarkdownShown);
            Assert.AreEqual("Tapé. " + Body + "Suite.\n", source.Document.Text);
            Assert.IsTrue(Wait(editor.FinishAsync()));
            Assert.AreEqual("Tapé. " + Body + "Suite.\n", OnDisk(vault));
        }
    }

    [STATestMethod]
    public void Opening_another_sheet_waits_for_a_slow_page_and_leaves_the_code_to_it()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (editor, page, source) = WritingInPage(vault);
        using (page)
        {
            PasteALot(editor, page);

            // Le passage au code attend encore la page quand une autre fiche s'ouvre : le champ du code est à elle.
            var switching = editor.ShowMarkdownAsync(true);
            var saving = editor.SaveAsync();
            editor.Release();
            source.Document.Text = "L'autre fiche.\n";
            page.Receive(new TextEvent(1, Body + "COLLAGE\n"));
            Wait(saving);
            Wait(switching);

            Assert.AreEqual(Body + "COLLAGE\n", OnDisk(vault), "ses derniers mots ont été attendus");
            Assert.AreEqual("L'autre fiche.\n", source.Document.Text);
        }
    }

    [STATestMethod]
    public void A_late_answer_does_not_come_over_the_version_of_the_disk_just_taken()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (editor, page, _) = WritingInPage(vault);
        using (page)
        {
            page.Receive(new EditedEvent());
            page.Receive(new TextEvent(null, "LE MIEN\n"));
            var header = File.ReadAllText(SheetFile(vault))[..^Body.Length];
            File.WriteAllText(SheetFile(vault), header + "AILLEURS\n");
            Wait(editor.SaveAsync());
            Assert.IsTrue(editor.HasConflict);

            // Elle se tait sur la suite : la version du disque, choisie, se charge quand même.
            page.Receive(new EditedEvent());
            editor.ReloadDiskCommand.Execute(null);
            UiThread.Until(() => !editor.ReloadDiskCommand.IsRunning, TimeSpan.FromSeconds(20));
            Assert.AreEqual("AILLEURS\n", page.Text);

            // Puis elle répond à la vieille demande, avant d'avoir pris le nouveau texte.
            page.Receive(new TextEvent(1, "LE MIEN, ET LA SUITE\n"));
            Assert.IsTrue(Wait(editor.FinishAsync()));
            Assert.AreEqual("AILLEURS\n", OnDisk(vault), "ni l'écran ni le disque ne reviennent à l'autre version");

            page.Receive(new TextLoadedEvent());
            page.Receive(new EditedEvent());
            page.Receive(new TextEvent(null, "AILLEURS, ET LA SUITE\n"));
            Assert.IsTrue(Wait(editor.FinishAsync()));
            Assert.AreEqual("AILLEURS, ET LA SUITE\n", OnDisk(vault));
            var kept = vault.App.Editing.Versions(vault.SheetId).Value.Select(version => vault.App.Editing.ReadVersion(vault.SheetId, version.Name).Value.Trim()).ToList();
            Assert.Contains("LE MIEN", kept, "ce qu'on en connaissait est dans l'historique");
        }
    }

    [STATestMethod]
    public void Keeping_my_version_is_not_forgotten_when_it_meets_another_conflict()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (editor, surface) = Writing(vault);
        surface.Document.Insert(0, "Ajout. ");
        var header = File.ReadAllText(SheetFile(vault))[..^Body.Length];
        File.WriteAllText(SheetFile(vault), header + "Ailleurs.\n");
        Wait(editor.SaveAsync());

        // Ma version redevient celle que j'avais lue, et le disque change encore juste avant que je la garde.
        surface.Document.Remove(0, "Ajout. ".Length);
        File.WriteAllText(SheetFile(vault), header + "Ailleurs encore.\n");
        editor.KeepMineCommand.Execute(null);
        UiThread.Until(() => !editor.KeepMineCommand.IsRunning);
        Assert.IsTrue(editor.HasConflict);
        Assert.IsFalse(Wait(editor.FinishAsync()), "le disque porte l'autre version : rien n'est enregistré");
        Assert.AreEqual("Ailleurs encore.\n", OnDisk(vault));

        editor.KeepMineCommand.Execute(null);
        UiThread.Until(() => !editor.KeepMineCommand.IsRunning);
        Assert.IsTrue(Wait(editor.FinishAsync()));
        Assert.AreEqual(Body, OnDisk(vault));

        // La version du disque, choisie, fait oublier l'autre choix.
        File.WriteAllText(SheetFile(vault), header + "Ailleurs, à la fin.\n");
        surface.Document.Insert(0, "Ajout. ");
        Wait(editor.SaveAsync());
        editor.ReloadDiskCommand.Execute(null);
        UiThread.Until(() => !editor.ReloadDiskCommand.IsRunning);
        Assert.IsTrue(Wait(editor.FinishAsync()));
        Assert.AreEqual("Ailleurs, à la fin.\n", OnDisk(vault));
    }

    [STATestMethod]
    public void A_sheet_just_opened_for_writing_goes_back_to_reading_while_its_editor_starts()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        using var visual = new VisualEditor(string.Empty, _ => Outcome.Refused<byte[]>("non"), new FakeSpelling(), FakeEnvironment.WebData);
        var page = vault.Page(markdown: false);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.LoadCommand.IsRunning);
        page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => page.Editor is not null);
        page.Editor!.Attach(new MarkdownEditor(), () => visual);
        // Le clavier est déjà destiné au texte, que le moteur n'a pas encore chargé. Rien n'a pu y être tapé.
        ((IEditorSurface)visual).Focus();

        page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => !page.ToggleWritingCommand.IsRunning);

        Assert.IsFalse(page.IsWriting);
        Assert.AreEqual(Body, OnDisk(vault));
    }

    /// <summary>Une vue de schémas dans le vrai moteur, son éditeur ouvert sur un schéma.</summary>
    private sealed class OpenSchema : IDisposable
    {
        private readonly UiThread _ui = new();
        private readonly TestVaults _vaults = new(AppMode.Development);
        private readonly Window _window;

        public OpenSchema(bool opened = true)
        {
            _vaults.App.Vaults.Create(_vaults.PathOf("Coffre"));
            Schemas = new SchemaUseCases(_vaults.App.Host);
            Id = Schemas.Create("{\"format\": 2, \"titre\": \"Réseau du site\", \"equipements\": []}").Value.Id;
            Model = new SchemasPageViewModel(Schemas, _vaults.Picker, new FakeOpener(), FakeEnvironment.WebData);
            Page = new SchemasPage { DataContext = Model, Width = 1300, Height = 860 };
            _window = new Window { Content = new Canvas { Children = { Page } }, Left = -10000, Top = -10000, Width = 800, Height = 600, ShowActivated = false, ShowInTaskbar = false };
            _window.Resources.MergedDictionaries.Add(new TestShell().Design.Dictionary);
            _window.Show();
            TestShell.Flush();
            UiThread.Until(() => Page.Island?.IsReady == true, TimeSpan.FromMinutes(2));
            if (opened)
            {
                Model.OpenFrom(Id, () => { });
                UiThread.Until(() => Script("document.querySelector('dialog[open] input.titre')?.value === 'Réseau du site'") == "true", TimeSpan.FromSeconds(20));
            }
        }

        public SchemaUseCases Schemas { get; }

        public string Id { get; }

        public SchemasPageViewModel Model { get; }

        public SchemasPage Page { get; }

        public string Script(string expression)
        {
            var run = Page.Island!.RunScriptAsync(expression);
            UiThread.Until(() => run.IsCompleted);
            return run.Result;
        }

        public void Dispose()
        {
            _window.Close();
            Model.Dispose();
            _vaults.Dispose();
            _ui.Dispose();
        }
    }

    [EngineTest]
    public void A_frozen_schema_is_waited_for_two_seconds_at_a_time_until_it_answers()
    {
        using var scene = new OpenSchema();
        var island = scene.Page.Island!;
        var loop = FrozenPage.Freeze(island.View, TimeSpan.FromSeconds(8));

        Assert.IsFalse(Wait(scene.Model.LeaveAsync()), "rien ne dit que le schéma est enregistré");
        Assert.IsFalse(loop.IsCompleted, "deux secondes sans nouvelle d'elle suffisent : au bout des dix d'avant, elle aurait été libre");
        // Elle vient de se taire : un dialogue passe devant elle sans même attendre son image.
        Assert.IsTrue(island.SetCoveredAsync(true).IsCompleted);
        Assert.AreEqual(Visibility.Hidden, island.View.Visibility);
        Assert.IsTrue(island.SetCoveredAsync(false).IsCompleted);

        // Redemandée à chaque fois, elle est entendue dès qu'elle est libre : pendant une de ces attentes, ou à la suivante.
        var again = scene.Model.LeaveAsync();
        Assert.IsFalse(again.IsCompleted, "une page qui s'est tue est redemandée, pas tenue pour perdue");
        while (!Wait(again))
        {
            Assert.IsFalse(loop.IsCompleted && island.IsSilent, "libre, elle répond");
            again = scene.Model.LeaveAsync();
        }
        Assert.IsEmpty(scene.Model.Unsaved);
    }

    [EngineTest]
    public void A_frozen_schema_hides_behind_a_dialog_without_waiting_for_it()
    {
        using var scene = new OpenSchema(opened: false);
        var island = scene.Page.Island!;
        Covers(island.SetCoveredAsync, island.View);
        Assert.AreEqual(Visibility.Visible, island.View.Visibility, "découvert, le moteur est de nouveau là");
    }

    [EngineTest]
    public void Reading_is_back_on_screen_when_asked_while_the_editor_starts_and_writing_opens_again()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var page = vault.Page(markdown: false);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var sheet = new SheetPage { DataContext = page, Width = 1200, Height = 800 };
        var window = new Window { Content = new Canvas { Children = { sheet } }, Left = -10000, Top = -10000, Width = 800, Height = 600, ShowActivated = false, ShowInTaskbar = false };
        window.Resources.MergedDictionaries.Add(new TestShell().Design.Dictionary);
        window.Show();
        try
        {
            TestShell.Flush();
            page.ToggleWritingCommand.Execute(null);
            UiThread.AsSoonAs(() => sheet.EditorView.Visual is not null);
            var visual = sheet.EditorView.Visual!;
            ((IEditorSurface)visual).Focus();
            Assert.IsFalse(visual.IsReady, "le moteur démarre encore");

            page.ToggleWritingCommand.Execute(null);
            UiThread.Until(() => !page.IsWriting && !page.ToggleWritingCommand.IsRunning && !page.IsLoading);
            UiThread.Until(() => sheet.SheetText is { Visibility: Visibility.Visible, IsVisible: true } && !sheet.IsCovered);
            Assert.AreEqual(1, sheet.SheetText.Opacity);

            page.ToggleWritingCommand.Execute(null);
            UiThread.Until(() => sheet.EditorView.Visual is { HasShownText: true, IsReady: true }, TimeSpan.FromMinutes(2));
            Assert.AreNotSame(visual, sheet.EditorView.Visual);
            Assert.AreEqual(Body, OnDisk(vault));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>La fiche en écriture, figée sans que rien n'y attende : « Lire » répond quand même, sans l'image du texte.</summary>
    [EngineTest]
    [DataRow(false, DisplayName = "figée à l'instant")]
    [DataRow(true, DisplayName = "après un dialogue")]
    public void Reading_does_not_wait_for_a_frozen_page_where_nothing_is_pending(bool dialogBefore)
    {
        using var scene = new WritingScene();
        var visual = scene.Visual;
        Assert.IsTrue(Wait(visual.SyncAsync()));
        if (dialogBefore)
        {
            Wait(visual.SetCoveredAsync(true));
            Wait(visual.SetCoveredAsync(false));
        }

        var loop = FrozenPage.Freeze(visual.View, TimeSpan.FromSeconds(8));
        scene.Page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => !scene.Page.ToggleWritingCommand.IsRunning, TimeSpan.FromSeconds(40));

        // Le moteur quitté se ferme, la page avec lui, avant la fin de sa boucle : celle-ci ne rend jamais son « 1 ». Attendue, la
        // page l'aurait rendu avant.
        UiThread.Until(() => loop.IsCompleted, TimeSpan.FromSeconds(20));
        Assert.AreNotEqual("1", loop.Result, "la lecture n'a pas attendu que la page se libère");
        Assert.IsFalse(scene.Page.IsWriting);
        Assert.AreEqual(Body, OnDisk(scene.Vault));
        UiThread.Until(() => scene.Sheet.SheetText is { Visibility: Visibility.Visible, IsVisible: true } && !scene.Sheet.IsCovered, TimeSpan.FromSeconds(20));
    }

    /// <summary>Une fiche en écriture dans le vrai moteur, son texte à l'écran.</summary>
    private sealed class WritingScene : IDisposable
    {
        private readonly UiThread _ui = new();
        private readonly Window _window;

        public WritingScene()
        {
            Page = Vault.Page(markdown: false);
            Page.LoadCommand.Execute(null);
            UiThread.Until(() => !Page.IsLoading);
            Sheet = new SheetPage { DataContext = Page, Width = 1200, Height = 800 };
            _window = new Window { Content = new Canvas { Children = { Sheet } }, Left = -10000, Top = -10000, Width = 800, Height = 600, ShowActivated = false, ShowInTaskbar = false };
            _window.Resources.MergedDictionaries.Add(new TestShell().Design.Dictionary);
            _window.Show();
            TestShell.Flush();
            Page.ToggleWritingCommand.Execute(null);
            UiThread.Until(() => Sheet.EditorView.Visual is { HasShownText: true, IsReady: true }, TimeSpan.FromMinutes(2));
        }

        public ReadingVault Vault { get; } = new(Body, passage: false);

        public SheetPageViewModel Page { get; }

        public SheetPage Sheet { get; }

        public VisualEditor Visual => Sheet.EditorView.Visual!;

        public void Dispose()
        {
            _window.Close();
            Vault.Dispose();
            _ui.Dispose();
        }
    }

    [EngineTest]
    public void A_frozen_text_hides_behind_a_dialog_without_waiting_for_it()
    {
        using var scene = new WritingScene();
        var visual = scene.Visual;
        Covers(visual.SetCoveredAsync, visual.View);
        Assert.AreEqual(Visibility.Visible, visual.View.Visibility, "découvert, le moteur est de nouveau là");

        // Muette à la demande de son texte : un dialogue passe devant elle sans même attendre son image, et rien n'en demande une.
        var loop = FrozenPage.Freeze(visual.View, TimeSpan.FromSeconds(8));
        visual.InsertRule();
        Assert.IsFalse(Wait(visual.SyncAsync()));
        Assert.IsTrue(visual.IsSilent);
        Assert.IsTrue(visual.CaptureAsync().IsCompleted);
        Assert.IsTrue(visual.SetCoveredAsync(true).IsCompleted);
        Assert.AreEqual(Visibility.Hidden, visual.View.Visibility);
        Assert.IsFalse(loop.IsCompleted);
        UiThread.Until(() => loop.IsCompleted, TimeSpan.FromSeconds(20));
    }

    [STATestMethod]
    [DataRow(false, DisplayName = "pas encore ouvert")]
    [DataRow(true, DisplayName = "déjà fermé")]
    public void An_engine_that_is_not_there_gives_no_picture_and_no_error(bool closed)
    {
        using var ui = new UiThread();
        using var view = new Microsoft.Web.WebView2.Wpf.WebView2();
        if (closed)
        {
            view.Dispose();
        }

        Assert.IsNull(PictureOf(view), "le dialogue se montre quand même");
    }

    private static System.Windows.Media.Imaging.BitmapSource? PictureOf(Microsoft.Web.WebView2.Wpf.WebView2 view)
    {
        var picture = EnginePicture.TakeAsync(view, TimeSpan.FromSeconds(5));
        UiThread.Until(() => picture.IsCompleted);
        return picture.Result;
    }

    /// <summary>Recouvre une page saine, puis la même figée : le moteur est caché bien avant qu'elle ne réponde.</summary>
    private static void Covers(Func<bool, Task> cover, Microsoft.Web.WebView2.Wpf.WebView2 view)
    {
        var healthy = cover(true);
        UiThread.Until(() => healthy.IsCompleted);
        Assert.AreEqual(Visibility.Hidden, view.Visibility);
        var shown = cover(false);
        UiThread.Until(() => shown.IsCompleted);

        var loop = FrozenPage.Freeze(view, TimeSpan.FromSeconds(8));
        var covered = cover(true);
        UiThread.Until(() => covered.IsCompleted, TimeSpan.FromSeconds(20));
        Assert.IsFalse(loop.IsCompleted, "une seconde pour son image, et pas davantage : elle n'a pas attendu que la page se libère");
        Assert.AreEqual(Visibility.Hidden, view.Visibility, "le dialogue n'est plus derrière lui");

        var uncovered = cover(false);
        UiThread.Until(() => uncovered.IsCompleted);
        UiThread.Until(() => loop.IsCompleted, TimeSpan.FromSeconds(20));
    }
}
