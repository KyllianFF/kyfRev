using System.Globalization;
using System.Numerics;

namespace KyfRev.Domain.Exercises;

/// <summary>
/// Lire une réponse tapée : une adresse IPv4, un réseau, un nombre en décimal, en binaire ou en hexadécimal. Deux réponses sont
/// les mêmes quand elles valent la même chose : « 0xac » vaut « AC », « 0110 » vaut « 110 », « 192.168.010.001 » non (un zéro
/// de tête dans une adresse est refusé, comme le fait Windows).
/// </summary>
public static class ExerciseAnswers
{
    /// <summary>Les deux réponses valent la même chose, lues selon <paramref name="format"/>.</summary>
    public static bool Same(AnswerFormat format, string expected, string? typed)
    {
        ArgumentNullException.ThrowIfNull(expected);
        return typed is not null && format switch
        {
            AnswerFormat.Address => Ipv4.TryParse(typed, out var address) && Ipv4.TryParse(expected, out var wanted) && address == wanted,
            AnswerFormat.Network => TryNetwork(typed, out var network) && TryNetwork(expected, out var target) && network == target,
            _ => Value(format, typed) is { } value && Value(format, expected) is { } other && value == other,
        };
    }

    /// <summary>Un nombre lu selon <paramref name="format"/> (décimal, binaire ou hexadécimal) ; rien s'il ne se lit pas.</summary>
    public static long? Value(AnswerFormat format, string? text)
    {
        if (text is null)
        {
            return null;
        }
        var plain = text.Trim().Replace(" ", string.Empty, StringComparison.Ordinal).Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal);
        switch (format)
        {
            case AnswerFormat.Number:
                return long.TryParse(plain, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
            case AnswerFormat.Binary:
                if (plain.StartsWith("0b", StringComparison.OrdinalIgnoreCase))
                {
                    plain = plain[2..];
                }
                return plain.Length is > 0 and <= 62 && plain.All(letter => letter is '0' or '1') ? Convert.ToInt64(plain, 2) : null;
            case AnswerFormat.Hexadecimal:
                if (plain.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                {
                    plain = plain[2..];
                }
                else if (plain.EndsWith('h') || plain.EndsWith('H'))
                {
                    plain = plain[..^1];
                }
                return plain.Length is > 0 and <= 15 && long.TryParse(plain, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var hex) ? hex : null;
            default:
                return null;
        }
    }

    /// <summary>Un réseau tapé : « 192.168.10.0/26 », espaces permis autour de la barre ; le préfixe de 0 à 32.</summary>
    public static bool TryNetwork(string? text, out (uint Address, int Prefix) network)
    {
        network = default;
        if (text is null)
        {
            return false;
        }
        var slash = text.IndexOf('/', StringComparison.Ordinal);
        if (slash < 0 || !Ipv4.TryParse(text[..slash], out var address))
        {
            return false;
        }
        var rest = text[(slash + 1)..].Trim();
        if (!int.TryParse(rest, NumberStyles.None, CultureInfo.InvariantCulture, out var prefix) || prefix > 32)
        {
            return false;
        }
        network = (address, prefix);
        return true;
    }
}

/// <summary>Les adresses IPv4, en entiers de 32 bits.</summary>
public static class Ipv4
{
    /// <summary>Le masque d'un préfixe : /26 donne 255.255.255.192.</summary>
    public static uint Mask(int prefix)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(prefix);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(prefix, 32);
        return prefix == 0 ? 0u : uint.MaxValue << (32 - prefix);
    }

    /// <summary>Le nombre d'adresses d'un bloc de ce préfixe : 2 puissance (32 − préfixe).</summary>
    public static long Size(int prefix) => 1L << (32 - prefix);

    /// <summary>Le préfixe d'un masque contigu ; rien sinon.</summary>
    public static int? PrefixOf(uint mask)
    {
        var prefix = BitOperations.LeadingZeroCount(~mask);
        return Mask(prefix) == mask ? prefix : null;
    }

    /// <summary>« 172.16.45.130 ».</summary>
    public static string Format(uint address) => string.Create(
        CultureInfo.InvariantCulture,
        $"{address >> 24}.{(address >> 16) & 0xFF}.{(address >> 8) & 0xFF}.{address & 0xFF}");

    /// <summary>Lit une adresse : quatre nombres de 0 à 255, sans zéro de tête, séparés par des points ; espaces de bord permis.</summary>
    public static bool TryParse(string? text, out uint address)
    {
        address = 0;
        if (text is null)
        {
            return false;
        }
        var parts = text.Trim().Split('.');
        if (parts.Length != 4)
        {
            return false;
        }
        foreach (var part in parts)
        {
            if (part.Length is 0 or > 3 || (part.Length > 1 && part[0] == '0') || !part.All(char.IsAsciiDigit))
            {
                return false;
            }
            var value = int.Parse(part, NumberStyles.None, CultureInfo.InvariantCulture);
            if (value > 255)
            {
                return false;
            }
            address = (address << 8) | (uint)value;
        }
        return true;
    }

    /// <summary>Un octet de l'adresse, de 0 (le premier) à 3 (le dernier).</summary>
    public static int Octet(uint address, int index) => (int)((address >> (8 * (3 - index))) & 0xFF);
}
