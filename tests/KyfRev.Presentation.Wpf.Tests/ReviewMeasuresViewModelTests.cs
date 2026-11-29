using System.Collections.Immutable;
using System.Windows;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Domain.Reviews;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>Ce que disent les mesures de la révision (rangées 32A, 32B, 32E), sans les montrer.</summary>
[TestClass]
public sealed class ReviewMeasuresViewModelTests
{
    private static readonly DateOnly Today = new(2026, 11, 28);

    [TestMethod]
    public void The_retention_says_its_most_fragile_step_for_the_vault_a_folder_or_a_tag()
    {
        var retention = new RetentionViewModel();
        retention.Show(ReviewMeasuresTests.Measures().History);

        Assert.IsTrue(retention.IsVault);
        Assert.IsFalse(retention.HasChoices);
        Assert.AreEqual("À J14 : ", retention.HeadlinePlace);
        StringAssert.EndsWith(retention.HeadlineTail, "du coffre.", StringComparison.Ordinal);
        Assert.AreEqual("Ce qui reste à chaque étape, tout le coffre, 12 semaines", retention.TableName);
        Assert.AreEqual("J1 J3 J7 J14 J30 Rappels", string.Join(" ", retention.Columns.Select(column => column.Label)));
        Assert.AreEqual("Anglais|Histoire|Réseau|Sciences", string.Join("|", retention.AllRows.Select(row => row.Choice.Label)));
        Assert.IsFalse(retention.AllRows.Any(row => row.IsChosen), "tout le coffre : aucune ligne choisie");

        retention.IsFolder = true;
        Assert.AreEqual("Anglais", retention.Choice?.Label, "le premier dossier");
        Assert.AreEqual("À J14 en Anglais : ", retention.HeadlinePlace);
        Assert.AreEqual("41 % d'oublis sur 32 révisions.", retention.HeadlineFigures);
        Assert.AreEqual(" C'est l'étape la plus fragile de ce dossier.", retention.HeadlineTail);
        var j14 = retention.Lines[3];
        Assert.IsTrue(j14.IsFragile);
        Assert.AreEqual("59 %", j14.Validated);
        Assert.AreEqual("41 %", j14.Forgotten);
        Assert.AreEqual("32", j14.Reviews);
        Assert.AreEqual("59 % validées, 41 % oubliées", j14.Share);
        Assert.AreEqual(new GridLength(19 / 32.0, GridUnitType.Star), j14.ValidatedWidth);
        Assert.AreEqual(1 - (19 / 32.0), j14.ForgottenWidth.Value, 1e-9);
        var j30 = retention.Lines[4];
        Assert.IsTrue(j30.IsTooFew);
        Assert.AreEqual("—", j30.Validated);
        Assert.AreEqual(MeasuresText.TooFew, j30.Share);
        Assert.IsTrue(retention.AllRows.Single(row => row.IsChosen).Choice.Value == "Anglais");
        var english = retention.AllRows[0];
        Assert.AreEqual("41 % sur 32", english.Cells[3].Spoken);
        Assert.IsTrue(english.Cells[3].IsFragile);
        Assert.AreEqual("trop peu (14)", english.Cells[4].Spoken);
        Assert.AreEqual("—", retention.AllRows[1].Cells[0].Figure, "aucune révision à cette étape");
        Assert.AreEqual("Choisir Anglais en haut", english.ChooseName);

        retention.Choice = retention.Choices.Single(choice => choice.Value == "Sciences/Biologie");
        Assert.AreEqual("Sciences › Biologie", retention.Choice.ToString());
        Assert.IsTrue(retention.AllRows.Single(row => row.IsChosen).Choice.Value == "Sciences", "le dossier du premier niveau qui le contient");

        retention.IsTag = true;
        Assert.AreEqual("bac", retention.Choice?.Value);
        Assert.AreEqual("À J14 avec l'étiquette bac : ", retention.HeadlinePlace);
        Assert.AreEqual(MeasuresText.AllTagsTitle, retention.AllTitle);
        Assert.AreEqual(MeasuresText.TagColumn, retention.AllColumn);
        StringAssert.EndsWith(retention.HeadlineTail, "de cette étiquette.", StringComparison.Ordinal);
        Assert.AreEqual("Ce qui reste à chaque étape, étiquette bac, 12 semaines", retention.TableName);

        retention.IsFourWeeks = true;
        Assert.AreEqual(4, retention.Weeks);
        Assert.AreEqual(" · part d'oublis, sur 4 semaines", retention.AllPeriod);
        retention.IsYear = true;
        Assert.IsTrue(retention.IsYear);
        retention.IsTwelveWeeks = true;
        Assert.IsTrue(retention.IsTwelveWeeks);
        retention.IsYear = false;
        Assert.IsTrue(retention.IsTwelveWeeks, "décocher ne choisit rien");

        retention.IsVault = true;
        retention.ChooseRowCommand.Execute(retention.AllRows.Single(row => row.Choice.Value == "Réseau"));
        Assert.IsTrue(retention.IsFolder, "une ligne choisie depuis tout le coffre passe au dossier");
        Assert.AreEqual("Réseau", retention.Choice?.Value);
        retention.ChooseRowCommand.Execute(null);
        Assert.AreEqual("Réseau", retention.Choice?.Value);

        retention.Forget();
        Assert.IsEmpty(retention.Lines);
        Assert.IsFalse(retention.HasAllRows);
        Assert.IsTrue(retention.IsVault);
        Assert.AreEqual(Retention.DefaultWeeks, retention.Weeks);
        retention.IsFolder = true;
        Assert.IsEmpty(retention.Choices, "sans historique, rien à choisir");
        Assert.ThrowsExactly<ArgumentNullException>(() => retention.Show(null!));
    }

    [TestMethod]
    public void Without_enough_reviews_or_without_forgetting_the_headline_says_so()
    {
        var retention = new RetentionViewModel();
        retention.Show(new ReviewHistory(Today, ["J1", "J3"], [Item("a", [.. Enumerable.Repeat(new RecallMark(Today, "J1", false), 5)])]));
        Assert.AreEqual(MeasuresText.NotEnoughOf(12), retention.HeadlinePlace);
        Assert.AreEqual(string.Empty, retention.HeadlineFigures);

        retention.Show(new ReviewHistory(Today, ["J1", "J3"], [Item("a", [.. Enumerable.Repeat(new RecallMark(Today, "J1", false), 25)])]));
        Assert.AreEqual(MeasuresText.NothingForgottenOf(12), retention.HeadlinePlace);

        retention.Show(new ReviewHistory(Today, ["J1"], [Item("a", [new RecallMark(Today.AddDays(-200), "J1", false)])]));
        Assert.IsEmpty(retention.AllRows, "rien sur la période : pas de ligne");
    }

    [TestMethod]
    public void Narrow_the_labels_shorten()
    {
        var retention = new RetentionViewModel();
        Assert.AreEqual(MeasuresText.ScopeVault, retention.VaultLabel);
        Assert.AreEqual("12 semaines", retention.TwelveWeeksLabel);
        Assert.AreEqual(MeasuresText.ForgottenColumn, retention.ForgottenHeader);
        Assert.AreEqual(MeasuresText.Note, retention.Note);

        retention.IsCompact = true;

        Assert.AreEqual(MeasuresText.ScopeVaultShort, retention.VaultLabel);
        Assert.AreEqual("4 sem.", retention.FourWeeksLabel);
        Assert.AreEqual("12 sem.", retention.TwelveWeeksLabel);
        Assert.AreEqual("52 sem.", retention.YearLabel);
        Assert.AreEqual(MeasuresText.ForgottenColumnShort, retention.ForgottenHeader);
        Assert.AreEqual(MeasuresText.NoteShort, retention.Note);
        Assert.AreEqual(MeasuresText.NoFolder, RetentionViewModel.FolderLabel(string.Empty));
        Assert.AreEqual(0, RetentionViewModel.PercentOf(3, 0));
    }

    [TestMethod]
    public async Task A_resisting_item_says_what_is_known_and_offers_paths()
    {
        var resisting = new ResistanceViewModel();
        var measures = ReviewMeasuresTests.Measures();
        resisting.Show(measures.Resisting, 4, Today);

        Assert.IsTrue(resisting.HasRows);
        Assert.AreEqual(3, resisting.Count);
        Assert.AreEqual("Signalés après 4 oublis", resisting.ThresholdText);
        StringAssert.StartsWith(resisting.Intro, "Ces éléments ont été oubliés au moins 4 fois.", StringComparison.Ordinal);
        var subjunctive = resisting.Rows[0];
        Assert.AreEqual("Le subjonctif présent", subjunctive.Title);
        Assert.AreEqual("Fiche · Espagnol · 5 oublis sur 9 révisions · le dernier à J7, le 24 nov.", subjunctive.Meta);
        Assert.AreEqual("Fiche · Espagnol · 5 oublis sur 9 révisions", subjunctive.ShortMeta);
        Assert.AreEqual("Longue : 7 parties, 1 150 mots.", subjunctive.Fact);
        Assert.AreEqual("Découper la fiche…|Ajouter une question|Ajouter une image", string.Join("|", subjunctive.Paths.Select(path => path.Label)));
        Assert.AreEqual(ResistPathKind.Split, subjunctive.FirstPath.Kind);
        Assert.HasCount(3, subjunctive.ShownPathsList);
        Assert.AreEqual(ResistanceText.SplitHelp, subjunctive.FirstPath.Help);
        Assert.AreEqual(ResistanceText.Dismiss, subjunctive.DismissLabel);
        Assert.AreEqual("Pistes pour Le subjonctif présent", subjunctive.MoreName);
        var ospf = resisting.Rows[1];
        Assert.AreEqual("Oubliée 3 fois le même jour que « EIGRP ».", ospf.Fact);
        Assert.AreEqual(ResistPathKind.AddQuestion, ospf.FirstPath.Kind);
        Assert.AreEqual(ResistanceText.AddQuestionHelp, ospf.FirstPath.Help);
        Assert.AreEqual(ResistanceText.AddImageHelp, ospf.Paths[1].Help);
        var chain = resisting.Rows[2];
        Assert.AreEqual("« la chaîne respiratoire »", chain.Title);
        Assert.AreEqual(ResistanceText.NoComment, chain.Fact);
        StringAssert.EndsWith(chain.Meta, "le dernier à J1, hier", StringComparison.Ordinal);
        Assert.AreEqual(ResistanceText.DismissMasculine, chain.DismissLabel);
        Assert.AreEqual("aujourd'hui", ResistRow.DayOf(Today, Today));

        var written = new List<string>();
        var dismissed = new List<string>();
        var split = new List<(string Sheet, string Parts)>();
        var reloaded = 0;
        resisting.WriteSheet = written.Add;
        resisting.Dismissed = dismissed.Add;
        await resisting.TakeCommand.ExecuteAsync(subjunctive.FirstPath);
        Assert.IsFalse(resisting.IsSplitting, "sans découpage possible, rien ne s'ouvre");
        resisting.PlanOf = sheet => sheet == "f_sub"
            ? Outcome.Of<IReadOnlyList<SheetSplitPart>>([new(0, string.Empty, 40, false), new(1, "Les verbes", 300, false), new(2, "Les exceptions", 200, true)])
            : Outcome.Refused<IReadOnlyList<SheetSplitPart>>("Fiche introuvable.");
        resisting.SplitSheet = (sheet, parts) =>
        {
            split.Add((sheet, string.Join(",", parts)));
            return Outcome.Of<IReadOnlyList<string>>(["f_new"]);
        };
        resisting.Reload = () =>
        {
            reloaded++;
            return Task.CompletedTask;
        };
        var settings = 0;
        resisting.OpenSettings = () => settings++;

        await resisting.TakeCommand.ExecuteAsync(ospf.Paths[1]);
        Assert.AreEqual("f_net", written.Single(), "une définition s'écrit dans sa fiche");
        await resisting.TakeCommand.ExecuteAsync(subjunctive.FirstPath);
        Assert.IsTrue(resisting.IsSplitting);
        Assert.AreEqual("Découper « Le subjonctif présent »", resisting.SplitTitle);
        Assert.AreEqual("Début de la fiche|Les verbes|Les exceptions", string.Join("|", resisting.SplitParts.Select(part => part.Label)));
        Assert.AreEqual("False True False", string.Join(" ", resisting.SplitParts.Select(part => part.IsChosen)), "le début et la partie annotée restent");
        StringAssert.Contains(resisting.SplitParts[2].Note, "reste dans la fiche", StringComparison.Ordinal);
        Assert.AreEqual("300 mots", resisting.SplitParts[1].Note);
        await resisting.AnswerSplitCommand.ExecuteAsync(false);
        Assert.IsFalse(resisting.IsSplitting);
        Assert.IsEmpty(split, "« Annuler » ne change rien");
        await resisting.TakeCommand.ExecuteAsync(subjunctive.FirstPath);
        await resisting.AnswerSplitCommand.ExecuteAsync(true);
        Assert.AreEqual(("f_sub", "1"), split.Single());
        Assert.AreEqual("Une fiche faite de Le subjonctif présent, à la même étape.", resisting.SplitMessage);
        Assert.AreEqual(1, reloaded, "découpée, la liste est relue");
        await resisting.AnswerSplitCommand.ExecuteAsync(true);
        Assert.HasCount(1, split, "rien à répondre quand la fenêtre est fermée");
        resisting.SplitSheet = (_, _) => Outcome.Refused<IReadOnlyList<string>>("Refusé.");
        await resisting.TakeCommand.ExecuteAsync(subjunctive.FirstPath);
        await resisting.AnswerSplitCommand.ExecuteAsync(true);
        Assert.AreEqual("Refusé.", resisting.SplitMessage);
        Assert.IsTrue(resisting.HasSplitMessage);
        resisting.PlanOf = _ => Outcome.Refused<IReadOnlyList<SheetSplitPart>>("Fiche introuvable.");
        await resisting.TakeCommand.ExecuteAsync(subjunctive.FirstPath);
        Assert.AreEqual("Fiche introuvable.", resisting.SplitMessage);
        Assert.AreEqual("2 fiches faites de x, chacune à la même étape.", ResistanceText.SplitDoneOf(2, "x"));
        Assert.AreEqual(ResistanceText.Split, new ResistanceViewModel().SplitTitle);
        await resisting.TakeCommand.ExecuteAsync(null);
        resisting.SettingsCommand.Execute(null);
        Assert.AreEqual(1, settings);

        resisting.DismissCommand.Execute(chain);
        Assert.AreEqual("p_chain", dismissed.Single());
        Assert.AreEqual(2, resisting.Count, "la ligne part, rien d'autre ne change");
        resisting.DismissCommand.Execute(null);
        Assert.AreEqual(2, resisting.Count);

        resisting.Forget();
        Assert.IsFalse(resisting.HasRows);
        Assert.ThrowsExactly<ArgumentNullException>(() => resisting.Show(null!, 4, Today));
    }

    [TestMethod]
    public void A_list_says_its_lines_and_a_plain_item_says_nothing_more()
    {
        var sheet = new MeasuredItem(MeasuredKind.Sheet, "f", "f", "Les dates", string.Empty, [], true, true, []);
        var resisting = new ResistanceViewModel();
        resisting.Show(
        [
            new ResistingItem(sheet, 6, 10, new RecallMark(Today.AddDays(-8), "J14", true), null, 0, new SheetShape(1, 80, 12)),
            new ResistingItem(sheet with { Id = "g" }, 4, 4, new RecallMark(Today, "J1", true), null, 0, null),
        ], 4, Today);

        Assert.AreEqual("Une liste de 12 lignes.", resisting.Rows[0].Fact);
        Assert.AreEqual("Fiche · 6 oublis sur 10 révisions · le dernier à J14, le 20 nov.", resisting.Rows[0].Meta, "à la racine, pas de dossier");
        Assert.AreEqual(ResistPathKind.AddQuestion, resisting.Rows[0].FirstPath.Kind, "une seule partie : rien à découper");
        Assert.IsFalse(resisting.Rows[1].HasFact);
        Assert.AreEqual("4 éléments résistent", ResistanceText.CountOf(4));
        Assert.AreEqual("1 élément résiste", ResistanceText.CountOf(1));
        Assert.AreEqual("Longue : une partie, 700 mots.", ResistanceText.LongOf(1, "700"));
        Assert.AreEqual("Oublié 3 fois le même jour que « x ».", ResistanceText.TogetherOf(false, 3, "x"));
    }

    [TestMethod]
    public async Task The_page_reads_the_measures_and_forgets_what_one_dismisses()
    {
        var time = new FakeTime(new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.Zero));
        using var test = new TestVaults(AppMode.Development, time);
        var app = test.App;
        Assert.IsNotNull(app.Vaults.Create(test.PathOf("Coffre")).Vault);
        var id = app.Sheets.Create("Espagnol", "Le subjonctif", null).Value;
        for (var day = 0; day < 4; day++)
        {
            time.AdvanceDays(1);
            Assert.IsTrue(app.Reviews.Validate(ItemKind.Sheet, id, recall: ReviewRecall.Forgotten).Succeeded);
        }
        var store = new MemoryMachinePreferences();
        var machine = new MachineSettings(store);
        var page = new StatisticsPageViewModel(app.Reminders, machine);

        await page.RefreshCommand.ExecuteAsync(null);

        Assert.AreEqual(1, page.Resisting.Count);
        Assert.AreEqual(4, page.Retention.Lines.Sum(line => int.Parse(line.Reviews, System.Globalization.CultureInfo.InvariantCulture)));
        page.Resisting.DismissCommand.Execute(page.Resisting.Rows[0]);
        Assert.AreEqual(id, store.Stored.ResistDismissed);
        page.Resisting.Dismissed!(id);
        Assert.AreEqual(id, store.Stored.ResistDismissed, "écarté une fois suffit");
        page.Resisting.Dismissed("autre");
        Assert.AreEqual($"{id},autre", store.Stored.ResistDismissed);
        await page.RefreshCommand.ExecuteAsync(null);
        Assert.IsFalse(page.Resisting.HasRows);

        page.PageWidth = 470;
        Assert.IsTrue(page.Retention.IsCompact);
        Assert.IsTrue(page.Resisting.IsCompact);
        Assert.IsFalse(page.IsRetentionBeside);
        page.PageWidth = 2000;
        Assert.IsTrue(page.IsRetentionBeside);

        page.Forget();
        Assert.IsEmpty(page.Retention.Lines);
        Assert.ThrowsExactly<ArgumentNullException>(() => page.ShowMeasures(null!));
    }

    [TestMethod]
    public async Task Today_says_how_many_resist_only_when_asked()
    {
        var time = new FakeTime(new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.Zero));
        using var test = new TestVaults(AppMode.Development, time);
        var app = test.App;
        Assert.IsNotNull(app.Vaults.Create(test.PathOf("Coffre")).Vault);
        app.Sheets.Create(null, "Mitose", null);
        var opened = 0;
        int? count = 3;
        var page = new DashboardPageViewModel(app.Reminders, app.Sheets, new FakeOpener())
        {
            CountResisting = () => count,
            OpenResisting = () => opened++,
        };

        await page.RefreshCommand.ExecuteAsync(null);
        Assert.AreEqual("3 éléments résistent", page.ResistingLine);
        Assert.IsTrue(page.HasResisting);
        page.SeeResistingCommand.Execute(null);
        Assert.AreEqual(1, opened);

        count = 0;
        await page.RefreshCommand.ExecuteAsync(null);
        Assert.IsFalse(page.HasResisting);
        count = 2;
        await page.RefreshCommand.ExecuteAsync(null);
        page.Forget();
        Assert.IsNull(page.ResistingLine);
    }

    [TestMethod]
    public void The_threshold_and_the_line_on_today_are_kept_on_this_computer()
    {
        var store = new MemoryMachinePreferences { Stored = new MachinePreferences { ResistDismissed = "a,b" } };
        var machine = new MachineSettings(store);
        var settings = new ResistanceSettingsViewModel(machine);
        Assert.AreEqual("4", settings.Threshold);
        Assert.IsTrue(settings.OnToday);
        Assert.AreEqual(2, settings.Dismissed);
        Assert.IsTrue(settings.HasDismissed);
        Assert.AreEqual("Signaler de nouveau les 2 éléments écartés", settings.RestoreLabel);

        settings.Threshold = "6";
        Assert.AreEqual(6, store.Stored.ResistThreshold);
        settings.Threshold = "1";
        Assert.IsTrue(settings.HasThresholdError);
        Assert.AreEqual(ResistanceSettingsViewModel.ThresholdRange, settings.ThresholdError);
        Assert.AreEqual(6, store.Stored.ResistThreshold, "un seuil refusé ne change rien");
        settings.Threshold = "quatre";
        Assert.IsTrue(settings.HasThresholdError);
        settings.Threshold = " 5 ";
        Assert.IsFalse(settings.HasThresholdError);
        settings.OnToday = false;
        Assert.IsFalse(store.Stored.ResistOnToday);
        settings.RestoreDismissedCommand.Execute(null);
        Assert.IsFalse(settings.HasDismissed);
        Assert.AreEqual("Signaler de nouveau l'élément écarté", ResistanceText.RestoreDismissedOf(1));

        machine.Update(preferences => preferences with { ResistThreshold = 9, ResistOnToday = true });
        Assert.AreEqual("9", settings.Threshold, "changé ailleurs, il suit");
        Assert.IsTrue(settings.OnToday);
        Assert.ThrowsExactly<ArgumentNullException>(() => new ResistanceSettingsViewModel(null!));

        using var vaults = new TestVaults(AppMode.Development);
        Assert.IsTrue(new SettingsPageViewModel(vaults.App.Settings, TimeProvider.System, machine).HasResistance);
        Assert.IsFalse(new SettingsPageViewModel(vaults.App.Settings, TimeProvider.System).HasResistance);
    }

    [TestMethod]
    public void The_daily_reminder_setting_reads_an_hour_as_one_writes_it()
    {
        Assert.AreEqual(new TimeOnly(8, 30), DailyReminderSettingsViewModel.Parse("08:30"));
        Assert.AreEqual(new TimeOnly(8, 30), DailyReminderSettingsViewModel.Parse("8h30"));
        Assert.AreEqual(new TimeOnly(8, 30), DailyReminderSettingsViewModel.Parse(" 8 h 30 "));
        Assert.AreEqual(new TimeOnly(19, 0), DailyReminderSettingsViewModel.Parse("19 h"));
        Assert.AreEqual(new TimeOnly(7, 0), DailyReminderSettingsViewModel.Parse("7"));
        Assert.IsNull(DailyReminderSettingsViewModel.Parse("25:00"));
        Assert.IsNull(DailyReminderSettingsViewModel.Parse("8:75"));
        Assert.IsNull(DailyReminderSettingsViewModel.Parse("midi"));
        Assert.IsNull(DailyReminderSettingsViewModel.Parse(null));

        var store = new MemoryMachinePreferences();
        var machine = new MachineSettings(store);
        var settings = new DailyReminderSettingsViewModel(machine);
        Assert.IsFalse(settings.IsOn, "coupé au départ");
        Assert.AreEqual("08:30", settings.Time);
        StringAssert.Contains(settings.Running, "éteint à 8 h 30", StringComparison.Ordinal);

        settings.IsOn = true;
        Assert.IsTrue(store.Stored.DailyReminder);
        settings.Time = "7h05";
        Assert.AreEqual(new TimeOnly(7, 5), store.Stored.DailyReminderTime);
        StringAssert.Contains(settings.Running, "éteint à 7 h 05", StringComparison.Ordinal);
        settings.Time = "plus tard";
        Assert.IsTrue(settings.HasTimeError);
        Assert.AreEqual(DailyReminderText.TimeError, settings.TimeError);
        settings.Time = "07:05";
        Assert.IsFalse(settings.HasTimeError);

        machine.Update(preferences => preferences with { DailyReminder = false, DailyReminderTime = new TimeOnly(9, 0) });
        Assert.IsFalse(settings.IsOn);
        Assert.AreEqual("09:00", settings.Time);
        Assert.ThrowsExactly<ArgumentNullException>(() => new DailyReminderSettingsViewModel(null!));
        using var vaults = new TestVaults(AppMode.Development);
        Assert.IsNotNull(new ShortcutsSettingsViewModel(machine).DailyReminder);
    }

    [TestMethod]
    public async Task The_daily_reminder_comes_once_after_its_hour_and_only_with_something_to_review()
    {
        var time = new FakeTime(new DateTimeOffset(2026, 11, 28, 8, 0, 0, TimeSpan.Zero));
        var store = new MemoryMachinePreferences { Stored = new MachinePreferences { DailyReminder = true } };
        var machine = new MachineSettings(store);
        var news = new DayNews(DayNewsKind.Counted, 6, 2);
        var reads = 0;
        var reminder = new DailyReminder(machine, time, () =>
        {
            reads++;
            return news;
        });

        Assert.IsNull(await reminder.CheckAsync(), "8 h : avant l'heure");
        Assert.AreEqual(0, reads);
        time.Now = time.Now.AddMinutes(31);
        news = DayNews.Unknown;
        Assert.IsNull(await reminder.CheckAsync(), "aucun coffre ouvert : le rappel attend");
        Assert.IsNull(store.Stored.DailyReminderDay);
        news = new DayNews(DayNewsKind.Counted, 6, 2);
        var bubble = await reminder.CheckAsync();
        Assert.AreEqual(new ReminderBubble("6 révisions aujourd'hui · 2 en retard", DailyReminderText.OpenToday), bubble);
        Assert.AreEqual(new DateOnly(2026, 11, 28), store.Stored.DailyReminderDay);
        Assert.IsNull(await reminder.CheckAsync(), "une fois par jour au plus");

        time.AdvanceDays(1);
        news = new DayNews(DayNewsKind.Counted, 0, 0);
        Assert.IsNull(await reminder.CheckAsync(), "rien à réviser : rien");
        Assert.AreEqual(new DateOnly(2026, 11, 29), store.Stored.DailyReminderDay, "la journée est connue : elle est retenue");

        time.AdvanceDays(1);
        news = DayNews.Locked;
        Assert.AreEqual(new ReminderBubble(DailyReminderText.LockedTitle, DailyReminderText.LockedText, IsLocked: true), await reminder.CheckAsync());

        time.AdvanceDays(1);
        machine.Update(preferences => preferences with { DailyReminder = false });
        Assert.IsNull(await reminder.CheckAsync(), "coupé");

        Assert.AreEqual("1 révision aujourd'hui", DailyReminderText.CountOf(1, 0));
        Assert.ThrowsExactly<ArgumentNullException>(() => new DailyReminder(null!, time, () => news));
        Assert.ThrowsExactly<ArgumentNullException>(() => new DailyReminder(machine, null!, () => news));
        Assert.ThrowsExactly<ArgumentNullException>(() => new DailyReminder(machine, time, null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => DailyReminder.NewsOf(null!));
    }

    [TestMethod]
    public void A_dashboard_counts_what_is_due_today_with_the_late_ones()
    {
        var time = new FakeTime(new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.Zero));
        using var test = new TestVaults(AppMode.Development, time);
        var app = test.App;
        Assert.IsNotNull(app.Vaults.Create(test.PathOf("Coffre")).Vault);
        app.Sheets.Create(null, "Mitose", null);
        app.Sheets.Create(null, "Méiose", null);
        time.AdvanceDays(3);

        var news = DailyReminder.NewsOf(app.Reminders.DashboardFirst().Value);

        Assert.AreEqual(new DayNews(DayNewsKind.Counted, 2, 2), news);
    }

    private static MeasuredItem Item(string id, ImmutableArray<RecallMark> marks) =>
        new(MeasuredKind.Sheet, id, id, id, "Dossier", [], true, true, marks);
}
