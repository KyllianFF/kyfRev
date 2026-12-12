using KyfRev.Application.Model;

namespace KyfRev.Application.Tests;

/// <summary>La revue d'un schéma réseau (rangée 47C) : la demande, et la lecture d'une réponse tenue pour une donnée.</summary>
[TestClass]
public sealed class AssistantSchemaReviewTests
{
    private static readonly string[] Elements = ["e1", "e2", "l1"];

    [TestMethod]
    public void The_request_carries_the_description_of_the_schema_and_nothing_else()
    {
        var request = AssistantSchemaReview.Request(NamedValues.None, "Siège", "Équipements :\r\n- [e1] R1 (routeur) 192.168.1.1\n\n");

        StringAssert.StartsWith(request.Instructions, AssistantContexts.Instructions(NamedValues.None, AssistantContextKind.Schema), StringComparison.Ordinal);
        StringAssert.Contains(request.Instructions, "« element »", StringComparison.Ordinal);
        Assert.AreEqual("Titre du schéma : Siège\n\n<schema>\nÉquipements :\n- [e1] R1 (routeur) 192.168.1.1\n</schema>", request.Content);
        Assert.AreEqual(AssistantSchemaReview.Schema, request.Schema);
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSchemaReview.Request(NamedValues.None, null!, "x"));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSchemaReview.Request(NamedValues.None, "x", null!));
    }

    [TestMethod]
    public void The_findings_are_read_bounded_and_placed_only_on_known_elements()
    {
        var answer =
            """
            {"constats":[
              {"famille":"securite","element":"[e1]","titre":" Aucun pare-feu\nentre Internet et R1 ","detail":"Le routeur est exposé."},
              {"famille":"lisibilite","element":"inconnu","titre":"Deux zones se confondent","detail":""},
              {"famille":"securite","element":"e1","titre":"Aucun pare-feu entre Internet et R1","detail":"Un doublon."},
              {"famille":"autre","element":"e2","titre":"Écarté","detail":"x"},
              {"famille":"securite","element":"e2","titre":" ","detail":"sans titre"},
              "du texte",
              {"famille":"lisibilite","element":"l1","titre":"Lien sans nom","detail":"Nommez-le."}
            ]}
            """;

        var findings = AssistantSchemaReview.Read(answer, Elements)!;

        Assert.HasCount(3, findings);
        Assert.AreEqual(new AssistantSchemaFinding(AssistantSchemaFamily.Security, "e1", "Aucun pare-feu entre Internet et R1", "Le routeur est exposé."), findings[0]);
        Assert.AreEqual(new AssistantSchemaFinding(AssistantSchemaFamily.Readability, string.Empty, "Deux zones se confondent", string.Empty), findings[1]);
        Assert.AreEqual("l1", findings[2].Element);

        var many = "{\"constats\":[" + string.Join(',', Enumerable.Range(0, 12).Select(rank => $$"""{"famille":"securite","element":"","titre":"Constat {{rank}} {{new string('x', 200)}}","detail":"{{new string('d', 600)}}"}""")) + "]}";
        var bounded = AssistantSchemaReview.Read(many, [])!;
        Assert.AreEqual((AssistantSchemaReview.Maximum, 160, 500), (bounded.Count, bounded[0].Title.Length, bounded[0].Detail.Length));

        Assert.IsEmpty(AssistantSchemaReview.Read("{\"constats\":[]}", Elements)!);
        Assert.IsNull(AssistantSchemaReview.Read("{\"constats\":3}", Elements));
        Assert.IsNull(AssistantSchemaReview.Read("{\"autre\":[]}", Elements));
        Assert.IsNull(AssistantSchemaReview.Read("[]", Elements));
        Assert.IsNull(AssistantSchemaReview.Read("du texte", Elements));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSchemaReview.Read(null!, Elements));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSchemaReview.Read("{}", null!));
    }
}
