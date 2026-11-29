using System.Text;
using KyfRev.Application.Model;
using KyfRev.Application.Modules;
using KyfRev.Application.Tests.Support;
using KyfRev.Application.UseCases;
using KyfRev.Infrastructure.Vault;
using Microsoft.Extensions.DependencyInjection;

namespace KyfRev.Modules.Schemas.Tests;

/// <summary>Le module Schémas réseau, sur de vrais coffres, assemblé comme le fera l'application.</summary>
[TestClass]
public sealed class SchemaModuleTests
{
    private const string Text = "{\"format\": 2, \"titre\": \"Réseau du lycée\", \"equipements\": [{\"id\": \"e1\"}, {\"id\": \"e2\"}]}";

    private static readonly byte[] Png = [1, 2, 3];

    private static readonly string[] CitingSheets = ["Abeille", "Zèbre"];

    private static readonly string[] Extensions = ["json", "svg", "csv", "drawio"];

    private static readonly ModuleCatalog Catalog = new([new SchemasModule()]);

    [TestMethod]
    public void A_vault_without_schemas_does_not_load_the_module_unless_asked()
    {
        using var test = new SchemasTest();

        Assert.IsFalse(test.App.Settings.Get().Value.SchemasActive);
        using var inactive = test.Services(out var none);
        Assert.IsEmpty(none);
        Assert.IsNull(inactive.GetService<SchemaUseCases>());
        Assert.IsEmpty(inactive.GetServices<INavigationContributor>());

        Assert.IsTrue(test.App.Settings.Change(test.App.Settings.Get().Value with { SchemasActive = true }).Succeeded);
        using var active = test.Services(out var loaded);

        Assert.AreEqual(SchemasModule.ModuleId, loaded.Single().Id);
        Assert.AreEqual("Schémas réseau", loaded.Single().Name);
        Assert.AreEqual(new NavigationEntry("schemas", "Schémas réseau", 45), active.GetServices<INavigationContributor>().Single().Entry);
        Assert.ThrowsExactly<ArgumentNullException>(() => new SchemasModule().IsActiveFor(null!));
    }

    [TestMethod]
    public void A_schema_is_created_read_saved_and_copied()
    {
        using var test = new SchemasTest();
        var schemas = test.UseCases();

        var created = schemas.Create(Text).Value;
        StringAssert.StartsWith(created.Id, "s_", StringComparison.Ordinal);
        StringAssert.Contains(created.Text, created.Id, StringComparison.Ordinal);
        Assert.AreEqual(created, schemas.Read(created.Id).Value);

        var changed = created.Text.Replace("lycée", "collège", StringComparison.Ordinal);
        var saved = (SheetSaved)schemas.Save(created.Id, changed, created.Fingerprint).Value;
        Assert.AreEqual(saved.Fingerprint, schemas.Read(created.Id).Value.Fingerprint);

        var conflict = (SaveConflict)schemas.Save(created.Id, created.Text, created.Fingerprint).Value;
        Assert.AreEqual(saved.Fingerprint, conflict.DiskFingerprint);
        Assert.AreEqual(changed, conflict.DiskBody);
        Assert.AreEqual(changed, schemas.Read(created.Id).Value.Text, "Un conflit n'écrit rien.");

        var copy = schemas.Duplicate(created.Id).Value;
        Assert.AreNotEqual(created.Id, copy.Id);
        StringAssert.Contains(copy.Text, "(copie)", StringComparison.Ordinal);
    }

    [TestMethod]
    public void A_schema_is_archived_or_put_in_the_bin_and_comes_back()
    {
        using var test = new SchemasTest();
        var schemas = test.UseCases();
        var kept = schemas.Create(Text).Value;
        var moved = schemas.Create(Text).Value;
        Assert.IsEmpty(schemas.Aside().Value);

        // Archivé, il quitte la liste et se retrouve à part ; rien n'est effacé, et il se lit encore.
        Assert.IsTrue(schemas.Move(moved.Id, SchemaPlace.Archived).Value);
        Assert.AreEqual(kept.Id, schemas.Schemas().Value.Single().Id);
        var aside = schemas.Aside().Value.Single();
        Assert.AreEqual((moved.Id, SchemaPlace.Archived), (aside.Id, aside.Place));
        Assert.AreEqual(moved.Text, schemas.Read(moved.Id).Value.Text);

        // À la corbeille, puis remis dans la liste.
        Assert.IsTrue(schemas.Move(moved.Id, SchemaPlace.Trash).Value);
        Assert.AreEqual(SchemaPlace.Trash, schemas.Aside().Value.Single().Place);
        Assert.IsTrue(schemas.Move(moved.Id, SchemaPlace.Active).Value);
        Assert.IsEmpty(schemas.Aside().Value);
        Assert.HasCount(2, schemas.Schemas().Value);
        Assert.IsTrue(schemas.Schemas().Value.All(schema => schema.Place == SchemaPlace.Active));

        // Un schéma qui n'existe pas : un refus, pas une erreur.
        Assert.IsFalse(schemas.Move("s_inconnu", SchemaPlace.Archived).Succeeded);
    }

    [TestMethod]
    public void The_list_gives_titles_counts_and_the_sheets_that_cite_each_schema()
    {
        using var test = new SchemasTest();
        var schemas = test.UseCases();
        Assert.IsEmpty(schemas.Schemas().Value, "Pas même le dossier.");

        var cited = schemas.Create(Text).Value;
        var alone = schemas.Create("{\"format\": 2, \"titre\": \"Annexe\"}").Value;
        test.Sheet("Zèbre", $"```reseau\nschema: {cited.Id}\n```\n\nEt encore : schema:   {cited.Id}\n");
        test.Sheet("Abeille", $"```reseau\nschema: {cited.Id}\n```\n");
        test.Sheet("Sans schéma", "schema: pas-un-identifiant\n");
        File.WriteAllText(test.PathOf("schemas/XXX.json"), "{}");
        File.WriteAllText(test.PathOf($"schemas/s_{new string('1', 26)}.json"), "{ cassé");

        var list = schemas.Schemas().Value;

        CollectionAssert.AreEqual(new[] { alone.Id, cited.Id }, list.Select(schema => schema.Id).ToList(), "Par titre, et les fichiers illisibles n'y sont pas.");
        var first = list[1];
        Assert.AreEqual("Réseau du lycée", first.Title);
        Assert.AreEqual(2, first.Devices);
        Assert.IsNotNull(first.ModifiedAt);
        CollectionAssert.AreEqual(CitingSheets, first.Sheets.Select(sheet => sheet.Title).ToList(), "Par titre, chacune une fois.");
        Assert.IsEmpty(list[0].Sheets);
        Assert.AreEqual(0, list[0].Devices);
    }

    [TestMethod]
    public void A_sheet_whose_file_is_gone_is_left_out_of_the_citations()
    {
        using var test = new SchemasTest();
        var schemas = test.UseCases();
        var cited = schemas.Create(Text).Value;
        var path = test.Sheet("Perdue", $"schema: {cited.Id}\n");
        File.Delete(path);
        test.Reopen();

        Assert.IsEmpty(test.UseCases().Schemas().Value.Single().Sheets);
    }

    [TestMethod]
    public void An_export_goes_outside_the_vault_and_never_replaces_a_file()
    {
        using var test = new SchemasTest();
        var schemas = test.UseCases();
        var outside = test.PathOf("../exports");
        Directory.CreateDirectory(outside);

        var first = schemas.Export(outside, "Réseau.png", Png).Value;
        var second = schemas.Export(outside, "Réseau.png", Png).Value;

        Assert.AreEqual("Réseau.png", Path.GetFileName(first));
        Assert.AreEqual("Réseau (2).png", Path.GetFileName(second));
        CollectionAssert.AreEqual(Png, File.ReadAllBytes(first));

        foreach (var extension in Extensions)
        {
            Assert.IsTrue(schemas.Export(outside, $"Réseau.{extension}", Png).Succeeded);
        }
        StringAssert.Contains(schemas.Export(outside, "Réseau.exe", Png).Error, "JSON, SVG, PNG, CSV ou draw.io", StringComparison.Ordinal);
        Assert.IsFalse(schemas.Export(outside, "Réseau.vsdx", Png).Succeeded, "Visio passe par draw.io.");

        // Un fichier draw.io ne remplace pas plus qu'un autre celui qui porte déjà son nom.
        var drawio = schemas.Export(outside, "Labo.drawio", Png).Value;
        var again = schemas.Export(outside, "Labo.drawio", [1, 2]).Value;
        Assert.AreEqual("Labo (2).drawio", Path.GetFileName(again));
        CollectionAssert.AreEqual(Png, File.ReadAllBytes(drawio));
        Assert.IsFalse(schemas.Export(outside, "sans extension", Png).Succeeded);
        StringAssert.Contains(schemas.Export(outside, "Réseau.png", new byte[(32 * 1024 * 1024) + 1]).Error, "32 Mo", StringComparison.Ordinal);
        Assert.IsFalse(schemas.Export(test.PathOf("schemas"), "Réseau.png", Png).Succeeded, "Pas dans le coffre.");
        Assert.ThrowsExactly<ArgumentNullException>(() => schemas.Export(outside, null!, Png));
    }

    [TestMethod]
    public void A_technical_dossier_is_written_outside_the_vault_as_a_page_or_a_folder_and_never_replaces_anything()
    {
        using var test = new SchemasTest();
        var schemas = test.UseCases();
        var outside = test.PathOf("../dossiers");
        Directory.CreateDirectory(outside);
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

        // La page web : un fichier, sous le titre ; le suivant ne la remplace pas.
        var page = schemas.ExportDossierPage(outside, "Réseau du lycée — dossier technique", Encoding.UTF8.GetBytes("<!doctype html>")).Value;
        var page2 = schemas.ExportDossierPage(outside, "Réseau du lycée — dossier technique", Encoding.UTF8.GetBytes("<p>2</p>")).Value;
        Assert.AreEqual("Réseau du lycée — dossier technique.html", Path.GetFileName(page));
        Assert.AreEqual("Réseau du lycée — dossier technique (2).html", Path.GetFileName(page2));
        Assert.AreEqual("<!doctype html>", File.ReadAllText(page));
        Assert.AreEqual("Sans titre.html", Path.GetFileName(schemas.ExportDossierPage(outside, "  ", [1]).Value), "Un titre vide garde un nom.");
        StringAssert.Contains(schemas.ExportDossierPage(outside, "x", []).Error, "32 Mo", StringComparison.Ordinal);
        Assert.IsFalse(schemas.ExportDossierPage(test.PathOf("schemas"), "x", [1]).Succeeded, "Pas dans le coffre.");

        // Le Markdown : un dossier neuf, le texte et ses images ; le suivant prend « (2) ».
        var images = new List<KeyValuePair<string, byte[]>> { new("images/schema-1.png", png), new("images/schema-2.png", png) };
        var folder = schemas.ExportDossier(outside, "Réseau du lycée", "# Réseau\n\n![Page](images/schema-1.png)\n", images).Value;
        Assert.AreEqual("Réseau du lycée", Path.GetFileName(folder));
        Assert.AreEqual("# Réseau\n\n![Page](images/schema-1.png)\n", File.ReadAllText(Path.Combine(folder, "Réseau du lycée.md")));
        CollectionAssert.AreEqual(png, File.ReadAllBytes(Path.Combine(folder, "images", "schema-2.png")));
        Assert.AreEqual("Réseau du lycée (2)", Path.GetFileName(schemas.ExportDossier(outside, "Réseau du lycée", "# R\n", []).Value));
        Assert.IsFalse(Directory.Exists(Path.Combine(outside, "Réseau du lycée (2)", "images")), "Sans image, pas de dossier d'images.");

        // Ce qui n'est pas une image du dossier, ou trop gros, est refusé sans rien écrire.
        Assert.IsFalse(schemas.ExportDossier(outside, "Refus", "# R\n", [new("../schema-1.png", png)]).Succeeded);
        Assert.IsFalse(schemas.ExportDossier(outside, "Refus", "# R\n", [new("images/schema-1.exe", png)]).Succeeded);
        Assert.IsFalse(schemas.ExportDossier(outside, "Refus", "# R\n", [new("images/schema-1.png", [1, 2, 3])]).Succeeded, "Pas un PNG.");
        Assert.IsFalse(schemas.ExportDossier(outside, "Refus", "# R\n", [new("images/schema-1.png", png), new("images/SCHEMA-1.png", png)]).Succeeded);
        Assert.IsFalse(schemas.ExportDossier(outside, "Refus", "# R\n", [new("images/schema-1.png", null!)]).Succeeded);
        Assert.IsFalse(schemas.ExportDossier(outside, "Refus", string.Empty, []).Succeeded);
        Assert.IsFalse(schemas.ExportDossier(outside, "Refus", "# R\n", [.. Enumerable.Range(1, VaultSession.MaxDossierImages + 1).Select(n => new KeyValuePair<string, byte[]>($"images/schema-{n}.png", png))]).Succeeded);
        Assert.IsFalse(schemas.ExportDossier(test.PathOf("schemas"), "Refus", "# R\n", []).Succeeded, "Pas dans le coffre.");
        Assert.IsFalse(Directory.Exists(Path.Combine(outside, "Refus")));

        // Un nom déjà pris par un fichier, puis par cent noms, et aucun dossier n'est remplacé.
        File.WriteAllText(Path.Combine(outside, "Pris"), "fichier");
        Assert.AreEqual("Pris (2)", Path.GetFileName(schemas.ExportDossier(outside, "Pris", "# R\n", []).Value));
        Assert.ThrowsExactly<ArgumentNullException>(() => schemas.ExportDossier(outside, null!, "# R\n", []));
        Assert.ThrowsExactly<ArgumentNullException>(() => schemas.ExportDossier(outside, "x", null!, []));
        Assert.ThrowsExactly<ArgumentNullException>(() => schemas.ExportDossier(outside, "x", "# R\n", null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => schemas.ExportDossierPage(outside, null!, [1]));
    }

    [TestMethod]
    public void An_import_is_only_read_and_refuses_what_is_not_a_schema_file()
    {
        using var test = new SchemasTest();
        var schemas = test.UseCases();
        var outside = test.PathOf("../imports");
        Directory.CreateDirectory(outside);
        var good = Path.Combine(outside, "reseau.JSON");
        File.WriteAllText(good, Text);

        Assert.AreEqual(Text, schemas.ReadImport(good).Value);
        Assert.IsEmpty(schemas.Schemas().Value, "Rien n'est écrit dans le coffre.");

        var other = Path.Combine(outside, "reseau.txt");
        File.WriteAllText(other, Text);
        StringAssert.Contains(schemas.ReadImport(other).Error, ".json, .drawio ou .xml", StringComparison.Ordinal);
        var visio = Path.Combine(outside, "reseau.vsdx");
        File.WriteAllText(visio, Text);
        Assert.IsFalse(schemas.ReadImport(visio).Succeeded, "Un fichier Visio s'ouvre d'abord dans draw.io.");

        // Un fichier draw.io, enregistré en .drawio ou en .xml : lu tel quel, l'îlot le traduit.
        var drawIo = "<mxfile><diagram name=\"Labo\"><mxGraphModel><root><mxCell id=\"0\"/></root></mxGraphModel></diagram></mxfile>";
        foreach (var name in new[] { "labo.drawio", "labo.XML" })
        {
            var file = Path.Combine(outside, name);
            File.WriteAllText(file, drawIo);
            Assert.AreEqual(drawIo, schemas.ReadImport(file).Value);
        }
        var heavy = Path.Combine(outside, "gros.drawio");
        File.WriteAllText(heavy, new string('x', VaultSession.MaxSchemaBytes + 1), Encoding.UTF8);
        StringAssert.Contains(schemas.ReadImport(heavy).Error, "8 Mo", StringComparison.Ordinal);

        var binary = Path.Combine(outside, "binaire.json");
        File.WriteAllBytes(binary, [0x7B, 0xE9, 0x7D]);
        StringAssert.Contains(schemas.ReadImport(binary).Error, "UTF-8", StringComparison.Ordinal);

        var large = Path.Combine(outside, "gros.json");
        File.WriteAllText(large, new string('x', VaultSession.MaxSchemaBytes + 1), Encoding.UTF8);
        StringAssert.Contains(schemas.ReadImport(large).Error, "8 Mo", StringComparison.Ordinal);

        Assert.IsFalse(schemas.ReadImport(Path.Combine(outside, "absent.json")).Succeeded);
    }

    [TestMethod]
    public void Without_an_open_vault_everything_is_refused()
    {
        using var test = new SchemasTest();
        var schemas = test.UseCases();
        test.App.Host.Dispose();

        Assert.AreEqual(VaultHost.NoVaultOpen, schemas.Schemas().Error);
        Assert.AreEqual(VaultHost.NoVaultOpen, schemas.Read("s_x").Error);
        Assert.AreEqual(VaultHost.NoVaultOpen, schemas.Create(Text).Error);
        Assert.AreEqual(VaultHost.NoVaultOpen, schemas.Save("s_x", Text, "f").Error);
        Assert.AreEqual(VaultHost.NoVaultOpen, schemas.Duplicate("s_x").Error);
        Assert.AreEqual(VaultHost.NoVaultOpen, schemas.Export("d", "n.png", Png).Error);
        Assert.AreEqual(VaultHost.NoVaultOpen, schemas.ReadImport("c.json").Error);
        Assert.AreEqual(VaultHost.NoVaultOpen, schemas.Templates().Error);
        Assert.AreEqual(VaultHost.NoVaultOpen, schemas.CreateTemplate(Text).Error);
        Assert.AreEqual(VaultHost.NoVaultOpen, schemas.SetTemplateAside("s_x").Error);
    }

    [TestMethod]
    public void A_template_is_saved_listed_and_removed_apart_from_the_schemas()
    {
        using var test = new SchemasTest();
        var schemas = test.UseCases();
        Assert.IsEmpty(schemas.Templates().Value);

        var template = schemas.CreateTemplate("{\"format\": 2, \"titre\": \"Étage type\", \"description\": \"Switch et bornes\"}").Value;
        StringAssert.StartsWith(template.Id, "s_", StringComparison.Ordinal);
        Assert.AreEqual(template, schemas.Templates().Value.Single());
        Assert.IsEmpty(schemas.Schemas().Value, "Un modèle n'est pas un schéma.");
        Assert.IsFalse(schemas.Read(template.Id).Succeeded);

        Assert.IsTrue(schemas.SetTemplateAside(template.Id).Value);
        Assert.IsEmpty(schemas.Templates().Value);
        Assert.IsFalse(schemas.SetTemplateAside(template.Id).Succeeded, "Déjà retiré : un refus, pas une erreur.");
        Assert.IsFalse(schemas.CreateTemplate("pas du JSON").Succeeded);
    }

    [TestMethod]
    public void A_configuration_joins_a_device_dated_from_the_computer_and_a_text_file_joins_under_its_name()
    {
        using var test = new SchemasTest();
        var schemas = new SchemaUseCases(test.App.Host, FakeTime.AtLocal(2026, 11, 28, 14, 2));
        var schema = schemas.Create(Text).Value;
        Assert.IsEmpty(schemas.Configs(schema.Id, "e1").Value);

        var imported = schemas.AttachConfig(schema.Id, "e1", "running-config", "importee", "hostname SW-Etage2\n").Value;
        Assert.AreEqual(new SchemaConfig("2026-11-28-140200-importee-running-config.txt", "running-config", "importee", new DateTime(2026, 11, 28, 14, 2, 0)), imported);
        Assert.AreEqual("hostname SW-Etage2\n", schemas.ReadConfig(schema.Id, "e1", imported.Name).Value);

        var file = test.PathOf("../SW Étage2.txt");
        File.WriteAllText(file, "hostname SW-Etage2\nend\n");
        var joined = schemas.AttachConfigFile(schema.Id, "e1", file).Value;
        Assert.AreEqual("sw-etage2", joined.Label);
        Assert.AreEqual("jointe", joined.Origin);
        Assert.HasCount(2, schemas.Configs(schema.Id, "e1").Value);

        Assert.IsFalse(schemas.AttachConfigFile(schema.Id, "e1", test.PathOf("../absent.txt")).Succeeded);
        Assert.IsFalse(schemas.ReadConfig(schema.Id, "e1", "inconnu.txt").Succeeded);
        Assert.IsFalse(schemas.AttachConfig(schema.Id, "e1", "x", "volee", "x").Succeeded);
        var now = new SchemaUseCases(test.App.Host).AttachConfig(schema.Id, "e2", "x", "collee", "x").Value.At;
        Assert.IsLessThan(TimeSpan.FromMinutes(5), (DateTime.Now - now).Duration(), "Sans horloge donnée : celle du poste.");
    }

    /// <summary>Un vrai coffre, et le module assemblé comme dans l'application.</summary>
    private sealed class SchemasTest : IDisposable
    {
        private readonly TestFolder _folder = new();
        private readonly TestApplication _test = new(FakeTime.AtLocal(2026, 10, 1, 9, 0));

        public SchemasTest()
        {
            Assert.IsNull(App.Vaults.Create(_folder.Vault).OpenError);
        }

        public KyfRevApplication App => _test.App;

        public string PathOf(string relative) => Path.GetFullPath(Path.Combine(_folder.Vault, relative));

        public SchemaUseCases UseCases() => new(App.Host);

        public ServiceProvider Services(out IReadOnlyList<IKyfRevModule> loaded)
        {
            var services = new ServiceCollection();
            services.AddSingleton(App.Host);
            loaded = Catalog.Register(services, App.Settings.Get().Value);
            return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        }

        public string Sheet(string title, string body)
        {
            var id = App.Sheets.Create(null, title, null).Value;
            var opened = App.Sheets.Open(id).Value;
            Assert.IsTrue(App.Editing.Save(id, body, opened.Fingerprint, 1).Succeeded);
            return PathOf(opened.Path);
        }

        public void Reopen() => Assert.IsNull(App.Vaults.Open(_folder.Vault).OpenError);

        public void Dispose()
        {
            _test.Dispose();
            _folder.Dispose();
        }
    }
}
