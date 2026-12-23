using KyfRev.Application.Model;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Les dossiers temporaires de conversion notés dans les réglages de ce poste (rangée 61) : depuis le fil de la conversion, sans
/// passer par celui de l'interface ni prévenir les vues, et sans perdre un réglage changé au même moment. Une note qui ne
/// s'écrit pas le dit au journal, sans le chemin.
/// </summary>
[TestClass]
public sealed class MachineConversionNotesTests
{
    private const string Folder = @"C:\Coffres\.Coffre (en clair).conversion-abcdefgh.ijk";
    private const string Destination = @"C:\Coffres\Coffre (en clair)";

    /// <summary>Les notes faites, puis les réglages changés, en même temps.</summary>
    private const int Each = 40;

    private static readonly DateTimeOffset Morning = new(2026, 12, 19, 10, 42, 7, TimeSpan.Zero);

    private static readonly string[] NeitherWritten = ["pas noté, les réglages de ce poste ne s'écrivent pas", "pas oublié, les réglages de ce poste ne s'écrivent pas"];

    private static readonly string[] TwiceIllFormed = ["pas noté, un chemin que les réglages ne savent pas écrire", "pas noté, un chemin que les réglages ne savent pas écrire"];

    [TestMethod]
    public void Remembering_from_another_thread_keeps_the_change_without_telling_the_views()
    {
        var store = new MemoryMachinePreferences();
        var machine = new MachineSettings(store);
        var changes = 0;
        machine.Changed += (_, _) => changes++;

        var saved = Task.Run(() => machine.Remember(preferences => preferences with { TrayTipShown = true })).GetAwaiter().GetResult();

        Assert.IsTrue(saved);
        Assert.IsTrue(machine.Current.TrayTipShown);
        Assert.IsTrue(store.Stored.TrayTipShown, "écrit");
        Assert.AreEqual(0, changes, "aucune vue n'est prévenue : rien ne passe par le fil de l'interface");
        Assert.IsTrue(machine.Remember(preferences => preferences), "rien de nouveau");
        Assert.AreEqual(1, store.Saves);
        Assert.ThrowsExactly<ArgumentNullException>(() => machine.Remember(null!));

        store.Refuses = true;
        Assert.IsFalse(machine.Remember(preferences => preferences with { TrayTipShown = false }), "pas retenu : le résultat le dit");
        Assert.IsFalse(machine.Current.TrayTipShown, "mais appliqué");
    }

    [TestMethod]
    public void Changes_made_at_the_same_time_from_several_threads_are_all_kept()
    {
        var store = new MemoryMachinePreferences();
        var machine = new MachineSettings(store);
        var notes = new MachineConversionNotes(machine, TimeProvider.System);

        Parallel.For(0, Each * 2, i =>
        {
            if (i % 2 == 0)
            {
                notes.Note($@"C:\Coffres\.Coffre {i}.conversion-abcdefgh.ijk", $@"C:\Coffres\Coffre {i}", ConversionKind.Encryption);
            }
            else
            {
                machine.Update(preferences => preferences with { ResistDismissed = preferences.ResistDismissed + $"f_{i}," });
            }
        });

        Assert.HasCount(Each, machine.Current.ConversionLeftovers.Items, "aucune note perdue");
        Assert.HasCount(Each, machine.Current.ResistDismissedSet, "aucun réglage perdu");
        Assert.AreEqual(machine.Current, store.Stored, "la dernière écriture est l'état en vigueur");
    }

    [TestMethod]
    public void A_folder_is_noted_at_its_hour_then_forgotten()
    {
        var store = new MemoryMachinePreferences();
        var machine = new MachineSettings(store);
        var reports = new List<string>();
        var notes = new MachineConversionNotes(machine, new FakeTime(Morning)) { Report = reports.Add };

        var identity = new FolderIdentity(7, 42);

        Assert.IsTrue(notes.Note(Folder, Destination, ConversionKind.Decryption, identity));

        CollectionAssert.AreEqual(new[] { new ConversionLeftover(Folder, Destination, ConversionKind.Decryption, Morning) { Identity = identity } }, notes.Noted.ToList());
        Assert.AreEqual(machine.Current.ConversionLeftovers, store.Stored.ConversionLeftovers, "écrit tout de suite");

        notes.Forget(Folder.ToUpperInvariant());

        Assert.IsEmpty(notes.Noted, "oublié, sans tenir compte de la casse");
        Assert.IsEmpty(store.Stored.ConversionLeftovers.Items);
        notes.Forget(Folder);
        Assert.IsEmpty(reports, "rien à dire");
    }

    [TestMethod]
    public void A_note_that_cannot_be_written_says_so_without_the_path()
    {
        var store = new MemoryMachinePreferences { Refuses = true };
        var machine = new MachineSettings(store);
        var reports = new List<string>();
        var notes = new MachineConversionNotes(machine, new FakeTime(Morning)) { Report = reports.Add };

        Assert.IsFalse(notes.Note(Folder, Destination, ConversionKind.Decryption), "la conversion se fera quand même, sans promettre de signalement");
        notes.Forget(Folder);

        CollectionAssert.AreEqual(NeitherWritten, reports);
        Assert.IsFalse(new MachineConversionNotes(machine, TimeProvider.System).Note(Folder, Destination, ConversionKind.Encryption), "sans journal, rien n'est dit");
    }

    [TestMethod]
    public void Beyond_a_hundred_folders_a_new_one_takes_the_place_of_the_oldest_and_the_journal_says_so()
    {
        var full = ConversionLeftovers.Of(Enumerable.Range(0, ConversionLeftovers.Maximum).Select(i => new ConversionLeftover($@"C:\D\.x.conversion-{i:D8}.aaa", @"C:\D\x", ConversionKind.Encryption, Morning.AddSeconds(i))));
        var machine = new MachineSettings(new MemoryMachinePreferences { Stored = new MachinePreferences { ConversionLeftovers = full } });
        var reports = new List<string>();
        var notes = new MachineConversionNotes(machine, new FakeTime(Morning.AddDays(1))) { Report = reports.Add };

        Assert.IsTrue(notes.Note(Folder, Destination, ConversionKind.Decryption));

        Assert.HasCount(ConversionLeftovers.Maximum, notes.Noted);
        Assert.AreEqual(Folder, notes.Noted[^1].Folder, "le nouveau est retenu");
        Assert.IsFalse(machine.Current.ConversionLeftovers.Contains(full.Items[0].Folder), "le plus ancien est oublié");
        CollectionAssert.AreEqual(new[] { $"déjà {ConversionLeftovers.Maximum} dossiers notés, le plus ancien est oublié" }, reports);
        Assert.IsTrue(notes.Note(Folder, Destination, ConversionKind.Renewal), "noté de nouveau, il n'oublie personne");
        Assert.HasCount(1, reports);
        Assert.IsFalse(reports.Any(report => report.Contains("Coffre", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void A_path_with_half_a_surrogate_pair_is_not_noted_and_the_journal_says_so()
    {
        var store = new MemoryMachinePreferences();
        var machine = new MachineSettings(store);
        var reports = new List<string>();
        var notes = new MachineConversionNotes(machine, new FakeTime(Morning)) { Report = reports.Add };

        // Windows accepte une demi-paire dans un nom ; écrite en JSON, elle deviendrait U+FFFD, et la note désignerait un autre dossier.
        Assert.IsFalse(notes.Note(@"C:\Coffres\.Coffre " + '\uD83D' + ".conversion-abcdefgh.ijk", @"C:\Coffres\Coffre " + '\uD83D', ConversionKind.Decryption));
        Assert.IsFalse(notes.Note(Folder, @"C:\Coffres\Coffre " + '\uDE00', ConversionKind.Decryption), "la destination aussi");

        Assert.IsEmpty(notes.Noted);
        Assert.AreEqual(0, store.Saves);
        CollectionAssert.AreEqual(TwiceIllFormed, reports);
        Assert.IsTrue(notes.Note(@"C:\Coffres\.Coffre 😀.conversion-abcdefgh.ijk", @"C:\Coffres\Coffre 😀", ConversionKind.Decryption), "une paire entière s'écrit");
    }

    [TestMethod]
    public void A_note_that_failed_before_being_written_is_said_to_the_journal()
    {
        var reports = new List<string>();
        var notes = new MachineConversionNotes(new MachineSettings(new MemoryMachinePreferences()), new FakeTime(Morning)) { Report = reports.Add };

        notes.Unnoted("pas noté, erreur IOException");
        new MachineConversionNotes(new MachineSettings(new MemoryMachinePreferences()), new FakeTime(Morning)).Unnoted("sans journal");

        Assert.AreEqual("pas noté, erreur IOException", reports.Single());
    }
}
