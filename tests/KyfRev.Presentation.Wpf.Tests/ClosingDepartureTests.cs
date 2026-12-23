using KyfRev.Application.Model;
using KyfRev.Application.Modules;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 60, lot 2B : quitter la page affichée suit la règle de la fermeture, sans fermer. Critères 24 à 43, sur des vues simulées
/// et une horloge qui n'avance qu'à la demande. Les noms sont inventés.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ClosingDepartureTests
{
    private const string Ospf = "Routage OSPF";

    private static string Named(string name) => ClosingText.Isolated(name);

    /// <summary>« Carnet », ou la vue du menu qui suit « Aujourd'hui ».</summary>
    private static NavigationItem Notebook(ClosingFlowTests.Scene scene) => scene.Shell.MainNavigation[1];

    private static ClosingMessage Shown(ClosingFlowTests.Scene scene) =>
        new(scene.Flow.DialogTitle, scene.Flow.DialogMessage, scene.Flow.DialogReturn, scene.Flow.DialogClose);

    /// <summary>Critère 24 : rien à enregistrer, la vue change dans le même appel, sans pastille ni message.</summary>
    [STATestMethod]
    public void Nothing_to_save_arrives_in_the_same_call()
    {
        using var scene = new ClosingFlowTests.Scene();
        var notebook = Notebook(scene);
        var arrived = 0;

        scene.Shell.GoTo(notebook, () => arrived++);

        Assert.AreSame(notebook, scene.Shell.Current, "dans le même appel");
        Assert.AreEqual(1, arrived);
        Assert.AreEqual(1, scene.Page.Leaves, "la page a été priée de finir");
        Assert.IsFalse(scene.Flow.IsBusy || scene.Flow.IsDeparting);
        scene.Pass(TimeSpan.FromSeconds(1));
        Assert.IsEmpty(scene.Seen);
    }

    /// <summary>Question 1 de l'architecte : une vue qui garde son brouillon (les définitions) se quitte sans attendre.</summary>
    [STATestMethod]
    public void A_view_keeping_its_draft_is_left_without_waiting()
    {
        using var scene = new ClosingFlowTests.Scene(drafts: true);
        var definitions = scene.Shell.AllNavigation.First(item => ReferenceEquals(item.Page, scene.Draft));
        scene.Shell.GoTo(definitions);
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Definition, "Aire", UnsavedCause.Held));
        var notebook = Notebook(scene);

        scene.Shell.GoTo(notebook);

        Assert.AreSame(notebook, scene.Shell.Current);
        Assert.AreEqual(0, scene.Draft.Leaves, "rien ne lui est demandé : la fermeture et le verrouillage la rattrapent");
    }

    /// <summary>Critère 25 : enregistré avant la demi-seconde, la vue change sans rien montrer.</summary>
    [STATestMethod]
    public void A_save_within_half_a_second_arrives_without_pill()
    {
        using var scene = new ClosingFlowTests.Scene();
        scene.Page.Hang = new TaskCompletionSource<bool>();
        var notebook = Notebook(scene);
        var shown = scene.Shell.Current;

        scene.Shell.GoTo(notebook);
        Assert.AreSame(shown, scene.Shell.Current, "pas avant que la page ait fini");
        Assert.IsTrue(scene.Flow.IsDeparting);
        scene.Pass(TimeSpan.FromSeconds(0.4));
        scene.Page.Hang.SetResult(true);
        scene.Pass(TimeSpan.Zero);

        Assert.AreSame(notebook, scene.Shell.Current);
        Assert.IsFalse(scene.Shell.IsLeaving);
        Assert.IsEmpty(scene.Seen);
        Assert.AreEqual(0, scene.Closes, "un départ ne ferme rien");
    }

    /// <summary>Critère 26 : tenue trois secondes, la pastille du départ paraît, puis la vue s'ouvre seule, sans message.</summary>
    [STATestMethod]
    public void A_sheet_held_three_seconds_shows_the_pill_then_arrives_by_itself()
    {
        using var scene = new ClosingFlowTests.Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        var notebook = Notebook(scene);

        scene.Shell.GoTo(notebook);
        scene.Pass(TimeSpan.FromSeconds(0.5));
        Assert.IsTrue(scene.Shell.IsLeaving, "la saisie s'arrête");
        Assert.IsTrue(scene.Flow.IsWaiting);
        Assert.AreEqual(ClosingText.WaitingView, scene.Flow.WaitingText);
        scene.Pass(TimeSpan.FromSeconds(2.5));
        Assert.IsGreaterThanOrEqualTo(5, scene.Page.Leaves);

        scene.Page.Left.Clear();
        scene.Pass(TimeSpan.FromSeconds(0.5));

        Assert.AreSame(notebook, scene.Shell.Current);
        Assert.IsFalse(scene.Shell.IsLeaving || scene.Flow.IsBusy);
        Assert.AreEqual(ClosingText.Waiting, scene.Flow.WaitingText, "la pastille de la fermeture revient");
        CollectionAssert.DoesNotContain(scene.Seen, nameof(LeavingFlow.IsDialogOpen));
        Assert.AreEqual(0, scene.Closes);
    }

    /// <summary>Critère 27 : tenue longtemps, le message vient à cinq secondes et nomme la destination ; libérée, on arrive.</summary>
    [STATestMethod]
    public void A_sheet_held_long_shows_the_message_naming_the_destination_and_arrives_once_freed()
    {
        using var scene = new ClosingFlowTests.Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        var notebook = Notebook(scene);

        scene.Shell.GoTo(notebook);
        scene.Pass(TimeSpan.FromSeconds(4.9));
        Assert.IsFalse(scene.Flow.IsDialogOpen);
        scene.Pass(TimeSpan.FromSeconds(0.1));

        Assert.IsTrue(scene.Flow.IsDialogOpen);
        Assert.AreEqual(ClosingText.Of(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held), new Departure(notebook.Label)), Shown(scene));
        StringAssert.Contains(scene.Flow.DialogMessage, $"et ouvrira « {Named(notebook.Label)} » dès que ce sera fait.", StringComparison.Ordinal);
        Assert.AreEqual("Continuer sans enregistrer", scene.Flow.DialogClose);

        scene.Page.Left.Clear();
        scene.Pass(LeavingFlow.RetryGap);

        Assert.AreSame(notebook, scene.Shell.Current, "libérée, la destination s'ouvre seule");
        Assert.IsFalse(scene.Flow.IsDialogOpen);
    }

    /// <summary>Critère 29 : « Revenir » garde la page, le clavier revient à l'élément, et rien ne part ensuite.</summary>
    [STATestMethod]
    public void Coming_back_keeps_the_page_and_nothing_leaves_afterwards()
    {
        using var scene = new ClosingFlowTests.Scene();
        var held = new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held);
        scene.Page.Left.Add(held);
        var shown = scene.Shell.Current;
        var notebook = Notebook(scene);

        scene.Shell.SelectedMain = notebook;
        Assert.AreSame(shown, scene.Shell.Current);
        scene.Pass(LeavingFlow.HeldPatience);
        scene.Flow.Answer(DialogChoice.Primary);
        scene.Pass(TimeSpan.Zero);

        Assert.AreSame(shown, scene.Shell.Current);
        Assert.IsNull(scene.Shell.SelectedMain, "la sélection du menu revient à la vue affichée");
        CollectionAssert.Contains(scene.Page.ReturnedTo, held);
        Assert.IsFalse(scene.Shell.IsLeaving || scene.Flow.IsBusy);

        scene.Page.Left.Clear();
        scene.Pass(TimeSpan.FromSeconds(5));
        Assert.AreSame(shown, scene.Shell.Current, "aucune navigation ne part, même à la libération");
        Assert.AreEqual(0, scene.Closes);
    }

    /// <summary>Critère 30 : le bouton écarté laisse ce qui reste, et la destination s'ouvre.</summary>
    [STATestMethod]
    public void Going_on_without_saving_opens_the_destination()
    {
        using var scene = new ClosingFlowTests.Scene();
        var refused = new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused, "Accès refusé.");
        scene.Page.Left.Add(refused);
        var notebook = Notebook(scene);
        var arrived = 0;

        scene.Shell.GoTo(notebook, () => arrived++);
        scene.Pass(TimeSpan.Zero);
        Assert.IsTrue(scene.Flow.IsDialogOpen, "un refus : le message tout de suite");
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);

        Assert.AreSame(notebook, scene.Shell.Current);
        Assert.AreEqual(1, arrived);
        CollectionAssert.Contains(scene.Page.LetGo, refused);
        Assert.AreEqual(0, scene.Closes);
        Assert.IsFalse(scene.Flow.MayClose, "un départ ne touche pas à la fermeture");
    }

    /// <summary>Critère 31 : disque plein, le message sans attente ; la place rendue, un essai toutes les deux secondes fait arriver.</summary>
    [STATestMethod]
    public void A_full_disk_says_so_at_once_and_arrives_once_room_is_made()
    {
        using var scene = new ClosingFlowTests.Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.DiskFull));
        var notebook = Notebook(scene);

        scene.Shell.GoTo(notebook);
        scene.Pass(TimeSpan.Zero);
        Assert.IsTrue(scene.Flow.IsDialogOpen);
        StringAssert.EndsWith(scene.Flow.DialogMessage, $", puis ouvrira « {Named(notebook.Label)} ».", StringComparison.Ordinal);

        scene.Page.Left.Clear();
        scene.Pass(LeavingFlow.RetryGap);
        Assert.AreSame(notebook, scene.Shell.Current);
    }

    /// <summary>Critère 32 : un conflit, « Continuer » garde ma version, puis arrive ; si elle ne peut se garder, on reste.</summary>
    [STATestMethod]
    public void A_conflict_goes_on_once_my_version_is_kept_or_stays_with_the_reason()
    {
        using var scene = new ClosingFlowTests.Scene();
        var conflict = new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Conflict);
        scene.Page.Left.Add(conflict);
        scene.Page.Refuse = item => new Unsaved(item.Kind, item.Name, UnsavedCause.Refused, "Accès refusé.");
        var notebook = Notebook(scene);
        var shown = scene.Shell.Current;

        scene.Shell.GoTo(notebook);
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual("Choisir la version", scene.Flow.DialogReturn);
        Assert.AreEqual("Continuer", scene.Flow.DialogClose);
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.AreSame(shown, scene.Shell.Current, "ma version n'a pas pu aller dans l'historique : on reste");
        Assert.IsTrue(scene.Flow.IsDialogOpen);
        StringAssert.Contains(scene.Flow.DialogMessage, "Accès refusé.", StringComparison.Ordinal);

        scene.Page.Refuse = null;
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.AreSame(notebook, scene.Shell.Current);
    }

    /// <summary>Critère 33 : l'éditeur figé, « Continuer quand même » ouvre la destination.</summary>
    [STATestMethod]
    public void A_silent_editor_goes_on_anyway()
    {
        using var scene = new ClosingFlowTests.Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Silent));
        var notebook = Notebook(scene);

        scene.Shell.GoTo(notebook);
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual("L'éditeur ne répond plus", scene.Flow.DialogTitle);
        Assert.AreEqual("Continuer quand même", scene.Flow.DialogClose);
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.AreSame(notebook, scene.Shell.Current);
    }

    /// <summary>Critère 34 : un commentaire refusé passe avant le texte tenu ; la destination ne s'ouvre qu'une fois les deux réglés.</summary>
    [STATestMethod]
    public void A_refused_comment_comes_first_and_the_destination_waits_for_both()
    {
        using var scene = new ClosingFlowTests.Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Comment, Ospf, UnsavedCause.Refused));
        var notebook = Notebook(scene);
        var shown = scene.Shell.Current;

        scene.Shell.GoTo(notebook);
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual("Votre commentaire n'est pas enregistré", scene.Flow.DialogTitle);
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.AreSame(shown, scene.Shell.Current, "le texte tenu reste");
        Assert.AreEqual("Votre texte n'est pas enregistré", scene.Flow.DialogTitle);

        scene.Page.Left.RemoveAt(0);
        scene.Pass(LeavingFlow.RetryGap);
        Assert.AreSame(notebook, scene.Shell.Current);
    }

    /// <summary>Critère 36 (K1) : deux demandes avant la pastille, la dernière l'emporte, et c'est elle que le message nomme.</summary>
    [STATestMethod]
    public void The_last_destination_asked_wins_and_is_the_one_named()
    {
        using var scene = new ClosingFlowTests.Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        var first = scene.Shell.MainNavigation[0];
        var last = Notebook(scene);
        var arrivals = new List<string>();

        scene.Shell.GoTo(first, () => arrivals.Add("première"));
        scene.Pass(TimeSpan.FromSeconds(0.2));
        scene.Shell.NavigateToPositionCommand.Execute("2");
        scene.Pass(LeavingFlow.HeldPatience);
        StringAssert.Contains(scene.Flow.DialogMessage, Named(last.Label), StringComparison.Ordinal);

        // Un fichier reçu pendant le message prend la place, nommé à son tour (critère 39).
        Assert.IsFalse(scene.Flow.Defer(() => { }), "pendant un départ, rien n'attend « Revenir » : la demande devient la destination");
        scene.Shell.GoTo(new NavigationItem("charge", "Charge à venir", Icons.Chart, int.MaxValue, new object()));
        StringAssert.Contains(scene.Flow.DialogMessage, Named("Charge à venir"), StringComparison.Ordinal);
        scene.Shell.GoTo(last, () => arrivals.Add("dernière"));

        scene.Page.Left.Clear();
        scene.Pass(LeavingFlow.RetryGap);
        Assert.AreSame(last, scene.Shell.Current);
        Assert.AreEqual("dernière", string.Join(" ; ", arrivals));
    }

    /// <summary>Critère 37 : une fermeture demandée pendant un départ prend sa place ; la destination est oubliée.</summary>
    [STATestMethod]
    public void Closing_during_a_departure_takes_its_place_with_its_own_texts()
    {
        using var scene = new ClosingFlowTests.Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        var shown = scene.Shell.Current;
        scene.Shell.GoTo(Notebook(scene));
        scene.Pass(LeavingFlow.HeldPatience);
        Assert.AreEqual("Continuer sans enregistrer", scene.Flow.DialogClose);

        Assert.IsFalse(scene.Flow.Request(), "la croix pendant le message");
        Assert.IsFalse(scene.Flow.IsDeparting);
        Assert.AreEqual(ClosingText.Waiting, scene.Flow.WaitingText);
        scene.Pass(LeavingFlow.HeldPatience);
        Assert.AreEqual(ClosingText.Of(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held)), Shown(scene), "les textes de la fermeture");

        scene.Page.Left.Clear();
        scene.Pass(LeavingFlow.RetryGap);
        Assert.AreEqual(1, scene.Closes, "libérée, kyfRev se ferme");
        Assert.AreSame(shown, scene.Shell.Current, "la destination est oubliée");
    }

    /// <summary>Critère 37 : « Revenir » de la fermeture qui a pris la place du départ : on reste sur la fiche.</summary>
    [STATestMethod]
    public void Coming_back_from_the_closing_that_took_the_place_stays_on_the_sheet()
    {
        using var scene = new ClosingFlowTests.Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        var shown = scene.Shell.Current;
        scene.Shell.GoTo(Notebook(scene));
        scene.Pass(TimeSpan.FromSeconds(0.2));

        Assert.IsFalse(scene.Flow.BeginSessionEnd(), "l'arrêt de Windows aussi convertit le départ");
        Assert.IsFalse(scene.Flow.IsDeparting);
        scene.Flow.ShowRefused();
        scene.Pass(TimeSpan.Zero);
        scene.Flow.Answer(DialogChoice.Primary);
        scene.Pass(TimeSpan.FromSeconds(5));

        Assert.AreSame(shown, scene.Shell.Current);
        Assert.AreEqual(0, scene.Closes);
    }

    /// <summary>Critère 38 : un verrouillage, message ouvert, arrête le départ : on reste sur la fiche.</summary>
    [STATestMethod]
    public void A_lock_while_the_message_is_open_stops_the_departure()
    {
        using var scene = new ClosingFlowTests.Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused));
        var shown = scene.Shell.Current;
        scene.Shell.GoTo(Notebook(scene));
        scene.Pass(TimeSpan.Zero);
        Assert.IsTrue(scene.Flow.IsDialogOpen);

        scene.Flow.Abandon();

        Assert.AreSame(shown, scene.Shell.Current);
        Assert.IsFalse(scene.Flow.IsBusy || scene.Flow.IsDialogOpen || scene.Shell.IsLeaving);
        Assert.IsFalse(scene.Flow.EndedByLock, "un départ n'est pas une fermeture");
    }

    /// <summary>
    /// Critère 40 (L1) : la croix, « Fermer sans enregistrer » sur la fiche, puis « Revenir à la définition » : la fiche suit la
    /// règle du départ, sans nouvelle attente de cinq secondes, et « Continuer sans enregistrer » ouvre la définition, le clavier
    /// dedans.
    /// </summary>
    [STATestMethod]
    public void Coming_back_to_another_view_after_a_closing_leaves_the_sheet_by_the_rule()
    {
        using var scene = new ClosingFlowTests.Scene(drafts: true);
        var held = new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held);
        var incomplete = new Unsaved(UnsavedKind.Definition, "Aire", UnsavedCause.Incomplete);
        scene.Page.Left.Add(held);
        scene.Draft.Left.Add(incomplete);
        var definitions = scene.Shell.AllNavigation.First(item => ReferenceEquals(item.Page, scene.Draft));

        Assert.IsFalse(scene.Flow.Request());
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual(ClosingText.Of(held), Shown(scene), "la fiche affichée d'abord, avec les textes de la fermeture");
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual("Cette définition n'est pas finie", scene.Flow.DialogTitle);
        scene.Flow.Answer(DialogChoice.Primary);
        scene.Pass(TimeSpan.Zero);

        Assert.IsTrue(scene.Flow.IsDeparting, "aller aux définitions quitte la fiche, par la règle du départ");
        Assert.IsTrue(scene.Flow.IsDialogOpen, "sans nouvelle attente de cinq secondes");
        StringAssert.Contains(scene.Flow.DialogMessage, $"ouvrira « {Named(definitions.Label)} »", StringComparison.Ordinal);
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);

        Assert.AreSame(definitions, scene.Shell.Current);
        CollectionAssert.Contains(scene.Draft.ReturnedTo, incomplete, "le clavier dans la définition");
    }

    /// <summary>Critère 42 : rouvrir la page affichée pendant l'attente arrête le départ, sans message ni rechargement.</summary>
    [STATestMethod]
    public void Asking_for_the_page_shown_again_stays_on_it()
    {
        using var scene = new ClosingFlowTests.Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        var shown = scene.Shell.Current;
        scene.Shell.GoTo(Notebook(scene));
        var arrived = 0;

        scene.Shell.GoTo(shown, () => arrived++);

        Assert.AreEqual(1, arrived);
        Assert.IsFalse(scene.Flow.IsBusy);
        scene.Pass(TimeSpan.FromSeconds(6));
        Assert.AreSame(shown, scene.Shell.Current);
        Assert.IsEmpty(scene.Seen);
    }

    /// <summary>Critère 43 : la destination disparaît avant l'enregistrement (un module désactivé) : on reste sur la page.</summary>
    [STATestMethod]
    public void A_destination_gone_before_the_save_leaves_us_on_the_page()
    {
        using var scene = new ClosingFlowTests.Scene();
        var module = CorePages.FromModule(new NavigationEntry("citations", "Citations", 60)) with { Page = new object() };
        scene.Shell.SetModuleEntries([module]);
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        var shown = scene.Shell.Current;

        scene.Shell.GoTo(module);
        scene.Shell.SetModuleEntries([]);
        scene.Page.Left.Clear();
        scene.Pass(LeavingFlow.HeldPatience);

        Assert.AreSame(shown, scene.Shell.Current);
        Assert.IsFalse(scene.Flow.IsBusy);
    }

    /// <summary>Critère 28 : la séance, « Suivant », quitte la fiche par la même règle, sans destination nommée.</summary>
    [STATestMethod]
    public void The_next_item_of_a_session_leaves_the_sheet_by_the_same_rule()
    {
        using var scene = new ClosingFlowTests.Scene();
        var shell = scene.Shell;
        var item = new ClosingFlowTests.FakeView();
        var pages = 0;
        var session = new StudySession("coffre", new DateOnly(2026, 12, 19), [new SessionItem(ItemKind.Sheet, "a", "a"), new SessionItem(ItemKind.Sheet, "b", "b")], 0, 0, 0, 0, TimeSpan.Zero, true);
        var study = new StudySessionViewModel(session, new MemorySessions(), TimeProvider.System, (_, _) => { pages++; return item; }, () => { }, () => { }, arrive => shell.Depart(arrive));
        study.Begin();
        shell.GoTo(new NavigationItem("seance", "Séance", Icons.Calendar, int.MaxValue, study));
        item.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));

        study.NextCommand.Execute(null);
        scene.Pass(LeavingFlow.HeldPatience);

        Assert.AreEqual(1, pages, "l'élément reste tant qu'il n'est pas enregistré");
        StringAssert.Contains(scene.Flow.DialogMessage, "et quittera la fiche dès que ce sera fait.", StringComparison.Ordinal);
        item.Left.Clear();
        scene.Pass(LeavingFlow.RetryGap);
        Assert.AreEqual(2, pages);
        Assert.AreEqual(1, study.Session.Position);
    }

    /// <summary>Sans fermeture donnée à la coquille, quitter une page part tout de suite.</summary>
    [STATestMethod]
    public void Without_a_flow_leaving_is_immediate()
    {
        var test = new TestShell();
        var page = new ClosingFlowTests.FakeView();
        page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        test.Shell.GoTo(new NavigationItem("fiche", Ospf, Icons.Document, int.MaxValue, page));
        var notebook = test.Shell.MainNavigation[1];

        test.Shell.GoTo(notebook);

        Assert.AreSame(notebook, test.Shell.Current);
        Assert.AreEqual(0, page.Leaves);
    }

    /// <summary>B1 : la fermeture qui a pris la place d'un départ, puis « Revenir » : le menu revient sur la vue affichée.</summary>
    [STATestMethod]
    public void Coming_back_from_a_closing_that_replaced_a_departure_puts_the_menu_back()
    {
        using var scene = new ClosingFlowTests.Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        scene.Shell.SelectedMain = Notebook(scene);
        scene.Pass(TimeSpan.FromSeconds(0.2));

        Assert.IsFalse(scene.Flow.Request());
        scene.Pass(LeavingFlow.HeldPatience);
        scene.Flow.Answer(DialogChoice.Primary);
        scene.Pass(TimeSpan.Zero);

        Assert.IsNull(scene.Shell.SelectedMain, "la sélection revient à la fiche affichée, hors du menu");
    }

    /// <summary>
    /// B2 (L1) : le départ pressé qui suit « Revenir » attend tout de même son premier essai : la fiche qui s'enregistre en
    /// 100 ms fait arriver sans message.
    /// </summary>
    [STATestMethod]
    public void A_hurried_departure_still_waits_for_its_first_attempt()
    {
        using var scene = new ClosingFlowTests.Scene(drafts: true);
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Definition, "Aire", UnsavedCause.Incomplete));
        var definitions = scene.Shell.AllNavigation.First(item => ReferenceEquals(item.Page, scene.Draft));
        Assert.IsFalse(scene.Flow.Request());
        scene.Pass(TimeSpan.Zero);
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        scene.Page.Left.Clear();
        scene.Page.Hang = new TaskCompletionSource<bool>();

        scene.Flow.Answer(DialogChoice.Primary);
        scene.Pass(TimeSpan.FromSeconds(0.1));
        Assert.IsFalse(scene.Flow.IsDialogOpen, "pas de message sur l'état d'avant");
        scene.Page.Hang.SetResult(true);
        scene.Pass(TimeSpan.Zero);

        Assert.AreSame(definitions, scene.Shell.Current);
        Assert.IsFalse(scene.Flow.IsDialogOpen);
    }

    /// <summary>B3 : un clic dans le menu pendant un verrouillage ne change pas de vue, et la sélection revient à la vue affichée.</summary>
    [STATestMethod]
    public void A_menu_click_during_a_lock_keeps_the_selection_on_the_view_shown()
    {
        using var scene = new ClosingFlowTests.Scene();
        var locking = new TaskCompletionSource<bool>();
        var flow = new LeavingFlow(scene.Shell, time: scene.Time) { Locking = () => locking.Task };
        scene.Shell.Leaving = flow;
        var shown = scene.Shell.Current;

        scene.Shell.SelectedMain = Notebook(scene);

        Assert.AreSame(shown, scene.Shell.Current);
        Assert.IsNull(scene.Shell.SelectedMain);
        locking.SetResult(false);
    }

    /// <summary>B4 : message ouvert, Ctrl+1 à 9 ne change pas la destination ; un fichier reçu, si (K1).</summary>
    [STATestMethod]
    public void With_the_message_open_ctrl_digits_do_not_change_the_destination()
    {
        using var scene = new ClosingFlowTests.Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        var notebook = Notebook(scene);
        scene.Shell.GoTo(notebook);
        scene.Pass(LeavingFlow.HeldPatience);
        Assert.IsTrue(scene.Flow.IsDialogOpen);
        var said = scene.Flow.DialogMessage;

        scene.Shell.NavigateToPositionCommand.Execute("1");
        Assert.AreEqual(said, scene.Flow.DialogMessage, "Ctrl+1 ne change pas la destination");

        scene.Shell.GoTo(new NavigationItem(CorePages.Outside, "cours.md", Icons.Document, int.MaxValue, new object()));
        Assert.AreNotEqual(said, scene.Flow.DialogMessage, "un fichier reçu devient la destination (K1)");
        scene.Page.Left.Clear();
        scene.Pass(LeavingFlow.RetryGap);
        Assert.AreEqual(CorePages.Outside, scene.Shell.Current.Id, "le fichier reçu l'a emporté");
    }

    /// <summary>
    /// B6 : un arrêt de Windows accepté (tout enregistré) puis annulé : la session continue, et le voile s'en va, pour une
    /// fermeture comme pour un départ devenu fermeture.
    /// </summary>
    [STATestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void A_shutdown_accepted_then_cancelled_lifts_the_veil(bool departing)
    {
        using var scene = new ClosingFlowTests.Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        if (departing)
        {
            scene.Shell.GoTo(Notebook(scene));
        }
        else
        {
            Assert.IsFalse(scene.Flow.Request());
        }
        scene.Pass(LeavingFlow.PillDelay);
        Assert.IsTrue(scene.Shell.IsLeaving);

        Assert.IsFalse(scene.Flow.BeginSessionEnd());
        scene.Page.Left.Clear();
        scene.Pass(LeavingFlow.HeldPause);
        Assert.IsTrue(scene.Flow.MayClose, "tout est enregistré : Windows peut continuer");
        scene.Flow.SessionGoesOn();

        Assert.IsFalse(scene.Shell.IsLeaving || scene.Flow.IsWaiting || scene.Flow.IsPageHidden, "la session continue : plus de voile");
    }

    /// <summary>B7 (critère 42) : rouvrir par la recherche la fiche déjà affichée y reste, sans page neuve ni rechargement.</summary>
    [STATestMethod]
    public void Opening_again_the_sheet_shown_stays_on_it()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault("# Mitose\n\nUn paragraphe.\n", passage: false);
        var test = new TestShell();
        var navigation = new ReviewNavigation(vault.App.Sheets, vault.App.Annotations, vault.App.Reviews, vault.App.Reminders, vault.App.Vaults, new MemorySessions(), vault.Time, new RecordingLinks(), vault.App.Editing, FakeEnvironment.Markdown());
        navigation.Attach(test.Shell);
        test.Shell.ShowWorkspace();
        test.Shell.Leaving = new LeavingFlow(test.Shell);
        navigation.OpenSheet(vault.SheetId);
        var shown = test.Shell.Current;
        Assert.IsInstanceOfType<SheetPageViewModel>(shown.Page);

        navigation.OpenSheetAsChosen(vault.SheetId);
        navigation.OpenSheet(vault.SheetId);

        Assert.AreSame(shown, test.Shell.Current, "la même page, sans rechargement");
        navigation.OpenPassageInSheet(vault.SheetId, "p");
        Assert.AreNotSame(shown, test.Shell.Current, "sur un passage : une page neuve");
    }

    /// <summary>Le nom que le message donne à une destination : celui du menu, le titre d'une fiche lue, rien pour une page encore vide.</summary>
    [TestMethod]
    public void A_destination_is_named_only_when_known_without_reading_the_vault()
    {
        Assert.AreEqual("Carnet", ShellViewModel.NameOf(new NavigationItem(CorePages.Sheets, "Carnet", Icons.Document, 20, new object())));
        Assert.IsNull(ShellViewModel.NameOf(new NavigationItem(CorePages.Sheet, "Fiche", Icons.Document, int.MaxValue, new object())));
        Assert.IsNull(ShellViewModel.NameOf(new NavigationItem("seance", "Séance", Icons.Calendar, int.MaxValue, new object())));
    }
}
