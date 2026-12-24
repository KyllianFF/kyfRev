using Microsoft.Win32;

namespace KyfRev.Infrastructure.Windows.Tests;

/// <summary>Le lancement avec la session, sur une clé d'essai du compte : jamais la vraie clé « Run ».</summary>
[TestClass]
public sealed class SessionStartupTests
{
    private static readonly string Base = $@"Software\kyfRev-essai-{Guid.NewGuid():N}";

    [ClassCleanup]
    public static void Cleanup() => Registry.CurrentUser.DeleteSubKeyTree(Base, throwOnMissingSubKey: false);

    [TestMethod]
    public void It_is_written_in_the_tray_or_open_and_removed()
    {
        var startup = new SessionStartup(Registry.CurrentUser, $@"{Base}\Run", @"C:\Program Files\kyfRev\kyfRev.exe");
        Assert.IsNull(startup.Command);

        Assert.IsTrue(startup.Apply(enabled: true, inTray: true));
        Assert.AreEqual("\"C:\\Program Files\\kyfRev\\kyfRev.exe\" --barre-etat", startup.Command, "le chemin entre guillemets, puis l'option");

        Assert.IsTrue(startup.Apply(enabled: true, inTray: false));
        Assert.AreEqual("\"C:\\Program Files\\kyfRev\\kyfRev.exe\"", startup.Command);

        Assert.IsTrue(startup.Apply(enabled: false, inTray: false));
        Assert.IsNull(startup.Command, "retiré quand on ne le veut plus");
        Assert.IsTrue(startup.Apply(enabled: false, inTray: false), "déjà retiré : rien à faire");
    }

    [TestMethod]
    public void Without_a_program_nothing_is_written()
    {
        var startup = new SessionStartup(Registry.CurrentUser, $@"{Base}\Sans", null);

        Assert.IsFalse(startup.Apply(enabled: true, inTray: true));
        Assert.IsNull(startup.Command);
    }

    [TestMethod]
    [DataRow("\"C:\\Program Files\\kyfRev\\kyfRev.exe\" --barre-etat")]
    [DataRow("\"C:\\Program Files\\kyfRev\\kyfRev.exe\"")]
    public void A_copy_turned_off_leaves_the_registration_of_another_copy(string installed)
    {
        var portable = new SessionStartup(Registry.CurrentUser, KeyWith(installed), @"D:\Portable\kyfRev\kyfRev.exe");

        Assert.IsTrue(portable.Apply(enabled: false, inTray: true), "cette copie ne se lance pas avec la session : c'est ce qui est voulu");
        Assert.AreEqual(installed, portable.Command, "l'inscription du kyfRev installé n'est pas à elle");
    }

    [TestMethod]
    [DataRow("\"c:\\PROGRAM FILES\\kyfrev\\KYFREV.EXE\" --barre-etat")]
    [DataRow("\"c:\\PROGRAM FILES\\kyfrev\\KYFREV.EXE\"")]
    public void Its_own_registration_is_removed_whatever_the_case_of_the_path(string registered)
    {
        var startup = new SessionStartup(Registry.CurrentUser, KeyWith(registered), @"C:\Program Files\kyfRev\kyfRev.exe");

        Assert.IsTrue(startup.Apply(enabled: false, inTray: false));
        Assert.IsNull(startup.Command, "Windows ne distingue pas la casse d'un chemin");
    }

    [TestMethod]
    [DataRow(@"C:\kyfRev.exe", "\"C:\\kyfRev.exe.old\\kyfRev.exe\" --barre-etat", DisplayName = "un dossier qui prolonge le chemin")]
    [DataRow(@"C:\kyfRev\kyfRev.exe", "\"C:\\kyfRev\\kyfRev.exe.old.exe\"", DisplayName = "un programme dont le nom prolonge l'autre")]
    public void A_path_that_only_starts_the_same_is_not_its_own(string application, string registered)
    {
        var startup = new SessionStartup(Registry.CurrentUser, KeyWith(registered), application);

        Assert.IsTrue(startup.Apply(enabled: false, inTray: false));
        Assert.AreEqual(registered, startup.Command);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    public void Without_a_program_nothing_is_removed(string? application)
    {
        // Des guillemets vides : sans programme connu, ce serait « le sien » si le chemin vide se comparait quand même.
        const string registered = "\"\" --barre-etat";
        var startup = new SessionStartup(Registry.CurrentUser, KeyWith(registered), application);

        Assert.IsTrue(startup.Apply(enabled: false, inTray: false));
        Assert.AreEqual(registered, startup.Command);
    }

    [TestMethod]
    public void Turned_on_it_takes_the_place_of_another_copy_or_of_its_old_folder()
    {
        var key = KeyWith("\"C:\\Program Files\\kyfRev\\kyfRev.exe\" --barre-etat");
        var moved = new SessionStartup(Registry.CurrentUser, key, @"D:\Applications\kyfRev\kyfRev.exe");

        Assert.IsTrue(moved.Apply(enabled: true, inTray: true));
        Assert.AreEqual("\"D:\\Applications\\kyfRev\\kyfRev.exe\" --barre-etat", moved.Command);
        using (var run = Registry.CurrentUser.OpenSubKey(key))
        {
            Assert.AreEqual(1, run!.ValueCount, "une seule inscription par compte");
        }

        Assert.IsTrue(moved.Apply(enabled: false, inTray: true));
        Assert.IsNull(moved.Command, "devenue la sienne, elle s'en va avec l'option");
    }

    [TestMethod]
    public void Turned_off_after_a_move_the_registration_of_the_old_folder_stays()
    {
        // Assumé : rien ne dit que l'ancien dossier était le sien, et non celui d'une autre copie.
        const string oldFolder = "\"C:\\Program Files\\kyfRev\\kyfRev.exe\"";
        var moved = new SessionStartup(Registry.CurrentUser, KeyWith(oldFolder), @"D:\Applications\kyfRev\kyfRev.exe");

        Assert.IsTrue(moved.Apply(enabled: false, inTray: false));
        Assert.AreEqual(oldFolder, moved.Command);
    }

    [TestMethod]
    public void A_value_that_is_not_text_stays()
    {
        var key = KeyWith(1);
        var startup = new SessionStartup(Registry.CurrentUser, key, @"C:\Program Files\kyfRev\kyfRev.exe");

        Assert.IsTrue(startup.Apply(enabled: false, inTray: false));
        using var run = Registry.CurrentUser.OpenSubKey(key);
        Assert.AreEqual(1, run!.GetValue(SessionStartup.ValueName), "kyfRev n'écrit que du texte : elle n'est pas à lui");
    }

    [TestMethod]
    public void The_task_of_the_store_is_unknown_outside_its_package_and_the_log_says_so()
    {
        // Les vrais appels à Windows, jusqu'à son refus : ces essais ne viennent pas d'un paquet, et rien n'y change.
        var troubles = new List<string>();

        Assert.IsFalse(new PackagedStartup { Trouble = troubles.Add }.Apply(() => true));

        Assert.HasCount(1, troubles);
    }

    /// <summary>Une sous-clé d'essai neuve, avec une inscription déjà là.</summary>
    private static string KeyWith(object registered)
    {
        var key = $@"{Base}\{Guid.NewGuid():N}";
        using var run = Registry.CurrentUser.CreateSubKey(key);
        run.SetValue(SessionStartup.ValueName, registered);
        return key;
    }
}
