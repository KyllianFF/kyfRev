using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

// Zones en badge, notes en encarts, renommer sur le plan, « Réorganiser » qui glisse (57B, 57C).
public sealed partial class SchemasPageTests
{
    /// <summary>La salle des serveurs, avec une zone nommée et trois notes : une d'avant (sans genre), une « Attention », une « Routage » repliée.</summary>
    private static string SalleAnnotee()
    {
        var schema = JsonNode.Parse(SalleServeursEmmelee())!.AsObject();
        schema["annotations"] = new JsonArray(
            new JsonObject { ["id"] = "z_1", ["texte"] = "Baie A", ["forme"] = "rectangle", ["couleur"] = "#2563eb", ["position"] = new JsonObject { ["x"] = -420, ["y"] = -60 }, ["largeur"] = 300, ["hauteur"] = 220 },
            new JsonObject { ["id"] = "n_1", ["texte"] = "Sauvegarde chaque nuit vers le NAS", ["position"] = new JsonObject { ["x"] = -420, ["y"] = 220 } },
            new JsonObject { ["id"] = "n_2", ["texte"] = "Un seul lien vers Internet", ["genre"] = "attention", ["position"] = new JsonObject { ["x"] = -420, ["y"] = 300 } },
            new JsonObject { ["id"] = "n_3", ["texte"] = "Route par défaut vers RTR-01", ["genre"] = "routage", ["replie"] = true, ["position"] = new JsonObject { ["x"] = -420, ["y"] = 380 } });
        return schema.ToJsonString();
    }

    [EngineTest]
    [DataRow(ThemeKind.Light, 1300)]
    [DataRow(ThemeKind.Dark, 1300)]
    [DataRow(ThemeKind.Slate, 1300)]
    [DataRow(ThemeKind.Dark, 470)]
    public void Zones_wear_a_badge_and_notes_are_callouts_that_fold(ThemeKind theme, int width)
    {
        using var scene = new IslandScene(SalleAnnotee(), theme: theme);
        if (width < 600)
        {
            scene.Page.Height = 540;
            Narrow(scene);
        }

        var id = OpenInAdvancedMode(scene);
        JsonNode Saved() => JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!;
        JsonNode Note(string noteId) => Saved()["annotations"]!.AsArray().Single(n => n!["id"]!.GetValue<string>() == noteId)!;
        scene.WaitFor("document.querySelector('svg.canevas [data-id=n_3]') !== null");

        // La zone : un badge sur la bordure (deux rectangles, le second porte le nom), un fond à 5 %.
        Assert.AreEqual("0.05", TextOf(scene, "document.querySelector('[data-id=z_1] rect').getAttribute('fill-opacity')"));
        Assert.AreEqual("true", scene.Script("(() => { const [zone, badge] = document.querySelectorAll('[data-id=z_1] rect'); return Number(badge.getAttribute('y')) < Number(zone.getAttribute('y')) && Number(badge.getAttribute('y')) + Number(badge.getAttribute('height')) > Number(zone.getAttribute('y')); })()"));
        // Les notes : celle d'avant est une « Info » ; les autres ont leur titre ; la repliée n'est qu'une pastille.
        Assert.AreEqual("INFO", TextOf(scene, "document.querySelector('[data-id=n_1] text').textContent"));
        Assert.AreEqual("ATTENTION", TextOf(scene, "document.querySelector('[data-id=n_2] text').textContent"));
        Assert.AreEqual("1", TextOf(scene, "String(document.querySelectorAll('[data-id=n_3] > circle').length)"));
        Assert.AreEqual("none", TextOf(scene, "getComputedStyle(document.querySelector('[data-id=n_3] .note-depliee')).display"));
        Settle(scene);
        scene.Picture($"schemas-encarts-{ThemeName(theme)}-{width}");

        // Un clic sur la barre replie ; un clic sur la pastille rouvre. La clé n'est écrite que repliée.
        const string clickBar = "(() => { const b = document.querySelector('[data-id={0}] .prise-barre'); b.dispatchEvent(new PointerEvent('pointerdown', { bubbles: false })); b.dispatchEvent(new MouseEvent('click', { bubbles: true })); })()";
        scene.Script(clickBar.Replace("{0}", "n_2", StringComparison.Ordinal));
        UiThread.Until(() => Note("n_2")["replie"]?.GetValue<bool>() == true);
        scene.WaitFor("document.querySelector('[data-id=n_2] > circle') !== null");
        scene.Script(clickBar.Replace("{0}", "n_3", StringComparison.Ordinal));
        UiThread.Until(() => Note("n_3")["replie"] is null);
        Assert.AreEqual("routage", Note("n_3")["genre"]!.GetValue<string>());
        Assert.IsNull(Note("n_1")["genre"]);

        // Le tiroir : le genre se choisit, « Info » retire la clé.
        ChooseOnPlan(scene, "n_3");
        scene.WaitFor("document.querySelector('[data-champ=genre-note]') !== null");
        Assert.AreEqual("routage", TextOf(scene, "document.querySelector('[data-champ=genre-note]').value"));
        scene.Script("(() => { const s = document.querySelector('[data-champ=genre-note]'); s.value = 'info'; s.dispatchEvent(new Event('change', { bubbles: true })); })()");
        UiThread.Until(() => Note("n_3")["genre"] is null);
        scene.WaitFor("document.querySelector('[data-id=n_3] text').textContent === 'INFO'");
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Slate)]
    public void A_device_is_renamed_where_its_name_is_written(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleServeursEmmelee(), theme: theme);
        var id = OpenInAdvancedMode(scene);
        string[] Names() => [.. JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!["equipements"]!.AsArray().Select(e => e!["nom"]!.GetValue<string>())];
        var before = Names();
        scene.WaitFor("document.querySelectorAll('svg.canevas .equipement').length > 3");
        const string field = "document.querySelector('input.nom-en-place')";
        const string type = "(() => { const c = document.querySelector('input.nom-en-place'); c.value = '{0}'; c.dispatchEvent(new Event('input', { bubbles: true })); c.dispatchEvent(new KeyboardEvent('keydown', { key: '{1}', bubbles: true, cancelable: true })); })()";
        string Type(string value, string key) => type.Replace("{0}", value, StringComparison.Ordinal).Replace("{1}", key, StringComparison.Ordinal);

        // Double-clic : le champ s'ouvre sur le nom, à sa place.
        scene.Script("document.querySelectorAll('svg.canevas .equipement')[0].dispatchEvent(new MouseEvent('dblclick', { bubbles: true }))");
        scene.WaitFor(field + " !== null && document.activeElement === " + field);
        Assert.AreEqual(before[0], TextOf(scene, field + ".value"));
        Assert.AreEqual("hidden", TextOf(scene, "getComputedStyle(document.querySelectorAll('svg.canevas .equipement')[0].querySelector('.nom')).visibility"));
        Settle(scene);
        scene.Picture($"schemas-renommer-sur-le-plan-{ThemeName(theme)}");

        // Un nom vide est refusé : le champ reste, rien n'est écrit.
        scene.Script(Type("", "Enter"));
        scene.WaitFor("document.querySelector('.annonce')?.textContent.includes('doit avoir un nom')");
        Assert.AreEqual("true", scene.Script(field + " !== null"));
        // Tab pose le nom et ouvre le suivant ; Entrée pose le second ; Échap, sur un troisième, ne change rien.
        scene.Script(Type("CŒUR-A", "Tab"));
        UiThread.Until(() => Names()[0] == "CŒUR-A");
        scene.WaitFor(field + " !== null && " + field + ".value === " + System.Text.Json.JsonSerializer.Serialize(before[1]));
        scene.Script(Type("CŒUR-B", "Enter"));
        UiThread.Until(() => Names()[1] == "CŒUR-B");
        scene.WaitFor(field + " === null");
        // F2 sur l'équipement choisi : il a gardé la main après la saisie.
        scene.WaitFor("document.activeElement?.classList.contains('equipement') === true");
        scene.Script("document.activeElement.dispatchEvent(new KeyboardEvent('keydown', { key: 'F2', bubbles: true, cancelable: true }))");
        scene.WaitFor(field + " !== null && " + field + ".value === 'CŒUR-B'");
        scene.Script(Type("Perdu", "Escape"));
        scene.WaitFor(field + " === null");
        // Après un clic, c'est le plan qui a la main : F2 y renomme l'équipement choisi.
        scene.Script("document.querySelector('svg.canevas').focus(); document.querySelector('svg.canevas').dispatchEvent(new KeyboardEvent('keydown', { key: 'F2', bubbles: true, cancelable: true }))");
        scene.WaitFor(field + " !== null && " + field + ".value === 'CŒUR-B'");
        scene.Script(Type("Perdu", "Escape"));
        scene.WaitFor(field + " === null");
        before[0] = "CŒUR-A";
        before[1] = "CŒUR-B";
        CollectionAssert.AreEqual(before, Names());
    }

    [EngineTest]
    [DataRow(false)]
    [DataRow(true)]
    public void Reorganise_slides_the_devices_to_their_place_unless_motion_is_reduced(bool reduced)
    {
        using var scene = new IslandScene(SalleServeursEmmelee(), theme: ThemeKind.Light);
        scene.SetReducedMotion(reduced);
        var id = OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas .equipement').length > 3");

        // Le glissement dure 220 ms : un moteur lent n'y place parfois aucune image, et l'essai ne voyait que les deux bouts.
        // L'horloge de la page avance ici dix fois moins vite ; les images gardent leur cadence, il en tombe toujours dedans.
        scene.Script("(() => { const now = performance.now.bind(performance), image = window.requestAnimationFrame.bind(window), depart = now(), ralentie = (t) => depart + (t - depart) / 10; performance.now = () => ralentie(now()); window.requestAnimationFrame = (f) => image((t) => f(ralentie(t))); })()");
        // Les places du premier équipement, relevées à chaque image.
        scene.Script("window.__places = new Set(); (function releve() { const n = document.querySelector('svg.canevas .equipement .nom'); if (n) window.__places.add(n.getAttribute('x') + ',' + n.getAttribute('y')); window.__releve = requestAnimationFrame(releve); })()");
        var before = scene.Schemas.Read(id).Value.Text;
        scene.Script("document.querySelector('[data-outil=reorganiser]').click()");
        scene.WaitFor("document.querySelector('.menu-reorganiser [data-disposition=conseillee]') !== null");
        scene.Script("document.querySelector('.menu-reorganiser [data-disposition=conseillee]').click()");
        UiThread.Until(() => scene.Schemas.Read(id).Value.Text != before, TimeSpan.FromSeconds(20));
        // Le plan finit à la place écrite.
        var first = JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!["equipements"]![0]!["position"]!["x"]!.GetValue<double>();
        scene.WaitFor("Math.abs(Number(document.querySelector('svg.canevas .equipement .nom').getAttribute('x')) - " + first.ToString(System.Globalization.CultureInfo.InvariantCulture) + ") < 0.01");
        scene.WaitFor("(window.__stable = (window.__stable ?? 0) + 1) > 20");
        var places = int.Parse(scene.Script("cancelAnimationFrame(window.__releve), window.__places.size"), System.Globalization.CultureInfo.InvariantCulture);
        if (reduced)
        {
            Assert.AreEqual(2, places, "en animations réduites : la place d'avant, puis la nouvelle, rien entre les deux");
        }
        else
        {
            Assert.IsGreaterThan(2, places, "le plan passe par des places intermédiaires");
        }
    }
}
