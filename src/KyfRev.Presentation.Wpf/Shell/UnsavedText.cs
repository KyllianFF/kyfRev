using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>
/// Ce qui se montre d'un élément qui reste à enregistrer (<see cref="Unsaved"/>) : un titre, une phrase, quoi qu'on y ait mis.
/// L'isolement du nom dans la phrase qui le montre (qu'un nom écrit de droite à gauche n'emporte pas la suite) est l'affaire
/// de l'affichage, pas d'ici.
/// </summary>
internal static partial class UnsavedText
{
    /// <summary>La longueur au-delà de laquelle un titre ou une phrase se coupe : une liste en montre plusieurs.</summary>
    internal const int Longest = 120;

    /// <summary>Les signes qui peuvent s'empiler sur une lettre ; au-delà, ils déborderaient sur les lignes voisines.</summary>
    private const int MarksPerLetter = 3;

    /// <summary>Le drapeau noir (U+1F3F4), que suivent les étiquettes d'un drapeau de région.</summary>
    private const int BlackFlag = 0x1F3F4;

    /// <summary>L'étiquette de fin (U+E007F), qui clôt un drapeau de région.</summary>
    private const int CancelTag = 0xE007F;

    /// <summary>Les étiquettes d'un drapeau de région au plus, la fin comprise ; au-delà, ce n'en est pas un, et rien n'en reste.</summary>
    private const int TagsPerFlag = 32;

    /// <summary>Un titre, montrable sur une ligne ; vide s'il n'a aucun signe visible.</summary>
    public static string Name(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Cut(OneLine(name));
    }

    /// <summary>
    /// Une phrase, montrable sur une ligne ; rien si elle nomme un chemin, qui dirait de qui est le poste, ou ce que range un
    /// coffre chiffré. C'est un second rempart : une erreur du disque, qui en nomme toujours un, n'a déjà pas sa phrase ici
    /// (<see cref="UnsavedCauses.Because"/>). Le chemin se cherche dans la forme compatible du texte : un « Ｃ：＼ » pleine largeur
    /// y est un « C:\ ».
    /// </summary>
    public static string? Reason(string? reason) =>
        reason is not null && OneLine(reason) is { Length: > 0 } line && !AnyPath().IsMatch(line.Normalize(NormalizationForm.FormKC)) ? Cut(line) : null;

    /// <summary>
    /// Le texte sur une ligne, sans caractère de contrôle ni signe invisible : une marque de sens d'écriture ferait lire un nom à
    /// l'envers, et tout ce qui le suit avec lui ; une espace de largeur nulle ferait passer deux noms pour un. Restent les liants
    /// des émojis. Des espaces et des fins de ligne de suite n'en font qu'un ; une lettre garde trois accents au plus. Sans signe
    /// visible, il est vide.
    /// </summary>
    private static string OneLine(string text)
    {
        var line = new StringBuilder(text.Length);
        var marks = 0;
        var visible = false;
        var runes = text.EnumerateRunes().ToList();
        // Les étiquettes (U+E0020 à U+E007F) ne servent qu'aux drapeaux de régions : elles suivent un drapeau noir (U+1F3F4), et
        // finissent par l'étiquette de fin. Ailleurs, ou sans fin, elles écriraient un texte caché.
        var flagEnd = -1;
        for (var at = 0; at < runes.Count; at++)
        {
            var rune = runes[at];
            if (IsTag(rune.Value) && at > flagEnd)
            {
                continue;
            }
            if (rune.Value == BlackFlag)
            {
                flagEnd = FlagEnd(runes, at);
            }
            if (IsBreak(rune))
            {
                if (line.Length > 0 && line[^1] != ' ')
                {
                    line.Append(' ');
                }
                marks = 0;
            }
            else if (Rune.IsControl(rune) || IsInvisible(rune.Value))
            {
                continue;
            }
            else if (IsMark(rune))
            {
                if (++marks <= MarksPerLetter)
                {
                    line.Append(rune);
                }
            }
            else
            {
                marks = 0;
                visible |= IsSeen(rune);
                line.Append(rune);
            }
        }
        return visible ? line.ToString().Trim() : string.Empty;
    }

    /// <summary>
    /// La place de l'étiquette de fin (U+E007F) du drapeau qui commence en <paramref name="flag"/>, si elle vient dans les
    /// <see cref="TagsPerFlag"/> étiquettes qui le suivent ; sinon, le drapeau lui-même : aucune de ses étiquettes ne reste.
    /// </summary>
    private static int FlagEnd(List<Rune> runes, int flag)
    {
        for (var at = flag + 1; at < runes.Count && at <= flag + TagsPerFlag && IsTag(runes[at].Value); at++)
        {
            if (runes[at].Value == CancelTag)
            {
                return at;
            }
        }
        return flag;
    }

    /// <summary>Une étiquette : un caractère invisible qui ne sert qu'aux drapeaux de régions.</summary>
    private static bool IsTag(int rune) => rune is >= 0xE0020 and <= CancelTag;

    /// <summary>L'espace ordinaire, la tabulation et toutes les fins de ligne ; l'espace insécable, lui, reste.</summary>
    private static bool IsBreak(Rune rune) => rune.Value is ' ' or 0x2028 or 0x2029 || (Rune.IsControl(rune) && Rune.IsWhiteSpace(rune));

    /// <summary>Un signe qui se pose sur le précédent : un accent, ou ce qui choisit l'aspect d'un émoji.</summary>
    private static bool IsMark(Rune rune) => Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.SpacingCombiningMark;

    /// <summary>Un signe qui se voit : une lettre, un chiffre, une ponctuation, un symbole ; pas la case vide du braille (U+2800).</summary>
    private static bool IsSeen(Rune rune) => rune.Value != 0x2800 && (Rune.IsLetterOrDigit(rune) || Rune.IsPunctuation(rune) || Rune.IsSymbol(rune));

    /// <summary>
    /// Les signes que Unicode laisse ignorer à l'affichage : marques de sens d'écriture, espaces et liants de largeur nulle,
    /// trait d'union conditionnel, remplissages coréens, opérateurs invisibles, annotations interlinéaires (<c>U+FFF9</c> à
    /// <c>U+FFFB</c>). Restent ceux qui composent un émoji : le non-liant et le liant (<c>U+200C</c>, <c>U+200D</c>), les
    /// sélecteurs de variante et les marques des drapeaux ; les étiquettes, elles, ne restent qu'après un drapeau noir.
    /// </summary>
    private static bool IsInvisible(int rune) => rune is 0x00AD or 0x034F or 0x061C or 0x115F or 0x1160 or 0x17B4 or 0x17B5
        or (>= 0x180B and <= 0x180F) or 0x200B or 0x200E or 0x200F or (>= 0x202A and <= 0x202E) or (>= 0x2060 and <= 0x206F)
        or 0x3164 or 0xFEFF or 0xFFA0 or (>= 0xFFF0 and <= 0xFFFB) or (>= 0x1BCA0 and <= 0x1BCA3) or (>= 0x1D173 and <= 0x1D17A)
        or 0xE0000 or 0xE0001 or (>= 0xE0080 and <= 0xE00FF) or (>= 0xE01F0 and <= 0xE0FFF);

    /// <summary>Coupé entre deux signes : un émoji fait de plusieurs caractères, ou une lettre et son accent, restent entiers.</summary>
    private static string Cut(string line)
    {
        if (line.Length <= Longest)
        {
            return line;
        }
        var end = 0;
        while (end + StringInfo.GetNextTextElementLength(line, end) is var next && next <= Longest)
        {
            end = next;
        }
        return line[..end].TrimEnd() + "…";
    }

    /// <summary>
    /// Un chemin : d'un lecteur (<c>C:\</c>), d'un partage ou d'une adresse (<c>\\poste</c>, <c>//poste</c>, <c>file:</c>), d'un
    /// profil (<c>\Users\</c>), ou d'un dossier du coffre (<c>fiches/…</c>).
    /// </summary>
    [GeneratedRegex(@"(?<!\p{L})[A-Z]:[\\/]|\\\\|//|(?<!\p{L})file:|[\\/]Users[\\/]|(?<![\p{L}\p{N}_.\-])(fiches|citations|modeles|schemas|\.suivi)[\\/]|\.ressources[\\/]", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex AnyPath();
}
