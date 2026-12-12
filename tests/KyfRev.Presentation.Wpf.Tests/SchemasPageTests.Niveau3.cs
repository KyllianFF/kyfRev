using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

// La vérification de niveau 3 (rangée 52C) : les adresses déjà saisies parlent dans la revue, sur le plan et dans le plan IP.
public sealed partial class SchemasPageTests
{
    /// <summary>
    /// La salle des serveurs, adressée avec trois fautes : un câble entre deux sous-réseaux (RTR-01 et SwitchTST01), une
    /// adresse en double (les deux serveurs physiques) et un masque à part (ESXi 1).
    /// </summary>
    private static string SalleMalAdressee()
    {
        var schema = JsonNode.Parse(SalleServeursEmmelee())!.AsObject();
        var addresses = new Dictionary<string, (string Address, int Prefix)>(StringComparer.Ordinal)
        {
            ["rout_2"] = ("10.2.7.254", 24),
            ["c1_1"] = ("10.3.1.2", 24),
            ["rout_3"] = ("10.2.7.253", 24),
            ["c2_1"] = ("10.2.7.1", 24),
            ["sp1_1"] = ("10.2.7.10", 24),
            ["sp2_1"] = ("10.2.7.10", 24),
            ["esxi_1"] = ("10.2.7.21", 25),
        };
        foreach (var port in schema["equipements"]!.AsArray().SelectMany(e => e!["interfaces"]!.AsArray()))
        {
            if (addresses.TryGetValue(port!["id"]!.GetValue<string>(), out var a))
            {
                port["adresses"] = new JsonArray(new JsonObject { ["adresse"] = a.Address, ["prefixe"] = a.Prefix });
            }
        }

        return schema.ToJsonString();
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void Addresses_already_typed_speak_in_the_review_on_the_plan_and_in_the_address_plan(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleMalAdressee(), theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        var id = OpenInAdvancedMode(scene);
        JsonNode Saved() => JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!;
        string AddressOf(string port) => Saved()["equipements"]!.AsArray().SelectMany(e => e!["interfaces"]!.AsArray()).Single(i => i!["id"]!.GetValue<string>() == port)!["adresses"]![0]!["adresse"]!.GetValue<string>();
        int Pairs() => Saved()["relations"] is JsonArray relations ? relations.Count(r => r!["genre"]!.GetValue<string>() == "haute-disponibilite") : 0;
        const string card = "[...document.querySelectorAll('[data-revue] ol.points li[data-cle]')].find((li) => li.querySelector('.texte').textContent.includes(";
        string CardOf(string title) => card + System.Text.Json.JsonSerializer.Serialize(title) + "))";

        // Le plan IP : la ligne d'une adresse en cause prend la couleur d'alerte, et dit pourquoi.
        scene.Script("[...document.querySelectorAll('button.outil')].find((b) => b.textContent.trim() === 'Plan IP').click()");
        scene.WaitFor("document.querySelector('dialog.plan-ip tr[data-faute]') !== null");
        Assert.AreEqual(
            "autre sous-réseau que son lien|autre sous-réseau que son lien|masque différent",
            TextOf(scene, "[...document.querySelectorAll('dialog.plan-ip tr[data-faute]')].map((r) => r.dataset.faute).sort().join('|')"));
        Assert.AreEqual(2, Count(scene, "dialog.plan-ip tr.doublon:not([data-faute])"), "les deux lignes de l'adresse en double");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-niveau3-plan-ip-{suffix}");
        scene.Script("document.querySelector('dialog.plan-ip button[aria-label=Fermer]').click()");
        scene.WaitFor("document.querySelector('dialog.plan-ip') === null");

        // La revue : trois points, chacun avec la correction qu'il calcule.
        scene.Script("document.querySelector('[data-outil=revue]').click()");
        scene.WaitFor(CardOf("Un lien, deux sous-réseaux") + " !== undefined");
        Assert.AreEqual("Passer SwitchTST01 en 10.2.7.2", TextOf(scene, CardOf("Un lien, deux sous-réseaux") + ".querySelector('[data-geste=corriger-direct]').textContent"));
        Assert.AreEqual("Donner 10.2.7.11 à Serveur Maquette 2", TextOf(scene, CardOf("Adresse 10.2.7.10") + ".querySelector('[data-geste=corriger-direct]').textContent"));
        Assert.AreEqual("Passer ESXi 1 en /24", TextOf(scene, CardOf("masque /25") + ".querySelector('[data-geste=corriger-direct]').textContent"));
        Assert.AreEqual("C'est une adresse virtuelle", TextOf(scene, CardOf("Adresse 10.2.7.10") + ".querySelector('[data-geste=adresse-virtuelle]').textContent"));
        Assert.AreEqual("0", scene.Script(CardOf("masque /25") + ".querySelectorAll('[data-geste=adresse-virtuelle]').length"));

        // Sur le plan : l'adresse en cause sous chaque équipement, le câble fautif épaissi.
        scene.WaitFor("document.querySelectorAll('svg.canevas text.adresse.fautive').length === 5");
        Assert.AreEqual(
            "10.2.7.10/24|10.2.7.10/24|10.2.7.21/25|10.2.7.254/24|10.3.1.2/24",
            TextOf(scene, "[...document.querySelectorAll('svg.canevas text.adresse.fautive')].map((t) => t.textContent).sort().join('|')"));
        Assert.AreEqual("l_2", TextOf(scene, "[...document.querySelectorAll('svg.canevas g.lien.alerte')].map((g) => g.dataset.id).join('|')"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-niveau3-{suffix}");

        // « C'est une adresse virtuelle » : une relation le dit, la règle se tait ; « Annuler » la ramène.
        scene.Script(CardOf("Adresse 10.2.7.10") + ".querySelector('[data-geste=adresse-virtuelle]').click()");
        UiThread.Until(() => Pairs() == 1, TimeSpan.FromSeconds(20));
        scene.WaitFor(CardOf("Adresse 10.2.7.10") + " === undefined");
        scene.Script("document.querySelector('.annonce [data-geste=annuler-annonce]').click()");
        UiThread.Until(() => Pairs() == 0, TimeSpan.FromSeconds(20));
        scene.WaitFor(CardOf("Adresse 10.2.7.10") + " !== undefined");

        // Les corrections calculent : le bout minoritaire rejoint l'autre réseau, le second serveur prend l'adresse libre.
        scene.Script(CardOf("Un lien, deux sous-réseaux") + ".querySelector('[data-geste=corriger-direct]').click()");
        UiThread.Until(() => AddressOf("c1_1") == "10.2.7.2", TimeSpan.FromSeconds(20));
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien.alerte').length === 0");
        scene.Script(CardOf("Adresse 10.2.7.10") + ".querySelector('[data-geste=corriger-direct]').click()");
        UiThread.Until(() => AddressOf("sp2_1") == "10.2.7.11", TimeSpan.FromSeconds(20));
        Assert.AreEqual("10.2.7.10", AddressOf("sp1_1"));
        scene.WaitFor("document.querySelectorAll('svg.canevas text.adresse.fautive').length === 1");

        // Fenêtre étroite : la carte en tiroir, sans défilement horizontal.
        Narrow(scene);
        scene.WaitFor("document.querySelectorAll('[data-revue] ol.points li[data-cle]').length === 1");
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "pas de défilement horizontal");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-niveau3-etroit-{suffix}");

        // La revue fermée, plus rien d'écrit sous les équipements.
        scene.Script("document.querySelector('[data-revue] .fermer').click()");
        scene.WaitFor("document.querySelector('[data-revue]') === null && document.querySelectorAll('svg.canevas text.adresse.fautive').length === 0");
    }
}
