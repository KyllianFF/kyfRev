using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace KyfRev.Presentation.Wpf.Pages;

/// <remarks>
/// Le papier d'une fiche, changé sans passer par Écrire (rangée 43G, G1) : le format (sans fin, A4, A5, A6) et le sens, pour
/// cette fiche seule. Le même choix à trois endroits : sous « ⋯ » quand l'en-tête est étroit, dans la ligne d'état sous la
/// fiche en Lire, et depuis le volet du zoom en Réviser, où cette ligne est repliée. Les marges restent dans Écrire.
/// </remarks>
internal sealed partial class SheetPage
{
    /// <summary>Le choix du papier ouvert depuis la ligne d'état ou le volet du zoom, pour les essais.</summary>
    internal ContextMenu PaperChoices => PaperMenu;

    /// <summary>Pose les mêmes choix sous « ⋯ » et dans le menu de la ligne d'état.</summary>
    private void BuildPaperChoices()
    {
        foreach (var choice in PaperChoiceItems("Header"))
        {
            PaperItem.Items.Add(choice);
        }
        foreach (var choice in PaperChoiceItems("Footer"))
        {
            PaperMenu.Items.Add(choice);
        }
    }

    private static IEnumerable<Control> PaperChoiceItems(string place)
    {
        yield return PaperChoice($"{place}PaperEndless", ReviewText.PaperEndless, nameof(PageSetupViewModel.SetSheetFormatCommand), "Endless", nameof(PageSetupViewModel.IsEndless));
        yield return PaperChoice($"{place}PaperA4", "A4", nameof(PageSetupViewModel.SetSheetFormatCommand), "A4", nameof(PageSetupViewModel.IsA4));
        yield return PaperChoice($"{place}PaperA5", "A5", nameof(PageSetupViewModel.SetSheetFormatCommand), "A5", nameof(PageSetupViewModel.IsA5));
        yield return PaperChoice($"{place}PaperA6", "A6", nameof(PageSetupViewModel.SetSheetFormatCommand), "A6", nameof(PageSetupViewModel.IsA6));
        yield return new Separator();
        // Une feuille sans fin n'a pas de sens : les deux lignes restent là, grisées.
        yield return PaperChoice($"{place}PaperPortrait", ReviewText.PaperPortrait, nameof(PageSetupViewModel.SetSheetOrientationCommand), "portrait", nameof(PageSetupViewModel.IsPortrait), nameof(PageSetupViewModel.IsPaged));
        yield return PaperChoice($"{place}PaperLandscape", ReviewText.PaperLandscape, nameof(PageSetupViewModel.SetSheetOrientationCommand), "landscape", nameof(PageSetupViewModel.IsLandscape), nameof(PageSetupViewModel.IsPaged));
    }

    /// <summary>Une ligne du choix : cochée quand c'est le réglage en cours, sans jamais se décocher d'elle-même.</summary>
    private static MenuItem PaperChoice(string name, string header, string command, string parameter, string isOn, string? isEnabled = null)
    {
        var item = new MenuItem { Name = name, Header = header, CommandParameter = parameter };
        item.SetBinding(MenuItem.CommandProperty, new Binding($"{nameof(SheetPageViewModel.PageSetup)}.{command}"));
        item.SetBinding(MenuItem.IsCheckedProperty, new Binding($"{nameof(SheetPageViewModel.PageSetup)}.{isOn}") { Mode = BindingMode.OneWay });
        if (isEnabled is not null)
        {
            item.SetBinding(IsEnabledProperty, new Binding($"{nameof(SheetPageViewModel.PageSetup)}.{isEnabled}") { Mode = BindingMode.OneWay });
        }
        return item;
    }

    /// <summary>La ligne d'état, en Lire : le choix du papier s'ouvre au-dessus d'elle.</summary>
    private void OnPaperChoice(object sender, RoutedEventArgs e) => OpenPaperChoices(PaperChoiceButton);

    /// <summary>« Papier » dans le volet du zoom : le volet se ferme, le choix s'ouvre au-dessus de ce qui avait ouvert le volet.</summary>
    private void OnFlyoutPaperChoice(object sender, RoutedEventArgs e)
    {
        var opener = _zoomOpener ?? this;
        ZoomFlyout.IsOpen = false;
        OpenPaperChoices(opener);
    }

    private void OpenPaperChoices(UIElement opener)
    {
        PaperMenu.PlacementTarget = opener;
        PaperMenu.Placement = PlacementMode.Top;
        PaperMenu.IsOpen = true;
    }
}
