using System.Runtime.InteropServices;
using KyfRev.Application.Ports;
using Microsoft.Win32;

namespace KyfRev.Infrastructure.Windows;

/// <summary>
/// kyfRev proposé pour ouvrir les fichiers <c>.md</c> (rangée 35C), pour l'utilisateur seul, sous
/// <c>HKCU\Software\Classes</c> : un type de fichier à lui (<see cref="ProgId"/>) et son nom dans la liste « Ouvrir avec »
/// de l'extension. L'application par défaut n'est pas changée : Windows la demande lui-même, et garde le dernier mot. Retiré,
/// seul ce que kyfRev a écrit s'en va ; la désinstallation le retire aussi.
/// </summary>
public sealed partial class MarkdownAssociation : IFileAssociation
{
    /// <summary>Le type de fichier de kyfRev.</summary>
    public const string ProgId = "kyfRev.Markdown";

    /// <summary>L'extension proposée.</summary>
    public const string Extension = ".md";

    private const string Description = "Fichier Markdown (kyfRev)";

    /// <summary>SHCNE_ASSOCCHANGED : les associations ont changé.</summary>
    private const int AssociationsChanged = 0x08000000;

    private readonly Func<RegistryKey> _classes;
    private readonly string _executable;
    private readonly Action _changed;

    /// <param name="classes">La clé <c>Software\Classes</c> où écrire (celle de l'utilisateur ; une clé d'essai dans les essais).</param>
    /// <param name="executable">Le kyfRev qui ouvre les fichiers.</param>
    /// <param name="changed">Prévient l'Explorateur que les associations ont changé.</param>
    public MarkdownAssociation(Func<RegistryKey> classes, string executable, Action? changed = null)
    {
        ArgumentNullException.ThrowIfNull(classes);
        ArgumentException.ThrowIfNullOrWhiteSpace(executable);
        _classes = classes;
        _executable = executable;
        _changed = changed ?? NotifyShell;
    }

    /// <summary>Pour l'utilisateur de cette session, avec le kyfRev lancé.</summary>
    public static MarkdownAssociation ForCurrentUser(string executable) =>
        new(() => Registry.CurrentUser.CreateSubKey(@"Software\Classes", writable: true), executable);

    /// <summary>La commande qui ouvre un fichier.</summary>
    public string Command => $"\"{_executable}\" \"%1\"";

    /// <inheritdoc/>
    public bool IsOffered
    {
        get
        {
            using var classes = _classes();
            using var command = classes.OpenSubKey($@"{ProgId}\shell\open\command");
            using var list = classes.OpenSubKey($@"{Extension}\OpenWithProgids");
            return command?.GetValue(null) is string written
                && string.Equals(written, Command, StringComparison.OrdinalIgnoreCase)
                && list?.GetValueNames().Contains(ProgId, StringComparer.OrdinalIgnoreCase) == true;
        }
    }

    /// <inheritdoc/>
    public void Offer(bool offered)
    {
        using (var classes = _classes())
        {
            if (offered)
            {
                using var type = classes.CreateSubKey(ProgId, writable: true);
                type.SetValue(null, Description);
                using (var icon = type.CreateSubKey("DefaultIcon", writable: true))
                {
                    icon.SetValue(null, $"\"{_executable}\",0");
                }
                using (var command = type.CreateSubKey(@"shell\open\command", writable: true))
                {
                    command.SetValue(null, Command);
                }
                using var list = classes.CreateSubKey($@"{Extension}\OpenWithProgids", writable: true);
                list.SetValue(ProgId, Array.Empty<byte>(), RegistryValueKind.None);
            }
            else
            {
                classes.DeleteSubKeyTree(ProgId, throwOnMissingSubKey: false);
                using var list = classes.OpenSubKey($@"{Extension}\OpenWithProgids", writable: true);
                list?.DeleteValue(ProgId, throwOnMissingValue: false);
            }
        }
        _changed();
    }

    private static void NotifyShell() => SHChangeNotify(AssociationsChanged, 0, 0, 0);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("shell32.dll")]
    private static partial void SHChangeNotify(int eventId, uint flags, nint item1, nint item2);
}
