using System.IO;

namespace KyfRev.Infrastructure.Windows.Tests;

/// <summary>
/// Les notifications de Windows par COM : rien n'est montré ici (un essai ne pose pas de notification sur l'écran de la
/// personne) ; la notification est préparée, avec son gestionnaire de clic, et Windows est interrogé sur ce qu'il permet.
/// </summary>
[TestClass]
public sealed class WindowsToastsTests
{
    private const string Toast = """
        <toast launch="aujourdhui"><visual><binding template="ToastGeneric"><text>6 révisions aujourd'hui</text></binding></visual>
        <actions><action content="Commencer" arguments="commencer" activationType="foreground"/></actions></toast>
        """;

    [TestMethod]
    public void Without_the_start_menu_shortcut_there_is_no_notification_and_windows_is_not_asked()
    {
        var asked = false;
        using var toasts = new WindowsToasts("KyllianFF.kyfRev.essai", () =>
        {
            asked = true;
            return false;
        });

        Assert.IsFalse(toasts.IsAvailable, "la bulle prend le relais");
        Assert.IsTrue(asked);
    }

    [TestMethod]
    public void A_notification_is_prepared_with_its_buttons_and_given_up_cleanly()
    {
        var troubles = new List<string>();
        var toasts = new WindowsToasts("KyllianFF.kyfRev.essai", () => true) { Trouble = troubles.Add };

        // Windows ne dit pas à une application de bureau si ses notifications sont permises (« élément introuvable ») : le
        // raccourci et les réglages lus dans le registre font foi.
        Assert.IsTrue(toasts.IsAvailable == WindowsToasts.AllowedByWindows("KyllianFF.kyfRev.essai"));
        using (var refused = new WindowsToasts("KyllianFF.kyfRev.essai", () => true, _ => false))
        {
            Assert.IsFalse(refused.IsAvailable, "notifications coupées dans Windows : la bulle");
        }
        Assert.IsNotNull(toasts.Prepare(Toast, _ => { }));
        Assert.IsNotNull(toasts.Prepare(Toast, _ => { }), "la suivante remplace la première");
        // Une identité que Windows ne connaît pas (aucun raccourci ne la porte) : il prend la notification sans rien montrer.
        Assert.IsTrue(toasts.Show(Toast, _ => { }));
        toasts.Dispose();
        toasts.Dispose();

        // Un texte qui n'est pas du XML : refusé, sans exception, et dit au journal.
        Assert.IsFalse(toasts.Show("<toast", _ => { }));
        Assert.IsNotEmpty(troubles);
        Assert.ThrowsExactly<ArgumentException>(() => toasts.Show(" ", _ => { }));
        Assert.ThrowsExactly<ArgumentNullException>(() => toasts.Show(Toast, null!));
    }

    [TestMethod]
    public void From_the_store_the_package_stands_for_the_shortcut()
    {
        using var toasts = WindowsToasts.ForPackage("Essai.kyfRev_abcdefghjkmnp");

        // Aucun raccourci à ce nom : seuls les réglages de Windows décident.
        Assert.IsTrue(toasts.IsAvailable == WindowsToasts.AllowedByWindows("Essai.kyfRev_abcdefghjkmnp!kyfRev"));
    }

    [TestMethod]
    public void A_click_without_arguments_reads_as_nothing()
    {
        Assert.AreEqual(string.Empty, WindowsToasts.ArgumentsOf(0));
        var heard = new List<string>();
        new WindowsToasts.ActivatedHandler(heard.Add).Invoke(0, 0);
        Assert.AreEqual(string.Empty, heard.Single());
        using var installed = new WindowsToasts();
        Assert.IsFalse(installed.IsAvailable && !WindowsToasts.HasStartShortcut(), "sans raccourci, pas de notification");
    }

    [TestMethod]
    public void The_installer_gives_the_shortcuts_the_identity_of_the_notifications()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "KyfRev.slnx")))
        {
            folder = folder.Parent!;
        }
        var script = File.ReadAllText(Path.Combine(folder.FullName, "installer", "kyfRev.iss"));

        StringAssert.Contains(script, $"Name: \"{{autoprograms}}\\{WindowsToasts.ShortcutName}\"; Filename: \"{{app}}\\kyfRev.exe\"; AppUserModelID: \"{WindowsToasts.AppId}\"", StringComparison.Ordinal);
        StringAssert.Contains(script, $"AppUserModelID: \"{WindowsToasts.AppId}\"; Check: ShortcutWanted(1)", StringComparison.Ordinal);
    }
}
