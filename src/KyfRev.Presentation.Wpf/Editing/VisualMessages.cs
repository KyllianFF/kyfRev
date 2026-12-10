using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KyfRev.Presentation.Wpf.Editing;

/// <summary>Ce que l'application demande à l'éditeur visuel.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(LoadRequest), "load")]
[JsonDerivedType(typeof(ThemeRequest), "theme")]
[JsonDerivedType(typeof(SyncRequest), "sync")]
[JsonDerivedType(typeof(MarkRequest), "mark")]
[JsonDerivedType(typeof(HeadingRequest), "heading")]
[JsonDerivedType(typeof(ListRequest), "list")]
[JsonDerivedType(typeof(QuoteRequest), "quote")]
[JsonDerivedType(typeof(InOrderRequest), "inOrder")]
[JsonDerivedType(typeof(CaseRequest), "case")]
[JsonDerivedType(typeof(TableRequest), "table")]
[JsonDerivedType(typeof(TableActionRequest), "tableAction")]
[JsonDerivedType(typeof(TableLookRequest), "tableLook")]
[JsonDerivedType(typeof(ImageLookRequest), "imageLook")]
[JsonDerivedType(typeof(CodeRequest), "code")]
[JsonDerivedType(typeof(RuleRequest), "rule")]
[JsonDerivedType(typeof(AskFormulaRequest), "askFormula")]
[JsonDerivedType(typeof(FormulaRequest), "formula")]
[JsonDerivedType(typeof(AskLinkRequest), "askLink")]
[JsonDerivedType(typeof(LinkRequest), "link")]
[JsonDerivedType(typeof(UnlinkRequest), "unlink")]
[JsonDerivedType(typeof(ClearFormatRequest), "clearFormat")]
[JsonDerivedType(typeof(ColorRequest), "color")]
[JsonDerivedType(typeof(SizeRequest), "size")]
[JsonDerivedType(typeof(AlignRequest), "align")]
[JsonDerivedType(typeof(ImageRequest), "image")]
[JsonDerivedType(typeof(SheetLinkRequest), "sheetLink")]
[JsonDerivedType(typeof(ReplaceWordRequest), "replaceWord")]
[JsonDerivedType(typeof(ReplaceExcerptRequest), "replaceExcerpt")]
[JsonDerivedType(typeof(UndoRequest), "undo")]
[JsonDerivedType(typeof(RedoRequest), "redo")]
[JsonDerivedType(typeof(FocusRequest), "focus")]
[JsonDerivedType(typeof(GoToHeadingRequest), "goToHeading")]
[JsonDerivedType(typeof(GoToAnchorRequest), "goToAnchor")]
[JsonDerivedType(typeof(AskAnchorRequest), "askAnchor")]
[JsonDerivedType(typeof(VeilRequest), "veil")]
[JsonDerivedType(typeof(UnveilRequest), "unveil")]
[JsonDerivedType(typeof(ClipboardRequest), "clipboard")]
[JsonDerivedType(typeof(ListOpenRequest), "listOpen")]
[JsonDerivedType(typeof(InsertDiagramRequest), "insertDiagram")]
[JsonDerivedType(typeof(DiagramRequest), "diagram")]
[JsonDerivedType(typeof(DeleteBlockRequest), "deleteBlock")]
[JsonDerivedType(typeof(ShowBlockCodeRequest), "showBlockCode")]
[JsonDerivedType(typeof(SetImageTitleRequest), "setImageTitle")]
[JsonDerivedType(typeof(PageRequest), "page")]
[JsonDerivedType(typeof(PageBreakRequest), "pageBreak")]
[JsonDerivedType(typeof(PaperRequest), "paper")]
[JsonDerivedType(typeof(GoToPageRequest), "goToPage")]
[JsonDerivedType(typeof(CropRequest), "crop")]
[JsonDerivedType(typeof(InsertExerciseRequest), "insertExercise")]
[JsonDerivedType(typeof(ExerciseRequest), "exercise")]
internal abstract record EditorRequest;

/// <summary>Ouvre ce Markdown : rien à enregistrer, rien à annuler.</summary>
internal sealed record LoadRequest(string Text, string Folder, IReadOnlyList<string> Drawn) : EditorRequest;

/// <summary>Les couleurs du thème, en variables CSS.</summary>
internal sealed record ThemeRequest(IReadOnlyDictionary<string, string> Variables) : EditorRequest;

/// <summary>Demande le Markdown du moment, tout de suite.</summary>
internal sealed record SyncRequest(int Id) : EditorRequest;

/// <summary>Met en forme la sélection, ou retire sa mise en forme.</summary>
internal sealed record MarkRequest(InlineMark Mark) : EditorRequest;

/// <summary>Donne un niveau de titre ; 0 en refait du texte.</summary>
internal sealed record HeadingRequest(int Level) : EditorRequest;

/// <summary>Met en liste, ou en sort.</summary>
internal sealed record ListRequest(ListKind List) : EditorRequest;

/// <summary>Met en citation, ou en sort.</summary>
internal sealed record QuoteRequest : EditorRequest;

/// <summary>Pose ou retire « à réviser dans l'ordre » sur la liste numérotée du curseur (rangée 33C).</summary>
internal sealed record InOrderRequest : EditorRequest;

/// <summary>Change la casse ; sans style, la suivante.</summary>
internal sealed record CaseRequest(CaseStyle? Style) : EditorRequest;

/// <summary>Insère un tableau.</summary>
internal sealed record TableRequest(int Rows, int Columns) : EditorRequest;

/// <summary>Ajoute ou retire une ligne, une colonne, le tableau.</summary>
internal sealed record TableActionRequest(string Action) : EditorRequest;

/// <summary>
/// Change l'apparence du tableau où est le curseur, ou sa colonne : <c>enteteLigne</c>, <c>enteteColonne</c>, <c>total</c>
/// et <c>reviser</c> s'inversent ; <c>bandes</c>, <c>traits</c>, <c>theme</c>, <c>largeur</c> et <c>aligner</c> prennent
/// la valeur donnée ; <c>trier</c> range les lignes selon la colonne.
/// </summary>
internal sealed record TableLookRequest(string Change, string? Value) : EditorRequest;

/// <summary>
/// Change l'apparence de l'image choisie : « width » (pourcentage du texte ; sans valeur, sa taille d'origine), « align »
/// (fil, gauche, centre, droite), « crop » (x,y,largeur,hauteur en pourcentages ; sans valeur, l'image entière), « reset »
/// (tout sauf les masques) ou « alt » (sa description).
/// </summary>
internal sealed record ImageLookRequest(string Change, string? Value) : EditorRequest;

/// <summary>Crée un bloc de code, ou change le langage de celui où est le curseur.</summary>
internal sealed record CodeRequest(string Language) : EditorRequest;

/// <summary>Insère une ligne horizontale.</summary>
internal sealed record RuleRequest : EditorRequest;

/// <summary>Demande la formule sélectionnée, pour ouvrir sa saisie.</summary>
internal sealed record AskFormulaRequest : EditorRequest;

/// <summary>Insère une formule, ou remplace celle de cette position.</summary>
internal sealed record FormulaRequest(string Tex, bool Block, int? Position) : EditorRequest;

/// <summary>Demande le lien du curseur, pour ouvrir sa saisie.</summary>
internal sealed record AskLinkRequest : EditorRequest;

/// <summary>Crée ou modifie un lien.</summary>
internal sealed record LinkRequest(string Label, string Address) : EditorRequest;

/// <summary>Retire le lien du curseur.</summary>
internal sealed record UnlinkRequest : EditorRequest;

/// <summary>Efface la mise en forme de la sélection.</summary>
internal sealed record ClearFormatRequest : EditorRequest;

/// <summary>Pose une couleur sur la sélection, écrite <c>#rrggbb</c> ; rien : celle du thème.</summary>
internal sealed record ColorRequest(string? Color) : EditorRequest;

/// <summary>Pose une taille sur la sélection, écrite <c>1.25em</c> ; rien : la taille normale.</summary>
internal sealed record SizeRequest(string? Size) : EditorRequest;

/// <summary>Aligne les blocs de la sélection.</summary>
internal sealed record AlignRequest(TextAlign Align) : EditorRequest;

/// <summary>Insère une image du coffre.</summary>
internal sealed record ImageRequest(string Link, string Alternative, int? Position) : EditorRequest;

/// <summary>Remplace la saisie « [[… » par un lien vers une fiche.</summary>
internal sealed record SheetLinkRequest(string Label, string Address) : EditorRequest;

/// <summary>Remplace une étendue par un mot, comme une frappe.</summary>
internal sealed record ReplaceWordRequest(int Start, int End, string Text) : EditorRequest;

/// <summary>
/// Remplace un extrait de Markdown par un autre, d'un seul geste que Ctrl+Z annule. La page répond <see cref="ExcerptEvent"/>.
/// </summary>
internal sealed record ReplaceExcerptRequest(int Id, string Excerpt, string Text) : EditorRequest;

/// <summary>Annule le dernier geste.</summary>
internal sealed record UndoRequest : EditorRequest;

/// <summary>Rétablit le dernier geste annulé.</summary>
internal sealed record RedoRequest : EditorRequest;

/// <summary>Rend le focus au texte.</summary>
internal sealed record FocusRequest : EditorRequest;

/// <summary>Amène un titre en haut de la vue.</summary>
internal sealed record GoToHeadingRequest(string Title, int Occurrence) : EditorRequest;

/// <summary>
/// Met d'un coup le bloc de texte de l'ancre (la clé de son texte, son rang parmi ceux de même clé, son rang parmi tous) à
/// <paramref name="Offset"/> pixels de la page sous le haut de la vue : la lecture qu'on quitte l'avait là. La page répond
/// <see cref="AnchoredEvent"/>.
/// </summary>
internal sealed record GoToAnchorRequest(string Key, int Occurrence, int Rank, double Offset) : EditorRequest;

/// <summary>Demande l'ancre de la vue : le bloc de texte en haut, et son haut. La page répond <see cref="AnchorEvent"/>.</summary>
internal sealed record AskAnchorRequest(int Id) : EditorRequest;

/// <summary>
/// Pose par-dessus le texte cette image (une adresse <c>data:</c>) de la lecture qu'on quitte, à la taille de la vue, avant
/// que la page ne se montre ; elle s'effacera en <paramref name="Duration"/> millisecondes à <see cref="UnveilRequest"/>.
/// La page ne répond à <see cref="GoToAnchorRequest"/> qu'une fois l'image prête.
/// </summary>
internal sealed record VeilRequest(string Image, int Duration) : EditorRequest;

/// <summary>La page est à l'écran : l'image posée par <see cref="VeilRequest"/> s'efface en fondu enchaîné sur elle.</summary>
internal sealed record UnveilRequest : EditorRequest;

/// <summary>Couper, copier, coller, coller sans mise en forme.</summary>
internal sealed record ClipboardRequest(string Action) : EditorRequest;

/// <summary>Dit si la liste des fiches est ouverte : elle prend alors ses touches.</summary>
internal sealed record ListOpenRequest(bool Open) : EditorRequest;

/// <summary>Insère un dessin, ou remplace celui de cette position.</summary>
internal sealed record InsertDiagramRequest(string Language, string Code, int? Position) : EditorRequest;

/// <summary>Le dessin d'un bloc : un SVG, ou une image en adresse <c>data:</c> ; ni l'un ni l'autre : il ne se dessine pas. Et s'il se rouvre dans un éditeur.</summary>
internal sealed record DiagramRequest(string Language, string Code, string? Svg, string? Image, bool Editable) : EditorRequest;

/// <summary>Retire de la fiche le bloc à cet endroit.</summary>
internal sealed record DeleteBlockRequest(int Position) : EditorRequest;

/// <summary>Change le titre Markdown de l'image à cet endroit : c'est lui qui porte ses masques. Sans titre, l'image n'en a plus.</summary>
internal sealed record SetImageTitleRequest(int Position, string? Title) : EditorRequest;

/// <summary>
/// La feuille de la fiche : sa largeur, sa hauteur et ses marges, en points d'écran à la taille normale. Une largeur nulle
/// est la feuille sans fin, sans pages.
/// </summary>
internal sealed record PageRequest(double Width, double Height, double Margin) : EditorRequest;

/// <summary>
/// Insère un saut de page après le bloc où est le curseur : ce qui suit commence la page suivante. « Blank » : une page
/// blanche entière s'intercale.
/// </summary>
internal sealed record PageBreakRequest(bool Blank) : EditorRequest;

/// <summary>
/// Le papier montré derrière le texte : « uni », « petits-carreaux », « grands-carreaux », « lignes », « points »,
/// « millimetre » ; sans nom, aucun papier. Ce n'est qu'un décor de l'écran. <paramref name="Step"/> est son pas
/// d'écriture, en pixels : l'écart entre deux lignes où le texte se pose ; zéro quand rien ne cale le texte.
/// </summary>
internal sealed record PaperRequest(string Style, double Step = 0) : EditorRequest;

/// <summary>« Aller à la page » (rangée 36B) : la fiche glisse jusqu'à cette page, comptée à partir de 1.</summary>
internal sealed record GoToPageRequest(int Page) : EditorRequest;

/// <summary>
/// Le rognage sur place de l'image choisie (rangée 36A) : « start » le commence, « keep » garde le cadre, « cancel » rend
/// l'image d'avant, « whole » reprend l'image entière, « ratio » impose des proportions (<c>libre</c>, <c>carre</c>,
/// <c>4:3</c>, <c>16:9</c> ou <c>origine</c>).
/// </summary>
internal sealed record CropRequest(string Action, string? Value = null) : EditorRequest;

/// <summary>
/// Insère un exercice neuf de ce type (rangée 38A), sans réglage écrit : <c>sous-reseau</c>, <c>vlsm</c>, <c>binaire</c> ou
/// <c>hexadecimal</c>. Il est choisi : l'onglet Exercice s'ouvre sur lui.
/// </summary>
internal sealed record InsertExerciseRequest(string Type) : EditorRequest;

/// <summary>
/// Règle l'exercice choisi (rangée 38A) : « type » (un autre type, qui garde les réglages qui servent encore), « masques-de » et
/// « masques-a », « reseau », « besoins », « bits », « chiffres », « questions » (un nombre), « adresses » (<c>privees</c> ou
/// <c>toutes</c>) ; un réglage remis à sa valeur conseillée s'efface du bloc. « exemple » tire un autre énoncé, sans rien écrire.
/// </summary>
internal sealed record ExerciseRequest(string Change, string? Value = null) : EditorRequest;

/// <summary>Entre dans le code du bloc à cet endroit.</summary>
internal sealed record ShowBlockCodeRequest(int Position) : EditorRequest;

/// <summary>Ce que l'éditeur visuel dit à l'application.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(ReadyEvent), "ready")]
[JsonDerivedType(typeof(TextLoadedEvent), "loaded")]
[JsonDerivedType(typeof(AnchoredEvent), "anchored")]
[JsonDerivedType(typeof(AnchorEvent), "anchor")]
[JsonDerivedType(typeof(EditedEvent), "edited")]
[JsonDerivedType(typeof(TextEvent), "text")]
[JsonDerivedType(typeof(ExcerptEvent), "excerpt")]
[JsonDerivedType(typeof(SaveEvent), "save")]
[JsonDerivedType(typeof(ToolsEvent), "tools")]
[JsonDerivedType(typeof(AskLinkEvent), "askLink")]
[JsonDerivedType(typeof(AskFormulaEvent), "askFormula")]
[JsonDerivedType(typeof(LinkInputEvent), "linkInput")]
[JsonDerivedType(typeof(ListKeyEvent), "listKey")]
[JsonDerivedType(typeof(MenuEvent), "menu")]
[JsonDerivedType(typeof(AssistantEvent), "assistant")]
[JsonDerivedType(typeof(DroppedEvent), "dropped")]
[JsonDerivedType(typeof(ZoomEvent), "zoom")]
[JsonDerivedType(typeof(PagesEvent), "pages")]
[JsonDerivedType(typeof(AskDiagramEvent), "askDiagram")]
[JsonDerivedType(typeof(EditDiagramEvent), "editDiagram")]
[JsonDerivedType(typeof(ExerciseSettingsEvent), "exerciseSettings")]
internal abstract record EditorEvent;

/// <summary>La page est prête.</summary>
internal sealed record ReadyEvent : EditorEvent;

/// <summary>Le texte demandé est dans la page : elle peut être montrée.</summary>
/// <param name="Top">Le haut de sa première ligne, depuis le haut de la vue, en pixels de la page.</param>
internal sealed record TextLoadedEvent(double Top = 0) : EditorEvent;

/// <summary>Le bloc de l'ancre est à sa place, ou aussi près qu'il le peut : la page peut être montrée.</summary>
/// <param name="Top">Le haut où il est arrivé, en pixels de la page ; rien s'il ne s'est pas retrouvé.</param>
internal sealed record AnchoredEvent(double? Top = null) : EditorEvent;

/// <summary>L'ancre de la vue, demandée par <see cref="AskAnchorRequest"/> ; sans clé, la fiche n'a pas de texte.</summary>
internal sealed record AnchorEvent(int Id, string? Key, int Occurrence = 0, int Rank = 0, double Offset = 0) : EditorEvent;

/// <summary>L'utilisateur a modifié le texte ; le Markdown suit.</summary>
internal sealed record EditedEvent : EditorEvent;

/// <summary>Le Markdown du moment ; avec un numéro, la réponse à une demande.</summary>
internal sealed record TextEvent(int? Id, string Markdown) : EditorEvent;

/// <summary>La réponse à <see cref="ReplaceExcerptRequest"/> : l'extrait a été remplacé, ou n'était plus dans la fiche.</summary>
internal sealed record ExcerptEvent(int Id, bool Done) : EditorEvent;

/// <summary>Ctrl+S, ou le texte a perdu le focus.</summary>
internal sealed record SaveEvent : EditorEvent;

/// <summary>Ce que le ruban affiche.</summary>
/// <remarks>
/// <c>InOrder</c> : la liste numérotée du curseur se révise dans l'ordre (rangée 33C) ; rien hors d'une liste qui peut
/// l'être.
/// </remarks>
internal sealed record ToolsEvent(bool Bold, bool Italic, bool Underline, bool Strike, bool Superscript, bool Subscript, bool Link, int Heading, bool InCode, ListKind? List, bool Table, string? Color, string? Size, TextAlign Align, bool CanUndo, bool CanRedo, TableState? TableLook = null, bool Code = false, bool Quote = false, ImageState? ImageLook = null, NetworkState? Network = null, bool? InOrder = null, ExerciseState? Exercise = null) : EditorEvent;

/// <summary>Ctrl+K, ou la réponse à une demande : le lien à préremplir.</summary>
internal sealed record AskLinkEvent(string Label, string Address) : EditorEvent;

/// <summary>Un double-clic sur une formule, ou la réponse à une demande.</summary>
internal sealed record AskFormulaEvent(int? Position, string Tex, bool Block) : EditorEvent;

/// <summary>Une saisie « [[… » au curseur ; sans recherche, plus de saisie.</summary>
internal sealed record LinkInputEvent(string? Query, int Start, double X, double Y) : EditorEvent;

/// <summary>Une touche prise par la liste des fiches.</summary>
internal sealed record ListKeyEvent(string Key) : EditorEvent;

/// <summary>
/// Un clic droit : ce qu'il faut pour le menu natif. Sur la marque d'un saut de page ou d'une page blanche, sa position
/// (<c>PageMarkPosition</c>) : le menu ne propose alors que de la supprimer. Sur un exercice, sa position
/// (<c>ExercisePosition</c>) : le menu de l'exercice (rangée 38A). Dans du texte, <c>Selection</c> et <c>Paragraph</c> disent le
/// passage visé, pour l'assistant.
/// </summary>
internal sealed record MenuEvent(string? Word, int WordStart, bool HasSelection, bool InCode, bool InTable, bool OnLink, int? DrawingPosition = null, string? DrawingLanguage = null, string? DrawingCode = null, int? ImagePosition = null, string? ImageAddress = null, string? ImageTitle = null, bool Bold = false, bool Italic = false, bool Underline = false, bool Strike = false, int? CodePosition = null, int? PageMarkPosition = null, bool PageMarkBlank = false, int? ExercisePosition = null, string? Selection = null, string? Paragraph = null) : EditorEvent;

/// <summary>
/// Ctrl+Espace : les actions de l'assistant sont demandées sur ce passage (rangée 47B). <c>Selection</c> est le Markdown de la
/// sélection, <c>Paragraph</c> celui des blocs qu'elle touche ; rien dans du code ou sur un dessin.
/// </summary>
internal sealed record AssistantEvent(string? Selection, string? Paragraph) : EditorEvent;

/// <summary>Une image collée ou déposée ; sans contenu, elle est trop lourde pour être lue.</summary>
internal sealed record DroppedEvent(string Name, string? Base64, int? Position) : EditorEvent;

/// <summary>Ctrl+molette dans le texte : un cran de zoom de la fiche en plus (1) ou en moins (-1).</summary>
internal sealed record ZoomEvent(int Step) : EditorEvent;

/// <summary>
/// Le nombre de pages de la fiche, ou la page où l'on est (celle du curseur, ou celle du milieu de l'écran), a changé ;
/// zéro pour une feuille sans fin.
/// </summary>
internal sealed record PagesEvent(int Count, int Current = 0) : EditorEvent;

/// <summary>La page a besoin du dessin d'un bloc.</summary>
internal sealed record AskDiagramEvent(string Language, string Code) : EditorEvent;

/// <summary>L'utilisateur veut modifier ce dessin.</summary>
internal sealed record EditDiagramEvent(string Language, string Code, int Position) : EditorEvent;

/// <summary>Entrée sur l'exercice choisi : ses réglages s'ouvrent (l'onglet Exercice, ou le tiroir à l'étroit).</summary>
internal sealed record ExerciseSettingsEvent : EditorEvent;

/// <summary>
/// Le contrat du bus : le même des deux côtés. Les types de la page (<c>tools/visual-editor/src/messages.ts</c>)
/// sont tirés de ces messages, et un test vérifie qu'ils sont à jour.
/// </summary>
internal static class VisualContract
{
    /// <summary>La forme des messages en JSON.</summary>
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        AllowOutOfOrderMetadataProperties = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Les types de la page.</summary>
    public static string TypeScript()
    {
        var text = new StringBuilder();
        text.Append("// Généré depuis VisualMessages.cs : ne pas modifier à la main.\n\n");
        Union(text, "VersEditeur", typeof(EditorRequest));
        text.Append('\n');
        Union(text, "DepuisEditeur", typeof(EditorEvent));
        return text.ToString();
    }

    private static void Union(StringBuilder text, string name, Type root)
    {
        text.Append("export type ").Append(name).Append(" =\n");
        var context = new NullabilityInfoContext();
        foreach (var derived in root.GetCustomAttributes<JsonDerivedTypeAttribute>())
        {
            text.Append("  | { kind: \"").Append(derived.TypeDiscriminator).Append('"');
            foreach (var property in derived.DerivedType.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                text.Append("; ").Append(JsonNamingPolicy.CamelCase.ConvertName(property.Name)).Append(": ").Append(Shape(property, context));
            }
            text.Append(" }\n");
        }
        text.Length--;
        text.Append(";\n");
    }

    private static string Shape(PropertyInfo property, NullabilityInfoContext context)
    {
        var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        var shape = type switch
        {
            _ when type == typeof(string) => "string",
            _ when type == typeof(int) || type == typeof(double) => "number",
            _ when type == typeof(bool) => "boolean",
            _ when type == typeof(IReadOnlyList<string>) => "string[]",
            { IsEnum: true } => string.Join(" | ", Enum.GetNames(type).Select(name => $"\"{JsonNamingPolicy.CamelCase.ConvertName(name)}\"")),
            _ when type == typeof(TableState) || type == typeof(ImageState) || type == typeof(NetworkState) || type == typeof(ExerciseState) => "{ " + string.Join("; ", type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(inner => inner.CanWrite)
                .Select(inner => $"{JsonNamingPolicy.CamelCase.ConvertName(inner.Name)}: {Shape(inner, context)}")) + " }",
            _ => "Record<string, string>",
        };
        return context.Create(property).ReadState == NullabilityState.Nullable || Nullable.GetUnderlyingType(property.PropertyType) is not null
            ? $"{shape} | null"
            : shape;
    }
}
