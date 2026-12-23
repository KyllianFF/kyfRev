using System.IO;
using KyfRev.Application.Model;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 60, critère 6 : « Fermer » sur deux versions d'une fiche met le texte d'ici dans son historique ; si c'est impossible,
/// la raison remonte, et kyfRev reste ouvert. Coffres temporaires, fiche inventée.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ClosingLetGoTests
{
    private const string Body = "# Mitose\n\n## Partie\n\nUn premier paragraphe avec un mot.\n";

    private static string SheetFile(ReadingVault vault) => Path.Combine(vault.Root, "fiches", "Biologie", "Mitose.md");

    private static T Wait<T>(Task<T> task)
    {
        UiThread.Until(() => task.IsCompleted, TimeSpan.FromSeconds(30));
        return task.Result;
    }

    private static List<string> History(ReadingVault vault) =>
        [.. vault.App.Editing.Versions(vault.SheetId).Value.Select(version => vault.App.Editing.ReadVersion(vault.SheetId, version.Name).Value)];

    /// <summary>La fiche en écriture, son champ de code attaché, et « Ma suite. » tapé au bout, pas encore enregistré.</summary>
    private static (SheetPageViewModel Page, SheetEditorViewModel Editor) Writing(ReadingVault vault)
    {
        var page = vault.Page();
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading && !page.LoadCommand.IsRunning);
        page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => page.Editor is not null);
        var editor = page.Editor!;
        editor.SaveDelay = TimeSpan.FromHours(1);
        var surface = new MarkdownEditor();
        editor.Attach(surface, () => null);
        surface.Document.Insert(surface.Document.TextLength, "Ma suite.\n");
        return (page, editor);
    }

    [STATestMethod]
    public void A_save_that_failed_before_closing_is_tried_again_and_kyfRev_closes_once_it_is_written()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (page, editor) = Writing(vault);
        using (new FileStream(SheetFile(vault), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var saving = editor.SaveAsync();
            UiThread.Until(() => saving.IsCompleted, TimeSpan.FromSeconds(30));
            Assert.AreEqual(SaveState.Failed, editor.State, "la synchronisation tenait la fiche");
        }

        Assert.IsTrue(ClosingFlowTests.ClosesAfterSaving(page), "l'échec d'avant est retenté à la fermeture");
        StringAssert.EndsWith(File.ReadAllText(SheetFile(vault)), "Ma suite.\n", StringComparison.Ordinal);
    }

    [STATestMethod]
    public void A_sheet_held_three_seconds_by_another_program_is_written_and_kyfRev_closes_by_itself()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (page, _) = Writing(vault);
        var view = new Counted(page);
        var test = new TestShell();
        test.Shell.Navigate(new NavigationItem("fiche", "Mitose", KyfRev.DesignSystem.Controls.Icons.Document, int.MaxValue, view));
        var time = new ManualTime(ClosingFlowTests.Scene.Start);
        var flow = new LeavingFlow(test.Shell, time: time);
        test.Shell.Leaving = flow;
        var closes = 0;
        flow.CloseWindow = () => closes++;
        using var held = new FileStream(SheetFile(vault), FileMode.Open, FileAccess.Read, FileShare.Read);

        Assert.IsFalse(flow.Request(), "tenue : la fenêtre attend");

        // Un essai par demi-seconde : chacun se heurte à la fiche tenue ; au bout de trois secondes, l'autre programme la rend.
        for (var attempt = 1; attempt <= 6; attempt++)
        {
            UiThread.Until(() => view.Done == attempt, TimeSpan.FromSeconds(20));
            TestShell.Flush();
            Assert.IsFalse(flow.IsDialogOpen);
            Assert.AreEqual(UnsavedCause.Held, view.Unsaved.Single().Cause);
            if (attempt == 6)
            {
                held.Dispose();
            }
            time.Advance(TimeSpan.FromSeconds(0.5));
            TestShell.Flush();
            Assert.IsTrue(flow.IsWaiting, "la pastille, dès la demi-seconde");
        }
        UiThread.Until(() => closes == 1 || flow.IsDialogOpen, TimeSpan.FromSeconds(20));

        Assert.AreEqual(1, closes, "libérée avant cinq secondes : enregistrée, et la fenêtre se ferme sans message");
        Assert.IsFalse(flow.IsDialogOpen);
        Assert.AreEqual(7, view.Done);
        StringAssert.EndsWith(File.ReadAllText(SheetFile(vault)), "Ma suite.\n", StringComparison.Ordinal);
    }

    /// <summary>Une vue réelle, dont on compte les fins demandées : l'essai sait quand avancer l'horloge.</summary>
    private sealed class Counted(ILeaving view) : ILeaving
    {
        public int Done { get; private set; }

        public IReadOnlyList<Unsaved> Unsaved => view.Unsaved;

        public async Task<bool> LeaveAsync()
        {
            var left = await view.LeaveAsync().ConfigureAwait(true);
            Done++;
            return left;
        }
    }

    /// <summary>La fiche en écriture, son champ de code attaché ; un autre programme l'a changée sur le disque entre-temps.</summary>
    private static (SheetPageViewModel Page, SheetEditorViewModel Editor) InConflict(ReadingVault vault)
    {
        var (page, editor) = Writing(vault);
        var header = File.ReadAllText(SheetFile(vault))[..^Body.Length];
        File.WriteAllText(SheetFile(vault), header + "Ailleurs.\n");
        var saving = editor.SaveAsync();
        UiThread.Until(() => saving.IsCompleted);
        UiThread.Until(() => editor.HasConflict);
        return (page, editor);
    }

    [STATestMethod]
    public void Closing_on_two_versions_puts_mine_in_the_history_and_leaves_the_disk_as_it_is()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (page, editor) = InConflict(vault);
        var item = page.Unsaved.Single();
        Assert.AreEqual((UnsavedKind.Sheet, "Mitose", UnsavedCause.Conflict), (item.Kind, item.Name, item.Cause));
        var before = History(vault);

        Assert.IsNull(Wait(page.LetGoAsync(item)), "c'est fait : kyfRev peut se fermer");

        StringAssert.Contains(History(vault).Except(before).Single(), "Ma suite.", StringComparison.Ordinal);
        StringAssert.EndsWith(File.ReadAllText(SheetFile(vault)), "Ailleurs.\n", StringComparison.Ordinal);
        Assert.IsTrue(editor.HasConflict, "si l'on revient, le choix reste à faire");
    }

    [STATestMethod]
    public void A_sheet_held_by_another_program_still_takes_my_version_in_its_history()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (page, _) = InConflict(vault);
        var item = page.Unsaved.Single();
        var before = History(vault);

        using (new FileStream(SheetFile(vault), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.IsNull(Wait(page.LetGoAsync(item)), "l'historique n'a pas besoin de la fiche");
        }

        StringAssert.Contains(History(vault).Except(before).Single(), "Ma suite.", StringComparison.Ordinal);
    }

    [STATestMethod]
    public void A_history_that_cannot_take_my_version_says_so()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var (page, _) = InConflict(vault);
        var item = page.Unsaved.Single();
        // Un fichier a pris la place du dossier de ses versions : rien ne peut y entrer.
        var folder = Path.Combine(vault.Root, ".suivi", "versions", vault.SheetId);
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(folder)!);
        File.WriteAllText(folder, string.Empty);

        var refused = Wait(page.LetGoAsync(item));

        Assert.IsNotNull(refused);
        Assert.AreEqual((UnsavedKind.Sheet, "Mitose"), (refused.Kind, refused.Name));
        Assert.IsTrue(page.Unsaved.Single().Cause == UnsavedCause.Conflict, "le choix reste à faire");
    }

    [STATestMethod]
    public void Nothing_is_kept_aside_for_what_is_not_two_versions_of_a_sheet()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var page = vault.Page();

        Assert.IsNull(Wait(page.LetGoAsync(new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.Conflict))), "sans écriture en cours, rien à garder");
        var (writing, editor) = InConflict(vault);
        var before = History(vault).Count;
        Assert.IsNull(Wait(writing.LetGoAsync(new Unsaved(UnsavedKind.Comment, "Mitose", UnsavedCause.Refused))));
        Assert.IsNull(Wait(writing.LetGoAsync(new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.Silent))));
        Assert.HasCount(before, History(vault));

        // Le conflit tranché entre-temps : plus rien à mettre de côté.
        editor.ReloadDiskCommand.Execute(null);
        UiThread.Until(() => !editor.ReloadDiskCommand.IsRunning);
        var kept = History(vault).Count;
        Assert.IsNull(Wait(editor.SetMineAsideAsync()));
        Assert.HasCount(kept, History(vault));
    }

    [TestMethod]
    public void A_view_that_keeps_nothing_aside_lets_go_at_once()
    {
        ILeaving view = new Nothing();
        var letting = view.LetGoAsync(new Unsaved(UnsavedKind.Schema, "Réseau du site", UnsavedCause.Conflict));
        Assert.IsTrue(letting.IsCompletedSuccessfully);
        Assert.IsNull(letting.Result);
    }

    [STATestMethod]
    public void Back_in_the_definitions_the_keyboard_waits_for_the_glossary_to_be_read_again()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var glossary = new DefinitionsPageViewModel(vault.App.Annotations, new FakeOpener(), vault.App.Sheets) { PlacesPause = TimeSpan.Zero };
        var asked = 0;
        glossary.InputFocusAsked += (_, _) => asked++;
        var item = new Unsaved(UnsavedKind.Definition, string.Empty, UnsavedCause.Incomplete);

        // La vue relit le glossaire en s'ouvrant ; un gros import tient le coffre pendant ce temps.
        using (var hold = new VaultHold(vault.App))
        {
            glossary.LoadCommand.Execute(null);
            glossary.ReturnTo(item);
            TestShell.Flush();
            Assert.AreEqual(0, asked, "la liste refaite emporterait le clavier : il attend");
            hold.Release();
            UiThread.Until(() => !glossary.LoadCommand.IsRunning);
            TestShell.Flush();
        }

        Assert.AreEqual(1, asked);
        glossary.ReturnTo(item);
        Assert.AreEqual(2, asked, "rien à relire : tout de suite");
    }

    [STATestMethod]
    public void In_a_session_the_element_under_review_decides_what_is_kept_aside()
    {
        using var ui = new UiThread();
        var session = new StudySession("Coffre d'essai", new DateOnly(2026, 12, 17), [new SessionItem(ItemKind.Sheet, "a", "a")], 0, 0, 0, 0, TimeSpan.Zero, true);
        var element = new ClosingFlowTests.FakeView { Refuse = item => new Unsaved(item.Kind, item.Name, UnsavedCause.Held) };
        var study = new StudySessionViewModel(session, new MemorySessions(), TimeProvider.System, (_, _) => element, () => { }, () => { });
        study.Begin();
        var conflict = new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.Conflict);

        var refused = Wait(study.LetGoAsync(conflict));

        CollectionAssert.AreEqual(new[] { conflict }, element.LetGo);
        Assert.AreEqual(UnsavedCause.Held, refused?.Cause);
        var empty = new StudySessionViewModel(session with { Items = [] }, new MemorySessions(), TimeProvider.System, (_, _) => element, () => { }, () => { });
        empty.Begin();
        Assert.IsNull(Wait(empty.LetGoAsync(conflict)), "sans élément en cours, rien à garder");
    }

    private sealed class Nothing : ILeaving
    {
        public Task<bool> LeaveAsync() => Task.FromResult(true);
    }
}
