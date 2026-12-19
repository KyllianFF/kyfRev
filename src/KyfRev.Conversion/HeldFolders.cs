using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace KyfRev.Conversion;

/// <summary>
/// Un dossier tenu par son handle pendant qu'on le vide (rangée 61). Ouvert sans suivre un lien et sans partager l'effacement,
/// il ne peut plus être renommé, ni aucun de ses dossiers parents, tant qu'il est tenu : son chemin mène à lui, et ce qu'il
/// contient s'efface par ce chemin sans qu'un lien posé entre-temps puisse le détourner ailleurs. Ce qu'il est se lit par le
/// handle lui-même, jamais par son chemin : un dossier, et non un lien (jonction, lien symbolique), à l'endroit attendu.
/// </summary>
[SupportedOSPlatform("windows")]
internal static partial class HeldFolders
{
    /// <summary>FILE_LIST_DIRECTORY | FILE_READ_ATTRIBUTES : lister le dossier et lire ce qu'il est, rien d'autre.</summary>
    private const uint ListAndReadAttributes = 0x1 | 0x80;

    /// <summary>
    /// FILE_SHARE_READ | FILE_SHARE_WRITE, sans le partage de l'effacement : tant que le handle est ouvert, ni le dossier ni
    /// ses parents ne se renomment ni ne s'effacent.
    /// </summary>
    private const uint ShareReadWrite = 0x1 | 0x2;

    /// <summary>Tous les partages : la racine d'un volume, lue sans gêner personne.</summary>
    private const uint ShareAll = 0x1 | 0x2 | 0x4;

    private const uint OpenExisting = 3;

    /// <summary>FILE_FLAG_BACKUP_SEMANTICS : ouvrir un dossier.</summary>
    private const uint BackupSemantics = 0x02000000;

    /// <summary>FILE_FLAG_OPEN_REPARSE_POINT : un lien s'ouvre lui-même, sans mener à sa cible.</summary>
    private const uint OpenReparsePoint = 0x00200000;

    /// <summary>FileAttributeTagInfo, de FILE_INFO_BY_HANDLE_CLASS.</summary>
    private const int AttributeTagInfo = 9;

    /// <summary>
    /// Le bit des points d'analyse qui désignent un autre élément (IsReparseTagNameSurrogate) : jonction, lien symbolique,
    /// point de montage. Ceux d'un service de synchronisation (Proton Drive, OneDrive) ne l'ont pas : un tel dossier est un
    /// dossier.
    /// </summary>
    private const uint NameSurrogate = 0x20000000;

    /// <summary>FILE_NAME_NORMALIZED | VOLUME_NAME_DOS : le chemin complet, noms longs, liens résolus.</summary>
    private const uint NormalizedDosName = 0;

    private const int Win32Facility = 7;

    /// <summary>Ouvre et tient le dossier <paramref name="path"/>, sans suivre un lien.</summary>
    /// <exception cref="IOException">Le dossier ne s'ouvre pas : le code de Windows est dans l'erreur.</exception>
    public static SafeFileHandle Open(string path) => OpenWith(Extended(path), ListAndReadAttributes, ShareReadWrite, OpenReparsePoint);

    /// <summary>
    /// Le chemin complet du dossier tenu, tel que Windows le résout (noms longs, liens et lecteurs substitués résolus, sans
    /// préfixe <c>\\?\</c>) ; rien si ce n'est pas un dossier, ou si c'est un lien.
    /// </summary>
    /// <exception cref="IOException">Le handle ne se lit pas.</exception>
    public static string? FolderPath(SafeFileHandle folder)
    {
        if (!GetFileInformationByHandleEx(folder, AttributeTagInfo, out var info, (uint)Marshal.SizeOf<TagInfo>()))
        {
            throw LastError();
        }
        var attributes = (FileAttributes)info.Attributes;
        var isLink = attributes.HasFlag(FileAttributes.ReparsePoint) && (info.ReparseTag & NameSurrogate) != 0;
        return attributes.HasFlag(FileAttributes.Directory) && !isLink ? FinalPath(folder) : null;
    }

    /// <summary>
    /// Le chemin <paramref name="path"/>, complet, tel que <see cref="FolderPath"/> le rendrait s'il ne passait par aucun lien :
    /// sa racine (un lecteur, même substitué ou réseau) résolue, ses autres composants tels quels. Un lien posé sur le chemin le
    /// fait donc différer.
    /// </summary>
    /// <exception cref="IOException">La racine du chemin ne se lit pas.</exception>
    public static string Resolved(string path)
    {
        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full)!;
        using var volume = OpenWith(Extended(root), 0, ShareAll, 0);
        return Path.Join(FinalPath(volume), full.AsSpan(root.Length).TrimStart(Path.DirectorySeparatorChar));
    }

    /// <summary>Vrai si les deux chemins sont le même, sans tenir compte de la casse ni d'un séparateur final.</summary>
    public static bool Same(string first, string second) =>
        string.Equals(Path.TrimEndingDirectorySeparator(first), Path.TrimEndingDirectorySeparator(second), StringComparison.OrdinalIgnoreCase);

    private static SafeFileHandle OpenWith(string path, uint access, uint share, uint flags)
    {
        var handle = CreateFile(path, access, share, 0, OpenExisting, BackupSemantics | flags, 0);
        if (handle.IsInvalid)
        {
            var error = LastError();
            handle.Dispose();
            throw error;
        }
        return handle;
    }

    /// <summary>Le chemin final du handle, sans le préfixe <c>\\?\</c>.</summary>
    private static string FinalPath(SafeFileHandle handle) =>
        Plain(Filled((buffer, size) => GetFinalPathNameByHandle(handle, ref MemoryMarshal.GetArrayDataReference(buffer), size, NormalizedDosName)));

    /// <summary>
    /// Le chemin complet <paramref name="path"/> avec le préfixe <c>\\?\</c> (<c>\\?\UNC\</c> pour un partage réseau) : un
    /// chemin long passe, tel quel, sans que Windows le récrive.
    /// </summary>
    private static string Extended(string path) =>
        path.StartsWith(@"\\?\", StringComparison.Ordinal) ? path
        : path.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + path[2..]
        : @"\\?\" + path;

    /// <summary>Le chemin sans le préfixe <c>\\?\</c> : <c>\\?\UNC\</c> redevient <c>\\</c>.</summary>
    private static string Plain(string path) =>
        path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase) ? @"\\" + path[8..]
        : path.StartsWith(@"\\?\", StringComparison.Ordinal) ? path[4..]
        : path;

    /// <summary>
    /// Le texte qu'une fonction de Windows écrit dans un tampon : elle rend sa longueur ; ou la taille qu'il lui faut, plus
    /// grande que le tampon ; ou zéro sur une erreur.
    /// </summary>
    private static string Filled(Func<char[], uint, uint> fill)
    {
        var buffer = new char[260];
        while (true)
        {
            var length = fill(buffer, (uint)buffer.Length);
            if (length == 0)
            {
                throw LastError();
            }
            if (length < buffer.Length)
            {
                return new string(buffer, 0, (int)length);
            }
            buffer = new char[length];
        }
    }

    /// <summary>L'erreur de Windows du dernier appel, avec son code : ce que le retrait sait nommer.</summary>
    private static IOException LastError()
    {
        var error = Marshal.GetLastPInvokeError();
        return new IOException(Marshal.GetPInvokeErrorMessage(error), unchecked((int)0x80000000) | (Win32Facility << 16) | error);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TagInfo
    {
        public uint Attributes;
        public uint ReparseTag;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetFileInformationByHandleEx(SafeFileHandle handle, int infoClass, out TagInfo info, uint size);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint GetFinalPathNameByHandle(SafeFileHandle handle, ref char buffer, uint size, uint flags);
}
