using System.Globalization;
using System.Text.Json;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// La rangée 45 dans l'éditeur des schémas : des câbles parallèles sans agrégat n'ont qu'un badge par bout, écrit en plage
/// ou en pile dans l'ordre où l'on voit les câbles, et une pilule par configuration, avec ses ports ; le brin survolé
/// ressort seul, ses deux ports et sa configuration sur lui. En clair et en sombre, de 470 pixels à la très grande largeur.
/// </summary>
public sealed partial class SchemasPageTests
{
    /// <summary>
    /// Trois faisceaux : quatre câbles croisés à trois configurations (SW 1 – SW 2), quatre câbles en suite et en trunk
    /// (SW 3 – SW 4), deux câbles croisés à la verticale (SW 5 – SW 6).
    /// </summary>
    private const string Paralleles = """
        {"format": 2, "titre": "Parallèles", "vue": "physique",
         "vlans": [{"id":"v_10","numero":10,"nom":"Utilisateurs","couleur":"#2563eb","sousReseaux":[]}, {"id":"v_20","numero":20,"nom":"Voix","couleur":"#b4530f","sousReseaux":[]}],
         "equipements": [
          {"id": "d_sw1", "type": "switch", "nom": "SW 1", "position": {"x":160,"y":140}, "gestion": {"adresse":"10.0.99.1/24"},
           "interfaces": [{"id":"i_1_1","nom":"1/1","vlan":{"mode":"acces","acces":10}}, {"id":"i_1_2","nom":"1/2","vlan":{"mode":"trunk","natif":999,"tagues":"100,101"}}, {"id":"i_1_3","nom":"1/3","vlan":{"mode":"acces","acces":20}}, {"id":"i_1_4","nom":"1/4","vlan":{"mode":"acces","acces":10}}]},
          {"id": "d_sw2", "type": "switch", "nom": "SW 2", "position": {"x":680,"y":140}, "gestion": {"adresse":"10.0.99.2/24"},
           "interfaces": [{"id":"i_2_1","nom":"1/1","vlan":{"mode":"acces","acces":10}}, {"id":"i_2_2","nom":"1/2","vlan":{"mode":"acces","acces":20}}, {"id":"i_2_3","nom":"1/3","vlan":{"mode":"trunk","natif":999,"tagues":"100,101"}}, {"id":"i_2_4","nom":"1/4","vlan":{"mode":"acces","acces":10}}]},
          {"id": "d_sw3", "type": "switch", "nom": "SW 3", "position": {"x":160,"y":400}, "gestion": {"adresse":"10.0.99.3/24"},
           "interfaces": [{"id":"i_3_1","nom":"G1/0/1","vlan":{"mode":"trunk","natif":999,"tagues":"100,101"}}, {"id":"i_3_2","nom":"G1/0/2","vlan":{"mode":"trunk","natif":999,"tagues":"100,101"}}, {"id":"i_3_3","nom":"G1/0/3","vlan":{"mode":"trunk","natif":999,"tagues":"100,101"}}, {"id":"i_3_4","nom":"G1/0/4","vlan":{"mode":"trunk","natif":999,"tagues":"100,101"}}]},
          {"id": "d_sw4", "type": "switch", "nom": "SW 4", "position": {"x":680,"y":400}, "gestion": {"adresse":"10.0.99.4/24"},
           "interfaces": [{"id":"i_4_1","nom":"G1/0/1","vlan":{"mode":"trunk","natif":999,"tagues":"100,101"}}, {"id":"i_4_2","nom":"G1/0/2","vlan":{"mode":"trunk","natif":999,"tagues":"100,101"}}, {"id":"i_4_3","nom":"G1/0/3","vlan":{"mode":"trunk","natif":999,"tagues":"100,101"}}, {"id":"i_4_4","nom":"G1/0/4","vlan":{"mode":"trunk","natif":999,"tagues":"100,101"}}]},
          {"id": "d_sw5", "type": "switch", "nom": "SW 5", "position": {"x":960,"y":110}, "gestion": {"adresse":"10.0.99.5/24"},
           "interfaces": [{"id":"i_5_1","nom":"1/1","vlan":{"mode":"acces","acces":20}}, {"id":"i_5_2","nom":"1/2","vlan":{"mode":"acces","acces":20}}]},
          {"id": "d_sw6", "type": "switch", "nom": "SW 6", "position": {"x":960,"y":420}, "gestion": {"adresse":"10.0.99.6/24"},
           "interfaces": [{"id":"i_6_1","nom":"1/1","vlan":{"mode":"acces","acces":20}}, {"id":"i_6_2","nom":"1/2","vlan":{"mode":"acces","acces":20}}]}],
         "liens": [
          {"id":"l_1","a":{"equipement":"d_sw1","interface":"i_1_4"},"b":{"equipement":"d_sw2","interface":"i_2_4"},"support":"cuivre","points":[]},
          {"id":"l_2","a":{"equipement":"d_sw1","interface":"i_1_1"},"b":{"equipement":"d_sw2","interface":"i_2_1"},"support":"cuivre","points":[]},
          {"id":"l_3","a":{"equipement":"d_sw1","interface":"i_1_2"},"b":{"equipement":"d_sw2","interface":"i_2_3"},"support":"cuivre","points":[]},
          {"id":"l_4","a":{"equipement":"d_sw1","interface":"i_1_3"},"b":{"equipement":"d_sw2","interface":"i_2_2"},"support":"cuivre","points":[]},
          {"id":"l_5","a":{"equipement":"d_sw3","interface":"i_3_1"},"b":{"equipement":"d_sw4","interface":"i_4_1"},"support":"cuivre","points":[]},
          {"id":"l_6","a":{"equipement":"d_sw3","interface":"i_3_2"},"b":{"equipement":"d_sw4","interface":"i_4_2"},"support":"cuivre","points":[]},
          {"id":"l_7","a":{"equipement":"d_sw3","interface":"i_3_3"},"b":{"equipement":"d_sw4","interface":"i_4_3"},"support":"cuivre","points":[]},
          {"id":"l_8","a":{"equipement":"d_sw3","interface":"i_3_4"},"b":{"equipement":"d_sw4","interface":"i_4_4"},"support":"cuivre","points":[]},
          {"id":"l_9","a":{"equipement":"d_sw5","interface":"i_5_1"},"b":{"equipement":"d_sw6","interface":"i_6_2"},"support":"cuivre","points":[]},
          {"id":"l_10","a":{"equipement":"d_sw5","interface":"i_5_2"},"b":{"equipement":"d_sw6","interface":"i_6_1"},"support":"cuivre","points":[]}]}
        """;

    /// <summary>Les étiquettes montrées au repos, une par pastille : les lignes d'une pile séparées d'une barre.</summary>
    private const string Pastilles = "[...document.querySelectorAll('svg.canevas g.etiquettes:not(.detail) g.etiquette:not(.remplacee)')].map((g) => [...g.querySelectorAll('text')].map((t) => t.textContent).join(' / '))";

    /// <summary>Ce que le plan écrit au repos, en « Équilibré » : les trois faisceaux, l'un après l'autre.</summary>
    private static readonly string[] ParallelesAuRepos =
    [
        "1/4 / 1/1 / 1/2 / 1/3", "1/4 / 1/1 / 1/3 / 1/2",
        "1/1,4 : Access · U 10", "1/2 ↔ 1/3 : Trunk · U 999 · T 100,101", "1/3 ↔ 1/2 : Access · U 20",
        "G1/0/1–4", "G1/0/1–4", "Trunk · U 999 · T 100,101",
        "1/2 / 1/1", "1/1–2", "Access · U 20",
    ];

    /// <summary>En « Épuré » : le badge court du seul trunk du premier faisceau, et celui du faisceau tout en trunk.</summary>
    private static readonly string[] ParallelesEnEpure = ["1/2 ↔ 1/3 : Trunk", "Trunk"];

    private const string Detail = "[...document.querySelectorAll('svg.canevas g.etiquettes.detail g.etiquette text')].map((t) => t.textContent).join('|')";

    [EngineTest]
    [DataRow(ThemeKind.Light, 1280d)]
    [DataRow(ThemeKind.Dark, 1280d)]
    [DataRow(ThemeKind.Dark, 470d)]
    [DataRow(ThemeKind.Light, 2560d)]
    public void Parallel_cables_share_one_badge_per_end_and_a_hovered_strand_stands_alone(ThemeKind theme, double width)
    {
        using var scene = new IslandScene(Paralleles, theme: theme);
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
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 10");
        Settle(scene);

        // Au repos : un badge par bout (une plage, ou une pile dans l'ordre des câbles), une pilule par configuration.
        CollectionAssert.AreEquivalent(ParallelesAuRepos, JsonSerializer.Deserialize<string[]>(TextOf(scene, "JSON.stringify(" + Pastilles + ")")));
        Assert.AreEqual(0, Count(scene, "svg.canevas g.lien ellipse"), "Pas de cercle : ce ne sont pas des agrégats.");
        Assert.AreEqual("false", scene.Script("document.querySelector('svg.canevas').classList.contains('foyer')"));
        // Une pile est une seule pastille, aux coins de 8 px ; une pastille d'une ligne garde ses bouts ronds.
        Assert.AreEqual("8", TextOf(scene, "String(Number(document.querySelector('svg.canevas g.etiquette[data-etiquette=\"l_1|port-a\"] rect').getAttribute('rx')))"));
        Assert.AreEqual("4", TextOf(scene, "String(document.querySelectorAll('svg.canevas g.etiquette[data-etiquette=\"l_1|port-a\"] text').length)"));
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "Pas de défilement de côté.");
        scene.Picture($"schemas-paralleles-repos-{suffix}");

        // Le pointeur sur le troisième brin : lui seul ressort, ses deux ports et sa configuration sur lui ; les
        // étiquettes du faisceau s'estompent, la barre dit son branchement de bout en bout.
        var (cx, cy) = SurLeCable(scene, "l_3");
        scene.Mouse("mouseMoved", cx, cy);
        scene.WaitFor("document.querySelector('svg.canevas').classList.contains('foyer') && document.querySelector('.detail-branchement') !== null");
        Assert.AreEqual("l_3", TextOf(scene, "[...document.querySelectorAll('svg.canevas g.lien.vif')].map((g) => g.dataset.id).join('|')"));
        Assert.AreEqual("d_sw1|d_sw2", TextOf(scene, "[...document.querySelectorAll('svg.canevas g.equipement.vif')].map((g) => g.dataset.id).join('|')"));
        Assert.AreEqual("1/2|1/3|Trunk · U 999 · T 100,101", TextOf(scene, Detail));
        Assert.AreEqual(
            "Source : SW 1 [1/2] ↔ Destination : SW 2 [1/3] | Mode : Trunk (natif 999 · tagués 100, 101) | 1 câble · Cuivre (Ethernet)",
            TextOf(scene, "document.querySelector('.detail-branchement').getAttribute('aria-label')"));
        Settle(scene);
        Assert.AreEqual("0.25", TextOf(scene, "getComputedStyle(document.querySelector('svg.canevas g.etiquette[data-etiquette=\"l_1|port-a\"]')).opacity"));
        Assert.AreEqual("0.25", TextOf(scene, "getComputedStyle(document.querySelector('svg.canevas g.etiquette[data-etiquette=\"l_3|vlan\"]')).opacity"), "La pilule du faisceau s'estompe, même portée par le brin survolé.");
        Assert.AreEqual("0.25", TextOf(scene, "getComputedStyle(document.querySelector('svg.canevas g.lien[data-id=l_2]')).opacity"));
        Assert.AreEqual("1", TextOf(scene, "getComputedStyle(document.querySelector('svg.canevas g.etiquettes.detail g.etiquette')).opacity"));
        // Les étiquettes du brin sont sur lui : à sa hauteur, entre ses deux équipements.
        Assert.AreEqual("true", scene.Script("(() => { const p = document.querySelector('svg.canevas g.lien[data-id=l_3] path.prise').getBoundingClientRect(); const y = (p.top + p.bottom) / 2; return [...document.querySelectorAll('svg.canevas g.etiquettes.detail g.etiquette')].every((g) => { const b = g.getBoundingClientRect(); return b.top < y && b.bottom > y && b.left >= p.left - 1 && b.right <= p.right + 1; }); })()"));
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "Pas de défilement de côté.");
        scene.Picture($"schemas-paralleles-brin-{suffix}");

        // Le premier brin porte les badges du faisceau : survolé, ils s'estompent quand même, sans disparaître.
        (cx, cy) = SurLeCable(scene, "l_1");
        scene.Mouse("mouseMoved", cx, cy);
        scene.WaitFor("[...document.querySelectorAll('svg.canevas g.lien.vif')].map((g) => g.dataset.id).join('|') === 'l_1'");
        Assert.AreEqual("1/4|1/4|Access · U 10", TextOf(scene, Detail));
        Assert.AreEqual("false|false", TextOf(scene, "(() => { const c = document.querySelector('svg.canevas g.etiquette[data-etiquette=\"l_1|port-a\"]').classList; return c.contains('vif') + '|' + c.contains('remplacee'); })()"));

        // Le pointeur sur SW 1 : ses quatre câbles ressortent, et les étiquettes du faisceau avec eux.
        var (ex, ey) = PointDe(scene, "svg.canevas g.equipement[data-id=d_sw1] .pave", 0.5, 0.5);
        scene.Mouse("mouseMoved", ex, ey);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien.vif').length === 4 && document.querySelector('.detail-branchement') === null");
        Assert.AreEqual("true", scene.Script("document.querySelector('svg.canevas g.etiquette[data-etiquette=\"l_1|port-a\"]').classList.contains('vif')"));
        Assert.AreEqual(0, Count(scene, "svg.canevas g.etiquettes.detail g.etiquette"));
        var (vx, vy) = PointDe(scene, "svg.canevas", 0.02, 0.03);
        scene.Mouse("mouseMoved", vx, vy);
        scene.WaitFor("!document.querySelector('svg.canevas').classList.contains('foyer')");

        // « Épuré » : plus de badge de port ; seul un trunk garde son badge court, avec ses ports s'il n'est pas seul.
        scene.Script("document.querySelector('nav.outils button[aria-label=Affichage]').click()");
        scene.WaitFor("document.querySelector('.menu-affichage [data-densite=epure]') !== null");
        scene.Script("document.querySelector('.menu-affichage [data-densite=epure]').click()");
        scene.WaitFor(Pastilles + ".length === 2");
        CollectionAssert.AreEquivalent(ParallelesEnEpure, JsonSerializer.Deserialize<string[]>(TextOf(scene, "JSON.stringify(" + Pastilles + ")")));
        scene.Script("document.querySelector('nav.outils button[aria-label=Affichage]').click()");
        scene.WaitFor("document.querySelector('.menu-affichage') === null");
        Settle(scene);
        scene.Picture($"schemas-paralleles-epure-{suffix}");

        // En « Épuré » aussi, le brin survolé dit ses ports et sa configuration entière.
        (cx, cy) = SurLeCable(scene, "l_3");
        scene.Mouse("mouseMoved", cx, cy);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.etiquettes.detail g.etiquette').length === 3");
        Assert.AreEqual("1/2|1/3|Trunk · U 999 · T 100,101", TextOf(scene, Detail));
        Settle(scene);
        scene.Picture($"schemas-paralleles-epure-brin-{suffix}");
    }
}
