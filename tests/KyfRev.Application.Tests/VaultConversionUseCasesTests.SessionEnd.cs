using KyfRev.Application.Ports;
using KyfRev.Application.UseCases;
using KyfRev.Conversion;

namespace KyfRev.Application.Tests;

/// <summary>
/// La fin de la session Windows passe des cas d'usage à chaque conversion : arrêtée, elle n'écrit rien, et un renouvellement
/// arrêté n'échange pas les dossiers.
/// </summary>
public sealed partial class VaultConversionUseCasesTests
{
    private const string StoppedBySessionEnd = "La conversion a été arrêtée par la fin de la session Windows";

    [TestMethod]
    public void The_end_of_the_session_reaches_each_conversion_through_the_use_cases()
    {
        using var sessionEnd = new CancellationTokenSource();
        sessionEnd.Cancel();

        using (var plain = new Scene())
        {
            plain.OpenPlain();
            var vaults = plain.App.Vaults;
            using var draft = vaults.PrepareEncryption(Password, Password).Value;
            Assert.IsNull(vaults.Close().Vault);

            var encrypted = vaults.Encrypt(draft, sessionEnd: sessionEnd.Token);

            Assert.StartsWith(StoppedBySessionEnd, encrypted.Message);
            Assert.IsFalse(Directory.Exists(encrypted.Destination));
        }

        using var scene = new Scene();
        scene.OpenEncrypted();
        var app = scene.App.Vaults;
        var current = VaultSecret.Password(Password);
        using var renewal = app.PrepareRenewal(current, null, null).Value;
        Assert.IsNull(app.Close().Vault);

        var renewed = app.Renew(renewal, current, sessionEnd: sessionEnd.Token);
        var decrypted = app.Decrypt(scene.Folder.Vault, Path.GetDirectoryName(scene.Folder.Vault)!, current, sessionEnd: sessionEnd.Token);

        Assert.StartsWith(StoppedBySessionEnd, renewed.Message);
        Assert.IsTrue(Directory.Exists(scene.Folder.Vault), "le coffre garde son nom : rien n'est échangé");
        Assert.IsFalse(Directory.Exists(scene.Folder.Vault + VaultUseCases.RenewedSuffix));
        Assert.IsFalse(Directory.Exists(scene.Folder.Vault + VaultConversion.RetiredSuffix));
        Assert.StartsWith(StoppedBySessionEnd, decrypted.Message);
        Assert.IsFalse(Directory.Exists(decrypted.Destination));
    }
}
