using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KyfRev.Application.Model;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Les raccourcis de la 0.x laissés en attente le 9 novembre : Ctrl+Maj+O pour le plan de la fiche, Ctrl+Maj+/ pour l'aide
/// (à la place de « ? », qui se tapait mal), Ctrl+Tab et Ctrl+Maj+Tab d'un onglet du ruban à l'autre ; et la pastille de « Santé du coffre » dans le menu.
/// </summary>
[TestClass]
public sealed class ShortcutsFrom0xTests
{
    [TestMethod]
    public void The_new_shortcuts_are_in_the_table_of_keys_and_the_outline_one_can_change()
    {
        var plan = ShortcutMap.Actions.Single(action => action.Id == "plan");
        Assert.AreEqual((Key.O, ModifierKeys.Control | ModifierKeys.Shift), (plan.Key, plan.Modifiers));
        Assert.AreEqual(ShellText.ShortcutOutline, plan.Label);
        Assert.AreEqual("Ctrl+Maj+O", ShortcutMap.Parse(null).DisplayOf("plan"));
        Assert.IsNull(ShortcutMap.Parse(null).Conflict("plan", Key.O, ModifierKeys.Control | ModifierKeys.Shift), "aucune autre action n'a Ctrl+Maj+O");
        Assert.AreEqual("Ctrl+Alt+P", ShortcutMap.Parse("plan=Ctrl+Alt+P").DisplayOf("plan"));

        // L'aide (sa touche, F1 au départ), suivie de Ctrl+Maj+/ ; le ruban ; le plan. La table des raccourcis est commune à tout le
        // processus et d'autres essais en changent les touches en même temps : on vérifie ce qui suit la touche, pas la touche.
        var shortcuts = new TestShell().Shell.Shortcuts;
        Assert.IsTrue(shortcuts.Any(shortcut => shortcut.Description == ShellText.ShortcutHelp && shortcut.Keys.EndsWith(", Ctrl+Maj+/", StringComparison.Ordinal)));
        Assert.IsTrue(shortcuts.Any(shortcut => shortcut.Description == ShellText.ShortcutOutline && shortcut.Keys.Length > 0));
        Assert.IsTrue(shortcuts.Any(shortcut => shortcut.Keys == "Ctrl+Tab, Ctrl+Maj+Tab" && shortcut.Description == ShellText.ShortcutRibbonTab));
        // Paramètres › Raccourcis : Ctrl+Maj+/ et Ctrl+Tab ne se changent pas, ils sont avec les raccourcis fixes.
        Assert.IsTrue(ShortcutsSettingsViewModel.Fixed.Any(shortcut => shortcut.Keys == ShortcutMap.HelpChord));
        Assert.IsFalse(ShortcutMap.IsUsable(Key.Oem2, ModifierKeys.Control | ModifierKeys.Shift), "Ctrl+Maj+/ ne se donne pas à une autre action");
        Assert.IsFalse(ShortcutMap.IsUsable(Key.Divide, ModifierKeys.Control | ModifierKeys.Shift));
        Assert.IsTrue(ShortcutMap.IsUsable(Key.Oem2, ModifierKeys.Control), "Ctrl+/ reste libre");
        Assert.IsTrue(ShortcutsSettingsViewModel.Fixed.Any(shortcut => shortcut.Keys == "Ctrl+Tab, Ctrl+Maj+Tab"));
        Assert.IsFalse(ShortcutMap.IsUsable(Key.Tab, ModifierKeys.Control), "Ctrl+Tab ne se donne pas à une autre action");
    }

    [STATestMethod]
    public void Ctrl_shift_slash_opens_the_help_even_in_a_field_and_a_question_mark_is_only_text()
    {
        var test = new TestShell();
        var window = new ShellWindow(test.Shell) { ShowActivated = false, Left = -10000, Top = -10000, WindowStartupLocation = WindowStartupLocation.Manual };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Show();
        try
        {
            TestShell.Flush();
            Type(window, "?");
            Assert.IsFalse(test.Shell.IsHelpOpen, "« ? » ne fait plus rien : c'est du texte");

            // La touche « : / » d'un clavier français (« / ? » en QWERTY), et le « / » du pavé numérique, avec Ctrl et Maj.
            foreach (var key in new[] { Key.Oem2, Key.Divide })
            {
                var binding = window.InputBindings.OfType<KeyBinding>().Single(binding => binding.Key == key && binding.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift));
                Assert.IsTrue(binding.Command.CanExecute(binding.CommandParameter));
                binding.Command.Execute(binding.CommandParameter);
                Assert.IsTrue(test.Shell.IsHelpOpen, $"Ctrl+Maj+{key} ouvre l'aide des raccourcis");
                test.Shell.IsHelpOpen = false;
                Assert.IsFalse(test.Shell.IsHelpOpen);
            }
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void Ctrl_tab_goes_from_one_tab_of_the_ribbon_to_the_next_and_back()
    {
        var test = new TestShell();
        var ribbon = new EditorRibbon();
        var window = new Window { Content = ribbon, Left = -10000, Top = -10000, Width = 1200, Height = 300, ShowActivated = false, ShowInTaskbar = false };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Show();
        try
        {
            TestShell.Flush();
            // Accueil et Insertion seulement : la mise en page, le tableau, l'image et le schéma n'existent pas ici.
            Assert.IsTrue(ribbon.OnShortcut(Key.Tab, ModifierKeys.Control, null));
            Assert.AreEqual(Visibility.Visible, ribbon.InsertPanel.Visibility);
            Assert.IsTrue(ribbon.OnShortcut(Key.Tab, ModifierKeys.Control, null), "après le dernier, le premier");
            Assert.AreEqual(Visibility.Visible, ribbon.HomePanel.Visibility);

            // Le curseur dans un tableau : son onglet entre dans le tour ; Maj remonte.
            ribbon.TableTab.Visibility = Visibility.Visible;
            TestShell.Flush();
            Assert.IsTrue(ribbon.OnShortcut(Key.Tab, ModifierKeys.Control | ModifierKeys.Shift, null));
            Assert.AreEqual(Visibility.Visible, ribbon.TablePanel.Visibility);
            Assert.IsTrue(ribbon.TableTab.IsChecked == true, "son onglet est choisi");
            Assert.IsTrue(ribbon.OnShortcut(Key.Tab, ModifierKeys.Control | ModifierKeys.Shift, null));
            Assert.AreEqual(Visibility.Visible, ribbon.InsertPanel.Visibility);

            // Tab seul, Ctrl+Alt+Tab, un dialogue ouvert : rien.
            Assert.IsFalse(ribbon.OnShortcut(Key.Tab, ModifierKeys.None, null));
            Assert.IsFalse(ribbon.OnShortcut(Key.Tab, ModifierKeys.Control | ModifierKeys.Alt, null));
            Assert.IsFalse(ribbon.OnShortcut(Key.Q, ModifierKeys.Control, null));
            var dialog = new Dialog();
            var inside = new Button();
            dialog.Content = inside;
            Assert.IsFalse(ribbon.OnShortcut(Key.Tab, ModifierKeys.Control, inside));
            Assert.AreEqual(Visibility.Visible, ribbon.InsertPanel.Visibility);

            // La touche passe par la fenêtre, où que soit le focus (Ctrl ne se simule pas ici : Tab seul reste à WPF).
            var tab = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, Key.Tab) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            window.RaiseEvent(tab);
            Assert.IsFalse(tab.Handled);

            // Un ruban caché (en lecture) ne prend pas la touche ; une fenêtre fermée ne le prévient plus.
            ribbon.Visibility = Visibility.Collapsed;
            Assert.IsFalse(ribbon.OnShortcut(Key.Tab, ModifierKeys.Control, null));
        }
        finally
        {
            window.Close();
        }
    }

    [TestMethod]
    public async Task Ctrl_shift_o_opens_and_closes_the_outline_of_the_sheet()
    {
        using var vault = new ReadingVault("# Mitose\n\n## Les causes\n\nUn texte.\n", passage: false);
        var page = vault.Page();
        await page.LoadCommand.ExecuteAsync(null);
        page.PageWidth = 2000;
        var shown = page.IsOutlineOn;

        page.ToggleOutlineCommand.Execute(null);
        Assert.AreEqual(!shown, page.IsOutlineOn);
        page.ToggleOutlineCommand.Execute(null);
        Assert.AreEqual(shown, page.IsOutlineOn);

        // Fenêtre étroite : le plan s'ouvre par-dessus le texte, comme d'un clic sur son bouton.
        page.PageWidth = 600;
        page.IsOutlineOn = false;
        page.ToggleOutlineCommand.Execute(null);
        Assert.IsTrue(page.ShowsOutlineOverlay);
    }

    [TestMethod]
    public async Task A_sheet_without_headings_has_no_outline_to_open()
    {
        using var vault = new ReadingVault("Un texte sans titre.\n", passage: false);
        var page = vault.Page();
        await page.LoadCommand.ExecuteAsync(null);

        page.ToggleOutlineCommand.Execute(null);

        Assert.IsFalse(page.IsOutlineOn);
    }

    [TestMethod]
    public void The_health_entry_of_the_menu_shows_how_many_problems_wait()
    {
        using var vaults = new TestVaults(AppMode.Development);
        var health = new HealthPageViewModel(vaults.App.Maintenance, vaults.App.Backups, vaults.App.Sheets, new FakeOpener(), () => "Le diagnostic", _ => { });
        var entry = CorePages.All(new Dictionary<string, object> { [CorePages.Health] = health }).Single(item => item.Id == CorePages.Health);
        Assert.AreSame(health.Badge, entry.Badge, "la pastille est celle de l'entrée « Santé du coffre »");
        Assert.IsFalse(entry.Badge!.IsShown, "rien tant que le compte n'est pas connu");

        health.Show(new HealthDetails([], [], [], [], [], [], [], [], [], [], [], 3), []);
        Assert.AreEqual("3", entry.Badge.Text);
        health.Count(0);
        Assert.IsFalse(entry.Badge.IsShown, "rien quand tout va bien");
        health.Count(2);
        health.Forget();
        Assert.IsFalse(entry.Badge.IsShown, "le compte d'un autre coffre n'y reste pas");
        Assert.IsNull(CorePages.All(new Dictionary<string, object>()).Single(item => item.Id == CorePages.Today).Badge, "les autres entrées n'en ont pas");
    }

    [TestMethod]
    public async Task Today_counts_the_problems_for_the_badge_once_the_disk_is_read()
    {
        var time = new FakeTime(new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.Zero));
        using var test = new TestVaults(AppMode.Development, time);
        var app = test.App;
        Assert.IsNotNull(app.Vaults.Create(test.PathOf("Coffre")).Vault);
        var mitosis = app.Sheets.Create("Biologie", "Mitose", null).Value;
        Assert.IsTrue(app.Editing.Save(mitosis, "Voir [la méiose](Méiose.md).\n", app.Sheets.Open(mitosis).Value.Fingerprint, 1).Succeeded);
        var counted = new List<int>();
        var page = new DashboardPageViewModel(app.Reminders, app.Sheets, new FakeOpener()) { HealthCounted = counted.Add };

        await page.RefreshCommand.ExecuteAsync(null);

        Assert.AreEqual(1, counted[^1], "le lien cassé, trouvé sur le disque");
        var before = counted.Count;
        page.Show(app.Reminders.DashboardFirst().Value);
        Assert.HasCount(before, counted, "le compte qui attend encore le disque ne compte pas");
    }

    private static void Type(Window window, string text)
    {
        var typed = new TextCompositionEventArgs(Keyboard.PrimaryDevice, new TextComposition(InputManager.Current, window, text)) { RoutedEvent = TextCompositionManager.TextInputEvent };
        window.RaiseEvent(typed);
    }
}
