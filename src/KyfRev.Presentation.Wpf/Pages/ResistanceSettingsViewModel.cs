using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application.Model;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// Le réglage des éléments qui résistent (rangée 32B), dans Paramètres › Révisions : après combien d'oublis un élément est
/// signalé, et si « Aujourd'hui » le dit aussi. Retenu sur cet ordinateur dès qu'il change ; rien n'est écrit dans le coffre.
/// </summary>
public sealed partial class ResistanceSettingsViewModel : ObservableObject
{
    private readonly MachineSettings _machine;

    /// <summary>Le réglage, sur les préférences de cet ordinateur.</summary>
    public ResistanceSettingsViewModel(MachineSettings machine)
    {
        ArgumentNullException.ThrowIfNull(machine);
        _machine = machine;
        Threshold = machine.Current.ResistThreshold.ToString(CultureInfo.InvariantCulture);
        OnToday = machine.Current.ResistOnToday;
        machine.Changed += (_, _) => Follow();
    }

    /// <summary>Le seuil, tel que tapé.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasThresholdError))]
    public partial string Threshold { get; set; }

    /// <summary>« Aujourd'hui » dit aussi combien d'éléments résistent.</summary>
    [ObservableProperty]
    public partial bool OnToday { get; set; }

    /// <summary>Ce qui ne va pas dans le seuil tapé ; rien s'il est bon.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasThresholdError))]
    public partial string? ThresholdError { get; private set; }

    /// <summary>Le seuil tapé n'est pas un nombre accepté.</summary>
    public bool HasThresholdError => ThresholdError is not null;

    /// <summary>Les éléments qu'on a demandé de ne plus signaler.</summary>
    public int Dismissed => _machine.Current.ResistDismissedSet.Count;

    /// <summary>Des éléments sont écartés : ils peuvent être signalés de nouveau.</summary>
    public bool HasDismissed => Dismissed > 0;

    /// <summary>« Signaler de nouveau les 2 éléments écartés ».</summary>
    public string RestoreLabel => ResistanceText.RestoreDismissedOf(Dismissed);

    /// <summary>« Un nombre de 2 à 20. ».</summary>
    public static string ThresholdRange => $"Un nombre de {Resistance.MinimumThreshold} à {Resistance.MaximumThreshold}.";

    partial void OnThresholdChanged(string value)
    {
        if (!int.TryParse(value?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var threshold) || threshold < Resistance.MinimumThreshold || threshold > Resistance.MaximumThreshold)
        {
            ThresholdError = ThresholdRange;
            return;
        }
        ThresholdError = null;
        _machine.Update(preferences => preferences with { ResistThreshold = threshold });
    }

    partial void OnOnTodayChanged(bool value) => _machine.Update(preferences => preferences with { ResistOnToday = value });

    /// <summary>Signale de nouveau les éléments écartés.</summary>
    [RelayCommand]
    private void RestoreDismissed() => _machine.Update(preferences => preferences with { ResistDismissed = string.Empty });

    private void Follow()
    {
        var current = _machine.Current;
        if (!HasThresholdError && Threshold != current.ResistThreshold.ToString(CultureInfo.InvariantCulture))
        {
            Threshold = current.ResistThreshold.ToString(CultureInfo.InvariantCulture);
        }
        OnToday = current.ResistOnToday;
        OnPropertyChanged(nameof(Dismissed));
        OnPropertyChanged(nameof(HasDismissed));
        OnPropertyChanged(nameof(RestoreLabel));
    }
}
