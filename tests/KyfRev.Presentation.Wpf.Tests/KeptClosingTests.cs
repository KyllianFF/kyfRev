using System.IO;
using System.Text;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Application.UseCases;
using KyfRev.Conversion;
using KyfRev.DesignSystem.Controls;
using KyfRev.Infrastructure.Crypto;
using KyfRev.Infrastructure.Vault.Adapters;
using KyfRev.Infrastructure.Vault.Format;
using KyfRev.Infrastructure.Windows;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;
using KyfRev.Tests.Support;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 60, lot 3 (critères 19 à 23) : le texte d'une fiche qui n'a pas pu être enregistré est gardé à part dans le coffre, kyfRev
/// se ferme, et le texte revient au lancement suivant. De vrais coffres, en clair et chiffrés, la vraie page d'une fiche et la vraie
/// fermeture ; une horloge qui n'avance que quand le disque a fini. La fiche est inventée.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class KeptClosingTests
{
    private const string Witness = "ornithorynque";

    /// <summary>Longue : dans un coffre chiffré, où les fichiers n'ont plus de nom, celui de la fiche se reconnaît à sa taille.</summary>
    private static readonly string Body = "# Mitose\n\n" + string.Concat(Enumerable.Repeat("Un premier paragraphe sur la division.\n", 400));

    private static readonly string Mine = Body + "Ma suite, un " + Witness + ".\n";
    private static readonly string Elsewhere = Body + "Un texte venu d'ailleurs.\n";

    /// <summary>Critères 19 et 21 : tenue trente secondes, kyfRev se ferme à cinq sans rien demander ; au retour, tout est à sa place.</summary>
    [STATestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void A_sheet_held_thirty_seconds_closes_without_a_question_and_its_text_is_written_at_the_next_launch(bool encrypted)
    {
        using var scene = new Scene(encrypted);
        scene.Write(Mine);
        using (scene.Hold())
        {
            Assert.IsFalse(scene.Flow.Request());
            scene.Pass(TimeSpan.FromSeconds(4.8));
            Assert.AreEqual(0, scene.Closes, "kyfRev insiste d'abord : la fiche peut se libérer");
            Assert.IsTrue(scene.Flow.IsWaiting);
            scene.Pass(TimeSpan.FromSeconds(0.4));
            Assert.AreEqual(1, scene.Closes);
            Assert.AreEqual(0, scene.Dialogs, "sans question");
            Assert.IsTrue(scene.HasCopy);
            if (encrypted)
            {
                scene.AssertNowhere(Witness);
            }
            Assert.AreEqual(Body, scene.OnDisk());
            scene.Quit();
        }

        var back = scene.Launch();

        Assert.AreEqual($"Le texte de « {ClosingText.Isolated("Mitose")} », resté en attente à la fermeture, est maintenant enregistré.", KeptLines.NoticeOf(back));
        Assert.IsNull(KeptLines.LineOf(scene.App.Editing.KeptToChoose().Value), "rien à dire dans Aujourd'hui");
        Assert.AreEqual(Mine, scene.OnDisk());
        CollectionAssert.Contains(scene.History(), Body);
        Assert.IsFalse(scene.HasCopy);
        if (encrypted)
        {
            scene.AssertNowhere(Witness);
        }
    }

    public enum Choice
    {
        KeepMine,
        ReloadDisk,
        CompareThenKeepMine,
        CompareThenReloadDisk,
    }

    /// <summary>
    /// Critère 20 : la fiche a changé depuis, que ce soit après la fermeture ou avant (un conflit). L'écriture s'ouvre sur le conflit,
    /// daté ; quel que soit le choix, l'autre texte est dans l'historique, et rien ne revient ensuite.
    /// </summary>
    [STATestMethod]
    [DataRow(false, false, Choice.KeepMine)]
    [DataRow(false, false, Choice.ReloadDisk)]
    [DataRow(false, false, Choice.CompareThenKeepMine)]
    [DataRow(false, false, Choice.CompareThenReloadDisk)]
    [DataRow(false, true, Choice.KeepMine)]
    [DataRow(false, true, Choice.ReloadDisk)]
    [DataRow(true, false, Choice.KeepMine)]
    [DataRow(true, false, Choice.ReloadDisk)]
    [DataRow(true, true, Choice.KeepMine)]
    [DataRow(true, true, Choice.ReloadDisk)]
    public void A_sheet_changed_since_opens_on_the_choice_and_no_version_is_lost(bool encrypted, bool before, Choice choice)
    {
        using var scene = new Scene(encrypted);
        scene.Write(Mine);
        if (before)
        {
            scene.Change(Elsewhere);
            Assert.IsFalse(scene.Flow.Request());
            scene.Pass(TimeSpan.FromSeconds(0.2));
            Assert.AreEqual(1, scene.Closes, "deux versions ne se règlent pas en attendant : tout de suite");
            scene.Quit();
        }
        else
        {
            using (scene.Hold())
            {
                scene.CloseAfterFiveSeconds();
                scene.Quit();
            }
            scene.Change(Elsewhere);
        }
        Assert.AreEqual(0, scene.Dialogs);

        var back = scene.Launch();

        var said = $"« {ClosingText.Isolated("Mitose")} » a un texte en attente, et la fiche a changé depuis.";
        Assert.AreEqual(said, KeptLines.NoticeOf(back));
        Assert.AreEqual(said, KeptLines.LineOf(scene.App.Editing.KeptToChoose().Value));
        Assert.AreEqual(Elsewhere, scene.OnDisk(), "la fiche n'est pas touchée sans qu'on ait choisi");
        scene.OpenSheet();
        Assert.IsTrue(scene.Editor.HasConflict);
        Assert.AreEqual(EditingText.KeptConflictOf(back.ToChoose.Single().At), scene.Editor.ConflictMessage);
        StringAssert.Contains(scene.Surface.Text, Witness, StringComparison.Ordinal);
        if (choice is Choice.CompareThenKeepMine or Choice.CompareThenReloadDisk)
        {
            Scene.Run(scene.Editor.CompareConflictCommand.ExecuteAsync(null));
            Assert.IsTrue(scene.Editor.IsComparingConflict);
        }
        var keeps = choice is Choice.KeepMine or Choice.CompareThenKeepMine;

        Scene.Run(keeps ? scene.Editor.KeepMineCommand.ExecuteAsync(null) : scene.Editor.ReloadDiskCommand.ExecuteAsync(null));

        Assert.AreEqual(keeps ? Mine : Elsewhere, scene.OnDisk());
        CollectionAssert.Contains(scene.History(), keeps ? Elsewhere : Mine);
        Assert.IsFalse(scene.HasCopy);
        Assert.IsNull(KeptLines.LineOf(scene.App.Editing.KeptToChoose().Value));
        scene.CloseAtOnce();
        scene.Quit();
        Assert.IsNull(KeptLines.NoticeOf(scene.Launch()), "l'autre texte ne revient pas");
        Assert.AreEqual(keeps ? Mine : Elsewhere, scene.OnDisk());
    }

    /// <summary>Critère 20, sans choisir : le texte attend toujours au lancement d'après.</summary>
    [STATestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void A_choice_not_made_waits_for_the_launch_after(bool encrypted)
    {
        using var scene = new Scene(encrypted);
        scene.Write(Mine);
        scene.Change(Elsewhere);
        scene.CloseAtOnce();
        scene.Quit();
        var first = scene.Launch().ToChoose.Single();
        scene.OpenSheet();
        scene.CloseAtOnce();
        scene.Quit();

        var again = scene.Launch().ToChoose.Single();

        Assert.AreEqual(first, again);
        Assert.AreEqual(0, scene.Dialogs);
        Assert.AreEqual(Elsewhere, scene.OnDisk());
    }

    /// <summary>
    /// Critère 21 : coffre chiffré ; ni le texte, ni le titre dans le journal ; ni le texte en clair dans un seul fichier du dossier,
    /// avant la fermeture, pendant, après, et au retour, un disque qui refuse compris.
    /// </summary>
    [STATestMethod]
    public void Nothing_of_the_text_is_ever_readable_in_an_encrypted_vault_nor_in_the_log()
    {
        using var scene = new Scene(encrypted: true);
        scene.Write(Mine);
        using (scene.Hold())
        {
            Scene.Run(scene.Editor.SaveAsync());
            Assert.IsTrue(scene.HasCopy);
            scene.AssertNowhere(Witness);
            // Tout est refusé, avec une erreur qui cite le texte : elle ne va pas au journal non plus.
            scene.Disk.Failure = _ => new IOException(Witness, SharingViolation);
            scene.Write(Mine + "Encore.\n");
            Assert.IsFalse(scene.Flow.Request());
            scene.Pass(TimeSpan.FromSeconds(5.2));
            Assert.IsTrue(scene.Flow.IsDialogOpen);
            scene.AssertNowhere(Witness);
            scene.Disk.Failure = null;
            scene.Pass(LeavingFlow.RetryGap + TimeSpan.FromSeconds(0.2));
            Assert.AreEqual(1, scene.Closes);
            scene.Quit();
        }
        scene.AssertNowhere(Witness);
        scene.Launch();
        scene.AssertNowhere(Witness);
        Assert.IsTrue(File.Exists(scene.LogFile), "le journal est bien tenu");
        Assert.DoesNotContain("Mitose", File.ReadAllText(scene.LogFile));
    }

    /// <summary>
    /// Critère 22 : arrêté de force après un échec. Le coffre est pris tel qu'il est à cet instant, sans fermer kyfRev : c'est ce
    /// qu'un arrêt brutal laisse sur le disque.
    /// </summary>
    [STATestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void A_process_killed_after_a_refused_save_gives_the_text_back_at_the_next_launch(bool encrypted)
    {
        using var scene = new Scene(encrypted);
        scene.Write(Mine);
        using (scene.Hold())
        {
            Scene.Run(scene.Editor.SaveAsync());
            Assert.AreEqual(SaveState.Failed, scene.Editor.State);
        }

        var back = scene.LaunchOnWhatIsLeft();

        Assert.AreEqual("Mitose", back.Saved.Single());
        Assert.AreEqual(Mine, scene.OnDisk());
        CollectionAssert.Contains(scene.History(), Body);
    }

    /// <summary>Critère 23 : le coffre refuse la copie. Le message du lot 1, et kyfRev reste ouvert ; dès qu'elle passe, il se ferme.</summary>
    [STATestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void When_the_vault_refuses_the_copy_the_message_comes_and_kyfRev_stays_open_until_it_can(bool encrypted)
    {
        using var scene = new Scene(encrypted);
        scene.Write(Mine);
        scene.Disk.Failure = scene.RefuseTheCopy;
        using var held = scene.Hold();

        Assert.IsFalse(scene.Flow.Request());
        scene.Pass(TimeSpan.FromSeconds(5.2));
        Assert.IsTrue(scene.Flow.IsDialogOpen);
        Assert.AreEqual(ClosingText.Of(new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.Held)).Text, scene.Flow.DialogMessage);
        scene.Pass(TimeSpan.FromSeconds(10));
        Assert.AreEqual(0, scene.Closes, "kyfRev reste ouvert");

        scene.Disk.Failure = null;
        scene.Pass(LeavingFlow.RetryGap + TimeSpan.FromSeconds(0.2));
        Assert.AreEqual(1, scene.Closes);
        Assert.IsTrue(scene.HasCopy);
    }

    /// <summary>Critère 23 : le disque plein refuse la fiche et sa copie ; de la place revient, tout s'enregistre.</summary>
    [STATestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void A_full_disk_keeps_kyfRev_open_and_the_text_is_saved_once_there_is_room(bool encrypted)
    {
        using var scene = new Scene(encrypted);
        scene.Write(Mine);
        scene.Disk.Failure = _ => new IOException("plein", unchecked((int)0x80070070));

        Assert.IsFalse(scene.Flow.Request());
        scene.Pass(TimeSpan.FromSeconds(5.2));
        Assert.IsTrue(scene.Flow.IsDialogOpen);
        Assert.AreEqual(ClosingText.Of(new Unsaved(UnsavedKind.Sheet, "Mitose", UnsavedCause.DiskFull)).Text, scene.Flow.DialogMessage);
        Assert.AreEqual(0, scene.Closes);

        scene.Disk.Failure = null;
        scene.Pass(LeavingFlow.RetryGap + TimeSpan.FromSeconds(0.2));
        Assert.AreEqual(1, scene.Closes);
        Assert.AreEqual(Mine, scene.OnDisk());
        Assert.IsFalse(scene.HasCopy);
    }

    /// <summary>« Fermer sans enregistrer » après le message : le texte va dans l'historique, et une copie d'avant ne revient pas.</summary>
    [STATestMethod]
    public void A_text_left_on_purpose_does_not_come_back()
    {
        using var scene = new Scene(encrypted: false);
        scene.Write(Mine);
        using (scene.Hold())
        {
            // Une première copie passe ; le texte change, et la suivante est refusée : elle est périmée.
            Scene.Run(scene.Editor.SaveAsync());
            Assert.IsTrue(scene.HasCopy);
            scene.Write(Mine + "Encore.\n");
            scene.Disk.Failure = scene.RefuseTheCopy;
            Assert.IsFalse(scene.Flow.Request());
            scene.Pass(TimeSpan.FromSeconds(5.2));
            Assert.IsTrue(scene.Flow.IsDialogOpen, "une copie périmée ne suffit pas pour se fermer");
            scene.Flow.Answer(DialogChoice.Secondary);
            scene.Pass(TimeSpan.FromSeconds(0.5));
            Assert.AreEqual(1, scene.Closes);
            scene.Quit();
        }
        scene.Disk.Failure = null;

        var back = scene.Launch();

        Assert.IsNull(KeptLines.NoticeOf(back));
        Assert.AreEqual(Body, scene.OnDisk(), "rien n'est réécrit dans la fiche");
        CollectionAssert.Contains(scene.History(), Mine + "Encore.\n");
    }

    /// <summary>Quitter la fiche demande toujours (lot 2) ; « Continuer sans enregistrer » écarte la copie.</summary>
    [STATestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Leaving_the_sheet_still_asks_and_going_on_without_saving_sets_the_copy_aside(bool encrypted)
    {
        using var scene = new Scene(encrypted);
        scene.Write(Mine);
        using (scene.Hold())
        {
            var elsewhere = scene.Shell.MainNavigation[1];
            scene.Shell.GoTo(elsewhere);
            scene.Pass(TimeSpan.FromSeconds(5.2));
            Assert.IsTrue(scene.Flow.IsDialogOpen, "la copie ne reviendrait pas d'elle-même en changeant de vue");
            Assert.IsTrue(scene.HasCopy);
            scene.Flow.Answer(DialogChoice.Secondary);
            scene.Pass(TimeSpan.FromSeconds(0.5));
            Assert.AreSame(elsewhere, scene.Shell.Current);
        }
        Assert.IsFalse(scene.HasCopy);
        CollectionAssert.Contains(scene.History(), Mine);
        scene.Quit();
        Assert.IsNull(KeptLines.NoticeOf(scene.Launch()));
        Assert.AreEqual(Body, scene.OnDisk());
    }

    /// <summary>L'historique refuse le texte qu'on laisse : sa copie est effacée quand même, puisqu'on a choisi de partir sans lui.</summary>
    [STATestMethod]
    public void A_text_left_whose_history_refuses_it_does_not_come_back_either()
    {
        using var scene = new Scene(encrypted: false);
        scene.Write(Mine);
        using (scene.Hold())
        {
            scene.Shell.GoTo(scene.Shell.MainNavigation[1]);
            scene.Pass(TimeSpan.FromSeconds(5.2));
            Assert.IsTrue(scene.Flow.IsDialogOpen && scene.HasCopy);
            scene.Disk.Failure = path => path.Contains("versions", StringComparison.OrdinalIgnoreCase) ? new IOException("tenu", SharingViolation) : null;
            scene.Flow.Answer(DialogChoice.Secondary);
            scene.Pass(TimeSpan.FromSeconds(0.5));
        }

        Assert.IsFalse(scene.HasCopy);
        Assert.AreEqual(1, scene.Dialogs, "aucune autre question");
        scene.Disk.Failure = null;
        scene.Quit();
        Assert.IsNull(KeptLines.NoticeOf(scene.Launch()));
        Assert.AreEqual(Body, scene.OnDisk());
    }

    /// <summary>
    /// La fiche a disparu, ou n'est plus elle : le lancement suivant ne saurait pas où rendre le texte. Il n'est pas tenu pour gardé,
    /// et le message vient.
    /// </summary>
    [STATestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    public void A_sheet_that_is_no_longer_there_is_never_taken_for_kept(bool encrypted, bool replaced)
    {
        using var scene = new Scene(encrypted);
        scene.Write(Mine);
        scene.LoseTheSheet(replaced);

        Assert.IsFalse(scene.Flow.Request());
        scene.Pass(TimeSpan.FromSeconds(0.5));

        Assert.IsTrue(scene.Flow.IsDialogOpen);
        Assert.AreEqual(0, scene.Closes);
        Assert.IsFalse(scene.Page.Unsaved.Single().IsKept);
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.FromSeconds(0.5));
        Assert.AreEqual(1, scene.Closes);
        CollectionAssert.Contains(scene.History(), Mine, "le texte qu'on laisse est dans l'historique");
        Assert.IsFalse(scene.CopyFileExists);
    }

    /// <summary>Un second fichier au même identifiant, arrivé après la fermeture : rien ne s'écrit, et la ligne d'Aujourd'hui le dit.</summary>
    [STATestMethod]
    public void A_sheet_found_twice_at_the_launch_still_says_that_its_text_waits()
    {
        using var scene = new Scene(encrypted: false);
        scene.Write(Mine);
        using (scene.Hold())
        {
            scene.CloseAfterFiveSeconds();
            scene.Quit();
        }
        var twin = scene.Duplicate();

        var back = scene.Launch();

        Assert.IsNull(KeptLines.NoticeOf(back));
        Assert.AreEqual($"« {ClosingText.Isolated("Mitose")} » a un texte en attente.", KeptLines.LineOf(scene.App.Editing.KeptToChoose().Value));
        scene.Quit();
        File.Delete(twin);
        Assert.AreEqual("Mitose", scene.Launch().Saved.Single(), "le doublon réglé, le texte est rendu");
        Assert.AreEqual(Mine, scene.OnDisk());
    }

    /// <summary>
    /// Un autre poste a gardé un texte pour cette fiche, et la synchronisation l'apporte pendant qu'on écrit ici : la copie d'ici ne
    /// l'écrase pas sans le ranger.
    /// </summary>
    [STATestMethod]
    public void A_copy_from_another_computer_goes_to_the_history_before_mine_takes_its_place()
    {
        const string theirs = "Le texte resté sur l'autre poste.\n";
        using var scene = new Scene(encrypted: false);
        scene.Write(Mine);
        scene.Change(Elsewhere);
        scene.BringCopy(theirs);

        var read = scene.Page.OnDiskChangedAsync(new DiskChanges([scene.Sheet], [], false));
        Scene.Run(read);

        Assert.IsTrue(scene.Editor.HasConflict);
        CollectionAssert.Contains(scene.History(), theirs);
        Assert.AreEqual(Mine, scene.App.Editing.KeptToChoose().Value.Single().Body);
    }

    /// <summary>La copie d'un autre poste a pris la place de la mienne sans que l'écriture le sache : relue avant de fermer.</summary>
    [STATestMethod]
    public void A_copy_replaced_from_elsewhere_is_noticed_before_closing()
    {
        const string theirs = "Le texte resté sur l'autre poste.\n";
        using var scene = new Scene(encrypted: false);
        scene.Write(Mine);
        using (scene.Hold())
        {
            Scene.Run(scene.Editor.SaveAsync());
            Assert.IsTrue(scene.HasCopy);
            scene.BringCopy(theirs);

            scene.CloseAfterFiveSeconds();

            Assert.AreEqual(0, scene.Dialogs);
            CollectionAssert.Contains(scene.History(), theirs);
            scene.Quit();
        }
        Assert.AreEqual("Mitose", scene.Launch().Saved.Single());
        Assert.AreEqual(Mine, scene.OnDisk());
    }

    /// <summary>
    /// Une longue opération tient le coffre, et l'on ferme sans enregistrer : tout de suite, et ni l'essai ni la copie qui attendaient
    /// derrière elle ne font revenir ce texte.
    /// </summary>
    [STATestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void A_text_left_while_the_vault_is_busy_never_comes_back(bool encrypted, bool copied)
    {
        using var scene = new Scene(encrypted);
        scene.Write(Mine);
        using (scene.Hold())
        {
            if (copied)
            {
                Scene.Run(scene.Editor.SaveAsync());
                Assert.IsTrue(scene.HasCopy);
                scene.Write(Mine + "Encore.\n");
            }
            using (var hold = new VaultHold(scene.App))
            {
                Assert.IsFalse(scene.Flow.Request());
                scene.PassWithoutWaiting(TimeSpan.FromSeconds(6));
                Assert.IsTrue(scene.Flow.IsDialogOpen);
                scene.Flow.Answer(DialogChoice.Secondary);
                scene.PassWithoutWaiting(TimeSpan.FromSeconds(0.2));
                Assert.AreEqual(1, scene.Closes, "la longue opération ne retient personne");
                hold.Release();
                if (copied)
                {
                    // kyfRev s'arrête aussitôt : ce qui était promis au coffre se fait avant qu'il se ferme.
                    scene.Quit();
                }
            }
            if (!copied)
            {
                scene.Settle();
                scene.Pass(TimeSpan.FromSeconds(3));
                scene.Quit();
            }
        }

        Assert.IsNull(KeptLines.NoticeOf(scene.Launch()));
        Assert.IsFalse(scene.HasCopy);
        Assert.AreEqual(Body, scene.OnDisk());
        CollectionAssert.Contains(scene.History(), copied ? Mine + "Encore.\n" : Mine);
    }

    /// <summary>De même en quittant la fiche : « Continuer sans enregistrer » vaut aussi pour ce qui attendait le coffre.</summary>
    [STATestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Going_on_while_the_vault_is_busy_never_brings_the_text_back(bool encrypted)
    {
        using var scene = new Scene(encrypted);
        scene.Write(Mine);
        var elsewhere = scene.Shell.MainNavigation[1];
        using (scene.Hold())
        {
            using (var hold = new VaultHold(scene.App))
            {
                scene.Shell.GoTo(elsewhere);
                scene.PassWithoutWaiting(TimeSpan.FromSeconds(6));
                Assert.IsTrue(scene.Flow.IsDialogOpen);
                scene.Flow.Answer(DialogChoice.Secondary);
                scene.PassWithoutWaiting(TimeSpan.FromSeconds(0.2));
                Assert.AreSame(elsewhere, scene.Shell.Current);
                hold.Release();
            }
            scene.Settle();
            scene.Pass(TimeSpan.FromSeconds(3));
            Assert.IsFalse(scene.HasCopy);
            scene.Quit();
        }

        Assert.IsNull(KeptLines.NoticeOf(scene.Launch()));
        Assert.AreEqual(Body, scene.OnDisk());
        CollectionAssert.Contains(scene.History(), Mine);
    }

    /// <summary>La copie est en train de s'écrire, sur un disque lent, quand on choisit de partir sans ce texte : elle s'efface après.</summary>
    [STATestMethod]
    public void A_copy_being_written_when_the_text_is_left_goes_too()
    {
        using var scene = new Scene(encrypted: false);
        scene.Write(Mine);
        using var writing = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        scene.Disk.Failure = path =>
        {
            if (path.EndsWith(scene.Sheet + ".json", StringComparison.Ordinal) && path.Contains("en-attente", StringComparison.Ordinal) && !release.IsSet)
            {
                writing.Set();
                release.Wait(TimeSpan.FromSeconds(20));
            }
            return null;
        };
        using (scene.Hold())
        {
            Assert.IsFalse(scene.Flow.Request());
            UiThread.Until(() => writing.IsSet);
            scene.PassWithoutWaiting(TimeSpan.FromSeconds(6));
            Assert.IsTrue(scene.Flow.IsDialogOpen);
            scene.Flow.Answer(DialogChoice.Secondary);
            scene.PassWithoutWaiting(TimeSpan.FromSeconds(0.2));
            Assert.AreEqual(1, scene.Closes);
            release.Set();
            scene.Settle();
            scene.Pass(TimeSpan.FromSeconds(1));
            Assert.IsFalse(scene.HasCopy);
            scene.Quit();
        }

        Assert.IsNull(KeptLines.NoticeOf(scene.Launch()));
        Assert.AreEqual(Body, scene.OnDisk());
    }

    /// <summary>Aucune copie n'a pu se faire, et l'on ferme sans enregistrer : l'historique reçoit le texte ; s'il refuse, on part quand même.</summary>
    [STATestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void A_text_left_without_any_copy_goes_to_the_history_if_the_vault_can(bool refused)
    {
        using var scene = new Scene(encrypted: false);
        scene.Write(Mine);
        scene.Disk.Failure = path => refused && path.Contains("versions", StringComparison.OrdinalIgnoreCase) ? new IOException("tenu", SharingViolation) : scene.RefuseTheCopy(path);
        using var held = scene.Hold();
        Assert.IsFalse(scene.Flow.Request());
        scene.Pass(TimeSpan.FromSeconds(5.2));
        Assert.IsTrue(scene.Flow.IsDialogOpen);

        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.FromSeconds(0.5));

        Assert.AreEqual(1, scene.Closes);
        Assert.AreEqual(1, scene.Dialogs, "aucune autre question");
        Assert.AreEqual(refused ? 0 : 1, scene.History().Count(text => text == Mine));
    }

    /// <summary>Un texte laissé, puis une frappe de plus : c'est un nouveau texte, et il se garde.</summary>
    [STATestMethod]
    public void A_key_stroke_after_a_text_was_left_is_kept_again()
    {
        using var scene = new Scene(encrypted: false);
        scene.Write(Mine);
        using var held = scene.Hold();
        Scene.Run(scene.Editor.SaveAsync());
        Assert.IsNull(scene.LetGo());
        Assert.IsFalse(scene.HasCopy);
        Scene.Run(scene.Editor.SaveAsync());
        Assert.IsFalse(scene.HasCopy, "laissé : aucun essai ne le garde de nouveau");

        scene.Write(Mine + "Encore.\n");
        Scene.Run(scene.Editor.SaveAsync());

        Assert.IsTrue(scene.HasCopy);
    }

    /// <summary>Un échec, puis le texte d'avant : la copie s'en va avec lui. Un échec, puis un enregistrement : elle aussi.</summary>
    [STATestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void The_copy_goes_once_the_sheet_holds_the_text(bool undone)
    {
        using var scene = new Scene(encrypted: false);
        scene.Write(Mine);
        using (scene.Hold())
        {
            Scene.Run(scene.Editor.SaveAsync());
            Assert.IsTrue(scene.HasCopy);
            if (undone)
            {
                scene.Write(Body);
                Scene.Run(scene.Editor.SaveAsync());
                Assert.IsFalse(scene.HasCopy, "revenu au texte du disque : la fiche, encore tenue, n'a rien à recevoir");
            }
        }
        Scene.Run(scene.Editor.SaveAsync());

        Assert.AreEqual(undone ? Body : Mine, scene.OnDisk());
        Assert.IsFalse(scene.HasCopy);
    }

    /// <summary>« Garder ma version », puis un refus : la copie repart de la fiche telle qu'elle est maintenant, et s'enregistre au retour.</summary>
    [STATestMethod]
    public void Keeping_mine_on_a_held_sheet_writes_it_at_the_next_launch_without_asking_again()
    {
        using var scene = new Scene(encrypted: false);
        scene.Write(Mine);
        scene.Change(Elsewhere);
        Scene.Run(scene.Editor.SaveAsync());
        Assert.IsTrue(scene.Editor.HasConflict);
        using (scene.Hold())
        {
            Scene.Run(scene.Editor.KeepMineCommand.ExecuteAsync(null));
            Assert.AreEqual(SaveState.Failed, scene.Editor.State);
            scene.CloseAfterFiveSeconds();
            scene.Quit();
        }

        var back = scene.Launch();

        Assert.AreEqual("Mitose", back.Saved.Single(), "le choix était fait : pas de second conflit");
        Assert.AreEqual(Mine, scene.OnDisk());
        CollectionAssert.Contains(scene.History(), Elsewhere);
    }

    /// <summary>L'écriture ne répond plus : sa copie ne dit peut-être pas tout, et kyfRev ne se ferme pas dessus sans le dire.</summary>
    [STATestMethod]
    public void A_frozen_editor_is_never_taken_for_kept()
    {
        using var scene = new Scene(encrypted: false);
        scene.Write(Mine);
        using var held = scene.Hold();
        Scene.Run(scene.Editor.SaveAsync());
        Assert.IsTrue(scene.Page.Unsaved.Single().IsKept);

        scene.Surface.Type("Une ligne que kyfRev ne connaît pas.\n");
        scene.Surface.Answers = false;

        Assert.IsFalse(scene.Page.Unsaved.Any(item => item.IsKept));
        Assert.IsFalse(scene.Flow.Request());
        scene.Pass(TimeSpan.FromSeconds(12));
        Assert.IsTrue(scene.Flow.IsDialogOpen);
        Assert.AreEqual(0, scene.Closes);
    }

    /// <summary>Le coffre occupé à l'échéance : ce que kyfRev sait n'est qu'un relevé, il ne s'y fie pas.</summary>
    [STATestMethod]
    public void A_busy_vault_at_the_deadline_asks_even_with_a_copy()
    {
        using var scene = new Scene(encrypted: false);
        scene.Write(Mine);
        using var held = scene.Hold();
        Scene.Run(scene.Editor.SaveAsync());
        using (var hold = new VaultHold(scene.App))
        {
            Assert.IsFalse(scene.Flow.Request());
            scene.PassWithoutWaiting(TimeSpan.FromSeconds(6));
            Assert.IsTrue(scene.Flow.IsDialogOpen);
            Assert.AreEqual(0, scene.Closes);
            hold.Release();
        }
        scene.Settle();
        scene.Pass(LeavingFlow.RetryGap + TimeSpan.FromSeconds(0.5));
        Assert.AreEqual(1, scene.Closes, "le coffre répond, la copie est à jour : il se ferme");
    }

    /// <summary>Windows s'arrête : trois secondes, puis kyfRev accepte, puisque tout ce qui reste est gardé.</summary>
    [STATestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Windows_may_end_the_session_at_three_seconds_only_if_the_text_is_kept(bool kept)
    {
        using var scene = new Scene(encrypted: false);
        scene.Write(Mine);
        using var held = scene.Hold();
        if (!kept)
        {
            scene.Disk.Failure = scene.RefuseTheCopy;
        }
        // Windows attend sa réponse pendant que le fil de l'interface tourne : le temps passe depuis là.
        var clock = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
        clock.Tick += (_, _) =>
        {
            if (scene.IsIdle)
            {
                scene.Time.Advance(TimeSpan.FromMilliseconds(100));
            }
        };
        clock.Start();
        var from = scene.Time.Now;

        var accepted = scene.Flow.SaveBeforeSessionEnds();

        clock.Stop();
        Assert.AreEqual(kept, accepted);
        Assert.IsLessThan(TimeSpan.FromSeconds(3.5), scene.Time.Now - from);
        Assert.IsFalse(scene.Flow.IsDialogOpen, "rien ne s'ouvre tant que Windows attend");
        Assert.AreEqual(kept, scene.HasCopy);
    }

    /// <summary>Une fiche gardée et une définition refusée : le message ne nomme que la définition.</summary>
    [STATestMethod]
    public void Only_what_is_not_kept_is_named()
    {
        using var scene = new Scene(encrypted: false);
        scene.Write(Mine);
        var definition = new Unsaved(UnsavedKind.Definition, "Aire", UnsavedCause.Refused);
        scene.Draft.Left.Add(definition);
        using var held = scene.Hold();

        Assert.IsFalse(scene.Flow.Request());
        scene.Pass(TimeSpan.FromSeconds(5.5));

        Assert.IsTrue(scene.Flow.IsDialogOpen);
        Assert.AreEqual(ClosingText.Of(definition).Text, scene.Flow.DialogMessage);
        scene.Flow.Answer(DialogChoice.Secondary);
        scene.Pass(TimeSpan.FromSeconds(0.5));
        Assert.AreEqual(1, scene.Closes, "la fiche ne demande rien ensuite");
        Assert.IsTrue(scene.HasCopy, "et sa copie reste : on n'a pas choisi de la laisser");
    }

    /// <summary>Encore tenue au retour : la copie attend, et passer à l'écriture une fois la fiche libre l'enregistre.</summary>
    [STATestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void A_sheet_still_held_at_the_launch_is_written_when_its_writing_opens(bool encrypted)
    {
        using var scene = new Scene(encrypted);
        scene.Write(Mine);
        using (scene.Hold())
        {
            scene.CloseAfterFiveSeconds();
            scene.Quit();
            var back = scene.Launch();
            Assert.IsNull(KeptLines.NoticeOf(back), "aucun avis : la ligne d'Aujourd'hui suffit");
            Assert.AreEqual($"« {ClosingText.Isolated("Mitose")} » a un texte en attente.", KeptLines.LineOf(scene.App.Editing.KeptToChoose().Value));
        }

        scene.OpenSheet();
        Assert.IsFalse(scene.Editor.HasConflict);
        StringAssert.Contains(scene.Surface.Text, Witness, StringComparison.Ordinal);
        Scene.Run(scene.Editor.SaveAsync());

        Assert.AreEqual(Mine, scene.OnDisk());
        Assert.IsFalse(scene.HasCopy);
    }

    [TestMethod]
    public void The_date_of_the_kept_text_is_the_local_one()
    {
        var zone = TimeZoneInfo.Local;
        DateTimeOffset At(int month, int day, int hour, int minute)
        {
            var local = new DateTime(2026, month, day, hour, minute, 0, DateTimeKind.Unspecified);
            return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
        }
        Assert.AreEqual(
            "Votre texte du 17 décembre à 18 h 42 n'avait pas pu être enregistré, et la fiche a changé depuis. Choisissez la version à garder, l'autre va dans l'historique.",
            EditingText.KeptConflictOf(At(12, 17, 18, 42)));
        StringAssert.StartsWith(EditingText.KeptConflictOf(At(10, 1, 7, 5)), "Votre texte du 1er octobre à 7 h 05 n'avait pas pu", StringComparison.Ordinal);
    }

    /// <summary>Le code de Windows pour « utilisé par un autre programme ».</summary>
    private const int SharingViolation = unchecked((int)0x80070020);

    /// <summary>Un coffre d'essai et sa fiche, kyfRev assemblé dessus, la fiche en écriture, et la vraie fermeture.</summary>
    private sealed class Scene : IDisposable
    {
        private readonly UiThread _ui = new();
        private readonly TestVaults _vaults;
        private readonly bool _encrypted;
        private string _root;
        private Counted _view = null!;
        private readonly DiagnosticLog _logs;

        public Scene(bool encrypted)
        {
            _encrypted = encrypted;
            _vaults = new TestVaults(AppMode.Development, Time);
            _root = _vaults.PathOf("Coffre");
            _logs = new DiagnosticLog(LogFolder, _vaults.Root, Time);
            if (encrypted)
            {
                _vaults.CreateEncryptedVault(_root);
            }
            else
            {
                _vaults.CreateVault("Coffre");
            }
            App = NewApplication();
            Open();
            Sheet = App.Sheets.Create("Biologie", "Mitose", null).Value;
            Assert.IsTrue(App.Editing.Save(Sheet, Body, App.Sheets.Open(Sheet).Value.Fingerprint, 1).Succeeded);
            SheetFile = encrypted
                ? Directory.EnumerateFiles(_root, "*.kyf", SearchOption.AllDirectories).MaxBy(file => new FileInfo(file).Length)!
                : Path.Combine(_root, "fiches", "Biologie", "Mitose.md");
            OpenSheet();
        }

        public ManualTime Time { get; } = new(ClosingFlowTests.Scene.Start);

        public FailingDisk Disk { get; } = new();

        public KyfRevApplication App { get; private set; }

        public string Sheet { get; }

        public ShellViewModel Shell { get; private set; } = null!;

        public LeavingFlow Flow { get; private set; } = null!;

        public SheetPageViewModel Page { get; private set; } = null!;

        public SheetEditorViewModel Editor => Page.Editor!;

        public UnansweredSyncTests.SlowSurface Surface { get; private set; } = null!;

        public ClosingFlowTests.FakeView Draft { get; } = new();

        public int Closes { get; private set; }

        /// <summary>Combien de fois le message s'est ouvert.</summary>
        public int Dialogs { get; private set; }

        /// <summary>Le coffre garde une copie du texte : son fichier est là ; dans un coffre chiffré, l'écriture la reprendrait.</summary>
        public bool HasCopy => _encrypted ? App.Sheets.Open(Sheet).Value.Kept is not null : CopyFileExists;

        /// <summary>
        /// Le fichier de la copie, regardé sur le disque : la fiche peut avoir disparu. Coffre en clair seulement. Le coffre fait
        /// d'abord ce qui lui a été promis, que personne n'attend.
        /// </summary>
        public bool CopyFileExists
        {
            get
            {
                _ = App.Host.Use(_ => 0);
                return File.Exists(CopyFile);
            }
        }

        private string CopyFile => Path.Combine(_root, ".suivi", "en-attente", Sheet + ".json");

        /// <summary>La fiche disparaît du disque, ou un fichier sans en-tête prend sa place.</summary>
        public void LoseTheSheet(bool replaced)
        {
            File.Delete(SheetFile);
            if (replaced)
            {
                File.WriteAllText(SheetFile, "Un fichier sans en-tête.\n");
            }
        }

        /// <summary>Un second fichier de la même fiche, à côté d'elle.</summary>
        public string Duplicate()
        {
            var twin = Path.Combine(Path.GetDirectoryName(SheetFile)!, "Mitose bis.md");
            File.Copy(SheetFile, twin);
            return twin;
        }

        /// <summary>La synchronisation apporte le texte qu'un autre poste gardait pour cette fiche.</summary>
        public void BringCopy(string body)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CopyFile)!);
            File.WriteAllBytes(CopyFile, new KeptTextFile(1, Sheet, "sha256:aa", Time.Now, body, UnknownProperties.None).Write());
        }

        /// <summary>La page laisse son texte, comme au message.</summary>
        public Unsaved? LetGo()
        {
            var leaving = _view.LetGoAsync(Page.Unsaved.Single());
            Run(leaving);
            return leaving.Result;
        }

        /// <summary>Le disque refuse la copie : son dossier ; dans un coffre chiffré, où rien ne la distingue, toute écriture.</summary>
        public IOException? RefuseTheCopy(string path) =>
            _encrypted || path.Contains("en-attente", StringComparison.OrdinalIgnoreCase) ? new IOException("tenu", SharingViolation) : null;

        public string LogFile => Directory.EnumerateFiles(LogFolder, "*", SearchOption.AllDirectories).FirstOrDefault() ?? string.Empty;

        private string LogFolder => _vaults.PathOf("Journal");

        /// <summary>Le fichier de la fiche ; chiffré, son objet, qui reste le même d'un enregistrement à l'autre.</summary>
        private string SheetFile { get; }

        /// <summary>Aucun travail de la page n'est en cours : le temps peut passer.</summary>
        public bool IsIdle => _view.Started == _view.Done;

        /// <summary>La fiche en écriture, dans une coquille neuve, avec sa fermeture.</summary>
        public void OpenSheet()
        {
            var test = new TestShell();
            Shell = new ShellViewModel(CorePages.All(new Dictionary<string, object> { [CorePages.Definitions] = Draft }), test.Appearance, test.Gallery);
            Page = new SheetPageViewModel(App.Sheets, App.Annotations, (kind, id, state) => new ReviewBarViewModel(App.Reviews, App.Reminders, App.Sheets, Time, kind, id, state), Sheet, () => { }, _ => { }, new RecordingLinks(), sheet => new SheetEditorViewModel(sheet, App.Editing, App.Sheets, new EditorEnvironment(new FakeSpelling(), FakeEnvironment.WebData, true)));
            Page.LoadCommand.Execute(null);
            UiThread.Until(() => !Page.IsLoading && !Page.LoadCommand.IsRunning);
            Page.ToggleWritingCommand.Execute(null);
            UiThread.Until(() => Page.Editor is not null);
            Editor.SaveDelay = TimeSpan.FromHours(1);
            Surface = new UnansweredSyncTests.SlowSurface();
            Editor.Attach(Surface, () => null);
            _view = new Counted(Page);
            Shell.Navigate(new NavigationItem("fiche", "Mitose", Icons.Document, int.MaxValue, _view));
            var log = _logs.CreateLogger("Fermeture");
            Flow = new LeavingFlow(Shell, () => [Draft], Time, () => App.Host.IsBusy)
            {
                CloseWindow = () => Closes++,
                Report = incident => DiagnosticLog.ClosingTrouble(log, incident),
            };
            Shell.Leaving = Flow;
            Flow.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(LeavingFlow.IsDialogOpen) && Flow.IsDialogOpen)
                {
                    Dialogs++;
                }
            };
        }

        /// <summary>Le texte de la fiche, tel que l'écriture le tient ; pas encore enregistré.</summary>
        public void Write(string body)
        {
            Surface.ReplaceAll(body);
            Surface.Type(string.Empty);
        }

        /// <summary>Un autre programme tient la fiche : elle se lit, et ne se remplace pas.</summary>
        public FileStream Hold() => new(SheetFile, FileMode.Open, FileAccess.Read, FileShare.Read);

        /// <summary>Un autre poste écrit dans la fiche : par une session à part, chiffrée comme le coffre, son en-tête gardé.</summary>
        public void Change(string body)
        {
            var other = _vaults.PathOf("Autre poste " + Guid.NewGuid().ToString("N"));
            Copy(_root, other);
            using (var elsewhere = NewApplication())
            {
                Open(elsewhere, other);
                Assert.IsTrue(elsewhere.Editing.Save(Sheet, body, elsewhere.Sheets.Open(Sheet).Value.Fingerprint, 1).Succeeded);
            }
            // Chiffré, l'objet ne va pas sans l'index qui le connaît : la synchronisation apporte les deux.
            if (_encrypted)
            {
                Copy(other, _root);
            }
            else
            {
                File.Copy(Path.Combine(other, Path.GetRelativePath(_root, SheetFile)), SheetFile, overwrite: true);
            }
        }

        public string OnDisk() => App.Sheets.Open(Sheet).Value.Body;

        public List<string> History() => [.. App.Editing.Versions(Sheet).Value.Select(version => App.Editing.ReadVersion(Sheet, version.Name).Value)];

        public static void Run(Task task)
        {
            UiThread.Until(() => task.IsCompleted, TimeSpan.FromSeconds(30));
            task.GetAwaiter().GetResult();
            TestShell.Flush();
        }

        /// <summary>Le temps passe, par dixièmes de seconde ; entre deux, la page finit ce qu'elle fait sur le disque.</summary>
        public void Pass(TimeSpan duration)
        {
            Settle();
            for (var left = duration; left > TimeSpan.Zero; left -= TimeSpan.FromMilliseconds(100))
            {
                Time.Advance(left < TimeSpan.FromMilliseconds(100) ? left : TimeSpan.FromMilliseconds(100));
                Settle();
            }
        }

        /// <summary>Le temps passe alors que le disque n'a pas fini : le coffre est occupé.</summary>
        public void PassWithoutWaiting(TimeSpan duration)
        {
            for (var left = duration; left > TimeSpan.Zero; left -= TimeSpan.FromMilliseconds(100))
            {
                TestShell.Flush();
                Time.Advance(TimeSpan.FromMilliseconds(100));
            }
            TestShell.Flush();
        }

        /// <summary>La page a fini ce qu'elle fait sur le disque, et la fermeture en a pris acte.</summary>
        public void Settle()
        {
            TestShell.Flush();
            UiThread.Until(() => IsIdle, TimeSpan.FromSeconds(30));
            TestShell.Flush();
        }

        public void CloseAfterFiveSeconds()
        {
            var closes = Closes;
            Assert.IsFalse(Flow.Request());
            Pass(TimeSpan.FromSeconds(5.2));
            Assert.AreEqual(closes + 1, Closes);
        }

        public void CloseAtOnce()
        {
            var closes = Closes;
            if (!Flow.Request())
            {
                Pass(TimeSpan.FromSeconds(0.2));
                Assert.AreEqual(closes + 1, Closes);
            }
        }

        /// <summary>kyfRev s'est fermé : le coffre aussi.</summary>
        public void Quit() => App.Dispose();

        /// <summary>Le lancement suivant, deux minutes plus tard : le coffre s'ouvre, et rend ce qu'il gardait.</summary>
        public KeptReturn Launch()
        {
            Time.Advance(TimeSpan.FromMinutes(2));
            App = NewApplication();
            Open();
            var back = App.Editing.ReturnKept();
            Assert.IsTrue(back.Succeeded, back.Error);
            return back.Value;
        }

        /// <summary>Le lancement suivant sur le coffre tel qu'il est en ce moment, kyfRev encore ouvert sur le premier.</summary>
        public KeptReturn LaunchOnWhatIsLeft()
        {
            var left = _vaults.PathOf("Après l'arrêt");
            Copy(_root, left);
            App.Dispose();
            _root = left;
            return Launch();
        }

        /// <summary>Le mot n'est lisible dans aucun fichier du coffre, ni dans le journal.</summary>
        public void AssertNowhere(string word)
        {
            var files = Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories)
                .Concat(Directory.Exists(LogFolder) ? Directory.EnumerateFiles(LogFolder, "*", SearchOption.AllDirectories) : []).ToList();
            Assert.IsGreaterThan(3, files.Count);
            foreach (var file in files)
            {
                if (Path.GetFileName(file) == "verrou")
                {
                    // Tenu par le coffre ouvert, qui n'y écrit rien : sa taille suffit.
                    Assert.IsLessThan(word.Length, new FileInfo(file).Length);
                    continue;
                }
                using var reading = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var bytes = new MemoryStream();
                reading.CopyTo(bytes);
                foreach (var encoding in new[] { Encoding.UTF8, Encoding.Unicode })
                {
                    Assert.IsLessThan(0, bytes.ToArray().AsSpan().IndexOf(encoding.GetBytes(word)), Path.GetFileName(file));
                }
            }
        }

        public void Dispose()
        {
            App.Dispose();
            _logs.Dispose();
            _vaults.Dispose();
            _ui.Dispose();
        }


        private void Open() => Open(App, _root);

        private void Open(KyfRevApplication app, string root) =>
            Assert.AreEqual(root, (_encrypted ? app.Vaults.Unlock(root, VaultSecret.Password(TestVaults.Password), remember: false) : app.Vaults.Open(root)).Vault);

        private KyfRevApplication NewApplication()
        {
            var vaults = new EncryptedVaults(new VaultStore(storage: Disk), storage => new VaultStore(storage: storage, ownsStorage: true), new RememberedKeys(_vaults.LocalData, Disk), Disk, null);
            return new(vaults, new BackupFiles(), new FakeLocations(AppMode.Development, null), Time, _logs, "1.0.0-essai", vaults, new VaultConversions(PasswordKeys.NewPbkdf2()));
        }

        /// <summary>Tout ce qui se lit : le verrou, que kyfRev tient, reste où il est.</summary>
        private static void Copy(string from, string to)
        {
            foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(to, Path.GetRelativePath(from, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                if (!Path.GetFileName(file).Contains("verrou", StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(file, target, overwrite: true);
                }
            }
        }
    }

    /// <summary>La vraie page, dont on compte ce qui lui est demandé et ce qu'elle a fini.</summary>
    private sealed class Counted(SheetPageViewModel page) : ILeaving
    {
        public int Started { get; private set; }

        public int Done { get; private set; }

        public IReadOnlyList<Unsaved> Unsaved => page.Unsaved;

        public Task<bool> LeaveAsync() => CountAsync(page.LeaveAsync);

        public Task<Unsaved?> LetGoAsync(Unsaved item) => CountAsync(() => page.LetGoAsync(item));

        public void ReturnTo(Unsaved item) => ((ILeaving)page).ReturnTo(item);

        private async Task<T> CountAsync<T>(Func<Task<T>> work)
        {
            Started++;
            try
            {
                return await work().ConfigureAwait(true);
            }
            finally
            {
                Done++;
            }
        }
    }
}
