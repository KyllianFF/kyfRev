using KyfRev.Application.Model;
using KyfRev.Domain.Calendar;

namespace KyfRev.Application.Ports;

/// <summary>Ouverture et création des coffres.</summary>
public interface IVaultStore
{
    /// <summary>Ouvre un coffre existant (verrou, reprise d'une opération interrompue, analyse).</summary>
    IVault Open(string root, Moment now);

    /// <summary>Crée un coffre dans un dossier vide, puis l'ouvre.</summary>
    IVault Initialize(string root, Moment now);

    /// <summary>Vrai si les deux chemins désignent le même dossier (liens résolus).</summary>
    bool SameLocation(string first, string second);

    /// <summary>
    /// Ouvre le coffre chiffré de <paramref name="root"/> avec sa clé de données (<see cref="IVaultKeys"/>). La session
    /// garde sa propre copie de la clé, effacée à sa fermeture : <paramref name="key"/> reste à l'appelant.
    /// </summary>
    /// <exception cref="NotSupportedException">Ces coffres ne sont qu'en clair.</exception>
    IVault Open(string root, VaultKey key, Moment now) => throw new NotSupportedException("Ces coffres ne sont qu'en clair.");

    /// <summary>Ouvre un coffre, en lecture seule si <paramref name="forReading"/> : rien ne s'y écrit.</summary>
    IVault Open(string root, Moment now, bool forReading) => forReading ? throw new NotSupportedException("Ces coffres ne s'ouvrent pas en lecture seule.") : Open(root, now);

    /// <summary>Ouvre un coffre chiffré, en lecture seule si <paramref name="forReading"/>.</summary>
    IVault Open(string root, VaultKey key, Moment now, bool forReading) => forReading ? throw new NotSupportedException("Ces coffres ne s'ouvrent pas en lecture seule.") : Open(root, key, now);

    /// <summary>
    /// Les autres postes qui ont le coffre de <paramref name="root"/> ouvert, d'après leur présence, sans l'ouvrir ni rien y
    /// écrire : de quoi le dire avant de l'ouvrir.
    /// </summary>
    IReadOnlyList<OtherComputer> OthersHaving(string root, DateTimeOffset now) => [];
}

/// <summary>Fichiers de sauvegarde, hors de tout coffre.</summary>
public interface IBackupFiles
{
    /// <summary>Sauvegardes reconnues dans <paramref name="folder"/>, de la plus récente à la plus ancienne (rien s'il n'existe pas).</summary>
    IReadOnlyList<BackupEntry> List(string folder);

    /// <summary>Vrai si aucune sauvegarde n'a encore été faite ce jour-là.</summary>
    bool DailyBackupNeeded(string folder, DateOnly day);

    /// <summary>Applique la rotation ; rend les copies retirées.</summary>
    IReadOnlyList<string> ApplyRotation(string folder, RotationPolicy policy);

    /// <summary>Restaure une sauvegarde dans un nouveau dossier de <paramref name="parentFolder"/> ; rend ce dossier.</summary>
    string Restore(string backup, string parentFolder, DateOnly day);

    /// <summary>Une sauvegarde écrite : son nom, l'horodatage lu dans ce nom, sa taille.</summary>
    BackupEntry Describe(string path);

    /// <summary>Horodatage lu dans un nom de sauvegarde ; rien si le nom ne suit pas exactement le modèle.</summary>
    DateTime? TimestampOf(string name);

    /// <summary>Vrai si <paramref name="path"/> est un fichier.</summary>
    bool IsFile(string path);
}

/// <summary>
/// Où sont les coffres de ce poste : celui que prévoit le mode portable ou installé, et la
/// mémoire du dernier coffre ouvert, rouvert au démarrage.
/// </summary>
public interface IVaultLocations
{
    /// <summary>Mode de l'application, selon ce qui se trouve à côté de l'exécutable.</summary>
    AppMode Mode { get; }

    /// <summary>
    /// Coffre à ouvrir au démarrage : celui du mode portable ; sinon le dernier ouvert, et à
    /// défaut celui que prévoit le mode installé.
    /// </summary>
    string? VaultToOpen();

    /// <summary>Le coffre prévu (mode portable ou installé), s'il reste à créer.</summary>
    string? VaultToCreate();

    /// <summary>Retient le coffre qui vient d'être ouvert (rien en mode portable, où il est prévu).</summary>
    /// <returns>
    /// Faux si la mémoire n'a pas pu être écrite : le coffre reste ouvert, il ne sera seulement pas
    /// rouvert de lui-même au prochain démarrage.
    /// </returns>
    bool Remember(string root);

    /// <summary>
    /// Vrai si Windows détourne ce que kyfRev écrirait dans <paramref name="folder"/>, et l'efface avec lui : les données
    /// d'application, pour kyfRev installé depuis le Microsoft Store. Aucun coffre ni aucune sauvegarde n'y a sa place.
    /// Partout ailleurs, et par défaut : faux.
    /// </summary>
    bool IsDiverted(string folder) => false;
}

/// <summary>La séance d'étude en cours, gardée sur ce poste pour être reprise.</summary>
public interface IStudySessionStore
{
    /// <summary>La séance gardée ; rien s'il n'y en a pas, ou si elle est illisible.</summary>
    StudySession? Load();

    /// <summary>Garde la séance ; faux si elle n'a pas pu l'être (elle ne sera alors pas reprise).</summary>
    bool Save(StudySession session);

    /// <summary>Oublie la séance gardée : elle est terminée. Faux si elle n'a pas pu l'être.</summary>
    bool Forget();
}

/// <summary>Les préférences de ce poste, gardées hors du coffre.</summary>
public interface IMachinePreferencesStore
{
    /// <summary>Les préférences gardées ; celles par défaut s'il n'y en a pas, ou si elles sont illisibles.</summary>
    MachinePreferences Load();

    /// <summary>Garde les préférences ; faux si elles n'ont pas pu l'être.</summary>
    bool Save(MachinePreferences preferences);

    /// <summary>
    /// Écrit ces réglages dans un fichier <c>.json</c> choisi par l'utilisateur, à reprendre sur un autre poste ; faux si
    /// c'est impossible. Un fichier qui existe déjà est remplacé : on l'a choisi pour cela.
    /// </summary>
    bool Export(MachinePreferences preferences, string path) => false;

    /// <summary>Les réglages d'un fichier exporté ; rien s'il ne se lit pas comme des réglages de kyfRev.</summary>
    MachinePreferences? Import(string path) => null;
}

/// <summary>
/// Lecture d'une adresse en ligne, durcie : HTTPS seulement, ni redirection ni cookie, réponse
/// limitée en taille et en durée. Seule l'adresse demandée part ; un échec est une
/// <see cref="OperationException"/>.
/// </summary>
public interface IOnlineReader
{
    /// <summary>Texte de la réponse à <paramref name="address"/>.</summary>
    Task<string> ReadTextAsync(Uri address, CancellationToken cancellationToken);

    /// <summary>
    /// Octets exacts de la réponse à <paramref name="address"/> : ce qu'une empreinte vérifie. Par défaut, le texte en UTF-8,
    /// pour un lecteur qui ne sait lire que du texte.
    /// </summary>
    async Task<byte[]> ReadBytesAsync(Uri address, CancellationToken cancellationToken) =>
        System.Text.Encoding.UTF8.GetBytes(await ReadTextAsync(address, cancellationToken).ConfigureAwait(false));
}
