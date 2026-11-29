using System.Globalization;
using System.Resources;

namespace KyfRev.Presentation.Wpf.Schemas;

/// <summary>Textes de l'hôte des schémas réseau, lus dans les ressources (<c>Resources/SchemaText.resx</c>).</summary>
public static class SchemaText
{
    private static readonly ResourceManager Resources = new("KyfRev.Presentation.Wpf.Resources.SchemaText", typeof(SchemaText).Assembly);

    /// <summary>« Appel refusé. ».</summary>
    public static string BadCall => Text(nameof(BadCall));

    /// <summary>« L'image n'a pas pu être copiée… ».</summary>
    public static string ClipboardBusy => Text(nameof(ClipboardBusy));

    /// <summary>« Le schéma réseau est illisible ou absent. ».</summary>
    public static string Unavailable => Text(nameof(Unavailable));

    /// <summary>« Schéma réseau : le module est désactivé… ».</summary>
    public static string ModuleOff => Text(nameof(ModuleOff));

    /// <summary>« Schéma réseau vide. ».</summary>
    public static string EmptyBlock => Text(nameof(EmptyBlock));

    /// <summary>« Double-cliquer pour le modifier ».</summary>
    public static string EditHint => Text(nameof(EditHint));

    /// <summary>« Ce schéma est encore rangé dans la fiche (format de la 0.x)… ».</summary>
    public static string InlineHint => Text(nameof(InlineHint));

    /// <summary>« Dessin du schéma réseau ».</summary>
    public static string PictureName => Text(nameof(PictureName));

    /// <summary>« Écrivez un nom, ou choisissez un schéma. ».</summary>
    public static string NothingChosen => Text(nameof(NothingChosen));

    /// <summary>« Choisir un schéma à importer ».</summary>
    public static string ChooseFile => Text(nameof(ChooseFile));

    /// <summary>« Le moteur web n'a pas pu démarrer : {0} ».</summary>
    public static string EngineFailedOf(object reason) => Format("EngineFailed", reason);

    /// <summary>« Choisir une configuration à joindre ».</summary>
    public static string ChooseConfig => Text(nameof(ChooseConfig));

    /// <summary>« Configurations (*.txt, *.cfg, *.conf, *.log)|… ».</summary>
    public static string ConfigFilter => Text(nameof(ConfigFilter));

    /// <summary>« Schémas (*.json, *.drawio, *.xml, *.vsdx)|… » ; un ancien .vsd se choisit aussi, pour que l'îlot dise quoi en faire.</summary>
    public static string FileFilter => Text(nameof(FileFilter));

    /// <summary>« Choisir une image pour le schéma » (37C).</summary>
    public static string ChooseImage => Text(nameof(ChooseImage));

    /// <summary>« Images (*.png, *.jpg, *.jpeg, *.svg)|… ».</summary>
    public static string ImageFilter => Text(nameof(ImageFilter));

    /// <summary>« Schémas réseau ».</summary>
    public static string IslandName => Text(nameof(IslandName));

    /// <summary>« Pages du schéma » : le sélecteur des pages, dans une fiche.</summary>
    public static string PagesName => Text(nameof(PagesName));

    /// <summary>« Page « {0} » ».</summary>
    public static string PageNamed(string name) => Format(nameof(PageNamed), name);

    /// <summary>« Les autres pages » : le bouton « … » du sélecteur.</summary>
    public static string OtherPages => Text(nameof(OtherPages));

    /// <summary>« Dossier technique enregistré en page web : {0} » (35A).</summary>
    public static string DossierPageSaved(string path) => Format(nameof(DossierPageSaved), path);

    /// <summary>« Dossier technique enregistré dans {0}… » (35A).</summary>
    public static string DossierSaved(string path) => Format(nameof(DossierSaved), path);

    /// <summary>« Partie » : la colonne des parties, au sommaire du dossier imprimé (35A).</summary>
    public static string DossierPart => Text(nameof(DossierPart));

    /// <summary>« Page » : la colonne des numéros de page, au sommaire du dossier imprimé (35A).</summary>
    public static string DossierPage => Text(nameof(DossierPage));

    private static string Text(string name) => Resources.GetString(name, CultureInfo.InvariantCulture)!;

    private static string Format(string name, params object[] arguments) => string.Format(CultureInfo.InvariantCulture, Text(name), arguments);
}
