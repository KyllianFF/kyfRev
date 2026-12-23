using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using KyfRev.Application.Model;
using KyfRev.Application.UseCases;
using KyfRev.DesignSystem;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Réapprendre dans la séance (rangée 32C) et les notions à ne pas confondre (rangée 33E), sur un vrai coffre et une horloge
/// simulée : ce qui revient en fin de séance sans toucher au calendrier, les notions d'un groupe qui se suivent puis se
/// comparent, la fenêtre qui déclare un groupe et le réglage ; de la fenêtre étroite à la très large, dans les trois thèmes.
/// Avec <c>KYFREV_CAPTURES</c> (un dossier), chaque essai y écrit les images qu'il a regardées.
/// </summary>
[TestClass]
public sealed class RelearnAndConfusablesTests
{
    private static readonly string[] Routing = ["OSPF", "EIGRP", "RIP"];

    private static readonly string[] OspfAndEigrp = ["OSPF", "EIGRP"];

    [TestMethod]
    public async Task A_forgotten_item_comes_back_at_the_end_without_touching_the_calendar()
    {
        using var vault = new SessionVault();
        var session = await vault.StartAsync();
        Assert.AreEqual(RelearnRules.Default, session.Relearn, "activé au départ : 2 retours, 10 éléments");
        Assert.IsFalse(session.HasToRelearn);

        // 1 : « J'avais oublié » ; il reviendra en fin de séance, et la bande le dit.
        var first = await SessionVault.LoadedAsync(session);
        var forgotten = ((SheetPageViewModel)first).SheetId;
        await first.Review!.ForgotCommand.ExecuteAsync(null);
        var after = vault.App.Sheets.Open(forgotten).Value.Review;
        Assert.IsTrue(session.HasToRelearn);
        Assert.AreEqual("1 à revoir en fin de séance", session.ToRelearnLabel);
        Assert.AreEqual("1 à revoir à la fin", session.ToRelearnShort);
        Assert.IsTrue(first.Review.RelearnLater);
        StringAssert.StartsWith(first.Review.StatusDetail, "revient à J1, ", StringComparison.Ordinal);
        StringAssert.EndsWith(first.Review.StatusDetail, " · et une fois en fin de séance", StringComparison.Ordinal);
        Assert.AreEqual(SessionText.NextSheet, first.Review.NextName);
        Assert.AreEqual(1, vault.Sessions.Kept!.ToRelearn.Length, "gardé à chaque pas");

        // 2 validée, 3 passée : puis la fin de la séance.
        session.NextCommand.Execute(null);
        var second = await SessionVault.LoadedAsync(session);
        Assert.IsFalse(second.Review!.RelearnLater);
        await second.Review.ValidateCommand.ExecuteAsync(null);
        session.NextCommand.Execute(null);
        var third = await SessionVault.LoadedAsync(session);
        Assert.AreEqual(SessionText.NextSheet, third.Review!.NextName, "un oubli attend : la suite n'est pas encore le bilan");
        session.NextCommand.Execute(null);

        Assert.IsTrue(session.IsRelearning);
        Assert.IsFalse(session.IsFinished);
        Assert.IsFalse(session.ShowsSkip, "ni « Passer » ni « Suivant » : on retrouve ou on revoit");
        Assert.IsFalse(session.HasToRelearn);
        Assert.AreEqual("Pour finir : à revoir · 1 / 1", session.ProgressLabel);
        Assert.AreEqual("Pour finir, oubli à revoir 1 sur 1", session.ProgressName);
        Assert.AreEqual("2 éléments faits", session.DoneLabel);
        Assert.AreEqual(1, session.Progress);
        var again = (SheetPageViewModel)await SessionVault.LoadedAsync(session);
        Assert.AreEqual(forgotten, again.SheetId);
        Assert.IsTrue(again.Holes.IsSecondPass, "de nouveau masqué");
        Assert.AreEqual(RelearnText.HolesAgain, again.Holes.SummaryBefore);
        StringAssert.StartsWith(again.Holes.Summary, "De nouveau masqué : retrouvez-le, puis affichez (Entrée). 0 sur ", StringComparison.Ordinal);
        var bar = again.Review!;
        Assert.AreEqual(RelearnText.SecondPassTitle, bar.Pass!.Title);
        Assert.AreEqual(RelearnText.SecondPassDetail, bar.Pass.Detail);
        Assert.AreSame(session.FoundCommand, bar.Pass.Primary);
        Assert.AreSame(session.AgainCommand, bar.Pass.Secondary);
        Assert.AreEqual(RelearnText.AgainHelp, bar.Pass.SecondaryHelp);
        Assert.IsTrue(bar.ShowsPass);
        Assert.IsFalse(bar.ShowsReview);
        Assert.IsFalse(bar.ValidateCommand.CanExecute(null), "rien à valider au second passage");
        Assert.IsFalse(bar.OffersTip);
        Assert.AreSame(session.FoundCommand, session.PrimaryCommand, "le raccourci de Valider : « Je l'ai retrouvé »");

        // « Encore à revoir » : il revient une fois de plus (2 retours au plus), puis plus.
        session.AgainCommand.Execute(null);
        Assert.AreEqual("Pour finir : à revoir · 2 / 2", session.ProgressLabel);
        var last = await SessionVault.LoadedAsync(session);
        Assert.AreEqual(RelearnText.AgainLastHelp, last.Review!.Pass!.SecondaryHelp);
        session.AgainCommand.Execute(null);

        Assert.IsTrue(session.IsFinished);
        Assert.AreEqual("1 oubli revu en fin de séance, aucun retrouvé au second passage.", session.RelearnSummary);
        Assert.IsTrue(session.HasRelearnSummary);
        Assert.AreEqual(2, session.DoneCount);
        var now = vault.App.Sheets.Open(forgotten).Value.Review;
        Assert.AreEqual((after.Step, after.DueDate, after.LastReview, after.Cycle), (now.Step, now.DueDate, now.LastReview, now.Cycle), "seul le premier essai compte : le calendrier n'a pas bougé");
        CollectionAssert.AreEqual(after.Steps.ToArray(), now.Steps.ToArray());
        Assert.IsFalse(session.FoundCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task Found_ends_the_return_and_without_the_setting_nothing_comes_back()
    {
        using (var vault = new SessionVault())
        {
            var session = await vault.StartAsync();
            await (await SessionVault.LoadedAsync(session)).Review!.ForgotCommand.ExecuteAsync(null);
            session.NextCommand.Execute(null);
            await (await SessionVault.LoadedAsync(session)).Review!.ForgotCommand.ExecuteAsync(null);
            Assert.AreEqual("2 à revoir en fin de séance", session.ToRelearnLabel);
            session.NextCommand.Execute(null);
            session.NextCommand.Execute(null);
            Assert.AreEqual("Pour finir : à revoir · 1 / 2", session.ProgressLabel);
            await SessionVault.LoadedAsync(session);
            session.FoundCommand.Execute(null);
            await SessionVault.LoadedAsync(session);
            // Ctrl+→ en fin de séance : l'oubli est laissé.
            session.NextCommand.Execute(null);
            Assert.IsTrue(session.IsFinished);
            Assert.AreEqual("2 oublis revus en fin de séance, 1 retrouvé au second passage.", session.RelearnSummary);
            Assert.IsTrue(vault.Sessions.Forgotten);
        }

        var off = new MachineSettings(new MemoryMachinePreferences { Stored = new MachinePreferences { RelearnInSession = false } });
        using (var vault = new SessionVault(off))
        {
            var session = await vault.StartAsync();
            Assert.IsFalse(session.Relearn.Enabled);
            var first = await SessionVault.LoadedAsync(session);
            await first.Review!.ForgotCommand.ExecuteAsync(null);
            Assert.IsFalse(session.HasToRelearn, "coupé : rien ne revient");
            Assert.IsFalse(first.Review.RelearnLater);
            StringAssert.StartsWith(first.Review.StatusDetail, "revient à J1, ", StringComparison.Ordinal);
            Assert.DoesNotContain("fin de séance", first.Review.StatusDetail);
            session.EndCommand.Execute(null);
            Assert.IsTrue(session.IsFinished);
            Assert.IsFalse(session.HasRelearnSummary);
        }

        // Un plafond d'un élément : le second oubli ne revient pas.
        var one = new MachineSettings(new MemoryMachinePreferences { Stored = new MachinePreferences { RelearnMaximum = 1 } });
        using (var vault = new SessionVault(one))
        {
            var session = await vault.StartAsync();
            await (await SessionVault.LoadedAsync(session)).Review!.ForgotCommand.ExecuteAsync(null);
            session.NextCommand.Execute(null);
            var second = await SessionVault.LoadedAsync(session);
            await second.Review!.ForgotCommand.ExecuteAsync(null);
            Assert.AreEqual("1 à revoir en fin de séance", session.ToRelearnLabel, "les plus anciens oublis d'abord");
            Assert.IsFalse(second.Review.RelearnLater);
            // « Terminer la séance » à la fin : ce qui restait à revoir ne revient pas.
            session.NextCommand.Execute(null);
            session.NextCommand.Execute(null);
            Assert.IsTrue(session.IsRelearning);
            session.EndCommand.Execute(null);
            Assert.IsTrue(session.IsFinished);
        }
    }

    [TestMethod]
    public async Task A_session_interrupted_at_its_end_resumes_with_what_comes_back()
    {
        using var vault = new SessionVault();
        var session = await vault.StartAsync();
        await (await SessionVault.LoadedAsync(session)).Review!.ForgotCommand.ExecuteAsync(null);
        session.NextCommand.Execute(null);
        session.NextCommand.Execute(null);
        session.NextCommand.Execute(null);
        Assert.IsTrue(session.IsRelearning);
        session.LeaveCommand.Execute(null);
        Assert.AreEqual(1, vault.Navigation.ResumableItems(), "l'oubli à revoir reste à faire");

        vault.Navigation.ResumeSession();
        var resumed = (StudySessionViewModel)vault.Shell.Current.Page;
        Assert.IsTrue(resumed.IsRelearning);
        Assert.AreEqual("Pour finir : à revoir · 1 / 1", resumed.ProgressLabel);
        var page = await SessionVault.LoadedAsync(resumed);
        Assert.IsNotNull(page.Review!.Pass);
        resumed.FoundCommand.Execute(null);
        Assert.IsTrue(resumed.IsFinished);
        Assert.AreEqual("1 oubli revu en fin de séance, retrouvé au second passage.", resumed.RelearnSummary);

        // Une séance gardée sans rien à faire se termine aussitôt.
        var empty = new StudySession("C", new DateOnly(2026, 10, 3), [new SessionItem(ItemKind.Sheet, "f", "f")], 1, 1, 0, 0, TimeSpan.Zero, ActiveRecall: true);
        var done = new StudySessionViewModel(empty, vault.Sessions, vault.Time, (_, _) => new object(), () => { }, () => { });
        done.Begin();
        Assert.IsTrue(done.IsFinished);
    }

    [TestMethod]
    public async Task The_notions_of_a_group_follow_one_another_then_come_side_by_side()
    {
        using var vault = new SessionVault(withGroup: true);
        var session = await vault.StartAsync();
        var items = session.Session.Items;
        var start = items.IndexOf(items.First(item => item.Group is not null));
        var group = items.Skip(start).Take(4).ToList();
        Assert.AreEqual(vault.Ospf, group[0].Id);
        Assert.AreEqual((vault.Eigrp, true), (group[1].Id, group[1].Companion), "EIGRP n'est pas due : elle vient sans compter");
        Assert.AreEqual(vault.Rip, group[2].Id);
        Assert.IsTrue(group[3].Comparison);
        for (var skip = 0; skip < start; skip++)
        {
            session.NextCommand.Execute(null);
        }
        Assert.AreEqual("Routage dynamique · 1 sur 3", session.GroupLabel);
        Assert.AreEqual("Groupe Routage dynamique, notion 1 sur 3", session.GroupName);
        var ospf = await SessionVault.LoadedAsync(session);
        Assert.IsNull(ospf.Review!.Pass);
        await ospf.Review.ValidateCommand.ExecuteAsync(null);
        session.NextCommand.Execute(null);
        var done = session.DoneCount;

        // EIGRP vient sans compter : ni Valider ni « J'avais oublié », « Continuer » mène à la suite.
        Assert.AreEqual("Routage dynamique · 2 sur 3", session.GroupLabel);
        var eigrp = await SessionVault.LoadedAsync(session);
        Assert.AreEqual("Revue avec « Routage dynamique »", eigrp.Review!.Pass!.Title);
        Assert.IsTrue(eigrp.Review.Pass.Leads);
        Assert.IsFalse(eigrp.Review.Pass.HasSecondary);
        Assert.IsFalse(eigrp.Review.ValidateCommand.CanExecute(null));
        Assert.IsFalse(eigrp.Review.ForgotCommand.CanExecute(null));
        Assert.AreSame(session.NextCommand, session.PrimaryCommand);
        var eigrpBefore = vault.App.Sheets.Open(vault.Routing).Value.Annotations.Single(annotation => annotation.Id == vault.Eigrp).Review;
        eigrp.Review.Pass.Primary.Execute(null);
        Assert.AreEqual(done, session.DoneCount, "elle ne compte pas");
        var eigrpAfter = vault.App.Sheets.Open(vault.Routing).Value.Annotations.Single(annotation => annotation.Id == vault.Eigrp).Review;
        Assert.AreEqual((eigrpBefore.Step, eigrpBefore.DueDate, eigrpBefore.LastReview), (eigrpAfter.Step, eigrpAfter.DueDate, eigrpAfter.LastReview), "son calendrier ne bouge pas");

        var rip = await SessionVault.LoadedAsync(session);
        await rip.Review!.ValidateCommand.ExecuteAsync(null);
        session.NextCommand.Execute(null);

        // La comparaison : leurs définitions, côte à côte ; rien ne compte pour le calendrier.
        var comparison = (ConfusableComparisonViewModel)session.Current!;
        await Waiting.UntilAsync(() => !comparison.IsLoading);
        Assert.AreEqual("Routage dynamique · 3 sur 3", session.GroupLabel);
        Assert.AreSame(session.NextCommand, comparison.Continue);
        Assert.AreSame(session.NextCommand, session.PrimaryCommand);
        Assert.AreEqual("Notions à ne pas confondre · Réseau", comparison.Caption);
        Assert.AreEqual("OSPF, EIGRP et RIP viennent d'être revus à la suite. Dites ce qui les sépare, si vous voulez, puis comparez.", comparison.Intro);
        Assert.AreEqual("Routage dynamique : OSPF, EIGRP, RIP", comparison.BandDetail);
        CollectionAssert.AreEqual(Routing, comparison.Notions.Select(notion => notion.Label).ToArray());
        Assert.AreEqual("Vecteur de distance avancé, de Cisco.", comparison.Notions[1].Text);
        comparison.Typed = "OSPF : état de liens.";
        var doneBefore = session.DoneCount;
        session.NextCommand.Execute(null);
        Assert.AreEqual(doneBefore, session.DoneCount);
        Assert.IsNull(session.GroupLabel);

        // Retour, depuis la comparaison : la séance est quittée, gardée.
        var back = new ConfusableComparisonViewModel("Inconnu", () => vault.App.Confusables.Compare("Inconnu"), () => vault.Shell.ShowWorkspace());
        await back.LoadCommand.ExecuteAsync(null);
        Assert.IsTrue(back.HasError);
        Assert.IsFalse(back.IsLoaded);
        back.BackCommand.Execute(null);
    }

    [TestMethod]
    public async Task A_group_is_declared_from_a_sheet_a_definition_or_a_resisting_item()
    {
        using var vault = new SessionVault(withGroup: false);
        var dialog = new ConfusablesDialogViewModel(vault.App.Confusables);
        var actions = new SheetActionsViewModel(vault.App.Sheets, vault.App.Folders, vault.App.Reviews, vault.App.Reminders, vault.App.Trash, vault.Navigation, vault.Time) { Confusables = dialog };
        var changed = 0;
        actions.Changed += (_, _) => changed++;

        // Un nouveau groupe, avec une définition (au clic droit sur elle).
        Assert.AreSame(dialog, ((ISheetMenuHost)new SharedSheetMenu(actions, vault.Navigation)).Confusables);
        Assert.IsNull(((ISheetMenuHost)new SharedSheetMenu(null, vault.Navigation)).Confusables);

        await dialog.OpenAsync([(ItemKind.Passage, vault.Ospf, vault.Routing)]);
        Assert.IsTrue(dialog.IsOpen);
        Assert.AreEqual(string.Empty, dialog.Name);
        Assert.AreEqual("OSPF", dialog.Members.Single().Label);
        Assert.AreEqual("Définition · Réseau", dialog.Members.Single().Kind);
        Assert.IsTrue(dialog.NeedsMore);
        Assert.IsFalse(dialog.CanSave);
        dialog.Name = "Routage dynamique";
        Assert.IsFalse(dialog.SaveCommand.CanExecute(null), "deux notions au moins");

        dialog.Query = "eig";
        await Waiting.UntilAsync(() => dialog.HasCandidates);
        Assert.AreEqual("EIGRP", dialog.Candidates[0].Label);
        dialog.AddCommand.Execute(dialog.Candidates[0]);
        Assert.AreEqual(string.Empty, dialog.Query);
        dialog.Query = "eig";
        await Waiting.UntilAsync(() => !dialog.IsSearching);
        Assert.IsFalse(dialog.HasCandidates, "déjà dans le groupe");
        Assert.IsTrue(dialog.ShowsNoCandidate);
        dialog.Query = string.Empty;
        dialog.Query = "RIP";
        await Waiting.UntilAsync(() => dialog.HasCandidates);
        dialog.AddCommand.Execute(dialog.Candidates.First(row => row.Label == "RIP"));
        dialog.RemoveCommand.Execute(dialog.Members.Single(row => row.Label == "RIP"));
        Assert.HasCount(2, dialog.Members);
        dialog.BringsOthers = false;
        Assert.IsTrue(dialog.CanSave);
        await dialog.SaveCommand.ExecuteAsync(null);
        Assert.IsFalse(dialog.IsOpen);
        Assert.AreEqual("Groupe « Routage dynamique » enregistré.", actions.Done);
        Assert.AreEqual(1, changed);
        var sheet = vault.App.Confusables.GroupsSheet().Value!;
        StringAssert.Contains(vault.App.Sheets.Open(sheet).Value.Body, "## Routage dynamique\n<!-- kyfrev seulement-dues -->\n- [[OSPF]]\n- [[EIGRP]]\n", StringComparison.Ordinal);

        // Rouverte sur un membre : le groupe qui le compte, et ce qu'on y ajoute.
        await dialog.OpenAsync([(ItemKind.Passage, vault.Eigrp, vault.Routing), (ItemKind.Passage, vault.Rip, vault.Routing)]);
        Assert.AreEqual("Routage dynamique", dialog.Name);
        Assert.IsFalse(dialog.BringsOthers);
        CollectionAssert.AreEqual(Routing, dialog.Members.Select(row => row.Label).ToArray());
        dialog.CancelCommand.Execute(null);
        Assert.IsFalse(dialog.IsOpen);

        // Un refus rouvre la fenêtre, avec sa raison.
        await dialog.OpenAsync([(ItemKind.Passage, vault.Ospf, vault.Routing), (ItemKind.Passage, vault.Eigrp, vault.Routing)]);
        dialog.Name = "Routage dynamique";
        dialog.Members.Add(new ConfusableRow(new ConfusableMember(ConfusableKind.Passage, "a_disparue", vault.Routing, "Disparue", "Réseau")));
        await dialog.SaveCommand.ExecuteAsync(null);
        Assert.IsTrue(dialog.IsOpen);
        Assert.IsTrue(dialog.HasError);
    }

    [TestMethod]
    public async Task A_resisting_item_forgotten_with_another_offers_to_group_them()
    {
        using var vault = new SessionVault(withGroup: false);
        var dialog = new ConfusablesDialogViewModel(vault.App.Confusables);
        var resisting = new ResistanceViewModel();
        MeasuredItem Measured(string id, string title) => new(MeasuredKind.Definition, id, vault.Routing, title, "Réseau", [], true, false, []);
        var item = new ResistingItem(Measured(vault.Ospf, "OSPF"), 5, 9, new RecallMark(new DateOnly(2026, 10, 3), "J7", Forgotten: true), Measured(vault.Eigrp, "EIGRP"), 3, null);
        resisting.Show([item], 4, new DateOnly(2026, 10, 3));
        Assert.IsFalse(resisting.Rows[0].Paths.Any(path => path.Kind == ResistPathKind.Group), "sans la fenêtre, pas de piste");

        resisting.Confusables = dialog;
        resisting.Show([item], 4, new DateOnly(2026, 10, 3));
        var group = resisting.Rows[0].Paths.Single(path => path.Kind == ResistPathKind.Group);
        Assert.AreEqual("Grouper avec « EIGRP »…", group.Label);
        Assert.AreEqual(ConfusablesText.GroupWithHelp, group.Help);
        Assert.AreSame(group, resisting.Rows[0].FirstPath, "la piste la plus utile en premier");
        await resisting.TakeCommand.ExecuteAsync(group);
        Assert.IsTrue(dialog.IsOpen);
        CollectionAssert.AreEqual(OspfAndEigrp, dialog.Members.Select(row => row.Label).ToArray());
    }

    [STATestMethod]
    public void A_sheet_or_a_definition_is_grouped_from_its_right_click()
    {
        using var ui = new UiThread();
        using var vault = new SessionVault(withGroup: false);
        var dialog = new ConfusablesDialogViewModel(vault.App.Confusables);
        var actions = new SheetActionsViewModel(vault.App.Sheets, vault.App.Folders, vault.App.Reviews, vault.App.Reminders, vault.App.Trash, vault.Navigation, vault.Time) { Confusables = dialog };

        // Une fiche en révision : dans le bloc de la révision.
        var sheet = SheetMenu.Items(new SheetTarget(vault.Routing, "Routage"), new SharedSheetMenu(actions, vault.Navigation));
        var declare = sheet.OfType<MenuItem>().Single(item => (string)item.Header == ConfusablesText.Declare);
        declare.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        UiThread.Until(() => dialog.IsOpen);
        Assert.AreEqual("Routage", dialog.Members.Single().Label);
        Assert.AreEqual("Fiche · Réseau", dialog.Members.Single().Kind);
        dialog.CancelCommand.Execute(null);
        Assert.IsFalse(SheetMenu.Items(new SheetTarget(vault.Routing, "Routage") { IsArchived = true }, new SharedSheetMenu(actions, vault.Navigation)).OfType<MenuItem>()
            .Any(item => (string)item.Header == ConfusablesText.Declare), "une fiche archivée ne se révise plus");
        Assert.IsFalse(SheetMenu.Items(new SheetTarget(vault.Routing, "Routage"), new SharedSheetMenu(null, vault.Navigation)).OfType<MenuItem>()
            .Any(item => (string)item.Header == ConfusablesText.Declare));

        // Une définition, dans « Définitions ».
        var definitions = new DefinitionsPageViewModel(vault.App.Annotations, vault.Navigation, vault.App.Sheets) { SheetActions = actions };
        definitions.LoadCommand.Execute(null);
        UiThread.Until(() => definitions.Rows.Count == 3);
        var view = new DefinitionsPage { DataContext = definitions };
        var row = definitions.Rows.Single(candidate => candidate.Definition.Term == "RIP");
        var entry = view.RowMenuItems(row).OfType<MenuItem>().Single(item => (string)item.Header == ConfusablesText.Declare);
        entry.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        UiThread.Until(() => dialog.IsOpen);
        Assert.AreEqual(("RIP", "Définition · Réseau"), (dialog.Members.Single().Label, dialog.Members.Single().Kind));
        definitions.SheetActions = null;
        Assert.IsFalse(view.RowMenuItems(row).OfType<MenuItem>().Any(item => (string)item.Header == ConfusablesText.Declare));
    }

    [TestMethod]
    public void The_relearn_setting_is_kept_on_this_computer()
    {
        var store = new MemoryMachinePreferences();
        var machine = new MachineSettings(store);
        var settings = new RelearnSettingsViewModel(machine);
        Assert.IsTrue(settings.Enabled);
        Assert.AreEqual(("2", "10"), (settings.Returns, settings.Maximum));

        settings.Enabled = false;
        settings.Returns = "3";
        settings.Maximum = "20";
        Assert.AreEqual(new RelearnRules(false, 3, 20), RelearnRules.Of(machine.Current));
        settings.Returns = "9";
        Assert.AreEqual("Retours par élément, au plus : Un nombre de 1 à 5.", settings.Error);
        Assert.AreEqual(3, machine.Current.RelearnReturns, "rien n'est retenu de faux");
        settings.Returns = "2";
        Assert.IsFalse(settings.HasError);
        settings.Maximum = "0";
        Assert.AreEqual("Éléments revus à la fin, au plus : Un nombre de 1 à 50.", settings.Error);
        settings.Maximum = "10";

        // Changé ailleurs (un autre réglage, une importation) : le réglage suit.
        machine.Update(preferences => preferences with { RelearnInSession = true, RelearnReturns = 4, RelearnMaximum = 7 });
        Assert.IsTrue(settings.Enabled);
        Assert.AreEqual(("4", "7"), (settings.Returns, settings.Maximum));
        using var vaults = new TestVaults(AppMode.Development);
        Assert.IsNotNull(new SettingsPageViewModel(vaults.App.Settings, TimeProvider.System, machine).Relearn);
        Assert.IsNull(new SettingsPageViewModel(vaults.App.Settings, TimeProvider.System).Relearn);
    }

    [STATestMethod]
    [DataRow(1440, ThemeKind.Light)]
    [DataRow(470, ThemeKind.Dark)]
    [DataRow(900, ThemeKind.HighContrast)]
    [DataRow(2560, ThemeKind.Light)]
    public void The_session_says_what_comes_back_at_every_width(int width, ThemeKind theme)
    {
        using var ui = new UiThread();
        using var vault = new SessionVault();
        var (window, session) = ShowSession(vault, width, theme);
        try
        {
            var page = (IReviewPage)session.Current!;
            UiThread.Until(() => page.Review is { InSession: true });
            var bar = Named<Border>(window, "SessionBar");
            Settle(window);
            var height = bar.ActualHeight;
            page.Review!.ForgotCommand.Execute(null);
            UiThread.Until(() => session.HasToRelearn);
            Settle(window);
            var chip = Named<Border>(window, "ToRelearnChip");
            Assert.IsTrue(chip.IsVisible, "la barre dit ce qui reviendra");
            Assert.AreEqual(width < 560 ? "1 à revoir à la fin" : "1 à revoir en fin de séance", Named<TextBlock>(window, "ToRelearnText").Text);
            Assert.AreEqual(page.Review.StatusDetail, Named<TextBlock>(window, "Due").Text);
            Assert.IsLessThanOrEqualTo(window.ActualWidth + 0.5, chip.TranslatePoint(new Point(chip.ActualWidth, 0), window).X, "rien ne dépasse");
            Assert.AreEqual(height, bar.ActualHeight, 0.5, "la barre garde sa hauteur");
            ((FrameworkElement)window.Content).Capture(FormattableString.Invariant($"32C-oubli-{width}-{theme}"));

            session.NextCommand.Execute(null);
            session.NextCommand.Execute(null);
            session.NextCommand.Execute(null);
            page = (IReviewPage)session.Current!;
            UiThread.Until(() => page.Review is { Pass: not null });
            Settle(window);
            Assert.IsTrue(session.IsRelearning);
            Assert.IsFalse(Named<FrameworkElement>(window, "SkipSlot").IsVisible);
            Assert.IsTrue(Named<TextBlock>(window, "DoneLabel").IsVisible);
            Assert.IsFalse(chip.IsVisible);
            var found = Descendants(window).OfType<Button>().Single(button => button.Name == "PassPrimary" && button.IsVisible);
            Assert.AreEqual(RelearnText.Found, AutomationProperties.GetName(found));
            Assert.IsTrue(Descendants(window).OfType<Button>().Single(button => button.Name == "PassSecondary" && button.IsVisible).IsEnabled);
            Assert.IsFalse(Descendants(window).OfType<Button>().Any(button => button.Name == "ValidateButton" && button.IsVisible), "rien à valider");
            Assert.IsLessThanOrEqualTo(window.ActualWidth + 0.5, found.TranslatePoint(new Point(found.ActualWidth, 0), window).X);
            Assert.AreEqual(height, bar.ActualHeight, 0.5, "en fin de séance, la barre garde sa hauteur");
            ((FrameworkElement)window.Content).Capture(FormattableString.Invariant($"32C-fin-{width}-{theme}"));

            // Le bilan dit ce que sont devenus les oublis. Il n'est pas mis en image : capturer la fenêtre entière à ce moment
            // fait échouer l'hôte des essais à sa fermeture ; il a été regardé une fois, à part.
            found.Command.Execute(null);
            Settle(window);
            Assert.IsTrue(Named<TextBlock>(window, "RelearnSummary").IsVisible);
            Assert.AreEqual("1 oubli revu en fin de séance, retrouvé au second passage.", Named<TextBlock>(window, "RelearnSummary").Text);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    [DataRow(1440, ThemeKind.Light)]
    [DataRow(470, ThemeKind.Dark)]
    [DataRow(900, ThemeKind.HighContrast)]
    [DataRow(2560, ThemeKind.Dark)]
    public void The_notions_come_side_by_side_or_one_under_the_other(int width, ThemeKind theme)
    {
        using var ui = new UiThread();
        using var vault = new SessionVault(withGroup: true);
        var (window, session) = ShowSession(vault, width, theme);
        try
        {
            var start = session.Session.Items.IndexOf(session.Session.Items.First(item => item.Group is not null));
            for (var skip = 0; skip <= start; skip++)
            {
                session.NextCommand.Execute(null);
            }
            var companion = (IReviewPage)session.Current!;
            UiThread.Until(() => companion.Review is { Pass: not null });
            Settle(window);
            Assert.IsTrue(Named<Border>(window, "GroupChip").IsVisible);
            Assert.AreEqual("Routage dynamique · 2 sur 3", Named<TextBlock>(window, "GroupText").Text);
            var next = Descendants(window).OfType<Button>().Single(button => button.Name == "PassPrimary" && button.IsVisible);
            Assert.AreEqual(ConfusablesText.Continue, AutomationProperties.GetName(next));
            ((FrameworkElement)window.Content).Capture(FormattableString.Invariant($"33E-avec-{width}-{theme}"));

            session.NextCommand.Execute(null);
            session.NextCommand.Execute(null);
            var comparison = (ConfusableComparisonViewModel)session.Current!;
            UiThread.Until(() => comparison.IsLoaded);
            Settle(window);
            var view = Descendants(window).OfType<ConfusableComparisonPage>().Single();
            Assert.AreEqual(width < 640 ? 1 : 3, view.NotionColumns, "côte à côte quand la place le permet, l'une sous l'autre sinon");
            var notions = Named<ItemsControl>(view, "Notions");
            Assert.IsLessThanOrEqualTo(window.ActualWidth, notions.TranslatePoint(new Point(notions.ActualWidth, 0), window).X + 0.5, "rien ne dépasse");
            Assert.IsTrue(Named<Button>(view, "ContinueButton").IsVisible);
            Assert.AreSame(session.NextCommand, Named<Button>(view, "ContinueButton").Command);
            comparison.Typed = "OSPF : état de liens, coût. EIGRP : Cisco, débit et délai. RIP : sauts, 15 au plus.";
            Settle(window);
            ((FrameworkElement)window.Content).Capture(FormattableString.Invariant($"33E-comparer-{width}-{theme}"));
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    [DataRow(1440, ThemeKind.Light)]
    [DataRow(470, ThemeKind.Dark)]
    [DataRow(900, ThemeKind.HighContrast)]
    public void The_dialog_and_the_setting_fit_in_every_theme(int width, ThemeKind theme)
    {
        using var ui = new UiThread();
        using var vault = new SessionVault(withGroup: true);
        var actions = new SheetActionsViewModel(vault.App.Sheets, vault.App.Folders, vault.App.Reviews, vault.App.Reminders, vault.App.Trash, vault.Navigation, vault.Time)
        {
            Confusables = new ConfusablesDialogViewModel(vault.App.Confusables),
        };
        vault.Shell.SheetActions = actions;
        var test = new TestShell(theme == ThemeKind.Dark);
        test.Design.Theme = theme;
        var window = new ShellWindow(vault.Shell) { ShowActivated = false, Left = -10000, Top = -10000, Width = width, Height = 820, WindowStartupLocation = WindowStartupLocation.Manual };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Show();
        try
        {
            if (window.Content is Panel { Background: null } root)
            {
                root.SetResourceReference(Panel.BackgroundProperty, "Kyf.Brush.Background");
            }
            vault.Shell.ShowWorkspace();
            actions.Confusables.OpenAsync([(ItemKind.Passage, vault.Ospf, vault.Routing)]).GetAwaiter();
            UiThread.Until(() => actions.Confusables.IsOpen && actions.Confusables.Members.Count == 3);
            Settle(window);
            var dialog = Named<KyfRev.DesignSystem.Controls.Dialog>(window, "ConfusablesDialog");
            Assert.IsTrue(dialog.IsOpen);
            Assert.AreEqual("Routage dynamique", Named<TextBox>(window, "ConfusablesName").Text);
            Assert.AreEqual(3, Named<ItemsControl>(window, "ConfusablesMembers").Items.Count);
            Assert.IsTrue(Named<CheckBox>(window, "ConfusablesBringsOthers").IsChecked);
            ((FrameworkElement)window.Content).Capture(FormattableString.Invariant($"33E-groupe-{width}-{theme}"));
            actions.Confusables.Query = "Port";
            UiThread.Until(() => actions.Confusables.HasCandidates);
            Settle(window);
            Assert.IsTrue(Named<ListBox>(window, "ConfusablesCandidates").IsVisible);
            ((FrameworkElement)window.Content).Capture(FormattableString.Invariant($"33E-ajouter-{width}-{theme}"));

            // Au clavier : ↓ mène aux propositions, Entrée ajoute ; « Enregistrer » écrit le groupe.
            var query = Named<TextBox>(window, "ConfusablesQuery");
            var down = new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(query)!, 0, System.Windows.Input.Key.Down)
            {
                RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent,
            };
            query.RaiseEvent(down);
            Assert.IsTrue(down.Handled);
            var list = Named<ListBox>(window, "ConfusablesCandidates");
            Assert.AreEqual(0, list.SelectedIndex);
            var enter = new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(list)!, 0, System.Windows.Input.Key.Enter)
            {
                RoutedEvent = System.Windows.Input.Keyboard.KeyDownEvent,
            };
            list.RaiseEvent(enter);
            Assert.HasCount(4, actions.Confusables.Members, "« Port d'accès » ajouté");
            dialog.Close(KyfRev.DesignSystem.Controls.DialogChoice.Primary);
            UiThread.Until(() => actions.Done is not null);
            Assert.HasCount(4, vault.App.Confusables.Groups().Value.Single().Members);
            Assert.IsFalse(actions.Confusables.IsOpen);

            // Rouverte, puis Annuler : rien ne change.
            actions.Confusables.OpenAsync([(ItemKind.Passage, vault.Ospf, vault.Routing)]).GetAwaiter();
            UiThread.Until(() => actions.Confusables.IsOpen);
            Settle(window);
            actions.Confusables.Query = "Atome";
            UiThread.Until(() => actions.Confusables.HasCandidates);
            var typed = new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(query)!, 0, System.Windows.Input.Key.Enter)
            {
                RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent,
            };
            query.RaiseEvent(typed);
            Assert.HasCount(5, actions.Confusables.Members, "Entrée dans la recherche ajoute la première");
            dialog.Close(KyfRev.DesignSystem.Controls.DialogChoice.Secondary);
            Assert.IsFalse(actions.Confusables.IsOpen);
            Assert.HasCount(4, vault.App.Confusables.Groups().Value.Single().Members);
        }
        finally
        {
            window.Close();
        }

        // Le réglage, dans Paramètres › Révisions.
        var machine = new MachineSettings(new MemoryMachinePreferences());
        var revisions = new SettingsPageViewModel(vault.App.Settings, TimeProvider.System, machine);
        var design = new DesignResources(theme, reducedMotion: true);
        var frame = new Border { Width = width, Padding = new Thickness(16), Child = new Border { Height = 1100, Child = new SettingsPage { DataContext = revisions } } };
        frame.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Background");
        var settings = new Window { Content = new Canvas { Children = { frame } }, ShowActivated = false, Left = -10000, Top = -10000, Width = 800, Height = 600 };
        settings.Resources.MergedDictionaries.Add(design.Dictionary);
        settings.Show();
        try
        {
            UiThread.Until(() => revisions.IsReady);
            Settle(settings);
            var card = Named<FrameworkElement>(settings, "RelearnCard");
            Assert.IsTrue(card.IsVisible);
            Assert.IsLessThanOrEqualTo(frame.ActualWidth - 16 + 0.5, card.TranslatePoint(new Point(card.ActualWidth, 0), frame).X, "la carte tient dans la largeur");
            Assert.AreEqual("2", Named<TextBox>(settings, "RelearnReturnsBox").Text);
            Assert.AreEqual("10", Named<TextBox>(settings, "RelearnMaximumBox").Text);
            Assert.AreEqual(RelearnText.Enabled, AutomationProperties.GetName(Named<CheckBox>(settings, "RelearnBox")));
            frame.Capture(FormattableString.Invariant($"32C-reglage-{width}-{theme}"));
        }
        finally
        {
            settings.Close();
        }
    }

    private static (Window Window, StudySessionViewModel Session) ShowSession(SessionVault vault, int width, ThemeKind theme)
    {
        var test = new TestShell(theme == ThemeKind.Dark);
        test.Design.Theme = theme;
        var window = new ShellWindow(vault.Shell) { ShowActivated = false, Left = -10000, Top = -10000, Width = width, Height = 800, WindowStartupLocation = WindowStartupLocation.Manual };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Show();
        if (window.Content is Panel { Background: null } root)
        {
            root.SetResourceReference(Panel.BackgroundProperty, "Kyf.Brush.Background");
        }
        vault.Shell.ShowWorkspace();
        UiThread.Until(() => vault.Dashboard.Dashboard is not null);
        vault.Dashboard.StartCommand.Execute(null);
        var session = (StudySessionViewModel)vault.Shell.Current.Page;
        var never = new TaskCompletionSource();
        session.Wait = (_, _) => never.Task;
        return (window, session);
    }

    private static void Settle(Window window)
    {
        for (var pass = 0; pass < 6; pass++)
        {
            TestShell.Flush();
            window.UpdateLayout();
        }
    }

    /// <summary>L'élément de ce nom ; celui qui se voit s'il y en a plusieurs (la page d'avant peut rester dans l'arbre).</summary>
    private static T Named<T>(DependencyObject root, string name)
        where T : FrameworkElement
    {
        var named = Descendants(root).OfType<T>().Where(element => element.Name == name).ToList();
        return named.FirstOrDefault(element => element.IsVisible) ?? named.First();
    }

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

    /// <summary>Un coffre de trois fiches dues ; avec le groupe, la fiche « Routage » et ses trois définitions, EIGRP déjà revue.</summary>
    private sealed class SessionVault : IDisposable
    {
        private readonly TestVaults _vaults;

        public SessionVault(MachineSettings? machine = null, bool withGroup = false)
        {
            Time = new FakeTime(new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.Zero));
            _vaults = new TestVaults(AppMode.Development, Time);
            Assert.IsNotNull(App.Vaults.Create(_vaults.PathOf("Coffre")).Vault);
            foreach (var title in new[] { "Atome", "Méiose", "Mitose" })
            {
                var id = App.Sheets.Create("Sciences", title, null).Value;
                Assert.IsTrue(App.Editing.Save(id, $"# {title}\n\nUn **mot** à retrouver, puis **un autre**.\n", App.Sheets.Open(id).Value.Fingerprint, 1).Succeeded);
            }
            Routing = App.Sheets.Create("Réseau", "Routage", null).Value;
            Ospf = App.Annotations.CreateDefinition(Routing, Anchor("OSPF"), new Definition("OSPF", "Protocole à état de liens : chaque routeur connaît toute la topologie de sa zone.")).Value;
            Eigrp = App.Annotations.CreateDefinition(Routing, Anchor("EIGRP"), new Definition("EIGRP", "Vecteur de distance avancé, de Cisco.")).Value;
            Rip = App.Annotations.CreateDefinition(Routing, Anchor("RIP"), new Definition("RIP", "Vecteur de distance. Métrique : le nombre de sauts, 15 au plus.")).Value;
            App.Sheets.Create("Réseau", "Port d'accès", null).Value.ToString();
            Time.Now += TimeSpan.FromDays(2);
            if (withGroup)
            {
                Assert.IsTrue(App.Reviews.Validate(ItemKind.Passage, Eigrp).Succeeded, "EIGRP revue : elle n'est plus due");
                var members = new[] { Ospf, Eigrp, Rip }.Select(id => App.Confusables.Member(ItemKind.Passage, id, Routing).Value!).ToList();
                Assert.IsTrue(App.Confusables.Save(null, "Routage dynamique", members, bringsOthers: true).Succeeded);
            }
            else
            {
                // Sans groupe, seules les trois fiches de Sciences sont dues.
                foreach (var id in new[] { Routing, Ospf, Eigrp, Rip })
                {
                    Assert.IsTrue(App.Reviews.Validate(id == Routing ? ItemKind.Sheet : ItemKind.Passage, id).Succeeded);
                }
                Assert.IsTrue(App.Reviews.Validate(ItemKind.Sheet, App.Sheets.List().Value.Single(sheet => sheet.Title == "Port d'accès").Id).Succeeded);
            }
            var test = new TestShell();
            Navigation = new ReviewNavigation(App.Sheets, App.Annotations, App.Reviews, App.Reminders, App.Vaults, Sessions, Time, new RecordingLinks(), App.Editing, FakeEnvironment.Markdown(), App.Settings, machine: machine)
            {
                Confusables = App.Confusables,
            };
            Dashboard = new DashboardPageViewModel(App.Reminders, App.Sheets, Navigation);
            Shell = new ShellViewModel(CorePages.All(new Dictionary<string, object> { [CorePages.Today] = Dashboard }), test.Appearance, test.Gallery);
            Navigation.Attach(Shell);
        }

        public FakeTime Time { get; }

        public KyfRevApplication App => _vaults.App;

        public MemorySessions Sessions { get; } = new();

        public ReviewNavigation Navigation { get; }

        public DashboardPageViewModel Dashboard { get; }

        public ShellViewModel Shell { get; }

        public string Routing { get; }

        public string Ospf { get; }

        public string Eigrp { get; }

        public string Rip { get; }

        public async Task<StudySessionViewModel> StartAsync()
        {
            Shell.ShowWorkspace();
            await Waiting.UntilAsync(() => Dashboard.Dashboard is not null);
            Dashboard.StartCommand.Execute(null);
            var session = (StudySessionViewModel)Shell.Current.Page;
            var never = new TaskCompletionSource();
            session.Wait = (_, _) => never.Task;
            return session;
        }

        public static async Task<IReviewPage> LoadedAsync(StudySessionViewModel session)
        {
            var page = (IReviewPage)session.Current!;
            await Waiting.UntilAsync(() => page.Review is { InSession: true });
            return page;
        }

        public void Dispose() => _vaults.Dispose();

        private static Anchor Anchor(string exact) => new(exact, string.Empty, " : un protocole.", 0, exact.Length, [], 1, "sha256:aa");
    }
}
