using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using KyfRev.Application.Model;

namespace KyfRev.Infrastructure.Windows.Tests;

[TestClass]
public sealed class ClaudeCodeTests
{
    private static readonly AssistantRequest Request = new("Consignes", "La fiche");

    private static readonly string[] Launch = ["--safe-mode", "--print", "--output-format", "json", "--tools", "", "--strict-mcp-config", "--disable-slash-commands", "--no-session-persistence", "--system-prompt", "Consignes"];

    private static readonly string[] WithSchema = ["--json-schema", "{\"type\":\"object\"}"];

    private static ClaudeCode Engine(ClaudeCode.ProgramRun run, Action<ProcessStartInfo, string>? seen = null) =>
        new(() => @"C:\Outils\claude.exe", (start, input, _) =>
        {
            seen?.Invoke(start, input);
            return Task.FromResult(run);
        });

    [TestMethod]
    public async Task The_program_is_started_without_any_tool_and_receives_the_content_on_its_input()
    {
        ProcessStartInfo? started = null;
        var given = string.Empty;
        var engine = Engine(new(0, "{\"is_error\":false,\"result\":\"prêt\"}", ""), (start, input) => (started, given) = (start, input));

        var answer = await engine.AskAsync(Request, CancellationToken.None);

        Assert.IsTrue(engine.IsInstalled());
        Assert.IsTrue(answer.IsSuccess);
        Assert.AreEqual("prêt", answer.Text);
        Assert.AreEqual("La fiche", given, "ce qui est confié passe par l'entrée, jamais par la ligne de commande");
        Assert.AreEqual(@"C:\Outils\claude.exe", started!.FileName);
        Assert.IsFalse(started.UseShellExecute);
        Assert.IsTrue(started.CreateNoWindow);
        var arguments = started.ArgumentList.ToArray();
        CollectionAssert.AreEqual(Launch, arguments);
        CollectionAssert.DoesNotContain(arguments, "--bare", "« --bare » sortirait de l'abonnement");
        CollectionAssert.DoesNotContain(arguments, "La fiche");
        Assert.AreEqual(Path.GetTempPath(), started.WorkingDirectory, "hors de tout projet");
    }

    [TestMethod]
    public async Task A_schema_asks_for_structured_data_and_only_that_is_returned()
    {
        ProcessStartInfo? started = null;
        var request = Request with { Schema = "{\"type\":\"object\"}" };
        var engine = Engine(new(0, "{\"result\":\"voilà\",\"structured_output\":{\"propositions\":[]}}", ""), (start, _) => started = start);

        var answer = await engine.AskAsync(request, CancellationToken.None);

        Assert.AreEqual("{\"propositions\":[]}", answer.Text);
        CollectionAssert.AreEqual(WithSchema, started!.ArgumentList.TakeLast(2).ToArray());
        Assert.AreEqual(AssistantFailure.Unreadable, (await Engine(new(0, "{\"result\":\"du texte\"}", "")).AskAsync(request, CancellationToken.None)).Failure);
    }

    [TestMethod]
    public async Task Without_the_program_nothing_is_started()
    {
        var engine = new ClaudeCode(() => null, (_, _, _) => throw new AssertFailedException("Rien ne doit démarrer."));

        Assert.IsFalse(engine.IsInstalled());
        Assert.AreEqual(AssistantFailure.NotFound, (await engine.AskAsync(Request, CancellationToken.None)).Failure);
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => engine.AskAsync(null!, CancellationToken.None));
    }

    [TestMethod]
    [DataRow(1, "{\"is_error\":true,\"result\":\"Not logged in · Please run /login\"}", "", AssistantFailure.NotSignedIn)]
    [DataRow(0, "{\"is_error\":true,\"result\":\"Claude usage limit reached\"}", "", AssistantFailure.LimitReached)]
    [DataRow(1, "{\"is_error\":true,\"result\":\"API Error: fetch failed\"}", "", AssistantFailure.Offline)]
    [DataRow(1, "{\"is_error\":true,\"result\":\"autre chose\"}", "", AssistantFailure.Failed)]
    [DataRow(1, "{\"result\":12}", "getaddrinfo ENOTFOUND", AssistantFailure.Offline)]
    [DataRow(1, "", "Invalid API key · Please run /login", AssistantFailure.NotSignedIn)]
    [DataRow(1, "", "", AssistantFailure.Failed)]
    [DataRow(1, "", "error: unknown option '--safe-mode'", AssistantFailure.Outdated)]
    [DataRow(0, "pas du JSON", "", AssistantFailure.Unreadable)]
    [DataRow(0, "rate limit, pas du JSON", "", AssistantFailure.LimitReached)]
    [DataRow(0, "[1]", "", AssistantFailure.Unreadable)]
    [DataRow(0, "{\"result\":\"\"}", "", AssistantFailure.Unreadable)]
    [DataRow(0, "{\"is_error\":false}", "", AssistantFailure.Unreadable)]
    public async Task What_the_program_says_of_a_failure_is_translated(int code, string output, string errors, AssistantFailure expected)
    {
        var answer = await Engine(new(code, output, errors)).AskAsync(Request, CancellationToken.None);

        Assert.IsFalse(answer.IsSuccess);
        Assert.AreEqual(expected, answer.Failure);
        Assert.AreEqual(string.Empty, answer.Text);
    }

    [TestMethod]
    public async Task A_stopped_request_a_refused_start_and_a_broken_pipe_are_failures_not_exceptions()
    {
        static ClaudeCode Throwing(Exception error) => new(() => "claude.exe", (_, _, _) => Task.FromException<ClaudeCode.ProgramRun>(error));

        Assert.AreEqual(AssistantFailure.Stopped, (await Throwing(new OperationCanceledException()).AskAsync(Request, CancellationToken.None)).Failure);
        Assert.AreEqual(AssistantFailure.NotFound, (await Throwing(new Win32Exception(2)).AskAsync(Request, CancellationToken.None)).Failure);
        var broken = await Throwing(new IOException("tube rompu")).AskAsync(Request, CancellationToken.None);
        Assert.AreEqual((AssistantFailure.Failed, "tube rompu"), (broken.Failure, broken.Detail));
        Assert.ThrowsExactly<ArgumentNullException>(() => ClaudeCode.Read(null!, false));
    }

    [TestMethod]
    public void The_program_is_looked_for_on_the_path_then_where_its_installer_puts_it()
    {
        const string profile = @"C:\Users\Essai";
        var local = Path.Combine(profile, ".local", "bin", "claude.exe");

        Assert.AreEqual(@"D:\Outils\claude.exe", ClaudeCode.Find(@"relatif; C:\Windows ;D:\Outils", profile, path => path is @"D:\Outils\claude.exe" || path == local));
        Assert.AreEqual(local, ClaudeCode.Find(null, profile, path => path == local));
        Assert.IsNull(ClaudeCode.Find(@"C:\Windows", profile, _ => false));
        Assert.IsNull(ClaudeCode.Find(@"relatif", profile, path => path.StartsWith("relatif", StringComparison.Ordinal)), "un dossier relatif du PATH n'est pas suivi");
        // Le vrai poste : la recherche ne lance rien et ne lève pas, que le programme y soit ou non.
        _ = new ClaudeCode().IsInstalled();
    }

    [TestMethod]
    public async Task A_real_program_receives_the_input_and_gives_back_its_output_and_its_code()
    {
        // Le mot cherché est sans accent : findstr lit son argument dans la page de codes du poste, pas en UTF-8, et ne
        // trouverait pas « prêt » sur une machine réglée autrement. La ligne rendue, elle, garde ses accents.
        var run = await ClaudeCode.RunAsync(Redirected("findstr.exe", "kyfRev"), "kyfRev est prêt\r\n", CancellationToken.None);

        Assert.AreEqual(0, run.Code);
        StringAssert.Contains(run.Output, "kyfRev est prêt", StringComparison.Ordinal);
        Assert.AreEqual(string.Empty, run.Errors);
    }

    [TestMethod]
    public async Task Stopping_a_request_stops_the_program_too()
    {
        using var stop = new CancellationTokenSource();
        var before = Process.GetProcessesByName("PING").Select(process => process.Id).ToHashSet();
        await stop.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => ClaudeCode.RunAsync(Redirected("ping.exe", "-n", "60", "127.0.0.1"), string.Empty, stop.Token));

        Assert.IsEmpty(Process.GetProcessesByName("PING").Where(process => !before.Contains(process.Id) && !process.HasExited).ToArray(), "le programme lancé est arrêté avant que l'arrêt soit annoncé");
    }

    private static ProcessStartInfo Redirected(string program, params string[] arguments)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, program))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }
        return start;
    }
}
