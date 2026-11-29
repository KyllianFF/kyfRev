using System.Collections.Immutable;
using KyfRev.Application.Ports;
using KyfRev.Domain.Reviews;
using KyfRev.Infrastructure.Vault.Files;
using KyfRev.Infrastructure.Vault.Format;
using KyfRev.Infrastructure.Vault.Json;
using KyfRev.Infrastructure.Vault.Paths;

namespace KyfRev.Infrastructure.Vault;

/// <summary>
/// Un coffre ouvert sur plusieurs postes, dans un dossier synchronisé : le verrou du coffre ne vaut que sur un poste, et
/// la session écrit le suivi d'une fiche, ses passages et les réglages à partir de ce qu'elle a lu. Avant de les changer,
/// elle relit donc le fichier s'il n'est plus celui qu'elle a lu ou écrit (son empreinte le dit) : ce qu'un autre poste y
/// a écrit entre-temps, une révision, un passage, un examen, est repris avant que le changement de ce poste ne s'y
/// ajoute, au lieu d'être effacé. Un fichier qui ne se lit pas pour l'instant laisse la session comme elle était.
/// </summary>
public sealed partial class VaultSession
{
    private readonly Dictionary<string, string> _trackingPrints = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _annotationPrints = new(StringComparer.Ordinal);
    private string? _settingsPrint;

    /// <summary>Le suivi d'une fiche vient d'être lu ou écrit, tel quel.</summary>
    private void KnowTracking(string id, ReadOnlySpan<byte> bytes) => _trackingPrints[id] = Fingerprint.Of(bytes);

    /// <summary>Les passages d'une fiche viennent d'être lus ou écrits, tels quels.</summary>
    private void KnowAnnotations(string sheetId, ReadOnlySpan<byte> bytes) => _annotationPrints[sheetId] = Fingerprint.Of(bytes);

    /// <summary>Les réglages viennent d'être lus ou écrits, tels quels.</summary>
    internal void KnowSettings(ReadOnlySpan<byte> bytes) => _settingsPrint = Fingerprint.Of(bytes);

    /// <summary>
    /// Reprend le suivi de la fiche tel qu'un autre poste l'a écrit, s'il a changé depuis qu'il a été lu ou écrit ici :
    /// son étape, ses révisions, son archivage. Le chemin, l'empreinte, le titre et les étiquettes restent ceux que ce poste
    /// a relevés sur la fiche elle-même. Une révision faite ici ne se perd pas : le suivi du disque n'est repris que si son
    /// historique prolonge celui de ce poste. Plus ancien (une copie d'avant apportée par la synchronisation) ou parti
    /// ailleurs (deux postes qui ont révisé sans se voir), il laisse celui de ce poste, qui sera écrit.
    /// </summary>
    /// <returns>Ce qui est arrivé au suivi de ce poste.</returns>
    private TrackingReread RefreshTracking(string id)
    {
        if (!_sheets.TryGetValue(id, out var entry)
            || TryReadAllBytes(Confine(VaultPath.Create($"{VaultLayout.SheetTracking}/{id}.json"))) is not { } bytes
            || IsKnown(_trackingPrints, id, bytes))
        {
            return TrackingReread.Same;
        }
        TrackedSheetFile disk;
        try
        {
            disk = TrackedSheetFile.Read(bytes);
        }
        catch (VaultFormatException)
        {
            // Illisible : le suivi de ce poste reste, et sera écrit tel quel.
            return TrackingReread.Same;
        }
        if (disk.Id != id)
        {
            return TrackingReread.Same;
        }
        if (!Prolongs(disk.Tracking.History, entry.Sheet.Tracking.History))
        {
            return Prolongs(entry.Sheet.Tracking.History, disk.Tracking.History) ? TrackingReread.DiskBehind : TrackingReread.Diverged;
        }
        _sheets[id] = entry with { Sheet = entry.Sheet with { Tracking = disk.Tracking, Unknown = disk.Unknown } };
        KnowTracking(id, bytes);
        return TrackingReread.Taken;
    }

    /// <summary>
    /// <paramref name="longer"/> reprend tout <paramref name="history"/>, dans l'ordre, puis le prolonge peut-être : chaque
    /// événement se reconnaît à sa nature et à son instant.
    /// </summary>
    private static bool Prolongs(ImmutableArray<TrackingEvent> longer, ImmutableArray<TrackingEvent> history) =>
        longer.Length >= history.Length
        && history.Select((item, index) => item.GetType() == longer[index].GetType() && item.At == longer[index].At).All(same => same);

    /// <summary>
    /// Relit ce que la synchronisation vient de changer sur le disque. Le suivi changé ailleurs est repris quand il prolonge
    /// celui de ce poste ; s'il est plus ancien ou parti ailleurs, celui de ce poste reste et se réécrit (hors lecture seule),
    /// pour que ses révisions ne se perdent pas. Les fiches dont le fichier a changé sont nommées : la vue qui en montre une
    /// la relit. Ce qui n'est que l'état de l'application (le verrou, la présence des postes, les versions) ne compte pas.
    /// </summary>
    /// <param name="paths">Les chemins changés, relatifs au dossier du coffre, ou <see cref="IDiskWatcher.Everything"/>.</param>
    public DiskChanges Reread(IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        IReadOnlyList<string> changed;
        try
        {
            changed = _storage.VaultPathsOf(paths);
        }
        catch (Exception exception) when (IsIo(exception))
        {
            // Un index en cours de synchronisation : la prochaine relecture le reprendra.
            return DiskChanges.None;
        }
        var everything = changed.Contains(IDiskWatcher.Everything);
        var trackingPrefix = VaultLayout.SheetTracking + "/";
        var trackingIds = everything
            ? [.. _sheets.Keys]
            : changed.Where(path => path.StartsWith(trackingPrefix, StringComparison.Ordinal) && path.EndsWith(".json", StringComparison.Ordinal))
                .Select(path => path[trackingPrefix.Length..^".json".Length])
                .Where(_sheets.ContainsKey)
                .Distinct(StringComparer.Ordinal)
                .ToList();
        var tracking = new List<string>();
        foreach (var id in trackingIds)
        {
            switch (RefreshTracking(id))
            {
                case TrackingReread.Taken:
                    tracking.Add(id);
                    break;
                case TrackingReread.DiskBehind when !IsReadOnly:
                    // Une copie d'avant a remplacé le fichier : la révision faite ici y revient. Parti ailleurs, le fichier
                    // reste tel quel jusqu'à la prochaine écriture de ce poste ; ce qu'il a de plus est peut-être aussi dans
                    // une copie de conflit, que la santé du coffre nomme.
                    _ = TryRewriteTracking(_sheets[id].Sheet);
                    break;
            }
        }
        var sheetPaths = changed.Where(path => path.EndsWith(".md", StringComparison.OrdinalIgnoreCase)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var sheets = _sheets.Values
            .Where(entry => everything || sheetPaths.Contains(entry.Sheet.Path.Value))
            .Select(entry => entry.Sheet.Id)
            .ToList();
        return new DiskChanges(sheets, tracking, everything);
    }

    /// <summary>Ce que la relecture a fait du suivi d'une fiche.</summary>
    private enum TrackingReread
    {
        /// <summary>Le disque dit ce que ce poste sait déjà, ou ne se lit pas.</summary>
        Same,

        /// <summary>Le suivi du disque prolonge celui de ce poste : il est repris.</summary>
        Taken,

        /// <summary>Le suivi du disque est plus ancien que celui de ce poste (une copie d'avant) : celui de ce poste reste.</summary>
        DiskBehind,

        /// <summary>Les deux suivis sont partis chacun de leur côté : celui de ce poste reste.</summary>
        Diverged,
    }

    /// <summary>Reprend les passages et les définitions d'une fiche tels qu'un autre poste les a écrits, s'ils ont changé.</summary>
    private void RefreshAnnotations(string sheetId)
    {
        if (!VaultIds.IsSheetId(sheetId)
            || TryReadAllBytes(Confine(VaultPath.Create($"{VaultLayout.Annotations}/{sheetId}.json"))) is not { } bytes
            || IsKnown(_annotationPrints, sheetId, bytes))
        {
            return;
        }
        AnnotationsFile disk;
        try
        {
            disk = AnnotationsFile.Read(bytes);
        }
        catch (VaultFormatException)
        {
            return;
        }
        if (disk.SheetId == sheetId)
        {
            _annotations[sheetId] = disk;
            _unreadableAnnotations.Remove(sheetId);
            KnowAnnotations(sheetId, bytes);
        }
    }

    /// <summary>Reprend les réglages du coffre tels qu'un autre poste les a écrits, s'ils ont changé : ses examens, ses préférences.</summary>
    private void RefreshSettings()
    {
        if (TryReadAllBytes(Confine(SettingsPath)) is not { } bytes || _settingsPrint == Fingerprint.Of(bytes))
        {
            return;
        }
        try
        {
            Settings = VaultSettingsFile.Read(bytes);
        }
        catch (VaultFormatException)
        {
            return;
        }
        KnowSettings(bytes);
    }

    private static bool IsKnown(Dictionary<string, string> prints, string key, ReadOnlySpan<byte> bytes) =>
        prints.TryGetValue(key, out var known) && known == Fingerprint.Of(bytes);
}
