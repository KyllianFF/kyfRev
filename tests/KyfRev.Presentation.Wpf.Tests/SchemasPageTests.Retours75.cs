using System.Text.Json.Nodes;
using KyfRev.Application.Model;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

// Les retours de l'essai.75 (13/12) : le plan qui filait hors de la vue quand la fenêtre se réduisait ou quittait le plein
// écran de la présentation, et un grand réseau décrit en une phrase, rangé comme la maquette 59A.
public sealed partial class SchemasPageTests
{
    /// <summary>Le dessin entier (ses équipements) est dans le plan : rien ne dépasse de ses bords.</summary>
    private const string DrawingInside =
        "(() => { const s = document.querySelector('svg.canevas').getBoundingClientRect(); return [...document.querySelectorAll('svg.canevas g.equipement')].every((g) => { const r = g.getBoundingClientRect(); return r.left >= s.left && r.right <= s.right && r.top >= s.top && r.bottom <= s.bottom; }); })()";

    /// <summary>Le milieu du dessin, à moins de 40 px du milieu du plan, de gauche à droite.</summary>
    private const string DrawingCentred =
        "(() => { const s = document.querySelector('svg.canevas').getBoundingClientRect(); const r = [...document.querySelectorAll('svg.canevas g.equipement')].map((g) => g.getBoundingClientRect()); return Math.abs((Math.min(...r.map((x) => x.left)) + Math.max(...r.map((x) => x.right))) / 2 - (s.left + s.width / 2)) < 40; })()";

    /// <summary>Le point du dessin au milieu du plan, à l'unité près : « x y ».</summary>
    private const string PlanMiddle =
        "(() => { const v = document.querySelector('svg.canevas').viewBox.baseVal; return Math.round(v.x + v.width / 2) + ' ' + Math.round(v.y + v.height / 2); })()";

    /// <summary>Le niveau de zoom que la barre affiche, en pour cent.</summary>
    private static int ZoomOf(IslandScene scene) =>
        int.Parse(TextOf(scene, "document.querySelector('.niveau').textContent.replace(/[^0-9]/g, '')"), System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Donne une taille à la page, et laisse l'observateur des tailles en rendre compte.</summary>
    private static void ResizePage(IslandScene scene, double width, double? height = null)
    {
        const string size = "document.documentElement.clientWidth + ' ' + document.documentElement.clientHeight";
        var before = scene.Script(size);
        scene.Page.Width = width;
        scene.Page.Height = height ?? scene.Page.Height;
        TestShell.Flush();
        UiThread.Until(() => scene.Script(size) != before, TimeSpan.FromSeconds(20));
        LetTwoFramesPass(scene);
    }

    /// <summary>Une touche sur le plan : « 0 » le cadre entier, « + » le grossit.</summary>
    private static void PressOnPlan(IslandScene scene, string key)
    {
        scene.Script("document.querySelector('svg.canevas').focus()");
        scene.Script("document.querySelector('svg.canevas').dispatchEvent(new KeyboardEvent('keydown', { key: '" + key + "', bubbles: true, cancelable: true }))");
        Settle(scene);
        LetTwoFramesPass(scene);
    }

    /// <summary>
    /// Laisse passer deux images du moteur : l'observateur des tailles a rendu compte de la dernière mise en page. Il parle
    /// après les rappels d'une image, donc avant ceux de la suivante.
    /// </summary>
    private static void LetTwoFramesPass(IslandScene scene)
    {
        scene.Script("window.__deuxImages = false; requestAnimationFrame(() => requestAnimationFrame(() => { window.__deuxImages = true; }))");
        scene.WaitFor("window.__deuxImages === true");
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void The_drawing_stays_whole_when_the_window_shrinks_gets_its_zoom_back_and_fits_again_after_presenting(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: theme);
        ResizePage(scene, 2400);
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        PressOnPlan(scene, "0");
        Assert.AreEqual("true", scene.Script(DrawingInside));
        Assert.AreEqual("true", scene.Script(DrawingCentred));
        var zoom = ZoomOf(scene);

        // La fenêtre se réduit, en deux fois : le dessin, qui se voyait entier, le reste. Avant, au milieu et au zoom gardés,
        // ses bords sortaient de la vue.
        ResizePage(scene, 1200);
        ResizePage(scene, 1000);
        Settle(scene);
        Assert.AreEqual("true", scene.Script(DrawingInside), "réduite, la fenêtre montre encore tout le dessin");
        Assert.AreEqual("true", scene.Script(DrawingCentred), "réduite, le dessin est au milieu du plan");
        Assert.IsLessThan(zoom, ZoomOf(scene), "réduite, la fenêtre a dézoomé pour le garder entier");
        scene.Picture($"schemas-fenetre-reduite-{ThemeName(theme)}");

        // Rendue à sa taille, elle retrouve son zoom : le dessin ne reste pas petit dans une grande fenêtre.
        ResizePage(scene, 2400);
        Settle(scene);
        Assert.AreEqual(zoom, ZoomOf(scene), "agrandie, la fenêtre retrouve le zoom d'avant la réduction");
        Assert.AreEqual("true", scene.Script(DrawingInside), "agrandie, tout le dessin est dans le plan");
        Assert.AreEqual("true", scene.Script(DrawingCentred), "agrandie, le dessin est au milieu du plan");
        scene.Picture($"schemas-fenetre-rendue-{ThemeName(theme)}");

        // Présenter en grand, puis quitter : la fenêtre reprend sa taille après coup, le plan se cadre entier à cette taille.
        scene.Script("document.querySelector('header [data-outil=presenter]').click()");
        scene.WaitFor(Presenting);
        Settle(scene);
        LetTwoFramesPass(scene);
        var presented = ZoomOf(scene);
        PressInEditor(scene, "Escape");
        scene.WaitFor("!(" + Presenting + ")");
        ResizePage(scene, 760);
        Settle(scene);
        Assert.AreEqual("true", scene.Script(DrawingInside), "après la présentation, tout le dessin est dans le plan");
        Assert.AreNotEqual(presented, ZoomOf(scene), "après la présentation, le plan s'est recadré");
        scene.Picture($"schemas-apres-presentation-{ThemeName(theme)}");
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_plan_zoomed_past_its_edges_keeps_its_middle_and_zoom_when_the_window_shrinks(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: theme);
        ResizePage(scene, 2400);
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        PressOnPlan(scene, "0");
        PressOnPlan(scene, "+");
        PressOnPlan(scene, "+");
        PressOnPlan(scene, "+");
        Assert.AreEqual("false", scene.Script(DrawingInside), "zoomé, le dessin déborde du plan");
        var (middle, zoom) = (TextOf(scene, PlanMiddle), ZoomOf(scene));

        // On regardait un endroit du plan : la fenêtre réduite y reste, sans dézoomer.
        ResizePage(scene, 1000);
        Assert.AreEqual((middle, zoom), (TextOf(scene, PlanMiddle), ZoomOf(scene)), "réduite, la fenêtre garde le milieu et le zoom");
        scene.Picture($"schemas-fenetre-reduite-zoomee-{ThemeName(theme)}");
        ResizePage(scene, 2400);
        Assert.AreEqual((middle, zoom), (TextOf(scene, PlanMiddle), ZoomOf(scene)), "agrandie aussi");
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_framing_chosen_in_the_smaller_window_is_kept_when_it_grows_back(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: theme);
        ResizePage(scene, 2400);
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        PressOnPlan(scene, "0");
        var whole = ZoomOf(scene);

        // « Ajuster » dans la fenêtre réduite donne le cadrage qu'elle avait déjà pris d'elle-même : c'est pourtant un choix.
        // Agrandie, elle le garde ; le zoom d'avant ne revient que si personne n'a touché au plan.
        ResizePage(scene, 1000);
        PressOnPlan(scene, "0");
        var (middle, zoom) = (TextOf(scene, PlanMiddle), ZoomOf(scene));
        Assert.IsLessThan(whole, zoom);
        ResizePage(scene, 2400);
        Assert.AreEqual((middle, zoom), (TextOf(scene, PlanMiddle), ZoomOf(scene)), "agrandie, la fenêtre garde le cadrage choisi");
    }

    /// <summary>Une longue salle, plus large que haute : cinq équipements de front, un poste sous chaque bout. Cadrée à 2400 px, elle va d'un bord à l'autre.</summary>
    private static string LongueSalle()
    {
        static JsonObject Device(string id, string type, double x, double y) => new() { ["id"] = id, ["type"] = type, ["nom"] = id.ToUpperInvariant(), ["position"] = new JsonObject { ["x"] = x, ["y"] = y }, ["interfaces"] = new JsonArray() };
        return new JsonObject
        {
            ["format"] = 2,
            ["titre"] = "Longue salle",
            ["vue"] = "physique",
            ["equipements"] = new JsonArray(Device("a", "routeur", 0, 0), Device("b", "switch", 300, 0), Device("c", "switch", 600, 0), Device("d", "serveur", 900, 0), Device("e", "serveur", 1200, 0), Device("f", "pc", 0, 300), Device("g", "pc", 1200, 300)),
            ["liens"] = new JsonArray(),
        }.ToJsonString();
    }

    private static void OpenLongueSalle(IslandScene scene, double width)
    {
        if (width != scene.Page.Width)
        {
            ResizePage(scene, width);
        }
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.equipement').length === 7");
        PressOnPlan(scene, "0");
        Assert.AreEqual("true", scene.Script(DrawingInside));
    }

    /// <summary>Aucun équipement n'est sous le tiroir ouvert : ils sont à côté de lui, ou au-dessus en fenêtre étroite.</summary>
    private const string DrawingClearOfThePane =
        "(() => { const t = document.querySelector('.volet.ouvert').getBoundingClientRect(); return [...document.querySelectorAll('svg.canevas g.equipement')].every((g) => { const r = g.getBoundingClientRect(); return r.right <= t.left || r.bottom <= t.top; }); })()";

    /// <summary>Laisse finir le glissement du plan, qui dure 200 ms image par image : il ne bouge plus depuis 120 ms.</summary>
    private static void LetThePlanRest(IslandScene scene)
    {
        LetTwoFramesPass(scene);
        scene.Script("(() => { window.__repos = false; let vu = '', depuis = performance.now(); (function image() { const ici = document.querySelector('svg.canevas').getAttribute('viewBox'); if (ici !== vu) { vu = ici; depuis = performance.now(); } if (performance.now() - depuis > 120) window.__repos = true; else requestAnimationFrame(image); })(); })()");
        scene.WaitFor("window.__repos === true");
        Settle(scene);
    }

    private static void ClosePane(IslandScene scene)
    {
        PressInEditor(scene, "Escape");
        scene.WaitFor("document.querySelector('.volet.ouvert') === null");
        LetThePlanRest(scene);
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void The_drawing_is_whole_beside_the_pane_that_covered_its_edge_when_the_window_shrinks(ThemeKind theme)
    {
        using var scene = new IslandScene(LongueSalle(), theme: theme);
        OpenLongueSalle(scene, 2400);
        var (start, zoom) = (TextOf(scene, PlanMiddle), ZoomOf(scene));
        // Le tiroir s'ouvre sur le bord droit du dessin ; l'équipement choisi, au milieu, se voit : rien ne bouge.
        SelectDevice(scene, "c", "C");
        LetThePlanRest(scene);
        Assert.AreEqual("false", scene.Script(DrawingClearOfThePane));
        Assert.AreEqual((start, zoom), (TextOf(scene, PlanMiddle), ZoomOf(scene)));

        // Ce que le tiroir cache n'a pas été mis hors de vue : réduite, la fenêtre montre tout le dessin, à côté de lui.
        ResizePage(scene, 1000);
        Settle(scene);
        Assert.AreEqual("true", scene.Script(DrawingInside), "réduite, la fenêtre montre encore tout le dessin");
        Assert.AreEqual("true", scene.Script(DrawingClearOfThePane), "aucun équipement n'est sous le tiroir");
        scene.Picture($"schemas-fenetre-reduite-tiroir-{ThemeName(theme)}");

        // Le tiroir refermé, la fenêtre n'a pas changé : rien ne bouge. Rendue à sa taille, elle retrouve son zoom.
        var (middle, smaller) = (TextOf(scene, PlanMiddle), ZoomOf(scene));
        Assert.IsLessThan(zoom, smaller);
        ClosePane(scene);
        Assert.AreEqual((middle, smaller), (TextOf(scene, PlanMiddle), ZoomOf(scene)));
        ResizePage(scene, 2400);
        Assert.AreEqual((start, zoom), (TextOf(scene, PlanMiddle), ZoomOf(scene)), "agrandie, la fenêtre retrouve le cadrage d'avant la réduction");
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void The_drawing_the_plan_pushed_out_by_itself_is_whole_above_the_drawer_of_a_narrow_window(ThemeKind theme)
    {
        using var scene = new IslandScene(LongueSalle(), theme: theme);
        OpenLongueSalle(scene, 1300);
        var zoom = ZoomOf(scene);
        // Un cadrage fait à la main, où tout le dessin se voit : il compte autant que « Tout voir ».
        PressOnPlan(scene, "+");
        PressOnPlan(scene, "-");
        Assert.AreEqual("true", scene.Script(DrawingInside));
        // Pour sortir l'équipement choisi de sous le tiroir, le plan a poussé l'autre bout du dessin hors de la vue.
        SelectDevice(scene, "e", "E");
        LetThePlanRest(scene);
        Assert.AreEqual("false", scene.Script(DrawingInside));

        Narrow(scene);
        LetThePlanRest(scene);
        Assert.AreEqual("true", scene.Script(DrawingInside), "étroite, la fenêtre montre tout le dessin");
        Assert.AreEqual("true", scene.Script(DrawingClearOfThePane), "il est au-dessus du tiroir");
        scene.Picture($"schemas-fenetre-etroite-tiroir-{ThemeName(theme)}");
        ResizePage(scene, 1300);
        Assert.AreEqual(zoom, ZoomOf(scene), "agrandie, la fenêtre retrouve le zoom d'avant la réduction");
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void The_drawing_stays_whole_when_the_window_shrinks_by_small_steps_with_an_edge_device_chosen(ThemeKind theme)
    {
        using var scene = new IslandScene(LongueSalle(), theme: theme);
        OpenLongueSalle(scene, 2400);
        SelectDevice(scene, "a", "A");
        LetThePlanRest(scene);
        PressOnPlan(scene, "0");
        var (start, zoom) = (TextOf(scene, PlanMiddle), ZoomOf(scene));

        // Le bord de la fenêtre qu'on tire, 20 px à la fois. Juste avant que le dessin ne tienne plus, les 24 px voulus
        // autour de l'équipement choisi poussaient l'autre bout hors de la vue, et plus rien ne le recadrait.
        for (var width = 2380; width >= 1000; width -= 20)
        {
            ResizePage(scene, width);
            Assert.AreEqual("true", scene.Script(DrawingInside), $"à {width} px, tout le dessin est dans le plan");
            Assert.AreEqual("true", scene.Script(DrawingClearOfThePane), $"à {width} px, aucun équipement n'est sous le tiroir");
        }
        var (middle, smaller) = (TextOf(scene, PlanMiddle), ZoomOf(scene));
        scene.Picture($"schemas-fenetre-reduite-par-pas-{ThemeName(theme)}");

        // Rendue, la fenêtre retrouve le cadrage de départ : en chemin, l'air voulu autour de l'équipement n'a pas fait
        // glisser un dessin qui se voyait entier. D'un coup, le même cadrage qu'à petits pas.
        ResizePage(scene, 2400);
        Assert.AreEqual((start, zoom), (TextOf(scene, PlanMiddle), ZoomOf(scene)));
        ResizePage(scene, 1000);
        Assert.AreEqual((middle, smaller), (TextOf(scene, PlanMiddle), ZoomOf(scene)));
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void Choosing_a_device_in_the_smaller_window_does_not_lose_the_zoom_it_gets_back(ThemeKind theme)
    {
        using var scene = new IslandScene(LongueSalle(), theme: theme);
        OpenLongueSalle(scene, 2400);
        var (middle, zoom) = (TextOf(scene, PlanMiddle), ZoomOf(scene));
        ResizePage(scene, 1000);
        var reduced = TextOf(scene, PlanMiddle);

        // Le plan glisse tout seul pour sortir l'équipement de sous le tiroir : personne n'a zoomé ni glissé.
        SelectDevice(scene, "e", "E");
        LetThePlanRest(scene);
        Assert.AreNotEqual(reduced, TextOf(scene, PlanMiddle), "le plan a glissé");
        scene.Picture($"schemas-fenetre-reduite-choix-{ThemeName(theme)}");
        ClosePane(scene);
        ResizePage(scene, 2400);
        Assert.AreEqual((middle, zoom), (TextOf(scene, PlanMiddle), ZoomOf(scene)), "agrandie, la fenêtre retrouve le cadrage d'avant la réduction");
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_drawing_changed_in_the_smaller_window_is_whole_when_it_grows_back(ThemeKind theme)
    {
        using var scene = new IslandScene(LongueSalle(), theme: theme);
        OpenLongueSalle(scene, 2400);
        var zoom = ZoomOf(scene);
        ResizePage(scene, 1000);

        // Un équipement descendu à la main dans la place libre sous le dessin : au cadrage de la grande fenêtre, il serait
        // loin sous son bord.
        static string Pointer(string kind, string target, int dy) => "(() => { const e = document.querySelector('" + target + "'), r = document.querySelector('svg.canevas g.equipement[data-id=f]').getBoundingClientRect(); window.__prise ??= { x: r.left + r.width / 2, y: r.top + r.height * 0.35 }; e.dispatchEvent(new PointerEvent('" + kind + "', { bubbles: true, cancelable: true, button: " + (kind == "pointermove" ? "-1" : "0") + ", clientX: window.__prise.x, clientY: window.__prise.y + " + dy.ToString(System.Globalization.CultureInfo.InvariantCulture) + ", pointerId: 1 })); })()";
        const string device = "svg.canevas g.equipement[data-id=f]";
        scene.Script("Element.prototype.setPointerCapture = () => {}");
        scene.Script(Pointer("pointerdown", device, 0));
        scene.Script(Pointer("pointermove", "svg.canevas", 60));
        scene.Script(Pointer("pointermove", "svg.canevas", 220));
        scene.Script(Pointer("pointerup", "svg.canevas", 220));
        LetThePlanRest(scene);
        ClosePane(scene);
        Assert.AreEqual("true", scene.Script(DrawingInside), "descendu, il se voit encore dans la fenêtre réduite");

        ResizePage(scene, 2400);
        Assert.AreEqual("true", scene.Script(DrawingInside), "agrandie, la fenêtre montre tout le dessin modifié");
        Assert.IsLessThan(zoom, ZoomOf(scene), "il ne tient plus au zoom d'avant");
        scene.Picture($"schemas-fenetre-rendue-dessin-change-{ThemeName(theme)}");
    }

    /// <summary>Le haut du dessin passe sous ce que <paramref name="selector"/> désigne, sans être caché par lui.</summary>
    private static string DrawingBelow(string selector) =>
        "(() => { const b = document.querySelector('" + selector + "').getBoundingClientRect().bottom; return [...document.querySelectorAll('svg.canevas g.equipement')].every((g) => g.getBoundingClientRect().top >= b); })()";

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_simulated_failure_is_framed_below_its_banner_in_a_narrow_window(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: theme);
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        PressOnPlan(scene, "0");
        // Internet, tout en haut du dessin : c'est lui que le bandeau cacherait.
        scene.Script("document.querySelector('svg.canevas g.equipement[data-id=net]').dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: 300, clientY: 300 }))");
        scene.WaitFor("[...document.querySelectorAll('.menu button')].some((b) => b.textContent.includes('Simuler sa panne'))");
        scene.Script("[...document.querySelectorAll('.menu button')].find((b) => b.textContent.includes('Simuler sa panne')).click()");
        scene.WaitFor("document.querySelector('svg.canevas g.equipement.en-panne[data-id=net]') !== null && document.querySelector('.bandeau-panne') !== null");
        LetThePlanRest(scene);

        Narrow(scene);
        LetThePlanRest(scene);
        Assert.AreEqual("true", scene.Script(DrawingBelow(".bandeau-panne")), "tout le dessin est sous le bandeau");
        Assert.AreEqual("true", scene.Script(DrawingClearOfThePane), "et au-dessus du tiroir");
        scene.Picture($"schemas-panne-sous-le-bandeau-{ThemeName(theme)}");

        // « Ajuster » compte le bandeau aussi.
        PressOnPlan(scene, "+");
        PressOnPlan(scene, "0");
        Assert.AreEqual("true", scene.Script(DrawingBelow(".bandeau-panne")), "« Ajuster » cadre sous le bandeau");
        Assert.AreEqual("true", scene.Script(DrawingClearOfThePane));
    }

    [EngineTest]
    public void Without_room_below_the_banner_the_drawing_is_still_framed_below_the_header()
    {
        using var scene = new IslandScene(LongueSalle());
        ResizePage(scene, 1300, 700);
        OpenLongueSalle(scene, 1300);
        scene.Script("document.querySelector('svg.canevas g.equipement[data-id=c]').dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: 300, clientY: 300 }))");
        scene.WaitFor("[...document.querySelectorAll('.menu button')].some((b) => b.textContent.includes('Simuler sa panne'))");
        scene.Script("[...document.querySelectorAll('.menu button')].find((b) => b.textContent.includes('Simuler sa panne')).click()");
        scene.WaitFor("document.querySelector('.bandeau-panne') !== null");
        Narrow(scene);
        PressOnPlan(scene, "0");

        // 470 × 700, tiroir ouvert : sous le bandeau, il ne reste pas de quoi voir. Le dessin est au milieu de ce qui reste
        // entre l'en-tête et le tiroir ; avant, au milieu de tout ce qui est au-dessus du tiroir, en-tête compris.
        Assert.AreEqual("true", scene.Script(DrawingClearOfThePane));
        Assert.AreEqual("true", scene.Script("(() => { const r = [...document.querySelectorAll('svg.canevas g.equipement')].map((g) => g.getBoundingClientRect()); const milieu = (Math.min(...r.map((x) => x.top)) + Math.max(...r.map((x) => x.bottom))) / 2; return Math.abs(milieu - (60 + document.querySelector('.volet.ouvert').getBoundingClientRect().top) / 2) < 12; })()"), "le dessin est entre l'en-tête et le tiroir");
        scene.Picture("schemas-panne-470x700");
    }

    [EngineTest]
    public void The_proposed_network_stays_below_the_sentence_when_the_window_shrinks()
    {
        using var scene = new IslandScene(PlanVide());
        ResizePage(scene, 1500, 900);
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelector('.invite [data-geste=decrire]') !== null");
        scene.Script("document.querySelector('.invite [data-geste=decrire]').click()");
        scene.WaitFor("document.querySelector('[data-champ-decrire] textarea') !== null");
        WriteSentence(scene, "1 routeur, 2 switchs, 24 postes, 4 serveurs, 9 imprimantes");
        scene.WaitFor(Previewed + " === 40");
        LetThePlanRest(scene);
        Assert.AreEqual("true", scene.Script(DrawingBelow("[data-champ-decrire]")));

        // La phrase reste ouverte en haut du plan : moins haute, la fenêtre cadre encore l'aperçu dessous.
        foreach (var (width, height) in new[] { (1500d, 700d), (1300d, 700d), (1000d, 600d) })
        {
            ResizePage(scene, width, height);
            Assert.AreEqual("true", scene.Script(DrawingBelow("[data-champ-decrire]")), $"à {width} × {height}, aucun équipement n'est sous la phrase");
            Assert.AreEqual("true", scene.Script(DrawingClearOfThePane), $"à {width} × {height}, aucun n'est sous le tiroir");
        }
        scene.Picture("schemas-decrire-fenetre-reduite");
    }

    [EngineTest]
    public void A_plan_held_by_hand_does_not_jump_when_the_window_changes()
    {
        using var scene = new IslandScene(LongueSalle());
        OpenLongueSalle(scene, 2400);
        static string Pointer(string kind, int x) => "document.querySelector('svg.canevas').dispatchEvent(new PointerEvent('" + kind + "', { bubbles: true, cancelable: true, button: " + (kind == "pointermove" ? "-1" : "1") + ", clientX: " + x.ToString(System.Globalization.CultureInfo.InvariantCulture) + ", clientY: 400, pointerId: 1 }))";
        const string left = "Math.min(...[...document.querySelectorAll('svg.canevas g.equipement')].map((g) => g.getBoundingClientRect().left))";
        scene.Script("document.querySelector('svg.canevas').setPointerCapture = () => {}");
        scene.Script(Pointer("pointerdown", 900));
        scene.Script(Pointer("pointermove", 890));
        ResizePage(scene, 1000);
        Assert.AreEqual("true", scene.Script(DrawingInside));
        scene.Script("window.__gauche = " + left);

        // Dix pixels de plus à la main : le dessin glisse de dix pixels, depuis là où la fenêtre l'a mis.
        scene.Script(Pointer("pointermove", 880));
        LetTwoFramesPass(scene);
        Assert.AreEqual("-10", scene.Script("Math.round(" + left + " - window.__gauche)"));
        scene.Script(Pointer("pointerup", 880));
    }

    [EngineTest]
    public void Framing_the_whole_drawing_wins_over_the_slide_that_was_bringing_the_choice_back()
    {
        using var scene = new IslandScene(LongueSalle());
        // Sans animation, il n'y aurait aucun glissement à interrompre.
        scene.SetReducedMotion(false);
        OpenLongueSalle(scene, 1300);
        // « Tout voir » dès la première image du glissement, qui en dure 200 ms : il ne ramène pas ensuite le plan là où il
        // allait. Le tout dans la page : d'un message à l'autre, il serait déjà fini.
        scene.Script("(() => { const s = document.querySelector('svg.canevas'), depart = s.getAttribute('viewBox'); window.__cadre = null; const e = document.querySelector('svg.canevas g.equipement[data-id=e]'); e.focus(); e.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', code: 'Enter', bubbles: true, cancelable: true })); (function image() { if (s.getAttribute('viewBox') === depart) { requestAnimationFrame(image); return; } s.focus(); s.dispatchEvent(new KeyboardEvent('keydown', { key: '0', bubbles: true, cancelable: true })); requestAnimationFrame(() => { window.__cadre = s.getAttribute('viewBox'); }); })(); })()");
        scene.WaitFor("window.__cadre !== null");
        LetThePlanRest(scene);
        Assert.AreEqual("true", scene.Script("document.querySelector('svg.canevas').getAttribute('viewBox') === window.__cadre"), "le cadrage demandé est resté");
        Assert.AreEqual("true", scene.Script(DrawingInside));
        Assert.AreEqual("true", scene.Script(DrawingClearOfThePane));
    }

    /// <summary>
    /// Montre une page par la bande d'onglets, puis referme la fenêtre des pages. Le plan a pris sa nouvelle taille quand
    /// elle revient : la fenêtre des pages et le volet s'en sont allés, et l'observateur l'a dit.
    /// </summary>
    private static void ShowPage(IslandScene scene, int rank, string name)
    {
        OpenPages(scene);
        scene.Script($"document.querySelectorAll('.pages .onglet')[{rank}].click()");
        scene.WaitFor($"document.querySelector('[data-outil=pages] .nom-page').textContent === '{name}'");
        scene.Script("document.querySelector('[data-outil=pages]').click()");
        scene.WaitFor("document.querySelector('.fenetre-pages') === null");
        Settle(scene);
        LetTwoFramesPass(scene);
    }

    /// <summary>La salle des serveurs sur une page, un poste seul sur la suivante : la salle, cadrée à 2400 px, ne tient plus à 1000.</summary>
    private static string SalleEtReserve()
    {
        var schema = JsonNode.Parse(SalleAPannes())!.AsObject();
        schema["format"] = 3;
        schema["pages"] = new JsonArray(new JsonObject { ["id"] = "p_salle", ["nom"] = "Salle" }, new JsonObject { ["id"] = "p_reserve", ["nom"] = "Réserve" });
        var devices = schema["equipements"]!.AsArray();
        foreach (var device in devices)
        {
            device!["page"] = "p_salle";
        }
        devices.Add(new JsonObject { ["id"] = "pc", ["page"] = "p_reserve", ["type"] = "pc", ["nom"] = "PC 1", ["position"] = new JsonObject { ["x"] = 0, ["y"] = 0 }, ["interfaces"] = new JsonArray() });
        return schema.ToJsonString();
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_page_seen_again_shows_its_whole_drawing_when_the_window_shrank_on_another_page(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleEtReserve(), theme: theme);
        ResizePage(scene, 2400);
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        PressOnPlan(scene, "0");
        Assert.AreEqual("true", scene.Script(DrawingInside));
        var zoom = ZoomOf(scene);

        // La fenêtre se réduit pendant qu'on regarde la réserve ; revenu à la salle, son dessin est entier, comme si on ne
        // l'avait pas quittée. Avant, au milieu et au zoom gardés, ses bords sortaient de la vue.
        ShowPage(scene, 1, "Réserve");
        ResizePage(scene, 1000);
        ShowPage(scene, 0, "Salle");
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        Assert.AreEqual("true", scene.Script(DrawingInside), "revenu sur la salle, tout son dessin est dans le plan");
        Assert.AreEqual("true", scene.Script(DrawingCentred), "revenu sur la salle, son dessin est au milieu du plan");
        Assert.IsLessThan(zoom, ZoomOf(scene));
        scene.Picture($"schemas-page-revue-apres-reduction-{ThemeName(theme)}");
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_page_seen_again_keeps_its_middle_and_zoom_when_it_still_fits_the_window_shrunk_on_another_page(ThemeKind theme)
    {
        using var scene = new IslandScene(Lycee, theme: theme);
        ResizePage(scene, 2400);
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.equipement').length === 5");
        PressOnPlan(scene, "0");
        Assert.AreEqual("true", scene.Script(DrawingCentred));
        var zoom = ZoomOf(scene);

        // La fenêtre se réduit pendant qu'on regarde l'étage 2 ; revenu à l'étage 1, son petit dessin est au milieu du plan,
        // au même zoom : il y tient encore. Avant, son cadrage gardé à 2400 px le laissait filer à droite.
        ShowPage(scene, 1, "Étage 2");
        ResizePage(scene, 1000);
        Settle(scene);
        ShowPage(scene, 0, "Étage 1");
        Assert.AreEqual("true", scene.Script(DrawingCentred), "revenu sur l'étage 1, son dessin est au milieu du plan");
        Assert.AreEqual(zoom, ZoomOf(scene));
        scene.Picture($"schemas-page-revue-qui-tient-{ThemeName(theme)}");
    }

    /// <summary>La place d'un équipement à l'écran, au pixel près : « gauche haut ».</summary>
    private static string ScreenPlaceOf(IslandScene scene, string id) =>
        TextOf(scene, "(() => { const r = document.querySelector('svg.canevas g.equipement[data-id=\"" + id + "\"]').getBoundingClientRect(); return Math.round(r.left) + ' ' + Math.round(r.top); })()");

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_page_seen_again_stays_put_when_only_the_pane_widened_on_another_page(ThemeKind theme)
    {
        using var scene = new IslandScene(Lycee, theme: theme);
        ResizePage(scene, 2400);
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.equipement').length === 5");
        // L'étage 1 est cadré avant que sa place soit relevée. Dans la fenêtre de l'essai, que le moteur ne dessine pas
        // toujours tout de suite, la première mesure du plan arrivait parfois après : la place relevée était alors celle
        // d'un plan jamais cadré, à la taille supposée.
        PressOnPlan(scene, "0");
        var before = ScreenPlaceOf(scene, "d_coeur");

        // Sur l'étage 2, l'onglet Ports d'un switch élargit le volet ; la fenêtre ne change pas de taille. Revenu à l'étage
        // 1, son dessin est là où on l'avait laissé : seul un changement de taille de la fenêtre le recentre.
        ShowPage(scene, 1, "Étage 2");
        SelectDevice(scene, "d_sw2", "SW-Étage2");
        scene.Script("document.querySelector('.proprietes [data-onglet=ports][role=tab]').click()");
        scene.WaitFor("document.querySelector('.volet.large .ports .facade') !== null");
        Settle(scene);
        ShowPage(scene, 0, "Étage 1");
        Assert.AreEqual(before, ScreenPlaceOf(scene, "d_coeur"), "revenu sur l'étage 1, son dessin n'a pas bougé");
        scene.Picture($"schemas-page-volet-large-{ThemeName(theme)}");
    }

    /// <summary>
    /// L'observateur des tailles du plan se tait, comme dans une fenêtre que le moteur ne dessine pas encore : le plan ne
    /// reçoit jamais sa première mesure. Les autres observateurs (la bulle, le plateau) parlent comme d'habitude.
    /// </summary>
    private const string PlanNeverMeasured =
        "(() => { const Vrai = window.ResizeObserver; window.ResizeObserver = class extends Vrai { observe(cible, options) { if (!(cible instanceof Element && cible.matches('svg.canevas'))) super.observe(cible, options); } }; return true; })()";

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_page_left_before_the_plan_was_framed_is_framed_whole_when_seen_again(ThemeKind theme)
    {
        using var scene = new IslandScene(Lycee, theme: theme);
        ResizePage(scene, 2400);
        scene.Script(PlanNeverMeasured);
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.equipement').length === 5");

        // L'étage 1 est quitté avant d'avoir été cadré : il ne garde pas le cadrage par défaut, fait pour une taille
        // supposée. Revu, il est cadré entier, comme une page jamais vue. Avant, il revenait sur ce cadrage, loin du milieu.
        ShowPage(scene, 1, "Étage 2");
        ShowPage(scene, 0, "Étage 1");
        Assert.AreEqual("true", scene.Script(DrawingInside), "revenu sur l'étage 1, tout son dessin est dans le plan");
        Assert.AreEqual("true", scene.Script(DrawingCentred), "revenu sur l'étage 1, son dessin est au milieu du plan");
    }

    /// <summary>Un grand réseau inventé : un opérateur, trois box, deux pare-feu, une passerelle SD-WAN vers l'agence, deux cœurs, quatre ESXi, des VM.</summary>
    private const string AnswerReseau =
        """{"equipements":[{"type":"internet","nom":"INTERNET"},{"type":"reseau-operateur","nom":"OPERATEUR"},{"type":"reseau-distant","nom":"AGENCE"},{"type":"cpe","nom":"BOX-1"},{"type":"cpe","nom":"BOX-2"},{"type":"cpe","nom":"BOX-3"},{"type":"pare-feu","nom":"FW-1"},{"type":"pare-feu","nom":"FW-2"},{"type":"switch-coeur","nom":"CŒUR-1"},{"type":"switch-coeur","nom":"CŒUR-2"},{"type":"cato-socket","nom":"SDWAN-1"},{"type":"esxi","nom":"HYPER-1"},{"type":"esxi","nom":"HYPER-2"},{"type":"esxi","nom":"HYPER-3"},{"type":"esxi","nom":"HYPER-4"},{"type":"baie-stockage","nom":"BAIE-1"},{"type":"machine-virtuelle","nom":"WEB"},{"type":"machine-virtuelle","nom":"BASE"},{"type":"machine-virtuelle","nom":"WIKI"},{"type":"machine-virtuelle","nom":"FORUM"},{"type":"machine-virtuelle","nom":"AGENDA"},{"type":"machine-virtuelle","nom":"CATALOGUE"},{"type":"machine-virtuelle","nom":"PHOTOS"},{"type":"machine-virtuelle","nom":"ESSAIS"}],"liens":[{"de":"INTERNET","vers":"OPERATEUR"},{"de":"OPERATEUR","vers":"BOX-1"},{"de":"OPERATEUR","vers":"BOX-2"},{"de":"OPERATEUR","vers":"BOX-3"},{"de":"BOX-1","vers":"FW-1"},{"de":"BOX-1","vers":"FW-2"},{"de":"BOX-2","vers":"FW-1"},{"de":"BOX-2","vers":"FW-2"},{"de":"BOX-3","vers":"FW-1"},{"de":"BOX-3","vers":"FW-2"},{"de":"FW-1","vers":"CŒUR-1"},{"de":"FW-1","vers":"CŒUR-2"},{"de":"FW-2","vers":"CŒUR-1"},{"de":"FW-2","vers":"CŒUR-2"},{"de":"SDWAN-1","vers":"AGENCE"},{"de":"SDWAN-1","vers":"CŒUR-1"},{"de":"SDWAN-1","vers":"CŒUR-2"},{"de":"HYPER-1","vers":"CŒUR-1"},{"de":"HYPER-1","vers":"CŒUR-2"},{"de":"HYPER-2","vers":"CŒUR-1"},{"de":"HYPER-2","vers":"CŒUR-2"},{"de":"HYPER-3","vers":"CŒUR-1"},{"de":"HYPER-3","vers":"CŒUR-2"},{"de":"HYPER-4","vers":"CŒUR-2"}],"relations":[{"genre":"haute-disponibilite","de":"FW-1","vers":"FW-2"},{"genre":"stockage","de":"HYPER-1","vers":"BAIE-1"},{"genre":"stockage","de":"HYPER-2","vers":"BAIE-1"},{"genre":"stockage","de":"HYPER-3","vers":"BAIE-1"}],"zones":[],"vlans":[],"non_repris":[{"texte":"huit machines virtuelles","raison":"la phrase ne dit pas sur quel ESXi tourne chaque VM : aucune relation d'hébergement n'est posée."}]}""";

    private static readonly string[] RolesTopDown = ["OPERATEUR", "BOX-1", "FW-1", "CŒUR-1", "HYPER-1"];

    [EngineTest]
    [DataRow(ThemeKind.Light, 1300)]
    [DataRow(ThemeKind.Dark, 1300)]
    [DataRow(ThemeKind.Slate, 1300)]
    [DataRow(ThemeKind.Slate, 470)]
    public void A_large_network_described_on_an_empty_page_is_laid_out_by_role_with_angled_cables(ThemeKind theme, int width)
    {
        var store = new MemoryMachinePreferences { Stored = new MachinePreferences { AssistantEnabled = true, AssistantVaults = NamedValues.None.With(ReviewRoot, AssistantAccess.Allowed) } };
        var engine = new FakeAssistantEngine();
        using var assistant = new SchemaAssistantViewModel(new MachineSettings(store), engine, () => ReviewRoot);
        using var scene = new IslandScene(PlanVide(), theme: theme, assistant: assistant);
        if (width < 600)
        {
            scene.Page.Height = 540;
            Narrow(scene);
        }
        var id = OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelector('.invite [data-geste=decrire]') !== null");
        scene.Script("document.querySelector('.invite [data-geste=decrire]').click()");
        scene.WaitFor("document.querySelector('[data-champ-decrire] textarea') !== null");
        WriteSentence(scene, "La médiathèque est reliée à Internet par un opérateur, trois box, deux pare-feu en HA, deux cœurs, une passerelle SD-WAN vers l'agence, quatre ESXi et une baie.");
        UiThread.Until(() => assistant.IsConfirming);
        assistant.AnswerConfirm(true);
        UiThread.Until(() => engine.Asked.Count == 1);
        engine.Answers(AssistantAnswer.Of(AnswerReseau));
        scene.WaitFor("document.querySelector('[data-decrire=fait]') !== null && " + Previewed + " === 24");
        Assert.AreEqual("24 équipements, 24 câbles, 4 relations", TextOf(scene, "document.querySelector('[data-decrire] [data-resume]').textContent.trim()"));

        // Par rôle, de haut en bas : l'opérateur, les box sur leur ligne, les pare-feu, les cœurs, les ESXi.
        static string TopOf(string name) => "[...document.querySelectorAll('svg.canevas g.equipement')].find((g) => g.textContent.includes('" + name + "')).getBoundingClientRect().top";
        Assert.AreEqual("true", scene.Script("[" + string.Join(", ", RolesTopDown.Select(TopOf)) + "].every((y, k, t) => k === 0 || t[k - 1] < y)"));
        Settle(scene);
        // Juste après un aperçu de 24 équipements, la capture du moteur attendait parfois jusqu'à l'échec : la page dessine
        // encore une seconde et demie, image par image, avant d'être capturée.
        scene.Script("(() => { const fin = performance.now() + 4000; (function image() { if (performance.now() < fin) requestAnimationFrame(image); })(); })()");
        var debut = DateTime.UtcNow;
        UiThread.Until(() => DateTime.UtcNow - debut > TimeSpan.FromSeconds(1.5));
        scene.Picture($"schemas-decrire-reseau-{ThemeName(theme)}-{width}");

        // Appliquer : le schéma vide prend les réglages de « Réorganiser » pour un plan dense, comme sur la maquette.
        scene.Script("document.querySelector('[data-decrire] [data-geste=appliquer-decrire]').click()");
        scene.WaitFor("document.querySelector('[data-champ-decrire]') === null && " + Previewed + " === 0");
        UiThread.Until(() => scene.Schemas.Read(id).Value.Text.Contains("HYPER-3", StringComparison.Ordinal));
        var saved = JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!;
        Assert.AreEqual((true, true, "epure"), (saved["cablesCoudes"]!.GetValue<bool>(), saved["cablesEnPeigne"]!.GetValue<bool>(), saved["affichage"]!["densite"]!.GetValue<string>()));
    }
}
