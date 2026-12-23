using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using KyfRev.Application.Model;
using KyfRev.Application.UseCases;
using KyfRev.DesignSystem.Controls;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Infrastructure.Windows;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;
using Microsoft.Extensions.DependencyInjection;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 60, lot 3 : ce que kyfRev dit d'un texte gardé à part, au retour. L'avis à l'ouverture du coffre, la ligne d'Aujourd'hui,
/// la fiche ouverte sur le conflit, à toutes les tailles et dans les trois thèmes. Avec <c>KYFREV_CAPTURES</c> (un dossier), chaque
/// essai y écrit l'image qu'il a regardée. Les fiches sont inventées.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class KeptLineTests
{
    private const string Longest = "Mitose et méiose : les étapes de la division, leurs durées et ce qui les distingue dans la cellule";

    private static string Name(string title) => ClosingText.Isolated(title);

    private static KeptText Kept(string title, bool changed = true) =>
        new("f_" + title, title, "Ma suite.\n", "sha256:aa", new DateTimeOffset(2026, 12, 17, 17, 42, 0, TimeSpan.Zero), changed);

    [TestMethod]
    public void The_line_names_one_sheet_and_counts_the_others()
    {
        Assert.IsNull(KeptLines.LineOf([]));
        Assert.AreEqual($"« {Name("Mitose")} » a un texte en attente, et la fiche a changé depuis.", KeptLines.LineOf([Kept("Mitose")]));
        Assert.AreEqual($"« {Name("Mitose")} » a un texte en attente.", KeptLines.LineOf([Kept("Mitose", changed: false)]));
        Assert.AreEqual($"« {Name("Mitose")} » et une autre fiche ont un texte en attente.", KeptLines.LineOf([Kept("Mitose"), Kept("Cellule")]));
        Assert.AreEqual($"« {Name("Cellule")} » et 2 autres fiches ont un texte en attente.", KeptLines.LineOf([Kept("Mitose", changed: false), Kept("Cellule"), Kept("Vent")]), "d'abord celle où il faut choisir");
    }

    [TestMethod]
    public void The_notice_tells_what_is_saved_then_what_asks_for_a_choice()
    {
        Assert.IsNull(KeptLines.NoticeOf(new KeptReturn([], [])));
        Assert.IsNull(KeptLines.NoticeOf(new KeptReturn([], [Kept("Mitose", changed: false)])), "encore tenue : rien à demander");
        Assert.AreEqual($"Le texte de « {Name("Mitose")} », resté en attente à la fermeture, est maintenant enregistré.", KeptLines.NoticeOf(new KeptReturn(["Mitose"], [])));
        Assert.AreEqual($"Le texte de « {Name("Mitose")} » et d'une autre fiche, resté en attente à la fermeture, est maintenant enregistré.", KeptLines.NoticeOf(new KeptReturn(["Mitose", "Cellule"], [])));
        Assert.AreEqual($"Le texte de « {Name("Mitose")} » et de 2 autres fiches, resté en attente à la fermeture, est maintenant enregistré.", KeptLines.NoticeOf(new KeptReturn(["Mitose", "Cellule", "Vent"], [])));
        Assert.AreEqual(
            $"Le texte de « {Name("Mitose")} », resté en attente à la fermeture, est maintenant enregistré. « {Name("Cellule")} » a un texte en attente, et la fiche a changé depuis.",
            KeptLines.NoticeOf(new KeptReturn(["Mitose"], [Kept("Cellule")])));
    }

    /// <summary>Aujourd'hui relit les textes gardés à chaque visite ; son lien ouvre la fiche en écriture ; verrouillé, il oublie.</summary>
    [TestMethod]
    public async Task Today_reads_the_kept_texts_and_its_link_opens_the_writing()
    {
        using var test = new TestVaults(AppMode.Development, new FakeTime(new DateTimeOffset(2026, 12, 17, 18, 0, 0, TimeSpan.Zero)));
        var app = test.App;
        Assert.IsNotNull(app.Vaults.Create(test.PathOf("Coffre")).Vault);
        var sheet = app.Sheets.Create("Biologie", "Mitose", null).Value;
        var opener = new FakeOpener();
        var page = new DashboardPageViewModel(app.Reminders, app.Sheets, opener) { KeptToChoose = () => app.Editing.KeptToChoose().Value };
        page.OpenKeptCommand.Execute(null);
        Assert.IsEmpty(opener.Opened);
        await page.RefreshCommand.ExecuteAsync(null);
        Assert.IsFalse(page.HasKeptWarning);

        Assert.IsTrue(app.Editing.KeepApart(sheet, "Ma suite.\n", "sha256:aa").Succeeded);
        await page.RefreshCommand.ExecuteAsync(null);

        Assert.AreEqual($"« {Name("Mitose")} » a un texte en attente, et la fiche a changé depuis.", page.KeptWarning);
        Assert.IsTrue(page.ShowsKeptLine);
        Assert.IsFalse(page.HasManyWarnings, "seule : pas de compte à déplier");
        page.OpenKeptCommand.Execute(null);
        Assert.AreEqual(("écrire", sheet), opener.Opened.Single());

        page.Forget();
        Assert.IsFalse(page.HasKeptWarning, "le titre d'une fiche ne reste pas sous le verrou");
        page.OpenKeptCommand.Execute(null);
        Assert.HasCount(1, opener.Opened);
    }

    public enum Waiting
    {
        One,
        Several,
        Held,
        Wordy,
    }

    /// <summary>La ligne dans sa fenêtre : seule, ou avec celle de la santé du coffre, repliées puis dépliées.</summary>
    [STATestMethod]
    [DynamicData(nameof(Lines))]
    public void The_line_reads_at_every_size_and_in_every_theme(ThemeKind theme, int width, Waiting waiting, bool health)
    {
        var test = Themed(theme);
        using var vaults = new TestVaults(AppMode.Development);
        Assert.IsNotNull(vaults.App.Vaults.Create(vaults.PathOf("Coffre")).Vault);
        var sheet = vaults.App.Sheets.Create("Biologie", "La cellule", null).Value;
        if (health)
        {
            Assert.IsTrue(vaults.App.Editing.Save(sheet, "Voir [la méiose](Méiose.md).\n", vaults.App.Sheets.Open(sheet).Value.Fingerprint, 1).Succeeded);
        }
        IReadOnlyList<KeptText> kept = waiting switch
        {
            Waiting.One => [Kept("Mitose")],
            Waiting.Several => [Kept("Mitose"), Kept("La cellule"), Kept("Le vent")],
            Waiting.Held => [Kept("Mitose", changed: false)],
            _ => [Kept(Longest)],
        };
        var page = new DashboardPageViewModel(vaults.App.Reminders, vaults.App.Sheets, new FakeOpener()) { KeptToChoose = () => kept };
        using var ui = new UiThread();
        var shell = new ShellViewModel(CorePages.All(new Dictionary<string, object> { [CorePages.Today] = page }), test.Appearance, test.Gallery);
        var window = Show(test, shell, width);
        try
        {
            page.RefreshCommand.Execute(null);
            UiThread.Until(() => !page.RefreshCommand.IsRunning && page.HasKeptWarning && page.HasHealthWarning == health, TimeSpan.FromSeconds(20));
            TestShell.Flush();
            var line = Named<Grid>(window, "KeptWarning");
            if (health)
            {
                Assert.AreEqual("2 points d'attention", page.WarningsTitle);
                Assert.IsFalse(line.IsVisible);
                Capture(window, $"aujourdhui-{waiting}-sante-replie-{width}-{theme}");
                page.ToggleWarningsCommand.Execute(null);
                TestShell.Flush();
            }
            Capture(window, $"aujourdhui-{waiting}{(health ? "-sante" : string.Empty)}-{width}-{theme}");

            Assert.IsTrue(line.IsVisible);
            var view = Descendants(window).OfType<DashboardPage>().Single();
            var text = Named<TextBlock>(window, "KeptWarningText");
            var link = Named<Button>(window, "KeptLink");
            Assert.AreEqual(page.KeptWarning, text.Text);
            Assert.AreSame(view.FindResource("Kyf.Brush.Warning"), text.Foreground);
            Assert.AreEqual(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(text));
            Assert.AreEqual(DashboardText.OpenSheet, AutomationProperties.GetName(link));
            Assert.IsGreaterThanOrEqualTo(44d, link.ActualHeight, "une cible de 44 pixels");
            Assert.IsLessThanOrEqualTo(view.ActualWidth + 0.5, text.TranslatePoint(new Point(text.ActualWidth, 0), view).X, "la phrase se replie");
            Assert.IsLessThanOrEqualTo(view.ActualWidth + 0.5, link.TranslatePoint(new Point(link.ActualWidth, 0), view).X, "le lien tient dans la vue");
            Assert.IsGreaterThanOrEqualTo(ContrastRequirements.Text, ButtonStates.Contrast(link, link.Foreground));
            if (health)
            {
                Assert.IsLessThan(Named<Grid>(window, "HealthWarning").TranslatePoint(default, view).Y, line.TranslatePoint(default, view).Y, "avant la santé du coffre");
            }
        }
        finally
        {
            window.Close();
        }
    }

    private static IEnumerable<object[]> Lines()
    {
        foreach (var theme in new[] { ThemeKind.Light, ThemeKind.Slate, ThemeKind.HighContrast })
        {
            foreach (var width in new[] { 470, 1280, 3440 })
            {
                yield return [theme, width, Waiting.One, false];
                yield return [theme, width, Waiting.One, true];
                yield return [theme, width, Waiting.Several, false];
                yield return [theme, width, Waiting.Held, false];
                yield return [theme, width, Waiting.Wordy, false];
            }
        }
    }

    /// <summary>L'avis de l'ouverture tient dans la fenêtre, le plus long compris.</summary>
    [STATestMethod]
    [DataRow(ThemeKind.Light, 470)]
    [DataRow(ThemeKind.Light, 1280)]
    [DataRow(ThemeKind.Light, 3440)]
    [DataRow(ThemeKind.Slate, 470)]
    [DataRow(ThemeKind.Slate, 1280)]
    [DataRow(ThemeKind.Slate, 3440)]
    [DataRow(ThemeKind.HighContrast, 470)]
    [DataRow(ThemeKind.HighContrast, 1280)]
    [DataRow(ThemeKind.HighContrast, 3440)]
    public void The_notice_fits_in_the_window(ThemeKind theme, int width)
    {
        using var ui = new UiThread();
        var test = Themed(theme);
        var window = Show(test, test.Shell, width);
        try
        {
            var longest = new KeptReturn([Longest], [Kept("Le vent")]);
            foreach (var (name, back) in new[] { ("une", new KeptReturn(["Mitose"], [])), ("plusieurs", new KeptReturn(["Mitose", "La cellule", "Le vent"], [])), ("choix", new KeptReturn([], [Kept("Mitose")])), ("longue", longest), ("mise-en-page", longest) })
            {
                // Suivi, au dernier tour, de ce que l'ouverture dit une fois de la mise en page.
                test.Shell.TellOfVault(name == "mise-en-page" ? $"{KeptLines.NoticeOf(back)} {NewSettingsText.LayoutsMoved(2, common: true)}" : KeptLines.NoticeOf(back)!);
                TestShell.Flush();
                var pill = (FrameworkElement)window.NoticeMessage.Template.FindName(Notification.ToastPillPart, window.NoticeMessage);
                UiThread.Until(() => pill.IsVisible && pill.ActualWidth > 0);
                TestShell.Flush();
                Assert.IsLessThanOrEqualTo(((FrameworkElement)window.Content).ActualWidth, pill.ActualWidth, name);
                Assert.IsLessThanOrEqualTo(((FrameworkElement)window.Content).ActualHeight, pill.ActualHeight, name);
                ((FrameworkElement)VisualTreeHelper.GetParent(pill)).Capture($"retour-{name}-{width}-{theme}");
                var said = Descendants(pill).OfType<TextBlock>().Single(text => text.Text == test.Shell.Notice);
                Assert.AreEqual(TextWrapping.Wrap, said.TextWrapping, "tout se lit");
            }
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>La fiche s'ouvre sur ses deux versions, et la phrase dit de quand date le texte.</summary>
    [STATestMethod]
    [DataRow(ThemeKind.Light, 470)]
    [DataRow(ThemeKind.Light, 1280)]
    [DataRow(ThemeKind.Light, 3440)]
    [DataRow(ThemeKind.Slate, 470)]
    [DataRow(ThemeKind.Slate, 1280)]
    [DataRow(ThemeKind.Slate, 3440)]
    [DataRow(ThemeKind.HighContrast, 470)]
    [DataRow(ThemeKind.HighContrast, 1280)]
    [DataRow(ThemeKind.HighContrast, 3440)]
    public void The_sheet_opens_on_its_two_versions(ThemeKind theme, int width)
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault("# Mitose\n\nUn texte venu d'ailleurs, avec un mot.\n", passage: false);
        vault.Time.Now = new DateTimeOffset(2026, 12, 17, 17, 42, 0, TimeSpan.Zero);
        Assert.IsTrue(vault.App.Editing.KeepApart(vault.SheetId, "# Mitose\n\nMon texte, avec un mot.\n\nMa suite.\n", "sha256:aa").Succeeded);
        var page = vault.Page();
        var test = Themed(theme);
        var window = Show(test, test.Shell, width);
        try
        {
            test.Shell.Navigate(new NavigationItem("fiche", "Mitose", Icons.Document, int.MaxValue, page));
            page.LoadCommand.Execute(null);
            UiThread.Until(() => !page.IsLoading && !page.LoadCommand.IsRunning && page.Reading is not null);
            page.ToggleWritingCommand.Execute(null);
            UiThread.Until(() => page.Editor is not null);
            TestShell.Flush();
            Capture(window, $"conflit-{width}-{theme}");

            Assert.IsTrue(page.Editor!.HasConflict);
            var view = Descendants(window).OfType<SheetPage>().Single();
            var message = Named<Notification>(window, "ConflictMessage");
            Assert.IsTrue(message.IsVisible);
            Assert.AreEqual(page.Editor.ConflictMessage, message.Message);
            StringAssert.Contains(message.Message, "Votre texte du 17 décembre à ", StringComparison.Ordinal);
            Assert.IsLessThanOrEqualTo(view.ActualWidth + 0.5, message.TranslatePoint(new Point(message.ActualWidth, 0), view).X);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// L'application assemblée, à l'ouverture d'un coffre : le texte gardé est rendu avant que la mise en page de ce poste n'écrive dans
    /// la même fiche (elle passerait pour changée), l'avis le dit, et il s'en va avec le coffre.
    /// </summary>
    [STATestMethod]
    public void Opening_the_vault_gives_the_text_back_before_anything_else_writes_in_the_sheets()
    {
        using var ui = new UiThread();
        var folder = Directory.CreateTempSubdirectory("kyfrev-retour").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "portable.json"), """{ "coffre": "Coffre" }""");
            using var services = KyfRev.App.Composition.Build(locations: VaultLocations.From(folder, new ProfileFolders(folder, folder, folder)));
            var shell = services.GetRequiredService<ShellViewModel>();
            var app = services.GetRequiredService<KyfRevApplication>();
            Assert.IsNotNull(app.Vaults.Create(Path.Combine(folder, "Coffre")).Vault);
            var sheet = app.Sheets.Create("Biologie", "Mitose", null).Value;
            var machine = services.GetRequiredService<MachineSettings>();
            machine.Update(preferences => preferences with { SheetPages = SheetPageLayouts.None.With(sheet, new PageLayout(PageFormat.A5)) });
            Assert.IsTrue(app.Editing.KeepApart(sheet, "Ma suite.\n", app.Sheets.Open(sheet).Value.Fingerprint).Succeeded);

            shell.ShowWorkspace();

            Assert.AreEqual(
                $"Le texte de « {Name("Mitose")} », resté en attente à la fermeture, est maintenant enregistré. {NewSettingsText.LayoutsMoved(1, common: false)}",
                shell.Notice,
                "la mise en page ne se dit qu'une fois par poste : dans le même avis");
            var body = app.Sheets.Open(sheet).Value.Body;
            StringAssert.Contains(body, "Ma suite.\n", StringComparison.Ordinal);
            Assert.IsNotNull(SheetPageLine.Read(body), "la mise en page de ce poste est venue ensuite");
            Assert.IsEmpty(app.Editing.KeptToChoose().Value);

            // Une fiche changée depuis : Aujourd'hui, branchée par la composition, le dit.
            Assert.IsTrue(app.Editing.KeepApart(sheet, "Autre suite.\n", "sha256:aa").Succeeded);
            var today = services.GetRequiredService<DashboardPageViewModel>();
            var read = today.RefreshCommand.ExecuteAsync(null);
            UiThread.Until(() => read.IsCompleted, TimeSpan.FromSeconds(20));
            Assert.IsTrue(today.HasKeptWarning);

            app.Vaults.Close();
            KyfRev.App.Composition.VaultChanged(services);
            Assert.IsNull(shell.Notice, "il nommait une fiche de l'ancien coffre");
            Assert.IsFalse(today.HasKeptWarning);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>L'avis venu entre-temps d'ailleurs n'est pas emporté avec le coffre.</summary>
    [STATestMethod]
    public void Only_the_notice_that_names_a_sheet_leaves_with_the_vault()
    {
        var shell = new TestShell().Shell;
        shell.TellOfVault("Le texte de « Mitose ».");
        shell.Notice = "Un autre avis.";
        shell.ForgetVaultNotice();
        Assert.AreEqual("Un autre avis.", shell.Notice);
        shell.TellOfVault("Le texte de « Mitose ».");
        shell.ForgetVaultNotice();
        Assert.IsNull(shell.Notice);
    }

    private static TestShell Themed(ThemeKind theme)
    {
        var test = new TestShell();
        test.Appearance.Preference = theme == ThemeKind.Slate ? ThemePreference.Slate : ThemePreference.Light;
        test.Appearance.ForcesHighContrast = theme == ThemeKind.HighContrast;
        Assert.AreEqual(theme, test.Design.Theme);
        return test;
    }

    private static ShellWindow Show(TestShell test, ShellViewModel shell, int width)
    {
        var window = new ShellWindow(shell) { ShowActivated = false, Left = -10000, Top = -10000, Width = width, Height = width == 470 ? 540 : 800, WindowStartupLocation = WindowStartupLocation.Manual };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Show();
        TestShell.Flush();
        if (window.Content is Panel { Background: null } root)
        {
            root.SetResourceReference(Panel.BackgroundProperty, "Kyf.Brush.Background");
            TestShell.Flush();
        }
        return window;
    }

    private static void Capture(Window window, string name) => RuledPaperPixels.Capture((FrameworkElement)window.Content, name);

    private static T Named<T>(DependencyObject root, string name)
        where T : FrameworkElement => Descendants(root).OfType<T>().First(element => element.Name == name);

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            yield return child;
            foreach (var below in Descendants(child))
            {
                yield return below;
            }
        }
    }
}
