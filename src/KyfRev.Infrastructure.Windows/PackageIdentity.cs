using System.ComponentModel;
using System.Runtime.InteropServices;

namespace KyfRev.Infrastructure.Windows;

/// <summary>
/// L'identité que Windows donne à kyfRev quand il vient d'un paquet, celui du Microsoft Store
/// (<c>installer/store/AppxManifest.xml</c>). Installé par l'installateur, portable ou en développement, il n'en a pas.
/// </summary>
public static partial class PackageIdentity
{
    /// <summary>L'application dans le paquet (<c>Application Id</c> du manifeste).</summary>
    public const string ApplicationId = "kyfRev";

    /// <summary>APPMODEL_ERROR_NO_PACKAGE : le processus ne vient pas d'un paquet.</summary>
    private const int NoPackage = 15700;

    /// <summary>PACKAGE_FAMILY_NAME_MAX_LENGTH, et le zéro qui finit le texte.</summary>
    private const int MaxLength = 65;

    /// <summary>La lecture par Windows du nom de famille du paquet ; rend un code d'erreur, zéro si elle a réussi.</summary>
    internal delegate int FamilyNameReader(ref uint length, Span<char> name);

    /// <summary>Le nom de famille du paquet d'où vient ce processus ; rien s'il ne vient pas d'un paquet.</summary>
    public static string? FamilyName { get; } = Read(GetCurrentPackageFamilyName);

    /// <summary>L'identité de l'application pour les notifications de Windows : <c>famille!application</c>.</summary>
    internal static string AppIdOf(string packageFamily) => $"{packageFamily}!{ApplicationId}";

    /// <summary>
    /// Le nom de famille que rend <paramref name="reader"/>. Une erreur inattendue n'est pas prise pour « pas de paquet » :
    /// kyfRev se croirait en développement et écrirait à côté de son exécutable.
    /// </summary>
    internal static string? Read(FamilyNameReader reader)
    {
        Span<char> name = stackalloc char[MaxLength];
        var length = (uint)name.Length;
        return reader(ref length, name) switch
        {
            0 => new string(name[..((int)length - 1)]),
            NoPackage => null,
            var error => throw new Win32Exception(error),
        };
    }

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetCurrentPackageFamilyName(ref uint packageFamilyNameLength, Span<char> packageFamilyName);
}
