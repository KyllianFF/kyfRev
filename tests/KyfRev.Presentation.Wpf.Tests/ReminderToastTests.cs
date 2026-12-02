using System.Windows;
using System.Xml.Linq;
using KyfRev.Application.Model;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// La notification de Windows du rappel du jour (maquette 32E) : le nombre en titre, « Commencer » et « Voir Aujourd'hui » ;
/// coffre verrouillé, sa ligne et « Ouvrir kyfRev » ; et ce que fait chaque clic.
/// </summary>
[TestClass]
public sealed class ReminderToastTests
{
    [TestMethod]
    public void The_count_comes_with_start_and_see_today_and_a_click_on_the_text_opens_today()
    {
        var toast = XElement.Parse(ReminderToast.Xml(new ReminderBubble("6 révisions aujourd'hui · 2 en retard", DailyReminderText.OpenToday)));

        Assert.AreEqual("aujourdhui", (string?)toast.Attribute("launch"));
        Assert.AreEqual("6 révisions aujourd'hui · 2 en retard", toast.Descendants("text").Single().Value, "le nombre seul, jamais un titre de fiche");
        Assert.AreEqual("ToastGeneric", (string?)toast.Descendants("binding").Single().Attribute("template"));
        var buttons = toast.Descendants("action").ToList();
        Assert.AreEqual("Commencer | Voir Aujourd'hui", string.Join(" | ", buttons.Select(button => (string?)button.Attribute("content"))));
        CollectionAssert.AreEqual(new[] { ReminderAnswer.Start, ReminderAnswer.Today }, buttons.Select(button => ReminderToast.AnswerOf((string?)button.Attribute("arguments"))).ToArray());
        Assert.IsTrue(buttons.All(button => (string?)button.Attribute("activationType") == "foreground"));
        Assert.AreEqual(ReminderAnswer.Today, ReminderToast.AnswerOf((string?)toast.Attribute("launch")));
    }

    [TestMethod]
    public void A_locked_vault_says_only_that_reviews_wait_and_offers_to_open_kyfRev()
    {
        var toast = XElement.Parse(ReminderToast.Xml(new ReminderBubble(DailyReminderText.LockedTitle, DailyReminderText.LockedText, IsLocked: true)));

        CollectionAssert.AreEqual(new[] { DailyReminderText.LockedTitle, DailyReminderText.LockedText }, toast.Descendants("text").Select(text => text.Value).ToArray());
        var button = toast.Descendants("action").Single();
        Assert.AreEqual("Ouvrir kyfRev", (string?)button.Attribute("content"));
        Assert.AreEqual(ReminderAnswer.Open, ReminderToast.AnswerOf((string?)button.Attribute("arguments")));
        Assert.AreEqual(ReminderAnswer.Open, ReminderToast.AnswerOf((string?)toast.Attribute("launch")));
        Assert.AreEqual(ReminderAnswer.Today, ReminderToast.AnswerOf(null), "ce qui ne se lit pas ramène sur Aujourd'hui");
        Assert.ThrowsExactly<ArgumentNullException>(() => ReminderToast.Xml(null!));
    }

    [TestMethod]
    public void Special_characters_of_a_count_stay_text()
    {
        var xml = ReminderToast.Xml(new ReminderBubble("<6> & \"7\"", DailyReminderText.OpenToday));

        Assert.AreEqual("<6> & \"7\"", XElement.Parse(xml).Descendants("text").Single().Value);
    }

    [STATestMethod]
    public void Start_opens_the_session_of_the_day_and_open_brings_kyfRev_back()
    {
        using var ui = new UiThread();
        var time = new FakeTime(new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.Zero));
        using var test = new TestVaults(AppMode.Development, time);
        Assert.IsNotNull(test.App.Vaults.Create(test.PathOf("Coffre")).Vault);
        Assert.IsTrue(test.App.Sheets.Create("Biologie", "Mitose", null).Succeeded);
        time.AdvanceDays(5);
        var opener = new FakeOpener();
        var today = new DashboardPageViewModel(test.App.Reminders, test.App.Sheets, opener);
        var shell = new ShellViewModel(CorePages.All(new Dictionary<string, object> { [CorePages.Today] = today }), new TestShell().Appearance, new object());
        shell.ShowWorkspace();
        shell.Navigate(shell.MainNavigation[1]);
        var window = new Window { Left = -10000, Top = -10000, Width = 300, Height = 200, ShowActivated = false, ShowInTaskbar = false };
        try
        {
            // « Ouvrir kyfRev » : la fenêtre revient, la vue ne change pas.
            Answer(window, shell, ReminderAnswer.Open);
            Assert.IsTrue(window.IsVisible);
            Assert.AreSame(shell.MainNavigation[1], shell.Current);

            // « Voir Aujourd'hui » : Aujourd'hui.
            Answer(window, shell, ReminderAnswer.Today);
            Assert.AreSame(today, shell.Current.Page);
            Assert.IsEmpty(opener.Opened);

            // « Commencer » : la séance des révisions du jour, comme le bouton d'Aujourd'hui.
            window.Hide();
            Answer(window, shell, ReminderAnswer.Start);
            Assert.IsTrue(window.IsVisible);
            Assert.AreSame(today, shell.Current.Page);
            Assert.HasCount(1, opener.Opened, "la séance des révisions du jour part");
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Le clic, et l'attente de sa suite en faisant tourner le fil de l'interface, comme dans l'application.</summary>
    private static void Answer(Window window, ShellViewModel shell, ReminderAnswer answer)
    {
        var answering = App.App.AnswerAsync(window, shell, answer);
        UiThread.Until(() => answering.IsCompleted);
        answering.GetAwaiter().GetResult();
    }
}
