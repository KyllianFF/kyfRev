using CommunityToolkit.Mvvm.ComponentModel;
using KyfRev.Application.Model;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// Les cartes « Écriture » (le correcteur et ses langues) et « Impression » (ce que la fenêtre Imprimer propose d'abord) de
/// la section « Feuilles » (rangée 36C). Retenues sur cet ordinateur.
/// </summary>
public sealed partial class SheetsSettingsViewModel
{
    /// <summary>Les langues du correcteur.</summary>
    public static IReadOnlyList<SettingChoice<SpellingLanguages>> SpellingChoices { get; } =
    [
        new(SpellingLanguages.French, NewSettingsText.LanguagesFrench),
        new(SpellingLanguages.FrenchAndEnglish, NewSettingsText.LanguagesBoth),
        new(SpellingLanguages.English, NewSettingsText.LanguagesEnglish),
    ];

    /// <summary>Les marges proposées d'abord à l'impression.</summary>
    public static IReadOnlyList<SettingChoice<PrintMarginChoice>> PrintMarginChoices { get; } =
    [
        new(PrintMarginChoice.Sheet, NewSettingsText.PrintMarginsSheet),
        new(PrintMarginChoice.Narrow, NewSettingsText.PrintMarginsNarrow),
        new(PrintMarginChoice.Normal, NewSettingsText.PrintMarginsNormal),
        new(PrintMarginChoice.Wide, NewSettingsText.PrintMarginsWide),
    ];

    /// <summary>Le papier sur lequel s'imprime une fiche sans fin.</summary>
    public static IReadOnlyList<SettingChoice<PageFormat>> EndlessFormats { get; } =
    [
        new(PageFormat.A4, "A4"),
        new(PageFormat.A5, "A5"),
        new(PageFormat.A6, "A6"),
    ];

    /// <summary>Le correcteur souligne les fautes.</summary>
    [ObservableProperty]
    public partial bool SpellCheck { get; set; } = true;

    /// <summary>Ses langues.</summary>
    [ObservableProperty]
    public partial SettingChoice<SpellingLanguages>? SpellLanguages { get; set; }

    /// <summary>Le recto verso proposé d'abord.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOneSided), nameof(IsLongEdge), nameof(IsShortEdge))]
    public partial PrintDuplex Duplex { get; set; }

    /// <summary>Recto seul.</summary>
    public bool IsOneSided
    {
        get => Duplex == PrintDuplex.None;
        set => ChooseDuplex(value, PrintDuplex.None);
    }

    /// <summary>Bord long.</summary>
    public bool IsLongEdge
    {
        get => Duplex == PrintDuplex.LongEdge;
        set => ChooseDuplex(value, PrintDuplex.LongEdge);
    }

    /// <summary>Bord court.</summary>
    public bool IsShortEdge
    {
        get => Duplex == PrintDuplex.ShortEdge;
        set => ChooseDuplex(value, PrintDuplex.ShortEdge);
    }

    /// <summary>Les numéros de page s'impriment.</summary>
    [ObservableProperty]
    public partial bool PrintNumbers { get; set; } = true;

    /// <summary>Les marges proposées d'abord.</summary>
    [ObservableProperty]
    public partial SettingChoice<PrintMarginChoice>? PrintMargins { get; set; }

    /// <summary>Le papier d'une fiche sans fin.</summary>
    [ObservableProperty]
    public partial SettingChoice<PageFormat>? EndlessFormat { get; set; }

    private void ChooseDuplex(bool chosen, PrintDuplex duplex)
    {
        if (chosen)
        {
            Duplex = duplex;
        }
    }

    private void ShowWriting(MachinePreferences current)
    {
        SpellCheck = current.SpellCheck;
        SpellLanguages = SpellingChoices.First(choice => choice.Value == current.SpellLanguages);
        Duplex = current.Print.Duplex;
        PrintNumbers = current.Print.Numbers;
        PrintMargins = PrintMarginChoices.First(choice => choice.Value == current.Print.Margins);
        EndlessFormat = EndlessFormats.FirstOrDefault(choice => choice.Value == current.Print.Endless) ?? EndlessFormats[0];
    }

    private void RememberWriting()
    {
        if (_showing || SpellLanguages is null || PrintMargins is null || EndlessFormat is null)
        {
            return;
        }
        var (check, languages) = (SpellCheck, SpellLanguages.Value);
        var print = new PrintDefaults(Duplex, PrintNumbers, PrintMargins.Value, EndlessFormat.Value);
        _machine.Update(preferences => preferences with { SpellCheck = check, SpellLanguages = languages, Print = print });
    }

    partial void OnSpellCheckChanged(bool value) => RememberWriting();

    partial void OnSpellLanguagesChanged(SettingChoice<SpellingLanguages>? value) => RememberWriting();

    partial void OnDuplexChanged(PrintDuplex value) => RememberWriting();

    partial void OnPrintNumbersChanged(bool value) => RememberWriting();

    partial void OnPrintMarginsChanged(SettingChoice<PrintMarginChoice>? value) => RememberWriting();

    partial void OnEndlessFormatChanged(SettingChoice<PageFormat>? value) => RememberWriting();
}
