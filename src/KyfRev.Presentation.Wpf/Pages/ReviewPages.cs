using System.ComponentModel;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Application.UseCases;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Shell;
using KyfRev.Rendering;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// Texte à trous d'un passage, comme dans la 0.x (<c>rappel.ts</c>) : le texte enregistré autour
/// de lui, le passage remplacé par un trou dont on donne le nombre de mots. Un contexte coupé à sa
/// longueur maximale perd son premier (ou dernier) mot, peut-être entamé, et se signale par « … ».
/// </summary>
/// <param name="Before">Texte juste avant le passage, sans mot coupé.</param>
/// <param name="After">Texte juste après le passage, sans mot coupé.</param>
/// <param name="MoreBefore">Le texte continue avant.</param>
/// <param name="MoreAfter">Le texte continue après.</param>
/// <param name="Words">Mots du passage, ponctuation isolée exclue.</param>
public sealed partial record Cloze(string Before, string After, bool MoreBefore, bool MoreAfter, int Words)
{
    /// <summary>Longueur du contexte enregistré de chaque côté d'un passage (en unités UTF-16).</summary>
    public const int Context = 32;

    /// <summary>« … texte avant » : ce qui précède le trou.</summary>
    public string Leading => MoreBefore ? $"… {Before}" : Before;

    /// <summary>« texte après … » : ce qui suit le trou.</summary>
    public string Trailing => MoreAfter ? $"{After} …" : After;

    /// <summary>Le texte à trous du passage ancré par <paramref name="anchor"/>.</summary>
    public static Cloze Of(Anchor anchor)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        var moreBefore = anchor.Before.Length >= Context;
        var moreAfter = anchor.After.Length >= Context;
        var before = Spaces().Replace(moreBefore ? FirstWord().Replace(anchor.Before, string.Empty) : anchor.Before, " ").TrimStart();
        var after = Spaces().Replace(moreAfter ? LastWord().Replace(anchor.After, string.Empty) : anchor.After, " ").TrimEnd();
        // Une ponctuation isolée (« : », « — ») ne compte pas pour un mot.
        var words = Spaces().Split(anchor.Exact).Count(word => LetterOrNumber().IsMatch(word));
        return new Cloze(before, after, moreBefore, moreAfter, words);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^\S*\s+")]
    private static partial Regex FirstWord();

    [GeneratedRegex(@"\s+\S*\z")]
    private static partial Regex LastWord();

    [GeneratedRegex(@"[\p{L}\p{N}]")]
    private static partial Regex LetterOrNumber();
}

/// <summary>
/// Un passage ou une définition à réviser, comme dans la 0.x (<c>Passage.svelte</c>) : une carte
/// mémoire. L'explication d'une définition reste cachée jusqu'à ce qu'on la demande ; avec le
/// rappel actif, le passage aussi : son commentaire et le texte autour d'abord, le passage
/// remplacé par un trou. La barre de révision suit.
/// </summary>
public sealed partial class PassagePageViewModel : ObservableObject, IReviewPage
{
    private readonly SheetUseCases _sheets;
    private readonly Func<ItemKind, string, ReviewState, ReviewBarViewModel> _reviewBar;
    private readonly bool _activeRecall;
    private readonly Action _back;
    private readonly Action<string> _openSheet;

    /// <summary>Le passage <paramref name="passageId"/> de la fiche <paramref name="sheetId"/>.</summary>
    public PassagePageViewModel(SheetUseCases sheets, Func<ItemKind, string, ReviewState, ReviewBarViewModel> reviewBar, string passageId, string sheetId, bool activeRecall, Action back, Action<string> openSheet)
    {
        ArgumentNullException.ThrowIfNull(sheets);
        ArgumentNullException.ThrowIfNull(reviewBar);
        ArgumentNullException.ThrowIfNull(passageId);
        ArgumentNullException.ThrowIfNull(sheetId);
        ArgumentNullException.ThrowIfNull(back);
        ArgumentNullException.ThrowIfNull(openSheet);
        _sheets = sheets;
        _reviewBar = reviewBar;
        PassageId = passageId;
        SheetId = sheetId;
        _activeRecall = activeRecall;
        _back = back;
        _openSheet = openSheet;
        SheetTitle = string.Empty;
        IsLoading = true;
    }

    /// <summary>L'annotation.</summary>
    public string PassageId { get; }

    /// <summary>Sa fiche.</summary>
    public string SheetId { get; }

    /// <summary>Lecture en cours.</summary>
    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    /// <summary>Le passage n'a pas pu être ouvert.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    /// <summary>Un refus est affiché.</summary>
    public bool HasError => Error is not null;

    /// <summary>Titre de la fiche.</summary>
    [ObservableProperty]
    public partial string SheetTitle { get; private set; }

    /// <summary>Le passage, une fois lu.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLoaded), nameof(IsDefinition), nameof(IsRecall), nameof(IsPlain), nameof(TypeLabel), nameof(Source), nameof(Term),
        nameof(Explanation), nameof(Quote), nameof(Comment), nameof(HasComment), nameof(ShowsCommentBelow), nameof(Cloze), nameof(HiddenPassage), nameof(AnchorWarning),
        nameof(HasAnchorWarning), nameof(ClozeMiddle), nameof(ClozeSpoken), nameof(CanType), nameof(ShowsConfidence), nameof(ShowsShowButton), nameof(SureButForgottenNotice),
        nameof(HasSureButForgotten))]
    public partial AnnotationView? Annotation { get; private set; }

    /// <summary>La barre de révision du passage.</summary>
    [ObservableProperty]
    public partial ReviewBarViewModel? Review { get; private set; }

    /// <summary>L'explication, ou le passage en rappel actif, a été demandé.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHidden), nameof(ClozeMiddle), nameof(ClozeSpoken), nameof(ShowsConfidence), nameof(ShowsShowButton))]
    public partial bool IsRevealed { get; private set; }

    /// <summary>
    /// Avant de voir, la carte demande si l'on est sûr ou hésitant (rangée 32D, toujours depuis le 29/11) : « Sûr » et
    /// « Hésitant » se montrent à la place du bouton qui affiche, tant que quelque chose reste caché.
    /// </summary>
    public bool ShowsConfidence => CanType && IsHidden;

    /// <summary>Le bouton « Afficher » se montre : la question ne le remplace pas.</summary>
    public bool ShowsShowButton => !ShowsConfidence;

    /// <summary>Ce qui a été dit avant de voir ; rien tant que rien ne l'a été.</summary>
    [ObservableProperty]
    public partial Domain.Reviews.ReviewConfidence? Confidence { get; private set; }

    /// <summary>« La dernière fois (J7, le 21 nov.), vous étiez sûr, et vous l'aviez oublié. » ; rien sinon.</summary>
    public string? SureButForgottenNotice => Annotation?.Review.LastSureButForgotten is { } last
        ? ConfidenceText.SureButForgottenOf(last.Step, last.Day)
        : null;

    /// <summary>Un « sûr mais oublié » se signale.</summary>
    public bool HasSureButForgotten => SureButForgottenNotice is not null;

    /// <summary>« Sûr » (1) : dit, et la réponse s'affiche aussitôt, la réponse tapée comparée s'il y en a une.</summary>
    [RelayCommand]
    private void Sure() => Say(Domain.Reviews.ReviewConfidence.Sure);

    /// <summary>« Hésitant » (2) : dit, et la réponse s'affiche aussitôt.</summary>
    [RelayCommand]
    private void Hesitant() => Say(Domain.Reviews.ReviewConfidence.Hesitant);

    private void Say(Domain.Reviews.ReviewConfidence confidence)
    {
        if (!ShowsConfidence)
        {
            return;
        }
        Confidence = confidence;
        Review?.Confidence = confidence;
        Check();
    }

    /// <summary>Le passage est lu.</summary>
    public bool IsLoaded => Annotation is not null;

    /// <summary>Une définition.</summary>
    public bool IsDefinition => Annotation?.Definition is not null;

    /// <summary>Passage en rappel actif : le texte autour d'abord, le passage remplacé par un trou.</summary>
    public bool IsRecall => _activeRecall && Annotation is not null && !IsDefinition;

    /// <summary>Passage montré tel quel.</summary>
    public bool IsPlain => Annotation is not null && !IsDefinition && !IsRecall;

    /// <summary>L'explication ou le passage reste à demander.</summary>
    public bool IsHidden => !IsRevealed;

    /// <summary>« Définition · J3 », « Passage · archivé ».</summary>
    public string TypeLabel => Annotation is null ? string.Empty
        : IsDefinition ? $"{ReviewText.Definition} · {Annotation.Review.Step ?? ReviewText.DefinitionArchivedStep}"
        : $"{ReviewText.Passage} · {Annotation.Review.Step ?? ReviewText.PassageArchivedStep}";

    /// <summary>« Fiche › Section › Sous-section ».</summary>
    public string Source => Annotation is null ? string.Empty : string.Join(" › ", [SheetTitle, .. Annotation.Anchor.Section]);

    /// <summary>Terme d'une définition.</summary>
    public string? Term => Annotation?.Definition?.Term;

    /// <summary>Explication d'une définition.</summary>
    public string? Explanation => Annotation?.Definition?.Explanation;

    /// <summary>« « Le passage surligné » ».</summary>
    public string Quote => Annotation is null ? string.Empty : $"« {Annotation.Anchor.Exact} »";

    /// <summary>Mon commentaire.</summary>
    public string? Comment => Annotation?.Comment;

    /// <summary>Un commentaire est écrit.</summary>
    public bool HasComment => Comment is not null;

    /// <summary>Hors rappel actif, le commentaire suit la carte (en rappel actif, il la précède comme indice).</summary>
    public bool ShowsCommentBelow => HasComment && !IsRecall;

    /// <summary>Texte à trous, en rappel actif.</summary>
    public Cloze? Cloze => IsRecall ? Cloze.Of(Annotation!.Anchor) : null;

    /// <summary>« passage caché : 3 mots », pour le lecteur d'écran.</summary>
    public string HiddenPassage => Cloze is { } cloze
        ? ReviewText.HiddenPassageOf(Dates.Plural(cloze.Words, ReviewText.HiddenWordsOneOf, ReviewText.HiddenWordsManyOf))
        : string.Empty;

    /// <summary>À la place du passage : le nombre de ses mots tant qu'il est caché, puis le passage.</summary>
    public string ClozeMiddle => Cloze is not { } cloze ? string.Empty
        : IsRevealed ? Annotation!.Anchor.Exact
        : Dates.Plural(cloze.Words, ReviewText.HiddenWordsOneOf, ReviewText.HiddenWordsManyOf);

    /// <summary>Le texte à trous tel que le lit le lecteur d'écran (« … avant passage caché : 3 mots après … »).</summary>
    public string ClozeSpoken => Cloze is not { } cloze ? string.Empty
        : string.Join(" ", new[] { cloze.Leading, IsRevealed ? Annotation!.Anchor.Exact : HiddenPassage, cloze.Trailing }.Select(part => part.Trim()).Where(part => part.Length > 0));

    /// <summary>Position du passage à vérifier ou introuvable ; rien s'il est ancré.</summary>
    public string? AnchorWarning => Annotation?.AnchorState switch
    {
        AnchorState.NeedsReview => ReviewText.AnchorNeedsReview,
        AnchorState.NotFound => ReviewText.AnchorNotFound,
        _ => null,
    };

    /// <summary>Un avertissement d'ancrage est affiché.</summary>
    public bool HasAnchorWarning => AnchorWarning is not null;

    /// <summary>Lit la fiche et y trouve le passage.</summary>
    [RelayCommand]
    private async Task LoadAsync()
    {
        IsLoading = true;
        try
        {
            var outcome = await Task.Run(() => _sheets.Open(SheetId)).ConfigureAwait(true);
            if (!outcome.Succeeded)
            {
                Error = outcome.Error;
                return;
            }
            SheetTitle = outcome.Value.Title;
            var annotation = outcome.Value.Annotations.FirstOrDefault(candidate => candidate.Id == PassageId);
            if (annotation is null)
            {
                Error = ReviewText.PassageNotFound;
                return;
            }
            Annotation = annotation;
            Review = _reviewBar(ItemKind.Passage, PassageId, annotation.Review);
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>Montre l'explication, ou le passage caché.</summary>
    [RelayCommand]
    private void Reveal() => IsRevealed = true;

    /// <summary>Ce qui se tape avant de voir (rangée 33A) : l'explication d'une définition, ou le passage en rappel actif.</summary>
    [ObservableProperty]
    public partial string Typed { get; set; } = string.Empty;

    /// <summary>La réponse tapée, comparée ; rien tant qu'on n'a rien tapé.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAnswer))]
    public partial HoleAnswer? Answer { get; private set; }

    /// <summary>Une réponse a été tapée et comparée.</summary>
    public bool HasAnswer => Answer is not null;

    /// <summary>On peut taper sa réponse : une définition, ou un passage en rappel actif.</summary>
    public bool CanType => IsDefinition || IsRecall;

    /// <summary>Ce qui se compare : l'explication d'une définition, ou le passage.</summary>
    private string Expected => (IsDefinition ? Explanation : Annotation?.Anchor.Exact) ?? string.Empty;

    /// <summary>
    /// Entrée dans le champ : la réponse est comparée, mot à mot pour une phrase, et l'explication ou le passage s'affiche ;
    /// sans rien de tapé, il s'affiche seulement. La comparaison aide à décider : Valider et « J'avais oublié » décident.
    /// </summary>
    [RelayCommand]
    private void Check()
    {
        var shown = Typed.Trim();
        if (shown.Length > 0 && Annotation is not null)
        {
            Answer = new HoleAnswer(PassageId, shown, Expected, Domain.Answers.AnswerComparison.Compare(Expected, shown));
            Review?.Answers = AnswerText.Summary([Answer]);
        }
        IsRevealed = true;
    }

    /// <summary>« Je l'avais quand même » : l'écart compte comme retrouvé, pour cette fois ; rien ne s'écrit.</summary>
    [RelayCommand]
    private void Accept()
    {
        if (Answer is { IsFound: false } answer)
        {
            Answer = answer with { Accepted = true };
            Review?.Answers = AnswerText.Summary([Answer]);
        }
    }

    /// <summary>Revient à la vue d'où le passage a été ouvert.</summary>
    [RelayCommand]
    private void Back() => _back();

    /// <summary>Ouvre la fiche du passage.</summary>
    [RelayCommand]
    private void SeeInSheet() => _openSheet(SheetId);
}

/// <summary>
/// Une fiche ouverte pour la lire et la réviser : son plan à gauche, son texte, ses passages et ses rétroliens à droite, et la
/// barre de révision. Ouvrir une fiche ne valide rien. Les volets se replient quand la fenêtre rétrécit, le
/// plan d'abord ; ils s'ouvrent alors par-dessus le texte, avec les mêmes boutons.
/// </summary>
public sealed partial class SheetPageViewModel : ObservableObject, IReviewPage, ILeaving, INavigationAware
{
    /// <summary>Largeur du plan à côté du texte.</summary>
    public const double OutlineWidth = 230;

    /// <summary>Largeur des passages à côté du texte.</summary>
    public const double PassagesWidth = 300;

    /// <summary>
    /// La plus grande largeur du texte : celle de la colonne « Large », environ 115 caractères par ligne à la taille normale.
    /// C'est aussi la largeur que peut prendre, en lecture, un tableau, une image ou un schéma plus large que la colonne choisie.
    /// </summary>
    public const double TextMaxWidth = 820;

    /// <summary>La colonne « Confortable », environ 95 caractères par ligne : celle d'une fiche, sauf autre choix.</summary>
    public const double ComfortableTextWidth = 680;

    /// <summary>La colonne « Étroite », environ 80 caractères par ligne.</summary>
    public const double NarrowTextWidth = 570;

    /// <summary>La largeur de la colonne de texte choisie.</summary>
    public static double ColumnWidth(ReadingColumn column) => column switch
    {
        ReadingColumn.Narrow => NarrowTextWidth,
        ReadingColumn.Wide => TextMaxWidth,
        _ => ComfortableTextWidth,
    };

    /// <summary>Largeur du plan ouvert par-dessus le texte.</summary>
    public const double OutlineOverlayWidth = 280;

    /// <summary>Largeur des passages ouverts par-dessus le texte.</summary>
    public const double PassagesOverlayWidth = 320;

    /// <summary>En dessous, les passages ne tiennent plus à côté du texte.</summary>
    public const double PassagesMinimum = 880;

    /// <summary>En dessous, le plan ne tient plus à côté du reste.</summary>
    public const double OutlineMinimum = 1120;

    /// <summary>Longueur maximale d'un passage, comme dans la 0.x.</summary>
    public const int PassageMaximum = 10_000;

    /// <summary>Longueur maximale d'un terme, comme dans la 0.x.</summary>
    public const int TermMaximum = 200;

    /// <summary>Longueur maximale d'un commentaire ou d'une explication, comme dans la 0.x.</summary>
    public const int CommentMaximum = 10_000;

    private readonly SheetUseCases _sheets;
    private readonly Func<ItemKind, string, ReviewState, ReviewBarViewModel> _reviewBar;
    private readonly IFocusMode? _focusMode;
    private readonly Action _back;
    private readonly Action<string> _openSheet;
    private readonly IExternalLinks _links;
    private readonly AnnotationUseCases _annotations;
    private readonly Func<OpenedSheet, SheetEditorViewModel> _editor;
    private readonly Func<bool> _activeRecall;
    /// <summary>La saisie se fait au plus en autant de fois : on peut encore y écrire pendant qu'elle s'enregistre.</summary>
    private const int EditorSaves = 3;

    /// <summary>Où la saisie ouverte créera son annotation ; rien si elle en change une.</summary>
    private TextPosition? _editedPosition;

    /// <summary>L'annotation que change la saisie ouverte ; rien si elle en crée une.</summary>
    private string? _editedId;
    private (string Comment, string Term, string Explanation) _editorOpened = (string.Empty, string.Empty, string.Empty);

    /// <summary>L'enregistrement en cours de la saisie. Un seul à la fois : deux créeraient deux passages.</summary>
    private Task<bool>? _savingEditor;

    /// <summary>Le coffre a refusé la saisie ; rien avant, ou si elle n'est pas finie.</summary>
    private Refusal? _editorRefusal;
    private IReadOnlyList<VaultDefinition> _definitions = [];
    private CancellationTokenSource? _backlinksRequest;

    /// <summary>La fiche <paramref name="sheetId"/>.</summary>
    public SheetPageViewModel(SheetUseCases sheets, AnnotationUseCases annotations, Func<ItemKind, string, ReviewState, ReviewBarViewModel> reviewBar, string sheetId, Action back, Action<string> openSheet, IExternalLinks links, Func<OpenedSheet, SheetEditorViewModel> editor, bool revising = false, Func<bool>? activeRecall = null)
    {
        _activeRecall = activeRecall ?? (() => false);
        IsRevising = revising;
        Holes.IsActive = revising && _activeRecall();
        Holes.Changed += OnHolesChanged;
        ArgumentNullException.ThrowIfNull(sheets);
        ArgumentNullException.ThrowIfNull(annotations);
        ArgumentNullException.ThrowIfNull(reviewBar);
        ArgumentNullException.ThrowIfNull(sheetId);
        ArgumentNullException.ThrowIfNull(back);
        ArgumentNullException.ThrowIfNull(openSheet);
        ArgumentNullException.ThrowIfNull(links);
        ArgumentNullException.ThrowIfNull(editor);
        _editor = editor;
        _sheets = sheets;
        _reviewBar = reviewBar;
        SheetId = sheetId;
        _back = back;
        _openSheet = openSheet;
        _links = links;
        _annotations = annotations;
        EditorComment = string.Empty;
        EditorTerm = string.Empty;
        EditorExplanation = string.Empty;
        WantsOutline = true;
        WantsPassages = true;
        WantsBacklinks = true;
        Backlinks = [];
        LinkPreview = new LinkPreviewViewModel(sheets.Preview, openSheet);
        PageWidth = double.PositiveInfinity;
        IsLoading = true;
        ShowsOpening = true;
        IsSettling = true;
    }

    /// <summary>La fiche.</summary>
    public string SheetId { get; }

    /// <summary>L'aperçu des liens vers d'autres fiches.</summary>
    public LinkPreviewViewModel LinkPreview { get; }

    /// <summary>Les fiches qui mènent à celle-ci, relues à chaque ouverture.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BacklinksLabel), nameof(BacklinksHeading))]
    public partial IReadOnlyList<BacklinkEntry> Backlinks { get; private set; }

    /// <summary>Elles n'ont pas pu être cherchées.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBacklinksError))]
    public partial string? BacklinksError { get; private set; }

    /// <summary>Un refus est à dire dans le panneau.</summary>
    public bool HasBacklinksError => BacklinksError is not null;

    /// <summary>Le panneau a quelque chose à dire ; comme dans la 0.x, seulement en lecture.</summary>
    public bool HasBacklinks => IsReading && !IsRevising && (Backlinks.Count > 0 || HasBacklinksError);

    /// <summary>« Rétroliens · 2 ».</summary>
    public string BacklinksLabel => ReadingText.BacklinksOf(Backlinks.Count);

    /// <summary>« Fiches qui mènent ici · 2 ».</summary>
    public string BacklinksHeading => ReadingText.BacklinksTitleOf(Backlinks.Count);

    /// <summary>Lecture en cours.</summary>
    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    /// <summary>« Ouverture de la fiche… » tient la place du texte : pendant une lecture, sauf la relecture au retour de l'écriture.</summary>
    [ObservableProperty]
    public partial bool ShowsOpening { get; private set; }

    /// <summary>
    /// La fiche se pose : de son ouverture à la fin de sa première lecture, rétroliens compris. Ce qu'elle apprend d'ici là
    /// (elle a un plan, des passages) prend sa place d'un coup, sans glisser ni pousser le texte.
    /// </summary>
    [ObservableProperty]
    public partial bool IsSettling { get; private set; }

    /// <summary>La fiche n'a pas pu être ouverte.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    /// <summary>Un refus est affiché.</summary>
    public bool HasError => Error is not null;

    /// <summary>Un lien n'a pas pu être suivi, ou un passage enregistré.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProblem))]
    public partial string? Problem { get; private set; }

    /// <summary>Un problème est affiché.</summary>
    public bool HasProblem => Problem is not null;

    /// <summary>Ce qui vient d'être fait, dit discrètement.</summary>
    [ObservableProperty]
    public partial string? Notice { get; private set; }

    /// <summary>Partager la fiche, ou l'enregistrer comme modèle ; rien sans cas d'usage.</summary>
    public SheetSharingViewModel? Sharing { get; init; }

    /// <summary>En dessous de cette largeur de page, le volet de l'assistant devient un tiroir par le bas.</summary>
    public const double AssistantMinimum = 880;

    /// <summary>Largeur du volet de l'assistant.</summary>
    public const double AssistantWidth = 340;

    /// <summary>Hauteur du tiroir de l'assistant.</summary>
    public const double AssistantDrawerHeight = 250;

    /// <summary>La hauteur du tiroir quand il montre les fiches à créer (rangée 48B) : il lui faut une carte entière.</summary>
    public const double AssistantSplitDrawerHeight = 340;

    /// <summary>La carte d'un passage confié à l'assistant est sous le texte (rangée 47B).</summary>
    public bool ShowsAssistantPassage => IsWriting && Assistant is { IsOnPassage: true, IsComparing: false };

    /// <summary>La hauteur du tiroir de l'assistant.</summary>
    public double AssistantDrawerSize => Assistant is { IsSplitting: true } ? AssistantSplitDrawerHeight : AssistantDrawerHeight;

    /// <summary>L'assistant de la fiche en écriture (rangée 47A) ; rien : aucun bouton, aucun volet.</summary>
    public AssistantSheetViewModel? Assistant
    {
        get;
        init
        {
            field = value;
            value?.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(AssistantSheetViewModel.IsOpen) or nameof(AssistantSheetViewModel.IsNarrow) or nameof(AssistantSheetViewModel.IsComparing) or nameof(AssistantSheetViewModel.IsSplitting) or nameof(AssistantSheetViewModel.IsOnPassage))
                {
                    OnPropertyChanged(nameof(ShowsAssistantPassage));
                    OnPropertyChanged(nameof(AssistantDrawerSize));
                    OnPropertyChanged(nameof(ShowsAssistantCompare));
                    OnPropertyChanged(nameof(ShowsAssistantSide));
                    OnPropertyChanged(nameof(ShowsAssistantDrawer));
                }
            };
        }
    }

    /// <summary>Le volet de l'assistant est à droite de la fiche.</summary>
    public bool ShowsAssistantSide => IsWriting && Assistant is { IsOpen: true, IsNarrow: false, IsComparing: false };

    /// <summary>La fiche récrite se compare à la place de l'éditeur (rangée 48A).</summary>
    public bool ShowsAssistantCompare => IsWriting && Assistant is { IsComparing: true };

    /// <summary>Le volet de l'assistant est un tiroir sous la fiche.</summary>
    public bool ShowsAssistantDrawer => IsWriting && Assistant is { IsOpen: true, IsNarrow: true, IsComparing: false };

    /// <summary>La fiche est lue, et peut partir.</summary>
    public bool CanShare => Sharing is not null && Reading is not null;

    /// <summary>Les actions communes sur une fiche, pour son clic droit (rangée 23A) ; rien sans elles.</summary>
    public SheetActionsViewModel? SheetActions { get; init; }

    /// <summary>Ce que le menu de la fiche sait d'elle ; rien tant qu'elle n'est pas lue.</summary>
    internal SheetTarget? MenuTarget => Reading is { } reading
        ? new SheetTarget(reading.SheetId, reading.Title) { IsArchived = reading.IsArchived, IsEveDue = Review?.IsEveDue == true, IsNote = reading.IsNote, Folder = reading.Folder }
        : null;

    /// <summary>Le mode en cours, marqué dans le menu de la fiche.</summary>
    internal SheetMode Mode => IsWriting ? SheetMode.Write : IsRevising ? SheetMode.Revise : SheetMode.Read;

    /// <summary>La pose de masques sur les images de la fiche ; rien sans cas d'usage.</summary>
    public ImageMaskEditorViewModel? Masks { get; init; }

    /// <summary>On peut poser des masques : la fiche est lue, en lecture, et pas en train d'être révisée.</summary>
    public bool CanMaskImages => Masks is not null && Reading is not null && IsReading && !IsRevising;

    /// <summary>
    /// Ouvre la pose de masques sur l'image de rang <paramref name="imageIndex"/> ; enregistrés, la fiche se relit et le
    /// dit.
    /// </summary>
    internal Task EditMasksAsync(int imageIndex, System.Windows.Media.ImageSource? picture)
    {
        if (Masks is not { } masks || !CanMaskImages)
        {
            return Task.CompletedTask;
        }
        masks.Saved -= OnMasksSaved;
        masks.Saved += OnMasksSaved;
        return masks.OpenAsync(SheetId, imageIndex, picture);
    }

    /// <summary>
    /// Ouvre la pose de masques sur une image de la fiche en cours d'écriture : le titre rendu s'écrit dans le texte, sans
    /// relire la fiche du disque.
    /// </summary>
    internal void EditMasksWhileWriting(System.Windows.Media.ImageSource? picture, string? title, Action<string?> apply, bool crop = false)
    {
        if (Masks is { } masks)
        {
            masks.Saved -= OnMasksSaved;
            masks.OpenFor(picture, title, apply, crop);
        }
    }

    private void OnMasksSaved(object? sender, EventArgs e)
    {
        Notice = Masks?.LastSaved;
        LoadCommand.Execute(null);
    }

    /// <summary>Un modèle vient d'être enregistré.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDone))]
    public partial string? Done { get; private set; }

    /// <summary>Il y a de quoi le dire.</summary>
    public bool HasDone => Done is not null;

    /// <summary>La fiche prête à lire.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Outline), nameof(CanShare), nameof(CanPrint))]
    public partial SheetReading? Reading { get; private set; }

    /// <summary>Ce qui se surligne dans le texte.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Highlight>? Highlights { get; private set; }

    /// <summary>L'annotation qui ressort.</summary>
    [ObservableProperty]
    public partial string? ActivePassage { get; private set; }

    /// <summary>Les mots définis du coffre, marqués dans le texte ; aucun en révision, où ils donneraient la réponse.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<DefinedWordMark>? Words { get; private set; }

    /// <summary>Les mots définis du coffre se marquent dans le texte : le réglage de cet ordinateur.</summary>
    public bool MarksDefinedWords { get; init; }

    /// <summary>Ouvre une fiche sur un passage : là où est défini un mot marqué d'une autre fiche.</summary>
    public Action<string, string>? OpenPassage { get; init; }

    /// <summary>Une saisie est ouverte : un commentaire ou une définition.</summary>
    [ObservableProperty]
    public partial bool IsEditing { get; private set; }

    /// <summary>La saisie porte sur une définition.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EditsComment), nameof(EditorTitle))]
    public partial bool EditsDefinition { get; private set; }

    /// <summary>La saisie porte sur un commentaire.</summary>
    public bool EditsComment => !EditsDefinition;

    /// <summary>Le titre de la saisie.</summary>
    public string EditorTitle => EditsDefinition ? ReadingText.DefinitionTitle : ReadingText.CommentTitle;

    /// <summary>Le commentaire écrit.</summary>
    [ObservableProperty]
    public partial string EditorComment { get; set; }

    /// <summary>Le terme écrit.</summary>
    [ObservableProperty]
    public partial string EditorTerm { get; set; }

    /// <summary>L'explication écrite.</summary>
    [ObservableProperty]
    public partial string EditorExplanation { get; set; }

    /// <summary>Ce qui empêche d'enregistrer la saisie.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEditorProblem))]
    public partial string? EditorProblem { get; private set; }

    /// <summary>La saisie ne peut pas être enregistrée.</summary>
    public bool HasEditorProblem => EditorProblem is not null;

    /// <summary>L'annotation dont la suppression est demandée.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDeleting), nameof(DeleteTitle))]
    public partial PassageEntry? Deleting { get; private set; }

    /// <summary>Une suppression attend sa confirmation.</summary>
    public bool IsDeleting => Deleting is not null;

    /// <summary>Le titre de la confirmation.</summary>
    public string DeleteTitle => Deleting is { IsDefinition: true } ? ReadingText.DeleteDefinitionTitle : ReadingText.DeletePassageTitle;

    /// <summary>Le plan de la fiche : en écriture, celui du texte en cours.</summary>
    public IReadOnlyList<OutlineEntry> Outline => Editor?.Preview?.Outline ?? Reading?.Outline ?? [];

    /// <summary>Ses passages et définitions.</summary>
    public IReadOnlyList<PassageEntry> Passages => Reading?.Passages ?? [];

    /// <summary>La fiche a des titres.</summary>
    public bool HasOutline => Outline.Count > 0;

    /// <summary>La fiche a des passages ou des définitions.</summary>
    public bool HasPassages => Passages.Count > 0 || TrashedPassages.Count > 0;

    /// <summary>Ce qui est à la corbeille de la fiche.</summary>
    public IReadOnlyList<TrashedPassage> TrashedPassages => Reading?.Trashed ?? [];

    /// <summary>La corbeille a quelque chose à rendre.</summary>
    public bool HasTrashedPassages => TrashedPassages.Count > 0;

    /// <summary>« Corbeille · 2 ».</summary>
    public string TrashLabel => ReadingText.TrashOf(TrashedPassages.Count);

    /// <summary>« Passages · 3 ».</summary>
    public string PassagesLabel => ReadingText.PassagesOf(Passages.Count);

    /// <summary>La barre de révision de la fiche ; refaite à chaque relecture, Ctrl+Entrée suit la nouvelle.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ValidateShortcut))]
    public partial ReviewBarViewModel? Review { get; private set; }

    /// <summary>Largeur de la page.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OutlineFits), nameof(PassagesFits), nameof(ShowsOutline), nameof(ShowsPassages), nameof(ShowsBacklinks), nameof(ShowsOutlineOverlay), nameof(ShowsPassagesOverlay), nameof(ShowsBacklinksOverlay), nameof(IsOutlineOn), nameof(IsPassagesOn), nameof(IsBacklinksOn), nameof(IsCompactHeader))]
    public partial double PageWidth { get; set; }

    /// <summary>
    /// En deçà de cette largeur de page, l'en-tête tient sur une ligne : l'état de l'enregistrement en icône, le plan et les
    /// passages sous « ⋯ ». C'est aussi là que le ruban laisse place à sa barre courte : sa largeur, plus les marges de la page.
    /// </summary>
    internal const double CompactHeaderWidth = Editing.EditorRibbon.CompactWidth + 32;

    /// <summary>La place du bouton des rétroliens dans l'en-tête : avec lui, les boutons passent plus tôt sous « ⋯ ».</summary>
    internal const double BacklinksToggleRoom = 130;

    /// <summary>La place du bouton du mode concentration dans l'en-tête.</summary>
    internal const double FocusToggleRoom = 52;

    /// <summary>L'en-tête est étroit : voir <see cref="CompactHeaderWidth"/>.</summary>
    public bool IsCompactHeader => PageWidth < CompactHeaderWidth + (HasBacklinks ? BacklinksToggleRoom : 0) + (CanFocus ? FocusToggleRoom : 0);

    /// <summary>Il y a un plan, des passages ou des rétroliens à montrer.</summary>
    public bool HasPanels => ShowsPanelToggles && (HasOutline || HasPassages || HasBacklinks);

    /// <summary>Le nom du « ⋯ » de l'en-tête étroit : les volets qu'il cache vraiment, avec le décompte des passages et des rétroliens ; sans volet, ses actions.</summary>
    public string PanelsMenuName
    {
        get
        {
            var panels = new[] { HasOutline ? ReadingText.Outline : null, HasPassages ? PassagesLabel : null, HasBacklinks ? BacklinksLabel : null }.OfType<string>().ToList();
            return panels.Count == 0 && Sharing is not null ? SharingText.MoreActions : ReadingText.PanelsMenuOf(panels);
        }
    }

    /// <summary>Le plan tient à côté du texte.</summary>
    public bool OutlineFits => PageWidth >= OutlineMinimum;

    /// <summary>Les passages tiennent à côté du texte.</summary>
    public bool PassagesFits => PageWidth >= PassagesMinimum;

    /// <summary>Le plan est voulu à côté du texte, quand il y tient.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsOutline), nameof(IsOutlineOn))]
    private partial bool WantsOutline { get; set; }

    /// <summary>Les passages sont voulus à côté du texte, quand ils y tiennent.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsPassages), nameof(IsPassagesOn))]
    private partial bool WantsPassages { get; set; }

    /// <summary>Les rétroliens sont voulus à côté du texte, quand ils y tiennent.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsBacklinks), nameof(IsBacklinksOn))]
    private partial bool WantsBacklinks { get; set; }

    /// <summary>Les rétroliens sont ouverts par-dessus le texte.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsBacklinksOverlay), nameof(IsBacklinksOn))]
    private partial bool BacklinksOverlaid { get; set; }

    /// <summary>Le plan est ouvert par-dessus le texte.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsOutlineOverlay), nameof(IsOutlineOn))]
    private partial bool OutlineOverlaid { get; set; }

    /// <summary>Les passages sont ouverts par-dessus le texte.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsPassagesOverlay), nameof(IsPassagesOn))]
    private partial bool PassagesOverlaid { get; set; }

    /// <summary>Le plan est montré à côté du texte.</summary>
    public bool ShowsOutline => HasOutline && WantsOutline && OutlineFits && !ShowsCode;

    /// <summary>Les passages sont montrés à côté du texte.</summary>
    public bool ShowsPassages => HasPassages && WantsPassages && PassagesFits && !ShowsCode;

    /// <summary>Le plan est montré par-dessus le texte.</summary>
    public bool ShowsOutlineOverlay => OutlineOverlaid && !OutlineFits && !ShowsCode;

    /// <summary>Les passages sont montrés par-dessus le texte.</summary>
    public bool ShowsPassagesOverlay => PassagesOverlaid && !PassagesFits && !ShowsCode;

    /// <summary>Les rétroliens sont montrés à côté du texte, dans la colonne des passages.</summary>
    public bool ShowsBacklinks => HasBacklinks && WantsBacklinks && PassagesFits && !ShowsCode;

    /// <summary>Les rétroliens sont montrés par-dessus le texte.</summary>
    public bool ShowsBacklinksOverlay => HasBacklinks && BacklinksOverlaid && !PassagesFits && !ShowsCode;

    /// <summary>Le bouton du plan : à côté du texte s'il y tient, sinon par-dessus.</summary>
    public bool IsOutlineOn
    {
        get => ShowsOutline || ShowsOutlineOverlay;
        set
        {
            if (OutlineFits)
            {
                WantsOutline = value;
            }
            else
            {
                PassagesOverlaid = false;
                BacklinksOverlaid = false;
                OutlineOverlaid = value;
            }
        }
    }

    /// <summary>
    /// Ctrl+Maj+O, comme dans la 0.x : le plan de la fiche s'ouvre, ou se referme, comme d'un clic sur son bouton. Rien
    /// pour une fiche sans titre, ou dans la vue Markdown, où le bouton n'est pas.
    /// </summary>
    [RelayCommand]
    private void ToggleOutline()
    {
        if (HasOutline && ShowsPanelToggles)
        {
            IsOutlineOn = !IsOutlineOn;
        }
    }

    /// <summary>Le bouton des passages : à côté du texte s'ils y tiennent, sinon par-dessus.</summary>
    public bool IsPassagesOn
    {
        get => ShowsPassages || ShowsPassagesOverlay;
        set
        {
            if (PassagesFits)
            {
                WantsPassages = value;
            }
            else
            {
                OutlineOverlaid = false;
                BacklinksOverlaid = false;
                PassagesOverlaid = value;
            }
        }
    }

    /// <summary>Le bouton des rétroliens : à côté du texte s'ils y tiennent, sinon par-dessus.</summary>
    public bool IsBacklinksOn
    {
        get => ShowsBacklinks || ShowsBacklinksOverlay;
        set
        {
            if (PassagesFits)
            {
                WantsBacklinks = value;
            }
            else
            {
                OutlineOverlaid = false;
                PassagesOverlaid = false;
                BacklinksOverlaid = value;
            }
        }
    }

    /// <summary>L'écriture en cours ; rien en lecture.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWriting), nameof(IsReading), nameof(IsReadOn), nameof(IsReviseOn), nameof(IsWriteOn), nameof(ValidateShortcut))]
    public partial SheetEditorViewModel? Editor { get; private set; }

    /// <summary>La fiche s'écrit.</summary>
    public bool IsWriting => Editor is not null;

    /// <summary>La fiche se lit.</summary>
    public bool IsReading => Editor is null;

    /// <summary>Le bouton « Lire » : le choisir revient à la lecture ; le mode en cours reste choisi.</summary>
    public bool IsReadOn
    {
        get => IsReading && !IsRevising;
        set
        {
            if (value)
            {
                _ = SwitchReadingAsync(false);
            }
            OnPropertyChanged();
        }
    }

    /// <summary>Le bouton « Réviser » : la fiche se relit, et, si le rappel actif est choisi, elle est à trous.</summary>
    public bool IsReviseOn
    {
        get => IsReading && IsRevising;
        set
        {
            if (value)
            {
                _ = SwitchReadingAsync(true);
            }
            OnPropertyChanged();
        }
    }

    /// <summary>Le mode de lecture voulu au retour de l'écriture (Lire ou Réviser) ; rien : celui d'avant.</summary>
    private bool? _wantedRevising;

    /// <summary>Le numéro de la dernière demande de Lire ou Réviser : pendant un retour de l'écriture, la dernière l'emporte.</summary>
    private int _readingRequest;

    /// <summary>
    /// Lire ou Réviser. Depuis l'écriture, le mode ne change qu'une fois tout enregistré et l'écriture quittée, en même temps
    /// qu'elle : la lecture paraît directement dans le mode choisi. Si l'écriture reste (un enregistrement refusé), rien ne
    /// change. « Réviser » puis « Lire » pendant l'enregistrement : la lecture paraît en Lire, sans passer par Réviser.
    /// </summary>
    private async Task SwitchReadingAsync(bool revising)
    {
        var request = ++_readingRequest;
        if (IsWriting || _stopping is not null)
        {
            _wantedRevising = revising;
            await StopWritingAsync().ConfigureAwait(true);
            if (request != _readingRequest)
            {
                return;
            }
            _wantedRevising = null;
        }
        if (IsReading)
        {
            SetRevising(revising);
        }
        OnPropertyChanged(nameof(IsReadOn));
        OnPropertyChanged(nameof(IsReviseOn));
    }

    /// <summary>
    /// Le mode va changer (Lire, Réviser, Écrire), et rien n'a encore bougé : la vue relève ce qu'il faut pour que la fiche
    /// reste au même endroit.
    /// </summary>
    public event EventHandler? ModeChanging;

    /// <summary>
    /// Appelé au retour de l'écriture, une fois tout enregistré, juste avant que l'éditeur ne s'en aille : la vue relève
    /// l'endroit de la fiche et l'image du texte, pendant qu'il est encore à l'écran.
    /// </summary>
    public Func<Task>? LeavingWriting { get; set; }

    /// <summary>
    /// Ce que la vue rend pour attendre la fin d'une bascule (son fondu fini, la fiche à sa place) : d'Écrire à Réviser, la
    /// fiche passe par Lire, et les trous attendent que la lecture soit posée. Rien : pas d'étape, d'un coup.
    /// </summary>
    public Func<Task>? ModeSettled { get; set; }

    /// <summary>
    /// « Écrire » redemandé pendant que l'écriture se quittait, l'éditeur encore là (rangée 42D) : il reste, et la vue retire
    /// ce qu'elle avait posé pour le départ.
    /// </summary>
    public event EventHandler? WritingKept;

    /// <summary>« Écrire » a été redemandé pendant le retour à la lecture en cours : l'écriture reste.</summary>
    private bool _keepsWriting;

    /// <summary>L'écriture a été ouverte depuis Réviser par Ctrl+E : elle y revient (en passant par Lire).</summary>
    private bool _returnsToRevising;

    /// <summary>La fiche est en révision.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReadOn), nameof(IsReviseOn), nameof(MarksDevices), nameof(SureButForgottenNotice), nameof(HasSureButForgotten))]
    public partial bool IsRevising { get; private set; }

    /// <summary>« La dernière fois (J7, le 21 nov.), vous étiez sûr, et vous l'aviez oublié. » ; rien hors révision, ou sinon.</summary>
    public string? SureButForgottenNotice => IsRevising && Review?.State.LastSureButForgotten is { } last
        ? ConfidenceText.SureButForgottenOf(last.Step, last.Day)
        : null;

    /// <summary>Un « sûr mais oublié » se signale.</summary>
    public bool HasSureButForgotten => SureButForgottenNotice is not null;

    /// <summary>Les équipements des schémas se marquent dans le texte (rangée 34D) : jamais en révision, pour ne rien souffler.</summary>
    public bool MarksDevices => !IsRevising;

    /// <summary>La mise en page de toutes les fiches du coffre (rangée 36E) ; rien : celle que le ruban avait à l'ouverture.</summary>
    public Func<PageLayout>? CommonPage { get; init; }

    /// <summary>Le ruban « Mise en page » montre celle que la fiche porte, ou celle de toutes les fiches si elle n'en porte pas.</summary>
    private void FollowPage(SheetReading reading)
    {
        if (PageSetup is not { } setup)
        {
            return;
        }
        if (reading.OwnPage is { } own)
        {
            setup.Follow(own, CommonPage?.Invoke() ?? setup.Layout);
        }
        else if (setup.AppliesToAll && CommonPage is { } common)
        {
            setup.Follow(null, common());
        }
    }

    /// <summary>
    /// À l'ouverture, la fiche passe en révision si elle est due (« Réviser si elle est due, sinon Lire », rangée 36C) : une
    /// fiche active, ni suspendue ni simple note, pas encore révisée aujourd'hui, dont l'échéance est arrivée ; ou une fiche
    /// archivée qui revient la veille d'un examen.
    /// </summary>
    public bool RevisesIfDue { get; set; }

    /// <summary>La fiche attend sa révision aujourd'hui.</summary>
    internal bool IsDue(ReviewState state) =>
        state.IsEveDue || (state.Status == ReviewStatus.Active && state.SuspendedOn is null && !state.IsNote && !state.ReviewedToday
        && state.DueDate is not null && Review is { IsEarly: false });

    /// <summary>Le lecteur à voix haute ; rien sans les voix de Windows.</summary>
    public ReadAloudViewModel? ReadAloud { get; init; }

    /// <summary>Le passage à montrer à l'ouverture, une seule fois ; rien pour la montrer depuis le début.</summary>
    public string? PassageToShow { get; set; }

    /// <summary>Le texte à sélectionner à l'ouverture, une seule fois : là où une extension rouvre la fiche.</summary>
    public (int Start, int End)? RangeToShow { get; set; }

    /// <summary>La sélection guidée qu'une extension demande dans cette fiche.</summary>
    public GuidedSelectionBar Guided { get; } = new();

    /// <summary>Le texte à trous de la révision.</summary>
    public TextHoles Holes { get; } = new();

    private void SetRevising(bool revising)
    {
        if (revising != IsRevising && IsReading)
        {
            ModeChanging?.Invoke(this, EventArgs.Empty);
        }
        Holes.IsActive = revising && _activeRecall();
        IsRevising = revising;
    }

    /// <summary>Le volet des passages tait ce que le texte masque encore ; la bande résume les réponses tapées.</summary>
    private void OnHolesChanged(object? sender, EventArgs e)
    {
        foreach (var entry in Passages)
        {
            entry.IsMasked = Holes.Masks(entry.Annotation.Id);
        }
        Review?.Answers = Holes.AnswersSummary;
        Review?.Confidence = Holes.Confidence;
    }

    partial void OnReviewChanged(ReviewBarViewModel? value)
    {
        value?.Answers = Holes.AnswersSummary;
        value?.Confidence = Holes.Confidence;
    }

    partial void OnReviewChanged(ReviewBarViewModel? oldValue, ReviewBarViewModel? newValue)
    {
        oldValue?.Changed -= OnReviewDone;
        newValue?.Changed += OnReviewDone;
        OnReviewDone(this, EventArgs.Empty);
    }

    /// <summary>La révision faite, le « sûr mais oublié » d'avant n'est plus le dernier : il ne se signale plus.</summary>
    private void OnReviewDone(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(SureButForgottenNotice));
        OnPropertyChanged(nameof(HasSureButForgotten));
    }

    /// <summary>
    /// La table des abréviations du coffre, lue si la fiche a des blocs de commandes (rangée 33B) : elle sert à comparer les
    /// commandes tapées. Sans table, elles se comparent telles qu'elles sont écrites.
    /// </summary>
    private async Task ReadAbbreviationsAsync()
    {
        if (Reading is not { } reading || !HasCommands(reading.Root))
        {
            return;
        }
        var table = await Task.Run(() => _sheets.Abbreviations(CancellationToken.None)).ConfigureAwait(true);
        Holes.Abbreviations = table is { Succeeded: true, Value: { } found } ? found : Domain.Answers.CommandAbbreviations.Empty;
        Holes.HasTable = table is { Succeeded: true, Value: not null };
    }

    private static bool HasCommands(RenderElement element) =>
        (element.Tag == "code" && ReviewMarks.IsCommands(element.Language)) || element.Children.OfType<RenderElement>().Any(HasCommands);

    /// <summary>Crée la table des abréviations, remplie pour Cisco IOS, à la demande : une simple note du coffre, à compléter.</summary>
    [RelayCommand]
    private async Task CreateAbbreviationsAsync()
    {
        var created = await Task.Run(_sheets.CreateAbbreviations).ConfigureAwait(true);
        if (!created.Succeeded)
        {
            Notice = created.Error;
            return;
        }
        await ReadAbbreviationsAsync().ConfigureAwait(true);
        Notice = AnswerText.TableCreated;
    }

    /// <summary>Le bouton « Écrire » : le choisir passe à l'écriture ; le mode en cours reste choisi.</summary>
    public bool IsWriteOn
    {
        get => IsWriting;
        set
        {
            if (value)
            {
                _ = EnterWritingAsync(leavesRevision: true);
            }
            OnPropertyChanged();
        }
    }

    /// <summary>Le code Markdown et son rendu prennent toute la largeur.</summary>
    public bool ShowsCode => Editor?.IsMarkdownShown == true;

    /// <summary>Les boutons du plan et des passages ont un sens.</summary>
    public bool ShowsPanelToggles => !ShowsCode;

    /// <summary>
    /// La largeur du texte : celle de la feuille quand la fiche a une mise en page, la colonne choisie sur ce poste sinon,
    /// ou toute la place pour le code et son rendu.
    /// </summary>
    public double TextWidth => ShowsCode ? double.PositiveInfinity : PageSetup is { IsPaged: true } paged ? paged.Layout.WidthPixels + PageScrollRoom : ReadingMaxWidth;

    /// <summary>À côté d'une feuille, un peu de bureau de chaque côté et la place de la barre de défilement : la feuille garde sa largeur exacte.</summary>
    public const double PageScrollRoom = 52;

    /// <summary>
    /// La mise en page de la fiche : sa feuille, son orientation, ses marges. Sans elle, la fiche est une feuille sans fin.
    /// </summary>
    public PageSetupViewModel? PageSetup
    {
        get;
        init
        {
            field = value;
            value?.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(PageSetupViewModel.Layout))
                {
                    OnPropertyChanged(nameof(TextWidth));
                    OnPropertyChanged(nameof(ZoomedTextWidth));
                }
            };
        }
    }

    /// <summary>Le plus petit zoom de la fiche.</summary>
    public const double MinimumSheetZoom = 0.5;

    /// <summary>Le plus grand.</summary>
    public const double MaximumSheetZoom = 2;

    /// <summary>Le pas des boutons − et +, et celui du curseur.</summary>
    public const double SheetZoomStep = 0.1;

    /// <summary>
    /// Le zoom de la fiche (1 : taille normale), en lecture, en révision et en écriture : la fiche grandit ou rétrécit, le
    /// reste de l'interface ne bouge pas.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SheetZoomPercent), nameof(SheetZoomLabel), nameof(ZoomedTextWidth), nameof(ShownSheetZoom), nameof(IsFitted))]
    [NotifyCanExecuteChangedFor(nameof(ZoomSheetInCommand), nameof(ZoomSheetOutCommand))]
    public partial double SheetZoom { get; set; } = 1;

    /// <summary>
    /// L'échelle à laquelle la feuille tient tout entière dans la place qu'elle a (rangée 41C) : 1 quand elle y tient à sa
    /// taille, moins dans une fenêtre plus étroite qu'elle. La page qui montre la fiche la mesure. Une fiche sans feuille
    /// (« Sans fin ») n'en a pas : son texte se range dans la place.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SheetZoomLabel), nameof(ZoomedTextWidth), nameof(ShownSheetZoom), nameof(IsFitted))]
    [NotifyCanExecuteChangedFor(nameof(ZoomSheetInCommand), nameof(ZoomSheetOutCommand))]
    public partial double FitZoom { get; set; } = 1;

    partial void OnFitZoomChanged(double value)
    {
        if (value is not (> 0 and <= 1))
        {
            FitZoom = value > 1 ? 1 : MinimumFitZoom;
            return;
        }
        // La place est revenue : le zoom choisi tient de nouveau, et la feuille s'ajustera encore la prochaine fois.
        if (value >= SheetZoom)
        {
            FollowsFit = true;
        }
    }

    /// <summary>En deçà, une feuille ne se lit plus du tout : l'ajustement s'arrête là.</summary>
    public const double MinimumFitZoom = 0.2;

    /// <summary>
    /// La feuille s'ajuste à la place : c'est le cas tant qu'on n'a pas choisi un zoom à la main dans une fenêtre trop
    /// étroite pour lui. Choisi à la main, il est tenu, et la feuille se fait défiler de côté.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SheetZoomLabel), nameof(ZoomedTextWidth), nameof(ShownSheetZoom), nameof(IsFitted))]
    [NotifyCanExecuteChangedFor(nameof(ZoomSheetInCommand), nameof(ZoomSheetOutCommand))]
    public partial bool FollowsFit { get; private set; } = true;

    /// <summary>L'échelle à laquelle la fiche est montrée : le zoom choisi, ou moins quand la feuille s'ajuste à la place.</summary>
    public double ShownSheetZoom => FollowsFit && FitZoom < SheetZoom ? FitZoom : SheetZoom;

    /// <summary>La feuille est montrée plus petite que le zoom choisi, pour tenir dans la place.</summary>
    public bool IsFitted => ShownSheetZoom < SheetZoom;

    /// <summary>« Ajuster à la largeur » : la feuille s'ajuste de nouveau à la place.</summary>
    public void FollowFit() => FollowsFit = true;

    partial void OnSheetZoomChanged(double value)
    {
        var bounded = Math.Clamp(Math.Round(value / SheetZoomStep) * SheetZoomStep, MinimumSheetZoom, MaximumSheetZoom);
        bounded = Math.Round(bounded, 2);
        if (bounded != value)
        {
            SheetZoom = bounded;
            return;
        }
        SheetZoomChanged?.Invoke(value);
    }

    /// <summary>Ce qui retient le zoom choisi, d'une fiche à l'autre et d'une séance à l'autre.</summary>
    public Action<double>? SheetZoomChanged { get; init; }

    /// <summary>Le zoom en pourcentage, pour le curseur.</summary>
    public double SheetZoomPercent
    {
        get => Math.Round(SheetZoom * 100);
        set => ChooseSheetZoom(value / 100);
    }

    /// <summary>« 100 % » : l'échelle montrée, celle de l'ajustement quand la feuille s'ajuste (« 55 % »).</summary>
    public string SheetZoomLabel => string.Create(System.Globalization.CultureInfo.GetCultureInfo("fr-FR"), $"{Math.Round(ShownSheetZoom * 100):0} %");

    /// <summary>La largeur du texte, zoom compris : la fiche zoomée s'élargit, au lieu de se resserrer dans la même place.</summary>
    public double ZoomedTextWidth => TextWidth * ShownSheetZoom;

    private bool CanZoomSheetIn => ShownSheetZoom < MaximumSheetZoom;

    private bool CanZoomSheetOut => ShownSheetZoom > MinimumSheetZoom;

    /// <summary>Agrandit la fiche d'un pas, depuis l'échelle montrée : d'une feuille ajustée à 55 %, on passe à 60 %.</summary>
    [RelayCommand(CanExecute = nameof(CanZoomSheetIn))]
    private void ZoomSheetIn() => ChooseSheetZoom((Math.Floor(Math.Round(ShownSheetZoom / SheetZoomStep, 6)) + 1) * SheetZoomStep);

    /// <summary>Rétrécit la fiche d'un pas, depuis l'échelle montrée.</summary>
    [RelayCommand(CanExecute = nameof(CanZoomSheetOut))]
    private void ZoomSheetOut() => ChooseSheetZoom((Math.Ceiling(Math.Round(ShownSheetZoom / SheetZoomStep, 6)) - 1) * SheetZoomStep);

    /// <summary>Revient à 100 %, même dans une fenêtre trop étroite pour la feuille : elle se fait alors défiler de côté.</summary>
    [RelayCommand]
    private void ResetSheetZoom() => ChooseSheetZoom(1);

    /// <summary>Un zoom choisi à la main : il est tenu tel quel, la feuille ne s'ajuste plus à la place.</summary>
    private void ChooseSheetZoom(double zoom)
    {
        SheetZoom = zoom;
        FollowsFit = FitZoom >= SheetZoom;
    }

    /// <summary>Le mode concentration de la coquille : le bouton de la fiche le commande, et il garde le texte à la largeur de lecture.</summary>
    public IFocusMode? FocusMode
    {
        get => _focusMode;
        init
        {
            _focusMode = value;
            if (value is not null)
            {
                PropertyChangedEventManager.AddHandler(value, OnFocusModeChanged, nameof(IFocusMode.IsFocusMode));
            }
        }
    }

    /// <summary>Le bouton du mode concentration a un sens.</summary>
    public bool CanFocus => _focusMode is not null;

    /// <summary>Le mode concentration est actif.</summary>
    public bool IsFocusMode
    {
        get => _focusMode?.IsFocusMode == true;
        set
        {
            if (_focusMode is { } focus)
            {
                focus.IsFocusMode = value;
            }
        }
    }

    private void OnFocusModeChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(IsFocusMode));
        OnPropertyChanged(nameof(TextWidth));
        OnPropertyChanged(nameof(ZoomedTextWidth));
    }

    /// <summary>
    /// Le ruban d'écriture est réduit : une rangée d'outils, sans le nom des groupes. Le bouton en bas à droite du ruban
    /// le change, et l'ordinateur le retient.
    /// </summary>
    [ObservableProperty]
    public partial bool IsRibbonReduced { get; set; }

    /// <summary>Retient l'affichage du ruban sur ce poste.</summary>
    public Action<bool>? RibbonReducedChanged { get; init; }

    partial void OnIsRibbonReducedChanged(bool value) => RibbonReducedChanged?.Invoke(value);

    /// <summary>La colonne de texte choisie sur ce poste, relue à chaque retour sur la fiche ; sans elle, la colonne « Confortable ».</summary>
    public Func<ReadingColumn>? Column { get; init; }

    /// <summary>La largeur du texte d'une fiche sans mise en page : la colonne choisie, en lecture, en révision et en écriture.</summary>
    public double ReadingMaxWidth => ColumnWidth(Column?.Invoke() ?? ReadingColumn.Comfortable);

    /// <summary>Le raccourci de validation : en écriture, il n'y a rien à valider.</summary>
    public System.Windows.Input.ICommand? ValidateShortcut => IsWriting ? null : Review?.ValidateCommand;

    partial void OnEditorChanging(SheetEditorViewModel? value)
    {
        Editor?.PropertyChanged -= OnEditorPropertyChanged;
        value?.PropertyChanged += OnEditorPropertyChanged;
    }

    partial void OnEditorChanged(SheetEditorViewModel? value)
    {
        if (value is null)
        {
            Assistant?.Leave();
        }
        else
        {
            value.Assistant = Assistant;
        }
        NotifyLayout();
        OnPropertyChanged(nameof(ShowsAssistantSide));
        OnPropertyChanged(nameof(ShowsAssistantDrawer));
        OnPropertyChanged(nameof(ShowsAssistantCompare));
        OnPropertyChanged(nameof(ShowsAssistantPassage));
    }

    partial void OnPageWidthChanged(double value) => Assistant?.IsNarrow = value < AssistantMinimum;

    private void OnEditorPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SheetEditorViewModel.IsMarkdownShown) or nameof(SheetEditorViewModel.Preview))
        {
            NotifyLayout();
        }
    }

    private void NotifyLayout()
    {
        OnPropertyChanged(nameof(Outline));
        OnPropertyChanged(nameof(HasOutline));
        OnPropertyChanged(nameof(ShowsCode));
        OnPropertyChanged(nameof(ShowsPanelToggles));
        OnPropertyChanged(nameof(HasPanels));
        OnPropertyChanged(nameof(TextWidth));
        OnPropertyChanged(nameof(ZoomedTextWidth));
        OnPropertyChanged(nameof(ShowsOutline));
        OnPropertyChanged(nameof(ShowsPassages));
        OnPropertyChanged(nameof(ShowsOutlineOverlay));
        OnPropertyChanged(nameof(ShowsPassagesOverlay));
        OnPropertyChanged(nameof(IsOutlineOn));
        OnPropertyChanged(nameof(IsPassagesOn));
        NotifyBacklinks();
    }

    private void NotifyBacklinks()
    {
        OnPropertyChanged(nameof(HasBacklinks));
        OnPropertyChanged(nameof(ShowsBacklinks));
        OnPropertyChanged(nameof(ShowsBacklinksOverlay));
        OnPropertyChanged(nameof(IsBacklinksOn));
        OnPropertyChanged(nameof(HasPanels));
        OnPropertyChanged(nameof(PanelsMenuName));
        OnPropertyChanged(nameof(IsCompactHeader));
    }

    partial void OnBacklinksChanged(IReadOnlyList<BacklinkEntry> value) => NotifyBacklinks();

    partial void OnBacklinksErrorChanged(string? value) => NotifyBacklinks();

    /// <summary>De retour sur la fiche : ce qui a changé pendant qu'on était ailleurs se relit.</summary>
    public void OnNavigatedTo()
    {
        // La colonne a pu changer dans les Paramètres pendant que la fiche attendait.
        OnPropertyChanged(nameof(TextWidth));
        OnPropertyChanged(nameof(ZoomedTextWidth));
        if (Reading is not null && IsReading)
        {
            _ = CatchUpAsync();
        }
    }

    /// <summary>Le texte se relit s'il a changé (un lien réécrit par un renommage) ; les rétroliens, toujours.</summary>
    private async Task CatchUpAsync()
    {
        var opened = await Task.Run(() => _sheets.Open(SheetId)).ConfigureAwait(true);
        if (opened.Succeeded && opened.Value.Fingerprint != Reading?.Fingerprint)
        {
            await LoadAsync().ConfigureAwait(true);
        }
        else
        {
            await ReadBacklinksAsync().ConfigureAwait(true);
        }
    }

    /// <summary>Cherche les fiches qui mènent ici, hors du fil de l'interface ; la recherche précédente s'arrête.</summary>
    private async Task ReadBacklinksAsync()
    {
        if (IsRevising)
        {
            return;
        }
        var token = NewBacklinksRequest();
        Outcome<IReadOnlyList<Backlink>> outcome;
        try
        {
            outcome = await Task.Run(() => _sheets.Backlinks(SheetId, token), token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        if (!token.IsCancellationRequested)
        {
            BacklinksError = outcome.Succeeded ? null : outcome.Error;
            ShowBacklinks(outcome.Succeeded ? outcome.Value : []);
        }
    }

    /// <summary>Une liste inchangée reste en place : rien à reconstruire, et elle garde l'endroit où on l'a laissée.</summary>
    private void ShowBacklinks(IReadOnlyList<Backlink> found)
    {
        if (found.Count != Backlinks.Count || !found.Zip(Backlinks).All(pair => pair.Second.Shows(pair.First)))
        {
            Backlinks = [.. found.Select(backlink => new BacklinkEntry(backlink))];
        }
    }

    private CancellationToken NewBacklinksRequest()
    {
        _backlinksRequest?.Cancel();
        _backlinksRequest?.Dispose();
        var request = new CancellationTokenSource();
        _backlinksRequest = request;
        return request.Token;
    }

    /// <summary>Ouvre la fiche d'où part un rétrolien.</summary>
    [RelayCommand]
    private void OpenBacklink(BacklinkEntry backlink)
    {
        ArgumentNullException.ThrowIfNull(backlink);
        CloseOverlay();
        _openSheet(backlink.SheetId);
    }

    /// <summary>Une ouverture de l'écriture est en cours : une seconde demande ne fait pas un second éditeur.</summary>
    private bool _startsWriting;

    /// <summary>Passe à l'écriture : le texte du disque, relu maintenant.</summary>
    [RelayCommand]
    private Task StartWritingAsync() => EnterWritingAsync(leavesRevision: false);

    /// <summary>
    /// Passe à l'écriture. Depuis Réviser, d'un seul geste (rangée 42A) : l'éditeur est demandé tout de suite, et la révision
    /// se quitte au même instant ; la vue efface les trous sur la lecture pendant que le ruban descend, et l'éditeur prend
    /// le relais dès qu'il est prêt. Par Ctrl+E, le retour se fera en Réviser.
    /// </summary>
    private async Task EnterWritingAsync(bool leavesRevision)
    {
        if (Editor is not null && _stopping is not null)
        {
            // Le dernier mode demandé gagne (rangée 42D) : l'éditeur n'est pas encore parti, il reste. Lire ou Réviser,
            // demandés juste avant, sont oubliés.
            _keepsWriting = true;
            _readingRequest++;
            _wantedRevising = null;
            OnPropertyChanged(nameof(IsReadOn));
            OnPropertyChanged(nameof(IsReviseOn));
            OnPropertyChanged(nameof(IsWriteOn));
            return;
        }
        // Deux demandes coup sur coup (« Écrire » puis Ctrl+E, ou un clic répété) ne font qu'un éditeur : la seconde
        // attend la première, qui n'a pas encore rendu le sien.
        if (Editor is null && !_startsWriting)
        {
            _startsWriting = true;
            try
            {
                CloseOverlay();
                CancelRebinding();
                var opened = await Task.Run(() => _sheets.Open(SheetId)).ConfigureAwait(true);
                if (!opened.Succeeded)
                {
                    Problem = opened.Error;
                }
                else if (Editor is null)
                {
                    var revised = IsRevising;
                    ModeChanging?.Invoke(this, EventArgs.Empty);
                    Editor = _editor(opened.Value);
                    if (revised)
                    {
                        // La lecture reste à l'écran sous l'image de la fiche à trous, le temps que l'éditeur s'ouvre : ses
                        // trous s'effacent dessous, sur la même mise en page, et l'image s'efface sur elle.
                        _returnsToRevising = !leavesRevision;
                        Holes.IsActive = false;
                        IsRevising = false;
                    }
                }
            }
            finally
            {
                _startsWriting = false;
            }
        }
        if (leavesRevision && IsWriting)
        {
            SetRevising(false);
        }
        OnPropertyChanged(nameof(IsReadOn));
        OnPropertyChanged(nameof(IsWriteOn));
    }

    /// <summary>Le retour à la lecture en cours ; rien s'il n'y en a pas.</summary>
    private Task? _stopping;

    /// <summary>
    /// Revient à la lecture, une fois tout enregistré ; sinon, l'écriture reste, avec ce qui bloque. Une seconde demande
    /// pendant la première (« Lire » puis « Réviser » pendant un enregistrement) attend celle-ci : un seul retour, une seule
    /// relecture.
    /// </summary>
    [RelayCommand]
    private async Task StopWritingAsync()
    {
        if (_stopping is { } running)
        {
            await running.ConfigureAwait(true);
            return;
        }
        var stopping = LeaveWritingAsync();
        _stopping = stopping;
        try
        {
            await stopping.ConfigureAwait(true);
        }
        finally
        {
            _stopping = null;
        }
    }

    /// <summary>
    /// Le retour à la lecture : la vue relève l'endroit de la fiche pendant que l'éditeur est encore là, puis l'éditeur s'en
    /// va, la lecture prenant directement le mode voulu, et la fiche se relit si elle a changé.
    /// </summary>
    private async Task LeaveWritingAsync()
    {
        _keepsWriting = false;
        if (Editor is { } editor && await editor.FinishAsync().ConfigureAwait(true) && ReferenceEquals(Editor, editor) && !_keepsWriting)
        {
            if (LeavingWriting is { } leaving)
            {
                await leaving().ConfigureAwait(true);
            }
            if (_keepsWriting)
            {
                WritingKept?.Invoke(this, EventArgs.Empty);
            }
            else if (ReferenceEquals(Editor, editor))
            {
                // Vers Réviser, la fiche passe d'abord par Lire : l'éditeur s'efface sur la lecture, puis les trous s'y
                // posent, chaque étape en fondu sur une mise en page qui ne change pas.
                var revising = _wantedRevising ?? (IsRevising || _returnsToRevising);
                var throughReading = revising && ModeSettled is not null;
                _returnsToRevising = false;
                if (throughReading || _wantedRevising is not null || revising != IsRevising)
                {
                    Holes.IsActive = revising && !throughReading && _activeRecall();
                    IsRevising = revising && !throughReading;
                }
                Editor = null;
                if (editor.HasChanged)
                {
                    await ReadSheetAsync(rereading: true).ConfigureAwait(true);
                }
                if (throughReading && ModeSettled is { } settled && IsReading)
                {
                    await settled().ConfigureAwait(true);
                    // « Lire » demandé entre-temps : la fiche reste en Lire.
                    if (IsReading && _wantedRevising is not false)
                    {
                        SetRevising(true);
                    }
                }
            }
        }
        OnPropertyChanged(nameof(IsReadOn));
        OnPropertyChanged(nameof(IsWriteOn));
    }

    /// <summary>Ctrl+E : de la lecture à l'écriture, et inversement.</summary>
    [RelayCommand]
    private async Task ToggleWritingAsync()
    {
        if (IsWriting)
        {
            await StopWritingAsync().ConfigureAwait(true);
        }
        else
        {
            await StartWritingAsync().ConfigureAwait(true);
        }
    }

    /// <summary>
    /// La synchronisation a changé cette fiche sur le disque (un autre poste), son texte ou son suivi. En lecture, elle se
    /// relit, sauf pendant une saisie de passage ou une révision, que rien n'interrompt ; en écriture, son texte passe à
    /// l'éditeur, qui le reprend sans changement ici, ou montre le conflit habituel.
    /// </summary>
    /// <returns>Ce qui en a été fait.</returns>
    public async Task<SyncedSheet> OnDiskChangedAsync(DiskChanges changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        if (!changes.Concerns(SheetId) || IsLoading)
        {
            return SyncedSheet.Untouched;
        }
        if (Editor is { } editor)
        {
            if (!changes.ChangesText(SheetId))
            {
                return SyncedSheet.Untouched;
            }
            var opened = await Task.Run(() => _sheets.Open(SheetId)).ConfigureAwait(true);
            if (!opened.Succeeded || !ReferenceEquals(Editor, editor))
            {
                return SyncedSheet.Untouched;
            }
            return await editor.DiskChangedAsync(opened.Value.Body, opened.Value.Fingerprint).ConfigureAwait(true) switch
            {
                true => SyncedSheet.Reloaded,
                false => SyncedSheet.InConflict,
                null => SyncedSheet.Untouched,
            };
        }
        if (IsEditing || IsRevising)
        {
            return SyncedSheet.Untouched;
        }
        if (!changes.Everything && !changes.Tracking.Contains(SheetId, StringComparer.Ordinal))
        {
            // Le texte seul : ce que la vue a déjà lu (une action faite ici, relue depuis) ne se relit pas deux fois.
            var opened = await Task.Run(() => _sheets.Open(SheetId)).ConfigureAwait(true);
            if (!opened.Succeeded || opened.Value.Fingerprint == _readFingerprint)
            {
                return SyncedSheet.Untouched;
            }
        }
        await LoadAsync().ConfigureAwait(true);
        return SyncedSheet.Reloaded;
    }

    /// <summary>
    /// La fiche vient d'être écrite ici, hors de l'écriture (le papier choisi en Lire ou en Réviser, qui va en première
    /// ligne du fichier). En Lire, elle se relit en silence, le texte en place et sans passer en révision : la surveillance
    /// du disque, qui verra ce changement un instant plus tard, n'y trouvera rien de neuf et n'annoncera pas un autre
    /// poste. En Réviser, rien ne se relit sous les trous déjà affichés : l'empreinte seule est retenue, et la fiche se
    /// relit en quittant la révision.
    /// </summary>
    public async Task OnWrittenHereAsync()
    {
        if (Editor is not null || IsLoading || Reading is null)
        {
            return;
        }
        if (IsEditing || IsRevising)
        {
            _rereadsAfterRevising = true;
            var opened = await Task.Run(() => _sheets.Open(SheetId)).ConfigureAwait(true);
            if (opened.Succeeded && _rereadsAfterRevising)
            {
                _readFingerprint = opened.Value.Fingerprint;
            }
            return;
        }
        await RereadQuietlyAsync().ConfigureAwait(true);
    }

    /// <summary>Relit la fiche déjà à l'écran, sans la faire passer en révision si elle est due : on y lisait.</summary>
    private async Task RereadQuietlyAsync()
    {
        _rereadsAfterRevising = false;
        var revisesIfDue = RevisesIfDue;
        RevisesIfDue = false;
        try
        {
            await ReadSheetAsync(rereading: true).ConfigureAwait(true);
        }
        finally
        {
            RevisesIfDue = revisesIfDue;
        }
    }

    /// <summary>Écrite ici pendant une révision : à relire en la quittant.</summary>
    private bool _rereadsAfterRevising;
    /// <summary>L'empreinte du texte lu en dernier ; rien avant la première lecture.</summary>
    private string? _readFingerprint;

    /// <summary>Lit la fiche.</summary>
    [RelayCommand]
    private Task LoadAsync() => ReadSheetAsync(rereading: false);

    /// <summary>
    /// Lit la fiche. Relue au retour de l'écriture, elle est déjà à l'écran : « Ouverture de la fiche… » ne s'affiche pas,
    /// et le texte reste en place pendant la lecture.
    /// </summary>
    private async Task ReadSheetAsync(bool rereading)
    {
        IsLoading = true;
        ShowsOpening = !rereading;
        try
        {
            var (outcome, reading) = await Task.Run(() =>
            {
                var opened = _sheets.Open(SheetId);
                return (opened, opened.Succeeded ? SheetReading.Of(opened.Value, _sheets) : null);
            }).ConfigureAwait(true);
            if (!outcome.Succeeded)
            {
                Error = outcome.Error;
                return;
            }
            _readFingerprint = outcome.Value.Fingerprint;
            _rereadsAfterRevising = false;
            Reading = reading;
            await ReadAbbreviationsAsync().ConfigureAwait(true);
            FollowPage(reading!);
            await ReadDefinitionsAsync().ConfigureAwait(true);
            ShowPassages();
            await SavePlacementsAsync().ConfigureAwait(true);
            Review = _reviewBar(ItemKind.Sheet, SheetId, outcome.Value.Review);
            if (RevisesIfDue && !IsRevising && IsDue(outcome.Value.Review))
            {
                SetRevising(true);
            }
        }
        finally
        {
            ShowsOpening = false;
            IsLoading = false;
        }
        try
        {
            await ReadBacklinksAsync().ConfigureAwait(true);
        }
        finally
        {
            IsSettling = false;
        }
    }

    /// <summary>Surligne une position du texte, sans commentaire.</summary>
    [RelayCommand]
    private async Task HighlightAsync(TextPosition position) => await CreatePassageAsync(position, null).ConfigureAwait(true);

    /// <summary>
    /// Attend que la saisie qui s'enregistre encore, refermée au clic sur « Enregistrer », ait fini ; vrai s'il a fallu
    /// l'attendre. Refusée, elle se rouvre avec son texte : elle garde la place (<see cref="IsInputTaken"/>), et une autre
    /// par-dessus le perdrait.
    /// </summary>
    private async Task<bool> WaitForSavedInputAsync()
    {
        var waited = false;
        while ((AnswerEditorCommand.ExecutionTask is { IsCompleted: false } answering ? answering : _savingEditor) is { IsCompleted: false } saving)
        {
            await saving.ConfigureAwait(true);
            waited = true;
        }
        return waited;
    }

    /// <summary>
    /// Après l'attente, la place est prise : par la saisie refusée, par une autre demandée en même temps, ou parce qu'on est
    /// passé à l'écriture ou à la révision. Se lit juste avant d'ouvrir, dans le même geste.
    /// </summary>
    private bool IsInputTaken => IsEditing || IsRevising || Editor is not null;

    /// <summary>Demande le commentaire d'un nouveau passage.</summary>
    [RelayCommand]
    private async Task StartAnnotatingAsync(TextPosition position)
    {
        if (await WaitForSavedInputAsync().ConfigureAwait(true) && IsInputTaken)
        {
            return;
        }
        _editedPosition = position;
        _editedId = null;
        EditsDefinition = false;
        EditorComment = string.Empty;
        OpenEditor();
    }

    /// <summary>Demande l'explication d'une nouvelle définition ; la sélection propose le terme.</summary>
    [RelayCommand]
    private async Task StartDefiningAsync(TextPosition position)
    {
        if (await WaitForSavedInputAsync().ConfigureAwait(true) && IsInputTaken)
        {
            return;
        }
        _editedPosition = position;
        _editedId = null;
        EditsDefinition = true;
        var term = string.Join(' ', Reading!.Map.Text[position.Start..position.End].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        EditorTerm = term.Length > TermMaximum ? term[..TermMaximum] : term;
        EditorExplanation = string.Empty;
        OpenEditor();
    }

    /// <summary>Demande le nouveau commentaire d'un passage, ou la nouvelle définition.</summary>
    [RelayCommand]
    private async Task StartEditingAsync(PassageEntry passage)
    {
        if (await WaitForSavedInputAsync().ConfigureAwait(true) && IsInputTaken)
        {
            return;
        }
        // Enregistrée pendant l'attente, l'annotation n'a plus le texte du menu où elle a été choisie.
        var annotation = Passages.FirstOrDefault(entry => entry.Annotation.Id == passage.Annotation.Id)?.Annotation ?? passage.Annotation;
        _editedPosition = null;
        _editedId = annotation.Id;
        EditsDefinition = passage.IsDefinition;
        EditorComment = annotation.Comment ?? string.Empty;
        EditorTerm = annotation.Definition?.Term ?? string.Empty;
        EditorExplanation = annotation.Definition?.Explanation ?? string.Empty;
        OpenEditor();
    }

    /// <summary>Enregistre la saisie ; une définition incomplète la laisse ouverte.</summary>
    [RelayCommand]
    private async Task AnswerEditorAsync(bool confirmed)
    {
        IsEditing = false;
        if (confirmed && !await SaveEditorAsync(again: false).ConfigureAwait(true))
        {
            IsEditing = true;
        }
    }

    /// <summary>Ce qui est écrit dans la saisie.</summary>
    private (string Comment, string Term, string Explanation) WrittenInEditor => (EditorComment, EditorTerm, EditorExplanation);

    /// <summary>
    /// Enregistre ce qui est écrit dans la saisie, ce qui s'y ajoute entre-temps compris ; faux si ce n'est pas possible :
    /// <see cref="EditorProblem"/> dit pourquoi. Un seul enregistrement à la fois, que tous ceux qui le demandent attendent :
    /// deux créeraient deux passages.
    /// </summary>
    /// <param name="again">Un essai de plus, la saisie restant ouverte : le refus déjà affiché n'a pas à clignoter.</param>
    private async Task<bool> SaveEditorAsync(bool again)
    {
        for (var saves = 0; saves < EditorSaves; saves++)
        {
            var saving = _savingEditor ??= WriteEditorAsync(again);
            try
            {
                if (!await saving.ConfigureAwait(true))
                {
                    return false;
                }
            }
            finally
            {
                if (ReferenceEquals(_savingEditor, saving))
                {
                    _savingEditor = null;
                }
            }
            if (WrittenInEditor == _editorOpened)
            {
                return true;
            }
        }
        return false;
    }

    private async Task<bool> WriteEditorAsync(bool again)
    {
        _editorRefusal = null;
        var (written, defines) = (WrittenInEditor, EditsDefinition);
        if (IsEditorIncomplete)
        {
            EditorProblem = ReadingText.DefinitionIncomplete;
            return false;
        }
        var definition = new Definition(written.Term.Trim(), written.Explanation.Trim());
        var comment = written.Comment.Trim() is { Length: > 0 } text ? text : null;
        var edited = _editedId;
        Refusal? refusal = null;
        if (edited is not null)
        {
            refusal = Refusal.Of(await RunAsync(() => defines ? _annotations.ModifyDefinition(edited, definition) : _annotations.ModifyComment(edited, comment), ReadingText.Saved, again).ConfigureAwait(true));
        }
        else if (_editedPosition is { } position)
        {
            var created = await (defines ? CreateDefinitionAsync(position, definition, again) : CreatePassageAsync(position, comment, again)).ConfigureAwait(true);
            refusal = Refusal.Of(created);
            edited = created.Succeeded ? created.Value : null;
        }
        _editorRefusal = refusal;
        if (refusal is { } refused)
        {
            EditorProblem = refused.Error;
            return false;
        }
        // Enregistrée : ce qui s'y écrirait encore changerait ce passage, au lieu d'en créer un autre.
        (_editedId, _editedPosition, _editorOpened) = (edited, null, written);
        return true;
    }

    /// <summary>La saisie est une définition à qui il manque le terme ou l'explication.</summary>
    private bool IsEditorIncomplete => EditsDefinition && (EditorTerm.Trim().Length == 0 || EditorExplanation.Trim().Length == 0);

    /// <summary>
    /// Avant de partir, la saisie ouverte s'enregistre, et ne se referme qu'ensuite : redemandée à chaque essai, elle n'a pas à
    /// se refermer pour se rouvrir. Une saisie où rien n'a été écrit se referme seule. Faux si elle reste ouverte, avec ce qui
    /// bloque.
    /// </summary>
    private async Task<bool> LeaveEditorAsync()
    {
        if (IsEditing && (WrittenInEditor == _editorOpened || await SaveEditorAsync(again: true).ConfigureAwait(true)))
        {
            IsEditing = false;
        }
        return !IsEditing;
    }

    /// <summary>Demande confirmation avant de mettre une annotation à la corbeille.</summary>
    [RelayCommand]
    private void RequestDelete(PassageEntry passage) => Deleting = passage;

    /// <summary>Met l'annotation à la corbeille, si c'est confirmé.</summary>
    [RelayCommand]
    private async Task AnswerDeleteAsync(bool confirmed)
    {
        var passage = Deleting;
        Deleting = null;
        if (confirmed && passage is not null)
        {
            await RunAsync(() => _annotations.Trash(passage.Annotation.Id), ReadingText.Deleted).ConfigureAwait(true);
        }
    }

    /// <summary>Remet un passage de la corbeille.</summary>
    [RelayCommand]
    private async Task RestorePassageAsync(TrashedPassage passage) =>
        await RunAsync(() => _annotations.Restore(passage.Id), ReadingText.Restored).ConfigureAwait(true);

    /// <summary>Le passage que l'on rattache : il attend une nouvelle sélection dans le texte.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRebinding), nameof(RebindingPrompt))]
    public partial PassageEntry? Rebinding { get; private set; }

    /// <summary>La nouvelle place choisie, en attente de confirmation.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsConfirmingRebinding), nameof(RebindingMessage))]
    public partial Anchor? RebindingTarget { get; private set; }

    /// <summary>Un passage attend sa nouvelle place.</summary>
    public bool IsRebinding => Rebinding is not null;

    /// <summary>Ce qu'il faut faire pour le rattacher.</summary>
    public string RebindingPrompt => Rebinding is { } passage ? ReadingText.RebindPrompt(passage.Title) : string.Empty;

    /// <summary>La nouvelle place attend d'être confirmée.</summary>
    public bool IsConfirmingRebinding => RebindingTarget is not null;

    /// <summary>La question posée pour la confirmer.</summary>
    public string RebindingMessage => RebindingTarget is { } target ? ReadingText.RebindMessage(target.Exact) : string.Empty;

    /// <summary>Attend dans le texte la nouvelle place d'un passage.</summary>
    [RelayCommand]
    private void StartRebinding(PassageEntry passage)
    {
        CloseOverlay();
        Rebinding = passage;
    }

    /// <summary>Échap : referme ce qui est ouvert par-dessus, et renonce à changer la place d'un passage.</summary>
    [RelayCommand]
    private void Escape()
    {
        LinkPreview.Hide();
        CloseOverlay();
        CancelRebinding();
    }

    /// <summary>Renonce à changer la place du passage.</summary>
    [RelayCommand]
    private void CancelRebinding()
    {
        Rebinding = null;
        RebindingTarget = null;
    }

    /// <summary>Propose cette position comme nouvelle place du passage.</summary>
    [RelayCommand]
    private void RebindAt(TextPosition position)
    {
        if (Rebinding is not null && Reading is not null)
        {
            RebindingTarget = Reading.AnchorAt(position);
        }
    }

    /// <summary>Rappelle qu'il faut d'abord sélectionner la nouvelle place.</summary>
    internal void AskForRebindingSelection() => Notice = ReadingText.RebindNoSelection;

    /// <summary>Répond à la confirmation : sa progression reste, ou elle repart de J0. Rien : on peut encore choisir.</summary>
    [RelayCommand]
    private async Task AnswerRebindingAsync(bool? restart)
    {
        var (passage, target) = (Rebinding, RebindingTarget);
        RebindingTarget = null;
        if (restart is not { } again || passage is null || target is null)
        {
            return;
        }
        Rebinding = null;
        await RunAsync(() => _annotations.ModifyPassage(passage.Annotation.Id, target, again), again ? ReadingText.RebindRestarted : ReadingText.RebindKept).ConfigureAwait(true);
    }

    /// <summary>Accepte la position proposée pour un passage dont le texte a changé.</summary>
    [RelayCommand]
    private async Task ConfirmPositionAsync(PassageEntry passage)
    {
        var anchor = Reading!.AnchorAt(passage.Position!.Value);
        await RunAsync(
            () => anchor.Exact == passage.Annotation.Anchor.Exact
                ? _annotations.Reanchor(passage.Annotation.Id, anchor, AnchorState.Anchored)
                : _annotations.ModifyPassage(passage.Annotation.Id, anchor, restart: false),
            ReadingText.PositionConfirmed).ConfigureAwait(true);
    }

    /// <summary>Refuse la position proposée : le passage reste, sans place dans le texte.</summary>
    [RelayCommand]
    private async Task KeepWithoutPositionAsync(PassageEntry passage) =>
        await RunAsync(() => _annotations.Reanchor(passage.Annotation.Id, passage.Annotation.Anchor, AnchorState.NotFound), ReadingText.Saved).ConfigureAwait(true);

    /// <summary>Fait ressortir une annotation, dans le texte et dans le panneau.</summary>
    [RelayCommand]
    private void Activate(string? id)
    {
        ActivePassage = id;
        foreach (var passage in Passages)
        {
            passage.IsActive = passage.Annotation.Id == id;
        }
    }

    /// <summary>Referme le volet ouvert par-dessus le texte.</summary>
    [RelayCommand]
    private void CloseOverlay()
    {
        OutlineOverlaid = false;
        PassagesOverlaid = false;
        BacklinksOverlaid = false;
    }

    /// <summary>Suit un lien de la fiche : vers le navigateur du système, ou vers une autre fiche.</summary>
    [RelayCommand]
    private async Task OpenLinkAsync(LinkTarget? target)
    {
        Problem = null;
        switch (target)
        {
            case ExternalLink external when !_links.Open(external.Address):
                Problem = ReadingText.CannotOpenAddress;
                break;
            case SheetLink sheet:
                // Le coffre peut être occupé (les liens entrants se lisent à l'ouverture) : le clic ne gèle pas l'interface.
                var found = await Task.Run(() => _sheets.IdAt(sheet.Path)).ConfigureAwait(true);
                if (found is { Succeeded: true, Value: { } id })
                {
                    _openSheet(id);
                }
                else
                {
                    Problem = ReadingText.MissingLinkedSheet;
                }
                break;
        }
    }

    /// <summary>
    /// Avant que le coffre se verrouille, ce qui s'écrit s'enregistre, comme avec « Enregistrer » ou « Insérer » : le
    /// commentaire ou la définition de la saisie ouverte, le dessin, la formule ou le lien en cours, puis le texte. Une saisie
    /// où rien n'a été écrit se referme sans rien créer ; la réponse tapée pour une extension ne se garde pas. Faux si quelque
    /// chose n'a pas pu être enregistré : tout reste alors ouvert, avec ce qui bloque.
    /// </summary>
    public async Task<bool> LeaveAsync()
    {
        if (AnswerEditorCommand.ExecutionTask is { IsCompleted: false } answering)
        {
            // « Enregistrer » vient d'être cliqué : la saisie se rouvrira si c'est refusé.
            await answering.ConfigureAwait(true);
        }
        var finished = await LeaveEditorAsync().ConfigureAwait(true);
        if (Editor is { } editor)
        {
            InsertWhatIsComposed(editor);
            finished &= await editor.FinishAsync().ConfigureAwait(true);
        }
        if (finished && Guided.IsActive)
        {
            Guided.Abandon();
        }
        return finished;
    }

    /// <summary>Ce qui reste à enregistrer ici : la saisie ouverte d'un commentaire ou d'une définition, et le texte de la fiche.</summary>
    public IReadOnlyList<Unsaved> Unsaved
    {
        get
        {
            var title = Reading?.Title ?? string.Empty;
            var left = new List<Unsaved>();
            if (IsEditing && WrittenInEditor != _editorOpened)
            {
                var (kind, name) = EditsDefinition ? (UnsavedKind.Definition, EditorTerm.Trim() is { Length: > 0 } term ? term : title) : (UnsavedKind.Comment, title);
                left.Add(_editorRefusal is { } refusal ? UnsavedCauses.Because(kind, name, refusal) : new Unsaved(kind, name, IsEditorIncomplete ? UnsavedCause.Incomplete : UnsavedCause.Refused));
            }
            if (Editor?.Remaining(UnsavedKind.Sheet, title) is { } text)
            {
                left.Add(text);
            }
            return left;
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Le texte d'une fiche modifiée hors de kyfRev va dans son historique, comme celui qui était gardé à part : l'utilisateur
    /// part sans lui, il ne doit pas revenir au lancement suivant. Rien d'autre ne se garde d'ici.
    /// </remarks>
    public async Task<Unsaved?> LetGoAsync(Unsaved item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item is not { Kind: UnsavedKind.Sheet, Cause: not UnsavedCause.Silent } || Editor is not { } editor)
        {
            return null;
        }
        return await editor.SetMineAsideAsync().ConfigureAwait(true) is { } refused ? UnsavedCauses.Because(UnsavedKind.Sheet, item.Name, refused) : null;
    }

    /// <summary>Le clavier est redemandé dans la saisie ouverte.</summary>
    internal event EventHandler? InputFocusAsked;

    /// <inheritdoc/>
    public void ReturnTo(Unsaved item)
    {
        if (IsEditing)
        {
            InputFocusAsked?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            Editor?.FocusText();
        }
    }

    /// <summary>La fenêtre « Imprimer » ; sans elle, la fiche ne s'imprime pas d'ici.</summary>
    public PrintViewModel? Print { get; init; }

    /// <summary>La fiche peut s'imprimer d'ici : elle est lue, et la fenêtre existe.</summary>
    public bool CanPrint => Print is not null && Reading is not null;

    /// <summary>
    /// Imprimer la fiche (Ctrl+P) : ce qui vient d'être écrit est d'abord enregistré, puis la fiche est relue telle qu'elle
    /// est dans le coffre, et la fenêtre s'ouvre sur sa mise en page. Pas enregistré, elle ne s'ouvre pas, et le bandeau au-dessus du
    /// texte dit pourquoi : la feuille n'aurait pas les derniers mots.
    /// </summary>
    [RelayCommand]
    private async Task RequestPrintAsync()
    {
        if (Print is not { } print || Reading is null)
        {
            return;
        }
        if (Editor is { } editor && IsWriting && !await editor.FinishAsync().ConfigureAwait(true))
        {
            editor.TellWhyUnfinished();
            return;
        }
        var reading = await Task.Run(() => _sheets.Open(SheetId) is { Succeeded: true } opened ? SheetReading.Of(opened.Value, _sheets) : null).ConfigureAwait(true);
        if (reading is null)
        {
            return;
        }
        print.Printed = ShowDone;
        print.Open(reading, PageSetup?.Layout);
    }

    /// <summary>Partager la fiche : ce qui vient d'être écrit part aussi. Un enregistrement refusé se voit dans l'écriture.</summary>
    [RelayCommand]
    private async Task RequestShareAsync()
    {
        if (Sharing is { } sharing && Reading is { } reading)
        {
            if (Editor is { } editor)
            {
                await editor.FinishAsync().ConfigureAwait(true);
            }
            sharing.RequestShare(SheetId, reading.Title);
        }
    }

    /// <summary>Enregistrer la fiche comme modèle : ce qui en est dit s'affiche au-dessus du texte.</summary>
    [RelayCommand]
    private void RequestSaveAsTemplate()
    {
        if (Reading is { } reading)
        {
            Sharing?.RequestSaveAsTemplate(SheetId, reading.Title, ShowDone);
        }
    }

    /// <summary>Le message se montre à nouveau, même identique à un message refermé entre-temps.</summary>
    internal void ShowDone(string message)
    {
        Done = null;
        Done = message;
    }

    /// <summary>Ce qui n'a pas pu se faire se dit au-dessus du texte.</summary>
    internal void ShowProblem(string message) => Problem = message;

    /// <summary>Écrit dans le texte le dessin, la formule ou le lien composé dans une saisie encore ouverte, s'il y a quelque chose.</summary>
    private static void InsertWhatIsComposed(SheetEditorViewModel editor)
    {
        if (editor.DiagramEditor?.Source() is not null)
        {
            editor.AnswerDiagramEditorCommand.Execute(true);
        }
        if (editor.IsFormulaOpen && editor.FormulaTex.Trim().Length > 0)
        {
            editor.AnswerFormulaCommand.Execute(true);
        }
        if (editor.IsLinkOpen && editor.LinkAddress.Trim().Length > 0)
        {
            editor.AnswerLinkCommand.Execute(true);
        }
    }

    /// <summary>
    /// Revient à la vue d'où la fiche a été ouverte. Ce qui s'écrit est d'abord enregistré, par le départ de la page
    /// (<see cref="Shell.LeavingFlow.Leave"/>), qui dit ce qui en empêche : l'attendre ici le ferait deux fois.
    /// </summary>
    [RelayCommand]
    private void Back() => _back();

    private void OpenEditor()
    {
        _editorOpened = WrittenInEditor;
        _editorRefusal = null;
        EditorProblem = null;
        IsEditing = true;
    }

    private Task<Outcome<string>> CreatePassageAsync(TextPosition position, string? comment, bool again = false)
    {
        var anchor = Reading!.AnchorAt(position);
        return RunAsync(() => _annotations.Create(SheetId, anchor, comment), ReadingText.PassageCreated, again);
    }

    private Task<Outcome<string>> CreateDefinitionAsync(TextPosition position, Definition definition, bool again)
    {
        var anchor = Reading!.AnchorAt(position);
        return RunAsync(() => _annotations.CreateDefinition(SheetId, anchor, definition), ReadingText.DefinitionCreated, again);
    }

    /// <summary>
    /// Fait une action sur une annotation, puis relit les passages ; une annotation créée ressort. Rend l'issue de l'action : son
    /// refus est aussi affiché.
    /// </summary>
    /// <param name="action">L'action ; elle rend l'identifiant de l'annotation, si elle la crée.</param>
    /// <param name="notice">Ce qui est dit une fois faite.</param>
    /// <param name="again">Un essai de plus : le refus du précédent reste affiché tant que celui-ci n'a pas réussi.</param>
    private async Task<Outcome<T>> RunAsync<T>(Func<Outcome<T>> action, string notice, bool again = false)
    {
        if (!again)
        {
            Problem = null;
        }
        var outcome = await Task.Run(action).ConfigureAwait(true);
        if (!outcome.Succeeded)
        {
            Problem = outcome.Error;
            return outcome;
        }
        if (again)
        {
            Problem = null;
        }
        await RefreshAsync().ConfigureAwait(true);
        if (outcome.Value is string created)
        {
            Activate(created);
        }
        Notice = notice;
        return outcome;
    }

    /// <summary>Relit les définitions du coffre, si leurs mots se marquent ; un échec n'en marque aucun.</summary>
    private async Task ReadDefinitionsAsync()
    {
        if (MarksDefinedWords)
        {
            var outcome = await Task.Run(_annotations.Definitions).ConfigureAwait(true);
            _definitions = outcome.Succeeded ? outcome.Value : [];
        }
    }

    /// <summary>Marque les mots définis, sauf en révision.</summary>
    private void ShowWords() => Words = IsRevising || Reading is null ? [] : Reading.WordsOf(_definitions, SheetId);

    partial void OnIsRevisingChanged(bool value)
    {
        ShowWords();
        NotifyBacklinks();
        // Retour à la lecture, seul mode où le panneau se montre : il se relit, comme dans la 0.x.
        if (!value && Reading is not null)
        {
            _ = _rereadsAfterRevising && Editor is null ? RereadQuietlyAsync() : ReadBacklinksAsync();
        }
    }

    /// <summary>Montre où est défini un mot marqué : ici, la définition ressort ; ailleurs, sa fiche s'ouvre sur elle.</summary>
    [RelayCommand]
    private void OpenWordDefinition(DefinedWordMark word)
    {
        ArgumentNullException.ThrowIfNull(word);
        if (word.SheetId == SheetId)
        {
            Activate(word.DefinitionId);
        }
        else
        {
            OpenPassage?.Invoke(word.SheetId, word.DefinitionId);
        }
    }

    /// <summary>Le terme d'une définition ne se marque plus que là où il est défini ; l'onglet Définitions le remet.</summary>
    [RelayCommand]
    private async Task StopMarkingWordAsync(DefinedWordMark word)
    {
        ArgumentNullException.ThrowIfNull(word);
        await RunAsync(() => _annotations.MarkEverywhere(word.DefinitionId, everywhere: false), ReadingText.WordNoLongerMarked(word.Term)).ConfigureAwait(true);
    }

    /// <summary>Relit les passages après une modification, sans refaire le document.</summary>
    private async Task RefreshAsync()
    {
        var opened = await Task.Run(() => _sheets.Open(SheetId)).ConfigureAwait(true);
        if (!opened.Succeeded)
        {
            Problem = opened.Error;
            return;
        }
        if (opened.Value.Fingerprint != Reading!.Fingerprint)
        {
            await LoadAsync().ConfigureAwait(true);
            return;
        }
        Reading.Update(opened.Value.Annotations);
        await ReadDefinitionsAsync().ConfigureAwait(true);
        ShowPassages();
        await SavePlacementsAsync().ConfigureAwait(true);
        if (Review is { } review)
        {
            await review.RefreshPassagesAsync().ConfigureAwait(true);
        }
    }

    private void ShowPassages()
    {
        Highlights = Reading!.Highlights;
        ShowWords();
        Activate(Reading.Passages.Any(passage => passage.Annotation.Id == ActivePassage) ? ActivePassage : null);
        OnPropertyChanged(nameof(Passages));
        OnPropertyChanged(nameof(TrashedPassages));
        OnPropertyChanged(nameof(HasTrashedPassages));
        OnPropertyChanged(nameof(TrashLabel));
        OnPropertyChanged(nameof(HasPassages));
        OnPropertyChanged(nameof(HasPanels));
        OnPropertyChanged(nameof(PassagesLabel));
        OnPropertyChanged(nameof(PanelsMenuName));
        OnPropertyChanged(nameof(ShowsPassages));
        OnPropertyChanged(nameof(IsPassagesOn));
        OnPropertyChanged(nameof(HasOutline));
        OnPropertyChanged(nameof(ShowsOutline));
        OnPropertyChanged(nameof(IsOutlineOn));
    }

    /// <summary>Enregistre les ancrages qui ont changé : une nouvelle place du même texte, ou un nouvel état.</summary>
    private async Task SavePlacementsAsync()
    {
        var changes = Reading!.PlacementChanges().ToList();
        if (changes.Count == 0)
        {
            return;
        }
        var problem = await Task.Run(() => changes
            .Select(change => _annotations.Reanchor(change.Id, change.Anchor, change.State))
            .FirstOrDefault(outcome => !outcome.Succeeded)?.Error).ConfigureAwait(true);
        if (problem is not null)
        {
            Problem = problem;
        }
    }
}
