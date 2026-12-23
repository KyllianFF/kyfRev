using KyfRev.Domain.Calendar;
using KyfRev.Domain.Reviews;
using KyfRev.Infrastructure.Vault.Adapters;
using KyfRev.Infrastructure.Vault.Tests.Support;

namespace KyfRev.Infrastructure.Vault.Tests;

/// <summary>
/// Les adaptateurs des ports de l'application (<see cref="VaultStore"/>, <see cref="VaultAdapter"/>,
/// <see cref="BackupFiles"/>) : chaque opération atteint la session du coffre, avec les chemins
/// validés et les repères convertis.
/// </summary>
public abstract class VaultAdapterTests(StorageKind storage)
{
    protected static readonly Moment Now = new(new DateOnly(2026, 10, 1), new DateTimeOffset(2026, 10, 1, 12, 0, 0, TimeSpan.Zero));
    protected static readonly Moment Tomorrow = new(new DateOnly(2026, 10, 2), new DateTimeOffset(2026, 10, 2, 12, 0, 0, TimeSpan.Zero));
    private static readonly Anchor Passage = new("La prophase", "", " précède", 0, 11, ["Mitose"], 5, "sha256:aa");

    [TestMethod]
    public void The_store_opens_creates_and_compares_vault_folders()
    {
        using var folder = TemporaryVault.Empty(storage);
        var store = new VaultStore(storage: folder.Storage);
        using (var created = store.Initialize(folder.Root, Now))
        {
            Assert.AreEqual(folder.Root, created.Root);
            Assert.AreEqual(VaultErrorKind.AlreadyOpen, Assert.ThrowsExactly<VaultException>(() => store.Open(folder.Root, Now)).Kind);
        }
        using var opened = store.Open(folder.Root, Now);

        Assert.IsTrue(store.SameLocation(folder.Root, folder.Root + Path.DirectorySeparatorChar));
        Assert.IsFalse(store.SameLocation(folder.Root, folder.PathOf("fiches")));
        Assert.IsTrue(store.SameLocation(folder.PathOf("absent"), folder.PathOf("absent")));
        Assert.IsFalse(store.SameLocation(folder.PathOf("absent"), folder.Root));
        Assert.AreEqual(VaultErrorKind.FolderNotEmpty, Assert.ThrowsExactly<VaultException>(() => store.Initialize(folder.Root, Now)).Kind);
    }

    [TestMethod]
    public void A_definition_kept_to_its_sheet_says_so_in_its_file_only_then_and_keeps_it_when_edited()
    {
        using var folder = TemporaryVault.Empty();
        using var vault = new VaultStore().Initialize(folder.Root, Now);
        var id = vault.CreateSheet(null, "Mitose", "La prophase précède la métaphase.\n", Now);
        var definition = vault.CreateDefinition(id, Passage with { Exact = "prophase" }, new Definition("Prophase", "Première phase."), Now);
        var file = Directory.GetFiles(folder.PathOf(".suivi"), "*.json", SearchOption.AllDirectories)
            .Single(path => File.ReadAllText(path).Contains("\"terme\"", StringComparison.Ordinal));
        var written = File.ReadAllText(file);
        Assert.DoesNotContain("partout", written, "la 0.x n'a pas ce champ : il ne s'écrit que s'il vaut faux");
        Assert.IsTrue(vault.Definitions(Now.Day).Single().Everywhere);

        vault.MarkDefinitionEverywhere(definition, everywhere: false);
        vault.MarkDefinitionEverywhere(definition, everywhere: false);
        vault.ModifyDefinition(definition, new Definition("Prophase", "Condensation."), Now);

        Assert.Contains("\"partout\": false", File.ReadAllText(file));
        Assert.IsFalse(vault.Definitions(Now.Day).Single().Everywhere, "modifier la définition garde le choix");
        Assert.IsFalse(vault.OpenSheet(id, Now.Day).Annotations.Single().Definition!.Everywhere);

        vault.ModifyDefinition(definition, new Definition("Prophase", "Première phase."), Now);
        var edited = File.ReadAllText(file);
        vault.MarkDefinitionEverywhere(definition, everywhere: true);
        Assert.DoesNotContain("partout", File.ReadAllText(file));
        vault.MarkDefinitionEverywhere(definition, everywhere: false);
        Assert.AreEqual(edited, File.ReadAllText(file), "un choix d'affichage ne change ni la date ni l'historique");
        Assert.AreEqual(VaultErrorKind.NotADefinition, Assert.ThrowsExactly<VaultException>(() => vault.MarkDefinitionEverywhere(vault.CreateAnnotation(id, Passage, null, Now), everywhere: false)).Kind);

        // Créée ainsi d'emblée : une seule écriture, qu'un essai raté ne laisse pas à moitié faite.
        Assert.IsTrue(vault.IsReachable);
        var kept = vault.CreateDefinition(id, Passage with { Exact = "métaphase" }, new Definition("Métaphase", "Deuxième phase.") { Everywhere = false }, Now);
        Assert.IsFalse(vault.Definitions(Now.Day).Single(stored => stored.Id == kept).Everywhere);
    }

    [TestMethod]
    public void A_schema_is_archived_or_trashed_without_being_erased_and_comes_back()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, Now);
        var kept = vault.CreateSchema("{\"format\": 2, \"titre\": \"Gardé\"}");
        var schema = vault.CreateSchema("{\"format\": 2, \"titre\": \"Lycée\"}");
        vault.CreateSheet(null, "Citante", $"```reseau\nschema: {schema.Id}\n```\n", Now);
        Assert.IsEmpty(vault.SchemasAside());

        // Archivé : hors de la liste, mais la fiche qui l'insère le lit toujours, et il s'enregistre là où il est.
        vault.MoveSchema(schema.Id, SchemaPlace.Archived);
        Assert.AreEqual(kept.Id, vault.Schemas().Single().Id);
        var archived = vault.SchemasAside().Single();
        Assert.AreEqual((schema.Id, "Lycée", SchemaPlace.Archived, "Citante"), (archived.Id, archived.Title, archived.Place, archived.Sheets.Single().Title));
        Assert.AreEqual(schema.Text, vault.ReadSchema(schema.Id).Text);
        Assert.IsInstanceOfType<SheetSaved>(vault.SaveSchema(schema.Id, schema.Text.Replace("Lycée", "Collège", StringComparison.Ordinal), schema.Fingerprint));

        // « Supprimé » : à la corbeille, introuvable pour les fiches, et toujours sur le disque.
        vault.MoveSchema(schema.Id, SchemaPlace.Trash);
        Assert.AreEqual(SchemaPlace.Trash, vault.SchemasAside().Single().Place);
        Assert.AreEqual(VaultErrorKind.UnknownSchema, Assert.ThrowsExactly<VaultException>(() => vault.ReadSchema(schema.Id)).Kind);
        Assert.AreEqual("Collège", vault.SchemasAside().Single().Title);
        vault.MoveSchema(schema.Id, SchemaPlace.Trash);

        // Restauré : il revient dans la liste, tel qu'il était.
        vault.MoveSchema(schema.Id, SchemaPlace.Active);
        Assert.IsEmpty(vault.SchemasAside());
        Assert.HasCount(2, vault.Schemas());
        Assert.Contains("Collège", vault.ReadSchema(schema.Id).Text);

        Assert.AreEqual(VaultErrorKind.UnknownSchema, Assert.ThrowsExactly<VaultException>(() => vault.MoveSchema("s_" + new string('1', 26), SchemaPlace.Trash)).Kind);
        Assert.AreEqual(VaultErrorKind.UnknownSchema, Assert.ThrowsExactly<VaultException>(() => vault.MoveSchema("../fiches", SchemaPlace.Trash)).Kind);
    }

    [TestMethod]
    public void Schema_templates_are_kept_apart_from_the_schemas_and_put_aside_without_being_erased()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, Now);
        Assert.IsEmpty(vault.SchemaTemplates(), "Pas même le dossier.");
        var schema = vault.CreateSchema("{\"format\": 2, \"titre\": \"Lycée\"}");

        // Un modèle reçoit son identifiant ; les modèles se lisent par nom.
        var etage = vault.CreateSchemaTemplate("{\"format\": 2, \"titre\": \"étage type\", \"id\": \"s_ignore\"}");
        var bureau = vault.CreateSchemaTemplate("{\"format\": 3, \"titre\": \"Bureau\", \"description\": \"Box et postes\"}");
        StringAssert.StartsWith(etage.Id, "s_", StringComparison.Ordinal);
        StringAssert.Contains(etage.Text, $"\"id\": \"{etage.Id}\"", StringComparison.Ordinal);
        CollectionAssert.AreEqual(new[] { bureau.Id, etage.Id }, vault.SchemaTemplates().Select(template => template.Id).ToList());
        Assert.AreEqual(bureau, vault.SchemaTemplates()[0]);

        // Ce ne sont pas des schémas : ni dans la liste, ni à part, ni lisibles par une fiche.
        Assert.AreEqual(schema.Id, vault.Schemas().Single().Id);
        Assert.IsEmpty(vault.SchemasAside());
        Assert.AreEqual(VaultErrorKind.UnknownSchema, Assert.ThrowsExactly<VaultException>(() => vault.ReadSchema(etage.Id)).Kind);
        Assert.IsTrue(folder.Storage.FileExists(folder.PathOf($"schemas/modeles/{etage.Id}.json")));

        // Un fichier qui ne se lit pas comme un modèle n'est pas proposé.
        folder.Write("schemas/modeles/XXX.json", "{\"format\": 2}");
        folder.Write($"schemas/modeles/s_{new string('1', 26)}.json", "{ cassé");
        folder.Write($"schemas/modeles/s_{new string('2', 26)}.json", $"{{\"format\": 2, \"id\": \"s_{new string('3', 26)}\"}}");
        folder.WriteBytes($"schemas/modeles/s_{new string('4', 26)}.json", [0x7B, 0xE9, 0x7D]);
        Assert.HasCount(2, vault.SchemaTemplates());

        // Retiré : il n'est plus proposé, et son fichier est rangé à part.
        vault.SetSchemaTemplateAside(etage.Id);
        Assert.AreEqual(bureau.Id, vault.SchemaTemplates().Single().Id);
        Assert.IsTrue(folder.Storage.FileExists(folder.PathOf($"schemas/modeles/.supprimes/{etage.Id}.json")));
        Assert.AreEqual(VaultErrorKind.UnknownSchema, Assert.ThrowsExactly<VaultException>(() => vault.SetSchemaTemplateAside(etage.Id)).Kind);
        Assert.AreEqual(VaultErrorKind.UnknownSchema, Assert.ThrowsExactly<VaultException>(() => vault.SetSchemaTemplateAside("../fiches")).Kind);
        Assert.AreEqual(VaultErrorKind.UnknownSchema, Assert.ThrowsExactly<VaultException>(() => vault.SetSchemaTemplateAside(schema.Id)).Kind, "Un schéma n'est pas un modèle.");
        Assert.ThrowsExactly<ArgumentNullException>(() => vault.SetSchemaTemplateAside(null!));

        // Un texte qui n'est pas un schéma est refusé, sans rien écrire.
        Assert.AreEqual(VaultErrorKind.InvalidSchema, Assert.ThrowsExactly<VaultException>(() => vault.CreateSchemaTemplate("[]")).Kind);
        Assert.AreEqual(VaultErrorKind.InvalidSchema, Assert.ThrowsExactly<VaultException>(() => vault.CreateSchemaTemplate("{\"format\": 9}")).Kind);
        Assert.AreEqual(bureau.Id, vault.SchemaTemplates().Single().Id);
    }

    [TestMethod]
    public void Schema_images_are_kept_as_plain_files_of_their_folder_and_only_images_without_script_enter()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, Now);
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2];
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0];

        // Une image entre sous un nom simple ; une autre du même nom prend un numéro, rien n'est remplacé.
        Assert.AreEqual("plan-rdc.png", vault.AddSchemaImage("Plan RDC.png", png));
        Assert.AreEqual("plan-rdc~2.png", vault.AddSchemaImage("plan rdc.PNG", png));
        Assert.AreEqual("plan-rdc.jpg", vault.AddSchemaImage("Plan RDC.png", jpeg), "L'extension vient du contenu.");
        Assert.AreEqual("image.png", vault.AddSchemaImage("  ", png));
        Assert.IsTrue(folder.Storage.FileExists(folder.PathOf("schemas/images/plan-rdc.png")));
        var (type, bytes) = vault.ReadSchemaImage("plan-rdc~2.png");
        Assert.AreEqual("image/png", type);
        CollectionAssert.AreEqual(png, bytes);
        Assert.AreEqual("image/jpeg", vault.ReadSchemaImage("plan-rdc.jpg").Type);
        Assert.IsEmpty(vault.Schemas(), "Une image n'est pas un schéma.");

        // Un SVG sans script entre ; avec un script, un gestionnaire ou un objet étranger, non.
        Assert.AreEqual("logo.svg", vault.AddSchemaImage("logo.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\"/>"u8.ToArray()));
        Assert.AreEqual("image/svg+xml", vault.ReadSchemaImage("logo.svg").Type);
        foreach (var piege in new[] { "<svg><script/></svg>", "<svg onclick=\"x\"/>", "<svg><iframe/></svg>", "<svg><embed/></svg>", "<svg><object/></svg>", "pas du tout une image" })
        {
            Assert.AreEqual(VaultErrorKind.InvalidSchema, Assert.ThrowsExactly<VaultException>(() => vault.AddSchemaImage("piege.svg", System.Text.Encoding.UTF8.GetBytes(piege))).Kind, piege);
        }
        Assert.AreEqual(VaultErrorKind.InvalidSchema, Assert.ThrowsExactly<VaultException>(() => vault.AddSchemaImage("vide.png", [])).Kind);
        Assert.AreEqual(VaultErrorKind.InvalidSchema, Assert.ThrowsExactly<VaultException>(() => vault.AddSchemaImage("binaire.svg", [0x3C, 0xE9])).Kind);
        Assert.ThrowsExactly<ArgumentNullException>(() => vault.AddSchemaImage("x.png", null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => vault.ReadSchemaImage(null!));

        // Relire : un nom simple, un fichier qui existe et qui est bien une image.
        Assert.AreEqual(VaultErrorKind.InvalidPath, Assert.ThrowsExactly<VaultException>(() => vault.ReadSchemaImage("../coffre.json")).Kind);
        Assert.AreEqual(VaultErrorKind.InvalidPath, Assert.ThrowsExactly<VaultException>(() => vault.ReadSchemaImage("absente.png")).Kind);
        folder.WriteBytes("schemas/images/abimee.png", [1, 2, 3]);
        Assert.AreEqual(VaultErrorKind.InvalidSchema, Assert.ThrowsExactly<VaultException>(() => vault.ReadSchemaImage("abimee.png")).Kind);

        // Une image choisie, et un fichier Visio : lus hors du coffre, vérifiés, rien n'est écrit.
        var outside = Path.Combine(Path.GetTempPath(), "kyfrev-images-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outside);
        try
        {
            var image = Path.Combine(outside, "plan.png");
            File.WriteAllBytes(image, png);
            CollectionAssert.AreEqual(png, vault.ReadImageToAdd(image));
            var visio = Path.Combine(outside, "plan.vsdx");
            File.WriteAllBytes(visio, [0x50, 0x4B, 0x03, 0x04]);
            CollectionAssert.AreEqual(new byte[] { 0x50, 0x4B, 0x03, 0x04 }, vault.ReadVisioToImport(visio));
            Assert.AreEqual(VaultErrorKind.InvalidPath, Assert.ThrowsExactly<VaultException>(() => vault.ReadImageToAdd(Path.Combine(outside, "plan.bmp"))).Kind);
            Assert.ThrowsExactly<VaultException>(() => vault.ReadImageToAdd(Path.Combine(outside, "absente.png")));
            Assert.ThrowsExactly<VaultException>(() => vault.ReadVisioToImport(Path.Combine(outside, "absent.vsdx")));
            Assert.ThrowsExactly<ArgumentNullException>(() => vault.ReadImageToAdd(null!));
            Assert.ThrowsExactly<ArgumentNullException>(() => vault.ReadVisioToImport(null!));
        }
        finally
        {
            Directory.Delete(outside, recursive: true);
        }
    }

    [TestMethod]
    public void Configurations_join_a_device_as_dated_text_files_and_none_is_ever_replaced()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, Now);
        var schema = vault.CreateSchema("{\"format\": 2, \"titre\": \"Lycée\"}");
        Assert.IsEmpty(vault.SchemaConfigs(schema.Id, "d_sw2"), "Pas même le dossier.");

        // Deux configurations le même jour, une troisième à la même seconde : rien n'est remplacé, la plus récente vient d'abord.
        var morning = new DateTime(2026, 11, 14, 10, 15, 0);
        var afternoon = new DateTime(2026, 11, 28, 14, 2, 0);
        var pasted = vault.AttachSchemaConfig(schema.Id, "d_sw2", "Running config", "collee", "hostname SW\n", morning);
        var imported = vault.AttachSchemaConfig(schema.Id, "d_sw2", "running-config", "importee", "hostname SW-Etage2\n", afternoon);
        var again = vault.AttachSchemaConfig(schema.Id, "d_sw2", "running-config", "importee", "hostname SW-Etage2\nend\n", afternoon);
        Assert.AreEqual(new SchemaConfig("2026-11-14-101500-collee-running-config.txt", "running-config", "collee", morning), pasted);
        Assert.AreEqual("2026-11-28-140200-importee-running-config.txt", imported.Name);
        Assert.AreEqual("2026-11-28-140200-importee-running-config~2.txt", again.Name);
        CollectionAssert.AreEqual(new[] { again.Name, imported.Name, pasted.Name }, vault.SchemaConfigs(schema.Id, "d_sw2").Select(config => config.Name).ToList());
        Assert.AreEqual("hostname SW-Etage2\n", vault.ReadSchemaConfig(schema.Id, "d_sw2", imported.Name));
        Assert.IsTrue(folder.Storage.FileExists(folder.PathOf($"schemas/configs/{schema.Id}/d_sw2/{imported.Name}")));
        Assert.HasCount(1, vault.Schemas(), "Une configuration n'est pas un schéma.");

        // Un nom sans rien de lisible devient « configuration » ; un fichier d'un autre nom n'en est pas une.
        Assert.AreEqual("configuration", vault.AttachSchemaConfig(schema.Id, "d_ap", "  ¿?  ", "jointe", "x", morning).Label);
        Assert.AreEqual("eleve-etage-2", VaultSession.Slug("Élève étage 2"));
        Assert.HasCount(40, VaultSession.Slug(new string('a', 60)));
        folder.Write($"schemas/configs/{schema.Id}/d_ap/notes.txt", "à part");
        Assert.HasCount(1, vault.SchemaConfigs(schema.Id, "d_ap"));

        // Ce qui ne se joint pas, ou ne se lit pas, est refusé sans rien écrire.
        Assert.AreEqual(VaultErrorKind.InvalidPath, Assert.ThrowsExactly<VaultException>(() => vault.AttachSchemaConfig(schema.Id, "d_sw2", "x", "volee", "x", morning)).Kind);
        Assert.AreEqual(VaultErrorKind.InvalidSchema, Assert.ThrowsExactly<VaultException>(() => vault.AttachSchemaConfig(schema.Id, "d_sw2", "x", "collee", "", morning)).Kind);
        Assert.AreEqual(VaultErrorKind.InvalidSchema, Assert.ThrowsExactly<VaultException>(() => vault.AttachSchemaConfig(schema.Id, "d_sw2", "x", "collee", new string('a', VaultSession.MaxConfigBytes + 1), morning)).Kind);
        Assert.AreEqual(VaultErrorKind.InvalidPath, Assert.ThrowsExactly<VaultException>(() => vault.SchemaConfigs(schema.Id, "../fiches")).Kind);
        Assert.AreEqual(VaultErrorKind.UnknownSchema, Assert.ThrowsExactly<VaultException>(() => vault.SchemaConfigs("s_court", "d_sw2")).Kind);
        Assert.AreEqual(VaultErrorKind.InvalidPath, Assert.ThrowsExactly<VaultException>(() => vault.ReadSchemaConfig(schema.Id, "d_sw2", "../../x.txt")).Kind);
        Assert.AreEqual(VaultErrorKind.InvalidPath, Assert.ThrowsExactly<VaultException>(() => vault.ReadSchemaConfig(schema.Id, "d_sw2", "2026-01-01-000000-jointe-absente.txt")).Kind);
        folder.WriteBytes($"schemas/configs/{schema.Id}/d_sw2/2026-01-01-000000-jointe-binaire.txt", [0x7B, 0xE9, 0x7D]);
        Assert.AreEqual(VaultErrorKind.InvalidSchema, Assert.ThrowsExactly<VaultException>(() => vault.ReadSchemaConfig(schema.Id, "d_sw2", "2026-01-01-000000-jointe-binaire.txt")).Kind);
        Assert.ThrowsExactly<ArgumentNullException>(() => vault.ReadSchemaConfig(schema.Id, "d_sw2", null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => vault.AttachSchemaConfig(schema.Id, "d_sw2", "x", "collee", null!, morning));
        Assert.ThrowsExactly<ArgumentNullException>(() => vault.SchemaConfigs(null!, "d_sw2"));
        Assert.ThrowsExactly<ArgumentNullException>(() => vault.SchemaConfigs(schema.Id, null!));
        Assert.HasCount(4, vault.SchemaConfigs(schema.Id, "d_sw2"));
    }

    [TestMethod]
    public void A_text_file_is_read_to_be_joined_and_nothing_else()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, Now);
        var outside = Path.Combine(Path.GetTempPath(), "kyfrev-configs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outside);
        try
        {
            var file = Path.Combine(outside, "SW-Etage2.cfg");
            File.WriteAllText(file, "﻿hostname SW-Etage2\n");
            Assert.AreEqual("hostname SW-Etage2\n", vault.ReadConfigToAttach(file));
            Assert.AreEqual(VaultErrorKind.InvalidPath, Assert.ThrowsExactly<VaultException>(() => vault.ReadConfigToAttach(Path.Combine(outside, "image.png"))).Kind);
            Assert.AreEqual(VaultErrorKind.Io, Assert.ThrowsExactly<VaultException>(() => vault.ReadConfigToAttach(Path.Combine(outside, "absent.txt"))).Kind);
            Assert.ThrowsExactly<ArgumentNullException>(() => vault.ReadConfigToAttach(null!));
            File.WriteAllBytes(file, [0x7B, 0xE9, 0x7D]);
            Assert.AreEqual(VaultErrorKind.InvalidSchema, Assert.ThrowsExactly<VaultException>(() => vault.ReadConfigToAttach(file)).Kind);
            File.WriteAllBytes(file, new byte[VaultSession.MaxConfigBytes + 1]);
            Assert.AreEqual(VaultErrorKind.InvalidSchema, Assert.ThrowsExactly<VaultException>(() => vault.ReadConfigToAttach(file)).Kind);
        }
        finally
        {
            Directory.Delete(outside, recursive: true);
        }
    }

    [TestMethod]
    public void A_technical_dossier_goes_outside_the_vault_as_a_page_or_a_new_folder()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, Now);
        var outside = Path.Combine(Path.GetTempPath(), "kyfrev-dossier-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outside);
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 7];
        try
        {
            var page = vault.ExportSchemaPage(outside, "Lycée : dossier", "<p>x</p>"u8);
            Assert.AreEqual("Lycée - dossier.html", Path.GetFileName(page));
            Assert.AreEqual(VaultErrorKind.InvalidSchema, Assert.ThrowsExactly<VaultException>(() => vault.ExportSchemaPage(outside, "x", [])).Kind);
            Assert.AreEqual(VaultErrorKind.ExportInsideVault, Assert.ThrowsExactly<VaultException>(() => vault.ExportSchemaPage(folder.Root, "x", "<p>x</p>"u8)).Kind);

            var made = vault.ExportSchemaDossier(outside, "Lycée", "# Lycée\n", [new("images/schema-1.png", png)]);
            Assert.AreEqual("# Lycée\n", File.ReadAllText(Path.Combine(made, "Lycée.md")));
            CollectionAssert.AreEqual(png, File.ReadAllBytes(Path.Combine(made, "images", "schema-1.png")));
            Assert.AreEqual(Path.Combine(outside, "Lycée (2)"), vault.ExportSchemaDossier(outside, "Lycée", "# Lycée\n", []));
            Assert.AreEqual(VaultErrorKind.InvalidPath, Assert.ThrowsExactly<VaultException>(() => vault.ExportSchemaDossier(outside, "x", "# x\n", [new(null!, png)])).Kind);
            Assert.AreEqual(VaultErrorKind.InvalidSchema, Assert.ThrowsExactly<VaultException>(() => vault.ExportSchemaDossier(outside, "x", "# x\n", [new("images/schema-1.png", [1])])).Kind);
            Assert.AreEqual(VaultErrorKind.InvalidSchema, Assert.ThrowsExactly<VaultException>(() => vault.ExportSchemaDossier(outside, "x", "", [])).Kind);
            Assert.AreEqual(VaultErrorKind.ExportInsideVault, Assert.ThrowsExactly<VaultException>(() => vault.ExportSchemaDossier(folder.Root, "x", "# x\n", [])).Kind);

            // Cent noms pris, puis mille : aucun dossier n'est remplacé, l'écriture est refusée.
            for (var number = 1; number < 1000; number++)
            {
                Directory.CreateDirectory(Path.Combine(outside, number == 1 ? "Plein" : $"Plein ({number})"));
            }
            Assert.AreEqual(VaultErrorKind.AlreadyExists, Assert.ThrowsExactly<VaultException>(() => vault.ExportSchemaDossier(outside, "Plein", "# x\n", [])).Kind);
        }
        finally
        {
            Directory.Delete(outside, recursive: true);
        }
    }

    [TestMethod]
    public void Schemas_reach_the_session_and_a_conflict_says_what_the_disk_holds()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, Now);
        Assert.IsEmpty(vault.Schemas());

        var created = vault.CreateSchema("{\"format\": 2, \"titre\": \"Réseau\", \"equipements\": [{}, {}]}");
        var other = vault.DuplicateSchema(created.Id);
        vault.CreateSheet(null, "Citante", $"```reseau\nschema: {created.Id}\n```\n", Now);
        vault.CreateSheet(null, "Trompeuse", "schema: pas_un_identifiant\n", Now);
        var saved = (SheetSaved)vault.SaveSchema(other.Id, other.Text, other.Fingerprint);

        Assert.AreEqual(saved.Fingerprint, vault.ReadSchema(other.Id).Fingerprint);
        var summaries = vault.Schemas();
        Assert.HasCount(2, summaries);
        var cited = summaries.Single(summary => summary.Id == created.Id);
        Assert.AreEqual("Réseau", cited.Title);
        Assert.AreEqual(2, cited.Devices);
        Assert.AreEqual("Citante", cited.Sheets.Single().Title);
        Assert.IsEmpty(summaries.Single(summary => summary.Id == other.Id).Sheets);

        var changed = created.Text.Replace("Réseau", "Lycée", StringComparison.Ordinal);
        vault.SaveSchema(created.Id, changed, created.Fingerprint);
        var conflict = (SaveConflict)vault.SaveSchema(created.Id, created.Text, created.Fingerprint);
        Assert.AreEqual(changed, conflict.DiskBody);

        folder.Write("schemas/XXX.json", "{}");
        folder.Write($"schemas/s_{new string('1', 26)}.json", "{ cassé");
        Assert.HasCount(2, vault.Schemas(), "Un fichier illisible ne casse pas la liste.");

        var outside = Path.Combine(Path.GetTempPath(), "kyfrev-schemas-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outside);
        try
        {
            var written = vault.ExportSchema(outside, "   ", "svg", [1]);
            Assert.AreEqual(".svg", Path.GetExtension(written));
            Assert.AreEqual(VaultErrorKind.InvalidPath, Assert.ThrowsExactly<VaultException>(() => vault.ExportSchema(outside, "n", "exe", [1])).Kind);
            var library = vault.ExportSchema(outside, "Icônes kyfRev", "xml", [1]);
            Assert.AreEqual("Icônes kyfRev.xml", Path.GetFileName(library), "La bibliothèque d'icônes pour draw.io sort en .xml, sous son nom.");
            var again = vault.ExportSchema(outside, "Icônes kyfRev", "xml", [2]);
            Assert.AreNotEqual(library, again, "Une deuxième bibliothèque n'écrase pas la première.");
            Assert.AreEqual("SW 1.txt", Path.GetFileName(vault.ExportSchema(outside, "SW 1", "txt", [1])), "Le squelette d'une configuration sort en .txt (59B).");
            CollectionAssert.AreEqual(new byte[] { 1 }, File.ReadAllBytes(library));
            Assert.AreEqual(VaultErrorKind.InvalidSchema, Assert.ThrowsExactly<VaultException>(() => vault.ExportSchema(outside, "n", "png", new byte[(32 * 1024 * 1024) + 1])).Kind);
            Assert.ThrowsExactly<ArgumentNullException>(() => vault.ExportSchema(outside, null!, "png", [1]));

            var file = Path.Combine(outside, "import.json");
            File.WriteAllText(file, "{}");
            Assert.AreEqual("{}", vault.ReadSchemaToImport(file));
            Assert.AreEqual(VaultErrorKind.InvalidPath, Assert.ThrowsExactly<VaultException>(() => vault.ReadSchemaToImport(Path.Combine(outside, "import.txt"))).Kind);
            Assert.AreEqual(VaultErrorKind.Io, Assert.ThrowsExactly<VaultException>(() => vault.ReadSchemaToImport(Path.Combine(outside, "absent.json"))).Kind);
            Assert.ThrowsExactly<ArgumentNullException>(() => vault.ReadSchemaToImport(null!));
            File.WriteAllBytes(file, [0x7B, 0xE9, 0x7D]);
            Assert.AreEqual(VaultErrorKind.InvalidSchema, Assert.ThrowsExactly<VaultException>(() => vault.ReadSchemaToImport(file)).Kind);
            File.WriteAllBytes(file, new byte[VaultSession.MaxSchemaBytes + 1]);
            Assert.AreEqual(VaultErrorKind.InvalidSchema, Assert.ThrowsExactly<VaultException>(() => vault.ReadSchemaToImport(file)).Kind);
        }
        finally
        {
            Directory.Delete(outside, recursive: true);
        }
    }

    [TestMethod]
    public void Sheets_editing_folders_and_trash_reach_the_session()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, Now);
        var id = vault.CreateSheet("Biologie", "Mitose", vault.TemplateBody("Cours", "Mitose", "Biologie", Now.Day), Now);

        var sheet = vault.OpenSheet(id, Now.Day);
        Assert.AreEqual(("fiches/Biologie/Mitose.md", "Biologie", Now.Day), (sheet.Path, sheet.Folder, sheet.CreatedOn));
        Assert.AreEqual(id, vault.SheetIdAt("fiches/Biologie/Mitose.md"));
        Assert.IsNull(vault.SheetIdAt("fiches/Absente.md"));
        vault.ChangeTitle(id, "Mitose cellulaire", Now);
        Assert.AreEqual("bio", vault.SetTags(id, ["bio"], Now).Single());
        vault.MoveSheet(id, null, Now);
        Assert.AreEqual(string.Empty, vault.OpenSheet(id, Now.Day).Folder);

        Assert.IsInstanceOfType<SheetSaved>(vault.SaveBody(id, "Corps.\n", vault.OpenSheet(id, Now.Day).Fingerprint, 1, Now));
        vault.KeepAsVersion(id, "Brouillon.\n", Now);
        var version = vault.Versions(id)[0].Name;
        var fingerprint = vault.OpenSheet(id, Now.Day).Fingerprint;
        vault.KeepApart(id, "En attente.\n", "sha256:aa", Now);
        Assert.IsTrue(vault.HoldsKept(id, "En attente.\n", "sha256:aa"));
        Assert.AreEqual(("En attente.\n", true), (vault.KeptToChoose().Single().Body, vault.OpenSheet(id, Now.Day).Kept!.SheetChanged));
        vault.ForgetKept(id);
        vault.KeepApart(id, "Écarté.\n", fingerprint, Now);
        vault.SetKeptAside(id, "Écarté.\n", Now);
        Assert.IsEmpty(vault.ReturnKept(Now).Saved);
        Assert.IsNotNull(vault.ReadVersion(id, version));
        Assert.IsInstanceOfType<SheetSaved>(vault.RestoreVersion(id, version, vault.OpenSheet(id, Now.Day).Fingerprint, Now));
        Assert.Contains("carte.png", vault.AddResource(id, "carte.png", [1, 2]));

        Assert.AreEqual("Physique", vault.CreateFolder("Physique"));
        Assert.AreEqual("Sciences", vault.MoveFolder("Physique", "Sciences", Now));
        CollectionAssert.Contains(vault.Folders().ToList(), "Sciences");
        vault.TrashSheet(id, Now);
        Assert.AreEqual(id, vault.TrashedSheets().Single().Id);
        vault.RestoreSheet(id, Now);
        vault.CreateSheet("Vieux", "Ancienne", string.Empty, Now);
        Assert.AreEqual(1, vault.TrashFolder("Vieux", Now));
        vault.CreateSheet("Encore", "Ancienne", string.Empty, Now);
        Assert.AreEqual(1, vault.PurgeFolder("Encore", Now));
        var effacee = vault.CreateSheet(null, "Effacée", string.Empty, Now);
        vault.TrashSheet(effacee, Now);
        vault.PurgeSheet(effacee);
        Assert.IsFalse(vault.TrashedSheets().Any(sheet => sheet.Id == effacee));

        folder.Write("fiches/Libre.md", "---\ncreee: pas une date\n---\nTexte.\n");
        var tracked = vault.TrackFile("fiches/Libre.md", Now);
        Assert.IsNull(vault.OpenSheet(tracked, Now.Day).CreatedOn);
        Assert.AreEqual(VaultErrorKind.InvalidPath, Assert.ThrowsExactly<VaultException>(() => vault.TrackFile("../hors.md", Now)).Kind);
        Assert.AreEqual("Mon modèle", vault.SaveAsTemplate(id, "Mon modèle"));
        Assert.IsTrue(vault.Templates().Any(t => t.Name == "Mon modèle"));
    }

    [TestMethod]
    public void A_forgotten_review_is_written_read_back_and_steps_back()
    {
        using var folder = TemporaryVault.Empty(storage);
        var store = new VaultStore(storage: folder.Storage);
        string id;
        var third = new Moment(new DateOnly(2026, 10, 5), new DateTimeOffset(2026, 10, 5, 12, 0, 0, TimeSpan.Zero));
        using (var vault = store.Initialize(folder.Root, Now))
        {
            id = vault.CreateSheet(null, "Mitose", "La prophase précède la métaphase.\n", Now);
            vault.ValidateReview(ItemKind.Sheet, id, Tomorrow);
            Assert.AreEqual(new NextStepScheduled("J1", new DateOnly(2026, 10, 6)), vault.ValidateReview(ItemKind.Sheet, id, third, recall: ReviewRecall.Forgotten));
        }

        using var reopened = store.Open(folder.Root, third);
        var state = reopened.ReviewStateOf(ItemKind.Sheet, id, third.Day);
        Assert.AreEqual("J1", state.Step);
        Assert.IsTrue(state.ReviewedToday);
        // La frise : J0 fait, J1 de nouveau à faire, bien qu'il ait déjà été validé une fois.
        Assert.AreEqual("J0 fait, J1 à faire, J3 à faire", string.Join(", ", state.Steps.Take(3).Select(step => $"{step.Label} {(step.DoneOn is null ? "à faire" : "fait")}")));
        var statistics = reopened.Statistics(third.Day);
        Assert.AreEqual((2, 1), (statistics.Reviews, statistics.Forgotten));
    }

    [TestMethod]
    public void Smoothing_is_off_by_default_written_only_when_on_and_picks_a_lighter_day()
    {
        using var folder = TemporaryVault.Empty(storage);
        var store = new VaultStore(storage: folder.Storage);
        var day = new DateOnly(2026, 10, 1);
        Moment On(int offset) => new(day.AddDays(offset), new DateTimeOffset(2026, 10, 1, 12, 0, 0, TimeSpan.Zero).AddDays(offset));
        string first;
        string second;
        using (var vault = store.Initialize(folder.Root, Now))
        {
            Assert.IsFalse(vault.Preferences.SmoothDueDates);
            first = vault.CreateSheet(null, "Une", "Texte.\n", Now);
            second = vault.CreateSheet(null, "Deux", "Texte.\n", Now);
            // J1 le 2, J3 le 5 : J7 tombe exactement le 12 pour les deux, sans lissage.
            foreach (var id in new[] { first, second })
            {
                vault.ValidateReview(ItemKind.Sheet, id, On(1));
            }
            vault.ValidateReview(ItemKind.Sheet, first, On(4));
            Assert.AreEqual(day.AddDays(11), vault.ReviewStateOf(ItemKind.Sheet, first, On(4).Day).DueDate);

            vault.ChangePreferences(vault.Preferences with { SmoothDueDates = true });
            // Le 12 est déjà pris par la première : la seconde se pose la veille.
            vault.ValidateReview(ItemKind.Sheet, second, On(4));
            Assert.AreEqual(day.AddDays(10), vault.ReviewStateOf(ItemKind.Sheet, second, On(4).Day).DueDate);
        }

        using var reopened = store.Open(folder.Root, On(4));
        Assert.IsTrue(reopened.Preferences.SmoothDueDates, "le réglage est relu");
        reopened.ChangePreferences(reopened.Preferences with { SmoothDueDates = false });
        Assert.IsFalse(reopened.Preferences.SmoothDueDates);
    }

    [TestMethod]
    public void A_suspended_item_leaves_the_day_and_the_load_and_comes_back_when_resumed()
    {
        using var folder = TemporaryVault.Empty(storage);
        var store = new VaultStore(storage: folder.Storage);
        string kept;
        string paused;
        using (var vault = store.Initialize(folder.Root, Now))
        {
            kept = vault.CreateSheet(null, "Gardée", "Texte.\n", Now);
            paused = vault.CreateSheet(null, "Suspendue", "Texte.\n", Now);
            vault.Suspend(ItemKind.Sheet, paused, Now);
            Assert.AreEqual(VaultErrorKind.Tracking, Assert.ThrowsExactly<VaultException>(() => vault.ValidateReview(ItemKind.Sheet, paused, Tomorrow)).Kind);
        }

        using var reopened = store.Open(folder.Root, Tomorrow);
        Assert.AreEqual(Now.Day, reopened.ReviewStateOf(ItemKind.Sheet, paused, Tomorrow.Day).SuspendedOn, "la suspension est relue");
        var dashboard = reopened.Dashboard(Tomorrow.Day);
        Assert.AreEqual(kept, dashboard.Today.Single().Id);
        Assert.AreEqual(paused, dashboard.Suspended.Single().Id);
        Assert.IsFalse(dashboard.Workload.SelectMany(day => day.Due).Any(item => item.Id == paused));
        Assert.AreEqual(new SpreadPlan(1, 0, null), reopened.SpreadDueDates(new SpreadRequest(1), Tomorrow, apply: false), "elle ne compte pas dans un étalement");

        reopened.ResumeReview(ItemKind.Sheet, paused);
        var resumed = reopened.Dashboard(Tomorrow.Day);
        Assert.IsEmpty(resumed.Suspended);
        Assert.HasCount(2, resumed.Today);
        Assert.IsNull(reopened.ReviewStateOf(ItemKind.Sheet, paused, Tomorrow.Day).SuspendedOn);
    }

    [TestMethod]
    public void A_note_stays_out_of_the_reviews_until_it_is_put_in_review()
    {
        using var folder = TemporaryVault.Empty(storage);
        var store = new VaultStore(storage: folder.Storage);
        string kept;
        string note;
        using (var vault = store.Initialize(folder.Root, Now))
        {
            kept = vault.CreateSheet(null, "Leçon", "Texte.\n", Now);
            note = vault.CreateSheet("Projet", "Idées", "Texte.\n", Now);
            vault.MakeNote(note, Now);
            Assert.AreEqual(VaultErrorKind.Tracking, Assert.ThrowsExactly<VaultException>(() => vault.ValidateReview(ItemKind.Sheet, note, Tomorrow)).Kind);
            Assert.AreEqual(VaultErrorKind.Tracking, Assert.ThrowsExactly<VaultException>(() => vault.MakeNote(note, Tomorrow)).Kind);
        }
        StringAssert.Contains(folder.ReadText($".suivi/fiches/{note}.json"), "\"horsRevision\": true", StringComparison.Ordinal);
        Assert.IsFalse(folder.ReadText($".suivi/fiches/{kept}.json").Contains("horsRevision", StringComparison.Ordinal), "rien n'est écrit pour une fiche ordinaire");

        using var reopened = store.Open(folder.Root, Tomorrow);
        Assert.IsTrue(reopened.ReviewStateOf(ItemKind.Sheet, note, Tomorrow.Day).IsNote, "la note est relue");
        var dashboard = reopened.Dashboard(Tomorrow.Day);
        Assert.AreEqual(kept, dashboard.Today.Single().Id);
        Assert.IsEmpty(dashboard.Suspended, "une note n'attend pas d'être reprise");
        Assert.IsFalse(dashboard.Workload.SelectMany(day => day.Due).Any(item => item.Id == note));
        var listed = reopened.SheetList();
        Assert.IsTrue(listed.Single(sheet => sheet.Id == note).IsNote);
        Assert.IsFalse(listed.Single(sheet => sheet.Id == kept).IsNote);

        // Jamais révisée : elle part de J0 le jour où on la met en révision.
        reopened.PutInReview(note, Tomorrow);
        var state = reopened.ReviewStateOf(ItemKind.Sheet, note, Tomorrow.Day);
        Assert.IsFalse(state.IsNote);
        Assert.IsNull(state.SuspendedOn);
        Assert.IsTrue(state.StartedToday);
        Assert.AreEqual(("J1", Tomorrow.Day.AddDays(1)), (state.Step, state.DueDate));
        Assert.IsFalse(folder.ReadText($".suivi/fiches/{note}.json").Contains("horsRevision", StringComparison.Ordinal));
        Assert.AreEqual(VaultErrorKind.Tracking, Assert.ThrowsExactly<VaultException>(() => reopened.PutInReview(note, Tomorrow)).Kind);
    }

    [TestMethod]
    public void Conflict_copies_left_by_a_sync_tool_are_reported_by_their_name()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, Now);
        var id = vault.CreateSheet("Biologie", "Mitose", "Texte.\n", Now);
        vault.CreateSheet(null, "Mitose", "Autre.\n", Now);
        Assert.IsEmpty(vault.HealthDetails().ConflictCopies, "« Mitose (2).md » est un nom que kyfRev donne lui-même");
        var before = vault.HealthDetails().Problems;

        // Ce que chaque outil pose à côté du fichier d'origine.
        folder.Write("fiches/Biologie/Mitose (conflicted copy 2026-11-10).md", "Dropbox.\n");
        folder.Write("fiches/Biologie/Mitose (Copie en conflit de PORTABLE 2026-11-10).md", "Dropbox, en français.\n");
        folder.Write("fiches/Mitose.sync-conflict-20261110-101500-ABCDEFG.md", "Syncthing.\n");
        folder.Write($".suivi/fiches/{id}-PORTABLE.json", "{}");
        folder.Write($".suivi/annotations/{id} (conflicted copy).json", "{}");
        folder.Write(".suivi/coffre (conflicted copy 2026-11-10).json", "{}");
        // Ce qui n'en est pas : un titre qui parle de conflit sans la marque, et ce que kyfRev garde exprès.
        folder.Write("fiches/Histoire/Le conflit israélo-arabe.md", "Une fiche.\n");
        folder.Write($".suivi/versions/{id}/2026-11-10 (conflicted copy).md", "Une version.\n");

        var report = vault.HealthDetails();

        Assert.AreEqual(
            string.Join('\n',
                ".suivi/annotations/" + id + " (conflicted copy).json",
                ".suivi/coffre (conflicted copy 2026-11-10).json",
                ".suivi/fiches/" + id + "-PORTABLE.json",
                "fiches/Biologie/Mitose (Copie en conflit de PORTABLE 2026-11-10).md",
                "fiches/Biologie/Mitose (conflicted copy 2026-11-10).md",
                "fiches/Mitose.sync-conflict-20261110-101500-ABCDEFG.md"),
            string.Join('\n', report.ConflictCopies));
        Assert.AreEqual(6, report.Problems - before, "elles comptent parmi les problèmes");
    }

    [TestMethod]
    public void A_quick_note_goes_to_a_suspended_inbox_created_once()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, Now);

        var inbox = vault.CaptureToInbox("  Revoir la\tprophase\n et la métaphase  ", Now);

        var opened = vault.OpenSheet(inbox, Now.Day);
        Assert.AreEqual((VaultSession.InboxTitle, string.Empty), (opened.Title, opened.Folder));
        Assert.AreEqual("- 2026-10-01 : Revoir la prophase et la métaphase\n", opened.Body, "sur une ligne, datée");
        Assert.AreEqual(Now.Day, opened.Review.SuspendedOn, "un bloc-notes à trier, pas une leçon à réviser");
        Assert.IsTrue(opened.Review.IsNote, "c'est une note : elle n'attend pas parmi les fiches suspendues");
        Assert.IsEmpty(vault.Dashboard(Tomorrow.Day).Suspended);
        Assert.IsEmpty(vault.Dashboard(Tomorrow.Day).Today);

        Assert.AreEqual(inbox, vault.CaptureToInbox("Seconde idée", Tomorrow), "la même fiche, pas une autre");
        Assert.AreEqual("- 2026-10-01 : Revoir la prophase et la métaphase\n- 2026-10-02 : Seconde idée\n", vault.OpenSheet(inbox, Tomorrow.Day).Body);
        Assert.AreEqual(1, vault.SheetList().Count);

        // Reprise par l'utilisateur, elle reste reprise ; et ce qu'il y a écrit reste.
        vault.ResumeReview(ItemKind.Sheet, inbox);
        vault.CaptureToInbox("Troisième", Tomorrow);
        Assert.IsNull(vault.OpenSheet(inbox, Tomorrow.Day).Review.SuspendedOn);
        StringAssert.EndsWith(vault.OpenSheet(inbox, Tomorrow.Day).Body, "- 2026-10-02 : Seconde idée\n- 2026-10-02 : Troisième\n", StringComparison.Ordinal);

        Assert.AreEqual(VaultErrorKind.InvalidSettings, Assert.ThrowsExactly<VaultException>(() => vault.CaptureToInbox("  \n ", Now)).Kind);
        Assert.AreEqual(VaultErrorKind.InvalidSettings, Assert.ThrowsExactly<VaultException>(() => vault.CaptureToInbox(new string('x', VaultSession.MaxCaptureLength + 1), Now)).Kind);
    }

    [TestMethod]
    public void Passages_and_definitions_go_to_anki_with_their_identifier()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var outside = TemporaryVault.Empty();
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, Now);
        var id = vault.CreateSheet(null, "Mitose <1>", "La prophase précède la métaphase.\n", Now);
        vault.SetTags(id, ["bio", "partiel blanc"], Now);
        var passage = vault.CreateAnnotation(id, Passage, "Avant\tla suite", Now);
        var definition = vault.CreateDefinition(id, Passage with { Exact = "prophase", Start = 3 }, new Definition("Prophase", "Première phase.\nLes chromosomes se condensent."), Now);
        var trashed = vault.CreateAnnotation(id, Passage with { Exact = "jetée", Start = 20, End = 25 }, null, Now);
        vault.TrashAnnotation(trashed, Now);

        var file = vault.Export(ExportKind.Anki, outside.Root, new DateTime(2026, 10, 1, 9, 0, 0), TimeZoneInfo.Utc).Single();

        Assert.AreEqual("kyfRev - anki 2026-10-01.txt", Path.GetFileName(file));
        var lines = File.ReadAllText(file).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.AreEqual("#separator:tab|#html:true|#guid column:1|#notetype:Basic|#deck:kyfRev|#tags column:4", string.Join('|', lines.Take(6)));
        Assert.HasCount(8, lines, "la corbeille ne part pas");
        Assert.AreEqual(
            $"{passage}\t<b>[…]</b>précède<br><i>Avant la suite</i><br><small>Mitose &lt;1&gt;</small>\tLa prophase\tkyfRev bio partiel_blanc",
            lines.Single(line => line.StartsWith(passage, StringComparison.Ordinal)));
        Assert.AreEqual(
            $"{definition}\tProphase<br><small>Mitose &lt;1&gt;</small>\tPremière phase.<br>Les chromosomes se condensent.\tkyfRev bio partiel_blanc",
            lines.Single(line => line.StartsWith(definition, StringComparison.Ordinal)));
        Assert.IsTrue(lines.Skip(6).All(line => line.Split('\t').Length == 4), "quatre colonnes, jamais plus");
    }

    [TestMethod]
    public void Due_dates_and_exams_go_to_a_calendar_without_the_suspended_ones()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var outside = TemporaryVault.Empty();
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, Now);
        var first = vault.CreateSheet(null, "Mitose; la suite, et \\ fin", "Texte.\n", Now);
        vault.CreateSheet(null, "Méiose", "Texte.\n", Now);
        var paused = vault.CreateSheet(null, "Suspendue", "Texte.\n", Now);
        vault.Suspend(ItemKind.Sheet, paused, Now);
        vault.CreateDefinition(first, Passage with { Exact = "prophase", Start = 3 }, new Definition("Prophase", "Première phase."), Now);
        vault.DefineExam(string.Empty, "Partiels", new DateOnly(2026, 11, 30));

        // Le 5 : tout ce qui était dû le 2 est en retard, donc compté aujourd'hui.
        var file = vault.Export(ExportKind.Calendar, outside.Root, new DateTime(2026, 10, 5, 9, 0, 0), TimeZoneInfo.Utc).Single();

        Assert.AreEqual("kyfRev - échéances 2026-10-05.ics", Path.GetFileName(file));
        var text = File.ReadAllText(file);
        Assert.IsTrue(text.Split("\r\n").All(line => System.Text.Encoding.UTF8.GetByteCount(line) <= 75), "aucune ligne ne dépasse 75 octets");
        Assert.IsFalse(text.Replace("\r\n", string.Empty, StringComparison.Ordinal).Contains('\n', StringComparison.Ordinal), "des fins de ligne CRLF seulement");
        var unfolded = text.Replace("\r\n ", string.Empty, StringComparison.Ordinal);
        StringAssert.StartsWith(unfolded, "BEGIN:VCALENDAR\r\nVERSION:2.0\r\n", StringComparison.Ordinal);
        StringAssert.EndsWith(unfolded, "END:VCALENDAR\r\n", StringComparison.Ordinal);
        StringAssert.Contains(unfolded, "DTSTAMP:20261005T090000Z\r\nDTSTART;VALUE=DATE:20261005\r\nDTEND;VALUE=DATE:20261006\r\nSUMMARY:kyfRev : 3 révisions\r\n", StringComparison.Ordinal);
        StringAssert.Contains(unfolded, @"DESCRIPTION:J1 · Mitose\; la suite\, et \\ fin\nJ1 · Mitose\; la suite\, et \\ fin (définition : Prophase)\nJ1 · Méiose", StringComparison.Ordinal);
        StringAssert.Contains(unfolded, "DTSTART;VALUE=DATE:20261130\r\nDTEND;VALUE=DATE:20261201\r\nSUMMARY:Examen : Partiels\r\nDESCRIPTION:Tout le coffre\r\n", StringComparison.Ordinal);
        Assert.IsFalse(unfolded.Contains("Suspendue", StringComparison.Ordinal));
        Assert.AreEqual(2, unfolded.Split("BEGIN:VEVENT").Length - 1);

        // Les identifiants ne changent pas d'un export à l'autre : l'agenda se met à jour au lieu de doubler.
        static string[] Uids(string calendar) => [.. calendar.Replace("\r\n ", string.Empty, StringComparison.Ordinal).Split("\r\n").Where(line => line.StartsWith("UID:", StringComparison.Ordinal))];
        var again = vault.Export(ExportKind.Calendar, outside.Root, new DateTime(2026, 10, 5, 18, 0, 0), TimeZoneInfo.Utc).Single();
        CollectionAssert.AreEqual(Uids(text), Uids(File.ReadAllText(again)));
    }

    [TestMethod]
    public void Spreading_shows_its_plan_first_then_postpones_without_restarting()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, Now);
        var ids = Enumerable.Range(1, 5).Select(rank => vault.CreateSheet(null, $"Fiche {rank}", "Texte.\n", Now)).ToList();
        var later = new Moment(new DateOnly(2026, 10, 9), new DateTimeOffset(2026, 10, 9, 12, 0, 0, TimeSpan.Zero));

        // Créées le 1er, toutes dues le 2 : le 9, cinq J1 en retard.
        var plan = vault.SpreadDueDates(new SpreadRequest(2), later, apply: false);
        Assert.AreEqual(new SpreadPlan(2, 3, new DateOnly(2026, 10, 11)), plan);
        Assert.IsTrue(ids.All(id => vault.ReviewStateOf(ItemKind.Sheet, id, later.Day).DueDate == new DateOnly(2026, 10, 2)), "Le plan n'écrit rien.");

        Assert.AreEqual(plan, vault.SpreadDueDates(new SpreadRequest(2), later, apply: true));
        var states = ids.Select(id => vault.ReviewStateOf(ItemKind.Sheet, id, later.Day)).ToList();
        Assert.AreEqual("2,2,1", string.Join(',', states.GroupBy(state => state.DueDate).OrderBy(group => group.Key).Select(group => group.Count())));
        Assert.IsTrue(states.All(state => state is { Step: "J1", Cycle: 1 }), "Aucun cycle ne recommence.");
        Assert.AreEqual(new SpreadPlan(2, 0, null), vault.SpreadDueDates(new SpreadRequest(2), later, apply: false), "Le retard restant tient dans la journée.");

        // Une pause du 10 au 11 : ce qui y tombait part après le retour.
        var pause = vault.SpreadDueDates(new SpreadRequest(5, new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 11)), later, apply: true);
        Assert.AreEqual(new SpreadPlan(0, 3, new DateOnly(2026, 10, 12)), pause);

        Assert.AreEqual(VaultErrorKind.InvalidSettings, Assert.ThrowsExactly<VaultException>(() => vault.SpreadDueDates(new SpreadRequest(0), later, apply: false)).Kind);
        Assert.AreEqual(VaultErrorKind.InvalidSettings, Assert.ThrowsExactly<VaultException>(() => vault.SpreadDueDates(new SpreadRequest(2, later.Day), later, apply: false)).Kind);
        Assert.AreEqual(VaultErrorKind.InvalidSettings, Assert.ThrowsExactly<VaultException>(() => vault.SpreadDueDates(new SpreadRequest(2, later.Day.AddDays(3), later.Day.AddDays(2)), later, apply: false)).Kind);
    }

    [TestMethod]
    public void Reviews_annotations_reminders_exams_and_settings_reach_the_session()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, Now);
        var id = vault.CreateSheet(null, "Mitose", "La prophase précède la métaphase.\n", Now);

        Assert.IsInstanceOfType<NextStepScheduled>(vault.ValidateReview(ItemKind.Sheet, id, Tomorrow));
        vault.Postpone(ItemKind.Sheet, id, Tomorrow, new DateOnly(2026, 10, 9));
        Assert.AreEqual(new DateOnly(2026, 10, 9), vault.ReviewStateOf(ItemKind.Sheet, id, Tomorrow.Day).DueDate);
        vault.Restart(ItemKind.Sheet, id, Tomorrow);
        Assert.AreEqual(2, vault.ReviewStateOf(ItemKind.Sheet, id, Tomorrow.Day).Cycle);

        var passage = vault.CreateAnnotation(id, Passage, "Commentaire", Now);
        var definition = vault.CreateDefinition(id, Passage with { Exact = "prophase" }, new Definition("Prophase", "Première phase."), Now);
        vault.ModifyDefinition(definition, new Definition("Prophase", "Condensation."), Now);
        vault.ModifyComment(passage, "Autre", Now);
        vault.Reanchor(passage, Passage with { Start = 1, End = 12 }, AnchorState.NeedsReview, Now);
        vault.ModifyPassage(passage, Passage with { Exact = "La métaphase" }, restart: false, Now);
        Assert.IsInstanceOfType<NextStepScheduled>(vault.ValidateReview(ItemKind.Passage, passage, Tomorrow));
        Assert.AreEqual("J3", vault.ReviewStateOf(ItemKind.Passage, passage, Tomorrow.Day).Step);
        vault.TrashAnnotation(definition, Now);
        Assert.AreEqual(definition, vault.TrashedAnnotations().Single().Id);
        vault.RestoreAnnotation(definition, Now);
        var opened = vault.OpenSheet(id, Tomorrow.Day);
        Assert.AreEqual(("Autre", "Prophase"), (opened.Annotations[0].Comment, opened.Annotations[1].Definition!.Term));
        Assert.AreEqual(Passage with { Exact = "La métaphase" }, opened.Annotations[0].Anchor);

        vault.ArchiveSheet(id, Tomorrow);
        vault.IncludeInReminders(id, include: false, Tomorrow);
        Assert.IsFalse(vault.ReviewStateOf(ItemKind.Sheet, id, Tomorrow.Day).IncludedInReminders);
        Assert.AreEqual(VaultErrorKind.Tracking, Assert.ThrowsExactly<VaultException>(() => vault.HandleReminder(id, ReminderOutcome.Known, Tomorrow)).Kind);
        Assert.AreEqual(Tomorrow.Day, vault.PrepareDay(Tomorrow).Day);

        vault.DefineExam(string.Empty, "Partiels", new DateOnly(2026, 11, 30));
        Assert.AreEqual(0, vault.TightenBeforeExam(string.Empty, Tomorrow));
        vault.WithdrawExam(string.Empty);
        vault.ChangePreferences(vault.Preferences with { MaxPerDay = 3 });
        Assert.AreEqual(3, vault.Preferences.MaxPerDay);
    }

    [TestMethod]
    public void A_review_dated_by_hand_reaches_the_session()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, Now);
        var id = vault.CreateSheet(null, "Mitose", "La prophase précède la métaphase.\n", Now);
        var passage = vault.CreateAnnotation(id, Passage, null, Now);
        var later = new Moment(Now.Day.AddDays(5), Now.Instant.AddDays(5));

        Assert.IsInstanceOfType<NextStepScheduled>(vault.ValidateReview(ItemKind.Sheet, id, later, Now.Day.AddDays(2)));
        Assert.IsInstanceOfType<NextStepScheduled>(vault.ValidateReview(ItemKind.Passage, passage, later, Now.Day.AddDays(3)));

        Assert.AreEqual(Now.Day.AddDays(2), vault.ReviewStateOf(ItemKind.Sheet, id, later.Day).LastReview);
        Assert.AreEqual(Now.Day.AddDays(3), vault.ReviewStateOf(ItemKind.Passage, passage, later.Day).LastReview);
    }

    [TestMethod]
    public void Dashboard_and_archives_reach_the_session()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, Now);
        var id = vault.CreateSheet(null, "Mitose", "La prophase.\n", Now);

        Assert.AreEqual(id, vault.Dashboard(Tomorrow.Day).Today.Single().Id);
        Assert.IsEmpty(vault.Archives(Tomorrow.Day));
        vault.ArchiveSheet(id, Tomorrow);
        Assert.AreEqual(id, vault.Archives(Tomorrow.Day).Single().Id);
    }

    [TestMethod]
    public void The_sheet_list_goes_by_folder_then_title_and_says_where_each_sheet_is()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, Now);
        var zebra = vault.CreateSheet("Histoire", "zèbre", "", Now);
        var atoms = vault.CreateSheet("Histoire", "Atomes", "", Now);
        var root = vault.CreateSheet(null, "À la racine", "", Now);
        var archived = vault.CreateSheet("Biologie", "Mitose", "", Now);
        vault.ArchiveSheet(archived, Tomorrow);

        var sheets = vault.SheetList();

        CollectionAssert.AreEqual(new[] { root, archived, atoms, zebra }, sheets.Select(sheet => sheet.Id).ToArray());
        Assert.AreEqual(string.Empty, sheets[0].Folder);
        Assert.AreEqual("J1", sheets[0].Step);
        Assert.AreEqual(Tomorrow.Day, sheets[0].DueDate);
        Assert.IsFalse(sheets[0].Archived);
        Assert.IsTrue(sheets[0].FilePresent);
        Assert.AreEqual("Biologie", sheets[1].Folder);
        Assert.IsTrue(sheets[1].Archived);
        Assert.IsNull(sheets[1].Step);
        Assert.IsNull(sheets[1].DueDate);
        StringAssert.EndsWith(sheets[1].Path, "Mitose.md", StringComparison.Ordinal);
    }

    [TestMethod]
    public void Quotes_reach_the_session()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, Now);
        Assert.StartsWith("v_", vault.Id);

        var quote = vault.AddQuote(new QuoteContent("Que sais-je ?", "Montaigne", "1580", QuoteSource.None, null, []), Now);
        Assert.AreEqual("Que sais-je ?", vault.ModifyQuote(quote.Path, quote.Content with { Context = "Essais" }, Now).Content.Text);
        var trashed = vault.TrashQuote(quote.Path);
        Assert.AreEqual(trashed, vault.Quotes().Trash.Single().Path);
        Assert.AreEqual(quote.Path, vault.RestoreQuote(trashed));

        Assert.IsNull(vault.OnlineQuoteDay());
        var online = vault.KeepOnlineQuote("Sagesse", [new QuoteContent("La sagesse vient avec l'âge.", null, null, QuoteSource.None, null, [])], Now);
        Assert.AreEqual("wikiquote", online!.Origin);
        Assert.AreEqual(Now.Day, vault.OnlineQuoteDay());
        Assert.AreEqual(online.Path, vault.OnlineQuoteOf(Now.Day)!.Path);
        Assert.IsNull(vault.OnlineQuoteOf(Tomorrow.Day));
    }

    [TestMethod]
    public void Health_backups_exports_sharing_and_import_reach_the_session()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var outside = TemporaryVault.Empty();
        using var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, Now);
        var id = vault.CreateSheet(null, "Mitose", "Texte.\n", Now);

        folder.Write("fiches/Orpheline.md", "---\nid: f_01JQZ8S7ZK4V3H2N8M6X5W9PQR\n---\nTexte.\n");
        folder.Copy("fiches/Mitose.md", "fiches/Copie.md");
        vault.Analyze(Now);
        Assert.IsGreaterThanOrEqualTo(2, vault.HealthDetails().Problems);
        Assert.AreEqual("f_01JQZ8S7ZK4V3H2N8M6X5W9PQR", vault.RecreateTracking("fiches/Orpheline.md", Now));
        Assert.HasCount(1, vault.KeepOriginal(id, "fiches/Mitose.md", Now));

        var backup = vault.Backup(outside.PathOf("Sauvegardes"), new DateTime(2026, 10, 1, 9, 0, 0));
        folder.Delete("fiches/Mitose.md");
        vault.Analyze(Now);
        Assert.AreEqual("fiches/Mitose.md", vault.RestoreSheetFromBackup(id, backup.Path, Now));

        Assert.HasCount(2, vault.Export(ExportKind.Tracking, outside.Root, new DateTime(2026, 10, 1, 9, 0, 0), TimeZoneInfo.Utc));
        Assert.IsTrue(File.Exists(vault.ShareSheet(id, ShareFormat.Markdown, outside.Root, null)));
        Assert.IsTrue(File.Exists(vault.ShareSheetAsPdf(id, outside.Root, new byte[] { 37, 80, 68, 70 })));
        Assert.AreEqual("<p>Rien à intégrer.</p>", vault.EmbedSharedImages("<p>Rien à intégrer.</p>"));
        outside.Write("Notes/Note.md", "Une note.\n");
        Assert.AreEqual(1, vault.ImportFolder(outside.PathOf("Notes"), "Notes", track: false, Now).Sheets);
    }

    [TestMethod]
    public void Backup_files_are_listed_described_rotated_and_restored()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var outside = TemporaryVault.Empty();
        var files = new BackupFiles();
        var backups = outside.PathOf("Sauvegardes");
        Assert.IsEmpty(files.List(backups));
        Assert.IsTrue(files.DailyBackupNeeded(backups, Now.Day));
        using (var vault = new VaultStore(storage: folder.Storage).Initialize(folder.Root, Now))
        {
            vault.Backup(backups, new DateTime(2026, 10, 1, 9, 0, 0));
            vault.Backup(backups, new DateTime(2026, 10, 1, 18, 0, 0));
        }

        var listed = files.List(backups);
        Assert.AreEqual("coffre-2026-10-01T18-00-00.zip coffre-2026-10-01T09-00-00.zip", string.Join(' ', listed.Select(b => b.Name)));
        Assert.IsTrue(listed.All(b => b.Size > 0));
        Assert.IsFalse(files.DailyBackupNeeded(backups, Now.Day));
        Assert.AreEqual(new DateTime(2026, 10, 1, 9, 0, 0), files.TimestampOf("coffre-2026-10-01T09-00-00.zip"));
        Assert.IsTrue(files.IsFile(Path.Combine(backups, listed[0].Name)));
        Assert.IsFalse(files.IsFile(backups));
        Assert.AreEqual(new BackupEntry("coffre-perdue.zip", default, 0), files.Describe(Path.Combine(backups, "coffre-perdue.zip")));

        Assert.AreEqual(Path.Combine(backups, listed[1].Name), files.ApplyRotation(backups, RotationPolicy.Default).Single());
        var restored = files.Restore(Path.Combine(backups, listed[0].Name), outside.Root, Now.Day);
        Assert.IsTrue(TemporaryVault.HasVaultFile(restored, ".suivi/coffre.json"), "un coffre chiffré revient chiffré");
        Assert.AreEqual(storage == StorageKind.Encrypted, KyfRev.Infrastructure.Crypto.EncryptedVault.IsEncrypted(restored));
    }
}

/// <summary>Sur le disque tel quel.</summary>
[TestClass]
public sealed class VaultAdapterOnDiskTests() : VaultAdapterTests(StorageKind.Disk);

/// <summary>Sur un coffre chiffré.</summary>
[TestClass]
public sealed class VaultAdapterEncryptedTests() : VaultAdapterTests(StorageKind.Encrypted);
