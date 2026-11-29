using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using KyfRev.Application.Model;
using KyfRev.Domain.Reviews;

namespace KyfRev.Application.Text;

/// <summary>Une ligne de <c>Aujourd'hui.md</c> : un élément à réviser, ce qu'on en lit, et son étape.</summary>
/// <param name="Kind">Fiche ou passage (une définition est un passage).</param>
/// <param name="Id">L'élément.</param>
/// <param name="Label">Ce que la ligne en dit : le titre de la fiche, le passage entre guillemets, le terme et son sens.</param>
/// <param name="Step">L'étape attendue : « J3 ».</param>
public sealed record TodayLine(ItemKind Kind, string Id, string Label, string Step);

/// <summary>Une case cochée dans un fichier « Aujourd'hui » : un élément révisé ailleurs, tel jour, retrouvé ou oublié.</summary>
/// <param name="Kind">Fiche ou passage.</param>
/// <param name="Id">L'élément.</param>
/// <param name="Label">Ce que disait sa ligne.</param>
/// <param name="Day">Le jour du fichier : celui de la révision.</param>
/// <param name="Recall">Une case cochée : retrouvé ; une case barrée (<c>[-]</c>) : « J'avais oublié ».</param>
public sealed record TodayCheck(ItemKind Kind, string Id, string Label, DateOnly Day, ReviewRecall Recall);

/// <summary>Ce que dit un fichier « Aujourd'hui » relu : son jour, et ses cases cochées.</summary>
/// <param name="Day">Le jour pour lequel kyfRev l'a écrit.</param>
/// <param name="Checks">Ses cases cochées ou barrées, dans l'ordre du fichier.</param>
public sealed record TodayFileContent(DateOnly Day, ImmutableArray<TodayCheck> Checks);

/// <summary>
/// <c>Aujourd'hui.md</c> (rangée 35D) : à la racine du coffre, ce qui est à réviser aujourd'hui, une case par élément, les
/// définitions repliées. Une synchronisation le porte au téléphone, où une application Markdown quelconque l'ouvre et en coche
/// les cases ; à l'ouverture suivante, kyfRev relit les cases cochées. Chaque ligne porte, dans un commentaire que les
/// applications ne montrent pas, l'élément qu'elle dit : l'ordre des lignes peut changer, la ligne se retrouve.
/// </summary>
public static partial class TodayFile
{
    /// <summary>Le nom du fichier, à la racine du coffre.</summary>
    public const string FileName = "Aujourd'hui.md";

    /// <summary>Le début du nom du fichier et de ses copies de conflit (« Aujourd'hui (conflicted copy).md »).</summary>
    public const string NamePrefix = "Aujourd";

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>
    /// Le texte du fichier pour <paramref name="day"/>, écrit à <paramref name="at"/> : les fiches, les passages, puis les
    /// définitions dans un bloc replié ; une case par élément.
    /// </summary>
    public static string Write(DateOnly day, TimeOnly at, IReadOnlyList<TodayLine> sheets, IReadOnlyList<TodayLine> passages, IReadOnlyList<TodayLine> definitions)
    {
        ArgumentNullException.ThrowIfNull(sheets);
        ArgumentNullException.ThrowIfNull(passages);
        ArgumentNullException.ThrowIfNull(definitions);
        var text = new StringBuilder();
        text.Append("# Aujourd'hui, ").Append(day.ToString("dddd d MMMM", French)).Append('\n');
        text.Append(string.Create(CultureInfo.InvariantCulture, $"<!-- kyfrev aujourdhui {day:yyyy-MM-dd} -->\n"));
        var count = sheets.Count + passages.Count + definitions.Count;
        text.Append(WrittenLine(count, at)).Append('\n');
        if (count == 0)
        {
            text.Append("\nRien à réviser aujourd'hui.\n");
            return text.ToString();
        }
        Section(text, "Fiches", sheets);
        Section(text, "Passages", passages);
        if (definitions.Count > 0)
        {
            text.Append(string.Create(CultureInfo.InvariantCulture, $"\n<details><summary>Définitions ({definitions.Count})</summary>\n\n"));
            foreach (var line in definitions)
            {
                text.Append(Line(line)).Append('\n');
            }
            text.Append("\n</details>\n");
        }
        text.Append("\nCochez ce que vous avez révisé : kyfRev le lira à sa prochaine ouverture. Une case barrée, [-], dit « J'avais oublié ».\n");
        return text.ToString();
    }

    /// <summary>« 5 à réviser · écrit par kyfRev à 7 h 02 ».</summary>
    public static string WrittenLine(int count, TimeOnly at) =>
        string.Create(CultureInfo.InvariantCulture, $"{count} à réviser · écrit par kyfRev à {at.Hour} h {at.Minute:00}");

    /// <summary>Deux textes du fichier disent la même chose : seule l'heure d'écriture diffère.</summary>
    public static bool SameContent(string? first, string? second) =>
        first is not null && second is not null && WithoutTime(first) == WithoutTime(second);

    /// <summary>
    /// Relit un fichier « Aujourd'hui » : son jour et ses cases cochées (<c>[x]</c> : retrouvé ; <c>[-]</c> : « J'avais
    /// oublié »). Rien si le texte n'est pas celui que kyfRev écrit (pas de jour) ; une ligne sans élément est passée.
    /// </summary>
    public static TodayFileContent? Read(string? text)
    {
        if (text is null || DayPattern().Match(text) is not { Success: true } found
            || !DateOnly.TryParseExact(found.Groups[1].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            return null;
        }
        var checks = ImmutableArray.CreateBuilder<TodayCheck>();
        foreach (var raw in text.ReplaceLineEndings("\n").Split('\n'))
        {
            if (CheckPattern().Match(raw) is not { Success: true } line)
            {
                continue;
            }
            ReviewRecall? recall = line.Groups["mark"].Value switch
            {
                "x" or "X" => ReviewRecall.Remembered,
                "-" => ReviewRecall.Forgotten,
                _ => null,
            };
            if (recall is { } chosen)
            {
                var kind = line.Groups["kind"].Value == "fiche" ? ItemKind.Sheet : ItemKind.Passage;
                checks.Add(new TodayCheck(kind, line.Groups["id"].Value, line.Groups["label"].Value.Trim(), day, chosen));
            }
        }
        return new TodayFileContent(day, checks.ToImmutable());
    }

    /// <summary>
    /// Les cases de plusieurs fichiers (le fichier et ses copies de conflit), sans perte : un élément coché dans deux fichiers
    /// ne compte qu'une fois, au jour le plus récent, et « J'avais oublié » l'emporte.
    /// </summary>
    public static ImmutableArray<TodayCheck> Merge(IEnumerable<TodayFileContent> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var merged = new List<TodayCheck>();
        foreach (var check in files.SelectMany(file => file.Checks))
        {
            var index = merged.FindIndex(known => known.Kind == check.Kind && known.Id == check.Id);
            if (index < 0)
            {
                merged.Add(check);
                continue;
            }
            var known = merged[index];
            merged[index] = known with
            {
                Day = check.Day > known.Day ? check.Day : known.Day,
                Recall = known.Recall == ReviewRecall.Forgotten || check.Recall == ReviewRecall.Forgotten ? ReviewRecall.Forgotten : ReviewRecall.Remembered,
            };
        }
        return [.. merged];
    }

    /// <summary>Le texte d'une ligne pour le fichier : sur une ligne, sans ce qui fermerait le commentaire de l'élément.</summary>
    public static string Clean(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var flat = string.Join(' ', text.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return flat.Replace("<!--", "<!-", StringComparison.Ordinal).Replace("-->", "->", StringComparison.Ordinal);
    }

    private static void Section(StringBuilder text, string title, IReadOnlyList<TodayLine> lines)
    {
        if (lines.Count == 0)
        {
            return;
        }
        text.Append("\n## ").Append(title).Append('\n');
        foreach (var line in lines)
        {
            text.Append(Line(line)).Append('\n');
        }
    }

    private static string Line(TodayLine line) =>
        $"- [ ] {Clean(line.Label)} · {line.Step} <!-- kyfrev {(line.Kind == ItemKind.Sheet ? "fiche" : "passage")} {line.Id} -->";

    private static string WithoutTime(string text) => WrittenPattern().Replace(text.ReplaceLineEndings("\n"), string.Empty);

    [GeneratedRegex(@"<!--\s*kyfrev\s+aujourdhui\s+(\d{4}-\d{2}-\d{2})\s*-->")]
    private static partial Regex DayPattern();

    [GeneratedRegex(@"^\s*[-*+]\s+\[(?<mark>.)\]\s+(?<label>.*?)\s*<!--\s*kyfrev\s+(?<kind>fiche|passage)\s+(?<id>\S+)\s*-->\s*$")]
    private static partial Regex CheckPattern();

    [GeneratedRegex(@"écrit par kyfRev à \d{1,2} h \d{2}")]
    private static partial Regex WrittenPattern();
}
