using System.Globalization;
using System.Text;
using KyfRev.Domain.Randomness;

namespace KyfRev.Domain.Exercises;

/// <summary>
/// Tire l'énoncé d'un bloc <c>exercice</c>. La graine est le jour et l'identifiant du bloc (la fiche et son rang parmi ses
/// exercices) : rouvrir la fiche le même jour redonne le même énoncé, le lendemain en donne un autre. « Un autre énoncé »
/// passe à la variante suivante du même jour.
/// </summary>
public static class ExerciseDraw
{
    private const ulong FnvOffsetBasis = 0xCBF2_9CE4_8422_2325;
    private const ulong FnvPrime = 0x0000_0100_0000_01B3;

    /// <summary>
    /// La graine d'un énoncé : FNV-1a 64 bits du texte « AAAA-MM-JJ|identifiant|variante », en UTF-8.
    /// </summary>
    public static ulong Seed(DateOnly day, string blockId, int variant)
    {
        ArgumentNullException.ThrowIfNull(blockId);
        var text = string.Create(CultureInfo.InvariantCulture, $"{day:yyyy-MM-dd}|{blockId}|{variant}");
        var hash = FnvOffsetBasis;
        foreach (var octet in Encoding.UTF8.GetBytes(text))
        {
            hash = unchecked((hash ^ octet) * FnvPrime);
        }
        return hash;
    }

    /// <summary>L'énoncé du bloc pour ce jour et cette variante ; rien si son type n'est pas connu.</summary>
    public static Exercise? Draw(ExerciseBlock block, DateOnly day, string blockId, int variant = 0)
    {
        ArgumentNullException.ThrowIfNull(block);
        return block.Kind is { } kind ? Draw(kind, block, Seed(day, blockId, variant)) : null;
    }

    /// <summary>L'énoncé d'un type, tiré de la graine <paramref name="seed"/>.</summary>
    public static Exercise Draw(ExerciseKind kind, ExerciseBlock block, ulong seed)
    {
        ArgumentNullException.ThrowIfNull(block);
        var random = new ExerciseRandom(seed);
        return kind switch
        {
            ExerciseKind.Subnet => SubnetExercise.Draw(random, block),
            ExerciseKind.Vlsm => VlsmExercise.Draw(random, block),
            ExerciseKind.Binary => ConversionExercise.Draw(random, block, hexadecimal: false),
            ExerciseKind.Hexadecimal => ConversionExercise.Draw(random, block, hexadecimal: true),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    /// <summary>« 60, 28 et 12 ».</summary>
    internal static string List(IReadOnlyList<string> items) => items.Count switch
    {
        0 => string.Empty,
        1 => items[0],
        _ => $"{string.Join(", ", items.Take(items.Count - 1))} et {items[^1]}",
    };

    /// <summary>Un nombre écrit à la française : 1 024 avec une espace fine insécable.</summary>
    internal static string Number(long value) => value.ToString("#,0", Numbers);

    private static readonly NumberFormatInfo Numbers = new() { NumberGroupSeparator = " ", NumberGroupSizes = [3] };
}

/// <summary>Le hasard reproductible d'un énoncé.</summary>
internal sealed class ExerciseRandom(ulong seed)
{
    private readonly ChaCha8Random _random = ChaCha8Random.FromSeed(seed);

    /// <summary>Un entier de <paramref name="low"/> à <paramref name="high"/>, bornes comprises.</summary>
    public int Between(int low, int high) => low + _random.NextBounded(high - low + 1);

    /// <summary>Un entier de 32 bits.</summary>
    public uint NextUInt32() => (uint)_random.NextUInt64();

    /// <summary>Pile ou face.</summary>
    public bool Coin() => _random.NextBounded(2) == 1;
}
