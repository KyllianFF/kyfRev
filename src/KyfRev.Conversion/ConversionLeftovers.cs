using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Infrastructure.Vault;
using KyfRev.Infrastructure.Vault.Files;
using Microsoft.Win32.SafeHandles;

namespace KyfRev.Conversion;

/// <summary>
/// Les dossiers temporaires de conversion restés, sur le disque (rangée 61) : les vérifier au lancement, les mesurer, et les
/// retirer à la demande expresse de la personne. C'est le seul effacement d'un dossier qu'aucune conversion en cours n'a créé ;
/// il n'a lieu que si toutes les vérifications passent, refaites au moment d'effacer : le chemin noté exact (aucun lien ne
/// mène ailleurs), un dossier et non un lien, le nom d'un dossier temporaire de la destination notée (à côté d'elle), aucune
/// conversion qui y travaille (son marqueur, s'il est là, n'est tenu par personne), et aucun coffre ouvert dedans.
/// </summary>
/// <remarks>
/// <para>
/// Le retrait ouvre le dossier et le tient par son handle, sans suivre un lien et sans partager l'effacement : il vérifie par
/// ce handle que c'est un dossier, et non un lien, à l'endroit noté ; tant qu'il le tient, ni lui ni ses parents ne se
/// renomment. Il tient ensuite le marqueur pendant tout le reste.
/// </para>
/// <para>
/// Il descend alors dossier par dossier, chacun tenu et vérifié de même pendant qu'on efface ce qu'il contient : les fichiers
/// et les liens d'abord, chacun par un effacement qui ne suit jamais un lien (une jonction, même cassée, est retirée comme
/// lien, jamais sa cible), puis ses dossiers, par la même descente. Chaque dossier, relâché, s'efface sans récursion : une
/// jonction posée à sa place entre-temps n'est retirée que comme lien, et un dossier qui n'est pas vide refuse. Le marqueur
/// part en dernier, puis le dossier. Le retrait s'arrête au premier élément qui ne s'efface pas, et le nomme par son chemin
/// dans le dossier ; jamais un message d'exception, qui dirait le chemin complet en anglais.
/// </para>
/// </remarks>
/// <param name="disk">
/// Le disque qui lit les chemins réels et compte le contenu : le disque par défaut ; dans les essais, un disque qui change
/// quelque chose au moment où il lit.
/// </param>
public sealed class ConversionLeftovers(VaultStorage? disk = null) : IConversionLeftovers
{
    private const int ErrorFileNotFound = 2;
    private const int ErrorPathNotFound = 3;
    private const int ErrorAccessDenied = 5;
    private const int ErrorSharingViolation = 32;
    private const int ErrorLockViolation = 33;
    private const int ErrorNotSupported = 50;
    private const int ErrorIoDevice = 1117;
    private const int Win32Facility = 7;

    /// <summary>Le verrou d'un coffre ouvert, par son chemin dans le dossier, tel que le retrait le nomme.</summary>
    private static readonly string OpenVaultLock = VaultLayout.LockFile.Replace('/', Path.DirectorySeparatorChar);

    private readonly VaultStorage _disk = disk ?? DiskStorage.Instance;

    /// <summary>
    /// Pour les essais : ce qui arrive juste avant l'effacement de chaque élément, par son chemin complet ; une erreur qu'il
    /// lève compte comme celle de l'effacement.
    /// </summary>
    internal Action<string>? BeforeErasing { get; init; }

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
            var mark = MarkOf(leftover);
            var files = _disk.AllEntries(leftover.Folder)
                .Where(entry => !entry.IsDirectory && !string.Equals(entry.FullName, mark, StringComparison.OrdinalIgnoreCase))
                .ToList();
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
        return Inspect(leftover) switch
        {
            LeftoverState.Gone => new LeftoverPurge(LeftoverOutcome.Gone),
            LeftoverState.Changed => new LeftoverPurge(LeftoverOutcome.Changed),
            LeftoverState.Unreachable => new LeftoverPurge(LeftoverOutcome.Refused, leftover.Name, SystemMessage(ErrorPathNotFound)),
            _ => Remove(leftover, cancellation),
        };
    }

    /// <summary>
    /// Retire le dossier, ses vérifications de chemin faites : il le tient et le vérifie par son handle, tient son marqueur,
    /// s'assure qu'aucun coffre n'y est ouvert, puis efface ce qu'il contient, son marqueur, et lui.
    /// </summary>
    private LeftoverPurge Remove(ConversionLeftover leftover, CancellationToken cancellation)
    {
        if (!OperatingSystem.IsWindows())
        {
            // Chaque dossier est tenu par son handle pendant qu'on le vide, ce que seul Windows permet ici : ailleurs, rien ne s'efface.
            return new LeftoverPurge(LeftoverOutcome.Refused, leftover.Name, SystemMessage(ErrorNotSupported));
        }
        SafeFileHandle? folder = null;
        FileStream? mark = null;
        try
        {
            string real;
            List<FileSystemInfo> children;
            try
            {
                folder = HeldFolders.Open(leftover.Folder);
                // Par le handle : un dossier et non un lien, au chemin noté. Un lien posé depuis la vérification, sur lui ou sur un
                // de ses parents, mène ailleurs : rien n'est effacé.
                if (HeldFolders.FolderPath(folder) is not { } held || !HeldFolders.Same(held, HeldFolders.Resolved(leftover.Folder)))
                {
                    return new LeftoverPurge(LeftoverOutcome.Changed);
                }
                real = held;
                children = Children(leftover.Folder);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return Presences.Of(leftover.Folder) == Presence.Gone ? new LeftoverPurge(LeftoverOutcome.Gone) : Failure(leftover.Name, exception);
            }
            try
            {
                mark = HoldMark(MarkOf(leftover));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Tenu : une conversion y travaille encore, ou un autre programme l'a ouvert. Rien n'est effacé.
                return Failure(VaultConversion.MarkFile, exception);
            }
            if (VaultConversion.IsOpenElsewhere(leftover.Folder))
            {
                // Quelqu'un l'a ouvert comme un coffre : rien n'est effacé tant qu'il l'est.
                return new LeftoverPurge(LeftoverOutcome.Held, OpenVaultLock);
            }
            var contents = children.Where(child => !string.Equals(child.Name, VaultConversion.MarkFile, StringComparison.OrdinalIgnoreCase));
            if (EraseChildren(leftover.Folder, real, string.Empty, contents, cancellation) is { } unfinished)
            {
                return unfinished;
            }
            // Le marqueur part en dernier, relâché juste avant : jusque-là, aucune conversion ne pouvait le reprendre.
            mark?.Dispose();
            mark = null;
            if (Erase(MarkOf(leftover), VaultConversion.MarkFile, isFolder: false, cancellation) is { } markFailure)
            {
                return markFailure;
            }
            folder.Dispose();
            folder = null;
            return Erase(leftover.Folder, leftover.Name, isFolder: true, cancellation) ?? new LeftoverPurge(LeftoverOutcome.Done);
        }
        finally
        {
            mark?.Dispose();
            folder?.Dispose();
        }
    }

    /// <summary>
    /// Efface <paramref name="children"/>, ce que contient le dossier tenu <paramref name="folder"/> : les fichiers et les liens
    /// d'abord, puis les dossiers, chacun par sa propre descente. Rien si tout est effacé ; sinon le premier échec, ou l'arrêt
    /// demandé entre deux éléments.
    /// </summary>
    /// <param name="folder">Le dossier, par le chemin qui y mène tant qu'il est tenu.</param>
    /// <param name="real">Son chemin réel, lu par son handle : celui où chaque dossier qu'il contient doit être.</param>
    /// <param name="relative">Son chemin dans le dossier resté ; vide pour le dossier resté lui-même.</param>
    /// <param name="children">Ce qu'il contient, lu pendant qu'il est tenu.</param>
    /// <param name="cancellation">L'arrêt demandé.</param>
    [SupportedOSPlatform("windows")]
    private LeftoverPurge? EraseChildren(string folder, string real, string relative, IEnumerable<FileSystemInfo> children, CancellationToken cancellation)
    {
        foreach (var child in children.OrderBy(child => IsPlainFolder(child.Attributes) ? 1 : 0))
        {
            var path = Path.Combine(folder, child.Name);
            var item = Path.Join(relative, child.Name);
            var failure = child.Attributes.HasFlag(FileAttributes.Directory)
                ? EraseFolder(path, Path.Join(real, child.Name), item, cancellation)
                : Erase(path, item, isFolder: false, cancellation);
            if (failure is not null)
            {
                return failure;
            }
        }
        return null;
    }

    /// <summary>
    /// Efface un dossier du dossier resté : tenu par son handle et vérifié (un dossier, et non un lien, à l'endroit attendu),
    /// il est vidé ; un lien, ou un dossier qui n'est plus où il était, ne l'est pas. Puis, relâché, il s'efface sans récursion.
    /// Rien s'il est parti entre-temps.
    /// </summary>
    [SupportedOSPlatform("windows")]
    private LeftoverPurge? EraseFolder(string path, string expected, string item, CancellationToken cancellation)
    {
        SafeFileHandle? held = null;
        try
        {
            (string Real, List<FileSystemInfo> Children)? contents = null;
            try
            {
                held = HeldFolders.Open(path);
                if (HeldFolders.FolderPath(held) is { } real && HeldFolders.Same(real, expected))
                {
                    contents = (real, Children(path));
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return Win32Code(exception) is ErrorFileNotFound or ErrorPathNotFound ? null : Failure(item, exception);
            }
            if (contents is { } found && EraseChildren(path, found.Real, item, found.Children, cancellation) is { } failure)
            {
                return failure;
            }
        }
        finally
        {
            held?.Dispose();
        }
        return Erase(path, item, isFolder: true, cancellation);
    }

    /// <summary>Ce que contient un dossier, sans y descendre, cachés compris, avec ce que chaque élément est.</summary>
    private static List<FileSystemInfo> Children(string folder) =>
        [.. new DirectoryInfo(folder).EnumerateFileSystemInfos("*", new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false })];

    /// <summary>Un dossier qui n'est pas un point d'analyse : il passe après les fichiers et les liens.</summary>
    private static bool IsPlainFolder(FileAttributes attributes) =>
        attributes.HasFlag(FileAttributes.Directory) && !attributes.HasFlag(FileAttributes.ReparsePoint);

    /// <summary>
    /// Les vérifications du dossier, sans son marqueur : rien si elles passent ; sinon ce qu'il est devenu. Il est parti, ou le
    /// disque ne répond pas (le dossier, ou ce qu'il est, ne se lit pas) ; ou il a changé : un autre chemin que celui noté
    /// (écrit autrement, ou un lien sur le chemin), un lien plutôt qu'un dossier, ou un nom qui n'est pas celui d'un dossier
    /// temporaire de la destination notée, à côté d'elle.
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
    /// OneDrive) est un point d'analyse sans cible : il passe. Un point d'analyse qui ne se lit pas lève son erreur : le disque
    /// ne répond pas, et la note est gardée.
    /// </summary>
    private static bool IsPlainFolder(string folder)
    {
        var attributes = File.GetAttributes(folder);
        return attributes.HasFlag(FileAttributes.Directory)
            && (!attributes.HasFlag(FileAttributes.ReparsePoint) || new DirectoryInfo(folder).LinkTarget is null);
    }

    /// <summary>
    /// Efface un élément, l'arrêt demandé vérifié juste avant : un fichier, ou un dossier vide, sans jamais suivre un lien (un
    /// lien s'efface lui-même). Rien s'il est parti ; sinon l'échec, qui le nomme par son chemin dans le dossier.
    /// </summary>
    private LeftoverPurge? Erase(string path, string item, bool isFolder, CancellationToken cancellation)
    {
        if (cancellation.IsCancellationRequested)
        {
            return new LeftoverPurge(LeftoverOutcome.Stopped);
        }
        try
        {
            BeforeErasing?.Invoke(path);
            if (isFolder)
            {
                Directory.Delete(path, recursive: false);
            }
            else
            {
                File.Delete(path);
            }
            return null;
        }
        catch (DirectoryNotFoundException)
        {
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
