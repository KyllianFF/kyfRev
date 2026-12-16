using System.Globalization;
using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

// Espacer, resserrer (planche 53D) : tout s'écarte du centre de 18 %, sans changer les tailles ; « Resserrer » en est
// l'inverse exact. Deux boutons au bas du plan, deux entrées de « Réorganiser », et de « Plus » en fenêtre étroite.
public sealed partial class SchemasPageTests
{
    // Depuis la rangée 54, les deux gestes sont dans « Réorganiser ▾ », dans la barre du bas.
    private const string SpreadButton = ".menu-reorganiser [data-geste=espacer]";
    private const string TightenButton = ".menu-reorganiser [data-geste=resserrer]";

    /// <summary>Les places écrites dans le coffre : « id:x,y », dans l'ordre du fichier.</summary>
    private static string SavedPlaces(IslandScene scene, string id) =>
        string.Join(' ', JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!["equipements"]!.AsArray().Select(device =>
            string.Create(CultureInfo.InvariantCulture, $"{device!["id"]!.GetValue<string>()}:{Math.Round(device["position"]!["x"]!.GetValue<double>(), 3)},{Math.Round(device["position"]!["y"]!.GetValue<double>(), 3)}")));

    /// <summary>Clique un bouton, puis attend que le coffre ait reçu le geste et que le glissement soit fini.</summary>
    private static void ClickAndSave(IslandScene scene, string id, string selector)
    {
        var before = scene.Schemas.Read(id).Value.Text;
        if (selector.StartsWith(".menu-reorganiser", StringComparison.Ordinal))
        {
            scene.Script("if (!document.querySelector('.menu-reorganiser')) document.querySelector('nav.outils [data-outil=reorganiser]').click()");
            scene.WaitFor("document.querySelector('" + selector + "') !== null && !document.querySelector('" + selector + "').disabled");
        }
        scene.Script("document.querySelector('" + selector + "').click()");
        UiThread.Until(() => scene.Schemas.Read(id).Value.Text != before, TimeSpan.FromSeconds(20));
        scene.WaitFor("document.querySelector('.menu-reorganiser') === null");
        Settle(scene);
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_page_is_spread_from_its_centre_and_tightened_back_exactly(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        var id = OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        Settle(scene);
        var start = SavedPlaces(scene, id);
        var size = scene.Script("document.querySelector('svg.canevas g.equipement[data-id=esxi] .icone').getBoundingClientRect().width / document.querySelector('svg.canevas').getBoundingClientRect().width");
        scene.Picture($"schemas-espacer-avant-{suffix}");

        // « Espacer », sous « Réorganiser ▾ » : toute la page s'écarte de son centre de 18 %, et la consigne le dit.
        ClickAndSave(scene, id, SpreadButton);
        Assert.AreEqual("Page espacée de 18 %. Ctrl+Z pour annuler.Annuler", TextOf(scene, Announce).Replace("\n", string.Empty, StringComparison.Ordinal).Replace("  ", string.Empty, StringComparison.Ordinal).Trim());
        var spread = SavedPlaces(scene, id);
        Assert.AreNotEqual(start, spread);
        var (before, after) = (Places(start), Places(spread));
        var centre = (X: before.Values.Average(p => p.X), Y: before.Values.Average(p => p.Y));
        foreach (var (device, place) in before)
        {
            Assert.AreEqual(centre.X + (1.18 * (place.X - centre.X)), after[device].X, 0.001, device);
            Assert.AreEqual(centre.Y + (1.18 * (place.Y - centre.Y)), after[device].Y, 0.001, device);
        }

        Assert.AreEqual(19, Count(scene, "svg.canevas g.lien"));
        scene.Picture($"schemas-espacer-apres-{suffix}");

        // « Resserrer » rend le plan tel qu'il était.
        ClickAndSave(scene, id, TightenButton);
        Assert.AreEqual(start, SavedPlaces(scene, id));
        StringAssert.StartsWith(TextOf(scene, Announce).Trim(), "Page resserrée. Ctrl+Z pour annuler.", StringComparison.Ordinal);

        // « Annuler », dans la consigne : un seul geste revient à la page espacée.
        ClickAndSave(scene, id, "[data-geste=annuler-annonce]");
        Assert.AreEqual(spread, SavedPlaces(scene, id));

        // Deux équipements choisis : eux seuls s'écartent.
        scene.Script("(() => { const e = document.querySelector('svg.canevas g.equipement[data-id=vm1]'); e.focus(); e.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', code: 'Enter', bubbles: true, cancelable: true })); })()");
        scene.WaitFor("document.querySelector('svg.canevas g.equipement[data-id=vm1]').classList.contains('choisi')");
        scene.Script("(() => { const e = document.querySelector('svg.canevas g.equipement[data-id=vm3]'); e.focus(); e.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', code: 'Enter', shiftKey: true, bubbles: true, cancelable: true })); })()");
        scene.WaitFor("document.querySelectorAll('svg.canevas g.equipement.choisi').length === 2");
        ClickAndSave(scene, id, SpreadButton);
        StringAssert.StartsWith(TextOf(scene, Announce).Trim(), "2 équipements espacés de 18 %. Ctrl+Z pour annuler.", StringComparison.Ordinal);
        var two = Places(SavedPlaces(scene, id));
        Assert.AreEqual(after["esxi"], two["esxi"]);
        Assert.AreNotEqual(after["vm1"], two["vm1"]);
        Assert.AreNotEqual(after["vm3"], two["vm3"]);

        // Les tailles n'ont pas changé d'elles-mêmes : seul le cadrage a pu reculer.
        Assert.AreEqual("true", scene.Script("document.querySelector('svg.canevas g.equipement[data-id=esxi] .icone').getBoundingClientRect().width / document.querySelector('svg.canevas').getBoundingClientRect().width <= " + size + " + 0.0001"));

        // Le menu « Réorganiser » a les deux mêmes gestes.
        scene.Script("document.querySelector('[data-outil=reorganiser]').click()");
        scene.WaitFor("document.querySelector('.menu-reorganiser [data-geste=espacer]') !== null");
        Assert.AreEqual("Espacer|Resserrer", TextOf(scene, "[...document.querySelectorAll('.menu-reorganiser [data-geste=espacer], .menu-reorganiser [data-geste=resserrer]')].map((b) => b.textContent.trim()).join('|')"));
        scene.Picture($"schemas-espacer-menu-{suffix}");
        scene.Script("document.querySelector('[data-outil=reorganiser]').click()");

        // Fenêtre étroite : les deux gestes sont sous « ⋯ », dans la barre du bas.
        scene.Page.Width = 470;
        scene.Page.Height = 540;
        TestShell.Flush();
        scene.WaitFor("document.documentElement.clientWidth <= 480");
        Settle(scene);
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "Pas de défilement de côté.");
        scene.Picture($"schemas-espacer-etroit-{suffix}");
        scene.Script("document.querySelector('nav.outils [data-geste=pilule-plus]').click()");
        scene.WaitFor("document.querySelector('.menu-pilule [data-menu=espacer]') !== null");
        Assert.AreEqual(1, Count(scene, ".menu-pilule [data-menu=resserrer]"));
    }

    private static Dictionary<string, (double X, double Y)> Places(string saved) =>
        saved.Split(' ').Select(part => part.Split(':')).ToDictionary(
            part => part[0],
            part => (double.Parse(part[1].Split(',')[0], CultureInfo.InvariantCulture), double.Parse(part[1].Split(',')[1], CultureInfo.InvariantCulture)));
}
