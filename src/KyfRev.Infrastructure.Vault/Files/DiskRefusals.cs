using KyfRev.Application;

namespace KyfRev.Infrastructure.Vault.Files;

/// <summary>
/// Ce qu'un échec du disque veut dire, d'après son code Windows. Le texte de l'exception ne sert pas : il change de langue d'un
/// poste à l'autre.
/// </summary>
internal static class DiskRefusals
{
    private const int FacilityWin32 = unchecked((int)0x80070000);
    private const int PathNotFound = 3;
    private const int NotReady = 21;
    private const int SharingViolation = 32;
    private const int LockViolation = 33;
    private const int HandleDiskFull = 39;
    private const int BadNetworkPath = 53;
    private const int DeviceNoLongerThere = 55;
    private const int UnexpectedNetworkError = 59;
    private const int NetworkNameDeleted = 64;
    private const int BadNetworkName = 67;
    private const int DiskFull = 112;
    private const int DeviceNotConnected = 1167;
    private const int NetworkUnreachable = 1231;
    private const int HostUnreachable = 1232;
    private const int DiskQuotaExceeded = 1295;

    /// <summary>
    /// La cause de cet échec. Un accès refusé (code 5) reste un refus : Windows le rend pour un droit qui manque comme pour un
    /// fichier tenu, et seul <see cref="AtomicFile"/>, qui connaît le fichier, peut les distinguer (<see cref="Held"/>).
    /// <see cref="RefusalCause.Unreachable"/> n'est qu'un soupçon, à vérifier : un réseau qui trébuche un instant rend les mêmes
    /// codes qu'un partage disparu. Un coffre chiffré enveloppe l'échec du disque dans
    /// le sien : le code se lit sous lui.
    /// </summary>
    public static RefusalCause CauseOf(Exception? failure)
    {
        for (var cause = failure; cause is not null; cause = cause.InnerException)
        {
            if (cause is IOException && MeaningOf(Win32CodeOf(cause)) is { } known)
            {
                return known;
            }
        }
        return RefusalCause.Refused;
    }

    /// <summary>Ce que dit ce code Windows ; rien s'il ne dit que « refusé ».</summary>
    private static RefusalCause? MeaningOf(int code) => code switch
    {
        SharingViolation or LockViolation => RefusalCause.Held,
        DiskFull or HandleDiskFull or DiskQuotaExceeded => RefusalCause.DiskFull,
        PathNotFound or NotReady or DeviceNotConnected or DeviceNoLongerThere
            or BadNetworkPath or BadNetworkName or NetworkNameDeleted or UnexpectedNetworkError or NetworkUnreachable or HostUnreachable => RefusalCause.Unreachable,
        _ => null,
    };

    /// <summary>Le code Windows de l'échec ; zéro s'il n'en vient pas.</summary>
    private static int Win32CodeOf(Exception failure) =>
        (failure.HResult & unchecked((int)0xFFFF0000)) == FacilityWin32 ? failure.HResult & 0xFFFF : 0;

    /// <summary>
    /// L'échec d'une écriture sur un fichier qu'un autre programme tient, quand Windows n'a rendu qu'un « accès refusé » : le
    /// message reste le sien, et le code dit ce qui a été constaté.
    /// </summary>
    public static IOException Held(UnauthorizedAccessException refused) => new(refused.Message, FacilityWin32 | SharingViolation);

    /// <summary>
    /// Vrai si un autre programme tient ce fichier ouvert : l'ouvrir seul, un instant et en lecture, échoue par un conflit de
    /// partage. Un fichier absent, ou dont l'accès est refusé, n'est pas tenu.
    /// </summary>
    public static bool IsHeld(string path)
    {
        try
        {
            using var alone = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
            return false;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return CauseOf(failure) == RefusalCause.Held;
        }
    }
}
