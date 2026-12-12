using KyfRev.Application.Text;
using KyfRev.Domain.Calendar;
using KyfRev.Infrastructure.Vault.Analysis;
using KyfRev.Infrastructure.Vault.Format;
using KyfRev.Infrastructure.Vault.Json;
using KyfRev.Infrastructure.Vault.Quotes;
using KyfRev.Infrastructure.Vault.Tests.Support;

namespace KyfRev.Infrastructure.Vault.Tests;

/// <summary>Limites et défenses des annotations, réglages, citations, schémas et modèles, hors scénarios.</summary>
public abstract class VaultComplementsTests(StorageKind storage)
{
    private static readonly string[] TodayNotes = ["Aujourd'hui (copie).md", "Aujourd'hui.md"];

    protected static readonly Moment Now = new(new DateOnly(2026, 9, 1), new DateTimeOffset(2026, 9, 1, 12, 0, 0, TimeSpan.Zero));

    [TestMethod]
    public void Annotation_lengths_are_limited()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = folder.Initialize(Now);
        var sheet = vault.CreateSheet(null, "Fiche", "Texte.\n", Now);
        var anchor = new StoredAnchor("Texte", "", "", 0, 5, [], null, "sha256:x", UnknownProperties.None);
        var tooLong = new string('a', VaultSession.MaxPassageChars + 1);

        Assert.Contains("commentaire trop long", Refused(() => vault.CreateAnnotation(sheet, anchor, tooLong, Now)));
        Assert.Contains("passage trop long", Refused(() => vault.CreateAnnotation(sheet, anchor with { Exact = tooLong }, null, Now)));
        Assert.Contains("terme trop long", Refused(() => vault.CreateDefinition(sheet, anchor, new StoredDefinition(new string('t', VaultSession.MaxTermChars + 1), "x"), Now)));
        Assert.Contains("explication trop longue", Refused(() => vault.CreateDefinition(sheet, anchor, new StoredDefinition("t", tooLong), Now)));
        Assert.IsEmpty(vault.Annotations(sheet));
    }

    [TestMethod]
    public void An_annotations_file_named_after_another_sheet_is_unreadable()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = folder.Initialize(Now);
        var sheet = vault.CreateSheet(null, "Fiche", "Texte.\n", Now);
        var other = vault.CreateSheet(null, "Autre", "Texte.\n", Now);
        vault.CreateAnnotation(sheet, new StoredAnchor("Texte", "", "", 0, 5, [], null, "sha256:x", UnknownProperties.None), null, Now);
        folder.Move($".suivi/annotations/{sheet}.json", $".suivi/annotations/{other}.json");

        vault.Analyze(Now);

        Assert.AreEqual($".suivi/annotations/{other}.json", vault.Health.Unreadable.Single().Path);
        Assert.AreEqual(VaultErrorKind.UnreadableAnnotations, Assert.ThrowsExactly<VaultException>(() =>
            vault.CreateAnnotation(other, new StoredAnchor("Texte", "", "", 0, 5, [], null, "sha256:x", UnknownProperties.None), null, Now)).Kind);
    }

    [TestMethod]
    public void Root_notes_are_markdown_files_beside_the_sheets()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = folder.Initialize(Now);
        Assert.AreEqual(storage == StorageKind.Encrypted, vault.IsEncrypted);
        Assert.IsEmpty(vault.RootNotes("Aujourd"));
        vault.WriteRootNote("Aujourd'hui.md", "﻿# Aujourd'hui\n");
        vault.WriteRootNote("Aujourd'hui (copie).md", "copie");
        vault.WriteRootNote("Autre.md", "x");
        CollectionAssert.AreEqual(TodayNotes, vault.RootNotes("aujourd").Select(note => note.Name).ToArray());
        Assert.AreEqual("# Aujourd'hui\n", vault.RootNotes("Aujourd").Single(note => note.Name == "Aujourd'hui.md").Text, "sans la marque d'ordre des octets");
        foreach (var name in new[] { string.Empty, "a/b.md", "a\\b.md", ".cache.md", "note.txt", "c:x.md" })
        {
            Assert.Contains("sans dossier", Refused(() => vault.WriteRootNote(name, "x")), name);
        }
        Assert.ThrowsExactly<ArgumentNullException>(() => vault.RootNotes(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => vault.WriteRootNote(null!, "x"));
        Assert.ThrowsExactly<ArgumentNullException>(() => vault.WriteRootNote("a.md", null!));
    }

    [TestMethod]
    public void Extension_data_must_be_small_valid_json()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = folder.Initialize(Now);
        Assert.Contains("illisibles", Refused(() => vault.SaveExtensionData("quiz", "{ pas du JSON")));
        Assert.Contains("plus de 1 Mo", Refused(() => vault.SaveExtensionData("quiz", $"\"{new string('x', VaultSession.MaxExtensionDataBytes)}\"")));
        Assert.IsNull(vault.ExtensionData("quiz"));

        folder.Write(".suivi/extensions/latin.json", "x");
        folder.WriteBytes(".suivi/extensions/latin.json", [0x22, 0xE9, 0x22]);
        Assert.AreEqual(VaultErrorKind.Io, Assert.ThrowsExactly<VaultException>(() => vault.ExtensionData("latin")).Kind);
    }

    [TestMethod]
    public void An_extension_journal_keeps_one_json_line_per_writing_beside_its_data()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = folder.Initialize(Now);
        Assert.IsNull(vault.ExtensionJournal("quiz"));

        vault.AppendExtensionJournal("quiz", "{\"n\":1}");
        vault.AppendExtensionJournal("quiz", "{\"n\":2}");

        Assert.AreEqual("{\"n\":1}\n{\"n\":2}\n", vault.ExtensionJournal("quiz"));
        Assert.AreEqual("{\"n\":1}\n{\"n\":2}\n", folder.ReadText(".suivi/extensions/journaux/quiz.jsonl"));
        Assert.Contains("plusieurs lignes", Refused(() => vault.AppendExtensionJournal("quiz", "{\n}")));
        Assert.Contains("4 Ko", Refused(() => vault.AppendExtensionJournal("quiz", $"\"{new string('x', VaultSession.MaxJournalLineBytes)}\"")));
        Assert.Contains("illisible", Refused(() => vault.AppendExtensionJournal("quiz", "{ cassé")));
        Assert.AreEqual(VaultErrorKind.InvalidPath, Assert.ThrowsExactly<VaultException>(() => vault.AppendExtensionJournal("../dehors", "{}")).Kind);
        Assert.AreEqual(VaultErrorKind.InvalidPath, Assert.ThrowsExactly<VaultException>(() => vault.ExtensionJournal("../dehors")).Kind);
        Assert.AreEqual(2, vault.ExtensionJournal("quiz")!.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);

        // Le dossier des journaux n'est pas un fichier de données inattendu pour la santé du coffre.
        Assert.IsFalse(VaultInspector.Inspect(folder.Root, folder.Storage).Findings.Any(finding => finding.Path?.Contains("journaux", StringComparison.Ordinal) == true));
    }

    [TestMethod]
    public void An_extension_journal_forgets_its_oldest_lines()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = folder.Initialize(Now);
        folder.Write(".suivi/extensions/journaux/quiz.jsonl", string.Concat(Enumerable.Range(0, VaultSession.MaxJournalLines).Select(n => $"{{\"n\":{n}}}\n")));

        vault.AppendExtensionJournal("quiz", "{\"n\":\"dernier\"}");

        var lines = vault.ExtensionJournal("quiz")!.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.HasCount(VaultSession.MaxJournalLines, lines);
        Assert.AreEqual("{\"n\":1}", lines[0]);
        Assert.AreEqual("{\"n\":\"dernier\"}", lines[^1]);

        folder.WriteBytes(".suivi/extensions/journaux/quiz.jsonl", [0x22, 0xE9, 0x22]);
        Assert.AreEqual(VaultErrorKind.Io, Assert.ThrowsExactly<VaultException>(() => vault.ExtensionJournal("quiz")).Kind);
    }

    [TestMethod]
    public void The_lock_delay_is_a_vault_setting_written_only_when_it_is_not_the_default()
    {
        using var folder = TemporaryVault.Empty(storage);
        string fresh;
        using (var vault = folder.Initialize(Now))
        {
            fresh = folder.ReadText(".suivi/coffre.json");
            Assert.AreEqual(VaultPreferences.DefaultLockAfterMinutes, vault.Preferences.LockAfterMinutes);
            Assert.DoesNotContain("verrouillage", fresh, "un coffre neuf s'écrit comme avec la 0.x");

            vault.ChangePreferences(vault.Preferences with { LockAfterMinutes = 30 });
            Assert.AreEqual(30, vault.Preferences.LockAfterMinutes);
            Assert.Contains("\"apresMinutes\": 30", folder.ReadText(".suivi/coffre.json"));

            var written = folder.ReadText(".suivi/coffre.json");
            Assert.Contains("1440", Refused(() => vault.ChangePreferences(vault.Preferences with { LockAfterMinutes = VaultSettingsFile.MaxLockAfterMinutes + 1 })));
            Assert.AreEqual(VaultErrorKind.InvalidSettings, Assert.ThrowsExactly<VaultException>(() => vault.ChangePreferences(vault.Preferences with { LockAfterMinutes = -1 })).Kind);
            Assert.AreEqual(30, vault.Preferences.LockAfterMinutes, "un délai refusé ne change rien");
            Assert.AreEqual(written, folder.ReadText(".suivi/coffre.json"), "ni n'écrit rien");

            vault.ChangePreferences(vault.Preferences with { LockAfterMinutes = 0 });
        }

        using (var reopened = folder.Open(Now))
        {
            Assert.AreEqual(0, reopened.Preferences.LockAfterMinutes, "jamais, relu à la réouverture");
            reopened.ChangePreferences(reopened.Preferences with { LockAfterMinutes = VaultPreferences.DefaultLockAfterMinutes });
        }
        Assert.AreEqual(fresh, folder.ReadText(".suivi/coffre.json"), "revenu au défaut, le fichier redevient celui d'un coffre neuf");
    }

    [TestMethod]
    public void A_damaged_draw_journal_stops_the_daily_draw()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = folder.Initialize(Now);
        folder.Write(".suivi/rappels.json", "{ cassé");
        Assert.AreEqual(VaultErrorKind.UnreadableTracking, Assert.ThrowsExactly<VaultException>(() => vault.PrepareDay(Now)).Kind);
    }

    [TestMethod]
    public void Schemas_are_checked_before_being_written()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = folder.Initialize(Now);
        Assert.Contains("plus de 8 Mo", Refused(() => vault.CreateSchema($"{{\"format\": 2, \"x\": \"{new string('x', VaultSession.MaxSchemaBytes)}\"}}")));
        Assert.Contains("JSON illisible", Refused(() => vault.CreateSchema("{ cassé")));

        var schema = vault.CreateSchema("{\"format\": 1}");
        var copy = vault.DuplicateSchema(schema.Id);
        Assert.Contains("\"titre\": \"Schéma réseau (copie)\"", copy.Text);

        folder.WriteBytes($"schemas/{schema.Id}.json", [0x7B, 0xE9, 0x7D]);
        Assert.Contains("non UTF-8", Refused(() => vault.ReadSchema(schema.Id)));
    }

    [TestMethod]
    public void A_schema_with_several_pages_is_format_3_and_a_later_format_is_refused()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = folder.Initialize(Now);
        const string pages = """
            {"format": 3, "titre": "Lycée", "pages": [{"id": "p_1", "nom": "Étage 1"}, {"id": "p_2", "nom": "Étage 2"}],
             "equipements": [{"id": "d_1", "page": "p_1"}, {"id": "d_2", "page": "p_2"}, {"id": "d_3", "page": "p_2"}]}
            """;
        var created = vault.CreateSchema(pages);
        Assert.Contains("\"pages\"", vault.ReadSchema(created.Id).Text, "les pages sont gardées telles quelles");
        var summary = vault.Schemas().Single(schema => schema.Id == created.Id);
        Assert.AreEqual(3, summary.Devices, "le compte des équipements vaut pour toutes les pages");
        const string shared = """
            {"format": 4, "titre": "Salle", "pages": [{"id": "p_1", "nom": "Vue d'ensemble"}, {"id": "p_2", "nom": "Serveurs"}],
             "equipements": [{"id": "d_1", "page": "p_1", "ailleurs": [{"page": "p_2", "position": {"x": 0, "y": 0}}]}, {"id": "d_2", "page": "p_1"}]}
            """;
        var cut = vault.CreateSchema(shared);
        Assert.Contains("\"ailleurs\"", vault.ReadSchema(cut.Id).Text, "un équipement dessiné sur deux pages est gardé tel quel");
        Assert.AreEqual(2, vault.Schemas().Single(schema => schema.Id == cut.Id).Devices, "il ne compte qu'une fois");
        Assert.Contains("lit jusqu'au format 4", Refused(() => vault.CreateSchema("{\"format\": 5}")));
        Assert.IsEmpty(VaultInspector.Inspect(folder.Root, folder.Storage).Findings.Where(finding => finding.Code == "schema-illisible"), "la vue Santé lit le format 3");
    }

    [TestMethod]
    public void Quote_fields_are_limited()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = folder.Initialize(Now);
        var quote = new QuoteContent("Texte.", null, null, QuoteSource.None, null, []);
        Assert.Contains("texte trop long", Refused(() => vault.AddQuote(quote with { Text = new string('a', QuoteFile.MaxTextChars + 1) }, Now)));
        Assert.Contains("2 000 caractères", Refused(() => vault.AddQuote(quote with { Source = QuoteSource.None with { Address = new string('u', QuoteFile.MaxFieldChars + 1) } }, Now)));
        Assert.IsEmpty(vault.Quotes().Quotes);
    }

    [TestMethod]
    [DataRow("date: true", "un booléen n'est ni un texte ni un nombre")]
    [DataRow("source: Pensées", "la source doit être une suite de champs")]
    [DataRow("etiquettes: philosophie", "les étiquettes doivent être une liste")]
    [DataRow("auteur: X\nauteur: Y", "champ en double")]
    [DataRow("auteur: [cassé", "YAML invalide")]
    public void Unusual_quote_headers_are_reported_unreadable(string header, string reason)
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = folder.Initialize(Now);
        folder.Write("citations/Étrange.md", $"---\n{header}\n---\nTexte.\n");
        folder.WriteBytes("citations/Latin.md", [0x65, 0xE9, 0x0A]);

        var list = vault.Quotes();

        Assert.IsEmpty(list.Quotes, reason);
        Assert.AreEqual("citations/Latin.md|citations/Étrange.md", string.Join('|', list.Unreadable.Select(u => u.Path).Order(StringComparer.Ordinal)));
        Assert.AreEqual("encodage non UTF-8", list.Unreadable.Single(u => u.Path == "citations/Latin.md").Message);
    }

    [TestMethod]
    public void A_quote_whose_header_cannot_be_read_gets_a_new_identifier_when_modified()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = folder.Initialize(Now);
        folder.Write("citations/Cassée.md", "---\nauteur: [cassé\n---\nTexte.\n");

        var quote = vault.ModifyQuote("citations/Cassée.md", new QuoteContent("Réparée.", null, null, QuoteSource.None, null, []), Now);

        Assert.StartsWith("c_", quote.Id!);
        Assert.AreEqual(Now.Day, quote.AddedOn);
        folder.WriteBytes("citations/Cassée.md", [0x65, 0xE9, 0x0A]);
        Assert.AreEqual(VaultErrorKind.Io, Assert.ThrowsExactly<VaultException>(() =>
            vault.ModifyQuote("citations/Cassée.md", new QuoteContent("x", null, null, QuoteSource.None, null, []), Now)).Kind);
    }

    [TestMethod]
    public void Template_descriptions_fall_back_on_titles()
    {
        using var folder = TemporaryVault.Empty(storage);
        using var vault = folder.Initialize(Now);
        folder.Write("modeles/Vide.md", "<!-- -->\n## Titre\n");
        folder.Write("modeles/Ouvert.md", "<!-->\n## Autre\n");

        var templates = vault.Templates();

        Assert.AreEqual("Autre.", templates.Single(t => t.Name == "Ouvert").Description);
        Assert.AreEqual("Titre.", templates.Single(t => t.Name == "Vide").Description);
        Assert.AreEqual(string.Empty, vault.TemplateBody("Inconnu", "x", "", Now.Day));
    }

    private static string Refused(Action action) => Assert.ThrowsExactly<VaultException>(action).Message;
}

/// <summary>Sur le disque tel quel, et les règles de texte qui ne touchent aucun fichier.</summary>
[TestClass]
public sealed class VaultComplementsOnDiskTests() : VaultComplementsTests(StorageKind.Disk)
{
    [TestMethod]
    [DataRow("vers 1650", 1650)]
    [DataRow("XVIIe siècle", 1650)]
    [DataRow("Ier siècle", 50)]
    [DataRow("IVe siècle avant J.-C.", -350)]
    [DataRow("12/05/68", 12)]
    [DataRow("30 juillet 1903", 1903)]
    public void The_year_of_a_free_date_is_found(string date, int year) => Assert.AreEqual(year, QuoteDates.YearOf(date));

    [TestMethod]
    [DataRow("sans date")]
    [DataRow("")]
    public void A_date_without_year_has_none(string date) => Assert.IsNull(QuoteDates.YearOf(date));

    [TestMethod]
    [DataRow(0.0, "0.0")]
    [DataRow(-0.0, "-0.0")]
    [DataRow(100.0, "100.0")]
    [DataRow(1e15, "1000000000000000.0")]
    [DataRow(1e16, "1e16")]
    [DataRow(0.1, "0.1")]
    [DataRow(1e-5, "0.00001")]
    [DataRow(1e-6, "1e-6")]
    [DataRow(1.5e-7, "1.5e-7")]
    [DataRow(-2.5, "-2.5")]
    [DataRow(1.2345678901234568e17, "1.2345678901234568e17")]
    public void Real_numbers_are_written_like_serde_json(double value, string expected) => Assert.AreEqual(expected, SerdeJson.Float(value));

    [TestMethod]
    [DataRow("ΟΔΟΣ", "οδος")]
    [DataRow("Σ", "σ")]
    [DataRow("ΣΑ", "σα")]
    [DataRow("ΑΣ.", "ας.")]
    [DataRow("İ", "i̇")]
    public void Lowercase_follows_rust_and_its_final_sigma(string text, string expected) =>
        Assert.AreEqual(expected, RustText.ToLowercase(text));
}

/// <summary>Sur un coffre chiffré.</summary>
[TestClass]
public sealed class VaultComplementsEncryptedTests() : VaultComplementsTests(StorageKind.Encrypted);
