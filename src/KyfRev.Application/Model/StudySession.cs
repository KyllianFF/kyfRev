using System.Collections.Immutable;

namespace KyfRev.Application.Model;

/// <summary>Un élément d'une séance d'étude : une fiche, ou un passage de sa fiche.</summary>
/// <param name="Kind">Fiche ou passage.</param>
/// <param name="Id">Identifiant de la fiche ou de l'annotation.</param>
/// <param name="SheetId">Fiche (celle du passage).</param>
public sealed record SessionItem(ItemKind Kind, string Id, string SheetId)
{
    /// <summary>Le groupe de notions à ne pas confondre avec lequel il vient (rangée 33E) ; rien hors groupe.</summary>
    public string? Group { get; init; }

    /// <summary>Venu avec son groupe sans être dû : il ne compte pas pour le calendrier.</summary>
    public bool Companion { get; init; }

    /// <summary>L'étape « Qu'est-ce qui les distingue ? » de son groupe, après le dernier de ses éléments.</summary>
    public bool Comparison { get; init; }

    /// <summary>L'étape de comparaison du groupe <paramref name="group"/>.</summary>
    public static SessionItem ComparisonOf(string group) => new(ItemKind.Sheet, string.Empty, string.Empty) { Group = group, Comparison = true };

    /// <summary>L'élément seul, sans ce que la séance y ajoute : ce qui revient en fin de séance.</summary>
    public SessionItem Plain => new(Kind, Id, SheetId);
}

/// <summary>Un oubli à revoir en fin de séance (rangée 32C).</summary>
/// <param name="Item">L'élément oublié.</param>
/// <param name="Returns">Combien de fois il est déjà revenu, celle-ci comprise : 1 au premier retour.</param>
public sealed record RelearnItem(SessionItem Item, int Returns);

/// <summary>
/// Une séance d'étude en cours, gardée sur ce poste pour être reprise si elle est interrompue
/// (vue quittée, application fermée) : le coffre et le jour où elle a commencé, ses éléments, où
/// on en est, ce qui a été fait, et le temps déjà passé.
/// </summary>
/// <param name="Vault">Dossier du coffre.</param>
/// <param name="Day">Jour de la séance : une séance d'un autre jour n'est pas reprise.</param>
/// <param name="Items">Les éléments, dans l'ordre de la séance.</param>
/// <param name="Position">Rang de l'élément en cours (à partir de 0).</param>
/// <param name="Done">Éléments révisés (validés, recommencés ou archivés).</param>
/// <param name="Postponed">Éléments reportés.</param>
/// <param name="Skipped">Éléments passés sans rien faire.</param>
/// <param name="Elapsed">Temps déjà passé dans la séance.</param>
/// <param name="ActiveRecall">Rappel actif : les passages restent cachés jusqu'à la demande.</param>
public sealed record StudySession(
    string Vault,
    DateOnly Day,
    ImmutableArray<SessionItem> Items,
    int Position,
    int Done,
    int Postponed,
    int Skipped,
    TimeSpan Elapsed,
    bool ActiveRecall)
{
    /// <summary>Éléments qui restent, l'élément en cours compris.</summary>
    public int Remaining => Math.Max(0, Items.Length - Position);

    /// <summary>Les oublis qui reviennent en fin de séance, dans l'ordre (rangée 32C) ; à la fin, le premier est en cours.</summary>
    public ImmutableArray<RelearnItem> ToRelearn { get; init; } = [];

    /// <summary>Les éléments oubliés mis à revoir en fin de séance, chacun une fois.</summary>
    public int Relearned { get; init; }

    /// <summary>Ceux qui ont été retrouvés au second passage.</summary>
    public int Found { get; init; }

    /// <summary>Les seconds passages déjà faits.</summary>
    public int RelearnDone { get; init; }

    /// <summary>Il reste quelque chose à faire : un élément, ou un oubli à revoir.</summary>
    public bool HasMore => Remaining > 0 || !ToRelearn.IsDefaultOrEmpty;
}
