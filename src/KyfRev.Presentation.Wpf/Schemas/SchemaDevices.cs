using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using KyfRev.Modules.Schemas;
using KyfRev.Rendering;

namespace KyfRev.Presentation.Wpf.Schemas;

/// <summary>Un équipement d'un schéma, tel que les fiches peuvent le citer (rangée 34D).</summary>
/// <param name="Id">Son identifiant dans le schéma.</param>
/// <param name="Name">Son nom.</param>
/// <param name="HostName">Son nom d'hôte ; rien s'il n'en a pas.</param>
/// <param name="Type">Son type, en clair (« Switch administrable »).</param>
/// <param name="TypeKey">Son type, tel que le schéma l'écrit (« switch »).</param>
/// <param name="Page">Sa page, dans un schéma à plusieurs pages.</param>
/// <param name="ShownAddress">L'adresse que le dessin montre sous lui : sa gestion, sinon sa première adresse.</param>
/// <param name="Addresses">Toutes ses adresses, avec leur masque quand il est connu.</param>
/// <param name="Vlans">Les VLAN de ses ports, dans l'ordre.</param>
/// <param name="Native">Le VLAN natif de ses trunks ; rien s'il n'en a pas.</param>
/// <param name="Ports">Le nombre de ses ports.</param>
public sealed record SchemaDevice(string Id, string Name, string? HostName, string Type, string TypeKey, string? Page, string? ShownAddress, IReadOnlyList<string> Addresses, IReadOnlyList<string> Vlans, string? Native, int Ports);

/// <summary>Un VLAN d'un schéma.</summary>
/// <param name="Number">Son numéro.</param>
/// <param name="Name">Son nom.</param>
/// <param name="Subnets">Ses sous-réseaux.</param>
public sealed record SchemaVlan(int Number, string Name, IReadOnlyList<string> Subnets);

/// <summary>
/// Ce qu'un schéma du coffre marque dans les fiches (34D) : ses équipements et ses VLAN, et son réglage (noms et adresses par
/// défaut, VLAN non). Un schéma de l'ancien format (0.x) n'est pas lu : il ne marque rien.
/// </summary>
/// <param name="Id">Le schéma.</param>
/// <param name="Title">Son titre.</param>
/// <param name="Pages">Le nom de chaque page, par identifiant ; aucune pour un schéma d'une page.</param>
/// <param name="MarksNames">Les noms d'équipements et d'hôtes se marquent.</param>
/// <param name="MarksAddresses">Les adresses se marquent.</param>
/// <param name="MarksVlans">Les VLAN se marquent, écrits « VLAN 30 ».</param>
/// <param name="Devices">Ses équipements.</param>
/// <param name="Vlans">Ses VLAN.</param>
public sealed record SchemaDevices(string Id, string Title, IReadOnlyDictionary<string, string> Pages, bool MarksNames, bool MarksAddresses, bool MarksVlans, IReadOnlyList<SchemaDevice> Devices, IReadOnlyList<SchemaVlan> Vlans)
{
    /// <summary>Le nom d'une page, s'il y en a plusieurs ; rien sinon.</summary>
    public string? PageName(string? page) => page is not null && Pages.TryGetValue(page, out var name) ? name : null;

    /// <summary>Lit un schéma ; rien s'il n'est pas du format 2, 3 ou 4, ou ne se lit pas.</summary>
    public static SchemaDevices? Read(string id, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        JsonObject? root;
        try
        {
            root = JsonNode.Parse(text) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
        if (root is null || Number(root["format"]) is not (2 or 3 or 4))
        {
            return null;
        }
        var marking = root["marquage"] as JsonObject;
        var pages = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var page in Objects(root["pages"]))
        {
            if (Text(page["id"]) is { Length: > 0 } pageId && !pages.ContainsKey(pageId))
            {
                pages[pageId] = Text(page["nom"])?.Trim() is { Length: > 0 } name ? name : string.Create(CultureInfo.InvariantCulture, $"Page {pages.Count + 1}");
            }
        }
        return new SchemaDevices(
            id,
            Text(root["titre"]) is { Length: > 0 } title ? title : NetworkText.UntitledSchema,
            pages.Count >= 2 ? pages : new Dictionary<string, string>(StringComparer.Ordinal),
            Flag(marking?["noms"]) ?? true,
            Flag(marking?["adresses"]) ?? true,
            Flag(marking?["vlan"]) ?? false,
            [.. Objects(root["equipements"]).Select(DeviceOf).OfType<SchemaDevice>()],
            [.. Objects(root["vlans"]).Select(VlanOf).OfType<SchemaVlan>()]);
    }

    private static SchemaDevice? DeviceOf(JsonObject device)
    {
        if (Text(device["id"]) is not { Length: > 0 } id || Text(device["nom"])?.Trim() is not { Length: > 0 } name)
        {
            return null;
        }
        var addresses = new List<string>();
        var management = Text((device["gestion"] as JsonObject)?["adresse"])?.Trim();
        if (management is { Length: > 0 })
        {
            addresses.Add(management);
        }
        var vlans = new List<string>();
        string? native = null;
        var ports = 0;
        foreach (var port in Objects(device["interfaces"]))
        {
            if (Text(port["nature"]) != "vlan" && Text(port["genre"]) != "virtuel")
            {
                ports++;
            }
            foreach (var address in Objects(port["adresses"]))
            {
                if (Text(address["adresse"])?.Trim() is { Length: > 0 } written)
                {
                    addresses.Add(Number(address["prefixe"]) is { } prefix ? string.Create(CultureInfo.InvariantCulture, $"{written}/{prefix}") : written);
                }
            }
            if (port["vlan"] is JsonObject vlan)
            {
                AddVlan(vlans, Number(vlan["acces"]));
                AddVlan(vlans, Number(vlan["voix"]));
                foreach (var tagged in (Text(vlan["tagues"]) ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    AddVlan(vlans, tagged);
                }
                if (Number(vlan["natif"]) is { } nativeNumber)
                {
                    native ??= nativeNumber.ToString(CultureInfo.InvariantCulture);
                }
            }
        }
        var shown = management is { Length: > 0 } ? management : addresses.FirstOrDefault();
        var type = Text(device["type"]) ?? "generique";
        return new SchemaDevice(
            id,
            name,
            Text(device["nomHote"])?.Trim() is { Length: > 0 } host ? host : null,
            DeviceTypes.NameOf(type),
            type,
            Text(device["page"]),
            shown,
            [.. addresses.Distinct(StringComparer.Ordinal)],
            [.. vlans.OrderBy(vlan => int.TryParse(vlan.Split('-')[0], NumberStyles.None, CultureInfo.InvariantCulture, out var first) ? first : int.MaxValue).ThenBy(vlan => vlan, StringComparer.Ordinal)],
            native,
            ports);
    }

    private static void AddVlan(List<string> vlans, long? number) => AddVlan(vlans, number?.ToString(CultureInfo.InvariantCulture));

    private static void AddVlan(List<string> vlans, string? vlan)
    {
        if (vlan is { Length: > 0 } && !vlans.Contains(vlan))
        {
            vlans.Add(vlan);
        }
    }

    private static SchemaVlan? VlanOf(JsonObject vlan) =>
        Number(vlan["numero"]) is { } number and > 0 and < 4096
            ? new SchemaVlan((int)number, Text(vlan["nom"]) ?? string.Empty, [.. (vlan["sousReseaux"] as JsonArray ?? []).Select(Text).OfType<string>()])
            : null;

    private static IEnumerable<JsonObject> Objects(JsonNode? node) => (node as JsonArray ?? []).OfType<JsonObject>();

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.GetValueKind() == JsonValueKind.String ? value.GetValue<string>() : null;

    private static bool? Flag(JsonNode? node) =>
        node is JsonValue value && value.GetValueKind() is JsonValueKind.True or JsonValueKind.False ? value.GetValue<bool>() : null;

    private static long? Number(JsonNode? node) =>
        node is JsonValue value && value.GetValueKind() == JsonValueKind.Number && value.TryGetValue<long>(out var number) ? number : null;
}

/// <summary>Ce qu'un nom marqué dans une fiche désigne (34D) : un équipement d'un schéma, ou un VLAN.</summary>
/// <param name="Schema">Le schéma.</param>
/// <param name="Device">L'équipement ; rien pour un VLAN.</param>
/// <param name="Vlan">Le VLAN ; rien pour un équipement.</param>
/// <param name="Kind">Ce qui le nomme dans la fiche.</param>
public sealed record DeviceMention(SchemaDevices Schema, SchemaDevice? Device, SchemaVlan? Vlan, MentionKind Kind);

/// <summary>Ce qui nomme un équipement dans une fiche.</summary>
public enum MentionKind
{
    /// <summary>Son nom.</summary>
    Name,

    /// <summary>Son nom d'hôte.</summary>
    HostName,

    /// <summary>Une de ses adresses.</summary>
    Address,

    /// <summary>Un VLAN, écrit avec son mot.</summary>
    Vlan,
}

/// <summary>Un nom d'équipement, une adresse ou un VLAN marqué dans le texte affiché d'une fiche (34D).</summary>
/// <param name="Start">Son début.</param>
/// <param name="End">Sa fin.</param>
/// <param name="Targets">Ce qu'il désigne, dans l'ordre des schémas.</param>
public sealed record DeviceMark(int Start, int End, IReadOnlyList<DeviceMention> Targets);

/// <summary>Les équipements des schémas, cherchés dans le texte d'une fiche (34D).</summary>
public static class DeviceMentions
{
    /// <summary>Les noms marqués d'une fiche, selon le réglage de chaque schéma ; hors de ce qui est déjà marqué.</summary>
    /// <param name="map">Le texte affiché.</param>
    /// <param name="schemas">Les schémas du coffre.</param>
    /// <param name="taken">Ce qui est déjà marqué : passages, définitions, mots définis.</param>
    public static IReadOnlyList<DeviceMark> Find(TextMap map, IReadOnlyList<SchemaDevices> schemas, IReadOnlyList<(int Start, int End)> taken)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(schemas);
        var mentions = new Dictionary<string, DeviceMention>(StringComparer.Ordinal);
        var terms = new List<ExactTerm>();
        void Add(string text, DeviceMention mention, bool isVlan = false)
        {
            var key = string.Create(CultureInfo.InvariantCulture, $"{mentions.Count}");
            mentions[key] = mention;
            terms.Add(new ExactTerm(key, text, isVlan));
        }
        foreach (var schema in schemas)
        {
            foreach (var device in schema.Devices)
            {
                if (schema.MarksNames)
                {
                    Add(device.Name, new DeviceMention(schema, device, null, MentionKind.Name));
                    if (device.HostName is { } host && host != device.Name)
                    {
                        Add(host, new DeviceMention(schema, device, null, MentionKind.HostName));
                    }
                }
                if (schema.MarksAddresses)
                {
                    foreach (var address in device.Addresses.SelectMany(WithAndWithoutMask).Distinct(StringComparer.Ordinal))
                    {
                        Add(address, new DeviceMention(schema, device, null, MentionKind.Address));
                    }
                }
            }
            if (schema.MarksVlans)
            {
                foreach (var vlan in schema.Vlans)
                {
                    Add(vlan.Number.ToString(CultureInfo.InvariantCulture), new DeviceMention(schema, null, vlan, MentionKind.Vlan), isVlan: true);
                }
            }
        }
        return
        [
            .. ExactTerms.Find(map, terms, taken).Select(found => new DeviceMark(found.Start, found.End, [.. found.Keys.Select(key => mentions[key])])),
        ];
    }

    /// <summary>Une adresse, avec son masque et sans : les deux s'écrivent.</summary>
    private static IEnumerable<string> WithAndWithoutMask(string address)
    {
        yield return address;
        if (address.IndexOf('/', StringComparison.Ordinal) is > 0 and var slash)
        {
            yield return address[..slash];
        }
    }

    /// <summary>« nom, adresse » : ce qui nomme un équipement dans une fiche, pour « Fiches qui en parlent ».</summary>
    public static string KindsOf(IEnumerable<MentionKind> kinds)
    {
        ArgumentNullException.ThrowIfNull(kinds);
        return string.Join(", ", kinds.Distinct().Order().Select(kind => kind switch
        {
            MentionKind.Name => NetworkText.MentionName,
            MentionKind.HostName => NetworkText.MentionHost,
            MentionKind.Address => NetworkText.MentionAddress,
            _ => NetworkText.MentionVlan,
        }));
    }
}

/// <summary>
/// Les équipements de tous les schémas du coffre, relus seulement quand un schéma a changé : ouvrir une fiche ne relit pas
/// chaque fois tout le coffre.
/// </summary>
internal sealed class SchemaDeviceIndex
{
    private readonly Dictionary<string, (DateTimeOffset? Modified, SchemaDevices? Devices)> _known = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();

    /// <summary>Les équipements des schémas de la liste (les archivés et la corbeille n'en sont pas).</summary>
    public IReadOnlyList<SchemaDevices> Of(SchemaUseCases schemas)
    {
        ArgumentNullException.ThrowIfNull(schemas);
        if (schemas.Schemas() is not { Succeeded: true } listed)
        {
            return [];
        }
        var found = new List<SchemaDevices>();
        lock (_gate)
        {
            foreach (var summary in listed.Value)
            {
                if (!_known.TryGetValue(summary.Id, out var known) || known.Modified != summary.ModifiedAt)
                {
                    var read = schemas.Read(summary.Id);
                    known = (summary.ModifiedAt, read.Succeeded ? SchemaDevices.Read(summary.Id, read.Value.Text) : null);
                    _known[summary.Id] = known;
                }
                if (known.Devices is { } devices)
                {
                    found.Add(devices);
                }
            }
        }
        return found;
    }
}
