using System.Collections.Immutable;
using System.Globalization;

namespace KyfRev.Application.Model;

/// <summary>Ce que mesure le tableau « Ce qui reste à chaque étape » : tout le coffre, un dossier ou une étiquette.</summary>
public enum RetentionScope
{
    /// <summary>Tout le coffre.</summary>
    Vault,

    /// <summary>Un dossier, sous-dossiers compris.</summary>
    Folder,

    /// <summary>Une étiquette.</summary>
    Tag,
}

/// <summary>Une ligne du tableau : une étape, ou les rappels de consolidation.</summary>
/// <param name="Label">« J14 », ou « Rappels ».</param>
/// <param name="IsReminders">La ligne des rappels de consolidation.</param>
/// <param name="Validated">Révisions retrouvées.</param>
/// <param name="Forgotten">Révisions oubliées (« J'avais oublié »).</param>
public sealed record RetentionRow(string Label, bool IsReminders, int Validated, int Forgotten)
{
    /// <summary>Révisions comptées.</summary>
    public int Total => Validated + Forgotten;

    /// <summary>Assez de révisions pour un chiffre.</summary>
    public bool IsEnough => Total >= Retention.Threshold;

    /// <summary>La part des oublis, de 0 à 1.</summary>
    public double ForgottenShare => Total == 0 ? 0 : (double)Forgotten / Total;
}

/// <summary>
/// Ce qui reste à chaque étape (rangée 32A) : pour chaque étape et pour les rappels, la part retrouvée et la part oubliée,
/// sur une période. Tout vient de l'historique du suivi ; rien n'est écrit.
/// </summary>
public static class Retention
{
    /// <summary>Sous ce nombre de révisions, une étape n'a pas de chiffre : trois oublis sur sept ne veulent rien dire.</summary>
    public const int Threshold = 20;

    /// <summary>La période ouverte au départ, en semaines.</summary>
    public const int DefaultWeeks = 12;

    /// <summary>Les périodes au choix, en semaines.</summary>
    public static ImmutableArray<int> Periods { get; } = [4, 12, 52];

    /// <summary>Le libellé de la ligne des rappels.</summary>
    public const string RemindersLabel = "Rappels";

    /// <summary>
    /// Les étapes du tableau : celles de la séquence du coffre, puis celles que l'historique garde d'une séquence d'avant,
    /// dans l'ordre de leurs jours.
    /// </summary>
    public static ImmutableArray<string> StepsOf(ReviewHistory history)
    {
        ArgumentNullException.ThrowIfNull(history);
        var known = new HashSet<string>(history.Steps, StringComparer.Ordinal);
        var others = history.Items
            .SelectMany(item => item.Marks)
            .Where(mark => mark.Step is { } step && !known.Contains(step))
            .Select(mark => mark.Step!)
            .Distinct(StringComparer.Ordinal);
        return [.. history.Steps.Concat(others).OrderBy(DaysOf).ThenBy(step => step, StringComparer.Ordinal)];
    }

    /// <summary>Le premier jour d'une période de <paramref name="weeks"/> semaines finissant le jour <paramref name="day"/>.</summary>
    public static DateOnly PeriodStart(DateOnly day, int weeks) => day.AddDays(1 - (7 * weeks));

    /// <summary>Les lignes du tableau, pour les éléments que garde <paramref name="keep"/>, sur <paramref name="weeks"/> semaines.</summary>
    public static ImmutableArray<RetentionRow> Rows(ReviewHistory history, Func<MeasuredItem, bool> keep, int weeks)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(keep);
        var from = PeriodStart(history.Day, weeks);
        var steps = StepsOf(history);
        var tally = steps.ToDictionary(step => step, _ => (Validated: 0, Forgotten: 0), StringComparer.Ordinal);
        var reminders = (Validated: 0, Forgotten: 0);
        foreach (var mark in history.Items.Where(keep).SelectMany(item => item.Marks).Where(mark => mark.Day >= from && mark.Day <= history.Day))
        {
            var counts = mark.Step is { } step ? tally[step] : reminders;
            counts = mark.Forgotten ? counts with { Forgotten = counts.Forgotten + 1 } : counts with { Validated = counts.Validated + 1 };
            if (mark.Step is { } label)
            {
                tally[label] = counts;
            }
            else
            {
                reminders = counts;
            }
        }
        return
        [
            .. steps.Select(step => new RetentionRow(step, false, tally[step].Validated, tally[step].Forgotten)),
            new RetentionRow(RemindersLabel, true, reminders.Validated, reminders.Forgotten),
        ];
    }

    /// <summary>
    /// L'étape la plus fragile : parmi celles qui ont assez de révisions, la plus oubliée ; à égalité, la plus lointaine.
    /// Les rappels n'en sont pas : ce n'est pas une étape. Rien si aucune n'a assez de révisions.
    /// </summary>
    public static RetentionRow? Fragile(IEnumerable<RetentionRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        RetentionRow? fragile = null;
        foreach (var row in rows.Where(row => !row.IsReminders && row.IsEnough && row.Forgotten > 0))
        {
            if (fragile is null || row.ForgottenShare >= fragile.ForgottenShare)
            {
                fragile = row;
            }
        }
        return fragile;
    }

    /// <summary>Ce que garde une portée : tout, un dossier et ses sous-dossiers, ou une étiquette.</summary>
    public static Func<MeasuredItem, bool> Filter(RetentionScope scope, string? choice) => scope switch
    {
        RetentionScope.Folder when choice is not null => item => InFolder(item.Folder, choice),
        RetentionScope.Tag when choice is not null => item => item.Tags.Contains(choice, StringComparer.Ordinal),
        _ => _ => true,
    };

    /// <summary>Un dossier est <paramref name="folder"/> ou l'un de ses sous-dossiers ; le dossier vide est la racine seule.</summary>
    public static bool InFolder(string itemFolder, string folder)
    {
        ArgumentNullException.ThrowIfNull(itemFolder);
        ArgumentNullException.ThrowIfNull(folder);
        return folder.Length == 0
            ? itemFolder.Length == 0
            : itemFolder == folder || itemFolder.StartsWith(folder + "/", StringComparison.Ordinal);
    }

    /// <summary>Les dossiers au choix : chaque dossier qui contient un élément révisé, et ceux qui le contiennent.</summary>
    public static ImmutableArray<string> Folders(ReviewHistory history)
    {
        ArgumentNullException.ThrowIfNull(history);
        var folders = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in history.Items.Where(item => item.Marks.Length > 0))
        {
            if (item.Folder.Length == 0)
            {
                folders.Add(string.Empty);
                continue;
            }
            var parts = item.Folder.Split('/');
            for (var depth = 1; depth <= parts.Length; depth++)
            {
                folders.Add(string.Join('/', parts.Take(depth)));
            }
        }
        return [.. folders];
    }

    /// <summary>Les dossiers du premier niveau, pour le tableau de tous les dossiers d'un coup.</summary>
    public static ImmutableArray<string> TopFolders(ReviewHistory history) =>
        [.. Folders(history).Where(folder => !folder.Contains('/', StringComparison.Ordinal))];

    /// <summary>Les étiquettes au choix : celles des éléments révisés.</summary>
    public static ImmutableArray<string> Tags(ReviewHistory history)
    {
        ArgumentNullException.ThrowIfNull(history);
        return [.. history.Items.Where(item => item.Marks.Length > 0).SelectMany(item => item.Tags).Distinct(StringComparer.Ordinal).Order(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>Le jour d'une étape : 14 pour « J14 » ; les étapes sans jour lisible viennent à la fin.</summary>
    private static int DaysOf(string step) =>
        step.Length > 1 && int.TryParse(step.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var days) ? days : int.MaxValue;
}
