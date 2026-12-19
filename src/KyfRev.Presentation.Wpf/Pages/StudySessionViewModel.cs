using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Une page qui porte la barre de révision d'un élément, une fois l'élément lu.</summary>
public interface IReviewPage : INotifyPropertyChanged
{
    /// <summary>La barre de révision ; rien tant que l'élément n'est pas lu.</summary>
    ReviewBarViewModel? Review { get; }
}

/// <summary>
/// La séance d'étude, repensée comme le demande le plan (J6) : les éléments du jour se suivent,
/// la progression est visible, « Suivant » (ou « Passer » tant que rien n'a été fait) mène au
/// suivant (Ctrl+→), le mode plein écran est à un clic (F11). La séance est gardée à chaque pas :
/// interrompue (vue quittée, application fermée), elle se reprend le même jour. Le bilan de fin
/// donne le temps passé, les éléments faits, reportés et restants.
/// </summary>
public sealed partial class StudySessionViewModel : ObservableObject, ILeaving
{
    private readonly IStudySessionStore _store;
    private readonly TimeProvider _time;
    private readonly Func<SessionItem, bool, object> _page;
    private readonly Action _leave;
    private readonly Action _toggleFullScreen;
    private readonly Action<Action> _depart;
    private StudySession _session;
    private DateTimeOffset _since;
    private ReviewBarViewModel? _bar;

    /// <summary>
    /// La séance <paramref name="session"/> ; <paramref name="page"/> ouvre la page d'un élément,
    /// <paramref name="leave"/> ramène à la vue d'où la séance a été lancée. Passer d'un élément à l'autre quitte sa page par
    /// <paramref name="depart"/>, qui change la page quand on peut la quitter (<see cref="ShellViewModel.Depart"/>) ; rien : tout
    /// de suite.
    /// </summary>
    public StudySessionViewModel(StudySession session, IStudySessionStore store, TimeProvider time, Func<SessionItem, bool, object> page, Action leave, Action toggleFullScreen, Action<Action>? depart = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(leave);
        ArgumentNullException.ThrowIfNull(toggleFullScreen);
        _session = session;
        _store = store;
        _time = time;
        _page = page;
        _leave = leave;
        _toggleFullScreen = toggleFullScreen;
        _depart = depart ?? (arrive => arrive());
        _since = time.GetUtcNow();
        Summary = string.Empty;
        Duration = string.Empty;
        RelearnSummary = string.Empty;
    }

    /// <summary>
    /// La séance commence, une fois sa vue affichée : le premier élément, ou, pour une séance reprise à sa fin, ses oublis à
    /// revoir ou le bilan ; la séance est gardée dès lors. Rien ne se garde d'une séance qui ne s'affiche pas : celle d'avant
    /// reste à reprendre.
    /// </summary>
    public void Begin()
    {
        _since = _time.GetUtcNow();
        if (_session.Position < Total)
        {
            ShowCurrent();
        }
        else if (!_session.ToRelearn.IsDefaultOrEmpty)
        {
            ShowRelearn();
        }
        else
        {
            Finish();
        }
    }

    /// <summary>
    /// Réapprendre dans la séance (rangée 32C) : après « J'avais oublié », l'élément revient en fin de séance ; rien ne revient
    /// tant que la séance ne le reçoit pas. Le second passage ne touche pas au calendrier.
    /// </summary>
    public RelearnRules Relearn { get; init; } = RelearnRules.Off;

    /// <summary>La fin de la séance : les oublis reviennent, un à un.</summary>
    public bool IsRelearning => !IsFinished && _session.Position >= Total;

    /// <summary>Des oublis attendent la fin de la séance : la barre le dit.</summary>
    public bool HasToRelearn => !IsRelearning && !IsFinished && !_session.ToRelearn.IsDefaultOrEmpty;

    /// <summary>« 2 à revoir en fin de séance ».</summary>
    public string ToRelearnLabel => RelearnText.ToRelearnOf(_session.ToRelearn.Length);

    /// <summary>« 2 à revoir à la fin », à l'étroit.</summary>
    public string ToRelearnShort => RelearnText.ToRelearnShortOf(_session.ToRelearn.Length);

    /// <summary>« 9 éléments faits », sous la barre, en fin de séance.</summary>
    public string DoneLabel => RelearnText.DoneOf(_session.Done);

    /// <summary>« Passer » ou « Suivant » se montrent : pas en fin de séance, où l'on retrouve ou revoit.</summary>
    public bool ShowsSkip => !IsRelearning;

    /// <summary>« Routage dynamique · 2 sur 3 » : l'élément vient avec son groupe de notions à ne pas confondre (rangée 33E).</summary>
    public string? GroupLabel => GroupPosition() is { } at ? ConfusablesText.PositionOf(at.Group, at.Position, at.Total) : null;

    /// <summary>« Groupe Routage dynamique, notion 2 sur 3 », pour le lecteur d'écran.</summary>
    public string? GroupName => GroupPosition() is { } at ? ConfusablesText.PositionNameOf(at.Group, at.Position, at.Total) : null;

    /// <summary>L'élément vient avec son groupe.</summary>
    public bool HasGroup => GroupLabel is not null;

    /// <summary>« 2 oublis revus en fin de séance, retrouvés au second passage. », au bilan ; vide sans oubli revu.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRelearnSummary))]
    public partial string RelearnSummary { get; private set; }

    /// <summary>Le bilan dit ce que sont devenus les oublis revus.</summary>
    public bool HasRelearnSummary => RelearnSummary.Length > 0;

    /// <summary>
    /// Ce que fait le raccourci de Valider quand la fiche n'a rien à valider : « Je l'ai retrouvé » au second passage,
    /// « Continuer » pour une notion venue sans compter ou la comparaison d'un groupe ; rien sinon.
    /// </summary>
    public System.Windows.Input.ICommand? PrimaryCommand =>
        IsRelearning ? FoundCommand
        : IsRunning && CurrentItem is { } item && (item.Companion || item.Comparison) ? NextCommand
        : null;

    /// <summary>L'élément en cours ; rien en fin de séance ou une fois terminée.</summary>
    private SessionItem? CurrentItem => _session.Position < Total ? _session.Items[_session.Position] : null;

    /// <summary>L'oubli revu en ce moment ; rien hors de la fin de séance.</summary>
    private RelearnItem? CurrentRelearn => IsRelearning && !_session.ToRelearn.IsDefaultOrEmpty ? _session.ToRelearn[0] : null;

    /// <summary>« Je l'ai retrouvé » : l'oubli ne revient plus ; le calendrier ne change pas.</summary>
    [RelayCommand(CanExecute = nameof(IsRelearning))]
    private void Found() => _depart(() => AfterRelearn(found: true, again: false));

    /// <summary>« Encore à revoir » : l'oubli revient une fois de plus, s'il le peut encore ; le calendrier ne change pas.</summary>
    [RelayCommand(CanExecute = nameof(IsRelearning))]
    private void Again() => _depart(() => AfterRelearn(found: false, again: true));

    /// <summary>Le second passage est fait : l'oubli suivant, ou le bilan.</summary>
    private void AfterRelearn(bool found, bool again)
    {
        if (CurrentRelearn is not { } entry)
        {
            return;
        }
        var rest = _session.ToRelearn.RemoveAt(0);
        if (again && entry.Returns < Relearn.Returns)
        {
            rest = rest.Add(entry with { Returns = entry.Returns + 1 });
        }
        _session = _session with
        {
            ToRelearn = rest,
            RelearnDone = _session.RelearnDone + 1,
            Found = _session.Found + (found ? 1 : 0),
        };
        if (rest.IsEmpty)
        {
            Finish();
        }
        else
        {
            ShowRelearn();
        }
    }

    /// <summary>Le groupe de l'élément en cours, et sa place parmi les éléments du groupe qui se suivent.</summary>
    private (string Group, int Position, int Total)? GroupPosition()
    {
        if (CurrentItem is not { Group: { } group })
        {
            return null;
        }
        var first = _session.Position;
        while (first > 0 && _session.Items[first - 1] is { Comparison: false } previous && previous.Group == group)
        {
            first--;
        }
        var last = _session.Position;
        while (last + 1 < Total && _session.Items[last + 1] is { Comparison: false } next && next.Group == group)
        {
            last++;
        }
        var total = last - first + 1;
        return CurrentItem.Comparison ? (group, total - 1, total - 1) : (group, _session.Position - first + 1, total);
    }

    /// <summary>La séance telle qu'elle est gardée.</summary>
    public StudySession Session => _session;

    /// <summary>Le temps laissé, après une validation, avant que la séance passe seule à l'élément suivant (rangée 27A).</summary>
    public static readonly TimeSpan AdvanceDelay = TimeSpan.FromSeconds(1.5);

    /// <summary>Ce qui fait patienter <see cref="AdvanceDelay"/> ; les essais le remplacent pour décider du moment.</summary>
    public Func<TimeSpan, CancellationToken, Task> Wait { get; set; } = (delay, token) => Task.Delay(delay, token);

    /// <summary>L'attente avant l'élément suivant, tant qu'elle court ; rien sinon.</summary>
    private CancellationTokenSource? _advance;

    /// <summary>
    /// La révision vient d'être validée : la séance passera seule à l'élément suivant dans <see cref="AdvanceDelay"/>, à
    /// moins qu'on ne reste (Échap, un clic ou la molette dans la fiche).
    /// </summary>
    [ObservableProperty]
    public partial bool IsAdvancing { get; private set; }

    /// <summary>Reste sur l'élément validé : la séance n'avance plus seule ; « Suivant » y mène quand on veut.</summary>
    [RelayCommand]
    private void Stay() => StopAdvance();

    private void StartAdvance()
    {
        StopAdvance();
        var advance = new CancellationTokenSource();
        _advance = advance;
        IsAdvancing = true;
        _bar?.IsAdvancing = true;
        _ = AdvanceAsync(advance);
    }

    private async Task AdvanceAsync(CancellationTokenSource advance)
    {
        // L'attente annulée ne lève rien ici : seul compte qu'elle ait été annulée ou non.
        await Task.WhenAny(Wait(AdvanceDelay, advance.Token)).ConfigureAwait(true);
        if (advance.IsCancellationRequested || !ReferenceEquals(_advance, advance))
        {
            return;
        }
        StopAdvance();
        if (NextCommand.CanExecute(null))
        {
            NextCommand.Execute(null);
        }
    }

    private void StopAdvance()
    {
        if (_advance is { } advance)
        {
            _advance = null;
            advance.Cancel();
            advance.Dispose();
        }
        IsAdvancing = false;
        _bar?.IsAdvancing = false;
    }

    /// <summary>La page de l'élément en cours ; rien une fois la séance terminée.</summary>
    [ObservableProperty]
    public partial object? Current { get; private set; }

    /// <summary>Quelque chose a été fait sur l'élément en cours (validé, reporté…).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NextLabel), nameof(IsWaiting))]
    public partial bool HasActed { get; private set; }

    /// <summary>Rien n'a encore été fait sur l'élément en cours : il peut être passé.</summary>
    public bool IsWaiting => !HasActed;

    /// <summary>La séance est terminée : le bilan est affiché.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRunning))]
    public partial bool IsFinished { get; private set; }

    /// <summary>La séance est en cours.</summary>
    public bool IsRunning => !IsFinished;

    /// <summary>« Séance : 3 / 12 » ; en fin de séance, « Pour finir : à revoir · 1 / 2 ».</summary>
    public string ProgressLabel => IsRelearning
        ? RelearnText.FinalProgressOf(_session.RelearnDone + 1, _session.RelearnDone + _session.ToRelearn.Length)
        : SessionText.ProgressOf(Math.Min(_session.Position + 1, Total), Total);

    /// <summary>« Progression de la séance : élément 3 sur 12 ».</summary>
    public string ProgressName => IsRelearning
        ? RelearnText.FinalProgressNameOf(_session.RelearnDone + 1, _session.RelearnDone + _session.ToRelearn.Length)
        : SessionText.ProgressNameOf(Math.Min(_session.Position + 1, Total), Total);

    /// <summary>Part de la séance déjà parcourue (de 0 à 1).</summary>
    public double Progress => Total == 0 ? 1 : (double)Math.Min(_session.Position, Total) / Total;

    /// <summary>« Suivant » une fois l'élément traité, « Passer » sinon.</summary>
    public string NextLabel => HasActed ? SessionText.Next : SessionText.Skip;

    /// <summary>« 12 éléments passés en revue. ».</summary>
    [ObservableProperty]
    public partial string Summary { get; private set; }

    /// <summary>La durée de la séance, « 12 min 30 s ».</summary>
    [ObservableProperty]
    public partial string Duration { get; private set; }

    /// <summary>Les éléments faits.</summary>
    public int DoneCount => _session.Done;

    /// <summary>Les éléments reportés.</summary>
    public int PostponedCount => _session.Postponed;

    /// <summary>Les éléments restants : ceux qui ont été passés et ceux que la séance n'a pas atteints.</summary>
    public int RemainingCount => _session.Skipped + _session.Remaining;

    private int Total => _session.Items.Length;

    /// <summary>
    /// La séance est quittée sans être terminée (Retour, autre vue) : elle est gardée avec le
    /// temps passé, pour être reprise.
    /// </summary>
    public void Interrupt()
    {
        StopAdvance();
        if (!IsFinished)
        {
            Keep();
        }
    }

    /// <summary>
    /// Avant que le coffre se verrouille : ce qui s'écrit sur l'élément en cours s'enregistre, puis la séance est gardée
    /// pour être reprise. Faux si ce qui s'écrit n'a pas pu être enregistré.
    /// </summary>
    public async Task<bool> LeaveAsync()
    {
        if (Current is ILeaving item && !await item.LeaveAsync().ConfigureAwait(true))
        {
            return false;
        }
        Interrupt();
        return true;
    }

    /// <summary>Ce que l'élément en cours garde à enregistrer : la séance elle-même se garde toujours.</summary>
    public IReadOnlyList<Unsaved> Unsaved => Current is ILeaving item ? item.Unsaved : [];

    /// <inheritdoc/>
    public void ReturnTo(Unsaved item) => (Current as ILeaving)?.ReturnTo(item);

    /// <inheritdoc/>
    public Task<Unsaved?> LetGoAsync(Unsaved item) => Current is ILeaving current ? current.LetGoAsync(item) : Task.FromResult<Unsaved?>(null);

    /// <summary>
    /// Élément suivant (ou passer celui-ci) ; après le dernier, les oublis à revoir, puis le bilan. En fin de séance, l'oubli
    /// en cours est laissé, sans revenir. Rien ne compte tant que la page de l'élément n'est pas quittée.
    /// </summary>
    [RelayCommand(CanExecute = nameof(IsRunning))]
    private void Next()
    {
        _depart(() =>
        {
            StopAdvance();
            if (IsRelearning)
            {
                AfterRelearn(found: false, again: false);
                return;
            }
            Record();
            _session = _session with { Position = _session.Position + 1 };
            if (_session.Position < Total)
            {
                ShowCurrent();
            }
            else if (!_session.ToRelearn.IsDefaultOrEmpty)
            {
                ShowRelearn();
            }
            else
            {
                Finish();
            }
        });
    }

    /// <summary>Termine la séance tout de suite ; ce qui n'a pas été vu reste à faire. Rien ne compte tant que la page de l'élément n'est pas quittée.</summary>
    [RelayCommand(CanExecute = nameof(IsRunning))]
    private void End()
    {
        _depart(() =>
        {
            StopAdvance();
            if (HasActed && !IsRelearning)
            {
                Record();
                _session = _session with { Position = _session.Position + 1 };
            }
            Finish();
        });
    }

    /// <summary>Revient à la vue d'où la séance a été lancée.</summary>
    [RelayCommand]
    private void Leave()
    {
        Interrupt();
        _leave();
    }

    /// <summary>Mode révision plein écran, ou retour à la fenêtre.</summary>
    [RelayCommand]
    private void ToggleFullScreen() => _toggleFullScreen();

    /// <summary>Ce qu'il est advenu de l'élément en cours ; une notion venue sans compter, ou une comparaison, ne compte pas.</summary>
    private void Record()
    {
        if (CurrentItem is { Companion: true } or { Comparison: true })
        {
            return;
        }
        _session = (_bar?.LastAction ?? ReviewAction.None) switch
        {
            ReviewAction.Validated or ReviewAction.Restarted or ReviewAction.Archived => _session with { Done = _session.Done + 1 },
            ReviewAction.Postponed or ReviewAction.Suspended or ReviewAction.MadeNote => _session with { Postponed = _session.Postponed + 1 },
            _ => _session with { Skipped = _session.Skipped + 1 },
        };
    }

    private void ShowCurrent() => Show(_session.Items[_session.Position]);

    /// <summary>L'oubli qui revient en fin de séance, de nouveau masqué.</summary>
    private void ShowRelearn() => Show(_session.ToRelearn[0].Item);

    private void Show(SessionItem item)
    {
        Watch(null);
        HasActed = false;
        var page = _page(item, _session.ActiveRecall);
        if (IsRelearning && page is SheetPageViewModel sheet)
        {
            sheet.Holes.IsSecondPass = true;
        }
        if (page is ConfusableComparisonViewModel comparison)
        {
            comparison.Continue = NextCommand;
        }
        if (page is IReviewPage reviewPage)
        {
            reviewPage.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(IReviewPage.Review) && ReferenceEquals(Current, reviewPage))
                {
                    Watch(reviewPage.Review);
                }
            };
        }
        Current = page;
        if (page is IReviewPage shown)
        {
            // Après Current : une barre arrivée entre l'abonnement et ici serait sinon ignorée par l'abonnement.
            Watch(shown.Review);
        }
        NotifyProgress();
        Keep();
    }

    /// <summary>Ce que dit la barre de séance a changé.</summary>
    private void NotifyProgress()
    {
        OnPropertyChanged(nameof(ProgressLabel));
        OnPropertyChanged(nameof(ProgressName));
        OnPropertyChanged(nameof(Progress));
        OnPropertyChanged(nameof(IsRelearning));
        OnPropertyChanged(nameof(ShowsSkip));
        OnPropertyChanged(nameof(HasToRelearn));
        OnPropertyChanged(nameof(ToRelearnLabel));
        OnPropertyChanged(nameof(ToRelearnShort));
        OnPropertyChanged(nameof(DoneLabel));
        OnPropertyChanged(nameof(GroupLabel));
        OnPropertyChanged(nameof(GroupName));
        OnPropertyChanged(nameof(HasGroup));
        OnPropertyChanged(nameof(PrimaryCommand));
        FoundCommand.NotifyCanExecuteChanged();
        AgainCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Suit la barre de révision de l'élément en cours.</summary>
    private void Watch(ReviewBarViewModel? bar)
    {
        _bar?.PropertyChanged -= OnBarChanged;
        _bar = bar;
        _bar?.PropertyChanged += OnBarChanged;
        if (bar is not null)
        {
            // Après la validation, le bouton de « Valider » mène à la suite, au même endroit.
            // Ce que la bande montre d'abord, puis où mène la suite : la barre est prête quand elle est d'une séance.
            bar.Pass = PassOf(CurrentItem);
            bar.RelearnLater = !IsRelearning && CurrentItem is { } item && _session.ToRelearn.Any(entry => entry.Item == item.Plain);
            bar.NextName = _session.Position + 1 < Total || !_session.ToRelearn.IsDefaultOrEmpty ? SessionText.NextSheet : SessionText.ToSummary;
            bar.GoNext = NextCommand;
        }
    }

    /// <summary>Ce que la bande montre à la place de la révision : le second passage, ou une notion venue sans compter.</summary>
    private SessionPass? PassOf(SessionItem? item)
    {
        if (CurrentRelearn is { } entry)
        {
            return new SessionPass(RelearnText.SecondPassTitle, RelearnText.SecondPassDetail, RelearnText.Found, FoundCommand,
                RelearnText.Again, AgainCommand, entry.Returns < Relearn.Returns ? RelearnText.AgainHelp : RelearnText.AgainLastHelp);
        }
        return item is { Companion: true, Group: { } group }
            ? new SessionPass(ConfusablesText.CompanionTitleOf(group), ConfusablesText.CompanionDetail, ConfusablesText.Continue, NextCommand) { Leads = true }
            : null;
    }

    /// <summary>
    /// « J'avais oublié » sur un élément de la séance : il revient en fin de séance, une fois les autres faits, si le réglage le
    /// veut et que le plafond de la séance n'est pas atteint (les plus anciens oublis d'abord). Le calendrier n'en sait rien.
    /// </summary>
    private void Remember(ReviewBarViewModel bar)
    {
        if (!Relearn.Enabled || IsRelearning || CurrentItem is not { Companion: false, Comparison: false } item
            || _session.Relearned >= Relearn.Maximum || _session.ToRelearn.Any(entry => entry.Item == item.Plain))
        {
            return;
        }
        _session = _session with { ToRelearn = _session.ToRelearn.Add(new RelearnItem(item.Plain, 1)), Relearned = _session.Relearned + 1 };
        bar.RelearnLater = true;
        bar.NextName = SessionText.NextSheet;
        NotifyProgress();
        Keep();
    }

    private void OnBarChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ReviewBarViewModel.LastAction))
        {
            HasActed = _bar is { LastAction: not ReviewAction.None };
            if (_bar is { LastAction: ReviewAction.Validated, WasForgotten: true } forgot)
            {
                Remember(forgot);
            }
            // Validée (ou oubliée) : la suite vient seule ; une autre action laisse choisir.
            if (_bar is { LastAction: ReviewAction.Validated })
            {
                StartAdvance();
            }
            else
            {
                StopAdvance();
            }
        }
    }

    /// <summary>Garde la séance, avec le temps passé jusqu'ici.</summary>
    private void Keep()
    {
        var now = _time.GetUtcNow();
        _session = _session with { Elapsed = _session.Elapsed + (now - _since) };
        _since = now;
        _store.Save(_session);
    }

    private void Finish()
    {
        StopAdvance();
        Keep();
        Watch(null);
        _store.Forget();
        var reviewed = _session.Done + _session.Postponed + _session.Skipped;
        Summary = Dates.Plural(reviewed, SessionText.ReviewedOneOf, SessionText.ReviewedManyOf);
        RelearnSummary = _session.RelearnDone > 0 ? RelearnText.SummaryOf(_session.Relearned, _session.Found) : string.Empty;
        var elapsed = _session.Elapsed;
        Duration = elapsed.TotalMinutes >= 1
            ? SessionText.MinutesSecondsOf((int)elapsed.TotalMinutes, elapsed.Seconds)
            : SessionText.SecondsOf(elapsed.Seconds);
        Current = null;
        IsFinished = true;
        OnPropertyChanged(nameof(DoneCount));
        OnPropertyChanged(nameof(PostponedCount));
        OnPropertyChanged(nameof(RemainingCount));
        NotifyProgress();
        NextCommand.NotifyCanExecuteChanged();
        EndCommand.NotifyCanExecuteChanged();
    }
}
