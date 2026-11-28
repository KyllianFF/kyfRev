namespace KyfRev.Rendering.Tests;

/// <summary>La mise en page écrite en tête d'une fiche (rangée 36E) : ni affichée, ni comptée dans les positions.</summary>
[TestClass]
public sealed class SheetPageLineTests
{
    [TestMethod]
    public void The_first_line_leaves_the_text_and_the_positions_do_not_move()
    {
        var with = TextMap.Of(SheetRenderer.Render("<!-- kyfrev page A5 paysage marges=1,27 -->\n\n# Titre\n\nTexte.\n", "f_1"));
        var without = TextMap.Of(SheetRenderer.Render("# Titre\n\nTexte.\n", "f_1"));

        Assert.AreEqual(without.Text, with.Text);
        Assert.DoesNotContain("kyfrev", with.Text);
    }

    [TestMethod]
    public void A_heading_right_after_it_still_lets_it_go()
    {
        var map = TextMap.Of(SheetRenderer.Render("<!-- kyfrev page A4 -->\n# Titre\n", "f_1"));
        Assert.DoesNotContain("kyfrev", map.Text);
    }

    [TestMethod]
    public void Elsewhere_the_same_line_stays_text()
    {
        var map = TextMap.Of(SheetRenderer.Render("Avant.\n\n<!-- kyfrev page A4 -->\n", "f_1"));
        Assert.Contains("kyfrev page A4", map.Text);
    }
}
