using System.Text.Json.Nodes;
using KyfRev.Application.Model;
using KyfRev.Application.Modules;
using KyfRev.Domain.Reviews;
using KyfRev.Modules.Schemas;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Schemas;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Refaire un schéma de mémoire (rangée 34C), côté application : la ligne <c>reviser: de-memoire</c> du bloc, la demande à
/// l'îlot, et l'issue qui revient à la fiche une fois l'éditeur fermé.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class SchemaMemoryTests
{
    private const string SchemaId = SchemasInSheetsTests.SchemaId;
    private const string Reference = SchemasInSheetsTests.Reference;
    private const string FromMemory = Reference + "\nreviser: de-memoire";

    [TestMethod]
    public void The_line_reviser_de_memoire_asks_the_sheet_to_rebuild_the_schema()
    {
        Assert.IsFalse(NetworkBlock.FromMemoryOf(Reference), "sans la ligne, rien ne change");
        Assert.IsTrue(NetworkBlock.FromMemoryOf(FromMemory));
        Assert.IsTrue(NetworkBlock.FromMemoryOf($"{Reference}\nreviser-cache: vlan\n  REVISER :  De-Memoire  "));
        Assert.IsFalse(NetworkBlock.FromMemoryOf($"{Reference}\nreviser: autre chose"));
        Assert.IsFalse(NetworkBlock.FromMemoryOf("reviser: de-memoire"), "un bloc qui ne cite pas de schéma");
        Assert.IsFalse(NetworkBlock.FromMemoryOf(null));
        Assert.AreEqual(SchemaId, NetworkBlock.ReferenceOf(FromMemory), "la ligne ne l'empêche pas de citer son schéma");
    }

    [TestMethod]
    public void The_line_is_written_at_the_end_of_the_block_and_goes_away()
    {
        Assert.AreEqual(FromMemory, NetworkBlock.WithFromMemory(Reference, true));
        Assert.AreEqual(Reference, NetworkBlock.WithFromMemory(FromMemory, false), "le bloc redevient ce qu'il était");
        Assert.AreEqual(Reference, NetworkBlock.WithFromMemory(Reference, false), "un bloc sans la fonction ne change pas");
        Assert.AreEqual(FromMemory, NetworkBlock.WithFromMemory(FromMemory, true));
        Assert.AreEqual($"{Reference}\nreviser-cache: vlan\nreviser: de-memoire", NetworkBlock.WithFromMemory($"{Reference}\nreviser-cache: vlan", true));
        Assert.AreEqual($"{Reference}\nreviser-cache: vlan", NetworkBlock.WithFromMemory($"{Reference}\nreviser: De-Memoire\nreviser-cache: vlan", false));
        Assert.AreEqual("{\"format\": 1}", NetworkBlock.WithFromMemory("{\"format\": 1}", true));
        Assert.ThrowsExactly<ArgumentNullException>(() => NetworkBlock.WithFromMemory(null!, true));
    }

    [TestMethod]
    public void A_sheet_asks_the_island_for_the_rebuilding_and_says_whether_it_is_in_review()
    {
        Assert.AreEqual("""{"kind":"open","id":"s_x","memoire":true}""", new SchemaOpening("s_x", FromMemory: true).ToJson());
        Assert.AreEqual("""{"kind":"open","id":"s_x","memoire":true,"revision":true}""", new SchemaOpening("s_x", FromMemory: true, InReview: true).ToJson());
        StringAssert.StartsWith(NetworkText.RebuildFromMemory, "Refaire", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task The_island_tells_the_outcome_and_a_wrong_one_is_refused()
    {
        using var vaults = new TestVaults(AppMode.Development);
        Assert.IsNotNull(vaults.App.Vaults.Create(vaults.PathOf("Coffre")).Vault);
        var told = new List<ReviewRecall>();
        var bridge = new SchemaBridge(new SchemaUseCases(vaults.App.Host), vaults.Picker, () => null, _ => { }) { MemoryOutcome = told.Add };
        await bridge.ReceiveAsync("""{"kind":"call","id":1,"method":"issueMemoire","args":["valide"]}""");
        await bridge.ReceiveAsync("""{"kind":"call","id":2,"method":"issueMemoire","args":["oublie"]}""");
        CollectionAssert.AreEqual(new[] { ReviewRecall.Remembered, ReviewRecall.Forgotten }, told);
        var wrong = JsonNode.Parse((await bridge.ReceiveAsync("""{"kind":"call","id":3,"method":"issueMemoire","args":["peut-etre"]}"""))!)!;
        Assert.IsFalse((bool)wrong["ok"]!);
        Assert.HasCount(2, told);

        // Sans rien pour la recevoir : l'appel est accepté, l'issue ne va nulle part.
        var bare = new SchemaBridge(new SchemaUseCases(vaults.App.Host), vaults.Picker, () => null, _ => { });
        var accepted = JsonNode.Parse((await bare.ReceiveAsync("""{"kind":"call","id":4,"method":"issueMemoire","args":["oublie"]}"""))!)!;
        Assert.IsTrue((bool)accepted["ok"]!);
    }

    [STATestMethod]
    public void The_outcome_comes_back_to_the_sheet_once_the_editor_is_closed()
    {
        using var ui = new UiThread();
        using var vaults = new TestVaults(AppMode.Development);
        vaults.App.Vaults.Create(vaults.PathOf("Coffre"));
        var useCases = new SchemaUseCases(vaults.App.Host);
        using var page = new SchemasPageViewModel(useCases, vaults.Picker, new FakeOpener(), FakeEnvironment.WebData);
        var test = new TestShell();
        var shell = test.Shell;
        shell.SetModuleEntries([CorePages.FromModule(new NavigationEntry(SchemasModule.ModuleId, "Schémas réseau", 45)) with { Page = page }]);
        var from = shell.Current;
        var schemas = new NetworkSchemas(() => useCases, () => shell);
        var outcomes = new List<(ReviewRecall Recall, bool Back)>();

        schemas.RebuildFromMemory(SchemaId, recall => outcomes.Add((recall, ReferenceEquals(shell.Current, from))));
        Assert.AreEqual(new SchemaOpening(SchemaId, FromMemory: true, InReview: true), page.ToOpen);
        var bridge = page.Bridge();
        Call(bridge, """{"kind":"call","id":1,"method":"issueMemoire","args":["oublie"]}""");
        Assert.IsEmpty(outcomes, "rien ne s'écrit avant le retour à la fiche");
        Call(bridge, """{"kind":"call","id":2,"method":"editeurFerme"}""");
        Assert.AreEqual((ReviewRecall.Forgotten, true), outcomes.Single(), "revenu à la fiche, l'issue s'écrit");

        // Fermé sans issue : rien ne s'écrit ; hors révision, pas même la demande.
        schemas.RebuildFromMemory(SchemaId, recall => outcomes.Add((recall, true)));
        Call(page.Bridge(), """{"kind":"call","id":3,"method":"editeurFerme"}""");
        Assert.HasCount(1, outcomes);
        schemas.RebuildFromMemory(SchemaId);
        Assert.AreEqual(new SchemaOpening(SchemaId, FromMemory: true), page.ToOpen);
        Call(page.Bridge(), """{"kind":"call","id":4,"method":"issueMemoire","args":["valide"]}""");
        Call(page.Bridge(), """{"kind":"call","id":5,"method":"editeurFerme"}""");
        Assert.HasCount(1, outcomes);
        // Une autre ouverture oublie l'issue d'avant.
        schemas.RebuildFromMemory(SchemaId, recall => outcomes.Add((recall, true)));
        Call(page.Bridge(), """{"kind":"call","id":6,"method":"issueMemoire","args":["valide"]}""");
        schemas.Open(SchemaId);
        Call(page.Bridge(), """{"kind":"call","id":7,"method":"editeurFerme"}""");
        Assert.HasCount(1, outcomes);
    }

    private static void Call(SchemaBridge bridge, string message)
    {
        var answer = bridge.ReceiveAsync(message);
        UiThread.Until(() => answer.IsCompleted);
    }
}
