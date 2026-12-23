using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Application.Tests.Support;
using KyfRev.Application.UseCases;
using Microsoft.Extensions.Logging;

namespace KyfRev.Application.Tests;

/// <summary>
/// Les dossiers temporaires de conversion restés (rangée 61) : la tournée du lancement signale, du plus ancien au plus récent,
/// ceux qui sont là et passent les vérifications ; elle oublie sans rien dire ceux qui sont partis ou ont changé, et garde ceux
/// où une conversion travaille ou que le disque ne laisse pas voir. Le retrait oublie ce qui est retiré, parti ou changé, et
/// garde la note sinon. Le journal ne dit jamais un chemin.
/// </summary>
[TestClass]
public sealed class ConversionLeftoverUseCasesTests
{
    private static readonly DateTimeOffset Morning = new(2026, 12, 19, 10, 42, 7, TimeSpan.FromHours(1));

    [TestMethod]
    public void The_launch_signals_what_is_there_oldest_first_and_forgets_what_is_gone_or_changed()
    {
        var present = Noted("present", 0, ConversionKind.Decryption);
        var gone = Noted("parti", 1, ConversionKind.Encryption);
        var busy = Noted("occupe", 2, ConversionKind.Renewal);
        var changed = Noted("change", 3, ConversionKind.Decryption);
        var unreachable = Noted("injoignable", 4, ConversionKind.Encryption);
        var later = Noted("plus-tard", 5, ConversionKind.Renewal);
        var notes = new Notes(present, gone, busy, changed, unreachable, later);
        var disk = new Disk
        {
            States =
            {
                [present.Folder] = LeftoverState.Present,
                [gone.Folder] = LeftoverState.Gone,
                [busy.Folder] = LeftoverState.Busy,
                [changed.Folder] = LeftoverState.Changed,
                [unreachable.Folder] = LeftoverState.Unreachable,
                [later.Folder] = LeftoverState.Present,
            },
        };
        using var logs = new ListLogs();
        var useCases = new ConversionLeftoverUseCases(notes, disk, logs.CreateLogger<ConversionLeftoverUseCases>());

        var signaled = useCases.ToSignal();

        CollectionAssert.AreEqual(new[] { present, later }, signaled.ToList(), "les présents, du plus ancien au plus récent");
        CollectionAssert.AreEqual(new[] { present, busy, unreachable, later }, notes.Noted.ToList(), "parti ou changé : oublié ; occupé ou injoignable : gardé");
        CollectionAssert.AreEqual(new[] { gone.Folder, changed.Folder }, notes.Forgotten);
        Assert.IsEmpty(disk.Purged, "la tournée n'efface rien");
        Assert.HasCount(6, logs.Entries, "une ligne par dossier");
        AssertNoPath(logs, notes);
    }

    [TestMethod]
    public void Nothing_noted_signals_nothing()
    {
        using var logs = new ListLogs();
        var notes = new Notes();
        var useCases = new ConversionLeftoverUseCases(notes, new Disk(), logs.CreateLogger<ConversionLeftoverUseCases>());

        Assert.IsEmpty(useCases.ToSignal());
        ((IConversionNotes)notes).Unnoted("une note qui ne dit rien de ses échecs");
        Assert.IsEmpty(logs.Entries, "par défaut, rien n'est dit");
    }

    [TestMethod]
    public void A_folder_out_of_reach_for_more_than_thirty_days_is_forgotten_and_the_journal_says_so()
    {
        var now = new FakeTime(Morning.AddDays(40), TimeZoneInfo.Utc);
        var old = Noted("ancien", 0, ConversionKind.Decryption);
        var recent = Noted("recent", 0, ConversionKind.Encryption) with { NotedAt = now.GetUtcNow() - ConversionLeftoverUseCases.UnreachableFor };
        var present = Noted("present", 0, ConversionKind.Renewal);
        var notes = new Notes(old, recent, present);
        var disk = new Disk
        {
            States =
            {
                [old.Folder] = LeftoverState.Unreachable,
                [recent.Folder] = LeftoverState.Unreachable,
                [present.Folder] = LeftoverState.Present,
            },
        };
        using var logs = new ListLogs();
        var useCases = new ConversionLeftoverUseCases(notes, disk, logs.CreateLogger<ConversionLeftoverUseCases>(), now);

        CollectionAssert.AreEqual(new[] { present }, useCases.ToSignal().ToList(), "un dossier ancien, même présent, reste signalé");

        CollectionAssert.AreEqual(new[] { old.Folder }, notes.Forgotten, "injoignable depuis plus de trente jours : oublié ; depuis trente jours tout juste : gardé");
        Assert.HasCount(4, logs.Entries, "une ligne par dossier, et une pour l'oubli");
        Assert.Contains("30 jours", logs.Entries[1].Message);
        AssertNoPath(logs, notes);
    }

    [TestMethod]
    public void The_folders_noted_on_another_computer_are_neither_checked_nor_forgotten()
    {
        var here = Noted("ici", 0, ConversionKind.Decryption);
        var elsewhere = Noted("ailleurs", 1, ConversionKind.Decryption) with { Machine = $"{Environment.MachineName}-AUTRE" };
        var gone = Noted("parti", 2, ConversionKind.Encryption) with { Machine = $"{Environment.MachineName}-AUTRE", NotedAt = Morning.AddYears(-1) };
        var notes = new Notes(here, elsewhere, gone);
        var disk = new Disk { States = { [here.Folder] = LeftoverState.Present } };
        using var logs = new ListLogs();
        var useCases = new ConversionLeftoverUseCases(notes, disk, logs.CreateLogger<ConversionLeftoverUseCases>(), new FakeTime(Morning, TimeZoneInfo.Utc));

        CollectionAssert.AreEqual(new[] { here }, useCases.ToSignal().ToList());

        CollectionAssert.AreEqual(new[] { here, elsewhere, gone }, notes.Noted.ToList(), "ceux de l'autre poste restent tels quels");
        CollectionAssert.AreEqual(new[] { here.Folder }, disk.Checked, "le disque n'est regardé que pour ce poste");
        Assert.HasCount(1, logs.Entries);
    }

    [TestMethod]
    public void The_contents_are_measured_by_the_disk()
    {
        var leftover = Noted("present", 0, ConversionKind.Decryption);
        var disk = new Disk { Contents = new LeftoverContents(714, 180_000_000) };
        using var logs = new ListLogs();
        var useCases = new ConversionLeftoverUseCases(new Notes(leftover), disk, logs.CreateLogger<ConversionLeftoverUseCases>());

        Assert.AreEqual(new LeftoverContents(714, 180_000_000), useCases.Measure(leftover));
        Assert.ThrowsExactly<ArgumentNullException>(() => useCases.Measure(null!));
    }

    [TestMethod]
    [DataRow(LeftoverOutcome.Done, true)]
    [DataRow(LeftoverOutcome.Gone, true)]
    [DataRow(LeftoverOutcome.Changed, true)]
    [DataRow(LeftoverOutcome.Held, false)]
    [DataRow(LeftoverOutcome.Refused, false)]
    [DataRow(LeftoverOutcome.Stopped, false)]
    public void A_purge_forgets_the_folder_only_once_it_is_removed_gone_or_changed(LeftoverOutcome outcome, bool forgets)
    {
        var leftover = Noted("present", 0, ConversionKind.Decryption);
        var other = Noted("autre", 1, ConversionKind.Encryption);
        var notes = new Notes(leftover, other);
        var answer = new LeftoverPurge(outcome, outcome is LeftoverOutcome.Held or LeftoverOutcome.Refused ? @"fiches\Mitose.md" : null, outcome == LeftoverOutcome.Refused ? "Accès refusé" : null);
        var disk = new Disk { Answer = answer };
        using var logs = new ListLogs();
        var useCases = new ConversionLeftoverUseCases(notes, disk, logs.CreateLogger<ConversionLeftoverUseCases>());
        using var cancellation = new CancellationTokenSource();

        var purge = useCases.Purge(leftover, cancellation.Token);

        Assert.AreSame(answer, purge, "l'issue telle que le disque la dit");
        Assert.AreEqual(forgets, purge.Forgets);
        CollectionAssert.AreEqual(new[] { leftover.Folder }, disk.Purged, "le dossier choisi, et lui seul");
        Assert.AreEqual(cancellation.Token, disk.Cancellation, "l'arrêt demandé passe jusqu'au disque");
        ConversionLeftover[] kept = forgets ? [other] : [leftover, other];
        CollectionAssert.AreEqual(kept, notes.Noted.ToList());
        Assert.HasCount(1, logs.Entries);
        AssertNoPath(logs, notes);
        Assert.DoesNotContain("Mitose", logs.Entries[0].Message, "ni le nom de ce qui ne s'efface pas");
        Assert.ThrowsExactly<ArgumentNullException>(() => useCases.Purge(null!));
    }

    private static ConversionLeftover Noted(string name, int minutes, ConversionKind kind) =>
        new($@"C:\Coffres\{name}\.Coffre.conversion-abcdefgh.ijk", $@"C:\Coffres\{name}\Coffre", kind, Morning.AddMinutes(minutes));

    /// <summary>Le journal ne dit aucun chemin : ni dossier, ni destination, ni même un nom de dossier.</summary>
    private static void AssertNoPath(ListLogs logs, Notes notes)
    {
        foreach (var (_, message) in logs.Entries)
        {
            Assert.DoesNotContain(@"C:\", message);
            Assert.DoesNotContain("Coffre", message);
            Assert.DoesNotContain("conversion-", message);
            foreach (var folder in notes.Forgotten)
            {
                Assert.DoesNotContain(folder, message);
            }
        }
    }

    /// <summary>Les notes de ce poste, en mémoire : ce qui est oublié, dans l'ordre.</summary>
    private sealed class Notes(params ConversionLeftover[] noted) : IConversionNotes
    {
        private readonly List<ConversionLeftover> _noted = [.. noted];

        public List<string> Forgotten { get; } = [];

        public IReadOnlyList<ConversionLeftover> Noted => _noted;

        public bool Note(string folder, string destination, ConversionKind kind, FolderIdentity? identity = null) => throw new InvalidOperationException("la tournée ne note rien");

        public void Forget(string folder)
        {
            Forgotten.Add(folder);
            _noted.RemoveAll(leftover => string.Equals(leftover.Folder, folder, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>Le disque, qui répond ce qu'on lui dit, et note ce qu'on lui demande de retirer.</summary>
    private sealed class Disk : IConversionLeftovers
    {
        public Dictionary<string, LeftoverState> States { get; } = new(StringComparer.Ordinal);

        public LeftoverContents? Contents { get; init; }

        public LeftoverPurge Answer { get; init; } = new(LeftoverOutcome.Done);

        public List<string> Purged { get; } = [];

        public CancellationToken Cancellation { get; private set; }

        public List<string> Checked { get; } = [];

        public LeftoverState Check(ConversionLeftover leftover)
        {
            Checked.Add(leftover.Folder);
            return States[leftover.Folder];
        }

        public LeftoverContents? Measure(ConversionLeftover leftover) => Contents;

        public LeftoverPurge Purge(ConversionLeftover leftover, CancellationToken cancellation = default)
        {
            Purged.Add(leftover.Folder);
            Cancellation = cancellation;
            return Answer;
        }
    }
}
