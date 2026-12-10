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
    public async Task<JsonObject> ReviewAsync(string title, string description, IReadOnlyCollection<string> elements)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(description);
        ArgumentNullException.ThrowIfNull(elements);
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
        var request = AssistantSchemaReview.Request(preferences.AssistantTexts, title, description);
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
        if (AssistantSchemaReview.Read(answer.Text, elements) is not { } findings)
        {
            return Failure(AssistantText.FailureTitle(AssistantFailure.Unreadable), AssistantText.FailureHelp(AssistantFailure.Unreadable));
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
