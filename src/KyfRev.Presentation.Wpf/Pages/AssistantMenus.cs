using System.Windows.Controls;
using KyfRev.Application.Model;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// L'entrée « Assistant » du clic droit du texte, en Écrire (rangée 47B) : sept actions sur la sélection, ou sur le
/// paragraphe du curseur. Ctrl+Espace ouvre les mêmes.
/// </summary>
internal static class AssistantMenus
{
    /// <summary>
    /// Les actions sur ce passage ; aucune quand l'assistant n'est pas autorisé dans ce coffre, ou quand il n'y a pas de
    /// texte à cet endroit. « Définir ce mot » ne paraît que pour un à trois mots.
    /// </summary>
    public static IReadOnlyList<Control> Items(AssistantSheetViewModel? assistant, string? selection, string? paragraph)
    {
        if (assistant is not { IsAvailable: true } || AssistantSelection.Of(selection, paragraph) is not { } passage)
        {
            return [];
        }
        var items = new List<Control>();
        foreach (var action in AssistantSelection.All)
        {
            if (action == AssistantSelectionAction.Define && !AssistantSelection.CanDefine(passage))
            {
                continue;
            }
            if (action == AssistantSelectionAction.Free)
            {
                items.Add(new Separator());
            }
            items.Add(ActionMenus.Item(AssistantText.ActionOf(action), () => _ = assistant.AskOnPassageAsync(action, passage)));
        }
        return items;
    }

    /// <summary>L'entrée « Assistant » et son sous-menu ; rien quand il n'a pas d'action à offrir.</summary>
    public static MenuItem? Entry(AssistantSheetViewModel? assistant, string? selection, string? paragraph)
    {
        var items = Items(assistant, selection, paragraph);
        if (items.Count == 0)
        {
            return null;
        }
        var entry = new MenuItem { Header = AssistantText.MenuEntry, InputGestureText = AssistantText.MenuKey, Icon = new KyfRev.DesignSystem.Controls.Icon { Text = KyfRev.DesignSystem.Controls.Icons.Assistant } };
        foreach (var item in items)
        {
            entry.Items.Add(item);
        }
        return entry;
    }

    /// <summary>Ouvre les actions comme un menu, au milieu du champ : c'est Ctrl+Espace. Rien quand il n'y en a pas.</summary>
    public static ContextMenu? Open(System.Windows.UIElement target, IReadOnlyList<Control> items, Action? closed = null)
    {
        if (items.Count == 0)
        {
            return null;
        }
        var menu = new ContextMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.Center, PlacementTarget = target };
        foreach (var item in items)
        {
            menu.Items.Add(item);
        }
        if (closed is not null)
        {
            menu.Closed += (_, _) => closed();
        }
        menu.IsOpen = true;
        return menu;
    }
}
