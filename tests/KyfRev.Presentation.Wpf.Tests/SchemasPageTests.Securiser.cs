using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

// « Sécuriser » en prévisualisation (rangée 51C) : sur une salle à deux cœurs, les ajouts se montrent sur le plan lui-même.
public sealed partial class SchemasPageTests
{
    [EngineTest]
    [DataRow(ThemeKind.Light, false)]
    [DataRow(ThemeKind.Dark, false)]
    [DataRow(ThemeKind.Light, true)]
    [DataRow(ThemeKind.Slate, false)]
    [DataRow(ThemeKind.Slate, true)]
    public void Hardening_shows_on_the_plan_itself_before_anything_is_written(ThemeKind theme, bool narrow)
    {
        using var scene = new IslandScene(SalleServeursEmmelee(), theme: theme);
        var id = scene.Schemas.Schemas().Value.Single().Id;
        var before = scene.Schemas.Read(id).Value.Text;
        OpenInAdvancedMode(scene);
        scene.Script("document.querySelector('[data-outil=reorganiser]').click()");
        scene.WaitFor("document.querySelector('.menu-reorganiser [data-disposition=conseillee]') !== null");
        scene.Script("document.querySelector('.menu-reorganiser [data-disposition=conseillee]').click()");
        scene.WaitFor("document.querySelector('.annonce')?.textContent.includes('Rangé en')");
        UiThread.Until(() => scene.Schemas.Read(id).Value.Text != before, TimeSpan.FromSeconds(20));
        var tidy = scene.Schemas.Read(id).Value.Text;

        scene.Script("document.querySelector('[data-outil=revue]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-geste=securiser]') !== null");
        scene.Script("document.querySelector('[data-revue] [data-geste=securiser]').click()");
        scene.WaitFor("document.querySelector('[data-revue] [data-niveau=renforce]') !== null");
        scene.Script("document.querySelector('[data-revue] [data-niveau=renforce]').click()");
        // Haute Dispo sur deux cœurs déjà là : la paire de pare-feu, le second lien WAN, pas de troisième cœur.
        scene.WaitFor("document.querySelector('[data-revue] [data-ajout=pare-feu-ha]') !== null && document.querySelector('[data-revue] [data-ajout=wan-double]') !== null");
        Assert.AreEqual(0, Count(scene, "[data-revue] [data-ajout=coeur-double]"));
        scene.WaitFor("document.querySelectorAll('svg.canevas .pave.apercu-ajout').length >= 5");
        // Aucun câble ne contourne le pare-feu : les deux du routeur vers les cœurs sont rebranchés.
        Assert.AreEqual(2, Count(scene, "svg.canevas g.lien.apercu-rebranche"));
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-revue] [data-apercu-etat]').textContent"), "descend d'un rang", StringComparison.Ordinal);
        // Ce qui change de place garde un contour pointillé à son ancienne place (55B), et le pied le compte.
        Assert.IsTrue(Count(scene, "svg.canevas rect[data-ancienne-place]") >= 1);
        StringAssert.Contains(TextOf(scene, "document.querySelector('[data-revue] [data-bilan]').textContent"), "déplacé", StringComparison.Ordinal);
        if (narrow)
        {
            Narrow(scene);
        }

        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-securiser-apercu-{theme switch { ThemeKind.Dark => "sombre", ThemeKind.Slate => "ardoise", _ => "clair" }}{(narrow ? "-470" : string.Empty)}");
        Assert.AreEqual(tidy, scene.Schemas.Read(id).Value.Text, "la prévisualisation n'écrit rien");
    }
}
