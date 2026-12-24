using KyfRev.Application.Ports;

namespace KyfRev.Application.UseCases;

/// <summary>
/// Les refus d'un dossier que Windows détourne (<see cref="IVaultLocations.IsDiverted"/>) : installé depuis le Microsoft Store,
/// kyfRev n'écrit pas pour de bon dans les données d'application, et ce qu'il y crée part avec lui.
/// </summary>
internal static class DivertedFolders
{
    /// <summary>Un coffre à ouvrir ou à déverrouiller, ou celui à côté duquel une sauvegarde se restaurerait.</summary>
    public const string Vault = Sheets + "Déplacez votre coffre dans Documents, puis ouvrez-le de là.";

    /// <summary>Un coffre à créer, celui d'exemple compris.</summary>
    public const string NewVault = Sheets + "Créez votre coffre ailleurs, dans Documents par exemple.";

    /// <summary>Le dossier des sauvegardes.</summary>
    public const string Backups = Where + "vos sauvegardes s'il était désinstallé. Choisissez un autre dossier, dans Documents par exemple.";

    /// <summary>Le dossier où écrire un coffre converti.</summary>
    public const string Converted = Sheets + "Choisissez un autre dossier, dans Documents par exemple : rien n'a été écrit.";

    private const string Where = "Ce dossier est dans les données d'application de Windows : installé depuis le Microsoft Store, kyfRev y perdrait ";

    private const string Sheets = Where + "vos fiches s'il était désinstallé. ";

    /// <summary><paramref name="message"/> si Windows détourne <paramref name="folder"/> ; rien sinon.</summary>
    public static string? RefusalOf(this IVaultLocations locations, string folder, string message) => locations.IsDiverted(folder) ? message : null;

    /// <summary>Refuse <paramref name="folder"/> si Windows le détourne.</summary>
    /// <exception cref="RefusedException">Le refus, avec <paramref name="message"/>.</exception>
    public static void Refuse(this IVaultLocations locations, string folder, string message)
    {
        if (locations.IsDiverted(folder))
        {
            throw new RefusedException(message);
        }
    }
}
