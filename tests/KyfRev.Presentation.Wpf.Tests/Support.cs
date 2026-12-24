using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Application.UseCases;
using KyfRev.Conversion;
using KyfRev.DesignSystem;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Domain.Calendar;
using KyfRev.Extensions.Host;
using KyfRev.Infrastructure.Crypto;
using KyfRev.Infrastructure.Vault.Adapters;
using KyfRev.Infrastructure.Vault.Files;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;
using Microsoft.Extensions.Logging.Abstractions;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>Préférences de Windows simulées : modifiables, et leur changement signalé à la demande.</summary>
internal sealed class FakeAppearance : ISystemAppearance
{
    public event EventHandler? Changed;

    public bool PrefersDarkTheme { get; set; }

    public bool HighContrast { get; set; }

    public bool ReducedMotion { get; set; }

    public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
}

/// <summary>Cadre de fenêtre simulé : note chaque demande de barre de titre.</summary>
internal sealed class FakeChrome : IWindowChrome
{
    public List<(nint Handle, bool Dark)> Calls { get; } = [];

    public WindowOverhang Overhang { get; set; }

    public bool UseDarkTitleBar(nint windowHandle, bool dark)
    {
        Calls.Add((windowHandle, dark));
        return true;
    }

    public WindowOverhang MaximizedOverhang(nint windowHandle) => Overhang;

    /// <summary>Ce que répond <see cref="LeaveRoomForHiddenTaskbar"/> : une barre des tâches qui se masque, ou non.</summary>
    public bool HiddenTaskbar { get; set; }

    public List<nint> RoomLeft { get; } = [];

    public bool LeaveRoomForHiddenTaskbar(nint windowHandle, nint calcSizeParameters)
    {
        RoomLeft.Add(calcSizeParameters);
        return HiddenTaskbar;
    }

    public ScreenBounds Visible { get; set; }

    public ScreenBounds VisibleBounds(nint windowHandle) => Visible;

    public ScreenArea Work { get; set; }

    public ScreenArea WorkArea(nint windowHandle) => Work;

    /// <summary>Les fenêtres dont le cadre a été recalculé.</summary>
    public List<nint> Refreshed { get; } = [];

    public void RefreshFrame(nint windowHandle) => Refreshed.Add(windowHandle);
}

/// <summary>Une coquille assemblée comme dans l'application, avec des préférences de Windows simulées.</summary>
internal sealed class TestShell
{
    /// <summary>La coquille, en clair tant que rien ne demande le sombre.</summary>
    /// <param name="dark">« Sombre » est choisi, comme dans les Paramètres : c'est ce thème-là que l'essai regarde.</param>
    /// <param name="darkWindows">Windows est en sombre ; sans autre choix, kyfRev est « comme Windows ».</param>
    public TestShell(bool dark = false, bool darkWindows = false)
    {
        System = new FakeAppearance { PrefersDarkTheme = darkWindows };
        Design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        Appearance = new AppearanceController(Design, System, Chrome);
        if (dark)
        {
            Appearance.Preference = ThemePreference.Dark;
        }
        Gallery = new GalleryPageViewModel(Appearance);
        Shell = new ShellViewModel(CorePages.All(), Appearance, Gallery);
    }

    public FakeAppearance System { get; }

    public FakeChrome Chrome { get; } = new();

    public DesignResources Design { get; }

    public AppearanceController Appearance { get; }

    public GalleryPageViewModel Gallery { get; }

    public ShellViewModel Shell { get; }

    /// <summary>Exécute ce qui attend sur le fil de l'interface.</summary>
    public static void Flush() => Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle, () => { });
}

/// <summary>
/// Un bouton sous la souris, ou enfoncé, sans toucher à la vraie souris : c'est son style qui répond, comme à l'écran, et l'essai
/// lit les couleurs qu'il donne.
/// </summary>
internal static class ButtonStates
{
    private static readonly DependencyPropertyKey MouseOver = (DependencyPropertyKey)typeof(UIElement).GetField("IsMouseOverPropertyKey", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
    private static readonly MethodInfo SetIsPressed = typeof(ButtonBase).GetMethod("SetIsPressed", BindingFlags.Instance | BindingFlags.NonPublic)!;

    public static void Hover(ButtonBase button, bool over = true)
    {
        button.SetValue(MouseOver, over);
        TestShell.Flush();
    }

    public static void Press(ButtonBase button, bool pressed = true)
    {
        SetIsPressed.Invoke(button, [pressed]);
        TestShell.Flush();
    }

    /// <summary>Le contraste de ce texte sur le fond de ce bouton ; sur celui de la page quand le bouton n'a pas de fond.</summary>
    public static double Contrast(ButtonBase button, Brush text)
    {
        var ground = button.Background is SolidColorBrush { Color.A: byte.MaxValue } own ? own : (SolidColorBrush)button.FindResource("Kyf.Brush.Background");
        return Token(text).ContrastWith(Token(ground));
    }

    /// <summary>La couleur d'un pinceau uni, en jeton.</summary>
    public static TokenColor Token(Brush brush) => ((SolidColorBrush)brush).Color is var color ? new TokenColor(color.A, color.R, color.G, color.B) : default;
}

/// <summary>Racine du dépôt : le dossier qui contient la solution.</summary>
internal static class Repository
{
    public static string Root { get; } = Find();

    private static string Find()
    {
        for (var folder = new System.IO.DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (System.IO.File.Exists(System.IO.Path.Combine(folder.FullName, "KyfRev.slnx")))
            {
                return folder.FullName;
            }
        }
        throw new InvalidOperationException("Solution introuvable.");
    }
}

/// <summary>Les préférences de ce poste, en mémoire.</summary>
internal sealed class MemoryMachinePreferences : IMachinePreferencesStore
{
    public MachinePreferences Stored { get; set; } = new();

    public bool Refuses { get; set; }

    public int Saves { get; private set; }

    public MachinePreferences Load() => Stored;

    public bool Save(MachinePreferences preferences)
    {
        Saves++;
        if (Refuses)
        {
            return false;
        }
        Stored = preferences;
        return true;
    }
}

/// <summary>Des voix installées, qui ne disent rien.</summary>
internal sealed class FakeVoices(params string[] voices) : ISpeech
{
    public IReadOnlyList<string> FrenchVoices() => voices;

    public Task<Outcome<Done>> SpeakAsync(string text, string? voice, double rate, CancellationToken cancellation) => new TaskCompletionSource<Outcome<Done>>().Task;

    public void PauseSpeaking()
    {
    }

    public void ResumeSpeaking()
    {
    }
}

/// <summary>La carte des extensions, sur une bibliothèque qui n'existe pas encore.</summary>
internal static class FakeExtensions
{
    public static ExtensionSettingsViewModel Settings() =>
        new(new ExtensionLibrary(Path.Combine(Path.GetTempPath(), "kyfrev-essai-" + Guid.NewGuid().ToString("N")), TimeProvider.System), new FakePicker());
}

/// <summary>Sélecteur de dossiers simulé : rend les réponses prévues, note les titres.</summary>
internal sealed class FakePicker : IFolderPicker
{
    public Queue<string?> Answers { get; } = new();

    public List<string> Titles { get; } = [];

    public string? Pick(string title)
    {
        Titles.Add(title);
        return Answers.Dequeue();
    }
}

/// <summary>Emplacements simulés : un coffre prévu (selon le mode) et la mémoire du dernier ouvert.</summary>
internal sealed class FakeLocations(AppMode mode, string? planned) : IVaultLocations
{
    public AppMode Mode => mode;

    public List<string> Remembered { get; } = [];

    /// <summary>Le dossier que Windows détourne, comme pour kyfRev venu du Microsoft Store ; rien : aucun.</summary>
    public string? Diverted { get; set; }

    public bool IsDiverted(string folder) => Diverted is { } diverted && (folder + Path.DirectorySeparatorChar).StartsWith(diverted + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    public string? VaultToOpen() => mode == AppMode.Portable ? planned : Remembered.LastOrDefault() ?? planned;

    public string? VaultToCreate() =>
        planned is not null && !Directory.Exists(Path.Combine(planned, ".suivi")) && !File.Exists(Path.Combine(planned, "kyfrev-chiffre.json")) ? planned : null;

    public bool Remember(string root)
    {
        Remembered.Add(root);
        return true;
    }
}

/// <summary>
/// Les cas d'usage sur un dossier d'essai jetable, avec une horloge au choix ; le coffre prévu y est « Prévu/Coffre ». Les
/// coffres s'y ouvrent comme sur le poste, en clair ou chiffrés ; les clés retenues vont dans « Poste ».
/// </summary>
internal sealed class TestVaults : IDisposable
{
    /// <summary>Le mot de passe des coffres chiffrés des essais.</summary>
    public const string Password = "un mot de passe d'essai";

    /// <summary>Un en-tête, sa clé et sa clé de récupération pour tous les coffres chiffrés : dériver un vrai réglage prend une fraction de seconde.</summary>
    private static readonly Lazy<(VaultHeader Header, byte[] Key, string Recovery)> Shared =
        new(() => VaultHeader.Create("v_01M6A2PRES3NTAT10NWPF0TE5T", Password, PasswordKeys.NewPbkdf2()));

    private readonly IVaultConversion _conversion;
    private readonly IWindowsHello? _hello;

    public TestVaults(AppMode mode, TimeProvider? time = null, IVaultConversion? conversion = null, IWindowsHello? hello = null)
    {
        _hello = hello;
        _conversion = conversion ?? new VaultConversions(PasswordKeys.NewPbkdf2());
        Time = time ?? TimeProvider.System;
        Root = Path.Combine(Home, "kyfrev-presentation", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        Planned = Path.Combine(Root, "Prévu", "Coffre");
        Locations = new FakeLocations(mode, mode == AppMode.Development ? null : Planned);
        App = NewApplication(Locations, Time, LocalData, _conversion, _hello);
    }

    /// <summary>
    /// Où vont les dossiers d'essai : le dossier temporaire ; le dossier public de Windows quand on garde des captures
    /// (<c>KYFREV_CAPTURES</c>), car les Paramètres montrent le chemin du coffre, et celui du profil dirait de qui est le poste.
    /// </summary>
    private static string Home =>
        Environment.GetEnvironmentVariable("KYFREV_CAPTURES") is { Length: > 0 } && Environment.GetEnvironmentVariable("PUBLIC") is { Length: > 0 } shared ? shared : Path.GetTempPath();

    /// <summary>La clé de récupération des coffres chiffrés des essais.</summary>
    public static string RecoveryKey => Shared.Value.Recovery;

    /// <summary>Les données du poste : les clés retenues.</summary>
    public string LocalData => Path.Combine(Root, "Poste");

    public string Root { get; }

    public string Planned { get; }

    public FakeLocations Locations { get; }

    public FakePicker Picker { get; } = new();

    public KyfRevApplication App { get; private set; }

    public TimeProvider Time { get; }

    public WelcomePageViewModel Welcome(Action<AppState> opened) => new(App.Vaults, Picker, App.Vaults.State(), opened);

    public string PathOf(string name) => Path.Combine(Root, name);

    public string Folder(string name) => Directory.CreateDirectory(PathOf(name)).FullName;

    /// <summary>Un coffre créé puis refermé, prêt à être ouvert.</summary>
    public string CreateVault(string name)
    {
        var root = PathOf(name);
        using (var other = NewApplication(new FakeLocations(AppMode.Development, null), Time, LocalData, _conversion, _hello))
        {
            Assert.AreEqual(root, other.Vaults.Create(root).Vault);
        }
        return root;
    }

    /// <summary>Un coffre chiffré vide, que sa session a créé puis refermé ; il s'ouvre avec <see cref="Password"/>.</summary>
    public string CreateEncryptedVault(string root)
    {
        Directory.CreateDirectory(root);
        var now = new Moment(DateOnly.FromDateTime(Time.GetUtcNow().UtcDateTime), Time.GetUtcNow());
        using var storage = EncryptedStorage.Create(root, Shared.Value.Header, Shared.Value.Key, DiskStorage.Instance);
        using var vault = new VaultStore(storage: storage).Initialize(root, now);
        return root;
    }

    /// <summary>Le démarrage suivant : le coffre ouvert est fermé ; les mêmes emplacements sont repris.</summary>
    public KyfRevApplication Restart()
    {
        App.Dispose();
        App = NewApplication(Locations, Time, LocalData, _conversion, _hello);
        return App;
    }

    public void Dispose()
    {
        App.Dispose();
        Directory.Delete(Root, recursive: true);
    }

    /// <summary>L'application assemblée comme sur le poste : les coffres en clair et chiffrés, et leurs clés.</summary>
    private static KyfRevApplication NewApplication(IVaultLocations locations, TimeProvider time, string localData, IVaultConversion conversion, IWindowsHello? hello)
    {
        var vaults = new EncryptedVaults(
            new VaultStore(),
            storage => new VaultStore(storage: storage, ownsStorage: true),
            new RememberedKeys(localData, DiskStorage.Instance),
            DiskStorage.Instance,
            hello);
        return new(vaults, new BackupFiles(), locations, time, NullLoggerFactory.Instance, "1.0.0-essai", vaults, conversion);
    }
}

/// <summary>Horloge simulée, en temps universel : l'instant avance à la demande.</summary>
internal sealed class FakeTime(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public override DateTimeOffset GetUtcNow() => Now;

    /// <summary>Le même instant, <paramref name="days"/> jours plus tard.</summary>
    public void AdvanceDays(int days) => Now = Now.AddDays(days);
}

/// <summary>
/// Horloge qui n'avance qu'à la demande, minuteries comprises : un délai de cinq secondes passe sans les attendre. Ses minuteries
/// partent sur le fil qui avance l'horloge, dans l'ordre de leurs échéances ; les suites des tâches qu'elles finissent reviennent
/// au fil de l'interface, qu'il faut ensuite faire tourner.
/// </summary>
internal sealed class ManualTime(DateTimeOffset now) : TimeProvider
{
    private readonly List<Timer> _timers = [];

    public DateTimeOffset Now { get; private set; } = now;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public override DateTimeOffset GetUtcNow() => Now;

    public override long GetTimestamp() => Now.UtcTicks;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <summary>Les minuteries qui attendent encore leur échéance.</summary>
    public int Waiting => _timers.Count(timer => timer.Due is not null);

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new Timer(this, callback, state);
        timer.Change(dueTime, period);
        _timers.Add(timer);
        return timer;
    }

    /// <summary>
    /// Attend <paramref name="done"/>, qui dépend du disque : le vrai temps passe, et cette horloge avec lui, cinq fois plus vite.
    /// </summary>
    public void Until(Func<bool> done)
    {
        var clock = global::System.Diagnostics.Stopwatch.StartNew();
        var passed = TimeSpan.Zero;
        UiThread.Until(() =>
        {
            var now = clock.Elapsed * 5;
            Advance(now - passed);
            passed = now;
            TestShell.Flush();
            return done();
        }, TimeSpan.FromSeconds(30));
    }

    /// <summary>Une tâche qui finit quand l'horloge aura avancé de <paramref name="due"/> : rien n'attend pour de vrai.</summary>
    public Task After(TimeSpan due)
    {
        var reached = new TaskCompletionSource();
        ITimer? timer = null;
        timer = CreateTimer(
            _ =>
            {
                timer?.Dispose();
                reached.TrySetResult();
            },
            null,
            due,
            Timeout.InfiniteTimeSpan);
        return reached.Task;
    }

    /// <summary>Avance l'horloge de <paramref name="by"/> : chaque minuterie échue part, à son heure.</summary>
    public void Advance(TimeSpan by)
    {
        var end = Now + by;
        while (_timers.Where(timer => timer.Due is { } due && due <= end).OrderBy(timer => timer.Due).FirstOrDefault() is { } next)
        {
            Now = next.Due!.Value > Now ? next.Due.Value : Now;
            next.Fire();
        }
        Now = end;
    }

    private sealed class Timer(ManualTime clock, TimerCallback callback, object? state) : ITimer
    {
        private TimeSpan _period = Timeout.InfiniteTimeSpan;

        public DateTimeOffset? Due { get; private set; }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            Due = dueTime == Timeout.InfiniteTimeSpan ? null : clock.Now + dueTime;
            _period = period;
            return true;
        }

        public void Fire()
        {
            Due = _period == Timeout.InfiniteTimeSpan || _period == TimeSpan.Zero ? null : Due + _period;
            callback(state);
        }

        public void Dispose()
        {
            Due = null;
            clock._timers.Remove(this);
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}

/// <summary>Ouverture simulée des lignes du tableau de bord : note ce qui est ouvert.</summary>
internal sealed class FakeOpener : IReviewOpener
{
    public List<object> Opened { get; } = [];

    public void Open(DueItem item, bool activeRecall) => Opened.Add((item, activeRecall));

    public void OpenSheet(string sheetId) => Opened.Add(sheetId);

    public void OpenPassageInSheet(string sheetId, string passageId) => Opened.Add((sheetId, passageId));

    public void ReviseSheet(string sheetId) => Opened.Add(("réviser", sheetId));

    public void WriteSheet(string sheetId) => Opened.Add(("écrire", sheetId));

    public void OpenReminder(PendingReminder reminder) => Opened.Add(reminder);

    public void OpenWorkload(DashboardFilter filter, DateOnly? day = null) => Opened.Add(day is { } chosen ? ("charge", filter, chosen) : ("charge", filter));

    public void OpenHealth() => Opened.Add("santé");

    /// <summary>Éléments restants de la séance à reprendre, simulés.</summary>
    public int? Resumable { get; set; }

    public void StartSession(IReadOnlyList<DueItem> items, bool activeRecall) => Opened.Add(("séance", items, activeRecall));

    public int? ResumableItems() => Resumable;

    public void ResumeSession() => Opened.Add("reprise");
}

/// <summary>Attente d'une condition qu'une tâche de fond rendra vraie, sans délai fixe.</summary>
internal static class Waiting
{
    public static async Task UntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            Assert.IsLessThan(deadline, DateTime.UtcNow, "délai dépassé");
            await Task.Yield();
        }
    }
}

/// <summary>Une longue opération qui tient le coffre, comme un gros import, jusqu'à <see cref="Release"/> ; et au plus dix secondes.</summary>
internal sealed class VaultHold : IDisposable
{
    private readonly ManualResetEventSlim _release = new();
    private readonly Task _holding;

    public VaultHold(KyfRev.Application.UseCases.KyfRevApplication app)
    {
        using var started = new ManualResetEventSlim();
        _holding = Task.Run(() => app.Host.Use(_ =>
        {
            started.Set();
            _release.Wait(TimeSpan.FromSeconds(10));
        }));
        Assert.IsTrue(started.Wait(TimeSpan.FromSeconds(10)));
    }

    public void Release() => _release.Set();

    public void Dispose()
    {
        Release();
        Assert.IsTrue(_holding.Wait(TimeSpan.FromSeconds(20)));
        _release.Dispose();
    }
}

/// <summary>
/// Fait tourner le fil de l'interface d'un essai STA jusqu'à ce qu'une condition soit vraie : les
/// suites des tâches de fond y reviennent, comme dans l'application.
/// </summary>
internal sealed class UiThread : IDisposable
{
    private readonly SynchronizationContext? _previous = SynchronizationContext.Current;

    public UiThread()
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
    }

    public static void Until(Func<bool> condition) => Until(condition, TimeSpan.FromSeconds(10));

    public static void Until(Func<bool> condition, TimeSpan patience)
    {
        var deadline = DateTime.UtcNow + patience;
        while (!condition())
        {
            Assert.IsLessThan(deadline, DateTime.UtcNow, "délai dépassé");
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, () => frame.Continue = false);
            Dispatcher.PushFrame(frame);
        }
    }

    /// <summary>
    /// Comme <see cref="Until(Func{bool}, TimeSpan)"/>, pour un état bref : un glissement qui part, un fondu en cours. La condition
    /// est relue après chaque opération du fil, et l'essai reprend la main aussitôt, avant l'image suivante. <c>Until</c>, lui, ne
    /// relit qu'une fois le fil libre : sur une machine lente, les images passent devant, et l'animation est déjà finie.
    /// </summary>
    /// <param name="condition">Ne fait que lire : elle ne doit pas faire tourner le fil.</param>
    /// <param name="patience">Dix secondes si rien n'est dit.</param>
    public static void AsSoonAs(Func<bool> condition, TimeSpan? patience = null)
    {
        if (condition())
        {
            return;
        }
        var met = false;
        var frame = new DispatcherFrame();
        void Look(object? sender, DispatcherHookEventArgs e)
        {
            if (frame.Continue && condition())
            {
                met = true;
                frame.Continue = false;
            }
        }
        var limit = new DispatcherTimer(patience ?? TimeSpan.FromSeconds(10), DispatcherPriority.Send, (_, _) => frame.Continue = false, Dispatcher.CurrentDispatcher);
        Dispatcher.CurrentDispatcher.Hooks.OperationCompleted += Look;
        try
        {
            Dispatcher.PushFrame(frame);
        }
        finally
        {
            Dispatcher.CurrentDispatcher.Hooks.OperationCompleted -= Look;
            limit.Stop();
        }
        Assert.IsTrue(met, "délai dépassé");
    }

    public void Dispose() => SynchronizationContext.SetSynchronizationContext(_previous);
}

/// <summary>
/// Un essai sur son propre fil STA, comme celui de MSTest, dont le nom le remplace ici ; mais, à la fin, le fil ferme son
/// dispatcher. Sinon, c'est à la fin du fil que Windows défait le service de saisie (TSF), s'il y a servi : il rappelle alors
/// le TextStore de WPF, en .NET, sur un fil que .NET a déjà quitté, et tout le processus plante. Fermer le dispatcher ne suffit
/// pas toujours : <see cref="TextInput"/> dit pourquoi, et rend ce qui reste.
/// </summary>
internal sealed class STATestMethodAttribute([CallerFilePath] string callerFilePath = "", [CallerLineNumber] int callerLineNumber = -1)
    : TestMethodAttribute(callerFilePath, callerLineNumber)
{
    public string CallerFilePath { get; } = callerFilePath;

    public int CallerLineNumber { get; } = callerLineNumber;

    public override Task<TestResult[]> ExecuteAsync(ITestMethod testMethod)
    {
        var outcome = new TaskCompletionSource<Task<TestResult[]>>();
        var thread = new Thread(() =>
        {
            var running = base.ExecuteAsync(testMethod);
            ((IAsyncResult)running).AsyncWaitHandle.WaitOne();
            Dispatcher.CurrentDispatcher.InvokeShutdown();
            TextInput.Release();
            outcome.SetResult(running);
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return outcome.Task.Unwrap();
    }
}

/// <summary>
/// Le service de saisie (TSF) du fil. À l'arrêt du dispatcher, WPF ne le désactive que si plus aucun champ n'y est inscrit. Or un
/// champ ramassé par le ramasse-miettes ne se désinscrit que par un message au dispatcher : arrivé trop tard pour être traité, ce
/// message est abandonné, et le service reste actif. Si la fenêtre de l'essai a eu le focus, Windows prévient alors ce champ à la
/// mort du fil, et le processus s'arrête.
/// </summary>
internal static class TextInput
{
    /// <summary>Rend les activations que WPF a laissées sur ce fil, tant qu'il est encore un fil .NET.</summary>
    /// <returns>Leur nombre : zéro quand WPF a tout rendu.</returns>
    public static int Release()
    {
        var released = 0;
        if (TF_GetThreadMgr(out var manager) >= 0 && manager is not null)
        {
            while (manager.Deactivate() == 0)
            {
                released++;
            }
        }
        return released;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("msctf.dll")]
    private static extern int TF_GetThreadMgr(out IThreadManager? manager);

    /// <summary>ITfThreadMgr, réduite à ses deux premières méthodes.</summary>
    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("aa80e801-2021-11d2-93e0-0060b067b86e")]
    private interface IThreadManager
    {
        [PreserveSig]
        int Activate(out int client);

        [PreserveSig]
        int Deactivate();
    }
}

/// <summary>
/// Un essai qui emploie le vrai moteur web : toujours sur le même fil, qui dure autant que le processus. Le moteur et son
/// environnement n'ont ainsi à démarrer qu'une fois, comme dans l'application.
/// </summary>
internal sealed class EngineTestAttribute([CallerFilePath] string callerFilePath = "", [CallerLineNumber] int callerLineNumber = -1)
    : TestMethodAttribute(callerFilePath, callerLineNumber)
{
    private static readonly Dispatcher Engine = Start();

    public string CallerFilePath { get; } = callerFilePath;

    public int CallerLineNumber { get; } = callerLineNumber;

    public override Task<TestResult[]> ExecuteAsync(ITestMethod testMethod) =>
        Engine.InvokeAsync(() => base.ExecuteAsync(testMethod)).Task.Unwrap();

    private static Dispatcher Start()
    {
        var started = new TaskCompletionSource<Dispatcher>();
        var thread = new Thread(() =>
        {
            started.SetResult(Dispatcher.CurrentDispatcher);
            Dispatcher.Run();
        })
        {
            IsBackground = true,
            Name = "Moteur web",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return started.Task.GetAwaiter().GetResult();
    }
}

/// <summary>Une page du moteur web qui ne répond plus à rien, comme prise dans un calcul sans fin ; celui-ci a une fin.</summary>
internal static class FrozenPage
{
    /// <summary>
    /// Occupe la page pour ce temps, et pas davantage. Au retour, elle est déjà prise : elle le dit juste avant de s'y mettre, par
    /// un message que l'application connaît et qui ne change rien.
    /// </summary>
    /// <returns>La fin de la boucle : d'ici là, rien de ce qui est demandé à la page ne reçoit de réponse.</returns>
    public static Task<string> Freeze(Microsoft.Web.WebView2.Wpf.WebView2 view, TimeSpan duration)
    {
        var busy = false;
        void OnMessage(object? sender, Microsoft.Web.WebView2.Core.CoreWebView2WebMessageReceivedEventArgs e) => busy |= e.WebMessageAsJson.Contains("\"pages\"", StringComparison.Ordinal);
        view.CoreWebView2.WebMessageReceived += OnMessage;
        var loop = view.ExecuteScriptAsync($$"""
            (() => {
              chrome.webview.postMessage({ kind: "pages", count: 0, current: 0 });
              const fin = Date.now() + {{(int)duration.TotalMilliseconds}};
              while (Date.now() < fin) { }
              return 1;
            })()
            """);
        UiThread.Until(() => busy);
        view.CoreWebView2.WebMessageReceived -= OnMessage;
        Assert.IsFalse(loop.IsCompleted, "la page est prise");
        return loop;
    }
}

/// <summary>L'environnement de l'écriture dans les essais : un seul dossier WebView2 par machine de test.</summary>
internal static class FakeEnvironment
{
    public static string WebData { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kyfrev-essais-webview2");

    /// <summary>Le dossier du moteur des extensions, qui a le sien.</summary>
    public static string ExtensionData { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kyfrev-essais-webview2-extensions");

    /// <summary>Ouvrir sur le code : sans le moteur web, pour les essais qui n'en ont pas besoin.</summary>
    public static EditorEnvironment Markdown() => new(new FakeSpelling(), WebData, StartsInMarkdown: true);
}

/// <summary>Correcteur simulé : « ékole » est la seule faute qu'il connaisse.</summary>
internal sealed class FakeSpelling : ISpelling
{
    private const string Wrong = "ékole";

    public List<string> Added { get; } = [];

    public bool AddsUntilClosing { get; set; }

    public IReadOnlyList<SpellingMistake> Check(string text)
    {
        var found = new List<SpellingMistake>();
        for (var at = text.IndexOf(Wrong, StringComparison.Ordinal); at >= 0 && !Added.Contains(Wrong); at = text.IndexOf(Wrong, at + 1, StringComparison.Ordinal))
        {
            found.Add(new SpellingMistake(at, Wrong.Length));
        }
        return found;
    }

    public SpellingCorrection? Correct(string word)
    {
        var at = word.IndexOf(Wrong, StringComparison.Ordinal);
        return at < 0 || Added.Contains(Wrong) ? null : new SpellingCorrection(at, Wrong.Length, ["école", "écoles"]);
    }

    public bool Add(string word)
    {
        Added.Add(word);
        return true;
    }
}

/// <summary>Séance gardée en mémoire ; peut refuser d'être écrite.</summary>
internal sealed class MemorySessions : IStudySessionStore
{
    public StudySession? Kept { get; set; }

    public int Saves { get; private set; }

    public bool Forgotten { get; private set; }

    public StudySession? Load() => Kept;

    public bool Save(StudySession session)
    {
        Saves++;
        Kept = session;
        Forgotten = false;
        return true;
    }

    public bool Forget()
    {
        Kept = null;
        Forgotten = true;
        return true;
    }
}
