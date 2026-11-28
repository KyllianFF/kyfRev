using System.Collections.Immutable;
using System.Text.Json.Nodes;
using KyfRev.Application.Text;
using KyfRev.Domain.Reviews;
using KyfRev.Infrastructure.Vault.Json;

namespace KyfRev.Infrastructure.Vault.Format;

/// <summary>Réglages du module Citations.</summary>
/// <param name="Active">Module actif : menu et citation du jour.</param>
/// <param name="Online">Citation du jour cherchée sur Wikiquote.</param>
/// <param name="Domains">Domaines de la citation en ligne.</param>
public sealed record QuoteSettings(bool Active, bool Online, ImmutableArray<string> Domains)
{
    /// <summary>Domaines proposés par défaut.</summary>
    public static ImmutableArray<string> AllDomains { get; } = ["philosophie", "art", "science", "informatique"];
}

/// <summary>Date d'examen d'un dossier (vide : tout le coffre).</summary>
public sealed record ExamSetting(string Folder, string Name, DateOnly Day, UnknownProperties Unknown);

/// <summary>
/// <c>.suivi/coffre.json</c> : réglages propres au coffre. Sa présence fait d'un dossier un coffre.
/// Les valeurs absentes prennent les mêmes défauts que dans la version 0.x.
/// </summary>
/// <param name="Format">Version du format.</param>
/// <param name="Id">Identifiant du coffre (<c>v_</c> + ULID), graine des tirages : jamais régénéré.</param>
/// <param name="CreatedOn">Date de création.</param>
/// <param name="Sequence">Séquence des J des nouveaux cycles.</param>
/// <param name="ActiveRecall">Rappel actif pour les passages (D29).</param>
/// <param name="Reminders">Règles des rappels de consolidation.</param>
/// <param name="Quotes">Module Citations.</param>
/// <param name="BackupRotation">Rotation des sauvegardes (14 j / 8 sem. / 24 mois).</param>
/// <param name="SchemasModule">Module Schémas réseau : choix enregistré, ou <see langword="null"/>.</param>
/// <param name="Exams">Examens, du plus proche au plus lointain.</param>
/// <param name="LockAfterMinutes">
/// Verrouillage d'un coffre chiffré après ces minutes d'inactivité, de 0 (jamais) à <see cref="MaxLockAfterMinutes"/>.
/// Absent, il vaut <see cref="VaultPreferences.DefaultLockAfterMinutes"/> ; il ne s'écrit que s'il en diffère, ce que la
/// version 0.x n'a jamais fait.
/// </param>
/// <param name="SectionUnknown">Propriétés inconnues de chaque section (« revision », « rappels »…).</param>
/// <param name="Unknown">Réglages inconnus du premier niveau, réécrits triés comme le fait la version 0.x.</param>
public sealed record VaultSettingsFile(
    long Format,
    string Id,
    DateOnly CreatedOn,
    ReviewSequence Sequence,
    bool ActiveRecall,
    ReminderRules Reminders,
    QuoteSettings Quotes,
    bool BackupRotation,
    bool? SchemasModule,
    ImmutableArray<ExamSetting> Exams,
    int LockAfterMinutes,
    ImmutableDictionary<string, UnknownProperties> SectionUnknown,
    UnknownProperties Unknown)
{
    /// <summary>
    /// Lissage des échéances : une étape longue peut se poser sur un jour voisin moins chargé. Absent, il est coupé ; il ne
    /// s'écrit que s'il est actif, ce que la version 0.x n'a jamais fait.
    /// </summary>
    public bool SmoothDueDates { get; init; }

    /// <summary>
    /// Ce que la rotation des sauvegardes garde. Absent, 14 jours, 8 semaines, 24 mois ; il ne s'écrit (« garder », dans
    /// « sauvegardes ») que s'il en diffère.
    /// </summary>
    public RotationPolicy Keep { get; init; } = RotationPolicy.Default;

    /// <summary>
    /// La mise en page des fiches qui n'ont pas la leur (« miseEnPage », écrite comme « a4 portrait 2 »). Absente, la feuille
    /// sans fin ; elle ne s'écrit que si une feuille est choisie.
    /// </summary>
    public PageLayout Page { get; init; } = PageLayout.Default;

    /// <summary>Délai de verrouillage le plus long : 1440 minutes, un jour.</summary>
    public const int MaxLockAfterMinutes = 1440;

    private static readonly string[] Known = ["format", "id", "creeLe", "revision", "rappels", "citations", "sauvegardes", "modules", "examens", "verrouillage", "miseEnPage"];

    /// <summary>Lit le fichier.</summary>
    /// <exception cref="VaultFormatException">Le fichier est illisible : le coffre ne peut pas s'ouvrir.</exception>
    public static VaultSettingsFile Read(ReadOnlySpan<byte> json)
    {
        var obj = Fields.ParseObject(json);
        var sections = ImmutableDictionary.CreateBuilder<string, UnknownProperties>(StringComparer.Ordinal);

        var sequence = ReviewSequence.Default;
        var activeRecall = true;
        var smooth = false;
        if (Fields.OptionalObject(obj, "revision") is { } revision)
        {
            smooth = Fields.OptionalBoolean(revision, "lissage", fallback: false);
            var creation = ReviewSequence.Create(Fields.Array(revision, "sequence")
                .Select(item => (int)Fields.IntegerValue(item ?? throw new VaultFormatException("« sequence » contient null"), "sequence", 0, ushort.MaxValue)));
            sequence = creation.IsSuccess ? creation.Sequence : throw new VaultFormatException(creation.Error.Message);
            activeRecall = Fields.OptionalBoolean(revision, "rappelActif", fallback: true);
            sections["revision"] = UnknownProperties.From(Fields.Unknown(revision, "sequence", "rappelActif", "lissage"));
        }

        var reminders = ReminderRules.Default;
        if (Fields.OptionalObject(obj, "rappels") is { } rules)
        {
            reminders = new ReminderRules(
                (int)Fields.Integer(rules, "delaiMinimalMois", 0, byte.MaxValue),
                [.. Fields.Array(rules, "sequenceReposMois").Select(item => (int)Fields.IntegerValue(item ?? throw new VaultFormatException("« sequenceReposMois » contient null"), "sequenceReposMois", 0, byte.MaxValue))],
                (int)Fields.Integer(rules, "maxParJour", 0, byte.MaxValue),
                (int)Fields.Integer(rules, "attenteMaxJours", 0, ushort.MaxValue),
                Fields.Boolean(rules, "inclureArchivageManuel"));
            sections["rappels"] = UnknownProperties.From(Fields.Unknown(rules, "delaiMinimalMois", "sequenceReposMois", "maxParJour", "attenteMaxJours", "inclureArchivageManuel"));
        }

        var quotes = new QuoteSettings(Active: false, Online: true, QuoteSettings.AllDomains);
        if (Fields.OptionalObject(obj, "citations") is { } citations)
        {
            quotes = new QuoteSettings(
                Fields.Boolean(citations, "active"),
                Fields.OptionalBoolean(citations, "enLigne", fallback: true),
                Fields.Has(citations, "domaines") ? Fields.Strings(Fields.Array(citations, "domaines"), "domaines") : QuoteSettings.AllDomains);
            sections["citations"] = UnknownProperties.From(Fields.Unknown(citations, "active", "enLigne", "domaines"));
        }

        var rotation = true;
        var keep = RotationPolicy.Default;
        if (Fields.OptionalObject(obj, "sauvegardes") is { } backups)
        {
            rotation = Fields.Boolean(backups, "rotation");
            if (Fields.OptionalObject(backups, "garder") is { } kept)
            {
                keep = new RotationPolicy(
                    (int)Fields.Integer(kept, "jours", 1, RotationPolicy.Maximum),
                    (int)Fields.Integer(kept, "semaines", 1, RotationPolicy.Maximum),
                    (int)Fields.Integer(kept, "mois", 1, RotationPolicy.Maximum));
                sections["sauvegardes.garder"] = UnknownProperties.From(Fields.Unknown(kept, "jours", "semaines", "mois"));
            }
            sections["sauvegardes"] = UnknownProperties.From(Fields.Unknown(backups, "rotation", "garder"));
        }

        // Une mise en page illisible ne ferme pas le coffre : les fiches reprennent la feuille sans fin.
        var page = obj.TryGetPropertyValue("miseEnPage", out var layout) && layout is JsonValue written && written.TryGetValue<string>(out var text)
            ? PageLayout.Parse(text)
            : PageLayout.Default;

        bool? schemas = null;
        if (Fields.OptionalObject(obj, "modules") is { } modules)
        {
            schemas = modules.TryGetPropertyValue("schemas", out var value) && value is not null ? Fields.Boolean(modules, "schemas") : null;
            sections["modules"] = UnknownProperties.From(Fields.Unknown(modules, "schemas"));
        }

        var exams = (Fields.OptionalArray(obj, "examens") ?? [])
            .Select(item => item as JsonObject ?? throw new VaultFormatException("un examen doit être un objet"))
            .Select(exam => new ExamSetting(
                Fields.String(exam, "dossier"),
                Fields.String(exam, "nom"),
                Fields.Day(exam, "jour"),
                UnknownProperties.From(Fields.Unknown(exam, "dossier", "nom", "jour"))))
            .ToImmutableArray();

        var lockAfter = VaultPreferences.DefaultLockAfterMinutes;
        if (Fields.OptionalObject(obj, "verrouillage") is { } locking)
        {
            if (locking.TryGetPropertyValue("apresMinutes", out var minutes) && minutes is not null)
            {
                lockAfter = (int)Fields.IntegerValue(minutes, "apresMinutes", 0, MaxLockAfterMinutes);
            }
            sections["verrouillage"] = UnknownProperties.From(Fields.Unknown(locking, "apresMinutes"));
        }

        return new VaultSettingsFile(
            Fields.Integer(obj, "format", 0, uint.MaxValue),
            Fields.String(obj, "id"),
            Fields.Day(obj, "creeLe"),
            sequence,
            activeRecall,
            reminders,
            quotes,
            rotation,
            schemas,
            exams,
            lockAfter,
            sections.ToImmutable(),
            UnknownProperties.From(Fields.Unknown(obj, Known)))
        {
            SmoothDueDates = smooth,
            Keep = keep,
            Page = page,
        };
    }

    /// <summary>Réglages d'un nouveau coffre : les défauts de la version 0.x.</summary>
    /// <param name="id">Identifiant du coffre (<c>v_</c> + ULID).</param>
    /// <param name="createdOn">Jour de création.</param>
    public static VaultSettingsFile New(string id, DateOnly createdOn) => new(
        1,
        id,
        createdOn,
        ReviewSequence.Default,
        ActiveRecall: true,
        ReminderRules.Default,
        new QuoteSettings(Active: false, Online: true, QuoteSettings.AllDomains),
        BackupRotation: true,
        SchemasModule: null,
        Exams: [],
        LockAfterMinutes: VaultPreferences.DefaultLockAfterMinutes,
        ImmutableDictionary.Create<string, UnknownProperties>(StringComparer.Ordinal),
        UnknownProperties.None);

    /// <summary>Contenu du fichier, octet pour octet comme la version 0.x l'écrirait.</summary>
    public byte[] Write()
    {
        var obj = new JsonObject
        {
            ["format"] = Format,
            ["id"] = Id,
            ["creeLe"] = Fields.DayText(CreatedOn),
            ["revision"] = Section("revision", Revision()),
            ["rappels"] = Section(
                "rappels",
                new JsonObject
                {
                    ["delaiMinimalMois"] = Reminders.MinimumDelayMonths,
                    ["sequenceReposMois"] = new JsonArray([.. Reminders.RestSequenceMonths.Select(value => (JsonNode?)JsonValue.Create(value))]),
                    ["maxParJour"] = Reminders.MaxPerDay,
                    ["attenteMaxJours"] = Reminders.MaxWaitDays,
                    ["inclureArchivageManuel"] = Reminders.IncludeManualArchiving,
                }),
            ["citations"] = Section(
                "citations",
                new JsonObject
                {
                    ["active"] = Quotes.Active,
                    ["enLigne"] = Quotes.Online,
                    ["domaines"] = Fields.StringArray(Quotes.Domains),
                }),
            ["sauvegardes"] = Section("sauvegardes", Backups()),
        };

        var modules = new JsonObject();
        if (SchemasModule is { } schemas)
        {
            modules["schemas"] = schemas;
        }
        Section("modules", modules);
        if (modules.Count > 0)
        {
            obj["modules"] = modules;
        }

        if (!Exams.IsEmpty)
        {
            obj["examens"] = new JsonArray([.. Exams.Select(exam =>
            {
                var item = new JsonObject { ["dossier"] = exam.Folder, ["nom"] = exam.Name, ["jour"] = Fields.DayText(exam.Day) };
                Fields.AddUnknown(item, exam.Unknown.Properties);
                return (JsonNode?)item;
            })]);
        }

        // Absent de la version 0.x : écrit seulement s'il n'est pas celui par défaut, avec ce que la section avait d'inconnu.
        var locking = new JsonObject();
        if (LockAfterMinutes != VaultPreferences.DefaultLockAfterMinutes)
        {
            locking["apresMinutes"] = LockAfterMinutes;
        }
        Section("verrouillage", locking);
        if (locking.Count > 0)
        {
            obj["verrouillage"] = locking;
        }

        // Absente de la version 0.x : écrite seulement quand une feuille est choisie.
        if (Page.IsPaged)
        {
            obj["miseEnPage"] = Page.Written();
        }

        // Comme la version 0.x : les réglages inconnus suivent, triés par ordre des octets UTF-8.
        Fields.AddUnknown(obj, Unknown.Properties.OrderBy(pair => pair.Key, Utf8Order.Instance));
        return SerdeJson.PrettyFile(obj);
    }

    /// <summary>« garder » ne s'écrit que s'il diffère de 14, 8, 24 : sinon la section reste celle de la version 0.x.</summary>
    private JsonObject Backups()
    {
        var backups = new JsonObject { ["rotation"] = BackupRotation };
        var kept = new JsonObject();
        if (Keep != RotationPolicy.Default)
        {
            kept["jours"] = Keep.Days;
            kept["semaines"] = Keep.Weeks;
            kept["mois"] = Keep.Months;
        }
        Section("sauvegardes.garder", kept);
        if (kept.Count > 0)
        {
            backups["garder"] = kept;
        }
        return backups;
    }

    /// <summary>« lissage » ne s'écrit qu'actif : coupé, la section reste celle de la version 0.x, octet pour octet.</summary>
    private JsonObject Revision()
    {
        var revision = new JsonObject
        {
            ["sequence"] = new JsonArray([.. Sequence.Values.Select(value => (JsonNode?)JsonValue.Create(value))]),
            ["rappelActif"] = ActiveRecall,
        };
        if (SmoothDueDates)
        {
            revision["lissage"] = true;
        }
        return revision;
    }

    private JsonObject Section(string name, JsonObject section)
    {
        if (SectionUnknown.TryGetValue(name, out var unknown))
        {
            Fields.AddUnknown(section, unknown.Properties);
        }
        return section;
    }
}
