using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;

namespace KyfRev.Domain.Exercises;

/// <summary>
/// <c>type=binaire</c> et <c>type=hexadecimal</c> : quelques nombres à convertir, dans un sens ou dans l'autre. Réglages :
/// <c>bits: 8</c> (de 4 à 16) pour le binaire, <c>chiffres: 2</c> (de 1 à 4) pour l'hexadécimal, <c>questions: 3</c> (de 1 à 6).
/// </summary>
internal static class ConversionExercise
{
    /// <summary>Les bits d'un nombre binaire, au départ.</summary>
    internal const int DefaultBits = 8;

    /// <summary>Les chiffres d'un nombre hexadécimal, au départ.</summary>
    internal const int DefaultDigits = 2;

    /// <summary>Les nombres à convertir, au départ.</summary>
    internal const int DefaultQuestions = 3;

    /// <summary>Un énoncé.</summary>
    public static Exercise Draw(ExerciseRandom random, ExerciseBlock block, bool hexadecimal)
    {
        var questions = block.Number("questions", 1, 6, DefaultQuestions);
        int low;
        int high;
        int width;
        if (hexadecimal)
        {
            width = block.Number("chiffres", 1, 4, DefaultDigits);
            low = width == 1 ? 2 : 1 << (4 * (width - 1));
            high = (1 << (4 * width)) - 1;
        }
        else
        {
            width = block.Number("bits", 4, 16, DefaultBits);
            low = 1 << (width - 2);
            high = (1 << width) - 1;
        }
        var asked = new List<(int Value, bool ToBase)>();
        while (asked.Count < questions && asked.Count < high - low + 1)
        {
            var value = random.Between(low, high);
            if (asked.TrueForAll(question => question.Value != value))
            {
                asked.Add((value, random.Coin()));
            }
        }
        return Of(hexadecimal, width, [.. asked]);
    }

    /// <summary>L'exercice de ces nombres : vers la base (binaire ou hexadécimal), ou vers le décimal.</summary>
    internal static Exercise Of(bool hexadecimal, int width, ImmutableArray<(int Value, bool ToBase)> asked)
    {
        var fields = ImmutableArray.CreateBuilder<ExerciseField>(asked.Length);
        var steps = ImmutableArray.CreateBuilder<ImmutableArray<ExercisePart>>(asked.Length);
        var format = hexadecimal ? AnswerFormat.Hexadecimal : AnswerFormat.Binary;
        foreach (var (value, toBase) in asked)
        {
            var written = Written(hexadecimal, width, value);
            var decimalText = value.ToString(CultureInfo.InvariantCulture);
            fields.Add(toBase
                ? new ExerciseField($"{decimalText} en {(hexadecimal ? "hexadécimal" : "binaire")}", written, format, steps.Count)
                : new ExerciseField($"{written} en décimal", decimalText, AnswerFormat.Number, steps.Count));
            steps.Add(hexadecimal ? HexStep(value, written, toBase) : BinaryStep(value, written, toBase));
        }
        ImmutableArray<ExercisePart> statement = [new(hexadecimal
            ? "Convertissez chaque nombre, de tête ou sur papier : du décimal à l'hexadécimal, ou l'inverse."
            : "Convertissez chaque nombre, de tête ou sur papier : du décimal au binaire, ou l'inverse.")];
        var kind = hexadecimal ? ExerciseKind.Hexadecimal : ExerciseKind.Binary;
        return new Exercise(kind, statement, fields.MoveToImmutable(), steps.MoveToImmutable(), (field, typed) => Diagnose(hexadecimal, asked[field], typed));
    }

    /// <summary>« 11001000 » sur ses bits (par groupes de quatre au-delà de 8), ou « 0xAC ».</summary>
    internal static string Written(bool hexadecimal, int width, int value)
    {
        if (hexadecimal)
        {
            return "0x" + value.ToString($"X{width.ToString(CultureInfo.InvariantCulture)}", CultureInfo.InvariantCulture);
        }
        var bits = Convert.ToString(value, 2).PadLeft(width, '0');
        if (width <= 8)
        {
            return bits;
        }
        var groups = new List<string>();
        for (var end = bits.Length; end > 0; end -= 4)
        {
            groups.Insert(0, bits[Math.Max(0, end - 4)..end]);
        }
        return string.Join(" ", groups);
    }

    /// <summary>Les puissances de 2 qui font le nombre, de la plus grande à la plus petite.</summary>
    private static List<int> Powers(int value)
    {
        var powers = new List<int>();
        for (var bit = 30; bit >= 0; bit--)
        {
            if ((value & (1 << bit)) != 0)
            {
                powers.Add(1 << bit);
            }
        }
        return powers;
    }

    private static ImmutableArray<ExercisePart> BinaryStep(int value, string written, bool toBase)
    {
        var powers = Powers(value).Select(power => power.ToString(CultureInfo.InvariantCulture)).ToList();
        var sum = string.Join(" + ", powers);
        return toBase
            ? [new(value.ToString(CultureInfo.InvariantCulture), ExerciseStyle.Value), new($" = {sum} : un 1 pour {ExerciseDraw.List(powers)}, un 0 ailleurs, donc "), new(written, ExerciseStyle.Value), new(".")]
            : [new(written, ExerciseStyle.Value), new(powers.Count == 1 ? $" : un seul 1, qui vaut {sum}, donc " : $" : les 1 valent {ExerciseDraw.List(powers)}, donc {sum} = "), new(value.ToString(CultureInfo.InvariantCulture), ExerciseStyle.Value), new(".")];
    }

    private static ImmutableArray<ExercisePart> HexStep(int value, string written, bool toBase)
    {
        var digits = written[2..];
        if (toBase)
        {
            var divisions = new List<string>();
            var rest = value;
            do
            {
                var remainder = rest % 16;
                var quotient = rest / 16;
                var letter = remainder >= 10 ? $" ({Digit(remainder)})" : string.Empty;
                divisions.Add(string.Create(CultureInfo.InvariantCulture, $"{rest} ÷ 16 = {quotient} reste {remainder}{letter}"));
                rest = quotient;
            }
            while (rest > 0);
            var read = divisions.Count == 1 ? "le reste donne " : "les restes lus du dernier au premier donnent ";
            return [new(value.ToString(CultureInfo.InvariantCulture), ExerciseStyle.Value), new($" : {string.Join(" ; ", divisions)} : {read}"), new(written, ExerciseStyle.Value), new(".")];
        }
        var terms = new List<string>();
        var letters = new List<string>();
        for (var index = 0; index < digits.Length; index++)
        {
            var digit = Convert.ToInt32(digits[index].ToString(), 16);
            var weight = 1 << (4 * (digits.Length - 1 - index));
            if (digit == 0)
            {
                continue;
            }
            terms.Add(weight == 1 ? digit.ToString(CultureInfo.InvariantCulture) : string.Create(CultureInfo.InvariantCulture, $"{digit} × {weight}"));
            if (digit >= 10 && !letters.Contains($"{digits[index]} vaut {digit.ToString(CultureInfo.InvariantCulture)}"))
            {
                letters.Add($"{digits[index]} vaut {digit.ToString(CultureInfo.InvariantCulture)}");
            }
        }
        var note = letters.Count > 0 ? $" ({ExerciseDraw.List(letters)})" : string.Empty;
        return [new(written, ExerciseStyle.Value), new($" = {string.Join(" + ", terms)} = "), new(value.ToString(CultureInfo.InvariantCulture), ExerciseStyle.Value), new($"{note}.")];
    }

    private static char Digit(int value) => "0123456789ABCDEF"[value];

    /// <summary>D'où vient une réponse fausse : à l'envers, un bit oublié ou de trop, un nombre hexadécimal lu comme décimal.</summary>
    private static string? Diagnose(bool hexadecimal, (int Value, bool ToBase) question, string typed)
    {
        var (value, toBase) = question;
        var format = hexadecimal ? AnswerFormat.Hexadecimal : AnswerFormat.Binary;
        if (toBase)
        {
            if (ExerciseAnswers.Value(format, typed) is not { } given)
            {
                return hexadecimal
                    ? $"« {typed} » ne s'écrit pas en hexadécimal : des chiffres de 0 à 9 et des lettres de A à F."
                    : $"« {typed} » ne s'écrit pas en binaire : seulement des 0 et des 1.";
            }
            if (Reversed(hexadecimal, typed) == value)
            {
                return hexadecimal
                    ? "Votre réponse est à l'envers : le chiffre qui vaut le plus s'écrit à gauche."
                    : "Votre réponse est à l'envers : le bit qui vaut le plus s'écrit à gauche.";
            }
            return !hexadecimal && OneBit(given - value) is { } bit
                ? given > value ? $"Votre réponse vaut {given.ToString(CultureInfo.InvariantCulture)} : le bit de {bit.ToString(CultureInfo.InvariantCulture)} est à 1 de trop." : $"Votre réponse vaut {given.ToString(CultureInfo.InvariantCulture)} : il manque le bit de {bit.ToString(CultureInfo.InvariantCulture)}."
                : $"Votre réponse vaut {given.ToString(CultureInfo.InvariantCulture)} en décimal.";
        }
        if (ExerciseAnswers.Value(AnswerFormat.Number, typed) is not { } number)
        {
            return $"« {typed} » n'est pas un nombre décimal.";
        }
        var written = Written(hexadecimal, 1, value);
        if (hexadecimal && long.TryParse(written[2..], NumberStyles.None, CultureInfo.InvariantCulture, out var asDecimal) && asDecimal == number)
        {
            return $"Vous avez lu {written} comme un nombre décimal : chaque chiffre compte 16 fois plus que celui de sa droite.";
        }
        if (!hexadecimal && OneBit(number - value) is { } missing)
        {
            return number < value
                ? $"Il manque {missing.ToString(CultureInfo.InvariantCulture)} : le bit de {missing.ToString(CultureInfo.InvariantCulture)} est à 1."
                : $"{missing.ToString(CultureInfo.InvariantCulture)} de trop : le bit de {missing.ToString(CultureInfo.InvariantCulture)} est à 0.";
        }
        return null;
    }

    /// <summary>L'écart vaut une seule puissance de 2 : c'est elle ; rien sinon.</summary>
    private static long? OneBit(long difference)
    {
        var size = Math.Abs(difference);
        return size > 0 && BitOperations.IsPow2((ulong)size) ? size : null;
    }

    /// <summary>Ce que vaut la réponse lue à l'envers, quand elle a au moins deux chiffres ; rien sinon.</summary>
    private static long? Reversed(bool hexadecimal, string typed)
    {
        var plain = typed.Trim().Replace(" ", string.Empty, StringComparison.Ordinal);
        if (plain.StartsWith("0x", StringComparison.OrdinalIgnoreCase) || plain.StartsWith("0b", StringComparison.OrdinalIgnoreCase))
        {
            plain = plain[2..];
        }
        if (plain.Length < 2)
        {
            return null;
        }
        var reversed = new string([.. plain.Reverse()]);
        var value = ExerciseAnswers.Value(hexadecimal ? AnswerFormat.Hexadecimal : AnswerFormat.Binary, reversed);
        var straight = ExerciseAnswers.Value(hexadecimal ? AnswerFormat.Hexadecimal : AnswerFormat.Binary, plain);
        return value != straight ? value : null;
    }
}
