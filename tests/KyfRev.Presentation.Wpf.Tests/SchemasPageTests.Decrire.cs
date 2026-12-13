using System.Text.Json;
using System.Text.Json.Nodes;
using KyfRev.Application.Model;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

// Décrire un réseau en une phrase (59A, lot 6A) : la phrase lue par l'application seule (D1) ou par l'assistant, un aperçu
// sur le plan, rien d'écrit avant « Appliquer », et un seul Ctrl+Z pour tout retirer.
public sealed partial class SchemasPageTests
{
    private const string Phrase59 =
        "Deux pare-feu vers Internet, synchronisés entre eux, deux cœurs, trois switchs d'accès reliés aux deux cœurs, un NAS sur le premier cœur, et du Wi-Fi invités.";

    private const string Answer59 =
        """{"equipements":[{"type":"internet","nom":"Internet"},{"type":"pare-feu","nom":"FW-1"},{"type":"pare-feu","nom":"FW-2"},{"type":"switch-coeur","nom":"CŒUR-1"},{"type":"switch-coeur","nom":"CŒUR-2"},{"type":"switch","nom":"SW-A"},{"type":"switch","nom":"SW-B"},{"type":"switch","nom":"SW-C"},{"type":"nas","nom":"NAS"}],"liens":[{"de":"FW-1","vers":"Internet"},{"de":"FW-2","vers":"Internet"},{"de":"CŒUR-1","vers":"FW-1"},{"de":"CŒUR-2","vers":"FW-2"},{"de":"CŒUR-1","vers":"CŒUR-2"},{"de":"SW-A","vers":"CŒUR-1"},{"de":"SW-A","vers":"CŒUR-2"},{"de":"SW-B","vers":"CŒUR-1"},{"de":"SW-B","vers":"CŒUR-2"},{"de":"SW-C","vers":"CŒUR-1"},{"de":"SW-C","vers":"CŒUR-2"},{"de":"NAS","vers":"CŒUR-1"}],"relations":[{"genre":"haute-disponibilite","de":"FW-1","vers":"FW-2"}],"zones":[],"vlans":[],"non_repris":[{"texte":"du Wi-Fi invités","raison":"ni borne ni nombre. Dites combien de bornes, et où."}]}""";

    private const string Previewed = "document.querySelectorAll('svg.canevas .pave.apercu-ajout').length";

    /// <summary>Un schéma sans rien sur sa page : celui de la salle, vidé.</summary>
    private static string PlanVide()
    {
        var schema = JsonNode.Parse(SalleServeursEmmelee())!.AsObject();
        foreach (var list in new[] { "equipements", "liens", "relations", "groupes", "annotations" })
        {
            schema[list] = new JsonArray();
        }
        return schema.ToJsonString();
    }

    private static void WriteSentence(IslandScene scene, string sentence, bool ctrl = false) =>
        scene.Script("(() => { const t = document.querySelector('[data-champ-decrire] textarea'); t.value = " + JsonSerializer.Serialize(sentence)
            + "; t.dispatchEvent(new Event('input', { bubbles: true })); t.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', ctrlKey: " + (ctrl ? "true" : "false") + ", bubbles: true, cancelable: true })); })()");

    private static void PressInSentence(IslandScene scene, string key, bool ctrl = false) =>
        scene.Script("document.querySelector('[data-champ-decrire] textarea').dispatchEvent(new KeyboardEvent('keydown', { key: '" + key + "', ctrlKey: " + (ctrl ? "true" : "false") + ", bubbles: true, cancelable: true }))");

    [EngineTest]
    [DataRow(ThemeKind.Light, 1300)]
    [DataRow(ThemeKind.Dark, 1300)]
    [DataRow(ThemeKind.Slate, 1300)]
    [DataRow(ThemeKind.Slate, 470)]
    public void Without_the_assistant_a_sentence_is_read_for_numbers_and_types_and_placed_by_role(ThemeKind theme, int width)
    {
        using var scene = new IslandScene(PlanVide(), theme: theme);
        if (width < 600)
        {
            scene.Page.Height = 540;
            Narrow(scene);
        }
        var id = OpenInAdvancedMode(scene);
        var before = scene.Schemas.Read(id).Value.Text;

        // Un plan vide l'offre au milieu : « Décrire le réseau en une phrase… ».
        scene.WaitFor("document.querySelector('.invite [data-geste=decrire]') !== null");
        scene.Script("document.querySelector('.invite [data-geste=decrire]').click()");
        scene.WaitFor("document.activeElement === document.querySelector('[data-champ-decrire] textarea') && document.querySelector('[data-decrire=repos]') !== null");
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-champ-decrire] .legende').textContent"), "Entrée : lire la phrase", StringComparison.Ordinal);
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-decrire]').textContent"), "Sans assistant sur ce poste", StringComparison.Ordinal);

        // Entrée : les nombres et les types, rangés par rôle, sans câbles ; ce qui relie est dit « pas repris ».
        WriteSentence(scene, Phrase59);
        scene.WaitFor("document.querySelector('[data-decrire=fait]') !== null && " + Previewed + " === 9");
        Assert.AreEqual("Ce que j'ai lu", TextOf(scene, "document.querySelector('[data-decrire] .titre').textContent"));
        Assert.AreEqual("9 équipements · rangés par rôle", TextOf(scene, "document.querySelector('[data-decrire] [data-resume]').textContent.trim()"));
        Assert.AreEqual("5", TextOf(scene, "document.querySelector('[data-decrire] [data-pas-repris]').dataset.pasRepris"));
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-decrire] [data-pas-repris]').textContent"), "« reliés aux deux cœurs » : sans assistant, les câbles se tirent à la main.", StringComparison.Ordinal);
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-decrire] [data-compris]').textContent"), "CŒUR-1, CŒUR-2 : switch de cœur", StringComparison.Ordinal);
        Assert.AreEqual("Poser", TextOf(scene, "document.querySelector('[data-geste=appliquer-decrire]').textContent.trim()"));
        Assert.AreEqual(0, Count(scene, "svg.canevas g.lien"));
        // Une ligne par rôle : les pare-feu au-dessus des cœurs, eux au-dessus de l'accès.
        static string RowOf(string name) => "[...document.querySelectorAll('svg.canevas g.equipement')].find((g) => g.textContent.includes('" + name + "')).getBoundingClientRect().top";
        Assert.AreEqual("true", scene.Script("(" + RowOf("FW-1") + ") < (" + RowOf("CŒUR-1") + ") && (" + RowOf("CŒUR-1") + ") < (" + RowOf("SW-1") + ")"));
        Assert.AreEqual(before, scene.Schemas.Read(id).Value.Text, "rien n'est écrit avant « Poser »");
        Settle(scene);
        scene.Picture($"schemas-decrire-seul-{ThemeName(theme)}-{width}");

        // Ctrl+Entrée pose tout d'un geste ; un seul Ctrl+Z retire tout.
        PressInSentence(scene, "Enter", ctrl: true);
        scene.WaitFor("document.querySelector('[data-champ-decrire]') === null && document.querySelectorAll('svg.canevas g.equipement').length === 9 && " + Previewed + " === 0");
        UiThread.Until(() => scene.Schemas.Read(id).Value.Text.Contains("CŒUR-2", StringComparison.Ordinal));
        Assert.AreEqual(9, JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!["equipements"]!.AsArray().Count);
        scene.Script("document.querySelector('dialog.editeur-topologie').dispatchEvent(new KeyboardEvent('keydown', { key: 'z', ctrlKey: true, bubbles: true, cancelable: true }))");
        scene.WaitFor("document.querySelectorAll('svg.canevas g.equipement').length === 0");
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Slate)]
    public void A_sentence_typed_after_slash_goes_to_the_assistant_and_shows_a_preview_first(ThemeKind theme)
    {
        var store = new MemoryMachinePreferences { Stored = new MachinePreferences { AssistantEnabled = true, AssistantVaults = NamedValues.None.With(ReviewRoot, AssistantAccess.Allowed) } };
        var engine = new FakeAssistantEngine();
        using var assistant = new SchemaAssistantViewModel(new MachineSettings(store), engine, () => ReviewRoot);
        using var scene = new IslandScene(PlanVide(), theme: theme, assistant: assistant);
        var id = OpenInAdvancedMode(scene);
        var before = scene.Schemas.Read(id).Value.Text;

        // « / » puis une phrase de plus de trois mots : la première ligne propose de la décrire à l'assistant.
        TypeOnPlan(scene, "/");
        scene.WaitFor("document.querySelector('.insertion input') !== null");
        scene.Script("(() => { const c = document.querySelector('.insertion input'); c.value = " + JsonSerializer.Serialize(Phrase59) + "; c.dispatchEvent(new Event('input', { bubbles: true })); })()");
        scene.WaitFor("document.querySelector('.insertion [data-geste=decrire][aria-selected=true]')?.textContent.includes(\"Décrire à l'assistant\") === true");
        scene.Script("document.querySelector('.insertion input').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }))");

        // Avant le premier envoi, la fenêtre de l'application montre ce qui part : la phrase, aucun identifiant.
        UiThread.Until(() => assistant.IsConfirming);
        StringAssert.Contains(assistant.ConfirmExact, "<phrase>\n" + Phrase59 + "\n</phrase>", StringComparison.Ordinal);
        StringAssert.Contains(assistant.ConfirmExact, "La page est vide.", StringComparison.Ordinal);
        StringAssert.Contains(assistant.ConfirmExact, "- pare-feu (Pare-feu)", StringComparison.Ordinal);
        assistant.AnswerConfirm(true);
        UiThread.Until(() => engine.Asked.Count == 1);
        Assert.AreEqual(AssistantSchemaDescription.Schema, engine.Asked[0].Schema);
        scene.WaitFor("document.querySelector('[data-decrire=encours]') !== null && document.querySelector('[data-champ-decrire] textarea').readOnly");
        engine.Answers(AssistantAnswer.Of(Answer59));

        scene.WaitFor("document.querySelector('[data-decrire=fait]') !== null && " + Previewed + " === 9");
        Assert.AreEqual("Ce que j'ai compris", TextOf(scene, "document.querySelector('[data-decrire] .titre').textContent"));
        Assert.AreEqual("9 équipements, 12 câbles, une relation", TextOf(scene, "document.querySelector('[data-decrire] [data-resume]').textContent.trim()"));
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-decrire] [data-compris]').textContent"), "FW-1 ↔ FW-2 : haute disponibilité (paire actif/passif)", StringComparison.Ordinal);
        Assert.AreEqual("« du Wi-Fi invités » : ni borne ni nombre. Dites combien de bornes, et où.", TextOf(scene, "document.querySelector('[data-decrire] [data-pas-repris] li').textContent"));
        Assert.AreEqual(12, Count(scene, "svg.canevas g.lien.apercu-ajout"));
        Assert.AreEqual(before, scene.Schemas.Read(id).Value.Text);
        Settle(scene);
        scene.Picture($"schemas-decrire-assistant-{ThemeName(theme)}");

        // Appliquer : neuf équipements, douze câbles et la relation, d'un seul geste ; un Ctrl+Z retire tout.
        scene.Script("document.querySelector('[data-decrire] [data-geste=appliquer-decrire]').click()");
        scene.WaitFor("document.querySelector('[data-champ-decrire]') === null && document.querySelectorAll('svg.canevas g.lien').length === 12 && " + Previewed + " === 0");
        UiThread.Until(() => scene.Schemas.Read(id).Value.Text.Contains("haute-disponibilite", StringComparison.Ordinal));
        var saved = JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!;
        Assert.AreEqual((9, 12, 1), (saved["equipements"]!.AsArray().Count, saved["liens"]!.AsArray().Count, saved["relations"]!.AsArray().Count));
        scene.Script("document.querySelector('dialog.editeur-topologie').dispatchEvent(new KeyboardEvent('keydown', { key: 'z', ctrlKey: true, bubbles: true, cancelable: true }))");
        scene.WaitFor("document.querySelectorAll('svg.canevas g.equipement').length === 0");

        // Une panne de l'assistant : « Lire sans l'assistant » lit les nombres et les types ; « Annuler » ne pose rien.
        scene.WaitFor("document.querySelector('.invite [data-geste=decrire]') !== null");
        scene.Script("document.querySelector('.invite [data-geste=decrire]').click()");
        scene.WaitFor("document.querySelector('[data-champ-decrire] textarea') !== null");
        WriteSentence(scene, Phrase59);
        UiThread.Until(() => assistant.IsConfirming);
        assistant.AnswerConfirm(true);
        UiThread.Until(() => engine.Asked.Count == 2);
        engine.Answers(AssistantAnswer.Failed(AssistantFailure.Offline));
        scene.WaitFor("document.querySelector('[data-decrire=panne]') !== null && " + Previewed + " === 0");
        scene.Script("document.querySelector('[data-decrire] [data-geste=sans-assistant]').click()");
        scene.WaitFor("document.querySelector('[data-decrire=fait]') !== null && document.querySelector('[data-decrire] .titre').textContent === \"Ce que j'ai lu\" && " + Previewed + " === 9");
        Assert.AreEqual(0, Count(scene, "[data-decrire] [data-geste=redemander]"), "sans assistant, rien à redemander");
        scene.Script("document.querySelector('[data-geste=annuler-decrire]').click()");
        scene.WaitFor("document.querySelector('[data-champ-decrire]') === null && " + Previewed + " === 0");
        Assert.AreEqual(2, engine.Asked.Count);
    }

    [EngineTest]
    public void The_add_window_offers_to_describe_and_escape_closes_it_without_placing_anything()
    {
        using var scene = new IslandScene(SalleAPannes());
        var id = OpenInAdvancedMode(scene);
        var before = scene.Schemas.Read(id).Value.Text;
        var devices = Count(scene, "svg.canevas g.equipement");
        scene.Script("if (!document.querySelector('.catalogue')) document.querySelector('nav.outils [data-outil=ajouter]').click()");
        scene.WaitFor("document.querySelector('.catalogue [data-geste=decrire]') !== null");
        StringAssert.StartsWith(TextOf(scene, "document.querySelector('.catalogue [data-geste=decrire]').textContent.trim()"), "Décrire…", StringComparison.Ordinal);
        scene.Script("document.querySelector('.catalogue [data-geste=decrire]').click()");
        scene.WaitFor("document.querySelector('.catalogue') === null && document.activeElement === document.querySelector('[data-champ-decrire] textarea')");

        // Sur un plan qui a déjà des équipements : la phrase ajoute à droite, sans rien déplacer.
        WriteSentence(scene, "Deux serveurs web.");
        scene.WaitFor(Previewed + " === 2");
        Assert.AreEqual(devices + 2, Count(scene, "svg.canevas g.equipement"));
        Assert.AreEqual("true", scene.Script("(() => { const r = (g) => g.getBoundingClientRect(); const neufs = [...document.querySelectorAll('svg.canevas g.equipement:has(.pave.apercu-ajout)')]; const anciens = [...document.querySelectorAll('svg.canevas g.equipement:not(:has(.pave.apercu-ajout))')]; return neufs.every((n) => anciens.every((a) => r(n).left > r(a).left)); })()"));
        PressInSentence(scene, "Escape");
        scene.WaitFor("document.querySelector('[data-champ-decrire]') === null && " + Previewed + " === 0");
        Assert.AreEqual(devices, Count(scene, "svg.canevas g.equipement"));
        Assert.AreEqual(before, scene.Schemas.Read(id).Value.Text);
    }
}
