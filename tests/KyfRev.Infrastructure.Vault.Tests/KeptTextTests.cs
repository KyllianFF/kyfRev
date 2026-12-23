using System.Text;
using KyfRev.Conversion;
using KyfRev.Domain.Calendar;
using KyfRev.Infrastructure.Vault.Backups;
using KyfRev.Infrastructure.Vault.Format;
using KyfRev.Infrastructure.Vault.Sheets;
using KyfRev.Infrastructure.Vault.Tests.Support;

namespace KyfRev.Infrastructure.Vault.Tests;

/// <summary>
/// Rangée 60, lot 3 : le texte d'une fiche qui n'a pas pu être enregistré, gardé à part dans le coffre, puis rendu. Chaque cas du
/// retour, dans un coffre en clair et dans un coffre chiffré.
/// </summary>
public abstract class KeptTextTests(StorageKind storage)
{
    // Le corps d'une fiche commence par la ligne vide qui suit son en-tête.
    private const string Old = "\nLe texte d'avant.\n";
    private const string Mine = "\nLe texte d'avant, et ma suite : ornithorynque.\n";
    private const string Elsewhere = "\nUn texte venu d'ailleurs.\n";
    private const string SheetFile = "fiches/Biologie/Mitose.md";

    private static readonly DateTimeOffset Noon = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
    private static readonly Moment Now = At(0);
    private static readonly Moment Later = At(60);

    private static Moment At(int minutes) => new(DateOnly.FromDateTime(Noon.AddMinutes(minutes).DateTime), Noon.AddMinutes(minutes));

    private static string KeptFile(string id) => $".suivi/en-attente/{id}.json";

    private static string BodyOf(VaultSession vault, string id) => BodyOf(vault.ReadSheet(id));

    private static string BodyOf(SheetContent content) => content.Text[FrontMatter.Split(content.Text).BodyStart..];

    /// <summary>Ce que l'écriture reprend, en ouvrant la fiche.</summary>
    private static KyfRev.Application.Model.KeptText? KeptOf(VaultSession vault, string id) => vault.KeptOf(id, vault.ReadSheet(id));

    private static List<string> History(VaultSession vault, string id) => [.. vault.Versions(id).Select(version => vault.ReadVersion(id, version.Name))];

    /// <summary>Un coffre, sa fiche « Mitose » et, gardé à part, un texte qui n'a pas pu y aller ; puis kyfRev fermé.</summary>
    private (TemporaryVault Folder, string Id) Left(Action<TemporaryVault>? meanwhile = null)
    {
        var folder = TemporaryVault.Empty(storage);
        string id;
        using (var vault = folder.Initialize(Now))
        {
            id = vault.CreateSheet("Biologie", "Mitose", Old[1..], Now);
            vault.KeepApart(id, Mine, vault.ReadSheet(id).Fingerprint, Now);
        }
        Assert.IsTrue(folder.FileExists(KeptFile(id)));
        meanwhile?.Invoke(folder);
        return (folder, id);
    }

    /// <summary>La fiche écrite par un autre programme, son en-tête gardé.</summary>
    private static void Change(TemporaryVault folder, string body) =>
        folder.Write(SheetFile, folder.ReadText(SheetFile).Replace(Old, body, StringComparison.Ordinal));

    [TestMethod]
    public void A_sheet_that_has_not_changed_receives_its_text_and_the_former_one_goes_to_its_versions()
    {
        var (folder, id) = Left();
        using var _ = folder;
        using var vault = folder.Open(Later);
        Assert.IsEmpty(vault.Health.Unreadable, "une copie lisible ne se signale pas");

        var back = vault.ReturnKept(Later);

        Assert.AreEqual("Mitose", back.Saved.Single());
        Assert.IsEmpty(back.ToChoose);
        Assert.AreEqual(Mine, BodyOf(vault, id));
        CollectionAssert.AreEqual(new[] { Old }, History(vault, id));
        Assert.IsFalse(folder.FileExists(KeptFile(id)), "la copie est effacée");
        Assert.IsEmpty(vault.ReturnKept(Later).Saved, "une seule fois");
    }

    [TestMethod]
    public void A_sheet_that_already_holds_the_text_loses_its_copy_without_a_word()
    {
        var (folder, id) = Left(folder => Change(folder, Mine));
        using var _ = folder;
        using var vault = folder.Open(Later);
        Assert.IsEmpty(vault.KeptToChoose(), "rien n'attend");

        var back = vault.ReturnKept(Later);

        Assert.IsEmpty(back.Saved);
        Assert.IsEmpty(back.ToChoose);
        Assert.IsFalse(folder.FileExists(KeptFile(id)));
        Assert.IsEmpty(vault.Versions(id));
    }

    [TestMethod]
    public void A_sheet_changed_since_keeps_its_text_and_the_copy_waits_for_the_choice()
    {
        var (folder, id) = Left(folder => Change(folder, Elsewhere));
        using var _ = folder;
        using var vault = folder.Open(Later);

        var kept = vault.ReturnKept(Later).ToChoose.Single();

        Assert.AreEqual((id, "Mitose", Mine, Now.Instant, true), (kept.SheetId, kept.Title, kept.Body, kept.At, kept.SheetChanged));
        Assert.AreEqual(Elsewhere, BodyOf(vault, id));
        Assert.IsTrue(folder.FileExists(KeptFile(id)));
        Assert.AreEqual(kept, vault.KeptToChoose().Single());
        Assert.AreEqual(kept, KeptOf(vault, id), "l'écriture la reprend");
        Assert.AreNotEqual(kept.Fingerprint, vault.ReadSheet(id).Fingerprint);
    }

    [TestMethod]
    public void A_sheet_renamed_or_moved_is_found_by_its_identifier()
    {
        var (folder, id) = Left(folder => folder.Move(SheetFile, "fiches/Ailleurs/Division.md"));
        using var _ = folder;
        using var vault = folder.Open(Later);

        Assert.HasCount(1, vault.ReturnKept(Later).Saved);
        Assert.AreEqual(Mine, BodyOf(vault, id));
        Assert.IsTrue(folder.FileExists("fiches/Ailleurs/Division.md"));
    }

    [TestMethod]
    public void A_sheet_in_the_trash_keeps_its_copy_in_silence_until_it_comes_back()
    {
        var (folder, id) = Left();
        using var _ = folder;
        using (var vault = folder.Open(Later))
        {
            vault.TrashSheet(id, Later);
            var back = vault.ReturnKept(Later);
            Assert.IsEmpty(back.Saved);
            Assert.IsEmpty(back.ToChoose);
            Assert.IsEmpty(vault.KeptToChoose());
            Assert.IsTrue(folder.FileExists(KeptFile(id)));
            vault.RestoreSheet(id, Later);
        }
        using (var vault = folder.Open(Later))
        {
            Assert.HasCount(1, vault.ReturnKept(Later).Saved, "restaurée, elle le reçoit");
            Assert.AreEqual(Mine, BodyOf(vault, id));
        }
    }

    [TestMethod]
    public void A_sheet_erased_for_good_takes_its_copy_with_it()
    {
        var (folder, id) = Left();
        using var _ = folder;
        using var vault = folder.Open(Later);
        vault.TrashSheet(id, Later);

        vault.PurgeSheet(id);

        Assert.IsFalse(folder.FileExists(KeptFile(id)));
    }

    [TestMethod]
    public void A_missing_sheet_keeps_its_copy_and_nothing_is_said()
    {
        var (folder, id) = Left(folder => folder.Delete(SheetFile));
        using var _ = folder;
        using var vault = folder.Open(Later);

        var back = vault.ReturnKept(Later);

        Assert.IsEmpty(back.Saved);
        Assert.IsEmpty(back.ToChoose);
        Assert.IsTrue(folder.FileExists(KeptFile(id)));
    }

    [TestMethod]
    public void A_sheet_still_held_keeps_its_copy_and_does_not_stop_the_others()
    {
        using var folder = TemporaryVault.Empty(storage);
        string held;
        string free;
        using (var vault = folder.Initialize(Now))
        {
            held = vault.CreateSheet("Biologie", "Mitose", Old[1..], Now);
            free = vault.CreateSheet("Biologie", "Méiose", Old[1..], Now);
            vault.KeepApart(held, Mine, vault.ReadSheet(held).Fingerprint, At(1));
            vault.KeepApart(free, Mine, vault.ReadSheet(free).Fingerprint, Now);
        }
        using (var vault = folder.Open(Later))
        {
            // Un coffre chiffré écrit un nouvel objet : seule la lecture refusée l'y retient.
            using (folder.Hold(SheetFile, storage == StorageKind.Disk ? FileShare.Read : FileShare.None))
            {
                var back = vault.ReturnKept(Later);
                Assert.AreEqual("Méiose", back.Saved.Single());
                Assert.IsFalse(back.ToChoose.Single().SheetChanged, "tenue, pas changée");
                Assert.AreEqual("Mitose", vault.KeptToChoose().Single().Title);
            }
            Assert.AreEqual(Mine, BodyOf(vault, free));
            Assert.AreEqual(Mine, KeptOf(vault, held)?.Body, "rendue, l'écriture reprend le texte");
        }
        using (var vault = folder.Open(Later))
        {
            Assert.AreEqual("Mitose", vault.ReturnKept(Later).Saved.Single(), "ou la prochaine ouverture");
        }
    }

    [TestMethod]
    public void A_damaged_copy_is_listed_by_health_and_never_erased_nor_replaced()
    {
        var (folder, id) = Left();
        using var _ = folder;
        const string damaged = "{ \"format\": 1, \"fiche\": ";
        folder.Write(KeptFile(id), damaged);
        var other = "f_" + new string('Z', 26);
        folder.Write(KeptFile(other), Encoding.UTF8.GetString(new KeptTextFile(1, id, "sha256:aa", Noon, Mine, UnknownProperties.None).Write()));
        folder.Write(".suivi/en-attente/note.txt", "rien");
        using var vault = folder.Open(Later);

        CollectionAssert.AreEquivalent(new[] { KeptFile(id), KeptFile(other) }, vault.Health.Unreadable.Select(file => file.Path).ToArray());
        Assert.IsEmpty(vault.ReturnKept(Later).ToChoose);
        Assert.IsNull(KeptOf(vault, id));
        Assert.ThrowsExactly<VaultException>(() => vault.KeepApart(id, Mine, "sha256:bb", Later), "elle ne cède pas sa place");
        Assert.ThrowsExactly<VaultException>(() => vault.ForgetKept(id));
        Assert.AreEqual(damaged, folder.ReadText(KeptFile(id)));
    }

    [TestMethod]
    public void In_read_only_nothing_is_touched_nor_said()
    {
        var (folder, id) = Left();
        using var _ = folder;
        using var vault = VaultSession.Open(folder.Root, Later, storage: folder.Storage, readOnly: true);

        Assert.IsEmpty(vault.ReturnKept(Later).Saved);
        Assert.IsEmpty(vault.KeptToChoose());
        Assert.IsNull(KeptOf(vault, id));
        Assert.AreEqual(Old, BodyOf(vault, id));
        Assert.IsTrue(folder.FileExists(KeptFile(id)));
    }

    [TestMethod]
    public void A_conflict_copy_of_the_synchronisation_shows_in_health_and_is_not_taken_for_a_text()
    {
        var (folder, id) = Left();
        using var _ = folder;
        var copy = $".suivi/en-attente/{id} (copie en conflit du 2026-12-17 12-00-00).json";
        folder.Copy(KeptFile(id), copy);
        using var vault = folder.Open(Later);

        Assert.HasCount(1, vault.ReturnKept(Later).Saved);
        CollectionAssert.Contains(vault.ConflictCopyPaths().ToArray(), copy);
        Assert.IsTrue(folder.FileExists(copy));
        Assert.IsEmpty(vault.Health.Unreadable);
    }

    [TestMethod]
    public void A_text_set_aside_goes_to_the_versions_and_does_not_come_back()
    {
        var (folder, id) = Left();
        using var _ = folder;
        using (var vault = folder.Open(Later))
        {
            Assert.IsNotNull(KeptOf(vault, id));
            vault.SetKeptAside(id, Mine, Later);
            CollectionAssert.AreEqual(new[] { Mine }, History(vault, id));
            Assert.IsFalse(folder.FileExists(KeptFile(id)));
        }
        using (var vault = folder.Open(Later))
        {
            Assert.IsEmpty(vault.ReturnKept(Later).Saved);
            Assert.AreEqual(Old, BodyOf(vault, id));
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void A_text_let_go_whose_copy_cannot_be_erased_does_not_come_back_either(bool aside)
    {
        var (folder, id) = Left();
        using var _ = folder;
        var copy = folder.ReadBytes(KeptFile(id));
        using (var vault = folder.Open(Later))
        {
            Assert.IsNotNull(KeptOf(vault, id));
            // Un antivirus lit la copie : elle ne s'efface pas.
            using (folder.Hold(KeptFile(id), FileShare.Read))
            {
                if (aside)
                {
                    vault.SetKeptAside(id, Mine, Later);
                }
                else
                {
                    // L'écriture en a repris le texte.
                    vault.ForgetKept(id, Mine);
                    vault.ForgetKept(id, Mine);
                }
            }
        }
        if (!folder.FileExists(KeptFile(id)))
        {
            Assert.AreEqual(StorageKind.Encrypted, storage, "l'index d'un coffre chiffré l'a déjà quittée");
            folder.WriteBytes(KeptFile(id), copy);
            if (!aside)
            {
                return;
            }
        }
        using (var vault = folder.Open(Later))
        {
            CollectionAssert.AreEqual(new[] { Mine }, History(vault, id), "dans l'historique, une fois");
            Assert.IsEmpty(vault.KeptToChoose());
            var back = vault.ReturnKept(Later);
            Assert.IsEmpty(back.Saved);
            Assert.IsEmpty(back.ToChoose);
            Assert.AreEqual(Old, BodyOf(vault, id), "un texte écarté ne remplace jamais celui de la fiche");
            Assert.IsFalse(folder.FileExists(KeptFile(id)), "et la copie s'en va");
        }
    }

    [TestMethod]
    public void A_copy_this_session_has_not_read_is_neither_erased_nor_lost()
    {
        var (folder, id) = Left();
        using var _ = folder;
        using var vault = folder.Open(Later);

        vault.ForgetKept(id);
        Assert.IsTrue(folder.FileExists(KeptFile(id)), "elle peut venir d'un autre poste");
        vault.KeepApart(id, "\nUn autre texte.\n", vault.ReadSheet(id).Fingerprint, Later);

        CollectionAssert.AreEqual(new[] { Mine }, History(vault, id), "remplacée, son texte est dans les versions");
        Assert.AreEqual("\nUn autre texte.\n", vault.KeptToChoose().Single().Body);
        vault.KeepApart(id, "Encore un autre.\n", vault.ReadSheet(id).Fingerprint, Later);
        Assert.HasCount(1, vault.Versions(id), "la sienne se remplace sans rien y ajouter");
        vault.ForgetKept(id);
        Assert.IsFalse(folder.FileExists(KeptFile(id)));
        vault.ForgetKept(id);
    }

    [TestMethod]
    public void A_copy_only_shown_is_not_known_and_goes_to_the_versions_before_another_takes_its_place()
    {
        var (folder, id) = Left();
        using var _ = folder;
        using var vault = folder.Open(Later);

        // La fiche s'est ouverte en lecture : personne n'a repris ce texte.
        Assert.IsNotNull(KeptOf(vault, id));
        vault.KeepApart(id, "\nUn autre texte.\n", vault.ReadSheet(id).Fingerprint, Later);

        CollectionAssert.AreEqual(new[] { Mine }, History(vault, id));
    }

    /// <summary>Gardé ne vaut que pour ce que l'ouverture suivante saura rendre : ce texte, cette empreinte, et sa fiche à sa place.</summary>
    [TestMethod]
    public void A_text_is_held_only_if_the_next_launch_can_give_it_back()
    {
        var (folder, id) = Left();
        using var _ = folder;
        using var vault = folder.Open(Later);
        var from = vault.ReadSheet(id).Fingerprint;
        var sheet = folder.ReadText(SheetFile);

        Assert.IsTrue(vault.HoldsKept(id, Mine, from));
        Assert.IsFalse(vault.HoldsKept(id, Mine + "Encore.", from), "un autre texte");
        Assert.IsFalse(vault.HoldsKept(id, Mine, "sha256:aa"), "parti d'une autre version de la fiche");
        using (folder.Hold(SheetFile))
        {
            Assert.IsTrue(vault.HoldsKept(id, Mine, from), "tenue au point de ne pas se lire, elle est là");
        }
        folder.Write(SheetFile, "Un fichier sans en-tête.\n");
        Assert.IsFalse(vault.HoldsKept(id, Mine, from), "ce n'est plus elle");
        folder.Delete(SheetFile);
        Assert.IsFalse(vault.HoldsKept(id, Mine, from), "elle a disparu");
        folder.Write(SheetFile, sheet);
        Assert.IsTrue(vault.HoldsKept(id, Mine, from));
        folder.Delete(KeptFile(id));
        Assert.IsFalse(vault.HoldsKept(id, Mine, from), "la copie aussi");
    }

    [TestMethod]
    public void A_sheet_held_at_each_launch_costs_neither_a_pause_nor_a_version()
    {
        var (folder, id) = Left();
        using var _ = folder;
        // Tenue sans un mot : elle se lit, et ne se remplace pas.
        using (folder.Hold(SheetFile, FileShare.Read))
        {
            for (var launch = 0; launch < 3; launch++)
            {
                using var vault = folder.Open(Later);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Assert.HasCount(1, vault.ReturnKept(Later).ToChoose);
                Assert.IsLessThan(600, watch.ElapsedMilliseconds, "un essai, sans les pauses d'un enregistrement");
                Assert.IsEmpty(vault.Versions(id));
            }
        }
        using var free = folder.Open(Later);
        Assert.HasCount(1, free.ReturnKept(Later).Saved);
        CollectionAssert.AreEqual(new[] { Old }, History(free, id));
    }

    [TestMethod]
    public void The_former_text_is_not_added_to_the_versions_when_the_last_one_already_holds_it()
    {
        var (folder, id) = Left();
        using var _ = folder;
        using var vault = folder.Open(Later);
        vault.KeepAsVersion(id, Old, Later);

        Assert.HasCount(1, vault.ReturnKept(Later).Saved);

        Assert.AreEqual(Mine, BodyOf(vault, id));
        CollectionAssert.AreEqual(new[] { Old }, History(vault, id));
    }

    /// <summary>Ce qu'un autre outil, ou quelqu'un, a pu écrire là : la copie est illisible, et rien d'autre n'en souffre.</summary>
    [TestMethod]
    [DataRow("\"texte\": \"a\", \"texte\": \"b\"")]
    [DataRow("\"texte\": \"a\", \"plus\": 1, \"plus\": 2")]
    [DataRow("\"texte\": \"\\ud800\"")]
    [DataRow("\"texte\": \"a\", \"\\ud800\": 1")]
    public void A_hostile_copy_is_only_unreadable(string end)
    {
        var (folder, id) = Left();
        using var _ = folder;
        var hostile = $"{{ \"format\": 1, \"fiche\": \"{id}\", \"depart\": \"sha256:aa\", \"le\": \"2026-12-17T12:00:00Z\", {end} }}";
        folder.Write(KeptFile(id), hostile);

        using var vault = folder.Open(Later);

        Assert.AreEqual(KeptFile(id), vault.Health.Unreadable.Single().Path);
        Assert.IsEmpty(vault.ReturnKept(Later).ToChoose);
        Assert.IsNull(KeptOf(vault, id));
        Assert.AreEqual(Old, BodyOf(vault, id));
        Assert.AreEqual(hostile, folder.ReadText(KeptFile(id)));
    }

    [TestMethod]
    public void A_copy_too_large_is_not_read_and_health_says_so()
    {
        var (folder, id) = Left();
        using var _ = folder;
        folder.WriteZeros(KeptFile(id), (50 * 1024 * 1024) + 1);

        using var vault = folder.Open(Later);

        var unreadable = vault.Health.Unreadable.Single();
        Assert.AreEqual((KeptFile(id), "plus de 50 Mo"), (unreadable.Path, unreadable.Message));
        Assert.IsEmpty(vault.ReturnKept(Later).ToChoose);
        Assert.IsNull(KeptOf(vault, id));
        Assert.ThrowsExactly<VaultException>(() => vault.KeepApart(id, Mine, "sha256:bb", Later));
    }

    [TestMethod]
    public void A_copy_that_cannot_be_erased_leaves_the_sheet_whole_in_the_trash()
    {
        var (folder, id) = Left();
        using var _ = folder;
        using var vault = folder.Open(Later);
        vault.TrashSheet(id, Later);
        var before = folder.VaultFiles();

        // Un coffre chiffré quitte la copie quand même : son objet, tenu, n'est plus au coffre.
        using (folder.Hold(KeptFile(id), FileShare.Read))
        {
            Assert.ThrowsExactly<VaultException>(() => vault.PurgeSheet(id));
        }

        if (storage == StorageKind.Disk)
        {
            CollectionAssert.AreEqual(before, folder.VaultFiles());
            Assert.HasCount(1, vault.TrashedSheets());
            vault.PurgeSheet(id);
        }
        Assert.IsEmpty(vault.TrashedSheets());
        Assert.IsFalse(folder.VaultFiles().Any(file => file.Contains(id, StringComparison.Ordinal)));
    }

    [TestMethod]
    public void A_sheet_erased_for_good_takes_the_conflict_copies_of_its_text_and_no_other()
    {
        var (folder, id) = Left();
        using var _ = folder;
        const string other = "f_01M69JFV2A3WD8KH55EHWC1G7N";
        string[] mine =
        [
            $".suivi/en-attente/{id} (copie en conflit de PORTABLE 2026-12-17).json",
            $".suivi/en-attente/{id}.sync-conflict-20261217-120000-ABCDEFG.json",
            $".suivi/en-attente/{id}-PORTABLE.json",
        ];
        var theirs = $".suivi/en-attente/{other}-PORTABLE.json";
        foreach (var copy in mine.Append(theirs))
        {
            folder.Copy(KeptFile(id), copy);
        }
        using var vault = folder.Open(Later);
        vault.TrashSheet(id, Later);

        vault.PurgeSheet(id);

        Assert.IsFalse(folder.FileExists(KeptFile(id)));
        CollectionAssert.AreEqual(Array.Empty<string>(), mine.Where(folder.FileExists).ToArray());
        Assert.IsTrue(folder.FileExists(theirs));
    }

    [TestMethod]
    public void When_the_history_cannot_be_read_the_text_still_waits()
    {
        var (folder, id) = Left();
        using var _ = folder;
        using var vault = folder.Open(Later);
        vault.KeepAsVersion(id, Mine, Later);
        Assert.IsEmpty(vault.KeptToChoose(), "dans l'historique depuis : écarté");

        using (folder.Hold($".suivi/versions/{id}/{vault.Versions(id).Single().Name}", FileShare.None))
        {
            Assert.AreEqual(Mine, vault.KeptToChoose().Single().Body, "dans le doute, il ne disparaît pas");
        }
    }

    [TestMethod]
    public void A_copy_that_can_be_neither_erased_nor_set_aside_does_not_stop_the_opening()
    {
        var (folder, id) = Left(folder => Change(folder, Mine));
        using var _ = folder;
        folder.Write($".suivi/versions/{id}", "un fichier à la place du dossier");
        using var vault = folder.Open(Later);

        using (folder.Hold(KeptFile(id), FileShare.Read))
        {
            var back = vault.ReturnKept(Later);
            Assert.IsEmpty(back.Saved);
            Assert.IsEmpty(back.ToChoose, "la fiche porte déjà ce texte : rien n'attend");
        }

        Assert.AreEqual(Mine, BodyOf(vault, id));
        Assert.IsEmpty(vault.KeptToChoose());
    }

    [TestMethod]
    public void A_backup_brings_the_copy_back_and_the_restored_vault_gives_the_text()
    {
        var (folder, id) = Left();
        using var _ = folder;
        using var outside = TemporaryVault.Empty();
        string backup;
        using (var vault = folder.Open(Later))
        {
            backup = vault.Backup(outside.PathOf("sauvegardes"), Later.Instant.UtcDateTime).Path;
        }

        var restored = VaultBackups.Restore(backup, outside.PathOf("restaurations"), Later.Day);

        using var encrypted = storage == StorageKind.Encrypted ? TemporaryVault.OpenEncrypted(restored) : null;
        using var reopened = VaultSession.Open(restored, Later, storage: encrypted);
        Assert.AreEqual("Mitose", reopened.ReturnKept(Later).Saved.Single());
        Assert.AreEqual(Mine, BodyOf(reopened, id));
    }

    [TestMethod]
    public void On_the_disk_the_text_is_only_in_its_copy_and_never_in_clear_in_an_encrypted_vault()
    {
        var (folder, id) = Left();
        using var _ = folder;

        var withWord = Directory.EnumerateFiles(folder.Root, "*", SearchOption.AllDirectories)
            .Where(file => File.ReadAllBytes(file).AsSpan().IndexOf("ornithorynque"u8) >= 0)
            .Select(file => Path.GetRelativePath(folder.Root, file).Replace('\\', '/'))
            .ToArray();

        CollectionAssert.AreEqual(storage == StorageKind.Disk ? new[] { KeptFile(id) } : [], withWord);
    }
}

[TestClass]
public sealed class KeptTextOnDiskTests() : KeptTextTests(StorageKind.Disk)
{
    [TestMethod]
    public void The_file_keeps_what_it_does_not_know_and_its_order()
    {
        const string json = "{\n  \"format\": 1,\n  \"fiche\": \"f_a\",\n  \"depart\": \"sha256:aa\",\n  \"le\": \"2026-12-17T12:00:00Z\",\n  \"texte\": \"Un « texte ».\",\n  \"plus\": true\n}\n";

        Assert.AreEqual(json, Encoding.UTF8.GetString(KeptTextFile.Read(Encoding.UTF8.GetBytes(json)).Write()));
    }

    /// <summary>Le dossier des copies, ou une copie, remplacé par une jonction, vers dehors ou vers le coffre : jamais suivie.</summary>
    [TestMethod]
    [DataRow(true, true)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(false, false)]
    public void A_junction_in_place_of_a_copy_is_only_unreadable(bool folderItself, bool outside)
    {
        var now = new Moment(new DateOnly(2026, 12, 17), DateTimeOffset.UnixEpoch);
        using var place = TemporaryVault.Empty();
        using var elsewhere = TemporaryVault.Empty();
        string id;
        using (var vault = place.Initialize(now))
        {
            id = vault.CreateSheet(null, "Mitose", "Avant.\n", now);
        }
        var target = outside ? elsewhere.Root : place.PathOf("fiches/Cible");
        Directory.CreateDirectory(target);
        File.WriteAllBytes(Path.Combine(target, id + ".json"), new KeptTextFile(1, id, "sha256:aa", now.Instant, "Un piège.\n", UnknownProperties.None).Write());
        var link = folderItself ? ".suivi/en-attente" : $".suivi/en-attente/{id}.json";
        if (!folderItself)
        {
            place.CreateDirectory(".suivi/en-attente");
        }
        FileLinks.CreateDirectoryLink(place.PathOf(link), target);
        var before = Directory.GetFiles(target).Select(Path.GetFileName).ToArray();

        using (var vault = place.Open(now))
        {
            var unreadable = vault.Health.Unreadable.Single();
            Assert.AreEqual((link, "lien symbolique refusé"), (unreadable.Path, unreadable.Message));
            Assert.IsEmpty(vault.ReturnKept(now).ToChoose);
            Assert.IsNull(vault.KeptOf(id, vault.ReadSheet(id)));
            Assert.ThrowsExactly<VaultException>(() => vault.KeepApart(id, "Mien.\n", "sha256:bb", now));
            vault.TrashSheet(id, now);
            vault.PurgeSheet(id);
            Assert.IsEmpty(vault.TrashedSheets());
        }

        CollectionAssert.AreEqual(before, Directory.GetFiles(target).Select(Path.GetFileName).ToArray(), "rien n'est écrit ni effacé derrière la jonction");
        Directory.Delete(place.PathOf(link));
    }

    /// <summary>L'ancien texte passe dans les versions juste avant l'écriture : refusée, elle n'y laisse rien.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void A_return_the_disk_refuses_leaves_no_version(bool stuck)
    {
        var now = new Moment(new DateOnly(2026, 12, 17), DateTimeOffset.UnixEpoch);
        using var place = TemporaryVault.Empty();
        var disk = new KyfRev.Tests.Support.FailingDisk();
        using (var vault = place.Initialize(now))
        {
            var id = vault.CreateSheet(null, "Mitose", "Avant.\n", now);
            vault.KeepApart(id, "Après.\n", vault.ReadSheet(id).Fingerprint, now);
        }
        using var reopened = VaultSession.Open(place.Root, now, storage: disk);
        var full = false;
        disk.Failure = path =>
        {
            var refused = path.EndsWith("Mitose.md", StringComparison.Ordinal) || (full && stuck);
            full |= refused;
            return refused ? new IOException("plein", unchecked((int)0x80070070)) : null;
        };

        var kept = reopened.ReturnKept(now).ToChoose.Single();

        // Même son effacement a pu être refusé : elle reste alors, et ne se range pas une seconde fois.
        Assert.HasCount(stuck ? 1 : 0, reopened.Versions(kept.SheetId));
        disk.Failure = null;
        Assert.HasCount(1, reopened.ReturnKept(now).Saved);
        Assert.HasCount(1, reopened.Versions(kept.SheetId));
    }

    [TestMethod]
    public void A_text_too_large_is_not_kept_since_it_would_not_be_read_again()
    {
        var now = new Moment(new DateOnly(2026, 12, 17), DateTimeOffset.UnixEpoch);
        using var place = TemporaryVault.Empty();
        using var vault = place.Initialize(now);
        var id = vault.CreateSheet(null, "Mitose", "Avant.\n", now);

        Assert.ThrowsExactly<VaultException>(() => vault.KeepApart(id, new string('a', (int)KeptTextFile.MaximumLength), "sha256:aa", now));

        Assert.IsFalse(place.FileExists($".suivi/en-attente/{id}.json"));
    }

    /// <summary>Écrits par mégarde dans le journal, ils n'y mettraient ni le texte ni le titre d'une fiche.</summary>
    [TestMethod]
    public void What_is_kept_never_says_its_text_nor_its_title()
    {
        var kept = new KyfRev.Application.Model.KeptText("f_a", "Mitose", "Un secret.", "sha256:aa", DateTimeOffset.UnixEpoch, SheetChanged: true);
        string[] said =
        [
            kept.ToString(),
            new KyfRev.Application.Model.KeptReturn(["Mitose"], [kept]).ToString(),
            new KeptTextFile(1, "f_a", "sha256:aa", DateTimeOffset.UnixEpoch, "Un secret.", UnknownProperties.None).ToString(),
        ];

        foreach (var text in said)
        {
            Assert.DoesNotContain("Mitose", text);
            Assert.DoesNotContain("secret", text);
        }
    }

    [TestMethod]
    public void A_vault_encrypted_then_decrypted_still_gives_the_text()
    {
        const string password = "un mot de passe d'essai";
        using var place = TemporaryVault.Empty();
        string id;
        using (var vault = place.Initialize(new Moment(new DateOnly(2026, 12, 17), DateTimeOffset.UnixEpoch)))
        {
            var now = new Moment(new DateOnly(2026, 12, 17), DateTimeOffset.UnixEpoch);
            id = vault.CreateSheet(null, "Mitose", "Avant.\n", now);
            vault.KeepApart(id, "Après.\n", vault.ReadSheet(id).Fingerprint, now);
            Assert.IsNotNull(id);
        }
        using var outside = TemporaryVault.Empty();
        Assert.IsTrue(VaultConversion.Encrypt(place.Root, outside.PathOf("chiffre"), password, Crypto.PasswordKeys.NewPbkdf2()).Succeeded);
        Assert.IsTrue(VaultConversion.Decrypt(outside.PathOf("chiffre"), outside.PathOf("clair"), password).Succeeded);

        var later = new Moment(new DateOnly(2026, 12, 18), DateTimeOffset.UnixEpoch.AddDays(1));
        using var reopened = VaultSession.Open(outside.PathOf("clair"), later);
        Assert.HasCount(1, reopened.ReturnKept(later).Saved);
        Assert.AreEqual("Après.\n", reopened.ReadSheet(id).Text[^"Après.\n".Length..]);
    }
}

[TestClass]
public sealed class KeptTextEncryptedTests() : KeptTextTests(StorageKind.Encrypted);
