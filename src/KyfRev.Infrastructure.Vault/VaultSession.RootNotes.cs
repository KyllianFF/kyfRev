using System.Text;
using KyfRev.Application.Ports;

namespace KyfRev.Infrastructure.Vault;

/// <remarks>
/// Les notes de la racine du coffre (rangée 35D) : <c>Aujourd'hui.md</c> et ses copies de conflit. Ce ne sont pas des fiches :
/// rien ne les suit, rien ne les révise, l'analyse du coffre ne les regarde pas. Elles passent par le stockage du coffre,
/// comme tout fichier qu'il contient.
/// </remarks>
public sealed partial class VaultSession
{
    /// <summary>
    /// Le coffre est chiffré : ses fichiers, tels qu'ils sont posés sur le disque, ne sont pas ceux qu'il lit (son stockage n'est
    /// pas le disque tel quel, en lecture seule ou non).
    /// </summary>
    public bool IsEncrypted => !ReferenceEquals(_storage.Raw, _storage);

    /// <summary>Les fichiers Markdown de la racine dont le nom commence par <paramref name="prefix"/>, par nom ; les illisibles sont passés.</summary>
    public IReadOnlyList<RootNote> RootNotes(string prefix)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        IReadOnlyList<StorageEntry> entries;
        try
        {
            entries = _storage.Entries(Root);
        }
        catch (Exception exception) when (IsIo(exception))
        {
            return [];
        }
        var notes = new List<RootNote>();
        foreach (var entry in entries.Where(entry => !entry.IsDirectory && !entry.IsLink
            && entry.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && entry.Name.EndsWith(".md", StringComparison.OrdinalIgnoreCase)).OrderBy(entry => entry.Name, StringComparer.Ordinal))
        {
            if (TryReadAllBytes(entry.FullName) is { } bytes && TryDecode(bytes, out var text))
            {
                notes.Add(new RootNote(entry.Name, text.TrimStart('﻿')));
            }
        }
        return notes;
    }

    /// <summary>Écrit, ou remplace, une note de la racine, en UTF-8 ; un nom qui n'est pas celui d'un fichier Markdown est refusé.</summary>
    public void WriteRootNote(string name, string text)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(text);
        if (name.Length == 0 || name.IndexOfAny(['/', '\\', ':']) >= 0 || name.StartsWith('.') || !name.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            throw VaultException.InvalidPath(name, "une note de la racine est un fichier Markdown, sans dossier");
        }
        ReplaceFile(Path.Combine(Root, name), Encoding.UTF8.GetBytes(text));
    }
}
