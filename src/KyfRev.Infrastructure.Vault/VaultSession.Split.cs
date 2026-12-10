using System.Collections.Immutable;
using KyfRev.Application.Text;
using KyfRev.Domain.Calendar;
using KyfRev.Domain.Reviews;

namespace KyfRev.Infrastructure.Vault;

/// <summary>
/// Découper une fiche (rangée 32B) : chaque partie choisie devient une fiche du même dossier, avec les mêmes étiquettes, qui
/// garde l'étape de la fiche d'origine ; la fiche d'origine garde le reste. Une partie qui porte un passage annoté ou une
/// définition reste où elle est : son ancrage ne se déplace pas en silence.
/// </summary>
public sealed partial class VaultSession
{
    /// <summary>Les parties d'une fiche présente, et celles qui ne peuvent pas la quitter.</summary>
    public ImmutableArray<SheetSplitPart> SplitPlanOf(string id)
    {
        var (_, parts, anchored) = ReadParts(id);
        return [.. parts.Select((part, index) => new SheetSplitPart(index, part.Title, SheetParts.WordCount(part.Text), anchored.Contains(index)))];
    }

    /// <summary>
    /// Fait une fiche de chacune des parties <paramref name="moved"/> (jamais la première, qui reste) ; rend leurs identifiants,
    /// dans l'ordre. Les nouvelles fiches sont écrites d'abord : si la fiche d'origine ne s'écrit pas, rien n'est perdu.
    /// </summary>
    public ImmutableArray<string> SplitSheet(string id, IReadOnlyCollection<int> moved, Moment now)
    {
        ArgumentNullException.ThrowIfNull(moved);
        return SplitSheetInto(id, [.. moved.Order().Select(index => new SheetSplitGroup(string.Empty, null, [index]))], now);
    }

    /// <summary>
    /// Fait une fiche de chaque groupe de parties (rangée 48B) : son titre, son dossier (créé s'il manque), les parties dans
    /// l'ordre de la fiche. Mêmes règles que <see cref="SplitSheet"/> : la première partie et les parties annotées restent.
    /// </summary>
    public ImmutableArray<string> SplitSheetInto(string id, IReadOnlyList<SheetSplitGroup> groups, Moment now)
    {
        ArgumentNullException.ThrowIfNull(groups);
        var (content, parts, anchored) = ReadParts(id);
        var moved = groups.SelectMany(group => group.Parts).ToList();
        if (moved.Count == 0
            || groups.Any(group => group.Parts.Count == 0)
            || moved.Distinct().Count() != moved.Count
            || moved.Any(index => index <= 0 || index >= parts.Length || anchored.Contains(index)))
        {
            throw new VaultException("Découpage refusé : la première partie reste dans la fiche, et une partie annotée aussi.");
        }
        var original = Sheet(id).Sheet;
        var folder = DisplayFolder(original.Path);
        var created = ImmutableArray.CreateBuilder<string>(groups.Count);
        foreach (var group in groups)
        {
            var taken = group.Parts.Order().Select(index => parts[index]).ToList();
            var title = group.Title.Trim() is { Length: > 0 } given ? given : taken[0].Title;
            // Une seule partie : son titre devient celui de la fiche ; plusieurs : elles gardent leurs titres sous le nouveau.
            var body = taken.Count == 1 ? taken[0].Body : string.Concat(taken.Select(part => part.Text));
            var target = (group.Folder ?? folder).Trim().Trim('/');
            var newId = CreateSheet(target.Length == 0 ? null : target, title, body, now);
            if (!original.Tags.IsEmpty)
            {
                SetTags(newId, original.Tags, now);
            }
            if (original.Tracking.Cycle is { } cycle)
            {
                // La partie garde l'étape et l'échéance de sa fiche : un premier cycle, au même point.
                ApplyToTracking(newId, tracking => Tracking.Restore(
                    new ActiveState(cycle with { Number = 1, SuspendedOn = null, IsNote = false }),
                    new CycleCounters(Started: 1, Completed: 0, Interrupted: 0),
                    tracking.History));
            }
            created.Add(newId);
        }
        var header = HeaderPart(content.Text);
        var kept = string.Concat(parts.Where((_, index) => !moved.Contains(index)).Select(part => part.Text));
        WriteText(id, header + kept, content.Fingerprint, session: null, now);
        return created.ToImmutable();
    }

    private (SheetContent Content, ImmutableArray<SheetPart> Parts, HashSet<int> Anchored) ReadParts(string id)
    {
        _ = RefreshTracking(id);
        var content = ReadSheet(id);
        var body = content.Text[KyfRev.Infrastructure.Vault.Sheets.FrontMatter.Split(content.Text).BodyStart..];
        var parts = SheetParts.Split(body);
        var anchored = new HashSet<int>();
        foreach (var annotation in AllAnnotations.Where(annotation => annotation.SheetId == id && annotation.TrashedAt is null))
        {
            var holders = Enumerable.Range(0, parts.Length).Where(index => parts[index].Text.Contains(annotation.Anchor.Exact, StringComparison.Ordinal)).ToList();
            // Introuvable, ou dans plusieurs parties : on ne sait pas laquelle le porte ; aucune ne part.
            if (holders.Count != 1)
            {
                anchored.UnionWith(Enumerable.Range(0, parts.Length));
                continue;
            }
            anchored.Add(holders[0]);
        }
        return (content, parts, anchored);
    }
}
