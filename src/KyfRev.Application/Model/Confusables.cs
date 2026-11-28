using System.Collections.Immutable;

namespace KyfRev.Application.Model;

/// <summary>Ce qu'est un membre d'un groupe de notions à ne pas confondre.</summary>
public enum ConfusableKind
{
    /// <summary>Une fiche.</summary>
    Sheet,

    /// <summary>Un passage surligné d'une fiche.</summary>
    Passage,

    /// <summary>Une définition.</summary>
    Definition,
}

/// <summary>Un membre d'un groupe de notions à ne pas confondre (rangée 33E).</summary>
/// <param name="Kind">Fiche, passage ou définition.</param>
/// <param name="Id">La fiche, ou l'annotation du passage ou de la définition.</param>
/// <param name="SheetId">Sa fiche.</param>
/// <param name="Label">Ce qui le nomme : le titre de la fiche, le terme, ou le passage entre guillemets.</param>
/// <param name="Folder">Le dossier de sa fiche, relatif à <c>fiches/</c> ; vide à la racine.</param>
public sealed record ConfusableMember(ConfusableKind Kind, string Id, string SheetId, string Label, string Folder)
{
    /// <summary>Fiche ou passage, pour la révision : une définition se révise comme un passage.</summary>
    public ItemKind ItemKind => Kind == ConfusableKind.Sheet ? ItemKind.Sheet : ItemKind.Passage;

    /// <summary>Le même élément de révision que <paramref name="kind"/> et <paramref name="id"/>.</summary>
    public bool Is(ItemKind kind, string id) => ItemKind == kind && Id == id;
}

/// <summary>Un groupe de notions à ne pas confondre, tel que le coffre le lit.</summary>
/// <param name="Name">Son titre (« Routage dynamique »).</param>
/// <param name="Members">Ce qui en fait partie, dans l'ordre écrit.</param>
/// <param name="BringsOthers">Quand l'un est dû, les autres viennent avec lui, sans compter pour le calendrier.</param>
public sealed record ConfusableGroup(string Name, ImmutableArray<ConfusableMember> Members, bool BringsOthers)
{
    /// <summary>Les lignes de liens qui ne mènent plus à rien (une fiche renommée…) : elles restent écrites telles quelles.</summary>
    public ImmutableArray<string> Unresolved { get; init; } = [];

    /// <summary>Le groupe compte cet élément.</summary>
    public bool Contains(ItemKind kind, string id) => Members.Any(member => member.Is(kind, id));
}

/// <summary>Une notion du groupe, côte à côte avec les autres.</summary>
/// <param name="Label">Le terme, le titre de la fiche ou le passage.</param>
/// <param name="Kind">Fiche, passage ou définition.</param>
/// <param name="Text">Ce qu'elle dit : l'explication d'une définition, le passage, ou le début de la fiche.</param>
public sealed record ComparedNotion(string Label, ConfusableKind Kind, string Text);

/// <summary>L'étape « Qu'est-ce qui les distingue ? » d'un groupe : ses notions, côte à côte.</summary>
/// <param name="Group">Le titre du groupe.</param>
/// <param name="Folder">Le dossier commun à toutes ses notions ; vide s'il n'y en a pas.</param>
/// <param name="Notions">Les notions, dans l'ordre du groupe.</param>
public sealed record ConfusableComparison(string Group, string Folder, ImmutableArray<ComparedNotion> Notions);
