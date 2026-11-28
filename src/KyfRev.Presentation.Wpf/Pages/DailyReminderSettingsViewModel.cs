using System.Globalization;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// Le réglage du rappel du jour (rangée 32E), dans Paramètres › Démarrage et barre d'état : coupé ou non, et son heure.
/// Retenu sur cet ordinateur dès qu'il change.
/// </summary>
public sealed partial class DailyReminderSettingsViewModel : ObservableObject
{
    private readonly MachineSettings _machine;

    /// <summary>Le réglage, sur les préférences de cet ordinateur.</summary>
    public DailyReminderSettingsViewModel(MachineSettings machine)
    {
        ArgumentNullException.ThrowIfNull(machine);
        _machine = machine;
        IsOn = machine.Current.DailyReminder;
        Time = Written(machine.Current.DailyReminderTime);
        machine.Changed += (_, _) => Follow();
    }

    /// <summary>Le rappel du jour est demandé.</summary>
    [ObservableProperty]
    public partial bool IsOn { get; set; }

    /// <summary>L'heure, telle que tapée : « 08:30 ».</summary>
    [ObservableProperty]
    public partial string Time { get; set; }

    /// <summary>Ce qui ne va pas dans l'heure tapée ; rien si elle se lit.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTimeError))]
    public partial string? TimeError { get; private set; }

    /// <summary>L'heure tapée ne se lit pas.</summary>
    public bool HasTimeError => TimeError is not null;

    /// <summary>« Il faut que kyfRev tourne, même réduit. Ordinateur éteint à 8 h 30 : … ».</summary>
    public string Running => DailyReminderText.RunningOf(_machine.Current.DailyReminderTime);

    /// <summary>« 08:30 », « 8:30 », « 8h30 », « 8 h 30 » ou « 8 h » ; rien pour ce qui ne se lit pas.</summary>
    internal static TimeOnly? Parse(string? text)
    {
        var match = TimePattern().Match(text?.Trim() ?? string.Empty);
        if (!match.Success)
        {
            return null;
        }
        var hour = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        var minute = match.Groups[2].Success ? int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) : 0;
        return hour < 24 && minute < 60 ? new TimeOnly(hour, minute) : null;
    }

    partial void OnIsOnChanged(bool value) => _machine.Update(preferences => preferences with { DailyReminder = value });

    partial void OnTimeChanged(string value)
    {
        if (Parse(value) is not { } time)
        {
            TimeError = DailyReminderText.TimeError;
            return;
        }
        TimeError = null;
        // Le jour déjà dit reste retenu : changer l'heure ne fait pas venir un second rappel le même jour.
        _machine.Update(preferences => preferences with { DailyReminderTime = time });
        OnPropertyChanged(nameof(Running));
    }

    private static string Written(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    private void Follow()
    {
        var current = _machine.Current;
        IsOn = current.DailyReminder;
        if (!HasTimeError && Parse(Time) != current.DailyReminderTime)
        {
            Time = Written(current.DailyReminderTime);
        }
        OnPropertyChanged(nameof(Running));
    }

    [GeneratedRegex(@"^(\d{1,2})\s*(?:[:h]\s*(\d{2})?)?$", RegexOptions.IgnoreCase)]
    private static partial Regex TimePattern();
}
