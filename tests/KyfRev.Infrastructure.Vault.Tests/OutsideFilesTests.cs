using System.Text;
using KyfRev.Domain.Calendar;
using KyfRev.Infrastructure.Vault.Adapters;
using KyfRev.Infrastructure.Vault.Files;
using KyfRev.Infrastructure.Vault.Sheets;
using KyfRev.Infrastructure.Vault.Tests.Support;

namespace KyfRev.Infrastructure.Vault.Tests;

/// <summary>
/// Un fichier Markdown pris hors du coffre (rangée 35C) : lu et écrit à sa place avec les protections du coffre, ses images
/// seulement dans son dossier, et « Ajouter au coffre… » qui le copie, avec ses images, en fiche ou en note.
/// </summary>
[TestClass]
public sealed class OutsideFilesTests
{
    private static readonly Moment Now = new(new DateOnly(2026, 11, 28), new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero));
    private static readonly string[] ExpectedImages = ["img/ospf-zones.png", "./img/dr.png"];
    private static readonly byte[] Bom = [0xEF, 0xBB, 0xBF];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    private string _folder = string.Empty;

    [TestInitialize]
    public void Prepare()
    {
        _folder = Path.Combine(Path.GetTempPath(), "kyfrev-ailleurs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_folder, "Téléchargements", "img"));
    }

    [TestCleanup]
    public void Clean() => Directory.Delete(_folder, recursive: true);

    private string Downloads => Path.Combine(_folder, "Téléchargements");

    private string Write(string name, string text, bool bom = false)
    {
        var path = Path.Combine(Downloads, name);
        File.WriteAllBytes(path, [.. (bom ? (byte[])[0xEF, 0xBB, 0xBF] : []), .. Encoding.UTF8.GetBytes(text)]);
        return path;
    }

    [TestMethod]
    public void A_file_from_elsewhere_opens_with_its_title_its_text_and_the_images_of_its_folder()
    {
        File.WriteAllBytes(Path.Combine(Downloads, "img", "ospf-zones.png"), Png);
        File.WriteAllBytes(Path.Combine(Downloads, "img", "dr.png"), Png);
        File.WriteAllBytes(Path.Combine(_folder, "dehors.png"), Png);
        var path = Write("cours-ospf.md", "---\ntitre: \"OSPF en zone unique\"\n---\n\n# OSPF\n\n![](img/ospf-zones.png) ![](./img/dr.png) ![](img/ospf-zones.png)\n![](../dehors.png) ![](absente.png) ![](https://exemple.fr/a.png) [cours](autre.md)\n");
        var file = new OutsideFiles().Open(path);

        Assert.AreEqual("OSPF en zone unique", file.Title);
        Assert.StartsWith("\n# OSPF", file.Body);
        Assert.AreEqual(4, file.FirstBodyLine);
        Assert.AreEqual(Path.GetFullPath(path), file.Path);
        Assert.AreEqual("cours-ospf.md", file.Name);
        Assert.AreEqual(Downloads, file.Folder);
        CollectionAssert.AreEqual(ExpectedImages, file.Images.ToArray(), "une fois chacune, jamais hors de son dossier");
        StringAssert.StartsWith(file.Fingerprint, "sha256:", StringComparison.Ordinal);

        var plain = new OutsideFiles().Open(Write("sans-titre.md", "Du texte.\n", bom: true));
        Assert.AreEqual("sans-titre", plain.Title, "sans en-tête, le nom du fichier");
        Assert.AreEqual("Du texte.\n", plain.Body, "la marque d'ordre des octets ne fait pas partie du texte");
    }

    [TestMethod]
    public void Only_a_markdown_file_in_utf8_opens()
    {
        var files = new OutsideFiles();
        var text = Path.Combine(Downloads, "notes.txt");
        File.WriteAllText(text, "x");
        Assert.AreEqual(VaultErrorKind.InvalidPath, Assert.ThrowsExactly<VaultException>(() => files.Open(text)).Kind);
        Assert.AreEqual(VaultErrorKind.InvalidPath, Assert.ThrowsExactly<VaultException>(() => files.Open("C:\\a\0b.md")).Kind);
        var latin = Path.Combine(Downloads, "latin.md");
        File.WriteAllBytes(latin, [0x63, 0x61, 0x66, 0xE9]);
        Assert.AreEqual(VaultErrorKind.NotUtf8, Assert.ThrowsExactly<VaultException>(() => files.Open(latin)).Kind);
        Assert.AreEqual(VaultErrorKind.Io, Assert.ThrowsExactly<VaultException>(() => files.Open(Path.Combine(Downloads, "absent.md"))).Kind);
        var big = Path.Combine(Downloads, "gros.md");
        using (var stream = File.Create(big))
        {
            stream.SetLength(OutsideFiles.MaxFileBytes + 1);
        }
        Assert.AreEqual(VaultErrorKind.InvalidPath, Assert.ThrowsExactly<VaultException>(() => files.Open(big)).Kind);
    }

    [TestMethod]
    public void Writing_keeps_the_header_replaces_atomically_and_refuses_a_file_changed_meanwhile()
    {
        var files = new OutsideFiles();
        var path = Write("tp.md", "---\ntitre: TP\n---\nAvant.\n", bom: true);
        var read = files.Open(path);

        var saved = (SheetSaved)files.Save(path, "Après.\n", read.Fingerprint);
        var bytes = File.ReadAllBytes(path);
        CollectionAssert.AreEqual(Bom, bytes[..3], "la marque d'ordre des octets reste");
        Assert.AreEqual("\uFEFF---\ntitre: TP\n---\nAprès.\n", Encoding.UTF8.GetString(bytes));
        Assert.AreEqual(files.Open(path).Fingerprint, saved.Fingerprint);
        Assert.IsEmpty(Directory.GetFiles(Downloads, ".ecriture-*"), "aucun temporaire ne reste");

        // Changé ailleurs depuis la lecture : rien n'est écrit, et le texte du disque revient pour comparer.
        File.WriteAllText(path, "---\ntitre: TP\n---\nD'ailleurs.\n");
        var conflict = (SaveConflict)files.Save(path, "Mien.\n", saved.Fingerprint);
        Assert.AreEqual("D'ailleurs.\n", conflict.DiskBody);
        Assert.AreEqual("---\ntitre: TP\n---\nD'ailleurs.\n", File.ReadAllText(path));

        var plain = Write("simple.md", "Un.\n", bom: true);
        files.Save(plain, "Deux.\n", files.Open(plain).Fingerprint);
        Assert.AreEqual("\uFEFFDeux.\n", Encoding.UTF8.GetString(File.ReadAllBytes(plain)));
    }

    [TestMethod]
    public void Only_images_of_its_own_folder_come_out_of_a_file_from_elsewhere()
    {
        var files = new OutsideFiles();
        var path = Write("cours.md", "# Cours\n");
        File.WriteAllBytes(Path.Combine(Downloads, "img", "zones.png"), Png);
        File.WriteAllBytes(Path.Combine(_folder, "secret.png"), Png);
        File.WriteAllText(Path.Combine(Downloads, "img", "script.js"), "alert(1)");
        File.WriteAllText(Path.Combine(Downloads, "autre.md"), "# Autre");

        CollectionAssert.AreEqual(Png, files.ReadImage(path, "img/zones.png"));
        CollectionAssert.AreEqual(Png, files.ReadImage(path, "img\\..\\img\\zones.png"));
        foreach (var refused in new[] { "../secret.png", "img/../../secret.png", Path.Combine(_folder, "secret.png"), "/secret.png", "\\\\serveur\\partage\\a.png", "img/zones.png:caché.png", "img/script.js", "autre.md", "img/absente.png", "", "img/ .png", "nul/a.png" })
        {
            var refusal = Assert.ThrowsExactly<VaultException>(() => files.ReadImage(path, refused), refused);
            Assert.AreEqual(VaultErrorKind.InvalidPath, refusal.Kind, refused);
        }
        Assert.IsNull(OutsideFiles.ImageWithin(Downloads, "."), "un dossier n'est pas une image");
        Assert.IsTrue(OutsideFiles.IsImage("Schéma.SVG"));
        Assert.IsFalse(OutsideFiles.IsImage("page.html"));
    }

    [TestMethod]
    public void A_file_from_elsewhere_enters_the_vault_as_a_sheet_with_its_images_and_the_original_stays()
    {
        using var vaultFolder = TemporaryVault.Empty();
        using var vault = new VaultStore().Initialize(vaultFolder.Root, Now);
        vault.CreateFolder("Réseau/Routage");
        File.WriteAllBytes(Path.Combine(Downloads, "img", "ospf-zones.png"), Png);
        File.WriteAllText(Path.Combine(Downloads, "img", "notes.pdf"), "pdf");
        var original = "# OSPF\n\n![zones](img/ospf-zones.png)\n[notes](img/notes.pdf)\n";
        var path = Write("cours-ospf.md", original);

        var added = vault.AddOutsideFile(path, "Réseau/Routage", withImages: true, asNote: false, move: false, Now);

        Assert.AreEqual(1, added.Images);
        var opened = vault.OpenSheet(added.SheetId, Now.Day);
        Assert.AreEqual("fiches/Réseau/Routage/cours-ospf.md", opened.Path);
        Assert.Contains("![zones](cours-ospf.ressources/ospf-zones.png)", opened.Body, "le lien suit l'image copiée");
        Assert.Contains("[notes](img/notes.pdf)", opened.Body, "seules les images sont copiées");
        Assert.IsFalse(opened.Review.IsNote, "une fiche de révision");
        Assert.AreEqual(original, File.ReadAllText(path), "l'original n'est pas touché");
        CollectionAssert.AreEqual(Png, File.ReadAllBytes(Path.Combine(vaultFolder.Root, "fiches", "Réseau", "Routage", "cours-ospf.ressources", "ospf-zones.png")));

        // Une seconde fois : un nom libre, rien n'est écrasé ; sans ses images, en note.
        var again = vault.AddOutsideFile(path, null, withImages: false, asNote: true, move: false, Now);
        var second = vault.OpenSheet(again.SheetId, Now.Day);
        Assert.AreEqual("fiches/cours-ospf.md", second.Path);
        Assert.Contains("![zones](img/ospf-zones.png)", second.Body);
        Assert.IsTrue(second.Review.IsNote);
        Assert.AreEqual(0, again.Images);
        var third = vault.AddOutsideFile(path, null, withImages: false, asNote: false, move: false, Now);
        Assert.AreEqual("fiches/cours-ospf (2).md", vault.OpenSheet(third.SheetId, Now.Day).Path);
    }

    [TestMethod]
    public void A_sheet_shared_from_another_vault_gets_a_new_identifier_and_files_in_the_vault_are_refused()
    {
        using var vaultFolder = TemporaryVault.Empty();
        using var vault = new VaultStore().Initialize(vaultFolder.Root, Now);
        var path = Write("partagée.md", "---\nid: f_01AUTRECOFFRE\ntitre: \"Partagée\"\netiquettes: [\"réseau\"]\n---\nTexte.\n");

        var added = vault.AddOutsideFile(path, null, withImages: true, asNote: false, move: false, Now);

        Assert.AreNotEqual("f_01AUTRECOFFRE", added.SheetId);
        var text = File.ReadAllText(Path.Combine(vaultFolder.Root, "fiches", "partagée.md"));
        Assert.DoesNotContain("f_01AUTRECOFFRE", text);
        Assert.Contains("etiquettes: [\"réseau\"]", text, "le reste de l'en-tête est gardé");
        Assert.AreEqual("Partagée", vault.OpenSheet(added.SheetId, Now.Day).Title);

        var inside = Path.Combine(vaultFolder.Root, "fiches", "partagée.md");
        Assert.AreEqual(VaultErrorKind.InvalidPath, Assert.ThrowsExactly<VaultException>(() => vault.AddOutsideFile(inside, null, false, false, false, Now)).Kind);
        Assert.AreEqual(VaultErrorKind.InvalidPath, Assert.ThrowsExactly<VaultException>(() => vault.AddOutsideFile(Path.Combine(Downloads, "absent.md"), null, false, false, false, Now)).Kind);
        var latin = Path.Combine(Downloads, "latin.md");
        File.WriteAllBytes(latin, [0x63, 0x61, 0x66, 0xE9]);
        Assert.AreEqual(VaultErrorKind.NotUtf8, Assert.ThrowsExactly<VaultException>(() => vault.AddOutsideFile(latin, null, false, false, false, Now)).Kind);
    }

    [TestMethod]
    public void Moved_the_original_itself_enters_the_vault_and_an_encrypted_vault_only_takes_a_copy()
    {
        using (var vaultFolder = TemporaryVault.Empty())
        using (var vault = new VaultStore().Initialize(vaultFolder.Root, Now))
        {
            File.WriteAllBytes(Path.Combine(Downloads, "img", "zones.png"), Png);
            var path = Write("cours.md", "# Cours\n\n![](img/zones.png)\n");
            var plain = Write("simple.md", "# Simple\n");

            var added = vault.AddOutsideFile(path, null, withImages: true, asNote: false, move: true, Now);

            Assert.IsFalse(File.Exists(path), "il a quitté son dossier : une seule copie");
            Assert.IsTrue(File.Exists(Path.Combine(Downloads, "img", "zones.png")), "ses images, elles, sont copiées");
            Assert.Contains("![](cours.ressources/zones.png)", vault.OpenSheet(added.SheetId, Now.Day).Body);
            var moved = vault.AddOutsideFile(plain, null, withImages: true, asNote: false, move: true, Now);
            Assert.AreEqual("# Simple\n", vault.OpenSheet(moved.SheetId, Now.Day).Body.TrimStart('\n'));
            Assert.IsFalse(File.Exists(plain));
        }

        using var encryptedFolder = TemporaryVault.Empty(StorageKind.Encrypted);
        using var encrypted = new VaultStore(storage: encryptedFolder.Storage).Initialize(encryptedFolder.Root, Now);
        var secret = Write("secret.md", "# Secret\n");
        Assert.AreEqual(VaultErrorKind.InvalidPath, Assert.ThrowsExactly<VaultException>(() => encrypted.AddOutsideFile(secret, null, false, false, move: true, Now)).Kind);
        Assert.IsTrue(File.Exists(secret), "l'original reste où il est");
        var copied = encrypted.AddOutsideFile(secret, null, false, false, move: false, Now);
        Assert.Contains("# Secret", encrypted.OpenSheet(copied.SheetId, Now.Day).Body);
    }

    [TestMethod]
    public void Without_a_header_title_the_first_heading_names_the_file()
    {
        Assert.AreEqual("OSPF en zone unique", OutsideFiles.FirstHeading("\n\n# OSPF en zone unique ##\n\nTexte."));
        Assert.AreEqual("OSPF", OutsideFiles.FirstHeading("   # OSPF\r\n"));
        Assert.IsNull(OutsideFiles.FirstHeading("Texte d'abord.\n# Titre"));
        Assert.IsNull(OutsideFiles.FirstHeading("## Sous-titre"));
        Assert.IsNull(OutsideFiles.FirstHeading("    # du code"));
        Assert.IsNull(OutsideFiles.FirstHeading("# ##"));
        Assert.IsNull(OutsideFiles.FirstHeading("\n\n"));
    }

    [TestMethod]
    public void A_header_without_a_field_keeps_the_rest()
    {
        Assert.AreEqual("---\ntitre: a\n---\nx", FrontMatter.WithoutField("---\nid: f_1\ntitre: a\n---\nx", "id"));
        Assert.AreEqual("---\ntitre: a\n---\nx", FrontMatter.WithoutField("---\netiquettes:\n  - a\n  - b\ntitre: a\n---\nx", "etiquettes"));
        Assert.AreEqual("---\ntitre: a\n---\nx", FrontMatter.WithoutField("---\ntitre: a\n---\nx", "id"));
        Assert.AreEqual("sans en-tête", FrontMatter.WithoutField("sans en-tête", "id"));
    }
}
