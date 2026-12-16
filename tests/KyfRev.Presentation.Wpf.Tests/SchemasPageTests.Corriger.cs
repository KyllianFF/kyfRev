using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

// Corriger en un clic (rangée 52A) : le bouton d'un point dit ce qu'il fait et le fait, la carte survolée entoure sur le
// plan ce dont elle parle, un numéro du plan ramène à sa carte, et l'annonce propose « Annuler ».
public sealed partial class SchemasPageTests
{
    /// <summary>La salle des serveurs, avec quatre câbles en fibre sur des ports cuivre et deux machines sans hôte déclaré.</summary>
    private static string SalleACorriger()
    {
        var schema = JsonNode.Parse(SalleServeursEmmelee())!.AsObject();
        foreach (var link in schema["liens"]!.AsArray())
        {
            if (link!["id"]!.GetValue<string>() is "l_5" or "l_7" or "l_9" or "l_11")
            {
                link["support"] = "fibre-multimode";
            }
        }

        var devices = schema["equipements"]!.AsArray();
        foreach (var (id, nom, x) in new[] { ("vm1", "VM 1", 1080.0), ("vm2", "VM 2", 1180.0) })
        {
            devices.Add(new JsonObject { ["id"] = id, ["type"] = "machine-virtuelle", ["nom"] = nom, ["position"] = new JsonObject { ["x"] = x, ["y"] = 620 }, ["interfaces"] = new JsonArray() });
        }

        return schema.ToJsonString();
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_review_point_says_what_its_button_does_and_does_it(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleACorriger(), theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        var id = OpenInAdvancedMode(scene);
        JsonNode Saved() => JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!;
        int Fibres() => Saved()["liens"]!.AsArray().Count(l => l!["support"]!.GetValue<string>() == "fibre-multimode");
        int Hostings() => Saved()["relations"] is JsonArray relations ? relations.Count(r => r!["genre"]!.GetValue<string>() == "hebergement") : 0;
        const string card = "[...document.querySelectorAll('[data-revue] ol.points li[data-cle]')].find((li) => li.querySelector('.texte').textContent.includes(";
        string CardOf(string title) => card + System.Text.Json.JsonSerializer.Serialize(title) + "))";

        scene.Script("document.querySelector('[data-outil=revue]').click()");
        scene.WaitFor(CardOf("4 liens") + " !== undefined");
        // Quatre câbles du même défaut tiennent en une carte, et son bouton dit ce qu'il fait.
        Assert.AreEqual("4 liens : support fibre multimode à passer en cuivre", TextOf(scene, CardOf("4 liens") + ".querySelector('.texte').textContent"));
        Assert.AreEqual("Passer les 4 en cuivre", TextOf(scene, CardOf("4 liens") + ".querySelector('[data-geste=corriger-direct]').textContent"));
        Assert.AreEqual("Les rattacher à ESXi 1", TextOf(scene, CardOf("2 machines") + ".querySelector('[data-geste=corriger-direct]').textContent"));
        Assert.AreEqual("0", scene.Script(CardOf("4 liens") + ".querySelectorAll('[data-geste=corriger]').length"), "rien à choisir : pas de « Modifier… »");
        // Un seul bouton plein dans le tiroir (56A) : la correction d'un point est un bouton à bordure fine.
        Assert.AreEqual("true", scene.Script(CardOf("4 liens") + ".querySelector('[data-geste=corriger-direct]').classList.contains('contour')"));
        Assert.AreEqual(0, Count(scene, "[data-revue] ol.points .bouton.principal"), "aucun bouton plein dans la liste des points");
        Assert.IsTrue(Count(scene, "[data-revue] .bouton.principal") <= 1, "un seul bouton plein dans le tiroir");

        // Le halo : la carte survolée entoure ses équipements, ou accentue ses câbles ; partie, plus rien.
        Assert.AreEqual(0, Count(scene, "svg.canevas .aura"));
        scene.Script(CardOf("2 machines") + ".dispatchEvent(new PointerEvent('pointerenter'))");
        scene.WaitFor("document.querySelectorAll('svg.canevas rect.aura').length === 2");
        Assert.AreEqual("vm1|vm2", TextOf(scene, "[...document.querySelectorAll('svg.canevas rect.aura')].map((r) => r.dataset.aura).join('|')"));
        scene.Script(CardOf("2 machines") + ".dispatchEvent(new PointerEvent('pointerleave'))");
        scene.WaitFor("document.querySelectorAll('svg.canevas rect.aura').length === 0");
        scene.Script(CardOf("4 liens") + ".dispatchEvent(new PointerEvent('pointerenter'))");
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien.halo').length === 4");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-corriger-halo-{suffix}");
        scene.Script(CardOf("4 liens") + ".dispatchEvent(new PointerEvent('pointerleave'))");
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien.halo').length === 0");
        // Au clavier aussi : la carte qui a le focus porte le halo.
        scene.Script(CardOf("2 machines") + ".querySelector('button').dispatchEvent(new FocusEvent('focusin', { bubbles: true }))");
        scene.WaitFor("document.querySelectorAll('svg.canevas rect.aura').length === 2");
        scene.Script(CardOf("2 machines") + ".querySelector('button').dispatchEvent(new FocusEvent('focusout', { bubbles: true }))");
        scene.WaitFor("document.querySelectorAll('svg.canevas rect.aura').length === 0");

        // Un numéro du plan ramène à sa carte.
        scene.Script("document.querySelector('svg.canevas g.repere[data-repere=vm1]').dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, button: 0 }))");
        scene.WaitFor("document.activeElement?.closest('li[data-cle]')?.querySelector('.texte').textContent.includes('2 machines') === true");
        scene.Script("document.activeElement.blur()");

        // Le bouton fait ce qu'il dit : les quatre câbles passent en cuivre, la carte se replie, l'annonce propose « Annuler ».
        Assert.AreEqual(4, Fibres());
        scene.Script(CardOf("4 liens") + ".querySelector('[data-geste=corriger-direct]').click()");
        UiThread.Until(() => Fibres() == 0, TimeSpan.FromSeconds(20));
        scene.WaitFor("document.querySelector('[data-revue] li[data-fait] .texte')?.textContent === '4 liens : support fibre multimode à passer en cuivre'");
        Assert.AreEqual("Corrigé", TextOf(scene, "document.querySelector('[data-revue] li[data-fait] .famille').textContent"));
        StringAssert.StartsWith(TextOf(scene, "document.querySelector('.annonce').textContent.trim()"), "4 liens passés en cuivre.", StringComparison.Ordinal);
        Assert.AreEqual("Annuler", TextOf(scene, "document.querySelector('.annonce [data-geste=annuler-annonce]').textContent"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-corriger-fait-{suffix}");
        scene.Script("document.querySelector('.annonce [data-geste=annuler-annonce]').click()");
        UiThread.Until(() => Fibres() == 4, TimeSpan.FromSeconds(20));
        scene.WaitFor("document.querySelector('[data-revue] li[data-fait]') === null && document.querySelector('.annonce') === null");
        scene.WaitFor(CardOf("4 liens") + " !== undefined");

        // Une correction qui ne change que des relations s'applique tout de suite ; un Ctrl+Z la défait.
        scene.Script(CardOf("2 machines") + ".querySelector('[data-geste=corriger-direct]').click()");
        UiThread.Until(() => Hostings() == 2, TimeSpan.FromSeconds(20));
        scene.WaitFor(CardOf("2 machines") + " === undefined");
        scene.Script("document.querySelector('button[aria-label=Annuler]').click()");
        UiThread.Until(() => Hostings() == 0, TimeSpan.FromSeconds(20));
        scene.WaitFor(CardOf("2 machines") + " !== undefined");

        // « Tout corriger… » : les deux corrections d'un geste, les deux cartes repliées.
        scene.Script("document.querySelector('[data-revue] [data-geste=tout-corriger]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-geste=tout-appliquer]') !== null");
        scene.Script("document.querySelector('[data-revue] [data-geste=tout-appliquer]').click()");
        UiThread.Until(() => Fibres() == 0 && Hostings() == 2, TimeSpan.FromSeconds(20));
        scene.WaitFor("document.querySelectorAll('[data-revue] li[data-fait]').length === 2");
        scene.Script("document.querySelector('.annonce [data-geste=annuler-annonce]').click()");
        UiThread.Until(() => Fibres() == 4 && Hostings() == 0, TimeSpan.FromSeconds(20));

        // Fenêtre étroite : une carte à la fois dans le tiroir, et son halo sur le plan sans survol.
        Narrow(scene);
        scene.WaitFor("document.querySelectorAll('[data-revue] ol.points li[data-cle]').length === 1");
        scene.WaitFor("document.querySelectorAll('svg.canevas .aura, svg.canevas g.lien.halo').length > 0");
        Assert.AreEqual(0, Count(scene, "[data-revue] li[data-fait]"));
        // Les flèches du tiroir passent d'une carte à l'autre, et le plan suit : le halo des machines se voit au-dessus.
        scene.Script("document.querySelector('[data-revue] .pas button:first-child').click()");
        scene.WaitFor("document.querySelector('[data-revue] .titre').textContent === 'Revue · 1 sur 3'");
        scene.Script("document.querySelector('[data-revue] .pas button:last-child').click()");
        scene.WaitFor("document.querySelector('[data-revue] .titre').textContent === 'Revue · 2 sur 3' && document.querySelectorAll('svg.canevas rect.aura').length === 2");
        scene.WaitFor("(() => { const r = document.querySelector('svg.canevas rect.aura').getBoundingClientRect(); return r.left >= 0 && r.right <= innerWidth && r.top >= 0 && r.bottom <= document.querySelector('[data-revue]').getBoundingClientRect().top; })()");
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "pas de défilement horizontal");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-corriger-etroit-{suffix}");
    }

    /// <summary>
    /// Les câbles dont parle la carte survolée ressortent : leur trait est plein, de la couleur principale et plus épais. Le halo
    /// du câble choisi, lui, reste un voile sous son trait ; les deux ne se mélangent pas, même sur un câble choisi et désigné.
    /// </summary>
    [EngineTest]
    [DataRow(ThemeKind.Light, "clair")]
    [DataRow(ThemeKind.Dark, "sombre")]
    [DataRow(ThemeKind.Slate, "ardoise")]
    public void The_links_a_review_card_points_at_stand_out(ThemeKind theme, string suffix)
    {
        using var scene = new IslandScene(SalleACorriger(), theme: theme);
        OpenInAdvancedMode(scene);
        scene.Script("document.querySelector('[data-outil=revue]').click()");
        const string card = "[...document.querySelectorAll('[data-revue] ol.points li[data-cle]')].find((li) => li.querySelector('.texte').textContent.includes('4 liens'))";
        const string links = "[...document.querySelectorAll('svg.canevas g.lien.halo')]";
        scene.WaitFor(card + " !== undefined");
        // Le volet ouvert couvre le bord du plan : « Tout voir » (0) le cadre à côté de lui, les quatre câbles en vue.
        PressOnPlan(scene, "0");
        LetThePlanRest(scene);
        var before = TextOf(scene, "getComputedStyle(document.querySelector('svg.canevas g.lien[data-id=l_5] > .trait')).strokeWidth");
        scene.Script(card + ".dispatchEvent(new PointerEvent('pointerenter'))");
        scene.WaitFor(links + ".length === 4");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-cables-designes-{suffix}");

        Assert.AreEqual("1", TextOf(scene, $"[...new Set({links}.flatMap((g) => [...g.querySelectorAll(':scope > .trait')]).map((t) => getComputedStyle(t).strokeOpacity))].join('|')"), "le trait d'un câble désigné est plein");
        Assert.AreEqual("1", TextOf(scene, $"[...new Set({links}.flatMap((g) => [...g.querySelectorAll(':scope > .trait')]).map((t) => getComputedStyle(t).opacity))].join('|')"));
        Assert.AreEqual("true", scene.Script("(() => { const p = document.createElement('i'); p.style.color = 'var(--principale)'; document.body.append(p); const voulue = getComputedStyle(p).color; p.remove(); return " + links + ".every((g) => getComputedStyle(g.querySelector(':scope > .trait')).stroke === voulue); })()"), "de la couleur principale");
        Assert.AreNotEqual(before, TextOf(scene, "getComputedStyle(document.querySelector('svg.canevas g.lien[data-id=l_5] > .trait')).strokeWidth"), "et plus épais");
        // Rien du voile ne passe à ses autres morceaux : ses bouts se prennent toujours, et leur contour est plein.
        Assert.AreEqual("1", TextOf(scene, $"[...new Set({links}.flatMap((g) => [...g.querySelectorAll('.pastille-bout')]).map((t) => getComputedStyle(t).strokeOpacity))].join('|')"));
        Assert.AreEqual("0", scene.Script($"{links}.filter((g) => getComputedStyle(g).pointerEvents === 'none').length"));

        // Choisi en plus d'être désigné : son voile est dessous, à part, et son trait reste plein.
        scene.Script("(() => { const g = document.querySelector('svg.canevas g.lien[data-id=l_5]'); g.focus(); g.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', code: 'Enter', bubbles: true, cancelable: true })); })()");
        scene.WaitFor("document.querySelector('svg.canevas g.lien.choisi[data-id=l_5]') !== null");
        scene.Script("[...document.querySelectorAll('[data-revue] ol.points li[data-cle]')].find((li) => li.querySelector('.texte').textContent.includes('4 liens'))?.dispatchEvent(new PointerEvent('pointerenter'))");
        scene.WaitFor("document.querySelector('svg.canevas g.lien.halo.choisi[data-id=l_5]') !== null");
        Assert.AreEqual("0.35|1", TextOf(scene, "(() => { const g = document.querySelector('svg.canevas g.lien[data-id=l_5]'); const voile = g.firstElementChild.tagName === 'title' ? g.children[1] : g.children[0]; return getComputedStyle(voile).strokeOpacity + '|' + getComputedStyle(g.querySelector(':scope > .trait')).strokeOpacity; })()"));

        // Un autre objet choisi sur le plan : le reste s'estompe autour de lui, pas ce que la carte désigne.
        scene.Script("(() => { const e = document.querySelector('svg.canevas g.equipement[data-id=net]'); e.focus(); e.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', code: 'Enter', bubbles: true, cancelable: true })); })()");
        scene.WaitFor("document.querySelector('svg.canevas.foyer g.equipement.choisi[data-id=net]') !== null && document.querySelector('svg.canevas g.lien.choisi') === null");
        // L'opacité telle qu'on la voit : celle de l'élément et de tout ce qui le porte.
        string Seen(string elements) => TextOf(scene, "[...new Set(" + elements + ".map((e) => { let o = 1; for (let p = e; p && p.tagName !== 'svg'; p = p.parentElement) o *= Number(getComputedStyle(p).opacity); return o.toFixed(2); }))].join('|')");
        scene.Script(card + ".dispatchEvent(new PointerEvent('pointerenter'))");
        scene.WaitFor(links + ".length === 4");
        scene.WaitFor("document.getAnimations().length === 0");
        LetThePlanRest(scene);
        scene.Picture($"schemas-cables-designes-autre-choisi-{suffix}");
        Assert.AreEqual("1.00", Seen(links + ".flatMap((g) => [...g.querySelectorAll(':scope > .trait')])"), "un câble désigné reste plein quand un autre objet est choisi");
        Assert.AreEqual("0.25", Seen("[...document.querySelectorAll('svg.canevas g.lien:not(.halo):not(.vif) > .trait')]"), "les autres s'estompent toujours");
        scene.Script(card + ".dispatchEvent(new PointerEvent('pointerleave'))");

        // Les équipements désignés aussi : leur dessin et leur nom, pas leur cadre seul.
        scene.Script(card.Replace("4 liens", "2 machines", StringComparison.Ordinal) + ".dispatchEvent(new PointerEvent('pointerenter'))");
        scene.WaitFor("document.querySelectorAll('svg.canevas rect.aura').length === 2");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-machines-designees-autre-choisi-{suffix}");
        Assert.AreEqual("1.00", Seen("[...document.querySelectorAll('svg.canevas g.equipement[data-id=vm1], svg.canevas g.equipement[data-id=vm2]')]"), "une machine désignée se lit comme les câbles désignés");
        Assert.AreEqual("0.25", Seen("[...document.querySelectorAll('svg.canevas g.equipement')].filter((e) => !['vm1', 'vm2'].includes(e.dataset.id) && !e.matches('.vif'))"));
    }

    /// <summary>La Revue en « Ardoise » (56A) : les corrections en bordure fine, « Appliquer » seul plein quand une correction est ouverte.</summary>
    [EngineTest]
    public void In_slate_the_review_keeps_a_single_filled_button()
    {
        using var scene = new IslandScene(SalleACorriger(), theme: ThemeKind.Slate);
        OpenInAdvancedMode(scene);
        scene.Script("document.querySelector('[data-outil=revue]').click()");
        scene.WaitFor("document.querySelectorAll('[data-revue] ol.points [data-geste=corriger-direct].contour').length >= 2");
        Assert.AreEqual(0, Count(scene, "[data-revue] ol.points .bouton.principal"));
        Assert.IsTrue(Count(scene, "[data-revue] .bouton.principal") <= 1);
        // La bordure est à la couleur principale du thème, pas à celle des autres boutons.
        Assert.AreEqual("true", scene.Script("(() => { const b = document.querySelector('[data-revue] ol.points .bouton.contour'); const m = document.querySelector('[data-revue] ol.points [data-geste=montrer]'); return getComputedStyle(b).borderTopColor !== getComputedStyle(m).borderTopColor; })()"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture("schemas-revue-neutre-ardoise");

        // « Tout corriger » demande un accord : c'est alors « Appliquer » le bouton plein.
        scene.Script("document.querySelector('[data-revue] [data-geste=tout-corriger]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-geste=tout-appliquer].principal') !== null");
        Assert.AreEqual(0, Count(scene, "[data-revue] ol.points .bouton.principal"));
        scene.Picture("schemas-revue-neutre-ardoise-accord");
    }
}
