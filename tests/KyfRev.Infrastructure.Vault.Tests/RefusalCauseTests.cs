using KyfRev.Application;
using KyfRev.Domain.Calendar;
using KyfRev.Infrastructure.Vault.Files;
using KyfRev.Infrastructure.Vault.Tests.Support;
using KyfRev.Tests.Support;

namespace KyfRev.Infrastructure.Vault.Tests;

/// <summary>
/// Pourquoi un enregistrement a échoué : un fichier tenu se retente, un disque plein ou débranché se dit, un refus ne se retente
/// pas. Le message, lui, ne change pas. Et un essai qui échoue ne laisse rien derrière lui, aussi souvent qu'il recommence.
/// </summary>
[TestClass]
public sealed class RefusalCauseTests
{
    private const string Reason = "Ce qu'en dit Windows.";

    private static readonly Moment Now = new(new DateOnly(2026, 12, 17), new DateTimeOffset(2026, 12, 17, 18, 42, 0, TimeSpan.Zero));

    /// <summary>Le résultat Windows de ce code, tel que .NET le pose sur une exception du disque.</summary>
    private static int Result(int code) => unchecked((int)0x80070000) | code;

    [TestMethod]
    [DataRow(32, RefusalCause.Held, DisplayName = "fichier ouvert ailleurs")]
    [DataRow(33, RefusalCause.Held, DisplayName = "fichier verrouillé ailleurs")]
    [DataRow(112, RefusalCause.DiskFull, DisplayName = "disque plein")]
    [DataRow(39, RefusalCause.DiskFull, DisplayName = "disque plein, vu du fichier")]
    [DataRow(1295, RefusalCause.DiskFull, DisplayName = "quota dépassé")]
    [DataRow(3, RefusalCause.Unreachable, DisplayName = "chemin introuvable")]
    [DataRow(21, RefusalCause.Unreachable, DisplayName = "lecteur pas prêt")]
    [DataRow(53, RefusalCause.Unreachable, DisplayName = "poste du réseau introuvable")]
    [DataRow(67, RefusalCause.Unreachable, DisplayName = "partage du réseau introuvable")]
    [DataRow(1167, RefusalCause.Unreachable, DisplayName = "appareil débranché")]
    [DataRow(55, RefusalCause.Unreachable, DisplayName = "appareil du réseau disparu")]
    [DataRow(59, RefusalCause.Unreachable, DisplayName = "erreur réseau inattendue")]
    [DataRow(64, RefusalCause.Unreachable, DisplayName = "partage coupé")]
    [DataRow(1231, RefusalCause.Unreachable, DisplayName = "réseau inaccessible")]
    [DataRow(1232, RefusalCause.Unreachable, DisplayName = "poste inaccessible")]
    [DataRow(2, RefusalCause.Refused, DisplayName = "fichier introuvable")]
    [DataRow(19, RefusalCause.Refused, DisplayName = "disque protégé en écriture")]
    public void A_failure_of_the_disk_tells_its_cause_by_its_code_and_keeps_its_message(int code, RefusalCause expected)
    {
        var failure = VaultException.Io("une fiche", new IOException(Reason, Result(code)));

        Assert.AreEqual(expected, failure.Cause);
        Assert.AreEqual(VaultErrorKind.Io, failure.Kind);
        Assert.AreEqual($"Impossible d'accéder à « une fiche » : {Reason}", failure.Message);
    }

    [TestMethod]
    public void The_nature_of_a_refusal_is_its_kind_never_a_path()
    {
        const string backup = @"C:\Users\Quelqu'un\Mon coffre sauvegardes\coffre-2026-12-19.zip";
        var failures = new[]
        {
            VaultException.Io(@"C:\Users\Quelqu'un\Mon coffre\fiches\Mitose.md", new IOException(Reason, Result(32))),
            VaultException.InvalidBackup(backup, "trop de fichiers"),
            VaultException.BackupInsideVault(@"C:\Users\Quelqu'un\Mon coffre\fiches"),
        };

        Assert.AreEqual("Io InvalidBackup BackupInsideVault", string.Join(' ', failures.Select(failure => failure.Nature)));
        Assert.IsTrue(failures.All(failure => failure.Message.Contains("Mon coffre", StringComparison.Ordinal)), "le message, lui, cite le chemin");
    }

    [TestMethod]
    public void Only_a_rule_of_kyfrev_says_it_can_be_told_elsewhere()
    {
        // Le disque, un fichier illisible, un chemin : leur phrase ne se redit pas ailleurs.
        Assert.IsFalse(VaultException.Io("fiches/Mitose.md", new IOException(Reason, Result(32))).IsRule);
        Assert.IsFalse(new VaultException(Reason).IsRule);
        Assert.IsFalse(VaultException.NotUtf8("fiches/Mitose.md").IsRule);
        Assert.IsFalse(VaultException.InvalidHeader("fiches/Mitose.md", Reason).IsRule);
        Assert.IsFalse(VaultException.UnreadableTracking(".suivi/fiches/f_1.json", Reason).IsRule);
        Assert.IsFalse(VaultException.AlreadyOpen("un autre poste").IsRule);
        var unreadable = VaultException.UnreadableSchema("'p' is an invalid start of a value.");
        Assert.AreEqual(("Schéma réseau refusé : JSON illisible ('p' is an invalid start of a value.).", VaultErrorKind.InvalidSchema), (unreadable.Message, unreadable.Kind));
        Assert.IsFalse(unreadable.IsRule, "la phrase du lecteur de JSON n'est pas de kyfRev");

        // Ce que kyfRev dit de lui-même, la lecture seule comprise.
        Assert.IsTrue(VaultException.Io("fiches/Mitose.md", new ReadOnlyVaultException()).IsRule);
        foreach (var rule in new[]
        {
            VaultException.UnknownSheet("f_1"), VaultException.MissingSheet("Mitose"), VaultException.UnresolvedDuplicate("Mitose"),
            VaultException.Conflict("sha256:a"), VaultException.IdentifierChanged(), VaultException.EmptyTitle(),
            VaultException.UnknownAnnotation("a_1"), VaultException.AnnotationInTrash(), VaultException.UnreadableAnnotations("f_1"),
            VaultException.InvalidAnchor("passage vide"), VaultException.NotADefinition(), VaultException.InvalidDefinition("le terme est vide"),
            VaultException.UnknownSchema("s_01M6A2PRES3NTAT10NWPF0TE5T"), VaultException.InvalidSchema("plus de 8 Mo"),
        })
        {
            Assert.IsTrue(rule.IsRule, rule.Kind.ToString());
        }

        // Ce qui a été demandé comme schéma n'est redit ailleurs que si c'en est un ; le message, lui, reste celui de la 0.x.
        foreach (var asked in new[] { "../fiches/Mitose.md", "s_1", "C:\\Coffre", string.Empty })
        {
            var unknown = VaultException.UnknownSchema(asked);
            Assert.AreEqual($"Le schéma réseau « {asked} » est introuvable dans le coffre.", unknown.Message);
            Assert.IsFalse(unknown.IsRule, asked);
        }
    }

    [TestMethod]
    public void A_failure_that_does_not_come_from_windows_is_a_plain_refusal()
    {
        // Le bas du résultat d'une exception .NET ordinaire n'est pas un code Windows, même s'il en a la valeur.
        Assert.AreEqual(RefusalCause.Refused, VaultException.Io("x", new IOException(Reason, unchecked((int)0x80130020))).Cause);
        Assert.AreEqual(RefusalCause.Refused, VaultException.Io("x", new IOException(Reason)).Cause);
        Assert.AreEqual(RefusalCause.Refused, VaultException.Io("x", new UnauthorizedAccessException(Reason)).Cause, "un droit qui manque");
        Assert.AreEqual(RefusalCause.Refused, VaultException.Io("x", new ReadOnlyVaultException()).Cause);
        Assert.AreEqual(RefusalCause.Refused, VaultException.EmptyTitle().Cause);
        Assert.AreEqual(RefusalCause.Refused, new VaultException().Cause);
    }

    [TestMethod]
    [DataRow(StorageKind.Disk, FileShare.Read)]
    [DataRow(StorageKind.Disk, FileShare.ReadWrite)]
    [DataRow(StorageKind.Disk, FileShare.None)]
    [DataRow(StorageKind.Encrypted, FileShare.Read)]
    [DataRow(StorageKind.Encrypted, FileShare.None)]
    public void A_sheet_held_by_another_program_is_told_as_held_then_saved_once_released(StorageKind kind, FileShare share)
    {
        using var folder = TemporaryVault.Empty(kind);
        using var vault = folder.Initialize(Now);
        var id = vault.CreateSheet(null, "Routage OSPF", "Avant.\n", Now);
        var read = vault.ReadSheet(id);

        using (folder.Hold("fiches/Routage OSPF.md", share))
        {
            var held = Assert.ThrowsExactly<VaultException>(() => vault.SaveBody(id, "Après.\n", read.Fingerprint, 1, Now));
            Assert.AreEqual(RefusalCause.Held, held.Cause, held.Message);
            Assert.AreEqual(VaultErrorKind.Io, held.Kind);
        }

        Assert.AreEqual(read, vault.ReadSheet(id), "rien n'a été écrit");
        Assert.IsInstanceOfType<SheetSaved>(vault.SaveBody(id, "Après.\n", read.Fingerprint, 1, Now));
        StringAssert.EndsWith(vault.ReadSheet(id).Text, "Après.\n", StringComparison.Ordinal);
    }

    [TestMethod]
    public void A_sheet_that_may_not_be_written_is_refused_not_held()
    {
        using var folder = TemporaryVault.Empty();
        using var vault = folder.Initialize(Now);
        var id = vault.CreateSheet(null, "Routage OSPF", "Avant.\n", Now);
        var read = vault.ReadSheet(id);
        var path = folder.PathOf("fiches/Routage OSPF.md");
        // Windows répond « accès refusé », comme pour un fichier tenu : personne ne le tient, et personne ne le rendra.
        File.SetAttributes(path, FileAttributes.ReadOnly);

        var refused = Assert.ThrowsExactly<VaultException>(() => vault.SaveBody(id, "Après.\n", read.Fingerprint, 1, Now));
        File.SetAttributes(path, FileAttributes.Normal);

        Assert.AreEqual(RefusalCause.Refused, refused.Cause);
        Assert.AreEqual(5, refused.InnerException!.HResult & 0xFFFF, "le cas est bien celui du code 5");
    }

    [TestMethod]
    public void A_held_file_keeps_the_message_of_windows()
    {
        using var folder = TemporaryVault.Empty();
        var path = folder.PathOf("fiche.md");
        AtomicFile.Replace(path, "ancienne version"u8);

        Exception shown;
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            shown = Assert.Throws<IOException>(() => AtomicFile.Replace(path, "nouvelle version"u8));
            Assert.IsTrue(DiskRefusals.IsHeld(path));
        }

        Assert.AreEqual(RefusalCause.Held, DiskRefusals.CauseOf(shown));
        // Le même échec, tel que Windows le donne pour un droit qui manque : la phrase est la même.
        File.SetAttributes(path, FileAttributes.ReadOnly);
        var denied = Assert.ThrowsExactly<UnauthorizedAccessException>(() => AtomicFile.Replace(path, "nouvelle version"u8));
        File.SetAttributes(path, FileAttributes.Normal);
        Assert.AreEqual(denied.Message, shown.Message);

        Assert.IsFalse(DiskRefusals.IsHeld(path), "rendu");
        Assert.IsFalse(DiskRefusals.IsHeld(folder.PathOf("absente.md")));
        Assert.IsFalse(DiskRefusals.IsHeld(folder.Root), "un dossier n'est pas un fichier tenu");
    }

    [TestMethod]
    public void A_full_disk_leaves_no_temporary_file_however_often_the_write_is_tried_again()
    {
        using var folder = TemporaryVault.Empty();
        var path = folder.PathOf("fiche.md");
        AtomicFile.Replace(path, "ancienne version"u8);
        var full = new AtomicFile.Hooks(BeforeContent: () => throw new IOException("Espace insuffisant sur le disque.", Result(112)));

        for (var attempt = 0; attempt < 3; attempt++)
        {
            Assert.AreEqual(RefusalCause.DiskFull, DiskRefusals.CauseOf(Assert.ThrowsExactly<IOException>(() => AtomicFile.Replace(path, "nouvelle version"u8, full))));
            Assert.ThrowsExactly<IOException>(() => AtomicFile.TryCreateNew(folder.PathOf("autre.md"), "contenu"u8, full));
        }

        Assert.AreEqual("ancienne version", File.ReadAllText(path));
        Assert.AreEqual(path, Directory.GetFiles(folder.Root).Single(), "aucun bout de texte ne reste, à chaque essai");
    }

    [TestMethod]
    public void A_version_that_has_gone_since_the_failed_try_is_kept_again()
    {
        using var folder = TemporaryVault.Empty();
        var disk = new FailingDisk();
        using var vault = VaultSession.Initialize(folder.Root, Now, storage: disk);
        var id = vault.CreateSheet(null, "Routage OSPF", "Ici.\n", Now);
        var read = vault.ReadSheet(id);
        FailOnTheSheet(disk);
        Assert.ThrowsExactly<VaultException>(() => vault.SaveBody(id, "Après.\n", read.Fingerprint, 7, Now));
        File.Delete(folder.PathOf($".suivi/versions/{id}/{vault.Versions(id).Single().Name}"));

        // Une autre session d'écriture : l'ancien texte ne se remplace pas sans qu'il en reste une copie.
        disk.Failure = null;
        Assert.IsInstanceOfType<SheetSaved>(vault.SaveBody(id, "Après.\n", read.Fingerprint, 8, Now));

        Assert.AreEqual("\nIci.\n", vault.ReadVersion(id, vault.Versions(id).Single().Name));
    }

    [TestMethod]
    public void An_outside_file_tells_why_it_could_not_be_written()
    {
        using var folder = TemporaryVault.Empty();
        Directory.CreateDirectory(folder.PathOf("Documents"));
        var path = folder.PathOf("Documents/cours.md");
        File.WriteAllText(path, "# Cours\n");
        var files = new OutsideFiles();
        var fingerprint = files.Open(path).Fingerprint;

        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            Assert.AreEqual(RefusalCause.Held, Assert.ThrowsExactly<VaultException>(() => files.Save(path, "Suite.\n", fingerprint)).Cause);
        }
        File.Delete(path);
        Assert.AreEqual(RefusalCause.Refused, Assert.ThrowsExactly<VaultException>(() => files.Save(path, "Suite.\n", fingerprint)).Cause, "le fichier seul a disparu");
        Directory.Delete(folder.PathOf("Documents"));
        Assert.AreEqual(RefusalCause.Unreachable, Assert.ThrowsExactly<VaultException>(() => files.Save(path, "Suite.\n", fingerprint)).Cause, "son dossier aussi");
    }

    /// <summary>Un réseau qui trébuche rend les mêmes codes qu'un partage disparu : seule l'absence du dossier fait la différence.</summary>
    [TestMethod]
    [DataRow(3)]
    [DataRow(55)]
    [DataRow(59)]
    [DataRow(64)]
    [DataRow(1231)]
    [DataRow(1232)]
    public void The_folder_of_an_outside_file_is_told_missing_only_when_it_is(int code)
    {
        using var folder = TemporaryVault.Empty();
        var failure = new IOException(Reason, Result(code));

        var there = OutsideFiles.Failure(folder.PathOf("cours.md"), failure);
        var gone = OutsideFiles.Failure(folder.PathOf("Absent/cours.md"), failure);

        Assert.AreEqual((RefusalCause.Refused, RefusalCause.Unreachable), (there.Cause, gone.Cause));
        Assert.AreEqual(VaultException.Io(folder.PathOf("cours.md"), failure).Message, there.Message, "le message ne change pas");
        Assert.AreSame(failure, there.InnerException);
        Assert.AreEqual(RefusalCause.Held, OutsideFiles.Failure(folder.PathOf("cours.md"), new IOException(Reason, Result(32))).Cause, "les autres causes restent");
    }

    /// <summary>Seul : pendant que le lecteur est débranché, un autre essai prendrait sa lettre.</summary>
    [TestMethod]
    [DoNotParallelize]
    [DataRow(StorageKind.Disk)]
    [DataRow(StorageKind.Encrypted)]
    public void A_vault_whose_disk_is_unplugged_is_no_longer_reachable(StorageKind kind)
    {
        using var folder = TemporaryVault.Empty(kind);
        folder.Initialize(Now).Dispose();
        // Un lecteur substitué se débranche et se rebranche comme un disque, sans rien toucher à ce qu'il porte.
        var drive = FileLinks.Subst(Path.GetDirectoryName(folder.Root)!) ?? throw new AssertInconclusiveException("Aucune lettre de lecteur n'est libre.");
        try
        {
            var root = Path.Combine(drive.Root, Path.GetFileName(folder.Root));
            using var storage = kind == StorageKind.Encrypted ? TemporaryVault.OpenEncrypted(root) : null;
            using var vault = VaultSession.Open(root, Now, storage: storage);
            var id = vault.CreateSheet(null, "Routage OSPF", "Avant.\n", Now);
            var read = vault.ReadSheet(id);
            var schema = vault.CreateSchema("{\"format\": 2, \"titre\": \"Réseau du site\", \"equipements\": []}");
            Assert.IsTrue(vault.IsReachable);

            drive.Dispose();
            Assert.IsFalse(vault.IsReachable);
            Assert.AreEqual(RefusalCause.Unreachable, Assert.ThrowsExactly<VaultException>(() => vault.SaveBody(id, "Après.\n", read.Fingerprint, 1, Now)).Cause);
            Assert.AreEqual(RefusalCause.Unreachable, Assert.ThrowsExactly<VaultException>(() => vault.SaveSchema(schema.Id, schema.Text, schema.Fingerprint)).Cause);

            drive = FileLinks.Subst(Path.GetDirectoryName(folder.Root)!)!;
            Assert.IsTrue(vault.IsReachable, "rebranché, sous la même lettre");
            Assert.IsInstanceOfType<SheetSaved>(vault.SaveBody(id, "Après.\n", read.Fingerprint, 1, Now));
        }
        finally
        {
            drive.Dispose();
        }
    }

    /// <summary>Le disque n'a plus de place pour la fiche ; une version, plus petite ou déjà réservée, passe encore.</summary>
    private static void FailOnTheSheet(FailingDisk disk) =>
        disk.Failure = path => path.EndsWith("Routage OSPF.md", StringComparison.Ordinal) ? new IOException("Espace insuffisant sur le disque.", Result(112)) : null;
}
