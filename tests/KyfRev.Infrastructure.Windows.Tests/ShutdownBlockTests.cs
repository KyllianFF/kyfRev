using System.Windows.Interop;

namespace KyfRev.Infrastructure.Windows.Tests;

/// <summary>
/// La raison que montre l'écran de Windows quand kyfRev retient l'arrêt : posée sur une vraie fenêtre, jamais montrée (kyfRev
/// caché dans la barre d'état), relue comme Windows la lirait, puis retirée. Rien n'arrête la session.
/// </summary>
[TestClass]
public sealed class ShutdownBlockTests
{
    private const string Reason = "Un texte n'est pas enregistré.";

    [STATestMethod]
    public void A_reason_is_posted_on_a_hidden_window_read_back_as_windows_shows_it_then_removed()
    {
        using var window = new HwndSource(new HwndSourceParameters("kyfRev essai") { WindowStyle = unchecked((int)0x00CF0000), PositionX = -10000, PositionY = -10000, Width = 300, Height = 200 });
        var block = new ShutdownBlock();
        Assert.IsNull(ShutdownBlock.ReasonOf(window.Handle), "aucune raison au départ");

        Assert.IsTrue(block.Block(window.Handle, Reason));
        Assert.AreEqual(Reason, ShutdownBlock.ReasonOf(window.Handle));

        Assert.IsTrue(block.Unblock(window.Handle));
        Assert.IsNull(ShutdownBlock.ReasonOf(window.Handle));
    }

    [STATestMethod]
    public void A_reason_holds_at_most_256_characters_and_never_nothing()
    {
        using var window = new HwndSource(new HwndSourceParameters("kyfRev essai") { WindowStyle = unchecked((int)0x00CF0000), PositionX = -10000, PositionY = -10000, Width = 300, Height = 200 });
        var block = new ShutdownBlock();

        Assert.IsFalse(block.Block(window.Handle, string.Empty));
        Assert.IsFalse(block.Block(window.Handle, new string('a', ShutdownBlock.Longest + 1)), "au-delà, Windows la refuserait");
        Assert.IsNull(ShutdownBlock.ReasonOf(window.Handle));
        Assert.IsTrue(block.Block(window.Handle, new string('a', ShutdownBlock.Longest)));
        Assert.AreEqual(new string('a', ShutdownBlock.Longest), ShutdownBlock.ReasonOf(window.Handle));
        Assert.IsTrue(block.Unblock(window.Handle));
        Assert.ThrowsExactly<ArgumentNullException>(() => block.Block(window.Handle, null!));
    }

    [TestMethod]
    public void A_reason_that_windows_refuses_is_reported_by_its_error_code_alone()
    {
        var errors = new List<int>();
        var block = new ShutdownBlock { Trouble = errors.Add };

        Assert.IsFalse(block.Block(0, Reason), "aucune fenêtre");

        Assert.HasCount(1, errors);
        Assert.AreNotEqual(0, errors[0]);
        Assert.IsFalse(new ShutdownBlock().Block(0, Reason), "sans rapport, rien ne se perd");
    }
}
