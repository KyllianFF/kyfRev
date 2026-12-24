using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Où en est le volet de l'assistant.</summary>
public enum AssistantPhase
{
    /// <summary>Rien n'a été demandé.</summary>
    Idle,

    /// <summary>Le volet montre ses choix : des propositions, ou toute la fiche récrite.</summary>
    Choosing,

    /// <summary>La fenêtre d'avant le premier envoi est ouverte.</summary>
    Confirming,

    /// <summary>La demande est partie.</summary>
    Asking,

    /// <summary>Des propositions sont là.</summary>
    Proposing,

    /// <summary>L'assistant n'a rien à proposer, ou tout a reçu sa réponse.</summary>
    Empty,

    /// <summary>Une panne : <see cref="AssistantSheetViewModel.FailureTitle"/> la dit.</summary>
    Failed,

    /// <summary>La fiche récrite se compare à celle d'aujourd'hui, à la place de l'éditeur.</summary>
    Comparing,

    /// <summary>Les blocs pris viennent d'être écrits.</summary>
    Rewritten,

    /// <summary>Les coupes et les dossiers proposés sont à l'écran.</summary>
    Splitting,
}

/// <summary>La fiche en cours d'écriture, vue par l'assistant : son titre, son texte, et la façon d'y écrire.</summary>
/// <param name="Root">Le dossier du coffre ouvert ; rien sans coffre.</param>
/// <param name="Title">Le titre de la fiche.</param>
/// <param name="Text">Le Markdown en cours, dernière frappe comprise ; rien s'il ne peut pas être lu.</param>
/// <param name="Replace">Remplace un extrait par un texte, d'un geste qu'Annuler défait ; faux si l'extrait n'y est plus.</param>
/// <param name="Undo">Défait le dernier geste de l'éditeur.</param>
public sealed record AssistantSheetTarget(Func<string?> Root, Func<string> Title, Func<Task<string?>> Text, Func<string, string, Task<bool>> Replace, Action Undo)
{
    /// <summary>Les textes auxquels tiennent les passages et les définitions de la fiche : récrire leur bloc les détache.</summary>
    public Func<IReadOnlyList<string>> Anchors { get; init; } = () => [];

    /// <summary>Découper et ranger la fiche par le coffre ; rien : le choix n'est pas offert.</summary>
    public AssistantSplitTarget? Split { get; init; }

    /// <summary>Ouvre une adresse dans le navigateur, comme un lien de la fiche : un refus se dit au même endroit.</summary>
    public Action<string> OpenAddress { get; init; } = _ => { };
}

/// <summary>Un filtre du volet : toutes les cartes, ou une famille.</summary>
public sealed partial class AssistantFilter(AssistantProposalKind? kind) : ObservableObject
{
    /// <summary>La famille ; rien : toutes.</summary>
    public AssistantProposalKind? Kind { get; } = kind;

    /// <summary>« Reformuler · 2 ».</summary>
    [ObservableProperty]
    public partial string Label { get; set; } = string.Empty;

    /// <summary>Des cartes de cette famille attendent : le filtre est proposé.</summary>
    [ObservableProperty]
    public partial bool HasCards { get; set; }

    /// <summary>Le filtre en vigueur.</summary>
    [ObservableProperty]
    public partial bool IsChosen { get; set; }
}

/// <summary>Une carte du volet : une proposition, que la personne accepte, refuse ou retouche.</summary>
public sealed partial class AssistantCard : ObservableObject
{
    /// <summary>La carte de cette proposition.</summary>
    public AssistantCard(AssistantProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        Proposal = proposal;
        Text = proposal.Text;
    }

    /// <summary>La proposition reçue.</summary>
    public AssistantProposal Proposal { get; }

    /// <summary>Sa famille.</summary>
    public AssistantProposalKind Kind => Proposal.Kind;

    /// <summary>« Reformuler », « À masquer en révision »…</summary>
    public string KindLabel => AssistantText.KindOf(Kind);

    /// <summary>L'extrait de la fiche.</summary>
    public string Excerpt => Proposal.Excerpt;

    /// <summary>Pourquoi.</summary>
    public string Reason => Proposal.Reason;

    /// <summary>Une raison est donnée.</summary>
    public bool HasReason => Reason.Length > 0;

    /// <summary>L'ancien texte se montre barré : une reformulation.</summary>
    public bool StrikesExcerpt => Kind == AssistantProposalKind.Rewrite;

    /// <summary>L'extrait se montre en tête, tel quel : le mot à définir.</summary>
    public bool IsDefinition => Kind == AssistantProposalKind.Define;

    /// <summary>L'extrait se montre comme le passage qui précède l'ajout, et la carte demande de vérifier.</summary>
    public bool IsGap => Kind == AssistantProposalKind.Gap;

    /// <summary>« Accepter », « Masquer », « Ajouter au lexique », « Ajouter ».</summary>
    public string AcceptLabel => AssistantText.AcceptOf(Kind);

    /// <summary>« Reformulé », « Masqué »…</summary>
    public string AcceptedLabel => AssistantText.AcceptedOf(Kind);

    /// <summary>Le texte proposé, que « Modifier » laisse retoucher.</summary>
    [ObservableProperty]
    public partial string Text { get; set; }

    /// <summary>« Modifier » a ouvert le texte proposé.</summary>
    [ObservableProperty]
    public partial bool IsEditing { get; set; }

    /// <summary>La proposition est écrite dans la fiche.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPending))]
    public partial bool IsAccepted { get; set; }

    /// <summary>Son extrait n'est plus dans la fiche.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPending))]
    public partial bool IsGone { get; set; }

    /// <summary>La carte attend sa réponse.</summary>
    public bool IsPending => !IsAccepted && !IsGone;

    /// <summary>La proposition telle qu'elle s'écrira : avec le texte retouché.</summary>
    public AssistantProposal Current => Proposal with { Text = Text.ReplaceLineEndings("\n").Trim('\n') };
}

/// <summary>
/// Le volet de l'assistant en Écrire (rangée 47A) et ses états (47E). Rien ne part sans le geste de la personne, et, la
/// première fois dans un coffre, sans qu'elle ait vu ce qui part. Rien ne s'écrit dans la fiche sans « Accepter » ; ce qui
/// est accepté passe par l'éditeur, donc par Annuler.
/// </summary>
public sealed partial class AssistantSheetViewModel : ObservableObject, IDisposable
{
    private readonly MachineSettings _machine;
    private readonly IAssistantEngine _engine;
    private readonly AssistantSheetTarget _sheet;
    private readonly Action? _openSettings;
    private readonly List<AssistantCard> _all = [];
    private CancellationTokenSource? _asking;
    private AssistantRequest? _request;
    private string _text = string.Empty;
    private AssistantCard? _undoable;
    private int _current;

    /// <summary>Le volet d'une fiche, sur les réglages de ce poste.</summary>
    public AssistantSheetViewModel(MachineSettings machine, IAssistantEngine engine, AssistantSheetTarget sheet, Action? openSettings = null)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(sheet);
        _machine = machine;
        _engine = engine;
        _sheet = sheet;
        _openSettings = openSettings;
        Filters = [new(null), .. Enum.GetValues<AssistantProposalKind>().Select(kind => new AssistantFilter(kind))];
        Filters[0].IsChosen = true;
        _machine.Changed += OnMachineChanged;
        Refresh();
    }

    /// <summary>Les filtres : « Tout », puis les quatre familles.</summary>
    public IReadOnlyList<AssistantFilter> Filters { get; }

    /// <summary>Les cartes montrées : celles du filtre ; une seule à la fois en tiroir.</summary>
    public ObservableCollection<AssistantCard> Cards { get; } = [];

    /// <summary>L'assistant est activé sur ce poste et autorisé dans ce coffre : son bouton paraît.</summary>
    [ObservableProperty]
    public partial bool IsAvailable { get; private set; }

    /// <summary>Le volet est ouvert ; ouvert sans rien de demandé, il montre ses choix.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    /// <summary>La place manque : le volet est un tiroir, une carte à la fois.</summary>
    [ObservableProperty]
    public partial bool IsNarrow { get; set; }

    /// <summary>Où en est le volet.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsConfirming))]
    [NotifyPropertyChangedFor(nameof(IsAsking))]
    [NotifyPropertyChangedFor(nameof(IsProposing))]
    [NotifyPropertyChangedFor(nameof(HasFoot))]
    [NotifyPropertyChangedFor(nameof(HasReportIcon))]
    [NotifyPropertyChangedFor(nameof(CanAskAgain))]
    [NotifyPropertyChangedFor(nameof(IsChoosing))]
    [NotifyPropertyChangedFor(nameof(IsComparing))]
    [NotifyPropertyChangedFor(nameof(IsRewritten))]
    [NotifyPropertyChangedFor(nameof(CanChooseAgain))]
    [NotifyPropertyChangedFor(nameof(CanValidateRewrite))]
    [NotifyPropertyChangedFor(nameof(IsSplitting))]
    [NotifyPropertyChangedFor(nameof(CanApplySplit))]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    [NotifyPropertyChangedFor(nameof(IsFailed))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    public partial AssistantPhase Phase { get; private set; }

    /// <summary>La fenêtre d'avant le premier envoi est ouverte.</summary>
    public bool IsConfirming => Phase == AssistantPhase.Confirming || PassagePhase == AssistantPassagePhase.Confirming;

    /// <summary>La demande est partie.</summary>
    public bool IsAsking => Phase == AssistantPhase.Asking;

    /// <summary>Des cartes sont là.</summary>
    public bool IsProposing => Phase == AssistantPhase.Proposing;

    /// <summary>Rien à proposer, ou plus rien.</summary>
    public bool IsEmpty => Phase == AssistantPhase.Empty;

    /// <summary>Une panne.</summary>
    public bool IsFailed => Phase == AssistantPhase.Failed;

    /// <summary>« Assistant · 6 propositions », ou « Assistant · 2 sur 6 » en tiroir.</summary>
    [ObservableProperty]
    public partial string Header { get; private set; } = AssistantText.Button;

    /// <summary>Plusieurs cartes en tiroir : les flèches paraissent.</summary>
    [ObservableProperty]
    public partial bool HasSteps { get; private set; }

    /// <summary>Plusieurs familles attendent : les filtres paraissent.</summary>
    [ObservableProperty]
    public partial bool HasFilters { get; private set; }

    /// <summary>Ce que dit le volet vide.</summary>
    [ObservableProperty]
    public partial string EmptyTitle { get; private set; } = AssistantText.Nothing;

    /// <summary>La suite de ce que dit le volet vide.</summary>
    [ObservableProperty]
    public partial string EmptyHelp { get; private set; } = AssistantText.NothingHelp;

    /// <summary>La panne : son titre.</summary>
    [ObservableProperty]
    public partial string FailureTitle { get; private set; } = string.Empty;

    /// <summary>La panne : quoi faire.</summary>
    [ObservableProperty]
    public partial string FailureHelp { get; private set; } = string.Empty;

    /// <summary>La panne se règle dans les Paramètres : le bouton y mène.</summary>
    [ObservableProperty]
    public partial bool OffersSettings { get; private set; }

    /// <summary>Avant l'envoi : « La fiche « Mitose » ».</summary>
    [ObservableProperty]
    public partial string ConfirmSheet { get; private set; } = string.Empty;

    /// <summary>Avant l'envoi : les mots de la fiche.</summary>
    [ObservableProperty]
    public partial string ConfirmSheetWords { get; private set; } = string.Empty;

    /// <summary>Avant l'envoi : les mots des consignes.</summary>
    [ObservableProperty]
    public partial string ConfirmInstructionsWords { get; private set; } = string.Empty;

    /// <summary>Avant l'envoi : les mots d'« À propos de moi ».</summary>
    [ObservableProperty]
    public partial string ConfirmAboutWords { get; private set; } = string.Empty;

    /// <summary>« À propos de moi » n'est pas vide : il part aussi.</summary>
    [ObservableProperty]
    public partial bool ConfirmHasAbout { get; private set; }

    /// <summary>Avant l'envoi : ce qui part, mot pour mot.</summary>
    [ObservableProperty]
    public partial string ConfirmExact { get; private set; } = string.Empty;

    /// <summary>« Voir le texte exact » est ouvert.</summary>
    [ObservableProperty]
    public partial bool ShowsExact { get; set; }

    /// <summary>« Ne plus me le demander pour ce coffre » : décochée au départ.</summary>
    [ObservableProperty]
    public partial bool Silence { get; set; }

    /// <summary>La dernière carte acceptée peut encore se défaire.</summary>
    public bool CanUndoLast => _undoable is not null;

    /// <inheritdoc/>
    public void Dispose()
    {
        _machine.Changed -= OnMachineChanged;
        _asking?.Cancel();
        _asking?.Dispose();
        _asking = null;
        _askingPassage?.Cancel();
        _askingPassage?.Dispose();
        _askingPassage = null;
    }

    /// <summary>
    /// La fiche quitte l'écriture : le volet se referme et la demande en cours s'arrête. Ce qui a été trouvé reste, pour le
    /// retour en écriture ; seul « Annuler » s'en va, l'éditeur n'étant plus là pour défaire.
    /// </summary>
    public void Leave()
    {
        _asking?.Cancel();
        // La carte d'un passage visait le texte de l'éditeur, qui n'est plus là.
        _askingPassage?.Cancel();
        ForgetPassage();
        IsOpen = false;
        if (Phase is AssistantPhase.Asking or AssistantPhase.Confirming or AssistantPhase.Choosing or AssistantPhase.Comparing or AssistantPhase.Rewritten or AssistantPhase.Splitting)
        {
            ForgetSplit();
            // Une comparaison quittée ne revient pas : elle visait le texte d'alors, et l'éditeur n'est plus là pour défaire.
            ForgetRewrite();
            _rewritten = 0;
            Phase = AssistantPhase.Idle;
        }
        if (_undoable is { } accepted)
        {
            _undoable = null;
            OnPropertyChanged(nameof(CanUndoLast));
            Drop(accepted);
            Show();
        }
    }

    /// <summary>« Redemander » a un sens : une réponse, ou une panne, est à l'écran.</summary>
    public bool CanAskAgain => Phase is AssistantPhase.Proposing or AssistantPhase.Empty or AssistantPhase.Failed;

    /// <summary>La carte « Des propositions » ou « Réécrire toute la fiche » qui a mené ici.</summary>
    public bool WantsRewrite => _wantsRewrite;

    /// <summary>Referme le volet ; les cartes restent pour sa réouverture.</summary>
    [RelayCommand]
    private void Close() => IsOpen = false;

    /// <summary>Demande des propositions : la première fois dans ce coffre, après avoir montré ce qui part.</summary>
    [RelayCommand]
    private async Task AskAsync()
    {
        if (!IsAvailable || Phase is AssistantPhase.Asking or AssistantPhase.Confirming or AssistantPhase.Comparing or AssistantPhase.Splitting || PassagePhase == AssistantPassagePhase.Confirming)
        {
            return;
        }
        if (!_wantsRewrite && !_wantsSplit)
        {
            Clear();
        }
        // Découper lit le fichier : la fiche est enregistrée avant, et le texte envoyé est le sien.
        if (_wantsSplit && !await ReadSplitSourceAsync().ConfigureAwait(true))
        {
            return;
        }
        if (await _sheet.Text().ConfigureAwait(true) is not { } text)
        {
            Fail(AssistantText.NotRead, string.Empty);
            return;
        }
        if (text.Length > AssistantProposals.MaximumSheetLength)
        {
            Fail(AssistantText.TooLong, string.Empty);
            return;
        }
        var preferences = _machine.Current;
        _text = text;
        _request = _wantsSplit && _source is { } source
            ? AssistantSplit.Request(preferences.AssistantTexts, _sheet.Title(), text, source.Parts, source.Folder, source.Folders)
            : _wantsRewrite
                ? AssistantRewrite.Request(preferences.AssistantTexts, _sheet.Title(), text)
                : AssistantProposals.Request(preferences.AssistantTexts, _sheet.Title(), text);
        if (AssistantAccess.AsksBeforeSending(preferences, _sheet.Root() ?? string.Empty))
        {
            var about = AssistantContexts.Of(preferences.AssistantTexts, AssistantContextKind.AboutMe);
            ConfirmSheet = AssistantText.ConfirmSheet(_sheet.Title());
            ConfirmSheetWords = AssistantText.WordCount(WordsOf(text));
            ConfirmInstructionsWords = AssistantText.WordCount(WordsOf(_request.Instructions) - WordsOf(about));
            ConfirmHasAbout = about.Length > 0;
            ConfirmAboutWords = AssistantText.WordCount(WordsOf(about));
            ConfirmHasFolders = _wantsSplit;
            ConfirmFolders = AssistantText.NameCount(_wantsSplit ? _source?.Folders.Count ?? 0 : 0);
            ConfirmExact = _request.Instructions + "\n\n" + _request.Content;
            ShowsExact = false;
            Silence = false;
            Phase = AssistantPhase.Confirming;
            return;
        }
        await SendAsync(_request).ConfigureAwait(true);
    }

    /// <summary>La réponse à la fenêtre d'avant l'envoi : envoyer, ou ne rien envoyer.</summary>
    [RelayCommand]
    private async Task AnswerConfirmAsync(bool send)
    {
        if (PassagePhase == AssistantPassagePhase.Confirming && _passageRequest is { } onPassage)
        {
            if (!send)
            {
                ForgetPassage();
                return;
            }
            Silent();
            await SendPassageAsync(onPassage).ConfigureAwait(true);
            return;
        }
        if (Phase != AssistantPhase.Confirming || _request is not { } request)
        {
            return;
        }
        if (!send)
        {
            Phase = AssistantPhase.Idle;
            IsOpen = false;
            return;
        }
        Silent();
        await SendAsync(request).ConfigureAwait(true);
    }

    /// <summary>« Ne plus me le demander pour ce coffre » était cochée : c'est retenu sur ce poste.</summary>
    private void Silent()
    {
        if (Silence && _sheet.Root() is { Length: > 0 } root)
        {
            _machine.Update(p => p with { AssistantVaults = p.AssistantVaults.With(root, AssistantAccess.Silent) });
        }
    }

    /// <summary>Arrête la demande en cours.</summary>
    [RelayCommand(CanExecute = nameof(IsAsking))]
    private void Stop() => _asking?.Cancel();

    /// <summary>Ouvre les Paramètres.</summary>
    [RelayCommand]
    private void OpenSettings() => _openSettings?.Invoke();

    /// <summary>Écrit la proposition dans la fiche ; si son extrait n'y est plus, la carte le dit.</summary>
    [RelayCommand]
    private async Task AcceptAsync(AssistantCard? card)
    {
        if (card is not { IsPending: true })
        {
            return;
        }
        var proposal = card.Current;
        bool written;
        if (proposal.Kind == AssistantProposalKind.Define)
        {
            // Le lexique se récrit dans le texte entier : l'éditeur n'échange que ce qui diffère.
            var text = await _sheet.Text().ConfigureAwait(true);
            written = text is not null && !string.IsNullOrWhiteSpace(proposal.Text) && AssistantProposals.Apply(text, proposal) is { } next && await _sheet.Replace(text, next).ConfigureAwait(true);
        }
        else
        {
            written = !string.IsNullOrWhiteSpace(proposal.Text) && await _sheet.Replace(proposal.Excerpt, AssistantProposals.Replacement(proposal)).ConfigureAwait(true);
        }
        card.IsEditing = false;
        if (written)
        {
            Drop(_undoable);
            card.IsAccepted = true;
            _undoable = card;
            OnPropertyChanged(nameof(CanUndoLast));
        }
        else
        {
            card.IsGone = true;
        }
        Show();
    }

    /// <summary>Défait la dernière proposition acceptée, et rend sa carte.</summary>
    [RelayCommand]
    private void UndoLast()
    {
        if (_undoable is not { } card)
        {
            return;
        }
        _sheet.Undo();
        card.IsAccepted = false;
        _undoable = null;
        OnPropertyChanged(nameof(CanUndoLast));
        Show();
    }

    /// <summary>Écarte une carte.</summary>
    [RelayCommand]
    private void Refuse(AssistantCard? card)
    {
        if (card is null)
        {
            return;
        }
        if (ReferenceEquals(card, _undoable))
        {
            _undoable = null;
            OnPropertyChanged(nameof(CanUndoLast));
        }
        Drop(card);
        Show();
    }

    /// <summary>Écarte toutes les cartes qui attendent.</summary>
    [RelayCommand]
    private void RefuseAll()
    {
        _all.RemoveAll(card => card.IsPending || card.IsGone);
        Show();
    }

    /// <summary>Ouvre le formulaire d'anomalie dans le navigateur ; rien de la fiche ni de la réponse ne part avec lui.</summary>
    [RelayCommand]
    private void Report() => _sheet.OpenAddress(AssistantText.ReportAddress);

    /// <summary>Ouvre ou referme le texte proposé d'une carte.</summary>
    [RelayCommand]
    private static void Edit(AssistantCard? card)
    {
        if (card is { IsPending: true })
        {
            card.IsEditing = !card.IsEditing;
        }
    }

    /// <summary>Choisit un filtre.</summary>
    [RelayCommand]
    private void Choose(AssistantFilter? filter)
    {
        if (filter is null)
        {
            return;
        }
        foreach (var other in Filters)
        {
            other.IsChosen = ReferenceEquals(other, filter);
        }
        _current = 0;
        Show();
    }

    /// <summary>En tiroir : la carte d'avant ou d'après.</summary>
    [RelayCommand]
    private void Step(string? direction)
    {
        _current += direction == "-1" ? -1 : 1;
        Show();
    }

    partial void OnIsOpenChanged(bool value)
    {
        if (value && Phase == AssistantPhase.Idle && IsAvailable)
        {
            Header = AssistantText.Button;
            Phase = AssistantPhase.Choosing;
        }
    }

    /// <summary>Le pied du volet (le moteur, « Signaler », « Tout refuser » pour les propositions) ; en tiroir, la place va à la carte.</summary>
    public bool HasFoot => ShowsWriting && !IsNarrow;

    /// <summary>En tiroir, « Signaler » est une icône de l'en-tête : il ne prend pas de hauteur à la carte.</summary>
    public bool HasReportIcon => ShowsWriting && IsNarrow;

    /// <summary>Le volet montre ce que l'assistant a écrit, ou vient de l'écrire dans la fiche.</summary>
    private bool ShowsWriting => IsProposing || IsSplitting || IsRewritten;

    partial void OnIsNarrowChanged(bool value)
    {
        OnPropertyChanged(nameof(HasFoot));
        OnPropertyChanged(nameof(HasReportIcon));
        OnPropertyChanged(nameof(CanInsertBelow));
        Show();
    }

    private void OnMachineChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        IsAvailable = AssistantAccess.IsAllowed(_machine.Current, _sheet.Root() ?? string.Empty);
        if (!IsAvailable && (IsOpen || PassagePhase != AssistantPassagePhase.None))
        {
            Leave();
        }
    }

    private async Task SendAsync(AssistantRequest request)
    {
        Phase = AssistantPhase.Asking;
        Header = AssistantText.Button;
        _asking?.Dispose();
        _asking = new CancellationTokenSource();
        var answer = await _engine.AskAsync(request, _asking.Token).ConfigureAwait(true);
        if (Phase != AssistantPhase.Asking)
        {
            // La fiche a quitté l'écriture pendant la demande : la réponse ne sert plus.
            return;
        }
        if (!answer.IsSuccess)
        {
            if (answer.Failure == AssistantFailure.Stopped)
            {
                Phase = AssistantPhase.Idle;
                IsOpen = false;
                return;
            }
            Fail(AssistantText.FailureTitle(answer.Failure), AssistantText.FailureHelp(answer.Failure), answer.Failure is AssistantFailure.NotFound or AssistantFailure.NotSignedIn);
            return;
        }
        if (_wantsSplit)
        {
            ShowSplit(answer.Text);
            return;
        }
        if (_wantsRewrite)
        {
            if (AssistantRewrite.Read(answer.Text, _text) is not { } rewritten)
            {
                Fail(AssistantText.FailureTitle(AssistantFailure.Unreadable), AssistantText.FailureHelp(AssistantFailure.Unreadable));
            }
            else if (Compare(rewritten))
            {
                Phase = AssistantPhase.Comparing;
            }
            else
            {
                EmptyTitle = AssistantText.RewriteNothing;
                EmptyHelp = AssistantText.RewriteNothingHelp;
                Phase = AssistantPhase.Empty;
            }
            return;
        }
        if (AssistantProposals.Read(answer.Text, _text) is not { } proposals)
        {
            Fail(AssistantText.FailureTitle(AssistantFailure.Unreadable), AssistantText.FailureHelp(AssistantFailure.Unreadable));
            return;
        }
        _all.AddRange(proposals.Select(proposal => new AssistantCard(proposal)));
        EmptyTitle = AssistantText.Nothing;
        EmptyHelp = AssistantText.NothingHelp;
        Phase = proposals.Count == 0 ? AssistantPhase.Empty : AssistantPhase.Proposing;
        Show();
    }

    private void Fail(string title, string help, bool settings = false)
    {
        FailureTitle = title;
        FailureHelp = help;
        OffersSettings = settings && _openSettings is not null;
        Phase = AssistantPhase.Failed;
    }

    private void Clear()
    {
        _all.Clear();
        Cards.Clear();
        _undoable = null;
        _current = 0;
        OnPropertyChanged(nameof(CanUndoLast));
        foreach (var filter in Filters)
        {
            filter.IsChosen = filter.Kind is null;
        }
    }

    private void Drop(AssistantCard? card)
    {
        if (card is not null)
        {
            _all.Remove(card);
        }
    }

    /// <summary>Met les cartes, les filtres et le titre à jour de ce qui reste.</summary>
    private void Show()
    {
        if (Phase is not (AssistantPhase.Proposing or AssistantPhase.Empty))
        {
            return;
        }
        var pending = _all.Count(card => card.IsPending);
        foreach (var filter in Filters)
        {
            var count = _all.Count(card => card.IsPending && (filter.Kind is null || card.Kind == filter.Kind));
            filter.HasCards = count > 0;
            filter.Label = AssistantText.FilterOf(filter.Kind is { } kind ? AssistantText.FilterNameOf(kind) : AssistantText.All, count);
        }
        var chosen = Filters.First(filter => filter.IsChosen);
        if (!chosen.HasCards)
        {
            chosen.IsChosen = false;
            chosen = Filters[0];
            chosen.IsChosen = true;
        }
        HasFilters = !IsNarrow && Filters.Count(filter => filter.Kind is not null && filter.HasCards) > 1;
        if (IsNarrow && chosen.Kind is not null)
        {
            chosen.IsChosen = false;
            chosen = Filters[0];
            chosen.IsChosen = true;
        }
        var shown = _all.Where(card => chosen.Kind is null || card.Kind == chosen.Kind || !card.IsPending).ToList();
        if (_all.Count == 0)
        {
            if (Phase == AssistantPhase.Proposing)
            {
                EmptyTitle = AssistantText.AllAnswered;
                EmptyHelp = string.Empty;
            }
            Phase = AssistantPhase.Empty;
        }
        _current = Math.Clamp(_current, 0, Math.Max(0, shown.Count - 1));
        HasSteps = IsNarrow && shown.Count > 1;
        Header = IsNarrow && shown.Count > 1 ? AssistantText.HeaderAt(_current + 1, shown.Count) : AssistantText.Header(pending);
        var wanted = IsNarrow ? shown.GetRange(_current, Math.Min(1, shown.Count)) : shown;
        if (!Cards.SequenceEqual(wanted))
        {
            Cards.Clear();
            foreach (var card in wanted)
            {
                Cards.Add(card);
            }
        }
    }

    private static int WordsOf(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
}
