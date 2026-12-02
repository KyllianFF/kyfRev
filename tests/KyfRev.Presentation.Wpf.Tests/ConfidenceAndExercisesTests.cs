using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using KyfRev.Application.Model;
using KyfRev.DesignSystem;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Domain.Exercises;
using KyfRev.Domain.Reviews;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Reading;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Sûr ou hésitant, avant de voir (32D), et les exercices qui changent à chaque fois (33D), à 1280 px en clair, à 470 px en
/// sombre et en contraste élevé. Avec <c>KYFREV_CAPTURES</c> (un dossier), chaque essai y écrit les images qu'il a regardées.
/// </summary>
[TestClass]
public sealed class ConfidenceAndExercisesTests
{
    private const string Cell = "# La cellule\n\nElle est limitée par **la membrane plasmique**.\n\nSon **noyau** contient **l'ADN**, porté par les chromosomes.\n";

    private const string ExerciseSettings = "masques: /24 à /30\nadresses: privées";

    private const string Network = "# Adressage IPv4\n\nLe masque dit où finit le réseau.\n\n## S'entraîner\n\n```exercice type=sous-reseau\n" + ExerciseSettings + "\n```\n";

    private static readonly DateTimeOffset October2 = new(2026, 10, 2, 8, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset October3 = new(2026, 10, 3, 8, 0, 0, TimeSpan.Zero);

    [STATestMethod]
    [DataRow(ThemeKind.Light, 1280d)]
    [DataRow(ThemeKind.Dark, 470d)]
    [DataRow(ThemeKind.HighContrast, 760d)]
    public void A_definition_asks_sure_or_hesitant_and_the_next_review_says_sure_but_forgotten(ThemeKind theme, double width)
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault("# Mitochondrie\n\nLa mitochondrie produit l'énergie.\n", passage: false);
        var definition = vault.DefineHere("mitochondrie", "Mitochondrie", "organite qui produit l'énergie de la cellule");
        vault.Time.Now = October2;
        var (window, view, page) = ShowPassage(vault, definition, theme, width);
        try
        {
            Assert.IsTrue(page.ShowsConfidence);
            Assert.IsTrue(Named<Border>(window, "ConfidencePanel").IsVisible, "la question remplace le bouton qui affiche");
            Assert.IsFalse(Named<Button>(window, "ShowDefinition").IsVisible);
            Assert.AreEqual(ConfidenceText.SureName, AutomationProperties.GetName(Named<Button>(window, "SureButton")), "un vrai bouton, lu avec sa touche");
            Assert.AreEqual(ConfidenceText.HesitantName, AutomationProperties.GetName(Named<Button>(window, "HesitantButton")));
            Assert.IsLessThanOrEqualTo(view.ActualWidth + 0.5, Named<Border>(window, "ConfidencePanel").TranslatePoint(new Point(Named<Border>(window, "ConfidencePanel").ActualWidth, 0), view).X, "la question tient dans la largeur");
            Capture(window, $"32D-avant-{theme}-{width:0}");

            // Un chiffre tapé dans le champ de la réponse s'y écrit : il ne dit rien.
            Press(Named<TextBox>(window, "DefinitionAnswer"), Key.D1);
            Assert.IsTrue(page.IsHidden);
            Press(view, Key.D1);
            TestShell.Flush();

            Assert.IsTrue(page.IsRevealed, "le choix affiche la réponse, sans un clic de plus");
            Assert.AreEqual(ReviewConfidence.Sure, page.Confidence);
            Assert.AreEqual(ReviewConfidence.Sure, page.Review!.Confidence);
            Assert.IsFalse(Named<Border>(window, "ConfidencePanel").IsVisible);
            page.Review.ForgotCommand.Execute(null);
            UiThread.Until(() => page.Review.LastAction == ReviewAction.Validated);
            Assert.IsTrue(Tracked(vault, "\"confiance\": \"sur\""), "dit, c'est écrit avec la révision");
        }
        finally
        {
            window.Close();
        }

        vault.Time.Now = October3;
        var (next, nextView, nextPage) = ShowPassage(vault, definition, theme, width);
        try
        {
            Assert.IsTrue(nextPage.HasSureButForgotten);
            Assert.AreEqual("La dernière fois (J1, le 2 oct.), vous étiez sûr, et vous l'aviez oublié.", Named<TextBlock>(next, "SureButForgottenText").Text);
            Assert.IsTrue(Named<Border>(next, "SureButForgotten").IsVisible);
            Capture(next, $"32D-suivante-{theme}-{width:0}");
            // Entrée affiche sans rien dire.
            Press(nextView, Key.Enter);
            Assert.IsTrue(nextPage.IsRevealed);
            Assert.IsNull(nextPage.Confidence);
            Assert.IsNull(nextPage.Review!.Confidence);
            nextPage.SureCommand.Execute(null);
            Assert.IsNull(nextPage.Confidence, "affichée, la réponse ne se redit pas");
        }
        finally
        {
            next.Close();
        }
    }

    [STATestMethod]
    public void Hesitant_is_said_with_2_and_keys_with_a_modifier_say_nothing()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault("Une autre largeur ici.", passage: true);
        var passage = vault.Annotate("largeur");
        vault.Time.Now = October2;
        var (window, view, page) = ShowPassage(vault, passage, ThemeKind.Light, 1280);
        try
        {
            Assert.IsTrue(page.IsRecall && page.ShowsConfidence, "un passage en rappel actif le demande aussi");
            Press(view, Key.D3);
            Assert.IsTrue(page.IsHidden);
            Press(view, Key.NumPad2);
            Assert.AreEqual(ReviewConfidence.Hesitant, page.Confidence);
            Assert.AreEqual(ReviewConfidence.Hesitant, page.Review!.Confidence);
            page.Review.ValidateCommand.Execute(null);
            UiThread.Until(() => page.Review.LastAction == ReviewAction.Validated);
            Assert.IsTrue(Tracked(vault, "\"confiance\": \"hesitant\""));
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_passage_card_answers_the_typed_character_too()
    {
        // Un clavier virtuel, ou Maj sur un clavier français, donne le caractère « 1 » : il dit « sûr » comme la touche.
        using var ui = new UiThread();
        using var vault = new ReadingVault("Une autre largeur ici.", passage: true);
        var passage = vault.Annotate("largeur");
        vault.Time.Now = October2;
        var (window, view, page) = ShowPassage(vault, passage, ThemeKind.Light, 1280);
        try
        {
            view.RaiseEvent(new TextCompositionEventArgs(Keyboard.PrimaryDevice, new TextComposition(InputManager.Current, view, "3")) { RoutedEvent = TextCompositionManager.TextInputEvent });
            Assert.IsTrue(page.IsHidden, "un autre caractère ne dit rien");
            view.RaiseEvent(new TextCompositionEventArgs(Keyboard.PrimaryDevice, new TextComposition(InputManager.Current, view, "1")) { RoutedEvent = TextCompositionManager.TextInputEvent });
            Assert.AreEqual(ReviewConfidence.Sure, page.Confidence);
            Assert.IsTrue(page.IsRevealed);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light, 1280d)]
    [DataRow(ThemeKind.Dark, 470d)]
    [DataRow(ThemeKind.HighContrast, 760d)]
    public void A_sheet_asks_before_each_hole_and_the_review_keeps_the_weakest(ThemeKind theme, double width)
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Cell, passage: false);
        vault.Time.Now = October2;
        var (window, view, page) = ShowSheet(vault, theme, width);
        try
        {
            Assert.AreEqual(ConfidenceText.SheetCaption, Named<TextBlock>(window, "HolesCaption").Text, "la barre dit les touches");
            var first = page.Holes.Hidden[0];
            Assert.IsTrue(view.SheetText.Ask(first));
            var bubble = view.SheetText.AskBubble!;
            var buttons = Descendants((DependencyObject)bubble.Child).OfType<Button>().ToList();
            Assert.AreEqual("Sûr Hésitant L'écrire", string.Join(" ", buttons.Select(button => button.Content)));
            Assert.AreEqual(ConfidenceText.SureName, AutomationProperties.GetName(buttons[0]));
            TestShell.Flush();
            ((FrameworkElement)bubble.Child).Capture($"32D-bulle-{theme}-{width:0}");
            bubble.Child.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(view)!, 0, Key.D1) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            TestShell.Flush();
            Assert.IsNull(view.SheetText.AskBubble);
            Assert.AreEqual(ReviewConfidence.Sure, page.Holes.SaidOf(first.Key));
            Assert.AreEqual(ReviewConfidence.Sure, page.Review!.Confidence);

            // Au clavier : 2 affiche le trou suivant en le disant ; ce n'est pas une réponse tapée.
            Type(view.SheetText, "2");
            TestShell.Flush();
            Assert.IsNull(view.SheetText.AnswerField, "le chiffre ne s'écrit pas");
            Assert.AreEqual(2, page.Holes.RevealedCount);
            Assert.AreEqual(ReviewConfidence.Hesitant, page.Review.Confidence, "hésitant dès qu'un trou l'a été");
            Capture(window, $"32D-fiche-{theme}-{width:0}");

            // La bulle garde « L'écrire » : le champ s'ouvre, sans rien dire.
            var third = page.Holes.Hidden[0];
            Assert.IsTrue(view.SheetText.Ask(third));
            var write = Descendants((DependencyObject)view.SheetText.AskBubble!.Child).OfType<Button>().Last();
            write.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            TestShell.Flush();
            Assert.IsNotNull(view.SheetText.AnswerField);
            Assert.IsNull(page.Holes.SaidOf(third.Key));
            view.SheetText.CloseField(refocus: false);
            Assert.IsTrue(view.SheetText.Ask(third));
            view.SheetText.AskBubble!.Child.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(view)!, 0, Key.D2) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            // Hésitant dans la bulle : l'indice s'ouvre (rangée 39) ; Échap affiche le trou, dit hésitant.
            Assert.AreEqual(1, view.SheetText.HintTier);
            view.SheetText.AskBubble!.Child.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(view)!, 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            Assert.AreEqual(ReviewConfidence.Hesitant, page.Holes.SaidOf(third.Key));
            Type(view.SheetText, "1");
            Assert.IsFalse(page.Holes.CanRevealAll, "tout est affiché");
            Assert.IsNull(page.Holes.Caption, "plus rien à demander");
            page.Holes.Say(third.Key, ReviewConfidence.Sure);
            Assert.AreEqual(ReviewConfidence.Hesitant, page.Holes.SaidOf(third.Key), "affiché, un trou ne se redit pas");
            Assert.IsNull(page.Holes.RevealNext(ReviewConfidence.Sure));
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light, 1280d)]
    [DataRow(ThemeKind.Dark, 470d)]
    public void A_sheet_says_sure_but_forgotten_once_above_the_text(ThemeKind theme, double width)
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Cell, passage: false);
        vault.Time.Now = October2;
        Assert.IsTrue(vault.App.Reviews.Validate(ItemKind.Sheet, vault.SheetId, null, ReviewRecall.Forgotten, ReviewConfidence.Sure).Succeeded);
        vault.Time.Now = October3;
        var (window, _, page) = ShowSheet(vault, theme, width);
        try
        {
            Assert.IsTrue(page.HasSureButForgotten);
            Assert.IsTrue(Named<Border>(window, "SureButForgotten").IsVisible);
            Assert.AreEqual("La dernière fois (J1, le 2 oct.), vous étiez sûr, et vous l'aviez oublié.", Named<TextBlock>(window, "SureButForgottenText").Text);
            Capture(window, $"32D-fiche-suivante-{theme}-{width:0}");
            page.Review!.ValidateCommand.Execute(null);
            UiThread.Until(() => page.Review.LastAction == ReviewAction.Validated);
            TestShell.Flush();
            Assert.IsFalse(page.HasSureButForgotten, "révisée, ce n'est plus la dernière fois");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    [DataRow(1300d, ThemeKind.Light)]
    [DataRow(470d, ThemeKind.Dark)]
    [DataRow(900d, ThemeKind.HighContrast)]
    public void Revisions_settings_no_longer_offer_sure_or_hesitant_and_today_s_file_takes_its_place(double width, ThemeKind theme)
    {
        using var ui = new UiThread();
        using var vaults = new TestVaults(AppMode.Development);
        Assert.IsNotNull(vaults.App.Vaults.Create(vaults.PathOf("Coffre")).Vault);
        var machine = new MachineSettings(new MemoryMachinePreferences());
        var revisions = new SettingsPageViewModel(vaults.App.Settings, TimeProvider.System, machine);
        var frame = new Border { Width = width, Padding = new Thickness(16), Child = new Border { Height = width < 860 ? 2200 : 1200, Child = new SettingsPage { DataContext = revisions } } };
        frame.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Background");
        var window = Host(frame, theme);
        try
        {
            UiThread.Until(() => revisions.IsReady);
            TestShell.Flush();
            // Sûr ou hésitant est toujours demandé (29/11) : plus de réglage, plus de carte.
            Assert.IsFalse(Descendants(window).OfType<FrameworkElement>().Any(element => element.Name is "ConfidenceCard" or "AskConfidenceBox"));
            var today = Named<FrameworkElement>(window, "TodayFileCard");
            Assert.IsLessThanOrEqualTo(frame.ActualWidth - 16 + 0.5, today.TranslatePoint(new Point(today.ActualWidth, 0), frame).X, "la carte suivante tient dans la largeur");
            frame.Capture($"32D-reglages-{theme}-{width:0}");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    [DataRow(1280d, ThemeKind.Light)]
    [DataRow(470d, ThemeKind.Dark)]
    [DataRow(1100d, ThemeKind.HighContrast)]
    [DataRow(2560d, ThemeKind.Light)]
    public void Statistics_compare_sure_and_hesitant_beside_what_remains_at_each_step(double width, ThemeKind theme)
    {
        using var ui = new UiThread();
        using var vaults = new TestVaults(AppMode.Development);
        var page = new StatisticsPageViewModel(vaults.App.Reminders);
        page.Show(ReviewMeasuresTests.StatisticsSample());
        page.ShowMeasures(Calibrated());
        var frame = new Border { Width = width, Height = width < 700 ? 3200 : 1800, Child = new StatisticsPage { DataContext = page } };
        frame.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Background");
        var window = Host(frame, theme);
        try
        {
            var card = Named<FrameworkElement>(window, "CalibrationCard");
            Assert.IsTrue(card.IsVisible);
            Assert.AreEqual("Sur 12 semaines, les révisions où vous l'avez dit.", Named<TextBlock>(window, "CalibrationIntro").Text);
            Assert.AreEqual("Quand vous êtes sûr, vous retrouvez 9 fois sur 10. Hésitant, 6 fois sur 10.", Named<TextBlock>(window, "CalibrationHeadlineText").Text);
            Assert.AreEqual("Sûr 91 % 9 % 118 | Hésitant 59 % 41 % 44", string.Join(" | ", page.Calibration.Lines.Select(line => $"{line.Label} {line.Found} {line.Forgotten} {line.Reviews}")).Replace(' ', ' '));
            Assert.AreEqual("2 éléments", page.Calibration.SurprisedText);
            var beside = width >= StatisticsPageViewModel.RetentionBesideMinimum;
            Assert.AreEqual(beside ? 1 : 0, Grid.GetColumn(card), "très large, à côté des étapes");
            Assert.IsLessThanOrEqualTo(frame.ActualWidth + 0.5, card.TranslatePoint(new Point(card.ActualWidth, 0), frame).X);
            Click(Named<Button>(window, "SurprisedButton"));
            TestShell.Flush();
            Assert.IsTrue(Named<ItemsControl>(window, "SurprisedList").IsVisible);
            Assert.AreEqual("Mitochondrie|OSPF, J7, le 24 nov.", $"{page.Calibration.Surprised[0].Title}|{page.Calibration.Surprised[1].Spoken}");
            Assert.AreEqual(ConfidenceText.Hide, page.Calibration.SeeLabel);
            frame.Capture($"32D-statistiques-{theme}-{width:0}");

            page.Retention.IsFourWeeks = true;
            Assert.AreEqual(4, page.Calibration.Weeks, "la même période que les étapes");
            Assert.AreEqual("Sur 4 semaines, les révisions où vous l'avez dit.", page.Calibration.Intro);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light, 1280d)]
    [DataRow(ThemeKind.Dark, 470d)]
    [DataRow(ThemeKind.HighContrast, 760d)]
    public void An_exercise_shows_an_example_in_reading_and_today_s_statement_in_review(ThemeKind theme, double width)
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Network, passage: false);
        var (window, view, page) = ShowSheet(vault, theme, width, revising: false);
        try
        {
            var exerciseView = view.SheetText.ExerciseViews.Single();
            var exercise = (ExerciseViewModel)exerciseView.DataContext;
            Assert.IsTrue(exercise.ShowsExample, "en lecture, un exemple");
            Assert.IsTrue(Named<Button>(exerciseView, "TryButton").IsVisible);
            Assert.AreEqual("Exercice · sous-réseaux IPv4", Named<TextBlock>(exerciseView, "Caption").Text);
            Assert.IsFalse(view.SheetText.Reading!.Map.Text.Contains("masques", StringComparison.Ordinal), "les réglages du bloc ne sont pas du texte de la fiche");
            Assert.IsLessThanOrEqualTo(view.SheetText.ActualWidth + 0.5, exerciseView.ActualWidth);
            exerciseView.Capture($"33D-lecture-{theme}-{width:0}");
            Click(Named<Button>(exerciseView, "TryButton"));
            TestShell.Flush();
            Assert.IsTrue(exercise.ShowsFields, "« Essayer » : les champs, sans compter");
            Assert.AreEqual(4, exercise.Fields.Count);

            // En Écrire, vue Markdown : l'aperçu montre aussi l'exemple et le type ; le texte garde le bloc tel quel.
            page.StartWritingCommand.Execute(null);
            UiThread.Until(() => page.IsWriting && Descendants(window).OfType<SheetDocumentViewer>().Any(viewer => viewer.Name == "PreviewText" && viewer.ExerciseViews.Count == 1));
            TestShell.Flush();
            var preview = Descendants(window).OfType<SheetDocumentViewer>().Single(viewer => viewer.Name == "PreviewText");
            Assert.IsTrue(((ExerciseViewModel)preview.ExerciseViews[0].DataContext).ShowsExample);
            StringAssert.Contains(vault.App.Sheets.Open(vault.SheetId).Value.Body, "```exercice type=sous-reseau\n" + ExerciseSettings, StringComparison.Ordinal);
            Capture(window, $"33D-ecriture-{theme}-{width:0}");
        }
        finally
        {
            window.Close();
        }

        // À l'impression, l'exemple reste, « Essayer » non.
        var paper = new SheetDocumentViewer { ShowsWhole = true, Reading = vault.Reading(), Width = width };
        var printed = Host(paper, theme);
        try
        {
            UiThread.Until(() => paper.ExerciseViews.Count == 1);
            Assert.AreEqual(Visibility.Collapsed, paper.ExerciseViews[0].ExampleRow.Visibility);
            Assert.IsTrue(((ExerciseViewModel)paper.ExerciseViews[0].DataContext).ShowsExample);
        }
        finally
        {
            printed.Close();
        }

        var (review, reviewView, reviewPage) = ShowSheet(vault, theme, width, revising: true);
        try
        {
            var exerciseView = reviewView.SheetText.ExerciseViews.Single();
            var exercise = (ExerciseViewModel)exerciseView.DataContext;
            var expected = ExerciseDraw.Draw(ExerciseBlock.Parse("type=sous-reseau", ExerciseSettings), new DateOnly(2026, 10, 1), $"{vault.SheetId}#0")!;
            Assert.IsTrue(exercise.ShowsFields && exercise.ShowsInstruction);
            Assert.AreEqual(expected.StatementText, exercise.StatementText, "l'énoncé du jour : le jour et le bloc");
            for (var index = 0; index < 3; index++)
            {
                exercise.Fields[index].Typed = expected.Fields[index].Expected;
            }
            exercise.Fields[3].Typed = (ExerciseAnswers.Value(AnswerFormat.Number, expected.Fields[3].Expected)!.Value + 2).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var box = Descendants(exerciseView).OfType<TextBox>().Last();
            box.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(box)!, 0, Key.Enter) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            TestShell.Flush();

            Assert.AreEqual("3 réponses sur 4 justes.", exercise.Score);
            Assert.AreEqual("3 sur 4 justes à l'exercice", reviewPage.Review!.Answers, "la bande résume, le calendrier reste à vous");
            Assert.IsTrue(Named<StackPanel>(exerciseView, "CorrectionArea").IsVisible);
            Assert.AreEqual(4, exercise.Steps.Count);
            StringAssert.Contains(exercise.Steps[3].Spoken, "compte aussi le réseau et la diffusion", StringComparison.Ordinal);
            Assert.AreEqual(1, Descendants(exerciseView).OfType<StackPanel>().Count(panel => panel.Name == "Wrong" && panel.IsVisible), "le faux est écrit en toutes lettres");
            Assert.IsLessThanOrEqualTo(reviewView.SheetText.ActualWidth + 0.5, exerciseView.ActualWidth);
            Assert.AreEqual(width < ExerciseView.NarrowBelow + 64, exerciseView.IsNarrow, "à l'étroit, le champ passe sous son libellé");
            exerciseView.BringIntoView();
            TestShell.Flush();
            exerciseView.Capture($"33D-revision-{theme}-{width:0}");

            exercise.AnotherCommand.Execute(null);
            Assert.IsTrue(exercise.IsPractice);
            Assert.AreNotEqual(expected.StatementText, exercise.StatementText);
            Assert.IsTrue(exercise.Fields.All(field => field.Typed.Length == 0));
            exercise.CorrectCommand.Execute(null);
            Assert.AreEqual("3 sur 4 justes à l'exercice", reviewPage.Review.Answers, "« Un autre énoncé » ne compte pas");
        }
        finally
        {
            review.Close();
        }
    }

    private static ReviewMeasures Calibrated()
    {
        var day = new DateOnly(2026, 11, 28);
        static IEnumerable<RecallMark> Marks(DateOnly day, int count, bool forgotten, ReviewConfidence confidence) =>
            Enumerable.Range(0, count).Select(index => new RecallMark(day.AddDays(-(index % 30)), "J3", forgotten) { Confidence = confidence });
        MeasuredItem[] items =
        [
            new(MeasuredKind.Sheet, "a", "a", "Mitochondrie", "Biologie", [], true, true, [.. Marks(day, 107, false, ReviewConfidence.Sure), .. Marks(day, 9, true, ReviewConfidence.Sure)]),
            new(MeasuredKind.Definition, "b", "c", "OSPF", "Réseau", [], true, true, [new RecallMark(new DateOnly(2026, 11, 24), "J7", true) { Confidence = ReviewConfidence.Sure }, new RecallMark(day.AddDays(-50), "J3", true) { Confidence = ReviewConfidence.Sure }]),
            new(MeasuredKind.Sheet, "c", "c", "VLAN", "Réseau", [], true, true, [.. Marks(day, 26, false, ReviewConfidence.Hesitant), .. Marks(day, 18, true, ReviewConfidence.Hesitant)]),
        ];
        var history = new ReviewHistory(day, ["J1", "J3", "J7", "J14", "J30"], [.. items]);
        return new ReviewMeasures(history, []);
    }

    private static bool Tracked(ReadingVault vault, string text) =>
        System.IO.Directory.EnumerateFiles(vault.Root, "*.json", System.IO.SearchOption.AllDirectories).Any(file => System.IO.File.ReadAllText(file).Contains(text, StringComparison.Ordinal));

    private static (Window Window, PassagePage View, PassagePageViewModel Page) ShowPassage(ReadingVault vault, string id, ThemeKind theme, double width)
    {
        var page = new PassagePageViewModel(vault.App.Sheets, (kind, item, state) => new ReviewBarViewModel(vault.App.Reviews, vault.App.Reminders, vault.App.Sheets, vault.Time, kind, item, state), id, vault.SheetId, activeRecall: true, () => { }, _ => { });
        var view = new PassagePage { DataContext = page };
        var frame = new Border { Width = width, Height = 700, Child = view };
        frame.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Background");
        var window = Host(frame, theme);
        window.Resources.Add(new DataTemplateKey(typeof(ReviewBarViewModel)), new DataTemplate(typeof(ReviewBarViewModel)) { VisualTree = new FrameworkElementFactory(typeof(ReviewBar)) });
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        TestShell.Flush();
        return (window, view, page);
    }

    private static (Window Window, SheetPage View, SheetPageViewModel Page) ShowSheet(ReadingVault vault, ThemeKind theme, double width, bool revising = true)
    {
        var page = vault.Page(revising: revising, activeRecall: () => true);
        var view = new SheetPage { DataContext = page, Width = width, Height = 900 };
        view.SheetText.Clock = vault.Time;
        var frame = new Border { Child = view };
        frame.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Background");
        var window = Host(frame, theme);
        window.Resources.Add(new DataTemplateKey(typeof(ReviewBarViewModel)), new DataTemplate(typeof(ReviewBarViewModel)) { VisualTree = new FrameworkElementFactory(typeof(ReviewBar)) });
        page.LoadCommand.Execute(null);
        UiThread.Until(() => page.Reading is not null && !page.IsLoading && page.Review is not null);
        TestShell.Flush();
        return (window, view, page);
    }

    private static Window Host(FrameworkElement content, ThemeKind theme)
    {
        var design = new DesignResources(theme, reducedMotion: true);
        // Comme la fenêtre de l'application : le texte prend la couleur du thème.
        content.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "Kyf.Brush.Text");
        var window = new Window { ShowActivated = false, Left = -10000, Top = -10000, Width = 800, Height = 600, WindowStartupLocation = WindowStartupLocation.Manual, Content = new Canvas { Children = { content } } };
        window.Resources.MergedDictionaries.Add(design.Dictionary);
        window.Show();
        TestShell.Flush();
        return window;
    }

    private static void Capture(Window window, string name) => ((FrameworkElement)((Canvas)window.Content).Children[0]).Capture(name);

    /// <summary>Un clic, comme le lecteur d'écran le ferait : le bouton fait ce que fait sa commande.</summary>
    private static void Click(Button button)
    {
        ((System.Windows.Automation.Provider.IInvokeProvider)new System.Windows.Automation.Peers.ButtonAutomationPeer(button).GetPattern(System.Windows.Automation.Peers.PatternInterface.Invoke)!).Invoke();
        TestShell.Flush();
    }

    private static void Press(UIElement target, Key key) =>
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(target)!, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });

    private static void Type(UIElement target, string text) =>
        target.RaiseEvent(new TextCompositionEventArgs(Keyboard.PrimaryDevice, new TextComposition(InputManager.Current, target, text)) { RoutedEvent = TextCompositionManager.PreviewTextInputEvent });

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
