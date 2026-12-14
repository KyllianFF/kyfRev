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

    private static void ResizePage(IslandScene scene, double width)
    {
        var before = scene.Script("document.documentElement.clientWidth");
        scene.Page.Width = width;
        TestShell.Flush();
        UiThread.Until(() => scene.Script("document.documentElement.clientWidth") != before, TimeSpan.FromSeconds(20));
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void The_plan_keeps_its_middle_when_the_window_shrinks_and_fits_again_after_presenting(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: theme);
        ResizePage(scene, 2400);
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        scene.Script("document.querySelector('svg.canevas').focus()");
        scene.Script("document.querySelector('svg.canevas').dispatchEvent(new KeyboardEvent('keydown', { key: '0', bubbles: true, cancelable: true }))");
        Settle(scene);
        Assert.AreEqual("true", scene.Script(DrawingCentred));
        var zoom = scene.Script("document.querySelector('.niveau').textContent");

        // La fenêtre se réduit : ce qui était au milieu y reste, sans changer de zoom. Avant, le dessin filait à droite.
        ResizePage(scene, 1000);
        Settle(scene);
        Assert.AreEqual("true", scene.Script(DrawingCentred), "réduite, le dessin est au milieu du plan");
        Assert.AreEqual(zoom, scene.Script("document.querySelector('.niveau').textContent"), "réduite, la fenêtre garde le zoom");
        scene.Picture($"schemas-fenetre-reduite-{ThemeName(theme)}");

        // Présenter en grand, puis quitter : la fenêtre reprend sa taille après coup, le plan se cadre entier à cette taille.
        ResizePage(scene, 2400);
        scene.Script("document.querySelector('header [data-outil=presenter]').click()");
        scene.WaitFor(Presenting);
        Settle(scene);
        var presented = scene.Script("document.querySelector('.niveau').textContent");
        PressInEditor(scene, "Escape");
        scene.WaitFor("!(" + Presenting + ")");
        ResizePage(scene, 760);
        Settle(scene);
        Assert.AreEqual("true", scene.Script(DrawingInside), "après la présentation, tout le dessin est dans le plan");
        Assert.AreNotEqual(presented, scene.Script("document.querySelector('.niveau').textContent"), "après la présentation, le plan s'est recadré");
        scene.Picture($"schemas-apres-presentation-{ThemeName(theme)}");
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

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_page_seen_again_keeps_its_middle_when_the_window_shrank_on_another_page(ThemeKind theme)
    {
        using var scene = new IslandScene(Lycee, theme: theme);
        ResizePage(scene, 2400);
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.equipement').length === 5");
        scene.Script("document.querySelector('svg.canevas').focus()");
        scene.Script("document.querySelector('svg.canevas').dispatchEvent(new KeyboardEvent('keydown', { key: '0', bubbles: true, cancelable: true }))");
        Settle(scene);
        Assert.AreEqual("true", scene.Script(DrawingCentred));
        var zoom = scene.Script("document.querySelector('.niveau').textContent");

        // La fenêtre se réduit pendant qu'on regarde l'étage 2 ; revenu à l'étage 1, son dessin est au milieu du plan, au
        // même zoom. Avant, son cadrage gardé à 2400 px le laissait filer à droite.
        ShowPage(scene, 1, "Étage 2");
        ResizePage(scene, 1000);
        Settle(scene);
        ShowPage(scene, 0, "Étage 1");
        Assert.AreEqual("true", scene.Script(DrawingCentred), "revenu sur l'étage 1, son dessin est au milieu du plan");
        Assert.AreEqual(zoom, scene.Script("document.querySelector('.niveau').textContent"));
        scene.Picture($"schemas-page-revue-apres-reduction-{ThemeName(theme)}");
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
        scene.Script("document.querySelector('svg.canevas').focus()");
        scene.Script("document.querySelector('svg.canevas').dispatchEvent(new KeyboardEvent('keydown', { key: '0', bubbles: true, cancelable: true }))");
        Settle(scene);
        LetTwoFramesPass(scene);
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
