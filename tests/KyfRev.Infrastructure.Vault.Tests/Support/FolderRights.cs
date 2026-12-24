using System.Diagnostics;

namespace KyfRev.Infrastructure.Vault.Tests.Support;

/// <summary>Ce qu'un droit retiré, ou un autre compte, fait à un dossier : pour les essais des effacements.</summary>
internal static class FolderRights
{
    /// <summary>Interdit à ce compte de lister le dossier, jusqu'à la libération (par <c>icacls</c>, comme un droit retiré).</summary>
    public static IDisposable Deny(string folder)
    {
        var account = $@"{Environment.UserDomainName}\{Environment.UserName}";
        Icacls($"\"{folder}\" /deny \"{account}:(RD)\"");
        return new Denial(() => Icacls($"\"{folder}\" /remove:d \"{account}\""));
    }

    /// <summary>Renomme le dossier, puis le remet : faux si Windows refuse.</summary>
    public static bool TryRename(string folder)
    {
        try
        {
            Directory.Move(folder, folder + "-renomme");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
        Directory.Move(folder + "-renomme", folder);
        return true;
    }

    private static void Icacls(string arguments)
    {
        using var icacls = Process.Start(new ProcessStartInfo("icacls.exe", arguments) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true })!;
        icacls.StandardOutput.ReadToEnd();
        icacls.StandardError.ReadToEnd();
        icacls.WaitForExit();
        Assert.AreEqual(0, icacls.ExitCode, $"icacls {arguments}");
    }

    /// <summary>Un droit retiré, rendu à la libération.</summary>
    private sealed class Denial(Action restore) : IDisposable
    {
        public void Dispose() => restore();
    }
}
