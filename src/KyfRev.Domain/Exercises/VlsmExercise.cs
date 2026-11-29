using System.Collections.Immutable;
using System.Globalization;

namespace KyfRev.Domain.Exercises;

/// <summary>
/// <c>type=vlsm</c> : découper un réseau pour plusieurs besoins d'hôtes, du plus grand au plus petit, chacun à la suite du
/// précédent. Réglages : <c>reseau: /24</c> (de /16 à /28), <c>besoins: 3</c> (de 2 à 5), <c>adresses: privées</c> ou
/// <c>toutes</c>.
/// </summary>
internal static class VlsmExercise
{
    /// <summary>Le préfixe du réseau à découper, au départ.</summary>
    internal static readonly (int Low, int High) DefaultBase = (24, 24);

    /// <summary>Le nombre de besoins, au départ.</summary>
    internal const int DefaultNeeds = 3;

    /// <summary>Un énoncé.</summary>
    public static Exercise Draw(ExerciseRandom random, ExerciseBlock block)
    {
        var (low, high) = block.Range("reseau", 16, 28, DefaultBase);
        var prefix = random.Between(low, high);
        var needs = block.Number("besoins", 2, 5, DefaultNeeds);
        var everywhere = block.Setting("adresses") is { } addresses && addresses.StartsWith("tout", StringComparison.Ordinal);
        var network = SubnetExercise.Pick(random, prefix, everywhere) & Ipv4.Mask(prefix);
        return Of(network, prefix, Needs(random, 32 - prefix, needs));
    }

    /// <summary>
    /// Des besoins qui tiennent dans un bloc de 2 puissance <paramref name="space"/> adresses : chacun plus petit que le bloc
    /// entier, tous différents, et chacun plus que la moitié de son sous-réseau (sinon un plus petit suffirait).
    /// </summary>
    internal static ImmutableArray<int> Needs(ExerciseRandom random, int space, int wanted)
    {
        var remaining = 1L << space;
        var hosts = new List<int>();
        for (var rank = 0; rank < wanted; rank++)
        {
            var reserve = 4L * (wanted - rank - 1);
            var largest = Math.Min(space - 1, (int)Math.Floor(Math.Log2(Math.Max(1, remaining - reserve))));
            if (largest < 2)
            {
                break;
            }
            var bits = random.Between(2, largest);
            var lowest = (1 << (bits - 1)) - 1;
            var highest = (1 << bits) - 2;
            var free = Enumerable.Range(lowest, highest - lowest + 1).Where(count => !hosts.Contains(count)).ToList();
            if (free.Count == 0)
            {
                continue;
            }
            hosts.Add(free[random.Between(0, free.Count - 1)]);
            remaining -= 1L << bits;
        }
        if (hosts.Count < 2)
        {
            hosts = [(1 << (space - 1)) - 2, (1 << (space - 2)) - 2];
        }
        return [.. hosts];
    }

    /// <summary>Les bits d'hôte qu'il faut pour <paramref name="hosts"/> hôtes : le réseau et la diffusion en plus.</summary>
    internal static int BitsFor(int hosts)
    {
        var bits = 2;
        while ((1L << bits) < hosts + 2L)
        {
            bits++;
        }
        return bits;
    }

    /// <summary>L'exercice de ce réseau et de ces besoins, dans l'ordre où l'énoncé les donne.</summary>
    internal static Exercise Of(uint network, int prefix, ImmutableArray<int> needs)
    {
        var given = $"{Ipv4.Format(network)}/{prefix.ToString(CultureInfo.InvariantCulture)}";
        var statement = ImmutableArray.CreateBuilder<ExercisePart>();
        statement.Add(new("Découpez "));
        statement.Add(new(given, ExerciseStyle.Value));
        statement.Add(new(" en sous-réseaux pour "));
        for (var index = 0; index < needs.Length; index++)
        {
            if (index > 0)
            {
                statement.Add(new(index == needs.Length - 1 ? " et " : ", "));
            }
            statement.Add(new(needs[index].ToString(CultureInfo.InvariantCulture), ExerciseStyle.Value));
        }
        statement.Add(new(" hôtes, du plus grand au plus petit, chacun à la suite du précédent."));

        var ordered = needs.OrderDescending().ToImmutableArray();
        var fields = ImmutableArray.CreateBuilder<ExerciseField>(ordered.Length);
        var steps = ImmutableArray.CreateBuilder<ImmutableArray<ExercisePart>>(ordered.Length + 1);
        steps.Add([new($"Du plus grand au plus petit : {ExerciseDraw.List([.. ordered.Select(count => count.ToString(CultureInfo.InvariantCulture))])}.")]);
        var cursor = network;
        var subnets = new List<(uint Start, int Prefix)>();
        foreach (var hosts in ordered)
        {
            var bits = BitsFor(hosts);
            var subnetPrefix = 32 - bits;
            var size = 1L << bits;
            var end = (uint)(cursor + size - 1);
            var label = $"{Ipv4.Format(cursor)}/{subnetPrefix.ToString(CultureInfo.InvariantCulture)}";
            fields.Add(new ExerciseField($"Sous-réseau pour {hosts.ToString(CultureInfo.InvariantCulture)} hôtes", label, AnswerFormat.Network, steps.Count));
            steps.Add(
            [
                new($"{hosts.ToString(CultureInfo.InvariantCulture)} hôtes", ExerciseStyle.Value),
                new($" : {hosts.ToString(CultureInfo.InvariantCulture)} + 2 = {(hosts + 2).ToString(CultureInfo.InvariantCulture)} adresses, il faut 2"),
                new(bits.ToString(CultureInfo.InvariantCulture), ExerciseStyle.Superscript),
                new($" = {ExerciseDraw.Number(size)} : "),
                new($"/{subnetPrefix.ToString(CultureInfo.InvariantCulture)}", ExerciseStyle.Value),
                new($", de {Ipv4.Format(cursor)} à {Ipv4.Format(end)}."),
            ]);
            subnets.Add((cursor, subnetPrefix));
            cursor = end + 1;
        }
        var all = subnets.ToImmutableArray();
        return new Exercise(ExerciseKind.Vlsm, statement.ToImmutable(), fields.MoveToImmutable(), steps.MoveToImmutable(), (field, typed) => Diagnose(field, typed, ordered, all));
    }

    /// <summary>D'où vient une réponse fausse : un préfixe trop grand ou trop petit, ou un bloc qui ne commence pas au bon endroit.</summary>
    private static string? Diagnose(int field, string typed, ImmutableArray<int> ordered, ImmutableArray<(uint Start, int Prefix)> subnets)
    {
        var (start, prefix) = subnets[field];
        var example = $"{Ipv4.Format(start)}/{prefix.ToString(CultureInfo.InvariantCulture)}";
        if (!ExerciseAnswers.TryNetwork(typed, out var given))
        {
            return typed.TrimStart().StartsWith('/')
                ? $"Donnez aussi l'adresse où le bloc commence, comme « {example} »."
                : $"« {typed} » n'est pas un réseau : une adresse, une barre et un préfixe, comme « {example} ».";
        }
        var hosts = ordered[field];
        var typedPrefix = given.Prefix.ToString(CultureInfo.InvariantCulture);
        if (given.Prefix != prefix)
        {
            var room = given.Prefix >= 31 ? 0 : Ipv4.Size(given.Prefix) - 2;
            return room < hosts
                ? $"Votre /{typedPrefix} ne laisse que {ExerciseDraw.Number(room)} hôtes : trop peu pour {hosts.ToString(CultureInfo.InvariantCulture)}."
                : $"Votre /{typedPrefix} laisse {ExerciseDraw.Number(room)} hôtes : /{prefix.ToString(CultureInfo.InvariantCulture)} suffit, avec {ExerciseDraw.Number(Ipv4.Size(prefix) - 2)}.";
        }
        return field == 0
            ? $"Le premier bloc commence au début du réseau : à {Ipv4.Format(start)}."
            : $"Ce bloc commence juste après le précédent : à {Ipv4.Format(start)}.";
    }
}
