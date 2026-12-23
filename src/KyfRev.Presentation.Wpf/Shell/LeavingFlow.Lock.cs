namespace KyfRev.Presentation.Wpf.Shell;

/// <remarks>
/// Un verrouillage qui dure (<see cref="VaultLocking"/>) a la même attente que la fermeture : le voile, et la pastille
/// « Enregistrement avant de verrouiller… ». Une fermeture demandée pendant ce temps la prend à son compte.
/// </remarks>
public sealed partial class LeavingFlow
{
    /// <summary>Le voile et la pastille sont ceux d'un verrouillage.</summary>
    private bool _coversLock;

    /// <summary>L'essai en cours sur les vues, même celui d'un départ arrêté depuis : jamais deux à la fois ; rien : aucun.</summary>
    internal Task? Attempting => _attempt is { IsCompleted: false } running ? running : null;

    /// <summary>Le verrouillage dure : la saisie s'arrête, et la pastille le dit ; rien pendant une fermeture, qui a les siens.</summary>
    internal void CoverLock()
    {
        if (!IsBusy)
        {
            _coversLock = true;
            WaitingText = ClosingText.WaitingLock;
            Cover();
        }
    }

    /// <summary>Le verrouillage a fini, ou reste à faire : la saisie revient ; vrai si elle était arrêtée pour lui.</summary>
    internal bool UncoverLock()
    {
        if (!_coversLock)
        {
            return false;
        }
        _coversLock = false;
        WaitingText = ClosingText.Waiting;
        _shell.IsLeaving = false;
        OnPropertyChanged(nameof(IsWaiting));
        return true;
    }
}
