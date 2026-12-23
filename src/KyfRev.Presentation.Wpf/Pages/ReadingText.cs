using System.Globalization;

using KyfRev.Rendering;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Les libellés de la lecture d'une fiche.</summary>
public static class ReadingText
{
    /// <summary>Nom du texte de la fiche, pour le lecteur d'écran.</summary>
    public const string Document = "Texte de la fiche";

    /// <summary>La case d'une tâche faite, pour le lecteur d'écran.</summary>
    public const string TaskDone = "Tâche faite";

    /// <summary>La case d'une tâche à faire, pour le lecteur d'écran.</summary>
    public const string TaskOpen = "Tâche à faire";

    /// <summary>Réviser une fiche.</summary>
    public const string Revise = "Réviser";

    /// <summary>Tout afficher, dans le texte à trous.</summary>
    public const string RevealAllHoles = "Tout afficher";

    /// <summary>Tout masquer de nouveau, dans le texte à trous.</summary>
    public const string HideAllHoles = "Remasquer";

    /// <summary>Un passage encore masqué, dans le volet.</summary>
    public const string PassageToFind = "Passage à retrouver";

    /// <summary>Un terme encore masqué, dans le volet.</summary>
    public const string TermToFind = "Terme à retrouver";

    /// <summary>Le plan de la fiche.</summary>
    public const string Outline = "Plan";

    /// <summary>Ce que fait le bouton du plan ; « {0} » : sa touche en vigueur.</summary>
    public const string OutlineTip = "Ouvrir ou fermer le plan de la fiche ({0})";

    /// <summary>Le bouton du mode concentration.</summary>
    public const string FocusToggleName = "Mode concentration";

    /// <summary>Ce qu'il fait ; « {0} » : sa touche en vigueur.</summary>
    public const string FocusToggle = "Mode concentration : menu masqué, texte à la largeur de lecture ({0})";

    /// <summary>Le menu « ⋯ » de l'en-tête étroit : le plan, les passages et les rétroliens.</summary>
    public const string PanelsMenu = "Volets";

    /// <summary>Le nom du menu « ⋯ » de l'en-tête étroit, d'après ce qu'il cache : « Volets : Plan, Passages · 2 ».</summary>
    public static string PanelsMenuOf(IEnumerable<string> panels) => string.Join(", ", panels) is { Length: > 0 } hidden ? $"{PanelsMenu} : {hidden}" : PanelsMenu;

    /// <summary>Les passages et définitions de la fiche.</summary>
    public const string Passages = "Passages";

    /// <summary>Les fiches qui mènent à celle-ci, sur leur bouton.</summary>
    public const string Backlinks = "Rétroliens";

    /// <summary>Le titre du panneau des rétroliens, comme dans la 0.x.</summary>
    public const string BacklinksTitle = "Fiches qui mènent ici";

    /// <summary>« Rétroliens · 2 ».</summary>
    public static string BacklinksOf(int count) => string.Create(CultureInfo.InvariantCulture, $"{Backlinks} · {count}");

    /// <summary>« Fiches qui mènent ici · 2 ».</summary>
    public static string BacklinksTitleOf(int count) => string.Create(CultureInfo.InvariantCulture, $"{BacklinksTitle} · {count}");

    /// <summary>Une fiche archivée, dans un rétrolien ou un aperçu.</summary>
    public const string Archived = "archivée";

    /// <summary>« 2 liens ».</summary>
    public static string LinksOf(int count) => string.Create(CultureInfo.InvariantCulture, $"{count} liens");

    /// <summary>« Histoire › XVIIIe », pour le dossier « Histoire/XVIIIe ».</summary>
    public static string FolderPath(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        return folder.Replace("/", " › ", StringComparison.Ordinal);
    }

    /// <summary>L'aperçu d'une fiche sans texte.</summary>
    public const string PreviewEmpty = "Fiche vide pour l'instant.";

    /// <summary>« J7 · prévue ven. 9 oct. ».</summary>
    public static string PreviewDue(string step, string day) => $"{step} · prévue {day}";

    /// <summary>Le nom du bouton d'un aperçu, pour un lecteur d'écran.</summary>
    public static string PreviewOpen(string title) => $"Ouvrir la fiche « {title} »";

    /// <summary>Un passage dont le texte a disparu de la fiche.</summary>
    public const string LostPassage = "Son texte n'est plus dans la fiche.";

    /// <summary>Un passage dont la position n'est qu'approchée.</summary>
    public const string CandidatePassage = "Position à vérifier : son texte a changé.";

    /// <summary>« Fiche » : le sous-menu de la fiche entière, sous ce qu'on vise.</summary>
    public const string SheetSubmenu = "Fiche";

    /// <summary>« Copier le tableau » : son texte, une ligne par rangée, les cases séparées par des tabulations.</summary>
    public const string CopyTable = "Copier le tableau";

    /// <summary>« Copier l'image » : un schéma, un diagramme ou un graphique, tel qu'il s'affiche.</summary>
    public const string CopyDrawing = "Copier l'image";

    /// <summary>« Modifier » : un schéma, en écriture.</summary>
    public const string EditDrawing = "Modifier";

    /// <summary>Copier la sélection.</summary>
    public const string Copy = "Copier";

    /// <summary>Surligner la sélection.</summary>
    public const string Highlight = "Surligner";

    /// <summary>Le raccourci de « Surligner ».</summary>
    public const string HighlightKey = "H";

    /// <summary>Surligner la sélection avec un commentaire.</summary>
    public const string Annotate = "Annoter…";

    /// <summary>Faire de la sélection une définition.</summary>
    public const string Define = "Définir…";

    /// <summary>Amener un passage à l'écran.</summary>
    public const string ShowPassage = "Afficher le passage";

    /// <summary>Amener une définition à l'écran.</summary>
    public const string ShowDefinition = "Afficher la définition";

    /// <summary>Changer le commentaire d'un passage.</summary>
    public const string EditComment = "Modifier le commentaire…";

    /// <summary>Changer une définition.</summary>
    public const string EditDefinition = "Modifier la définition…";

    /// <summary>Accepter la position proposée.</summary>
    public const string ConfirmPosition = "Confirmer la position";

    /// <summary>Refuser la position proposée.</summary>
    public const string KeepWithoutPosition = "Garder sans position";

    /// <summary>Mettre un passage à la corbeille.</summary>
    public const string DeletePassage = "Supprimer le passage…";

    /// <summary>« Écouter d'ici ».</summary>
    public const string ListenFromHere = "Écouter d'ici";

    /// <summary>Mettre une définition à la corbeille.</summary>
    public const string DeleteDefinition = "Supprimer la définition…";

    /// <summary>Le titre de la saisie d'un commentaire.</summary>
    public const string CommentTitle = "Commentaire du passage";

    /// <summary>Le titre de la saisie d'une définition.</summary>
    public const string DefinitionTitle = "Définition";

    /// <summary>Le champ du terme.</summary>
    public const string TermLabel = "Terme";

    /// <summary>Le champ de l'explication.</summary>
    public const string ExplanationLabel = "Ce que signifie ce terme";

    /// <summary>Enregistrer une saisie.</summary>
    public const string Save = "Enregistrer";

    /// <summary>Une définition incomplète.</summary>
    public const string DefinitionIncomplete = "Écrivez le terme et son explication.";

    /// <summary>Le titre de la suppression d'un passage.</summary>
    public const string DeletePassageTitle = "Supprimer ce passage ?";

    /// <summary>Le titre de la suppression d'une définition.</summary>
    public const string DeleteDefinitionTitle = "Supprimer cette définition ?";

    /// <summary>Ce que devient ce qu'on supprime.</summary>
    public const string DeleteMessage = "Il va à la corbeille et ne sera plus révisé.";

    /// <summary>Confirmer une suppression.</summary>
    public const string DeleteLabel = "Supprimer";

    /// <summary>Un passage vient d'être surligné.</summary>
    public const string PassageCreated = "Passage surligné : à réviser demain (J1).";

    /// <summary>Une définition vient d'être écrite.</summary>
    public const string DefinitionCreated = "Définition enregistrée : à réviser demain (J1).";

    /// <summary>Une annotation vient de changer.</summary>
    public const string Saved = "Modification enregistrée.";

    /// <summary>Une annotation vient de partir à la corbeille.</summary>
    public const string Deleted = "Mis à la corbeille.";

    /// <summary>Une position vient d'être confirmée.</summary>
    public const string PositionConfirmed = "Position confirmée.";

    /// <summary>Un lien qui ne mène nulle part.</summary>
    public const string BrokenLink = "Ce lien ne mène à rien.";

    /// <summary>Une fiche liée qui n'existe pas.</summary>
    public const string MissingLinkedSheet = "Cette fiche n'est pas dans le coffre.";

    /// <summary>Un navigateur qui ne s'ouvre pas.</summary>
    public const string CannotOpenAddress = "Cette adresse n'a pas pu être ouverte.";

    /// <summary>Un fichier qui n'est pas une image lisible.</summary>
    public const string UnreadableImage = "Image illisible";

    /// <summary>Une image SVG, qui viendra avec le dessin des diagrammes.</summary>
    public const string SvgLater = "Image SVG, que ce poste ne peut pas afficher sans le moteur WebView2";

    /// <summary>Un diagramme, montré sous sa forme de texte.</summary>
    public const string DiagramAsText = "Diagramme, montré ici sous sa forme de texte";

    /// <summary>Le nom d'un bloc dessiné par une extension, pour le lecteur d'écran.</summary>
    public static string ExtensionBlockOf(string language) => $"Bloc « {language} »";

    /// <summary>Un bloc d'extension qui ne s'est pas dessiné : son texte reste, avec la raison.</summary>
    public static string ExtensionBlockFailedOf(string language, string reason) => $"Le bloc « {language} » ne s'affiche pas ({reason}) : le voici sous sa forme de texte.";

    /// <summary>La consigne d'une sélection guidée, avec le nom de l'extension qui la demande.</summary>
    public static string GuidedPromptOf(string extension, string prompt) => $"{extension} : {prompt}";

    /// <summary>« Prendre la sélection » sans rien de sélectionné.</summary>
    public const string GuidedNeedsSelection = "Sélectionnez d'abord un texte dans la fiche, ou écrivez-le ci-dessous.";

    /// <summary>Une sélection guidée sans fiche ouverte.</summary>
    public const string GuidedNoSheet = "aucune fiche ouverte : ouvrez-en une, ou donnez-la avec { fiche }";

    /// <summary>
    /// Une fiche qu'une extension demande d'ouvrir ne s'est pas ouverte : le texte de la page affichée n'a pas pu être enregistré,
    /// et l'on y est resté. Rendu à l'extension, comme ses autres refus.
    /// </summary>
    public const string GuidedNotOpened = "la fiche ne s'est pas ouverte : la page affichée n'a pas pu être quittée";

    /// <summary>Le bouton qui prend la sélection.</summary>
    public const string GuidedTake = "Prendre la sélection";

    /// <summary>Le clic droit sur un texte, pendant une sélection guidée.</summary>
    public static string GuidedTakeFor(string extension) => $"Prendre pour « {extension} »";

    /// <summary>Le champ pour écrire ce qui manque.</summary>
    public const string GuidedTypePlaceholder = "Ou écrivez-le ici, s'il n'est pas dans la fiche";

    /// <summary>Le bouton qui valide le texte écrit.</summary>
    public const string GuidedTypeConfirm = "Valider le texte";

    /// <summary>Le bouton qui passe.</summary>
    public const string GuidedSkip = "Passer";

    /// <summary>Le bouton qui termine la série.</summary>
    public const string GuidedStop = "Terminer";

    /// <summary>Plus aucune extension active ne dessine ce langage.</summary>
    public static string NoExtensionBlockOf(string language) => $"aucune extension active ne dessine les blocs « {language} »";

    /// <summary>Une formule que le moteur natif ne sait pas dessiner.</summary>
    public const string FormulaAsText = "Cette formule est montrée sous sa forme de texte.";

    /// <summary>« Passages · 3 ».</summary>
    public static string PassagesOf(int count) => $"{Passages} · {count}";

    /// <summary>Ce qui remplace une image qui n'est pas chargée.</summary>
    public static string Blocked(BlockedImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        var reason = image.Reason switch
        {
            ImageBlock.Remote => "Image distante bloquée",
            ImageBlock.OutsideVault => "Image hors du coffre",
            _ => "Image hors du coffre (copiez-la dans la fiche)",
        };
        return $"{reason} : {image.Detail}";
    }

    /// <summary>Où l'on en est dans le texte à trous.</summary>
    public static string HolesSummary(int revealed, int total) => Whole(HolesSummaryAround(total), revealed);

    /// <summary>
    /// Ce qui entoure le compte des trous affichés dans <see cref="HolesSummary"/> : seul ce compte change quand on en
    /// affiche un, et lui seul s'anime.
    /// </summary>
    public static (string Before, string After) HolesSummaryAround(int total) => HolesSummaryAround(total.ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>Comme <see cref="HolesSummaryAround(int)"/>, avec le total tel qu'il s'écrit : « … » tant qu'il change encore.</summary>
    public static (string Before, string After) HolesSummaryAround(string total) => ("Texte à trous : ", $" sur {total} affichés.");

    /// <summary>Où l'on en est dans le rappel des parties d'une fiche.</summary>
    public static string SectionsSummary(int revealed, int total) => Whole(SectionsSummaryAround(total), revealed);

    /// <summary>Ce qui entoure le compte des parties affichées dans <see cref="SectionsSummary"/>.</summary>
    public static (string Before, string After) SectionsSummaryAround(int total) => SectionsSummaryAround(total.ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>Comme <see cref="SectionsSummaryAround(int)"/>, avec le total tel qu'il s'écrit.</summary>
    public static (string Before, string After) SectionsSummaryAround(string total) => ("Rappelez-vous chaque partie avant de l'afficher (Entrée) : ", $" sur {total} affichées.");

    private static string Whole((string Before, string After) around, int count) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{around.Before}{count}{around.After}");

    /// <summary>La date de création, dans la ligne sous le titre.</summary>
    public static string CreatedOn(string day) => $"créée le {day}";

    /// <summary>Le numéro du cycle, dans la ligne sous le titre.</summary>
    public static string Cycle(int number) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"cycle {number}");

    /// <summary>Le temps de lecture, dans la ligne sous le titre.</summary>
    public static string ReadingTime(int minutes) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{minutes} min de lecture");

    /// <summary>Le nom du cache d'une image, pour le lecteur d'écran.</summary>
    public static string MaskedZones(int count) => count > 1
        ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{count} zones masquées sur cette image, en révision")
        : "1 zone masquée sur cette image, en révision";

    private const int ShortLength = 60;

    /// <summary>Écouter la fiche.</summary>
    public const string Listen = "Écouter";

    /// <summary>La région du lecteur.</summary>
    public const string ListenRegion = "Écouter la fiche";

    /// <summary>Lancer la lecture.</summary>
    public const string ListenPlay = "Lire";

    /// <summary>Mettre en pause.</summary>
    public const string ListenPause = "Pause";

    /// <summary>Reprendre.</summary>
    public const string ListenResume = "Reprendre";

    /// <summary>Arrêter.</summary>
    public const string ListenStop = "Arrêter";

    /// <summary>Le bloc précédent.</summary>
    public const string ListenPrevious = "Bloc précédent";

    /// <summary>Le bloc suivant.</summary>
    public const string ListenNext = "Bloc suivant";

    /// <summary>Fermer le lecteur.</summary>
    public const string ListenClose = "Fermer le lecteur";

    /// <summary>Lentement.</summary>
    public const string RateSlow = "Lente";

    /// <summary>À vitesse normale.</summary>
    public const string RateNormal = "Normale";

    /// <summary>Un peu plus vite.</summary>
    public const string RateFaster = "Un peu plus vite";

    /// <summary>Vite.</summary>
    public const string RateFast = "Rapide";

    /// <summary>Sans voix.</summary>
    public const string NoVoice = "aucune";

    /// <summary>Rien à lire.</summary>
    public const string NothingToListen = "Rien à lire dans cette fiche.";

    /// <summary>Pas de voix française.</summary>
    public const string NoFrenchVoice = "Aucune voix française n'est installée dans Windows (Paramètres › Heure et langue › Voix).";

    /// <summary>Une formule, telle qu'elle se dit.</summary>
    public const string SpokenFormula = "formule";

    /// <summary>Une image, telle qu'elle se dit.</summary>
    public const string SpokenImage = "image";

    /// <summary>« Vitesse : Normale ».</summary>
    public static string RateOf(string rate) => $"Vitesse : {rate}";

    /// <summary>« Voix : Hortense ».</summary>
    public static string VoiceOf(string voice) => $"Voix : {voice}";

    /// <summary>Le nom d'une voix sans ce qui le rallonge : « Microsoft Hortense Desktop » se dit « Hortense ».</summary>
    public static string ShortVoice(string voice)
    {
        ArgumentNullException.ThrowIfNull(voice);
        return voice.Replace("Microsoft ", string.Empty, StringComparison.Ordinal).Replace(" Desktop", string.Empty, StringComparison.Ordinal);
    }

    /// <summary>La voix n'a pas pu lire.</summary>
    public static string VoiceFailed(string? reason) => $"La voix de Windows n'a pas pu lire la fiche ({reason}). Réessayez, ou choisissez une autre voix.";

    /// <summary>Choisir une autre place pour un passage perdu ou incertain.</summary>
    public const string RebindLost = "Choisir un autre passage…";

    /// <summary>Changer la place d'un passage.</summary>
    public const string RebindOther = "Modifier le passage…";

    /// <summary>Le rattacher à la sélection.</summary>
    public const string RebindHere = "Rattacher à la sélection";

    /// <summary>Le titre de la confirmation.</summary>
    public const string RebindTitle = "Changer le passage ?";

    /// <summary>Garder sa progression.</summary>
    public const string RebindKeep = "Conserver la progression";

    /// <summary>Repartir de J0.</summary>
    public const string RebindRestart = "Recommencer à J0";

    /// <summary>Renoncer.</summary>
    public const string RebindCancel = "Annuler";

    /// <summary>Le passage est changé, sa progression reste.</summary>
    public const string RebindKept = "Passage modifié, progression conservée.";

    /// <summary>Le passage est changé, il repart de J0.</summary>
    public const string RebindRestarted = "Passage modifié : retour à J0.";

    /// <summary>Rien n'est sélectionné.</summary>
    public const string RebindNoSelection = "Sélectionnez d'abord le nouveau passage dans la fiche.";

    /// <summary>Remettre un passage de la corbeille.</summary>
    public const string Restore = "Restaurer";

    /// <summary>Le nom du bouton, pour un lecteur d'écran.</summary>
    public const string RestoreNamed = "Restaurer {0}";

    /// <summary>Le passage est de retour.</summary>
    public const string Restored = "Passage restauré.";

    /// <summary>« Corbeille · 2 ».</summary>
    public static string TrashOf(int count) => string.Create(CultureInfo.InvariantCulture, $"Corbeille · {count}");

    /// <summary>Une définition à la corbeille.</summary>
    public static string TrashedDefinition(string term) => $"Définition : {term}";

    /// <summary>D'où vient la définition d'un mot marqué.</summary>
    public static string DefinedIn(string sheetTitle) => sheetTitle.Length == 0 ? "Défini dans une fiche" : $"Défini dans « {sheetTitle} »";

    /// <summary>Un mot ne se marque plus que là où il est défini.</summary>
    public static string WordNoLongerMarked(string term) => $"« {term} » n'est plus marqué dans les fiches ; l'onglet Définitions le remet.";

    /// <summary>« Voir où « terme » est défini ».</summary>
    public static string SeeWordDefinition(string term) => $"Voir où « {term} » est défini";

    /// <summary>« Ne plus marquer « terme » dans les fiches ».</summary>
    public static string StopMarkingWord(string term) => $"Ne plus marquer « {term} » dans les fiches";

    /// <summary>Un passage à la corbeille.</summary>
    public static string TrashedPassage(string exact) => $"« {Short(exact)} »";

    /// <summary>Ce qu'il faut faire pour rattacher un passage.</summary>
    public static string RebindPrompt(string title) => $"Sélectionnez dans la fiche le nouveau passage pour « {Short(title)} ».";

    /// <summary>La question posée pour confirmer une nouvelle place.</summary>
    public static string RebindMessage(string exact) => $"Nouveau passage : « {Short(exact)} ». Sa progression dans le calendrier peut être conservée, ou repartir de J0.";

    private static string Short(string text) => text.Length <= ShortLength ? text : string.Concat(text.AsSpan(0, ShortLength), "…");
}
