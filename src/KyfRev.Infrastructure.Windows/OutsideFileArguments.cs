namespace KyfRev.Infrastructure.Windows;

/// <summary>
/// Les fichiers Markdown donnés à kyfRev à son lancement (rangée 35C) : un double clic dans l'Explorateur, « Ouvrir avec »,
/// ou un fichier glissé sur son icône. Seuls les chemins complets de fichiers <c>.md</c> existants comptent ; une option
/// (<c>--galerie</c>, <c>--barre-etat</c>…) n'en est pas un.
/// </summary>
public static class OutsideFileArguments
{
    /// <summary>Les fichiers <c>.md</c> de <paramref name="arguments"/>, sans doublon, dans l'ordre.</summary>
    public static IReadOnlyList<string> Of(IEnumerable<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var files = new List<string>();
        foreach (var argument in arguments)
        {
            if (argument.StartsWith('-') || !argument.EndsWith(".md", StringComparison.OrdinalIgnoreCase) || !Path.IsPathFullyQualified(argument))
            {
                continue;
            }
            string full;
            try
            {
                full = Path.GetFullPath(argument);
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
            {
                continue;
            }
            if (File.Exists(full) && !files.Contains(full, StringComparer.OrdinalIgnoreCase))
            {
                files.Add(full);
            }
        }
        return files;
    }
}
