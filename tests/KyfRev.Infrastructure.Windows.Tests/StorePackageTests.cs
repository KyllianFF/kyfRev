using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Xml.Linq;

namespace KyfRev.Infrastructure.Windows.Tests;

/// <summary>
/// kyfRev venu du Microsoft Store, sans paquet réel : l'identité, le lancement avec la session, et ce que le manifeste
/// (<c>installer/store/AppxManifest.xml</c>) doit dire comme le code. Rien n'est demandé à Windows, sauf de garder un texte.
/// </summary>
[TestClass]
public sealed class StorePackageTests
{
    [TestMethod]
    public void The_package_is_the_one_windows_names_and_nothing_outside_a_package()
    {
        Assert.AreEqual("KyllianFF.kyfRev_abcdefghjkmnp", Named("KyllianFF.kyfRev_abcdefghjkmnp"));
        // Lancé par une application venue d'un autre paquet, un terminal par exemple, il peut en porter l'identité.
        Assert.IsNull(Named("Microsoft.WindowsTerminal_8wekyb3d8bbwe"));
        Assert.IsNull(Named("KyllianFF.kyfRevAutre_abcdefghjkmnp"));
        Assert.IsNull(Named("KyllianFF.kyfRev"));
        Assert.IsNull(PackageIdentity.Read((ref _, _) => 15700), "APPMODEL_ERROR_NO_PACKAGE");
        var failure = Assert.ThrowsExactly<Win32Exception>(() => PackageIdentity.Read((ref _, _) => 122));
        Assert.AreEqual(122, failure.NativeErrorCode, "une autre erreur ne passe pas pour « pas de paquet »");

        static string? Named(string family) => PackageIdentity.Read((ref length, name) =>
        {
            // Windows compte le zéro qui finit le texte.
            Assert.AreEqual(65u, length, "la plus longue famille, et son zéro");
            family.CopyTo(name);
            name[family.Length] = '\0';
            length = (uint)family.Length + 1;
            return 0;
        });
    }

    [TestMethod]
    public void The_package_is_built_with_the_name_the_code_expects()
    {
        // Le nom réservé dans l'Espace partenaires peut changer : les deux changent ensemble, ou kyfRev ne se sait plus du Store.
        using var identity = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repository(), "installer", "store", "identite.json")));
        Assert.AreEqual(PackageIdentity.PackageName, identity.RootElement.GetProperty("nom").GetString());
    }

    [TestMethod]
    public void The_manifest_says_the_same_names_as_the_code()
    {
        var manifest = XDocument.Load(Path.Combine(Repository(), "installer", "store", "AppxManifest.xml")).Root!;
        XElement Only(string name) => manifest.Descendants().Single(element => element.Name.LocalName == name);

        Assert.AreEqual(PackageIdentity.ApplicationId, (string?)Only("Application").Attribute("Id"));
        Assert.AreEqual("Essai_a!kyfRev", PackageIdentity.AppIdOf("Essai_a"));
        Assert.AreEqual(PackagedStartup.TaskId, (string?)Only("StartupTask").Attribute("TaskId"));
        Assert.AreEqual("false", (string?)Only("StartupTask").Attribute("Enabled"), "rien ne se lance avec Windows tant qu'on ne l'a pas choisi");
        Assert.AreEqual(SessionStartup.InTrayArgument, (string?)Only("StartupTask").Parent!.Attributes().Single(attribute => attribute.Name.LocalName == "Parameters"));
        Assert.AreEqual(MarkdownAssociation.Extension, Only("FileType").Value);
        Assert.AreEqual("runFullTrust", (string?)Only("Capability").Attribute("Name"), "aucune autre capacité");
    }

    [TestMethod]
    public void Launched_with_the_session_it_stays_in_the_tray_as_the_setting_says()
    {
        string[] session = [SessionStartup.InTrayArgument];

        Assert.IsTrue(SessionStartup.StaysInTray(session, packaged: true, () => true));
        Assert.IsFalse(SessionStartup.StaysInTray(session, packaged: true, () => false), "le manifeste donne toujours l'option : le réglage décide");
        Assert.IsTrue(SessionStartup.StaysInTray(session, packaged: false, Unread), "installé, la commande suit déjà le réglage");
        Assert.IsFalse(SessionStartup.StaysInTray(["C:\\Cours\\Notes.md"], packaged: true, Unread));
        Assert.IsFalse(SessionStartup.StaysInTray([], packaged: false, Unread));
        Assert.ThrowsExactly<ArgumentNullException>(() => SessionStartup.StaysInTray(session, packaged: true, null!));

        static bool Unread() => throw new AssertFailedException("le réglage n'avait pas à être lu");
    }

    [TestMethod]
    public void The_startup_task_is_turned_on_and_off()
    {
        var task = new FakeTask(StartupState.Disabled);
        var troubles = new List<string>();
        var startup = new PackagedStartup(() => task) { Trouble = troubles.Add };

        Assert.IsTrue(startup.Apply(() => true));
        Assert.AreEqual(StartupState.Enabled, task.State);
        Assert.IsTrue(startup.Apply(() => true), "déjà allumée : rien à demander");
        Assert.AreEqual(1, task.Requests);
        Assert.IsTrue(startup.Apply(() => false));
        Assert.AreEqual(StartupState.Disabled, task.State);
        Assert.IsTrue(startup.Apply(() => false), "déjà coupée : rien à demander");
        Assert.AreEqual(1, task.Cuts);
        Assert.IsEmpty(troubles);
        Assert.ThrowsExactly<ArgumentNullException>(() => startup.Apply(null!));
    }

    [TestMethod]
    [DataRow(1, true, "coupé par la personne dans les Paramètres de Windows", DisplayName = "coupée par la personne")]
    [DataRow(3, true, "coupé par une stratégie", DisplayName = "coupée par une stratégie")]
    [DataRow(4, false, "imposé par une stratégie", DisplayName = "allumée par une stratégie")]
    public void What_windows_decided_is_not_changed_and_the_log_says_why(int state, bool wanted, string reason)
    {
        var task = new FakeTask((StartupState)state);
        var troubles = new List<string>();
        var startup = new PackagedStartup(() => task) { Trouble = troubles.Add };

        Assert.IsFalse(startup.Apply(() => wanted));
        Assert.AreEqual(reason, troubles.Single());
        Assert.IsTrue(startup.Apply(() => !wanted), "ce qui est voulu est déjà là");
        Assert.AreEqual((StartupState)state, task.State);
        Assert.AreEqual(0, task.Requests + task.Cuts);
    }

    [TestMethod]
    public void A_refusal_or_an_error_of_windows_goes_to_the_log()
    {
        var troubles = new List<string>();
        var refusing = new FakeTask(StartupState.Disabled) { Answer = StartupState.Disabled };
        Assert.IsFalse(new PackagedStartup(() => refusing) { Trouble = troubles.Add }.Apply(() => true));
        Assert.AreEqual("refusé par Windows", troubles.Single());

        // Le code que rend Windows hors d'un paquet, tel que COM le donne.
        var outside = Marshal.GetExceptionForHR(unchecked((int)0x80073D54))!;
        Assert.IsFalse(new PackagedStartup(() => throw outside) { Trouble = troubles.Add }.Apply(() => true));
        Assert.AreEqual(outside.Message, troubles[^1]);
        Assert.IsFalse(new PackagedStartup(() => throw new TimeoutException()).Apply(() => false), "sans journal, l'échec se rend quand même");
        // Une erreur de kyfRev, elle, n'est pas avalée.
        Assert.ThrowsExactly<NullReferenceException>(() => new PackagedStartup(() => null!).Apply(() => true));
    }

    [TestMethod]
    [DataRow("Révision du 24 décembre", DisplayName = "un texte accentué")]
    [DataRow("", DisplayName = "rien : Windows rend une chaîne nulle")]
    public void A_text_given_to_windows_comes_back_unchanged(string text)
    {
        using var given = new WindowsRuntime.HString(text);

        Assert.AreEqual(text, WindowsRuntime.HString.Read(given.Handle));
    }

    private static string Repository()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "KyfRev.slnx")))
        {
            folder = folder.Parent!;
        }
        return folder.FullName;
    }

    /// <summary>Une tâche de démarrage qui obéit, ou répond <see cref="Answer"/>.</summary>
    private sealed class FakeTask(StartupState state) : IStartupTaskSwitch
    {
        public StartupState State { get; private set; } = state;

        public StartupState Answer { get; init; } = StartupState.Enabled;

        public int Requests { get; private set; }

        public int Cuts { get; private set; }

        public StartupState RequestEnable()
        {
            Requests++;
            return State = Answer;
        }

        public void Disable()
        {
            Cuts++;
            State = StartupState.Disabled;
        }
    }
}
