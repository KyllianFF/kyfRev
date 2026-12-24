using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using KyfRev.Application.Model;
using Microsoft.Win32.SafeHandles;

namespace KyfRev.Conversion;

/// <summary>
/// Un dossier tenu par son handle pendant qu'on le vide (rangée 61), et tout ce qu'on y fait par ce handle, jamais par un
/// chemin. Ouvert sans suivre un lien et sans partager l'effacement, il ne peut plus être renommé, ni aucun de ses dossiers
/// parents, tant qu'il est tenu. Ce qu'il est se lit par le handle : un dossier, et non un lien (jonction, lien symbolique,
/// point de montage). Ce qu'il contient se liste par le handle, et chaque élément s'ouvre par son nom relativement à ce
/// handle, sans suivre un lien, puis s'efface par son propre handle.
/// </summary>
/// <remarks>
/// Un chemin rebâti à partir d'un nom ne mène pas toujours à cet élément : Windows retire d'un chemin ordinaire le point ou
/// l'espace final d'un nom, et un dossier vidé peut devenir, sur place, un point de montage même tenu. Le handle, lui, reste
/// sur l'élément ouvert : c'est la correction de Rust pour CVE-2022-21658.
/// </remarks>
[SupportedOSPlatform("windows")]
internal static partial class HeldFolders
{
    /// <summary>FILE_LIST_DIRECTORY : lister le dossier.</summary>
    private const uint ListDirectory = 0x1;

    /// <summary>FILE_READ_ATTRIBUTES : lire ce qu'est l'élément.</summary>
    private const uint ReadAttributes = 0x80;

    /// <summary>DELETE : l'effacer par ce handle.</summary>
    private const uint DeleteRight = 0x10000;

    /// <summary>SYNCHRONIZE : un handle dont chaque appel attend sa fin.</summary>
    private const uint Synchronize = 0x100000;

    /// <summary>
    /// FILE_SHARE_READ | FILE_SHARE_WRITE, sans le partage de l'effacement : tant que le handle est ouvert, ni le dossier ni
    /// ses parents ne se renomment ni ne s'effacent.
    /// </summary>
    private const uint ShareReadWrite = 0x1 | 0x2;

    /// <summary>Tous les partages : la racine d'un volume, lue sans gêner personne, ou un élément qu'on va effacer.</summary>
    private const uint ShareAll = 0x1 | 0x2 | 0x4;

    /// <summary>FILE_SHARE_DELETE seul : personne d'autre ne lit ni n'écrit le fichier tenu.</summary>
    private const uint ShareDelete = 0x4;

    /// <summary>GENERIC_READ | GENERIC_WRITE | DELETE | SYNCHRONIZE : un fichier tenu, et effacé par ce handle.</summary>
    private const uint HeldFile = 0x80000000 | 0x40000000 | DeleteRight | Synchronize;

    /// <summary>CREATE_NEW : seulement un fichier qui n'existe pas.</summary>
    private const uint CreateNewFile = 1;

    private const uint OpenExisting = 3;

    /// <summary>FILE_FLAG_BACKUP_SEMANTICS : ouvrir un dossier.</summary>
    private const uint BackupSemantics = 0x02000000;

    /// <summary>FILE_FLAG_OPEN_REPARSE_POINT, ou FILE_OPEN_REPARSE_POINT : un lien s'ouvre lui-même, sans mener à sa cible.</summary>
    private const uint OpenReparsePoint = 0x00200000;

    /// <summary>FILE_OPEN : seulement un élément qui existe.</summary>
    private const uint FileOpen = 1;

    /// <summary>FILE_OPEN_IF : l'élément, créé s'il manque.</summary>
    private const uint FileOpenIf = 3;

    /// <summary>FILE_NON_DIRECTORY_FILE : un fichier, jamais un dossier.</summary>
    private const uint NonDirectoryFile = 0x40;

    /// <summary>FILE_SYNCHRONOUS_IO_NONALERT : un handle synchrone, comme ceux de CreateFile.</summary>
    private const uint SynchronousIo = 0x20;

    /// <summary>OBJ_CASE_INSENSITIVE : le nom, sans tenir compte de la casse, comme CreateFile.</summary>
    private const uint CaseInsensitive = 0x40;

    /// <summary>FileAttributeTagInfo, de FILE_INFO_BY_HANDLE_CLASS.</summary>
    private const int AttributeTagInfo = 9;

    /// <summary>FileIdBothDirectoryInfo : la suite de la liste d'un dossier.</summary>
    private const int DirectoryInfo = 10;

    /// <summary>FileIdBothDirectoryRestartInfo : la liste d'un dossier, depuis le début.</summary>
    private const int DirectoryRestartInfo = 11;

    /// <summary>FileIdInfo : l'identifiant de l'élément, et le numéro de série de son volume.</summary>
    private const int IdentityInfo = 18;

    /// <summary>FileDispositionInfo : l'effacement à la fermeture du dernier handle.</summary>
    private const int DispositionInfo = 4;

    /// <summary>FileDispositionInfoEx : l'effacement avec ses options.</summary>
    private const int DispositionInfoEx = 21;

    /// <summary>
    /// FILE_DISPOSITION_FLAG_DELETE | FILE_DISPOSITION_FLAG_POSIX_SEMANTICS : le nom part aussitôt, même si un autre
    /// programme garde l'élément ouvert. Sans FILE_DISPOSITION_FLAG_IGNORE_READONLY_ATTRIBUTE : un fichier en lecture seule
    /// refuse.
    /// </summary>
    private const uint PosixDeletion = 0x1 | 0x2;

    /// <summary>
    /// Le bit des points d'analyse qui désignent un autre élément (IsReparseTagNameSurrogate) : jonction, lien symbolique,
    /// point de montage. Ceux d'un service de synchronisation (Proton Drive, OneDrive) ne l'ont pas : un tel dossier est un
    /// dossier.
    /// </summary>
    private const uint NameSurrogate = 0x20000000;

    /// <summary>FILE_NAME_NORMALIZED | VOLUME_NAME_DOS : le chemin complet, noms longs, liens résolus.</summary>
    private const uint NormalizedDosName = 0;

    /// <summary>FILE_ID_BOTH_DIR_INFO : où sont ses attributs, la longueur de son nom et son nom.</summary>
    private const int EntryAttributes = 56;

    private const int EntryNameLength = 60;
    private const int EntryName = 104;

    private const int ErrorInvalidFunction = 1;
    private const int ErrorNoMoreFiles = 18;
    private const int ErrorNotSupported = 50;
    private const int ErrorInvalidParameter = 87;
    private const int Win32Facility = 7;

    /// <summary>
    /// Ouvre et tient le dossier <paramref name="path"/>, sans suivre un lien, avec le droit de l'effacer par ce handle une
    /// fois vide.
    /// </summary>
    /// <param name="path">Le chemin complet du dossier.</param>
    /// <param name="toErase">
    /// Faux : sans ce droit, et en partageant tout, pour vider au moins un dossier qu'un autre programme tient sans partager son
    /// effacement, même s'il a lui-même le droit de l'effacer. Le dossier peut alors se renommer : seul ce handle le désigne.
    /// </param>
    /// <exception cref="IOException">Le dossier ne s'ouvre pas : le code de Windows est dans l'erreur.</exception>
    public static SafeFileHandle Open(string path, bool toErase = true) =>
        OpenWith(Extended(path), ListDirectory | ReadAttributes | (toErase ? DeleteRight : 0), toErase ? ShareReadWrite : ShareAll, OpenReparsePoint);

    /// <summary>
    /// Crée le fichier <paramref name="path"/>, qui ne doit pas exister, et le tient seul, avec le droit de l'effacer par ce
    /// handle : c'est alors toujours ce fichier-là qui s'efface, même si un autre a pris son nom.
    /// </summary>
    /// <exception cref="IOException">Le fichier ne se crée pas : le code de Windows est dans l'erreur.</exception>
    public static SafeFileHandle CreateNew(string path) =>
        OpenWith(Extended(path), HeldFile, ShareDelete, OpenReparsePoint, CreateNewFile);

    /// <summary>
    /// Tient seul le fichier <paramref name="name"/> du dossier <paramref name="parent"/>, comme <see cref="CreateNew"/>, ou le
    /// crée s'il manque : ouvert par le handle du dossier, sans suivre un lien.
    /// </summary>
    /// <exception cref="IOException">Le fichier ne s'ouvre ni ne se crée, ou c'est un dossier : le code de Windows est dans l'erreur.</exception>
    public static SafeFileHandle HoldIn(SafeFileHandle parent, string name) =>
        OpenRelative(parent, name, HeldFile, ShareDelete, FileOpenIf, NonDirectoryFile);

    /// <summary>
    /// Ouvre l'élément <paramref name="name"/> du dossier tenu <paramref name="parent"/>, par ce handle et sans suivre un lien
    /// : le chemin du dossier n'y est pour rien, ni un lien posé depuis sur lui ou à sa place.
    /// </summary>
    /// <param name="parent">Le dossier tenu.</param>
    /// <param name="name">Le nom de l'élément, tel que la liste du dossier le donne.</param>
    /// <param name="toList">
    /// Vrai pour un dossier à lister et à tenir pendant qu'on le vide (sans partager l'effacement) ; faux pour un élément à
    /// effacer, par le handle rendu.
    /// </param>
    /// <exception cref="IOException">L'élément ne s'ouvre pas : le code de Windows est dans l'erreur.</exception>
    public static SafeFileHandle OpenIn(SafeFileHandle parent, string name, bool toList) =>
        toList
            ? OpenRelative(parent, name, ListDirectory | ReadAttributes | Synchronize, ShareReadWrite)
            : OpenRelative(parent, name, DeleteRight | ReadAttributes | Synchronize, ShareAll);

    /// <summary>
    /// Vrai si l'élément tenu est un dossier, et non un lien. Lu par <c>GetFileInformationByHandle</c>, que tout volume
    /// connaît, FAT32 et exFAT compris ; le genre du point d'analyse, seulement s'il y en a un.
    /// </summary>
    /// <exception cref="IOException">Le handle ne se lit pas.</exception>
    public static bool IsFolder(SafeFileHandle item)
    {
        if (!GetFileInformationByHandle(item, out var information))
        {
            throw LastError();
        }
        var attributes = (FileAttributes)information.Attributes;
        if (!attributes.HasFlag(FileAttributes.Directory))
        {
            return false;
        }
        if (!attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            return true;
        }
        if (!GetFileInformationByHandleEx(item, AttributeTagInfo, out TagInfo tag, (uint)Marshal.SizeOf<TagInfo>()))
        {
            throw LastError();
        }
        return (tag.ReparseTag & NameSurrogate) == 0;
    }

    /// <summary>
    /// Le chemin complet du dossier tenu, tel que Windows le résout (noms longs, liens et lecteurs substitués résolus, sans
    /// préfixe <c>\\?\</c>) ; rien si ce n'est pas un dossier, ou si c'est un lien.
    /// </summary>
    /// <exception cref="IOException">Le handle ne se lit pas.</exception>
    public static string? FolderPath(SafeFileHandle folder) => IsFolder(folder) ? FinalPath(folder) : null;

    /// <summary>
    /// L'identifiant de l'élément tenu, que Windows garde quand on le renomme : un autre dossier du même nom n'a pas le même.
    /// </summary>
    /// <exception cref="IOException">Il ne se lit pas : le volume n'en donne pas (FAT32, exFAT), ou ne répond plus.</exception>
    public static FolderIdentity Identity(SafeFileHandle item) =>
        GetFileInformationByHandleEx(item, IdentityInfo, out IdInfo id, (uint)Marshal.SizeOf<IdInfo>())
            ? new FolderIdentity(id.Volume, new UInt128(id.High, id.Low))
            : throw LastError();

    /// <summary>
    /// L'identifiant du dossier <paramref name="path"/> qu'une conversion vient de créer, à noter ; rien s'il ne se lit pas : la
    /// conversion et sa note s'en passent, et n'échouent jamais pour lui.
    /// </summary>
    public static FolderIdentity? TryIdentity(string path)
    {
        try
        {
            using var folder = Look(path);
            return Identity(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Ouvre le dossier <paramref name="path"/> sans suivre un lien, pour lire ce qu'il est : rien n'est tenu, et personne n'est
    /// gêné.
    /// </summary>
    /// <exception cref="IOException">Le dossier ne s'ouvre pas : le code de Windows est dans l'erreur.</exception>
    public static SafeFileHandle Look(string path) =>
        OpenWith(Extended(Path.GetFullPath(path)), ReadAttributes, ShareAll, OpenReparsePoint);

    /// <summary>
    /// Ce que contient le dossier tenu, lu par son handle : le nom de chaque élément et ses attributs, sans « . » ni « .. ».
    /// </summary>
    /// <exception cref="IOException">La liste ne se lit pas.</exception>
    public static List<HeldEntry> List(SafeFileHandle folder)
    {
        var entries = new List<HeldEntry>();
        var buffer = new byte[64 * 1024];
        for (var infoClass = DirectoryRestartInfo; ; infoClass = DirectoryInfo)
        {
            if (!GetFileInformationByHandleEx(folder, infoClass, ref MemoryMarshal.GetArrayDataReference(buffer), (uint)buffer.Length))
            {
                var error = Marshal.GetLastPInvokeError();
                return error == ErrorNoMoreFiles ? entries : throw Failure(error);
            }
            var offset = 0;
            while (true)
            {
                var entry = buffer.AsSpan(offset);
                var length = BinaryPrimitives.ReadInt32LittleEndian(entry[EntryNameLength..]);
                var name = new string(MemoryMarshal.Cast<byte, char>(entry.Slice(EntryName, length)));
                if (name is not ("." or ".."))
                {
                    entries.Add(new HeldEntry(name, (FileAttributes)BinaryPrimitives.ReadUInt32LittleEndian(entry[EntryAttributes..])));
                }
                var next = BinaryPrimitives.ReadInt32LittleEndian(entry);
                if (next == 0)
                {
                    break;
                }
                offset += next;
            }
        }
    }

    /// <summary>
    /// Efface l'élément tenu, par son handle : un fichier, un lien tel quel (jamais sa cible), ou un dossier vide ; un dossier
    /// qui ne l'est pas refuse. Le nom part aussitôt ; sur un volume qui ne le sait pas (FAT32, exFAT, un partage réseau),
    /// à la fermeture du handle.
    /// </summary>
    /// <exception cref="IOException">Windows refuse : son code est dans l'erreur.</exception>
    public static void Erase(SafeFileHandle item) => Erase(item, Posix);

    /// <summary>
    /// <see cref="Erase(SafeFileHandle)"/>, l'effacement immédiat confié à <paramref name="posix"/> : faux, avec l'erreur de
    /// Windows, s'il refuse. Une erreur de volume qui ne connaît pas cet effacement fait passer à l'effacement à la
    /// fermeture ; toute autre erreur est rendue.
    /// </summary>
    internal static void Erase(SafeFileHandle item, Func<SafeFileHandle, bool> posix)
    {
        if (posix(item))
        {
            return;
        }
        var error = Marshal.GetLastPInvokeError();
        if (error is not (ErrorInvalidFunction or ErrorNotSupported or ErrorInvalidParameter))
        {
            throw Failure(error);
        }
        // FILE_DISPOSITION_INFO : un seul octet, vrai.
        if (!SetDisposition(item, DispositionInfo, 1, 1))
        {
            throw LastError();
        }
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

    /// <summary>L'effacement immédiat, comme POSIX : le nom part aussitôt.</summary>
    private static bool Posix(SafeFileHandle item) => SetDisposition(item, DispositionInfoEx, PosixDeletion, sizeof(uint));

    private static SafeFileHandle OpenWith(string path, uint access, uint share, uint flags, uint disposition = OpenExisting)
    {
        var handle = CreateFile(path, access, share, 0, disposition, BackupSemantics | flags, 0);
        if (handle.IsInvalid)
        {
            var error = LastError();
            handle.Dispose();
            throw error;
        }
        return handle;
    }

    /// <summary>
    /// Ouvre <paramref name="name"/> par <c>NtCreateFile</c>, relativement au handle <paramref name="parent"/>, sans suivre un
    /// lien : Windows ne récrit pas le nom (un point ou un espace final restent), et ne repasse pas par le chemin du parent.
    /// </summary>
    private static unsafe SafeFileHandle OpenRelative(SafeFileHandle parent, string name, uint access, uint share, uint disposition = FileOpen, uint options = 0)
    {
        var added = false;
        parent.DangerousAddRef(ref added);
        try
        {
            fixed (char* characters = name)
            {
                var text = new UnicodeString
                {
                    Length = checked((ushort)(name.Length * sizeof(char))),
                    MaximumLength = checked((ushort)(name.Length * sizeof(char))),
                    Buffer = (nint)characters,
                };
                var attributes = new ObjectAttributes
                {
                    Length = (uint)sizeof(ObjectAttributes),
                    RootDirectory = parent.DangerousGetHandle(),
                    ObjectName = (nint)(&text),
                    Attributes = CaseInsensitive,
                };
                var status = NtCreateFile(out var handle, access, ref attributes, out _, 0, 0, share, disposition, OpenReparsePoint | SynchronousIo | options, 0, 0);
                if (status < 0)
                {
                    handle.Dispose();
                    throw Failure((int)RtlNtStatusToDosError(status));
                }
                return handle;
            }
        }
        finally
        {
            if (added)
            {
                parent.DangerousRelease();
            }
        }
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
    private static IOException LastError() => Failure(Marshal.GetLastPInvokeError());

    /// <summary>L'erreur de Windows <paramref name="error"/>, avec son code.</summary>
    public static IOException Failure(int error) =>
        new(Marshal.GetPInvokeErrorMessage(error), unchecked((int)0x80000000) | (Win32Facility << 16) | error);

    /// <summary>Pose la demande d'effacement sur le handle : la seule façon dont ce retrait efface.</summary>
    private static bool SetDisposition(SafeFileHandle item, int infoClass, uint value, uint size) =>
        SetFileInformationByHandle(item, infoClass, ref value, size);

    /// <summary>Ce qu'un dossier tenu contient : le nom d'un élément, et ses attributs tels que la liste les donne.</summary>
    internal readonly record struct HeldEntry(string Name, FileAttributes Attributes);

    [StructLayout(LayoutKind.Sequential)]
    private struct TagInfo
    {
        public uint Attributes;
        public uint ReparseTag;
    }

    /// <summary>FILE_ID_INFO : le numéro de série du volume, puis l'identifiant de 128 bits, octets de poids faible d'abord.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct IdInfo
    {
        public ulong Volume;
        public ulong Low;
        public ulong High;
    }

    /// <summary>BY_HANDLE_FILE_INFORMATION : ses attributs en tête, le reste n'est pas lu.</summary>
    [StructLayout(LayoutKind.Sequential, Size = 52)]
    private struct FileInformation
    {
        public uint Attributes;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct UnicodeString
    {
        public ushort Length;
        public ushort MaximumLength;
        public nint Buffer;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ObjectAttributes
    {
        public uint Length;
        public nint RootDirectory;
        public nint ObjectName;
        public uint Attributes;
        public nint SecurityDescriptor;
        public nint SecurityQualityOfService;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IoStatusBlock
    {
        public nint Status;
        public nint Information;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("ntdll.dll")]
    private static partial int NtCreateFile(out SafeFileHandle handle, uint access, ref ObjectAttributes attributes, out IoStatusBlock status, nint allocationSize, uint fileAttributes, uint share, uint disposition, uint options, nint extendedAttributes, uint extendedAttributesLength);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("ntdll.dll")]
    private static partial uint RtlNtStatusToDosError(int status);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetFileInformationByHandle(SafeFileHandle handle, out FileInformation information);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetFileInformationByHandleEx(SafeFileHandle handle, int infoClass, out TagInfo info, uint size);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetFileInformationByHandleEx(SafeFileHandle handle, int infoClass, out IdInfo info, uint size);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", EntryPoint = "GetFileInformationByHandleEx", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetFileInformationByHandleEx(SafeFileHandle handle, int infoClass, ref byte buffer, uint size);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetFileInformationByHandle(SafeFileHandle handle, int infoClass, ref uint information, uint size);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint GetFinalPathNameByHandle(SafeFileHandle handle, ref char buffer, uint size, uint flags);
}
