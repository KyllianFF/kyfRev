using KyfRev.Application.Model;
using KyfRev.Application.Ports;

namespace KyfRev.Presentation.Wpf.Editing;

/// <summary>
/// Le correcteur tel que « Feuilles › Écriture » le règle (rangée 36C) : coupé, il ne souligne rien ; il corrige en français,
/// en anglais, ou dans les deux, et alors un mot juste dans l'une des langues n'est pas souligné. Les réglages se relisent à
/// chaque demande : un changement vaut pour la vérification suivante.
/// </summary>
public sealed class ChosenSpelling : ISpelling
{
    private readonly ISpelling _french;
    private readonly ISpelling _english;
    private readonly Func<MachinePreferences> _preferences;

    /// <summary>Les deux correcteurs, et les réglages de ce poste qui disent lequel servir.</summary>
    public ChosenSpelling(ISpelling french, ISpelling english, Func<MachinePreferences> preferences)
    {
        ArgumentNullException.ThrowIfNull(french);
        ArgumentNullException.ThrowIfNull(english);
        ArgumentNullException.ThrowIfNull(preferences);
        _french = french;
        _english = english;
        _preferences = preferences;
    }

    /// <inheritdoc/>
    public bool AddsUntilClosing => _french.AddsUntilClosing;

    /// <inheritdoc/>
    public IReadOnlyList<SpellingMistake> Check(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var preferences = _preferences();
        if (!preferences.SpellCheck)
        {
            return [];
        }
        return preferences.SpellLanguages switch
        {
            SpellingLanguages.English => _english.Check(text),
            SpellingLanguages.FrenchAndEnglish => [.. _french.Check(text).Where(mistake => IsWrongIn(_english, text.Substring(mistake.Start, mistake.Length)))],
            _ => _french.Check(text),
        };
    }

    /// <inheritdoc/>
    public SpellingCorrection? Correct(string word)
    {
        ArgumentNullException.ThrowIfNull(word);
        var preferences = _preferences();
        if (!preferences.SpellCheck)
        {
            return null;
        }
        return preferences.SpellLanguages switch
        {
            SpellingLanguages.English => _english.Correct(word),
            SpellingLanguages.FrenchAndEnglish => IsWrongIn(_english, word) ? _french.Correct(word) : null,
            _ => _french.Correct(word),
        };
    }

    /// <inheritdoc/>
    public bool Add(string word) => _preferences().SpellLanguages == SpellingLanguages.English ? _english.Add(word) : _french.Add(word);

    private static bool IsWrongIn(ISpelling spelling, string word) => spelling.Check(word).Count > 0;
}
