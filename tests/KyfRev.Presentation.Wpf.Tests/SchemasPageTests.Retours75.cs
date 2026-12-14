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
        Assert.AreEqual("true", scene.Script(DrawingCentred));
        Assert.AreEqual(zoom, scene.Script("document.querySelector('.niveau').textContent"));
        scene.Picture($"schemas-fenetre-reduite-{ThemeName(theme)}");

        // Présenter en grand, puis quitter : la fenêtre reprend sa taille après coup, le plan se cadre entier à cette taille.
        ResizePage(scene, 2400);
        scene.Script("document.querySelector('header [data-outil=presenter]').click()");
        scene.WaitFor(Presenting);
        Settle(scene);
        PressInEditor(scene, "Escape");
        scene.WaitFor("!(" + Presenting + ")");
        ResizePage(scene, 1100);
        Settle(scene);
        Assert.AreEqual("true", scene.Script(DrawingInside), "après la présentation, tout le dessin est dans le plan");
        scene.Picture($"schemas-apres-presentation-{ThemeName(theme)}");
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
