using KyfRev.Application.Model;

namespace KyfRev.Application.Tests;

/// <summary>« Réorganiser » avec l'assistant (rangée 51) : la demande, et la lecture d'une réponse où seule une liste fermée est gardée.</summary>
[TestClass]
public sealed class AssistantSchemaTopologyTests
{
    [TestMethod]
    public void The_request_asks_for_one_topology_out_of_the_ten()
    {
        var request = AssistantSchemaTopology.Request(NamedValues.None, "Siège", "Équipements :\r\n- [e1] R1 (routeur)\n\n");

        StringAssert.StartsWith(request.Instructions, AssistantContexts.Instructions(NamedValues.None, AssistantContextKind.Schema), StringComparison.Ordinal);
        Assert.HasCount(10, AssistantSchemaTopology.Names);
        foreach (var name in AssistantSchemaTopology.Names)
        {
            StringAssert.Contains(request.Instructions, "« " + name + " »", StringComparison.Ordinal);
            StringAssert.Contains(AssistantSchemaTopology.Schema, "\"" + name + "\"", StringComparison.Ordinal);
        }
        StringAssert.Contains(request.Instructions, "l'application place elle-même les équipements", StringComparison.Ordinal);
        Assert.AreEqual("Titre du schéma : Siège\n\n<schema>\nÉquipements :\n- [e1] R1 (routeur)\n</schema>", request.Content);
        Assert.AreEqual(AssistantSchemaTopology.Schema, request.Schema);
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSchemaTopology.Request(NamedValues.None, null!, "x"));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSchemaTopology.Request(NamedValues.None, "x", null!));
    }

    [TestMethod]
    public void Only_a_known_topology_is_kept_with_a_bounded_reason()
    {
        Assert.AreEqual(
            new AssistantSchemaLayout("hybride", "Deux cœurs doublés, chaque switch relié aux deux."),
            AssistantSchemaTopology.Read("""{"topologie":"hybride","raison":" Deux cœurs doublés,\nchaque switch relié aux deux. "}"""));
        Assert.AreEqual(new AssistantSchemaLayout("anneau", string.Empty), AssistantSchemaTopology.Read("""{"topologie":"anneau"}"""));
        Assert.AreEqual(320, AssistantSchemaTopology.Read("""{"topologie":"bus","raison":"__"}""".Replace("__", new string('x', 400), StringComparison.Ordinal))!.Reason.Length);

        Assert.IsNull(AssistantSchemaTopology.Read("""{"topologie":"spirale","raison":"Hors de la liste."}"""));
        Assert.IsNull(AssistantSchemaTopology.Read("""{"topologie":3}"""));
        Assert.IsNull(AssistantSchemaTopology.Read("""["hybride"]"""));
        Assert.IsNull(AssistantSchemaTopology.Read("du texte"));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSchemaTopology.Read(null!));
    }
}
