using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Application.UseCases;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// L'étape « Qu'est-ce qui les distingue ? » d'une séance (rangée 33E) : les notions d'un groupe viennent d'être revues à la
/// suite ; on écrit ce qui les sépare si l'on veut, et elles viennent côte à côte. Rien ne s'écrit, rien ne compte pour le
/// calendrier : chacune a déjà été validée ou oubliée.
/// </summary>
public sealed partial class ConfusableComparisonViewModel : ObservableObject
{
    private readonly Func<Outcome<ConfusableComparison>> _load;
    private readonly Action _back;

    /// <summary>La comparaison du groupe <paramref name="group"/>, lue par <paramref name="load"/> ; <paramref name="back"/> quitte la séance.</summary>
    public ConfusableComparisonViewModel(string group, Func<Outcome<ConfusableComparison>> load, Action back)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(load);
        ArgumentNullException.ThrowIfNull(back);
        Group = group;
        _load = load;
        _back = back;
    }

    /// <summary>Le titre du groupe.</summary>
    public string Group { get; }

    /// <summary>La comparaison, une fois lue.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Caption), nameof(Intro), nameof(Notions), nameof(BandDetail), nameof(IsLoaded))]
    public partial ConfusableComparison? Comparison { get; private set; }

    /// <summary>Elle est lue.</summary>
    public bool IsLoaded => Comparison is not null;

    /// <summary>Lecture en cours.</summary>
    [ObservableProperty]
    public partial bool IsLoading { get; private set; } = true;

    /// <summary>Pourquoi elle n'a pas pu être lue.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    /// <summary>Un refus est affiché.</summary>
    public bool HasError => Error is not null;

    /// <summary>« Notions à ne pas confondre · Réseau ».</summary>
    public string Caption => ConfusablesText.CaptionOf(Comparison?.Folder ?? string.Empty);

    /// <summary>« OSPF, EIGRP et RIP viennent d'être revus à la suite… ».</summary>
    public string Intro => ConfusablesText.IntroOf(Labels);

    /// <summary>Les notions, côte à côte.</summary>
    public IReadOnlyList<ComparedNotion> Notions => Comparison?.Notions ?? [];

    /// <summary>« Routage dynamique : OSPF, EIGRP, RIP ».</summary>
    public string BandDetail => ConfusablesText.BandOf(Group, Labels);

    /// <summary>Ce qu'on a écrit de ce qui les distingue ; rien ne s'en garde.</summary>
    [ObservableProperty]
    public partial string Typed { get; set; } = string.Empty;

    /// <summary>Ce qui mène à la suite de la séance ; la séance le donne.</summary>
    [ObservableProperty]
    public partial System.Windows.Input.ICommand? Continue { get; set; }

    private List<string> Labels => [.. Notions.Select(notion => notion.Label)];

    /// <summary>Lit les notions du groupe.</summary>
    [RelayCommand]
    private async Task LoadAsync()
    {
        IsLoading = true;
        try
        {
            var outcome = await Task.Run(_load).ConfigureAwait(true);
            if (outcome.Succeeded)
            {
                Comparison = outcome.Value;
                Error = null;
            }
            else
            {
                Error = outcome.Error;
            }
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>« Retour » : la séance est quittée, gardée pour être reprise.</summary>
    [RelayCommand]
    private void Back() => _back();
}

/// <summary>Un membre du groupe, dans la fenêtre « Notions à ne pas confondre ».</summary>
/// <param name="Member">Le membre.</param>
public sealed record ConfusableRow(ConfusableMember Member)
{
    /// <summary>« OSPF ».</summary>
    public string Label => Member.Label;

    /// <summary>« Définition · Réseau ».</summary>
    public string Kind => ConfusablesText.KindOf(Member.Kind, Member.Folder);

    /// <summary>« Retirer OSPF ».</summary>
    public string RemoveName => ConfusablesText.RemoveOf(Member.Label);
}

/// <summary>
/// La fenêtre « Notions à ne pas confondre » (rangée 33E) : le nom du groupe, ce qui en fait partie (des fiches, des passages,
/// des définitions), et s'ils viennent à la suite en séance. Elle s'ouvre au clic droit sur une fiche ou une définition, et
/// depuis la piste « Grouper avec… » de « Qui résistent ». Le groupe s'écrit dans une fiche ordinaire du coffre.
/// </summary>
public sealed partial class ConfusablesDialogViewModel : ObservableObject
{
    private readonly ConfusableUseCases _confusables;
    private string? _previousName;
    private CancellationTokenSource? _search;

    /// <summary>La fenêtre, sur les cas d'usage des groupes.</summary>
    public ConfusablesDialogViewModel(ConfusableUseCases confusables)
    {
        ArgumentNullException.ThrowIfNull(confusables);
        _confusables = confusables;
    }

    /// <summary>Un groupe vient d'être enregistré : ce qui le montre se relit.</summary>
    public event EventHandler? Saved;

    /// <summary>La fenêtre est ouverte.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; private set; }

    /// <summary>Le nom du groupe.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    public partial string Name { get; set; } = string.Empty;

    /// <summary>Ce qui en fait partie, dans l'ordre.</summary>
    public ObservableCollection<ConfusableRow> Members { get; } = [];

    /// <summary>En séance, ils viennent à la suite quand l'un est dû.</summary>
    [ObservableProperty]
    public partial bool BringsOthers { get; set; } = true;

    /// <summary>Ce que l'on cherche à ajouter.</summary>
    [ObservableProperty]
    public partial string Query { get; set; } = string.Empty;

    /// <summary>Ce qui correspond à la recherche.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCandidates), nameof(ShowsNoCandidate))]
    public partial IReadOnlyList<ConfusableRow> Candidates { get; private set; } = [];

    /// <summary>Des propositions sont à montrer.</summary>
    public bool HasCandidates => Candidates.Count > 0;

    /// <summary>On cherche, et rien ne correspond.</summary>
    public bool ShowsNoCandidate => !HasCandidates && Query.Trim().Length > 0 && !IsSearching;

    /// <summary>Une recherche est en cours.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsNoCandidate))]
    public partial bool IsSearching { get; private set; }

    /// <summary>Pourquoi le groupe n'a pas pu être lu ou enregistré.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    /// <summary>Un refus est affiché.</summary>
    public bool HasError => Error is not null;

    /// <summary>L'enregistrement est en cours.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    public partial bool IsSaving { get; private set; }

    /// <summary>Ce qui vient d'être enregistré ; rien sinon.</summary>
    [ObservableProperty]
    public partial string? Done { get; private set; }

    /// <summary>
    /// Ouvre la fenêtre pour ces éléments : sur le groupe qui compte déjà le premier, s'il y en a un (les autres s'y ajoutent),
    /// sinon sur un nouveau groupe.
    /// </summary>
    /// <param name="items">Les éléments, avec leur fiche : (fiche ou passage, identifiant, fiche).</param>
    public async Task OpenAsync(IReadOnlyList<(ItemKind Kind, string Id, string SheetId)> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        Error = null;
        Done = null;
        Query = string.Empty;
        Candidates = [];
        var (group, members, refusal) = await Task.Run(() =>
        {
            var found = new List<ConfusableMember>();
            ConfusableGroup? existing = null;
            foreach (var (kind, id, sheetId) in items)
            {
                var member = _confusables.Member(kind, id, sheetId);
                if (!member.Succeeded)
                {
                    return (null, found, member.Error);
                }
                if (member.Value is { } known)
                {
                    found.Add(known);
                }
            }
            if (found.Count > 0)
            {
                var first = _confusables.GroupOf(found[0].ItemKind, found[0].Id);
                existing = first.Succeeded ? first.Value : null;
            }
            return (existing, found, (string?)null);
        }).ConfigureAwait(true);
        _previousName = group?.Name;
        Name = group?.Name ?? string.Empty;
        BringsOthers = group?.BringsOthers ?? true;
        Members.Clear();
        foreach (var member in (group?.Members ?? []).Concat(members).DistinctBy(member => (member.ItemKind, member.Id)))
        {
            Members.Add(new ConfusableRow(member));
        }
        Error = refusal;
        NotifySave();
        // Fermée puis ouverte : la fenêtre s'ouvre même si elle a été refermée sans passer par ici.
        IsOpen = false;
        IsOpen = true;
    }

    partial void OnQueryChanged(string value) => _ = SearchAsync(value);

    /// <summary>Cherche ce qui peut s'ajouter ; une recherche plus récente remplace celle en cours.</summary>
    private async Task SearchAsync(string query)
    {
        StopSearch();
        if (query.Trim().Length == 0)
        {
            Candidates = [];
            IsSearching = false;
            return;
        }
        var search = new CancellationTokenSource();
        _search = search;
        IsSearching = true;
        var token = search.Token;
        var outcome = await Task.Run(() => _confusables.Candidates(query, token)).ConfigureAwait(true);
        if (!ReferenceEquals(_search, search))
        {
            return;
        }
        IsSearching = false;
        Candidates = outcome.Succeeded
            ? [.. outcome.Value.Where(candidate => !Members.Any(row => row.Member.Is(candidate.ItemKind, candidate.Id))).Select(candidate => new ConfusableRow(candidate))]
            : [];
    }

    /// <summary>Ajoute une proposition au groupe ; le champ se vide pour la suivante.</summary>
    [RelayCommand]
    private void Add(ConfusableRow? row)
    {
        if (row is null || Members.Any(member => member.Member.Is(row.Member.ItemKind, row.Member.Id)))
        {
            return;
        }
        Members.Add(row);
        Query = string.Empty;
        NotifySave();
    }

    /// <summary>Retire un membre du groupe ; rien ne change dans sa fiche.</summary>
    [RelayCommand]
    private void Remove(ConfusableRow? row)
    {
        if (row is not null)
        {
            Members.Remove(row);
            NotifySave();
        }
    }

    /// <summary>Le groupe peut s'enregistrer : il a un nom et deux notions au moins.</summary>
    public bool CanSave => !IsSaving && Name.Trim().Length > 0 && Members.Count >= 2;

    /// <summary>Il manque une notion : la fenêtre le dit.</summary>
    public bool NeedsMore => Members.Count < 2;

    private void NotifySave()
    {
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(NeedsMore));
        SaveCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Écrit le groupe dans la fiche des groupes ; la fenêtre se ferme, et se rouvre sur un refus, avec sa raison.</summary>
    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        IsSaving = true;
        StopSearch();
        IsOpen = false;
        try
        {
            var (previous, name, members, brings) = (_previousName, Name.Trim(), Members.Select(row => row.Member).ToList(), BringsOthers);
            var outcome = await Task.Run(() => _confusables.Save(previous, name, members, brings)).ConfigureAwait(true);
            if (!outcome.Succeeded)
            {
                Error = outcome.Error;
                IsOpen = true;
                return;
            }
            Error = null;
            _previousName = name;
            Done = ConfusablesText.SavedOf(name);
            Saved?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            IsSaving = false;
        }
    }

    /// <summary>« Annuler » ou Échap : rien ne s'écrit.</summary>
    [RelayCommand]
    private void Cancel()
    {
        StopSearch();
        IsOpen = false;
        Error = null;
    }

    /// <summary>Arrête la recherche en cours : ce qu'elle trouverait ne compte plus.</summary>
    private void StopSearch()
    {
        if (_search is { } search)
        {
            // Elle n'est pas libérée : la recherche partie la lit peut-être encore ; sans minuterie, rien n'est à libérer.
            _search = null;
            search.Cancel();
        }
    }
}
