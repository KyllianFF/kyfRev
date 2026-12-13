using System.Globalization;
using System.IO;
using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// La planche 53E : pendant le tracé d'une relation, la cible prend un halo et le fil s'y accroche, Tab passe d'une cible à
/// l'autre ; une image de fond se pose à 85 % si elle est claire, à 50 % sinon, et son verrou est un bouton du volet.
/// </summary>
public sealed partial class SchemasPageTests
{
    private const string Target = "(document.querySelector('svg.canevas g.equipement.cible')?.dataset.id ?? '')";

    private static void PressOnFocus(IslandScene scene, string key, bool shift = false) =>
        scene.Script("document.activeElement.dispatchEvent(new KeyboardEvent('keydown', { key: '" + key + "', shiftKey: " + (shift ? "true" : "false") + ", bubbles: true, cancelable: true }))");

    /// <summary>Un plan d'étage foncé : un fond sombre, des murs clairs.</summary>
    private static string PlanFonce() =>
        "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"1200\" height=\"560\" viewBox=\"0 0 1200 560\"><rect width=\"1200\" height=\"560\" fill=\"#14181f\"/>"
        + "<g fill=\"none\" stroke=\"#c8ccd4\" stroke-width=\"10\"><rect x=\"10\" y=\"10\" width=\"1180\" height=\"540\"/><path d=\"M10 230H1190M400 10V230M800 10V230\"/></g></svg>";

    [EngineTest]
    [DataRow(ThemeKind.Light, 1280d)]
    [DataRow(ThemeKind.Dark, 1280d)]
    [DataRow(ThemeKind.Dark, 470d)]
    public void The_target_of_a_relation_lights_up_and_tab_goes_from_one_target_to_the_next(ThemeKind theme, double width)
    {
        using var scene = new IslandScene(BatimentB, theme: theme);
        var suffix = $"{(theme == ThemeKind.Dark ? "sombre" : "clair")}-{width.ToString(CultureInfo.InvariantCulture)}";
        if (width < 600)
        {
            scene.Page.Height = 540;
            Narrow(scene);
        }
        OpenEditor(scene);
        var id = scene.Schemas.Schemas().Value.Single().Id;

        // « Relation », une dépendance ; le départ désigné au clavier. Rien n'est encore une cible.
        scene.Script("document.querySelector('nav.outils [data-outil=relation]').click()");
        scene.WaitFor("document.querySelector('.menu-relations') !== null");
        scene.Script("document.querySelector('.menu-relations [data-relation=dependance]').click()");
        ChooseOnPlan(scene, "d_sw");
        scene.WaitFor("document.querySelector('svg.canevas g.equipement.depart')?.dataset.id === 'd_sw'");
        Assert.AreEqual(string.Empty, TextOf(scene, Target));
        Assert.AreEqual(0, Count(scene, "svg.canevas .accroche-du-fil"));
        StringAssert.Contains(TextOf(scene, "document.querySelector('.consigne-outil').textContent"), "Relation depuis SW-B : cliquez l'autre équipement, ou Tab puis Entrée.", StringComparison.Ordinal);

        // Tab : la première cible dans l'ordre de lecture prend le halo et la main ; le fil s'accroche à son bord.
        PressOnFocus(scene, "Tab");
        scene.WaitFor(Target + " === 'd_ap1'");
        Assert.AreEqual("d_ap1", TextOf(scene, "document.activeElement.dataset.id"));
        StringAssert.StartsWith(TextOf(scene, "document.querySelector('.editeur-topologie .annonce').textContent"), "Cible : AP-101. Entrée pose la relation", StringComparison.Ordinal);
        Assert.AreEqual("true", scene.Script("(() => { const fil = document.querySelector('svg.canevas line.fil.accroche'); const point = document.querySelector('svg.canevas .accroche-du-fil'); const pave = document.querySelector('svg.canevas g.equipement.cible .pave').getBBox(); const x = Number(fil.getAttribute('x2')); const y = Number(fil.getAttribute('y2')); return point !== null && Number(point.getAttribute('cx')) === x && x >= pave.x - 1 && x <= pave.x + pave.width + 1 && y >= pave.y - 1 && y <= pave.y + pave.height + 1; })()"), "Le fil finit au bord de la cible.");
        // Le halo a la couleur d'accent, pas celle du départ.
        Assert.AreEqual("true", scene.Script("(() => { const s = (q) => getComputedStyle(document.querySelector(q)).stroke; const accent = getComputedStyle(document.querySelector('svg.canevas line.fil')).stroke; return s('svg.canevas g.equipement.cible .pave') === accent; })()"));
        PressOnFocus(scene, "Tab");
        scene.WaitFor(Target + " === 'd_ap2'");
        Settle(scene);
        scene.Picture($"schemas-relation-cible-{suffix}");
        PressOnFocus(scene, "Tab", shift: true);
        scene.WaitFor(Target + " === 'd_ap1'");
        // Le départ n'est jamais une cible : un tour complet ne le rend pas.
        var tour = Count(scene, "svg.canevas g.equipement") - 1;
        var vues = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < tour; i++)
        {
            vues.Add(TextOf(scene, Target));
            PressOnFocus(scene, "Tab");
            scene.WaitFor(Target + " !== " + System.Text.Json.JsonSerializer.Serialize(vues.Last()));
        }
        Assert.AreEqual(tour, vues.Count);
        Assert.IsFalse(vues.Contains("d_sw"));
        Assert.AreEqual("d_ap1", TextOf(scene, Target), "Le tour revient à la première.");

        // Le pointeur reprend la main dès qu'il bouge : la cible est ce qu'il survole, et rien hors d'un équipement.
        scene.Script("(() => { const svg = document.querySelector('svg.canevas'); const r = document.querySelector('svg.canevas g.equipement[data-id=d_rt] .pave').getBoundingClientRect(); for (const d of [3, 0]) svg.dispatchEvent(new PointerEvent('pointermove', { clientX: r.x + r.width / 2 + d, clientY: r.y + r.height / 2, bubbles: true })); })()");
        scene.WaitFor(Target + " === 'd_rt'");
        scene.Script("(() => { const svg = document.querySelector('svg.canevas'); const r = svg.getBoundingClientRect(); svg.dispatchEvent(new PointerEvent('pointermove', { clientX: r.x + 4, clientY: r.y + 4, bubbles: true })); })()");
        scene.WaitFor(Target + " === ''");
        Assert.AreEqual(0, Count(scene, "svg.canevas .accroche-du-fil"));

        // Tab, puis Entrée : la relation est posée sur la cible, l'outil rendu.
        PressOnFocus(scene, "Tab");
        scene.WaitFor(Target + " !== ''");
        var cible = TextOf(scene, Target);
        PressOnFocus(scene, "Enter");
        scene.WaitFor("document.querySelector('svg.canevas g.equipement.depart') === null && document.querySelector('.editeur-topologie .annonce')?.textContent.includes('relation tracée de SW-B')");
        Assert.AreEqual(string.Empty, TextOf(scene, Target));
        scene.Script("document.querySelector('.editeur-topologie').dispatchEvent(new KeyboardEvent('keydown', { key: 's', ctrlKey: true, bubbles: true }))");
        UiThread.Until(() => scene.Schemas.Read(id).Value.Text.Contains("\"relations\"", StringComparison.Ordinal) && JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!["relations"]!.AsArray().Count == 1, TimeSpan.FromSeconds(20));
        var relation = JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!["relations"]!.AsArray().Single()!;
        Assert.AreEqual(("dependance", "d_sw", cible), (relation["genre"]!.GetValue<string>(), relation["de"]!.GetValue<string>(), relation["vers"]!.GetValue<string>()));
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "Pas de défilement de côté.");
    }

    [EngineTest]
    [DataRow(ThemeKind.Light, 1280d)]
    [DataRow(ThemeKind.Dark, 1280d)]
    [DataRow(ThemeKind.Dark, 470d)]
    public void A_dark_floor_plan_lands_at_half_opacity_and_its_lock_is_a_button_of_the_panel(ThemeKind theme, double width)
    {
        using var scene = new IslandScene(BatimentB, theme: theme);
        var suffix = $"{(theme == ThemeKind.Dark ? "sombre" : "clair")}-{width.ToString(CultureInfo.InvariantCulture)}";
        var plan = scene.Outside("Plan de nuit.svg");
        File.WriteAllText(plan, PlanFonce());
        ((SchemasPageViewModel)scene.Page.DataContext).PickImageFile = () => plan;
        if (width < 600)
        {
            scene.Page.Height = 540;
            Narrow(scene);
        }
        OpenEditor(scene);
        var id = scene.Schemas.Schemas().Value.Single().Id;

        // Un plan foncé mangerait les câbles à 85 % : il se pose à 50 %.
        scene.Script(width < 600 ? "document.querySelector('.ancre.plus > button').click()" : "document.querySelector('nav.outils [data-outil=texte]').click()");
        scene.WaitFor("document.querySelector('nav.outils [data-outil=image], nav.outils [data-menu=image]') !== null");
        scene.Script("document.querySelector(" + (width < 600 ? "'nav.outils [data-menu=image]'" : "'nav.outils [data-outil=image]'") + ").click()");
        scene.WaitFor("document.querySelector('svg.canevas g.image-fond image') !== null");
        StringAssert.Contains(TextOf(scene, "document.querySelector('.editeur-topologie .annonce').textContent"), "Image posée en fond, à 50 % : sous tout, verrouillée (Alt+clic la choisit, le volet la déverrouille).", StringComparison.Ordinal);
        Assert.AreEqual("0.5", TextOf(scene, "document.querySelector('svg.canevas g.image-fond image').getAttribute('opacity')"));

        // Verrouillée : les clics la traversent, pas de poignée ; le volet le dit, son bouton est enfoncé.
        const string fond = "document.querySelector('svg.canevas g.image-fond')";
        const string verrou = "document.querySelector('.panneau .image button.verrou')";
        scene.WaitFor(verrou + " !== null");
        Assert.AreEqual("none|0|false", TextOf(scene, "getComputedStyle(" + fond + ").pointerEvents + '|' + document.querySelectorAll('svg.canevas .poignee-taille').length + '|' + " + fond + ".classList.contains('libre')"));
        Assert.AreEqual("true|ferme|Fond verrouillé", TextOf(scene, verrou + ".getAttribute('aria-pressed') + '|' + " + verrou + ".dataset.verrou + '|' + " + verrou + ".textContent.trim()"));
        StringAssert.StartsWith(TextOf(scene, "document.querySelector('.panneau .image button.verrou + .aide').textContent.trim()"), "Verrouillée : les clics la traversent, elle ne se déplace pas.", StringComparison.Ordinal);
        Assert.AreEqual("Image de fond · 50 % · verrouillée", TextOf(scene, "document.querySelector('svg.canevas .pastille-fond text').textContent"));
        var place = TextOf(scene, "(() => { const i = document.querySelector('svg.canevas g.image-fond image'); return i.getAttribute('x') + ',' + i.getAttribute('y'); })()");
        // Choisie, elle ne bouge pas aux flèches.
        scene.Script("document.querySelector('svg.canevas').focus()");
        scene.Script("document.querySelector('dialog.editeur-topologie').dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true, cancelable: true }))");
        Settle(scene);
        Assert.AreEqual(place, TextOf(scene, "(() => { const i = document.querySelector('svg.canevas g.image-fond image'); return i.getAttribute('x') + ',' + i.getAttribute('y'); })()"));
        if (width > 600)
        {
            scene.Picture($"schemas-image-verrouillee-{suffix}");
        }

        // Déverrouillée : elle se saisit, huit poignées, les flèches la déplacent ; elle reste sous tout.
        scene.Script(verrou + ".click()");
        scene.WaitFor(fond + ".classList.contains('libre')");
        Assert.AreEqual("false|ouvert|Fond déverrouillé", TextOf(scene, verrou + ".getAttribute('aria-pressed') + '|' + " + verrou + ".dataset.verrou + '|' + " + verrou + ".textContent.trim()"));
        Assert.AreEqual("true", scene.Script("getComputedStyle(" + fond + ").pointerEvents !== 'none' && document.querySelector('svg.canevas g.image-fond .prise-objet') !== null && document.querySelectorAll('svg.canevas .poignee-taille').length === 8"));
        Assert.AreEqual("Image de fond · 50 %", TextOf(scene, "document.querySelector('svg.canevas .pastille-fond text').textContent"));
        Assert.AreEqual("true", scene.Script("(() => { const equipement = document.querySelector('svg.canevas g.equipement'); return (" + fond + ".compareDocumentPosition(equipement) & Node.DOCUMENT_POSITION_FOLLOWING) !== 0; })()"), "Toujours sous tout.");
        scene.Script("document.querySelector('svg.canevas').focus()");
        scene.Script("document.querySelector('dialog.editeur-topologie').dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true, cancelable: true }))");
        scene.WaitFor("(() => { const i = document.querySelector('svg.canevas g.image-fond image'); return i.getAttribute('x') + ',' + i.getAttribute('y'); })() !== " + System.Text.Json.JsonSerializer.Serialize(place));
        Settle(scene);
        scene.Picture($"schemas-image-deverrouillee-{suffix}");
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "Pas de défilement de côté.");

        // Le verrou ouvert s'écrit ; refermé, il ne s'écrit plus.
        scene.Script("document.querySelector('.editeur-topologie').dispatchEvent(new KeyboardEvent('keydown', { key: 's', ctrlKey: true, bubbles: true }))");
        UiThread.Until(() => scene.Schemas.Read(id).Value.Text.Contains("\"libre\"", StringComparison.Ordinal), TimeSpan.FromSeconds(20));
        var image = JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!["annotations"]!.AsArray().Single(n => n!["forme"]?.GetValue<string>() == "image")!;
        Assert.AreEqual((true, true, 0.5), (image["fond"]!.GetValue<bool>(), image["libre"]!.GetValue<bool>(), image["opacite"]!.GetValue<double>()));
        scene.Script(verrou + ".click()");
        scene.WaitFor("!" + fond + ".classList.contains('libre')");
        Assert.AreEqual(0, Count(scene, "svg.canevas .poignee-taille"));
        scene.Script("document.querySelector('.editeur-topologie').dispatchEvent(new KeyboardEvent('keydown', { key: 's', ctrlKey: true, bubbles: true }))");
        UiThread.Until(() => !scene.Schemas.Read(id).Value.Text.Contains("\"libre\"", StringComparison.Ordinal), TimeSpan.FromSeconds(20));
    }
}
