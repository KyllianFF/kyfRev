using CommunityToolkit.Mvvm.ComponentModel;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// Le réglage de « Sûr ou hésitant, avant de voir » (rangée 32D), dans Paramètres › Révisions : la question avant de voir,
/// coupée au départ, et le signal d'un « sûr mais oublié » à la révision suivante. Retenu sur cet ordinateur dès qu'il change ;
/// rien n'est écrit dans le coffre.
/// </summary>
public sealed partial class ConfidenceSettingsViewModel : ObservableObject
{
    private readonly MachineSettings _machine;

    /// <summary>Le réglage, sur les préférences de cet ordinateur.</summary>
    public ConfidenceSettingsViewModel(MachineSettings machine)
    {
        ArgumentNullException.ThrowIfNull(machine);
        _machine = machine;
        Ask = machine.Current.AskConfidence;
        Signal = machine.Current.SignalSureButForgotten;
        machine.Changed += (_, _) =>
        {
            Ask = _machine.Current.AskConfidence;
            Signal = _machine.Current.SignalSureButForgotten;
        };
    }

    /// <summary>Avant de voir, dire si l'on est sûr.</summary>
    [ObservableProperty]
    public partial bool Ask { get; set; }

    /// <summary>Un « sûr mais oublié » est signalé à la révision suivante.</summary>
    [ObservableProperty]
    public partial bool Signal { get; set; }

    partial void OnAskChanged(bool value)
    {
        if (_machine.Current.AskConfidence != value)
        {
            _machine.Update(preferences => preferences with { AskConfidence = value });
        }
    }

    partial void OnSignalChanged(bool value)
    {
        if (_machine.Current.SignalSureButForgotten != value)
        {
            _machine.Update(preferences => preferences with { SignalSureButForgotten = value });
        }
    }
}
