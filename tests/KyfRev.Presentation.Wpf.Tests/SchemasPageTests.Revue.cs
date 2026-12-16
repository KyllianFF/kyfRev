using System.Text.Json.Nodes;
using KyfRev.Application.Model;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// La revue d'un schéma (rangées 47C et 49), dans le vrai éditeur : le volet et ses numéros sur le plan, ce que l'éditeur
/// calcule seul, le jugement de l'assistant après la fenêtre du premier envoi, « Montrer », « Ignorer », « Corriger » qui
/// propose la valeur de chaque côté, les croisements défaits sur le plan, « Sécuriser ce schéma » en trois niveaux, et le
/// tiroir d'une fenêtre étroite. Sur un faux moteur : rien ne part de ces essais.
/// </summary>
public sealed partial class SchemasPageTests
{
    private const string ReviewRoot = @"C:\Coffre";

    /// <summary>
    /// Un routeur, deux switches à la même adresse, deux postes dont les câbles se croisent et qui ont la même adresse MAC ;
    /// le câble du routeur au premier switch n'a pas le même débit à ses deux bouts.
    /// </summary>
    private static string SiegeARevoir()
    {
        static JsonObject Port(string id, int numero)
        {
            var port = new JsonObject { ["id"] = id, ["nom"] = $"G0/{numero}", ["numero"] = numero, ["genre"] = "cuivre", ["nature"] = "physique" };
            if (id is "d_r1_0" or "d_sw1_0")
            {
                port["vitesse"] = id == "d_r1_0" ? 100 : 1000;
            }
            if (id is "d_pc1_1" or "d_pc2_1")
            {
                port["macs"] = new JsonArray("00:11:22:33:44:55");
            }
            return port;
        }
        static JsonObject Device(string id, string type, string nom, double x, double y, string? adresse = null)
        {
            var device = new JsonObject
            {
                ["id"] = id,
                ["type"] = type,
                ["nom"] = nom,
                ["position"] = new JsonObject { ["x"] = x, ["y"] = y },
                ["interfaces"] = new JsonArray(Port(id + "_0", 0), Port(id + "_1", 1)),
            };
            if (adresse is not null)
            {
                device["gestion"] = new JsonObject { ["adresse"] = adresse };
            }
            return device;
        }
        static JsonObject Link(string id, string a, int ia, string b, int ib) => new()
        {
            ["id"] = id,
            ["a"] = new JsonObject { ["equipement"] = a, ["interface"] = $"{a}_{ia}" },
            ["b"] = new JsonObject { ["equipement"] = b, ["interface"] = $"{b}_{ib}" },
            ["support"] = "cuivre",
            ["points"] = new JsonArray(),
        };
        return new JsonObject
        {
            ["format"] = 2,
            ["titre"] = "Siège",
            ["vue"] = "physique",
            ["equipements"] = new JsonArray(
                Device("d_r1", "routeur", "R1", 400, 0, "192.168.1.1/24"),
                Device("d_sw1", "switch", "SW1", 200, 200, "192.168.1.2/24"),
                Device("d_sw2", "switch", "SW2", 600, 200, "192.168.1.2/24"),
                Device("d_pc1", "poste", "PC1", 600, 400),
                Device("d_pc2", "poste", "PC2", 200, 400)),
            ["liens"] = new JsonArray(Link("l_1", "d_r1", 0, "d_sw1", 0), Link("l_2", "d_r1", 1, "d_sw2", 0), Link("l_3", "d_sw1", 1, "d_pc1", 0), Link("l_4", "d_sw2", 1, "d_pc2", 0)),
        }.ToJsonString();
    }

    private static readonly string[] AccessSwitches = ["sw1", "sw2", "sw3", "sw4"];

    private static readonly string[] ServerRow = ["sp1", "sp2", "esxi"];

    private const string ReviewChips = "[...document.querySelectorAll('[data-revue] .puce')].map((p) => p.textContent.trim()).join('|')";

    private static void ClickIn(IslandScene scene, string within, string label) =>
        scene.Script("[...document.querySelectorAll('" + within + " button')].find((b) => b.textContent.trim() === " + System.Text.Json.JsonSerializer.Serialize(label) + ").click()");

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void The_review_lists_numbered_points_asks_the_assistant_and_changes_nothing_alone(ThemeKind theme)
    {
        var store = new MemoryMachinePreferences { Stored = new MachinePreferences { AssistantEnabled = true, AssistantVaults = NamedValues.None.With(ReviewRoot, AssistantAccess.Allowed) } };
        var engine = new FakeAssistantEngine();
        using var assistant = new SchemaAssistantViewModel(new MachineSettings(store), engine, () => ReviewRoot);
        using var scene = new IslandScene(SiegeARevoir(), theme: theme, assistant: assistant);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        var id = OpenInAdvancedMode(scene);
        JsonNode Saved() => JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!;
        double XOf(string device) => Saved()["equipements"]!.AsArray().Single(e => e!["id"]!.GetValue<string>() == device)!["position"]!["x"]!.GetValue<double>();

        // « Revue » : le volet, les points que l'éditeur calcule seul, et leurs numéros sur le plan.
        scene.Script("document.querySelector('[data-outil=revue]').click()");
        scene.WaitFor("document.querySelector('[data-revue] .assistant') !== null");
        Assert.AreEqual("Tout · 4|Sécurité · 0|Cohérence · 3|Lisibilité · 1", TextOf(scene, ReviewChips));
        Assert.AreEqual("repos", TextOf(scene, "document.querySelector('[data-revue] .assistant').dataset.etat"));
        StringAssert.Contains(TextOf(scene, "[...document.querySelectorAll('[data-revue] li .texte')].map((t) => t.textContent).join('|')"), "|Adresse 192.168.1.2/24 utilisée par SW1, SW2|", StringComparison.Ordinal);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.repere').length === 4");
        Assert.AreEqual("Tout corriger (2)…", TextOf(scene, "document.querySelector('[data-revue] [data-geste=tout-corriger]').textContent"));
        Assert.AreEqual("Claude Code de ce poste", TextOf(scene, "document.querySelector('[data-revue] .moteur').textContent"));

        // Le jugement de l'assistant : la fenêtre du premier envoi dit ce qui part ; fermée, rien ne part.
        ClickIn(scene, "[data-revue] .assistant", "Demander à l'assistant");
        UiThread.Until(() => assistant.IsConfirming);
        TestShell.Flush();
        Assert.AreEqual((AssistantText.ConfirmSchema("Siège"), 0), (assistant.ConfirmSchema, engine.Asked.Count));
        StringAssert.Contains(assistant.ConfirmExact, "- [d_sw1] SW1 (switch administrable) ; adresses : 192.168.1.2/24", StringComparison.Ordinal);
        assistant.AnswerConfirm(false);
        scene.WaitFor("document.querySelector('[data-revue] .assistant').dataset.etat === 'repos'");
        Assert.IsEmpty(engine.Asked);

        ClickIn(scene, "[data-revue] .assistant", "Demander à l'assistant");
        UiThread.Until(() => assistant.IsConfirming);
        assistant.AnswerConfirm(true);
        UiThread.Until(() => engine.Asked.Count == 1);
        scene.WaitFor("document.querySelector('[data-revue] .assistant').dataset.etat === 'encours'");
        engine.Answers(AssistantAnswer.Of("""{"constats":[{"famille":"securite","element":"d_r1","titre":"Aucun pare-feu entre Internet et R1","detail":"Le routeur est exposé : placez un pare-feu en amont."}]}"""));
        scene.WaitFor("document.querySelector('[data-revue] .assistant').dataset.etat === 'fait'");
        Assert.AreEqual("Tout · 5|Sécurité · 1|Cohérence · 3|Lisibilité · 1", TextOf(scene, ReviewChips));
        Assert.AreEqual("Sécurité · assistant", TextOf(scene, "document.querySelector('[data-revue] li .famille').textContent"));
        scene.WaitFor("document.querySelectorAll('svg.canevas g.repere').length === 5");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-revue-{suffix}");

        // Un filtre ne garde qu'une famille, sous le numéro qu'elle a sur le plan.
        ClickIn(scene, "[data-revue] .puces", "Cohérence · 3");
        Assert.AreEqual("2|3|4", TextOf(scene, "[...document.querySelectorAll('[data-revue] li .numero')].map((n) => n.textContent).join('|')"));
        ClickIn(scene, "[data-revue] .puces", "Tout · 5");

        // « Montrer » choisit l'élément sur le plan ; rien ne change dans le schéma.
        var before = scene.Schemas.Read(id).Value.Text;
        ClickIn(scene, "[data-revue] li[data-point=securite]", "Montrer");
        scene.WaitFor("document.querySelector('svg.canevas g.equipement[data-id=d_r1]').matches('.choisi, [aria-selected=true], .selection')");
        Assert.AreEqual(before, scene.Schemas.Read(id).Value.Text);

        // « Corriger » (49A) : la valeur proposée de chaque côté, l'ancienne barrée ; rien n'est écrit avant « Appliquer ».
        int SpeedOf(string device) => Saved()["equipements"]!.AsArray().Single(e => e!["id"]!.GetValue<string>() == device)!["interfaces"]![0]!["vitesse"]!.GetValue<int>();
        scene.Script("document.querySelector('[data-revue] li[data-point=coherence] [data-geste=corriger]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-correction]') !== null");
        Assert.AreEqual(
            "R1 · G0/0 : 100 Mbit/s → 1 Gbit/s|SW1 · G0/0 : 1 Gbit/s → 1 Gbit/s",
            TextOf(scene, "[...document.querySelectorAll('[data-correction] .ligne')].map((l) => l.querySelector('.ou').textContent + ' : ' + l.querySelector('s').textContent + ' → ' + l.querySelector('select').value).join('|')"));
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-correction] .aide').textContent"), "auto-négociation", StringComparison.Ordinal);
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-revue-corriger-{suffix}");
        Assert.AreEqual(before, scene.Schemas.Read(id).Value.Text, "rien n'est écrit avant « Appliquer »");
        ClickIn(scene, "[data-revue] [data-correction]", "Annuler");
        scene.WaitFor("document.querySelector('[data-revue] [data-correction]') === null");
        Assert.AreEqual(100, SpeedOf("d_r1"));
        scene.Script("document.querySelector('[data-revue] li[data-point=coherence] [data-geste=corriger]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-correction]') !== null");
        scene.Script("document.querySelector('[data-correction] [data-geste=appliquer]').click()");
        UiThread.Until(() => SpeedOf("d_r1") == 1000, TimeSpan.FromSeconds(20));
        Assert.AreEqual(1000, SpeedOf("d_sw1"));
        scene.WaitFor(ReviewChips + " === 'Tout · 4|Sécurité · 1|Cohérence · 2|Lisibilité · 1'");
        Assert.AreEqual(0, Count(scene, "[data-revue] [data-geste=tout-corriger]"), "une seule correction reste : plus de « Tout corriger »");

        // « Ignorer » : le point part, et ne revient pas pour ce schéma.
        ClickIn(scene, "[data-revue] li[data-point=coherence]", "Ignorer");
        UiThread.Until(() => Saved()["revueIgnores"] is JsonArray { Count: 1 }, TimeSpan.FromSeconds(20));
        Assert.AreEqual("Tout · 3|Sécurité · 1|Cohérence · 1|Lisibilité · 1", TextOf(scene, ReviewChips));
        Assert.AreEqual("1 point ignoré · Rétablir", TextOf(scene, "document.querySelector('[data-revue] footer .lien').textContent.replace(/\\s+/g, ' ').trim()"));

        // Les croisements (49B) : le point porte la correction ; les places proposées se voient en tirets sur le plan, et
        // rien ne bouge avant « Appliquer ».
        var x = XOf("d_pc1");
        scene.Script("document.querySelector('[data-revue] li[data-point=lisibilite] [data-geste=corriger]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-bilan]') !== null");
        Assert.AreEqual("1 passage gênant → 0", TextOf(scene, "document.querySelector('[data-revue] [data-bilan]').textContent.replace(/\\s+/g, ' ').trim()"));
        scene.WaitFor("document.querySelectorAll('svg.canevas g.deplaces rect').length === 2");
        Assert.AreEqual("d_pc1|d_pc2", TextOf(scene, "[...document.querySelectorAll('svg.canevas g.deplaces rect')].map((r) => r.dataset.deplace).sort().join('|')"));
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-correction=ranger]').textContent"), "2 équipements déplacés, aucun lien changé.", StringComparison.Ordinal);
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-revue-disposition-{suffix}");
        scene.Script("document.querySelector('[data-correction=ranger] input[value=niveaux]').click()");
        scene.WaitFor("document.querySelectorAll('svg.canevas g.deplaces rect').length > 2");
        ClickIn(scene, "[data-revue] [data-correction=ranger]", "Annuler");
        scene.WaitFor("document.querySelector('svg.canevas g.deplaces') === null");
        Assert.AreEqual(x, XOf("d_pc1"));
        scene.Script("document.querySelector('[data-revue] li[data-point=lisibilite] [data-geste=corriger]').click()");
        scene.WaitFor("document.querySelectorAll('svg.canevas g.deplaces rect').length === 2");
        scene.Script("document.querySelector('[data-correction=ranger] [data-geste=appliquer]').click()");
        UiThread.Until(() => XOf("d_pc1") != x, TimeSpan.FromSeconds(20));
        Assert.AreEqual((200d, 600d, 4), (XOf("d_pc1"), XOf("d_pc2"), Saved()["liens"]!.AsArray().Count), "deux postes échangent leurs places, aucun lien changé");
        scene.WaitFor(ReviewChips + " === 'Tout · 2|Sécurité · 1|Cohérence · 1|Lisibilité · 0'");
        Assert.AreEqual(0, Count(scene, "svg.canevas g.deplaces"));

        // « Sécuriser ce schéma » (49C, 51C) : trois profils ; l'assistant choisit dans une liste fermée et explique, l'éditeur
        // vérifie et montre les ajouts sur le plan, en prévisualisation. Rien n'est écrit sur ce schéma-ci.
        before = scene.Schemas.Read(id).Value.Text;
        scene.Script("document.querySelector('[data-revue] [data-geste=securiser]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-niveau=standard]')?.getAttribute('aria-checked') === 'true'");
        Assert.AreEqual("pare-feu|vlan-invites|vlan-gestion|dmz|bastion|ids", TextOf(scene, "[...document.querySelectorAll('[data-revue] [data-ajout]')].map((a) => a.dataset.ajout).join('|')"));
        Assert.AreEqual("Durcissement logique|Standard (Périmètre & DMZ)|Haute Dispo (Critique / NIS 2)", TextOf(scene, "[...document.querySelectorAll('[data-revue] [data-niveau]')].map((n) => n.getAttribute('aria-label')).join('|')"));
        // Sur le plan : quatre équipements en pointillés verts, numérotés comme leurs cartes ; les deux câbles de R1 rebranchés, en gris.
        scene.WaitFor("document.querySelectorAll('svg.canevas .pave.apercu-ajout').length === 4");
        Assert.AreEqual(2, Count(scene, "svg.canevas g.lien.apercu-rebranche"));
        Assert.AreEqual("1|2|3|4", TextOf(scene, "[...document.querySelectorAll('svg.canevas g.repere.trouvee text')].map((t) => t.textContent).join('|')"));
        Assert.AreEqual("1|+|+|2|3|4", TextOf(scene, "[...document.querySelectorAll('[data-revue] [data-ajout] .numero')].map((n) => n.textContent).join('|')"));
        Assert.AreEqual("avec le n° 1", TextOf(scene, "document.querySelector('[data-revue] [data-ajout=dmz] .lie').textContent"));
        scene.Script("document.querySelector('[data-revue] [data-geste=demander-ajouts]').click()");
        UiThread.Until(() => assistant.IsConfirming);
        StringAssert.Contains(assistant.ConfirmExact, "« pare-feu-ha »", StringComparison.Ordinal);
        assistant.AnswerConfirm(true);
        UiThread.Until(() => engine.Asked.Count == 2);
        Assert.AreEqual(AssistantSchemaHardening.Schema, engine.Asked[1].Schema);
        engine.Answers(AssistantAnswer.Of("""{"niveaux":[{"niveau":"essentiel","ajouts":[{"genre":"pare-feu","raison":"R1 relie le site à l'extérieur sans filtre."}]},{"niveau":"standard","ajouts":[{"genre":"pare-feu","raison":"R1 relie le site à l'extérieur sans filtre."},{"genre":"ids","raison":"SW1 porte les deux postes."},{"genre":"honeypot","raison":"Hors de la liste."}]},{"niveau":"renforce","ajouts":[]}]}"""));
        scene.WaitFor("document.querySelector('[data-revue] .assistant').dataset.etat === 'fait'");
        Assert.AreEqual("pare-feu|ids", TextOf(scene, "[...document.querySelectorAll('[data-revue] [data-ajout]')].map((a) => a.dataset.ajout).join('|')"));
        Assert.AreEqual("R1 relie le site à l'extérieur sans filtre.", TextOf(scene, "document.querySelector('[data-revue] [data-ajout=pare-feu] .detail').textContent"));
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-revue] [data-apercu-etat]').textContent"), "rien n'est écrit tant que vous n'appliquez pas", StringComparison.Ordinal);
        scene.WaitFor("document.querySelectorAll('svg.canevas .pave.apercu-ajout').length === 2");
        // « Pourquoi cette recommandation ? » se déplie : le risque couvert, le point de panne unique, les VLAN et le routage.
        scene.Script("document.querySelector('[data-revue] [data-ajout=pare-feu] details').open = true");
        Assert.AreEqual("Risque couvert|Point de panne unique|VLAN et routage", TextOf(scene, "[...document.querySelectorAll('[data-revue] [data-ajout=pare-feu] dt')].map((t) => t.textContent).join('|')"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-revue-securiser-{suffix}");
        scene.Script("document.querySelector('[data-revue] [data-niveau=renforce]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-ajouts]').dataset.ajouts === '0'");
        Assert.AreEqual(0, Count(scene, "[data-revue] [data-geste=copie]") + Count(scene, "svg.canevas .apercu-ajout"), "rien à ajouter : ni variante, ni calque");
        // « Ignorer » écarte un ajout du calque ; « Rétablir » le ramène.
        scene.Script("document.querySelector('[data-revue] [data-niveau=standard]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-ajouts]').dataset.ajouts === '2'");
        scene.Script("document.querySelector('[data-revue] [data-ajout=ids] [data-geste=ignorer-ajout]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-ajouts]').dataset.ajouts === '1' && document.querySelectorAll('svg.canevas .pave.apercu-ajout').length === 1");
        scene.Script("document.querySelector('[data-revue] [data-geste=retablir-ajouts]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-ajouts]').dataset.ajouts === '2'");
        Assert.AreEqual(before, scene.Schemas.Read(id).Value.Text);
        scene.Script("document.querySelector('[data-revue] [data-geste=annuler-apercu]').click()");
        scene.WaitFor("document.querySelector('[data-revue] .titre').textContent === 'Revue du schéma'");
        Assert.AreEqual(0, Count(scene, "svg.canevas .apercu-ajout"), "la prévisualisation annulée, le plan redevient le schéma");

        // Fenêtre étroite : un tiroir, un point à la fois, avec ‹ ›.
        ClickIn(scene, "[data-revue] footer", "1 point ignoré · Rétablir");
        scene.WaitFor(ReviewChips + ".startsWith('Tout · 3')");
        scene.Page.Width = 470;
        scene.Page.Height = 540;
        TestShell.Flush();
        scene.WaitFor("document.querySelector('[data-revue] .titre').textContent === 'Revue · 1 sur 3'");
        Assert.AreEqual(1, Count(scene, "[data-revue] ol.points li"));
        scene.Script("document.querySelector('[data-revue] .pas button:last-child').click()");
        scene.WaitFor("document.querySelector('[data-revue] .titre').textContent === 'Revue · 2 sur 3'");
        // Dans le tiroir aussi, « Corriger » ouvre la correction sous le point, sans défilement horizontal.
        scene.Script("document.querySelector('[data-revue] li[data-point=coherence] [data-geste=corriger]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-correction] input')?.value === '192.168.1.3/24'");
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "pas de défilement horizontal");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-revue-etroit-{suffix}");
        ClickIn(scene, "[data-revue] [data-correction]", "Annuler");
        scene.Page.Width = 760;
        TestShell.Flush();
        scene.WaitFor("document.querySelector('[data-revue] .titre').textContent === 'Revue du schéma'");
        scene.Picture($"schemas-revue-moyen-{suffix}");

        // À 620 px et moins, « Revue » est dans « Plus » : le fermer et le rouvrir par là.
        scene.Page.Width = 600;
        TestShell.Flush();
        scene.WaitFor("document.documentElement.clientWidth <= 620");
        Assert.AreEqual("none", TextOf(scene, "getComputedStyle(document.querySelector('[data-outil=revue]')).display"));
        scene.Script("document.querySelector('.ancre.plus > button').click()");
        scene.WaitFor("document.querySelector('[data-menu=revue]')?.getAttribute('aria-checked') === 'true'");
        scene.Script("document.querySelector('[data-menu=revue]').click()");
        scene.WaitFor("document.querySelector('[data-revue]') === null");
        scene.Script("document.querySelector('.ancre.plus > button').click()");
        scene.WaitFor("document.querySelector('[data-menu=revue]') !== null");
        scene.Script("document.querySelector('[data-menu=revue]').click()");
        scene.WaitFor("document.querySelector('[data-revue] .assistant') !== null");
        scene.Page.Width = 1300;
        scene.Page.Height = 860;
        TestShell.Flush();
        scene.WaitFor("document.querySelector('[data-revue] .titre').textContent === 'Revue du schéma'");

        // Une adresse en double : la première adresse libre du réseau est proposée, et se récrit à la main.
        scene.Script("document.querySelector('[data-revue] li[data-point=coherence] [data-geste=corriger]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-correction] input')?.value === '192.168.1.3/24'");
        scene.Script("(() => { const i = document.querySelector('[data-correction] input'); i.value = '192.168.1.9/24'; i.dispatchEvent(new Event('input', { bubbles: true })); })()");
        scene.Script("document.querySelector('[data-correction] [data-geste=appliquer]').click()");
        UiThread.Until(() => Saved()["equipements"]!.AsArray().Single(e => e!["id"]!.GetValue<string>() == "d_sw2")!["gestion"]!["adresse"]!.GetValue<string>() == "192.168.1.9/24", TimeSpan.FromSeconds(20));

        // « Corriger… » : une adresse MAC en double ne se devine pas. La revue se ferme et ouvre les propriétés.
        before = scene.Schemas.Read(id).Value.Text;
        scene.WaitFor("document.querySelector('[data-revue] [data-geste=proprietes]') !== null");
        scene.Script("document.querySelector('[data-revue] [data-geste=proprietes]').click()");
        scene.WaitFor("document.querySelector('[data-revue]') === null && document.querySelector('.proprietes .tete .nom')?.textContent === 'PC1'");
        Assert.AreEqual(0, Count(scene, "svg.canevas g.repere"), "les numéros partent avec la revue");
        Assert.AreEqual(before, scene.Schemas.Read(id).Value.Text);
    }

    /// <summary>
    /// Un réseau redondant, emmêlé : Internet, un routeur, deux cœurs aux deux bouts du plan, quatre switches et deux serveurs
    /// reliés aux deux cœurs, un hyperviseur derrière un switch.
    /// </summary>
    private static string SalleServeursEmmelee()
    {
        var devices = new JsonArray();
        var links = new JsonArray();
        var ports = new Dictionary<string, int>(StringComparer.Ordinal);
        void Device(string id, string type, string nom, double x, double y)
        {
            var interfaces = new JsonArray();
            for (var k = 1; k <= 12; k++)
            {
                interfaces.Add(new JsonObject { ["id"] = $"{id}_{k}", ["nom"] = $"1/{k}", ["numero"] = k, ["genre"] = "cuivre", ["nature"] = "physique" });
            }
            devices.Add(new JsonObject { ["id"] = id, ["type"] = type, ["nom"] = nom, ["position"] = new JsonObject { ["x"] = x, ["y"] = y }, ["interfaces"] = interfaces });
            ports[id] = 0;
        }
        JsonObject End(string id) => new() { ["equipement"] = id, ["interface"] = $"{id}_{++ports[id]}" };
        void Link(string a, string b) => links.Add(new JsonObject { ["id"] = $"l_{links.Count + 1}", ["a"] = End(a), ["b"] = End(b), ["support"] = "cuivre", ["points"] = new JsonArray() });

        Device("net", "internet", "Internet", 800, 0);
        Device("rout", "routeur", "RTR-01", 800, 120);
        Device("c2", "switch-coeur", "SwitchTST02", 60, 200);
        Device("c1", "switch-coeur", "SwitchTST01", 960, 480);
        Device("sw1", "switch", "SW 1", 690, 290);
        Device("sw2", "switch", "SW 2", 750, 500);
        Device("sw3", "switch", "SW 3", 500, 580);
        Device("sw4", "switch", "SW 4", 930, 290);
        Device("sp1", "serveur", "Serveur Maquette 1", 580, 370);
        Device("sp2", "serveur", "Serveur Maquette 2", 640, 490);
        Device("esxi", "esxi", "ESXi 1", 860, 490);
        Link("net", "rout");
        Link("rout", "c1");
        Link("rout", "c2");
        Link("c1", "c2");
        foreach (var id in new[] { "sw1", "sw2", "sw3", "sw4", "sp1", "sp2" })
        {
            Link(id, "c1");
            Link(id, "c2");
        }
        Link("esxi", "sw2");
        Link("esxi", "c1");
        return new JsonObject { ["format"] = 2, ["titre"] = "Salle serveurs", ["vue"] = "physique", ["equipements"] = devices, ["liens"] = links }.ToJsonString();
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_redundant_network_is_tidied_by_rank_and_its_fan_of_crossings_is_left_alone(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleServeursEmmelee(), theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        var id = OpenInAdvancedMode(scene);
        (double X, double Y) PlaceOf(string device)
        {
            var place = JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!["equipements"]!.AsArray().Single(e => e!["id"]!.GetValue<string>() == device)!["position"]!;
            return (place["x"]!.GetValue<double>(), place["y"]!.GetValue<double>());
        }

        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-ranger-avant-{suffix}");
        scene.Script("document.querySelector('[data-outil=revue]').click()");
        scene.WaitFor("document.querySelector('[data-revue] li[data-point=lisibilite] [data-geste=corriger]') !== null");
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-revue] li[data-point=lisibilite] .texte').textContent"), "sur un équipement", StringComparison.Ordinal);

        // « Tout ranger par niveaux » : l'aperçu en tirets, puis le plan rangé, montré en entier.
        scene.Script("document.querySelector('[data-revue] li[data-point=lisibilite] [data-geste=corriger]').click()");
        scene.WaitFor("document.querySelector('[data-correction=ranger]') !== null");
        scene.Script("document.querySelector('[data-correction=ranger] input[value=niveaux]').click()");
        scene.WaitFor("document.querySelectorAll('svg.canevas g.deplaces rect').length >= 9");
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-correction=ranger]').textContent.replace(/\\s+/g, ' ')"), "15 croisements entre liens redondants restent : ils se lisent bien, ils sont laissés.", StringComparison.Ordinal);
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-ranger-apercu-{suffix}");
        var before = PlaceOf("c2");
        scene.Script("document.querySelector('[data-correction=ranger] [data-geste=appliquer]').click()");
        UiThread.Until(() => PlaceOf("c2") != before, TimeSpan.FromSeconds(20));

        // Un niveau par rang : Internet, le routeur, les deux cœurs côte à côte, les switches, les serveurs.
        var (c1, c2) = (PlaceOf("c1"), PlaceOf("c2"));
        Assert.AreEqual((c1.Y, 180d), (c2.Y, Math.Abs(c1.X - c2.X)));
        Assert.IsTrue(PlaceOf("net").Y < PlaceOf("rout").Y && PlaceOf("rout").Y < c1.Y);
        CollectionAssert.AreEqual(Enumerable.Repeat(c1.Y + 150, 4).ToArray(), AccessSwitches.Select(device => PlaceOf(device).Y).ToArray());
        CollectionAssert.AreEqual(Enumerable.Repeat(c1.Y + 300, 3).ToArray(), ServerRow.Select(device => PlaceOf(device).Y).ToArray());

        // Les croisements de la redondance restent, et ne sont plus un point de la revue.
        scene.WaitFor(ReviewChips + ".endsWith('Lisibilité · 0')");
        ClickIn(scene, "[data-revue] header", "Fermer");
        scene.WaitFor("document.querySelector('[data-revue]') === null");
        Key(scene, "Escape", "Escape", 0x1B);
        scene.Script("document.querySelector('[title=\"Tout voir\"], [aria-label=\"Tout voir\"]')?.click()");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-ranger-apres-{suffix}");
    }

    [EngineTest]
    public void Without_the_assistant_the_review_shows_what_the_editor_computes_and_says_so()
    {
        using var scene = new IslandScene(SiegeARevoir());
        var id = OpenInAdvancedMode(scene);
        scene.Script("document.querySelector('[data-outil=revue]').click()");
        scene.WaitFor("document.querySelector('[data-revue] .assistant')?.dataset.etat === 'absent'");
        Assert.AreEqual("Tout · 4|Sécurité · 0|Cohérence · 3|Lisibilité · 1", TextOf(scene, ReviewChips));
        Assert.AreEqual(0, Count(scene, "[data-revue] .moteur"));
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-revue] .assistant').textContent"), "n'est pas activé", StringComparison.Ordinal);

        // « Tout corriger… » : une confirmation, puis les deux corrections d'un seul geste.
        JsonNode Saved() => JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!;
        JsonNode Device(string device) => Saved()["equipements"]!.AsArray().Single(e => e!["id"]!.GetValue<string>() == device)!;
        scene.Script("document.querySelector('[data-revue] [data-geste=tout-corriger]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-geste=tout-appliquer]') !== null");
        Assert.AreEqual(100, Device("d_r1")["interfaces"]![0]!["vitesse"]!.GetValue<int>());
        scene.Script("document.querySelector('[data-revue] [data-geste=tout-appliquer]').click()");
        UiThread.Until(() => Device("d_r1")["interfaces"]![0]!["vitesse"]!.GetValue<int>() == 1000, TimeSpan.FromSeconds(20));
        Assert.AreEqual("192.168.1.3/24", Device("d_sw2")["gestion"]!["adresse"]!.GetValue<string>());
        scene.WaitFor(ReviewChips + " === 'Tout · 2|Sécurité · 0|Cohérence · 1|Lisibilité · 1'");

        // « Sécuriser ce schéma » sans assistant : les trois profils par les règles de l'application ; on applique sur le
        // schéma, un Ctrl+Z le retire ; la variante à côté reste possible.
        scene.Script("document.querySelector('[data-revue] [data-geste=securiser]').click()");
        scene.WaitFor("document.querySelector('[data-revue] .assistant')?.dataset.etat === 'absent' && document.querySelector('[data-revue] [data-ajouts]') !== null");
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-revue] .assistant').textContent"), "rien ne part", StringComparison.Ordinal);
        Assert.AreEqual("6", TextOf(scene, "document.querySelector('[data-revue] [data-ajouts]').dataset.ajouts"));
        scene.Script("document.querySelector('[data-revue] [data-niveau=renforce]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-ajouts]').dataset.ajouts === '9'");
        scene.Script("document.querySelector('[data-revue] [data-niveau=essentiel]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-ajouts]').dataset.ajouts === '2'");
        Assert.AreEqual(0, Count(scene, "svg.canevas .apercu-ajout"), "le durcissement logique n'ajoute aucun matériel");
        scene.Script("document.querySelector('[data-revue] [data-niveau=standard]').click()");
        scene.WaitFor("document.querySelectorAll('svg.canevas .pave.apercu-ajout').length === 4");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture("schemas-revue-securiser-regles-clair");
        Assert.AreEqual(5, Saved()["equipements"]!.AsArray().Count, "la prévisualisation n'écrit rien");

        // « Appliquer sur le schéma » : le bastion s'écrit avec le pare-feu dont il a besoin, en « prévu » ; il reste quatre cartes.
        scene.Script("document.querySelector('[data-revue] [data-ajout=bastion] [data-geste=appliquer-ajout]').click()");
        UiThread.Until(() => Saved()["equipements"]!.AsArray().Count == 7, TimeSpan.FromSeconds(20));
        Assert.AreEqual("FW|Bastion", string.Join("|", Saved()["equipements"]!.AsArray().Where(e => e!["statut"]?.GetValue<string>() == "prevu").Select(e => e!["nom"]!.GetValue<string>())));
        scene.WaitFor("[...document.querySelectorAll('[data-revue] [data-ajout]')].map((a) => a.dataset.ajout).join('|') === 'vlan-invites|vlan-gestion|dmz|ids'");
        scene.WaitFor("document.querySelectorAll('svg.canevas .pave.apercu-ajout').length === 2");
        // Ctrl+Z le retire, prévisualisation ouverte : les six cartes reviennent.
        scene.Script("document.querySelector('button[aria-label=Annuler]').click()");
        UiThread.Until(() => Saved()["equipements"]!.AsArray().Count == 5, TimeSpan.FromSeconds(20));
        scene.WaitFor("document.querySelector('[data-revue] [data-ajouts]').dataset.ajouts === '6'");
        // « Tout appliquer » : d'un seul geste, et plus rien à proposer.
        scene.Script("document.querySelector('[data-revue] [data-geste=tout-appliquer-ajouts]').click()");
        UiThread.Until(() => Saved()["equipements"]!.AsArray().Count == 9, TimeSpan.FromSeconds(20));
        scene.WaitFor("document.querySelector('[data-revue] [data-ajouts]').dataset.ajouts === '0'");
        Assert.AreEqual(0, Count(scene, "svg.canevas .apercu-ajout"));
        Assert.AreEqual(2, Saved()["vlans"]!.AsArray().Count);
        scene.Script("document.querySelector('button[aria-label=Annuler]').click()");
        UiThread.Until(() => Saved()["equipements"]!.AsArray().Count == 5, TimeSpan.FromSeconds(20));
        scene.WaitFor("document.querySelector('[data-revue] [data-ajouts]').dataset.ajouts === '6'");

        // « Dupliquer vers une variante… » : un autre schéma, celui-ci reste tel quel.
        var original = scene.Schemas.Read(id).Value.Text;
        scene.Script("document.querySelector('[data-revue] [data-geste=copie]').click()");
        UiThread.Until(() => scene.Schemas.Schemas().Value.Count == 2, TimeSpan.FromSeconds(20));
        var copy = scene.Schemas.Schemas().Value.Single(schema => schema.Id != id);
        var copied = JsonNode.Parse(scene.Schemas.Read(copy.Id).Value.Text)!;
        Assert.AreEqual("Siège · Standard (Périmètre & DMZ)", copied["titre"]!.GetValue<string>());
        var firewall = copied["equipements"]!.AsArray().Single(e => e!["type"]!.GetValue<string>() == "pare-feu")!;
        Assert.AreEqual(("FW", "prevu"), (firewall["nom"]!.GetValue<string>(), firewall["statut"]!.GetValue<string>()));
        Assert.AreEqual(8, copied["liens"]!.AsArray().Count);
        Assert.AreEqual(5, JsonNode.Parse(original)!["equipements"]!.AsArray().Count, "l'original reste tel quel");
        Assert.AreEqual(5, Saved()["equipements"]!.AsArray().Count);
    }

    [EngineTest]
    public void The_review_closes_from_its_header()
    {
        using var scene = new IslandScene(SiegeARevoir());
        OpenInAdvancedMode(scene);
        scene.Script("document.querySelector('[data-outil=revue]').click()");
        scene.WaitFor("document.querySelector('[data-revue] .assistant')?.dataset.etat === 'absent'");
        ClickIn(scene, "[data-revue] header", "Fermer");
        scene.WaitFor("document.querySelector('[data-revue]') === null && document.querySelector('[data-outil=revue]').getAttribute('aria-pressed') === 'false'");
    }
}
