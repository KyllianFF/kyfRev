using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Modules.Schemas;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Schemas;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// La planche 35A : le dossier technique d'un schéma, composé dans l'îlot, et ce que l'application en fait : la fenêtre
/// « Imprimer » pour le PDF, une page web d'un seul fichier, ou un dossier Markdown, le tout sans rien écraser ni envoyer.
/// </summary>
public sealed partial class SchemasPageTests
{
    /// <summary>Un dossier court : un titre, un tableau, une image d'une page du schéma.</summary>
    private const string DossierText = "# Lycée — dossier technique\n\n<!-- kyfrev saut-de-page -->\n\n## 1. Pages du schéma\n\n![Lycée](images/schema-1.png)\n\n| Réseau | VLAN |\n| --- | --- |\n| 10.0.10.0/24 | 10 |\n";

    [TestMethod]
    public async Task The_bridge_reads_the_citing_sheets_and_hands_a_well_formed_dossier_to_the_app()
    {
        using var scene = new BridgeScene();
        var image = OnePixel;
        var asked = new List<DossierRequest>();
        var bridge = new SchemaBridge(new SchemaUseCases(scene.Vaults.App.Host), scene.Picker, () => null, _ => { },
            linkedSheets: id => Task.FromResult<IReadOnlyList<LinkedSheet>>(id == "s_lu" ? [new LinkedSheet("VLAN et trunks", "Un trunk…")] : []),
            dossier: request =>
            {
                asked.Add(request);
                return Task.FromResult<string?>(request.Format == "pdf" ? null : "écrit");
            });
        async Task<JsonObject> Call(string method, params object[] args) =>
            JsonNode.Parse((await bridge.ReceiveAsync(JsonSerializer.Serialize(new { kind = "call", id = 9, method, args })))!)!.AsObject();

        // Les fiches qui citent le schéma : leur titre et leur texte, pour l'annexe.
        var cited = (await Call("fichesDuSchema", "s_lu"))["value"]!.AsArray();
        Assert.AreEqual("VLAN et trunks", cited.Single()!["titre"]!.GetValue<string>());
        Assert.AreEqual("Un trunk…", cited.Single()!["corps"]!.GetValue<string>());
        Assert.IsEmpty((await Call("fichesDuSchema", "s_autre"))["value"]!.AsArray());
        Assert.IsEmpty((await scene.CallAsync("fichesDuSchema", "s_lu")).AsArray(), "Sans rien pour les lire, aucune.");

        // Le dossier : le format, le dossier choisi, le titre, le texte et les images, tels quels ; le PDF ne dit rien de plus.
        var written = await Call("dossierTechnique", "markdown", "C:\\Dossiers", "Lycée", DossierText, new[] { new[] { "images/schema-1.png", image } });
        Assert.AreEqual("écrit", written["value"]!.GetValue<string>());
        Assert.AreEqual(new DossierRequest("markdown", "C:\\Dossiers", "Lycée", DossierText, asked[0].Images), asked[0]);
        Assert.AreEqual("images/schema-1.png", asked[0].Images.Single().Key);
        CollectionAssert.AreEqual(Convert.FromBase64String(image), asked[0].Images.Single().Value);
        var printed = await Call("dossierTechnique", "pdf", string.Empty, "Lycée", DossierText, Array.Empty<string[]>());
        Assert.IsTrue(printed["ok"]!.GetValue<bool>());
        Assert.IsNull(printed["value"]);
        Assert.IsTrue((await Call("dossierTechnique", "web", "C:\\Dossiers", "Lycée", DossierText, Array.Empty<string[]>()))["ok"]!.GetValue<bool>());

        // Un format inconnu, un texte vide ou trop long, un dossier manquant, une image mal nommée, illisible ou qui n'est
        // pas un PNG, trop d'images : refusé, rien ne part.
        object[][] wrong =
        [
            ["docx", "C:\\D", "Lycée", DossierText, Array.Empty<string[]>()],
            ["markdown", "C:\\D", "Lycée", string.Empty, Array.Empty<string[]>()],
            ["markdown", "C:\\D", "Lycée", new string('a', SchemaBridge.DossierTextLimit + 1), Array.Empty<string[]>()],
            ["web", string.Empty, "Lycée", DossierText, Array.Empty<string[]>()],
            ["markdown", "C:\\D", "Lycée", DossierText],
            ["markdown", "C:\\D", "Lycée", DossierText, "pas une liste"],
            ["markdown", "C:\\D", "Lycée", DossierText, new[] { new[] { "../schema-1.png", image } }],
            ["markdown", "C:\\D", "Lycée", DossierText, new[] { new[] { "images/schema-1.png", Convert.ToBase64String("<svg/>"u8.ToArray()) } }],
            ["markdown", "C:\\D", "Lycée", DossierText, new[] { new[] { "images/schema-1.png" } }],
            ["markdown", "C:\\D", "Lycée", DossierText, new[] { "images/schema-1.png" }],
            ["markdown", "C:\\D", "Lycée", DossierText, new[] { new[] { "images/schema-1.png", "pas du base64 !" } }],
            ["markdown", "C:\\D", "Lycée", DossierText, Enumerable.Range(1, SchemaBridge.PrintedPagesLimit + 1).Select(n => new[] { $"images/schema-{n}.png", image }).ToArray()],
        ];
        foreach (var bad in wrong)
        {
            Assert.IsFalse((await Call("dossierTechnique", bad))["ok"]!.GetValue<bool>(), JsonSerializer.Serialize(bad).Length > 300 ? "trop" : JsonSerializer.Serialize(bad));
        }
        Assert.HasCount(3, asked);

        // Sans rien pour le sortir, l'appel est refusé comme un appel inconnu.
        var refused = await scene.AnswerAsync(JsonSerializer.Serialize(new { kind = "call", id = 5, method = "dossierTechnique", args = new object[] { "pdf", string.Empty, "Lycée", DossierText, Array.Empty<string[]>() } }));
        Assert.AreEqual(SchemaText.BadCall, refused["error"]!.GetValue<string>());
    }

    [STATestMethod]
    public void The_page_prints_the_dossier_writes_its_web_page_and_its_markdown_folder_and_never_replaces_anything()
    {
        using var ui = new UiThread();
        using var scene = new BridgeScene();
        var schemas = new SchemaUseCases(scene.Vaults.App.Host);
        using var page = new SchemasPageViewModel(schemas, scene.Picker, new FakeOpener(), FakeEnvironment.WebData, new OnePrinter())
        {
            Time = new FixedTime(new DateTimeOffset(2026, 11, 28, 14, 2, 0, TimeSpan.FromHours(1))),
        };
        var png = Convert.FromBase64String(OnePixel);
        KeyValuePair<string, byte[]>[] images = [new("images/schema-1.png", png)];
        var outside = scene.Vaults.PathOf("Dossiers");
        Directory.CreateDirectory(outside);

        // PDF : la fenêtre « Imprimer » s'ouvre sur le dossier, en A4 ; fermée sans imprimer, rien n'est dit.
        var printing = page.DossierAsync(new DossierRequest("pdf", string.Empty, "Lycée — dossier technique", DossierText, images));
        Assert.IsTrue(page.Print.IsOpen);
        Assert.AreEqual("Imprimer « Lycée — dossier technique »", page.Print.Title);
        Assert.IsTrue(page.Print.IsSheet);
        Assert.AreEqual("A4", page.Print.Format.Format.ToString());
        Assert.IsTrue(page.Print.Reading!.ReadImage("images/schema-1.png").Succeeded, "L'image vient de l'appel.");
        Assert.IsFalse(page.Print.Reading.ReadImage("images/schema-2.png").Succeeded);
        Assert.IsFalse(page.Print.Reading.ReadImage("../../Windows/win.ini").Succeeded, "Rien du disque.");
        page.Print.Close();
        TestShell.Flush();
        Assert.IsTrue(printing.IsCompleted);
        Assert.IsNull(printing.Result);
        // Une autre impression arrive pendant qu'une fenêtre est ouverte : la première n'imprimera pas.
        var first = page.DossierAsync(new DossierRequest("pdf", string.Empty, "Un", DossierText, []));
        var second = page.PrintPictureAsync("Deux", png);
        Assert.IsTrue(first.IsCompleted);
        Assert.IsNull(first.Result);
        page.Print.Close();
        TestShell.Flush();
        Assert.IsNull(second.Result);

        // La page web : un seul fichier, l'image intégrée, rien à charger d'ailleurs.
        var web = page.DossierAsync(new DossierRequest("web", outside, "Lycée — dossier technique", DossierText, images));
        UiThread.Until(() => web.IsCompleted, TimeSpan.FromSeconds(20));
        var file = Path.Combine(outside, "Lycée — dossier technique.html");
        Assert.AreEqual(SchemaText.DossierPageSaved(file), web.Result);
        var html = File.ReadAllText(file);
        StringAssert.Contains(html, "src=\"data:image/png;base64," + OnePixel + "\"", StringComparison.Ordinal);
        Assert.IsFalse(html.Contains("data-coffre", StringComparison.Ordinal));
        StringAssert.Contains(html, "default-src 'none'", StringComparison.Ordinal);
        StringAssert.Contains(html, "10.0.10.0/24", StringComparison.Ordinal);
        StringAssert.Contains(html, "28 novembre 2026", StringComparison.Ordinal);
        // Une image que l'appel ne donne pas n'est pas cherchée ailleurs : elle est retirée.
        var without = page.DossierPage(new DossierRequest("web", outside, "Sans", DossierText, []));
        Assert.IsFalse(without.Contains("data-coffre", StringComparison.Ordinal));
        Assert.IsFalse(without.Contains("data:image/png", StringComparison.Ordinal));

        // Le Markdown : un dossier neuf, le texte et l'image ; le second prend « (2) ».
        var markdown = page.DossierAsync(new DossierRequest("markdown", outside, "Lycée", DossierText, images));
        UiThread.Until(() => markdown.IsCompleted, TimeSpan.FromSeconds(20));
        var folder = Path.Combine(outside, "Lycée");
        Assert.AreEqual(SchemaText.DossierSaved(folder), markdown.Result);
        Assert.AreEqual(DossierText, File.ReadAllText(Path.Combine(folder, "Lycée.md")));
        CollectionAssert.AreEqual(png, File.ReadAllBytes(Path.Combine(folder, "images", "schema-1.png")));
        var again = page.DossierAsync(new DossierRequest("markdown", outside, "Lycée", DossierText, images));
        UiThread.Until(() => again.IsCompleted, TimeSpan.FromSeconds(20));
        Assert.AreEqual(SchemaText.DossierSaved(Path.Combine(outside, "Lycée (2)")), again.Result);

        // Dans le coffre : refusé, et le refus devient l'erreur de l'appel.
        var inside = page.DossierAsync(new DossierRequest("markdown", scene.Vaults.PathOf("Coffre"), "Lycée", DossierText, images));
        UiThread.Until(() => inside.IsCompleted, TimeSpan.FromSeconds(20));
        Assert.IsInstanceOfType<InvalidOperationException>(inside.Exception?.InnerException);
        Assert.ThrowsExactly<ArgumentNullException>(() => page.DossierAsync(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => page.DossierPage(null!));
    }

    [TestMethod]
    public async Task The_sheets_citing_a_schema_come_with_their_text_and_nothing_else()
    {
        using var scene = new BridgeScene();
        var app = scene.Vaults.App;
        var schemas = new SchemaUseCases(app.Host);
        var id = (await scene.CallAsync("creerSchema", Text))["id"]!.GetValue<string>();
        var sheet = app.Sheets.Create(null, "VLAN et trunks", null).Value;
        var opened = app.Sheets.Open(sheet).Value;
        Assert.IsTrue(app.Editing.Save(sheet, $"Un trunk transporte plusieurs VLAN.\n\n```reseau\nschema: {id}\n```\n", opened.Fingerprint, 7).Succeeded);
        _ = app.Sheets.Create(null, "Sans schéma", null).Value;

        var cited = SchemasPageViewModel.SheetsCiting(schemas, app.Sheets, id);
        Assert.AreEqual("VLAN et trunks", cited.Single().Title);
        StringAssert.Contains(cited.Single().Body, "Un trunk transporte plusieurs VLAN.", StringComparison.Ordinal);
        Assert.IsEmpty(SchemasPageViewModel.SheetsCiting(schemas, app.Sheets, "s_inconnu"));

        // Le pont de la vue les lit avec ce qu'on lui donne ; sans rien, aucune.
        using var page = new SchemasPageViewModel(schemas, scene.Picker, new FakeOpener(), FakeEnvironment.WebData) { LinkedSheets = schema => SchemasPageViewModel.SheetsCiting(schemas, app.Sheets, schema) };
        var answer = JsonNode.Parse((await page.Bridge().ReceiveAsync(JsonSerializer.Serialize(new { kind = "call", id = 3, method = "fichesDuSchema", args = new[] { id } })))!)!;
        Assert.AreEqual("VLAN et trunks", answer["value"]![0]!["titre"]!.GetValue<string>());
        using var bare = scene.Page();
        var none = JsonNode.Parse((await bare.Bridge().ReceiveAsync(JsonSerializer.Serialize(new { kind = "call", id = 4, method = "fichesDuSchema", args = new[] { id } })))!)!;
        Assert.IsEmpty(none["value"]!.AsArray());
        Assert.ThrowsExactly<ArgumentNullException>(() => SchemasPageViewModel.SheetsCiting(null!, app.Sheets, id));
        Assert.ThrowsExactly<ArgumentNullException>(() => SchemasPageViewModel.SheetsCiting(schemas, null!, id));
    }

    /// <summary>
    /// Le menu « Exporter… » du Détail reste ouvert juste après l'ouverture du Détail. Le Détail, plus haut que la fenêtre, fait
    /// paraître la barre de défilement de la page, que le moteur signalait comme un redimensionnement : sa place est désormais
    /// toujours gardée, et seul un vrai changement de largeur referme le menu. La main qui passe à l'application ne le referme
    /// pas ; la fenêtre de kyfRev qui perd la main, si.
    /// </summary>
    [EngineTest]
    public void The_export_menu_of_the_detail_stays_open_after_the_detail_opens()
    {
        using var scene = new IslandScene(LyceePanne);
        scene.Page.Width = 1056;
        scene.Page.Height = 820;
        TestShell.Flush();
        UiThread.Until(() => scene.Script("document.documentElement.clientWidth") == "1056", TimeSpan.FromSeconds(30));
        scene.WaitFor("document.querySelector('li.carte button.apercu') !== null");
        // Le redimensionnement voulu ci-dessus est signalé à l'image suivante : on le laisse passer avant de compter.
        Pause(TimeSpan.FromSeconds(1));
        scene.Script("window.__redimensionnements = 0; window.__vus = []; window.addEventListener('resize', () => { window.__redimensionnements++; window.__vus.push(`${innerWidth}x${innerHeight}`); })");
        scene.Script("document.querySelector('li.carte button.apercu').click()");
        scene.WaitFor("document.querySelector('.grand-apercu svg') !== null");
        Assert.AreEqual("true", scene.Script("document.body.scrollHeight > document.body.clientHeight"), "le Détail est plus haut que la fenêtre : la page défile");
        const string ouvert = "document.querySelector('.menu[role=menu]') !== null";
        scene.Script("[...document.querySelectorAll('.entete-lecture button')].find((b) => b.textContent.includes('Exporter')).click()");
        scene.WaitFor(ouvert);

        // Le temps que la vue se réarrange : le menu ne se referme pas, et la page n'a pas été redimensionnée.
        Pause(TimeSpan.FromSeconds(2));
        Assert.AreEqual("true", scene.Script(ouvert), "le menu reste ouvert");
        Assert.AreEqual("0", scene.Script("window.__redimensionnements"), "la barre de défilement qui paraît ne redimensionne plus la page : " + scene.Script("JSON.stringify(window.__vus)"));

        // Un « redimensionnement » sans changement de largeur, ou presque : le menu reste.
        scene.Script("window.dispatchEvent(new Event('resize'))");
        TestShell.Flush();
        Assert.AreEqual("true", scene.Script(ouvert), "rien n'a changé de taille : le menu reste");

        // La main passe à l'application, dans la même fenêtre : le menu reste ; la fenêtre perd la main : il se referme.
        scene.Script("window.dispatchEvent(new Event('blur'))");
        TestShell.Flush();
        Assert.AreEqual("true", scene.Script(ouvert));
        scene.Page.Island!.WindowDeactivated();
        scene.WaitFor("document.querySelector('.menu[role=menu]') === null");

        // Rouvert, il se referme quand la largeur change vraiment.
        scene.Script("[...document.querySelectorAll('.entete-lecture button')].find((b) => b.textContent.includes('Exporter')).click()");
        scene.WaitFor(ouvert);
        scene.Page.Width = 900;
        TestShell.Flush();
        UiThread.Until(() => scene.Script("document.querySelector('.menu[role=menu]') === null") == "true", TimeSpan.FromSeconds(30));
    }

    /// <summary>Laisse la page et la fenêtre travailler un moment.</summary>
    private static void Pause(TimeSpan duration)
    {
        var end = DateTime.UtcNow + duration;
        while (DateTime.UtcNow < end)
        {
            TestShell.Flush();
        }
    }

    /// <summary>
    /// La fenêtre du dossier dans l'îlot, aux largeurs et thèmes de la planche : 1 056 px en clair (l'aperçu à droite, les
    /// vignettes), 470 px en sombre (l'aperçu sous les choix, une feuille à la fois). Le contenu se réordonne au clavier, et le
    /// dossier Markdown s'écrit avec ses images.
    /// </summary>
    [EngineTest]
    [DataRow(ThemeKind.Light, 1056)]
    [DataRow(ThemeKind.Dark, 470)]
    public void The_dossier_window_composes_previews_reorders_and_writes_the_markdown_folder(ThemeKind theme, int width)
    {
        using var scene = new IslandScene(LyceePanne, theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        scene.Page.Width = width;
        scene.Page.Height = 820;
        TestShell.Flush();
        if (width <= 470)
        {
            Narrow(scene);
        }
        scene.WaitFor("document.querySelector('li.carte button.apercu') !== null");
        scene.Script("document.querySelector('li.carte button.apercu').click()");
        scene.WaitFor("document.querySelector('.grand-apercu svg') !== null");

        // Large : « Exporter… › Dossier technique… » ; étroit : sous « Plus ».
        if (width > 780)
        {
            // Le Détail referme son menu quand sa vue se réarrange juste après l'ouverture (CI) : il se rouvre jusqu'à se lire.
            const string entrees = "[...document.querySelectorAll('.menu [role=menuitem]')].map((e) => e.textContent.trim().replace(/\\s+/g, ' ')).join('|')";
            const string attendu = "Le schéma… PNG, SVG, draw.io, modèle|Dossier technique… PDF, page web, Markdown";
            UiThread.Until(() =>
            {
                if (scene.Script("document.querySelector('.menu[role=menu]') === null") == "true")
                {
                    scene.Script("[...document.querySelectorAll('.entete-lecture button')].find((b) => b.textContent.includes('Exporter')).click()");
                }
                var patience = DateTime.UtcNow.AddSeconds(2);
                while (DateTime.UtcNow < patience && JsonSerializer.Deserialize<string>(scene.Script(entrees)) != attendu)
                {
                    TestShell.Flush();
                }
                return JsonSerializer.Deserialize<string>(scene.Script(entrees)) == attendu;
            }, TimeSpan.FromSeconds(30));
        }
        else
        {
            scene.Script("[...document.querySelectorAll('.entete-lecture button')].find((b) => b.textContent.includes('Plus')).click()");
            scene.WaitFor("document.querySelector('.menu[role=menu]') !== null");
        }
        // L'entrée attend que la vue ait fini ce qu'elle faisait (la lecture du schéma). La vue, en se mettant à jour, peut
        // refermer le menu ou avaler le clic (la CI est plus lente) : menu, entrée et fenêtre se redonnent jusqu'à ce qu'elle s'ouvre.
        var bouton = width > 780 ? "Exporter" : "Plus";
        const string entree = "[...document.querySelectorAll('.menu [role=menuitem]')].find((e) => e.textContent.includes('Dossier technique'))";
        const string ouverte = "document.querySelector('dialog[open] .parties') !== null";
        UiThread.Until(() =>
        {
            if (scene.Script(ouverte) == "true")
            {
                return true;
            }
            if (scene.Script("document.querySelector('.menu[role=menu]') === null") == "true")
            {
                scene.Script("[...document.querySelectorAll('.entete-lecture button')].find((b) => b.textContent.includes('" + bouton + "')).click()");
            }
            else if (scene.Script(entree + "?.disabled === false") == "true")
            {
                scene.Script(entree + ".click()");
            }
            var patience = DateTime.UtcNow.AddSeconds(2);
            while (DateTime.UtcNow < patience && scene.Script(ouverte) != "true")
            {
                TestShell.Flush();
            }
            return scene.Script(ouverte) == "true";
        }, TimeSpan.FromSeconds(40));
        scene.WaitFor("document.querySelector('dialog[open] .grande .papier') !== null");

        // Le contenu de la planche, dans son ordre, coché par défaut sauf les fiches liées et le diagnostic, chacun compté.
        var rows = JsonSerializer.Deserialize<string>(scene.Script("[...document.querySelectorAll('dialog[open] .partie')].map((p) => (p.querySelector('input').checked ? '■ ' : '□ ') + p.querySelector('.nom').textContent + ' ' + p.querySelector('.compte').textContent).join('|')"))!;
        Assert.AreEqual("■ Page de garde et sommaire |■ Pages du schéma 1|■ Plan d'adressage 3 réseaux|■ VLAN 4|■ Inventaire 7 équipements|■ Ports par switch 3 switchs|■ Configurations jointes 0|□ Fiches liées 0|□ Diagnostic " + JsonSerializer.Deserialize<string>(scene.Script("document.querySelectorAll('dialog[open] .partie .compte')[8].textContent")), rows);
        Assert.AreEqual("Réseau du lycée — dossier technique", JsonSerializer.Deserialize<string>(scene.Script("document.querySelector('dialog[open] input.champ').value")));
        Assert.AreEqual("Enregistrer le PDF…", JsonSerializer.Deserialize<string>(scene.Script("document.querySelector('dialog[open] button[type=submit]').textContent.trim()")));
        StringAssert.StartsWith(JsonSerializer.Deserialize<string>(scene.Script("document.querySelector('dialog[open] .titre-apercu span').textContent")), "8 pages A4 · les pages du schéma en paysage", StringComparison.Ordinal);

        // Le papier reste blanc, même en sombre : comme il s'imprime.
        var paper = JsonSerializer.Deserialize<string>(scene.Script("getComputedStyle(document.querySelector('dialog[open] .grande .papier')).backgroundColor"));
        var light = ThemeColors.For(ThemeKind.Light)[ColorRole.Surface];
        Assert.AreEqual(FormattableString.Invariant($"rgb({light.R}, {light.G}, {light.B})"), paper, "le papier du thème clair");
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "rien ne déborde sur le côté");
        if (width > 780)
        {
            Assert.AreEqual("8", scene.Script("document.querySelectorAll('dialog[open] .vignette').length"));
            scene.Script("document.querySelectorAll('dialog[open] .vignette')[3].click()");
            scene.WaitFor("document.querySelector('dialog[open] .grande .entete-feuille')?.textContent.includes(\"Plan d'adressage\") === true");
            scene.WaitFor("document.getAnimations().length === 0");
            scene.Picture($"dossier-technique-{width}-{suffix}");
        }
        else
        {
            // L'aperçu passe sous les choix ; les flèches défilent une feuille à la fois, et le bas reste visible.
            scene.WaitFor("document.getAnimations().length === 0");
            scene.Picture($"dossier-technique-{width}-{suffix}-ouverte");
            Assert.AreEqual("true", scene.Script("document.querySelector('dialog[open] .apercu').getBoundingClientRect().top >= document.querySelector('dialog[open] .parties').getBoundingClientRect().bottom"));
            scene.Script("document.querySelector('dialog[open] .defile button[aria-label=\"Feuille suivante\"]').click()");
            scene.WaitFor("document.querySelector('dialog[open] .defile span').textContent.startsWith('Sommaire · 2 sur 8')");
            Assert.AreEqual("true", scene.Script("(() => { const b = document.querySelector('dialog[open] .actions.bas').getBoundingClientRect(); return b.bottom <= innerHeight + 1; })()"), "Annuler et Enregistrer restent en bas");
            scene.WaitFor("document.getAnimations().length === 0");
            scene.Picture($"dossier-technique-{width}-{suffix}");
            scene.Script("document.querySelector('dialog[open] .apercu').scrollIntoView()");
            scene.WaitFor("document.getAnimations().length === 0");
            scene.Picture($"dossier-technique-{width}-{suffix}-apercu");
        }

        // Au clavier : Alt+flèche bas descend les VLAN d'un cran, et le dit ; la garde ne bouge pas.
        scene.Script("document.getElementById('partie-vlan').focus()");
        scene.Script("document.activeElement.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', altKey: true, bubbles: true, cancelable: true }))");
        scene.WaitFor("[...document.querySelectorAll('dialog[open] .partie .nom')].map((n) => n.textContent).join('|').startsWith(\"Page de garde et sommaire|Pages du schéma|Plan d'adressage|Inventaire|VLAN\")");
        // La fenêtre redonne la main à la ligne déplacée un instant après : on attend qu'elle l'ait, puis la touche va droit à
        // la ligne voulue (sur la CI, plus lente, un focus donné trop tôt revenait aux VLAN, qui remontaient).
        scene.WaitFor("document.activeElement?.id === 'partie-vlan' && document.getAnimations().length === 0");
        scene.Script("(() => { const ligne = document.getElementById('partie-schema'); ligne.focus(); ligne.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowUp', altKey: true, bubbles: true, cancelable: true })); })()");
        Assert.AreEqual("\"Page de garde et sommaire\"", scene.Script("document.querySelector('dialog[open] .partie .nom').textContent"));

        StringAssert.StartsWith(
            JsonSerializer.Deserialize<string>(scene.Script("[...document.querySelectorAll('dialog[open] .partie .nom')].map((n) => n.textContent).join('|')")),
            "Page de garde et sommaire|Pages du schéma|Plan d'adressage|Inventaire|VLAN",
            StringComparison.Ordinal);
        StringAssert.Contains(JsonSerializer.Deserialize<string>(scene.Script("document.querySelector('dialog[open] [aria-live=polite]').textContent")), "VLAN : place 5 sur 9", StringComparison.Ordinal);

        // Markdown, puis le dossier choisi : le texte et l'image de la page du schéma y sont écrits.
        scene.Script("document.querySelector('dialog[open] input[value=markdown]').click()");
        scene.WaitFor("document.querySelector('dialog[open] button[type=submit]').textContent.includes('Enregistrer le dossier')");
        var folder = scene.Outside("Dossiers-" + suffix);
        Directory.CreateDirectory(folder);
        scene.Picker.Answers.Enqueue(folder);
        scene.Script("document.querySelector('dialog[open] form').requestSubmit()");
        var written = Path.Combine(folder, "Réseau du lycée — dossier technique");
        UiThread.Until(() => File.Exists(Path.Combine(written, "images", "schema-1.png")) && File.Exists(Path.Combine(written, "Réseau du lycée — dossier technique.md")), TimeSpan.FromSeconds(30));
        var text = File.ReadAllText(Path.Combine(written, "Réseau du lycée — dossier technique.md"));
        StringAssert.Contains(text, "## 2. Plan d'adressage", StringComparison.Ordinal);
        StringAssert.Contains(text, "## 4. VLAN", StringComparison.Ordinal);
        StringAssert.Contains(text, "| 10.0.20.0/24 | 20 | ELEVES |", StringComparison.Ordinal);
        StringAssert.Contains(text, "![Réseau du lycée](images/schema-1.png)", StringComparison.Ordinal);
        StringAssert.Contains(text, "<!-- kyfrev saut-de-page -->", StringComparison.Ordinal);
        scene.WaitFor("document.querySelector('.annonces [role=status]')?.textContent.includes('Dossier technique enregistré') === true");
    }

    /// <summary>Une horloge arrêtée.</summary>
    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.CreateCustomTimeZone("essai", now.Offset, "essai", "essai");
    }
}
