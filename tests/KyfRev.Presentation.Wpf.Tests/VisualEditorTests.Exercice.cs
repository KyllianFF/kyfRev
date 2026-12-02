using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Editing;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 38A en écriture : un exercice s'insère depuis Insertion › Exercice, paraît en carte dans la feuille, se choisit et
/// se règle dans l'onglet contextuel « Exercice » ; à 470 px, la barre « Exercice » et son tiroir (38C). Le Markdown garde
/// la forme du bloc qu'on écrivait à la main. Avec <c>KYFREV_CAPTURES</c> (un dossier), chaque essai y écrit les images
/// qu'il a regardées.
/// </summary>
public sealed partial class VisualEditorTests
{
    private const string Practice = "# Adressage IPv4 et sous-réseaux\n\nUn masque /27 garde 27 bits pour le réseau : il reste 5 bits, soit 32 adresses dont 30 pour des hôtes.\n\n## S'entraîner\n\nPlacez le curseur ici\n";

    private const string WithExercise = "# Adressage IPv4 et sous-réseaux\n\nUn masque /27 garde 27 bits pour le réseau.\n\n## S'entraîner\n\n```exercice type=sous-reseau\nmasques: /26 à /30\n```\n\nSuite.\n";

    private static readonly string[] ExerciseNames = ["sous-reseau", "vlsm", "binaire", "hexadecimal"];

    private static readonly string[] ExerciseTitles = ["Sous-réseaux IPv4", "VLSM", "Binaire", "Hexadécimal"];

    private static readonly string[] ExerciseMenuHeaders = [ExerciseWritingText.Settle, ExerciseWritingText.AnotherExample, EditingText.Copy, ExerciseWritingText.DeleteExercise];

    private static string ThemeName(ThemeKind theme) => theme switch { ThemeKind.Dark => "sombre", ThemeKind.HighContrast => "contraste", _ => "clair" };

    /// <summary>Le texte d'un élément de la carte, tel que la page le montre.</summary>
    private static string CardText(Scene scene, string selector) =>
        JsonSerializer.Deserialize<string>(scene.Script($"document.querySelector({JsonSerializer.Serialize(selector)})?.textContent ?? ''"))!;

    /// <summary>Un clic droit sur la carte : elle est choisie, et le menu de l'exercice est prêt ; il se referme.</summary>
    /// <summary>Ce qu'est un élément, pour dire dans un échec où est le focus : son type et son nom.</summary>
    private static string Named(object? element) =>
        element is FrameworkElement { Name.Length: > 0 } named ? $"{named.GetType().Name} « {named.Name} »" : element?.GetType().Name ?? "rien";

    private static List<MenuItem> RightClickCard(Scene scene)
    {
        scene.Script("document.querySelector('.ProseMirror .exercice').dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: 5, clientY: 5 }))");
        UiThread.Until(() => scene.Visual!.LastMenuItems is { Count: > 0 } items && items[0] is MenuItem { Header: string header } && header == ExerciseWritingText.Settle);
        var menu = scene.Visual!.LastMenuItems.OfType<MenuItem>().ToList();
        ((ContextMenu)menu[0].Parent).IsOpen = false;
        UiThread.Until(() => scene.Editor.IsOnExercise);
        return menu;
    }

    [EngineTest]
    public void An_exercise_is_inserted_from_the_insert_tab_and_set_in_its_own_tab()
    {
        using var scene = new Scene(Practice, 1280);
        UiThread.Until(() => scene.Shown.Contains("Placez le curseur", StringComparison.Ordinal));
        var ribbon = scene.SheetPage.Ribbon;
        Assert.AreEqual(Visibility.Collapsed, ribbon.ExerciseTab.Visibility, "pas d'onglet Exercice sans exercice choisi");

        // Insertion › Exercice ▾ : les quatre types, chacun dit ce qu'il demande, entre une tête et un pied qui ne se choisissent pas.
        ribbon.ShowTab(ribbon.InsertPanel);
        TestShell.Flush();
        Assert.IsTrue(ribbon.ExerciseButton.IsVisible);
        Assert.AreEqual(Visibility.Visible, ribbon.ExerciseNewBadge.Visibility, "le bouton porte « Nouveau »");
        var types = ribbon.ExerciseMenu.Items.OfType<MenuItem>().Where(item => item.Tag is string).ToList();
        CollectionAssert.AreEqual(ExerciseNames, types.Select(item => (string)item.Tag).ToArray());
        CollectionAssert.AreEqual(ExerciseTitles, types.Select(System.Windows.Automation.AutomationProperties.GetName).ToArray());
        Assert.IsFalse(ribbon.ExerciseMenu.Items.OfType<MenuItem>().First().Focusable, "la tête de la liste se lit sans se choisir");
        ribbon.ExerciseButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        UiThread.Until(() => ribbon.ExerciseMenu.IsOpen);
        TestShell.Flush();
        ribbon.ExerciseMenu.Capture("exercice-menu-1280-clair");

        // Un clic l'insère au curseur, sans réglage écrit ; il est choisi et son onglet s'ouvre sur lui.
        scene.PlaceCaretIn("Placez le curseur ici");
        types[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        ribbon.ExerciseMenu.IsOpen = false;
        UiThread.Until(() => scene.OnDisk == Practice + "\n```exercice type=sous-reseau\n```\n");
        UiThread.Until(() => scene.Editor.IsOnExercise);
        UiThread.Until(() => ribbon.ExercisePanel.IsVisible);
        Assert.IsTrue(ribbon.ExerciseTab.IsChecked == true);
        Assert.IsTrue(scene.Editor.IsSubnetExercise);
        Assert.AreEqual(24, scene.Editor.ExerciseMaskLow);
        Assert.AreEqual(30, scene.Editor.ExerciseMaskHigh);
        Assert.IsTrue(ribbon.ExerciseTypes.Children.OfType<RadioButton>().First().IsChecked == true, "le type en cours ressort");
        Assert.IsTrue(ribbon.ExerciseMasksRow.IsVisible && ribbon.ExerciseAddressesRow.IsVisible);
        Assert.IsFalse(ribbon.ExerciseVlsmRow.IsVisible || ribbon.ExerciseQuestionsRow.IsVisible);

        // Dans la feuille : une carte comme en lecture, choisie ; elle ne se tape pas ; le lecteur d'écran la dit.
        Assert.AreEqual("1", scene.Script("document.querySelectorAll('.ProseMirror .exercice.choisie').length"));
        Assert.AreEqual("\"false\"", scene.Script("document.querySelector('.ProseMirror .exercice').getAttribute('contenteditable')"));
        Assert.AreEqual("Exercice · sous-réseaux IPv4", CardText(scene, ".exercice-titre"));
        Assert.AreEqual("masques /24 à /30 · adresses privées", CardText(scene, ".exercice-reglages"));
        Assert.AreEqual("4", scene.Script("document.querySelectorAll('.ProseMirror .exercice-case').length"));
        Assert.AreEqual(
            "\"Exercice, sous-réseaux IPv4, masques /24 à /30, adresses privées. Entrée pour le régler.\"",
            scene.Script("document.querySelector('.ProseMirror .exercice').getAttribute('aria-label')"));
        UiThread.Until(() => scene.Script("document.querySelector('.exercice-annonce')?.textContent ?? ''").Contains("Entrée pour le régler", StringComparison.Ordinal));
        Assert.AreEqual(Visibility.Visible, scene.SheetPage.ExerciseStatus.Visibility, "la barre d'état rappelle Suppr et Échap");

        // Chaque réglage s'écrit dans le bloc ; remis à sa valeur conseillée, il s'en efface.
        scene.Editor.ExerciseMaskLow = 26;
        UiThread.Until(() => scene.OnDisk.EndsWith("```exercice type=sous-reseau\nmasques: /26 à /30\n```\n", StringComparison.Ordinal));
        UiThread.Until(() => scene.Editor.ExerciseMaskLow == 26);
        Assert.IsTrue(scene.Editor.IsOnExercise, "l'exercice reste choisi");
        scene.Editor.SetExerciseCommand.Execute("adresses=toutes");
        UiThread.Until(() => scene.OnDisk.EndsWith("masques: /26 à /30\nadresses: toutes\n```\n", StringComparison.Ordinal));
        UiThread.Until(() => scene.Editor.IsEverywhereExercise);
        Assert.IsTrue(ribbon.ExerciseEverywhereChoice.IsChecked == true);
        UiThread.Until(() => CardText(scene, ".exercice-reglages") == "masques /26 à /30 · toutes les adresses");
        Snap(scene, "exercice-1280-clair");

        // « Un autre exemple » redessine l'énoncé, sans rien écrire.
        var statement = CardText(scene, ".exercice-enonce");
        var written = scene.OnDisk;
        scene.Editor.AnotherExampleCommand.Execute(null);
        UiThread.Until(() => CardText(scene, ".exercice-enonce") != statement);
        Pump(TimeSpan.FromMilliseconds(200));
        Assert.AreEqual(written, scene.OnDisk);

        // Ctrl+Z défait chaque changement, un à un.
        scene.Editor.UndoCommand.Execute(null);
        UiThread.Until(() => scene.OnDisk.EndsWith("```exercice type=sous-reseau\nmasques: /26 à /30\n```\n", StringComparison.Ordinal));
        scene.Editor.ExerciseMaskLow = 24;
        UiThread.Until(() => scene.OnDisk == Practice + "\n```exercice type=sous-reseau\n```\n");

        // Changer de type garde ce qui sert encore : les adresses passent au VLSM, les masques non.
        scene.Editor.SetExerciseCommand.Execute("adresses=toutes");
        UiThread.Until(() => scene.OnDisk.EndsWith("adresses: toutes\n```\n", StringComparison.Ordinal));
        ribbon.ExerciseTypes.Children.OfType<RadioButton>().ElementAt(1).Command.Execute("type=vlsm");
        UiThread.Until(() => scene.OnDisk.EndsWith("```exercice type=vlsm\nadresses: toutes\n```\n", StringComparison.Ordinal));
        UiThread.Until(() => scene.Editor.IsVlsmExercise);
        Assert.IsTrue(ribbon.ExerciseVlsmRow.IsVisible && ribbon.ExerciseAddressesRow.IsVisible && !ribbon.ExerciseMasksRow.IsVisible);
        scene.Editor.ExerciseNeeds = 4;
        UiThread.Until(() => scene.OnDisk.EndsWith("adresses: toutes\nbesoins: 4\n```\n", StringComparison.Ordinal));
        scene.Editor.ExerciseNetwork = 22;
        UiThread.Until(() => scene.OnDisk.Contains("reseau: /22", StringComparison.Ordinal));
        scene.Editor.SetExerciseCommand.Execute("type=binaire");
        UiThread.Until(() => scene.Editor.IsBinaryExercise);
        UiThread.Until(() => scene.OnDisk.EndsWith("```exercice type=binaire\n```\n", StringComparison.Ordinal));
        scene.Editor.ExerciseBits = 12;
        scene.Editor.ExerciseQuestions = 5;
        UiThread.Until(() => scene.OnDisk.EndsWith("```exercice type=binaire\nbits: 12\nquestions: 5\n```\n", StringComparison.Ordinal));
        scene.Editor.SetExerciseCommand.Execute("type=hexadecimal");
        UiThread.Until(() => scene.Editor.IsHexadecimalExercise);
        scene.Editor.ExerciseDigits = 3;
        UiThread.Until(() => scene.OnDisk.EndsWith("```exercice type=hexadecimal\nquestions: 5\nchiffres: 3\n```\n", StringComparison.Ordinal));
        Assert.IsTrue(ribbon.ExerciseDigitsRow.IsVisible && ribbon.ExerciseQuestionsRow.IsVisible && !ribbon.ExerciseBitsRow.IsVisible);

        // Ctrl+Tab passe par l'onglet Exercice, qui existe tant que l'exercice est choisi.
        ribbon.ShowTab(ribbon.HomePanel);
        TestShell.Flush();
        Assert.IsTrue(ribbon.OnShortcut(Key.Tab, ModifierKeys.Control | ModifierKeys.Shift, null));
        Assert.IsTrue(ribbon.ExercisePanel.IsVisible, "l'onglet Exercice est le dernier du tour");

        // Échap revient au texte : l'onglet disparaît, et l'Accueil revient.
        Press(scene, "Escape");
        UiThread.Until(() => !scene.Editor.IsOnExercise);
        UiThread.Until(() => ribbon.ExerciseTab.Visibility != Visibility.Visible);
        UiThread.Until(() => ribbon.HomePanel.IsVisible);
        Assert.AreEqual(Visibility.Collapsed, scene.SheetPage.ExerciseStatus.Visibility);
    }

    [EngineTest]
    public void The_card_has_its_right_click_menu_and_its_keys()
    {
        using var scene = new Scene(WithExercise, 1280);
        UiThread.Until(() => scene.Script("document.querySelectorAll('.ProseMirror .exercice').length") == "1");
        // L'éditeur se montre d'abord, et prend le clavier en se montrant : on ne fait pas de clic droit sur un texte encore
        // caché. Sans attendre, sur une machine lente (la CI), il le reprenait au type d'exercice qui venait de l'avoir.
        UiThread.Until(() => scene.Visual is { HasShownText: true }, TimeSpan.FromMinutes(2));
        var ribbon = scene.SheetPage.Ribbon;
        Assert.AreEqual("0", scene.Script("document.querySelectorAll('.ProseMirror .exercice.choisie').length"), "une carte n'est choisie qu'au clic");

        // Le clic droit choisit la carte : Régler l'exercice…, Un autre exemple, Copier, puis Supprimer l'exercice.
        var menu = RightClickCard(scene);
        CollectionAssert.AreEqual(
            ExerciseMenuHeaders,
            menu.Select(item => (string)item.Header).ToArray());
        menu[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        UiThread.Until(() => ribbon.ExercisePanel.IsVisible);
        var type = ribbon.ExerciseTypes.Children.OfType<RadioButton>().First();
        var patience = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        UiThread.Until(() => type.IsFocused || DateTime.UtcNow > patience, TimeSpan.FromSeconds(15));
        Assert.IsTrue(type.IsFocused, $"le type d'exercice a le focus ; le clavier est sur {Named(Keyboard.FocusedElement)}, le focus de sa portée ({Named(FocusManager.GetFocusScope(type))}) sur {Named(FocusManager.GetFocusedElement(FocusManager.GetFocusScope(type)))}");
        // Le menu qui finit de se fermer après coup (en fondu, ou sur une machine lente) ne reprend pas le clavier au type :
        // il ne revient au texte que si personne ne l'a pris (essai de la CI).
        var late = (ContextMenu)menu[0].Parent;
        late.IsOpen = true;
        TestShell.Flush();
        late.IsOpen = false;
        TestShell.Flush();
        Assert.IsTrue(ribbon.ExerciseTypes.Children.OfType<RadioButton>().First().IsFocused, "le type garde le clavier");
        var statement = CardText(scene, ".exercice-enonce");
        menu[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        UiThread.Until(() => CardText(scene, ".exercice-enonce") != statement);
        menu[3].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        UiThread.Until(() => !scene.OnDisk.Contains("exercice", StringComparison.Ordinal));
        scene.Editor.UndoCommand.Execute(null);
        UiThread.Until(() => scene.OnDisk == WithExercise);

        // Entrée sur la carte choisie ouvre ses réglages ; Suppr la retire.
        ribbon.ShowTab(ribbon.HomePanel);
        RightClickCard(scene);
        scene.Script("document.querySelector('.ProseMirror').focus()");
        Press(scene, "Enter");
        UiThread.Until(() => ribbon.ExercisePanel.IsVisible);
        Assert.AreEqual(WithExercise, scene.OnDisk, "Entrée n'écrit rien");
        RightClickCard(scene);
        scene.Script("document.querySelector('.ProseMirror').focus()");
        Press(scene, "Delete");
        UiThread.Until(() => scene.OnDisk == WithExercise.Replace("```exercice type=sous-reseau\nmasques: /26 à /30\n```\n\n", string.Empty, StringComparison.Ordinal));
        UiThread.Until(() => !scene.Editor.IsOnExercise);

        // « Supprimer » de l'onglet aussi ; Ctrl+Z le rend.
        scene.Editor.UndoCommand.Execute(null);
        UiThread.Until(() => scene.OnDisk == WithExercise);
        RightClickCard(scene);
        scene.Editor.DeleteExerciseCommand.Execute(null);
        UiThread.Until(() => !scene.OnDisk.Contains("exercice", StringComparison.Ordinal));
    }

    [EngineTest]
    [DataRow(470, ThemeKind.Dark)]
    [DataRow(470, ThemeKind.Light)]
    public void At_470_pixels_the_exercise_has_its_short_bar_and_its_drawer(int width, ThemeKind theme)
    {
        using var scene = new Scene(WithExercise, width, theme);
        UiThread.Until(() => scene.Script("document.querySelectorAll('.ProseMirror .exercice').length") == "1");
        var ribbon = scene.SheetPage.Ribbon;
        Assert.IsTrue(ribbon.IsCompact);
        var name = $"exercice-{width}-{ThemeName(theme)}";

        // « Exercice » s'insère depuis le volet, onglet Insertion, à cette largeur aussi.
        ribbon.FormatToggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        TestShell.Flush();
        ribbon.ShowTab(ribbon.InsertPanel);
        TestShell.Flush();
        Assert.IsTrue(ribbon.ExerciseButton.IsVisible, "« Exercice » est dans le volet");
        Snap(scene, name + "-inserer");
        ribbon.FormatToggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        TestShell.Flush();

        // Choisie, la carte remplace la barre courte par la barre « Exercice ».
        RightClickCard(scene);
        UiThread.Until(() => ribbon.CompactExerciseTools.IsVisible);
        Assert.IsFalse(ribbon.CompactTools.IsVisible, "à la place des outils de la barre courte");
        Assert.IsFalse(ribbon.FormatToggle.IsVisible);
        Assert.IsFalse(scene.SheetPage.ExerciseStatusTitle.IsVisible, "à l'étroit, la barre d'état ne rappelle que les touches");
        Snap(scene, name);

        // « Régler » ouvre le tiroir par le bas : le type, les réglages du type, Supprimer et Fait.
        var view = scene.SheetPage.EditorView;
        ribbon.CompactExerciseSettleButton.Command.Execute(null);
        UiThread.Until(() => scene.Editor.ShowsExerciseDrawer && view.ExerciseDrawer.IsVisible);
        UiThread.Until(() => view.DrawerExerciseTypes.Children.OfType<RadioButton>().First().IsFocused);
        Assert.IsFalse(ribbon.IsPanelOpen, "pas de volet : c'est le tiroir");
        Pump(TimeSpan.FromMilliseconds(400));
        Snap(scene, name + "-tiroir");
        view.DrawerMaskHighBox.SelectedValue = 28;
        UiThread.Until(() => scene.OnDisk.Contains("masques: /26 à /28", StringComparison.Ordinal));
        view.DrawerEverywhereChoice.Command.Execute(view.DrawerEverywhereChoice.CommandParameter);
        UiThread.Until(() => scene.OnDisk.Contains("adresses: toutes", StringComparison.Ordinal));
        view.DrawerDoneButton.Command.Execute(null);
        UiThread.Until(() => !view.ExerciseDrawer.IsVisible);
        Assert.IsTrue(scene.Editor.IsOnExercise, "« Fait » laisse l'exercice choisi");

        // Échap dans le tiroir le referme aussi ; l'exercice qui n'est plus choisi le referme.
        scene.Editor.OpenExerciseSettingsCommand.Execute(null);
        UiThread.Until(() => view.ExerciseDrawer.IsVisible);
        var escape = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(view.ExerciseDrawer)!, 0, Key.Escape) { RoutedEvent = Keyboard.KeyDownEvent };
        view.ExerciseDrawer.RaiseEvent(escape);
        Assert.IsTrue(escape.Handled);
        UiThread.Until(() => !view.ExerciseDrawer.IsVisible);
        scene.Editor.OpenExerciseSettingsCommand.Execute(null);
        UiThread.Until(() => view.ExerciseDrawer.IsVisible);
        scene.Editor.DeleteExerciseCommand.Execute(null);
        UiThread.Until(() => !scene.Editor.IsOnExercise && !view.ExerciseDrawer.IsVisible);
        UiThread.Until(() => ribbon.CompactTools.IsVisible);
    }

    [EngineTest]
    [DataRow(2560, ThemeKind.Light)]
    [DataRow(1280, ThemeKind.HighContrast)]
    [DataRow(1280, ThemeKind.Dark)]
    public void The_card_follows_the_column_of_the_text_in_every_theme(int width, ThemeKind theme)
    {
        using var scene = new Scene(WithExercise, width, theme);
        UiThread.Until(() => scene.Script("document.querySelectorAll('.ProseMirror .exercice').length") == "1");
        RightClickCard(scene);
        UiThread.Until(() => scene.SheetPage.Ribbon.ExerciseTab.IsVisible);
        scene.SheetPage.Ribbon.ShowTab(scene.SheetPage.Ribbon.ExercisePanel);
        TestShell.Flush();
        var card = Box(scene, ".ProseMirror .exercice");
        var paragraph = Box(scene, ".ProseMirror p");
        Assert.AreEqual(paragraph[1], card[1], 1, "la carte commence avec le texte");
        Assert.AreEqual(paragraph[2], card[2], 1, "et ne s'étire pas plus loin que lui");
        Assert.AreEqual(
            "true",
            scene.Script("(() => { const probe = document.createElement('span'); probe.style.color = 'var(--principale)'; document.body.append(probe); const color = getComputedStyle(probe).color; probe.remove(); return color === getComputedStyle(document.querySelector('.ProseMirror .exercice')).borderTopColor; })()"),
            "le contour du choix prend la couleur principale du thème");
        Snap(scene, $"exercice-{width}-{ThemeName(theme)}");
    }
}
