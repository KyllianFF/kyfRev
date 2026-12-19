using KyfRev.Application.Model;
using KyfRev.Application.Ports;

namespace KyfRev.Application.UseCases;

/// <summary>
/// Un fichier Markdown ouvert d'ailleurs (rangée 35C), lu et écrit à sa place, sans coffre : il s'ouvre même quand aucun
/// coffre ne l'est. Un refus du disque devient un message à montrer.
/// </summary>
public sealed class OutsideFileUseCases(IOutsideFiles files)
{
    /// <summary>Lit le fichier.</summary>
    public Outcome<OutsideFile> Open(string path) => Run(() => files.Open(path));

    /// <summary>Enregistre son texte, sauf s'il a changé sur le disque depuis sa lecture : le conflit est alors rendu.</summary>
    public Outcome<SaveResult> Save(string path, string body, string fingerprint) => Run(() => files.Save(path, body, fingerprint));

    /// <summary>Une image de son dossier, pour l'affichage.</summary>
    public Outcome<byte[]> ReadImage(string path, string relative) => Run(() => files.ReadImage(path, relative));

    private static Outcome<T> Run<T>(Func<T> action)
    {
        try
        {
            return Outcome.Of(action());
        }
        catch (OperationException exception)
        {
            return Outcome.Refused<T>(exception.Message, exception.Cause, exception.IsRule);
        }
    }
}
