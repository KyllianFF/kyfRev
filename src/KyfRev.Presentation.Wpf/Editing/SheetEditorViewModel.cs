using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Application.UseCases;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Schemas;
using KyfRev.Presentation.Wpf.Shell;
using KyfRev.Rendering;

namespace KyfRev.Presentation.Wpf.Editing;

/// <summary>Où en est l'enregistrement.</summary>
public enum SaveState
{
    /// <summary>Tout est enregistré.</summary>
    Saved,

    /// <summary>Une frappe attend d'être enregistrée.</summary>
    Modified,

    /// <summary>L'enregistrement est en cours.</summary>
    Saving,

    /// <summary>La fiche a changé sur le disque : rien n'est écrit tant que ce n'est pas tranché.</summary>
    Conflict,

    /// <summary>L'enregistrement a échoué.</summary>
    Failed,
}

/// <summary>La taille d'un tableau à insérer.</summary>
/// <param name="Rows">Ses lignes, en-tête compris.</param>
/// <param name="Columns">Ses colonnes.</param>
public sealed record TableSize(int Rows, int Columns);

/// <summary>Ce dont l'écriture a besoin autour d'elle.</summary>
/// <param name="Spelling">Le correcteur d'orthographe.</param>
/// <param name="WebDataFolder">Le dossier des données de WebView2.</param>
/// <param name="StartsInMarkdown">Ouvrir sur le code, et non sur le texte mis en forme.</param>
/// <param name="Schemas">Le module Schémas réseau ; rien s'il n'y en a pas.</param>
public sealed record EditorEnvironment(ISpelling Spelling, string WebDataFolder, bool StartsInMarkdown = false, Func<INetworkSchemas?>? Schemas = null)
{
    /// <summary>
    /// La clé de ressource du dossier de données du moteur web : une vue qui prépare l'éditeur d'avance l'y trouve, avant
    /// qu'une fiche ne soit ouverte à l'écriture.
    /// </summary>
    public const string WebDataFolderKey = "KyfRev.Editor.WebDataFolder";

    /// <summary>Ce qui note un incident du moteur web dans le journal de diagnostic : sa raison, jamais le texte de la fiche.</summary>
    public Action<string>? Report { get; init; }
}

/// <summary>Ce que le ruban affiche de l'endroit du curseur.</summary>
/// <param name="Bold">Gras.</param>
/// <param name="Italic">Italique.</param>
/// <param name="Underline">Souligné.</param>
/// <param name="Strike">Barré.</param>
/// <param name="Superscript">Exposant.</param>
/// <param name="Subscript">Indice.</param>
/// <param name="Heading">Le niveau de titre ; 0 pour du texte.</param>
/// <param name="List">La liste où il se trouve.</param>
/// <param name="CanUndo">Un geste peut être annulé.</param>
/// <param name="CanRedo">Un geste annulé peut être rétabli.</param>
/// <param name="Color">La couleur du texte, écrite <c>#rrggbb</c> ; rien : celle du thème.</param>
/// <param name="Size">La taille du texte, écrite <c>1.25em</c> ; rien : la taille normale.</param>
/// <param name="Align">L'alignement.</param>
/// <param name="Table">Le tableau où est le curseur, dans le texte mis en forme ; rien ailleurs.</param>
/// <param name="Code">Du code dans le texte.</param>
/// <param name="Quote">Une citation.</param>
/// <param name="Image">L'image choisie, dans le texte mis en forme ; rien si la sélection n'en est pas une.</param>
/// <param name="Network">Le schéma réseau choisi, ou celui où est le curseur, dans le texte mis en forme ; rien ailleurs.</param>
/// <param name="InOrder">
/// La liste numérotée du curseur se révise élément par élément, dans l'ordre (rangée 33C) ; rien hors d'une liste
/// numérotée qui peut l'être.
/// </param>
/// <param name="Exercise">L'exercice choisi, dans le texte mis en forme (rangée 38A) ; rien si la sélection n'en est pas un.</param>
public sealed record EditorTools(bool Bold, bool Italic, bool Underline, bool Strike, bool Superscript, bool Subscript, int Heading, ListKind? List, bool CanUndo, bool CanRedo, string? Color = null, string? Size = null, TextAlign Align = TextAlign.Left, TableState? Table = null, bool Code = false, bool Quote = false, ImageState? Image = null, NetworkState? Network = null, bool? InOrder = null, ExerciseState? Exercise = null);

/// <summary>L'image choisie dans le texte mis en forme : ses réglages, écrits dans son titre Markdown.</summary>
/// <param name="Position">Où elle se trouve.</param>
/// <param name="Address">L'adresse d'où la page la lit : c'est par elle qu'on retrouve son fichier.</param>
/// <param name="Title">Son titre Markdown ; rien si elle n'en a pas.</param>
/// <param name="Alt">Sa description.</param>
/// <param name="Editable">Faux si son titre est une légende écrite à la main : il ne peut pas porter de réglages.</param>
/// <param name="Width">Sa largeur, en pourcentage de celle du texte ; rien : sa taille d'origine.</param>
/// <param name="Align">Sa place : <c>fil</c>, <c>gauche</c>, <c>centre</c> ou <c>droite</c>.</param>
/// <param name="Crop">Son cadre, « x,y,largeur,hauteur » en pourcentages ; rien : l'image entière.</param>
/// <param name="Masks">Le nombre de ses zones masquées en révision.</param>
/// <param name="ShownWidth">Sa largeur à l'écran, en pixels de la fiche.</param>
/// <param name="ShownHeight">Sa hauteur à l'écran, en pixels de la fiche.</param>
/// <param name="Room">La largeur du texte autour d'elle, en pixels de la fiche : celle qu'elle peut prendre au plus.</param>
/// <param name="Cropping">Elle est en train d'être rognée, à sa place dans la fiche (rangée 36A).</param>
/// <param name="Ratio">Les proportions imposées au cadre pendant le rognage : <c>libre</c>, <c>carre</c>, <c>4:3</c>, <c>16:9</c> ou <c>origine</c>.</param>
public sealed record ImageState(int Position, string Address, string? Title, string Alt, bool Editable, int? Width, string Align, string? Crop, int Masks, double ShownWidth = 0, double ShownHeight = 0, double Room = 0, bool Cropping = false, string Ratio = "libre")
{
    /// <summary>Un centimètre, en pixels de la fiche : 96 par pouce.</summary>
    public const double PixelsPerCentimetre = 96 / 2.54;

    /// <summary>« 13,9 cm » : sa largeur.</summary>
    public string WidthCm => Centimetres(ShownWidth);

    /// <summary>« 24,7 cm » : sa hauteur.</summary>
    public string HeightCm => Centimetres(ShownHeight);

    /// <summary>Dans le fil du texte.</summary>
    public bool IsInline => Align == "fil";

    /// <summary>Seule sur sa ligne, à gauche.</summary>
    public bool IsLeft => Align == "gauche";

    /// <summary>Seule sur sa ligne, au centre.</summary>
    public bool IsCenter => Align == "centre";

    /// <summary>Seule sur sa ligne, à droite.</summary>
    public bool IsRight => Align == "droite";

    private static string Centimetres(double pixels) =>
        string.Create(CultureInfo.GetCultureInfo("fr-FR"), $"{pixels / PixelsPerCentimetre:0.0} cm");

    /// <summary>
    /// La largeur, en pourcentage de celle du texte, qui donne à l'image cette largeur ou cette hauteur écrite en
    /// centimètres (« 13,9 », « 13.9 cm ») ; rien si le texte ne se lit pas ou si la taille de l'image n'est pas connue.
    /// </summary>
    public int? PercentFor(string? centimetres, bool height)
    {
        var text = (centimetres ?? string.Empty).Replace("cm", string.Empty, StringComparison.OrdinalIgnoreCase).Trim().Replace(',', '.');
        if (!double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var wanted) || wanted <= 0 || Room <= 0 || ShownWidth <= 0 || ShownHeight <= 0)
        {
            return null;
        }
        var pixels = wanted * PixelsPerCentimetre * (height ? ShownWidth / ShownHeight : 1);
        return Math.Clamp((int)Math.Round(pixels / Room * 100), KyfRev.Rendering.ImageLooks.MinimumWidth, KyfRev.Rendering.ImageLooks.MaximumWidth);
    }

    /// <summary>« 60 % », ou « Origine » à sa taille d'origine.</summary>
    public string WidthLabel => Width is { } width ? string.Create(CultureInfo.GetCultureInfo("fr-FR"), $"{width} %") : EditingText.ImageNatural;

    /// <summary>Elle est rognée.</summary>
    public bool IsCropped => Crop is not null;

    /// <summary>Elle est à sa taille d'origine.</summary>
    public bool IsNatural => Width is null;

    /// <summary>« 2 zones masquées », ou rien.</summary>
    public string MasksLabel => Masks switch
    {
        0 => string.Empty,
        1 => EditingText.ImageOneMask,
        _ => string.Create(CultureInfo.InvariantCulture, $"{Masks} {EditingText.ImageManyMasks}"),
    };
}

/// <summary>Le tableau où est le curseur : son apparence, écrite comme dans la fiche, et sa colonne.</summary>
/// <param name="Header">L'en-tête : <c>ligne</c>, <c>colonne</c>, <c>ligne,colonne</c> ou <c>aucune</c>.</param>
/// <param name="Total">La dernière ligne ressort.</param>
/// <param name="Bands">Les bandes : <c>aucune</c>, <c>lignes</c> ou <c>colonnes</c>.</param>
/// <param name="Lines">Les traits : <c>tous</c>, <c>horizontaux</c>, <c>verticaux</c>, <c>contour</c>, <c>entete</c> ou <c>aucun</c>.</param>
/// <param name="Theme">Le thème : <c>sobre</c>, <c>foret</c>, <c>ambre</c>, <c>ardoise</c>, <c>prune</c> ou <c>encre</c>.</param>
/// <param name="Hidden">La colonne cachée en révision, à partir de 1 ; rien si aucune.</param>
/// <param name="Width">La largeur : <c>ajustee</c> ou <c>page</c>.</param>
/// <param name="Column">La colonne du curseur, à partir de 1.</param>
/// <param name="ColumnAlign">Son alignement : <c>center</c>, <c>right</c>, ou rien à gauche.</param>
/// <param name="Sortable">Ses lignes se trient : aucune case fusionnée.</param>
public sealed record TableState(string Header, bool Total, string Bands, string Lines, string Theme, int? Hidden, string Width, int Column, string? ColumnAlign, bool Sortable)
{
    /// <summary>La première ligne est l'en-tête.</summary>
    public bool HeaderRow => Header is "ligne" or "ligne,colonne";

    /// <summary>La première colonne est un en-tête.</summary>
    public bool HeaderColumn => Header is "colonne" or "ligne,colonne";

    /// <summary>La colonne du curseur est cachée en révision.</summary>
    public bool ColumnHidden => Hidden == Column;
}

/// <summary>Une saisie « [[… » au curseur.</summary>
/// <param name="Query">Ce qui est cherché.</param>
/// <param name="Start">Où elle commence.</param>
public sealed record LinkInput(string Query, int Start);

/// <summary>Ce qui préremplit la saisie d'un lien.</summary>
/// <param name="Label">Son texte.</param>
/// <param name="Address">Son adresse.</param>
public sealed record LinkQuestion(string Label, string Address);

/// <summary>Ce qui préremplit la saisie d'une formule.</summary>
/// <param name="Tex">Sa source.</param>
/// <param name="Block">Sur sa propre ligne.</param>
/// <param name="Position">Celle qu'elle remplace.</param>
public sealed record FormulaQuestion(string Tex, bool Block, int? Position);

/// <summary>Un dessin de la fiche à modifier.</summary>
/// <param name="Info">Ce qui suit les accents graves de son bloc.</param>
/// <param name="Code">Le contenu de son bloc.</param>
/// <param name="Position">Où il se trouve.</param>
public sealed record DiagramQuestion(string Info, string Code, int Position);

/// <summary>« Masquer des zones… » demandé sur une image, en écriture.</summary>
/// <param name="Position">Où elle se trouve dans le texte mis en forme.</param>
/// <param name="Path">Son fichier, depuis la racine du coffre.</param>
/// <param name="Title">Son titre Markdown, qui porte ses masques ; rien si elle n'en a pas.</param>
public sealed record ImageMasksQuestion(int Position, string Path, string? Title)
{
    /// <summary>C'est le cadre de l'image qu'on veut tracer, et non ses zones masquées.</summary>
    public bool Crop { get; init; }
}

/// <summary>
/// Ce que l'éditeur attend d'une façon d'écrire : le texte mis en forme ou le code Markdown. L'enregistrement et
/// les conflits ne dépendent que de cette interface.
/// </summary>
internal interface IEditorSurface
{
    /// <summary>Le texte a changé par la main de l'utilisateur.</summary>
    event EventHandler? TextEdited;

    /// <summary>L'endroit du curseur a changé.</summary>
    event EventHandler<EditorTools>? ToolsChanged;

    /// <summary>Une saisie « [[… » au curseur, ou plus de saisie.</summary>
    event EventHandler<LinkInput?>? LinkInputChanged;

    /// <summary>La saisie d'un lien est demandée.</summary>
    event EventHandler<LinkQuestion>? LinkAsked;

    /// <summary>La saisie d'une formule est demandée.</summary>
    event EventHandler<FormulaQuestion>? FormulaAsked;

    /// <summary>La modification d'un dessin est demandée.</summary>
    event EventHandler<DiagramQuestion>? DiagramAsked;

    /// <summary>Les réglages de l'exercice choisi sont demandés (Entrée sur sa carte, ou son clic droit).</summary>
    event EventHandler? ExerciseSettingsAsked;

    /// <summary>Enregistrer tout de suite.</summary>
    event EventHandler? SaveAsked;

    /// <summary>Une touche pour la liste des fiches.</summary>
    event EventHandler<Key>? ListKeyPressed;

    /// <summary>
    /// L'assistant de la fiche : le clic droit du texte et Ctrl+Espace lui confient le passage choisi (rangée 47B). Un champ
    /// qui n'a pas de menu n'en fait rien.
    /// </summary>
    KyfRev.Presentation.Wpf.Pages.AssistantSheetViewModel? Assistant
    {
        get => null;
        set { }
    }

    /// <summary>Le Markdown actuel de la fiche, avec des fins de ligne « \n ».</summary>
    string Text { get; }

    /// <summary>Où ouvrir la liste des fiches, dans le champ.</summary>
    Point InputPoint { get; }

    /// <summary>
    /// Met <see cref="Text"/> à jour de la dernière frappe ; faux si le champ n'a pas répondu à temps : <see cref="Text"/>
    /// peut alors manquer ses dernières frappes.
    /// </summary>
    Task<bool> SyncAsync();

    /// <summary>Vrai si <see cref="Text"/> a déjà la dernière frappe, sans rien demander au champ ni l'attendre.</summary>
    bool IsUpToDate { get; }

    /// <summary>
    /// Remplace la première occurrence d'un extrait du Markdown par un autre texte, d'un seul geste qu'Annuler défait ;
    /// faux si l'extrait n'est plus dans la fiche, ou si le champ n'a pas répondu.
    /// </summary>
    Task<bool> ReplaceExcerptAsync(string excerpt, string text);

    /// <summary>Remplace tout par un contenu déjà connu : rien à enregistrer, rien à annuler.</summary>
    void ReplaceAll(string text);

    /// <summary>Met en forme la sélection, ou retire sa mise en forme.</summary>
    void ToggleMark(InlineMark mark);

    /// <summary>Donne un niveau de titre ; 0 en refait du texte.</summary>
    void SetHeading(int level);

    /// <summary>Met en liste, ou en sort.</summary>
    void ToggleList(ListKind kind);

    /// <summary>Met en citation, ou en sort.</summary>
    void ToggleQuote();

    /// <summary>Pose ou retire « à réviser dans l'ordre » sur la liste numérotée du curseur (rangée 33C).</summary>
    void ToggleInOrder();

    /// <summary>Insère un dessin, ou remplace celui de cette position.</summary>
    void InsertDiagram(string info, string code, int? position);

    /// <summary>Entre dans le code du dessin de cette position.</summary>
    void ShowDrawingCode(int position);

    /// <summary>Pose une couleur, écrite <c>#rrggbb</c> ; rien : celle du thème.</summary>
    void SetColor(string? color);

    /// <summary>Pose une taille, écrite <c>1.25em</c> ; rien : la taille normale.</summary>
    void SetFontSize(string? size);

    /// <summary>Aligne les blocs de la sélection.</summary>
    void SetAlign(TextAlign align);

    /// <summary>Change la casse ; sans style, la suivante.</summary>
    void ChangeCase(CaseStyle? style);

    /// <summary>Insère un tableau vide.</summary>
    void InsertTable(int rows, int columns);

    /// <summary>Change l'apparence du tableau où est le curseur, ou sa colonne (voir la demande « tableLook »).</summary>
    void SetTableLook(string change, string? value);

    /// <summary>Change l'apparence de l'image choisie, ou sa description (voir la demande « imageLook »).</summary>
    void SetImageLook(string change, string? value);

    /// <summary>
    /// Le rognage sur place de l'image choisie (voir la demande « crop ») ; faux si cette façon d'écrire ne sait pas
    /// rogner sur place : la fenêtre « Rogner l'image » prend le relais.
    /// </summary>
    bool Crop(string action, string? value);

    /// <summary>Crée un bloc de code, ou change le langage de celui où est le curseur.</summary>
    void InsertCode(string language);

    /// <summary>Insère une ligne horizontale.</summary>
    void InsertRule();

    /// <summary>Insère un saut de page ; « blank » : une page blanche entière.</summary>
    void InsertPageBreak(bool blank);

    /// <summary>Demande la saisie d'une formule, si cette façon d'écrire en a une.</summary>
    void AskFormula();

    /// <summary>Insère une formule, ou remplace celle de cette position.</summary>
    void InsertFormula(string tex, bool block, int? position);

    /// <summary>Demande la saisie d'un lien.</summary>
    void AskLink();

    /// <summary>Crée ou modifie un lien.</summary>
    void InsertLink(string label, string address);

    /// <summary>Insère une image du coffre.</summary>
    void InsertImage(string link, string alternative, int? position);

    /// <summary>Remplace la saisie « [[… » par un lien vers une fiche.</summary>
    void InsertSheetLink(string label, string address);

    /// <summary>Dit si la liste des fiches est ouverte.</summary>
    void SetProposalsOpen(bool open);

    /// <summary>Amène un titre en haut de la vue.</summary>
    void GoToHeading(string title, int occurrence);

    /// <summary>Annule le dernier geste.</summary>
    void Undo();

    /// <summary>Rétablit le dernier geste annulé.</summary>
    void Redo();

    /// <summary>Rend le focus au champ.</summary>
    void Focus();

    /// <summary>Insère un exercice neuf de ce type (rangée 38A), sans réglage écrit.</summary>
    void InsertExercise(string type);

    /// <summary>Règle l'exercice choisi (voir la demande « exercise ») ; rien là où un exercice ne se choisit pas.</summary>
    void SetExercise(string change, string? value);
}

/// <summary>
/// L'écriture d'une fiche : enregistrement automatique après la dernière frappe, un seul à la fois, et conflit
/// avec le disque sans perte. Par défaut, le texte mis en forme se modifie à sa place, comme dans un traitement de
/// texte ; un bouton affiche le code Markdown à gauche et son rendu à droite. Ni l'une ni l'autre ne réécrit ce que
/// l'utilisateur n'a pas touché : il reste tel quel, octet pour octet.
/// </summary>
public sealed partial class SheetEditorViewModel : ObservableObject
{
    /// <summary>Taille maximale d'une image, comme dans la 0.x.</summary>
    public const long MaximumImage = 50 * 1024 * 1024;

    /// <summary>En dessous, le rendu ne tient plus à côté du code.</summary>
    public const double PreviewMinimum = 880;

    private const int SaveAttempts = 3;

    private readonly OpenedSheet _sheet;
    private readonly IEditedFile _file;
    private readonly bool _crlf;
    private readonly ulong _session;
    private readonly DispatcherTimer _saveTimer;
    private readonly DispatcherTimer _previewTimer;
    private IEditorSurface? _source;
    private IEditorSurface? _visual;
    private Func<IEditorSurface?>? _visualProvider;
    private IEditorSurface? _surface;
    private string _fingerprint;
    private string _saved;

    /// <summary>
    /// La mise en page écrite en première ligne de la fiche (rangée 36E) : ni le texte mis en forme ni le code ne la montrent,
    /// le ruban « Mise en page » la règle, et elle est remise en tête à chaque enregistrement. Rien : la fiche n'en porte pas.
    /// </summary>
    private PageLayout? _page;
    private Task? _running;
    private bool _again;

    /// <summary>
    /// Le dernier texte de cette fiche quand elle a quitté le champ du code, partagé d'une fiche à l'autre ; rien tant
    /// qu'elle l'occupe, ou si elle écrivait ailleurs. Ses enregistrements restants partent de ce texte, jamais de celui
    /// d'une autre fiche.
    /// </summary>
    private string? _left;

    /// <summary>L'éditeur a quitté la vue : plus aucune frappe ne le concerne.</summary>
    private bool _released;
    private int _previewVersion;
    private IReadOnlyList<VaultSheet>? _known;
    private bool _loadingKnown;
    private int? _inputStart;
    private int? _dismissedAt;
    private string _inputQuery = string.Empty;
    private SaveConflict? _conflict;

    /// <summary>
    /// Le texte doit s'écrire, même identique au dernier enregistré : le disque a changé, et on garde ma version. Vaut jusqu'à ce
    /// qu'il soit écrit : un essai raté ne fait pas oublier le choix.
    /// </summary>
    private bool _mustWrite;

    /// <summary>Ce que le coffre garde à part de ce texte, tel qu'au disque, et l'empreinte dont il est parti ; rien s'il n'en garde rien.</summary>
    private (string Text, string Fingerprint)? _copy;

    /// <summary>
    /// La copie de <see cref="_copy"/> a été relue sur le disque, et le lancement suivant saura la rendre. À défaut, elle ne permet pas
    /// de partir sans rien demander.
    /// </summary>
    private bool _isCopySure;

    /// <summary>
    /// L'utilisateur vient de se passer de ce texte (« Fermer », « Recharger »…) : il n'est plus gardé à part, même si la vue, en
    /// partant, demande un dernier enregistrement, ou si une copie attendait déjà son tour derrière une longue opération du coffre.
    /// Vaut jusqu'à la prochaine frappe, ou jusqu'à ce qu'on revienne à ce texte. Lu aussi hors du fil de l'interface.
    /// </summary>
    private volatile bool _dropped;

    /// <summary>L'enregistrement en cours, sa copie comprise : ce qu'attend celui qui en demande un autre pendant ce temps.</summary>
    private Task _saving = Task.CompletedTask;

    /// <summary>La dernière opération sur la copie : elles passent une par une, dans l'ordre.</summary>
    private Task _copying = Task.CompletedTask;

    /// <summary>Le dernier enregistrement refusé ; rien quand le texte a été enregistré depuis, ou qu'il est celui du disque.</summary>
    private Refusal? _refusal;

    /// <summary>À la dernière demande, le champ n'a pas donné son texte : il en tient peut-être un plus récent.</summary>
    private bool _unanswered;

    /// <summary>Les <see cref="FinishAsync"/> en cours.</summary>
    private int _finishing;

    /// <summary>
    /// Pendant <see cref="FinishAsync"/>, le champ a déjà été attendu en vain : la suite prend le texte connu, sans l'attendre de
    /// nouveau à chaque essai. Le prochain appel l'attendra.
    /// </summary>
    private bool _waitedInVain;
    private int? _formulaPosition;

    /// <summary>L'écriture de <paramref name="sheet"/>, une fiche du coffre.</summary>
    public SheetEditorViewModel(OpenedSheet sheet, EditingUseCases editing, SheetUseCases sheets, EditorEnvironment environment)
        : this(sheet, new VaultEditedFile(sheet?.Id ?? throw new ArgumentNullException(nameof(sheet)), editing ?? throw new ArgumentNullException(nameof(editing)), sheets ?? throw new ArgumentNullException(nameof(sheets))), environment)
    {
    }

    /// <summary>L'écriture de <paramref name="sheet"/>, enregistrée par <paramref name="file"/> : une fiche du coffre ou un fichier d'ailleurs (rangée 35C).</summary>
    public SheetEditorViewModel(OpenedSheet sheet, IEditedFile file, EditorEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(environment);
        _sheet = sheet;
        _file = file;
        Environment = environment;
        _crlf = sheet.Body.Contains("\r\n", StringComparison.Ordinal);
        _fingerprint = sheet.Fingerprint;
        _saved = Normalize(sheet.Body);
        _page = SheetPageLine.Read(_saved);
        // Une session d'écriture : sa première modification garde une version de l'ancien texte.
        _session = BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(sizeof(ulong))) >> 16;
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
        _saveTimer.Tick += (_, _) => _ = SaveAsync();
        _previewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _previewTimer.Tick += (_, _) =>
        {
            _previewTimer.Stop();
            _ = RefreshPreviewAsync();
        };
        LinkLabel = string.Empty;
        LinkAddress = string.Empty;
        FormulaTex = string.Empty;
        Proposals = [];
        IsMarkdownShown = environment.StartsInMarkdown;
        ConflictMessage = EditingText.ConflictMessage;
        if (sheet.Kept is { } kept)
        {
            TakeKept(sheet, kept);
        }
    }

    /// <summary>
    /// Un texte de cette fiche attendait dans le coffre : l'écriture reprend avec lui. La fiche a changé depuis : c'est le conflit
    /// habituel, daté ; sinon il s'enregistre dès que le champ est là, comme une frappe.
    /// </summary>
    private void TakeKept(OpenedSheet sheet, KeptText kept)
    {
        _left = Normalize(kept.Body);
        _page = SheetPageLine.Read(_left);
        _copy = (kept.Body, kept.Fingerprint);
        if (kept.SheetChanged)
        {
            _fingerprint = kept.Fingerprint;
            _conflict = new SaveConflict(sheet.Fingerprint, sheet.Body);
            ConflictMessage = EditingText.KeptConflictOf(kept.At);
            State = SaveState.Conflict;
        }
        else
        {
            State = SaveState.Modified;
        }
    }

    /// <summary>Ce dont l'écriture a besoin autour d'elle.</summary>
    public EditorEnvironment Environment { get; }

    /// <summary>Le correcteur d'orthographe.</summary>
    public ISpelling Spelling => Environment.Spelling;

    /// <summary>L'identifiant de la fiche écrite.</summary>
    public string SheetId => _sheet.Id;

    /// <summary>Le dossier de la fiche dans le coffre, d'où partent ses images.</summary>
    public string Folder => ContentTargets.FolderOf(_sheet.Path);

    /// <summary>Le délai entre la dernière frappe et l'enregistrement.</summary>
    internal TimeSpan SaveDelay
    {
        get => _saveTimer.Interval;
        set => _saveTimer.Interval = value;
    }

    /// <summary>Le délai entre la dernière frappe et le rendu.</summary>
    internal TimeSpan PreviewDelay
    {
        get => _previewTimer.Interval;
        set => _previewTimer.Interval = value;
    }

    /// <summary>Où en est l'enregistrement.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StateLabel), nameof(HasConflict), nameof(HasFailed))]
    public partial SaveState State { get; private set; }

    /// <summary>L'état de l'enregistrement, en mots.</summary>
    public string StateLabel => State switch
    {
        SaveState.Modified => EditingText.Modified,
        SaveState.Saving => EditingText.Saving,
        SaveState.Conflict => EditingText.InConflict,
        SaveState.Failed => EditingText.SaveFailed,
        _ => EditingText.Saved,
    };

    /// <summary>La fiche a changé sur le disque.</summary>
    public bool HasConflict => State == SaveState.Conflict;

    /// <summary>Ce qui s'est passé, en cas de conflit : un changement d'ailleurs, ou un texte gardé qui revient.</summary>
    [ObservableProperty]
    public partial string ConflictMessage { get; private set; }

    /// <summary>L'enregistrement a échoué.</summary>
    public bool HasFailed => State == SaveState.Failed;

    /// <summary>Le dernier refus : un enregistrement, une image.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProblem))]
    public partial string? Problem { get; private set; }

    /// <summary>Un refus est affiché.</summary>
    public bool HasProblem => Problem is not null;

    /// <summary>Un enregistrement a écrit le texte sur le disque.</summary>
    public bool HasChanged { get; private set; }

    /// <summary>Le rendu du Markdown actuel, qui donne aussi le plan.</summary>
    [ObservableProperty]
    public partial SheetReading? Preview { get; private set; }

    /// <summary>Ce que le ruban affiche de l'endroit du curseur.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StyleLabel))]
    [NotifyPropertyChangedFor(nameof(SizeLabel))]
    [NotifyPropertyChangedFor(nameof(IsAlignLeft))]
    [NotifyPropertyChangedFor(nameof(IsAlignCenter))]
    [NotifyPropertyChangedFor(nameof(IsAlignRight))]
    [NotifyPropertyChangedFor(nameof(IsAlignJustify))]
    [NotifyPropertyChangedFor(nameof(IsBullets))]
    [NotifyPropertyChangedFor(nameof(IsNumbers))]
    [NotifyPropertyChangedFor(nameof(IsTasks))]
    [NotifyPropertyChangedFor(nameof(IsInOrder))]
    [NotifyPropertyChangedFor(nameof(IsInTable))]
    [NotifyPropertyChangedFor(nameof(IsOnImage), nameof(CanChangeImage), nameof(ShowsImageCaption), nameof(ImageAlt), nameof(ImageWidthCm), nameof(ImageHeightCm))]
    [NotifyPropertyChangedFor(nameof(IsOnExercise), nameof(ShowsTextTools), nameof(ShowsExerciseTools), nameof(IsSubnetExercise), nameof(IsVlsmExercise), nameof(IsBinaryExercise), nameof(IsHexadecimalExercise), nameof(IsUnknownExercise), nameof(IsKnownExercise), nameof(HasExerciseAddresses), nameof(HasExerciseQuestions))]
    [NotifyPropertyChangedFor(nameof(IsPrivateExercise), nameof(IsEverywhereExercise), nameof(ExerciseSummary), nameof(ExerciseMaskLow), nameof(ExerciseMaskHigh), nameof(ExerciseNetwork), nameof(ExerciseNeeds), nameof(ExerciseBits), nameof(ExerciseDigits), nameof(ExerciseQuestions), nameof(ShowsExerciseDrawer))]
    [NotifyPropertyChangedFor(nameof(IsCropping), nameof(IsNotCropping), nameof(CanSetImage), nameof(CropRatioLabel), nameof(CropRatioShort), nameof(IsOnNetwork), nameof(NetworkId), nameof(HidesAddresses), nameof(HidesVlans), nameof(HidesInterfaces), nameof(HidesNames), nameof(RebuildsFromMemory))]
    public partial EditorTools? Tools { get; private set; }

    /// <summary>Une image est choisie dans le texte mis en forme : l'onglet Image se montre.</summary>
    public bool IsOnImage => Tools?.Image is not null;

    /// <summary>Ses réglages peuvent changer : son titre n'est pas une légende écrite à la main.</summary>
    public bool CanChangeImage => Tools?.Image is { Editable: true };

    /// <summary>L'image choisie est en train d'être rognée, à sa place dans la fiche (rangée 36A) : le reste du ruban attend.</summary>
    public bool IsCropping => Tools?.Image is { Cropping: true };

    /// <summary>Rien n'est en train d'être rogné.</summary>
    public bool IsNotCropping => !IsCropping;

    /// <summary>Ses réglages peuvent changer maintenant : ni légende, ni rognage en cours.</summary>
    public bool CanSetImage => CanChangeImage && !IsCropping;

    /// <summary>« Libre », « Carré », « 4:3 », « 16:9 » ou « D'origine » : les proportions imposées au cadre.</summary>
    public string CropRatioShort => (Tools?.Image?.Ratio) switch
    {
        "carre" => EditingText.CropRatioSquare,
        "origine" => EditingText.CropRatioOriginal,
        "4:3" or "16:9" => Tools!.Image!.Ratio,
        _ => EditingText.CropRatioFree,
    };

    /// <summary>« Proportions : libre ».</summary>
    public string CropRatioLabel => string.Format(CultureInfo.GetCultureInfo("fr-FR"), CropRatioFormat, CropRatioShort.ToLower(CultureInfo.GetCultureInfo("fr-FR")));

    private static readonly System.Text.CompositeFormat CropRatioFormat = System.Text.CompositeFormat.Parse(EditingText.CropRatioFormat);

    /// <summary>L'image choisie a une légende écrite à la main : l'onglet dit pourquoi ses réglages sont éteints.</summary>
    public bool ShowsImageCaption => Tools?.Image is { Editable: false };

    /// <summary>La description de l'image choisie, lue par un lecteur d'écran et montrée si l'image manque.</summary>
    public string ImageAlt
    {
        get => Tools?.Image?.Alt ?? string.Empty;
        set
        {
            if (Tools?.Image is { } image && value is not null && value != image.Alt)
            {
                _surface?.SetImageLook("alt", value);
            }
        }
    }

    /// <summary>La largeur de l'image choisie, en centimètres ; la changer change sa largeur dans le texte, la hauteur suit.</summary>
    public string ImageWidthCm
    {
        get => Tools?.Image?.WidthCm ?? string.Empty;
        set => SizeImage(value, height: false);
    }

    /// <summary>Sa hauteur, en centimètres ; la changer change sa largeur d'autant, pour garder ses proportions.</summary>
    public string ImageHeightCm
    {
        get => Tools?.Image?.HeightCm ?? string.Empty;
        set => SizeImage(value, height: true);
    }

    private void SizeImage(string? centimetres, bool height)
    {
        if (Tools?.Image is { Editable: true } image && image.PercentFor(centimetres, height) is { } percent && percent != image.Width)
        {
            _surface?.SetImageLook("width", percent.ToString(CultureInfo.InvariantCulture));
        }
        else
        {
            // Rien de lisible, ou la même taille : le champ reprend ce que l'image mesure vraiment.
            OnPropertyChanged(height ? nameof(ImageHeightCm) : nameof(ImageWidthCm));
        }
    }

    /// <summary>« Masquer des zones… » ou « Rogner… » est demandé sur l'image choisie : la vue ouvre la fenêtre.</summary>
    internal event EventHandler<ImageMasksQuestion>? ImageDialogAsked;

    /// <summary>Le curseur est dans un tableau du texte mis en forme : l'onglet Tableau se montre.</summary>
    public bool IsInTable => Tools?.Table is not null;

    /// <summary>La taille du texte au curseur, en points : celle de son titre, s'il est dans un titre.</summary>
    public string SizeLabel => FontSizes.Points(Tools?.Size, Tools?.Heading ?? 0).ToString(CultureInfo.InvariantCulture);

    /// <summary>Le curseur est dans du texte à gauche.</summary>
    public bool IsAlignLeft => Tools?.Align is null or TextAlign.Left;

    /// <summary>Le curseur est dans du texte centré.</summary>
    public bool IsAlignCenter => Tools?.Align == TextAlign.Center;

    /// <summary>Le curseur est dans du texte à droite.</summary>
    public bool IsAlignRight => Tools?.Align == TextAlign.Right;

    /// <summary>Le curseur est dans du texte justifié.</summary>
    public bool IsAlignJustify => Tools?.Align == TextAlign.Justify;

    /// <summary>Le curseur est dans une liste à puces.</summary>
    public bool IsBullets => Tools?.List == ListKind.Bullets;

    /// <summary>Le curseur est dans une liste numérotée.</summary>
    public bool IsNumbers => Tools?.List == ListKind.Numbers;

    /// <summary>Le curseur est dans une tâche.</summary>
    public bool IsTasks => Tools?.List == ListKind.Tasks;

    /// <summary>La liste numérotée du curseur se révise dans l'ordre (rangée 33C).</summary>
    public bool IsInOrder => Tools?.InOrder == true;

    /// <summary>Le style de la ligne du curseur.</summary>
    public string StyleLabel => Tools is { Heading: > 0 } tools ? EditingText.Heading(tools.Heading) : EditingText.NormalText;

    /// <summary>Le code Markdown est affiché, à gauche de son rendu. Sinon, le texte se modifie à sa place.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsVisualShown), nameof(ShowsPreview), nameof(ShowsSource), nameof(IsPreviewOn), nameof(IsMarkdownOn))]
    public partial bool IsMarkdownShown { get; private set; }

    /// <summary>Le texte se modifie à sa place.</summary>
    public bool IsVisualShown => !IsMarkdownShown;

    /// <summary>Le texte mis en forme a pu s'ouvrir.</summary>
    [ObservableProperty]
    public partial bool IsVisualAvailable { get; private set; } = true;

    /// <summary>Le bouton « Afficher le Markdown ».</summary>
    public bool IsMarkdownOn
    {
        get => IsMarkdownShown;
        set => _ = ShowMarkdownAsync(value);
    }

    /// <summary>La largeur de la vue d'écriture.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewFits), nameof(ShowsPreview), nameof(ShowsSource), nameof(IsPreviewOn))]
    public partial double EditorWidth { get; set; } = double.PositiveInfinity;

    /// <summary>Le rendu tient à côté du code.</summary>
    public bool PreviewFits => EditorWidth >= PreviewMinimum;

    /// <summary>Le rendu est voulu à côté du code, quand il y tient.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsPreview), nameof(ShowsSource), nameof(IsPreviewOn))]
    private partial bool WantsPreview { get; set; } = true;

    /// <summary>Faute de place, le rendu prend la place du code.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsPreview), nameof(ShowsSource), nameof(IsPreviewOn))]
    private partial bool PreviewReplacesSource { get; set; }

    /// <summary>Le rendu est montré, à côté du code.</summary>
    public bool ShowsPreview => IsMarkdownShown && (PreviewFits ? WantsPreview : PreviewReplacesSource);

    /// <summary>Le code est montré.</summary>
    public bool ShowsSource => IsMarkdownShown && (PreviewFits || !PreviewReplacesSource);

    /// <summary>Le bouton de l'aperçu : à côté du code s'il y tient, sinon à sa place.</summary>
    public bool IsPreviewOn
    {
        get => ShowsPreview;
        set
        {
            if (PreviewFits)
            {
                WantsPreview = value;
            }
            else
            {
                PreviewReplacesSource = value;
            }
        }
    }

    /// <summary>L'historique ouvert ; rien s'il est fermé.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHistoryOpen))]
    public partial VersionsViewModel? History { get; private set; }

    /// <summary>L'historique est ouvert.</summary>
    public bool IsHistoryOpen => History is not null;

    /// <summary>Le conflit se compare : la version du disque en face de la mienne.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsComparingConflict))]
    public partial IReadOnlyList<DiffRow>? ConflictRows { get; private set; }

    /// <summary>La comparaison du conflit est ouverte.</summary>
    public bool IsComparingConflict => ConflictRows is not null;

    /// <summary>La galerie ouverte ; rien si elle est fermée.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGalleryOpen))]
    public partial DiagramGalleryViewModel? Gallery { get; private set; }

    /// <summary>La galerie est ouverte.</summary>
    public bool IsGalleryOpen => Gallery is not null;

    /// <summary>L'insertion d'un schéma réseau ouverte ; rien si elle est fermée.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNetworkChoiceOpen))]
    public partial NetworkChoiceViewModel? NetworkChoice { get; private set; }

    /// <summary>L'insertion d'un schéma réseau est ouverte.</summary>
    public bool IsNetworkChoiceOpen => NetworkChoice is not null;

    /// <summary>Le module Schémas réseau est actif : on peut en insérer un.</summary>
    public bool CanInsertNetwork => Environment.Schemas?.Invoke() is { IsActive: true };

    /// <summary>L'éditeur de hiérarchie ouvert ; rien s'il est fermé.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDiagramEditorOpen))]
    public partial DiagramEditorViewModel? DiagramEditor { get; private set; }

    /// <summary>L'éditeur de hiérarchie est ouvert.</summary>
    public bool IsDiagramEditorOpen => DiagramEditor is not null;

    /// <summary>La saisie d'un lien est ouverte.</summary>
    [ObservableProperty]
    public partial bool IsLinkOpen { get; private set; }

    /// <summary>Le texte du lien.</summary>
    [ObservableProperty]
    public partial string LinkLabel { get; set; }

    /// <summary>L'adresse du lien.</summary>
    [ObservableProperty]
    public partial string LinkAddress { get; set; }

    /// <summary>Des formules à reprendre, pour qui ne connaît pas LaTeX par cœur.</summary>
    public static IReadOnlyList<string> FormulaExamples { get; } =
    [
        "x^2",
        "\\frac{a}{b}",
        "\\sqrt{x}",
        "\\vec{F} = m\\vec{a}",
        "\\sum_{i=1}^{n} i",
        "\\alpha, \\beta, \\pi",
    ];

    /// <summary>La saisie d'une formule est ouverte.</summary>
    [ObservableProperty]
    public partial bool IsFormulaOpen { get; private set; }

    /// <summary>La source de la formule.</summary>
    [ObservableProperty]
    public partial string FormulaTex { get; set; }

    /// <summary>La formule est sur sa propre ligne.</summary>
    [ObservableProperty]
    public partial bool FormulaBlock { get; set; }

    /// <summary>Les fiches proposées après « [[ ».</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProposals))]
    public partial IReadOnlyList<VaultSheet> Proposals { get; private set; }

    /// <summary>Une liste de fiches est ouverte.</summary>
    public bool HasProposals => Proposals.Count > 0;

    /// <summary>La fiche que choisirait Entrée.</summary>
    [ObservableProperty]
    public partial VaultSheet? ActiveProposal { get; set; }

    /// <summary>Où ouvrir la liste des fiches, dans le champ actif.</summary>
    internal Point InputPoint => _surface?.InputPoint ?? default;

    /// <summary>Le champ actif.</summary>
    internal IEditorSurface? Surface => _surface;

    /// <summary>L'assistant de la fiche, quand elle est dans un coffre qui l'autorise : son bouton est au bout du ruban.</summary>
    [ObservableProperty]
    public partial KyfRev.Presentation.Wpf.Pages.AssistantSheetViewModel? Assistant { get; set; }

    partial void OnAssistantChanged(KyfRev.Presentation.Wpf.Pages.AssistantSheetViewModel? value) => _surface?.Assistant = value;

    /// <summary>Le Markdown en cours, dernière frappe comprise, sans la ligne de mise en page ; rien si le champ ne répond pas.</summary>
    internal async Task<string?> CurrentTextAsync() =>
        _surface is { } surface && await surface.SyncAsync().ConfigureAwait(true) ? surface.Text : null;

    /// <summary>Remplace un extrait du Markdown par un texte, d'un geste qu'Annuler défait ; faux si l'extrait n'y est plus.</summary>
    internal async Task<bool> ReplaceExcerptAsync(string excerpt, string text) =>
        _surface is { } surface && await surface.ReplaceExcerptAsync(excerpt, text).ConfigureAwait(true);

    /// <summary>
    /// Les champs d'écriture : le code, et le texte mis en forme, créé à la première demande. Revenue sur la fiche après l'avoir
    /// quittée (« Retour », après un lien ou la recherche), l'écriture reprend : les minuteries repartent, et le champ montre le
    /// dernier texte de la fiche, même si son enregistrement au départ a échoué ; il s'enregistre alors comme une frappe.
    /// </summary>
    internal void Attach(IEditorSurface source, Func<IEditorSurface?> visual)
    {
        // Le texte laissé au départ : celui du champ du code, que la fiche d'après a occupé, ou celui du champ d'avant, qui le
        // garde (le texte mis en forme, ou le code d'une autre vue de la même fiche).
        var left = _left ?? (_surface is { } former && !ReferenceEquals(former, source) ? Full(former.Text) : _saved);
        _released = false;
        _left = null;
        _dropped = false;
        Hook(_surface, false);
        _source = source;
        _visualProvider = visual;
        _visual = null;
        var surface = IsMarkdownShown ? source : VisualOrFallback();
        IsMarkdownShown = ReferenceEquals(surface, source);
        if (IsVisualShown && Problem is EditingText.VisualStopped or EditingText.VisualStoppedEarly)
        {
            // Le texte mis en forme est rouvert : la fiche ne s'écrit plus en Markdown.
            Problem = null;
        }
        surface.ReplaceAll(SheetPageLine.Without(left));
        _surface = surface;
        Hook(surface, true);
        // Pas encore sur le disque, ou dit « Modifié » par un enregistrement fini pendant que la fiche d'après occupait le champ :
        // un enregistrement le règle.
        if (left != _saved || _mustWrite || State != SaveState.Saved)
        {
            _saveTimer.Stop();
            _saveTimer.Start();
        }
    }

    /// <summary>
    /// Le texte mis en forme s'est arrêté, ou n'a pas pu s'ouvrir : l'écriture continue en Markdown, avec ce qu'on en a reçu. Le
    /// message le dit : le moteur WebView2 manque à l'ordinateur, l'éditeur ne s'est jamais ouvert, ou il s'est arrêté en cours de
    /// route, et alors si ses dernières frappes manquent peut-être. WebView2 redit toutes les quelques secondes qu'une page ne répond
    /// pas : l'arrêt déjà dit, et le Markdown ouvert, rien de plus.
    /// </summary>
    internal async Task VisualFailedAsync(bool missesEngine = false, bool opened = false)
    {
        if (!IsVisualAvailable && IsMarkdownShown)
        {
            return;
        }
        IsVisualAvailable = false;
        _visualProvider = null;
        Problem = missesEngine ? EditingText.VisualEngineMissing
            : !opened ? EditingText.VisualUnavailable
            : !IsMarkdownShown && _surface is { IsUpToDate: false } ? EditingText.VisualStoppedEarly
            : EditingText.VisualStopped;
        if (!IsMarkdownShown)
        {
            await ShowMarkdownAsync(true).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Passe d'une façon d'écrire à l'autre, sans rien perdre ni enregistrer. Tant que le texte mis en forme n'a pas donné ses
    /// dernières frappes, on y reste, comme « Lire » reste dans l'écriture, et le message le dit : le code s'ouvrirait sans elles, et
    /// les remplacerait. Arrêté, il ne les donnera plus : l'écriture continue avec ce qu'on en a.
    /// </summary>
    public async Task ShowMarkdownAsync(bool markdown)
    {
        if (markdown != IsMarkdownShown && _surface is { } from && _source is { } source && (markdown || IsVisualAvailable))
        {
            var synced = await from.SyncAsync().ConfigureAwait(true);
            // Pendant l'attente, la fiche a pu être quittée (le champ du code est à la suivante), ou l'autre façon s'ouvrir déjà.
            if ((synced || !IsVisualAvailable) && !_released && ReferenceEquals(_surface, from))
            {
                var text = from.Text;
                var to = markdown ? source : VisualOrFallback();
                Hook(from, false);
                to.ReplaceAll(text);
                _surface = to;
                Hook(to, true);
                IsMarkdownShown = ReferenceEquals(to, source);
                ForgetSilence();
                await RefreshPreviewAsync().ConfigureAwait(true);
                to.Focus();
            }
            else if (!synced && !_released && ReferenceEquals(_surface, from))
            {
                Problem = EditingText.VisualSilent;
            }
        }
        OnPropertyChanged(nameof(IsMarkdownOn));
    }

    /// <summary>L'éditeur a répondu : son message s'en va.</summary>
    private void ForgetSilence()
    {
        if (Problem == EditingText.VisualSilent)
        {
            Problem = null;
        }
    }

    /// <summary>
    /// Pourquoi <see cref="FinishAsync"/> vient de rendre faux, pour ce qui l'a demandé (« Imprimer ») : un refus ou un conflit se dit
    /// déjà au-dessus du texte ; un éditeur qui n'a pas donné ses dernières frappes, non.
    /// </summary>
    internal void TellWhyUnfinished()
    {
        if (!HasFailed && !HasConflict)
        {
            Problem = EditingText.VisualSilent;
        }
    }

    /// <summary>
    /// L'éditeur quitte la vue (une autre fiche, ou la lecture) : il ne suit plus le champ du code, que la fiche suivante
    /// va occuper, et ses minuteries s'arrêtent. À appeler après <see cref="SaveAsync"/>, qui finit avec le texte de cette
    /// fiche. Sans cela, son enregistrement pouvait écrire le texte de l'autre fiche dans la sienne.
    /// </summary>
    internal void Release()
    {
        if (_released)
        {
            return;
        }
        _released = true;
        _saveTimer.Stop();
        _previewTimer.Stop();
        Hook(_surface, false);
        if (_surface is { } surface && ReferenceEquals(surface, _source))
        {
            _left = Full(surface.Text);
        }
    }

    /// <summary>
    /// Enregistre le texte s'il a changé ; un seul enregistrement à la fois, le suivant repart du texte du moment. Ce que la fiche
    /// n'a pas pu prendre est gardé à part aussitôt : kyfRev peut s'arrêter à tout moment.
    /// </summary>
    public Task SaveAsync()
    {
        _saveTimer.Stop();
        if (_running is not null)
        {
            _again = true;
            return _saving;
        }
        if (_surface is not { } surface)
        {
            return Task.CompletedTask;
        }
        if (HasConflict)
        {
            // Rien ne s'enregistre tant qu'il n'est pas tranché ; ce qui se tape entre-temps rejoint la copie.
            return ThenSettleCopyAsync(AskTextAsync(surface));
        }
        var loop = SaveLoopAsync();
        _running = loop.IsCompleted ? null : loop;
        return _saving = ThenSettleCopyAsync(loop);
    }

    private async Task ThenSettleCopyAsync(Task before)
    {
        await before.ConfigureAwait(true);
        await SettleCopyAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// Met la copie gardée dans le coffre d'accord avec le texte : gardée, ou refaite, tant que la fiche n'a pas pu le prendre ;
    /// effacée dès qu'elle l'a, ou qu'il redevient celui du disque. Rien ne s'écrit si rien n'a changé.
    /// </summary>
    /// <param name="leaving">Avant de quitter : ce qui n'est pas enregistré se garde, même sans refus.</param>
    private Task SettleCopyAsync(bool leaving = false) => _copying = SettleCopyAfterAsync(_copying, leaving);

    private async Task SettleCopyAfterAsync(Task before, bool leaving)
    {
        await before.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
        if (_surface is not { } surface)
        {
            return;
        }
        if (!_mustWrite && KnownText(surface) == _saved)
        {
            if (_copy is { } former && (await Task.Run(() => _file.ForgetKept(former.Text)).ConfigureAwait(true)).Succeeded)
            {
                _copy = null;
            }
            return;
        }
        // Le coffre introuvable ne peut rien garder ; et ce dont l'utilisateur s'est passé ne revient pas. Avant de quitter, une copie
        // déjà faite est relue : un autre poste a pu poser la sienne à sa place, ou la fiche disparaître.
        var wanted = WantedCopy(surface);
        if (_dropped || !(HasFailed || HasConflict || leaving) || _refusal is { Cause: RefusalCause.Unreachable } || (wanted == _copy && !leaving))
        {
            return;
        }
        var known = _copy?.Text;
        var asked = false;
        var kept = await Task.Run(() => _file.KeepApart(wanted.Text, wanted.Fingerprint, known, () => asked = !_dropped)).ConfigureAwait(true);
        if (_dropped)
        {
            return;
        }
        if (kept.Succeeded && asked)
        {
            _copy = wanted;
        }
        _isCopySure = kept is { Succeeded: true, Value: true };
    }

    /// <summary>
    /// Écarte mon texte : il va dans l'historique, et le coffre n'en garde plus de copie. Promis au coffre dès l'appel, avant tout ce
    /// qui l'attend déjà. L'issue, pour qui doit la dire.
    /// </summary>
    private Task<Outcome<Done>> DropAsync(IEditorSurface surface, bool mustKeep)
    {
        _dropped = true;
        return _file.LetGoAsync(WantedCopy(surface).Text, _copy?.Text, mustKeep);
    }

    /// <summary>Ce que la copie doit porter : mon texte tel qu'il irait au disque, et l'empreinte dont il est parti.</summary>
    private (string Text, string Fingerprint) WantedCopy(IEditorSurface surface) => (ToDisk(KnownText(surface)), _fingerprint);

    /// <summary>Le texte de cette fiche tel que l'application le connaît : celui du champ, ou celui qu'elle y a laissé.</summary>
    private string KnownText(IEditorSurface surface) => _left ?? Full(surface.Text);

    /// <summary>
    /// Mon dernier texte est gardé à part dans le coffre : il reviendra, et rien n'oblige à retenir la fermeture. Dans le doute (le
    /// champ n'a pas tout dit, le coffre n'est plus là, la fiche non plus), non.
    /// </summary>
    private bool IsKept(IEditorSurface surface) =>
        _isCopySure && _copy == WantedCopy(surface) && !_unanswered && surface.IsUpToDate && _refusal is not { Cause: RefusalCause.Unreachable };

    /// <summary>
    /// Avant de quitter l'écriture : vrai si tout est enregistré. Faux aussi si le champ n'a pas donné son dernier texte : il
    /// en tient peut-être un plus récent que celui enregistré. Un champ qui se tait n'est attendu qu'une fois par appel, et
    /// l'est de nouveau au suivant : lent, et non figé, il aura répondu.
    /// </summary>
    public async Task<bool> FinishAsync()
    {
        _saveTimer.Stop();
        _previewTimer.Stop();
        if (_surface is not { } surface)
        {
            return true;
        }
        _finishing++;
        bool synced;
        try
        {
            synced = await AskTextAsync(surface).ConfigureAwait(true);
            for (var attempt = 0; attempt < SaveAttempts && !IsSaved(surface) && !HasConflict; attempt++)
            {
                await SaveAsync().ConfigureAwait(true);
                synced = await AskTextAsync(surface).ConfigureAwait(true);
                if (HasFailed)
                {
                    // Un échec d'avant vient d'être retenté ; celui-ci attendra la prochaine demande, sans insister ici.
                    break;
                }
            }
        }
        finally
        {
            _finishing--;
            _waitedInVain = false;
        }
        _unanswered = !synced;
        if (synced && IsSaved(surface) && !HasConflict && _running is null)
        {
            TellSaved();
        }
        AskAgainUnless(synced);
        await SettleCopyAsync(leaving: true).ConfigureAwait(true);
        return synced && IsSaved(surface);
    }

    /// <summary>
    /// Demande au champ son dernier texte, et l'attend ; faux s'il ne l'a pas donné. Attendu une fois en vain pendant
    /// <see cref="FinishAsync"/>, il ne l'est plus jusqu'à la fin de l'appel : s'il a répondu entre-temps, son texte est là. Une
    /// fiche que l'on quitte l'attend toujours : elle n'aura pas d'autre occasion de prendre ses derniers mots.
    /// </summary>
    private async Task<bool> AskTextAsync(IEditorSurface surface)
    {
        if (_waitedInVain && !_released)
        {
            return surface.IsUpToDate;
        }
        var synced = await surface.SyncAsync().ConfigureAwait(true);
        _waitedInVain = !synced && _finishing > 0;
        return synced;
    }

    /// <summary>Le texte connu de ce champ est celui du disque, et aucune version n'attend d'y remplacer l'autre.</summary>
    private bool IsSaved(IEditorSurface surface) => !_mustWrite && Full(surface.Text) == _saved;

    /// <summary>
    /// Le texte est celui du disque : enregistré à l'instant, ou revenu à ce qu'il était. Un échec d'avant ne compte plus, et son
    /// message s'en va avec lui.
    /// </summary>
    private void TellSaved()
    {
        if (_refusal is { } refusal && Problem == refusal.Error)
        {
            Problem = null;
        }
        ForgetSilence();
        _refusal = null;
        State = SaveState.Saved;
    }

    /// <summary>
    /// Ce qui empêche le texte d'être enregistré, après <see cref="FinishAsync"/>, pour l'élément <paramref name="name"/> ; rien
    /// si tout l'est. Un texte refusé passe avant un champ muet : c'est lui qui manque au disque.
    /// </summary>
    internal Unsaved? Remaining(UnsavedKind kind, string name)
    {
        if (_surface is not { } surface)
        {
            return null;
        }
        var known = IsSaved(surface);
        if (known && !_unanswered)
        {
            return null;
        }
        var item = HasConflict ? new Unsaved(kind, name, UnsavedCause.Conflict)
            : !known && _refusal is { } refusal ? UnsavedCauses.Because(kind, name, refusal)
            : new Unsaved(kind, name, _unanswered ? UnsavedCause.Silent : UnsavedCause.Refused);
        return item with { IsKept = !known && IsKept(surface) };
    }

    /// <summary>Rend le clavier au texte.</summary>
    internal void FocusText() => _surface?.Focus();

    /// <summary>
    /// Le champ n'a pas donné son texte à temps : il l'enverra peut-être plus tard, sans autre frappe. L'enregistrement se
    /// redemande au bout du délai habituel, tant que l'éditeur est là.
    /// </summary>
    private void AskAgainUnless(bool synced)
    {
        if (!synced && !_released)
        {
            _saveTimer.Stop();
            _saveTimer.Start();
        }
    }

    /// <summary>Prépare le premier rendu, ou le refait.</summary>
    public async Task RefreshPreviewAsync()
    {
        if (_surface is not { } surface)
        {
            return;
        }
        var version = ++_previewVersion;
        await surface.SyncAsync().ConfigureAwait(true);
        var text = surface.Text;
        var reading = await Task.Run(() => SheetReading.Of(_sheet with { Body = text, Annotations = [] }, _file.ReadResource)).ConfigureAwait(true);
        if (version == _previewVersion)
        {
            Preview = reading;
        }
    }

    /// <summary>Le contenu d'une image du coffre, pour le texte mis en forme.</summary>
    public Outcome<byte[]> ReadResource(string path) => _file.ReadResource(path);

    /// <summary>Copie des images choisies à côté de la fiche et les insère.</summary>
    public async Task InsertImageFilesAsync(IReadOnlyList<string> paths, int? position = null)
    {
        ArgumentNullException.ThrowIfNull(paths);
        foreach (var path in paths)
        {
            var name = Path.GetFileName(path);
            try
            {
                if (new FileInfo(path).Length > MaximumImage)
                {
                    Problem = EditingText.ImageTooLarge(name);
                    continue;
                }
                var content = await File.ReadAllBytesAsync(path).ConfigureAwait(true);
                if (await InsertImageAsync(name, content, position).ConfigureAwait(true))
                {
                    position = null;
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Problem = exception.Message;
            }
        }
    }

    /// <summary>Copie une image à côté de la fiche et l'insère ; rend vrai si elle y est.</summary>
    public async Task<bool> InsertImageAsync(string name, byte[]? content, int? position = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (content is null)
        {
            Problem = EditingText.ImageTooLarge(name);
            return false;
        }
        var outcome = await Task.Run(() => _file.AddImage(name, content)).ConfigureAwait(true);
        if (!outcome.Succeeded)
        {
            Problem = outcome.Error;
            return false;
        }
        var alternative = Path.GetFileNameWithoutExtension(name).Replace("[", string.Empty, StringComparison.Ordinal).Replace("]", string.Empty, StringComparison.Ordinal);
        _surface?.InsertImage(outcome.Value, alternative, position);
        return true;
    }

    /// <summary>Les touches qui agissent sur le code, avant le champ : rend vrai si l'une d'elles est prise.</summary>
    public bool TakeKey(Key key, ModifierKeys modifiers)
    {
        if (TakeProposalKey(key, modifiers))
        {
            return true;
        }
        Action? action = (key, modifiers) switch
        {
            (Key.B, ModifierKeys.Control) => () => ToggleMark(InlineMark.Bold),
            (Key.I, ModifierKeys.Control) => () => ToggleMark(InlineMark.Italic),
            (Key.U, ModifierKeys.Control) => () => ToggleMark(InlineMark.Underline),
            (Key.L, ModifierKeys.Control) => () => SetAlign(TextAlign.Left),
            (Key.R, ModifierKeys.Control) => () => SetAlign(TextAlign.Right),
            (Key.J, ModifierKeys.Control) => () => SetAlign(TextAlign.Justify),
            (Key.S, ModifierKeys.Control) => () => _ = SaveAsync(),
            (Key.F3, ModifierKeys.Shift) => () => ChangeCaseTo(null),
            _ => null,
        };
        action?.Invoke();
        return action is not null;
    }

    /// <summary>Dit ce qui vient d'échouer.</summary>
    internal void Report(string problem) => Problem = problem;

    /// <summary>Amène un titre du plan en haut du texte.</summary>
    internal void GoToHeading(string title, int occurrence) => _surface?.GoToHeading(title, occurrence);

    private static string Normalize(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

    private IEditorSurface VisualOrFallback()
    {
        _visual ??= _visualProvider?.Invoke();
        return _visual ?? _source!;
    }

    private void Hook(IEditorSurface? surface, bool on)
    {
        if (surface is null)
        {
            return;
        }
        if (on)
        {
            surface.TextEdited += OnTextEdited;
            surface.ToolsChanged += OnToolsChanged;
            surface.LinkInputChanged += OnLinkInput;
            surface.LinkAsked += OnLinkAsked;
            surface.FormulaAsked += OnFormulaAsked;
            surface.DiagramAsked += OnDiagramAsked;
            surface.ExerciseSettingsAsked += OnExerciseSettingsAsked;
            surface.SaveAsked += OnSaveAsked;
            surface.ListKeyPressed += OnListKey;
            surface.Assistant = Assistant;
        }
        else
        {
            surface.TextEdited -= OnTextEdited;
            surface.ToolsChanged -= OnToolsChanged;
            surface.LinkInputChanged -= OnLinkInput;
            surface.LinkAsked -= OnLinkAsked;
            surface.FormulaAsked -= OnFormulaAsked;
            surface.DiagramAsked -= OnDiagramAsked;
            surface.ExerciseSettingsAsked -= OnExerciseSettingsAsked;
            surface.SaveAsked -= OnSaveAsked;
            surface.ListKeyPressed -= OnListKey;
            surface.Assistant = null;
        }
    }

    /// <summary>Le texte complet de la fiche : celui du champ, avec sa mise en page en tête si elle en a une.</summary>
    private string Full(string shown) => SheetPageLine.With(shown, _page);

    /// <summary>La mise en page écrite dans la fiche ; rien si elle suit celle de toutes les fiches.</summary>
    public PageLayout? OwnPage => _page;

    /// <summary>
    /// Écrit cette mise en page dans la fiche, en première ligne, ou l'en retire (rien) : elle s'enregistre comme une frappe,
    /// avec les mêmes conflits, et la suit sur tous les postes.
    /// </summary>
    public void SetOwnPage(PageLayout? layout)
    {
        if (layout == _page)
        {
            return;
        }
        _page = layout;
        _dropped = false;
        if (_surface is not null && !HasConflict)
        {
            State = SaveState.Modified;
            _ = SaveAsync();
        }
    }

    private string ToDisk(string text) => _crlf ? text.Replace("\n", "\r\n", StringComparison.Ordinal) : text;

    private async Task SaveLoopAsync()
    {
        try
        {
            bool synced;
            do
            {
                _again = false;
                synced = true;
                string current;
                var asked = _surface!;
                if (_left is { } left)
                {
                    // Parti du champ partagé : le texte qu'il y avait laissé, pas celui de la fiche qui l'occupe.
                    current = left;
                }
                else if ((synced = await AskTextAsync(asked).ConfigureAwait(true)) || !_released)
                {
                    // Le texte du champ à qui il a été demandé : revenue entre-temps sur la fiche, elle en a un autre.
                    current = Full(asked.Text);
                }
                else
                {
                    // Le texte mis en forme s'est arrêté avant de donner sa dernière frappe : rien n'est marqué enregistré.
                    Problem = EditingText.VisualStoppedEarly;
                    State = SaveState.Modified;
                    return;
                }
                if (HasConflict)
                {
                    return;
                }
                if (current == _saved && !_mustWrite)
                {
                    // Rien de neuf dans ce texte ; une modification arrivée depuis a pu redemander un enregistrement.
                    continue;
                }
                State = SaveState.Saving;
                var (fingerprint, session, written) = (_fingerprint, _session, ToDisk(current));
                var outcome = await Task.Run(() => _file.Save(written, fingerprint, session)).ConfigureAwait(true);
                if (Refusal.Of(outcome) is { } refused)
                {
                    _refusal = refused;
                    _unanswered = !synced;
                    Problem = refused.Error;
                    State = SaveState.Failed;
                    return;
                }
                _refusal = null;
                if (outcome.Value is SaveConflict conflict)
                {
                    // Le disque a encore changé : « Garder ma version » n'est pas fait, et vaut jusqu'au prochain choix.
                    _conflict = conflict;
                    ConflictMessage = EditingText.ConflictMessage;
                    State = SaveState.Conflict;
                    return;
                }
                _fingerprint = ((SheetSaved)outcome.Value).Fingerprint;
                _saved = current;
                _mustWrite = false;
                HasChanged = true;
                // L'éditeur arrêté reste dit après l'enregistrement de ce qu'il avait rendu : il reste la fin à relire.
                if (Problem is not (EditingText.VisualStopped or EditingText.VisualStoppedEarly))
                {
                    Problem = null;
                }
            }
            while (_again);
            _unanswered = !synced;
            if (synced && IsSaved(_surface!))
            {
                TellSaved();
            }
            else
            {
                State = SaveState.Modified;
            }
            AskAgainUnless(synced);
        }
        finally
        {
            _running = null;
        }
    }

    /// <summary>« Garder ma version » : celle du disque va d'abord dans l'historique, comme à chaque session.</summary>
    [RelayCommand]
    private async Task KeepMineAsync()
    {
        if (_conflict is not { } conflict)
        {
            return;
        }
        ConflictRows = null;
        _fingerprint = conflict.DiskFingerprint;
        _conflict = null;
        _mustWrite = true;
        _dropped = false;
        State = SaveState.Modified;
        await SaveAsync().ConfigureAwait(true);
        _surface?.Focus();
    }

    /// <summary>
    /// « Recharger la version du disque » : mon texte va d'abord dans l'historique, tel que l'application le connaît. Si le
    /// champ n'a pas donné ses derniers mots, ils n'y sont pas ; le choix est fait, et la version du disque se charge quand même.
    /// </summary>
    [RelayCommand]
    private async Task ReloadDiskAsync()
    {
        if (_conflict is not { } conflict || _surface is not { } surface)
        {
            return;
        }
        ConflictRows = null;
        await surface.SyncAsync().ConfigureAwait(true);
        var kept = await DropAsync(surface, mustKeep: true).ConfigureAwait(true);
        if (!kept.Succeeded)
        {
            _dropped = false;
            Problem = kept.Error;
            return;
        }
        _fingerprint = conflict.DiskFingerprint;
        _saved = Normalize(conflict.DiskBody);
        _page = SheetPageLine.Read(_saved);
        _conflict = null;
        _copy = null;
        TakeDisk();
        surface.ReplaceAll(SheetPageLine.Without(_saved));
        State = SaveState.Saved;
        HasChanged = true;
        Problem = null;
        surface.Focus();
        await RefreshPreviewAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// kyfRev se ferme sur un conflit sans qu'on ait choisi : mon texte, tel que l'application le connaît, va dans l'historique de la
    /// fiche, qui garde la version du disque. Rien ne change ici, où le conflit reste à trancher si l'on revient. Le refus du coffre
    /// si cela n'a pas pu se faire ; rien sinon. Sans conflit, l'utilisateur part sans son texte : il va aussi dans l'historique, si
    /// le coffre peut l'y mettre, et rien de ce qui en était gardé, ou allait l'être, ne revient. Personne ne l'attend : le coffre
    /// le fait dès qu'il est libre, et aucun refus n'est rendu.
    /// </summary>
    internal async Task<Refusal?> SetMineAsideAsync()
    {
        if (_surface is not { } surface)
        {
            return null;
        }
        if (_conflict is null)
        {
            // Hors du coffre, il n'y a pas d'historique, et rien n'est gardé à part.
            if (_file.Versions is not null && (_mustWrite || KnownText(surface) != _saved))
            {
                _ = DropAsync(surface, mustKeep: false);
                _copy = null;
            }
            return null;
        }
        // Dès maintenant : une copie qui attendait son tour ne doit pas s'écrire pendant que le champ répond.
        _dropped = true;
        await surface.SyncAsync().ConfigureAwait(true);
        var refused = Refusal.Of(await DropAsync(surface, mustKeep: true).ConfigureAwait(true));
        if (refused is null)
        {
            _copy = null;
        }
        else
        {
            _dropped = false;
        }
        return refused;
    }

    /// <summary>Le texte du disque prend la place du mien : plus rien de ce que j'écrivais n'attend de le remplacer.</summary>
    private void TakeDisk()
    {
        _mustWrite = false;
        _refusal = null;
        _unanswered = false;
    }

    /// <summary>
    /// La synchronisation a changé la fiche sur le disque (un autre poste). Sans changement ici depuis le dernier
    /// enregistrement, le texte du disque la remplace ; avec, c'est le conflit habituel : comparer, garder ma version, ou
    /// recharger celle du disque. Rien si le disque dit ce que cet éditeur vient d'écrire, ou si un conflit attend déjà.
    /// </summary>
    /// <param name="body">Le texte du disque.</param>
    /// <param name="fingerprint">Son empreinte.</param>
    /// <returns>Vrai si le texte du disque a été repris, faux s'il fait un conflit, rien s'il n'y avait rien à faire.</returns>
    public async Task<bool?> DiskChangedAsync(string body, string fingerprint)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(fingerprint);
        // Un enregistrement en cours finit d'abord : ce qu'il écrit est ce que ce poste a fait, pas un changement d'ailleurs.
        if (_running is { } running)
        {
            await running.ConfigureAwait(true);
        }
        if (fingerprint == _fingerprint || HasConflict || _released || _surface is not { } surface)
        {
            return null;
        }
        var synced = await surface.SyncAsync().ConfigureAwait(true);
        if (fingerprint == _fingerprint || HasConflict)
        {
            return null;
        }
        if (!synced || !IsSaved(surface))
        {
            _saveTimer.Stop();
            _conflict = new SaveConflict(fingerprint, body);
            ConflictMessage = EditingText.ConflictMessage;
            State = SaveState.Conflict;
            await SettleCopyAsync().ConfigureAwait(true);
            return false;
        }
        _saveTimer.Stop();
        _fingerprint = fingerprint;
        _saved = Normalize(body);
        _page = SheetPageLine.Read(_saved);
        TakeDisk();
        surface.ReplaceAll(SheetPageLine.Without(_saved));
        State = SaveState.Saved;
        HasChanged = true;
        Problem = null;
        await SettleCopyAsync().ConfigureAwait(true);
        await RefreshPreviewAsync().ConfigureAwait(true);
        return true;
    }

    /// <summary>Après un échec, réessaie d'enregistrer.</summary>
    [RelayCommand]
    private async Task RetryAsync()
    {
        _dropped = false;
        Problem = null;
        State = SaveState.Modified;
        await SaveAsync().ConfigureAwait(true);
    }

    /// <summary>Referme le refus affiché.</summary>
    [RelayCommand]
    private void DismissProblem() => Problem = null;

    /// <summary>Annule le dernier geste.</summary>
    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo()
    {
        _surface?.Undo();
        _surface?.Focus();
    }

    private bool CanUndo() => Tools?.CanUndo == true;

    /// <summary>Rétablit le dernier geste annulé.</summary>
    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo()
    {
        _surface?.Redo();
        _surface?.Focus();
    }

    private bool CanRedo() => Tools?.CanRedo == true;

    /// <summary>Met en forme la sélection, ou retire sa mise en forme.</summary>
    [RelayCommand]
    private void ToggleMark(InlineMark mark)
    {
        _surface?.ToggleMark(mark);
        // Le clavier revient au texte, à l'endroit où il était : on continue de taper sans recliquer.
        _surface?.Focus();
    }

    /// <summary>Donne un niveau de titre aux lignes de la sélection ; 0 en refait du texte.</summary>
    [RelayCommand]
    private void SetHeading(int level)
    {
        _surface?.SetHeading(level);
        _surface?.Focus();
    }

    /// <summary>Met les lignes de la sélection en liste, ou les en sort.</summary>
    [RelayCommand]
    private void ToggleList(ListKind kind)
    {
        _surface?.ToggleList(kind);
        _surface?.Focus();
    }

    /// <summary>Met les lignes de la sélection en citation, ou les en sort.</summary>
    [RelayCommand]
    private void ToggleQuote()
    {
        _surface?.ToggleQuote();
        _surface?.Focus();
    }

    /// <summary>
    /// « À réviser dans l'ordre » (rangée 33C) : la liste numérotée du curseur se révise élément par élément, ou plus ;
    /// la ligne <c>&lt;!-- kyfrev liste ordre --&gt;</c> se pose ou se retire au-dessus d'elle.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanToggleInOrder))]
    private void ToggleInOrder()
    {
        _surface?.ToggleInOrder();
        _surface?.Focus();
    }

    /// <summary>Le curseur est dans une liste numérotée qui peut se réviser dans l'ordre.</summary>
    private bool CanToggleInOrder() => Tools?.InOrder is not null;

    /// <summary>Pose une couleur sur la sélection, écrite <c>#rrggbb</c> ; rien : celle du thème.</summary>
    [RelayCommand]
    private void SetColor(string? color)
    {
        _surface?.SetColor(color);
        _surface?.Focus();
    }

    /// <summary>Pose une taille sur la sélection, en points.</summary>
    [RelayCommand]
    private void SetFontSize(int points)
    {
        _surface?.SetFontSize(FontSizes.Style(points, Tools?.Heading ?? 0));
        _surface?.Focus();
    }

    /// <summary>Passe à la taille suivante de la liste, vers le haut ou vers le bas.</summary>
    [RelayCommand]
    private void StepFontSize(int direction) => SetFontSize(FontSizes.Step(Tools?.Size, direction, Tools?.Heading ?? 0));

    /// <summary>Aligne les blocs de la sélection.</summary>
    [RelayCommand]
    private void SetAlign(TextAlign align)
    {
        _surface?.SetAlign(align);
        _surface?.Focus();
    }

    /// <summary>Change la casse de la sélection, ou du mot sous le curseur.</summary>
    [RelayCommand]
    private void ChangeCase(CaseStyle style) => ChangeCaseTo(style);

    /// <summary>Insère un tableau vide.</summary>
    [RelayCommand]
    private void InsertTable(TableSize size) => _surface?.InsertTable(size.Rows, size.Columns);

    /// <summary>Change l'apparence du tableau : <c>nom</c>, ou <c>nom=valeur</c> (<c>theme=foret</c>, <c>aligner=center</c>…).</summary>
    [RelayCommand]
    private void ChangeTable(string change)
    {
        ArgumentNullException.ThrowIfNull(change);
        var equal = change.IndexOf('=', StringComparison.Ordinal);
        _surface?.SetTableLook(equal < 0 ? change : change[..equal], equal < 0 ? null : change[(equal + 1)..]);
    }

    /// <summary>
    /// Change l'apparence de l'image choisie : <c>nom</c>, ou <c>nom=valeur</c> (<c>width=50</c>, <c>align=centre</c>,
    /// <c>crop=</c>, <c>reset</c>…).
    /// </summary>
    [RelayCommand]
    private void ChangeImage(string change)
    {
        ArgumentNullException.ThrowIfNull(change);
        var equal = change.IndexOf('=', StringComparison.Ordinal);
        _surface?.SetImageLook(equal < 0 ? change : change[..equal], equal < 0 ? null : change[(equal + 1)..]);
    }

    /// <summary>Élargit ou rétrécit l'image choisie de quelques points ; partie de sa taille d'origine, elle est prise à toute la largeur.</summary>
    [RelayCommand]
    private void NudgeImageWidth(string step)
    {
        if (Tools?.Image is { Editable: true } image && int.TryParse(step, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var points))
        {
            var width = Math.Clamp((image.Width ?? KyfRev.Rendering.ImageLooks.MaximumWidth) + points, KyfRev.Rendering.ImageLooks.MinimumWidth, KyfRev.Rendering.ImageLooks.MaximumWidth);
            _surface?.SetImageLook("width", width.ToString(CultureInfo.InvariantCulture));
        }
    }

    /// <summary>« Masquer des zones… » sur l'image choisie.</summary>
    [RelayCommand]
    private void MaskImage() => AskImageDialog(crop: false);

    /// <summary>
    /// « Rogner » sur l'image choisie : à sa place dans la fiche (rangée 36A) ; une seconde fois, le cadre est gardé. Ce qui
    /// ne sait pas rogner sur place ouvre la fenêtre « Rogner l'image ».
    /// </summary>
    [RelayCommand]
    private void CropImage()
    {
        if (IsCropping)
        {
            _surface?.Crop("keep", null);
        }
        else if (Tools?.Image is { Editable: true } && _surface?.Crop("start", null) != true)
        {
            AskImageDialog(crop: true);
        }
    }

    /// <summary>Garde le cadre tracé : l'image se montre rognée (Entrée).</summary>
    [RelayCommand]
    private void KeepCrop() => _surface?.Crop("keep", null);

    /// <summary>Rend l'image d'avant (Échap).</summary>
    [RelayCommand]
    private void CancelCrop() => _surface?.Crop("cancel", null);

    /// <summary>Pendant le rognage : le cadre reprend toute l'image ; il reste à le garder.</summary>
    [RelayCommand]
    private void WholeCrop() => _surface?.Crop("whole", null);

    /// <summary>Impose des proportions au cadre : <c>libre</c>, <c>carre</c>, <c>4:3</c>, <c>16:9</c> ou <c>origine</c>.</summary>
    [RelayCommand]
    private void SetCropRatio(string ratio) => _surface?.Crop("ratio", ratio);

    private void AskImageDialog(bool crop)
    {
        if (Tools?.Image is { Editable: true } image && VisualEditor.VaultPathOf(image.Address) is { } path)
        {
            ImageDialogAsked?.Invoke(this, new ImageMasksQuestion(image.Position, path, image.Title) { Crop = crop });
        }
    }

    /// <summary>Crée un bloc de code, ou change le langage de celui où est le curseur.</summary>
    [RelayCommand]
    private void InsertCode(string language) => _surface?.InsertCode(language);

    /// <summary>Ouvre l'historique : d'abord ce qui est tapé, pour comparer au vrai texte actuel.</summary>
    [RelayCommand]
    private async Task OpenHistoryAsync()
    {
        if (_surface is not { } surface)
        {
            return;
        }
        if (_file.Versions is not { } versions)
        {
            // Hors du coffre, il n'y a pas d'historique : il vit dans le coffre.
            Problem = EditingText.NoHistoryOutside;
            return;
        }
        await surface.SyncAsync().ConfigureAwait(true);
        var history = new VersionsViewModel(versions, SheetId, Full(surface.Text), RestoreVersionAsync);
        history.Closed += (_, _) => CloseHistory();
        History = history;
    }

    /// <summary>Referme l'historique.</summary>
    [RelayCommand]
    private void CloseHistory()
    {
        History = null;
        _surface?.Focus();
    }

    /// <summary>Remet une version : ce qui est tapé s'enregistre d'abord, et le texte actuel va dans l'historique.</summary>
    private async Task<bool> RestoreVersionAsync(string name, string body)
    {
        if (_surface is not { } surface)
        {
            return false;
        }
        if (!await FinishAsync().ConfigureAwait(true) || HasConflict || HasFailed)
        {
            return false;
        }
        var fingerprint = _fingerprint;
        var restored = await Task.Run(() => _file.RestoreVersion(name, fingerprint)).ConfigureAwait(true);
        if (!restored.Succeeded)
        {
            Problem = restored.Error;
            State = SaveState.Failed;
            return false;
        }
        if (restored.Value is SaveConflict conflict)
        {
            _conflict = conflict;
            ConflictMessage = EditingText.ConflictMessage;
            State = SaveState.Conflict;
            return false;
        }
        _fingerprint = ((SheetSaved)restored.Value).Fingerprint;
        _saved = Normalize(body);
        _page = SheetPageLine.Read(_saved);
        TakeDisk();
        surface.ReplaceAll(SheetPageLine.Without(_saved));
        State = SaveState.Saved;
        HasChanged = true;
        Problem = null;
        await RefreshPreviewAsync().ConfigureAwait(true);
        return true;
    }

    /// <summary>Montre la version du disque en face de la mienne, ou referme la comparaison.</summary>
    [RelayCommand]
    private async Task CompareConflictAsync()
    {
        if (IsComparingConflict)
        {
            ConflictRows = null;
            return;
        }
        if (_conflict is { } conflict && _surface is { } surface)
        {
            await surface.SyncAsync().ConfigureAwait(true);
            ConflictRows = TextDiff.Rows(Normalize(conflict.DiskBody), Full(surface.Text));
        }
    }

    /// <summary>Ouvre la galerie.</summary>
    [RelayCommand]
    private void OpenGallery(GalleryKind kind) => Gallery = DiagramGalleryViewModel.For(kind);

    /// <summary>Ferme la galerie, et passe à l'éditeur du modèle choisi, si l'utilisateur le veut.</summary>
    [RelayCommand]
    private void AnswerGallery(bool accepted)
    {
        var chosen = Gallery?.SelectedItem;
        Gallery = null;
        if (accepted && chosen is not null)
        {
            DiagramEditor = DiagramEditorViewModel.For(chosen.Id, chosen.Sample, null);
            return;
        }
        _surface?.Focus();
    }

    /// <summary>Ouvre l'insertion d'un schéma réseau.</summary>
    [RelayCommand]
    private async Task OpenNetworkChoiceAsync()
    {
        if (Environment.Schemas?.Invoke() is { IsActive: true } schemas)
        {
            var choice = new NetworkChoiceViewModel(schemas);
            await choice.LoadAsync().ConfigureAwait(true);
            NetworkChoice = choice;
        }
    }

    /// <summary>Insère le schéma choisi dans la fiche ; un nouveau s'ouvre aussitôt dans son éditeur.</summary>
    [RelayCommand]
    private async Task AnswerNetworkChoiceAsync(bool accepted)
    {
        if (NetworkChoice is not { } choice)
        {
            return;
        }
        if (!accepted)
        {
            NetworkChoice = null;
            _surface?.Focus();
            return;
        }
        if (await choice.ChooseAsync().ConfigureAwait(true) is not { } id)
        {
            return;
        }
        NetworkChoice = null;
        _surface?.InsertDiagram(NetworkBlock.Language, NetworkBlock.Reference(id), null);
        _surface?.Focus();
        if (choice.OpensEditor)
        {
            await SaveAsync().ConfigureAwait(true);
            Environment.Schemas?.Invoke()?.Open(id);
        }
    }

    /// <summary>Ferme l'éditeur de hiérarchie, et écrit ce qui y est composé, si l'utilisateur le veut.</summary>
    [RelayCommand]
    private void AnswerDiagramEditor(bool accepted)
    {
        var editor = DiagramEditor;
        DiagramEditor = null;
        if (accepted && editor?.Source() is { } source)
        {
            _surface?.InsertDiagram(source.Info, source.Code, editor.Position);
        }
        _surface?.Focus();
    }

    /// <summary>Insère une ligne horizontale.</summary>
    [RelayCommand]
    private void InsertRule() => _surface?.InsertRule();

    /// <summary>Insère un saut de page (« blank » : une page blanche) là où est le curseur.</summary>
    [RelayCommand]
    private void InsertPageBreak(string? kind)
    {
        _surface?.InsertPageBreak(kind == "blank");
        _surface?.Focus();
    }

    /// <summary>Demande une formule : une saisie dans le texte mis en forme, des signes dans le code.</summary>
    [RelayCommand]
    private void AskFormula() => _surface?.AskFormula();

    /// <summary>Reprend un exemple de formule.</summary>
    [RelayCommand]
    private void UseFormulaExample(string example) => FormulaTex = example;

    /// <summary>Insère la formule saisie.</summary>
    [RelayCommand]
    private void AnswerFormula(bool confirmed)
    {
        IsFormulaOpen = false;
        if (confirmed && FormulaTex.Trim().Length > 0)
        {
            _surface?.InsertFormula(FormulaTex.Trim(), FormulaBlock, _formulaPosition);
        }
        else
        {
            _surface?.Focus();
        }
    }

    /// <summary>Ouvre la saisie d'un lien, le texte sélectionné comme libellé.</summary>
    [RelayCommand]
    private void StartLink() => _surface?.AskLink();

    /// <summary>Insère le lien saisi.</summary>
    [RelayCommand]
    private void AnswerLink(bool confirmed)
    {
        IsLinkOpen = false;
        var address = LinkAddress.Trim();
        if (confirmed && address.Length > 0)
        {
            _surface?.InsertLink(LinkLabel.Trim().Length > 0 ? LinkLabel.Trim() : address, address);
        }
        else
        {
            _surface?.Focus();
        }
    }

    /// <summary>Choisit une fiche de la liste : la saisie « [[… » devient un lien ordinaire.</summary>
    [RelayCommand]
    private void ChooseProposal(VaultSheet sheet)
    {
        if (_surface is { } surface && _inputStart is not null)
        {
            surface.InsertSheetLink(sheet.Title, SheetLinks.AddressOf(Folder, sheet.Path));
            surface.Focus();
        }
    }

    private void ChangeCaseTo(CaseStyle? style)
    {
        _surface?.ChangeCase(style);
        _surface?.Focus();
    }

    private void OnTextEdited(object? sender, EventArgs e)
    {
        _dropped = false;
        if (!HasConflict)
        {
            State = SaveState.Modified;
        }
        _saveTimer.Stop();
        _saveTimer.Start();
        _previewTimer.Stop();
        _previewTimer.Start();
    }

    private void OnToolsChanged(object? sender, EditorTools tools)
    {
        Tools = tools;
        // L'exercice n'est plus choisi : son tiroir se referme, et ne se rouvre pas seul sur le prochain.
        if (tools.Exercise is null)
        {
            IsExerciseDrawerOpen = false;
        }
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        ToggleInOrderCommand.NotifyCanExecuteChanged();
    }

    private void OnSaveAsked(object? sender, EventArgs e) => _ = SaveAsync();

    private void OnListKey(object? sender, Key key) => TakeProposalKey(key, ModifierKeys.None);

    private void OnLinkAsked(object? sender, LinkQuestion question)
    {
        LinkLabel = question.Label;
        LinkAddress = question.Address;
        IsLinkOpen = true;
    }

    private void OnDiagramAsked(object? sender, DiagramQuestion question)
    {
        if (question.Info.Trim() == NetworkBlock.Language)
        {
            if (NetworkBlock.ReferenceOf(question.Code) is { } schema)
            {
                _ = SaveAsync();
                Environment.Schemas?.Invoke()?.Open(schema);
            }
            return;
        }
        if (DiagramEditorViewModel.ForExisting(question.Info, question.Code, question.Position) is { } editor)
        {
            DiagramEditor = editor;
            return;
        }
        // Écrit ou retouché à la main : il reste dans son code, qui ne doit pas être écrasé.
        _surface?.ShowDrawingCode(question.Position);
    }

    private void OnFormulaAsked(object? sender, FormulaQuestion question)
    {
        FormulaTex = question.Tex;
        FormulaBlock = question.Block;
        _formulaPosition = question.Position;
        IsFormulaOpen = true;
    }

    /// <summary>La liste des fiches s'ouvre sur une saisie « [[… », et se tient fermée après Échap.</summary>
    private void OnLinkInput(object? sender, LinkInput? input)
    {
        if (input?.Start != _dismissedAt)
        {
            _dismissedAt = null;
        }
        if (input is null || input.Start == _dismissedAt)
        {
            CloseProposals();
            return;
        }
        _inputStart = input.Start;
        _inputQuery = input.Query;
        if (_known is null)
        {
            _ = LoadKnownAsync();
            return;
        }
        ShowProposals();
    }

    private void ShowProposals()
    {
        Proposals = SheetLinks.Propose(_known!, _inputQuery, SheetId);
        if (ActiveProposal is null || !Proposals.Contains(ActiveProposal))
        {
            ActiveProposal = Proposals.Count > 0 ? Proposals[0] : null;
        }
        _surface?.SetProposalsOpen(HasProposals);
    }

    private async Task LoadKnownAsync()
    {
        if (_loadingKnown)
        {
            return;
        }
        _loadingKnown = true;
        var listed = await Task.Run(_file.Sheets).ConfigureAwait(true);
        _known = listed.Succeeded ? listed.Value : [];
        _loadingKnown = false;
        if (_inputStart is not null)
        {
            ShowProposals();
        }
    }

    private void CloseProposals()
    {
        _inputStart = null;
        Proposals = [];
        ActiveProposal = null;
        _surface?.SetProposalsOpen(false);
    }

    private bool TakeProposalKey(Key key, ModifierKeys modifiers)
    {
        if (_inputStart is not { } start || modifiers != ModifierKeys.None)
        {
            return false;
        }
        if (key == Key.Escape)
        {
            _dismissedAt = start;
            CloseProposals();
            return true;
        }
        if (Proposals.Count == 0)
        {
            return false;
        }
        var index = ActiveProposal is null ? 0 : Math.Max(0, IndexOf(ActiveProposal));
        switch (key)
        {
            case Key.Down:
                ActiveProposal = Proposals[(index + 1) % Proposals.Count];
                return true;
            case Key.Up:
                ActiveProposal = Proposals[(index - 1 + Proposals.Count) % Proposals.Count];
                return true;
            case Key.Enter or Key.Tab:
                ChooseProposal(Proposals[index]);
                return true;
            default:
                return false;
        }
    }

    private int IndexOf(VaultSheet sheet)
    {
        for (var i = 0; i < Proposals.Count; i++)
        {
            if (Proposals[i] == sheet)
            {
                return i;
            }
        }
        return -1;
    }
}
