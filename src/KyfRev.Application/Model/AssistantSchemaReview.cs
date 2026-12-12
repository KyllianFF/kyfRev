using System.Text.Json;

namespace KyfRev.Application.Model;

/// <summary>Les familles de constats que l'assistant juge sur un schéma réseau (rangée 47C) ; la cohérence, elle, se calcule sur place.</summary>
public enum AssistantSchemaFamily
{
    /// <summary>Un risque : pas de pare-feu, un lien unique, des zones mélangées.</summary>
    Security,

    /// <summary>Un plan difficile à lire : des noms ambigus, des zones qui ne se distinguent pas.</summary>
    Readability,
}

/// <summary>Un point de vigilance relevé par l'assistant : rien n'est modifié dans le schéma.</summary>
/// <param name="Family">Sa famille.</param>
/// <param name="Element">L'équipement ou le lien concerné, par son identifiant ; vide : le schéma entier.</param>
/// <param name="Title">Le constat, en une ligne.</param>
/// <param name="Detail">Ce qu'il implique et la correction conseillée.</param>
public sealed record AssistantSchemaFinding(AssistantSchemaFamily Family, string Element, string Title, string Detail);

/// <summary>
/// La revue d'un schéma réseau : la demande faite à l'assistant et la lecture de sa réponse. Le schéma part comme une
/// description (noms, types, adresses, VLAN, liens), jamais comme un fichier ; la réponse est une donnée, où un constat qui
/// vise un élément inconnu perd sa place sur le plan.
/// </summary>
public static class AssistantSchemaReview
{
    /// <summary>Au plus ce nombre de constats est gardé.</summary>
    public const int Maximum = 8;

    /// <summary>Au-delà de cette longueur, la description d'un schéma n'est pas envoyée.</summary>
    public const int MaximumLength = 60_000;

    /// <summary>La forme de la réponse attendue.</summary>
    public const string Schema =
        """{"type":"object","properties":{"constats":{"type":"array","maxItems":8,"items":{"type":"object","properties":{"famille":{"type":"string","enum":["securite","lisibilite"]},"element":{"type":"string"},"titre":{"type":"string"},"detail":{"type":"string"}},"required":["famille","element","titre","detail"],"additionalProperties":false}}},"required":["constats"],"additionalProperties":false}""";

    /// <summary>Ce qui dit à l'assistant comment remplir la réponse : ajouté aux consignes, que la personne ne récrit pas.</summary>
    internal const string Format =
        "Forme de la réponse, pour chaque constat :\n"
        + "- « famille » : « securite » ou « lisibilite » ;\n"
        + "- « element » est l'identifiant entre crochets de l'équipement ou du lien concerné, copié tel quel ; vide si le constat vaut pour tout le schéma ;\n"
        + "- « titre » tient en une ligne, « detail » en deux phrases au plus, avec la correction conseillée ;\n"
        + "- les adresses en double, les masques et les VLAN incohérents sont déjà relevés par l'application : ne les répète pas ;\n"
        + "- au plus 8 constats, les plus importants d'abord. Si rien n'appelle la vigilance, aucun.";

    private const int MaximumTitle = 160;
    private const int MaximumDetail = 500;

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
    /// Les constats lus dans la réponse : au plus <see cref="Maximum"/>, chacun avec un titre. Un élément qui n'est pas de
    /// ce schéma est oublié, le constat reste. Rien : la réponse n'a pas la forme attendue.
    /// </summary>
    public static IReadOnlyList<AssistantSchemaFinding>? Read(string answer, IReadOnlyCollection<string> elements)
    {
        ArgumentNullException.ThrowIfNull(answer);
        ArgumentNullException.ThrowIfNull(elements);
        try
        {
            using var document = JsonDocument.Parse(answer);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("constats", out var entries)
                || entries.ValueKind != JsonValueKind.Array)
            {
                return null;
            }
            var kept = new List<AssistantSchemaFinding>();
            foreach (var entry in entries.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object))
            {
                if (kept.Count < Maximum && Finding(entry, elements) is { } finding && !kept.Exists(other => other.Element == finding.Element && other.Title == finding.Title))
                {
                    kept.Add(finding);
                }
            }
            return kept;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static AssistantSchemaFinding? Finding(JsonElement entry, IReadOnlyCollection<string> elements)
    {
        AssistantSchemaFamily? family = Text(entry, "famille") switch
        {
            "securite" => AssistantSchemaFamily.Security,
            "lisibilite" => AssistantSchemaFamily.Readability,
            _ => null,
        };
        var title = Bounded(Text(entry, "titre"), MaximumTitle);
        if (family is not { } kind || title.Length == 0)
        {
            return null;
        }
        var element = Text(entry, "element").Trim('[', ']');
        return new AssistantSchemaFinding(kind, elements.Contains(element) ? element : string.Empty, title, Bounded(Text(entry, "detail"), MaximumDetail));
    }

    private static string Bounded(string text, int maximum)
    {
        var line = text.ReplaceLineEndings(" ").Trim();
        return line.Length > maximum ? line[..maximum] : line;
    }

    private static string Text(JsonElement entry, string name) =>
        entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? (value.GetString() ?? string.Empty).Trim() : string.Empty;
}
