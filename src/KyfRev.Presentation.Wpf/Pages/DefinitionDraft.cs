using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// Une nouvelle définition, écrite depuis la vue « Définitions » : son terme, son explication, et l'endroit d'une fiche où
/// l'accrocher. Une définition s'attache à un mot écrit dans une fiche : à mesure qu'on tape le terme, la vue cherche où il est
/// écrit et propose ces endroits, le premier choisi d'avance.
/// </summary>
public sealed partial class DefinitionDraft : ObservableObject, IDisposable
{
    private readonly DefinitionsPageViewModel _page;
    private readonly Func<string, CancellationToken, IReadOnlyList<DefinitionPlace>> _find;
    private readonly TimeSpan _pause;

    /// <summary>Le terme repris de la recherche à l'ouverture : il n'a pas été écrit ici, et le perdre ne perd rien.</summary>
    private readonly string _proposed;
    private CancellationTokenSource? _search;

    internal DefinitionDraft(DefinitionsPageViewModel page, Func<string, CancellationToken, IReadOnlyList<DefinitionPlace>> find, TimeSpan pause, string term)
    {
        _page = page;
        _find = find;
        _pause = pause;
        _proposed = term.Trim();
        Term = term;
    }

    /// <summary>Le terme à définir.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string Term { get; set; }

    /// <summary>Son explication.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string Explanation { get; set; } = string.Empty;

    /// <summary>Le terme se marquera dans toutes les fiches qui le contiennent ; sinon, seulement là où il est défini.</summary>
    [ObservableProperty]
    public partial bool IsMarkedEverywhere { get; set; } = true;

    /// <summary>Les endroits où le terme est écrit.</summary>
    public ObservableCollection<DefinitionPlace> Places { get; } = [];

    /// <summary>L'endroit choisi pour accrocher la définition.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial DefinitionPlace? ChosenPlace { get; set; }

    /// <summary>La recherche des endroits est en cours.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlacesHeading), nameof(HasNoPlace), nameof(OffersLexicon), nameof(SaveLabel), nameof(LexiconOffer))]
    public partial bool IsSearching { get; private set; }

    /// <summary>Le terme cherché a été cherché jusqu'au bout.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlacesHeading), nameof(HasNoPlace), nameof(OffersLexicon), nameof(SaveLabel), nameof(LexiconOffer))]
    public partial string? Searched { get; private set; }

    /// <summary>Le terme n'est écrit dans aucune fiche : la définition n'a pas où s'accrocher.</summary>
    public bool HasNoPlace => !IsSearching && Searched is not null && Places.Count == 0;

    /// <summary>Ce que dit la liste des endroits : qu'elle cherche, combien elle en a trouvé, ou qu'il n'y en a pas.</summary>
    public string PlacesHeading =>
        IsSearching ? DefinitionsText.SearchingPlaces
        : Searched is null ? DefinitionsText.TypeTheTerm
        : Places.Count == 0 ? Preview is not null ? LexiconText.Where : DefinitionsText.NoPlace(Searched)
        : DefinitionsText.PlacesFound(Places.Count, Places.Count >= DefinitionPlaces.Places);

    /// <summary>L'enregistrement est en cours.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool IsSaving { get; internal set; }

    /// <summary>Ce que le coffre a refusé.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProblem))]
    public partial string? Problem { get; internal set; }

    /// <summary>Le coffre a refusé quelque chose.</summary>
    public bool HasProblem => Problem is not null;

    /// <summary>Le coffre a refusé la définition ; rien avant, ou si elle n'a pas été tentée.</summary>
    internal Refusal? Refused { get; set; }

    /// <summary>Quelque chose a été écrit ici : le fermer perdrait un brouillon. Le terme seul, repris de la recherche, n'en est pas un.</summary>
    public bool HasText => Explanation.Trim().Length > 0 || (Term.Trim() is { Length: > 0 } term && term != _proposed);

    /// <summary>Le terme et l'explication sont écrits.</summary>
    internal bool IsComplete => Term.Trim().Length > 0 && Explanation.Trim().Length > 0;

    /// <summary>Ce qui reste à enregistrer de cette définition, et pourquoi ; rien si rien n'y a été écrit.</summary>
    internal Unsaved? Remaining
    {
        get
        {
            if (!HasText)
            {
                return null;
            }
            var name = Term.Trim();
            return !IsComplete ? new Unsaved(UnsavedKind.Definition, name, UnsavedCause.Incomplete)
                : Refused is { } refusal ? UnsavedCauses.Because(UnsavedKind.Definition, name, refusal)
                : new Unsaved(UnsavedKind.Definition, name, UnsavedCause.Refused, HasNoPlace ? DefinitionsText.WrittenNowhere : null);
        }
    }

    /// <summary>La recherche des endroits lancée en dernier.</summary>
    private Task _searching = Task.CompletedTask;

    /// <summary>
    /// Attend que les endroits soient ceux du terme écrit : juste après une frappe, <see cref="ChosenPlace"/> est encore celui du
    /// terme d'avant. Une frappe de plus pendant l'attente la prolonge.
    /// </summary>
    /// <param name="patience">Le temps laissé en tout ; <see cref="Timeout.InfiniteTimeSpan"/> : jusqu'au bout.</param>
    /// <returns>Faux si la recherche n'a pas fini à temps ; elle continue.</returns>
    internal async Task<bool> SettleAsync(TimeSpan patience)
    {
        var limit = Task.Delay(patience);
        while (true)
        {
            var awaited = _searching;
            if (await Task.WhenAny(awaited, limit).ConfigureAwait(true) != awaited)
            {
                return false;
            }
            await awaited.ConfigureAwait(true);
            if (ReferenceEquals(awaited, _searching))
            {
                return true;
            }
        }
    }

    /// <summary>Le brouillon peut s'enregistrer : un terme, une explication, un endroit.</summary>
    internal bool CanSave() => (!IsSaving && Term.Trim().Length > 0 && Explanation.Trim().Length > 0 && ChosenPlace is not null) || CanWriteLexicon();

    /// <inheritdoc/>
    public void Dispose()
    {
        _search?.Cancel();
        _search?.Dispose();
        _search = null;
    }

    /// <summary>
    /// Cherche où <paramref name="term"/> est écrit, après une courte pause : une frappe de plus remplace la recherche. Elle ne
    /// lève pas d'erreur : une recherche qui échoue ne trouve rien, ni ici ni dans un lexique.
    /// </summary>
    internal async Task SearchAsync(string term)
    {
        // La nouvelle recherche prend sa place avant que l'ancienne s'arrête : une frappe de plus la remplacera à son tour.
        var previous = _search;
        var search = _search = new CancellationTokenSource();
        // Pris maintenant : la source peut être libérée (le brouillon refermé) avant que la recherche ne l'emploie.
        var token = search.Token;
        try
        {
            if (previous is not null)
            {
                await previous.CancelAsync().ConfigureAwait(true);
                previous.Dispose();
            }
            await Task.Delay(_pause, token).ConfigureAwait(true);
            IsSearching = true;
            OnPropertyChanged(nameof(OffersLexicon));
            var finding = Task.Run(() => _find(term, token), token);
            await Task.WhenAny(finding).ConfigureAwait(true);
            if (!ReferenceEquals(_search, search) || finding.IsCanceled)
            {
                return;
            }
            // Une erreur que la recherche n'attendait pas : rien ne dit où ce terme est écrit. Les endroits du terme d'avant s'en
            // vont, et « Enregistrer » n'a plus où accrocher la définition, qui reste là avec son texte, comme refusée.
            IReadOnlyList<DefinitionPlace> found = [];
            if (finding.IsCompletedSuccessfully)
            {
                found = await finding.ConfigureAwait(true);
            }
            Places.Clear();
            foreach (var place in found)
            {
                Places.Add(place);
            }
            ChosenPlace = Places.FirstOrDefault();
            Searched = !finding.IsCompletedSuccessfully || term.Trim().Length == 0 ? null : term.Trim();
        }
        catch (OperationCanceledException)
        {
            // Une frappe plus récente cherche à sa place : ses endroits remplaceront ceux-ci.
            return;
        }
        finally
        {
            if (ReferenceEquals(_search, search))
            {
                IsSearching = false;
                OfferLexicon();
            }
        }
    }

    partial void OnTermChanged(string value)
    {
        OnPropertyChanged(nameof(HasText));
        Refused = null;
        _searching = SearchAsync(value);
    }

    partial void OnExplanationChanged(string value)
    {
        OnPropertyChanged(nameof(HasText));
        Refused = null;
        if (OffersLexicon)
        {
            _ = RefreshPreviewAsync();
        }
    }

    /// <summary>
    /// « Enregistrer », ou « Écrire et définir » : la définition va là où le terme écrit maintenant se trouve, pas celui d'avant.
    /// Si ce terme n'est écrit nulle part, « Enregistrer » n'écrit rien : la vue propose alors le lexique, et montre d'abord la
    /// ligne qui y serait écrite.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        var writes = ChosenPlace is null && OffersLexicon;
        await SettleAsync(Timeout.InfiniteTimeSpan).ConfigureAwait(true);
        if (!ReferenceEquals(_page.Draft, this))
        {
            // Refermé pendant l'attente.
            return;
        }
        if (ChosenPlace is not null)
        {
            await _page.CreateAsync(this).ConfigureAwait(true);
        }
        else if (writes)
        {
            await _page.CreateInLexiconAsync(this).ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private void Cancel() => _page.CloseDraft();
}
