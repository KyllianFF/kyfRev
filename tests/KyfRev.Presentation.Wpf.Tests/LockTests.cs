using System.IO;
using System.Windows.Threading;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Le verrouillage d'un coffre chiffré, sur de vrais coffres : Ctrl+Maj+L, ou de lui-même après l'inactivité ou au départ
/// de l'utilisateur. Ce qui s'écrit s'enregistre d'abord, le coffre se ferme, chaque vue oublie, et seul son mot de passe le
/// rouvre. Un coffre en clair ne se verrouille pas.
/// </summary>
[TestClass]
public sealed class LockTests
{
    [STATestMethod]
    public void Locking_shows_the_unlock_screen_closes_the_vault_and_makes_every_view_forget()
    {
        using var ui = new UiThread();
        using var scene = new Scene();
        scene.OpenEncrypted(remember: true);
        Assert.IsTrue(scene.Shell.CanLock);
        Assert.IsTrue(scene.Shell.LockCommand.CanExecute(null));

        var locking = scene.Locking.LockAsync();
        UiThread.Until(() => locking.IsCompleted);

        Assert.IsTrue(locking.Result);
        Assert.IsTrue(scene.Shell.IsWelcome);
        var page = (UnlockPageViewModel)scene.Shell.Current.Page;
        Assert.AreEqual(scene.Vaults.Planned, page.Vault);
        Assert.AreEqual(EncryptionText.BackToWelcome, page.BackLabel, "le coffre est fermé : rien derrière");
        Assert.IsNull(scene.Vaults.App.Vaults.State().Vault);
        Assert.AreEqual(1, scene.Forgotten);
        Assert.AreEqual("début : les vues, le coffre ouvert | oubli", string.Join(" | ", scene.Order), "ce qui oublie dès le début le fait avant l'écran de déverrouillage");
        Assert.IsFalse(scene.Shell.LockCommand.CanExecute(null), "rien à verrouiller sur l'écran de déverrouillage");

        // La clé retenue ne le rouvre pas, même par « Ouvrir un autre coffre… » : seul son mot de passe le fait.
        scene.Vaults.Picker.Answers.Enqueue(scene.Vaults.Planned);
        var other = page.OtherVaultCommand.ExecuteAsync(null);
        UiThread.Until(() => other.IsCompleted);
        Assert.IsNull(scene.Vaults.App.Vaults.State().Vault);
        page = (UnlockPageViewModel)scene.Shell.Current.Page;
        var unlocking = page.UnlockCommand.ExecuteAsync(TestVaults.Password);
        UiThread.Until(() => unlocking.IsCompleted);
        Assert.IsFalse(scene.Shell.IsWelcome);
        Assert.AreEqual(scene.Vaults.Planned, scene.Vaults.App.Vaults.State().Vault);
        Assert.AreEqual(1, scene.Changes);
    }

    [STATestMethod]
    public void Nothing_locks_without_an_encrypted_vault_open_or_twice_at_once()
    {
        using var ui = new UiThread();
        using var scene = new Scene();

        // Sans coffre : l'accueil.
        Assert.IsFalse(Run(scene.Locking.LockAsync()));

        // Un coffre en clair : il reste ouvert, rien n'est oublié.
        var plain = scene.Vaults.CreateVault("Clair");
        scene.Vaults.App.Vaults.Open(plain);
        scene.Shell.ShowWorkspace();
        Assert.IsFalse(Run(scene.Locking.LockAsync()));
        Assert.AreEqual(plain, scene.Vaults.App.Vaults.State().Vault);
        Assert.AreEqual(0, scene.Forgotten);

        // Un brouillon d'une vue non affichée qui n'a pas pu être enregistré garde le coffre ouvert.
        scene.OpenEncrypted(remember: false);
        var draft = new HeldPage();
        draft.Finish(false);
        scene.Drafts.Add(draft);
        Assert.IsFalse(Run(scene.Locking.LockAsync()));
        Assert.AreEqual(scene.Vaults.Planned, scene.Vaults.App.Vaults.State().Vault);
        scene.Drafts.Clear();

        // Deux verrouillages à la fois : le second ne fait rien.
        var held = new HeldPage();
        scene.Shell.Navigate(new NavigationItem("vue", "Vue", "", int.MaxValue, held));
        var first = scene.Locking.LockAsync();
        Assert.IsFalse(Run(scene.Locking.LockAsync()));
        held.Finish(true);
        UiThread.Until(() => first.IsCompleted);
        Assert.IsTrue(first.Result);
        Assert.AreEqual(1, scene.Forgotten);
    }

    [STATestMethod]
    public void A_plain_vault_is_not_even_asked_to_lock_while_a_long_operation_holds_it()
    {
        using var ui = new UiThread();
        using var scene = new Scene();
        var plain = scene.Vaults.CreateVault("Clair");
        Assert.AreEqual(plain, scene.Vaults.App.Vaults.Open(plain).Vault);
        scene.Shell.ShowWorkspace();
        Assert.IsFalse(scene.Shell.CanLock);

        // Une longue opération tient le coffre (un export, une restauration) quand l'utilisateur s'en va.
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var holding = Task.Run(() => scene.Vaults.App.Settings.Update(preferences =>
        {
            started.Set();
            release.Wait(TimeSpan.FromSeconds(10));
            return preferences;
        }));
        Assert.IsTrue(started.Wait(TimeSpan.FromSeconds(10)));
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var locking = scene.Locking.LockAsync();
        var elapsed = clock.Elapsed;
        release.Set();
        Assert.IsTrue(holding.Wait(TimeSpan.FromSeconds(10)));

        Assert.IsTrue(locking.IsCompleted);
        Assert.IsFalse(locking.Result, "rien à verrouiller");
        Assert.IsLessThan(TimeSpan.FromSeconds(5), elapsed, "le fil de l'interface n'attend pas le coffre");
        Assert.AreEqual(0, scene.Forgotten);
    }

    [STATestMethod]
    public void An_encrypted_vault_left_open_behind_another_unlock_screen_still_locks()
    {
        using var ui = new UiThread();
        using var scene = new Scene();
        scene.OpenEncrypted(remember: false);
        var other = scene.Vaults.CreateEncryptedVault(scene.Vaults.PathOf("Autre"));
        // Depuis les paramètres, un autre coffre chiffré est choisi : son écran le demande, le premier reste ouvert derrière.
        VaultStartup.ShowUnlock(scene.Shell, scene.Vaults.App.Vaults, scene.Vaults.Picker, scene.Vaults.App.Vaults.Open(other));
        Assert.IsTrue(scene.Shell.IsWelcome);
        Assert.IsTrue(scene.Shell.LockCommand.CanExecute(null), "le coffre resté ouvert se verrouille");

        var locking = scene.Locking.LockAsync();
        UiThread.Until(() => locking.IsCompleted);

        Assert.IsTrue(locking.Result);
        Assert.IsNull(scene.Vaults.App.Vaults.State().Vault);
        Assert.AreEqual(scene.Vaults.Planned, ((UnlockPageViewModel)scene.Shell.Current.Page).Vault, "c'est son écran qui s'affiche");
    }

    [STATestMethod]
    public void Nothing_locks_while_a_vault_is_being_opened()
    {
        using var ui = new UiThread();
        using var scene = new Scene();
        scene.OpenEncrypted(remember: false);
        var other = scene.Vaults.CreateEncryptedVault(scene.Vaults.PathOf("Autre"));
        VaultStartup.ShowUnlock(scene.Shell, scene.Vaults.App.Vaults, scene.Vaults.Picker, scene.Vaults.App.Vaults.Open(other));
        var page = (UnlockPageViewModel)scene.Shell.Current.Page;

        var opening = page.UnlockCommand.ExecuteAsync(TestVaults.Password);
        Assert.IsTrue(page.IsBusy);
        Assert.IsFalse(Run(scene.Locking.LockAsync()), "l'ouverture en cours changera de coffre juste après");
        UiThread.Until(() => opening.IsCompleted);
        Assert.AreEqual(other, scene.Vaults.App.Vaults.State().Vault);
    }

    [STATestMethod]
    public void What_cannot_be_saved_keeps_the_vault_open()
    {
        using var ui = new UiThread();
        using var scene = new Scene();
        scene.OpenEncrypted(remember: false);
        var held = new HeldPage();
        scene.Shell.Navigate(new NavigationItem("vue", "Vue", "", int.MaxValue, held));

        var locking = scene.Locking.LockAsync();
        Assert.IsFalse(locking.IsCompleted, "le verrouillage attend que ce qui s'écrit soit enregistré");
        held.Finish(false);
        UiThread.Until(() => locking.IsCompleted);

        Assert.IsFalse(locking.Result);
        Assert.AreSame(held, scene.Shell.Current.Page);
        Assert.AreEqual(scene.Vaults.Planned, scene.Vaults.App.Vaults.State().Vault, "rien ne se perd : le coffre reste ouvert");
        Assert.AreEqual(0, scene.Forgotten);
        Assert.IsEmpty(scene.Order, "le verrouillage n'a pas commencé : rien n'oublie");
    }

    [STATestMethod]
    public void A_view_that_fails_on_an_error_keeps_the_vault_open_and_the_error_is_told_once()
    {
        using var ui = new UiThread();
        using var scene = new Scene();
        scene.OpenEncrypted(remember: false);
        using var search = new StoppableSearch();
        scene.Searches.Add(search);
        scene.Drafts.Add(new FailingPage(synchronously: true));
        scene.Shell.Navigate(new NavigationItem("vue", "Vue", "", int.MaxValue, new FailingPage(synchronously: false)));

        // Une erreur que la vue n'attendait pas : rien ne dit ce qui a été enregistré.
        Assert.IsFalse(Run(scene.Locking.LockAsync()));
        Assert.AreEqual(scene.Vaults.Planned, scene.Vaults.App.Vaults.State().Vault, "rien ne se perd : le coffre reste ouvert");
        Assert.AreEqual(ShellText.LockKeptOpen, scene.Shell.Notice, "et un avis le dit, comme pour tout autre échec");
        Assert.AreEqual(1, search.Resumes);
        Assert.HasCount(1, scene.Reported);
        StringAssert.StartsWith(scene.Reported[0], typeof(InvalidOperationException).FullName, StringComparison.Ordinal);
        Assert.IsFalse(scene.Reported[0].Contains(FailingPage.Secret, StringComparison.Ordinal), "jamais son message, qui peut nommer une fiche");

        // Le verrouillage de lui-même réessaie sans cesse : la même erreur ne se redit pas ; celle d'une autre vue, si.
        Assert.IsFalse(Run(scene.Locking.LockAsync()));
        Assert.HasCount(1, scene.Reported);
        scene.Shell.Navigate(new NavigationItem("vue2", "Vue", "", int.MaxValue, new HeldPage(saved: true)));
        Assert.IsFalse(Run(scene.Locking.LockAsync()));
        Assert.HasCount(2, scene.Reported);

        scene.Drafts.Clear();
        Assert.IsTrue(Run(scene.Locking.LockAsync()));
        Assert.IsNull(scene.Vaults.App.Vaults.State().Vault);
    }

    [STATestMethod]
    public void An_auto_lock_kept_from_locking_by_an_unsaved_text_says_so_and_locks_once_it_is_saved()
    {
        using var ui = new UiThread();
        using var scene = new Scene();
        scene.OpenEncrypted(remember: false);
        var held = new HeldPage();
        scene.Shell.Navigate(new NavigationItem("vue", "Vue", "", int.MaxValue, held));
        var presence = new FakePresence { Idle = TimeSpan.FromMinutes(20) };
        using var auto = new AutoLock(presence, () => TimeSpan.FromMinutes(15), scene.Locking.LockAsync);

        // Le minuteur trouve le poste inactif ; ce qui s'écrit ne s'enregistre pas (un conflit, un disque plein).
        var first = auto.CheckAsync();
        held.Finish(false);
        UiThread.Until(() => first.IsCompleted);

        Assert.IsFalse(first.Result);
        Assert.AreEqual(scene.Vaults.Planned, scene.Vaults.App.Vaults.State().Vault, "rien ne se perd : le coffre reste ouvert");
        Assert.AreEqual(ShellText.LockKeptOpen, scene.Shell.Notice, "et un avis le dit : on le croirait verrouillé");

        // Réglé, le regard suivant verrouille, et l'avis s'en va.
        var saved = new HeldPage();
        scene.Shell.Navigate(new NavigationItem("vue2", "Vue", "", int.MaxValue, saved));
        saved.Finish(true);
        Assert.IsTrue(Run(auto.CheckAsync()));
        Assert.IsNull(scene.Vaults.App.Vaults.State().Vault);
        Assert.IsNull(scene.Shell.Notice);
    }

    [STATestMethod]
    public void The_searches_stop_before_the_lock_waits_for_the_vault()
    {
        using var ui = new UiThread();
        using var scene = new Scene();
        scene.OpenEncrypted(remember: false);
        using var search = new StoppableSearch();
        scene.Searches.Add(search);

        // Une recherche tient le coffre, et ne le rend que lorsqu'on l'arrête ; sans cela, le fil de l'interface l'attendrait.
        using var started = new ManualResetEventSlim();
        var gaveBack = false;
        var holding = Task.Run(() => scene.Vaults.App.Settings.Update(preferences =>
        {
            started.Set();
            gaveBack = search.Stopped.Wait(TimeSpan.FromSeconds(5));
            return preferences;
        }));
        Assert.IsTrue(started.Wait(TimeSpan.FromSeconds(10)));

        var locking = scene.Locking.LockAsync();
        UiThread.Until(() => locking.IsCompleted);

        Assert.IsTrue(holding.Wait(TimeSpan.FromSeconds(10)));
        Assert.IsTrue(gaveBack, "la recherche s'arrête avant que le verrouillage ne regarde le coffre");
        Assert.IsTrue(locking.Result);
        Assert.AreEqual(0, search.Resumes, "le coffre s'est fermé : rien ne repart");
    }

    [STATestMethod]
    public void A_search_started_while_the_lock_saves_is_stopped_too()
    {
        using var ui = new UiThread();
        using var scene = new Scene();
        scene.OpenEncrypted(remember: false);
        using var search = new StoppableSearch();
        scene.Searches.Add(search);
        var held = new HeldPage();
        scene.Shell.Navigate(new NavigationItem("vue", "Vue", "", int.MaxValue, held));

        var locking = scene.Locking.LockAsync();
        Assert.AreEqual(1, search.Stops);
        held.Finish(true);
        UiThread.Until(() => locking.IsCompleted);

        Assert.IsTrue(locking.Result);
        Assert.AreEqual(2, search.Stops);
    }

    [STATestMethod]
    public void A_lock_that_keeps_the_vault_open_starts_the_stopped_searches_again()
    {
        using var ui = new UiThread();
        using var scene = new Scene();
        scene.OpenEncrypted(remember: false);
        using var search = new StoppableSearch();
        scene.Searches.Add(search);
        var held = new HeldPage();
        scene.Shell.Navigate(new NavigationItem("vue", "Vue", "", int.MaxValue, held));

        var locking = scene.Locking.LockAsync();
        Assert.AreEqual(0, search.Resumes, "on ne sait pas encore");
        held.Finish(false);
        UiThread.Until(() => locking.IsCompleted);

        Assert.IsFalse(locking.Result);
        Assert.AreEqual(1, search.Stops);
        Assert.AreEqual(1, search.Resumes);
    }

    [STATestMethod]
    public void Nothing_to_lock_stops_no_search_unless_it_takes_a_look_at_the_vault()
    {
        using var ui = new UiThread();
        using var scene = new Scene();
        using var search = new StoppableSearch();
        scene.Searches.Add(search);
        var plain = scene.Vaults.CreateVault("Clair");
        Assert.AreEqual(plain, scene.Vaults.App.Vaults.Open(plain).Vault);
        scene.Shell.ShowWorkspace();

        Assert.IsFalse(Run(scene.Locking.LockAsync()));
        Assert.AreEqual(0, search.Stops, "un coffre en clair ne se verrouille pas : sa recherche continue");

        // Annoncé verrouillable, il ne l'est plus quand on le regarde : ce qui a été arrêté repart.
        scene.Shell.CanLock = true;
        Assert.IsFalse(Run(scene.Locking.LockAsync()));
        Assert.AreEqual(1, search.Stops);
        Assert.AreEqual(1, search.Resumes);
    }

    [STATestMethod]
    [DataRow(true, DisplayName = "une définition inachevée : abandonnée, le coffre se verrouille")]
    [DataRow(false, DisplayName = "un texte refusé : le coffre reste ouvert, et le dit")]
    public void A_lock_while_the_closing_message_is_open_ends_the_closing_then_locks_as_usual(bool unfinished)
    {
        using var ui = new UiThread();
        using var scene = new Scene();
        scene.OpenEncrypted(remember: false);
        var draft = new ClosingFlowTests.FakeView();
        draft.Left.Add(unfinished ? new Unsaved(UnsavedKind.Definition, "Aire", UnsavedCause.Incomplete) : new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.Refused));
        // Une définition inachevée ne retient pas le coffre : la vue a fini, en l'abandonnant au verrouillage.
        draft.Finishes = unfinished;
        scene.Drafts.Add(draft);
        var closing = new LeavingFlow(scene.Shell, () => scene.Drafts, new ManualTime(ClosingFlowTests.Scene.Start));
        scene.Shell.Leaving = closing;
        var kept = 0;
        closing.Kept += (_, _) => kept++;

        Assert.IsFalse(closing.Request());
        UiThread.Until(() => closing.IsDialogOpen);

        var locking = scene.Locking.LockAsync();
        UiThread.Until(() => locking.IsCompleted);

        Assert.IsFalse(closing.IsDialogOpen || closing.IsBusy || scene.Shell.IsLeaving, "plus de message");
        Assert.AreEqual(1, kept);
        Assert.IsFalse(closing.Ended.Result, "kyfRev reste ouvert ; une mise à jour attendrait la prochaine fermeture");
        Assert.IsTrue(closing.EndedByLock, "sans qu'un texte le retienne : aucun avis de la mise à jour");
        Assert.AreEqual(unfinished, locking.Result);
        if (unfinished)
        {
            Assert.IsInstanceOfType<UnlockPageViewModel>(scene.Shell.Current.Page, "le coffre est verrouillé");
        }
        else
        {
            Assert.AreEqual(ShellText.LockKeptOpen, scene.Shell.Notice, "le coffre reste ouvert, et l'avis le dit");
            Assert.IsNotNull(scene.Vaults.App.Vaults.State().Vault);
        }
    }

    /// <summary>
    /// Critère 38, par le vrai verrouillage : pendant les essais d'un départ comme sous son message, il l'arrête, on reste sur la
    /// fiche, puis il se fait comme d'habitude, une fois fini l'essai déjà demandé à la fiche : jamais deux à la fois.
    /// </summary>
    [STATestMethod]
    [DataRow(false, DisplayName = "pendant l'essai")]
    [DataRow(true, DisplayName = "sous le message")]
    public void A_lock_during_a_departure_stops_it_then_locks_as_usual(bool shown)
    {
        using var ui = new UiThread();
        using var scene = new Scene();
        scene.OpenEncrypted(remember: false);
        var flow = new LeavingFlow(scene.Shell, () => scene.Drafts, new ManualTime(ClosingFlowTests.Scene.Start));
        scene.Shell.Leaving = flow;
        var page = new ClosingFlowTests.FakeView { Hang = new TaskCompletionSource<bool>() };
        page.Left.Add(new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.Refused));
        var sheet = new NavigationItem("fiche", "Mitose", string.Empty, int.MaxValue, page);
        scene.Shell.GoTo(sheet);
        scene.Shell.GoTo(scene.Shell.MainNavigation[1]);
        Assert.IsTrue(flow.IsDeparting);
        var asked = page.Hang;
        page.Hang = null;
        if (shown)
        {
            asked.SetResult(false);
            UiThread.Until(() => flow.IsDialogOpen);
        }

        var locking = scene.Locking.LockAsync();
        Assert.IsFalse(flow.IsDeparting, "le départ s'arrête aussitôt");
        if (!shown)
        {
            Assert.AreEqual(1, page.Leaves, "la fiche finit d'abord ce qu'on lui a déjà demandé");
            asked.SetResult(false);
        }
        UiThread.Until(() => locking.IsCompleted);
        Assert.AreEqual(2, page.Leaves, "puis le verrouillage lui demande à son tour");

        Assert.IsFalse(flow.IsDeparting || flow.IsDialogOpen || scene.Shell.IsLeaving, "le départ s'arrête");
        Assert.AreSame(sheet, scene.Shell.Current, "on reste sur la fiche");
        Assert.IsFalse(locking.Result, "son texte refusé garde le coffre ouvert, comme d'habitude");
        Assert.AreEqual(ShellText.LockKeptOpen, scene.Shell.Notice);
    }

    [STATestMethod]
    public void While_windows_waits_for_the_answer_the_lock_waits_too_even_with_the_message_open()
    {
        using var ui = new UiThread();
        using var scene = new Scene();
        scene.OpenEncrypted(remember: false);
        var draft = new ClosingFlowTests.FakeView { Finishes = true };
        draft.Left.Add(new Unsaved(UnsavedKind.Definition, "Aire", UnsavedCause.Incomplete));
        scene.Drafts.Add(draft);
        var closing = new LeavingFlow(scene.Shell, () => scene.Drafts, new ManualTime(ClosingFlowTests.Scene.Start));
        scene.Shell.Leaving = closing;
        Assert.IsFalse(closing.Request());
        UiThread.Until(() => closing.IsDialogOpen);

        // Windows demande s'il peut fermer la session : le message ouvert ne laisse pas le verrouillage arrêter la fermeture.
        Assert.IsFalse(closing.BeginSessionEnd());
        Assert.IsFalse(Run(scene.Locking.LockAsync()), "le verrouillage attend, comme pendant l'essai");
        Assert.IsTrue(closing.IsBusy && closing.IsDialogOpen, "la fermeture continue");
        Assert.IsFalse(closing.EndedByLock);
        Assert.IsNotNull(scene.Vaults.App.Vaults.State().Vault, "le coffre reste ouvert ; le verrouillage de lui-même réessaiera");

        // La réponse rendue : le verrouillage l'emporte de nouveau sur le message, comme d'habitude.
        closing.ShowRefused();
        Assert.IsTrue(Run(scene.Locking.LockAsync()));
        Assert.IsTrue(closing.EndedByLock);
    }

    [STATestMethod]
    public void A_lock_with_nothing_to_lock_leaves_the_closing_message_open()
    {
        using var ui = new UiThread();
        using var scene = new Scene();
        var plain = scene.Vaults.CreateVault("Clair");
        Assert.AreEqual(plain, scene.Vaults.App.Vaults.Open(plain).Vault);
        scene.Shell.ShowWorkspace();
        var draft = new ClosingFlowTests.FakeView();
        draft.Left.Add(new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.Refused));
        scene.Drafts.Add(draft);
        var closing = new LeavingFlow(scene.Shell, () => scene.Drafts, new ManualTime(ClosingFlowTests.Scene.Start));
        scene.Shell.Leaving = closing;
        Assert.IsFalse(closing.Request());
        UiThread.Until(() => closing.IsDialogOpen);

        // Annoncé verrouillable, le coffre est en clair quand on le regarde : rien ne se verrouille, et la fermeture continue.
        scene.Shell.CanLock = true;
        Assert.IsFalse(Run(scene.Locking.LockAsync()));

        Assert.IsTrue(closing.IsDialogOpen && closing.IsBusy, "le message attend toujours le choix");
        Assert.IsFalse(closing.EndedByLock);
    }

    [STATestMethod]
    [DataRow(true, DisplayName = "verrouillé : kyfRev se ferme sans rien montrer")]
    [DataRow(false, DisplayName = "le coffre reste ouvert : la fermeture reprend")]
    public void Closing_during_a_lock_waits_for_its_end_and_never_shows_a_name_over_the_unlock_screen(bool saved)
    {
        using var ui = new UiThread();
        using var scene = new Scene();
        scene.OpenEncrypted(remember: false);
        var leaving = new TaskCompletionSource<bool>();
        var draft = new ClosingFlowTests.FakeView { Hang = leaving };
        scene.Drafts.Add(draft);
        var closes = 0;
        var shown = 0;
        var closing = new LeavingFlow(scene.Shell, () => scene.Drafts, new ManualTime(ClosingFlowTests.Scene.Start))
        {
            Locking = () => scene.Locking.Running,
            CloseWindow = () => closes++,
        };
        closing.PropertyChanged += (_, e) => shown += e.PropertyName == nameof(LeavingFlow.IsDialogOpen) && closing.IsDialogOpen ? 1 : 0;
        scene.Shell.Leaving = closing;

        // Le verrouillage attend que la vue ait fini ; la croix, pendant ce temps : la fermeture attend, sans rien demander.
        var locking = scene.Locking.LockAsync();
        Assert.IsFalse(locking.IsCompleted);
        Assert.IsFalse(closing.Request());
        Assert.AreEqual(1, draft.Leaves, "seul le verrouillage a demandé à la vue de finir");
        Assert.IsTrue(closing.IsBusy);

        if (!saved)
        {
            draft.Left.Add(new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.Refused));
        }
        draft.Hang = null;
        leaving.SetResult(saved);
        UiThread.Until(() => locking.IsCompleted && (closes > 0 || closing.IsDialogOpen));

        Assert.AreEqual(saved, locking.Result);
        if (saved)
        {
            Assert.IsInstanceOfType<UnlockPageViewModel>(scene.Shell.Current.Page, "le coffre est verrouillé");
            Assert.AreEqual(1, closes, "kyfRev se ferme");
            Assert.AreEqual(0, shown, "sans message : aucun nom par-dessus l'écran de déverrouillage");
            Assert.IsTrue(closing.Ended.Result);
            Assert.AreEqual(1, draft.Leaves, "rien n'est redemandé");
        }
        else
        {
            Assert.AreEqual(ShellText.LockKeptOpen, scene.Shell.Notice, "le coffre reste ouvert, et l'avis le dit");
            Assert.AreEqual(0, closes);
            Assert.IsTrue(closing.IsDialogOpen, "la fermeture reprend : le message dit ce qui reste");
            Assert.AreEqual(2, draft.Leaves);
        }
    }

    [STATestMethod]
    [DataRow(DialogChoice.Primary, true, DisplayName = "« Revenir » : kyfRev reste ouvert, le verrouillage continue")]
    [DataRow(DialogChoice.Secondary, true, DisplayName = "« Fermer sans enregistrer » : kyfRev se ferme")]
    [DataRow(DialogChoice.None, true, DisplayName = "verrouillé avant la réponse : kyfRev se ferme")]
    [DataRow(DialogChoice.None, false, DisplayName = "le coffre resté ouvert avant la réponse : la fermeture reprend")]
    public void A_lock_that_lasts_shows_the_pill_then_the_busy_vault_message_without_any_name(DialogChoice choice, bool saved)
    {
        using var ui = new UiThread();
        using var scene = new Scene();
        scene.OpenEncrypted(remember: false);
        var leaving = new TaskCompletionSource<bool>();
        var draft = new ClosingFlowTests.FakeView { Hang = leaving };
        scene.Drafts.Add(draft);
        var time = new ManualTime(ClosingFlowTests.Scene.Start);
        var closes = 0;
        var closing = new LeavingFlow(scene.Shell, () => scene.Drafts, time)
        {
            Locking = () => scene.Locking.Running,
            CloseWindow = () => closes++,
        };
        scene.Shell.Leaving = closing;

        // Le verrouillage attend une longue opération sur le coffre ; la croix, pendant ce temps.
        var locking = scene.Locking.LockAsync();
        Assert.IsFalse(closing.Request());
        PassTime(time, TimeSpan.FromSeconds(0.5));
        Assert.IsTrue(closing.IsWaiting, "la pastille, qui ne nomme rien, comme pour toute fermeture");
        PassTime(time, TimeSpan.FromSeconds(4.5));
        Assert.IsTrue(closing.IsDialogOpen, "à cinq secondes, le message du coffre occupé");
        Assert.AreEqual(
            ("Votre texte n'est pas encore enregistré", "kyfRev termine une autre opération sur le coffre, et se fermera ensuite.", "Revenir à la fiche", "Fermer sans enregistrer"),
            (closing.DialogTitle, closing.DialogMessage, closing.DialogReturn, closing.DialogClose));
        PassTime(time, TimeSpan.FromSeconds(4));
        Assert.AreEqual(1, draft.Leaves, "aucun essai derrière lui : les vues sont au verrouillage");
        Assert.IsFalse(locking.IsCompleted);

        if (choice != DialogChoice.None)
        {
            closing.Answer(choice);
            TestShell.Flush();
            Assert.IsFalse(closing.IsDialogOpen || closing.IsBusy);
            Assert.AreEqual(choice == DialogChoice.Secondary ? 1 : 0, closes);
            Assert.IsFalse(locking.IsCompleted, "le verrouillage continue");
        }
        if (!saved)
        {
            draft.Left.Add(new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.Refused));
        }
        draft.Hang = null;
        leaving.SetResult(saved);
        UiThread.Until(() => locking.IsCompleted);
        TestShell.Flush();

        Assert.AreEqual(saved, locking.Result);
        if (choice == DialogChoice.Primary)
        {
            Assert.AreEqual(0, closes, "revenu, kyfRev reste ouvert ; le coffre, lui, est verrouillé");
            Assert.IsInstanceOfType<UnlockPageViewModel>(scene.Shell.Current.Page);
            Assert.IsFalse(closing.Ended.Result);
        }
        else if (saved)
        {
            Assert.AreEqual(1, closes, "kyfRev se ferme, une fois");
            Assert.IsFalse(closing.IsDialogOpen, "plus aucun message sur l'écran de déverrouillage");
            Assert.IsTrue(closing.Ended.Result);
        }
        else
        {
            Assert.AreEqual(0, closes);
            Assert.IsTrue(closing.IsDialogOpen, "la fermeture reprend : le message dit ce qui reste");
            StringAssert.Contains(closing.DialogMessage, ClosingText.Isolated("Mitose"), StringComparison.Ordinal);
        }
    }

    /// <summary>Le temps passe, par dixièmes de seconde ; le fil de l'interface fait ce qui attendait après chacun.</summary>
    private static void PassTime(ManualTime time, TimeSpan duration)
    {
        TestShell.Flush();
        for (var left = duration; left > TimeSpan.Zero; left -= TimeSpan.FromMilliseconds(100))
        {
            time.Advance(left < TimeSpan.FromMilliseconds(100) ? left : TimeSpan.FromMilliseconds(100));
            TestShell.Flush();
        }
    }

    [STATestMethod]
    public void A_running_session_is_kept_to_be_resumed_after_the_lock()
    {
        using var ui = new UiThread();
        using var scene = new Scene();
        scene.OpenEncrypted(remember: false);
        var sessions = new MemorySessions();
        var saves = sessions.Saves;
        var session = new StudySession(scene.Vaults.Planned, new DateOnly(2026, 11, 7), [new SessionItem(ItemKind.Sheet, "a", "a"), new SessionItem(ItemKind.Sheet, "b", "b")], 0, 0, 0, 0, TimeSpan.Zero, true);
        var study = new StudySessionViewModel(session, sessions, TimeProvider.System, (_, _) => new HeldPage(), () => { }, () => { });
        study.Begin();
        scene.Shell.Navigate(new NavigationItem("seance", "Séance", "", int.MaxValue, study));

        var locking = scene.Locking.LockAsync();
        ((HeldPage)study.Current!).Finish(true);
        UiThread.Until(() => locking.IsCompleted);

        Assert.IsTrue(locking.Result);
        Assert.IsGreaterThan(saves, sessions.Saves, "la séance est gardée pour être reprise");
        Assert.IsNotNull(sessions.Kept);

        // Ce qui s'écrit sur l'élément en cours n'a pas pu être enregistré : la séance reste ouverte, et n'est pas gardée.
        var other = new StudySessionViewModel(session, sessions, TimeProvider.System, (_, _) => new HeldPage(), () => { }, () => { });
        other.Begin();
        var before = sessions.Saves;
        var leaving = other.LeaveAsync();
        ((HeldPage)other.Current!).Finish(false);
        UiThread.Until(() => leaving.IsCompleted);
        Assert.IsFalse(leaving.Result);
        Assert.AreEqual(before, sessions.Saves, "rien n'est gardé tant que l'élément n'est pas enregistré");
    }

    [STATestMethod]
    public void A_sheet_that_is_only_read_leaves_at_once()
    {
        using var ui = new UiThread();
        using var reading = new ReadingVault("Le texte de la fiche.", passage: false);
        var page = reading.Page();

        var leaving = page.LeaveAsync();
        UiThread.Until(() => leaving.IsCompleted);
        Assert.IsTrue(leaving.Result);
    }

    [STATestMethod]
    public void The_lock_command_and_its_search_entry_follow_the_vault()
    {
        var shell = new TestShell().Shell;
        shell.ShowWorkspace();
        Assert.IsFalse(shell.LockCommand.CanExecute(null), "un coffre en clair ne se verrouille pas");
        shell.PaletteQuery = "verrouiller";
        Assert.IsTrue(shell.HasNoResult);

        shell.CanLock = true;
        Assert.IsFalse(shell.LockCommand.CanExecute(null), "rien ne verrouille encore");
        var locked = 0;
        shell.Locking = () =>
        {
            locked++;
            return Task.CompletedTask;
        };
        shell.CanLock = false;
        shell.CanLock = true;
        Assert.IsTrue(shell.LockCommand.CanExecute(null));
        shell.PaletteQuery = "verrouiller";
        var entry = shell.PaletteResults.Single();
        Assert.AreEqual("Ctrl+Maj+L", entry.Detail);
        entry.Execute();
        Assert.AreEqual(1, locked);

        // Sur l'écran de déverrouillage d'un autre coffre, celui qui reste ouvert derrière se verrouille encore.
        shell.ShowUnlock(new object());
        Assert.IsTrue(shell.LockCommand.CanExecute(null));
        shell.PaletteQuery = "verrouiller";
        Assert.IsTrue(shell.HasNoResult, "sur l'écran de déverrouillage, la recherche ne le propose plus");
    }

    [TestMethod]
    public void The_delay_in_effect_is_kept_from_the_vault_minutes()
    {
        var delay = new LockDelay();
        Assert.IsNull(delay.Value, "sans coffre chiffré ouvert, l'inactivité ne verrouille rien");

        delay.Set(30);
        Assert.AreEqual(TimeSpan.FromMinutes(30), delay.Value);
        delay.Set(0);
        Assert.IsNull(delay.Value, "0 : jamais");
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => delay.Set(-1));
        Assert.IsNull(delay.Value);

        delay.Reset();
        Assert.AreEqual(AutoLock.DefaultDelay, delay.Value, "un coffre chiffré qui n'a pas pu dire le sien");
        delay.Clear();
        Assert.IsNull(delay.Value, "le coffre verrouillé, ou un coffre en clair");
    }

    [STATestMethod]
    public void A_secret_is_copied_out_of_the_clipboard_history_and_the_cloud()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => SecretClipboard.DataOf(null!));

        var data = SecretClipboard.DataOf("AAAA-BBBB");

        Assert.AreEqual("AAAA-BBBB", data.GetText(System.Windows.TextDataFormat.UnicodeText));
        foreach (var format in new[] { SecretClipboard.ExcludeFromMonitors, SecretClipboard.CanIncludeInHistory, SecretClipboard.CanUploadToCloud })
        {
            Assert.IsTrue(data.GetDataPresent(format), format);
            var value = Assert.IsInstanceOfType<System.IO.MemoryStream>(data.GetData(format));
            CollectionAssert.AreEqual(new byte[4], value.ToArray(), $"{format} : un DWORD à 0");
        }
    }

    [STATestMethod]
    public void Idleness_locks_after_the_delay_and_leaving_the_computer_locks_at_once()
    {
        using var ui = new UiThread();
        var presence = new FakePresence();
        var locks = 0;
        TimeSpan? delay = TimeSpan.FromMinutes(15);
        using var auto = new AutoLock(presence, () => delay, () =>
        {
            locks++;
            return Task.FromResult(true);
        });
        auto.Start();

        presence.Idle = TimeSpan.FromMinutes(14);
        Assert.IsFalse(Run(auto.CheckAsync()));
        presence.Idle = TimeSpan.FromMinutes(15);
        Assert.IsTrue(Run(auto.CheckAsync()));
        Assert.AreEqual(1, locks);

        // Jamais sur l'inactivité : le départ verrouille toujours.
        delay = null;
        presence.Idle = TimeSpan.FromHours(3);
        Assert.IsFalse(Run(auto.CheckAsync()));
        presence.Leave();
        UiThread.Until(() => locks == 2);

        auto.Dispose();
        presence.Leave();
        TestShell.Flush();
        Assert.AreEqual(2, locks, "arrêté, il ne verrouille plus");
        Assert.ThrowsExactly<ArgumentNullException>(() => new AutoLock(null!, () => delay, () => Task.FromResult(true)));
        Assert.ThrowsExactly<ArgumentNullException>(() => new AutoLock(presence, null!, () => Task.FromResult(true)));
        Assert.ThrowsExactly<ArgumentNullException>(() => new AutoLock(presence, () => delay, null!));
    }

    [STATestMethod]
    public void Leaving_during_an_opening_locks_as_soon_as_it_can_unless_the_user_came_back()
    {
        using var ui = new UiThread();
        var presence = new FakePresence();
        var now = 1_000_000L;
        var canLock = false;
        var locks = 0;
        using var auto = new AutoLock(presence, () => null, () =>
        {
            if (canLock)
            {
                locks++;
            }
            return Task.FromResult(canLock);
        }, clock: () => now);

        // L'utilisateur s'en va pendant une ouverture : rien ne se verrouille encore, le départ reste dû.
        presence.Leave();
        TestShell.Flush();
        Assert.AreEqual(0, locks);
        now += 60_000;
        presence.Idle = TimeSpan.FromMinutes(1);
        canLock = true;
        Assert.IsTrue(Run(auto.CheckAsync()), "l'ouverture finie, le coffre se verrouille");
        Assert.AreEqual(1, locks);
        Assert.IsFalse(Run(auto.CheckAsync()), "le départ ne compte qu'une fois");

        // Revenu entre-temps (une saisie depuis le départ), il n'est plus dû.
        canLock = false;
        presence.Leave();
        TestShell.Flush();
        now += 60_000;
        presence.Idle = TimeSpan.FromSeconds(5);
        canLock = true;
        Assert.IsFalse(Run(auto.CheckAsync()));
        Assert.AreEqual(1, locks);
    }

    [STATestMethod]
    public void The_timer_looks_at_idleness_on_its_own()
    {
        using var ui = new UiThread();
        var presence = new FakePresence { Idle = TimeSpan.FromHours(1) };
        var locks = 0;
        using var auto = new AutoLock(presence, () => TimeSpan.FromMinutes(15), () =>
        {
            locks++;
            return Task.FromResult(true);
        }, Dispatcher.CurrentDispatcher);
        auto.Start();
        UiThread.Until(() => locks > 0, AutoLock.CheckInterval + TimeSpan.FromSeconds(10));
    }

    private static bool Run(Task<bool> task)
    {
        UiThread.Until(() => task.IsCompleted);
        return task.Result;
    }

    /// <summary>Une page qui s'arrête sur une erreur en finissant, tout de suite ou un peu plus tard.</summary>
    private sealed class FailingPage(bool synchronously) : ILeaving
    {
        /// <summary>Ce que dit l'erreur : le titre d'une fiche, qui ne doit aller nulle part.</summary>
        public const string Secret = "Titre d'une fiche chiffrée";

        public Task<bool> LeaveAsync() => synchronously ? throw new InvalidOperationException(Secret) : FailAsync();

        private static async Task<bool> FailAsync()
        {
            await Task.Yield();
            throw new InvalidOperationException(Secret);
        }
    }

    /// <summary>Une page qui finit ce qu'elle a en cours quand l'essai le dit.</summary>
    private sealed class HeldPage : ILeaving
    {
        private readonly TaskCompletionSource<bool> _done = new();

        public HeldPage()
        {
        }

        /// <summary>Une page qui a déjà fini.</summary>
        public HeldPage(bool saved)
        {
            _done.SetResult(saved);
        }

        public Task<bool> LeaveAsync() => _done.Task;

        public void Finish(bool saved) => _done.TrySetResult(saved);
    }

    /// <summary>Une vue qui cherche : l'essai sait quand on l'arrête, et combien de fois elle repart.</summary>
    private sealed class StoppableSearch : IStopsSearch, IDisposable
    {
        public ManualResetEventSlim Stopped { get; } = new();

        public int Stops { get; private set; }

        public int Resumes { get; private set; }

        public void StopSearch()
        {
            Stops++;
            Stopped.Set();
        }

        public void ResumeSearch() => Resumes++;

        public void Dispose() => Stopped.Dispose();
    }

    private sealed class FakePresence : IUserPresence
    {
        public event EventHandler? Away;

        public TimeSpan Idle { get; set; }

        public void Leave() => Away?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Un coffre chiffré prévu (mode portable), la coquille, et le verrouillage assemblé comme sur le poste.</summary>
    internal sealed class Scene : IDisposable
    {
        public Scene(TimeProvider? time = null)
        {
            Vaults = new TestVaults(AppMode.Portable);
            Shell = new TestShell().Shell;
            Locking = new VaultLocking(
                Shell,
                Vaults.App.Vaults,
                Vaults.Picker,
                () =>
                {
                    Forgotten++;
                    Order.Add("oubli");
                },
                () =>
                {
                    Changes++;
                    Shell.ShowWorkspace();
                },
                () => Drafts,
                () => Order.Add($"début : {(Shell.Current.Page is UnlockPageViewModel ? "l'écran" : "les vues")}, le coffre {(Vaults.App.Vaults.State().Vault is null ? "fermé" : "ouvert")}"),
                () => Searches)
            {
                Report = Reported.Add,
                Time = time ?? TimeProvider.System,
                Idle = () => Idle,
            };
            Shell.Locking = Locking.LockAsync;
        }

        public TestVaults Vaults { get; }

        public ShellViewModel Shell { get; }

        public VaultLocking Locking { get; }

        /// <summary>Le temps depuis la dernière saisie de l'utilisateur ; aucune, sauf si l'essai le dit.</summary>
        public TimeSpan Idle { get; set; } = TimeSpan.FromHours(1);

        public int Forgotten { get; private set; }

        /// <summary>Le début du verrouillage, puis l'oubli, dans l'ordre où ils arrivent.</summary>
        public List<string> Order { get; } = [];

        public int Changes { get; private set; }

        /// <summary>Les vues non affichées qui gardent un brouillon.</summary>
        public List<ILeaving> Drafts { get; } = [];

        /// <summary>Les vues dont une recherche peut tenir le coffre.</summary>
        public List<IStopsSearch> Searches { get; } = [];

        /// <summary>Ce que le verrouillage a consigné au journal.</summary>
        public List<string> Reported { get; } = [];

        /// <summary>Le coffre prévu, chiffré et déverrouillé ; l'espace de travail affiché.</summary>
        public void OpenEncrypted(bool remember)
        {
            if (!File.Exists(Path.Combine(Vaults.Planned, "kyfrev-chiffre.json")))
            {
                Vaults.CreateEncryptedVault(Vaults.Planned);
            }
            Assert.AreEqual(Vaults.Planned, Vaults.App.Vaults.Unlock(Vaults.Planned, VaultSecret.Password(TestVaults.Password), remember).Vault);
            Shell.ShowWorkspace();
            Shell.CanLock = Vaults.App.Vaults.State().Encrypted;
        }

        public void Dispose() => Vaults.Dispose();
    }
}
