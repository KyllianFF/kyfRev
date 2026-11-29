using System.Buffers;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;

namespace KyfRev.Infrastructure.Windows;

/// <summary>
/// La séance d'étude en cours, gardée dans <c>seance.json</c>, parmi les données propres à ce poste
/// (<see cref="VaultLocations.LocalData"/>), jamais dans le coffre. Une séance terminée est oubliée
/// en réécrivant le fichier vide. Un fichier absent, illisible ou mal formé ne reprend rien.
/// </summary>
public sealed class StudySessionFile : IStudySessionStore
{
    private const int Format = 1;

    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly string _file;

    /// <summary>La séance gardée dans le dossier <paramref name="folder"/>.</summary>
    public StudySessionFile(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        _file = Path.Combine(folder, "seance.json");
    }

    /// <inheritdoc/>
    public StudySession? Load()
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(_file));
            return Read(document.RootElement);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or FormatException or InvalidOperationException or KeyNotFoundException)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    public bool Save(StudySession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
        {
            writer.WriteStartObject();
            writer.WriteNumber("format", Format);
            writer.WriteString("coffre", session.Vault);
            writer.WriteString("jour", session.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            writer.WriteStartArray("elements");
            foreach (var item in session.Items)
            {
                writer.WriteStartObject();
                WriteItem(writer, item);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteNumber("position", session.Position);
            writer.WriteNumber("faits", session.Done);
            writer.WriteNumber("reportes", session.Postponed);
            writer.WriteNumber("passes", session.Skipped);
            writer.WriteNumber("dureeSecondes", Math.Round(session.Elapsed.TotalSeconds, 3));
            writer.WriteBoolean("rappelActif", session.ActiveRecall);
            WriteRelearning(writer, session);
            writer.WriteEndObject();
        }
        return Write(buffer.WrittenSpan.ToArray());
    }

    /// <summary>
    /// Un élément ; ce que la séance y ajoute (son groupe, venu sans compter, l'étape de comparaison) ne s'écrit que s'il y
    /// est : une séance sans groupe garde le fichier d'avant.
    /// </summary>
    private static void WriteItem(Utf8JsonWriter writer, SessionItem item)
    {
        writer.WriteString("genre", item.Comparison ? "comparaison" : item.Kind == ItemKind.Sheet ? "fiche" : "passage");
        writer.WriteString("id", item.Id);
        writer.WriteString("fiche", item.SheetId);
        if (item.Group is { } group)
        {
            writer.WriteString("groupe", group);
        }
        if (item.Companion)
        {
            writer.WriteBoolean("sansCompter", true);
        }
    }

    /// <summary>Les oublis à revoir en fin de séance (rangée 32C) : rien ne s'écrit tant qu'il n'y en a pas.</summary>
    private static void WriteRelearning(Utf8JsonWriter writer, StudySession session)
    {
        if (!session.ToRelearn.IsDefaultOrEmpty)
        {
            writer.WriteStartArray("aRevoir");
            foreach (var entry in session.ToRelearn)
            {
                writer.WriteStartObject();
                WriteItem(writer, entry.Item);
                writer.WriteNumber("retours", entry.Returns);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
        }
        if (session.Relearned > 0)
        {
            writer.WriteNumber("oublisRevus", session.Relearned);
        }
        if (session.Found > 0)
        {
            writer.WriteNumber("retrouves", session.Found);
        }
        if (session.RelearnDone > 0)
        {
            writer.WriteNumber("secondsPassages", session.RelearnDone);
        }
    }

    /// <inheritdoc/>
    public bool Forget() => Write("{}"u8.ToArray());

    private bool Write(byte[] bytes)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            LocalFile.Replace(_file, bytes);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>La séance décrite par <paramref name="root"/> ; rien si un champ manque ou n'a pas le bon type.</summary>
    private static StudySession? Read(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("format", out var format) || format.GetInt32() != Format
            || !root.TryGetProperty("elements", out var elements) || elements.ValueKind != JsonValueKind.Array)
        {
            return null;
        }
        var items = ImmutableArray.CreateBuilder<SessionItem>();
        foreach (var element in elements.EnumerateArray())
        {
            if (ItemOf(element) is not { } item)
            {
                return null;
            }
            items.Add(item);
        }
        var relearn = ImmutableArray.CreateBuilder<RelearnItem>();
        if (root.TryGetProperty("aRevoir", out var toRelearn))
        {
            foreach (var element in toRelearn.EnumerateArray())
            {
                if (ItemOf(element) is not { } item)
                {
                    return null;
                }
                relearn.Add(new RelearnItem(item, element.GetProperty("retours").GetInt32()));
            }
        }
        return new StudySession(
            Text(root, "coffre"),
            DateOnly.ParseExact(Text(root, "jour"), "yyyy-MM-dd", CultureInfo.InvariantCulture),
            items.ToImmutable(),
            root.GetProperty("position").GetInt32(),
            root.GetProperty("faits").GetInt32(),
            root.GetProperty("reportes").GetInt32(),
            root.GetProperty("passes").GetInt32(),
            TimeSpan.FromSeconds(root.GetProperty("dureeSecondes").GetDouble()),
            root.GetProperty("rappelActif").GetBoolean())
        {
            ToRelearn = relearn.ToImmutable(),
            Relearned = Count(root, "oublisRevus"),
            Found = Count(root, "retrouves"),
            RelearnDone = Count(root, "secondsPassages"),
        };
    }

    /// <summary>Un élément de la séance ; rien si son genre n'est pas connu.</summary>
    private static SessionItem? ItemOf(JsonElement element)
    {
        var group = element.TryGetProperty("groupe", out var named) ? named.GetString() : null;
        var companion = element.TryGetProperty("sansCompter", out var flag) && flag.GetBoolean();
        return Text(element, "genre") switch
        {
            "fiche" => new SessionItem(ItemKind.Sheet, Text(element, "id"), Text(element, "fiche")) { Group = group, Companion = companion },
            "passage" => new SessionItem(ItemKind.Passage, Text(element, "id"), Text(element, "fiche")) { Group = group, Companion = companion },
            "comparaison" when group is not null => SessionItem.ComparisonOf(group),
            _ => null,
        };
    }

    /// <summary>Un compte facultatif : 0 s'il n'est pas écrit.</summary>
    private static int Count(JsonElement root, string name) => root.TryGetProperty(name, out var value) ? value.GetInt32() : 0;

    /// <summary>Le texte de la propriété <paramref name="name"/> ; une valeur nulle rend le fichier invalide.</summary>
    private static string Text(JsonElement element, string name) =>
        element.GetProperty(name).GetString() ?? throw new FormatException($"« {name} » est vide.");
}
