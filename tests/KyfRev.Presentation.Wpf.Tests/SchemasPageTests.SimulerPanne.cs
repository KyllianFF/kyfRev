using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

// Simuler une panne (rangée 52D) : un équipement ou un câble tombe, le plan montre ce qui tombe avec lui, sans rien écrire.
public sealed partial class SchemasPageTests
{
    /// <summary>La salle des serveurs, avec trois machines hébergées par ESXi 1 et un NAS critique sur le seul SW 3.</summary>
    private static string SalleAPannes()
    {
        var schema = JsonNode.Parse(SalleServeursEmmelee())!.AsObject();
        var devices = schema["equipements"]!.AsArray();
        var relations = new JsonArray();
        for (var k = 1; k <= 3; k++)
        {
            devices.Add(new JsonObject { ["id"] = $"vm{k}", ["type"] = "machine-virtuelle", ["nom"] = $"VM {k}", ["position"] = new JsonObject { ["x"] = 1040 + (k * 90), ["y"] = 600 }, ["interfaces"] = new JsonArray() });
            relations.Add(new JsonObject { ["id"] = $"r_vm{k}", ["genre"] = "hebergement", ["de"] = "esxi", ["vers"] = $"vm{k}", ["statut"] = "actif", ["proprietes"] = new JsonObject(), ["points"] = new JsonArray() });
        }
        devices.Add(new JsonObject
        {
            ["id"] = "nas",
            ["type"] = "nas",
            ["nom"] = "NAS 1",
            ["criticite"] = "critique",
            ["position"] = new JsonObject { ["x"] = 380, ["y"] = 680 },
            ["interfaces"] = new JsonArray(new JsonObject { ["id"] = "nas_1", ["nom"] = "1/1", ["numero"] = 1, ["genre"] = "cuivre", ["nature"] = "physique" }),
        });
        schema["liens"]!.AsArray().Add(new JsonObject
        {
            ["id"] = "l_nas",
            ["a"] = new JsonObject { ["equipement"] = "nas", ["interface"] = "nas_1" },
            ["b"] = new JsonObject { ["equipement"] = "sw3", ["interface"] = "sw3_12" },
            ["support"] = "cuivre",
            ["points"] = new JsonArray(),
        });
        schema["relations"] = relations;
        return schema.ToJsonString();
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_simulated_failure_shows_what_falls_with_it_and_writes_nothing(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        var id = OpenInAdvancedMode(scene);
        var before = scene.Schemas.Read(id).Value.Text;
        const string banner = "document.querySelector('[data-bandeau-panne]').textContent";
        const string titles = "[...document.querySelectorAll('[data-simulation] .cartes li .texte b')].map((b) => b.textContent).join('|')";
        string Down(string device) => "document.querySelector('[data-simulation] li[data-panne=" + device + "]') !== null";
        void Press(string selector, bool shift = false) =>
            scene.Script("document.querySelector('" + selector + "').dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, button: 0, shiftKey: " + (shift ? "true" : "false") + " }))");

        // Depuis la revue : « Simuler une panne… ». Rien n'est encore en panne ; le tableau essaie chaque équipement.
        scene.Script("document.querySelector('[data-outil=revue]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-geste=simuler]') !== null");
        scene.Script("document.querySelector('[data-revue] [data-geste=simuler]').click()");
        scene.WaitFor("document.querySelector('[data-simulation]') !== null && document.querySelector('[data-revue]') === null");
        Assert.AreEqual("Simulation. Cliquez un équipement ou un câble pour le mettre en panne.", TextOf(scene, banner));
        Assert.AreEqual(
            "RTR-01:13 équipements|ESXi 1:3 équipements|SW 3:1 équipement",
            TextOf(scene, "[...document.querySelectorAll('[data-simulation] tr[data-unique]')].map((r) => r.querySelector('th').textContent.trim() + ':' + r.querySelector('td').textContent).join('|')"));
        Assert.AreEqual("11 autres équipements : rien n'est coupé.", TextOf(scene, "document.querySelector('[data-simulation] [data-uniques=sans-effet]').textContent"));

        // Un clic sur ESXi 1 : il se barre, ses deux câbles meurent, ses trois machines se grisent.
        Press("svg.canevas g.equipement[data-id=esxi]");
        scene.WaitFor(Down("esxi"));
        Assert.AreEqual("Simulation. ESXi 1 en panne · 3 équipements coupés · 0 flux", TextOf(scene, banner));
        Assert.AreEqual("VM 1, VM 2, VM 3 s'arrêtent|Aucun flux coupé", TextOf(scene, titles));
        Assert.AreEqual("esxi", TextOf(scene, "[...document.querySelectorAll('svg.canevas g.equipement.en-panne')].map((g) => g.dataset.id).join('|')"));
        Assert.AreEqual("vm1|vm2|vm3", TextOf(scene, "[...document.querySelectorAll('svg.canevas g.equipement.coupe')].map((g) => g.dataset.id).sort().join('|')"));
        Assert.AreEqual(1, Count(scene, "svg.canevas path.croix-panne[data-croix=esxi]"));
        Assert.AreEqual(2, Count(scene, "svg.canevas g.lien.cable-mort"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-simuler-panne-{suffix}");

        // Maj+clic ajoute une panne ; un cœur sur deux en plus ne coupe rien de plus. Un clic simple repart d'un seul élément.
        Press("svg.canevas g.equipement[data-id=c1]", shift: true);
        scene.WaitFor(Down("c1") + " && " + Down("esxi"));
        Assert.AreEqual("Simulation. ESXi 1, SwitchTST01 en panne · 3 équipements coupés · 0 flux", TextOf(scene, banner));
        Press("svg.canevas g.equipement[data-id=c1]");
        scene.WaitFor(Down("c1") + " && !(" + Down("esxi") + ")");
        Assert.AreEqual("Rien n'est coupé|Aucun flux coupé", TextOf(scene, titles));
        Assert.AreEqual("Simulation. SwitchTST01 en panne · rien n'est coupé · 0 flux", TextOf(scene, banner));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-simuler-panne-redondance-{suffix}");

        // Un câble aussi : celui d'Internet coupe tout le site. Le tableau met RTR-01 en panne d'un clic.
        Press("svg.canevas g.lien[data-id=l_1] path.prise");
        scene.WaitFor(Down("l_1"));
        Assert.AreEqual("Simulation. un câble en panne · 14 équipements coupés · 0 flux", TextOf(scene, banner));
        Assert.AreEqual("Câble Internet ↔ RTR-01", TextOf(scene, "document.querySelector('[data-simulation] li[data-panne=l_1] b').textContent"));
        scene.Script("document.querySelector('[data-simulation] tr[data-unique=rout] button').click()");
        scene.WaitFor(Down("rout"));
        Assert.AreEqual(13, Count(scene, "svg.canevas g.equipement.coupe"));
        scene.Script("document.querySelector('[data-simulation] li[data-panne=rout] button').click()");
        scene.WaitFor("document.querySelectorAll('[data-simulation] li[data-panne]').length === 0");

        // Échap quitte et ramène à la revue ; la carte du NAS critique simule la panne de son seul voisin.
        scene.Script("document.querySelector('svg.canevas').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))");
        scene.WaitFor("document.querySelector('[data-simulation]') === null && document.querySelector('[data-revue] [data-geste=simuler-point]') !== null");
        Assert.AreEqual(0, Count(scene, "svg.canevas .en-panne, svg.canevas .coupe, svg.canevas .cable-mort, [data-bandeau-panne]"));
        scene.Script("document.querySelector('[data-revue] [data-geste=simuler-point]').click()");
        scene.WaitFor(Down("sw3"));
        Assert.AreEqual("Simulation. SW 3 en panne · 1 équipement coupé · 0 flux", TextOf(scene, banner));
        Assert.AreEqual("NAS 1 perd son chemin vers Internet|Aucun flux coupé", TextOf(scene, titles));
        Assert.AreEqual("‹ Revue", TextOf(scene, "document.querySelector('[data-simulation] [data-geste=quitter-simulation]').textContent"));
        scene.Script("document.querySelector('[data-simulation] [data-geste=quitter-simulation]').click()");
        scene.WaitFor("document.querySelector('[data-revue]') !== null");
        scene.Script("document.querySelector('[data-revue] .fermer').click()");
        scene.WaitFor("document.querySelector('[data-revue]') === null");

        // Le clic droit sur un équipement y mène aussi, revue fermée : « Quitter » rend alors le volet des propriétés.
        scene.Script("document.querySelector('svg.canevas g.equipement[data-id=rout]').dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: 300, clientY: 300 }))");
        scene.WaitFor("[...document.querySelectorAll('.menu button')].some((b) => b.textContent.includes('Simuler sa panne'))");
        scene.Script("[...document.querySelectorAll('.menu button')].find((b) => b.textContent.includes('Simuler sa panne')).click()");
        scene.WaitFor(Down("rout"));
        Assert.AreEqual("Quitter", TextOf(scene, "document.querySelector('[data-simulation] [data-geste=quitter-simulation]').textContent"));
        Narrow(scene);
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "pas de défilement horizontal");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-simuler-panne-etroit-{suffix}");
        scene.Script("document.querySelector('[data-simulation] [data-geste=quitter-simulation]').click()");
        scene.WaitFor("document.querySelector('[data-simulation]') === null && document.querySelector('[data-revue]') === null");
        Assert.AreEqual(before, scene.Schemas.Read(id).Value.Text, "la simulation n'écrit rien");
    }
}
