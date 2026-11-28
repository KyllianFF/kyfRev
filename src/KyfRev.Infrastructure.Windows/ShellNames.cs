using System.Diagnostics;
using System.Runtime.InteropServices;

namespace KyfRev.Infrastructure.Windows;

/// <summary>
/// Les noms tels que l'Explorateur les montre : « Téléchargements » pour le dossier <c>Downloads</c> d'un Windows en français
/// (rangée 35C). Et l'Explorateur, ouvert sur un fichier.
/// </summary>
public static partial class ShellNames
{
    /// <summary>SHGFI_DISPLAYNAME.</summary>
    private const uint DisplayName = 0x200;

    /// <summary>Le nom que l'Explorateur montre pour <paramref name="path"/> ; à défaut, son nom sur le disque.</summary>
    public static string DisplayNameOf(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var own = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        var info = default(FileInfo);
        if (SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf<FileInfo>(), DisplayName) == 0)
        {
            return own;
        }
        var shown = info.Name;
        return shown.Length > 0 ? shown : own;
    }

    /// <summary>Ouvre l'Explorateur sur le dossier de <paramref name="file"/>, le fichier choisi.</summary>
    public static void Reveal(string file)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);
        // Un chemin de Windows ne contient pas de guillemet : il ne peut pas sortir de ceux-ci.
        Process.Start(new ProcessStartInfo("explorer.exe") { Arguments = $"/select,\"{Path.GetFullPath(file)}\"", UseShellExecute = false })?.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct FileInfo
    {
        public nint Icon;
        public int IconIndex;
        public uint Attributes;
        public fixed char DisplayNameChars[260];
        public fixed char TypeName[80];

        public readonly string Name
        {
            get
            {
                fixed (char* name = DisplayNameChars)
                {
                    return new string(name);
                }
            }
        }
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("shell32.dll", EntryPoint = "SHGetFileInfoW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint SHGetFileInfo(string path, uint attributes, ref FileInfo info, uint size, uint flags);
}
