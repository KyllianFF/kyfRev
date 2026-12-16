using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Le cadre de l'éditeur de schémas (rangée 54, planches 54B à 54D) : le plan sur toute la fenêtre, l'en-tête en deux îlots,
/// une seule barre en bas, le catalogue « Ajouter » et l'insertion « / », le tiroir par-dessus le plan.
/// </summary>
public sealed partial class SchemasPageTests
{
    /// <summary>Ouvre les pages du schéma, sous l'en-tête : la bande d'onglets n'est plus en bas de l'éditeur.</summary>
    private static void OpenPages(IslandScene scene)
    {
        scene.Script("if (!document.querySelector('.fenetre-pages')) document.querySelector('[data-outil=pages]').click()");
        scene.WaitFor("document.querySelector('.fenetre-pages .pages') !== null");
    }

    /// <summary>Ouvre le catalogue « Ajouter », au-dessus de la barre du bas.</summary>
    private static void OpenCatalogue(IslandScene scene)
    {
        scene.Script("if (!document.querySelector('.catalogue')) document.querySelector('nav.outils [data-outil=ajouter]').click()");
        scene.WaitFor("document.querySelector('.catalogue footer.plateau .tuile') !== null");
    }

    /// <summary>Les propriétés du schéma, sous « ⋯ » : le tiroir s'ouvre sans rien de choisi.</summary>
    private static void OpenSchemaProperties(IslandScene scene)
    {
        scene.Script("document.querySelector('.ancre.plus > button').click()");
        scene.WaitFor("document.querySelector('.ancre.plus .menu [data-outil=diagnostic]') !== null");
        scene.Script("document.querySelector('.ancre.plus .menu [data-outil=diagnostic]').click()");
        scene.WaitFor("document.querySelector('.volet.ouvert') !== null");
    }

    /// <summary>Une entrée de « ⋯ », dans l'en-tête : Importer…, Imprimer…, Plan IP et le reste y sont depuis la rangée 54.</summary>
    private static void ChooseInMore(IslandScene scene, string entry)
    {
        var found = "[...document.querySelectorAll('.ancre.plus .menu button')].find((b) => b.textContent.trim() === " + System.Text.Json.JsonSerializer.Serialize(entry) + ")";
        scene.Script("if (!document.querySelector('.ancre.plus .menu')) document.querySelector('.ancre.plus > button').click()");
        scene.WaitFor("(" + found + ") !== undefined");
        scene.Script("(" + found + ").click()");
    }

    /// <summary>Une touche donnée au plan, comme si on la tapait sans rien de choisi.</summary>
    private static void TypeOnPlan(IslandScene scene, string key) =>
        scene.Script("document.querySelector('svg.canevas').dispatchEvent(new KeyboardEvent('keydown', { key: '" + key + "', bubbles: true, cancelable: true }))");

    private static string ThemeName(ThemeKind theme) => theme switch
    {
        ThemeKind.Slate => "ardoise",
        ThemeKind.Dark => "sombre",
        _ => "clair",
    };

    /// <summary>Vrai si tout ce que le sélecteur désigne et qui se voit tient dans la fenêtre.</summary>
    private static string Inside(string selector) =>
        "[...document.querySelectorAll('" + selector + "')].every((e) => { const r = e.getBoundingClientRect(); return r.width === 0 || (r.left >= -0.5 && r.top >= -0.5 && r.right <= innerWidth + 0.5 && r.bottom <= innerHeight + 0.5); })";

    [EngineTest]
    [DataRow(ThemeKind.Slate, 1280d)]
    [DataRow(ThemeKind.Light, 1280d)]
    [DataRow(ThemeKind.Slate, 470d)]
    [DataRow(ThemeKind.Light, 470d)]
    public void The_plan_takes_the_whole_window_under_a_floating_header_and_one_bar(ThemeKind theme, double width)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: theme);
        if (width < 600)
        {
            scene.Page.Height = 540;
            Narrow(scene);
        }
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        Settle(scene);
        var name = FormattableString.Invariant($"schemas-cadre-{ThemeName(theme)}-{width}");

        // Le plan prend toute la fenêtre : plus de barre d'outils en haut, de bande de pages ni de plateau en bas.
        Assert.AreEqual("true", scene.Script("(() => { const p = document.querySelector('.plan').getBoundingClientRect(); return p.left === 0 && p.top === 0 && Math.abs(p.width - innerWidth) < 1 && Math.abs(p.height - innerHeight) < 1; })()"));
        Assert.AreEqual(0, Count(scene, "footer.plateau, .pages, .plan .pied, .volet.ouvert"));
        Assert.AreEqual(1, Count(scene, "header.entete.flottante .ilot.gauche"));
        Assert.AreEqual(1, Count(scene, "header.entete.flottante .ilot.droite"));
        Assert.AreEqual(1, Count(scene, ".socle nav.outils"));

        // Rien ne dépasse de la fenêtre, et les deux îlots ne se chevauchent pas.
        Assert.AreEqual("true", scene.Script(Inside(".ilot, .socle nav.outils")));
        Assert.AreEqual("true", scene.Script("document.querySelector('.ilot.gauche').getBoundingClientRect().right <= document.querySelector('.ilot.droite').getBoundingClientRect().left"));
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"));
        // La barre est en bas, au centre.
        Assert.AreEqual("true", scene.Script("(() => { const b = document.querySelector('nav.outils').getBoundingClientRect(); return innerHeight - b.bottom < 20 && Math.abs((b.left + b.right) / 2 - innerWidth / 2) < 2; })()"));
        // Aucun bouton de la barre n'est coupé par son bord.
        Assert.AreEqual("true", scene.Script("(() => { const b = document.querySelector('nav.outils').getBoundingClientRect(); return [...document.querySelectorAll('nav.outils .outil')].every((o) => { const r = o.getBoundingClientRect(); return r.width === 0 || (r.left >= b.left && r.right <= b.right); }); })()"));
        // « Ajuster » cadre le schéma entre l'en-tête et la barre : aucun équipement n'est dessous.
        // Le cadrage suit la mise en place des barres : on l'attend, il n'est pas toujours fait à la première lecture.
        scene.WaitFor("(() => { const haut = document.querySelector('.ilot.gauche').getBoundingClientRect().bottom, bas = document.querySelector('nav.outils').getBoundingClientRect().top; return [...document.querySelectorAll('svg.canevas g.equipement image, svg.canevas g.equipement .icone')].every((e) => { const r = e.getBoundingClientRect(); return r.height === 0 || (r.top >= haut - 1 && r.bottom <= bas + 1); }); })()");
        var tools = TextOf(scene, "[...document.querySelectorAll('nav.outils [data-outil]')].filter((b) => b.getBoundingClientRect().width > 0).map((b) => b.dataset.outil).join('|')");
        Assert.AreEqual(width < 600 ? "choisir|ajouter|cable|forme|texte" : "choisir|ajouter|cable|relation|forme|texte|reorganiser", tools);
        scene.Picture(name);

        // Choisir un équipement ouvre aussitôt son tiroir, par-dessus le plan (O1, V1) : le plan garde toute la fenêtre.
        ChooseOnPlan(scene, "nas");
        scene.WaitFor("document.querySelector('.volet.ouvert') !== null");
        Settle(scene);
        Assert.AreEqual("true", scene.Script("Math.abs(document.querySelector('.plan').getBoundingClientRect().width - innerWidth) < 1"));
        Assert.AreEqual("true", scene.Script(Inside(".volet.ouvert, .socle nav.outils")));
        if (width > 600)
        {
            // La barre se recentre dans ce que le tiroir laisse voir : elle ne passe pas dessous.
            Assert.AreEqual("true", scene.Script("document.querySelector('nav.outils').getBoundingClientRect().right <= document.querySelector('.volet.ouvert').getBoundingClientRect().left"));
            // Le tiroir se pose sous l'îlot de droite.
            Assert.AreEqual("true", scene.Script("document.querySelector('.volet.ouvert').getBoundingClientRect().top >= document.querySelector('.ilot.droite').getBoundingClientRect().bottom"));
        }
        scene.Picture(name + "-tiroir");

        // Échap referme le tiroir sans lâcher ce qui est choisi ; un second Échap le lâche.
        TypeOnPlan(scene, "Escape");
        scene.WaitFor("document.querySelector('.volet.ouvert') === null");
        Assert.AreEqual(1, Count(scene, "svg.canevas g.equipement.choisi"));
        TypeOnPlan(scene, "Escape");
        scene.WaitFor("document.querySelector('svg.canevas g.equipement.choisi') === null");

        // Les propriétés du schéma se demandent sous « ⋯ » ; la croix referme.
        OpenSchemaProperties(scene);
        Assert.AreEqual("Schéma", TextOf(scene, "document.querySelector('.volet.ouvert .titre').textContent.trim()"));
        scene.Script("document.querySelector('.fermer-tiroir').click()");
        scene.WaitFor("document.querySelector('.volet.ouvert') === null");
    }

    [EngineTest]
    [DataRow(ThemeKind.Slate, 1280d)]
    [DataRow(ThemeKind.Light, 470d)]
    public void Adding_goes_through_a_catalogue_or_a_slash_under_the_pointer(ThemeKind theme, double width)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: theme);
        if (width < 600)
        {
            scene.Page.Height = 540;
            Narrow(scene);
        }
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        Settle(scene);
        var name = FormattableString.Invariant($"schemas-ajouter-{ThemeName(theme)}-{width}");
        var before = Count(scene, "svg.canevas g.equipement");

        // « Ajouter » ouvre le catalogue au-dessus de la barre ; la recherche a la main.
        OpenCatalogue(scene);
        Settle(scene);
        Assert.AreEqual("true", scene.Script(Inside(".catalogue")));
        Assert.AreEqual("true", scene.Script("document.querySelector('.catalogue').getBoundingClientRect().bottom <= document.querySelector('nav.outils').getBoundingClientRect().top"));
        Assert.AreEqual("true", scene.Script("document.activeElement === document.querySelector('.catalogue .recherche')"));
        scene.Picture(name + "-catalogue");

        // Une tuile cliquée attend le plan, et le catalogue se referme.
        scene.Script("document.querySelector('.catalogue .tuile[data-genre=\"type:routeur\"]').dispatchEvent(new MouseEvent('click', { detail: 1, bubbles: true }))");
        scene.WaitFor("document.querySelector('.catalogue') === null");
        Assert.AreEqual("true", scene.Script("document.querySelector('nav.outils [data-outil=ajouter]').getAttribute('aria-pressed')").Trim('"'));
        TypeOnPlan(scene, "Escape");
        scene.WaitFor("document.querySelector('nav.outils [data-outil=ajouter]').getAttribute('aria-pressed') === 'false'");

        // Maj+clic pose tout de suite et garde le catalogue ouvert.
        OpenCatalogue(scene);
        scene.Script("document.querySelector('.catalogue .tuile[data-genre=\"type:routeur\"]').dispatchEvent(new MouseEvent('click', { detail: 1, shiftKey: true, bubbles: true }))");
        scene.WaitFor("document.querySelectorAll('svg.canevas g.equipement').length === " + (before + 1));
        Assert.AreEqual(1, Count(scene, ".catalogue"));
        // A referme le catalogue comme il l'ouvre.
        TypeOnPlan(scene, "a");
        scene.WaitFor("document.querySelector('.catalogue') === null");
        TypeOnPlan(scene, "Escape");
        TypeOnPlan(scene, "Escape");
        scene.WaitFor("document.querySelector('svg.canevas g.equipement.choisi') === null && document.querySelector('.volet.ouvert') === null");

        // « / » ouvre l'insertion rapide ; quelques lettres, Entrée : l'équipement est posé et choisi.
        TypeOnPlan(scene, "/");
        scene.WaitFor("document.querySelector('.insertion input') !== null && document.activeElement === document.querySelector('.insertion input')");
        Assert.AreEqual(6, Count(scene, ".insertion [role=option]"));
        scene.Script("(() => { const c = document.querySelector('.insertion input'); c.value = 'pare'; c.dispatchEvent(new Event('input', { bubbles: true })); })()");
        scene.WaitFor("document.querySelector('.insertion [role=option][aria-selected=true]')?.dataset.genre === 'type:pare-feu'");
        Settle(scene);
        Assert.AreEqual("true", scene.Script(Inside(".insertion")));
        scene.Picture(name + "-insertion");
        scene.Script("document.querySelector('.insertion input').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }))");
        scene.WaitFor("document.querySelector('.insertion') === null && document.querySelectorAll('svg.canevas g.equipement').length === " + (before + 2));
        scene.WaitFor("document.querySelectorAll('svg.canevas g.equipement.choisi').length === 1");

        // Rien de choisi : S pose un switch, F un pare-feu. Avec un équipement choisi, les lettres ne posent rien.
        TypeOnPlan(scene, "f");
        Assert.AreEqual(before + 2, Count(scene, "svg.canevas g.equipement"));
        TypeOnPlan(scene, "Escape");
        TypeOnPlan(scene, "Escape");
        scene.WaitFor("document.querySelector('svg.canevas g.equipement.choisi') === null");
        TypeOnPlan(scene, "s");
        scene.WaitFor("document.querySelectorAll('svg.canevas g.equipement').length === " + (before + 3));
        TypeOnPlan(scene, "Escape");
        TypeOnPlan(scene, "Escape");
        scene.WaitFor("document.querySelector('svg.canevas g.equipement.choisi') === null");
        TypeOnPlan(scene, "f");
        scene.WaitFor("document.querySelectorAll('svg.canevas g.equipement').length === " + (before + 4));

        // Échap referme l'insertion sans rien poser.
        TypeOnPlan(scene, "Escape");
        TypeOnPlan(scene, "Escape");
        TypeOnPlan(scene, "/");
        scene.WaitFor("document.querySelector('.insertion input') !== null");
        scene.Script("document.querySelector('.insertion input').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }))");
        scene.WaitFor("document.querySelector('.insertion') === null");
        Assert.AreEqual(before + 4, Count(scene, "svg.canevas g.equipement"));
    }

    [EngineTest]
    [DataRow(1280d)]
    [DataRow(470d)]
    public void The_pages_and_the_mode_open_from_the_header(double width)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: ThemeKind.Slate);
        if (width < 600)
        {
            scene.Page.Height = 540;
            Narrow(scene);
        }
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        var name = FormattableString.Invariant($"schemas-cadre-pages-{width}");

        // Le nom de la page ouvre la bande d'onglets, sous l'en-tête ; Échap la referme.
        Assert.AreEqual("1/1", TextOf(scene, "document.querySelector('[data-outil=pages] .rang-page').textContent.trim()"));
        OpenPages(scene);
        Settle(scene);
        Assert.AreEqual("true", scene.Script(Inside(".fenetre-pages")));
        Assert.AreEqual("true", scene.Script("document.querySelector('.fenetre-pages').getBoundingClientRect().top >= document.querySelector('.ilot.gauche').getBoundingClientRect().bottom"));
        scene.Picture(name);
        TypeOnPlan(scene, "Escape");
        scene.WaitFor("document.querySelector('.fenetre-pages') === null");

        // Le mode de création est sous « ⋯ », avec ce qui a quitté l'en-tête.
        scene.Script("document.querySelector('.ancre.plus > button').click()");
        scene.WaitFor("document.querySelector('.ancre.plus .menu') !== null");
        Settle(scene);
        Assert.AreEqual("Simplifié|Avancé", TextOf(scene, "[...document.querySelectorAll('.ancre.plus .menu .segments.mode button')].map((b) => b.textContent.trim()).join('|')"));
        Assert.AreEqual("true", scene.Script(Inside(".ancre.plus .menu")));
        var entries = TextOf(scene, "[...document.querySelectorAll('.ancre.plus .menu > button, .ancre.plus .menu > span > button')].filter((b) => b.getBoundingClientRect().width > 0).map((b) => b.textContent.trim().replace(/\\s+/g, ' ')).join('|')");
        StringAssert.Contains(entries, "Propriétés du schéma", StringComparison.Ordinal);
        StringAssert.Contains(entries, "Chercher dans le schéma", StringComparison.Ordinal);
        StringAssert.Contains(entries, "Importer…", StringComparison.Ordinal);
        StringAssert.Contains(entries, "Imprimer…", StringComparison.Ordinal);
        StringAssert.Contains(entries, "Plan IP", StringComparison.Ordinal);
        scene.Picture(name + "-plus");
        scene.Script("document.querySelector('.ancre.plus > button').click()");

        // Mode simplifié : la même barre, sans le plateau ; « Ajouter » y est aussi.
        SchemaMode(scene, "simplifie");
        Settle(scene);
        Assert.AreEqual(0, Count(scene, "footer.plateau"));
        Assert.AreEqual(1, Count(scene, "nav.outils [data-outil=ajouter]"));
        Assert.AreEqual("true", scene.Script(Inside(".ilot, .socle nav.outils")));
        Assert.AreEqual("true", scene.Script("(() => { const b = document.querySelector('nav.outils').getBoundingClientRect(); return [...document.querySelectorAll('nav.outils .outil')].every((o) => { const r = o.getBoundingClientRect(); return r.width === 0 || (r.left >= b.left && r.right <= b.right); }); })()"));
        scene.Picture(name + "-simplifie");
        OpenCatalogue(scene);
        Assert.AreEqual("true", scene.Script(Inside(".catalogue")));
    }
}
