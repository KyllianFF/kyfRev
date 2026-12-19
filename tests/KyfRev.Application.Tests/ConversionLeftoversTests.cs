using KyfRev.Application.Model;

namespace KyfRev.Application.Tests;

/// <summary>
/// Les dossiers temporaires de conversion notés sur ce poste (rangée 61) : du plus ancien au plus récent, un dossier une seule
/// fois sans tenir compte de la casse, cent au plus, comparés par leur contenu.
/// </summary>
[TestClass]
public sealed class ConversionLeftoversTests
{
    private static readonly DateTimeOffset Morning = new(2026, 12, 19, 10, 42, 7, TimeSpan.FromHours(1));

    [TestMethod]
    public void A_noted_folder_is_named_without_its_path()
    {
        var leftover = Noted(@"C:\Coffres\.Coffre (en clair).conversion-abcdefgh.ijk", Morning);

        Assert.AreEqual(".Coffre (en clair).conversion-abcdefgh.ijk", leftover.Name);
        Assert.AreEqual(".Coffre.conversion-abcdefgh.ijk", (leftover with { Folder = @"C:\Coffres\.Coffre.conversion-abcdefgh.ijk\" }).Name, "un séparateur final ne change pas le nom");
    }

    [TestMethod]
    public void Folders_are_kept_from_the_oldest_to_the_newest_once_each_whatever_their_case()
    {
        var later = Noted(@"C:\b\.x.conversion-bbbbbbbb.bbb", Morning.AddMinutes(5));
        var first = Noted(@"C:\a\.x.conversion-aaaaaaaa.aaa", Morning);
        var sameTime = Noted(@"C:\A\.x.conversion-0aaaaaaa.aaa", Morning);
        var again = Noted(@"C:\B\.X.CONVERSION-BBBBBBBB.BBB", Morning.AddMinutes(9));

        var leftovers = ConversionLeftovers.Of([later, first, sameTime, again]);

        CollectionAssert.AreEqual(new[] { sameTime, first, later }, leftovers.Items.ToList(), "par heure, puis par chemin ; un doublon est passé");
        Assert.IsTrue(leftovers.Contains(@"c:\B\.x.conversion-bbbbbbbb.bbb"));
        Assert.IsFalse(leftovers.Contains(@"C:\c\.x.conversion-cccccccc.ccc"));
        Assert.AreSame(ConversionLeftovers.None, ConversionLeftovers.Of([]));
        Assert.ThrowsExactly<ArgumentNullException>(() => ConversionLeftovers.Of(null!));
    }

    [TestMethod]
    public void A_new_note_takes_its_place_and_replaces_one_for_the_same_folder()
    {
        var first = Noted(@"C:\a\.x.conversion-aaaaaaaa.aaa", Morning);
        var second = Noted(@"C:\b\.x.conversion-bbbbbbbb.bbb", Morning.AddMinutes(1));
        var leftovers = ConversionLeftovers.None.With(second).With(first);

        CollectionAssert.AreEqual(new[] { first, second }, leftovers.Items.ToList());

        var renoted = first with { Folder = @"C:\A\.X.conversion-aaaaaaaa.aaa", Kind = ConversionKind.Renewal, NotedAt = Morning.AddMinutes(2) };
        CollectionAssert.AreEqual(new[] { second, renoted }, leftovers.With(renoted).Items.ToList(), "noté de nouveau, il passe à sa nouvelle place");
        Assert.ThrowsExactly<ArgumentNullException>(() => leftovers.With(null!));
    }

    [TestMethod]
    public void A_folder_is_forgotten_whatever_its_case_and_nothing_changes_for_an_unknown_one()
    {
        var first = Noted(@"C:\a\.x.conversion-aaaaaaaa.aaa", Morning);
        var second = Noted(@"C:\b\.x.conversion-bbbbbbbb.bbb", Morning.AddMinutes(1));
        var leftovers = ConversionLeftovers.Of([first, second]);

        CollectionAssert.AreEqual(new[] { second }, leftovers.Without(@"c:\A\.X.CONVERSION-aaaaaaaa.aaa").Items.ToList());
        Assert.AreSame(leftovers, leftovers.Without(@"C:\c\.x.conversion-cccccccc.ccc"));
        Assert.AreSame(ConversionLeftovers.None, ConversionLeftovers.Of([first]).Without(first.Folder));
    }

    [TestMethod]
    public void No_more_than_a_hundred_folders_are_kept()
    {
        var many = Enumerable.Range(0, ConversionLeftovers.Maximum + 5).Select(i => Noted($@"C:\d\.x.conversion-{i:D8}.aaa", Morning.AddSeconds(i))).ToList();

        var leftovers = ConversionLeftovers.Of(many);

        Assert.HasCount(ConversionLeftovers.Maximum, leftovers.Items);
        Assert.AreEqual(many[ConversionLeftovers.Maximum - 1], leftovers.Items[^1], "les plus anciens");
        var newest = Noted(@"C:\e\.x.conversion-eeeeeeee.eee", Morning.AddDays(1));
        Assert.AreSame(leftovers, leftovers.With(newest), "au-delà, un nouveau n'est plus retenu");
        var renoted = many[3] with { Kind = ConversionKind.Encryption };
        Assert.AreEqual(ConversionKind.Encryption, leftovers.With(renoted).Items[3].Kind, "un dossier déjà noté l'est encore");
    }

    [TestMethod]
    public void Two_lists_with_the_same_folders_are_equal()
    {
        var first = Noted(@"C:\a\.x.conversion-aaaaaaaa.aaa", Morning);
        var second = Noted(@"C:\b\.x.conversion-bbbbbbbb.bbb", Morning.AddMinutes(1));
        var one = ConversionLeftovers.Of([first, second]);
        var other = ConversionLeftovers.None.With(second).With(first);

        Assert.AreEqual(one, other);
        Assert.AreEqual(one.GetHashCode(), other.GetHashCode());
        Assert.IsTrue(one.Equals((object)other));
        Assert.AreNotEqual(one, ConversionLeftovers.Of([first]));
        Assert.IsFalse(one.Equals(null));
        Assert.IsFalse(one.Equals("une liste"));
        Assert.AreEqual(new MachinePreferences { ConversionLeftovers = one }, new MachinePreferences { ConversionLeftovers = other }, "les préférences se comparent par leur valeur");
        Assert.AreNotEqual(new MachinePreferences(), new MachinePreferences { ConversionLeftovers = one });
    }

    private static ConversionLeftover Noted(string folder, DateTimeOffset at) =>
        new(folder, Path.Combine(Path.GetDirectoryName(folder)!, "x"), ConversionKind.Decryption, at);
}
