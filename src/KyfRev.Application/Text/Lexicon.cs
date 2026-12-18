using System.Globalization;

namespace KyfRev.Application.Text;

/// <summary>
/// Un lexique : les mots définis qui ne sont écrits dans aucune autre fiche, un par ligne, sous un titre « Lexique » (rangée
/// 36D). Chaque ligne est du Markdown ordinaire, « - **Terme** : explication », rangée par ordre alphabétique.
/// </summary>
public static class Lexicon
{
    /// <summary>Le nom de la fiche, et du titre de sa section.</summary>
    public const string Title = "Lexique";

    /// <summary>Le titre de la section.</summary>
    public const string Heading = "## " + Title;

    private static readonly CompareInfo French = CultureInfo.GetCultureInfo("fr-FR").CompareInfo;

    /// <summary>La ligne d'un terme : « - **Apoptose** : Mort cellulaire programmée… ».</summary>
    public static string Line(string term, string explanation)
    {
        ArgumentNullException.ThrowIfNull(term);
        ArgumentNullException.ThrowIfNull(explanation);
        return $"- **{OneLine(term)}** : {OneLine(explanation)}";
    }

    /// <summary>Le texte d'une nouvelle fiche « Lexique », avec ce seul terme.</summary>
    public static string NewBody(string term, string explanation) => Heading + "\n\n" + Line(term, explanation) + "\n";

    /// <summary>
    /// Le texte avec ce terme écrit à sa place dans l'ordre alphabétique de la section « Lexique », créée à la fin s'il n'y en
    /// a pas ; et ce qui sera écrit autour de lui (le titre, le terme d'avant, le nouveau, celui d'après), pour le montrer avant
    /// d'écrire. Les fins de ligne suivent celles du texte.
    /// </summary>
    public static LexiconInsertion Insert(string body, string term, string explanation)
    {
        ArgumentNullException.ThrowIfNull(body);
        var newline = body.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = body.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').ToList();
        var line = Line(term, explanation);
        var heading = lines.FindIndex(candidate => candidate.Trim() == Heading);
        if (heading < 0)
        {
            while (lines.Count > 0 && lines[^1].Trim().Length == 0)
            {
                lines.RemoveAt(lines.Count - 1);
            }
            var added = lines.Count == 0 ? [Heading, string.Empty, line, string.Empty] : new List<string> { string.Empty, Heading, string.Empty, line, string.Empty };
            lines.AddRange(added);
            return new LexiconInsertion(string.Join(newline, lines), [new(Heading, false), new(line, true)]);
        }
        var end = EndOf(lines, heading);
        var entries = Enumerable.Range(heading + 1, end - heading - 1).Where(index => TermOf(lines[index]) is not null).ToList();
        int at;
        if (entries.Count == 0)
        {
            at = heading + 1;
            if (at < lines.Count && lines[at].Trim().Length == 0)
            {
                at++;
            }
            else
            {
                lines.Insert(at++, string.Empty);
            }
            lines.Insert(at, line);
            if (at + 1 < lines.Count && lines[at + 1].Trim().Length > 0)
            {
                lines.Insert(at + 1, string.Empty);
            }
        }
        else
        {
            var after = entries.FirstOrDefault(index => French.Compare(TermOf(lines[index]), OneLine(term), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) > 0, -1);
            at = after >= 0 ? after : entries[^1] + 1;
            lines.Insert(at, line);
        }
        var around = new List<LexiconPreviewLine> { new(Heading, false) };
        if (at - 1 > heading && TermOf(lines[at - 1]) is not null)
        {
            around.Add(new(lines[at - 1], false));
        }
        around.Add(new(line, true));
        if (at + 1 < lines.Count && TermOf(lines[at + 1]) is not null)
        {
            around.Add(new(lines[at + 1], false));
        }
        return new LexiconInsertion(string.Join(newline, lines), around);
    }

    /// <summary>Vrai si la section « Lexique » de ce texte a déjà exactement cette ligne : ce terme, avec cette explication.</summary>
    public static bool Has(string body, string term, string explanation)
    {
        ArgumentNullException.ThrowIfNull(body);
        var line = Line(term, explanation);
        return body.Split('\n')
            .Select(candidate => candidate.TrimEnd('\r'))
            .SkipWhile(candidate => candidate.Trim() != Heading)
            .Skip(1)
            .TakeWhile(candidate => !candidate.TrimStart().StartsWith('#'))
            .Contains(line, StringComparer.Ordinal);
    }

    /// <summary>Le texte sans cette ligne de sa section « Lexique » ; rien si elle n'y est pas, exactement telle.</summary>
    public static string? Without(string body, string line)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(line);
        var newline = body.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = body.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').ToList();
        var heading = lines.FindIndex(candidate => candidate.Trim() == Heading);
        var at = heading < 0 ? -1 : lines.IndexOf(line, heading + 1, EndOf(lines, heading) - heading - 1);
        if (at < 0)
        {
            return null;
        }
        lines.RemoveAt(at);
        return string.Join(newline, lines);
    }

    /// <summary>Où finit la section dont voici le titre : au titre suivant, ou à la fin du texte.</summary>
    private static int EndOf(List<string> lines, int heading) =>
        lines.FindIndex(heading + 1, candidate => candidate.TrimStart().StartsWith('#')) is var end and >= 0 ? end : lines.Count;

    /// <summary>Le terme d'une ligne de lexique ; rien si la ligne n'en est pas une.</summary>
    public static string? TermOf(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var clean = line.TrimStart();
        if (!clean.StartsWith("- **", StringComparison.Ordinal))
        {
            return null;
        }
        var close = clean.IndexOf("**", 4, StringComparison.Ordinal);
        return close > 4 ? clean[4..close] : null;
    }

    private static string OneLine(string text) => string.Join(' ', text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Trim();
}

/// <summary>Un texte de lexique avec un terme de plus, et ce qui se montre autour de lui avant d'écrire.</summary>
/// <param name="Body">Le texte complet.</param>
/// <param name="Around">Le titre, le terme d'avant, le nouveau et celui d'après.</param>
public sealed record LexiconInsertion(string Body, IReadOnlyList<LexiconPreviewLine> Around);

/// <summary>Une ligne de l'aperçu d'un lexique.</summary>
/// <param name="Text">Le Markdown de la ligne.</param>
/// <param name="IsNew">C'est celle qui sera écrite.</param>
public sealed record LexiconPreviewLine(string Text, bool IsNew);
