using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using KyfRev.Conversion;
using KyfRev.Infrastructure.Crypto;
using KyfRev.Infrastructure.Vault.Files;
using KyfRev.Infrastructure.Vault.Tests.Support;
using Microsoft.Win32.SafeHandles;
using static KyfRev.Infrastructure.Vault.Tests.Support.FolderRights;

namespace KyfRev.Infrastructure.Vault.Tests;

/// <summary>
/// Ce qu'une conversion efface (son dossier temporaire refusé ou arrêté, son marqueur retiré avant le renommage) face à un autre
/// compte qui peut écrire à côté de la destination et y pose des jonctions, ou un autre dossier, au mauvais moment : ce qui est
/// ailleurs reste intact.
/// </summary>
public sealed partial class ConversionTests
{
    [TestMethod]
    public void A_temporary_folder_swapped_for_a_junction_before_its_mark_is_never_emptied()
    {
        using var vault = SmallVault();
        using var source = EncryptedSource(vault);

        foreach (var decrypting in new[] { false, true })
        {
            using var place = new Place();
            var victim = Victim(place);
            var precious = Precious(victim);
            string? swapped = null;

            // Un autre compte remplace le dossier temporaire, créé vide, par une jonction vers ailleurs, avant le marqueur. Un
            // chiffrement refuse aussitôt, le dossier n'étant plus vide ; un déchiffrement y écrit, puis ne relit pas un fichier.
            var result = Refused(vault, source, place, decrypting, temporary =>
            {
                swapped = temporary;
                Directory.Delete(temporary);
                FileLinks.CreateDirectoryLink(temporary, victim);
            });

            var what = decrypting ? "déchiffrement" : "chiffrement";
            AssertIntact(precious, what);
            Assert.EndsWith($" Un lien vers « {victim} » a pris la place du dossier temporaire « {swapped} » : rien n'a été effacé dans « {victim} ». Ne retirez que le lien. Après un déchiffrement, une partie du coffre en clair a pu y être écrite.", result.Message, what);
            Assert.IsNotNull(new DirectoryInfo(swapped!).LinkTarget, $"{what} : la jonction reste, nommée");
            Assert.AreEqual(decrypting, File.Exists(Path.Combine(victim, VaultConversion.MarkFile)), $"{what} : le nettoyage ne pose pas de marqueur à travers le lien ; seul le déchiffrement y avait posé le sien");
        }
    }

    [TestMethod]
    public void A_broken_junction_in_place_of_the_temporary_folder_is_said()
    {
        using var vault = SmallVault();
        using var source = EncryptedSource(vault);
        using var place = new Place();
        var target = Directory.CreateDirectory(Path.Combine(place.Root, "bientot-parti")).FullName;
        string? swapped = null;

        var result = Refused(vault, source, place, decrypting: true, temporary =>
        {
            swapped = temporary;
            Directory.Delete(temporary);
            FileLinks.CreateDirectoryLink(temporary, target);
            Directory.Delete(target);
        });

        Assert.Contains($"Un lien vers « {target} » a pris la place du dossier temporaire « {swapped} »", result.Message);
        Assert.IsNotNull(new DirectoryInfo(swapped!).LinkTarget, "la jonction reste");
    }

    [TestMethod]
    public void Another_folder_or_file_that_took_the_temporary_name_is_never_erased()
    {
        using var vault = SmallVault();
        using var source = EncryptedSource(vault);

        foreach (var decrypting in new[] { false, true })
        {
            using var place = new Place();
            var victim = Victim(place);
            var precious = Precious(victim);
            string? swapped = null;

            // Un vrai dossier, et non un lien, prend le nom du dossier temporaire, avant le marqueur.
            var result = Refused(vault, source, place, decrypting, temporary =>
            {
                swapped = temporary;
                Directory.Move(temporary, Path.Combine(place.Root, "deplace"));
                Directory.Move(victim, temporary);
            });

            var what = decrypting ? "déchiffrement" : "chiffrement";
            AssertIntact(precious.ToDictionary(entry => entry.Key.Replace(victim, swapped, StringComparison.Ordinal), entry => entry.Value), what);
            Assert.Contains($"« {swapped} » n'est plus le dossier temporaire de cette conversion : rien n'y a été effacé.", result.Message, what);
            Assert.DoesNotContain("retirez-le à la main", result.Message, $"{what} : on ne demande pas d'effacer le dossier d'un autre");
        }

        using var other = new Place();
        string? file = null;
        var refused = Refused(vault, source, other, decrypting: true, temporary =>
        {
            file = temporary;
            Directory.Delete(temporary);
            File.WriteAllText(temporary, "à un autre");
        });
        Assert.AreEqual("à un autre", File.ReadAllText(file!));
        Assert.Contains($"« {file} » n'est plus le dossier temporaire de cette conversion", refused.Message);
    }

    [TestMethod]
    [SupportedOSPlatform("windows")]
    public void A_folder_whose_name_ends_with_a_dot_is_emptied_itself_never_the_junction_beside_it()
    {
        using var vault = SmallVault();
        using var source = EncryptedSource(vault);
        using var place = new Place();
        var victim = Victim(place);
        var precious = Precious(victim);
        DottedTrap? trap = null;
        try
        {
            string? temporary = null;
            var result = VaultConversion.Decrypt(source.Encrypted, place.Decrypted, Password, folder =>
            {
                temporary = folder;
                trap = new DottedTrap(Path.Combine(folder, "fiches"), victim);
                Spoil(folder);
            });

            Assert.IsFalse(result.Succeeded, result.Message);
            AssertIntact(precious, "« d. » est vidé lui-même, jamais la cible de « d »");
            Assert.IsFalse(Path.Exists(trap!.Dotted), "« d. » est retiré");
            Assert.AreEqual("d", Path.GetFileName(Directory.EnumerateFileSystemEntries(Path.Combine(temporary!, "fiches")).Single()), "la jonction, que l'autre compte tient, reste seule");
            Assert.Contains($"(« {Path.Combine("fiches", "d")} » : {WindowsMessage(32)})", result.Message);
        }
        finally
        {
            trap?.Dispose();
        }
    }

    [TestMethod]
    public void A_junction_set_beside_a_folder_already_listed_never_takes_its_place()
    {
        using var vault = SmallVault();
        using var source = EncryptedSource(vault);
        using var place = new Place();
        var victim = Victim(place);
        var precious = Precious(victim);
        var sheets = string.Empty;
        var dotted = string.Empty;
        try
        {
            // « d. » listé, un autre compte pose la jonction « d » avant que le nettoyage ne l'ouvre : par son chemin, c'est elle
            // que Windows ouvrirait.
            var result = Hooked(
                path =>
                {
                    if (Path.GetDirectoryName(path) == sheets && !Path.Exists(Path.Combine(sheets, "d")))
                    {
                        FileLinks.CreateDirectoryLink(Path.Combine(sheets, "d"), victim);
                    }
                },
                () => VaultConversion.Decrypt(source.Encrypted, place.Decrypted, Password, folder =>
                {
                    sheets = Path.Combine(folder, "fiches");
                    dotted = @"\\?\" + Path.Combine(sheets, "d.");
                    Directory.CreateDirectory(dotted);
                    File.WriteAllText(Path.Combine(dotted, "Atome.md"), "dans le dossier temporaire");
                    Spoil(folder);
                }));

            AssertIntact(precious, "la jonction n'est jamais traversée");
            Assert.IsFalse(Path.Exists(dotted), "« d. » est vidé et retiré");
            Assert.IsNotNull(new DirectoryInfo(Path.Combine(sheets, "d")).LinkTarget, "la jonction, posée après la liste, reste");
            Assert.Contains($"(« fiches » : {WindowsMessage(145)})", result.Message);
        }
        finally
        {
            if (Path.Exists(Path.Combine(sheets, "d")))
            {
                Directory.Delete(Path.Combine(sheets, "d"));
            }
            if (Path.Exists(dotted))
            {
                Directory.Delete(dotted, recursive: true);
            }
        }
    }

    [TestMethod]
    public void A_temporary_folder_made_a_mount_point_in_place_never_leads_outside()
    {
        using var vault = SmallVault();
        using var source = EncryptedSource(vault);
        using var place = new Place();
        var victim = Victim(place);
        var precious = Precious(victim);
        var away = Directory.CreateDirectory(Path.Combine(place.Root, "sortis")).FullName;
        string? temporary = null;
        var mounted = false;

        // Le dossier temporaire listé, un autre compte en sort tout ce qu'il contient, même le marqueur, puis en fait, sur place,
        // un point de montage vers ailleurs : un dossier tenu ne se renomme pas, mais cela, si.
        var result = Hooked(
            _ =>
            {
                if (mounted)
                {
                    return;
                }
                mounted = true;
                foreach (var entry in new DirectoryInfo(temporary!).GetFileSystemInfos())
                {
                    Directory.Move(entry.FullName, Path.Combine(away, entry.Name));
                }
                FileLinks.SetMountPoint(temporary!, victim);
            },
            () => VaultConversion.Decrypt(source.Encrypted, place.Decrypted, Password, folder =>
            {
                temporary = folder;
                // Un fichier à la racine s'efface avant tout dossier : aucun n'est encore tenu quand l'autre compte agit.
                File.WriteAllText(Path.Combine(folder, "Atome.md"), "dans le dossier temporaire");
                Spoil(folder);
            }));

        Assert.IsTrue(mounted);
        Assert.IsFalse(result.Succeeded, result.Message);
        AssertIntact(precious, "les noms listés ne s'effacent jamais à travers le point de montage");
        Assert.Contains($"a pris la place du dossier temporaire « {temporary} »", result.Message);
        Assert.IsTrue(File.Exists(Path.Combine(away, "fiches", "Révolution.md")), "ce que l'autre compte a sorti reste où il l'a mis");
    }

    [TestMethod]
    public void A_subfolder_swapped_for_a_junction_during_the_cleanup_never_leads_outside()
    {
        using var vault = SmallVault();
        using var source = EncryptedSource(vault);
        using var place = new Place();
        var victim = Victim(place);
        var precious = Precious(victim);
        var moved = Path.Combine(place.Root, "Chimie-deplace");
        string? temporary = null;
        var renamed = new List<bool>();
        var swapped = false;

        // Pendant que le nettoyage vide « fiches\Biologie », un autre compte essaie de renommer ce dossier, son parent, puis le
        // dossier temporaire ; enfin il remplace « fiches\Chimie », que le nettoyage n'a pas encore ouvert, par une jonction.
        var result = Hooked(
            path =>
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
            },
            () => VaultConversion.Decrypt(source.Encrypted, place.Decrypted, Password, folder =>
            {
                temporary = folder;
                var chemistry = Directory.CreateDirectory(Path.Combine(folder, "fiches", "Chimie", "Sous", "2026")).Parent!.Parent!.FullName;
                File.WriteAllText(Path.Combine(chemistry, "Atome.md"), "dans le dossier temporaire");
                Spoil(folder);
            }));

        Assert.IsTrue(swapped);
        Assert.IsFalse(result.Succeeded, result.Message);
        AssertIntact(precious, "ni un fichier du même nom, ni un arbre");
        Assert.HasCount(3, renamed);
        Assert.IsTrue(renamed.TrueForAll(done => !done), "un dossier tenu ne se renomme pas, ni ses parents jusqu'au dossier temporaire");
        Assert.DoesNotContain("dossier temporaire", result.Message, "la jonction retirée comme lien, il est retiré tout entier");
        Assert.AreEqual(0, Leftovers(place));
        Assert.IsTrue(File.Exists(Path.Combine(moved, "Atome.md")), "le dossier déplacé par l'autre compte reste où il l'a mis");
    }

    [TestMethod]
    [SupportedOSPlatform("windows")]
    public void A_mark_swapped_for_a_trap_once_all_is_verified_erases_nothing_elsewhere()
    {
        using var vault = SmallVault();
        using var source = EncryptedSource(vault);

        foreach (var decrypting in new[] { false, true })
        {
            using var place = new Place();
            var victim = Victim(place);
            var precious = Precious(victim);
            var away = Path.Combine(place.Root, "marqueur-deplace");
            string? temporary = null;
            DottedTrap? trap = null;

            // Tout est écrit ; un autre compte renomme le marqueur, que la conversion tient, et met à sa place un dossier piégé.
            void Trap(string folder)
            {
                temporary = folder;
                var mark = Path.Combine(folder, VaultConversion.MarkFile);
                File.Move(mark, away);
                trap = new DottedTrap(Directory.CreateDirectory(mark).FullName, victim);
            }
            try
            {
                var result = decrypting
                    ? VaultConversion.Decrypt(source.Encrypted, place.Decrypted, Password, Trap)
                    : VaultConversion.Encrypt(vault.Root, place.Encrypted, Password, PasswordKeys.NewPbkdf2(), Trap);

                var what = decrypting ? "déchiffrement" : "chiffrement";
                AssertIntact(precious, what);
                Assert.IsFalse(File.Exists(away), $"{what} : le fichier que la conversion tient est effacé, où qu'il soit");
                Assert.IsFalse(result.Succeeded, $"{what} : un coffre où quelqu'un a posé autre chose ne prend pas son nom");
                Assert.Contains($"« {VaultConversion.MarkFile} » a été remplacé pendant la conversion", result.Message, what);
                Assert.AreEqual(VaultConversion.MarkFile, Path.GetFileName(Directory.EnumerateFileSystemEntries(temporary!).Single()), $"{what} : seul reste le piège, que l'autre compte tient");
            }
            finally
            {
                trap?.Dispose();
            }
        }
    }

    [TestMethod]
    public void A_mark_swapped_for_another_file_or_folder_refuses_and_everything_is_removed()
    {
        using var vault = SmallVault();
        using var source = EncryptedSource(vault);

        foreach (var folder in new[] { false, true })
        {
            using var place = new Place();

            var result = VaultConversion.Decrypt(source.Encrypted, place.Decrypted, Password, temporary =>
            {
                var mark = Path.Combine(temporary, VaultConversion.MarkFile);
                File.Move(mark, Path.Combine(place.Root, "marqueur-deplace"));
                if (folder)
                {
                    File.WriteAllText(Path.Combine(Directory.CreateDirectory(mark).FullName, "dedans.md"), "à un autre");
                }
                else
                {
                    File.WriteAllText(mark, "à un autre");
                }
            });

            Assert.IsFalse(result.Succeeded, result.Message);
            Assert.Contains("a été remplacé pendant la conversion", result.Message);
            Assert.IsFalse(Directory.Exists(place.Decrypted));
            Assert.AreEqual(0, Leftovers(place), "le dossier temporaire est retiré tout entier");
        }
    }

    [TestMethod]
    public void A_mark_that_does_not_erase_refuses_the_conversion_and_leaves_nothing_half_written()
    {
        using var vault = SmallVault();
        using var source = EncryptedSource(vault);

        foreach (var cut in new[] { false, true })
        {
            using var place = new Place();
            var failures = 0;

            // Le retrait du marqueur échoue une fois, puis comme après une coupure : plus rien ne s'efface.
            var result = Hooked(
                _ =>
                {
                    if (failures == 0 || cut)
                    {
                        failures++;
                        throw new IOException("Coupure simulée");
                    }
                },
                () => VaultConversion.Decrypt(source.Encrypted, place.Decrypted, Password));

            Assert.IsFalse(result.Succeeded, result.Message);
            Assert.Contains("Coupure simulée", result.Message);
            Assert.IsFalse(Directory.Exists(place.Decrypted), "pas de destination");
            Assert.AreEqual(cut ? 1 : 0, Leftovers(place));
            var again = AfterCut(place, 0, () => VaultConversion.Decrypt(source.Encrypted, place.Decrypted, Password));
            Assert.IsTrue(again.Succeeded, again.Message);
        }
    }

    [TestMethod]
    public void An_encryption_that_does_not_read_back_the_same_is_refused_and_cleaned()
    {
        using var vault = SmallVault();
        using var place = new Place();

        // Le coffre chiffré s'ouvre, mais un fichier n'y est plus celui de la source.
        var result = VaultConversion.Encrypt(vault.Root, place.Encrypted, Password, PasswordKeys.NewPbkdf2(), temporary =>
        {
            using var written = EncryptedVault.Open(temporary, EncryptedVault.ReadHeader(temporary).Open(Password), DiskStorage.Instance);
            written.Write("fiches/Révolution.md", "un autre texte"u8);
            written.Flush();
        });

        Assert.IsFalse(result.Succeeded, result.Message);
        Assert.DoesNotContain("dossier temporaire", result.Message);
        Assert.IsFalse(Directory.Exists(place.Encrypted));
        Assert.AreEqual(0, Leftovers(place));
    }

    [TestMethod]
    public void A_file_that_does_not_erase_does_not_keep_the_others()
    {
        using var vault = SmallVault();
        using var source = EncryptedSource(vault);
        using var place = new Place();
        string? temporary = null;
        FileStream? held = null;
        ConversionResult result;
        try
        {
            // Un autre programme tient un fichier du premier dossier, « .suivi » : tout le reste, en clair, s'efface quand même.
            result = VaultConversion.Decrypt(source.Encrypted, place.Decrypted, Password, folder =>
            {
                temporary = folder;
                Spoil(folder);
                held = new FileStream(Path.Combine(folder, ".suivi", "coffre.json"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            });
        }
        finally
        {
            held?.Dispose();
        }

        var left = Directory.EnumerateFiles(temporary!, "*", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(temporary!, file)).Order(StringComparer.Ordinal).ToList();
        CollectionAssert.AreEqual(new[] { VaultConversion.MarkFile, Path.Combine(".suivi", "coffre.json") }, left, "le fichier tenu et le marqueur, rien d'autre");
        Assert.IsFalse(Directory.Exists(Path.Combine(temporary!, "fiches")));
        Assert.Contains($"Le dossier temporaire « {temporary} » n'a pas pu être retiré (« {Path.Combine(".suivi", "coffre.json")} » : {WindowsMessage(32)}) : retirez-le à la main", result.Message, "la raison, dans la langue de Windows");
    }

    [TestMethod]
    [SupportedOSPlatform("windows")]
    public void A_temporary_folder_held_by_another_program_is_emptied_marked_and_named()
    {
        using var vault = SmallVault();
        using var source = EncryptedSource(vault);
        using var place = new Place();
        string? temporary = null;
        SafeFileHandle? held = null;
        ConversionResult result;
        try
        {
            // Un autre programme tient le dossier avec le droit de l'effacer, sans partager ce droit.
            result = VaultConversion.Decrypt(source.Encrypted, place.Decrypted, Password, folder =>
            {
                temporary = folder;
                Spoil(folder);
                held = HeldFolders.Open(folder);
            });
        }
        finally
        {
            held?.Dispose();
        }

        Assert.AreEqual(VaultConversion.MarkFile, Path.GetFileName(Directory.EnumerateFileSystemEntries(temporary!).Single()), "rien en clair ne reste");
        Assert.Contains($"Le dossier temporaire « {temporary} » n'a pas pu être retiré ({WindowsMessage(32)})", result.Message);
    }

    [TestMethod]
    public void A_temporary_folder_that_does_not_open_is_left_named_and_marked_again()
    {
        using var vault = SmallVault();
        using var source = EncryptedSource(vault);
        using var place = new Place();
        string? temporary = null;
        IDisposable? denial = null;
        ConversionResult refused;
        try
        {
            // Le marqueur retiré, le renommage échoue : la destination est apparue. Un droit retiré empêche alors le nettoyage de
            // lister le dossier temporaire.
            refused = VaultConversion.Decrypt(source.Encrypted, place.Decrypted, Password, folder =>
            {
                temporary = folder;
                Directory.CreateDirectory(place.Decrypted);
                denial = Deny(folder);
            });
        }
        finally
        {
            denial?.Dispose();
        }

        Assert.IsFalse(refused.Succeeded, refused.Message);
        Assert.Contains($"Le dossier temporaire « {temporary} » n'a pas pu être retiré ({WindowsMessage(5)})", refused.Message);
        Assert.IsTrue(File.Exists(Path.Combine(temporary!, VaultConversion.MarkFile)), "reposé : la conversion suivante le nommera");
        Assert.IsTrue(File.Exists(Path.Combine(temporary!, "fiches", "Révolution.md")), "rien n'est effacé");
    }

    /// <summary>Le petit coffre, chiffré : la source des déchiffrements.</summary>
    private static Place EncryptedSource(TemporaryVault vault)
    {
        var source = new Place();
        Assert.IsTrue(VaultConversion.Encrypt(vault.Root, source.Encrypted, Password, PasswordKeys.NewPbkdf2()).Succeeded);
        return source;
    }

    /// <summary>
    /// Une conversion dont le dossier temporaire, créé vide, passe par <paramref name="created"/> avant son marqueur, et qui
    /// refuse, au plus tard quand un fichier ne se relit pas à l'identique.
    /// </summary>
    private static ConversionResult Refused(TemporaryVault vault, Place source, Place place, bool decrypting, Action<string> created)
    {
        ConversionResult result;
        if (decrypting)
        {
            result = VaultConversion.Decrypt(source.Encrypted, place.Decrypted, Password, Spoil, created: created);
        }
        else
        {
            using var plan = VaultConversion.Prepare(vault.Root, Password, PasswordKeys.NewPbkdf2()).Plan!;
            result = VaultConversion.Encrypt(plan, place.Encrypted, created: created);
        }
        Assert.IsFalse(result.Succeeded, result.Message);
        return result;
    }

    /// <summary>Un fichier déchiffré qui ne se relit plus à l'identique : la conversion refuse, et se nettoie.</summary>
    private static void Spoil(string temporary) => File.AppendAllText(Path.Combine(temporary, ".suivi", "coffre.json"), " ");

    /// <summary>La conversion <paramref name="convert"/>, <paramref name="beforeErasing"/> appelé avant chacun de ses effacements.</summary>
    private static ConversionResult Hooked(Action<string> beforeErasing, Func<ConversionResult> convert)
    {
        VaultConversion.BeforeErasing.Value = beforeErasing;
        try
        {
            return convert();
        }
        finally
        {
            VaultConversion.BeforeErasing.Value = null;
        }
    }

    /// <summary>Le message de Windows pour ce code, tel que la conversion le donne.</summary>
    private static string WindowsMessage(int code) => Marshal.GetPInvokeErrorMessage(code).TrimEnd().TrimEnd('.');

    /// <summary>
    /// Un dossier d'ailleurs, à côté de la destination, que la conversion ne doit jamais toucher : des fichiers et des dossiers
    /// aux noms de ce que contient le dossier temporaire, et d'autres.
    /// </summary>
    private static string Victim(Place place)
    {
        var victim = Directory.CreateDirectory(Path.Combine(place.Root, "ailleurs-precieux")).FullName;
        File.WriteAllText(Path.Combine(victim, "Atome.md"), "précieux");
        File.WriteAllText(Path.Combine(victim, "garder.md"), "précieux");
        foreach (var folder in new[] { "Sous", "fiches" })
        {
            Directory.CreateDirectory(Path.Combine(victim, folder, "2026"));
            File.WriteAllText(Path.Combine(victim, folder, "2026", "rapport.md"), "précieux");
        }
        return victim;
    }

    /// <summary>Les fichiers du dossier d'ailleurs et leur contenu, tels qu'ils sont avant la conversion.</summary>
    private static Dictionary<string, string> Precious(string victim) =>
        Directory.EnumerateFiles(victim, "*", SearchOption.AllDirectories).ToDictionary(file => file, File.ReadAllText, StringComparer.Ordinal);

    private static void AssertIntact(Dictionary<string, string> precious, string what)
    {
        foreach (var (file, content) in precious)
        {
            Assert.IsTrue(File.Exists(file), $"{what} : « {file} » est encore là, ailleurs");
            Assert.AreEqual(content, File.ReadAllText(file), what);
        }
    }

    /// <summary>
    /// Dans un dossier, un vrai dossier « d. », que seul un chemin en <c>\\?\</c> sait écrire, et à côté une jonction « d » vers
    /// ailleurs, qu'un autre compte tient pour qu'elle ne s'efface pas : Windows lit « …\d.\ » comme « …\d\ », donc à travers la
    /// jonction. Relâche et retire les deux à la libération.
    /// </summary>
    [SupportedOSPlatform("windows")]
    private sealed class DottedTrap : IDisposable
    {
        private readonly string _link;
        private readonly SafeFileHandle _held;

        public DottedTrap(string folder, string victim)
        {
            Dotted = @"\\?\" + Path.Combine(folder, "d.");
            Directory.CreateDirectory(Dotted);
            File.WriteAllText(Path.Combine(Dotted, "Atome.md"), "dans le dossier temporaire");
            _link = Path.Combine(folder, "d");
            FileLinks.CreateDirectoryLink(_link, victim);
            _held = HeldFolders.Open(_link);
        }

        /// <summary>Le chemin de « d. », en <c>\\?\</c>.</summary>
        public string Dotted { get; }

        public void Dispose()
        {
            _held.Dispose();
            if (Path.Exists(_link))
            {
                Directory.Delete(_link);
            }
            if (Path.Exists(Dotted))
            {
                Directory.Delete(Dotted, recursive: true);
            }
        }
    }
}
