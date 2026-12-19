using System.Collections.Immutable;
using System.Text;
using KyfRev.Application;
using KyfRev.Application.Ports;
using KyfRev.Infrastructure.Vault.Links;
using KyfRev.Infrastructure.Vault.Sheets;

namespace KyfRev.Infrastructure.Vault.Files;

/// <summary>
/// Les fichiers Markdown pris hors du coffre (rangée 35C), avec les protections du coffre : l'écriture est atomique, et un
/// fichier changé depuis sa lecture n'est pas écrasé. Un fichier venu d'ailleurs ne fait rien sortir de son dossier : ses
/// images ne s'y lisent que plainement dedans (ni « .. » qui en sort, ni lien symbolique, ni jonction, ni flux caché), et
/// seulement des images.
/// </summary>
public sealed class OutsideFiles : IOutsideFiles
{
    /// <summary>Au-delà, le fichier n'est pas ouvert : ce n'est sans doute pas une fiche.</summary>
    public const int MaxFileBytes = 16 * 1024 * 1024;

    private const char ByteOrderMark = (char)0xFEFF;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Les images qu'un fichier d'ailleurs peut montrer : celles que l'éditeur accepte.</summary>
    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".gif", ".webp", ".avif", ".bmp", ".svg"];

    /// <inheritdoc/>
    public OutsideFile Open(string path)
    {
        var full = MarkdownPath(path);
        var bytes = Read(full, MaxFileBytes);
        var text = Decode(bytes, full);
        var start = BodyStart(text);
        var header = FrontMatter.Read(text);
        var body = text[start..];
        // Son titre : celui de l'en-tête, sinon son premier titre s'il commence par lui (il ne se répète pas à la lecture), sinon
        // le nom du fichier.
        var title = header.Header?.Title is { Length: > 0 } written && written.Trim().Length > 0
            ? written.Trim()
            : FirstHeading(body) ?? Path.GetFileNameWithoutExtension(full);
        var firstLine = 1 + text.AsSpan(0, start).Count('\n');
        var modified = Io(full, () => new DateTimeOffset(File.GetLastWriteTimeUtc(full), TimeSpan.Zero));
        return new OutsideFile(full, title, body, firstLine, Fingerprint.Of(bytes), modified, ImagesOf(body, Path.GetDirectoryName(full)!));
    }

    /// <inheritdoc/>
    public SaveResult Save(string path, string body, string expectedFingerprint)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(expectedFingerprint);
        var full = MarkdownPath(path);
        var bytes = Read(full, MaxFileBytes);
        if (Fingerprint.Of(bytes) != expectedFingerprint)
        {
            return Conflict(bytes, full);
        }
        var text = Decode(bytes, full);
        var written = Encoding.UTF8.GetBytes(text[..BodyStart(text)] + body);
        // Relu juste avant d'écrire : on ne remplace que ce qu'on a lu.
        var reread = Read(full, MaxFileBytes);
        if (!reread.AsSpan().SequenceEqual(bytes))
        {
            return Conflict(reread, full);
        }
        Io(full, () => AtomicFile.Replace(full, written));
        return new SheetSaved(Fingerprint.Of(written));
    }

    /// <inheritdoc/>
    public byte[] ReadImage(string path, string relative)
    {
        var full = MarkdownPath(path);
        var file = ImageWithin(Path.GetDirectoryName(full)!, relative)
            ?? throw VaultException.InvalidPath(relative, "seules les images du dossier de ce fichier s'affichent");
        return Read(file, VaultSession.MaxResourceBytes);
    }

    /// <summary>Le texte du titre de niveau 1 par lequel commence <paramref name="body"/> ; rien s'il commence autrement.</summary>
    internal static string? FirstHeading(string body)
    {
        foreach (var raw in body.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.Trim().Length == 0)
            {
                continue;
            }
            var trimmed = line.TrimStart(' ');
            if (line.Length - trimmed.Length > 3 || !trimmed.StartsWith("# ", StringComparison.Ordinal))
            {
                return null;
            }
            var heading = trimmed[2..].Trim().TrimEnd('#').Trim();
            return heading.Length > 0 ? heading : null;
        }
        return null;
    }

    /// <summary>Une image, d'après son nom.</summary>
    public static bool IsImage(string name) => ImageExtensions.Any(extension => name.EndsWith(extension, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Le fichier image désigné par <paramref name="relative"/> depuis <paramref name="folder"/>, s'il y est plainement : rien
    /// s'il en sort, s'il passe par un lien symbolique ou une jonction, s'il nomme un flux caché ou un appareil, s'il n'existe
    /// pas ou n'est pas une image.
    /// </summary>
    public static string? ImageWithin(string folder, string relative)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(relative);
        if (relative.Length == 0 || relative.Contains(':', StringComparison.Ordinal) || relative[0] is '/' or '\\' || !IsImage(relative))
        {
            return null;
        }
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        var parts = new List<string>();
        foreach (var part in relative.Split('/', '\\'))
        {
            switch (part)
            {
                case "" or ".":
                    break;
                case "..":
                    if (parts.Count == 0)
                    {
                        return null;
                    }
                    parts.RemoveAt(parts.Count - 1);
                    break;
                default:
                    if (part.TrimEnd('.', ' ').Length == 0 || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                    {
                        return null;
                    }
                    parts.Add(part);
                    break;
            }
        }
        if (parts.Count == 0)
        {
            return null;
        }
        var file = Path.GetFullPath(Path.Combine([root, .. parts]));
        if (!RealPaths.IsWithin(file, root) || !File.Exists(file))
        {
            return null;
        }
        for (var current = file; current is not null && current.Length > root.Length; current = Path.GetDirectoryName(current))
        {
            FileSystemInfo entry = current == file ? new FileInfo(current) : new DirectoryInfo(current);
            if (entry.LinkTarget is not null || entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                return null;
            }
        }
        return file;
    }

    /// <summary>Les images du dossier <paramref name="folder"/> que montre <paramref name="text"/>, une fois chacune, dans l'ordre.</summary>
    public static ImmutableArray<string> ImagesOf(string text, string folder)
    {
        ArgumentNullException.ThrowIfNull(text);
        var found = new List<string>();
        foreach (var link in MarkdownLinks.Find(text))
        {
            var raw = text[link.Start..link.End];
            var cut = raw.IndexOfAny(['#', '?']);
            var decoded = MarkdownLinks.Decode(cut < 0 ? raw : raw[..cut]);
            if (!MarkdownLinks.IsExternal(decoded) && !found.Contains(decoded, StringComparer.OrdinalIgnoreCase) && ImageWithin(folder, decoded) is not null)
            {
                found.Add(decoded);
            }
        }
        return [.. found];
    }

    /// <summary>Où commence le texte : après l'en-tête YAML, gardé tel quel, ou après la marque d'ordre des octets (BOM) seule.</summary>
    private static int BodyStart(string text) => FrontMatter.Split(text) is { Yaml: not null } split ? split.BodyStart : text.StartsWith(ByteOrderMark) ? 1 : 0;

    /// <summary>Le chemin complet d'un fichier <c>.md</c> ; tout autre chemin est refusé.</summary>
    private static string MarkdownPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string full;
        try
        {
            full = Path.GetFullPath(path);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw VaultException.InvalidPath(path, "ce n'est pas un chemin de fichier");
        }
        if (!full.EndsWith(".md", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(full).Contains(':', StringComparison.Ordinal))
        {
            throw VaultException.InvalidPath(path, "seul un fichier Markdown (.md) s'ouvre ainsi");
        }
        return full;
    }

    private static byte[] Read(string file, long limit) => Io(file, () =>
    {
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (stream.Length > limit)
        {
            throw VaultException.InvalidPath(file, $"fichier de plus de {limit / (1024 * 1024)} Mo");
        }
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    });

    private static string Decode(byte[] bytes, string file)
    {
        try
        {
            return StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            throw VaultException.NotUtf8(file);
        }
    }

    private static SaveConflict Conflict(byte[] disk, string file)
    {
        var text = Decode(disk, file);
        return new SaveConflict(Fingerprint.Of(disk), text[BodyStart(text)..]);
    }

    private static T Io<T>(string path, Func<T> action)
    {
        try
        {
            return action();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            throw Failure(path, exception);
        }
    }

    /// <summary>
    /// L'échec sur le fichier <paramref name="path"/>. Aucun coffre n'est là pour vérifier que son dossier a disparu : c'est ici
    /// que l'on regarde. Un réseau qui a trébuché un instant ne fait pas dire « le dossier est introuvable » s'il est là.
    /// </summary>
    internal static VaultException Failure(string path, Exception exception)
    {
        var cause = DiskRefusals.CauseOf(exception);
        return VaultException.Io(path, exception, cause == RefusalCause.Unreachable && Directory.Exists(Path.GetDirectoryName(path)) ? RefusalCause.Refused : cause);
    }

    private static void Io(string path, Action action) => Io(path, () =>
    {
        action();
        return true;
    });
}
