using KyfRev.Application.Model;

namespace KyfRev.Application.Tests;

/// <summary>« Décrire un réseau en une phrase » (rangée 59) : la demande, et la lecture d'une réponse où seuls les champs connus sont gardés, sans place.</summary>
[TestClass]
public sealed class AssistantSchemaDescriptionTests
{
    [TestMethod]
    public void The_request_gives_the_sentence_what_is_already_there_and_the_catalogue()
    {
        var request = AssistantSchemaDescription.Request(NamedValues.None, "Siège", " Deux switchs\r\nreliés au cœur ", "- FW-1 (pare-feu)\r\n\n  - CŒUR (switch-coeur) \n", ["switch (Switch)"]);

        StringAssert.StartsWith(request.Instructions, AssistantContexts.Instructions(NamedValues.None, AssistantContextKind.Schema), StringComparison.Ordinal);
        foreach (var field in new[] { "equipements", "liens", "relations", "zones", "vlans", "non_repris" })
        {
            StringAssert.Contains(request.Instructions, "« " + field + " »", StringComparison.Ordinal);
            StringAssert.Contains(AssistantSchemaDescription.Schema, "\"" + field + "\"", StringComparison.Ordinal);
        }
        foreach (var kind in AssistantSchemaDescription.RelationKinds)
        {
            StringAssert.Contains(AssistantSchemaDescription.Schema, "\"" + kind + "\"", StringComparison.Ordinal);
        }
        StringAssert.Contains(request.Instructions, "ne donne jamais de position", StringComparison.Ordinal);
        Assert.IsFalse(AssistantSchemaDescription.Schema.Contains("position", StringComparison.Ordinal));
        Assert.AreEqual(
            "Titre du schéma : Siège\n\n<phrase>\nDeux switchs reliés au cœur\n</phrase>\n\n<existants>\n- FW-1 (pare-feu)\n- CŒUR (switch-coeur)\n</existants>\n\n<types>\n- switch (Switch)\n</types>",
            request.Content);
        Assert.AreEqual(AssistantSchemaDescription.Schema, request.Schema);

        // Une page vide le dit ; une phrase démesurée, trop d'existants et trop de types sont coupés.
        Assert.AreEqual("Titre du schéma : Siège\n\n<phrase>\nx\n</phrase>\n\nLa page est vide.", AssistantSchemaDescription.Request(NamedValues.None, "Siège", "x", " \n", []).Content);
        var many = AssistantSchemaDescription.Request(
            NamedValues.None,
            "Siège",
            new string('p', 5000),
            string.Join('\n', Enumerable.Range(0, 300).Select(rank => "- " + new string('e', 100) + rank)),
            [.. Enumerable.Range(0, 300).Select(rank => "t" + rank)]).Content;
        Assert.IsTrue(many.Contains(new string('p', AssistantSchemaDescription.MaximumSentence), StringComparison.Ordinal));
        Assert.IsFalse(many.Contains(new string('p', AssistantSchemaDescription.MaximumSentence + 1), StringComparison.Ordinal));
        Assert.AreEqual(AssistantSchemaDescription.MaximumExisting, many.Split("\n- eeee").Length - 1);
        Assert.AreEqual(AssistantSchemaHardening.MaximumTypes, many.Split("\n- t").Length - 1);

        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSchemaDescription.Request(NamedValues.None, null!, "x", "", []));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSchemaDescription.Request(NamedValues.None, "x", null!, "", []));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSchemaDescription.Request(NamedValues.None, "x", "x", null!, []));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSchemaDescription.Request(NamedValues.None, "x", "x", "", null!));
    }

    [TestMethod]
    public void Only_known_fields_are_kept_every_list_and_text_is_bounded_and_unknown_relations_are_dropped()
    {
        var answer =
            """
            {"equipements":[
               {"type":"pare-feu","nom":" FW-1 ","role":"Sortie\nInternet","position":{"x":4},"adresse":"10.0.0.1"},
               {"type":"switch","nom":"NOM"},
               "du texte",
               {"nom":3}
             ],
             "liens":[{"de":"FW-1","vers":"SW","debit":10},{"de":"A"}],
             "relations":[{"genre":"haute-disponibilite","de":"FW-1","vers":"FW-2"},{"genre":"amitie","de":"A","vers":"B"}],
             "zones":[{"nom":"DMZ","membres":["WEB-1",2,"WEB-2"]},{"nom":"Sans membres","membres":"rien"}],
             "vlans":[{"numero":20,"nom":"Serveurs"},{"numero":"30","nom":"Texte"},{"numero":2.5,"nom":"Décimal"}],
             "non_repris":[{"texte":"LONG","raison":"Un nombre manque."}],
             "en_plus":true}
            """.Replace("NOM", new string('n', 200), StringComparison.Ordinal).Replace("LONG", new string('l', 400), StringComparison.Ordinal);

        var read = AssistantSchemaDescription.Read(answer)!;
        var relaxed = new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        Assert.AreEqual("""{"type":"pare-feu","nom":"FW-1","role":"Sortie Internet"}""", read["equipements"]![0]!.ToJsonString(relaxed));
        Assert.AreEqual((3, 80), (read["equipements"]!.AsArray().Count, ((string)read["equipements"]![1]!["nom"]!).Length));
        Assert.AreEqual("""[{"de":"FW-1","vers":"SW"},{"de":"A","vers":""}]""", read["liens"]!.ToJsonString(relaxed));
        Assert.AreEqual("""[{"genre":"haute-disponibilite","de":"FW-1","vers":"FW-2"}]""", read["relations"]!.ToJsonString(relaxed));
        Assert.AreEqual("""[{"nom":"DMZ","membres":["WEB-1","WEB-2"]},{"nom":"Sans membres","membres":[]}]""", read["zones"]!.ToJsonString(relaxed));
        Assert.AreEqual("""[{"nom":"Serveurs","numero":20},{"nom":"Texte"},{"nom":"Décimal"}]""", read["vlans"]!.ToJsonString(relaxed));
        Assert.AreEqual((160, "Un nombre manque."), (((string)read["non_repris"]![0]!["texte"]!).Length, (string)read["non_repris"]![0]!["raison"]!));
        Assert.IsFalse(read.ToJsonString().Contains("en_plus", StringComparison.Ordinal) || read.ToJsonString().Contains("10.0.0.1", StringComparison.Ordinal));

        // Des listes au-delà de leur borne sont coupées ; une liste absente est vide.
        var big = "{\"equipements\":[" + string.Join(',', Enumerable.Repeat("""{"type":"pc","nom":"x"}""", 60)) + "]}";
        var cut = AssistantSchemaDescription.Read(big)!;
        Assert.AreEqual((AssistantSchemaDescription.MaximumDevices, 0, 0), (cut["equipements"]!.AsArray().Count, cut["liens"]!.AsArray().Count, cut["non_repris"]!.AsArray().Count));

        // Pas la forme attendue : rien.
        Assert.IsNull(AssistantSchemaDescription.Read("du texte"));
        Assert.IsNull(AssistantSchemaDescription.Read("[]"));
        Assert.IsNull(AssistantSchemaDescription.Read("""{"liens":[]}"""));
        Assert.IsNull(AssistantSchemaDescription.Read("""{"equipements":"rien"}"""));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSchemaDescription.Read(null!));
    }
}
