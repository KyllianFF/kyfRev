using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace KyfRev.Conversion;

/// <summary>
/// L'effacement de ce que contient un dossier, sans jamais suivre un lien : celui du dossier temporaire qu'une conversion
/// coupée a laissé, à la demande de la personne (<see cref="ConversionLeftovers"/>, rangée 61), et celui du dossier temporaire
/// d'une conversion refusée ou arrêtée, par elle-même (<see cref="VaultConversion"/>). Le dossier à vider est déjà tenu par son
/// handle (<see cref="HeldFolders"/>) et vérifié par lui : un dossier, et non un lien.
/// </summary>
/// <remarks>
/// <para>
/// La descente va dossier par dossier sans jamais rebâtir un chemin : chaque dossier se liste par son handle, et chaque élément
/// s'ouvre par son nom relativement à ce handle, sans suivre un lien, puis s'efface par le sien. Un chemin rebâti pourrait mener
/// ailleurs : Windows retire d'un chemin le point final d'un nom (« d. » y devient « d », peut-être une jonction voisine), et un
/// dossier tenu, une fois vide, peut devenir sur place un point de montage. Les fichiers et les liens partent d'abord (une
/// jonction, même cassée, est retirée comme lien, jamais sa cible), puis les dossiers, chacun tenu pendant qu'on le vide. Chaque
/// dossier, relâché, s'efface sans récursion, rouvert par le handle de son parent : un lien posé à sa place entre-temps n'est
/// retiré que comme lien, et un dossier qui n'est pas vide refuse.
/// </para>
/// <para>
/// Elle ne descend pas au-delà de <see cref="MaximumDepth"/> dossiers les uns dans les autres : chaque niveau prend sa part de la
/// pile, et un arbre de quelques milliers de niveaux la ferait déborder, ce qui arrête kyfRev net.
/// </para>
/// </remarks>
/// <param name="beforeErasing">
/// Pour les essais : ce qui arrive juste avant l'effacement de chaque élément, par son chemin complet ; une erreur qu'il lève
/// compte comme celle de l'effacement.
/// </param>
/// <param name="keepGoing">
/// Vrai : un élément qui ne s'efface pas n'arrête pas la descente, qui efface tout le reste et rend ce premier échec. Faux :
/// elle s'arrête là.
/// </param>
/// <param name="cancellation">L'arrêt demandé, vérifié avant chaque élément.</param>
internal sealed class HeldErasure(Action<string>? beforeErasing, bool keepGoing = false, CancellationToken cancellation = default)
{
    private const int ErrorFileNotFound = 2;
    private const int ErrorPathNotFound = 3;
    private const int ErrorAccessDenied = 5;
    private const int ErrorNameTooLong = 206;
    private const int ErrorIoDevice = 1117;
    private const int Win32Facility = 7;

    /// <summary>
    /// Le nombre de dossiers les uns dans les autres que la descente vide au plus : bien plus qu'un coffre n'en a, bien moins que
    /// la pile n'en supporte.
    /// </summary>
    private const int MaximumDepth = 512;

    /// <summary>
    /// Efface <paramref name="children"/>, ce que contient le dossier à vider, tenu par <paramref name="folder"/>. Rien si tout
    /// est effacé ; sinon le premier échec, ou l'arrêt demandé entre deux éléments.
    /// </summary>
    /// <param name="folder">Le dossier, tenu : chaque élément s'ouvre par son nom, relativement à ce handle.</param>
    /// <param name="path">Son chemin, que seul l'essai reçoit : rien ne s'ouvre ni ne s'efface par lui.</param>
    /// <param name="children">Ce qu'il contient, lu par son handle.</param>
    [SupportedOSPlatform("windows")]
    public ErasureFailure? EraseChildren(SafeFileHandle folder, string path, IEnumerable<HeldFolders.HeldEntry> children) =>
        EraseChildren(folder, path, string.Empty, children, 1);

    /// <summary>
    /// Efface l'élément <paramref name="name"/> du dossier tenu <paramref name="parent"/> : ouvert par ce handle sans suivre un
    /// lien, il s'efface par le sien, fichier, lien tel quel (jamais sa cible) ou dossier vide. Rien s'il est parti.
    /// </summary>
    /// <param name="parent">Le dossier tenu.</param>
    /// <param name="name">Le nom de l'élément, tel que la liste du dossier le donne.</param>
    /// <param name="parentPath">Le chemin du dossier, que seul l'essai reçoit.</param>
    /// <param name="parentRelative">Son chemin dans le dossier à vider, pour nommer l'élément ; vide pour ce dossier lui-même.</param>
    [SupportedOSPlatform("windows")]
    public ErasureFailure? EraseIn(SafeFileHandle parent, string name, string parentPath, string parentRelative = "") =>
        Erase(Path.Combine(parentPath, name), Path.Join(parentRelative, name), () =>
        {
            using var item = HeldFolders.OpenIn(parent, name, toList: false);
            HeldFolders.Erase(item);
        });

    /// <summary>
    /// Efface le dossier vidé lui-même, par le handle <paramref name="folder"/> qui le tient depuis sa vérification.
    /// </summary>
    /// <param name="folder">Le dossier, tenu avec le droit de l'effacer.</param>
    /// <param name="path">Son chemin, que seul l'essai reçoit.</param>
    /// <param name="name">Son nom, pour le nommer.</param>
    [SupportedOSPlatform("windows")]
    public ErasureFailure? EraseHeld(SafeFileHandle folder, string path, string name) => Erase(path, name, () => HeldFolders.Erase(folder));

    /// <summary>Le code d'erreur de Windows que porte l'exception, s'il en porte un.</summary>
    public static int? Win32Code(Exception exception) =>
        ((exception.HResult >> 16) & 0x1FFF) == Win32Facility ? exception.HResult & 0xFFFF : null;

    /// <summary>
    /// Pourquoi, dans la langue de Windows : le message de son code d'erreur, jamais celui de l'exception, en anglais et avec le
    /// chemin complet.
    /// </summary>
    public static string Reason(Exception exception) =>
        SystemMessage(Win32Code(exception) ?? (exception is UnauthorizedAccessException ? ErrorAccessDenied : ErrorIoDevice));

    /// <summary>Le message de Windows pour ce code, dans sa langue, sans espace ni point final : il se met entre parenthèses.</summary>
    public static string SystemMessage(int code) => Marshal.GetPInvokeErrorMessage(code).TrimEnd().TrimEnd('.');

    /// <summary>
    /// <see cref="EraseChildren(SafeFileHandle, string, IEnumerable{HeldFolders.HeldEntry})"/> à toute profondeur : les fichiers
    /// et les liens d'abord, puis les dossiers, chacun par sa propre descente.
    /// </summary>
    /// <param name="folder">Le dossier, tenu.</param>
    /// <param name="path">Son chemin, que seul l'essai reçoit.</param>
    /// <param name="relative">Son chemin dans le dossier à vider ; vide pour ce dossier lui-même.</param>
    /// <param name="children">Ce qu'il contient, lu par son handle.</param>
    /// <param name="depth">Leur profondeur : un pour ce que contient le dossier à vider lui-même.</param>
    [SupportedOSPlatform("windows")]
    private ErasureFailure? EraseChildren(SafeFileHandle folder, string path, string relative, IEnumerable<HeldFolders.HeldEntry> children, int depth)
    {
        ErasureFailure? first = null;
        foreach (var child in children.OrderBy(child => IsPlainFolder(child.Attributes) ? 1 : 0))
        {
            var failure = child.Attributes.HasFlag(FileAttributes.Directory)
                ? EraseFolder(folder, child.Name, path, relative, depth)
                : EraseIn(folder, child.Name, path, relative);
            first ??= failure;
            if (first is not null && !keepGoing)
            {
                return first;
            }
        }
        return first;
    }

    /// <summary>
    /// Efface le dossier <paramref name="name"/> du dossier tenu <paramref name="parent"/> : ouvert par ce handle, sans suivre
    /// un lien, et tenu, il est vidé si c'est un dossier ; un lien ne l'est pas. Puis, relâché, il s'efface sans récursion, de
    /// nouveau ouvert par le handle du parent : un lien posé à sa place entre-temps n'est retiré que comme lien, et un dossier
    /// qui n'est pas vide refuse. Rien s'il est parti entre-temps. Au-delà de <see cref="MaximumDepth"/>, un dossier n'est pas
    /// vidé : c'est un échec, qui nomme le premier dossier de la branche, son chemin entier n'étant pas lisible.
    /// </summary>
    [SupportedOSPlatform("windows")]
    private ErasureFailure? EraseFolder(SafeFileHandle parent, string name, string parentPath, string parentRelative, int depth)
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
                        return new ErasureFailure(parentRelative.Split(Path.DirectorySeparatorChar, 2)[0], HeldFolders.Failure(ErrorNameTooLong));
                    }
                    contents = HeldFolders.List(held);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return IsGone(exception) ? null : new ErasureFailure(Path.Join(parentRelative, name), exception);
            }
            if (contents is not null && EraseChildren(held, Path.Combine(parentPath, name), Path.Join(parentRelative, name), contents, depth + 1) is { } failure)
            {
                return failure;
            }
        }
        finally
        {
            held?.Dispose();
        }
        return EraseIn(parent, name, parentPath, parentRelative);
    }

    /// <summary>
    /// Efface un élément par <paramref name="erase"/>, l'arrêt demandé vérifié juste avant. Rien s'il est parti ; sinon
    /// l'échec, qui le nomme par son chemin dans le dossier à vider.
    /// </summary>
    /// <param name="path">Son chemin, que seul l'essai reçoit.</param>
    /// <param name="item">Son chemin dans le dossier à vider, qui le nomme.</param>
    /// <param name="erase">L'effacement, par son handle.</param>
    private ErasureFailure? Erase(string path, string item, Action erase)
    {
        if (cancellation.IsCancellationRequested)
        {
            return new ErasureFailure(item, new OperationCanceledException(cancellation));
        }
        try
        {
            beforeErasing?.Invoke(path);
            erase();
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return IsGone(exception) ? null : new ErasureFailure(item, exception);
        }
    }

    /// <summary>L'élément est déjà parti : un autre programme l'a retiré.</summary>
    private static bool IsGone(Exception exception) => Win32Code(exception) is ErrorFileNotFound or ErrorPathNotFound;

    /// <summary>Un dossier qui n'est pas un point d'analyse : il passe après les fichiers et les liens.</summary>
    private static bool IsPlainFolder(FileAttributes attributes) =>
        attributes.HasFlag(FileAttributes.Directory) && !attributes.HasFlag(FileAttributes.ReparsePoint);
}

/// <summary>Le premier élément qu'un effacement n'a pas pu retirer.</summary>
/// <param name="Item">L'élément, par son chemin dans le dossier à vider.</param>
/// <param name="Error">
/// L'erreur de son effacement ; une <see cref="OperationCanceledException"/> pour l'arrêt demandé, avant lui.
/// </param>
internal sealed record ErasureFailure(string Item, Exception Error);
