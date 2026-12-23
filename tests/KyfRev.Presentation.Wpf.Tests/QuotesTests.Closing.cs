using System.IO;
using System.Windows;
using System.Windows.Controls;
using KyfRev.App;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Application.UseCases;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;
using Microsoft.Extensions.DependencyInjection;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 60, lot 2C : le formulaire d'une citation à la fermeture et au verrouillage (P1, U1 ; critères 53 à 57). Les citations sont
/// inventées.
/// </summary>
public sealed partial class QuotesTests
{
    private const string Long = "Un réseau bien rangé se dépanne deux fois plus vite qu'un autre.";

    /// <summary>Les 40 premiers signes de <see cref="Long"/>.</summary>
    private const string LongName = "Un réseau bien rangé se dépanne deux foi…";

    /// <summary>Critère 53 : complet, il s'enregistre comme avec « Enregistrer », une seule fois, et rien ne reste.</summary>
    [STATestMethod]
    public void A_changed_form_is_saved_when_kyfRev_closes()
    {
        using var ui = new UiThread();
        using var vault = new QuotesVault();
        vault.Add("Un texte.", "Anonyme");
        var page = vault.Page();
        Wait(page.ReloadCommand.ExecuteAsync(null));
        using var closing = new Closing(page);

        page.NewQuoteCommand.Execute(null);
        page.Text = " Une autre. ";
        Assert.IsTrue(page.HasUnsavedDraft);
        Assert.IsFalse(closing.Flow.Request());
        closing.Until(() => closing.Closes == 1);

        Assert.IsFalse(closing.Shown, "aucun message");
        Assert.IsFalse(page.IsFormOpen || page.HasUnsavedDraft);
        Assert.AreEqual("Une autre.", vault.Quotes.Quotes().Value.Quotes.Single(quote => quote.Content.Author is null).Content.Text);

        // Une modification aussi ; et redemandé, rien ne s'écrit deux fois.
        page.Rows.Single(row => row.Quote.Content.Author is not null).Edit.Execute(null);
        page.Author = "Personne";
        Assert.IsTrue(Wait(page.LeaveAsync()) && Wait(page.LeaveAsync()));
        Assert.HasCount(2, vault.Quotes.Quotes().Value.Quotes);
        Assert.IsTrue(vault.Quotes.Quotes().Value.Quotes.Any(quote => quote.Content is { Text: "Un texte.", Author: "Personne" }));
    }

    /// <summary>« Enregistrer » cliqué juste avant la croix : la fermeture l'attend, et la citation ne s'ajoute qu'une fois.</summary>
    [STATestMethod]
    public void A_save_just_clicked_is_waited_for_and_not_done_twice()
    {
        using var ui = new UiThread();
        using var vault = new QuotesVault();
        var page = vault.Page();
        page.NewQuoteCommand.Execute(null);
        page.Text = "Une seule.";

        page.AnswerFormCommand.Execute(true);
        Assert.IsTrue(Wait(page.LeaveAsync()));

        Assert.HasCount(1, vault.Quotes.Quotes().Value.Quotes);
    }

    /// <summary>
    /// Un import tient le coffre : le message, « Revenir », et la suite de la citation tapée pendant que l'enregistrement attend
    /// encore. Le coffre libéré, tout est enregistré, dans une seule citation.
    /// </summary>
    [STATestMethod]
    public void What_is_typed_while_the_save_waits_is_not_lost()
    {
        using var ui = new UiThread();
        using var vault = new QuotesVault();
        var page = vault.Page();
        using var closing = new Closing(page);
        page.NewQuoteCommand.Execute(null);
        page.Text = "Une citation.";

        using (vault.Hold())
        {
            Assert.IsFalse(closing.Flow.Request());
            closing.Until(() => closing.Flow.IsDialogOpen);
            closing.Flow.Answer(KyfRev.DesignSystem.Controls.DialogChoice.Primary);
            closing.Until(() => !closing.Flow.IsBusy);
            page.Text += " Et sa suite.";
        }
        Wait(page.LeaveAsync());

        Assert.IsFalse(page.IsFormOpen || page.HasUnsavedDraft);
        Assert.AreEqual("Une citation. Et sa suite.", vault.Quotes.Quotes().Value.Quotes.Single().Content.Text);
        Assert.AreEqual(QuotesText.Added, page.Message);
    }

    /// <summary>« Enregistrer » cliqué pendant que la fermeture enregistre déjà le formulaire : une seule citation.</summary>
    [STATestMethod]
    public void A_save_clicked_during_that_of_the_closing_adds_one_quote()
    {
        using var ui = new UiThread();
        using var vault = new QuotesVault();
        var page = vault.Page();
        page.NewQuoteCommand.Execute(null);
        page.Text = "Une seule.";

        Task leaving;
        using (vault.Hold())
        {
            leaving = page.LeaveAsync();
            page.AnswerFormCommand.Execute(true);
            Assert.IsFalse(page.IsFormOpen);
        }
        Wait(leaving);
        Wait(page.AnswerFormCommand.ExecutionTask!);

        Assert.HasCount(1, vault.Quotes.Quotes().Value.Quotes);
        Assert.IsFalse(page.IsFormOpen);
    }

    /// <summary>« Annuler » pendant que la fermeture enregistre : ce qui s'est tapé depuis n'est pas enregistré malgré lui.</summary>
    [STATestMethod]
    public void Giving_up_during_that_save_writes_nothing_more()
    {
        using var ui = new UiThread();
        using var vault = new QuotesVault();
        var page = vault.Page();
        page.NewQuoteCommand.Execute(null);
        page.Text = "Une citation.";

        Task leaving;
        using (vault.Hold())
        {
            leaving = page.LeaveAsync();
            page.Text += " Et un regret.";
            page.AnswerFormCommand.Execute(false);
        }
        Wait(leaving);

        Assert.AreEqual("Une citation.", vault.Quotes.Quotes().Value.Quotes.Single().Content.Text);
        Assert.IsFalse(page.IsFormOpen || page.HasUnsavedDraft);
    }

    /// <summary>Une autre citation demandée pendant qu'une première s'enregistre : son formulaire s'ouvre après, et garde ce qu'on y écrit.</summary>
    [STATestMethod]
    public void Another_form_opens_once_the_first_quote_is_saved()
    {
        using var ui = new UiThread();
        using var vault = new QuotesVault();
        vault.Add("Un texte.");
        var page = vault.Page();
        Wait(page.ReloadCommand.ExecuteAsync(null));
        page.Rows[0].Edit.Execute(null);
        page.Text = "Un texte corrigé.";

        using (vault.Hold())
        {
            page.AnswerFormCommand.Execute(true);
            page.Rows[0].Edit.Execute(null);
            Assert.IsFalse(page.IsFormOpen);
        }
        UiThread.Until(() => page.IsFormOpen);
        Assert.AreEqual("Un texte corrigé.", page.Text, "ce qui vient d'être enregistré, pas le texte de la liste d'avant");
        page.AnswerFormCommand.Execute(false);

        // Refusée, la première garde la place, avec son texte.
        page.Rows[0].Edit.Execute(null);
        page.Text = "Refusée.";
        vault.Quotes.Trash(page.Rows[0].Quote.Path).Value.ToString();
        page.AnswerFormCommand.Execute(true);
        page.NewQuoteCommand.Execute(null);
        UiThread.Until(() => page.IsFormOpen && page.HasFormError);
        Assert.AreEqual("Refusée.", page.Text);
    }

    /// <summary>
    /// Critère 54 : le fichier tenu, le message nomme la citation par ses 40 premiers signes ; « Revenir » laisse le formulaire, son
    /// texte et le clavier demandé ; rendu, un essai de plus l'enregistre.
    /// </summary>
    [STATestMethod]
    public void A_held_quote_is_named_by_its_first_words_and_its_form_stays()
    {
        using var ui = new UiThread();
        using var vault = new QuotesVault();
        var path = Path.Combine(vault.Root, vault.Add("Un texte."));
        var page = vault.Page();
        Wait(page.ReloadCommand.ExecuteAsync(null));
        using var closing = new Closing(page);
        page.Rows[0].Edit.Execute(null);
        page.Text = Long;
        var asked = 0;
        page.InputFocusAsked += (_, _) => asked++;

        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            // Un premier refus, en temps réel : l'horloge de la fermeture va plus vite que les essais du disque.
            Wait(page.LeaveAsync());
            Assert.IsFalse(closing.Flow.Request());
            closing.Until(() => closing.Flow.IsDialogOpen);
            Assert.AreEqual(
                new ClosingMessage("Votre texte n'est pas enregistré", $"Un autre programme utilise la citation « {ClosingText.Isolated(LongName)} », peut-être la synchronisation ou l'antivirus. kyfRev réessaie, et se fermera dès que ce sera fait.", "Revenir à la citation", "Fermer sans enregistrer"),
                closing.Message);
            closing.Flow.Answer(KyfRev.DesignSystem.Controls.DialogChoice.Primary);
            closing.Until(() => asked == 1);
        }

        Assert.IsTrue(page.IsFormOpen);
        Assert.AreEqual(Long, page.Text);
        Assert.IsTrue(page.HasFormError, "le formulaire dit aussi pourquoi");
        Assert.AreSame(page, closing.Shell.Current.Page, "« Revenir » ramène à la vue Citations");
        Assert.IsFalse(page.Unsaved.Single().ToString().Contains("réseau", StringComparison.Ordinal), "rien de son texte n'irait au journal");
        Assert.IsTrue(Wait(page.LeaveAsync()));
        Assert.IsEmpty(page.Unsaved);
        Assert.AreEqual(Long, vault.Quotes.Quotes().Value.Quotes.Single().Content.Text);
    }

    /// <summary>Critère 55, à la croix : sans son texte, mais avec un auteur ou une nature de source, elle n'est pas finie.</summary>
    [STATestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void A_form_without_its_text_says_it_is_not_finished(bool author)
    {
        using var ui = new UiThread();
        using var vault = new QuotesVault();
        var page = vault.Page();
        using var closing = new Closing(page);
        page.NewQuoteCommand.Execute(null);
        page.Author = author ? "Voltaire" : string.Empty;
        page.SourceKind = QuotesPageViewModel.SourceKinds[author ? 0 : 1];

        Assert.IsFalse(closing.Flow.Request());
        closing.Until(() => closing.Flow.IsDialogOpen);
        Assert.AreEqual(new ClosingMessage("Cette citation n'est pas finie", "Le texte de la citation est obligatoire.", "Revenir à la citation", "Fermer sans la garder"), closing.Message);

        closing.Flow.Answer(KyfRev.DesignSystem.Controls.DialogChoice.Secondary);
        closing.Until(() => closing.Closes == 1);
        Assert.IsEmpty(vault.Quotes.Quotes().Value.Quotes);
    }

    /// <summary>
    /// Critères 53 et 55, au verrouillage d'un vrai coffre chiffré : complète, la citation s'enregistre d'abord ; sans son texte, elle
    /// est abandonnée ; le coffre se verrouille dans les deux cas.
    /// </summary>
    [STATestMethod]
    [DataRow("Une citation.", 1)]
    [DataRow("", 0)]
    public void Locking_saves_a_complete_quote_and_drops_an_unfinished_one(string text, int saved)
    {
        using var ui = new UiThread();
        using var scene = new LockTests.Scene();
        scene.OpenEncrypted(remember: false);
        var module = new QuotesVault.Module(scene.Vaults.App);
        var page = module.Page();
        scene.Drafts.Add(page);
        page.NewQuoteCommand.Execute(null);
        page.Text = text;
        page.Author = "Voltaire";

        Assert.IsTrue(Wait(scene.Locking.LockAsync()));

        scene.OpenEncrypted(remember: false);
        Assert.HasCount(saved, module.Quotes.Quotes().Value.Quotes);
    }

    /// <summary>
    /// Critère 52 : une citation complète que le coffre refuse n'est pas jetée. Il reste ouvert, l'avis le dit, le formulaire garde son
    /// texte ; on y renonce, et il se verrouille.
    /// </summary>
    [STATestMethod]
    public void Locking_never_drops_a_complete_quote_the_vault_refuses()
    {
        using var ui = new UiThread();
        using var scene = new LockTests.Scene();
        scene.OpenEncrypted(remember: false);
        var module = new QuotesVault.Module(scene.Vaults.App);
        var path = module.Quotes.Add(new QuoteContent("Un texte.", null, null, new QuoteSource(null, null, null, null), null, [])).Value.Path;
        var page = module.Page();
        scene.Drafts.Add(page);
        Wait(page.ReloadCommand.ExecuteAsync(null));
        page.Rows[0].Edit.Execute(null);
        page.Text = "Un texte corrigé.";
        module.Quotes.Trash(path).Value.ToString();

        Assert.IsFalse(Wait(scene.Locking.LockAsync()));
        Assert.AreEqual(ShellText.LockKeptOpen, scene.Shell.Notice);
        Assert.AreEqual((true, "Un texte corrigé."), (page.IsFormOpen, page.Text));

        page.AnswerFormCommand.Execute(false);
        Assert.IsTrue(Wait(scene.Locking.LockAsync()));
        Assert.IsNull(scene.Shell.Notice);
    }

    /// <summary>Critère 56 : fermé, vide, fait d'espaces, ou tel qu'il s'est ouvert : rien à enregistrer.</summary>
    [STATestMethod]
    public void A_blank_or_unchanged_form_is_nothing_to_save()
    {
        using var ui = new UiThread();
        using var vault = new QuotesVault();
        vault.Add("Un texte.", "Hugo", kind: SourceKind.Book);
        var page = vault.Page();
        Wait(page.ReloadCommand.ExecuteAsync(null));
        using var closing = new Closing(page);
        void AssertNothing()
        {
            Assert.IsFalse(page.HasUnsavedDraft);
            Assert.IsEmpty(page.Unsaved);
            Assert.IsTrue(closing.Flow.Request(), "kyfRev se ferme tout de suite");
        }

        AssertNothing();
        page.NewQuoteCommand.Execute(null);
        AssertNothing();
        page.Text = "  ";
        page.TagsText = " ";
        AssertNothing();
        page.Rows[0].Edit.Execute(null);
        AssertNothing();
        Assert.IsTrue(page.IsFormOpen);
        Assert.IsFalse(page.HasFormError);
    }

    /// <summary>Un refus du coffre se dit avec sa raison, et la citation est nommée sans couper un émoji en deux.</summary>
    [STATestMethod]
    public void A_refused_quote_gives_the_reason_and_never_half_an_emoji()
    {
        using var ui = new UiThread();
        using var vault = new QuotesVault();
        var path = vault.Add("Un texte.");
        var page = vault.Page();
        Wait(page.ReloadCommand.ExecuteAsync(null));
        page.Rows[0].Edit.Execute(null);
        page.Text = new string('a', 39) + "\U0001F600 fin";
        vault.Quotes.Trash(path).Value.ToString();
        Assert.AreEqual(UnsavedCause.Refused, page.Unsaved.Single().Cause, "pas encore tenté");

        Assert.IsTrue(Wait(page.LeaveAsync()), "un brouillon ne retient pas le verrouillage");

        var left = page.Unsaved.Single();
        Assert.AreEqual(UnsavedKind.Quote, left.Kind);
        Assert.AreEqual(new string('a', 39) + "…", left.Name);
        Assert.IsTrue(page.IsFormOpen);
    }

    /// <summary>Critère 57 : quitter la vue et y revenir laisse le formulaire et son texte ; « Revenir » y met le clavier.</summary>
    [STATestMethod]
    public void Leaving_the_view_and_coming_back_keeps_the_form_and_its_text()
    {
        using var ui = new UiThread();
        using var vault = new QuotesVault();
        vault.Add("Un texte.");
        var model = vault.Page();
        var test = new TestShell();
        var window = new Window { Left = -10000, Top = -10000, Width = 800, Height = 700, ShowActivated = false };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Content = new QuotesPage { DataContext = model };
        window.Show();
        try
        {
            model.OnNavigatedTo();
            UiThread.Until(() => model.HasRows);
            model.NewQuoteCommand.Execute(null);
            model.Text = "Commencée.";
            model.Author = "Moi";
            TestShell.Flush();

            window.Content = new Border();
            TestShell.Flush();
            var page = new QuotesPage { DataContext = model };
            window.Content = page;
            model.OnNavigatedTo();
            TestShell.Flush();

            Assert.IsTrue(page.Form.IsOpen);
            Assert.AreEqual(("Commencée.", "Moi"), (page.TextBox.Text, page.AuthorBox.Text));
            page.AuthorBox.Focus();
            model.ReturnTo(model.Unsaved.Single());
            Assert.AreSame(page.TextBox, System.Windows.Input.FocusManager.GetFocusedElement(window));

            // Une autre vue-modèle à la même place : l'ancienne n'est plus écoutée.
            page.DataContext = vault.Page();
            TestShell.Flush();
            page.NewQuote.Focus();
            model.ReturnTo(new Unsaved(UnsavedKind.Quote, string.Empty, UnsavedCause.Incomplete));
            Assert.AreNotSame(page.TextBox, System.Windows.Input.FocusManager.GetFocusedElement(window));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// La composition : les citations sont attendues à la fermeture et au verrouillage, et changer de coffre depuis les Paramètres suit
    /// le même déroulé (V1), une citation inachevée comprise. « Revenir » garde le coffre actuel.
    /// </summary>
    [STATestMethod]
    public void The_application_waits_for_the_quotes_and_asks_before_changing_vaults()
    {
        using var ui = new UiThread();
        using var services = Composition.Build();
        var shell = services.GetRequiredService<ShellViewModel>();
        services.GetRequiredService<ActiveModules>().Load(Preferences(quotes: true));
        var page = Composition.DraftViews(services).OfType<QuotesPageViewModel>().Single();
        Assert.AreEqual(UnsavedKind.Quote, LeavingFlow.KindOf(page));
        page.NewQuoteCommand.Execute(null);
        page.Author = "Voltaire";
        var data = services.GetRequiredService<DataSettingsViewModel>();
        var openings = 0;
        Task<string?> Change() => data.OpenSampleAsync(
            () =>
            {
                openings++;
                return Outcome.Refused<AppState>("Pas de coffre ici.");
            },
            Path.Combine("D:\\", "Cours", "Réseaux"));

        var kept = Change();
        UiThread.Until(() => shell.Leaving!.IsDialogOpen);
        Assert.AreEqual(("Cette citation n'est pas finie", "Continuer sans la garder"), (shell.Leaving!.DialogTitle, shell.Leaving.DialogClose));
        shell.Leaving.Answer(KyfRev.DesignSystem.Controls.DialogChoice.Primary);
        Assert.IsNull(Wait(kept));
        Assert.AreEqual(0, openings, "« Revenir » garde le coffre actuel");
        Assert.AreSame(page, shell.Current.Page, "et ramène à la citation");
        Assert.IsTrue(page.IsFormOpen);

        var changed = Change();
        UiThread.Until(() => shell.Leaving.IsDialogOpen);
        shell.Leaving.Answer(KyfRev.DesignSystem.Controls.DialogChoice.Secondary);
        Assert.AreEqual("Pas de coffre ici.", Wait(changed));
        Assert.AreEqual(1, openings);
    }

    /// <summary>Les citations d'un coffre, sans recherche en ligne.</summary>
    internal static KyfRev.Modules.Citations.QuoteUseCases QuotesOf(KyfRevApplication app) => new QuotesVault.Module(app).Quotes;

    private static void Wait(Task task) => UiThread.Until(() => task.IsCompleted, TimeSpan.FromSeconds(30));

    private static T Wait<T>(Task<T> task)
    {
        Wait((Task)task);
        return task.Result;
    }

    /// <summary>La fermeture, sur une coquille dont une entrée du menu est la vue Citations, hors de l'écran ; l'horloge à la main.</summary>
    private sealed class Closing : IDisposable
    {
        private readonly ManualTime _time = new(ClosingFlowTests.Scene.Start);

        public Closing(QuotesPageViewModel page)
        {
            var test = new TestShell();
            Shell = new ShellViewModel(CorePages.All(new Dictionary<string, object> { [CorePages.Definitions] = page }), test.Appearance, test.Gallery);
            Flow = new LeavingFlow(Shell, () => [page], _time) { CloseWindow = () => Closes++ };
            Flow.PropertyChanged += (_, e) => Shown |= e.PropertyName == nameof(LeavingFlow.IsDialogOpen) && Flow.IsDialogOpen;
            Shell.Leaving = Flow;
        }

        public ShellViewModel Shell { get; }

        public LeavingFlow Flow { get; }

        public int Closes { get; private set; }

        public bool Shown { get; private set; }

        public ClosingMessage Message => new(Flow.DialogTitle, Flow.DialogMessage, Flow.DialogReturn, Flow.DialogClose);

        /// <summary>Le temps passe jusque-là, le vrai pour le disque comme celui de la fermeture.</summary>
        public void Until(Func<bool> done) => _time.Until(done);

        public void Dispose() => Flow.Abandon();
    }
}
