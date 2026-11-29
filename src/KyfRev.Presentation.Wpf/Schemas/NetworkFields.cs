using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Windows;

namespace KyfRev.Presentation.Wpf.Schemas;

/// <summary>Un champ qu'un schéma inséré cache en révision (rangée 34A), tel que la page des dessins l'a dessiné.</summary>
/// <param name="Id">Son identifiant dans le schéma (« adresse:d_sw2 »), stable d'un dessin à l'autre.</param>
/// <param name="Kind">Ce qu'il est : <c>adresses</c>, <c>vlan</c>, <c>interfaces</c> ou <c>noms</c>.</param>
/// <param name="Label">Ce qu'en disent la liste et le lecteur d'écran : « Adresse de SW-Étage2 ».</param>
/// <param name="Value">Ce qu'il cache : la réponse attendue.</param>
/// <param name="Revealed">Dessiné avec sa valeur.</param>
/// <param name="Box">Sa place sur l'image, en fractions de sa largeur et de sa hauteur ; rien si elle n'a pas pu se mesurer.</param>
public sealed record NetworkField(string Id, string Kind, string Label, string Value, bool Revealed, Rect? Box);

/// <summary>
/// Ce que l'application échange avec la page des dessins pour les champs cachés (34A) : le masque s'ajoute au texte du schéma,
/// le temps du dessin seulement, et les champs reviennent dans l'image, dans une balise <c>metadata</c>.
/// </summary>
public static partial class NetworkFields
{
    /// <summary>La clé que la page des dessins retire du texte avant de le lire.</summary>
    public const string MaskKey = "kyfrevMasque";

    /// <summary>
    /// Le texte à dessiner pour cacher <paramref name="kinds"/>, sauf les champs déjà dévoilés. Sans genre, ou pour un texte qui
    /// n'est pas un objet JSON, le texte tel quel.
    /// </summary>
    public static string Masked(string text, IReadOnlyList<string> kinds, IEnumerable<string> revealed)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(kinds);
        ArgumentNullException.ThrowIfNull(revealed);
        if (kinds.Count == 0)
        {
            return text;
        }
        JsonObject? schema;
        try
        {
            schema = JsonNode.Parse(text) as JsonObject;
        }
        catch (JsonException)
        {
            return text;
        }
        if (schema is null)
        {
            return text;
        }
        schema[MaskKey] = new JsonObject
        {
            ["genres"] = new JsonArray([.. kinds.Select(kind => (JsonNode)JsonValue.Create(kind)!)]),
            ["devoiles"] = new JsonArray([.. revealed.Order(StringComparer.Ordinal).Select(id => (JsonNode)JsonValue.Create(id)!)]),
        };
        return schema.ToJsonString();
    }

    /// <summary>
    /// Les champs d'une image dessinée (son adresse <c>data:</c>, en SVG) ; aucun si elle n'en porte pas. Un champ mal formé est
    /// laissé de côté.
    /// </summary>
    public static IReadOnlyList<NetworkField> Read(string? image)
    {
        if (SvgOf(image) is not { } svg || Metadata().Match(svg) is not { Success: true } found)
        {
            return [];
        }
        JsonArray? list;
        try
        {
            list = JsonNode.Parse(WebUtility.HtmlDecode(found.Groups[1].Value)) as JsonArray;
        }
        catch (JsonException)
        {
            return [];
        }
        var fields = new List<NetworkField>();
        foreach (var item in (list ?? []).OfType<JsonObject>())
        {
            if (Text(item["id"]) is { Length: > 0 } id && Text(item["genre"]) is { } kind && Text(item["libelle"]) is { } label && Text(item["valeur"]) is { } value
                && fields.TrueForAll(known => known.Id != id))
            {
                fields.Add(new NetworkField(id, kind, label, value, item["devoile"] is JsonValue shown && shown.GetValueKind() == JsonValueKind.True, BoxOf(item["boite"])));
            }
        }
        return fields;
    }

    /// <summary>Le SVG d'une adresse <c>data:image/svg+xml;base64,…</c> ; rien pour autre chose.</summary>
    private static string? SvgOf(string? image)
    {
        const string prefix = "data:image/svg+xml;base64,";
        if (image is null || !image.StartsWith(prefix, StringComparison.Ordinal))
        {
            return null;
        }
        try
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(image[prefix.Length..]));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static Rect? BoxOf(JsonNode? node)
    {
        if (node is not JsonArray { Count: 4 } box)
        {
            return null;
        }
        var numbers = box.Select(value => value is JsonValue number && number.TryGetValue<double>(out var read) && double.IsFinite(read) ? read : double.NaN).ToArray();
        return numbers.Any(double.IsNaN) || numbers[2] <= 0 || numbers[3] <= 0 ? null : new Rect(numbers[0], numbers[1], numbers[2], numbers[3]);
    }

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.GetValueKind() == JsonValueKind.String ? value.GetValue<string>() : null;

    [GeneratedRegex("<metadata[^>]*id=\"kyfrev-champs\"[^>]*>([\\s\\S]*?)</metadata>")]
    private static partial Regex Metadata();
}
