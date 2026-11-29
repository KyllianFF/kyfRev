using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace KyfRev.Infrastructure.Windows;

/// <summary>
/// Un seul kyfRev par session Windows et par installation : relancé alors qu'il tourne déjà (réduit dans la barre d'état
/// ou derrière d'autres fenêtres), kyfRev réveille celui qui est ouvert, qui se montre, et se referme. Le nom tient au
/// chemin de l'exécutable : kyfRev installé et une version en cours de développement ne se gênent pas.
/// Les fichiers Markdown donnés au second lancement (rangée 35C) passent au premier par un canal nommé que seul l'utilisateur
/// de la session peut ouvrir ; rien n'est écrit sur le disque.
/// </summary>
public sealed partial class SingleInstance : IDisposable
{
    /// <summary>Autorise n'importe quel processus à passer au premier plan (ASFW_ANY).</summary>
    private const int AnyProcess = -1;

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _wake;
    private readonly string _pipe;
    private readonly ConcurrentQueue<string> _handed = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly Task? _serving;
    private RegisteredWaitHandle? _listening;
    private bool _disposed;

    /// <summary>Réclame le nom <paramref name="name"/> pour cette session Windows.</summary>
    public SingleInstance(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _mutex = new Mutex(initiallyOwned: true, @"Local\" + name, out var first);
        IsFirst = first;
        _wake = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\" + name + ".reveil");
        _pipe = name + ".fichiers";
        if (first)
        {
            _serving = Task.Run(() => ServeAsync(_stop.Token));
        }
    }

    /// <summary>Au plus, les fichiers reçus d'un lancement.</summary>
    internal const int MaxHanded = 64;

    /// <summary>Le temps laissé au premier kyfRev pour prendre les fichiers.</summary>
    internal TimeSpan HandTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Un fichier n'a pas pu passer : la raison, pour le journal.</summary>
    public Action<string>? Trouble { get; set; }

    /// <summary>
    /// Passe les fichiers <paramref name="files"/> au kyfRev déjà ouvert, qui les reprendra (<see cref="TakeHanded"/>) une fois
    /// réveillé. S'il ne les prend pas à temps, ce lancement le dit, et le réveille quand même.
    /// </summary>
    public void Hand(IReadOnlyCollection<string> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        if (files.Count == 0)
        {
            return;
        }
        try
        {
            using var client = new NamedPipeClientStream(".", _pipe, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect(HandTimeout);
            using var writer = new StreamWriter(client, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            foreach (var file in files)
            {
                writer.WriteLine(file);
            }
        }
        catch (Exception exception) when (exception is IOException or TimeoutException or UnauthorizedAccessException)
        {
            Trouble?.Invoke(exception.Message);
        }
    }

    /// <summary>Les fichiers passés par les lancements suivants, dans l'ordre ; chacun n'est rendu qu'une fois.</summary>
    public IReadOnlyList<string> TakeHanded()
    {
        var taken = new List<string>();
        while (_handed.TryDequeue(out var file))
        {
            taken.Add(file);
        }
        return taken;
    }

    /// <summary>Reçoit les fichiers des lancements suivants, un lancement à la fois, jusqu'à la fermeture.</summary>
    private async Task ServeAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var server = new NamedPipeServerStream(_pipe, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync(stop).ConfigureAwait(false);
                using var reader = new StreamReader(server, Encoding.UTF8);
                var received = 0;
                while (received < MaxHanded && await reader.ReadLineAsync(stop).ConfigureAwait(false) is { } line)
                {
                    // Un chemin de Windows tient dans 32 767 caractères ; le reste n'en est pas un.
                    if (line.Length is > 0 and <= short.MaxValue)
                    {
                        _handed.Enqueue(line);
                        received++;
                    }
                }
                if (received > 0)
                {
                    _wake.Set();
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ObjectDisposedException)
            {
                Trouble?.Invoke(exception.Message);
            }
        }
    }

    /// <summary>Réclame la place du kyfRev lancé depuis <paramref name="executable"/>.</summary>
    public static SingleInstance Claim(string executable) => new(NameOf(executable));

    /// <summary>Le nom d'un kyfRev lancé depuis <paramref name="executable"/>, le même d'un lancement à l'autre.</summary>
    public static string NameOf(string executable)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executable);
        var path = Path.GetFullPath(executable).ToUpperInvariant();
        return "kyfRev.instance." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)))[..16];
    }

    /// <summary>Aucun autre kyfRev de cette installation ne tournait : c'est celui-ci qui reste ouvert.</summary>
    public bool IsFirst { get; }

    /// <summary>
    /// Réveille le kyfRev déjà ouvert. Celui qu'on vient de lancer est au premier plan : il lui cède ce droit, sans quoi
    /// Windows ne ferait que clignoter sa fenêtre dans la barre des tâches.
    /// </summary>
    public void WakeFirst()
    {
        AllowSetForegroundWindow(AnyProcess);
        _wake.Set();
    }

    /// <summary>À chaque relance, <paramref name="woken"/> est appelé, hors du fil de l'interface.</summary>
    public void Listen(Action woken)
    {
        ArgumentNullException.ThrowIfNull(woken);
        _listening?.Unregister(null);
        _listening = ThreadPool.RegisterWaitForSingleObject(_wake, (_, _) => woken(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    /// <summary>Rend le nom : un kyfRev lancé ensuite sera le premier. À appeler sur le fil qui l'a réclamé.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _listening?.Unregister(null);
        _stop.Cancel();
        _serving?.Wait(TimeSpan.FromSeconds(2));
        _stop.Dispose();
        if (IsFirst)
        {
            _mutex.ReleaseMutex();
        }
        _mutex.Dispose();
        _wake.Dispose();
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(int processId);
}
