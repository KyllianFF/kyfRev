using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using KyfRev.DesignSystem.Controls;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>La fenêtre des actions sur une fiche, et ce qui a abouti : dans la fenêtre principale, au-dessus de toutes les vues.</summary>
internal sealed partial class SheetActionsView : UserControl
{
    public SheetActionsView()
    {
        InitializeComponent();
    }

    /// <summary>La réponse à la fenêtre part vers les actions.</summary>
    private void OnActionClosed(object sender, DialogClosedEventArgs e)
    {
        if (DataContext is SheetActionsViewModel actions)
        {
            actions.AnswerActionCommand.Execute(e.Choice == DialogChoice.Primary);
        }
    }

    /// <summary>« Enregistrer » écrit le groupe ; « Annuler » ou Échap ne change rien (rangée 33E).</summary>
    private void OnConfusablesClosed(object sender, DialogClosedEventArgs e)
    {
        if ((DataContext as SheetActionsViewModel)?.Confusables is not { } confusables)
        {
            return;
        }
        if (e.Choice == DialogChoice.Primary && confusables.SaveCommand.CanExecute(null))
        {
            confusables.SaveCommand.Execute(null);
        }
        else
        {
            confusables.CancelCommand.Execute(null);
        }
    }

    /// <summary>Le nom se tape tout de suite, s'il est vide ; sinon, on ajoute.</summary>
    private void OnConfusablesShown(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, () => (ConfusablesName.Text.Length == 0 ? ConfusablesName : ConfusablesQuery).Focus());
        }
    }

    /// <summary>Dans la recherche : ↓ mène aux propositions, Entrée ajoute la première.</summary>
    private void OnConfusablesQueryKey(object sender, KeyEventArgs e)
    {
        if ((DataContext as SheetActionsViewModel)?.Confusables is not { HasCandidates: true } confusables)
        {
            return;
        }
        if (e.Key == Key.Down)
        {
            ConfusablesCandidates.SelectedIndex = 0;
            (ConfusablesCandidates.ItemContainerGenerator.ContainerFromIndex(0) as UIElement)?.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            confusables.AddCommand.Execute(confusables.Candidates[0]);
            e.Handled = true;
        }
    }

    /// <summary>Un clic sur une proposition l'ajoute.</summary>
    private void OnCandidateClick(object sender, MouseButtonEventArgs e) => AddSelected();

    /// <summary>Entrée ou Espace sur une proposition l'ajoute ; la recherche reprend la main.</summary>
    private void OnCandidateKey(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Space)
        {
            AddSelected();
            e.Handled = true;
        }
    }

    private void AddSelected()
    {
        if (ConfusablesCandidates.SelectedItem is ConfusableRow row && (DataContext as SheetActionsViewModel)?.Confusables is { } confusables)
        {
            confusables.AddCommand.Execute(row);
            ConfusablesQuery.Focus();
        }
    }

    /// <summary>Le message s'en va : seul, ou d'un clic.</summary>
    private void OnDoneClosed(object sender, RoutedEventArgs e) => (DataContext as SheetActionsViewModel)?.DismissDoneCommand.Execute(null);

    /// <summary>Une étiquette proposée est prise ; la saisie reprend à sa suite.</summary>
    private void OnTagSuggestionClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: string tag } && DataContext is SheetActionsViewModel actions)
        {
            actions.TakeTagCommand.Execute(tag);
            ActionInputBox.Focus();
            ActionInputBox.CaretIndex = ActionInputBox.Text.Length;
        }
    }

    /// <summary>Un nom se saisit tout de suite : le champ prend le focus, son texte choisi, une fois la fenêtre ouverte.</summary>
    private void OnActionInputShown(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, () =>
            {
                ActionInputBox.Focus();
                ActionInputBox.SelectAll();
            });
        }
    }
}
