using System.Text.Json;
using System.Text.Json.Nodes;

namespace KyfRev.Application.Model;

/// <summary>Une opération que l'assistant propose pour un niveau de sécurité : ce qu'il faut ajouter, et à quoi le relier.</summary>
/// <param name="Level">Le niveau : « essentiel », « standard » ou « renforce ».</param>
/// <param name="Operation">L'opération, réduite aux champs connus et bornée : des noms, jamais de place.</param>
public sealed record AssistantSchemaOperation(string Level, JsonObject Operation);

/// <summary>
/// « Sécuriser ce schéma » (rangées 49C et 55) : la demande faite à l'assistant et la lecture de sa réponse. L'assistant ne
/// dessine rien et ne place rien : pour chacun des trois niveaux, il écrit une intention en six opérations (ajouter,
/// insérer, doubler, zone, VLAN, relier), sans aucune coordonnée, et dit pourquoi. C'est l'éditeur qui vérifie chaque
/// opération contre le schéma, la place et la relie : en prévisualisation sur le plan, puis à la demande.
/// </summary>
public static class AssistantSchemaHardening
{
    /// <summary>Les trois niveaux, du plus léger au plus complet.</summary>
    public static IReadOnlyList<string> Levels { get; } = ["essentiel", "standard", "renforce"];

    /// <summary>Les six opérations : rien d'autre n'est gardé.</summary>
    public static IReadOnlyList<string> Operations { get; } = ["ajouter", "inserer", "doubler", "zone", "vlan", "relier"];

    /// <summary>Au-delà, les types du catalogue ne sont pas tous donnés à l'assistant.</summary>
    public const int MaximumTypes = 120;

    /// <summary>Ce qui est gardé d'un niveau : l'éditeur n'en lit que douze et dit ce qui reste.</summary>
    public const int MaximumOperations = 24;

    /// <summary>La forme de la réponse attendue.</summary>
    public const string Schema =
        """{"type":"object","properties":{"niveaux":{"type":"array","maxItems":3,"items":{"type":"object","properties":{"niveau":{"type":"string","enum":["essentiel","standard","renforce"]},"operations":{"type":"array","maxItems":12,"items":{"type":"object","properties":{"op":{"type":"string","enum":["ajouter","inserer","doubler","zone","vlan","relier"]},"type":{"type":"string"},"nom":{"type":"string"},"role":{"type":"string"},"entre":{"type":"array","maxItems":2,"items":{"type":"string"}},"quoi":{"type":"string"},"mode":{"type":"string"},"relie_a":{"type":"array","maxItems":4,"items":{"type":"string"}},"derriere":{"type":"string"},"membres":{"type":"array","maxItems":4,"items":{"type":"object","properties":{"type":{"type":"string"},"nom":{"type":"string"}},"required":["type","nom"],"additionalProperties":false}},"usage":{"type":"string"},"raison":{"type":"string"}},"required":["op","raison"],"additionalProperties":false}}},"required":["niveau","operations"],"additionalProperties":false}}},"required":["niveaux"],"additionalProperties":false}""";

    /// <summary>Ce qui dit à l'assistant quoi rendre : ajouté aux consignes, que la personne ne récrit pas.</summary>
    internal const string Format =
        "Cette fois, ne relève pas de constats : dis ce qu'il faudrait ajouter à ce schéma pour le sécuriser, à trois niveaux. Tu ne dessines rien et tu ne places rien : tu écris une intention, que l'application vérifie, place et relie elle-même.\n"
        + "- « essentiel » : le durcissement logique, sans aucun matériel (des VLAN qui isolent les invités et la gestion) ; « standard » : le périmètre et la DMZ (pare-feu à états, DMZ, bastion d'administration, sonde) ; « renforce » : la haute disponibilité d'un site critique, sans plus aucun point de panne unique (pare-feu en paire, second lien WAN, cœurs et annuaire doublés). Chaque niveau reprend les opérations du précédent.\n"
        + "- chaque niveau est une liste d'au plus douze « operations », dans l'ordre où elles se font : une opération peut nommer un équipement créé par une opération d'avant ;\n"
        + "- « op » se choisit dans cette liste, et nulle part ailleurs : « ajouter » (un équipement : « type », « nom », « role », et « relie_a », les équipements auxquels il se câble), « inserer » (un équipement en coupure sur un câble qui existe : « type », « nom », « role », et « entre », les deux équipements que ce câble relie), « doubler » (un second équipement à côté du premier, relié aux mêmes voisins : « quoi », le nom du premier, « nom », « mode » ; ou un second lien : « quoi » vaut « lien » et « entre » donne les deux bouts, un second accès opérateur si l'un des deux est Internet), « zone » (une zone à part : « nom », « derriere », l'équipement qui la porte, et « membres », ses équipements, chacun « type » et « nom »), « vlan » (« nom », « usage »), « relier » (un câble : « entre ») ;\n"
        + "- les équipements se désignent par leur nom exact, tel qu'il est écrit dans le schéma ou dans une opération d'avant ; « type » se choisit dans la liste des types donnée avec le schéma, par son identifiant ;\n"
        + "- ne donne jamais de position, de coordonnée, d'adresse, de marque ni de prix : ce sera ignoré, c'est un schéma de principe ;\n"
        + "- respecte l'ordre d'un périmètre : le pare-feu en coupure derrière la sortie, la prévention d'intrusion entre le pare-feu et le cœur, la DMZ derrière le pare-feu et non derrière le cœur, le bastion dans une zone d'administration ;\n"
        + "- ne propose pas ce que le schéma a déjà ;\n"
        + "- « raison » tient en une phrase et dit pourquoi cette opération sert à ce schéma-ci, en nommant ses équipements quand c'est utile.";

    private const int MaximumReason = 240;
    private const int MaximumName = 80;
    private static readonly string[] Texts = ["type", "nom", "role", "quoi", "mode", "derriere", "usage"];
    private static readonly (string Name, int Most)[] Lists = [("entre", 2), ("relie_a", 4)];

    /// <summary>La demande pour ce schéma, avec les textes en vigueur sur ce poste et les types du catalogue de l'éditeur.</summary>
    public static AssistantRequest Request(NamedValues custom, string title, string description, IReadOnlyList<string> types)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(description);
        ArgumentNullException.ThrowIfNull(types);
        var catalogue = types.Count == 0
            ? string.Empty
            : "\n\n<types>\n" + string.Join('\n', types.Take(MaximumTypes).Select(type => "- " + Bounded(type, MaximumName))) + "\n</types>";
        return new AssistantRequest(
            AssistantContexts.Instructions(custom, AssistantContextKind.Schema) + "\n\n" + Format,
            "Titre du schéma : " + title + "\n\n<schema>\n" + description.ReplaceLineEndings("\n").Trim('\n') + "\n</schema>" + catalogue,
            Schema);
    }

    /// <summary>
    /// Les opérations lues dans la réponse, niveau par niveau : seuls un niveau et une opération connus sont gardés, réduits
    /// aux champs connus, chaque texte borné. Une position, une adresse ou tout autre champ n'est pas lu. Rien : la
    /// réponse n'a pas la forme attendue.
    /// </summary>
    public static IReadOnlyList<AssistantSchemaOperation>? Read(string answer)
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
            var kept = new List<AssistantSchemaOperation>();
            foreach (var level in levels.EnumerateArray().Where(level => level.ValueKind == JsonValueKind.Object))
            {
                var name = Text(level, "niveau", MaximumName);
                if (!Levels.Contains(name) || !level.TryGetProperty("operations", out var operations) || operations.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }
                kept.AddRange(operations.EnumerateArray()
                    .Where(operation => operation.ValueKind == JsonValueKind.Object && Operations.Contains(Text(operation, "op", MaximumName)))
                    .Take(MaximumOperations)
                    .Select(operation => new AssistantSchemaOperation(name, Kept(operation))));
            }
            return kept;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonObject Kept(JsonElement operation)
    {
        var kept = new JsonObject { ["op"] = Text(operation, "op", MaximumName) };
        foreach (var name in Texts.Where(name => Text(operation, name, MaximumName).Length > 0))
        {
            kept[name] = Text(operation, name, MaximumName);
        }
        foreach (var (name, most) in Lists)
        {
            if (operation.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array)
            {
                kept[name] = new JsonArray([.. list.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.String).Take(most).Select(entry => (JsonNode)Bounded(entry.GetString() ?? string.Empty, MaximumName))]);
            }
        }
        if (operation.TryGetProperty("membres", out var members) && members.ValueKind == JsonValueKind.Array)
        {
            kept["membres"] = new JsonArray([.. members.EnumerateArray().Where(member => member.ValueKind == JsonValueKind.Object).Take(4)
                .Select(member => (JsonNode)new JsonObject { ["type"] = Text(member, "type", MaximumName), ["nom"] = Text(member, "nom", MaximumName) })]);
        }
        kept["raison"] = Text(operation, "raison", MaximumReason);
        return kept;
    }

    private static string Bounded(string text, int most)
    {
        var line = text.ReplaceLineEndings(" ").Trim();
        return line.Length > most ? line[..most] : line;
    }

    private static string Text(JsonElement entry, string name, int most) =>
        entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? Bounded(value.GetString() ?? string.Empty, most) : string.Empty;
}
