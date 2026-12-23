using KyfRev.Application.Model;

namespace KyfRev.Application.Tests;

/// <summary>
/// L'identifiant d'un dossier noté (rangée 61) : il s'écrit et se relit exactement, et rien d'autre n'est pris pour un
/// identifiant.
/// </summary>
[TestClass]
public sealed class FolderIdentityTests
{
    [TestMethod]
    public void An_identity_reads_back_exactly_as_written()
    {
        foreach (var identity in new[] { default, new FolderIdentity(0x0123456789abcdef, 0x2a), new FolderIdentity(ulong.MaxValue, UInt128.MaxValue) })
        {
            Assert.IsTrue(FolderIdentity.TryParse(identity.ToString(), out var read), identity.ToString());
            Assert.AreEqual(identity, read);
        }
        Assert.AreEqual("0123456789abcdef-0000000000000000000000000000002a", new FolderIdentity(0x0123456789abcdef, 0x2a).ToString());
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("0123456789abcdef")]
    [DataRow("0123456789abcdef-2a", DisplayName = "trop court")]
    [DataRow("0123456789abcdef-0000000000000000000000000000002a0", DisplayName = "trop long")]
    [DataRow("0123456789abcdef_0000000000000000000000000000002a", DisplayName = "sans tiret")]
    [DataRow("0123456789abcdeg-0000000000000000000000000000002a", DisplayName = "volume illisible")]
    [DataRow("0123456789abcdef-0000000000000000000000000000002g", DisplayName = "identifiant illisible")]
    [DataRow(" 123456789abcdef-0000000000000000000000000000002a", DisplayName = "une espace")]
    [DataRow("0123456789abcdef- 000000000000000000000000000002a", DisplayName = "une espace plus loin")]
    public void Anything_else_is_not_an_identity(string? text)
    {
        Assert.IsFalse(FolderIdentity.TryParse(text, out var read));
        Assert.AreEqual(default, read);
    }
}
