using System.Collections.Immutable;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Application.Text;

namespace KyfRev.Application.UseCases;

/// <summary>Ce qu'a fait une demande d'écrire <c>Aujourd'hui.md</c>.</summary>
public enum TodayFileWrite
{
    /// <summary>Le fichier est écrit pour aujourd'hui.</summary>
    Written,

    /// <summary>Il disait déjà la même chose : il n'est pas réécrit.</summary>
    Unchanged,

    /// <summary>Des cases cochées ailleurs attendent une réponse : réécrit, il les perdrait.</summary>
    Waiting,

    /// <summary>Le coffre est chiffré : le fichier serait en clair, il n'est pas écrit.</summary>
    Encrypted,

    /// <summary>Le coffre est ouvert en lecture seule : rien ne s'y écrit.</summary>
    ReadOnly,
}

/// <summary>
/// <c>Aujourd'hui.md</c> (rangée 35D) : ce qui est à réviser, écrit à la racine du coffre pour qu'une application Markdown du
/// téléphone l'ouvre ; ses cases cochées, relues à l'ouverture suivante. Rien n'est enregistré sans réponse : les cases
/// attendent, et le fichier n'est pas réécrit tant qu'elles attendent. Un coffre chiffré n'a pas de fichier : il serait en clair.
/// Les copies de conflit qu'une synchronisation pose à côté de lui sont relues aussi, sans perte, et jamais effacées.
/// </summary>
public sealed class TodayFileUseCases(VaultHost host, TimeProvider time)
{
    /// <summary>Le coffre ouvert est chiffré : le fichier lui est refusé.</summary>
    public Outcome<bool> IsEncrypted() => host.Use(vault => vault.IsEncrypted);

    /// <summary>
    /// Les révisions cochées ailleurs, dans le fichier et ses copies, qui ne sont pas encore enregistrées : un fichier dont le jour
    /// n'est pas après <paramref name="answered"/> a déjà eu sa réponse, et un élément revu depuis ce jour-là n'y est plus.
    /// </summary>
    public Outcome<ImmutableArray<TodayCheck>> Pending(DateOnly? answered)
    {
        var now = Present.Of(time).Now;
        return host.Use(vault => vault.IsEncrypted ? [] : StillToRecord(vault, now, answered));
    }

    /// <summary>
    /// Écrit le fichier pour aujourd'hui. Si <paramref name="keepsChecks"/>, des cases qui attendent une réponse le gardent tel
    /// qu'il est ; un fichier qui dirait la même chose n'est pas réécrit.
    /// </summary>
    public Outcome<TodayFileWrite> Write(DateOnly? answered, bool keepsChecks)
    {
        var present = Present.Of(time);
        var now = present.Now;
        var at = TimeOnly.FromDateTime(present.Local);
        return host.Use(vault =>
        {
            if (vault.IsEncrypted)
            {
                return TodayFileWrite.Encrypted;
            }
            if (vault.IsReadOnly)
            {
                return TodayFileWrite.ReadOnly;
            }
            if (keepsChecks && StillToRecord(vault, now, answered).Length > 0)
            {
                return TodayFileWrite.Waiting;
            }
            vault.PrepareDay(now);
            var text = TextOf(vault, now.Day, at);
            var current = vault.RootNotes(TodayFile.NamePrefix).FirstOrDefault(note => note.Name == TodayFile.FileName)?.Text;
            if (TodayFile.SameContent(current, text))
            {
                return TodayFileWrite.Unchanged;
            }
            vault.WriteRootNote(TodayFile.FileName, text);
            return TodayFileWrite.Written;
        });
    }

    /// <summary>
    /// Enregistre les révisions choisies, chacune au jour de son fichier (aujourd'hui, ou antidatée), retrouvée ou oubliée ; rend
    /// le nombre de celles qui l'ont été. Une révision refusée (déjà faite, élément disparu) n'empêche pas les suivantes.
    /// </summary>
    public Outcome<int> Record(IReadOnlyList<TodayCheck> chosen)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        var now = Present.Of(time).Now;
        if (host.Use(vault => vault.IsReadOnly) is { Succeeded: false } closed)
        {
            return Outcome.Refused<int>(closed.Error!);
        }
        return Outcome.Of(chosen.Count(check => host.Use(vault => vault.ValidateReview(check.Kind, check.Id, now, check.Day < now.Day ? check.Day : null, check.Recall)).Succeeded));
    }

    private static ImmutableArray<TodayCheck> StillToRecord(IVault vault, Domain.Calendar.Moment now, DateOnly? answered)
    {
        var files = vault.RootNotes(TodayFile.NamePrefix)
            .Select(note => TodayFile.Read(note.Text))
            .OfType<TodayFileContent>()
            .Where(file => file.Day <= now.Day && (answered is not { } done || file.Day > done));
        var checks = TodayFile.Merge(files);
        if (checks.IsEmpty)
        {
            return [];
        }
        // Encore dû, et pas revu depuis le jour du fichier : ce qui est revu ailleurs, ou n'est plus à réviser, est passé.
        var dashboard = vault.Dashboard(now.Day, countsDisk: false);
        var due = dashboard.Overdue.Concat(dashboard.Today).ToDictionary(item => (item.Kind, item.Id));
        return [.. checks.Where(check => due.TryGetValue((check.Kind, check.Id), out var item) && item.LastReview < check.Day)];
    }

    private static string TextOf(IVault vault, DateOnly day, TimeOnly at)
    {
        var dashboard = vault.Dashboard(day, countsDisk: false);
        var items = dashboard.Overdue.Concat(dashboard.Today).Where(item => item.FilePresent).ToList();
        var explained = items.Any(item => item.Term is not null)
            ? vault.Definitions(day).ToDictionary(definition => definition.Id, definition => definition.Explanation, StringComparer.Ordinal)
            : [];
        var sheets = items.Where(item => item.Kind == ItemKind.Sheet).Select(item => new TodayLine(item.Kind, item.Id, item.Title, item.Step)).ToList();
        var passages = items.Where(item => item.Kind == ItemKind.Passage && item.Term is null)
            .Select(item => new TodayLine(item.Kind, item.Id, $"« {item.Excerpt} » · {item.Title}", item.Step)).ToList();
        var definitions = items.Where(item => item.Term is not null)
            .Select(item => new TodayLine(item.Kind, item.Id, explained.TryGetValue(item.Id, out var meaning) ? $"**{item.Term}** : {meaning}" : $"**{item.Term}**", item.Step)).ToList();
        return TodayFile.Write(day, at, sheets, passages, definitions);
    }
}
