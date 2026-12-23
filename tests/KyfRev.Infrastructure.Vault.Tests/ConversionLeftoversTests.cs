using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using KyfRev.Application.Ports;
using KyfRev.Conversion;
using KyfRev.Infrastructure.Vault.Files;
using KyfRev.Infrastructure.Vault.Tests.Support;
using KyfRev.Tests.Support;
using Leftovers = KyfRev.Conversion.ConversionLeftovers;

namespace KyfRev.Infrastructure.Vault.Tests;

/// <summary>
/// Le dossier temporaire qu'une conversion coupée a laissé (rangée 61), sur un vrai disque : il n'est signalé, mesuré et retiré
/// que s'il est exactement le dossier noté, un dossier et non un lien, au nom d'un dossier temporaire de la destination, sans
/// conversion qui y travaille ni coffre ouvert dedans. Le retrait tient chaque dossier par son handle pendant qu'il le vide,
/// n'entre jamais dans un lien, même posé pendant le retrait, s'arrête au premier élément qui ne s'efface pas et le nomme par
/// son chemin dans le dossier, et retire le marqueur, puis le dossier, en dernier.
/// </summary>
[TestClass]
[SupportedOSPlatform("windows")]
public sealed class ConversionLeftoversTests
{
    private const string Random = "abcdefgh.ijk";

    /// <summary>Le nombre de dossiers les uns dans les autres que le retrait descend au plus.</summary>
    private const int Deepest = 512;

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
    public void A_mark_held_by_a_running_conversion_is_busy_and_holds_back_the_purge()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");
        var leftovers = new Leftovers();
        var before = Place.Snapshot(leftover.Folder);

        // Comme la conversion le tient : lecture et écriture, l'effacement seul partagé.
        using (new FileStream(Path.Combine(leftover.Folder, VaultConversion.MarkFile), FileMode.Open, FileAccess.ReadWrite, FileShare.Delete))
        {
            Assert.AreEqual(LeftoverState.Busy, leftovers.Check(leftover));
            Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Held, VaultConversion.MarkFile), leftovers.Purge(leftover));
        }

        CollectionAssert.AreEqual(before, Place.Snapshot(leftover.Folder), "rien n'est effacé");
    }

    [TestMethod]
    public void A_vault_open_in_the_folder_holds_back_the_purge_before_anything_is_erased()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");
        Directory.CreateDirectory(Path.Combine(leftover.Folder, ".suivi"));
        var leftovers = new Leftovers();

        // Quelqu'un a ouvert le dossier comme un coffre, dans kyfRev : son verrou est tenu.
        using (VaultLock.TryAcquire(leftover.Folder, DateTimeOffset.UnixEpoch, out _) ?? throw new AssertFailedException("verrou du coffre déjà pris"))
        {
            var before = Place.Snapshot(leftover.Folder);

            Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Held, Path.Combine(".suivi", "verrou")), leftovers.Purge(leftover));

            CollectionAssert.AreEqual(before, Place.Snapshot(leftover.Folder), "rien n'est effacé, pas même un fichier");
        }

        using (var mark = new FileStream(Path.Combine(leftover.Folder, VaultConversion.MarkFile), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.IsTrue(mark.CanWrite, "le marqueur est relâché : rien ne le tient plus");
        }
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Done), leftovers.Purge(leftover), "le coffre fermé, on recommence");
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
    public void A_folder_gone_between_its_inspection_and_its_purge_is_to_be_forgotten()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");
        var disk = new FailingDisk { AfterRealPath = path => Directory.Delete(path, recursive: true) };

        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Gone), new Leftovers(disk).Purge(leftover));
    }

    [TestMethod]
    public void A_folder_that_changed_since_the_conversion_is_never_touched()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");
        var before = Place.Snapshot(leftover.Folder);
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

        CollectionAssert.AreEqual(before, Place.Snapshot(leftover.Folder), "rien n'est effacé, ni par le lien, ni par la jonction");
        Assert.IsTrue(File.Exists(file.Folder));
    }

    [TestMethod]
    public void A_folder_swapped_for_a_junction_right_after_its_inspection_is_never_emptied()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");
        var victim = place.Victim();
        var before = Place.Snapshot(victim);
        var swapped = false;
        // Un autre compte, qui peut écrire à côté, remplace le dossier par une jonction entre la vérification et l'effacement.
        var disk = new FailingDisk
        {
            AfterRealPath = path =>
            {
                if (!swapped && string.Equals(path, leftover.Folder, StringComparison.Ordinal))
                {
                    swapped = true;
                    Directory.Move(leftover.Folder, leftover.Folder + "-deplace");
                    FileLinks.CreateDirectoryLink(leftover.Folder, victim);
                }
            },
        };

        var purge = new Leftovers(disk).Purge(leftover);

        Assert.IsTrue(swapped);
        CollectionAssert.AreEqual(before, Place.Snapshot(victim), "la cible de la jonction est intacte");
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Changed), purge, "le dossier tenu n'est plus le dossier noté : rien n'est effacé");
        Assert.IsTrue(File.Exists(Path.Combine(leftover.Folder + "-deplace", "Révolution.md")));
    }

    [TestMethod]
    public void Another_folder_that_took_the_noted_name_is_neither_signaled_nor_erased()
    {
        using var place = new Place();
        var leftover = Identified(place.Leftover("Coffre (en clair)"));
        var moved = leftover.Folder + "-deplace";
        Directory.Move(leftover.Folder, moved);
        // Un dossier de la personne, renommé exactement comme le dossier noté : tout passe, sauf ce qu'il est.
        Directory.Move(place.Victim(), leftover.Folder);
        var before = Place.Snapshot(leftover.Folder);
        var leftovers = new Leftovers();

        Assert.AreEqual(LeftoverState.Changed, leftovers.Check(leftover), "la bande ne le propose pas");
        Assert.IsNull(leftovers.Measure(leftover));
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Changed), leftovers.Purge(leftover));
        CollectionAssert.AreEqual(before, Place.Snapshot(leftover.Folder), "rien n'est effacé");

        Directory.Move(leftover.Folder, Path.Combine(place.Root, "rendu"));
        Directory.Move(moved, leftover.Folder);
        Assert.AreEqual(LeftoverState.Present, leftovers.Check(leftover), "le dossier créé par la conversion, revenu sous son nom, est toujours lui");
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Done), leftovers.Purge(leftover));
        Assert.IsFalse(Path.Exists(leftover.Folder));
    }

    [TestMethod]
    public void A_folder_swapped_for_another_right_after_its_inspection_is_never_emptied()
    {
        using var place = new Place();
        var leftover = Identified(place.Leftover("Coffre (en clair)"));
        var victim = place.Victim();
        var swapped = false;
        List<string> before = [];
        // Entre la vérification et l'ouverture du handle, un vrai dossier, et non un lien, prend le nom du dossier noté.
        var disk = new FailingDisk
        {
            AfterRealPath = path =>
            {
                if (!swapped && string.Equals(path, leftover.Folder, StringComparison.Ordinal))
                {
                    swapped = true;
                    Directory.Move(leftover.Folder, leftover.Folder + "-deplace");
                    Directory.Move(victim, leftover.Folder);
                    before = Place.Snapshot(leftover.Folder);
                }
            },
        };

        var purge = new Leftovers(disk).Purge(leftover);

        Assert.IsTrue(swapped);
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Changed), purge);
        CollectionAssert.AreEqual(before, Place.Snapshot(leftover.Folder), "rien n'est effacé dans le dossier qui a pris sa place");
        Assert.IsTrue(File.Exists(Path.Combine(leftover.Folder + "-deplace", "Révolution.md")));
    }

    [TestMethod]
    public void A_noted_identity_that_no_longer_reads_keeps_the_note_and_erases_nothing()
    {
        using var place = new Place();
        var leftover = Identified(place.Leftover("Coffre (en clair)"));
        var before = Place.Snapshot(leftover.Folder);
        var never = new Leftovers { BeforeIdentifying = () => throw new IOException("sans code de Windows") };
        var reads = 0;
        var once = new Leftovers
        {
            BeforeIdentifying = () =>
            {
                if (++reads == 2)
                {
                    throw new UnauthorizedAccessException("refusé");
                }
            },
        };

        Assert.AreEqual(LeftoverState.Unreachable, never.Check(leftover), "gardé sans rien dire, pour le lancement suivant");
        Assert.IsNull(never.Measure(leftover));
        Assert.AreEqual(LeftoverOutcome.Refused, never.Purge(leftover).Outcome);
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Refused, leftover.Name, Windows(5)), once.Purge(leftover), "lu à la vérification, plus une fois le dossier tenu");
        Assert.AreEqual(2, reads);
        CollectionAssert.AreEqual(before, Place.Snapshot(leftover.Folder), "rien n'est effacé");

        // Sans identifiant noté, rien n'est lu : le chemin et le nom désignent seuls le dossier, comme avant.
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Done), never.Purge(leftover with { Identity = null }));
    }

    [TestMethod]
    public void A_tree_deeper_than_the_limit_is_refused_by_a_short_name_and_one_at_the_limit_is_removed()
    {
        using var place = new Place();
        var reachable = place.Leftover("Coffre chiffré");
        Directory.CreateDirectory(Path.Combine(reachable.Folder, Nested("profond", Deepest)));
        var leftover = place.Leftover("Coffre (en clair)");
        var deepest = Path.Combine(leftover.Folder, Nested("profond", Deepest + 1));
        Directory.CreateDirectory(deepest);
        File.WriteAllText(Path.Combine(deepest, "Atome.md"), "tout au fond");
        var leftovers = new Leftovers();

        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Done), leftovers.Purge(reachable), "à la limite, tout part");
        Assert.AreEqual(new LeftoverContents(4, 3 + 5 + 7 + 12), leftovers.Measure(leftover), "le compte, lui, descend jusqu'au fond");
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Refused, "profond", Windows(206)), leftovers.Purge(leftover), "le premier dossier de la branche, jamais tout le chemin");
        Assert.IsTrue(File.Exists(Path.Combine(deepest, "Atome.md")), "rien n'est effacé plus loin");
        Assert.IsTrue(File.Exists(Path.Combine(leftover.Folder, VaultConversion.MarkFile)));
        Assert.AreEqual(LeftoverState.Present, leftovers.Check(leftover), "ce qui reste sera encore signalé");
    }

    [TestMethod]
    public void A_subfolder_swapped_for_a_junction_during_the_purge_never_leads_outside()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");
        var chemistry = Directory.CreateDirectory(Path.Combine(leftover.Folder, "fiches", "Chimie")).FullName;
        File.WriteAllText(Path.Combine(chemistry, "Atome.md"), "dans le dossier resté");
        Directory.CreateDirectory(Path.Combine(chemistry, "Sous"));
        var victim = place.Victim();
        var before = Place.Snapshot(victim);
        var biology = Path.Combine(leftover.Folder, "fiches", "Biologie");
        var renamed = new List<bool>();
        var swapped = false;
        var leftovers = new Leftovers
        {
            BeforeErasing = path =>
            {
                if (swapped || !string.Equals(path, Path.Combine(biology, "Mitose.md"), StringComparison.Ordinal))
                {
                    return;
                }
                swapped = true;
                // Pendant qu'on vide « fiches\Biologie », un autre compte essaie de remplacer ce dossier, son parent, puis
                // « fiches\Chimie », que le retrait n'a pas encore ouvert, par une jonction vers ailleurs.
                renamed.Add(TryRename(biology));
                renamed.Add(TryRename(Path.GetDirectoryName(biology)!));
                Directory.Move(chemistry, chemistry + "-deplace");
                FileLinks.CreateDirectoryLink(chemistry, victim);
            },
        };

        var purge = leftovers.Purge(leftover);

        Assert.IsTrue(swapped);
        CollectionAssert.AreEqual(before, Place.Snapshot(victim), "rien d'ailleurs n'est effacé, ni un fichier du même nom, ni un arbre");
        Assert.IsTrue(renamed.TrueForAll(done => !done), "un dossier tenu ne se renomme pas, ni son parent");
        Assert.HasCount(2, renamed);
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Refused, "fiches", Windows(145)), purge, "la jonction retirée comme lien ; le dossier déplacé reste, et son parent ne s'efface pas");
        Assert.IsFalse(Path.Exists(chemistry), "la jonction est retirée");
        Assert.IsTrue(File.Exists(Path.Combine(chemistry + "-deplace", "Atome.md")));
    }

    [TestMethod]
    public void A_folder_whose_name_ends_with_a_dot_is_emptied_itself_never_the_junction_beside_it()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");
        var notes = Path.Combine(leftover.Folder, "fiches");
        // Un vrai dossier « d. », que seul un chemin en \\?\ sait écrire : Windows lit « …\d. » comme « …\d ».
        var dotted = Path.Combine(notes, "d.");
        Directory.CreateDirectory(@"\\?\" + dotted);
        File.WriteAllText(@"\\?\" + Path.Combine(dotted, "Atome.md"), "dans le dossier resté");
        var victim = place.Victim();
        var before = Place.Snapshot(victim);
        var linked = false;
        var leftovers = new Leftovers
        {
            BeforeErasing = path =>
            {
                if (linked || !path.StartsWith(notes + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                {
                    return;
                }
                linked = true;
                // « fiches » listé, un autre compte pose à côté de « d. » une jonction « d » vers ailleurs.
                FileLinks.CreateDirectoryLink(Path.Combine(notes, "d"), victim);
            },
        };

        var purge = leftovers.Purge(leftover);

        Assert.IsTrue(linked);
        CollectionAssert.AreEqual(before, Place.Snapshot(victim), "rien d'ailleurs n'est effacé : « d. » est lu et vidé lui-même");
        Assert.IsFalse(Path.Exists(@"\\?\" + dotted), "« d. » est retiré");
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Refused, "fiches", Windows(145)), purge, "la jonction, posée après la liste, reste : « fiches » ne s'efface pas");
    }

    [TestMethod]
    public void A_folder_made_a_mount_point_in_place_once_emptied_never_leads_outside()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");
        var physics = Directory.CreateDirectory(Path.Combine(leftover.Folder, "fiches", "Physique")).FullName;
        File.WriteAllText(Path.Combine(physics, "Atome.md"), "dans le dossier resté");
        File.WriteAllText(Path.Combine(physics, "garder.md"), "dans le dossier resté");
        var victim = place.Victim();
        var before = Place.Snapshot(victim);
        var away = Directory.CreateDirectory(Path.Combine(place.Root, "sortis")).FullName;
        var mounted = false;
        var leftovers = new Leftovers
        {
            BeforeErasing = path =>
            {
                if (mounted || !string.Equals(path, Path.Combine(physics, "Atome.md"), StringComparison.Ordinal))
                {
                    return;
                }
                mounted = true;
                // « Physique » listé et tenu, un autre compte en sort tout ce qu'il contient, puis en fait, sur place, un point
                // de montage vers ailleurs : un dossier tenu sans partage de l'effacement ne se renomme pas, mais cela, si.
                foreach (var file in Directory.GetFiles(physics))
                {
                    File.Move(file, Path.Combine(away, Path.GetFileName(file)));
                }
                FileLinks.SetMountPoint(physics, victim);
            },
        };

        var purge = leftovers.Purge(leftover);

        Assert.IsTrue(mounted);
        CollectionAssert.AreEqual(before, Place.Snapshot(victim), "les noms listés ne s'effacent jamais à travers le point de montage");
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Refused, Path.Combine("fiches", "Physique", "Atome.md"), Windows(1921)), purge, "Windows refuse d'ouvrir un nom par le handle d'un dossier devenu point de montage : le retrait s'arrête là");
        Assert.HasCount(2, Directory.GetFiles(away));

        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Done), new Leftovers().Purge(leftover), "on recommence : le point de montage est retiré comme lien");
        CollectionAssert.AreEqual(before, Place.Snapshot(victim), "et sa cible est intacte");
    }

    [TestMethod]
    public void A_folder_on_a_substituted_drive_or_with_long_paths_inside_is_removed()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");
        var deep = Path.Combine(leftover.Folder, "fiches", new string('a', 100), new string('b', 100), new string('c', 100));
        Directory.CreateDirectory(deep);
        File.WriteAllText(Path.Combine(deep, "Profonde.md"), "au-delà de 260 caractères");
        var leftovers = new Leftovers();

        Assert.IsGreaterThan(260, deep.Length);
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Done), leftovers.Purge(leftover));
        Assert.IsFalse(Path.Exists(leftover.Folder));

        // Par un lecteur substitué, Windows rend le chemin de sa cible : le dossier est quand même celui noté.
        using var drive = FileLinks.Subst(place.Root) ?? throw new AssertInconclusiveException("Aucune lettre de lecteur n'est libre.");
        var substituted = place.Leftover("Coffre chiffré");
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Done), leftovers.Purge(substituted with { Folder = Path.Combine(drive.Root, substituted.Name), Destination = Path.Combine(drive.Root, "Coffre chiffré") }));
        Assert.IsFalse(Path.Exists(substituted.Folder));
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
        var brokenLink = Path.Combine(leftover.Folder, "cassee");
        FileLinks.CreateDirectoryLink(brokenLink, broken);
        Directory.Delete(broken);
        var erased = new List<string>();
        var stillThere = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var leftovers = new Leftovers
        {
            BeforeErasing = path =>
            {
                // Ce que contient encore le dossier, juste avant d'effacer chaque élément : l'effacement d'avant a bien eu lieu.
                stillThere[path] = [.. Directory.EnumerateFileSystemEntries(leftover.Folder).Select(entry => Path.GetFileName(entry)).Order(StringComparer.Ordinal)];
                erased.Add(path);
            },
        };

        var purge = leftovers.Purge(leftover);

        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Done), purge);
        Assert.IsFalse(Path.Exists(leftover.Folder), "le dossier est retiré");
        Assert.AreEqual("hors du dossier", File.ReadAllText(kept), "la cible d'une jonction n'est jamais touchée");
        var mark = Path.Combine(leftover.Folder, VaultConversion.MarkFile);
        Assert.AreEqual(mark, erased[^2], "le marqueur juste avant le dossier");
        Assert.AreEqual(leftover.Folder, erased[^1]);
        CollectionAssert.AreEqual(new[] { VaultConversion.MarkFile }, stillThere[mark], "tout le reste est parti avant le marqueur, la jonction cassée comprise");
        var brokenAt = erased.IndexOf(brokenLink);
        Assert.IsGreaterThanOrEqualTo(0, brokenAt, "la jonction cassée est retirée par son propre effacement");
        CollectionAssert.DoesNotContain(stillThere[erased[brokenAt + 1]], "cassee", "et elle est partie aussitôt, sans attendre le dossier");
        var directories = erased.IndexOf(Path.Combine(leftover.Folder, "fiches", "Biologie"));
        Assert.IsLessThan(directories, erased.IndexOf(Path.Combine(leftover.Folder, "fiches", "Biologie", "Mitose.md")), "les fichiers avant leur dossier");
        Assert.IsLessThan(erased.IndexOf(Path.Combine(leftover.Folder, "fiches")), directories, "du plus profond au moins profond");
        Assert.IsLessThan(directories, erased.IndexOf(Path.Combine(leftover.Folder, "fiches", "jonction")), "une jonction comme un lien, avant les dossiers");
    }

    [TestMethod]
    public void What_goes_away_during_the_purge_is_passed()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");
        var notes = Path.Combine(leftover.Folder, "fiches");
        var empty = Directory.CreateDirectory(Path.Combine(leftover.Folder, "vide")).FullName;
        var leftovers = new Leftovers
        {
            BeforeErasing = path =>
            {
                // Un autre programme retire un dossier juste avant qu'il soit ouvert, puis un autre juste avant qu'il s'efface.
                if (path.EndsWith(".suivi.json", StringComparison.Ordinal))
                {
                    Directory.Delete(notes, recursive: true);
                }
                else if (string.Equals(path, empty, StringComparison.Ordinal))
                {
                    Directory.Delete(empty);
                }
            },
        };

        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Done), leftovers.Purge(leftover));
        Assert.IsFalse(Path.Exists(leftover.Folder));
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
    public void A_folder_that_does_not_open_is_refused_and_named_by_its_path_inside()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");
        var biology = Path.Combine(leftover.Folder, "fiches", "Biologie");

        using (Deny(leftover.Folder))
        {
            Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Refused, leftover.Name, Windows(5)), new Leftovers().Purge(leftover), "le dossier lui-même");
        }
        Assert.IsTrue(File.Exists(Path.Combine(leftover.Folder, "Révolution.md")), "rien n'est effacé");

        using (Deny(biology))
        {
            Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Refused, Path.Combine("fiches", "Biologie"), Windows(5)), new Leftovers().Purge(leftover), "un dossier dedans");
        }
        Assert.IsTrue(File.Exists(Path.Combine(biology, "Mitose.md")));
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Done), new Leftovers().Purge(leftover), "les droits rendus, on recommence");
    }

    [TestMethod]
    public void An_item_that_does_not_erase_is_named_and_the_folder_by_its_own_name()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");

        var silent = new Leftovers { BeforeErasing = _ => throw new IOException("sans code de Windows") };
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Refused, ".suivi.json", Windows(1117)), silent.Purge(leftover), "une erreur sans code de Windows");

        // Un fichier arrive dans le dossier juste avant qu'il s'efface : il n'est pas vide.
        var late = new Leftovers
        {
            BeforeErasing = path =>
            {
                if (string.Equals(path, leftover.Folder, StringComparison.Ordinal))
                {
                    File.WriteAllText(Path.Combine(path, "arrivé.md"), "tard");
                }
            },
        };
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Refused, leftover.Name, Windows(145)), late.Purge(leftover));
        Assert.IsTrue(Directory.Exists(leftover.Folder));
        Assert.AreEqual("arrivé.md", Path.GetFileName(Directory.EnumerateFileSystemEntries(leftover.Folder).Single()), "tout le reste est retiré");
    }

    [TestMethod]
    public void Cancelling_stops_between_two_items_and_keeps_what_remains()
    {
        using var place = new Place();
        var leftover = place.Leftover("Coffre (en clair)");
        using var cancellation = new CancellationTokenSource();
        var erased = 0;
        var leftovers = new Leftovers
        {
            BeforeErasing = _ =>
            {
                erased++;
                cancellation.Cancel();
            },
        };

        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Stopped), leftovers.Purge(leftover, cancellation.Token));

        Assert.AreEqual(1, erased, "un seul élément retiré");
        Assert.IsTrue(File.Exists(Path.Combine(leftover.Folder, VaultConversion.MarkFile)), "le marqueur et le dossier restent");

        // Arrêté après le dernier élément : le marqueur reste, et le dossier aussi.
        using var late = new CancellationTokenSource();
        var last = place.Leftover("Petit", files: false);
        File.WriteAllText(Path.Combine(last.Folder, "seul.md"), "1");
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Stopped), new Leftovers { BeforeErasing = _ => late.Cancel() }.Purge(last, late.Token));
        Assert.IsTrue(File.Exists(Path.Combine(last.Folder, VaultConversion.MarkFile)));
        Assert.IsFalse(File.Exists(Path.Combine(last.Folder, "seul.md")));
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

    /// <summary>La note, avec l'identifiant du dossier tel qu'il est maintenant, comme la conversion le lit à la création.</summary>
    private static ConversionLeftover Identified(ConversionLeftover leftover)
    {
        var identity = HeldFolders.TryIdentity(leftover.Folder);
        Assert.IsNotNull(identity, "le disque des essais donne un identifiant");
        return leftover with { Identity = identity };
    }

    /// <summary><paramref name="depth"/> dossiers les uns dans les autres, le premier nommé <paramref name="first"/>.</summary>
    private static string Nested(string first, int depth) => Path.Combine([first, .. Enumerable.Repeat("d", depth - 1)]);

    /// <summary>Renomme le dossier, puis le remet : faux si Windows refuse.</summary>
    private static bool TryRename(string folder)
    {
        try
        {
            Directory.Move(folder, folder + "-renomme");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
        Directory.Move(folder + "-renomme", folder);
        return true;
    }

    /// <summary>Interdit à ce compte de lister le dossier, jusqu'à la libération (par <c>icacls</c>, comme un droit retiré).</summary>
    private static Denial Deny(string folder)
    {
        var account = $@"{Environment.UserDomainName}\{Environment.UserName}";
        Icacls($"\"{folder}\" /deny \"{account}:(RD)\"");
        return new Denial(() => Icacls($"\"{folder}\" /remove:d \"{account}\""));
    }

    private static void Icacls(string arguments)
    {
        using var icacls = Process.Start(new ProcessStartInfo("icacls.exe", arguments) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true })!;
        icacls.StandardOutput.ReadToEnd();
        icacls.StandardError.ReadToEnd();
        icacls.WaitForExit();
        Assert.AreEqual(0, icacls.ExitCode, $"icacls {arguments}");
    }

    /// <summary>Un droit retiré, rendu à la libération.</summary>
    private sealed class Denial(Action restore) : IDisposable
    {
        public void Dispose() => restore();
    }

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

        /// <summary>
        /// Un dossier d'ailleurs, que le retrait ne doit jamais toucher : un fichier au nom d'une fiche du dossier resté, un
        /// arbre au nom d'un de ses dossiers, et d'autres fichiers.
        /// </summary>
        public string Victim()
        {
            var victim = Directory.CreateDirectory(Path.Combine(Root, "ailleurs-precieux")).FullName;
            File.WriteAllText(Path.Combine(victim, "Atome.md"), "précieux");
            File.WriteAllText(Path.Combine(victim, "Révolution.md"), "précieux");
            Directory.CreateDirectory(Path.Combine(victim, "Sous", "2026"));
            File.WriteAllText(Path.Combine(victim, "Sous", "2026", "rapport.md"), "précieux");
            File.WriteAllText(Path.Combine(victim, "garder.md"), "précieux");
            return victim;
        }

        /// <summary>Ce que contient le dossier : chaque chemin, et la taille de chaque fichier.</summary>
        public static List<string> Snapshot(string folder) =>
            [.. Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).Select(path => $"{path}|{(File.Exists(path) ? new FileInfo(path).Length : -1)}")];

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
