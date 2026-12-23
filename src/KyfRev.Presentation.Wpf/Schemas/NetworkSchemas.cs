using System.Text.RegularExpressions;
using KyfRev.Application.Model;
using KyfRev.Domain.Reviews;
using KyfRev.Modules.Schemas;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Schemas;

/// <summary>Ce que les fiches demandent au module Schémas réseau : le dessin d'un bloc, l'insertion, l'ouverture de l'éditeur.</summary>
public interface INetworkSchemas
{
    /// <summary>Le module est actif pour ce coffre.</summary>
    bool IsActive { get; }

    /// <summary>Le texte d'un schéma ; rien s'il ne se lit pas.</summary>
    Task<string?> ReadAsync(string id);

    /// <summary>Les schémas du coffre, pour en insérer un.</summary>
    Task<IReadOnlyList<SchemaSummary>> ListAsync();

    /// <summary>Crée un schéma vide ; rend son identifiant, rien s'il est refusé.</summary>
    Task<string?> CreateAsync(string title);

    /// <summary>Copie un schéma ; rend l'identifiant de la copie, rien si elle est refusée.</summary>
    Task<string?> DuplicateAsync(string id);

    /// <summary>Ouvre l'éditeur sur ce schéma ; le fermer revient à la vue d'où il a été ouvert.</summary>
    void Open(string id);

    /// <summary>Ouvre l'éditeur sur un équipement du schéma (34D), choisi, sur sa page ; le fermer revient d'où l'on vient.</summary>
    void OpenAt(string id, string device, string? page) => Open(id);

    /// <summary>Ouvre les réglages de « S'entraîner au dépannage » (34B) sur ce schéma ; les fermer revient d'où l'on vient.</summary>
    void Troubleshoot(string id) => Open(id);

    /// <summary>
    /// Ouvre les réglages de « Refaire ce schéma de mémoire » (34C) ; les fermer revient d'où l'on vient. Depuis une fiche en
    /// révision, <paramref name="outcome"/> reçoit l'issue choisie (« Valider », « J'avais oublié »), une fois revenu à la fiche ;
    /// rien : l'issue ne s'écrit nulle part.
    /// </summary>
    void RebuildFromMemory(string id, Action<ReviewRecall>? outcome = null) => Open(id);

    /// <summary>Les équipements des schémas du coffre, pour les marquer dans les fiches (34D) ; aucun sans le module.</summary>
    Task<IReadOnlyList<SchemaDevices>> DevicesAsync() => Task.FromResult<IReadOnlyList<SchemaDevices>>([]);

    /// <summary>La page choisie dans les fiches pour un schéma à plusieurs pages (elle s'imprime) ; rien : la première.</summary>
    string? ChosenPage(string id);

    /// <summary>Retient la page à montrer d'un schéma, dans les fiches et à l'impression, le temps de la session.</summary>
    void ChoosePage(string id, string page);

    /// <summary>
    /// Le texte d'un schéma, ses images (37C) jointes pour le dessin des fiches : la page qui dessine ne lit pas le coffre.
    /// Sans images, ou sans module, le texte tel quel.
    /// </summary>
    Task<string> WithImagesAsync(string text) => Task.FromResult(text);
}

/// <summary>Une page d'un schéma à plusieurs pages (30A).</summary>
public sealed record SchemaPage(string Id, string Name);

/// <summary>
/// Les pages d'un schéma, pour l'aperçu des fiches (30A). Le dessin montre la première page du schéma : pour en montrer une autre,
/// elle passe en tête du texte dessiné, le schéma lui-même ne change pas.
/// </summary>
public static class NetworkPages
{
    /// <summary>Les pages d'un schéma qui en a plusieurs, dans leur ordre ; aucune s'il n'en a qu'une ou s'il ne se lit pas.</summary>
    public static IReadOnlyList<SchemaPage> Of(string? text)
    {
        if (Pages(text) is not { } pages)
        {
            return [];
        }
        var found = new List<SchemaPage>();
        foreach (var node in pages)
        {
            if (node is System.Text.Json.Nodes.JsonObject page
                && Text(page["id"]) is { Length: > 0 } id
                && found.TrueForAll(known => known.Id != id))
            {
                found.Add(new SchemaPage(id, Text(page["nom"])?.Trim() is { Length: > 0 } name ? name : $"Page {found.Count + 1}"));
            }
        }
        return found.Count >= 2 ? found : [];
    }

    /// <summary>Le texte à dessiner pour montrer <paramref name="page"/> : elle passe en tête des pages. Une page inconnue : le texte tel quel.</summary>
    public static string Showing(string text, string? page)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (page is null || Pages(text) is not { } pages || pages.Root is not System.Text.Json.Nodes.JsonObject schema)
        {
            return text;
        }
        var chosen = pages.FirstOrDefault(node => node is System.Text.Json.Nodes.JsonObject candidate && Text(candidate["id"]) == page);
        if (chosen is null || pages.IndexOf(chosen) == 0)
        {
            return text;
        }
        pages.Remove(chosen);
        pages.Insert(0, chosen);
        return schema.ToJsonString();
    }

    private static System.Text.Json.Nodes.JsonArray? Pages(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || !text.TrimStart().StartsWith('{'))
        {
            return null;
        }
        try
        {
            return System.Text.Json.Nodes.JsonNode.Parse(text) is System.Text.Json.Nodes.JsonObject schema ? schema["pages"] as System.Text.Json.Nodes.JsonArray : null;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    private static string? Text(System.Text.Json.Nodes.JsonNode? node) =>
        node is System.Text.Json.Nodes.JsonValue value && value.GetValueKind() == System.Text.Json.JsonValueKind.String ? value.GetValue<string>() : null;
}

/// <summary>Le bloc qu'une fiche écrit pour citer un schéma, tel que la 0.x l'écrit.</summary>
public static partial class NetworkBlock
{
    /// <summary>Le langage du bloc.</summary>
    public const string Language = "reseau";

    /// <summary>La clé sous laquelle les vues trouvent le module, dans les ressources de l'application.</summary>
    public const string ResourceKey = "Kyf.NetworkSchemas";

    /// <summary>Le contenu du bloc qui cite ce schéma.</summary>
    public static string Reference(string id) => $"schema: {id}";

    /// <summary>La ligne du bloc qui dit ce que la révision cache dans le schéma (34A), sous <c>schema:</c>.</summary>
    public const string HiddenKey = "reviser-cache";

    /// <summary>La ligne du bloc par laquelle une fiche demande de refaire le schéma de mémoire en révision (34C).</summary>
    public const string ReviseKey = "reviser";

    /// <summary>La valeur de cette ligne : <c>reviser: de-memoire</c>.</summary>
    public const string FromMemoryValue = "de-memoire";

    /// <summary>
    /// La fiche demande de refaire ce schéma de mémoire en révision (34C) : une ligne <c>reviser: de-memoire</c> sous
    /// <c>schema:</c>. Sans elle, rien ne change.
    /// </summary>
    public static bool FromMemoryOf(string? source) =>
        ReferenceOf(source) is not null
        && LinesOf(source).Skip(1).Select(line => SettingPattern().Match(line))
            .Any(setting => setting.Groups[1].Value.Equals(ReviseKey, StringComparison.OrdinalIgnoreCase)
                && setting.Groups[2].Value.Trim().Equals(FromMemoryValue, StringComparison.OrdinalIgnoreCase));

    /// <summary>Ce que la révision peut cacher, dans l'ordre où la ligne l'écrit et où l'onglet « Schéma » le propose.</summary>
    public static IReadOnlyList<string> HiddenKinds { get; } = ["adresses", "vlan", "interfaces", "noms"];

    /// <summary>
    /// L'identifiant cité par un bloc ; rien si ce n'est pas une référence. La première ligne cite le schéma ; les suivantes,
    /// s'il y en a, sont des réglages <c>clé: valeur</c> (une ligne <c>reviser-cache:</c>, 34A).
    /// </summary>
    public static string? ReferenceOf(string? source)
    {
        var lines = LinesOf(source);
        if (lines.Count == 0 || ReferencePattern().Match(lines[0]) is not { Success: true } found)
        {
            return null;
        }
        return lines.Skip(1).All(line => SettingPattern().IsMatch(line)) ? found.Groups[1].Value : null;
    }

    /// <summary>Ce que la révision cache dans ce schéma (34A), dans l'ordre connu ; rien sans ligne <c>reviser-cache:</c>.</summary>
    public static IReadOnlyList<string> HiddenOf(string? source)
    {
        if (ReferenceOf(source) is null)
        {
            return [];
        }
        var words = LinesOf(source).Skip(1)
            .Select(line => SettingPattern().Match(line))
            .Where(setting => setting.Groups[1].Value.Equals(HiddenKey, StringComparison.OrdinalIgnoreCase))
            .SelectMany(setting => setting.Groups[2].Value.Split([',', ';', ' ', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. HiddenKinds.Where(words.Contains)];
    }

    /// <summary>
    /// Le bloc qui cache <paramref name="kinds"/> en révision : la ligne <c>reviser-cache:</c> se pose juste sous <c>schema:</c>,
    /// ou s'en va si rien n'est caché ; le reste du bloc ne change pas. Un bloc qui ne cite pas de schéma reste tel quel.
    /// </summary>
    public static string WithHidden(string source, IEnumerable<string> kinds)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(kinds);
        if (ReferenceOf(source) is null)
        {
            return source;
        }
        var wanted = kinds.ToHashSet(StringComparer.Ordinal);
        var lines = LinesOf(source);
        var kept = lines.Skip(1).Where(line => !SettingPattern().Match(line).Groups[1].Value.Equals(HiddenKey, StringComparison.OrdinalIgnoreCase));
        var hidden = HiddenKinds.Where(wanted.Contains).ToList();
        IEnumerable<string> written = hidden.Count > 0 ? [lines[0], $"{HiddenKey}: {string.Join(", ", hidden)}", .. kept] : [lines[0], .. kept];
        return string.Join('\n', written);
    }

    /// <summary>
    /// Le bloc qui demande, ou non, de refaire le schéma de mémoire en révision (34C) : la ligne <c>reviser: de-memoire</c> se
    /// pose à la fin du bloc, ou s'en va ; le reste ne change pas. Un bloc qui ne cite pas de schéma reste tel quel.
    /// </summary>
    public static string WithFromMemory(string source, bool fromMemory)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (ReferenceOf(source) is null || FromMemoryOf(source) == fromMemory)
        {
            return source;
        }
        var lines = LinesOf(source);
        var kept = lines.Where(line => !SettingPattern().Match(line).Groups[1].Value.Equals(ReviseKey, StringComparison.OrdinalIgnoreCase));
        var written = fromMemory ? [.. kept, $"{ReviseKey}: {FromMemoryValue}"] : kept;
        return string.Join('\n', written);
    }

    private static List<string> LinesOf(string? source) =>
        [.. (source ?? string.Empty).ReplaceLineEndings("\n").Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0)];

    /// <summary>Le bloc contient le schéma lui-même : le format 1 de la 0.x.</summary>
    public static bool IsInline(string? source) => (source ?? string.Empty).TrimStart().StartsWith('{');

    /// <summary>Le texte à dessiner pour ce bloc ; rien si le bloc ne mène à aucun schéma.</summary>
    public static async Task<string?> TextOfAsync(INetworkSchemas schemas, string? source)
    {
        ArgumentNullException.ThrowIfNull(schemas);
        if (ReferenceOf(source) is { } id)
        {
            return await schemas.ReadAsync(id).ConfigureAwait(true) is { } text ? await schemas.WithImagesAsync(text).ConfigureAwait(true) : null;
        }
        return IsInline(source) ? source : null;
    }

    [GeneratedRegex(@"^\s*schema\s*:\s*(s_[0-9A-Za-z]{26})\s*$")]
    private static partial Regex ReferencePattern();

    [GeneratedRegex(@"^([a-z][a-z-]*)\s*:\s*(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex SettingPattern();
}

/// <summary>Le module tel qu'il est : ses cas d'usage changent avec le coffre, et il peut ne pas être actif.</summary>
public sealed class NetworkSchemas(Func<SchemaUseCases?> current, Func<ShellViewModel?> shell) : INetworkSchemas
{
    private const string EmptySchema = """{"format":2,"id":"","titre":""}""";

    private readonly Dictionary<string, string> _pages = new(StringComparer.Ordinal);

    /// <inheritdoc/>
    public bool IsActive => current() is not null;

    /// <inheritdoc/>
    public async Task<string?> ReadAsync(string id)
    {
        if (current() is not { } schemas)
        {
            return null;
        }
        var read = await Task.Run(() => schemas.Read(id)).ConfigureAwait(true);
        return read.Succeeded ? read.Value.Text : null;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SchemaSummary>> ListAsync()
    {
        if (current() is not { } schemas)
        {
            return [];
        }
        var list = await Task.Run(schemas.Schemas).ConfigureAwait(true);
        return list.Succeeded ? list.Value : [];
    }

    /// <inheritdoc/>
    public async Task<string?> CreateAsync(string title)
    {
        if (current() is not { } schemas)
        {
            return null;
        }
        var node = System.Text.Json.Nodes.JsonNode.Parse(EmptySchema)!;
        node["titre"] = title;
        var text = node.ToJsonString();
        var created = await Task.Run(() => schemas.Create(text)).ConfigureAwait(true);
        return created.Succeeded ? created.Value.Id : null;
    }

    /// <inheritdoc/>
    public async Task<string?> DuplicateAsync(string id)
    {
        if (current() is not { } schemas)
        {
            return null;
        }
        var copy = await Task.Run(() => schemas.Duplicate(id)).ConfigureAwait(true);
        return copy.Succeeded ? copy.Value.Id : null;
    }

    /// <inheritdoc/>
    public string? ChosenPage(string id) => _pages.GetValueOrDefault(id);

    /// <inheritdoc/>
    public void ChoosePage(string id, string page) => _pages[id] = page;

    /// <inheritdoc/>
    public void Open(string id) => Open(new SchemaOpening(id));

    /// <inheritdoc/>
    public void OpenAt(string id, string device, string? page) => Open(new SchemaOpening(id, device, page));

    /// <inheritdoc/>
    public void Troubleshoot(string id) => Open(new SchemaOpening(id, Troubleshoot: true));

    /// <inheritdoc/>
    public void RebuildFromMemory(string id, Action<ReviewRecall>? outcome = null) => Open(new SchemaOpening(id, FromMemory: true, InReview: outcome is not null), outcome);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SchemaDevices>> DevicesAsync()
    {
        if (current() is not { } schemas)
        {
            return [];
        }
        return await Task.Run(() => _devices.Of(schemas)).ConfigureAwait(true);
    }

    private readonly SchemaDeviceIndex _devices = new();

    /// <summary>La clé où le dessin des fiches trouve les images d'un schéma ; elle n'est jamais écrite dans le coffre.</summary>
    internal const string ImagesKey = "kyfrevImages";

    /// <summary>Les images jointes au dessin d'un schéma ne dépassent pas ce poids, toutes ensemble : au-delà, les autres restent dehors.</summary>
    internal const int ImagesLimit = 24 * 1024 * 1024;

    /// <inheritdoc/>
    public async Task<string> WithImagesAsync(string text)
    {
        if (current() is not { } schemas || !text.Contains("\"image\"", StringComparison.Ordinal))
        {
            return text;
        }
        return await Task.Run(() => JoinImages(schemas, text)).ConfigureAwait(true);
    }

    /// <summary>Le texte du schéma, avec ses images en adresses <c>data:</c> sous <see cref="ImagesKey"/> ; une image illisible est laissée.</summary>
    internal static string JoinImages(SchemaUseCases schemas, string text)
    {
        System.Text.Json.Nodes.JsonObject? root;
        try
        {
            root = System.Text.Json.Nodes.JsonNode.Parse(text) as System.Text.Json.Nodes.JsonObject;
        }
        catch (System.Text.Json.JsonException)
        {
            return text;
        }
        if (root?["annotations"] is not System.Text.Json.Nodes.JsonArray annotations)
        {
            return text;
        }
        var images = new System.Text.Json.Nodes.JsonObject();
        var total = 0L;
        foreach (var name in annotations.OfType<System.Text.Json.Nodes.JsonObject>()
            .Where(n => n["forme"]?.GetValueKind() == System.Text.Json.JsonValueKind.String && n["forme"]!.GetValue<string>() == "image")
            .Select(n => n["fichier"]?.GetValueKind() == System.Text.Json.JsonValueKind.String ? n["fichier"]!.GetValue<string>() : null)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal))
        {
            if (schemas.ReadImage(name) is not { Succeeded: true } read || total + read.Value.Bytes.Length > ImagesLimit)
            {
                continue;
            }
            total += read.Value.Bytes.Length;
            images[name] = $"data:{read.Value.Type};base64,{Convert.ToBase64String(read.Value.Bytes)}";
        }
        if (images.Count == 0)
        {
            return text;
        }
        root[ImagesKey] = images;
        return root.ToJsonString();
    }

    private void Open(SchemaOpening opening, Action<ReviewRecall>? outcome = null)
    {
        if (shell() is { } view && view.AllNavigation.FirstOrDefault(item => item.Id == SchemasModule.ModuleId) is { Page: SchemasPageViewModel page } entry)
        {
            var from = view.Current;
            // Ouvert une fois la vue affichée, et jamais si l'on reste sur la page d'avant.
            view.GoTo(entry, () => page.OpenFrom(opening, () => view.GoTo(from), outcome));
        }
    }
}
