using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>Les retours sur les pages d'un schéma (30A) : les parcourir en lecture, un câble d'une page à l'autre, le renvoi déplacé.</summary>
public sealed partial class SchemasPageTests
{
    /// <summary>Les onglets du sélecteur de la vue Schémas, la page montrée suivie d'une étoile.</summary>
    private static string ReadTabs(IslandScene scene) =>
        JsonSerializer.Deserialize<string>(scene.Script("[...document.querySelectorAll('.selecteur-pages [role=tab]')].map((o) => o.childNodes[0].textContent.trim() + (o.getAttribute('aria-selected') === 'true' ? '*' : '')).join('|')"))!;

    private static string Figure(IslandScene scene) =>
        JsonSerializer.Deserialize<string>(scene.Script("document.querySelector('figure.grand-apercu').textContent"))!;

    /// <summary>Un point de l'élément où lui seul est sous le pointeur.</summary>
    private static double[] Grip(IslandScene scene, string selector) =>
        JsonSerializer.Deserialize<double[]?>(JsonSerializer.Deserialize<string>(scene.Script(
            "(() => { const e = document.querySelector('" + selector + "'); const r = e.getBoundingClientRect(); for (const fy of [0.5, 0.35, 0.65]) for (const fx of [0.5, 0.35, 0.65, 0.2, 0.8]) { const x = r.x + r.width * fx, y = r.y + r.height * fy; const s = document.elementFromPoint(x, y); if (s && (s === e || e.contains(s))) return JSON.stringify([x, y]); } return JSON.stringify(null); })()"))!)
        ?? throw new AssertFailedException($"aucun point de « {selector} » sous le pointeur");

    private static void KeyOn(IslandScene scene, string key, bool shift = false) =>
        scene.Script("document.activeElement.dispatchEvent(new KeyboardEvent('keydown', { key: '" + key + "', shiftKey: " + (shift ? "true" : "false") + ", bubbles: true, cancelable: true }))");

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void The_detail_of_a_schema_reads_each_of_its_pages(ThemeKind theme)
    {
        using var scene = new IslandScene(Lycee, theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        var model = (SchemasPageViewModel)scene.Page.DataContext;
        // La carte le dit, une fois le schéma lu : « 10 équipements · 6 liens · 4 pages ».
        scene.WaitFor("document.querySelector('li.carte .meta')?.textContent.includes('4 pages') === true");

        // Le détail montre la première page, et le sélecteur des quatre, juste au-dessus de l'aperçu, à droite.
        scene.Script("document.querySelector('li.carte button.apercu').click()");
        scene.WaitFor("document.querySelector('.selecteur-pages') !== null");
        Assert.AreEqual("Étage 1*|Étage 2|Salle serveurs|Site distant", ReadTabs(scene));
        StringAssert.Contains(Figure(scene), "PC-Accueil", StringComparison.Ordinal);
        Assert.IsFalse(Figure(scene).Contains("PC-Salle 201", StringComparison.Ordinal));
        Assert.AreEqual("true", scene.Script("(() => { const s = document.querySelector('.selecteur-pages').getBoundingClientRect(), f = document.querySelector('figure.grand-apercu').getBoundingClientRect(); return s.bottom <= f.top + 1 && Math.abs(s.right - f.right) < 2; })()"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-detail-pages-{suffix}");

        // Un clic : l'étage 2, et l'aperçu le dit.
        scene.Script("document.querySelectorAll('.selecteur-pages [role=tab]')[1].click()");
        scene.WaitFor("document.querySelector('figure.grand-apercu').textContent.includes('PC-Salle 201')");
        Assert.AreEqual("Étage 1|Étage 2*|Salle serveurs|Site distant", ReadTabs(scene));
        Assert.IsFalse(Figure(scene).Contains("PC-Accueil", StringComparison.Ordinal));
        StringAssert.Contains(JsonSerializer.Deserialize<string>(scene.Script("document.querySelector('figure.grand-apercu').getAttribute('aria-label')")), "page « Étage 2 »", StringComparison.Ordinal);
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-detail-pages-etage2-{suffix}");

        // Le renvoi de l'aperçu, cliqué, ramène à la page d'en face.
        scene.Script("document.querySelector('figure.grand-apercu [data-renvoi] rect').dispatchEvent(new MouseEvent('click', { bubbles: true }))");
        scene.WaitFor("document.querySelector('figure.grand-apercu').textContent.includes('PC-Accueil')");
        Assert.AreEqual("Étage 1*|Étage 2|Salle serveurs|Site distant", ReadTabs(scene));

        // Au clavier : une seule tabulation entre dans le sélecteur ; les flèches, Début et Fin changent de page, la page montrée garde la main.
        Assert.AreEqual(1, int.Parse(scene.Script("document.querySelectorAll('.selecteur-pages [tabindex=\"0\"]').length"), CultureInfo.InvariantCulture));
        scene.Script("document.querySelector('.selecteur-pages [aria-selected=true]').focus()");
        KeyOn(scene, "ArrowRight");
        scene.WaitFor("document.activeElement.getAttribute('aria-selected') === 'true' && document.activeElement.textContent.includes('Étage 2')");
        KeyOn(scene, "End");
        scene.WaitFor("document.activeElement.textContent.includes('Site distant') && document.querySelector('figure.grand-apercu').textContent.includes('Routeur du site')");
        KeyOn(scene, "ArrowRight");
        scene.WaitFor("document.activeElement.textContent.includes('Étage 1')");
        KeyOn(scene, "ArrowLeft");
        scene.WaitFor("document.activeElement.textContent.includes('Site distant')");
        KeyOn(scene, "Home");
        scene.WaitFor("document.activeElement.textContent.includes('Étage 1')");
        scene.Script("document.querySelectorAll('.selecteur-pages [role=tab]')[2].click()");
        scene.WaitFor("document.querySelector('figure.grand-apercu').textContent.includes('NAS')");

        // L'impression sort toutes les pages, une par feuille dans l'ordre des onglets, le nom de chacune en tête ; l'aperçu
        // s'ouvre sur la page montrée, et « Certaines » propose son numéro.
        scene.Script("[...document.querySelectorAll('.entete-lecture button')].find((b) => b.textContent.includes('Imprimer')).click()");
        ContinuePrint(scene);
        UiThread.Until(() => model.Print.IsOpen, TimeSpan.FromSeconds(30));
        Assert.AreEqual("Imprimer « Réseau du lycée »", model.Print.Title);
        Assert.AreEqual("Réseau du lycée - Étage 1|Réseau du lycée - Étage 2|Réseau du lycée - Salle serveurs|Réseau du lycée - Site distant", string.Join("|", model.Print.Pictures.Select(picture => picture.Title)));
        Assert.AreEqual(3, model.Print.CurrentPage);
        Assert.AreEqual("Réseau du lycée - Salle serveurs", model.Print.PictureTitle);
        Assert.IsTrue(model.Print.AllPages);
        Assert.AreEqual("3", model.Print.PagesText);
        model.Print.Close();

        // Fenêtre étroite : le sélecteur tient, rien ne défile de côté.
        Narrow(scene);
        scene.WaitFor("document.querySelector('.selecteur-pages') !== null");
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "Pas de défilement horizontal à 470 pixels.");
        Assert.AreEqual("true", scene.Script("(() => { const r = document.querySelector('.selecteur-pages').getBoundingClientRect(); return r.left >= 0 && r.right <= innerWidth; })()"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-detail-pages-etroit-{suffix}");

        // Très large : il reste collé au coin de l'aperçu.
        var before = scene.Script("document.documentElement.clientWidth");
        scene.Page.Width = 2400;
        TestShell.Flush();
        UiThread.Until(() => scene.Script("document.documentElement.clientWidth") != before, TimeSpan.FromSeconds(20));
        Assert.AreEqual("true", scene.Script("(() => { const s = document.querySelector('.selecteur-pages').getBoundingClientRect(), f = document.querySelector('figure.grand-apercu').getBoundingClientRect(); return Math.abs(s.right - f.right) < 2; })()"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-detail-pages-tres-large-{suffix}");
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_cable_taken_from_the_quick_bar_is_plugged_on_another_page(ThemeKind theme)
    {
        using var scene = new IslandScene(Lycee, theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        var id = scene.Schemas.Schemas().Value.Single().Id;
        JsonNode Saved() => JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!;
        string Hint() => JsonSerializer.Deserialize<string>(scene.Script("document.querySelector('.consigne-cable span')?.textContent ?? ''"))!;
        OpenEditor(scene);
        OpenPages(scene);

        // Le cœur choisi au clavier, « Brancher un câble » dans sa petite barre : ses ports sont pris, un port de plus.
        scene.Script("(() => { const e = document.querySelector('svg.canevas g.equipement[data-id=\"d_coeur\"]'); e.focus(); e.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true })); })()");
        scene.WaitFor("document.querySelector('.barre-rapide button[data-action=\"connecter\"], .barre-rapide button[aria-label=\"Brancher un câble\"]') !== null");
        scene.Script("document.querySelector('.barre-rapide button[data-action=\"connecter\"], .barre-rapide button[aria-label=\"Brancher un câble\"]').click()");
        scene.WaitFor("document.querySelector('.menu-ports .ajout') !== null");
        scene.Script("document.querySelector('.menu-ports .ajout').click()");
        scene.WaitFor("document.querySelector('.consigne-cable') !== null && document.querySelector('.menu-ports') === null");
        Assert.AreEqual("Câble en main depuis Cœur : choisissez un équipement, sur cette page ou une autre.", Hint());

        // Un onglet cliqué : l'autre page, le câble toujours en main ; la consigne dit d'où il vient.
        scene.Script("document.querySelectorAll('.pages .onglet')[2].click()");
        scene.WaitFor("document.querySelector('.pages .onglet[aria-selected=true] .nom').textContent === 'Salle serveurs'");
        Assert.AreEqual("Câble en main depuis Cœur (Étage 1) : choisissez un équipement, sur cette page ou une autre.", Hint());
        Assert.AreEqual("true", scene.Script("document.querySelector('svg.canevas').classList.contains('cable')"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-cable-entre-pages-{suffix}");

        // Le serveur choisi : le menu de ses ports, comme d'habitude ; un port de plus, et le câble est branché d'une page à l'autre.
        scene.Script("(() => { const e = document.querySelector('svg.canevas g.equipement[data-id=\"d_srv\"]'); e.focus(); e.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true })); })()");
        scene.WaitFor("document.querySelector('.menu-ports .ajout') !== null");
        StringAssert.Contains(scene.Script("document.querySelector('.menu-ports').textContent"), "Serveur", StringComparison.Ordinal);
        scene.Script("document.querySelector('.menu-ports .ajout').click()");
        scene.WaitFor("document.querySelector('.consigne-cable') === null");
        UiThread.Until(() => Saved()["liens"]!.AsArray().Any(link => link!["a"]!["equipement"]!.GetValue<string>() == "d_coeur" && link["b"]!["equipement"]!.GetValue<string>() == "d_srv"), TimeSpan.FromSeconds(20));
        StringAssert.Contains(scene.Script("document.querySelector('.annonce')?.textContent ?? ''"), "Câble branché vers « Étage 1 » : un renvoi le montre sur chaque page.", StringComparison.Ordinal);
        scene.WaitFor("[...document.querySelectorAll('svg.canevas g.renvoi text')].some((t) => t.textContent.startsWith('→ Étage 1 · Cœur'))");
        scene.Script("document.querySelectorAll('.pages .onglet')[0].click()");
        scene.WaitFor("[...document.querySelectorAll('svg.canevas g.renvoi text')].some((t) => t.textContent.startsWith('→ Salle serveurs · Serveur'))");

        // Échap repose le câble en main, même après un changement de page.
        scene.Script("(() => { const e = document.querySelector('svg.canevas g.equipement[data-id=\"d_sw1\"]'); e.focus(); e.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true })); })()");
        scene.WaitFor("document.querySelector('.barre-rapide button[data-action=\"connecter\"], .barre-rapide button[aria-label=\"Brancher un câble\"]') !== null");
        scene.Script("document.querySelector('.barre-rapide button[data-action=\"connecter\"], .barre-rapide button[aria-label=\"Brancher un câble\"]').click()");
        scene.WaitFor("document.querySelector('.menu-ports .ajout') !== null");
        scene.Script("document.querySelector('.menu-ports .ajout').click()");
        scene.WaitFor("document.querySelector('.consigne-cable') !== null");
        scene.Script("document.querySelectorAll('.pages .onglet')[1].click()");
        scene.WaitFor("document.querySelector('.pages .onglet[aria-selected=true] .nom').textContent === 'Étage 2'");
        Assert.AreEqual("Câble en main depuis SW-Étage1 (Étage 1) : choisissez un équipement, sur cette page ou une autre.", Hint());
        scene.Script("document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }))");
        scene.WaitFor("document.querySelector('.consigne-cable') === null");

        // Mode simplifié, outil Câble : commencé sur une page, il se termine sur une autre.
        SchemaMode(scene, "simplifie");
        scene.Script("document.querySelector('button.outil[data-outil=\"cable\"]').click()");
        scene.Script("(() => { const e = document.querySelector('svg.canevas g.equipement[data-id=\"d_sw2\"]'); e.focus(); e.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true })); })()");
        scene.Script("document.querySelectorAll('.pages .onglet')[2].click()");
        scene.WaitFor("document.querySelector('.consigne-outil')?.textContent === 'Câble depuis SW-Étage2 (Étage 2) : choisissez l\\'autre équipement, sur cette page ou une autre.'");
        scene.Script("(() => { const e = document.querySelector('svg.canevas g.equipement[data-id=\"d_nas\"]'); e.focus(); e.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true })); })()");
        UiThread.Until(() => Saved()["liens"]!.AsArray().Any(link => link!["a"]!["equipement"]!.GetValue<string>() == "d_sw2" && link["b"]!["equipement"]!.GetValue<string>() == "d_nas"), TimeSpan.FromSeconds(20));
        StringAssert.Contains(scene.Script("document.querySelector('.annonce')?.textContent ?? ''"), "Câble tiré entre SW-Étage2 et NAS.", StringComparison.Ordinal);
        scene.Script("document.querySelector('button.outil[data-outil=\"choisir\"]').click()");
        SchemaMode(scene, "avance");
        scene.Script("document.querySelectorAll('.pages .onglet')[1].click()");
        scene.WaitFor("document.querySelector('.pages .onglet[aria-selected=true] .nom').textContent === 'Étage 2'");

        // Fenêtre étroite : le menu des pages, câble en main, garde le câble ; la consigne tient dans la fenêtre.
        Narrow(scene);
        scene.WaitFor("getComputedStyle(document.querySelector('.pages .replie')).display === 'flex'");
        scene.Script("(() => { const e = document.querySelector('svg.canevas g.equipement[data-id=\"d_sw2\"]'); e.focus(); e.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true })); })()");
        scene.WaitFor("document.querySelector('.barre-rapide button[data-action=\"connecter\"], .barre-rapide button[aria-label=\"Brancher un câble\"]') !== null");
        scene.Script("document.querySelector('.barre-rapide button[data-action=\"connecter\"], .barre-rapide button[aria-label=\"Brancher un câble\"]').click()");
        scene.WaitFor("document.querySelector('.menu-ports .ajout') !== null");
        scene.Script("document.querySelector('.menu-ports .ajout').click()");
        scene.WaitFor("document.querySelector('.consigne-cable') !== null");
        scene.Script("document.querySelector('.pages .choix').click()");
        scene.WaitFor("document.querySelector('.menu[role=menu]') !== null");
        scene.Script("[...document.querySelectorAll('.menu[role=menu] [role=menuitemradio]')].find((b) => b.textContent.includes('Site distant')).click()");
        scene.WaitFor("document.querySelector('.pages .choix .nom').textContent === 'Site distant'");
        Assert.AreEqual("Câble en main depuis SW-Étage2 (Étage 2) : choisissez un équipement, sur cette page ou une autre.", Hint());
        scene.WaitFor("document.getAnimations().length === 0");
        LetTwoFramesPass(scene);
        Assert.AreEqual("vu", TextOf(scene, SeenWhole(".consigne-cable")));
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"));
        scene.Picture($"schemas-cable-entre-pages-etroit-{suffix}");
        scene.Script("document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }))");
        scene.WaitFor("document.querySelector('.consigne-cable') === null");
    }

    /// <summary>
    /// « vu » si rien ne couvre ce que <paramref name="selector"/> désigne : son milieu, ses quatre coins, et le milieu de
    /// son premier bouton s'il en a un, qui n'en dépasse pas. Sinon, ce qui couvre chacun. Ce qui laisse passer le pointeur le prend le temps de
    /// regarder : sans cela, le moteur répondrait l'équipement qui est derrière.
    /// </summary>
    private static string SeenWhole(string selector) =>
        "(() => { const e = document.querySelector('" + selector + "'); if (!e) return 'absent'; const tous = [e, ...e.querySelectorAll('*')]; tous.forEach((x) => x.style.setProperty('pointer-events', 'auto', 'important'));"
        + " const r = e.getBoundingClientRect(), b = [...e.querySelectorAll('button')].find((x) => x.getClientRects().length > 0)?.getBoundingClientRect(); const points = { milieu: [r.x + r.width / 2, r.y + r.height / 2], 'haut gauche': [r.left + 5, r.top + 5], 'haut droit': [r.right - 5, r.top + 5], 'bas gauche': [r.left + 5, r.bottom - 5], 'bas droit': [r.right - 5, r.bottom - 5], ...(b ? { bouton: [b.x + b.width / 2, b.y + b.height / 2] } : {}) };"
        + " const caches = Object.entries(points).flatMap(([nom, [x, y]]) => { const s = document.elementFromPoint(x, y); return s && e.contains(s) ? [] : [nom + ' sous ' + (s ? (s.closest('.ilot, .fenetre-pages, .volet, .socle')?.className ?? s.tagName).split(' svelte')[0] : 'le bord de la fenêtre')]; });"
        + " if (b && (b.left < r.left - 1 || b.right > r.right + 1 || b.bottom > r.bottom + 1)) caches.push('le bouton dépasse');"
        + " tous.forEach((x) => x.style.removeProperty('pointer-events')); return caches.length === 0 ? 'vu' : caches.join(', '); })()";

    /// <summary>
    /// Ce que <paramref name="selector"/> désigne est au milieu de ce qu'on voit du plan : à côté du tiroir s'il le recouvre, et
    /// du plan entier s'il n'y en a pas ou s'il monte du bas.
    /// </summary>
    private static string Centred(string selector) =>
        "(() => { const c = document.querySelector('" + selector + "').getBoundingClientRect(), p = document.querySelector('svg.canevas').getBoundingClientRect(), t = document.querySelector('.volet')?.getBoundingClientRect(); const droite = t && t.width > 0 && t.left > p.left + 1 ? Math.min(p.right, t.left) : p.right; const ecart = Math.round((c.left + c.right) / 2 - (p.left + droite) / 2); return Math.abs(ecart) < 4 ? 'au milieu' : 'décalée de ' + ecart + ' px'; })()";

    /// <summary>Le bouton répond à la souris : c'est lui qui est sous le pointeur à son milieu, sans rien forcer.</summary>
    private static string UnderThePointer(string button) =>
        "(() => { const b = document.querySelector('" + button + "'), r = b.getBoundingClientRect(), s = document.elementFromPoint(r.x + r.width / 2, r.y + r.height / 2); return s !== null && b.contains(s); })()";

    private static void ClosePages(IslandScene scene)
    {
        scene.Script("if (document.querySelector('.fenetre-pages')) document.querySelector('[data-outil=pages]').click()");
        scene.WaitFor("document.querySelector('.fenetre-pages') === null");
    }

    /// <summary>Prend un câble sur un équipement, par sa petite barre et un port de plus : il reste en main.</summary>
    private static void TakeCable(IslandScene scene, string id)
    {
        ChooseOnPlan(scene, id);
        scene.WaitFor("document.querySelector('.barre-rapide button[data-action=\"connecter\"], .barre-rapide button[aria-label=\"Brancher un câble\"]') !== null");
        scene.Script("document.querySelector('.barre-rapide button[data-action=\"connecter\"], .barre-rapide button[aria-label=\"Brancher un câble\"]').click()");
        scene.WaitFor("document.querySelector('.menu-ports .ajout') !== null");
        LetThePlanRest(scene);
        var before = TextOf(scene, "document.querySelector('svg.canevas').getAttribute('viewBox')");
        scene.Script("document.querySelector('.menu-ports .ajout').click()");
        scene.WaitFor("document.querySelector('.consigne-cable button') !== null && document.querySelector('.menu-ports') === null");
        LetThePlanRest(scene);
        Assert.AreEqual(before, TextOf(scene, "document.querySelector('svg.canevas').getAttribute('viewBox')"), "la consigne paraît, le plan ne bouge pas");
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Slate)]
    public void The_cable_hint_shows_whole_below_the_header_and_the_pages_beside_the_pane(ThemeKind theme)
    {
        using var scene = new IslandScene(Lycee, theme: theme);
        OpenEditor(scene);
        TakeCable(scene, "d_coeur");
        foreach (var pane in new[] { false, true })
        {
            if (pane)
            {
                // Le tiroir de la revue reste ouvert, câble en main.
                scene.Script("document.querySelector('[data-outil=revue]').click()");
                scene.WaitFor("document.querySelector('.volet.ouvert') !== null");
            }
            foreach (var width in new[] { 1000, 760, 470, 1600, 1920, 2560, 1300 })
            {
                ResizePage(scene, width);
                ClosePages(scene);
                Settle(scene);
                LetTwoFramesPass(scene);
                Assert.AreEqual("vu", TextOf(scene, SeenWhole(".consigne-cable")), $"à {width} px, tiroir {(pane ? "ouvert" : "fermé")}");
                Assert.AreEqual("true", scene.Script(UnderThePointer(".consigne-cable button")), $"« Reposer » se clique à {width} px");
                OpenPages(scene);
                Settle(scene);
                LetTwoFramesPass(scene);
                Assert.AreEqual("vu", TextOf(scene, SeenWhole(".consigne-cable")), $"à {width} px, barre des pages ouverte, tiroir {(pane ? "ouvert" : "fermé")}");
                Assert.AreEqual("au milieu", TextOf(scene, Centred(".consigne-cable")), $"à {width} px, tiroir {(pane ? "ouvert" : "fermé")}");
                Assert.AreEqual("vu", TextOf(scene, SeenWhole(".fenetre-pages")), $"la consigne ne cache pas la barre des pages à {width} px");
                Assert.AreEqual("true", scene.Script(UnderThePointer(".consigne-cable button")), $"« Reposer » se clique à {width} px, barre des pages ouverte");
                scene.Picture($"schemas-consigne-{ThemeName(theme)}-{width}{(pane ? "-tiroir" : "")}");
            }
        }
    }

    [EngineTest]
    public void A_device_behind_the_cable_hint_is_still_aimed_at_and_the_hint_only_takes_its_button()
    {
        using var scene = new IslandScene(Lycee);
        OpenEditor(scene);
        TakeCable(scene, "d_coeur");
        // Le plan glissé à la molette : un équipement passe derrière le texte de la consigne.
        const string device = "document.querySelector('svg.canevas g.equipement[data-id=d_sw1]')";
        scene.Script("(() => { const t = document.querySelector('.consigne-cable span').getBoundingClientRect(), e = " + device + ".getBoundingClientRect(); document.querySelector('svg.canevas').dispatchEvent(new WheelEvent('wheel', { deltaX: e.x + e.width / 2 - t.x - t.width / 2, deltaY: e.y + 24 - t.y - t.height / 2, bubbles: true, cancelable: true })); })()");
        LetTwoFramesPass(scene);
        var point = JsonSerializer.Deserialize<double[]>(TextOf(scene, "(() => { const t = document.querySelector('.consigne-cable span').getBoundingClientRect(); return JSON.stringify([t.x + t.width / 2, t.y + t.height / 2]); })()"))!;
        Assert.AreEqual("d_sw1", TextOf(scene, FormattableString.Invariant($"document.elementFromPoint({point[0]}, {point[1]})?.closest('g.equipement')?.dataset.id ?? 'la consigne'")));
        scene.Click(point[0], point[1]);
        scene.WaitFor("document.querySelector('.menu-ports')?.textContent.includes('SW-Étage1') === true");

        // Le port choisi, le câble est branché : la consigne s'en va.
        scene.Script("document.querySelector('.menu-ports .ajout').click()");
        scene.WaitFor("document.querySelector('.consigne-cable') === null");

        // Le bouton répond à la souris, barre des pages ouverte aussi : elle ne se referme pas sous le pointeur, ce qui ferait
        // remonter la consigne entre l'appui et le relâchement.
        foreach (var pages in new[] { false, true })
        {
            TakeCable(scene, "d_coeur");
            if (pages)
            {
                OpenPages(scene);
                Settle(scene);
                LetTwoFramesPass(scene);
            }
            ClickMiddleOf(scene, ".consigne-cable button");
            scene.WaitFor("document.querySelector('.consigne-cable') === null");
            Assert.AreEqual(pages ? "true" : "false", scene.Script("document.querySelector('.fenetre-pages') !== null"));
        }
    }

    /// <summary>Un vrai clic de souris au milieu de ce que <paramref name="selector"/> désigne.</summary>
    private static void ClickMiddleOf(IslandScene scene, string selector)
    {
        var point = JsonSerializer.Deserialize<double[]>(TextOf(scene, "(() => { const b = document.querySelector('" + selector + "').getBoundingClientRect(); return JSON.stringify([b.x + b.width / 2, b.y + b.height / 2]); })()"))!;
        scene.Click(point[0], point[1]);
    }

    [EngineTest]
    [DataRow("avance")]
    [DataRow("simplifie")]
    public void A_tool_hint_shows_whole_below_the_header_and_the_pages(string mode)
    {
        using var scene = new IslandScene(Lycee, theme: ThemeKind.Slate);
        OpenEditor(scene);
        if (mode == "simplifie")
        {
            SchemaMode(scene, mode);
            scene.Script("document.querySelector('button.outil[data-outil=\"cable\"]').click()");
        }
        else
        {
            // Le tiroir de la revue ouvert, l'outil « Relation » pris au clavier.
            scene.Script("document.querySelector('[data-outil=revue]').click()");
            scene.WaitFor("document.querySelector('.volet.ouvert') !== null");
            PressOnPlan(scene, "r");
        }
        scene.WaitFor("document.querySelector('p.consigne-outil') !== null");
        foreach (var width in new[] { 760, 470, 1920, 1300 })
        {
            ResizePage(scene, width);
            ClosePages(scene);
            Settle(scene);
            LetTwoFramesPass(scene);
            Assert.AreEqual("vu", TextOf(scene, SeenWhole(".consigne-outil")), $"à {width} px");
            OpenPages(scene);
            Settle(scene);
            LetTwoFramesPass(scene);
            Assert.AreEqual("vu", TextOf(scene, SeenWhole(".consigne-outil")), $"à {width} px, barre des pages ouverte");
            Assert.AreEqual("au milieu", TextOf(scene, Centred(".consigne-outil")), $"à {width} px");
            scene.Picture($"schemas-consigne-outil-{mode}-{width}");
        }
    }

    /// <summary>
    /// « Simuler sa panne », par le clic droit. Les deux gestes se redonnent ensemble : un moteur qui vient d'ouvrir la page
    /// annonce encore sa taille, et cette annonce referme le menu, avant ou après qu'on l'a vu.
    /// </summary>
    private static void SimulateFailure(IslandScene scene, string id) =>
        UiThread.Until(() =>
        {
            RightClickUntilMenu(scene, "svg.canevas g.equipement[data-id=" + id + "]", 300, 300);
            scene.Script("[...document.querySelectorAll('.menu button')].find((b) => b.textContent.includes('Simuler sa panne'))?.click()");
            LetTwoFramesPass(scene);
            return scene.Script("document.querySelector('.bandeau-panne .interrupteur') !== null") == "true";
        }, TimeSpan.FromSeconds(30));

    [EngineTest]
    [DataRow(1920)]
    [DataRow(1300)]
    [DataRow(760)]
    [DataRow(640)]
    public void The_hints_are_centred_beside_the_wide_pane_the_ports_tab_leaves_open(int width)
    {
        using var scene = new IslandScene(Lycee, theme: ThemeKind.Slate);
        OpenEditor(scene);
        // L'onglet Ports élargit le tiroir ; en grande fenêtre, le plan lui cède déjà la place.
        SelectDevice(scene, "d_coeur", "Cœur");
        scene.Script("document.querySelector('.proprietes [data-onglet=ports][role=tab]').click()");
        scene.WaitFor("document.querySelector('.volet.large .ports .facade') !== null");
        if (width != 1300)
        {
            ResizePage(scene, width);
        }
        SimulateFailure(scene, "d_coeur");
        Settle(scene);
        LetTwoFramesPass(scene);
        Assert.AreEqual("vu", TextOf(scene, SeenWhole(".bandeau-panne")));
        Assert.AreEqual("au milieu", TextOf(scene, Centred(".bandeau-panne")));
        scene.Picture($"schemas-consigne-ports-{width}");
    }

    [EngineTest]
    public void The_hint_of_a_tile_in_hand_is_centred_in_the_simple_mode_that_has_no_pane()
    {
        using var scene = new IslandScene(Lycee, theme: ThemeKind.Slate);
        OpenEditor(scene);
        SchemaMode(scene, "simplifie");
        // Un équipement choisi ouvrirait le tiroir en mode avancé ; ici, il n'y en a pas.
        ChooseOnPlan(scene, "d_coeur");
        OpenCatalogue(scene);
        scene.Script("document.querySelector('.catalogue .tuile[data-genre=\"type:routeur\"]').dispatchEvent(new MouseEvent('click', { detail: 1, bubbles: true }))");
        scene.WaitFor("document.querySelector('p.consigne-outil') !== null");
        foreach (var width in new[] { 1300, 1000, 760 })
        {
            if (width != 1300)
            {
                ResizePage(scene, width);
            }
            Settle(scene);
            LetTwoFramesPass(scene);
            Assert.AreEqual("vu", TextOf(scene, SeenWhole(".consigne-outil")), $"à {width} px");
            Assert.AreEqual("au milieu", TextOf(scene, Centred(".consigne-outil")), $"à {width} px");
            scene.Picture($"schemas-consigne-tuile-{width}");
        }
    }

    [EngineTest]
    public void The_cable_hint_goes_below_the_search_and_its_results()
    {
        using var scene = new IslandScene(Lycee, theme: ThemeKind.Slate);
        OpenEditor(scene);
        TakeCable(scene, "d_coeur");
        scene.Script("document.querySelector('dialog.editeur-topologie').dispatchEvent(new KeyboardEvent('keydown', { key: 'f', ctrlKey: true, bubbles: true, cancelable: true }))");
        scene.WaitFor("document.querySelector('.recherche-schema input') !== null");
        foreach (var width in new[] { 1000, 760, 470 })
        {
            ResizePage(scene, width);
            Settle(scene);
            LetTwoFramesPass(scene);
            Assert.AreEqual("vu", TextOf(scene, SeenWhole(".consigne-cable")), $"à {width} px, recherche ouverte");
            Assert.AreEqual("true", scene.Script(UnderThePointer(".consigne-cable button")), $"« Reposer » se clique à {width} px");
            scene.Picture($"schemas-consigne-recherche-{width}");
        }

        // Les résultats s'allongent : la consigne descend avec eux, et remonte quand la recherche se ferme.
        Type(scene, ".recherche-schema input", "SW");
        scene.WaitFor("document.querySelectorAll('.recherche-schema [role=option]').length > 1");
        LetTwoFramesPass(scene);
        Assert.AreEqual("vu", TextOf(scene, SeenWhole(".consigne-cable")), "sous les résultats");
        scene.Picture("schemas-consigne-recherche-resultats");
        scene.Script("document.querySelector('.recherche-schema button[aria-label=\"Fermer la recherche\"]').click()");
        scene.WaitFor("document.querySelector('.recherche-schema') === null");
        LetTwoFramesPass(scene);
        Assert.AreEqual("64", scene.Script("Math.round(document.querySelector('.consigne-cable').getBoundingClientRect().top)"), "la recherche fermée, elle revient sous l'en-tête");
    }

    [EngineTest]
    public void A_tool_hint_goes_below_the_sentence_that_describes_a_network()
    {
        using var scene = new IslandScene(PlanVide(), theme: ThemeKind.Slate);
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelector('.invite [data-geste=decrire]') !== null");
        scene.Script("document.querySelector('.invite [data-geste=decrire]').click()");
        scene.WaitFor("document.querySelector('[data-champ-decrire] textarea') !== null");
        PressOnPlan(scene, "z");
        scene.WaitFor("document.querySelector('p.consigne-outil') !== null && document.querySelector('[data-champ-decrire]') !== null");
        LetTwoFramesPass(scene);
        Assert.AreEqual("vu", TextOf(scene, SeenWhole(".consigne-outil")));
        Assert.AreEqual("au milieu", TextOf(scene, Centred(".consigne-outil")));
        scene.Picture("schemas-consigne-phrase");
    }

    [EngineTest]
    public void The_failure_banner_goes_below_the_pages_and_the_drawing_below_the_banner()
    {
        using var scene = new IslandScene(Lycee, theme: ThemeKind.Slate);
        OpenEditor(scene);
        ResizePage(scene, 1920);
        PressOnPlan(scene, "0");
        SimulateFailure(scene, "d_coeur");
        foreach (var width in new[] { 1920, 1300, 760, 470 })
        {
            if (width != 1920)
            {
                ResizePage(scene, width);
            }
            ClosePages(scene);
            Settle(scene);
            LetTwoFramesPass(scene);
            Assert.AreEqual("vu", TextOf(scene, SeenWhole(".bandeau-panne")), $"à {width} px");
            OpenPages(scene);
            Settle(scene);
            LetTwoFramesPass(scene);
            Assert.AreEqual("vu", TextOf(scene, SeenWhole(".bandeau-panne")), $"à {width} px, barre des pages ouverte");
            Assert.AreEqual("au milieu", TextOf(scene, Centred(".bandeau-panne")), $"à {width} px");
            Assert.AreEqual("vu", TextOf(scene, SeenWhole(".fenetre-pages")), $"le bandeau ne cache pas la barre des pages à {width} px");
            Assert.AreEqual("true", scene.Script(UnderThePointer(".bandeau-panne .interrupteur")), $"« Trafic » se clique à {width} px");
            if (width == 1300)
            {
                ClickMiddleOf(scene, ".bandeau-panne .interrupteur");
                scene.WaitFor("document.querySelector('.bandeau-panne .interrupteur').getAttribute('aria-checked') === 'true' && document.querySelector('.fenetre-pages') !== null");
            }
            // « Ajuster » cadre sous le bandeau descendu ; à 470 × 860, le tiroir n'en laisse plus la place.
            PressOnPlan(scene, "0");
            if (width > 470)
            {
                Assert.AreEqual("true", scene.Script(DrawingBelow(".bandeau-panne")), $"le dessin est sous le bandeau à {width} px");
                Assert.AreEqual("true", scene.Script(DrawingClearOfThePane), $"et à côté du tiroir à {width} px");
            }
            scene.Picture($"schemas-consigne-panne-{width}");
        }

        // Réduite bandeau descendu, la fenêtre recadre dessous aussi.
        ResizePage(scene, 1300);
        PressOnPlan(scene, "0");
        ResizePage(scene, 760);
        LetTwoFramesPass(scene);
        Assert.AreEqual("true", scene.Script(DrawingBelow(".bandeau-panne")), "réduite, la fenêtre recadre sous le bandeau");
        Assert.AreEqual("true", scene.Script(DrawingClearOfThePane));
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void The_cable_to_another_page_has_a_badge_that_moves_by_hand(ThemeKind theme)
    {
        using var scene = new IslandScene(Lycee, theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        var id = scene.Schemas.Schemas().Value.Single().Id;
        JsonNode Saved() => JsonNode.Parse(scene.Schemas.Read(id).Value.Text)!;
        JsonNode? Pose(string key) => Saved()["liens"]!.AsArray().Single(link => link!["id"]!.GetValue<string>() == "l_montee")!["poses"]?[key];
        int Count(string selector) => int.Parse(scene.Script($"document.querySelectorAll('{selector}').length"), CultureInfo.InvariantCulture);
        const string badge = "svg.canevas g.renvoi[data-renvoi=\"l_montee\"]";
        OpenEditor(scene);
        OpenPages(scene);
        // Le plan se cadre à sa première image, que cette fenêtre hors de l'écran ne dessine qu'au premier mouvement.
        scene.Mouse("mouseMoved", 4, 4);
        scene.WaitFor("document.querySelector('svg.canevas').getAttribute('viewBox') !== '-400 -300 800 600'");

        // Tirée, la pastille se déplace et reste sur sa page ; elle est choisie, « Remettre à sa place » sous elle, sans poignée de rotation.
        var grip = Grip(scene, badge);
        scene.Drag(grip[0], grip[1], grip[0] + 40, grip[1] + 90);
        UiThread.Until(() => Pose("renvoi-a")?["place"] is not null, TimeSpan.FromSeconds(20));
        Assert.IsGreaterThan(40d, Pose("renvoi-a")!["place"]!["y"]!.GetValue<double>());
        Assert.IsNull(Pose("renvoi-b"), "l'autre bout, sur l'autre page, n'a pas bougé");
        Assert.AreEqual(3, Saved()["format"]!.GetValue<int>());
        OpenPages(scene);
        Assert.AreEqual("Étage 1", JsonSerializer.Deserialize<string>(scene.Script("document.querySelector('.pages .onglet[aria-selected=true] .nom').textContent")), "tirer n'est pas suivre");
        Assert.AreEqual(1, Count(".barre-etiquette button[data-action=\"remettre\"]:not([disabled])"));
        Assert.AreEqual(0, Count(".poignee-rotation"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-renvoi-deplace-{suffix}");

        // Un simple clic mène toujours à l'autre page ; la pastille d'en face est à sa place calculée.
        grip = Grip(scene, badge);
        scene.Click(grip[0], grip[1]);
        scene.WaitFor("document.querySelector('[data-outil=pages] .nom-page').textContent === 'Étage 2'");
        scene.WaitFor("document.querySelector('svg.canevas g.equipement.choisi')?.dataset.id === 'd_sw2'");

        // De retour : au clavier, une flèche choisit la pastille et la déplace (Maj : 10 pixels).
        OpenPages(scene);
        scene.Script("document.querySelectorAll('.pages .onglet')[0].click()");
        scene.WaitFor("document.querySelector('[data-outil=pages] .nom-page').textContent === 'Étage 1'");
        var before = Pose("renvoi-a")!["place"]!["x"]!.GetValue<double>();
        scene.Script($"document.querySelector('{badge}').focus()");
        KeyOn(scene, "ArrowRight", shift: true);
        UiThread.Until(() => Pose("renvoi-a")?["place"]?["x"]?.GetValue<double>() == before + 10, TimeSpan.FromSeconds(20));
        scene.WaitFor("document.querySelector('.barre-etiquette button[data-action=\"remettre\"]') !== null");

        // « Remettre à sa place » : la pose oubliée, le fichier n'en garde rien.
        scene.Script("document.querySelector('.barre-etiquette button[data-action=\"remettre\"]').click()");
        UiThread.Until(() => Pose("renvoi-a") is null, TimeSpan.FromSeconds(20));

        // Fenêtre étroite : la pastille se tire de même.
        Narrow(scene);
        scene.Mouse("mouseMoved", 6, 6);
        scene.Script("document.querySelector('svg.canevas').focus()");
        KeyOn(scene, "0");
        scene.WaitFor($"document.querySelector('{badge}') !== null");
        grip = Grip(scene, badge);
        scene.Drag(grip[0], grip[1], grip[0] - 30, grip[1] + 60);
        UiThread.Until(() => Pose("renvoi-a")?["place"] is not null, TimeSpan.FromSeconds(20));
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-renvoi-deplace-etroit-{suffix}");
    }
}
