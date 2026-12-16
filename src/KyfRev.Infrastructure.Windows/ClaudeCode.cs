using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;

namespace KyfRev.Infrastructure.Windows;

/// <summary>
/// L'assistant par Claude Code installé sur ce poste : le programme officiel, lancé tel quel, avec le compte auquel la
/// personne s'y est connectée elle-même. kyfRev ne lit ni ne garde aucun identifiant. Le programme est lancé sans aucun
/// outil : il ne lit aucun fichier, n'écrit rien, ne va pas sur le web ; il reçoit les consignes et ce qu'on lui confie,
/// et rend du texte. Rien n'est lancé sans une demande.
/// </summary>
public sealed class ClaudeCode : IAssistantEngine
{
    /// <summary>Au-delà, la demande est arrêtée.</summary>
    internal static readonly TimeSpan Patience = TimeSpan.FromMinutes(3);

    private readonly Func<string?> _find;
    private readonly Func<ProcessStartInfo, string, CancellationToken, Task<ProgramRun>> _run;

    /// <summary>Le programme « claude.exe » trouvé sur ce poste.</summary>
    public ClaudeCode()
        : this(() => Find(Environment.GetEnvironmentVariable("PATH"), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), File.Exists), RunAsync)
    {
    }

    internal ClaudeCode(Func<string?> find, Func<ProcessStartInfo, string, CancellationToken, Task<ProgramRun>> run)
    {
        _find = find;
        _run = run;
    }

    /// <summary>Ce qu'un programme a rendu : son code de sortie, ce qu'il a écrit, ses erreurs.</summary>
    internal sealed record ProgramRun(int Code, string Output, string Errors);

    /// <inheritdoc/>
    public bool IsInstalled() => _find() is not null;

    /// <inheritdoc/>
    public async Task<AssistantAnswer> AskAsync(AssistantRequest request, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (_find() is not { } program)
        {
            return AssistantAnswer.Failed(AssistantFailure.NotFound);
        }
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(Patience);
        try
        {
            var run = await _run(Start(program, request), request.Content, limit.Token).ConfigureAwait(false);
            return Read(run, request.Schema is not null);
        }
        catch (OperationCanceledException)
        {
            return AssistantAnswer.Failed(AssistantFailure.Stopped);
        }
        catch (Win32Exception refused)
        {
            return AssistantAnswer.Failed(AssistantFailure.NotFound, refused.Message);
        }
        catch (IOException broken)
        {
            return AssistantAnswer.Failed(AssistantFailure.Failed, broken.Message);
        }
    }

    /// <summary>
    /// Le lancement : une seule réponse, en JSON, sans aucun outil, sans serveur MCP, sans commande ni session gardée. Le
    /// contenu confié passe par l'entrée du programme, jamais par sa ligne de commande. « --safe-mode » écarte ce que la
    /// personne a réglé pour son propre usage (consignes CLAUDE.md, mémoire, automatismes, extensions) : sans lui, cela
    /// s'ajouterait à ce qui part, alors que kyfRev montre l'envoi mot pour mot. Il garde l'abonnement.
    /// </summary>
    internal static ProcessStartInfo Start(string program, AssistantRequest request)
    {
        var start = new ProcessStartInfo(program)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            // Hors de tout projet : aucun fichier de consignes d'un dossier n'entre dans la demande.
            WorkingDirectory = Path.GetTempPath(),
        };
        foreach (var argument in new[] { SafeMode, "--print", "--output-format", "json", "--tools", "", "--strict-mcp-config", "--disable-slash-commands", "--no-session-persistence", "--system-prompt", request.Instructions })
        {
            start.ArgumentList.Add(argument);
        }
        if (request.Schema is { } schema)
        {
            start.ArgumentList.Add("--json-schema");
            start.ArgumentList.Add(schema);
        }
        return start;
    }

    /// <summary>
    /// « claude.exe » dans les dossiers du PATH, puis là où l'installateur officiel le pose. Seul le programme lui-même est
    /// retenu : un script « .cmd » passerait par l'interpréteur de commandes, qui relirait les consignes à sa façon.
    /// </summary>
    internal static string? Find(string? path, string profile, Func<string, bool> exists)
    {
        var folders = (path ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(Path.IsPathFullyQualified)
            .Append(Path.Combine(profile, ".local", "bin"));
        return folders.Select(folder => Path.Combine(folder, "claude.exe")).FirstOrDefault(exists);
    }

    /// <summary>La réponse du programme, ou la panne qu'il décrit.</summary>
    internal static AssistantAnswer Read(ProgramRun run, bool structured)
    {
        ArgumentNullException.ThrowIfNull(run);
        var output = run.Output.Trim();
        if (output.Length == 0)
        {
            return AssistantAnswer.Failed(Kind(run.Errors, AssistantFailure.Failed), run.Errors.Trim());
        }
        try
        {
            using var document = JsonDocument.Parse(output);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return AssistantAnswer.Failed(AssistantFailure.Unreadable);
            }
            var text = root.TryGetProperty("result", out var result) && result.ValueKind == JsonValueKind.String ? result.GetString() ?? string.Empty : string.Empty;
            if (run.Code != 0 || (root.TryGetProperty("is_error", out var error) && error.ValueKind == JsonValueKind.True))
            {
                return AssistantAnswer.Failed(Kind(text + " " + run.Errors, AssistantFailure.Failed), text);
            }
            if (structured)
            {
                return root.TryGetProperty("structured_output", out var data) && data.ValueKind is JsonValueKind.Object or JsonValueKind.Array
                    ? AssistantAnswer.Of(data.GetRawText())
                    : AssistantAnswer.Failed(AssistantFailure.Unreadable);
            }
            return text.Length > 0 ? AssistantAnswer.Of(text) : AssistantAnswer.Failed(AssistantFailure.Unreadable);
        }
        catch (JsonException)
        {
            return AssistantAnswer.Failed(Kind(output + " " + run.Errors, AssistantFailure.Unreadable));
        }
    }

    /// <summary>L'option qui n'ajoute rien à la demande. Une version qui ne la connaît pas refuse de partir : rien n'est envoyé.</summary>
    private const string SafeMode = "--safe-mode";

    /// <summary>La panne que ces mots décrivent ; <paramref name="otherwise"/> s'ils n'en disent rien.</summary>
    internal static AssistantFailure Kind(string said, AssistantFailure otherwise)
    {
        bool Says(params string[] words) => words.Any(word => said.Contains(word, StringComparison.OrdinalIgnoreCase));
        if (Says("unknown option"))
        {
            return AssistantFailure.Outdated;
        }
        if (Says("/login", "not logged in", "log in", "authentication", "unauthorized", "invalid api key", "oauth"))
        {
            return AssistantFailure.NotSignedIn;
        }
        if (Says("usage limit", "rate limit", "limit reached", "quota", "overloaded"))
        {
            return AssistantFailure.LimitReached;
        }
        if (Says("ENOTFOUND", "ECONNREFUSED", "ECONNRESET", "ETIMEDOUT", "network", "connection error", "fetch failed", "offline"))
        {
            return AssistantFailure.Offline;
        }
        return otherwise;
    }

    /// <summary>
    /// Lance le programme, lui donne <paramref name="input"/> et attend sa fin. Une demande arrêtée arrête aussi le programme
    /// et ceux qu'il a lancés.
    /// </summary>
    internal static async Task<ProgramRun> RunAsync(ProcessStartInfo start, string input, CancellationToken cancellation)
    {
        using var process = Process.Start(start) ?? throw new Win32Exception();
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(cancellation);
            var errors = process.StandardError.ReadToEndAsync(cancellation);
            await process.StandardInput.WriteAsync(input.AsMemory(), cancellation).ConfigureAwait(false);
            process.StandardInput.Close();
            await process.WaitForExitAsync(cancellation).ConfigureAwait(false);
            return new ProgramRun(process.ExitCode, await output.ConfigureAwait(false), await errors.ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                // Attendu jusqu'au bout : à l'annonce de l'arrêt, plus rien ne tourne.
                await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            }
            throw;
        }
    }
}
