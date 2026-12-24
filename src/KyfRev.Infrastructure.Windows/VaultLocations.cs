using System.Buffers;
using System.Text.Encodings.Web;
using System.Text.Json;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;

namespace KyfRev.Infrastructure.Windows;

/// <summary>
/// Où vivent l'application et les coffres, comme dans la 0.x (<c>emplacements.rs</c>), selon ce
/// qui se trouve à côté de l'exécutable :
/// <list type="bullet">
/// <item><description><b>portable</b> (<c>portable.json</c>) : tout reste dans le dossier transportable ;
/// le coffre est celui qu'il indique, par un chemin relatif ;</description></item>
/// <item><description><b>installé</b> (<c>installation.json</c>, écrit par l'installateur) : chaque
/// utilisateur a ses données dans son profil ; le coffre prévu est dans ses Documents ou ses
/// données d'application, au choix fait à l'installation ;</description></item>
/// <item><description><b>installé depuis le Microsoft Store</b> (un paquet de Windows) : comme installé, sans fichier à
/// côté de l'exécutable. Ses données sont dans le dossier que Windows réserve au paquet, son coffre prévu dans les
/// Documents ;</description></item>
/// <item><description><b>développement</b> (ni l'un ni l'autre) : le dernier coffre est retenu à côté
/// de l'exécutable.</description></item>
/// </list>
/// En mode installé, le dernier coffre est retenu dans <c>%LOCALAPPDATA%\kyfRev\v1</c>. Celui de la
/// 0.x (<c>%LOCALAPPDATA%\kyfRev</c>) est lu, jamais modifié : le premier lancement reprend le
/// coffre qu'elle avait ouvert. De même, kyfRev venu du Microsoft Store reprend le dernier coffre de la version installée
/// (<c>%LOCALAPPDATA%\kyfRev\v1</c>) sans rien y écrire : les deux peuvent rester installés, sur les mêmes fiches, chacun avec
/// ses données. Les fichiers sont lus comme par la 0.x : un fichier absent,
/// illisible ou mal formé est ignoré.
/// </summary>
public sealed class VaultLocations : IVaultLocations
{
    private const string ProfileFolder = "kyfRev";
    private const string OwnFolder = "v1";
    private const string LocalConfig = "config-locale.json";
    private const string LastVault = "dernierCoffre";

    /// <summary>Dossier de suivi d'un coffre au format 1 : présent, le coffre existe.</summary>
    private const string TrackingFolder = ".suivi";

    /// <summary>
    /// En-tête d'un coffre chiffré (<c>EncryptedVault.HeaderFile</c>, que cette couche ne voit pas) : présent, le coffre
    /// existe, même si son dossier de suivi n'est encore que dans son index chiffré.
    /// </summary>
    private const string EncryptedHeader = "kyfrev-chiffre.json";

    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = true,
        NewLine = "\n",
        // Écrit comme la 0.x : seuls les guillemets, barres obliques inverses et caractères de contrôle sont échappés.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly string _localData;
    private readonly string? _legacyLocalData;
    private readonly string? _planned;

    /// <summary>
    /// Les dossiers où Windows détourne ce qu'un paquet crée, vers un dossier à lui, retiré avec lui : un coffre y serait coupé
    /// en deux, ses nouvelles fiches invisibles de la version installée puis perdues à la désinstallation. Le dossier du paquet
    /// lui-même (<c>LocalState</c>), effacé de même, est dedans. Rien hors d'un paquet.
    /// </summary>
    private string[] Diverted { get; init; } = [];

    private VaultLocations(AppMode mode, string localData, string? legacyLocalData, string? planned, string? packageFamily = null)
    {
        Mode = mode;
        _localData = localData;
        _legacyLocalData = legacyLocalData;
        _planned = planned;
        PackageFamily = packageFamily;
    }

    /// <inheritdoc/>
    public AppMode Mode { get; }

    /// <summary>Le nom de famille du paquet du Microsoft Store d'où vient kyfRev ; rien s'il n'en vient pas.</summary>
    public string? PackageFamily { get; }

    /// <summary>
    /// Dossier des données propres à ce poste (journal de diagnostic, dernier coffre) : à côté de
    /// l'exécutable en mode portable ou en développement, <c>%LOCALAPPDATA%\kyfRev\v1</c> installé,
    /// <c>%LOCALAPPDATA%\Packages\…\LocalState\v1</c> depuis le Microsoft Store.
    /// </summary>
    public string LocalData => _localData;

    /// <summary>
    /// Dossier du kyfRev d'avant, lu sans jamais être modifié : celui de la 0.x (<c>%LOCALAPPDATA%\kyfRev</c>) en mode installé,
    /// celui de la version installée (<c>%LOCALAPPDATA%\kyfRev\v1</c>) depuis le Microsoft Store ; rien sinon. Le dernier coffre
    /// et les extensions s'y lisent pareil.
    /// </summary>
    public string? LegacyLocalData => _legacyLocalData;

    /// <summary>Les emplacements de l'exécutable en cours, pour l'utilisateur en cours.</summary>
    public static VaultLocations Detect()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return From(AppContext.BaseDirectory, new ProfileFolders(
            local.Length > 0 ? local : Path.GetTempPath(),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)), PackageIdentity.FamilyName);
    }

    /// <summary>
    /// Mode et emplacements pour un exécutable rangé dans <paramref name="applicationFolder"/>, ou venu du paquet
    /// <paramref name="packageFamily"/> : rien n'est alors lu à côté de lui.
    /// </summary>
    internal static VaultLocations From(string applicationFolder, ProfileFolders profile, string? packageFamily = null)
    {
        if (packageFamily is not null)
        {
            return new VaultLocations(
                AppMode.Installed,
                Path.Combine(profile.LocalData, "Packages", packageFamily, "LocalState", OwnFolder),
                Path.Combine(profile.LocalData, ProfileFolder, OwnFolder),
                PlannedIn(profile.Documents),
                packageFamily)
            {
                Diverted = DivertedOf(profile),
            };
        }
        var folder = Path.TrimEndingDirectorySeparator(applicationFolder);
        if (ReadText(Path.Combine(folder, "portable.json"), "coffre") is { } relative && RelativeOn(folder, relative) is { } portableVault)
        {
            return new VaultLocations(AppMode.Portable, folder, null, portableVault);
        }
        // Rangement choisi à l'installation : « documents » ou « donnees » ; toute autre valeur rend le fichier invalide.
        var parent = ReadText(Path.Combine(folder, "installation.json"), "coffre") switch
        {
            "documents" => profile.Documents,
            "donnees" => profile.RoamingData,
            _ => null,
        };
        if (parent is not null)
        {
            var local = Path.Combine(profile.LocalData, ProfileFolder);
            return new VaultLocations(AppMode.Installed, Path.Combine(local, OwnFolder), local, PlannedIn(parent));
        }
        return new VaultLocations(AppMode.Development, folder, null, null);
    }

    /// <inheritdoc/>
    public string? VaultToOpen() =>
        Mode == AppMode.Portable
            ? _planned
            : ReadLastVault(_localData) ?? LegacyVault() ?? _planned;

    /// <inheritdoc/>
    public string? VaultToCreate() =>
        _planned is { } planned && !Path.Exists(Path.Combine(planned, TrackingFolder)) && !File.Exists(Path.Combine(planned, EncryptedHeader))
            ? planned
            : null;

    /// <summary>
    /// Retient le coffre ouvert (rien en mode portable). Comme dans la 0.x, un échec d'écriture ne
    /// bloque rien : le coffre sera seulement à rouvrir à la main au prochain démarrage.
    /// </summary>
    public bool Remember(string root)
    {
        ArgumentNullException.ThrowIfNull(root);
        if (Mode == AppMode.Portable)
        {
            return true;
        }
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
        {
            writer.WriteStartObject();
            writer.WriteString(LastVault, root);
            writer.WriteEndObject();
        }
        try
        {
            Directory.CreateDirectory(_localData);
            LocalFile.Replace(Path.Combine(_localData, LocalConfig), buffer.WrittenSpan);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Vrai pour un dossier des données d'application, depuis le Microsoft Store seulement ; tel qu'il est écrit, ou là où il
    /// mène (jonction, lien, nom court) : l'un ou l'autre suffit.
    /// </summary>
    public bool IsDiverted(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        if (Diverted.Length == 0)
        {
            return false;
        }
        try
        {
            string[] paths = [RealFolder.Written(folder), RealFolder.Of(folder)];
            return Diverted.Any(diverted => paths.Any(path => IsWithin(path, diverted)));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or IOException)
        {
            // Ce n'est pas un chemin : aucun coffre ne s'y ouvre, et l'ouverture dira pourquoi.
            return false;
        }
    }

    /// <summary>
    /// <paramref name="relative"/> résolu depuis <paramref name="folder"/>, à condition d'être
    /// réellement relatif (« ../Coffre ») : un chemin absolu casserait la portabilité.
    /// </summary>
    internal static string? RelativeOn(string folder, string relative)
    {
        if (Path.IsPathRooted(relative))
        {
            return null;
        }
        var result = folder;
        foreach (var part in relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]))
        {
            if (part == "..")
            {
                result = Path.GetDirectoryName(result) ?? result;
            }
            else if (part is not ("" or "."))
            {
                result = Path.Combine(result, part);
            }
        }
        return result;
    }

    /// <summary>Le coffre prévu dans <paramref name="parent"/> ; rien si ce dossier n'existe pas (son chemin est vide).</summary>
    private static string? PlannedIn(string parent) => parent.Length > 0 ? Path.Combine(parent, ProfileFolder, "Coffre") : null;

    /// <summary>Le dernier coffre du kyfRev d'avant, sauf s'il est là où un paquet ne peut pas écrire pour de bon.</summary>
    private string? LegacyVault() =>
        _legacyLocalData is { } legacy && ReadLastVault(legacy) is { } vault && !IsDiverted(vault) ? vault : null;

    /// <summary>
    /// Les données d'application de <paramref name="profile"/>, telles qu'elles sont écrites et là où elles mènent ; tout le
    /// dossier <c>AppData</c> quand elles sont à leur place habituelle (il contient aussi <c>LocalLow</c>).
    /// </summary>
    private static string[] DivertedOf(ProfileFolders profile)
    {
        var parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(profile.LocalData));
        var folders = new[] { profile.LocalData, profile.RoamingData, string.Equals(Path.GetFileName(parent), "AppData", StringComparison.OrdinalIgnoreCase) ? parent! : string.Empty };
        return [.. folders.Where(folder => folder.Length > 0).SelectMany(folder => new[] { RealFolder.Written(folder), RealFolder.Of(folder) }).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>Vrai si <paramref name="path"/> est <paramref name="folder"/>, ou dedans.</summary>
    private static bool IsWithin(string path, string folder) =>
        string.Equals(path, folder, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private static string? ReadLastVault(string folder) => ReadText(Path.Combine(folder, LocalConfig), LastVault);

    /// <summary>
    /// Le texte de la propriété <paramref name="name"/> d'un fichier JSON ; rien si le fichier
    /// manque, est illisible, mal formé (une marque d'ordre des octets comprise, comme dans la 0.x)
    /// ou si la propriété n'est pas un texte.
    /// </summary>
    private static string? ReadText(string file, string name)
    {
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        try
        {
            using var document = JsonDocument.Parse(bytes);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty(name, out var value)
                && value.ValueKind == JsonValueKind.String
                    ? value.GetString()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>Dossiers du profil de l'utilisateur.</summary>
/// <param name="LocalData"><c>%LOCALAPPDATA%</c>.</param>
/// <param name="Documents">Documents ; vide s'il n'existe pas.</param>
/// <param name="RoamingData"><c>%APPDATA%</c> ; vide s'il n'existe pas.</param>
internal sealed record ProfileFolders(string LocalData, string Documents, string RoamingData);
