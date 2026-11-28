using System.Globalization;
using System.Windows;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// La pastille « NOUVEAU » des réglages de la rangée 36C : montrée six semaines à partir du premier lancement de la version
/// qui les apporte, sur ce poste, puis plus jamais. Le premier jour est retenu avec la première utilisation.
/// </summary>
public static class NewSettings
{
    /// <summary>Le début du nom sous lequel le premier jour est retenu.</summary>
    public const string Mark = "nouveautes-36-";

    /// <summary>Le nombre de jours pendant lesquels la pastille se montre.</summary>
    public const int ShownDays = 42;

    /// <summary>La ressource qui montre ou cache toutes les pastilles (voir le style <c>Kyf.Badge.New</c>).</summary>
    public const string ResourceKey = "Kyf.Badge.NewShown";

    /// <summary>La pastille se montre encore ce jour-là ; le premier jour est retenu s'il ne l'était pas.</summary>
    public static bool AreShown(FirstUse memory, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(memory);
        if (memory.Starting(Mark) is not { } kept)
        {
            memory.Remember(Mark + today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            return true;
        }
        return DateOnly.TryParseExact(kept[Mark.Length..], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var first)
            && today < first.AddDays(ShownDays);
    }

    /// <summary>Montre ou cache toutes les pastilles de ces ressources.</summary>
    public static void Show(ResourceDictionary resources, bool shown)
    {
        ArgumentNullException.ThrowIfNull(resources);
        resources[ResourceKey] = shown ? Visibility.Visible : Visibility.Collapsed;
    }
}
