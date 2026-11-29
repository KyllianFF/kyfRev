using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Application.Text;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Le ton du choix d'une partie, dans la liste et sur sa carte.</summary>
public enum MergeTone
{
    /// <summary>Identique : rien à décider.</summary>
    Neutral,

    /// <summary>Réglée.</summary>
    Settled,

    /// <summary>Reprise, gardée ou laissée d'office : à vérifier d'un coup d'œil.</summary>
    Taken,

    /// <summary>À régler.</summary>
    Pending,
}

/// <summary>Une partie de la fiche à fusionner : ses deux versions, les mots qui changent, et ce qu'on en garde.</summary>
public sealed partial class MergePartViewModel : ObservableObject
{
    internal MergePartViewModel(ConflictMergeViewModel merge, MergePart part, int count)
    {
        Merge = merge;
        Part = part;
        Count = count;
        Choice = part.DefaultChoice;
        HandText = part.Here?.Body ?? part.Copy?.Body ?? string.Empty;
        var (here, copy) = WordDiff.Of(part.Here?.Body ?? string.Empty, part.Copy?.Body ?? string.Empty);
        // Une partie d'un seul côté n'a rien à comparer : son texte est montré tel quel.
        HereRuns = part.Kind is MergePartKind.Same or MergePartKind.OnlyHere ? [new WordRun(part.Here!.Body, false)] : here;
        CopyRuns = part.Kind switch
        {
            MergePartKind.Same => [],
            MergePartKind.OnlyCopy => [new WordRun(part.Copy!.Body, false)],
            _ => copy,
        };
    }

    /// <summary>La fusion.</summary>
    public ConflictMergeViewModel Merge { get; }

    /// <summary>La partie.</summary>
    public MergePart Part { get; }

    private int Count { get; }

    /// <summary>Son numéro, à partir de 1.</summary>
    public int Number => Part.Index + 1;

    /// <summary>Son titre : « En-tête (étiquettes) », « Début de la fiche », ou son titre.</summary>
    public string Title => Part.IsHeader ? MergeText.HeaderPart : Part.Title.Length == 0 ? MergeText.StartPart : Part.Title;

    /// <summary>« 4 · Métaphase ».</summary>
    public string Numbered => MergeText.NumberedOf(Number, Title);

    /// <summary>« Partie 4 sur 7 : Métaphase », dans la liste déroulante.</summary>
    public string Pick => MergeText.PickOf(Number, Count, Title);

    /// <summary>La partie diffère d'une copie à l'autre : elle a sa carte.</summary>
    public bool Differs => Part.Kind != MergePartKind.Same;

    /// <summary>Elle n'est que dans la copie.</summary>
    public bool OnlyCopy => Part.Kind == MergePartKind.OnlyCopy;

    /// <summary>Elle n'est que sur ce poste.</summary>
    public bool OnlyHere => Part.Kind == MergePartKind.OnlyHere;

    /// <summary>Elle est sur les deux postes, et diffère.</summary>
    public bool IsDifferent => Part.Kind == MergePartKind.Different;

    /// <summary>« Les deux » a un sens pour elle.</summary>
    public bool AllowsBoth => Part.Allows(MergeChoice.BothHereFirst);

    /// <summary>Ce qu'on en garde.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status), nameof(StatusLong), nameof(ShortStatus), nameof(Tone), nameof(IsSettled), nameof(IsHereKept), nameof(IsCopyKept), nameof(IsLeft), nameof(LeaveLabel), nameof(Spoken))]
    public partial MergeChoice Choice { get; private set; }

    /// <summary>Le texte écrit à la main.</summary>
    [ObservableProperty]
    public partial string HandText { get; set; }

    /// <summary>Le champ « à la main » est ouvert.</summary>
    [ObservableProperty]
    public partial bool IsHandOpen { get; private set; }

    /// <summary>C'est la partie montrée en grand.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsExpanded))]
    public partial bool IsCurrent { get; internal set; }

    /// <summary>Sa carte est ouverte : la partie en cours, ou une partie qui n'est que d'un côté.</summary>
    public bool IsExpanded => IsCurrent || OnlyCopy || OnlyHere;

    /// <summary>Les mots de la version de ce poste, ceux qui changent marqués.</summary>
    public ImmutableArray<WordRun> HereRuns { get; }

    /// <summary>Ceux de la copie.</summary>
    public ImmutableArray<WordRun> CopyRuns { get; }

    /// <summary>La partie est réglée.</summary>
    public bool IsSettled => Choice != MergeChoice.Unresolved;

    /// <summary>La version de ce poste passe dans la fiche.</summary>
    public bool IsHereKept => Choice is MergeChoice.Here or MergeChoice.BothHereFirst or MergeChoice.BothCopyFirst;

    /// <summary>Celle de la copie passe dans la fiche.</summary>
    public bool IsCopyKept => Choice is MergeChoice.Copy or MergeChoice.BothHereFirst or MergeChoice.BothCopyFirst;

    /// <summary>Elle est laissée de côté.</summary>
    public bool IsLeft => Choice == MergeChoice.Leave;

    /// <summary>« Laisser », ou « Reprendre » si elle est laissée.</summary>
    public string LeaveLabel => IsLeft ? MergeText.TakeBack : MergeText.Leave;

    /// <summary>« différence 2 sur 4 ».</summary>
    public string Position => Merge.PositionOf(this);

    /// <summary>« les deux », « à régler »… dans la liste des parties.</summary>
    public string Status => (Part.Kind, Choice) switch
    {
        (MergePartKind.Same, _) => MergeText.StatusSame,
        (_, MergeChoice.Unresolved) => MergeText.StatusPending,
        (_, MergeChoice.Leave) => MergeText.StatusLeft,
        (_, MergeChoice.Hand) => MergeText.StatusHand,
        (MergePartKind.OnlyCopy, _) => MergeText.StatusTaken,
        (MergePartKind.OnlyHere, _) => MergeText.StatusKept,
        (_, MergeChoice.Here) => MergeText.StatusHere,
        (_, MergeChoice.Copy) => MergeText.StatusCopy,
        _ => MergeText.StatusBoth,
    };

    /// <summary>Ce qu'on en garde, en clair, sur sa carte.</summary>
    public string StatusLong => (Part.Kind, Choice) switch
    {
        (MergePartKind.OnlyCopy, MergeChoice.Leave) => MergeText.LongCopyLeft,
        (MergePartKind.OnlyHere, MergeChoice.Leave) => MergeText.LongHereLeft,
        (_, MergeChoice.Unresolved) => MergeText.LongPending,
        (_, MergeChoice.Hand) => MergeText.LongHand,
        (MergePartKind.OnlyCopy, _) => MergeText.LongTaken,
        (MergePartKind.OnlyHere, _) => MergeText.LongKept,
        (_, MergeChoice.Here) => MergeText.LongHere,
        (_, MergeChoice.Copy) => MergeText.LongCopy,
        (_, MergeChoice.BothCopyFirst) => MergeText.LongBothCopyFirst,
        _ => MergeText.LongBothHereFirst,
    };

    /// <summary>Ce qu'on en garde, à l'étroit : le mot de la liste, sauf pour une partie d'un seul côté, qui dit lequel.</summary>
    public string ShortStatus => OnlyCopy || OnlyHere ? StatusLong : Status;

    /// <summary>Le ton de son état.</summary>
    public MergeTone Tone => (Part.Kind, Choice) switch
    {
        (MergePartKind.Same, _) => MergeTone.Neutral,
        (_, MergeChoice.Unresolved) => MergeTone.Pending,
        (MergePartKind.OnlyCopy or MergePartKind.OnlyHere, not MergeChoice.Hand) => MergeTone.Taken,
        _ => MergeTone.Settled,
    };

    /// <summary>Ce que dit le lecteur d'écran : la partie, son état, puis les deux versions.</summary>
    public string Spoken => MergeText.SpokenOf(
        Differs ? $"{Title}, {Position}" : Title,
        Status,
        Part.Here?.Body is { Length: > 0 } here ? here : MergeText.AbsentHere,
        Part.Copy?.Body is { Length: > 0 } copy ? copy : MergeText.AbsentCopy);

    /// <summary>Le texte de la partie dans la fiche fusionnée.</summary>
    internal string Text => Part.TextOf(Choice, HandText);

    /// <summary>Ce que le compte rendu en dit, une fois fusionnée.</summary>
    internal string DoneLine => MergeText.DoneLineOf(Title, Choice switch
    {
        MergeChoice.BothHereFirst => "les deux, celle de ce poste puis celle de la copie",
        MergeChoice.BothCopyFirst => "les deux, celle de la copie puis celle de ce poste",
        _ => Status switch
        {
            MergeText.StatusHere => "celle de ce poste",
            MergeText.StatusCopy => "celle de la copie",
            MergeText.StatusTaken => "reprise de la copie",
            MergeText.StatusKept => "gardée de ce poste",
            MergeText.StatusLeft => "laissée de côté",
            _ => "écrite à la main",
        },
    });

    /// <summary>Choisit ce qu'on garde, si ce choix a un sens pour la partie.</summary>
    internal bool Choose(MergeChoice choice)
    {
        if (!Part.Allows(choice))
        {
            return false;
        }
        Choice = choice;
        if (choice != MergeChoice.Hand)
        {
            IsHandOpen = false;
        }
        Merge.Changed();
        return true;
    }

    /// <summary>« Garder ceci » (Alt+1) : la version de ce poste.</summary>
    [RelayCommand]
    private void KeepHere() => Choose(MergeChoice.Here);

    /// <summary>« Garder cela » (Alt+2) : la version de la copie.</summary>
    [RelayCommand]
    private void KeepCopy() => Choose(MergeChoice.Copy);

    /// <summary>« Les deux » (Alt+3) : celle de ce poste, puis celle de la copie.</summary>
    [RelayCommand]
    private void KeepBoth() => Choose(MergeChoice.BothHereFirst);

    /// <summary>« Les deux » : celle de la copie, puis celle de ce poste.</summary>
    [RelayCommand]
    private void KeepBothCopyFirst() => Choose(MergeChoice.BothCopyFirst);

    /// <summary>« Écrire à la main… » : le champ s'ouvre avec ce qui est gardé, ou la version de ce poste.</summary>
    [RelayCommand]
    private void WriteByHand()
    {
        if (!Part.Allows(MergeChoice.Hand))
        {
            return;
        }
        if (Choice is not MergeChoice.Hand and not MergeChoice.Unresolved)
        {
            HandText = Part.IsHeader ? Text : string.Join("\n\n", new[] { IsHereKept ? Part.Here?.Body : null, IsCopyKept ? Part.Copy?.Body : null }.OfType<string>());
        }
        IsHandOpen = true;
        Choose(MergeChoice.Hand);
    }

    /// <summary>« Laisser » ou « Reprendre » : une partie qui n'est que d'un côté.</summary>
    [RelayCommand]
    private void ToggleLeave() => Choose(IsLeft ? Part.DefaultChoice : MergeChoice.Leave);

    /// <summary>« Changer » : la partie devient celle qu'on regarde.</summary>
    [RelayCommand]
    private void Show() => Merge.Current = this;

    partial void OnHandTextChanged(string value)
    {
        if (Choice == MergeChoice.Hand)
        {
            Merge.Changed();
        }
    }

    /// <inheritdoc/>
    public override string ToString() => Pick;
}

/// <summary>
/// « Fusionner deux copies de conflit » (rangée 37A) : une fiche et la copie qu'un outil de synchronisation a posée à côté,
/// partie par partie. Les parties identiques passent sans rien demander ; dans les autres, les mots qui changent sont
/// marqués, et l'on garde l'une, l'autre, les deux ou un texte écrit à la main. « Fusionner » attend que tout soit réglé ;
/// rien n'est écrit avant. Après, la fiche garde son identifiant et son suivi, et la fusion se défait.
/// </summary>
public sealed partial class ConflictMergeViewModel : ObservableObject
{
    private readonly Func<SheetConflict, string, Outcome<SheetMergeDone>> _merge;
    private readonly Func<string, Outcome<Done>> _undo;
    private readonly Action<string> _openSheet;
    private readonly Func<DateTimeOffset> _now;
    private SheetMergeDone? _done;

    /// <summary>La fusion de <paramref name="conflict"/> ; <paramref name="leave"/> revient à Santé du coffre.</summary>
    public ConflictMergeViewModel(
        SheetConflict conflict,
        Func<SheetConflict, string, Outcome<SheetMergeDone>> merge,
        Func<string, Outcome<Done>> undo,
        Action<string?> leave,
        Action<string> openSheet,
        Func<DateTimeOffset>? now = null)
    {
        ArgumentNullException.ThrowIfNull(conflict);
        ArgumentNullException.ThrowIfNull(merge);
        ArgumentNullException.ThrowIfNull(undo);
        ArgumentNullException.ThrowIfNull(leave);
        ArgumentNullException.ThrowIfNull(openSheet);
        Conflict = conflict;
        _merge = merge;
        _undo = undo;
        Leave = leave;
        _openSheet = openSheet;
        _now = now ?? (() => DateTimeOffset.Now);
        var parts = SheetMerge.Parts(conflict.HereText, conflict.CopyText);
        Parts = [.. parts.Select(part => new MergePartViewModel(this, part, parts.Length))];
        Differences = [.. Parts.Where(part => part.Differs)];
        Current = Differences.FirstOrDefault(part => !part.IsSettled) ?? (Differences.Count > 0 ? Differences[0] : Parts[0]);
    }

    /// <summary>Les deux copies lues.</summary>
    public SheetConflict Conflict { get; }

    /// <summary>Revient à Santé du coffre.</summary>
    internal Action<string?> Leave { get; }

    /// <summary>Toutes les parties, dans l'ordre de la fiche.</summary>
    public IReadOnlyList<MergePartViewModel> Parts { get; }

    /// <summary>Celles qui diffèrent : elles ont leur carte.</summary>
    public IReadOnlyList<MergePartViewModel> Differences { get; }

    /// <summary>« Fusionner deux copies de « La mitose » ».</summary>
    public string Title => MergeText.TitleOf(Conflict.Title);

    /// <summary>« Fusionner « La mitose » », à l'étroit.</summary>
    public string ShortTitle => MergeText.ShortTitleOf(Conflict.Title);

    /// <summary>« Biologie · 7 parties, 4 diffèrent ».</summary>
    public string Subtitle => MergeText.SubtitleOf(FolderOf(Conflict.Path), Parts.Count, Differences.Count);

    /// <summary>« 4 différences · 3 réglées », à l'étroit.</summary>
    public string ShortSubtitle => MergeText.ShortSubtitleOf(Differences.Count, Settled);

    /// <summary>« La copie, venue de PORTABLE ».</summary>
    public string CopyHeading => MergeText.CopyFromOf(Conflict.Source);

    /// <summary>Le nom du fichier de la copie.</summary>
    public string CopyName => HealthPageViewModel.FileName(Conflict.CopyPath);

    /// <summary>« modifiée le 27/11 à 18:42 ».</summary>
    public string HereModified => MergeText.ModifiedOf(Conflict.HereModifiedAt);

    /// <summary>« modifiée le 27/11 à 18:40 ».</summary>
    public string CopyModified => MergeText.ModifiedOf(Conflict.CopyModifiedAt);

    /// <summary>« Sur ce poste · 27/11, 18:42 », à l'étroit.</summary>
    public string HereShort => MergeText.HereShortOf(Conflict.HereModifiedAt);

    /// <summary>« La copie, de PORTABLE · 27/11, 18:40 », à l'étroit.</summary>
    public string CopyShort => MergeText.CopyShortOf(Conflict.Source, Conflict.CopyModifiedAt);

    /// <summary>Les deux vues : « Côte à côte » (ou « Écarts ») et « Résultat ».</summary>
    public static IReadOnlyList<string> Views { get; } = [MergeText.SideBySide, MergeText.Result];

    /// <summary>Les mêmes, à l'étroit.</summary>
    public static IReadOnlyList<string> ShortViews { get; } = [MergeText.Gaps, MergeText.Result];

    /// <summary>0 : les écarts côte à côte ; 1 : la fiche telle qu'elle sera écrite.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsResult), nameof(ShowsCards))]
    public partial int View { get; set; }

    /// <summary>« Résultat » est montré.</summary>
    public bool IsResult => View == 1;

    /// <summary>Les cartes des parties sont montrées (pas le résultat).</summary>
    public bool ShowsCards => !IsResult;

    /// <summary>La fenêtre est étroite : les deux versions l'une sous l'autre, les parties en liste déroulante.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWide))]
    public partial bool IsNarrow { get; set; }

    /// <summary>La fenêtre est assez large pour les parties à gauche et les deux versions côte à côte.</summary>
    public bool IsWide => !IsNarrow;

    /// <summary>La partie regardée.</summary>
    [ObservableProperty]
    public partial MergePartViewModel Current { get; set; }

    /// <summary>Les différences réglées.</summary>
    public int Settled => Differences.Count(part => part.IsSettled);

    /// <summary>« 3 sur 4 réglées ».</summary>
    public string Progress => MergeText.ProgressOf(Settled, Differences.Count);

    /// <summary>« reste : À retenir ».</summary>
    public string Remaining => MergeText.RemainingOf([.. Differences.Where(part => !part.IsSettled).Select(part => part.Title)]);

    /// <summary>Tout est réglé : « Fusionner » répond.</summary>
    public bool CanMerge => _done is null && Differences.All(part => part.IsSettled);

    /// <summary>La fiche telle qu'elle sera écrite (une partie à régler n'y est pas encore).</summary>
    public string ResultText => SheetMerge.Compose([.. Parts.Select(part => part.Part)], [.. Parts.Select(part => part.Choice)], [.. Parts.Select(part => (string?)part.HandText)]);

    /// <summary>Le refus de la dernière opération.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    /// <summary>Une opération a été refusée.</summary>
    public bool HasError => Error is not null;

    /// <summary>Une écriture est en cours.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    /// <summary>Rien n'est en cours.</summary>
    public bool IsIdle => !IsBusy;

    /// <summary>La fiche fusionnée est écrite : le compte rendu remplace la comparaison.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsComparing), nameof(CanMerge))]
    public partial bool IsDone { get; private set; }

    /// <summary>La comparaison est montrée.</summary>
    public bool IsComparing => !IsDone;

    /// <summary>« « La mitose » est fusionnée ».</summary>
    public string DoneTitle => MergeText.DoneTitleOf(Conflict.Title);

    /// <summary>« fiches/Biologie/La mitose.md, écrite ce matin à 08:20 ».</summary>
    [ObservableProperty]
    public partial string DonePath { get; private set; } = string.Empty;

    /// <summary>Ce qui a été gardé, partie par partie.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> DoneLines { get; private set; } = [];

    /// <summary>Ce que le lecteur d'écran annonce.</summary>
    [ObservableProperty]
    public partial string Announcement { get; private set; } = string.Empty;

    /// <summary>« différence 2 sur 4 » pour une partie.</summary>
    internal string PositionOf(MergePartViewModel part)
    {
        var index = Differences.TakeWhile(item => !ReferenceEquals(item, part)).Count();
        return MergeText.PositionOf(index + 1, Differences.Count);
    }

    /// <summary>Un choix a changé : la progression, le résultat et « Fusionner » suivent.</summary>
    internal void Changed()
    {
        OnPropertyChanged(nameof(Settled));
        OnPropertyChanged(nameof(Progress));
        OnPropertyChanged(nameof(Remaining));
        OnPropertyChanged(nameof(CanMerge));
        OnPropertyChanged(nameof(ShortSubtitle));
        OnPropertyChanged(nameof(ResultText));
        MergeCommand.NotifyCanExecuteChanged();
    }

    partial void OnCurrentChanged(MergePartViewModel oldValue, MergePartViewModel newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsCurrent = false;
        }
        newValue.IsCurrent = true;
    }

    /// <summary>« Garder ceci » (Alt+1) sur la partie regardée.</summary>
    [RelayCommand]
    private void KeepHere() => Current.KeepHereCommand.Execute(null);

    /// <summary>« Garder cela » (Alt+2) sur la partie regardée.</summary>
    [RelayCommand]
    private void KeepCopy() => Current.KeepCopyCommand.Execute(null);

    /// <summary>« Les deux » (Alt+3) sur la partie regardée.</summary>
    [RelayCommand]
    private void KeepBoth() => Current.KeepBothCommand.Execute(null);

    /// <summary>« Différence suivante » (F8) : la prochaine à régler, sinon la suivante.</summary>
    [RelayCommand]
    private void NextDifference()
    {
        if (Differences.Count == 0)
        {
            return;
        }
        var start = Math.Max(0, Differences.ToList().IndexOf(Current));
        var ordered = Enumerable.Range(1, Differences.Count).Select(step => Differences[(start + step) % Differences.Count]).ToList();
        Current = ordered.FirstOrDefault(part => !part.IsSettled) ?? ordered[0];
    }

    /// <summary>« Annuler » ou le retour : rien n'a été écrit.</summary>
    [RelayCommand]
    private void Cancel() => Leave(null);

    /// <summary>« Fusionner » : la fiche fusionnée s'écrit ; la copie et la fiche d'avant vont dans la corbeille.</summary>
    [RelayCommand(CanExecute = nameof(CanMerge))]
    private async Task MergeAsync()
    {
        IsBusy = true;
        Error = null;
        try
        {
            var text = ResultText;
            var outcome = await Task.Run(() => _merge(Conflict, text)).ConfigureAwait(true);
            if (!outcome.Succeeded)
            {
                Error = outcome.Error;
                return;
            }
            _done = outcome.Value;
            var same = Parts.Count(part => !part.Differs);
            DonePath = MergeText.DonePathOf(outcome.Value.Path, outcome.Value.At, _now());
            DoneLines = [MergeText.SameLineOf(same), .. Differences.Select(part => part.DoneLine)];
            IsDone = true;
            Announcement = MergeText.AnnouncedOf(Conflict.Title, Differences.Count);
            MergeCommand.NotifyCanExecuteChanged();
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>« Défaire la fusion » : la fiche d'avant et la copie reprennent leur place.</summary>
    [RelayCommand]
    private async Task UndoAsync()
    {
        if (_done is not { } done)
        {
            return;
        }
        IsBusy = true;
        Error = null;
        try
        {
            var outcome = await Task.Run(() => _undo(done.Record)).ConfigureAwait(true);
            if (!outcome.Succeeded)
            {
                Error = outcome.Error;
                return;
            }
            Announcement = MergeText.Undone;
            Leave(MergeText.Undone);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>« Ouvrir la fiche ».</summary>
    [RelayCommand]
    private void OpenSheet() => _openSheet(Conflict.Id);

    /// <summary>« Biologie » pour « fiches/Biologie/La mitose.md ».</summary>
    private static string FolderOf(string path)
    {
        var parts = path.Split('/');
        return parts.Length > 2 ? string.Join(" › ", parts[1..^1]) : string.Empty;
    }
}
