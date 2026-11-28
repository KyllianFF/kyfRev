using KyfRev.Application.UseCases;
using KyfRev.Modules.Schemas;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Schemas;

/// <summary>Une fiche où un équipement est marqué (34D) : ce qui l'y nomme, et son premier endroit.</summary>
/// <param name="Id">La fiche.</param>
/// <param name="Title">Son titre.</param>
/// <param name="Kinds">Ce qui l'y nomme : « nom, adresse ».</param>
/// <param name="Start">Le début de la première mention, dans le texte affiché.</param>
/// <param name="End">Sa fin.</param>
public sealed record DeviceSheet(string Id, string Title, string Kinds, int Start, int End);

/// <summary>
/// « Fiches qui en parlent » (34D) : les fiches où un équipement est marqué, d'après le réglage de son schéma enregistré.
/// La recherche du coffre trouve les fiches candidates ; chacune est relue comme en lecture, et seules restent celles où
/// l'équipement se marquerait.
/// </summary>
public static class DeviceSheets
{
    /// <summary>Les fiches où un équipement est marqué, par titre ; aucune si le schéma ou l'équipement ne se lit pas.</summary>
    public static IReadOnlyList<DeviceSheet> Find(SchemaUseCases schemas, SheetUseCases sheets, string schemaId, string deviceId)
    {
        ArgumentNullException.ThrowIfNull(schemas);
        ArgumentNullException.ThrowIfNull(sheets);
        if (schemas.Read(schemaId) is not { Succeeded: true } read
            || SchemaDevices.Read(schemaId, read.Value.Text) is not { } schema
            || schema.Devices.FirstOrDefault(device => device.Id == deviceId) is not { } wanted)
        {
            return [];
        }
        var alone = schema with { Devices = [wanted], Vlans = [], MarksVlans = false };
        var terms = new List<string>();
        if (schema.MarksNames)
        {
            terms.Add(wanted.Name);
            terms.AddRange(wanted.HostName is { } host ? [host] : []);
        }
        if (schema.MarksAddresses)
        {
            terms.AddRange(wanted.Addresses.Select(address => address.Split('/')[0]));
        }
        var candidates = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var term in terms.Distinct(StringComparer.Ordinal))
        {
            if (sheets.Search(term, CancellationToken.None) is { Succeeded: true } hits)
            {
                foreach (var hit in hits.Value)
                {
                    candidates.TryAdd(hit.Id, hit.Title);
                }
            }
        }
        var found = new List<DeviceSheet>();
        foreach (var (id, title) in candidates)
        {
            if (sheets.Open(id) is not { Succeeded: true } opened)
            {
                continue;
            }
            var reading = SheetReading.Of(opened.Value, sheets);
            var marks = DeviceMentions.Find(reading.Map, [alone], [.. reading.Highlights.Select(highlight => (highlight.Start, highlight.End))]);
            if (marks.Count > 0)
            {
                found.Add(new DeviceSheet(id, title, DeviceMentions.KindsOf(marks.SelectMany(mark => mark.Targets).Select(target => target.Kind)), marks[0].Start, marks[0].End));
            }
        }
        return [.. found.OrderBy(sheet => sheet.Title, StringComparer.CurrentCultureIgnoreCase)];
    }
}
