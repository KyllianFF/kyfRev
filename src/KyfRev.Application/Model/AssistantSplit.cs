using System.Text;
using System.Text.Json;

namespace KyfRev.Application.Model;

/// <summary>Ce que l'assistant propose pour une fiche trop large (rangée 48B).</summary>
/// <param name="Groups">Les fiches à créer, chacune faite de parties entières ; aucune : un seul sujet.</param>
/// <param name="Folder">Le dossier conseillé pour la fiche qui reste ; rien : elle est bien rangée.</param>
public sealed record AssistantSplitPlan(IReadOnlyList<SheetSplitGroup> Groups, string? Folder);

/// <summary>
/// Découper et ranger (rangée 48B) : la demande, qui porte en plus les titres des parties et les noms des dossiers, et la
/// lecture de la réponse, où rien ne passe qui ne puisse pas se faire. Rien ici n'écrit dans le coffre.
/// </summary>
public static class AssistantSplit
{
    /// <summary>La forme de la réponse attendue.</summary>
    public const string Schema =
        """{"type":"object","properties":{"fiches":{"type":"array","items":{"type":"object","properties":{"titre":{"type":"string"},"parties":{"type":"array","items":{"type":"integer"}},"dossier":{"type":"string"}},"required":["titre","parties","dossier"],"additionalProperties":false}},"dossier":{"type":"string"}},"required":["fiches","dossier"],"additionalProperties":false}""";

    /// <summary>Le plus de fiches proposées d'un coup.</summary>
    public const int Maximum = 8;

    /// <summary>Le nom donné à la racine des fiches dans la demande.</summary>
    public const string Root = "(racine)";

    /// <summary>Ce qui dit à l'assistant comment remplir la réponse : ajouté aux consignes, que la personne ne récrit pas.</summary>
    internal const string Format =
        "Forme de la réponse :\n"
        + "- « fiches » : les fiches à créer, chacune faite de parties entières de la liste ; vide si la fiche n'a qu'un sujet.\n"
        + "- Pour chacune : « titre », « parties » (les numéros de la liste, jamais une partie marquée « reste »), « dossier ».\n"
        + "- « dossier » : un des dossiers existants, écrit tel quel ; un nouveau seulement si aucun ne convient ; « (racine) » pour la racine.\n"
        + "- « dossier » à la racine de la réponse : le dossier conseillé pour la fiche qui reste ; son dossier actuel si elle est bien rangée.";

    private const int MaximumTitle = 120;

    private const int MaximumFolder = 200;

    /// <summary>La demande pour cette fiche : son texte, ses parties, son dossier et les noms des dossiers du coffre.</summary>
    public static AssistantRequest Request(NamedValues custom, string title, string markdown, IReadOnlyList<SheetSplitPart> parts, string folder, IReadOnlyList<string> folders)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(markdown);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(folders);
        var content = new StringBuilder()
            .Append("Titre de la fiche : ").Append(title).Append('\n')
            .Append("Dossier actuel : ").Append(NameOf(folder)).Append("\n\nParties de la fiche :\n");
        foreach (var part in parts)
        {
            content.Append(part.Index).Append(". ").Append(part.Title.Length == 0 ? "(début de la fiche)" : part.Title).Append(part.CanMove ? string.Empty : " (reste)").Append('\n');
        }
        content.Append("\nDossiers existants :\n");
        foreach (var name in folders)
        {
            content.Append("- ").Append(name).Append('\n');
        }
        content.Append("\n<fiche>\n").Append(markdown).Append("\n</fiche>");
        return new AssistantRequest(AssistantContexts.Instructions(custom, AssistantContextKind.Split) + "\n\n" + Format, content.ToString(), Schema);
    }

    /// <summary>
    /// Ce qui est proposé, lu dans la réponse : seulement des parties qui peuvent partir, chacune une fois, sous un titre, vers
    /// un dossier au nom sûr. Rien : la réponse n'a pas la forme attendue.
    /// </summary>
    public static AssistantSplitPlan? Read(string answer, IReadOnlyList<SheetSplitPart> parts, string folder, IReadOnlyList<string> folders)
    {
        ArgumentNullException.ThrowIfNull(answer);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(folders);
        try
        {
            using var document = JsonDocument.Parse(answer);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("fiches", out var entries)
                || entries.ValueKind != JsonValueKind.Array)
            {
                return null;
            }
            var taken = new HashSet<int>();
            var groups = new List<SheetSplitGroup>();
            foreach (var entry in entries.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object))
            {
                var indexes = entry.TryGetProperty("parties", out var listed) && listed.ValueKind == JsonValueKind.Array
                    ? listed.EnumerateArray().Where(value => value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out _)).Select(value => value.GetInt32())
                    : [];
                var mine = indexes.Where(index => parts.Any(part => part.Index == index && part.CanMove) && taken.Add(index)).Order().ToList();
                if (mine.Count == 0 || groups.Count >= Maximum)
                {
                    continue;
                }
                var title = Text(entry, "titre");
                title = title.Length == 0 ? parts.First(part => part.Index == mine[0]).Title : title.Length > MaximumTitle ? title[..MaximumTitle].TrimEnd() : title;
                groups.Add(new SheetSplitGroup(title, FolderOf(Text(entry, "dossier"), folders) ?? folder, mine));
            }
            var advised = FolderOf(Text(document.RootElement, "dossier"), folders);
            return new AssistantSplitPlan(groups, advised is null || string.Equals(advised, folder, StringComparison.OrdinalIgnoreCase) ? null : advised);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Le nom d'un dossier tel qu'il se montre : la racine a le sien.</summary>
    public static string NameOf(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        return folder.Length == 0 ? Root : folder;
    }

    /// <summary>
    /// Le dossier nommé, relatif aux fiches (vide : la racine) : celui du coffre s'il existe, à son orthographe ; sinon un
    /// nouveau, si son nom est sûr. Rien : pas de nom, ou un nom qui sortirait du dossier des fiches.
    /// </summary>
    public static string? FolderOf(string name, IReadOnlyList<string> folders)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(folders);
        var cleaned = string.Join('/', name.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        if (cleaned.Length == 0)
        {
            return null;
        }
        if (cleaned.Equals(Root, StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }
        if (folders.FirstOrDefault(folder => folder.Equals(cleaned, StringComparison.OrdinalIgnoreCase)) is { } existing)
        {
            return existing;
        }
        var safe = cleaned.Length <= MaximumFolder
            && cleaned.Split('/').All(segment => segment.Trim('.').Length > 0 && !segment.EndsWith('.') && !segment.AsSpan().ContainsAny(Forbidden) && !segment.Any(char.IsControl));
        return safe ? cleaned : null;
    }

    private static readonly System.Buffers.SearchValues<char> Forbidden = System.Buffers.SearchValues.Create(":*?\"<>|");

    private static string Text(JsonElement entry, string name) =>
        entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? (value.GetString() ?? string.Empty).ReplaceLineEndings(" ").Trim() : string.Empty;
}
