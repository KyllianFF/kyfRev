using System.Text.Json.Nodes;
using KyfRev.Application.Model;
using KyfRev.Modules.Schemas;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Schemas;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// La revue d'un schéma par l'assistant (rangée 47C), côté application : ce que l'îlot peut demander, la fenêtre d'avant le
/// premier envoi, et des constats rendus comme des données. Sur un faux moteur : rien ne part de ces essais.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class SchemaAssistantTests
{
    private const string Root = @"C:\Coffre";

    private const string Description = "Équipements :\n- [e1] R1 (routeur) 192.168.1.1\n- [e2] SW-Cœur (commutateur)\nLiens :\n- [l1] R1 ↔ SW-Cœur";

    private const string Answer =
        """{"constats":[{"famille":"securite","element":"e1","titre":"Aucun pare-feu entre Internet et R1","detail":"Le routeur est exposé."},{"famille":"lisibilite","element":"ailleurs","titre":"Deux zones se confondent","detail":""}]}""";

    private static readonly string[] Elements = ["e1", "e2", "l1"];

    private sealed class Scene : IDisposable
    {
        public Scene(bool enabled = true, bool silent = true, string? root = Root)
        {
            Store.Stored = new MachinePreferences
            {
                AssistantEnabled = enabled,
                AssistantVaults = NamedValues.None.With(Root, silent ? AssistantAccess.Silent : AssistantAccess.Allowed),
            };
            Machine = new MachineSettings(Store);
            Model = new SchemaAssistantViewModel(Machine, Engine, () => root);
        }

        public MemoryMachinePreferences Store { get; } = new();

        public MachineSettings Machine { get; }

        public FakeAssistantEngine Engine { get; } = new();

        public SchemaAssistantViewModel Model { get; }

        public void Dispose() => Model.Dispose();
    }

    [TestMethod]
    public void The_review_returns_findings_as_data_and_every_dead_end_is_said()
    {
        using var scene = new Scene();
        var model = scene.Model;
        Assert.AreEqual("""{"disponible":true,"moteur":"Claude Code de ce poste"}""", model.State().ToJsonString(new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));

        var review = model.ReviewAsync("Siège", Description, Elements);
        Assert.AreEqual(AssistantSchemaReview.Request(NamedValues.None, "Siège", Description), scene.Engine.Asked.Single());
        Assert.AreEqual("annule", (string)model.ReviewAsync("Siège", Description, Elements).Result["etat"]!, "une demande à la fois");
        scene.Engine.Answers(AssistantAnswer.Of(Answer));
        var done = review.Result;
        Assert.AreEqual("ok", (string)done["etat"]!);
        var findings = (JsonArray)done["constats"]!;
        Assert.AreEqual(("securite", "e1", "Aucun pare-feu entre Internet et R1", "Le routeur est exposé."), ((string)findings[0]!["famille"]!, (string)findings[0]!["element"]!, (string)findings[0]!["titre"]!, (string)findings[0]!["detail"]!));
        Assert.AreEqual(("lisibilite", string.Empty), ((string)findings[1]!["famille"]!, (string)findings[1]!["element"]!), "un élément inconnu perd sa place, le constat reste");

        review = model.ReviewAsync("Siège", Description, Elements);
        scene.Engine.Answers(AssistantAnswer.Failed(AssistantFailure.Offline));
        Assert.AreEqual(("panne", AssistantText.FailureTitle(AssistantFailure.Offline), AssistantText.FailureHelp(AssistantFailure.Offline)), ((string)review.Result["etat"]!, (string)review.Result["titre"]!, (string)review.Result["aide"]!));

        review = model.ReviewAsync("Siège", Description, Elements);
        scene.Engine.Answers(AssistantAnswer.Of("du texte"));
        Assert.AreEqual(("panne", AssistantText.FailureTitle(AssistantFailure.Unreadable)), ((string)review.Result["etat"]!, (string)review.Result["titre"]!));

        review = model.ReviewAsync("Siège", Description, Elements);
        model.Stop();
        Assert.IsTrue(scene.Engine.Token.IsCancellationRequested);
        scene.Engine.Answers(AssistantAnswer.Failed(AssistantFailure.Stopped));
        Assert.AreEqual("annule", (string)review.Result["etat"]!);

        var asked = scene.Engine.Asked.Count;
        var long_ = model.ReviewAsync("Siège", new string('x', AssistantSchemaReview.MaximumLength + 1), Elements).Result;
        Assert.AreEqual(("panne", AssistantText.SchemaTooLong, asked), ((string)long_["etat"]!, (string)long_["titre"]!, scene.Engine.Asked.Count));
        model.Stop();
        model.AnswerConfirm(true);
        Assert.ThrowsExactlyAsync<ArgumentNullException>(() => model.ReviewAsync(null!, Description, Elements)).GetAwaiter().GetResult();
        Assert.ThrowsExactlyAsync<ArgumentNullException>(() => model.ReviewAsync("x", null!, Elements)).GetAwaiter().GetResult();
        Assert.ThrowsExactlyAsync<ArgumentNullException>(() => model.ReviewAsync("x", Description, null!)).GetAwaiter().GetResult();
        Assert.ThrowsExactly<ArgumentNullException>(() => new SchemaAssistantViewModel(null!, scene.Engine, () => Root));
        Assert.ThrowsExactly<ArgumentNullException>(() => new SchemaAssistantViewModel(scene.Machine, null!, () => Root));
        Assert.ThrowsExactly<ArgumentNullException>(() => new SchemaAssistantViewModel(scene.Machine, scene.Engine, null!));

        using var off = new Scene(enabled: false);
        Assert.IsFalse(off.Model.IsAvailable);
        Assert.AreEqual("annule", (string)off.Model.ReviewAsync("Siège", Description, Elements).Result["etat"]!);
        Assert.IsEmpty(off.Engine.Asked);
        using var without = new Scene(root: null);
        Assert.IsFalse(without.Model.IsAvailable, "sans coffre, pas d'assistant");
    }

    [TestMethod]
    public void Arranging_returns_one_topology_out_of_the_ten_and_its_reason()
    {
        using var scene = new Scene();
        var model = scene.Model;

        var asking = model.ArrangeAsync("Siège", Description);
        Assert.AreEqual(AssistantSchemaTopology.Request(NamedValues.None, "Siège", Description), scene.Engine.Asked.Single());
        scene.Engine.Answers(AssistantAnswer.Of("""{"topologie":"etoile-etendue","raison":"SW1 porte tout."}"""));
        Assert.AreEqual(
            """{"etat":"ok","topologie":"etoile-etendue","raison":"SW1 porte tout."}""",
            asking.Result.ToJsonString(new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));

        asking = model.ArrangeAsync("Siège", Description);
        scene.Engine.Answers(AssistantAnswer.Of("""{"topologie":"spirale","raison":"x"}"""));
        Assert.AreEqual(("panne", AssistantText.FailureTitle(AssistantFailure.Unreadable)), ((string)asking.Result["etat"]!, (string)asking.Result["titre"]!));
    }

    [TestMethod]
    public void Hardening_returns_the_operations_of_each_level_as_data()
    {
        using var scene = new Scene();
        var model = scene.Model;

        string[] types = ["pare-feu (Pare-feu)", "serveur (Serveur physique)"];
        var asking = model.HardenAsync("Siège", Description, types);
        Assert.AreEqual(AssistantSchemaHardening.Request(NamedValues.None, "Siège", Description, types), scene.Engine.Asked.Single());
        Assert.AreEqual("annule", (string)model.ReviewAsync("Siège", Description, Elements).Result["etat"]!, "une demande à la fois, revue comprise");
        scene.Engine.Answers(AssistantAnswer.Of("""{"niveaux":[{"niveau":"standard","operations":[{"op":"ajouter","type":"serveur","nom":"Journal","relie_a":["SW1"],"position":{"x":1,"y":2},"raison":"Le cœur porte tout."},{"op":"teleporter","raison":"Hors liste."}]},{"niveau":"essentiel","operations":[{"op":"vlan","nom":"Invités","raison":"R1 est exposé."}]}]}"""));
        var done = asking.Result;
        Assert.AreEqual(
            """{"etat":"ok","niveaux":{"essentiel":[{"op":"vlan","nom":"Invités","raison":"R1 est exposé."}],"standard":[{"op":"ajouter","type":"serveur","nom":"Journal","relie_a":["SW1"],"raison":"Le cœur porte tout."}],"renforce":[]}}""",
            done.ToJsonString(new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));

        asking = model.HardenAsync("Siège", Description, types);
        scene.Engine.Answers(AssistantAnswer.Of("du texte"));
        Assert.AreEqual(("panne", AssistantText.FailureTitle(AssistantFailure.Unreadable)), ((string)asking.Result["etat"]!, (string)asking.Result["titre"]!));

        asking = model.HardenAsync("Siège", Description, types);
        scene.Engine.Answers(AssistantAnswer.Failed(AssistantFailure.Offline));
        Assert.AreEqual("panne", (string)asking.Result["etat"]!);

        var asked = scene.Engine.Asked.Count;
        Assert.AreEqual(("panne", asked), ((string)model.HardenAsync("Siège", new string('x', AssistantSchemaReview.MaximumLength + 1), types).Result["etat"]!, scene.Engine.Asked.Count));
        Assert.ThrowsExactlyAsync<ArgumentNullException>(() => model.HardenAsync(null!, Description, types)).GetAwaiter().GetResult();
        Assert.ThrowsExactlyAsync<ArgumentNullException>(() => model.HardenAsync("x", null!, types)).GetAwaiter().GetResult();
        Assert.ThrowsExactly<ArgumentNullException>(() => model.HardenAsync("x", Description, null!));

        // La première fois dans un coffre, la même fenêtre montre ce qui part.
        using var first = new Scene(silent: false);
        asking = first.Model.HardenAsync("Siège", Description, types);
        Assert.IsTrue(first.Model.IsConfirming);
        StringAssert.Contains(first.Model.ConfirmExact, "« inserer »", StringComparison.Ordinal);
        StringAssert.Contains(first.Model.ConfirmExact, "- serveur (Serveur physique)", StringComparison.Ordinal);
        first.Model.AnswerConfirm(false);
        Assert.AreEqual(("annule", 0), ((string)asking.Result["etat"]!, first.Engine.Asked.Count));
    }

    [TestMethod]
    public void The_first_sending_of_a_schema_shows_what_leaves_and_nothing_leaves_without_send()
    {
        using var scene = new Scene(silent: false);
        var model = scene.Model;

        var review = model.ReviewAsync("Siège", Description, Elements);
        Assert.IsTrue(model.IsConfirming && !review.IsCompleted);
        Assert.AreEqual((AssistantText.ConfirmSchema("Siège"), AssistantText.WordCount(18), false, false, false), (model.ConfirmSchema, model.ConfirmSchemaWords, model.ConfirmHasAbout, model.ShowsExact, model.Silence));
        StringAssert.EndsWith(model.ConfirmExact, "<schema>\n" + Description + "\n</schema>", StringComparison.Ordinal);
        Assert.AreNotEqual(string.Empty, model.ConfirmInstructionsWords + model.ConfirmAboutWords);
        Assert.IsEmpty(scene.Engine.Asked);
        model.AnswerConfirm(false);
        Assert.AreEqual(("annule", false, 0), ((string)review.Result["etat"]!, model.IsConfirming, scene.Engine.Asked.Count));

        review = model.ReviewAsync("Siège", Description, Elements);
        model.Stop();
        Assert.AreEqual("annule", (string)review.Result["etat"]!, "arrêtée avant d'être partie");

        review = model.ReviewAsync("Siège", Description, Elements);
        model.ShowsExact = true;
        model.Silence = true;
        model.AnswerConfirm(true);
        Assert.HasCount(1, scene.Engine.Asked);
        Assert.AreEqual(AssistantAccess.Silent, scene.Store.Stored.AssistantVaults.Of(Root));
        scene.Engine.Answers(AssistantAnswer.Of("{\"constats\":[]}"));
        Assert.AreEqual(("ok", 0), ((string)review.Result["etat"]!, ((JsonArray)review.Result["constats"]!).Count));

        review = model.ReviewAsync("Siège", Description, Elements);
        Assert.IsFalse(model.IsConfirming, "la fenêtre ne revient plus dans ce coffre");
        scene.Engine.Answers(AssistantAnswer.Of("{\"constats\":[]}"));
        Assert.IsTrue(review.IsCompleted);
    }

    [TestMethod]
    public async Task The_island_asks_through_three_calls_and_a_malformed_one_is_refused()
    {
        using var vaults = new TestVaults(AppMode.Development);
        Assert.IsNotNull(vaults.App.Vaults.Create(vaults.PathOf("Coffre")).Vault);
        using var scene = new Scene();
        var bridge = new SchemaBridge(new SchemaUseCases(vaults.App.Host), vaults.Picker, () => null, _ => { }) { Assistant = scene.Model };

        var state = JsonNode.Parse((await bridge.ReceiveAsync("""{"kind":"call","id":1,"method":"assistantSchema"}"""))!)!;
        Assert.IsTrue((bool)state["value"]!["disponible"]!);

        var call = new JsonObject { ["kind"] = "call", ["id"] = 2, ["method"] = "revueSchema", ["args"] = new JsonArray("Siège", Description, new JsonArray("e1", "e2", "l1")) };
        var asking = bridge.ReceiveAsync(call.ToJsonString());
        Assert.HasCount(1, scene.Engine.Asked);
        Assert.IsTrue((bool)JsonNode.Parse((await bridge.ReceiveAsync("""{"kind":"call","id":3,"method":"arreterRevueSchema"}"""))!)!["ok"]!);
        Assert.IsTrue(scene.Engine.Token.IsCancellationRequested);
        scene.Engine.Answers(AssistantAnswer.Of(Answer));
        var answer = JsonNode.Parse((await asking)!)!;
        Assert.AreEqual((true, "ok", 2), ((bool)answer["ok"]!, (string)answer["value"]!["etat"]!, ((JsonArray)answer["value"]!["constats"]!).Count));

        var hardening = bridge.ReceiveAsync("""{"kind":"call","id":7,"method":"securiserSchema","args":["Siège","texte",["pare-feu (Pare-feu)"]]}""");
        Assert.HasCount(2, scene.Engine.Asked);
        StringAssert.EndsWith(scene.Engine.Asked[1].Content, "<types>\n- pare-feu (Pare-feu)\n</types>", StringComparison.Ordinal);
        scene.Engine.Answers(AssistantAnswer.Of("""{"niveaux":[{"niveau":"essentiel","operations":[{"op":"vlan","nom":"Invités","raison":"x"}]}]}"""));
        var hardened = JsonNode.Parse((await hardening)!)!;
        Assert.AreEqual((true, "ok", "vlan"), ((bool)hardened["ok"]!, (string)hardened["value"]!["etat"]!, (string)hardened["value"]!["niveaux"]!["essentiel"]![0]!["op"]!));
        // Sans la liste des types, avec autre chose que des textes, ou avec plus de types que le catalogue n'en a : refusé.
        foreach (var bad in new[] { """["Siège"]""", """["Siège","texte"]""", """["Siège","texte","types"]""", """["Siège","texte",[1]]""", "[\"Siège\",\"texte\",[" + string.Join(',', Enumerable.Repeat("\"t\"", AssistantSchemaHardening.MaximumTypes + 1)) + "]]" })
        {
            Assert.IsFalse((bool)JsonNode.Parse((await bridge.ReceiveAsync("""{"kind":"call","id":8,"method":"securiserSchema","args":""" + bad + "}"))!)!["ok"]!, bad);
        }

        // « Décrire » (59A) : la phrase, les existants et les types ; une phrase trop longue, ou sans types, est refusée.
        var describing = bridge.ReceiveAsync("""{"kind":"call","id":12,"method":"decrireReseau","args":["Siège","deux switchs","- FW-1 (pare-feu)",["switch (Switch)"]]}""");
        StringAssert.Contains(scene.Engine.Asked[^1].Content, "<phrase>\ndeux switchs\n</phrase>\n\n<existants>\n- FW-1 (pare-feu)\n</existants>", StringComparison.Ordinal);
        scene.Engine.Answers(AssistantAnswer.Of("""{"equipements":[{"type":"switch","nom":"SW-1"}],"liens":[],"relations":[],"zones":[],"vlans":[],"non_repris":[]}"""));
        var described = JsonNode.Parse((await describing)!)!;
        Assert.AreEqual((true, "ok", "SW-1"), ((bool)described["ok"]!, (string)described["value"]!["etat"]!, (string)described["value"]!["description"]!["equipements"]![0]!["nom"]!));
        foreach (var bad in new[] { """["Siège","x",""]""", """["Siège","x","","types"]""", """["Siège","x","",[2]]""", "[\"Siège\",\"" + new string('x', AssistantSchemaDescription.MaximumSentence + 1) + "\",\"\",[]]" })
        {
            Assert.IsFalse((bool)JsonNode.Parse((await bridge.ReceiveAsync("""{"kind":"call","id":13,"method":"decrireReseau","args":""" + bad + "}"))!)!["ok"]!, bad);
        }

        var arranging = bridge.ReceiveAsync("""{"kind":"call","id":10,"method":"topologieSchema","args":["Siège","texte"]}""");
        scene.Engine.Answers(AssistantAnswer.Of("""{"topologie":"arbre","raison":"x"}"""));
        var arranged = JsonNode.Parse((await arranging)!)!;
        Assert.AreEqual((true, "ok", "arbre"), ((bool)arranged["ok"]!, (string)arranged["value"]!["etat"]!, (string)arranged["value"]!["topologie"]!));

        foreach (var args in new[] { """["Siège","texte"]""", """["Siège","texte","e1"]""", """["Siège","texte",["e1",3]]""", """["Siège",3,[]]""" })
        {
            var refused = JsonNode.Parse((await bridge.ReceiveAsync($$"""{"kind":"call","id":4,"method":"revueSchema","args":{{args}}}"""))!)!;
            Assert.IsFalse((bool)refused["ok"]!, args);
        }

        // Sans assistant : l'îlot l'apprend, et une demande de revue est refusée.
        var bare = new SchemaBridge(new SchemaUseCases(vaults.App.Host), vaults.Picker, () => null, _ => { });
        Assert.IsFalse((bool)JsonNode.Parse((await bare.ReceiveAsync("""{"kind":"call","id":5,"method":"assistantSchema"}"""))!)!["value"]!["disponible"]!);
        Assert.IsFalse((bool)JsonNode.Parse((await bare.ReceiveAsync(call.ToJsonString()))!)!["ok"]!);
        Assert.IsFalse((bool)JsonNode.Parse((await bare.ReceiveAsync("""{"kind":"call","id":9,"method":"securiserSchema","args":["Siège","texte",[]]}"""))!)!["ok"]!);
        Assert.IsFalse((bool)JsonNode.Parse((await bare.ReceiveAsync("""{"kind":"call","id":11,"method":"topologieSchema","args":["Siège","texte"]}"""))!)!["ok"]!);
        Assert.IsFalse((bool)JsonNode.Parse((await bare.ReceiveAsync("""{"kind":"call","id":14,"method":"decrireReseau","args":["Siège","x","",[]]}"""))!)!["ok"]!);
        Assert.IsTrue((bool)JsonNode.Parse((await bare.ReceiveAsync("""{"kind":"call","id":6,"method":"arreterRevueSchema"}"""))!)!["ok"]!);
        Assert.AreEqual("Le schéma « Siège »", AssistantText.ConfirmSchema("Siège"));
    }
}
