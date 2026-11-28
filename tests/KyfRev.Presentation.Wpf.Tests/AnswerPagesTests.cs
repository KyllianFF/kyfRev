using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Domain.Answers;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Les réponses tapées dans les pages de révision (33A à 33C, et 33F : sombre, à 470 px), de la fenêtre étroite à la très large,
/// dans les trois thèmes. Avec <c>KYFREV_CAPTURES</c> (un dossier), chaque essai y écrit les images qu'il a regardées.
/// </summary>
[TestClass]
public sealed class AnswerPagesTests
{
    private const string Cell = "# La cellule\n\nElle est limitée par **la membrane plasmique**.\n\nSon **noyau** contient **l'ADN**, porté par les chromosomes.\n";

    private const string Commands = "# Configurer une interface\n\nChaque ligne de commande est masquée. Tapez-la, abrégée si vous voulez.\n\n```ios\nR1# show running-config\nR1# configure terminal\nR1(config)# interface GigabitEthernet0/1\nR1(config-if)# no shutdown\nR1# show ip interface brief\n```\n";

    private const string Osi = "# Le modèle OSI\n\n## Les sept couches\n<!-- kyfrev liste ordre -->\n1. Physique\n2. Liaison de données\n3. Réseau\n4. Transport\n5. Session\n6. Présentation\n7. Application\n";

    [STATestMethod]
    [DataRow(ThemeKind.Light, 1400d)]
    [DataRow(ThemeKind.Dark, 470d)]
    [DataRow(ThemeKind.HighContrast, 760d)]
    [DataRow(ThemeKind.Light, 2560d)]
    public void A_sheet_says_how_to_answer_and_the_band_sums_up(ThemeKind theme, double width)
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Cell, passage: false);
        var (window, view, page) = Show(vault, theme, width);
        try
        {
            var holes = page.Holes;
            Assert.IsTrue(view.SheetText.OpenAnswer("m"));
            TestShell.Flush();
            Assert.AreEqual(AnswerText.TypingHint, Named<TextBlock>(window, "HolesCaption").Text, "la barre dit comment répondre");
            Assert.IsTrue(Named<TextBlock>(window, "HolesCaption").IsVisible);
            view.Capture($"33A-champ-{theme}-{width:0}");
            view.SheetText.AnswerField!.Text = "membranne plasmique";
            view.SheetText.SubmitAnswer();
            Answer(view, "Noyau");
            Answer(view, "acide désoxyribonucléique");
            TestShell.Flush();

            Assert.AreEqual("1 identique, 1 presque, 1 différent", page.Review!.Answers);
            var summary = Named<TextBlock>(window, "AnswersSummary");
            Assert.IsTrue(summary.IsVisible, "la bande résume les réponses");
            Assert.AreEqual(3, holes.RevealedCount);
            Assert.AreEqual(page.Review.StatusTitle, Named<TextBlock>(window, "Status").Text, "la bande dit toujours l'étape : le calendrier reste à vous");
            foreach (var result in view.SheetText.AnswerViews.Values)
            {
                Assert.IsLessThanOrEqualTo(view.SheetText.ActualWidth, result.ActualWidth, $"{width:0} px : la comparaison tient dans la largeur");
            }
            view.Capture($"33A-page-{theme}-{width:0}");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light, 1400d)]
    [DataRow(ThemeKind.Dark, 470d)]
    public void Commands_are_compared_with_the_table_made_on_demand(ThemeKind theme, double width)
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Commands, passage: false);
        var (window, view, page) = Show(vault, theme, width);
        try
        {
            var create = Named<Button>(window, "CreateTableButton");
            Assert.IsTrue(create.IsVisible, "pas de table dans le coffre : on peut la demander");
            Assert.AreEqual(AnswerText.CommandsWithoutTable, page.Holes.Caption);
            Assert.IsNull(vault.App.Sheets.Abbreviations(CancellationToken.None).Value, "rien n'est créé sans qu'on le demande");

            view.Capture($"33B-avant-{theme}-{width:0}");
            page.CreateAbbreviationsCommand.Execute(null);
            UiThread.Until(() => page.Holes.HasTable);
            TestShell.Flush();
            Assert.AreEqual(AnswerText.TableCreated, page.Notice);
            Assert.IsFalse(create.IsVisible);
            Assert.AreEqual(AnswerText.CommandsCaption, page.Holes.Caption);
            Assert.IsNotNull(vault.App.Sheets.Abbreviations(CancellationToken.None).Value);
            view.Capture($"33B-apres-{theme}-{width:0}");
            var notice = Named<TextBlock>(window, "Notice");
            Assert.IsLessThan(40, notice.ActualHeight, $"{width:0} px : l'avis tient sur une ligne, il ne pousse pas la fiche hors de la page");
            Assert.IsGreaterThan(100, view.SheetText.ActualHeight);

            Answer(view, "sh run");
            Answer(view, "conf t");
            Answer(view, "int g0/1");
            Answer(view, "no shut g0/1");
            Answer(view, "sh ip int bre");
            TestShell.Flush();
            Assert.AreEqual(AnswerVerdict.Accepted, page.Holes.Answers["commande:0"].Check!.Verdict);
            Assert.AreEqual("3 acceptées, 1 presque, 1 différent", page.Review!.Answers);
            view.Capture($"33B-page-{theme}-{width:0}");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light, 1400d)]
    [DataRow(ThemeKind.Dark, 470d)]
    public void A_list_in_order_keeps_one_line_per_item_at_every_width(ThemeKind theme, double width)
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Osi, passage: false);
        var (window, view, page) = Show(vault, theme, width);
        try
        {
            Assert.AreEqual(AnswerText.InOrderCaption, page.Holes.Caption);
            Answer(view, "Physique");
            Answer(view, "Liaison de données");
            Assert.IsTrue(view.SheetText.RevealNextHole());
            Assert.IsTrue(view.SheetText.OpenAnswer("T"));
            view.SheetText.AnswerField!.Text = "Transp";
            TestShell.Flush();
            Assert.AreEqual("Liste dans l'ordre, élément 4 sur 7. Juste avant : Réseau.", System.Windows.Automation.AutomationProperties.GetName(view.SheetText.AnswerField));
            view.Capture($"33C-page-{theme}-{width:0}");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_definition_compares_its_words_and_can_be_counted_as_found(ThemeKind theme)
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault("# Mitochondrie\n\nLa mitochondrie produit l'énergie.\n", passage: false);
        var definition = vault.DefineHere("mitochondrie", "Mitochondrie", "organite qui produit l'énergie de la cellule par respiration");
        var time = new FakeTime(new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.Zero));
        var page = new PassagePageViewModel(vault.App.Sheets, (kind, id, state) => new ReviewBarViewModel(vault.App.Reviews, vault.App.Reminders, vault.App.Sheets, time, kind, id, state), definition, vault.SheetId, activeRecall: true, () => { }, _ => { });
        var test = new TestShell();
        test.Design.Theme = theme;
        var view = new PassagePage { DataContext = page, Width = 720, Height = 640 };
        var window = new Window { ShowActivated = false, Left = -10000, Top = -10000, Width = 760, Height = 700, WindowStartupLocation = WindowStartupLocation.Manual, Content = new Canvas { Children = { view } } };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Resources.Add(new DataTemplateKey(typeof(ReviewBarViewModel)), new DataTemplate(typeof(ReviewBarViewModel)) { VisualTree = new FrameworkElementFactory(typeof(ReviewBar)) });
        window.Show();
        try
        {
            page.LoadCommand.Execute(null);
            UiThread.Until(() => !page.IsLoading);
            TestShell.Flush();
            Assert.IsTrue(page.CanType);
            var box = Named<TextBox>(window, "DefinitionAnswer");
            Assert.IsTrue(box.IsVisible);
            box.Text = "organite qui fabrique l'énergie de la cellule";
            var enter = box.InputBindings.OfType<KeyBinding>().Single(binding => binding.Key == Key.Enter);
            enter.Command.Execute(null);
            TestShell.Flush();

            Assert.IsTrue(page.IsRevealed, "Entrée affiche l'explication");
            Assert.AreEqual(AnswerVerdict.Different, page.Answer!.Check!.Verdict);
            Assert.AreEqual("1 différent", page.Review!.Answers);
            var result = (FrameworkElement)Named<ContentControl>(window, "AnswerResult").Content;
            Assert.IsTrue(result.IsVisible);
            view.Capture($"33A-definition-{theme}");
            var accept = Descendants(result).OfType<Button>().Single();
            accept.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert.IsTrue(page.Answer.Accepted);
            Assert.AreEqual("1 compté retrouvé", page.Review.Answers);

            page.Typed = string.Empty;
            page.AcceptCommand.Execute(null);
            Assert.IsTrue(page.Answer.Accepted, "déjà compté");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_passage_recalled_without_typing_shows_as_before()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault("Une autre largeur ici.", passage: true);
        var passage = vault.Annotate("largeur");
        var time = new FakeTime(new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.Zero));
        var page = new PassagePageViewModel(vault.App.Sheets, (kind, id, state) => new ReviewBarViewModel(vault.App.Reviews, vault.App.Reminders, vault.App.Sheets, time, kind, id, state), passage, vault.SheetId, activeRecall: true, () => { }, _ => { });
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        Assert.IsTrue(page.CanType);
        page.Typed = "  ";
        page.CheckCommand.Execute(null);
        Assert.IsTrue(page.IsRevealed);
        Assert.IsNull(page.Answer, "rien de tapé, rien de comparé");
        Assert.IsNull(page.Review!.Answers);
        page.Typed = "largeur";
        page.CheckCommand.Execute(null);
        Assert.AreEqual(AnswerVerdict.Identical, page.Answer!.Check!.Verdict);
        page.AcceptCommand.Execute(null);
        Assert.IsFalse(page.Answer.Accepted, "retrouvé : rien à compter");
    }

    private static void Answer(SheetPage view, string typed)
    {
        Assert.IsTrue(view.SheetText.OpenAnswer(typed[..1]));
        view.SheetText.AnswerField!.Text = typed;
        view.SheetText.SubmitAnswer();
    }

    private static (Window Window, SheetPage View, SheetPageViewModel Page) Show(ReadingVault vault, ThemeKind theme, double width)
    {
        var page = vault.Page(revising: true, activeRecall: () => true);
        var test = new TestShell();
        test.Design.Theme = theme;
        var view = new SheetPage { DataContext = page, Width = width, Height = 760 };
        var window = new Window { ShowActivated = false, Left = -10000, Top = -10000, Width = 800, Height = 600, WindowStartupLocation = WindowStartupLocation.Manual, Content = new Canvas { Children = { view } } };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        // La bande, comme la fenêtre de l'application la montre.
        window.Resources.Add(new DataTemplateKey(typeof(ReviewBarViewModel)), new DataTemplate(typeof(ReviewBarViewModel)) { VisualTree = new FrameworkElementFactory(typeof(ReviewBar)) });
        window.Show();
        page.LoadCommand.Execute(null);
        UiThread.Until(() => page.Reading is not null && !page.IsLoading && page.Review is not null);
        TestShell.Flush();
        Assert.IsTrue(page.Holes.HasHoles);
        return (window, view, page);
    }

    private static T Named<T>(DependencyObject root, string name)
        where T : FrameworkElement =>
        Descendants(root).OfType<T>().First(element => element.Name == name);

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }
}
