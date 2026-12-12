using KyfRev.Application.Model;

namespace KyfRev.Application.Tests;

/// <summary>« Sécuriser ce schéma » (rangée 49C) : la demande, et la lecture d'une réponse où seule une liste fermée est gardée.</summary>
[TestClass]
public sealed class AssistantSchemaHardeningTests
{
    [TestMethod]
    public void The_request_asks_for_three_levels_out_of_a_closed_list()
    {
        var request = AssistantSchemaHardening.Request(NamedValues.None, "Siège", "Équipements :\r\n- [e1] R1 (routeur)\n\n");

        StringAssert.StartsWith(request.Instructions, AssistantContexts.Instructions(NamedValues.None, AssistantContextKind.Schema), StringComparison.Ordinal);
        foreach (var kind in AssistantSchemaHardening.Kinds)
        {
            StringAssert.Contains(request.Instructions, "« " + kind + " »", StringComparison.Ordinal);
            StringAssert.Contains(AssistantSchemaHardening.Schema, "\"" + kind + "\"", StringComparison.Ordinal);
        }
        foreach (var level in AssistantSchemaHardening.Levels)
        {
            StringAssert.Contains(request.Instructions, "« " + level + " »", StringComparison.Ordinal);
        }
        Assert.AreEqual("Titre du schéma : Siège\n\n<schema>\nÉquipements :\n- [e1] R1 (routeur)\n</schema>", request.Content);
        Assert.AreEqual(AssistantSchemaHardening.Schema, request.Schema);
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSchemaHardening.Request(NamedValues.None, null!, "x"));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSchemaHardening.Request(NamedValues.None, "x", null!));
    }

    [TestMethod]
    public void Only_known_levels_and_kinds_are_kept_once_per_level_with_a_bounded_reason()
    {
        var answer =
            """
            {"niveaux":[
              {"niveau":"essentiel","ajouts":[
                {"genre":"pare-feu","raison":" R1 est relié\nà Internet sans filtre. "},
                {"genre":"pare-feu","raison":"Un doublon."},
                {"genre":"honeypot","raison":"Hors de la liste."},
                {"genre":"vlan-invites"},
                "du texte"
              ]},
              {"niveau":"standard","ajouts":[{"genre":"pare-feu","raison":"LONG"},{"genre":"ids","raison":3}]},
              {"niveau":"maximal","ajouts":[{"genre":"ips","raison":"Niveau inconnu."}]},
              {"niveau":"renforce","ajouts":"rien"},
              {"niveau":"renforce"},
              "du texte"
            ]}
            """.Replace("LONG", new string('x', 400), StringComparison.Ordinal);

        var additions = AssistantSchemaHardening.Read(answer)!;

        CollectionAssert.AreEqual(
            new[] { ("essentiel", "pare-feu"), ("essentiel", "vlan-invites"), ("standard", "pare-feu"), ("standard", "ids") },
            additions.Select(addition => (addition.Level, addition.Kind)).ToArray());
        Assert.AreEqual("R1 est relié à Internet sans filtre.", additions[0].Reason);
        Assert.AreEqual(string.Empty, additions[1].Reason);
        Assert.AreEqual(240, additions[2].Reason.Length);
        Assert.AreEqual(string.Empty, additions[3].Reason);

        Assert.IsEmpty(AssistantSchemaHardening.Read("""{"niveaux":[]}""")!);
        Assert.IsNull(AssistantSchemaHardening.Read("du texte"));
        Assert.IsNull(AssistantSchemaHardening.Read("[]"));
        Assert.IsNull(AssistantSchemaHardening.Read("""{"autre":1}"""));
        Assert.IsNull(AssistantSchemaHardening.Read("""{"niveaux":"rien"}"""));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSchemaHardening.Read(null!));
    }
}
