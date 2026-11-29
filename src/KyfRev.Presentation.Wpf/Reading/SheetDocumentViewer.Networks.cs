using System.Globalization;
using System.Windows.Documents;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Reading;

/// <remarks>
/// Les champs cachés des schémas insérés (rangée 34A) sont des trous comme les autres, à la place du schéma dans le texte : ils
/// comptent dans « 3 sur 20 », Entrée et Espace les dévoilent dans l'ordre, une réponse tapée se compare comme celle d'un trou
/// du texte et sa comparaison se pose sous le schéma. Le schéma, lui, montre ses barres, dévoile au clic et ouvre le champ où
/// taper ; il demande à la fiche, qui garde seule ce qui est dévoilé et ce qui a été répondu.
/// </remarks>
internal sealed partial class SheetDocumentViewer
{
    /// <summary>Le nom du trou d'un champ : le schéma (son rang dans la fiche) et le champ.</summary>
    internal static string NetworkKey(int view, string field) => string.Create(CultureInfo.InvariantCulture, $"{TextHole.NetworkPrefix}{view}:{field}");

    /// <summary>Les schémas insérés de la fiche, dans l'ordre.</summary>
    internal IReadOnlyList<NetworkView> NetworkViews => _built is { } built ? [.. built.NetworkViews.Select(entry => entry.View)] : [];

    /// <summary>
    /// Les trous des schémas : un par champ caché, pour une fiche en révision ; aucun en lecture. Chaque schéma apprend s'il cache,
    /// et ce qu'il doit demander à la fiche.
    /// </summary>
    private List<TextHole> NetworkHoles(DocumentBuilder built, TextHoles? holes)
    {
        var active = holes is { IsActive: true };
        var found = new List<TextHole>();
        for (var index = 0; index < built.NetworkViews.Count; index++)
        {
            var (view, position) = built.NetworkViews[index];
            Connect(view, index);
            view.Masking = active;
            if (active)
            {
                found.AddRange(view.Fields.Select(field => new TextHole(NetworkKey(index, field.Id), position, position, null) { Expected = field.Value }));
            }
        }
        return found;
    }

    /// <summary>
    /// La place, en bas de la page qui montre la fiche, où la liste des champs d'un schéma monte en tiroir à l'étroit (34E) ;
    /// rien : elle reste sous le plan.
    /// </summary>
    internal System.Windows.Controls.Decorator? FieldsDrawer { get; set; }

    /// <summary>
    /// La reconstruction de mémoire d'un schéma que la fiche demande en révision (34C) : la page qui montre la fiche la lance ;
    /// rien : le bouton ne fait rien.
    /// </summary>
    internal Action<NetworkView>? RebuildNetwork { get; set; }

    /// <summary>Ce que le schéma demande à la fiche : dévoiler un champ ou tous, comparer une réponse ; ses champs ont changé.</summary>
    private void Connect(NetworkView view, int index)
    {
        view.DrawerHost = FieldsDrawer;
        view.RebuildFromMemory = () => RebuildNetwork?.Invoke(view);
        view.FieldsFound = ComputeHoles;
        view.RevealField = field => Holes?.Reveal(NetworkKey(index, field));
        view.RevealEvery = () => Holes?.Reveal(view.Fields.Select(field => NetworkKey(index, field.Id)));
        view.AnswerField = (field, typed) =>
        {
            if (Holes is { IsActive: true } holes && holes.All.FirstOrDefault(hole => hole.Key == NetworkKey(index, field)) is { } hole)
            {
                holes.Answer(hole, typed);
            }
        };
    }

    /// <summary>Montre à chaque schéma ce qui est dévoilé et ce qui a été répondu, champ par champ.</summary>
    private void ShowNetworkState(DocumentBuilder built)
    {
        var hidden = Holes is { IsActive: true } holes ? holes.Hidden.Select(hole => hole.Key).ToHashSet(StringComparer.Ordinal) : [];
        var answers = Holes is { IsActive: true } active ? active.Answers : new Dictionary<string, HoleAnswer>();
        for (var index = 0; index < built.NetworkViews.Count; index++)
        {
            var view = built.NetworkViews[index].View;
            var prefix = NetworkKey(index, string.Empty);
            var revealed = view.Fields.Select(field => field.Id).Where(field => !hidden.Contains(NetworkKey(index, field))).ToHashSet(StringComparer.Ordinal);
            var theirs = answers.Where(answer => answer.Key.StartsWith(prefix, StringComparison.Ordinal))
                .ToDictionary(answer => answer.Key[prefix.Length..], answer => answer.Value, StringComparer.Ordinal);
            view.ShowState(revealed, theirs);
        }
    }

    /// <summary>Le schéma d'un trou de champ, et le champ ; rien pour un autre trou.</summary>
    private (NetworkView View, string Field)? NetworkOf(TextHole hole)
    {
        if (!hole.IsNetwork || _built is not { } built)
        {
            return null;
        }
        var rest = hole.Key[TextHole.NetworkPrefix.Length..];
        var colon = rest.IndexOf(':', StringComparison.Ordinal);
        return colon > 0 && int.TryParse(rest[..colon], NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index < built.NetworkViews.Count
            ? (built.NetworkViews[index].View, rest[(colon + 1)..])
            : null;
    }

    /// <summary>Taper dans la fiche quand le trou qui a la main est un champ de schéma : le champ s'ouvre sur sa barre.</summary>
    private bool OpenNetworkAnswer(TextHole hole, string typed)
    {
        if (NetworkOf(hole) is not { } found)
        {
            return false;
        }
        found.View.BringIntoView();
        return found.View.OpenAnswer(found.Field, typed);
    }

    /// <summary>Le bloc qui porte le schéma d'un trou de champ : la comparaison se pose dessous.</summary>
    private Block? NetworkBlockOf(TextHole hole) => NetworkOf(hole)?.View.Parent as Block;
}
