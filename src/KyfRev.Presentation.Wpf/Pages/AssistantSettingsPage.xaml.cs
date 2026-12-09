using System.Windows.Controls;
using KyfRev.DesignSystem.Controls;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>L'onglet « Assistant » des Paramètres.</summary>
internal sealed partial class AssistantSettingsPage : UserControl
{
    public AssistantSettingsPage()
    {
        InitializeComponent();
    }

    /// <summary>La fenêtre d'un texte se ferme : « Enregistrer » le retient, tout autre choix le laisse comme il était.</summary>
    private void OnEditClosed(object sender, DialogClosedEventArgs e)
    {
        if (DataContext is AssistantSettingsViewModel model)
        {
            model.AnswerEditCommand.Execute(e.Choice == DialogChoice.Primary);
        }
    }
}
