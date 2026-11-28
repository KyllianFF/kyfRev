using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using KyfRev.Infrastructure.Vault.Paths;

namespace KyfRev.Infrastructure.Vault;

/// <remarks>
/// Configurations jointes aux équipements d'un schéma (35B) : un fichier texte ordinaire par configuration, dans
/// <c>schemas/configs/&lt;schéma&gt;/&lt;équipement&gt;/</c>, nommé par sa date, son origine et ce qu'il est
/// (« 2026-11-28-140200-importee-running-config.txt »). Une configuration s'ajoute toujours à côté des autres : aucune n'est
/// jamais remplacée ni effacée. Un coffre qui ne s'en sert pas n'a pas ce dossier.
/// </remarks>
public sealed partial class VaultSession
{
    /// <summary>Taille maximale d'une configuration jointe : 2 Mo.</summary>
    public const int MaxConfigBytes = 2 * 1024 * 1024;

    private const string ConfigFolder = VaultLayout.Schemas + "/configs";
    private const string DefaultConfigLabel = "configuration";

    /// <summary>D'où vient une configuration : des sorties de commandes, collée, ou d'un fichier joint.</summary>
    private static readonly string[] ConfigOrigins = ["importee", "collee", "jointe"];

    /// <summary>Ce qui se joint comme configuration : du texte.</summary>
    private static readonly string[] ConfigExtensions = [".txt", ".cfg", ".conf", ".log"];

    [GeneratedRegex(@"^(\d{4}-\d{2}-\d{2}-\d{6})-(importee|collee|jointe)-([a-z0-9]+(?:-[a-z0-9]+)*?)(?:~(\d+))?\.txt$", RegexOptions.CultureInvariant)]
    private static partial Regex ConfigName();

    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex DeviceId();

    /// <summary>Les configurations jointes à un équipement, de la plus récente à la plus ancienne ; un fichier d'un autre nom n'en est pas.</summary>
    public IReadOnlyList<SchemaConfig> SchemaConfigs(string schemaId, string deviceId)
    {
        var folder = Confine(ConfigFolderOf(schemaId, deviceId));
        if (!_storage.DirectoryExists(folder))
        {
            return [];
        }
        return [.. _storage.Files(folder, "*.txt")
            .Select(file => ConfigOf(Path.GetFileName(file)))
            .OfType<SchemaConfig>()
            .OrderByDescending(config => config.At)
            .ThenByDescending(config => config.Name, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Joint une configuration à un équipement : un nouveau fichier, daté de <paramref name="at"/> ; s'il en existe déjà un du même
    /// nom, le nouveau prend un numéro (« ~2 »). Rien n'est remplacé.
    /// </summary>
    public SchemaConfig AttachSchemaConfig(string schemaId, string deviceId, string label, string origin, string text, DateTime at)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!ConfigOrigins.Contains(origin, StringComparer.Ordinal))
        {
            throw VaultException.InvalidPath(origin ?? string.Empty, "origine d'une configuration : importee, collee ou jointe");
        }
        var bytes = Encoding.UTF8.GetBytes(text);
        if (bytes.Length is 0 or > MaxConfigBytes)
        {
            throw VaultException.InvalidSchema(bytes.Length == 0 ? "configuration vide" : "configuration de plus de 2 Mo");
        }
        var folder = ConfigFolderOf(schemaId, deviceId);
        CreateDirectory(Confine(folder));
        var stem = $"{at.ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture)}-{origin}-{Slug(label)}";
        for (var number = 1; number < 1000; number++)
        {
            var name = number == 1 ? $"{stem}.txt" : $"{stem}~{number}.txt";
            if (TryCreateFile(Confine(folder.Join(name)), bytes))
            {
                return ConfigOf(name)!;
            }
        }
        throw VaultException.AlreadyExists(Confine(folder));
    }

    /// <summary>Le texte d'une configuration jointe.</summary>
    public string ReadSchemaConfig(string schemaId, string deviceId, string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!ConfigName().IsMatch(name))
        {
            throw VaultException.InvalidPath(name, "nom d'une configuration jointe");
        }
        var path = Confine(ConfigFolderOf(schemaId, deviceId).Join(name));
        if (!_storage.FileExists(path))
        {
            throw VaultException.InvalidPath(name, "cette configuration n'existe pas");
        }
        return TryDecode(ReadAllBytes(path), out var text) ? text : throw VaultException.InvalidSchema("fichier non UTF-8");
    }

    /// <summary>
    /// Lit un fichier choisi pour être joint comme configuration (<c>.txt</c>, <c>.cfg</c>, <c>.conf</c>, <c>.log</c>), au plus
    /// 2 Mo, en UTF-8. Rien n'est écrit ici.
    /// </summary>
    public static string ReadConfigToAttach(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var extension = Path.GetExtension(path);
        if (!ConfigExtensions.Any(allowed => string.Equals(allowed, extension, StringComparison.OrdinalIgnoreCase)))
        {
            throw VaultException.InvalidPath(path, "un fichier texte est attendu (.txt, .cfg, .conf, .log)");
        }
        byte[] bytes;
        try
        {
            if (new FileInfo(path).Length > MaxConfigBytes)
            {
                throw VaultException.InvalidSchema("fichier de plus de 2 Mo");
            }
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw VaultException.Io(path, exception);
        }
        return TryDecode(bytes, out var text) ? text.TrimStart('﻿') : throw VaultException.InvalidSchema("fichier non UTF-8");
    }

    /// <summary>Le nom court d'une configuration : « running-config » ; ce qui ne s'écrit pas en minuscules ASCII tombe.</summary>
    internal static string Slug(string? label)
    {
        var builder = new StringBuilder();
        foreach (var c in (label ?? string.Empty).Normalize(NormalizationForm.FormD))
        {
            if (c is (>= 'a' and <= 'z') or (>= '0' and <= '9'))
            {
                builder.Append(c);
            }
            else if (c is >= 'A' and <= 'Z')
            {
                builder.Append((char)(c - 'A' + 'a'));
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && builder.Length > 0 && builder[^1] != '-')
            {
                builder.Append('-');
            }
        }
        var slug = builder.ToString().Trim('-');
        return slug.Length == 0 ? DefaultConfigLabel : slug[..Math.Min(slug.Length, 40)].TrimEnd('-');
    }

    private static VaultPath ConfigFolderOf(string schemaId, string deviceId)
    {
        ArgumentNullException.ThrowIfNull(schemaId);
        ArgumentNullException.ThrowIfNull(deviceId);
        if (!VaultIds.IsSchemaId(schemaId))
        {
            throw VaultException.UnknownSchema(schemaId);
        }
        return DeviceId().IsMatch(deviceId)
            ? VaultPath.Create($"{ConfigFolder}/{schemaId}/{deviceId}")
            : throw VaultException.InvalidPath(deviceId, "identifiant d'équipement");
    }

    private static SchemaConfig? ConfigOf(string name)
    {
        var match = ConfigName().Match(name);
        return match.Success && DateTime.TryParseExact(match.Groups[1].Value, "yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at)
            ? new SchemaConfig(name, match.Groups[3].Value, match.Groups[2].Value, at)
            : null;
    }
}
