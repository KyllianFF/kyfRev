using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// La carte d'un passage confié à l'assistant (rangée 47B). Le clavier y vient quand elle a quelque chose à demander ou à
/// offrir : Entrée prend le bouton en avant, Échap la ferme.
/// </summary>
internal sealed partial class AssistantPassageCard : UserControl
{
    public AssistantPassageCard()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            (e.OldValue as INotifyPropertyChanged)?.PropertyChanged -= OnChanged;
            (e.NewValue as INotifyPropertyChanged)?.PropertyChanged += OnChanged;
        };
    }

    /// <inheritdoc/>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.Key == Key.Escape && DataContext is AssistantSheetViewModel { IsOnPassage: true } assistant)
        {
            e.Handled = true;
            assistant.CancelPassageCommand.Execute(null);
        }
        base.OnPreviewKeyDown(e);
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AssistantSheetViewModel.PassagePhase) && sender is AssistantSheetViewModel assistant)
        {
            // Après la mise en page : le panneau de cet état vient d'être montré.
            Dispatcher.BeginInvoke(() => FocusOf(assistant.PassagePhase)?.Focus(), System.Windows.Threading.DispatcherPriority.Input);
        }
    }

    private UIElement? FocusOf(AssistantPassagePhase phase) => phase switch
    {
        AssistantPassagePhase.Writing => FreeBox,
        AssistantPassagePhase.Asking => StopButton,
        AssistantPassagePhase.Answered => ReplaceButton,
        AssistantPassagePhase.Failed => RetryButton,
        _ => null,
    };
}
