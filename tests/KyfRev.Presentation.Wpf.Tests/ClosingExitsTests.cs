using KyfRev.Application.Model;
using KyfRev.Application.Modules;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 60, lot 2A : un seul chemin pour changer de vue. Pendant une fermeture, aucune sortie ne quitte la page dont kyfRev attend
/// le texte, dès la demande et non une demi-seconde après ; ce qui se fait « une fois arrivé » ne part jamais si l'on reste. Sans
/// fermeture, on arrive dans le même appel, après que la vue a été prévenue. Les noms sont inventés.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ClosingExitsTests
{
    /// <summary>Une page hors du menu, qui compte ses arrivées.</summary>
    private sealed class AwarePage(List<string> said, string name) : INavigationAware
    {
        public void OnNavigatedTo() => said.Add(name + " prévenue");
    }

    private static NavigationItem Elsewhere(object page) => new("ailleurs", "Ailleurs", Icons.Document, int.MaxValue, page);

    /// <summary>Le menu, les onglets, Ctrl+1 à 9, la recherche et tout départ sont sans effet dès la demande de fermer.</summary>
    [STATestMethod]
    public void During_a_closing_no_exit_of_the_shell_leaves_the_page_from_the_request_on()
    {
        using var scene = new ClosingFlowTests.Scene();
        var shell = scene.Shell;
        var pages = 0;
        var session = new StudySession("coffre", new DateOnly(2026, 12, 19), [new SessionItem(ItemKind.Sheet, "a", "a"), new SessionItem(ItemKind.Sheet, "b", "b")], 0, 0, 0, 0, TimeSpan.Zero, true);
        var study = new StudySessionViewModel(session, new MemorySessions(), TimeProvider.System, (_, _) => ++pages, () => { }, () => { }, arrive => shell.Depart(arrive));
        study.Begin();
        scene.Page.Hang = new TaskCompletionSource<bool>();
        var shown = shell.Current;

        Assert.IsFalse(scene.Flow.Request());
        Assert.IsTrue(scene.Flow.IsBusy);
        Assert.IsFalse(shell.IsLeaving, "la saisie ne s'arrête qu'au bout d'une demi-seconde : les sorties, dès la demande");

        var arrived = 0;
        var main = shell.MainNavigation[1];
        var secondary = shell.SecondaryNavigation[0];
        (string Exit, Action Leave)[] exits =
        [
            ("le menu, même montré au survol", () => shell.SelectedMain = main),
            ("le bas du menu", () => shell.SelectedSecondary = secondary),
            ("un onglet", () => shell.SelectedTab = shell.TabNavigation[1]),
            ("« Plus », la barre d'état, une commande", () => shell.NavigateCommand.Execute(secondary)),
            ("Ctrl+2", () => shell.NavigateToPositionCommand.Execute("2")),
            ("la recherche, « Aller à »", () => shell.PaletteResults.First(entry => entry.Label == ShellText.GoTo(main.Label)).Execute()),
            ("une vue, avec ce qui se fait une fois arrivé", () => shell.GoTo(main, () => arrived++)),
            ("une page hors du menu", () => shell.GoTo(Elsewhere(new object()), () => arrived++)),
            ("un fichier pris d'ailleurs", () => Assert.IsNull(shell.ShowOutside(Elsewhere(new object()), () => arrived++))),
            ("un départ sans entrée du menu", () => shell.Depart(() => arrived++)),
            ("« Suivant » en séance", () => study.NextCommand.Execute(null)),
            ("« Terminer » en séance", () => study.EndCommand.Execute(null)),
        ];
        foreach (var (exit, leave) in exits)
        {
            leave();
            Assert.AreSame(shown, shell.Current, exit);
            Assert.IsNull(shell.SelectedMain, exit + " : la sélection revient à la vue affichée");
            Assert.IsNull(shell.SelectedSecondary, exit);
            Assert.IsNull(shell.SelectedTab, exit);
        }
        Assert.AreEqual(0, arrived, "rien de ce qui se fait une fois arrivé ne part");
        Assert.AreEqual(1, pages, "la séance reste sur son élément");
        Assert.AreEqual(0, study.Session.Position);
        Assert.IsFalse(study.IsFinished);

        // La fermeture arrêtée, kyfRev reste ouvert : les sorties reprennent.
        scene.Flow.Abandon();
        // La page rend sa réponse : la quitter ne la fait plus attendre.
        scene.Page.Hang.SetResult(true);
        TestShell.Flush();
        shell.GoTo(main, () => arrived++);
        Assert.AreSame(main, shell.Current);
        Assert.AreSame(main, shell.SelectedMain);
        Assert.AreEqual(1, arrived);
        study.NextCommand.Execute(null);
        Assert.AreEqual(2, pages);
        Assert.AreEqual(1, study.Session.Position);
    }

    /// <summary>Pendant une fermeture, un clic sur une autre entrée du menu laisse la sélection sur la vue affichée, qui y est.</summary>
    [STATestMethod]
    public void During_a_closing_the_menu_selection_stays_on_the_view_shown()
    {
        using var scene = new ClosingFlowTests.Scene(drafts: true);
        var shell = scene.Shell;
        var today = shell.MainNavigation[0];
        shell.GoTo(today);
        scene.Draft.Hang = new TaskCompletionSource<bool>();

        Assert.IsFalse(scene.Flow.Request());
        shell.SelectedMain = shell.MainNavigation[1];
        shell.SelectedSecondary = shell.SecondaryNavigation[0];

        Assert.AreSame(today, shell.Current);
        Assert.AreSame(today, shell.SelectedMain);
        Assert.IsNull(shell.SelectedSecondary);
        Assert.AreSame(today, shell.SelectedTab);
        scene.Flow.Abandon();
    }

    /// <summary>
    /// Ce qui s'ouvre depuis le coffre (une fiche à lire, à écrire, à imprimer, un passage, la charge, la santé, une séance) ne
    /// quitte pas la page pendant une fermeture ; la charge n'est pas préparée pour rien.
    /// </summary>
    [STATestMethod]
    public void During_a_closing_what_opens_from_the_vault_neither_leaves_nor_prepares()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault("# Mitose\n\nUn paragraphe.\n", passage: false);
        var test = new TestShell();
        var shell = test.Shell;
        var workload = new WorkloadPageViewModel(vault.App.Reminders, vault.App.Reviews, new FakeOpener());
        var today = DateOnly.FromDateTime(vault.Time.GetLocalNow().DateTime);
        var kept = new StudySession(vault.App.Vaults.State().Vault!, today, [new SessionItem(ItemKind.Sheet, vault.SheetId, vault.SheetId), new SessionItem(ItemKind.Sheet, vault.SheetId, vault.SheetId)], 1, 1, 0, 0, TimeSpan.FromMinutes(3), true);
        var sessions = new MemorySessions { Kept = kept };
        var navigation = new ReviewNavigation(vault.App.Sheets, vault.App.Annotations, vault.App.Reviews, vault.App.Reminders, vault.App.Vaults, sessions, vault.Time, new RecordingLinks(), vault.App.Editing, FakeEnvironment.Markdown())
        {
            Workload = workload,
        };
        navigation.Attach(shell);
        shell.ShowWorkspace();
        var page = new ClosingFlowTests.FakeView { Hang = new TaskCompletionSource<bool>() };
        shell.GoTo(Elsewhere(page));
        var shown = shell.Current;
        var flow = new LeavingFlow(shell, time: new ManualTime(ClosingFlowTests.Scene.Start));
        shell.Leaving = flow;
        Assert.IsFalse(flow.Request());

        var due = new DueItem(ItemKind.Sheet, vault.SheetId, vault.SheetId, "Mitose", null, null, [], null, "Biologie", [], "J1", new DateOnly(2026, 10, 2), 1, new DateOnly(2026, 10, 1), 1, true);
        (string Exit, Action Open)[] exits =
        [
            ("lire une fiche", () => navigation.OpenSheet(vault.SheetId)),
            ("une fiche dans le mode choisi", () => navigation.OpenSheetAsChosen(vault.SheetId)),
            ("l'écrire", () => navigation.WriteSheet(vault.SheetId)),
            ("l'imprimer", () => navigation.PrintSheet(vault.SheetId)),
            ("la réviser", () => navigation.ReviseSheet(vault.SheetId)),
            ("un passage dans sa fiche", () => navigation.OpenPassageInSheet(vault.SheetId, "p")),
            ("un passage à réviser", () => navigation.Open(due with { Kind = ItemKind.Passage, Id = "p" }, activeRecall: false)),
            ("la charge à venir", () => navigation.OpenWorkload(DashboardFilter.Passages, new DateOnly(2026, 10, 3))),
            ("la santé du coffre", navigation.OpenHealth),
            ("commencer une séance", () => navigation.StartSession([due], activeRecall: false)),
            ("reprendre la séance", navigation.ResumeSession),
        ];
        foreach (var (exit, open) in exits)
        {
            open();
            Assert.AreSame(shown, shell.Current, exit);
        }
        Assert.AreEqual(DashboardFilter.All, workload.SelectedFilter.Value, "la charge n'est préparée qu'une fois affichée");
        Assert.AreEqual(0, sessions.Saves, "la séance gardée n'est pas remplacée par une séance qui ne s'affiche pas");
        Assert.AreSame(kept, sessions.Kept);
        flow.Abandon();
        page.Hang.SetResult(true);
        TestShell.Flush();

        navigation.OpenWorkload(DashboardFilter.Passages);
        Assert.AreSame(workload, shell.Current.Page);
        Assert.AreEqual(DashboardFilter.Passages, workload.SelectedFilter.Value, "préparée une fois arrivé");
        workload.BackCommand.Execute(null);
        Assert.AreSame(shown, shell.Current, "« Retour » ramène d'où l'on vient");

        navigation.ResumeSession();
        var study = (StudySessionViewModel)shell.Current.Page;
        Assert.AreEqual(1, study.Session.Position, "reprise là où elle s'était arrêtée");
        Assert.AreEqual(1, sessions.Saves, "commencée une fois affichée : gardée dès lors");
    }

    /// <summary>
    /// Sans fermeture, on arrive dans le même appel : la vue est affichée et prévenue, puis ce qui se fait une fois arrivé se fait.
    /// Déjà affichée, ce qui se fait une fois arrivé se fait aussitôt, sans la prévenir de nouveau ; un départ part aussitôt.
    /// </summary>
    [STATestMethod]
    public void Arriving_happens_in_the_same_call_once_the_view_is_told()
    {
        var test = new TestShell();
        var shell = test.Shell;
        shell.ShowWorkspace();
        var said = new List<string>();
        var item = Elsewhere(new AwarePage(said, "la page"));

        shell.GoTo(item, () => said.Add("arrivé"));

        Assert.AreSame(item, shell.Current, "dans le même appel");
        Assert.IsNull(shell.SelectedMain);
        Assert.AreEqual("la page prévenue ; arrivé", string.Join(" ; ", said));

        shell.GoTo(item, () => said.Add("de nouveau"));
        Assert.AreEqual("la page prévenue ; arrivé ; de nouveau", string.Join(" ; ", said), "déjà affichée : ni rechargée ni prévenue");

        shell.Depart(() => said.Add("parti"));
        Assert.AreEqual("parti", said[^1]);

        var secondary = shell.SecondaryNavigation[0];
        shell.GoTo(secondary);
        Assert.AreSame(secondary, shell.Current);
        Assert.AreSame(secondary, shell.SelectedSecondary);
        Assert.IsNull(shell.SelectedMain);
        Assert.ThrowsExactly<ArgumentNullException>(() => shell.GoTo(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => shell.Depart(null!));
    }

    /// <summary>
    /// Sans coffre, aucune vue ne s'ouvre ; un fichier pris d'ailleurs passe par-dessus l'accueil et y revient, par un départ, et
    /// ne se lit qu'une fois affiché. Pendant une fermeture, il ne revient pas à l'accueil.
    /// </summary>
    [STATestMethod]
    public void Over_the_welcome_a_file_from_elsewhere_departs_and_comes_back()
    {
        using var ui = new UiThread();
        var test = new TestShell();
        var shell = test.Shell;
        shell.ShowWelcome(new object());
        var welcome = shell.Current;
        var arrived = 0;

        shell.GoTo(shell.MainNavigation[0], () => arrived++);
        Assert.AreSame(welcome, shell.Current, "sans coffre, aucune vue");
        Assert.AreEqual(0, arrived);

        var file = new ClosingFlowTests.FakeView();
        var item = new NavigationItem(CorePages.Outside, "Fichier", Icons.Document, int.MaxValue, file);
        var back = shell.ShowOutside(item, () => arrived++);
        Assert.AreSame(item, shell.Current);
        Assert.AreEqual(1, arrived, "lu une fois affiché");
        Assert.IsNotNull(back);

        file.Hang = new TaskCompletionSource<bool>();
        var flow = new LeavingFlow(shell, time: new ManualTime(ClosingFlowTests.Scene.Start));
        shell.Leaving = flow;
        Assert.IsFalse(flow.Request());
        back();
        Assert.AreSame(item, shell.Current, "pendant une fermeture, le fichier reste");
        _ = shell.ShowOutside(Elsewhere(new object()), () => arrived++);
        Assert.AreSame(item, shell.Current, "un autre fichier attend aussi");
        Assert.AreEqual(1, arrived);
        flow.Abandon();
        file.Hang.SetResult(true);
        TestShell.Flush();

        back();
        Assert.AreSame(welcome, shell.Current, "« Fermer le fichier » revient à l'accueil");
        back();
        Assert.AreSame(welcome, shell.Current);
    }

    /// <summary>Le module de la vue affichée se retire pendant une fermeture : sa vue se ferme, on la quitte quand même.</summary>
    [STATestMethod]
    public void A_module_removed_during_a_closing_still_leaves_its_view()
    {
        using var scene = new ClosingFlowTests.Scene();
        var shell = scene.Shell;
        var module = CorePages.FromModule(new NavigationEntry("citations", "Citations", 60)) with { Page = scene.Page };
        shell.SetModuleEntries([module]);
        shell.GoTo(module);
        scene.Page.Hang = new TaskCompletionSource<bool>();
        Assert.IsFalse(scene.Flow.Request());

        shell.SetModuleEntries([]);

        Assert.AreSame(shell.Home, shell.Current);
        Assert.AreSame(shell.Home, shell.SelectedMain);
        scene.Flow.Abandon();
    }
}
