using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using KyfRev.DesignSystem.Controls;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// L'arrivée du Carnet : l'aperçu de la fiche choisie, à droite, est ce qu'il a de plus long à mettre en page (une fiche
/// entière). Quand la vue arrive en montant, il attend qu'elle soit posée : la vue paraît plus tôt, et rien de lourd ne se
/// met en page pendant qu'elle monte.
/// </summary>
internal sealed partial class SheetsPage
{
    // L'aperçu attend la fin de l'arrivée.
    private bool _previewWaits;

    // La première mise en page a eu lieu : la question ne se pose qu'une fois.
    private bool _measuredOnce;

    /// <summary>Vrai tant que l'aperçu attend que la vue soit posée.</summary>
    internal bool PreviewWaits => _previewWaits;

    /// <inheritdoc />
    protected override Size MeasureOverride(Size constraint)
    {
        if (!_measuredOnce)
        {
            _measuredOnce = true;
            HoldPreviewWhileArriving();
        }
        return base.MeasureOverride(constraint);
    }

    /// <summary>
    /// À la première mise en page : si la vue arrive en montant, l'aperçu n'est pas encore construit ; il le sera quand elle
    /// sera posée. Une vue montrée telle quelle (animations réduites, essais) a son aperçu tout de suite.
    /// </summary>
    /// <returns>Vrai si l'aperçu attend.</returns>
    internal bool HoldPreviewWhileArriving()
    {
        if (_previewWaits || !Transitions.GetIsArriving(this))
        {
            return _previewWaits;
        }
        _previewWaits = true;
        BindingOperations.ClearBinding(PreviewHost, ContentProperty);
        // Sa place est gardée, mais rien ne s'y dessine : sans fiche, il montrerait ses boutons seuls.
        PreviewHost.Visibility = Visibility.Hidden;
        DependencyPropertyDescriptor.FromProperty(Transitions.IsArrivingProperty, typeof(UserControl)).AddValueChanged(this, OnArrivingChanged);
        return true;
    }

    private void OnArrivingChanged(object? sender, EventArgs e)
    {
        if (!Transitions.GetIsArriving(this))
        {
            // Après l'image où la vue se pose : sa dernière image n'attend pas l'aperçu.
            _ = Dispatcher.BeginInvoke(DispatcherPriority.Background, ShowPreview);
        }
    }

    /// <summary>
    /// La vue est posée : l'aperçu se construit, encore caché, puis paraît en fondu une fois mis en page (sa feuille
    /// s'ajuste à la place après une première mise en page, qu'on ne doit pas voir).
    /// </summary>
    internal void ShowPreview()
    {
        if (!_previewWaits)
        {
            return;
        }
        _previewWaits = false;
        DependencyPropertyDescriptor.FromProperty(Transitions.IsArrivingProperty, typeof(UserControl)).RemoveValueChanged(this, OnArrivingChanged);
        PreviewHost.SetBinding(ContentProperty, new Binding(nameof(SheetsPageViewModel.Preview)));
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Background, RevealPreview);
    }

    /// <summary>L'aperçu, mis en page, paraît en fondu.</summary>
    internal void RevealPreview()
    {
        if (PreviewHost.Visibility == Visibility.Visible)
        {
            return;
        }
        PreviewHost.Visibility = Visibility.Visible;
        Transitions.Enter(PreviewHost, KyfRev.DesignSystem.DesignKeys.FastDuration, kind: KyfRev.DesignSystem.MotionKinds.Lists);
    }
}
