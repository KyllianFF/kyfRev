using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Modules.Schemas;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Les planches 34B, 35B et 36F dans l'éditeur des schémas : trouver la panne dans une copie jamais enregistrée, importer des
/// sorties de commandes Cisco (et la configuration jointe à l'équipement), et le plan qui glisse juste assez pour garder la
/// sélection visible quand le volet s'ouvre.
/// </summary>
public sealed partial class SchemasPageTests
{
    /// <summary>Le réseau du lycée des planches 34 et 35, sur une page : celui de <c>lycee.exemple.ts</c>.</summary>
    private const string LyceePanne = """
        {"format": 2, "titre": "Réseau du lycée", "vue": "physique",
         "vlans": [{"id": "v_10", "numero": 10, "nom": "ADMIN", "sousReseaux": []}, {"id": "v_20", "numero": 20, "nom": "ELEVES", "sousReseaux": ["10.0.20.0/24"]},
                   {"id": "v_30", "numero": 30, "nom": "PROFS", "sousReseaux": ["10.0.30.0/24"]}, {"id": "v_99", "numero": 99, "nom": "GESTION", "sousReseaux": ["10.0.99.0/24"]}],
         "equipements": [
          {"id": "d_rt", "type": "routeur", "nom": "R-Lycée", "position": {"x": 0, "y": 0}, "gestion": {"adresse": "10.0.99.254/24"},
           "interfaces": [{"id": "i_rt", "nom": "g0/0", "adresses": [{"adresse": "10.0.99.254", "prefixe": 24}], "vlan": {"mode": "acces", "acces": 99}}]},
          {"id": "d_coeur", "type": "switch-coeur", "nom": "Cœur", "position": {"x": 300, "y": 0}, "gestion": {"adresse": "10.0.99.1/24"}, "passerelle": "10.0.99.254",
           "interfaces": [{"id": "i_c24", "nom": "1/0/24", "vlan": {"mode": "acces", "acces": 99}},
            {"id": "i_c1", "nom": "1/0/1", "genre": "fibre", "vitesse": 1000, "vlan": {"mode": "trunk", "natif": 99, "tagues": "10,20,30"}},
            {"id": "i_c2", "nom": "1/0/2", "genre": "fibre", "vitesse": 1000, "vlan": {"mode": "trunk", "natif": 99, "tagues": "10,20,30"}},
            {"id": "i_v20", "nom": "Vlan20", "nature": "vlan", "genre": "virtuel", "adresses": [{"adresse": "10.0.20.254", "prefixe": 24}]},
            {"id": "i_v30", "nom": "Vlan30", "nature": "vlan", "genre": "virtuel", "adresses": [{"adresse": "10.0.30.254", "prefixe": 24}]}]},
          {"id": "d_sw1", "type": "switch", "nom": "SW-Étage1", "position": {"x": 100, "y": 200}, "gestion": {"adresse": "10.0.99.11/24"}, "passerelle": "10.0.99.254",
           "interfaces": [{"id": "i_s1u", "nom": "1/25", "genre": "fibre", "vitesse": 1000, "vlan": {"mode": "trunk", "natif": 99, "tagues": "10,20,30"}},
            {"id": "i_s13", "nom": "1/3", "vlan": {"mode": "acces", "acces": 20}}, {"id": "i_s18", "nom": "1/8", "vlan": {"mode": "trunk", "natif": 99, "tagues": "20"}}]},
          {"id": "d_sw2", "type": "switch", "nom": "SW-Étage2", "position": {"x": 500, "y": 200}, "gestion": {"adresse": "10.0.99.12/24"}, "passerelle": "10.0.99.254",
           "interfaces": [{"id": "i_s2u", "nom": "1/25", "genre": "fibre", "vitesse": 1000, "vlan": {"mode": "trunk", "natif": 99, "tagues": "10,20,30"}},
            {"id": "i_s27", "nom": "1/7", "vlan": {"mode": "acces", "acces": 30}}]},
          {"id": "d_pc1", "type": "pc", "nom": "PC-Accueil", "position": {"x": 0, "y": 400}, "passerelle": "10.0.20.254",
           "interfaces": [{"id": "i_p1", "nom": "eth0", "adresses": [{"adresse": "10.0.20.31", "prefixe": 24}], "vlan": {"mode": "acces", "acces": 20}}]},
          {"id": "d_wifi", "type": "point-acces", "nom": "Wi-Fi Hall", "position": {"x": 200, "y": 400}, "gestion": {"adresse": "10.0.99.41/24"}, "passerelle": "10.0.99.254",
           "interfaces": [{"id": "i_w", "nom": "eth0", "vlan": {"mode": "trunk", "natif": 99, "tagues": "20"}}]},
          {"id": "d_pc2", "type": "pc", "nom": "PC-Prof", "position": {"x": 500, "y": 400}, "passerelle": "10.0.30.254",
           "interfaces": [{"id": "i_p2", "nom": "eth0", "adresses": [{"adresse": "10.0.30.21", "prefixe": 24}], "vlan": {"mode": "acces", "acces": 30}}]}],
         "liens": [
          {"id": "l_rt", "a": {"equipement": "d_rt", "interface": "i_rt"}, "b": {"equipement": "d_coeur", "interface": "i_c24"}, "support": "cuivre", "points": []},
          {"id": "l_e1", "a": {"equipement": "d_coeur", "interface": "i_c1"}, "b": {"equipement": "d_sw1", "interface": "i_s1u"}, "support": "fibre-multimode", "points": []},
          {"id": "l_e2", "a": {"equipement": "d_coeur", "interface": "i_c2"}, "b": {"equipement": "d_sw2", "interface": "i_s2u"}, "support": "fibre-multimode", "points": []},
          {"id": "l_pc1", "a": {"equipement": "d_sw1", "interface": "i_s13"}, "b": {"equipement": "d_pc1", "interface": "i_p1"}, "support": "cuivre", "points": []},
          {"id": "l_wifi", "a": {"equipement": "d_sw1", "interface": "i_s18"}, "b": {"equipement": "d_wifi", "interface": "i_w"}, "support": "cuivre", "points": []},
          {"id": "l_pc2", "a": {"equipement": "d_sw2", "interface": "i_s27"}, "b": {"equipement": "d_pc2", "interface": "i_p2"}, "support": "cuivre", "points": []}]}
        """;

    private static readonly string[] LyceeLinks = ["l_rt", "l_e1", "l_e2", "l_pc1", "l_wifi", "l_pc2"];

    /// <summary>Les sorties de la planche 35B : SW-Etage2, quatre commandes (celles de <c>commandes.test.ts</c>).</summary>
    private const string Etage2Outputs = """
        SW-Etage2#show cdp neighbors detail
        -------------------------
        Device ID: Coeur.lycee.local
          IP address: 10.0.99.1
        Platform: cisco WS-C3850-24T,  Capabilities: Switch IGMP
        Interface: GigabitEthernet1/0/25,  Port ID (outgoing port): GigabitEthernet1/0/2
        Native VLAN: 99
        -------------------------
        Device ID: AP-Etage2
          IP address: 10.0.99.40
        Platform: cisco AIR-AP2802I-E-K9,  Capabilities: Trans-Bridge
        Interface: GigabitEthernet1/0/12,  Port ID (outgoing port): GigabitEthernet0

        SW-Etage2#show vlan brief
        VLAN Name                 Status    Ports
        ---- -------------------- --------- --------------------
        1    default              active    Gi1/0/1-6
        10   ADMIN                active    Gi1/0/8-10
        20   ELEVES               active    Gi1/0/13-20
        30   PROFS                active    Gi1/0/7, Gi1/0/11
        99   GESTION              active

        SW-Etage2#show interfaces trunk

        Port        Mode             Encapsulation  Status        Native vlan
        Gi1/0/25    on               802.1q         trunking      99

        Port        Vlans allowed on trunk
        Gi1/0/25    10,20,30,99

        SW-Etage2#show running-config
        Building configuration...
        hostname SW-Etage2
        !
        interface Vlan99
         ip address 10.0.99.12 255.255.255.0
        !
        ip default-gateway 10.0.99.254
        end
        """;

    [TestMethod]
    public async Task The_bridge_lists_attaches_and_reads_the_configurations_of_a_device()
    {
        using var scene = new BridgeScene();
        var id = (await scene.CallAsync("creerSchema", Text))["id"]!.GetValue<string>();
        Assert.IsEmpty((await scene.CallAsync("configsEquipement", id, "e1")).AsArray());

        var joined = await scene.CallAsync("joindreConfig", id, "e1", "running-config", "importee", "hostname SW\n");
        var name = joined["nom"]!.GetValue<string>();
        Assert.AreEqual("running-config", joined["libelle"]!.GetValue<string>());
        Assert.AreEqual("importee", joined["origine"]!.GetValue<string>());
        StringAssert.Matches(joined["le"]!.GetValue<string>(), new System.Text.RegularExpressions.Regex(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}$"));
        Assert.AreEqual(name, (await scene.CallAsync("configsEquipement", id, "e1")).AsArray().Single()!["nom"]!.GetValue<string>());
        Assert.AreEqual("hostname SW\n", (await scene.CallAsync("lireConfig", id, "e1", name)).GetValue<string>());

        // « Joindre un fichier… » : sans rien pour choisir, ou rien de choisi, rien n'est joint ; un fichier choisi l'est, sous son nom.
        Assert.IsNull(await scene.RawValueAsync("joindreFichierConfig", id, "e1"));
        var file = scene.Vaults.PathOf("SW-Etage2.txt");
        await File.WriteAllTextAsync(file, "hostname SW-Etage2\n");
        string? picked = null;
        using var page = new SchemasPageViewModel(new SchemaUseCases(scene.Vaults.App.Host), scene.Picker, new FakeOpener(), FakeEnvironment.WebData) { PickConfigFile = () => picked };
        var bridge = page.Bridge();
        async Task<JsonNode?> AttachAsync() =>
            JsonNode.Parse((await bridge.ReceiveAsync(JsonSerializer.Serialize(new { kind = "call", id = 5, method = "joindreFichierConfig", args = new[] { id, "e1" } })))!)!["value"];
        Assert.IsNull(await AttachAsync());
        picked = file;
        var attached = await AttachAsync();
        Assert.AreEqual(("sw-etage2", "jointe"), (attached!["libelle"]!.GetValue<string>(), attached["origine"]!.GetValue<string>()));
        Assert.HasCount(2, (await scene.CallAsync("configsEquipement", id, "e1")).AsArray());

        // Une origine inconnue, un nom qui sort du dossier, un appel incomplet : refusés.
        foreach (var (method, args) in new[] { ("joindreConfig", $"[\"{id}\",\"e1\",\"x\",\"volee\",\"x\"]"), ("lireConfig", $"[\"{id}\",\"e1\",\"../x.txt\"]"), ("configsEquipement", "[]") })
        {
            var answer = await scene.AnswerAsync($"{{\"kind\":\"call\",\"id\":6,\"method\":\"{method}\",\"args\":{args}}}");
            Assert.IsFalse(answer["ok"]!.GetValue<bool>(), method + args);
        }
    }

    /// <summary>Le détail du seul schéma de la scène, puis « Plus » › « S'entraîner au dépannage… ».</summary>
    private static void OpenTraining(IslandScene scene)
    {
        scene.WaitFor("document.querySelector('li.carte button.apercu') !== null");
        scene.Script("document.querySelector('li.carte button.apercu').click()");
        scene.WaitFor("document.querySelector('figure.grand-apercu') !== null");
        // Le menu « Plus » du détail, jusqu'à ce que son entrée y soit (le schéma lu) ; elle ouvre les réglages de l'exercice.
        UiThread.Until(() =>
        {
            if (scene.Script("document.querySelector('dialog.dialogue-panne[open]') !== null") == "true")
            {
                return true;
            }
            if (scene.Script("document.querySelector('.menu[role=menu]') !== null") != "true")
            {
                scene.Script("[...document.querySelectorAll('button')].find((b) => b.textContent.trim() === 'Plus').click()");
            }
            scene.Script("[...document.querySelectorAll('.menu[role=menu] button')].find((b) => b.textContent.trim() === 'S\\'entraîner au dépannage…' && !b.disabled)?.click()");
            TestShell.Flush();
            return scene.Script("document.querySelector('dialog.dialogue-panne[open]') !== null") == "true";
        }, TimeSpan.FromSeconds(30));
    }

    /// <summary>Choisit un objet du plan au clavier : il prend la main, Entrée le choisit.</summary>
    private static void ChooseOnPlan(IslandScene scene, string id) =>
        scene.Script("(() => { const e = document.querySelector('svg.canevas [data-id=\"" + id + "\"]'); e.focus(); e.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', code: 'Enter', bubbles: true, cancelable: true })); })()");

    /// <summary>
    /// Le mode de création, sous « ⋯ » depuis la rangée 54 : le menu s'ouvre, le mode se choisit, et le menu se referme.
    /// </summary>
    private static void SchemaMode(IslandScene scene, string mode)
    {
        var button = "document.querySelector('.segments.mode button[data-mode=\"" + mode + "\"]')";
        scene.Script("document.querySelector('.ancre.plus > button').click()");
        scene.WaitFor(button + " !== null");
        // Déjà dans ce mode : le menu ne se referme pas de lui-même.
        scene.Script("(() => { const b = " + button + "; if (b.getAttribute('aria-pressed') === 'true') document.querySelector('.ancre.plus > button').click(); else b.click(); })()");
        scene.WaitFor("document.querySelector('.ancre.plus .menu') === null && document.querySelector('nav.outils').classList.contains('avance') === " + (mode == "avance" ? "true" : "false"));
    }

    private static void Settle(IslandScene scene) => scene.WaitFor("document.getAnimations().length === 0");

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void Finding_the_fault_works_on_a_copy_that_is_never_saved(ThemeKind theme)
    {
        using var scene = new IslandScene(LyceePanne, theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        var original = scene.Schemas.Schemas().Value.Single();
        var before = scene.Schemas.Read(original.Id).Value;

        // Avant de commencer : deux fautes, les six possibles cochées, la copie annoncée.
        OpenTraining(scene);
        Assert.AreEqual("2", TextOf(scene, "document.querySelector('dialog.dialogue-panne input[name=nombre-fautes]:checked').value"));
        Assert.AreEqual(6, Count(scene, "dialog.dialogue-panne .possibles input:checked"));
        StringAssert.Contains(TextOf(scene, "document.querySelector('dialog.dialogue-panne').textContent"), "Une copie temporaire : l'original ne change pas, et rien n'est écrit sur le disque.", StringComparison.Ordinal);
        scene.Script("document.querySelector('dialog.dialogue-panne input[name=nombre-fautes][value=\"3\"]').click()");
        Settle(scene);
        scene.Picture($"schemas-panne-reglages-{suffix}");
        scene.Script("document.querySelector('dialog.dialogue-panne button[type=submit]').click()");

        // L'exercice : l'en-tête le dit, le compteur du diagnostic n'y est pas, ni les outils, ni le plateau.
        scene.WaitFor("document.querySelector('.entete.exercice') !== null && document.querySelector('svg.canevas [data-id=\"l_e2\"]') !== null");
        StringAssert.Contains(TextOf(scene, "document.querySelector('.entete.exercice').textContent"), "copie de « Réseau du lycée », jamais enregistrée", StringComparison.Ordinal);
        Assert.AreEqual("3 fautes · 0 désignée", TextOf(scene, "document.querySelector('.compte-exercice').textContent"));
        Assert.AreEqual(0, Count(scene, ".etat-diagnostic, nav.outils, .plateau"));

        // Un lien choisi : ses deux bouts, et la question ; « Port coupé » désigné, il porte le repère 1.
        ChooseOnPlan(scene, "l_e2");
        scene.WaitFor("document.querySelector('.panneau-panne .config') !== null");
        StringAssert.Contains(TextOf(scene, "document.querySelector('.panneau-panne .nom').textContent"), "Cœur ↔ SW-Étage2", StringComparison.Ordinal);
        Assert.AreEqual("VLAN natif différent aux deux bouts|Un VLAN absent du trunk|Port coupé|Rien ici", TextOf(scene, "[...document.querySelectorAll('.panneau-panne .choix')].map((c) => c.textContent.trim()).join('|')"));
        scene.Script("document.querySelector('.panneau-panne input[value=\"port-coupe\"]').click()");
        scene.Script("document.querySelector('.panneau-panne button[type=submit]').click()");
        scene.WaitFor("document.querySelector('svg.canevas .repere[data-repere=\"l_e2\"]') !== null");
        Assert.AreEqual("3 fautes · 1 désignée", TextOf(scene, "document.querySelector('.compte-exercice').textContent"));
        ChooseOnPlan(scene, "d_pc2");
        scene.WaitFor("document.querySelector('.panneau-panne .passerelle') !== null");
        Assert.AreEqual("Masque faux|Passerelle hors du réseau|Adresse en double|Rien ici", TextOf(scene, "[...document.querySelectorAll('.panneau-panne .choix')].map((c) => c.textContent.trim()).join('|')"));
        ChooseOnPlan(scene, "l_e2");
        scene.WaitFor("document.querySelector('.panneau-panne input[value=\"port-coupe\"]')?.checked === true");
        Settle(scene);
        scene.Picture($"schemas-panne-exercice-{suffix}");

        // Corriger : les phrases du diagnostic, une ligne par faute ; puis le plan, les fautes repérées.
        scene.Script("[...document.querySelectorAll('.entete.exercice button')].find((b) => b.textContent.trim() === 'Corriger').click()");
        scene.WaitFor("document.querySelector('dialog.correction-panne[open]') !== null");
        Assert.AreEqual(3, Count(scene, "dialog.correction-panne .lignes li"));
        StringAssert.Contains(TextOf(scene, "document.querySelector('dialog.correction-panne').textContent"), "Le texte est celui du diagnostic", StringComparison.Ordinal);
        Settle(scene);
        scene.Picture($"schemas-panne-correction-{suffix}");
        scene.Script("[...document.querySelectorAll('dialog.correction-panne button')].find((b) => b.textContent.trim() === 'Montrer sur le plan').click()");
        scene.WaitFor("document.querySelector('dialog.correction-panne') === null && document.querySelectorAll('svg.canevas .repere.trouvee, svg.canevas .repere.manquee').length === 3");
        StringAssert.StartsWith(TextOf(scene, "document.querySelector('.compte-exercice').textContent"), "Correction · ", StringComparison.Ordinal);

        // Recommencer : une autre copie, rien de désigné.
        scene.Script("[...document.querySelectorAll('.entete.exercice button')].find((b) => b.textContent.trim() === 'Correction').click()");
        scene.WaitFor("document.querySelector('dialog.correction-panne[open]') !== null");
        scene.Script("[...document.querySelectorAll('dialog.correction-panne button')].find((b) => b.textContent.trim() === 'Recommencer, autres fautes').click()");
        scene.WaitFor("document.querySelector('.compte-exercice')?.textContent === '3 fautes · 0 désignée' && document.querySelectorAll('svg.canevas .repere').length === 0");

        // Étroit : le volet monte du bas, « Abandonner » passe sous « ⋯ ».
        Narrow(scene);
        ChooseOnPlan(scene, "l_e2");
        scene.WaitFor("getComputedStyle(document.querySelector('.volet')).display !== 'none' && document.querySelector('.panneau-panne .config') !== null");
        // Le plan glisse : le milieu du lien choisi reste au-dessus du tiroir (36F).
        scene.WaitFor("(() => { const l = document.querySelector('svg.canevas [data-id=\"l_e2\"]').getBoundingClientRect(), v = document.querySelector('.volet').getBoundingClientRect(); const x = l.x + l.width / 2, y = l.y + l.height / 2; return x > 0 && x < innerWidth && y < v.top; })()");
        Assert.AreEqual("none", TextOf(scene, "getComputedStyle(document.querySelector('.entete.exercice .bouton.abandon')).display"));
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"));
        Settle(scene);
        scene.Picture($"schemas-panne-etroit-{suffix}");
        scene.Script("document.querySelector('.plus-exercice button').click()");
        scene.WaitFor("document.querySelector('.plus-exercice .menu') !== null");
        scene.Script("document.querySelector('.plus-exercice .menu button').click()");
        scene.WaitFor("document.querySelector('.entete.exercice') === null");

        // L'original n'a jamais été écrit.
        Assert.AreEqual(before, scene.Schemas.Read(original.Id).Value);
    }

    [EngineTest]
    public void A_cut_port_designated_on_its_link_is_found()
    {
        using var scene = new IslandScene(LyceePanne);
        OpenTraining(scene);
        scene.Script("document.querySelector('dialog.dialogue-panne input[name=nombre-fautes][value=\"1\"]').click()");
        scene.Script("[...document.querySelectorAll('dialog.dialogue-panne .possibles input')].forEach((c, i) => { if (c.checked !== (i === 5)) c.click(); })");
        Assert.AreEqual("Port coupé", TextOf(scene, "[...document.querySelectorAll('dialog.dialogue-panne .possibles label')].filter((l) => l.querySelector('input').checked).map((l) => l.textContent.trim()).join('|')"));
        scene.Script("document.querySelector('dialog.dialogue-panne button[type=submit]').click()");
        scene.WaitFor("document.querySelector('.compte-exercice')?.textContent === '1 faute · 0 désignée'");

        // Le lien dont un port est désactivé : le volet le montre ; il se désigne au clavier, Entrée sur le choix.
        var cut = LyceeLinks.First(link =>
        {
            ChooseOnPlan(scene, link);
            scene.WaitFor("document.querySelector('.panneau-panne .config') !== null");
            return scene.Script("document.querySelector('.panneau-panne .coupe') !== null") == "true";
        });
        scene.Script("(() => { const c = document.querySelector('.panneau-panne input[value=\"port-coupe\"]'); c.focus(); c.click(); c.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true })); })()");
        scene.WaitFor($"document.querySelector('svg.canevas .repere[data-repere=\"{cut}\"]') !== null");
        scene.Script("[...document.querySelectorAll('.entete.exercice button')].find((b) => b.textContent.trim() === 'Corriger').click()");
        scene.WaitFor("document.querySelector('dialog.correction-panne[open]') !== null");
        Assert.AreEqual("1 sur 1", TextOf(scene, "document.querySelector('dialog.correction-panne .score').textContent"));
        Assert.AreEqual("Trouvée.", TextOf(scene, "document.querySelector('dialog.correction-panne .verdict').textContent"));
        StringAssert.Contains(TextOf(scene, "document.querySelector('dialog.correction-panne .message').textContent"), "est désactivée.", StringComparison.Ordinal);
        scene.Script("[...document.querySelectorAll('dialog.correction-panne button')].find((b) => b.textContent.trim() === 'Fermer').click()");
        scene.WaitFor("document.querySelector('.entete.exercice') === null");
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void Command_outputs_complete_the_schema_after_the_report_and_the_configuration_joins_the_switch(ThemeKind theme)
    {
        using var scene = new IslandScene(LyceePanne, theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        var id = scene.Schemas.Schemas().Value.Single().Id;
        OpenEditor(scene);

        // « Importer… » › « Des sorties de commandes » : la zone de texte, et ce que kyfRev y lit.
        ChooseInMore(scene, "Importer…");
        scene.WaitFor("document.querySelector('dialog.dialogue-import[open]') !== null");
        scene.Script("document.querySelector('dialog.dialogue-import input[value=commandes]').click()");
        Assert.AreEqual("Coller les sorties…", TextOf(scene, "document.querySelector('dialog.dialogue-import button[type=submit]').textContent.trim()"));
        scene.Script("document.querySelector('dialog.dialogue-import button[type=submit]').click()");
        scene.WaitFor("document.querySelector('dialog.dialogue-commandes[open] textarea') !== null");
        Assert.AreEqual("true", scene.Script("document.querySelector('dialog.dialogue-commandes button[type=submit]').disabled"));
        Type(scene, "dialog.dialogue-commandes textarea", Etage2Outputs);
        scene.WaitFor("document.querySelector('dialog.dialogue-commandes .compte').textContent.startsWith('4 sorties')");
        StringAssert.Contains(TextOf(scene, "document.querySelector('dialog.dialogue-commandes .lu').textContent"), "reconnu par l'invite « SW-Etage2# »", StringComparison.Ordinal);
        Assert.AreEqual("d_sw2", TextOf(scene, "document.querySelector('dialog.dialogue-commandes .lu select').value"));
        Assert.AreEqual(
            "show cdp neighbors detail 2 voisins|show vlan brief 5 VLAN|show interfaces trunk 1 trunk|show running-config jointe, datée|show ip interface brief aucune ici",
            TextOf(scene, "[...document.querySelectorAll('dialog.dialogue-commandes .commandes li')].map((l) => l.querySelector('.commande').textContent + ' ' + l.querySelector('.nombre').textContent).join('|')"));
        Settle(scene);
        scene.Picture($"schemas-commandes-coller-{suffix}");

        // Lire : le compte rendu, le voisin inconnu proposé et coché ; rien n'a encore changé.
        scene.Script("document.querySelector('dialog.dialogue-commandes textarea').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', ctrlKey: true, bubbles: true, cancelable: true }))");
        scene.WaitFor("document.querySelector('dialog.compte-rendu-commandes[open]') !== null");
        var report = TextOf(scene, "document.querySelector('dialog.compte-rendu-commandes').textContent");
        StringAssert.Contains(report, "4 sorties de SW-Étage2, lues", StringComparison.Ordinal);
        StringAssert.Contains(report, "AP-Etage2 (borne Wi-Fi, 10.0.99.40), et son câble Gi1/0/12 ↔ Gi0", StringComparison.Ordinal);
        StringAssert.Contains(report, "le câble Cœur 1/0/2 ↔ SW-Étage2 Gi1/0/25 : trunk, natif 99", StringComparison.Ordinal);
        StringAssert.Contains(report, "10, 20, 30, 99 existent déjà ; leurs noms gardés", StringComparison.Ordinal);
        StringAssert.Contains(report, "« Coeur.lycee.local » est votre « Cœur » : même adresse 10.0.99.1", StringComparison.Ordinal);
        Assert.AreEqual("true", scene.Script("document.querySelector('dialog.compte-rendu-commandes .creer input').checked"));
        Assert.AreEqual(7, JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!["equipements"]!.AsArray().Count);
        Settle(scene);
        scene.Picture($"schemas-commandes-compte-rendu-{suffix}");

        // Étroit : le compte rendu prend la largeur, « Garder » reste visible.
        Narrow(scene);
        Assert.AreEqual("true", scene.Script("(() => { const b = [...document.querySelectorAll('dialog.compte-rendu-commandes button')].find((x) => x.textContent.trim() === 'Garder').getBoundingClientRect(); return b.bottom <= innerHeight && b.right <= innerWidth; })()"));
        Settle(scene);
        scene.Picture($"schemas-commandes-compte-rendu-etroit-{suffix}");
        scene.Page.Width = 1300;

        // Garder : la borne et son câble, le trunk, et la configuration jointe au switch, datée, dans l'onglet Inventaire.
        scene.Script("[...document.querySelectorAll('dialog.compte-rendu-commandes button')].find((b) => b.textContent.trim() === 'Garder').click()");
        UiThread.Until(() => scene.Schemas.Configs(id, "d_sw2").Value.Count == 1, TimeSpan.FromSeconds(20));
        UiThread.Until(() => JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!["equipements"]!.AsArray().Count == 8, TimeSpan.FromSeconds(20));
        var saved = JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!;
        Assert.IsTrue(saved["equipements"]!.AsArray().Any(device => device!["nom"]!.GetValue<string>() == "AP-Etage2"));
        StringAssert.StartsWith(scene.Schemas.ReadConfig(id, "d_sw2", scene.Schemas.Configs(id, "d_sw2").Value.Single().Name).Value, "Building configuration...", StringComparison.Ordinal);
        scene.WaitFor("document.querySelector('.proprietes [data-onglet=inventaire][role=tab]') !== null");
        scene.Script("document.querySelector('.proprietes [data-onglet=inventaire][role=tab]').click()");
        scene.WaitFor("document.querySelectorAll('.configs li').length === 1");
        StringAssert.Contains(TextOf(scene, "document.querySelector('.configs').textContent"), "Configurations jointes · 1", StringComparison.Ordinal);
        StringAssert.Contains(TextOf(scene, "document.querySelector('.configs li').textContent"), "importée", StringComparison.Ordinal);
        Settle(scene);
        scene.Picture($"schemas-commandes-inventaire-{suffix}");

        // Ouvrir : le texte tel qu'il a été collé.
        scene.Script("document.querySelector('.configs li button').click()");
        scene.WaitFor("document.querySelector('dialog.dialogue-config[open] pre')?.textContent.includes('hostname SW-Etage2') === true");
        scene.Script("document.querySelector('dialog.dialogue-config button').click()");
        scene.WaitFor("document.querySelector('dialog.dialogue-config') === null");

        // Ctrl+Z défait l'import ; la configuration jointe reste (rien ne s'efface sans vous).
        scene.Script("document.querySelector('svg.canevas').focus()");
        scene.Script("document.querySelector('dialog.editeur-topologie').dispatchEvent(new KeyboardEvent('keydown', { key: 'z', ctrlKey: true, bubbles: true, cancelable: true }))");
        UiThread.Until(() => JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!["equipements"]!.AsArray().Count == 7, TimeSpan.FromSeconds(20));
        Assert.HasCount(1, scene.Schemas.Configs(id, "d_sw2").Value);
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void The_plan_slides_just_enough_to_keep_the_choice_out_from_under_the_panel(ThemeKind theme)
    {
        using var scene = new IslandScene(LyceePanne, theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        OpenEditor(scene);

        // Fenêtre moyenne : le volet s'ouvre par-dessus le plan. Le switch choisi, tout à droite, en sort de 24 px au moins.
        var before = scene.Script("document.documentElement.clientWidth");
        scene.Page.Width = 820;
        TestShell.Flush();
        UiThread.Until(() => scene.Script("document.documentElement.clientWidth") != before, TimeSpan.FromSeconds(20));
        scene.Script("document.querySelector('svg.canevas').focus()");
        scene.Script("document.querySelector('svg.canevas').dispatchEvent(new KeyboardEvent('keydown', { key: '0', bubbles: true, cancelable: true }))");
        ChooseOnPlan(scene, "d_sw2");
        scene.WaitFor("getComputedStyle(document.querySelector('.volet')).display !== 'none'");
        const string clear = "(() => { const e = document.querySelector('svg.canevas g.equipement[data-id=\"d_sw2\"]').getBoundingClientRect(), v = document.querySelector('.volet').getBoundingClientRect(); return e.right + 24 <= v.left + 1.5; })()";
        scene.WaitFor(clear);
        var zoom = scene.Script("document.querySelector('.niveau').textContent");
        Settle(scene);
        scene.Picture($"schemas-recadrage-moyen-{suffix}");

        // Déjà visible : rien ne bouge. Le zoom n'a pas changé.
        var x = scene.Script("document.querySelector('svg.canevas g.equipement[data-id=\"d_sw2\"]').getBoundingClientRect().x");
        ChooseOnPlan(scene, "d_sw2");
        Settle(scene);
        Assert.AreEqual(x, scene.Script("document.querySelector('svg.canevas g.equipement[data-id=\"d_sw2\"]').getBoundingClientRect().x"));
        Assert.AreEqual(zoom, scene.Script("document.querySelector('.niveau').textContent"));

        // Étroit : le volet monte du bas, le poste choisi reste au-dessus.
        Narrow(scene);
        ChooseOnPlan(scene, "d_pc2");
        scene.WaitFor("(() => { const e = document.querySelector('svg.canevas g.equipement[data-id=\"d_pc2\"]').getBoundingClientRect(), v = document.querySelector('.volet').getBoundingClientRect(); return getComputedStyle(document.querySelector('.volet')).display !== 'none' && e.bottom + 24 <= v.top + 1.5; })()");
        Settle(scene);
        scene.Picture($"schemas-recadrage-etroit-{suffix}");
    }
}
