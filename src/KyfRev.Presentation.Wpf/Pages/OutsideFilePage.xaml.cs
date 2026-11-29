using System.Windows;
using System.Windows.Controls;
using KyfRev.DesignSystem.Controls;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Un fichier Markdown ouvert d'ailleurs (rangée 35C) : son bandeau, ses modes, sa lecture ou son écriture.</summary>
internal sealed partial class OutsideFilePage : UserControl
{
    public OutsideFilePage()
    {
        InitializeComponent();
        // Les raccourcis marqués prennent les touches choisies dans les paramètres.
        KyfRev.Presentation.Wpf.Shell.ShortcutMap.Follow(this);
        Ribbon.ChooseImages = EditorView.ChooseImages;
        SizeChanged += (_, e) => (DataContext as OutsideFilePageViewModel)?.FitWidth(e.NewSize.Width);
        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is OutsideFilePageViewModel page)
            {
                page.FitWidth(ActualWidth > 0 ? ActualWidth : double.PositiveInfinity);
            }
        };
    }

    /// <summary>« ⋯ » : le menu, sous le bouton.</summary>
    private void OnMore(object sender, RoutedEventArgs e)
    {
        MoreMenu.PlacementTarget = MoreButton;
        MoreMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        MoreMenu.IsOpen = true;
    }

    /// <summary>La réponse à « Ajouter au coffre ».</summary>
    private void OnAddClosed(object sender, DialogClosedEventArgs e)
    {
        if (DataContext is not OutsideFilePageViewModel page)
        {
            return;
        }
        if (e.Choice == DialogChoice.Primary)
        {
            page.ConfirmAddCommand.Execute(null);
        }
        else
        {
            page.CancelAddCommand.Execute(null);
        }
    }

    private void OnProblemClosed(object sender, RoutedEventArgs e) => (DataContext as OutsideFilePageViewModel)?.DismissProblemCommand.Execute(null);
}
