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
