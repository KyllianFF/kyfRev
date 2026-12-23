using System.IO;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 60, lot 2C : verrouiller un coffre chiffré quand un texte n'est pas encore enregistré (N1, S1, T1 ; critères 49 à 52), par
/// le vrai verrouillage, sur une horloge qui n'avance qu'à la demande. Les noms sont inventés.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class LockPendingTests
{
    private const string Ospf = "Routage OSPF";

    private static readonly Unsaved Held = new(UnsavedKind.Sheet, Ospf, UnsavedCause.Held);

    [TestMethod]
    public void The_pill_and_the_notice_are_the_validated_ones()
    {
        Assert.AreEqual("Enregistrement avant de verrouiller…", ClosingText.WaitingLock);
        Assert.AreEqual("Le coffre n'est pas encore verrouillé : un texte n'est pas enregistré. kyfRev réessaie, et le verrouillera dès que ce sera fait.", ShellText.LockPending);
    }

    /// <summary>Critère 49 : tenue trois secondes, la pastille du verrouillage, puis l'écran de déverrouillage.</summary>
    [STATestMethod]
    public void A_sheet_held_three_seconds_shows_the_pill_then_locks()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(Held);

        var locking = scene.Lock.LockAsync();
        scene.Pass(TimeSpan.FromSeconds(0.4));
        Assert.IsFalse(scene.Shell.IsLeaving, "rien avant une demi-seconde");
        scene.Pass(TimeSpan.FromSeconds(0.1));
        Assert.IsTrue(scene.Shell.IsLeaving && scene.Flow.IsWaiting, "le voile et la pastille");
        Assert.AreEqual(ClosingText.WaitingLock, scene.Flow.WaitingText);
        scene.Shell.GoTo(scene.Shell.MainNavigation[1]);
        Assert.AreSame(scene.Page, scene.Shell.Current.Page, "rien ne quitte la fiche pendant ce temps");

        scene.Pass(TimeSpan.FromSeconds(2.5));
        scene.Page.Left.Clear();
        scene.Pass(LeavingFlow.HeldPause);

        Assert.IsTrue(locking.IsCompleted && locking.Result);
        Assert.IsInstanceOfType<UnlockPageViewModel>(scene.Shell.Current.Page);
        Assert.IsFalse(scene.Shell.IsLeaving || scene.Flow.IsWaiting, "plus de voile sur l'écran de déverrouillage");
        Assert.AreEqual(ClosingText.Waiting, scene.Flow.WaitingText);
        Assert.IsNull(scene.Shell.Notice);
        scene.Pass(TimeSpan.FromSeconds(3));
        Assert.IsFalse(scene.Shell.IsLeaving);
    }

    /// <summary>
    /// Critères 50 et 51 : tenue longtemps, l'avis paraît à cinq secondes, la saisie revient, et le coffre se verrouille dans les deux
    /// secondes qui suivent la libération, si rien n'a été touché.
    /// </summary>
    [STATestMethod]
    public void A_sheet_held_long_leaves_the_lock_to_do_and_it_locks_once_freed()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(Held);

        var locking = scene.Lock.LockAsync();
        scene.Pass(TimeSpan.FromSeconds(4.9));
        Assert.IsNull(scene.Shell.Notice);
        scene.Pass(TimeSpan.FromSeconds(0.1));
        Assert.IsTrue(locking.IsCompleted);
        Assert.IsFalse(locking.Result);
        Assert.AreEqual(ShellText.LockPending, scene.Shell.Notice);
        Assert.IsFalse(scene.Shell.IsLeaving, "la saisie revient");
        Assert.IsEmpty(scene.Page.ReturnedTo, "le clavier ne revient au texte qu'à la première frappe");

        // Les essais suivants ne montrent rien de plus ; le verrouillage de lui-même, qui redemande, n'en ajoute pas.
        var leaves = scene.Page.Leaves;
        scene.Pass(TimeSpan.FromSeconds(6));
        Assert.AreEqual(leaves + 3, scene.Page.Leaves, "un essai toutes les deux secondes");
        var again = scene.Lock.LockAsync();
        scene.Pass(TimeSpan.Zero);
        Assert.IsTrue(again.IsCompleted, "un seul essai, sans patience ni pastille");
        Assert.IsFalse(again.Result || scene.Shell.IsLeaving);

        scene.Page.Left.Clear();
        scene.Pass(LeavingFlow.RetryGap);
        Assert.IsInstanceOfType<UnlockPageViewModel>(scene.Shell.Current.Page);
        Assert.IsNull(scene.Shell.Notice, "l'avis s'en va");
        leaves = scene.Page.Leaves;
        scene.Pass(TimeSpan.FromSeconds(6));
        Assert.AreEqual(leaves, scene.Page.Leaves, "plus aucun essai");
    }

    /// <summary>Critère 50 : après une frappe ou un clic, plus de verrouillage seul, et l'avis d'aujourd'hui.</summary>
    [STATestMethod]
    [DataRow(true, DisplayName = "une frappe : le clavier revient au texte")]
    [DataRow(false, DisplayName = "un clic : il va où l'on a cliqué")]
    public void A_key_or_a_click_cancels_the_lock_left_to_do(bool byKey)
    {
        using var scene = new Scene();
        scene.Page.Left.Add(Held);
        _ = scene.Lock.LockAsync();
        scene.Pass(LeavingFlow.HeldPatience);
        Assert.AreEqual(ShellText.LockPending, scene.Shell.Notice);

        scene.Shell.Touch(byKey);
        Assert.AreEqual(ShellText.LockKeptOpen, scene.Shell.Notice);
        scene.Pass(TimeSpan.Zero);
        Assert.HasCount(byKey ? 1 : 0, scene.Page.ReturnedTo);

        scene.Page.Left.Clear();
        scene.Pass(TimeSpan.FromSeconds(10));
        Assert.IsNotNull(scene.Vault, "le coffre ne se verrouille plus seul");
        scene.Shell.Touch(byKey);
        scene.Shell.CloseNoticeCommand.Execute(null);
        scene.Pass(TimeSpan.Zero);
        Assert.IsNull(scene.Shell.Notice, "annulé une fois : l'avis fermé ne revient pas");

        // Redemandé, il repart de zéro.
        var locking = scene.Lock.LockAsync();
        scene.Pass(TimeSpan.Zero);
        Assert.IsTrue(locking.IsCompleted && locking.Result);
    }

    /// <summary>L'avis fermé par sa croix, ou par Échap : le même geste annule le verrouillage, et l'avis d'un coffre resté ouvert paraît.</summary>
    [STATestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Closing_the_notice_cancels_the_lock_and_says_so(bool byKey)
    {
        using var scene = new Scene();
        scene.Page.Left.Add(Held);
        _ = scene.Lock.LockAsync();
        scene.Pass(LeavingFlow.HeldPatience);

        // Le bouton de la souris s'enfonce, puis le clic ferme l'avis ; un vrai clic laisse passer du temps entre les deux.
        scene.Shell.Touch(byKey);
        scene.Pass(TimeSpan.FromSeconds(0.2));
        scene.Shell.CloseNoticeCommand.Execute(null);
        scene.Pass(TimeSpan.Zero);
        Assert.AreEqual(ShellText.LockKeptOpen, scene.Shell.Notice);

        scene.Shell.Touch(byKey);
        scene.Shell.CloseNoticeCommand.Execute(null);
        scene.Pass(TimeSpan.Zero);
        Assert.IsNull(scene.Shell.Notice, "lu, il se ferme pour de bon");
    }

    /// <summary>Un autre avis a pris sa place (la synchronisation) : l'annulation se dit quand même. Seul un avis fermé se tait.</summary>
    [STATestMethod]
    public void Another_notice_in_its_place_does_not_hide_that_the_lock_is_cancelled()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(Held);
        _ = scene.Lock.LockAsync();
        scene.Pass(LeavingFlow.HeldPatience);
        scene.Shell.Notice = "Un autre avis.";
        scene.Pass(LeavingFlow.RetryGap);

        scene.Shell.Touch(byKey: false);
        Assert.AreEqual(ShellText.LockKeptOpen, scene.Shell.Notice);

        _ = scene.Lock.LockAsync();
        scene.Pass(LeavingFlow.HeldPatience);
        scene.Shell.Notice = null;
        scene.Shell.Touch(byKey: false);
        scene.Pass(TimeSpan.Zero);
        Assert.IsNull(scene.Shell.Notice);
    }

    /// <summary>Sous le message d'une fermeture, une touche annule le verrouillage sans mettre le clavier dans la fiche derrière.</summary>
    [STATestMethod]
    public void A_key_under_the_closing_message_leaves_the_keyboard_there()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(Held);
        _ = scene.Lock.LockAsync();
        scene.Pass(LeavingFlow.HeldPatience);
        Assert.IsFalse(scene.Flow.Request());
        scene.Pass(LeavingFlow.HeldPatience);
        Assert.IsTrue(scene.Flow.IsDialogOpen);

        scene.Shell.Touch(byKey: true);
        scene.Pass(TimeSpan.Zero);

        Assert.IsTrue(scene.Flow.IsDialogOpen);
        Assert.IsEmpty(scene.Page.ReturnedTo);
    }

    /// <summary>
    /// Le voile se retire, et l'éditeur web reprend le clavier de lui-même : personne n'a rien touché, le verrouillage reste à faire. Un
    /// vrai clic dans l'éditeur l'annule.
    /// </summary>
    [STATestMethod]
    [DataRow(false, DisplayName = "de lui-même")]
    [DataRow(true, DisplayName = "par un clic")]
    public void The_keyboard_entering_a_web_editor_cancels_only_after_a_real_input(bool clicked)
    {
        using var scene = new Scene();
        scene.Page.Left.Add(Held);
        _ = scene.Lock.LockAsync();
        // La dernière saisie est le raccourci qui a demandé le verrouillage.
        scene.Pass(LeavingFlow.HeldPatience);
        scene.Pass(TimeSpan.FromSeconds(1));
        scene.Idle = clicked ? TimeSpan.Zero : TimeSpan.FromSeconds(6);

        scene.Shell.EnterWeb();

        Assert.AreEqual(clicked ? ShellText.LockKeptOpen : ShellText.LockPending, scene.Shell.Notice);
        scene.Page.Left.Clear();
        scene.Pass(LeavingFlow.RetryGap);
        Assert.AreEqual(clicked, scene.Vault is not null);
    }

    /// <summary>L'éditeur web a repris le clavier de lui-même, puis on y écrit : aucune frappe n'arrive à la fenêtre, et pourtant l'utilisateur est là.</summary>
    [STATestMethod]
    [DataRow(true, DisplayName = "le clavier dans l'éditeur web")]
    [DataRow(false, DisplayName = "une saisie dans un autre programme")]
    public void Writing_in_a_web_editor_that_took_the_keyboard_back_cancels_too(bool inWeb)
    {
        using var scene = new Scene();
        scene.Shell.WebHoldsKeyboard = () => inWeb;
        scene.Page.Left.Add(Held);
        _ = scene.Lock.LockAsync();
        scene.Pass(LeavingFlow.HeldPatience);
        scene.Shell.EnterWeb();
        scene.Pass(TimeSpan.FromSeconds(1));
        Assert.AreEqual(ShellText.LockPending, scene.Shell.Notice);

        scene.Idle = TimeSpan.Zero;
        scene.Page.Left.Clear();
        scene.Pass(LeavingFlow.RetryGap);

        Assert.AreEqual(inWeb, scene.Vault is not null);
        Assert.AreEqual(inWeb ? ShellText.LockKeptOpen : null, scene.Shell.Notice);
    }

    /// <summary>
    /// Le coffre occupé : l'essai ne revient pas. À cinq secondes, le même avis ; l'essai fini, un autre passe avant de verrouiller, et
    /// jamais deux à la fois.
    /// </summary>
    [STATestMethod]
    public void A_busy_vault_leaves_the_lock_to_do_without_asking_twice()
    {
        using var scene = new Scene();
        scene.Page.Hang = new TaskCompletionSource<bool>();

        var locking = scene.Lock.LockAsync();
        scene.Pass(LeavingFlow.HeldPatience);
        Assert.IsTrue(locking.IsCompleted);
        Assert.IsFalse(locking.Result);
        Assert.AreEqual(ShellText.LockPending, scene.Shell.Notice);
        scene.Pass(TimeSpan.FromSeconds(6));
        Assert.AreEqual(1, scene.Page.Leaves, "la fiche attend encore : rien d'autre ne lui est demandé");
        Assert.IsFalse(scene.Lock.Running!.IsCompleted, "un départ ou une fermeture attend cet essai");

        var hang = scene.Page.Hang;
        scene.Page.Hang = null;
        hang.SetResult(true);
        scene.Pass(LeavingFlow.RetryGap);
        Assert.AreEqual(2, scene.Page.Leaves);
        Assert.IsInstanceOfType<UnlockPageViewModel>(scene.Shell.Current.Page);
    }

    /// <summary>Une frappe pendant un essai du verrouillage resté à faire : il finit sans verrouiller.</summary>
    [STATestMethod]
    public void A_key_during_an_attempt_keeps_the_vault_open_even_if_it_succeeds()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(Held);
        _ = scene.Lock.LockAsync();
        scene.Pass(LeavingFlow.HeldPatience);
        var hang = scene.Page.Hang = new TaskCompletionSource<bool>();
        scene.Pass(LeavingFlow.RetryGap);

        scene.Shell.Touch(byKey: false);
        scene.Page.Left.Clear();
        hang.SetResult(true);
        scene.Pass(TimeSpan.FromSeconds(3));

        Assert.IsNotNull(scene.Vault);
        Assert.AreEqual(ShellText.LockKeptOpen, scene.Shell.Notice);
    }

    /// <summary>
    /// Un clic dans le menu pendant un essai du verrouillage resté à faire : il l'annule, et la vue change une fois cet essai fini,
    /// sans être refusée ni demander deux fois à la fois.
    /// </summary>
    [STATestMethod]
    public void Going_elsewhere_during_an_attempt_leaves_after_it()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(Held);
        _ = scene.Lock.LockAsync();
        scene.Pass(LeavingFlow.HeldPatience);
        var hang = scene.Page.Hang = new TaskCompletionSource<bool>();
        scene.Pass(LeavingFlow.RetryGap);
        var leaves = scene.Page.Leaves;
        var notebook = scene.Shell.MainNavigation[1];

        scene.Shell.Touch(byKey: false);
        scene.Shell.GoTo(notebook);
        Assert.IsTrue(scene.Flow.IsDeparting, "le clic n'est pas perdu");
        Assert.AreEqual(leaves, scene.Page.Leaves);

        scene.Page.Hang = null;
        scene.Page.Left.Clear();
        hang.SetResult(true);
        scene.Pass(TimeSpan.Zero);
        Assert.AreSame(notebook, scene.Shell.Current);
        Assert.IsNotNull(scene.Vault);
    }

    /// <summary>
    /// Un départ arrêté par le verrouillage, dont l'essai dure encore, et celui du verrouillage derrière lui : un nouveau départ attend
    /// les deux ; jamais deux à la fois sur la fiche.
    /// </summary>
    [STATestMethod]
    public void Leaving_again_waits_for_the_stale_departure_and_for_the_lock_behind_it()
    {
        using var scene = new Scene();
        var asked = new List<TaskCompletionSource<bool>>();
        scene.Page.Leaving = () =>
        {
            Assert.IsTrue(asked.TrueForAll(before => before.Task.IsCompleted), "jamais deux à la fois");
            asked.Add(new TaskCompletionSource<bool>());
            return asked[^1].Task;
        };
        scene.Shell.GoTo(scene.Shell.MainNavigation[1]);
        _ = scene.Lock.LockAsync();
        scene.Pass(LeavingFlow.HeldPatience);
        Assert.AreEqual(ShellText.LockPending, scene.Shell.Notice);
        scene.Shell.Touch(byKey: false);
        scene.Shell.GoTo(scene.Shell.MainNavigation[1]);
        Assert.HasCount(1, asked);

        asked[0].SetResult(true);
        scene.Pass(TimeSpan.Zero);
        Assert.HasCount(2, asked, "celui du verrouillage");
        asked[1].SetResult(true);
        scene.Pass(TimeSpan.Zero);
        Assert.HasCount(3, asked, "puis celui du départ");
        asked[2].SetResult(true);
        scene.Pass(TimeSpan.Zero);
        Assert.AreSame(scene.Shell.MainNavigation[1], scene.Shell.Current);
        Assert.IsNotNull(scene.Vault);
    }

    /// <summary>Le même, le coffre occupé pour longtemps : le message le dit, sans parler d'un refus.</summary>
    [STATestMethod]
    public void Going_elsewhere_behind_a_busy_vault_says_it_is_busy()
    {
        using var scene = new Scene();
        scene.Busy = true;
        scene.Page.Hang = new TaskCompletionSource<bool>();
        scene.Page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused));
        _ = scene.Lock.LockAsync();
        scene.Pass(LeavingFlow.HeldPatience);

        scene.Shell.Touch(byKey: false);
        scene.Shell.GoTo(scene.Shell.MainNavigation[1]);
        scene.Pass(LeavingFlow.HeldPatience);

        Assert.IsTrue(scene.Flow.IsDialogOpen);
        Assert.AreEqual("Votre texte n'est pas encore enregistré", scene.Flow.DialogTitle);
        scene.Flow.Answer(KyfRev.DesignSystem.Controls.DialogChoice.Primary);
    }

    /// <summary>Annulé par la frappe même qui le redemande (Ctrl+Maj+L) pendant un essai : il se fait après cet essai.</summary>
    [STATestMethod]
    public void Asked_again_during_a_cancelled_attempt_the_lock_is_done_after_it()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(Held);
        _ = scene.Lock.LockAsync();
        scene.Pass(LeavingFlow.HeldPatience);
        var hang = scene.Page.Hang = new TaskCompletionSource<bool>();
        scene.Pass(LeavingFlow.RetryGap);

        scene.Shell.Touch(byKey: true);
        var locking = scene.Lock.LockAsync();
        Assert.IsFalse(locking.IsCompleted);
        scene.Page.Hang = null;
        scene.Page.Left.Clear();
        hang.SetResult(true);
        scene.Pass(TimeSpan.Zero);

        Assert.IsTrue(locking.IsCompleted && locking.Result);
        Assert.IsInstanceOfType<UnlockPageViewModel>(scene.Shell.Current.Page);
    }

    /// <summary>
    /// Critère 52 : un conflit, un refus, un disque plein ou un éditeur figé, même à côté d'une fiche tenue : pas d'attente, l'avis
    /// d'aujourd'hui, coffre ouvert.
    /// </summary>
    [STATestMethod]
    [DataRow(UnsavedCause.Conflict)]
    [DataRow(UnsavedCause.Refused)]
    [DataRow(UnsavedCause.DiskFull)]
    [DataRow(UnsavedCause.Silent)]
    public void A_choice_or_a_refusal_keeps_the_vault_open_without_waiting(UnsavedCause cause)
    {
        using var scene = new Scene();
        scene.Page.Left.Add(Held);
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Schema, "Réseau du site", cause));

        var locking = scene.Lock.LockAsync();
        scene.Pass(TimeSpan.Zero);

        Assert.IsTrue(locking.IsCompleted);
        Assert.IsFalse(locking.Result || scene.Shell.IsLeaving);
        Assert.AreEqual(ShellText.LockKeptOpen, scene.Shell.Notice);
        scene.Pass(TimeSpan.FromSeconds(6));
        Assert.IsNotNull(scene.Vault, "rien ne réessaie");
    }

    /// <summary>Critère 52 : une saisie inachevée est abandonnée ; rien à enregistrer : verrouillé dans l'instant, sans pastille.</summary>
    [STATestMethod]
    public void An_unfinished_entry_is_dropped_and_nothing_to_save_locks_at_once()
    {
        using var scene = new Scene();
        scene.Draft.Finishes = true;
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Quote, string.Empty, UnsavedCause.Incomplete));

        var locking = scene.Lock.LockAsync();
        scene.Pass(TimeSpan.Zero);

        Assert.IsTrue(locking.IsCompleted && locking.Result);
        Assert.IsFalse(scene.Shell.IsLeaving);
        Assert.IsNull(scene.Shell.Notice);
    }

    /// <summary>Une définition ou une citation complète, dont le fichier est tenu, se réessaie comme une fiche.</summary>
    [STATestMethod]
    public void A_complete_draft_held_by_another_program_is_tried_again_too()
    {
        using var scene = new Scene();
        scene.Draft.Finishes = true;
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Quote, "Rien ne se perd", UnsavedCause.Held));

        var locking = scene.Lock.LockAsync();
        scene.Pass(TimeSpan.FromSeconds(1));
        Assert.IsFalse(locking.IsCompleted);
        scene.Draft.Left.Clear();
        scene.Pass(LeavingFlow.HeldPause);

        Assert.IsTrue(locking.IsCompleted && locking.Result);
    }

    /// <summary>Critère 52 : une vraie définition complète, que le coffre ne peut accrocher nulle part, n'est pas jetée non plus.</summary>
    [STATestMethod]
    public void A_real_complete_definition_that_is_refused_keeps_the_vault_open()
    {
        using var scene = new Scene();
        var glossary = new DefinitionsPageViewModel(scene.Vaults.App.Annotations, new FakeOpener()) { PlacesPause = TimeSpan.Zero };
        scene.Drafts.Add(glossary);
        glossary.StartNewCommand.Execute(null);
        glossary.Draft!.Term = "Aire";
        glossary.Draft.Explanation = "La mesure d'une surface.";
        UiThread.Until(() => glossary.Draft.HasNoPlace && !glossary.Draft.IsSearching);

        var locking = scene.Lock.LockAsync();
        UiThread.Until(() => locking.IsCompleted);
        Assert.IsFalse(locking.Result);
        Assert.AreEqual(ShellText.LockKeptOpen, scene.Shell.Notice);
        Assert.AreEqual("La mesure d'une surface.", glossary.Draft?.Explanation);

        // Inachevée, elle s'abandonne.
        glossary.Draft!.Term = string.Empty;
        locking = scene.Lock.LockAsync();
        UiThread.Until(() => locking.IsCompleted);
        Assert.IsTrue(locking.Result);
    }

    /// <summary>Tenue d'abord, puis refusée : l'avis d'aujourd'hui, et le clavier revient au texte que la pastille avait arrêté.</summary>
    [STATestMethod]
    public void A_refusal_after_the_pill_gives_the_keyboard_back()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(Held);
        var locking = scene.Lock.LockAsync();
        scene.Pass(TimeSpan.FromSeconds(1));
        Assert.IsTrue(scene.Flow.IsWaiting);

        var refused = new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused);
        scene.Page.Left[0] = refused;
        scene.Pass(LeavingFlow.HeldPause);

        Assert.IsTrue(locking.IsCompleted);
        Assert.AreEqual(ShellText.LockKeptOpen, scene.Shell.Notice);
        Assert.IsFalse(scene.Shell.IsLeaving);
        Assert.AreSame(refused, scene.Page.ReturnedTo.Single());
    }

    /// <summary>
    /// Demandé pendant les essais d'un départ : il n'est plus perdu. Le départ s'arrête comme avec « Revenir », la saisie reste arrêtée,
    /// et la pastille devient celle du verrouillage.
    /// </summary>
    [STATestMethod]
    public void Asked_during_the_attempts_of_a_departure_the_lock_is_done_next()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(Held);
        var sheet = scene.Shell.Current;
        scene.Shell.GoTo(scene.Shell.MainNavigation[1]);
        scene.Pass(TimeSpan.FromSeconds(1));
        Assert.AreEqual(ClosingText.WaitingView, scene.Flow.WaitingText);

        var locking = scene.Lock.LockAsync();
        scene.Pass(TimeSpan.Zero);
        Assert.IsFalse(scene.Flow.IsDeparting);
        Assert.AreSame(sheet, scene.Shell.Current, "on reste sur la fiche");
        Assert.IsTrue(scene.Flow.IsWaiting);
        Assert.AreEqual(ClosingText.WaitingLock, scene.Flow.WaitingText);

        scene.Page.Left.Clear();
        scene.Pass(LeavingFlow.HeldPause);
        Assert.IsTrue(locking.IsCompleted && locking.Result);
    }

    /// <summary>
    /// La croix pendant les essais d'un verrouillage : la pastille devient celle de la fermeture, et c'est elle qui dit ce qui reste.
    /// </summary>
    [STATestMethod]
    public void Closing_during_the_attempts_takes_the_pill_and_says_what_is_left()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(Held);
        var locking = scene.Lock.LockAsync();
        scene.Pass(TimeSpan.FromSeconds(1));

        Assert.IsFalse(scene.Flow.Request());
        Assert.IsTrue(scene.Flow.IsWaiting);
        Assert.AreEqual(ClosingText.Waiting, scene.Flow.WaitingText);
        scene.Pass(LeavingFlow.HeldPause);
        Assert.IsTrue(locking.IsCompleted, "la fermeture prend la suite aussitôt");
        Assert.IsTrue(scene.Shell.IsLeaving, "la saisie reste arrêtée pour la fermeture");
        Assert.AreNotEqual(ShellText.LockPending, scene.Shell.Notice);
        scene.Pass(LeavingFlow.HeldPatience);
        Assert.IsTrue(scene.Flow.IsDialogOpen, "ses cinq secondes, pas celles du verrouillage en plus");
        StringAssert.Contains(scene.Flow.DialogMessage, ClosingText.Isolated(Ospf), StringComparison.Ordinal);
    }

    /// <summary>Windows ferme la session pendant ces essais : le message de l'arrêt retenu nomme la fiche tenue, pas une autre opération.</summary>
    [STATestMethod]
    public void Windows_ending_the_session_during_the_attempts_is_told_the_real_reason()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(Held);
        _ = scene.Lock.LockAsync();
        scene.Pass(TimeSpan.FromSeconds(1));

        Assert.IsFalse(scene.Flow.BeginSessionEnd());
        scene.Pass(LeavingFlow.SessionPatience);
        scene.Flow.ShowRefused();
        scene.Pass(TimeSpan.Zero);

        Assert.IsTrue(scene.Flow.IsDialogOpen);
        Assert.AreEqual(ClosingText.Of(Held).Text, scene.Flow.DialogMessage);
    }

    /// <summary>Le verrouillage resté à faire laisse une fermeture tranquille, et s'arrête s'il n'y a plus rien à verrouiller.</summary>
    [STATestMethod]
    public void Left_to_do_it_waits_for_a_closing_and_stops_without_an_encrypted_vault()
    {
        using var scene = new Scene();
        scene.Page.Left.Add(Held);
        _ = scene.Lock.LockAsync();
        scene.Pass(LeavingFlow.HeldPatience);

        Assert.IsFalse(scene.Flow.Request());
        scene.Pass(TimeSpan.FromSeconds(9));
        Assert.IsTrue(scene.Flow.IsDialogOpen, "son message reste ouvert, malgré les essais du verrouillage");
        scene.Flow.Answer(KyfRev.DesignSystem.Controls.DialogChoice.Primary);
        scene.Pass(TimeSpan.Zero);

        scene.Shell.CanLock = false;
        scene.Pass(TimeSpan.FromSeconds(4));
        Assert.IsNull(scene.Shell.Notice);
        var leaves = scene.Page.Leaves;
        scene.Pass(TimeSpan.FromSeconds(6));
        Assert.AreEqual(leaves, scene.Page.Leaves);
    }

    /// <summary>
    /// Critères 49 et 50 de bout en bout : une vraie fiche d'un coffre chiffré, dont le fichier est tenu par un autre programme. Le
    /// texte est sur le disque quand le coffre se verrouille.
    /// </summary>
    [STATestMethod]
    public void A_real_sheet_of_an_encrypted_vault_is_on_the_disk_once_it_locks()
    {
        using var scene = new Scene();
        var app = scene.Vaults.App;
        string[] Files() => Directory.GetFiles(scene.Vaults.Planned, "*", SearchOption.AllDirectories);
        var before = Files();
        var id = app.Sheets.Create(string.Empty, "Mitose", null).Value;
        // Ses fichiers ont des noms illisibles dans un coffre chiffré : tous ceux que sa création a écrits sont tenus.
        var written = Files().Except(before).ToList();
        var editor = new SheetEditorViewModel(app.Sheets.Open(id).Value, app.Editing, app.Sheets, new EditorEnvironment(new FakeSpelling(), FakeEnvironment.WebData, StartsInMarkdown: true)) { SaveDelay = TimeSpan.FromHours(1) };
        var source = new MarkdownEditor();
        editor.Attach(source, () => null);
        source.Document.Text = "Les derniers mots.\n";
        scene.Page.Leaving = async () =>
        {
            var finished = await editor.FinishAsync();
            scene.Page.Left.Clear();
            if (editor.Remaining(UnsavedKind.Sheet, "Mitose") is { } left)
            {
                scene.Page.Left.Add(left);
            }
            return finished;
        };

        var holds = written.ConvertAll(file => new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read));
        var locking = scene.Lock.LockAsync();
        UiThread.Until(() => scene.Page.Left.Count > 0, TimeSpan.FromSeconds(20));
        Assert.AreEqual(UnsavedCause.Held, scene.Page.Left[0].Cause);
        holds.ForEach(hold => hold.Dispose());
        UiThread.Until(() =>
        {
            scene.Pass(TimeSpan.FromSeconds(0.1));
            return locking.IsCompleted && scene.Shell.Current.Page is UnlockPageViewModel;
        }, TimeSpan.FromSeconds(30));

        Assert.IsNull(scene.Vault, "le coffre est verrouillé");
        Assert.AreEqual(scene.Vaults.Planned, app.Vaults.Unlock(scene.Vaults.Planned, KyfRev.Application.Ports.VaultSecret.Password(TestVaults.Password), false).Vault);
        Assert.AreEqual("Les derniers mots.\n", app.Sheets.Open(id).Value.Body);
    }

    /// <summary>Un coffre chiffré ouvert, une fiche simulée affichée, une vue de brouillon hors de l'écran, et l'horloge à la main.</summary>
    private sealed class Scene : IDisposable
    {
        private readonly UiThread _ui = new();
        private readonly ManualTime _time = new(ClosingFlowTests.Scene.Start);
        private readonly LockTests.Scene _lock;

        public Scene()
        {
            _lock = new LockTests.Scene(_time);
            _lock.OpenEncrypted(remember: false);
            _lock.Drafts.Add(Draft);
            Flow = new LeavingFlow(Shell, () => _lock.Drafts, _time, () => Busy) { Locking = () => Lock.Running, LockRetry = () => Lock.Retry };
            Shell.Leaving = Flow;
            Shell.GoTo(new NavigationItem("fiche", Ospf, string.Empty, int.MaxValue, Page));
        }

        public ShellViewModel Shell => _lock.Shell;

        public VaultLocking Lock => _lock.Locking;

        public TestVaults Vaults => _lock.Vaults;

        public string? Vault => Vaults.App.Vaults.State().Vault;

        public LeavingFlow Flow { get; }

        /// <summary>Une autre opération tient le coffre.</summary>
        public bool Busy { get; set; }

        /// <summary>Le temps depuis la dernière saisie de l'utilisateur, dans toute la session de Windows.</summary>
        public TimeSpan Idle
        {
            get => _lock.Idle;
            set => _lock.Idle = value;
        }

        public List<ILeaving> Drafts => _lock.Drafts;

        public ClosingFlowTests.FakeView Page { get; } = new();

        public ClosingFlowTests.FakeView Draft { get; } = new();

        /// <summary>Le temps passe, par dixièmes de seconde ; le fil de l'interface fait ce qui attendait après chacun.</summary>
        public void Pass(TimeSpan duration)
        {
            TestShell.Flush();
            for (var left = duration; left > TimeSpan.Zero; left -= TimeSpan.FromMilliseconds(100))
            {
                _time.Advance(left < TimeSpan.FromMilliseconds(100) ? left : TimeSpan.FromMilliseconds(100));
                TestShell.Flush();
            }
        }

        public void Dispose()
        {
            _lock.Dispose();
            _ui.Dispose();
        }
    }
}
