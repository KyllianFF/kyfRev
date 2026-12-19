namespace KyfRev.Infrastructure.Windows;

/// <summary>
/// Écrit un fichier local (le coffre retenu, les préférences du poste, la séance en cours) d'un coup : le contenu va d'abord dans un fichier voisin, forcé sur le disque,
/// puis prend la place de l'ancien. Après une coupure ou sur un disque plein, le fichier est l'ancien ou le nouveau, jamais
/// un fichier tronqué. À la demande (<c>durable</c>), le fichier remplacé est forcé sur le disque à son tour : une fois
/// l'écriture rendue, c'est le nouveau, même après une coupure de courant ; la note d'une conversion du coffre (rangée 61),
/// dans les préférences du poste, est faite pour y survivre. Le voisin porte toujours le même nom : un échec le laisse,
/// l'écriture suivante le reprend.
/// </summary>
internal static class LocalFile
{
    /// <summary>Ce qui suit le nom du fichier voisin.</summary>
    internal const string PendingSuffix = ".ecriture";

    /// <summary>Remplace le fichier, ou le crée.</summary>
    /// <param name="path">Le fichier.</param>
    /// <param name="content">Son nouveau contenu.</param>
    /// <param name="durable">
    /// Vrai : le remplacement est aussi forcé sur le disque (quelques millisecondes de plus), sauf si un autre programme a rouvert
    /// le fichier le premier ; il est fait quand même, et Windows l'écrira de lui-même.
    /// </param>
    /// <exception cref="IOException">Le fichier n'a pas pu être écrit.</exception>
    /// <exception cref="UnauthorizedAccessException">Le fichier ou son dossier est interdit d'écriture.</exception>
    public static void Replace(string path, ReadOnlySpan<byte> content, bool durable = false)
    {
        var pending = path + PendingSuffix;
        using (var stream = new FileStream(pending, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(content);
            stream.Flush(flushToDisk: true);
        }
        File.Move(pending, path, overwrite: true);
        if (durable)
        {
            // Le remplacement est fait : qu'il soit forcé ou non sur le disque, l'écriture a réussi.
            _ = ForceToDisk(path);
        }
    }

    /// <summary>
    /// Pousse sur le disque le fichier remplacé, avec son nom : rouvert, il y est forcé. Faux si un autre programme (un antivirus,
    /// l'indexation) l'a rouvert le premier sans partager l'écriture, ou s'il est interdit d'écriture.
    /// </summary>
    private static bool ForceToDisk(string path)
    {
        try
        {
            using var replaced = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
            replaced.Flush(flushToDisk: true);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
