using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Application.UseCases;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Rendering;

namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>Ouvre un élément du tableau de bord pour le réviser.</summary>
public interface IReviewOpener
{
    /// <summary>Ouvre une fiche ou un passage à réviser.</summary>
    void Open(DueItem item, bool activeRecall);

    /// <summary>Ouvre la fiche d'un rappel de consolidation.</summary>
    void OpenReminder(PendingReminder reminder);

    /// <summary>Ouvre une fiche, pour la relire.</summary>
    void OpenSheet(string sheetId);

    /// <summary>
    /// Ouvre une fiche choisie dans le Carnet, Aujourd'hui ou la recherche, dans le mode choisi pour cela (rangée 36C) : Lire,
    /// Réviser si elle est due, Écrire, ou comme la dernière fois. Sans choix, comme <see cref="OpenSheet"/>.
    /// </summary>
    void OpenSheetAsChosen(string sheetId) => OpenSheet(sheetId);

    /// <summary>Ouvre une fiche, sur un de ses passages.</summary>
    void OpenPassageInSheet(string sheetId, string passageId);

    /// <summary>Ouvre une fiche, ce morceau de son texte affiché choisi (là où un équipement est cité, 34D).</summary>
    void OpenSheetAt(string sheetId, int? start, int? finish) => OpenSheet(sheetId);

    /// <summary>Ouvre une fiche, pour la réviser.</summary>
    void ReviseSheet(string sheetId);

    /// <summary>Ouvre une fiche, pour l'écrire.</summary>
    void WriteSheet(string sheetId);

    /// <summary>Ouvre une fiche et, dès qu'elle est lue, sa fenêtre « Imprimer ».</summary>
    void PrintSheet(string sheetId) => OpenSheet(sheetId);

    /// <summary>
    /// Ouvre la charge des 30 prochains jours, réduite à ce que montre <paramref name="filter"/> ; sur <paramref name="day"/>,
    /// choisi et détaillé, s'il est donné.
    /// </summary>
    void OpenWorkload(DashboardFilter filter, DateOnly? day = null);

    /// <summary>Ouvre « Santé du coffre », où se lit ce qu'un avertissement annonce.</summary>
    void OpenHealth();

    /// <summary>Lance une séance d'étude sur ces éléments, dans cet ordre.</summary>
    void StartSession(IReadOnlyList<DueItem> items, bool activeRecall);

    /// <summary>Éléments restants de la séance interrompue aujourd'hui dans ce coffre ; rien s'il n'y en a pas.</summary>
    int? ResumableItems();

    /// <summary>Reprend la séance interrompue, là où elle s'était arrêtée.</summary>
    void ResumeSession();
}

/// <summary>
/// Ouvre les fiches et les passages hors du menu, comme dans la 0.x : une fiche, un passage, la
/// fiche d'un passage (« Voir dans la fiche »), et la séance d'étude. « Retour » ramène à la vue
/// d'où la page a été ouverte, qui est alors relue ; une séance quittée ainsi est gardée pour être
/// reprise le même jour.
/// </summary>
public sealed class ReviewNavigation : IReviewOpener
{
    private readonly SheetUseCases _sheets;
    private readonly ReviewUseCases _reviews;
    private readonly ReminderUseCases _reminders;
    private readonly TimeProvider _time;
    private readonly VaultUseCases _vaults;
    private readonly IStudySessionStore _sessions;
    private readonly IExternalLinks _links;
    private readonly AnnotationUseCases _annotations;
    private readonly EditingUseCases _editing;
    private readonly EditorEnvironment _environment;
    private readonly SettingsUseCases? _settings;
    private readonly ISpeech? _speech;
    private readonly MachineSettings? _machine;
    private readonly SheetSharingViewModel? _sharing;
    private readonly KyfRev.Presentation.Wpf.Printing.IPrintService? _printing;
    private readonly IAssistantEngine? _assistant;
    private readonly FolderUseCases? _folders;
    private ShellViewModel? _shell;

    /// <summary>La navigation, sur les cas d'usage des fiches, des révisions et des rappels, et la séance gardée sur ce poste.</summary>
    public ReviewNavigation(SheetUseCases sheets, AnnotationUseCases annotations, ReviewUseCases reviews, ReminderUseCases reminders, VaultUseCases vaults, IStudySessionStore sessions, TimeProvider time, IExternalLinks links, EditingUseCases editing, EditorEnvironment environment, SettingsUseCases? settings = null, ISpeech? speech = null, MachineSettings? machine = null, SheetSharingViewModel? sharing = null, KyfRev.Presentation.Wpf.Printing.IPrintService? printing = null, IAssistantEngine? assistant = null, FolderUseCases? folders = null)
    {
        ArgumentNullException.ThrowIfNull(sheets);
        ArgumentNullException.ThrowIfNull(reviews);
        ArgumentNullException.ThrowIfNull(reminders);
        ArgumentNullException.ThrowIfNull(vaults);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(links);
        ArgumentNullException.ThrowIfNull(annotations);
        ArgumentNullException.ThrowIfNull(editing);
        ArgumentNullException.ThrowIfNull(environment);
        _settings = settings;
        _speech = speech;
        _machine = machine;
        _sharing = sharing;
        _printing = printing;
        _assistant = assistant;
        _folders = folders;
        _editing = editing;
        _environment = environment;
        _links = links;
        _annotations = annotations;
        _sheets = sheets;
        _reviews = reviews;
        _reminders = reminders;
        _vaults = vaults;
        _sessions = sessions;
        _time = time;
    }

    /// <summary>La vue de la charge à venir, tenue par la composition.</summary>
    public WorkloadPageViewModel? Workload { get; set; }

    /// <summary>Les actions communes sur une fiche, données aux fiches qu'on ouvre ; rien sans elles.</summary>
    public SheetActionsViewModel? SheetActions { get; set; }

    /// <summary>
    /// Les notions à ne pas confondre (rangée 33E) : en séance, celles d'un même groupe se suivent, puis se comparent ; rien
    /// sans elles.
    /// </summary>
    public ConfusableUseCases? Confusables { get; set; }

    private DateOnly Today => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

    private ShellViewModel Shell => _shell ?? throw new InvalidOperationException("La coquille n'est pas encore assemblée.");

    /// <summary>La coquille où les pages s'ouvrent (elle est assemblée après les vues qui ouvrent ces pages).</summary>
    public void Attach(ShellViewModel shell)
    {
        ArgumentNullException.ThrowIfNull(shell);
        _shell = shell;
    }

    /// <inheritdoc/>
    public void Open(DueItem item, bool activeRecall)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Kind == ItemKind.Sheet)
        {
            OpenSheet(item.Id, revising: true);
        }
        else
        {
            OpenPassage(item.Id, item.SheetId, activeRecall);
        }
    }

    /// <inheritdoc/>
    public void OpenReminder(PendingReminder reminder)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        OpenSheet(reminder.SheetId);
    }

    /// <inheritdoc/>
    /// <remarks>« Retour » ramène à la page courante.</remarks>
    public void OpenSheet(string sheetId) => OpenSheet(sheetId, revising: false);

    /// <inheritdoc/>
    public void OpenSheetAsChosen(string sheetId)
    {
        var preferences = _machine?.Current;
        var opening = preferences?.SheetOpening ?? SheetOpening.Read;
        var last = opening == SheetOpening.Last ? SheetModeNames.Parse(preferences!.SheetModes.Of(sheetId)) : SheetMode.Read;
        if (opening == SheetOpening.Write || last == SheetMode.Write)
        {
            WriteSheet(sheetId);
        }
        else
        {
            OpenSheet(sheetId, revising: last == SheetMode.Revise, revisesIfDue: opening == SheetOpening.ReviseIfDue);
        }
    }

    /// <inheritdoc/>
    public void OpenPassageInSheet(string sheetId, string passageId) => OpenSheet(sheetId, revising: false, passageId);

    /// <inheritdoc/>
    public void ReviseSheet(string sheetId) => OpenSheet(sheetId, revising: true);

    /// <summary>Ouvre une fiche en lecture, et y sélectionne un texte s'il est donné : là où une extension la rouvre.</summary>
    /// <param name="sheetId">La fiche.</param>
    /// <param name="start">Le début du texte, dans le texte affiché.</param>
    /// <param name="finish">Sa fin.</param>
    public void OpenSheetAt(string sheetId, int? start, int? finish) => OpenSheetAt(sheetId, start, finish, arrived: null);

    /// <summary>Comme <see cref="OpenSheetAt(string, int?, int?)"/>, et <paramref name="arrived"/> une fois la fiche affichée.</summary>
    internal void OpenSheetAt(string sheetId, int? start, int? finish, Action? arrived) =>
        OpenSheet(sheetId, revising: false, range: start is { } from && finish is { } to && to > from ? (from, to) : null, arrived: arrived);

    /// <summary>Ouvre une fiche pour la relire, et <paramref name="arrived"/> une fois affichée.</summary>
    internal void OpenSheet(string sheetId, Action? arrived) => OpenSheet(sheetId, revising: false, arrived: arrived);

    /// <inheritdoc/>
    public void WriteSheet(string sheetId) => OpenSheet(sheetId, revising: false, writes: true);

    /// <inheritdoc/>
    public void PrintSheet(string sheetId) => OpenSheet(sheetId, revising: false, prints: true);

    /// <inheritdoc/>
    public void OpenHealth()
    {
        var shell = Shell;
        if (shell.AllNavigation.FirstOrDefault(item => item.Id == CorePages.Health) is { } health)
        {
            shell.GoTo(health);
        }
    }

    /// <inheritdoc/>
    public void OpenWorkload(DashboardFilter filter, DateOnly? day = null)
    {
        if (Workload is not { } page)
        {
            return;
        }
        var shell = Shell;
        var from = shell.Current;
        // Préparée une fois affichée : son arrivée relit la vue, et ne doit pas défaire ce qu'on y a choisi.
        shell.GoTo(new NavigationItem("charge", WorkloadText.Title, Icons.Chart, int.MaxValue, page), () => page.Prepare(filter, () => shell.GoTo(from), day));
    }

    /// <summary>
    /// La mise en page d'une fiche : la sienne si elle en a une, sinon celle de toutes les fiches. Celle de la fiche s'écrit
    /// dans la fiche, en première ligne, par son écriture en cours ; celle de toutes les fiches dans le coffre (rangée 36E).
    /// Une mise en page retenue autrefois sur ce poste pour cette fiche sert jusqu'à ce qu'elle soit écrite dans la fiche.
    /// </summary>
    private PageSetupViewModel PageSetupOf(string sheetId, Func<SheetPageViewModel?> page)
    {
        var own = _machine?.Current.SheetPages.Of(sheetId);
        return new PageSetupViewModel(own ?? _machine?.VaultPage, forAll: own is null, (layout, forAll) => SavePage(sheetId, page(), layout, forAll),
            () => _machine?.Current.Paper ?? PaperChoices.Default,
            paper => _machine?.Update(preferences => preferences with { Paper = paper }));
    }

    /// <summary>
    /// Un choix du ruban « Mise en page » : pour toutes les fiches, il va dans le coffre et la fiche perd la sienne ; pour
    /// cette fiche, il s'écrit en tête de la fiche. Ce que ce poste retenait pour elle est oublié : la fiche le porte.
    /// </summary>
    private void SavePage(string sheetId, SheetPageViewModel? page, PageLayout layout, bool forAll)
    {
        _machine?.Update(preferences => preferences with { SheetPages = preferences.SheetPages.With(sheetId, null) });
        if (forAll)
        {
            if (_settings?.Update(preferences => preferences with { Page = layout }) is { Succeeded: true })
            {
                _machine?.SetVaultPage(layout);
            }
        }
        if (page?.Editor is { } editor)
        {
            editor.SetOwnPage(forAll ? null : layout);
        }
        else
        {
            // La page sait que cette écriture est la sienne : sans cela, la surveillance du disque l'annonce comme venue
            // d'un autre poste.
            if (_editing.WritePage(sheetId, forAll ? null : layout) is { Succeeded: true, Value: true } && page is not null)
            {
                _ = page.OnWrittenHereAsync();
            }
        }
    }

    /// <summary>
    /// La page d'une fiche, avec tout ce que l'ordinateur en retient : sa mise en page et son papier, le zoom, la colonne, le
    /// ruban, les masques d'image, la lecture à voix haute, les mots définis. La même en séance qu'ailleurs : sans sa mise en
    /// page, la fiche d'une séance se mesurait sur une autre largeur que sa feuille, et son texte quittait la réglure d'un
    /// mode à l'autre. En séance seulement, rien de ce qui en ferait sortir : ni passage ouvert ailleurs, ni mode
    /// concentration (la séance a son plein écran), ni clic droit qui archiverait ou supprimerait la fiche en cours.
    /// </summary>
    private SheetPageViewModel SheetPage(string sheetId, Action back, bool revising, Func<bool> activeRecall, bool inSession, string? passageId = null, (int Start, int End)? range = null)
    {
        SheetPageViewModel? created = null;
        created = new(_sheets, _annotations, Bar, sheetId, back, OpenSheet, _links, Editor, revising, activeRecall)
        {
            PageSetup = PageSetupOf(sheetId, () => created),
            CommonPage = () => _machine?.VaultPage ?? PageLayout.Default,
            Print = new PrintViewModel(_printing) { Defaults = () => _machine?.Current.Print ?? PrintDefaults.Default },
            SheetZoom = _machine?.Current.SheetZoom ?? 1,
            Column = () => _machine?.Current.Column ?? ReadingColumn.Comfortable,
            IsRibbonReduced = _machine?.Current.RibbonReduced ?? false,
            RibbonReducedChanged = reduced => _machine?.Update(preferences => preferences with { RibbonReduced = reduced }),
            SheetZoomChanged = zoom => _machine?.Update(preferences => preferences with { SheetZoom = zoom }),
            PassageToShow = passageId,
            RangeToShow = range,
            Masks = new ImageMaskEditorViewModel(_sheets, _editing),
            ReadAloud = _speech is null ? null : new ReadAloudViewModel(_speech, _machine),
            MarksDefinedWords = _machine?.Current.MarkDefinedWords ?? true,
            OpenPassage = inSession ? null : OpenPassageInSheet,
            Sharing = _sharing,
            Assistant = AssistantOf(() => created),
            FocusMode = inSession ? null : Shell,
            SheetActions = inSession ? null : SheetActions,
        };
        return created;
    }

    /// <summary>
    /// L'assistant d'une fiche : il lit et écrit par l'éditeur de la page, jamais dans le fichier. Rien sans moteur ou sans
    /// réglages du poste.
    /// </summary>
    private AssistantSheetViewModel? AssistantOf(Func<SheetPageViewModel?> page) =>
        _assistant is null || _machine is null
            ? null
            : new AssistantSheetViewModel(
                _machine,
                _assistant,
                new AssistantSheetTarget(
                    () => _vaults.State().Vault,
                    () => page()?.Reading?.Title ?? string.Empty,
                    () => page()?.Editor is { } editor ? editor.CurrentTextAsync() : Task.FromResult<string?>(null),
                    (excerpt, text) => page()?.Editor is { } editor ? editor.ReplaceExcerptAsync(excerpt, text) : Task.FromResult(false),
                    () => page()?.Editor?.UndoCommand.Execute(null))
                {
                    Anchors = () => page()?.Passages.Where(entry => entry.IsPassage).Select(entry => entry.Annotation.Anchor.Exact).ToList() ?? [],
                    Split = _folders is null ? null : AssistantSplitting.Target(page, _sheets, _folders),
                    OpenAddress = address => page()?.OpenLinkCommand.Execute(new ExternalLink(address)),
                },
                OpenAssistantSettings);

    private void OpenAssistantSettings()
    {
        if (_shell?.AllNavigation.FirstOrDefault(item => item.Page is SettingsHubViewModel) is { } settings)
        {
            _shell.GoTo(settings);
        }
    }

    private void OpenSheet(string sheetId, bool revising, string? passageId = null, bool writes = false, (int Start, int End)? range = null, bool prints = false, bool revisesIfDue = false, Action? arrived = null)
    {
        var shell = Shell;
        var from = shell.Current;
        // La fiche est déjà affichée, et rien de plus n'est demandé (un passage, un texte, réviser, écrire, imprimer) : on y reste, sans
        // page neuve ni rechargement.
        if (from.Page is SheetPageViewModel shown && shown.SheetId == sheetId && passageId is null && range is null && !revising && !revisesIfDue && !writes && !prints)
        {
            shell.GoTo(from, arrived);
            return;
        }
        var page = SheetPage(sheetId, () => shell.GoTo(from), revising, ActiveRecall, inSession: false, passageId, range);
        page.RevisesIfDue = revisesIfDue;
        RememberModes(page);
        // Lue, écrite ou imprimée une fois affichée seulement : rien ne part si l'on reste sur la page d'avant.
        shell.GoTo(new NavigationItem(CorePages.Sheet, ReviewText.SheetPage, Icons.Document, int.MaxValue, page), () =>
        {
            if (writes)
            {
                _ = LoadThenWriteAsync(page);
            }
            else if (prints)
            {
                _ = LoadThenPrintAsync(page);
            }
            else
            {
                page.LoadCommand.Execute(null);
            }
            arrived?.Invoke();
        });
    }

    /// <summary>
    /// « Comme la dernière fois » : le mode de la fiche, retenu à chaque changement, tant que ce choix est fait ; le dernier
    /// retenu est celui qu'on a quitté.
    /// </summary>
    private void RememberModes(SheetPageViewModel page)
    {
        if (_machine is not { } machine)
        {
            return;
        }
        void Remember()
        {
            if (machine.Current.SheetOpening == SheetOpening.Last)
            {
                machine.Update(preferences => preferences with { SheetModes = preferences.SheetModes.With(page.SheetId, SheetModeNames.Name(page.Mode)) });
            }
        }
        page.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(SheetPageViewModel.IsRevising) or nameof(SheetPageViewModel.IsWriting))
            {
                Remember();
            }
        };
    }

    private static async Task LoadThenPrintAsync(SheetPageViewModel page)
    {
        await page.LoadCommand.ExecuteAsync(null).ConfigureAwait(true);
        await page.RequestPrintCommand.ExecuteAsync(null).ConfigureAwait(true);
    }

    private static async Task LoadThenWriteAsync(SheetPageViewModel page)
    {
        await page.LoadCommand.ExecuteAsync(null).ConfigureAwait(true);
        await page.StartWritingCommand.ExecuteAsync(null).ConfigureAwait(true);
    }

    private void OpenPassage(string passageId, string sheetId, bool activeRecall)
    {
        var shell = Shell;
        var from = shell.Current;
        var page = new PassagePageViewModel(_sheets, Bar, passageId, sheetId, activeRecall, () => shell.GoTo(from), OpenSheet);
        shell.GoTo(new NavigationItem("passage", ReviewText.Passage, Icons.Highlighter, int.MaxValue, page), () => page.LoadCommand.Execute(null));
    }

    /// <inheritdoc/>
    public void StartSession(IReadOnlyList<DueItem> items, bool activeRecall)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (items.Count == 0 || _vaults.State().Vault is not { } vault)
        {
            return;
        }
        IReadOnlyList<SessionItem> due = [.. items.Select(item => new SessionItem(item.Kind, item.Id, item.SheetId))];
        // Les notions d'un même groupe se suivent ; un groupe illisible ne change rien à la séance.
        if (Confusables?.Arrange(due) is { Succeeded: true } arranged)
        {
            due = arranged.Value;
        }
        ShowSession(new StudySession(vault, Today, [.. due], 0, 0, 0, 0, TimeSpan.Zero, activeRecall));
    }

    /// <inheritdoc/>
    public int? ResumableItems() => Resumable() is { } session ? session.Remaining + session.ToRelearn.Length : null;

    /// <inheritdoc/>
    public void ResumeSession()
    {
        if (Resumable() is { } session)
        {
            ShowSession(session);
        }
    }

    /// <summary>La séance gardée, si elle est de ce coffre et d'aujourd'hui, et qu'il lui reste des éléments.</summary>
    private StudySession? Resumable() =>
        _sessions.Load() is { HasMore: true } session && session.Day == Today && _vaults.State().Vault is { } vault && session.Vault == vault ? session : null;

    private void ShowSession(StudySession session)
    {
        var shell = Shell;
        var from = shell.Current;
        StudySessionViewModel? study = null;
        void Leave()
        {
            study!.Interrupt();
            shell.GoTo(from);
        }
        study = new StudySessionViewModel(session, _sessions, _time, (item, activeRecall) => ItemPage(item, activeRecall, Leave), () => shell.GoTo(from), shell.ToggleFullScreen, arrive => shell.Depart(arrive))
        {
            Relearn = RelearnRules.Of(_machine?.Current ?? new MachinePreferences()),
        };
        // Commencée une fois affichée : la séance gardée d'avant ne se remplace pas pour rien.
        shell.GoTo(new NavigationItem("seance", SessionText.Session, Icons.Calendar, int.MaxValue, study), study.Begin);
    }

    /// <summary>La page d'un élément de séance ; « Retour » quitte la séance, gardée pour être reprise.</summary>
    private SheetEditorViewModel Editor(OpenedSheet sheet) => new(sheet, _editing, _sheets, _environment);

    private object ItemPage(SessionItem item, bool activeRecall, Action leave)
    {
        if (item.Comparison)
        {
            var group = item.Group ?? string.Empty;
            var confusables = Confusables;
            var comparison = new ConfusableComparisonViewModel(group, () => confusables?.Compare(group) ?? Outcome.Refused<ConfusableComparison>(ConfusablesText.DialogTitle), leave);
            comparison.LoadCommand.Execute(null);
            return comparison;
        }
        if (item.Kind == ItemKind.Sheet)
        {
            var sheet = SheetPage(item.Id, leave, revising: true, () => activeRecall, inSession: true);
            sheet.LoadCommand.Execute(null);
            return sheet;
        }
        var passage = new PassagePageViewModel(_sheets, Bar, item.Id, item.SheetId, activeRecall, leave, OpenSheet);
        passage.LoadCommand.Execute(null);
        return passage;
    }

    /// <summary>Le rappel actif est choisi dans les réglages du coffre ouvert.</summary>
    private bool ActiveRecall() => _settings?.Get() is { Succeeded: true } preferences && preferences.Value.ActiveRecall;

    private ReviewBarViewModel Bar(ItemKind kind, string id, ReviewState state) => new(_reviews, _reminders, _sheets, _time, kind, id, state);
}
