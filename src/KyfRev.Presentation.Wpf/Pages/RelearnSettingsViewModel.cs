using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using KyfRev.Application.Model;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// Le réglage de « Réapprendre dans la séance » (rangée 32C), dans Paramètres › Révisions : les oublis reviennent-ils en fin
/// de séance, combien de fois chacun, et combien en tout. Retenu sur cet ordinateur dès qu'il change ; rien n'est écrit dans
/// le coffre.
/// </summary>
public sealed partial class RelearnSettingsViewModel : ObservableObject
{
    private readonly MachineSettings _machine;

    /// <summary>Le réglage, sur les préférences de cet ordinateur.</summary>
    public RelearnSettingsViewModel(MachineSettings machine)
    {
        ArgumentNullException.ThrowIfNull(machine);
        _machine = machine;
        var current = machine.Current;
        Enabled = current.RelearnInSession;
        Returns = current.RelearnReturns.ToString(CultureInfo.InvariantCulture);
        Maximum = current.RelearnMaximum.ToString(CultureInfo.InvariantCulture);
        machine.Changed += (_, _) => Follow();
    }

    /// <summary>Les oublis reviennent en fin de séance.</summary>
    [ObservableProperty]
    public partial bool Enabled { get; set; }

    /// <summary>Retours par élément, tels que tapés.</summary>
    [ObservableProperty]
    public partial string Returns { get; set; }

    /// <summary>Éléments revus à la fin, tels que tapés.</summary>
    [ObservableProperty]
    public partial string Maximum { get; set; }

    /// <summary>Ce qui ne va pas dans un nombre tapé ; rien s'ils sont bons.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    /// <summary>Un nombre tapé n'est pas accepté.</summary>
    public bool HasError => Error is not null;

    partial void OnEnabledChanged(bool value) => _machine.Update(preferences => preferences with { RelearnInSession = value });

    partial void OnReturnsChanged(string value)
    {
        if (Parse(value, RelearnRules.MinimumReturns, RelearnRules.MaximumReturns) is { } returns)
        {
            Error = null;
            _machine.Update(preferences => preferences with { RelearnReturns = returns });
        }
        else
        {
            Error = $"{RelearnText.Returns} : {RelearnText.RangeOf(RelearnRules.MinimumReturns, RelearnRules.MaximumReturns)}";
        }
    }

    partial void OnMaximumChanged(string value)
    {
        if (Parse(value, RelearnRules.MinimumMaximum, RelearnRules.MaximumMaximum) is { } maximum)
        {
            Error = null;
            _machine.Update(preferences => preferences with { RelearnMaximum = maximum });
        }
        else
        {
            Error = $"{RelearnText.Maximum} : {RelearnText.RangeOf(RelearnRules.MinimumMaximum, RelearnRules.MaximumMaximum)}";
        }
    }

    private static int? Parse(string? value, int minimum, int maximum) =>
        int.TryParse(value?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= minimum && number <= maximum ? number : null;

    private void Follow()
    {
        var current = _machine.Current;
        Enabled = current.RelearnInSession;
        if (!HasError)
        {
            if (Returns != current.RelearnReturns.ToString(CultureInfo.InvariantCulture))
            {
                Returns = current.RelearnReturns.ToString(CultureInfo.InvariantCulture);
            }
            if (Maximum != current.RelearnMaximum.ToString(CultureInfo.InvariantCulture))
            {
                Maximum = current.RelearnMaximum.ToString(CultureInfo.InvariantCulture);
            }
        }
    }
}
