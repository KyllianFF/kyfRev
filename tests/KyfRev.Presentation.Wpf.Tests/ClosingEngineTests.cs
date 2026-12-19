using System.Windows;
using System.Windows.Media;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 60, critère 7 : l'éditeur figé. Le vrai moteur web, une page prise dans une boucle (bornée) : le message de la
/// fermeture paraît par-dessus l'éditeur, sans attendre la page, et kyfRev reste ouvert jusqu'au choix.
/// </summary>
[TestClass]
public sealed class ClosingEngineTests
{
    private const string Body = "# Mitose\n\n## Partie\n\nUn premier paragraphe avec un mot.\n";

    [EngineTest]
    [DataRow(1280, 720, false, DisplayName = "1 280 × 720, clair")]
    [DataRow(470, 540, true, DisplayName = "470 × 540, Ardoise")]
    public void A_frozen_editor_gets_the_message_over_it_without_waiting_for_the_page(int width, int height, bool slate)
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var test = new TestShell();
        if (slate)
        {
            test.Appearance.Preference = KyfRev.Application.Model.ThemePreference.Slate;
        }
        var flow = new ClosingFlow(test.Shell);
        test.Shell.Closing = flow;
        var page = vault.Page(markdown: false);
        page.LoadCommand.Execute(null);
        test.Shell.Navigate(new NavigationItem("fiche", "Mitose", Icons.Document, int.MaxValue, page));
        var window = new ShellWindow(test.Shell) { ShowActivated = false, Left = -10000, Top = -10000, Width = width, Height = height, WindowStartupLocation = WindowStartupLocation.Manual };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Show();
        Task<string>? loop = null;
        try
        {
            UiThread.Until(() => !page.IsLoading);
            page.ToggleWritingCommand.Execute(null);
            var sheet = Descendants(window).OfType<SheetPage>().Single();
            UiThread.Until(() => sheet.EditorView.Visual is { HasShownText: true, IsReady: true }, TimeSpan.FromMinutes(2));
            var visual = sheet.EditorView.Visual!;

            // La page se fige pendant que l'on écrit ; la fenêtre se ferme.
            loop = FrozenPage.Freeze(visual.View, TimeSpan.FromSeconds(10));
            visual.InsertRule();
            var asked = DateTime.UtcNow;
            window.Close();
            UiThread.Until(() => flow.IsDialogOpen, TimeSpan.FromSeconds(8));
            var waited = DateTime.UtcNow - asked;
            TestShell.Flush();

            Assert.IsFalse(loop.IsCompleted, "la page est toujours figée");
            Assert.IsLessThan(TimeSpan.FromSeconds(5), waited, "le message n'attend pas la page");
            Assert.IsTrue(window.IsVisible, "kyfRev reste ouvert");
            Assert.IsTrue(window.ClosingDialog.IsVisible);
            Assert.AreEqual("L'éditeur ne répond plus", window.ClosingDialog.Title);
            Assert.AreEqual(ClosingText.Of(new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.Silent)).Text, window.ClosingDialogMessage.Text);
            Assert.IsFalse(ShellWindow.HostsNativeWindow(window.Page) && window.Page.IsVisible, "aucune fenêtre du moteur ne passe devant le message");
            Assert.AreEqual(Visibility.Hidden, visual.View.Visibility, "le moteur est caché derrière son image");
            ((FrameworkElement)window.Content).Capture($"fermeture-editeur-fige-{width}-{(slate ? "ardoise" : "clair")}");

            // « Revenir » : le moteur revient, la page reprend sa place.
            window.ClosingDialog.Close(DialogChoice.None);
            TestShell.Flush();
            Assert.IsFalse(test.Shell.IsClosing);
            Assert.IsTrue(window.Page.IsVisible);
            UiThread.Until(() => loop.IsCompleted, TimeSpan.FromSeconds(20));
        }
        finally
        {
            if (loop is { IsCompleted: false })
            {
                UiThread.Until(() => loop.IsCompleted, TimeSpan.FromSeconds(20));
            }
            // Comme à la fin de la session : un dernier essai borné, puis la fenêtre se ferme sans rien demander.
            window.EndSession(ending: true);
            window.Close();
        }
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
