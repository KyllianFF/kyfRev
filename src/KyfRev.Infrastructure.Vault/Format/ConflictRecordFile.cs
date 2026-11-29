using System.Collections.Immutable;
using System.Text.Json.Nodes;
using KyfRev.Infrastructure.Vault.Json;
using KyfRev.Infrastructure.Vault.Paths;

namespace KyfRev.Infrastructure.Vault.Format;

/// <summary>Ce qu'un conflit réglé a fait (rangée 37A).</summary>
public enum ConflictRecordKind
{
    /// <summary>« fiche » : une fiche fusionnée avec sa copie.</summary>
    Sheet,

    /// <summary>« suivi » : un suivi fusionné seul avec sa copie.</summary>
    Tracking,

    /// <summary>« fichier » : un schéma ou une citation, dont l'une des deux copies est gardée.</summary>
    File,
}

/// <summary>Une révision dite dans le compte rendu d'un suivi fusionné.</summary>
public sealed record RecordedReview(string Step, DateOnly Day);

/// <summary>
/// <c>.suivi/corbeille/conflits/&lt;ulid&gt;/conflit.json</c> : un conflit réglé. À côté, ce qu'il a mis de côté :
/// <c>avant.*</c> (le fichier gardé tel qu'il était avant) et <c>copie.*</c> (la copie de conflit). Le défaire remet
/// tout en place, tant que le fichier gardé n'a pas changé depuis (<see cref="After"/>).
/// </summary>
/// <param name="Format">Version du format.</param>
/// <param name="Kind">Ce qu'il a fait.</param>
/// <param name="Title">Le titre de la fiche, ou le nom du fichier.</param>
/// <param name="SheetId">La fiche, pour une fiche ou un suivi.</param>
/// <param name="Path">Le fichier gardé.</param>
/// <param name="CopyPath">L'ancien chemin de la copie.</param>
/// <param name="Source">Le poste d'où venait la copie, d'après son nom.</param>
/// <param name="At">L'instant du règlement.</param>
/// <param name="After">L'empreinte du fichier gardé juste après.</param>
/// <param name="CopyFingerprint">Celle de la copie.</param>
/// <param name="KeptCopy">Pour un fichier : la copie a pris la place de l'original.</param>
/// <param name="UndoneAt">Quand il a été défait ; rien s'il ne l'est pas.</param>
/// <param name="Here">Pour un suivi : les révisions du cycle en cours sur ce poste.</param>
/// <param name="Copy">Pour un suivi : celles que seule la copie avait.</param>
/// <param name="NextStep">Pour un suivi : l'étape attendue après la fusion.</param>
/// <param name="NextDue">Son échéance.</param>
/// <param name="Unknown">Propriétés inconnues, gardées.</param>
public sealed record ConflictRecordFile(
    long Format,
    ConflictRecordKind Kind,
    string Title,
    string? SheetId,
    VaultPath Path,
    VaultPath CopyPath,
    string? Source,
    DateTimeOffset At,
    string After,
    string CopyFingerprint,
    bool KeptCopy,
    DateTimeOffset? UndoneAt,
    ImmutableArray<RecordedReview> Here,
    ImmutableArray<RecordedReview> Copy,
    string? NextStep,
    DateOnly? NextDue,
    UnknownProperties Unknown)
{
    private static readonly string[] Known = ["format", "genre", "titre", "fiche", "chemin", "copie", "poste", "le", "apres", "empreinteCopie", "copieGardee", "defaiteLe", "ici", "depuisLaCopie", "prochaine", "echeance"];

    /// <summary>Lit le fichier.</summary>
    /// <exception cref="VaultFormatException">Le fichier est illisible.</exception>
    public static ConflictRecordFile Read(ReadOnlySpan<byte> json)
    {
        var obj = Fields.ParseObject(json);
        var kind = Fields.String(obj, "genre") switch
        {
            "fiche" => ConflictRecordKind.Sheet,
            "suivi" => ConflictRecordKind.Tracking,
            "fichier" => ConflictRecordKind.File,
            var other => throw new VaultFormatException($"genre de conflit inconnu : « {other} »"),
        };
        return new ConflictRecordFile(
            Fields.Integer(obj, "format", 0, uint.MaxValue),
            kind,
            Fields.String(obj, "titre"),
            Fields.OptionalString(obj, "fiche"),
            Fields.Path(obj, "chemin"),
            Fields.Path(obj, "copie"),
            Fields.OptionalString(obj, "poste"),
            Fields.Instant(obj, "le"),
            Fields.String(obj, "apres"),
            Fields.String(obj, "empreinteCopie"),
            Fields.OptionalBoolean(obj, "copieGardee", fallback: false),
            Fields.OptionalInstant(obj, "defaiteLe"),
            Reviews(obj, "ici"),
            Reviews(obj, "depuisLaCopie"),
            Fields.OptionalString(obj, "prochaine"),
            Fields.OptionalDay(obj, "echeance"),
            UnknownProperties.From(Fields.Unknown(obj, Known)));
    }

    /// <summary>Le contenu du fichier.</summary>
    public byte[] Write()
    {
        var obj = new JsonObject
        {
            ["format"] = Format,
            ["genre"] = Kind switch
            {
                ConflictRecordKind.Sheet => "fiche",
                ConflictRecordKind.Tracking => "suivi",
                _ => "fichier",
            },
            ["titre"] = Title,
        };
        if (SheetId is not null)
        {
            obj["fiche"] = SheetId;
        }
        obj["chemin"] = Path.Value;
        obj["copie"] = CopyPath.Value;
        if (Source is not null)
        {
            obj["poste"] = Source;
        }
        obj["le"] = InstantText.Format(At);
        obj["apres"] = After;
        obj["empreinteCopie"] = CopyFingerprint;
        if (KeptCopy)
        {
            obj["copieGardee"] = true;
        }
        if (UndoneAt is { } undone)
        {
            obj["defaiteLe"] = InstantText.Format(undone);
        }
        if (Kind == ConflictRecordKind.Tracking)
        {
            obj["ici"] = Array(Here);
            obj["depuisLaCopie"] = Array(Copy);
            if (NextStep is not null && NextDue is { } due)
            {
                obj["prochaine"] = NextStep;
                obj["echeance"] = Fields.DayText(due);
            }
        }
        Fields.AddUnknown(obj, Unknown.Properties);
        return SerdeJson.PrettyFile(obj);
    }

    private static JsonArray Array(ImmutableArray<RecordedReview> reviews) =>
        [.. reviews.Select(review => (JsonNode?)new JsonObject { ["etape"] = review.Step, ["jour"] = Fields.DayText(review.Day) })];

    private static ImmutableArray<RecordedReview> Reviews(JsonObject obj, string key) =>
        [.. (Fields.OptionalArray(obj, key) ?? [])
            .Select(item => item as JsonObject ?? throw new VaultFormatException("une révision doit être un objet"))
            .Select(review => new RecordedReview(Fields.String(review, "etape"), Fields.Day(review, "jour")))];
}
