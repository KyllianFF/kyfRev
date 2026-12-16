using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// La rangée 44 dans l'éditeur des schémas : sur un plan dense, chaque Port-Channel n'est écrit qu'une fois par bout ; le
/// câble ou l'équipement survolé ressort et le reste s'estompe ; la barre du bas dit le branchement ; « Étiquettes » règle
/// la densité, qui s'enregistre avec le schéma. En clair et en sombre, de 470 pixels à la très grande largeur.
/// </summary>
public sealed partial class SchemasPageTests
{
    /// <summary>Deux cœurs, trois switches d'accès, un routeur, un poste : cinq Port-Channel et cinq câbles seuls.</summary>
    private const string Campus = """
        {"format": 2, "titre": "Campus", "vue": "physique",
         "equipements": [
          {"id": "d_d1", "type": "switch-coeur", "nom": "D1", "position": {"x":260,"y":140}, "gestion": {"adresse":"10.0.99.1/24"},
           "interfaces": [{"id":"i_d1_g101","nom":"G1/0/1"}, {"id":"i_d1_g102","nom":"G1/0/2"}, {"id":"i_d1_g103","nom":"G1/0/3"}, {"id":"i_d1_g104","nom":"G1/0/4"}, {"id":"i_d1_g105","nom":"G1/0/5"}, {"id":"i_d1_g106","nom":"G1/0/6"}, {"id":"i_d1_g107","nom":"G1/0/7"}, {"id":"i_d1_g108","nom":"G1/0/8"}, {"id":"i_d1_g109","nom":"G1/0/9","vlan":{"mode":"trunk","natif":999,"tagues":"100,101,102"}}, {"id":"i_d1_g1024","nom":"G1/0/24"}]},
          {"id": "d_d2", "type": "switch-coeur", "nom": "D2", "position": {"x":720,"y":140}, "gestion": {"adresse":"10.0.99.2/24"},
           "interfaces": [{"id":"i_d2_g101","nom":"G1/0/1"}, {"id":"i_d2_g102","nom":"G1/0/2"}, {"id":"i_d2_g103","nom":"G1/0/3"}, {"id":"i_d2_g104","nom":"G1/0/4"}, {"id":"i_d2_g105","nom":"G1/0/5"}, {"id":"i_d2_g106","nom":"G1/0/6"}, {"id":"i_d2_g107","nom":"G1/0/7"}, {"id":"i_d2_g108","nom":"G1/0/8"}, {"id":"i_d2_g109","nom":"G1/0/9","vlan":{"mode":"trunk","natif":999,"tagues":"100,101"}}, {"id":"i_d2_g1024","nom":"G1/0/24"}]},
          {"id": "d_a1", "type": "switch", "nom": "A1", "position": {"x":110,"y":430}, "gestion": {"adresse":"10.0.99.11/24"},
           "interfaces": [{"id":"i_a1_f01","nom":"F0/1"}, {"id":"i_a1_f02","nom":"F0/2"}, {"id":"i_a1_f03","nom":"F0/3","vlan":{"mode":"trunk","natif":999,"tagues":"100,101"}}]},
          {"id": "d_a2", "type": "switch", "nom": "A2", "position": {"x":490,"y":430}, "gestion": {"adresse":"10.0.99.12/24"},
           "interfaces": [{"id":"i_a2_g101","nom":"G1/0/1"}, {"id":"i_a2_g102","nom":"G1/0/2"}, {"id":"i_a2_g103","nom":"G1/0/3"}, {"id":"i_a2_g104","nom":"G1/0/4"}]},
          {"id": "d_a3", "type": "switch", "nom": "A3", "position": {"x":870,"y":430}, "gestion": {"adresse":"10.0.99.13/24"},
           "interfaces": [{"id":"i_a3_g101","nom":"G1/0/1"}, {"id":"i_a3_g102","nom":"G1/0/2"}, {"id":"i_a3_g103","nom":"G1/0/3","vlan":{"mode":"trunk","natif":999,"tagues":"100,101,102"}}, {"id":"i_a3_g1010","nom":"G1/0/10","vlan":{"mode":"acces","acces":100}}]},
          {"id": "d_r1", "type": "routeur", "nom": "R1", "position": {"x":490,"y":-70}, "gestion": {"adresse":"10.0.0.1/30"},
           "interfaces": [{"id":"i_r1_g00","nom":"G0/0"}, {"id":"i_r1_g01","nom":"G0/1"}]},
          {"id": "d_pcaccueil", "type": "pc", "nom": "PC-Accueil", "position": {"x":1080,"y":430},
           "interfaces": [{"id":"i_pcaccueil_eth1","nom":"Eth1","vlan":{"mode":"acces","acces":100}}]}],
         "liens": [
          {"id":"l_1","a":{"equipement":"d_d1","interface":"i_d1_g101"},"b":{"equipement":"d_d2","interface":"i_d2_g101"},"support":"fibre-multimode","points":[]},
          {"id":"l_2","a":{"equipement":"d_d1","interface":"i_d1_g102"},"b":{"equipement":"d_d2","interface":"i_d2_g102"},"support":"fibre-multimode","points":[]},
          {"id":"l_3","a":{"equipement":"d_d1","interface":"i_d1_g103"},"b":{"equipement":"d_d2","interface":"i_d2_g103"},"support":"fibre-multimode","points":[]},
          {"id":"l_4","a":{"equipement":"d_d1","interface":"i_d1_g104"},"b":{"equipement":"d_d2","interface":"i_d2_g104"},"support":"fibre-multimode","points":[]},
          {"id":"l_5","a":{"equipement":"d_a1","interface":"i_a1_f01"},"b":{"equipement":"d_d1","interface":"i_d1_g105"},"support":"fibre-multimode","points":[]},
          {"id":"l_6","a":{"equipement":"d_a1","interface":"i_a1_f02"},"b":{"equipement":"d_d1","interface":"i_d1_g106"},"support":"fibre-multimode","points":[]},
          {"id":"l_7","a":{"equipement":"d_a1","interface":"i_a1_f03"},"b":{"equipement":"d_d2","interface":"i_d2_g109"},"support":"fibre-multimode","points":[]},
          {"id":"l_8","a":{"equipement":"d_a2","interface":"i_a2_g101"},"b":{"equipement":"d_d1","interface":"i_d1_g107"},"support":"fibre-multimode","points":[]},
          {"id":"l_9","a":{"equipement":"d_a2","interface":"i_a2_g102"},"b":{"equipement":"d_d1","interface":"i_d1_g108"},"support":"fibre-multimode","points":[]},
          {"id":"l_10","a":{"equipement":"d_a2","interface":"i_a2_g103"},"b":{"equipement":"d_d2","interface":"i_d2_g105"},"support":"fibre-multimode","points":[]},
          {"id":"l_11","a":{"equipement":"d_a2","interface":"i_a2_g104"},"b":{"equipement":"d_d2","interface":"i_d2_g106"},"support":"fibre-multimode","points":[]},
          {"id":"l_12","a":{"equipement":"d_a3","interface":"i_a3_g101"},"b":{"equipement":"d_d2","interface":"i_d2_g107"},"support":"fibre-multimode","points":[]},
          {"id":"l_13","a":{"equipement":"d_a3","interface":"i_a3_g102"},"b":{"equipement":"d_d2","interface":"i_d2_g108"},"support":"fibre-multimode","points":[]},
          {"id":"l_14","a":{"equipement":"d_a3","interface":"i_a3_g103"},"b":{"equipement":"d_d1","interface":"i_d1_g109"},"support":"fibre-multimode","points":[]},
          {"id":"l_15","a":{"equipement":"d_r1","interface":"i_r1_g00"},"b":{"equipement":"d_d1","interface":"i_d1_g1024"},"support":"fibre-multimode","points":[]},
          {"id":"l_16","a":{"equipement":"d_r1","interface":"i_r1_g01"},"b":{"equipement":"d_d2","interface":"i_d2_g1024"},"support":"fibre-multimode","points":[]},
          {"id":"l_17","a":{"equipement":"d_pcaccueil","interface":"i_pcaccueil_eth1"},"b":{"equipement":"d_a3","interface":"i_a3_g1010"},"support":"cuivre","points":[]}],
         "agregats": [
          {"id":"g_1","equipement":"d_d1","nom":"Po12","mode":"lacp","membres":["i_d1_g101","i_d1_g102","i_d1_g103","i_d1_g104"],"vlan":{"mode":"trunk","natif":999,"tagues":"100,101,102"},"condense":true},
          {"id":"g_2","equipement":"d_d2","nom":"Po12","mode":"lacp","membres":["i_d2_g101","i_d2_g102","i_d2_g103","i_d2_g104"],"vlan":{"mode":"trunk","natif":999,"tagues":"100,101,102"},"condense":true},
          {"id":"g_3","equipement":"d_a1","nom":"Po1","mode":"lacp","membres":["i_a1_f01","i_a1_f02"],"vlan":{"mode":"trunk","natif":999,"tagues":"100,101"},"condense":true},
          {"id":"g_4","equipement":"d_d1","nom":"Po1","mode":"lacp","membres":["i_d1_g105","i_d1_g106"],"vlan":{"mode":"trunk","natif":999,"tagues":"100,101"},"condense":true},
          {"id":"g_5","equipement":"d_a2","nom":"Po2","mode":"lacp","membres":["i_a2_g101","i_a2_g102"],"vlan":{"mode":"trunk","natif":999,"tagues":"100,102"},"condense":true},
          {"id":"g_6","equipement":"d_d1","nom":"Po2","mode":"lacp","membres":["i_d1_g107","i_d1_g108"],"vlan":{"mode":"trunk","natif":999,"tagues":"100,102"},"condense":true},
          {"id":"g_7","equipement":"d_a2","nom":"Po3","mode":"lacp","membres":["i_a2_g103","i_a2_g104"],"vlan":{"mode":"trunk","natif":999,"tagues":"100,102"},"condense":true},
          {"id":"g_8","equipement":"d_d2","nom":"Po3","mode":"lacp","membres":["i_d2_g105","i_d2_g106"],"vlan":{"mode":"trunk","natif":999,"tagues":"100,102"},"condense":true},
          {"id":"g_9","equipement":"d_a3","nom":"Po4","mode":"lacp","membres":["i_a3_g101","i_a3_g102"],"vlan":{"mode":"trunk","natif":999,"tagues":"100,101,102"},"condense":true},
          {"id":"g_10","equipement":"d_d2","nom":"Po4","mode":"lacp","membres":["i_d2_g107","i_d2_g108"],"vlan":{"mode":"trunk","natif":999,"tagues":"100,101,102"},"condense":true}]}
        """;

    private const string Montrees = "[...document.querySelectorAll('svg.canevas g.etiquettes:not(.detail) g.etiquette:not(.remplacee) text')].map((t) => t.textContent)";

    [EngineTest]
    [DataRow(ThemeKind.Light, 1280d)]
    [DataRow(ThemeKind.Dark, 1280d)]
    [DataRow(ThemeKind.Dark, 470d)]
    [DataRow(ThemeKind.Light, 2560d)]
    public void A_dense_plan_names_each_bundle_once_and_brings_out_what_is_hovered(ThemeKind theme, double width)
    {
        using var scene = new IslandScene(Campus, theme: theme);
        var suffix = $"{(theme == ThemeKind.Dark ? "sombre" : "clair")}-{width.ToString(CultureInfo.InvariantCulture)}";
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
        var id = scene.Schemas.Schemas().Value.Single().Id;
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 17");
        Settle(scene);

        // Au repos, « Équilibré » : chaque Port-Channel une fois par bout, écrit en entier ; rien n'est estompé.
        Assert.AreEqual("2", scene.Script(Montrees + ".filter((t) => t === 'Po12 (G1/0/1–4)').length"));
        Assert.AreEqual("true", scene.Script(Montrees + ".includes('Trunk · U 999 · T 100,101,102')"));
        Assert.AreEqual("0", scene.Script(Montrees + ".filter((t) => t.includes('…')).length"));
        Assert.AreEqual("false", scene.Script("document.querySelector('svg.canevas').classList.contains('foyer')"));
        Assert.AreEqual(0, Count(scene, ".detail-branchement"));
        scene.Picture($"schemas-lisibilite-repos-{suffix}");

        // Le pointeur sur un câble de Po12 : ses quatre câbles et ses deux cœurs ressortent, la barre dit son branchement.
        var (cx, cy) = SurLeCable(scene, "l_3");
        scene.Mouse("mouseMoved", cx, cy);
        scene.WaitFor("document.querySelector('svg.canevas').classList.contains('foyer') && document.querySelector('.detail-branchement') !== null");
        Assert.AreEqual("l_1|l_2|l_3|l_4", TextOf(scene, "[...document.querySelectorAll('svg.canevas g.lien.vif')].map((g) => g.dataset.id).join('|')"));
        Assert.AreEqual("d_d1|d_d2", TextOf(scene, "[...document.querySelectorAll('svg.canevas g.equipement.vif')].map((g) => g.dataset.id).join('|')"));
        Assert.AreEqual(2, Count(scene, "svg.canevas g.equipement .icone.effleure"));
        Assert.AreEqual(
            "Source : D1 [G1/0/1–4 · Po12] ↔ Destination : D2 [G1/0/1–4 · Po12] | Mode : Trunk (natif 999 · tagués 100, 101, 102) | 4 câbles · LACP · Fibre multimode",
            TextOf(scene, "document.querySelector('.detail-branchement').getAttribute('aria-label')"));
        Settle(scene);
        Assert.AreEqual("0.25", TextOf(scene, "getComputedStyle(document.querySelector('svg.canevas g.lien[data-id=l_17]')).opacity"));
        Assert.AreEqual("1", TextOf(scene, "getComputedStyle(document.querySelector('svg.canevas g.lien[data-id=l_1]')).opacity"));
        // La barre tient dans le plan, sans défilement de côté ; elle passe au-dessus de la barre d'outils.
        Assert.AreEqual("true", scene.Script("(() => { const b = document.querySelector('.detail-branchement').getBoundingClientRect(); const p = document.querySelector('.plan').getBoundingClientRect(); return b.left >= p.left && b.right <= p.right + 0.5 && b.bottom <= p.bottom; })()"));
        Assert.AreEqual("true", scene.Script("document.querySelector('.detail-branchement').getBoundingClientRect().bottom <= document.querySelector('nav.outils').getBoundingClientRect().top + 0.5"));
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "Pas de défilement de côté.");
        scene.Picture($"schemas-lisibilite-cable-{suffix}");

        // Le pointeur sur D1 : tous ses câbles, lui seul en relief, ses voisins nets ; la barre s'en va.
        var (ex, ey) = PointDe(scene, "svg.canevas g.equipement[data-id=d_d1] .pave", 0.5, 0.5);
        scene.Mouse("mouseMoved", ex, ey);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien.vif').length === 10 && document.querySelector('.detail-branchement') === null");
        Assert.AreEqual(1, Count(scene, "svg.canevas g.equipement .icone.effleure"));
        Assert.AreEqual("d_a1|d_a2|d_a3|d_d1|d_d2|d_r1", TextOf(scene, "[...document.querySelectorAll('svg.canevas g.equipement.vif')].map((g) => g.dataset.id).sort().join('|')"));
        Settle(scene);
        scene.Picture($"schemas-lisibilite-equipement-{suffix}");

        // Le pointeur ailleurs : plus rien n'est estompé.
        var (vx, vy) = PointDe(scene, "svg.canevas", 0.02, 0.03);
        scene.Mouse("mouseMoved", vx, vy);
        scene.WaitFor("!document.querySelector('svg.canevas').classList.contains('foyer')");

        // « Étiquettes », en tête du menu de l'affichage : Épuré ne garde qu'un badge court par agrégat ou trunk.
        scene.Script("document.querySelector('nav.outils button[aria-label=Affichage]').click()");
        scene.WaitFor("document.querySelector('.menu-affichage [data-densite=equilibre]')?.getAttribute('aria-pressed') === 'true'");
        Assert.AreEqual("Épuré|Équilibré|Détaillé", TextOf(scene, "[...document.querySelectorAll('.menu-affichage [data-densite]')].map((b) => b.textContent.trim()).join('|')"));
        Assert.AreEqual("dedans", TextOf(scene, "(() => { const m = document.querySelector('.menu-affichage').getBoundingClientRect(); const p = document.querySelector('.plan').getBoundingClientRect(); return m.left >= p.left && m.right <= p.right && m.top >= p.top && m.bottom <= p.bottom ? 'dedans' : JSON.stringify([m.left, m.top, m.right, m.bottom, p.left, p.top, p.right, p.bottom].map(Math.round)); })()"), "Le menu tient dans le plan.");
        Settle(scene);
        scene.Picture($"schemas-lisibilite-menu-{suffix}");
        scene.Script("document.querySelector('.menu-affichage [data-densite=epure]').click()");
        scene.WaitFor(Montrees + ".length === 7");
        Assert.AreEqual("Po1 · Trunk|Po12 · Trunk|Po2 · Trunk|Po3 · Trunk|Po4 · Trunk|Trunk|Trunk", TextOf(scene, Montrees + ".sort().join('|')"));
        scene.Script("document.querySelector('nav.outils button[aria-label=Affichage]').click()");
        scene.WaitFor("document.querySelector('.menu-affichage') === null");
        Settle(scene);
        scene.Picture($"schemas-lisibilite-epure-{suffix}");

        // En « Épuré », le survol montre quand même le détail du faisceau : ses badges de bout et sa pilule entière.
        (cx, cy) = SurLeCable(scene, "l_3");
        scene.Mouse("mouseMoved", cx, cy);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.etiquettes.detail g.etiquette').length === 3");
        Assert.AreEqual("Po12 (G1/0/1–4)|Po12 (G1/0/1–4)|Trunk · U 999 · T 100,101,102", TextOf(scene, "[...document.querySelectorAll('svg.canevas g.etiquettes.detail text')].map((t) => t.textContent).sort().join('|')"));
        Assert.AreEqual("Po1 · Trunk|Po2 · Trunk|Po3 · Trunk|Po4 · Trunk|Trunk|Trunk", TextOf(scene, Montrees + ".sort().join('|')"), "Le badge court de Po12 laisse la place à son détail.");
        Settle(scene);
        scene.Picture($"schemas-lisibilite-epure-survol-{suffix}");
        scene.Mouse("mouseMoved", vx, vy);
        scene.WaitFor("!document.querySelector('svg.canevas').classList.contains('foyer')");

        // « Détaillé » : tout est montré ; la densité s'enregistre avec le schéma, « Équilibré » ne s'écrit pas.
        scene.Script("document.querySelector('nav.outils button[aria-label=Affichage]').click()");
        scene.WaitFor("document.querySelector('.menu-affichage [data-densite=detaille]') !== null");
        scene.Script("document.querySelector('.menu-affichage [data-densite=detaille]').click()");
        scene.WaitFor(Montrees + ".filter((t) => t === 'Po12 (G1/0/1–4)').length === 2");
        scene.Script("document.querySelector('nav.outils button[aria-label=Affichage]').click()");
        scene.WaitFor("document.querySelector('.menu-affichage') === null");
        Settle(scene);
        scene.Picture($"schemas-lisibilite-detaille-{suffix}");
        scene.Script("document.querySelector('.editeur-topologie').dispatchEvent(new KeyboardEvent('keydown', { key: 's', ctrlKey: true, bubbles: true }))");
        // On attend la valeur enregistrée, pas seulement la clé : le schéma peut déjà porter une autre densité.
        UiThread.Until(() => JsonNode.Parse(scene.Schemas.Read(id).Value.Text)?["affichage"]?["densite"]?.GetValue<string>() == "detaille", TimeSpan.FromSeconds(20));
        Assert.AreEqual("detaille", JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!["affichage"]!["densite"]!.GetValue<string>());
        scene.Script("document.querySelector('nav.outils button[aria-label=Affichage]').click()");
        scene.WaitFor("document.querySelector('.menu-affichage [data-densite=equilibre]') !== null");
        scene.Script("document.querySelector('.menu-affichage [data-densite=equilibre]').click()");
        scene.Script("document.querySelector('.editeur-topologie').dispatchEvent(new KeyboardEvent('keydown', { key: 's', ctrlKey: true, bubbles: true }))");
        UiThread.Until(() => !scene.Schemas.Read(id).Value.Text.Contains("densite", StringComparison.Ordinal), TimeSpan.FromSeconds(20));
        Assert.IsNull(JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!["affichage"]);
    }

    /// <summary>Le milieu d'un câble du plan, en pixels de la page.</summary>
    private static (double X, double Y) SurLeCable(IslandScene scene, string id)
    {
        var script = "(() => { const p = document.querySelector('svg.canevas g.lien[data-id=" + id + "] path.prise'); const m = p.getPointAtLength(p.getTotalLength() * 0.3).matrixTransform(p.getScreenCTM()); return JSON.stringify([m.x, m.y]); })()";
        var point = JsonSerializer.Deserialize<double[]>(JsonSerializer.Deserialize<string>(scene.Script(script))!)!;
        return (point[0], point[1]);
    }
}
