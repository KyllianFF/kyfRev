using System.Collections.Immutable;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using KyfRev.Application.Model;
using KyfRev.DesignSystem;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Les mesures de la révision dans Statistiques (rangées 32A, 32B, 32F) : ce qui reste à chaque étape, tous les dossiers d'un
/// coup, et les éléments qui résistent, à toutes les largeurs et dans les deux thèmes. Avec <c>KYFREV_CAPTURES</c>, chaque
/// essai y écrit l'image qu'il a regardée.
/// </summary>
[TestClass]
public sealed class ReviewMeasuresTests
{
    private static readonly DateOnly Today = new(2026, 11, 28);

    [STATestMethod]
    [DataRow(1440, false, "mesures-1440-clair")]
    [DataRow(470, true, "mesures-470-sombre")]
    [DataRow(2560, false, "mesures-2560-clair")]
    [DataRow(800, true, "mesures-800-sombre")]
    public void The_measures_fit_every_width_in_both_themes(double width, bool dark, string picture)
    {
        using var ui = new UiThread();
        using var vaults = new TestVaults(AppMode.Development);
        var page = new StatisticsPageViewModel(vaults.App.Reminders);
        page.Show(StatisticsSample());
        page.ShowMeasures(Measures());
        page.Retention.IsFolder = true;
        page.Retention.Choice = page.Retention.Choices.Single(choice => choice.Value == "Anglais");
        var (window, frame) = Show(page, width, dark);
        try
        {
            var scroller = Named<ScrollViewer>(window, "Scroller");
            // Le cadre porte le fond du thème : capturé sans lui, le titre se lirait sur du transparent.
            frame.Capture(picture);
            Assert.IsLessThanOrEqualTo(scroller.ViewportWidth, scroller.ExtentWidth, "pas de défilement de côté");
            var compact = width < StatisticsPageViewModel.MeasuresCompactBelow;
            Assert.AreEqual(compact, page.Retention.IsCompact);
            Assert.AreEqual(compact ? Visibility.Visible : Visibility.Collapsed, Named<FrameworkElement>(window, "CompactHeader").Visibility);
            var allFolders = Named<DataTable>(window, "AllFoldersTable");
            Assert.IsGreaterThanOrEqualTo(compact ? 150 + (104 * 6) : 0, allFolders.ActualWidth, "à l'étroit, chaque étape garde sa place, et le tableau défile");
            Assert.AreEqual(width >= StatisticsPageViewModel.RetentionBesideMinimum ? 1 : 0, Grid.GetColumn(Named<FrameworkElement>(window, "AllFoldersCard")));
            var card = Named<FrameworkElement>(window, "RetentionCard");
            Assert.IsLessThanOrEqualTo(width >= StatisticsPageViewModel.RetentionBesideMinimum ? 900.5 : width, card.ActualWidth, $"carte de {card.ActualWidth}");
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>« Régler », un bouton discret écrit dans la couleur principale : il se lit en « Ardoise » au repos, sous la souris et enfoncé.</summary>
    [STATestMethod]
    public void The_quiet_buttons_of_the_statistics_read_in_slate()
    {
        using var ui = new UiThread();
        using var vaults = new TestVaults(AppMode.Development);
        var page = new StatisticsPageViewModel(vaults.App.Reminders);
        page.Show(StatisticsSample());
        page.ShowMeasures(Measures());
        var (window, frame) = Show(page, 1440, dark: true);
        try
        {
            window.Resources.MergedDictionaries[0] = new DesignResources(ThemeKind.Slate, reducedMotion: true).Dictionary;
            TestShell.Flush();
            var settings = Named<Button>(window, "ResistSettings");
            settings.BringIntoView();
            TestShell.Flush();
            double Measure(string state)
            {
                frame.Capture($"regler-ardoise-{state}");
                return ButtonStates.Contrast(settings, settings.Foreground);
            }

            var resting = Measure("repos");
            ButtonStates.Hover(settings);
            var hovered = Measure("survol");
            ButtonStates.Press(settings);
            var pressed = Measure("enfonce");
            Assert.IsTrue(Math.Min(resting, Math.Min(hovered, pressed)) >= ContrastRequirements.Text, $"au repos {resting:0.00}, sous la souris {hovered:0.00}, enfoncé {pressed:0.00}");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    [DataRow(1440, false, "decouper-1440-clair")]
    [DataRow(470, true, "decouper-470-sombre")]
    public void Splitting_a_sheet_asks_which_parts_become_sheets(double width, bool dark, string picture)
    {
        using var ui = new UiThread();
        using var vaults = new TestVaults(AppMode.Development);
        var page = new StatisticsPageViewModel(vaults.App.Reminders);
        page.Show(StatisticsSample());
        page.ShowMeasures(Measures());
        page.Resisting.PlanOf = _ => KyfRev.Application.Outcome.Of<IReadOnlyList<SheetSplitPart>>(
        [
            new(0, string.Empty, 40, false),
            new(1, "Les verbes réguliers", 320, false),
            new(2, "Les exceptions", 210, true),
            new(3, "Les emplois après « ojalá »", 580, false),
        ]);
        var (window, frame) = Show(page, width, dark);
        try
        {
            _ = page.Resisting.TakeCommand.ExecuteAsync(page.Resisting.Rows[0].FirstPath);
            UiThread.Until(() => page.Resisting.IsSplitting);
            TestShell.Flush();
            Assert.IsTrue(page.Resisting.IsSplitting);
            Assert.IsTrue(Named<KyfRev.DesignSystem.Controls.Dialog>(window, "SplitDialog").IsOpen);
            ((FrameworkElement)frame.Child).Capture(picture);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    [DataRow(1300, false, "reglages-1300-clair")]
    [DataRow(470, true, "reglages-470-sombre")]
    public void The_settings_of_resistance_and_of_the_daily_reminder_fit_their_sections(double width, bool dark, string picture)
    {
        using var ui = new UiThread();
        using var vaults = new TestVaults(AppMode.Development);
        Assert.IsNotNull(vaults.App.Vaults.Create(vaults.PathOf("Coffre")).Vault);
        var machine = new KyfRev.Presentation.Wpf.Shell.MachineSettings(new MemoryMachinePreferences { Stored = new MachinePreferences { DailyReminder = true, ResistDismissed = "a,b" } });
        var revisions = new SettingsPageViewModel(vaults.App.Settings, TimeProvider.System, machine);
        var startup = new ShortcutsSettingsViewModel(machine);
        var design = new DesignResources(dark ? ThemeKind.Dark : ThemeKind.Light, reducedMotion: true);
        var stack = new StackPanel();
        stack.Children.Add(new Border { Height = 900, Child = new SettingsPage { DataContext = revisions } });
        stack.Children.Add(new ShortcutsSettingsPage { DataContext = startup });
        var frame = new Border { Width = width, Padding = new Thickness(16), Child = stack };
        frame.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Background");
        var window = new Window { Content = new Canvas { Children = { frame } }, ShowActivated = false, Left = -10000, Top = -10000, Width = 800, Height = 600 };
        window.Resources.MergedDictionaries.Add(design.Dictionary);
        window.Show();
        try
        {
            UiThread.Until(() => revisions.IsReady);
            TestShell.Flush();
            Assert.IsTrue(Named<FrameworkElement>(window, "ResistanceCard").IsVisible);
            Assert.IsTrue(Named<FrameworkElement>(window, "RestoreDismissedButton").IsVisible);
            Assert.IsTrue(Named<FrameworkElement>(window, "DailyReminderNote").IsVisible);
            Assert.AreEqual("08:30", Named<TextBox>(window, "DailyReminderTime").Text);
            frame.Capture(picture);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_screen_reader_reads_the_retention_as_a_real_table()
    {
        using var ui = new UiThread();
        using var vaults = new TestVaults(AppMode.Development);
        var page = new StatisticsPageViewModel(vaults.App.Reminders);
        page.Show(StatisticsSample());
        page.ShowMeasures(Measures());
        page.Retention.IsFolder = true;
        page.Retention.Choice = page.Retention.Choices.Single(choice => choice.Value == "Anglais");
        var (window, _) = Show(page, 1440, dark: false);
        try
        {
            var table = UIElementAutomationPeer.CreatePeerForElement(Named<DataTable>(window, "RetentionTable"));
            Assert.AreEqual(AutomationControlType.Table, table.GetAutomationControlType());
            Assert.AreEqual("Ce qui reste à chaque étape, dossier Anglais, 12 semaines", table.GetName());
            var grid = (IGridProvider)table.GetPattern(PatternInterface.Grid);
            Assert.AreEqual(6, grid.RowCount, "J1, J3, J7, J14, J30 et les rappels");
            Assert.AreEqual(5, grid.ColumnCount);
            var tableProvider = (ITableProvider)table.GetPattern(PatternInterface.Table);
            Assert.AreEqual(RowOrColumnMajor.RowMajor, tableProvider.RowOrColumnMajor);
            // Hors d'un vrai client UI Automation, les cases ne s'emballent pas ; ce sont elles que l'on vérifie.
            _ = tableProvider.GetColumnHeaders();
            _ = tableProvider.GetRowHeaders();
            _ = grid.GetItem(3, 2);
            var tablePeer = (DataTable.DataTablePeer)table;
            Assert.AreEqual("Étape Validées « J'avais oublié » Révisions Répartition", string.Join(" ", tablePeer.ColumnHeaders().Select(cell => UIElementAutomationPeer.CreatePeerForElement(cell).GetName())));
            Assert.AreEqual("J1 J3 J7 J14 J30 Rappels", string.Join(" ", tablePeer.RowHeaders().Select(cell => UIElementAutomationPeer.CreatePeerForElement(cell).GetName())));
            Assert.IsNotNull(tablePeer.CellAt(3, 2));
            Assert.IsNull(grid.GetItem(42, 0));
            var cell = Cells(window, "RetentionTable").Single(found => found.Row == 3 && found.Column == 2 && found.Kind == DataCellKind.Data);
            var peer = UIElementAutomationPeer.CreatePeerForElement(cell);
            Assert.AreEqual("41 %", peer.GetName());
            Assert.AreEqual(AutomationControlType.DataItem, peer.GetAutomationControlType());
            Assert.IsNull(peer.GetChildren());
            var item = (ITableItemProvider)peer.GetPattern(PatternInterface.TableItem);
            _ = item.GetColumnHeaderItems();
            _ = item.GetRowHeaderItems();
            var cellPeer = (DataCell.DataCellPeer)peer;
            Assert.AreEqual(MeasuresText.ForgottenColumn, AutomationProperties.GetName(cellPeer.ColumnHeaderCells().Single()));
            Assert.AreEqual("J14", AutomationProperties.GetName(cellPeer.RowHeaderCells().Single()));
            var gridItem = (IGridItemProvider)peer.GetPattern(PatternInterface.GridItem);
            Assert.AreEqual(3, gridItem.Row);
            Assert.AreEqual(2, gridItem.Column);
            Assert.AreEqual(1, gridItem.RowSpan);
            Assert.AreEqual(1, gridItem.ColumnSpan);
            _ = gridItem.ContainingGrid;
            Assert.IsNotNull(cellPeer.Table());
            var header = UIElementAutomationPeer.CreatePeerForElement(Cells(window, "RetentionTable").First(found => found.Kind == DataCellKind.ColumnHeader));
            Assert.AreEqual(AutomationControlType.HeaderItem, header.GetAutomationControlType());
            Assert.IsEmpty(((DataCell.DataCellPeer)header).RowHeaderCells());
            Assert.AreEqual(nameof(DataCell), header.GetClassName());
            Assert.AreEqual(nameof(DataTable), table.GetClassName());
            Assert.IsNull(table.GetPattern(PatternInterface.Value));
            Assert.IsNull(header.GetPattern(PatternInterface.Value));
            Assert.IsFalse(new DataCell().Focusable, "le lecteur d'écran lit les cases ; le clavier n'y passe pas");
            Assert.AreEqual(string.Empty, UIElementAutomationPeer.CreatePeerForElement(new DataCell()).GetName());
            Assert.AreEqual("texte", UIElementAutomationPeer.CreatePeerForElement(new DataCell { Content = "texte" }).GetName());
            Assert.IsNull(((IGridItemProvider)UIElementAutomationPeer.CreatePeerForElement(new DataCell()).GetPattern(PatternInterface.GridItem)).ContainingGrid, "hors d'un tableau");
            var rows = UIElementAutomationPeer.CreatePeerForElement(Named<DataRows>(window, "RetentionLines"));
            Assert.IsFalse(rows.IsControlElement());
            Assert.IsFalse(rows.IsContentElement());
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Un historique : l'anglais, la biologie, le réseau et l'histoire, comme sur la planche.</summary>
    internal static ReviewMeasures Measures()
    {
        var items = ImmutableArray.CreateBuilder<MeasuredItem>();
        void Add(string id, string folder, string step, int validated, int forgotten, MeasuredKind kind = MeasuredKind.Sheet)
        {
            var marks = Enumerable.Range(0, validated).Select(day => new RecallMark(Today.AddDays(-(day % 60)), step, false))
                .Concat(Enumerable.Range(0, forgotten).Select(day => new RecallMark(Today.AddDays(-(day % 60)), step, true)));
            items.Add(new MeasuredItem(kind, $"{id}-{step}", id, id, folder, ["bac"], true, true, [.. marks]));
        }
        Add("anglais", "Anglais", "J1", 56, 8);
        Add("anglais", "Anglais", "J3", 47, 11);
        Add("anglais", "Anglais", "J7", 34, 13);
        Add("anglais", "Anglais", "J14", 19, 13);
        Add("anglais", "Anglais", "J30", 10, 4);
        items.Add(new MeasuredItem(MeasuredKind.Sheet, "anglais-rappels", "anglais", "anglais", "Anglais", [], true, true, [.. Enumerable.Range(0, 21).Select(day => new RecallMark(Today.AddDays(-day), null, day < 2))]));
        Add("bio", "Sciences/Biologie", "J1", 74, 6);
        Add("bio", "Sciences/Biologie", "J14", 32, 9);
        Add("reseau", "Réseau", "J3", 34, 10);
        Add("histoire", "Histoire", "J7", 25, 3);
        var history = new ReviewHistory(Today, ["J1", "J3", "J7", "J14", "J30"], items.ToImmutable());
        var subjunctive = new MeasuredItem(MeasuredKind.Sheet, "f_sub", "f_sub", "Le subjonctif présent", "Espagnol", [], true, true, []);
        var ospf = new MeasuredItem(MeasuredKind.Definition, "p_ospf", "f_net", "OSPF", "Réseau", [], true, true, []);
        var eigrp = ospf with { Id = "p_eigrp", Title = "EIGRP" };
        var chain = new MeasuredItem(MeasuredKind.Passage, "p_chain", "f_bio", "la chaîne respiratoire", "Biologie", [], true, false, []);
        ImmutableArray<ResistingItem> resisting =
        [
            new(subjunctive, 5, 9, new RecallMark(new DateOnly(2026, 11, 24), "J7", true), null, 0, new SheetShape(7, 1150, 0)),
            new(ospf, 4, 6, new RecallMark(new DateOnly(2026, 11, 26), "J3", true), eigrp, 3, null),
            new(chain, 4, 5, new RecallMark(Today.AddDays(-1), "J1", true), null, 0, null),
        ];
        return new ReviewMeasures(history, resisting);
    }

    internal static Statistics StatisticsSample() => new(
        Today, Today.AddDays(-364), [], null, 0, 0, 0, 0, 0, 0, 0, null, 0, 0, 0, 0, 0, null,
        [.. Enumerable.Range(0, 12).Select(n => new MonthStatistics(new DateOnly(2025, 12, 1).AddMonths(n).ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture), 0, 0))],
        []);

    /// <summary>La page dans un cadre de la largeur voulue, sur le fond du thème.</summary>
    internal static (Window Window, Border Frame) Show(StatisticsPageViewModel page, double width, bool dark)
    {
        var design = new DesignResources(dark ? ThemeKind.Dark : ThemeKind.Light, reducedMotion: true);
        var frame = new Border { Width = width, Height = width < 700 ? 2600 : 1400, Child = new StatisticsPage { DataContext = page } };
        frame.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Background");
        var window = new Window { Content = new Canvas { Children = { frame } }, ShowActivated = false, Left = -10000, Top = -10000, Width = 800, Height = 600 };
        window.Resources.MergedDictionaries.Add(design.Dictionary);
        window.Show();
        TestShell.Flush();
        return (window, frame);
    }

    internal static IEnumerable<DataCell> Cells(DependencyObject root, string table) => Named<DataTable>(root, table).Cells();

    internal static T Named<T>(DependencyObject root, string name)
        where T : FrameworkElement
    {
        var found = Find<T>(root, name);
        Assert.IsNotNull(found, name);
        return found;
    }

    private static T? Find<T>(DependencyObject root, string name)
        where T : FrameworkElement
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T element && element.Name == name)
            {
                return element;
            }
            if (Find<T>(child, name) is { } nested)
            {
                return nested;
            }
        }
        return null;
    }
}
