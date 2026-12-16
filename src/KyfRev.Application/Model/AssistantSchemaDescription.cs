using System.Text.Json;
using System.Text.Json.Nodes;

namespace KyfRev.Application.Model;

/// <summary>
/// « Décrire un réseau en une phrase » (rangée 59, lot 6A) : la demande faite à l'assistant et la lecture de sa réponse.
/// L'assistant ne dessine rien et ne place rien : il dit quels équipements la phrase décrit, par type et par nom, comment
/// ils se câblent, et ce qu'il n'a pas pu reprendre. C'est l'éditeur qui vérifie chaque nom et chaque type, les place
/// comme « Réorganiser », et les montre en aperçu avant d'écrire quoi que ce soit.
/// </summary>
public static class AssistantSchemaDescription
{
    /// <summary>Au-delà, les équipements d'une réponse ne sont pas lus : l'éditeur en pose quarante au plus.</summary>
    public const int MaximumDevices = 40;

    /// <summary>Au-delà, la phrase n'est pas envoyée.</summary>
    public const int MaximumSentence = 1200;

    /// <summary>Au-delà, les équipements déjà sur la page ne sont pas tous donnés à l'assistant.</summary>
    public const int MaximumExisting = 200;

    /// <summary>Les genres de relation que l'éditeur connaît : rien d'autre n'est gardé.</summary>
    public static IReadOnlyList<string> RelationKinds { get; } =
        ["hebergement", "cluster", "association-wifi", "tunnel", "stockage", "reseau-docker", "volume", "dependance", "operateur", "haute-disponibilite", "flux", "administration", "authentification"];

    /// <summary>La forme de la réponse attendue.</summary>
    public const string Schema =
        """{"type":"object","properties":{"equipements":{"type":"array","maxItems":40,"items":{"type":"object","properties":{"type":{"type":"string"},"nom":{"type":"string"},"role":{"type":"string"}},"required":["type","nom"],"additionalProperties":false}},"liens":{"type":"array","maxItems":120,"items":{"type":"object","properties":{"de":{"type":"string"},"vers":{"type":"string"}},"required":["de","vers"],"additionalProperties":false}},"relations":{"type":"array","maxItems":40,"items":{"type":"object","properties":{"genre":{"type":"string","enum":["hebergement","cluster","association-wifi","tunnel","stockage","reseau-docker","volume","dependance","operateur","haute-disponibilite","flux","administration","authentification"]},"de":{"type":"string"},"vers":{"type":"string"}},"required":["genre","de","vers"],"additionalProperties":false}},"zones":{"type":"array","maxItems":10,"items":{"type":"object","properties":{"nom":{"type":"string"},"membres":{"type":"array","maxItems":40,"items":{"type":"string"}}},"required":["nom","membres"],"additionalProperties":false}},"vlans":{"type":"array","maxItems":20,"items":{"type":"object","properties":{"numero":{"type":"integer"},"nom":{"type":"string"}},"required":["nom"],"additionalProperties":false}},"non_repris":{"type":"array","maxItems":10,"items":{"type":"object","properties":{"texte":{"type":"string"},"raison":{"type":"string"}},"required":["texte","raison"],"additionalProperties":false}}},"required":["equipements","liens","relations","zones","vlans","non_repris"],"additionalProperties":false}""";

    /// <summary>Ce qui dit à l'assistant quoi rendre : ajouté aux consignes, que la personne ne récrit pas.</summary>
    internal const string Format =
        "Cette fois, ne relève pas de constats : la personne décrit un réseau en une phrase, et tu dis ce qu'il faut poser sur le schéma. Tu ne dessines rien et tu ne places rien : l'application vérifie, place et relie elle-même.\n"
        + "- « equipements » : au plus quarante ; « type » se choisit dans la liste des types donnée avec la phrase, par son identifiant ; « nom » est court et unique, à la façon de FW-1, CŒUR-1, SW-A, NAS ; « role » dit en quelques mots à quoi il sert, quand la phrase le dit ;\n"
        + "- « liens » : les câbles, chacun « de » un équipement « vers » un autre, désignés par leur nom : un équipement que tu poses, ou un équipement déjà sur la page, par son nom exact ;\n"
        + "- « relations » : ce qui n'est pas un câble ; deux équipements dits « en haute dispo », « synchronisés » ou « doublés » reçoivent une relation « haute-disponibilite » ;\n"
        + "- « zones » : une zone que la phrase nomme (une DMZ), avec ses équipements par leur nom ; « vlans » : un VLAN que la phrase nomme, avec son numéro s'il est dit ;\n"
        + "- un équipement déjà sur la page n'est jamais reposé : désigne-le seulement ;\n"
        + "- ne pose que ce que la phrase dit : pas d'équipement ajouté par prudence, pas de câble deviné quand la phrase ne dit pas à quoi un équipement se relie ;\n"
        + "- « non_repris » : ce que la phrase dit et que tu ne peux pas poser (un nombre manquant, un type absent de la liste, un détail de configuration), cité mot pour mot dans « texte », avec en « raison » une phrase qui dit ce qui manque ;\n"
        + "- ne donne jamais de position, de coordonnée, d'adresse, de marque ni de prix : ce sera ignoré.";

    private const int MaximumName = 80;
    private const int MaximumQuote = 160;
    private const int MaximumReason = 240;

    /// <summary>La demande pour cette phrase, avec ce qui est déjà sur la page et les types du catalogue de l'éditeur.</summary>
    /// <param name="custom">Les textes de l'assistant en vigueur sur ce poste.</param>
    /// <param name="title">Le titre du schéma.</param>
    /// <param name="sentence">La phrase, telle que la personne l'a écrite.</param>
    /// <param name="existing">Ce qui est déjà sur la page : une ligne « - nom (type) » par équipement, sans adresse.</param>
    /// <param name="types">Les types du catalogue de l'éditeur.</param>
    public static AssistantRequest Request(NamedValues custom, string title, string sentence, string existing, IReadOnlyList<string> types)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(sentence);
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(types);
        var present = existing.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(MaximumExisting).ToList();
        var page = present.Count == 0 ? "\n\nLa page est vide." : "\n\n<existants>\n" + string.Join('\n', present.Select(line => Bounded(line, MaximumName))) + "\n</existants>";
        var catalogue = types.Count == 0
            ? string.Empty
            : "\n\n<types>\n" + string.Join('\n', types.Take(AssistantSchemaHardening.MaximumTypes).Select(type => "- " + Bounded(type, MaximumName))) + "\n</types>";
        return new AssistantRequest(
            AssistantContexts.Instructions(custom, AssistantContextKind.Schema) + "\n\n" + Format,
            "Titre du schéma : " + title + "\n\n<phrase>\n" + Bounded(sentence, MaximumSentence) + "\n</phrase>" + page + catalogue,
            Schema);
    }

    /// <summary>
    /// La description lue dans la réponse : seuls les champs connus, chaque liste et chaque texte bornés, une relation d'un
    /// genre inconnu écartée. Une position, une adresse ou tout autre champ n'est pas lu. Rien : la réponse n'a pas la forme
    /// attendue.
    /// </summary>
    public static JsonObject? Read(string answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        try
        {
            using var document = JsonDocument.Parse(answer);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("equipements", out var devices) || devices.ValueKind != JsonValueKind.Array)
            {
                return null;
            }
            return new JsonObject
            {
                ["equipements"] = Objects(root, "equipements", MaximumDevices, entry => Kept(entry, ("type", MaximumName), ("nom", MaximumName), ("role", MaximumName))),
                ["liens"] = Objects(root, "liens", 3 * MaximumDevices, entry => Kept(entry, ("de", MaximumName), ("vers", MaximumName))),
                ["relations"] = Objects(root, "relations", MaximumDevices, entry => RelationKinds.Contains(Text(entry, "genre", MaximumName)) ? Kept(entry, ("genre", MaximumName), ("de", MaximumName), ("vers", MaximumName)) : null),
                ["zones"] = Objects(root, "zones", 10, entry => Zone(entry)),
                ["vlans"] = Objects(root, "vlans", 20, entry => Vlan(entry)),
                ["non_repris"] = Objects(root, "non_repris", 10, entry => Kept(entry, ("texte", MaximumQuote), ("raison", MaximumReason))),
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonArray Objects(JsonElement root, string name, int most, Func<JsonElement, JsonObject?> keep) =>
        root.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
            ? new JsonArray([.. list.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object).Select(keep).OfType<JsonObject>().Take(most)])
            : [];

    private static JsonObject Kept(JsonElement entry, params (string Name, int Most)[] fields)
    {
        var kept = new JsonObject();
        foreach (var (name, most) in fields)
        {
            kept[name] = Text(entry, name, most);
        }
        return kept;
    }

    private static JsonObject Zone(JsonElement entry)
    {
        var zone = new JsonObject { ["nom"] = Text(entry, "nom", MaximumName) };
        zone["membres"] = entry.TryGetProperty("membres", out var members) && members.ValueKind == JsonValueKind.Array
            ? new JsonArray([.. members.EnumerateArray().Where(member => member.ValueKind == JsonValueKind.String).Take(MaximumDevices).Select(member => (JsonNode)Bounded(member.GetString() ?? string.Empty, MaximumName))])
            : [];
        return zone;
    }

    private static JsonObject Vlan(JsonElement entry)
    {
        var vlan = new JsonObject { ["nom"] = Text(entry, "nom", MaximumName) };
        if (entry.TryGetProperty("numero", out var number) && number.ValueKind == JsonValueKind.Number && number.TryGetInt32(out var value))
        {
            vlan["numero"] = value;
        }
        return vlan;
    }

    private static string Bounded(string text, int most)
    {
        var line = text.ReplaceLineEndings(" ").Trim();
        return line.Length > most ? line[..most] : line;
    }

    private static string Text(JsonElement entry, string name, int most) =>
        entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? Bounded(value.GetString() ?? string.Empty, most) : string.Empty;
}
