using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

// Le relief d'un équipement (planche 53G, variante G1) : choisi ou survolé, il ne s'encadre plus. Un liseré net suit la
// silhouette de son icône, la même forme pleine est décalée en bas à droite, et l'icône monte.
public sealed partial class SchemasPageTests
{
    private static string Relief(IslandScene scene, string id) =>
        TextOf(scene, "document.querySelector('svg.canevas g.equipement[data-id=" + id + "] .icone').dataset.relief");

    private static string IconStyle(IslandScene scene, string id, string property) =>
        TextOf(scene, "getComputedStyle(document.querySelector('svg.canevas g.equipement[data-id=" + id + "] .icone'))." + property);

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void A_chosen_or_hovered_device_rises_with_a_sharp_mark_instead_of_a_frame(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleAPannes(), theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        OpenInAdvancedMode(scene);
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 19");
        // Le plan se cadre à sa première mesure : sans elle, le point visé ne serait plus sous le pointeur.
        FramePlan(scene);
        Settle(scene);

        // Au repos : l'ombre fine de toujours, l'icône à sa place.
        Assert.AreEqual("ombre", Relief(scene, "esxi"));
        Assert.AreEqual("none", IconStyle(scene, "esxi", "transform"));

        // Le pointeur dessus : la marque fine, l'icône monte de 2 px, et plus de pavé gris derrière elle.
        var (x, y) = PointDe(scene, "svg.canevas g.equipement[data-id=nas] .pave", 0.5, 0.5);
        // Le pointeur arrive de côté, en deux pas : un seul, le tout premier, se perd parfois avant que le plan l'entende.
        scene.Mouse("mouseMoved", x - 40, y - 40);
        scene.Mouse("mouseMoved", x, y);
        scene.Mouse("mouseMoved", x + 1, y + 1);
        scene.WaitFor("document.querySelector('svg.canevas g.equipement[data-id=nas] .icone').dataset.relief === 'effleure'");
        Settle(scene);
        Assert.AreEqual("url(\"#effleure\")", IconStyle(scene, "nas", "filter"));
        Assert.AreEqual("matrix(1, 0, 0, 1, -1, -2)", IconStyle(scene, "nas", "transform"));
        Assert.AreEqual("rgba(0, 0, 0, 0)", TextOf(scene, "getComputedStyle(document.querySelector('svg.canevas g.equipement[data-id=nas] .pave')).fill"));
        Assert.AreEqual(0, Count(scene, "svg.canevas .cadre-accent"));

        // Le pointeur s'en va : l'icône redescend.
        var (px, py) = PointDe(scene, "svg.canevas", 0.02, 0.02);
        scene.Mouse("mouseMoved", px, py);
        scene.WaitFor("document.querySelector('svg.canevas g.equipement[data-id=nas] .icone').dataset.relief === 'ombre'");

        // Choisi : la marque franche, 4 px plus haut, son nom dans la couleur d'accent ; le cadre ne se montre pas.
        var (cx, cy) = PointDe(scene, "svg.canevas g.equipement[data-id=esxi] .pave", 0.5, 0.5);
        scene.Mouse("mouseMoved", cx, cy);
        scene.Mouse("mousePressed", cx, cy);
        scene.Mouse("mouseReleased", cx, cy);
        scene.WaitFor("document.querySelector('svg.canevas g.equipement[data-id=esxi]').classList.contains('choisi')");
        Settle(scene);
        Assert.AreEqual("releve", Relief(scene, "esxi"));
        Assert.AreEqual("url(\"#releve\")", IconStyle(scene, "esxi", "filter"));
        Assert.AreEqual("matrix(1, 0, 0, 1, -2, -4)", IconStyle(scene, "esxi", "transform"));
        Assert.AreEqual("none", TextOf(scene, "getComputedStyle(document.querySelector('svg.canevas g.equipement[data-id=esxi] .cadre-objet')).display"));
        var accent = TextOf(scene, "getComputedStyle(document.documentElement).getPropertyValue('--principale').trim()");
        Assert.AreEqual(
            TextOf(scene, "(() => { const s = document.createElement('span'); s.style.color = " + System.Text.Json.JsonSerializer.Serialize(accent) + "; document.body.append(s); const c = getComputedStyle(s).color; s.remove(); return c; })()"),
            TextOf(scene, "getComputedStyle(document.querySelector('svg.canevas g.equipement[data-id=esxi] .nom')).fill"));
        Assert.AreEqual("700", TextOf(scene, "getComputedStyle(document.querySelector('svg.canevas g.equipement[data-id=esxi] .nom')).fontWeight"));
        // La marque prend la couleur d'accent du thème, pas une couleur à elle.
        Assert.AreEqual(
            TextOf(scene, "getComputedStyle(document.querySelector('svg.canevas g.equipement[data-id=esxi] .nom')).fill"),
            TextOf(scene, "getComputedStyle(document.querySelector('svg.canevas #releve feFlood')).floodColor"));
        // Un équipement voisin, ni choisi ni survolé, n'a pas bougé.
        Assert.AreEqual("none", IconStyle(scene, "vm1", "transform"));
        scene.Picture($"schemas-relief-{suffix}");

        // Au clavier, un anneau en pointillés dit où l'on est ; à la souris, aucun cadre.
        Assert.AreEqual("none", TextOf(scene, "getComputedStyle(document.querySelector('svg.canevas g.equipement[data-id=esxi] .pave')).stroke"));
        // Une vraie touche d'abord : le moteur ne montre le focus qu'à qui se sert du clavier.
        Key(scene, "Shift", "ShiftLeft", 16);
        scene.Script("document.querySelector('svg.canevas g.equipement[data-id=nas]').focus()");
        Assert.AreEqual("3px, 3px", TextOf(scene, "getComputedStyle(document.querySelector('svg.canevas g.equipement[data-id=nas] .pave')).strokeDasharray"));
        Assert.AreNotEqual("none", TextOf(scene, "getComputedStyle(document.querySelector('svg.canevas g.equipement[data-id=nas] .pave')).stroke"));
        scene.Picture($"schemas-relief-clavier-{suffix}");

        // Fenêtre étroite : la même marque.
        scene.Page.Width = 470;
        TestShell.Flush();
        scene.WaitFor("document.documentElement.clientWidth <= 480");
        Settle(scene);
        Assert.AreEqual("releve", Relief(scene, "esxi"));
        scene.Picture($"schemas-relief-etroit-{suffix}");
    }
}
