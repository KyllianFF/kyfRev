using System.Windows;
using KyfRev.Application.Ports;
using KyfRev.Application.UseCases;
using KyfRev.Infrastructure.Windows;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Extensions;
using KyfRev.Presentation.Wpf.Schemas;
using KyfRev.Presentation.Wpf.Shell;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KyfRev.App;

/// <summary>
/// L'application : se signale ouverte à l'installateur, assemble les services, applique
/// l'apparence de Windows, ouvre le coffre prévu
/// (l'accueil à défaut), puis la fenêtre principale. Avec <c>--galerie</c>, la fenêtre s'ouvre sur
/// la galerie des composants, sans ouvrir de coffre. Une mise à jour prête s'installe une fois l'application
/// fermée ; pendant qu'elle s'installe, l'application lancée se referme aussitôt.
/// </summary>
internal sealed partial class App : System.Windows.Application
{
    private ServiceProvider? _services;
    private UpdateFlow? _updates;
    private TrayIcon? _tray;
    private SingleInstance? _instance;
    private WindowsToasts? _toasts;

    /// <summary>Le journal de l'application, pris une fois : il sert encore une fois les services rendus.</summary>
    private ILogger? _log;

    /// <summary>Où en est la fin de session de Windows : la fenêtre la décide, la fin de l'application la lit.</summary>
    private SessionEndState? _session;

    /// <summary>Ce que kyfRev range en partant l'est déjà : à la fin de la session, puis à sa propre fin.</summary>
    private bool _tidied;

    /// <summary>L'horloge de l'application ; les scénarios d'acceptation y mettent une date simulée.</summary>
    internal TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>Les emplacements de l'application ; les scénarios d'acceptation y mettent un dossier à eux.</summary>
    internal VaultLocations? Locations { get; init; }

    /// <summary>
    /// L'animation d'ouverture se joue quand la fenêtre paraît. Les scénarios d'acceptation la coupent : ils agissent dès
    /// que la fenêtre existe, sans attendre qu'elle ait laissé la place.
    /// </summary>
    internal bool PlaysOpening { get; init; } = true;

    /// <inheritdoc/>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Une mise à jour s'installe : ouvert maintenant, kyfRev retiendrait des fichiers qu'elle remplace. Il se referme
        // aussitôt, sans rien ouvrir ; la mise à jour finie, il s'ouvre normalement. L'installateur qui l'ouvre lui-même à
        // la fin tient encore son mutex : il le dit par une option, ses fichiers étant déjà en place.
        // Venu du Microsoft Store, il n'est pas concerné : l'installateur ne remplace que la version installée.
        if (PackageIdentity.FamilyName is null && SilentInstaller.StepsAside(e.Args))
        {
            Shutdown();
            return;
        }
        var locations = Locations ?? VaultLocations.Detect();
        var packaged = locations.PackageFamily is not null;
        var gallery = e.Args.Contains("--galerie", StringComparer.Ordinal);
        // Un fichier .md ouvert d'un double clic, d'« Ouvrir avec » ou glissé sur l'icône (rangée 35C).
        var files = gallery ? [] : OutsideFileArguments.Of(e.Args);
        if (!gallery && Locations is null && Environment.ProcessPath is { } executable)
        {
            // Déjà ouvert, même réduit dans la barre d'état : c'est lui qui se montre, et ce lancement s'arrête là. Lancé
            // avec la session alors qu'il tourne, il n'a rien à montrer. La galerie et les scénarios d'acceptation, eux,
            // s'ouvrent toujours.
            _instance = SingleInstance.Claim(executable);
            if (!_instance.IsFirst)
            {
                // Les fichiers passent à celui qui tourne, qui les ouvre en se montrant.
                _instance.Hand(files);
                if (files.Count > 0 || !SessionStartup.StaysInTray(e.Args, packaged, () => new MachinePreferencesFile(locations.LocalData).Load().StartInTray))
                {
                    _instance.WakeFirst();
                }
                _instance.Dispose();
                _instance = null;
                Shutdown();
                return;
            }
        }
        _services = Composition.Build(Time, locations);
        _services.GetService<OpenMarker>();
        _log = _services.GetRequiredService<ILoggerFactory>().CreateLogger("kyfRev");
        WatchUnexpectedErrors(_log);
        Resources.MergedDictionaries.Add(_services.GetRequiredService<AppearanceController>().Resources);
        Resources[MermaidEngine.ResourceKey] = _services.GetRequiredService<MermaidEngine>();
        Resources[EditorEnvironment.WebDataFolderKey] = _services.GetRequiredService<EditorEnvironment>().WebDataFolder;
        Resources[NetworkBlock.ResourceKey] = _services.GetRequiredService<INetworkSchemas>();
        Resources[ExtensionBlocks.ResourceKey] = _services.GetRequiredService<ExtensionBlocks>();
        Resources[ExtensionPages.ResourceKey] = _services.GetRequiredService<ExtensionPages>();
        var shell = _services.GetRequiredService<ShellViewModel>();
        if (gallery)
        {
            // Revue visuelle : la galerie des composants d'emblée.
            shell.Navigate(shell.Gallery);
        }
        else
        {
            VaultStartup.Run(shell, _services.GetRequiredService<VaultUseCases>(), _services.GetRequiredService<IFolderPicker>());
        }
        var window = _services.GetRequiredService<ShellWindow>();
        MainWindow = window;
        FollowSessionEnd(window, _services.GetRequiredService<ILoggerFactory>().CreateLogger("Session"));
        var hello = _services.GetRequiredService<WindowsHello>();
        window.SourceInitialized += (_, _) => hello.Owner = new System.Windows.Interop.WindowInteropHelper(window).Handle;
        var machine = _services.GetRequiredService<MachineSettings>();
        // Lancé par Windows avec la session, réglé pour rester discret : kyfRev reste dans la barre d'état.
        var inTray = !gallery && files.Count == 0 && SessionStartup.StaysInTray(e.Args, packaged, () => machine.Current.StartInTray);
        // Posée avant que la fenêtre ne paraisse, elle en est la première image : longue la toute première fois, sur
        // l'accueil, plus courte ensuite. La galerie des composants, elle, s'ouvre telle quelle.
        if (PlaysOpening && !gallery && !inTray)
        {
            window.PlayOpening();
        }
        var palette = PaletteFor(window, shell);
        _tray = TrayFor(window, shell, palette, machine);
        if (!gallery)
        {
            FollowDailyReminder(window, shell, machine, _tray, locations.PackageFamily);
            FollowTodayFile(window, machine);
        }
        if (inTray)
        {
            // Sa fenêtre existe, cachée : le raccourci global a besoin d'elle.
            new System.Windows.Interop.WindowInteropHelper(window).EnsureHandle();
            _tray.Visible = true;
        }
        else
        {
            window.Show();
        }
        FollowCaptureKey(window, shell, palette, machine);
        var outside = _services.GetRequiredService<OutsideFileOpener>();
        foreach (var file in files)
        {
            outside.Open(file);
        }
        // Relancé pendant qu'il tourne : la fenêtre revient, même cachée dans la barre d'état, avec les fichiers qu'on lui donne.
        // Pendant que kyfRev attend pour se fermer, ils attendent « Revenir » : se fermer les perdrait, et son message reste seul.
        _instance?.Listen(() => Dispatcher.BeginInvoke(() =>
        {
            Bring(window);
            var handed = _instance?.TakeHanded() ?? [];
            void Open()
            {
                foreach (var file in handed)
                {
                    outside.Open(file);
                }
            }
            if (handed.Count == 0 || shell.Leaving?.Defer(Open) != true)
            {
                Open();
            }
        }));
        // Le message de la fermeture ramène la fenêtre, même cachée dans la barre d'état (« Quitter » depuis son icône).
        shell.Leaving?.Summon = () => Dispatcher.BeginInvoke(() => Bring(window));
        if (packaged)
        {
            FollowPackagedStartup(machine, _log);
        }
        else
        {
            FollowSessionStartup(machine);
        }
        // Le coffre chiffré se verrouille de lui-même après un temps d'inactivité, ou quand Windows se verrouille.
        _services.GetRequiredService<AutoLock>().Start();
        // La mise à jour dit ce qu'est devenue la dernière, puis en cherche une si on l'a choisi ; « Redémarrer
        // maintenant » ferme la fenêtre, et l'installation part de OnExit. La galerie, elle, ne cherche rien.
        if (gallery)
        {
            return;
        }
        // Les dossiers qu'une conversion coupée net a laissés (rangée 61) : vérifiés hors du fil de l'interface, puis signalés
        // par la bande, la fenêtre montrée ou encore cachée dans la barre d'état. Une erreur imprévue y remonte au fil de
        // l'interface : un arrêt inattendu, consigné.
        shell.Leftovers?.Start();
        // Venu du Microsoft Store, c'est lui qui met kyfRev à jour : il n'y a rien à chercher.
        _updates = _services.GetService<UpdateFlow>();
        if (_updates is null)
        {
            return;
        }
        // « Redémarrer maintenant » : la fermeture dit, une fois finie, si kyfRev se ferme ou s'il reste ouvert.
        _updates.CloseApplication = window.QuitAsync;
        _ = _updates.StartAsync(_services.GetRequiredService<MachineSettings>().Current.CheckUpdatesAtStartup);
    }

    /// <summary>
    /// Windows ferme la session, et WPF le demande par sa fenêtre cachée. D'habitude, la fenêtre de kyfRev a déjà répondu, à son
    /// propre message : c'est elle que montre l'écran de Windows. Ici, la même décision (<see cref="ShellWindow.SessionMayEnd"/>) ;
    /// retenue (un texte n'est pas enregistré, ou un tour critique est en cours), WPF ne lance pas sa propre fermeture, qui sinon
    /// passerait au milieu du dernier essai. Acceptée, WPF ferme kyfRev, et une mise à jour prévue attendra.
    /// </summary>
    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        e.Cancel = e.Cancel || (MainWindow is ShellWindow window && !window.SessionMayEnd());
        base.OnSessionEnding(e);
    }

    /// <summary>
    /// La fenêtre de kyfRev suit la fin de session de Windows : elle pose la raison de l'écran de Windows et tient l'état de la fin
    /// de session (une mise à jour attend tant que la session se termine) ; la session finie pour de bon, l'application range
    /// aussitôt ce que sa fin rangerait : rien ne garantit qu'elle passe, Windows pouvant arrêter le processus dès la réponse.
    /// </summary>
    private void FollowSessionEnd(ShellWindow window, ILogger log)
    {
        _session = window.Session;
        window.ShutdownBlock = _services!.GetRequiredService<IShutdownBlock>();
        window.SessionNote = step => DiagnosticLog.SessionEnd(log, step);
        window.SessionEnded = _ =>
        {
            Tidy();
            // Si Windows laisse encore le temps, l'application se ferme d'elle-même.
            Dispatcher.BeginInvoke(() => Shutdown());
        };
    }

    /// <summary>
    /// Un arrêt inattendu est consigné dans le journal avant le message habituel de Windows, comme
    /// dans la 0.x ; rien n'est masqué ni rattrapé.
    /// </summary>
    private void WatchUnexpectedErrors(ILogger log)
    {
        DispatcherUnhandledException += (_, args) => DiagnosticLog.UnexpectedStop(log, args.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, args) => DiagnosticLog.UnexpectedStop(log, args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) => DiagnosticLog.UnobservedTask(log, args.Exception);
        // Une animation relancée en boucle est coupée par le design system ; le journal dit laquelle.
        KyfRev.DesignSystem.Controls.Transitions.LoopCut += (_, cut) => DiagnosticLog.AnimationLoopCut(log, cut.Element);
    }

    /// <summary>
    /// Le raccourci global de la capture rapide : demandé à Windows seulement si le réglage est actif, maintenant et à
    /// chaque changement. Tapé, il ramène la fenêtre devant et ouvre la capture ; sans coffre ouvert, seule la fenêtre
    /// revient. Pendant que kyfRev attend pour se fermer, il ne fait rien.
    /// </summary>
    private static void FollowCaptureKey(Window window, ShellViewModel shell, CapturePaletteWindow palette, MachineSettings machine)
    {
        // La palette paraît seule, au-dessus de tout : la fenêtre de kyfRev reste où elle est, même cachée (rangée 25B).
        var captureKey = new GlobalHotKey(window, () => Capture(window, shell, palette));
        void Apply() => captureKey.Set(machine.Current.GlobalCapture);
        Apply();
        machine.Changed += (_, _) => Apply();
        // Rendu à Windows avec la fenêtre : il ne lui survit pas.
        window.Closed += (_, _) => captureKey.Release();
    }

    /// <summary>
    /// La palette de capture (rangée 25B) : Ctrl+Maj+N dans kyfRev et Ctrl+Alt+N partout l'ouvrent. Elle note dans la Boîte
    /// de réception, crée une fiche ou une note à la racine, ou ramène kyfRev pour chercher, réviser, ouvrir.
    /// </summary>
    private CapturePaletteWindow PaletteFor(ShellWindow window, ShellViewModel shell)
    {
        var services = _services!;
        var sheets = services.GetRequiredService<SheetUseCases>();
        var reminders = services.GetRequiredService<ReminderUseCases>();
        var model = new CapturePaletteViewModel(
            shell,
            (title, note) => note ? sheets.CreateNote(string.Empty, title, null) : sheets.Create(string.Empty, title, null),
            () => reminders.Dashboard() is { Succeeded: true } dashboard ? dashboard.Value.Overdue.Length + dashboard.Value.Today.Length : null)
        {
            ShowApplication = () => Bring(window),
        };
        var palette = new CapturePaletteWindow(model);
        shell.ShowCapturePalette = () => palette.ShowNear(window);
        window.Closed += (_, _) => palette.Close();
        return palette;
    }

    /// <summary>
    /// L'icône de la barre d'état (rangée 25D) : montrée quand la croix cache kyfRev, quand il se lance avec la session, et
    /// tant que sa fenêtre est cachée. La première fois que la croix le cache, une bulle le dit.
    /// </summary>
    private static TrayIcon TrayFor(ShellWindow window, ShellViewModel shell, CapturePaletteWindow palette, MachineSettings machine)
    {
        var actions = new TrayActions(
            Open: () => Bring(window),
            Capture: () => Capture(window, shell, palette),
            Revise: () => OpenToday(window, shell),
            Settings: () =>
            {
                Bring(window);
                if (shell.AllNavigation.FirstOrDefault(item => item.Id == CorePages.Settings) is { } settings)
                {
                    shell.Navigate(settings);
                }
            },
            Quit: window.Quit);
        var tray = new TrayIcon(() => TrayMenu.Items(actions, machine.Current.GlobalCapture ? GlobalHotKey.Keys : null), () => Bring(window));
        // Le rappel du jour part de la bulle de l'icône : demandé, il la garde près de l'horloge.
        void Show() => tray.Visible = machine.Current.CloseToTray || machine.Current.StartWithSession || machine.Current.DailyReminder || !window.IsVisible;
        Show();
        machine.Changed += (_, _) => Show();
        window.IsVisibleChanged += (_, _) => Show();
        window.ClosesToTray = () => machine.Current.CloseToTray;
        window.HiddenToTray += (_, _) =>
        {
            Show();
            if (!machine.Current.TrayTipShown)
            {
                tray.Tell(TrayText.TipTitle, TrayText.Tip);
                machine.Update(preferences => preferences with { TrayTipShown = true });
            }
        };
        return tray;
    }

    /// <summary>
    /// La palette de capture, sauf pendant que kyfRev attend pour se fermer, dès la demande : rien ne s'écrit par-dessus ce qu'il
    /// enregistre.
    /// </summary>
    private static void Capture(Window window, ShellViewModel shell, CapturePaletteWindow palette)
    {
        if (shell.Leaving is not { IsBusy: true } && !shell.IsLeaving)
        {
            palette.ShowNear(window);
        }
    }

    /// <summary>Ramène kyfRev sur « Aujourd'hui ».</summary>
    private static void OpenToday(Window window, ShellViewModel shell)
    {
        Bring(window);
        if (shell.MainNavigation.FirstOrDefault(item => item.Id == CorePages.Today) is { } today)
        {
            shell.Navigate(today);
        }
    }

    /// <summary>
    /// Le rappel du jour (rangée 32E) : relu à chaque minute tant que kyfRev tourne, et dès le lancement ; à l'heure choisie,
    /// une fois par jour au plus, une notification de Windows (« Commencer », « Voir Aujourd'hui ») ou, à défaut, la bulle de l'icône dit combien de révisions attendent.
    /// </summary>
    private void FollowDailyReminder(ShellWindow window, ShellViewModel shell, MachineSettings machine, TrayIcon tray, string? packageFamily)
    {
        var services = _services!;
        var vaults = services.GetRequiredService<VaultUseCases>();
        var reminders = services.GetRequiredService<ReminderUseCases>();
        var reminder = new DailyReminder(machine, Time, () => DayOf(vaults, reminders));
        // Installé, kyfRev a son raccourci au menu Démarrer (ou son paquet, venu du Microsoft Store), et donc son identité chez
        // Windows : une vraie notification, avec ses boutons. La version portable n'écrit rien hors de son dossier, n'a pas de
        // raccourci, et garde la bulle.
        if (vaults.State().Mode == KyfRev.Application.Model.AppMode.Installed)
        {
            var log = services.GetRequiredService<ILoggerFactory>().CreateLogger("kyfRev");
            _toasts = ToastsFor(log, packageFamily);
        }
        var toasts = _toasts;
        async Task CheckAsync()
        {
            if (await reminder.CheckAsync().ConfigureAwait(true) is not { } bubble)
            {
                return;
            }
            void Answer(string arguments) => window.Dispatcher.BeginInvoke(() => _ = AnswerAsync(window, shell, ReminderToast.AnswerOf(arguments)));
            if (toasts is null || !toasts.IsAvailable || !toasts.Show(ReminderToast.Xml(bubble), Answer))
            {
                tray.Tell(bubble.Title, bubble.Text, () => OpenToday(window, shell));
            }
        }
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        timer.Tick += (_, _) => _ = CheckAsync();
        timer.Start();
        window.Closed += (_, _) => timer.Stop();
        _ = CheckAsync();
    }

    /// <summary>Les notifications de Windows de kyfRev installé ; ce qui les empêche va au journal.</summary>
    private static WindowsToasts ToastsFor(ILogger log, string? packageFamily)
    {
        var toasts = packageFamily is null ? new WindowsToasts() : WindowsToasts.ForPackage(packageFamily);
        toasts.Trouble = reason => DiagnosticLog.ToastTrouble(log, reason);
        return toasts;
    }

    /// <summary>
    /// Un clic sur la notification du rappel : « Commencer » ouvre la séance des révisions du jour, « Voir Aujourd'hui » et le
    /// texte ouvrent Aujourd'hui, « Ouvrir kyfRev » (coffre verrouillé) ramène la fenêtre, qui demande de le déverrouiller.
    /// </summary>
    internal static async Task AnswerAsync(Window window, ShellViewModel shell, ReminderAnswer answer)
    {
        if (answer == ReminderAnswer.Open)
        {
            Bring(window);
            return;
        }
        OpenToday(window, shell);
        if (answer == ReminderAnswer.Start && shell.Current.Page is KyfRev.Presentation.Wpf.Pages.DashboardPageViewModel today)
        {
            // La liste du jour, lue à neuf : la séance part sur ce qui est dû maintenant, comme d'un clic sur « Commencer ».
            await today.RefreshCommand.ExecuteAsync(null).ConfigureAwait(true);
            if (today.StartCommand.CanExecute(null))
            {
                today.StartCommand.Execute(null);
            }
        }
    }

    /// <summary>
    /// <c>Aujourd'hui.md</c> (rangée 35D) : réécrit à l'ouverture du coffre puis chaque matin à 7 h, relu à chaque minute tant que
    /// kyfRev tourne ; tout de suite quand le réglage change.
    /// </summary>
    private void FollowTodayFile(ShellWindow window, MachineSettings machine)
    {
        var services = _services!;
        var vaults = services.GetRequiredService<VaultUseCases>();
        var today = services.GetRequiredService<KyfRevApplication>().TodayFile;
        var follower = new TodayFileFollower(machine, Time, () => vaults.State().Vault, () =>
        {
            var current = machine.Current;
            return today.Write(current.TodayFileAnswered, current.TodayFileReadsChecks) is { Succeeded: true } written ? written.Value : null;
        });
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        timer.Tick += (_, _) => _ = follower.CheckAsync();
        timer.Start();
        window.Closed += (_, _) => timer.Stop();
        // Le réglage qui s'allume écrit tout de suite ; les autres préférences ne touchent pas au fichier.
        var wasOn = machine.Current.TodayFile;
        machine.Changed += (_, _) =>
        {
            var on = machine.Current.TodayFile;
            if (on && !wasOn)
            {
                follower.Forget();
                _ = follower.CheckAsync();
            }
            wasOn = on;
        };
        _ = follower.CheckAsync();
    }

    /// <summary>Ce que kyfRev sait de la journée : le nombre si le coffre est ouvert ; verrouillé, seulement qu'il l'est.</summary>
    internal static DayNews DayOf(VaultUseCases vaults, ReminderUseCases reminders)
    {
        var state = vaults.State();
        if (state.Vault is null)
        {
            return state.Locked is null ? DayNews.Unknown : DayNews.Locked;
        }
        return reminders.DashboardFirst() is { Succeeded: true } dashboard ? DailyReminder.NewsOf(dashboard.Value) : DayNews.Unknown;
    }

    /// <summary>Ramène la fenêtre de kyfRev, au premier plan.</summary>
    private static void Bring(Window window)
    {
        if (!window.IsVisible)
        {
            window.Show();
        }
        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }
        window.Activate();
        // Rappelé d'ailleurs (un second lancement, l'icône de la barre d'état), il passe devant les autres applications.
        ForegroundWindow.Bring(new System.Windows.Interop.WindowInteropHelper(window).Handle);
    }

    /// <summary>Le lancement avec la session suit le réglage, maintenant et à chaque changement.</summary>
    private static void FollowSessionStartup(MachineSettings machine)
    {
        var startup = new SessionStartup();
        void Apply() => startup.Apply(machine.Current.StartWithSession, machine.Current.StartInTray);
        Apply();
        machine.Changed += (_, _) => Apply();
    }

    /// <summary>
    /// Venu du Microsoft Store, le lancement avec la session est une tâche de son paquet, demandée à Windows hors du fil de
    /// l'interface : si le réglage est allumé, puis quand il change. Éteint, rien n'est demandé au lancement : la tâche que la
    /// personne aurait allumée dans les Paramètres de Windows reste la sienne.
    /// </summary>
    private static void FollowPackagedStartup(MachineSettings machine, ILogger log)
    {
        var startup = new PackagedStartup { Trouble = reason => DiagnosticLog.StartupTrouble(log, reason) };
        void Apply() => _ = Task.Run(() => startup.Apply(() => machine.Current.StartWithSession));
        var wasOn = machine.Current.StartWithSession;
        if (wasOn)
        {
            Apply();
        }
        machine.Changed += (_, _) =>
        {
            var on = machine.Current.StartWithSession;
            if (on != wasOn)
            {
                wasOn = on;
                Apply();
            }
        };
    }

    /// <inheritdoc/>
    protected override void OnExit(ExitEventArgs e)
    {
        // Pendant que Windows termine la session, ou reprend un arrêt que kyfRev retenait, la mise à jour attend la prochaine fois.
        var update = _session?.MayInstallUpdateOnExit == false ? null : _updates?.ExitLaunch;
        Tidy();
        update?.Invoke();
        base.OnExit(e);
    }

    /// <summary>
    /// Ce que kyfRev range en partant, une seule fois : à sa fin, ou dès la fin de la session de Windows. Le coffre d'abord, seul :
    /// sa clé s'efface quoi qu'il arrive au reste, une fois finie l'écriture en cours. Puis l'icône de la barre d'état, les
    /// notifications et le reste des services : kyfRev ne tient plus le verrou qui arrête l'installateur. L'instance unique en
    /// dernier : relancé pendant qu'il se ferme, kyfRev attend d'être le seul, et ne trouve plus le coffre verrouillé. Chaque
    /// étape à part : l'erreur de l'une, consignée par son type, n'empêche pas les suivantes.
    /// </summary>
    private void Tidy()
    {
        if (_tidied)
        {
            return;
        }
        _tidied = true;
        var (services, tray, toasts, instance) = (_services, _tray, _toasts, _instance);
        (_tray, _toasts, _instance) = (null, null, null);
        LeavingTidy.Run(
            [
                ("coffre", () => services?.GetService<KyfRevApplication>()?.Host.Dispose()),
                ("icône de la barre d'état", () => tray?.Dispose()),
                ("notifications", () => toasts?.Dispose()),
                ("services", () => services?.Dispose()),
                ("instance unique", () => instance?.Dispose()),
            ],
            (step, type) =>
            {
                if (_log is { } log)
                {
                    DiagnosticLog.TidyTrouble(log, step, type);
                }
            });
    }
}
