using System.Collections.Immutable;
using KyfRev.Domain.Reviews;

namespace KyfRev.Application.Model;

/// <summary>Une ligne du tableau « Sûr ou hésitant, avant de voir » : les révisions où l'on s'est dit sûr, ou hésitant.</summary>
/// <param name="Confidence">Sûr ou hésitant.</param>
/// <param name="Found">Révisions retrouvées.</param>
/// <param name="Forgotten">Révisions oubliées (« J'avais oublié »).</param>
public sealed record CalibrationRow(ReviewConfidence Confidence, int Found, int Forgotten)
{
    /// <summary>Révisions comptées.</summary>
    public int Total => Found + Forgotten;

    /// <summary>Assez de révisions pour un chiffre : le même seuil que « Ce qui reste à chaque étape ».</summary>
    public bool IsEnough => Total >= Retention.Threshold;

    /// <summary>La part retrouvée, de 0 à 1.</summary>
    public double FoundShare => Total == 0 ? 0 : (double)Found / Total;
}

/// <summary>Un élément oublié alors qu'on s'était dit sûr, et la dernière fois que c'est arrivé.</summary>
/// <param name="Item">L'élément.</param>
/// <param name="Last">La dernière révision « sûr mais oublié ».</param>
public sealed record SureButForgottenItem(MeasuredItem Item, RecallMark Last);

/// <summary>Le tableau de la rangée 32D, sur une période.</summary>
/// <param name="Sure">Les révisions où l'on s'est dit sûr.</param>
/// <param name="Hesitant">Les révisions où l'on s'est dit hésitant.</param>
/// <param name="SureButForgotten">Les éléments oubliés alors qu'on s'était dit sûr, du plus récent au plus ancien.</param>
public sealed record CalibrationTable(CalibrationRow Sure, CalibrationRow Hesitant, ImmutableArray<SureButForgottenItem> SureButForgotten)
{
    /// <summary>Au moins une révision où l'on a dit sûr ou hésitant : le tableau se montre.</summary>
    public bool HasAny => Sure.Total + Hesitant.Total > 0;
}

/// <summary>
/// Sûr ou hésitant, avant de voir (rangée 32D) : quand on se dit sûr, retrouve-t-on vraiment ? Tout vient de l'historique du
/// suivi, des révisions où l'on a répondu ; rien n'est écrit. Les rappels de consolidation n'en sont pas : on ne s'y dit rien.
/// </summary>
public static class Calibration
{
    /// <summary>Le tableau de tout le coffre sur <paramref name="weeks"/> semaines finissant le jour de l'historique.</summary>
    public static CalibrationTable Of(ReviewHistory history, int weeks)
    {
        ArgumentNullException.ThrowIfNull(history);
        var from = Retention.PeriodStart(history.Day, weeks);
        var sure = (Found: 0, Forgotten: 0);
        var hesitant = (Found: 0, Forgotten: 0);
        var surprised = new List<SureButForgottenItem>();
        foreach (var item in history.Items)
        {
            RecallMark? last = null;
            foreach (var mark in item.Marks.Where(mark => mark.Confidence is not null && mark.Day >= from && mark.Day <= history.Day))
            {
                var counts = mark.Confidence == ReviewConfidence.Sure ? sure : hesitant;
                counts = mark.Forgotten ? counts with { Forgotten = counts.Forgotten + 1 } : counts with { Found = counts.Found + 1 };
                if (mark.Confidence == ReviewConfidence.Sure)
                {
                    sure = counts;
                    last = mark.Forgotten && (last is null || mark.Day >= last.Day) ? mark : last;
                }
                else
                {
                    hesitant = counts;
                }
            }
            if (last is not null)
            {
                surprised.Add(new SureButForgottenItem(item, last));
            }
        }
        return new CalibrationTable(
            new CalibrationRow(ReviewConfidence.Sure, sure.Found, sure.Forgotten),
            new CalibrationRow(ReviewConfidence.Hesitant, hesitant.Found, hesitant.Forgotten),
            [.. surprised.OrderByDescending(entry => entry.Last.Day).ThenBy(entry => entry.Item.Title, StringComparer.CurrentCultureIgnoreCase)]);
    }
}
