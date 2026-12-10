using KyfRev.Application.Model;

namespace KyfRev.Application.Tests;

/// <summary>La fiche entière récrite (rangée 48A) : la demande, la lecture, la comparaison bloc par bloc et l'écriture des blocs pris.</summary>
[TestClass]
public sealed class AssistantRewriteTests
{
    private const string Sheet =
        "# Routage\n\nLe routage c'est quand on route.\n\n```kyfrev-schema\na\n\nb\n```\n\n| a | b |\n|---|---|\n\nLimite : ça marche.\n\n## Lexique\n\n- **SVI** : interface\n\n## Suite\n\nFin.\n";

    private const string Rewritten =
        "# Routage\n\nLe routage achemine.\n\n```kyfrev-schema\nX\n```\n\n| a | b |\n|---|---|\n\nLimite : un seul lien.\n\n## Lexique\n\n- **SVI** : autre\n\n## Suite\n\nFin.\n\nAjout final.";

    [TestMethod]
    public void The_request_carries_the_rewrite_instructions_and_the_sheet_as_data()
    {
        var request = AssistantRewrite.Request(NamedValues.None, "Routage", Sheet);

        StringAssert.StartsWith(request.Instructions, AssistantContexts.Instructions(NamedValues.None, AssistantContextKind.Rewrite), StringComparison.Ordinal);
        StringAssert.Contains(request.Instructions, "« fiche »", StringComparison.Ordinal);
        Assert.AreEqual("Titre de la fiche : Routage\n\n<fiche>\n" + Sheet + "\n</fiche>", request.Content);
        Assert.AreEqual(AssistantRewrite.Schema, request.Schema);
        Assert.AreEqual("reecriture", AssistantContexts.KeyOf(AssistantContextKind.Rewrite));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantRewrite.Request(NamedValues.None, null!, Sheet));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantRewrite.Request(NamedValues.None, "t", null!));
    }

    [TestMethod]
    public void Only_a_sheet_in_the_expected_shape_is_read_and_bold_stays_the_only_mask()
    {
        Assert.AreEqual("A\nB", AssistantRewrite.Read("{\"fiche\":\"\\nA\\r\\nB\\n\"}", "A"));
        Assert.AreEqual("Le **VLAN** isole.", AssistantRewrite.Read("{\"fiche\":\"Le ==VLAN== isole.\"}", "Le VLAN isole."), "seul le gras masque");
        Assert.AreEqual("a ==b== c", AssistantRewrite.Read("{\"fiche\":\"a ==b== c\"}", "a ==b== c"), "une fiche qui écrit déjà « == » garde les siens");
        Assert.IsNull(AssistantRewrite.Read("du texte", Sheet));
        Assert.IsNull(AssistantRewrite.Read("[]", Sheet));
        Assert.IsNull(AssistantRewrite.Read("{\"autre\":1}", Sheet));
        Assert.IsNull(AssistantRewrite.Read("{\"fiche\":3}", Sheet));
        Assert.IsNull(AssistantRewrite.Read("{\"fiche\":\" \\n\"}", Sheet));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantRewrite.Read(null!, Sheet));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantRewrite.Read("{}", null!));
    }

    [TestMethod]
    public void Blocks_compare_in_order_and_what_is_never_rewritten_stays_even_if_touched()
    {
        var parts = AssistantRewrite.Compare(Sheet, Rewritten);

        AssistantRewriteKind[] kinds =
        [
            AssistantRewriteKind.Same, AssistantRewriteKind.Changed, AssistantRewriteKind.Kept, AssistantRewriteKind.Changed,
            AssistantRewriteKind.Kept, AssistantRewriteKind.Same, AssistantRewriteKind.Changed,
        ];
        CollectionAssert.AreEqual(kinds, parts.Select(part => part.Kind).ToArray());
        int[] blocks = [1, 1, 2, 1, 2, 2, 0];
        CollectionAssert.AreEqual(blocks, parts.Select(part => part.Blocks).ToArray());
        Assert.AreEqual(("Le routage c'est quand on route.", "Le routage achemine."), (parts[1].Before, parts[1].After));
        Assert.AreEqual("```kyfrev-schema\na\n\nb\n```\n\n| a | b |\n|---|---|", parts[2].Before, "un bloc entre ``` reste entier, ligne vide comprise");
        Assert.AreEqual(parts[2].Before, parts[2].After, "le schéma retouché par l'assistant reste celui de la fiche");
        Assert.AreEqual("## Lexique\n\n- **SVI** : interface", parts[4].After, "le lexique ne se récrit pas");
        Assert.AreEqual("## Suite\n\nFin.", parts[5].Before, "un titre de même niveau referme le lexique");
        Assert.AreEqual((Sheet.Length, 0, string.Empty, "Ajout final."), (parts[6].Start, parts[6].Length, parts[6].Before, parts[6].After));
        foreach (var part in parts)
        {
            Assert.AreEqual(part.Before, Sheet.Substring(part.Start, part.Length));
        }

        Assert.IsFalse(AssistantRewrite.Compare(Sheet, Sheet.Replace("\n", "\r\n", StringComparison.Ordinal)).Any(part => part.Kind == AssistantRewriteKind.Changed), "les fins de ligne ne comptent pas");
        Assert.IsFalse(AssistantRewrite.Compare("A\n\n<!-- kyfrev tableau -->\n\n![i](a.png)\n\n~~~\nx\n~~~\n", "A\n\nB").Any(part => part.Kind == AssistantRewriteKind.Changed && part.Length > 0), "commentaire, image et bloc ~~~ ne bougent pas");
        Assert.IsEmpty(AssistantRewrite.Compare(string.Empty, string.Empty));
        string[] apart = ["A", "B"];
        CollectionAssert.AreEqual(apart, AssistantRewrite.Compare("A\n\nB\n\nC\n", "X\n\nY\n\nC").Where(part => part.Kind == AssistantRewriteKind.Changed).Select(part => part.Before).ToArray(), "deux blocs récrits côte à côte se choisissent à part");
        var merged = AssistantRewrite.Compare("A\n\nB\n\nC\n", "X\n\nC").Single(part => part.Kind == AssistantRewriteKind.Changed);
        Assert.AreEqual(("A\n\nB", "X", 2), (merged.Before, merged.After, merged.Blocks));
        var beside = AssistantRewrite.Compare("A\n\n| t |\n\nC\n", "X\n\nY\n\nC");
        Assert.AreEqual((AssistantRewriteKind.Changed, AssistantRewriteKind.Kept), (beside[0].Kind, beside[1].Kind));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantRewrite.Compare(null!, Sheet));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantRewrite.Compare(Sheet, null!));
    }

    [TestMethod]
    public void Only_the_taken_blocks_are_written()
    {
        var parts = AssistantRewrite.Compare(Sheet, Rewritten);

        Assert.AreEqual(Sheet, AssistantRewrite.Apply(Sheet, []));
        Assert.AreEqual(Sheet, AssistantRewrite.Apply(Sheet, parts.Where(part => part.Kind != AssistantRewriteKind.Changed)), "ce qui n'est pas récrit ne s'écrit pas");
        Assert.AreEqual(Sheet.Replace("Limite : ça marche.", "Limite : un seul lien.", StringComparison.Ordinal), AssistantRewrite.Apply(Sheet, [parts[3]]));
        var all = Sheet.Replace("Le routage c'est quand on route.", "Le routage achemine.", StringComparison.Ordinal).Replace("Limite : ça marche.", "Limite : un seul lien.", StringComparison.Ordinal)
            .Replace("Fin.\n", "Fin.\n\nAjout final.\n", StringComparison.Ordinal);
        Assert.AreEqual(all, AssistantRewrite.Apply(Sheet, parts));

        var added = AssistantRewrite.Compare("A\n\nB\n", "A\n\nN\n\nB").Single(part => part.Kind == AssistantRewriteKind.Changed);
        Assert.AreEqual((3, 0), (added.Start, added.Length));
        Assert.AreEqual("A\n\nN\n\nB\n", AssistantRewrite.Apply("A\n\nB\n", [added]));
        var removed = AssistantRewrite.Compare("A\n\nB\n\nC\n", "A\n\nC").Single(part => part.Kind == AssistantRewriteKind.Changed);
        Assert.AreEqual(("B", string.Empty), (removed.Before, removed.After));
        Assert.AreEqual("A\n\nC\n", AssistantRewrite.Apply("A\n\nB\n\nC\n", [removed]));
        Assert.AreEqual("N\n", AssistantRewrite.Apply(string.Empty, AssistantRewrite.Compare(string.Empty, "N")));

        var dropped = AssistantRewrite.Compare("A\n\n| t |\n", "A");
        Assert.AreEqual(AssistantRewriteKind.Kept, dropped[^1].Kind, "un tableau que la version récrite retire reste");
        Assert.AreEqual("A\n\n| t |\n", AssistantRewrite.Apply("A\n\n| t |\n", dropped));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantRewrite.Apply(null!, parts));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantRewrite.Apply(Sheet, null!));
    }

    [TestMethod]
    public void A_block_knows_the_passages_that_hold_to_it()
    {
        var parts = AssistantRewrite.Compare(Sheet, Rewritten);

        Assert.AreEqual(1, AssistantRewrite.Attached(parts[1], ["c'est quand", string.Empty, "Le routage", "ailleurs"]), "« Le routage » est encore dans le texte proposé");
        Assert.AreEqual(0, AssistantRewrite.Attached(parts[3], []));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantRewrite.Attached(null!, []));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantRewrite.Attached(parts[1], null!));
    }
}
