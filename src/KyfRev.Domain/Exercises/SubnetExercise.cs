using System.Collections.Immutable;
using System.Globalization;

namespace KyfRev.Domain.Exercises;

/// <summary>
/// <c>type=sous-reseau</c> : une adresse et son préfixe ; on demande le réseau, la diffusion, la première adresse utilisable et le
/// nombre d'hôtes. Réglages : <c>masques: /24 à /30</c> (de /8 à /30), <c>adresses: privées</c> ou <c>toutes</c>.
/// </summary>
internal static class SubnetExercise
{
    /// <summary>Les masques au départ.</summary>
    internal static readonly (int Low, int High) DefaultMasks = (24, 30);

    /// <summary>Les plages privées (RFC 1918) : leur début et leur préfixe.</summary>
    private static readonly (uint Start, int Prefix)[] Private = [(0x0A00_0000, 8), (0xAC10_0000, 12), (0xC0A8_0000, 16)];

    private static readonly string[] OctetNames = ["Le premier octet", "Le deuxième octet", "Le troisième octet", "Le dernier octet"];

    /// <summary>Un énoncé.</summary>
    public static Exercise Draw(ExerciseRandom random, ExerciseBlock block)
    {
        var (low, high) = block.Range("masques", 8, 30, DefaultMasks);
        var prefix = random.Between(low, high);
        var everywhere = block.Setting("adresses") is { } addresses && addresses.StartsWith("tout", StringComparison.Ordinal);
        var mask = Ipv4.Mask(prefix);
        var network = Pick(random, prefix, everywhere) & mask;
        var size = Ipv4.Size(prefix);
        var address = network + (uint)random.Between(1, (int)Math.Min(size - 2, int.MaxValue));
        return Of(address, prefix);
    }

    /// <summary>L'exercice d'une adresse et d'un préfixe (de /8 à /30), avec sa correction.</summary>
    internal static Exercise Of(uint address, int prefix)
    {
        var mask = Ipv4.Mask(prefix);
        var network = address & mask;
        var broadcast = network | ~mask;
        var first = network + 1;
        var last = broadcast - 1;
        var hostBits = 32 - prefix;
        var size = Ipv4.Size(prefix);
        var hosts = size - 2;
        var given = $"{Ipv4.Format(address)}/{prefix.ToString(CultureInfo.InvariantCulture)}";
        ImmutableArray<ExercisePart> statement = [new("Un poste a l'adresse "), new(given, ExerciseStyle.Value), new(".")];
        ImmutableArray<ExerciseField> fields =
        [
            new("Adresse du réseau", Ipv4.Format(network), AnswerFormat.Address, 2),
            new("Adresse de diffusion", Ipv4.Format(broadcast), AnswerFormat.Address, 2),
            new("Première adresse utilisable", Ipv4.Format(first), AnswerFormat.Address, 2),
            new("Nombre d'hôtes utilisables", ExerciseDraw.Number(hosts), AnswerFormat.Number, 3),
        ];
        var steps = ImmutableArray.CreateBuilder<ImmutableArray<ExercisePart>>(4);
        steps.Add([new($"/{prefix.ToString(CultureInfo.InvariantCulture)}", ExerciseStyle.Value), new($" : {Plural(prefix, "bit")} pour le réseau, le masque vaut "), new(Ipv4.Format(mask), ExerciseStyle.Value), new(".")]);
        var range = $"Les adresses utilisables vont de {Ipv4.Format(first)} à {Ipv4.Format(last)}.";
        if (prefix % 8 == 0)
        {
            var whole = prefix / 8;
            steps.Add([new($"Le masque couvre {Plural(whole, "octet")} en entier : le réseau les garde, les octets suivants passent à 0, et à 255 pour la diffusion.")]);
            steps.Add([new("Réseau "), new(Ipv4.Format(network), ExerciseStyle.Value), new(", diffusion "), new(Ipv4.Format(broadcast), ExerciseStyle.Value), new($". {range}")]);
        }
        else
        {
            var index = prefix / 8;
            var octetMask = Ipv4.Octet(mask, index);
            var step = 256 - octetMask;
            var value = Ipv4.Octet(address, index);
            var start = value - (value % step);
            steps.Add([new($"{OctetNames[index]} avance par pas de 256 − {octetMask.ToString(CultureInfo.InvariantCulture)} = "), new(step.ToString(CultureInfo.InvariantCulture), ExerciseStyle.Value), new($" : {Multiples(step, start)}.")]);
            var after = index < 3 ? " (les octets suivants passent à 0, et à 255 pour la diffusion)" : string.Empty;
            steps.Add(
            [
                new(value.ToString(CultureInfo.InvariantCulture), ExerciseStyle.Value),
                new($" est entre {start.ToString(CultureInfo.InvariantCulture)} et {(start + step - 1).ToString(CultureInfo.InvariantCulture)}{after} : réseau "),
                new(Ipv4.Format(network), ExerciseStyle.Value),
                new(", diffusion "),
                new(Ipv4.Format(broadcast), ExerciseStyle.Value),
                new($". {range}"),
            ]);
        }
        steps.Add(
        [
            new("Hôtes : 2"),
            new($"32 − {prefix.ToString(CultureInfo.InvariantCulture)}", ExerciseStyle.Superscript),
            new($" − 2 = {ExerciseDraw.Number(size)} − 2 = "),
            new(ExerciseDraw.Number(hosts), ExerciseStyle.Value),
            new("."),
        ]);
        return new Exercise(ExerciseKind.Subnet, statement, fields, steps.MoveToImmutable(), (field, typed) => Diagnose(field, typed, address, prefix));
    }

    /// <summary>D'où vient une réponse fausse : une adresse voisine qu'on confond souvent, ou un compte d'hôtes classique.</summary>
    private static string? Diagnose(int field, string typed, uint address, int prefix)
    {
        var mask = Ipv4.Mask(prefix);
        var network = address & mask;
        var broadcast = network | ~mask;
        if (field == 3)
        {
            if (ExerciseAnswers.Value(AnswerFormat.Number, typed) is not { } count)
            {
                return $"« {typed} » n'est pas un nombre.";
            }
            var size = Ipv4.Size(prefix);
            var shown = ExerciseDraw.Number(count);
            return count == size ? $"Votre {shown} compte aussi le réseau et la diffusion."
                : count == size - 1 ? $"Votre {shown} ne retire qu'une des deux adresses réservées : le réseau et la diffusion."
                : prefix < 30 && count == (size / 2) - 2 ? $"Votre {shown} est celui d'un /{(prefix + 1).ToString(CultureInfo.InvariantCulture)} : il reste 32 − {prefix.ToString(CultureInfo.InvariantCulture)} = {(32 - prefix).ToString(CultureInfo.InvariantCulture)} bits pour les hôtes."
                : prefix > 1 && count == (size * 2) - 2 ? $"Votre {shown} est celui d'un /{(prefix - 1).ToString(CultureInfo.InvariantCulture)} : il reste 32 − {prefix.ToString(CultureInfo.InvariantCulture)} = {(32 - prefix).ToString(CultureInfo.InvariantCulture)} bits pour les hôtes."
                : null;
        }
        if (!Ipv4.TryParse(typed, out var given))
        {
            return $"« {typed} » n'est pas une adresse IPv4 : quatre nombres de 0 à 255 séparés par des points.";
        }
        var text = Ipv4.Format(given);
        return field switch
        {
            0 when given == address => $"Votre {text} est l'adresse du poste : mettez à 0 les bits d'hôte.",
            0 when given == broadcast => $"Votre {text} est la diffusion : le réseau est la première adresse du bloc.",
            0 when given == network + 1 => $"Votre {text} est la première adresse utilisable : le réseau est juste avant.",
            1 when given == network => $"Votre {text} est le réseau : la diffusion est la dernière adresse du bloc.",
            1 when given == broadcast + 1 => $"Votre {text} est déjà le réseau suivant : la diffusion est juste avant.",
            1 when given == broadcast - 1 => $"Votre {text} est la dernière adresse utilisable : la diffusion vient juste après.",
            2 when given == network => $"Votre {text} est l'adresse du réseau : la première utilisable vient juste après.",
            2 when given == address => $"Votre {text} est l'adresse du poste, pas la première du bloc.",
            _ when (given & mask) != network => $"Votre {text} n'est pas dans le bloc du poste : de {Ipv4.Format(network)} à {Ipv4.Format(broadcast)}.",
            _ => null,
        };
    }

    /// <summary>Le début du réseau : dans une plage privée qui tient le préfixe, ou n'importe où hors de 0, 127 et 224 et plus.</summary>
    internal static uint Pick(ExerciseRandom random, int prefix, bool everywhere)
    {
        if (everywhere)
        {
            var first = random.Between(1, 222);
            first = first == 127 ? 128 : first;
            return ((uint)first << 24) | (random.NextUInt32() & 0x00FF_FFFF);
        }
        var fitting = Private.Where(range => range.Prefix <= prefix).ToArray();
        var (start, rangePrefix) = fitting[random.Between(0, fitting.Length - 1)];
        return start | (random.NextUInt32() & ~Ipv4.Mask(rangePrefix));
    }

    /// <summary>« 0, 64, 128, 192 » ; un pas trop fin ne montre que les blocs autour de celui du poste.</summary>
    private static string Multiples(int step, int start)
    {
        var count = 256 / step;
        if (count <= 8)
        {
            return string.Join(", ", Enumerable.Range(0, count).Select(rank => (rank * step).ToString(CultureInfo.InvariantCulture)));
        }
        var around = new List<string>();
        if (start - step >= 0)
        {
            around.Add("…");
            around.Add((start - step).ToString(CultureInfo.InvariantCulture));
        }
        around.Add(start.ToString(CultureInfo.InvariantCulture));
        if (start + step < 256)
        {
            around.Add((start + step).ToString(CultureInfo.InvariantCulture));
            around.Add("…");
        }
        return string.Join(", ", around);
    }

    private static string Plural(int count, string word) => string.Create(CultureInfo.InvariantCulture, $"{count} {word}{(count > 1 ? "s" : string.Empty)}");
}
