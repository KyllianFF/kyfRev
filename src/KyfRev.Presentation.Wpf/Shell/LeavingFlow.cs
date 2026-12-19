using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>
/// La fermeture de kyfRev (la croix, Alt+F4, « Quitter » de la barre d'état, une mise à jour), quand quelque chose n'est pas
/// enregistré (rangée 60, lot 1) : rien ne se perd sans que kyfRev le dise.
/// <list type="number">
/// <item>Chaque vue qui écrit finit ce qu'elle a en cours (<see cref="ILeaving"/>) : la page affichée, puis celles qui gardent un
/// brouillon hors de l'écran. Tout est enregistré : la fenêtre se ferme, sans rien montrer.</item>
/// <item>Au bout d'une demi-seconde, la pastille « Enregistrement avant de fermer… » paraît, la saisie s'arrête
/// (<see cref="ShellViewModel.IsLeaving"/>).</item>
/// <item>Tant que tout ce qui reste est tenu par un autre programme, kyfRev réessaie, cinq secondes au plus ; toute autre cause
/// donne le message tout de suite. Un seul essai à la fois : le message vient à cinq secondes même si l'essai dure, et nomme alors
/// tout ce que disent les vues, celles que l'essai n'a pas encore vues comprises.</item>
/// <item>Le message présente d'abord ce qui reste sur la page affichée, puis ce qui demande un choix, un à la fois, puis ce qui
/// attend. Message ouvert : un essai toutes les deux secondes pour ce qui peut passer seul (fichier tenu, disque plein, coffre
/// introuvable, coffre occupé) ; kyfRev se ferme dès que tout est enregistré. Pour le reste, il attend le choix.</item>
/// <item>« Revenir » (Entrée, Échap) garde kyfRev ouvert et ramène à l'élément, même depuis une autre vue. « Fermer » laisse ce que
/// le message nomme : une fiche modifiée ailleurs met d'abord le texte d'ici dans son historique, et si c'est impossible, kyfRev
/// reste ouvert et le dit ; puis vient l'élément suivant. Une vue dont on a tout laissé n'est plus attendue. Le message venu à
/// l'échéance ne disait que ce que l'on savait : tout laissé, un essai entier passe encore avant de fermer.</item>
/// </list>
/// Demandée pendant un verrouillage du coffre, la fermeture attend sa fin, sous la pastille : verrouillé, kyfRev se ferme sans
/// rien montrer d'autre ; resté ouvert, la fermeture reprend. S'il dure au-delà de cinq secondes, le message du coffre occupé
/// s'ouvre, sans aucun nom. Quand Windows ferme la session, c'est la même fermeture, bornée à trois secondes
/// (<see cref="SaveBeforeSessionEnds"/>) : rien ne s'ouvre et la fenêtre ne se ferme pas d'elle-même tant que Windows attend la
/// réponse ; retenu, le message s'ouvre ensuite (<see cref="ShowRefused"/>).
/// Jusqu'au lot 3, rien n'est gardé à part : kyfRev reste ouvert à chaque échec, et le dit. Ni le nom ni la raison de ce qui
/// reste ne vont au journal. Une erreur imprévue, d'une vue ou de la fermeture elle-même, va au journal (sa nature et l'endroit du
/// code) et devient un refus sans nom : le message et « Fermer » restent toujours là.
/// </summary>
public sealed partial class LeavingFlow : ObservableObject
{
    /// <summary>Après ce temps d'essais, la pastille paraît et la saisie s'arrête.</summary>
    public static readonly TimeSpan PillDelay = TimeSpan.FromSeconds(0.5);

    /// <summary>Le temps laissé à un autre programme pour rendre un fichier, avant le message ; et à une vue pour garder sa version.</summary>
    public static readonly TimeSpan HeldPatience = TimeSpan.FromSeconds(5);

    /// <summary>Entre deux essais, avant le message, quand un autre programme tient encore un fichier.</summary>
    public static readonly TimeSpan HeldPause = TimeSpan.FromSeconds(0.5);

    /// <summary>Entre deux essais, message ouvert, pour ce qui peut passer seul.</summary>
    public static readonly TimeSpan RetryGap = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Le temps laissé aux éditeurs web pour se cacher derrière leur image avant le message : celui de leur image (une seconde),
    /// et un peu plus. Passé ce temps, la page entière se cache, et le message se voit, même par-dessus un éditeur figé.
    /// </summary>
    public static readonly TimeSpan PagePatience = TimeSpan.FromSeconds(1.1);

    /// <summary>À l'arrêt de Windows, le temps d'un dernier essai : Windows n'attend guère plus.</summary>
    public static readonly TimeSpan SessionPatience = TimeSpan.FromSeconds(3);

    /// <summary>Le rythme auquel on regarde si la page s'est cachée.</summary>
    private static readonly TimeSpan PageLook = TimeSpan.FromMilliseconds(50);

    private readonly ShellViewModel _shell;
    private readonly Func<IEnumerable<ILeaving>> _drafts;
    private readonly TimeProvider _time;
    private readonly Func<bool> _vaultBusy;

    /// <summary>Le numéro de la fermeture en cours : une attente ou un essai lancé pour une autre ne touche plus à rien.</summary>
    private int _run;

    /// <summary>L'essai en cours, ou le dernier ; jamais deux à la fois.</summary>
    private Task<IReadOnlyList<Pending>>? _attempt;

    /// <summary>La fermeture pour laquelle <see cref="_attempt"/> a été lancé.</summary>
    private int _attemptRun = -1;

    /// <summary>Ce que le dernier essai de cette fermeture a laissé, ou ce que le message a nommé à l'échéance.</summary>
    private IReadOnlyList<Pending> _last = [];

    /// <summary>
    /// <see cref="_last"/> vient d'un essai fini : il dit tout ce qui reste. Faux quand il a été composé à l'échéance, l'essai
    /// durant encore : kyfRev ne se ferme pas sur lui.
    /// </summary>
    private bool _lastIsWhole;

    /// <summary>Ce que l'essai en cours a déjà trouvé, vue après vue.</summary>
    private readonly List<Pending> _partial = [];

    /// <summary>Les vues que l'essai en cours n'a pas encore vues.</summary>
    private readonly List<ILeaving> _unvisited = [];

    /// <summary>La vue que l'essai en cours attend.</summary>
    private ILeaving? _working;

    /// <summary>
    /// La fermeture de l'essai à qui sont <see cref="_partial"/>, <see cref="_unvisited"/> et <see cref="_working"/> : un essai
    /// d'avant qui finit ne dit rien de celle-ci.
    /// </summary>
    private int _stateRun = -1;

    /// <summary>Ce qu'on a choisi de laisser, et qui s'est laissé : la vue, la sorte et le nom, quelle qu'en soit la cause.</summary>
    private readonly HashSet<(ILeaving View, UnsavedKind Kind, string Name)> _accepted = [];

    /// <summary>Les vues dont on a laissé tout ce que le message nommait : un essai ne les attend plus, et ne leur demande plus rien.</summary>
    private readonly HashSet<ILeaving> _released = [];

    /// <summary>
    /// Les vues à qui cette fermeture a déjà demandé de finir : ce qu'elles disent est sûr. Une vue qu'aucun essai n'a encore vue
    /// n'est jamais relâchée : ce qu'elle annonce n'est que ce qu'elle savait, et l'essai entier lui demandera de finir.
    /// </summary>
    private readonly HashSet<ILeaving> _visited = [];

    /// <summary>Le message ouvert est celui d'un verrouillage qui dure : il ne nomme rien, et ses réponses ne demandent rien aux vues.</summary>
    private bool _lockShown;

    /// <summary>Le verrouillage que la fermeture attend, s'il dure encore.</summary>
    private Task<bool>? _lockWait;

    /// <summary>« Fermer » est en cours : ce que le message nommait se laisse, puis vient la suite ; aucun autre essai ne s'y mêle.</summary>
    private bool _answering;

    /// <summary>Se termine quand, Windows attendant la réponse, il n'y a plus qu'un message à montrer : l'attente s'arrête.</summary>
    private TaskCompletionSource? _sessionShown;

    /// <summary>Se termine à chaque vue laissée : l'essai qui l'attendait passe à la suivante.</summary>
    private TaskCompletionSource _releasing = new();

    /// <summary>Ce qu'on a choisi de laisser, mais qui n'a pas pu se garder (une fiche tenue) : la cause du refus remplace la sienne.</summary>
    private readonly Dictionary<Pending, Unsaved> _settingAside = [];

    /// <summary>La mise de côté en cours, qu'un nouvel essai reprend au lieu d'en lancer une autre.</summary>
    private (Pending Pending, Task<Unsaved?> Task)? _letting;

    /// <summary>Ce qui attend qu'on revienne : un fichier Markdown reçu d'un second lancement.</summary>
    private readonly List<Action> _deferred = [];

    /// <summary>Les erreurs déjà consignées pendant cette fermeture : chacune ne l'est qu'une fois.</summary>
    private readonly HashSet<string> _told = [];

    /// <summary>L'élément que nomme le message ouvert.</summary>
    private Pending? _shown;

    /// <summary>Ce que le message ouvert couvre : l'élément nommé, et ceux qu'il compte.</summary>
    private IReadOnlyList<Pending> _shownGroup = [];

    /// <summary>La fermeture dont les essais de deux secondes tournent ; aucune : -1.</summary>
    private int _retrying = -1;

    private TaskCompletionSource<bool> _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>La fermeture de kyfRev, sur la coquille <paramref name="shell"/>.</summary>
    /// <param name="shell">La coquille : sa page affichée finit la première.</param>
    /// <param name="drafts">Les vues, hors de la page affichée, qui peuvent garder un brouillon à enregistrer ; rien : aucune.</param>
    /// <param name="time">L'horloge des délais ; rien : celle du système.</param>
    /// <param name="vaultBusy">Une opération tient le coffre (<c>VaultHost.IsBusy</c>) ; rien : jamais.</param>
    public LeavingFlow(ShellViewModel shell, Func<IEnumerable<ILeaving>>? drafts = null, TimeProvider? time = null, Func<bool>? vaultBusy = null)
    {
        ArgumentNullException.ThrowIfNull(shell);
        _shell = shell;
        _drafts = drafts ?? (() => []);
        _time = time ?? TimeProvider.System;
        _vaultBusy = vaultBusy ?? (() => false);
        _ended.SetResult(false);
    }

    /// <summary>Une fermeture est en cours : de la demande à la fermeture de la fenêtre, ou au retour.</summary>
    public bool IsBusy { get; private set; }

    /// <summary>La fermeture a abouti : la fenêtre peut se fermer sans rien redemander.</summary>
    public bool MayClose { get; private set; }

    /// <summary>La fin de la dernière fermeture demandée : vrai si kyfRev se ferme, faux s'il reste ouvert.</summary>
    public Task<bool> Ended => _ended.Task;

    /// <summary>
    /// La dernière fermeture s'est arrêtée parce que le coffre se verrouillait (<see cref="Abandon"/>) : aucun texte ne l'a
    /// retenue, et rien ne le dit.
    /// </summary>
    public bool EndedByLock { get; private set; }

    /// <summary>La pastille « Enregistrement avant de fermer… » : la saisie est arrêtée, et aucun message n'est ouvert.</summary>
    public bool IsWaiting => IsBusy && _shell.IsLeaving && !IsDialogOpen;

    /// <summary>Le message est ouvert.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWaiting))]
    public partial bool IsDialogOpen { get; private set; }

    /// <summary>Son titre.</summary>
    [ObservableProperty]
    public partial string DialogTitle { get; private set; } = string.Empty;

    /// <summary>Sa phrase.</summary>
    [ObservableProperty]
    public partial string DialogMessage { get; private set; } = string.Empty;

    /// <summary>Son bouton plein : « Revenir à la fiche »…</summary>
    [ObservableProperty]
    public partial string DialogReturn { get; private set; } = string.Empty;

    /// <summary>Son bouton écarté : « Fermer sans enregistrer »…</summary>
    [ObservableProperty]
    public partial string DialogClose { get; private set; } = string.Empty;

    /// <summary>
    /// La page entière est cachée : un éditeur web ne s'est pas caché à temps derrière son image, et sa fenêtre, toujours au premier
    /// plan, aurait gardé le message derrière elle.
    /// </summary>
    [ObservableProperty]
    public partial bool IsPageHidden { get; private set; }

    /// <summary>
    /// Windows attend la réponse de kyfRev pour fermer la session (<see cref="BeginSessionEnd"/>) : aucun message ne s'ouvre, et
    /// la fenêtre ne se ferme pas d'elle-même ; Windows, ou la fenêtre, s'en chargent. Retenu, le message s'ouvre ensuite
    /// (<see cref="ShowRefused"/>).
    /// </summary>
    public bool AnswersWindows { get; private set; }

    /// <summary>Ce qui ferme la fenêtre pour de bon, la fermeture acceptée (la fenêtre le donne) ; jamais depuis sa propre fermeture.</summary>
    public Action? CloseWindow { get; set; }

    /// <summary>Ce qui ramène la fenêtre devant, cachée dans la barre d'état ou réduite, au moment du message.</summary>
    public Action? Summon { get; set; }

    /// <summary>Une fenêtre native (un éditeur web) se montre encore sur la page (la fenêtre le donne) ; rien : jamais.</summary>
    public Func<bool>? ShowsNativeWindow { get; set; }

    /// <summary>
    /// Consigne une erreur imprévue pendant la fermeture : sa nature et l'endroit du code, jamais le message, qui peut nommer une
    /// fiche chiffrée ; chaque sorte d'erreur une fois par fermeture ; rien : elle n'est pas consignée.
    /// </summary>
    public Action<string>? Report { get; init; }

    /// <summary>
    /// Le verrouillage du coffre en cours, s'il y en a un (<c>VaultLocking.Running</c>), vrai à sa fin s'il a verrouillé : une
    /// fermeture demandée pendant ce temps attend sa fin ; rien : aucun.
    /// </summary>
    public Func<Task<bool>?>? Locking { get; init; }

    /// <summary>kyfRev reste ouvert : on est revenu. La croix cache de nouveau kyfRev dans la barre d'état, si c'est le réglage.</summary>
    public event EventHandler? Kept;

    /// <summary>La fermeture est réglée : kyfRev se ferme, ou reste ouvert. Un arrêt de Windows retenu ne l'est plus.</summary>
    public event EventHandler? Settled;

    /// <summary>
    /// La fenêtre va se fermer : chaque vue finit ce qu'elle a en cours. Vrai si tout est déjà enregistré : la fenêtre se ferme
    /// tout de suite. Faux sinon, la fermeture annulée : la suite se déroule d'elle-même, et ferme la fenêtre par
    /// <see cref="CloseWindow"/>, ou la garde ouverte. Faux aussi, sans rien faire, pendant une fermeture déjà en cours.
    /// </summary>
    public bool Request()
    {
        if (IsBusy)
        {
            return false;
        }
        var run = ++_run;
        MayClose = false;
        IsBusy = true;
        EndedByLock = false;
        _ended = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _accepted.Clear();
        _settingAside.Clear();
        _told.Clear();
        _released.Clear();
        _visited.Clear();
        _lockShown = false;
        _lockWait = null;
        AnswersWindows = false;
        _letting = null;
        _last = [];
        _lastIsWhole = false;
        _shown = null;
        _shownGroup = [];
        if (Locking?.Invoke() is { IsCompleted: false } locking)
        {
            _ = GuardAsync(run, AfterLockAsync(run, locking));
            _ = CoverLaterAsync(run);
            return false;
        }
        var attempt = Attempt(run);
        if (attempt.IsCompletedSuccessfully && Remaining(attempt.Result).Count == 0)
        {
            Finish(closeWindow: false);
            return true;
        }
        _ = GuardAsync(run, WaitAsync(run, attempt));
        _ = CoverLaterAsync(run);
        return false;
    }

    /// <summary>Le message s'est fermé : « Revenir » (le bouton plein, Entrée, Échap) ou « Fermer » (le bouton écarté).</summary>
    public void Answer(DialogChoice choice)
    {
        if (!IsBusy || !IsDialogOpen || _shown is not { } shown)
        {
            return;
        }
        IsDialogOpen = false;
        if (_lockShown)
        {
            // Un verrouillage qui dure : « Revenir » garde kyfRev ouvert, le verrouillage continue ; « Fermer » ferme, et la
            // fermeture du coffre attendra la fin de l'écriture en cours.
            _lockShown = false;
            if (choice == DialogChoice.Secondary)
            {
                Finish(closeWindow: true);
            }
            else
            {
                Stop(byLock: false);
            }
            return;
        }
        _ = GuardAsync(_run, choice == DialogChoice.Secondary ? LetGoAsync(_run, shown) : ReturnAsync(shown));
    }

    /// <summary>
    /// Le coffre se verrouille pendant que le message attend : la fermeture s'arrête, comme « Revenir » sans rien rouvrir. kyfRev
    /// reste ouvert, une mise à jour prévue reste pour la prochaine fermeture, sans avis (<see cref="EndedByLock"/>), et le
    /// verrouillage fait ce qu'il fait d'habitude.
    /// </summary>
    public void Abandon() => Stop(byLock: true);

    /// <summary>La fermeture s'arrête là, kyfRev reste ouvert : par un verrouillage, ou en dernier recours, sur une erreur.</summary>
    private void Stop(bool byLock)
    {
        if (IsBusy)
        {
            _run++;
            EndedByLock = byLock;
            Keep();
            _deferred.Clear();
        }
    }

    /// <summary>
    /// La fermeture demandée pendant un verrouillage du coffre : il enregistre ou abandonne ce qui s'écrit, puis l'écran de
    /// déverrouillage remplace les vues. La pastille paraît comme d'habitude : elle ne nomme rien. Le verrouillage dure-t-il
    /// encore à l'échéance (une longue opération tient le coffre), le message du coffre occupé s'ouvre, sans aucun nom.
    /// Verrouillé avant la réponse, kyfRev se ferme sans rien montrer d'autre ; le coffre resté ouvert, la fermeture reprend
    /// comme d'habitude.
    /// </summary>
    private async Task AfterLockAsync(int run, Task<bool> locking)
    {
        _lockWait = locking;
        if (!locking.IsCompleted)
        {
            await Task.WhenAny(locking, Task.Delay(HeldPatience, _time)).ConfigureAwait(true);
        }
        if (run != _run)
        {
            return;
        }
        if (!locking.IsCompleted)
        {
            await ShowLockAsync(run, locking).ConfigureAwait(true);
            await Task.WhenAny(locking).ConfigureAwait(true);
            if (run != _run)
            {
                return;
            }
            _lockShown = false;
            IsDialogOpen = false;
        }
        _lockWait = null;
        if (locking.IsCompletedSuccessfully && await locking.ConfigureAwait(true))
        {
            Finish(closeWindow: true);
            return;
        }
        await WaitAsync(run, Attempt(run)).ConfigureAwait(true);
    }

    /// <summary>
    /// Le message d'un verrouillage qui dure : « Votre texte n'est pas encore enregistré », la phrase du coffre occupé, et le
    /// bouton de retour de la page affichée, sans nom ; aucun essai ne part derrière lui, les vues sont au verrouillage.
    /// </summary>
    private async Task ShowLockAsync(int run, Task locking)
    {
        Cover();
        if (!AnswersWindows)
        {
            await ClearPageAsync(run).ConfigureAwait(true);
        }
        if (run != _run || locking.IsCompleted)
        {
            return;
        }
        var kind = _shell.Current.Page is ILeaving page ? KindOf(page) : UnsavedKind.Sheet;
        _lockShown = true;
        Present([new Pending(Nowhere.Instance, new Unsaved(kind, string.Empty, UnsavedCause.Busy))]);
        Open();
    }

    /// <summary>
    /// Pendant une fermeture, garde ce qu'il faudra faire si l'on revient (un fichier reçu d'un second lancement) ; faux, rien
    /// n'étant en cours, si c'est à faire tout de suite.
    /// </summary>
    public bool Defer(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (!IsBusy)
        {
            return false;
        }
        _deferred.Add(action);
        return true;
    }

    /// <summary>
    /// Windows demande s'il peut fermer la session : la fermeture commence, ou continue, sans rien attendre. Vrai si rien ne reste
    /// à enregistrer : elle est finie, la fenêtre peut se fermer. Jusqu'à la réponse (<see cref="AnswersWindows"/>), rien ne
    /// s'ouvre et la fenêtre ne se ferme pas d'elle-même.
    /// </summary>
    public bool BeginSessionEnd()
    {
        // Rien d'asynchrone n'a encore tourné : la retenue est en place avant la moindre suite de la fermeture.
        var nothingLeft = !IsBusy && Request();
        AnswersWindows = true;
        return nothingLeft;
    }

    /// <summary>
    /// Windows ferme la session : la fermeture en cours a <see cref="SessionPatience"/> pour finir, le fil de l'interface tournant
    /// pendant ce temps, une fiche tenue réessayée comme d'habitude ; une fermeture qui a déjà dit ce qui reste essaie une fois de
    /// plus. Vrai si tout est enregistré, ou laissé comme on l'a choisi : la fermeture est finie, et la fenêtre peut se fermer.
    /// Faux sinon : elle reste en cours, sans message, jusqu'à <see cref="ShowRefused"/>. L'attente s'arrête dès qu'il n'y a plus
    /// qu'un message à montrer.
    /// </summary>
    public bool SaveBeforeSessionEnds()
    {
        if (BeginSessionEnd())
        {
            return true;
        }
        var ended = Ended;
        if (IsBusy && !ended.IsCompleted)
        {
            var shown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _sessionShown = shown;
            if (_shown is not null && !_answering && _lockWait is not { IsCompleted: false })
            {
                _ = GuardAsync(_run, TryAgainAsync(_run));
            }
            PumpUntil(Task.WhenAny(ended, shown.Task));
            _sessionShown = null;
        }
        return !IsBusy && MayClose;
    }

    /// <summary>
    /// Un essai de plus, pour une fermeture qui a déjà dit ce qui reste : ce qui a pu passer depuis s'enregistre, et ce qu'on a
    /// choisi de laisser sans avoir pu le garder se garde, si c'est possible maintenant.
    /// </summary>
    private async Task TryAgainAsync(int run)
    {
        var left = await Attempt(run).ConfigureAwait(true);
        if (run != _run)
        {
            return;
        }
        _ = Took(left);
        await SetAsideAgainAsync(run, left).ConfigureAwait(true);
        if (run != _run)
        {
            return;
        }
        var remaining = Remaining(left);
        if (remaining.Count == 0)
        {
            Finish(closeWindow: true);
            return;
        }
        Present(remaining);
        Open();
    }

    /// <summary>
    /// Le fil de l'interface tourne, sans rendre la main, jusqu'à ce que <paramref name="done"/> finisse, ou
    /// <see cref="SessionPatience"/> au plus : Windows attend la réponse.
    /// </summary>
    private void PumpUntil(Task done)
    {
        var dispatcher = Dispatcher.CurrentDispatcher;
        var frame = new DispatcherFrame();
        void Stop() => dispatcher.BeginInvoke(DispatcherPriority.Send, () => frame.Continue = false);
        using var limit = _time.CreateTimer(_ => Stop(), null, SessionPatience, Timeout.InfiniteTimeSpan);
        _ = done.ContinueWith(_ => Stop(), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        Dispatcher.PushFrame(frame);
    }

    /// <summary>
    /// Windows est retenu, la réponse rendue : le message s'ouvre sur ce qui reste, et ce qui peut passer seul est réessayé toutes
    /// les deux secondes. Enregistré entre-temps, la fenêtre se ferme ; revenu entre-temps, rien ne s'ouvre.
    /// </summary>
    public void ShowRefused()
    {
        AnswersWindows = false;
        if (!IsBusy)
        {
            if (MayClose)
            {
                CloseWindow?.Invoke();
            }
            return;
        }
        if (IsDialogOpen)
        {
            Summon?.Invoke();
            return;
        }
        var run = _run;
        _ = GuardAsync(run, _lockWait is { IsCompleted: false } locking ? ShowLockAsync(run, locking) : ShowAsync(run, AtDeadline()));
    }

    /// <summary>
    /// Le tour de Windows est fini, et la session continue : la fermeture redevient celle de la croix. Une fermeture finie pour
    /// Windows ne vaut plus : la prochaine croix redemande tout.
    /// </summary>
    public void SessionGoesOn()
    {
        AnswersWindows = false;
        if (!IsBusy)
        {
            MayClose = false;
        }
    }

    /// <summary>La saisie s'arrête au bout d'une demi-seconde, si la fermeture n'est pas finie.</summary>
    private async Task CoverLaterAsync(int run)
    {
        await Task.Delay(PillDelay, _time).ConfigureAwait(true);
        if (run == _run && IsBusy)
        {
            Cover();
        }
    }

    private void Cover()
    {
        if (!_shell.IsLeaving)
        {
            _shell.IsLeaving = true;
            OnPropertyChanged(nameof(IsWaiting));
        }
    }

    /// <summary>Avant le message : les essais, tant que tout ce qui reste est tenu par un autre programme.</summary>
    private async Task WaitAsync(int run, Task<IReadOnlyList<Pending>> attempt)
    {
        // Jamais pendant la fermeture de la fenêtre elle-même : ce qui suit peut la ramener devant.
        await Task.Yield();
        var deadline = _time.GetUtcNow() + HeldPatience;
        while (run == _run)
        {
            var left = await UntilAsync(attempt, deadline - _time.GetUtcNow()).ConfigureAwait(true);
            if (run != _run)
            {
                return;
            }
            if (left is null)
            {
                await ShowAsync(run, AtDeadline()).ConfigureAwait(true);
                return;
            }
            var remaining = Took(left);
            if (remaining.Count == 0)
            {
                Finish(closeWindow: true);
                return;
            }
            var now = _time.GetUtcNow();
            if (now >= deadline || remaining.Any(pending => Said(pending).Cause != UnsavedCause.Held))
            {
                await ShowAsync(run, remaining).ConfigureAwait(true);
                return;
            }
            await Task.Delay(HeldPause < deadline - now ? HeldPause : deadline - now, _time).ConfigureAwait(true);
            // Le message ouvert entre-temps (Windows retenu) : ses propres essais prennent la suite.
            if (run != _run || IsDialogOpen)
            {
                return;
            }
            if (_time.GetUtcNow() >= deadline)
            {
                // L'échéance : le message dit ce que le dernier essai a trouvé, sans en lancer un qu'il n'attendrait pas.
                await ShowAsync(run, Remaining(_last)).ConfigureAwait(true);
                return;
            }
            attempt = Attempt(run);
        }
    }

    /// <summary>Ce qu'a laissé l'essai, ou rien s'il dure encore au bout de <paramref name="patience"/>.</summary>
    private async Task<IReadOnlyList<Pending>?> UntilAsync(Task<IReadOnlyList<Pending>> attempt, TimeSpan patience)
    {
        if (!attempt.IsCompleted && patience > TimeSpan.Zero)
        {
            // L'attente restante s'éteint d'elle-même à son terme : l'arrêter plus tôt passerait par un autre fil pour rien.
            await Task.WhenAny(attempt, Task.Delay(patience, _time)).ConfigureAwait(true);
        }
        return attempt.IsCompleted ? await attempt.ConfigureAwait(true) : null;
    }

    /// <summary>
    /// L'échéance, l'essai durant encore. Un essai a-t-il déjà abouti, le message dit ce qu'il a trouvé : une fiche tenue reste une
    /// fiche tenue, même si le coffre est occupé à l'écrire. Sinon, ce que l'on sait (<see cref="Compose"/>).
    /// </summary>
    private List<Pending> AtDeadline() => _lastIsWhole ? Remaining(_last) : Compose();

    /// <summary>Ce qu'a laissé un essai fini, qui dit tout ce qui reste ; et ce qu'il en reste à dire.</summary>
    private List<Pending> Took(IReadOnlyList<Pending> left)
    {
        _last = left;
        _lastIsWhole = true;
        return Remaining(left);
    }

    /// <summary>
    /// Ce que l'on sait pendant que l'essai dure : ce qu'il a déjà trouvé, ce que dit la vue qu'il attend, et ce que disent celles
    /// qu'il n'a pas encore vues. Si une autre opération tient le coffre, c'est elle que la vue attendue attend, et le message le dit.
    /// Un essai d'une fermeture d'avant finit encore : ce que disent les vues d'aujourd'hui, une à une. Ce relevé n'est jamais tout :
    /// une vue ne dit parfois ce qui lui reste qu'en finissant, et kyfRev ne se ferme pas sur lui.
    /// </summary>
    private List<Pending> Compose()
    {
        var busy = TryRead(_vaultBusy, out var holding) && holding;
        var current = _stateRun == _run;
        var working = _working;
        var known = current ? new List<Pending>(_partial) : [];
        if (working is { } view && !_released.Contains(view))
        {
            var said = TryRead(() => view.Unsaved, out var items) && items.Count > 0 ? items : [Nameless(view, UnsavedCause.Refused)];
            known.AddRange(said.Select(item => new Pending(view, busy ? new Unsaved(item.Kind, item.Name, UnsavedCause.Busy) : item)));
        }
        List<ILeaving> others = current ? [.. _unvisited] : [.. Views().Where(other => !ReferenceEquals(other, working))];
        foreach (var other in others.Where(other => !_released.Contains(other)))
        {
            if (TryRead(() => other.Unsaved, out var items))
            {
                known.AddRange(items.Select(item => new Pending(other, item)));
            }
        }
        var remaining = Remaining(known);
        if (remaining.Count == 0)
        {
            // Rien de nommé, et l'essai dure : il reste quelque chose, que kyfRev ne sait pas dire. L'a-t-on déjà laissé, on le
            // laisse encore : « Fermer » reste possible.
            known.Add(new Pending(_shell.Current.Page as ILeaving ?? Nowhere.Instance, new Unsaved(UnsavedKind.Sheet, string.Empty, busy ? UnsavedCause.Busy : UnsavedCause.Refused)));
            remaining = Remaining(known);
        }
        _last = known;
        _lastIsWhole = false;
        return remaining;
    }

    /// <summary>Ouvre le message sur ce qui reste, ou le met à jour ; ce qui peut passer seul est réessayé toutes les deux secondes.</summary>
    private async Task ShowAsync(int run, IReadOnlyList<Pending> remaining)
    {
        if (remaining.Count == 0)
        {
            Finish(closeWindow: true);
            return;
        }
        Cover();
        if (!IsDialogOpen && !AnswersWindows)
        {
            await ClearPageAsync(run).ConfigureAwait(true);
            if (run != _run)
            {
                return;
            }
        }
        Present(remaining);
        Open();
        if (ShownWaits && _retrying != run)
        {
            _ = GuardAsync(run, RetryAsync(run));
        }
    }

    /// <summary>Ouvre le message ; pas tant que Windows attend la réponse : l'attente s'arrête, il s'ouvrira après.</summary>
    private void Open()
    {
        if (AnswersWindows)
        {
            _sessionShown?.TrySetResult();
        }
        else if (!IsDialogOpen)
        {
            Summon?.Invoke();
            IsDialogOpen = true;
        }
    }

    /// <summary>
    /// La garantie du message : un éditeur web a sa propre fenêtre, toujours au premier plan. Recouvert de son image, il se cache
    /// en quelques millisecondes, même figé ; s'il est encore là au bout de <see cref="PagePatience"/>, la page entière se cache.
    /// </summary>
    private async Task ClearPageAsync(int run)
    {
        if (ShowsNativeWindow is not { } shows || IsPageHidden)
        {
            return;
        }
        bool Shows() => TryRead(shows, out var showing) && showing;
        var until = _time.GetUtcNow() + PagePatience;
        while (Shows() && _time.GetUtcNow() < until)
        {
            await Task.Delay(PageLook, _time).ConfigureAwait(true);
            if (run != _run)
            {
                return;
            }
        }
        IsPageHidden = Shows();
    }

    /// <summary>
    /// Les textes du message : le premier élément, seul s'il demande un choix ; ce qui attend, compté avec lui quand tout attend et
    /// qu'une phrase le dit (tenu ou coffre occupé, ou disque plein et dossier introuvable en premier).
    /// </summary>
    private void Present(IReadOnlyList<Pending> remaining)
    {
        var first = remaining[0];
        var causes = remaining.Select(pending => Said(pending).Cause).ToList();
        var groups = remaining.Count > 1 && causes.All(Waits)
            && (causes.All(cause => cause is UnsavedCause.Held or UnsavedCause.Busy) || causes[0] is UnsavedCause.DiskFull or UnsavedCause.Unreachable);
        _shown = first;
        _shownGroup = groups ? remaining : [first];
        var message = groups ? ClosingText.OfSeveral([.. remaining.Select(Said)]) : ClosingText.Of(Said(first));
        (DialogTitle, DialogMessage, DialogReturn, DialogClose) = (message.Title, message.Text, message.Return, message.Close);
    }

    /// <summary>Le message nomme ce qui peut passer seul : kyfRev réessaie.</summary>
    private bool ShownWaits => _shown is { } shown && Waits(Said(shown).Cause);

    /// <summary>Message ouvert : un essai toutes les deux secondes, tant qu'il nomme ce qui peut passer seul.</summary>
    private async Task RetryAsync(int run)
    {
        _retrying = run;
        try
        {
            while (run == _run && IsDialogOpen && ShownWaits)
            {
                await Task.Delay(RetryGap, _time).ConfigureAwait(true);
                if (run != _run || !IsDialogOpen || !ShownWaits)
                {
                    return;
                }
                var left = await Attempt(run).ConfigureAwait(true);
                if (run != _run || !IsDialogOpen)
                {
                    return;
                }
                _ = Took(left);
                await SetAsideAgainAsync(run, left).ConfigureAwait(true);
                if (run != _run || !IsDialogOpen)
                {
                    return;
                }
                var remaining = Remaining(left);
                if (remaining.Count == 0)
                {
                    Finish(closeWindow: true);
                    return;
                }
                Present(remaining);
            }
        }
        finally
        {
            if (_retrying == run)
            {
                _retrying = -1;
            }
        }
    }

    /// <summary>Ce qu'on a choisi de laisser, et qui n'a pas pu se garder pour une raison qui passe seule, est retenté.</summary>
    private async Task SetAsideAgainAsync(int run, IReadOnlyList<Pending> left)
    {
        foreach (var (pending, failure) in _settingAside.ToList())
        {
            if (!left.Contains(pending) || !Waits(failure.Cause))
            {
                continue;
            }
            var again = await SetAsideAsync(pending).ConfigureAwait(true);
            if (run != _run)
            {
                return;
            }
            Settle(pending, again);
        }
    }

    /// <summary>
    /// « Fermer » : ce que le message nomme se laisse, puis vient la suite ; plus rien, la fenêtre se ferme. Un élément à choisir se
    /// laisse seul, en gardant ce qui peut l'être. Ce qui n'a pas pu se garder une première fois, et dont le message l'a dit, se
    /// laisse sans autre essai : « Fermer » reste toujours possible. Le message venu à l'échéance ne disait que ce que l'on savait :
    /// tout laissé, un essai entier passe d'abord, avec la même patience, sans plus attendre ce qu'on a laissé ; la fenêtre ne se
    /// ferme que s'il ne trouve plus rien.
    /// </summary>
    private async Task LetGoAsync(int run, Pending shown)
    {
        _answering = true;
        try
        {
            if (_shownGroup.Count > 1 || Waits(Said(shown).Cause))
            {
                foreach (var pending in _shownGroup)
                {
                    Settle(pending, null);
                }
            }
            else
            {
                var failure = _settingAside.ContainsKey(shown) ? null : await SetAsideAsync(shown).ConfigureAwait(true);
                if (run != _run)
                {
                    return;
                }
                Settle(shown, failure);
            }
            var remaining = Remaining(_last);
            if (remaining.Count == 0 && !_lastIsWhole)
            {
                var left = await UntilAsync(Attempt(run), HeldPatience).ConfigureAwait(true);
                if (run != _run)
                {
                    return;
                }
                remaining = left is null ? Compose() : Took(left);
            }
            await ShowAsync(run, remaining).ConfigureAwait(true);
        }
        finally
        {
            _answering = false;
        }
    }

    /// <summary>
    /// Laissé : il ne compte plus ; tout ce que le message nommait d'une vue à qui l'on a déjà demandé de finir laissé, elle n'est
    /// plus attendue. Une vue pas encore vue, elle, reçoit sa demande à l'essai suivant : ce qu'elle peut enregistrer l'est. Pas
    /// gardé : la cause du refus remplace la sienne dans le message.
    /// </summary>
    private void Settle(Pending pending, Unsaved? failure)
    {
        if (failure is null)
        {
            _settingAside.Remove(pending);
            _accepted.Add(Key(pending));
            var asked = ReferenceEquals(pending.View, _working) || _visited.Contains(pending.View);
            if (asked && _last.Where(other => ReferenceEquals(other.View, pending.View)).All(other => _accepted.Contains(Key(other))) && _released.Add(pending.View))
            {
                // L'essai qui l'attendait reprend sur le fil de l'interface, une fois le choix fini : jamais au milieu de lui.
                var releasing = _releasing;
                _releasing = new TaskCompletionSource();
                Dispatcher.CurrentDispatcher.BeginInvoke(() => releasing.TrySetResult());
            }
        }
        else
        {
            _settingAside[pending] = failure;
        }
    }

    /// <summary>
    /// La vue garde ce qui peut l'être de cet élément (<see cref="ILeaving.LetGoAsync"/>) ; ce qui l'en empêche, ou rien. Elle a le
    /// même temps qu'un essai : passé ce temps, le message le dit comme un coffre occupé, et l'essai suivant reprend la même mise de
    /// côté au lieu d'en lancer une autre. Une erreur inattendue en chemin va au journal, et compte comme un refus.
    /// </summary>
    private async Task<Unsaved?> SetAsideAsync(Pending pending)
    {
        Task<Unsaved?> letting;
        if (_letting is { } previous && previous.Pending == pending && !previous.Task.IsCompleted)
        {
            letting = previous.Task;
        }
        else
        {
            async Task<Unsaved?> LetGo() => await pending.View.LetGoAsync(pending.Item).ConfigureAwait(true);
            letting = LetGo();
            _letting = (pending, letting);
        }
        if (!letting.IsCompleted)
        {
            await Task.WhenAny(letting, Task.Delay(HeldPatience, _time)).ConfigureAwait(true);
        }
        if (!letting.IsCompleted)
        {
            return new Unsaved(pending.Item.Kind, pending.Item.Name, UnsavedCause.Busy);
        }
        if (letting.IsCompletedSuccessfully)
        {
            return await letting.ConfigureAwait(true);
        }
        Tell(letting);
        return new Unsaved(pending.Item.Kind, pending.Item.Name, UnsavedCause.Refused);
    }

    /// <summary>
    /// « Revenir » : kyfRev reste ouvert, et ramène à l'élément, une fois sa page affichée. Un fichier reçu pendant l'attente
    /// s'ouvre ensuite, si cette page n'a plus rien à enregistrer ; sinon il est oublié : l'ouvrir la ferait quitter.
    /// </summary>
    private async Task ReturnAsync(Pending shown)
    {
        var run = ++_run;
        Keep();
        var deferred = _deferred.ToList();
        _deferred.Clear();
        var arrived = true;
        if (!ReferenceEquals(_shell.Current.Page, shown.View)
            && _shell.AllNavigation.Concat(_shell.HiddenNavigation).FirstOrDefault(entry => ReferenceEquals(entry.Page, shown.View)) is { } item)
        {
            // Le clavier ne revient à l'élément qu'une fois sa page affichée.
            arrived = false;
            _shell.GoTo(item, () => arrived = true);
        }
        // La page affichée, mise en page et chargée : le clavier peut y revenir.
        await Dispatcher.Yield(DispatcherPriority.ContextIdle);
        if (run != _run || IsBusy || !arrived)
        {
            return;
        }
        shown.View.ReturnTo(shown.Item);
        if (TryRead(() => shown.View.Unsaved, out var left) && left.Count == 0)
        {
            foreach (var action in deferred)
            {
                action();
            }
        }
    }

    /// <summary>kyfRev reste ouvert : plus de message, plus de voile, la croix reprend son réglage, une mise à jour attend.</summary>
    private void Keep()
    {
        IsBusy = false;
        MayClose = false;
        IsDialogOpen = false;
        IsPageHidden = false;
        _shell.IsLeaving = false;
        OnPropertyChanged(nameof(IsWaiting));
        _shown = null;
        _shownGroup = [];
        AnswersWindows = false;
        Kept?.Invoke(this, EventArgs.Empty);
        Settled?.Invoke(this, EventArgs.Empty);
        _ended.TrySetResult(false);
    }

    /// <summary>
    /// Tout est enregistré, ou laissé comme on l'a choisi : la fenêtre se ferme ; pas d'elle-même tant que Windows attend la
    /// réponse : Windows la fermera, ou <see cref="ShowRefused"/>.
    /// </summary>
    private void Finish(bool closeWindow)
    {
        _run++;
        IsDialogOpen = false;
        MayClose = true;
        IsBusy = false;
        OnPropertyChanged(nameof(IsWaiting));
        _deferred.Clear();
        _letting = null;
        Settled?.Invoke(this, EventArgs.Empty);
        _ended.TrySetResult(true);
        if (closeWindow && !AnswersWindows)
        {
            CloseWindow?.Invoke();
        }
    }

    /// <summary>
    /// Une erreur imprévue de la fermeture elle-même, ou du retour, va au journal. Pendant la fermeture, elle devient un refus sans
    /// nom de la page affichée : le message s'ouvre, et « Fermer » reste possible ; laissé déjà, il se laisse encore. Si même cela
    /// échoue, en dernier recours, la fermeture s'arrête : kyfRev reste ouvert, et le verrouillage redevient possible.
    /// </summary>
    private async Task GuardAsync(int run, Task work)
    {
        await Task.WhenAny(work).ConfigureAwait(true);
        if (!work.IsFaulted)
        {
            return;
        }
        Tell(work);
        if (run != _run || !IsBusy)
        {
            return;
        }
        var refusal = new Task(() =>
        {
            _lockShown = false;
            var view = _shell.Current.Page as ILeaving ?? Nowhere.Instance;
            _last = [new Pending(view, Nameless(view, UnsavedCause.Refused)), .. _last];
            var remaining = Remaining(_last);
            if (remaining.Count == 0)
            {
                Finish(closeWindow: true);
                return;
            }
            Cover();
            Present(remaining);
            Open();
        });
        refusal.RunSynchronously();
        if (!refusal.IsCompletedSuccessfully)
        {
            Tell(refusal);
            Stop(byLock: false);
        }
    }

    /// <summary>
    /// Un essai : chaque vue finit, dans l'ordre ; l'essai en cours pour cette fermeture, s'il y en a un. Un essai lancé pour une
    /// fermeture d'avant (on est revenu, puis on a refermé) n'est pas repris : le nouveau part après lui.
    /// </summary>
    private Task<IReadOnlyList<Pending>> Attempt(int run)
    {
        if (_attempt is { IsCompleted: false } running)
        {
            if (_attemptRun == run)
            {
                return running;
            }
            _attempt = AfterAsync(running, run);
        }
        else
        {
            _attempt = AttemptAsync(run);
        }
        _attemptRun = run;
        return _attempt;
    }

    private async Task<IReadOnlyList<Pending>> AfterAsync(Task stale, int run)
    {
        await Task.WhenAny(stale).ConfigureAwait(true);
        return await AttemptAsync(run).ConfigureAwait(true);
    }

    /// <summary>Chaque vue, l'une après l'autre ; une fermeture finie entre-temps ne demande plus rien aux suivantes.</summary>
    private async Task<IReadOnlyList<Pending>> AttemptAsync(int run)
    {
        var views = Views();
        _stateRun = run;
        _partial.Clear();
        _unvisited.Clear();
        _unvisited.AddRange(views);
        foreach (var view in views)
        {
            if (run != _run)
            {
                break;
            }
            _unvisited.Remove(view);
            _visited.Add(view);
            _working = view;
            _partial.AddRange(await LeftInAsync(view).ConfigureAwait(true));
            _working = null;
        }
        _unvisited.Clear();
        return [.. _partial];
    }

    /// <summary>
    /// Ce qui reste à enregistrer dans cette vue, après lui avoir demandé de finir : sa liste, même quand elle dit avoir fini (un
    /// brouillon peut y rester). Une erreur inattendue en chemin, ou une liste qui ne se lit pas, va au journal, et compte comme un
    /// refus. Une vue dont on a tout laissé a fini tout de suite, même au milieu de l'attente : on ne lui demande plus rien.
    /// </summary>
    private async Task<IEnumerable<Pending>> LeftInAsync(ILeaving view)
    {
        if (_released.Contains(view))
        {
            return [];
        }
        async Task<bool> Leave() => await view.LeaveAsync().ConfigureAwait(true);
        var leaving = Leave();
        while (!leaving.IsCompleted)
        {
            await Task.WhenAny(leaving, _releasing.Task).ConfigureAwait(true);
            if (_released.Contains(view))
            {
                return [];
            }
        }
        var finished = leaving.IsCompletedSuccessfully && await leaving.ConfigureAwait(true);
        if (!leaving.IsCompletedSuccessfully)
        {
            Tell(leaving);
        }
        if (!TryRead(() => view.Unsaved, out var items))
        {
            return [new Pending(view, Nameless(view, UnsavedCause.Refused))];
        }
        return items.Count > 0 ? items.Select(item => new Pending(view, item))
            : finished ? []
            : [new Pending(view, Nameless(view, UnsavedCause.Refused))];
    }

    /// <summary>
    /// Lit ce que dit une vue ou un service sans que son erreur arrête la fermeture : faux si la lecture a échoué, l'erreur consignée.
    /// La lecture se fait sur place, dans une tâche qui garde son erreur.
    /// </summary>
    private bool TryRead<T>(Func<T> read, out T value)
    {
        var reading = new Task<T>(read);
        reading.RunSynchronously();
        if (reading.IsCompletedSuccessfully)
        {
            value = reading.Result;
            return true;
        }
        Tell(reading);
        value = default!;
        return false;
    }

    /// <summary>Consigne ce qui a fait échouer une tâche : sa nature et l'endroit du code, jamais son message ; une fois par sorte.</summary>
    private void Tell(Task failed)
    {
        var unexpected = failed.Exception?.InnerException;
        var kind = unexpected?.GetType().FullName ?? failed.Status.ToString();
        if (_told.Add(kind))
        {
            Report?.Invoke(unexpected is null ? kind : $"{kind}{Environment.NewLine}{unexpected.StackTrace}");
        }
    }

    /// <summary>La page affichée, puis les vues qui gardent un brouillon, chacune une fois.</summary>
    private List<ILeaving> Views()
    {
        var views = new List<ILeaving>();
        if (_shell.Current.Page is ILeaving page)
        {
            views.Add(page);
        }
        if (TryRead(() => _drafts().ToList(), out var drafts))
        {
            views.AddRange(drafts.Where(view => !views.Any(known => ReferenceEquals(known, view))));
        }
        return views;
    }

    /// <summary>
    /// Ce qui reste, sans ce qu'on a laissé : d'abord ce qui reste sur la page affichée, où « Revenir » ramène sans la quitter, puis
    /// le reste. Ici comme là, ce qui demande un choix (un éditeur figé, deux versions, une définition inachevée, un refus) passe
    /// avant ce qui attend, le disque plein et le dossier introuvable avant ce qui est tenu. Chacun dans son ordre.
    /// </summary>
    private List<Pending> Remaining(IReadOnlyList<Pending> left)
    {
        var page = _shell.Current.Page;
        var remaining = left.Where(pending => !_accepted.Contains(Key(pending))).ToList();
        return
        [
            .. InTurn(remaining.Where(pending => ReferenceEquals(pending.View, page))),
            .. InTurn(remaining.Where(pending => !ReferenceEquals(pending.View, page))),
        ];
    }

    /// <summary>Ce qui demande un choix, puis le disque plein et le dossier introuvable, puis ce qui est tenu.</summary>
    private IEnumerable<Pending> InTurn(IEnumerable<Pending> items) => items.OrderBy(pending => Said(pending).Cause switch
    {
        UnsavedCause.DiskFull or UnsavedCause.Unreachable => 1,
        UnsavedCause.Held or UnsavedCause.Busy => 2,
        _ => 0,
    });

    /// <summary>Ce que le message dit de cet élément : la cause de son dernier refus, quand on a choisi de le laisser et qu'il n'a pas pu se garder.</summary>
    private Unsaved Said(Pending pending) => _settingAside.TryGetValue(pending, out var failure) ? failure : pending.Item;

    /// <summary>Ce qui reste de cet élément d'un essai à l'autre, quelle qu'en soit la cause : sa vue, sa sorte, son nom.</summary>
    private static (ILeaving View, UnsavedKind Kind, string Name) Key(Pending pending) => (pending.View, pending.Item.Kind, pending.Item.Name);

    /// <summary>Ce qui peut passer seul : kyfRev réessaie, et se ferme dès que c'est fait.</summary>
    private static bool Waits(UnsavedCause cause) => cause is UnsavedCause.Held or UnsavedCause.DiskFull or UnsavedCause.Unreachable or UnsavedCause.Busy;

    /// <summary>Un élément sans nom, quand la vue n'a pas dit lequel.</summary>
    private static Unsaved Nameless(ILeaving view, UnsavedCause cause) => new(KindOf(view), string.Empty, cause);

    /// <summary>Ce qu'écrit cette vue, pour la nommer quand elle ne l'a pas dit : « Revenir au schéma », « … au fichier »…</summary>
    internal static UnsavedKind KindOf(ILeaving view) => view switch
    {
        SchemasPageViewModel => UnsavedKind.Schema,
        OutsideFilePageViewModel => UnsavedKind.OutsideFile,
        DefinitionsPageViewModel => UnsavedKind.Definition,
        _ => UnsavedKind.Sheet,
    };

    /// <summary>Un élément qui reste, et la vue qui l'a laissé.</summary>
    private sealed record Pending(ILeaving View, Unsaved Item);

    /// <summary>Aucune vue : ce qui reste n'a pas pu être rattaché à une page, et « Revenir » garde simplement kyfRev ouvert.</summary>
    private sealed class Nowhere : ILeaving
    {
        public static readonly Nowhere Instance = new();

        public Task<bool> LeaveAsync() => Task.FromResult(true);
    }
}
