using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Ce que le dessin ne dit pas (rangée 50), dans le vrai éditeur : l'usage d'un VLAN, la criticité d'un équipement, le menu
/// « Relation » en quatre groupes, le petit champ d'un flux de données et le bouton qui masque les flèches.
/// </summary>
public sealed partial class SchemasPageTests
{
    private static readonly string[] MoreMenuSections = ["Vues", "Câbles", "Étiquettes", "Édition", "Fichier"];
    private static readonly string[] FluxEnds = ["esxi", "sp2"];
    private static readonly (string Device, string Address)[] RoutedAddresses = [("rout", "10.0.20.1"), ("c1", "10.0.20.2"), ("c2", "10.0.20.3")];

    private static string SalleServeursAvecVlans()
    {
        var schema = JsonNode.Parse(SalleServeursEmmelee())!.AsObject();
        schema["vlans"] = new JsonArray(
            new JsonObject { ["id"] = "v_10", ["numero"] = 10, ["nom"] = "Postes", ["usage"] = "utilisateurs", ["sousReseaux"] = new JsonArray() },
            new JsonObject { ["id"] = "v_15", ["numero"] = 15, ["nom"] = "VoIP", ["sousReseaux"] = new JsonArray() },
            new JsonObject { ["id"] = "v_42", ["numero"] = 42, ["nom"] = "Divers", ["sousReseaux"] = new JsonArray() });
        return schema.ToJsonString();
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void Usages_criticality_and_the_three_service_relations_are_set_in_the_editor(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleServeursAvecVlans(), theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        var id = OpenInAdvancedMode(scene);
        JsonNode Saved() => JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!;
        string? UsageOf(string vlan) => Saved()["vlans"]!.AsArray().Single(v => v!["id"]!.GetValue<string>() == vlan)!["usage"]?.GetValue<string>();
        const string usages = "[...document.querySelectorAll('.vlans select.usage')].map((s) => s.dataset.usage + ':' + s.dataset.deduit).join('|')";

        // L'usage : choisi pour « Postes », déduit du nom pour « VoIP », rien pour « Divers ».
        scene.Script("[...document.querySelectorAll('.proprietes summary')].find((s) => s.textContent.includes('VLAN du schéma')).click()");
        scene.WaitFor("document.querySelectorAll('.vlans select.usage').length === 3");
        Assert.AreEqual("utilisateurs:non|voix:oui|:non", TextOf(scene, usages));
        Assert.AreEqual("Voix (déduit)", TextOf(scene, "document.querySelectorAll('.vlans select.usage')[1].selectedOptions[0].textContent"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-usages-vlan-{suffix}");
        scene.Script("(() => { const s = document.querySelectorAll('.vlans select.usage')[2]; s.value = 'gestion'; s.dispatchEvent(new Event('change', { bubbles: true })); })()");
        UiThread.Until(() => UsageOf("v_42") == "gestion", TimeSpan.FromSeconds(20));
        Assert.IsNull(UsageOf("v_15"), "Une valeur déduite ne s'écrit pas : elle reste à confirmer.");

        // La criticité : « Importante » déduite du type, « Critique » choisie.
        SelectDevice(scene, "sp1", "Serveur Maquette 1");
        scene.WaitFor("document.querySelector('[data-criticite]') !== null");
        Assert.AreEqual("importante", TextOf(scene, "document.querySelector('[data-criticite]').dataset.criticite"));
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-criticite] [data-deduit]').textContent"), "« Importante », déduite du type", StringComparison.Ordinal);
        scene.Script("document.querySelector('[data-criticite] button[data-valeur=critique]').click()");
        UiThread.Until(() => Saved()["equipements"]!.AsArray().Single(e => e!["id"]!.GetValue<string>() == "sp1")!["criticite"]?.GetValue<string>() == "critique", TimeSpan.FromSeconds(20));
        scene.WaitFor("document.querySelector('[data-criticite] [data-deduit]') === null");
        scene.Script("document.querySelector('[data-criticite]').scrollIntoView({ block: 'center' })");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-criticite-{suffix}");

        // Le menu « Relation » : treize genres, quatre groupes, trois filets.
        Assert.AreEqual("true", scene.Script("document.querySelector('[data-outil=flux]') === null"), "Sans flèche de services, pas de bouton.");
        scene.Script("document.querySelector('[data-outil=relation]').click()");
        scene.WaitFor("document.querySelector('.menu-relations') !== null");
        Assert.AreEqual("13|3", TextOf(scene, "document.querySelectorAll('.menu-relations [role=menuitem]').length + '|' + document.querySelectorAll('.menu-relations hr').length"));
        Assert.AreEqual("Hébergement et grappes|Réseau|Stockage et conteneurs|Services et flux", TextOf(scene, "[...document.querySelectorAll('.menu-relations .titre-menu')].map((t) => t.textContent.trim()).join('|')"));
        Assert.AreEqual("Dépendance applicative|Flux de données|Administration / Supervision|Authentification / Annuaire", TextOf(scene, "[...document.querySelectorAll('.menu-relations [role=menuitem]')].slice(-4).map((t) => t.textContent.trim()).join('|')"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-relations-menu-{suffix}");

        // Un flux tracé de l'hyperviseur au second serveur : son petit champ s'ouvre.
        scene.Script("document.querySelector('.menu-relations [data-relation=flux]').click()");
        foreach (var device in FluxEnds)
        {
            scene.Script("(() => { const e = document.querySelector('svg.canevas g.equipement[data-id=\"" + device + "\"]'); e.focus(); e.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', code: 'Enter', bubbles: true, cancelable: true })); })()");
        }

        scene.WaitFor("document.querySelector('[data-bulle-flux]') !== null");
        Assert.AreEqual("Sauvegarde|Réplication|Supervision|Synchronisation", TextOf(scene, "[...document.querySelectorAll('[data-bulle-flux] [data-nom]')].map((b) => b.textContent.trim()).join('|')"));
        scene.Script("document.querySelector('[data-bulle-flux] [data-nom=Sauvegarde]').click()");
        scene.Script("(() => { const d = document.querySelector('[data-bulle-flux] [data-champ=debit]'); d.value = '1000'; d.dispatchEvent(new Event('input', { bubbles: true })); })()");
        scene.WaitFor("document.querySelector('[data-bulle-flux] [data-champ=nom]').value === 'Sauvegarde'");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-flux-champ-{suffix}");
        scene.Script("document.querySelector('[data-bulle-flux] [data-geste=valider-flux]').click()");
        JsonNode? Flux() => Saved()["relations"]?.AsArray().SingleOrDefault(r => r!["genre"]!.GetValue<string>() == "flux");
        UiThread.Until(() => Flux()?["nom"]?.GetValue<string>() == "Sauvegarde" && Flux()?["debit"]?.GetValue<int>() == 1000, TimeSpan.FromSeconds(20));
        Assert.AreEqual(("esxi", "sp2"), (Flux()!["de"]!.GetValue<string>(), Flux()!["vers"]!.GetValue<string>()));
        scene.WaitFor("document.querySelector('[data-bulle-flux]') === null");
        const string onThePlan = "document.querySelector('svg.canevas').textContent.includes('Sauvegarde · 1 Gbit/s')";
        scene.WaitFor(onThePlan);

        // Dès qu'une flèche de services existe, un bouton de la barre d'outils les masque et les remontre.
        scene.WaitFor("document.querySelector('[data-outil=flux]')?.getAttribute('aria-pressed') === 'true'");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-flux-montres-{suffix}");
        scene.Script("document.querySelector('[data-outil=flux]').click()");
        scene.WaitFor("!" + onThePlan);
        scene.WaitFor("document.querySelector('[data-outil=flux]').getAttribute('aria-pressed') === 'false'");
        UiThread.Until(() => Saved()["affichage"]?["flux"]?.GetValue<bool>() == false, TimeSpan.FromSeconds(20));
        scene.Script("document.querySelector('[data-outil=flux]').click()");
        scene.WaitFor(onThePlan);
    }

    /// <summary>La salle serveurs, avec ce qui fait parler les règles : un seul annuaire, un flux entre deux réseaux que rien ne route.</summary>
    private static string SalleServeursAvecServices()
    {
        var schema = JsonNode.Parse(SalleServeursAvecVlans())!.AsObject();
        void Address(string device, string address)
        {
            var port = schema["equipements"]!.AsArray().Single(e => e!["id"]!.GetValue<string>() == device)!["interfaces"]!.AsArray()[11]!;
            port["adresses"] = new JsonArray(new JsonObject { ["adresse"] = address, ["prefixe"] = 24 });
        }

        JsonObject Relation(string id, string kind, string from, string to, string? name = null)
        {
            var relation = new JsonObject { ["id"] = id, ["genre"] = kind, ["de"] = from, ["vers"] = to, ["statut"] = "actif", ["points"] = new JsonArray(), ["proprietes"] = new JsonObject() };
            if (name is not null)
            {
                relation["nom"] = name;
            }

            return relation;
        }

        // Tout ce qui route ne connaît que le réseau des serveurs : la réplication vers 10.0.30.0/24 ne peut pas passer.
        foreach (var (device, address) in RoutedAddresses)
        {
            Address(device, address);
        }

        Address("esxi", "10.0.20.5");
        Address("sp2", "10.0.30.9");
        schema["relations"] = new JsonArray(
            Relation("r_auth1", "authentification", "sw1", "sp1"),
            Relation("r_auth2", "authentification", "sw2", "sp1"),
            Relation("r_flux", "flux", "esxi", "sp2", "Réplication"));
        return schema.ToJsonString();
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void The_review_reads_the_service_relations_frames_both_ends_of_a_flow_and_offers_a_second_directory(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleServeursAvecServices(), theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        OpenInAdvancedMode(scene);
        const string point = "[...document.querySelectorAll('[data-revue] li[data-point]')].find((li) => li.textContent.includes('{0}'))";
        var routing = string.Format(System.Globalization.CultureInfo.InvariantCulture, point, "sans routage entre ses deux réseaux");
        var directory = string.Format(System.Globalization.CultureInfo.InvariantCulture, point, "Un seul serveur d");
        const string inView = "(() => { const plan = document.querySelector('svg.canevas').getBoundingClientRect(); return ['esxi', 'sp2'].every((id) => { const r = document.querySelector('svg.canevas g.equipement[data-id=' + id + ']').getBoundingClientRect(); return r.left >= plan.left && r.right <= plan.right && r.top >= plan.top && r.bottom <= plan.bottom; }); })()";

        scene.Script("document.querySelector('[data-outil=revue]').click()");
        scene.WaitFor(routing + " !== undefined && " + directory + " !== undefined");
        StringAssert.Contains(TextOf(scene, routing + ".textContent.replace(/\\s+/g, ' ')"), "ESXi 1 (10.0.20.0/24) et Serveur Maquette 2 (10.0.30.0/24) ne sont pas dans le même réseau", StringComparison.Ordinal);
        StringAssert.Contains(TextOf(scene, directory + ".textContent.replace(/\\s+/g, ' ')"), "SW 1 et SW 2 dépendent de Serveur Maquette 1", StringComparison.Ordinal);

        // « Montrer » sur le flux sans routage : ses deux bouts cadrés et choisis, pas seulement le premier.
        var before = TextOf(scene, "document.querySelector('svg.canevas g.equipement[data-id=esxi]').getBoundingClientRect().width.toFixed(1)");
        scene.Script(routing + ".querySelector('[data-geste=montrer]').click()");
        scene.WaitFor("document.querySelector('svg.canevas g.equipement[data-id=esxi]').getBoundingClientRect().width.toFixed(1) !== '" + before + "'");
        scene.WaitFor(inView);
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-regles-montrer-{suffix}");

        // « Sécuriser… » sur l'annuaire unique : le niveau Standard propose le second serveur.
        scene.Script(directory + ".querySelector('[data-geste=securiser-point]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-niveau=standard]') !== null");
        scene.Script("document.querySelector('[data-revue] [data-niveau=standard]').click()");
        scene.WaitFor("document.querySelector('[data-revue] li[data-ajout=annuaire-double]') !== null");
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-revue] li[data-ajout=annuaire-double]').textContent"), "Un second serveur d'authentification", StringComparison.Ordinal);
        scene.Script("document.querySelector('[data-revue] li[data-ajout=annuaire-double]').scrollIntoView({ block: 'center' })");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-regles-securiser-{suffix}");
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void In_a_narrow_window_criticality_reads_whole_and_the_more_menu_has_section_titles(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleServeursAvecVlans(), theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        OpenInAdvancedMode(scene);
        Narrow(scene);

        // La criticité : trois mots entiers, et l'aide « déduite » sans coupure.
        SelectDevice(scene, "sp1", "Serveur Maquette 1");
        // À l'étroit, le volet des propriétés s'ouvre par le menu « Plus ».
        scene.Script("document.querySelector('.ancre.plus > button').click()");
        scene.WaitFor("document.querySelector('.ancre.plus .menu') !== null");
        scene.Script("[...document.querySelectorAll('.ancre.plus .menu button')].find((b) => b.textContent.trim() === 'Propriétés').click()");
        scene.WaitFor("document.querySelector('[data-criticite]') !== null");
        scene.Script("document.querySelector('[data-criticite]').scrollIntoView({ block: 'center' })");
        scene.WaitFor("[...document.querySelectorAll('[data-criticite] button')].every((b) => b.scrollWidth <= b.clientWidth && b.getBoundingClientRect().width >= 60)");
        Assert.AreEqual("true", scene.Script("(() => { const a = document.querySelector('[data-criticite] [data-deduit]'); return a.scrollWidth <= a.clientWidth; })()"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-criticite-470-{suffix}");

        // Le menu « Plus » : des titres de section, plus une longue liste d'une traite.
        scene.Script("document.querySelector('.ancre.plus > button').click()");
        scene.WaitFor("document.querySelector('.ancre.plus .menu') !== null");
        var titles = TextOf(scene, "[...document.querySelectorAll('.ancre.plus .menu .titre-menu')].filter((t) => t.getClientRects().length > 0).map((t) => t.textContent.trim()).join('|')");
        foreach (var title in MoreMenuSections)
        {
            StringAssert.Contains(titles, title, StringComparison.Ordinal);
        }

        Assert.IsLessThan(titles.IndexOf("Câbles", StringComparison.Ordinal), titles.IndexOf("Vues", StringComparison.Ordinal));
        Assert.IsLessThan(titles.IndexOf("Édition", StringComparison.Ordinal), titles.IndexOf("Étiquettes", StringComparison.Ordinal));
        Assert.AreEqual("3", scene.Script("document.querySelectorAll('.ancre.plus .menu [data-section=etiquettes] [data-densite]').length"));
        scene.Script("document.querySelector('.ancre.plus .menu [data-section=etiquettes]').scrollIntoView({ block: 'center' })");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-menu-plus-470-{suffix}");
        scene.Script("document.querySelector('.ancre.plus .menu [data-densite=epure]').click()");
        scene.WaitFor("document.querySelector('.ancre.plus .menu [data-densite=epure]')?.getAttribute('aria-pressed') === 'true'");
    }
}
