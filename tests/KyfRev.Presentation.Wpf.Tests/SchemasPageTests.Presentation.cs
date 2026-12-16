using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Modules.Schemas;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Schemas;

namespace KyfRev.Presentation.Wpf.Tests;

// Le mode présentation d'un schéma (planche 53B) : le plan seul à l'écran, en lecture, son cartouche en haut à droite, une
// pilule pour changer de vue ; « Sécurité » est la vue physique avec les pastilles de la revue. Et l'export : « Fond clair »
// en case cochée, le PDF par la fenêtre « Imprimer ».
public sealed partial class SchemasPageTests
{
    private static readonly bool[] OnThenOff = [true, false];
    private static readonly bool[] OnlyOff = [false];
    private const string Presenting = "document.querySelector('dialog.editeur-topologie').classList.contains('presente')";
    private const string Bubble = "[...document.querySelectorAll('[data-presentation=bulle] > *')].map((l) => l.textContent.trim()).join('|')";

    private static void PressInEditor(IslandScene scene, string key) =>
        scene.Script("document.querySelector('dialog.editeur-topologie').dispatchEvent(new KeyboardEvent('keydown', { key: '" + key + "', bubbles: true, cancelable: true }))");

    private static string Hidden(IslandScene scene) =>
        TextOf(scene, "['header.entete', 'nav.outils', '.socle', '.volet', '.plan .pied', '.pages', '.fenetre-pages', '.catalogue', '.mini-carte'].filter((s) => (document.querySelector(s)?.getBoundingClientRect().width ?? 0) > 0).join('|')");

    /// <summary>Le thème « Ardoise » (53A) : l'éditeur n'a pas de couleur à lui, il prend celles de l'application.</summary>
    [EngineTest]
    [DataRow(1280d)]
    [DataRow(470d)]
    public void The_schema_editor_takes_the_slate_theme_of_the_application(double width)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: ThemeKind.Slate);
        if (width < 600)
        {
            scene.Page.Height = 540;
            Narrow(scene);
        }
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        var slate = ThemeColors.For(ThemeKind.Slate);
        static string Css(TokenColor color) => color.ToString().ToUpperInvariant();
        string Variable(string name) => TextOf(scene, "getComputedStyle(document.documentElement).getPropertyValue('" + name + "').trim().toUpperCase()");
        Assert.AreEqual(Css(slate[ColorRole.Background]), Variable("--fond"));
        Assert.AreEqual(Css(slate[ColorRole.Surface]), Variable("--surface"));
        Assert.AreEqual(Css(slate[ColorRole.Primary]), Variable("--principale"));
        Assert.AreEqual(Css(slate[ColorRole.Text]), Variable("--texte"));
        Assert.AreEqual("DARK", Variable("--schema"));
        ChooseOnPlan(scene, "nas");
        Settle(scene);
        scene.Picture(FormattableString.Invariant($"schemas-ardoise-{width}"));
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"));
        if (width > 600)
        {
            scene.Script("document.querySelector('[data-outil=presenter]').click()");
            scene.WaitFor("document.querySelector('[data-presentation=pilule]') !== null");
            Settle(scene);
            scene.Picture("schemas-ardoise-presentation");
        }
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void Presenting_shows_the_plan_alone_read_only_with_its_title_block_and_a_pill_of_views(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        var id = OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        Settle(scene);
        var before = scene.Schemas.Read(id).Value.Text;

        // « Présenter » : barres, volet, pages, plateau et mini-carte se retirent ; le plan prend toute la vue.
        Assert.AreEqual("Présenter", TextOf(scene, "document.querySelector('header [data-outil=presenter]').textContent.trim()"));
        scene.Script("document.querySelector('header [data-outil=presenter]').click()");
        scene.WaitFor(Presenting + " && document.querySelector('[data-presentation=pilule]') !== null");
        Settle(scene);
        Assert.AreEqual(string.Empty, Hidden(scene));
        Assert.AreEqual("true", scene.Script("(() => { const p = document.querySelector('.plan').getBoundingClientRect(); return p.width === innerWidth && Math.abs(p.height - innerHeight) <= 1; })()"));
        Assert.AreEqual(
            "Salle serveurs|Schéma réseau · vue physique|Page|Page 1 · 1 / 1|Date|" + DateTime.Now.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + "|Révision|—",
            TextOf(scene, "[...document.querySelectorAll('[data-presentation=cartouche] b, [data-presentation=cartouche] span')].map((t) => t.textContent.trim()).join('|')"));
        Assert.AreEqual("true", scene.Script("(() => { const c = document.querySelector('[data-presentation=cartouche]').getBoundingClientRect(); return c.top >= 0 && c.top < 40 && innerWidth - c.right < 40 && c.left >= 0; })()"), "Le cartouche est en haut à droite.");
        Assert.AreEqual(
            "Physique|Logique et VLAN|Sécurité|Zoom arrière|Zoom avant|Tout voir|Trafic|Quitter Échap",
            TextOf(scene, "[...document.querySelectorAll('[data-presentation=pilule] button')].filter((b) => b.getBoundingClientRect().width > 0 && !b.classList.contains('niveau')).map((b) => b.getAttribute('aria-label') ?? b.textContent.replace(/\\s+/g, ' ').trim()).join('|')"));
        Assert.AreEqual("true", scene.Script("(() => { const p = document.querySelector('[data-presentation=pilule]').getBoundingClientRect(); return Math.abs((p.left + p.right) / 2 - innerWidth / 2) <= 1 && p.bottom <= innerHeight && p.height < 50; })()"));
        Assert.AreEqual("true", scene.Script("[...document.querySelectorAll('svg.canevas g.lien path.trait')].every((t) => Number(t.getAttribute('stroke-width')) >= 2)"), "Les câbles font 2 px au moins, pour la salle.");
        Assert.AreEqual("14.5px", TextOf(scene, "getComputedStyle(document.querySelector('svg.canevas g.equipement .nom')).fontSize"));
        scene.Picture($"schemas-presentation-{suffix}");

        // Lecture seule : un clic sur un équipement ouvre sa bulle (nom, adresse, rôle), sans le choisir.
        var (x, y) = PointDe(scene, "svg.canevas g.equipement[data-id=esxi] .icone", 0.5, 0.5);
        scene.Click(x, y);
        scene.WaitFor("document.querySelector('[data-presentation=bulle]') !== null");
        Assert.AreEqual("ESXi 1|Hôte VMware ESXi", TextOf(scene, Bubble));
        Assert.AreEqual(0, Count(scene, "svg.canevas g.equipement.choisi"));
        Settle(scene);
        scene.Picture($"schemas-presentation-bulle-{suffix}");

        // Le clic droit n'offre que « Simuler une panne » ; Échap ferme la simulation, puis seulement la présentation.
        scene.Script("document.querySelector('svg.canevas g.equipement[data-id=rout]').dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: 300, clientY: 300 }))");
        scene.WaitFor("document.querySelector('[data-presentation=menu]') !== null");
        Assert.AreEqual("Simuler une panne", TextOf(scene, "[...document.querySelectorAll('[data-presentation=menu] button')].map((b) => b.textContent.trim()).join('|')"));
        Assert.AreEqual(0, Count(scene, "[data-presentation=bulle]"));
        scene.Script("document.querySelector('[data-presentation=menu] button').click()");
        scene.WaitFor("document.querySelector('[data-bandeau-panne]') !== null && document.querySelector('[data-croix=rout]') !== null");
        Settle(scene);
        scene.Picture($"schemas-presentation-panne-{suffix}");
        PressInEditor(scene, "Escape");
        scene.WaitFor("document.querySelector('[data-bandeau-panne]') === null");
        Assert.AreEqual("true", scene.Script(Presenting));

        // L : la légende de la page, comme sur une image exportée.
        PressInEditor(scene, "l");
        scene.WaitFor("document.querySelector('[data-presentation=legende]') !== null");
        Assert.AreEqual("Réseau|Serveurs et virtualisation|Stockage|Réseaux extérieurs|Cuivre", TextOf(scene, "[...document.querySelectorAll('[data-presentation=legende] .ligne')].map((l) => l.textContent.trim()).join('|')"));
        Settle(scene);
        scene.Picture($"schemas-presentation-legende-{suffix}");
        PressInEditor(scene, "l");
        scene.WaitFor("document.querySelector('[data-presentation=legende]') === null");

        // « Sécurité » : la vue physique, avec les pastilles de la revue ; un clic sur une pastille dit le point en une phrase.
        scene.Script("document.querySelector('[data-presentation=pilule] [data-vue=securite]').click()");
        scene.WaitFor("document.querySelector('[data-presentation=pilule] [data-vue=securite]').getAttribute('aria-pressed') === 'true' && document.querySelectorAll('svg.canevas g.repere').length > 0");
        Assert.AreEqual("Schéma réseau · vue sécurité", TextOf(scene, "document.querySelector('[data-presentation=cartouche] .titres span').textContent"));
        Assert.AreEqual("nas:1|l_4:2", TextOf(scene, "[...document.querySelectorAll('svg.canevas g.repere')].map((r) => r.dataset.repere + ':' + r.querySelector('text').textContent).join('|')"));
        scene.Script("document.querySelector('svg.canevas g.repere').dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, cancelable: true, button: 0 }))");
        scene.WaitFor("document.querySelector('[data-presentation=bulle]') !== null");
        Assert.AreEqual("Point 1|« NAS 1 » est critique et tient par un seul câble.", TextOf(scene, Bubble));
        Settle(scene);
        scene.Picture($"schemas-presentation-securite-{suffix}");

        // « Logique et VLAN » se dessine sans changer la vue du schéma.
        scene.Script("document.querySelector('[data-presentation=pilule] [data-vue=logique]').click()");
        scene.WaitFor("document.querySelector('[data-presentation=cartouche] .titres span').textContent === 'Schéma réseau · vue logique et vlan'");
        Assert.AreEqual(0, Count(scene, "svg.canevas g.repere"));
        Assert.AreEqual(0, Count(scene, "[data-presentation=bulle]"));

        Assert.AreEqual(0, Count(scene, "[data-presentation=pages]"), "Une seule page : pas de bascule.");

        // Fenêtre étroite : les vues deviennent une liste, la pilule tient en 470 px.
        scene.Page.Width = 470;
        scene.Page.Height = 540;
        TestShell.Flush();
        Narrow(scene);
        Settle(scene);
        Assert.AreEqual("true", scene.Script("(() => { const p = document.querySelector('[data-presentation=pilule]').getBoundingClientRect(); const liste = document.querySelector('[data-presentation=pilule] select').getBoundingClientRect(); return p.left >= 0 && p.right <= innerWidth && liste.width > 0 && document.querySelector('[data-presentation=pilule] .vues').getBoundingClientRect().width === 0; })()"));
        Assert.AreEqual("logique", TextOf(scene, "document.querySelector('[data-presentation=pilule] select').value"));
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "Pas de défilement de côté.");
        scene.Picture($"schemas-presentation-etroit-{suffix}");

        // Échap ramène tout ; rien n'a été écrit dans le schéma.
        PressInEditor(scene, "Escape");
        scene.WaitFor("!" + Presenting + " && document.querySelector('header.entete').getBoundingClientRect().width > 0");
        Assert.AreEqual(0, Count(scene, "[data-presentation]"));
        Assert.AreEqual(before, scene.Schemas.Read(id).Value.Text);
        Assert.AreEqual("physique", JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!["vue"]?.GetValue<string>() ?? "physique");

        // P présente (F pose un pare-feu depuis la rangée 54) ; P ou F quitte ; en fenêtre étroite, « Présenter » est sous « Plus ».
        var devices = Count(scene, "svg.canevas g.equipement");
        PressInEditor(scene, "p");
        scene.WaitFor(Presenting);
        PressInEditor(scene, "f");
        scene.WaitFor("!" + Presenting);
        Assert.AreEqual(devices, Count(scene, "svg.canevas g.equipement"), "F, en présentation, la quitte sans rien poser");
        PressInEditor(scene, "p");
        scene.WaitFor(Presenting);
        PressInEditor(scene, "p");
        scene.WaitFor("!" + Presenting);
        scene.Script("document.querySelector('.ancre.plus > button').click()");
        scene.WaitFor("document.querySelector('.ancre.plus .menu [data-menu=presenter]') !== null");
        scene.Script("document.querySelector('.ancre.plus .menu [data-menu=presenter]').click()");
        scene.WaitFor(Presenting);
        scene.Script("document.querySelector('[data-presentation=pilule] [data-geste=quitter-presentation]').click()");
        scene.WaitFor("!" + Presenting);
    }

    [EngineTest]
    public void Arrows_turn_the_pages_of_a_presented_schema()
    {
        var schema = JsonNode.Parse(SalleAPannes())!.AsObject();
        schema["pages"] = new JsonArray(new JsonObject { ["id"] = "p1", ["nom"] = "Salle" }, new JsonObject { ["id"] = "p2", ["nom"] = "Annexe" });
        using var scene = new IslandScene(schema.ToJsonString());
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        Settle(scene);
        scene.Script("document.querySelector('header [data-outil=presenter]').click()");
        scene.WaitFor(Presenting);
        const string page = "document.querySelector('[data-presentation=cartouche] .case b').textContent";
        Assert.AreEqual("Salle · 1 / 2", TextOf(scene, page));
        PressInEditor(scene, "ArrowLeft");
        Assert.AreEqual("Salle · 1 / 2", TextOf(scene, page), "Les pages ne tournent pas en rond.");
        PressInEditor(scene, "ArrowRight");
        scene.WaitFor(page + " === 'Annexe · 2 / 2'");
        Assert.AreEqual(0, Count(scene, "svg.canevas g.equipement"));
        PressInEditor(scene, "ArrowRight");
        Assert.AreEqual("Annexe · 2 / 2", TextOf(scene, page));
        PressInEditor(scene, "ArrowLeft");
        scene.WaitFor(page + " === 'Salle · 1 / 2'");

        // La bascule de la pilule fait de même, et dit où l'on est ; au bout, sa flèche s'éteint.
        const string toggle = "[data-presentation=pages]";
        Assert.AreEqual("Salle|1 / 2", TextOf(scene, "[...document.querySelectorAll('" + toggle + " .page span')].map((t) => t.textContent.trim()).join('|')"));
        Assert.AreEqual("true|false", TextOf(scene, "[...document.querySelectorAll('" + toggle + " button')].map((b) => b.disabled).join('|')"));
        scene.Script("document.querySelector('" + toggle + " button[aria-label=\"Page suivante\"]').click()");
        scene.WaitFor(page + " === 'Annexe · 2 / 2'");
        Assert.AreEqual("Annexe|2 / 2", TextOf(scene, "[...document.querySelectorAll('" + toggle + " .page span')].map((t) => t.textContent.trim()).join('|')"));
        Assert.AreEqual("false|true", TextOf(scene, "[...document.querySelectorAll('" + toggle + " button')].map((b) => b.disabled).join('|')"));
        scene.Script("document.querySelector('" + toggle + " button[aria-label=\"Page précédente\"]').click()");
        scene.WaitFor(page + " === 'Salle · 1 / 2'");
        Settle(scene);
        scene.Picture("schemas-presentation-pages-clair");

        // Fenêtre étroite : la bascule garde ses flèches et le rang, et la pilule tient.
        scene.Page.Width = 470;
        scene.Page.Height = 540;
        TestShell.Flush();
        Narrow(scene);
        Settle(scene);
        Assert.AreEqual("true", scene.Script("(() => { const p = document.querySelector('[data-presentation=pilule]').getBoundingClientRect(); const rang = document.querySelector('" + toggle + " .rang').getBoundingClientRect(); return p.left >= 0 && p.right <= innerWidth && rang.width > 0 && document.querySelector('" + toggle + " .nom-page').getBoundingClientRect().width === 0 && [...document.querySelectorAll('[data-presentation=pilule] button')].every((b) => { const r = b.getBoundingClientRect(); return r.width === 0 || (r.left >= p.left && r.right <= p.right); }); })()"));
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"));
        scene.Picture("schemas-presentation-pages-etroit-clair");
    }

    [TestMethod]
    public async Task The_bridge_passes_the_presentation_on_to_the_window()
    {
        using var scene = new BridgeScene();
        var asked = new List<bool>();
        var bridge = new SchemaBridge(new SchemaUseCases(scene.Vaults.App.Host), scene.Picker, () => null, _ => { }) { Present = asked.Add };
        static async Task<JsonNode> SayAsync(SchemaBridge to, object arg) =>
            JsonNode.Parse((await to.ReceiveAsync(JsonSerializer.Serialize(new { kind = "call", id = 1, method = "presenterSchema", args = new[] { arg } })))!)!;

        Assert.IsTrue((await SayAsync(bridge, true))["ok"]!.GetValue<bool>());
        Assert.IsTrue((await SayAsync(bridge, false))["ok"]!.GetValue<bool>());
        CollectionAssert.AreEqual(OnThenOff, asked);

        // Autre chose qu'un oui ou un non : un appel mal formé. Sans fenêtre à prévenir, l'appel est accepté.
        var refused = await SayAsync(bridge, "oui");
        Assert.IsFalse(refused["ok"]!.GetValue<bool>());
        Assert.AreEqual(SchemaText.BadCall, refused["error"]!.GetValue<string>());
        var bare = new SchemaBridge(new SchemaUseCases(scene.Vaults.App.Host), scene.Picker, () => null, _ => { });
        Assert.IsTrue((await SayAsync(bare, true))["ok"]!.GetValue<bool>());
        CollectionAssert.AreEqual(OnThenOff, asked);
    }

    [TestMethod]
    public async Task The_bridge_tells_the_window_that_a_schema_is_being_edited()
    {
        using var scene = new BridgeScene();
        var asked = new List<bool>();
        var bridge = new SchemaBridge(new SchemaUseCases(scene.Vaults.App.Host), scene.Picker, () => null, _ => { }) { Editing = asked.Add };
        static async Task<JsonNode> SayAsync(SchemaBridge to, object arg) =>
            JsonNode.Parse((await to.ReceiveAsync(JsonSerializer.Serialize(new { kind = "call", id = 1, method = "editerSchema", args = new[] { arg } })))!)!;

        Assert.IsTrue((await SayAsync(bridge, true))["ok"]!.GetValue<bool>());
        Assert.IsTrue((await SayAsync(bridge, false))["ok"]!.GetValue<bool>());
        CollectionAssert.AreEqual(OnThenOff, asked);

        // Autre chose qu'un oui ou un non : un appel mal formé. Sans fenêtre à prévenir, l'appel est accepté.
        var refused = await SayAsync(bridge, "oui");
        Assert.IsFalse(refused["ok"]!.GetValue<bool>());
        Assert.AreEqual(SchemaText.BadCall, refused["error"]!.GetValue<string>());
        var bare = new SchemaBridge(new SchemaUseCases(scene.Vaults.App.Host), scene.Picker, () => null, _ => { });
        Assert.IsTrue((await SayAsync(bare, true))["ok"]!.GetValue<bool>());
        CollectionAssert.AreEqual(OnThenOff, asked);
    }

    [TestMethod]
    public void Presenting_takes_the_whole_screen_without_the_menu_and_gives_the_window_back()
    {
        var shell = new TestShell().Shell;
        shell.ShowWorkspace();

        shell.Present(true);
        Assert.IsTrue(shell.IsPresenting);
        Assert.IsTrue(shell.IsFullScreen);
        Assert.IsFalse(shell.IsMenuVisible, "Le menu s'en va avec la barre de titre.");
        shell.Present(true);
        Assert.IsTrue(shell.IsFullScreen);
        shell.Present(false);
        Assert.IsFalse(shell.IsPresenting);
        Assert.IsFalse(shell.IsFullScreen);
        Assert.IsTrue(shell.IsMenuVisible);

        // Déjà en plein écran avant de présenter : la fenêtre le reste après.
        shell.ToggleFullScreen();
        shell.Present(true);
        shell.Present(false);
        Assert.IsTrue(shell.IsFullScreen);
        Assert.IsTrue(shell.IsMenuVisible);

        // Échap, côté fenêtre : le plein écran s'en va, et le menu revient.
        shell.Present(true);
        shell.ExitFullScreen();
        Assert.IsFalse(shell.IsPresenting);
        Assert.IsFalse(shell.IsFullScreen);
        Assert.IsTrue(shell.IsMenuVisible);

        // Changer de vue quitte la présentation.
        shell.Present(true);
        shell.Navigate(shell.MainNavigation.First(item => item != shell.Current));
        Assert.IsFalse(shell.IsPresenting);
        Assert.IsFalse(shell.IsFullScreen);
    }

    [STATestMethod]
    public void The_page_gives_the_window_back_when_its_editor_closes()
    {
        using var scene = new BridgeScene();
        var asked = new List<bool>();
        using var page = new SchemasPageViewModel(new SchemaUseCases(scene.Vaults.App.Host), scene.Picker, new FakeOpener(), FakeEnvironment.WebData) { Present = asked.Add };
        Assert.IsNotNull(page.Bridge().Present);
        page.CloseIsland();
        CollectionAssert.AreEqual(OnlyOff, asked);
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void Export_offers_a_light_background_box_and_a_pdf_through_the_print_window(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        var folder = scene.Outside("Couleurs");
        Directory.CreateDirectory(folder);
        const string clear = "dialog[open] [data-couleurs] input[type=checkbox]";
        void Format(string value) =>
            scene.Script("[...document.querySelectorAll('dialog[open] input[type=radio]')].find((choix) => choix.value === '" + value + "').click()");

        scene.Script("document.querySelector('button.outil[title^=Exporter]').click()");
        scene.WaitFor("document.querySelector('" + clear + "') !== null");
        Assert.AreEqual("Image PNG|Image SVG|PDF|draw.io|Modèle complet|Configuration (texte)", TextOf(scene, "[...document.querySelectorAll('dialog[aria-labelledby=titre-export] .choix .nom')].map((n) => n.textContent.trim()).join('|')"));
        Assert.AreEqual("true", scene.Script("document.querySelector('" + clear + "').checked"), "« Fond clair » est coché au départ.");

        // PDF : la fenêtre « Imprimer » ; ni dossier à choisir, ni couleurs (une feuille est toujours claire).
        Format("pdf");
        scene.WaitFor("document.querySelector('" + clear + "') === null");
        Assert.AreEqual("Ouvrir « Imprimer »…", TextOf(scene, "document.querySelector('dialog[open] button[type=submit]').textContent.trim()"));
        Assert.AreEqual(2, Count(scene, "dialog[open] [data-feuille] input[type=checkbox]"));
        Format("json");
        scene.WaitFor("document.querySelector('dialog[open] [data-feuille]') === null");
        Assert.AreEqual(0, Count(scene, clear));

        // SVG, « Fond clair » décoché : l'image sort dans le thème à l'écran, sur son fond.
        Format("svg");
        scene.WaitFor("document.querySelector('" + clear + "') !== null");
        scene.Script("document.querySelector('" + clear + "').click()");
        scene.WaitFor("!document.querySelector('" + clear + "').checked");
        Assert.AreEqual("Choisir le dossier…", TextOf(scene, "document.querySelector('dialog[open] button[type=submit]').textContent.trim()"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-export-couleurs-{suffix}");
        scene.Picker.Answers.Enqueue(folder);
        scene.Script("document.querySelector('dialog[aria-labelledby=titre-export] form').requestSubmit()");
        UiThread.Until(() => Directory.GetFiles(folder, "*.svg").Length == 1, TimeSpan.FromSeconds(30));
        var themed = File.ReadAllText(Directory.GetFiles(folder, "*.svg").Single());
        var background = TextOf(scene, "getComputedStyle(document.documentElement).getPropertyValue('--fond').trim()");
        Assert.AreNotEqual(string.Empty, background);
        StringAssert.Contains(themed, "<rect data-fond=\"\"", StringComparison.Ordinal);
        StringAssert.Contains(themed, "fill=\"" + background + "\"/>", StringComparison.Ordinal);
        Assert.IsFalse(themed.Contains("var(--", StringComparison.Ordinal), "Le fichier ne dépend plus de la page.");

        // Coché : l'image claire de toujours, sans fond ajouté.
        scene.Script("document.querySelector('button.outil[title^=Exporter]').click()");
        scene.WaitFor("document.querySelector('" + clear + "') !== null");
        Assert.AreEqual("true", scene.Script("document.querySelector('" + clear + "').checked"));
        Format("svg");
        scene.Picker.Answers.Enqueue(folder);
        scene.Script("document.querySelector('dialog[aria-labelledby=titre-export] form').requestSubmit()");
        UiThread.Until(() => Directory.GetFiles(folder, "*.svg").Length == 2, TimeSpan.FromSeconds(30));
        var light = Directory.GetFiles(folder, "*.svg").Select(File.ReadAllText).Single(text => text != themed);
        Assert.IsFalse(light.Contains("data-fond", StringComparison.Ordinal));
        Assert.IsFalse(light.Contains("var(--", StringComparison.Ordinal));
    }
}
