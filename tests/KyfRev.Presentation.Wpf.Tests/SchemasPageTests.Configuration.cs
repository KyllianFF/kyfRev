using System.IO;
using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

// Exporter une configuration (59B, lot 6B) : le squelette Cisco IOS de ce que le schéma sait, dans un onglet du tiroir et
// dans « Exporter… », et les écarts avec une running-config jointe, sur ce que le schéma sait seulement (E1).
public sealed partial class SchemasPageTests
{
    private const string RunningSw1 =
        "hostname SW-1\n!\ninterface GigabitEthernet1/1\n switchport mode trunk\n switchport trunk allowed vlan 10\n!\ninterface GigabitEthernet1/3\n switchport mode access\n switchport access vlan 30\n!\ninterface GigabitEthernet1/9\n switchport mode trunk\n!\nline vty 0 4\n password secret\nend\n";

    /** La salle, avec deux VLAN, un trunk et un port d'accès réglés sur SW 1, et sa gestion. */
    private static string SalleReglee()
    {
        var schema = JsonNode.Parse(SalleServeursEmmelee())!.AsObject();
        schema["vlans"] = new JsonArray(
            new JsonObject { ["id"] = "v10", ["numero"] = 10, ["nom"] = "Bureaux", ["sousReseaux"] = new JsonArray() },
            new JsonObject { ["id"] = "v20", ["numero"] = 20, ["nom"] = "Serveurs", ["sousReseaux"] = new JsonArray() });
        var sw1 = schema["equipements"]!.AsArray().Single(e => (string)e!["id"]! == "sw1")!.AsObject();
        var ports = sw1["interfaces"]!.AsArray();
        ports[0]!["vlan"] = new JsonObject { ["mode"] = "trunk", ["tagues"] = "10,20" };
        ports[2]!["vlan"] = new JsonObject { ["mode"] = "acces", ["acces"] = 20 };
        sw1["gestion"] = new JsonObject { ["vlan"] = 99, ["adresse"] = "10.0.99.11/24" };
        sw1["passerelle"] = "10.0.99.1";
        return schema.ToJsonString();
    }

    [EngineTest]
    [DataRow(ThemeKind.Light, 1300)]
    [DataRow(ThemeKind.Dark, 1300)]
    [DataRow(ThemeKind.Slate, 1300)]
    [DataRow(ThemeKind.Slate, 470)]
    public void A_switch_has_a_configuration_tab_with_its_skeleton_and_the_gaps_with_its_attached_config(ThemeKind theme, int width)
    {
        using var scene = new IslandScene(SalleReglee(), theme: theme);
        if (width < 600)
        {
            scene.Page.Height = 540;
            Narrow(scene);
        }
        var id = OpenInAdvancedMode(scene);
        Assert.IsTrue(scene.Schemas.AttachConfig(id, "sw1", "running-config", "collee", RunningSw1).Succeeded);
        var before = scene.Schemas.Read(id).Value.Text;
        var folder = scene.Outside("Configurations");
        Directory.CreateDirectory(folder);
        const string tab = ".proprietes [data-onglet=configuration][role=tab]";

        // Un serveur n'a pas d'onglet « Configuration » ; un switch, si.
        ChooseOnPlan(scene, "sp1");
        scene.WaitFor("document.querySelector('.proprietes [data-onglet=inventaire][role=tab]') !== null");
        Assert.AreEqual(0, Count(scene, tab));
        ChooseOnPlan(scene, "sw1");
        scene.WaitFor("document.querySelector('" + tab + "') !== null");
        Assert.AreEqual("Général|Ports12|Réseau0|Inventaire|Configuration", TextOf(scene, "[...document.querySelectorAll('.proprietes [role=tab]')].map((t) => t.textContent.trim()).join('|')"));
        scene.Script("document.querySelector('" + tab + "').click()");
        scene.WaitFor("document.querySelector('[data-squelette]')?.textContent.includes('hostname SW-1') === true && document.querySelector('[data-ecarts]') !== null && document.querySelector('[data-ecarts]').dataset.ecarts !== 'sans'");

        var skeleton = TextOf(scene, "document.querySelector('[data-squelette]').textContent");
        StringAssert.StartsWith(skeleton, "! SW-1 - squelette tire du schema \"Salle serveurs\"", StringComparison.Ordinal);
        foreach (var line in new[] { "vlan 10\n name Bureaux", "vlan 20\n name Serveurs", "interface GigabitEthernet1/1\n description vers SwitchTST01 1/3\n switchport mode trunk\n switchport trunk allowed vlan 10,20", "interface GigabitEthernet1/3\n switchport mode access\n switchport access vlan 20", "interface Vlan99\n ip address 10.0.99.11 255.255.255.0", "ip default-gateway 10.0.99.1" })
        {
            StringAssert.Contains(skeleton, line, StringComparison.Ordinal);
        }

        // Les écarts avec la configuration jointe : trois, sur ce que le schéma sait ; le mot de passe n'y est pas comparé.
        Assert.AreEqual("3", TextOf(scene, "document.querySelector('[data-ecarts]').dataset.ecarts"));
        Assert.AreEqual(
            "Gi1/1 · VLAN autorisés|Gi1/3 · VLAN d'accès|Gi1/9 · trunk",
            TextOf(scene, "[...document.querySelectorAll('[data-ecart] b')].map((b) => b.textContent).join('|')"));
        Assert.AreEqual("Le schéma dit 20 (Serveurs), la configuration dit 30.", TextOf(scene, "document.querySelector('[data-ecart=\"VLAN d\\'accès\"] span').textContent"));
        // « Montrer » : seulement pour un port câblé ; le tiroir reste ouvert sur la configuration.
        Assert.AreEqual(1, Count(scene, "[data-ecart] [data-geste=montrer-ecart]"));
        scene.Script("document.querySelector('[data-ecart] [data-geste=montrer-ecart]').click()");
        Assert.AreEqual(1, Count(scene, "[data-configuration]"));
        Settle(scene);
        scene.Picture($"schemas-configuration-{ThemeName(theme)}-{width}");

        // « Enregistrer (.txt)… » : le fichier, en ASCII, sous le nom de l'équipement.
        scene.Picker.Answers.Enqueue(folder);
        scene.Script("document.querySelector('[data-geste=enregistrer-configuration]').click()");
        UiThread.Until(() => File.Exists(Path.Combine(folder, "SW 1.txt")), TimeSpan.FromSeconds(30));
        var written = File.ReadAllText(Path.Combine(folder, "SW 1.txt"));
        Assert.AreEqual(skeleton.Replace("\r\n", "\n", StringComparison.Ordinal), written.Replace("\r\n", "\n", StringComparison.Ordinal));
        Assert.IsTrue(written.All(c => c < 128), "rien hors ASCII");
        scene.WaitFor("document.querySelector('[data-configuration] [role=status]').textContent.includes('Enregistré')");
        Assert.AreEqual(before, scene.Schemas.Read(id).Value.Text);
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Slate)]
    public void Export_offers_a_text_configuration_per_chosen_device(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleReglee(), theme: theme);
        var id = OpenInAdvancedMode(scene);
        var before = scene.Schemas.Read(id).Value.Text;
        var folder = scene.Outside("Squelettes");
        Directory.CreateDirectory(folder);
        scene.Script("document.querySelector('button.outil[title^=Exporter]').click()");
        scene.WaitFor("document.querySelector('dialog[open] input[value=config]') !== null");
        scene.Script("document.querySelector('dialog[open] input[value=config]').click()");
        scene.WaitFor("document.querySelector('dialog[open] [data-apercu-config]') !== null");

        // Les sept équipements qui ont des ports réglés, tous choisis ; l'aperçu du premier.
        Assert.AreEqual("7", TextOf(scene, "document.querySelector('dialog[open] [data-configurables]').dataset.configurables"));
        Assert.AreEqual("RTR-01|SwitchTST02|SwitchTST01|SW 1|SW 2|SW 3|SW 4", TextOf(scene, "[...document.querySelectorAll('dialog[open] .equipement-config span:nth-of-type(1)')].map((s) => s.textContent).join('|')"));
        StringAssert.Contains(TextOf(scene, "document.querySelector('dialog[open] [data-apercu-config]').textContent"), "hostname RTR-01", StringComparison.Ordinal);
        Assert.AreEqual("Exporter 7 fichiers…", TextOf(scene, "document.querySelector('dialog[open] button[type=submit]').textContent.trim()"));
        Assert.AreEqual(0, Count(scene, "dialog[open] [data-feuille]"), "ni cartouche ni légende pour du texte");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-export-configuration-{ThemeName(theme)}");

        // Le premier décoché : l'aperçu passe au suivant ; tout décoché, rien ne part.
        scene.Script("document.querySelector('dialog[open] .equipement-config input').click()");
        scene.WaitFor("document.querySelector('dialog[open] [data-apercu-config]').textContent.includes('hostname SwitchTST02')");
        Assert.AreEqual("Exporter 6 fichiers…", TextOf(scene, "document.querySelector('dialog[open] button[type=submit]').textContent.trim()"));
        scene.Picker.Answers.Enqueue(folder);
        scene.Script("document.querySelector('dialog[open] form').requestSubmit()");
        UiThread.Until(() => Directory.GetFiles(folder, "*.txt").Length == 6, TimeSpan.FromSeconds(30));
        Assert.AreEqual("SW 1.txt|SW 2.txt|SW 3.txt|SW 4.txt|SwitchTST01.txt|SwitchTST02.txt", string.Join('|', Directory.GetFiles(folder, "*.txt").Select(Path.GetFileName).Order(StringComparer.Ordinal)));
        Assert.AreEqual(before, scene.Schemas.Read(id).Value.Text);
    }
}
