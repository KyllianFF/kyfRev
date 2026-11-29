using System.Globalization;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Les textes d'un fichier Markdown ouvert d'ailleurs (rangée 35C).</summary>
public static class OutsideText
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>Le nom de la vue.</summary>
    public const string Page = "Fichier d'ailleurs";

    /// <summary>Le bandeau.</summary>
    public const string NotInVault = "Ce fichier n'est pas dans votre coffre.";

    /// <summary>Le bouton principal du bandeau, et du clic droit.</summary>
    public const string AddToVault = "Ajouter au coffre…";

    /// <summary>Montrer le fichier dans l'Explorateur.</summary>
    public const string ShowInExplorer = "Montrer dans l'Explorateur";

    /// <summary>Le menu « ⋯ » du bandeau, en fenêtre étroite.</summary>
    public const string More = "Plus d'actions sur ce fichier";

    /// <summary>Ce qui n'existe qu'au coffre, à côté des modes.</summary>
    public const string OnlyInVault = "Réviser, surligner, définir : une fois dans le coffre";

    /// <summary>La même chose, en fenêtre étroite.</summary>
    public const string OnlyInVaultShort = "Réviser : une fois au coffre";

    /// <summary>Le fichier se lit.</summary>
    public const string Opening = "Ouverture du fichier…";

    /// <summary>Revenir à ce qui était ouvert, quand aucun coffre ne l'est.</summary>
    public const string Close = "Fermer ce fichier";

    /// <summary>Sans coffre ouvert, rien ne s'y ajoute.</summary>
    public const string NoVault = "Ouvrez votre coffre pour y ajouter ce fichier.";

    /// <summary>Un lien qui sort du dossier du fichier.</summary>
    public const string LinkOutside = "Ce lien mène hors du dossier de ce fichier, ou à un fichier absent : il ne s'ouvre pas.";

    /// <summary>La fenêtre « Ajouter au coffre ».</summary>
    public const string AddTitle = "Ajouter au coffre";

    /// <summary>Le dossier du coffre où il va.</summary>
    public const string Folder = "Dossier";

    /// <summary>La racine du coffre, dans la liste des dossiers.</summary>
    public const string RootFolder = "Racine du coffre";

    /// <summary>Copier : le choix par défaut.</summary>
    public const string Copy = "Copier dans le coffre";

    /// <summary>Déplacer.</summary>
    public const string Move = "Déplacer dans le coffre";

    /// <summary>En faire une fiche de révision.</summary>
    public const string AsSheet = "En faire une fiche de révision (sinon, une note)";

    /// <summary>Annuler.</summary>
    public const string Cancel = "Annuler";

    /// <summary>Ajouter.</summary>
    public const string Add = "Ajouter";

    /// <summary>« L'original reste dans Téléchargements. »</summary>
    public static string CopyHelp(string folder) => string.Format(French, "L'original reste dans {0}.", folder);

    /// <summary>« Il quitte Téléchargements (une seule copie). »</summary>
    public static string MoveHelp(string folder) => string.Format(French, "Il quitte {0} (une seule copie).", folder);

    /// <summary>« Copier aussi ses 2 images (img/ospf-zones.png…) ».</summary>
    public static string WithImages(IReadOnlyList<string> images)
    {
        ArgumentNullException.ThrowIfNull(images);
        return images.Count == 1
            ? string.Format(French, "Copier aussi son image ({0})", images[0])
            : string.Format(French, "Copier aussi ses {0} images ({1}…)", images.Count, images.Count == 0 ? string.Empty : images[0]);
    }

    /// <summary>Après l'ajout.</summary>
    public static string Added(string title) => string.Format(French, "« {0} » est maintenant dans votre coffre.", title);

    /// <summary>Après le déplacement.</summary>
    public static string AddedAndMoved(string title, string folder) => string.Format(French, "« {0} » est maintenant dans votre coffre : il a quitté {1}.", title, folder);

    /// <summary>Un coffre chiffré ne reçoit qu'une copie.</summary>
    public const string MoveEncrypted = "Votre coffre est chiffré : le fichier n'y entre qu'en copie, et l'original, en clair, reste où il est.";

    /// <summary>Le réglage, dans Paramètres › Démarrage.</summary>
    public const string Association = "Ouvrir les fichiers .md avec kyfRev";

    /// <summary>Son aide.</summary>
    public const string AssociationHelp = "kyfRev s'ajoute à « Ouvrir avec » pour les fichiers .md, pour vous seul. Windows garde le dernier mot : c'est lui qui demande quelle application les ouvre d'un double clic.";
}
