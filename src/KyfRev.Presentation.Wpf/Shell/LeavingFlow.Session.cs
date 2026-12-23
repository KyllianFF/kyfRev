using System.Windows.Threading;

namespace KyfRev.Presentation.Wpf.Shell;

/// <remarks>
/// Quand Windows ferme la session : la fermeture commence ou continue sans rien montrer tant que Windows attend la réponse, se
/// donne trois secondes pour finir, puis montre son message si elle a retenu l'arrêt.
/// </remarks>
public sealed partial class LeavingFlow
{
    /// <summary>
    /// Windows demande s'il peut fermer la session : la fermeture commence, ou continue, sans rien attendre. Vrai si rien ne reste
    /// à enregistrer : elle est finie, la fenêtre peut se fermer. Jusqu'à la réponse (<see cref="AnswersWindows"/>), rien ne
    /// s'ouvre et la fenêtre ne se ferme pas d'elle-même.
    /// </summary>
    public bool BeginSessionEnd()
    {
        // Rien d'asynchrone n'a encore tourné : la retenue est en place avant la moindre suite de la fermeture.
        // Un départ en cours devient la fermeture (Request).
        var nothingLeft = (!IsBusy || IsDeparting) && Request();
        AnswersWindows = true;
        return nothingLeft;
    }

    /// <summary>
    /// Windows ferme la session : la fermeture en cours a <see cref="SessionPatience"/> pour finir, le fil de l'interface tournant
    /// pendant ce temps, une fiche tenue réessayée comme d'habitude ; une fermeture qui a déjà dit ce qui reste essaie une fois de
    /// plus. Vrai si tout est enregistré, gardé à part, ou laissé comme on l'a choisi : la fermeture est finie, et la fenêtre peut se
    /// fermer.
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
            if (IsBusy && !_answering && _lockWait is not { IsCompleted: false } && _lastIsWhole && ToAsk(Remaining(_last)).Count == 0)
            {
                // Le temps de Windows est passé, mais tout ce qui reste est gardé à part.
                Finish(closeWindow: true);
            }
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
        var remaining = ToAsk(Remaining(left));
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
            // Finie sans fermer la fenêtre, elle laissait le voile : kyfRev reste, la saisie revient.
            IsPageHidden = false;
            _shell.IsLeaving = false;
            OnPropertyChanged(nameof(IsWaiting));
        }
    }
}
