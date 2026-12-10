using System.Text.Json.Nodes;
using KyfRev.Application.Model;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// La revue d'un schéma (rangée 47C), dans le vrai éditeur : le volet et ses numéros sur le plan, ce que l'éditeur calcule
/// seul, le jugement de l'assistant après la fenêtre du premier envoi, « Montrer », « Ignorer », « Corriger… », la
/// disposition proposée, et le tiroir d'une fenêtre étroite. Sur un faux moteur : rien ne part de ces essais.
/// </summary>
public sealed partial class SchemasPageTests
{
    private const string ReviewRoot = @"C:\Coffre";

    /// <summary>Un routeur, deux switches à la même adresse, deux postes dont les câbles se croisent.</summary>
    private static string SiegeARevoir()
    {
        static JsonObject Port(string id, int numero) => new() { ["id"] = id, ["nom"] = $"G0/{numero}", ["numero"] = numero, ["genre"] = "cuivre", ["nature"] = "physique" };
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
        Assert.AreEqual("Tout · 2|Sécurité · 0|Cohérence · 1|Lisibilité · 1", TextOf(scene, ReviewChips));
        Assert.AreEqual("repos", TextOf(scene, "document.querySelector('[data-revue] .assistant').dataset.etat"));
        Assert.AreEqual("Adresse 192.168.1.2/24 utilisée par SW1, SW2", TextOf(scene, "document.querySelector('[data-revue] li .texte').textContent"));
        scene.WaitFor("document.querySelectorAll('svg.canevas g.repere').length === 2");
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
        Assert.AreEqual("Tout · 3|Sécurité · 1|Cohérence · 1|Lisibilité · 1", TextOf(scene, ReviewChips));
        Assert.AreEqual("Sécurité · assistant", TextOf(scene, "document.querySelector('[data-revue] li .famille').textContent"));
        scene.WaitFor("document.querySelectorAll('svg.canevas g.repere').length === 3");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-revue-{suffix}");

        // Un filtre ne garde qu'une famille, sous le numéro qu'elle a sur le plan.
        ClickIn(scene, "[data-revue] .puces", "Cohérence · 1");
        Assert.AreEqual("2", TextOf(scene, "[...document.querySelectorAll('[data-revue] li .numero')].map((n) => n.textContent).join('|')"));
        ClickIn(scene, "[data-revue] .puces", "Tout · 3");

        // « Montrer » choisit l'élément sur le plan ; rien ne change dans le schéma.
        var before = scene.Schemas.Read(id).Value.Text;
        ClickIn(scene, "[data-revue] li[data-point=securite]", "Montrer");
        scene.WaitFor("document.querySelector('svg.canevas g.equipement[data-id=d_r1]').matches('.choisi, [aria-selected=true], .selection')");
        Assert.AreEqual(before, scene.Schemas.Read(id).Value.Text);

        // « Ignorer » : le point part, et ne revient pas pour ce schéma.
        ClickIn(scene, "[data-revue] li[data-point=coherence]", "Ignorer");
        UiThread.Until(() => Saved()["revueIgnores"] is JsonArray { Count: 1 }, TimeSpan.FromSeconds(20));
        Assert.AreEqual("Tout · 2|Sécurité · 1|Cohérence · 0|Lisibilité · 1", TextOf(scene, ReviewChips));
        Assert.AreEqual("1 point ignoré · Rétablir", TextOf(scene, "document.querySelector('[data-revue] footer .lien').textContent.replace(/\\s+/g, ' ').trim()"));

        // « Proposer une disposition » : un aperçu, rien de déplacé avant « Appliquer » ; « Revenir » l'abandonne.
        var x = XOf("d_pc1");
        ClickIn(scene, "[data-revue] .disposition", "Proposer une disposition");
        scene.WaitFor("document.querySelector('[data-revue] svg.apercu') !== null");
        StringAssert.EndsWith(TextOf(scene, "document.querySelector('[data-revue] .disposition .aide').textContent"), "aucun lien changé.", StringComparison.Ordinal);
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-revue-disposition-{suffix}");
        ClickIn(scene, "[data-revue] .disposition", "Revenir");
        scene.WaitFor("document.querySelector('[data-revue] svg.apercu') === null");
        Assert.AreEqual(x, XOf("d_pc1"));
        ClickIn(scene, "[data-revue] .disposition", "Proposer une disposition");
        scene.WaitFor("document.querySelector('[data-revue] svg.apercu') !== null");
        ClickIn(scene, "[data-revue] .disposition", "Appliquer");
        UiThread.Until(() => XOf("d_pc1") != x, TimeSpan.FromSeconds(20));
        Assert.AreEqual(4, Saved()["liens"]!.AsArray().Count, "aucun lien changé");
        scene.WaitFor(ReviewChips + " === 'Tout · 1|Sécurité · 1|Cohérence · 0|Lisibilité · 0'");

        // Fenêtre étroite : un tiroir, un point à la fois, avec ‹ ›.
        ClickIn(scene, "[data-revue] footer", "1 point ignoré · Rétablir");
        scene.WaitFor(ReviewChips + ".startsWith('Tout · 2')");
        scene.Page.Width = 470;
        scene.Page.Height = 540;
        TestShell.Flush();
        scene.WaitFor("document.querySelector('[data-revue] .titre').textContent === 'Revue · 1 sur 2'");
        Assert.AreEqual(1, Count(scene, "[data-revue] ol.points li"));
        scene.Script("document.querySelector('[data-revue] .pas button:last-child').click()");
        scene.WaitFor("document.querySelector('[data-revue] .titre').textContent === 'Revue · 2 sur 2'");
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "pas de défilement horizontal");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-revue-etroit-{suffix}");
        scene.Page.Width = 760;
        TestShell.Flush();
        scene.WaitFor("document.querySelector('[data-revue] .titre').textContent === 'Revue du schéma'");
        scene.Picture($"schemas-revue-moyen-{suffix}");

        // Sous 1000 px, « Revue » est dans « Plus » : le fermer et le rouvrir par là.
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

        // « Corriger… » ferme la revue et ouvre les propriétés de l'équipement : rien n'est modifié tout seul.
        before = scene.Schemas.Read(id).Value.Text;
        ClickIn(scene, "[data-revue] li[data-point=coherence]", "Corriger…");
        scene.WaitFor("document.querySelector('[data-revue]') === null && document.querySelector('.proprietes .tete .nom')?.textContent === 'SW1'");
        Assert.AreEqual(0, Count(scene, "svg.canevas g.repere"), "les numéros partent avec la revue");
        Assert.AreEqual(before, scene.Schemas.Read(id).Value.Text);
    }

    [EngineTest]
    public void Without_the_assistant_the_review_shows_what_the_editor_computes_and_says_so()
    {
        using var scene = new IslandScene(SiegeARevoir());
        OpenInAdvancedMode(scene);
        scene.Script("document.querySelector('[data-outil=revue]').click()");
        scene.WaitFor("document.querySelector('[data-revue] .assistant')?.dataset.etat === 'absent'");
        Assert.AreEqual("Tout · 2|Sécurité · 0|Cohérence · 1|Lisibilité · 1", TextOf(scene, ReviewChips));
        Assert.AreEqual(0, Count(scene, "[data-revue] .moteur"));
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-revue] .assistant').textContent"), "n'est pas activé", StringComparison.Ordinal);
        ClickIn(scene, "[data-revue] header", "Fermer");
        scene.WaitFor("document.querySelector('[data-revue]') === null && document.querySelector('[data-outil=revue]').getAttribute('aria-pressed') === 'false'");
    }
}
