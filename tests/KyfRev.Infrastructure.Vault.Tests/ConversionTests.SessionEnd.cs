using KyfRev.Application.Ports;
using KyfRev.Conversion;
using KyfRev.Infrastructure.Crypto;

namespace KyfRev.Infrastructure.Vault.Tests;

/// <summary>
/// La fin de la session Windows arrête une conversion entre deux fichiers : elle efface son dossier temporaire, en clair après
/// un déchiffrement, et ne laisse ni destination ni reste ; la source n'a pas changé. Le renommage final n'est jamais coupé.
/// </summary>
public sealed partial class ConversionTests
{
    [TestMethod]
    public void A_decryption_stopped_by_the_end_of_the_session_erases_its_copy_in_clear_and_writes_nothing()
    {
        using var vault = SmallVault();
        using var source = new Place();
        Assert.IsTrue(VaultConversion.Encrypt(vault.Root, source.Encrypted, Password, PasswordKeys.NewPbkdf2()).Succeeded);
        var before = Snapshot(source.Encrypted);

        foreach (var step in new[] { ConversionStep.Writing, ConversionStep.Verifying })
        {
            using var place = new Place();
            using var sessionEnd = new CancellationTokenSource();
            var progress = new StopAt(sessionEnd, step, done: 1);

            var result = VaultConversion.Decrypt(source.Encrypted, place.Decrypted, Password, progress: progress, sessionEnd: sessionEnd.Token);

            Assert.IsFalse(result.Succeeded, $"{step} : {result.Message}");
            Assert.AreEqual(VaultConversion.Stopped(place.Decrypted), result.Message, step.ToString());
            Assert.IsFalse(result.LeftBehind, step.ToString());
            Assert.AreEqual(new ConversionProgress(step, 1, progress.All[0].Total), progress.All[^1], $"{step} : arrêtée au fichier suivant");
            Assert.AreEqual(0, Leftovers(place), $"{step} : la copie en clair est effacée");
            Assert.IsFalse(Directory.Exists(place.Decrypted), step.ToString());
            CollectionAssert.AreEqual(before, Snapshot(source.Encrypted), $"{step} : le coffre chiffré n'a pas changé");
        }
    }

    [TestMethod]
    public void An_encryption_stopped_by_the_end_of_the_session_leaves_the_vault_in_clear_alone()
    {
        using var vault = SmallVault();
        var before = vault.Snapshot();

        foreach (var step in new[] { ConversionStep.Writing, ConversionStep.Verifying })
        {
            using var place = new Place();
            using var sessionEnd = new CancellationTokenSource();
            var progress = new StopAt(sessionEnd, step, done: 1);

            var result = VaultConversion.Encrypt(vault.Root, place.Encrypted, Password, PasswordKeys.NewPbkdf2(), progress: progress, sessionEnd: sessionEnd.Token);

            Assert.IsFalse(result.Succeeded, $"{step} : {result.Message}");
            Assert.AreEqual(VaultConversion.Stopped(place.Encrypted), result.Message, step.ToString());
            Assert.AreEqual(new ConversionProgress(step, 1, progress.All[0].Total), progress.All[^1], $"{step} : arrêtée au fichier suivant");
            Assert.AreEqual(0, Leftovers(place), step.ToString());
            Assert.IsFalse(Directory.Exists(place.Encrypted), step.ToString());
            CollectionAssert.AreEqual(before, vault.Snapshot(), $"{step} : la source n'a pas changé, pas même son verrou");
        }
    }

    [TestMethod]
    public void A_stop_after_the_last_file_is_checked_still_comes_before_the_rename()
    {
        using var vault = SmallVault();
        using var place = new Place();
        using var sessionEnd = new CancellationTokenSource();
        var files = Contents(vault.Root).Count;
        var progress = new StopAt(sessionEnd, ConversionStep.Verifying, done: files);

        var result = VaultConversion.Encrypt(vault.Root, place.Encrypted, Password, PasswordKeys.NewPbkdf2(), progress: progress, sessionEnd: sessionEnd.Token);

        Assert.AreEqual(new ConversionProgress(ConversionStep.Verifying, files, files), progress.All[^1], "tout est relu");
        Assert.AreEqual(VaultConversion.Stopped(place.Encrypted), result.Message);
        Assert.AreEqual(0, Leftovers(place));
        Assert.IsFalse(Directory.Exists(place.Encrypted), "le dossier n'a pas pris son nom");
    }

    [TestMethod]
    public void A_stop_that_comes_while_the_mark_is_removed_lets_the_rename_finish()
    {
        using var vault = SmallVault();
        using var source = new Place();
        Assert.IsTrue(VaultConversion.Encrypt(vault.Root, source.Encrypted, Password, PasswordKeys.NewPbkdf2()).Succeeded);

        foreach (var decrypting in new[] { false, true })
        {
            using var place = new Place();
            using var sessionEnd = new CancellationTokenSource();
            // La session se termine pendant que la conversion retire son marqueur, juste avant de renommer son dossier.
            place.Disk.Failure = path =>
            {
                if (Path.GetFileName(path) == VaultConversion.MarkFile)
                {
                    sessionEnd.Cancel();
                }
                return null;
            };
            var destination = decrypting ? place.Decrypted : place.Encrypted;

            var result = decrypting
                ? VaultConversion.Decrypt(source.Encrypted, destination, Password, disk: place.Disk, sessionEnd: sessionEnd.Token)
                : VaultConversion.Encrypt(vault.Root, destination, Password, PasswordKeys.NewPbkdf2(), disk: place.Disk, sessionEnd: sessionEnd.Token);

            var what = decrypting ? "déchiffrement" : "chiffrement";
            Assert.IsTrue(sessionEnd.IsCancellationRequested, $"{what} : la session s'est terminée");
            Assert.IsTrue(result.Succeeded, $"{what} : {result.Message}");
            Assert.IsTrue(Directory.Exists(destination), $"{what} : le renommage n'est jamais coupé");
            Assert.AreEqual(0, Leftovers(place), what);
        }
    }

    [TestMethod]
    public void A_stop_asked_before_the_conversion_starts_writes_nothing_at_all()
    {
        using var vault = SmallVault();
        using var source = new Place();
        Assert.IsTrue(VaultConversion.Encrypt(vault.Root, source.Encrypted, Password, PasswordKeys.NewPbkdf2()).Succeeded);
        using var place = new Place();
        using var sessionEnd = new CancellationTokenSource();
        sessionEnd.Cancel();

        var decrypted = VaultConversion.Decrypt(source.Encrypted, place.Decrypted, Password, sessionEnd: sessionEnd.Token);
        var encrypted = VaultConversion.Encrypt(vault.Root, place.Encrypted, Password, PasswordKeys.NewPbkdf2(), sessionEnd: sessionEnd.Token);

        Assert.AreEqual(VaultConversion.Stopped(place.Decrypted), decrypted.Message);
        Assert.AreEqual(VaultConversion.Stopped(place.Encrypted), encrypted.Message);
        Assert.IsEmpty(Directory.EnumerateFileSystemEntries(place.Root), "pas même un dossier temporaire");
    }

    [TestMethod]
    public void A_renewal_stopped_by_the_end_of_the_session_leaves_the_vault_as_it_was()
    {
        using var vault = SmallVault();
        using var place = new Place();
        Assert.IsTrue(VaultConversion.Encrypt(vault.Root, place.Encrypted, Password, PasswordKeys.NewPbkdf2()).Succeeded);
        var before = Snapshot(place.Encrypted);
        var renewedFolder = Path.Combine(place.Root, "renouvele");
        using var plan = VaultConversion.PrepareRenewal(place.Encrypted, Password, isRecoveryKey: false, RenewedPassword, PasswordKeys.NewPbkdf2()).Plan!;

        foreach (var step in new[] { ConversionStep.Writing, ConversionStep.Verifying })
        {
            using var sessionEnd = new CancellationTokenSource();
            var progress = new StopAt(sessionEnd, step, done: 1);
            var result = VaultConversion.Renew(plan, Password, isRecoveryKey: false, renewedFolder, progress, sessionEnd: sessionEnd.Token);

            Assert.AreEqual(VaultConversion.Stopped(renewedFolder), result.Message, step.ToString());
            Assert.AreEqual(new ConversionProgress(step, 1, progress.All[0].Total), progress.All[^1], $"{step} : arrêtée au fichier suivant");
            Assert.AreEqual(0, Leftovers(place), step.ToString());
            Assert.IsFalse(Directory.Exists(renewedFolder), step.ToString());
            CollectionAssert.AreEqual(before, Snapshot(place.Encrypted), $"{step} : le coffre garde ses clés");
        }
    }

    [TestMethod]
    public void A_stopped_conversion_whose_folder_cannot_be_removed_says_where_it_is()
    {
        using var vault = SmallVault();
        using var place = new Place();
        using var sessionEnd = new CancellationTokenSource();

        // Un aperçu de l'Explorateur tient un fichier du dossier temporaire au moment où la session se termine.
        FileStream? held = null;
        ConversionResult result;
        try
        {
            result = VaultConversion.Encrypt(vault.Root, place.Encrypted, Password, PasswordKeys.NewPbkdf2(), temporary =>
            {
                held = new FileStream(Directory.EnumerateFiles(temporary, "*", SearchOption.AllDirectories).First(file => Path.GetFileName(file) != VaultConversion.MarkFile), FileMode.Open, FileAccess.Read, FileShare.Read);
                sessionEnd.Cancel();
            }, sessionEnd: sessionEnd.Token);
        }
        finally
        {
            held?.Dispose();
        }

        var left = Directory.EnumerateDirectories(place.Root).Single(folder => Path.GetFileName(folder).Contains(".conversion-", StringComparison.Ordinal));
        Assert.StartsWith(VaultConversion.Stopped(place.Encrypted), result.Message);
        Assert.IsTrue(result.LeftBehind, "l'application le dit au journal");
        Assert.Contains(left, result.Message, "le reste est nommé");
        Assert.IsTrue(File.Exists(Path.Combine(left, VaultConversion.MarkFile)), "marqué : la conversion suivante le nommera");
    }

    [TestMethod]
    public void The_application_adapter_passes_the_end_of_the_session_to_each_conversion()
    {
        using var vault = SmallVault();
        using var source = new Place();
        using var place = new Place();
        var conversions = new VaultConversions(PasswordKeys.NewPbkdf2());
        Assert.IsTrue(VaultConversion.Encrypt(vault.Root, source.Encrypted, Password, PasswordKeys.NewPbkdf2()).Succeeded);
        using var sessionEnd = new CancellationTokenSource();
        sessionEnd.Cancel();

        using (var draft = conversions.PrepareEncryption(vault.Root, Password))
        {
            Assert.AreEqual(VaultConversion.Stopped(place.Encrypted), conversions.Encrypt(draft, place.Encrypted, sessionEnd: sessionEnd.Token).Message);
        }
        Assert.AreEqual(VaultConversion.Stopped(place.Decrypted), conversions.Decrypt(source.Encrypted, place.Decrypted, VaultSecret.Password(Password), sessionEnd: sessionEnd.Token).Message);
        using (var renewal = conversions.PrepareRenewal(source.Encrypted, VaultSecret.Password(Password), RenewedPassword))
        {
            Assert.AreEqual(VaultConversion.Stopped(place.Recovered), conversions.Renew(renewal, VaultSecret.Password(Password), place.Recovered, sessionEnd: sessionEnd.Token).Message);
        }
        Assert.IsEmpty(Directory.EnumerateFileSystemEntries(place.Root));
    }

    /// <summary>
    /// Une progression synchrone qui, au fichier <c>done</c> de l'étape <c>step</c>, dit que la session se termine : la
    /// conversion s'arrête au fichier suivant.
    /// </summary>
    private sealed class StopAt(CancellationTokenSource sessionEnd, ConversionStep step, int done) : IProgress<ConversionProgress>
    {
        public List<ConversionProgress> All { get; } = [];

        public void Report(ConversionProgress value)
        {
            All.Add(value);
            if (value.Step == step && value.Done == done)
            {
                sessionEnd.Cancel();
            }
        }
    }
}
