using System.Globalization;
using System.IO;
using System.Reflection;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Application.Modules;
using KyfRev.Application.Ports;
using KyfRev.Application.UseCases;
using KyfRev.Conversion;
using KyfRev.DesignSystem;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Extensions.Host;
using KyfRev.Infrastructure.Crypto;
using KyfRev.Infrastructure.Online;
using KyfRev.Infrastructure.Vault.Adapters;
using KyfRev.Infrastructure.Vault.Files;
using KyfRev.Infrastructure.Vault.Samples;
using KyfRev.Infrastructure.Windows;
using KyfRev.Modules.Citations;
using KyfRev.Modules.Schemas;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Extensions;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Reading;
using KyfRev.Presentation.Wpf.Schemas;
using KyfRev.Presentation.Wpf.Shell;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KyfRev.App;

/// <summary>
/// Racine de composition : le seul endroit qui relie la présentation à l'infrastructure. Les
/// modules s'y ajouteront à l'ouverture d'un coffre, selon ses réglages (<see cref="ModuleCatalog"/>).
/// </summary>
internal static class Composition
{
    /// <summary>Version de l'application, sans l'empreinte du commit.</summary>
    public static string Version { get; } =
        typeof(Composition).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

    /// <summary>Jour de publication inscrit dans l'exécutable ; rien pour une construction hors publication.</summary>
    public static DateOnly? ReleasedOn { get; } = ReleaseDateOf(typeof(Composition).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>());

    /// <summary>Le jour que portent ces métadonnées, s'il y est écrit en AAAA-MM-JJ.</summary>
    internal static DateOnly? ReleaseDateOf(IEnumerable<AssemblyMetadataAttribute> metadata) =>
        DateOnly.TryParseExact(metadata.FirstOrDefault(entry => entry.Key == "ReleaseDate")?.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    /// <summary>Les services de l'application.</summary>
    /// <param name="time">Horloge ; celle du système par défaut.</param>
    /// <param name="locations">Emplacements ; ceux de l'exécutable en cours par défaut.</param>
    public static ServiceProvider Build(TimeProvider? time = null, VaultLocations? locations = null)
    {
        var clock = time ?? TimeProvider.System;
        locations ??= VaultLocations.Detect();
        // Venu du Microsoft Store : c'est lui qui met kyfRev à jour, et le manifeste du paquet qui déclare les fichiers .md.
        var packaged = locations.PackageFamily is not null;
        var services = new ServiceCollection();
        if (!packaged)
        {
            // Signalé ouvert à l'installateur tant que les services vivent.
            services.AddSingleton<OpenMarker>();
        }
        services.AddSingleton<ISystemAppearance, WindowsAppearance>();
        services.AddSingleton<IWindowChrome, WindowChrome>();
        services.AddSingleton<IExternalLinks, ShellLinks>();
        services.AddSingleton<ILegacyInstallation, LegacyInstallation>();
        services.AddSingleton(locations);
        services.AddSingleton<IVaultLocations>(provider => provider.GetRequiredService<VaultLocations>());
        services.AddSingleton<IStudySessionStore>(provider => new StudySessionFile(provider.GetRequiredService<VaultLocations>().LocalData));
        services.AddSingleton<ILoggerFactory>(provider =>
        {
            var locations = provider.GetRequiredService<VaultLocations>();
            var log = new DiagnosticLog(locations.LocalData, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), clock);
            // Le coffre à rouvrir est tu avant même d'être ouvert : une erreur à son ouverture ne le nomme pas.
            log.Hide(locations.VaultToOpen());
            log.Started(Version, ModeName(locations.Mode));
            return log;
        });
        services.AddSingleton<IMachinePreferencesStore>(provider => new MachinePreferencesFile(provider.GetRequiredService<VaultLocations>().LocalData));
        services.AddSingleton<MachineSettings>();
        // Les dossiers temporaires des conversions, notés sur ce poste dès leur création, sur le fil de la conversion (rangée 61) :
        // ce qui reste est signalé au lancement suivant.
        services.AddSingleton<IConversionNotes>(provider => new MachineConversionNotes(provider.GetRequiredService<MachineSettings>(), clock)
        {
            Report = trouble => DiagnosticLog.ConversionNoteTrouble(provider.GetRequiredService<ILoggerFactory>().CreateLogger("Conversion"), trouble),
        });
        services.AddSingleton<IFolderPicker, FolderPicker>();
        services.AddSingleton<IOnlineReader>(_ => new OnlineReader(Version));
        services.AddSingleton<IAssistantEngine>(_ => new ClaudeCode());
        services.AddSingleton(_ => new ModuleCatalog([new CitationsModule(), new SchemasModule()]));
        services.AddSingleton(provider => new ActiveModules(provider.GetRequiredService<ModuleCatalog>(), modules =>
        {
            // Ce que les modules attendent du cœur.
            modules.AddSingleton(provider.GetRequiredService<KyfRevApplication>().Host);
            modules.AddSingleton(clock);
            modules.AddSingleton(provider.GetRequiredService<IOnlineReader>());
            modules.AddSingleton(provider.GetRequiredService<ILoggerFactory>());
            modules.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
        }));
        // Les coffres en clair et chiffrés : un coffre chiffré s'ouvre sur son stockage, que sa session prend et libère
        // avec elle (sa clé est alors effacée) ; sa clé peut être retenue sur ce poste, hors de tout coffre.
        // Avec Windows Hello configuré, la clé retenue est scellée par lui (rangée 29C) ; sa fenêtre se pose sur celle de kyfRev.
        services.AddSingleton<WindowsHello>();
        services.AddSingleton(provider => new EncryptedVaults(
            new VaultStore(),
            storage => new VaultStore(storage: storage, ownsStorage: true),
            new RememberedKeys(provider.GetRequiredService<VaultLocations>().LocalData, DiskStorage.Instance),
            DiskStorage.Instance,
            provider.GetRequiredService<WindowsHello>()));
        // Le coffre ouvert est fermé, et son verrou libéré, quand les services le sont. Ses sauvegardes vont dans le dossier
        // choisi sur ce poste pour lui, sinon à côté de lui (rangée 36C). Le journal tait son nom.
        services.AddSingleton(provider => WithQuietLog(provider, WithBackupFolders(provider, new KyfRevApplication(
            provider.GetRequiredService<EncryptedVaults>(),
            new BackupFiles(),
            provider.GetRequiredService<IVaultLocations>(),
            clock,
            provider.GetRequiredService<ILoggerFactory>(),
            Version,
            provider.GetRequiredService<EncryptedVaults>(),
            // Chiffrer, déchiffrer : toujours vers un nouveau dossier, la source intacte, son dossier temporaire noté sur ce poste.
            new VaultConversions(notes: provider.GetRequiredService<IConversionNotes>())))));
        services.AddSingleton(provider => provider.GetRequiredService<KyfRevApplication>().Vaults);
        services.AddSingleton(provider => provider.GetRequiredService<KyfRevApplication>().Reminders);
        services.AddSingleton(provider => provider.GetRequiredService<KyfRevApplication>().Sheets);
        services.AddSingleton(provider => provider.GetRequiredService<KyfRevApplication>().Annotations);
        services.AddSingleton(provider => provider.GetRequiredService<KyfRevApplication>().Folders);
        services.AddSingleton(provider => provider.GetRequiredService<KyfRevApplication>().Templates);
        services.AddSingleton(provider => provider.GetRequiredService<KyfRevApplication>().Reviews);
        services.AddSingleton(provider => provider.GetRequiredService<KyfRevApplication>().Editing);
        services.AddSingleton(provider => provider.GetRequiredService<KyfRevApplication>().Settings);
        // Le correcteur suit « Feuilles › Écriture » : coupé, en français, en anglais, ou dans les deux.
        services.AddSingleton<ISpelling>(provider =>
        {
            bool UntilClosing() => WordsStayInMemory(provider.GetRequiredService<VaultLocations>().Mode, provider.GetRequiredService<VaultUseCases>().State().Encrypted);
            var machine = provider.GetRequiredService<MachineSettings>();
            return new ChosenSpelling(new WindowsSpelling(UntilClosing), new WindowsSpelling("en-US", UntilClosing), () => machine.Current);
        });
        services.AddSingleton<ISpeech, WindowsSpeech>();
        services.AddSingleton(provider => new EditorEnvironment(
            provider.GetRequiredService<ISpelling>(),
            Path.Combine(provider.GetRequiredService<VaultLocations>().LocalData, "WebView2"),
            Schemas: () => provider.GetRequiredService<INetworkSchemas>())
        {
            Report = reason => DiagnosticLog.WebEngineTrouble(provider.GetRequiredService<ILoggerFactory>().CreateLogger("Éditeur"), reason),
        });
        services.AddSingleton<INetworkSchemas>(provider => new NetworkSchemas(
            () => provider.GetRequiredService<ActiveModules>().Find<SchemaUseCases>(),
            () => provider.GetRequiredService<ShellViewModel>()));
        services.AddSingleton(provider => new MermaidEngine(Path.Combine(provider.GetRequiredService<VaultLocations>().LocalData, "WebView2")));
        services.AddSingleton(clock);
        services.AddSingleton<KyfRev.Presentation.Wpf.Printing.IPrintService, KyfRev.Presentation.Wpf.Printing.WindowsPrintService>();
        // Ce que la première utilisation a déjà montré sur cet ordinateur : les premiers pas, les aides lues.
        services.AddSingleton(provider => new FirstUse(provider.GetRequiredService<MachineSettings>()));
        services.AddSingleton<ReviewNavigation>();
        services.AddSingleton<IReviewOpener>(provider => provider.GetRequiredService<ReviewNavigation>());
        services.AddSingleton(provider =>
        {
            var modules = provider.GetRequiredService<ActiveModules>();
            return new DashboardPageViewModel(provider.GetRequiredService<ReminderUseCases>(), provider.GetRequiredService<SheetUseCases>(), provider.GetRequiredService<IReviewOpener>(), modules.Widgets, provider.GetRequiredService<ReviewUseCases>(), provider.GetRequiredService<KyfRevApplication>().Exams, provider.GetRequiredService<FolderUseCases>(), provider.GetRequiredService<TimeProvider>())
            {
                LookForNews = () => LookForQuoteAsync(modules),
                FirstSteps = new FirstSteps(provider.GetRequiredService<FirstUse>(), () => provider.GetRequiredService<ShellViewModel>().ShowGuide())
                {
                    OpenSample = SampleOpener(provider),
                },
            };
        });
        // Partager une fiche et enregistrer un modèle, depuis la vue « Fiches » comme depuis la lecture : une seule demande à la fois.
        services.AddSingleton(provider => new SheetSharingViewModel(
            provider.GetRequiredService<SheetUseCases>(),
            provider.GetRequiredService<TemplateUseCases>(),
            provider.GetRequiredService<VaultUseCases>(),
            provider.GetRequiredService<IFolderPicker>(),
            new SharedSheetPictures(provider.GetRequiredService<MermaidEngine>(), () => provider.GetRequiredService<INetworkSchemas>()),
            new SheetPrinter(Path.Combine(provider.GetRequiredService<VaultLocations>().LocalData, "WebView2")),
            clock));
        services.AddSingleton(provider => new SheetActionsViewModel(
            provider.GetRequiredService<SheetUseCases>(),
            provider.GetRequiredService<FolderUseCases>(),
            provider.GetRequiredService<ReviewUseCases>(),
            provider.GetRequiredService<ReminderUseCases>(),
            provider.GetRequiredService<TrashUseCases>(),
            provider.GetRequiredService<IReviewOpener>(),
            clock,
            provider.GetRequiredService<SheetSharingViewModel>()));
        services.AddSingleton<FolderImportViewModel>();
        services.AddSingleton<WorkloadPageViewModel>();
        services.AddSingleton<SheetsPageViewModel>();
        services.AddSingleton(provider => new DefinitionsPageViewModel(provider.GetRequiredService<AnnotationUseCases>(), provider.GetRequiredService<IReviewOpener>(), provider.GetRequiredService<SheetUseCases>())
        {
            // « Voir comment faire », dans la vue vide : le guide, sur la partie qui en parle.
            OpenGuide = title =>
            {
                var shell = provider.GetRequiredService<ShellViewModel>();
                shell.Guide.Show(title);
                shell.ShowGuide();
            },
        });
        services.AddSingleton<SettingsPageViewModel>();
        services.AddSingleton<ArchivesPageViewModel>();
        services.AddSingleton<StatisticsPageViewModel>();
        services.AddSingleton(provider => provider.GetRequiredService<KyfRevApplication>().Maintenance);
        services.AddSingleton(provider => provider.GetRequiredService<KyfRevApplication>().Backups);
        services.AddSingleton(provider => provider.GetRequiredService<KyfRevApplication>().Trash);
        services.AddSingleton(provider => provider.GetRequiredService<KyfRevApplication>().Exports);
        services.AddSingleton(provider => provider.GetRequiredService<KyfRevApplication>().Encryption);
        services.AddSingleton(provider => provider.GetRequiredService<KyfRevApplication>().Search);
        services.AddSingleton(provider =>
        {
            void VaultChanged() => Composition.VaultChanged(provider);
            return new DataSettingsViewModel(
                provider.GetRequiredService<VaultUseCases>(),
                provider.GetRequiredService<BackupUseCases>(),
                provider.GetRequiredService<TrashUseCases>(),
                provider.GetRequiredService<AnnotationUseCases>(),
                provider.GetRequiredService<ExportUseCases>(),
                provider.GetRequiredService<SettingsUseCases>(),
                provider.GetRequiredService<IFolderPicker>(),
                provider.GetRequiredService<IReviewOpener>(),
                VaultChanged,
                () => provider.GetRequiredService<ActiveModules>().Find<QuoteUseCases>())
            {
                // Les conflits réglés (rangée 37A) se défont depuis la corbeille.
                Conflicts = provider.GetRequiredService<MaintenanceUseCases>(),
                // Toutes les vues finissent d'abord : l'autre coffre ouvert, elles oublient tout de celui-ci.
                LeaveVault = name => provider.GetRequiredService<ShellViewModel>().Leaving?.DepartAsync(name, everything: true) ?? Task.FromResult(true),
                // Un coffre chiffré choisi d'ici attend sa clé : son écran la demande, l'actuel restant ouvert derrière.
                Settle = (state, retry) => provider.GetRequiredService<ShellViewModel>().Computers?.SettleAsync(state, retry) ?? Task.FromResult<AppState?>(null),
                VaultLocked = state => VaultStartup.ShowUnlock(
                    provider.GetRequiredService<ShellViewModel>(),
                    provider.GetRequiredService<VaultUseCases>(),
                    provider.GetRequiredService<IFolderPicker>(),
                    state,
                    VaultChanged),
                // La carte Chiffrement, pour un coffre chiffré : mot de passe, clé de récupération, clé retenue, délai.
                Encryption = new EncryptionSettingsViewModel(
                    provider.GetRequiredService<EncryptionUseCases>(),
                    provider.GetRequiredService<SettingsUseCases>(),
                    () => provider.GetRequiredService<VaultUseCases>().State().Encrypted,
                    () => provider.GetRequiredService<ShellViewModel>().Locking?.Invoke() ?? Task.CompletedTask,
                    SecretClipboard.Copy)
                {
                    LockDelay = provider.GetRequiredService<LockDelay>(),
                    DecryptionAsked = () => ShowConversion(provider, ConversionDirection.Decrypt, VaultChanged),
                    RenewalAsked = () => ShowConversion(provider, ConversionDirection.Renew, VaultChanged),
                },
                // « Chiffrer ce coffre… », pour un coffre en clair.
                EncryptionAsked = () => ShowConversion(provider, ConversionDirection.Encrypt, VaultChanged),
                Machine = provider.GetRequiredService<MachineSettings>(),
                OpenFolderIn = OpenInExplorer,
            };
        });
        services.AddSingleton(provider =>
        {
            var locations = provider.GetRequiredService<VaultLocations>();
            var library = new ExtensionLibrary(Path.Combine(locations.LocalData, "extensions"), clock);
            if (locations.LegacyLocalData is { } legacy)
            {
                library.Import(Path.Combine(legacy, "extensions"));
            }
            return library;
        });
        services.AddSingleton(provider => new ExtensionEngine(
            Path.Combine(provider.GetRequiredService<VaultLocations>().LocalData, "WebView2-extensions"),
            provider.GetRequiredService<ExtensionLibrary>(),
            new ExtensionRequests(
                provider.GetRequiredService<ExtensionLibrary>(),
                provider.GetRequiredService<VaultExtensionData>(),
                clock)));
        services.AddSingleton(provider => new ExtensionDataUseCases(provider.GetRequiredService<KyfRevApplication>().Host));
        services.AddSingleton(provider => new VaultExtensionData(
            provider.GetRequiredService<SheetUseCases>(),
            provider.GetRequiredService<EditingUseCases>(),
            provider.GetRequiredService<ExtensionDataUseCases>(),
            clock));
        services.AddSingleton(provider => new ExtensionPages(
            provider.GetRequiredService<ExtensionLibrary>(),
            provider.GetRequiredService<ExtensionEngine>(),
            () => provider.GetRequiredService<AppearanceController>().Theme is ThemeKind.Dark or ThemeKind.Slate));
        services.AddSingleton(provider => new ExtensionBlocks(
            provider.GetRequiredService<ExtensionLibrary>(),
            provider.GetRequiredService<ExtensionEngine>(),
            () => provider.GetRequiredService<AppearanceController>().Theme is ThemeKind.Dark or ThemeKind.Slate));
        services.AddSingleton(provider => new ExtensionSettingsViewModel(
            provider.GetRequiredService<ExtensionLibrary>(),
            provider.GetRequiredService<IFolderPicker>(),
            provider.GetRequiredService<ExtensionDataUseCases>().Journal,
            provider.GetRequiredService<ExtensionEngine>())
        {
            Catalogue = new CatalogueReader(
                provider.GetRequiredService<IOnlineReader>(),
                provider.GetRequiredService<ExtensionLibrary>(),
                ExtensionCatalogue.KnownKeys,
                Path.Combine(provider.GetRequiredService<VaultLocations>().LocalData, "catalogue")),
        });
        services.AddSingleton(provider => new ModulesSettingsViewModel(
            provider.GetRequiredService<SettingsUseCases>(),
            provider.GetRequiredService<ActiveModules>().Load,
            provider.GetRequiredService<ExtensionSettingsViewModel>()));
        services.AddSingleton<GeneralSettingsViewModel>();
        if (!packaged)
        {
            AddUpdates(services);
        }
        services.AddSingleton<IFilePicker, FilePicker>();
        services.AddSingleton(provider => new AboutSettingsViewModel(
            provider.GetRequiredService<VaultUseCases>(),
            provider.GetService<UpdateFlow>(),
            provider.GetRequiredService<MachineSettings>(),
            provider.GetRequiredService<ILegacyInstallation>(),
            ReleasedOn)
        {
            // « Réglages de cet ordinateur » : exportés et importés par un fichier choisi.
            Files = provider.GetRequiredService<IFilePicker>(),
            FromStore = packaged,
        });
        services.AddSingleton<SheetsSettingsViewModel>();
        // Le menu se lit dans la coquille, qui n'existe qu'après les vues : on la demande au moment de montrer l'onglet.
        services.AddSingleton(provider => new ShortcutsSettingsViewModel(provider.GetRequiredService<MachineSettings>(), () => provider.GetRequiredService<ShellViewModel>().OrderedNavigation)
        {
            // Les fichiers .md (rangée 35C) : proposé seulement par le vrai kyfRev, jamais par un hôte d'essais.
            Association = provider.GetService<IFileAssociation>(),
        });
        // Un fichier Markdown pris d'ailleurs (rangée 35C) : lu et écrit à sa place, sans coffre.
        services.AddSingleton<IOutsideFiles, OutsideFiles>();
        services.AddSingleton(provider => new OutsideFileUseCases(provider.GetRequiredService<IOutsideFiles>()));
        services.AddSingleton(provider => new OutsideFileOpener(provider.GetRequiredService<ShellViewModel>(), OutsideServices(provider)));
        // Les dossiers de conversion restés (rangée 61) : vérifiés au lancement, retirés à la demande, vérifications refaites.
        services.AddSingleton<IConversionLeftovers>(_ => new KyfRev.Conversion.ConversionLeftovers());
        services.AddSingleton(provider => new ConversionLeftoverUseCases(
            provider.GetRequiredService<IConversionNotes>(),
            provider.GetRequiredService<IConversionLeftovers>(),
            provider.GetRequiredService<ILoggerFactory>().CreateLogger<ConversionLeftoverUseCases>()));
        if (!packaged && Environment.ProcessPath is { } executable && string.Equals(Path.GetFileName(executable), "kyfRev.exe", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IFileAssociation>(_ => MarkdownAssociation.ForCurrentUser(executable));
        }
        services.AddSingleton(provider => new AssistantSettingsViewModel(
            provider.GetRequiredService<MachineSettings>(),
            provider.GetRequiredService<IAssistantEngine>(),
            provider.GetRequiredService<VaultUseCases>()));
        services.AddSingleton<SettingsHubViewModel>();
        services.AddSingleton(provider => new HealthPageViewModel(
            provider.GetRequiredService<MaintenanceUseCases>(),
            provider.GetRequiredService<BackupUseCases>(),
            provider.GetRequiredService<SheetUseCases>(),
            provider.GetRequiredService<IReviewOpener>(),
            () => DiagnosticText(provider),
            System.Windows.Clipboard.SetText,
            provider.GetRequiredService<ActiveModules>().HealthChecks));
        services.AddSingleton(_ => new DesignResources(ThemeKind.Light, Motion.SystemPrefersReducedMotion));
        services.AddSingleton<AppearanceController>();
        services.AddSingleton<GalleryPageViewModel>();
        services.AddSingleton(provider =>
        {
            var shell = new ShellViewModel(
                CorePages.All(new Dictionary<string, object>
                {
                    [CorePages.Today] = provider.GetRequiredService<DashboardPageViewModel>(),
                    [CorePages.Sheets] = provider.GetRequiredService<SheetsPageViewModel>(),
                    [CorePages.Definitions] = provider.GetRequiredService<DefinitionsPageViewModel>(),
                    [CorePages.Settings] = provider.GetRequiredService<SettingsHubViewModel>(),
                    [CorePages.Archives] = provider.GetRequiredService<ArchivesPageViewModel>(),
                    [CorePages.Statistics] = provider.GetRequiredService<StatisticsPageViewModel>(),
                    [CorePages.Health] = provider.GetRequiredService<HealthPageViewModel>(),
                }),
                provider.GetRequiredService<AppearanceController>(),
                provider.GetRequiredService<GalleryPageViewModel>());
            // La capture rapide range une note dans la boîte de réception du coffre ouvert.
            shell.Capture = text => provider.GetRequiredService<EditingUseCases>().Capture(text);
            // Le dialogue de la mise à jour se pose sur toutes les vues ; retenue par un texte, elle le dit par un avis.
            shell.Updates = provider.GetService<UpdateFlow>();
            shell.Updates?.Tell = text => shell.Notice = text;
            // La fermeture attend ce qui s'écrit, sur la page affichée et dans les vues qui gardent un brouillon ; un enregistrement
            // pris derrière une longue opération sur le coffre le dit. Ses délais sont des durées : l'horloge du système, même quand
            // la date est simulée. Demandée pendant un verrouillage, elle attend sa fin. Son journal est pris ici : à la fin de la
            // session, les services peuvent déjà être rendus quand une erreur arrive.
            var closingLog = provider.GetRequiredService<ILoggerFactory>().CreateLogger("Fermeture");
            shell.Leaving = new LeavingFlow(shell, () => DraftViews(provider), TimeProvider.System, () => provider.GetRequiredService<KyfRevApplication>().Host.IsBusy)
            {
                Report = incident => DiagnosticLog.ClosingTrouble(closingLog, incident),
                Locking = () => provider.GetRequiredService<VaultLocking>().Running,
                LockRetry = () => provider.GetRequiredService<VaultLocking>().Retry,
            };
            // Un coffre ouvert sur plusieurs postes : la question avant de l'ouvrir, la lecture seule, l'avis d'un autre poste.
            var vaults = provider.GetRequiredService<VaultUseCases>();
            // Son dossier est regardé : ce qu'un autre poste y écrit, par la synchronisation, se relit dans la fiche montrée.
            var computers = new ComputersViewModel(vaults, clock, provider.GetRequiredService<IDiskWatcher>());
            computers.DiskChanged = changes => _ = RereadShownSheetAsync(shell, changes);
            computers.Reopened = state =>
            {
                if (state.Locked is not null)
                {
                    VaultStartup.ShowUnlock(shell, vaults, provider.GetRequiredService<IFolderPicker>(), state, () => VaultChanged(provider));
                }
                else
                {
                    VaultChanged(provider);
                }
            };
            shell.Computers = computers;
            shell.WorkspaceOpening += (_, _) => computers.Show(vaults.State());
            // Les dossiers de conversion restés (rangée 61) : leur bande au-dessus de toute page, dès le lancement ; « Afficher dans
            // l'Explorateur » sélectionne le dossier dans son dossier parent.
            shell.Leftovers = new LeftoverConversionsViewModel(provider.GetRequiredService<ConversionLeftoverUseCases>()) { Reveal = ShellNames.Reveal };
            // Les actions sur une fiche, depuis toutes les vues : la vue affichée se relit après une action, et une fiche ouverte
            // qu'on met à la corbeille se quitte.
            var sheetActions = provider.GetRequiredService<SheetActionsViewModel>();
            sheetActions.Changed += (_, _) => (shell.Current.Page as INavigationAware)?.OnNavigatedTo();
            sheetActions.SheetGone = id =>
            {
                if (shell.Current.Page is SheetPageViewModel opened && opened.SheetId == id)
                {
                    opened.BackCommand.Execute(null);
                }
            };
            // Avant la corbeille, la fiche ouverte se quitte comme par « Retour » : son texte s'enregistre, ou le message le dit (V1).
            sheetActions.LeaveSheet = async id =>
            {
                if (shell.Current.Page is not SheetPageViewModel opened || opened.SheetId != id)
                {
                    return true;
                }
                opened.BackCommand.Execute(null);
                if (shell.Leaving is { } leaving)
                {
                    await leaving.DepartedAsync().ConfigureAwait(true);
                }
                return !ReferenceEquals(shell.Current.Page, opened);
            };
            shell.SheetActions = sheetActions;
            // Les notions à ne pas confondre (rangée 33E) : la fenêtre qui déclare un groupe, et la séance qui les fait se suivre.
            var confusables = provider.GetRequiredService<KyfRevApplication>().Confusables;
            sheetActions.Confusables = new ConfusablesDialogViewModel(confusables);
            provider.GetRequiredService<ReviewNavigation>().Confusables = confusables;
            shell.Sharing = provider.GetRequiredService<SheetSharingViewModel>();
            // Les fiches et les passages s'ouvrent dans la coquille.
            provider.GetRequiredService<ReviewNavigation>().Attach(shell);
            provider.GetRequiredService<ReviewNavigation>().Workload = provider.GetRequiredService<WorkloadPageViewModel>();
            provider.GetRequiredService<MachineSettings>().Follow(provider.GetRequiredService<AppearanceController>(), shell);
            shell.FirstUse = provider.GetRequiredService<FirstUse>();
            WireMeasures(provider, shell);
            // « NOUVEAU » sur les réglages de la rangée 36C : six semaines à partir du premier lancement de cette version.
            NewSettings.Show(provider.GetRequiredService<AppearanceController>().Resources, NewSettings.AreShown(shell.FirstUse, DateOnly.FromDateTime(clock.GetLocalNow().DateTime)));
            provider.GetRequiredService<AboutSettingsViewModel>().OpenGuide = shell.ShowGuide;
            shell.WelcomeOffers = Welcome(provider.GetRequiredService<VaultUseCases>(), provider.GetRequiredService<TimeProvider>(), provider.GetRequiredService<VaultLocations>().VaultToCreate(), shell.ShowGuide);
            var modules = provider.GetRequiredService<ActiveModules>();
            // La recherche (Ctrl+K) couvre le cœur et les modules actifs ; un résultat s'ouvre dans la coquille.
            shell.Search = new GlobalSearch(
                provider.GetRequiredService<SearchUseCases>(),
                () => [.. modules.All<ISearchProvider>()],
                new SearchHitOpener(provider.GetRequiredService<IReviewOpener>(), shell).Open);
            var extensionPages = provider.GetRequiredService<ExtensionPages>();
            void ShowEntries() => shell.SetModuleEntries([.. ModuleEntries(modules, provider.GetRequiredService<IExternalLinks>(), schemas => new SchemasPageViewModel(
                schemas,
                provider.GetRequiredService<IFolderPicker>(),
                provider.GetRequiredService<IReviewOpener>(),
                provider.GetRequiredService<EditorEnvironment>().WebDataFolder,
                provider.GetRequiredService<KyfRev.Presentation.Wpf.Printing.IPrintService>())
            {
                IsEncrypted = () => provider.GetRequiredService<VaultUseCases>().State().Encrypted,
                Present = shell.Present,
                Editing = shell.EditSchema,
                LinkedSheets = id => SchemasPageViewModel.SheetsCiting(schemas, provider.GetRequiredService<SheetUseCases>(), id),
                Sheets = provider.GetRequiredService<SheetUseCases>(),
                Assistant = new SchemaAssistantViewModel(
                    provider.GetRequiredService<MachineSettings>(),
                    provider.GetRequiredService<IAssistantEngine>(),
                    () => provider.GetRequiredService<VaultUseCases>().State().Vault),
            }), .. extensionPages.Entries()]);
            modules.Changed += (_, _) => ShowEntries();
            void ShowExtensions()
            {
                ShowEntries();
                shell.SetExtensionCommands(extensionPages.Commands());
                _ = extensionPages.RefreshCountsAsync();
            }
            provider.GetRequiredService<ExtensionSettingsViewModel>().Changed += (_, e) =>
            {
                extensionPages.Forget(e.Extension);
                provider.GetRequiredService<ExtensionBlocks>().Forget();
                ShowExtensions();
            };
            extensionPages.ViewAsked += (_, e) =>
            {
                if (shell.AllNavigation.FirstOrDefault(item => item.Id == ExtensionPages.EntryId(e.Extension)) is { } entry)
                {
                    shell.Navigate(entry);
                }
            };
            provider.GetRequiredService<SheetsPageViewModel>().ExtensionMenus = extensionPages.MenuEntries;
            sheetActions.ExtensionMenus = extensionPages.MenuEntries;
            provider.GetRequiredService<SheetsPageViewModel>().SheetActions = sheetActions;
            provider.GetRequiredService<DashboardPageViewModel>().SheetActions = sheetActions;
            provider.GetRequiredService<ArchivesPageViewModel>().SheetActions = sheetActions;
            provider.GetRequiredService<ReviewNavigation>().SheetActions = sheetActions;
            provider.GetRequiredService<WorkloadPageViewModel>().SheetActions = sheetActions;
            provider.GetRequiredService<DefinitionsPageViewModel>().SheetActions = sheetActions;
            provider.GetRequiredService<ExtensionEngine>().Screen = new ExtensionScreen(shell, provider.GetRequiredService<ReviewNavigation>());
            provider.GetRequiredService<DashboardPageViewModel>().ExtensionCards = extensionPages.CardsAsync;
            // Aujourd'hui compte les problèmes de santé à chaque visite : la pastille de « Santé du coffre » suit (comme la 0.x).
            provider.GetRequiredService<DashboardPageViewModel>().HealthCounted = provider.GetRequiredService<HealthPageViewModel>().Count;
            shell.WorkspaceOpening += (_, _) =>
            {
                extensionPages.VaultChanged();
                provider.GetRequiredService<ExtensionBlocks>().Forget();
                var settings = provider.GetRequiredService<SettingsUseCases>().Get() is { Succeeded: true } read ? read.Value : null;
                // La mise en page de toutes les fiches est celle du coffre ; la première fois, celle de ce poste y est versée (rangée 36E).
                var machine = provider.GetRequiredService<MachineSettings>();
                if (provider.GetRequiredService<VaultUseCases>().State().Vault is { } root)
                {
                    // Les textes gardés à part d'abord : la mise en page écrit elle aussi dans les fiches, et les ferait passer pour
                    // changées depuis.
                    var back = provider.GetRequiredService<EditingUseCases>().ReturnKept() is { Succeeded: true } returned ? KeptLines.NoticeOf(returned.Value) : null;
                    var page = VaultPageLayouts.Open(root, machine, provider.GetRequiredService<SettingsUseCases>(), provider.GetRequiredService<SheetUseCases>(), provider.GetRequiredService<EditingUseCases>(), provider.GetRequiredService<FirstUse>());
                    if (back is not null)
                    {
                        // La mise en page ne se dit qu'une fois par coffre et par poste : les deux dans le même avis, sinon la
                        // seconde phrase effacerait la première.
                        shell.TellOfVault(page is null ? back : $"{back} {page}");
                    }
                    else
                    {
                        shell.Notice = page ?? shell.Notice;
                    }
                }
                else
                {
                    machine.SetVaultPage(null);
                }
                modules.Load(settings);
                ShowExtensions();
                var encrypted = provider.GetRequiredService<VaultUseCases>().State().Encrypted;
                shell.CanLock = encrypted;
                // Le verrouillage automatique suit le délai du coffre chiffré, lu ici une fois, et non à chaque regard du
                // minuteur ; un coffre en clair ne se verrouille pas, et l'inactivité ne le regarde pas.
                var delay = provider.GetRequiredService<LockDelay>();
                if (!encrypted)
                {
                    delay.Clear();
                }
                else if (settings is not null)
                {
                    delay.Set(settings.LockAfterMinutes);
                }
                else
                {
                    delay.Reset();
                }
            };
            shell.Locking = () => provider.GetRequiredService<VaultLocking>().LockAsync();
            return shell;
        });
        services.AddTransient<ShellWindow>();
        // Un texte qui n'a pas pu être enregistré retient l'arrêt de Windows, et l'écran de Windows dit pourquoi.
        services.AddSingleton<IShutdownBlock>(provider =>
        {
            var log = provider.GetRequiredService<ILoggerFactory>().CreateLogger("Session");
            return new ShutdownBlock { Trouble = error => DiagnosticLog.ShutdownBlockTrouble(log, error) };
        });
        // Le coffre chiffré se verrouille, à la demande ou de lui-même : rien de lui ne reste dans les vues.
        services.AddSingleton<IUserPresence, UserPresence>();
        services.AddSingleton<IDiskWatcher>(_ => new DiskWatcher());
        services.AddSingleton<LockDelay>();
        services.AddSingleton(provider => new VaultLocking(
            provider.GetRequiredService<ShellViewModel>(),
            provider.GetRequiredService<VaultUseCases>(),
            provider.GetRequiredService<IFolderPicker>(),
            () => ForgetVault(provider),
            () => VaultChanged(provider),
            () => DraftViews(provider),
            // La carte Chiffrement oublie dès le début : une dérivation qui finit pendant la fermeture ne s'y montre plus.
            () => provider.GetRequiredService<DataSettingsViewModel>().Encryption?.Forget(),
            () => SearchingViews(provider))
        {
            Report = incident => DiagnosticLog.ViewTrouble(provider.GetRequiredService<ILoggerFactory>().CreateLogger("Verrouillage"), incident),
            Idle = () => provider.GetRequiredService<IUserPresence>().Idle,
        });
        services.AddSingleton(provider =>
        {
            var delay = provider.GetRequiredService<LockDelay>();
            return new AutoLock(
                provider.GetRequiredService<IUserPresence>(),
                () => delay.Value,
                () => provider.GetRequiredService<VaultLocking>().LockAsync());
        });
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    /// <summary>La mise à jour de kyfRev par lui-même : sa recherche, son téléchargement, son installation.</summary>
    private static void AddUpdates(ServiceCollection services)
    {
        // La dernière annonce prise est retenue sur ce poste : une annonce signée plus ancienne, rejouée, est refusée.
        services.AddSingleton(provider => new UpdateChecker(
            provider.GetRequiredService<IOnlineReader>(),
            ExtensionCatalogue.KnownKeys,
            Version,
            Path.Combine(provider.GetRequiredService<VaultLocations>().LocalData, UpdateChecker.SeenFileName)));
        services.AddSingleton(_ => new FileDownloader(Version));
        // Seule une copie installée se met à jour d'ici : la portable et celle du développement ouvrent la page de la version.
        services.AddSingleton(provider => new UpdateFlow(
            provider.GetRequiredService<UpdateChecker>(),
            provider.GetRequiredService<VaultLocations>() is { Mode: AppMode.Installed } installed
                ? new UpdatePackages(provider.GetRequiredService<FileDownloader>(), new SilentInstaller(), Path.Combine(installed.LocalData, "mises-a-jour"))
                : null,
            provider.GetRequiredService<IExternalLinks>()));
    }

    /// <summary>
    /// Les mesures de la révision (rangée 32B) : les pistes de « Qui résistent » ouvrent Écrire ou le découpage, « Régler »
    /// ouvre Paramètres › Révisions, et « Aujourd'hui » dit combien d'éléments résistent quand on l'a choisi.
    /// </summary>
    internal static void WireMeasures(IServiceProvider provider, ShellViewModel shell)
    {
        var machine = provider.GetRequiredService<MachineSettings>();
        var reminders = provider.GetRequiredService<ReminderUseCases>();
        var opener = provider.GetRequiredService<IReviewOpener>();
        void Open(string id)
        {
            if (shell.AllNavigation.FirstOrDefault(item => item.Id == id) is { } entry)
            {
                shell.Navigate(entry);
            }
        }
        var statistics = provider.GetRequiredService<StatisticsPageViewModel>();
        // L'état vide des Statistiques (rangée 43H) mène à ce qu'il y a à réviser, ou au carnet.
        statistics.OpenToday = () => Open(CorePages.Today);
        statistics.OpenNotebook = () => Open(CorePages.Sheets);
        var resisting = statistics.Resisting;
        resisting.WriteSheet = opener.WriteSheet;
        // « Grouper avec… » ouvre la fenêtre des notions à ne pas confondre (rangée 33E).
        resisting.Confusables = provider.GetRequiredService<SheetActionsViewModel>().Confusables;
        var sheets = provider.GetRequiredService<SheetUseCases>();
        resisting.PlanOf = sheets.SplitPlan;
        resisting.SplitSheet = sheets.Split;
        resisting.OpenSettings = () =>
        {
            Open(CorePages.Settings);
            provider.GetRequiredService<SettingsHubViewModel>().Tabs.FirstOrDefault(tab => tab.Page is SettingsPageViewModel)?.IsSelected = true;
        };
        var dashboard = provider.GetRequiredService<DashboardPageViewModel>();
        dashboard.CountResisting = () => machine.Current is { ResistOnToday: true } current
            && reminders.ResistingCount(current.ResistThreshold, current.ResistDismissedSet) is { Succeeded: true } count
                ? count.Value
                : null;
        dashboard.OpenResisting = () => Open(CorePages.Statistics);
        var editing = provider.GetRequiredService<EditingUseCases>();
        dashboard.KeptToChoose = () => editing.KeptToChoose() is { Succeeded: true } kept ? kept.Value : [];
        // La colonne de droite d'Aujourd'hui, repliée ou non (rangée 40A) : comme on l'a laissée sur ce poste.
        dashboard.IsSideFolded = machine.Current.TodaySideFolded;
        dashboard.SideFoldedChanged = folded => machine.Update(preferences => preferences with { TodaySideFolded = folded });
        // Aujourd'hui sur le téléphone (rangée 35D) : le réglage, refusé à un coffre chiffré, et la question des cases cochées.
        var vaults = provider.GetRequiredService<VaultUseCases>();
        provider.GetRequiredService<SettingsPageViewModel>().TodayFile = new TodayFileSettingsViewModel(machine, () => vaults.State().Encrypted, () => vaults.State().Vault);
        dashboard.TodayFile = new TodayFilePromptViewModel(provider.GetRequiredService<KyfRevApplication>().TodayFile, machine);
    }

    /// <summary>Le dossier des sauvegardes de chaque coffre : celui choisi sur ce poste, s'il y en a un.</summary>
    private static KyfRevApplication WithBackupFolders(IServiceProvider provider, KyfRevApplication application)
    {
        var machine = provider.GetRequiredService<MachineSettings>();
        application.Host.ChosenBackupFolder = root => machine.Current.BackupFolders.Of(root);
        return application;
    }

    /// <summary>Le journal tait le nom du coffre ouvert : il le lit à chaque ligne, sans attendre.</summary>
    private static KyfRevApplication WithQuietLog(IServiceProvider provider, KyfRevApplication application)
    {
        if (provider.GetRequiredService<ILoggerFactory>() is DiagnosticLog log)
        {
            log.OpenVault = () => application.Host.Root;
        }
        return application;
    }

    /// <summary>
    /// Ce dont a besoin un fichier pris d'ailleurs (rangée 35C) : le coffre ouvert et ses dossiers pour l'y ajouter, la fiche à
    /// ouvrir ensuite, la corbeille pour « Déplacer », l'Explorateur, et les noms de dossiers tels qu'il les montre.
    /// </summary>
    private static OutsideFileServices OutsideServices(IServiceProvider provider)
    {
        var vaults = provider.GetRequiredService<VaultUseCases>();
        var folders = provider.GetRequiredService<FolderUseCases>();
        var sheets = provider.GetRequiredService<SheetUseCases>();
        return new OutsideFileServices(
            provider.GetRequiredService<OutsideFileUseCases>(),
            provider.GetRequiredService<EditorEnvironment>(),
            provider.GetRequiredService<IExternalLinks>(),
            Path.Combine(provider.GetRequiredService<VaultLocations>().LocalData, "ailleurs"))
        {
            VaultOpen = () => vaults.State().Vault is not null,
            Folders = () => folders.Folders() is { Succeeded: true } listed ? listed.Value : [],
            VaultEncrypted = () => vaults.State().Encrypted,
            Add = sheets.AddOutside,
            OpenSheet = id => provider.GetRequiredService<IReviewOpener>().OpenSheet(id),
            Reveal = ShellNames.Reveal,
            FolderName = ShellNames.DisplayNameOf,
        };
    }

    /// <summary>Ouvre un dossier dans l'Explorateur de Windows.</summary>
    private static void OpenInExplorer(string folder) =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe") { ArgumentList = { folder }, UseShellExecute = false })?.Dispose();

    /// <summary>La page de conversion du coffre ouvert, dans le sens <paramref name="direction"/>.</summary>
    private static void ShowConversion(IServiceProvider provider, ConversionDirection direction, Action changed) =>
        VaultConversionScreen.Show(
            provider.GetRequiredService<ShellViewModel>(),
            provider.GetRequiredService<VaultUseCases>(),
            provider.GetRequiredService<EncryptionUseCases>(),
            provider.GetRequiredService<VaultLocking>(),
            provider.GetRequiredService<IFolderPicker>(),
            SecretClipboard.Copy,
            direction,
            changed);

    /// <summary>
    /// Un autre coffre est ouvert : tout ce que les vues avaient lu de l'ancien est oublié, comme à un verrouillage. Rien de
    /// lui ne se montre sous le nouveau, pas même le temps d'une lecture ; un brouillon ne s'écrit jamais dans le nouveau, et
    /// une clé de récupération préparée pour l'ancien ne s'y montre pas.
    /// </summary>
    /// <summary>
    /// La synchronisation a changé le coffre ouvert : la fiche montrée se relit si elle est concernée, et un avis discret le
    /// dit quand son texte a changé sous les yeux de l'utilisateur ; un conflit se montre dans l'écriture, comme d'habitude.
    /// </summary>
    internal static async Task RereadShownSheetAsync(ShellViewModel shell, DiskChanges changes)
    {
        // Des révisions faites ici et sur un autre poste, sans qu'ils se voient, viennent d'être réunies : l'avis le dit, et
        // Santé du coffre de quoi le défaire.
        if (changes.Merged.Count > 0)
        {
            shell.Notice = MergeText.TrackingRereadOf(changes.Merged.Count);
        }
        if (shell.Current.Page is SheetPageViewModel page
            && await page.OnDiskChangedAsync(changes).ConfigureAwait(true) == SyncedSheet.Reloaded
            && changes.ChangesText(page.SheetId)
            && ReferenceEquals(shell.Current.Page, page))
        {
            shell.Notice = ComputersText.SheetRereadOf(page.Reading?.Title ?? string.Empty);
        }
    }

    internal static void VaultChanged(IServiceProvider provider)
    {
        foreach (var view in ForgettingViews(provider))
        {
            view.Forget();
        }
        provider.GetRequiredService<SettingsPageViewModel>().Forget();
        provider.GetRequiredService<ShellViewModel>().ForgetVaultNotice();
        provider.GetRequiredService<ShellViewModel>().ShowWorkspace();
    }

    /// <summary>
    /// Le coffre s'est verrouillé : chaque vue oublie ce qu'elle avait lu, les modules se déchargent, et les moteurs web
    /// des extensions et des schémas repartent à vide.
    /// </summary>
    private static void ForgetVault(IServiceProvider provider)
    {
        foreach (var view in ForgettingViews(provider))
        {
            view.Forget();
        }
        provider.GetRequiredService<SettingsPageViewModel>().Forget();
        provider.GetRequiredService<ExtensionBlocks>().Forget();
        // Les pages des extensions ont relancé leur moteur, qui dit encore les réponses perdues : elles s'oublient aussi.
        provider.GetRequiredService<ExtensionEngine>().ForgetAllFaults();
        provider.GetRequiredService<MermaidEngine>().Reset();
        provider.GetRequiredService<ActiveModules>().Load(null);
        provider.GetRequiredService<LockDelay>().Clear();
        provider.GetRequiredService<ShellViewModel>().ForgetVaultNotice();
        provider.GetRequiredService<ShellViewModel>().Computers?.Show(provider.GetRequiredService<VaultUseCases>().State());
    }

    /// <summary>
    /// Les vues qui peuvent garder un brouillon à enregistrer avant le verrouillage, même quand elles ne sont pas affichées : les
    /// définitions, les schémas, dont l'îlot reste ouvert quand on quitte la vue, et le formulaire des citations.
    /// </summary>
    internal static ILeaving[] DraftViews(IServiceProvider provider)
    {
        var shell = provider.GetRequiredService<ShellViewModel>();
        return
        [
            provider.GetRequiredService<DefinitionsPageViewModel>(),
            .. shell.AllNavigation.Select(entry => entry.Page).Where(page => page is SchemasPageViewModel or QuotesPageViewModel).Cast<ILeaving>(),
        ];
    }

    /// <summary>Les vues dont une recherche peut tenir le coffre : elles s'arrêtent dès qu'une fermeture est demandée.</summary>
    internal static IStopsSearch[] SearchingViews(IServiceProvider provider) =>
    [
        provider.GetRequiredService<ShellViewModel>(),
        provider.GetRequiredService<SheetsPageViewModel>(),
    ];

    /// <summary>Les vues qui gardent ce qu'elles ont lu du coffre.</summary>
    internal static IForgetsVault[] ForgettingViews(IServiceProvider provider) =>
    [
        provider.GetRequiredService<ShellViewModel>(),
        provider.GetRequiredService<DashboardPageViewModel>(),
        provider.GetRequiredService<WorkloadPageViewModel>(),
        provider.GetRequiredService<SheetsPageViewModel>(),
        provider.GetRequiredService<SheetSharingViewModel>(),
        provider.GetRequiredService<FolderImportViewModel>(),
        provider.GetRequiredService<DefinitionsPageViewModel>(),
        provider.GetRequiredService<ArchivesPageViewModel>(),
        provider.GetRequiredService<StatisticsPageViewModel>(),
        provider.GetRequiredService<HealthPageViewModel>(),
        provider.GetRequiredService<DataSettingsViewModel>(),
        provider.GetRequiredService<AboutSettingsViewModel>(),
        provider.GetRequiredService<ExtensionSettingsViewModel>(),
        provider.GetRequiredService<ExtensionPages>(),
        provider.GetRequiredService<ModulesSettingsViewModel>(),
        provider.GetRequiredService<AssistantSettingsViewModel>(),
    ];

    /// <summary>Les entrées du menu apportées par les modules actifs, avec leurs vues.</summary>
    internal static IReadOnlyList<NavigationItem> ModuleEntries(ActiveModules modules, IExternalLinks links, Func<SchemaUseCases, SchemasPageViewModel> schemasPage) =>
        [.. modules.All<INavigationContributor>().Select(contributor => contributor.Entry).Select(entry =>
        {
            var item = CorePages.FromModule(entry);
            return entry.Id switch
            {
                CitationsModule.ModuleId when modules.Find<QuoteUseCases>() is { } quotes =>
                    item with { Page = new QuotesPageViewModel(quotes, links) },
                SchemasModule.ModuleId when modules.Find<SchemaUseCases>() is { } schemas =>
                    item with { Page = schemasPage(schemas) },
                _ => item,
            };
        })];

    /// <summary>La citation du jour, cherchée en ligne si le module et ses réglages le veulent ; vrai si elle a changé.</summary>
    private static async Task<bool> LookForQuoteAsync(ActiveModules modules) =>
        modules.Find<QuoteUseCases>() is { } quotes
        && await quotes.SearchQuoteOfTheDayAsync(CancellationToken.None).ConfigureAwait(true) is { Succeeded: true, Value: not null };

    /// <summary>Le mode tel que le journal le nomme, comme la 0.x.</summary>
    private static string DiagnosticText(IServiceProvider provider) => DiagnosticReport.Write(
        Version,
        ModeName(provider.GetRequiredService<VaultLocations>().Mode),
        WebViewVersion(),
        provider.GetRequiredService<VaultUseCases>().State().Vault is not null,
        provider.GetRequiredService<TimeProvider>().GetLocalNow(),
        provider.GetRequiredService<ILoggerFactory>() is DiagnosticLog log ? log.Tail(DiagnosticReport.LogLines) : string.Empty);

    private static string WebViewVersion()
    {
        try
        {
            return Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString();
        }
        catch (Microsoft.Web.WebView2.Core.WebView2RuntimeNotFoundException problem)
        {
            return $"introuvable ({problem.Message})";
        }
    }

    /// <summary>
    /// Un mot accepté ne va pas dans le dictionnaire de Windows, un fichier du profil, ni depuis un coffre chiffré, ni en mode
    /// portable, qui n'écrit rien hors de son dossier.
    /// </summary>
    /// <summary>
    /// Ce que l'accueil propose en plus de créer et d'ouvrir un coffre : le coffre d'exemple, dans son propre dossier
    /// « Exemple » à côté du coffre prévu (ses sauvegardes se rangent à côté de lui, pas avec celles du vrai coffre), et le
    /// guide. Un coffre d'exemple déjà créé là est rouvert tel qu'il est.
    /// </summary>
    internal static WelcomeOffers Welcome(VaultUseCases vaults, TimeProvider time, string? planned, Action openGuide) =>
        new(
            SampleFolderOf(planned),
            root =>
            {
                if (SampleVault.CanCreateIn(root))
                {
                    // Il s'écrit sans passer par les cas d'usage du coffre : le refus se demande avant.
                    if (vaults.RefusalToCreate(root) is { } refusal)
                    {
                        return Outcome.Refused<AppState>(refusal);
                    }
                    var created = SampleVault.Create(root, DateOnly.FromDateTime(time.GetLocalNow().DateTime));
                    if (!created.Succeeded)
                    {
                        return Outcome.Refused<AppState>(created.Error ?? string.Empty);
                    }
                }
                return Outcome.Of(vaults.Open(root));
            },
            openGuide);

    /// <summary>
    /// « Ouvrir un coffre d'exemple », depuis les premiers pas : le même coffre que celui de l'accueil, dans son dossier à part,
    /// ouvert comme « Ouvrir un autre coffre… » (le coffre ouvert est seulement fermé) ; rien sans emplacement prévu.
    /// </summary>
    internal static Func<Task<string?>>? SampleOpener(IServiceProvider provider) => SampleOpener(
        Welcome(provider.GetRequiredService<VaultUseCases>(), provider.GetRequiredService<TimeProvider>(), provider.GetRequiredService<VaultLocations>().VaultToCreate(), () => { }),
        provider.GetRequiredService<DataSettingsViewModel>);

    /// <summary>Le coffre d'exemple de <paramref name="offers"/>, ouvert par la section des données ; rien sans son dossier.</summary>
    internal static Func<Task<string?>>? SampleOpener(WelcomeOffers offers, Func<DataSettingsViewModel> data) =>
        offers.SampleFolder is { } folder ? () => data().OpenSampleAsync(() => offers.CreateSample(folder), folder) : null;

    /// <summary>Le dossier du coffre d'exemple : « ExempleCoffre », à côté du coffre prévu ; rien sans coffre prévu.</summary>
    internal static string? SampleFolderOf(string? planned) =>
        planned is not null && Path.GetDirectoryName(planned) is { Length: > 0 } parent ? Path.Combine(parent, "Exemple", "Coffre") : null;

    internal static bool WordsStayInMemory(AppMode mode, bool encrypted) => encrypted || mode == AppMode.Portable;

    internal static string ModeName(AppMode mode) => mode switch
    {
        AppMode.Portable => "portable",
        AppMode.Installed => "installée",
        _ => "développement",
    };
}
