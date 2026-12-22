using CommunityToolkit.Mvvm.ComponentModel;

namespace KyfRev.Presentation.Wpf.Shell;

/// <remarks>
/// Changer de vue sans perdre de texte (rangée 60, lot 2) : quitter la page affichée suit le déroulé de la fermeture, avec le départ
/// pour fin au lieu de la fenêtre qui se ferme.
/// <list type="bullet">
/// <item>Seule la page affichée est attendue, et seulement si elle disparaît quand on la quitte (une fiche, une séance, un fichier
/// pris d'ailleurs) : les vues qui gardent un brouillon (Définitions, Schémas, Citations) se quittent sans attendre ; la fermeture
/// et le verrouillage les rattrapent. Changer de coffre les fait toutes oublier : elles sont alors toutes attendues.</item>
/// <item>Rien à enregistrer : on arrive dans le même appel, sans rien montrer. Sinon la pastille « Enregistrement avant de quitter
/// la fiche… » à une demi-seconde, les essais, puis le message, dont les textes disent où l'on va ; dès que c'est enregistré, on
/// arrive. « Revenir » : on reste, la sélection du menu revient à la vue affichée.</item>
/// <item>Une autre demande pendant l'attente change la destination : la dernière l'emporte (K1), un fichier reçu compris. La
/// fermeture prend la place d'un départ, avec ses propres textes, et la destination est oubliée.</item>
/// </list>
/// Un départ ne touche ni à <see cref="Kept"/>, ni à <see cref="Settled"/>, ni à <see cref="Ended"/>, ni à <see cref="MayClose"/> :
/// ils restent ceux de la fermeture.
/// </remarks>
public sealed partial class LeavingFlow
{
    /// <summary>Ce qui fait arriver à la destination du départ en cours ; rien hors d'un départ.</summary>
    private Action? _arrive;

    /// <summary>Le nom de la destination du départ en cours, pour ses textes ; rien quand il n'est pas connu.</summary>
    private string? _destination;

    /// <summary>
    /// Le tour en cours est pressé : il vient de « Revenir » d'une fermeture, qui a déjà attendu (L1). Son premier essai est attendu,
    /// pas les suivants : ce qui reste après lui se dit tout de suite.
    /// </summary>
    private bool _hurried;

    /// <summary>Le départ qui commence est pressé : il vient de « Revenir » d'une fermeture, qui a déjà attendu (L1).</summary>
    private bool _impatient;

    /// <summary>Le départ en cours change de coffre : les vues qui gardent un brouillon sont attendues aussi.</summary>
    private bool _everything;

    /// <summary>Un départ est en cours : de la demande à l'arrivée, ou au retour sur la page.</summary>
    public bool IsDeparting { get; private set; }

    /// <summary>Le départ en cours a fini : arrivé, revenu sur la page, ou devenu une fermeture.</summary>
    public event EventHandler? DepartureEnded;

    /// <summary>« Enregistrement avant de fermer… », ou pendant un départ « Enregistrement avant de quitter la fiche… ».</summary>
    [ObservableProperty]
    public partial string WaitingText { get; private set; } = ClosingText.Waiting;

    /// <summary>
    /// Quitte la page affichée, puis <paramref name="arrive"/> change la vue. Vrai si l'on est arrivé dans le même appel : rien
    /// n'était à enregistrer, ou la page ne s'attend pas. Faux sinon : l'arrivée viendra une fois la page enregistrée, ou jamais si
    /// l'on revient. Pendant un départ, la destination change, et c'est elle que le message nomme ; pendant une fermeture ou un
    /// verrouillage, rien ne part.
    /// </summary>
    /// <param name="arrive">Ce qui change la vue, une fois la page quittée.</param>
    /// <param name="destination">Le nom de la destination, pour le message ; rien s'il n'est pas connu.</param>
    /// <param name="everything">Attend aussi les vues qui gardent un brouillon : on change de coffre, et elles l'oublieraient.</param>
    public bool Leave(Action arrive, string? destination = null, bool everything = false)
    {
        ArgumentNullException.ThrowIfNull(arrive);
        if (IsBusy)
        {
            if (IsDeparting)
            {
                _arrive = arrive;
                _destination = destination;
                _everything = everything;
                if (IsDialogOpen && _shownGroup.Count > 0)
                {
                    Present(_shownGroup);
                }
            }
            return false;
        }
        // Jamais deux demandes de finir à la fois sur la page : le verrouillage en fait déjà une. L'essai d'un verrouillage resté à
        // faire, lui, laisse passer : le premier essai du départ vient après lui.
        if (LockRetry?.Invoke() is null && Locking?.Invoke() is { IsCompleted: false })
        {
            return false;
        }
        if (!everything && (_shell.Current.Page is not ILeaving page || (TryRead(() => _drafts().ToList(), out var drafts) && drafts.Any(view => ReferenceEquals(view, page)))))
        {
            arrive();
            return true;
        }
        var run = ++_run;
        IsBusy = true;
        IsDeparting = true;
        WaitingText = ClosingText.WaitingView;
        _arrive = arrive;
        _destination = destination;
        _everything = everything;
        Reset();
        _hurried = _impatient;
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

    /// <summary>
    /// Quitte la page affichée, ou toutes les vues (<paramref name="everything"/>), pour ce que l'on fera ensuite soi-même (changer de
    /// coffre, ajouter un fichier au coffre) : vrai une fois tout enregistré, ou laissé comme on l'a choisi ; faux si l'on est revenu,
    /// si une autre vue a été demandée entre-temps, ou si une fermeture ou un verrouillage est en cours.
    /// </summary>
    public async Task<bool> DepartAsync(string? destination = null, bool everything = false)
    {
        var arrived = false;
        if (!Leave(() => arrived = true, destination, everything))
        {
            await DepartedAsync().ConfigureAwait(true);
        }
        return arrived;
    }

    /// <summary>La fin du départ en cours : arrivé, revenu sur la page, ou devenu une fermeture ; tout de suite sans départ.</summary>
    public async Task DepartedAsync()
    {
        if (!IsDeparting)
        {
            return;
        }
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnEnded(object? sender, EventArgs e) => ended.TrySetResult();
        DepartureEnded += OnEnded;
        try
        {
            await ended.Task.ConfigureAwait(true);
        }
        finally
        {
            DepartureEnded -= OnEnded;
        }
    }

    /// <summary>La vue affichée est demandée de nouveau pendant un départ : on y reste, comme avec « Revenir ».</summary>
    public void Stay()
    {
        if (IsDeparting)
        {
            _run++;
            Keep();
        }
    }

    /// <summary>Ce que chaque tour oublie du précédent : ce qu'on a laissé, ce qui a été vu, ce que le message a nommé.</summary>
    private void Reset()
    {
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
        _hurried = false;
    }

    /// <summary>Le départ est fini, ou devient une fermeture : sa destination est oubliée, ses textes aussi.</summary>
    private void EndDeparture()
    {
        IsDeparting = false;
        _arrive = null;
        _destination = null;
        _everything = false;
        WaitingText = ClosingText.Waiting;
        DepartureEnded?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>La page est quittée : plus de voile ni de message, puis la vue change.</summary>
    private void Arrive()
    {
        var arrive = _arrive;
        IsBusy = false;
        IsPageHidden = false;
        _shell.IsLeaving = false;
        OnPropertyChanged(nameof(IsWaiting));
        _letting = null;
        _shown = null;
        _shownGroup = [];
        EndDeparture();
        arrive?.Invoke();
    }
}
