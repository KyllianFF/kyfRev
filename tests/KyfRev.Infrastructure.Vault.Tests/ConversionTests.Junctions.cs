using KyfRev.Conversion;
using KyfRev.Infrastructure.Crypto;
using KyfRev.Infrastructure.Vault.Tests.Support;
using static KyfRev.Infrastructure.Vault.Tests.Support.FolderRights;

namespace KyfRev.Infrastructure.Vault.Tests;

/// <summary>
/// Le nettoyage du dossier temporaire d'une conversion refusée face à un autre compte qui peut écrire à côté de la destination
/// et y remplace un dossier par une jonction : il ne suit jamais le lien, et ce qui est ailleurs reste intact.
/// </summary>
public sealed partial class ConversionTests
{
    [TestMethod]
    public void A_temporary_folder_swapped_for_a_junction_before_its_mark_is_never_emptied()
    {
        using var vault = SmallVault();
        using var source = new Place();
        Assert.IsTrue(VaultConversion.Encrypt(vault.Root, source.Encrypted, Password, PasswordKeys.NewPbkdf2()).Succeeded);

        foreach (var decrypting in new[] { false, true })
        {
            using var place = new Place();
            var victim = Victim(place);
            var precious = Precious(victim);
            string? swapped = null;
            // Un autre compte remplace le dossier temporaire, créé vide, par une jonction vers ailleurs, avant que la conversion y
            // pose son marqueur ; puis un fichier ne se relit pas à l'identique, et la conversion refuse.
            void Swap(string temporary)
            {
                swapped = temporary;
                Directory.Delete(temporary);
                FileLinks.CreateDirectoryLink(temporary, victim);
            }

            ConversionResult result;
            if (decrypting)
            {
                result = VaultConversion.Decrypt(source.Encrypted, place.Decrypted, Password, temporary => File.AppendAllText(Path.Combine(temporary, ".suivi", "coffre.json"), " "), created: Swap);
            }
            else
            {
                using var plan = VaultConversion.Prepare(vault.Root, Password, PasswordKeys.NewPbkdf2()).Plan!;
                result = VaultConversion.Encrypt(plan, place.Encrypted, beforeVerifying: Alter, created: Swap);
            }

            var what = decrypting ? "déchiffrement" : "chiffrement";
            Assert.IsNotNull(swapped, what);
            Assert.IsFalse(result.Succeeded, $"{what} : {result.Message}");
            foreach (var (file, content) in precious)
            {
                Assert.IsTrue(File.Exists(file), $"{what} : « {Path.GetRelativePath(victim, file)} » est encore là, ailleurs");
                Assert.AreEqual(content, File.ReadAllText(file), what);
            }
            Assert.Contains($"Le dossier temporaire « {swapped} » n'a pas pu être retiré (il a été remplacé par un lien, que le nettoyage ne suit pas)", result.Message, what);
            Assert.IsNotNull(new DirectoryInfo(swapped).LinkTarget, $"{what} : la jonction reste, nommée");
        }

        static void Alter(string temporary)
        {
            var objet = Directory.EnumerateFiles(Path.Combine(temporary, EncryptedVault.Objects)).First();
            var bytes = File.ReadAllBytes(objet);
            bytes[^1] ^= 1;
            File.WriteAllBytes(objet, bytes);
        }
    }

    [TestMethod]
    public void A_subfolder_swapped_for_a_junction_during_the_cleanup_never_leads_outside()
    {
        using var vault = SmallVault();
        using var source = new Place();
        Assert.IsTrue(VaultConversion.Encrypt(vault.Root, source.Encrypted, Password, PasswordKeys.NewPbkdf2()).Succeeded);
        using var place = new Place();
        var victim = Victim(place);
        var precious = Precious(victim);
        var moved = Path.Combine(place.Root, "Chimie-deplace");
        string? temporary = null;
        var renamed = new List<bool>();
        var swapped = false;
        // Pendant que le nettoyage vide « fiches\Biologie », un autre compte essaie de renommer ce dossier, son parent, puis le
        // dossier temporaire ; enfin il remplace « fiches\Chimie », que le nettoyage n'a pas encore ouvert, par une jonction.
        VaultConversion.BeforeDiscarding.Value = path =>
        {
            if (swapped || Path.GetFileName(Path.GetDirectoryName(path)) != "Biologie")
            {
                return;
            }
            swapped = true;
            var biology = Path.Combine(temporary!, "fiches", "Biologie");
            renamed.Add(TryRename(biology));
            renamed.Add(TryRename(Path.GetDirectoryName(biology)!));
            renamed.Add(TryRename(temporary!));
            var chemistry = Path.Combine(temporary!, "fiches", "Chimie");
            Directory.Move(chemistry, moved);
            FileLinks.CreateDirectoryLink(chemistry, victim);
        };
        ConversionResult result;
        try
        {
            // Le dossier temporaire a un dossier « fiches\Chimie » aux noms de ce qui est ailleurs, puis un fichier ne se relit
            // pas à l'identique : la conversion refuse, et se nettoie.
            result = VaultConversion.Decrypt(source.Encrypted, place.Decrypted, Password, folder =>
            {
                temporary = folder;
                var chemistry = Directory.CreateDirectory(Path.Combine(folder, "fiches", "Chimie")).FullName;
                File.WriteAllText(Path.Combine(chemistry, "Atome.md"), "dans le dossier temporaire");
                Directory.CreateDirectory(Path.Combine(chemistry, "Sous", "2026"));
                File.AppendAllText(Path.Combine(folder, ".suivi", "coffre.json"), " ");
            });
        }
        finally
        {
            VaultConversion.BeforeDiscarding.Value = null;
        }

        Assert.IsTrue(swapped);
        Assert.IsFalse(result.Succeeded, result.Message);
        foreach (var (file, content) in precious)
        {
            Assert.IsTrue(File.Exists(file), $"« {Path.GetRelativePath(victim, file)} » est encore là, ailleurs : ni un fichier du même nom, ni un arbre");
            Assert.AreEqual(content, File.ReadAllText(file));
        }
        Assert.HasCount(3, renamed);
        Assert.IsTrue(renamed.TrueForAll(done => !done), "un dossier tenu ne se renomme pas, ni ses parents jusqu'au dossier temporaire");
        Assert.DoesNotContain("n'a pas pu être retiré", result.Message, "la jonction retirée comme lien, le dossier temporaire l'est tout entier");
        Assert.AreEqual(0, Leftovers(place));
        Assert.IsTrue(File.Exists(Path.Combine(moved, "Atome.md")), "le dossier déplacé par l'autre compte reste où il l'a mis");
    }

    [TestMethod]
    public void A_temporary_folder_that_does_not_open_is_left_named_and_marked()
    {
        using var vault = SmallVault();
        using var source = new Place();
        Assert.IsTrue(VaultConversion.Encrypt(vault.Root, source.Encrypted, Password, PasswordKeys.NewPbkdf2()).Succeeded);
        using var place = new Place();

        // Un droit retiré sur le dossier temporaire : il ne se liste plus, et le nettoyage ne peut pas le tenir.
        IDisposable? denial = null;
        ConversionResult refused;
        try
        {
            refused = VaultConversion.Decrypt(source.Encrypted, place.Decrypted, Password, folder =>
            {
                File.AppendAllText(Path.Combine(folder, ".suivi", "coffre.json"), " ");
                denial = Deny(folder);
            });
        }
        finally
        {
            denial?.Dispose();
        }

        var left = Directory.EnumerateDirectories(place.Root).Single(folder => Path.GetFileName(folder).Contains(".conversion-", StringComparison.Ordinal));
        Assert.IsFalse(refused.Succeeded, refused.Message);
        Assert.Contains($"Le dossier temporaire « {left} » n'a pas pu être retiré", refused.Message);
        Assert.IsTrue(File.Exists(Path.Combine(left, VaultConversion.MarkFile)), "marqué : la conversion suivante le nommera");
        var again = AfterCut(place, 0, () => VaultConversion.Decrypt(source.Encrypted, place.Decrypted, Password));
        Assert.IsTrue(again.Succeeded, again.Message);
    }

    /// <summary>
    /// Un dossier d'ailleurs, à côté de la destination, que le nettoyage ne doit jamais toucher : un fichier au nom d'une fiche
    /// du dossier temporaire, un arbre au nom d'un de ses dossiers, et d'autres fichiers.
    /// </summary>
    private static string Victim(Place place)
    {
        var victim = Directory.CreateDirectory(Path.Combine(place.Root, "ailleurs-precieux")).FullName;
        File.WriteAllText(Path.Combine(victim, "Atome.md"), "précieux");
        File.WriteAllText(Path.Combine(victim, "Mitose.md"), "précieux");
        Directory.CreateDirectory(Path.Combine(victim, "Sous", "2026"));
        File.WriteAllText(Path.Combine(victim, "Sous", "2026", "rapport.md"), "précieux");
        File.WriteAllText(Path.Combine(victim, "garder.md"), "précieux");
        return victim;
    }

    /// <summary>Les fichiers du dossier d'ailleurs et leur contenu, tels qu'ils sont avant la conversion.</summary>
    private static Dictionary<string, string> Precious(string victim) =>
        Directory.EnumerateFiles(victim, "*", SearchOption.AllDirectories).ToDictionary(file => file, File.ReadAllText, StringComparer.Ordinal);
}
