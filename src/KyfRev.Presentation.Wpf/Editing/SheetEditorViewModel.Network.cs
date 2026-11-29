using KyfRev.Presentation.Wpf.Schemas;

namespace KyfRev.Presentation.Wpf.Editing;

/// <summary>Le bloc <c>```reseau</c> choisi dans le texte mis en forme, ou celui où est le curseur.</summary>
/// <param name="Position">Où il commence dans le texte mis en forme.</param>
/// <param name="Code">Son contenu : <c>schema: …</c>, et ses réglages.</param>
public sealed record NetworkState(int Position, string Code);

/// <remarks>
/// L'onglet « Schéma » du ruban (rangée 34A), comme l'onglet « Image » : sur un schéma inséré, ce que la révision en cache. Chaque
/// case réécrit la ligne <c>reviser-cache:</c> du bloc, sous <c>schema:</c> ; aucune case cochée, la ligne s'en va et le bloc
/// redevient ce qu'il était. « Refaire de mémoire » pose ou retire la ligne <c>reviser: de-memoire</c> (34C). Ctrl+Z reprend le
/// changement, comme toute écriture.
/// </remarks>
public sealed partial class SheetEditorViewModel
{
    /// <summary>Un schéma du coffre est choisi dans le texte mis en forme : l'onglet Schéma se montre.</summary>
    public bool IsOnNetwork => Tools?.Network is { } network && NetworkBlock.ReferenceOf(network.Code) is not null;

    /// <summary>Le schéma choisi : son identifiant dans le coffre ; rien hors d'un schéma.</summary>
    public string? NetworkId => Tools?.Network is { } network ? NetworkBlock.ReferenceOf(network.Code) : null;

    /// <summary>En révision, ses adresses et masques sont cachés.</summary>
    public bool HidesAddresses
    {
        get => Hides("adresses");
        set => SetHidden("adresses", value);
    }

    /// <summary>En révision, les VLAN de ses ports sont cachés.</summary>
    public bool HidesVlans
    {
        get => Hides("vlan");
        set => SetHidden("vlan", value);
    }

    /// <summary>En révision, les noms de ses interfaces sont cachés.</summary>
    public bool HidesInterfaces
    {
        get => Hides("interfaces");
        set => SetHidden("interfaces", value);
    }

    /// <summary>En révision, les noms de ses équipements sont cachés.</summary>
    public bool HidesNames
    {
        get => Hides("noms");
        set => SetHidden("noms", value);
    }

    /// <summary>En révision, le schéma se refait de mémoire avant de se montrer (34C) : la ligne <c>reviser: de-memoire</c>.</summary>
    public bool RebuildsFromMemory
    {
        get => Tools?.Network is { } network && NetworkBlock.FromMemoryOf(network.Code);
        set
        {
            if (Tools?.Network is not { } network || RebuildsFromMemory == value)
            {
                return;
            }
            Rewrite(network, NetworkBlock.WithFromMemory(network.Code, value));
        }
    }

    private bool Hides(string kind) => Tools?.Network is { } network && NetworkBlock.HiddenOf(network.Code).Contains(kind);

    /// <summary>Coche ou décoche un genre : le bloc est réécrit à sa place, s'il change.</summary>
    private void SetHidden(string kind, bool hidden)
    {
        if (Tools?.Network is not { } network || Hides(kind) == hidden)
        {
            return;
        }
        var kinds = NetworkBlock.HiddenOf(network.Code).Where(known => known != kind).Concat(hidden ? [kind] : []);
        Rewrite(network, NetworkBlock.WithHidden(network.Code, kinds));
    }

    /// <summary>Le bloc réécrit à sa place, s'il change.</summary>
    private void Rewrite(NetworkState network, string code)
    {
        if (code != network.Code && Tools is { } tools)
        {
            _surface?.InsertDiagram(NetworkBlock.Language, code, network.Position);
            // Le texte mis en forme dira le nouveau bloc ; d'ici là, la case suit le choix.
            Tools = tools with { Network = network with { Code = code } };
        }
    }
}
