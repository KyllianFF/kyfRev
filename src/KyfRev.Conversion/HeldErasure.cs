using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace KyfRev.Conversion;

/// <summary>
/// L'effacement d'un dossier qui ne suit jamais un lien : celui du dossier temporaire qu'une conversion coupée a laissé, à la
/// demande de la personne (<see cref="ConversionLeftovers"/>, rangée 61), et celui du dossier temporaire d'une conversion
/// refusée ou arrêtée, par elle-même (<see cref="VaultConversion"/>). Le dossier à vider est déjà tenu par son handle
/// (<see cref="HeldFolders"/>) et vérifié par lui : un dossier, et non un lien.
/// </summary>
/// <remarks>
/// La descente va dossier par dossier, chacun tenu et vérifié de même pendant qu'on efface ce qu'il contient : tant qu'il est
/// tenu, ni lui ni ses parents ne se renomment, et son chemin mène à lui. Les fichiers et les liens d'abord, chacun par un
/// effacement qui ne suit jamais un lien (une jonction, même cassée, est retirée comme lien, jamais sa cible), puis ses
/// dossiers, par la même descente. Chaque dossier, relâché, s'efface sans récursion : une jonction posée à sa place entre-temps
/// n'est retirée que comme lien, et un dossier qui n'est pas vide refuse. La descente s'arrête au premier élément qui ne
/// s'efface pas, ou à l'arrêt demandé, vérifié avant chaque élément.
/// </remarks>
/// <param name="beforeErasing">
/// Pour les essais : ce qui arrive juste avant l'effacement de chaque élément, par son chemin complet ; une erreur qu'il lève
/// compte comme celle de l'effacement.
/// </param>
/// <param name="cancellation">L'arrêt demandé.</param>
internal sealed class HeldErasure(Action<string>? beforeErasing, CancellationToken cancellation = default)
{
    private const int ErrorFileNotFound = 2;
    private const int ErrorPathNotFound = 3;
    private const int Win32Facility = 7;

    /// <summary>
    /// Efface <paramref name="children"/>, ce que contient le dossier tenu <paramref name="folder"/> : les fichiers et les liens
    /// d'abord, puis les dossiers, chacun par sa propre descente. Rien si tout est effacé ; sinon le premier échec, ou l'arrêt
    /// demandé entre deux éléments.
    /// </summary>
    /// <param name="folder">Le dossier, par le chemin qui y mène tant qu'il est tenu.</param>
    /// <param name="real">Son chemin réel, lu par son handle : celui où chaque dossier qu'il contient doit être.</param>
    /// <param name="relative">Son chemin dans le dossier à retirer ; vide pour ce dossier lui-même.</param>
    /// <param name="children">Ce qu'il contient, lu pendant qu'il est tenu (<see cref="Children"/>).</param>
    [SupportedOSPlatform("windows")]
    public ErasureFailure? EraseChildren(string folder, string real, string relative, IEnumerable<FileSystemInfo> children)
    {
        foreach (var child in children.OrderBy(child => IsPlainFolder(child.Attributes) ? 1 : 0))
        {
            var path = Path.Combine(folder, child.Name);
            var item = Path.Join(relative, child.Name);
            var failure = child.Attributes.HasFlag(FileAttributes.Directory)
                ? EraseFolder(path, Path.Join(real, child.Name), item)
                : Erase(path, item, isFolder: false);
            if (failure is not null)
            {
                return failure;
            }
        }
        return null;
    }

    /// <summary>
    /// Efface un élément, l'arrêt demandé vérifié juste avant : un fichier, ou un dossier vide, sans jamais suivre un lien (un
    /// lien s'efface lui-même). Rien s'il est parti ; sinon l'échec, qui le nomme par son chemin dans le dossier à retirer.
    /// </summary>
    /// <param name="path">Son chemin complet.</param>
    /// <param name="item">Son chemin dans le dossier à retirer, pour le nommer.</param>
    /// <param name="isFolder">Un dossier, qui ne s'efface que vide, plutôt qu'un fichier.</param>
    public ErasureFailure? Erase(string path, string item, bool isFolder)
    {
        if (cancellation.IsCancellationRequested)
        {
            return new ErasureFailure(item, new OperationCanceledException(cancellation));
        }
        try
        {
            beforeErasing?.Invoke(path);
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
            return new ErasureFailure(item, exception);
        }
    }

    /// <summary>
    /// Efface un dossier de ce qu'on retire : tenu par son handle et vérifié (un dossier, et non un lien, à l'endroit attendu),
    /// il est vidé ; un lien, ou un dossier qui n'est plus où il était, ne l'est pas. Puis, relâché, il s'efface sans récursion.
    /// Rien s'il est parti entre-temps.
    /// </summary>
    [SupportedOSPlatform("windows")]
    private ErasureFailure? EraseFolder(string path, string expected, string item)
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
                return Win32Code(exception) is ErrorFileNotFound or ErrorPathNotFound ? null : new ErasureFailure(item, exception);
            }
            if (contents is { } found && EraseChildren(path, found.Real, item, found.Children) is { } failure)
            {
                return failure;
            }
        }
        finally
        {
            held?.Dispose();
        }
        return Erase(path, item, isFolder: true);
    }

    /// <summary>Ce que contient un dossier, sans y descendre, cachés compris, avec ce que chaque élément est.</summary>
    public static List<FileSystemInfo> Children(string folder) =>
        [.. new DirectoryInfo(folder).EnumerateFileSystemInfos("*", new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false })];

    /// <summary>Le code d'erreur de Windows que porte l'exception, s'il en porte un.</summary>
    public static int? Win32Code(Exception exception) =>
        ((exception.HResult >> 16) & 0x1FFF) == Win32Facility ? exception.HResult & 0xFFFF : null;

    /// <summary>Un dossier qui n'est pas un point d'analyse : il passe après les fichiers et les liens.</summary>
    private static bool IsPlainFolder(FileAttributes attributes) =>
        attributes.HasFlag(FileAttributes.Directory) && !attributes.HasFlag(FileAttributes.ReparsePoint);
}

/// <summary>Ce qui a arrêté un effacement.</summary>
/// <param name="Item">L'élément, par son chemin dans le dossier à retirer.</param>
/// <param name="Error">
/// L'erreur de son effacement ; une <see cref="OperationCanceledException"/> pour l'arrêt demandé, avant lui.
/// </param>
internal sealed record ErasureFailure(string Item, Exception Error);
