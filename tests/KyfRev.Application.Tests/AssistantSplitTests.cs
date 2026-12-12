using KyfRev.Application.Model;

namespace KyfRev.Application.Tests;

/// <summary>Découper et ranger (rangée 48B) : la demande et la lecture de la réponse, où rien ne passe qui ne puisse se faire.</summary>
[TestClass]
public sealed class AssistantSplitTests
{
    private static readonly SheetSplitPart[] Parts =
    [
        new(0, string.Empty, 12, false), new(1, "Router-on-a-stick", 40, false), new(2, "Switch de niveau 3", 30, true),
        new(3, "Pannes fréquentes", 25, false), new(4, "Commandes", 20, false),
    ];

    private static readonly string[] Folders = ["Network", "Network/3 - Routage", "Network/6 - Dépannage"];

    [TestMethod]
    public void The_request_carries_the_parts_and_the_folder_names_beside_the_sheet()
    {
        var request = AssistantSplit.Request(NamedValues.None, "Routage", "# Routage\n", Parts, "Network", Folders);

        StringAssert.StartsWith(request.Instructions, AssistantContexts.Instructions(NamedValues.None, AssistantContextKind.Split), StringComparison.Ordinal);
        StringAssert.Contains(request.Instructions, "« fiches »", StringComparison.Ordinal);
        Assert.AreEqual(
            "Titre de la fiche : Routage\nDossier actuel : Network\n\nParties de la fiche :\n0. (début de la fiche) (reste)\n1. Router-on-a-stick\n2. Switch de niveau 3 (reste)\n3. Pannes fréquentes\n4. Commandes\n"
            + "\nDossiers existants :\n- Network\n- Network/3 - Routage\n- Network/6 - Dépannage\n\n<fiche>\n# Routage\n\n</fiche>",
            request.Content);
        Assert.AreEqual(AssistantSplit.Schema, request.Schema);
        StringAssert.Contains(AssistantSplit.Request(NamedValues.None, "t", "x", [], string.Empty, []).Content, "Dossier actuel : (racine)", StringComparison.Ordinal);
        Assert.AreEqual("decoupage", AssistantContexts.KeyOf(AssistantContextKind.Split));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSplit.Request(NamedValues.None, null!, "x", Parts, "f", Folders));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSplit.Request(NamedValues.None, "t", null!, Parts, "f", Folders));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSplit.Request(NamedValues.None, "t", "x", null!, "f", Folders));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSplit.Request(NamedValues.None, "t", "x", Parts, null!, Folders));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSplit.Request(NamedValues.None, "t", "x", Parts, "f", null!));
    }

    [TestMethod]
    public void Only_parts_that_can_leave_are_kept_each_once_with_a_title_and_a_safe_folder()
    {
        const string answer =
            """{"fiches":[{"titre":" Dépanner\nle routage ","parties":[4,3,3,2,0,9,"x",1.5],"dossier":"network/6 - dépannage"},{"titre":"","parties":[1,3],"dossier":"Network\\7 - Haute disponibilité/"},{"titre":"Vide","parties":[2],"dossier":"Network"},"texte",{"titre":"Sans parties"}],"dossier":"Network/3 - Routage"}""";

        var plan = AssistantSplit.Read(answer, Parts, "Network", Folders)!;

        Assert.HasCount(2, plan.Groups, "une fiche sans partie qui puisse partir n'est pas proposée");
        Assert.AreEqual(("Dépanner le routage", "Network/6 - Dépannage", "3,4"), (plan.Groups[0].Title, plan.Groups[0].Folder, string.Join(',', plan.Groups[0].Parts)));
        Assert.AreEqual(("Router-on-a-stick", "Network/7 - Haute disponibilité", "1"), (plan.Groups[1].Title, plan.Groups[1].Folder, string.Join(',', plan.Groups[1].Parts)));
        Assert.AreEqual("Network/3 - Routage", plan.Folder);

        var single = AssistantSplit.Read("{\"fiches\":[],\"dossier\":\"NETWORK\"}", Parts, "Network", Folders)!;
        Assert.AreEqual((0, null), (single.Groups.Count, single.Folder), "bien rangée : pas de conseil");
        Assert.AreEqual(string.Empty, AssistantSplit.Read("{\"fiches\":[],\"dossier\":\"(Racine)\"}", Parts, "Network", Folders)!.Folder);
        Assert.IsNull(AssistantSplit.Read("{\"fiches\":[]}", Parts, "Network", Folders)!.Folder);
        var unsafeFolder = AssistantSplit.Read("{\"fiches\":[{\"titre\":\"" + new string('a', 150) + "\",\"parties\":[1],\"dossier\":\"../ailleurs\"}],\"dossier\":3}", Parts, "Network", Folders)!;
        Assert.AreEqual(("Network", 120), (unsafeFolder.Groups[0].Folder, unsafeFolder.Groups[0].Title.Length), "un dossier qui sortirait des fiches laisse la fiche où elle est");

        var many = "{\"fiches\":[" + string.Join(',', Enumerable.Range(1, 12).Select(index => $"{{\"titre\":\"t\",\"parties\":[{index}],\"dossier\":\"\"}}")) + "]}";
        var twelve = Enumerable.Range(0, 13).Select(index => new SheetSplitPart(index, "p" + index, 1, false)).ToArray();
        Assert.HasCount(AssistantSplit.Maximum, AssistantSplit.Read(many, twelve, string.Empty, [])!.Groups);

        Assert.IsNull(AssistantSplit.Read("du texte", Parts, "Network", Folders));
        Assert.IsNull(AssistantSplit.Read("[]", Parts, "Network", Folders));
        Assert.IsNull(AssistantSplit.Read("{\"fiches\":3}", Parts, "Network", Folders));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSplit.Read(null!, Parts, "f", Folders));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSplit.Read("{}", null!, "f", Folders));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSplit.Read("{}", Parts, null!, Folders));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSplit.Read("{}", Parts, "f", null!));
    }

    [TestMethod]
    public void A_folder_name_is_an_existing_one_or_a_safe_new_one()
    {
        Assert.AreEqual("Network/3 - Routage", AssistantSplit.FolderOf(" /network\\3 - routage/ ", Folders));
        Assert.AreEqual("Maths/Analyse", AssistantSplit.FolderOf("Maths // Analyse", Folders));
        Assert.AreEqual(string.Empty, AssistantSplit.FolderOf("(racine)", Folders));
        Assert.IsNull(AssistantSplit.FolderOf("  ", Folders));
        foreach (var name in new[] { "..", "a/../b", "C:/Windows", "a/b?", "a/...", "fin.", "a\u0001b", new string('a', 201) })
        {
            Assert.IsNull(AssistantSplit.FolderOf(name, Folders), name);
        }
        Assert.AreEqual((AssistantSplit.Root, "Network"), (AssistantSplit.NameOf(string.Empty), AssistantSplit.NameOf("Network")));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSplit.NameOf(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSplit.FolderOf(null!, Folders));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantSplit.FolderOf("a", null!));
    }
}
