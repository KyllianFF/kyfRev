using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

// Découper en pages (rangée 52F) : une proposition de pages par rôle, dans le volet ; la page d'origine reste, en vue
// d'ensemble, et un équipement charnière est dessiné sur les deux pages qu'il relie.
public sealed partial class SchemasPageTests
{
    private const string CutPanel = "[data-decoupage]";

    private static string PageTabs(IslandScene scene) =>
        TextOf(scene, "[...document.querySelectorAll('.pages .onglet')].map((o) => o.querySelector('.nom').textContent.trim() + (o.getAttribute('aria-selected') === 'true' ? '*' : '')).join('|')");

    private static string DevicesShown(IslandScene scene) =>
        TextOf(scene, "[...document.querySelectorAll('svg.canevas g.equipement')].map((g) => g.dataset.id).sort().join('|')");

    private static string CutRows(IslandScene scene) =>
        TextOf(scene, "[...document.querySelectorAll('" + CutPanel + " .pages li')].map((li) => li.dataset.page + ':' + li.querySelectorAll('.vignette i').length + ':' + li.querySelector('.nom').value + ':' + li.querySelector('small').textContent).join('|')");

    private static void OpenCutPanel(IslandScene scene)
    {
        scene.Script("document.querySelector('[data-outil=reorganiser]').click()");
        scene.WaitFor("document.querySelector('.menu-reorganiser [data-geste=decouper-en-pages]') !== null");
        scene.Script("document.querySelector('.menu-reorganiser [data-geste=decouper-en-pages]').click()");
        scene.WaitFor("document.querySelector('" + CutPanel + "') !== null && document.querySelector('.menu-reorganiser') === null");
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_busy_page_is_cut_into_pages_by_role_on_proposal(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        var id = OpenInAdvancedMode(scene);
        OpenPages(scene);
        var before = scene.Schemas.Read(id).Value.Text;

        // « Réorganiser » › « Découper en pages… » : la proposition, dans le volet. Rien n'est écrit.
        OpenCutPanel(scene);
        Assert.AreEqual(
            "La page « Page 1 » a 15 équipements et 19 câbles. Proposition, d'après les rôles :",
            TextOf(scene, "document.querySelector('" + CutPanel + " [data-proposition]').textContent.replace(/\\s+/g, ' ').trim()"));
        Assert.AreEqual(
            "ensemble:15:Vue d'ensemble:La page d'aujourd'hui, laissée telle quelle."
            + "|coeur:8:Cœur et accès:Internet, RTR-01, SwitchTST02 et 5 autres."
            + "|serveurs:4:Serveurs et stockage:Serveur Maquette 1, Serveur Maquette 2, ESXi 1, NAS 1."
            + "|virtualisation:4:Virtualisation:ESXi 1 et ses 3 machines hébergées.",
            CutRows(scene));
        Assert.AreEqual("Créer 3 pages", TextOf(scene, "document.querySelector('" + CutPanel + " [data-geste=creer-pages]').textContent.trim()"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-decouper-proposition-{suffix}");

        // Une page décochée ne se crée pas ; recochée et renommée, elle se crée sous son nom.
        scene.Script("document.querySelector('" + CutPanel + " li[data-page=serveurs] input[type=checkbox]').click()");
        scene.WaitFor("document.querySelector('" + CutPanel + " [data-geste=creer-pages]').textContent.trim() === 'Créer 2 pages'");
        Assert.AreEqual("true", scene.Script("document.querySelector('" + CutPanel + " li[data-page=serveurs] .nom').disabled"));
        scene.Script("document.querySelector('" + CutPanel + " li[data-page=serveurs] input[type=checkbox]').click()");
        scene.WaitFor("document.querySelector('" + CutPanel + " [data-geste=creer-pages]').textContent.trim() === 'Créer 3 pages'");
        Fill(scene, CutPanel + " li[data-page=virtualisation] .nom", "Machines");
        Assert.AreEqual(before, scene.Schemas.Read(id).Value.Text, "la proposition n'écrit rien");

        // « Créer » : la page d'aujourd'hui reste, renommée ; les trois autres la suivent, et le fichier passe au format 4.
        scene.Script("document.querySelector('" + CutPanel + " [data-geste=creer-pages]').click()");
        scene.WaitFor("document.querySelector('" + CutPanel + "') === null");
        Assert.AreEqual("Vue d'ensemble*|Cœur et accès|Serveurs et stockage|Machines", PageTabs(scene));
        Assert.AreEqual("3 pages créées d'après les rôles : Ctrl+Z les retire.", TextOf(scene, Announce));
        Assert.AreEqual(15, Count(scene, "svg.canevas g.equipement"), "la vue d'ensemble garde tout");
        Assert.AreEqual(0, Count(scene, "svg.canevas g.renvoi"));
        UiThread.Until(() => scene.Schemas.Read(id).Value.Text != before, TimeSpan.FromSeconds(20));
        var cut = JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!.AsObject();
        Assert.AreEqual(4, cut["format"]!.GetValue<int>());
        Assert.HasCount(15, cut["equipements"]!.AsArray());
        var hinge = cut["equipements"]!.AsArray().Single(device => device!["id"]!.GetValue<string>() == "esxi")!;
        Assert.HasCount(2, hinge["ailleurs"]!.AsArray(), "ESXi 1 est aussi sur « Serveurs et stockage » et sur « Machines »");
        Assert.AreEqual(860, hinge["position"]!["x"]!.GetValue<double>(), "sa place de la vue d'ensemble n'a pas bougé");

        // La page « Machines » : ESXi 1 et ses trois machines, rangés ; ses deux câbles vers le réseau partagent un renvoi.
        scene.Script("document.querySelectorAll('.pages .onglet')[3].click()");
        scene.WaitFor("document.querySelector('.pages .onglet[aria-selected=true] .nom').textContent === 'Machines'");
        scene.WaitFor("document.querySelectorAll('svg.canevas g.equipement').length === 4");
        Assert.AreEqual("esxi|vm1|vm2|vm3", DevicesShown(scene));
        Assert.AreEqual(1, Count(scene, "svg.canevas g.renvoi"));
        Assert.AreEqual("→ Cœur et accès · 2 câbles", TextOf(scene, "document.querySelector('svg.canevas g.renvoi text').textContent.trim()"));
        Assert.AreEqual(
            "Aller à la page « Cœur et accès », sur SW 2 · 1/3, SwitchTST01 · 1/9 ; glisser pour déplacer la pastille",
            TextOf(scene, "document.querySelector('svg.canevas g.renvoi title').textContent.trim()"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-decouper-page-{suffix}");

        // Le même équipement, modifié partout : renommé ici, il l'est sur la vue d'ensemble.
        SelectDevice(scene, "esxi", "ESXi 1");
        Fill(scene, ".proprietes input.champ", "Hôte 1");
        scene.Script("document.querySelectorAll('.pages .onglet')[0].click()");
        scene.WaitFor("document.querySelector('.pages .onglet[aria-selected=true] .nom').textContent === \"Vue d'ensemble\"");
        scene.WaitFor("[...document.querySelectorAll('svg.canevas g.equipement[data-id=esxi] text.nom')].some((t) => t.textContent.trim() === 'Hôte 1')");
        Assert.AreEqual(15, Count(scene, "svg.canevas g.equipement"));

        // Ctrl+Z, deux fois : le nom, puis les pages créées d'un seul geste.
        scene.Script("document.querySelector('button[aria-label=Annuler]').click()");
        scene.WaitFor("[...document.querySelectorAll('svg.canevas g.equipement[data-id=esxi] text.nom')].some((t) => t.textContent.trim() === 'ESXi 1')");
        scene.Script("document.querySelector('button[aria-label=Annuler]').click()");
        scene.WaitFor("document.querySelectorAll('.pages .onglet').length <= 1");
        UiThread.Until(() => !scene.Schemas.Read(id).Value.Text.Contains("\"ailleurs\"", StringComparison.Ordinal), TimeSpan.FromSeconds(20));
        var undone = scene.Schemas.Read(id).Value.Text;
        var back = JsonNode.Parse(undone)!.AsObject();
        Assert.AreEqual(2, back["format"]!.GetValue<int>(), "revenu à une page, le schéma retrouve son format");
        Assert.IsFalse(undone.Contains("pageDuTrace", StringComparison.Ordinal) || undone.Contains("Vue d'ensemble", StringComparison.Ordinal), "il ne reste rien du découpage");

        // En fenêtre étroite, le volet est le tiroir, en pleine largeur.
        OpenCutPanel(scene);
        Narrow(scene);
        scene.WaitFor("document.querySelector('" + CutPanel + "') !== null");
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "pas de défilement horizontal");
        Assert.AreEqual("true", scene.Script("(() => { const r = document.querySelector('" + CutPanel + "').getBoundingClientRect(); return r.left >= 0 && r.right <= document.documentElement.clientWidth + 1 && r.width >= document.documentElement.clientWidth - 2; })()"));
        Assert.AreEqual("true", scene.Script("(() => { const b = document.querySelector('" + CutPanel + " [data-geste=creer-pages]').getBoundingClientRect(); return b.bottom <= document.documentElement.clientHeight && b.height >= 28; })()"), "« Créer » reste à portée");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-decouper-etroit-{suffix}");
        scene.Script("document.querySelector('" + CutPanel + " [data-geste=annuler-decoupage]').click()");
        scene.WaitFor("document.querySelector('" + CutPanel + "') === null");
        Assert.AreEqual(undone, scene.Schemas.Read(id).Value.Text, "« Annuler » n'écrit rien");
    }

    /// <summary>La salle à pannes, avec six postes de plus sur SW 3 : vingt et un équipements sur la page.</summary>
    private static string SalleChargee()
    {
        var schema = JsonNode.Parse(SalleAPannes())!.AsObject();
        for (var k = 1; k <= 6; k++)
        {
            schema["equipements"]!.AsArray().Add(new JsonObject
            {
                ["id"] = $"pc{k}",
                ["type"] = "pc",
                ["nom"] = $"PC {k}",
                ["position"] = new JsonObject { ["x"] = 100 + (k * 110), ["y"] = 820 },
                ["interfaces"] = new JsonArray(new JsonObject { ["id"] = $"pc{k}_1", ["nom"] = "eth0", ["numero"] = 1, ["genre"] = "cuivre", ["nature"] = "physique" }),
            });
            schema["liens"]!.AsArray().Add(new JsonObject
            {
                ["id"] = $"l_pc{k}",
                ["a"] = new JsonObject { ["equipement"] = $"pc{k}", ["interface"] = $"pc{k}_1" },
                ["b"] = new JsonObject { ["equipement"] = "sw4", ["interface"] = $"sw4_{5 + k}" },
                ["support"] = "cuivre",
                ["points"] = new JsonArray(),
            });
        }
        return schema.ToJsonString();
    }

    [EngineTest]
    public void The_review_proposes_to_cut_a_page_of_twenty_devices()
    {
        using var scene = new IslandScene(SalleChargee());
        var id = OpenInAdvancedMode(scene);
        OpenPages(scene);
        var before = scene.Schemas.Read(id).Value.Text;
        const string card = "[...document.querySelectorAll('[data-revue] li')].find((li) => li.textContent.includes('porte 21 équipements'))";

        // La revue le dit, dans « Lisibilité » ; rien ne se découpe tout seul.
        scene.Script("document.querySelector('[data-outil=revue]').click()");
        scene.WaitFor(card + " !== undefined");
        StringAssert.Contains(TextOf(scene, card + ".textContent"), "Elle peut se découper en 4 pages par rôle : celle-ci reste, en vue d'ensemble.", StringComparison.Ordinal);
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture("schemas-decouper-revue-clair");

        // Son bouton ouvre la proposition ; « Fermer » ramène à la revue, sans rien écrire.
        scene.Script(card + ".querySelector('[data-geste=decouper-point]').click()");
        scene.WaitFor("document.querySelector('" + CutPanel + "') !== null && document.querySelector('[data-revue]') === null");
        Assert.AreEqual("ensemble|coeur|serveurs|virtualisation|postes", TextOf(scene, "[...document.querySelectorAll('" + CutPanel + " .pages li')].map((li) => li.dataset.page).join('|')"));
        scene.Script("document.querySelector('" + CutPanel + " [data-geste=fermer-decoupage]').click()");
        scene.WaitFor("document.querySelector('" + CutPanel + "') === null && document.querySelector('[data-revue]') !== null");
        Assert.AreEqual(before, scene.Schemas.Read(id).Value.Text);

        // Découpée, la page n'a plus sa carte : la vue d'ensemble n'est pas à redécouper.
        scene.Script(card + ".querySelector('[data-geste=decouper-point]').click()");
        scene.WaitFor("document.querySelector('" + CutPanel + " [data-geste=creer-pages]') !== null");
        scene.Script("document.querySelector('" + CutPanel + " [data-geste=creer-pages]').click()");
        scene.WaitFor("document.querySelectorAll('.pages .onglet').length === 5");
        scene.WaitFor("document.querySelector('[data-revue]') !== null && " + card + " === undefined");
        UiThread.Until(() => scene.Schemas.Read(id).Value.Text.Contains("\"ailleurs\"", StringComparison.Ordinal), TimeSpan.FromSeconds(20));
    }
}
