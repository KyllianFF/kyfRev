using System.Text;

namespace KyfRev.Presentation.Wpf.Reading;

/// <summary>
/// L'ancre de position, commune à la lecture et à l'écriture : le bloc de texte en haut de la vue, et la distance de sa
/// première ligne au haut de la vue. En passant d'un mode à l'autre, la vue qui arrive met ce bloc au même endroit, et la
/// fiche ne saute pas. Le bloc se retrouve par son texte, ramené à une clé que la page de l'éditeur calcule exactement de
/// la même façon (<c>tools/visual-editor/src/ancre.ts</c>, et les exemples communs de
/// <c>tests/fixtures/ancre-de-position/cles.json</c>) ; s'il ne se retrouve pas, par son rang.
/// </summary>
/// <param name="Key">La clé du texte du bloc (<see cref="KeyOf"/>).</param>
/// <param name="Occurrence">Son rang parmi les blocs de même clé, depuis zéro.</param>
/// <param name="Rank">Son rang parmi tous les blocs de texte, depuis zéro : le repli quand la clé ne se retrouve pas.</param>
/// <param name="Offset">Le haut de sa première ligne, depuis le haut de la vue, dans les unités de la vue qui l'a relevé.</param>
internal sealed record SheetAnchor(string Key, int Occurrence, int Rank, double Offset)
{
    /// <summary>Le nombre de caractères gardés du texte d'un bloc.</summary>
    public const int KeyLength = 40;

    /// <summary>Où l'œil est dans la vue, de haut en bas : au tiers. L'ancre est le bloc le plus près de cette ligne.</summary>
    public const double ReadingLine = 1.0 / 3;

    /// <summary>Un haut de bloc à moins de cela au-dessus de la vue compte encore comme dans la vue.</summary>
    private const double Tolerance = 1;

    /// <summary>
    /// La clé d'un texte : décomposé (NFD), les lettres A à Z mises en minuscules, puis seulement a-z et 0-9, et les 40
    /// premiers. Les accents tombent avec la décomposition ; tout autre signe tombe aussi, des deux côtés, sans règle de
    /// casse propre à une langue.
    /// </summary>
    public static string KeyOf(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }
        var key = new StringBuilder(KeyLength);
        foreach (var sign in text.Normalize(NormalizationForm.FormD))
        {
            var letter = sign is >= 'A' and <= 'Z' ? (char)(sign + 32) : sign;
            if (letter is (>= 'a' and <= 'z') or (>= '0' and <= '9'))
            {
                key.Append(letter);
                if (key.Length == KeyLength)
                {
                    break;
                }
            }
        }
        return key.ToString();
    }

    /// <summary>
    /// Relève l'ancre parmi les blocs, dans l'ordre du texte : parmi ceux dont le haut est dans la vue, celui dont le haut est
    /// le plus près du tiers de la vue, là où l'on regarde (le premier s'ils sont à égalité) ; aucun dans la vue : le dernier
    /// parti au-dessus. D'un mode à l'autre, ce qui diffère (un exercice, une coupure de page) bouge loin de l'œil plutôt que
    /// sous lui. Les blocs sans clé ne comptent pas ; un haut qui n'est pas un nombre (un bloc pas encore mis en page) ne peut
    /// pas être choisi, mais garde son rang.
    /// </summary>
    /// <returns>L'ancre ; rien sans bloc de texte à l'écran.</returns>
    public static SheetAnchor? Pick(IReadOnlyList<(string Key, double Top)> blocks, double viewHeight)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        var texts = blocks.Where(block => block.Key.Length > 0).ToList();
        var placed = texts.Select((block, rank) => (block, rank)).Where(entry => double.IsFinite(entry.block.Top)).ToList();
        if (placed.Count == 0)
        {
            return null;
        }
        var line = viewHeight * ReadingLine;
        var chosen = -1;
        for (var index = 0; index < placed.Count; index++)
        {
            var top = placed[index].block.Top;
            if (top >= -Tolerance && top <= viewHeight && (chosen < 0 || Math.Abs(top - line) < Math.Abs(placed[chosen].block.Top - line)))
            {
                chosen = index;
            }
        }
        if (chosen < 0)
        {
            // Aucun haut dans la vue : le dernier parti au-dessus (un long bloc qui la remplit), ou le premier s'ils sont tous dessous.
            chosen = Math.Max(0, placed.Count(entry => entry.block.Top < -Tolerance) - 1);
        }
        var (picked, at) = placed[chosen];
        var occurrence = texts.Take(at).Count(block => string.Equals(block.Key, picked.Key, StringComparison.Ordinal));
        return new SheetAnchor(picked.Key, occurrence, at, picked.Top);
    }

    /// <summary>
    /// Le rang du bloc de l'ancre parmi les clés des blocs de texte (les vides ôtés) : celui de même clé à la même
    /// occurrence ; s'il y en a moins, celui de même clé le plus proche de son rang ; sans aucun, le même rang, borné.
    /// </summary>
    /// <returns>Le rang trouvé ; −1 sans bloc de texte.</returns>
    public int FindIn(IReadOnlyList<string> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (keys.Count == 0)
        {
            return -1;
        }
        var same = Enumerable.Range(0, keys.Count).Where(rank => string.Equals(keys[rank], Key, StringComparison.Ordinal)).ToList();
        if (Occurrence >= 0 && Occurrence < same.Count)
        {
            return same[Occurrence];
        }
        if (same.Count > 0)
        {
            return same.Aggregate((best, rank) => Math.Abs(rank - Rank) < Math.Abs(best - Rank) ? rank : best);
        }
        return Math.Clamp(Rank, 0, keys.Count - 1);
    }

    /// <summary>La même ancre, à un autre haut.</summary>
    public SheetAnchor At(double offset) => this with { Offset = offset };
}
