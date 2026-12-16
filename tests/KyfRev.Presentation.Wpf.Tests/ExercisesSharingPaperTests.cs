using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using KyfRev.Application.Model;
using KyfRev.DesignSystem;
using KyfRev.DesignSystem.Controls;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Domain.Exercises;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Reading;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 43, planches E à H : l'exercice et sa ligne d'action (« Corriger », puis « Recommencer » à sa place), la fenêtre
/// « Partager » (copier en un clic, les fichiers en cartes), le papier d'une fiche changé sans passer par Écrire, et les
/// Statistiques avant la première révision. Avec <c>KYFREV_CAPTURES</c> (un dossier), chaque essai y écrit ce qu'il a regardé.
/// </summary>
[TestClass]
public sealed class ExercisesSharingPaperTests
{
    private const string Network = "# Adressage IPv4\n\nLe masque dit où finit le réseau.\n\n## S'entraîner\n\n```exercice type=sous-reseau\nmasques: /24 à /30\nadresses: privées\n```\n";

    private static readonly DateOnly Today = new(2026, 10, 13);

    private static readonly string[] PaperEntries = ["Feuille sans fin", "A4", "A5", "A6", "Portrait", "Paysage"];

    private static readonly string[] Notebook = ["carnet"];

    [STATestMethod]
    [DataRow(ThemeKind.Light, 470d)]
    [DataRow(ThemeKind.Dark, 470d)]
    [DataRow(ThemeKind.Light, 900d)]
    [DataRow(ThemeKind.Dark, 900d)]
    [DataRow(ThemeKind.Light, 1200d)]
    [DataRow(ThemeKind.Dark, 1200d)]
    [DataRow(ThemeKind.Light, 2560d)]
    [DataRow(ThemeKind.Dark, 2560d)]
    public void Once_corrected_restart_takes_the_place_of_correct_and_the_correction_unfolds_below(ThemeKind theme, double width)
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Network, passage: false);
        var (window, view, page) = ShowSheet(vault, theme, width, revising: true);
        try
        {
            var exerciseView = view.SheetText.ExerciseViews.Single();
            var exercise = (ExerciseViewModel)exerciseView.DataContext;
            var correct = Named<Button>(exerciseView, "CorrectButton");
            var restart = Named<Button>(exerciseView, "RestartButton");
            var another = Named<Button>(exerciseView, "AnotherButton");
            var correction = Named<StackPanel>(exerciseView, "CorrectionArea");
            var row = Named<Grid>(exerciseView, "ActionRow");
            Assert.IsTrue(correct.IsVisible && !restart.IsVisible && !another.IsVisible, "avant : « Corriger » seul");
            Assert.IsFalse(correction.IsVisible);
            Assert.IsFalse(exercise.ShowsCorrection);
            var fields = Named<ItemsControl>(exerciseView, "FieldList");
            var place = correct.TranslatePoint(default, row);
            var gap = row.TranslatePoint(default, exerciseView).Y - fields.TranslatePoint(new Point(0, fields.ActualHeight), exerciseView).Y;
            exerciseView.BringIntoView();
            TestShell.Flush();
            exerciseView.Capture(Name("43E-avant", theme, width));

            exercise.Fields[0].Typed = exercise.Fields[0].Field.Expected;
            exercise.Fields[1].Typed = "0";
            Click(correct);

            Assert.IsTrue(exercise.IsCorrected && exercise.ShowsCorrection && !exercise.ShowsCorrect);
            Assert.IsTrue(!correct.IsVisible && restart.IsVisible && another.IsVisible, "après : « Recommencer » et « Un autre énoncé »");
            Assert.AreEqual(ExerciseText.Restart, restart.Content);
            var restartPlace = restart.TranslatePoint(default, row);
            Assert.AreEqual(place.X, restartPlace.X, 0.5, "« Recommencer » prend la place exacte de « Corriger »");
            Assert.AreEqual(place.Y, restartPlace.Y, 0.5);
            Assert.AreEqual(gap, row.TranslatePoint(default, exerciseView).Y - fields.TranslatePoint(new Point(0, fields.ActualHeight), exerciseView).Y, 0.5, "la ligne d'action reste juste sous les champs");
            Assert.IsTrue(correction.IsVisible, "la correction est dépliée");
            Assert.IsGreaterThan(row.TranslatePoint(default, exerciseView).Y + row.ActualHeight - 0.5, correction.TranslatePoint(default, exerciseView).Y, "sous la ligne d'action");
            Assert.AreSame(window.FindResource("Kyf.Brush.SurfaceAlt"), Named<Border>(exerciseView, "CorrectionBox").Background);
            var score = Named<TextBlock>(exerciseView, "Score");
            Assert.AreEqual(exercise.Score, score.Text);
            Assert.AreEqual(exerciseView.IsNarrow, score.TranslatePoint(default, row).Y > restartPlace.Y + restart.ActualHeight - 0.5, "le score à droite des boutons ; dessous à l'étroit");
            Assert.IsLessThanOrEqualTo(exerciseView.ActualWidth + 0.5, row.ActualWidth, "la ligne d'action tient dans la carte");
            Assert.IsLessThanOrEqualTo(view.SheetText.ActualWidth + 0.5, exerciseView.ActualWidth);

            // Une pastille par champ : juste en vert pâle, ce qui était attendu en ambre pâle, avec l'icône et le mot.
            var rights = Descendants(exerciseView).OfType<Border>().Where(border => border.Name == "Right" && border.IsVisible).ToList();
            var wrongs = Descendants(exerciseView).OfType<Border>().Where(border => border.Name == "Wrong" && border.IsVisible).ToList();
            Assert.AreEqual(1, rights.Count);
            Assert.AreEqual(exercise.Fields.Count - 1, wrongs.Count);
            Assert.AreSame(window.FindResource("Kyf.Brush.SuccessBackground"), rights[0].Background);
            Assert.AreSame(window.FindResource("Kyf.Brush.WarningBackground"), wrongs[0].Background);
            Assert.AreEqual(ExerciseText.Right, Descendants(rights[0]).OfType<TextBlock>().Last().Text);
            Assert.AreEqual(ExerciseText.ExpectedOf(exercise.Fields[1].Field.Expected), Descendants(wrongs[0]).OfType<TextBlock>().Last().Text);
            exerciseView.BringIntoView();
            TestShell.Flush();
            exerciseView.Capture(Name("43E-apres", theme, width));

            // « Recommencer » : le même énoncé, ses champs vides, la correction repliée ; la bande garde la première correction.
            var statement = exercise.StatementText;
            var answers = page.Review!.Answers;
            Click(restart);
            Assert.AreEqual(statement, exercise.StatementText, "le même énoncé");
            Assert.IsFalse(exercise.IsPractice, "c'est toujours celui du jour");
            Assert.IsTrue(exercise.Fields.All(field => field.Typed.Length == 0 && !field.IsCorrected));
            Assert.IsTrue(correct.IsVisible && !restart.IsVisible && !another.IsVisible);
            Assert.IsFalse(correction.IsVisible);
            Assert.AreEqual(place.X, correct.TranslatePoint(default, row).X, 0.5);
            exercise.CorrectCommand.Execute(null);
            Assert.AreEqual(answers, page.Review.Answers, "recommencer ne compte pas davantage");

            // « Un autre énoncé » reste à côté.
            Click(another);
            Assert.AreNotEqual(statement, exercise.StatementText);
            Assert.IsTrue(exercise.IsPractice && !exercise.IsCorrected);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void The_correction_slides_open_and_is_there_at_once_without_animations()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Network, passage: false);
        var (window, view, _) = ShowSheet(vault, ThemeKind.Light, 900, revising: true, reducedMotion: false);
        try
        {
            var exerciseView = view.SheetText.ExerciseViews.Single();
            var exercise = (ExerciseViewModel)exerciseView.DataContext;
            var correction = Named<StackPanel>(exerciseView, "CorrectionArea");
            Transitions.Skip = false;
            try
            {
                exercise.CorrectCommand.Execute(null);
                UiThread.AsSoonAs(() => correction.Clip is RectangleGeometry { HasAnimatedProperties: true });
                Assert.IsTrue(correction.IsVisible, "elle a pris sa place, et glisse depuis le haut");
                UiThread.Until(() => correction.Clip is null);
                Assert.AreEqual(1.0, correction.Opacity, 0.001);
            }
            finally
            {
                Transitions.Skip = true;
            }

            // Sans animation : repliée puis dépliée d'un coup.
            exercise.RestartCommand.Execute(null);
            TestShell.Flush();
            Assert.IsFalse(correction.IsVisible);
            exercise.CorrectCommand.Execute(null);
            TestShell.Flush();
            Assert.IsTrue(correction.IsVisible);
            Assert.IsNull(correction.Clip);
        }
        finally
        {
            window.Close();
        }
    }

    [TestMethod]
    public void Restarting_empties_the_fields_of_the_same_statement_and_counts_no_more()
    {
        var block = ExerciseBlock.Parse("type=binaire", string.Empty);
        var exercise = new ExerciseViewModel(block, "f#0", Today) { IsRevising = true };
        var corrections = 0;
        exercise.Corrected = _ => corrections++;
        var statement = exercise.StatementText;
        Assert.IsTrue(exercise.ShowsCorrect && !exercise.ShowsCorrection);
        exercise.Fields[0].Typed = exercise.Fields[0].Field.Expected;

        exercise.CorrectCommand.Execute(null);
        Assert.IsTrue(exercise.IsCorrected && exercise.ShowsCorrection && !exercise.ShowsCorrect);
        Assert.AreEqual(1, corrections);

        exercise.RestartCommand.Execute(null);
        Assert.AreEqual(statement, exercise.StatementText);
        Assert.AreEqual(0, exercise.Variant);
        Assert.IsTrue(exercise.Fields.All(field => field.Typed.Length == 0 && field.Result is null));
        Assert.IsTrue(exercise.ShowsCorrect && !exercise.ShowsCorrection);
        Assert.AreEqual(string.Empty, exercise.Score);
        Assert.IsNotNull(exercise.FirstCorrection, "la première correction reste celle de la bande");

        exercise.CorrectCommand.Execute(null);
        Assert.AreEqual(1, corrections, "la seconde correction du même énoncé ne compte pas");

        // En lecture, après « Essayer » : la correction ne se montre que si les champs sont là.
        exercise.IsRevising = false;
        Assert.IsFalse(exercise.ShowsCorrection);
        exercise.TryCommand.Execute(null);
        exercise.CorrectCommand.Execute(null);
        Assert.IsTrue(exercise.ShowsCorrection);
        exercise.RestartCommand.Execute(null);
        Assert.IsTrue(exercise.IsTrying && exercise.ShowsCorrect);
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light, 470d)]
    [DataRow(ThemeKind.Dark, 470d)]
    [DataRow(ThemeKind.Light, 900d)]
    [DataRow(ThemeKind.Dark, 900d)]
    [DataRow(ThemeKind.Light, 1200d)]
    [DataRow(ThemeKind.Dark, 1200d)]
    [DataRow(ThemeKind.Light, 2560d)]
    [DataRow(ThemeKind.Dark, 2560d)]
    public void Sharing_copies_in_one_click_and_offers_the_files_as_tiles(ThemeKind theme, double width)
    {
        using var ui = new UiThread();
        using var scene = new SharingScene();
        var host = new SheetSharingDialogs { DataContext = scene.Sharing, Width = width, Height = 760 };
        var window = Host(host, theme);
        try
        {
            scene.Open();
            TestShell.Flush();
            var dialog = Named<Dialog>(window, "ShareDialog");
            Assert.IsTrue(dialog.IsOpen);
            Assert.AreEqual(SharingText.ActionSave, dialog.PrimaryButtonText, "le bouton du bas enregistre toujours un fichier");
            host.UpdateLayout();
            TestShell.Flush();

            // « Copier la fiche », en tête, avec son propre bouton.
            var copy = Named<Button>(window, "CopyButton");
            var band = Named<Border>(window, "CopyBand");
            var formats = Named<ListBox>(window, "Formats");
            Assert.IsTrue(copy.IsVisible);
            Assert.AreEqual(SharingText.ActionCopy, copy.Content);
            Assert.AreEqual("Copier la fiche", Named<TextBlock>(window, "CopyTitle").Text);
            Assert.AreEqual("Ou en faire un fichier", Named<TextBlock>(window, "FileLegend").Text);
            Assert.AreSame(window.FindResource("Kyf.Brush.NavigationActiveBackground"), band.Background);
            Assert.IsLessThan(formats.TranslatePoint(default, host).Y, band.TranslatePoint(default, host).Y, "au-dessus des cartes");

            // Les cinq fichiers en cartes : deux colonnes, une seule à l'étroit ; la choisie a le fond et le contour de la sélection.
            Assert.AreEqual(5, formats.Items.Count);
            Assert.IsFalse(scene.Sharing.Choices.Any(choice => choice.Kind == ShareKind.Clipboard), "copier n'est plus un format à cocher");
            Assert.AreEqual(width <= 470 ? 1 : 2, host.TileColumns);
            var tiles = scene.Sharing.Choices.Select(choice => (ListBoxItem)formats.ItemContainerGenerator.ContainerFromItem(choice)).ToList();
            Assert.IsTrue(tiles.All(tile => tile.IsVisible));
            var first = tiles[0].TranslatePoint(default, host);
            var second = tiles[1].TranslatePoint(default, host);
            Assert.AreEqual(host.TileColumns == 2, Math.Abs(first.Y - second.Y) < 0.5, "côte à côte sur deux colonnes, l'une sous l'autre sur une");
            Assert.IsTrue(tiles[0].IsSelected, "la page web est choisie d'abord");
            var chosen = Descendants(tiles[0]).OfType<Border>().First(border => border.Name == "Tile");
            var other = Descendants(tiles[1]).OfType<Border>().First(border => border.Name == "Tile");
            Assert.AreSame(window.FindResource("Kyf.Brush.Primary"), chosen.BorderBrush);
            Assert.AreEqual(new Thickness(2), chosen.BorderThickness);
            Assert.AreEqual(new Thickness(1), other.BorderThickness);
            Assert.AreEqual(chosen.BorderThickness.Left + chosen.Padding.Left, other.BorderThickness.Left + other.Padding.Left, "le texte ne bouge pas quand le contour épaissit");
            Assert.AreEqual("Page web", scene.Sharing.Choices[0].Name);
            Assert.AreEqual(".html", scene.Sharing.Choices[0].Extension);
            Assert.IsTrue(Descendants(tiles[0]).OfType<TextBlock>().Any(text => text.Text == ".html"));
            Assert.IsTrue(tiles.All(tile => tile.TranslatePoint(new Point(tile.ActualWidth, 0), dialog).X <= dialog.ActualWidth + 0.5), "aucune carte ne sort de la fenêtre");
            host.Capture(Name("43F-partager", theme, width));

            tiles[1].IsSelected = true;
            TestShell.Flush();
            Assert.AreEqual(ShareKind.Pdf, scene.Sharing.Selected!.Kind);
            Assert.IsFalse(scene.Sharing.Choices[0].IsChecked);
            Assert.IsFalse(tiles[0].IsSelected);

            // Un clic copie, la fenêtre se ferme, la pastille le dit.
            Click(copy);
            UiThread.Until(() => scene.Sharing.HasCopied);
            TestShell.Flush();
            Assert.AreEqual(1, scene.Copies.Count);
            Assert.IsEmpty(scene.Vaults.Picker.Titles);
            Assert.IsFalse(scene.Sharing.IsSharing);
            Assert.IsFalse(dialog.IsOpen);
            Assert.AreEqual("Fiche copiée : collez-la où vous voulez (Ctrl+V).", scene.Sharing.Copied);
            var copied = Named<Notification>(window, "CopiedMessage");
            Assert.IsTrue(copied.IsOpen);
            Assert.AreEqual(scene.Sharing.Copied, copied.Message);
            host.Capture(Name("43F-copiee", theme, width));
            scene.Sharing.DismissCopiedCommand.Execute(null);
            TestShell.Flush();
            Assert.IsFalse(scene.Sharing.HasCopied);
            Assert.IsFalse(copied.IsOpen);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_copy_that_fails_is_said_in_the_window_which_stays_open()
    {
        using var ui = new UiThread();
        using var scene = new SharingScene(encrypted: true) { CopyFails = true };
        var host = new SheetSharingDialogs { DataContext = scene.Sharing, Width = 900, Height = 760 };
        var window = Host(host, ThemeKind.Light);
        try
        {
            // Rien n'est ouvert : le bouton ne fait rien.
            scene.Sharing.CopyCommand.Execute(null);
            Assert.IsFalse(scene.Sharing.IsBusy);

            scene.Open();
            TestShell.Flush();
            Assert.IsTrue(Named<Notification>(window, "ClearWarning").IsOpen, "coffre chiffré : l'avertissement reste en tête");
            var running = scene.Sharing.CopyCommand.ExecuteAsync(null);
            UiThread.Until(() => running.IsCompleted);
            running.GetAwaiter().GetResult();
            TestShell.Flush();

            Assert.AreEqual(SharingText.CopyFailed, scene.Sharing.Error);
            Assert.IsTrue(scene.Sharing.IsSharing);
            Assert.IsTrue(Named<Dialog>(window, "ShareDialog").IsOpen);
            Assert.IsFalse(scene.Sharing.HasCopied);
            Assert.IsNull(scene.Sharing.Message);
            Assert.IsFalse(scene.Sharing.IsBusy);

            // Une nouvelle fenêtre, puis l'oubli du coffre : plus de pastille.
            scene.Sharing.Forget();
            Assert.IsFalse(scene.Sharing.HasCopied);
        }
        finally
        {
            window.Close();
        }
    }

    [TestMethod]
    public void The_paper_chosen_while_reading_is_kept_for_this_sheet_only()
    {
        var saved = new List<(PageLayout Layout, bool ForAll)>();
        var setup = new PageSetupViewModel(new PageLayout(PageFormat.A4), forAll: true, save: (layout, forAll) => saved.Add((layout, forAll)));
        Assert.AreEqual("A4 portrait", setup.PaperLabel);
        Assert.AreEqual(setup.Status, setup.PaperChoiceLabel);
        Assert.IsTrue(setup.ShowsPaperChoice);

        // Le réglage en cours, choisi de nouveau : rien ne s'écrit.
        setup.SetSheetFormatCommand.Execute("A4");
        setup.SetSheetOrientationCommand.Execute("portrait");
        Assert.IsEmpty(saved);
        Assert.IsTrue(setup.AppliesToAll);

        setup.Pages = 4;
        setup.SetSheetFormatCommand.Execute("A5");
        Assert.IsTrue(setup.IsA5 && setup.AppliesToSheet, "la fiche porte désormais sa mise en page");
        Assert.AreEqual(0, setup.Pages, "une autre feuille : les pages sont à recompter");
        Assert.AreEqual((PageFormat.A5, false), (saved.Single().Layout.Format, saved.Single().ForAll));
        Assert.AreEqual("A5 portrait", setup.PaperLabel);

        setup.SetSheetOrientationCommand.Execute("landscape");
        Assert.IsTrue(setup.IsLandscape);
        Assert.AreEqual("A5 paysage", setup.PaperLabel);
        Assert.AreEqual(2, saved.Count);
        Assert.IsFalse(saved[1].ForAll);

        // Un format inconnu n'est rien ; une feuille sans fin n'a pas de sens.
        setup.SetSheetFormatCommand.Execute("B4");
        setup.SetSheetFormatCommand.Execute(null);
        Assert.AreEqual(2, saved.Count);
        setup.SetSheetFormatCommand.Execute("Endless");
        Assert.IsTrue(setup.IsEndless);
        Assert.AreEqual("Feuille sans fin", setup.PaperLabel);
        Assert.AreEqual("Feuille sans fin", setup.PaperChoiceLabel);
        setup.SetSheetOrientationCommand.Execute("portrait");
        Assert.AreEqual(3, saved.Count, "le sens ne se règle pas sur une feuille sans fin");

        setup.IsCompactStatus = true;
        Assert.IsFalse(setup.ShowsPaperChoice, "à l'étroit, le choix passe sous « ⋯ »");
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light, 470d)]
    [DataRow(ThemeKind.Dark, 470d)]
    [DataRow(ThemeKind.Light, 900d)]
    [DataRow(ThemeKind.Dark, 900d)]
    [DataRow(ThemeKind.Light, 1200d)]
    [DataRow(ThemeKind.Dark, 1200d)]
    [DataRow(ThemeKind.Light, 2560d)]
    [DataRow(ThemeKind.Dark, 2560d)]
    public void While_reading_the_paper_is_chosen_from_the_status_line_or_from_the_more_menu(ThemeKind theme, double width)
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault("Un paragraphe avec un **mot** à retenir.\n", passage: true);
        var saved = new List<(PageLayout Layout, bool ForAll)>();
        var setup = new PageSetupViewModel(new PageLayout(PageFormat.A4), forAll: true, save: (layout, forAll) => saved.Add((layout, forAll)));
        var (window, view, page) = ShowSheet(vault, theme, width, revising: false, pageSetup: setup, sharing: Sharing(vault));
        try
        {
            // Les mêmes choix sous « ⋯ » et sous la fiche : le format, un filet, le sens.
            var more = Named<Button>(view, "HeaderMoreButton");
            more.ContextMenu!.PlacementTarget = more;
            var item = more.ContextMenu.Items.OfType<MenuItem>().Single(entry => entry.Name == "PaperItem");
            Assert.AreEqual("Papier", item.Header);
            foreach (var items in new[] { item.Items, view.PaperChoices.Items })
            {
                CollectionAssert.AreEqual(PaperEntries, items.OfType<MenuItem>().Select(choice => (string)choice.Header).ToList());
                Assert.IsInstanceOfType<Separator>(items[4]);
            }

            var status = Named<TextBlock>(view, "PageStatus");
            var button = Named<Button>(view, "PaperChoiceButton");
            Assert.IsFalse(status.IsVisible, "en Lire, la ligne d'état est un bouton");
            Assert.AreEqual(!setup.IsCompactStatus, button.IsVisible);
            if (button.IsVisible)
            {
                Assert.AreEqual(setup.PaperChoiceLabel, Named<TextBlock>(view, "PaperChoiceLabel").Text);
                Assert.IsLessThanOrEqualTo(view.ActualWidth + 0.5, button.TranslatePoint(new Point(button.ActualWidth, 0), view).X, "le bouton tient dans la page");
            }
            if (page.IsCompactHeader)
            {
                Assert.IsTrue(Named<Button>(view, "HeaderMoreButton").IsVisible, "en-tête étroit : « ⋯ » porte le papier");
            }
            Assert.IsTrue(button.IsVisible || page.IsCompactHeader, "le papier est toujours à portée, sous la fiche ou sous « ⋯ »");

            // Le menu de la ligne d'état s'ouvre au-dessus d'elle, sur les données de la page.
            view.PaperChoices.PlacementTarget = button;
            view.PaperChoices.IsOpen = true;
            TestShell.Flush();
            var choices = view.PaperChoices.Items.OfType<MenuItem>().ToList();
            Assert.AreSame(page, view.PaperChoices.DataContext);
            Assert.IsTrue(choices[1].IsChecked && !choices[2].IsChecked, "A4 est coché");
            Assert.IsTrue(choices[4].IsChecked && !choices[5].IsChecked, "portrait est coché");
            Assert.IsFalse(choices[1].IsCheckable, "un choix ne se décoche pas d'un clic");
            view.PaperChoices.Capture(Name("43G-menu", theme, width));

            choices[2].Command.Execute(choices[2].CommandParameter);
            TestShell.Flush();
            Assert.IsTrue(setup.IsA5 && setup.AppliesToSheet);
            Assert.AreEqual((PageFormat.A5, false), (saved.Single().Layout.Format, saved.Single().ForAll));
            Assert.IsTrue(choices[2].IsChecked && !choices[1].IsChecked);
            choices[5].Command.Execute(choices[5].CommandParameter);
            TestShell.Flush();
            Assert.IsTrue(setup.IsLandscape && choices[5].IsChecked);
            Assert.AreEqual("A5 paysage", item.InputGestureText);

            // Sans fin : le sens se grise, et le bouton le dit encore, pour pouvoir revenir.
            choices[0].Command.Execute(choices[0].CommandParameter);
            TestShell.Flush();
            Assert.IsTrue(setup.IsEndless);
            Assert.IsFalse(choices[4].IsEnabled || choices[5].IsEnabled);
            Assert.AreEqual("Feuille sans fin", item.InputGestureText);
            if (button.IsVisible)
            {
                Assert.AreEqual("Feuille sans fin", Named<TextBlock>(view, "PaperChoiceLabel").Text);
            }
            view.PaperChoices.IsOpen = false;
            TestShell.Flush();
            ((FrameworkElement)view.Parent).Capture(Name("43G-lire", theme, width));

            // En Écrire, la feuille se règle dans le ruban : la ligne redevient un texte.
            choices[1].Command.Execute(choices[1].CommandParameter);
            page.StartWritingCommand.Execute(null);
            UiThread.Until(() => page.IsWriting);
            TestShell.Flush();
            Assert.IsFalse(button.IsVisible);
            Assert.AreEqual(setup.ShowsStatus, status.IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void While_revising_the_zoom_pane_opens_the_same_paper_choice(ThemeKind theme)
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault("Un paragraphe avec un **mot** à retenir.\n", passage: true);
        var setup = new PageSetupViewModel(new PageLayout(PageFormat.A4));
        var (window, view, _) = ShowSheet(vault, theme, 1200, revising: true, pageSetup: setup);
        try
        {
            var opener = Named<Button>(view, "HeaderMoreButton");
            view.OpenZoomFlyout(opener);
            TestShell.Flush();
            Assert.IsTrue(view.ZoomPane.IsOpen);
            var content = (FrameworkElement)view.ZoomPane.Child;
            content.UpdateLayout();
            var paper = Named<Button>(content, "FlyoutPaperChoice");
            Assert.IsTrue(Descendants(paper).OfType<TextBlock>().Any(text => text.Text == "Papier"));
            Assert.IsTrue(Descendants(paper).OfType<TextBlock>().Any(text => text.Text == "A4 portrait"));
            content.Capture(Name("43G-volet", theme, 1200));

            paper.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            TestShell.Flush();
            Assert.IsFalse(view.ZoomPane.IsOpen, "le volet se ferme");
            Assert.IsTrue(view.PaperChoices.IsOpen, "le choix du papier s'ouvre");
            Assert.AreSame(opener, view.PaperChoices.PlacementTarget, "au-dessus de ce qui avait ouvert le volet");
            Assert.AreEqual(PlacementMode.Top, view.PaperChoices.Placement);
            view.PaperChoices.IsOpen = false;
        }
        finally
        {
            window.Close();
        }
    }

    [TestMethod]
    public async Task Before_any_review_statistics_say_what_to_do_instead_of_zeros()
    {
        using var vaults = new TestVaults(AppMode.Development);
        var page = new StatisticsPageViewModel(vaults.App.Reminders);
        var opened = new List<string>();
        page.OpenToday = () => opened.Add("aujourd'hui");
        page.OpenNotebook = () => opened.Add("carnet");
        Assert.IsFalse(page.IsEmpty || page.HasFigures);
        Assert.IsTrue(page.ShowsSummary);

        page.Show(Empty());
        Assert.IsTrue(page.IsEmpty && page.IsLoaded && !page.HasFigures && !page.ShowsSummary);
        Assert.AreEqual("Ouvrir le carnet", page.EmptyActionLabel, "rien à réviser : vers le carnet");
        page.EmptyActionCommand.Execute(null);
        CollectionAssert.AreEqual(Notebook, opened);

        // Dès la première révision validée, la page revient telle quelle.
        page.Show(Empty() with { FirstActivity = Today, Reviews = 1 });
        Assert.IsTrue(!page.IsEmpty && page.HasFigures && page.ShowsSummary);

        // Dans un coffre : une fiche neuve est à réviser aujourd'hui, le bouton y mène.
        var root = vaults.PathOf("Coffre");
        Assert.AreEqual(root, vaults.App.Vaults.Create(root).Vault);
        await page.RefreshCommand.ExecuteAsync(null);
        Assert.IsTrue(page.IsEmpty);
        Assert.IsFalse(page.HasDueToday);
        Assert.IsTrue(vaults.App.Sheets.Create("Biologie", "Mitose", null).Succeeded);
        await page.RefreshCommand.ExecuteAsync(null);
        var due = vaults.App.Reminders.Dashboard().Value;
        Assert.AreEqual(due.Overdue.Length + due.Today.Length + due.Reminders.Length > 0, page.HasDueToday);
        Assert.AreEqual(page.HasDueToday ? "Voir les révisions du jour" : "Ouvrir le carnet", page.EmptyActionLabel);
        opened.Clear();
        page.EmptyActionCommand.Execute(null);
        Assert.AreEqual(page.HasDueToday ? "aujourd'hui" : "carnet", opened.Single());

        page.Forget();
        Assert.IsFalse(page.IsEmpty || page.HasDueToday);
        page.PageWidth = 470;
        Assert.AreEqual(1, page.SoonColumns);
        page.PageWidth = 900;
        Assert.AreEqual(3, page.SoonColumns);
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light, 470d)]
    [DataRow(ThemeKind.Dark, 470d)]
    [DataRow(ThemeKind.Light, 900d)]
    [DataRow(ThemeKind.Dark, 900d)]
    [DataRow(ThemeKind.Light, 1200d)]
    [DataRow(ThemeKind.Dark, 1200d)]
    [DataRow(ThemeKind.Light, 2560d)]
    [DataRow(ThemeKind.Dark, 2560d)]
    public void The_empty_statistics_page_shows_one_action_and_what_will_come(ThemeKind theme, double width)
    {
        using var ui = new UiThread();
        using var vaults = new TestVaults(AppMode.Development);
        var page = new StatisticsPageViewModel(vaults.App.Reminders);
        var opened = 0;
        page.OpenNotebook = () => opened++;
        page.Show(Empty());
        var view = new StatisticsPage { DataContext = page, Width = width, Height = 540 };
        var frame = new Border { Child = view };
        frame.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Background");
        var window = Host(frame, theme);
        try
        {
            view.UpdateLayout();
            TestShell.Flush();
            var area = Named<StackPanel>(view, "EmptyArea");
            var empty = Named<EmptyState>(view, "Empty");
            Assert.IsTrue(area.IsVisible && empty.IsVisible);
            Assert.AreEqual("Vos statistiques commencent à la première révision", empty.Title);
            Assert.IsFalse(Named<StackPanel>(view, "Figures").IsVisible, "ni cartes à zéro, ni calendrier gris");
            Assert.IsFalse(Named<TextBlock>(view, "Summary").IsVisible);
            Assert.IsTrue(Named<TextBlock>(view, "Heading").IsVisible);

            var action = Named<Button>(view, "EmptyActionButton");
            Assert.AreEqual("Ouvrir le carnet", action.Content);
            Click(action);
            Assert.AreEqual(1, opened);

            // Trois repères, sans faux chiffres : côte à côte, ou l'un sous l'autre à l'étroit.
            var soon = Named<UniformGrid>(view, "Soon");
            var marks = soon.Children.OfType<Border>().ToList();
            Assert.AreEqual(3, marks.Count);
            Assert.AreEqual(width < StatisticsPageViewModel.SoonBesideMinimum ? 1 : 3, soon.Columns);
            Assert.IsTrue(marks.All(mark => ReferenceEquals(mark.Background, window.FindResource("Kyf.Brush.SurfaceAlt"))));
            Assert.IsFalse(Descendants(soon).OfType<TextBlock>().Any(text => text.Text.Any(char.IsDigit) && !text.Text.Contains("J1", StringComparison.Ordinal) && !text.Text.Contains("52", StringComparison.Ordinal)), "aucun chiffre inventé");
            Assert.IsTrue(marks.All(mark => mark.TranslatePoint(new Point(mark.ActualWidth, 0), view).X <= view.ActualWidth + 0.5), "rien ne sort de la page");
            Assert.AreEqual(ScrollBarVisibility.Disabled, Named<ScrollViewer>(view, "Scroller").HorizontalScrollBarVisibility);
            frame.Capture(Name("43H-vide", theme, width));

            // La première révision : la page d'avant revient.
            page.Show(Empty() with { FirstActivity = Today, Reviews = 1, Activity = [new ActivityDay(Today, 1, 0, 0)] });
            TestShell.Flush();
            Assert.IsFalse(area.IsVisible);
            Assert.IsTrue(Named<StackPanel>(view, "Figures").IsVisible);
            Assert.IsTrue(Named<TextBlock>(view, "Summary").IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    private static Statistics Empty() => new(
        Today, Today.AddYears(-1), [], null, 0, 0, 0, 0, 0, 0, 0, null, 0, 0, 0, 0, 0, null,
        [.. Enumerable.Range(0, 12).Select(n => new MonthStatistics(new DateOnly(2025, 11, 1).AddMonths(n).ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture), 0, 0))],
        []);

    private static string Name(string what, ThemeKind theme, double width) =>
        FormattableString.Invariant($"{what}-{width:0}-{(theme == ThemeKind.Dark ? "sombre" : "clair")}");

    private static SheetSharingViewModel Sharing(ReadingVault vault) =>
        new(vault.App.Sheets, vault.App.Templates, vault.App.Vaults, new FakePicker(), new SharedSheetPictures(null), new FakePrinter(), TimeProvider.System);

    private static (Window Window, SheetPage View, SheetPageViewModel Page) ShowSheet(
        ReadingVault vault, ThemeKind theme, double width, bool revising, PageSetupViewModel? pageSetup = null, SheetSharingViewModel? sharing = null, bool reducedMotion = true)
    {
        var page = vault.Page(revising: revising, activeRecall: () => true, sharing: sharing, pageSetup: pageSetup);
        var view = new SheetPage { DataContext = page, Width = width, Height = 900 };
        view.SheetText.Clock = vault.Time;
        var frame = new Border { Child = view };
        frame.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Background");
        var window = Host(frame, theme, reducedMotion);
        window.Resources.Add(new DataTemplateKey(typeof(ReviewBarViewModel)), new DataTemplate(typeof(ReviewBarViewModel)) { VisualTree = new FrameworkElementFactory(typeof(ReviewBar)) });
        page.LoadCommand.Execute(null);
        UiThread.Until(() => page.Reading is not null && !page.IsLoading && !page.IsSettling && (!revising || page.Review is not null));
        for (var pass = 0; pass < 4; pass++)
        {
            TestShell.Flush();
            view.UpdateLayout();
        }
        return (window, view, page);
    }

    private static Window Host(FrameworkElement content, ThemeKind theme, bool reducedMotion = true)
    {
        var design = new DesignResources(theme, reducedMotion);
        // Comme la fenêtre de l'application : le texte prend la couleur du thème.
        content.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "Kyf.Brush.Text");
        var window = new Window { ShowActivated = false, Left = -10000, Top = -10000, Width = 800, Height = 600, WindowStartupLocation = WindowStartupLocation.Manual, Content = new Canvas { Children = { content } } };
        window.Resources.MergedDictionaries.Add(design.Dictionary);
        window.Show();
        TestShell.Flush();
        return window;
    }

    /// <summary>Un clic, comme le lecteur d'écran le ferait : le bouton fait ce que fait sa commande.</summary>
    private static void Click(Button button)
    {
        ((System.Windows.Automation.Provider.IInvokeProvider)new System.Windows.Automation.Peers.ButtonAutomationPeer(button).GetPattern(System.Windows.Automation.Peers.PatternInterface.Invoke)!).Invoke();
        TestShell.Flush();
    }

    private static T Named<T>(DependencyObject root, string name)
        where T : FrameworkElement =>
        Descendants(root).Prepend(root).OfType<T>().First(element => element.Name == name);

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            yield return child;
            foreach (var descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }
}
