using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

// Les barres du mode avancé (planche 53C) : cinq outils en haut ; en bas, une seule pilule, au centre, pour voir, ranger
// et afficher. « Affichage » est le seul endroit des étiquettes, du style des câbles et de la mini-carte.
public sealed partial class SchemasPageTests
{
    private const string Pill = ".pied .pilule";

    private static string ToolNames(IslandScene scene) =>
        TextOf(scene, "[...document.querySelectorAll('nav.outils > .outil[data-outil], nav.outils > .ancre > .outil[data-outil]')].filter((b) => b.getBoundingClientRect().width > 0).map((b) => b.dataset.outil + ':' + b.innerText.replace(/\\s+/g, ' ').trim()).join('|')");

    private static void TypeLetter(IslandScene scene, string key) =>
        scene.Script("document.querySelector('dialog.editeur-topologie').dispatchEvent(new KeyboardEvent('keydown', { key: '" + key + "', bubbles: true, cancelable: true }))");

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void The_advanced_bars_keep_five_tools_on_top_and_one_pill_at_the_bottom(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        scene.Page.Width = 1720;
        TestShell.Flush();
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        Settle(scene);

        // En haut : cinq outils, avec leur lettre ; ni style des câbles, ni densité des étiquettes.
        Assert.AreEqual("choisir:Sélection V|cable:Connecter C|relation:Relation R|forme:Zone Z|texte:Texte et média T|diagnostic:Diagnostic · 0", ToolNames(scene));
        Assert.AreEqual(0, Count(scene, "nav.outils [data-trace], nav.outils [data-densite]"));
        StringAssert.Contains(TextOf(scene, "document.querySelector('nav.outils [data-outil=diagnostic]').title"), "15 équipement(s) · 19 lien(s) · 0 point(s) à vérifier", StringComparison.Ordinal);

        // En bas : une pilule, au centre du plan, en une ligne ; le compte du schéma n'y est plus.
        Assert.AreEqual("true", scene.Script("(() => { const p = document.querySelector('" + Pill + "').getBoundingClientRect(); const plan = document.querySelector('.plan').getBoundingClientRect(); return Math.abs((p.left + p.right) / 2 - (plan.left + plan.right) / 2) <= 1 && p.height < 50 && p.left >= plan.left && p.right <= plan.right; })()"));
        Assert.AreEqual(
            "Chercher dans le schéma|Déplacer le plan|Zoom arrière|Zoom avant|Tout voir|Espacer|Resserrer|Réorganiser|Affichage|Grille et aimantation",
            TextOf(scene, "[...document.querySelectorAll('" + Pill + " > .outil, " + Pill + " > .ancre > .outil')].filter((b) => b.getBoundingClientRect().width > 0 && !b.classList.contains('niveau')).map((b) => b.getAttribute('aria-label') ?? b.textContent.replace(/\\s+/g, ' ').trim()).join('|')"));
        Assert.AreEqual("Ajuster|Espacer|Resserrer|Réorganiser|Affichage|Grille", TextOf(scene, "[...document.querySelectorAll('" + Pill + " .nom-pilule')].filter((n) => n.getBoundingClientRect().width > 0).map((n) => n.textContent).join('|')"));
        Assert.AreEqual(0, Count(scene, ".etat-diagnostic"));
        scene.Picture($"schemas-barres-large-{suffix}");

        // « Connecter ▾ » : la boîte des interfaces d'abord, puis les supports.
        scene.Script("document.querySelector('nav.outils [data-outil=cable]').click()");
        scene.WaitFor("document.querySelector('.menu-cables [data-geste=connecter-interfaces]') !== null");
        Assert.AreEqual("Connecter des interfaces…", TextOf(scene, "document.querySelector('.menu-cables button').textContent.trim()"));
        scene.Script("document.querySelector('nav.outils [data-outil=cable]').click()");

        // « Zone ▾ » : les zones puis les formes ; notes et flèches sont sous « Texte et média ▾ ».
        scene.Script("document.querySelector('nav.outils [data-outil=forme]').click()");
        scene.WaitFor("document.querySelector('.menu-formes') !== null");
        Assert.AreEqual("Zone|Zone ronde|Rectangle|Ellipse|Nuage|Cylindre", TextOf(scene, "[...document.querySelectorAll('.menu-formes .tuiles button')].map((b) => b.textContent.trim()).join('|')"));
        scene.Script("document.querySelector('nav.outils [data-outil=texte]').click()");
        scene.WaitFor("document.querySelector('.menu-medias') !== null && document.querySelector('.menu-formes') === null");
        Assert.AreEqual("Texte|Note|Flèche|Image…", TextOf(scene, "[...document.querySelectorAll('.menu-medias button')].map((b) => b.textContent.trim()).join('|')"));
        scene.Picture($"schemas-barres-texte-et-media-{suffix}");
        scene.Script("document.querySelector('.menu-medias [data-media=note]').click()");
        scene.WaitFor("document.querySelector('.menu-medias') === null && document.querySelectorAll('svg.canevas g.annotation').length === 1");

        // « Affichage ▾ » : étiquettes, cases, style des câbles, mini-carte ; il s'ouvre vers le haut, dans le plan.
        scene.Script("document.querySelector('" + Pill + " button[aria-label=Affichage]').click()");
        scene.WaitFor("document.querySelector('.menu-affichage') !== null");
        Assert.AreEqual("Étiquettes|Câbles|Plan", TextOf(scene, "[...document.querySelectorAll('.menu-affichage .titre-menu')].map((t) => t.textContent.trim()).join('|')"));
        Assert.AreEqual(3, Count(scene, ".menu-affichage [data-densite]"));
        Assert.AreEqual(3, Count(scene, ".menu-affichage [data-trace]"));
        Assert.AreEqual("true", scene.Script("(() => { const m = document.querySelector('.menu-affichage').getBoundingClientRect(); const plan = document.querySelector('.plan').getBoundingClientRect(); return m.top >= plan.top && m.bottom <= document.querySelector('" + Pill + "').getBoundingClientRect().top && m.right <= plan.right; })()"));
        Assert.AreEqual(1, Count(scene, "svg.mini-carte, .mini-carte"));
        scene.Picture($"schemas-barres-affichage-{suffix}");
        scene.Script("document.querySelector('.menu-affichage [data-option=mini-carte]').click()");
        scene.WaitFor("document.querySelector('.mini-carte') === null");
        scene.Script("document.querySelector('.menu-affichage [data-trace=coudes]').click()");
        scene.WaitFor("document.querySelector('.menu-affichage [data-trace=coudes]').getAttribute('aria-pressed') === 'true'");
        scene.Script("document.querySelector('" + Pill + " button[aria-label=Affichage]').click()");
        scene.WaitFor("document.querySelector('.menu-affichage') === null");

        // « Réorganiser ▾ » est dans la pilule, et son menu tient dans la fenêtre.
        scene.Script("document.querySelector('" + Pill + " [data-outil=reorganiser]').click()");
        scene.WaitFor("document.querySelector('.menu-reorganiser') !== null");
        Assert.AreEqual("true", scene.Script("(() => { const m = document.querySelector('.menu-reorganiser').getBoundingClientRect(); return m.top >= 0 && m.bottom <= innerHeight && m.left >= 0 && m.right <= innerWidth; })()"));
        Assert.AreEqual(0, Count(scene, "header [data-outil=reorganiser]"));
        scene.Script("document.querySelector('" + Pill + " [data-outil=reorganiser]').click()");

        // Les lettres : rien de choisi, elles prennent l'outil ; un équipement choisi, C ouvre toujours la boîte de connexion.
        scene.Script("document.querySelector('nav.outils [data-outil=choisir]').click()");
        scene.Script("document.querySelector('dialog.editeur-topologie').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }))");
        scene.WaitFor("document.querySelectorAll('svg.canevas .choisi, svg.canevas .choisie').length === 0");
        TypeLetter(scene, "t");
        scene.WaitFor("document.querySelector('nav.outils [data-outil=texte]').getAttribute('aria-pressed') === 'true'");
        TypeLetter(scene, "z");
        scene.WaitFor("document.querySelector('nav.outils [data-outil=forme]').getAttribute('aria-pressed') === 'true'");
        TypeLetter(scene, "r");
        scene.WaitFor("document.querySelector('nav.outils [data-outil=relation]').getAttribute('aria-pressed') === 'true'");
        TypeLetter(scene, "c");
        scene.WaitFor("document.querySelector('nav.outils [data-outil=cable]').getAttribute('aria-pressed') === 'true'");
        TypeLetter(scene, "v");
        scene.WaitFor("document.querySelector('nav.outils [data-outil=choisir]').getAttribute('aria-pressed') === 'true'");
        scene.Script("(() => { const e = document.querySelector('svg.canevas g.equipement[data-id=esxi]'); e.focus(); e.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', code: 'Enter', bubbles: true, cancelable: true })); })()");
        scene.WaitFor("document.querySelector('svg.canevas g.equipement[data-id=esxi]').classList.contains('choisi')");
        TypeLetter(scene, "c");
        scene.WaitFor("document.querySelector('dialog.connexion[open], dialog[open] .connexion, dialog[open][aria-labelledby*=connexion]') !== null || document.querySelectorAll('dialog[open]').length >= 2");
        Assert.AreEqual("true", scene.Script("document.querySelector('nav.outils [data-outil=choisir]').getAttribute('aria-pressed') === 'true'"), "C sur un équipement choisi ne prend pas le câble en main.");
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void The_pill_keeps_zoom_and_fit_in_a_narrow_window_and_icons_in_a_medium_one(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        Settle(scene);

        // Fenêtre moyenne : les mêmes commandes, sans leurs noms ; la pilule reste en une ligne, dans le plan.
        Assert.AreEqual(0, Count(scene, Pill + " .nom-pilule:not([hidden])") - Count(scene, Pill + " .nom-pilule"));
        Assert.AreEqual("true", scene.Script("[...document.querySelectorAll('" + Pill + " .nom-pilule')].every((n) => n.getBoundingClientRect().width === 0)"));
        Assert.AreEqual("true", scene.Script("(() => { const p = document.querySelector('" + Pill + "').getBoundingClientRect(); const plan = document.querySelector('.plan').getBoundingClientRect(); return p.height < 50 && p.left >= plan.left && p.right <= plan.right; })()"));
        scene.Picture($"schemas-barres-moyen-{suffix}");

        // Fenêtre étroite : zoom, Ajuster et « ⋯ » ; la barre du haut garde Sélection, Connecter et Zone.
        scene.Page.Width = 470;
        scene.Page.Height = 540;
        TestShell.Flush();
        scene.WaitFor("document.documentElement.clientWidth <= 480");
        Settle(scene);
        Assert.AreEqual("choisir:Sélection|cable:Connecter|forme:Zone", ToolNames(scene));
        Assert.AreEqual(
            "Zoom arrière|Zoom avant|Tout voir|Autres commandes du plan",
            TextOf(scene, "[...document.querySelectorAll('" + Pill + " > .outil, " + Pill + " > .ancre > .outil')].filter((b) => b.getBoundingClientRect().width > 0 && !b.classList.contains('niveau')).map((b) => b.getAttribute('aria-label')).join('|')"));
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "Pas de défilement de côté.");
        scene.Script("document.querySelector('" + Pill + " [data-geste=pilule-plus]').click()");
        scene.WaitFor("document.querySelector('.menu-pilule') !== null");
        Assert.AreEqual("Chercher|Déplacer le plan|Espacer|Resserrer|Réorganiser|Affichage…|Grille et aimantation", TextOf(scene, "[...document.querySelectorAll('.menu-pilule button')].map((b) => b.textContent.trim()).join('|')"));
        Assert.AreEqual("true", scene.Script("(() => { const m = document.querySelector('.menu-pilule').getBoundingClientRect(); return m.top >= document.querySelector('.plan').getBoundingClientRect().top && m.left >= 0 && m.right <= innerWidth; })()"));
        Settle(scene);
        scene.Picture($"schemas-barres-etroit-{suffix}");
        scene.Script("document.querySelector('.menu-pilule [data-menu=affichage]').click()");
        scene.WaitFor("document.querySelector('.menu-affichage') !== null && document.querySelector('.menu-pilule') === null");
        Assert.AreEqual("true", scene.Script("(() => { const m = document.querySelector('.menu-affichage').getBoundingClientRect(); return m.top >= document.querySelector('.plan').getBoundingClientRect().top && m.left >= 0 && m.right <= innerWidth; })()"));
        Settle(scene);
        scene.Picture($"schemas-barres-etroit-affichage-{suffix}");

        // « Plus » garde le texte, la note, la flèche et l'image, que la barre n'a plus la place de montrer.
        scene.Script("document.querySelector('.ancre.plus > button').click()");
        scene.WaitFor("document.querySelector('.ancre.plus .menu') !== null");
        var entries = TextOf(scene, "[...document.querySelectorAll('.ancre.plus .menu button')].filter((b) => b.getBoundingClientRect().width > 0).map((b) => b.textContent.trim()).join('|')");
        StringAssert.Contains(entries, "Texte|Note|Flèche|Image…", StringComparison.Ordinal);
    }
}
