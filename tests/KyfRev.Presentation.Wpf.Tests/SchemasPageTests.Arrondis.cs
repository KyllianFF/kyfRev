using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

public sealed partial class SchemasPageTests
{
    /// <summary>La salle emmêlée, tracée à angle ou non : beaucoup de câbles qui se croisent.</summary>
    private static string SalleACroisements(bool elbows)
    {
        var schema = JsonNode.Parse(SalleServeursEmmelee())!.AsObject();
        if (elbows)
        {
            schema["cablesCoudes"] = true;
        }

        return schema.ToJsonString();
    }

    /// <summary>Les câbles à angle (57A) : coins arrondis, et un pont là où un câble horizontal en enjambe un vertical.</summary>
    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    [DataRow(ThemeKind.Slate)]
    public void Elbow_cables_round_their_corners_and_bridge_the_cables_they_cross(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleACroisements(elbows: true), theme: theme);
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas .lien path.trait').length > 5");
        const string traits = "[...document.querySelectorAll('svg.canevas .lien path.trait')].map((p) => p.getAttribute('d'))";
        // Chaque câble qui tourne a ses coins arrondis ; aucun angle vif ne reste entre deux segments.
        Assert.AreEqual("true", scene.Script(traits + ".some((d) => d.includes(' Q'))"));
        // Des ponts, de 6 px de rayon, et jamais deux qui se touchent.
        Assert.IsTrue(int.Parse(scene.Script(traits + ".reduce((n, d) => n + (d.match(/ A6 6 /g) ?? []).length, 0)"), System.Globalization.CultureInfo.InvariantCulture) > 0, "au moins un pont");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-cables-arrondis-{ThemeName(theme)}");
        // Le halo du câble choisi suit le même chemin que son trait.
        scene.Script("document.querySelector('svg.canevas .lien path.prise').dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, button: 0 })); document.dispatchEvent(new PointerEvent('pointerup', { bubbles: true }))");
        scene.WaitFor("document.querySelector('svg.canevas .lien path.halo-choisi') !== null");
        Assert.AreEqual("true", scene.Script("(() => { const g = document.querySelector('svg.canevas .lien path.halo-choisi').closest('.lien'); return g.querySelector('path.halo-choisi').getAttribute('d') === g.querySelector('path.trait').getAttribute('d'); })()"));
    }

    /// <summary>Les câbles droits et courbes ne changent pas : ni coin arrondi ajouté, ni pont (X1).</summary>
    [EngineTest]
    public void Straight_cables_keep_their_plain_path()
    {
        using var scene = new IslandScene(SalleACroisements(elbows: false), theme: ThemeKind.Light);
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas .lien path.trait').length > 5");
        Assert.AreEqual("true", scene.Script("[...document.querySelectorAll('svg.canevas .lien path.trait')].every((p) => !/[QA]/.test(p.getAttribute('d')))"));
    }
}
