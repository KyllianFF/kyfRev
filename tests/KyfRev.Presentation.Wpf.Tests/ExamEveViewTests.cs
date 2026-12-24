using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KyfRev.Application.Model;
using KyfRev.Application.Modules;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// La veille d'un examen, dans les vues : la bande de la fiche (large et étroite, dans les trois thèmes), le menu d'une ligne
/// d'Aujourd'hui et la charge à venir. Avec <c>KYFREV_CAPTURES</c> (un dossier), chaque essai y écrit l'image qu'il a regardée.
/// </summary>
[TestClass]
public sealed class ExamEveViewTests
{
    private static readonly string[] RestartOnly = ["Restart"];
    private static readonly string[] CycleActions = ["Suspend", "MakeNote", "Archive"];

    [STATestMethod]
    [DataRow(ThemePreference.Light, 1100.0)]
    [DataRow(ThemePreference.Light, 470.0)]
    [DataRow(ThemePreference.Dark, 1100.0)]
    [DataRow(ThemePreference.Dark, 470.0)]
    [DataRow(ThemePreference.Slate, 1100.0)]
    [DataRow(ThemePreference.Slate, 470.0)]
    public void The_bar_of_the_eve_validates_and_offers_nothing_that_touches_the_cycle(ThemePreference theme, double width)
    {
        using var ui = new UiThread();
        using var vault = new EveVault();
        vault.GoTo(EveVault.Eve);
        var test = new TestShell();
        test.Appearance.Preference = theme;
        var page = vault.SheetPage();
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var window = Show(test, page, width);
        try
        {
            var narrow = width < ReviewBar.NarrowBand;
            var validate = Named<Button>(window, "ValidateButton");
            Assert.IsTrue(validate.IsVisible);
            Assert.AreEqual("Valider la révision", AutomationProperties.GetName(validate));
            Assert.AreEqual(narrow ? "Valider" : "Valider la révision", Descendants(validate).OfType<TextBlock>().Single(text => text.IsVisible && text.Name.StartsWith("Validate", StringComparison.Ordinal)).Text);
            var forgot = Named<Button>(window, "ForgotButton");
            Assert.IsTrue(forgot.IsVisible);
            Assert.AreEqual(ReviewText.EveForgotHelp, forgot.ToolTip);
            Assert.AreEqual(ReviewText.EveForgotHelp, AutomationProperties.GetHelpText(forgot));
            Assert.AreEqual(!narrow, Named<TextBlock>(window, "Status").IsVisible);
            Assert.AreEqual("Veille d'examen", Named<TextBlock>(window, "Status").Text);
            Assert.AreEqual("prévue aujourd'hui · Concours blanc", Named<TextBlock>(window, "Due").Text);
            Assert.AreEqual(narrow, Named<Button>(window, "StepsToggle").IsVisible);
            Assert.IsFalse(Named<TextBlock>(window, "ArchivedStatus").IsVisible);
            Assert.IsFalse(Named<Button>(window, "RestartArchived").IsVisible);
            Assert.IsLessThanOrEqualTo(window.ActualWidth, validate.TranslatePoint(new Point(validate.ActualWidth, 0), window).X, "les boutons tiennent dans la fenêtre");
            Capture(window, $"veille-bande-{theme}-{width:0}");
            if (!narrow)
            {
                StepsReadInFull(window);
            }

            // Ni « Reporter », ni ce qui toucherait au cycle ; recommencer à J0 reste possible.
            Assert.IsFalse(Named<Button>(window, "PostponeButton").IsVisible);
            CollectionAssert.AreEqual(RestartOnly, ShownInMore(window));

            // Faite, la bande redit que la fiche est archivée.
            var bar = page.Review!;
            bar.ValidateCommand.Execute(null);
            UiThread.Until(() => bar.HasMessage && !bar.IsBusy);
            TestShell.Flush();
            Assert.IsFalse(validate.IsVisible);
            Assert.IsTrue(Named<TextBlock>(window, "ArchivedStatus").IsVisible);
            var restart = Named<Button>(window, "RestartArchived");
            Assert.IsTrue(restart.IsVisible);

            // Elle est là où était « Valider » : le second clic d'un double-clic n'y fait rien, un clic seul y appuie.
            Assert.IsTrue(Press(restart, clicks: 2).Handled);
            Assert.IsFalse(Press(restart, clicks: 1).Handled);
            Assert.IsTrue(bar.IsArchived);

            // Remise en révision, elle retrouve « Reporter » et le reste.
            bar.RestartArchivedCommand.Execute(null);
            UiThread.Until(() => bar.IsActive && !bar.IsBusy);
            TestShell.Flush();
            Assert.AreEqual(!narrow, Named<Button>(window, "PostponeButton").IsVisible);
            CollectionAssert.IsSubsetOf(CycleActions, ShownInMore(window));
            Assert.AreEqual(narrow, ShownInMore(window).Contains("PostponeInMore"));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// Taille du texte agrandie : le dernier libellé prend la place qu'il lui faut, sans toucher ses voisins.
    /// </summary>
    [STATestMethod]
    [DataRow(1.25)]
    [DataRow(1.5)]
    public void The_steps_read_in_full_with_a_larger_text(double scale)
    {
        using var ui = new UiThread();
        using var vault = new EveVault();
        vault.GoTo(EveVault.Eve);
        var page = vault.SheetPage();
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var window = Show(new TestShell(), page, 1100);
        try
        {
            window.Resources["Kyf.FontSize.Caption"] = (double)window.FindResource("Kyf.FontSize.Caption") * scale;
            TestShell.Flush();
            window.UpdateLayout();
            StepsReadInFull(window, larger: true);
            Capture(window, FormattableString.Invariant($"veille-bande-texte-{scale * 100:0}"));
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    [DataRow(1100.0)]
    [DataRow(800.0)]
    public void Revising_on_the_eve_shows_its_steps_and_its_buttons(double width)
    {
        using var ui = new UiThread();
        using var vault = new EveVault();
        vault.GoTo(EveVault.Eve);
        var test = new TestShell();
        test.Appearance.Preference = ThemePreference.Slate;
        var page = vault.SheetPage();
        page.RevisesIfDue = true;
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var window = Show(test, page, width);
        try
        {
            Assert.IsTrue(page.IsRevising);
            Capture(window, FormattableString.Invariant($"veille-reviser-{width:0}"));
            StepsReadInFull(window);
            var status = Named<TextBlock>(window, "Status");
            Assert.IsTrue(status.IsVisible);
            Assert.AreEqual("prévue aujourd'hui · Concours blanc", Named<TextBlock>(window, "Due").ToolTip, "coupé, le nom de l'examen se lit au survol");
            var validate = Named<Button>(window, "ValidateButton");
            Assert.IsLessThanOrEqualTo(window.ActualWidth, validate.TranslatePoint(new Point(validate.ActualWidth, 0), window).X, "les boutons tiennent dans la fenêtre");
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>En séance, la suite prend la place de « Valider », la veille d'un examen comme après J30.</summary>
    [STATestMethod]
    [DataRow(true, 1100.0)]
    [DataRow(true, 800.0)]
    [DataRow(false, 1100.0)]
    [DataRow(false, 800.0)]
    public void In_a_session_the_next_sheet_takes_the_place_of_validate(bool eve, double width)
    {
        using var ui = new UiThread();
        using var vault = new EveVault();
        if (eve)
        {
            vault.GoTo(EveVault.Eve);
        }
        else
        {
            var reached = vault.BarAtLastStepAsync();
            UiThread.Until(() => reached.IsCompleted);
        }
        var starting = vault.SessionAsync();
        UiThread.Until(() => starting.IsCompleted);
        var (session, first) = starting.GetAwaiter().GetResult();
        var test = new TestShell();
        test.Appearance.Preference = ThemePreference.Slate;
        var window = Show(test, session, width);
        try
        {
            var name = eve ? "veille" : "j30";
            Capture(window, FormattableString.Invariant($"{name}-seance-{width:0}-avant"));
            StepsReadInFull(window);
            var bar = first.Review!;
            var slot = Named<Grid>(window, "ValidateSlot");
            var band = Named<Border>(Descendants(window).OfType<ReviewBar>().Single(view => view.IsVisible), "Bar");
            var layout = Named<AdaptiveRow>(band, "Layout");
            var before = (Height: band.ActualHeight, Top: band.TranslatePoint(default, window).Y, Slot: slot.TranslatePoint(default, window), layout.IsStacked);
            var clicked = slot.TranslatePoint(new Point(slot.ActualWidth / 2, slot.ActualHeight / 2), window);

            bar.ValidateCommand.Execute(null);
            UiThread.Until(() => session.IsAdvancing && !bar.IsBusy);
            TestShell.Flush();
            window.UpdateLayout();
            Capture(window, FormattableString.Invariant($"{name}-seance-{width:0}-apres"));

            var next = Named<Button>(Named<StackPanel>(window, "ActiveActions"), "NextButton");
            Assert.IsTrue(next.IsVisible);
            Assert.IsFalse(Named<Button>(window, "RestartArchived").IsVisible);
            Assert.IsFalse(Named<TextBlock>(window, "ArchivedStatus").IsVisible);
            Assert.AreEqual(eve ? "Veille validée" : "J30 validée", Named<TextBlock>(window, "Status").Text);
            Assert.AreEqual(eve ? "la fiche reste archivée" : "revient le mer. 9 déc., veille de l'examen", Named<TextBlock>(window, "Due").Text);
            Assert.IsTrue(Named<StackPanel>(window, "CycleLines").IsVisible, "ses deux lignes habituelles");
            Assert.IsFalse(Named<Notification>(band, "Message").IsOpen, "pas de message en double");
            Assert.AreEqual(before.Height, band.ActualHeight, 0.5, "la bande garde sa hauteur");
            Assert.AreEqual(before.Top, band.TranslatePoint(default, window).Y, 0.5, "et sa place");
            Assert.AreEqual(before.IsStacked, layout.IsStacked, "la même disposition");
            Assert.AreEqual(before.Slot.X, slot.TranslatePoint(default, window).X, 0.5, "les actions gardent leur place");
            Assert.AreEqual(before.Slot.Y, slot.TranslatePoint(default, window).Y, 0.5);
            Assert.IsTrue(new Rect(next.TranslatePoint(default, window), next.RenderSize).Contains(clicked), "le second clic tombe sur la suite");
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Le Carnet, la recherche et les Archives demandent l'état de la fiche visée à l'ouverture de son menu.</summary>
    [STATestMethod]
    public void The_menus_of_the_other_views_review_it_on_the_eve_only()
    {
        using var ui = new UiThread();
        using var vault = new EveVault();
        vault.GoTo(EveVault.Eve.AddDays(-1));
        var opener = new FakeOpener();
        var actions = vault.Actions(opener);
        var notebook = new SheetsPageViewModel(vault.App.Sheets, vault.App.Folders, vault.App.Templates, opener, vault.Time, vault.App.Reviews, vault.App.Trash) { SheetActions = actions };
        notebook.RefreshCommand.Execute(null);
        UiThread.Until(() => notebook.Rows.OfType<SheetRow>().Any());
        var archives = new ArchivesPageViewModel(vault.App.Reminders, vault.App.Reviews, opener, vault.Time) { SheetActions = actions };
        archives.RefreshCommand.Execute(null);
        UiThread.Until(() => archives.Rows.Count > 0);
        var notebookView = new SheetsPage { DataContext = notebook };
        var archivesView = new ArchivesPage { DataContext = archives };
        var found = SearchEntries.Of([new SearchHit(SearchKinds.Sheet, vault.SheetId, "Le sonnet", []) { IsArchived = true, Detail = "Poésie" }], _ => { }).Single();
        MenuItem[] Revise() =>
        [
            Entry(notebookView.RowMenuItems(notebook.Rows.OfType<SheetRow>().Single()), ReadingText.Revise),
            Entry(ShellWindow.ResultMenuItems(found, actions), ReadingText.Revise),
            Entry(archivesView.RowMenuItems(archives.Rows.Single()), ReadingText.Revise),
        ];

        Assert.IsFalse(Revise().Any(item => item.IsEnabled), "la veille n'est pas encore là");

        // Les listes ne sont pas relues : seul le menu, en s'ouvrant, demande où en est la fiche.
        vault.GoTo(EveVault.Eve);
        var revise = Revise();
        Assert.IsTrue(revise.All(item => item.IsEnabled));
        foreach (var item in revise)
        {
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        }
        Assert.HasCount(3, opener.Opened);
        Assert.IsTrue(opener.Opened.All(opened => Equals(opened, ("réviser", vault.SheetId))));

        Assert.IsEmpty(ShellWindow.ResultMenuItems(found, null));
        Assert.IsEmpty(ShellWindow.ResultMenuItems(null, actions));
    }

    [STATestMethod]
    public void The_menu_of_a_line_reviews_it_on_the_eve_only()
    {
        using var ui = new UiThread();
        using var vault = new EveVault();
        vault.GoTo(EveVault.Eve.AddDays(-1));
        var opener = new FakeOpener();
        var page = new DashboardPageViewModel(vault.App.Reminders, vault.App.Sheets, opener);
        page.SheetActions = new SheetActionsViewModel(vault.App.Sheets, vault.App.Folders, vault.App.Reviews, vault.App.Reminders, vault.App.Trash, opener, vault.Time);
        var view = new DashboardPage { DataContext = page };

        Load(page);
        var coming = view.RowMenuItems(page.Rows.OfType<DueItemRow>().Single());
        Assert.IsFalse(Entry(coming, ReadingText.Revise).IsEnabled, "la veille n'est pas encore là");
        Assert.IsNotNull(Entry(coming, SheetActionsText.Restart), "le menu d'une fiche archivée");
        Assert.IsNotNull(Entry(coming, ArchivesText.Exclude));
        Assert.IsFalse(coming.OfType<MenuItem>().Any(item => Equals(item.Header, ReviewText.PostponeTomorrow)));

        vault.GoTo(EveVault.Eve);
        Load(page);
        var row = page.Rows.OfType<DueItemRow>().Single();
        var revise = Entry(view.RowMenuItems(row), ReadingText.Revise);
        Assert.IsTrue(revise.IsEnabled);
        revise.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.AreEqual((row.Item, page.Dashboard!.ActiveRecall), opener.Opened.Single());
    }

    [STATestMethod]
    public void The_workload_shows_the_eve_without_offering_to_move_it()
    {
        using var ui = new UiThread();
        using var vault = new EveVault();
        vault.GoTo(EveVault.Eve.AddDays(-2));
        var active = vault.App.Sheets.Create("Poésie", "L'alexandrin", null).Value;
        Assert.IsTrue(vault.App.Reviews.Postpone(ItemKind.Sheet, active, EveVault.Eve).Succeeded);
        var page = new WorkloadPageViewModel(vault.App.Reminders, vault.App.Reviews, new FakeOpener());
        var window = Show(new TestShell(), page, 1100);
        try
        {
            page.RefreshCommand.Execute(null);
            UiThread.Until(() => page.Days.Count > 0);
            page.SelectedDay = page.Days[2];
            TestShell.Flush();

            var moves = Descendants(Named<ItemsControl>(window, "DueList")).OfType<Button>().Where(button => button.Name == "MoveRow").ToList();
            Assert.HasCount(2, moves);
            foreach (var move in moves)
            {
                Assert.AreEqual(((DueItemRow)move.DataContext).Item.Id == active, move.IsVisible, AutomationProperties.GetName(move));
            }
            Capture(window, "veille-charge");

            var eve = page.DueRows.Single(row => row.Step == "Veille");
            Assert.IsFalse(Entry(page.SheetMenuOf(eve), ReadingText.Revise).IsEnabled, "elle n'est pas encore là");
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// Chaque libellé de la frise tient sur une ligne, entier et centré sous son rond, sans toucher ses voisins ni le texte de
    /// droite ; à la taille normale, les six premiers ronds restent à 40 points l'un de l'autre.
    /// </summary>
    private static void StepsReadInFull(ShellWindow window, bool larger = false)
    {
        var band = Descendants(window).OfType<ReviewBar>().Single(view => view.IsVisible);
        var count = Named<ItemsControl>(band, "Steps").Items.Count;
        var previousRight = double.NegativeInfinity;
        var centers = new List<double>();
        var oneLine = band.PartOf<TextBlock>(0, "Label")!.ActualHeight;
        for (var step = 0; step < count; step++)
        {
            var label = band.PartOf<TextBlock>(step, "Label")!;
            var point = band.PartOf<Border>(step, "Point")!;
            var alone = new TextBlock { Text = label.Text, FontFamily = label.FontFamily, FontSize = label.FontSize, FontWeight = label.FontWeight };
            alone.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Assert.AreEqual(oneLine, label.ActualHeight, 0.5, $"{label.Text} tient sur une ligne");
            var shown = LayoutInformation.GetLayoutClip(label)?.Bounds.Width ?? label.ActualWidth;
            Assert.IsGreaterThanOrEqualTo(alone.DesiredSize.Width - 1, shown, $"{label.Text} n'est pas rogné");
            var left = label.TranslatePoint(default, band).X;
            var center = point.TranslatePoint(new Point(point.ActualWidth / 2, 0), band).X;
            Assert.AreEqual(center, left + (label.ActualWidth / 2), 1, $"{label.Text} est centré sous son rond");
            Assert.IsGreaterThanOrEqualTo(previousRight + 2, left, $"{label.Text} ne touche pas l'étape d'avant");
            previousRight = left + label.ActualWidth;
            centers.Add(center);
        }
        for (var step = 1; !larger && step < 6; step++)
        {
            Assert.AreEqual(40, centers[step] - centers[step - 1], 0.5, "les six premiers ronds ne bougent pas");
        }
        Assert.IsGreaterThanOrEqualTo(previousRight + 8, Named<StackPanel>(band, "StatusColumn").TranslatePoint(default, band).X, "le dernier libellé ne touche pas le texte");
    }

    /// <summary>L'appui du bouton gauche sur <paramref name="target"/>, au <paramref name="clicks"/>e clic d'une suite.</summary>
    private static MouseButtonEventArgs Press(UIElement target, int clicks)
    {
        var press = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseDownEvent, Source = target };
        // WPF compte lui-même les clics qui se suivent : le nombre ne se donne pas de l'extérieur.
        typeof(MouseButtonEventArgs).GetProperty(nameof(MouseButtonEventArgs.ClickCount))!.SetValue(press, clicks);
        target.RaiseEvent(press);
        return press;
    }

    private static void Load(DashboardPageViewModel page)
    {
        var loading = page.RefreshCommand.ExecuteAsync(null);
        UiThread.Until(() => loading.IsCompleted && page.Rows.OfType<DueItemRow>().Any());
    }

    private static MenuItem Entry(IEnumerable<Control> items, string header) => items.OfType<MenuItem>().Single(item => Equals(item.Header, header));

    /// <summary>Les actions de révision montrées dans « ⋯ », menu ouvert (le zoom, à l'étroit, n'en est pas une).</summary>
    private static string[] ShownInMore(ShellWindow window)
    {
        var more = Named<Button>(window, "MoreButton");
        more.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        TestShell.Flush();
        string[] shown = [.. more.ContextMenu.Items.OfType<MenuItem>().Where(item => item is { Visibility: Visibility.Visible, Name: not "ZoomInMore" }).Select(item => item.Name)];
        more.ContextMenu.IsOpen = false;
        TestShell.Flush();
        return shown;
    }

    private static ShellWindow Show(TestShell test, object page, double width)
    {
        test.Shell.Navigate(new NavigationItem("veille", "Révision", Icons.Document, int.MaxValue, page));
        var window = new ShellWindow(test.Shell) { ShowActivated = true, Left = -10000, Top = -10000, Width = width, Height = 800, WindowStartupLocation = WindowStartupLocation.Manual };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Show();
        window.Activate();
        TestShell.Flush();
        window.UpdateLayout();
        return window;
    }

    private static void Capture(Window window, string name)
    {
        if (Environment.GetEnvironmentVariable("KYFREV_CAPTURES") is not { Length: > 0 } folder || !Directory.Exists(folder))
        {
            return;
        }
        var content = (FrameworkElement)window.Content;
        if (content is Panel { Background: null } root)
        {
            // La fenêtre peint le fond de l'application ; la capture ne prend que son contenu, qui le reçoit ici.
            root.SetResourceReference(Panel.BackgroundProperty, "Kyf.Brush.Background");
            TestShell.Flush();
        }
        var shot = new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth), (int)Math.Ceiling(content.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        shot.Render(content);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(shot));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }

    private static T Named<T>(DependencyObject root, string name)
        where T : FrameworkElement =>
        Descendants(root).OfType<T>().First(element => element.Name == name);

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
