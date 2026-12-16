using KyfRev.Application.Model;

namespace KyfRev.Application.Tests;

/// <summary>« Sécuriser ce schéma » (rangées 49C et 55) : la demande, et la lecture d'une réponse où seules six opérations sont gardées, sans place.</summary>
[TestClass]
public sealed class AssistantSchemaHardeningTests
{
    [TestMethod]
    public void The_request_asks_for_three_levels_of_operations_and_gives_the_catalogue()
    {
        var request = AssistantSchemaHardening.Request(NamedValues.None, "Siège", "Équipements :\r\n- R1 (routeur)\n\n", ["pare-feu (Pare-feu)", " serveur\n(Serveur physique) "]);

        StringAssert.StartsWith(request.Instructions, AssistantContexts.Instructions(NamedValues.None, AssistantContextKind.Schema), StringComparison.Ordinal);
        foreach (var operation in AssistantSchemaHardening.Operations)
        {
            StringAssert.Contains(request.Instructions, "« " + operation + " »", StringComparison.Ordinal);
            StringAssert.Contains(AssistantSchemaHardening.Schema, "\"" + operation + "\"", StringComparison.Ordinal);
        }
        foreach (var level in AssistantSchemaHardening.Levels)
        {
            StringAssert.Contains(request.Instructions, "« " + level + " »", StringComparison.Ordinal);
        }
        // Aucune place n'est demandée, et la forme attendue n'en a pas.
        StringAssert.Contains(request.Instructions, "ne donne jamais de position", StringComparison.Ordinal);
        Assert.IsFalse(AssistantSchemaHardening.Schema.Contains("position", StringComparison.Ordinal));
        Assert.AreEqual("Titre du schéma : Siège\n\n<schema>\nÉquipements :\n- R1 (routeur)\n</schema>\n\n<types>\n- pare-feu (Pare-feu)\n- serveur (Serveur physique)\n</types>", request.Content);
        Assert.AreEqual(AssistantSchemaHardening.Schema, request.Schema);

        // Sans catalogue, rien de plus que le schéma ; un catalogue démesuré est coupé.
        Assert.AreEqual("Titre du schéma : Siège\n\n<schema>\nx\n</schema>", AssistantSchemaHardening.Request(NamedValues.None, "Siège", "x", []).Content);
        var many = AssistantSchemaHardening.Request(NamedValues.None, "Siège", "x", [.. Enumerable.Range(0, 300).Select(rank => new string('t', 200) + rank)]).Content;
        Assert.AreEqual(AssistantSchemaHardening.MaximumTypes, many.Split("\n- ").Length - 1);
        Assert.IsFalse(many.Contains(new string('t', 81), StringComparison.Ordinal));

        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSchemaHardening.Request(NamedValues.None, null!, "x", []));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSchemaHardening.Request(NamedValues.None, "x", null!, []));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSchemaHardening.Request(NamedValues.None, "x", "x", null!));
    }

    [TestMethod]
    public void Only_known_levels_operations_and_fields_are_kept_and_every_text_is_bounded()
    {
        var answer =
            """
            {"niveaux":[
              {"niveau":"essentiel","operations":[
                {"op":"inserer","type":"pare-feu","nom":" FW-1 ","entre":["R1","CŒUR",3,"de trop"],"position":{"x":400,"y":80},"adresse":"203.0.113.7","raison":" R1 est relié\nà Internet sans filtre. "},
                {"op":"teleporter","nom":"X","raison":"Hors de la liste."},
                {"op":"vlan","nom":"Invités"},
                {"nom":"Sans opération"},
                "du texte"
              ]},
              {"niveau":"standard","operations":[
                {"op":"zone","nom":"DMZ","derriere":"FW-1","membres":[{"type":"switch","nom":"SW-DMZ","x":1},"texte",{"nom":"Sans type"},{"type":"a","nom":"b"},{"type":"c","nom":"d"},{"type":"e","nom":"f"}],"raison":"LONG"},
                {"op":"ajouter","type":"serveur","nom":"NOM","role":"Bastion","relie_a":["A","B","C","D","E"],"raison":3},
                {"op":"doubler","quoi":"lien","mode":"LACP","entre":"rien","membres":"rien","usage":"x","raison":""}
              ]},
              {"niveau":"maximal","operations":[{"op":"vlan","nom":"Niveau inconnu","raison":""}]},
              {"niveau":"renforce","operations":"rien"},
              {"niveau":"renforce"},
              "du texte"
            ]}
            """.Replace("LONG", new string('x', 400), StringComparison.Ordinal).Replace("NOM", new string('n', 200), StringComparison.Ordinal);

        var operations = AssistantSchemaHardening.Read(answer)!;

        CollectionAssert.AreEqual(
            new[] { ("essentiel", "inserer"), ("essentiel", "vlan"), ("standard", "zone"), ("standard", "ajouter"), ("standard", "doubler") },
            operations.Select(operation => (operation.Level, (string)operation.Operation["op"]!)).ToArray());
        var relaxed = new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        // Ni la position ni l'adresse ne sont gardées ; « entre » n'a que deux noms.
        Assert.AreEqual("""{"op":"inserer","type":"pare-feu","nom":"FW-1","entre":["R1","CŒUR"],"raison":"R1 est relié à Internet sans filtre."}""", operations[0].Operation.ToJsonString(relaxed));
        Assert.AreEqual("""{"op":"vlan","nom":"Invités","raison":""}""", operations[1].Operation.ToJsonString(relaxed));
        Assert.AreEqual(
            """[{"type":"switch","nom":"SW-DMZ"},{"type":"","nom":"Sans type"},{"type":"a","nom":"b"},{"type":"c","nom":"d"}]""",
            operations[2].Operation["membres"]!.ToJsonString(relaxed));
        Assert.AreEqual(240, ((string)operations[2].Operation["raison"]!).Length);
        Assert.AreEqual((80, 4, string.Empty), (((string)operations[3].Operation["nom"]!).Length, operations[3].Operation["relie_a"]!.AsArray().Count, (string)operations[3].Operation["raison"]!));
        Assert.AreEqual("""{"op":"doubler","quoi":"lien","mode":"LACP","usage":"x","raison":""}""", operations[4].Operation.ToJsonString(relaxed));

        // Un niveau démesuré est coupé : l'éditeur n'en lit que douze et dit ce qui reste.
        var oversized = """{"niveaux":[{"niveau":"standard","operations":[""" + string.Join(',', Enumerable.Repeat("""{"op":"vlan","nom":"V","raison":""}""", 40)) + "]}]}";
        Assert.HasCount(AssistantSchemaHardening.MaximumOperations, AssistantSchemaHardening.Read(oversized)!);

        Assert.IsEmpty(AssistantSchemaHardening.Read("""{"niveaux":[]}""")!);
        Assert.IsNull(AssistantSchemaHardening.Read("du texte"));
        Assert.IsNull(AssistantSchemaHardening.Read("[]"));
        Assert.IsNull(AssistantSchemaHardening.Read("""{"autre":1}"""));
        Assert.IsNull(AssistantSchemaHardening.Read("""{"niveaux":"rien"}"""));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSchemaHardening.Read(null!));
    }
}
