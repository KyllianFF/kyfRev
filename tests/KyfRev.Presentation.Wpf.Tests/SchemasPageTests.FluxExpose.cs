using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

// Le flux exposé (rangée 52B) : un flux d'Internet vers l'intérieur, sans pare-feu ni DMZ, est un point critique.
public sealed partial class SchemasPageTests
{
    /// <summary>La salle des serveurs, avec un flux « HTTPS 443 » et un flux « SSH » d'Internet vers les serveurs physiques.</summary>
    private static string SalleExposee()
    {
        var schema = JsonNode.Parse(SalleServeursEmmelee())!.AsObject();
        static JsonObject Flow(string id, string to, string name) => new()
        {
            ["id"] = id,
            ["genre"] = "flux",
            ["de"] = "net",
            ["vers"] = to,
            ["nom"] = name,
            ["statut"] = "actif",
            ["proprietes"] = new JsonObject(),
            ["points"] = new JsonArray(),
        };
        schema["relations"] = new JsonArray(Flow("r_https", "sp1", "HTTPS 443"), Flow("r_ssh", "sp2", "SSH"));
        return schema.ToJsonString();
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_flow_from_the_internet_with_no_firewall_is_a_critical_point(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleExposee(), theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        var id = OpenInAdvancedMode(scene);
        var before = scene.Schemas.Read(id).Value.Text;
        JsonNode Saved() => JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!;
        const string card = "[...document.querySelectorAll('[data-revue] ol.points li[data-cle]')].find((li) => li.querySelector('.texte').textContent.includes(";
        string CardOf(string title) => card + System.Text.Json.JsonSerializer.Serialize(title) + "))";

        // Revue fermée : la pastille « ! » des deux points critiques est sur le plan (choix B1).
        scene.WaitFor("document.querySelectorAll('svg.canevas g.repere.critique').length === 2");
        Assert.AreEqual("!|!", TextOf(scene, "[...document.querySelectorAll('svg.canevas g.repere.critique text')].map((t) => t.textContent).join('|')"));
        Assert.AreEqual(0, Count(scene, "svg.canevas g.lien.chemin-critique"), "le chemin ne se trace que pendant la revue");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-flux-expose-ferme-{suffix}");

        // Un clic sur la pastille ouvre la revue sur sa carte, en tête et dans la couleur d'alerte.
        scene.Script("document.querySelector('svg.canevas g.repere[data-repere=sp1]').dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, button: 0 }))");
        scene.WaitFor(CardOf("Serveur Maquette 1 est joignable") + " !== undefined");
        scene.WaitFor("document.activeElement?.closest('li[data-cle]')?.querySelector('.texte').textContent.includes('Serveur Maquette 1 est joignable') === true");
        Assert.AreEqual(
            "Serveur Maquette 1 est joignable depuis Internet sans filtrage|Serveur Maquette 2 s'administre depuis Internet sans bastion ni VPN",
            TextOf(scene, "[...document.querySelectorAll('[data-revue] ol.points li.critique .texte')].map((t) => t.textContent).join('|')"));
        Assert.AreEqual("true|true", TextOf(scene, "[...document.querySelectorAll('[data-revue] ol.points li[data-cle]')].slice(0, 2).map((li) => li.classList.contains('critique')).join('|')"));
        Assert.AreEqual("Critique · Sécurité", TextOf(scene, CardOf("Serveur Maquette 1 est joignable") + ".querySelector('.famille').textContent"));
        StringAssert.Contains(TextOf(scene, CardOf("Serveur Maquette 1 est joignable") + ".querySelector('.detail').textContent"), "Chemin : Internet → RTR-01 → SwitchTST01 → Serveur Maquette 1.", StringComparison.Ordinal);
        Assert.AreEqual(
            "Un pare-feu en tête|Une DMZ derrière le pare-feu",
            TextOf(scene, "[..." + CardOf("Serveur Maquette 1 est joignable") + ".querySelectorAll('[data-geste=remede]')].map((b) => b.textContent).join('|')"));
        Assert.AreEqual("Passer par un bastion", TextOf(scene, CardOf("Serveur Maquette 2 s'administre") + ".querySelector('[data-geste=remede]').textContent"));

        // Sur le plan : les chemins en pointillés d'alerte, les cibles entourées, les pastilles numérotées.
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien.chemin-critique').length >= 3");
        Assert.AreEqual("sp1|sp2", TextOf(scene, "[...document.querySelectorAll('svg.canevas rect.cible-critique')].map((r) => r.dataset.cible).sort().join('|')"));
        Assert.AreEqual("1|2", TextOf(scene, "[...document.querySelectorAll('svg.canevas g.repere.critique text')].map((t) => t.textContent).sort().join('|')"));
        scene.Script("document.activeElement.blur()");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-flux-expose-{suffix}");

        // « Un pare-feu en tête » : la prévisualisation de la 51C, réduite à cet ajout ; rien n'est écrit.
        scene.Script(CardOf("Serveur Maquette 1 est joignable") + ".querySelector('[data-geste=remede]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-ajout=pare-feu]') !== null");
        Assert.AreEqual("pare-feu", TextOf(scene, "[...document.querySelectorAll('[data-revue] [data-ajout][data-etat=garde]')].map((c) => c.dataset.ajout).join('|')"));
        scene.WaitFor("document.querySelectorAll('svg.canevas .pave.apercu-ajout').length >= 1");
        Assert.AreEqual(before, scene.Schemas.Read(id).Value.Text, "la prévisualisation n'écrit rien");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-flux-expose-remede-{suffix}");
        scene.Script("document.querySelector('[data-revue] [data-geste=tout-appliquer-ajouts]').click()");
        UiThread.Until(() => Saved()["equipements"]!.AsArray().Any(e => e!["type"]!.GetValue<string>() == "pare-feu"), TimeSpan.FromSeconds(20));
        // Le pare-feu posé, le flux HTTPS n'est plus exposé ; l'accès SSH reste critique, pare-feu ou non.
        scene.Script("document.querySelector('[data-revue] [data-geste=revue]').click()");
        scene.WaitFor(CardOf("Serveur Maquette 2 s'administre") + " !== undefined");
        scene.WaitFor(CardOf("Serveur Maquette 1 est joignable") + " === undefined");

        // « Ignorer » garde le point ignoré pour ce schéma : plus de pastille, revue fermée comprise.
        ClickIn(scene, "[data-revue] li.critique", "Ignorer");
        UiThread.Until(() => Saved()["revueIgnores"] is JsonArray { Count: 1 }, TimeSpan.FromSeconds(20));
        scene.WaitFor("document.querySelectorAll('[data-revue] ol.points li.critique').length === 0");
        Narrow(scene);
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "pas de défilement horizontal");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-flux-expose-etroit-{suffix}");
        scene.Script("document.querySelector('[data-revue] .fermer').click()");
        scene.WaitFor("document.querySelector('[data-revue]') === null");
        Assert.AreEqual(0, Count(scene, "svg.canevas g.repere.critique"));
    }
}
