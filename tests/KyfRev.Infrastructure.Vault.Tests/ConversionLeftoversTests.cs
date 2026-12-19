using System.Runtime.InteropServices;
using KyfRev.Application.Ports;
using KyfRev.Conversion;
using KyfRev.Infrastructure.Vault.Tests.Support;
using KyfRev.Tests.Support;
using Leftovers = KyfRev.Conversion.ConversionLeftovers;

namespace KyfRev.Infrastructure.Vault.Tests;

/// <summary>
/// Le dossier temporaire qu'une conversion coupée a laissé (rangée 61), sur un vrai disque : il n'est signalé, mesuré et retiré
/// que s'il est exactement le dossier noté, un dossier et non un lien, au nom d'un dossier temporaire de la destination, sans
/// conversion qui y travaille. Le retrait n'entre jamais dans un lien, s'arrête au premier élément qui ne s'efface pas et le
/// nomme par son chemin dans le dossier, et retire le marqueur, puis le dossier, en dernier.
/// </summary>
[TestClass]
public sealed class ConversionLeftoversTests
{
    private const string Random = "abcdefgh.ijk";

    /// <summary>Le dossier n'est pas vide : l'erreur 145 de Windows, telle qu'une exception la porte.</summary>
    private const int DirectoryNotEmpty = unchecked((int)0x80070091);

    [TestMethod]
    public void A_folder_left_as_noted_is_to_be_signaled_with_or_without_its_mark()
    {
        using var place = new Place();
        var marked = place.Leftover("Coffre (en clair)");
        var unmarked = place.Leftover("Coffre chiffré", mark: false);
        var leftovers = new Leftovers();

        Assert.AreEqual(LeftoverState.Present, leftovers.Check(marked));
        Assert.AreEqual(LeftoverState.Present, leftovers.Check(unmarked), "coupée avant la pose du marqueur");
        Assert.AreEqual(LeftoverState.Present, leftovers.Check(marked with { Folder = marked.Folder.ToUpperInvariant(), Destination = marked.Destination.ToUpperInvariant() }), "sans tenir compte de la casse");
    }

    [TestMethod]
    public void A_mark_held_by_a_running_conversion_keeps_the_note_and_holds_back_the_purge()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");
        var leftovers = new Leftovers();
        var before = Place.Snapshot(leftover);

        // Comme la conversion le tient : lecture et écriture, l'effacement seul partagé.
        using (new FileStream(Path.Combine(leftover.Folder, VaultConversion.MarkFile), FileMode.Open, FileAccess.ReadWrite, FileShare.Delete))
        {
            Assert.AreEqual(LeftoverState.Busy, leftovers.Check(leftover));
            Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Held, VaultConversion.MarkFile), leftovers.Purge(leftover));
        }

        CollectionAssert.AreEqual(before, Place.Snapshot(leftover), "rien n'est effacé");
    }

    [TestMethod]
    public void A_folder_gone_is_to_be_forgotten_and_one_out_of_reach_is_kept_in_silence()
    {
        using var place = new Place();
        var gone = place.Leftover("Coffre (en clair)");
        Directory.Delete(gone.Folder, recursive: true);
        var unplugged = gone with
        {
            Folder = Path.Combine(place.Root, "debranche", $".Coffre.conversion-{Random}"),
            Destination = Path.Combine(place.Root, "debranche", "Coffre"),
        };
        var leftovers = new Leftovers();

        Assert.AreEqual(LeftoverState.Gone, leftovers.Check(gone));
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Gone), leftovers.Purge(gone));
        Assert.IsNull(leftovers.Measure(gone));
        Assert.AreEqual(LeftoverState.Unreachable, leftovers.Check(unplugged));
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Refused, unplugged.Name, Windows(3)), leftovers.Purge(unplugged), "le dossier parent manque");
        Assert.AreEqual(LeftoverState.Unreachable, leftovers.Check(gone with { Folder = Path.Combine(place.Root, "a|b") }), "un chemin que le disque refuse");

        // Là, mais son chemin réel ne se lit pas : le disque ne répond plus, ou refuse le chemin.
        var present = place.Leftover("Coffre chiffré");
        Assert.AreEqual(LeftoverState.Unreachable, new Leftovers(new FailingDisk { RealPathFailure = new IOException("disque perdu") }).Check(present));
        Assert.AreEqual(LeftoverState.Changed, new Leftovers(new FailingDisk { RealPathFailure = new ArgumentException("chemin refusé") }).Check(present));
        Assert.IsTrue(Directory.Exists(present.Folder));
    }

    [TestMethod]
    public void A_folder_that_changed_since_the_conversion_is_never_touched()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");
        var before = Place.Snapshot(leftover);
        var parent = Path.GetDirectoryName(leftover.Folder)!;

        // Un dossier ordinaire au même nom que le lien, une jonction à sa place, un fichier : aucun n'est le dossier noté.
        var real = Directory.CreateDirectory(Path.Combine(place.Root, "ailleurs")).FullName;
        var linkedParent = Path.Combine(place.Root, "lien");
        FileLinks.CreateDirectoryLink(linkedParent, parent);
        var throughLink = leftover with { Folder = Path.Combine(linkedParent, leftover.Name), Destination = Path.Combine(linkedParent, "Coffre (en clair)") };
        var junction = place.Leftover("Jonction", mark: false, files: false);
        Directory.Delete(junction.Folder);
        FileLinks.CreateDirectoryLink(junction.Folder, leftover.Folder);
        var file = place.Leftover("Fichier", mark: false, files: false);
        Directory.Delete(file.Folder);
        File.WriteAllText(file.Folder, "un fichier");
        var changed = new[]
        {
            leftover with { Folder = Path.Combine(parent, "sous", "..", leftover.Name) },
            throughLink,
            junction,
            file,
            leftover with { Destination = Path.Combine(parent, "Autre") },
            leftover with { Destination = Path.Combine(real, "Coffre (en clair)") },
        };
        var leftovers = new Leftovers();

        foreach (var what in changed)
        {
            Assert.AreEqual(LeftoverState.Changed, leftovers.Check(what), what.Folder);
            Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Changed), leftovers.Purge(what), what.Folder);
            Assert.IsNull(leftovers.Measure(what), what.Folder);
        }

        CollectionAssert.AreEqual(before, Place.Snapshot(leftover), "rien n'est effacé, ni par le lien, ni par la jonction");
        Assert.IsTrue(File.Exists(file.Folder));
    }

    [TestMethod]
    public void The_contents_are_counted_without_the_mark_and_without_entering_a_junction()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");
        var outside = Directory.CreateDirectory(Path.Combine(place.Root, "dehors")).FullName;
        File.WriteAllBytes(Path.Combine(outside, "a-ne-pas-compter.bin"), new byte[1000]);
        FileLinks.CreateDirectoryLink(Path.Combine(leftover.Folder, "jonction"), outside);

        var contents = new Leftovers().Measure(leftover);

        Assert.AreEqual(new LeftoverContents(3, 3 + 5 + 7), contents, "deux fiches et un fichier caché");
        Assert.IsNull(new Leftovers(new FailingDisk { WalkFails = true }).Measure(leftover), "un dossier qui ne se parcourt pas : la ligne est omise");
    }

    [TestMethod]
    public void The_purge_removes_everything_inside_links_as_links_then_the_mark_then_the_folder()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");
        var outside = Directory.CreateDirectory(Path.Combine(place.Root, "dehors")).FullName;
        var kept = Path.Combine(outside, "a-garder.md");
        File.WriteAllText(kept, "hors du dossier");
        FileLinks.CreateDirectoryLink(Path.Combine(leftover.Folder, "fiches", "jonction"), outside);
        var broken = Directory.CreateDirectory(Path.Combine(place.Root, "bientot-parti")).FullName;
        FileLinks.CreateDirectoryLink(Path.Combine(leftover.Folder, "cassee"), broken);
        Directory.Delete(broken);
        var erased = new List<string>();
        var disk = new FailingDisk { Failure = path => { erased.Add(path); return null; } };

        var purge = new Leftovers(disk).Purge(leftover);

        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Done), purge);
        Assert.IsFalse(Path.Exists(leftover.Folder), "le dossier est retiré");
        Assert.AreEqual("hors du dossier", File.ReadAllText(kept), "la cible d'une jonction n'est jamais touchée");
        Assert.AreEqual(Path.Combine(leftover.Folder, VaultConversion.MarkFile), erased[^2], "le marqueur juste avant le dossier");
        Assert.AreEqual(leftover.Folder, erased[^1]);
        var directories = erased.IndexOf(Path.Combine(leftover.Folder, "fiches", "Biologie"));
        Assert.IsLessThan(directories, erased.IndexOf(Path.Combine(leftover.Folder, "fiches", "Biologie", "Mitose.md")), "les fichiers avant les dossiers");
        Assert.IsLessThan(erased.IndexOf(Path.Combine(leftover.Folder, "fiches")), directories, "du plus profond au moins profond");
        Assert.IsLessThan(directories, erased.IndexOf(Path.Combine(leftover.Folder, "fiches", "jonction")), "une jonction comme un lien, avant les dossiers");
        Assert.Contains(Path.Combine(leftover.Folder, "cassee"), erased, "une jonction cassée aussi");
    }

    [TestMethod]
    public void A_file_held_by_another_program_stops_the_purge_and_is_named_inside_the_folder()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");
        var held = Path.Combine(leftover.Folder, "fiches", "Biologie", "Mitose.md");

        using (new FileStream(held, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Held, Path.Combine("fiches", "Biologie", "Mitose.md")), new Leftovers().Purge(leftover));
        }

        Assert.IsTrue(File.Exists(held));
        Assert.IsTrue(File.Exists(Path.Combine(leftover.Folder, VaultConversion.MarkFile)), "le marqueur, en dernier, est encore là");
        Assert.AreEqual(LeftoverState.Present, new Leftovers().Check(leftover), "ce qui reste sera encore signalé");
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Done), new Leftovers().Purge(leftover), "le programme fermé, on recommence");
    }

    [TestMethod]
    public void A_read_only_file_is_refused_with_the_message_of_windows()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");
        var locked = Path.Combine(leftover.Folder, "Révolution.md");
        File.SetAttributes(locked, FileAttributes.ReadOnly);
        try
        {
            var purge = new Leftovers().Purge(leftover);

            Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Refused, "Révolution.md", Windows(5)), purge);
            Assert.DoesNotContain(place.Root, purge.Reason!, "jamais un chemin");
            Assert.IsFalse(purge.Reason!.EndsWith('.'), "il se met entre parenthèses");
        }
        finally
        {
            File.SetAttributes(locked, FileAttributes.Normal);
        }
    }

    [TestMethod]
    public void A_mark_that_does_not_open_is_signaled_and_its_purge_says_why()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");
        var mark = Path.Combine(leftover.Folder, VaultConversion.MarkFile);
        File.SetAttributes(mark, FileAttributes.ReadOnly);
        try
        {
            Assert.AreEqual(LeftoverState.Present, new Leftovers().Check(leftover));
            Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Refused, VaultConversion.MarkFile, Windows(5)), new Leftovers().Purge(leftover));
            Assert.IsTrue(File.Exists(Path.Combine(leftover.Folder, "Révolution.md")), "rien n'est effacé");
        }
        finally
        {
            File.SetAttributes(mark, FileAttributes.Normal);
        }
    }

    [TestMethod]
    public void A_folder_that_cannot_be_walked_or_removed_is_named_by_its_own_name()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");

        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Refused, leftover.Name, Windows(1117)), new Leftovers(new FailingDisk { WalkFails = true }).Purge(leftover), "une erreur sans code de Windows");

        var disk = new FailingDisk { Failure = path => path == leftover.Folder ? new IOException("pas vide", DirectoryNotEmpty) : null };
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Refused, leftover.Name, Windows(145)), new Leftovers(disk).Purge(leftover));
        Assert.IsTrue(Directory.Exists(leftover.Folder));
        Assert.IsEmpty(Directory.EnumerateFileSystemEntries(leftover.Folder), "tout le reste est retiré");
    }

    [TestMethod]
    public void Cancelling_stops_between_two_items_and_keeps_what_remains()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");
        using var cancellation = new CancellationTokenSource();
        var erased = 0;
        var disk = new FailingDisk
        {
            Failure = _ =>
            {
                erased++;
                cancellation.Cancel();
                return null;
            },
        };

        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Stopped), new Leftovers(disk).Purge(leftover, cancellation.Token));

        Assert.AreEqual(1, erased, "un seul élément retiré");
        Assert.IsTrue(File.Exists(Path.Combine(leftover.Folder, VaultConversion.MarkFile)), "le marqueur et le dossier restent");

        // Arrêté après le dernier élément : le marqueur reste, et le dossier aussi.
        using var late = new CancellationTokenSource();
        var last = place.Leftover("Petit", files: false);
        File.WriteAllText(Path.Combine(last.Folder, "seul.md"), "1");
        var lastDisk = new FailingDisk { Failure = _ => { late.Cancel(); return null; } };
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Stopped), new Leftovers(lastDisk).Purge(last, late.Token));
        Assert.IsTrue(File.Exists(Path.Combine(last.Folder, VaultConversion.MarkFile)));
    }

    [TestMethod]
    public void A_null_folder_is_refused()
    {
        var leftovers = new Leftovers();

        Assert.ThrowsExactly<ArgumentNullException>(() => leftovers.Check(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => leftovers.Measure(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => leftovers.Purge(null!));
    }

    /// <summary>Le message de Windows pour ce code, tel que le retrait le donne.</summary>
    private static string Windows(int code) => Marshal.GetPInvokeErrorMessage(code).TrimEnd().TrimEnd('.');

    /// <summary>Un dossier jetable, à côté duquel des conversions coupées ont laissé leur dossier temporaire.</summary>
    private sealed class Place : IDisposable
    {
        public string Root { get; } = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "kyfrev-tests", Guid.NewGuid().ToString("N"))).FullName;

        /// <summary>
        /// Le dossier temporaire d'une conversion vers <paramref name="destination"/>, tel qu'une conversion coupée le laisse :
        /// deux fiches dans des dossiers, un fichier caché, et son marqueur que plus personne ne tient. Rend sa note.
        /// </summary>
        public ConversionLeftover Leftover(string destination, bool mark = true, bool files = true)
        {
            var folder = Directory.CreateDirectory(Path.Combine(Root, $".{destination}.conversion-{Random}")).FullName;
            if (files)
            {
                Directory.CreateDirectory(Path.Combine(folder, "fiches", "Biologie"));
                File.WriteAllBytes(Path.Combine(folder, "fiches", "Biologie", "Mitose.md"), new byte[3]);
                File.WriteAllBytes(Path.Combine(folder, "Révolution.md"), new byte[5]);
                var hidden = Path.Combine(folder, ".suivi.json");
                File.WriteAllBytes(hidden, new byte[7]);
                File.SetAttributes(hidden, FileAttributes.Hidden);
            }
            if (mark)
            {
                File.WriteAllBytes(Path.Combine(folder, VaultConversion.MarkFile), []);
            }
            return new ConversionLeftover(folder, Path.Combine(Root, destination), ConversionKind.Decryption, DateTimeOffset.UnixEpoch);
        }

        /// <summary>Ce que contient le dossier noté : chaque chemin, et la taille de chaque fichier.</summary>
        public static List<string> Snapshot(ConversionLeftover leftover) =>
            [.. Directory.EnumerateFileSystemEntries(leftover.Folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).Select(path => $"{path}|{(File.Exists(path) ? new FileInfo(path).Length : -1)}")];

        public void Dispose()
        {
            if (!Directory.Exists(Root))
            {
                return;
            }
            Unlink(new DirectoryInfo(Root));
            Directory.Delete(Root, recursive: true);
        }

        /// <summary>
        /// Retire les liens de <paramref name="folder"/>, sans entrer dedans ni toucher leur cible : un lien qui mène au-dessus de
        /// lui ferait tourner un parcours sans fin, et Windows refuse d'effacer une jonction dont la cible est partie.
        /// </summary>
        private static void Unlink(DirectoryInfo folder)
        {
            foreach (var child in folder.EnumerateDirectories())
            {
                if (child.LinkTarget is null)
                {
                    Unlink(child);
                }
                else
                {
                    child.Delete();
                }
            }
        }
    }
}
