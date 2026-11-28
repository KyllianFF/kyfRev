using System.Globalization;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Les textes des sept réglages de la rangée 36C, et de la mise en page rangée dans le coffre (36E).</summary>
public static class NewSettingsText
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>La pastille d'un réglage arrivé depuis peu.</summary>
    public const string New = "NOUVEAU";

    /// <summary>Ce qu'en dit le lecteur d'écran.</summary>
    public const string NewSpoken = "Nouveau réglage";

    /// <summary>Le réglage de la vue d'arrivée.</summary>
    public const string FirstView = "Première vue";

    /// <summary>Ce qu'il fait.</summary>
    public const string FirstViewHelp = "Celle qui s'ouvre avec kyfRev.";

    /// <summary>Aujourd'hui.</summary>
    public const string FirstViewToday = "Aujourd'hui";

    /// <summary>Le Carnet.</summary>
    public const string FirstViewSheets = "Carnet";

    /// <summary>La dernière vue ouverte.</summary>
    public const string FirstViewLast = "La dernière vue";

    /// <summary>Des mots qui mènent au réglage dans la recherche.</summary>
    public const string WordsFirstView = "ouverture ouvrir démarrage vue arrivée accueil carnet dernière";

    /// <summary>La carte du mode d'ouverture d'une fiche.</summary>
    public const string SheetOpening = "Ouvrir une fiche";

    /// <summary>Ce qu'elle règle.</summary>
    public const string SheetOpeningHelp = "Depuis le Carnet, Aujourd'hui ou la recherche.";

    /// <summary>Lire.</summary>
    public const string OpenRead = "Lire";

    /// <summary>Lire : rien ne change.</summary>
    public const string OpenReadHelp = "Comme aujourd'hui.";

    /// <summary>Réviser si elle est due.</summary>
    public const string OpenReviseIfDue = "Réviser si elle est due, sinon Lire";

    /// <summary>Écrire.</summary>
    public const string OpenWrite = "Écrire";

    /// <summary>Comme la dernière fois.</summary>
    public const string OpenLast = "Comme la dernière fois";

    /// <summary>Ce que veut dire « comme la dernière fois ».</summary>
    public const string OpenLastHelp = "Le mode quitté en dernier, fiche par fiche.";

    /// <summary>Des mots qui mènent au réglage dans la recherche.</summary>
    public const string WordsSheetOpening = "ouvrir fiche mode lire réviser écrire dernière fois";

    /// <summary>La carte du correcteur.</summary>
    public const string WritingTitle = "Écriture";

    /// <summary>Souligner les fautes.</summary>
    public const string SpellCheck = "Souligner les fautes";

    /// <summary>Où.</summary>
    public const string SpellCheckHelp = "Dans Écrire, en texte mis en forme et en Markdown.";

    /// <summary>Les langues du correcteur.</summary>
    public const string Languages = "Langues";

    /// <summary>Ce qu'elles font.</summary>
    public const string LanguagesHelp = "Un mot juste dans l'une d'elles n'est pas souligné.";

    /// <summary>Le français seul.</summary>
    public const string LanguagesFrench = "Français";

    /// <summary>Le français et l'anglais.</summary>
    public const string LanguagesBoth = "Français, anglais";

    /// <summary>L'anglais seul.</summary>
    public const string LanguagesEnglish = "Anglais";

    /// <summary>D'où vient le dictionnaire.</summary>
    public const string SpellingSource = "Le dictionnaire de Windows ; rien ne part en ligne.";

    /// <summary>Des mots qui mènent au correcteur dans la recherche.</summary>
    public const string WordsSpelling = "correcteur orthographe fautes souligner dictionnaire anglais français";

    /// <summary>La carte de l'impression.</summary>
    public const string PrintTitle = "Impression";

    /// <summary>Ce qu'elle règle.</summary>
    public const string PrintHelp = "Ce que la fenêtre Imprimer (Ctrl+P) propose d'abord ; on peut toujours changer d'avis dedans.";

    /// <summary>Le recto verso.</summary>
    public const string Duplex = "Recto verso";

    /// <summary>Recto seul.</summary>
    public const string DuplexNone = "Non";

    /// <summary>Bord long.</summary>
    public const string DuplexLong = "Bord long";

    /// <summary>Bord court.</summary>
    public const string DuplexShort = "Bord court";

    /// <summary>Les numéros de page.</summary>
    public const string Numbers = "Numéros de page";

    /// <summary>Où ils s'impriment.</summary>
    public const string NumbersHelp = "« 3 / 7 » en bas de chaque feuille.";

    /// <summary>Les marges.</summary>
    public const string PrintMargins = "Marges";

    /// <summary>Celles de la fiche.</summary>
    public const string PrintMarginsSheet = "Celles de la fiche";

    /// <summary>Étroites.</summary>
    public const string PrintMarginsNarrow = "Étroites (1,27 cm)";

    /// <summary>Normales.</summary>
    public const string PrintMarginsNormal = "Normales (2 cm)";

    /// <summary>Larges.</summary>
    public const string PrintMarginsWide = "Larges (3 cm)";

    /// <summary>Le papier d'une fiche sans fin.</summary>
    public const string EndlessPrint = "Une fiche « Sans fin »";

    /// <summary>Ce qu'il en advient.</summary>
    public const string EndlessPrintHelp = "Elle s'imprime coupée en feuilles.";

    /// <summary>Des mots qui mènent à l'impression dans la recherche.</summary>
    public const string WordsPrint = "imprimer impression recto verso numéros marges papier sans fin";

    /// <summary>Le dossier des sauvegardes.</summary>
    public const string BackupFolder = "Dossier";

    /// <summary>La pastille : le choix est de cet ordinateur.</summary>
    public const string OnThisComputer = "Sur cet ordinateur";

    /// <summary>Changer de dossier.</summary>
    public const string ChangeFolder = "Changer…";

    /// <summary>Le titre du sélecteur.</summary>
    public const string PickBackupFolder = "Choisissez le dossier des sauvegardes de ce coffre";

    /// <summary>Revenir au dossier à côté du coffre.</summary>
    public const string DefaultFolder = "Revenir à « Sauvegardes »";

    /// <summary>Ouvrir le dossier.</summary>
    public const string OpenFolder = "Ouvrir le dossier";

    /// <summary>Un dossier du coffre ne peut pas garder ses sauvegardes.</summary>
    public const string FolderInsideVault = "Ce dossier est dans le coffre : ses sauvegardes s'y sauvegarderaient elles-mêmes. Choisissez-en un hors du coffre.";

    /// <summary>Le dossier a changé : les anciennes sauvegardes restent où elles sont.</summary>
    public static string FolderChanged(string previous) =>
        $"Les prochaines sauvegardes iront dans ce dossier. Celles d'avant restent dans « {previous} » : rien n'a été déplacé.";

    /// <summary>Des mots qui mènent au dossier dans la recherche.</summary>
    public const string WordsBackupFolder = "dossier sauvegardes disque emplacement chemin";

    /// <summary>La durée de garde.</summary>
    public const string Keep = "Garder";

    /// <summary>Des mots qui mènent à la durée de garde dans la recherche.</summary>
    public const string WordsKeep = "rotation durée garde jours semaines mois anciennes";

    /// <summary>Ce que garde la rotation, et ce qu'il y a aujourd'hui.</summary>
    public static string KeepHelp(int count, string size) => string.Create(
        French,
        $"Une par jour, puis une par semaine, puis une par mois. Aujourd'hui : {count} sauvegarde{(count > 1 ? "s" : string.Empty)}, {size}.");

    /// <summary>Ce que fait « raccourcir ».</summary>
    public const string KeepShorter = "Raccourcir la durée ne retire rien tout de suite : la liste de ce qui partira s'affiche, et vous confirmez.";

    /// <summary>Tout garder : la rotation coupée.</summary>
    public const string KeepAll = "Tout garder (aucune sauvegarde n'est retirée)";

    /// <summary>Un nombre de jours.</summary>
    public static string Days(int count) => string.Create(French, $"{count} jours");

    /// <summary>Un nombre de semaines.</summary>
    public static string Weeks(int count) => string.Create(French, $"{count} semaines");

    /// <summary>Un nombre de mois.</summary>
    public static string Months(int count) => string.Create(French, $"{count} mois");

    /// <summary>La durée en jours.</summary>
    public const string KeepDays = "Sauvegardes quotidiennes gardées";

    /// <summary>La durée en semaines.</summary>
    public const string KeepWeeks = "Sauvegardes hebdomadaires gardées";

    /// <summary>La durée en mois.</summary>
    public const string KeepMonths = "Sauvegardes mensuelles gardées";

    /// <summary>La question avant de raccourcir.</summary>
    public const string ShortenTitle = "Raccourcir la durée de garde ?";

    /// <summary>Ce qui partira.</summary>
    public static string ShortenMessage(int count) => count == 1
        ? "Avec cette durée, une sauvegarde sera retirée de ce dossier :"
        : string.Create(French, $"Avec cette durée, {count} sauvegardes seront retirées de ce dossier :");

    /// <summary>Le bouton qui retire.</summary>
    public const string ShortenConfirm = "Raccourcir et retirer";

    /// <summary>Ce qui a été retiré.</summary>
    public static string Shortened(int count) => count == 0
        ? "Durée de garde enregistrée."
        : count == 1 ? "Durée de garde enregistrée ; une sauvegarde a été retirée." : string.Create(French, $"Durée de garde enregistrée ; {count} sauvegardes ont été retirées.");

    /// <summary>La carte des réglages de l'ordinateur, dans À propos.</summary>
    public const string MachineTitle = "Réglages de cet ordinateur";

    /// <summary>Ce qu'elle contient.</summary>
    public const string MachineHelp = "Thème, raccourcis, menu, mise en page, papier, voix : dans un fichier .json, à reprendre sur un autre poste. Rien du coffre n'y est.";

    /// <summary>Exporter.</summary>
    public const string Export = "Exporter…";

    /// <summary>Importer.</summary>
    public const string Import = "Importer…";

    /// <summary>Ce que fait l'import.</summary>
    public const string ImportHelp = "Importer remplace les réglages de ce poste ; un bandeau propose « Annuler » juste après, comme « Rétablir ».";

    /// <summary>Le titre du sélecteur d'export.</summary>
    public const string ExportPick = "Exporter les réglages de cet ordinateur";

    /// <summary>Le titre du sélecteur d'import.</summary>
    public const string ImportPick = "Importer des réglages";

    /// <summary>Le filtre des fichiers.</summary>
    public const string JsonFilter = "Réglages de kyfRev (*.json)|*.json";

    /// <summary>Le nom proposé.</summary>
    public const string ExportName = "reglages-kyfrev.json";

    /// <summary>L'export est fait.</summary>
    public static string Exported(string path) => $"Réglages exportés dans « {path} ».";

    /// <summary>L'export a échoué.</summary>
    public const string ExportFailed = "Les réglages n'ont pas pu être écrits dans ce fichier.";

    /// <summary>L'import est fait.</summary>
    public const string Imported = "Réglages de cet ordinateur remplacés par ceux du fichier.";

    /// <summary>L'import a échoué.</summary>
    public const string ImportFailed = "Ce fichier ne contient pas de réglages de kyfRev : rien n'a changé.";

    /// <summary>Annuler l'import.</summary>
    public const string Undo = "Annuler";

    /// <summary>Des mots qui mènent à l'export dans la recherche.</summary>
    public const string WordsMachine = "exporter importer réglages ordinateur poste json transférer nouveau";

    /// <summary>La pastille : la mise en page de toutes les fiches est rangée dans le coffre.</summary>
    public const string InThisVault = "Dans ce coffre";

    /// <summary>Ce que dit la carte de la mise en page de toutes les fiches.</summary>
    public const string LayoutInVault = "La feuille des fiches qui n'ont pas la leur. Rangée dans le coffre : vos autres postes la suivent. Le papier derrière le texte et le zoom restent propres à cet ordinateur.";

    /// <summary>L'avis de la première fois, sur chaque poste : {0} fiches.</summary>
    public static string LayoutsMoved(int sheets, bool common) => (sheets, common) switch
    {
        (0, _) => "Mise en page : celle de toutes les fiches, réglée sur ce poste, est maintenant rangée dans le coffre. Elle suit sur vos autres postes.",
        (1, true) => "Mise en page : celle d'une fiche, réglée sur ce poste, est maintenant écrite dans la fiche, et celle de toutes les fiches dans le coffre. Elles suivent sur vos autres postes.",
        (1, false) => "Mise en page : celle d'une fiche, réglée sur ce poste, est maintenant écrite dans la fiche. Elle suit sur vos autres postes.",
        (_, true) => string.Create(French, $"Mise en page : celles de {sheets} fiches, réglées sur ce poste, sont maintenant écrites dans les fiches, et celle de toutes les fiches dans le coffre. Elles suivent sur vos autres postes."),
        _ => string.Create(French, $"Mise en page : celles de {sheets} fiches, réglées sur ce poste, sont maintenant écrites dans les fiches. Elles suivent sur vos autres postes."),
    };
}
