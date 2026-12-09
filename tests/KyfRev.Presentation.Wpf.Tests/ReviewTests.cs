using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using KyfRev.Application.Model;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Printing;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Une fiche ou un passage en révision, sur un vrai coffre et une horloge simulée : la barre de
/// révision de la 0.x (valider, en avance, reporter, recommencer, archiver, rappels), la carte
/// mémoire d'un passage (définition, rappel actif, texte à trous), et l'ouverture depuis le
/// tableau de bord.
/// </summary>
[TestClass]
public sealed class ReviewTests
{
    private static readonly Anchor Passage = new("La prophase", "", " précède la métaphase.", 0, 11, ["Mitose", "Étapes"], 5, "sha256:aa");

    [TestMethod]
    public void The_cloze_cuts_the_context_as_in_the_0x()
    {
        var both = Cloze.Of(Passage with { Exact = "trois ordres", Before = "ciété d'Ancien Régime est divisée en ", After = " : le clergé, la noblesse et le tie" });
        Assert.AreEqual(new Cloze("d'Ancien Régime est divisée en ", " : le clergé, la noblesse et le", true, true, 2), both);
        Assert.AreEqual("… d'Ancien Régime est divisée en ", both.Leading);
        Assert.AreEqual(" : le clergé, la noblesse et le …", both.Trailing);

        Assert.AreEqual(new Cloze(string.Empty, " deux cellules.", false, false, 3), Cloze.Of(Passage with { Exact = "La mitose\nproduit", Before = string.Empty, After = " deux cellules." }));
        Assert.AreEqual(6, Cloze.Of(Passage with { Exact = @"Dette : $\tfrac{1}{2}$ de toutes les dépenses", Before = string.Empty, After = string.Empty }).Words);
        Assert.AreEqual(2, Cloze.Of(Passage with { Exact = "a — b", Before = string.Empty, After = string.Empty }).Words);
        Assert.AreEqual("Titre Un ", Cloze.Of(Passage with { Exact = "x", Before = "Titre\n\nUn ", After = string.Empty }).Before);
        // Un contexte coupé qui finit par un saut de ligne ne perd que ce saut, comme en JavaScript.
        Assert.AreEqual(" la noblesse et le clergé de France", Cloze.Of(Passage with { Exact = "x", Before = string.Empty, After = " la noblesse et le clergé de France\n" }).After);
        Assert.ThrowsExactly<ArgumentNullException>(() => Cloze.Of(null!));
    }

    [TestMethod]
    public async Task Forgetting_counts_the_review_and_steps_back()
    {
        using var vault = new ReviewVault();
        var bar = await vault.SheetBarAsync();
        await bar.ValidateCommand.ExecuteAsync(null);
        vault.Time.AdvanceDays(3);
        bar = await vault.SheetBarAsync();
        Assert.AreEqual("Valider la révision J3", bar.ValidateLabel);
        Assert.IsTrue(bar.CanForget);
        Assert.IsTrue(bar.ForgotCommand.CanExecute(null));

        await bar.ForgotCommand.ExecuteAsync(null);

        Assert.AreEqual("J3 revue, oubli noté. Elle reviendra à l'étape J1, mercredi 7 octobre.", bar.Message);
        Assert.AreEqual(ReviewAction.Validated, bar.LastAction, "une séance la compte comme faite");
        Assert.IsTrue(bar.ShowsReviewedToday);
        Assert.IsFalse(bar.CanForget);
        Assert.IsFalse(bar.ForgotCommand.CanExecute(null));
        Assert.IsTrue(bar.Steps[1].IsCurrent, "J1 est de nouveau l'étape attendue");
        Assert.IsFalse(bar.Steps[1].IsDone);
        Assert.AreEqual(1, vault.App.Reminders.Statistics().Value.Forgotten);
    }

    [TestMethod]
    public async Task Suspending_leaves_only_resuming_and_resuming_gives_the_actions_back()
    {
        using var vault = new ReviewVault();
        var bar = await vault.SheetBarAsync();
        Assert.IsFalse(bar.IsSuspended);
        Assert.IsTrue(bar.ShowsActiveActions);

        await bar.SuspendCommand.ExecuteAsync(null);

        Assert.AreEqual(ReviewAction.Suspended, bar.LastAction);
        Assert.AreEqual("Fiche suspendue. Elle attend dans « Suspendues », sur Aujourd'hui.", bar.Message);
        Assert.IsTrue(bar.IsSuspended);
        Assert.IsFalse(bar.ShowsActiveActions);
        Assert.IsFalse(bar.CanValidate);
        Assert.IsFalse(bar.CanForget);
        Assert.IsFalse(bar.IsLate, "suspendue, elle n'est plus en retard");
        Assert.AreEqual("suspendue depuis le samedi 3 octobre : elle ne se présente plus à réviser", bar.DueText);
        Assert.IsTrue(bar.IsActive, "elle reste en révision : ni archivée, ni recommencée");

        var reopened = await vault.SheetBarAsync();
        Assert.IsTrue(reopened.IsSuspended, "la suspension tient d'une ouverture à l'autre");

        await reopened.ResumeCommand.ExecuteAsync(null);

        Assert.AreEqual(ReviewAction.Resumed, reopened.LastAction);
        Assert.IsFalse(reopened.IsSuspended);
        Assert.IsTrue(reopened.CanValidate);
        StringAssert.StartsWith(reopened.Message, "Reprise à l'étape J1 : en retard de 1 j", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task A_sheet_made_a_note_only_offers_to_be_put_in_review()
    {
        using var vault = new ReviewVault();
        var bar = await vault.SheetBarAsync();
        Assert.IsFalse(bar.IsNote);
        Assert.IsTrue(bar.ShowsCycle);

        await bar.MakeNoteCommand.ExecuteAsync(null);

        Assert.AreEqual(ReviewAction.MadeNote, bar.LastAction);
        Assert.AreEqual("C'est maintenant une note : elle n'entre plus dans les révisions.", bar.Message);
        Assert.IsTrue(bar.IsNote);
        Assert.IsFalse(bar.ShowsResume, "une note n'attend pas d'être reprise");
        Assert.IsFalse(bar.ShowsCycle);
        Assert.IsFalse(bar.ShowsSteps);
        Assert.IsFalse(bar.ShowsActiveActions);
        Assert.IsFalse(bar.CanValidate);
        Assert.IsFalse(bar.IsLate);
        Assert.IsTrue(bar.IsActive, "ni archivée, ni recommencée");

        var reopened = await vault.SheetBarAsync();
        Assert.IsTrue(reopened.IsNote, "la note tient d'une ouverture à l'autre");

        await reopened.PutInReviewCommand.ExecuteAsync(null);

        Assert.AreEqual(ReviewAction.PutInReview, reopened.LastAction);
        Assert.IsFalse(reopened.IsNote);
        Assert.IsTrue(reopened.ShowsCycle);
        Assert.IsTrue(reopened.ShowsActiveActions);
        StringAssert.StartsWith(reopened.Message, "En révision à l'étape J1 : ", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task Forgetting_is_not_offered_ahead_of_time()
    {
        using var vault = new ReviewVault();
        var bar = await vault.SheetBarAsync();
        await bar.ValidateCommand.ExecuteAsync(null);
        vault.Time.AdvanceDays(1);
        bar = await vault.SheetBarAsync();

        Assert.IsTrue(bar.IsEarly);
        Assert.IsTrue(bar.CanValidate);
        Assert.IsFalse(bar.CanForget);
        Assert.IsFalse(bar.ForgotCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task Validating_moves_to_the_next_step_and_says_so()
    {
        using var vault = new ReviewVault();
        var bar = await vault.SheetBarAsync();
        var changes = 0;
        bar.Changed += (_, _) => changes++;

        Assert.IsTrue(bar.IsActive);
        Assert.IsFalse(bar.IsArchived);
        Assert.IsTrue(bar.IsSheet);
        Assert.AreEqual("Étape attendue", bar.StepLabel);
        Assert.AreEqual("en retard de 1 j (prévue ven. 2 oct.)", bar.DueText);
        Assert.IsTrue(bar.IsLate);
        Assert.AreEqual("Valider la révision J1", bar.ValidateLabel);
        Assert.AreEqual("J0 : validée le jeu. 1 oct. | J1 : étape attendue, prévue ven. 2 oct. | J3 : à venir", string.Join(" | ", bar.Steps.Take(3)));
        Assert.IsTrue(bar.Steps[1].IsCurrent);

        await bar.ValidateCommand.ExecuteAsync(null);

        Assert.AreEqual("J1 validée. Prochaine étape : J3, mardi 6 octobre.", bar.Message);
        Assert.IsTrue(bar.HasMessage);
        Assert.IsFalse(bar.HasError);
        Assert.AreEqual(1, changes);
        Assert.IsTrue(bar.ShowsReviewedToday);
        Assert.IsFalse(bar.CanValidate);
        Assert.IsFalse(bar.ValidateCommand.CanExecute(null));
        Assert.AreEqual("J1 : validée le sam. 3 oct. (1 j de retard)", bar.Steps[1].Description);
        Assert.IsTrue(bar.Steps[1].WasLate);
    }

    [TestMethod]
    public async Task A_review_done_on_an_earlier_day_counts_from_that_day()
    {
        using var vault = new ReviewVault();
        var bar = await vault.SheetBarAsync();
        Assert.IsFalse(bar.IsChoosingDay);
        Assert.IsNull(bar.EarliestDay);
        Assert.IsNull(bar.LatestDay);
        Assert.IsFalse(bar.ConfirmDayCommand.CanExecute(null));

        // Fiche créée le 1er, on est le 3 : le 2 ou aujourd'hui sont possibles, jamais avant ni après.
        Assert.IsTrue(bar.CanAntedate);
        bar.ChooseValidationDayCommand.Execute(null);
        Assert.IsFalse(bar.ValidateCommand.CanExecute(null), "Ctrl+Entrée ne valide pas aujourd'hui à la place du jour choisi");
        Assert.AreEqual(ReviewDayChoice.Validate, bar.DayChoice);
        Assert.IsTrue(bar.IsChoosingDay);
        Assert.AreEqual(ReviewText.ValidationDay, bar.DayChoiceLabel);
        Assert.AreEqual(ReviewText.ValidateOnThatDay, bar.DayChoiceConfirm);
        Assert.AreEqual(new DateOnly(2026, 10, 2), bar.ChosenDay);
        Assert.AreEqual(new DateOnly(2026, 10, 2), bar.EarliestDay);
        Assert.AreEqual(new DateOnly(2026, 10, 3), bar.LatestDay);
        Assert.IsTrue(bar.ConfirmDayCommand.CanExecute(null));

        await bar.ConfirmDayCommand.ExecuteAsync(null);

        Assert.IsNull(bar.Error);
        Assert.AreEqual("J1 validée au vendredi 2 octobre. Prochaine étape : J3, lundi 5 octobre.", bar.Message);
        Assert.AreEqual(new DateOnly(2026, 10, 2), bar.State.LastReview);
        Assert.AreEqual(ReviewAction.Validated, bar.LastAction);
        Assert.IsFalse(bar.IsChoosingDay, "le champ se referme");
        Assert.IsNull(bar.ChosenDay);
        Assert.IsTrue(bar.CanValidate, "la révision d'aujourd'hui reste à faire");
        Assert.IsFalse(bar.CanAntedate, "plus aucun jour libre avant aujourd'hui");
        Assert.AreEqual("J1 : validée le ven. 2 oct.", bar.Steps[1].Description);
    }

    [TestMethod]
    public async Task A_day_the_review_cannot_take_is_refused_and_the_field_stays_open()
    {
        using var vault = new ReviewVault();
        var bar = await vault.SheetBarAsync();
        bar.ChooseValidationDayCommand.Execute(null);
        bar.ChosenDay = new DateOnly(2026, 10, 1);

        await bar.ConfirmDayCommand.ExecuteAsync(null);
        await bar.AnswerCommand.ExecuteAsync(true);

        Assert.IsTrue(bar.HasError);
        Assert.IsTrue(bar.IsChoosingDay);
        Assert.AreEqual("J1", bar.State.Step);

        bar.ChosenDay = null;
        Assert.IsFalse(bar.ConfirmDayCommand.CanExecute(null));
        bar.CancelDayCommand.Execute(null);
        Assert.AreEqual(ReviewDayChoice.None, bar.DayChoice);
        Assert.IsTrue(bar.ValidateCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task Today_chosen_in_the_field_is_an_ordinary_review()
    {
        using var vault = new ReviewVault();
        var bar = await vault.SheetBarAsync();
        bar.ChooseValidationDayCommand.Execute(null);
        bar.ChosenDay = new DateOnly(2026, 10, 3);

        await bar.ConfirmDayCommand.ExecuteAsync(null);

        Assert.AreEqual("J1 validée. Prochaine étape : J3, mardi 6 octobre.", bar.Message);
        Assert.IsTrue(bar.ShowsReviewedToday);
    }

    [TestMethod]
    public async Task A_review_ahead_of_its_chosen_day_is_confirmed_with_that_day()
    {
        using var vault = new ReviewVault();
        var bar = await vault.SheetBarAsync();
        await bar.ValidateCommand.ExecuteAsync(null);
        vault.Time.AdvanceDays(5);
        bar = await vault.SheetBarAsync();
        Assert.AreEqual(new DateOnly(2026, 10, 6), bar.State.DueDate);

        // Le 8, on dit l'avoir révisée le 5 : un jour avant son échéance du 6.
        bar.ChooseValidationDayCommand.Execute(null);
        bar.ChosenDay = new DateOnly(2026, 10, 5);
        await bar.ConfirmDayCommand.ExecuteAsync(null);

        Assert.AreEqual(ReviewConfirmation.Early, bar.Confirmation);
        Assert.AreEqual("Cette révision est prévue mardi 6 octobre. La valider au lundi 5 octobre fera repartir le calendrier de ce jour-là.", bar.ConfirmMessage);
        Assert.AreEqual(ReviewText.ValidateOnThatDay, bar.ConfirmLabel);

        await bar.AnswerCommand.ExecuteAsync(true);

        Assert.AreEqual(new DateOnly(2026, 10, 5), bar.State.LastReview);
        Assert.AreEqual("J3 : validée le lun. 5 oct. (1 j en avance)", bar.Steps[2].Description);
    }

    [TestMethod]
    public async Task A_due_date_moves_to_a_chosen_day()
    {
        using var vault = new ReviewVault();
        var bar = await vault.SheetBarAsync();

        bar.ChoosePostponeDayCommand.Execute(null);

        Assert.AreEqual(ReviewDayChoice.Postpone, bar.DayChoice);
        Assert.AreEqual(ReviewText.PostponeDay, bar.DayChoiceLabel);
        Assert.AreEqual(ReviewText.PostponeOnThatDay, bar.DayChoiceConfirm);
        Assert.AreEqual(new DateOnly(2026, 10, 4), bar.ChosenDay);
        Assert.AreEqual(new DateOnly(2026, 10, 4), bar.EarliestDay);
        Assert.IsNull(bar.LatestDay);

        bar.ChosenDay = new DateOnly(2026, 10, 12);
        await bar.ConfirmDayCommand.ExecuteAsync(null);

        Assert.AreEqual(new DateOnly(2026, 10, 12), bar.State.DueDate);
        Assert.AreEqual("J1 reportée au lundi 12 octobre.", bar.Message);
        Assert.IsFalse(bar.IsChoosingDay);
    }

    [TestMethod]
    public async Task An_earlier_day_is_not_offered_when_there_is_none()
    {
        using var vault = new ReviewVault();
        var bar = await vault.SheetBarAsync();
        await bar.ValidateCommand.ExecuteAsync(null);
        Assert.IsFalse(bar.CanAntedate, "révisée aujourd'hui");

        vault.Time.AdvanceDays(1);
        bar = await vault.SheetBarAsync();
        Assert.IsFalse(bar.CanAntedate, "révisée hier : seul aujourd'hui reste");

        vault.Time.AdvanceDays(1);
        bar = await vault.SheetBarAsync();
        Assert.IsTrue(bar.CanAntedate);

        Assert.IsTrue(vault.App.Reviews.Archive(vault.SheetId).Succeeded);
        var archived = await vault.SheetBarAsync();
        Assert.IsFalse(archived.CanAntedate);
    }

    [STATestMethod]
    public void The_field_of_a_chosen_day_opens_with_the_focus_inside_the_bar()
    {
        using var ui = new UiThread();
        using var vault = new ReviewVault();
        var test = new TestShell();
        var page = vault.SheetPage(vault.SheetId);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var window = Show(test, page);
        try
        {
            Assert.AreEqual(Visibility.Collapsed, Named<StackPanel>(window, "DayForm").Visibility);

            page.Review!.ChooseValidationDayCommand.Execute(null);
            TestShell.Flush();

            var field = Named<DateField>(window, "ChosenDay");
            Assert.AreEqual(Visibility.Visible, Named<StackPanel>(window, "DayForm").Visibility);
            Assert.AreEqual(ReviewText.ValidationDay, AutomationProperties.GetName(field));
            Assert.AreEqual(new DateOnly(2026, 10, 2), field.Day);
            Assert.AreEqual(new DateOnly(2026, 10, 2), field.Minimum);
            Assert.AreEqual(new DateOnly(2026, 10, 3), field.Maximum);
            UiThread.Until(() => field.IsKeyboardFocusWithin);

            // À l'étroit, le champ et ses boutons passent à la ligne, sans déborder.
            window.Width = 420;
            window.UpdateLayout();
            TestShell.Flush();
            var cancel = Named<Button>(window, "CancelDay");
            Assert.IsLessThanOrEqualTo(window.ActualWidth, cancel.TranslatePoint(new Point(cancel.ActualWidth, 0), window).X);

            // Le menu propose la date passée tant qu'il reste un jour libre.
            Assert.AreEqual(Visibility.Visible, Named<Button>(window, "MoreButton").ContextMenu.Items.OfType<MenuItem>().First(item => item.Name == "ValidateOnDay").Visibility);
            Assert.AreEqual(ReviewText.ChoosePostponeDay, Named<Button>(window, "PostponeButton").ContextMenu.Items.OfType<MenuItem>().First(item => item.Name == "PostponeOnDay").Header);

            page.Review.CancelDayCommand.Execute(null);
            TestShell.Flush();
            Assert.AreEqual(Visibility.Collapsed, Named<StackPanel>(window, "DayForm").Visibility);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_refused_date_cannot_be_replaced_by_yesterday()
    {
        using var ui = new UiThread();
        using var vault = new ReviewVault();
        var test = new TestShell();
        var page = vault.SheetPage(vault.SheetId);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var window = Show(test, page);
        try
        {
            var bar = page.Review!;
            bar.ChooseValidationDayCommand.Execute(null);
            TestShell.Flush();
            var field = Named<DateField>(window, "ChosenDay");
            UiThread.Until(() => field.IsKeyboardFocusWithin);
            Assert.IsTrue(bar.ConfirmDayCommand.CanExecute(null));
            var last = bar.State.LastReview;

            // Tapée puis abandonnée pour « Valider à cette date » : refusée, elle ne laisse pas hier à sa place.
            Descendants(field).OfType<DatePickerTextBox>().Single().Text = "01/10/2026";
            var confirm = Named<Button>(window, "ConfirmDay");
            Assert.IsTrue(confirm.Focus());

            Assert.IsTrue(field.HasRefusedDate);
            Assert.IsNull(bar.ChosenDay);
            Assert.IsFalse(bar.ConfirmDayCommand.CanExecute(null));
            Assert.IsFalse(confirm.IsEnabled);
            Assert.AreEqual(last, bar.State.LastReview);
            UiThread.Until(() => field.IsKeyboardFocusWithin);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void Closing_the_field_of_a_chosen_day_gives_the_focus_back_to_the_button_that_opened_it()
    {
        using var ui = new UiThread();
        using var vault = new ReviewVault();
        var test = new TestShell();
        var page = vault.SheetPage(vault.SheetId);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var window = Show(test, page);
        try
        {
            var bar = page.Review!;
            var field = Named<DateField>(window, "ChosenDay");
            var cancel = Named<Button>(window, "CancelDay");

            // Sans menu ouvert d'abord : « ⋯ », d'où vient la date passée.
            bar.ChooseValidationDayCommand.Execute(null);
            TestShell.Flush();
            UiThread.Until(() => field.IsKeyboardFocusWithin);
            Assert.IsTrue(cancel.Focus());
            bar.CancelDayCommand.Execute(null);
            var more = Named<Button>(window, "MoreButton");
            UiThread.Until(() => more.IsKeyboardFocused);

            // Par « Reporter » : le focus y revient.
            var postpone = Named<Button>(window, "PostponeButton");
            postpone.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            postpone.ContextMenu.IsOpen = false;
            TestShell.Flush();
            bar.ChoosePostponeDayCommand.Execute(null);
            TestShell.Flush();
            UiThread.Until(() => field.IsKeyboardFocusWithin);
            Assert.IsTrue(Named<Button>(window, "ConfirmDay").Focus());
            var done = bar.ConfirmDayCommand.ExecuteAsync(null);
            UiThread.Until(() => done.IsCompleted && !bar.IsChoosingDay);
            UiThread.Until(() => postpone.IsKeyboardFocused);

            // Le focus déjà ailleurs y reste.
            bar.ChooseValidationDayCommand.Execute(null);
            TestShell.Flush();
            UiThread.Until(() => field.IsKeyboardFocusWithin);
            Assert.IsTrue(more.Focus());
            bar.CancelDayCommand.Execute(null);
            TestShell.Flush();
            Assert.IsTrue(more.IsKeyboardFocused, "et non « Reporter », qui a ouvert le champ");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_refused_date_of_the_vault_keeps_the_field_open_with_the_focus()
    {
        using var ui = new UiThread();
        using var vault = new ReviewVault();
        var test = new TestShell();
        var page = vault.SheetPage(vault.SheetId);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var window = Show(test, page);
        try
        {
            var bar = page.Review!;
            bar.ChoosePostponeDayCommand.Execute(null);
            TestShell.Flush();
            var field = Named<DateField>(window, "ChosenDay");
            UiThread.Until(() => field.IsKeyboardFocusWithin);

            // Le coffre ne répond plus : le refus s'écrit, le champ reste, et il reprend le focus que son bouton a perdu.
            vault.App.Vaults.Close();
            Assert.IsTrue(Named<Button>(window, "ConfirmDay").Focus());
            var done = bar.ConfirmDayCommand.ExecuteAsync(null);
            UiThread.Until(() => done.IsCompleted && bar.HasError);

            Assert.IsTrue(bar.IsChoosingDay);
            UiThread.Until(() => field.IsKeyboardFocusWithin);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void An_archive_with_the_field_open_leaves_the_focus_on_the_restart()
    {
        using var ui = new UiThread();
        using var vault = new ReviewVault();
        var test = new TestShell();
        var page = vault.SheetPage(vault.SheetId);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var window = Show(test, page);
        try
        {
            var bar = page.Review!;
            bar.ChoosePostponeDayCommand.Execute(null);
            TestShell.Flush();
            var field = Named<DateField>(window, "ChosenDay");
            UiThread.Until(() => field.IsKeyboardFocusWithin);

            // Archivée pendant que le champ est ouvert : les boutons de la révision sont partis.
            bar.RequestArchiveCommand.Execute(null);
            var archived = bar.AnswerCommand.ExecuteAsync(true);
            UiThread.Until(() => archived.IsCompleted && !bar.IsChoosingDay);

            var restart = Named<Button>(window, "RestartArchived");
            UiThread.Until(() => restart.IsKeyboardFocused);
        }
        finally
        {
            window.Close();
        }
    }

    [TestMethod]
    public async Task An_early_review_is_confirmed_first()
    {
        using var vault = new ReviewVault();
        var bar = await vault.SheetBarAsync();
        await bar.ValidateCommand.ExecuteAsync(null);
        vault.Time.AdvanceDays(1);
        bar = await vault.SheetBarAsync();

        Assert.IsTrue(bar.IsEarly);
        Assert.AreEqual("Prochaine étape", bar.StepLabel);
        Assert.AreEqual("prévue mardi 6 octobre", bar.DueText);
        await bar.ValidateCommand.ExecuteAsync(null);
        Assert.AreEqual(ReviewConfirmation.Early, bar.Confirmation);
        Assert.IsTrue(bar.IsConfirming);
        Assert.AreEqual("Réviser en avance ?", bar.ConfirmTitle);
        Assert.AreEqual("Cette révision est prévue mardi 6 octobre. La valider maintenant fera repartir le calendrier d'aujourd'hui.", bar.ConfirmMessage);
        Assert.AreEqual("Valider maintenant", bar.ConfirmLabel);

        await bar.AnswerCommand.ExecuteAsync(false);
        Assert.IsFalse(bar.IsConfirming);
        Assert.IsNull(bar.Message);

        await bar.ValidateCommand.ExecuteAsync(null);
        await bar.AnswerCommand.ExecuteAsync(true);
        Assert.AreEqual("J3 validée. Prochaine étape : J7, dimanche 11 octobre.", bar.Message);
        Assert.AreEqual("J3 : validée le dim. 4 oct. (2 j en avance)", bar.Steps[2].Description);
        Assert.AreEqual(string.Empty, bar.ConfirmTitle);
        Assert.AreEqual(string.Empty, bar.ConfirmMessage);
        Assert.AreEqual(string.Empty, bar.ConfirmLabel);
    }

    [TestMethod]
    public async Task Postponing_restarting_archiving_and_reminders()
    {
        using var vault = new ReviewVault();
        var bar = await vault.SheetBarAsync();

        await bar.PostponeTomorrowCommand.ExecuteAsync(null);
        Assert.AreEqual("J1 reportée au dimanche 4 octobre.", bar.Message);
        Assert.AreEqual("prévue dimanche 4 octobre", bar.DueText);
        await bar.PostponeThreeDaysCommand.ExecuteAsync(null);
        Assert.AreEqual("J1 reportée au mardi 6 octobre.", bar.Message);

        bar.RequestRestartCommand.Execute(null);
        Assert.AreEqual("Recommencer à J0 ?", bar.ConfirmTitle);
        Assert.AreEqual("Le cycle en cours de la fiche sera interrompu et un nouveau cycle commencera aujourd'hui. L'historique est conservé.", bar.ConfirmMessage);
        Assert.AreEqual("Recommencer", bar.ConfirmLabel);
        await bar.AnswerCommand.ExecuteAsync(true);
        Assert.AreEqual("Nouveau cycle : J0 validé aujourd'hui, J1 dimanche 4 octobre.", bar.Message);

        bar.RequestArchiveCommand.Execute(null);
        Assert.AreEqual("Archiver la fiche ?", bar.ConfirmTitle);
        Assert.AreEqual("Archiver", bar.ConfirmLabel);
        StringAssert.StartsWith(bar.ConfirmMessage, "Elle quitte les révisions actives", StringComparison.Ordinal);
        await bar.AnswerCommand.ExecuteAsync(true);
        Assert.AreEqual("Fiche archivée. Elle reste consultable dans « Archives ».", bar.Message);
        Assert.IsTrue(bar.IsArchived);
        StringAssert.StartsWith(bar.ArchivedStatus, "Fiche archivée le samedi 3 octobre · ", StringComparison.Ordinal);
        StringAssert.Contains(bar.ArchivedStatus, "cycle(s) terminé(s)", StringComparison.Ordinal);
        Assert.AreEqual("Exclure des rappels", bar.ReminderToggleLabel);

        await bar.ToggleRemindersCommand.ExecuteAsync(null);
        Assert.AreEqual("Fiche exclue des rappels de consolidation.", bar.Message);
        StringAssert.EndsWith(bar.ArchivedStatus, " · exclue des rappels", StringComparison.Ordinal);
        Assert.AreEqual("Réinclure dans les rappels", bar.ReminderToggleLabel);
        await bar.ToggleRemindersCommand.ExecuteAsync(null);
        Assert.AreEqual("Fiche réincluse dans les rappels de consolidation.", bar.Message);

        await bar.RestartArchivedCommand.ExecuteAsync(null);
        Assert.IsTrue(bar.IsActive);
        StringAssert.StartsWith(bar.Message, "Nouveau cycle : J0 validé aujourd'hui", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task A_passage_has_its_own_messages_and_no_archiving()
    {
        using var vault = new ReviewVault();
        var page = await vault.PassageAsync(activeRecall: false);
        var bar = page.Review!;

        Assert.IsFalse(bar.IsSheet);
        bar.RequestRestartCommand.Execute(null);
        Assert.AreEqual("Le cycle en cours du passage sera interrompu et un nouveau cycle commencera aujourd'hui. L'historique est conservé.", bar.ConfirmMessage);
        await bar.AnswerCommand.ExecuteAsync(false);
        Assert.AreEqual("Passage archivé · 0 cycle(s) terminé(s)", bar.ArchivedStatus);
        await bar.ValidateCommand.ExecuteAsync(null);
        Assert.AreEqual("J1 validée. Prochaine étape : J3, mardi 6 octobre.", bar.Message);
    }

    [TestMethod]
    public async Task A_refused_action_is_shown_and_changes_nothing()
    {
        using var vault = new ReviewVault();
        var state = (await vault.SheetBarAsync()).State;
        var bar = vault.Bar(ItemKind.Sheet, "introuvable", state);

        await bar.PostponeTomorrowCommand.ExecuteAsync(null);

        Assert.IsTrue(bar.HasError);
        Assert.IsNull(bar.Message);
        Assert.AreSame(state, bar.State);
        Assert.IsFalse(bar.IsBusy);
        Assert.ThrowsExactly<ArgumentNullException>(() => vault.Bar(ItemKind.Sheet, null!, state));
        Assert.ThrowsExactly<ArgumentNullException>(() => vault.Bar(ItemKind.Sheet, "id", null!));
    }

    [TestMethod]
    public async Task A_definition_is_a_memory_card()
    {
        using var vault = new ReviewVault();
        var page = await vault.DefinitionAsync();

        Assert.IsTrue(page.IsLoaded);
        Assert.IsTrue(page.IsDefinition);
        Assert.IsFalse(page.IsRecall);
        Assert.IsFalse(page.IsPlain);
        Assert.AreEqual("Définition · J1", page.TypeLabel);
        Assert.AreEqual("Mitose › Mitose › Étapes", page.Source);
        Assert.AreEqual("Prophase", page.Term);
        Assert.IsTrue(page.IsHidden);

        page.RevealCommand.Execute(null);

        Assert.IsTrue(page.IsRevealed);
        Assert.AreEqual("Première phase.", page.Explanation);
        Assert.AreEqual("« prophase »", page.Quote);
        Assert.IsNull(page.Cloze);
        Assert.AreEqual(string.Empty, page.ClozeMiddle);
        Assert.AreEqual(string.Empty, page.ClozeSpoken);
        Assert.AreEqual(string.Empty, page.HiddenPassage);
    }

    [TestMethod]
    public async Task With_active_recall_the_passage_is_a_hole_in_its_context()
    {
        using var vault = new ReviewVault();
        var page = await vault.PassageAsync(activeRecall: true);

        Assert.IsTrue(page.IsRecall);
        Assert.AreEqual("Passage · J1", page.TypeLabel);
        Assert.AreEqual("Avant la métaphase", page.Comment);
        Assert.IsTrue(page.HasComment);
        Assert.IsFalse(page.ShowsCommentBelow, "le commentaire est l'indice, avant le trou");
        Assert.AreEqual("2 mots", page.ClozeMiddle);
        Assert.AreEqual("passage caché : 2 mots", page.HiddenPassage);
        Assert.AreEqual("passage caché : 2 mots précède la métaphase.", page.ClozeSpoken);

        page.RevealCommand.Execute(null);

        Assert.AreEqual("La prophase", page.ClozeMiddle);
        Assert.AreEqual("La prophase précède la métaphase.", page.ClozeSpoken);
    }

    [TestMethod]
    public async Task Without_active_recall_the_passage_is_shown_with_its_comment()
    {
        using var vault = new ReviewVault();
        var page = await vault.PassageAsync(activeRecall: false);

        Assert.IsTrue(page.IsPlain);
        Assert.AreEqual("« La prophase »", page.Quote);
        Assert.IsTrue(page.ShowsCommentBelow);
        Assert.IsFalse(page.HasAnchorWarning);

        Assert.IsTrue(vault.App.Annotations.Reanchor(vault.PassageId, Passage, AnchorState.NeedsReview).Succeeded);
        await page.LoadCommand.ExecuteAsync(null);
        Assert.AreEqual("La position de ce passage dans la fiche est à vérifier : le texte ci-dessus reste celui que vous aviez surligné.", page.AnchorWarning);
        Assert.IsTrue(vault.App.Annotations.Reanchor(vault.PassageId, Passage, AnchorState.NotFound).Succeeded);
        await page.LoadCommand.ExecuteAsync(null);
        StringAssert.Contains(page.AnchorWarning, "est introuvable", StringComparison.Ordinal);

        page.SeeInSheetCommand.Execute(null);
        page.BackCommand.Execute(null);
        Assert.AreEqual($"fiche {vault.SheetId} | retour", string.Join(" | ", vault.Calls));
    }

    [TestMethod]
    public async Task A_missing_passage_or_sheet_is_reported()
    {
        using var vault = new ReviewVault();
        var missing = vault.PassagePage("introuvable", vault.SheetId, activeRecall: true);
        await missing.LoadCommand.ExecuteAsync(null);
        Assert.AreEqual("Ce passage est introuvable.", missing.Error);
        Assert.IsTrue(missing.HasError);
        Assert.IsFalse(missing.IsLoading);
        Assert.AreEqual(string.Empty, missing.TypeLabel);
        Assert.AreEqual(string.Empty, missing.Source);
        Assert.AreEqual(string.Empty, missing.Quote);

        var noSheet = vault.PassagePage(vault.PassageId, "introuvable", activeRecall: true);
        await noSheet.LoadCommand.ExecuteAsync(null);
        Assert.IsTrue(noSheet.HasError);

        var sheet = vault.SheetPage("introuvable");
        await sheet.LoadCommand.ExecuteAsync(null);
        Assert.IsTrue(sheet.HasError);
        Assert.IsNull(sheet.Review);
    }

    [TestMethod]
    public async Task A_sheet_shows_its_text_and_its_review_bar()
    {
        using var vault = new ReviewVault();
        var page = vault.SheetPage(vault.SheetId);
        Assert.IsTrue(page.IsLoading);

        await page.LoadCommand.ExecuteAsync(null);

        Assert.AreEqual("Mitose", page.Reading!.Title);
        Assert.AreEqual("Biologie  ·  #bio  ·  #partiel  ·  créée le 1er octobre 2026", page.Reading.Details);
        Assert.AreEqual(vault.App.Sheets.Open(vault.SheetId).Value.Body.Trim(), page.Reading.Map.Text.Trim());
        Assert.AreEqual(ItemKind.Sheet, page.Review!.Kind);
        Assert.AreEqual(vault.SheetId, page.Review.Id);
        Assert.IsFalse(page.HasError);
        page.BackCommand.Execute(null);
        Assert.AreEqual("retour", vault.Calls.Single());
    }

    [TestMethod]
    public async Task A_passage_highlighted_during_a_reminder_is_already_marked()
    {
        using var vault = new ReviewVault();
        Assert.IsTrue(vault.App.Editing.Save(vault.SheetId, "Un mot.", vault.App.Sheets.Open(vault.SheetId).Value.Fingerprint, 1).Succeeded);
        vault.PrepareReminder();
        var page = vault.SheetPage(vault.SheetId);
        await page.LoadCommand.ExecuteAsync(null);
        await page.Review!.StartMarkingCommand.ExecuteAsync(null);
        var before = page.Review.Passages.Count;

        await page.HighlightCommand.ExecuteAsync(new KyfRev.Rendering.TextPosition(0, 3));

        Assert.HasCount(before + 1, page.Review.Passages);
        Assert.AreEqual(1, page.Review.MarkedCount);
    }

    [STATestMethod]
    public void The_focus_mode_keeps_the_reading_width_and_the_sheet_commands_it()
    {
        using var vault = new ReviewVault();
        var test = new TestShell();
        var machine = new MachineSettings(new MemoryMachinePreferences { Stored = new MachinePreferences { Width = ReadingWidth.Full, Column = ReadingColumn.Narrow } });
        var navigation = new ReviewNavigation(vault.App.Sheets, vault.App.Annotations, vault.App.Reviews, vault.App.Reminders, vault.App.Vaults, new MemorySessions(), vault.Time, new RecordingLinks(), vault.App.Editing, FakeEnvironment.Markdown(), machine: machine);
        navigation.Attach(test.Shell);
        test.Shell.ShowWorkspace();
        navigation.OpenSheet(vault.SheetId);
        var page = (SheetPageViewModel)test.Shell.Current.Page;
        Assert.IsTrue(page.CanFocus);
        Assert.AreEqual(SheetPageViewModel.NarrowTextWidth, page.TextWidth, "la colonne choisie ; l'ancienne pleine largeur n'est plus un réglage");

        page.IsFocusMode = true;

        Assert.IsTrue(test.Shell.IsFocusMode, "le bouton de la fiche commande la coquille");
        Assert.AreEqual(SheetPageViewModel.NarrowTextWidth, page.TextWidth, "la concentration garde la colonne choisie");

        test.Shell.ToggleFocusMode();

        Assert.IsFalse(page.IsFocusMode, "Ctrl+Maj+F se voit sur le bouton de la fiche");
        Assert.AreEqual(SheetPageViewModel.NarrowTextWidth, page.TextWidth);

        // Changée dans les Paramètres pendant que la fiche attendait : elle la reprend au retour.
        var told = new List<string?>();
        page.PropertyChanged += (_, e) => told.Add(e.PropertyName);
        machine.Update(preferences => preferences with { Column = ReadingColumn.Wide });
        page.OnNavigatedTo();
        Assert.AreEqual(SheetPageViewModel.TextMaxWidth, page.TextWidth);
        CollectionAssert.IsSubsetOf(new[] { nameof(SheetPageViewModel.TextWidth), nameof(SheetPageViewModel.ZoomedTextWidth) }, told);
    }

    [TestMethod]
    public void The_vault_warning_leads_to_the_health_view()
    {
        using var vault = new ReviewVault();
        var test = new TestShell();
        var health = new object();
        var shell = new ShellViewModel(CorePages.All(new Dictionary<string, object> { [CorePages.Today] = new object(), [CorePages.Health] = health }), test.Appearance, test.Gallery);
        var navigation = new ReviewNavigation(vault.App.Sheets, vault.App.Annotations, vault.App.Reviews, vault.App.Reminders, vault.App.Vaults, new MemorySessions(), vault.Time, new RecordingLinks(), vault.App.Editing, FakeEnvironment.Markdown());
        navigation.Attach(shell);
        shell.ShowWorkspace();
        Assert.AreNotSame(health, shell.Current.Page);

        navigation.OpenHealth();

        Assert.AreEqual(CorePages.Health, shell.Current.Id);
        Assert.AreSame(health, shell.Current.Page);

        // Sans cette vue (un module retiré) : rien ne se passe.
        var bare = new ShellViewModel([.. CorePages.All(new Dictionary<string, object> { [CorePages.Today] = new object() }).Where(item => item.Id != CorePages.Health)], test.Appearance, test.Gallery);
        navigation.Attach(bare);
        bare.ShowWorkspace();
        var before = bare.Current;
        navigation.OpenHealth();
        Assert.AreSame(before, bare.Current);
    }

    [TestMethod]
    public void The_ribbon_display_is_kept_on_this_computer()
    {
        using var vault = new ReviewVault();
        var test = new TestShell();
        var store = new MemoryMachinePreferences();
        var machine = new MachineSettings(store);
        var navigation = new ReviewNavigation(vault.App.Sheets, vault.App.Annotations, vault.App.Reviews, vault.App.Reminders, vault.App.Vaults, new MemorySessions(), vault.Time, new RecordingLinks(), vault.App.Editing, FakeEnvironment.Markdown(), machine: machine);
        navigation.Attach(test.Shell);
        test.Shell.ShowWorkspace();
        navigation.OpenSheet(vault.SheetId);
        var page = (SheetPageViewModel)test.Shell.Current.Page;
        Assert.IsFalse(page.IsRibbonReduced, "étendu au départ");
        Assert.IsFalse(new MachinePreferences().RibbonReduced);
        Assert.AreEqual(0, store.Saves, "ouvrir une fiche n'écrit rien");

        page.IsRibbonReduced = true;

        Assert.IsTrue(store.Stored.RibbonReduced);
        navigation.OpenSheet(vault.SheetId);
        Assert.IsTrue(((SheetPageViewModel)test.Shell.Current.Page).IsRibbonReduced, "la fiche suivante s'ouvre avec le ruban réduit");

        ((SheetPageViewModel)test.Shell.Current.Page).IsRibbonReduced = false;
        Assert.IsFalse(store.Stored.RibbonReduced);
    }

    [TestMethod]
    [DataRow(ReadingColumn.Narrow, ReadingWidth.Comfortable, SheetPageViewModel.NarrowTextWidth)]
    [DataRow(ReadingColumn.Comfortable, ReadingWidth.Comfortable, SheetPageViewModel.ComfortableTextWidth)]
    [DataRow(ReadingColumn.Comfortable, ReadingWidth.Full, SheetPageViewModel.ComfortableTextWidth)]
    [DataRow(ReadingColumn.Wide, ReadingWidth.Comfortable, SheetPageViewModel.TextMaxWidth)]
    public void A_sheet_opens_with_the_width_kept_on_this_computer(ReadingColumn column, ReadingWidth width, double expected)
    {
        using var vault = new ReviewVault();
        var test = new TestShell();
        var machine = new MachineSettings(new MemoryMachinePreferences { Stored = new MachinePreferences { Column = column, Width = width } });
        var navigation = new ReviewNavigation(vault.App.Sheets, vault.App.Annotations, vault.App.Reviews, vault.App.Reminders, vault.App.Vaults, new MemorySessions(), vault.Time, new RecordingLinks(), vault.App.Editing, FakeEnvironment.Markdown(), machine: machine);
        navigation.Attach(test.Shell);
        test.Shell.ShowWorkspace();

        navigation.OpenSheet(vault.SheetId);

        Assert.AreEqual(expected, ((SheetPageViewModel)test.Shell.Current.Page).TextWidth);
    }

    [TestMethod]
    public async Task Rows_of_the_dashboard_open_their_item_and_back_returns_to_it()
    {
        using var vault = new ReviewVault();
        var test = new TestShell();
        var navigation = new ReviewNavigation(vault.App.Sheets, vault.App.Annotations, vault.App.Reviews, vault.App.Reminders, vault.App.Vaults, new MemorySessions(), vault.Time, new RecordingLinks(), vault.App.Editing, FakeEnvironment.Markdown());
        var dashboard = new DashboardPageViewModel(vault.App.Reminders, vault.App.Sheets, navigation);
        var shell = new ShellViewModel(CorePages.All(new Dictionary<string, object> { [CorePages.Today] = dashboard }), test.Appearance, test.Gallery);
        Assert.ThrowsExactly<InvalidOperationException>(() => navigation.OpenSheet(vault.SheetId));
        navigation.Attach(shell);
        shell.ShowWorkspace();
        await Waiting.UntilAsync(() => dashboard.Dashboard is not null);

        // Une fiche : sa page, puis Retour au tableau de bord, relu.
        var sheetRow = dashboard.Rows.OfType<DueItemRow>().First(row => row.Item.Kind == ItemKind.Sheet);
        dashboard.OpenCommand.Execute(sheetRow);
        var sheet = (SheetPageViewModel)shell.Current.Page;
        await Waiting.UntilAsync(() => !sheet.IsLoading);
        Assert.AreEqual("Fiche", shell.Current.Label);
        Assert.IsNull(shell.SelectedMain);
        await sheet.Review!.ValidateCommand.ExecuteAsync(null);
        var before = dashboard.Dashboard;
        sheet.BackCommand.Execute(null);
        Assert.AreSame(shell.Home, shell.Current);
        await Waiting.UntilAsync(() => !ReferenceEquals(before, dashboard.Dashboard));
        Assert.IsFalse(dashboard.Dashboard!.Overdue.Concat(dashboard.Dashboard.Today).Any(item => item.Id == vault.SheetId), "la fiche révisée a quitté la liste du jour");

        // Un passage, « Voir dans la fiche », puis deux fois Retour.
        var passageRow = dashboard.Rows.OfType<DueItemRow>().First(row => row.Item.Id == vault.PassageId);
        dashboard.OpenCommand.Execute(passageRow);
        var passage = (PassagePageViewModel)shell.Current.Page;
        await Waiting.UntilAsync(() => !passage.IsLoading);
        Assert.IsTrue(passage.IsRecall, "le rappel actif du coffre est suivi");
        var passageItem = shell.Current;
        passage.SeeInSheetCommand.Execute(null);
        var fromPassage = (SheetPageViewModel)shell.Current.Page;
        fromPassage.BackCommand.Execute(null);
        Assert.AreSame(passageItem, shell.Current);
        passage.BackCommand.Execute(null);
        Assert.AreSame(shell.Home, shell.Current);

        // Un rappel ouvre sa fiche ; un en-tête n'ouvre rien.
        navigation.OpenReminder(new PendingReminder(vault.SheetId, "Mitose", "Biologie", [], new DateOnly(2026, 9, 1), new DateOnly(2026, 10, 3), 0));
        Assert.IsInstanceOfType<SheetPageViewModel>(shell.Current.Page);
        shell.Navigate(shell.Home);
        var current = shell.Current;
        dashboard.OpenCommand.Execute(dashboard.Rows.OfType<DashboardGroup>().First());
        dashboard.OpenCommand.Execute(null);
        Assert.AreSame(current, shell.Current);
        Assert.ThrowsExactly<ArgumentNullException>(() => navigation.Attach(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => navigation.Open(null!, true));
        Assert.ThrowsExactly<ArgumentNullException>(() => navigation.OpenReminder(null!));
    }

    [TestMethod]
    public void A_reminder_row_goes_to_the_opener()
    {
        var opener = new FakeOpener();
        using var vault = new ReviewVault();
        var dashboard = new DashboardPageViewModel(vault.App.Reminders, vault.App.Sheets, opener);
        var reminder = new PendingReminder("fiche", "Cellule", string.Empty, [], new DateOnly(2026, 9, 1), new DateOnly(2026, 10, 3), 0);

        dashboard.OpenCommand.Execute(new ReminderRow(reminder));

        Assert.AreSame(reminder, opener.Opened.Single());
    }

    [TestMethod]
    public async Task A_pending_reminder_can_be_answered_known()
    {
        using var vault = new ReviewVault();
        var bar = await vault.ReminderBarAsync();
        var changes = 0;
        bar.Changed += (_, _) => changes++;

        Assert.IsTrue(bar.IsReminder);
        Assert.IsTrue(bar.ShowsReminderChoices);
        Assert.IsFalse(bar.ShowsSteps);
        Assert.IsFalse(bar.ShowsArchivedActions);
        StringAssert.StartsWith(bar.ReminderIntro, "Fiche archivée le ", StringComparison.Ordinal);
        StringAssert.EndsWith(bar.ReminderIntro, ". Relisez-la, puis dites ce qu'il en reste.", StringComparison.Ordinal);
        Assert.HasCount(1, vault.App.Reminders.Dashboard().Value.Reminders);

        await bar.AnswerKnownCommand.ExecuteAsync(null);

        Assert.AreEqual(ReviewAction.ReminderAnswered, bar.LastAction);
        Assert.AreEqual(1, changes);
        Assert.IsFalse(bar.IsReminder);
        Assert.IsTrue(bar.ShowsArchivedActions);
        Assert.IsTrue(bar.ShowsSteps);
        StringAssert.StartsWith(bar.Message, "Fiche connue : elle reste archivée. Prochain rappel possible à partir du ", StringComparison.Ordinal);
        Assert.IsEmpty(vault.App.Reminders.Dashboard().Value.Reminders);

        // Une seconde réponse est refusée : plus aucun rappel n'attend.
        await bar.AnswerKnownCommand.ExecuteAsync(null);
        Assert.IsTrue(bar.HasError);
    }

    [TestMethod]
    public async Task Reviewing_a_whole_sheet_again_asks_first()
    {
        using var vault = new ReviewVault();
        var bar = await vault.ReminderBarAsync();

        bar.RequestReviewEntirelyCommand.Execute(null);
        Assert.AreEqual(ReviewConfirmation.ReviewEntirely, bar.Confirmation);
        Assert.AreEqual("Revoir toute la fiche ?", bar.ConfirmTitle);
        Assert.AreEqual("Remettre en révision", bar.ConfirmLabel);
        StringAssert.StartsWith(bar.ConfirmMessage, "Elle redevient active", StringComparison.Ordinal);
        await bar.AnswerCommand.ExecuteAsync(false);
        Assert.IsTrue(bar.IsReminder, "annuler ne répond pas au rappel");

        bar.RequestReviewEntirelyCommand.Execute(null);
        await bar.AnswerCommand.ExecuteAsync(true);

        Assert.IsTrue(bar.IsActive);
        Assert.IsFalse(bar.IsReminder);
        Assert.AreEqual("J1", bar.State.Step);
        StringAssert.StartsWith(bar.Message, "La fiche est de nouveau en révision : J1 ", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task Some_points_to_review_need_a_marked_passage()
    {
        using var vault = new ReviewVault();
        var bar = await vault.ReminderBarAsync();

        await bar.StartMarkingCommand.ExecuteAsync(null);
        Assert.IsTrue(bar.IsMarking);
        Assert.IsFalse(bar.ShowsReminderChoices);
        Assert.IsTrue(bar.HasPassages);
        Assert.IsFalse(bar.HasNoPassage);
        Assert.HasCount(2, bar.Passages);
        Assert.AreEqual("0 passage marqué", bar.MarkedLabel);
        var passage = bar.Passages.Single(mark => mark.Id == vault.PassageId);
        Assert.AreEqual("« La prophase »", passage.Label);
        Assert.AreEqual("Remettre à J0 : « La prophase »", passage.MarkName);
        Assert.IsTrue(passage.CanMark);
        Assert.AreEqual("Prophase", bar.Passages.Single(mark => mark.Id == vault.DefinitionId).Label);

        // Sans passage marqué, terminer ne répond pas : la réponse proposée est « Fiche connue ».
        await bar.FinishMarkingCommand.ExecuteAsync(null);
        Assert.AreEqual(ReviewConfirmation.NoPassageMarked, bar.Confirmation);
        Assert.AreEqual("Aucun passage marqué", bar.ConfirmTitle);
        Assert.AreEqual("Fiche connue", bar.ConfirmLabel);
        StringAssert.Contains(bar.ConfirmMessage, "au moins un passage remis à J0", StringComparison.Ordinal);
        await bar.AnswerCommand.ExecuteAsync(false);
        Assert.IsTrue(bar.IsMarking);
        Assert.IsTrue(bar.IsReminder);

        await bar.MarkPassageCommand.ExecuteAsync(passage);
        Assert.AreEqual("Passage remis à J0 : à revoir dès demain.", bar.Message);
        Assert.AreEqual("1 passage marqué", bar.MarkedLabel);
        Assert.IsFalse(bar.Passages.Single(mark => mark.Id == vault.PassageId).CanMark);

        // Annuler revient aux réponses ; le passage reste marqué.
        bar.CancelMarkingCommand.Execute(null);
        Assert.IsTrue(bar.ShowsReminderChoices);
        await bar.StartMarkingCommand.ExecuteAsync(null);
        Assert.AreEqual(1, bar.MarkedCount);

        await bar.FinishMarkingCommand.ExecuteAsync(null);
        Assert.IsFalse(bar.IsMarking);
        Assert.IsFalse(bar.IsReminder);
        Assert.IsTrue(bar.IsArchived);
        StringAssert.StartsWith(bar.Message, "1 passage à revoir dès demain (J1). La fiche reste archivée. Prochain rappel possible", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task Without_a_marked_passage_the_answer_can_be_known()
    {
        using var vault = new ReviewVault();
        var bar = await vault.ReminderBarAsync();
        await bar.StartMarkingCommand.ExecuteAsync(null);
        await bar.FinishMarkingCommand.ExecuteAsync(null);

        await bar.AnswerCommand.ExecuteAsync(true);

        Assert.IsFalse(bar.IsMarking);
        Assert.IsFalse(bar.IsReminder);
        StringAssert.StartsWith(bar.Message, "Fiche connue", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task Several_passages_can_be_marked()
    {
        using var vault = new ReviewVault();
        var bar = await vault.ReminderBarAsync();
        await bar.StartMarkingCommand.ExecuteAsync(null);
        foreach (var id in new[] { vault.PassageId, vault.DefinitionId })
        {
            await bar.MarkPassageCommand.ExecuteAsync(bar.Passages.Single(mark => mark.Id == id));
        }
        Assert.AreEqual("2 passages marqués", bar.MarkedLabel);

        await bar.FinishMarkingCommand.ExecuteAsync(null);

        StringAssert.StartsWith(bar.Message, "2 passages à revoir dès demain (J1).", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task A_reminder_says_when_it_cannot_be_answered()
    {
        using var vault = new ReviewVault();
        var bar = await vault.ReminderBarAsync();

        // Une fiche sans passage n'a rien à marquer.
        var plain = vault.App.Sheets.Create("Chimie", "Atome", null).Value;
        var empty = vault.Bar(ItemKind.Sheet, plain, bar.State);
        Assert.IsTrue(empty.IsReminder);
        await empty.StartMarkingCommand.ExecuteAsync(null);
        Assert.IsTrue(empty.IsMarking);
        Assert.IsTrue(empty.HasNoPassage);

        // Une fiche introuvable, un passage introuvable : le refus s'affiche, rien ne change.
        var missing = vault.Bar(ItemKind.Sheet, "introuvable", bar.State);
        await missing.StartMarkingCommand.ExecuteAsync(null);
        Assert.IsFalse(missing.IsMarking);
        Assert.IsTrue(missing.HasError);
        await missing.AnswerKnownCommand.ExecuteAsync(null);
        Assert.IsTrue(missing.IsReminder);
        Assert.IsTrue(missing.HasError);
        await bar.MarkPassageCommand.ExecuteAsync(new PassageMark("introuvable", "Rien", false));
        Assert.IsTrue(bar.HasError);
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => bar.MarkPassageCommand.ExecuteAsync(null));
    }

    [STATestMethod]
    public void The_back_button_stays_in_view_when_the_sheet_scrolls()
    {
        using var ui = new UiThread();
        using var vault = new ReviewVault();
        var opened = vault.App.Sheets.Open(vault.SheetId).Value;
        var body = string.Join(Environment.NewLine, Enumerable.Repeat("Un paragraphe.", 200));
        Assert.IsTrue(vault.App.Editing.Save(vault.SheetId, body, opened.Fingerprint, 1).Succeeded);
        var page = vault.SheetPage(vault.SheetId);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var window = Show(new TestShell(), page);
        try
        {
            var back = Named<Button>(window, "BackButton");
            var text = Named<KyfRev.Presentation.Wpf.Reading.SheetDocumentViewer>(window, "SheetText");
            var scroller = Descendants(text).OfType<ScrollViewer>().First();
            var before = back.TranslatePoint(default, window);

            scroller.ScrollToEnd();
            TestShell.Flush();

            Assert.IsGreaterThan(0, scroller.VerticalOffset);
            Assert.AreEqual(before, back.TranslatePoint(default, window));
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void The_back_button_of_a_passage_does_not_scroll_either()
    {
        using var ui = new UiThread();
        using var vault = new ReviewVault();
        var page = vault.PassagePage(vault.PassageId, vault.SheetId, activeRecall: true);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var window = Show(new TestShell(), page);
        try
        {
            var back = Named<Button>(window, "BackButton");
            Assert.IsFalse(Descendants(window).OfType<ScrollViewer>().Any(back.IsDescendantOf));
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void The_sheet_page_shows_the_reminder_answers_instead_of_the_steps()
    {
        using var ui = new UiThread();
        using var vault = new ReviewVault();
        vault.PrepareReminder();
        var test = new TestShell();
        var page = vault.SheetPage(vault.SheetId);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var window = Show(test, page);
        try
        {
            var bar = page.Review!;
            Assert.IsTrue(Named<Button>(window, "Known").IsVisible);
            Assert.IsTrue(Named<Button>(window, "SomePoints").IsVisible);
            Assert.IsTrue(Named<Button>(window, "ReviewEntirely").IsVisible);
            Assert.IsFalse(Named<ItemsControl>(window, "Steps").IsVisible);
            Assert.IsFalse(Named<StackPanel>(window, "Marking").IsVisible);

            // « Fiche à revoir entièrement… » passe par le dialogue de la page.
            Named<Button>(window, "ReviewEntirely").Command.Execute(null);
            TestShell.Flush();
            var dialog = Named<Dialog>(window, "Confirmation");
            Assert.IsTrue(dialog.IsOpen);
            Assert.AreEqual("Revoir toute la fiche ?", dialog.Title);
            dialog.Close(DialogChoice.Secondary);
            UiThread.Until(() => !bar.IsConfirming);
            Assert.IsTrue(bar.IsReminder);

            // Le marquage montre les passages, chacun avec son bouton.
            Named<Button>(window, "SomePoints").Command.Execute(null);
            UiThread.Until(() => bar.IsMarking);
            TestShell.Flush();
            Assert.IsTrue(Named<StackPanel>(window, "Marking").IsVisible);
            Assert.IsFalse(Named<Button>(window, "Known").IsVisible);
            Assert.IsTrue(Named<Button>(window, "FinishMarking").IsVisible);
            var buttons = Descendants(Named<ItemsControl>(window, "Passages")).OfType<Button>().ToList();
            Assert.HasCount(2, buttons);
            buttons[0].Command.Execute(buttons[0].CommandParameter);
            UiThread.Until(() => bar.MarkedCount == 1);
            TestShell.Flush();
            Assert.AreEqual("1 passage marqué", Named<TextBlock>(window, "MarkedLabel").Text);
            Named<Button>(window, "FinishMarking").Command.Execute(null);
            UiThread.Until(() => !bar.IsReminder);
            TestShell.Flush();
            Assert.IsTrue(Named<ItemsControl>(window, "Steps").IsVisible);
            Assert.IsTrue(Named<Notification>(window, "Message").IsOpen);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void The_sheet_page_validates_with_ctrl_enter_and_confirms_in_a_dialog()
    {
        using var ui = new UiThread();
        using var vault = new ReviewVault();
        var test = new TestShell();
        var page = vault.SheetPage(vault.SheetId);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var window = Show(test, page);
        try
        {
            var title = Named<KyfRev.Presentation.Wpf.Reading.SheetDocumentViewer>(window, "SheetText").Document.Blocks.OfType<System.Windows.Documents.Paragraph>().ElementAt(1);
            Assert.AreEqual(AutomationHeadingLevel.Level1, AutomationProperties.GetHeadingLevel(title));
            var validate = Named<Button>(window, "ValidateButton");
            Assert.AreEqual("Valider la révision J1", AutomationProperties.GetName(validate));
            Assert.AreEqual("Ctrl+Entrée", AutomationProperties.GetAcceleratorKey(validate));
            Assert.AreEqual(Visibility.Collapsed, Named<StackPanel>(window, "Done").Visibility);
            Assert.AreEqual("J0 : validée le jeu. 1 oct.", AutomationProperties.GetName(Descendants(Named<ItemsControl>(window, "Steps")).OfType<StackPanel>().First()));

            // « Reporter » et « ⋯ » ouvrent leurs actions, au-dessus du bouton.
            foreach (var name in new[] { "PostponeButton", "MoreButton" })
            {
                var button = Named<Button>(window, name);
                button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                var menu = button.ContextMenu;
                Assert.IsTrue(menu.IsOpen);
                Assert.AreSame(button, menu.PlacementTarget);
                Assert.AreEqual(PlacementMode.Top, menu.Placement);
                Assert.AreSame(page.Review, menu.DataContext);
                menu.IsOpen = false;
            }
            Assert.AreEqual(Visibility.Collapsed, Descendants(Named<ItemsControl>(window, "Steps")).OfType<Border>().First(border => border.Name == "Link").Visibility, "la première étape n'a rien avant elle");

            // Recommencer à J0 : le dialogue s'ouvre, Annuler ne fait rien, le bouton principal confirme.
            page.Review!.RequestRestartCommand.Execute(null);
            TestShell.Flush();
            var dialog = Named<Dialog>(window, "Confirmation");
            Assert.IsTrue(dialog.IsOpen);
            Assert.AreEqual("Recommencer à J0 ?", dialog.Title);
            dialog.Close(DialogChoice.Secondary);
            UiThread.Until(() => !page.Review.IsConfirming);
            Assert.IsNull(page.Review.Message);
            page.Review.RequestRestartCommand.Execute(null);
            TestShell.Flush();
            Assert.IsTrue(dialog.IsOpen, "la liaison du dialogue tient après une fermeture");
            dialog.Close(DialogChoice.Primary);
            UiThread.Until(() => page.Review.HasMessage);
            StringAssert.StartsWith(page.Review.Message, "Nouveau cycle", StringComparison.Ordinal);

            // Sur une ligne tant que l'état y garde sa place, l'un sous l'autre sinon ; jamais de défilement horizontal, et jamais
            // l'état réduit à quelques lettres par ligne (vu à 870 pixels : la frise et les boutons ne lui laissaient rien).
            var layout = Named<AdaptiveRow>(window, "Layout");
            var status = Named<TextBlock>(window, "Status");
            // La frise et l'état forment la part principale : sur la ligne, ils gardent ensemble leur place.
            var main = (FrameworkElement)VisualTreeHelper.GetParent(Named<Border>(window, "StepsHolder"));
            foreach (var width in new[] { 1400.0, 1100.0, 870.0, 760.0 })
            {
                window.Width = width;
                window.UpdateLayout();
                TestShell.Flush();
                Assert.IsTrue(layout.IsStacked || main.ActualWidth >= layout.MainMinWidth, $"à {width} pixels, la frise et l'état gardent leur place");
            }
            // Sur une ligne quand la place le permet : cela dépend de l'écran (1 024 pixels en CI), c'est AdaptiveRow qui le
            // vérifie. Étroite, hors séance, la bande tient sur une ligne (rangée 41C) : l'étape et son échéance dans un
            // bouton, la frise repliée, puis les boutons.
            window.Width = 470;
            window.UpdateLayout();
            TestShell.Flush();
            window.UpdateLayout();
            Assert.IsFalse(layout.IsStacked);
            Assert.IsFalse(status.IsVisible, "les deux lignes de l'étape laissent leur place");
            Assert.IsFalse(Named<ItemsControl>(window, "Steps").IsVisible, "la frise est repliée");
            var step = Named<Button>(window, "StepsToggle");
            Assert.IsTrue(step.IsVisible);
            Assert.AreEqual(step.TranslatePoint(new Point(0, step.ActualHeight / 2), window).Y, Named<Grid>(window, "ValidateSlot").TranslatePoint(new Point(0, Named<Grid>(window, "ValidateSlot").ActualHeight / 2), window).Y, 12, "l'étape et les boutons sur la même ligne");
            Assert.AreEqual(Visibility.Collapsed, Named<Button>(window, "PostponeButton").Visibility, "à l'étroit, « Reporter » passe dans « ⋯ »");
            Assert.IsLessThanOrEqualTo(window.ActualWidth, Named<Button>(window, "ValidateButton").TranslatePoint(new Point(Named<Button>(window, "ValidateButton").ActualWidth, 0), window).X);

            // Ctrl+Entrée valide la révision : rien ne bouge dans la bande (rangée 27A), elle dit ce qui est fait.
            var shortcut = Descendants(window).OfType<SheetPage>().Single().InputBindings.OfType<KeyBinding>().Single(binding => binding.Key == Key.Enter && binding.Modifiers == ModifierKeys.Control);
            foreach (var width in new[] { 420.0 })
            {
                // Le lendemain, la fiche relue : J1 est due, à valider pour de bon.
                vault.Time.AdvanceDays(1);
                page.LoadCommand.Execute(null);
                UiThread.Until(() => !page.LoadCommand.IsRunning);
                Assert.IsTrue(page.Review!.CanValidate, "J1 est due");
                window.Width = width;
                window.UpdateLayout();
                TestShell.Flush();
                Assert.AreEqual(Visibility.Visible, Named<Button>(window, "ForgotButton").Visibility);
                var band = Named<Border>(Descendants(window).OfType<ReviewBar>().Single(), "Bar");
                var slot = Named<Grid>(window, "ValidateSlot");
                var before = (Height: band.ActualHeight, Top: band.TranslatePoint(default, window).Y, Slot: slot.TranslatePoint(default, window), SlotWidth: slot.ActualWidth, Stacked: layout.IsStacked);
                shortcut.Command.Execute(null);
                UiThread.Until(() => page.Review.JustValidated);
                TestShell.Flush();
                Assert.AreEqual(before.Height, band.ActualHeight, 0.5, $"à {width} pixels, la bande garde sa hauteur");
                Assert.AreEqual(before.Top, band.TranslatePoint(default, window).Y, 0.5, "et sa place");
                Assert.AreEqual(before.Stacked, layout.IsStacked);
                Assert.AreEqual(before.Slot.X, slot.TranslatePoint(default, window).X, 0.5, "ce qui remplace « Valider » est à sa place");
                Assert.AreEqual(before.SlotWidth, slot.ActualWidth, 0.5, "et à sa largeur");
                Assert.AreEqual("J1 validée", status.Text);
                StringAssert.StartsWith(Named<TextBlock>(window, "Due").Text, "prochaine : J3, ", StringComparison.Ordinal);
                Assert.AreEqual(Visibility.Hidden, Named<Button>(window, "ForgotButton").Visibility, "« J'avais oublié » s'efface en gardant sa place");
                Assert.AreEqual(Visibility.Hidden, Named<Button>(window, "ValidateButton").Visibility);
                Assert.AreEqual(Visibility.Visible, Named<StackPanel>(window, "Done").Visibility, "hors séance, « Révisée aujourd'hui »");
                Assert.AreNotEqual(Visibility.Visible, Named<Button>(window, "NextButton").Visibility);
                Assert.IsTrue(page.Review.HasMessage);
                Assert.IsFalse(page.Review.ShowsToast, "plus de bulle : la bande le dit");
                Assert.IsFalse(Named<Notification>(window, "Message").IsOpen);
            }
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void The_passage_page_reveals_the_hole()
    {
        using var ui = new UiThread();
        using var vault = new ReviewVault();
        var test = new TestShell();
        var page = vault.PassagePage(vault.PassageId, vault.SheetId, activeRecall: true);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var window = Show(test, page);
        try
        {
            var cloze = Named<TextBlock>(window, "Cloze");
            Assert.AreEqual("2 mots précède la métaphase.", new TextRange(cloze.ContentStart, cloze.ContentEnd).Text);
            Assert.AreEqual("passage caché : 2 mots précède la métaphase.", AutomationProperties.GetName(cloze));
            // Avant de voir, la carte demande Sûr ou Hésitant (toujours, depuis le 29/11) : la question remplace « Afficher ».
            Assert.AreEqual(Visibility.Collapsed, Named<Button>(window, "ShowPassage").Visibility);
            Assert.IsTrue(Named<Border>(window, "ConfidencePanel").IsVisible);
            Named<Button>(window, "SureButton").Command.Execute(null);
            TestShell.Flush();
            Assert.AreEqual("La prophase précède la métaphase.", new TextRange(cloze.ContentStart, cloze.ContentEnd).Text);
            Assert.IsFalse(Named<Button>(window, "ShowPassage").IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_click_or_enter_on_a_dashboard_row_opens_it()
    {
        var test = new TestShell();
        var opener = new FakeOpener();
        using var vault = new ReviewVault();
        var dashboard = new DashboardPageViewModel(vault.App.Reminders, vault.App.Sheets, opener);
        var item = new DueItem(ItemKind.Sheet, "id", "id", "Mitose", null, null, [], null, "Biologie", [], "J1", new DateOnly(2026, 10, 2), 1, new DateOnly(2026, 10, 1), 1, true);
        dashboard.Show(new Dashboard(new DateOnly(2026, 10, 3), [item], [], [], [], [], [], 2, true, [], null, 1, 0, 0, 0, false, false));
        var shell = new ShellViewModel(CorePages.All(new Dictionary<string, object> { [CorePages.Today] = dashboard }), test.Appearance, test.Gallery);
        var window = new ShellWindow(shell) { ShowActivated = true, Left = -10000, Top = -10000, WindowStartupLocation = WindowStartupLocation.Manual };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Show();
        window.Activate();
        TestShell.Flush();
        try
        {
            var list = Named<ListBox>(window, "Items");
            var row = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(1);
            var text = Descendants(row).OfType<TextBlock>().First();
            text.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.MouseUpEvent });
            text.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Right) { RoutedEvent = Mouse.MouseUpEvent });
            Assert.IsTrue(row.Focus());
            row.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(row), 0, Key.Enter) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            row.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(row), 0, Key.Space) { RoutedEvent = Keyboard.PreviewKeyDownEvent });

            Assert.HasCount(2, opener.Opened);
            Assert.AreEqual((item, true), opener.Opened[0]);
        }
        finally
        {
            window.Close();
        }
    }

    private static ShellWindow Show(TestShell test, object page)
    {
        var shell = test.Shell;
        shell.Navigate(new NavigationItem("revision", "Révision", Icons.Document, int.MaxValue, page));
        var window = new ShellWindow(shell) { ShowActivated = true, Left = -10000, Top = -10000, Width = 1100, Height = 800, WindowStartupLocation = WindowStartupLocation.Manual };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Show();
        window.Activate();
        TestShell.Flush();
        return window;
    }

    private static T Named<T>(DependencyObject root, string name)
        where T : FrameworkElement =>
        Descendants(root).OfType<T>().First(element => element.Name == name);

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }

    /// <summary>
    /// Un coffre d'essai : la fiche « Mitose » (Biologie, #bio, #partiel) créée le jeudi 1er octobre
    /// 2026 avec un passage commenté et une définition ; l'horloge est au samedi 3, J1 en retard d'un jour.
    /// </summary>
    [STATestMethod]
    public void Printing_from_a_list_opens_the_sheet_on_its_print_window_and_the_page_answers()
    {
        using var ui = new UiThread();
        using var vault = new ReviewVault();
        var test = new TestShell();
        var printing = new RecordingPrinting();
        var machine = new MachineSettings(new MemoryMachinePreferences());
        machine.SetVaultPage(new PageLayout(PageFormat.A5));
        var navigation = new ReviewNavigation(vault.App.Sheets, vault.App.Annotations, vault.App.Reviews, vault.App.Reminders, vault.App.Vaults, new MemorySessions(), vault.Time, new RecordingLinks(), vault.App.Editing, FakeEnvironment.Markdown(), machine: machine, printing: printing);
        navigation.Attach(test.Shell);
        test.Shell.ShowWorkspace();

        // « Imprimer… » d'une liste : la fiche s'ouvre, puis sa fenêtre d'impression, sur la feuille de toutes les fiches.
        navigation.PrintSheet(vault.SheetId);
        var page = (SheetPageViewModel)test.Shell.Current.Page;
        UiThread.Until(() => page.Print is { IsOpen: true });
        Assert.AreEqual(PageFormat.A5, page.Print!.Layout.Format);
        Assert.IsTrue(page.CanPrint);

        var sheet = new SheetPage { DataContext = page, Width = 1700, Height = 900 };
        var window = new Window { Content = new Canvas { Children = { sheet } }, Left = -10000, Top = -10000, Width = 800, Height = 600, ShowActivated = false, ShowInTaskbar = false };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Show();
        TestShell.Flush();
        try
        {
            // « Annuler » : la fenêtre se ferme, rien n'est parti.
            sheet.PrintDialog.Close(DialogChoice.None);
            TestShell.Flush();
            Assert.IsFalse(page.Print.IsOpen);
            Assert.IsEmpty(printing.Jobs);

            // « Imprimer » : le travail part, ou la fenêtre reste ouverte pour dire ce qui manque ; jamais l'un sans l'autre.
            page.RequestPrintCommand.Execute(null);
            UiThread.Until(() => page.Print.IsOpen && !page.Print.IsLookingForPrinters);
            TestShell.Flush();
            sheet.PrintDialog.Close(DialogChoice.Primary);
            TestShell.Flush();
            Assert.AreEqual(printing.Jobs.Count == 0, page.Print.IsOpen);
            page.Print.Close();
            TestShell.Flush();

            // « Ajuster à la largeur » : le zoom de la fiche fait tenir la feuille dans la place offerte.
            Assert.IsTrue(sheet.PageFitButton.IsVisible);
            sheet.PageFitButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert.IsGreaterThan(1, page.SheetZoom, "une feuille A5 dans une vue large : elle est agrandie");
            Assert.IsLessThanOrEqualTo(SheetPageViewModel.MaximumSheetZoom, page.SheetZoom);
        }
        finally
        {
            window.Close();
        }

        // « Écrire » et « Réviser » d'une liste ouvrent la fiche dans le mode demandé.
        navigation.WriteSheet(vault.SheetId);
        var written = (SheetPageViewModel)test.Shell.Current.Page;
        UiThread.Until(() => written.IsWriting);
        navigation.ReviseSheet(vault.SheetId);
        Assert.AreNotSame(written, test.Shell.Current.Page);

        // Une liste qui ne sait pas imprimer ouvre simplement la fiche.
        var opener = new FakeOpener();
        ((IReviewOpener)opener).PrintSheet("f_1");
        CollectionAssert.AreEqual(new object[] { "f_1" }, opener.Opened);
    }

    private sealed class RecordingPrinting : IPrintService
    {
        public List<PrintJob> Jobs { get; } = [];

        public IReadOnlyList<PrinterInfo> Printers() => [new("Bureau", true)];

        public string? Print(PrintJob job, System.Windows.Documents.DocumentPaginator pages)
        {
            Jobs.Add(job);
            return null;
        }
    }

    private sealed class ReviewVault : IDisposable
    {
        private readonly TestVaults _vaults;

        public ReviewVault()
        {
            Time = new FakeTime(new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.Zero));
            _vaults = new TestVaults(AppMode.Development, Time);
            Assert.IsNotNull(App.Vaults.Create(_vaults.PathOf("Coffre")).Vault);
            SheetId = App.Sheets.Create("Biologie", "Mitose", null).Value;
            Assert.IsTrue(App.Sheets.SetTags(SheetId, ["bio", "partiel"]).Succeeded);
            PassageId = App.Annotations.Create(SheetId, Passage, "Avant la métaphase").Value;
            DefinitionId = App.Annotations.CreateDefinition(SheetId, Passage with { Exact = "prophase", Start = 3 }, new Definition("Prophase", "Première phase.")).Value;
            Time.AdvanceDays(2);
        }

        public FakeTime Time { get; }

        public KyfRev.Application.UseCases.KyfRevApplication App => _vaults.App;

        public string SheetId { get; }

        public string PassageId { get; }

        public string DefinitionId { get; }

        public List<string> Calls { get; } = [];

        public ReviewBarViewModel Bar(ItemKind kind, string id, ReviewState state) => new(App.Reviews, App.Reminders, App.Sheets, Time, kind, id, state);

        /// <summary>La fiche archivée, puis tirée pour un rappel deux mois et demi plus tard.</summary>
        public void PrepareReminder()
        {
            Assert.IsTrue(App.Reviews.Archive(SheetId).Succeeded);
            Time.AdvanceDays(75);
            CollectionAssert.Contains(App.Reminders.PrepareDay().Value.NewReminders.ToList(), SheetId);
        }

        public async Task<ReviewBarViewModel> ReminderBarAsync()
        {
            PrepareReminder();
            return await SheetBarAsync();
        }

        public async Task<ReviewBarViewModel> SheetBarAsync()
        {
            var page = SheetPage(SheetId);
            await page.LoadCommand.ExecuteAsync(null);
            return page.Review!;
        }

        public SheetPageViewModel SheetPage(string id) => new(App.Sheets, App.Annotations, Bar, id, () => Calls.Add("retour"), sheet => Calls.Add($"fiche {sheet}"), new RecordingLinks(), sheet => new SheetEditorViewModel(sheet, App.Editing, App.Sheets, FakeEnvironment.Markdown()));

        public PassagePageViewModel PassagePage(string passageId, string sheetId, bool activeRecall) =>
            new(App.Sheets, Bar, passageId, sheetId, activeRecall, () => Calls.Add("retour"), sheet => Calls.Add($"fiche {sheet}"));

        public async Task<PassagePageViewModel> PassageAsync(bool activeRecall)
        {
            var page = PassagePage(PassageId, SheetId, activeRecall);
            await page.LoadCommand.ExecuteAsync(null);
            return page;
        }

        public async Task<PassagePageViewModel> DefinitionAsync()
        {
            var page = PassagePage(DefinitionId, SheetId, activeRecall: true);
            await page.LoadCommand.ExecuteAsync(null);
            return page;
        }

        public void Dispose() => _vaults.Dispose();
    }

    [STATestMethod]
    public void A_step_just_validated_fills_its_check_grows_and_the_line_moves_on()
    {
        using var ui = new UiThread();
        using var vault = new ReviewVault();
        var loading = vault.SheetBarAsync();
        UiThread.Until(() => loading.IsCompleted);
        var model = loading.Result;
        var test = new TestShell();
        var bar = new ReviewBar { DataContext = model };
        var window = new Window { Content = bar, Left = -10000, Top = -10000, Width = 1100, Height = 300, ShowActivated = false, ShowInTaskbar = false };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Show();
        // Les essais coupent les transitions ; celui-ci les rend, le temps de les voir.
        Transitions.Skip = false;
        try
        {
            TestShell.Flush();
            var before = model.Steps;
            var step = before.ToList().FindIndex(mark => mark.IsCurrent);
            Assert.IsGreaterThanOrEqualTo(0, step, "une étape est attendue");
            Assert.IsNotNull(bar.PartOf<Border>(step, "Point"));
            Assert.IsNull(bar.PartOf<Border>(-1, "Point"));
            Assert.IsNull(bar.PartOf<Border>(before.Count, "Point"));
            Assert.AreEqual(0, bar.MarkValidated(before, before), "rien n'a changé");
            Assert.AreEqual(0, bar.MarkValidated(null, before), "la frise qu'on trouve en arrivant ne s'anime pas");
            Assert.AreEqual(0, bar.MarkValidated([.. before.Take(2)], before), "une autre frise");

            // Validée : la frise est refaite ; l'étape se remplit, sa coche grandit, le trait avance vers la suivante.
            var validating = model.ValidateCommand.ExecuteAsync(null);
            UiThread.Until(() => validating.IsCompleted);
            TestShell.Flush();
            var now = model.Steps;
            Assert.IsTrue(now[step].IsDone);
            Assert.AreEqual(1, bar.MarkValidated(before, now));
            Assert.IsTrue(bar.PartOf<Border>(step, "Point")!.HasAnimatedProperties, "l'étape prend sa couleur en fondu");
            Assert.IsTrue(bar.PartOf<FrameworkElement>(step, "Check")!.HasAnimatedProperties, "sa coche grandit");
            Assert.IsInstanceOfType<ScaleTransform>(bar.PartOf<FrameworkElement>(step + 1, "Link")!.RenderTransform, "le trait avance");

            // Un autre élément dans la barre : sa frise est un point de départ.
            bar.DataContext = null;
            TestShell.Flush();
        }
        finally
        {
            Transitions.Skip = true;
            window.Close();
        }
    }
}
