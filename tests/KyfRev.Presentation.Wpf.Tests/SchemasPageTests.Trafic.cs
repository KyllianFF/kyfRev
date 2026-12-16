using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

// Le trafic et son relais (58A, 58C) : en simulation de panne et en présentation, un calcul que le plan montre, sans rien écrire.
public sealed partial class SchemasPageTests
{
    private const string TrafficCables = "document.querySelectorAll('svg.canevas g.lien.chemin-trafic').length";
    private const string SpareCables = "document.querySelectorAll('svg.canevas g.lien.secours').length";

    [EngineTest]
    [DataRow(ThemeKind.Light, 1300)]
    [DataRow(ThemeKind.Dark, 1300)]
    [DataRow(ThemeKind.Slate, 1300)]
    [DataRow(ThemeKind.Slate, 470)]
    public void A_failure_shows_who_takes_over_and_by_which_way(ThemeKind theme, int width)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: theme);
        // Les tirets avancent : l'essai porte sur ce mouvement, quel que soit le réglage de la machine.
        scene.SetReducedMotion(false);
        if (width < 600)
        {
            scene.Page.Height = 540;
            Narrow(scene);
        }

        var id = OpenInAdvancedMode(scene);
        var before = scene.Schemas.Read(id).Value.Text;
        const string banner = "document.querySelector('[data-bandeau-panne]').textContent";
        const string toggle = "document.querySelector('[data-bandeau-panne] ~ [data-geste=trafic]')";
        scene.Script("document.querySelector('[data-outil=revue]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-geste=simuler]') !== null");
        scene.Script("document.querySelector('[data-revue] [data-geste=simuler]').click()");
        scene.WaitFor("document.querySelector('[data-simulation]') !== null && " + toggle + " !== null");

        // Éteint : la simulation d'avant, aucun câble coloré.
        Assert.AreEqual("false", TextOf(scene, toggle + ".getAttribute('aria-checked')"));
        Assert.AreEqual("0", scene.Script(TrafficCables + " + " + SpareCables));

        // Allumé : chaque équipement a son chemin vers l'extérieur, les câbles doublés sont en secours.
        scene.Script(toggle + ".click()");
        scene.WaitFor(toggle + ".getAttribute('aria-checked') === 'true' && " + TrafficCables + " > 0");
        var paths = int.Parse(scene.Script(TrafficCables), System.Globalization.CultureInfo.InvariantCulture);
        var spares = int.Parse(scene.Script(SpareCables), System.Globalization.CultureInfo.InvariantCulture);
        Assert.IsGreaterThan(0, spares, "la salle a des câbles doublés");
        Assert.AreEqual(paths + spares, Count(scene, "svg.canevas g.lien"), "chaque câble est un chemin ou un secours");
        Assert.AreEqual(width < 600 ? "none" : "flex", TextOf(scene, "getComputedStyle(document.querySelector('[data-legende-trafic]')).display"));

        // Un cœur tombe : rien n'est coupé, et ceux qui passaient par lui sont relayés par l'autre.
        scene.Script("document.querySelector('svg.canevas g.equipement[data-id=c1]').dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, button: 0 }))");
        scene.WaitFor("document.querySelector('[data-simulation] li[data-relais=relayes]') !== null");
        StringAssert.StartsWith(TextOf(scene, banner), "Simulation. SwitchTST01 en panne · rien n'est coupé · 0 flux · ", StringComparison.Ordinal);
        StringAssert.Contains(TextOf(scene, banner), " relayé", StringComparison.Ordinal);
        // Le second cœur prend le relais (avec un switch, pour ceux qui passaient par le premier en second rang).
        StringAssert.StartsWith(TextOf(scene, "[...document.querySelectorAll('svg.canevas g.equipement.relais')].map((g) => g.dataset.id).join('|')"), "c2", StringComparison.Ordinal);
        Assert.AreEqual("prend le relais", TextOf(scene, "document.querySelector('svg.canevas [data-relais=c2]').textContent"));
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-simulation] li[data-relais=relayes] .aide').textContent"), "par SwitchTST01, ", StringComparison.Ordinal);
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-simulation] li[data-relais=relayes] .chemin').textContent"), " → SwitchTST02 → ", StringComparison.Ordinal);
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-simulation] [data-limite-relais]').textContent"), "le réseau réel peut en choisir un autre", StringComparison.Ordinal);
        // Un câble mort n'est ni chemin ni secours.
        Assert.AreEqual(0, Count(scene, "svg.canevas g.lien.cable-mort.chemin-trafic:not(.cable-mort), svg.canevas g.lien.cable-mort.secours:not(.cable-mort)"));
        // Le mouvement (58B) : un trait de tirets par câble emprunté, qui avance ; les flèches fixes attendent, cachées.
        var moving = Count(scene, "svg.canevas g.lien.chemin-trafic:not(.cable-mort)");
        Assert.AreEqual(moving, Count(scene, "svg.canevas g.lien.chemin-trafic path.flux"));
        Assert.AreEqual(moving, Count(scene, "svg.canevas g.lien.chemin-trafic path.fleche-trafic"));
        Assert.AreEqual(0, Count(scene, "svg.canevas g.lien.cable-mort path.flux, svg.canevas g.lien.secours path.flux"));
        Assert.AreEqual("true|infinite|none", TextOf(scene, "(() => { const f = getComputedStyle(document.querySelector('svg.canevas path.flux')); return [f.animationName.includes('flux-du-trafic'), f.animationIterationCount, getComputedStyle(document.querySelector('svg.canevas path.fleche-trafic')).display].join('|'); })()"));
        // Les deux sens existent : vers un bout du câble, ou vers l'autre.
        Assert.IsGreaterThan(0, Count(scene, "svg.canevas path.flux.inverse"));
        Assert.IsGreaterThan(0, Count(scene, "svg.canevas path.flux:not(.inverse)"));
        scene.Picture($"schemas-relais-{ThemeName(theme)}-{width}");
        // Plan chargé (ou animations réduites) : les tirets s'effacent, les flèches fixes donnent le sens.
        scene.Script("document.querySelector('svg.canevas').classList.add('trafic-fige')");
        Assert.AreEqual("none|inline", TextOf(scene, "getComputedStyle(document.querySelector('svg.canevas path.flux')).display + '|' + getComputedStyle(document.querySelector('svg.canevas path.fleche-trafic')).display"));
        scene.Picture($"schemas-relais-fige-{ThemeName(theme)}-{width}");
        scene.Script("document.querySelector('svg.canevas').classList.remove('trafic-fige')");

        // « Montrer » sur la carte des relayés : seuls leurs chemins restent allumés ; un second clic rallume tout.
        var all = int.Parse(scene.Script(TrafficCables), System.Globalization.CultureInfo.InvariantCulture);
        scene.Script("document.querySelector('[data-simulation] li[data-relais=relayes] [data-geste=montrer-relais]').click()");
        scene.WaitFor(TrafficCables + " < " + all + " && " + SpareCables + " === 0");
        scene.Script("document.querySelector('[data-simulation] li[data-relais=relayes] [data-geste=montrer-relais]').click()");
        scene.WaitFor(TrafficCables + " === " + all);

        // Un équipement à un seul câble : plus de chemin, et ce qui le couvrirait.
        scene.Script("document.querySelector('[data-simulation] tr[data-unique=sw3] button').click()");
        scene.WaitFor("document.querySelector('svg.canevas [data-sans-chemin]') !== null");
        StringAssert.StartsWith(TextOf(scene, "document.querySelector('[data-simulation] [data-couverture]').textContent"), "Un seul câble, vers SW 3", StringComparison.Ordinal);

        // T éteint ; rien n'a été écrit.
        TypeOnPlan(scene, "t");
        scene.WaitFor(TrafficCables + " === 0 && document.querySelector('[data-legende-trafic]') === null");
        Assert.AreEqual(before, scene.Schemas.Read(id).Value.Text);
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Slate)]
    public void Presenting_can_show_the_traffic_and_its_spares(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: theme);
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        Settle(scene);
        scene.Script("document.querySelector('header [data-outil=presenter]').click()");
        scene.WaitFor(Presenting + " && document.querySelector('[data-presentation=pilule] [data-geste=trafic]') !== null");
        Assert.AreEqual("false", TextOf(scene, "document.querySelector('[data-presentation=pilule] [data-geste=trafic]').getAttribute('aria-pressed')"));
        scene.Script("document.querySelector('[data-presentation=pilule] [data-geste=trafic]').click()");
        scene.WaitFor(TrafficCables + " > 0 && " + SpareCables + " > 0 && document.querySelector('[data-legende-trafic]') !== null");
        Assert.AreEqual("true", TextOf(scene, "document.querySelector('[data-presentation=pilule] [data-geste=trafic]').getAttribute('aria-pressed')"));
        Assert.AreEqual(0, Count(scene, "svg.canevas g.equipement.relais"));
        Assert.IsGreaterThan(0, Count(scene, "svg.canevas path.flux"));
        scene.Picture($"schemas-trafic-presente-{ThemeName(theme)}");
        TypeOnPlan(scene, "t");
        scene.WaitFor(TrafficCables + " === 0");
    }
}
