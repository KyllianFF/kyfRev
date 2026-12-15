using System.Collections.Immutable;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using KyfRev.Application.Model;
using KyfRev.Application.Modules;
using KyfRev.DesignSystem.Controls;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// La vue « Aujourd'hui » : le résumé du jour, la liste à réviser d'abord, les rappels, les sept
/// jours à venir ; à côté ou à la suite, les prochains jours, la semaine et les encarts ; filtre,
/// tri, états vides, avertissements ; relue à chaque ouverture ; une liste virtualisée, rapide sur
/// 2 000 fiches.
/// </summary>
[TestClass]
public sealed class DashboardTests
{
    private static readonly DateOnly Day = new(2026, 10, 9);

    private static readonly Anchor Passage = new("La prophase", "", " précède", 0, 11, ["Mitose", "Étapes"], 5, "sha256:aa");

    [TestMethod]
    public void Dates_are_written_as_in_the_0x()
    {
        Assert.AreEqual("vendredi 9 octobre", Dates.Long(Day));
        Assert.AreEqual("ven. 9 oct.", Dates.Short(Day));
        Assert.AreEqual("Vendredi 9 octobre", Dates.Capitalized(Dates.Long(Day)));
        Assert.AreEqual(string.Empty, Dates.Capitalized(string.Empty));
        Assert.AreEqual(14, DashboardPageViewModel.StepValue("J14"));
        Assert.AreEqual(0, DashboardPageViewModel.StepValue("J"));
    }

    /// <summary>
    /// Rangée 28B : la liste n'attend pas le parcours du disque ; le compte des points à vérifier le suit. Le compte de la
    /// visite d'avant tient la ligne, en plus pâle, le temps de le lire : elle ne saute pas.
    /// </summary>
    [TestMethod]
    public async Task The_list_comes_before_the_disk_and_the_vault_warning_keeps_its_place()
    {
        var time = new FakeTime(new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.Zero));
        using var test = new TestVaults(AppMode.Development, time);
        var app = test.App;
        Assert.IsNotNull(app.Vaults.Create(test.PathOf("Coffre")).Vault);
        var mitosis = app.Sheets.Create("Biologie", "Mitose", null).Value;
        Assert.IsTrue(app.Editing.Save(mitosis, "Voir [la méiose](Méiose.md).\n", app.Sheets.Open(mitosis).Value.Fingerprint, 1).Succeeded);
        var page = new DashboardPageViewModel(app.Reminders, app.Sheets, new FakeOpener());

        await page.RefreshCommand.ExecuteAsync(null);
        Assert.AreEqual("1 point à vérifier dans le coffre (fichier manquant, lien à revoir…).", page.HealthWarning, "le lien cassé, trouvé sur le disque");
        Assert.IsFalse(page.IsHealthStale);
        Assert.AreEqual(0, app.Reminders.DashboardFirst().Value.HealthProblems, "la liste ne l'attend pas");
        Assert.AreEqual(1, app.Reminders.DiskProblems().Value);

        // La visite suivante : tant que le disque n'est pas relu, la ligne garde le compte d'avant, en plus pâle.
        page.Show(app.Reminders.DashboardFirst().Value);
        Assert.AreEqual("1 point à vérifier dans le coffre (fichier manquant, lien à revoir…).", page.HealthWarning);
        Assert.IsTrue(page.IsHealthStale);
        await page.RefreshCommand.ExecuteAsync(null);
        Assert.IsFalse(page.IsHealthStale);

        // Oublier le coffre oublie le compte : celui d'un autre coffre n'y paraîtrait pas.
        page.Forget();
        Assert.IsFalse(page.IsHealthStale);
        Assert.IsNull(page.HealthWarning);
    }

    [TestMethod]
    public async Task The_list_to_review_comes_first_and_upcoming_follows()
    {
        var time = new FakeTime(new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.Zero));
        using var test = new TestVaults(AppMode.Development, time);
        var app = test.App;
        Assert.IsNotNull(app.Vaults.Create(test.PathOf("Coffre")).Vault);
        var mitosis = app.Sheets.Create("Biologie", "Mitose", null).Value;
        app.Annotations.Create(mitosis, Passage, "Avant la métaphase").Value.ToString();
        time.AdvanceDays(1);
        app.Sheets.Create("Chimie", "Atome", null).Value.ToString();
        time.AdvanceDays(1);
        var meiosis = app.Sheets.Create("Biologie", "Méiose", null).Value;
        app.Annotations.CreateDefinition(meiosis, Passage with { Exact = "prophase", Start = 3 }, new Definition("Prophase", "Première phase.")).Value.ToString();
        time.AdvanceDays(1);

        var page = new DashboardPageViewModel(app.Reminders, app.Sheets, new FakeOpener());
        await page.RefreshCommand.ExecuteAsync(null);

        // Le 4 : Mitose et son passage en retard de 2 jours, Atome d'1 jour ; Méiose et sa définition aujourd'hui.
        Assert.IsNull(page.Error);
        Assert.AreEqual("Dimanche 4 octobre · 5 éléments à réviser", page.Subtitle);
        Assert.AreEqual("3 fiches actives · 0 fiche archivée", page.Footer, "aucune échéance après aujourd'hui");
        var rows = page.Rows;
        Assert.AreEqual("En retard, 3", rows[0].ToString());
        Assert.AreEqual("Fiche, Mitose, J1, 2 j de retard", rows[1].ToString());
        // Rappel actif (réglage par défaut) : le passage est caché, son commentaire sert d'indice.
        Assert.AreEqual("Passage, Passage à retrouver · Mitose › Étapes, J1, 2 j de retard", rows[2].ToString());
        Assert.AreEqual("Fiche, Atome, J1, 1 j de retard", rows[3].ToString());
        Assert.AreEqual("Aujourd'hui, 2", rows[4].ToString());
        Assert.AreEqual("Fiche, Méiose, J1", rows[5].ToString());
        Assert.AreEqual("Définition, Prophase · Méiose, J1", rows[6].ToString());
        Assert.HasCount(7, rows);
        Assert.IsFalse(page.HasHealthWarning);
        Assert.IsFalse(page.HasPriorityWarning);
        Assert.IsFalse(page.IsLoading);
        Assert.AreEqual("Dimanche 4 octobre", page.DayLabel);
        Assert.AreEqual(5, page.ReviewCount);
        Assert.AreEqual("éléments à réviser", page.ReviewNoun);
        Same("En retard 3 | Aujourd'hui 2 | Rappels 0", page.Tiles.Select(tile => $"{tile.Title} {tile.Count}"));
        Assert.IsFalse(page.HasWeek, "créer une fiche n'est pas la réviser");
        Assert.IsFalse(page.HasForecast);

        var mitosisRow = (DueItemRow)rows[1];
        Assert.AreEqual("Fiche · Biologie · cycle 1 · dernière révision jeu. 1 oct.", mitosisRow.Meta);
        Assert.AreEqual(DueItemHeading.Title, mitosisRow.Heading);
        Same("Biologie | cycle 1 | dernière révision jeu. 1 oct.", mitosisRow.Details);
        Assert.IsFalse(mitosisRow.FileMissing);
        Assert.IsNull(mitosisRow.DueDate);
        Assert.AreEqual(DueItemHeading.Hidden, ((DueItemRow)rows[2]).Heading);
        Assert.AreEqual("Commentaire : Avant la métaphase", ((DueItemRow)rows[2]).Details[0]);
        Assert.AreEqual(DueItemHeading.Term, ((DueItemRow)rows[6]).Heading);

        // Les révisions faites, il ne reste que « À venir », déplié ; il se replie à la demande.
        foreach (var item in page.Dashboard!.Overdue.Concat(page.Dashboard.Today))
        {
            Assert.IsTrue(app.Reviews.Validate(item.Kind, item.Id).Succeeded);
        }
        await page.RefreshCommand.ExecuteAsync(null);
        Assert.AreEqual("Dimanche 4 octobre · rien à réviser", page.Subtitle);
        Assert.AreEqual("3 fiches actives · 0 fiche archivée", page.Footer);
        Assert.AreEqual("Rien à réviser aujourd'hui. Prochaine révision : mercredi 7 octobre.", page.Rows[0].ToString());
        Assert.AreEqual(0, page.ReviewCount);
        Assert.IsFalse(page.HasReviews);
        Assert.AreEqual("Rien à réviser aujourd'hui", page.ReviewNoun);
        Assert.IsFalse(page.HasTiles);
        var upcoming = (DashboardGroup)page.Rows[1];
        Assert.AreEqual("À venir — 7 jours, 5", upcoming.ToString());
        Assert.IsTrue(upcoming.IsExpanded);
        Assert.AreEqual("mer. 7 oct.", ((DueItemRow)page.Rows[2]).DueDate);
        // Sans la place d'une colonne, les prochains jours et la semaine suivent la liste.
        Assert.HasCount(8, page.Rows);
        Assert.AreEqual("Cette semaine : 5 révisions validées", page.Rows[^1].ToString());
        Assert.AreEqual(5, page.WeekTotal);
        Assert.AreEqual("révisions validées", page.WeekNoun);
        Assert.IsTrue(page.HasWeek);
        Assert.HasCount(7, page.Week);
        Assert.IsTrue(page.Week[^1].IsToday);
        Assert.AreEqual(5, page.Week[^1].Count);
        Assert.IsTrue(page.HasForecast);
        Assert.AreEqual(5, page.Forecast.Sum(day => day.Count));
        upcoming.ToggleCommand.Execute(null);
        Assert.HasCount(3, page.Rows);
        upcoming.ToggleCommand.Execute(null);
        Assert.HasCount(8, page.Rows);
    }

    [TestMethod]
    public void Filters_hide_sheets_or_passages_and_the_reminders_with_the_sheets()
    {
        var page = Page();
        page.Show(Sample(reminders: [Reminder("Cellule", previous: 0)]));
        Assert.AreEqual("Vendredi 9 octobre · 5 éléments à réviser", page.Subtitle);

        page.SelectedFilter = page.Filters[1];
        Assert.AreEqual(DashboardFilter.Sheets, page.SelectedFilter.Value);
        Assert.IsTrue(page.Rows.OfType<DueItemRow>().All(row => row.Item.Kind == ItemKind.Sheet));
        Assert.HasCount(1, page.Rows.OfType<ReminderRow>());

        page.SelectedFilter = page.Filters[2];
        Assert.IsTrue(page.Rows.OfType<DueItemRow>().All(row => row.Item.Kind == ItemKind.Passage));
        Assert.IsEmpty(page.Rows.OfType<ReminderRow>());
        Assert.AreEqual("Passages", page.SelectedFilter.ToString());
    }

    [TestMethod]
    public void Sorts_are_stable_and_follow_the_0x()
    {
        var page = Page();
        page.Show(Sample());
        string[] Titles() => [.. page.Rows.OfType<DueItemRow>().Select(row => row.Item.Title)];
        Same("Zèbre | Éléphant | Douane | Fourmi", Titles(), "échéance : l'ordre du coffre");

        page.SelectedSort = page.Sorts[4];
        Same("Éléphant | Zèbre | Douane | Fourmi", Titles(), "titre, dans l'ordre du français (É avant Z)");

        page.SelectedSort = page.Sorts[1];
        Same("Éléphant | Zèbre | Douane | Fourmi", Titles(), "étape J croissante, en nombre (J3 avant J14)");

        page.SelectedSort = page.Sorts[2];
        Same("Zèbre | Éléphant | Fourmi | Douane", Titles(), "cycles décroissants");

        page.SelectedSort = page.Sorts[3];
        Same("Zèbre | Éléphant | Fourmi | Douane", Titles(), "dernière révision, la plus ancienne d'abord");
        Assert.AreEqual(DashboardSort.LastReview, page.SelectedSort.Value);
    }

    [TestMethod]
    public void Empty_states_warnings_and_reminders_read_as_in_the_0x()
    {
        var page = Page();
        page.Show(Empty() with { NextDueDate = null, ActiveSheets = 0, ArchivedSheets = 0 });
        Assert.AreEqual("Créez votre première fiche : sa révision J1 sera due demain.", ((EmptyDashboardRow)page.Rows.Single()).Description);
        Assert.AreEqual("Rien à réviser aujourd'hui", EmptyDashboardRow.Title);
        Assert.AreEqual("0 fiche active · 0 fiche archivée", page.Footer);

        page.Show(Empty() with { NextDueDate = null, ActiveSheets = 0, ArchivedSheets = 4 });
        Assert.AreEqual("Toutes vos fiches sont archivées ; les rappels de consolidation apparaîtront ici.", ((EmptyDashboardRow)page.Rows.Single()).Description);

        page.Show(Empty() with { HealthProblems = 1, UnservedPriorities = 1 });
        Assert.AreEqual("1 point à vérifier dans le coffre (fichier manquant, lien à revoir…).", page.HealthWarning);
        Assert.AreEqual("1 fiche attend un rappel depuis plus de 30 jours : augmentez le nombre de rappels quotidiens.", page.PriorityWarning);
        page.Show(Empty() with { HealthProblems = 2, UnservedPriorities = 3 });
        Assert.AreEqual("2 points à vérifier dans le coffre (fichier manquant, lien à revoir…).", page.HealthWarning);
        Assert.AreEqual("3 fiches attendent un rappel depuis plus de 30 jours : augmentez le nombre de rappels quotidiens.", page.PriorityWarning);
        Assert.IsTrue(page.HasHealthWarning);
        Assert.IsTrue(page.HasPriorityWarning);

        page.Show(Empty() with { Reminders = [Reminder("Cellule", previous: 0), Reminder("Noyau", previous: 2) with { Folder = string.Empty }] });
        var reminders = page.Rows.OfType<ReminderRow>().ToList();
        Assert.AreEqual("Rappels de consolidation, 2", page.Rows[0].ToString());
        Assert.AreEqual("Rappel, Cellule, 1er rappel, Archivée le mar. 1 sept.", reminders[0].ToString());
        Assert.AreEqual("3e rappel", reminders[1].Rank);
        Assert.AreEqual("Biologie", reminders[0].Folder);
        Assert.AreEqual(string.Empty, reminders[1].Folder);
    }

    [TestMethod]
    public void Active_recall_hides_the_passages_but_not_the_terms()
    {
        var hidden = new DueItemRow(Item("Mitose", ItemKind.Passage, "J3", excerpt: "La prophase", comment: "Avant la métaphase"), activeRecall: true, showDueDate: false);
        Assert.AreEqual(DueItemHeading.Hidden, hidden.Heading);
        Assert.AreEqual("Passage à retrouver", hidden.HeadingText);
        Assert.AreEqual("· Mitose › Étapes", hidden.Source);
        Assert.AreEqual("Commentaire : Avant la métaphase", hidden.Details[0]);

        var term = new DueItemRow(Item("Mitose", ItemKind.Passage, "J3", excerpt: "prophase", term: "Prophase"), activeRecall: true, showDueDate: false);
        Assert.AreEqual(DueItemHeading.Term, term.Heading);
        Assert.AreEqual("Prophase", term.HeadingText);

        var shown = new DueItemRow(Item("Mitose", ItemKind.Passage, "J3", excerpt: "La prophase", comment: "Avant la métaphase"), activeRecall: false, showDueDate: true);
        Assert.AreEqual("« La prophase »", shown.HeadingText);
        Assert.IsFalse(shown.Details.Any(detail => detail.StartsWith("Commentaire", StringComparison.Ordinal)));
        Assert.AreEqual("ven. 9 oct.", shown.DueDate);

        var missing = new DueItemRow(Item("Disparue", ItemKind.Sheet, "J7", daysLate: 4) with { FilePresent = false, Tags = ["bio", "examen"], Folder = string.Empty }, activeRecall: false, showDueDate: true);
        Assert.IsTrue(missing.FileMissing);
        Assert.AreEqual("4 j de retard", missing.Late);
        Assert.IsNull(missing.DueDate);
        Same("#bio | #examen | cycle 1 | dernière révision jeu. 1 oct.", missing.Details);
    }

    [TestMethod]
    public async Task Without_a_vault_the_refusal_is_shown()
    {
        using var test = new TestVaults(AppMode.Development);
        var page = new DashboardPageViewModel(test.App.Reminders, test.App.Sheets, new FakeOpener());

        await page.RefreshCommand.ExecuteAsync(null);

        Assert.AreEqual("Aucun coffre n'est ouvert.", page.Error);
        Assert.IsTrue(page.HasError);
        Assert.IsEmpty(page.Rows);
        Assert.ThrowsExactly<ArgumentNullException>(() => new DashboardPageViewModel(null!, test.App.Sheets, new FakeOpener()));
        Assert.ThrowsExactly<ArgumentNullException>(() => new DashboardPageViewModel(test.App.Reminders, null!, new FakeOpener()));
        Assert.ThrowsExactly<ArgumentNullException>(() => new DashboardPageViewModel(test.App.Reminders, test.App.Sheets, null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => page.Show(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => CorePages.All(null!));
    }

    [TestMethod]
    public async Task The_dashboard_is_read_again_each_time_the_view_opens()
    {
        using var test = new TestVaults(AppMode.Development);
        var page = new DashboardPageViewModel(test.App.Reminders, test.App.Sheets, new FakeOpener());
        var shell = new ShellViewModel(CorePages.All(new Dictionary<string, object> { [CorePages.Today] = page }), new TestShell().Appearance, new object());
        Assert.AreSame(page, shell.Home.Page);
        var reads = 0;
        page.PropertyChanged += (_, e) => reads += e.PropertyName == nameof(DashboardPageViewModel.Dashboard) ? 1 : 0;

        // Pas de coffre, pas de lecture : la coquille n'a pas encore été ouverte sur un coffre.
        shell.Navigate(shell.MainNavigation[1]);
        shell.Navigate(shell.Home);
        Assert.IsNull(page.Dashboard);

        Assert.IsNotNull(test.App.Vaults.Create(test.PathOf("Coffre")).Vault);
        shell.ShowWorkspace();
        await WaitForAsync(() => reads == 1);
        shell.Navigate(shell.MainNavigation[1]);
        shell.Navigate(shell.Home);
        await WaitForAsync(() => reads == 2);
        Assert.AreEqual("0 fiche active · 0 fiche archivée", page.Footer);
    }

    [STATestMethod]
    public void The_view_shows_the_groups_and_rows_and_folds_with_the_keyboard()
    {
        var test = new TestShell();
        var page = Page();
        page.Show(Sample(reminders: [Reminder("Cellule", previous: 1)]) with { HealthProblems = 2 });
        var shell = new ShellViewModel(CorePages.All(new Dictionary<string, object> { [CorePages.Today] = page }), test.Appearance, test.Gallery);
        var window = Show(test, shell);
        try
        {
            var list = Named<ListBox>(window, "Items");
            Assert.AreEqual("Éléments à réviser", AutomationProperties.GetName(list));
            Assert.AreEqual("Vendredi 9 octobre", Named<TextBlock>(window, "Subtitle").Text);
            Assert.AreEqual("Vendredi 9 octobre · 5 éléments à réviser", AutomationProperties.GetName(Named<Border>(window, "Hero")));
            Assert.AreEqual(AutomationHeadingLevel.Level1, AutomationProperties.GetHeadingLevel(Named<TextBlock>(window, "Heading")));
            Assert.IsTrue(Named<Grid>(window, "HealthWarning").IsVisible);
            Assert.AreEqual(Visibility.Collapsed, Named<Grid>(window, "PriorityWarning").Visibility);
            Assert.IsFalse(Named<Notification>(window, "ErrorMessage").IsOpen);
            Assert.AreEqual(Visibility.Collapsed, Named<StackPanel>(window, "Loading").Visibility);
            var headers = Descendants(list).OfType<ToggleButton>().Where(button => button.Name == "Header").ToList();
            Same("En retard | Aujourd'hui", headers.Select(AutomationProperties.GetName));
            Assert.AreEqual(AutomationHeadingLevel.Level2, AutomationProperties.GetHeadingLevel(headers[0]));
            Assert.IsGreaterThanOrEqualTo(4, Descendants(list).OfType<TextBlock>().Count(text => text.Name == "Meta"));
            // Le détail se lit sur les tuiles : les pastilles qui le redisaient sous le nombre sont retirées (rangée 40).
            Assert.IsFalse(Descendants(window).OfType<ItemsControl>().Any(control => control.Name == "Chips"));
            Assert.IsFalse(Descendants(Named<Border>(window, "Hero")).OfType<Pill>().Any());
            Same("En retard 2 | Aujourd'hui 2 | Rappels 1", page.Tiles.Select(tile => $"{tile.Title} {tile.Count}"));

            // Entrée sur l'en-tête replie le groupe, Espace le déplie, le focus restant sur l'en-tête ;
            // une autre touche ne fait rien.
            var overdue = (DashboardGroup)page.Rows[0];
            var first = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(0);
            Assert.IsTrue(first.Focus());
            var count = page.Rows.Count;
            Press(first, Key.Enter);
            Assert.HasCount(count - 2, page.Rows);
            Assert.AreSame(overdue, ((FrameworkElement)Keyboard.FocusedElement).DataContext);
            Press((UIElement)Keyboard.FocusedElement, Key.Space);
            Assert.HasCount(count, page.Rows);
            Assert.AreSame(overdue, ((FrameworkElement)Keyboard.FocusedElement).DataContext);
            Press((UIElement)Keyboard.FocusedElement, Key.Down);
            Assert.HasCount(count, page.Rows);
        }
        finally
        {
            window.Close();
        }
    }

    [TestMethod]
    public void The_side_column_takes_the_reminders_when_the_page_is_wide_enough()
    {
        var page = Page();
        page.Show(Sample(reminders: [Reminder("Cellule", previous: 0), Reminder("Atome", previous: 1)]) with { RecentReviews = [new ReviewDay(Day, 2)] });
        Assert.AreEqual(TodayLayout.OneColumn, page.Layout);
        Assert.IsFalse(page.HasSideReminders);
        Assert.IsTrue(page.Rows.OfType<ReminderRow>().Any());
        Assert.IsInstanceOfType<DashboardExtras>(page.Rows[^1]);
        Same("En retard 2 | Aujourd'hui 2 | Rappels 2", page.Tiles.Select(tile => $"{tile.Title} {tile.Count}"));
        var row = page.Rows.OfType<ReminderRow>().First();
        Assert.AreEqual("Biologie · 1er rappel · Archivée le mar. 1 sept.", row.Meta);
        Assert.AreEqual(row.ToString(), row.Spoken);

        // La liste n'est refaite que si la disposition change.
        var rows = page.Rows;
        page.PageWidth = DashboardPageViewModel.SideColumnMinimum - 1;
        Assert.AreSame(rows, page.Rows);

        page.PageWidth = DashboardPageViewModel.SideColumnMinimum;
        Assert.AreEqual(TodayLayout.WithSide, page.Layout);
        Assert.IsTrue(page.HasSideReminders);
        Assert.HasCount(2, page.SideReminders);
        Assert.IsFalse(page.Rows.OfType<ReminderRow>().Any());
        Assert.IsFalse(page.Rows.OfType<DashboardExtras>().Any());
        Assert.AreEqual(6, page.ReviewCount, "les rappels comptent, où qu'ils soient");

        page.SelectedFilter = page.Filters[2];
        Assert.IsFalse(page.HasSideReminders, "les rappels portent sur des fiches");
        Same("En retard 1 | Aujourd'hui 1 | Rappels 0", page.Tiles.Select(tile => $"{tile.Title} {tile.Count}"));
        Assert.AreEqual("Trier par échéance", page.SortName);
        page.SelectedSort = page.Sorts[4];
        Assert.AreEqual("Trier par titre", page.SortName);
    }

    /// <summary>La colonne de droite se replie (rangée 40A) : ses rappels reviennent dans la liste, et la place rendue avance l'aperçu et la seconde carte.</summary>
    [TestMethod]
    public void The_side_column_folds_and_gives_its_room_to_the_list()
    {
        var page = Page();
        List<bool> kept = [];
        page.SideFoldedChanged = kept.Add;
        page.Show(Sample(reminders: [Reminder("Cellule", previous: 0)]));

        // Trop étroite pour une colonne : rien à replier, rien à rouvrir.
        page.PageWidth = DashboardPageViewModel.SideColumnMinimum - 1;
        Assert.IsFalse(page.CanFoldSide);
        Assert.IsFalse(page.ShowsSide);
        Assert.AreEqual(332d, page.SideBreadth);

        page.PageWidth = DashboardPageViewModel.SideColumnMinimum;
        Assert.IsTrue(page.CanFoldSide);
        Assert.IsTrue(page.ShowsSide);
        Assert.AreEqual(DashboardPageViewModel.SideColumnWidth + DashboardPageViewModel.SideGap, page.SideBreadth);
        Assert.AreEqual("Replier la colonne", page.SideToggleLabel);
        Assert.IsTrue(page.HasSideReminders);

        List<string?> changed = [];
        page.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        page.ToggleSideCommand.Execute(null);
        Assert.IsTrue(page.IsSideFolded);
        Assert.IsFalse(page.ShowsSide);
        Assert.AreEqual(DashboardPageViewModel.SideStripBreadth, page.SideBreadth, "il reste la bande du bouton");
        Assert.AreEqual("Afficher la colonne", page.SideToggleLabel);
        Assert.AreEqual(TodayLayout.WithSide, page.Layout);
        Assert.IsFalse(page.HasSideReminders);
        Assert.IsTrue(page.Rows.OfType<ReminderRow>().Any(), "les rappels reviennent dans la liste");
        Assert.IsFalse(page.Rows.OfType<DashboardExtras>().Any(), "repliée, la colonne ne passe pas sous la liste");
        Assert.AreEqual(5, page.ReviewCount, "les rappels comptent, où qu'ils soient");
        foreach (var name in new[] { nameof(page.ShowsSide), nameof(page.SideBreadth), nameof(page.SideToggleLabel), nameof(page.Layout), nameof(page.HasPreview) })
        {
            CollectionAssert.Contains(changed, name);
        }

        // Repliée, la colonne rend ses 300 pixels : l'aperçu puis la seconde carte viennent d'autant plus tôt.
        page.PageWidth = DashboardPageViewModel.PreviewMinimum - DashboardPageViewModel.SideColumnWidth - 1;
        Assert.AreEqual(TodayLayout.WithSide, page.Layout);
        page.PageWidth = DashboardPageViewModel.PreviewMinimum - DashboardPageViewModel.SideColumnWidth;
        Assert.AreEqual(TodayLayout.WithPreview, page.Layout);
        Assert.IsTrue(page.HasPreview);
        Assert.IsTrue(page.Rows.OfType<ReminderRow>().Any());
        page.PageWidth = DashboardPageViewModel.SplitMinimum - DashboardPageViewModel.SideColumnWidth;
        Assert.AreEqual(TodayLayout.WithSplit, page.Layout);
        page.IsSideFolded = false;
        Assert.AreEqual(TodayLayout.WithPreview, page.Layout, "rouverte, elle reprend sa place");
        Assert.IsTrue(page.HasSideReminders);

        // Le choix est gardé à chaque fois, pour le lancement suivant.
        Same("True | False", kept.Select(folded => folded.ToString()));

        // Sans rien pour le garder, et avant tout tableau de bord : le repli ne casse rien.
        var bare = Page();
        bare.IsSideFolded = true;
        Assert.IsTrue(bare.IsSideFolded);
        Assert.AreEqual(52d, bare.SideBreadth);
    }

    /// <summary>Deux avertissements tiennent en une ligne qui se déplie (rangée 40B) ; un seul reste écrit en entier.</summary>
    [TestMethod]
    public void Several_warnings_fold_into_one_line_and_one_alone_stays_written()
    {
        var page = Page();
        page.Show(Sample() with { HealthProblems = 2 });
        Assert.IsFalse(page.HasManyWarnings);
        Assert.IsTrue(page.ShowsHealthLine, "seul, il se lit sans rien ouvrir");
        Assert.IsFalse(page.ShowsPriorityLine);

        page.Show(Sample() with { UnservedPriorities = 3 });
        Assert.IsFalse(page.HasManyWarnings);
        Assert.IsFalse(page.ShowsHealthLine);
        Assert.IsTrue(page.ShowsPriorityLine);

        page.Show(Sample() with { HealthProblems = 2, UnservedPriorities = 3 });
        Assert.IsTrue(page.HasManyWarnings);
        Assert.AreEqual("2 points d'attention", page.WarningsTitle);
        Assert.IsFalse(page.AreWarningsOpen);
        Assert.IsFalse(page.ShowsHealthLine);
        Assert.IsFalse(page.ShowsPriorityLine);
        page.ToggleWarningsCommand.Execute(null);
        Assert.IsTrue(page.AreWarningsOpen);
        Assert.IsTrue(page.ShowsHealthLine);
        Assert.IsTrue(page.ShowsPriorityLine);
        page.ToggleWarningsCommand.Execute(null);
        Assert.IsFalse(page.ShowsHealthLine);

        // Dépliée puis quittée : repliée à la visite suivante.
        page.ToggleWarningsCommand.Execute(null);
        page.OnNavigatedTo();
        Assert.IsFalse(page.AreWarningsOpen);

        page.Show(Sample());
        Assert.IsFalse(page.HasManyWarnings);
        Assert.IsFalse(page.ShowsHealthLine);
        Assert.IsFalse(page.ShowsPriorityLine);
    }

    [TestMethod]
    public void Coming_days_and_the_week_say_what_they_show()
    {
        var tuesday = new DateOnly(2026, 10, 13);
        Assert.AreEqual("mar", Dates.DayName(tuesday));
        Assert.AreEqual(ForecastLevel.None, new ForecastDay(tuesday, 0).Level);
        Assert.AreEqual(ForecastLevel.Some, new ForecastDay(tuesday, 2).Level);
        Assert.AreEqual(ForecastLevel.Many, new ForecastDay(tuesday, 3).Level);
        Assert.AreEqual("mardi 13 octobre : 1 élément", new ForecastDay(tuesday, 1).Name);
        Assert.AreEqual("mardi 13 octobre : 3 éléments", new ForecastDay(tuesday, 3).Name);
        Assert.AreEqual("mar", new ForecastDay(tuesday, 3).Label);

        var quiet = new WeekBar(new ReviewDay(tuesday, 0), most: 8, isToday: false);
        Assert.AreEqual(WeekBar.EmptyBar, quiet.Height);
        Assert.AreEqual("mardi 13 octobre : 0 révision validée", quiet.Name);
        var tallest = new WeekBar(new ReviewDay(tuesday, 8), most: 8, isToday: true);
        Assert.AreEqual(WeekBar.TallestBar, tallest.Height);
        Assert.AreEqual("mardi 13 octobre : 8 révisions validées", tallest.Name);
        Assert.AreEqual("mar", tallest.Label);
        Assert.AreEqual(WeekBar.EmptyBar, new WeekBar(new ReviewDay(tuesday, 1), most: 1000, isToday: false).Height, "une révision reste visible");
    }

    [TestMethod]
    public async Task Modules_bring_their_cards_in_order_when_they_have_something_to_show()
    {
        var time = new FakeTime(new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.Zero));
        using var test = new TestVaults(AppMode.Development, time);
        Assert.IsNotNull(test.App.Vaults.Create(test.PathOf("Coffre")).Vault);
        var page = new DashboardPageViewModel(test.App.Reminders, test.App.Sheets, new FakeOpener(), [new Widget(20, "Second"), new Widget(5, null), new Widget(10, "Premier")]);

        await page.RefreshCommand.ExecuteAsync(null);

        Same("Premier | Second", page.Cards.Select(card => card.Title));
        Assert.IsInstanceOfType<DashboardExtras>(page.Rows[^1], "sans colonne, les encarts suivent la liste");
        page.Show(Empty());
        Same("Premier | Second", page.Cards.Select(card => card.Title));
    }

    [TestMethod]
    public async Task Extensions_bring_their_cards_after_those_of_the_modules()
    {
        var time = new FakeTime(new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.Zero));
        using var test = new TestVaults(AppMode.Development, time);
        Assert.IsNotNull(test.App.Vaults.Create(test.PathOf("Coffre")).Vault);
        var answers = new Queue<IReadOnlyList<DashboardCard>>([[new DashboardCard("Quiz", "3 à revoir", null)], [new DashboardCard("Quiz", "2 à revoir", null)]]);
        var page = new DashboardPageViewModel(test.App.Reminders, test.App.Sheets, new FakeOpener(), [new Widget(10, "Premier")])
        {
            LookForNews = () => Task.FromResult(true),
            ExtensionCards = () => Task.FromResult(answers.Dequeue()),
        };

        await page.RefreshCommand.ExecuteAsync(null);
        Same("Premier | Quiz", page.Cards.Select(card => card.Title));
        Assert.AreEqual("3 à revoir", page.Cards[^1].Text);

        await page.RefreshCommand.ExecuteAsync(null);
        Same("Premier | Quiz", page.Cards.Select(card => card.Title), "L'encart d'une extension se remplace, il ne s'ajoute pas.");
        Assert.AreEqual("2 à revoir", page.Cards[^1].Text);
    }

    [TestMethod]
    public async Task The_preview_shows_the_chosen_row_without_giving_away_a_passage()
    {
        var time = new FakeTime(new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.Zero));
        using var test = new TestVaults(AppMode.Development, time);
        var app = test.App;
        Assert.IsNotNull(app.Vaults.Create(test.PathOf("Coffre")).Vault);
        var mitosis = app.Sheets.Create("Biologie", "Mitose", null).Value;
        var passage = app.Annotations.Create(mitosis, Passage, "Avant la métaphase").Value;
        app.Annotations.CreateDefinition(mitosis, Passage with { Exact = "prophase", Start = 3 }, new Definition("Prophase", "Première phase.")).Value.ToString();
        time.AdvanceDays(1);
        var page = new DashboardPageViewModel(app.Reminders, app.Sheets, new FakeOpener());
        await page.RefreshCommand.ExecuteAsync(null);

        // Sans la place d'un aperçu, rien n'est lu.
        page.PageWidth = DashboardPageViewModel.PreviewMinimum - 1;
        Assert.AreEqual(TodayLayout.WithSide, page.Layout);
        Assert.IsFalse(page.HasPreview);
        Assert.IsNull(page.SelectedRow);
        Assert.IsFalse(page.ShowsPreview);

        // La première ligne est choisie d'emblée.
        page.PageWidth = DashboardPageViewModel.PreviewMinimum;
        Assert.AreEqual(TodayLayout.WithPreview, page.Layout);
        Assert.IsTrue(page.HasPreview);
        await page.LoadPreviewCommand.ExecutionTask!;
        var sheetRow = page.Rows.OfType<DueItemRow>().Single(row => row.Item.Kind == ItemKind.Sheet);
        Assert.AreSame(sheetRow, page.SelectedRow);
        Assert.IsTrue(page.ShowsPreview);
        var preview = page.Preview!;
        Assert.AreSame(sheetRow, preview.Row);
        Assert.AreEqual("Mitose", preview.Title);
        Assert.AreEqual(sheetRow.Meta, preview.Meta);
        Assert.IsTrue(preview.HasBody);
        Assert.AreEqual(app.Sheets.Open(mitosis).Value.Body.Trim(), preview.Reading!.Map.Text.Trim());
        Assert.IsFalse(preview.HasPrompt);
        Assert.IsFalse(preview.HasError);
        Assert.IsTrue(preview.HasSteps);
        Assert.IsTrue(preview.Steps[0].IsDone);
        Assert.IsTrue(preview.HasHistory);
        Assert.AreEqual("J0 : validée le jeu. 1 oct.", preview.History.Single());

        // Un passage caché et une définition ne dévoilent rien.
        page.SelectedRow = page.Rows.OfType<DueItemRow>().Single(row => row.Item.Id == passage);
        await page.LoadPreviewCommand.ExecutionTask!;
        Assert.AreEqual("Passage à retrouver", page.Preview!.Title);
        Assert.IsFalse(page.Preview.HasBody);
        Assert.AreEqual(ReviewText.RecallPassage, page.Preview.Prompt);
        Assert.IsTrue(page.Preview.HasSteps);
        var definition = page.Rows.OfType<DueItemRow>().Single(row => row.Heading == DueItemHeading.Term);
        page.SelectedRow = definition;
        await page.LoadPreviewCommand.ExecutionTask!;
        Assert.AreEqual("Prophase", page.Preview!.Title);
        Assert.IsFalse(page.Preview.HasBody);
        Assert.AreEqual(ReviewText.RecallDefinition, page.Preview.Prompt);

        // Une relecture garde la ligne choisie, même si la ligne est une nouvelle instance.
        await page.RefreshCommand.ExecuteAsync(null);
        Assert.AreEqual(definition.Item.Id, ((DueItemRow)page.SelectedRow!).Item.Id);

        // Seule la dernière demande compte.
        page.SelectedRow = page.Rows.OfType<DueItemRow>().First();
        var overtaken = page.LoadPreviewCommand.ExecutionTask!;
        page.SelectedRow = definition;
        var last = page.LoadPreviewCommand.ExecutionTask!;
        await Task.WhenAll(overtaken, last);
        Assert.AreSame(definition, page.Preview!.Row);

        // Une fiche introuvable se dit, sur une ligne comme sur un rappel.
        var missing = new DueItemRow(Item("Disparue", ItemKind.Sheet, "J3"), activeRecall: true, showDueDate: false);
        page.SelectedRow = missing;
        await page.LoadPreviewCommand.ExecutionTask!;
        Assert.IsTrue(page.Preview!.HasError);
        Assert.AreEqual("Disparue", page.Preview.Title);
        Assert.IsFalse(page.Preview.HasSteps);
        Assert.IsFalse(page.Preview.HasHistory);
        page.SelectedRow = new ReminderRow(Reminder("Cellule", previous: 0));
        await page.LoadPreviewCommand.ExecutionTask!;
        Assert.IsTrue(page.Preview!.HasError);
        Assert.AreEqual("Cellule", page.Preview.Title);
        page.SelectedRow = new ReminderRow(new PendingReminder(mitosis, "Mitose", "Biologie", [], Day, Day, 0));
        await page.LoadPreviewCommand.ExecutionTask!;
        Assert.AreEqual("Mitose", page.Preview!.Title);
        Assert.IsTrue(page.Preview.HasBody);

        // Un en-tête n'a pas d'aperçu ; sans la place, plus rien n'est choisi.
        page.SelectedRow = page.Rows[0];
        await page.LoadPreviewCommand.ExecutionTask!;
        Assert.IsNull(page.Preview);
        page.PageWidth = DashboardPageViewModel.SideColumnMinimum;
        Assert.IsNull(page.SelectedRow);
        await page.LoadPreviewCommand.ExecutionTask!;
        Assert.IsFalse(page.ShowsPreview);
    }

    [TestMethod]
    public void The_list_splits_in_two_cards_on_the_largest_screens()
    {
        var page = Page();
        page.Show(Sample(reminders: [Reminder("Cellule", previous: 0)]) with
        {
            Upcoming = [Item("Demain", ItemKind.Sheet, "J3")],
            Workload = [.. Enumerable.Range(0, 31).Select(offset => new WorkloadDay(Day.AddDays(offset), [], []))],
        });
        page.PageWidth = DashboardPageViewModel.SplitMinimum;
        Assert.AreEqual(TodayLayout.WithSplit, page.Layout);
        Same("En retard, 2 | Zèbre | Éléphant | Rappels de consolidation, 1 | Cellule", page.Rows.Select(Title));
        Same("Aujourd'hui, 2 | Douane | Fourmi | À venir — 7 jours, 1 | Demain", page.SecondRows.Select(Title));
        Assert.IsFalse(page.HasSideReminders, "les rappels sont dans la première carte");
        Assert.HasCount(14, page.Forecast);
        Assert.AreEqual("Zèbre", Title(page.SelectedRow!));

        page.PageWidth = DashboardPageViewModel.PreviewMinimum;
        Assert.AreEqual(TodayLayout.WithPreview, page.Layout);
        Assert.IsEmpty(page.SecondRows);
        Assert.IsTrue(page.HasSideReminders);
        Assert.HasCount(7, page.Forecast);
        Assert.AreEqual("Zèbre", Title(page.SelectedRow!), "la ligne choisie reste choisie");
    }

    [STATestMethod]
    public void Leaving_the_page_with_a_chosen_row_is_harmless()
    {
        var test = new TestShell();
        using var vaults = new TestVaults(AppMode.Development);
        var page = new DashboardPageViewModel(vaults.App.Reminders, vaults.App.Sheets, new FakeOpener());
        page.Show(Sample());
        var shell = new ShellViewModel(CorePages.All(new Dictionary<string, object> { [CorePages.Today] = page }), test.Appearance, test.Gallery);
        var window = Show(test, shell);
        try
        {
            // Un clic choisit la ligne avant de l'ouvrir : la page quittée se vide alors de cette ligne.
            var list = Named<ListBox>(window, "Items");
            list.SelectedItem = page.Rows.OfType<DueItemRow>().First();

            shell.Navigate(shell.Gallery);
            window.UpdateLayout();

            Assert.AreSame(shell.Gallery, shell.Current);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_row_opens_by_automation_and_a_header_does_not()
    {
        var test = new TestShell();
        var opener = new FakeOpener();
        using var vaults = new TestVaults(AppMode.Development);
        var page = new DashboardPageViewModel(vaults.App.Reminders, vaults.App.Sheets, opener);
        page.Show(Sample());
        var shell = new ShellViewModel(CorePages.All(new Dictionary<string, object> { [CorePages.Today] = page }), test.Appearance, test.Gallery);
        var window = Show(test, shell);
        try
        {
            var rows = UIElementAutomationPeer.CreatePeerForElement(Named<ListBox>(window, "Items")).GetChildren();

            Assert.IsInstanceOfType<DashboardGroup>(page.Rows[0]);
            Assert.IsNull(rows[0].GetPattern(PatternInterface.Invoke), "un en-tête se replie, il ne s'ouvre pas");
            Assert.IsEmpty(opener.Opened);
            ((IInvokeProvider)rows[1].GetPattern(PatternInterface.Invoke)).Invoke();
            UiThread.Until(() => opener.Opened.Count == 1);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void With_the_preview_a_click_chooses_and_a_double_click_opens()
    {
        var test = new TestShell();
        var opener = new FakeOpener();
        using var vaults = new TestVaults(AppMode.Development);
        var page = new DashboardPageViewModel(vaults.App.Reminders, vaults.App.Sheets, opener);
        page.Show(Sample());
        var shell = new ShellViewModel(CorePages.All(new Dictionary<string, object> { [CorePages.Today] = page }), test.Appearance, test.Gallery);
        var window = Show(test, shell);
        try
        {
            // La largeur vue par la page, sans dépendre de la taille de l'écran.
            page.PageWidth = DashboardPageViewModel.PreviewMinimum;
            window.UpdateLayout();
            UiThread.Until(() => page.ShowsPreview);
            TestShell.Flush();
            var list = Named<ListBox>(window, "Items");
            Assert.AreEqual(620, Named<Border>(window, "PreviewCard").ActualWidth);
            Assert.AreSame(page.SelectedRow, list.SelectedItem);
            Assert.IsTrue(Named<Notification>(window, "PreviewError").IsOpen, "aucun coffre n'est ouvert ici");

            // Un clic choisit la ligne, sans l'ouvrir.
            var container = (ListBoxItem)list.ItemContainerGenerator.ContainerFromItem(page.SelectedRow);
            container.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseUpEvent });
            Assert.IsEmpty(opener.Opened);
            var other = page.Rows.OfType<DueItemRow>().Last();
            list.SetCurrentValue(Selector.SelectedItemProperty, other);
            Assert.AreSame(other, page.SelectedRow);
            UiThread.Until(() => ReferenceEquals(page.Preview?.Row, other));
            TestShell.Flush();

            // Le double clic et le bouton de l'aperçu l'ouvrent ; le double clic sur un en-tête, non.
            list.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Control.MouseDoubleClickEvent });
            Assert.HasCount(1, opener.Opened);
            var review = Named<Button>(window, "ReviewNow");
            review.Command.Execute(review.CommandParameter);
            Assert.HasCount(2, opener.Opened);
            list.SetCurrentValue(Selector.SelectedItemProperty, page.Rows[0]);
            list.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Control.MouseDoubleClickEvent });
            Assert.HasCount(2, opener.Opened);
            Assert.AreSame(other, page.SelectedRow, "un en-tête ne change pas l'aperçu");

            // En deux cartes, une seule ligne reste choisie, et l'aperçu s'élargit.
            page.PageWidth = DashboardPageViewModel.SplitMinimum;
            window.UpdateLayout();
            TestShell.Flush();
            var second = Named<ListBox>(window, "SecondItems");
            Assert.AreEqual(840, Named<Border>(window, "PreviewCard").ActualWidth);
            Assert.IsNotNull(list.SelectedItem ?? second.SelectedItem);
            second.SetCurrentValue(Selector.SelectedItemProperty, page.SecondRows.OfType<DueItemRow>().First());
            Assert.AreSame(second.SelectedItem, page.SelectedRow);
            Assert.IsNull(list.SelectedItem);
            list.SetCurrentValue(Selector.SelectedItemProperty, page.Rows.OfType<DueItemRow>().First());
            Assert.AreSame(list.SelectedItem, page.SelectedRow);
            Assert.IsNull(second.SelectedItem);
            UiThread.Until(() => ReferenceEquals(page.Preview?.Row, page.SelectedRow));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// Rangée 32B : une ligne discrète dit combien d'éléments résistent, dans la colonne de droite, ou à la suite de la liste
    /// sans elle ; « Voir les pistes » ouvre Statistiques.
    /// </summary>
    [STATestMethod]
    [DataRow(false, 1440)]
    [DataRow(true, 470)]
    [DataRow(true, 2600)]
    public void Today_says_discreetly_how_many_items_resist(bool dark, int width)
    {
        var test = new TestShell(dark);
        using var vaults = new TestVaults(AppMode.Development);
        var opened = 0;
        var page = new DashboardPageViewModel(vaults.App.Reminders, vaults.App.Sheets, new FakeOpener()) { OpenResisting = () => opened++ };
        page.ShowResisting(4);
        var forecast = Enumerable.Range(0, 8).Select(offset => new WorkloadDay(Day.AddDays(offset), [Item($"Fiche {offset}", ItemKind.Sheet, "J3")], []));
        page.Show(Sample() with { Workload = [.. forecast], RecentReviews = [.. Enumerable.Range(0, 7).Select(age => new ReviewDay(Day.AddDays(-age), age))] }, []);
        var shell = new ShellViewModel(CorePages.All(new Dictionary<string, object> { [CorePages.Today] = page }), test.Appearance, test.Gallery);
        var window = Show(test, shell);
        try
        {
            window.Width = width;
            window.UpdateLayout();
            TestShell.Flush();
            if (window.Content is Panel { Background: null } root)
            {
                root.SetResourceReference(Panel.BackgroundProperty, "Kyf.Brush.Background");
                TestShell.Flush();
            }
            // Sans colonne de droite, la ligne vient à la suite de la liste : on y descend.
            var list = Descendants(window).OfType<ListBox>().First(found => ReferenceEquals(found.ItemsSource, page.Rows));
            list.ScrollIntoView(page.Rows[^1]);
            TestShell.Flush();
            ((FrameworkElement)window.Content).Capture($"aujourdhui-resistent-{width}-{(dark ? "sombre" : "clair")}");
            Assert.AreEqual("4 éléments résistent", page.ResistingLine);
            var buttons = Descendants(window).OfType<Button>().Where(button => button.Name == "SeeResisting" && button.IsVisible).ToList();
            Assert.HasCount(1, buttons, "une seule ligne, là où va la semaine");
            buttons[0].Command.Execute(null);
            Assert.AreEqual(1, opened);
            page.ShowResisting(0);
            Assert.IsFalse(page.HasResisting);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// « Ardoise » : le saphir d'un texte est la nuance qui se lit, au repos, sous la souris et enfoncé ; celui des traits et des
    /// fonds reste la couleur principale.
    /// </summary>
    [STATestMethod]
    [DataRow(470)]
    [DataRow(1440)]
    public void Today_reads_in_slate_at_rest_under_the_mouse_and_under_the_click(int width)
    {
        var test = new TestShell();
        test.Appearance.Preference = ThemePreference.Slate;
        using var vaults = new TestVaults(AppMode.Development);
        var page = new DashboardPageViewModel(vaults.App.Reminders, vaults.App.Sheets, new FakeOpener());
        page.ShowResisting(4);
        var forecast = Enumerable.Range(0, 8).Select(offset => new WorkloadDay(Day.AddDays(offset), [Item($"Fiche {offset}", ItemKind.Sheet, "J3")], []));
        page.Show(Sample(reminders: [Reminder("Cellule", previous: 0)]) with { HealthProblems = 1, Workload = [.. forecast], RecentReviews = [.. Enumerable.Range(0, 7).Select(age => new ReviewDay(Day.AddDays(-age), age))] }, []);
        var shell = new ShellViewModel(CorePages.All(new Dictionary<string, object> { [CorePages.Today] = page }), test.Appearance, test.Gallery);
        var window = Show(test, shell);
        try
        {
            window.Width = width;
            window.UpdateLayout();
            TestShell.Flush();
            if (window.Content is Panel { Background: null } root)
            {
                root.SetResourceReference(Panel.BackgroundProperty, "Kyf.Brush.Background");
                TestShell.Flush();
            }
            void Capture(string state) => ((FrameworkElement)window.Content).Capture($"aujourdhui-ardoise-{width}-{state}");
            var title = Descendants(window).OfType<TextBlock>().Single(text => text is { Name: "TileTitle", DataContext: DayTile { Kind: DayTileKind.Today } });
            var tile = Descendants(window).OfType<ToggleButton>().Single(button => button.Name == "Tile" && ReferenceEquals(button.DataContext, title.DataContext));
            List<(ButtonBase Button, Func<Brush> Text)> texts =
            [
                (tile, () => title.Foreground),
                .. Descendants(window).OfType<Button>().Where(button => button.Name is "HealthLink" or "SeeResisting" && button.IsVisible).Select(button => ((ButtonBase)button, (Func<Brush>)(() => button.Foreground))),
            ];
            Assert.IsGreaterThanOrEqualTo(2, texts.Count);

            // Tous les états d'abord, regardés et mesurés ; ce qui ne se lit pas se dit d'un coup.
            var unreadable = new List<string>();
            void Check(string state)
            {
                Capture(state);
                unreadable.AddRange(texts
                    .Select(text => (text.Button.Name, Ratio: ButtonStates.Contrast(text.Button, text.Text())))
                    .Where(check => check.Ratio < ContrastRequirements.Text)
                    .Select(check => $"{check.Name}, {state} : {check.Ratio:0.00}"));
            }

            Check("repos");
            texts.ForEach(text => ButtonStates.Hover(text.Button));
            Check("survol");
            texts.ForEach(text => ButtonStates.Press(text.Button));
            Check("enfonce");
            texts.ForEach(text => ButtonStates.Press(text.Button, pressed: false));
            tile.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            TestShell.Flush();
            Assert.AreSame(tile.FindResource("Kyf.Brush.NavigationActiveBackground"), tile.Background);
            Assert.AreSame(tile.FindResource("Kyf.Brush.Primary"), tile.BorderBrush, "le contour, lui, garde la couleur principale");
            Check("choisie");
            Assert.IsEmpty(unreadable, string.Join('\n', unreadable));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// Une seule carte, celle de la liste du jour : le compte du jour n'est plus encadré, les avertissements sont des lignes
    /// (celui du coffre avec son lien), et la colonne de droite sépare ses parties par de l'espace et un filet.
    /// </summary>
    [STATestMethod]
    [DataRow(false, 470)]
    [DataRow(true, 470)]
    [DataRow(false, 900)]
    [DataRow(false, 1440)]
    [DataRow(true, 1440)]
    [DataRow(true, 2600)]
    [DataRow(false, 1700)]
    [DataRow(false, 2600)]
    [DataRow(true, 3440)]
    public void Today_frames_only_the_list_and_the_vault_warning_is_a_line_with_its_link(bool dark, int width)
    {
        var test = new TestShell(dark);
        var opener = new FakeOpener();
        using var vaults = new TestVaults(AppMode.Development);
        var page = new DashboardPageViewModel(vaults.App.Reminders, vaults.App.Sheets, opener, [new Widget(1, "Citation du jour")]);
        var forecast = Enumerable.Range(0, 8).Select(offset => new WorkloadDay(Day.AddDays(offset), [Item($"Fiche {offset}", ItemKind.Sheet, "J3")], []));
        page.Show(
            Sample(reminders: [Reminder("Cellule", previous: 0)]) with { HealthProblems = 1, UnservedPriorities = 2, Workload = [.. forecast], RecentReviews = [.. Enumerable.Range(0, 7).Select(age => new ReviewDay(Day.AddDays(-age), age))] },
            [new DashboardCard("Citation du jour", "Le cœur a ses raisons que la raison ne connaît point.", "Blaise Pascal")]);
        var shell = new ShellViewModel(CorePages.All(new Dictionary<string, object> { [CorePages.Today] = page }), test.Appearance, test.Gallery);
        var window = Show(test, shell);
        try
        {
            window.Width = width;
            window.UpdateLayout();
            TestShell.Flush();
            var view = Descendants(window).OfType<DashboardPage>().Single();
            // La fenêtre peint le fond de l'application ; la capture ne prend que son contenu, qui le reçoit ici pour se lire comme à l'écran.
            if (window.Content is Panel { Background: null } root)
            {
                root.SetResourceReference(Panel.BackgroundProperty, "Kyf.Brush.Background");
                TestShell.Flush();
            }
            ((FrameworkElement)window.Content).Capture($"aujourdhui-{width}-{(dark ? "sombre" : "clair")}");

            // Le compte du jour : sans cadre, et toujours dit au lecteur d'écran.
            var hero = Named<Border>(window, "Hero");
            Assert.IsNull(hero.Background);
            Assert.AreEqual(default, hero.BorderThickness);
            Assert.AreEqual(page.Subtitle, AutomationProperties.GetName(hero));

            // Une seule carte, à toutes les largeurs : la liste à réviser. Sur un très grand écran, sa suite est dans la même
            // carte, après un filet, et l'aperçu n'a pas de cadre.
            var cards = Descendants(view).OfType<Card>().Where(card => card.IsVisible).ToList();
            Assert.HasCount(1, cards, $"une seule carte, la liste ({page.Layout})");
            Assert.AreEqual("ListCard", cards[0].Name);
            Assert.IsFalse(Descendants(Named<DockPanel>(window, "Side")).OfType<Card>().Any(), "plus aucune carte dans la colonne de droite");
            var divider = view.FindResource("Kyf.Brush.Divider");
            if (page.Layout == TodayLayout.WithSplit)
            {
                var second = Named<ListBox>(window, "SecondItems");
                Assert.IsTrue(second.IsVisible);
                Assert.IsTrue(Descendants(cards[0]).Contains(second), "la suite de la liste est dans la même carte");
                var line = (Border)VisualTreeHelper.GetParent(second);
                Assert.AreEqual((new Thickness(1, 0, 0, 0), divider), (line.BorderThickness, line.BorderBrush), "un filet entre les deux moitiés");
            }
            if (page.ShowsPreview)
            {
                var preview = Named<Border>(window, "PreviewCard");
                Assert.IsTrue(preview.IsVisible);
                Assert.AreEqual((new Thickness(1, 0, 0, 0), divider), (preview.BorderThickness, preview.BorderBrush), "l'aperçu, sans cadre, après un filet");
                Assert.IsNull(preview.Background);
            }

            // Chaque fiche de la liste a son filet au-dessus, comme sur la maquette.
            var rows = Descendants(Named<ListBox>(window, "Items")).OfType<ContentPresenter>().Where(presenter => presenter.Content is DueItemRow).ToList();
            Assert.IsNotEmpty(rows);
            foreach (var row in rows)
            {
                var line = (Border)VisualTreeHelper.GetChild(row, 0);
                Assert.AreEqual((new Thickness(0, 1, 0, 0), divider), (line.BorderThickness, line.BorderBrush));
            }

            // Deux avertissements tiennent en une ligne (rangée 40B), qui se déplie sur place ; le lecteur d'écran sait son état.
            var health = Named<Grid>(window, "HealthWarning");
            var warning = view.FindResource("Kyf.Brush.Warning");
            var header = Named<ToggleButton>(window, "WarningsHeader");
            Assert.IsTrue(header.IsVisible);
            Assert.AreEqual("2 points d'attention", AutomationProperties.GetName(header));
            Assert.AreEqual("2 points d'attention", Named<TextBlock>(window, "WarningsTitle").Text);
            Assert.AreSame(warning, Named<TextBlock>(window, "WarningsTitle").Foreground);
            Assert.IsGreaterThanOrEqualTo(44d, header.ActualHeight, "une cible de 44 pixels");
            Assert.IsFalse(header.IsChecked);
            Assert.IsFalse(health.IsVisible);
            Assert.IsFalse(Named<Grid>(window, "PriorityWarning").IsVisible);
            header.Command.Execute(null);
            TestShell.Flush();
            Assert.IsTrue(header.IsChecked);
            ((FrameworkElement)window.Content).Capture($"aujourdhui-{width}-{(dark ? "sombre" : "clair")}-deplie");

            // L'avertissement du coffre : une ligne dans sa couleur, le lien en bouton qui mène à « Santé du coffre ».
            Assert.IsTrue(health.IsVisible);
            Assert.IsTrue(Named<Grid>(window, "PriorityWarning").IsVisible);
            var text = Named<TextBlock>(window, "HealthText");
            Assert.AreEqual(page.HealthWarning, text.Text);
            Assert.AreSame(warning, text.Foreground, "dans la couleur des avertissements");
            var dot = health.Children.OfType<System.Windows.Shapes.Ellipse>().Single();
            Assert.AreSame(warning, dot.Fill);
            Assert.IsFalse(dot.IsVisible, "le point est celui de la ligne qui les réunit");
            Assert.IsLessThanOrEqualTo(view.ActualWidth, text.TranslatePoint(new Point(text.ActualWidth, 0), view).X, "la ligne passe à la ligne plutôt que de dépasser");
            var link = Named<Button>(window, "HealthLink");
            Assert.AreEqual(DashboardText.SeeHealth, AutomationProperties.GetName(link));
            // Le lien se reconnaît sans sa couleur : un chevron le suit (rangée 40, ajustement).
            Assert.AreEqual("Voir dans Santé du coffre", Descendants(link).OfType<TextBlock>().First().Text);
            Assert.AreSame(view.FindResource("Kyf.Brush.PrimaryText"), link.Foreground);
            var chevron = Named<Icon>(link, "HealthLinkChevron");
            Assert.IsTrue(chevron.IsVisible);
            Assert.AreSame(link.Foreground, chevron.Foreground);
            Assert.IsGreaterThanOrEqualTo(44d, link.ActualHeight, "une cible de 44 pixels");
            Assert.IsLessThanOrEqualTo(view.ActualWidth + 0.5, link.TranslatePoint(new Point(link.ActualWidth, 0), view).X, "le lien tient dans la vue");
            if (page.HasRoom)
            {
                Assert.AreEqual(text.TranslatePoint(default, view).Y + (text.ActualHeight / 2), link.TranslatePoint(default, view).Y + (link.ActualHeight / 2), 12, "à la suite du texte");
            }
            else
            {
                Assert.IsGreaterThan(text.TranslatePoint(default, view).Y, link.TranslatePoint(default, view).Y, "dessous, à l'étroit");
            }
            link.Command.Execute(null);
            Assert.AreEqual("santé", opener.Opened.Single());
            Assert.IsFalse(Descendants(view).OfType<Notification>().Any(notification => notification.Name is "HealthWarning" or "PriorityWarning"), "plus de bandeau pour un avertissement");
            Assert.AreEqual(page.PriorityWarning, Named<TextBlock>(window, "PriorityText").Text);
            Assert.AreSame(warning, Named<TextBlock>(window, "PriorityText").Foreground);

            var side = Named<DockPanel>(window, "Side");
            if (page.Layout == TodayLayout.OneColumn)
            {
                Assert.IsFalse(side.IsVisible, "étroite : la colonne passe sous la liste");
            }
            else
            {
                // La colonne de droite : 300 pixels, un filet sous chaque partie, sauf la dernière ; l'encart d'un module a le sien au-dessus.
                Assert.AreEqual(300d, side.ActualWidth);
                foreach (var name in new[] { "RemindersSection", "ForecastSection" })
                {
                    var section = Named<Border>(side, name);
                    Assert.AreEqual(new Thickness(0, 0, 0, 1), section.BorderThickness, name);
                    Assert.AreSame(divider, section.BorderBrush, name);
                    Assert.IsNull(section.Background, name);
                }
                Assert.AreEqual(default, Named<Border>(side, "WeekSection").BorderThickness);
                var aside = Named<Border>(Named<ItemsControl>(window, "Cards"), "Aside");
                Assert.AreEqual(new Thickness(0, 1, 0, 0), aside.BorderThickness);
                Assert.IsNull(aside.Background);
                var titles = Descendants(side).OfType<TextBlock>().Where(block => AutomationProperties.GetHeadingLevel(block) == AutomationHeadingLevel.Level2).Select(block => block.Text);
                Same($"{DashboardText.Reminders} | {DashboardText.Forecast} | {DashboardText.ThisWeek}", titles);
            }

            // Le bouton de la colonne (rangée 40A) : là où elle tient, et seulement là ; repliée, la liste prend sa place
            // et le bouton reste au même endroit pour la rouvrir.
            var toggle = Named<Button>(window, "SideToggle");
            if (page.Layout == TodayLayout.OneColumn)
            {
                Assert.IsFalse(toggle.IsVisible);
                Assert.IsFalse(Named<Border>(window, "SideHost").IsVisible);
                return;
            }
            Assert.IsTrue(toggle.IsVisible);
            Assert.AreEqual(DashboardText.FoldSide, AutomationProperties.GetName(toggle));
            Assert.AreEqual(DashboardText.FoldSide, toggle.ToolTip);
            var place = toggle.TranslatePoint(default, view);
            var listWidth = Named<Card>(window, "ListCard").ActualWidth;
            var layout = page.Layout;
            toggle.Command.Execute(null);
            window.UpdateLayout();
            TestShell.Flush();
            ((FrameworkElement)window.Content).Capture($"aujourdhui-{width}-{(dark ? "sombre" : "clair")}-repliee");
            Assert.IsTrue(page.IsSideFolded);
            Assert.AreEqual(Visibility.Hidden, side.Visibility, "ni visible ni atteinte");
            Assert.AreEqual(DashboardPageViewModel.SideStripBreadth, Named<Border>(window, "SideHost").ActualWidth);
            Assert.IsTrue(toggle.IsVisible, "le bouton reste pour rouvrir");
            Assert.AreEqual(place, toggle.TranslatePoint(default, view), "au même endroit");
            Assert.AreEqual(DashboardText.ShowSide, AutomationProperties.GetName(toggle));
            Assert.IsLessThanOrEqualTo(view.ActualWidth + 0.5, toggle.TranslatePoint(new Point(toggle.ActualWidth, 0), view).X);
            if (page.Layout == layout)
            {
                Assert.IsGreaterThan(listWidth, Named<Card>(window, "ListCard").ActualWidth, "la liste prend la place rendue");
            }
            Assert.IsTrue(page.Rows.OfType<ReminderRow>().Any(), "les rappels reviennent dans la liste");
            Assert.HasCount(1, Descendants(view).OfType<Card>().Where(card => card.IsVisible).ToList());
            toggle.Command.Execute(null);
            window.UpdateLayout();
            TestShell.Flush();
            Assert.AreEqual(Visibility.Visible, side.Visibility);
            Assert.AreEqual(layout, page.Layout);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void The_view_keeps_within_the_width_of_the_window()
    {
        var test = new TestShell();
        var opener = new FakeOpener();
        using var vaults = new TestVaults(AppMode.Development);
        var page = new DashboardPageViewModel(vaults.App.Reminders, vaults.App.Sheets, opener, [new Widget(1, "Citation du jour")]);
        var forecast = Enumerable.Range(0, 8).Select(offset => new WorkloadDay(Day.AddDays(offset), [Item($"Fiche {offset}", ItemKind.Sheet, "J3")], []));
        page.Show(
            Sample(reminders: [Reminder("Cellule", previous: 0)]) with { Workload = [.. forecast], RecentReviews = [.. Enumerable.Range(0, 7).Select(age => new ReviewDay(Day.AddDays(-age), age))] },
            [new DashboardCard("Citation du jour", "Le cœur a ses raisons", "Blaise Pascal"), new DashboardCard("Sans auteur", "Un texte", null)]);
        var shell = new ShellViewModel(CorePages.All(new Dictionary<string, object> { [CorePages.Today] = page }), test.Appearance, test.Gallery);
        var window = Show(test, shell);
        try
        {
            // Assez large : la colonne latérale, et le rappel s'y ouvre.
            var side = Named<DockPanel>(window, "Side");
            Assert.AreEqual(TodayLayout.WithSide, page.Layout);
            Assert.AreEqual(Visibility.Visible, side.Visibility);
            var reminder = Descendants(Named<ItemsControl>(window, "SideReminders")).OfType<Button>().Single();
            Assert.StartsWith("Rappel, Cellule", AutomationProperties.GetName(reminder));
            reminder.Command.Execute(reminder.CommandParameter);
            Assert.IsInstanceOfType<PendingReminder>(opener.Opened.Single());
            Assert.HasCount(7, Descendants(Named<ItemsControl>(window, "Forecast")).OfType<Border>().Where(border => border.Name == "Dot").ToList());
            // « À venir » mène à la Charge ; un jour l'y ouvre sur lui.
            var forecastTitle = Named<Button>(window, "ForecastTitle");
            Assert.AreEqual(DashboardText.Forecast, AutomationProperties.GetName(forecastTitle));
            forecastTitle.Command.Execute(null);
            var days = Descendants(Named<ItemsControl>(window, "Forecast")).OfType<Button>().Where(button => button.Name == "ForecastDay").ToList();
            Assert.HasCount(7, days);
            days[2].Command.Execute(days[2].CommandParameter);
            CollectionAssert.AreEqual(new object[] { ("charge", DashboardFilter.All), ("charge", DashboardFilter.All, Day.AddDays(3)) }, opener.Opened.Skip(1).ToList());
            Assert.HasCount(7, Descendants(Named<ItemsControl>(window, "Week")).OfType<Border>().Where(border => border.Name == "Bar").ToList());
            var credits = Descendants(Named<ItemsControl>(window, "Cards")).OfType<TextBlock>().Where(text => text.Name == "Credit");
            Same("Blaise Pascal · Citation du jour | Sans auteur", credits.Select(credit => string.Concat(credit.Inlines.OfType<Run>().Select(run => run.Text))));

            // Le tri : le menu s'ouvre sous le bouton ; un clic hors d'un tri ne change rien.
            var sort = Named<Button>(window, "SortButton");
            var menu = sort.ContextMenu;
            sort.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            TestShell.Flush();
            Assert.IsTrue(menu.IsOpen);
            Assert.AreSame(sort, menu.PlacementTarget);
            Assert.AreEqual(PlacementMode.Bottom, menu.Placement);
            menu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.AreSame(page.Sorts[0], page.SelectedSort);
            ((MenuItem)menu.ItemContainerGenerator.ContainerFromItem(page.Sorts[4])).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.AreSame(page.Sorts[4], page.SelectedSort);
            menu.IsOpen = false;

            // Étroite : une colonne, le résumé sous le titre, jamais de défilement horizontal.
            window.Width = 420;
            window.UpdateLayout();
            TestShell.Flush();
            Assert.AreEqual(TodayLayout.OneColumn, page.Layout);
            Assert.IsFalse(side.IsVisible);
            var list = Named<ListBox>(window, "Items");
            Assert.AreEqual(0, Descendants(list).OfType<ScrollViewer>().First().ScrollableWidth);
            var hero = Named<Border>(window, "Hero");
            Assert.IsGreaterThan(Named<TextBlock>(window, "Heading").TranslatePoint(new Point(), window).Y, hero.TranslatePoint(new Point(), window).Y, "le résumé passe sous le titre");
            Assert.IsLessThanOrEqualTo(window.ActualWidth, hero.TranslatePoint(new Point(hero.ActualWidth, 0), window).X);
            Assert.IsGreaterThan(window.ActualWidth / 2, Named<Button>(window, "StartButton").ActualWidth, "le bouton prend toute la largeur");
            // La liste d'abord : le tri se réduit à son icône, le pied de liste disparaît, le retard passe sous le titre.
            Assert.IsFalse(page.HasRoom);
            Assert.AreEqual(Visibility.Collapsed, Named<TextBlock>(window, "Footer").Visibility);
            Assert.AreEqual(Visibility.Collapsed, Named<StackPanel>(window, "SortChoice").Visibility);
            Assert.AreEqual(0, Grid.GetColumn(Named<StackPanel>(list, "Timing")));
            Assert.AreEqual(1, Grid.GetRow(Named<StackPanel>(list, "Timing")));

            // La suite de la liste se lit, mais ne se choisit pas.
            var extras = page.Rows.OfType<DashboardExtras>().Single();
            list.ScrollIntoView(extras);
            list.UpdateLayout();
            TestShell.Flush();
            list.SetCurrentValue(Selector.SelectedItemProperty, extras);
            Assert.IsNull(list.SelectedItem);
            Assert.IsNotNull(Named<ItemsControl>(list, "Week"));
            list.SetCurrentValue(Selector.SelectedItemProperty, page.Rows[1]);
            Assert.AreSame(page.Rows[1], list.SelectedItem);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void Two_thousand_overdue_sheets_are_displayed_quickly()
    {
        var test = new TestShell();
        var page = Page();
        var shell = new ShellViewModel(CorePages.All(new Dictionary<string, object> { [CorePages.Today] = page }), test.Appearance, test.Gallery);
        var window = Show(test, shell);
        try
        {
            var many = Empty() with
            {
                Overdue = [.. Enumerable.Range(0, 2000).Select(n => Item($"Fiche {n}", ItemKind.Sheet, "J3", daysLate: 1 + (n % 30)))],
                ActiveSheets = 2000,
            };
            var list = Named<ListBox>(window, "Items");

            // La meilleure de trois présentations : sur la machine partagée de la CI, une mesure isolée
            // peut être ralentie par à-coups.
            var best = TimeSpan.MaxValue;
            for (var display = 0; display < 3; display++)
            {
                var clock = Stopwatch.StartNew();
                page.Show(many);
                list.UpdateLayout();
                clock.Stop();
                best = clock.Elapsed < best ? clock.Elapsed : best;
            }

            Assert.HasCount(2001, page.Rows);
            var realized = Enumerable.Range(0, page.Rows.Count).Count(index => list.ItemContainerGenerator.ContainerFromIndex(index) is not null);
            Assert.IsLessThan(100, realized, "la liste est virtualisée");
            // Critère de J6 : moins de 300 ms en tout ; le calcul en prend moins de 150 (DashboardTests du coffre).
            Assert.IsLessThan(TimeSpan.FromMilliseconds(150), best, $"Affichage : {best.TotalMilliseconds:0} ms");
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Un encart de module : quelque chose à montrer, ou rien aujourd'hui.</summary>
    private sealed class Widget(int order, string? title) : IDashboardWidget
    {
        public string Id => $"encart-{order}";

        public int Order => order;

        public DashboardCard? Card() => title is null ? null : new DashboardCard(title, "Un texte", null);
    }

    private static string Title(object row) => row switch
    {
        DueItemRow item => item.Item.Title,
        ReminderRow reminder => reminder.Title,
        _ => row.ToString()!,
    };

    private static void Same(string expected, IEnumerable<string> actual, string message = "") =>
        Assert.AreEqual(expected, string.Join(" | ", actual), message);

    private static DashboardPageViewModel Page()
    {
        var test = new TestVaults(AppMode.Development);
        test.Dispose();
        return new DashboardPageViewModel(test.App.Reminders, test.App.Sheets, new FakeOpener());
    }

    private static ShellWindow Show(TestShell test, ShellViewModel shell)
    {
        var window = new ShellWindow(shell) { ShowActivated = true, Left = -10000, Top = -10000, Width = 1200, Height = 800, WindowStartupLocation = WindowStartupLocation.Manual };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Show();
        window.Activate();
        TestShell.Flush();
        return window;
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            Assert.IsLessThan(deadline, DateTime.UtcNow, "délai dépassé");
            await Task.Yield();
        }
    }

    private static void Press(UIElement element, Key key) =>
        element.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(element), 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });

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

    private static DueItem Item(string title, ItemKind kind, string step, int daysLate = 0, int cycle = 1, string? excerpt = null, string? term = null, string? comment = null, int lastReviewDay = 1) =>
        new(kind, $"id-{title}", $"fiche-{title}", title, excerpt, term, ["Mitose", "Étapes"], comment, "Biologie", [], step, Day, daysLate, new DateOnly(2026, 10, lastReviewDay), cycle, true);

    private static PendingReminder Reminder(string title, int previous) =>
        new($"fiche-{title}", title, "Biologie", [], new DateOnly(2026, 9, 1), Day, previous);

    private static Dashboard Empty() =>
        new(Day, [], [], [], [], [], [], 2, false, [], new DateOnly(2026, 10, 12), 3, 0, 0, 0, false, false);

    /// <summary>
    /// Deux retards et deux éléments du jour, dans l'ordre du coffre ; chaque tri change l'ordre
    /// d'au moins un groupe.
    /// </summary>
    private static Dashboard Sample(ImmutableArray<PendingReminder> reminders = default) => Empty() with
    {
        Overdue = [Item("Zèbre", ItemKind.Sheet, "J7", daysLate: 3, cycle: 2, lastReviewDay: 3), Item("Éléphant", ItemKind.Passage, "J1", daysLate: 1, excerpt: "trompe", lastReviewDay: 5)],
        Today = [Item("Douane", ItemKind.Sheet, "J3", cycle: 3, lastReviewDay: 2), Item("Fourmi", ItemKind.Passage, "J14", cycle: 5, excerpt: "colonie", lastReviewDay: 1)],
        Reminders = reminders.IsDefault ? [] : reminders,
    };
}
