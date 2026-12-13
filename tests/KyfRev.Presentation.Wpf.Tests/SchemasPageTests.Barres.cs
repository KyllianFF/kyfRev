using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

// La barre du mode avancé (planche 53C, puis 54B : une seule barre, en bas au centre) : les outils, « Réorganiser », le zoom
// et « Affichage », seul endroit des étiquettes, du style des câbles, de la grille et de la mini-carte.
public sealed partial class SchemasPageTests
{
    private const string Bar = "nav.outils";

    /// <summary>Les commandes que la barre montre, par leur nom pour un lecteur d'écran, ou leur texte.</summary>
    private static string BarCommands(IslandScene scene) =>
        TextOf(scene, "[...document.querySelectorAll('nav.outils .outil')].filter((b) => b.getBoundingClientRect().width > 0 && !b.classList.contains('niveau')).map((b) => b.getAttribute('aria-label') ?? b.innerText.replace(/\\s+/g, ' ').trim()).join('|')");

    private static string ToolNames(IslandScene scene) =>
        TextOf(scene, "[...document.querySelectorAll('nav.outils > .outil[data-outil], nav.outils > .ancre > .outil[data-outil]')].filter((b) => b.getBoundingClientRect().width > 0).map((b) => b.dataset.outil + ':' + b.innerText.replace(/\\s+/g, ' ').trim()).join('|')");

    private static void TypeLetter(IslandScene scene, string key) =>
        scene.Script("document.querySelector('dialog.editeur-topologie').dispatchEvent(new KeyboardEvent('keydown', { key: '" + key + "', bubbles: true, cancelable: true }))");

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void The_advanced_mode_keeps_its_tools_in_one_bar_at_the_bottom(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        scene.Page.Width = 1720;
        TestShell.Flush();
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        Settle(scene);

        // Une seule barre : les outils avec leur lettre, puis ranger, voir, afficher ; ni style des câbles, ni densité des étiquettes.
        Assert.AreEqual("choisir:Sélection V|ajouter:Ajouter A|cable:Connecter C|relation:Relation R|forme:Zone Z|texte:Texte T|reorganiser:Réorganiser", ToolNames(scene));
        Assert.AreEqual("Sélection|Déplacer le plan|Ajouter A|Connecter C|Relation R|Zone Z|Texte T|Réorganiser|Zoom arrière|Zoom avant|Tout voir|Affichage", BarCommands(scene));
        Assert.AreEqual(0, Count(scene, "nav.outils [data-trace], nav.outils [data-densite], nav.outils [data-outil=diagnostic], .plan .pied, .etat-diagnostic"));
        // En bas, au centre de la fenêtre, en une ligne.
        Assert.AreEqual("true", scene.Script("(() => { const p = document.querySelector('" + Bar + "').getBoundingClientRect(); return Math.abs((p.left + p.right) / 2 - innerWidth / 2) <= 1 && p.height < 56 && p.left >= 0 && p.right <= innerWidth && innerHeight - p.bottom < 20; })()"));
        // Le compte du schéma est sous « ⋯ », avec ses propriétés.
        scene.Script("document.querySelector('.ancre.plus > button').click()");
        scene.WaitFor("document.querySelector('.ancre.plus .menu [data-outil=diagnostic]') !== null");
        StringAssert.Contains(TextOf(scene, "document.querySelector('.ancre.plus .menu [data-outil=diagnostic]').title"), "15 équipement(s) · 19 lien(s) · 0 point(s) à vérifier", StringComparison.Ordinal);
        scene.Script("document.querySelector('.ancre.plus > button').click()");
        scene.WaitFor("document.querySelector('.ancre.plus .menu') === null");
        scene.Picture($"schemas-barres-large-{suffix}");

        // « Connecter ▾ » : la boîte des interfaces d'abord, puis les supports.
        scene.Script("document.querySelector('nav.outils [data-outil=cable]').click()");
        scene.WaitFor("document.querySelector('.menu-cables [data-geste=connecter-interfaces]') !== null");
        Assert.AreEqual("Connecter des interfaces…", TextOf(scene, "document.querySelector('.menu-cables button').textContent.trim()"));
        scene.Script("document.querySelector('nav.outils [data-outil=cable]').click()");

        // « Zone ▾ » : les zones puis les formes ; notes et flèches sont sous « Texte ▾ ».
        scene.Script("document.querySelector('nav.outils [data-outil=forme]').click()");
        scene.WaitFor("document.querySelector('.menu-formes') !== null");
        Assert.AreEqual("Zone|Zone ronde|Rectangle|Ellipse|Nuage|Cylindre", TextOf(scene, "[...document.querySelectorAll('.menu-formes .tuiles button')].map((b) => b.textContent.trim()).join('|')"));
        scene.Script("document.querySelector('nav.outils [data-outil=texte]').click()");
        scene.WaitFor("document.querySelector('.menu-medias') !== null && document.querySelector('.menu-formes') === null");
        Assert.AreEqual("Texte|Note|Flèche|Image…", TextOf(scene, "[...document.querySelectorAll('.menu-medias button')].map((b) => b.textContent.trim()).join('|')"));
        scene.Picture($"schemas-barres-texte-et-media-{suffix}");
        scene.Script("document.querySelector('.menu-medias [data-media=note]').click()");
        scene.WaitFor("document.querySelector('.menu-medias') === null && document.querySelectorAll('svg.canevas g.annotation').length === 1");

        // « Affichage ▾ » : étiquettes, cases, style des câbles, mini-carte et grille ; il s'ouvre vers le haut, dans la fenêtre.
        scene.Script("document.querySelector('" + Bar + " button[aria-label=Affichage]').click()");
        scene.WaitFor("document.querySelector('.menu-affichage') !== null");
        Assert.AreEqual("Étiquettes|Câbles|Plan", TextOf(scene, "[...document.querySelectorAll('.menu-affichage .titre-menu')].map((t) => t.textContent.trim()).join('|')"));
        Assert.AreEqual(3, Count(scene, ".menu-affichage [data-densite]"));
        Assert.AreEqual(3, Count(scene, ".menu-affichage [data-trace]"));
        Assert.AreEqual("true", scene.Script("(() => { const m = document.querySelector('.menu-affichage').getBoundingClientRect(); return m.top >= 0 && m.bottom <= document.querySelector('" + Bar + "').getBoundingClientRect().top && m.left >= 0 && m.right <= innerWidth; })()"));
        Assert.AreEqual(1, Count(scene, ".menu-affichage [data-option=grille]"));
        Assert.AreEqual(1, Count(scene, "svg.mini-carte, .mini-carte"));
        scene.Picture($"schemas-barres-affichage-{suffix}");
        scene.Script("document.querySelector('.menu-affichage [data-option=mini-carte]').click()");
        scene.WaitFor("document.querySelector('.mini-carte') === null");
        scene.Script("document.querySelector('.menu-affichage [data-trace=coudes]').click()");
        scene.WaitFor("document.querySelector('.menu-affichage [data-trace=coudes]').getAttribute('aria-pressed') === 'true'");
        scene.Script("document.querySelector('" + Bar + " button[aria-label=Affichage]').click()");
        scene.WaitFor("document.querySelector('.menu-affichage') === null");

        // « Réorganiser ▾ » est dans la barre, et son menu tient dans la fenêtre.
        scene.Script("document.querySelector('" + Bar + " [data-outil=reorganiser]').click()");
        scene.WaitFor("document.querySelector('.menu-reorganiser') !== null");
        Assert.AreEqual("true", scene.Script("(() => { const m = document.querySelector('.menu-reorganiser').getBoundingClientRect(); return m.top >= 0 && m.bottom <= innerHeight && m.left >= 0 && m.right <= innerWidth; })()"));
        Assert.AreEqual(0, Count(scene, "header [data-outil=reorganiser]"));
        scene.Script("document.querySelector('" + Bar + " [data-outil=reorganiser]').click()");

        // Les lettres : rien de choisi, elles prennent l'outil ; un équipement choisi, C ouvre toujours la boîte de connexion.
        scene.Script("document.querySelector('nav.outils [data-outil=choisir]').click()");
        // Échap referme d'abord le tiroir de la note qu'on vient de poser, puis lâche ce qui est choisi.
        scene.Script("document.querySelector('dialog.editeur-topologie').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }))");
        scene.WaitFor("document.querySelector('.volet.ouvert') === null");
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
    public void The_bar_loses_its_names_then_its_buttons_as_the_window_narrows(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        scene.Page.Width = 1100;
        TestShell.Flush();
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        Settle(scene);

        // Fenêtre moyenne : les mêmes commandes, sans leurs lettres ni les noms de ce qui a une icône ; une ligne, dans la fenêtre.
        Assert.AreEqual("true", scene.Script("[...document.querySelectorAll('" + Bar + " .touche, " + Bar + " .b-affichage .nom-barre, " + Bar + " .b-reorganiser .nom-pilule')].every((n) => n.getBoundingClientRect().width === 0)"));
        Assert.AreEqual("Sélection|Déplacer le plan|Ajouter|Connecter|Relation|Zone|Texte|Réorganiser|Zoom arrière|Zoom avant|Tout voir|Affichage", BarCommands(scene));
        Assert.AreEqual("true", scene.Script("(() => { const p = document.querySelector('" + Bar + "').getBoundingClientRect(); return p.height < 56 && p.left >= 0 && p.right <= innerWidth; })()"));
        scene.Picture($"schemas-barres-moyen-{suffix}");

        // Fenêtre étroite : Sélection, Ajouter, Connecter, Zone, Texte, Ajuster et « ⋯ ».
        scene.Page.Width = 470;
        scene.Page.Height = 540;
        TestShell.Flush();
        scene.WaitFor("document.documentElement.clientWidth <= 480");
        Settle(scene);
        Assert.AreEqual("Sélection|Ajouter|Connecter|Zone|Texte|Tout voir|Autres commandes du plan", BarCommands(scene));
        Assert.AreEqual("true", scene.Script("(() => { const p = document.querySelector('" + Bar + "').getBoundingClientRect(); return p.height < 56 && p.left >= 0 && p.right <= innerWidth; })()"));
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "Pas de défilement de côté.");
        scene.Script("document.querySelector('" + Bar + " [data-geste=pilule-plus]').click()");
        scene.WaitFor("document.querySelector('.menu-pilule') !== null");
        var rest = TextOf(scene, "[...document.querySelectorAll('.menu-pilule button')].map((b) => b.textContent.trim()).join('|')");
        StringAssert.StartsWith(rest, "Déplacer le plan|Relation : ", StringComparison.Ordinal);
        StringAssert.EndsWith(rest, "|Espacer|Resserrer|Réorganiser|Zoom arrière|Zoom avant|Affichage…", StringComparison.Ordinal);
        Assert.AreEqual("true", scene.Script("(() => { const m = document.querySelector('.menu-pilule').getBoundingClientRect(); return m.top >= 0 && m.left >= 0 && m.right <= innerWidth && m.bottom <= document.querySelector('" + Bar + "').getBoundingClientRect().top; })()"));
        Settle(scene);
        scene.Picture($"schemas-barres-etroit-{suffix}");
        scene.Script("document.querySelector('.menu-pilule [data-menu=affichage]').click()");
        scene.WaitFor("document.querySelector('.menu-affichage') !== null && document.querySelector('.menu-pilule') === null");
        Assert.AreEqual("true", scene.Script("(() => { const m = document.querySelector('.menu-affichage').getBoundingClientRect(); return m.top >= 0 && m.left >= 0 && m.right <= innerWidth; })()"));
        Settle(scene);
        scene.Picture($"schemas-barres-etroit-affichage-{suffix}");
        scene.Script("document.querySelector('.menu-affichage [data-option=grille]').click()");

        // « ⋯ », dans l'en-tête, garde le texte, la note, la flèche et l'image, les relations et les vues.
        scene.Script("document.querySelector('.ancre.plus > button').click()");
        scene.WaitFor("document.querySelector('.ancre.plus .menu') !== null");
        var entries = TextOf(scene, "[...document.querySelectorAll('.ancre.plus .menu button')].filter((b) => b.getBoundingClientRect().width > 0).map((b) => b.textContent.trim()).join('|')");
        StringAssert.Contains(entries, "Texte|Note|Flèche|Image…", StringComparison.Ordinal);
    }
}
