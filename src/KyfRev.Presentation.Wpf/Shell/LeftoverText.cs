using System.Globalization;
using System.Resources;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>
/// La phrase de la bande, en trois morceaux : ce qui précède le gras, le gras (« en clair », après un déchiffrement ; rien
/// sinon), et ce qui le suit.
/// </summary>
/// <param name="Before">Ce qui précède le gras.</param>
/// <param name="Strong">Le gras ; vide quand la phrase n'en a pas.</param>
/// <param name="After">Ce qui suit le gras.</param>
public readonly record struct LeftoverSentence(string Before, string Strong, string After)
{
    /// <summary>La phrase entière, telle que le lecteur d'écran la lit.</summary>
    public string Text => Before + Strong + After;
}

/// <summary>
/// Textes d'un dossier de conversion resté (rangée 61), lus dans les ressources (<c>Resources/LeftoverText.resx</c>) : la bande,
/// la fenêtre qui le retire, et ses deux pastilles. Le nom du dossier, et l'élément qui ne s'efface pas, sont isolés dans la
/// phrase (<see cref="ClosingText.Isolated"/>) : écrits de droite à gauche, ils n'emportent pas la suite avec eux. Les nombres
/// s'écrivent à la française (« 1 530 fichiers », « 1 fichier »), la taille comme dans les Paramètres.
/// </summary>
public static class LeftoverText
{
    private static readonly ResourceManager Resources = new("KyfRev.Presentation.Wpf.Resources.LeftoverText", typeof(LeftoverText).Assembly);

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>« Afficher dans l'Explorateur ».</summary>
    public static string Reveal => Text(nameof(Reveal));

    /// <summary>« Retirer… » : le bouton de la bande, qui ouvre la fenêtre.</summary>
    public static string Ask => Text(nameof(Ask));

    /// <summary>« Plus tard » : le nom et l'infobulle de la croix de la bande.</summary>
    public static string Later => Text(nameof(Later));

    /// <summary>« Retirer ce dossier ? » : le titre de la fenêtre.</summary>
    public static string ConfirmTitle => Text(nameof(ConfirmTitle));

    /// <summary>« Retirer » : le bouton principal de la fenêtre.</summary>
    public static string Confirm => Text(nameof(Confirm));

    /// <summary>« Retrait… » : le bouton principal pendant l'effacement.</summary>
    public static string Retiring => Text(nameof(Retiring));

    /// <summary>« Réessayer » : le bouton principal après un échec.</summary>
    public static string Retry => Text(nameof(Retry));

    /// <summary>« Le dossier n'a pas pu être retiré entièrement » : le titre de l'échec, dans la fenêtre.</summary>
    public static string ErrorTitle => Text(nameof(ErrorTitle));

    /// <summary>« Dossier retiré. » : la pastille de la réussite.</summary>
    public static string Removed => Text(nameof(Removed));

    /// <summary>« Ce dossier a changé depuis la conversion : … » : la pastille d'un dossier qui n'est pas touché.</summary>
    public static string Changed => Text(nameof(Changed));

    /// <summary>La phrase de la bande pour <paramref name="leftover"/>, selon la conversion coupée.</summary>
    internal static LeftoverSentence BannerOf(ConversionLeftover leftover)
    {
        ArgumentNullException.ThrowIfNull(leftover);
        var name = ClosingText.Isolated(leftover.Name);
        return leftover.Kind switch
        {
            ConversionKind.Decryption => new(Text("BannerDecryptionBefore"), Text("BannerDecryptionStrong"), Format("BannerDecryptionAfter", name)),
            ConversionKind.Renewal => new(Format("BannerRenewal", name), string.Empty, string.Empty),
            _ => new(Format("BannerEncryption", name), string.Empty, string.Empty),
        };
    }

    /// <summary>Ce que dit la fenêtre avant d'effacer : après un déchiffrement, qu'une partie du coffre en clair s'y trouve.</summary>
    internal static string ConfirmOf(ConversionKind kind) => Text(kind == ConversionKind.Decryption ? "ConfirmDecryption" : "ConfirmOther");

    /// <summary>« 714 fichiers · 180 Mo » ; « 1 fichier · 12 octets ».</summary>
    internal static string ContentsOf(LeftoverContents contents)
    {
        ArgumentNullException.ThrowIfNull(contents);
        // Les milliers séparés comme en français, par une espace insécable : « 1 530 » ne se coupe pas en fin de ligne.
        var count = contents.Files.ToString("N0", French);
        return Format(contents.Files > 1 ? "FilesMany" : "FilesOne", count, DataSettingsViewModel.SizeOf(contents.Bytes));
    }

    /// <summary>« « … » est utilisé par un autre programme. … » : <paramref name="item"/> par son chemin dans le dossier.</summary>
    internal static string HeldOf(string item) => Format("Held", ClosingText.Isolated(item));

    /// <summary>« « … » ne s'efface pas (…). … » : <paramref name="reason"/> est le message de Windows, sans point final.</summary>
    internal static string RefusedOf(string item, string reason) => Format("Refused", ClosingText.Isolated(item), reason);

    private static string Format(string name, params object[] values) => string.Format(CultureInfo.CurrentCulture, Text(name), values);

    private static string Text(string name) =>
        Resources.GetString(name, CultureInfo.CurrentUICulture) ?? throw new MissingManifestResourceException($"Texte « {name} » absent des ressources.");
}
