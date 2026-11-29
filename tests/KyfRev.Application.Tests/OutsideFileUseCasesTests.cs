using KyfRev.Application.Model;
using KyfRev.Application.Tests.Support;
using KyfRev.Application.UseCases;
using KyfRev.Infrastructure.Vault.Files;

namespace KyfRev.Application.Tests;

/// <summary>
/// Un fichier Markdown ouvert d'ailleurs (rangée 35C), par les cas d'usage : lu, écrit et montré sans coffre, un refus du
/// disque devenu message ; puis ajouté au coffre ouvert.
/// </summary>
[TestClass]
public sealed class OutsideFileUseCasesTests
{
    [TestMethod]
    public void A_file_from_elsewhere_reads_and_writes_without_a_vault_and_says_what_refuses()
    {
        using var folder = new TestFolder();
        Directory.CreateDirectory(folder.PathOf("Téléchargements"));
        var path = folder.PathOf("Téléchargements", "cours.md");
        File.WriteAllText(path, "# Cours\n");
        var files = new OutsideFileUseCases(new OutsideFiles());

        var opened = files.Open(path).Value;
        Assert.AreEqual("Cours", opened.Title, "son premier titre");
        Assert.IsInstanceOfType<SheetSaved>(files.Save(path, "# Cours\n\nSuite.\n", opened.Fingerprint).Value);
        Assert.AreEqual("# Cours\n\nSuite.\n", File.ReadAllText(path));
        Assert.IsInstanceOfType<SaveConflict>(files.Save(path, "x", opened.Fingerprint).Value, "l'empreinte lue n'est plus la bonne");

        StringAssert.Contains(files.Open(folder.PathOf("absent.md")).Error, "absent.md", StringComparison.Ordinal);
        StringAssert.Contains(files.ReadImage(path, "../secret.png").Error, "seules les images du dossier de ce fichier s'affichent", StringComparison.Ordinal);
    }

    [TestMethod]
    public void Adding_a_file_from_elsewhere_needs_an_open_vault_and_lands_where_chosen()
    {
        using var folder = new TestFolder();
        var source = folder.PathOf("cours-ospf.md");
        File.WriteAllText(source, "# OSPF\n");
        var test = new TestApplication(FakeTime.AtLocal(2026, 11, 28, 9, 0));
        using (test)
        {
            Assert.IsFalse(test.App.Sheets.AddOutside(source, null, withImages: true, asNote: false).Succeeded, "sans coffre ouvert");
            Assert.IsNull(test.App.Vaults.Create(folder.Vault).OpenError);

            var added = test.App.Sheets.AddOutside(source, "  ", withImages: true, asNote: true).Value;

            var sheet = test.App.Sheets.Open(added.SheetId).Value;
            Assert.AreEqual("fiches/cours-ospf.md", sheet.Path, "un dossier vide est la racine");
            Assert.IsTrue(sheet.Review.IsNote);
            Assert.IsTrue(File.Exists(source), "l'original reste où il est");
        }
    }
}
