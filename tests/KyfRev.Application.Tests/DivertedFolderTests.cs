using KyfRev.Application.Ports;
using KyfRev.Application.Tests.Support;
using KyfRev.Application.UseCases;

namespace KyfRev.Application.Tests;

/// <summary>
/// Un dossier que Windows détourne (kyfRev installé depuis le Microsoft Store) : aucun chemin n'y ouvre, n'y crée, n'y restaure
/// ni n'y convertit un coffre, et aucune sauvegarde n'y va. Rien n'y est écrit, et la raison se lit.
/// </summary>
[TestClass]
public sealed class DivertedFolderTests
{
    [TestMethod]
    public void A_vault_there_is_not_opened_whatever_asks_for_it()
    {
        using var scene = new Scene();
        var vaults = scene.App.Vaults;
        var root = scene.Diverted("Coffre");
        // Un vrai coffre, écrit là avant : il s'ouvrirait.
        Assert.AreEqual(root, vaults.Create(root).Vault);
        vaults.Close();
        scene.Divert();
        var before = scene.Written();

        AssertRefused(DivertedFolders.Vault, vaults.Open(root));
        AssertRefused(DivertedFolders.Vault, vaults.OpenAnyway(root, forReading: false));
        AssertRefused(DivertedFolders.Vault, vaults.OpenAnyway(root, forReading: true));
        Assert.AreEqual(root, scene.Locations.VaultToOpen());
        AssertRefused(DivertedFolders.Vault, vaults.OpenAtStartup());
        CollectionAssert.AreEqual(before, scene.Written(), "rien n'y est écrit");

        // Un coffre déjà ouvert le reste.
        Assert.AreEqual(scene.Folder.Vault, vaults.Create(scene.Folder.Vault).Vault);
        var state = vaults.Open(root);
        Assert.AreEqual((scene.Folder.Vault, DivertedFolders.Vault), (state.Vault, state.OpenError));
    }

    [TestMethod]
    public void A_vault_there_is_not_created()
    {
        using var scene = new Scene();
        scene.Divert();
        var root = scene.Diverted("Coffre");

        AssertRefused(DivertedFolders.NewVault, scene.App.Vaults.Create(root));
        Assert.AreEqual(DivertedFolders.NewVault, scene.App.Vaults.RefusalToCreate(root), "le coffre d'exemple le demande avant de s'écrire");
        Assert.IsFalse(Directory.Exists(root));
        Assert.IsNull(scene.App.Vaults.RefusalToCreate(scene.Folder.Vault));
        Assert.AreEqual(scene.Folder.Vault, scene.App.Vaults.Create(scene.Folder.Vault).Vault);
    }

    [TestMethod]
    public void A_vault_there_is_not_unlocked()
    {
        using var scene = new Scene();
        scene.Divert();
        var root = scene.Diverted("Coffre");

        // Sans clé demandée : le refus vient avant la dérivation du mot de passe, et avant le geste de Windows Hello.
        foreach (var state in new[] { scene.App.Vaults.Unlock(root, VaultSecret.Password("un mot de passe"), remember: true), scene.App.Vaults.UnlockWithHello(root) })
        {
            Assert.AreEqual((null, root, DivertedFolders.Vault), (state.Vault, state.Locked, state.OpenError));
        }
    }

    [TestMethod]
    public void Backups_do_not_go_there()
    {
        using var scene = new Scene();
        scene.Divert();
        var chosen = scene.Diverted("Sauvegardes");
        scene.App.Host.ChosenBackupFolder = _ => chosen;

        Assert.AreEqual(DivertedFolders.Backups, scene.App.Vaults.RefusalToBackUpIn(chosen), "refusé au moment du choix");
        Assert.IsNull(scene.App.Vaults.RefusalToBackUpIn(scene.Folder.Backups));

        Assert.AreEqual(scene.Folder.Vault, scene.App.Vaults.Create(scene.Folder.Vault).Vault, "la sauvegarde du jour ne bloque pas l'ouverture");
        Assert.AreEqual("Sauvegarde impossible : Refused (RefusedException).", scene.Logs.Warnings.Single());
        Assert.AreEqual(DivertedFolders.Backups, scene.App.Backups.BackupNow().Error);
        Assert.IsFalse(Directory.Exists(chosen));

        scene.App.Host.ChosenBackupFolder = null;
        Assert.IsTrue(scene.App.Backups.BackupNow().Succeeded, "à côté du coffre, comme toujours");
    }

    [TestMethod]
    public void A_backup_is_not_restored_there()
    {
        using var scene = new Scene();
        scene.App.Host.ChosenBackupFolder = _ => scene.Folder.Backups;
        var root = scene.Diverted("Coffre");
        Assert.AreEqual(root, scene.App.Vaults.Create(root).Vault);
        var backup = scene.App.Backups.List().Value.Backups.Single().Name;
        scene.Divert();
        var before = Directory.GetDirectories(scene.Data);

        Assert.AreEqual(DivertedFolders.Vault, scene.App.Backups.Restore(backup).Error);
        CollectionAssert.AreEqual(before, Directory.GetDirectories(scene.Data));
    }

    [TestMethod]
    public void A_vault_is_not_converted_there()
    {
        using var scene = new Scene();
        scene.Divert();

        var report = scene.App.Vaults.Decrypt(scene.Folder.Vault, scene.Data, VaultSecret.Password("un mot de passe"));

        Assert.IsFalse(report.Succeeded);
        Assert.AreEqual(DivertedFolders.Converted, report.Message);
        Assert.AreEqual(scene.Diverted("Coffre" + VaultUseCases.DecryptedSuffix), report.Destination);
        Assert.IsFalse(Directory.Exists(scene.Data));
    }

    [TestMethod]
    public void Without_a_package_no_folder_is_diverted()
    {
        using var scene = new Scene();
        IVaultLocations plain = new PlainLocations();
        Assert.IsFalse(plain.IsDiverted(scene.Data));
        Assert.IsNull(scene.App.Vaults.RefusalToCreate(scene.Data));
    }

    private static void AssertRefused(string message, AppState state) =>
        Assert.AreEqual((null, null, message), (state.Vault, state.Locked, state.OpenError));

    /// <summary>L'application sur de vrais coffres, et des données d'application fictives, détournées une fois demandé.</summary>
    private sealed class Scene : IDisposable
    {
        private readonly TestApplication _test = new(FakeTime.AtLocal(2026, 12, 24, 10, 0));

        public TestFolder Folder { get; } = new();

        public KyfRevApplication App => _test.App;

        public VaultLocations Locations => _test.Locations;

        public ListLogs Logs => _test.Logs;

        public string Data => Folder.PathOf("AppData");

        public string Diverted(string name) => Path.Combine(Data, name);

        public void Divert() => Locations.Diverted = Data;

        public string[] Written() => [.. Directory.GetFiles(Data, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).Select(file => $"{file}|{File.GetLastWriteTimeUtc(file).Ticks}")];

        public void Dispose()
        {
            _test.Dispose();
            Folder.Dispose();
        }
    }

    /// <summary>Des emplacements qui ne disent rien des dossiers détournés : ceux d'avant le Microsoft Store.</summary>
    private sealed class PlainLocations : IVaultLocations
    {
        public Application.Model.AppMode Mode => Application.Model.AppMode.Installed;

        public string? VaultToOpen() => null;

        public string? VaultToCreate() => null;

        public bool Remember(string root) => true;
    }
}
