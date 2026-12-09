using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using KyfRev.DesignSystem.Controls;

namespace KyfRev.Presentation.Wpf.Pages;

/// <remarks>
/// Le bas de la fiche en révision (rangée 43C, C1). En Réviser et en séance, la ligne du pied (le format du papier, « Ajuster
/// à la largeur », le papier, le zoom) se replie vers le bas : sous la fiche il ne reste que la bande de révision, où un
/// bouton dit le pourcentage. Un clic sur lui ouvre un petit volet qui porte ce que la ligne portait. En Lire et en Écrire,
/// la ligne est là, comme avant. Le zoom lui-même ne change pas en changeant de mode : tenu à la main, il le reste.
/// </remarks>
internal sealed partial class SheetPage
{
    /// <summary>La ligne du pied est repliée : la bande de révision montre le pourcentage à sa place.</summary>
    public static readonly DependencyProperty IsFooterCalmProperty =
        DependencyProperty.Register(nameof(IsFooterCalm), typeof(bool), typeof(SheetPage), new PropertyMetadata(false));

    /// <summary>La ligne du pied est repliée (Réviser, ou une séance en lecture).</summary>
    public bool IsFooterCalm
    {
        get => (bool)GetValue(IsFooterCalmProperty);
        private set => SetValue(IsFooterCalmProperty, value);
    }

    /// <summary>La bande de révision dont on suit l'entrée en séance.</summary>
    private ReviewBarViewModel? _watchedReview;

    /// <summary>L'écart entre le volet du zoom et le bouton qui l'ouvre.</summary>
    internal const double FlyoutGap = 4;

    /// <summary>Ce qui a ouvert le volet du zoom : le clavier y revient par Échap.</summary>
    private UIElement? _zoomOpener;

    /// <summary>Le volet du zoom, pour les essais.</summary>
    internal System.Windows.Controls.Primitives.Popup ZoomPane => ZoomFlyout;

    /// <summary>Suit la bande de révision de la fiche montrée : la séance s'y dit après coup.</summary>
    private void WatchReview(SheetPageViewModel? page)
    {
        if (ReferenceEquals(_watchedReview, page?.Review))
        {
            return;
        }
        _watchedReview?.PropertyChanged -= OnWatchedReviewChanged;
        _watchedReview = page?.Review;
        _watchedReview?.PropertyChanged += OnWatchedReviewChanged;
    }

    private void OnWatchedReviewChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ReviewBarViewModel.InSession))
        {
            ShowFooterLine();
        }
    }

    /// <summary>Replie la ligne du pied en Réviser et en séance, la rend sinon ; elle glisse (220 ms), ou d'un coup sans animation.</summary>
    private void ShowFooterLine()
    {
        var calm = DataContext is SheetPageViewModel { IsReading: true } page && (page.IsRevising || page.Review is { InSession: true });
        IsFooterCalm = calm;
        Transitions.SetShown(FooterLine, !calm);
        if (!calm)
        {
            ZoomFlyout.IsOpen = false;
        }
    }

    /// <summary>Ouvre le volet du zoom au-dessus de ce qui le demande : le pourcentage de la bande, ou « ⋯ » à l'étroit.</summary>
    internal void OpenZoomFlyout(UIElement opener)
    {
        ArgumentNullException.ThrowIfNull(opener);
        _zoomOpener = opener;
        ZoomFlyout.PlacementTarget = opener;
        // Au-dessus du bouton, son bord droit sur le sien : le bouton est au bout de la bande, le volet reste dans la fenêtre.
        ZoomFlyout.CustomPopupPlacementCallback = static (popup, target, _) =>
            [new System.Windows.Controls.Primitives.CustomPopupPlacement(new Point(target.Width - popup.Width, -popup.Height - FlyoutGap), System.Windows.Controls.Primitives.PopupPrimaryAxis.Horizontal)];
        ZoomFlyout.IsOpen = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (ZoomFlyout.IsOpen)
            {
                FlyoutZoomSlider.Focus();
            }
        });
    }

    /// <summary>Échap ferme le volet et rend le clavier à ce qui l'a ouvert.</summary>
    private void OnZoomFlyoutKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
        {
            return;
        }
        var opener = _zoomOpener;
        ZoomFlyout.IsOpen = false;
        opener?.Focus();
        e.Handled = true;
    }

    private void OnZoomFlyoutClosed(object? sender, EventArgs e) => _zoomOpener = null;
}
