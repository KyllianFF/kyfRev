using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.DesignSystem.Controls;
using KyfRev.Infrastructure.Windows;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// L'arrêt de Windows pendant une conversion du coffre : coupée, elle laisserait son dossier temporaire, en clair après un
/// déchiffrement. Un arrêt ordinaire est retenu, avec une raison qui dit ce qui tourne ; la fin de la conversion la retire, et
/// kyfRev reste sur le résultat. Windows passe outre : la fin de la session arrête la conversion, qui efface son dossier avant
/// que Windows ne termine kyfRev. Les messages arrivent à la vraie fenêtre depuis un autre fil, comme ceux de Windows.
/// </summary>
public sealed partial class SessionEndTests
{
    private const string Encrypting = "Le coffre est en cours de chiffrement.";
    private const string Decrypting = "Le coffre est en cours de déchiffrement.";
    private const string Renewing = "Les clés du coffre sont en cours de renouvellement.";
    private const string NewVaultPassword = "le mot de passe du coffre chiffré";

    /// <summary>Une dérivation prend de l'ordre d'une seconde, davantage sur un poste chargé.</summary>
    private static readonly TimeSpan Slow = TimeSpan.FromSeconds(30);

    private static readonly string[] EncryptingThenRemoved = ["posée : " + Encrypting, "retirée"];
    private static readonly string[] DecryptingThenRemoved = ["posée : " + Decrypting, "retirée"];
    private static readonly string[] StopRequestedThenErased = ["fin de la session, arrêt de la conversion demandé", "fin de la session, conversion arrêtée, son dossier temporaire effacé"];

    [TestMethod]
    public void Each_conversion_gives_windows_a_reason_that_says_what_runs()
    {
        Assert.AreEqual(Encrypting, ClosingText.SessionConverting(ConversionDirection.Encrypt));
        Assert.AreEqual(Decrypting, ClosingText.SessionConverting(ConversionDirection.Decrypt));
        Assert.AreEqual(Renewing, ClosingText.SessionConverting(ConversionDirection.Renew));
        foreach (var direction in Enum.GetValues<ConversionDirection>())
        {
            Assert.IsLessThanOrEqualTo(ShutdownBlock.Longest, ClosingText.SessionConverting(direction).Length, "Windows refuse une raison plus longue");
        }
    }

    [STATestMethod]
    public void An_encryption_holds_windows_back_and_its_end_lets_go_while_kyfRev_stays_on_the_result()
    {
        using var scene = new ConversionScene(encrypted: false);
        var converting = scene.StartEncryption();
        scene.Window.WindowState = WindowState.Minimized;

        Assert.AreEqual(0, scene.Send(QueryEndSession, 0, 0));

        Assert.AreSame(scene.Page, scene.Shell.Conversion, "la coquille suit la conversion qui tourne");
        Assert.AreEqual(Encrypting, scene.Reason, "l'écran de Windows dit ce qui tourne");
        Assert.AreEqual(WindowState.Normal, scene.Window.WindowState, "la fenêtre réduite revient");
        Assert.AreSame(scene.Page, scene.Shell.Current.Page, "rien ne quitte la page de la conversion");
        Assert.IsFalse(scene.Window.Session.IsEnding);
        Assert.IsFalse(scene.Window.Session.WasRefused, "aucune fermeture n'attend");
        CollectionAssert.Contains(scene.Notes, "une conversion tourne, Windows est retenu");
        CollectionAssert.Contains(scene.Notes, "question 0x00000000, refusée");

        // Windows redemande : refusé tout de suite. Le tour fini sans que la session se termine : la raison reste.
        var watch = Stopwatch.StartNew();
        Assert.AreEqual(0, scene.Send(QueryEndSession, 0, 0));
        Assert.IsLessThan(TimeSpan.FromSeconds(1), watch.Elapsed);
        scene.Send(EndSession, 0, 0);
        Assert.AreEqual(Encrypting, scene.Reason);
        Assert.IsTrue(scene.Page.IsConverting, "la conversion continue");
        Assert.IsFalse(scene.Conversion.Stopped);

        // La conversion finit : la raison part, et kyfRev reste ouvert sur le résultat ; l'arrêt est à relancer.
        scene.Conversion.Release();
        Finish(converting);
        Assert.AreEqual(ConversionStage.Done, scene.Page.Stage, scene.Page.Result);
        Assert.IsNull(scene.Reason);
        CollectionAssert.AreEqual(EncryptingThenRemoved, scene.Block.Calls);
        CollectionAssert.Contains(scene.Notes, "conversion finie, Windows n'est plus retenu");
        Assert.IsTrue(scene.Window.IsVisible);
        Assert.IsFalse(scene.Closed);
        Assert.IsEmpty(scene.Ends);
        Assert.IsTrue(scene.Window.Session.MayInstallUpdateOnExit);

        // L'arrêt relancé, plus rien ne tourne : Windows peut terminer la session.
        Assert.AreEqual(1, scene.Send(QueryEndSession, 0, 0));
        CollectionAssert.AreEqual(EncryptingThenRemoved, scene.Block.Calls, "aucune nouvelle raison");
    }

    [STATestMethod]
    public void When_wpf_asks_through_its_hidden_window_during_a_conversion_windows_is_held_the_same_way()
    {
        using var scene = new ConversionScene(encrypted: false);
        var converting = scene.StartEncryption();
        scene.Window.WindowState = WindowState.Minimized;

        Assert.IsFalse(scene.Window.SessionMayEnd(), "WPF ne lance pas sa propre fermeture, qui passerait outre la garde de la croix");

        Assert.AreEqual(Encrypting, scene.Reason);
        Assert.AreEqual(WindowState.Normal, scene.Window.WindowState);
        Assert.IsFalse(scene.Window.Session.AppClosing);
        Assert.AreEqual(0, scene.Send(QueryEndSession, 0, 0), "puis la fenêtre titrée refuse aussi");
        scene.Conversion.Release();
        Finish(converting);
        Assert.IsNull(scene.Reason);
    }

    [STATestMethod]
    public void A_decryption_names_itself_and_the_end_of_the_session_stops_it_and_erases_its_folder_in_clear()
    {
        using var scene = new ConversionScene(encrypted: true);
        var converting = scene.StartDecryption();
        scene.Window.WindowState = WindowState.Minimized;

        // « … quand même », ou Windows qui clique de lui-même : un tour critique, une seconde pour répondre.
        var watch = Stopwatch.StartNew();
        Assert.AreEqual(0, scene.Send(QueryEndSession, 0, (nint)Critical));
        Assert.IsLessThan(TimeSpan.FromSeconds(1), watch.Elapsed);
        Assert.AreEqual(Decrypting, scene.Reason, "la raison donne à kyfRev le long délai de Windows");
        Assert.AreEqual(WindowState.Minimized, scene.Window.WindowState, "Windows passe outre : rien ne revient à l'écran");
        Assert.IsFalse(scene.Window.SessionMayEnd(), "WPF ne ferme pas la fenêtre en pleine conversion");
        Assert.IsTrue(Directory.Exists(scene.Conversion.Temporary), "la copie en clair s'écrit encore");

        string? whileTidying = null;
        scene.Window.SessionEnded = saved =>
        {
            scene.Ends.Add(saved);
            whileTidying = scene.Reason;
        };
        scene.Send(EndSession, 1, 0);

        Assert.IsTrue(scene.Conversion.Stopped, "arrêtée entre deux fichiers");
        Assert.IsFalse(Directory.Exists(scene.Conversion.Temporary), "son dossier en clair est effacé avant que Windows ne termine kyfRev");
        Assert.IsFalse(Directory.Exists(scene.Conversion.Destination), "rien n'a été écrit à sa place");
        CollectionAssert.AreEqual(Saved, scene.Ends, "puis le rangement habituel");
        Assert.AreEqual(Decrypting, whileTidying);
        Assert.IsNull(scene.Reason);
        CollectionAssert.IsSubsetOf(StopRequestedThenErased, scene.Notes);
        Assert.IsLessThan(scene.Notes.IndexOf(StopRequestedThenErased[1]), scene.Notes.IndexOf(StopRequestedThenErased[0]), "noté avant l'attente");
        Assert.IsTrue(scene.Window.Session.HasEnded);

        // Si Windows laissait kyfRev en vie un instant, la page dirait pourquoi rien n'a été écrit, sans rien reposer.
        Finish(converting);
        Assert.AreEqual(ConversionStage.Failed, scene.Page.Stage);
        Assert.AreEqual(StoppableConversion.StoppedMessage, scene.Page.Result);
        CollectionAssert.AreEqual(DecryptingThenRemoved, scene.Block.Calls);
        CollectionAssert.DoesNotContain(scene.Notes, "conversion finie, Windows n'est plus retenu");
    }

    [STATestMethod]
    public void The_note_of_the_folder_is_written_on_the_thread_of_the_conversion_while_the_window_waits_for_it()
    {
        using var scene = new ConversionScene(encrypted: true, noted: true);
        var converting = scene.StartDecryption();
        var temporary = scene.Conversion.Temporary!;
        Assert.IsTrue(scene.Machine.Current.ConversionLeftovers.Contains(temporary), "noté dès sa création, avant tout fichier en clair");
        Assert.AreEqual(0, scene.Send(QueryEndSession, 0, 0));

        // La fenêtre attend la conversion sur le fil de l'interface : oublier la note ne doit rien lui demander.
        var watch = Stopwatch.StartNew();
        scene.Send(EndSession, 1, 0);

        Assert.IsLessThan(scene.Window.ConversionPatience, watch.Elapsed, "aucun interblocage");
        CollectionAssert.IsSubsetOf(StopRequestedThenErased, scene.Notes);
        Assert.IsFalse(Directory.Exists(temporary));
        Assert.IsEmpty(scene.Machine.Current.ConversionLeftovers.Items, "effacé : oublié");
        Finish(converting);
        Assert.AreEqual(ConversionStage.Failed, scene.Page.Stage);
    }

    [STATestMethod]
    public void A_conversion_already_giving_its_folder_its_name_finishes_and_the_journal_says_so()
    {
        using var scene = new ConversionScene(encrypted: false, OnStop.Finishes);
        var converting = scene.StartEncryption();
        Assert.AreEqual(0, scene.Send(QueryEndSession, 0, 0));

        scene.Send(EndSession, 1, 0);

        Assert.IsTrue(Directory.Exists(scene.Conversion.Destination), "le renommage n'est jamais coupé");
        CollectionAssert.Contains(scene.Notes, "fin de la session, la conversion avait fini");
        Assert.IsNull(scene.Reason);
        Finish(converting);
        Assert.AreEqual(ConversionStage.Done, scene.Page.Stage, scene.Page.Result);
    }

    [STATestMethod]
    public void A_conversion_that_does_not_stop_in_time_is_left_to_windows_and_the_journal_says_so()
    {
        using var scene = new ConversionScene(encrypted: false, OnStop.Ignores, patience: TimeSpan.FromMilliseconds(200));
        var converting = scene.StartEncryption();
        Assert.AreEqual(0, scene.Send(QueryEndSession, 0, 0));

        var watch = Stopwatch.StartNew();
        scene.Send(EndSession, 1, 0);

        Assert.IsGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(200), watch.Elapsed, "kyfRev l'a attendue");
        CollectionAssert.Contains(scene.Notes, "fin de la session, la conversion n'a pas fini à temps : son dossier temporaire reste");
        Assert.IsTrue(Directory.Exists(scene.Conversion.Temporary), "comme après une coupure de courant");
        CollectionAssert.AreEqual(Saved, scene.Ends, "le rangement se fait quand même");
        Assert.IsNull(scene.Reason);
        scene.Conversion.Release();
        Finish(converting);
    }

    [STATestMethod]
    public void A_stopped_conversion_that_cannot_erase_its_folder_says_so_in_the_journal()
    {
        using var scene = new ConversionScene(encrypted: true, OnStop.LeavesFolder);
        var converting = scene.StartDecryption();
        Assert.AreEqual(0, scene.Send(QueryEndSession, 0, 0));

        scene.Send(EndSession, 1, 0);

        CollectionAssert.Contains(scene.Notes, "fin de la session, conversion arrêtée, mais son dossier temporaire n'a pas pu être effacé");
        Assert.IsTrue(Directory.Exists(scene.Conversion.Temporary));
        CollectionAssert.AreEqual(Saved, scene.Ends);
        Finish(converting);
        Assert.AreEqual(ConversionStage.Failed, scene.Page.Stage);
    }

    [STATestMethod]
    public void A_conversion_that_breaks_while_stopping_is_told_apart_from_one_that_is_late()
    {
        using var scene = new ConversionScene(encrypted: false, OnStop.Throws);
        var converting = scene.StartEncryption();
        Assert.AreEqual(0, scene.Send(QueryEndSession, 0, 0));

        scene.Send(EndSession, 1, 0);

        CollectionAssert.Contains(scene.Notes, "fin de la session, la conversion s'est arrêtée sur une erreur imprévue : son dossier temporaire peut rester");
        CollectionAssert.AreEqual(Saved, scene.Ends, "le rangement se fait quand même");
        UiThread.Until(() => converting.IsCompleted, Slow);
        Assert.IsTrue(converting.IsFaulted, "l'erreur remonte, comme avant");
    }

    [STATestMethod]
    public void A_conversion_that_would_start_once_the_session_has_ended_writes_nothing()
    {
        using var scene = new ConversionScene(encrypted: false);

        // Windows termine la session pendant que la conversion se prépare : rien ne tourne encore, et rien n'attend.
        Assert.AreEqual(1, scene.Send(QueryEndSession, 0, (nint)Critical));
        scene.Send(EndSession, 1, 0);
        Finish(scene.Page.PrepareCommand.ExecuteAsync(new NewPassword(NewVaultPassword, NewVaultPassword)));
        scene.Page.IsKeyStored = true;
        Finish(scene.Page.EncryptCommand.ExecuteAsync(null));

        Assert.IsTrue(scene.Conversion.StoppedBeforeStarting, "elle part déjà arrêtée : la vraie n'écrit alors rien");
        Assert.AreEqual(ConversionStage.Failed, scene.Page.Stage);
        Assert.IsFalse(Directory.Exists(scene.Conversion.Temporary));
        Assert.IsFalse(Directory.Exists(scene.Conversion.Destination));
    }

    [STATestMethod]
    public void The_shell_keeps_no_finished_conversion_page_alive_nor_the_secrets_it_holds()
    {
        using var ui = new UiThread();
        using var vaults = new TestVaults(AppMode.Development);
        var shell = new TestShell().Shell;

        var shown = ShowThenLeave(shell, vaults);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.IsFalse(shown.TryGetTarget(out _), "la page quittée part");
        Assert.IsNull(shell.Conversion);
    }

    [STATestMethod]
    public void A_conversion_covered_by_a_file_from_elsewhere_still_keeps_kyfRev_open_and_holds_windows_back()
    {
        using var scene = new ConversionScene(encrypted: false);
        var converting = scene.StartEncryption();
        var back = scene.Shell.ShowOutside(new NavigationItem("fichier", "Un fichier pris d'ailleurs", Icons.Document, int.MaxValue, new object()));
        Assert.AreNotSame(scene.Page, scene.Shell.Current.Page);

        scene.Window.Close();
        TestShell.Flush();
        Assert.IsFalse(scene.Closed, "la croix ne coupe pas la conversion");
        Assert.AreEqual(0, scene.Send(QueryEndSession, 0, 0), "ni l'arrêt de Windows");
        Assert.AreEqual(Encrypting, scene.Reason);

        back!();
        scene.Conversion.Release();
        Finish(converting);
        Assert.IsNull(scene.Reason);
    }

    [TestMethod]
    public void Without_a_conversion_running_the_end_of_the_session_has_nothing_to_stop()
    {
        using var vaults = new TestVaults(AppMode.Development);
        var app = vaults.App;
        var page = new ConversionPageViewModel(app.Vaults, app.Encryption, ConversionDirection.Encrypt, vaults.PathOf("Coffre"), _ => Task.FromResult(true), _ => { }, () => { }, vaults.Picker, _ => { });

        Assert.AreEqual(SessionEndStop.NothingRunning, page.StopForSessionEnd(TimeSpan.FromSeconds(1)));
        Assert.AreEqual(ConversionStage.Password, page.Stage);
    }

    /// <summary>Montre une page de conversion, puis la quitte : seule une référence faible en reste ici.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference<ConversionPageViewModel> ShowThenLeave(ShellViewModel shell, TestVaults vaults)
    {
        var app = vaults.App;
        var page = new ConversionPageViewModel(app.Vaults, app.Encryption, ConversionDirection.Renew, vaults.PathOf("Coffre"), _ => Task.FromResult(true), _ => { }, () => { }, vaults.Picker, _ => { });
        shell.ShowConversion(page);
        Assert.AreSame(page, shell.Conversion);
        shell.ShowWorkspace();
        return new WeakReference<ConversionPageViewModel>(page);
    }

    /// <summary>Attend la fin de <paramref name="task"/>, le fil de l'interface tournant, et fait remonter ce qu'elle a levé.</summary>
    private static void Finish(Task task)
    {
        UiThread.Until(() => task.IsCompleted, Slow);
        task.GetAwaiter().GetResult();
    }

    /// <summary>Ce que fait la conversion d'essai quand la fin de la session l'arrête.</summary>
    private enum OnStop
    {
        /// <summary>Elle efface son dossier temporaire, et refuse : la vraie conversion entre deux fichiers.</summary>
        Erases,

        /// <summary>Elle finit : la vraie conversion qui en est à donner son nom au dossier.</summary>
        Finishes,

        /// <summary>Elle ne s'arrête pas avant qu'on la laisse finir : un disque qui ne répond plus.</summary>
        Ignores,

        /// <summary>Elle s'arrête, mais son dossier temporaire reste : un fichier tenu par un autre programme.</summary>
        LeavesFolder,

        /// <summary>Elle lève une erreur imprévue en s'arrêtant.</summary>
        Throws,
    }

    /// <summary>
    /// Une conversion qui écrit un dossier temporaire, puis attend qu'on la laisse finir ou que la fin de la session l'arrête ;
    /// elle tourne hors du fil de l'interface, comme la vraie. Avec <paramref name="notes"/>, elle note son dossier dès sa
    /// création, et l'oublie en rendant la main s'il est parti, comme l'adaptateur de l'application, sur son propre fil.
    /// </summary>
    private sealed class StoppableConversion(OnStop onStop, IConversionNotes? notes = null) : IVaultConversion, IDisposable
    {
        public const string StoppedMessage = "Arrêtée par la fin de la session : rien n'a été écrit.";

        private readonly ManualResetEventSlim _released = new();
        private volatile bool _started;
        private volatile bool _stopped;

        public bool Started => _started;

        public bool Stopped => _stopped;

        /// <summary>Elle est partie avec la fin de la session déjà annoncée.</summary>
        public bool StoppedBeforeStarting { get; private set; }

        public string? Temporary { get; private set; }

        public string? Destination { get; private set; }

        public void Release() => _released.Set();

        public void Dispose() => _released.Dispose();

        public EncryptionDraft PrepareEncryption(string source, string password) => new NothingKept(source);

        public string FreeDestination(string parent, string name) => Path.Combine(parent, name);

        public ConversionReport Encrypt(EncryptionDraft draft, string destination, IProgress<ConversionProgress>? progress = null, CancellationToken sessionEnd = default) => Noted(destination, ConversionKind.Encryption, sessionEnd);

        public ConversionReport Decrypt(string source, string destination, VaultSecret secret, IProgress<ConversionProgress>? progress = null, CancellationToken sessionEnd = default) => Noted(destination, ConversionKind.Decryption, sessionEnd);

        private ConversionReport Noted(string destination, ConversionKind kind, CancellationToken sessionEnd)
        {
            try
            {
                return Run(destination, kind, sessionEnd);
            }
            finally
            {
                if (notes is not null && Temporary is { } folder && !Directory.Exists(folder))
                {
                    notes.Forget(folder);
                }
            }
        }

        private ConversionReport Run(string destination, ConversionKind kind, CancellationToken sessionEnd)
        {
            StoppedBeforeStarting = sessionEnd.IsCancellationRequested;
            Destination = destination;
            Temporary = Directory.CreateDirectory(destination + ".conversion-essai").FullName;
            notes?.Note(Temporary, destination, kind);
            File.WriteAllText(Path.Combine(Temporary, "fiche.md"), "Une fiche en clair.");
            _started = true;
            var stop = onStop == OnStop.Ignores ? CancellationToken.None : sessionEnd;
            WaitHandle.WaitAny([_released.WaitHandle, stop.WaitHandle], Slow);
            if (sessionEnd.IsCancellationRequested && onStop == OnStop.Erases)
            {
                Directory.Delete(Temporary, recursive: true);
                _stopped = true;
                return ConversionReport.Refused(StoppedMessage, destination);
            }
            if (sessionEnd.IsCancellationRequested && onStop == OnStop.LeavesFolder)
            {
                _stopped = true;
                return ConversionReport.Refused(StoppedMessage, destination) with { LeftBehind = true };
            }
            if (sessionEnd.IsCancellationRequested && onStop == OnStop.Throws)
            {
                throw new InvalidOperationException("imprévu");
            }
            Directory.Move(Temporary, destination);
            return new ConversionReport(true, "Fait.", destination, 1);
        }
    }

    /// <summary>Un chiffrement préparé qui ne garde rien.</summary>
    private sealed class NothingKept(string source) : EncryptionDraft(source, "ABCD")
    {
        protected override void Dispose(bool disposing)
        {
        }
    }

    /// <summary>
    /// Un vrai coffre ouvert, sa page de conversion telle que la composition la montre, la vraie fenêtre de kyfRev et la vraie
    /// raison de Windows ; la conversion est celle d'essai.
    /// </summary>
    private sealed class ConversionScene : IDisposable
    {
        private readonly UiThread _ui = new();

        public ConversionScene(bool encrypted, OnStop onStop = OnStop.Erases, TimeSpan? patience = null, bool noted = false)
        {
            Conversion = new StoppableConversion(onStop, noted ? new MachineConversionNotes(Machine, TimeProvider.System) : null);
            Vaults = new TestVaults(AppMode.Development, conversion: Conversion);
            var vaults = Vaults.App.Vaults;
            if (encrypted)
            {
                var source = Vaults.CreateEncryptedVault(Vaults.PathOf("Coffre"));
                Assert.AreEqual(source, vaults.Unlock(source, VaultSecret.Password(TestVaults.Password), false).Vault);
            }
            else
            {
                var source = Vaults.CreateVault("Coffre");
                Assert.AreEqual(source, vaults.Open(source).Vault);
            }
            var test = new TestShell();
            Shell = test.Shell;
            if (noted)
            {
                // Les réglages suivis par les vues, comme dans l'application : les prévenir depuis un autre fil serait une faute.
                Machine.Follow(test.Appearance, Shell);
            }
            Shell.ShowWorkspace();
            Shell.CanLock = vaults.State().Encrypted;
            var locking = new VaultLocking(Shell, vaults, Vaults.Picker, () => { });
            Page = VaultConversionScreen.Show(Shell, vaults, Vaults.App.Encryption, locking, Vaults.Picker, _ => { }, encrypted ? ConversionDirection.Decrypt : ConversionDirection.Encrypt)
                ?? throw new InvalidOperationException("Aucun coffre ouvert.");
            Window = new ShellWindow(Shell)
            {
                ShowActivated = false,
                Left = -10000,
                Top = -10000,
                Width = 800,
                Height = 700,
                WindowStartupLocation = WindowStartupLocation.Manual,
                ConversionPatience = patience ?? TimeSpan.FromSeconds(10),
            };
            Window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
            Window.ShutdownBlock = Block;
            Window.SessionEnded = Ends.Add;
            Window.SessionNote = Notes.Add;
            Window.Closed += (_, _) => Closed = true;
            Window.Show();
            TestShell.Flush();
            Handle = new WindowInteropHelper(Window).Handle;
        }

        public StoppableConversion Conversion { get; }

        /// <summary>Les réglages de ce poste, en mémoire : ce que la conversion y note.</summary>
        public MachineSettings Machine { get; } = new(new MemoryMachinePreferences());

        public TestVaults Vaults { get; }

        public ShellViewModel Shell { get; }

        public ConversionPageViewModel Page { get; }

        public ShellWindow Window { get; }

        public nint Handle { get; }

        public bool Closed { get; private set; }

        public RecordingBlock Block { get; } = new();

        public List<bool> Ends { get; } = [];

        public List<string> Notes { get; } = [];

        /// <summary>La raison posée sur la fenêtre, telle que l'écran de Windows la montrerait.</summary>
        public string? Reason => ShutdownBlock.ReasonOf(Handle);

        /// <summary>« Chiffrer ce coffre » : le mot de passe, la clé rangée, puis la conversion, qui tourne jusqu'à ce qu'on la laisse finir.</summary>
        public Task StartEncryption()
        {
            Finish(Page.PrepareCommand.ExecuteAsync(new NewPassword(NewVaultPassword, NewVaultPassword)));
            Page.IsKeyStored = true;
            var converting = Page.EncryptCommand.ExecuteAsync(null);
            UiThread.Until(() => Page.IsConverting && Conversion.Started, Slow);
            return converting;
        }

        /// <summary>« Déchiffrer le coffre » avec son mot de passe : la conversion tourne jusqu'à ce qu'on la laisse finir.</summary>
        public Task StartDecryption()
        {
            var converting = Page.DecryptCommand.ExecuteAsync(TestVaults.Password);
            UiThread.Until(() => Page.IsConverting && Conversion.Started, Slow);
            return converting;
        }

        /// <summary>
        /// Envoie un message à la fenêtre depuis un autre fil, comme Windows, et rend sa réponse ; le fil de l'interface tourne
        /// pendant ce temps.
        /// </summary>
        public nint Send(int message, nint wParam, nint lParam)
        {
            var handle = Handle;
            var sending = Task.Run(() => SendFrom(handle, message, wParam, lParam));
            UiThread.Until(() => sending.IsCompleted, TimeSpan.FromSeconds(40));
            return sending.GetAwaiter().GetResult();
        }

        public void Dispose()
        {
            Conversion.Release();
            // Une conversion qui a levé reste à son étape : seule compte la fin de l'attente. Sa fenêtre part avec le fil de l'essai.
            UiThread.Until(() => !Page.IsBusy, Slow);
            TestShell.Flush();
            if (!Closed)
            {
                Window.Close();
            }
            Vaults.Dispose();
            Conversion.Dispose();
            _ui.Dispose();
        }
    }
}
