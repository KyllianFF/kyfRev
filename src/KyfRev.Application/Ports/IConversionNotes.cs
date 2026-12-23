using KyfRev.Application.Model;

namespace KyfRev.Application.Ports;

/// <summary>
/// Ce que ce poste retient des dossiers temporaires de conversion (rangée 61), jamais dans le coffre : chacun est noté dès sa
/// création, avant tout fichier, puis oublié quand la conversion rend la main sans le laisser. Ce qui reste est signalé au
/// lancement suivant. Chaque méthode s'appelle depuis n'importe quel fil, et ne passe jamais par celui de l'interface : la
/// conversion qui note tourne pendant que l'interface peut l'attendre.
/// </summary>
public interface IConversionNotes
{
    /// <summary>Les dossiers notés, du plus ancien au plus récent.</summary>
    IReadOnlyList<ConversionLeftover> Noted { get; }

    /// <summary>Note le dossier temporaire <paramref name="folder"/> d'une conversion vers <paramref name="destination"/>.</summary>
    /// <param name="folder">Le chemin complet exact du dossier temporaire.</param>
    /// <param name="destination">La destination de la conversion, dans le même dossier parent.</param>
    /// <param name="kind">La sorte de conversion.</param>
    /// <param name="identity">L'identifiant du dossier, lu à sa création ; rien s'il n'a pas pu l'être.</param>
    /// <returns>Vrai si la note est écrite ; faux si elle n'a pas pu l'être (la conversion se fait quand même).</returns>
    bool Note(string folder, string destination, ConversionKind kind, FolderIdentity? identity = null);

    /// <summary>Oublie le dossier <paramref name="folder"/>, sans tenir compte de la casse ; rien s'il n'est pas noté.</summary>
    void Forget(string folder);

    /// <summary>
    /// Dit au journal qu'un dossier temporaire n'a pas pu être noté, la note ayant échoué avant d'être écrite (son chemin réel
    /// ne se lit pas, ou <see cref="Note"/> a levé une erreur) : la conversion se fait quand même. Par défaut, rien n'est dit.
    /// </summary>
    /// <param name="trouble">Ce qui s'est passé, jamais un chemin.</param>
    void Unnoted(string trouble)
    {
    }
}
