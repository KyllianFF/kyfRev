using System.IO;
using Microsoft.Win32;

namespace KyfRev.Infrastructure.Windows.Tests;

/// <summary>
/// Ouvrir un fichier Markdown d'ailleurs (rangée 35C) : le chemin donné au lancement, passé au kyfRev qui tourne, l'association
/// des .md demandée par l'utilisateur seulement, la corbeille pour « Déplacer », et les noms de l'Explorateur.
/// </summary>
[TestClass]
public sealed class OutsideFileOpeningTests
{
    private static readonly string[] Others = ["VSCode.md"];
    private static readonly string[] HandedFiles = [@"C:\Téléchargements\cours-ospf.md", @"C:\Téléchargements\tp.md"];

    private string _folder = string.Empty;

    [TestInitialize]
    public void Prepare()
    {
        _folder = Path.Combine(Path.GetTempPath(), "kyfrev-ouvrir-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void Clean() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void Only_full_paths_of_existing_markdown_files_are_files_to_open()
    {
        var course = Path.Combine(_folder, "cours-ospf.md");
        File.WriteAllText(course, "# OSPF");
        var text = Path.Combine(_folder, "notes.txt");
        File.WriteAllText(text, "x");

        var files = OutsideFileArguments.Of(["--barre-etat", course, course.ToUpperInvariant(), "cours-ospf.md", text, Path.Combine(_folder, "absent.md"), "C:\\a\0.md", "--galerie"]);

        Assert.HasCount(1, files);
        Assert.AreEqual(course, files[0]);
        Assert.IsEmpty(OutsideFileArguments.Of([]));
    }

    [TestMethod]
    public void A_second_launch_hands_its_files_to_the_first_which_takes_them_once()
    {
        var name = "kyfRev.essai." + Guid.NewGuid().ToString("N");
        using (var first = new SingleInstance(name))
        {
            Assert.IsEmpty(first.TakeHanded(), "rien n'a été passé");
            using var woken = new ManualResetEventSlim();
            first.Listen(woken.Set);

            using (var second = new SingleInstance(name))
            {
                Assert.IsFalse(second.IsFirst);
                second.Hand(HandedFiles);
                second.Hand([]);
            }

            Assert.IsTrue(woken.Wait(TimeSpan.FromSeconds(5)), "les fichiers reçus le réveillent");
            CollectionAssert.AreEqual(HandedFiles, first.TakeHanded().ToArray());
            Assert.IsEmpty(first.TakeHanded(), "chacun n'est rendu qu'une fois");
        }

        // Personne ne les prend (le premier vient de se fermer) : ce lancement le dit, sans s'arrêter.
        using var alone = new SingleInstance("kyfRev.essai." + Guid.NewGuid().ToString("N")) { HandTimeout = TimeSpan.FromMilliseconds(100) };
        using var late = new SingleInstance("kyfRev.essai." + Guid.NewGuid().ToString("N")) { HandTimeout = TimeSpan.FromMilliseconds(100) };
        alone.Dispose();
        var troubles = new List<string>();
        alone.Trouble = troubles.Add;
        alone.Hand(HandedFiles);
        Assert.HasCount(1, troubles);
        Assert.IsEmpty(late.TakeHanded());
    }

    [TestMethod]
    public void Markdown_files_are_offered_to_kyfrev_for_the_user_only_and_withdrawn_without_touching_the_rest()
    {
        var test = $@"Software\kyfRev-essais\{Guid.NewGuid():N}";
        var notified = 0;
        var association = new MarkdownAssociation(() => Registry.CurrentUser.CreateSubKey(test, writable: true), @"C:\Programmes\kyfRev\kyfRev.exe", () => notified++);
        try
        {
            using (var classes = Registry.CurrentUser.CreateSubKey(test, writable: true))
            using (var list = classes.CreateSubKey(@".md\OpenWithProgids", writable: true))
            {
                list.SetValue("VSCode.md", Array.Empty<byte>(), RegistryValueKind.None);
            }
            Assert.IsFalse(association.IsOffered);

            association.Offer(true);

            Assert.IsTrue(association.IsOffered);
            Assert.AreEqual(1, notified, "l'Explorateur est prévenu");
            using (var classes = Registry.CurrentUser.OpenSubKey(test)!)
            {
                Assert.AreEqual("\"C:\\Programmes\\kyfRev\\kyfRev.exe\" \"%1\"", classes.OpenSubKey(@"kyfRev.Markdown\shell\open\command")!.GetValue(null));
                Assert.AreEqual("\"C:\\Programmes\\kyfRev\\kyfRev.exe\",0", classes.OpenSubKey(@"kyfRev.Markdown\DefaultIcon")!.GetValue(null));
                Assert.IsNull(classes.OpenSubKey(".md")!.GetValue(null), "l'application par défaut n'est pas changée : Windows garde le dernier mot");
            }

            // Un autre kyfRev (déplacé, réinstallé ailleurs) n'est pas celui proposé.
            Assert.IsFalse(new MarkdownAssociation(() => Registry.CurrentUser.CreateSubKey(test, writable: true), @"D:\kyfRev\kyfRev.exe", () => notified++).IsOffered);

            association.Offer(false);

            Assert.IsFalse(association.IsOffered);
            using var after = Registry.CurrentUser.OpenSubKey(test)!;
            Assert.IsNull(after.OpenSubKey("kyfRev.Markdown"));
            CollectionAssert.AreEqual(Others, after.OpenSubKey(@".md\OpenWithProgids")!.GetValueNames(), "seul ce que kyfRev a écrit s'en va");
            association.Offer(false);
            Assert.AreEqual(3, notified);
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(test, throwOnMissingSubKey: false);
        }
        Assert.ThrowsExactly<ArgumentException>(() => new MarkdownAssociation(() => Registry.CurrentUser, " "));
        Assert.AreEqual("\"C:\\k.exe\" \"%1\"", MarkdownAssociation.ForCurrentUser(@"C:\k.exe").Command);
    }

    [TestMethod]
    public void The_explorer_names_a_folder_as_it_shows_it()
    {
        Assert.AreEqual(Path.GetFileName(_folder), ShellNames.DisplayNameOf(_folder));
        Assert.AreEqual("absent", ShellNames.DisplayNameOf(Path.Combine(_folder, "absent")), "à défaut, son nom sur le disque");
        Assert.ThrowsExactly<ArgumentException>(() => ShellNames.DisplayNameOf(" "));
        Assert.ThrowsExactly<ArgumentException>(() => ShellNames.Reveal(""));
    }
}
