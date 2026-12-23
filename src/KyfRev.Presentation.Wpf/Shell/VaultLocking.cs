using System.ComponentModel;
using System.Windows.Threading;
using KyfRev.Application.UseCases;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>
/// Le verrouillage du coffre chiffré ouvert, à la demande (Ctrl+Maj+L) ou de lui-même (<see cref="AutoLock"/>). Dans cet
/// ordre, pour que rien ne se perde ni ne reste :
/// <list type="number">
/// <item>les recherches s'arrêtent à la fiche en cours (<see cref="IStopsSearch"/>) : elles tiennent le coffre, et le fil de
/// l'interface attendrait la fin de leur passage ;</item>
/// <item>ce qui s'écrit s'enregistre, sur la page affichée et sur les vues qui gardent un brouillon (<see cref="ILeaving"/>),
/// et la séance en cours se garde ; si ce qui s'écrit n'a pas pu l'être, ou qu'une vue s'arrête sur une erreur, le coffre reste
/// ouvert, un avis le dit (on le croirait verrouillé), et les recherches repartent ; un fichier tenu par un autre programme, ou un
/// coffre occupé, est réessayé cinq secondes, sous la pastille « Enregistrement avant de verrouiller… » ;</item>
/// <item>l'écran de déverrouillage remplace les vues, qui se ferment (le texte mis en forme et les schémas avec elles) ;</item>
/// <item>le coffre se ferme, une fois finie la lecture en cours, et la clé de son stockage est effacée ;</item>
/// <item>chaque vue oublie ce qu'elle avait lu du coffre, après les lectures qui finissaient.</item>
/// </list>
/// Il ne se rouvre ensuite qu'avec son mot de passe ou sa clé de récupération.
/// <para>Au-delà des cinq secondes, le verrouillage reste à faire : l'avis le dit, kyfRev réessaie toutes les deux secondes et
/// verrouille dès que tout est enregistré, tant que l'utilisateur ne touche à rien dans kyfRev. Une frappe ou un clic
/// l'annule.</para>
/// </summary>
/// <param name="shell">La coquille.</param>
/// <param name="vaults">Ouverture et verrouillage des coffres.</param>
/// <param name="picker">Le choix d'un autre coffre, depuis l'écran de déverrouillage.</param>
/// <param name="forget">Ce qui fait tout oublier aux vues (<see cref="IForgetsVault"/>) et aux moteurs.</param>
/// <param name="changed">Ce qui suit la réouverture d'un coffre ; rien : l'espace de travail revient.</param>
/// <param name="drafts">Les vues, hors de la page affichée, qui peuvent garder un brouillon à enregistrer ; rien : aucune.</param>
/// <param name="starting">
/// Ce qui oublie dès que le verrouillage est décidé, ce qui s'écrit enregistré, juste avant que l'écran de déverrouillage
/// ne remplace les vues : une réponse qui arrive pendant la fermeture ne s'y montre plus ; rien : rien.
/// </param>
/// <param name="searches">Les vues dont une recherche peut tenir le coffre ; rien : aucune.</param>
public sealed class VaultLocking(
    ShellViewModel shell,
    VaultUseCases vaults,
    IFolderPicker picker,
    Action forget,
    Action? changed = null,
    Func<IEnumerable<ILeaving>>? drafts = null,
    Action? starting = null,
    Func<IEnumerable<IStopsSearch>>? searches = null)
{
    private bool _locking;

    /// <summary>Le verrouillage reste à faire : il est réessayé jusqu'à ce qu'il se fasse, ou que l'utilisateur touche à kyfRev.</summary>
    private bool _pending;

    /// <summary>Le verrouillage en cours n'est qu'un essai de celui qui restait à faire.</summary>
    private bool _retrying;

    /// <summary>Le numéro du dernier verrouillage resté à faire : les essais d'un autre, annulé, s'arrêtent.</summary>
    private int _round;

    /// <summary>Le dernier passage sur les vues, qui dure peut-être encore : jamais deux à la fois.</summary>
    private Task<Finished>? _attempt;

    /// <summary>Le moment où le verrouillage est resté à faire, sur <see cref="Time"/>.</summary>
    private long _postponedAt;

    /// <summary>L'annulation vient d'être dite : le geste qui l'a faite peut fermer l'avis avant qu'il soit lu.</summary>
    private bool _justSaid;

    /// <summary>La vue qui retient le verrouillage, et ce qui lui reste : le clavier y revient.</summary>
    private (ILeaving View, Unsaved Item)? _blocking;

    /// <summary>Le dernier incident consigné : le verrouillage de lui-même réessaie sans cesse, et le même ne se redit pas.</summary>
    private string? _reported;

    /// <summary>
    /// Consigne l'incident d'une vue qui n'a pas pu finir : sa nature et l'endroit du code, jamais le message, qui peut nommer une
    /// fiche chiffrée ; rien : il n'est pas consigné.
    /// </summary>
    public Action<string>? Report { get; init; }

    /// <summary>L'horloge des délais ; celle du système par défaut.</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>
    /// Le temps depuis la dernière saisie de l'utilisateur (<see cref="Application.Ports.IUserPresence.Idle"/>) ; rien : le clavier
    /// qui entre dans un éditeur web compte toujours pour une saisie.
    /// </summary>
    public Func<TimeSpan>? Idle { get; init; }

    /// <summary>
    /// Verrouille le coffre chiffré ouvert, même derrière l'écran de déverrouillage d'un autre coffre. Faux s'il n'y a rien
    /// à verrouiller (aucun coffre, un coffre en clair, un verrouillage ou une ouverture en cours), si kyfRev essaie encore
    /// d'enregistrer avant de se fermer, ou si ce qui s'écrit n'a pas pu être enregistré, même si le verrouillage reste à faire. Le
    /// message de la fermeture ouvert, ou un départ vers une autre vue en cours, le verrouillage l'emporte : la fermeture ou le
    /// départ s'arrête, comme avec « Revenir », puis il se fait comme d'habitude.
    /// </summary>
    public async Task<bool> LockAsync()
    {
        if (_retrying && !_pending && Running is { } cancelled)
        {
            // L'essai d'un verrouillage annulé finit encore : celui-ci, demandé pour de bon, vient après lui.
            await Task.WhenAny(cancelled).ConfigureAwait(true);
        }
        // Le coffre ouvert n'est pas chiffré : rien à verrouiller, et rien ne le lit (une longue opération le tient peut-être).
        // Resté à faire, son dernier passage sur les vues durant encore : le suivant viendra après lui.
        if (_locking || !shell.CanLock || IsOpening() || IsClosing(forLock: true) || (_pending && _attempt is { IsCompleted: false }))
        {
            return false;
        }
        // Avant le premier regard sur le coffre : une recherche le tient, et ce regard l'attendrait.
        StopSearches();
        if (vaults.State() is not { Encrypted: true, Vault: { } root })
        {
            return KeepOpen();
        }
        // Le message de la fermeture ouvert, ou un départ en cours, et un coffre à verrouiller : l'un comme l'autre s'arrête là. La
        // saisie, déjà arrêtée, le reste.
        var covered = shell.Leaving is { IsBusy: true } && shell.IsLeaving;
        if (shell.Leaving is { IsBusy: true } leaving)
        {
            leaving.Abandon();
        }
        _locking = true;
        _retrying = _pending;
        var locking = LockOpenAsync(root, covered);
        Running = locking;
        try
        {
            return await locking.ConfigureAwait(true);
        }
        finally
        {
            _locking = false;
            _retrying = false;
            shell.Leaving?.UncoverLock();
            // Son dernier passage sur les vues dure encore (le coffre est occupé) : rien d'autre ne leur demande de finir d'ici là.
            Running = _attempt is { IsCompleted: false } attempt ? StillAsync(attempt) : null;
        }
    }

    /// <summary>La fin d'un passage qui dure après son verrouillage : il ne verrouillera rien.</summary>
    private static async Task<bool> StillAsync(Task attempt)
    {
        await Task.WhenAny(attempt).ConfigureAwait(true);
        return false;
    }

    /// <summary>
    /// Le verrouillage en cours, jusqu'à sa fin : vrai s'il a verrouillé le coffre ; rien, ou fini, quand il n'y en a pas. Une
    /// fermeture demandée pendant ce temps attend sa fin (<see cref="LeavingFlow.Locking"/>).
    /// </summary>
    public Task<bool>? Running { get; private set; }

    /// <summary>
    /// Le passage sur les vues d'un verrouillage resté à faire, ou annulé depuis, s'il dure encore : quitter une vue n'est pas refusé
    /// pour lui, et passe après lui (<see cref="LeavingFlow.LockRetry"/>).
    /// </summary>
    public Task? Retry => (!_locking || _retrying) && _attempt is { IsCompleted: false } attempt ? attempt : null;

    /// <summary>Ce qui s'écrit s'enregistre, l'écran de déverrouillage remplace les vues, et le coffre <paramref name="root"/> se ferme.</summary>
    private async Task<bool> LockOpenAsync(string root, bool covered)
    {
        var again = _pending;
        var left = again ? await UntilAsync(Attempt(), LeavingFlow.HeldPatience).ConfigureAwait(true) : await TryAsync(covered).ConfigureAwait(true);
        if (again && (!_pending || shell.Leaving is { IsBusy: true }))
        {
            // Une frappe ou un clic pendant l'essai : le verrouillage est annulé, et l'avis l'a dit. Une fermeture ou un départ : il
            // attend leur fin.
            return KeepOpen();
        }
        if (left != Finished.Yes)
        {
            // Une fermeture demandée entre-temps prend la suite, et dira elle-même ce qui reste.
            if (left == Finished.Later && shell.Leaving is not { IsBusy: true })
            {
                Postpone();
            }
            else
            {
                Forgo(ShellText.LockKeptOpen);
            }
            if (shell.Leaving?.UncoverLock() == true && !_pending)
            {
                _ = ReturnAsync();
            }
            return KeepOpen();
        }
        Forgo(null);
        // Le temps d'enregistrer, une autre recherche a pu partir.
        StopSearches();
        var waiting = vaults.State() with { Vault = null, Locked = root, OpenError = null, Encrypted = false };
        starting?.Invoke();
        VaultStartup.ShowUnlock(shell, vaults, picker, waiting, changed);
        shell.CanLock = false;
        shell.Leaving?.UncoverLock();
        // Les vues qui viennent de se fermer finissent ce qu'elles avaient commencé.
        await Dispatcher.Yield(DispatcherPriority.Background);
        return await CloseAsync(root).ConfigureAwait(true);
    }

    /// <summary>
    /// Les essais d'un verrouillage demandé : tant que tout ce qui reste est tenu par un autre programme, cinq secondes au plus ;
    /// toute autre cause répond tout de suite. Une fermeture demandée pendant ce temps arrête les essais : elle a les siens. À une
    /// demi-seconde, ou aussitôt si la saisie l'était déjà (<paramref name="covered"/>), elle s'arrête sous la pastille.
    /// </summary>
    private async Task<Finished> TryAsync(bool covered)
    {
        var deadline = Time.GetUtcNow() + LeavingFlow.HeldPatience;
        using var ended = new CancellationTokenSource();
        var attempt = Attempt();
        if (!attempt.IsCompleted || await attempt.ConfigureAwait(true) == Finished.Later)
        {
            _ = CoverLaterAsync(covered ? TimeSpan.Zero : LeavingFlow.PillDelay, ended.Token);
        }
        var left = await UntilAsync(attempt, LeavingFlow.HeldPatience).ConfigureAwait(true);
        while (left == Finished.Later && !IsLeft && deadline - Time.GetUtcNow() is var rest && rest > TimeSpan.Zero)
        {
            await Task.Delay(LeavingFlow.HeldPause < rest ? LeavingFlow.HeldPause : rest, Time).ConfigureAwait(true);
            if (Time.GetUtcNow() < deadline && !IsLeft)
            {
                left = await UntilAsync(Attempt(), deadline - Time.GetUtcNow()).ConfigureAwait(true);
            }
        }
        await ended.CancelAsync().ConfigureAwait(true);
        return left;
    }

    /// <summary>Une fermeture, ou un départ, est en cours.</summary>
    private bool IsLeft => shell.Leaving is { IsBusy: true };

    /// <summary>Ce qu'a laissé ce passage, ou « plus tard » s'il dure encore au bout de <paramref name="patience"/> : le coffre est occupé.</summary>
    private async Task<Finished> UntilAsync(Task<Finished> attempt, TimeSpan patience)
    {
        if (!attempt.IsCompleted && patience > TimeSpan.Zero)
        {
            await Task.WhenAny(attempt, Task.Delay(patience, Time)).ConfigureAwait(true);
        }
        return attempt.IsCompleted ? await attempt.ConfigureAwait(true) : Finished.Later;
    }

    /// <summary>La saisie s'arrête sous la pastille au bout de <paramref name="delay"/>, si le verrouillage dure encore.</summary>
    private async Task CoverLaterAsync(TimeSpan delay, CancellationToken ended)
    {
        if (delay > TimeSpan.Zero)
        {
            await Task.Delay(delay, Time, CancellationToken.None).ConfigureAwait(true);
        }
        if (!ended.IsCancellationRequested)
        {
            shell.Leaving?.CoverLock();
        }
    }

    /// <summary>Le verrouillage reste à faire : l'avis le dit, et les essais commencent s'ils ne tournent pas déjà.</summary>
    private void Postpone()
    {
        if (!_pending)
        {
            _pending = true;
            _postponedAt = Time.GetTimestamp();
            StopWatchingNotice();
            shell.Notice = ShellText.LockPending;
            shell.Touched += OnTouched;
            shell.WebEntered += OnWebEntered;
            _ = KeepTryingAsync(++_round);
        }
    }

    /// <summary>Le verrouillage n'est plus à faire ; son avis devient <paramref name="notice"/>, ou s'en va.</summary>
    private void Forgo(string? notice)
    {
        StopWatchingNotice();
        if (_pending)
        {
            _pending = false;
            shell.Touched -= OnTouched;
            shell.WebEntered -= OnWebEntered;
        }
        if (notice is not null || shell.Notice == ShellText.LockKeptOpen || shell.Notice == ShellText.LockPending)
        {
            shell.Notice = notice;
        }
    }

    /// <summary>
    /// Une frappe ou un clic dans kyfRev : l'utilisateur est là, le verrouillage qui restait à faire s'annule. Une frappe rend aussi
    /// le clavier au texte, que la pastille avait arrêté.
    /// </summary>
    private void OnTouched(object? sender, bool byKey)
    {
        Cancel();
        if (byKey)
        {
            _ = ReturnAsync();
        }
    }

    /// <summary>
    /// Le verrouillage qui restait à faire s'annule : l'avis devient celui d'un coffre resté ouvert, même si un autre avis avait pris
    /// la place du sien. Fermé entre-temps, il ne revient pas.
    /// </summary>
    private void Cancel()
    {
        if (shell.Notice is null)
        {
            Forgo(null);
            return;
        }
        Forgo(ShellText.LockKeptOpen);
        _justSaid = true;
        shell.Touched += OnTouchedAgain;
        shell.PropertyChanged += OnShellChanged;
    }

    /// <summary>Un autre geste que celui qui a annulé : l'avis a pu se lire, et s'il se ferme, c'est exprès.</summary>
    private void OnTouchedAgain(object? sender, bool byKey) => StopWatchingNotice();

    /// <summary>
    /// Le geste qui a annulé le verrouillage a fermé l'avis (sa croix, Échap), avant que son nouveau texte soit lu : il revient une fois
    /// ce geste fini.
    /// </summary>
    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShellViewModel.Notice) && shell.Notice is null)
        {
            StopWatchingNotice();
            Dispatcher.CurrentDispatcher.BeginInvoke(() =>
            {
                if (shell.CanLock)
                {
                    shell.Notice ??= ShellText.LockKeptOpen;
                }
            });
        }
    }

    private void StopWatchingNotice()
    {
        if (_justSaid)
        {
            _justSaid = false;
            shell.Touched -= OnTouchedAgain;
            shell.PropertyChanged -= OnShellChanged;
        }
    }

    /// <summary>
    /// Le clavier entre dans un éditeur web. Le voile qui se retire suffit à l'y ramener, sans que personne ait rien touché : le
    /// verrouillage ne s'annule que si l'utilisateur a vraiment touché à quelque chose depuis qu'il reste à faire.
    /// </summary>
    private void OnWebEntered(object? sender, EventArgs e)
    {
        if (HasInputSincePostponed)
        {
            Cancel();
        }
    }

    /// <summary>Une vraie saisie (clavier, souris, toucher) depuis que le verrouillage reste à faire.</summary>
    private bool HasInputSincePostponed => Idle is not { } idle || idle() < Time.GetElapsedTime(_postponedAt);

    /// <summary>Un essai toutes les deux secondes, tant que le verrouillage reste à faire ; pas pendant une fermeture, qui a les siens.</summary>
    private async Task KeepTryingAsync(int round)
    {
        while (_pending && round == _round)
        {
            if (!shell.CanLock)
            {
                // Plus de coffre chiffré ouvert : il n'y a plus rien à verrouiller.
                Forgo(null);
                return;
            }
            await Task.Delay(LeavingFlow.RetryGap, Time).ConfigureAwait(true);
            if (_pending && round == _round && !IsLeft)
            {
                if (shell.WebHoldsKeyboard?.Invoke() == true && HasInputSincePostponed)
                {
                    // On écrit dans l'éditeur web, qui avait repris le clavier : ses frappes ne passent pas par la fenêtre.
                    Cancel();
                    return;
                }
                await LockAsync().ConfigureAwait(true);
            }
        }
    }

    /// <summary>Le clavier revient à ce qui retient le verrouillage, si sa page est affichée ; pas derrière le message d'une fermeture.</summary>
    private async Task ReturnAsync()
    {
        await Dispatcher.Yield(DispatcherPriority.ContextIdle);
        if (!_locking && !IsLeft && _blocking is { } blocking && ReferenceEquals(shell.Current.Page, blocking.View))
        {
            blocking.View.ReturnTo(blocking.Item);
        }
    }

    /// <summary>
    /// Ferme le coffre ouvert pour la page <paramref name="page"/>, déjà affichée hors de l'espace de travail (une
    /// conversion) : ce qui s'écrit s'enregistre, le coffre se ferme, une fois finie la lecture en cours, puis chaque vue
    /// oublie, comme à un verrouillage. Rien de lui n'est retenu : chiffré, il n'attend pas sa clé. Faux, le coffre restant
    /// ouvert, si la page n'est plus affichée, si un verrouillage ou une ouverture est en cours, s'il n'y a pas de coffre
    /// ouvert, si kyfRev attend pour se fermer, ou si ce qui s'écrit n'a pas pu être enregistré : à la différence d'un
    /// verrouillage, une conversion peut attendre, et aucun brouillon n'est abandonné pour elle.
    /// </summary>
    /// <param name="page">La page qui reste affichée pendant et après la fermeture.</param>
    public async Task<bool> CloseForAsync(object page)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (_locking || !ReferenceEquals(shell.Current.Page, page) || IsOpening() || IsClosing(forLock: false))
        {
            return false;
        }
        StopSearches();
        if (vaults.State() is not { Vault: not null })
        {
            return KeepOpen();
        }
        _locking = true;
        try
        {
            if (await Attempt().ConfigureAwait(true) != Finished.Yes || (drafts?.Invoke() ?? []).Any(view => view.HasUnsavedDraft) || !ReferenceEquals(shell.Current.Page, page))
            {
                return KeepOpen();
            }
            StopSearches();
            starting?.Invoke();
            shell.CanLock = false;
            // Les vues qui viennent de se fermer finissent ce qu'elles avaient commencé.
            await Dispatcher.Yield(DispatcherPriority.Background);
            if (!ReferenceEquals(shell.Current.Page, page))
            {
                return KeepOpen();
            }
            AppState closed;
            try
            {
                closed = vaults.Close();
            }
            catch
            {
                // La fermeture a échoué, mais le coffre n'est plus joignable : les vues oublient quand même.
                if (vaults.State().Vault is null)
                {
                    forget();
                }
                throw;
            }
            // Une lecture finie juste avant la fermeture rend encore son résultat : il arrive avant l'oubli.
            await Dispatcher.Yield(DispatcherPriority.Background);
            if (closed.Vault is not null)
            {
                // Une ouverture a commencé entre-temps : le coffre reste ouvert.
                return KeepOpen();
            }
            forget();
            return true;
        }
        finally
        {
            _locking = false;
        }
    }

    /// <summary>Une ouverture est en cours, d'où qu'elle vienne (un écran, les paramètres) : elle changera de coffre juste après.</summary>
    private bool IsOpening() =>
        vaults.IsOpening || shell.Current.Page is UnlockPageViewModel { IsBusy: true } or WelcomePageViewModel { IsBusy: true };

    /// <summary>
    /// kyfRev attend pour se fermer, depuis la demande : ses vues finissent déjà ce qu'elles avaient en cours. Tant que rien n'est
    /// dit, le verrouillage attend (cinq secondes au plus ; le verrouillage de lui-même réessaie ensuite). Le message ouvert, un
    /// verrouillage l'emporte, comme d'habitude (choix du 18 décembre) : s'il y a bien un coffre chiffré à verrouiller, la
    /// fermeture s'arrête, kyfRev reste ouvert, et le verrouillage fait ce qu'il fait toujours. Il l'emporte aussi sur un départ
    /// vers une autre vue, même pendant ses essais. Pas pendant que Windows attend la
    /// réponse de kyfRev pour fermer la session : le verrouillage attend, comme pendant l'essai, et celui de lui-même réessaiera.
    /// </summary>
    /// <param name="forLock">Un verrouillage, qui peut arrêter la fermeture ; sinon une conversion, qui attend.</param>
    private bool IsClosing(bool forLock) =>
        shell.Leaving is { AnswersWindows: true }
        || (!(forLock && shell.Leaving is { IsBusy: true, IsDialogOpen: true } or { IsDeparting: true }) && (shell.IsLeaving || shell.Leaving is { IsBusy: true }));

    /// <summary>Arrête les recherches, sans rien faire oublier : le coffre, qu'elles tenaient, se libère à la fiche en cours.</summary>
    private void StopSearches()
    {
        foreach (var view in searches?.Invoke() ?? [])
        {
            view.StopSearch();
        }
    }

    /// <summary>Le coffre reste ouvert : ce qui a été arrêté repart. Toujours faux, ce que rendent les refus.</summary>
    private bool KeepOpen()
    {
        foreach (var view in searches?.Invoke() ?? [])
        {
            view.ResumeSearch();
        }
        return false;
    }

    /// <summary>Ce qu'un passage sur les vues a donné.</summary>
    private enum Finished
    {
        /// <summary>Tout est enregistré, ou abandonné comme d'habitude (une saisie inachevée) : le coffre peut se verrouiller.</summary>
        Yes,

        /// <summary>Un autre programme tient un fichier, ou une autre opération le coffre : cela passera seul.</summary>
        Later,

        /// <summary>Un refus, un conflit, un éditeur figé : le coffre reste ouvert.</summary>
        No,
    }

    /// <summary>Un passage sur les vues, après celui qui dure encore, d'ici ou d'un départ arrêté : jamais deux à la fois sur une vue.</summary>
    private Task<Finished> Attempt() => _attempt = AfterAsync(_attempt, shell.Leaving?.Attempting);

    private async Task<Finished> AfterAsync(params Task?[] stale)
    {
        foreach (var task in stale)
        {
            if (task is { IsCompleted: false })
            {
                await Task.WhenAny(task).ConfigureAwait(true);
            }
        }
        return await FinishAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// Ce qui s'écrit, sur la page affichée puis sur les vues qui gardent un brouillon, s'enregistre. Un fichier tenu n'arrête pas le
    /// passage : les autres vues s'enregistrent, et un refus passe avant lui. Seule une saisie inachevée s'abandonne, dans une vue qui
    /// dit avoir fini : une définition ou une citation complète, mais refusée, garde le coffre ouvert comme une fiche.
    /// </summary>
    private async Task<Finished> FinishAsync()
    {
        _blocking = null;
        List<ILeaving> views = [.. drafts?.Invoke() ?? []];
        if (shell.Current.Page is ILeaving page)
        {
            views.RemoveAll(view => ReferenceEquals(view, page));
            views.Insert(0, page);
        }
        var finished = Finished.Yes;
        foreach (var view in views)
        {
            var (left, items) = await HasLeftAsync(view).ConfigureAwait(true);
            var held = items.FirstOrDefault(item => item.Cause == UnsavedCause.Held);
            var refused = items.FirstOrDefault(item => item.Cause != UnsavedCause.Held && !(left && item.Cause == UnsavedCause.Incomplete));
            if (refused is not null || (!left && items.Count == 0))
            {
                _blocking = refused is null ? null : (view, refused);
                return Finished.No;
            }
            if (held is not null)
            {
                _blocking ??= (view, held);
                finished = Finished.Later;
            }
        }
        return finished;
    }

    /// <summary>
    /// Cette vue a fini, et ce qui lui reste. Une erreur inattendue en chemin compte comme un échec, quelle qu'elle soit : rien ne dit ce qui a été
    /// enregistré, et laissée filer, elle laisserait le coffre ouvert sans que personne ne le sache.
    /// </summary>
    private async Task<(bool Left, IReadOnlyList<Unsaved> Items)> HasLeftAsync(ILeaving view)
    {
        async Task<(bool, IReadOnlyList<Unsaved>)> LeaveAsync()
        {
            var left = await view.LeaveAsync().ConfigureAwait(true);
            return (left, view.Unsaved);
        }
        var leaving = LeaveAsync();
        await Task.WhenAny(leaving).ConfigureAwait(true);
        if (leaving.IsCompletedSuccessfully)
        {
            return await leaving.ConfigureAwait(true);
        }
        var incident = leaving.Exception?.InnerException is { } unexpected
            ? $"{unexpected.GetType().FullName}{Environment.NewLine}{unexpected.StackTrace}"
            : leaving.Status.ToString();
        if (incident != _reported)
        {
            _reported = incident;
            Report?.Invoke(incident);
        }
        return (false, []);
    }

    /// <summary>
    /// Ferme le coffre ; si, entre-temps, un autre coffre a pris sa place, c'est lui qui se verrouille, ou, en clair, qui
    /// revient. Les vues oublient dès que plus aucun coffre n'est ouvert, même si la fermeture a échoué.
    /// </summary>
    private async Task<bool> CloseAsync(string root)
    {
        AppState locked;
        try
        {
            locked = vaults.Lock();
        }
        catch
        {
            // La fermeture a échoué, mais le coffre n'est plus joignable : les vues oublient quand même.
            if (vaults.State().Vault is null)
            {
                forget();
            }
            throw;
        }
        // Une lecture finie juste avant la fermeture rend encore son résultat : il arrive avant l'oubli.
        await Dispatcher.Yield(DispatcherPriority.Background);
        if (locked.Locked is not { } closed)
        {
            // Rien n'a été fermé : le coffre ouvert maintenant est en clair, son espace de travail revient.
            shell.ShowWorkspace();
            return KeepOpen();
        }
        forget();
        if (closed != root)
        {
            VaultStartup.ShowUnlock(shell, vaults, picker, locked, changed);
        }
        return true;
    }
}
