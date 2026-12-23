using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using KyfRev.Conversion;

namespace KyfRev.Infrastructure.Vault.Tests;

/// <summary>
/// Ce que le retrait d'un dossier resté fait par handle (rangée 61), là où ses essais ne le montrent pas : l'effacement à la
/// fermeture, quand le volume ne connaît pas l'effacement immédiat (FAT32, exFAT, un partage réseau), et les refus de Windows,
/// rendus avec leur code.
/// </summary>
[TestClass]
[SupportedOSPlatform("windows")]
public sealed class HeldFoldersTests
{
    [TestMethod]
    [DataRow(1, DisplayName = "fonction invalide")]
    [DataRow(50, DisplayName = "non pris en charge")]
    [DataRow(87, DisplayName = "paramètre incorrect")]
    public void A_volume_without_immediate_deletion_erases_at_close(int refusal)
    {
        using var place = new Folder();
        var file = place.File("Atome.md");

        using (var folder = HeldFolders.Open(place.Path))
        using (var item = HeldFolders.OpenIn(folder, "Atome.md", toList: false))
        {
            HeldFolders.Erase(item, _ => Refuse(refusal));
        }

        Assert.IsFalse(File.Exists(file), "effacé à la fermeture du handle");
    }

    [TestMethod]
    public void Another_refusal_of_immediate_deletion_is_given_with_its_code_and_nothing_is_erased()
    {
        using var place = new Folder();
        var file = place.File("Atome.md");

        using (var folder = HeldFolders.Open(place.Path))
        using (var item = HeldFolders.OpenIn(folder, "Atome.md", toList: false))
        {
            var refused = Assert.ThrowsExactly<IOException>(() => HeldFolders.Erase(item, _ => Refuse(5)));
            Assert.AreEqual(5, refused.HResult & 0xFFFF);
        }

        Assert.IsTrue(File.Exists(file));
    }

    [TestMethod]
    public void A_read_only_file_refuses_the_deletion_at_close_too()
    {
        using var place = new Folder();
        var file = place.File("Atome.md");
        File.SetAttributes(file, FileAttributes.ReadOnly);
        try
        {
            using (var folder = HeldFolders.Open(place.Path))
            using (var item = HeldFolders.OpenIn(folder, "Atome.md", toList: false))
            {
                var refused = Assert.ThrowsExactly<IOException>(() => HeldFolders.Erase(item, _ => Refuse(87)));
                Assert.AreEqual(5, refused.HResult & 0xFFFF, "accès refusé, comme pour l'effacement immédiat");
            }

            Assert.IsTrue(File.Exists(file));
        }
        finally
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }
    }

    [TestMethod]
    public void A_list_is_read_by_the_handle_with_hidden_items_and_exact_names()
    {
        using var place = new Folder();
        place.File("Atome.md");
        var hidden = place.File(".suivi.json");
        File.SetAttributes(hidden, FileAttributes.Hidden);
        Directory.CreateDirectory(@"\\?\" + System.IO.Path.Combine(place.Path, "fin ."));

        using var folder = HeldFolders.Open(place.Path);
        var entries = HeldFolders.List(folder).OrderBy(entry => entry.Name, StringComparer.Ordinal).ToList();

        string[] names = [".suivi.json", "Atome.md", "fin ."];
        CollectionAssert.AreEqual(names, entries.ConvertAll(entry => entry.Name), "ni « . » ni « .. », et un nom tel qu'il est écrit");
        Assert.IsTrue(entries[0].Attributes.HasFlag(FileAttributes.Hidden));
        Assert.IsTrue(entries[2].Attributes.HasFlag(FileAttributes.Directory));
        using var dotted = HeldFolders.OpenIn(folder, "fin .", toList: true);
        Assert.IsTrue(HeldFolders.IsFolder(dotted), "ouvert par son nom exact, relativement au dossier tenu");
        Assert.IsEmpty(HeldFolders.List(dotted));
    }

    [TestMethod]
    public void A_list_that_does_not_read_is_refused_with_its_code()
    {
        using var place = new Folder();
        place.File("Atome.md");

        using var folder = HeldFolders.Open(place.Path);
        using var item = HeldFolders.OpenIn(folder, "Atome.md", toList: false);

        Assert.IsFalse(HeldFolders.IsFolder(item));
        var refused = Assert.ThrowsExactly<IOException>(() => HeldFolders.List(item), "un fichier ne se liste pas");
        Assert.AreNotEqual(0, refused.HResult & 0xFFFF);
    }

    [TestMethod]
    public void An_identity_follows_its_folder_and_is_never_the_one_of_another()
    {
        using var place = new Folder();
        var created = System.IO.Path.Combine(place.Path, "créé");
        Directory.CreateDirectory(created);
        var identity = HeldFolders.TryIdentity(created);
        Assert.IsNotNull(identity);

        Directory.Move(created, created + "-renomme");
        Directory.CreateDirectory(created);

        Assert.AreEqual(identity, HeldFolders.TryIdentity(created + "-renomme"), "renommé, c'est toujours lui");
        Assert.AreNotEqual(identity, HeldFolders.TryIdentity(created), "un autre du même nom");
        using var held = HeldFolders.Open(created + "-renomme");
        Assert.AreEqual(identity.Value, HeldFolders.Identity(held), "le même par le handle qui le tient");
        Assert.AreEqual(identity, HeldFolders.TryIdentity(created + "-renomme"), "et lu sans gêner celui qui le tient");
    }

    [TestMethod]
    public void An_identity_that_does_not_read_is_none_for_the_note_and_an_error_for_the_removal()
    {
        using var place = new Folder();
        Assert.IsNull(HeldFolders.TryIdentity(System.IO.Path.Combine(place.Path, "absent")), "la conversion s'en passe");

        // Un handle qui n'est sur aucun volume, comme sur un volume qui ne donne pas d'identifiant.
        using var nothing = System.IO.File.OpenHandle("NUL", FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var refused = Assert.ThrowsExactly<IOException>(() => HeldFolders.Identity(nothing));
        Assert.AreNotEqual(0, refused.HResult & 0xFFFF);
    }

    /// <summary>Un effacement immédiat refusé par Windows avec <paramref name="error"/>.</summary>
    private static bool Refuse(int error)
    {
        Marshal.SetLastPInvokeError(error);
        return false;
    }

    /// <summary>Un dossier jetable.</summary>
    private sealed class Folder : IDisposable
    {
        public string Path { get; } = Directory.CreateDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kyfrev-tests", Guid.NewGuid().ToString("N"))).FullName;

        /// <summary>Un fichier dans le dossier ; rend son chemin.</summary>
        public string File(string name)
        {
            var file = System.IO.Path.Combine(Path, name);
            System.IO.File.WriteAllText(file, "dans le dossier");
            return file;
        }

        public void Dispose() => Directory.Delete(@"\\?\" + Path, recursive: true);
    }
}
