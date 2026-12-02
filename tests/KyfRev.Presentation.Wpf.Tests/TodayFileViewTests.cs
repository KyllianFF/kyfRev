using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using KyfRev.Application.Model;
using KyfRev.Application.Text;
using KyfRev.Application.UseCases;
using KyfRev.DesignSystem;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Domain.Reviews;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Aujourd'hui sur le téléphone (rangée 35D), côté application : le réglage dans Paramètres › Révisions (refusé à un coffre
/// chiffré), la réécriture à l'ouverture et à 7 h, et la question des révisions cochées ailleurs, sur Aujourd'hui. Avec
/// <c>KYFREV_CAPTURES</c>, chaque essai de vue y écrit l'image qu'il a regardée.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class TodayFileViewTests
{
    private static readonly DateOnly Friday = new(2026, 11, 27);

    private static readonly DateOnly Saturday = new(2026, 11, 28);

    [TestMethod]
    public void The_words_say_how_many_revisions_and_which_day()
    {
        Assert.AreEqual("4 révisions faites ailleurs le 28/11 : les enregistrer ?", TodayFileText.QuestionOf(4, [Saturday]));
        Assert.AreEqual("1 révision faite ailleurs le 28/11 : l'enregistrer ?", TodayFileText.QuestionOf(1, [Saturday]));
        Assert.AreEqual("2 révisions faites ailleurs du 27/11 au 28/11 : les enregistrer ?", TodayFileText.QuestionOf(2, [Saturday, Friday]));
        Assert.AreEqual("Validées au 28/11. Décochez ce que vous n'avez fait que survoler. Le fichier est ensuite réécrit pour aujourd'hui.", TodayFileText.HelpOf([Saturday]));
        StringAssert.StartsWith(TodayFileText.HelpOf([Saturday, Friday]), "Validées au jour de leur fichier.", StringComparison.Ordinal);
        Assert.AreEqual("A · J1 · J'avais oublié", TodayFileText.LineOf(new TodayCheck(ItemKind.Sheet, "f", "A · J1", Saturday, ReviewRecall.Forgotten)));
        Assert.AreEqual("A · J1", TodayFileText.LineOf(new TodayCheck(ItemKind.Sheet, "f", "A · J1", Saturday, ReviewRecall.Remembered)));
        Assert.AreEqual("trunk : lien · J3", TodayFileText.LineOf(new TodayCheck(ItemKind.Passage, "a", "**trunk** : lien · J3", Saturday, ReviewRecall.Remembered)));
        Assert.AreEqual(("Ne rien enregistrer", "Enregistrer la révision", "Enregistrer les 4"), (TodayFileText.RecordOf(0), TodayFileText.RecordOf(1), TodayFileText.RecordOf(4)));
        Assert.AreEqual(("Rien n'est enregistré.", "1 révision enregistrée.", "4 révisions enregistrées."), (TodayFileText.DoneOf(0), TodayFileText.DoneOf(1), TodayFileText.DoneOf(4)));
        Assert.AreEqual("Fichier : Lycée\\Aujourd'hui.md · réécrit par kyfRev ; seules les cases cochées sont relues.", TodayFileText.FileOf("Lycée"));
        StringAssert.StartsWith(TodayFileText.FileOf(" "), "Fichier : Coffre\\", StringComparison.Ordinal);
        Assert.ThrowsExactly<ArgumentNullException>(() => TodayFileText.QuestionOf(1, null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => TodayFileText.HelpOf(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => TodayFileText.LineOf(null!));
    }

    [TestMethod]
    public async Task The_file_is_written_when_a_vault_opens_and_each_morning_at_seven()
    {
        var machine = new MachineSettings(new MemoryMachinePreferences());
        var time = new FakeTime(new DateTimeOffset(2026, 11, 28, 6, 30, 0, TimeSpan.Zero));
        var root = (string?)"C:\\Coffre";
        var writes = 0;
        TodayFileWrite? answer = TodayFileWrite.Written;
        var follower = new TodayFileFollower(machine, time, () => root, () =>
        {
            writes++;
            return answer;
        });

        Assert.IsNull(await follower.CheckAsync(), "coupé au départ : rien");
        machine.Update(preferences => preferences with { TodayFile = true });
        Assert.AreEqual(TodayFileWrite.Written, await follower.CheckAsync(), "le coffre ouvert : écrit");
        Assert.IsNull(await follower.CheckAsync(), "rien de neuf");
        time.Now = time.Now.AddMinutes(45);
        Assert.AreEqual(TodayFileWrite.Written, await follower.CheckAsync(), "7 h passées depuis la dernière écriture");
        time.Now = time.Now.AddHours(10);
        Assert.IsNull(await follower.CheckAsync(), "une fois le matin");
        time.Now = time.Now.AddHours(10);
        Assert.IsNull(await follower.CheckAsync(), "la nuit, avant 7 h");
        time.Now = time.Now.AddHours(4);
        Assert.AreEqual(TodayFileWrite.Written, await follower.CheckAsync(), "le lendemain, passé 7 h");
        root = "C:\\Autre";
        Assert.AreEqual(TodayFileWrite.Written, await follower.CheckAsync(), "un autre coffre");
        follower.Forget();
        answer = null;
        Assert.IsNull(await follower.CheckAsync(), "pas pu l'écrire : il le retentera");
        answer = TodayFileWrite.Waiting;
        Assert.AreEqual(TodayFileWrite.Waiting, await follower.CheckAsync());
        root = null;
        Assert.IsNull(await follower.CheckAsync(), "sans coffre, rien");
        Assert.AreEqual(6, writes);
        Assert.ThrowsExactly<ArgumentNullException>(() => new TodayFileFollower(null!, time, () => root, () => answer));
        Assert.ThrowsExactly<ArgumentNullException>(() => new TodayFileFollower(machine, null!, () => root, () => answer));
        Assert.ThrowsExactly<ArgumentNullException>(() => new TodayFileFollower(machine, time, null!, () => answer));
        Assert.ThrowsExactly<ArgumentNullException>(() => new TodayFileFollower(machine, time, () => root, null!));
    }

    [TestMethod]
    public void The_setting_is_kept_on_this_computer_and_refused_to_an_encrypted_vault()
    {
        var machine = new MachineSettings(new MemoryMachinePreferences());
        var encrypted = false;
        var settings = new TodayFileSettingsViewModel(machine, () => encrypted, () => "C:\\Mes révisions\\Lycée\\");
        Assert.IsFalse(settings.IsOn, "coupé au départ");
        Assert.IsTrue(settings.ReadsChecks);
        Assert.IsTrue(settings.CanChoose);
        StringAssert.StartsWith(settings.FileLine, "Fichier : Lycée\\Aujourd'hui.md", StringComparison.Ordinal);
        settings.IsOn = true;
        settings.ReadsChecks = false;
        Assert.IsTrue(machine.Current.TodayFile);
        Assert.IsFalse(machine.Current.TodayFileReadsChecks);
        Assert.IsTrue(settings.IsWritten);

        encrypted = true;
        settings.Refresh();
        Assert.IsTrue(settings.IsEncrypted);
        Assert.IsFalse(settings.CanChoose);
        Assert.IsFalse(settings.IsWritten, "chiffré : il ne s'écrit pas, même demandé");
        machine.Update(preferences => preferences with { TodayFile = false, TodayFileReadsChecks = true });
        Assert.IsFalse(settings.IsOn, "suit un changement venu d'ailleurs");
        Assert.IsTrue(settings.ReadsChecks);
        Assert.ThrowsExactly<ArgumentNullException>(() => new TodayFileSettingsViewModel(null!, () => false, () => null));
        Assert.ThrowsExactly<ArgumentNullException>(() => new TodayFileSettingsViewModel(machine, null!, () => null));
        Assert.ThrowsExactly<ArgumentNullException>(() => new TodayFileSettingsViewModel(machine, () => false, null!));
    }

    [TestMethod]
    public async Task The_question_records_what_stays_checked_on_the_day_of_the_file()
    {
        using var scene = new PhoneScene();
        var prompt = new TodayFilePromptViewModel(scene.App.TodayFile, scene.Machine);

        await prompt.LookAsync();
        Assert.IsFalse(prompt.IsShown, "le réglage coupé : rien n'est relu");
        scene.Machine.Update(preferences => preferences with { TodayFile = true });
        await prompt.LookAsync();
        Assert.IsTrue(prompt.IsShown);
        Assert.AreEqual("3 révisions faites ailleurs le 28/11 : les enregistrer ?", prompt.Question);
        Assert.AreEqual("Enregistrer les 3", prompt.RecordLabel);
        Assert.IsTrue(prompt.Rows.Any(row => row.Text.EndsWith("J'avais oublié", StringComparison.Ordinal)));

        // Une décochée : elle ne s'enregistre pas, et ne revient pas.
        var skipped = prompt.Rows[0];
        skipped.IsChosen = false;
        Assert.AreEqual("Enregistrer les 2", prompt.RecordLabel);
        var recorded = 0;
        prompt.Recorded += (_, _) => recorded++;
        await prompt.RecordCommand.ExecuteAsync(null);
        Assert.AreEqual(1, recorded);
        Assert.IsFalse(prompt.IsShown);
        Assert.AreEqual("2 révisions enregistrées.", prompt.Message);
        Assert.AreEqual(Saturday, scene.Machine.Current.TodayFileAnswered);
        StringAssert.Contains(await File.ReadAllTextAsync(scene.File), "<!-- kyfrev aujourdhui 2026-11-29 -->", StringComparison.Ordinal, "réécrit pour aujourd'hui");
        await prompt.LookAsync();
        Assert.IsFalse(prompt.IsShown, "déjà répondu");
        Assert.AreEqual("2 révisions enregistrées.", prompt.Message, "le message reste tant qu'aucune question ne vient");
        await prompt.RecordCommand.ExecuteAsync(null);
        Assert.AreEqual(1, recorded, "rien à enregistrer sans question");
    }

    [TestMethod]
    public async Task Later_asks_again_at_the_next_opening_and_nothing_is_recorded()
    {
        using var scene = new PhoneScene();
        scene.Machine.Update(preferences => preferences with { TodayFile = true });
        var prompt = new TodayFilePromptViewModel(scene.App.TodayFile, scene.Machine);
        await prompt.LookAsync();
        Assert.IsTrue(prompt.IsShown);
        prompt.LaterCommand.Execute(null);
        Assert.IsFalse(prompt.IsShown);
        await prompt.LookAsync();
        Assert.IsFalse(prompt.IsShown, "pas de nouveau dans cette ouverture");
        Assert.HasCount(3, scene.App.TodayFile.Pending(null).Value, "rien d'enregistré");
        var next = new TodayFilePromptViewModel(scene.App.TodayFile, scene.Machine);
        await next.LookAsync();
        Assert.IsTrue(next.IsShown, "l'ouverture suivante la repose");
        scene.Machine.Update(preferences => preferences with { TodayFileReadsChecks = false });
        await next.LookAsync();
        Assert.IsFalse(next.IsShown, "les cases ne se relisent plus");
        Assert.ThrowsExactly<ArgumentNullException>(() => new TodayFilePromptViewModel(null!, scene.Machine));
        Assert.ThrowsExactly<ArgumentNullException>(() => new TodayFilePromptViewModel(scene.App.TodayFile, null!));
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light, 1280)]
    [DataRow(ThemeKind.Dark, 470)]
    [DataRow(ThemeKind.HighContrast, 1280)]
    public void Today_asks_about_the_revisions_done_elsewhere(ThemeKind theme, int width)
    {
        using var ui = new UiThread();
        using var scene = new PhoneScene();
        scene.Machine.Update(preferences => preferences with { TodayFile = true });
        var dashboard = new DashboardPageViewModel(scene.App.Reminders, scene.App.Sheets, new FakeOpener())
        {
            TodayFile = new TodayFilePromptViewModel(scene.App.TodayFile, scene.Machine),
        };
        var test = new TestShell(theme == ThemeKind.Dark);
        test.Design.Theme = theme;
        var view = new DashboardPage { DataContext = dashboard, Width = width, Height = 900 };
        view.SetResourceReference(Control.BackgroundProperty, "Kyf.Brush.Background");
        var window = new Window { Content = new Canvas { Children = { view } }, Left = -10000, Top = -10000, Width = width, Height = 900, ShowActivated = false, ShowInTaskbar = false };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Show();
        try
        {
            var run = dashboard.RefreshCommand.ExecuteAsync(null);
            UiThread.Until(() => run.IsCompleted, TimeSpan.FromSeconds(30));
            Assert.IsFalse(run.IsFaulted, run.Exception?.ToString());
            UiThread.Until(() => dashboard.TodayFile.IsShown || dashboard.Error is not null || (dashboard.Dashboard is not null && !dashboard.IsLoading && dashboard.RefreshCommand is { IsRunning: false }), TimeSpan.FromSeconds(20));
            Assert.IsNull(dashboard.Error);
            Assert.IsTrue(dashboard.TodayFile.IsShown, $"{dashboard.Dashboard?.Overdue.Length} en retard");
            Settle(window);
            var prompt = Named<Border>(window, "TodayFilePrompt");
            Assert.IsTrue(prompt.IsVisible);
            Assert.AreEqual("3 révisions faites ailleurs le 28/11 : les enregistrer ?", AutomationProperties.GetName(prompt));
            Assert.IsLessThanOrEqualTo(width + 0.5, prompt.TranslatePoint(new Point(prompt.ActualWidth, 0), view).X, "la question tient dans la largeur");
            Assert.HasCount(3, Descendants(prompt).OfType<CheckBox>().ToList());
            view.Capture(FormattableString.Invariant($"35d-question-{Name(theme)}-{width}"));

            // « Enregistrer les 3 » : la question part, le message reste, la vue se relit.
            var record = Named<Button>(window, "TodayFileRecord");
            Assert.AreEqual("Enregistrer les 3", record.Content);
            record.Command.Execute(record.CommandParameter);
            UiThread.Until(() => dashboard.TodayFile.HasMessage, TimeSpan.FromSeconds(20));
            Settle(window);
            Assert.IsFalse(prompt.IsVisible);
            Assert.IsTrue(Named<FrameworkElement>(window, "TodayFileMessage").IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light, 1280, false)]
    [DataRow(ThemeKind.Dark, 470, false)]
    [DataRow(ThemeKind.HighContrast, 1280, false)]
    [DataRow(ThemeKind.Light, 1280, true)]
    [DataRow(ThemeKind.Dark, 470, true)]
    public void The_setting_reads_in_the_revisions_and_an_encrypted_vault_says_why_not(ThemeKind theme, int width, bool encrypted)
    {
        using var ui = new UiThread();
        using var vaults = new TestVaults(AppMode.Development);
        Assert.IsNotNull(vaults.App.Vaults.Create(vaults.PathOf("Coffre")).Vault);
        var machine = new MachineSettings(new MemoryMachinePreferences { Stored = new MachinePreferences { TodayFile = !encrypted } });
        var revisions = new SettingsPageViewModel(vaults.App.Settings, TimeProvider.System, machine)
        {
            TodayFile = new TodayFileSettingsViewModel(machine, () => encrypted, () => vaults.PathOf("Coffre")),
        };
        var design = new DesignResources(theme, reducedMotion: true);
        var frame = new Border { Width = width, Padding = new Thickness(16), Child = new Border { Height = width < 700 ? 3200 : 1900, Child = new SettingsPage { DataContext = revisions } } };
        frame.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Background");
        var window = new Window { Content = new Canvas { Children = { frame } }, ShowActivated = false, Left = -10000, Top = -10000, Width = 800, Height = 600 };
        window.Resources.MergedDictionaries.Add(design.Dictionary);
        window.Show();
        try
        {
            UiThread.Until(() => revisions.IsReady);
            Settle(window);
            var card = Named<FrameworkElement>(window, "TodayFileCard");
            Assert.IsTrue(card.IsVisible);
            Assert.IsLessThanOrEqualTo(frame.ActualWidth - 16 + 0.5, card.TranslatePoint(new Point(card.ActualWidth, 0), frame).X, "la carte tient dans la largeur");
            var box = Named<CheckBox>(window, "TodayFileBox");
            Assert.AreEqual(TodayFileText.Write, AutomationProperties.GetName(box));
            Assert.AreEqual(!encrypted, box.IsEnabled);
            Assert.AreEqual(encrypted, Named<FrameworkElement>(window, "TodayFileEncrypted").IsVisible);
            Assert.AreEqual(!encrypted, Named<CheckBox>(window, "TodayFileChecksBox").IsEnabled);
            frame.Capture(FormattableString.Invariant($"35d-reglage-{(encrypted ? "chiffre-" : string.Empty)}{Name(theme)}-{width}"));
        }
        finally
        {
            window.Close();
        }
    }

    private static string Name(ThemeKind theme) => theme switch
    {
        ThemeKind.Dark => "sombre",
        ThemeKind.HighContrast => "contraste",
        _ => "clair",
    };

    private static void Settle(Window window)
    {
        for (var pass = 0; pass < 6; pass++)
        {
            TestShell.Flush();
            window.UpdateLayout();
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
        var count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var below in Descendants(child))
            {
                yield return below;
            }
        }
    }

    /// <summary>
    /// Un coffre des planches 35 : trois fiches et une définition créées le jeudi, le fichier écrit le samedi matin, puis coché
    /// sur le téléphone (deux fiches, la définition, et une case barrée) ; on rouvre kyfRev le dimanche.
    /// </summary>
    private sealed class PhoneScene : IDisposable
    {
        private readonly FakeTime _time = new(new DateTimeOffset(2026, 11, 26, 9, 0, 0, TimeSpan.Zero));
        private readonly TestVaults _vaults;

        public PhoneScene()
        {
            _vaults = new TestVaults(AppMode.Development, _time);
            Assert.IsNotNull(App.Vaults.Create(_vaults.PathOf("Coffre")).Vault);
            var vlan = App.Sheets.Create("Réseau", "Fiche 12 — VLAN et trunks", null).Value;
            App.Sheets.Create("Réseau", "Fiche 07 — Plan d'adressage", null).Value.ToString();
            App.Sheets.Create("Réseau", "TP 3 — Câbler l'étage 2", null).Value.ToString();
            App.Annotations.CreateDefinition(vlan, new Anchor("trunk", string.Empty, string.Empty, 0, 5, [], 1, "sha256:aa"), new Definition("trunk", "lien qui porte plusieurs VLAN")).Value.ToString();
            // Le samedi matin, les J1 du jeudi sont en retard : le fichier les dit.
            _time.Now = new DateTimeOffset(2026, 11, 28, 7, 2, 0, TimeSpan.Zero);
            Assert.AreEqual(TodayFileWrite.Written, App.TodayFile.Write(null, keepsChecks: true).Value);
            var text = System.IO.File.ReadAllText(File);
            var phone = text
                .Replace("- [ ] Fiche 12", "- [x] Fiche 12", StringComparison.Ordinal)
                .Replace("- [ ] Fiche 07", "- [-] Fiche 07", StringComparison.Ordinal)
                .Replace("- [ ] **trunk**", "- [x] **trunk**", StringComparison.Ordinal);
            System.IO.File.WriteAllText(File, phone);
            _time.Now = new DateTimeOffset(2026, 11, 29, 9, 0, 0, TimeSpan.Zero);
        }

        public KyfRevApplication App => _vaults.App;

        public MachineSettings Machine { get; } = new(new MemoryMachinePreferences());

        public string File => Path.Combine(_vaults.PathOf("Coffre"), TodayFile.FileName);

        public void Dispose() => _vaults.Dispose();
    }
}
