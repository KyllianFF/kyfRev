using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Application.Text;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 37A, « Fusionner deux copies de conflit », et sa part de 37D (la fusion à 470 px, en sombre), sur un vrai coffre
/// et une horloge simulée : Santé du coffre propose la fusion et dit le suivi fusionné seul ; la comparaison partie par
/// partie, « Fusionner » bloqué tant qu'une différence reste ; le compte rendu, et la fusion défaite ; de la fenêtre étroite
/// à la très large, dans les trois thèmes. Avec <c>KYFREV_CAPTURES</c> (un dossier), chaque essai y écrit les images qu'il a
/// regardées.
/// </summary>
[TestClass]
public sealed class ConflictMergeTests
{
    private const string Body =
        "# La mitose\n\nLa division d'une cellule en deux cellules filles identiques.\n\n"
        + "## Prophase\n\nLes chromosomes se condensent et deviennent visibles.\n\n"
        + "## Métaphase\n\nLes chromosomes, très condensés, s'alignent sur la plaque équatoriale. Chaque chromatide est reliée à un pôle par les microtubules du fuseau.\n\n"
        + "## Anaphase\n\nLes chromatides sœurs se séparent et migrent vers les pôles.\n\n"
        + "## À retenir\n\nQuatre phases : prophase, métaphase, anaphase, télophase.\n";

    /// <summary>Le coffre de la planche : « La mitose », sa copie venue de PORTABLE, et un suivi en conflit déjà fusionné seul.</summary>
    private sealed class MergeVault : IDisposable
    {
        public MergeVault()
        {
            Time = new FakeTime(new DateTimeOffset(2026, 11, 12, 9, 0, 0, TimeSpan.Zero));
            Vaults = new TestVaults(AppMode.Development, Time);
            var root = Root = Vaults.CreateVault("Coffre");
            Assert.IsNull(Vaults.App.Vaults.Open(root).OpenError);
            var app = Vaults.App;
            Id = app.Sheets.Create("Biologie", "La mitose", null).Value;
            Assert.IsTrue(app.Editing.Save(Id, Body, app.Sheets.Open(Id).Value.Fingerprint, 1).Succeeded);
            // J1 le 13/11 et J3 le 15/11 ici ; la copie de PORTABLE a aussi J7 le 22/11.
            Time.Now = new DateTimeOffset(2026, 11, 13, 9, 0, 0, TimeSpan.Zero);
            Assert.IsTrue(app.Reviews.Validate(ItemKind.Sheet, Id).Succeeded);
            Time.Now = new DateTimeOffset(2026, 11, 15, 9, 0, 0, TimeSpan.Zero);
            Assert.IsTrue(app.Reviews.Validate(ItemKind.Sheet, Id).Succeeded);
            var tracking = Path.Combine(root, ".suivi", "fiches", Id + ".json");
            var here = File.ReadAllBytes(tracking);
            Time.Now = new DateTimeOffset(2026, 11, 22, 9, 0, 0, TimeSpan.Zero);
            Assert.IsTrue(app.Reviews.Validate(ItemKind.Sheet, Id).Succeeded);
            File.WriteAllBytes(Path.Combine(root, ".suivi", "fiches", Id + "-PORTABLE.json"), File.ReadAllBytes(tracking));
            File.WriteAllBytes(tracking, here);

            SheetPath = Path.Combine(root, "fiches", "Biologie", "La mitose.md");
            var text = File.ReadAllText(SheetPath);
            CopyFile = Path.Combine(root, "fiches", "Biologie", "La mitose (copie en conflit de PORTABLE 2026-11-27).md");
            File.WriteAllText(CopyFile, text
                .Replace("se condensent et deviennent visibles.", "se condensent ; l'enveloppe nucléaire disparaît.", StringComparison.Ordinal)
                .Replace("Chaque chromatide est reliée à un pôle par les microtubules du fuseau.", "Les kinétochores des chromatides sœurs s'attachent aux microtubules des deux pôles.", StringComparison.Ordinal)
                .Replace("## À retenir", "## Télophase\n\nUne enveloppe nucléaire se reforme autour de chaque lot de chromosomes, qui se décondensent.\n\n## À retenir", StringComparison.Ordinal)
                .Replace("Quatre phases", "Cinq phases", StringComparison.Ordinal));
            File.SetLastWriteTimeUtc(CopyFile, new DateTime(2026, 11, 27, 17, 40, 0, DateTimeKind.Utc));
            File.SetLastWriteTimeUtc(SheetPath, new DateTime(2026, 11, 27, 17, 42, 0, DateTimeKind.Utc));
            Time.Now = new DateTimeOffset(2026, 11, 28, 7, 12, 0, TimeSpan.Zero);
            Opener = new FakeOpener();
            Page = new HealthPageViewModel(app.Maintenance, app.Backups, app.Sheets, Opener, () => "Le diagnostic", _ => { }) { Now = () => Time.Now };
        }

        public FakeTime Time { get; }

        public string Root { get; }

        public TestVaults Vaults { get; }

        public string Id { get; }

        public string SheetPath { get; }

        public string CopyFile { get; }

        public FakeOpener Opener { get; }

        public HealthPageViewModel Page { get; }

        /// <summary>« Analyser à nouveau » : le suivi en conflit se fusionne seul.</summary>
        public void Analyze()
        {
            Page.AnalyzeCommand.Execute(null);
            UiThread.Until(() => Page.IsLoaded && Page.IsIdle);
        }

        /// <summary>« Comparer et fusionner… » sur la fiche.</summary>
        public ConflictMergeViewModel OpenMerge()
        {
            var row = Page.Sections.Single(section => section.Title.StartsWith("Copies de conflit", StringComparison.Ordinal)).Rows.Single();
            row.Action!.Execute(null);
            UiThread.Until(() => Page.Merge is not null);
            return Page.Merge!;
        }

        public void Dispose() => Vaults.Dispose();
    }

    [STATestMethod]
    public void Health_offers_the_merge_and_tells_the_tracking_merged_on_its_own()
    {
        using var ui = new UiThread();
        using var vault = new MergeVault();

        vault.Analyze();

        var conflicts = vault.Page.Sections.Single(section => section.Title == "Copies de conflit (1)");
        Assert.AreEqual(MergeText.SheetsHelp, conflicts.Help);
        var row = conflicts.Rows.Single();
        Assert.AreEqual("La mitose", row.Title);
        StringAssert.StartsWith(row.Detail, "copie de PORTABLE, ", StringComparison.Ordinal);
        StringAssert.EndsWith(row.Detail, " · 4 différences", StringComparison.Ordinal);
        Assert.AreEqual((MergeText.Compare, true, true, false), (row.ActionLabel, row.HasPrimaryRepair, row.HasGlyph, row.HasPlainRepair));
        Assert.AreEqual("1 point attend une décision. Rien n'est réparé ni effacé sans vous.", vault.Page.Summary);

        var information = vault.Page.Sections.Single(section => section.IsInformation).Rows[0];
        Assert.AreEqual("Suivi de « La mitose » : fusionné seul", information.Title);
        Assert.AreEqual(MergeText.TrackingDetailOf(new DateTimeOffset(2026, 11, 28, 7, 12, 0, TimeSpan.Zero), vault.Time.Now), information.Detail);
        Assert.AreEqual(
            "Ici · J0 12/11 · J1 13/11 · J3 15/11 · · PORTABLE · J7 22/11 · → prochaine · J14, le 6/12",
            string.Join(" · ", information.Chips.Select(chip => chip.Text)));
        Assert.AreEqual(MergeText.TrackingNote, information.Note);
        Assert.AreEqual(MergeText.UndoShort, information.ActionLabel);

        // « Défaire » : le suivi d'avant revient, et la copie du suivi reprend sa place.
        information.Action!.Execute(null);
        UiThread.Until(() => vault.Page.HasMessage && vault.Page.IsIdle);
        Assert.AreEqual(MergeText.TrackingUndone, vault.Page.Message);
        Assert.AreEqual("J7", vault.Vaults.App.Sheets.Open(vault.Id).Value.Review.Step);
    }

    [STATestMethod]
    public void A_quote_keeps_one_side_and_everything_settled_undoes_from_the_data_settings()
    {
        using var ui = new UiThread();
        using var vault = new MergeVault();
        var quotes = Path.Combine(vault.Root, "citations");
        Directory.CreateDirectory(quotes);
        File.WriteAllText(Path.Combine(quotes, "Camus.md"), "Ici.\n");
        File.WriteAllText(Path.Combine(quotes, "Camus (PORTABLE's conflicted copy 2026-11-27).md"), "Là-bas.\n");
        vault.Analyze();
        var section = vault.Page.Sections.Single(item => item.Title.StartsWith("Copies de conflit", StringComparison.Ordinal));
        Assert.AreEqual(HealthText.ConflictsHelp, section.Help, "pas seulement des fiches");
        var row = section.Rows.Single(item => item.Title.StartsWith("Camus", StringComparison.Ordinal));
        Assert.AreEqual((MergeText.KeepOriginal, MergeText.KeepCopy, true, true), (row.ActionLabel, row.SecondLabel, row.HasPlainRepair, row.HasSecond));
        Assert.AreEqual("Garder la copie : Camus (PORTABLE's conflicted copy 2026-11-27).md", row.SecondName);
        var view = new HealthPage { DataContext = vault.Page };
        Assert.HasCount(3, view.RowMenuItems(row), "garder l'original, garder la copie, copier");

        row.SecondAction!.Execute(null);
        UiThread.Until(() => vault.Page.HasMessage && vault.Page.IsIdle);
        Assert.AreEqual(MergeText.SideKept, vault.Page.Message);
        Assert.AreEqual("Là-bas.\n", File.ReadAllText(Path.Combine(quotes, "Camus.md")));

        // Paramètres › Données : la citation et le suivi fusionné seul sont dans la corbeille ; « Restaurer » les défait.
        var app = vault.Vaults.App;
        var data = new DataSettingsViewModel(app.Vaults, app.Backups, app.Trash, app.Annotations, app.Exports, app.Settings, vault.Vaults.Picker, new FakeOpener(), () => { })
        {
            Conflicts = app.Maintenance,
        };
        data.ReloadCommand.Execute(null);
        UiThread.Until(() => data.IsLoaded);
        var settled = data.Trash.Single(item => item.Title == "Camus.md");
        Assert.IsFalse(settled.HasEraser, "un conflit réglé se défait, il ne s'efface pas d'ici");
        StringAssert.StartsWith(settled.Detail, "Copie de conflit réglée · le ", StringComparison.Ordinal);
        StringAssert.StartsWith(data.Trash.Single(item => item.Title == "La mitose").Detail, "Suivi fusionné seul · ", StringComparison.Ordinal);
        settled.Restore.Execute(null);
        UiThread.Until(() => data.HasMessage);
        Assert.AreEqual(MergeText.SettledUndone, data.Message);
        Assert.AreEqual("Ici.\n", File.ReadAllText(Path.Combine(quotes, "Camus.md")));

        // La copie d'une fiche partie entre-temps : « Comparer et fusionner… » le dit, rien ne s'ouvre.
        File.Move(vault.CopyFile, Path.Combine(vault.Root, "ailleurs.md"));
        vault.Page.Sections.Single(item => item.Title.StartsWith("Copies de conflit", StringComparison.Ordinal)).Rows[0].Action!.Execute(null);
        UiThread.Until(() => vault.Page.HasError && vault.Page.IsIdle);
        Assert.IsNull(vault.Page.Merge);
        vault.Page.Forget();
        Assert.IsFalse(vault.Page.HasMerge);
    }

    [STATestMethod]
    public void Merging_waits_for_every_difference_and_then_undoes()
    {
        using var ui = new UiThread();
        using var vault = new MergeVault();
        vault.Analyze();
        var merge = vault.OpenMerge();

        Assert.AreEqual("Fusionner deux copies de « La mitose »", merge.Title);
        Assert.AreEqual("Biologie · 7 parties, 4 diffèrent", merge.Subtitle);
        Assert.AreEqual("La copie, venue de PORTABLE", merge.CopyHeading);
        Assert.AreEqual("identique identique à régler à régler identique reprise à régler", string.Join(" ", merge.Parts.Select(part => part.Status)));
        Assert.AreEqual("En-tête (étiquettes)", merge.Parts[0].Title);
        Assert.AreEqual(merge.Parts[2], merge.Current, "la première différence à régler");
        Assert.AreEqual("1 sur 4 réglées", merge.Progress);
        Assert.IsFalse(merge.CanMerge, "« Fusionner » attend");
        Assert.IsFalse(merge.MergeCommand.CanExecute(null));

        merge.KeepBothCommand.Execute(null);
        merge.NextDifferenceCommand.Execute(null);
        Assert.AreEqual("Métaphase", merge.Current.Title);
        Assert.AreEqual("différence 2 sur 4", merge.Current.Position);
        merge.KeepCopyCommand.Execute(null);
        Assert.AreEqual(("3 sur 4 réglées", "reste : À retenir"), (merge.Progress, merge.Remaining));
        StringAssert.StartsWith(merge.Current.Spoken, "Métaphase, différence 2 sur 4, la copie. Sur ce poste : Les chromosomes", StringComparison.Ordinal);
        merge.NextDifferenceCommand.Execute(null);
        Assert.AreEqual("À retenir", merge.Current.Title, "F8 va à la prochaine à régler");
        merge.KeepHereCommand.Execute(null);
        Assert.IsTrue(merge.CanMerge);
        merge.View = 1;
        StringAssert.Contains(merge.ResultText, "Une enveloppe nucléaire se reforme", StringComparison.Ordinal);

        merge.MergeCommand.Execute(null);
        UiThread.Until(() => merge.IsDone);
        Assert.AreEqual(merge.ResultText, File.ReadAllText(vault.SheetPath));
        Assert.IsFalse(File.Exists(vault.CopyFile));
        Assert.AreEqual("« La mitose » est fusionnée", merge.DoneTitle);
        Assert.AreEqual(
            "3 parties identiques, gardées telles quelles | Prophase : les deux, celle de ce poste puis celle de la copie | Métaphase : celle de la copie | Télophase : reprise de la copie | À retenir : celle de ce poste",
            string.Join(" | ", merge.DoneLines));
        Assert.AreEqual("« La mitose » est fusionnée. Quatre différences réglées. La copie est dans la corbeille.", merge.Announcement);
        Assert.IsFalse(merge.CanMerge, "une fois écrite, elle ne s'écrit pas deux fois");

        merge.OpenSheetCommand.Execute(null);
        Assert.AreEqual(vault.Id, vault.Opener.Opened.Single());

        merge.UndoCommand.Execute(null);
        UiThread.Until(() => vault.Page.Merge is null && vault.Page.IsIdle);
        Assert.AreEqual(MergeText.Undone, vault.Page.Message);
        Assert.IsTrue(File.Exists(vault.CopyFile));
        Assert.DoesNotContain("Télophase", File.ReadAllText(vault.SheetPath));
    }

    [STATestMethod]
    [DataRow(1280, ThemeKind.Light)]
    [DataRow(470, ThemeKind.Dark)]
    [DataRow(900, ThemeKind.HighContrast)]
    [DataRow(2560, ThemeKind.Light)]
    public void The_merge_fits_at_every_width_in_every_theme(int width, ThemeKind theme)
    {
        using var ui = new UiThread();
        using var vault = new MergeVault();
        vault.Analyze();
        var test = new TestShell(theme == ThemeKind.Dark);
        test.Design.Theme = theme;
        var view = new HealthPage { DataContext = vault.Page };
        var window = new Window { Content = view, ShowActivated = false, Left = -10000, Top = -10000, Width = width, Height = 820, WindowStartupLocation = WindowStartupLocation.Manual };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        view.SetResourceReference(Control.BackgroundProperty, "Kyf.Brush.Background");
        window.Show();
        try
        {
            Settle(window);
            AssertFits(view);
            view.Capture(FormattableString.Invariant($"37A-sante-{width}-{theme}"));

            var merge = vault.OpenMerge();
            Settle(window);
            var mergeView = Descendants(view).OfType<ConflictMergeView>().Single();
            Assert.AreEqual(width < ConflictMergeView.NarrowWidth, merge.IsNarrow);
            merge.KeepBothCommand.Execute(null);
            merge.NextDifferenceCommand.Execute(null);
            merge.KeepCopyCommand.Execute(null);
            Settle(window);
            var picker = Named<ComboBox>(mergeView, "PartPicker");
            Assert.AreEqual(merge.IsNarrow, picker.IsVisible, "à l'étroit, les parties dans une liste déroulante");
            Assert.AreEqual(!merge.IsNarrow, Named<ListBox>(mergeView, "PartsList").IsVisible);
            Assert.IsTrue((merge.IsNarrow ? Named<Button>(mergeView, "NarrowMerge") : Named<Button>(mergeView, "MergeButton")).IsVisible, "« Fusionner » reste visible");
            Assert.IsFalse((merge.IsNarrow ? Named<Button>(mergeView, "NarrowMerge") : Named<Button>(mergeView, "MergeButton")).IsEnabled, "bloqué tant qu'une différence reste");
            var card = mergeView.CardOf(merge.Current)!;
            var here = Named<Border>(card, "HereCell");
            var copy = Named<Border>(card, "CopyCell");
            var hereAt = here.TranslatePoint(default, card);
            var copyAt = copy.TranslatePoint(default, card);
            Assert.AreEqual(merge.IsNarrow, copyAt.Y > hereAt.Y + 1, "à l'étroit, les deux versions l'une sous l'autre");
            AssertFits(mergeView);
            if (width >= 2000)
            {
                Assert.IsLessThanOrEqualTo(1441, Named<Grid>(mergeView, "Comparing").ActualWidth, "la fusion reste centrée, à deux colonnes de lecture");
            }
            var bindings = mergeView.InputBindings.OfType<KeyBinding>().ToList();
            Assert.AreSame(merge.KeepHereCommand, bindings.Single(binding => binding.Gesture is KeyGesture { Key: Key.D1, Modifiers: ModifierKeys.Alt }).Command);
            Assert.AreSame(merge.NextDifferenceCommand, bindings.Single(binding => binding.Key == Key.F8).Command);
            // Les mots qui changent : sur fond ambre, barrés ici, soulignés dans la copie.
            var changed = Named<TextBlock>(card, "HereText").Inlines.OfType<System.Windows.Documents.Run>().First(run => run.TextDecorations.Count > 0);
            Assert.AreEqual(TextDecorations.Strikethrough, changed.TextDecorations);
            Assert.IsNotNull(changed.Background);
            mergeView.Capture(FormattableString.Invariant($"37A-fusion-{width}-{theme}"));

            // « Les deux ▾ » ouvre l'ordre sous le bouton.
            var both = Named<Button>(card, merge.IsNarrow ? "NarrowBoth" : "BothButton");
            both.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert.IsTrue(both.ContextMenu!.IsOpen);
            Assert.AreSame(both, both.ContextMenu.PlacementTarget);
            both.ContextMenu.IsOpen = false;
            var loose = new Border();
            MergeInlines.SetSide(loose, MergeSideKind.Copy);
            MergeInlines.SetRuns(loose, [new WordRun("rien", true)]);
            Assert.AreEqual(MergeSideKind.Copy, MergeInlines.GetSide(loose), "hors d'un texte, rien ne se remplit");

            merge.View = 1;
            Settle(window);
            Assert.IsTrue(Named<TextBox>(mergeView, "ResultBox").IsVisible);
            merge.View = 0;

            merge.NextDifferenceCommand.Execute(null);
            merge.KeepHereCommand.Execute(null);
            vault.Time.Now = vault.Time.Now.AddMinutes(8);
            merge.MergeCommand.Execute(null);
            UiThread.Until(() => merge.IsDone);
            Settle(window);
            AssertFits(mergeView);
            mergeView.Capture(FormattableString.Invariant($"37A-apres-{width}-{theme}"));
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_part_says_what_is_kept_and_allows_only_what_makes_sense()
    {
        using var ui = new UiThread();
        var conflict = Conflict(
            "---\nid: f_1\n---\n## A\n\nun\n\n## B\n\ndeux\n\n## Seule ici\n\nici\n",
            "---\nid: f_1\ntags: [x]\n---\n## A\n\nun\n\n## B\n\ndeux bis\n\n## C\n\ntrois\n\n## D\n\nquatre\n");
        string? left = null;
        var merge = new ConflictMergeViewModel(conflict, (_, _) => Outcome.Refused<SheetMergeDone>("Refusé."), _ => Outcome.Refused<Done>("Non."), message => left = message, _ => { });

        var header = merge.Parts[0];
        Assert.AreEqual(("En-tête (étiquettes)", "à régler", MergeTone.Pending, false), (header.Title, header.Status, header.Tone, header.AllowsBoth));
        header.KeepBothCommand.Execute(null);
        Assert.AreEqual(MergeChoice.Unresolved, header.Choice, "l'en-tête n'a qu'un identifiant : pas les deux");
        header.WriteByHandCommand.Execute(null);
        Assert.IsTrue(header.IsHandOpen);
        Assert.AreEqual(("à la main", MergeText.LongHand, MergeTone.Settled), (header.Status, header.StatusLong, header.Tone));
        header.HandText = "---\nid: f_1\n---\n";
        StringAssert.StartsWith(merge.ResultText, "---\nid: f_1\n---\n", StringComparison.Ordinal);
        header.KeepCopyCommand.Execute(null);
        Assert.IsFalse(header.IsHandOpen);
        Assert.AreEqual(("la copie", MergeText.LongCopy), (header.Status, header.StatusLong));
        header.WriteByHandCommand.Execute(null);
        Assert.AreEqual("---\nid: f_1\ntags: [x]\n---\n", header.HandText, "le champ part de ce qui était gardé");

        var b = merge.Parts.Single(part => part.Title == "B");
        b.KeepBothCopyFirstCommand.Execute(null);
        Assert.AreEqual(("les deux", MergeText.LongBothCopyFirst, true, true), (b.Status, b.StatusLong, b.IsHereKept, b.IsCopyKept));
        b.KeepBothCommand.Execute(null);
        Assert.AreEqual(MergeText.LongBothHereFirst, b.StatusLong);
        b.KeepHereCommand.Execute(null);
        Assert.AreEqual(("ce poste", MergeText.LongHere), (b.Status, b.StatusLong));
        b.WriteByHandCommand.Execute(null);
        Assert.AreEqual("deux", b.HandText);
        b.ShowCommand.Execute(null);
        Assert.AreSame(b, merge.Current);
        Assert.IsTrue(b.IsExpanded);

        var onlyHere = merge.Parts.Single(part => part.OnlyHere);
        Assert.AreEqual(("gardée", MergeText.LongKept, MergeTone.Taken, MergeText.Leave), (onlyHere.Status, onlyHere.StatusLong, onlyHere.Tone, onlyHere.LeaveLabel));
        onlyHere.ToggleLeaveCommand.Execute(null);
        Assert.AreEqual(("laissée", MergeText.LongHereLeft, MergeText.TakeBack, true), (onlyHere.Status, onlyHere.StatusLong, onlyHere.LeaveLabel, onlyHere.IsLeft));
        onlyHere.ToggleLeaveCommand.Execute(null);
        Assert.AreEqual(MergeChoice.Here, onlyHere.Choice);
        var onlyCopy = merge.Parts.First(part => part.OnlyCopy);
        Assert.AreEqual(("reprise", MergeText.LongTaken), (onlyCopy.Status, onlyCopy.StatusLong));
        onlyCopy.ToggleLeaveCommand.Execute(null);
        Assert.AreEqual(MergeText.LongCopyLeft, onlyCopy.StatusLong);
        onlyCopy.KeepHereCommand.Execute(null);
        Assert.AreEqual(MergeChoice.Leave, onlyCopy.Choice, "absente d'ici : rien à garder de ce côté");
        Assert.AreEqual(onlyCopy.Pick, onlyCopy.ToString());
        StringAssert.Contains(onlyCopy.Spoken, MergeText.AbsentHere, StringComparison.Ordinal);
        StringAssert.Contains(onlyHere.Spoken, MergeText.AbsentCopy, StringComparison.Ordinal);
        Assert.AreEqual(("identique", MergeTone.Neutral), (merge.Parts[1].Status, merge.Parts[1].Tone));
        merge.Parts[1].WriteByHandCommand.Execute(null);
        Assert.IsFalse(merge.Parts[1].IsHandOpen, "une partie identique ne s'écrit pas à la main");

        // « Fusionner » refusé : le refus se dit, rien ne change.
        Assert.IsTrue(merge.CanMerge);
        merge.MergeCommand.Execute(null);
        UiThread.Until(() => merge.IsIdle && merge.HasError);
        Assert.AreEqual("Refusé.", merge.Error);
        Assert.IsFalse(merge.IsDone);
        merge.UndoCommand.Execute(null);
        merge.CancelCommand.Execute(null);
        Assert.IsNull(left);

        // Ce que le compte rendu dira de chaque choix.
        b.KeepBothCopyFirstCommand.Execute(null);
        Assert.AreEqual("B : les deux, celle de la copie puis celle de ce poste", b.DoneLine);
        b.WriteByHandCommand.Execute(null);
        Assert.AreEqual("B : écrite à la main", b.DoneLine);
        Assert.AreEqual("Seule ici : gardée de ce poste", onlyHere.DoneLine);
        onlyHere.ToggleLeaveCommand.Execute(null);
        Assert.AreEqual("Seule ici : laissée de côté", onlyHere.DoneLine);
        Assert.AreEqual("C : laissée de côté", onlyCopy.DoneLine);
        Assert.AreEqual("D : reprise de la copie", merge.Parts.Single(part => part.Title == "D").DoneLine);
        Assert.IsTrue(merge.IsWide);
        merge.IsNarrow = true;
        Assert.IsFalse(merge.IsWide);
        Assert.AreEqual(MergeText.ShortTitleOf("Fiche"), merge.ShortTitle);
        Assert.AreEqual("5 différences · 5 réglées", merge.ShortSubtitle);
        Assert.AreEqual(string.Empty, merge.HereModified);
        Assert.AreEqual("La copie", merge.CopyShort);
        Assert.AreEqual("Sur ce poste", merge.HereShort);
    }

    [STATestMethod]
    public void An_undo_that_is_refused_says_so_and_stays()
    {
        using var ui = new UiThread();
        var conflict = Conflict("## A\n\nun\n\n## B\n\nb\n", "## A\n\nun bis\n\n## B\n\nb\n");
        var left = (string?)"pas encore";
        var merge = new ConflictMergeViewModel(conflict, (_, _) => Outcome.Of(new SheetMergeDone("r", "fiches/Fiche.md", DateTimeOffset.Now)), _ => Outcome.Refused<Done>("Non."), message => left = message, _ => { }, () => DateTimeOffset.Now);
        Assert.AreEqual("tout est réglé", MergeText.RemainingOf([]));
        merge.Current.KeepCopyCommand.Execute(null);
        merge.MergeCommand.Execute(null);
        UiThread.Until(() => merge.IsDone);

        merge.UndoCommand.Execute(null);
        UiThread.Until(() => merge.HasError);

        Assert.AreEqual("Non.", merge.Error);
        Assert.AreEqual("pas encore", left);
        merge.CancelCommand.Execute(null);
        Assert.IsNull(left);
        Assert.ThrowsExactly<ArgumentNullException>(() => new ConflictMergeViewModel(null!, (_, _) => null!, _ => null!, _ => { }, _ => { }));
        Assert.ThrowsExactly<ArgumentNullException>(() => new ConflictMergeViewModel(conflict, null!, _ => null!, _ => { }, _ => { }));
        Assert.ThrowsExactly<ArgumentNullException>(() => new ConflictMergeViewModel(conflict, (_, _) => null!, null!, _ => { }, _ => { }));
        Assert.ThrowsExactly<ArgumentNullException>(() => new ConflictMergeViewModel(conflict, (_, _) => null!, _ => null!, null!, _ => { }));
        Assert.ThrowsExactly<ArgumentNullException>(() => new ConflictMergeViewModel(conflict, (_, _) => null!, _ => null!, _ => { }, null!));
    }

    [TestMethod]
    public void The_texts_say_when_and_how_many()
    {
        var now = new DateTimeOffset(2026, 11, 28, 15, 0, 0, TimeSpan.Zero).ToLocalTime();
        var morning = new DateTimeOffset(now.Year, now.Month, now.Day, 8, 12, 0, now.Offset);
        Assert.AreEqual("ce matin à 08:12", MergeText.WhenOf(morning, now));
        Assert.AreEqual("cet après-midi à 13:00", MergeText.WhenOf(morning.AddHours(5).AddMinutes(-12), now));
        Assert.AreEqual("ce soir à 19:00", MergeText.WhenOf(morning.AddHours(10).AddMinutes(48), now));
        Assert.AreEqual("hier à 08:12", MergeText.WhenOf(morning.AddDays(-1), now));
        StringAssert.StartsWith(MergeText.WhenOf(morning.AddDays(-5), now), "le ", StringComparison.Ordinal);
        Assert.AreEqual("1 partie, 1 diffère", MergeText.SubtitleOf(string.Empty, 1, 1));
        Assert.AreEqual("1 sur 1 réglée", MergeText.ProgressOf(1, 1));
        Assert.AreEqual("reste : A et 2 autres", MergeText.RemainingOf(["A", "B", "C"]));
        Assert.AreEqual("1 partie identique, gardée telle quelle", MergeText.SameLineOf(1));
        Assert.AreEqual("« F » est fusionnée. Une différence réglée. La copie est dans la corbeille.", MergeText.AnnouncedOf("F", 1));
        Assert.AreEqual("« F » est fusionnée. 12 différences réglées. La copie est dans la corbeille.", MergeText.AnnouncedOf("F", 12));
        Assert.AreEqual("copie de l'autre poste · 1 différence", MergeText.ConflictDetailOf(null, null, 1));
        Assert.AreEqual("La copie", MergeText.CopyFromOf(null));
        Assert.AreEqual(string.Empty, MergeText.ModifiedOf(null));
        StringAssert.StartsWith(MergeText.SettledDetailOf(MergeText.SettledFile, now, null), "Copie de conflit réglée · le ", StringComparison.Ordinal);
        Assert.AreEqual("Comparer et fusionner : F", MergeText.CompareNameOf("F"));
        Assert.AreEqual("Défaire : F", MergeText.UndoNameOf("F"));
        Assert.AreEqual("Garder : F", MergeText.KeepNameOf("Garder", "F"));
        foreach (var count in Enumerable.Range(0, 11))
        {
            Assert.DoesNotContain("{", MergeText.AnnouncedOf("F", count));
        }
    }

    private static SheetConflict Conflict(string here, string copy) =>
        new("f_1", "Fiche", "fiches/Fiche.md", "fiches/Fiche (conflicted copy).md", null, null, null, here, copy, "sha256:a", "sha256:b");

    private static void Settle(Window window)
    {
        for (var pass = 0; pass < 6; pass++)
        {
            TestShell.Flush();
            window.UpdateLayout();
        }
    }

    private static void AssertFits(FrameworkElement root)
    {
        foreach (var element in Descendants(root).OfType<FrameworkElement>().Where(element => element.IsVisible && element is Control or TextBlock))
        {
            var right = element.TranslatePoint(new Point(element.ActualWidth, 0), root).X;
            Assert.IsLessThanOrEqualTo(root.ActualWidth + 0.5, right, $"{element.Name} ({element.GetType().Name}, « {(element as TextBlock)?.Text} ») dépasse à droite");
        }
    }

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
}
