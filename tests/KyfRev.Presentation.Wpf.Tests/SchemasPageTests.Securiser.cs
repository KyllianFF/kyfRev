using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

// « Sécuriser » en prévisualisation (rangée 51C) : sur une salle à deux cœurs, les ajouts se montrent sur le plan lui-même.
public sealed partial class SchemasPageTests
{
    [EngineTest]
    [DataRow(ThemeKind.Light, false)]
    [DataRow(ThemeKind.Dark, false)]
    [DataRow(ThemeKind.Light, true)]
    [DataRow(ThemeKind.Slate, false)]
    [DataRow(ThemeKind.Slate, true)]
    public void Hardening_shows_on_the_plan_itself_before_anything_is_written(ThemeKind theme, bool narrow)
    {
        using var scene = new IslandScene(SalleServeursEmmelee(), theme: theme);
        var id = scene.Schemas.Schemas().Value.Single().Id;
        var before = scene.Schemas.Read(id).Value.Text;
        OpenInAdvancedMode(scene);
        scene.Script("document.querySelector('[data-outil=reorganiser]').click()");
        scene.WaitFor("document.querySelector('.menu-reorganiser [data-disposition=conseillee]') !== null");
        scene.Script("document.querySelector('.menu-reorganiser [data-disposition=conseillee]').click()");
        scene.WaitFor("document.querySelector('.annonce')?.textContent.includes('Rangé en')");
        UiThread.Until(() => scene.Schemas.Read(id).Value.Text != before, TimeSpan.FromSeconds(20));
        var tidy = scene.Schemas.Read(id).Value.Text;

        scene.Script("document.querySelector('[data-outil=revue]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-geste=securiser]') !== null");
        scene.Script("document.querySelector('[data-revue] [data-geste=securiser]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-niveau=renforce]') !== null");
        scene.Script("document.querySelector('[data-revue] [data-niveau=renforce]').click()");
        // Haute Dispo sur deux cœurs déjà là : la paire de pare-feu, le second lien WAN, pas de troisième cœur.
        scene.WaitFor("document.querySelector('[data-revue] [data-ajout=pare-feu-ha]') !== null && document.querySelector('[data-revue] [data-ajout=wan-double]') !== null");
        Assert.AreEqual(0, Count(scene, "[data-revue] [data-ajout=coeur-double]"));
        scene.WaitFor("document.querySelectorAll('svg.canevas .pave.apercu-ajout').length >= 5");
        // Aucun câble ne contourne le pare-feu : les deux du routeur vers les cœurs sont rebranchés.
        Assert.AreEqual(2, Count(scene, "svg.canevas g.lien.apercu-rebranche"));
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-revue] [data-apercu-etat]').textContent"), "descend d'un rang", StringComparison.Ordinal);
        // Ce qui change de place garde un contour pointillé à son ancienne place (55B), et le pied le compte.
        Assert.IsTrue(Count(scene, "svg.canevas rect[data-ancienne-place]") >= 1);
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-revue] [data-bilan]').textContent"), "déplacé", StringComparison.Ordinal);
        if (narrow)
        {
            Narrow(scene);
        }

        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-securiser-apercu-{theme switch { ThemeKind.Dark => "sombre", ThemeKind.Slate => "ardoise", _ => "clair" }}{(narrow ? "-470" : string.Empty)}");
        Assert.AreEqual(tidy, scene.Schemas.Read(id).Value.Text, "la prévisualisation n'écrit rien");
    }

    /// <summary>
    /// Un plan dessiné de côté, avec des zones (retour d'essai de la rangée 55) : le cœur et le pare-feu sur un même rang
    /// dans une baie, reliés par deux câbles ; le secours et l'accès dans une autre.
    /// </summary>
    private static string DeuxBaiesDeCote()
    {
        var devices = new JsonArray();
        var links = new JsonArray();
        var ports = new Dictionary<string, int>(StringComparer.Ordinal);
        void Device(string id, string type, string nom, double x, double y)
        {
            var interfaces = new JsonArray();
            for (var k = 1; k <= 8; k++)
            {
                interfaces.Add(new JsonObject { ["id"] = $"{id}_{k}", ["nom"] = $"1/{k}", ["numero"] = k, ["genre"] = "cuivre", ["nature"] = "physique" });
            }

            devices.Add(new JsonObject { ["id"] = id, ["type"] = type, ["nom"] = nom, ["position"] = new JsonObject { ["x"] = x, ["y"] = y }, ["interfaces"] = interfaces });
            ports[id] = 0;
        }

        JsonObject End(string id) => new() { ["equipement"] = id, ["interface"] = $"{id}_{++ports[id]}" };
        void Link(string a, string b, params (double X, double Y)[] points) =>
            links.Add(new JsonObject { ["id"] = $"l_{links.Count + 1}", ["a"] = End(a), ["b"] = End(b), ["support"] = "cuivre", ["points"] = new JsonArray([.. points.Select(p => new JsonObject { ["x"] = p.X, ["y"] = p.Y })]) });
        JsonObject Zone(string id, string nom, string[] membres, double x, double y, double largeur, double hauteur) =>
            new() { ["id"] = id, ["nom"] = nom, ["genre"] = "zone", ["membres"] = new JsonArray([.. membres.Select(m => JsonValue.Create(m))]), ["position"] = new JsonObject { ["x"] = x, ["y"] = y }, ["taille"] = new JsonObject { ["largeur"] = largeur, ["hauteur"] = hauteur } };

        Device("net", "internet", "Opérateur", 700, 0);
        Device("cpe1", "routeur", "CPE 1", 300, 200);
        Device("cpe2", "routeur", "CPE 2", 1100, 200);
        Device("cs", "switch-coeur", "SWITCH-DE-LA-BAIE-A", 300, 450);
        Device("fw1", "pare-feu", "FW_Pilote1", 750, 450);
        Device("fw2", "pare-feu", "FW_Reserve", 1100, 450);
        Device("sw", "switch", "SWITCH-DE-LA-BAIE-B", 1100, 650);
        Link("net", "cpe1");
        Link("net", "cpe2");
        Link("cpe1", "cs");
        Link("cs", "fw1");
        Link("cs", "fw1");
        Link("cpe2", "fw2");
        Link("fw2", "sw");
        Link("cs", "sw", (300, 720), (1100, 720));
        var zones = new JsonArray(Zone("g_a", "Baie A", ["cs", "fw1"], 200, 380, 650, 160), Zone("g_b", "Baie B", ["cpe2", "fw2", "sw"], 1010, 130, 180, 620));
        var pair = new JsonArray(new JsonObject { ["id"] = "r_ha", ["genre"] = "haute-disponibilite", ["de"] = "fw1", ["vers"] = "fw2", ["points"] = new JsonArray() });
        return new JsonObject { ["format"] = 2, ["titre"] = "Deux baies", ["vue"] = "physique", ["equipements"] = devices, ["liens"] = links, ["groupes"] = zones, ["relations"] = pair }.ToJsonString();
    }

    [EngineTest]
    [DataRow("standard", ThemeKind.Light)]
    [DataRow("renforce", ThemeKind.Dark)]
    [DataRow("renforce", ThemeKind.Slate)]
    public void Hardening_a_plan_drawn_sideways_with_zones_puts_nothing_on_a_name_or_a_cable(string level, ThemeKind theme)
    {
        using var scene = new IslandScene(DeuxBaiesDeCote(), theme: theme);
        OpenInAdvancedMode(scene);
        scene.Script("document.querySelector('[data-outil=revue]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-geste=securiser]') !== null");
        scene.Script("document.querySelector('[data-revue] [data-geste=securiser]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-niveau=" + level + "]') !== null");
        scene.Script("document.querySelector('[data-revue] [data-niveau=" + level + "]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-niveau=" + level + "]').getAttribute('aria-checked') === 'true' && document.querySelectorAll('svg.canevas .pave.apercu-ajout').length >= 3");
        // Les noms des équipements d'un même rang ne se recouvrent pas : c'est ce qu'un essai avait montré.
        const string overlaps = """
            (() => {
              const boites = [...document.querySelectorAll('svg.canevas g.equipement text.nom')].map((t) => t.getBoundingClientRect());
              let n = 0;
              boites.forEach((a, i) => boites.slice(i + 1).forEach((b) => { if (a.left < b.right - 2 && b.left < a.right - 2 && a.top < b.bottom - 2 && b.top < a.bottom - 2) n++; }));
              return String(n);
            })()
            """;
        Assert.AreEqual("0", TextOf(scene, overlaps));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-securiser-de-cote-{level}-{theme switch { ThemeKind.Dark => "sombre", ThemeKind.Slate => "ardoise", _ => "clair" }}");
    }
}
