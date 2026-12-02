using System.Globalization;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Un signe de l'indice : sa lettre, et s'il se voit. Un signe qui n'est ni lettre ni chiffre se voit toujours.</summary>
/// <param name="Sign">Le signe du texte caché.</param>
/// <param name="IsLetter">Une lettre ou un chiffre d'un mot : il a sa case.</param>
/// <param name="Shown">Il se voit à ce palier.</param>
public readonly record struct HintSign(char Sign, bool IsLetter, bool Shown);

/// <summary>
/// L'indice d'un trou quand on hésite (rangée 39, 39C avec les paliers de la 39B) : une part des lettres de chaque mot, tirées
/// au hasard, à leur place ; les autres ont une case vide. Trois paliers, 30 %, 50 % puis 70 % : un palier ajoute des lettres
/// à celles déjà montrées, il n'en change aucune. Un mot de 1 ou 2 lettres reste caché ; à partir de 3, au moins une lettre se
/// voit, jamais toutes. Un nombre compte comme un mot. Espaces, ponctuation et apostrophes se voient. Le tirage dépend du trou
/// et du jour : le même trou garde le même indice dans la journée, et en change à la révision suivante.
/// </summary>
public static class HoleHint
{
    /// <summary>La part des lettres de chaque mot montrée à chaque palier.</summary>
    public static IReadOnlyList<double> Shares { get; } = [0.3, 0.5, 0.7];

    /// <summary>Le nombre de paliers.</summary>
    public static int Tiers => Shares.Count;

    /// <summary>Le plus court mot qui montre une lettre.</summary>
    public const int ShortestShown = 3;

    /// <summary>L'indice du texte caché à ce palier (0 pour le premier), tiré pour ce trou ce jour-là.</summary>
    public static IReadOnlyList<HintSign> Of(string expected, string key, DateOnly day, int tier)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(key);
        var share = Shares[Math.Clamp(tier, 0, Shares.Count - 1)];
        var signs = new List<HintSign>(expected.Length);
        var word = 0;
        var index = 0;
        while (index < expected.Length)
        {
            if (!char.IsLetterOrDigit(expected[index]))
            {
                signs.Add(new HintSign(expected[index], IsLetter: false, Shown: true));
                index++;
                continue;
            }
            var end = index;
            while (end < expected.Length && char.IsLetterOrDigit(expected[end]))
            {
                end++;
            }
            var length = end - index;
            var shown = ShownIn(length, share, Seed(key, day, word));
            for (var at = 0; at < length; at++)
            {
                signs.Add(new HintSign(expected[index + at], IsLetter: true, Shown: shown.Contains(at)));
            }
            word++;
            index = end;
        }
        return signs;
    }

    /// <summary>L'indice écrit, pour le lecteur d'écran et les essais : une case vide s'écrit « _ ».</summary>
    public static string Written(IReadOnlyList<HintSign> signs)
    {
        ArgumentNullException.ThrowIfNull(signs);
        return string.Concat(signs.Select(sign => sign.Shown ? sign.Sign : '_'));
    }

    /// <summary>Le nombre de lettres montrées d'un mot de cette longueur, à cette part.</summary>
    public static int CountShown(int length, double share) =>
        length < ShortestShown ? 0 : Math.Clamp((int)Math.Round(length * share, MidpointRounding.AwayFromZero), 1, length - 1);

    /// <summary>
    /// Les places montrées d'un mot : les premières d'un ordre tiré une fois pour le mot. Un palier plus haut en prend plus
    /// dans le même ordre : les lettres d'avant restent.
    /// </summary>
    private static HashSet<int> ShownIn(int length, double share, uint seed)
    {
        // Mélange de Fisher-Yates sur un xorshift : le même ordre partout et toujours, pour un même trou le même jour. Rien de
        // secret ici, seulement un tirage qui ne change pas d'une version de .NET à l'autre.
        var order = Enumerable.Range(0, length).ToArray();
        var state = seed == 0 ? 0x9E3779B9u : seed;
        for (var last = length - 1; last > 0; last--)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            var other = (int)(state % (uint)(last + 1));
            (order[last], order[other]) = (order[other], order[last]);
        }
        return [.. order.Take(CountShown(length, share))];
    }

    /// <summary>Un tirage stable d'une exécution à l'autre : le trou, le jour et le rang du mot, hachés (FNV-1a).</summary>
    private static uint Seed(string key, DateOnly day, int word)
    {
        var text = string.Create(CultureInfo.InvariantCulture, $"{key}|{day:yyyy-MM-dd}|{word}");
        var hash = 2166136261u;
        foreach (var sign in text)
        {
            hash = unchecked((hash ^ sign) * 16777619u);
        }
        return hash;
    }
}
