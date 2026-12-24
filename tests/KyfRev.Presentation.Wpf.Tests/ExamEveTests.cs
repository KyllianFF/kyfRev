using KyfRev.Application.Model;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// La veille d'un examen, sans fenêtre : ce que disent la barre de révision, la ligne d'Aujourd'hui, celle de l'examen et le
/// menu. Les vues sont dans <c>ExamEveViewTests</c>.
/// </summary>
[TestClass]
public sealed class ExamEveTests
{
    private const string Archived = "Fiche archivée le lundi 26 octobre · 1 cycle(s) terminé(s) · ";

    [TestMethod]
    public async Task The_last_step_says_when_the_sheet_comes_back()
    {
        using var vault = new EveVault();
        var bar = await vault.BarAtLastStepAsync();

        await bar.ValidateCommand.ExecuteAsync(null);

        Assert.AreEqual("J30 validée : cycle terminé. La fiche est archivée ; elle reviendra le mercredi 9 décembre, veille de l'examen.", bar.Message);
        Assert.AreEqual(Archived + "à revoir le mercredi 9 décembre, veille de l'examen", bar.ArchivedStatus);
        Assert.AreEqual((true, false, false, false), (bar.ShowsArchivedActions, bar.IsEveDue, bar.CanValidate, bar.ShowsCycle), "prévue, elle n'est pas encore à faire");
        Assert.IsTrue(bar.Steps.All(step => step.IsDone));
    }

    [TestMethod]
    public async Task Without_an_exam_the_last_step_says_what_it_said_before()
    {
        using var vault = new EveVault(exam: false);
        var bar = await vault.BarAtLastStepAsync();

        await bar.ValidateCommand.ExecuteAsync(null);

        Assert.AreEqual("J30 validée : cycle terminé. La fiche est archivée ; un rappel de consolidation viendra dans deux mois.", bar.Message);
        Assert.AreEqual(Archived + "prochain rappel possible à partir du samedi 26 décembre", bar.ArchivedStatus);
    }

    [TestMethod]
    public async Task On_the_eve_the_bar_offers_to_review_and_nothing_that_touches_the_cycle()
    {
        using var vault = new EveVault();
        var bar = await vault.BarOnAsync(EveVault.Eve);

        Assert.AreEqual("Veille d'examen", bar.StatusTitle);
        Assert.AreEqual("prévue aujourd'hui · Concours blanc", bar.StatusDetail);
        Assert.AreEqual(("Veille", " · aujourd'hui"), (bar.CompactStep, bar.CompactDue));
        Assert.AreEqual(("Valider la révision", "Valider"), (bar.ValidateLabel, bar.ValidateShortLabel));
        Assert.AreEqual("La révision compte, et l'oubli est noté. La fiche reste archivée.", bar.ForgotHelp);
        Assert.AreEqual((true, true, true, true), (bar.IsEveDue, bar.ShowsCycle, bar.ShowsActiveActions, bar.CanValidate));
        Assert.AreEqual((true, true, true), (bar.CanForget, bar.ForgotShown, bar.ValidateShown));
        Assert.AreEqual((false, false, false, false), (bar.ShowsCycleActions, bar.ShowsMakeNote, bar.ShowsArchive, bar.ShowsArchivedActions));
        Assert.IsFalse(bar.CanAntedate, "la veille même, aucun jour d'avant n'est permis");
        Assert.AreEqual("Veille : étape attendue, prévue mer. 9 déc.", bar.Steps[^1].Description);
        Assert.IsTrue(bar.Steps[^1].IsCurrent);

        await bar.ValidateCommand.ExecuteAsync(null);

        Assert.AreEqual("Révision de la veille enregistrée. La fiche reste archivée.", bar.Message);
        Assert.IsTrue(bar.ShowsToast);
        Assert.AreEqual((true, false, true), (bar.IsArchived, bar.IsEveDue, bar.ShowsArchivedActions));
        Assert.AreEqual("Veille : validée le mer. 9 déc.", bar.Steps[^1].Description);
        Assert.IsEmpty(vault.App.Reminders.Dashboard().Value.Today);
    }

    [TestMethod]
    public async Task Forgetting_on_the_eve_notes_it_and_restarts_nothing()
    {
        using var vault = new EveVault();
        var bar = await vault.BarOnAsync(EveVault.Eve);

        await bar.ForgotCommand.ExecuteAsync(null);

        Assert.AreEqual("Oubli noté. La fiche reste archivée ; vous pouvez la reprendre à J0.", bar.Message);
        Assert.AreEqual((ReviewStatus.Archived, false), (bar.State.Status, bar.IsEveDue));
        Assert.IsEmpty(vault.App.Reminders.Dashboard().Value.Today);
        Assert.AreEqual("La révision compte, et l'étape recule d'un cran au lieu d'avancer.", bar.ForgotHelp);
    }

    /// <summary>
    /// En séance, un second clic au même endroit mène à la suite, comme pour une fiche qui garde son cycle : il ne remet pas
    /// en révision la fiche que le premier vient de laisser archivée.
    /// </summary>
    [TestMethod]
    [DataRow(true, false, true, "Veille validée", "la fiche reste archivée")]
    [DataRow(true, true, true, "Veille : oubli noté", "la fiche reste archivée")]
    [DataRow(false, false, true, "J30 validée", "revient le mer. 9 déc., veille de l'examen")]
    [DataRow(false, false, false, "J30 validée", "cycle terminé, fiche archivée")]
    public async Task In_a_session_a_second_click_leads_on_and_restarts_nothing(bool eve, bool forgets, bool exam, string title, string detail)
    {
        using var vault = new EveVault(exam);
        if (eve)
        {
            vault.GoTo(EveVault.Eve);
        }
        else
        {
            await vault.BarAtLastStepAsync();
        }
        var (session, first) = await vault.SessionAsync();
        var bar = first.Review!;

        await (forgets ? bar.ForgotCommand : bar.ValidateCommand).ExecuteAsync(null);

        Assert.IsTrue(bar.IsArchived);
        var history = vault.HistoryText();
        Assert.AreSame(session.NextCommand, AtTheSamePlace(bar), "la suite prend la place de « Valider »");
        Assert.AreEqual(SessionText.NextSheet + "…", bar.DoneLabel);
        Assert.AreEqual((true, false, false), (bar.ShowsNextButton, bar.ShowsDoneText, bar.ShowsArchivedActions));
        Assert.AreEqual(((bool?)false, (bool?)false), (bar.ValidateShown, bar.ForgotShown), "rien ne glisse sous la souris");
        Assert.AreEqual((title, detail), (bar.StatusTitle, bar.StatusDetail));
        Assert.AreEqual((true, true, false), (bar.ShowsCycle, bar.HasMessage, bar.ShowsToast), "la bande le dit sur ses deux lignes : pas de message en double");
        Assert.AreEqual(!eve, bar.KeepsPostponePlace, "« Reporter » garde la place qu'il avait");

        AtTheSamePlace(bar)!.Execute(null);

        Assert.AreEqual((1, 1), (session.Session.Position, session.Session.Done));
        Assert.AreEqual(history, vault.HistoryText(), "rien ne redémarre");

        // Relue, la fiche n'a plus rien à enchaîner : elle retrouve ce qu'a une fiche archivée.
        await first.LoadCommand.ExecuteAsync(null);
        Assert.AreEqual((false, true), (first.Review!.ShowsNextButton, first.Review.ShowsArchivedActions));
    }

    [TestMethod]
    public async Task In_a_session_the_last_step_of_a_passage_says_it_is_archived()
    {
        using var vault = new EveVault();
        var passage = vault.App.Annotations.Create(vault.SheetId, new Anchor("vers", string.Empty, string.Empty, 0, 4, [], 1, "sha256:aa"), null).Value;
        var bar = vault.LastStepOf(passage);
        bar.GoNext = new CommunityToolkit.Mvvm.Input.RelayCommand(() => { });

        await bar.ValidateCommand.ExecuteAsync(null);

        Assert.AreEqual(("J30 validée", "cycle terminé, passage archivé"), (bar.StatusTitle, bar.StatusDetail));
        Assert.AreEqual((true, false, false), (bar.ShowsNextButton, bar.ShowsArchivedActions, bar.ShowsToast));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Outside_a_session_a_double_click_does_not_restart_the_sheet(bool eve)
    {
        using var vault = new EveVault();
        var bar = eve ? await vault.BarOnAsync(EveVault.Eve) : await vault.BarAtLastStepAsync();
        Assert.IsFalse(bar.IgnoresClick(2), "rien n'a encore été fait");

        await bar.ValidateCommand.ExecuteAsync(null);

        Assert.AreEqual((true, false), (bar.ShowsArchivedActions, bar.ShowsNextButton), "la bande reste ce qu'elle était");
        Assert.AreEqual((false, true, true), (bar.IgnoresClick(1), bar.IgnoresClick(2), bar.IgnoresClick(3)));

        await bar.ToggleRemindersCommand.ExecuteAsync(null);
        Assert.IsFalse(bar.IgnoresClick(2), "une autre action a suivi");
    }

    [TestMethod]
    public async Task On_the_day_of_the_exam_the_eve_can_be_dated_the_day_before()
    {
        using var vault = new EveVault();
        var bar = await vault.BarOnAsync(EveVault.Eve.AddDays(1));

        Assert.AreEqual("en retard de 1 j (prévue mer. 9 déc.) · Concours blanc", bar.StatusDetail);
        Assert.IsTrue(bar.IsLate);
        Assert.IsTrue(bar.CanAntedate);
        bar.ChooseValidationDayCommand.Execute(null);
        Assert.AreEqual((EveVault.Eve, EveVault.Eve, EveVault.Eve.AddDays(1)), (bar.ChosenDay, bar.EarliestDay, bar.LatestDay));

        await bar.ConfirmDayCommand.ExecuteAsync(null);

        Assert.IsFalse(bar.IsConfirming, "la veille n'est pas en avance");
        Assert.AreEqual("Révision de la veille enregistrée. La fiche reste archivée.", bar.Message);
        Assert.AreEqual("Veille : validée le mer. 9 déc.", bar.Steps[^1].Description);
    }

    [TestMethod]
    public async Task Restarting_on_the_eve_does_not_speak_of_a_cycle_to_interrupt()
    {
        using var vault = new EveVault();
        var bar = await vault.BarOnAsync(EveVault.Eve);

        bar.RequestRestartCommand.Execute(null);
        Assert.AreEqual("Recommencer à J0 ?", bar.ConfirmTitle);
        Assert.AreEqual(ReviewText.EntirelyMessage, bar.ConfirmMessage);
        await bar.AnswerCommand.ExecuteAsync(true);

        Assert.AreEqual((true, "J1"), (bar.ShowsCycleActions, bar.State.Step));
    }

    [TestMethod]
    public async Task Out_of_the_reminders_the_eve_goes_away_and_comes_back_with_them()
    {
        using var vault = new EveVault();
        var bar = await vault.BarOnAsync(EveVault.Eve.AddDays(-1));

        await bar.ToggleRemindersCommand.ExecuteAsync(null);
        Assert.AreEqual(Archived + "exclue des rappels", bar.ArchivedStatus);
        await bar.ToggleRemindersCommand.ExecuteAsync(null);
        Assert.AreEqual(Archived + "à revoir le mercredi 9 décembre, veille de l'examen", bar.ArchivedStatus);
    }

    [TestMethod]
    public async Task A_sheet_opened_on_the_eve_goes_to_its_review_as_a_due_one_does()
    {
        using var vault = new EveVault();
        vault.GoTo(EveVault.Eve.AddDays(-1));
        var early = vault.SheetPage();
        early.RevisesIfDue = true;
        await early.LoadCommand.ExecuteAsync(null);
        Assert.IsFalse(early.IsRevising);
        Assert.AreEqual((true, false), (early.MenuTarget!.IsArchived, early.MenuTarget.IsEveDue));

        vault.GoTo(EveVault.Eve);
        var page = vault.SheetPage();
        page.RevisesIfDue = true;
        await page.LoadCommand.ExecuteAsync(null);
        Assert.IsTrue(page.IsRevising);
        Assert.AreEqual((true, true), (page.MenuTarget!.IsArchived, page.MenuTarget.IsEveDue));
    }

    [TestMethod]
    public void The_line_of_the_day_names_the_exam_and_cannot_be_moved()
    {
        using var vault = new EveVault();
        vault.GoTo(EveVault.Eve.AddDays(-1));
        var coming = new DueItemRow(vault.App.Reminders.Dashboard().Value.Upcoming.Single(), activeRecall: true, showDueDate: true);

        Assert.AreEqual("Fiche · Poésie · veille de l'examen « Concours blanc » · dernière révision lun. 26 oct.", coming.Meta);
        Assert.AreEqual(("Veille", "mer. 9 déc.", false), (coming.Step, coming.DueDate, coming.CanMove));
        var target = coming.TargetOn(EveVault.Eve.AddDays(-1));
        Assert.AreEqual((true, false, (bool?)false, "Poésie"), (target.IsArchived, target.IsEveDue, target.IsExcludedFromReminders, target.Folder));
        Assert.IsTrue(coming.TargetOn(EveVault.Eve).IsEveDue);
        Assert.IsFalse(coming.TargetOn(null).IsEveDue);

        var active = new DueItemRow(coming.Item with { ExamName = null, Step = "J7" }, activeRecall: true, showDueDate: true);
        Assert.AreEqual("Fiche · Poésie · cycle 1 · dernière révision lun. 26 oct.", active.Meta);
        Assert.IsTrue(active.CanMove);
        Assert.AreEqual((false, false, (bool?)null), (active.TargetOn(EveVault.Eve).IsArchived, active.TargetOn(EveVault.Eve).IsEveDue, active.TargetOn(EveVault.Eve).IsExcludedFromReminders));
        Assert.IsGreaterThan(DashboardPageViewModel.StepValue("J365"), DashboardPageViewModel.StepValue(coming.Step), "au tri par étape, après toutes");
    }

    [TestMethod]
    [DataRow(1, 1, " · 1 fiche terminée, à revoir la veille")]
    [DataRow(3, 3, " · 3 fiches terminées, à revoir la veille")]
    [DataRow(3, 4, " · 3 fiches terminées, à revoir la veille · 1 fiche archivée")]
    [DataRow(1, 3, " · 1 fiche terminée, à revoir la veille · 2 fiches archivées")]
    [DataRow(0, 2, " · 2 fiches archivées")]
    [DataRow(0, 0, "")]
    public void The_line_of_an_exam_says_how_many_sheets_come_back(int eve, int archived, string note)
    {
        var exam = new UpcomingExam("Poésie", "Concours blanc", EveVault.Eve.AddDays(1), 10, 5, 2) { EveReviews = eve, Archived = archived };

        Assert.AreEqual(note, new ExamRow(exam).ArchivedNote);
        Assert.AreEqual(string.Empty, new ExamRow(exam with { DaysLeft = 0 }).ArchivedNote);
    }

    /// <summary>Ce qu'un clic déclenche à la place de « Valider ».</summary>
    private static System.Windows.Input.ICommand? AtTheSamePlace(ReviewBarViewModel bar) =>
        bar.CanValidate ? bar.ValidateCommand : bar.ShowsNextButton ? bar.GoNext : bar.ShowsArchivedActions ? bar.RestartArchivedCommand : null;

    [TestMethod]
    public void The_texts_of_the_exam_say_what_comes_back()
    {
        Assert.AreEqual("Le tableau de bord compte les jours qui restent, signale les révisions qui tomberaient après l'examen et fait revenir les fiches terminées la veille.", ExamText.EditorHelp);
        StringAssert.EndsWith(ExamText.IncludeArchivedHelp, " Sans cela, les fiches terminées reviennent une seule fois, la veille.", StringComparison.Ordinal);
        Assert.AreEqual("À la veille d'un examen : ", MeasuresText.FragilePlaceOf("Veille", null));
        Assert.AreEqual("À la veille d'un examen en Poésie : ", MeasuresText.FragilePlaceOf("Veille", MeasuresText.InFolderOf("Poésie")));
    }

    [TestMethod]
    [DataRow(-1, true, true, DisplayName = "elle doit revenir")]
    [DataRow(-1, false, false, DisplayName = "exclue des rappels")]
    [DataRow(1, true, false, DisplayName = "le jour de l'examen, sa veille est passée")]
    [DataRow(2, true, false, DisplayName = "l'examen est passé")]
    public async Task Withdrawing_an_exam_speaks_of_the_finished_sheets_only_if_some_were_to_come_back(int fromTheEve, bool included, bool said)
    {
        using var vault = new EveVault();
        vault.GoTo(EveVault.Eve.AddDays(fromTheEve));
        Assert.IsTrue(vault.App.Reminders.Include(vault.SheetId, included).Succeeded);
        var page = new DashboardPageViewModel(vault.App.Reminders, vault.App.Sheets, new FakeOpener(), null, vault.App.Reviews, vault.App.Exams, vault.App.Folders, vault.Time);
        await page.RefreshCommand.ExecuteAsync(null);

        page.Exams!.RequestWithdraw(page.Rows.OfType<ExamRow>().Single());

        Assert.AreEqual(
            "« Concours blanc » ne sera plus affiché. Les calendriers de révision ne changent pas." + (said ? " Ses fiches terminées ne reviendront pas la veille de cet examen." : string.Empty),
            page.Exams.ConfirmMessage);
    }

    [TestMethod]
    public async Task Spreading_says_that_the_eves_do_not_move()
    {
        using var vault = new EveVault();
        vault.GoTo(EveVault.Eve.AddDays(-3));
        var spread = new DashboardSpread(vault.App.Exams, () => Task.CompletedTask, vault.Time);

        await spread.OpenCommand.ExecuteAsync(null);
        Assert.AreEqual("Rien n'est dû aujourd'hui : il n'y a rien à étaler.", spread.Plan);
        spread.IsPause = true;
        await spread.ShowPlanAsync();
        Assert.AreEqual("Rien à déplacer : les révisions de la veille d'un examen ne bougent pas.", spread.Plan);
        spread.PauseTo = EveVault.Eve.AddDays(-1);
        await spread.ShowPlanAsync();
        Assert.AreEqual("Rien ne tombe pendant ces jours : il n'y a rien à déplacer.", spread.Plan);

        vault.GoTo(EveVault.Eve);
        await spread.OpenCommand.ExecuteAsync(null);
        Assert.AreEqual("Rien à étaler : les révisions de la veille d'un examen ne se déplacent pas.", spread.Plan);
    }

    [TestMethod]
    public void The_target_of_a_menu_knows_the_eve_when_the_menu_opens()
    {
        using var vault = new EveVault();
        var actions = vault.Actions(new FakeOpener());
        var target = new SheetTarget(vault.SheetId, "Le sonnet") { IsArchived = true };

        vault.GoTo(EveVault.Eve.AddDays(-1));
        Assert.IsFalse(actions.Today(target).IsEveDue);
        vault.GoTo(EveVault.Eve);
        Assert.AreEqual(target with { IsEveDue = true }, actions.Today(target));
        Assert.IsFalse(actions.Today(target with { Id = "inconnue" }).IsEveDue);
        var active = target with { IsArchived = false };
        Assert.AreSame(active, actions.Today(active), "en révision, rien n'est demandé");

        Assert.IsTrue(vault.App.Reviews.Validate(ItemKind.Sheet, vault.SheetId).Succeeded);
        Assert.IsFalse(actions.Today(target).IsEveDue, "faite, elle n'est plus à réviser");
    }
}

/// <summary>Un coffre avec une fiche de poésie, un examen le 10 décembre, et une horloge qu'on avance.</summary>
internal sealed class EveVault : IDisposable
{
    internal static readonly DateOnly Eve = new(2026, 12, 9);

    private readonly TestVaults _vaults;

    public EveVault(bool exam = true)
    {
        Time = new FakeTime(new DateTimeOffset(2026, 9, 1, 8, 0, 0, TimeSpan.Zero));
        _vaults = new TestVaults(AppMode.Development, Time);
        Assert.IsNotNull(App.Vaults.Create(_vaults.PathOf("Coffre")).Vault);
        SheetId = App.Sheets.Create("Poésie", "Le sonnet", null).Value;
        if (exam)
        {
            Assert.IsTrue(App.Exams.Define(string.Empty, "Concours blanc", Eve.AddDays(1)).Succeeded);
        }
    }

    public FakeTime Time { get; }

    public KyfRev.Application.UseCases.KyfRevApplication App => _vaults.App;

    public string SheetId { get; }

    /// <summary>Chaque étape validée à son échéance, sauf la dernière ; la barre, le jour du J30.</summary>
    public async Task<ReviewBarViewModel> BarAtLastStepAsync()
    {
        while (App.Sheets.Open(SheetId).Value.Review is { Step: not "J30", DueDate: { } due })
        {
            Move(due);
            Assert.IsTrue(App.Reviews.Validate(ItemKind.Sheet, SheetId).Succeeded);
        }
        Move(App.Sheets.Open(SheetId).Value.Review.DueDate!.Value);
        return await BarAsync();
    }

    /// <summary>La barre d'un passage dont il ne reste que la dernière étape, ce jour-là.</summary>
    public ReviewBarViewModel LastStepOf(string passage)
    {
        ReviewState State() => App.Reviews.StateOf(ItemKind.Passage, passage).Value;
        while (State() is { Step: not "J30", DueDate: { } due })
        {
            Move(due);
            Assert.IsTrue(App.Reviews.Validate(ItemKind.Passage, passage).Succeeded);
        }
        Move(State().DueDate!.Value);
        return Bar(ItemKind.Passage, passage, State());
    }

    /// <summary>Le cycle terminé, puis l'horloge à ce jour.</summary>
    public void GoTo(DateOnly day)
    {
        while (App.Sheets.Open(SheetId).Value.Review is { Status: ReviewStatus.Active, DueDate: { } due })
        {
            Move(due);
            Assert.IsTrue(App.Reviews.Validate(ItemKind.Sheet, SheetId).Succeeded);
        }
        Move(day);
    }

    public async Task<ReviewBarViewModel> BarOnAsync(DateOnly day)
    {
        GoTo(day);
        return await BarAsync();
    }

    /// <summary>Une séance où la fiche vient deux fois de suite, et sa première page, lue ; la séance n'avance pas seule.</summary>
    public async Task<(StudySessionViewModel Session, SheetPageViewModel First)> SessionAsync()
    {
        var item = new SessionItem(ItemKind.Sheet, SheetId, SheetId);
        var never = new TaskCompletionSource();
        var session = new StudySessionViewModel(
            new StudySession("Coffre", DateOnly.FromDateTime(Time.Now.DateTime), [item, item], 0, 0, 0, 0, TimeSpan.Zero, true),
            new MemorySessions(), Time, (_, _) => SheetPage(), () => { }, () => { })
        {
            Wait = (_, _) => never.Task,
        };
        session.Begin();
        var first = (SheetPageViewModel)session.Current!;
        await first.LoadCommand.ExecuteAsync(null);
        return (session, first);
    }

    /// <summary>Les actions communes du menu d'une fiche.</summary>
    public SheetActionsViewModel Actions(IReviewOpener opener) => new(App.Sheets, App.Folders, App.Reviews, App.Reminders, App.Trash, opener, Time);

    /// <summary>L'historique de la fiche : chacune de ses révisions, et ses cycles commencés et terminés (un nouveau J0 en ajoute un).</summary>
    public string HistoryText()
    {
        var review = App.Sheets.Open(SheetId).Value.Review;
        var marks = App.Reminders.Measures(4, new HashSet<string>()).Value.History.Items.Single().Marks;
        return $"{review.Status} {review.CyclesStarted} {review.CyclesCompleted} {string.Join(" ; ", marks)}";
    }

    public SheetPageViewModel SheetPage() => new(App.Sheets, App.Annotations, Bar, SheetId, () => { }, _ => { }, new RecordingLinks(), sheet => new SheetEditorViewModel(sheet, App.Editing, App.Sheets, FakeEnvironment.Markdown()));

    public void Dispose() => _vaults.Dispose();

    private ReviewBarViewModel Bar(ItemKind kind, string id, ReviewState state) => new(App.Reviews, App.Reminders, App.Sheets, Time, kind, id, state);

    private async Task<ReviewBarViewModel> BarAsync()
    {
        var page = SheetPage();
        await page.LoadCommand.ExecuteAsync(null);
        return page.Review!;
    }

    private void Move(DateOnly day) => Time.Now = new DateTimeOffset(day, new TimeOnly(8, 0), TimeSpan.Zero);
}
