using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.ComponentModel;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// L'assistant de l'éditeur de schémas (rangée 47C) : il reçoit de l'îlot la description d'un schéma, la confie au moteur de
/// ce poste, et rend des constats lus comme des données. La première fois dans un coffre, la fenêtre de l'application montre
/// ce qui part ; rien ne part sans « Envoyer ». Rien n'est modifié dans le schéma.
/// </summary>
public sealed partial class SchemaAssistantViewModel : ObservableObject, IDisposable
{
    private const string Done = "ok";
    private const string Cancelled = "annule";
    private const string Broken = "panne";

    private readonly MachineSettings _machine;
    private readonly IAssistantEngine _engine;
    private readonly Func<string?> _root;
    private TaskCompletionSource<bool>? _confirming;
    private Action? _stop;

    /// <summary>L'assistant des schémas du coffre ouvert, sur les réglages de ce poste.</summary>
    /// <param name="machine">Les réglages du poste.</param>
    /// <param name="engine">Le moteur qui répond.</param>
    /// <param name="root">Le dossier du coffre ouvert ; rien sans coffre.</param>
    public SchemaAssistantViewModel(MachineSettings machine, IAssistantEngine engine, Func<string?> root)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(root);
        _machine = machine;
        _engine = engine;
        _root = root;
    }

    /// <summary>L'assistant est activé sur ce poste et autorisé dans ce coffre : la revue lui demande son jugement.</summary>
    public bool IsAvailable => AssistantAccess.IsAllowed(_machine.Current, _root() ?? string.Empty);

    /// <summary>La fenêtre d'avant le premier envoi est ouverte.</summary>
    [ObservableProperty]
    public partial bool IsConfirming { get; private set; }

    /// <summary>Avant l'envoi : « Le schéma « Siège » ».</summary>
    [ObservableProperty]
    public partial string ConfirmSchema { get; private set; } = string.Empty;

    /// <summary>Avant l'envoi : les mots de la description du schéma.</summary>
    [ObservableProperty]
    public partial string ConfirmSchemaWords { get; private set; } = string.Empty;

    /// <summary>Avant l'envoi : les mots des consignes.</summary>
    [ObservableProperty]
    public partial string ConfirmInstructionsWords { get; private set; } = string.Empty;

    /// <summary>Avant l'envoi : les mots d'« À propos de moi ».</summary>
    [ObservableProperty]
    public partial string ConfirmAboutWords { get; private set; } = string.Empty;

    /// <summary>« À propos de moi » n'est pas vide : il part aussi.</summary>
    [ObservableProperty]
    public partial bool ConfirmHasAbout { get; private set; }

    /// <summary>Avant l'envoi : ce qui part, mot pour mot.</summary>
    [ObservableProperty]
    public partial string ConfirmExact { get; private set; } = string.Empty;

    /// <summary>« Voir le texte exact » est ouvert.</summary>
    [ObservableProperty]
    public partial bool ShowsExact { get; set; }

    /// <summary>« Ne plus me le demander pour ce coffre » : décochée au départ.</summary>
    [ObservableProperty]
    public partial bool Silence { get; set; }

    /// <summary>Ce que l'îlot doit savoir avant d'offrir le jugement de l'assistant : s'il peut servir ici, et qui répond.</summary>
    public JsonObject State() => new() { ["disponible"] = IsAvailable, ["moteur"] = AssistantText.ClaudeCode };

    /// <summary>
    /// La revue d'un schéma par l'assistant. Rend « ok » avec ses constats, « annule » si rien n'est parti (fenêtre refermée,
    /// demande arrêtée, assistant coupé), ou « panne » avec ce qu'il faut en dire.
    /// </summary>
    /// <param name="title">Le titre du schéma.</param>
    /// <param name="description">Sa description : noms, types, adresses, VLAN et liens.</param>
    /// <param name="elements">Les identifiants de ses équipements et de ses liens : un constat ne se pose que sur l'un d'eux.</param>
    public Task<JsonObject> ReviewAsync(string title, string description, IReadOnlyCollection<string> elements)
    {
        ArgumentNullException.ThrowIfNull(elements);
        return AskAsync(title, description, AssistantSchemaReview.Request, answer => Findings(answer, elements));
    }

    /// <summary>
    /// « Sécuriser ce schéma » (rangées 49C et 55) : l'assistant écrit, pour chacun des trois niveaux, une intention en six
    /// opérations, sans aucune coordonnée. Rend « ok » avec ces opérations, que l'éditeur vérifie, place et dessine
    /// lui-même ; « annule » ou « panne » comme pour la revue.
    /// </summary>
    /// <param name="title">Le titre du schéma.</param>
    /// <param name="description">Sa description : noms, types, rôles, VLAN et liens, sans adresse ni place.</param>
    /// <param name="types">Les types du catalogue de l'éditeur, parmi lesquels l'assistant choisit.</param>
    public Task<JsonObject> HardenAsync(string title, string description, IReadOnlyList<string> types)
    {
        ArgumentNullException.ThrowIfNull(types);
        return AskAsync(title, description, (custom, about, described) => AssistantSchemaHardening.Request(custom, about, described, types), Operations);
    }

    /// <summary>
    /// « Décrire un réseau en une phrase » (rangée 59, lot 6A) : l'assistant dit quels équipements la phrase décrit, par type
    /// et par nom, et comment ils se câblent, sans aucune place. Rend « ok » avec cette description, que l'éditeur vérifie,
    /// place et montre en aperçu ; « annule » ou « panne » comme pour la revue.
    /// </summary>
    /// <param name="title">Le titre du schéma.</param>
    /// <param name="sentence">La phrase.</param>
    /// <param name="existing">Ce qui est déjà sur la page : noms et types, sans adresse ni place.</param>
    /// <param name="types">Les types du catalogue de l'éditeur, parmi lesquels l'assistant choisit.</param>
    public Task<JsonObject> DescribeAsync(string title, string sentence, string existing, IReadOnlyList<string> types)
    {
        ArgumentNullException.ThrowIfNull(sentence);
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(types);
        // Ce qui part se compte en entier avant l'envoi : la phrase, et les noms de ce qui est déjà sur la page.
        return AskAsync(title, (sentence + "\n\n" + existing).Trim(), (custom, about, _) => AssistantSchemaDescription.Request(custom, about, sentence, existing, types), Described);
    }

    /// <summary>
    /// « Réorganiser » avec l'assistant (rangée 51) : il recommande une topologie prise dans une liste fermée, et dit
    /// pourquoi. Rend « ok » avec elle, que l'éditeur dessine lui-même ; « annule » ou « panne » comme pour la revue.
    /// </summary>
    /// <param name="title">Le titre du schéma.</param>
    /// <param name="description">Sa description : noms, types, adresses, VLAN et liens.</param>
    public Task<JsonObject> ArrangeAsync(string title, string description) =>
        AskAsync(title, description, AssistantSchemaTopology.Request, Layout);

    private async Task<JsonObject> AskAsync(string title, string description, Func<NamedValues, string, string, AssistantRequest> ask, Func<string, JsonObject?> read)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(description);
        if (!IsAvailable || IsConfirming || _stop is not null)
        {
            return new JsonObject { ["etat"] = Cancelled };
        }
        if (description.Length > AssistantSchemaReview.MaximumLength)
        {
            return Failure(AssistantText.SchemaTooLong, string.Empty);
        }
        var preferences = _machine.Current;
        var root = _root() ?? string.Empty;
        var request = ask(preferences.AssistantTexts, title, description);
        if (AssistantAccess.AsksBeforeSending(preferences, root))
        {
            var about = AssistantContexts.Of(preferences.AssistantTexts, AssistantContextKind.AboutMe);
            ConfirmSchema = AssistantText.ConfirmSchema(title);
            ConfirmSchemaWords = AssistantText.WordCount(WordsOf(description));
            ConfirmInstructionsWords = AssistantText.WordCount(WordsOf(request.Instructions) - WordsOf(about));
            ConfirmHasAbout = about.Length > 0;
            ConfirmAboutWords = AssistantText.WordCount(WordsOf(about));
            ConfirmExact = request.Instructions + "\n\n" + request.Content;
            ShowsExact = false;
            Silence = false;
            _confirming = new TaskCompletionSource<bool>();
            IsConfirming = true;
            var send = await _confirming.Task.ConfigureAwait(true);
            _confirming = null;
            if (!send)
            {
                return new JsonObject { ["etat"] = Cancelled };
            }
            if (Silence && root.Length > 0)
            {
                _machine.Update(p => p with { AssistantVaults = p.AssistantVaults.With(root, AssistantAccess.Silent) });
            }
        }
        using var asking = new CancellationTokenSource();
        _stop = asking.Cancel;
        AssistantAnswer answer;
        try
        {
            answer = await _engine.AskAsync(request, asking.Token).ConfigureAwait(true);
        }
        finally
        {
            _stop = null;
        }
        if (answer.Failure == AssistantFailure.Stopped)
        {
            return new JsonObject { ["etat"] = Cancelled };
        }
        if (!answer.IsSuccess)
        {
            return Failure(AssistantText.FailureTitle(answer.Failure), AssistantText.FailureHelp(answer.Failure));
        }
        return read(answer.Text) ?? Failure(AssistantText.FailureTitle(AssistantFailure.Unreadable), AssistantText.FailureHelp(AssistantFailure.Unreadable));
    }

    private static JsonObject? Findings(string answer, IReadOnlyCollection<string> elements)
    {
        if (AssistantSchemaReview.Read(answer, elements) is not { } findings)
        {
            return null;
        }
        var list = new JsonArray();
        foreach (var finding in findings)
        {
            list.Add(new JsonObject
            {
                ["famille"] = finding.Family == AssistantSchemaFamily.Security ? "securite" : "lisibilite",
                ["element"] = finding.Element,
                ["titre"] = finding.Title,
                ["detail"] = finding.Detail,
            });
        }
        return new JsonObject { ["etat"] = Done, ["constats"] = list };
    }

    private static JsonObject? Layout(string answer) =>
        AssistantSchemaTopology.Read(answer) is { } layout
            ? new JsonObject { ["etat"] = Done, ["topologie"] = layout.Topology, ["raison"] = layout.Reason }
            : null;

    private static JsonObject? Described(string answer) =>
        AssistantSchemaDescription.Read(answer) is { } description ? new JsonObject { ["etat"] = Done, ["description"] = description } : null;

    private static JsonObject? Operations(string answer)
    {
        if (AssistantSchemaHardening.Read(answer) is not { } operations)
        {
            return null;
        }
        var levels = new JsonObject();
        foreach (var level in AssistantSchemaHardening.Levels)
        {
            levels[level] = new JsonArray([.. operations.Where(operation => operation.Level == level).Select(operation => (JsonNode)operation.Operation)]);
        }
        return new JsonObject { ["etat"] = Done, ["niveaux"] = levels };
    }

    /// <summary>La réponse à la fenêtre d'avant l'envoi : envoyer, ou ne rien envoyer.</summary>
    public void AnswerConfirm(bool send)
    {
        if (!IsConfirming)
        {
            return;
        }
        IsConfirming = false;
        _confirming?.TrySetResult(send);
    }

    /// <summary>Arrête la demande en cours ; une fenêtre d'avant l'envoi encore ouverte se referme sans rien envoyer.</summary>
    public void Stop()
    {
        AnswerConfirm(false);
        _stop?.Invoke();
    }

    /// <inheritdoc/>
    public void Dispose() => Stop();

    private static JsonObject Failure(string title, string help) => new() { ["etat"] = Broken, ["titre"] = title, ["aide"] = help };

    private static int WordsOf(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
}
