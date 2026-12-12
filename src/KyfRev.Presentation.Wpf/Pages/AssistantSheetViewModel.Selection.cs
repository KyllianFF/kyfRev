using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application.Model;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Où en est la carte d'un passage choisi (rangée 47B).</summary>
public enum AssistantPassagePhase
{
    /// <summary>Pas de carte.</summary>
    None,

    /// <summary>« Demander autre chose… » : la demande s'écrit.</summary>
    Writing,

    /// <summary>La fenêtre d'avant le premier envoi est ouverte.</summary>
    Confirming,

    /// <summary>La demande est partie.</summary>
    Asking,

    /// <summary>La réponse est là, sous le texte.</summary>
    Answered,

    /// <summary>Une panne, ou le passage n'est plus dans la fiche.</summary>
    Failed,
}

/// <content>
/// Un passage choisi (rangée 47B) : le clic droit du texte, ou Ctrl+Espace, puis une carte sous le texte. Seuls le passage et
/// son paragraphe partent. Rien ne s'écrit sans « Remplacer » ou « Insérer dessous », qui passent par l'éditeur, donc par
/// Annuler.
/// </content>
public sealed partial class AssistantSheetViewModel
{
    private CancellationTokenSource? _askingPassage;
    private AssistantPassage? _passage;
    private AssistantRequest? _passageRequest;

    /// <summary>Où en est la carte du passage.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOnPassage))]
    [NotifyPropertyChangedFor(nameof(IsConfirming))]
    [NotifyPropertyChangedFor(nameof(IsWritingPassage))]
    [NotifyPropertyChangedFor(nameof(IsAskingPassage))]
    [NotifyPropertyChangedFor(nameof(IsPassageAnswered))]
    [NotifyPropertyChangedFor(nameof(IsPassageFailed))]
    [NotifyPropertyChangedFor(nameof(CanInsertBelow))]
    [NotifyCanExecuteChangedFor(nameof(StopPassageCommand))]
    public partial AssistantPassagePhase PassagePhase { get; private set; }

    /// <summary>L'action demandée.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PassageTitle))]
    [NotifyPropertyChangedFor(nameof(PassageAcceptLabel))]
    [NotifyPropertyChangedFor(nameof(CanInsertBelow))]
    public partial AssistantSelectionAction PassageAction { get; private set; }

    /// <summary>Le texte rendu par l'assistant.</summary>
    [ObservableProperty]
    public partial string PassageAnswer { get; private set; } = string.Empty;

    /// <summary>La demande libre, telle qu'elle s'écrit.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendFreeCommand))]
    public partial string PassageFree { get; set; } = string.Empty;

    /// <summary>Ce qui n'a pas marché.</summary>
    [ObservableProperty]
    public partial string PassageProblem { get; private set; } = string.Empty;

    /// <summary>La suite de ce qui n'a pas marché.</summary>
    [ObservableProperty]
    public partial string PassageProblemHelp { get; private set; } = string.Empty;

    /// <summary>La carte est à l'écran.</summary>
    public bool IsOnPassage => PassagePhase is not (AssistantPassagePhase.None or AssistantPassagePhase.Confirming);

    /// <summary>La demande libre s'écrit.</summary>
    public bool IsWritingPassage => PassagePhase == AssistantPassagePhase.Writing;

    /// <summary>La demande sur le passage est partie.</summary>
    public bool IsAskingPassage => PassagePhase == AssistantPassagePhase.Asking;

    /// <summary>La réponse est là.</summary>
    public bool IsPassageAnswered => PassagePhase == AssistantPassagePhase.Answered;

    /// <summary>Une panne.</summary>
    public bool IsPassageFailed => PassagePhase == AssistantPassagePhase.Failed;

    /// <summary>« Reformuler », « Définir ce mot »…</summary>
    public string PassageTitle => AssistantText.ActionOf(PassageAction);

    /// <summary>« Remplacer », ou « Ajouter au lexique » pour une définition.</summary>
    public string PassageAcceptLabel => PassageAction == AssistantSelectionAction.Define ? AssistantText.AcceptOf(AssistantProposalKind.Define) : AssistantText.Replace;

    /// <summary>« Insérer dessous » : la place manque en fenêtre étroite, et une définition va au lexique.</summary>
    public bool CanInsertBelow => IsPassageAnswered && PassageAction != AssistantSelectionAction.Define && !IsNarrow;

    /// <summary>
    /// Une action du menu sur ce passage. La demande libre ouvre d'abord sa zone de texte ; les autres partent, la première
    /// fois dans ce coffre après avoir montré ce qui part.
    /// </summary>
    public async Task AskOnPassageAsync(AssistantSelectionAction action, AssistantPassage passage)
    {
        ArgumentNullException.ThrowIfNull(passage);
        if (!IsAvailable || Phase is AssistantPhase.Asking or AssistantPhase.Confirming or AssistantPhase.Comparing || PassagePhase is AssistantPassagePhase.Asking or AssistantPassagePhase.Confirming)
        {
            return;
        }
        if (IsNarrow)
        {
            // Le tiroir et la carte ne tiennent pas ensemble sous le texte.
            IsOpen = false;
        }
        _passage = passage;
        PassageAction = action;
        PassageAnswer = string.Empty;
        if (passage.Paragraph.Length > AssistantSelection.MaximumLength)
        {
            FailPassage(AssistantText.PassageTooLong, string.Empty);
            return;
        }
        if (action == AssistantSelectionAction.Free)
        {
            PassageFree = string.Empty;
            PassagePhase = AssistantPassagePhase.Writing;
            return;
        }
        await AskPassageAsync().ConfigureAwait(true);
    }

    /// <summary>Envoie la demande libre.</summary>
    [RelayCommand(CanExecute = nameof(CanSendFree))]
    private async Task SendFreeAsync()
    {
        if (IsWritingPassage)
        {
            await AskPassageAsync().ConfigureAwait(true);
        }
    }

    private bool CanSendFree() => !string.IsNullOrWhiteSpace(PassageFree);

    /// <summary>« Autre version », ou « Réessayer » : la même demande, de nouveau.</summary>
    [RelayCommand]
    private async Task AnotherVersionAsync()
    {
        if (PassagePhase is AssistantPassagePhase.Answered or AssistantPassagePhase.Failed && _passage is { Paragraph.Length: <= AssistantSelection.MaximumLength })
        {
            await AskPassageAsync().ConfigureAwait(true);
        }
    }

    /// <summary>Arrête la demande sur le passage.</summary>
    [RelayCommand(CanExecute = nameof(IsAskingPassage))]
    private void StopPassage() => _askingPassage?.Cancel();

    /// <summary>Ferme la carte : rien n'est écrit.</summary>
    [RelayCommand]
    private void CancelPassage()
    {
        _askingPassage?.Cancel();
        ForgetPassage();
    }

    /// <summary>Écrit la réponse à la place du passage ; une définition va au lexique de la fiche.</summary>
    [RelayCommand]
    private async Task ReplacePassageAsync()
    {
        if (!IsPassageAnswered || _passage is not { } passage)
        {
            return;
        }
        bool written;
        if (PassageAction == AssistantSelectionAction.Define)
        {
            var text = await _sheet.Text().ConfigureAwait(true);
            var definition = new AssistantProposal(AssistantProposalKind.Define, AssistantSelection.Term(passage), PassageAnswer, string.Empty);
            written = text is not null && AssistantProposals.Apply(text, definition) is { } next && await _sheet.Replace(text, next).ConfigureAwait(true);
        }
        else
        {
            written = await _sheet.Replace(passage.Paragraph, AssistantSelection.Replaced(passage, PassageAnswer)).ConfigureAwait(true);
        }
        Written(written);
    }

    /// <summary>Écrit la réponse sous le paragraphe : les deux restent.</summary>
    [RelayCommand]
    private async Task InsertBelowAsync()
    {
        if (CanInsertBelow && _passage is { } passage)
        {
            Written(await _sheet.Replace(passage.Paragraph, AssistantSelection.Below(passage, PassageAnswer)).ConfigureAwait(true));
        }
    }

    private void Written(bool written)
    {
        if (written)
        {
            ForgetPassage();
        }
        else
        {
            FailPassage(AssistantText.Gone, string.Empty);
        }
    }

    private async Task AskPassageAsync()
    {
        if (_passage is not { } passage)
        {
            return;
        }
        var preferences = _machine.Current;
        var request = AssistantSelection.Request(preferences.AssistantTexts, PassageAction, passage, PassageFree);
        _passageRequest = request;
        if (AssistantAccess.AsksBeforeSending(preferences, _sheet.Root() ?? string.Empty))
        {
            var about = AssistantContexts.Of(preferences.AssistantTexts, AssistantContextKind.AboutMe);
            ConfirmSheet = AssistantText.ConfirmPassage(_sheet.Title());
            ConfirmSheetWords = AssistantText.WordCount(WordsOf(passage.Paragraph));
            ConfirmInstructionsWords = AssistantText.WordCount(WordsOf(request.Instructions) - WordsOf(about));
            ConfirmHasAbout = about.Length > 0;
            ConfirmAboutWords = AssistantText.WordCount(WordsOf(about));
            ConfirmHasFolders = false;
            ConfirmExact = request.Instructions + "\n\n" + request.Content;
            ShowsExact = false;
            Silence = false;
            PassagePhase = AssistantPassagePhase.Confirming;
            return;
        }
        await SendPassageAsync(request).ConfigureAwait(true);
    }

    private async Task SendPassageAsync(AssistantRequest request)
    {
        PassagePhase = AssistantPassagePhase.Asking;
        _askingPassage?.Dispose();
        _askingPassage = new CancellationTokenSource();
        var answer = await _engine.AskAsync(request, _askingPassage.Token).ConfigureAwait(true);
        if (PassagePhase != AssistantPassagePhase.Asking || !ReferenceEquals(request, _passageRequest))
        {
            // La carte a été fermée, ou la fiche a quitté l'écriture : la réponse ne sert plus.
            return;
        }
        if (answer.Failure == AssistantFailure.Stopped)
        {
            ForgetPassage();
        }
        else if (!answer.IsSuccess)
        {
            FailPassage(AssistantText.FailureTitle(answer.Failure), AssistantText.FailureHelp(answer.Failure));
        }
        else if (AssistantSelection.Read(answer.Text, PassageAction) is not { } text)
        {
            FailPassage(AssistantText.FailureTitle(AssistantFailure.Unreadable), AssistantText.FailureHelp(AssistantFailure.Unreadable));
        }
        else
        {
            PassageAnswer = text;
            PassagePhase = AssistantPassagePhase.Answered;
        }
    }

    private void FailPassage(string title, string help)
    {
        PassageProblem = title;
        PassageProblemHelp = help;
        PassagePhase = AssistantPassagePhase.Failed;
    }

    private void ForgetPassage()
    {
        _passage = null;
        _passageRequest = null;
        PassageAnswer = string.Empty;
        PassageFree = string.Empty;
        PassagePhase = AssistantPassagePhase.None;
    }
}
