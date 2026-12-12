using System.Text.Json;

namespace KyfRev.Application.Model;

/// <summary>Un ajout que l'assistant propose pour un niveau de sécurité : un genre de la liste permise, et pourquoi ici.</summary>
/// <param name="Level">Le niveau : « essentiel », « standard » ou « renforce ».</param>
/// <param name="Kind">Le genre d'ajout, pris dans <see cref="AssistantSchemaHardening.Kinds"/>.</param>
/// <param name="Reason">Pourquoi cet ajout sert à ce schéma, en une phrase.</param>
public sealed record AssistantSchemaAddition(string Level, string Kind, string Reason);

/// <summary>
/// « Sécuriser ce schéma » (rangée 49C) : la demande faite à l'assistant et la lecture de sa réponse. L'assistant ne
/// dessine rien : il choisit, pour chacun des trois niveaux, des ajouts dans une liste fermée, et dit pourquoi. C'est
/// l'éditeur qui vérifie chaque ajout, le place et le relie : en prévisualisation sur le plan (rangée 51C), puis à la demande.
/// </summary>
public static class AssistantSchemaHardening
{
    /// <summary>Les trois niveaux, du plus léger au plus complet.</summary>
    public static IReadOnlyList<string> Levels { get; } = ["essentiel", "standard", "renforce"];

    /// <summary>Les genres d'ajout que l'éditeur sait dessiner : rien d'autre n'est gardé.</summary>
    public static IReadOnlyList<string> Kinds { get; } =
        ["pare-feu", "vlan-invites", "vlan-gestion", "dmz", "bastion", "wan-double", "lien-double", "ids", "ips", "pare-feu-ha", "coeur-double", "annuaire-double"];

    /// <summary>La forme de la réponse attendue.</summary>
    public const string Schema =
        """{"type":"object","properties":{"niveaux":{"type":"array","maxItems":3,"items":{"type":"object","properties":{"niveau":{"type":"string","enum":["essentiel","standard","renforce"]},"ajouts":{"type":"array","maxItems":12,"items":{"type":"object","properties":{"genre":{"type":"string","enum":["pare-feu","vlan-invites","vlan-gestion","dmz","bastion","wan-double","lien-double","ids","ips","pare-feu-ha","coeur-double","annuaire-double"]},"raison":{"type":"string"}},"required":["genre","raison"],"additionalProperties":false}}},"required":["niveau","ajouts"],"additionalProperties":false}}},"required":["niveaux"],"additionalProperties":false}""";

    /// <summary>Ce qui dit à l'assistant quoi rendre : ajouté aux consignes, que la personne ne récrit pas.</summary>
    internal const string Format =
        "Cette fois, ne relève pas de constats : propose ce qu'il faudrait ajouter à ce schéma pour le sécuriser, à trois niveaux.\n"
        + "- « essentiel » : le durcissement logique, sans aucun matériel (des VLAN qui isolent les invités et la gestion) ; « standard » : le périmètre et la DMZ (pare-feu à états, DMZ, bastion d'administration, sonde) ; « renforce » : la haute disponibilité d'un site critique, sans plus aucun point de panne unique (pare-feu en paire, second lien WAN, cœurs et annuaire doublés). Chaque niveau reprend les ajouts du précédent.\n"
        + "- « genre » se choisit dans cette liste, et nulle part ailleurs : « pare-feu » (un pare-feu en tête), « vlan-invites » (un VLAN pour les invités), « vlan-gestion » (un VLAN de gestion), « dmz » (une DMZ derrière le pare-feu), « bastion » (un bastion d'administration sur une patte du pare-feu), « wan-double » (un second lien WAN par un autre opérateur), « lien-double » (un second lien du pare-feu au cœur, à agréger), « ids » (une sonde de détection sur un port miroir du cœur), « ips » (une prévention d'intrusion en coupure, à la place de la sonde), « pare-feu-ha » (deux pare-feu en haute disponibilité), « coeur-double » (deux cœurs, les liens doublés), « annuaire-double » (un second serveur d'authentification, quand tout le schéma s'authentifie auprès d'un seul).\n"
        + "- ne propose pas ce que le schéma a déjà ;\n"
        + "- « raison » tient en une phrase et dit pourquoi cet ajout sert à ce schéma-ci, en nommant ses équipements quand c'est utile ;\n"
        + "- ne donne ni adresse, ni marque, ni prix : c'est un schéma de principe.";

    private const int MaximumReason = 240;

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

    /// <summary>
    /// Les ajouts lus dans la réponse, niveau par niveau : seuls un niveau et un genre connus sont gardés, une fois par
    /// niveau, la raison bornée. Rien : la réponse n'a pas la forme attendue.
    /// </summary>
    public static IReadOnlyList<AssistantSchemaAddition>? Read(string answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        try
        {
            using var document = JsonDocument.Parse(answer);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("niveaux", out var levels)
                || levels.ValueKind != JsonValueKind.Array)
            {
                return null;
            }
            var kept = new List<AssistantSchemaAddition>();
            foreach (var level in levels.EnumerateArray().Where(level => level.ValueKind == JsonValueKind.Object))
            {
                var name = Text(level, "niveau");
                if (!Levels.Contains(name) || !level.TryGetProperty("ajouts", out var additions) || additions.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }
                foreach (var addition in additions.EnumerateArray().Where(addition => addition.ValueKind == JsonValueKind.Object))
                {
                    var kind = Text(addition, "genre");
                    if (Kinds.Contains(kind) && !kept.Exists(other => other.Level == name && other.Kind == kind))
                    {
                        kept.Add(new AssistantSchemaAddition(name, kind, Bounded(Text(addition, "raison"))));
                    }
                }
            }
            return kept;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Bounded(string text)
    {
        var line = text.ReplaceLineEndings(" ").Trim();
        return line.Length > MaximumReason ? line[..MaximumReason] : line;
    }

    private static string Text(JsonElement entry, string name) =>
        entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? (value.GetString() ?? string.Empty).Trim() : string.Empty;
}
