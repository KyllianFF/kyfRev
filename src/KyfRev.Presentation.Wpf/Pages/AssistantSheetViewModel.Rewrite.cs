using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application.Model;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Une ligne de la comparaison (rangée 48A) : des blocs inchangés, jamais récrits, ou récrits et à choisir.</summary>
public sealed partial class AssistantRewriteRow : ObservableObject
{
    /// <summary>La ligne de cette part, avec le nombre de passages qui y tiennent.</summary>
    public AssistantRewriteRow(AssistantRewritePart part, int attached)
    {
        ArgumentNullException.ThrowIfNull(part);
        Part = part;
        Attached = attached;
        // Un bloc qui porte un passage ou une définition est gardé au départ : le prendre les détache.
        IsTaken = IsChanged && attached == 0;
        ShowsAfter = IsTaken;
    }

    /// <summary>La part comparée.</summary>
    public AssistantRewritePart Part { get; }

    /// <summary>Des blocs récrits : la ligne a son interrupteur.</summary>
    public bool IsChanged => Part.Kind == AssistantRewriteKind.Changed;

    /// <summary>Des blocs inchangés ou jamais récrits : une ligne courte, sans choix.</summary>
    public bool IsNote => !IsChanged;

    /// <summary>« 3 blocs inchangés », « 1 bloc jamais récrit… ».</summary>
    public string Note => Part.Kind == AssistantRewriteKind.Kept ? AssistantText.RewriteKept(Part.Blocks) : AssistantText.RewriteSame(Part.Blocks);

    /// <summary>Le texte d'aujourd'hui ; un ajout n'en a pas.</summary>
    public string Before => Part.Before.Length == 0 ? AssistantText.RewriteNothingBefore : Part.Before;

    /// <summary>Le texte proposé ; un retrait n'en a pas.</summary>
    public string After => Part.After.Length == 0 ? AssistantText.RewriteNothingAfter : Part.After;

    /// <summary>Le nombre de passages et de définitions qui tiennent à ces blocs.</summary>
    public int Attached { get; }

    /// <summary>Des passages tiennent à ces blocs : la ligne le dit.</summary>
    public bool HasAttached => Attached > 0;

    /// <summary>« 1 passage tient à ce bloc… ».</summary>
    public string AttachedNote => AssistantText.RewriteAttached(Attached);

    /// <summary>Le texte proposé est pris : « Valider la bascule » l'écrira.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsKept))]
    public partial bool IsTaken { get; set; }

    /// <summary>Le texte d'aujourd'hui reste.</summary>
    public bool IsKept => !IsTaken;

    /// <summary>En fenêtre étroite : la carte montre « Après » (sinon « Avant »).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsBefore))]
    public partial bool ShowsAfter { get; set; }

    /// <summary>En fenêtre étroite : la carte montre « Avant ».</summary>
    public bool ShowsBefore
    {
        get => !ShowsAfter;
        set => ShowsAfter = !value;
    }
}

/// <summary>
/// La fiche entière récrite (rangée 48A) : le choix de la demande, la comparaison bloc par bloc, et « Valider la bascule »,
/// qui écrit les blocs pris d'un seul geste de l'éditeur.
/// </summary>
public sealed partial class AssistantSheetViewModel
{
    private bool _wantsRewrite;
    private int _rewritten;

    /// <summary>Les lignes de la comparaison, dans l'ordre de la fiche.</summary>
    public ObservableCollection<AssistantRewriteRow> RewriteRows { get; } = [];

    /// <summary>Le volet montre ses choix : des propositions, ou toute la fiche récrite.</summary>
    public bool IsChoosing => Phase == AssistantPhase.Choosing;

    /// <summary>La comparaison est à l'écran, à la place de l'éditeur.</summary>
    public bool IsComparing => Phase == AssistantPhase.Comparing;

    /// <summary>La bascule vient d'être écrite : le volet le dit et offre « Annuler ».</summary>
    public bool IsRewritten => Phase == AssistantPhase.Rewritten;

    /// <summary>Une demande a été choisie : « Autre demande » ramène aux choix.</summary>
    public bool CanChooseAgain => Phase is AssistantPhase.Proposing or AssistantPhase.Empty or AssistantPhase.Failed or AssistantPhase.Rewritten;

    /// <summary>« 4 blocs changés · 3 pris ».</summary>
    [ObservableProperty]
    public partial string RewriteSummary { get; private set; } = string.Empty;

    /// <summary>« Valider la bascule · 3 ».</summary>
    [ObservableProperty]
    public partial string ValidateLabel { get; private set; } = AssistantText.RewriteValidate(0);

    /// <summary>« Fiche récrite : 3 blocs ».</summary>
    [ObservableProperty]
    public partial string RewrittenTitle { get; private set; } = string.Empty;

    /// <summary>Au moins un bloc est pris.</summary>
    public bool CanValidateRewrite => IsComparing && RewriteRows.Any(row => row.IsTaken);

    /// <summary>Des propositions à accepter une à une : celles déjà trouvées reviennent, sinon la demande part.</summary>
    [RelayCommand]
    private async Task ProposeAsync()
    {
        if (Phase is AssistantPhase.Asking or AssistantPhase.Confirming or AssistantPhase.Comparing)
        {
            return;
        }
        _wantsRewrite = false;
        _wantsSplit = false;
        if (_all.Count > 0)
        {
            Phase = AssistantPhase.Proposing;
            Show();
            return;
        }
        await AskAsync().ConfigureAwait(true);
    }

    /// <summary>Toute la fiche récrite, à comparer.</summary>
    [RelayCommand]
    private async Task RewriteAsync()
    {
        if (Phase is AssistantPhase.Asking or AssistantPhase.Confirming or AssistantPhase.Comparing)
        {
            return;
        }
        _wantsRewrite = true;
        _wantsSplit = false;
        await AskAsync().ConfigureAwait(true);
    }

    /// <summary>Ramène aux choix du volet ; les propositions déjà trouvées restent.</summary>
    [RelayCommand]
    private void ChooseAgain()
    {
        if (CanChooseAgain)
        {
            HasFilters = false;
            HasSteps = false;
            Phase = AssistantPhase.Choosing;
            Header = AssistantText.Button;
        }
    }

    /// <summary>Prend tous les blocs récrits.</summary>
    [RelayCommand]
    private void TakeAll() => SetAll(true);

    /// <summary>Garde tous les blocs d'aujourd'hui.</summary>
    [RelayCommand]
    private void KeepAll() => SetAll(false);

    /// <summary>Quitte la comparaison sans rien écrire.</summary>
    [RelayCommand]
    private void CancelRewrite()
    {
        if (IsComparing)
        {
            ForgetRewrite();
            Phase = AssistantPhase.Choosing;
        }
    }

    /// <summary>Écrit les blocs pris, d'un seul geste qu'Annuler défait.</summary>
    [RelayCommand]
    private async Task ValidateRewriteAsync()
    {
        if (!CanValidateRewrite)
        {
            return;
        }
        var taken = RewriteRows.Where(row => row.IsTaken).Select(row => row.Part).ToList();
        var current = await _sheet.Text().ConfigureAwait(true);
        var written = current == _text && await _sheet.Replace(_text, AssistantRewrite.Apply(_text, taken)).ConfigureAwait(true);
        ForgetRewrite();
        if (!written)
        {
            Fail(AssistantText.RewriteChanged, AssistantText.RewriteChangedHelp);
            return;
        }
        // Les propositions d'avant visaient l'ancien texte : elles s'en vont avec lui.
        Clear();
        _rewritten = taken.Count;
        RewrittenTitle = AssistantText.Rewritten(taken.Count);
        Header = AssistantText.Button;
        Phase = AssistantPhase.Rewritten;
    }

    /// <summary>Défait la bascule qui vient d'être écrite.</summary>
    [RelayCommand]
    private void UndoRewrite()
    {
        if (IsRewritten && _rewritten > 0)
        {
            _rewritten = 0;
            _sheet.Undo();
            Phase = AssistantPhase.Choosing;
        }
    }

    /// <summary>Monte la comparaison de la fiche avec sa version récrite ; faux : rien n'y change.</summary>
    private bool Compare(string rewritten)
    {
        ForgetRewrite();
        var anchors = _sheet.Anchors();
        foreach (var part in AssistantRewrite.Compare(_text, rewritten))
        {
            var row = new AssistantRewriteRow(part, part.Kind == AssistantRewriteKind.Changed ? AssistantRewrite.Attached(part, anchors) : 0);
            row.PropertyChanged += OnRewriteRowChanged;
            RewriteRows.Add(row);
        }
        if (!RewriteRows.Any(row => row.IsChanged))
        {
            ForgetRewrite();
            return false;
        }
        Summarize();
        return true;
    }

    private void ForgetRewrite()
    {
        foreach (var row in RewriteRows)
        {
            row.PropertyChanged -= OnRewriteRowChanged;
        }
        RewriteRows.Clear();
        Summarize();
    }

    private void SetAll(bool taken)
    {
        foreach (var row in RewriteRows.Where(row => row.IsChanged))
        {
            row.IsTaken = taken;
            row.ShowsAfter = taken;
        }
    }

    private void OnRewriteRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AssistantRewriteRow.IsTaken))
        {
            Summarize();
        }
    }

    private void Summarize()
    {
        var taken = RewriteRows.Count(row => row.IsTaken);
        RewriteSummary = AssistantText.RewriteSummary(RewriteRows.Count(row => row.IsChanged), RewriteRows.Sum(row => Math.Max(1, row.Part.Blocks)), taken);
        ValidateLabel = AssistantText.RewriteValidate(taken);
        OnPropertyChanged(nameof(CanValidateRewrite));
    }
}
