using System.Diagnostics;
using System.IO;

namespace KyfRev.Infrastructure.Windows.Tests;

/// <summary>
/// Les dossiers que Windows détourne pour kyfRev venu du Microsoft Store, quelle que soit la façon de les écrire. Le profil est
/// fictif, dans un dossier jetable ; les jonctions y restent.
/// </summary>
[TestClass]
public sealed class DivertedFolderTests
{
    private const string Family = "KyllianFF.kyfRev_abcdefghjkmnp";

    [TestMethod]
    public void The_application_data_are_diverted_from_the_store_and_nowhere_else()
    {
        using var test = new TestProfile();
        var store = test.Store();

        Assert.IsTrue(store.IsDiverted(test.PathOf("AppData", "Roaming", "kyfRev", "Coffre")), "le choix « données d'application » de l'installateur");
        Assert.IsTrue(store.IsDiverted(test.PathOf("AppData", "Local", "Cours")));
        Assert.IsTrue(store.IsDiverted(test.PathOf("AppData", "LocalLow", "Cours")));
        Assert.IsTrue(store.IsDiverted(test.PathOf("AppData")), "le dossier lui-même");
        Assert.IsTrue(store.IsDiverted(store.LocalData), "LocalState n'est pas détourné, mais part avec le paquet");
        Assert.IsTrue(store.IsDiverted(Path.Combine(store.LocalData, "Coffre")));

        Assert.IsFalse(store.IsDiverted(test.PathOf("Documents", "kyfRev", "Coffre")));
        Assert.IsFalse(store.IsDiverted(test.PathOf("AppData 2", "Coffre")), "un nom qui commence pareil");
        Assert.IsFalse(store.IsDiverted(test.Root), "le dossier au-dessus");
        Assert.IsFalse(store.IsDiverted(store.VaultToCreate()!), "le coffre prévu");
        Assert.IsFalse(store.IsDiverted(string.Empty), "ce n'est pas un chemin : l'ouverture dira pourquoi");
        Assert.IsFalse(store.IsDiverted("C:\\Cours\0"));
        Assert.ThrowsExactly<ArgumentNullException>(() => store.IsDiverted(null!));

        // Installé, portable ou en développement : rien ne change.
        var program = test.Folder("Programme");
        Assert.IsFalse(VaultLocations.From(program, test.Profile).IsDiverted(test.PathOf("AppData", "Local", "Cours")));
        File.WriteAllText(Path.Combine(program, "installation.json"), """{"coffre":"donnees"}""");
        var installed = VaultLocations.From(program, test.Profile);
        Assert.IsFalse(installed.IsDiverted(installed.VaultToCreate()!));
        File.WriteAllText(Path.Combine(program, "portable.json"), """{"coffre":"../Coffre"}""");
        Assert.IsFalse(VaultLocations.From(program, test.Profile).IsDiverted(test.PathOf("AppData", "Local", "Cours")));
    }

    [TestMethod]
    public void Another_way_to_write_the_same_folder_changes_nothing()
    {
        using var test = new TestProfile();
        var store = test.Store();
        var vault = test.Folder("AppData", "Roaming", "Un dossier au nom long", "Coffre");

        Assert.IsTrue(store.IsDiverted(vault.ToUpperInvariant()), "casse");
        Assert.IsTrue(store.IsDiverted(vault + Path.DirectorySeparatorChar), "barre finale");
        Assert.IsTrue(store.IsDiverted(vault.Replace('\\', '/')), "barres obliques");
        Assert.IsTrue(store.IsDiverted(test.PathOf("Documents", "..", "AppData", "Roaming", "Coffre")), "« .. »");
        Assert.IsTrue(store.IsDiverted(@"\\?\" + vault), "préfixe \\\\?\\");
        Assert.IsTrue(store.IsDiverted(@"\\?\" + test.PathOf("Documents", "..", "AppData", "Roaming", "Coffre")), "préfixe et « .. »");
        Assert.IsTrue(store.IsDiverted(@"\\.\" + vault), "préfixe \\\\.\\");
        // Un volume sans noms courts rend le chemin long : l'essai vaut alors comme le premier.
        Assert.IsTrue(store.IsDiverted(ShortPath(vault)), "nom court");
        Assert.IsFalse(store.IsDiverted(test.PathOf("AppData", "..", "Documents", "Coffre")), "« .. » qui en sort");
        Assert.IsFalse(store.IsDiverted(@"\\?\" + test.PathOf("Documents", "Coffre")));
    }

    [TestMethod]
    public void A_junction_to_the_application_data_or_from_them_is_seen()
    {
        using var test = new TestProfile();
        test.Folder("AppData", "Roaming", "Cours");
        test.Folder("Documents", "Cours");
        var store = test.Store();

        test.Junction(test.PathOf("Lien"), test.PathOf("AppData", "Roaming"));
        Assert.IsTrue(store.IsDiverted(test.PathOf("Lien")));
        Assert.IsTrue(store.IsDiverted(test.PathOf("Lien", "Cours")));
        Assert.IsTrue(store.IsDiverted(test.PathOf("Lien", "Pas encore", "Coffre")), "un coffre à créer");
        Assert.IsTrue(store.IsDiverted(@"\\?\" + test.PathOf("Lien", "Cours")));

        // Écrit sous les données d'application, il passe par elles, où qu'il mène.
        test.Junction(test.PathOf("AppData", "Local", "Lien"), test.PathOf("Documents", "Cours"));
        Assert.IsTrue(store.IsDiverted(test.PathOf("AppData", "Local", "Lien")));

        test.Junction(test.PathOf("Autre lien"), test.PathOf("Documents"));
        Assert.IsFalse(store.IsDiverted(test.PathOf("Autre lien", "Cours")));
    }

    [TestMethod]
    public void Application_data_moved_elsewhere_by_a_junction_are_seen_where_they_are()
    {
        using var test = new TestProfile(appData: false);
        test.Folder("Disque", "Données", "Local");
        test.Junction(test.PathOf("AppData"), test.PathOf("Disque", "Données"));

        var store = test.Store();

        Assert.IsTrue(store.IsDiverted(test.PathOf("Disque", "Données", "Local", "Coffre")));
        Assert.IsTrue(store.IsDiverted(test.PathOf("AppData", "Local", "Coffre")));
        Assert.IsFalse(store.IsDiverted(test.PathOf("Disque", "Coffre")));
    }

    [TestMethod]
    public void A_folder_windows_does_not_tell_keeps_its_written_path()
    {
        Assert.AreEqual(@"\\?\Volume{00000000-0000-0000-0000-000000000000}\Cours", RealFolder.Of(@"\\?\Volume{00000000-0000-0000-0000-000000000000}\Cours"));
        Assert.AreEqual(@"C:\Cours?\Coffre", RealFolder.Of(@"C:\Cours?\Coffre"), "un nom que Windows refuse : ses dossiers ne sont pas essayés");
        Assert.AreEqual(@"\\serveur\partage\Cours", RealFolder.Written(@"\\?\UNC\serveur\partage\Cours\"));
    }

    private static string ShortPath(string path) => Cmd($"/c for %I in (\"{path}\") do @echo %~sI");

    private static string Cmd(string arguments)
    {
        using var cmd = Process.Start(new ProcessStartInfo("cmd.exe", arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!;
        var output = cmd.StandardOutput.ReadToEnd().Trim();
        cmd.WaitForExit();
        Assert.AreEqual(0, cmd.ExitCode, arguments);
        return output;
    }

    /// <summary>Un profil fictif, rangé comme celui de Windows : <c>AppData\Local</c>, <c>AppData\Roaming</c>, <c>Documents</c>.</summary>
    private sealed class TestProfile : IDisposable
    {
        private readonly List<string> _links = [];

        public TestProfile(bool appData = true)
        {
            Root = Path.Combine(Path.GetTempPath(), "kyfrev-detournes", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
            if (appData)
            {
                Folder("AppData", "Local");
            }
            Folder("Documents");
            Profile = new ProfileFolders(PathOf("AppData", "Local"), PathOf("Documents"), PathOf("AppData", "Roaming"));
        }

        public string Root { get; }

        public ProfileFolders Profile { get; }

        public VaultLocations Store() => VaultLocations.From(PathOf("WindowsApps"), Profile, Family);

        public string PathOf(params string[] parts) => Path.Combine([Root, .. parts]);

        public string Folder(params string[] parts) => Directory.CreateDirectory(PathOf(parts)).FullName;

        public void Junction(string link, string target)
        {
            Cmd($"/c mklink /J \"{link}\" \"{target}\"");
            _links.Add(link);
        }

        public void Dispose()
        {
            // Les jonctions d'abord, seules : ce qu'elles montrent est dans le même dossier.
            _links.ForEach(link => Cmd($"/c rmdir \"{link}\""));
            Directory.Delete(Root, recursive: true);
        }
    }
}
