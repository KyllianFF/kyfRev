using System.Collections.Immutable;
using KyfRev.Application.Text;
using KyfRev.Domain.Reviews;
using KyfRev.Infrastructure.Vault.Sheets;

namespace KyfRev.Infrastructure.Vault;

/// <summary>
/// Les mesures de la révision (rangée 32) : l'historique de chaque fiche, passage et définition, tel que le suivi le garde.
/// Rien n'est écrit.
/// </summary>
public sealed partial class VaultSession
{
    /// <summary>L'historique de toutes les révisions au jour <paramref name="day"/>.</summary>
    public ReviewHistory ReviewHistory(DateOnly day)
    {
        var items = ImmutableArray.CreateBuilder<MeasuredItem>();
        foreach (var entry in _sheets.Values)
        {
            var sheet = entry.Sheet;
            items.Add(new MeasuredItem(
                MeasuredKind.Sheet,
                sheet.Id,
                sheet.Id,
                sheet.Title,
                DisplayFolder(sheet.Path),
                sheet.Tags,
                entry.Presence == FilePresence.Present && sheet.Tracking.DueCycle is not null,
                HasComment: true,
                MarksOf(sheet.Tracking)));
        }
        foreach (var annotation in AllAnnotations)
        {
            var sheet = _sheets.GetValueOrDefault(annotation.SheetId);
            var definition = annotation.Definition;
            items.Add(new MeasuredItem(
                definition is null ? MeasuredKind.Passage : MeasuredKind.Definition,
                annotation.Id,
                annotation.SheetId,
                definition?.Term ?? Abbreviate(annotation.Anchor.Exact),
                sheet is null ? string.Empty : DisplayFolder(sheet.Sheet.Path),
                sheet?.Sheet.Tags ?? [],
                annotation.TrashedAt is null && sheet?.Presence == FilePresence.Present && annotation.Tracking.DueCycle is not null,
                definition is not null || !string.IsNullOrWhiteSpace(annotation.Comment),
                MarksOf(annotation.Tracking)));
        }
        var sequence = Settings.Sequence;
        return new ReviewHistory(day, [.. Enumerable.Range(1, sequence.LastStep).Select(sequence.Label)], items.ToImmutable());
    }

    /// <summary>La forme d'une fiche présente, lue dans son texte ; rien si elle n'est pas là ou ne se lit pas.</summary>
    public SheetShape? SheetShapeOf(string id)
    {
        if (!_sheets.TryGetValue(id, out var entry) || entry.Presence != FilePresence.Present)
        {
            return null;
        }
        try
        {
            var text = ReadSheet(id).Text;
            return SheetParts.ShapeOf(text[FrontMatter.Split(text).BodyStart..]);
        }
        catch (VaultException)
        {
            // Illisible (pas en UTF-8, disparu depuis la lecture du coffre) : la forme ne se dit pas, la ligne reste.
            return null;
        }
    }

    /// <summary>Les révisions d'un historique : les étapes validées ou oubliées (sans les J0), et les rappels traités.</summary>
    private static ImmutableArray<RecallMark> MarksOf(Tracking tracking) =>
    [
        .. tracking.History.Select(historyEvent => historyEvent switch
        {
            ReviewEvent { Origin: null } review => new RecallMark(review.Day, review.StepLabel, review.Forgotten) { Confidence = review.Confidence },
            ReminderEvent reminder => new RecallMark(reminder.Day, null, reminder.Outcome != ReminderOutcome.Known),
            _ => null,
        }).OfType<RecallMark>(),
    ];
}
