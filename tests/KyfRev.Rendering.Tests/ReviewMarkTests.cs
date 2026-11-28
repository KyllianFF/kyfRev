namespace KyfRev.Rendering.Tests;

/// <summary>Les lignes qui disent comment réviser un bloc : une liste dans l'ordre (33C), la table des abréviations (33B), les commandes.</summary>
[TestClass]
public sealed class ReviewMarkTests
{
    [TestMethod]
    public void The_lines_are_read_with_or_without_spaces()
    {
        Assert.IsTrue(ReviewMarks.IsInOrderLine(ReviewMarks.InOrderLine));
        Assert.IsTrue(ReviewMarks.IsInOrderLine("  <!--kyfrev liste ordre-->  "));
        Assert.IsFalse(ReviewMarks.IsInOrderLine("<!-- kyfrev liste -->"));
        Assert.IsFalse(ReviewMarks.IsInOrderLine("texte <!-- kyfrev liste ordre -->"));
        Assert.IsTrue(ReviewMarks.IsAbbreviationsLine(ReviewMarks.AbbreviationsLine));
        Assert.IsFalse(ReviewMarks.IsAbbreviationsLine("<!-- kyfrev abreviations --> et plus"));
    }

    [TestMethod]
    public void A_numbered_list_under_its_line_is_to_be_revised_in_order_and_the_line_leaves_the_text()
    {
        var root = SheetRenderer.Render("## Les couches\n<!-- kyfrev liste ordre -->\n1. Physique\n2. Liaison de données\n\nTexte.\n", "f_1");

        var list = root.Children.OfType<RenderElement>().Single(element => element.Tag == "ol");
        Assert.IsTrue(list.IsInOrder);
        Assert.DoesNotContain("kyfrev", root.TextContent(), "la ligne n'est ni affichée ni comptée");
        Assert.AreEqual("h2 ol p", string.Join(' ', root.Children.OfType<RenderElement>().Select(element => element.Tag)));
    }

    [TestMethod]
    public void Elsewhere_the_line_stays_ordinary_text()
    {
        var root = SheetRenderer.Render("<!-- kyfrev liste ordre -->\n\n- un\n- deux\n\n<!-- kyfrev liste ordre -->\n| a | b |\n|---|---|\n| 1 | 2 |\n", "f_1");

        Assert.IsFalse(Descendants(root).Any(element => element.IsInOrder), "ni sur une liste à puces, ni sur un tableau");
        Assert.Contains("kyfrev liste ordre", root.TextContent());
    }

    [TestMethod]
    public void The_table_of_abbreviations_is_marked_with_or_without_its_look()
    {
        var root = SheetRenderer.Render("<!-- kyfrev abreviations -->\n| Abrégé | Complet |\n|---|---|\n| sh | show |\n\n<!-- kyfrev abreviations -->\n<!-- kyfrev tableau theme=foret -->\n| a | b |\n|---|---|\n\n<!-- kyfrev abreviations -->\n<!-- kyfrev abreviations -->\n| a | b |\n|---|---|\n", "f_1");

        var tables = Descendants(root).Where(element => element.Tag == "table").ToList();
        Assert.HasCount(3, tables);
        Assert.IsTrue(tables[0].IsAbbreviations);
        Assert.IsNull(tables[0].Look);
        Assert.IsTrue(tables[1].IsAbbreviations);
        Assert.IsNotNull(tables[1].Look);
        Assert.IsFalse(tables[2].IsAbbreviations, "deux fois la même ligne : ce n'est plus une marque");
        Assert.IsFalse(Descendants(root).Any(element => element.IsInOrder));
    }

    [TestMethod]
    [DataRow("R1# show running-config", "show running-config")]
    [DataRow("R1(config-if)# ip address 10.0.0.1 255.255.255.0  ", "ip address 10.0.0.1 255.255.255.0")]
    [DataRow("Switch>enable", "enable")]
    [DataRow("configure terminal", "configure terminal")]
    [DataRow("  no shutdown", "no shutdown")]
    [DataRow("R1#", null)]
    [DataRow("", null)]
    [DataRow("! un commentaire", null)]
    public void A_command_line_keeps_its_prompt_in_view(string line, string? command)
    {
        var found = ReviewMarks.CommandOf(line);

        Assert.AreEqual(command, found is var (start, length) ? line.Substring(start, length) : null);
    }

    [TestMethod]
    public void Commands_are_the_blocks_marked_commandes_or_ios()
    {
        Assert.IsTrue(ReviewMarks.IsCommands("commandes"));
        Assert.IsTrue(ReviewMarks.IsCommands("IOS"));
        Assert.IsFalse(ReviewMarks.IsCommands("python"));
        Assert.IsFalse(ReviewMarks.IsCommands(null));
    }

    private static IEnumerable<RenderElement> Descendants(RenderElement element)
    {
        foreach (var child in element.Children.OfType<RenderElement>())
        {
            yield return child;
            foreach (var deeper in Descendants(child))
            {
                yield return deeper;
            }
        }
    }
}
