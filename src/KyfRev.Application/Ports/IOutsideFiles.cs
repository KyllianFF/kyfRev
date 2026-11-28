using KyfRev.Application.Model;

namespace KyfRev.Application.Ports;

/// <summary>
/// Les fichiers Markdown pris hors du coffre (rangée 35C) : lus et écrits à leur place, avec les protections du coffre
/// (écriture atomique, conflit si le fichier a changé depuis sa lecture). Rien n'est lu hors du dossier du fichier, et
/// seules des images en sortent. Une opération refusée lève une <see cref="OperationException"/>.
/// </summary>
public interface IOutsideFiles
{
    /// <summary>Lit le fichier <paramref name="path"/> : un <c>.md</c> en UTF-8.</summary>
    OutsideFile Open(string path);

    /// <summary>
    /// Écrit <paramref name="body"/> sous l'en-tête du fichier, gardé tel quel, sauf si le fichier a changé depuis la lecture
    /// dont <paramref name="expectedFingerprint"/> est l'empreinte : rien n'est alors écrit, et son texte actuel est rendu.
    /// </summary>
    SaveResult Save(string path, string body, string expectedFingerprint);

    /// <summary>
    /// Une image du dossier du fichier <paramref name="path"/>, désignée comme dans son texte (<paramref name="relative"/>) :
    /// refusée si elle sort de ce dossier, passe par un lien, ou n'est pas une image.
    /// </summary>
    byte[] ReadImage(string path, string relative);
}
