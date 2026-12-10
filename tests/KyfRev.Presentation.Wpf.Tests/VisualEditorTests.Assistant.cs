using System.Windows.Controls;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <content>L'assistant sur un passage choisi (rangée 47B), dans l'éditeur mis en forme : le clic droit et Ctrl+Espace.</content>
public sealed partial class VisualEditorTests
{
    private const string Passages = "Le routage **inter-VLAN** fait passer le trafic.\n\nOn utilise des SVI.\n\n```\nshow vlan\n```\n";

    private static readonly string?[] PassageMenu = ["Reformuler", "Simplifier", "Développer", "Corriger l'orthographe", "Masquer l'essentiel", null, "Demander autre chose…"];

    private static AssistantSheetViewModel AssistantOn(FakeAssistantEngine engine, bool enabled = true)
    {
        var store = new MemoryMachinePreferences { Stored = new MachinePreferences { AssistantEnabled = enabled, AssistantVaults = NamedValues.None.With(@"C:\Coffre", AssistantAccess.Silent) } };
        return new AssistantSheetViewModel(
            new MachineSettings(store),
            engine,
            new AssistantSheetTarget(() => @"C:\Coffre", () => "Routage", () => Task.FromResult<string?>(null), (_, _) => Task.FromResult(false), () => { }));
    }

    [STATestMethod]
    public void The_text_menu_ends_with_the_assistant_when_it_may_serve_here()
    {
        using var ui = new UiThread();
        using var visual = new VisualEditor(string.Empty, _ => Outcome.Refused<byte[]>("non"), new FakeSpelling(), FakeEnvironment.WebData);
        var engine = new FakeAssistantEngine();
        using var assistant = AssistantOn(engine);
        var onWord = new MenuEvent(null, 0, true, false, false, false, Selection: "SVI", Paragraph: "On utilise des SVI.");

        Assert.IsFalse(visual.MenuItems(onWord, null).OfType<MenuItem>().Any(item => item.Header as string == AssistantText.MenuEntry), "sans assistant, pas d'entrée");
        visual.Assistant = assistant;

        var items = visual.MenuItems(onWord, null);
        var entry = (MenuItem)items[^1];
        Assert.IsInstanceOfType<Separator>(items[^2]);
        Assert.AreEqual((AssistantText.MenuEntry, AssistantText.MenuKey), (entry.Header, entry.InputGestureText));
        string?[] withDefine = [.. PassageMenu[..5], "Définir ce mot", .. PassageMenu[5..]];
        CollectionAssert.AreEqual(withDefine, entry.Items.Cast<Control>().Select(item => (item as MenuItem)?.Header as string).ToArray());

        var inCode = visual.MenuItems(onWord with { InCode = true }, null);
        Assert.IsFalse(inCode.OfType<MenuItem>().Any(item => item.Header as string == AssistantText.MenuEntry));
        Assert.IsFalse(visual.MenuItems(onWord with { Selection = null, Paragraph = null }, null).OfType<MenuItem>().Any(item => item.Header as string == AssistantText.MenuEntry));

        ((MenuItem)entry.Items[0]!).RaiseEvent(new System.Windows.RoutedEventArgs(MenuItem.ClickEvent));
        Assert.AreEqual(AssistantSelection.Request(NamedValues.None, AssistantSelectionAction.Rephrase, AssistantSelection.Of("SVI", "On utilise des SVI.")!), engine.Asked.Single());
        Assert.IsTrue(assistant.IsAskingPassage);

        using var off = AssistantOn(engine, enabled: false);
        visual.Assistant = off;
        Assert.IsFalse(visual.MenuItems(onWord, null).OfType<MenuItem>().Any(item => item.Header as string == AssistantText.MenuEntry), "coupé sur ce poste : pas d'entrée");
        Assert.IsEmpty(AssistantMenus.Items(null, "SVI", "On utilise des SVI."));
        Assert.IsNull(AssistantMenus.Open(visual, []));
    }

    [EngineTest]
    public void The_page_tells_the_chosen_passage_to_the_right_click_and_to_ctrl_space()
    {
        using var scene = new Scene(Passages);
        var engine = new FakeAssistantEngine();
        using var assistant = AssistantOn(engine);
        scene.Editor.Assistant = assistant;
        Assert.AreSame(assistant, scene.Visual!.Assistant);
        UiThread.Until(() => scene.Shown.Contains("On utilise", StringComparison.Ordinal));
        scene.Script("document.querySelector('.ProseMirror').focus()");

        // Le curseur dans le premier paragraphe, sans sélection : Ctrl+Espace vise le paragraphe entier.
        scene.Script("(() => { const p = document.querySelectorAll('.ProseMirror p')[0]; const r = document.createRange(); r.setStart(p.firstChild, 3); r.collapse(true); const s = getSelection(); s.removeAllRanges(); s.addRange(r); })()");
        scene.Script("document.querySelector('.ProseMirror').dispatchEvent(new KeyboardEvent('keydown', { key: ' ', code: 'Space', ctrlKey: true, bubbles: true, cancelable: true }))");
        UiThread.Until(() => scene.Visual.LastMenuItems is { Count: > 0 } shown && shown[0] is MenuItem { Header: "Reformuler" });
        CollectionAssert.AreEqual(PassageMenu, scene.Visual.LastMenuItems.Select(item => (item as MenuItem)?.Header as string).ToArray());
        var menu = (ContextMenu)scene.Visual.LastMenuItems[0].Parent;
        ((MenuItem)scene.Visual.LastMenuItems[0]).RaiseEvent(new System.Windows.RoutedEventArgs(MenuItem.ClickEvent));
        menu.IsOpen = false;
        Assert.AreEqual("Action : reformuler le passage\n\n<passage>\nLe routage **inter-VLAN** fait passer le trafic.\n</passage>", engine.Asked.Single().Content);
        assistant.CancelPassageCommand.Execute(null);

        // Un mot choisi dans le second paragraphe : le clic droit offre aussi « Définir ce mot », sur ce mot dans son paragraphe.
        scene.Script("(() => { const t = document.querySelectorAll('.ProseMirror p')[1].firstChild; const r = document.createRange(); r.setStart(t, t.data.indexOf('SVI')); r.setEnd(t, t.data.indexOf('SVI') + 3); const s = getSelection(); s.removeAllRanges(); s.addRange(r); })()");
        scene.Script("document.querySelectorAll('.ProseMirror p')[1].dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: 5, clientY: 5 }))");
        UiThread.Until(() => scene.Visual.LastMenuItems is { Count: > 0 } shown && shown[^1] is MenuItem { Header: AssistantText.MenuEntry });
        var entry = (MenuItem)scene.Visual.LastMenuItems[^1];
        var define = entry.Items.OfType<MenuItem>().Single(item => item.Header as string == "Définir ce mot");
        menu = (ContextMenu)entry.Parent;
        define.RaiseEvent(new System.Windows.RoutedEventArgs(MenuItem.ClickEvent));
        menu.IsOpen = false;
        Assert.AreEqual("Action : définir ce mot\n\n<passage>\nSVI\n</passage>\n\n<paragraphe>\nOn utilise des SVI.\n</paragraphe>", engine.Asked[^1].Content);

        scene.Editor.Assistant = null;
        Assert.IsNull(scene.Visual.Assistant);
    }
}
