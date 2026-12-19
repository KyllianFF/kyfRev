using System.Runtime.InteropServices;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Infrastructure.Vault.Files;

namespace KyfRev.Conversion;

/// <summary>
/// Les dossiers temporaires de conversion restés, sur le disque (rangée 61) : les vérifier au lancement, les mesurer, et les
/// retirer à la demande expresse de la personne. C'est le seul effacement d'un dossier qu'aucune conversion en cours n'a créé ;
/// il n'a lieu que si toutes les vérifications passent, refaites au moment d'effacer : le chemin noté exact (aucun lien ne
/// mène ailleurs), un dossier et non un lien, le nom d'un dossier temporaire de la destination notée (à côté d'elle), et
/// aucune conversion qui y travaille (son marqueur, s'il est là, n'est tenu par personne).
/// </summary>
/// <remarks>
/// Le retrait tient le marqueur pendant tout le reste, efface le contenu sans jamais entrer dans un lien (un lien, une
/// jonction, même cassés, sont retirés comme liens, jamais leur cible) : les fichiers et les liens d'abord, puis les dossiers,
/// du plus profond au moins profond. Il relâche alors le marqueur, l'efface, puis efface le dossier. Il s'arrête au premier
/// élément qui ne s'efface pas, et le nomme par son chemin dans le dossier ; jamais un message d'exception, qui dirait le
/// chemin complet en anglais.
/// </remarks>
/// <param name="disk">Là où le retrait efface : le disque par défaut ; dans les essais, un disque qui note ce qu'il efface.</param>
public sealed class ConversionLeftovers(VaultStorage? disk = null) : IConversionLeftovers
{
    private const int ErrorPathNotFound = 3;
    private const int ErrorAccessDenied = 5;
    private const int ErrorSharingViolation = 32;
    private const int ErrorLockViolation = 33;
    private const int ErrorIoDevice = 1117;
    private const int Win32Facility = 7;

    private readonly VaultStorage _disk = disk ?? DiskStorage.Instance;

    /// <inheritdoc/>
    public LeftoverState Check(ConversionLeftover leftover)
    {
        ArgumentNullException.ThrowIfNull(leftover);
        if (Inspect(leftover) is { } state)
        {
            return state;
        }
        try
        {
            using var mark = HoldMark(MarkOf(leftover));
            return LeftoverState.Present;
        }
        catch (IOException exception) when (IsHeld(exception))
        {
            return LeftoverState.Busy;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Un marqueur qui ne s'ouvre pas pour une autre raison (un droit) : le dossier est signalé, son retrait le dira.
            return LeftoverState.Present;
        }
    }

    /// <inheritdoc/>
    public LeftoverContents? Measure(ConversionLeftover leftover)
    {
        ArgumentNullException.ThrowIfNull(leftover);
        if (Inspect(leftover) is not null)
        {
            return null;
        }
        try
        {
            var files = Contents(leftover).Where(entry => !entry.IsDirectory).ToList();
            return new LeftoverContents(files.Count, files.Sum(file => file.Length));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    public LeftoverPurge Purge(ConversionLeftover leftover, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(leftover);
        switch (Inspect(leftover))
        {
            case LeftoverState.Gone:
                return new LeftoverPurge(LeftoverOutcome.Gone);
            case LeftoverState.Changed:
                return new LeftoverPurge(LeftoverOutcome.Changed);
            case LeftoverState.Unreachable:
                return new LeftoverPurge(LeftoverOutcome.Refused, leftover.Name, SystemMessage(ErrorPathNotFound));
        }
        var markPath = MarkOf(leftover);
        FileStream? mark = null;
        try
        {
            try
            {
                mark = HoldMark(markPath);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Tenu : une conversion y travaille encore, ou un autre programme l'a ouvert. Rien n'est effacé.
                return Failure(VaultConversion.MarkFile, exception);
            }
            if (EraseContents(leftover, cancellation) is { } unfinished)
            {
                return unfinished;
            }
            // Le marqueur part en dernier, relâché juste avant : jusque-là, aucune conversion ne pouvait le reprendre.
            mark?.Dispose();
            mark = null;
            return Erase(markPath, VaultConversion.MarkFile) ?? Erase(leftover.Folder, leftover.Name) ?? new LeftoverPurge(LeftoverOutcome.Done);
        }
        finally
        {
            mark?.Dispose();
        }
    }

    /// <summary>
    /// Efface le contenu du dossier, son marqueur excepté : les fichiers et les liens, puis les dossiers du plus profond au
    /// moins profond, chacun vide à son tour. Rien si tout est effacé ; sinon le premier échec, ou l'arrêt demandé entre deux
    /// éléments.
    /// </summary>
    private LeftoverPurge? EraseContents(ConversionLeftover leftover, CancellationToken cancellation)
    {
        List<StorageEntry> entries;
        try
        {
            entries = Contents(leftover);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failure(leftover.Name, exception);
        }
        var ordered = entries.Where(entry => !entry.IsDirectory || entry.IsLink)
            .Concat(entries.Where(entry => entry.IsDirectory && !entry.IsLink).OrderByDescending(entry => entry.FullName.Length));
        foreach (var entry in ordered)
        {
            if (cancellation.IsCancellationRequested)
            {
                return new LeftoverPurge(LeftoverOutcome.Stopped);
            }
            if (Erase(entry.FullName, Path.GetRelativePath(leftover.Folder, entry.FullName)) is { } failure)
            {
                return failure;
            }
        }
        return cancellation.IsCancellationRequested ? new LeftoverPurge(LeftoverOutcome.Stopped) : null;
    }

    /// <summary>
    /// Les vérifications du dossier, sans son marqueur : rien si elles passent ; sinon ce qu'il est devenu. Il est parti, ou le
    /// disque ne répond pas ; ou il a changé : un autre chemin que celui noté (écrit autrement, ou un lien sur le chemin), un
    /// lien plutôt qu'un dossier, ou un nom qui n'est pas celui d'un dossier temporaire de la destination notée, à côté d'elle.
    /// </summary>
    private LeftoverState? Inspect(ConversionLeftover leftover)
    {
        var folder = leftover.Folder;
        try
        {
            switch (Presences.Of(folder))
            {
                case Presence.Gone:
                    return LeftoverState.Gone;
                case Presence.Unreachable:
                    return LeftoverState.Unreachable;
            }
            if (!IsPlainFolder(folder))
            {
                return LeftoverState.Changed;
            }
            var exact = string.Equals(Path.GetFullPath(folder), folder, StringComparison.Ordinal)
                && string.Equals(_disk.RealPath(folder), folder, StringComparison.OrdinalIgnoreCase);
            var beside = string.Equals(Path.GetDirectoryName(folder), Path.GetDirectoryName(leftover.Destination), StringComparison.OrdinalIgnoreCase)
                && VaultConversion.IsTemporaryOf(leftover.Destination, folder);
            return exact && beside ? null : LeftoverState.Changed;
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            return LeftoverState.Changed;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return LeftoverState.Unreachable;
        }
    }

    /// <summary>
    /// Un dossier, et non un lien : ni lien symbolique ni jonction. Un dossier d'un service de synchronisation (Proton Drive,
    /// OneDrive) est un point d'analyse sans cible : il passe. Un point d'analyse qui ne se lit pas compte comme un lien.
    /// </summary>
    private static bool IsPlainFolder(string folder)
    {
        var attributes = File.GetAttributes(folder);
        if (!attributes.HasFlag(FileAttributes.Directory))
        {
            return false;
        }
        if (!attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            return true;
        }
        try
        {
            return new DirectoryInfo(folder).LinkTarget is null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Ce que contient le dossier, à toute profondeur, sans entrer dans un lien : tout, son marqueur excepté.</summary>
    private List<StorageEntry> Contents(ConversionLeftover leftover)
    {
        var mark = MarkOf(leftover);
        return [.. _disk.AllEntries(leftover.Folder).Where(entry => !string.Equals(entry.FullName, mark, StringComparison.OrdinalIgnoreCase))];
    }

    /// <summary>Efface un élément : rien s'il est parti ; sinon l'échec, qui le nomme par son chemin dans le dossier.</summary>
    private LeftoverPurge? Erase(string path, string item)
    {
        try
        {
            _disk.Purge(path);
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failure(item, exception);
        }
    }

    /// <summary>
    /// L'échec sur <paramref name="item"/> : utilisé par un autre programme (un partage refusé, un verrou), ou refusé pour
    /// une autre raison, que Windows dit dans sa langue.
    /// </summary>
    private static LeftoverPurge Failure(string item, Exception exception) =>
        IsHeld(exception)
            ? new LeftoverPurge(LeftoverOutcome.Held, item)
            : new LeftoverPurge(LeftoverOutcome.Refused, item, SystemMessage(Win32Code(exception) ?? (exception is UnauthorizedAccessException ? ErrorAccessDenied : ErrorIoDevice)));

    /// <summary>Un fichier ouvert par un autre programme : un partage refusé, ou une plage verrouillée.</summary>
    private static bool IsHeld(Exception exception) => Win32Code(exception) is ErrorSharingViolation or ErrorLockViolation;

    /// <summary>Le code d'erreur de Windows que porte l'exception, s'il en porte un.</summary>
    private static int? Win32Code(Exception exception) =>
        ((exception.HResult >> 16) & 0x1FFF) == Win32Facility ? exception.HResult & 0xFFFF : null;

    /// <summary>Le message de Windows pour ce code, dans sa langue, sans espace ni point final : il se met entre parenthèses.</summary>
    private static string SystemMessage(int code) => Marshal.GetPInvokeErrorMessage(code).TrimEnd().TrimEnd('.');

    /// <summary>Tient le marqueur, comme la conversion le tenait : rien s'il n'est pas là.</summary>
    private static FileStream? HoldMark(string path)
    {
        try
        {
            return new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Delete);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private static string MarkOf(ConversionLeftover leftover) => Path.Combine(leftover.Folder, VaultConversion.MarkFile);
}
