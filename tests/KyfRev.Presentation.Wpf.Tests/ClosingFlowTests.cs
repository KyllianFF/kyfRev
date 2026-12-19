using KyfRev.Application.Model;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 60, lot 1 : fermer kyfRev sans perdre de texte. Le déroulé de la fermeture, critère par critère, sur des vues simulées et
/// une horloge qui n'avance qu'à la demande : rien n'attend pour de vrai. Les noms sont inventés.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ClosingFlowTests
{
    private const string Ospf = "Routage OSPF";

    private static string Named(string name) => ClosingText.Isolated(name);

    [STATestMethod]
    public void Nothing_to_save_closes_at_once_without_pill_or_message()
    {
        using var scene = new Scene();

        Assert.IsTrue(scene.Flow.Request(), "tout est enregistré : la fenêtre se ferme sans être retenue");

        Assert.IsTrue(scene.Flow.MayClose);
        Assert.IsFalse(scene.Flow.IsBusy);
        Assert.IsTrue(scene.Flow.Ended.IsCompletedSuccessfully && scene.Flow.Ended.Result);
        Assert.AreEqual(0, scene.Closes, "elle se ferme d'elle-même, sans qu'on la referme");
        scene.Pass(TimeSpan.FromSeconds(1));
        Assert.IsFalse(scene.Shell.IsClosing);
        Assert.IsEmpty(scene.Seen);
    }

    [STATestMethod]
    public void A_save_that_answers_within_half_a_second_closes_without_pill()
    {
        using var scene = new Scene();
        scene.Page.Hang = new TaskCompletionSource<bool>();

        Assert.IsFalse(scene.Flow.Request());
        scene.Pass(TimeSpan.FromSeconds(0.4));
        scene.Page.Hang.SetResult(true);
        scene.Pass(TimeSpan.Zero);

        Assert.AreEqual(1, scene.Closes);
        Assert.IsFalse(scene.Shell.IsClosing, "ni pastille, ni voile");
        CollectionAssert.DoesNotContain(scene.Seen, nameof(ClosingFlow.IsWaiting));
        CollectionAssert.DoesNotContain(scene.Seen, nameof(ClosingFlow.IsDialogOpen));
    }

    [STATestMethod]
    public void A_sheet_held_three_seconds_closes_by_itself_once_freed()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));

        Assert.IsFalse(scene.Flow.Request());
        scene.Pass(TimeSpan.FromSeconds(0.4));
        Assert.IsFalse(scene.Flow.IsWaiting, "pas avant une demi-seconde");
        scene.Pass(TimeSpan.FromSeconds(0.1));
        Assert.IsTrue(scene.Shell.IsClosing, "la saisie s'arrête");
        Assert.IsTrue(scene.Flow.IsWaiting, "la pastille paraît");
        scene.Pass(TimeSpan.FromSeconds(2.5));
        Assert.IsGreaterThanOrEqualTo(5, scene.Page.Leaves, "kyfRev réessaie, sans attendre le message");
        Assert.IsFalse(scene.Flow.IsDialogOpen);

        scene.Page.Left.Clear();
        scene.Pass(TimeSpan.FromSeconds(0.5));

        Assert.AreEqual(1, scene.Closes, "libérée, la fiche s'enregistre et la fenêtre se ferme seule");
        Assert.IsTrue(scene.Flow.Ended.Result);
        CollectionAssert.DoesNotContain(scene.Seen, nameof(ClosingFlow.IsDialogOpen), "aucun message");
    }

    [STATestMethod]
    public void A_sheet_held_long_shows_the_message_at_five_seconds_tries_every_two_and_closes_when_freed()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));

        scene.Flow.Request();
        scene.Pass(TimeSpan.FromSeconds(4.9));
        Assert.IsFalse(scene.Flow.IsDialogOpen);
        scene.Pass(TimeSpan.FromSeconds(0.1));

        Assert.IsTrue(scene.Flow.IsDialogOpen, "à cinq secondes au plus");
        Assert.IsFalse(scene.Flow.IsWaiting, "la pastille s'efface sous le message");
        Assert.AreEqual(
            ("Votre texte n'est pas enregistré", $"Un autre programme utilise la fiche « {Named(Ospf)} », peut-être la synchronisation ou l'antivirus. kyfRev réessaie, et se fermera dès que ce sera fait.", "Revenir à la fiche", "Fermer sans enregistrer"),
            (scene.Flow.DialogTitle, scene.Flow.DialogMessage, scene.Flow.DialogReturn, scene.Flow.DialogClose));
        var leaves = scene.Page.Leaves;
        scene.Pass(TimeSpan.FromSeconds(2));
        Assert.AreEqual(leaves + 1, scene.Page.Leaves, "un essai toutes les deux secondes");
        scene.Pass(TimeSpan.FromSeconds(2));
        Assert.AreEqual(leaves + 2, scene.Page.Leaves);
        Assert.AreEqual(0, scene.Closes, "le texte est intact, kyfRev reste ouvert");

        scene.Page.Left.Clear();
        scene.Pass(TimeSpan.FromSeconds(2));

        Assert.AreEqual(1, scene.Closes);
        Assert.IsFalse(scene.Flow.IsDialogOpen);
    }

    [STATestMethod]
    [DataRow(UnsavedCause.DiskFull, UnsavedKind.Sheet, "Il n'y a plus de place sur le disque du coffre. Libérez-en : kyfRev enregistrera « {0} », puis se fermera.")]
    [DataRow(UnsavedCause.Unreachable, UnsavedKind.Sheet, "Le dossier du coffre est introuvable. S'il est sur un disque débranché, rebranchez-le : kyfRev enregistrera « {0} », puis se fermera.")]
    [DataRow(UnsavedCause.DiskFull, UnsavedKind.OutsideFile, "Il n'y a plus de place sur le disque de ce fichier. Libérez-en : kyfRev enregistrera « {0} », puis se fermera.")]
    [DataRow(UnsavedCause.Unreachable, UnsavedKind.OutsideFile, "Le dossier de ce fichier est introuvable. S'il est sur un disque débranché, rebranchez-le : kyfRev enregistrera « {0} », puis se fermera.")]
    public void A_full_disk_or_a_lost_folder_is_said_at_once_and_tried_again(UnsavedCause cause, UnsavedKind kind, string text)
    {
        using var scene = new Scene();
        scene.Page.Left.Add(new Unsaved(kind, Ospf, cause));

        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);

        Assert.IsTrue(scene.Flow.IsDialogOpen, "sans attente");
        Assert.AreEqual(string.Format(System.Globalization.CultureInfo.InvariantCulture, text, Named(Ospf)), scene.Flow.DialogMessage);
        Assert.IsTrue(scene.Shell.IsClosing, "la saisie est arrêtée sous le message");
        scene.Pass(TimeSpan.FromSeconds(2));
        Assert.AreEqual(2, scene.Page.Leaves, "kyfRev réessaie : la place libérée, il enregistre et se ferme");
        scene.Page.Left.Clear();
        scene.Pass(TimeSpan.FromSeconds(2));
        Assert.AreEqual(1, scene.Closes);
    }

    [STATestMethod]
    [DataRow(UnsavedKind.Sheet, UnsavedCause.Silent)]
    [DataRow(UnsavedKind.Definition, UnsavedCause.Incomplete)]
    [DataRow(UnsavedKind.Sheet, UnsavedCause.Refused)]
    [DataRow(UnsavedKind.Schema, UnsavedCause.Conflict)]
    public void What_needs_a_choice_is_shown_at_once_and_waits_for_it(UnsavedKind kind, UnsavedCause cause)
    {
        using var scene = new Scene();
        scene.Page.Left.Add(new Unsaved(kind, Ospf, cause));

        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);
        Assert.IsTrue(scene.Flow.IsDialogOpen);
        scene.Pass(TimeSpan.FromSeconds(10));

        Assert.AreEqual(1, scene.Page.Leaves, "aucun nouvel essai : kyfRev attend le choix");
        Assert.AreEqual(0, scene.Closes);
    }

    [STATestMethod]
    public void A_sheet_in_conflict_closes_once_my_version_is_in_its_history()
    {
        using var scene = new Scene();
        var conflict = new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Conflict);
        scene.Page.Left.Add(conflict);

        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual(
            ($"Deux versions de « {Named(Ospf)} »", "Cette fiche a été modifiée hors de kyfRev. Choisissez la version à garder, ou fermez : la vôtre ira dans l'historique.", "Choisir la version", "Fermer"),
            (scene.Flow.DialogTitle, scene.Flow.DialogMessage, scene.Flow.DialogReturn, scene.Flow.DialogClose));

        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);

        CollectionAssert.AreEqual(new[] { conflict }, scene.Page.LetGo, "ma version va dans l'historique");
        Assert.AreEqual(1, scene.Closes);
    }

    [STATestMethod]
    public void A_conflict_whose_version_cannot_go_to_the_history_keeps_kyfRev_open_and_says_why()
    {
        using var scene = new Scene();
        var conflict = new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Conflict);
        scene.Page.Left.Add(conflict);
        scene.Page.Refuse = item => new Unsaved(item.Kind, item.Name, UnsavedCause.Held);

        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);

        Assert.AreEqual(0, scene.Closes, "impossible : kyfRev reste ouvert");
        Assert.IsTrue(scene.Flow.IsDialogOpen);
        Assert.AreEqual($"Un autre programme utilise la fiche « {Named(Ospf)} », peut-être la synchronisation ou l'antivirus. kyfRev réessaie, et se fermera dès que ce sera fait.", scene.Flow.DialogMessage);

        // Libérée, la fiche prend ma version dans son historique : kyfRev se ferme.
        scene.Page.Refuse = null;
        scene.Pass(TimeSpan.FromSeconds(2));
        Assert.HasCount(2, scene.Page.LetGo);
        Assert.AreEqual(1, scene.Closes);
    }

    [STATestMethod]
    public void A_refusal_to_keep_my_version_is_said_and_fermer_then_closes_without_trying_again()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Conflict));
        scene.Page.Refuse = item => new Unsaved(item.Kind, item.Name, UnsavedCause.Refused, "Ce coffre est ouvert en lecture seule.");

        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.FromSeconds(10));

        Assert.AreEqual($"« {Named(Ospf)} » n'a pas pu être enregistrée. Ce coffre est ouvert en lecture seule.", scene.Flow.DialogMessage);
        Assert.HasCount(1, scene.Page.LetGo, "un refus qui ne passera pas seul n'est pas réessayé");
        Assert.AreEqual(0, scene.Closes);

        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.HasCount(1, scene.Page.LetGo);
        Assert.AreEqual(1, scene.Closes, "« Fermer sans enregistrer » ferme toujours");
    }

    [STATestMethod]
    [DataRow(DialogChoice.None, DisplayName = "Échap")]
    [DataRow(DialogChoice.Primary, DisplayName = "Entrée, ou « Revenir »")]
    public void Return_keeps_kyfRev_open_and_brings_back_to_the_element_even_from_another_view(DialogChoice choice)
    {
        using var scene = new Scene(drafts: true);
        var draft = new Unsaved(UnsavedKind.Definition, "Aire OSPF", UnsavedCause.Incomplete);
        scene.Draft.Left.Add(draft);
        scene.Shell.Navigate(scene.Shell.MainNavigation[0]);
        var kept = 0;
        scene.Flow.Kept += (_, _) => kept++;

        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual(("Cette définition n'est pas finie", "Il manque le terme ou l'explication.", "Revenir à la définition", "Fermer sans la garder"), (scene.Flow.DialogTitle, scene.Flow.DialogMessage, scene.Flow.DialogReturn, scene.Flow.DialogClose));
        scene.Flow.Answer(choice);
        scene.Pass(TimeSpan.Zero);

        Assert.AreSame(scene.Draft, scene.Shell.Current.Page, "la vue de l'élément, même quittée");
        CollectionAssert.AreEqual(new[] { draft }, scene.Draft.ReturnedTo, "le clavier y revient");
        Assert.AreEqual(1, kept);
        Assert.IsFalse(scene.Flow.IsBusy || scene.Shell.IsClosing || scene.Flow.IsDialogOpen);
        Assert.IsFalse(scene.Flow.Ended.Result, "kyfRev reste ouvert");
        Assert.IsFalse(scene.Flow.MayClose);
        Assert.AreEqual(0, scene.Closes);

        // Plus rien ne tourne pour cette fermeture-là ; une nouvelle repart de zéro.
        scene.Pass(TimeSpan.FromSeconds(10));
        Assert.AreEqual(0, scene.Closes);
        Assert.IsFalse(scene.Flow.Request());
    }

    [STATestMethod]
    public void A_choice_comes_first_one_at_a_time_then_what_waits_is_counted()
    {
        using var scene = new Scene(drafts: true);
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Comment, Ospf, UnsavedCause.Held));
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, "Les VLAN", UnsavedCause.Held));
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Definition, "Aire OSPF", UnsavedCause.Conflict));

        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual(($"Deux versions de la définition « {Named("Aire OSPF")} »", "Cette définition a été modifiée hors de kyfRev. Choisissez la version à garder avant de fermer.", "Revenir à la définition", "Fermer sans ma version"),
            (scene.Flow.DialogTitle, scene.Flow.DialogMessage, scene.Flow.DialogReturn, scene.Flow.DialogClose), "d'abord ce qui demande un choix");

        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);

        Assert.AreEqual(0, scene.Closes);
        Assert.AreEqual(("3 éléments ne sont pas enregistrés", $"« {Named(Ospf)} » et 2 autres attendent encore. kyfRev réessaie, et se fermera dès que ce sera fait.", "Revenir à la fiche", "Fermer sans enregistrer"),
            (scene.Flow.DialogTitle, scene.Flow.DialogMessage, scene.Flow.DialogReturn, scene.Flow.DialogClose));

        // Un seul se libère : le message compte ce qui reste.
        scene.Draft.Left.RemoveAt(2);
        scene.Pass(TimeSpan.FromSeconds(2));
        Assert.AreEqual($"« {Named(Ospf)} » et un autre élément attendent encore. kyfRev réessaie, et se fermera dès que ce sera fait.", scene.Flow.DialogMessage);

        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual(1, scene.Closes, "« Fermer sans enregistrer » laisse tout ce qui attend");
    }

    [STATestMethod]
    public void A_second_request_while_waiting_does_nothing_and_a_file_received_is_forgotten_if_the_page_still_has_something()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        var opened = 0;
        Assert.IsFalse(scene.Flow.Defer(() => opened++), "rien n'attend : le fichier s'ouvre tout de suite");

        scene.Flow.Request();
        scene.Pass(TimeSpan.FromSeconds(1));
        var leaves = scene.Page.Leaves;
        Assert.IsFalse(scene.Flow.Request(), "un second clic sur la croix ne fait rien");
        Assert.AreEqual(leaves, scene.Page.Leaves);
        Assert.IsTrue(scene.Flow.Defer(() => opened++));
        scene.Pass(TimeSpan.FromSeconds(4));
        Assert.IsTrue(scene.Flow.IsDialogOpen);
        Assert.AreEqual(0, opened, "le fichier attend « Revenir »");

        scene.Flow.Answer(DialogChoice.None);
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual(0, opened, "la fiche a encore son texte : l'ouvrir la ferait quitter, il est oublié");
        Assert.IsFalse(scene.Flow.Defer(() => opened++), "plus rien n'attend");
        Assert.AreEqual(0, opened, "Defer ne lance rien lui-même");

        // La fiche s'enregistre pendant que le message attend : au retour, rien ne la retient, et le fichier s'ouvre.
        scene.Flow.Request();
        scene.Pass(TimeSpan.FromSeconds(5));
        Assert.IsTrue(scene.Flow.Defer(() => opened++));
        scene.Page.Left.Clear();
        scene.Flow.Answer(DialogChoice.None);
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual(1, opened);
    }

    [STATestMethod]
    public void At_five_seconds_a_save_stuck_behind_another_operation_on_the_vault_says_so_and_closes_after_it()
    {
        using var scene = new Scene();
        scene.Page.Hang = new TaskCompletionSource<bool>();
        scene.VaultBusy = true;

        scene.Flow.Request();
        scene.Pass(TimeSpan.FromSeconds(5));

        Assert.IsTrue(scene.Flow.IsDialogOpen, "le message vient à cinq secondes, même si l'essai dure");
        Assert.AreEqual(("Votre texte n'est pas encore enregistré", "kyfRev termine une autre opération sur le coffre, et se fermera ensuite.", "Revenir à la fiche"), (scene.Flow.DialogTitle, scene.Flow.DialogMessage, scene.Flow.DialogReturn));
        scene.Pass(TimeSpan.FromSeconds(6));
        Assert.AreEqual(1, scene.Page.Leaves, "un seul essai à la fois");

        scene.VaultBusy = false;
        scene.Page.Hang.SetResult(true);
        scene.Pass(TimeSpan.FromSeconds(2));
        Assert.AreEqual(1, scene.Closes, "l'opération finie, le texte s'enregistre et kyfRev se ferme");
    }

    [STATestMethod]
    public void At_five_seconds_a_save_that_does_not_come_back_without_reason_is_a_refusal()
    {
        using var scene = new Scene();
        scene.Page.Hang = new TaskCompletionSource<bool>();

        scene.Flow.Request();
        scene.Pass(TimeSpan.FromSeconds(5));

        Assert.AreEqual(("Votre texte n'est pas enregistré", "La fiche n'a pas pu être enregistrée."), (scene.Flow.DialogTitle, scene.Flow.DialogMessage));
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual(1, scene.Closes, "« Fermer » reste toujours possible");
    }

    [STATestMethod]
    public void When_windows_asks_the_attempt_waits_three_seconds_at_most_and_the_message_opens_only_after_the_answer()
    {
        using var scene = new Scene();
        scene.Page.Hang = new TaskCompletionSource<bool>();
        System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () => scene.Time.Advance(TimeSpan.FromSeconds(2.9)));
        System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, () => scene.Time.Advance(TimeSpan.FromSeconds(0.1)));

        Assert.IsFalse(scene.Flow.SaveBeforeSessionEnds(), "l'essai ne revient pas en trois secondes");

        Assert.AreEqual(TimeSpan.FromSeconds(3), scene.Time.Now - Scene.Start);
        Assert.IsTrue(scene.Flow.IsBusy && scene.Flow.AnswersWindows, "la fermeture reste en cours : Windows est retenu");
        Assert.IsFalse(scene.Flow.MayClose || scene.Flow.IsDialogOpen, "rien ne s'ouvre pendant la question");
        Assert.AreEqual(1, scene.Page.Leaves);

        // La réponse rendue : le message s'ouvre sur ce que l'on sait.
        scene.Flow.ShowRefused();
        scene.Pass(TimeSpan.Zero);
        Assert.IsTrue(scene.Flow.IsDialogOpen);
        Assert.IsFalse(scene.Flow.AnswersWindows);
        Assert.AreEqual("La fiche n'a pas pu être enregistrée.", scene.Flow.DialogMessage);

        using var saved = new Scene();
        saved.Page.Hang = new TaskCompletionSource<bool>();
        System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () => saved.Page.Hang.SetResult(true));
        Assert.IsTrue(saved.Flow.SaveBeforeSessionEnds(), "enregistré à temps");
        Assert.AreEqual(Scene.Start, saved.Time.Now);
        Assert.IsTrue(saved.Flow.MayClose);
        Assert.AreEqual(0, saved.Closes, "Windows ferme la fenêtre lui-même");
    }

    [STATestMethod]
    public void A_sheet_held_then_freed_within_three_seconds_lets_windows_end_the_session()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        // L'autre programme rend la fiche au bout d'une seconde : l'essai suivant, une demi-seconde après le premier, passe.
        System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () =>
        {
            scene.Page.Left.Clear();
            scene.Time.Advance(TimeSpan.FromSeconds(1));
        });

        Assert.IsTrue(scene.Flow.SaveBeforeSessionEnds());

        Assert.AreEqual(2, scene.Page.Leaves);
        Assert.IsLessThan(TimeSpan.FromSeconds(3), scene.Time.Now - Scene.Start);
        Assert.IsFalse(scene.Flow.IsDialogOpen);
    }

    [STATestMethod]
    public void While_windows_waits_for_the_answer_nothing_opens_and_the_window_does_not_close_by_itself()
    {
        // Ce qui demande un choix : rien ne passera seul, la question n'attend pas ; le message s'ouvrira après la réponse.
        using (var scene = new Scene())
        {
            scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Conflict));
            Assert.IsFalse(scene.Flow.SaveBeforeSessionEnds());
            Assert.AreEqual(Scene.Start, scene.Time.Now);
            Assert.IsFalse(scene.Flow.IsDialogOpen);
            scene.Flow.ShowRefused();
            scene.Pass(TimeSpan.Zero);
            Assert.AreEqual("Choisir la version", scene.Flow.DialogReturn);

            // Le message déjà ouvert : un essai de plus, qui le laisse tel quel.
            Assert.IsFalse(scene.Flow.SaveBeforeSessionEnds());
            Assert.AreEqual(2, scene.Page.Leaves);
            scene.Flow.ShowRefused();
            Assert.IsTrue(scene.Flow.IsDialogOpen);
        }

        // Laissée comme on l'a choisi pendant la question : la session peut se terminer, Windows fermera la fenêtre. Le tour fini
        // sans que la session se termine, cette fermeture-là ne vaut plus.
        using (var scene = new Scene())
        {
            scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Conflict));
            scene.Page.LetGoHang = new TaskCompletionSource<Unsaved?>();
            scene.Flow.Request();
            scene.Pass(TimeSpan.Zero);
            scene.Flow.Answer(DialogChoice.Secondary);
            scene.Pass(TimeSpan.Zero);
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () => scene.Page.LetGoHang.SetResult(null));
            Assert.IsTrue(scene.Flow.SaveBeforeSessionEnds());
            Assert.AreEqual(0, scene.Closes);
            scene.Flow.SessionGoesOn();
            Assert.IsFalse(scene.Flow.MayClose || scene.Flow.AnswersWindows);
        }

        // Enregistré après une réponse négative, avant l'ouverture du message : la fenêtre se ferme à sa place.
        using (var scene = new Scene())
        {
            scene.Page.Hang = new TaskCompletionSource<bool>();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () => scene.Time.Advance(TimeSpan.FromSeconds(3)));
            Assert.IsFalse(scene.Flow.SaveBeforeSessionEnds());
            scene.Page.Hang.SetResult(true);
            scene.Pass(TimeSpan.Zero);
            Assert.AreEqual(0, scene.Closes, "Windows attend encore la réponse");
            scene.Flow.ShowRefused();
            Assert.AreEqual(1, scene.Closes);
            Assert.IsFalse(scene.Flow.IsDialogOpen);
        }

        // Revenu pendant la question : rien ne s'ouvre après.
        using (var scene = new Scene())
        {
            scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused));
            scene.Flow.Request();
            scene.Pass(TimeSpan.Zero);
            scene.Flow.Answer(DialogChoice.None);
            scene.Pass(TimeSpan.Zero);
            scene.Flow.ShowRefused();
            Assert.IsFalse(scene.Flow.IsDialogOpen || scene.Flow.IsBusy);
            Assert.AreEqual(0, scene.Closes);
        }
    }

    [STATestMethod]
    public void The_page_hides_when_a_web_editor_stays_in_front_of_the_message_and_comes_back_on_return()
    {
        using var scene = new Scene();
        var native = true;
        scene.Flow.ShowsNativeWindow = () => native;
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Silent));

        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);
        Assert.IsTrue(scene.Shell.IsClosing, "les éditeurs se recouvrent de leur image");
        Assert.IsFalse(scene.Flow.IsDialogOpen, "le message attend qu'ils se cachent");
        scene.Pass(TimeSpan.FromSeconds(1));
        Assert.IsFalse(scene.Flow.IsDialogOpen, "le temps de leur image, une seconde");
        scene.Pass(TimeSpan.FromMilliseconds(100));

        Assert.IsTrue(scene.Flow.IsPageHidden, "toujours là : la page se cache");
        Assert.IsTrue(scene.Flow.IsDialogOpen);
        Assert.AreEqual(("L'éditeur ne répond plus", $"kyfRev a enregistré ce qu'il avait reçu de « {Named(Ospf)} ». Les tout derniers mots peuvent manquer : revenez les noter avant de fermer.", "Revenir à la fiche", "Fermer quand même"),
            (scene.Flow.DialogTitle, scene.Flow.DialogMessage, scene.Flow.DialogReturn, scene.Flow.DialogClose));

        scene.Flow.Answer(DialogChoice.None);
        scene.Pass(TimeSpan.Zero);
        Assert.IsFalse(scene.Flow.IsPageHidden);

        // Caché à temps, l'éditeur ne fait pas cacher la page.
        native = true;
        scene.Flow.Request();
        scene.Pass(TimeSpan.FromMilliseconds(100));
        native = false;
        scene.Pass(TimeSpan.FromMilliseconds(100));
        Assert.IsTrue(scene.Flow.IsDialogOpen);
        Assert.IsFalse(scene.Flow.IsPageHidden);
    }

    [STATestMethod]
    public void An_unexpected_error_goes_to_the_log_without_any_name_and_counts_as_a_refusal()
    {
        var reported = new List<string>();
        using var scene = new Scene(report: reported.Add);
        scene.Page.Throws = new InvalidOperationException($"« {Ospf} » : rien ne va");

        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);

        Assert.AreEqual("La fiche n'a pas pu être enregistrée.", scene.Flow.DialogMessage);
        Assert.HasCount(1, reported);
        StringAssert.Contains(reported[0], nameof(InvalidOperationException), StringComparison.Ordinal);
        Assert.IsFalse(reported[0].Contains(Ospf, StringComparison.Ordinal), "ni le titre, ni le message");
        Assert.IsFalse(scene.Flow.DialogMessage.Contains(Ospf, StringComparison.Ordinal), "le message de l'erreur ne s'affiche pas");
    }

    [STATestMethod]
    public void A_refusal_to_let_go_that_throws_is_logged_and_said()
    {
        var reported = new List<string>();
        using var scene = new Scene(report: reported.Add);
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Conflict));
        scene.Page.Refuse = _ => throw new InvalidOperationException(Ospf);

        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);

        Assert.AreEqual($"« {Named(Ospf)} » n'a pas pu être enregistrée.", scene.Flow.DialogMessage);
        Assert.HasCount(1, reported);
        Assert.IsFalse(reported[0].Contains(Ospf, StringComparison.Ordinal));
        Assert.AreEqual(0, scene.Closes);
    }

    [STATestMethod]
    public void While_kyfRev_waits_to_close_no_view_opens_and_the_vault_does_not_lock()
    {
        using var vaults = new TestVaults(AppMode.Development);
        Assert.IsNotNull(vaults.App.Vaults.Create(vaults.PathOf("Coffre")).Vault);
        using var scene = new Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        var locking = new VaultLocking(scene.Shell, vaults.App.Vaults, new FakePicker(), () => { });
        scene.Shell.CanLock = true;
        var palettes = 0;
        scene.Shell.ShowCapturePalette = () => palettes++;

        scene.Flow.Request();
        Assert.IsFalse(Wait(locking.LockAsync()), "dès la demande : ce que le message nommera ne disparaît pas");
        Assert.IsFalse(scene.Shell.IsClosing, "la saisie ne s'arrête qu'au bout d'une demi-seconde");
        Assert.IsFalse(scene.Shell.OpenCapture(), "mais la capture, elle, ne s'ouvre plus dès la demande");
        scene.Pass(TimeSpan.FromSeconds(0.5));
        var shown = scene.Shell.Current;
        scene.Shell.Navigate(scene.Shell.MainNavigation[1]);
        scene.Shell.OpenPalette();
        scene.Shell.ShowHelp();
        scene.Shell.ShowGuide();
        var theme = scene.Shell.Appearance.Preference;
        scene.Shell.ToggleThemeCommand.Execute(null);
        scene.Shell.ToggleFocusMode();
        scene.Shell.ToggleFullScreen();
        Assert.IsFalse(scene.Shell.OpenCapture(), "ni la capture");

        // Un clic dans le menu, même montré au survol, ou dans les onglets : la sélection revient à la vue affichée.
        scene.Shell.SelectedMain = scene.Shell.MainNavigation[1];
        Assert.IsNull(scene.Shell.SelectedMain, "la fiche affichée n'est pas dans le menu : rien n'y reste choisi");
        scene.Shell.SelectedSecondary = scene.Shell.SecondaryNavigation[0];
        Assert.IsNull(scene.Shell.SelectedSecondary);
        scene.Shell.SelectedTab = scene.Shell.TabNavigation[0];
        Assert.IsNull(scene.Shell.SelectedTab);

        Assert.AreSame(shown, scene.Shell.Current);
        Assert.IsFalse(scene.Shell.IsPaletteOpen || scene.Shell.IsHelpOpen || scene.Shell.IsFocusMode || scene.Shell.IsFullScreen || scene.Shell.IsCaptureOpen);
        Assert.AreEqual(0, palettes);
        Assert.AreEqual(theme, scene.Shell.Appearance.Preference);
        Assert.IsFalse(Wait(locking.LockAsync()), "pendant l'essai, le verrouillage attend");
        Assert.IsFalse(Wait(locking.CloseForAsync(scene.Page)));
        Assert.IsTrue(scene.Flow.IsBusy);
        Assert.IsNotNull(vaults.App.Vaults.State().Vault, "le coffre reste ouvert");
        scene.Pass(TimeSpan.FromSeconds(10));
        Assert.AreEqual(0, scene.Closes, "la fiche n'est pas quittée : kyfRev attend qu'elle soit écrite");
        Assert.IsFalse(Wait(locking.CloseForAsync(scene.Page)), "une conversion attend, même message ouvert");
        Assert.IsTrue(scene.Flow.IsBusy);

        // Écrite, la fiche laisse kyfRev se fermer.
        scene.Page.Left.Clear();
        scene.Pass(TimeSpan.FromSeconds(2));
        Assert.AreEqual(1, scene.Closes);
    }

    [STATestMethod]
    public void An_answer_outside_an_open_message_does_nothing()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));

        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Flow.Request();
        scene.Pass(TimeSpan.FromSeconds(1));
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);

        Assert.AreEqual(0, scene.Closes, "pas de message ouvert : rien à répondre");
        Assert.IsTrue(scene.Flow.IsBusy);
    }

    [STATestMethod]
    public void A_closing_already_under_way_when_windows_asks_goes_on_without_opening_anything()
    {
        // Un essai qui dure : quand il revient, tout est enregistré, et c'est Windows qui ferme la fenêtre.
        using (var scene = new Scene())
        {
            scene.Page.Hang = new TaskCompletionSource<bool>();
            scene.Flow.Request();
            scene.Pass(TimeSpan.FromSeconds(0.5));
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () => scene.Page.Hang.SetResult(true));
            Assert.IsTrue(scene.Flow.SaveBeforeSessionEnds());
            scene.Pass(TimeSpan.FromSeconds(10));
            Assert.AreEqual(0, scene.Closes, "Windows ferme la fenêtre lui-même");
            Assert.IsFalse(scene.Flow.IsDialogOpen);
        }

        // Le message attendait qu'un éditeur se cache : la page se cache, mais le message n'attend que la réponse à Windows.
        using (var scene = new Scene())
        {
            scene.Flow.ShowsNativeWindow = () => true;
            scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Silent));
            scene.Flow.Request();
            scene.Pass(TimeSpan.FromSeconds(0.1));
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () => scene.Time.Advance(TimeSpan.FromSeconds(1.1)));
            Assert.IsFalse(scene.Flow.SaveBeforeSessionEnds());
            Assert.IsTrue(scene.Flow.IsPageHidden);
            Assert.IsFalse(scene.Flow.IsDialogOpen);
            scene.Flow.ShowRefused();
            scene.Pass(TimeSpan.Zero);
            Assert.IsTrue(scene.Flow.IsDialogOpen);
        }

        // Le message était ouvert, et kyfRev réessayait derrière une autre opération.
        using (var scene = new Scene())
        {
            scene.Page.Hang = new TaskCompletionSource<bool>();
            scene.VaultBusy = true;
            scene.Flow.Request();
            scene.Pass(TimeSpan.FromSeconds(7));
            scene.Flow.Answer(DialogChoice.None);
            scene.Page.Hang.SetResult(true);
            scene.Pass(TimeSpan.FromSeconds(4));
            Assert.AreEqual(0, scene.Closes, "revenu : l'essai qui finit ne ferme plus rien");
            Assert.IsFalse(scene.Flow.IsDialogOpen);
        }
    }

    [STATestMethod]
    public void After_a_return_the_retries_of_the_message_stop()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.DiskFull));
        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);
        scene.Flow.Answer(DialogChoice.None);
        var leaves = scene.Page.Leaves;

        scene.Pass(TimeSpan.FromSeconds(6));

        Assert.AreEqual(leaves, scene.Page.Leaves, "plus d'essai toutes les deux secondes");
    }

    [STATestMethod]
    public void A_conflict_settled_in_the_meantime_is_no_longer_put_aside()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Conflict));
        scene.Page.Refuse = item => new Unsaved(item.Kind, item.Name, UnsavedCause.Held);
        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);

        scene.Page.Left.Clear();
        scene.Pass(TimeSpan.FromSeconds(2));

        Assert.HasCount(1, scene.Page.LetGo, "plus rien à mettre de côté");
        Assert.AreEqual(1, scene.Closes);
    }

    [STATestMethod]
    public void When_windows_asks_my_version_that_could_not_be_put_aside_is_tried_again()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Conflict));
        scene.Page.Refuse = item => new Unsaved(item.Kind, item.Name, UnsavedCause.Held);
        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.HasCount(1, scene.Page.LetGo);

        // L'autre programme a rendu la fiche : la version se range cette fois, et la session peut se terminer.
        scene.Page.Refuse = null;
        Assert.IsTrue(scene.Flow.SaveBeforeSessionEnds());
        Assert.HasCount(2, scene.Page.LetGo);
        Assert.AreEqual(0, scene.Closes, "Windows ferme la fenêtre lui-même");
    }

    [STATestMethod]
    public void A_view_that_says_nothing_is_named_by_what_it_writes()
    {
        using var ui = new UiThread();
        using var vaults = new TestVaults(AppMode.Development);
        using var schemas = new SchemasPageViewModel(new KyfRev.Modules.Schemas.SchemaUseCases(vaults.App.Host), vaults.Picker, new FakeOpener(), FakeEnvironment.WebData);
        var outside = new OutsideFilePageViewModel(vaults.PathOf("absent.md"), new OutsideFileServices(new KyfRev.Application.UseCases.OutsideFileUseCases(new KyfRev.Infrastructure.Vault.Files.OutsideFiles()), FakeEnvironment.Markdown(), new RecordingLinks(), vaults.PathOf("ailleurs")));
        var glossary = new DefinitionsPageViewModel(vaults.App.Annotations, new FakeOpener(), vaults.App.Sheets);

        Assert.AreEqual(UnsavedKind.Schema, ClosingFlow.KindOf(schemas));
        Assert.AreEqual(UnsavedKind.OutsideFile, ClosingFlow.KindOf(outside));
        Assert.AreEqual(UnsavedKind.Definition, ClosingFlow.KindOf(glossary));
        Assert.AreEqual(UnsavedKind.Sheet, ClosingFlow.KindOf(new FakeView()));
    }

    [STATestMethod]
    public void What_stays_on_the_page_shown_comes_first_and_returning_does_not_leave_it()
    {
        using var scene = new Scene(drafts: true);
        var held = new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held);
        scene.Page.Left.Add(held);
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Definition, "Aire", UnsavedCause.Incomplete));

        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);

        Assert.IsTrue(scene.Flow.IsDialogOpen, "une définition inachevée demande un choix : le message vient tout de suite");
        Assert.AreEqual(("Votre texte n'est pas enregistré", "Revenir à la fiche"), (scene.Flow.DialogTitle, scene.Flow.DialogReturn), "la fiche affichée d'abord");
        scene.Flow.Answer(DialogChoice.None);
        scene.Pass(TimeSpan.Zero);

        Assert.AreSame(scene.Page, scene.Shell.Current.Page, "« Revenir à la fiche » ne quitte pas la fiche");
        CollectionAssert.AreEqual(new[] { held }, scene.Page.ReturnedTo);
        Assert.IsEmpty(scene.Draft.ReturnedTo);
    }

    [STATestMethod]
    public void Once_the_page_shown_is_saved_the_next_element_comes_in_the_message()
    {
        using var scene = new Scene(drafts: true);
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Definition, "Aire", UnsavedCause.Incomplete));
        scene.Flow.Request();
        scene.Pass(TimeSpan.FromSeconds(5));
        Assert.AreEqual("Revenir à la fiche", scene.Flow.DialogReturn);

        scene.Page.Left.Clear();
        scene.Pass(TimeSpan.FromSeconds(2));

        Assert.AreEqual(("Cette définition n'est pas finie", "Revenir à la définition", "Fermer sans la garder"), (scene.Flow.DialogTitle, scene.Flow.DialogReturn, scene.Flow.DialogClose));
        Assert.AreEqual(0, scene.Closes);
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual(1, scene.Closes);
    }

    [STATestMethod]
    public void A_sheet_held_while_kyfRev_itself_holds_the_vault_to_write_it_is_still_said_held_at_five_seconds()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        // Chaque essai tient le coffre neuf dixièmes de seconde : c'est kyfRev qui écrit, et la fiche reste tenue.
        scene.Page.Leaving = async () =>
        {
            scene.VaultBusy = true;
            await scene.Time.After(TimeSpan.FromSeconds(0.9));
            scene.VaultBusy = false;
            return false;
        };

        scene.Flow.Request();
        scene.Pass(TimeSpan.FromSeconds(5));

        Assert.IsTrue(scene.Flow.IsDialogOpen);
        Assert.IsTrue(scene.VaultBusy, "l'essai en cours tient le coffre à cet instant");
        Assert.AreEqual(("Votre texte n'est pas enregistré", $"Un autre programme utilise la fiche « {Named(Ospf)} », peut-être la synchronisation ou l'antivirus. kyfRev réessaie, et se fermera dès que ce sera fait."), (scene.Flow.DialogTitle, scene.Flow.DialogMessage));
        Assert.AreEqual(4, scene.Page.Leaves, "aucun essai lancé pour rien à l'échéance");
    }

    [STATestMethod]
    public void A_first_attempt_longer_than_five_seconds_still_names_what_the_other_views_keep()
    {
        using var scene = new Scene(drafts: true);
        scene.Page.Hang = new TaskCompletionSource<bool>();
        scene.VaultBusy = true;
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Definition, "Aire", UnsavedCause.Incomplete));

        scene.Flow.Request();
        scene.Pass(TimeSpan.FromSeconds(5));
        Assert.AreEqual(0, scene.Draft.Leaves, "l'essai n'est pas encore arrivé aux définitions");
        Assert.AreEqual("kyfRev termine une autre opération sur le coffre, et se fermera ensuite.", scene.Flow.DialogMessage);

        // « Fermer sans enregistrer » laisse la fiche, pas la définition qu'il n'a pas nommée : elle vient ensuite.
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual(0, scene.Closes);
        Assert.AreEqual(("Cette définition n'est pas finie", "Fermer sans la garder"), (scene.Flow.DialogTitle, scene.Flow.DialogClose));
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual(1, scene.Closes);
    }

    [STATestMethod]
    public void An_attempt_started_before_a_return_is_not_reused_and_asks_nothing_more()
    {
        using var scene = new Scene(drafts: true);
        var first = new TaskCompletionSource<bool>();
        scene.Page.Hang = first;
        scene.Flow.Request();
        scene.Pass(TimeSpan.FromSeconds(5));
        scene.Flow.Answer(DialogChoice.None);
        scene.Pass(TimeSpan.Zero);

        // Refermé avant la fin de l'essai d'avant : le nouveau attend qu'il finisse, puis demande tout de nouveau.
        Assert.IsFalse(scene.Flow.Request());
        scene.Page.Hang = null;
        first.SetResult(true);
        scene.Pass(TimeSpan.Zero);

        Assert.AreEqual(2, scene.Page.Leaves, "le nouvel essai redemande à la fiche");
        Assert.AreEqual(1, scene.Draft.Leaves, "l'essai d'avant ne demande plus rien aux définitions ; le nouveau, une fois");
        Assert.AreEqual(1, scene.Closes);
    }

    [STATestMethod]
    public void A_list_that_cannot_be_read_is_a_refusal_and_closing_still_closes()
    {
        var reported = new List<string>();
        using var scene = new Scene(drafts: true, report: reported.Add);
        scene.Page.Unreadable = true;
        scene.Page.Finishes = true;
        scene.Draft.Unreadable = true;
        scene.Draft.Finishes = true;

        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);

        Assert.AreEqual("La fiche n'a pas pu être enregistrée.", scene.Flow.DialogMessage, "elle dit avoir fini, mais sa liste ne se lit pas");
        Assert.HasCount(1, reported, "la même erreur, une fois par fermeture");
        Assert.IsFalse(reported[0].Contains(Ospf, StringComparison.Ordinal));
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.IsTrue(scene.Flow.IsDialogOpen, "puis le brouillon, qu'on ne sait pas lire non plus");
        Assert.AreEqual(0, scene.Closes);
        Assert.AreEqual("La fiche n'a pas pu être enregistrée.", scene.Flow.DialogMessage, "une vue simulée se nomme comme une fiche");
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual(1, scene.Closes, "« Fermer » ferme bien");
    }

    [STATestMethod]
    public void Drafts_or_a_vault_that_cannot_be_asked_are_logged_and_the_closing_goes_on()
    {
        var reported = new List<string>();
        using (var scene = new Scene(drafts: true, report: reported.Add))
        {
            scene.DraftsFail = true;
            Assert.IsTrue(scene.Flow.Request(), "la page est enregistrée ; les brouillons ne se listent pas");
            Assert.HasCount(1, reported);
        }

        using (var scene = new Scene(report: reported.Add))
        {
            scene.Page.Hang = new TaskCompletionSource<bool>();
            scene.VaultBusyFails = true;
            scene.Flow.Request();
            scene.Pass(TimeSpan.FromSeconds(5));
            Assert.AreEqual("La fiche n'a pas pu être enregistrée.", scene.Flow.DialogMessage, "sans savoir si le coffre est occupé : un refus");
            Assert.HasCount(2, reported);
        }
    }

    [STATestMethod]
    public void The_same_error_of_several_views_is_logged_once()
    {
        var reported = new List<string>();
        using var scene = new Scene(drafts: true, report: reported.Add);
        scene.Page.Throws = new InvalidOperationException(Ospf);
        scene.Draft.Throws = new InvalidOperationException("Aire");

        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);

        Assert.HasCount(1, reported);
        StringAssert.StartsWith(reported[0], typeof(InvalidOperationException).FullName!, StringComparison.Ordinal);
    }

    [STATestMethod]
    public void An_error_of_the_closing_itself_still_gives_the_message_and_fermer()
    {
        var reported = new List<string>();
        using var scene = new Scene(report: reported.Add);
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.DiskFull));
        var thrown = false;
        scene.Shell.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ShellViewModel.IsClosing) && !thrown)
            {
                thrown = true;
                throw new InvalidOperationException(Ospf);
            }
        };

        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);

        Assert.IsTrue(thrown);
        Assert.IsTrue(scene.Flow.IsDialogOpen, "le message s'ouvre quand même");
        Assert.AreEqual("La fiche n'a pas pu être enregistrée.", scene.Flow.DialogMessage);
        Assert.HasCount(1, reported);
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual("Il n'y a plus de place sur le disque du coffre. Libérez-en : kyfRev enregistrera « " + Named(Ospf) + " », puis se fermera.", scene.Flow.DialogMessage);
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual(1, scene.Closes);
    }

    [STATestMethod]
    public void Putting_my_version_aside_that_takes_too_long_is_said_like_a_busy_vault_and_tried_again()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Conflict));
        var letting = new TaskCompletionSource<Unsaved?>();
        scene.Page.LetGoHang = letting;
        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.FromSeconds(4.9));
        Assert.IsFalse(scene.Flow.IsDialogOpen, "l'essai a son temps");
        scene.Pass(TimeSpan.FromSeconds(0.1));

        Assert.AreEqual(("Votre texte n'est pas encore enregistré", "kyfRev termine une autre opération sur le coffre, et se fermera ensuite."), (scene.Flow.DialogTitle, scene.Flow.DialogMessage));
        scene.Pass(TimeSpan.FromSeconds(2));
        Assert.HasCount(1, scene.Page.LetGo, "l'essai suivant reprend la même mise de côté");
        letting.SetResult(null);
        scene.Pass(TimeSpan.FromSeconds(2));
        Assert.AreEqual(1, scene.Closes);
    }

    [STATestMethod]
    public void A_lock_ends_an_open_message_like_a_return_that_goes_nowhere()
    {
        using var scene = new Scene(drafts: true);
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Definition, "Aire", UnsavedCause.Incomplete));
        var kept = 0;
        scene.Flow.Kept += (_, _) => kept++;
        scene.Flow.Abandon();
        Assert.AreEqual(0, kept, "rien en cours : rien à arrêter");
        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);
        Assert.IsTrue(scene.Flow.Defer(() => Assert.Fail("rien ne s'ouvre au verrouillage")));
        var shown = scene.Shell.Current;

        scene.Flow.Abandon();
        scene.Pass(TimeSpan.FromSeconds(10));

        Assert.IsFalse(scene.Flow.IsBusy || scene.Flow.IsDialogOpen || scene.Shell.IsClosing || scene.Flow.MayClose);
        Assert.AreEqual(1, kept);
        Assert.IsFalse(scene.Flow.Ended.Result, "une mise à jour reste pour la prochaine fermeture");
        Assert.AreSame(shown, scene.Shell.Current, "rien ne change de vue");
        Assert.IsEmpty(scene.Draft.ReturnedTo);
        Assert.AreEqual(0, scene.Closes);
    }

    private static bool Wait(Task<bool> task)
    {
        UiThread.Until(() => task.IsCompleted);
        return task.Result;
    }

    [STATestMethod]
    public void Letting_go_what_the_deadline_named_still_asks_every_view_before_closing()
    {
        using var scene = new Scene(drafts: true);
        scene.Page.Hang = new TaskCompletionSource<bool>();
        // Comme la page des schémas : ce qui lui reste ne se dit qu'en finissant (son dernier enregistrement automatique a échoué).
        var schema = new Unsaved(UnsavedKind.Schema, "Réseau du labo", UnsavedCause.Refused);
        scene.Draft.Leaving = () =>
        {
            if (!scene.Draft.Left.Contains(schema))
            {
                scene.Draft.Left.Add(schema);
            }
            return Task.FromResult(false);
        };

        scene.Flow.Request();
        scene.Pass(TimeSpan.FromSeconds(5));
        Assert.AreEqual("La fiche n'a pas pu être enregistrée.", scene.Flow.DialogMessage, "à l'échéance, le schéma ne dit encore rien");
        Assert.AreEqual(0, scene.Draft.Leaves);

        // « Fermer sans enregistrer » : la fiche laissée n'est plus attendue, et l'essai entier passe par le schéma, sans attendre.
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual(0, scene.Closes, "kyfRev ne se ferme pas sur ce qu'il savait à l'échéance");
        Assert.AreEqual((1, 1), (scene.Page.Leaves, scene.Draft.Leaves), "la fiche laissée n'est pas redemandée ; le schéma l'est");
        Assert.IsTrue(scene.Flow.IsDialogOpen);
        Assert.AreEqual(ClosingText.Of(schema).Text, scene.Flow.DialogMessage);

        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual(1, scene.Closes);
        Assert.AreEqual(1, scene.Page.Leaves, "ce qu'on a laissé ne retient plus rien");
    }

    [STATestMethod]
    public void A_definition_announced_before_its_view_was_asked_is_still_saved_when_let_go()
    {
        using var scene = new Scene(drafts: true);
        scene.VaultBusy = true;
        var hanging = new FakeView { Hang = new TaskCompletionSource<bool>() };
        scene.Drafts.Insert(0, hanging);
        // Une définition modifiée, jamais essayée : la vue la dit non enregistrée tant qu'on ne lui a rien demandé, et l'enregistre
        // quand on le lui demande.
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Definition, "Aire", UnsavedCause.Refused));
        var saved = false;
        scene.Draft.Leaving = () =>
        {
            saved = true;
            scene.Draft.Left.Clear();
            return Task.FromResult(true);
        };

        scene.Flow.Request();
        scene.Pass(TimeSpan.FromSeconds(5));
        Assert.AreEqual("Revenir à la définition", scene.Flow.DialogReturn, "la définition annoncée, avant ce qui attend");
        Assert.AreEqual(0, scene.Draft.Leaves);

        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual("Votre texte n'est pas encore enregistré", scene.Flow.DialogTitle, "puis la vue qui ne répond pas, derrière le coffre occupé");
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);

        Assert.AreEqual(1, scene.Draft.Leaves, "une vue jamais essayée n'est pas sautée : l'essai entier lui demande de finir");
        Assert.IsTrue(saved, "ce qu'elle pouvait enregistrer l'est");
        Assert.AreEqual(1, scene.Closes);
    }

    [STATestMethod]
    public void After_letting_go_each_view_that_still_hangs_is_named_in_turn_and_fermer_always_closes()
    {
        using var scene = new Scene(drafts: true);
        scene.Page.Hang = new TaskCompletionSource<bool>();
        scene.Draft.Hang = new TaskCompletionSource<bool>();

        scene.Flow.Request();
        scene.Pass(TimeSpan.FromSeconds(5));
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.IsTrue(scene.Flow.IsWaiting, "l'essai entier passe aux définitions, avec la même patience, sous la pastille");
        Assert.AreEqual(1, scene.Draft.Leaves);

        scene.Pass(TimeSpan.FromSeconds(5));
        Assert.IsTrue(scene.Flow.IsDialogOpen, "à son échéance, la vue qui ne répond pas est nommée à son tour");
        Assert.AreEqual(0, scene.Closes);

        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual(1, scene.Closes, "tout laissé, plus rien n'est attendu");
        Assert.AreEqual((1, 1), (scene.Page.Leaves, scene.Draft.Leaves));
    }

    [STATestMethod]
    public void At_the_deadline_an_attempt_from_before_says_nothing_and_the_views_of_now_are_read()
    {
        using var scene = new Scene();
        scene.Page.Hang = new TaskCompletionSource<bool>();
        scene.Flow.Request();
        scene.Pass(TimeSpan.FromSeconds(5));
        scene.Flow.Answer(DialogChoice.Primary);
        scene.Pass(TimeSpan.Zero);

        // Revenu, on écrit dans une autre fiche, qui garde son brouillon ; puis la croix, pendant que l'essai d'avant traîne encore.
        var other = new FakeView();
        other.Left.Add(new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.Held));
        scene.Drafts.Add(other);
        scene.VaultBusy = true;
        Assert.IsFalse(scene.Flow.Request());
        scene.Pass(TimeSpan.FromSeconds(5));

        Assert.AreEqual(0, other.Leaves, "l'essai d'avant ne l'a pas vue, et le nouveau attend qu'il finisse");
        Assert.AreEqual("2 éléments ne sont pas enregistrés", scene.Flow.DialogTitle, "la fiche que l'essai d'avant attend, et l'autre fiche");
    }

    [STATestMethod]
    public void On_the_page_shown_what_needs_a_choice_comes_before_what_waits()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Comment, "Mitose", UnsavedCause.Held));
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.Silent));

        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual(("L'éditeur ne répond plus", "Fermer quand même"), (scene.Flow.DialogTitle, scene.Flow.DialogClose), "l'éditeur figé, avant le commentaire tenu");

        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual("Votre commentaire n'est pas enregistré", scene.Flow.DialogTitle);
        Assert.AreEqual(0, scene.Closes);
    }

    [STATestMethod]
    public void A_return_that_fails_is_logged_without_any_name_and_kyfRev_stays_open()
    {
        var reported = new List<string>();
        using var scene = new Scene(report: reported.Add);
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused));
        scene.Page.ReturnFails = new InvalidOperationException(Ospf);
        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);

        scene.Flow.Answer(DialogChoice.Primary);
        scene.Pass(TimeSpan.Zero);

        Assert.HasCount(1, scene.Page.ReturnedTo);
        Assert.HasCount(1, reported);
        StringAssert.Contains(reported[0], nameof(InvalidOperationException), StringComparison.Ordinal);
        Assert.IsFalse(reported[0].Contains(Ospf, StringComparison.Ordinal), "ni le titre, ni le message");
        Assert.IsFalse(scene.Flow.IsBusy || scene.Flow.IsDialogOpen || scene.Shell.IsClosing, "kyfRev reste ouvert, comme après tout retour");
        Assert.AreEqual(0, scene.Closes);
    }

    [STATestMethod]
    public void When_even_the_message_cannot_open_the_closing_stops_and_the_lock_is_possible_again()
    {
        var reported = new List<string>();
        using var scene = new Scene(report: reported.Add);
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused));
        scene.Flow.Summon = () => throw new InvalidOperationException(Ospf);
        var kept = 0;
        scene.Flow.Kept += (_, _) => kept++;

        scene.Flow.Request();
        scene.Pass(TimeSpan.Zero);

        Assert.HasCount(1, reported, "la même erreur, une fois");
        Assert.IsFalse(reported[0].Contains(Ospf, StringComparison.Ordinal));
        Assert.IsFalse(scene.Flow.IsBusy || scene.Flow.IsDialogOpen || scene.Shell.IsClosing, "en dernier recours, kyfRev reste ouvert, la saisie rendue");
        Assert.AreEqual(1, kept);
        Assert.IsFalse(scene.Flow.Ended.Result);
        Assert.IsFalse(scene.Flow.EndedByLock, "ce n'est pas un verrouillage");
        Assert.AreEqual(0, scene.Closes);
    }

    /// <summary>
    /// La fermeture de kyfRev sur cette page, comme à la croix, à l'heure du système : vrai si la fenêtre a pu se fermer, tout
    /// enregistré. C'est elle, et non plus la vue de l'écriture, qui attend la dernière frappe.
    /// </summary>
    internal static bool ClosesAfterSaving(object page)
    {
        var test = new TestShell();
        test.Shell.Navigate(new NavigationItem("fiche", Ospf, Icons.Document, int.MaxValue, page));
        var flow = new ClosingFlow(test.Shell);
        test.Shell.Closing = flow;
        if (flow.Request())
        {
            return true;
        }
        UiThread.Until(() => flow.Ended.IsCompleted || flow.IsDialogOpen, TimeSpan.FromSeconds(30));
        return flow.Ended.IsCompleted && flow.Ended.Result;
    }

    /// <summary>Une vue qui écrit, simulée : ce qui lui reste, sa réponse, ce qu'on lui demande.</summary>
    internal sealed class FakeView : ILeaving
    {
        public int Leaves { get; private set; }

        public List<Unsaved> Left { get; } = [];

        public TaskCompletionSource<bool>? Hang { get; set; }

        public Exception? Throws { get; set; }

        public List<Unsaved> ReturnedTo { get; } = [];

        public List<Unsaved> LetGo { get; } = [];

        public Func<Unsaved, Unsaved?>? Refuse { get; set; }

        /// <summary>Sa liste ne se lit pas : elle lève une erreur.</summary>
        public bool Unreadable { get; set; }

        /// <summary>Ce qu'elle répond à la demande de finir, quoi qu'il lui reste ; rien : elle a fini si rien ne lui reste.</summary>
        public bool? Finishes { get; set; }

        /// <summary>Une réponse sur mesure à la demande de finir.</summary>
        public Func<Task<bool>>? Leaving { get; set; }

        public IReadOnlyList<Unsaved> Unsaved => Unreadable ? throw new InvalidOperationException(Ospf) : [.. Left];

        public Task<bool> LeaveAsync()
        {
            Leaves++;
            return Throws is { } problem ? throw problem : Leaving?.Invoke() ?? Hang?.Task ?? Task.FromResult(Finishes ?? Left.Count == 0);
        }

        /// <summary>Y revenir lève cette erreur.</summary>
        public Exception? ReturnFails { get; set; }

        public void ReturnTo(Unsaved item)
        {
            ReturnedTo.Add(item);
            if (ReturnFails is { } problem)
            {
                throw problem;
            }
        }

        /// <summary>Garder de côté prend du temps : la réponse attend celle de cette tâche.</summary>
        public TaskCompletionSource<Unsaved?>? LetGoHang { get; set; }

        public Task<Unsaved?> LetGoAsync(Unsaved item)
        {
            LetGo.Add(item);
            return LetGoHang?.Task ?? Task.FromResult(Refuse?.Invoke(item));
        }
    }

    /// <summary>
    /// Une coquille sur une fiche simulée, une vue de brouillon (les définitions, dans le menu) si on la demande, et la
    /// fermeture, sur une horloge à la main.
    /// </summary>
    internal sealed class Scene : IDisposable
    {
        public static readonly DateTimeOffset Start = new(2026, 12, 17, 18, 42, 0, TimeSpan.Zero);

        private readonly UiThread _ui = new();

        public Scene(bool drafts = false, Action<string>? report = null)
        {
            var test = new TestShell();
            var pages = new Dictionary<string, object>();
            if (drafts)
            {
                pages[CorePages.Definitions] = Draft;
                Drafts.Add(Draft);
            }
            Shell = new ShellViewModel(CorePages.All(pages), test.Appearance, test.Gallery);
            Shell.Navigate(new NavigationItem("fiche", Ospf, Icons.Document, int.MaxValue, Page));
            Flow = new ClosingFlow(Shell, () => DraftsFail ? throw new InvalidOperationException(Ospf) : Drafts, Time, () => VaultBusyFails ? throw new InvalidOperationException(Ospf) : VaultBusy)
            {
                Report = report,
                CloseWindow = () => Closes++,
            };
            Shell.Closing = Flow;
            Flow.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(ClosingFlow.IsDialogOpen) && Flow.IsDialogOpen || e.PropertyName is nameof(ClosingFlow.IsWaiting) && Flow.IsWaiting)
                {
                    Seen.Add(e.PropertyName!);
                }
            };
        }

        public ShellViewModel Shell { get; }

        public ClosingFlow Flow { get; }

        public ManualTime Time { get; } = new(Start);

        public FakeView Page { get; } = new();

        public FakeView Draft { get; } = new();

        /// <summary>Les vues qui gardent un brouillon : les définitions, si on les demande, et celles qu'un essai ajoute.</summary>
        public List<ILeaving> Drafts { get; } = [];

        public bool VaultBusy { get; set; }

        /// <summary>Savoir si le coffre est occupé lève une erreur.</summary>
        public bool VaultBusyFails { get; set; }

        /// <summary>La liste des vues qui gardent un brouillon lève une erreur.</summary>
        public bool DraftsFail { get; set; }

        public int Closes { get; private set; }

        /// <summary>Ce qui s'est montré : la pastille, le message.</summary>
        public List<string> Seen { get; } = [];

        /// <summary>Le temps passe, par dixièmes de seconde ; le fil de l'interface fait ce qui attendait après chacun.</summary>
        public void Pass(TimeSpan duration)
        {
            TestShell.Flush();
            for (var left = duration; left > TimeSpan.Zero; left -= TimeSpan.FromMilliseconds(100))
            {
                Time.Advance(left < TimeSpan.FromMilliseconds(100) ? left : TimeSpan.FromMilliseconds(100));
                TestShell.Flush();
            }
        }

        public void Dispose() => _ui.Dispose();
    }
}
