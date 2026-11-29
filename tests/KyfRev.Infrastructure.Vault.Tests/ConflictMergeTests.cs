using System.Text;
using KyfRev.Application.Text;
using KyfRev.Domain.Calendar;
using KyfRev.Infrastructure.Vault.Adapters;
using KyfRev.Infrastructure.Vault.Analysis;
using KyfRev.Infrastructure.Vault.Files;
using KyfRev.Infrastructure.Vault.Format;
using KyfRev.Infrastructure.Vault.Json;
using KyfRev.Infrastructure.Vault.Paths;
using KyfRev.Infrastructure.Vault.Tests.Support;

namespace KyfRev.Infrastructure.Vault.Tests;

/// <summary>
/// Rangée 37A : les copies de conflit d'un outil de synchronisation. Une fiche se compare et se fusionne avec sa copie, garde
/// son identifiant et son suivi ; son suivi en conflit se fusionne seul ; d'un schéma ou d'une citation, on garde l'une ou
/// l'autre. Rien ne s'efface : ce qui est mis de côté va dans la corbeille des conflits, et tout se défait. Sur le disque,
/// puis dans un coffre chiffré.
/// </summary>
/// <param name="storage">Où le coffre est posé.</param>
public abstract class ConflictMergeTests(StorageKind storage)
{
    protected const string SheetPath = "fiches/Biologie/La mitose.md";
    protected const string CopyPath = "fiches/Biologie/La mitose (copie en conflit de PORTABLE 2026-11-27).md";

    protected static readonly Moment Now = new(new DateOnly(2026, 11, 12), new DateTimeOffset(2026, 11, 12, 8, 0, 0, TimeSpan.Zero));

    protected static Moment Day(int month, int day, int hour = 8) => new(new DateOnly(2026, month, day), new DateTimeOffset(2026, month, day, hour, 0, 0, TimeSpan.Zero));

    protected const string Body = "# La mitose\n\nUne division.\n\n## Prophase\n\nLes chromosomes se condensent.\n\n## Métaphase\n\nIls s'alignent sur la plaque.\n\n## À retenir\n\nQuatre phases.\n";

    /// <summary>Une fiche, et sa copie venue de PORTABLE : la métaphase y diffère, et la télophase n'est que là.</summary>
    private (TemporaryVault Folder, string Id, string Text) WithSheetConflict()
    {
        var folder = TemporaryVault.Empty(storage);
        string id;
        using (var vault = folder.Initialize(Now))
        {
            id = vault.CreateSheet("Biologie", "La mitose", Body, Now);
        }
        var text = folder.ReadText(SheetPath);
        var copy = text.Replace("Ils s'alignent sur la plaque.", "Ils s'alignent sur la plaque équatoriale.", StringComparison.Ordinal)
            + "\n## Télophase\n\nDeux noyaux se reforment.\n";
        folder.Write(CopyPath, copy);
        return (folder, id, text);
    }

    [TestMethod]
    public void A_sheet_copy_is_not_a_duplicate_and_is_offered_for_merging()
    {
        var (folder, id, _) = WithSheetConflict();
        using (folder)
        {
            using var vault = folder.Open(Day(11, 28));

            Assert.IsEmpty(vault.Health.Duplicates, "la copie n'en fait pas un doublon");
            Assert.AreEqual(FilePresence.Present, vault.Sheet(id).Presence, "la fiche s'ouvre toujours");
            var details = vault.HealthDetails();
            var conflict = details.SheetConflicts.Single();
            Assert.AreEqual((id, "La mitose", CopyPath, "PORTABLE", 2), (conflict.Id, conflict.Title, conflict.CopyPath, conflict.Source, conflict.Differences));
            Assert.IsNotNull(conflict.CopyModifiedAt);
            Assert.IsEmpty(details.ConflictCopies, "elle n'est dite qu'une fois");
            Assert.AreEqual(1, details.Problems);
        }
    }

    [TestMethod]
    public void Merging_writes_the_sheet_keeps_its_id_and_tracking_and_puts_both_versions_in_the_trash()
    {
        var (folder, id, text) = WithSheetConflict();
        using (folder)
        {
            using var vault = folder.Open(Day(11, 28));
            var tracking = vault.Sheet(id).Sheet.Tracking;
            var conflict = vault.ReadSheetConflict(VaultPath.Parse(CopyPath));
            Assert.AreEqual((text, SheetPath, "PORTABLE"), (conflict.HereText, conflict.Path, conflict.Source));
            var parts = SheetMerge.Parts(conflict.HereText, conflict.CopyText);
            var choices = parts.Select(part => part.Kind == MergePartKind.Different ? MergeChoice.Copy : part.DefaultChoice).ToList();
            var merged = SheetMerge.Compose(parts, choices, [.. parts.Select(_ => (string?)null)]);

            var done = vault.MergeSheetConflict(VaultPath.Parse(CopyPath), merged, conflict.HereFingerprint, conflict.CopyFingerprint, Day(11, 28, 9));

            Assert.AreEqual(merged, folder.ReadText(SheetPath));
            Assert.Contains("équatoriale", merged);
            Assert.Contains("Télophase", merged);
            Assert.AreEqual((SheetPath, Day(11, 28, 9).Instant), (done.Path, done.At));
            Assert.IsFalse(folder.FileExists(CopyPath), "la copie quitte le dossier");
            var record = $".suivi/corbeille/conflits/{done.Record}";
            Assert.AreEqual(text, folder.ReadText($"{record}/avant.md"), "la fiche d'avant, dans la corbeille");
            Assert.AreEqual(conflict.CopyText, folder.ReadText($"{record}/copie.md"), "la copie, dans la corbeille");
            Assert.AreEqual(tracking.History.Length, vault.Sheet(id).Sheet.Tracking.History.Length, "la fiche garde son suivi");
            Assert.IsEmpty(vault.HealthDetails().SheetConflicts);
            Assert.AreEqual(0, vault.HealthDetails().Problems);
            var settled = vault.SettledConflicts().Single();
            Assert.AreEqual((SettledConflictKind.Sheet, "La mitose", SheetPath, CopyPath, "PORTABLE"), (settled.Kind, settled.Title, settled.Path, settled.CopyPath, settled.Source));

            // « Défaire la fusion » : tout reprend sa place ; la version fusionnée reste dans l'historique.
            vault.UndoSettledConflict(done.Record, Day(11, 28, 10));
            Assert.AreEqual(text, folder.ReadText(SheetPath));
            Assert.AreEqual(conflict.CopyText, folder.ReadText(CopyPath));
            Assert.IsEmpty(vault.SettledConflicts());
            Assert.HasCount(1, vault.HealthDetails().SheetConflicts);
            Assert.Contains("\"defaiteLe\"", folder.ReadText($"{record}/conflit.json"));
            Assert.ThrowsExactly<VaultException>(() => vault.UndoSettledConflict(done.Record, Day(11, 28, 11)), "déjà défaite");
        }
    }

    [TestMethod]
    public void Nothing_is_written_if_a_copy_changed_or_the_header_lost_its_id()
    {
        var (folder, id, text) = WithSheetConflict();
        using (folder)
        {
            using var vault = folder.Open(Day(11, 28));
            var conflict = vault.ReadSheetConflict(VaultPath.Parse(CopyPath));
            var copy = VaultPath.Parse(CopyPath);

            Assert.AreEqual(VaultErrorKind.Conflict, Assert.ThrowsExactly<VaultException>(() => vault.MergeSheetConflict(copy, text, conflict.HereFingerprint, "sha256:autre", Now)).Kind);
            Assert.AreEqual(VaultErrorKind.Conflict, Assert.ThrowsExactly<VaultException>(() => vault.MergeSheetConflict(copy, text, "sha256:autre", conflict.CopyFingerprint, Now)).Kind);
            Assert.ThrowsExactly<VaultException>(() => vault.MergeSheetConflict(copy, text.Replace(id, "f_01M69JFV54D3MA7W49Z91KQBM7", StringComparison.Ordinal), conflict.HereFingerprint, conflict.CopyFingerprint, Now));
            Assert.ThrowsExactly<VaultException>(() => vault.ReadSheetConflict(VaultPath.Parse(SheetPath)), "la fiche n'est pas une copie");
            Assert.IsFalse(folder.DirectoryExists(".suivi/corbeille/conflits"), "rien n'a été mis de côté");
            Assert.AreEqual(text, folder.ReadText(SheetPath));

            // Fusionnée, puis modifiée : la fusion ne se défait plus, rien n'est écrasé.
            var done = vault.MergeSheetConflict(copy, conflict.CopyText, conflict.HereFingerprint, conflict.CopyFingerprint, Day(11, 28, 9));
            var after = Fingerprint.Of(folder.ReadBytes(SheetPath));
            vault.SaveSheet(id, conflict.CopyText + "\nAjout.\n", after, 7, Day(11, 28, 10));
            var refused = Assert.ThrowsExactly<VaultException>(() => vault.UndoSettledConflict(done.Record, Day(11, 28, 11)));
            StringAssert.StartsWith(refused.Message, "La fiche a changé depuis la fusion", StringComparison.Ordinal);
            Assert.HasCount(1, vault.SettledConflicts());

            // Une copie revenue à sa place empêche de défaire : elle ne serait pas écrasée.
            folder.Write(CopyPath, "autre\n");
            Assert.ThrowsExactly<VaultException>(() => vault.UndoSettledConflict(done.Record, Day(11, 28, 11)));
            Assert.ThrowsExactly<VaultException>(() => vault.UndoSettledConflict("inconnu", Day(11, 28, 11)));
        }
    }

    /// <summary>
    /// Le suivi d'une fiche, J0 le 12/11 et J1 le 13/11 ici ; la copie de PORTABLE a aussi J3 le 15/11. Rend le suivi d'ici.
    /// </summary>
    private (TemporaryVault Folder, string Id, byte[] Here) WithTrackingConflict()
    {
        var folder = TemporaryVault.Empty(storage);
        string id;
        byte[] here;
        using (var vault = folder.Initialize(Now))
        {
            id = vault.CreateSheet("Biologie", "La mitose", Body, Now);
            vault.ApplyReview(id, tracking => tracking.ValidateReview(Day(11, 13), null, vault.Settings.Reminders));
            here = folder.ReadBytes($".suivi/fiches/{id}.json");
            vault.ApplyReview(id, tracking => tracking.ValidateReview(Day(11, 15), null, vault.Settings.Reminders));
        }
        folder.WriteBytes($".suivi/fiches/{id}-PORTABLE.json", folder.ReadBytes($".suivi/fiches/{id}.json"));
        folder.WriteBytes($".suivi/fiches/{id}.json", here);
        return (folder, id, here);
    }

    [TestMethod]
    public void A_tracking_copy_merges_on_its_own_when_the_vault_opens_and_the_merge_undoes()
    {
        var (folder, id, here) = WithTrackingConflict();
        using (folder)
        {
            string record;
            using (var vault = folder.Open(Day(11, 16)))
            {
                var cycle = vault.Sheet(id).Sheet.Tracking.Cycle!;
                Assert.AreEqual(("J7", new DateOnly(2026, 11, 22)), (cycle.StepLabel, cycle.DueDate), "la révision de PORTABLE est reprise");
                Assert.IsFalse(folder.FileExists($".suivi/fiches/{id}-PORTABLE.json"), "la copie va dans la corbeille");
                var details = vault.HealthDetails();
                Assert.IsEmpty(details.ConflictCopies);
                Assert.AreEqual(0, details.Problems, "une information, pas un problème");
                var notice = details.MergedTrackings.Single();
                record = notice.Record;
                Assert.AreEqual((id, "La mitose", "PORTABLE", "J7", new DateOnly(2026, 11, 22)), (notice.SheetId, notice.Title, notice.Source, notice.NextStep, notice.NextDue));
                CollectionAssert.AreEqual(new[] { new ReviewMark("J0", new DateOnly(2026, 11, 12)), new ReviewMark("J1", new DateOnly(2026, 11, 13)) }, notice.Here.ToArray());
                CollectionAssert.AreEqual(new[] { new ReviewMark("J3", new DateOnly(2026, 11, 15)) }, notice.Copy.ToArray());
                Assert.AreEqual(SettledConflictKind.Tracking, vault.SettledConflicts().Single().Kind);
                CollectionAssert.AreEqual(here, folder.ReadBytes($".suivi/corbeille/conflits/{record}/avant.json"));

                // « Défaire » : le suivi d'avant revient, et la copie à sa place.
                vault.UndoSettledConflict(record, Day(11, 16, 9));
                Assert.AreEqual("J3", vault.Sheet(id).Sheet.Tracking.Cycle!.StepLabel);
                Assert.IsTrue(folder.FileExists($".suivi/fiches/{id}-PORTABLE.json"));
                Assert.IsEmpty(vault.HealthDetails().MergedTrackings);
            }

            // Défaite, elle ne se refait pas seule : la copie reste signalée.
            using var reopened = folder.Open(Day(11, 17));
            Assert.AreEqual("J3", reopened.Sheet(id).Sheet.Tracking.Cycle!.StepLabel);
            Assert.AreEqual($".suivi/fiches/{id}-PORTABLE.json", reopened.HealthDetails().ConflictCopies.Single());
        }
    }

    [TestMethod]
    public void A_tracking_merge_that_changed_since_no_longer_undoes_and_is_no_longer_told()
    {
        var (folder, id, _) = WithTrackingConflict();
        using (folder)
        {
            using var vault = folder.Open(Day(11, 16));
            var record = vault.HealthDetails().MergedTrackings.Single().Record;
            vault.ApplyReview(id, tracking => tracking.ValidateReview(Day(11, 22), null, vault.Settings.Reminders));

            Assert.IsEmpty(vault.HealthDetails().MergedTrackings, "le suivi a changé : la carte s'en va");
            Assert.ThrowsExactly<VaultException>(() => vault.UndoSettledConflict(record, Day(11, 22, 9)));
        }
    }

    [TestMethod]
    public void A_tracking_copy_that_cannot_be_read_or_merged_stays_where_it_is()
    {
        using var folder = TemporaryVault.Empty(storage);
        string id;
        byte[] start;
        byte[] theirs;
        // Archivée à la main sur les deux postes, des jours différents : un cycle interrompu deux fois ne se réunit pas.
        using (var vault = folder.Initialize(Now))
        {
            id = vault.CreateSheet(null, "Rome", "Texte.\n", Now);
            start = folder.ReadBytes($".suivi/fiches/{id}.json");
            vault.ApplyToTracking(id, tracking => tracking.ArchiveManually(Day(11, 17), vault.Settings.Reminders));
            theirs = folder.ReadBytes($".suivi/fiches/{id}.json");
        }
        folder.WriteBytes($".suivi/fiches/{id}.json", start);
        using (var vault = folder.Open(Day(11, 16)))
        {
            vault.ApplyToTracking(id, tracking => tracking.ArchiveManually(Day(11, 16), vault.Settings.Reminders));
        }
        var mine = folder.ReadText($".suivi/fiches/{id}.json");
        folder.WriteBytes($".suivi/fiches/{id} (copie en conflit de BUREAU 2026-11-27).json", theirs);
        folder.Write($".suivi/fiches/{id} (conflicted copy 2026-11-27).json", "{ illisible");
        folder.Write($".suivi/fiches/{id}.sync-conflict-20261127-184000-ABCDEFG.json", mine.Replace(id, "f_01M69JFV54D3MA7W49Z91KQBM7", StringComparison.Ordinal));
        folder.Write($".suivi/fiches/f_01M69JFV54D3MA7W49Z91KQBM7-PORTABLE.json", mine);

        using var reopened = folder.Open(Day(11, 28));

        Assert.HasCount(4, reopened.HealthDetails().ConflictCopies);
        Assert.IsEmpty(reopened.SettledConflicts());
        Assert.IsEmpty(reopened.MergeTrackingCopies(Day(11, 28)));
    }

    [TestMethod]
    public void A_copy_of_a_quote_keeps_one_side_or_the_other_and_undoes()
    {
        using var folder = TemporaryVault.Empty(storage);
        using (folder.Initialize(Now))
        {
        }
        const string original = "citations/Camus.md";
        const string copy = "citations/Camus (PORTABLE's conflicted copy 2026-11-27).md";
        folder.Write(original, "Ici.\n");
        folder.Write(copy, "Là-bas.\n");
        folder.Write("citations/Seule (conflicted copy).md", "Sans original.\n");
        using var vault = folder.Open(Day(11, 28));
        var keepable = vault.HealthDetails().KeepableConflicts.Single();
        Assert.AreEqual((copy, original), (keepable.CopyPath, keepable.OriginalPath));

        // Garder la copie : elle prend la place de l'original, qui va dans la corbeille.
        var kept = vault.KeepConflictSide(VaultPath.Parse(copy), keepCopy: true, Day(11, 28, 9));
        Assert.AreEqual("Là-bas.\n", folder.ReadText(original));
        Assert.IsFalse(folder.FileExists(copy));
        var settled = vault.SettledConflicts().Single();
        Assert.AreEqual((SettledConflictKind.File, "Camus.md", true, "PORTABLE"), (settled.Kind, settled.Title, settled.KeptCopy, settled.Source));
        vault.UndoSettledConflict(kept, Day(11, 28, 10));
        Assert.AreEqual(("Ici.\n", "Là-bas.\n"), (folder.ReadText(original), folder.ReadText(copy)));

        // Garder l'original : la copie va dans la corbeille.
        var dropped = vault.KeepConflictSide(VaultPath.Parse(copy), keepCopy: false, Day(11, 28, 11));
        Assert.AreEqual("Ici.\n", folder.ReadText(original));
        Assert.IsFalse(folder.FileExists(copy));
        vault.UndoSettledConflict(dropped, Day(11, 28, 12));
        Assert.AreEqual("Là-bas.\n", folder.ReadText(copy));

        // L'original changé depuis : on ne défait plus.
        var again = vault.KeepConflictSide(VaultPath.Parse(copy), keepCopy: true, Day(11, 28, 13));
        folder.Write(original, "Changé.\n");
        Assert.ThrowsExactly<VaultException>(() => vault.UndoSettledConflict(again, Day(11, 28, 14)));
        Assert.ThrowsExactly<VaultException>(() => vault.KeepConflictSide(VaultPath.Parse("citations/Seule (conflicted copy).md"), keepCopy: true, Now), "sans original, rien à garder");
        Assert.ThrowsExactly<VaultException>(() => vault.KeepConflictSide(VaultPath.Parse(original), keepCopy: true, Now));
    }

    [TestMethod]
    public void The_adapter_reaches_every_operation()
    {
        var (folder, _, _) = WithSheetConflict();
        using (folder)
        {
            using var vault = new VaultStore(storage: folder.Storage).Open(folder.Root, Day(11, 28));
            var conflict = vault.ReadSheetConflict(CopyPath);
            var done = vault.MergeSheetConflict(CopyPath, conflict.CopyText, conflict.HereFingerprint, conflict.CopyFingerprint, Day(11, 28, 9));
            Assert.HasCount(1, vault.SettledConflicts());
            vault.UndoSettledConflict(done.Record, Day(11, 28, 10));
            Assert.IsEmpty(vault.MergeTrackingCopies(Day(11, 28, 11)));
            folder.Write("citations/A.md", "a\n");
            folder.Write("citations/A (conflicted copy).md", "b\n");
            var kept = vault.KeepConflictSide("citations/A (conflicted copy).md", keepCopy: false, Day(11, 28, 12));
            Assert.AreEqual(kept, vault.SettledConflicts()[0].Record);
        }
    }

    /// <summary>
    /// Une fiche révisée ici (J1 le 13/11) ; sur l'autre poste, sans la voir, son échéance avait été reportée. La
    /// synchronisation remplace le fichier du suivi par celui de l'autre poste, sans copie de conflit.
    /// </summary>
    private (TemporaryVault Folder, VaultSession Vault, string Id, string Tracking, byte[] Theirs) WithDivergedTracking(bool archiveBoth = false)
    {
        var folder = TemporaryVault.Empty(storage);
        var vault = folder.Initialize(Now);
        var id = vault.CreateSheet("Biologie", "La mitose", Body, Now);
        var tracking = $".suivi/fiches/{id}.json";
        var start = TrackedSheetFile.Read(folder.ReadBytes(tracking));
        TrackedSheetFile theirs;
        if (archiveBoth)
        {
            vault.ApplyToTracking(id, current => current.ArchiveManually(Day(11, 16), vault.Settings.Reminders));
            theirs = start with { Tracking = start.Tracking.ArchiveManually(Day(11, 17), vault.Settings.Reminders).Tracking! };
        }
        else
        {
            vault.ApplyReview(id, current => current.ValidateReview(Day(11, 13), null, vault.Settings.Reminders));
            theirs = start with { Tracking = start.Tracking.Postpone(Day(11, 12, 20), new DateOnly(2026, 11, 14)).Tracking! };
        }
        var bytes = theirs.Write();
        folder.WriteBytes(tracking, bytes);
        return (folder, vault, id, tracking, bytes);
    }

    [TestMethod]
    public void Two_histories_written_on_both_computers_are_merged_when_the_synchronisation_brings_the_other()
    {
        var (folder, vault, id, tracking, theirs) = WithDivergedTracking();
        using (folder)
        using (vault)
        {
            var changes = vault.Reread([KyfRev.Application.Ports.IDiskWatcher.Everything]);

            Assert.AreEqual(id, changes.Merged.Single());
            CollectionAssert.Contains(changes.Tracking.ToList(), id);
            var merged = vault.Sheet(id).Sheet.Tracking;
            Assert.HasCount(3, merged.History, "le J0, le report de là-bas, le J1 d'ici");
            Assert.AreEqual(("J3", new DateOnly(2026, 11, 16)), (merged.Cycle!.StepLabel, merged.Cycle.DueDate));
            Assert.HasCount(3, TrackedSheetFile.Read(folder.ReadBytes(tracking)).Tracking.History, "la réunion est écrite");
            var notice = vault.HealthDetails().MergedTrackings.Single();
            Assert.AreEqual(("La mitose", "J3"), (notice.Title, notice.NextStep));
            Assert.IsTrue(vault.Reread([KyfRev.Application.Ports.IDiskWatcher.Everything]).Merged.Count == 0, "relue, elle ne se refait pas");

            // « Défaire » : le suivi d'ici reprend sa place, celui de l'autre poste devient une copie de conflit.
            vault.UndoSettledConflict(notice.Record, Day(11, 13, 9));
            Assert.HasCount(2, vault.Sheet(id).Sheet.Tracking.History);
            var copy = vault.HealthDetails().ConflictCopies.Single();
            StringAssert.StartsWith(copy, $".suivi/fiches/{id} (copie en conflit du ", StringComparison.Ordinal);
            CollectionAssert.AreEqual(theirs, folder.ReadBytes(copy));
            Assert.IsEmpty(vault.MergeTrackingCopies(Day(11, 13, 10)), "défaite, elle ne se refait pas seule");
        }
    }

    [TestMethod]
    public void A_review_written_here_after_a_divergence_keeps_the_other_computer_history()
    {
        var (folder, vault, id, tracking, _) = WithDivergedTracking();
        using (folder)
        using (vault)
        {
            // Sans relecture (la surveillance a manqué le changement), la révision suivante d'ici relit d'abord le disque.
            vault.ApplyReview(id, current => current.ValidateReview(Day(11, 16), null, vault.Settings.Reminders));

            var onDisk = TrackedSheetFile.Read(folder.ReadBytes(tracking)).Tracking;
            Assert.HasCount(4, onDisk.History, "le report de là-bas n'est pas effacé");
            Assert.IsTrue(onDisk.History.OfType<KyfRev.Domain.Reviews.PostponementEvent>().Any());
        }
    }

    [TestMethod]
    public void Histories_that_do_not_hold_together_are_both_kept()
    {
        var (folder, vault, id, tracking, theirs) = WithDivergedTracking(archiveBoth: true);
        using (folder)
        using (vault)
        {
            var changes = vault.Reread([KyfRev.Application.Ports.IDiskWatcher.Everything]);

            Assert.IsEmpty(changes.Merged);
            var here = TrackedSheetFile.Read(folder.ReadBytes(tracking)).Tracking;
            Assert.AreEqual(new DateOnly(2026, 11, 16), here.Archive!.ArchivedOn, "celui d'ici reprend sa place");
            var copy = vault.HealthDetails().ConflictCopies.Single();
            CollectionAssert.AreEqual(theirs, folder.ReadBytes(copy), "celui de là-bas est gardé en copie de conflit");
            Assert.IsEmpty(vault.SettledConflicts());
        }
    }

    [TestMethod]
    public void A_read_only_session_merges_in_memory_and_writes_nothing()
    {
        using var folder = TemporaryVault.Empty(storage);
        string id;
        byte[] start;
        using (var vault = folder.Initialize(Now))
        {
            id = vault.CreateSheet("Biologie", "La mitose", Body, Now);
            start = folder.ReadBytes($".suivi/fiches/{id}.json");
            vault.ApplyReview(id, current => current.ValidateReview(Day(11, 13), null, vault.Settings.Reminders));
        }
        using var reader = VaultSession.Open(folder.Root, Day(11, 13, 9), storage: folder.Storage, readOnly: true);
        var first = TrackedSheetFile.Read(start);
        var theirs = (first with { Tracking = first.Tracking.Postpone(Day(11, 12, 20), new DateOnly(2026, 11, 14)).Tracking! }).Write();
        folder.WriteBytes($".suivi/fiches/{id}.json", theirs);

        var changes = reader.Reread([KyfRev.Application.Ports.IDiskWatcher.Everything]);

        Assert.AreEqual(id, changes.Merged.Single());
        Assert.HasCount(3, reader.Sheet(id).Sheet.Tracking.History);
        CollectionAssert.AreEqual(theirs, folder.ReadBytes($".suivi/fiches/{id}.json"), "rien ne s'écrit");
        Assert.IsFalse(folder.DirectoryExists(".suivi/corbeille/conflits"));
    }

    [TestMethod]
    public void A_read_only_vault_merges_nothing()
    {
        var (folder, id, _) = WithTrackingConflict();
        using (folder)
        {
            using var vault = VaultSession.Open(folder.Root, Day(11, 16), storage: folder.Storage, readOnly: true);
            Assert.AreEqual("J3", vault.Sheet(id).Sheet.Tracking.Cycle!.StepLabel);
            Assert.IsEmpty(vault.MergeTrackingCopies(Day(11, 16)));
        }
    }
}

[TestClass]
public sealed class ConflictMergeOnDiskTests() : ConflictMergeTests(StorageKind.Disk)
{
    [TestMethod]
    [DataRow("Fiche (copie en conflit de PORTABLE 2026-11-27).md", "Fiche.md", "PORTABLE")]
    [DataRow("Fiche (PORTABLE's conflicted copy 2026-11-27).md", "Fiche.md", "PORTABLE")]
    [DataRow("Fiche (conflicted copy 2026-11-27).md", "Fiche.md", null)]
    [DataRow("Fiche (Copie conflictuelle de BUREAU).md", "Fiche.md", "BUREAU")]
    [DataRow("Fiche.sync-conflict-20261127-184000-ABCDEFG.md", "Fiche.md", "ABCDEFG")]
    [DataRow("Fiche_conflict-20261127.md", "Fiche.md", null)]
    [DataRow("f_01M69JFV54D3MA7W49Z91KQBM7-PORTABLE.json", "f_01M69JFV54D3MA7W49Z91KQBM7.json", "PORTABLE")]
    [DataRow("f_01M69JFV54D3MA7W49Z91KQBM7-é.json", "f_01M69JFV54D3MA7W49Z91KQBM7.json", null)]
    public void A_conflict_name_says_its_original_and_where_it_comes_from(string name, string original, string? source) =>
        Assert.AreEqual((original, source), ConflictCopies.Parse(name));

    [TestMethod]
    public void A_name_without_the_mark_is_not_a_copy() => Assert.IsNull(ConflictCopies.Parse("Le conflit israélo-arabe.md"));

    [TestMethod]
    public void A_conflict_record_reads_what_it_wrote_and_keeps_what_it_does_not_know()
    {
        var record = new ConflictRecordFile(
            1, ConflictRecordKind.Tracking, "La mitose", "f_01M69JFV54D3MA7W49Z91KQBM7", VaultPath.Parse(".suivi/fiches/f_01M69JFV54D3MA7W49Z91KQBM7.json"),
            VaultPath.Parse(".suivi/fiches/f_01M69JFV54D3MA7W49Z91KQBM7-PORTABLE.json"), "PORTABLE", Now.Instant, "sha256:a", "sha256:b", false, Now.Instant,
            [new RecordedReview("J0", Now.Day)], [new RecordedReview("J3", Now.Day.AddDays(3))], "J7", Now.Day.AddDays(10), UnknownProperties.None);
        var bytes = record.Write();
        var read = ConflictRecordFile.Read(bytes);
        CollectionAssert.AreEqual(bytes, read.Write());
        Assert.AreEqual("J3", read.Copy.Single().Step);

        var text = Encoding.UTF8.GetString(bytes).Replace("\"format\": 1,", "\"format\": 1,\n  \"plusTard\": true,", StringComparison.Ordinal);
        Assert.Contains("plusTard", Encoding.UTF8.GetString(ConflictRecordFile.Read(Encoding.UTF8.GetBytes(text)).Write()));
        var file = new ConflictRecordFile(1, ConflictRecordKind.File, "A.md", null, VaultPath.Parse("citations/A.md"), VaultPath.Parse("citations/A (1).md"), null, Now.Instant, "x", "y", true, null, [], [], null, null, UnknownProperties.None);
        Assert.AreEqual(file.Write().Length, ConflictRecordFile.Read(file.Write()).Write().Length);
        Assert.AreEqual(ConflictRecordKind.Sheet, ConflictRecordFile.Read(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(file.Write()).Replace("fichier", "fiche", StringComparison.Ordinal))).Kind);
        Assert.ThrowsExactly<VaultFormatException>(() => ConflictRecordFile.Read(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(file.Write()).Replace("fichier", "autre", StringComparison.Ordinal))));
        Assert.ThrowsExactly<VaultFormatException>(() => ConflictRecordFile.Read(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(bytes).Replace("{\n      \"etape\"", "[\n      \"etape\"", StringComparison.Ordinal))));
    }

    [TestMethod]
    public void The_inspector_tells_a_conflict_copy_apart_from_a_duplicate()
    {
        using var folder = TemporaryVault.Empty();
        using (var vault = folder.Initialize(Now))
        {
            vault.CreateSheet("Biologie", "La mitose", Body, Now);
        }
        folder.Write(CopyPath, folder.ReadText(SheetPath) + "\nPlus.\n");

        var inspection = VaultInspector.Inspect(folder.Root);

        Assert.AreEqual("copie-de-conflit", inspection.Findings.Single(finding => finding.Path == CopyPath).Code);
        Assert.IsFalse(inspection.Findings.Any(finding => finding.Code == "doublon"));
    }

    [TestMethod]
    public void A_broken_record_is_left_as_it_is()
    {
        var (folder, _, _) = WithSheetConflictOnDisk();
        using (folder)
        {
            folder.Write(".suivi/corbeille/conflits/01ABC/conflit.json", "{ illisible");
            folder.CreateDirectory(".suivi/corbeille/conflits/01ABD");
            using var vault = folder.Open(Day(11, 28));
            Assert.IsEmpty(vault.SettledConflicts());
            Assert.HasCount(1, vault.HealthDetails().SheetConflicts);
        }
    }

    private static (TemporaryVault, string, string) WithSheetConflictOnDisk()
    {
        var folder = TemporaryVault.Empty();
        string id;
        using (var vault = folder.Initialize(Now))
        {
            id = vault.CreateSheet("Biologie", "La mitose", Body, Now);
        }
        folder.Write(CopyPath, folder.ReadText(SheetPath) + "\nPlus.\n");
        return (folder, id, folder.ReadText(SheetPath));
    }
}

[TestClass]
public sealed class ConflictMergeEncryptedTests() : ConflictMergeTests(StorageKind.Encrypted);
