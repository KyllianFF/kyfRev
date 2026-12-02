using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace KyfRev.Domain.Exercises;

/// <summary>Les types d'exercices livrés (rangée 33D).</summary>
public enum ExerciseKind
{
    /// <summary><c>type=sous-reseau</c> : une adresse et un masque ; réseau, diffusion, première adresse, nombre d'hôtes.</summary>
    Subnet,

    /// <summary><c>type=vlsm</c> : découper un réseau pour plusieurs besoins d'hôtes, du plus grand au plus petit.</summary>
    Vlsm,

    /// <summary><c>type=binaire</c> : du décimal au binaire, et dans l'autre sens.</summary>
    Binary,

    /// <summary><c>type=hexadecimal</c> : du décimal à l'hexadécimal, et dans l'autre sens.</summary>
    Hexadecimal,
}

/// <summary>
/// Un bloc <c>```exercice type=sous-reseau</c> d'une fiche : son type, et ses réglages, une ligne « clé: valeur » chacun. Le
/// bloc reste un bloc de code ordinaire dans le fichier ; rien n'y est jamais écrit : l'énoncé se tire à chaque révision.
/// </summary>
/// <param name="Kind">Le type ; rien s'il manque ou n'est pas connu.</param>
/// <param name="TypeText">Le type tel qu'il est écrit, pour le dire quand il n'est pas connu.</param>
/// <param name="Settings">Les réglages, par clé sans accent et en minuscules.</param>
public sealed record ExerciseBlock(ExerciseKind? Kind, string TypeText, ImmutableDictionary<string, string> Settings)
{
    /// <summary>Le langage du bloc de code : <c>exercice</c>.</summary>
    public const string Language = "exercice";

    /// <summary>Les noms des types, tels qu'ils s'écrivent après <c>type=</c>.</summary>
    public static ImmutableArray<string> TypeNames { get; } = ["sous-reseau", "vlsm", "binaire", "hexadecimal"];

    /// <summary>Le nom d'un type, tel qu'il s'écrit après <c>type=</c>.</summary>
    public static string NameOf(ExerciseKind kind) => TypeNames[(int)kind];

    /// <summary>
    /// Lit un bloc : <paramref name="arguments"/> est ce qui suit <c>exercice</c> sur la ligne d'ouverture (<c>type=vlsm</c>),
    /// <paramref name="body"/> son contenu. Les accents et la casse ne comptent pas (<c>type=Sous-réseau</c>) ; une ligne qui
    /// n'est pas « clé: valeur » est ignorée.
    /// </summary>
    public static ExerciseBlock Parse(string? arguments, string? body)
    {
        var typeText = string.Empty;
        foreach (var word in (arguments ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var equal = word.IndexOf('=', StringComparison.Ordinal);
            if (equal > 0 && Plain(word[..equal]) == "type")
            {
                typeText = word[(equal + 1)..].Trim('"', '\'');
            }
        }
        var plain = Plain(typeText);
        ExerciseKind? kind = plain switch
        {
            "sous-reseau" or "sous-reseaux" or "subnet" or "ipv4" => ExerciseKind.Subnet,
            "vlsm" => ExerciseKind.Vlsm,
            "binaire" => ExerciseKind.Binary,
            "hexadecimal" or "hexa" or "hex" => ExerciseKind.Hexadecimal,
            _ => null,
        };
        var settings = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        foreach (var line in (body ?? string.Empty).Split('\n'))
        {
            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0)
            {
                continue;
            }
            var key = Plain(line[..colon]);
            var value = line[(colon + 1)..].Trim();
            if (key.Length > 0 && value.Length > 0)
            {
                settings[key] = value;
            }
        }
        return new ExerciseBlock(kind, typeText, settings.ToImmutable());
    }

    /// <summary>Un réglage, sans accent et en minuscules ; rien s'il n'est pas écrit.</summary>
    public string? Setting(string key) => Settings.TryGetValue(key, out var value) ? Plain(value) : null;

    /// <summary>
    /// Un intervalle de masques ou de nombres : « /24 à /30 », « 24-30 », « /26 » ; bornes ramenées dans
    /// [<paramref name="lowest"/>, <paramref name="highest"/>] et remises dans l'ordre. Rien d'écrit : <paramref name="fallback"/>.
    /// </summary>
    public (int Low, int High) Range(string key, int lowest, int highest, (int Low, int High) fallback)
    {
        if (Setting(key) is not { } text)
        {
            return fallback;
        }
        var numbers = new List<int>();
        var current = new StringBuilder();
        foreach (var letter in text + " ")
        {
            if (char.IsAsciiDigit(letter))
            {
                current.Append(letter);
            }
            else if (current.Length > 0)
            {
                if (int.TryParse(current.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var number))
                {
                    numbers.Add(number);
                }
                current.Clear();
            }
        }
        if (numbers.Count == 0)
        {
            return fallback;
        }
        var low = Math.Clamp(numbers[0], lowest, highest);
        var high = Math.Clamp(numbers[^1], lowest, highest);
        return low <= high ? (low, high) : (high, low);
    }

    /// <summary>Un nombre, ramené dans [<paramref name="lowest"/>, <paramref name="highest"/>].</summary>
    public int Number(string key, int lowest, int highest, int fallback)
    {
        var (low, _) = Range(key, lowest, highest, (fallback, fallback));
        return low;
    }

    /// <summary>Le texte sans accent, en minuscules, sans espaces de bord.</summary>
    internal static string Plain(string text)
    {
        var decomposed = text.Trim().Normalize(NormalizationForm.FormD);
        var plain = new StringBuilder(decomposed.Length);
        foreach (var letter in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark)
            {
                plain.Append(char.ToLowerInvariant(letter));
            }
        }
        return plain.ToString().Normalize(NormalizationForm.FormC);
    }
}
