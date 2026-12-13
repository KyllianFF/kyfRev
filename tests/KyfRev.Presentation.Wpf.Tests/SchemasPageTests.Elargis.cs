using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Modules.Schemas;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Schemas;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// La planche 37C dans l'éditeur des schémas : « Image… » pose un plan d'étage en fond (copié dans <c>schemas/images/</c>),
/// son volet règle sa place, son opacité, sa description et son inversion en sombre ; « Forme ▾ » remplace « Zone » ; les
/// câbles du schéma sont courbes et chacun a son tracé ; un équipement a sa taille. Et 37D : la même chose à 470 pixels,
/// en sombre, le volet en tiroir.
/// </summary>
public sealed partial class SchemasPageTests
{
    /// <summary>Le bâtiment B de la planche : un switch grand, un routeur, deux bornes et un poste petits, un cylindre, des câbles courbes.</summary>
    private const string BatimentB = """
        {"format": 2, "titre": "Bâtiment B", "vue": "physique", "cablesCourbes": true,
         "equipements": [
          {"id": "d_sw", "type": "switch", "nom": "SW-B", "taille": "grand", "position": {"x": 520, "y": 100}, "gestion": {"adresse": "10.2.0.2/24"},
           "interfaces": [{"id": "i_s1", "nom": "1/0/1"}, {"id": "i_s2", "nom": "1/0/2"}, {"id": "i_s3", "nom": "1/0/3"}, {"id": "i_s4", "nom": "1/0/48"}]},
          {"id": "d_rt", "type": "routeur", "nom": "R-B", "position": {"x": 700, "y": 100}, "interfaces": [{"id": "i_r1", "nom": "g0/0"}]},
          {"id": "d_ap1", "type": "point-acces", "nom": "AP-101", "taille": "petit", "position": {"x": 120, "y": 80}, "interfaces": [{"id": "i_a1", "nom": "eth0"}]},
          {"id": "d_ap2", "type": "point-acces", "nom": "AP-102", "taille": "petit", "position": {"x": 340, "y": 80}, "interfaces": [{"id": "i_a2", "nom": "eth0"}]},
          {"id": "d_pc", "type": "pc", "nom": "Accueil", "taille": "petit", "position": {"x": 100, "y": 380}, "interfaces": [{"id": "i_p", "nom": "eth0"}]}],
         "liens": [
          {"id": "l_1", "a": {"equipement": "d_sw", "interface": "i_s1"}, "b": {"equipement": "d_ap1", "interface": "i_a1"}, "support": "cuivre", "points": []},
          {"id": "l_2", "a": {"equipement": "d_sw", "interface": "i_s2"}, "b": {"equipement": "d_ap2", "interface": "i_a2"}, "support": "cuivre", "points": []},
          {"id": "l_3", "a": {"equipement": "d_sw", "interface": "i_s3"}, "b": {"equipement": "d_pc", "interface": "i_p"}, "support": "cuivre", "points": []},
          {"id": "l_4", "a": {"equipement": "d_sw", "interface": "i_s4"}, "b": {"equipement": "d_rt", "interface": "i_r1"}, "support": "cuivre", "forme": "droite", "points": []}],
         "annotations": [
          {"id": "n_wifi", "texte": "Wi-Fi invités", "forme": "ellipse", "position": {"x": 20, "y": 320}, "largeur": 220, "hauteur": 120, "couleur": "#167a5a"},
          {"id": "n_sauv", "texte": "Sauvegarde hors site", "forme": "cylindre", "position": {"x": 820, "y": 260}, "largeur": 110, "hauteur": 110, "couleur": "#6a3fb0", "remplissage": "#6a3fb0"}]}
        """;

    /// <summary>Un plan d'étage, noir sur blanc, en SVG : des murs, des portes, des salles.</summary>
    private static string PlanDEtage()
    {
        var plan = new StringBuilder("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"1200\" height=\"560\" viewBox=\"0 0 1200 560\">");
        plan.Append("<rect width=\"1200\" height=\"560\" fill=\"#ffffff\"/>");
        plan.Append("<g fill=\"none\" stroke=\"#222222\" stroke-width=\"10\"><rect x=\"10\" y=\"10\" width=\"1180\" height=\"540\"/>");
        plan.Append("<path d=\"M10 230H1190M10 300H1190M400 10V230M800 10V230M400 300V550M800 300V550\"/></g>");
        plan.Append("<g fill=\"#777777\" font-family=\"Segoe UI\" font-size=\"22\">");
        foreach (var (x, y, nom) in new[] { (30, 210, "Salle 101"), (420, 210, "Salle 102"), (820, 210, "Local technique"), (30, 530, "Accueil"), (420, 530, "Bureau des professeurs"), (820, 530, "Salle 103"), (560, 272, "Couloir") })
        {
            plan.Append(CultureInfo.InvariantCulture, $"<text x=\"{x}\" y=\"{y}\">{nom}</text>");
        }
        return plan.Append("</g></svg>").ToString();
    }

    [TestMethod]
    public async Task The_bridge_adds_reads_and_picks_the_images_of_schemas_and_reads_a_visio_file()
    {
        using var scene = new BridgeScene();
        string? picked = null;
        using var page = new SchemasPageViewModel(new SchemaUseCases(scene.Vaults.App.Host), scene.Picker, new FakeOpener(), FakeEnvironment.WebData) { PickImageFile = () => picked };
        var bridge = page.Bridge();
        async Task<JsonObject> CallAsync(string method, params string[] args) =>
            (JsonNode.Parse((await bridge.ReceiveAsync(JsonSerializer.Serialize(new { kind = "call", id = 9, method, args })))!) as JsonObject)!;

        // « Image… » : rien de choisi, rien ; une image choisie entre dans schemas/images/ et se relit.
        Assert.IsNull((await CallAsync("choisirImageSchema"))["value"]);
        picked = scene.Vaults.PathOf("Bâtiment B - RDC.svg");
        await File.WriteAllTextAsync(picked, PlanDEtage());
        Assert.AreEqual("batiment-b-rdc.svg", (await CallAsync("choisirImageSchema"))["value"]!.GetValue<string>());
        var lue = (await CallAsync("lireImageSchema", "batiment-b-rdc.svg"))["value"]!;
        Assert.AreEqual("image/svg+xml", lue["type"]!.GetValue<string>());
        StringAssert.StartsWith(Encoding.UTF8.GetString(Convert.FromBase64String(lue["donnees"]!.GetValue<string>())), "<svg", StringComparison.Ordinal);

        // Une image tirée d'un fichier Visio : rangée, sous son nom ; vide ou trop lourde, refusée.
        var pixel = Convert.ToBase64String(Convert.FromBase64String(OnePixel));
        Assert.AreEqual("reseau-siege-image1.png", (await CallAsync("ajouterImageSchema", "reseau-siege-image1.png", pixel))["value"]!.GetValue<string>());
        Assert.IsFalse((await CallAsync("ajouterImageSchema", "vide.png", string.Empty))["ok"]!.GetValue<bool>());
        Assert.IsFalse((await CallAsync("ajouterImageSchema", "lourde.png", Convert.ToBase64String(new byte[SchemaBridge.SchemaImageLimit + 1])))["ok"]!.GetValue<bool>());
        Assert.IsFalse((await CallAsync("lireImageSchema", "../coffre.json"))["ok"]!.GetValue<bool>());

        // Un fichier Visio se lit en octets, en base 64 ; un autre fichier, non.
        var visio = scene.Vaults.PathOf("Réseau siège.vsdx");
        await File.WriteAllBytesAsync(visio, VisioDeReference());
        var octets = Convert.FromBase64String((await CallAsync("lireImportVisio", visio))["value"]!.GetValue<string>());
        CollectionAssert.AreEqual(await File.ReadAllBytesAsync(visio), octets);
        Assert.IsFalse((await CallAsync("lireImportVisio", picked))["ok"]!.GetValue<bool>());

        // Sans rien pour choisir une image (le pont d'une autre vue), rien ne se choisit.
        Assert.IsNull((JsonNode.Parse((await scene.Bridge.ReceiveAsync(JsonSerializer.Serialize(new { kind = "call", id = 2, method = "choisirImageSchema", args = Array.Empty<string>() })))!)!)["value"]);
    }

    [TestMethod]
    public async Task A_schema_drawn_in_a_sheet_carries_its_images_and_nothing_else()
    {
        using var scene = new BridgeScene();
        var schemas = new SchemaUseCases(scene.Vaults.App.Host);
        var plan = schemas.AddImage("plan.png", Convert.FromBase64String(OnePixel)).Value;
        var avecImage = $$$"""{"format": 2, "titre": "Plan", "annotations": [{"id": "n_1", "texte": "", "forme": "image", "fichier": "{{{plan}}}", "position": {"x": 0, "y": 0}}, {"id": "n_2", "texte": "", "forme": "image", "fichier": "absente.png", "position": {"x": 0, "y": 0}}, {"id": "n_3", "texte": "", "forme": "image", "fichier": "{{{plan}}}", "position": {"x": 0, "y": 0}}]}""";
        var id = schemas.Create(avecImage).Value.Id;
        INetworkSchemas network = new NetworkSchemas(() => schemas, () => null);

        // Par la référence d'un bloc : le texte du schéma, son image jointe une fois sous kyfrevImages ; une image absente, non.
        var dessine = JsonNode.Parse((await NetworkBlock.TextOfAsync(network, $"schema: {id}"))!)!;
        var images = dessine[NetworkSchemas.ImagesKey]!.AsObject();
        Assert.AreEqual(1, images.Count);
        Assert.AreEqual($"data:image/png;base64,{OnePixel}", images[plan]!.GetValue<string>());
        Assert.IsFalse(schemas.Read(id).Value.Text.Contains(NetworkSchemas.ImagesKey, StringComparison.Ordinal), "Rien n'est écrit dans le coffre.");

        // Sans image, sans module, ou illisible : le texte tel quel.
        var sansImage = "{\"format\": 2, \"titre\": \"Vide\"}";
        Assert.AreEqual(sansImage, await network.WithImagesAsync(sansImage));
        Assert.AreEqual("{\"image\": [", await network.WithImagesAsync("{\"image\": ["));
        Assert.AreEqual("[\"image\"]", await network.WithImagesAsync("[\"image\"]"));
        var absente = "{\"format\": 2, \"annotations\": [{\"forme\": \"image\", \"fichier\": \"absente.png\"}]}";
        Assert.AreEqual(absente, await network.WithImagesAsync(absente));
        Assert.AreEqual(avecImage, await new NetworkSchemas(() => null, () => null).WithImagesAsync(avecImage));
        Assert.AreEqual(sansImage, await ((INetworkSchemas)new SansImages()).WithImagesAsync(sansImage));
    }

    /// <summary>Un module qui ne joint rien : la méthode par défaut de l'interface.</summary>
    private sealed class SansImages : INetworkSchemas
    {
        public bool IsActive => true;

        public Task<string?> ReadAsync(string id) => Task.FromResult<string?>(null);

        public Task<IReadOnlyList<KyfRev.Application.Model.SchemaSummary>> ListAsync() => Task.FromResult<IReadOnlyList<KyfRev.Application.Model.SchemaSummary>>([]);

        public Task<string?> CreateAsync(string title) => Task.FromResult<string?>(null);

        public Task<string?> DuplicateAsync(string id) => Task.FromResult<string?>(null);

        public void Open(string id)
        {
            // Rien à ouvrir dans cet essai.
        }

        public string? ChosenPage(string id) => null;

        public void ChoosePage(string id, string page)
        {
            // Aucune page à retenir dans cet essai.
        }
    }

    [EngineTest]
    [DataRow(ThemeKind.Light, 1280d)]
    [DataRow(ThemeKind.Dark, 470d)]
    [DataRow(ThemeKind.HighContrast, 1280d)]
    public void A_floor_plan_goes_under_everything_shapes_replace_zones_and_cables_curve(ThemeKind theme, double width)
    {
        using var scene = new IslandScene(BatimentB, theme: theme);
        var suffix = $"{theme switch { ThemeKind.Dark => "sombre", ThemeKind.HighContrast => "contraste", _ => "clair" }}-{width.ToString(CultureInfo.InvariantCulture)}";
        var plan = scene.Outside("Bâtiment B - RDC.svg");
        File.WriteAllText(plan, PlanDEtage());
        ((SchemasPageViewModel)scene.Page.DataContext).PickImageFile = () => plan;
        if (width < 600)
        {
            Narrow(scene);
        }
        else
        {
            scene.Page.Width = width;
            TestShell.Flush();
        }
        OpenEditor(scene);
        var id = scene.Schemas.Schemas().Value.Single().Id;

        // La barre (53C) : Sélection, Connecter et Zone restent, à 470 pixels comme en grand.
        foreach (var outil in new[] { "choisir", "cable", "forme" })
        {
            Assert.AreEqual("true", scene.Script($"(() => {{ const b = document.querySelector('nav.outils [data-outil=\"{outil}\"]'); return b !== null && b.getBoundingClientRect().width > 0; }})()"), outil);
        }
        Assert.AreEqual(0, Count(scene, "nav.outils [data-outil=zone]"));
        Assert.AreEqual(width < 600 ? "false" : "true", scene.Script("document.querySelector('nav.outils [data-outil=texte]').getBoundingClientRect().width > 0"), "« Texte et média » passe dans « Plus » à 470 pixels.");

        // « Image… » : le plan entre dans le coffre et se pose en fond, à 85 % (il est clair), sous tout ; son volet s'ouvre.
        // « Image… » est sous « Texte et média ▾ », et sous « Plus » en fenêtre étroite.
        scene.Script(width < 600 ? "document.querySelector('.ancre.plus > button').click()" : "document.querySelector('nav.outils [data-outil=texte]').click()");
        scene.WaitFor("document.querySelector('nav.outils [data-outil=image], nav.outils [data-menu=image]') !== null");
        scene.Script("document.querySelector(" + (width < 600 ? "'nav.outils [data-menu=image]'" : "'nav.outils [data-outil=image]'") + ").click()");
        scene.WaitFor("document.querySelector('svg.canevas g.image-fond image') !== null");
        Assert.IsTrue(File.Exists(Path.Combine(scene.Outside("Coffre"), "schemas", "images", "batiment-b-rdc.svg")));
        StringAssert.Contains(TextOf(scene, "document.querySelector('.editeur-topologie .annonce').textContent"), "Image posée en fond, à 85 %", StringComparison.Ordinal);
        Assert.AreEqual("0.85", TextOf(scene, "document.querySelector('svg.canevas g.image-fond image').getAttribute('opacity')"));
        Assert.AreEqual("true", scene.Script("(() => { const fond = document.querySelector('svg.canevas g.image-fond'); const equipement = document.querySelector('svg.canevas g.equipement'); return (fond.compareDocumentPosition(equipement) & Node.DOCUMENT_POSITION_FOLLOWING) !== 0; })()"), "Le fond est dessiné avant tout le reste.");
        scene.WaitFor("document.querySelector('.panneau .image') !== null");
        Assert.AreEqual("schemas/images/batiment-b-rdc.svg", TextOf(scene, "document.querySelector('.panneau .image input.code').value"));
        Assert.AreEqual("fond", TextOf(scene, "document.querySelector('.panneau .image [data-place][aria-pressed=true]').dataset.place"));
        Assert.AreEqual("85 %", TextOf(scene, "document.querySelector('.panneau .image output').textContent"));
        Assert.AreEqual("Alt+clic : choisir l'image de fond", TextOf(scene, "document.querySelector('.pages .resume').textContent"));

        // Sa description, pour le lecteur d'écran ; en sombre, il s'inverse, la case cochée.
        scene.Script("(() => { const champ = [...document.querySelectorAll('.panneau .image input.champ')].find((c) => !c.readOnly); champ.value = 'Plan du rez-de-chaussée, bâtiment B'; champ.dispatchEvent(new Event('change', { bubbles: true })); })()");
        scene.Script("document.querySelector('.panneau .image .case input').click()");
        scene.WaitFor("document.querySelector('svg.canevas g.image-fond image')?.getAttribute('aria-label') === 'Plan du rez-de-chaussée, bâtiment B'");
        var inverse = scene.Script("(document.querySelector('svg.canevas g.image-fond image').getAttribute('style') ?? '').includes('invert')");
        // Le contraste élevé suit son fond : clair, il ne s'inverse pas ; sombre, si.
        var sombre = scene.Script("getComputedStyle(document.documentElement).getPropertyValue('--schema').trim() === 'dark'");
        Assert.AreEqual(theme == ThemeKind.Dark ? "true" : theme == ThemeKind.Light ? "false" : sombre, inverse, "Le plan noir sur blanc ne s'inverse qu'en sombre.");
        Settle(scene);
        scene.Picture($"schemas-elargis-fond-{suffix}");
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "Pas de défilement de côté.");

        // Les câbles du schéma sont courbes ; un câble choisi dit son tracé, et sa poignée se règle aux flèches avec Alt.
        Assert.AreEqual("courbes", TextOf(scene, "document.querySelector('nav.outils [data-trace][aria-pressed=true]')?.dataset.trace ?? 'courbes'"));
        ChooseOnPlan(scene, "l_1");
        scene.WaitFor("document.querySelector('.panneau .trace') !== null && document.querySelector('svg.canevas .poignee-courbure') !== null");
        Assert.AreEqual(string.Empty, TextOf(scene, "document.querySelector('.panneau .trace [aria-pressed=true]').dataset.trace"), "Du schéma.");
        scene.Script("document.querySelector('svg.canevas').dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', altKey: true, bubbles: true, cancelable: true }))");
        scene.WaitFor("document.querySelector('.editeur-topologie .annonce')?.textContent.startsWith('Courbure : ')");
        Settle(scene);
        scene.Picture($"schemas-elargis-cable-{suffix}");
        // Ce câble-là, droit ; le schéma reste courbe.
        scene.Script("document.querySelector('.panneau .trace [data-trace=droite]').click()");
        scene.WaitFor("document.querySelector('svg.canevas .poignee-courbure') === null");

        // La taille d'un équipement : trois tailles, le nom garde la sienne.
        ChooseOnPlan(scene, "d_sw");
        scene.WaitFor("document.querySelector('.panneau .taille') !== null");
        Assert.AreEqual("grand", TextOf(scene, "document.querySelector('.panneau .taille [aria-pressed=true]').dataset.taille"));
        Assert.AreEqual("Petit · 24 px|Normal · 38 px|Grand · 52 px", TextOf(scene, "[...document.querySelectorAll('.panneau .taille figcaption')].map((f) => f.textContent).join('|')"));
        if (width > 600)
        {
            Settle(scene);
            scene.Picture($"schemas-elargis-taille-{suffix}");
        }

        // « Forme ▾ » : les formes, puis les zones et annotations d'avant ; un nuage se pose d'un clic sur le plan.
        scene.Script("document.querySelector('nav.outils [data-outil=forme]').click()");
        scene.WaitFor("document.querySelector('.menu-formes') !== null");
        Assert.AreEqual("Zone|Zone ronde|Rectangle|Ellipse|Nuage|Cylindre", TextOf(scene, "[...document.querySelectorAll('.menu-formes .tuiles button')].map((b) => b.textContent.trim()).join('|')"));
        Assert.AreEqual("true", scene.Script("(() => { const m = document.querySelector('.menu-formes').getBoundingClientRect(); return m.left >= 0 && m.right <= innerWidth; })()"), "Le menu tient dans la fenêtre.");
        Settle(scene);
        scene.Picture($"schemas-elargis-forme-{suffix}");
        scene.Script("document.querySelector('.menu-formes [data-forme=nuage]').click()");
        // Près du haut du plan : à 470 pixels, le tiroir du volet en couvre le bas.
        var (x, y) = PointDe(scene, "svg.canevas", 0.04, 0.2);
        scene.Click(x, y);
        scene.WaitFor("[...document.querySelectorAll('svg.canevas g.objet-pose')].some((g) => g.getAttribute('aria-label') === 'Forme : Nuage')");

        // Ce qui est écrit : le format 2, le tracé courbe du schéma, l'image et sa place, le nuage ; rien d'autre de neuf.
        scene.Script("document.querySelector('.editeur-topologie').dispatchEvent(new KeyboardEvent('keydown', { key: 's', ctrlKey: true, bubbles: true }))");
        UiThread.Until(() => scene.Schemas.Read(id).Value.Text.Contains("nuage", StringComparison.Ordinal), TimeSpan.FromSeconds(20));
        var saved = JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!;
        Assert.AreEqual(2, saved["format"]!.GetValue<int>());
        Assert.IsTrue(saved["cablesCourbes"]!.GetValue<bool>());
        var image = saved["annotations"]!.AsArray().Single(n => n!["forme"]?.GetValue<string>() == "image")!;
        Assert.AreEqual(("batiment-b-rdc.svg", true, 0.85, true), (image["fichier"]!.GetValue<string>(), image["fond"]!.GetValue<bool>(), image["opacite"]!.GetValue<double>(), image["inverser"]!.GetValue<bool>()));
        Assert.AreEqual("droite", saved["liens"]!.AsArray().Single(l => l!["id"]!.GetValue<string>() == "l_1")!["forme"]!.GetValue<string>());
    }

    /// <summary>Un point d'un élément, en pixels de la page : `fx` et `fy` sont des fractions de sa largeur et de sa hauteur.</summary>
    private static (double X, double Y) PointDe(IslandScene scene, string selector, double fx, double fy)
    {
        var script = string.Create(CultureInfo.InvariantCulture, $"(() => {{ const r = document.querySelector({JsonSerializer.Serialize(selector)}).getBoundingClientRect(); return JSON.stringify([r.x + r.width * {fx}, r.y + r.height * {fy}]); }})()");
        var point = JsonSerializer.Deserialize<double[]>(JsonSerializer.Deserialize<string>(scene.Script(script))!)!;
        return (point[0], point[1]);
    }
}
