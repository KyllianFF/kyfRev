namespace KyfRev.Rendering.Tests;

/// <summary>Les noms exacts d'une fiche (rangée 34D) : équipements, noms d'hôtes, adresses, VLAN avec leur mot.</summary>
[TestClass]
public sealed class ExactTermsTests
{
    private static readonly (int Start, int End)[] Nothing = [];

    private static readonly string[] BothKeys = ["a", "b"];

    private static readonly string[] Found = ["sw:SW-Étage2", "ip:10.0.99.12", "v30:VLAN 30", "ipm:10.0.99.12/24", "v30:vlan 30"];

    [TestMethod]
    public void Only_exact_and_whole_names_are_found_once_per_part()
    {
        var map = Map("SW-Étage2 (10.0.99.12) porte le VLAN 30 ; sw-étage2, SW-Étage2-bis, 10.0.99.120, 30 seul et 10.0.99.12/24.\n\n## Suite\n\nEncore vlan 30, et `SW-Étage2` en code.");
        ExactTerm[] terms = [new("sw", "SW-Étage2"), new("ip", "10.0.99.12"), new("ipm", "10.0.99.12/24"), new("v30", "30", IsVlan: true)];

        var found = ExactTerms.Find(map, terms, Nothing);

        CollectionAssert.AreEqual(Found, found.Select(occurrence => $"{occurrence.Keys.Single()}:{Text(map, occurrence)}").ToArray());
    }

    [TestMethod]
    public void A_name_for_several_keys_names_them_all_and_what_is_taken_stays_alone()
    {
        var map = Map("Le Cœur et le cœur.");
        var both = ExactTerms.Find(map, [new ExactTerm("a", "Cœur"), new ExactTerm("b", " Cœur ")], Nothing);
        CollectionAssert.AreEqual(BothKeys, both.Single().Keys.ToArray());
        Assert.IsEmpty(ExactTerms.Find(map, [new ExactTerm("a", "Cœur")], [(3, 7)]));
        Assert.IsEmpty(ExactTerms.Find(map, [new ExactTerm("x", "C"), new ExactTerm("v", "trente", IsVlan: true)], Nothing));
        Assert.ThrowsExactly<ArgumentNullException>(() => ExactTerms.Find(map, null!, Nothing));
        Assert.ThrowsExactly<ArgumentNullException>(() => ExactTerms.Find(map, [], null!));
    }

    private static TextMap Map(string body) => TextMap.Of(SheetRenderer.Render(body, "Fiche"));

    private static string Text(TextMap map, ExactOccurrence occurrence) => map.Text[occurrence.Start..occurrence.End];
}
