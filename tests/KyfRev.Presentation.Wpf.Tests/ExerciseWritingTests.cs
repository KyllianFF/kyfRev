using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KyfRev.Application;
using KyfRev.Presentation.Wpf.Editing;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 38A, sans moteur web : ce que l'onglet Exercice et le tiroir demandent à la page, les choix qu'ils montrent, le
/// menu du clic droit, l'insertion dans le code Markdown, et les messages de la page.
/// </summary>
[TestClass]
public sealed class ExerciseWritingTests
{
    private const string Body = "## S'entraîner\n\nPlacez le curseur ici\n";

    private static readonly string[] SettingsAsked = ["set:masques-de=26", "set:masques-a=28", "set:reseau=22", "set:besoins=4", "set:bits=12", "set:chiffres=3", "set:questions=5", "set:adresses=toutes", "set:type=vlsm", "set:exemple"];

    private static readonly string?[] MenuHeaders = [ExerciseWritingText.Settle, ExerciseWritingText.AnotherExample, EditingText.Copy, null, ExerciseWritingText.DeleteExercise];

    private sealed class RecordingSurface : IEditorSurface
    {
        event EventHandler? IEditorSurface.TextEdited
        {
            add { }
            remove { }
        }

        public event EventHandler<EditorTools>? ToolsChanged;

        event EventHandler<LinkInput?>? IEditorSurface.LinkInputChanged
        {
            add { }
            remove { }
        }

        event EventHandler<LinkQuestion>? IEditorSurface.LinkAsked
        {
            add { }
            remove { }
        }

        event EventHandler<FormulaQuestion>? IEditorSurface.FormulaAsked
        {
            add { }
            remove { }
        }

        event EventHandler<DiagramQuestion>? IEditorSurface.DiagramAsked
        {
            add { }
            remove { }
        }

        event EventHandler? IEditorSurface.SaveAsked
        {
            add { }
            remove { }
        }

        public event EventHandler? ExerciseSettingsAsked;

        /// <summary>Ce que l'éditeur a demandé à la page : « insert:vlsm », « set:masques-de=26 », « focus ».</summary>
        public List<string> Asked { get; } = [];

        /// <summary>La page dit où est le curseur.</summary>
        public void Tell(EditorTools tools) => ToolsChanged?.Invoke(this, tools);

        /// <summary>Entrée sur la carte choisie.</summary>
        public void Enter() => ExerciseSettingsAsked?.Invoke(this, EventArgs.Empty);

        event EventHandler<Key>? IEditorSurface.ListKeyPressed
        {
            add { }
            remove { }
        }

        public string Text { get; private set; } = string.Empty;

        Point IEditorSurface.InputPoint => default;

        public Task<bool> ReplaceExcerptAsync(string excerpt, string text) => Task.FromResult(false);

        public Task<bool> SyncAsync() => Task.FromResult(true);

        public bool IsUpToDate => true;

        public void ReplaceAll(string text) => Text = text;

        void IEditorSurface.ToggleMark(InlineMark mark)
        {
        }

        void IEditorSurface.SetHeading(int level)
        {
        }

        void IEditorSurface.ToggleList(ListKind kind)
        {
        }

        void IEditorSurface.ToggleQuote()
        {
        }

        void IEditorSurface.ToggleInOrder()
        {
        }

        void IEditorSurface.InsertDiagram(string info, string code, int? position)
        {
        }

        void IEditorSurface.ShowDrawingCode(int position)
        {
        }

        void IEditorSurface.SetColor(string? color)
        {
        }

        void IEditorSurface.SetFontSize(string? size)
        {
        }

        void IEditorSurface.SetAlign(TextAlign align)
        {
        }

        void IEditorSurface.ChangeCase(CaseStyle? style)
        {
        }

        void IEditorSurface.InsertTable(int rows, int columns)
        {
        }

        void IEditorSurface.SetTableLook(string change, string? value)
        {
        }

        void IEditorSurface.SetImageLook(string change, string? value)
        {
        }

        bool IEditorSurface.Crop(string action, string? value) => false;

        void IEditorSurface.InsertCode(string language)
        {
        }

        void IEditorSurface.InsertRule()
        {
        }

        void IEditorSurface.InsertPageBreak(bool blank)
        {
        }

        void IEditorSurface.AskFormula()
        {
        }

        void IEditorSurface.InsertFormula(string tex, bool block, int? position)
        {
        }

        void IEditorSurface.AskLink()
        {
        }

        void IEditorSurface.InsertLink(string label, string address)
        {
        }

        void IEditorSurface.InsertImage(string link, string alternative, int? position)
        {
        }

        void IEditorSurface.InsertSheetLink(string label, string address)
        {
        }

        void IEditorSurface.SetProposalsOpen(bool open)
        {
        }

        void IEditorSurface.GoToHeading(string title, int occurrence)
        {
        }

        void IEditorSurface.Undo() => Asked.Add("undo");

        void IEditorSurface.Redo() => Asked.Add("redo");

        void IEditorSurface.Focus() => Asked.Add("focus");

        void IEditorSurface.InsertExercise(string type) => Asked.Add("insert:" + type);

        void IEditorSurface.SetExercise(string change, string? value) => Asked.Add(value is null ? "set:" + change : $"set:{change}={value}");
    }

    private static EditorTools Tools(ExerciseState? exercise) => new(false, false, false, false, false, false, 0, null, false, false, Exercise: exercise);

    private static ExerciseState Subnet(int low = 24, int high = 30, bool everywhere = false) => new(12, "sous-reseau", low, high, 24, 3, everywhere, 8, 2, 3, "masques /24 à /30 · adresses privées");

    [STATestMethod]
    public void The_exercise_tab_asks_the_page_for_each_setting_and_shows_the_chosen_one()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var editor = new SheetEditorViewModel(vault.App.Sheets.Open(vault.SheetId).Value, vault.App.Editing, vault.App.Sheets, FakeEnvironment.Markdown());
        var surface = new RecordingSurface();
        editor.Attach(surface, () => null);
        var changed = new List<string?>();
        editor.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        // Rien de choisi : rien ne part, et le tiroir ne s'ouvre pas.
        Assert.IsFalse(editor.IsOnExercise);
        Assert.IsTrue(editor.ShowsTextTools);
        editor.SetExerciseCommand.Execute("bits=12");
        editor.AnotherExampleCommand.Execute(null);
        editor.DeleteExerciseCommand.Execute(null);
        editor.ExerciseBits = 12;
        var asked = 0;
        editor.ExerciseSettingsAsked += (_, _) => asked++;
        editor.OpenExerciseSettingsCommand.Execute(null);
        Assert.AreEqual(0, asked);
        Assert.IsEmpty(surface.Asked);
        Assert.AreEqual(0, editor.ExerciseMaskLow);
        Assert.AreEqual(string.Empty, editor.ExerciseSummary);

        // L'insertion part toujours : le curseur est dans le texte.
        editor.InsertExerciseCommand.Execute("vlsm");
        Assert.AreEqual("insert:vlsm", surface.Asked.Single());
        surface.Asked.Clear();

        // Un exercice de sous-réseaux est choisi : l'onglet le montre, et la barre courte devient la barre « Exercice ».
        surface.Tell(Tools(Subnet()));
        Assert.IsTrue(editor.IsOnExercise && editor.IsSubnetExercise && editor.IsKnownExercise && editor.HasExerciseAddresses);
        Assert.IsFalse(editor.IsVlsmExercise || editor.IsBinaryExercise || editor.IsHexadecimalExercise || editor.IsUnknownExercise || editor.HasExerciseQuestions);
        Assert.IsTrue(editor.ShowsExerciseTools);
        Assert.IsFalse(editor.ShowsTextTools);
        Assert.IsTrue(editor.IsPrivateExercise);
        Assert.IsFalse(editor.IsEverywhereExercise);
        Assert.AreEqual("masques /24 à /30 · adresses privées", editor.ExerciseSummary);
        CollectionAssert.Contains(changed, nameof(SheetEditorViewModel.ExerciseMaskLow));
        CollectionAssert.Contains(changed, nameof(SheetEditorViewModel.IsSubnetExercise));

        // Chaque réglage qui change part vers la page ; la valeur en cours ne repart pas.
        editor.ExerciseMaskLow = 26;
        editor.ExerciseMaskLow = 24;
        editor.ExerciseMaskHigh = 28;
        editor.ExerciseNetwork = 22;
        editor.ExerciseNeeds = 4;
        editor.ExerciseBits = 12;
        editor.ExerciseDigits = 3;
        editor.ExerciseQuestions = 5;
        editor.ExerciseQuestions = 0;
        editor.SetExerciseCommand.Execute("adresses=toutes");
        editor.SetExerciseCommand.Execute("type=vlsm");
        editor.AnotherExampleCommand.Execute(null);
        CollectionAssert.AreEqual(
            SettingsAsked,
            surface.Asked);
        Assert.ThrowsExactly<ArgumentNullException>(() => editor.SetExerciseCommand.Execute(null));

        // Entrée sur la carte : les réglages sont demandés ; le tiroir s'ouvre, puis « Fait » le referme et rend le focus au texte.
        surface.Enter();
        Assert.AreEqual(1, asked);
        editor.IsExerciseDrawerOpen = true;
        Assert.IsTrue(editor.ShowsExerciseDrawer);
        surface.Asked.Clear();
        editor.CloseExerciseDrawerCommand.Execute(null);
        Assert.IsFalse(editor.IsExerciseDrawerOpen);
        Assert.AreEqual("focus", surface.Asked.Single());

        // « Supprimer » referme le tiroir ; un exercice qui n'est plus choisi aussi.
        editor.IsExerciseDrawerOpen = true;
        editor.DeleteExerciseCommand.Execute(null);
        Assert.IsFalse(editor.IsExerciseDrawerOpen);
        CollectionAssert.Contains(surface.Asked, "set:supprimer");
        editor.IsExerciseDrawerOpen = true;
        surface.Tell(Tools(null));
        Assert.IsFalse(editor.IsExerciseDrawerOpen);
        Assert.IsFalse(editor.ShowsExerciseDrawer);

        // Les autres types, et un type inconnu.
        surface.Tell(Tools(Subnet(everywhere: true) with { Kind = "binaire", Bits = 12, Questions = 5 }));
        Assert.IsTrue(editor.IsBinaryExercise && editor.HasExerciseQuestions && editor.IsEverywhereExercise);
        Assert.AreEqual(12, editor.ExerciseBits);
        Assert.AreEqual(5, editor.ExerciseQuestions);
        surface.Tell(Tools(Subnet() with { Kind = "hexadecimal", Digits = 4 }));
        Assert.IsTrue(editor.IsHexadecimalExercise);
        Assert.AreEqual(4, editor.ExerciseDigits);
        surface.Tell(Tools(Subnet() with { Kind = "vlsm", Network = 20, Needs = 5 }));
        Assert.IsTrue(editor.IsVlsmExercise);
        Assert.AreEqual(20, editor.ExerciseNetwork);
        Assert.AreEqual(5, editor.ExerciseNeeds);
        surface.Tell(Tools(Subnet() with { Kind = string.Empty }));
        Assert.IsTrue(editor.IsUnknownExercise);
        Assert.IsFalse(editor.IsKnownExercise || editor.HasExerciseAddresses || editor.HasExerciseQuestions);
    }

    [TestMethod]
    public void The_choices_of_the_settings_are_those_of_the_exercises()
    {
        Assert.AreEqual("/8", SheetEditorViewModel.MaskChoices[0].Label);
        Assert.AreEqual(30, SheetEditorViewModel.MaskChoices[^1].Value);
        Assert.AreEqual("/16", SheetEditorViewModel.NetworkChoices[0].Label);
        Assert.AreEqual(28, SheetEditorViewModel.NetworkChoices[^1].Value);
        Assert.AreEqual("2 3 4 5", string.Join(" ", SheetEditorViewModel.NeedsChoices.Select(choice => choice.Value)));
        Assert.AreEqual(13, SheetEditorViewModel.BitsChoices.Count);
        Assert.AreEqual("4", SheetEditorViewModel.DigitsChoices[^1].Label);
        Assert.AreEqual(6, SheetEditorViewModel.QuestionsChoices.Count);
        CollectionAssert.AreEqual(
            KyfRev.Domain.Exercises.ExerciseBlock.TypeNames.ToArray(),
            ExerciseWritingText.Types.Select(type => type.Name).ToArray(),
            "le menu propose les types que l'application sait tirer, dans le même ordre");
    }

    [STATestMethod]
    public void In_the_markdown_code_an_exercise_is_inserted_as_written_by_hand()
    {
        using var ui = new UiThread();
        var surface = new MarkdownEditor { Width = 600, Height = 300 };
        ((IEditorSurface)surface).ReplaceAll("Avant.\n");
        surface.TextArea.Caret.Offset = surface.Document.TextLength;
        ((IEditorSurface)surface).InsertExercise("binaire");
        StringAssert.Contains(((IEditorSurface)surface).Text, "```exercice type=binaire\n```", StringComparison.Ordinal);
        var before = ((IEditorSurface)surface).Text;
        ((IEditorSurface)surface).SetExercise("bits", "12");
        Assert.AreEqual(before, ((IEditorSurface)surface).Text, "ici, les réglages s'écrivent à la main");
    }

    [STATestMethod]
    public void The_page_says_the_chosen_exercise_and_its_right_click_menu()
    {
        using var ui = new UiThread();
        using var visual = new VisualEditor(string.Empty, _ => Outcome.Refused<byte[]>("non"), new FakeSpelling(), FakeEnvironment.WebData);
        var told = new List<EditorTools>();
        var settings = 0;
        visual.ToolsChanged += (_, tools) => told.Add(tools);
        visual.ExerciseSettingsAsked += (_, _) => settings++;

        visual.Receive(new ToolsEvent(false, false, false, false, false, false, false, 0, false, null, false, null, null, TextAlign.Left, false, false, Exercise: Subnet()));
        Assert.AreEqual(Subnet(), told.Single().Exercise);
        visual.Receive(new ExerciseSettingsEvent());
        Assert.AreEqual(1, settings);

        var items = visual.MenuItems(new MenuEvent(null, 0, false, false, false, false, ExercisePosition: 12), null);
        CollectionAssert.AreEqual(
            MenuHeaders,
            items.Select(item => (item as MenuItem)?.Header as string).ToArray());
        Assert.IsInstanceOfType<Separator>(items[3]);
        Assert.AreEqual(ExerciseWritingText.DeleteKey, ((MenuItem)items[4]).InputGestureText);
        foreach (var item in items.OfType<MenuItem>())
        {
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        }
        Assert.AreEqual(2, settings, "« Régler l'exercice… » demande ses réglages");
        visual.InsertExercise("vlsm");
        visual.SetExercise("bits", "12");

        // Les messages se lisent et s'écrivent avec leur nom.
        StringAssert.Contains(System.Text.Json.JsonSerializer.Serialize<EditorRequest>(new InsertExerciseRequest("vlsm"), VisualContract.Options), "\"kind\":\"insertExercise\"", StringComparison.Ordinal);
        StringAssert.Contains(System.Text.Json.JsonSerializer.Serialize<EditorRequest>(new ExerciseRequest("bits", "12"), VisualContract.Options), "\"kind\":\"exercise\"", StringComparison.Ordinal);
        Assert.IsInstanceOfType<ExerciseSettingsEvent>(System.Text.Json.JsonSerializer.Deserialize<EditorEvent>("""{"kind":"exerciseSettings"}""", VisualContract.Options));
    }

    [STATestMethod]
    public void The_ribbon_lists_the_four_types_and_its_segments_follow_the_chosen_type()
    {
        var test = new TestShell();
        var ribbon = new EditorRibbon();
        var window = new Window { Content = ribbon, Left = -10000, Top = -10000, Width = 1200, Height = 300, ShowActivated = false, ShowInTaskbar = false };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Show();
        try
        {
            TestShell.Flush();
            var types = ribbon.ExerciseMenu.Items.OfType<MenuItem>().Where(item => item.Tag is string).ToList();
            Assert.HasCount(4, types);
            Assert.HasCount(4, ribbon.ExerciseTypes.Children);
            Assert.AreEqual("type=sous-reseau", ((RadioButton)ribbon.ExerciseTypes.Children[0]).CommandParameter);

            // L'onglet Exercice n'existe qu'un exercice choisi ; montré, il entre dans le tour de Ctrl+Tab.
            ribbon.ExerciseTab.Visibility = Visibility.Visible;
            TestShell.Flush();
            Assert.IsTrue(ribbon.OnShortcut(Key.Tab, ModifierKeys.Control | ModifierKeys.Shift, null));
            Assert.AreEqual(Visibility.Visible, ribbon.ExercisePanel.Visibility);
            Assert.IsTrue(ribbon.ExerciseTab.IsChecked == true);
            ribbon.ExerciseTab.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert.AreEqual(Visibility.Visible, ribbon.ExercisePanel.Visibility);
            ribbon.FocusExerciseType();

            // L'exercice n'est plus choisi : l'onglet disparaît, et l'Accueil revient.
            ribbon.ExerciseTab.Visibility = Visibility.Collapsed;
            TestShell.Flush();
            Assert.AreEqual(Visibility.Visible, ribbon.HomePanel.Visibility);

            // Le menu s'ouvre sous son bouton ; un clic sans page ne fait rien.
            ribbon.ShowTab(ribbon.InsertPanel);
            TestShell.Flush();
            ribbon.ExerciseButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert.IsTrue(ribbon.ExerciseMenu.IsOpen);
            types[2].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            ribbon.ExerciseMenu.IsOpen = false;
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void Undo_and_redo_reach_the_sheet_when_the_keyboard_is_on_a_ribbon_button()
    {
        // Essayé dans l'application : après un réglage d'exercice choisi au ruban, Ctrl+Z restait sur le bouton et ne défaisait rien.
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var editor = new SheetEditorViewModel(vault.App.Sheets.Open(vault.SheetId).Value, vault.App.Editing, vault.App.Sheets, FakeEnvironment.Markdown());
        var surface = new RecordingSurface();
        editor.Attach(surface, () => null);
        var test = new TestShell();
        var ribbon = new EditorRibbon { DataContext = editor };
        var window = new Window { Content = ribbon, Left = -10000, Top = -10000, Width = 1200, Height = 300, ShowActivated = false, ShowInTaskbar = false };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Show();
        try
        {
            TestShell.Flush();
            var button = (DependencyObject)ribbon.FindName("UndoButton");
            Assert.IsFalse(ribbon.OnShortcut(Key.Z, ModifierKeys.Control, button), "rien à défaire : la touche n'est pas prise");
            surface.Tell(Tools(Subnet()) with { CanUndo = true, CanRedo = true });
            TestShell.Flush();
            Assert.IsTrue(ribbon.OnShortcut(Key.Z, ModifierKeys.Control, button));
            Assert.IsTrue(ribbon.OnShortcut(Key.Y, ModifierKeys.Control, button));
            Assert.IsTrue(ribbon.OnShortcut(Key.Z, ModifierKeys.Control | ModifierKeys.Shift, button));
            Assert.AreEqual("undo redo redo", string.Join(" ", surface.Asked.Where(asked => asked is "undo" or "redo")));

            // Un champ du ruban garde ses touches ; hors du ruban, rien ne se fait ici ; une autre touche non plus.
            Assert.IsFalse(ribbon.OnShortcut(Key.Z, ModifierKeys.Control, new TextBox()));
            Assert.IsFalse(ribbon.OnShortcut(Key.Z, ModifierKeys.Control, new Button()));
            Assert.IsFalse(ribbon.OnShortcut(Key.X, ModifierKeys.Control, button));
        }
        finally
        {
            window.Close();
        }
    }
}
