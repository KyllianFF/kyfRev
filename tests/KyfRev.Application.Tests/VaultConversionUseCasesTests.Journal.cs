using KyfRev.Application.Ports;

namespace KyfRev.Application.Tests;

/// <summary>
/// Ce que la conversion écrit au journal de diagnostic : le sens, l'issue et le nombre de fichiers, jamais le nom du coffre
/// ni un chemin, ni celui de la source, ni celui de la destination.
/// </summary>
public sealed partial class VaultConversionUseCasesTests
{
    [TestMethod]
    public void The_journal_tells_each_conversion_without_naming_the_vault()
    {
        using var scene = new Scene();
        var vaults = scene.App.Vaults;
        scene.OpenPlain();
        using var draft = vaults.PrepareEncryption(Password, Password).Value;
        Assert.IsNull(vaults.Close().Vault);
        var encrypted = vaults.Encrypt(draft);
        Assert.IsTrue(encrypted.Succeeded, encrypted.Message);

        // Le coffre chiffré, fermé à son tour, se déchiffre ailleurs : d'abord avec un mauvais mot de passe.
        Assert.AreEqual(scene.Encrypted, vaults.Unlock(scene.Encrypted, VaultSecret.Password(Password), remember: false).Vault);
        Assert.IsNull(vaults.Close().Vault);
        var parent = scene.Folder.PathOf("Ailleurs");
        Directory.CreateDirectory(parent);
        var refused = vaults.Decrypt(scene.Encrypted, parent, VaultSecret.Password("pas le bon mot de passe"));
        Assert.IsFalse(refused.Succeeded);
        var decrypted = vaults.Decrypt(scene.Encrypted, parent, VaultSecret.Password(Password));
        Assert.IsTrue(decrypted.Succeeded, decrypted.Message);

        // Puis ses clés se renouvellent, à son nom.
        var current = VaultSecret.Password(Password);
        Assert.AreEqual(scene.Encrypted, vaults.Unlock(scene.Encrypted, current, remember: false).Vault);
        using var renewal = vaults.PrepareRenewal(current, null, null).Value;
        Assert.IsNull(vaults.Close().Vault);
        var renewed = vaults.Renew(renewal, current);
        Assert.IsTrue(renewed.Succeeded, renewed.Message);

        var messages = scene.Logs.Entries.Select(entry => entry.Message).ToList();
        var journal = string.Join('\n', messages);
        CollectionAssert.Contains(messages, "Coffre fermé pour être converti (chiffré : False).", journal);
        CollectionAssert.Contains(messages, "Coffre fermé pour être converti (chiffré : True).", journal);
        CollectionAssert.Contains(messages, $"Conversion du coffre, chiffrement : réussie True, {encrypted.Files} fichier(s).", journal);
        CollectionAssert.Contains(messages, $"Conversion du coffre, déchiffrement : réussie False, {refused.Files} fichier(s).", journal);
        CollectionAssert.Contains(messages, $"Conversion du coffre, déchiffrement : réussie True, {decrypted.Files} fichier(s).", journal);
        CollectionAssert.Contains(messages, $"Conversion du coffre, renouvellement des clés : réussie True, {renewed.Files} fichier(s).", journal);
        Assert.IsGreaterThan(0, encrypted.Files);
        Assert.IsEmpty(scene.Logs.Mentioning(scene.Folder.Mark), "ni le nom du coffre ni un chemin :\n" + journal);
    }
}
