using System.Text.RegularExpressions;
using KyfRev.Infrastructure.Vault.Paths;

namespace KyfRev.Infrastructure.Vault;

/// <remarks>
/// Images des schémas (37C) : un plan d'étage, une photo de baie, une image tirée d'un fichier Visio. Chacune est un fichier
/// ordinaire de <c>schemas/images/</c>, nommé d'après le fichier d'origine (« batiment-b-rdc.png ») ; une image ajoutée ne
/// remplace jamais une autre (la nouvelle prend un numéro, « ~2 »), et retirer une image d'un schéma ne l'efface pas. Seuls
/// des PNG, JPEG et SVG sont acceptés, reconnus à leur contenu ; un SVG qui porte un script, un gestionnaire d'événement ou
/// un objet étranger est refusé. Un coffre qui ne s'en sert pas n'a pas ce dossier.
/// </remarks>
public sealed partial class VaultSession
{
    /// <summary>Taille maximale d'une image de schéma : 20 Mo.</summary>
    public const int MaxSchemaImageBytes = 20 * 1024 * 1024;

    private const string ImageFolder = VaultLayout.Schemas + "/images";
    private const string DefaultImageName = "image";
    private const string Png = "image/png";
    private const string Jpeg = "image/jpeg";
    private const string Svg = "image/svg+xml";

    /// <summary>Ce qui se choisit comme image de schéma.</summary>
    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".svg"];

    [GeneratedRegex(@"\A[a-z0-9]+(?:-[a-z0-9]+)*(?:~[0-9]{1,3})?\.(?:png|jpe?g|svg)\z", RegexOptions.CultureInvariant)]
    private static partial Regex ImageName();

    /// <summary>Ce qu'un SVG ne porte jamais : un script, un gestionnaire d'événement, un lien qui exécute, un objet étranger.</summary>
    [GeneratedRegex(@"<\s*script|<\s*foreignObject|\son[a-z]+\s*=|javascript\s*:|<\s*iframe|<\s*embed|<\s*object", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex SvgDanger();

    /// <summary>
    /// Ajoute une image au coffre, dans <c>schemas/images/</c> : nommée d'après <paramref name="wanted"/> (sans extension, en
    /// minuscules), son extension tirée de son contenu ; s'il en existe déjà une du même nom, la nouvelle prend un numéro.
    /// Rend son nom. Rien n'est remplacé.
    /// </summary>
    public string AddSchemaImage(string wanted, byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        var type = ImageType(bytes) ?? throw VaultException.InvalidSchema("une image PNG, JPEG ou SVG est attendue");
        var extension = type switch
        {
            Png => "png",
            Jpeg => "jpg",
            _ => "svg",
        };
        // Un nom qui ne s'écrit pas en lettres ASCII (vide, ou tout en idéogrammes) donne « image ».
        var raw = Path.GetFileNameWithoutExtension(wanted ?? string.Empty);
        var stem = Slug(raw);
        if (stem == DefaultConfigLabel && !raw.Contains(DefaultConfigLabel, StringComparison.OrdinalIgnoreCase))
        {
            stem = DefaultImageName;
        }
        var folder = VaultPath.Create(ImageFolder);
        CreateDirectory(Confine(folder));
        for (var number = 1; number < 1000; number++)
        {
            var name = number == 1 ? $"{stem}.{extension}" : $"{stem}~{number}.{extension}";
            if (TryCreateFile(Confine(folder.Join(name)), bytes))
            {
                return name;
            }
        }
        throw VaultException.AlreadyExists(Confine(folder));
    }

    /// <summary>
    /// Lit une image du coffre ; son contenu est vérifié comme à l'ajout. Rend son type MIME (<c>image/png</c>,
    /// <c>image/jpeg</c> ou <c>image/svg+xml</c>) et ses octets.
    /// </summary>
    public (string Type, byte[] Bytes) ReadSchemaImage(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!ImageName().IsMatch(name))
        {
            throw VaultException.InvalidPath(name, "nom d'une image de schéma");
        }
        var path = Confine(VaultPath.Create(ImageFolder).Join(name));
        if (!_storage.FileExists(path))
        {
            throw VaultException.InvalidPath(name, "cette image n'existe pas");
        }
        var bytes = ReadAllBytes(path);
        if (bytes.Length > MaxSchemaImageBytes)
        {
            throw VaultException.InvalidSchema("image de plus de 20 Mo");
        }
        return ImageType(bytes) is { } type ? (type, bytes) : throw VaultException.InvalidSchema("ce fichier n'est pas une image acceptée");
    }

    /// <summary>
    /// Lit une image choisie pour un schéma (<c>.png</c>, <c>.jpg</c>, <c>.jpeg</c>, <c>.svg</c>), au plus 20 Mo, et vérifie
    /// qu'elle en est une. Rien n'est écrit ici.
    /// </summary>
    public static byte[] ReadImageToAdd(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var extension = Path.GetExtension(path);
        if (!ImageExtensions.Any(allowed => string.Equals(allowed, extension, StringComparison.OrdinalIgnoreCase)))
        {
            throw VaultException.InvalidPath(path, "une image est attendue (.png, .jpg, .jpeg, .svg)");
        }
        byte[] bytes;
        try
        {
            if (new FileInfo(path).Length > MaxSchemaImageBytes)
            {
                throw VaultException.InvalidSchema("image de plus de 20 Mo");
            }
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw VaultException.Io(path, exception);
        }
        return ImageType(bytes) is not null ? bytes : throw VaultException.InvalidSchema("ce fichier n'est pas une image PNG, JPEG ou SVG sans script");
    }

    /// <summary>
    /// Le type d'une image, reconnu à son contenu : PNG et JPEG à leur signature, SVG à sa balise, en UTF-8 et sans rien
    /// d'exécutable. Rien pour le reste, et pour ce qui dépasse 20 Mo.
    /// </summary>
    internal static string? ImageType(byte[] bytes)
    {
        if (bytes.Length is 0 or > MaxSchemaImageBytes)
        {
            return null;
        }
        if (bytes.AsSpan().StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return Png;
        }
        if (bytes.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
        {
            return Jpeg;
        }
        if (!TryDecode(bytes, out var text))
        {
            return null;
        }
        var start = text.TrimStart('﻿', ' ', '\t', '\r', '\n');
        var isSvg = start.StartsWith('<') && start.Contains("<svg", StringComparison.OrdinalIgnoreCase);
        return isSvg && !SvgDanger().IsMatch(text) ? Svg : null;
    }
}
