using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

// « Réorganiser » (rangée 51) : le bouton dit la topologie reconnue et propose la disposition qui lui va ; un geste range
// la page, avec les préréglages d'un schéma dense, et Ctrl+Z le défait ; ce qui a été réglé à la main reste.
public sealed partial class SchemasPageTests
{
    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void Reorganise_ranges_the_page_by_strata_in_one_gesture_that_undo_takes_back(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleServeursEmmelee(), theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        var id = OpenInAdvancedMode(scene);
        JsonNode Saved() => JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!;
        var before = Saved()["equipements"]!.AsArray().Select(e => e!["position"]!.ToJsonString()).ToList();
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-reorganiser-avant-{suffix}");

        scene.Script("document.querySelector('[data-outil=reorganiser]').click()");
        scene.WaitFor("document.querySelector('.menu-reorganiser [data-disposition=conseillee]') !== null");
        // Le menu dit ce qui a été reconnu, conseille une disposition, propose les autres, et dit où en est l'assistant.
        Assert.AreEqual("hybride", TextOf(scene, "document.querySelector('.menu-reorganiser .reconnue').dataset.topologie"));
        Assert.AreEqual("Hybride (maillage partiel et arbre)", TextOf(scene, "document.querySelector('.menu-reorganiser .reconnue strong').textContent.trim()"));
        StringAssert.StartsWith(TextOf(scene, "document.querySelector('.menu-reorganiser [data-disposition=conseillee]').textContent.trim()"), "Ranger en hiérarchie", StringComparison.Ordinal);
        Assert.AreEqual("etoile,anneau,ligne,maillage", TextOf(scene, "[...document.querySelectorAll('.menu-reorganiser [data-disposition]')].slice(1).map((b) => b.dataset.disposition).join(',')"));
        Assert.AreEqual("1", TextOf(scene, "String(document.querySelectorAll('.menu-reorganiser [data-assistant=absent], .menu-reorganiser [data-geste=demander-topologie]').length)"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-reorganiser-menu-{suffix}");
        scene.Script("document.querySelector('.menu-reorganiser [data-disposition=conseillee]').click()");
        scene.WaitFor("document.querySelector('.annonce')?.textContent.includes('Rangé en')");
        var said = TextOf(scene, "document.querySelector('.annonce').textContent");
        StringAssert.StartsWith(said, "Topologie : hybride (maillage partiel et arbre). Rangé en ", StringComparison.Ordinal);
        StringAssert.Contains(said, "câbles à angle · étiquettes épurées · tailles par rôle", StringComparison.Ordinal);
        StringAssert.Contains(said, "Ctrl+Z pour annuler.", StringComparison.Ordinal);
        UiThread.Until(() => Saved()["cablesCoudes"]?.GetValue<bool>() == true);
        var after = Saved();
        Assert.AreEqual("epure", after["affichage"]!["densite"]!.GetValue<string>());
        // Jamais plus de six de front, et les cœurs au-dessus de l'accès.
        var rows = after["equipements"]!.AsArray().GroupBy(e => e!["position"]!["y"]!.GetValue<double>()).ToList();
        Assert.IsLessThanOrEqualTo(6, rows.Max(r => r.Count()));
        double Y(string type) => after["equipements"]!.AsArray().Where(e => e!["type"]!.GetValue<string>() == type).Min(e => e!["position"]!["y"]!.GetValue<double>());
        Assert.IsLessThan(Y("switch"), Y("switch-coeur"));
        Assert.IsTrue(after["equipements"]!.AsArray().Where(e => e!["type"]!.GetValue<string>() == "switch-coeur").All(e => e!["taille"]?.GetValue<string>() == "grand"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-reorganiser-apres-{suffix}");

        // Passer en câbles droits puis revenir « à angle » : le tracé en peignes revient avec.
        Assert.IsTrue(after["cablesEnPeigne"]!.GetValue<bool>());
        // Le style des câbles se règle dans « Affichage ▾ », au bas du plan (53C).
        scene.Script("document.querySelector('nav.outils button[aria-label=Affichage]').click()");
        scene.WaitFor("document.querySelector('.menu-affichage [data-trace]') !== null");
        scene.Script("[...document.querySelectorAll('button')].find((b) => b.textContent.trim() === 'Droits').click()");
        UiThread.Until(() => Saved()["cablesCoudes"] is null);
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-reorganiser-droits-{suffix}");
        scene.Script("[...document.querySelectorAll('button')].find((b) => b.textContent.trim() === 'À angle').click()");
        UiThread.Until(() => Saved()["cablesCoudes"]?.GetValue<bool>() == true);
        Assert.IsTrue(Saved()["cablesEnPeigne"]!.GetValue<bool>());
        scene.Script("document.querySelector('button[aria-label=Annuler]').click()");
        scene.Script("document.querySelector('button[aria-label=Annuler]').click()");
        UiThread.Until(() => Saved()["cablesCoudes"]?.GetValue<bool>() == true && Saved()["affichage"]?["densite"]?.GetValue<string>() == "epure");

        // Un seul « Annuler » rend tout : les places, les câbles droits, la densité, les tailles.
        scene.Script("document.querySelector('button[aria-label=Annuler]').click()");
        UiThread.Until(() => Saved()["cablesCoudes"] is null);
        var undone = Saved();
        CollectionAssert.AreEqual(before, undone["equipements"]!.AsArray().Select(e => e!["position"]!.ToJsonString()).ToList());
        Assert.IsNull(undone["affichage"]?["densite"]);
        Assert.IsTrue(undone["equipements"]!.AsArray().All(e => e!["taille"] is null));
    }

    [EngineTest]
    public void Another_layout_can_be_asked_for_and_the_load_balancer_is_found_in_the_palette()
    {
        using var scene = new IslandScene(SalleServeursEmmelee());
        var id = OpenInAdvancedMode(scene);
        JsonNode Saved() => JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!;
        var first = Saved()["equipements"]![0]!["position"]!.ToJsonString();

        scene.Script("document.querySelector('[data-outil=reorganiser]').click()");
        scene.WaitFor("document.querySelector('.menu-reorganiser [data-disposition=anneau]') !== null");
        scene.Script("document.querySelector('.menu-reorganiser [data-disposition=anneau]').click()");
        scene.WaitFor("document.querySelector('.annonce')?.textContent.includes('Rangé en anneau')");
        UiThread.Until(() => Saved()["equipements"]![0]!["position"]!.ToJsonString() != first);
        Assert.IsNull(Saved()["cablesEnPeigne"]);
        Assert.IsNull(Saved()["cablesCoudes"]);
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture("schemas-reorganiser-anneau");

        // Le répartiteur de charge : parmi les premiers du catalogue « Ajouter », et trouvé sous son nom anglais.
        OpenCatalogue(scene);
        Assert.IsLessThan(6, int.Parse(TextOf(scene, "String([...document.querySelectorAll('[data-genre^=\"type:\"]')].findIndex((t) => t.dataset.genre === 'type:repartiteur'))"), System.Globalization.CultureInfo.InvariantCulture));
        scene.Script("const c = document.querySelector('input[placeholder=\"Chercher un équipement\"]'); c.value = 'load balancer'; c.dispatchEvent(new Event('input', { bubbles: true }));");
        scene.WaitFor("document.querySelectorAll('[data-genre^=\"type:\"]').length === 1");
        Assert.AreEqual("type:repartiteur", TextOf(scene, "document.querySelector('[data-genre^=\"type:\"]').dataset.genre"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture("schemas-palette-load-balancer");
    }

    [EngineTest]
    public void Reorganise_leaves_what_was_set_by_hand_and_sits_in_the_more_menu_of_a_narrow_window()
    {
        var schema = JsonNode.Parse(SalleServeursEmmelee())!.AsObject();
        schema["cablesCourbes"] = true;
        schema["affichage"] = new JsonObject { ["densite"] = "detaille" };
        using var scene = new IslandScene(schema.ToJsonString());
        var id = OpenInAdvancedMode(scene);
        Narrow(scene);
        JsonNode Saved() => JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!;
        var first = Saved()["equipements"]![0]!["position"]!.ToJsonString();

        scene.Script("document.querySelector('.ancre.plus > button').click()");
        scene.WaitFor("document.querySelector('.ancre.plus .menu [data-menu=reorganiser]') !== null");
        scene.Script("document.querySelector('.ancre.plus .menu [data-menu=reorganiser]').click()");
        scene.WaitFor("document.querySelector('.annonce')?.textContent.includes('Rangé en')");
        StringAssert.Contains(TextOf(scene, "document.querySelector('.annonce').textContent"), "Étiquettes laissées en « Détaillé », votre réglage.", StringComparison.Ordinal);
        UiThread.Until(() => Saved()["equipements"]![0]!["position"]!.ToJsonString() != first);
        var after = Saved();
        Assert.IsTrue(after["cablesCourbes"]!.GetValue<bool>());
        Assert.IsNull(after["cablesCoudes"]);
        Assert.AreEqual("detaille", after["affichage"]!["densite"]!.GetValue<string>());
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture("schemas-reorganiser-470");
    }
}
