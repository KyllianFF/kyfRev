using KyfRev.Application.Ports;
using KyfRev.Conversion;
using KyfRev.Infrastructure.Crypto;
using KyfRev.Infrastructure.Vault.Tests.Support;

namespace KyfRev.Infrastructure.Vault.Tests;

/// <summary>
/// La note du dossier temporaire (rangée 61) : chaque conversion le donne dès qu'elle l'a créé et trouvé vide, avant tout
/// fichier ; l'adaptateur de l'application le note sur ce poste, par son chemin réel, puis, quand la conversion rend la main,
/// l'oublie s'il est parti et le garde s'il reste ou si son dossier parent ne répond plus. Une note qui ne s'écrit pas
/// n'arrête pas la conversion.
/// </summary>
public sealed partial class ConversionTests
{
    [TestMethod]
    public void Each_direction_gives_its_temporary_folder_once_created_and_still_empty()
    {
        using var vault = SmallVault();
        using var place = new Place();
        var given = new List<string>();
        void Created(string folder)
        {
            Assert.IsTrue(Directory.Exists(folder), "créé");
            Assert.IsEmpty(Directory.EnumerateFileSystemEntries(folder), "avant tout fichier, même le marqueur");
            given.Add(folder);
        }

        using (var plan = Prepared(vault.Root))
        {
            Assert.IsTrue(VaultConversion.Encrypt(plan, place.Encrypted, created: Created).Succeeded);
        }
        Assert.IsTrue(VaultConversion.Decrypt(place.Encrypted, place.Decrypted, Password, created: Created).Succeeded);
        var renewed = Path.Combine(place.Root, "renouvele");
        using (var renewal = VaultConversion.PrepareRenewal(place.Encrypted, Password, isRecoveryKey: false, RenewedPassword, PasswordKeys.NewPbkdf2()).Plan!)
        {
            Assert.IsTrue(VaultConversion.Renew(renewal, Password, isRecoveryKey: false, renewed, created: Created).Succeeded);
        }

        Assert.HasCount(3, given, "une fois par conversion");
        Assert.IsTrue(VaultConversion.IsTemporaryOf(place.Encrypted, given[0]), given[0]);
        Assert.IsTrue(VaultConversion.IsTemporaryOf(place.Decrypted, given[1]), given[1]);
        Assert.IsTrue(VaultConversion.IsTemporaryOf(renewed, given[2]), given[2]);
        Assert.IsFalse(given.Any(Directory.Exists), "chaque dossier temporaire a pris le nom de sa destination");
    }

    [TestMethod]
    public void A_conversion_refused_before_its_folder_gives_nothing()
    {
        using var vault = SmallVault();
        using var place = new Place();
        Assert.IsTrue(VaultConversion.Encrypt(vault.Root, place.Encrypted, Password, PasswordKeys.NewPbkdf2()).Succeeded);
        var given = new List<string>();
        Directory.CreateDirectory(place.Decrypted);

        Assert.IsFalse(VaultConversion.Decrypt(place.Encrypted, place.Decrypted, Password, created: given.Add).Succeeded, "la destination existe");
        Assert.IsFalse(VaultConversion.Decrypt(place.Encrypted, place.Recovered, "un mauvais mot de passe", created: given.Add).Succeeded);
        using (var plan = Prepared(vault.Root))
        {
            Assert.IsFalse(VaultConversion.Encrypt(plan, place.Decrypted, created: given.Add).Succeeded);
        }
        using (var renewal = VaultConversion.PrepareRenewal(place.Encrypted, Password, isRecoveryKey: false, RenewedPassword, PasswordKeys.NewPbkdf2()).Plan!)
        {
            Assert.IsFalse(VaultConversion.Renew(renewal, "un mauvais mot de passe", isRecoveryKey: false, place.Recovered, created: given.Add).Succeeded);
        }

        Assert.IsEmpty(given);
    }

    [TestMethod]
    public void The_application_adapter_notes_each_folder_then_forgets_it_once_gone()
    {
        using var vault = SmallVault();
        using var place = new Place();
        var notes = new RecordingNotes();
        var conversions = new VaultConversions(PasswordKeys.NewPbkdf2(), notes);

        using (var draft = conversions.PrepareEncryption(vault.Root, Password))
        {
            var encrypted = conversions.Encrypt(draft, place.Encrypted);
            Assert.IsTrue(encrypted.Succeeded, encrypted.Message);
            Assert.IsFalse(encrypted.NotedForNextLaunch);
        }
        var decrypted = conversions.Decrypt(place.Encrypted, place.Decrypted, VaultSecret.Password(Password));
        Assert.IsTrue(decrypted.Succeeded, decrypted.Message);
        var renewed = Path.Combine(place.Root, "renouvele");
        using (var renewal = conversions.PrepareRenewal(place.Encrypted, VaultSecret.Password(Password), RenewedPassword))
        {
            Assert.IsTrue(conversions.Renew(renewal, VaultSecret.Password(Password), renewed).Succeeded);
        }

        CollectionAssert.AreEqual(new[] { ConversionKind.Encryption, ConversionKind.Decryption, ConversionKind.Renewal }, notes.All.Select(leftover => leftover.Kind).ToList());
        CollectionAssert.AreEqual(new[] { place.Encrypted, place.Decrypted, renewed }, notes.All.Select(leftover => leftover.Destination).ToList(), "la destination, à côté du dossier");
        CollectionAssert.AreEqual(notes.All.Select(leftover => leftover.Folder).ToList(), notes.Forgotten, "chacun oublié, une fois parti");
        if (OperatingSystem.IsWindows())
        {
            foreach (var leftover in notes.All)
            {
                Assert.IsNotNull(leftover.Identity, "son identifiant est lu à sa création");
                Assert.AreEqual(leftover.Identity, HeldFolders.TryIdentity(leftover.Destination), "et c'est le sien : il le garde sous le nom de la destination");
            }
        }
        Assert.IsEmpty(notes.Noted);
    }

    [TestMethod]
    public void A_conversion_stopped_by_the_end_of_the_session_forgets_the_folder_it_erased()
    {
        using var vault = SmallVault();
        using var place = new Place();
        var notes = new RecordingNotes();
        var conversions = new VaultConversions(PasswordKeys.NewPbkdf2(), notes);
        using var sessionEnd = new CancellationTokenSource();
        using var draft = conversions.PrepareEncryption(vault.Root, Password);

        var stopped = conversions.Encrypt(draft, place.Encrypted, new StopAt(sessionEnd, ConversionStep.Writing, done: 1), sessionEnd.Token);

        Assert.AreEqual(VaultConversion.Stopped(place.Encrypted), stopped.Message);
        Assert.IsFalse(stopped.NotedForNextLaunch);
        Assert.HasCount(1, notes.Forgotten);
        Assert.IsEmpty(notes.Noted);
    }

    [TestMethod]
    public void The_folder_is_noted_by_its_real_path_beside_the_destination()
    {
        using var vault = SmallVault();
        using var source = new Place();
        Assert.IsTrue(VaultConversion.Encrypt(vault.Root, source.Encrypted, Password, PasswordKeys.NewPbkdf2()).Succeeded);
        using var place = new Place();
        var real = Directory.CreateDirectory(Path.Combine(place.Root, "reel")).FullName;
        var link = Path.Combine(place.Root, "lien");
        FileLinks.CreateDirectoryLink(link, real);
        var notes = new RecordingNotes();
        var conversions = new VaultConversions(PasswordKeys.NewPbkdf2(), notes);

        var decrypted = conversions.Decrypt(source.Encrypted, Path.Combine(link, "en-clair"), VaultSecret.Password(Password));
        Assert.IsTrue(decrypted.Succeeded, decrypted.Message);

        var noted = notes.All.Single();
        Assert.AreEqual(real, Path.GetDirectoryName(noted.Folder), "liens résolus");
        Assert.AreEqual(Path.Combine(real, "en-clair"), noted.Destination, "dans le même dossier parent");
        Assert.IsTrue(VaultConversion.IsTemporaryOf(noted.Destination, noted.Folder));
        CollectionAssert.AreEqual(notes.All.Select(leftover => leftover.Folder).ToList(), notes.Forgotten, "parti sous son chemin réel : oublié");
    }

    [TestMethod]
    public void A_folder_that_stays_keeps_its_note_and_the_report_says_it_will_be_signaled()
    {
        using var vault = SmallVault();
        using var source = new Place();
        Assert.IsTrue(VaultConversion.Encrypt(vault.Root, source.Encrypted, Password, PasswordKeys.NewPbkdf2()).Succeeded);

        foreach (var written in new[] { true, false })
        {
            using var place = new Place();
            var held = new List<FileStream>();
            // Un autre programme ouvre un fichier du dossier temporaire : le dossier ne prend pas son nom, et ne s'efface pas.
            var notes = new RecordingNotes { Writes = written, OnNote = folder => held.Add(new FileStream(Path.Combine(folder, "tenu.txt"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None)) };
            var conversions = new VaultConversions(PasswordKeys.NewPbkdf2(), notes);
            try
            {
                var decrypted = conversions.Decrypt(source.Encrypted, place.Decrypted, VaultSecret.Password(Password));

                Assert.IsFalse(decrypted.Succeeded, decrypted.Message);
                var folder = notes.All.Single().Folder;
                Assert.IsTrue(Directory.Exists(folder), "le dossier en clair reste");
                Assert.AreEqual(written, decrypted.NotedForNextLaunch, written ? "noté : le lancement suivant le signalera" : "la note ne s'est pas écrite : rien n'est promis");
                Assert.IsEmpty(notes.Forgotten);
                Assert.HasCount(1, notes.Noted);
            }
            finally
            {
                held.ForEach(stream => stream.Dispose());
            }
        }
    }

    [TestMethod]
    public void An_unexpected_error_leaves_the_folder_and_keeps_its_note()
    {
        using var vault = SmallVault();
        using var source = new Place();
        using var place = new Place();
        Assert.IsTrue(VaultConversion.Encrypt(vault.Root, source.Encrypted, Password, PasswordKeys.NewPbkdf2()).Succeeded);
        var notes = new RecordingNotes();
        var conversions = new VaultConversions(PasswordKeys.NewPbkdf2(), notes);

        Assert.ThrowsExactly<InvalidOperationException>(() => conversions.Decrypt(source.Encrypted, place.Decrypted, VaultSecret.Password(Password), new Breaks()));

        var folder = notes.All.Single().Folder;
        Assert.IsTrue(File.Exists(Path.Combine(folder, VaultConversion.MarkFile)), "le dossier reste, marqué");
        Assert.IsEmpty(notes.Forgotten);
        Assert.HasCount(1, notes.Noted);
        // La note telle que la conversion l'a prise : le dossier rempli depuis est reconnu, puis retiré.
        var leftovers = new KyfRev.Conversion.ConversionLeftovers();
        Assert.AreEqual(LeftoverState.Present, leftovers.Check(notes.Noted[0]));
        Assert.AreEqual(new LeftoverPurge(LeftoverOutcome.Done), leftovers.Purge(notes.Noted[0]));
        Assert.IsFalse(Path.Exists(folder));
    }

    [TestMethod]
    public void A_note_that_cannot_be_written_does_not_stop_the_conversion()
    {
        using var vault = SmallVault();
        using var place = new Place();
        var notes = new RecordingNotes { Writes = false };
        var conversions = new VaultConversions(PasswordKeys.NewPbkdf2(), notes);
        using var draft = conversions.PrepareEncryption(vault.Root, Password);

        var encrypted = conversions.Encrypt(draft, place.Encrypted);

        Assert.IsTrue(encrypted.Succeeded, encrypted.Message);
        Assert.IsFalse(encrypted.NotedForNextLaunch);
        Assert.AreEqual(0, Leftovers(place));
    }

    [TestMethod]
    public void A_note_that_fails_does_not_stop_the_conversion_and_the_journal_says_so_without_the_path()
    {
        using var vault = SmallVault();
        using var source = new Place();
        Assert.IsTrue(VaultConversion.Encrypt(vault.Root, source.Encrypted, Password, PasswordKeys.NewPbkdf2()).Succeeded);

        foreach (var failure in new Exception[] { new IOException($"disque plein : « {source.Root} »"), new InvalidOperationException("imprévu") })
        {
            using var place = new Place();
            var notes = new RecordingNotes { Throws = failure };
            var conversions = new VaultConversions(PasswordKeys.NewPbkdf2(), notes);

            var decrypted = conversions.Decrypt(source.Encrypted, place.Decrypted, VaultSecret.Password(Password));

            Assert.IsTrue(decrypted.Succeeded, decrypted.Message);
            Assert.IsFalse(decrypted.NotedForNextLaunch, "rien n'est promis");
            Assert.AreEqual(0, Leftovers(place));
            CollectionAssert.AreEqual(new[] { $"pas noté, erreur {failure.GetType().Name}" }, notes.Troubles);
            Assert.HasCount(1, notes.Forgotten, "le dossier se règle par le chemin que la conversion a donné : parti, oublié");
            Assert.IsTrue(VaultConversion.IsTemporaryOf(place.Decrypted, notes.Forgotten[0]));
        }

        // Une note qui ne dit rien de ses échecs : la conversion se fait aussi.
        using var quiet = new Place();
        var silent = new VaultConversions(PasswordKeys.NewPbkdf2(), new SilentNotes());
        Assert.IsTrue(silent.Decrypt(source.Encrypted, quiet.Decrypted, VaultSecret.Password(Password)).Succeeded);
    }

    [TestMethod]
    public void A_folder_whose_parent_no_longer_answers_keeps_its_note_without_a_word()
    {
        using var vault = SmallVault();
        using var source = new Place();
        Assert.IsTrue(VaultConversion.Encrypt(vault.Root, source.Encrypted, Password, PasswordKeys.NewPbkdf2()).Succeeded);
        using var place = new Place();
        var unplugged = place.Root + "-debranche";
        // La clé qui portait la destination est débranchée juste après la création du dossier temporaire.
        var notes = new RecordingNotes { OnNote = _ => Directory.Move(place.Root, unplugged) };
        var conversions = new VaultConversions(PasswordKeys.NewPbkdf2(), notes);
        try
        {
            var decrypted = conversions.Decrypt(source.Encrypted, place.Decrypted, VaultSecret.Password(Password));

            Assert.IsFalse(decrypted.Succeeded, decrypted.Message);
            Assert.IsFalse(decrypted.NotedForNextLaunch, "rien n'est sûr : rien n'est promis");
            Assert.IsEmpty(notes.Forgotten, "la note reste, pour le lancement suivant");
            Assert.HasCount(1, notes.Noted);
        }
        finally
        {
            Directory.Delete(unplugged, recursive: true);
        }
    }

    /// <summary>Les notes de ce poste, en mémoire : tout ce qui a été noté, et ce qui a été oublié, dans l'ordre.</summary>
    private sealed class RecordingNotes : IConversionNotes
    {
        private readonly List<ConversionLeftover> _noted = [];

        /// <summary>Faux : la note ne s'écrit pas, comme sur un disque plein.</summary>
        public bool Writes { get; init; } = true;

        /// <summary>Ce qui arrive juste après la note, sur le fil de la conversion.</summary>
        public Action<string>? OnNote { get; init; }

        /// <summary>L'erreur que lève la note, avant d'écrire quoi que ce soit ; rien : elle n'en lève pas.</summary>
        public Exception? Throws { get; init; }

        public List<ConversionLeftover> All { get; } = [];

        public List<string> Forgotten { get; } = [];

        /// <summary>Ce que le journal a dit des notes qui n'ont pas pu être prises.</summary>
        public List<string> Troubles { get; } = [];

        public IReadOnlyList<ConversionLeftover> Noted => _noted;

        public bool Note(string folder, string destination, ConversionKind kind, FolderIdentity? identity = null)
        {
            if (Throws is { } failure)
            {
                throw failure;
            }
            var leftover = new ConversionLeftover(folder, destination, kind, DateTimeOffset.UnixEpoch) { Identity = identity };
            All.Add(leftover);
            _noted.Add(leftover);
            OnNote?.Invoke(folder);
            return Writes;
        }

        public void Forget(string folder)
        {
            Forgotten.Add(folder);
            _noted.RemoveAll(leftover => string.Equals(leftover.Folder, folder, StringComparison.OrdinalIgnoreCase));
        }

        public void Unnoted(string trouble) => Troubles.Add(trouble);
    }

    /// <summary>Des notes qui ne s'écrivent jamais, et ne disent rien de leurs échecs : le journal par défaut.</summary>
    private sealed class SilentNotes : IConversionNotes
    {
        public IReadOnlyList<ConversionLeftover> Noted => [];

        public bool Note(string folder, string destination, ConversionKind kind, FolderIdentity? identity = null) => throw new IOException("disque plein");

        public void Forget(string folder)
        {
        }
    }

    /// <summary>Une progression qui lève une erreur imprévue au premier fichier : une panne de l'application, pas un refus.</summary>
    private sealed class Breaks : IProgress<ConversionProgress>
    {
        public void Report(ConversionProgress value) => throw new InvalidOperationException("imprévu");
    }
}
