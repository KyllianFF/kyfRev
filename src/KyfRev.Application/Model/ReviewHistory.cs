using System.Collections.Immutable;

namespace KyfRev.Application.Model;

/// <summary>Ce qu'est un élément révisé, pour les mesures de la révision (rangée 32).</summary>
public enum MeasuredKind
{
    /// <summary>Une fiche.</summary>
    Sheet,

    /// <summary>Un passage annoté.</summary>
    Passage,

    /// <summary>Une définition.</summary>
    Definition,
}

/// <summary>
/// Une révision lue dans l'historique du suivi : une étape validée ou oubliée (« J'avais oublié »), ou un rappel de
/// consolidation. Pour un rappel, « Fiche connue » vaut une révision retrouvée ; « Certains points sont à revoir » et
/// « Fiche à revoir entièrement », un oubli.
/// </summary>
/// <param name="Day">Le jour où elle compte.</param>
/// <param name="Step">L'étape révisée (« J7 ») ; rien pour un rappel de consolidation.</param>
/// <param name="Forgotten">L'utilisateur avait oublié.</param>
public sealed record RecallMark(DateOnly Day, string? Step, bool Forgotten)
{
    /// <summary>Un rappel de consolidation, et non une étape.</summary>
    public bool IsReminder => Step is null;

    /// <summary>Sûr ou hésitant, dit avant de voir (rangée 32D) ; rien quand il ne l'a pas été.</summary>
    public KyfRev.Domain.Reviews.ReviewConfidence? Confidence { get; init; }
}

/// <summary>Un élément révisé et ce qu'en dit son historique, depuis sa création.</summary>
/// <param name="Kind">Fiche, passage ou définition.</param>
/// <param name="Id">Son identifiant.</param>
/// <param name="SheetId">La fiche où il se trouve (la sienne pour une fiche).</param>
/// <param name="Title">Le titre d'une fiche, le texte abrégé d'un passage, le terme d'une définition.</param>
/// <param name="Folder">Le dossier de sa fiche, relatif à <c>fiches/</c> (vide à la racine).</param>
/// <param name="Tags">Les étiquettes de sa fiche.</param>
/// <param name="InReview">En révision aujourd'hui : ni archivé, ni note, ni à la corbeille, et son fichier est là.</param>
/// <param name="HasComment">Un passage commenté (toujours vrai pour une fiche et une définition).</param>
/// <param name="Marks">Ses révisions, de la plus ancienne à la plus récente ; les J0 n'en sont pas.</param>
public sealed record MeasuredItem(
    MeasuredKind Kind,
    string Id,
    string SheetId,
    string Title,
    string Folder,
    ImmutableArray<string> Tags,
    bool InReview,
    bool HasComment,
    ImmutableArray<RecallMark> Marks);

/// <summary>L'historique de toutes les révisions du coffre, lu sans rien écrire.</summary>
/// <param name="Day">Le jour de la lecture.</param>
/// <param name="Steps">Les étapes de la séquence du coffre, J0 exclu : « J1 », « J3 »…</param>
/// <param name="Items">Les éléments qui ont un historique : fiches, passages et définitions.</param>
public sealed record ReviewHistory(DateOnly Day, ImmutableArray<string> Steps, ImmutableArray<MeasuredItem> Items);

/// <summary>La forme d'une fiche, lue dans son texte : de quoi dire pourquoi elle résiste.</summary>
/// <param name="Parts">Ses parties, au premier niveau de titre qui en compte au moins deux ; 1 sans titre.</param>
/// <param name="Words">Ses mots, en-tête exclu.</param>
/// <param name="ListItems">Ses lignes de liste, à puces ou numérotées.</param>
public sealed record SheetShape(int Parts, int Words, int ListItems)
{
    /// <summary>Une fiche longue : au-delà de ces mots…</summary>
    public const int LongWords = 600;

    /// <summary>…ou de ces parties.</summary>
    public const int ManyParts = 4;

    /// <summary>Une liste : au moins ces lignes.</summary>
    public const int ListMinimum = 6;

    /// <summary>Une fiche longue, à découper.</summary>
    public bool IsLong => Words >= LongWords || Parts >= ManyParts;

    /// <summary>Une fiche faite surtout d'une liste.</summary>
    public bool IsList => ListItems >= ListMinimum;

    /// <summary>Une fiche qui se découpe : au moins deux parties.</summary>
    public bool CanSplit => Parts >= 2;
}

/// <summary>Un élément qui résiste : oublié au moins autant de fois que le seuil choisi.</summary>
/// <param name="Item">L'élément.</param>
/// <param name="Forgotten">Ses oublis (« J'avais oublié »), depuis sa création.</param>
/// <param name="Reviews">Ses révisions, depuis sa création, rappels exclus.</param>
/// <param name="Last">Son dernier oubli.</param>
/// <param name="ForgottenWith">Un autre élément oublié le même jour que lui, au moins trois fois ; rien sinon.</param>
/// <param name="ForgottenTogether">Les jours où ils ont été oubliés ensemble.</param>
/// <param name="Shape">La forme de sa fiche, pour une fiche ; rien sinon.</param>
public sealed record ResistingItem(
    MeasuredItem Item,
    int Forgotten,
    int Reviews,
    RecallMark Last,
    MeasuredItem? ForgottenWith,
    int ForgottenTogether,
    SheetShape? Shape);

/// <summary>Une partie d'une fiche à découper.</summary>
/// <param name="Index">Son rang, à partir de 0 ; la première reste dans la fiche.</param>
/// <param name="Title">Son titre ; vide pour un début sans titre.</param>
/// <param name="Words">Ses mots.</param>
/// <param name="IsAnchored">Elle porte un passage annoté ou une définition : elle reste dans la fiche.</param>
public sealed record SheetSplitPart(int Index, string Title, int Words, bool IsAnchored)
{
    /// <summary>Elle peut devenir une fiche.</summary>
    public bool CanMove => Index > 0 && !IsAnchored;
}

/// <summary>Une fiche à faire de parties entières d'une autre (rangée 48B).</summary>
/// <param name="Title">Son titre ; vide : celui de sa première partie.</param>
/// <param name="Folder">Son dossier, relatif à <c>fiches/</c> (vide : la racine) ; rien : celui de la fiche d'origine.</param>
/// <param name="Parts">Les rangs des parties qu'elle prend.</param>
public sealed record SheetSplitGroup(string Title, string? Folder, IReadOnlyList<int> Parts);

/// <summary>Les mesures de la révision : l'historique, et ce qui résiste.</summary>
/// <param name="History">L'historique.</param>
/// <param name="Resisting">Les éléments qui résistent, du plus oublié au moins oublié.</param>
public sealed record ReviewMeasures(ReviewHistory History, ImmutableArray<ResistingItem> Resisting);
