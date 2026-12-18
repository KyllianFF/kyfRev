using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Modules.Schemas;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Schemas;

/// <summary>
/// Ce que l'îlot des schémas peut demander à l'application : une liste fermée d'appels. L'îlot ne voit ni le coffre ni le disque, et
/// un appel inconnu ou mal formé est refusé. Les noms sont ceux de la 0.x, que l'éditeur repris attend tels quels.
/// </summary>
/// <remarks>
/// « imprimerSchema » ouvre la fenêtre « Imprimer » de l'application sur les pages du schéma, une image par feuille, et ne répond qu'une fois la fenêtre
/// fermée : ce qu'il faut en dire (le travail est parti), ou rien (elle a été fermée sans imprimer).
/// « coffreChiffre » dit si le coffre ouvert est chiffré : ce qui sort d'un schéma (export, image copiée) est en clair, et
/// l'îlot en prévient alors. Sans rien pour le dire, le coffre est tenu pour en clair.
/// Les configurations jointes à un équipement (35B) : « configsEquipement » les liste, « joindreConfig » en ajoute une (du texte
/// importé ou collé), « joindreFichierConfig » demande un fichier texte et le joint, « lireConfig » en rend le texte. Aucune
/// n'est jamais remplacée.
/// Le dossier technique d'un schéma (35A) : « fichesDuSchema » rend le texte des fiches qui le citent, pour l'annexe ;
/// « dossierTechnique » reçoit le texte et les images PNG des pages du schéma, et l'application l'imprime (PDF), en fait une
/// page web ou l'écrit en Markdown, dans le dossier choisi. Rien d'autre n'en sort.
/// </remarks>
internal sealed partial class SchemaBridge(SchemaUseCases schemas, IFolderPicker folders, Func<string?> pickFile, Action<string> openSheet, Action? editorClosed = null, Action<byte[]>? copyImage = null, Func<string, IReadOnlyList<PrintedSheet>, int, Task<string?>>? print = null, Func<bool>? isEncrypted = null, Func<string?>? pickConfig = null, Func<string, Task<IReadOnlyList<LinkedSheet>>>? linkedSheets = null, Func<DossierRequest, Task<string?>>? dossier = null)
{
    /// <summary>Le texte d'un dossier technique ne dépasse pas cette longueur : au-delà, l'appel est refusé.</summary>
    internal const int DossierTextLimit = 8 * 1024 * 1024;

    /// <summary>
    /// « Fiches qui en parlent » (34D) : les fiches où un équipement est marqué. Rien : aucune (l'appel répond une liste vide).
    /// </summary>
    internal Func<string, string, Task<IReadOnlyList<DeviceSheet>>>? SheetsAbout { get; init; }

    /// <summary>
    /// L'issue d'un schéma refait de mémoire (34C) : « valide » ou « oublie », retenue pour la révision de la fiche d'où il a été
    /// ouvert. Rien : l'appel est accepté, et l'issue ne va nulle part.
    /// </summary>
    internal Action<KyfRev.Domain.Reviews.ReviewRecall>? MemoryOutcome { get; init; }

    /// <summary>
    /// Le mode présentation d'un schéma (53B) : « presenterSchema » demande à la fenêtre de passer en plein écran, sans barre de
    /// titre ni menu (vrai), ou de revenir comme elle était (faux). Rien : l'appel est accepté, et la fenêtre ne change pas.
    /// </summary>
    internal Action<bool>? Present { get; init; }

    /// <summary>
    /// L'éditeur de schémas ouvert ou fermé (rangée 54, N1) : « editerSchema » demande à la fenêtre de replier son menu (vrai),
    /// puis de le rendre (faux). Rien : l'appel est accepté, et la fenêtre ne change pas.
    /// </summary>
    internal Action<bool>? Editing { get; init; }

    /// <summary>
    /// L'assistant (rangée 47C) : « assistantSchema » dit s'il peut servir dans ce coffre et qui répond ; « revueSchema » lui
    /// confie la description d'un schéma (titre, texte, identifiants de ses éléments) et rend ses constats ; « arreterRevueSchema »
    /// arrête la demande ; « securiserSchema » (rangées 49C et 55) lui demande, sur une description sans adresse et avec les types
    /// du catalogue, les opérations de chaque niveau de sécurité ; « decrireReseau » (rangée 59) lui confie une phrase, les noms
    /// et types déjà sur la page et ceux du catalogue, et rend ce qu'elle décrit. Rien : l'îlot n'offre que ce qu'il calcule lui-même.
    /// </summary>
    internal KyfRev.Presentation.Wpf.Pages.SchemaAssistantViewModel? Assistant { get; init; }

    /// <summary>Un schéma a au plus ce nombre d'éléments nommés à l'assistant : au-delà, l'appel est refusé.</summary>
    internal const int ReviewedElementsLimit = 5000;

    /// <summary>Ouvre une fiche sur un morceau de son texte (là où un équipement est cité) ; rien : elle s'ouvre au début.</summary>
    internal Action<string, int, int>? OpenSheetAt { get; init; }

    /// <summary>« Image… » (37C) : la fenêtre de Windows qui choisit une image ; rien : aucune ne se choisit.</summary>
    internal Func<string?>? PickImage { get; init; }

    /// <summary>Une image envoyée par l'îlot (tirée d'un fichier Visio) ne dépasse pas ce poids : au-delà, l'appel est refusé.</summary>
    internal const int SchemaImageLimit = 20 * 1024 * 1024;

    /// <summary>Une image de schéma copiée ou imprimée ne dépasse pas ce poids : au-delà, l'appel est refusé.</summary>
    internal const int ImageLimit = 32 * 1024 * 1024;

    /// <summary>Une impression a au plus ce nombre de feuilles (une par page du schéma) : au-delà, l'appel est refusé.</summary>
    internal const int PrintedPagesLimit = 200;

    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private const string Saved = "enregistre";
    private const string Conflict = "conflit";
    private const string NoneOpen = "aucun";
    private const string Refused = "erreur";
    private const string Modified = "modifie";

    // --- Le schéma ouvert dans l'éditeur, tel que ses appels le disent : la page, figée, ne pourrait plus répondre ---

    /// <summary>Les éditeurs ouverts : un, ou deux le temps que l'un cède la place à l'autre, dans un ordre ou dans l'autre.</summary>
    private int _editors;

    /// <summary>Le schéma de l'éditeur ouvert : le premier qu'il lit, ou celui qu'il crée d'un ancien format ; rien avant.</summary>
    private string? _openId;

    /// <summary>Les enregistrements que la page attend en ce moment ; le dernier fini, <see cref="_written"/> l'est.</summary>
    private int _writing;
    private TaskCompletionSource _written = new();

    /// <summary>Un schéma est ouvert dans l'éditeur.</summary>
    internal bool HasOpenSchema => _editors > 0;

    /// <summary>Le titre du schéma ouvert, tel qu'il a été lu ou envoyé en dernier ; vide s'il n'est pas connu.</summary>
    internal string OpenTitle { get; private set; } = string.Empty;

    /// <summary>Le dernier enregistrement du schéma ouvert a été refusé ; rien s'il a réussi, ou s'il n'y en a pas eu.</summary>
    internal Refusal? LastRefusal { get; private set; }

    /// <summary>Un enregistrement est en cours : la page l'attend, et son silence ne dit rien d'elle.</summary>
    internal bool IsWriting => _writing > 0;

    /// <summary>Finit quand plus aucun enregistrement n'est en cours, leur issue connue (<see cref="LastRefusal"/>).</summary>
    internal Task WhenWritten => IsWriting ? _written.Task : Task.CompletedTask;

    /// <summary>Oublie le dernier refus : celui de l'essai qui commence sera le sien.</summary>
    internal void ForgetRefusal() => LastRefusal = null;

    /// <summary>L'éditeur s'ouvre sur un schéma, ou se ferme.</summary>
    private void FollowEditor(bool open)
    {
        _editors = Math.Max(0, _editors + (open ? 1 : -1));
        if (open || _editors == 0)
        {
            (_openId, OpenTitle, LastRefusal) = (null, string.Empty, null);
        }
    }

    /// <summary>Le premier schéma que lit l'éditeur ouvert est le sien ; les suivants sont ceux dont il prend des pages.</summary>
    private async Task<Outcome<SchemaDocument>> ReadAsync(string id)
    {
        if (!HasOpenSchema || _openId is not null)
        {
            return await Task.Run(() => schemas.Read(id)).ConfigureAwait(true);
        }
        _openId = id;
        var (read, title) = await Task.Run(() =>
        {
            var found = schemas.Read(id);
            return (found, found.Succeeded ? TitleOf(found.Value.Text) : null);
        }).ConfigureAwait(true);
        if (_openId == id)
        {
            OpenTitle = title ?? string.Empty;
        }
        return read;
    }

    /// <summary>
    /// Écrit un schéma : celui de l'éditeur retient son titre et son refus. Un autre (renommé dans la liste, ou qui reçoit des
    /// pages) n'y change rien : la liste n'est qu'un formulaire, que le verrouillage attend mais n'insiste pas à enregistrer.
    /// </summary>
    /// <param name="id">Le schéma ; rien pour un nouveau.</param>
    /// <param name="text">Son texte.</param>
    /// <param name="write">Ce qui l'écrit.</param>
    private async Task<Outcome<T>> WriteAsync<T>(string? id, string text, Func<Outcome<T>> write)
    {
        if (_writing++ == 0)
        {
            _written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        try
        {
            var (outcome, title) = await Task.Run(() => (write(), TitleOf(text))).ConfigureAwait(true);
            if (HasOpenSchema && (_openId is null || _openId == id))
            {
                (_openId, OpenTitle, LastRefusal) = (id, title ?? OpenTitle, Refusal.Of(outcome));
            }
            return outcome;
        }
        finally
        {
            if (--_writing == 0)
            {
                _written.SetResult();
            }
        }
    }

    /// <summary>
    /// Le titre écrit dans ce schéma ; rien s'il n'en a pas, si ce n'est pas un schéma, ou s'il ne se lit pas (la moitié d'un
    /// émoji, qu'un titre coupé à sa longueur peut laisser). Il ne sert qu'à nommer : le schéma, lui, se lit et s'écrit tel quel.
    /// </summary>
    internal static string? TitleOf(string text)
    {
        try
        {
            using var schema = JsonDocument.Parse(text);
            return schema.RootElement is { ValueKind: JsonValueKind.Object } root && root.TryGetProperty("titre", out var title) && title.ValueKind == JsonValueKind.String
                ? title.GetString()
                : null;
        }
        catch (Exception unreadable) when (unreadable is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// L'îlot a fini ce que l'application lui demandait de finir avant le verrouillage (<see cref="SchemaIsland.FinishAsync"/>), et
    /// dit s'il reste quelque chose à enregistrer.
    /// </summary>
    public event EventHandler<FinishReport>? Finished;

    /// <summary>Traite un message de l'îlot ; rend la réponse à lui envoyer, s'il en attend une.</summary>
    /// <param name="message">Le message, en JSON.</param>
    public async Task<string?> ReceiveAsync(string message)
    {
        JsonObject? root;
        try
        {
            root = JsonNode.Parse(message) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
        if (root is null || Text(root["kind"]) != "call" || root["id"] is not JsonValue identifier || !identifier.TryGetValue<int>(out var id))
        {
            return null;
        }
        JsonObject answer;
        try
        {
            var (value, error) = await CallAsync(Text(root["method"]) ?? string.Empty, root["args"] as JsonArray ?? []).ConfigureAwait(true);
            answer = error is null
                ? new JsonObject { ["kind"] = "answer", ["id"] = id, ["ok"] = true, ["value"] = value }
                : new JsonObject { ["kind"] = "answer", ["id"] = id, ["ok"] = false, ["error"] = error };
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or InvalidOperationException)
        {
            answer = new JsonObject { ["kind"] = "answer", ["id"] = id, ["ok"] = false, ["error"] = exception.Message };
        }
        return answer.ToJsonString();
    }

    /// <summary>Une image PNG, d'un poids raisonnable.</summary>
    private static bool IsPicture(byte[] bytes) => bytes.Length is > 0 and <= ImageLimit && bytes.AsSpan().StartsWith(PngSignature);

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static string Argument(JsonArray args, int index) =>
        index < args.Count && Text(args[index]) is { } text ? text : throw new ArgumentException(SchemaText.BadCall);

    /// <summary>
    /// Les feuilles d'une impression : la liste des pages (<c>[titre, image]</c> chacune), ou une image seule, sous le titre du
    /// schéma. Une entrée mal formée refuse l'appel.
    /// </summary>
    private static List<PrintedSheet> Sheets(string title, JsonArray args)
    {
        if (args.Count > 1 && args[1] is JsonArray pages)
        {
            return [.. pages.Select(page => page is JsonArray pair && pair.Count == 2
                ? new PrintedSheet(Argument(pair, 0), Convert.FromBase64String(Argument(pair, 1)))
                : throw new ArgumentException(SchemaText.BadCall))];
        }
        return [new PrintedSheet(title, Convert.FromBase64String(Argument(args, 1)))];
    }

    /// <summary>
    /// Ce que l'îlot envoie pour un dossier technique : le format, le dossier choisi (vide pour le PDF), le titre, le texte et
    /// les images, chacune <c>[images/schema-1.png, PNG]</c>. Un format inconnu, un texte trop long, une image mal nommée, trop
    /// lourde ou qui n'est pas un PNG refusent l'appel.
    /// </summary>
    private static DossierRequest Dossier(JsonArray args)
    {
        var format = Argument(args, 0);
        var (folder, title, markdown) = (Argument(args, 1), Argument(args, 2), Argument(args, 3));
        if (format is not ("pdf" or "web" or "markdown") || markdown.Length is 0 or > DossierTextLimit || (format != "pdf" && folder.Length == 0)
            || args.Count < 5 || args[4] is not JsonArray list || list.Count > PrintedPagesLimit)
        {
            throw new ArgumentException(SchemaText.BadCall);
        }
        var images = list.Select(item => item is JsonArray pair && pair.Count == 2
            ? new KeyValuePair<string, byte[]>(Argument(pair, 0), Convert.FromBase64String(Argument(pair, 1)))
            : throw new ArgumentException(SchemaText.BadCall)).ToList();
        if (images.Any(image => !DossierImageName().IsMatch(image.Key) || !IsPicture(image.Value)))
        {
            throw new ArgumentException(SchemaText.BadCall);
        }
        return new DossierRequest(format, folder, title, markdown, images);
    }

    [GeneratedRegex(@"\Aimages/schema-[0-9]{1,3}\.png\z", RegexOptions.CultureInvariant)]
    private static partial Regex DossierImageName();

    private static int Number(JsonArray args, int index) =>
        index < args.Count && args[index] is JsonValue value && value.TryGetValue<int>(out var number)
            ? number
            : throw new ArgumentException(SchemaText.BadCall);

    /// <summary>Rien ne reste à enregistrer : le schéma l'est, ou aucun n'était ouvert. Un état inconnu est refusé.</summary>
    private static bool IsDone(string state) => state switch
    {
        Saved or NoneOpen => true,
        Refused or Conflict or Modified => false,
        _ => throw new ArgumentException(SchemaText.BadCall),
    };

    private static (JsonNode? Value, string? Error) Answer<T>(Outcome<T> outcome, Func<T, JsonNode?> map) =>
        outcome.Succeeded ? (map(outcome.Value), null) : (null, outcome.Error);

    private static JsonObject Document(SchemaDocument document) =>
        new() { ["id"] = document.Id, ["texte"] = document.Text, ["empreinte"] = document.Fingerprint };

    private static JsonArray Documents(IReadOnlyList<SchemaDocument> list) => [.. list.Select(document => (JsonNode)Document(document))];

    private static JsonObject Config(SchemaConfig config) => new()
    {
        ["nom"] = config.Name,
        ["libelle"] = config.Label,
        ["origine"] = config.Origin,
        ["le"] = config.At.ToString("yyyy-MM-dd'T'HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture),
    };

    private static JsonArray Configs(IReadOnlyList<SchemaConfig> list) => [.. list.Select(config => (JsonNode)Config(config))];

    private static JsonArray Summaries(IReadOnlyList<SchemaSummary> list)
    {
        var rows = new JsonArray();
        foreach (var schema in list)
        {
            var sheets = new JsonArray();
            foreach (var sheet in schema.Sheets)
            {
                sheets.Add(new JsonObject { ["id"] = sheet.Id, ["titre"] = sheet.Title });
            }
            rows.Add(new JsonObject
            {
                ["id"] = schema.Id,
                ["titre"] = schema.Title,
                ["equipements"] = schema.Devices,
                ["modifieLe"] = schema.ModifiedAt?.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
                ["fiches"] = sheets,
                ["etat"] = PlaceName(schema.Place),
            });
        }
        return rows;
    }

    private const string Active = "actif";
    private const string Archived = "archive";
    private const string Trash = "corbeille";

    private static string PlaceName(SchemaPlace place) => place switch
    {
        SchemaPlace.Archived => Archived,
        SchemaPlace.Trash => Trash,
        _ => Active,
    };

    private static SchemaPlace Place(string name) => name switch
    {
        Active => SchemaPlace.Active,
        Archived => SchemaPlace.Archived,
        Trash => SchemaPlace.Trash,
        _ => throw new ArgumentException(SchemaText.BadCall),
    };

    private static JsonObject SaveAnswer(SaveResult result) => result switch
    {
        SheetSaved saved => new JsonObject { ["statut"] = Saved, ["empreinte"] = saved.Fingerprint },
        SaveConflict conflict => new JsonObject { ["statut"] = Conflict, ["empreinteDisque"] = conflict.DiskFingerprint, ["corpsDisque"] = conflict.DiskBody },
        _ => throw new InvalidOperationException(result.GetType().Name),
    };

    private async Task<(JsonNode? Value, string? Error)> CallAsync(string method, JsonArray args)
    {
        switch (method)
        {
            case "schemas":
                return Answer(await Task.Run(schemas.Schemas).ConfigureAwait(true), Summaries);
            case "schemasRanges":
                return Answer(await Task.Run(schemas.Aside).ConfigureAwait(true), Summaries);
            case "rangerSchema":
                var (moved, place) = (Argument(args, 0), Place(Argument(args, 1)));
                return Answer(await Task.Run(() => schemas.Move(moved, place)).ConfigureAwait(true), _ => null);
            case "lireSchema":
                return Answer(await ReadAsync(Argument(args, 0)).ConfigureAwait(true), Document);
            case "creerSchema":
                var created = Argument(args, 0);
                var creation = await WriteAsync(null, created, () => schemas.Create(created)).ConfigureAwait(true);
                if (creation.Succeeded && HasOpenSchema)
                {
                    // Un ancien format, rangé dans le coffre à son premier enregistrement : c'est le schéma de l'éditeur.
                    _openId ??= creation.Value.Id;
                }
                return Answer(creation, Document);
            case "enregistrerSchema":
                var (id, text, fingerprint) = (Argument(args, 0), Argument(args, 1), Argument(args, 2));
                return Answer(await WriteAsync(id, text, () => schemas.Save(id, text, fingerprint)).ConfigureAwait(true), SaveAnswer);
            case "dupliquerSchema":
                var duplicated = Argument(args, 0);
                return Answer(await Task.Run(() => schemas.Duplicate(duplicated)).ConfigureAwait(true), Document);
            case "modelesSchema":
                return Answer(await Task.Run(schemas.Templates).ConfigureAwait(true), Documents);
            case "creerModeleSchema":
                var template = Argument(args, 0);
                return Answer(await Task.Run(() => schemas.CreateTemplate(template)).ConfigureAwait(true), Document);
            case "retirerModeleSchema":
                var removed = Argument(args, 0);
                return Answer(await Task.Run(() => schemas.SetTemplateAside(removed)).ConfigureAwait(true), _ => null);
            case "exporterSchema":
                var (folder, name, content) = (Argument(args, 0), Argument(args, 1), Convert.FromBase64String(Argument(args, 2)));
                return Answer(await Task.Run(() => schemas.Export(folder, name, content)).ConfigureAwait(true), path => path);
            case "assistantSchema":
                return (Assistant?.State() ?? new JsonObject { ["disponible"] = false, ["moteur"] = string.Empty }, null);
            case "revueSchema":
                var (reviewed, described) = (Argument(args, 0), Argument(args, 1));
                if (Assistant is null || args.Count < 3 || args[2] is not JsonArray named || named.Count > ReviewedElementsLimit || named.Any(name => Text(name) is null))
                {
                    throw new ArgumentException(SchemaText.BadCall);
                }
                return (await Assistant.ReviewAsync(reviewed, described, named.Select(name => Text(name)!).ToHashSet(StringComparer.Ordinal)).ConfigureAwait(true), null);
            case "securiserSchema":
                if (Assistant is null || args.Count < 3 || args[2] is not JsonArray types || types.Count > AssistantSchemaHardening.MaximumTypes || types.Any(type => Text(type) is null))
                {
                    throw new ArgumentException(SchemaText.BadCall);
                }
                return (await Assistant.HardenAsync(Argument(args, 0), Argument(args, 1), [.. types.Select(type => Text(type)!)]).ConfigureAwait(true), null);
            case "decrireReseau":
                if (Assistant is null || args.Count < 4 || args[3] is not JsonArray offered || offered.Count > AssistantSchemaHardening.MaximumTypes || offered.Any(type => Text(type) is null)
                    || Argument(args, 1).Length > AssistantSchemaDescription.MaximumSentence)
                {
                    throw new ArgumentException(SchemaText.BadCall);
                }
                return (await Assistant.DescribeAsync(Argument(args, 0), Argument(args, 1), Argument(args, 2), [.. offered.Select(type => Text(type)!)]).ConfigureAwait(true), null);
            case "topologieSchema":
                if (Assistant is null)
                {
                    throw new ArgumentException(SchemaText.BadCall);
                }
                return (await Assistant.ArrangeAsync(Argument(args, 0), Argument(args, 1)).ConfigureAwait(true), null);
            case "arreterRevueSchema":
                Assistant?.Stop();
                return (null, null);
            case "presenterSchema":
                Present?.Invoke(args.Count > 0 && args[0] is JsonValue presentFlag && presentFlag.TryGetValue<bool>(out var presenting)
                    ? presenting
                    : throw new ArgumentException(SchemaText.BadCall));
                return (null, null);
            case "editerSchema":
                var editing = args.Count > 0 && args[0] is JsonValue editFlag && editFlag.TryGetValue<bool>(out var opened)
                    ? opened
                    : throw new ArgumentException(SchemaText.BadCall);
                FollowEditor(editing);
                Editing?.Invoke(editing);
                return (null, null);
            case "coffreChiffre":
                return (JsonValue.Create(isEncrypted?.Invoke() ?? false), null);
            case "copierImageSchema":
                // « Partager » : l'image du schéma va dans le presse-papiers, prête à être collée dans un message ou un
                // document. Seule une image PNG de taille raisonnable est acceptée, et seulement si quelque chose sait la copier.
                var picture = Convert.FromBase64String(Argument(args, 0));
                if (copyImage is null || !IsPicture(picture))
                {
                    throw new ArgumentException(SchemaText.BadCall);
                }
                copyImage(picture);
                return (null, null);
            case "imprimerSchema":
                // « Imprimer » : la fenêtre de l'application, sur les pages du schéma, une image PNG par feuille sous son titre,
                // l'aperçu ouvert sur la page montrée. Une seule image, sans liste, se tient sous le titre du schéma.
                var printed = Argument(args, 0);
                var sheets = Sheets(printed, args);
                var shown = args.Count > 2 ? Number(args, 2) : 1;
                if (print is null || sheets.Count == 0 || sheets.Count > PrintedPagesLimit || sheets.Any(sheet => !IsPicture(sheet.Png)))
                {
                    throw new ArgumentException(SchemaText.BadCall);
                }
                return (await print(printed, sheets, shown).ConfigureAwait(true) is { } said ? JsonValue.Create(said) : null, null);
            case "choisirDossier":
                return (folders.Pick(Argument(args, 0)), null);
            case "choisirFichierSchema":
                return (pickFile(), null);
            case "lireImportSchema":
                var imported = Argument(args, 0);
                return Answer(await Task.Run(() => schemas.ReadImport(imported)).ConfigureAwait(true), importedText => importedText);
            case "lireImportVisio":
                // Un fichier Visio (.vsdx, 37B) : ses octets, en base 64 ; l'îlot l'ouvre et le traduit.
                var visio = Argument(args, 0);
                return Answer(await Task.Run(() => schemas.ReadVisio(visio)).ConfigureAwait(true), bytes => Convert.ToBase64String(bytes));
            case "choisirImageSchema":
                // « Image… » (37C) : la fenêtre de Windows, puis l'image copiée dans schemas/images/ ; rien si rien n'est choisi.
                if (PickImage?.Invoke() is not { } image)
                {
                    return (null, null);
                }
                return Answer(await Task.Run(() => schemas.AddImageFile(image)).ConfigureAwait(true), name => name);
            case "ajouterImageSchema":
                // Une image tirée d'un fichier Visio, gardée avec le schéma importé : rangée à côté des autres, jamais à leur place.
                var (wanted, added) = (Argument(args, 0), Convert.FromBase64String(Argument(args, 1)));
                if (added.Length is 0 or > SchemaImageLimit)
                {
                    throw new ArgumentException(SchemaText.BadCall);
                }
                return Answer(await Task.Run(() => schemas.AddImage(wanted, added)).ConfigureAwait(true), name => name);
            case "lireImageSchema":
                var imageName = Argument(args, 0);
                return Answer(await Task.Run(() => schemas.ReadImage(imageName)).ConfigureAwait(true), read => new JsonObject { ["type"] = read.Type, ["donnees"] = Convert.ToBase64String(read.Bytes) });
            case "configsEquipement":
                var (listedSchema, listedDevice) = (Argument(args, 0), Argument(args, 1));
                return Answer(await Task.Run(() => schemas.Configs(listedSchema, listedDevice)).ConfigureAwait(true), Configs);
            case "joindreConfig":
                var (attachedSchema, attachedDevice, label, origin, configText) = (Argument(args, 0), Argument(args, 1), Argument(args, 2), Argument(args, 3), Argument(args, 4));
                return Answer(await Task.Run(() => schemas.AttachConfig(attachedSchema, attachedDevice, label, origin, configText)).ConfigureAwait(true), Config);
            case "joindreFichierConfig":
                // « Joindre un fichier… » : la fenêtre de Windows, puis le fichier texte choisi, joint tel quel ; rien s'il n'est pas choisi.
                var (fileSchema, fileDevice) = (Argument(args, 0), Argument(args, 1));
                if (pickConfig?.Invoke() is not { } chosen)
                {
                    return (null, null);
                }
                return Answer(await Task.Run(() => schemas.AttachConfigFile(fileSchema, fileDevice, chosen)).ConfigureAwait(true), Config);
            case "lireConfig":
                var (readSchema, readDevice, readName) = (Argument(args, 0), Argument(args, 1), Argument(args, 2));
                return Answer(await Task.Run(() => schemas.ReadConfig(readSchema, readDevice, readName)).ConfigureAwait(true), configRead => configRead);
            case "fichesDuSchema":
                var cited = Argument(args, 0);
                if (linkedSheets is null)
                {
                    return (new JsonArray(), null);
                }
                return (new JsonArray([.. (await linkedSheets(cited).ConfigureAwait(true)).Select(sheet => (JsonNode)new JsonObject { ["titre"] = sheet.Title, ["corps"] = sheet.Body })]), null);
            case "dossierTechnique":
                var asked = Dossier(args);
                if (dossier is null)
                {
                    throw new ArgumentException(SchemaText.BadCall);
                }
                return (await dossier(asked).ConfigureAwait(true) is { } told ? JsonValue.Create(told) : null, null);
            case "ouvrirFiche":
                openSheet(Argument(args, 0));
                return (null, null);
            case "ouvrirFicheA":
                var (sheetAt, start, end) = (Argument(args, 0), Number(args, 1), Number(args, 2));
                if (OpenSheetAt is { } openAt)
                {
                    openAt(sheetAt, start, end);
                }
                else
                {
                    openSheet(sheetAt);
                }
                return (null, null);
            case "fichesEquipement":
                var (aboutSchema, aboutDevice) = (Argument(args, 0), Argument(args, 1));
                var about = SheetsAbout is { } find ? await find(aboutSchema, aboutDevice).ConfigureAwait(true) : [];
                return (new JsonArray([.. about.Select(sheet => (JsonNode)new JsonObject
                {
                    ["id"] = sheet.Id,
                    ["titre"] = sheet.Title,
                    ["quoi"] = sheet.Kinds,
                    ["debut"] = sheet.Start,
                    ["fin"] = sheet.End,
                })]), null);
            case "editeurFerme":
                editorClosed?.Invoke();
                return (null, null);
            case "issueMemoire":
                var recall = Argument(args, 0) switch
                {
                    "valide" => KyfRev.Domain.Reviews.ReviewRecall.Remembered,
                    "oublie" => KyfRev.Domain.Reviews.ReviewRecall.Forgotten,
                    _ => throw new ArgumentException(SchemaText.BadCall),
                };
                MemoryOutcome?.Invoke(recall);
                return (null, null);
            case "etatSauvegarde":
                var (request, state) = (Number(args, 0), Argument(args, 1));
                Finished?.Invoke(this, new FinishReport(request, IsDone(state), state == Conflict));
                return (null, null);
            default:
                throw new ArgumentException(SchemaText.BadCall);
        }
    }
}

/// <summary>Ce que l'îlot dit avoir fini, à la demande de l'application.</summary>
/// <param name="Request">Le numéro de la demande.</param>
/// <param name="Done">Rien ne reste à enregistrer : le schéma l'est, ou aucun n'était ouvert.</param>
/// <param name="InConflict">Le schéma a changé ailleurs : une des deux versions est à choisir dans l'éditeur.</param>
internal readonly record struct FinishReport(int Request, bool Done, bool InConflict = false);

/// <summary>Une fiche qui cite un schéma, pour l'annexe de son dossier technique : son titre et son texte Markdown.</summary>
/// <param name="Title">Son titre.</param>
/// <param name="Body">Son texte, sans en-tête.</param>
internal sealed record LinkedSheet(string Title, string Body);

/// <summary>Un dossier technique à sortir (35A).</summary>
/// <param name="Format"><c>pdf</c>, <c>web</c> ou <c>markdown</c>.</param>
/// <param name="Folder">Le dossier choisi ; vide pour le PDF, qui passe par la fenêtre « Imprimer ».</param>
/// <param name="Title">Son titre.</param>
/// <param name="Markdown">Son texte, ses pages séparées par des sauts de page.</param>
/// <param name="Images">Les images PNG des pages du schéma, par chemin relatif.</param>
internal sealed record DossierRequest(string Format, string Folder, string Title, string Markdown, IReadOnlyList<KeyValuePair<string, byte[]>> Images);

/// <summary>Une feuille d'une impression de schéma : une page, son titre et son image PNG.</summary>
/// <param name="Title">Le titre imprimé au-dessus de l'image (« Réseau - Étage 2 »).</param>
/// <param name="Png">L'image.</param>
internal sealed record PrintedSheet(string Title, byte[] Png);
