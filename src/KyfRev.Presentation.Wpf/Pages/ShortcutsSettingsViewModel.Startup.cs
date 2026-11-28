using CommunityToolkit.Mvvm.ComponentModel;
using KyfRev.Application.Model;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>« Première vue », dans « Démarrage et barre d'état » (rangée 36C).</summary>
public sealed partial class ShortcutsSettingsViewModel
{
    /// <summary>Les vues qui peuvent s'ouvrir avec kyfRev.</summary>
    public static IReadOnlyList<SettingChoice<StartView>> FirstViews { get; } =
    [
        new(StartView.Today, NewSettingsText.FirstViewToday),
        new(StartView.Sheets, NewSettingsText.FirstViewSheets),
        new(StartView.Last, NewSettingsText.FirstViewLast),
    ];

    /// <summary>La vue qui s'ouvre avec kyfRev.</summary>
    [ObservableProperty]
    public partial SettingChoice<StartView>? FirstView { get; set; }

    partial void OnFirstViewChanged(SettingChoice<StartView>? value)
    {
        if (value is not null && value.Value != _machine.Current.FirstView)
        {
            // La dernière vue ne se retient que tant qu'on la demande : choisir autre chose l'oublie.
            _machine.Update(preferences => preferences with { FirstView = value.Value, LastView = value.Value == StartView.Last ? preferences.LastView : string.Empty });
        }
    }
}
