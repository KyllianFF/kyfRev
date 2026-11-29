using System.Text;
using KyfRev.Domain.Calendar;
using KyfRev.Infrastructure.Vault.Files;
using KyfRev.Infrastructure.Vault.Paths;
using KyfRev.Infrastructure.Vault.Sheets;

namespace KyfRev.Infrastructure.Vault;

public sealed partial class VaultSession
{
    /// <summary>
    /// « Ajouter au coffre… » (rangée 35C) : le fichier <paramref name="source"/>, pris hors du coffre, est copié dans
    /// <paramref name="folder"/> (relatif à <c>fiches/</c>, rien : la racine), sous un nom libre (« (2) » au besoin, rien n'est
    /// écrasé). Avec <paramref name="withImages"/>, les images de son dossier qu'il montre sont copiées dans ses ressources, et
    /// leurs liens réécrits. Il devient une fiche de révision, ce jour valant J0, ou une simple note. Un identifiant de coffre
    /// qu'il porterait déjà (une fiche partagée d'un autre coffre) est remplacé par un neuf. Copié, l'original n'est pas touché ;
    /// avec <paramref name="move"/>, c'est lui qui entre dans le coffre (une seule copie), comme un déplacement de l'Explorateur :
    /// rien n'est effacé. Un coffre chiffré ne reçoit qu'une copie : l'original, en clair, n'y entre pas.
    /// </summary>
    public OutsideFileAdded AddOutsideFile(string source, string? folder, bool withImages, bool asNote, bool move, Moment now)
    {
        ArgumentNullException.ThrowIfNull(source);
        source = Io(source, () => Path.GetFullPath(source));
        if (!source.EndsWith(".md", StringComparison.OrdinalIgnoreCase) || !File.Exists(source))
        {
            throw VaultException.InvalidPath(source, "seul un fichier Markdown (.md) existant s'ajoute ainsi");
        }
        if (RealPaths.IsWithin(source, Root))
        {
            throw VaultException.InvalidPath(source, "ce fichier est déjà dans le coffre");
        }
        if (move && _storage is not DiskStorage)
        {
            throw VaultException.InvalidPath(source, "un coffre chiffré ne reçoit qu'une copie, l'original restant en clair où il est");
        }
        if (DiskStorage.Instance.TryReadAllBytes(source) is not { } bytes)
        {
            throw VaultException.Io(source, new IOException("fichier illisible"));
        }
        if (!TryDecode(bytes, out var text))
        {
            throw VaultException.NotUtf8(source);
        }
        if (FrontMatter.Read(text) is { Header.Id: not null })
        {
            text = FrontMatter.WithoutField(text, "id");
        }

        var trimmed = folder?.Trim();
        var directory = VaultPath.Create(string.IsNullOrEmpty(trimmed) ? VaultLayout.Sheets : $"{VaultLayout.Sheets}/{trimmed}");
        CreateDirectory(Confine(directory));
        var target = FreeSheetPath(directory, FileNames.ForTitle(Path.GetFileNameWithoutExtension(source)));

        var images = 0;
        if (withImages)
        {
            var sourceFolder = Path.GetDirectoryName(source)!;
            var resources = new ImportedResources(this, target);
            text = TakeAttachments(text, sourceFolder, sourceFolder, resources, OutsideFiles.IsImage);
            images = resources.Copied.Count;
        }
        var written = Encoding.UTF8.GetBytes(text);
        if (move)
        {
            // L'original lui-même entre dans le coffre, puis prend ses liens réécrits ; un fichier changé entre-temps n'y entre pas.
            var absolute = Confine(target);
            Io(source, () =>
            {
                File.Move(source, absolute);
                return true;
            });
            if (!ReadAllBytes(absolute).AsSpan().SequenceEqual(bytes))
            {
                Io(absolute, () =>
                {
                    File.Move(absolute, source);
                    return true;
                });
                throw VaultException.Conflict(Fingerprint.Of(bytes));
            }
            if (!written.AsSpan().SequenceEqual(bytes))
            {
                ReplaceFile(absolute, written);
            }
        }
        else
        {
            CreateFile(Confine(target), written);
        }
        var id = TrackFile(target, now);
        if (asNote)
        {
            ApplyTo(ItemKind.Sheet, id, (tracking, _) => tracking.MakeNote(now));
        }
        return new OutsideFileAdded(id, images);
    }

    /// <summary>Un chemin libre pour une fiche « <paramref name="stem"/> » dans <paramref name="directory"/>.</summary>
    private VaultPath FreeSheetPath(VaultPath directory, string stem)
    {
        for (var number = 1; number < 1000; number++)
        {
            var path = directory.Join(number == 1 ? $"{stem}.md" : $"{stem} ({number}).md");
            if (!_storage.Exists(Confine(path)))
            {
                return path;
            }
        }
        throw VaultException.AlreadyExists(Confine(directory.Join($"{stem}.md")));
    }
}
