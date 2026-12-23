using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace KyfRev.Infrastructure.Vault.Tests.Support;

/// <summary>Liens de dossier pour les essais.</summary>
internal static class FileLinks
{
    /// <summary>Lien symbolique, ou jonction si le poste n'autorise pas les liens symboliques.</summary>
    public static void CreateDirectoryLink(string link, string target)
    {
        try
        {
            Directory.CreateSymbolicLink(link, target);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            using var mklink = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", link, target])
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                StandardOutputEncoding = Encoding.UTF8,
            })!;
            mklink.WaitForExit();
            Assert.AreEqual(0, mklink.ExitCode, "jonction impossible à créer");
        }
    }

    /// <summary>
    /// Un lecteur substitué (<c>subst</c>) qui mène à <paramref name="target"/>, retiré à sa libération ; rien si aucune lettre
    /// n'est libre. Il ne demande pas de droits d'administrateur, et n'est pas un point d'analyse : rien sur le disque ne
    /// relie son chemin à celui de sa cible.
    /// </summary>
    public static SubstitutedDrive? Subst(string target)
    {
        foreach (var letter in "ZYXWVUTSRQPONMLKJIHGFED")
        {
            if (!Directory.Exists($"{letter}:\\") && Cmd($"/c subst {letter}: \"{target}\"") == 0)
            {
                return new SubstitutedDrive(letter);
            }
        }
        return null;
    }

    /// <summary>Le chemin écrit en noms courts (8.3), tel que Windows le donne ; le chemin tel quel si le volume n'en a pas.</summary>
    public static string ShortPath(string path)
    {
        using var cmd = Process.Start(new ProcessStartInfo("cmd.exe", $"/c for %I in (\"{path}\") do @echo %~sI")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
        })!;
        var output = cmd.StandardOutput.ReadToEnd().Trim();
        cmd.WaitForExit();
        Assert.AreEqual(0, cmd.ExitCode, $"nom court de « {path} » introuvable");
        return output;
    }

    /// <summary>
    /// Fait du dossier vide <paramref name="folder"/>, sur place, un point de montage vers <paramref name="target"/>, comme
    /// <c>mklink /J</c> mais sans le recréer : un dossier qu'un autre programme tient ouvert le devient quand même, tant que ce
    /// programme n'a pas refusé le partage de l'écriture. Il ne demande pas de droits d'administrateur.
    /// </summary>
    public static void SetMountPoint(string folder, string target)
    {
        const uint genericWrite = 0x40000000;
        const uint shareAll = 0x1 | 0x2 | 0x4;
        const uint openExisting = 3;
        const uint backupSemantics = 0x02000000;
        const uint openReparsePoint = 0x00200000;
        const uint setReparsePoint = 0x900A4;
        const uint mountPointTag = 0xA0000003;

        // REPARSE_DATA_BUFFER d'un point de montage : le nom pour Windows (\??\…), puis le nom affiché, chacun suivi d'un nul.
        var substitute = Encoding.Unicode.GetBytes(@"\??\" + Path.GetFullPath(target));
        var print = Encoding.Unicode.GetBytes(Path.GetFullPath(target));
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.Unicode, leaveOpen: true))
        {
            writer.Write(mountPointTag);
            // La longueur de ce qui suit l'en-tête : les quatre positions et longueurs, puis les deux noms.
            writer.Write((ushort)(8 + substitute.Length + 2 + print.Length + 2));
            writer.Write((ushort)0);
            writer.Write((ushort)0);
            writer.Write((ushort)substitute.Length);
            writer.Write((ushort)(substitute.Length + 2));
            writer.Write((ushort)print.Length);
            writer.Write(substitute);
            writer.Write((ushort)0);
            writer.Write(print);
            writer.Write((ushort)0);
        }
        var buffer = stream.ToArray();
        using var handle = CreateFile(folder, genericWrite, shareAll, 0, openExisting, backupSemantics | openReparsePoint, 0);
        Assert.IsFalse(handle.IsInvalid, $"dossier « {folder} » impossible à ouvrir : {Marshal.GetLastPInvokeError()}");
        Assert.IsTrue(DeviceIoControl(handle, setReparsePoint, buffer, buffer.Length, 0, 0, out _, 0), $"point de montage refusé : {Marshal.GetLastPInvokeError()}");
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, int inputSize, nint output, int outputSize, out int returned, nint overlapped);

    private static int Cmd(string arguments)
    {
        using var cmd = Process.Start(new ProcessStartInfo("cmd.exe", arguments)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        cmd.StandardOutput.ReadToEnd();
        cmd.StandardError.ReadToEnd();
        cmd.WaitForExit();
        return cmd.ExitCode;
    }

    /// <summary>Un lecteur substitué, retiré à la libération.</summary>
    internal sealed class SubstitutedDrive(char letter) : IDisposable
    {
        /// <summary>La racine du lecteur, <c>X:\</c>.</summary>
        public string Root => $"{letter}:\\";

        public void Dispose() => Cmd($"/c subst {letter}: /d");
    }
}
