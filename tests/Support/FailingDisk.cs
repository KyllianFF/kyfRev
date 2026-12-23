using KyfRev.Application.Ports;
using KyfRev.Infrastructure.Vault.Files;

namespace KyfRev.Tests.Support;

/// <summary>
/// Le disque, qui échoue à la demande : l'écriture numéro <see cref="FailAt"/> lève une <see cref="System.IO.IOException"/>, et avec
/// <see cref="Cut"/> toutes les suivantes aussi, comme après une coupure. Chaque appel qui peut écrire compte pour une
/// écriture : création, remplacement, dossier, déplacement, effacement. Les lectures passent toujours, sauf le parcours
/// du coffre quand <see cref="WalkFails"/> le demande.
/// </summary>
/// <remarks>Partagé par les projets d'essais du coffre et du chiffrement (fichier lié).</remarks>
internal sealed class FailingDisk : VaultStorage
{
    private readonly VaultStorage _disk = DiskStorage.Instance;

    /// <summary>Le nombre d'écritures tentées.</summary>
    public int Writes { get; private set; }

    /// <summary>L'écriture qui échoue, à partir de 1 ; rien : aucune.</summary>
    public int? FailAt { get; set; }

    /// <summary>Vrai : toutes les écritures échouent à partir de <see cref="FailAt"/>, rien ne s'écrit plus.</summary>
    public bool Cut { get; set; }

    /// <summary>Les écritures échouées.</summary>
    public int Failures { get; private set; }

    /// <summary>L'échec de l'écriture de ce chemin (un disque plein, avec son code) ; rien, ou pas d'échec : elle passe.</summary>
    public Func<string, Exception?>? Failure { get; set; }

    /// <summary>Ce qui arrive juste avant la création d'un dossier : un autre programme qui prend le même nom, par exemple.</summary>
    public Action<string>? BeforeCreatingDirectory { get; set; }

    /// <summary>Vrai : parcourir le coffre lève une <see cref="System.IO.IOException"/>, comme un disque débranché.</summary>
    public bool WalkFails { get; set; }

    /// <summary>L'erreur que lève la lecture d'un chemin réel (un disque qui ne répond plus, un chemin refusé) ; rien : elle passe.</summary>
    public Exception? RealPathFailure { get; set; }

    public override bool FileExists(string path) => _disk.FileExists(path);

    public override bool DirectoryExists(string path) => _disk.DirectoryExists(path);

    public override byte[] ReadAllBytes(string path) => _disk.ReadAllBytes(path);

    public override byte[] ReadShared(string path) => _disk.ReadShared(path);

    public override string ReadAllText(string path) => _disk.ReadAllText(path);

    public override long LengthOf(string path) => _disk.LengthOf(path);

    public override DateTime LastWriteTimeUtc(string path) => _disk.LastWriteTimeUtc(path);

    public override bool TryCreateNew(string path, ReadOnlySpan<byte> content)
    {
        Write(path);
        return _disk.TryCreateNew(path, content);
    }

    public override void Replace(string path, ReadOnlySpan<byte> content)
    {
        Write(path);
        _disk.Replace(path, content);
    }

    public override bool IsFree(string path) => _disk.IsFree(path);

    public override void CreateDirectory(string path)
    {
        BeforeCreatingDirectory?.Invoke(path);
        Write(path);
        _disk.CreateDirectory(path);
    }

    public override void MoveFile(string source, string destination)
    {
        Write(destination);
        _disk.MoveFile(source, destination);
    }

    public override void MoveDirectory(string source, string destination)
    {
        Write(destination);
        _disk.MoveDirectory(source, destination);
    }

    public override void Purge(string path)
    {
        Write(path);
        _disk.Purge(path);
    }

    public override IReadOnlyList<StorageEntry> Entries(string folder) => _disk.Entries(folder);

    public override IReadOnlyList<string> Files(string folder, string pattern) => _disk.Files(folder, pattern);

    public override IReadOnlyList<StorageEntry> AllEntries(string folder) =>
        WalkFails ? throw new System.IO.IOException($"Disque débranché : « {folder} ».") : _disk.AllEntries(folder);

    /// <summary>Ce qui arrive juste après la lecture d'un chemin réel, avant qu'il soit rendu : un autre programme qui le change.</summary>
    public Action<string>? AfterRealPath { get; set; }

    public override string RealPath(string path)
    {
        if (RealPathFailure is { } failure)
        {
            throw failure;
        }
        var real = _disk.RealPath(path);
        AfterRealPath?.Invoke(path);
        return real;
    }

    public override string RealPathBelow(string realBase, string relative) => _disk.RealPathBelow(realBase, relative);

    public override bool SameEntry(string first, string second) => _disk.SameEntry(first, second);

    private void Write(string path)
    {
        Writes++;
        if (Failure?.Invoke(path) is { } failure)
        {
            Failures++;
            throw failure;
        }
        if (FailAt is { } failAt && (Writes == failAt || (Cut && Writes > failAt)))
        {
            Failures++;
            throw new System.IO.IOException($"Coupure simulée à l'écriture {Writes} : « {path} ».");
        }
    }
}
