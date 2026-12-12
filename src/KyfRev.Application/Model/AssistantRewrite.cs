using System.Text.Json;
using System.Text.RegularExpressions;

namespace KyfRev.Application.Model;

/// <summary>Ce qu'est une part de la comparaison entre la fiche et sa version récrite.</summary>
public enum AssistantRewriteKind
{
    /// <summary>Des blocs que la version récrite ne change pas.</summary>
    Same,

    /// <summary>Des blocs récrits : à prendre ou à garder.</summary>
    Changed,

    /// <summary>Des blocs qui ne se récrivent jamais (schéma, tableau, image, exercice, lexique) : gardés tels quels.</summary>
    Kept,
}

/// <summary>
/// Une part de la comparaison (rangée 48A) : où elle est dans la fiche, ce qu'elle y dit, ce que la version récrite propose,
/// et combien de blocs elle couvre.
/// </summary>
/// <param name="Kind">Inchangée, récrite, ou jamais récrite.</param>
/// <param name="Start">Où elle commence dans la fiche.</param>
/// <param name="Length">Sa longueur dans la fiche ; zéro pour un ajout.</param>
/// <param name="Before">Son texte dans la fiche.</param>
/// <param name="After">Le texte proposé ; vide quand la version récrite la retire.</param>
/// <param name="Blocks">Le nombre de blocs de la fiche qu'elle couvre.</param>
public sealed record AssistantRewritePart(AssistantRewriteKind Kind, int Start, int Length, string Before, string After, int Blocks);

/// <summary>
/// La fiche entière récrite par l'assistant (rangée 48A) : la demande, la lecture de la réponse, la comparaison bloc par bloc
/// et l'écriture des seuls blocs pris. Rien ici n'écrit dans le coffre.
/// </summary>
public static partial class AssistantRewrite
{
    /// <summary>La forme de la réponse attendue.</summary>
    public const string Schema = """{"type":"object","properties":{"fiche":{"type":"string"}},"required":["fiche"],"additionalProperties":false}""";

    /// <summary>Ce qui dit à l'assistant comment remplir la réponse : ajouté aux consignes, que la personne ne récrit pas.</summary>
    internal const string Format =
        "Forme de la réponse : « fiche » est la fiche entière récrite, en Markdown.\n"
        + "- Garde l'ordre et les titres ; sépare les blocs par une ligne vide, comme dans la fiche.\n"
        + "- Recopie caractère pour caractère ce que tu ne changes pas.\n"
        + "- Recopie sans y toucher les blocs de code et de schéma (entre ```), les tableaux, les images, les commentaires <!-- … --> et la section « Lexique ».\n"
        + "- Ce qui est en gras (**…**) est masqué en révision : garde ces masques, et n'en ajoute que sur ce qu'il faut retrouver de mémoire.";

    /// <summary>La demande pour cette fiche, avec les textes en vigueur sur ce poste.</summary>
    public static AssistantRequest Request(NamedValues custom, string title, string markdown)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(markdown);
        return new AssistantRequest(
            AssistantContexts.Instructions(custom, AssistantContextKind.Rewrite) + "\n\n" + Format,
            "Titre de la fiche : " + title + "\n\n<fiche>\n" + markdown + "\n</fiche>",
            Schema);
    }

    /// <summary>La fiche récrite lue dans la réponse. Rien : la réponse n'a pas la forme attendue, ou elle est vide.</summary>
    public static string? Read(string answer, string markdown)
    {
        ArgumentNullException.ThrowIfNull(answer);
        ArgumentNullException.ThrowIfNull(markdown);
        try
        {
            using var document = JsonDocument.Parse(answer);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("fiche", out var sheet)
                || sheet.ValueKind != JsonValueKind.String)
            {
                return null;
            }
            var text = (sheet.GetString() ?? string.Empty).ReplaceLineEndings("\n").Trim('\n');
            if (!markdown.Contains("==", StringComparison.Ordinal))
            {
                // kyfRev ne masque que le gras : un « ==…== » venu de l'assistant s'écrirait tel quel dans la fiche.
                text = Highlighted().Replace(text, "**$1**");
            }
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// La comparaison, dans l'ordre de la fiche : les blocs inchangés, les blocs récrits (à prendre ou à garder), et ceux
    /// qui ne se récrivent jamais, gardés même si la version récrite y a touché.
    /// </summary>
    public static IReadOnlyList<AssistantRewritePart> Compare(string markdown, string rewritten)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        ArgumentNullException.ThrowIfNull(rewritten);
        var before = BlocksOf(markdown);
        var after = BlocksOf(rewritten.ReplaceLineEndings("\n"));
        var common = Common(before, after);
        var parts = new List<AssistantRewritePart>();
        int old = 0, next = 0;
        foreach (var (o, n) in common.Append((before.Count, after.Count)))
        {
            if (o - old == n - next)
            {
                // Autant de blocs de part et d'autre : chacun se choisit à part.
                for (var k = 0; k < o - old; k++)
                {
                    parts.Add(Changed(markdown, before, old + k, old + k + 1, after, next + k, next + k + 1));
                }
            }
            else
            {
                parts.Add(Changed(markdown, before, old, o, after, next, n));
            }
            if (o < before.Count)
            {
                Unchanged(parts, markdown, before[o]);
            }
            old = o + 1;
            next = n + 1;
        }
        return parts;
    }

    /// <summary>Le nombre de ces textes (passages, définitions) qui tiennent à cette part : la prendre les détacherait.</summary>
    public static int Attached(AssistantRewritePart part, IEnumerable<string> exacts)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(exacts);
        return exacts.Count(exact => exact.Length > 0 && part.Before.Contains(exact, StringComparison.Ordinal) && !part.After.Contains(exact, StringComparison.Ordinal));
    }

    /// <summary>La fiche une fois ces parts prises ; les autres ne bougent pas, à l'espace près.</summary>
    public static string Apply(string markdown, IEnumerable<AssistantRewritePart> taken)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        ArgumentNullException.ThrowIfNull(taken);
        var text = markdown;
        foreach (var part in taken.Where(part => part.Kind == AssistantRewriteKind.Changed).OrderByDescending(part => part.Start))
        {
            var end = part.Start + part.Length;
            if (part.Length == 0)
            {
                // Un ajout : devant le bloc qui suit, ou au bout de la fiche.
                text = part.Start >= text.TrimEnd('\n').Length
                    ? text.TrimEnd('\n') + (text.Trim('\n').Length == 0 ? string.Empty : "\n\n") + part.After + "\n"
                    : text[..part.Start] + part.After + "\n\n" + text[part.Start..];
            }
            else if (part.After.Length == 0)
            {
                // Un retrait : avec les lignes vides qui le suivaient.
                while (end < text.Length && text[end] == '\n')
                {
                    end++;
                }
                text = text[..part.Start] + text[end..];
            }
            else
            {
                text = text[..part.Start] + part.After + text[end..];
            }
        }
        return text;
    }

    /// <summary>Un bloc qui reste : inchangé, ou jamais récrit (quoi qu'en dise la version récrite) ; ses voisins de même sorte se regroupent.</summary>
    private static void Unchanged(List<AssistantRewritePart> parts, string markdown, Block block)
    {
        var kind = block.IsProtected ? AssistantRewriteKind.Kept : AssistantRewriteKind.Same;
        if (parts.Count > 0 && parts[^1] is { } last && last.Kind == kind)
        {
            parts[^1] = last with { Length = block.End - last.Start, Before = markdown[last.Start..block.End], After = markdown[last.Start..block.End], Blocks = last.Blocks + 1 };
            return;
        }
        parts.Add(new AssistantRewritePart(kind, block.Start, block.End - block.Start, block.Text, block.Text, 1));
    }

    private static AssistantRewritePart Changed(string markdown, List<Block> before, int old, int o, List<Block> after, int next, int n)
    {
        var start = old < o ? before[old].Start : old < before.Count ? before[old].Start : markdown.Length;
        var end = old < o ? before[o - 1].End : start;
        var proposed = string.Join("\n\n", after.GetRange(next, n - next).Select(block => block.Text));
        var kept = before.GetRange(old, o - old).Exists(block => block.IsProtected);
        return new AssistantRewritePart(kept ? AssistantRewriteKind.Kept : AssistantRewriteKind.Changed, start, end - start, markdown[start..end], kept ? markdown[start..end] : proposed, o - old);
    }

    /// <summary>Les paires de blocs identiques, dans l'ordre : la plus longue suite commune.</summary>
    private static List<(int Old, int New)> Common(List<Block> before, List<Block> after)
    {
        var width = after.Count + 1;
        var length = new int[(before.Count + 1) * width];
        for (var o = before.Count - 1; o >= 0; o--)
        {
            for (var n = after.Count - 1; n >= 0; n--)
            {
                length[(o * width) + n] = before[o].Key == after[n].Key ? length[((o + 1) * width) + n + 1] + 1 : Math.Max(length[((o + 1) * width) + n], length[(o * width) + n + 1]);
            }
        }
        var pairs = new List<(int, int)>();
        int i = 0, j = 0;
        while (i < before.Count && j < after.Count)
        {
            if (before[i].Key == after[j].Key)
            {
                pairs.Add((i++, j++));
            }
            else if (length[((i + 1) * width) + j] >= length[(i * width) + j + 1])
            {
                i++;
            }
            else
            {
                j++;
            }
        }
        return pairs;
    }

    /// <summary>Les blocs de premier niveau : séparés par des lignes vides, un bloc entre ``` restant entier.</summary>
    private static List<Block> BlocksOf(string text)
    {
        var blocks = new List<Block>();
        int at = 0, start = -1, end = 0;
        string? fence = null;
        var lexicon = 0;
        void Close()
        {
            if (start < 0)
            {
                return;
            }
            var block = text[start..end];
            var title = Heading().Match(block);
            if (title.Success && !block.Contains('\n', StringComparison.Ordinal))
            {
                var level = title.Groups[1].Length;
                lexicon = title.Groups[2].Value.Trim().Equals("Lexique", StringComparison.OrdinalIgnoreCase) ? level : lexicon > 0 && level <= lexicon ? 0 : lexicon;
            }
            blocks.Add(new Block(start, end, block, lexicon > 0 || IsProtected(block)));
            start = -1;
        }
        while (at < text.Length)
        {
            var stop = text.IndexOf('\n', at);
            var lineEnd = stop < 0 ? text.Length : stop;
            var line = text[at..lineEnd];
            var trimmed = line.TrimStart();
            if (fence is not null)
            {
                end = lineEnd;
                if (trimmed.StartsWith(fence, StringComparison.Ordinal))
                {
                    fence = null;
                }
            }
            else if (trimmed.Length == 0)
            {
                Close();
            }
            else
            {
                if (start < 0)
                {
                    start = at;
                }
                end = lineEnd;
                if (trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal))
                {
                    fence = trimmed[..3];
                }
            }
            at = lineEnd + 1;
        }
        Close();
        return blocks;
    }

    private static bool IsProtected(string block)
    {
        var first = block.TrimStart();
        return first.StartsWith("```", StringComparison.Ordinal)
            || first.StartsWith("~~~", StringComparison.Ordinal)
            || first.StartsWith("<!--", StringComparison.Ordinal)
            || block.Contains("![", StringComparison.Ordinal)
            || block.Split('\n').Any(line => line.TrimStart().StartsWith('|'));
    }

    [GeneratedRegex(@"==(?=\S)(.+?)(?<=\S)==", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Highlighted();

    [GeneratedRegex(@"^(#{1,6})\s+(.*)$", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Heading();

    private sealed record Block(int Start, int End, string Text, bool IsProtected)
    {
        /// <summary>Ce qui se compare : le texte, ou la seule place d'un bloc jamais récrit, que l'assistant y ait touché ou non.</summary>
        public string Key => IsProtected ? "\0" : Text;
    }
}
