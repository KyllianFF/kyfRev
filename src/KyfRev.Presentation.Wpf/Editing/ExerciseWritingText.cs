namespace KyfRev.Presentation.Wpf.Editing;

/// <summary>Les libellés d'un exercice dans Écrire (rangée 38A) : l'insérer, le régler, le retirer.</summary>
public static class ExerciseWritingText
{
    /// <summary>Le bouton de l'onglet Insertion, et l'onglet contextuel.</summary>
    public const string Exercise = "Exercice";

    /// <summary>Le groupe de l'onglet Insertion où il se trouve.</summary>
    public const string ReviewGroup = "Révision";

    /// <summary>Ce que dit le bouton, au survol.</summary>
    public const string InsertHelp = "Insérer un exercice : un énoncé neuf à chaque révision";

    /// <summary>La tête de la liste des types.</summary>
    public const string MenuTitle = "Insérer un exercice : un énoncé neuf à chaque révision";

    /// <summary>Le pied de la liste des types.</summary>
    public const string MenuNote = "Inséré au curseur, réglages conseillés ; ils se changent dans l'onglet « Exercice ».";

    /// <summary>« Nouveau », pour le lecteur d'écran.</summary>
    public const string NewSpoken = "Nouveau";

    /// <summary>Le groupe du type, dans l'onglet Exercice.</summary>
    public const string TypeGroup = "Type";

    /// <summary>Ce que fait le changement de type.</summary>
    public const string TypeHelp = "Changer de type garde ce qui sert encore.";

    /// <summary>Le groupe des réglages du type.</summary>
    public const string SettingsGroup = "Réglages";

    /// <summary>Le groupe de l'exemple.</summary>
    public const string ExampleGroup = "Exemple";

    /// <summary>« Un autre exemple » : la carte tire un autre énoncé.</summary>
    public const string AnotherExample = "Un autre exemple";

    /// <summary>La même chose, à l'étroit.</summary>
    public const string AnotherExampleShort = "Autre exemple";

    /// <summary>Ce que fait « Un autre exemple ».</summary>
    public const string AnotherExampleHelp = "Voir un autre énoncé dans la carte ; rien ne s'écrit dans la fiche.";

    /// <summary>Retirer l'exercice de la fiche.</summary>
    public const string Delete = "Supprimer";

    /// <summary>La même chose, dans un menu.</summary>
    public const string DeleteExercise = "Supprimer l'exercice";

    /// <summary>Ce que fait « Supprimer ».</summary>
    public const string DeleteHelp = "Retirer l'exercice de la fiche (Suppr) ; Ctrl+Z le rend.";

    /// <summary>Le clic droit : ouvrir les réglages.</summary>
    public const string Settle = "Régler l'exercice…";

    /// <summary>Le bouton de la barre courte qui ouvre le tiroir.</summary>
    public const string SettleShort = "Régler";

    /// <summary>Le titre du tiroir des réglages, à l'étroit.</summary>
    public const string DrawerTitle = "Régler l'exercice";

    /// <summary>Le bouton qui referme le tiroir.</summary>
    public const string Done = "Fait";

    /// <summary>« Masques de » … « à » ….</summary>
    public const string MasksFrom = "Masques de";

    /// <summary>« Masques », dans le tiroir.</summary>
    public const string Masks = "Masques";

    /// <summary>Avant le plus petit masque, dans le tiroir.</summary>
    public const string From = "de";

    /// <summary>Entre les deux masques.</summary>
    public const string To = "à";

    /// <summary>Le plus petit masque, pour le lecteur d'écran.</summary>
    public const string MaskLow = "Plus petit masque";

    /// <summary>Le plus grand masque, pour le lecteur d'écran.</summary>
    public const string MaskHigh = "Plus grand masque";

    /// <summary>« Adresses » : privées ou toutes.</summary>
    public const string Addresses = "Adresses";

    /// <summary>Les seules plages privées.</summary>
    public const string Private = "privées";

    /// <summary>Toutes les adresses.</summary>
    public const string All = "toutes";

    /// <summary>Le réseau à découper (VLSM).</summary>
    public const string Network = "Réseau";

    /// <summary>Le nombre de besoins d'hôtes (VLSM).</summary>
    public const string Needs = "Besoins";

    /// <summary>Les bits d'un nombre binaire.</summary>
    public const string Bits = "Bits";

    /// <summary>Les chiffres d'un nombre hexadécimal.</summary>
    public const string Digits = "Chiffres";

    /// <summary>Le nombre de conversions.</summary>
    public const string Questions = "Questions";

    /// <summary>Un type que kyfRev ne connaît pas : on en choisit un.</summary>
    public const string Unknown = "Type inconnu : choisissez-en un.";

    /// <summary>La barre d'état, l'exercice choisi.</summary>
    public const string StatusTitle = "Exercice choisi";

    /// <summary>Ce que fait Suppr, dans la barre d'état.</summary>
    public const string StatusDelete = "le retire";

    /// <summary>Ce que fait Échap, dans la barre d'état.</summary>
    public const string StatusBack = "revient au texte";

    /// <summary>La touche Suppr.</summary>
    public const string DeleteKey = "Suppr";

    /// <summary>La touche Échap.</summary>
    public const string BackKey = "Échap";

    /// <summary>Les types, dans l'ordre du menu : leur nom écrit, leur repère, leur titre, ce qu'ils demandent, et leur nom court.</summary>
    public static IReadOnlyList<ExerciseType> Types { get; } =
    [
        new("sous-reseau", "IP", "Sous-réseaux IPv4", "Une adresse et un masque : réseau, diffusion, première adresse, hôtes.", "Sous-réseaux"),
        new("vlsm", "/x", "VLSM", "Découper un réseau pour plusieurs besoins d'hôtes, du plus grand au plus petit.", "VLSM"),
        new("binaire", "01", "Binaire", "Du décimal au binaire, et dans l'autre sens.", "Binaire"),
        new("hexadecimal", "0x", "Hexadécimal", "Du décimal à l'hexadécimal, et dans l'autre sens.", "Hexa"),
    ];
}

/// <summary>Un type d'exercice, tel que le menu « Exercice » et l'onglet le montrent.</summary>
/// <param name="Name">Son nom, tel qu'il s'écrit après <c>type=</c>.</param>
/// <param name="Mark">Son repère, en police de code : « IP », « /x », « 01 », « 0x ».</param>
/// <param name="Title">Son titre.</param>
/// <param name="Help">Ce qu'il demande.</param>
/// <param name="Label">Son nom court, dans l'onglet.</param>
public sealed record ExerciseType(string Name, string Mark, string Title, string Help, string Label);
