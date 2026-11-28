using CommunityToolkit.Mvvm.ComponentModel;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;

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

    /// <summary>
    /// kyfRev proposé à Windows pour les fichiers <c>.md</c> (rangée 35C), pour l'utilisateur seul ; rien sans lui (la galerie,
    /// les essais), et le réglage ne se montre pas.
    /// </summary>
    public IFileAssociation? Association
    {
        get;
        init
        {
            field = value;
            OpensMarkdown = value?.IsOffered ?? false;
        }
    }

    /// <summary>Le réglage se montre.</summary>
    public bool HasAssociation => Association is not null;

    /// <summary>kyfRev est proposé pour ouvrir les fichiers <c>.md</c> ; l'état vient de Windows, pas des préférences.</summary>
    [ObservableProperty]
    public partial bool OpensMarkdown { get; set; }

    partial void OnOpensMarkdownChanged(bool value)
    {
        if (Association is { } association && association.IsOffered != value)
        {
            association.Offer(value);
        }
    }

    partial void OnFirstViewChanged(SettingChoice<StartView>? value)
    {
        if (value is not null && value.Value != _machine.Current.FirstView)
        {
            // La dernière vue ne se retient que tant qu'on la demande : choisir autre chose l'oublie.
            _machine.Update(preferences => preferences with { FirstView = value.Value, LastView = value.Value == StartView.Last ? preferences.LastView : string.Empty });
        }
    }
}
