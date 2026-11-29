using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;

namespace KyfRev.Application.Text;

/// <summary>Un lien d'un groupe, tel qu'il est écrit : <c>- [[OSPF]]</c>, ou <c>- [[Mitose]] « la prophase »</c> pour un passage.</summary>
/// <param name="Target">La cible du lien : un titre de fiche, « Dossier/Titre », ou le terme d'une définition.</param>
/// <param name="Passage">Le texte du passage, entre guillemets après le lien ; rien pour une fiche ou un terme.</param>
/// <param name="Line">La ligne telle qu'elle est écrite.</param>
public sealed record WrittenLink(string Target, string? Passage, string Line);

/// <summary>Un groupe tel qu'il est écrit : son titre, ses liens, et s'il fait venir les autres quand l'un est dû.</summary>
/// <param name="Name">Le titre du groupe (« Routage dynamique »).</param>
/// <param name="Links">Ses liens, dans l'ordre.</param>
/// <param name="BringsOthers">Quand l'un est dû, les autres viennent avec lui ; sinon, seuls ceux qui sont dus se suivent.</param>
public sealed record WrittenGroup(string Name, ImmutableArray<WrittenLink> Links, bool BringsOthers);

/// <summary>
/// La fiche des notions à ne pas confondre (rangée 33E) : une fiche ordinaire du coffre, lisible et modifiable à la main. Chaque
/// groupe est un titre de niveau 2, suivi d'une liste de liens ; une ligne <see cref="OnlyDueMarker"/> sous le titre dit que
/// seuls ceux qui sont dus se suivent. Rien d'autre n'est lu, et rien d'autre n'est réécrit.
/// </summary>
public static partial class ConfusableGroups
{
    /// <summary>Le titre de la fiche, à la racine des fiches.</summary>
    public const string SheetTitle = "Notions à ne pas confondre";

    /// <summary>La ligne qui dit que, dans ce groupe, seuls ceux qui sont dus se suivent.</summary>
    public const string OnlyDueMarker = "<!-- kyfrev seulement-dues -->";

    /// <summary>Les groupes écrits dans <paramref name="body"/>, dans l'ordre ; un titre sans lien n'en est pas un.</summary>
    public static ImmutableArray<WrittenGroup> Read(string body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var groups = ImmutableArray.CreateBuilder<WrittenGroup>();
        string? name = null;
        var links = ImmutableArray.CreateBuilder<WrittenLink>();
        var bringsOthers = true;
        void Close()
        {
            if (name is not null && links.Count > 0)
            {
                groups.Add(new WrittenGroup(name, links.ToImmutable(), bringsOthers));
            }
            links.Clear();
            bringsOthers = true;
        }
        foreach (var line in Lines(body))
        {
            if (HeadingOf(line) is { } heading)
            {
                Close();
                name = heading.Level == 2 && heading.Text.Length > 0 ? heading.Text : null;
                continue;
            }
            if (name is null)
            {
                continue;
            }
            if (line.Trim().Equals(OnlyDueMarker, StringComparison.OrdinalIgnoreCase))
            {
                bringsOthers = false;
            }
            else if (LinkOf(line) is { } link)
            {
                links.Add(link);
            }
        }
        Close();
        return groups.ToImmutable();
    }

    /// <summary>Le lien d'une ligne de liste ; rien si la ligne n'en est pas un.</summary>
    public static WrittenLink? LinkOf(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var match = LinkLine().Match(line);
        if (!match.Success)
        {
            return null;
        }
        var target = match.Groups["target"].Value.Trim();
        if (target.Length == 0)
        {
            return null;
        }
        var rest = match.Groups["rest"].Value;
        var passage = Quoted().Match(rest) is { Success: true } quoted ? Normalize(quoted.Groups["text"].Value) : null;
        return new WrittenLink(target, passage is { Length: > 0 } ? passage : null, line);
    }

    /// <summary>La ligne d'un lien : <c>- [[OSPF]]</c>, ou <c>- [[Mitose]] « la prophase »</c> pour un passage.</summary>
    public static string LineOf(string target, string? passage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(target);
        return passage is { Length: > 0 } ? $"- [[{target.Trim()}]] « {Normalize(passage)} »" : $"- [[{target.Trim()}]]";
    }

    /// <summary>
    /// Le texte de la fiche avec ce groupe écrit : à la place de <paramref name="previousName"/> (ou de <paramref name="name"/>)
    /// s'il y est déjà, sinon à la fin. Le reste du texte ne change pas, à l'octet, fins de ligne comprises.
    /// </summary>
    /// <param name="body">Le texte de la fiche.</param>
    /// <param name="previousName">Le titre du groupe avant qu'on le change ; rien pour un nouveau groupe.</param>
    /// <param name="name">Le titre du groupe.</param>
    /// <param name="lines">Ses lignes de liens, dans l'ordre.</param>
    /// <param name="bringsOthers">Quand l'un est dû, les autres viennent avec lui.</param>
    public static string WithGroup(string body, string? previousName, string name, IReadOnlyList<string> lines, bool bringsOthers)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(lines);
        var newline = body.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var section = new StringBuilder();
        section.Append("## ").Append(name.Trim()).Append(newline);
        if (!bringsOthers)
        {
            section.Append(OnlyDueMarker).Append(newline);
        }
        foreach (var line in lines)
        {
            section.Append(line).Append(newline);
        }
        var all = Lines(body).ToList();
        var start = IndexOfGroup(all, previousName) ?? IndexOfGroup(all, name);
        if (start is not { } from)
        {
            if (body.Length == 0)
            {
                return section.ToString();
            }
            var ending = body.EndsWith('\n') ? string.Empty : newline;
            var gap = body.EndsWith("\n\n", StringComparison.Ordinal) || body.EndsWith("\r\n\r\n", StringComparison.Ordinal) ? string.Empty : newline;
            return body + ending + gap + section;
        }
        // La section va jusqu'au titre suivant (de niveau 1 ou 2) ; les lignes vides qui la terminent restent.
        var to = from + 1;
        while (to < all.Count && HeadingOf(all[to]) is not { Level: <= 2 })
        {
            to++;
        }
        var blank = to;
        while (blank > from + 1 && all[blank - 1].Trim().Length == 0)
        {
            blank--;
        }
        var offsets = Offsets(body);
        var before = body[..offsets[from]];
        var after = blank < offsets.Count ? body[offsets[blank]..] : string.Empty;
        return before + section + after;
    }

    /// <summary>Le texte en une ligne, ses blancs réduits à une espace : un passage s'écrit et se retrouve ainsi.</summary>
    public static string Normalize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Blanks().Replace(text, " ").Trim();
    }

    private static int? IndexOfGroup(List<string> lines, string? name)
    {
        if (name is null)
        {
            return null;
        }
        var wanted = name.Trim();
        for (var index = 0; index < lines.Count; index++)
        {
            if (HeadingOf(lines[index]) is { Level: 2 } heading && heading.Text.Equals(wanted, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }
        return null;
    }

    private static (int Level, string Text)? HeadingOf(string line)
    {
        var match = Heading().Match(line);
        return match.Success ? (match.Groups["marks"].Length, match.Groups["text"].Value.Trim().TrimEnd('#').Trim()) : null;
    }

    /// <summary>Les lignes du texte, sans leur fin.</summary>
    private static IEnumerable<string> Lines(string body)
    {
        if (body.Length == 0)
        {
            yield break;
        }
        foreach (var line in body.Split('\n'))
        {
            yield return line.TrimEnd('\r');
        }
    }

    /// <summary>Où commence chaque ligne dans le texte, plus la fin du texte.</summary>
    private static List<int> Offsets(string body)
    {
        var offsets = new List<int> { 0 };
        for (var index = 0; index < body.Length; index++)
        {
            if (body[index] == '\n')
            {
                offsets.Add(index + 1);
            }
        }
        return offsets;
    }

    [GeneratedRegex(@"^\s{0,3}(?<marks>#{1,6})\s+(?<text>.*)$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^\s*[-*+]\s+\[\[(?<target>[^\]\|#]*)(?:[#\|][^\]]*)?\]\](?<rest>.*)$")]
    private static partial Regex LinkLine();

    [GeneratedRegex(@"«\s*(?<text>.+?)\s*»")]
    private static partial Regex Quoted();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Blanks();
}
