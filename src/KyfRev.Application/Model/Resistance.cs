using System.Collections.Immutable;

namespace KyfRev.Application.Model;

/// <summary>
/// Les éléments qui résistent (rangée 32B) : oubliés au moins autant de fois que le seuil, depuis leur création. Rien n'est
/// suspendu ni changé : la liste dit ce qu'on sait, et propose des pistes.
/// </summary>
public static class Resistance
{
    /// <summary>Le seuil au départ : quatre oublis.</summary>
    public const int DefaultThreshold = 4;

    /// <summary>Le plus petit seuil : un seul oubli ne dit rien.</summary>
    public const int MinimumThreshold = 2;

    /// <summary>Le plus grand seuil.</summary>
    public const int MaximumThreshold = 20;

    /// <summary>Deux éléments oubliés ensemble au moins autant de fois se confondent peut-être.</summary>
    public const int TogetherMinimum = 3;

    /// <summary>
    /// Les éléments en révision oubliés au moins <paramref name="threshold"/> fois, sauf ceux qu'on a demandé de ne plus
    /// signaler ; du plus oublié au moins oublié, puis du dernier oubli le plus récent au plus ancien.
    /// </summary>
    /// <param name="history">L'historique du coffre.</param>
    /// <param name="threshold">Le seuil d'oublis.</param>
    /// <param name="dismissed">Les éléments à ne plus signaler.</param>
    /// <param name="shapeOf">La forme d'une fiche, lue dans son texte ; rien si elle ne se lit pas.</param>
    public static ImmutableArray<ResistingItem> Find(ReviewHistory history, int threshold, IReadOnlySet<string> dismissed, Func<string, SheetShape?> shapeOf)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(dismissed);
        ArgumentNullException.ThrowIfNull(shapeOf);
        threshold = Math.Clamp(threshold, MinimumThreshold, MaximumThreshold);
        var forgottenDays = history.Items
            .Select(item => (Item: item, Days: item.Marks.Where(mark => mark.Forgotten && !mark.IsReminder).Select(mark => mark.Day).ToHashSet()))
            .Where(entry => entry.Days.Count > 0)
            .ToList();
        var found = new List<ResistingItem>();
        foreach (var (item, days) in forgottenDays)
        {
            var reviews = item.Marks.Where(mark => !mark.IsReminder).ToList();
            var forgotten = reviews.Count(mark => mark.Forgotten);
            if (!item.InReview || forgotten < threshold || dismissed.Contains(item.Id))
            {
                continue;
            }
            var last = reviews.Last(mark => mark.Forgotten);
            var (with, together) = (default(MeasuredItem), 0);
            foreach (var (other, otherDays) in forgottenDays)
            {
                if (ReferenceEquals(other, item))
                {
                    continue;
                }
                var common = days.Count(otherDays.Contains);
                if (common >= TogetherMinimum && common > together)
                {
                    (with, together) = (other, common);
                }
            }
            var shape = item.Kind == MeasuredKind.Sheet ? shapeOf(item.Id) : null;
            found.Add(new ResistingItem(item, forgotten, reviews.Count, last, with, with is null ? 0 : together, shape));
        }
        return [.. found.OrderByDescending(resisting => resisting.Forgotten).ThenByDescending(resisting => resisting.Last.Day).ThenBy(resisting => resisting.Item.Title, StringComparer.CurrentCultureIgnoreCase)];
    }
}
