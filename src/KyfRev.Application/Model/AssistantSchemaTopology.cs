using System.Text.Json;

namespace KyfRev.Application.Model;

/// <summary>La topologie que l'assistant recommande pour un schéma : un des dix noms du métier, et pourquoi.</summary>
/// <param name="Topology">La topologie, prise dans <see cref="AssistantSchemaTopology.Names"/>.</param>
/// <param name="Reason">Pourquoi elle convient à ce schéma, en une ou deux phrases.</param>
public sealed record AssistantSchemaLayout(string Topology, string Reason);

/// <summary>
/// « Réorganiser » avec l'assistant (rangée 51) : la demande faite à l'assistant et la lecture de sa réponse. L'assistant
/// ne place rien : il recommande, d'après les équipements et les liens du schéma, une topologie prise dans une liste
/// fermée, et dit pourquoi. C'est l'éditeur qui pose les équipements, par un calcul fixe.
/// </summary>
public static class AssistantSchemaTopology
{
    /// <summary>Les dix topologies que l'éditeur sait dessiner : rien d'autre n'est gardé.</summary>
    public static IReadOnlyList<string> Names { get; } =
        ["bus", "anneau", "etoile", "etoile-etendue", "ligne", "point-a-point", "maillage-partiel", "maillage-complet", "arbre", "hybride"];

    /// <summary>La forme de la réponse attendue.</summary>
    public const string Schema =
        """{"type":"object","properties":{"topologie":{"type":"string","enum":["bus","anneau","etoile","etoile-etendue","ligne","point-a-point","maillage-partiel","maillage-complet","arbre","hybride"]},"raison":{"type":"string"}},"required":["topologie","raison"],"additionalProperties":false}""";

    /// <summary>Ce qui dit à l'assistant quoi rendre : ajouté aux consignes, que la personne ne récrit pas.</summary>
    internal const string Format =
        "Cette fois, ne relève pas de constats : dis quelle topologie convient le mieux pour dessiner ce schéma, d'après ses équipements et ses liens.\n"
        + "- « topologie » se choisit dans cette liste, et nulle part ailleurs : « bus » (une dorsale, des équipements branchés dessus), « anneau » (une boucle fermée), « etoile » (un équipement central, tous les autres reliés à lui), « etoile-etendue » (un centre, des switches autour, et leurs équipements), « ligne » (une chaîne), « point-a-point » (deux équipements, un lien), « maillage-partiel » (plusieurs chemins, sans que tous soient reliés), « maillage-complet » (chacun relié à tous), « arbre » (des niveaux hiérarchiques : cœur, distribution, accès), « hybride » (plusieurs de ces formes à la fois, par exemple un arbre dont le cœur est doublé) ;\n"
        + "- juge sur le rôle des équipements et sur ce qui les relie, pas sur leur place actuelle sur le plan ;\n"
        + "- « raison » tient en deux phrases au plus et dit pourquoi cette topologie convient à ce schéma-ci, en nommant ses équipements quand c'est utile ;\n"
        + "- ne donne ni coordonnées, ni adresse, ni marque : l'application place elle-même les équipements.";

    private const int MaximumReason = 320;

    /// <summary>La demande pour ce schéma, avec les textes en vigueur sur ce poste.</summary>
    public static AssistantRequest Request(NamedValues custom, string title, string description)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(description);
        return new AssistantRequest(
            AssistantContexts.Instructions(custom, AssistantContextKind.Schema) + "\n\n" + Format,
            "Titre du schéma : " + title + "\n\n<schema>\n" + description.ReplaceLineEndings("\n").Trim('\n') + "\n</schema>",
            Schema);
    }

    /// <summary>La recommandation lue dans la réponse : une topologie connue, la raison bornée. Rien : la réponse n'a pas la forme attendue.</summary>
    public static AssistantSchemaLayout? Read(string answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        try
        {
            using var document = JsonDocument.Parse(answer);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }
            var topology = Text(document.RootElement, "topologie");
            if (!Names.Contains(topology))
            {
                return null;
            }
            var reason = Text(document.RootElement, "raison").ReplaceLineEndings(" ").Trim();
            return new AssistantSchemaLayout(topology, reason.Length > MaximumReason ? reason[..MaximumReason] : reason);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Text(JsonElement entry, string name) =>
        entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? (value.GetString() ?? string.Empty).Trim() : string.Empty;
}
