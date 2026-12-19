namespace KyfRev.Infrastructure.Windows;

/// <summary>
/// Écrit un fichier local (le coffre retenu, les préférences du poste, la séance en cours) d'un coup : le contenu va d'abord dans un fichier voisin, forcé sur le disque,
/// puis prend la place de l'ancien, et le fichier remplacé est forcé sur le disque à son tour. Après une coupure ou sur un
/// disque plein, le fichier est l'ancien ou le nouveau, jamais un fichier tronqué ; une fois l'écriture rendue, c'est le
/// nouveau, même après une coupure de courant : la note d'une conversion du coffre (rangée 61) est faite pour y survivre. Le
/// voisin porte toujours le même nom : un échec le laisse, l'écriture suivante le reprend.
/// </summary>
internal static class LocalFile
{
    /// <summary>Ce qui suit le nom du fichier voisin.</summary>
    internal const string PendingSuffix = ".ecriture";

    /// <summary>Remplace le fichier, ou le crée ; une fois rendu, il est sur le disque.</summary>
    /// <exception cref="IOException">Le fichier n'a pas pu être écrit, ou rien ne dit qu'il est sur le disque.</exception>
    /// <exception cref="UnauthorizedAccessException">Le fichier ou son dossier est interdit d'écriture.</exception>
    public static void Replace(string path, ReadOnlySpan<byte> content)
    {
        var pending = path + PendingSuffix;
        using (var stream = new FileStream(pending, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(content);
            stream.Flush(flushToDisk: true);
        }
        File.Move(pending, path, overwrite: true);
        // Le remplacement, lui, n'est sur le disque qu'une fois forcé : rouvert, le fichier y est poussé avec son nom.
        using var replaced = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
        replaced.Flush(flushToDisk: true);
    }
}
