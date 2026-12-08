using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// La planche 46A dans l'éditeur des schémas, piste A1 : un faisceau de câbles parallèles plus large que le côté de
/// l'icône où il arrive s'y pose en éventail. Les câbles gardent leurs 16 pixels le long du trajet et se rapprochent
/// sur les derniers pixels ; aucun ne passe plus à côté de l'icône. En clair et en sombre, de 470 pixels à la très
/// grande largeur.
/// </summary>
public sealed partial class SchemasPageTests
{
    /// <summary>
    /// Quatre câbles entre SW 1 et SW 2, six entre SW 3 et SW 4, quatre à la verticale de SW 5 à un serveur (icône
    /// étroite), et deux entre SW 2 et SW 5, qui tiennent sur le côté.
    /// </summary>
    private const string Eventail = """
        {"format": 2, "titre": "Éventail", "vue": "physique",
         "vlans": [{"id":"v_10","numero":10,"nom":"Utilisateurs","couleur":"#2563eb","sousReseaux":[]}],
         "equipements": [
          {"id": "d_sw1", "type": "switch", "nom": "SW 1", "position": {"x":160,"y":140}, "gestion": {"adresse":"10.0.99.1/24"},
           "interfaces": [{"id":"i_1_1","nom":"1/1","vlan":{"mode":"acces","acces":10}}, {"id":"i_1_2","nom":"1/2","vlan":{"mode":"acces","acces":10}}, {"id":"i_1_3","nom":"1/3","vlan":{"mode":"acces","acces":10}}, {"id":"i_1_4","nom":"1/4","vlan":{"mode":"acces","acces":10}}]},
          {"id": "d_sw2", "type": "switch", "nom": "SW 2", "position": {"x":680,"y":140}, "gestion": {"adresse":"10.0.99.2/24"},
           "interfaces": [{"id":"i_2_1","nom":"1/1","vlan":{"mode":"acces","acces":10}}, {"id":"i_2_2","nom":"1/2","vlan":{"mode":"acces","acces":10}}, {"id":"i_2_3","nom":"1/3","vlan":{"mode":"acces","acces":10}}, {"id":"i_2_4","nom":"1/4","vlan":{"mode":"acces","acces":10}}, {"id":"i_2_5","nom":"1/5"}, {"id":"i_2_6","nom":"1/6"}]},
          {"id": "d_sw3", "type": "switch", "nom": "SW 3", "position": {"x":160,"y":420}, "gestion": {"adresse":"10.0.99.3/24"},
           "interfaces": [{"id":"i_3_1","nom":"1/1"}, {"id":"i_3_2","nom":"1/2"}, {"id":"i_3_3","nom":"1/3"}, {"id":"i_3_4","nom":"1/4"}, {"id":"i_3_5","nom":"1/5"}, {"id":"i_3_6","nom":"1/6"}]},
          {"id": "d_sw4", "type": "switch", "nom": "SW 4", "position": {"x":680,"y":420}, "gestion": {"adresse":"10.0.99.4/24"},
           "interfaces": [{"id":"i_4_1","nom":"1/1"}, {"id":"i_4_2","nom":"1/2"}, {"id":"i_4_3","nom":"1/3"}, {"id":"i_4_4","nom":"1/4"}, {"id":"i_4_5","nom":"1/5"}, {"id":"i_4_6","nom":"1/6"}]},
          {"id": "d_sw5", "type": "switch", "nom": "SW 5", "position": {"x":980,"y":110}, "gestion": {"adresse":"10.0.99.5/24"},
           "interfaces": [{"id":"i_5_1","nom":"1/1"}, {"id":"i_5_2","nom":"1/2"}, {"id":"i_5_3","nom":"1/3"}, {"id":"i_5_4","nom":"1/4"}, {"id":"i_5_5","nom":"1/5"}, {"id":"i_5_6","nom":"1/6"}]},
          {"id": "d_srv", "type": "serveur", "nom": "SRV 1", "position": {"x":980,"y":420}, "gestion": {"adresse":"10.0.99.6/24"},
           "interfaces": [{"id":"i_6_1","nom":"eth0"}, {"id":"i_6_2","nom":"eth1"}, {"id":"i_6_3","nom":"eth2"}, {"id":"i_6_4","nom":"eth3"}]}],
         "liens": [
          {"id":"l_1","a":{"equipement":"d_sw1","interface":"i_1_1"},"b":{"equipement":"d_sw2","interface":"i_2_1"},"support":"cuivre","points":[]},
          {"id":"l_2","a":{"equipement":"d_sw1","interface":"i_1_2"},"b":{"equipement":"d_sw2","interface":"i_2_2"},"support":"cuivre","points":[]},
          {"id":"l_3","a":{"equipement":"d_sw1","interface":"i_1_3"},"b":{"equipement":"d_sw2","interface":"i_2_3"},"support":"cuivre","points":[]},
          {"id":"l_4","a":{"equipement":"d_sw1","interface":"i_1_4"},"b":{"equipement":"d_sw2","interface":"i_2_4"},"support":"cuivre","points":[]},
          {"id":"l_5","a":{"equipement":"d_sw3","interface":"i_3_1"},"b":{"equipement":"d_sw4","interface":"i_4_1"},"support":"cuivre","points":[]},
          {"id":"l_6","a":{"equipement":"d_sw3","interface":"i_3_2"},"b":{"equipement":"d_sw4","interface":"i_4_2"},"support":"cuivre","points":[]},
          {"id":"l_7","a":{"equipement":"d_sw3","interface":"i_3_3"},"b":{"equipement":"d_sw4","interface":"i_4_3"},"support":"cuivre","points":[]},
          {"id":"l_8","a":{"equipement":"d_sw3","interface":"i_3_4"},"b":{"equipement":"d_sw4","interface":"i_4_4"},"support":"cuivre","points":[]},
          {"id":"l_9","a":{"equipement":"d_sw3","interface":"i_3_5"},"b":{"equipement":"d_sw4","interface":"i_4_5"},"support":"cuivre","points":[]},
          {"id":"l_10","a":{"equipement":"d_sw3","interface":"i_3_6"},"b":{"equipement":"d_sw4","interface":"i_4_6"},"support":"cuivre","points":[]},
          {"id":"l_11","a":{"equipement":"d_sw5","interface":"i_5_1"},"b":{"equipement":"d_srv","interface":"i_6_1"},"support":"cuivre","points":[]},
          {"id":"l_12","a":{"equipement":"d_sw5","interface":"i_5_2"},"b":{"equipement":"d_srv","interface":"i_6_2"},"support":"cuivre","points":[]},
          {"id":"l_13","a":{"equipement":"d_sw5","interface":"i_5_3"},"b":{"equipement":"d_srv","interface":"i_6_3"},"support":"cuivre","points":[]},
          {"id":"l_14","a":{"equipement":"d_sw5","interface":"i_5_4"},"b":{"equipement":"d_srv","interface":"i_6_4"},"support":"cuivre","points":[]},
          {"id":"l_15","a":{"equipement":"d_sw2","interface":"i_2_5"},"b":{"equipement":"d_sw5","interface":"i_5_5"},"support":"cuivre","points":[]},
          {"id":"l_16","a":{"equipement":"d_sw2","interface":"i_2_6"},"b":{"equipement":"d_sw5","interface":"i_5_6"},"support":"cuivre","points":[]}]}
        """;

    /// <summary>Six câbles coudés entre deux switchs : ils partent par le dessous de l'un, large de 57 pixels pour 80.</summary>
    private const string EventailCoude = """
        {"format": 2, "titre": "Éventail coudé", "vue": "physique", "cablesCoudes": true,
         "equipements": [
          {"id": "d_a", "type": "switch", "nom": "SW A", "position": {"x":200,"y":140},
           "interfaces": [{"id":"i_a_1","nom":"1/1"}, {"id":"i_a_2","nom":"1/2"}, {"id":"i_a_3","nom":"1/3"}, {"id":"i_a_4","nom":"1/4"}, {"id":"i_a_5","nom":"1/5"}, {"id":"i_a_6","nom":"1/6"}]},
          {"id": "d_b", "type": "switch", "nom": "SW B", "position": {"x":640,"y":440},
           "interfaces": [{"id":"i_b_1","nom":"1/1"}, {"id":"i_b_2","nom":"1/2"}, {"id":"i_b_3","nom":"1/3"}, {"id":"i_b_4","nom":"1/4"}, {"id":"i_b_5","nom":"1/5"}, {"id":"i_b_6","nom":"1/6"}]}],
         "liens": [
          {"id":"l_1","a":{"equipement":"d_a","interface":"i_a_1"},"b":{"equipement":"d_b","interface":"i_b_1"},"support":"cuivre","points":[]},
          {"id":"l_2","a":{"equipement":"d_a","interface":"i_a_2"},"b":{"equipement":"d_b","interface":"i_b_2"},"support":"cuivre","points":[]},
          {"id":"l_3","a":{"equipement":"d_a","interface":"i_a_3"},"b":{"equipement":"d_b","interface":"i_b_3"},"support":"cuivre","points":[]},
          {"id":"l_4","a":{"equipement":"d_a","interface":"i_a_4"},"b":{"equipement":"d_b","interface":"i_b_4"},"support":"cuivre","points":[]},
          {"id":"l_5","a":{"equipement":"d_a","interface":"i_a_5"},"b":{"equipement":"d_b","interface":"i_b_5"},"support":"cuivre","points":[]},
          {"id":"l_6","a":{"equipement":"d_a","interface":"i_a_6"},"b":{"equipement":"d_b","interface":"i_b_6"},"support":"cuivre","points":[]}]}
        """;

    /// <summary>La hauteur de chacun des quatre câbles de SW 1 à SW 2 le long du trajet : 16 px entre deux, autour de 140.</summary>
    private static readonly double[] QuatreTrajets = [116d, 132d, 148d, 164d];

    /// <summary>Les points du tracé de chaque câble demandé, dans le plan : « l_1 » → [[x, y], …].</summary>
    private static double[][][] TracesOf(IslandScene scene, params string[] ids)
    {
        var script = "JSON.stringify(" + JsonSerializer.Serialize(ids) + ".map((id) => document.querySelector('svg.canevas g.lien[data-id=' + id + '] path.prise').getAttribute('d').split(/[ML]/).filter(Boolean).map((p) => p.trim().split(' ').map(Number))))";
        return JsonSerializer.Deserialize<double[][][]>(TextOf(scene, script))!;
    }

    private static double Span(IEnumerable<double> values)
    {
        var list = values.ToList();
        return list.Max() - list.Min();
    }

    [EngineTest]
    [DataRow(ThemeKind.Light, 1280d)]
    [DataRow(ThemeKind.Dark, 1280d)]
    [DataRow(ThemeKind.Dark, 470d)]
    [DataRow(ThemeKind.Light, 2560d)]
    public void A_bundle_wider_than_the_side_of_the_icon_lands_on_it_as_a_fan(ThemeKind theme, double width)
    {
        using var scene = new IslandScene(Eventail, theme: theme);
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
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 16");
        Settle(scene);

        // Quatre câbles entre deux switchs : 16 px sur le trajet (48 en tout), et les quatre bouts sur le côté de
        // l'icône, haut de 29 px, à chaque équipement.
        var four = TracesOf(scene, "l_1", "l_2", "l_3", "l_4");
        foreach (var trace in four)
        {
            Assert.HasCount(4, trace, "le bout, le point où le câble rejoint son trajet, et de même à l'autre bout");
            Assert.AreEqual(trace[1][1], trace[2][1], "le trajet reste droit");
            Assert.IsTrue(trace[1][0] - trace[0][0] is >= 20 and <= 30, "il se rapproche sur 20 à 30 px");
            Assert.IsTrue(trace[3][0] - trace[2][0] is >= 20 and <= 30, "de même à l'arrivée");
        }
        CollectionAssert.AreEquivalent(QuatreTrajets, four.Select(trace => trace[1][1]).ToList());
        Assert.AreEqual(0d, Span(four.Select(trace => trace[0][0])), "tous sur le même côté de SW 1");
        Assert.AreEqual(0d, Span(four.Select(trace => trace[3][0])), "tous sur le même côté de SW 2");
        Assert.IsTrue(Span(four.Select(trace => trace[0][1])) is > 20 and < 29, "sur le côté de l'icône, pas à côté d'elle");
        Assert.IsTrue(Span(four.Select(trace => trace[3][1])) is > 20 and < 29);
        // L'ordre des câbles est le même sur l'icône que sur le trajet : ils ne se croisent pas.
        CollectionAssert.AreEqual(four.OrderBy(trace => trace[1][1]).Select(trace => trace[0][1]).ToList(), four.Select(trace => trace[0][1]).OrderBy(y => y).ToList());

        // Six câbles : toujours 16 px sur le trajet (80 en tout), le même côté de 29 px pour les six.
        var six = TracesOf(scene, "l_5", "l_6", "l_7", "l_8", "l_9", "l_10");
        Assert.IsTrue(six.All(trace => trace.Length == 4));
        Assert.AreEqual(80d, Span(six.Select(trace => trace[1][1])));
        Assert.IsTrue(Span(six.Select(trace => trace[0][1])) is > 20 and < 29);
        Assert.AreEqual(6, six.Select(trace => Math.Round(trace[0][1], 1)).Distinct().Count(), "six bouts distincts");

        // Vers le serveur, à la verticale : le dessus du switch est assez large, le câble en part droit ; l'éventail
        // ne se forme que du côté du serveur, étroit.
        var down = TracesOf(scene, "l_11", "l_12", "l_13", "l_14");
        foreach (var trace in down)
        {
            Assert.HasCount(3, trace);
            Assert.AreEqual(trace[0][0], trace[1][0], "droit jusqu'à l'éventail");
        }
        Assert.AreEqual(48d, Span(down.Select(trace => trace[0][0])));
        Assert.AreEqual(0d, Span(down.Select(trace => trace[2][1])), "tous sur le dessus du serveur");
        Assert.IsTrue(Span(down.Select(trace => trace[2][0])) is > 20 and < 35);

        // Deux câbles tiennent sur le côté : rien ne change pour eux.
        Assert.IsTrue(TracesOf(scene, "l_15", "l_16").All(trace => trace.Length == 2));

        // Chaque faisceau garde un badge par bout (« 1/1–4 » sur SW 1, SW 2 et SW 5) ; rien ne défile de côté.
        Assert.AreEqual("3", scene.Script(Pastilles + ".filter((t) => t === '1/1–4').length"));
        Assert.AreEqual("2", scene.Script(Pastilles + ".filter((t) => t === '1/1–6').length"));
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "Pas de défilement de côté.");
        scene.Picture($"schemas-eventail-repos-{suffix}");

        // Le pointeur sur le brin du haut : lui seul ressort, de l'icône à l'icône, ses ports sur lui.
        var (cx, cy) = SurLeCable(scene, "l_1");
        scene.Mouse("mouseMoved", cx, cy);
        scene.WaitFor("document.querySelector('svg.canevas').classList.contains('foyer') && document.querySelector('.detail-branchement') !== null");
        Assert.AreEqual("l_1", TextOf(scene, "[...document.querySelectorAll('svg.canevas g.lien.vif')].map((g) => g.dataset.id).join('|')"));
        Assert.AreEqual("1/1|1/1|Access · U 10", TextOf(scene, Detail));
        Settle(scene);
        Assert.AreEqual("true", scene.Script("(() => { const p = document.querySelector('svg.canevas g.lien[data-id=l_1] path.prise').getBoundingClientRect(); return [...document.querySelectorAll('svg.canevas g.etiquettes.detail g.etiquette')].every((g) => { const b = g.getBoundingClientRect(); return b.left >= p.left - 1 && b.right <= p.right + 1; }); })()"), "Les étiquettes du brin restent entre ses deux équipements.");
        scene.Picture($"schemas-eventail-brin-{suffix}");
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_fanned_elbow_cable_still_slides_its_landing(ThemeKind theme)
    {
        using var scene = new IslandScene(EventailCoude, theme: theme);
        OpenEditor(scene);
        var id = scene.Schemas.Schemas().Value.Single().Id;
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 6");
        Settle(scene);

        // Six câbles coudés, en Z : deux coins chacun, plus un point par bout là où l'éventail rejoint le câble.
        var traces = TracesOf(scene, "l_1", "l_2", "l_3", "l_4", "l_5", "l_6");
        foreach (var trace in traces)
        {
            Assert.HasCount(6, trace);
            Assert.AreEqual(trace[1][0], trace[2][0], "le premier segment reste vertical après l'éventail");
            Assert.AreEqual(trace[2][1], trace[3][1], "le palier reste horizontal");
            Assert.AreEqual(trace[3][0], trace[4][0], "le dernier segment reste vertical avant l'éventail");
        }
        Assert.AreEqual(80d, Span(traces.Select(trace => trace[1][0])), "16 px entre deux câbles sur le trajet");
        Assert.IsTrue(Span(traces.Select(trace => trace[0][0])) is > 40 and < 57, "sur le dessous de l'icône, large de 57 px");
        Assert.AreEqual(0d, Span(traces.Select(trace => trace[0][1])));
        scene.Picture($"schemas-eventail-coudes-{(theme == ThemeKind.Dark ? "sombre" : "clair")}");

        // Le palier du troisième câble, saisi et descendu : c'est bien son palier qui coulisse (le câble garde sa forme,
        // sans point de passage), comme avant l'éventail.
        JsonNode Link(string link) => ((JsonArray)JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!["liens"]!).Single(l => l!["id"]!.GetValue<string>() == link)!;
        Assert.IsNull(Link("l_3")["palier"]);
        var landing = traces[2][2][1];
        var grip = JsonSerializer.Deserialize<double[]>(TextOf(scene, "(() => { const p = document.querySelector('svg.canevas g.lien[data-id=l_3] path.prise'); const m = p.getPointAtLength(p.getTotalLength() * 0.5).matrixTransform(p.getScreenCTM()); return JSON.stringify([m.x, m.y, p.getScreenCTM().d]); })()"))!;
        scene.Drag(grip[0], grip[1], grip[0], grip[1] + (40 * grip[2]));
        UiThread.Until(() => Link("l_3")["palier"] is not null, TimeSpan.FromSeconds(20));
        Assert.AreEqual("y", Link("l_3")["palier"]!["axe"]!.GetValue<string>());
        // Sa position s'enregistre sur l'axe du faisceau (8 px sous ce câble-ci), aimantée à la grille.
        Assert.IsTrue(Link("l_3")["palier"]!["position"]!.GetValue<double>() - landing is >= 30 and <= 70, "le palier a suivi le pointeur, de 40 px vers le bas");
        scene.WaitFor("(() => { const d = document.querySelector('svg.canevas g.lien[data-id=l_3] path.prise').getAttribute('d').split(/[ML]/).filter(Boolean).map((p) => p.trim().split(' ').map(Number)); return d.length === 6 && d[2][1] === d[3][1] && d[2][1] > " + landing.ToString(CultureInfo.InvariantCulture) + " + 20; })()");
        Assert.IsTrue(((JsonArray)JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!["liens"]!).All(l => ((JsonArray)l!["points"]!).Count == 0), "aucun point de passage n'est né du geste");
    }
}
