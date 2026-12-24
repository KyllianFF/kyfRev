using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace KyfRev.Infrastructure.Windows;

/// <summary>
/// Où mène vraiment un chemin, demandé à Windows : jonctions, liens, noms courts (<c>PROGRA~1</c>) et lecteurs <c>subst</c>
/// résolus. Le coffre a ses propres chemins réels (<c>RealPaths</c>), que cette couche ne voit pas et qui ne suivent que les
/// liens.
/// </summary>
internal static partial class RealFolder
{
    private const string Verbatim = @"\\?\";
    private const string VerbatimShare = @"\\?\UNC\";
    private const uint ShareAll = 7;
    private const uint OpenExisting = 3;

    /// <summary>FILE_FLAG_BACKUP_SEMANTICS : sans lui, un dossier ne s'ouvre pas.</summary>
    private const uint BackupSemantics = 0x02000000;

    private const int FileNotFound = 2;
    private const int PathNotFound = 3;
    private const int AccessDenied = 5;

    /// <summary>Le chemin complet de <paramref name="path"/>, sans « .. » ni préfixe <c>\\?\</c>, tel qu'il est écrit.</summary>
    /// <exception cref="ArgumentException">Ce n'est pas un chemin.</exception>
    public static string Written(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(Plain(path)));

    /// <summary>
    /// Le chemin réel de <paramref name="path"/> : celui de sa plus longue partie existante, puis le reste. Tel qu'il est écrit
    /// si Windows ne le dit pas (un partage injoignable, par exemple : ses dossiers ne sont pas essayés un à un).
    /// </summary>
    /// <exception cref="ArgumentException">Ce n'est pas un chemin.</exception>
    public static string Of(string path)
    {
        var written = Written(path);
        for (var existing = written; existing is not null; existing = Path.GetDirectoryName(existing))
        {
            using var folder = CreateFile(Extended(existing), 0, ShareAll, 0, OpenExisting, BackupSemantics, 0);
            if (!folder.IsInvalid)
            {
                return FinalPath(folder) is { } real ? Path.Join(real, written[existing.Length..]) : written;
            }
            if (Marshal.GetLastPInvokeError() is not (FileNotFound or PathNotFound or AccessDenied))
            {
                break;
            }
        }
        return written;
    }

    private static string? FinalPath(SafeFileHandle folder)
    {
        // Le plus long chemin de Windows : rien à redemander.
        var buffer = new char[short.MaxValue + 1];
        var length = GetFinalPathNameByHandle(folder, buffer, (uint)buffer.Length, 0);
        return length > 0 && length < buffer.Length ? Plain(new string(buffer, 0, (int)length)) : null;
    }

    /// <summary>Un chemin long passe avec ce préfixe, comme dans .NET.</summary>
    private static string Extended(string path) =>
        path.StartsWith(@"\\?\", StringComparison.Ordinal) || path.StartsWith(@"\\.\", StringComparison.Ordinal) ? path
        : path.StartsWith(@"\\", StringComparison.Ordinal) ? VerbatimShare + path[2..]
        : Verbatim + path;

    /// <summary>Sans le préfixe <c>\\?\</c>, s'il précède un lecteur ou un partage ; un volume sans lettre le garde.</summary>
    private static string Plain(string path) =>
        path.StartsWith(VerbatimShare, StringComparison.OrdinalIgnoreCase) ? @"\\" + path[VerbatimShare.Length..]
        : path.StartsWith(Verbatim, StringComparison.Ordinal) && path.Length > 5 && path[5] == ':' ? path[Verbatim.Length..]
        : path;

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint GetFinalPathNameByHandle(SafeFileHandle file, [Out] char[] path, uint size, uint flags);
}
