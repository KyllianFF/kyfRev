using System.Globalization;

namespace KyfRev.Application.Model;

/// <summary>
/// L'identifiant d'un dossier, tel que Windows le donne par son handle (<c>FileIdInfo</c>) : il suit le dossier quand on le
/// renomme, et un autre dossier qui prend son nom n'a pas le même. C'est à lui qu'on reconnaît le dossier qu'une conversion a
/// créé (rangée 61).
/// </summary>
/// <param name="Volume">Le numéro de série du volume.</param>
/// <param name="Identifier">L'identifiant du dossier sur ce volume, sur 128 bits.</param>
public readonly record struct FolderIdentity(ulong Volume, UInt128 Identifier)
{
    private const int VolumeDigits = 16;
    private const int IdentifierDigits = 32;

    /// <summary>L'identifiant écrit : seize chiffres hexadécimaux, un tiret, trente-deux chiffres.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Volume:x16}-{Identifier:x32}");

    /// <summary>Relit exactement ce que <see cref="ToString"/> écrit : faux pour toute autre forme, plus courte comprise.</summary>
    public static bool TryParse(string? text, out FolderIdentity identity)
    {
        identity = default;
        if (text?.Length != VolumeDigits + 1 + IdentifierDigits || text[VolumeDigits] != '-'
            || !ulong.TryParse(text.AsSpan(0, VolumeDigits), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var volume)
            || !UInt128.TryParse(text.AsSpan(VolumeDigits + 1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var identifier))
        {
            return false;
        }
        identity = new FolderIdentity(volume, identifier);
        return true;
    }
}
