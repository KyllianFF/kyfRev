using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using System.Windows;
using KyfRev.Application.Model;
using KyfRev.Modules.Schemas;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Reading;
using KyfRev.Presentation.Wpf.Schemas;
using KyfRev.Rendering;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Les schémas insérés dans les fiches : ce que la révision y cache (rangée 34A), les équipements marqués dans les fiches et
/// leurs fiches (34D), le dépannage depuis le clic droit (34B).
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class SchemasInSheetsTests
{
    internal const string SchemaId = "s_01JQZ8S7ZK4V3H2N8M6X5W9PQR";

    /// <summary>Le réseau du lycée des planches 34 et 35, comme l'îlot le connaît (<c>lycee.exemple.ts</c>).</summary>
    internal const string Lycee = """
        {"format": 2, "id": "s_01JQZ8S7ZK4V3H2N8M6X5W9PQR", "titre": "Réseau du lycée", "vue": "physique",
         "vlans": [
          {"id": "v_10", "numero": 10, "nom": "ADMIN", "sousReseaux": []},
          {"id": "v_20", "numero": 20, "nom": "ELEVES", "sousReseaux": ["10.0.20.0/24"]},
          {"id": "v_30", "numero": 30, "nom": "PROFS", "sousReseaux": ["10.0.30.0/24"]},
          {"id": "v_99", "numero": 99, "nom": "GESTION", "sousReseaux": ["10.0.99.0/24"]}],
         "equipements": [
          {"id": "d_rt", "type": "routeur", "nom": "R-Lycée", "position": {"x": 0, "y": 0}, "gestion": {"adresse": "10.0.99.254/24"},
           "interfaces": [{"id": "i_rt", "nom": "g0/0", "adresses": [{"adresse": "10.0.99.254", "prefixe": 24}], "vlan": {"mode": "acces", "acces": 99}}]},
          {"id": "d_coeur", "type": "switch-coeur", "nom": "Cœur", "position": {"x": 300, "y": 0}, "gestion": {"adresse": "10.0.99.1/24"},
           "interfaces": [
            {"id": "i_c24", "nom": "1/0/24", "vlan": {"mode": "acces", "acces": 99}},
            {"id": "i_c1", "nom": "1/0/1", "genre": "fibre", "vitesse": 1000, "vlan": {"mode": "trunk", "natif": 99, "tagues": "10,20,30"}},
            {"id": "i_c2", "nom": "1/0/2", "genre": "fibre", "vitesse": 1000, "vlan": {"mode": "trunk", "natif": 99, "tagues": "10,20,30"}},
            {"id": "i_v20", "nom": "Vlan20", "nature": "vlan", "genre": "virtuel", "adresses": [{"adresse": "10.0.20.254", "prefixe": 24}]}]},
          {"id": "d_sw1", "type": "switch", "nom": "SW-Étage1", "position": {"x": 100, "y": 200}, "gestion": {"adresse": "10.0.99.11/24"},
           "interfaces": [
            {"id": "i_s1u", "nom": "1/25", "genre": "fibre", "vitesse": 1000, "vlan": {"mode": "trunk", "natif": 99, "tagues": "10,20,30"}},
            {"id": "i_s13", "nom": "1/3", "vlan": {"mode": "acces", "acces": 20}}]},
          {"id": "d_sw2", "type": "switch", "nom": "SW-Étage2", "nomHote": "sw-etage2", "position": {"x": 500, "y": 200}, "gestion": {"adresse": "10.0.99.12/24"},
           "interfaces": [
            {"id": "i_s2u", "nom": "1/25", "genre": "fibre", "vitesse": 1000, "vlan": {"mode": "trunk", "natif": 99, "tagues": "10,20,30"}},
            {"id": "i_s27", "nom": "1/7", "vlan": {"mode": "acces", "acces": 30}}]},
          {"id": "d_pc2", "type": "pc", "nom": "PC-Prof", "position": {"x": 500, "y": 400},
           "interfaces": [{"id": "i_p2", "nom": "eth0", "adresses": [{"adresse": "10.0.30.21", "prefixe": 24}], "vlan": {"mode": "acces", "acces": 30}}]}],
         "liens": [
          {"id": "l_rt", "a": {"equipement": "d_rt", "interface": "i_rt"}, "b": {"equipement": "d_coeur", "interface": "i_c24"}, "support": "cuivre", "points": []},
          {"id": "l_e1", "a": {"equipement": "d_coeur", "interface": "i_c1"}, "b": {"equipement": "d_sw1", "interface": "i_s1u"}, "support": "fibre-multimode", "points": []},
          {"id": "l_e2", "a": {"equipement": "d_coeur", "interface": "i_c2"}, "b": {"equipement": "d_sw2", "interface": "i_s2u"}, "support": "fibre-multimode", "points": []},
          {"id": "l_pc2", "a": {"equipement": "d_sw2", "interface": "i_s27"}, "b": {"equipement": "d_pc2", "interface": "i_p2"}, "support": "cuivre", "points": []}]}
        """;

    internal const string Reference = "schema: " + SchemaId;

    internal const string Hiding = Reference + "\nreviser-cache: adresses, vlan";

    private static readonly string[] AddressesAndVlans = ["adresses", "vlan"];

    private static readonly string[] Everything = ["adresses", "vlan", "interfaces", "noms"];

    private static readonly string[] SwitchVlans = ["10", "20", "30"];

    private static readonly string[] Marked = ["SW-Étage2", "10.0.99.12", "VLAN 30", "PC-Prof", "sw-etage2", "10.0.99.12/24", "vlan 99", "SW-Étage2"];

    private static readonly string[] Naming = ["Fiche 12 — VLAN et trunks", "TP 3 — Câbler l'étage 2"];

    private static readonly string[] Opened = ["f_2"];

    private static string[] Kinds(string source) => [.. NetworkBlock.HiddenOf(source)];

    // --- Le bloc et sa ligne reviser-cache (34A) ----------------------------------------------------------------------

    [TestMethod]
    public void A_block_with_its_settings_still_cites_its_schema()
    {
        Assert.AreEqual(SchemaId, NetworkBlock.ReferenceOf(Hiding));
        Assert.AreEqual(SchemaId, NetworkBlock.ReferenceOf($"{Reference}\r\n\r\n  reviser-cache:  noms \n"));
        Assert.IsNull(NetworkBlock.ReferenceOf($"reviser-cache: adresses\n{Reference}"), "la ligne schema: vient d'abord");
        Assert.IsNull(NetworkBlock.ReferenceOf($"{Reference}\nn'importe quoi"), "seuls des réglages suivent");
        Assert.IsEmpty(NetworkBlock.HiddenOf(Reference), "sans la ligne, rien n'est caché");
        Assert.IsEmpty(NetworkBlock.HiddenOf("{\"format\": 1}"));
        CollectionAssert.AreEqual(AddressesAndVlans, Kinds($"{Reference}\nreviser-cache: VLAN; Adresses couleurs"));
        CollectionAssert.AreEqual(Everything, Kinds($"{Reference}\nREVISER-CACHE: noms, interfaces, vlan, adresses"));
    }

    [TestMethod]
    public void The_line_is_written_under_schema_and_goes_away_when_nothing_is_hidden()
    {
        Assert.AreEqual(Hiding, NetworkBlock.WithHidden(Reference, ["vlan", "adresses"]));
        Assert.AreEqual($"{Reference}\nreviser-cache: noms\nautre: garde", NetworkBlock.WithHidden($"{Reference}\nreviser-cache: adresses\nautre: garde", ["noms", "inconnu"]));
        Assert.AreEqual(Reference, NetworkBlock.WithHidden(Hiding, []), "le bloc redevient ce qu'il était");
        Assert.AreEqual(Reference, NetworkBlock.WithHidden(Reference, []), "un bloc sans la fonction ne change pas");
        Assert.AreEqual("{\"format\": 1}", NetworkBlock.WithHidden("{\"format\": 1}", ["noms"]));
        Assert.ThrowsExactly<ArgumentNullException>(() => NetworkBlock.WithHidden(null!, []));
        Assert.ThrowsExactly<ArgumentNullException>(() => NetworkBlock.WithHidden(Reference, null!));
    }

    // --- Le masque et les champs, avec la page des dessins ----------------------------------------------------------

    [TestMethod]
    public void The_mask_rides_on_the_text_of_the_schema_only_for_the_drawing()
    {
        Assert.AreEqual(Lycee, NetworkFields.Masked(Lycee, [], ["x"]), "sans genre, le texte tel quel");
        Assert.AreEqual("{ cassé", NetworkFields.Masked("{ cassé", AddressesAndVlans, []));
        Assert.AreEqual("[1]", NetworkFields.Masked("[1]", AddressesAndVlans, []));
        var masked = JsonNode.Parse(NetworkFields.Masked(Lycee, AddressesAndVlans, ["b", "a"]))!;
        Assert.AreEqual("""{"genres":["adresses","vlan"],"devoiles":["a","b"]}""", masked[NetworkFields.MaskKey]!.ToJsonString());
        Assert.AreEqual("Réseau du lycée", (string)masked["titre"]!);
    }

    [TestMethod]
    public void The_fields_come_back_with_the_picture()
    {
        var image = Picture(
            ("adresse:d_sw2", "adresses", "Adresse de SW-Étage2", "10.0.99.12/24", false, "[0.6,0.4,0.1,0.05]"),
            ("vlan-natif:l_e2", "vlan", "VLAN natif, Cœur – SW-Étage2", "99", true, "null"));
        var fields = NetworkFields.Read(image);
        Assert.HasCount(2, fields);
        Assert.AreEqual(new NetworkField("adresse:d_sw2", "adresses", "Adresse de SW-Étage2", "10.0.99.12/24", false, new Rect(0.6, 0.4, 0.1, 0.05)), fields[0]);
        Assert.IsTrue(fields[1].Revealed);
        Assert.IsNull(fields[1].Box);
        Assert.IsEmpty(NetworkFields.Read(null));
        Assert.IsEmpty(NetworkFields.Read("data:image/png;base64,AAAA"));
        Assert.IsEmpty(NetworkFields.Read("data:image/svg+xml;base64,@@@"));
        Assert.IsEmpty(NetworkFields.Read(Svg("<svg></svg>")));
        Assert.IsEmpty(NetworkFields.Read(Svg("<svg><metadata id=\"kyfrev-champs\">{ cassé</metadata></svg>")));
        Assert.HasCount(1, NetworkFields.Read(Svg("<svg><metadata id=\"kyfrev-champs\">[{\"id\":\"a\",\"genre\":\"noms\",\"libelle\":\"A\",\"valeur\":\"v\",\"boite\":[0,0,0,1]},{\"id\":\"a\",\"genre\":\"noms\",\"libelle\":\"A\",\"valeur\":\"v\"},{\"id\":3}]</metadata></svg>")));
    }

    /// <summary>Une image dessinée qui porte ces champs, comme la page des dessins la rend.</summary>
    internal static string Picture(params (string Id, string Kind, string Label, string Value, bool Revealed, string Box)[] fields)
    {
        var list = string.Join(',', fields.Select(field =>
            $"{{\"id\":\"{field.Id}\",\"genre\":\"{field.Kind}\",\"libelle\":\"{field.Label}\",\"valeur\":\"{field.Value}\",\"devoile\":{(field.Revealed ? "true" : "false")},\"boite\":{field.Box}}}"));
        return Svg($"<svg xmlns=\"http://www.w3.org/2000/svg\"><metadata id=\"kyfrev-champs\">[{list.Replace("\"", "&quot;", StringComparison.Ordinal)}]</metadata></svg>");
    }

    private static string Svg(string svg) => "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));

    // --- Les équipements des schémas (34D) -----------------------------------------------------------------------------

    [TestMethod]
    public void A_schema_tells_its_devices_and_its_marking()
    {
        var schema = SchemaDevices.Read(SchemaId, Lycee)!;
        Assert.AreEqual("Réseau du lycée", schema.Title);
        Assert.IsTrue(schema.MarksNames && schema.MarksAddresses);
        Assert.IsFalse(schema.MarksVlans, "VLAN non, par défaut");
        Assert.IsEmpty(schema.Pages);
        var sw2 = schema.Devices.Single(device => device.Id == "d_sw2");
        Assert.AreEqual("SW-Étage2", sw2.Name);
        Assert.AreEqual("sw-etage2", sw2.HostName);
        Assert.AreEqual("Switch administrable", sw2.Type);
        Assert.AreEqual("10.0.99.12/24", sw2.ShownAddress);
        CollectionAssert.AreEqual(SwitchVlans, sw2.Vlans.ToArray());
        Assert.AreEqual("99", sw2.Native);
        Assert.AreEqual(2, sw2.Ports);
        var coeur = schema.Devices.Single(device => device.Id == "d_coeur");
        Assert.AreEqual("Switch de cœur", coeur.Type);
        Assert.AreEqual(3, coeur.Ports, "l'interface VLAN n'est pas un port");
        CollectionAssert.Contains(coeur.Addresses.ToList(), "10.0.20.254/24");
        Assert.AreEqual("10.0.30.21/24", schema.Devices.Single(device => device.Id == "d_pc2").ShownAddress, "sans gestion, sa première adresse");
        Assert.AreEqual(4, schema.Vlans.Count);
        Assert.AreEqual("PROFS", schema.Vlans.Single(vlan => vlan.Number == 30).Name);

        var marking = SchemaDevices.Read(SchemaId, Lycee.Replace("\"vue\": \"physique\",", "\"vue\": \"physique\", \"marquage\": {\"noms\": false, \"vlan\": true}, \"pages\": [{\"id\": \"p1\", \"nom\": \"Cœur et étages\"}, {\"id\": \"p2\"}],", StringComparison.Ordinal))!;
        Assert.IsFalse(marking.MarksNames);
        Assert.IsTrue(marking.MarksAddresses && marking.MarksVlans);
        Assert.AreEqual("Cœur et étages", marking.PageName("p1"));
        Assert.AreEqual("Page 2", marking.PageName("p2"));
        Assert.IsNull(marking.PageName(null));

        Assert.IsNull(SchemaDevices.Read(SchemaId, "{\"version\": 1}"), "l'ancien format ne marque rien");
        Assert.IsNull(SchemaDevices.Read(SchemaId, "{ cassé"));
        Assert.IsNull(SchemaDevices.Read(SchemaId, "[]"));
        Assert.AreEqual(NetworkText.UntitledSchema, SchemaDevices.Read(SchemaId, "{\"format\": 3, \"equipements\": [{\"id\": \"x\"}, {\"nom\": \"y\"}]}")!.Title);
    }

    [TestMethod]
    public void The_type_names_follow_the_catalogue_of_the_editor()
    {
        var catalogue = File.ReadAllText(Path.Combine(Repository(), "tools", "schema-editor", "src", "lib", "topologie", "catalogue.ts"));
        var pairs = System.Text.RegularExpressions.Regex.Matches(catalogue, "\\n    type: \"([^\"]+)\",[\\s\\S]*?\\n    nom: \"([^\"]+)\"")
            .Select(match => (match.Groups[1].Value, match.Groups[2].Value)).ToList();
        Assert.IsNotEmpty(pairs);
        CollectionAssert.AreEquivalent(pairs.Select(pair => pair.Item1).ToList(), DeviceTypes.Catalogue.Keys.ToList());
        foreach (var (type, name) in pairs)
        {
            Assert.AreEqual(name, DeviceTypes.Catalogue[type], type);
        }
        Assert.AreEqual("Équipement générique", DeviceTypes.NameOf("inconnu"));
        Assert.AreEqual("Switch de cœur", DeviceTypes.NameOf("switch-coeur"));
    }

    /// <summary>
    /// Les illustrations livrées avec l'application sont celles du catalogue de l'îlot (la construction les écrit) : une par
    /// type que la carte d'un équipement peut nommer, en SVG sans script ni adresse.
    /// </summary>
    [TestMethod]
    public void The_illustrations_of_the_types_come_with_the_catalogue()
    {
        CollectionAssert.AreEquivalent(DeviceTypes.Catalogue.Keys.ToList(), DeviceIllustrations.Types.ToList());
        foreach (var type in DeviceIllustrations.Types)
        {
            var svg = DeviceIllustrations.SvgOf(type)!;
            StringAssert.StartsWith(svg, "<svg xmlns=\"http://www.w3.org/2000/svg\"", StringComparison.Ordinal);
            Assert.IsFalse(svg.Contains("<script", StringComparison.OrdinalIgnoreCase) || svg.Contains("href=", StringComparison.OrdinalIgnoreCase), type);
        }
        Assert.AreEqual(DeviceIllustrations.SvgOf("generique"), DeviceIllustrations.SvgOf("inconnu"), "un type inconnu : l'équipement générique, comme dans l'éditeur");
        Assert.AreNotEqual(DeviceIllustrations.SvgOf("switch"), DeviceIllustrations.SvgOf("routeur"));
    }

    private static string Repository()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "KyfRev.slnx")))
            {
                return folder.FullName;
            }
        }
        throw new InvalidOperationException("Dépôt introuvable.");
    }

    [TestMethod]
    public void Only_exact_names_addresses_and_vlans_with_their_word_are_marked()
    {
        var schema = SchemaDevices.Read(SchemaId, Lycee)! with { MarksVlans = true };
        const string body = """
            Le switch SW-Étage2 (10.0.99.12) porte le VLAN 30 jusqu'au PC-Prof ; sw-etage2 répond en 10.0.99.12/24.
            Le switch de l'étage 2, le numéro 30 seul, 10.0.99.120, SW-Étage2-bis et vlan 99 aussi.

            ```
            SW-Étage2 dans du code
            ```

            # Autre partie

            SW-Étage2 encore.
            """;
        var map = TextMap.Of(SheetRenderer.Render(body, "Fiche"));
        var marks = DeviceMentions.Find(map, [schema], []);
        var texts = marks.Select(mark => map.Text[mark.Start..mark.End]).ToList();
        CollectionAssert.AreEqual(Marked, texts);
        Assert.AreEqual(MentionKind.HostName, marks[4].Targets.Single().Kind);
        Assert.AreEqual(30, marks[2].Targets.Single().Vlan!.Number);
        Assert.AreEqual("d_sw2", marks[1].Targets.Single().Device!.Id);

        // Ce qui est déjà marqué ne l'est pas deux fois ; sans VLAN au réglage, « VLAN 30 » ne l'est pas.
        var taken = DeviceMentions.Find(map, [SchemaDevices.Read(SchemaId, Lycee)!], [(marks[0].Start, marks[0].End)]);
        Assert.IsFalse(taken.Any(mark => mark.Start == marks[0].Start));
        Assert.IsFalse(taken.Any(mark => map.Text[mark.Start..mark.End].StartsWith("VLAN", StringComparison.OrdinalIgnoreCase)));
        Assert.IsEmpty(DeviceMentions.Find(map, [schema with { MarksNames = false, MarksAddresses = false, MarksVlans = false }], []), "un schéma de TP peut ne rien marquer");

        // Une adresse présente dans deux schémas : les deux.
        var other = schema with { Id = "s_autre", Title = "Autre réseau" };
        Assert.HasCount(2, DeviceMentions.Find(map, [schema, other], [])[1].Targets);
        Assert.AreEqual("nom, nom d'hôte, adresse, VLAN", DeviceMentions.KindsOf([MentionKind.Vlan, MentionKind.Address, MentionKind.Name, MentionKind.HostName, MentionKind.Name]));
    }

    [TestMethod]
    public void Exact_terms_skip_what_is_too_short_or_not_a_number_for_a_vlan()
    {
        var map = TextMap.Of(SheetRenderer.Render("A et VLAN x et AB.", "Fiche"));
        Assert.HasCount(1, ExactTerms.Find(map, [new ExactTerm("a", "A"), new ExactTerm("v", "x", IsVlan: true), new ExactTerm("ab", " AB ")], []));
        Assert.IsEmpty(ExactTerms.Find(TextMap.Of(SheetRenderer.Render(string.Empty, "Fiche")), [new ExactTerm("ab", "AB")], []));
        Assert.ThrowsExactly<ArgumentNullException>(() => ExactTerms.Find(null!, [], []));
    }

    [TestMethod]
    public void The_texts_of_the_fields_and_the_card()
    {
        Assert.AreEqual("15 champs cachés · 2 dévoilés", NetworkText.FieldsCount(15, 2));
        Assert.AreEqual("1 champ caché · 0 dévoilé", NetworkText.FieldsCount(1, 0));
        Assert.AreEqual("masquée", NetworkText.HiddenState("adresse:d"));
        Assert.AreEqual("masquée", NetworkText.HiddenState("interface:l:port-a"));
        Assert.AreEqual("masqués", NetworkText.HiddenState("vlan-tagues:l"));
        Assert.AreEqual("masqué", NetworkText.HiddenState("nom:d"));
        Assert.AreEqual("Adresse de SW-Étage2, masquée", NetworkText.FieldName("Adresse de SW-Étage2", "masquée"));
        Assert.AreEqual("VLAN 10, 20, 30 · natif 99 · 26 ports", NetworkText.VlanLine(["10", "20", "30"], "99", 26));
        Assert.AreEqual("1 port", NetworkText.VlanLine([], null, 1));
        Assert.AreEqual("Réseau › Étage", NetworkText.Where("Réseau", "Étage"));
        Assert.AreEqual("VLAN 30", NetworkText.VlanTitle(30, " "));
        Assert.AreEqual("VLAN 30 · PROFS", NetworkText.VlanTitle(30, "PROFS"));
        Assert.Contains("R pour taper", NetworkText.FieldHint("X"));
        Assert.AreEqual("Votre réponse : X", NetworkText.AnswerField("X"));
    }

    [TestMethod]
    public void A_sheet_opens_a_schema_on_a_device_or_its_troubleshooting()
    {
        Assert.AreEqual("""{"kind":"open","id":"s_x"}""", new SchemaOpening("s_x").ToJson());
        Assert.AreEqual("""{"kind":"open","id":"s_x","equipement":"d_1","page":"p_2"}""", new SchemaOpening("s_x", "d_1", "p_2").ToJson());
        Assert.AreEqual("""{"kind":"open","id":"s_x","depannage":true}""", new SchemaOpening("s_x", Troubleshoot: true).ToJson());
    }

    // --- Les trous des champs ------------------------------------------------------------------------------------------

    [TestMethod]
    public void The_fields_of_a_schema_are_holes_revealed_together()
    {
        var holes = new TextHoles { IsActive = true };
        var changes = 0;
        holes.Changed += (_, _) => changes++;
        holes.Set([new TextHole("partie:0", 0, 10, null), new TextHole(SheetDocumentViewer.NetworkKey(0, "adresse:d"), 20, 20, null) { Expected = "10.0.0.1" }, new TextHole(SheetDocumentViewer.NetworkKey(0, "nom:d"), 20, 20, null)]);
        Assert.IsTrue(holes.All[1].IsNetwork);
        Assert.IsFalse(holes.All[0].IsNetwork);
        Assert.IsTrue(holes.IsBySection, "les champs ne changent pas le mode de la fiche");
        changes = 0;
        holes.Reveal([SheetDocumentViewer.NetworkKey(0, "adresse:d"), SheetDocumentViewer.NetworkKey(0, "nom:d")]);
        Assert.AreEqual(1, changes, "un seul changement pour tout dévoiler");
        holes.Reveal([SheetDocumentViewer.NetworkKey(0, "nom:d")]);
        Assert.AreEqual(1, changes, "rien de nouveau, rien ne change");
        Assert.AreEqual("10.0.0.1", SheetDocumentViewer.ExpectedOf(holes.All[1], string.Empty), "un champ apporte ce qu'il cache");
    }

    // --- Le pont de l'îlot : fiches qui en parlent -----------------------------------------------------------------

    [TestMethod]
    public async Task The_island_asks_the_sheets_about_a_device_and_opens_one_where_it_is_cited()
    {
        using var vaults = new TestVaults(AppMode.Development);
        Assert.IsNotNull(vaults.App.Vaults.Create(vaults.PathOf("Coffre")).Vault);
        var opened = new List<string>();
        var at = new List<(string, int, int)>();
        var bridge = new SchemaBridge(new SchemaUseCases(vaults.App.Host), vaults.Picker, () => null, opened.Add)
        {
            SheetsAbout = (schema, device) => Task.FromResult<IReadOnlyList<DeviceSheet>>([new DeviceSheet("f_1", $"{schema}/{device}", "nom, adresse", 4, 13)]),
            OpenSheetAt = (sheet, start, end) => at.Add((sheet, start, end)),
        };
        var answer = JsonNode.Parse((await bridge.ReceiveAsync("""{"kind":"call","id":1,"method":"fichesEquipement","args":["s_x","d_1"]}"""))!)!;
        Assert.AreEqual("""[{"id":"f_1","titre":"s_x/d_1","quoi":"nom, adresse","debut":4,"fin":13}]""", answer["value"]!.ToJsonString());
        await bridge.ReceiveAsync("""{"kind":"call","id":2,"method":"ouvrirFicheA","args":["f_1",4,13]}""");
        Assert.AreEqual(("f_1", 4, 13), at.Single());

        // Sans rien pour chercher ni pour ouvrir à un endroit : une liste vide, et la fiche s'ouvre au début.
        var bare = new SchemaBridge(new SchemaUseCases(vaults.App.Host), vaults.Picker, () => null, opened.Add);
        var empty = JsonNode.Parse((await bare.ReceiveAsync("""{"kind":"call","id":3,"method":"fichesEquipement","args":["s_x","d_1"]}"""))!)!;
        Assert.AreEqual("[]", empty["value"]!.ToJsonString());
        await bare.ReceiveAsync("""{"kind":"call","id":4,"method":"ouvrirFicheA","args":["f_2",1,2]}""");
        CollectionAssert.AreEqual(Opened, opened);
    }

    [TestMethod]
    public void The_sheets_that_name_a_device_are_found_in_the_vault()
    {
        using var vaults = new TestVaults(AppMode.Development);
        Assert.IsNotNull(vaults.App.Vaults.Create(vaults.PathOf("Coffre")).Vault);
        var schemas = new SchemaUseCases(vaults.App.Host);
        var created = schemas.Create(Lycee.Replace(SchemaId, string.Empty, StringComparison.Ordinal)).Value.Id;
        var sheets = vaults.App.Sheets;
        string Sheet(string title, string body)
        {
            var id = sheets.Create("Réseau", title, null).Value;
            Assert.IsTrue(vaults.App.Editing.Save(id, body, sheets.Open(id).Value.Fingerprint, 1).Succeeded);
            return id;
        }
        var trunks = Sheet("Fiche 12 — VLAN et trunks", "Le switch SW-Étage2 (10.0.99.12) porte le VLAN 30.\n");
        Sheet("TP 3 — Câbler l'étage 2", "On se connecte à sw-etage2 en SSH.\n");
        Sheet("Sans rapport", "Le switch de l'étage 2.\n");
        Sheet("Dans le code", "```\nSW-Étage2\n```\n");

        var found = DeviceSheets.Find(schemas, sheets, created, "d_sw2");
        CollectionAssert.AreEqual(Naming, found.Select(sheet => sheet.Title).ToArray());
        Assert.AreEqual(("nom, adresse", trunks), (found[0].Kinds, found[0].Id));
        Assert.AreEqual("nom d'hôte", found[1].Kinds);
        Assert.IsLessThan(found[0].End, found[0].Start);
        Assert.IsEmpty(DeviceSheets.Find(schemas, sheets, created, "d_absent"));
        Assert.IsEmpty(DeviceSheets.Find(schemas, sheets, "s_01JQZ8S7ZK4V3H2N8M6X5W9AAA", "d_sw2"));
    }

    [TestMethod]
    public void The_index_reads_a_schema_again_only_when_it_has_changed()
    {
        using var vaults = new TestVaults(AppMode.Development);
        Assert.IsNotNull(vaults.App.Vaults.Create(vaults.PathOf("Coffre")).Vault);
        var schemas = new SchemaUseCases(vaults.App.Host);
        schemas.Create(Lycee.Replace(SchemaId, string.Empty, StringComparison.Ordinal));
        schemas.Create("{\"version\": 1, \"titre\": \"Ancien\"}");
        var index = new SchemaDeviceIndex();
        var first = index.Of(schemas);
        Assert.HasCount(1, first, "l'ancien format ne marque rien");
        Assert.AreSame(first[0], index.Of(schemas)[0], "gardé tant qu'il ne change pas");
    }
}
