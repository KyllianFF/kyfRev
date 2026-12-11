using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

// « Réorganiser » (rangée 51) : un bouton range la page par strates, avec les préréglages d'un schéma dense, en un
// geste que Ctrl+Z défait ; ce qui a été réglé à la main reste.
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
        scene.WaitFor("document.querySelector('.annonce')?.textContent.includes('Rangé en')");
        var said = TextOf(scene, "document.querySelector('.annonce').textContent");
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

        // Un seul « Annuler » rend tout : les places, les câbles droits, la densité, les tailles.
        scene.Script("document.querySelector('button[aria-label=Annuler]').click()");
        UiThread.Until(() => Saved()["cablesCoudes"] is null);
        var undone = Saved();
        CollectionAssert.AreEqual(before, undone["equipements"]!.AsArray().Select(e => e!["position"]!.ToJsonString()).ToList());
        Assert.IsNull(undone["affichage"]?["densite"]);
        Assert.IsTrue(undone["equipements"]!.AsArray().All(e => e!["taille"] is null));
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
