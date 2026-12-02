using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// La planche 37B dans l'éditeur des schémas : « Importer… » ouvre un fichier Visio (.vsdx) sans Visio, avec le même compte
/// rendu que draw.io (« Avant de garder ») et le tableau de ses formes inconnues ; « Les montrer sur le plan » ; un ancien
/// .vsd reçoit la phrase qui dit quoi en faire. Le fichier est écrit à la main ici, comme dans les essais de l'îlot.
/// </summary>
public sealed partial class SchemasPageTests
{
    private const string VisioNs = "xmlns=\"http://schemas.microsoft.com/office/visio/2012/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"";

    private static string VisioCell(string n, double v) => string.Create(CultureInfo.InvariantCulture, $"<Cell N=\"{n}\" V=\"{v}\"/>");

    private static string VisioPose(double x, double y, double l = 0.5, double h = 0.4) => VisioCell("PinX", x) + VisioCell("PinY", y) + VisioCell("Width", l) + VisioCell("Height", h);

    private static string VisioRels(params (string Id, string Target)[] liens) =>
        "<?xml version=\"1.0\" encoding=\"utf-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
        + string.Concat(liens.Select(l => $"<Relationship Id=\"{l.Id}\" Type=\"page\" Target=\"{l.Target}\"/>"))
        + "</Relationships>";

    /// <summary>Une forme posée d'un maître, avec son texte.</summary>
    private static string VisioForme(int id, int maitre, string nomU, double x, double y, string texte, string donnees = "") =>
        string.Create(CultureInfo.InvariantCulture, $"<Shape ID=\"{id}\" NameU=\"{nomU}.{id}\" Type=\"Shape\" Master=\"{maitre}\">{VisioPose(x, y)}{donnees}<Text>{texte}</Text></Shape>");

    /// <summary>Un connecteur de (x1, y1) à (x2, y2), en pouces ; ses collages sont à part (VisioColle).</summary>
    private static string VisioConnecteur(int id, double x1, double y1, double x2, double y2) =>
        string.Create(CultureInfo.InvariantCulture, $"<Shape ID=\"{id}\" NameU=\"Dynamic connector.{id}\" Type=\"Shape\" Master=\"5\">{VisioCell("PinX", (x1 + x2) / 2)}{VisioCell("PinY", (y1 + y2) / 2)}{VisioCell("BeginX", x1)}{VisioCell("BeginY", y1)}{VisioCell("EndX", x2)}{VisioCell("EndY", y2)}</Shape>");

    private static string VisioColle(int connecteur, int de, int vers) =>
        $"<Connect FromSheet=\"{connecteur}\" FromCell=\"BeginX\" ToSheet=\"{de}\"/><Connect FromSheet=\"{connecteur}\" FromCell=\"EndX\" ToSheet=\"{vers}\"/>";

    /// <summary>
    /// « Réseau siège.vsdx » : le rez-de-chaussée (un switch avec ses données, un routeur, un conteneur, deux Catalyst, un lecteur
    /// de badges, une image) et l'étage 1 (deux bornes, un écran de salle) ; l'arrière-plan « Cartouche ».
    /// </summary>
    private static byte[] VisioDeReference()
    {
        var donnees = "<Section N=\"Property\"><Row N=\"IPAddress\"><Cell N=\"Value\" V=\"10.1.1.2\"/></Row><Row N=\"SubnetMask\"><Cell N=\"Value\" V=\"255.255.255.0\"/></Row><Row N=\"NetworkName\"><Cell N=\"Value\" V=\"sw-rdc\"/></Row></Section>";
        var maitres = new[] { (1, "Switch", "Commutateur"), (2, "Router", "Routeur"), (3, "Catalyst 9300-48P", "Catalyst 9300-48P"), (4, "Badge reader", "Lecteur de badges"), (5, "Dynamic connector", "Connecteur dynamique"), (6, "Container 1", "Conteneur 1"), (7, "Wireless access point", "Point d'accès"), (8, "Room display", "Écran de salle") };
        var page1 = $"<?xml version=\"1.0\" encoding=\"utf-8\"?><PageContents {VisioNs}><Shapes>"
            + $"<Shape ID=\"3\" NameU=\"Container 1\" Type=\"Shape\" Master=\"6\">{VisioPose(3, 2.5, 4.5, 2.6)}<Text>Bureaux nord</Text></Shape>"
            + VisioForme(1, 1, "Switch", 2, 6.5, "SW-RDC", donnees) + VisioForme(2, 2, "Router", 5.5, 6.5, "R-RDC")
            + VisioForme(4, 3, "Catalyst 9300-48P", 1.5, 2, "SW-B1") + VisioForme(5, 3, "Catalyst 9300-48P", 3.5, 2, "SW-B2") + VisioForme(6, 4, "Badge reader", 4.8, 2, "Lecteur de badges")
            + VisioConnecteur(10, 2.25, 6.5, 5.25, 6.5) + VisioConnecteur(11, 1.5, 2.2, 2, 6.3) + VisioConnecteur(12, 3.5, 2.2, 2, 6.3) + VisioConnecteur(13, 8, 1, 9, 1.5)
            + $"<Shape ID=\"40\" Type=\"Foreign\">{VisioPose(9, 6, 1.2, 0.9)}<ForeignData ForeignType=\"Bitmap\"><Rel r:id=\"rId1\"/></ForeignData></Shape>"
            + "</Shapes><Connects>" + VisioColle(10, 1, 2) + VisioColle(11, 4, 1) + VisioColle(12, 5, 1) + "</Connects></PageContents>";
        var page2 = $"<?xml version=\"1.0\" encoding=\"utf-8\"?><PageContents {VisioNs}><Shapes>"
            + VisioForme(1, 7, "Wireless access point", 2, 6, "AP-E1-01") + VisioForme(2, 7, "Wireless access point", 6, 6, "AP-E1-02") + VisioForme(3, 8, "Room display", 7, 3, "Écran de salle")
            + "</Shapes></PageContents>";
        var pages = $"<?xml version=\"1.0\" encoding=\"utf-8\"?><Pages {VisioNs}>"
            + $"<Page ID=\"0\" NameU=\"Page-1\" Name=\"Rez-de-chaussée\"><PageSheet>{VisioCell("PageHeight", 8.5)}</PageSheet><Rel r:id=\"rId1\"/></Page>"
            + $"<Page ID=\"1\" NameU=\"Page-2\" Name=\"Étage 1\"><PageSheet>{VisioCell("PageHeight", 8.5)}</PageSheet><Rel r:id=\"rId2\"/></Page>"
            + $"<Page ID=\"2\" NameU=\"Cartouche\" Name=\"Cartouche\" Background=\"1\"><Rel r:id=\"rId3\"/></Page></Pages>";
        var parties = new List<(string Nom, byte[] Contenu)>
        {
            ("[Content_Types].xml", Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"utf-8\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"/>")),
            ("visio/document.xml", Encoding.UTF8.GetBytes($"<?xml version=\"1.0\" encoding=\"utf-8\"?><VisioDocument {VisioNs}/>")),
            ("visio/masters/masters.xml", Encoding.UTF8.GetBytes($"<?xml version=\"1.0\" encoding=\"utf-8\"?><Masters {VisioNs}>" + string.Concat(maitres.Select(m => $"<Master ID=\"{m.Item1}\" NameU=\"{m.Item2}\" Name=\"{m.Item3}\"><Rel r:id=\"rId{m.Item1}\"/></Master>")) + "</Masters>")),
            ("visio/masters/_rels/masters.xml.rels", Encoding.UTF8.GetBytes(VisioRels([.. maitres.Select(m => ($"rId{m.Item1}", $"master{m.Item1}.xml"))]))),
            ("visio/pages/pages.xml", Encoding.UTF8.GetBytes(pages)),
            ("visio/pages/_rels/pages.xml.rels", Encoding.UTF8.GetBytes(VisioRels(("rId1", "page1.xml"), ("rId2", "page2.xml"), ("rId3", "page3.xml")))),
            ("visio/pages/page1.xml", Encoding.UTF8.GetBytes(page1)),
            ("visio/pages/_rels/page1.xml.rels", Encoding.UTF8.GetBytes(VisioRels(("rId1", "../media/image1.png")))),
            ("visio/pages/page2.xml", Encoding.UTF8.GetBytes(page2)),
            ("visio/pages/page3.xml", Encoding.UTF8.GetBytes($"<?xml version=\"1.0\" encoding=\"utf-8\"?><PageContents {VisioNs}><Shapes/></PageContents>")),
            ("visio/media/image1.png", Convert.FromBase64String(OnePixel)),
        };
        foreach (var (numero, _, _) in maitres)
        {
            var contenu = numero switch
            {
                5 => VisioCell("BeginX", 0) + VisioCell("EndX", 1),
                6 => "<Section N=\"User\"><Row N=\"msvStructureType\"><Cell N=\"Value\" V=\"Container\"/></Row></Section>",
                _ => VisioCell("Width", 0.5) + VisioCell("Height", 0.4),
            };
            parties.Add(($"visio/masters/master{numero}.xml", Encoding.UTF8.GetBytes($"<?xml version=\"1.0\" encoding=\"utf-8\"?><MasterContents {VisioNs}><Shapes><Shape ID=\"5\" Type=\"Shape\">{contenu}</Shape></Shapes></MasterContents>")));
        }
        using var flux = new MemoryStream();
        using (var archive = new ZipArchive(flux, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (nom, contenu) in parties)
            {
                using var entree = archive.CreateEntry(nom, CompressionLevel.Optimal).Open();
                entree.Write(contenu);
            }
        }
        return flux.ToArray();
    }

    [EngineTest]
    [DataRow(ThemeKind.Light, 1280d)]
    [DataRow(ThemeKind.Dark, 470d)]
    [DataRow(ThemeKind.HighContrast, 1280d)]
    public void A_visio_file_comes_in_with_its_report_its_unknown_shapes_to_choose_and_its_pages(ThemeKind theme, double width)
    {
        using var scene = new IslandScene(Text, theme: theme);
        var suffix = $"{theme switch { ThemeKind.Dark => "sombre", ThemeKind.HighContrast => "contraste", _ => "clair" }}-{width.ToString(CultureInfo.InvariantCulture)}";
        var visio = scene.Outside("Réseau siège.vsdx");
        File.WriteAllBytes(visio, VisioDeReference());
        var ancien = scene.Outside("Réseau 2019.vsd");
        File.WriteAllBytes(ancien, [0xD0, 0xCF, 0x11, 0xE0]);
        var page = (SchemasPageViewModel)scene.Page.DataContext;
        if (width < 600)
        {
            Narrow(scene);
        }
        else
        {
            scene.Page.Width = width;
            TestShell.Flush();
        }
        OpenEditor(scene);
        // Les choix retenus vivent sur le poste (le stockage du moteur) : un essai d'avant n'en laisse aucun.
        scene.Script("localStorage.removeItem('kyfrev.schemas.choix-visio')");
        var fits = "(() => { const d = document.querySelector('dialog[open]'); const r = d.getBoundingClientRect(); return r.left >= 0 && r.right <= innerWidth && r.bottom <= innerHeight && d.scrollWidth <= d.clientWidth; })()";
        void Import()
        {
            // À 470 pixels, « Importer… » est sous « Plus ».
            scene.Script("(() => { const b = [...document.querySelectorAll('dialog.editeur-topologie button')].find((b) => b.textContent.trim() === 'Importer…' && b.getBoundingClientRect().width > 0); if (b) { b.click(); return; } [...document.querySelectorAll('dialog.editeur-topologie button')].find((b) => b.textContent.trim() === 'Plus').click(); })()");
            scene.WaitFor("document.querySelector('dialog.dialogue-import[open]') !== null || [...document.querySelectorAll('.menu[role=menu] button')].some((b) => b.textContent.trim() === 'Importer…')");
            scene.Script("[...document.querySelectorAll('.menu[role=menu] button')].find((b) => b.textContent.trim() === 'Importer…')?.click()");
            scene.WaitFor("document.querySelector('dialog.dialogue-import[open]') !== null");
        }

        // « Importer… » accepte le .vsdx ; un ancien .vsd reçoit la phrase qui dit quoi en faire.
        Import();
        var dialogue = TextOf(scene, "document.querySelector('dialog.dialogue-import').textContent");
        StringAssert.Contains(dialogue, "ou Visio (.vsdx)", StringComparison.Ordinal);
        StringAssert.Contains(dialogue, "Un ancien fichier Visio (.vsd) ne se lit pas : dans Visio, « Enregistrer sous », type « Dessin Visio (*.vsdx) ».", StringComparison.Ordinal);
        Assert.AreEqual("true", scene.Script(fits), "la fenêtre d'import tient dans la fenêtre");
        Settle(scene);
        scene.Picture($"schemas-visio-importer-{suffix}");
        page.PickSchemaFile = () => ancien;
        scene.Script("document.querySelector('dialog.dialogue-import form').requestSubmit()");
        scene.WaitFor("document.querySelector('.editeur-topologie .annonce')?.textContent.includes('.vsd) ne se lit pas')");

        // Un .vsdx : le compte rendu, avant de garder ; rien n'entre avant « Garder ».
        page.PickSchemaFile = () => visio;
        Import();
        scene.Script("document.querySelector('dialog.dialogue-import form').requestSubmit()");
        scene.WaitFor("document.querySelector('dialog.compte-rendu-import[open] table.inconnues') !== null");
        var rendu = JsonSerializer.Deserialize<string>(scene.Script("document.querySelector('dialog.compte-rendu-import').innerText"))!;
        foreach (var ligne in new[]
        {
            "Avant de garder", "« Réseau siège.vsdx » · 2 pages : Rez-de-chaussée, Étage 1", "Ce qui entre", "8 équipements, dont 4 reconnus à leur forme Visio",
            "3 câbles, tirés des connecteurs, droits comme dans le fichier", "1 adresse et 1 nom d'hôte, lus dans les données des formes", "1 conteneur devenu une zone, 0 texte",
            "À choisir : 3 formes inconnues, 4 sur le plan", "Les montrer sur le plan", "Retenir ces choix pour les prochains imports Visio", "À regarder",
            "1 connecteur sans extrémité, laissé de côté", "1 image, posée comme image", "L'arrière-plan « Cartouche », les calques, les couleurs et les polices de Visio ne sont pas repris",
            "Annuler l'import", "Garder",
        })
        {
            StringAssert.Contains(rendu, ligne, StringComparison.Ordinal);
        }
        Assert.AreEqual("Catalyst 9300-48P|2|switch|proposé : « Catalyst »;Lecteur de badges|1|generique|;Écran de salle|1|generique|", TextOf(scene, "[...document.querySelectorAll('table.inconnues tbody tr')].map((r) => [r.querySelector('th').textContent, r.querySelector('.nombre').textContent, r.querySelector('select').value, r.querySelector('.origine').textContent].join('|')).join(';')"));
        Assert.AreEqual("Catalyst 9300-48P, 2 sur le plan, devient", TextOf(scene, "document.querySelector('table.inconnues select').getAttribute('aria-label')"));
        Assert.AreEqual("false", scene.Script("document.querySelector('dialog.compte-rendu-import .retenir input').checked"), "La case est décochée.");
        Assert.HasCount(1, scene.Schemas.Schemas().Value, "Rien n'entre avant « Garder ».");

        // Le lecteur de badges devient un équipement IoT ; ces choix se retiennent.
        scene.Script("(() => { const s = document.querySelectorAll('table.inconnues select')[1]; s.value = 'iot'; s.dispatchEvent(new Event('change', { bubbles: true })); })()");
        scene.Script("document.querySelector('dialog.compte-rendu-import .retenir input').click()");
        Assert.AreEqual("true", scene.Script(fits), "le compte rendu tient dans la fenêtre");
        Settle(scene);
        scene.Picture($"schemas-visio-compte-rendu-{suffix}");

        // « Les montrer sur le plan » : la page telle qu'importée, ses formes inconnues entourées.
        scene.Script("[...document.querySelectorAll('dialog.compte-rendu-import button')].find((b) => b.textContent.trim() === 'Les montrer sur le plan').click()");
        scene.WaitFor("document.querySelector('dialog.compte-rendu-import .apercu svg') !== null");
        Assert.AreEqual(3, Count(scene, "dialog.compte-rendu-import .apercu .inconnue"));
        StringAssert.Contains(TextOf(scene, "document.querySelector('dialog.compte-rendu-import .entete-apercu').textContent"), "3 formes inconnues ici, entourées", StringComparison.Ordinal);
        Assert.AreEqual("Rez-de-chaussée 5|Étage 1 3", TextOf(scene, "[...document.querySelectorAll('dialog.compte-rendu-import .pages-apercu button')].map((b) => b.textContent.trim().replace(/\\s+/g, ' ')).join('|')"));
        Settle(scene);
        scene.Picture($"schemas-visio-montrer-{suffix}");
        scene.Script("[...document.querySelectorAll('dialog.compte-rendu-import button')].find((b) => b.textContent.trim() === 'Revenir au compte rendu').click()");
        scene.WaitFor("document.querySelector('dialog.compte-rendu-import table.inconnues') !== null");
        Assert.AreEqual("iot", TextOf(scene, "document.querySelectorAll('table.inconnues select')[1].value"), "Le choix fait reste.");

        // « Garder » : le schéma entre, son image dans schemas/images/, le lecteur de badges en IoT ; le choix est retenu.
        scene.Script("[...document.querySelectorAll('dialog.compte-rendu-import button')].find((b) => b.textContent.trim() === 'Garder').click()");
        UiThread.Until(() => scene.Schemas.Schemas().Value.Count == 2, TimeSpan.FromSeconds(30));
        var importe = scene.Schemas.Schemas().Value.Single(s => s.Title == "Réseau siège");
        var schema = JsonNode.Parse(scene.Schemas.Read(importe.Id).Value.Text)!;
        Assert.AreEqual(3, schema["format"]!.GetValue<int>());
        Assert.AreEqual("iot", schema["equipements"]!.AsArray().Single(e => e!["nom"]!.GetValue<string>() == "Lecteur de badges")!["type"]!.GetValue<string>());
        Assert.AreEqual("10.1.1.2/24", schema["equipements"]!.AsArray().Single(e => e!["nom"]!.GetValue<string>() == "SW-RDC")!["gestion"]!["adresse"]!.GetValue<string>());
        Assert.IsTrue(File.Exists(Path.Combine(scene.Outside("Coffre"), "schemas", "images", "reseau-siege-image1.png")));
        StringAssert.Contains(TextOf(scene, "localStorage.getItem('kyfrev.schemas.choix-visio')"), "\"lecteur de badges\":\"iot\"", StringComparison.Ordinal);
    }
}
