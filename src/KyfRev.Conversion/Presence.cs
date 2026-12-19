namespace KyfRev.Conversion;

/// <summary>Ce que le disque dit d'un dossier temporaire noté (rangée 61) : là, parti, ou injoignable.</summary>
internal enum Presence
{
    /// <summary>Quelque chose porte ce chemin : un dossier, un fichier ou un lien, cassé compris.</summary>
    Here,

    /// <summary>Rien ne porte ce chemin, et son dossier parent répond : il est parti.</summary>
    Gone,

    /// <summary>
    /// Le disque ne répond pas : le dossier parent manque (une clé débranchée, un réseau coupé), ou le chemin ne se lit pas.
    /// Rien n'est sûr : la note est gardée.
    /// </summary>
    Unreachable,
}

/// <summary>La présence d'un chemin sur le disque, sans suivre un lien et sans rien écrire.</summary>
internal static class Presences
{
    /// <summary>Ce que le disque dit de <paramref name="path"/>.</summary>
    public static Presence Of(string path)
    {
        try
        {
            // Les attributs du chemin lui-même : un lien, même cassé, est là.
            _ = File.GetAttributes(path);
            return Presence.Here;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return Directory.Exists(Path.GetDirectoryName(path)) ? Presence.Gone : Presence.Unreachable;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return Presence.Unreachable;
        }
    }
}
