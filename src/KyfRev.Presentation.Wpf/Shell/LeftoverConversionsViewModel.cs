using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Application.UseCases;
using KyfRev.DesignSystem.Controls;

namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>
/// Les dossiers temporaires de conversion restés sur ce poste (rangée 61). Au lancement, une bande au-dessus de toute page en
/// signale un, le plus ancien d'abord ; quand il s'en va (« Plus tard », ou retiré), le suivant paraît. « Afficher dans
/// l'Explorateur » le montre ; « Retirer… » demande une fois, puis l'efface pour de bon, hors du fil de l'interface, dans la même
/// fenêtre, qui reste ouverte jusqu'à l'issue. Réussi, une pastille le dit ; un élément qui ne s'efface pas, la fenêtre le dit
/// sous son texte, recompte ce qui reste et propose de réessayer ; un dossier qui a changé depuis la conversion n'est pas touché,
/// une pastille le dit. « Annuler » pendant l'effacement l'arrête entre deux éléments : la fenêtre se ferme, la bande reste, et
/// « Retirer… » attend que l'arrêt soit vu. Une erreur imprévue n'est pas rattrapée : elle remonte au fil de l'interface.
/// </summary>
public sealed partial class LeftoverConversionsViewModel : ObservableObject
{
    /// <summary>Pas de bande : pas de phrase.</summary>
    private static readonly LeftoverSentence NoSentence = new(string.Empty, string.Empty, string.Empty);

    private readonly ConversionLeftoverUseCases _leftovers;

    /// <summary>Les dossiers à signaler après celui de la bande, du plus ancien au plus récent.</summary>
    private readonly Queue<ConversionLeftover> _waiting = new();

    /// <summary>L'effacement en cours : « Annuler » l'arrête entre deux éléments.</summary>
    private CancellationTokenSource? _purging;

    /// <summary>La phrase de la bande, faite une fois quand son dossier change.</summary>
    private LeftoverSentence _sentence = NoSentence;

    /// <summary>Le numéro du dernier compte, ou du dernier effacement : un compte dépassé par l'un ou l'autre ne s'affiche pas.</summary>
    private int _counts;

    /// <summary>Les dossiers de conversion restés, tels que <paramref name="leftovers"/> les vérifie, les mesure et les retire.</summary>
    public LeftoverConversionsViewModel(ConversionLeftoverUseCases leftovers)
    {
        ArgumentNullException.ThrowIfNull(leftovers);
        _leftovers = leftovers;
    }

    /// <summary>Montre un dossier dans l'Explorateur, sélectionné dans son dossier parent ; rien : le bouton ne fait rien.</summary>
    public Action<string>? Reveal { get; init; }

    /// <summary>Le dossier que signale la bande ; rien : pas de bande.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBanner), nameof(Before), nameof(Strong), nameof(After), nameof(Folder))]
    public partial ConversionLeftover? Current { get; private set; }

    /// <summary>La bande se montre.</summary>
    public bool HasBanner => Current is not null;

    /// <summary>La phrase de la bande, jusqu'au gras.</summary>
    public string Before => _sentence.Before;

    /// <summary>Le gras de la phrase : « en clair » après un déchiffrement ; rien sinon.</summary>
    public string Strong => _sentence.Strong;

    /// <summary>La phrase de la bande, après le gras.</summary>
    public string After => _sentence.After;

    /// <summary>Le chemin complet du dossier de la bande : son infobulle, et ce que le lecteur d'écran en dit de plus.</summary>
    public string Folder => Current?.Folder ?? string.Empty;

    /// <summary>La phrase de la bande, une fois, quand elle paraît : le lecteur d'écran l'annonce, poliment.</summary>
    [ObservableProperty]
    public partial string Announcement { get; private set; } = string.Empty;

    /// <summary>
    /// Le dossier dont parle la fenêtre de retrait. Il y reste une fois la fenêtre fermée : elle s'efface encore un instant, et ne
    /// doit pas montrer le dossier suivant pendant ce temps.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AskedName), nameof(AskedFolder), nameof(ConfirmText))]
    public partial ConversionLeftover? Asked { get; private set; }

    /// <summary>Le nom du dossier, en gras dans la fenêtre.</summary>
    public string AskedName => Asked?.Name ?? string.Empty;

    /// <summary>Son chemin complet, en police de code dans la fenêtre.</summary>
    public string AskedFolder => Asked?.Folder ?? string.Empty;

    /// <summary>Ce que l'effacement implique : après un déchiffrement, qu'une partie du coffre en clair s'y trouve.</summary>
    public string ConfirmText => Asked is { } asked ? LeftoverText.ConfirmOf(asked.Kind) : string.Empty;

    /// <summary>La fenêtre de retrait est ouverte.</summary>
    [ObservableProperty]
    public partial bool IsConfirming { get; private set; }

    /// <summary>
    /// L'effacement est en cours : le bouton principal dit « Retrait… », le focus attend sur « Annuler », et « Retirer… » ne
    /// rouvre pas la fenêtre tant qu'un effacement arrêté n'a pas rendu la main.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConfirmLabel), nameof(CanConfirm))]
    [NotifyCanExecuteChangedFor(nameof(RetireCommand))]
    public partial bool IsWorking { get; private set; }

    /// <summary>« 714 fichiers · 180 Mo » ; rien tant que le dossier n'est pas compté, ou s'il ne se compte pas.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasContents))]
    public partial string? ContentsLine { get; private set; }

    /// <summary>Le dossier est compté.</summary>
    public bool HasContents => ContentsLine is not null;

    /// <summary>Ce qui ne s'est pas effacé, dans la fenêtre ; rien sinon.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(ConfirmLabel))]
    public partial string? Error { get; private set; }

    /// <summary>Un élément ne s'est pas effacé.</summary>
    public bool HasError => Error is not null;

    /// <summary>Le bouton principal : « Retirer », « Retrait… » pendant l'effacement, « Réessayer » après un échec.</summary>
    public string ConfirmLabel => IsWorking ? LeftoverText.Retiring : HasError ? LeftoverText.Retry : LeftoverText.Confirm;

    /// <summary>Le bouton principal répond : rien n'est en cours.</summary>
    public bool CanConfirm => !IsWorking;

    /// <summary>La pastille « Dossier retiré. » se montre.</summary>
    [ObservableProperty]
    public partial bool HasRemoved { get; private set; }

    /// <summary>La pastille « Ce dossier a changé depuis la conversion… » se montre.</summary>
    [ObservableProperty]
    public partial bool HasChanged { get; private set; }

    /// <summary>
    /// La tournée du lancement, hors du fil de l'interface : les dossiers à signaler s'ajoutent à la file, et la bande paraît
    /// sur le plus ancien.
    /// </summary>
    public async Task StartAsync()
    {
        var signaled = await Task.Run(_leftovers.ToSignal).ConfigureAwait(true);
        foreach (var leftover in signaled)
        {
            _waiting.Enqueue(leftover);
        }
        if (Current is null)
        {
            Next();
        }
    }

    /// <summary>
    /// La tournée du lancement, que l'application lance sans l'attendre : une erreur imprévue n'y reste pas cachée, elle remonte
    /// au fil de l'interface, où l'application la consigne comme un arrêt inattendu.
    /// </summary>
    public void Start() => Surface(StartAsync());

    /// <summary>
    /// Annonce de nouveau la bande : sa première annonce s'est faite fenêtre cachée (kyfRev lancé dans la barre d'état), quand
    /// aucun lecteur d'écran ne pouvait l'entendre.
    /// </summary>
    public void AnnounceAgain()
    {
        var text = Announcement;
        Announcement = string.Empty;
        Announcement = text;
    }

    /// <summary>
    /// Le bouton choisi dans la fenêtre. « Retirer » (ou « Réessayer ») efface, la fenêtre restant ouverte ; « Annuler » et Échap
    /// la ferment, et arrêtent un effacement en cours entre deux éléments : ce qui est retiré l'est, la bande reste.
    /// </summary>
    public void Answer(DialogChoice choice)
    {
        if (choice != DialogChoice.Primary || Asked is not { } asked)
        {
            _purging?.Cancel();
            IsConfirming = false;
            return;
        }
        // La fenêtre se referme d'elle-même sur son bouton : rouverte dans le même geste, elle garde sa carte à l'écran (le
        // dialogue ne rejoue pas son arrivée), et c'est là que l'effacement se suit.
        IsConfirming = false;
        IsConfirming = true;
        if (!IsWorking)
        {
            Surface(PurgeAsync(asked));
        }
    }

    /// <summary>
    /// Une tâche que rien n'attend : une erreur imprévue n'y reste pas, elle remonte au fil de l'interface, où l'application la
    /// consigne comme un arrêt inattendu (comme celle d'une commande).
    /// </summary>
    private static async void Surface(Task task) => await task.ConfigureAwait(true);

    /// <summary>Le dossier suivant paraît dans la bande ; plus aucun : elle s'en va.</summary>
    private void Next()
    {
        Current = _waiting.Count > 0 ? _waiting.Dequeue() : null;
        // Vidée d'abord : deux dossiers de même nom s'annoncent chacun.
        Announcement = string.Empty;
        Announcement = _sentence.Text;
    }

    /// <summary>La phrase de la bande suit son dossier : faite ici, une fois, et non à chaque lecture de ses morceaux.</summary>
    partial void OnCurrentChanged(ConversionLeftover? value) => _sentence = value is null ? NoSentence : LeftoverText.BannerOf(value);

    /// <summary>
    /// Efface le dossier hors du fil de l'interface, puis dit l'issue : la bande s'en va s'il est retiré, parti ou changé ; un
    /// échec reste dans la fenêtre, si elle est encore ouverte, et la ligne du compte dit ce qui reste.
    /// </summary>
    private async Task PurgeAsync(ConversionLeftover leftover)
    {
        Error = null;
        IsWorking = true;
        // Un compte en cours ne s'affichera pas : il dirait ce que contenait le dossier avant cet effacement.
        _counts++;
        using var purging = new CancellationTokenSource();
        _purging = purging;
        LeftoverPurge purge;
        try
        {
            purge = await Task.Run(() => _leftovers.Purge(leftover, purging.Token)).ConfigureAwait(true);
        }
        finally
        {
            _purging = null;
            IsWorking = false;
        }
        // Ouverte pour ce dossier : ni « Annuler » ni Échap ne l'ont fermée pendant l'effacement.
        var open = IsConfirming && ReferenceEquals(Asked, leftover);
        switch (purge.Outcome)
        {
            case LeftoverOutcome.Held when open:
                Error = LeftoverText.HeldOf(purge.Item ?? leftover.Name);
                await CountAsync(leftover).ConfigureAwait(true);
                break;
            case LeftoverOutcome.Refused when open:
                Error = LeftoverText.RefusedOf(purge.Item ?? leftover.Name, purge.Reason ?? string.Empty);
                await CountAsync(leftover).ConfigureAwait(true);
                break;
            case LeftoverOutcome.Held or LeftoverOutcome.Refused:
                // La fenêtre a été fermée pendant l'effacement : la bande reste, ce qui reste sera signalé au lancement suivant.
                break;
            default:
                // Fermée pendant l'effacement, elle le reste : une fenêtre rouverte depuis ne se ferme pas d'elle-même.
                if (open)
                {
                    IsConfirming = false;
                }
                Settle(leftover, purge.Outcome);
                break;
        }
    }

    /// <summary>
    /// Compte le dossier hors du fil de l'interface, pour la ligne de la fenêtre ; s'il ne se compte pas, la ligne s'en va. Le
    /// compte ne s'affiche que si la fenêtre parle encore de ce dossier, et qu'aucun autre compte, ni aucun effacement, n'a
    /// commencé depuis : jusque-là, la ligne garde l'ancien compte, sans changer de hauteur.
    /// </summary>
    private async Task CountAsync(ConversionLeftover leftover)
    {
        var count = ++_counts;
        var contents = await Task.Run(() => _leftovers.Measure(leftover)).ConfigureAwait(true);
        if (count == _counts && IsConfirming && ReferenceEquals(Asked, leftover))
        {
            ContentsLine = contents is null ? null : LeftoverText.ContentsOf(contents);
        }
    }

    /// <summary>
    /// Retiré, parti, ou changé : la bande s'en va, et une pastille dit ce qui est arrivé ; arrêté, elle reste. La pastille parle
    /// du dossier de la bande : si un autre y est passé entre-temps (« Plus tard » pendant un effacement arrêté trop tard), elle
    /// se tait, pour ne pas faire croire que c'est lui qui est retiré.
    /// </summary>
    private void Settle(ConversionLeftover leftover, LeftoverOutcome outcome)
    {
        if (outcome == LeftoverOutcome.Stopped)
        {
            return;
        }
        var shown = ReferenceEquals(Current, leftover);
        if (shown)
        {
            Next();
        }
        else if (Current is not null)
        {
            return;
        }
        if (outcome == LeftoverOutcome.Done)
        {
            // Refermée d'abord : une pastille déjà effacée d'elle-même reparaît.
            HasRemoved = false;
            HasRemoved = true;
        }
        else if (outcome == LeftoverOutcome.Changed)
        {
            HasChanged = false;
            HasChanged = true;
        }
    }

    /// <summary>« Afficher dans l'Explorateur » : le dossier, sélectionné dans son dossier parent. La bande reste.</summary>
    [RelayCommand]
    private void ShowInExplorer()
    {
        if (Current is { } current)
        {
            Reveal?.Invoke(current.Folder);
        }
    }

    /// <summary>« Plus tard » : la bande se ferme pour cette fois ; rien n'est oublié, le dossier sera signalé au lancement suivant.</summary>
    [RelayCommand]
    private void Later()
    {
        if (!IsConfirming)
        {
            Next();
        }
    }

    /// <summary>
    /// « Retirer… » : la fenêtre s'ouvre sur le dossier de la bande, puis dit ce qu'il contient, compté hors du fil de
    /// l'interface ; un dossier qui ne se compte pas n'a pas cette ligne. Pas tant qu'un effacement arrêté par « Annuler » n'a
    /// pas rendu la main : son issue fermerait la fenêtre rouverte, ou parlerait d'un autre dossier.
    /// </summary>
    [RelayCommand(AllowConcurrentExecutions = true, CanExecute = nameof(CanRetire))]
    private async Task RetireAsync()
    {
        if (Current is not { } leftover || IsConfirming || IsWorking)
        {
            return;
        }
        Asked = leftover;
        Error = null;
        ContentsLine = null;
        IsConfirming = true;
        await CountAsync(leftover).ConfigureAwait(true);
    }

    /// <summary>« Retirer… » répond : aucun effacement n'est en cours.</summary>
    private bool CanRetire() => !IsWorking;

    /// <summary>La pastille « Dossier retiré. » s'est fermée.</summary>
    [RelayCommand]
    private void CloseRemoved() => HasRemoved = false;

    /// <summary>La pastille du dossier changé s'est fermée.</summary>
    [RelayCommand]
    private void CloseChanged() => HasChanged = false;
}
