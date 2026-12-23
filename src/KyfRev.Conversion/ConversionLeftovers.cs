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
/// mène ailleurs), un dossier et non un lien, celui que la conversion a créé (son identifiant, s'il est noté), le nom d'un
/// dossier temporaire de la destination notée (à côté d'elle), aucune conversion qui y travaille (son marqueur, s'il est là,
/// n'est tenu par personne), et aucun coffre ouvert dedans.
/// </summary>
/// <remarks>
/// <para>
/// Le retrait ouvre le dossier et le tient par son handle, sans suivre un lien et sans partager l'effacement : il vérifie par
/// ce handle que c'est le dossier créé par la conversion, un dossier et non un lien, à l'endroit noté ; tant qu'il le tient,
/// ni lui ni ses parents ne se renomment. Il tient ensuite le marqueur pendant tout le reste.
/// </para>
/// <para>
/// Il descend alors dossier par dossier sans jamais rebâtir un chemin : chaque dossier se liste par son handle, et chaque
/// élément s'ouvre par son nom relativement à ce handle, sans suivre un lien, puis s'efface par le sien. Un chemin rebâti
/// pourrait mener ailleurs : Windows retire d'un chemin le point final d'un nom (« d. » y devient « d », peut-être une
/// jonction voisine), et un dossier tenu, une fois vide, peut devenir sur place un point de montage. Les fichiers et les liens
/// partent d'abord (une jonction, même cassée, est retirée comme lien, jamais sa cible), puis les dossiers, chacun tenu
/// pendant qu'on le vide. Chaque dossier, relâché, s'efface sans récursion, rouvert par le handle de son parent : un lien
/// posé à sa place entre-temps n'est retiré que comme lien, et un dossier qui n'est pas vide refuse. Le marqueur part en
/// dernier, puis le dossier, par le handle qui le tient depuis sa vérification. Le retrait s'arrête au premier élément qui ne
/// s'efface pas, et le nomme par son chemin dans le dossier ; jamais un message d'exception, qui dirait le chemin complet en
/// anglais.
/// </para>
/// <para>
/// Il ne descend pas au-delà de <see cref="MaximumDepth"/> dossiers les uns dans les autres : chaque niveau prend sa part de la
/// pile, et un arbre de quelques milliers de niveaux la ferait déborder, ce qui arrête kyfRev net.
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
    private const int ErrorNameTooLong = 206;
    private const int ErrorIoDevice = 1117;
    private const int Win32Facility = 7;

    /// <summary>
    /// Le nombre de dossiers les uns dans les autres que le retrait vide au plus : bien plus qu'un coffre n'en a, bien moins que
    /// la pile n'en supporte.
    /// </summary>
    private const int MaximumDepth = 512;

    /// <summary>Le verrou d'un coffre ouvert, par son chemin dans le dossier, tel que le retrait le nomme.</summary>
    private static readonly string OpenVaultLock = VaultLayout.LockFile.Replace('/', Path.DirectorySeparatorChar);

    private readonly VaultStorage _disk = disk ?? DiskStorage.Instance;

    /// <summary>
    /// Pour les essais : ce qui arrive juste avant l'effacement de chaque élément, par son chemin complet ; une erreur qu'il
    /// lève compte comme celle de l'effacement.
    /// </summary>
    internal Action<string>? BeforeErasing { get; init; }

    /// <summary>
    /// Pour les essais : ce qui arrive juste avant chaque lecture de l'identifiant du dossier noté ; une erreur qu'il lève compte
    /// comme celle de la lecture.
    /// </summary>
    internal Action? BeforeIdentifying { get; init; }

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
            // Chaque dossier est tenu par son handle pendant qu'on le vide, ce que seul Windows permet ici : ailleurs, rien ne s'efface.
            _ when !OperatingSystem.IsWindows() => new LeftoverPurge(LeftoverOutcome.Refused, leftover.Name, SystemMessage(ErrorNotSupported)),
            _ => Remove(leftover, cancellation),
        };
    }

    /// <summary>
    /// Retire le dossier, ses vérifications de chemin faites : il le tient et le vérifie par son handle, tient son marqueur,
    /// s'assure qu'aucun coffre n'y est ouvert, puis efface ce qu'il contient, son marqueur, et lui, tout par ce handle.
    /// </summary>
    [SupportedOSPlatform("windows")]
    private LeftoverPurge Remove(ConversionLeftover leftover, CancellationToken cancellation)
    {
        SafeFileHandle? folder = null;
        FileStream? mark = null;
        try
        {
            List<HeldFolders.HeldEntry> children;
            try
            {
                folder = HeldFolders.Open(leftover.Folder);
                // D'abord que c'est bien le dossier créé par la conversion : un autre a pu prendre son nom depuis la vérification.
                // Tenu, il ne peut plus être remplacé.
                if (!IsTheOneCreated(leftover, folder))
                {
                    return new LeftoverPurge(LeftoverOutcome.Changed);
                }
                // Par le handle : un dossier et non un lien, au chemin noté. Un lien posé depuis la vérification, sur lui ou sur un
                // de ses parents, mène ailleurs : rien n'est effacé.
                if (HeldFolders.FolderPath(folder) is not { } held || !HeldFolders.Same(held, HeldFolders.Resolved(leftover.Folder)))
                {
                    return new LeftoverPurge(LeftoverOutcome.Changed);
                }
                children = HeldFolders.List(folder);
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
            if (EraseChildren(folder, leftover.Folder, string.Empty, contents, 1, cancellation) is { } unfinished)
            {
                return unfinished;
            }
            // Le marqueur part en dernier, relâché juste avant : jusque-là, aucune conversion ne pouvait le reprendre.
            mark?.Dispose();
            mark = null;
            if (EraseIn(folder, VaultConversion.MarkFile, leftover.Folder, string.Empty, cancellation) is { } markFailure)
            {
                return markFailure;
            }
            // Le dossier enfin, par le handle qui le tient depuis sa vérification.
            var root = folder;
            return Erase(leftover.Folder, leftover.Name, () => HeldFolders.Erase(root), cancellation) ?? new LeftoverPurge(LeftoverOutcome.Done);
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
    /// <param name="folder">Le dossier, tenu : chaque élément s'ouvre par son nom, relativement à ce handle.</param>
    /// <param name="path">Son chemin, que seul <see cref="BeforeErasing"/> reçoit : rien ne s'ouvre ni ne s'efface par lui.</param>
    /// <param name="relative">Son chemin dans le dossier resté ; vide pour le dossier resté lui-même.</param>
    /// <param name="children">Ce qu'il contient, lu par son handle.</param>
    /// <param name="depth">Leur profondeur : un pour ce que contient le dossier resté lui-même.</param>
    /// <param name="cancellation">L'arrêt demandé.</param>
    [SupportedOSPlatform("windows")]
    private LeftoverPurge? EraseChildren(SafeFileHandle folder, string path, string relative, IEnumerable<HeldFolders.HeldEntry> children, int depth, CancellationToken cancellation)
    {
        foreach (var child in children.OrderBy(child => IsPlainFolder(child.Attributes) ? 1 : 0))
        {
            var failure = child.Attributes.HasFlag(FileAttributes.Directory)
                ? EraseFolder(folder, child.Name, path, relative, depth, cancellation)
                : EraseIn(folder, child.Name, path, relative, cancellation);
            if (failure is not null)
            {
                return failure;
            }
        }
        return null;
    }

    /// <summary>
    /// Efface le dossier <paramref name="name"/> du dossier tenu <paramref name="parent"/> : ouvert par ce handle, sans suivre
    /// un lien, et tenu, il est vidé si c'est un dossier ; un lien ne l'est pas. Puis, relâché, il s'efface sans récursion, de
    /// nouveau ouvert par le handle du parent : un lien posé à sa place entre-temps n'est retiré que comme lien, et un dossier
    /// qui n'est pas vide refuse. Rien s'il est parti entre-temps. Au-delà de <see cref="MaximumDepth"/>, un dossier n'est pas
    /// vidé : le retrait s'arrête là, et nomme le premier dossier de la branche, son chemin entier n'étant pas lisible.
    /// </summary>
    [SupportedOSPlatform("windows")]
    private LeftoverPurge? EraseFolder(SafeFileHandle parent, string name, string parentPath, string parentRelative, int depth, CancellationToken cancellation)
    {
        SafeFileHandle? held = null;
        try
        {
            List<HeldFolders.HeldEntry>? contents = null;
            try
            {
                held = HeldFolders.OpenIn(parent, name, toList: true);
                if (HeldFolders.IsFolder(held))
                {
                    if (depth > MaximumDepth)
                    {
                        return new LeftoverPurge(LeftoverOutcome.Refused, parentRelative.Split(Path.DirectorySeparatorChar, 2)[0], SystemMessage(ErrorNameTooLong));
                    }
                    contents = HeldFolders.List(held);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return Win32Code(exception) is ErrorFileNotFound or ErrorPathNotFound ? null : Failure(Path.Join(parentRelative, name), exception);
            }
            if (contents is not null && EraseChildren(held, Path.Combine(parentPath, name), Path.Join(parentRelative, name), contents, depth + 1, cancellation) is { } failure)
            {
                return failure;
            }
        }
        finally
        {
            held?.Dispose();
        }
        return EraseIn(parent, name, parentPath, parentRelative, cancellation);
    }

    /// <summary>
    /// Efface l'élément <paramref name="name"/> du dossier tenu <paramref name="parent"/> : ouvert par ce handle sans suivre un
    /// lien, il s'efface par le sien, fichier, lien tel quel (jamais sa cible) ou dossier vide.
    /// </summary>
    [SupportedOSPlatform("windows")]
    private LeftoverPurge? EraseIn(SafeFileHandle parent, string name, string parentPath, string parentRelative, CancellationToken cancellation) =>
        Erase(Path.Combine(parentPath, name), Path.Join(parentRelative, name), () =>
        {
            using var item = HeldFolders.OpenIn(parent, name, toList: false);
            HeldFolders.Erase(item);
        }, cancellation);

    /// <summary>Un dossier qui n'est pas un point d'analyse : il passe après les fichiers et les liens.</summary>
    private static bool IsPlainFolder(FileAttributes attributes) =>
        attributes.HasFlag(FileAttributes.Directory) && !attributes.HasFlag(FileAttributes.ReparsePoint);

    /// <summary>
    /// Les vérifications du dossier, sans son marqueur : rien si elles passent ; sinon ce qu'il est devenu. Il est parti, ou le
    /// disque ne répond pas (le dossier, ou ce qu'il est, ne se lit pas) ; ou il a changé : un autre chemin que celui noté
    /// (écrit autrement, ou un lien sur le chemin), un lien plutôt qu'un dossier, un autre dossier que celui créé par la
    /// conversion, ou un nom qui n'est pas celui d'un dossier temporaire de la destination notée, à côté d'elle.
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
            if (!IsPlainFolder(folder) || !IsTheOneCreated(leftover))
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
    /// Vrai si le dossier au chemin noté est celui que la conversion a créé, reconnu à son identifiant ; vrai aussi si la note
    /// n'en a pas. Un identifiant noté qui ne se lit plus lève son erreur : rien n'est sûr, rien n'est effacé, et la note est
    /// gardée.
    /// </summary>
    private bool IsTheOneCreated(ConversionLeftover leftover)
    {
        // Ailleurs que sous Windows, aucun identifiant ne se lit, et rien ne s'efface (Purge).
        if (leftover.Identity is null || !OperatingSystem.IsWindows())
        {
            return true;
        }
        using var folder = HeldFolders.Look(leftover.Folder);
        return IsTheOneCreated(leftover, folder);
    }

    /// <summary><see cref="IsTheOneCreated(ConversionLeftover)"/>, lu par le handle <paramref name="folder"/>.</summary>
    [SupportedOSPlatform("windows")]
    private bool IsTheOneCreated(ConversionLeftover leftover, SafeFileHandle folder)
    {
        if (leftover.Identity is not { } created)
        {
            return true;
        }
        BeforeIdentifying?.Invoke();
        return HeldFolders.Identity(folder) == created;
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
    /// Efface un élément par <paramref name="erase"/>, l'arrêt demandé vérifié juste avant. Rien s'il est parti ; sinon
    /// l'échec, qui le nomme par son chemin dans le dossier.
    /// </summary>
    /// <param name="path">Son chemin, que seul <see cref="BeforeErasing"/> reçoit.</param>
    /// <param name="item">Son chemin dans le dossier resté, qui le nomme.</param>
    /// <param name="erase">L'effacement, par son handle.</param>
    /// <param name="cancellation">L'arrêt demandé.</param>
    private LeftoverPurge? Erase(string path, string item, Action erase, CancellationToken cancellation)
    {
        if (cancellation.IsCancellationRequested)
        {
            return new LeftoverPurge(LeftoverOutcome.Stopped);
        }
        try
        {
            BeforeErasing?.Invoke(path);
            erase();
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Win32Code(exception) is ErrorFileNotFound or ErrorPathNotFound ? null : Failure(item, exception);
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
