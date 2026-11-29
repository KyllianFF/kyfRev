using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Reading;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Vue d'un passage ou d'une définition à réviser : la carte mémoire.</summary>
internal sealed partial class PassagePage : UserControl
{
    public PassagePage()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        KeyDown += OnKeyDown;
    }

    /// <summary>
    /// Avant de voir (rangée 32D) : 1 dit « Sûr », 2 « Hésitant », Entrée affiche sans rien dire. Dans le champ de la réponse,
    /// les touches s'écrivent : Entrée y compare, comme avant.
    /// </summary>
    private void OnKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (DataContext is not PassagePageViewModel { ShowsConfidence: true } page || e.OriginalSource is System.Windows.Controls.Primitives.TextBoxBase
            || System.Windows.Input.Keyboard.Modifiers != System.Windows.Input.ModifierKeys.None)
        {
            return;
        }
        switch (e.Key)
        {
            case System.Windows.Input.Key.D1 or System.Windows.Input.Key.NumPad1:
                e.Handled = true;
                page.SureCommand.Execute(null);
                break;
            case System.Windows.Input.Key.D2 or System.Windows.Input.Key.NumPad2:
                e.Handled = true;
                page.HesitantCommand.Execute(null);
                break;
            case System.Windows.Input.Key.Enter when e.OriginalSource is not System.Windows.Controls.Primitives.ButtonBase:
                e.Handled = true;
                page.RevealCommand.Execute(null);
                break;
        }
    }

    /// <summary>La réponse à la confirmation (révision en avance, J0, archivage) part vers la barre de révision.</summary>
    private void OnConfirmationClosed(object sender, DialogClosedEventArgs e)
    {
        if (DataContext is PassagePageViewModel { Review: { } review })
        {
            review.AnswerCommand.Execute(e.Choice == DialogChoice.Primary);
        }
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is PassagePageViewModel old)
        {
            old.PropertyChanged -= OnPageChanged;
        }
        if (e.NewValue is PassagePageViewModel page)
        {
            page.PropertyChanged += OnPageChanged;
        }
        ShowAnswer();
    }

    private void OnPageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PassagePageViewModel.Answer))
        {
            ShowAnswer();
        }
    }

    /// <summary>La comparaison de la réponse tapée, sous l'explication ou le passage (rangée 33A).</summary>
    private void ShowAnswer() =>
        AnswerResult.Content = DataContext is PassagePageViewModel { Answer: { } answer } page
            ? AnswerResults.Build(answer, compact: false, _ => page.AcceptCommand.Execute(null))
            : null;
}
