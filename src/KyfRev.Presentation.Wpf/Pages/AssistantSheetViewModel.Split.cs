using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application.Model;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Ce que le coffre dit de la fiche pour la découper : ses parties, son dossier, et les noms des dossiers.</summary>
/// <param name="Parts">Ses parties, et celles qui ne peuvent pas la quitter.</param>
/// <param name="Folder">Son dossier, relatif aux fiches ; vide : la racine.</param>
/// <param name="Folders">Les dossiers du coffre.</param>
public sealed record AssistantSplitSource(IReadOnlyList<SheetSplitPart> Parts, string Folder, IReadOnlyList<string> Folders);

/// <summary>Découper et ranger la fiche en cours d'écriture (rangée 48B), par le coffre.</summary>
/// <param name="Source">Enregistre la fiche, puis rend ses parties et les dossiers ; rien si elle ne se lit pas.</param>
/// <param name="Apply">Crée les fiches, puis range celle qui reste (rien : elle ne bouge pas) ; rend l'erreur, ou rien.</param>
public sealed record AssistantSplitTarget(Func<Task<AssistantSplitSource?>> Source, Func<IReadOnlyList<SheetSplitGroup>, string?, Task<string?>> Apply);

/// <summary>Un dossier d'une liste : un des dossiers du coffre, la racine, ou un dossier à créer.</summary>
/// <param name="Value">Son chemin, relatif aux fiches ; vide : la racine.</param>
/// <param name="IsNew">Il n'existe pas encore.</param>
public sealed record AssistantFolderChoice(string Value, bool IsNew)
{
    /// <summary>« Network / 3 - Routage », « (racine) », « … · nouveau ».</summary>
    public string Label => AssistantText.FolderLabel(Value, IsNew);
}

/// <summary>Une carte de « Découper et ranger » : la fiche qui reste, ou une fiche à créer.</summary>
public sealed partial class AssistantSplitCard : ObservableObject
{
    internal AssistantSplitCard(bool original, string title, IReadOnlyList<int> parts, string partsNote, IReadOnlyList<AssistantFolderChoice> folders, AssistantFolderChoice folder)
    {
        IsOriginal = original;
        Title = title;
        Parts = parts;
        PartsNote = partsNote;
        Folders = folders;
        Folder = folder;
        IsChosen = !original;
    }

    /// <summary>La fiche d'origine : elle reste, et peut seulement changer de dossier.</summary>
    public bool IsOriginal { get; }

    /// <summary>Une fiche à créer : son titre se retouche, sa case se décoche.</summary>
    public bool IsNewSheet => !IsOriginal;

    /// <summary>Les rangs des parties qu'elle prend.</summary>
    public IReadOnlyList<int> Parts { get; }

    /// <summary>« Garde : … » ou « Prend : « … », « … ». ».</summary>
    public string PartsNote { get; }

    /// <summary>Elle a des parties à dire : pas la fiche d'un seul sujet, qui ne fait que changer de dossier.</summary>
    public bool HasPartsNote => PartsNote.Length > 0;

    /// <summary>Les dossiers proposés.</summary>
    public IReadOnlyList<AssistantFolderChoice> Folders { get; }

    /// <summary>« reste cette fiche » ou « garde l'étape ».</summary>
    public string Note => IsOriginal ? AssistantText.SplitStays : AssistantText.SplitKeepsStep;

    /// <summary>Son titre.</summary>
    [ObservableProperty]
    public partial string Title { get; set; }

    /// <summary>Son dossier.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNewFolder))]
    public partial AssistantFolderChoice Folder { get; set; }

    /// <summary>La fiche sera créée.</summary>
    [ObservableProperty]
    public partial bool IsChosen { get; set; }

    /// <summary>Son dossier est à créer.</summary>
    public bool IsNewFolder => Folder.IsNew;
}

/// <summary>
/// Découper et ranger (rangée 48B) : l'assistant propose les coupes et les dossiers, la personne retouche, et rien ne bouge
/// sans « Découper et ranger ». Le découpage est celui du coffre : chaque fiche créée garde l'étape.
/// </summary>
public sealed partial class AssistantSheetViewModel
{
    private bool _wantsSplit;
    private AssistantSplitSource? _source;

    /// <summary>Les cartes : la fiche qui reste, puis les fiches à créer.</summary>
    public ObservableCollection<AssistantSplitCard> SplitCards { get; } = [];

    /// <summary>Le coffre sait découper cette fiche : le troisième choix paraît.</summary>
    public bool CanSplit => _sheet.Split is not null;

    /// <summary>Le volet montre les coupes proposées.</summary>
    public bool IsSplitting => Phase == AssistantPhase.Splitting;

    /// <summary>La demande en cours, ou la dernière, est « Découper et ranger ».</summary>
    public bool WantsSplit => _wantsSplit;

    /// <summary>« L'assistant voit 3 sujets… », ou « Un seul sujet : rien à découper. ».</summary>
    [ObservableProperty]
    public partial string SplitIntro { get; private set; } = string.Empty;

    /// <summary>Des fiches sont à créer : la note sur les parties qui restent a un sens.</summary>
    [ObservableProperty]
    public partial bool HasSplitGroups { get; private set; }

    /// <summary>« Découper et ranger · 2 fiches », ou « Déplacer la fiche ».</summary>
    [ObservableProperty]
    public partial string SplitLabel { get; private set; } = AssistantText.SplitApply(0);

    /// <summary>« Annuler », ou « Laisser » quand il n'y a qu'un dossier conseillé.</summary>
    [ObservableProperty]
    public partial string SplitCancelLabel { get; private set; } = AssistantText.RewriteCancel;

    /// <summary>La fenêtre d'avant l'envoi dit que les noms des dossiers partent aussi.</summary>
    [ObservableProperty]
    public partial bool ConfirmHasFolders { get; private set; }

    /// <summary>« 14 noms ».</summary>
    [ObservableProperty]
    public partial string ConfirmFolders { get; private set; } = string.Empty;

    /// <summary>Une fiche au moins est à créer, ou la fiche change de dossier.</summary>
    public bool CanApplySplit => IsSplitting && (SplitCards.Any(card => card.IsNewSheet && card.IsChosen) || MovesTo() is not null);

    /// <summary>Demande les coupes et les dossiers.</summary>
    [RelayCommand]
    private async Task SplitAsync()
    {
        if (!CanSplit || Phase is AssistantPhase.Asking or AssistantPhase.Confirming or AssistantPhase.Comparing or AssistantPhase.Splitting)
        {
            return;
        }
        _wantsRewrite = false;
        _wantsSplit = true;
        await AskAsync().ConfigureAwait(true);
    }

    /// <summary>Quitte les coupes proposées sans rien toucher.</summary>
    [RelayCommand]
    private void CancelSplit()
    {
        if (IsSplitting)
        {
            ForgetSplit();
            Phase = AssistantPhase.Choosing;
        }
    }

    /// <summary>Crée les fiches cochées et range celle qui reste.</summary>
    [RelayCommand]
    private async Task ApplySplitAsync()
    {
        if (!CanApplySplit || _sheet.Split is not { } split)
        {
            return;
        }
        var groups = SplitCards.Where(card => card.IsNewSheet && card.IsChosen).Select(card => new SheetSplitGroup(card.Title.Trim(), card.Folder.Value, card.Parts)).ToList();
        var moves = MovesTo();
        ForgetSplit();
        // Les propositions et la fiche à l'écran visaient l'ancien texte : la page le relit.
        Clear();
        Phase = AssistantPhase.Idle;
        IsOpen = false;
        if (await split.Apply(groups, moves).ConfigureAwait(true) is { } error)
        {
            Fail(AssistantText.SplitFailed, error);
        }
    }

    /// <summary>Lit ce que le coffre dit de la fiche ; faux : elle ne se lit pas, et le volet le dit.</summary>
    private async Task<bool> ReadSplitSourceAsync()
    {
        _source = _sheet.Split is { } split ? await split.Source().ConfigureAwait(true) : null;
        if (_source is null)
        {
            Fail(AssistantText.NotRead, string.Empty);
        }
        return _source is not null;
    }

    /// <summary>Monte les cartes de ce que l'assistant propose.</summary>
    private void ShowSplit(string answer)
    {
        ForgetSplit();
        if (_source is not { } source || AssistantSplit.Read(answer, source.Parts, source.Folder, source.Folders) is not { } plan)
        {
            Fail(AssistantText.FailureTitle(AssistantFailure.Unreadable), AssistantText.FailureHelp(AssistantFailure.Unreadable));
            return;
        }
        if (plan.Groups.Count == 0 && plan.Folder is null)
        {
            EmptyTitle = AssistantText.SplitNothing;
            EmptyHelp = AssistantText.SplitNothingHelp;
            Phase = AssistantPhase.Empty;
            return;
        }
        var moved = plan.Groups.SelectMany(group => group.Parts).ToHashSet();
        var kept = source.Parts.Where(part => !moved.Contains(part.Index) && part.Title.Length > 0).Select(part => part.Title).ToList();
        Add(new AssistantSplitCard(true, _sheet.Title(), [], plan.Groups.Count == 0 ? string.Empty : AssistantText.SplitKeeps(kept), ChoicesFor(plan.Folder ?? source.Folder, source), Choice(plan.Folder ?? source.Folder, source)));
        foreach (var group in plan.Groups)
        {
            var folder = group.Folder ?? source.Folder;
            var titles = group.Parts.Select(index => source.Parts.First(part => part.Index == index).Title).ToList();
            Add(new AssistantSplitCard(false, group.Title, group.Parts, AssistantText.SplitTakes(titles), ChoicesFor(folder, source), Choice(folder, source)));
        }
        SplitIntro = plan.Groups.Count == 0 ? AssistantText.SplitOneSubject : AssistantText.SplitIntro(plan.Groups.Count + 1);
        SplitCancelLabel = plan.Groups.Count == 0 ? AssistantText.SplitLeave : AssistantText.RewriteCancel;
        HasSplitGroups = plan.Groups.Count > 0;
        Header = AssistantText.ChoiceSplit;
        Phase = AssistantPhase.Splitting;
        SummarizeSplit();
    }

    private void Add(AssistantSplitCard card)
    {
        card.PropertyChanged += OnSplitCardChanged;
        SplitCards.Add(card);
    }

    private void ForgetSplit()
    {
        foreach (var card in SplitCards)
        {
            card.PropertyChanged -= OnSplitCardChanged;
        }
        SplitCards.Clear();
    }

    private void OnSplitCardChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AssistantSplitCard.IsChosen) or nameof(AssistantSplitCard.Folder))
        {
            SummarizeSplit();
        }
    }

    private void SummarizeSplit()
    {
        var chosen = SplitCards.Count(card => card.IsNewSheet && card.IsChosen);
        SplitLabel = chosen == 0 && MovesTo() is not null ? AssistantText.SplitMove : AssistantText.SplitApply(chosen);
        OnPropertyChanged(nameof(CanApplySplit));
    }

    /// <summary>Le dossier où va la fiche qui reste ; rien : elle ne bouge pas.</summary>
    private string? MovesTo() =>
        _source is { } source && SplitCards.FirstOrDefault(card => card.IsOriginal) is { } original && !string.Equals(original.Folder.Value, source.Folder, StringComparison.OrdinalIgnoreCase)
            ? original.Folder.Value
            : null;

    private static AssistantFolderChoice Choice(string folder, AssistantSplitSource source) =>
        new(folder, folder.Length > 0 && !source.Folders.Contains(folder, StringComparer.OrdinalIgnoreCase));

    /// <summary>La racine, les dossiers du coffre, et le dossier proposé s'il est à créer.</summary>
    private static List<AssistantFolderChoice> ChoicesFor(string folder, AssistantSplitSource source)
    {
        List<AssistantFolderChoice> choices = [new(string.Empty, false), .. source.Folders.Where(name => name.Length > 0).Select(name => new AssistantFolderChoice(name, false))];
        if (Choice(folder, source) is { IsNew: true } created)
        {
            choices.Add(created);
        }
        return choices;
    }
}
