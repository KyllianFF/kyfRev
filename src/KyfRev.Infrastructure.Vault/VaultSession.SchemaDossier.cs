using System.Text;
using System.Text.RegularExpressions;
using KyfRev.Infrastructure.Vault.Files;
using KyfRev.Infrastructure.Vault.Paths;

namespace KyfRev.Infrastructure.Vault;

/// <summary>
/// Le dossier technique d'un schéma (35A), écrit hors du coffre, là où l'utilisateur l'a choisi : une page web d'un seul fichier,
/// ou un dossier qui tient le texte Markdown et une image par page du schéma. Rien n'est jamais écrasé : un nom déjà pris
/// devient « Titre (2) ». Le coffre lui-même n'est pas une destination.
/// </summary>
public sealed partial class VaultSession
{
    /// <summary>Le plus d'images qu'un dossier porte : une par page du schéma.</summary>
    public const int MaxDossierImages = 200;

    /// <summary>Écrit la page web d'un dossier technique dans <paramref name="folder"/> ; rend le fichier créé.</summary>
    /// <param name="folder">Dossier existant, hors du coffre.</param>
    /// <param name="title">Le titre du dossier, qui nomme le fichier.</param>
    /// <param name="html">La page, images intégrées.</param>
    public string ExportSchemaPage(string folder, string title, ReadOnlySpan<byte> html)
    {
        ArgumentNullException.ThrowIfNull(title);
        if (html.IsEmpty || html.Length > MaxSchemaExportBytes)
        {
            throw VaultException.InvalidSchema("page web du dossier absente ou de plus de 32 Mo");
        }
        CheckOutputFolder(folder);
        return CreateWithoutOverwriting(folder, StemOf(title), "html", html);
    }

    /// <summary>
    /// Écrit un dossier technique en Markdown dans un nouveau dossier de <paramref name="folder"/>, à son titre : le texte, et
    /// ses images dans <c>images/</c> (<c>schema-1.png</c>…), seulement des PNG. Rend le dossier créé.
    /// </summary>
    /// <param name="folder">Dossier existant, hors du coffre.</param>
    /// <param name="title">Le titre du dossier, qui nomme le dossier et le texte.</param>
    /// <param name="markdown">Le texte, où les images sont citées par leur chemin relatif.</param>
    /// <param name="images">Les images, par chemin relatif (« images/schema-1.png »).</param>
    public string ExportSchemaDossier(string folder, string title, string markdown, IReadOnlyList<KeyValuePair<string, byte[]>> images)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(markdown);
        ArgumentNullException.ThrowIfNull(images);
        var text = Encoding.UTF8.GetBytes(markdown);
        if (text.Length is 0 or > MaxSchemaExportBytes)
        {
            throw VaultException.InvalidSchema("texte du dossier absent ou de plus de 32 Mo");
        }
        if (images.Count > MaxDossierImages)
        {
            throw VaultException.InvalidSchema($"plus de {MaxDossierImages} images");
        }
        foreach (var (name, content) in images)
        {
            if (!DossierImage().IsMatch(name ?? string.Empty))
            {
                throw VaultException.InvalidPath(name ?? string.Empty, "une image du dossier se nomme images/schema-1.png…");
            }
            if (content is null || content.Length == 0 || content.Length > MaxSchemaExportBytes || !content.AsSpan().StartsWith(PngSignature))
            {
                throw VaultException.InvalidSchema($"{name} : une image PNG de 32 Mo au plus est attendue");
            }
        }
        if (images.Select(image => image.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count() != images.Count)
        {
            throw VaultException.InvalidSchema("deux images du dossier portent le même nom");
        }
        CheckOutputFolder(folder);
        var stem = StemOf(title);
        var target = NewFolder(folder, stem);
        Io(target, () =>
        {
            if (images.Count > 0)
            {
                Directory.CreateDirectory(Path.Combine(target, "images"));
            }
            WriteNew(Path.Combine(target, $"{stem}.md"), text);
            foreach (var (name, content) in images)
            {
                WriteNew(Path.Combine(target, "images", name["images/".Length..]), content);
            }
            return true;
        });
        return target;
    }

    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Le nom d'un fichier tiré d'un titre (« Sans titre » s'il n'en reste rien).</summary>
    private static string StemOf(string title) => FileNames.ForTitle(title.Trim());

    /// <summary>« dossier », sinon « dossier (2) »… : un dossier neuf, jamais un qui existe déjà.</summary>
    private static string NewFolder(string folder, string stem)
    {
        for (var number = 1; number < 1000; number++)
        {
            var path = Path.Combine(folder, number == 1 ? stem : $"{stem} ({number})");
            if (!Directory.Exists(path) && !File.Exists(path))
            {
                Io(path, () => Directory.CreateDirectory(path));
                return path;
            }
        }
        throw VaultException.AlreadyExists(folder);
    }

    /// <summary>Un fichier neuf du dossier créé : il n'écrase rien, même si quelqu'un l'a posé entre-temps.</summary>
    private static void WriteNew(string path, ReadOnlySpan<byte> content)
    {
        if (!TryCreateFile(DiskStorage.Instance, path, content))
        {
            throw VaultException.AlreadyExists(path);
        }
    }

    [GeneratedRegex(@"\Aimages/schema-[0-9]{1,3}\.png\z", RegexOptions.CultureInvariant)]
    private static partial Regex DossierImage();
}
