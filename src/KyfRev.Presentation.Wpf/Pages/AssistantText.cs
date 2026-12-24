using System.Globalization;
using KyfRev.Application.Model;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Les libellés de l'assistant.</summary>
public static class AssistantText
{
    /// <summary>L'onglet des Paramètres.</summary>
    public const string Tab = "Assistant";

    /// <summary>Ce que règle l'onglet.</summary>
    public const string About = "Des propositions pour vos fiches et vos schémas : qui répond, dans quel coffre, avec quelles consignes.";

    /// <summary>Les mots qui mènent à l'onglet par la recherche.</summary>
    public const string Words = "ia intelligence artificielle claude suggestion reformuler proposition";

    /// <summary>L'interrupteur général.</summary>
    public const string Enable = "Activer l'assistant";

    /// <summary>Ce que veut dire l'interrupteur éteint.</summary>
    public const string EnableHelp = "Éteint, kyfRev n'envoie jamais rien et aucun bouton « Assistant » ne paraît.";

    /// <summary>Le titre de ce qui répond.</summary>
    public const string EngineTitle = "Qui répond";

    /// <summary>Le seul moteur de ce lot.</summary>
    public const string ClaudeCode = "Claude Code de ce poste";

    /// <summary>Ce qu'est ce moteur.</summary>
    public const string ClaudeCodeHelp = "Utilise votre abonnement Claude, par le programme Claude Code installé sur ce poste. kyfRev ne voit ni votre compte ni votre mot de passe.";

    /// <summary>Le programme est là.</summary>
    public const string Found = "Trouvé";

    /// <summary>Le programme manque.</summary>
    public const string Missing = "Introuvable";

    /// <summary>Que faire quand il manque.</summary>
    public const string MissingHelp = "Installez Claude Code en ligne de commande et connectez-vous-y une fois, puis revenez ici. L'application de bureau Claude ne suffit pas.";

    /// <summary>L'essai.</summary>
    public const string Try = "Essayer";

    /// <summary>L'essai en cours.</summary>
    public const string Trying = "Essai en cours…";

    /// <summary>Arrête l'essai.</summary>
    public const string Stop = "Arrêter";

    /// <summary>Ce que l'essai envoie.</summary>
    public const string TryHelp = "« Essayer » envoie une phrase d'essai, rien de votre coffre.";

    /// <summary>L'essai a réussi.</summary>
    public const string TryWorked = "Claude Code répond avec votre compte.";

    /// <summary>La demande de l'essai.</summary>
    public const string TryInstructions = "Réponds par le seul mot : prêt";

    /// <summary>Ce que l'essai confie : rien du coffre.</summary>
    public const string TryContent = "Essai de kyfRev.";

    /// <summary>Le titre du coffre.</summary>
    public const string VaultTitle = "Ce coffre";

    /// <summary>Un coffre en clair.</summary>
    public const string VaultHelp = "Autorisé, le texte que vous confiez à l'assistant quitte ce poste le temps de la demande. Cet accord reste sur ce poste.";

    /// <summary>Un coffre chiffré.</summary>
    public const string EncryptedVaultHelp = "Coffre chiffré : le texte que vous confiez à l'assistant sort du coffre le temps de la demande. Cet accord reste sur ce poste.";

    /// <summary>Le titre des textes.</summary>
    public const string ContextsTitle = "Ce qu'on lui dit";

    /// <summary>Ouvre un texte.</summary>
    public const string Edit = "Modifier";

    /// <summary>Rend le texte d'origine, depuis la liste.</summary>
    public const string Restore = "Rétablir";

    /// <summary>Rend le texte d'origine, depuis la fenêtre.</summary>
    public const string RestoreOriginal = "Rétablir le texte d'origine";

    /// <summary>Un texte récrit.</summary>
    public const string Modified = "Modifié";

    /// <summary>Enregistre un texte.</summary>
    public const string Save = "Enregistrer";

    /// <summary>Sous le champ d'un texte récrit.</summary>
    public const string EditedNote = "Modifié par vous. Le texte d'origine reste disponible.";

    /// <summary>Sous le champ d'un texte d'origine.</summary>
    public const string OriginalNote = "C'est le texte d'origine.";

    /// <summary>Le champ du texte.</summary>
    public const string EditBox = "Le texte donné à l'assistant";

    /// <summary>« Autoriser l'assistant dans « Cours » ».</summary>
    public static string AllowIn(string vault) => string.Create(CultureInfo.CurrentCulture, $"Autoriser l'assistant dans « {vault} »");

    /// <summary>Le nom d'un texte.</summary>
    public static string TitleOf(AssistantContextKind kind) => kind switch
    {
        AssistantContextKind.Common => "Consignes communes",
        AssistantContextKind.Sheet => "Toute la fiche",
        AssistantContextKind.Rewrite => "Réécrire la fiche",
        AssistantContextKind.Split => "Découper et ranger",
        AssistantContextKind.Selection => "Un passage choisi",
        AssistantContextKind.Schema => "Schéma réseau",
        _ => "À propos de moi",
    };

    /// <summary>Ce que dit un texte.</summary>
    public static string HelpOf(AssistantContextKind kind) => kind switch
    {
        AssistantContextKind.Common => "Rôle, langue, syntaxe des fiches, ne rien inventer.",
        AssistantContextKind.Sheet => "Quelles propositions faire, combien, sous quelle forme.",
        AssistantContextKind.Rewrite => "Comment récrire une fiche entière, et ce qu'il faut laisser.",
        AssistantContextKind.Split => "Quand découper une fiche, et comment nommer ses parts.",
        AssistantContextKind.Selection => "Ne toucher qu'à ce qui est demandé.",
        AssistantContextKind.Schema => "Sécurité et lisibilité.",
        _ => "Votre formation et votre niveau, si vous voulez. Vide au départ.",
    };

    /// <summary>Sous le titre de la fenêtre d'un texte.</summary>
    public static string EditHelpOf(AssistantContextKind kind) => kind switch
    {
        AssistantContextKind.Common => "Ces consignes ouvrent chaque demande.",
        AssistantContextKind.AboutMe => "Ajouté à chaque demande, pour que les réponses soient à votre niveau.",
        _ => "Ces consignes s'ajoutent aux consignes communes pour cet usage.",
    };

    /// <summary>Une panne, dite sans jargon : son titre.</summary>
    public static string FailureTitle(AssistantFailure failure) => failure switch
    {
        AssistantFailure.NotFound or AssistantFailure.NotSignedIn => "Claude Code ne répond pas sur ce poste",
        AssistantFailure.LimitReached => "Votre abonnement a atteint sa limite",
        AssistantFailure.Offline => "Pas de connexion",
        AssistantFailure.Stopped => "Demande arrêtée",
        AssistantFailure.Unreadable => "La réponse n'a pas pu être lue",
        AssistantFailure.Outdated => "Claude Code est à mettre à jour",
        _ => "L'assistant n'a pas répondu",
    };

    /// <summary>Une panne : quoi faire.</summary>
    public static string FailureHelp(AssistantFailure failure) => failure switch
    {
        AssistantFailure.NotFound => "Il n'est pas installé.",
        AssistantFailure.NotSignedIn => "Vous n'y êtes pas connecté : lancez Claude Code une fois et connectez-vous.",
        AssistantFailure.LimitReached => "Réessayez quand elle se sera rechargée.",
        AssistantFailure.Offline => "L'assistant a besoin d'Internet avec Claude Code.",
        AssistantFailure.Stopped => "Rien n'a été modifié.",
        AssistantFailure.Unreadable => "Réessayez ; si cela dure, Claude Code est peut-être à mettre à jour.",
        AssistantFailure.Outdated => "Rien n'est parti : cette version ne sait pas s'en tenir à ce que kyfRev lui donne.",
        _ => "Réessayez dans un instant.",
    };

    /// <summary>Une panne en une ligne.</summary>
    public static string FailureOf(AssistantFailure failure) => string.Create(CultureInfo.CurrentCulture, $"{FailureTitle(failure)}. {FailureHelp(failure)}");

    /// <summary>« À propos de moi », dans la liste de ce qui part.</summary>
    public const string AboutMeTitle = "« À propos de moi »";

    /// <summary>Le bouton du ruban d'Écrire, et le titre du volet.</summary>
    public const string Button = "Assistant";

    /// <summary>Ce que fait le bouton.</summary>
    public const string ButtonHelp = "Demander à l'assistant des propositions pour cette fiche";

    /// <summary>Referme le volet.</summary>
    public const string Close = "Fermer";

    /// <summary>La demande est partie.</summary>
    public const string Reading = "Lecture de la fiche…";

    /// <summary>Rien à proposer : son titre.</summary>
    public const string Nothing = "Rien à proposer pour cette fiche.";

    /// <summary>Rien à proposer : la suite.</summary>
    public const string NothingHelp = "L'assistant n'a trouvé ni passage à reformuler, ni mot à masquer ou à définir, ni manque.";

    /// <summary>Toutes les cartes ont reçu leur réponse.</summary>
    public const string AllAnswered = "Toutes les propositions ont reçu leur réponse.";

    /// <summary>Le premier choix du volet.</summary>
    public const string ChoicePropose = "Des propositions";

    /// <summary>Ce que fait le premier choix.</summary>
    public const string ChoiceProposeHelp = "Au plus huit retouches, à accepter une à une.";

    /// <summary>Le deuxième choix du volet.</summary>
    public const string ChoiceRewrite = "Réécrire toute la fiche";

    /// <summary>Ce que fait le deuxième choix.</summary>
    public const string ChoiceRewriteHelp = "Une version entière, à comparer bloc par bloc.";

    /// <summary>Le troisième choix du volet.</summary>
    public const string ChoiceSplit = "Découper et ranger";

    /// <summary>Ce que fait le troisième choix.</summary>
    public const string ChoiceSplitHelp = "Plusieurs fiches, chacune dans son dossier.";

    /// <summary>Un seul sujet, mais un dossier conseillé.</summary>
    public const string SplitOneSubject = "Un seul sujet : rien à découper. Cette fiche serait mieux rangée ici :";

    /// <summary>Un seul sujet, bien rangé : son titre.</summary>
    public const string SplitNothing = "Un seul sujet : rien à découper.";

    /// <summary>Un seul sujet, bien rangé : la suite.</summary>
    public const string SplitNothingHelp = "Et la fiche est déjà dans le dossier qui lui convient.";

    /// <summary>La fiche d'origine.</summary>
    public const string SplitStays = "reste cette fiche";

    /// <summary>Une fiche créée.</summary>
    public const string SplitKeepsStep = "garde l'étape";

    /// <summary>Le dossier d'une carte n'existe pas encore.</summary>
    public const string SplitNewFolder = "Ce dossier sera créé.";

    /// <summary>Sous les cartes.</summary>
    public const string SplitFoot = "Une partie qui porte un passage ou une définition reste dans la fiche. Les liens [[…]] vers la fiche continuent d'y mener.";

    /// <summary>Range la fiche sans la découper.</summary>
    public const string SplitMove = "Déplacer la fiche";

    /// <summary>Ne range pas la fiche.</summary>
    public const string SplitLeave = "Laisser";

    /// <summary>Le titre d'une fiche à créer, pour le lecteur d'écran.</summary>
    public const string SplitTitleBox = "Titre de la fiche";

    /// <summary>La case d'une fiche à créer, pour le lecteur d'écran.</summary>
    public const string SplitTake = "Créer cette fiche";

    /// <summary>Le dossier d'une carte, pour le lecteur d'écran.</summary>
    public const string SplitFolderBox = "Dossier";

    /// <summary>Le découpage n'a pas pu se faire.</summary>
    public const string SplitFailed = "La fiche n'a pas été découpée";

    /// <summary>Dans la fenêtre d'avant l'envoi.</summary>
    public const string ConfirmFolders = "Les noms de vos dossiers";

    /// <summary>« L'assistant voit 3 sujets dans cette fiche… ».</summary>
    public static string SplitIntro(int subjects) =>
        string.Create(CultureInfo.CurrentCulture, $"L'assistant voit {subjects:N0} sujets dans cette fiche. Chaque fiche cochée est créée avec les mêmes étiquettes, et garde l'étape.");

    /// <summary>« Garde : A, B. ».</summary>
    public static string SplitKeeps(IReadOnlyList<string> titles)
    {
        ArgumentNullException.ThrowIfNull(titles);
        return titles.Count == 0 ? "Garde le début de la fiche." : "Garde : " + string.Join(", ", titles) + ".";
    }

    /// <summary>« Prend : « A », « B ». ».</summary>
    public static string SplitTakes(IReadOnlyList<string> titles)
    {
        ArgumentNullException.ThrowIfNull(titles);
        return "Prend : " + string.Join(", ", titles.Select(title => "« " + title + " »")) + ".";
    }

    /// <summary>« Découper · 2 fiches » : court, pour tenir dans le volet.</summary>
    public static string SplitApply(int sheets) => sheets switch
    {
        0 => "Découper et ranger",
        1 => "Découper · 1 fiche",
        _ => string.Create(CultureInfo.CurrentCulture, $"Découper · {sheets:N0} fiches"),
    };

    /// <summary>« 2 fiches créées, fiche rangée dans « Network ». ».</summary>
    public static string SplitDone(int created, string? movedTo)
    {
        var made = created switch
        {
            0 => string.Empty,
            1 => "1 fiche créée",
            _ => string.Create(CultureInfo.CurrentCulture, $"{created:N0} fiches créées"),
        };
        var moved = movedTo is null ? string.Empty : "fiche rangée dans « " + AssistantSplit.NameOf(movedTo) + " »";
        var text = made.Length > 0 && moved.Length > 0 ? made + ", " + moved : made + moved;
        return text.Length == 0 ? string.Empty : char.ToUpper(text[0], CultureInfo.CurrentCulture) + text[1..] + ".";
    }

    /// <summary>« Network / 3 - Routage », « (racine) », « … · nouveau ».</summary>
    public static string FolderLabel(string folder, bool isNew)
    {
        ArgumentNullException.ThrowIfNull(folder);
        return AssistantSplit.NameOf(folder).Replace("/", " / ", StringComparison.Ordinal) + (isNew ? " · nouveau" : string.Empty);
    }

    /// <summary>« 14 noms ».</summary>
    public static string NameCount(int count) => count == 1 ? "1 nom" : string.Create(CultureInfo.CurrentCulture, $"{count:N0} noms");

    /// <summary>Ramène aux choix du volet.</summary>
    public const string ChooseAgain = "Autre demande";

    /// <summary>Le titre de la comparaison.</summary>
    public const string RewriteTitle = "Réécriture proposée";

    /// <summary>La colonne de gauche.</summary>
    public const string RewriteBefore = "Aujourd'hui";

    /// <summary>La colonne de droite.</summary>
    public const string RewriteAfter = "Proposée";

    /// <summary>En fenêtre étroite : montre le texte d'aujourd'hui.</summary>
    public const string RewriteShowBefore = "Avant";

    /// <summary>En fenêtre étroite : montre le texte proposé.</summary>
    public const string RewriteShowAfter = "Après";

    /// <summary>Garde tous les blocs d'aujourd'hui.</summary>
    public const string RewriteKeepAll = "Tout garder";

    /// <summary>Prend tous les blocs récrits.</summary>
    public const string RewriteTakeAll = "Tout prendre";

    /// <summary>L'interrupteur d'un bloc, pour le lecteur d'écran.</summary>
    public const string RewriteTake = "Prendre le texte proposé";

    /// <summary>Quitte la comparaison sans rien écrire.</summary>
    public const string RewriteCancel = "Annuler";

    /// <summary>Un ajout : rien n'est là aujourd'hui.</summary>
    public const string RewriteNothingBefore = "(rien : un ajout)";

    /// <summary>Un retrait : rien n'est proposé.</summary>
    public const string RewriteNothingAfter = "(retiré)";

    /// <summary>La version récrite ne change rien : son titre.</summary>
    public const string RewriteNothing = "La fiche est déjà claire.";

    /// <summary>La version récrite ne change rien : la suite.</summary>
    public const string RewriteNothingHelp = "Aucun bloc à récrire. Essayez « Des propositions » pour des retouches.";

    /// <summary>La fiche a bougé pendant la comparaison : son titre.</summary>
    public const string RewriteChanged = "La fiche a changé depuis la demande";

    /// <summary>La fiche a bougé pendant la comparaison : la suite.</summary>
    public const string RewriteChangedHelp = "Rien n'a été écrit. Redemandez une réécriture sur le texte d'aujourd'hui.";

    /// <summary>Défait la bascule.</summary>
    public const string RewriteUndo = "Annuler la bascule";

    /// <summary>Sous « Fiche récrite ».</summary>
    public const string RewrittenHelp = "Ctrl+Z la défait aussi, d'un seul coup.";

    /// <summary>« 4 blocs changés · 3 pris ».</summary>
    public static string RewriteSummary(int changed, int total, int taken) =>
        (changed == 1 ? "1 bloc changé" : string.Create(CultureInfo.CurrentCulture, $"{changed:N0} blocs changés"))
        + string.Create(CultureInfo.CurrentCulture, $" sur {total:N0}")
        + (taken == 1 ? " · 1 pris" : string.Create(CultureInfo.CurrentCulture, $" · {taken:N0} pris"));

    /// <summary>« Valider la bascule · 3 ».</summary>
    public static string RewriteValidate(int taken) => taken == 0 ? "Valider la bascule" : string.Create(CultureInfo.CurrentCulture, $"Valider la bascule · {taken:N0}");

    /// <summary>« Fiche récrite : 3 blocs ».</summary>
    public static string Rewritten(int taken) => taken == 1 ? "Fiche récrite : 1 bloc" : string.Create(CultureInfo.CurrentCulture, $"Fiche récrite : {taken:N0} blocs");

    /// <summary>« 3 blocs inchangés ».</summary>
    public static string RewriteSame(int blocks) => blocks == 1 ? "1 bloc inchangé" : string.Create(CultureInfo.CurrentCulture, $"{blocks:N0} blocs inchangés");

    /// <summary>« 1 bloc jamais récrit (schéma, tableau, image, exercice ou lexique) ».</summary>
    public static string RewriteKept(int blocks) =>
        (blocks == 1 ? "1 bloc jamais récrit" : string.Create(CultureInfo.CurrentCulture, $"{blocks:N0} blocs jamais récrits")) + " (schéma, tableau, image, exercice ou lexique)";

    /// <summary>« 1 passage tient à ce bloc : s'il est pris, le passage se détache. Gardé au départ. ».</summary>
    public static string RewriteAttached(int count) => count == 1
        ? "1 passage tient à ce bloc : s'il est pris, le passage se détache. Gardé au départ."
        : string.Create(CultureInfo.CurrentCulture, $"{count:N0} passages tiennent à ce bloc : s'il est pris, ils se détachent. Gardé au départ.");

    /// <summary>Redemande des propositions.</summary>
    public const string AskAgain = "Redemander";

    /// <summary>Ce que fait « Redemander », dans l'en-tête du volet.</summary>
    public const string AskAgainHelp = "Fait relire la fiche et remplace cette réponse";

    /// <summary>Relance après une panne.</summary>
    public const string Retry = "Réessayer";

    /// <summary>Ouvre les Paramètres.</summary>
    public const string OpenSettings = "Ouvrir les paramètres";

    /// <summary>Écarte toutes les cartes.</summary>
    public const string RefuseAll = "Tout refuser";

    /// <summary>Le lien au pied du volet : signaler ce que l'assistant a écrit (règle 11.16 du Microsoft Store).</summary>
    public const string Report = "Signaler";

    /// <summary>Le nom du lien, pour le lecteur d'écran.</summary>
    public const string ReportName = "Signaler un contenu écrit par l'assistant";

    /// <summary>Ce que fait le lien, et ce qu'il n'envoie pas.</summary>
    public const string ReportHelp = "Signaler un contenu écrit par l'assistant. Ouvre le formulaire d'anomalie dans votre navigateur ; rien de votre fiche n'est joint.";

    /// <summary>Le formulaire d'anomalie, la même adresse pour tous : ni la fiche, ni la proposition, ni le poste n'y sont.</summary>
    public const string ReportAddress = "https://github.com/KyllianFF/kyfRev/issues/new?template=1-anomalie.yml&title=Assistant%20%3A%20";

    /// <summary>Accepte une reformulation.</summary>
    public const string Accept = "Accepter";

    /// <summary>Accepte un masquage.</summary>
    public const string Mask = "Masquer";

    /// <summary>Accepte une définition.</summary>
    public const string Define = "Ajouter au lexique";

    /// <summary>Accepte un ajout.</summary>
    public const string Add = "Ajouter";

    /// <summary>Écarte une carte.</summary>
    public const string Refuse = "Refuser";

    /// <summary>Défait la dernière proposition acceptée.</summary>
    public const string Undo = "Annuler";

    /// <summary>La fiche a changé depuis la demande : l'extrait n'y est plus.</summary>
    public const string Gone = "Ce passage a changé depuis la demande : la proposition ne peut plus s'écrire.";

    /// <summary>Un ajout se vérifie.</summary>
    public const string Check = "À vérifier avec votre cours.";

    /// <summary>Avant un ajout : le passage qui le précède.</summary>
    public const string After = "Après :";

    /// <summary>Le champ du texte proposé, ouvert par « Modifier ».</summary>
    public const string ProposedBox = "Le texte proposé";

    /// <summary>La carte précédente, en tiroir.</summary>
    public const string Previous = "Proposition précédente";

    /// <summary>La carte suivante, en tiroir.</summary>
    public const string Next = "Proposition suivante";

    /// <summary>Le filtre sans famille.</summary>
    public const string All = "Tout";

    /// <summary>La fiche est trop longue pour partir entière.</summary>
    public const string TooLong = "Cette fiche est trop longue pour être envoyée entière.";

    /// <summary>Le texte de l'éditeur n'a pas pu être lu.</summary>
    public const string NotRead = "Le texte de la fiche n'a pas pu être lu. Réessayez dans un instant.";

    /// <summary>La fenêtre d'avant le premier envoi.</summary>
    public const string ConfirmTitle = "Avant le premier envoi dans ce coffre";

    /// <summary>Ce que dit la fenêtre.</summary>
    public const string ConfirmIntro = "Pour répondre, l'assistant doit lire ce que vous lui confiez. Voici ce qui part pour cette demande :";

    /// <summary>Où cela part.</summary>
    public const string ConfirmWhere = "Vers : Claude Code de ce poste, puis Anthropic, avec votre abonnement. Rien d'autre du coffre ne part : ni les autres fiches, ni votre suivi, ni vos images.";

    /// <summary>La case de la fenêtre.</summary>
    public const string ConfirmSilence = "Ne plus me le demander pour ce coffre";

    /// <summary>Montre ce qui part, mot pour mot.</summary>
    public const string ConfirmExact = "Voir le texte exact";

    /// <summary>Le champ du texte exact.</summary>
    public const string ConfirmExactBox = "Le texte envoyé à l'assistant";

    /// <summary>Envoie.</summary>
    public const string Send = "Envoyer";

    /// <summary>Les consignes qui partent.</summary>
    public const string ConfirmInstructions = "Les consignes (communes + toute la fiche)";

    /// <summary>« Assistant · 6 propositions ».</summary>
    public static string Header(int count) => count switch
    {
        0 => Button,
        1 => string.Create(CultureInfo.CurrentCulture, $"{Button} · 1 proposition"),
        _ => string.Create(CultureInfo.CurrentCulture, $"{Button} · {count} propositions"),
    };

    /// <summary>« Assistant · 2 sur 6 », en tiroir.</summary>
    public static string HeaderAt(int rank, int count) => string.Create(CultureInfo.CurrentCulture, $"{Button} · {rank} sur {count}");

    /// <summary>« Reformuler · 2 ».</summary>
    public static string FilterOf(string name, int count) => string.Create(CultureInfo.CurrentCulture, $"{name} · {count}");

    /// <summary>La description d'un schéma est trop longue pour partir.</summary>
    public const string SchemaTooLong = "Ce schéma est trop grand pour être confié entier à l'assistant.";

    /// <summary>La fenêtre d'avant le premier envoi d'un schéma : ce qui part.</summary>
    public const string ConfirmSchemaIntro = "Voici ce qui part de ce schéma : les noms, les types, les adresses, les VLAN et les liens. Ni les notes, ni l'inventaire, ni les configurations jointes.";

    /// <summary>La fenêtre d'avant le premier envoi d'un schéma : vers qui.</summary>
    public const string ConfirmSchemaWhere = "Vers : Claude Code de ce poste, puis Anthropic, avec votre abonnement. Rien d'autre du coffre ne part : ni les fiches, ni les autres schémas, ni votre suivi.";

    /// <summary>« Le schéma « Siège » ».</summary>
    public static string ConfirmSchema(string title) => string.Create(CultureInfo.CurrentCulture, $"Le schéma « {title} »");

    /// <summary>L'entrée du clic droit du texte, en Écrire (rangée 47B).</summary>
    public const string MenuEntry = "Assistant";

    /// <summary>Le raccourci qui ouvre les mêmes actions sur la sélection.</summary>
    public const string MenuKey = "Ctrl+Espace";

    /// <summary>Écrit la réponse à la place du passage.</summary>
    public const string Replace = "Remplacer";

    /// <summary>Écrit la réponse sous le paragraphe.</summary>
    public const string InsertBelow = "Insérer dessous";

    /// <summary>Redemande.</summary>
    public const string AnotherVersion = "Autre version";

    /// <summary>Ferme la carte sans rien écrire.</summary>
    public const string CancelPassage = "Annuler";

    /// <summary>Pendant la demande sur un passage.</summary>
    public const string PassageAsking = "L'assistant lit ce passage…";

    /// <summary>La zone de la demande libre.</summary>
    public const string FreeBox = "Que faire de ce passage ?";

    /// <summary>La carte d'un passage, pour les lecteurs d'écran.</summary>
    public const string PassageCard = "Réponse de l'assistant sur le passage";

    /// <summary>Un paragraphe trop long pour partir comme un passage.</summary>
    public const string PassageTooLong = "Ce passage est trop long pour être envoyé seul. Choisissez-en une partie, ou ouvrez le volet de l'assistant.";

    /// <summary>« Reformuler », « Simplifier »… : l'entrée du menu et le titre de la carte.</summary>
    public static string ActionOf(AssistantSelectionAction action) => action switch
    {
        AssistantSelectionAction.Rephrase => "Reformuler",
        AssistantSelectionAction.Simplify => "Simplifier",
        AssistantSelectionAction.Expand => "Développer",
        AssistantSelectionAction.Correct => "Corriger l'orthographe",
        AssistantSelectionAction.Mask => "Masquer l'essentiel",
        AssistantSelectionAction.Define => "Définir ce mot",
        _ => "Demander autre chose…",
    };

    /// <summary>« Un passage de la fiche « Mitose » ».</summary>
    public static string ConfirmPassage(string title) => string.Create(CultureInfo.CurrentCulture, $"Un passage de la fiche « {title} », et son paragraphe");

    /// <summary>« La fiche « Mitose » ».</summary>
    public static string ConfirmSheet(string title) => string.Create(CultureInfo.CurrentCulture, $"La fiche « {title} »");

    /// <summary>« 1 840 mots ».</summary>
    public static string WordCount(int count) => count == 1 ? "1 mot" : string.Create(CultureInfo.CurrentCulture, $"{count:N0} mots");

    /// <summary>Le nom d'une famille, sur sa carte.</summary>
    public static string KindOf(AssistantProposalKind kind) => kind switch
    {
        AssistantProposalKind.Rewrite => "Reformuler",
        AssistantProposalKind.Mask => "À masquer en révision",
        AssistantProposalKind.Define => "À définir",
        _ => "Manque",
    };

    /// <summary>Le nom d'une famille, dans les filtres.</summary>
    public static string FilterNameOf(AssistantProposalKind kind) => kind switch
    {
        AssistantProposalKind.Rewrite => "Reformuler",
        AssistantProposalKind.Mask => "À masquer",
        AssistantProposalKind.Define => "À définir",
        _ => "Manques",
    };

    /// <summary>Le bouton qui accepte une carte de cette famille.</summary>
    public static string AcceptOf(AssistantProposalKind kind) => kind switch
    {
        AssistantProposalKind.Rewrite => Accept,
        AssistantProposalKind.Mask => Mask,
        AssistantProposalKind.Define => Define,
        _ => Add,
    };

    /// <summary>Ce que dit une carte acceptée.</summary>
    public static string AcceptedOf(AssistantProposalKind kind) => kind switch
    {
        AssistantProposalKind.Rewrite => "Reformulé",
        AssistantProposalKind.Mask => "Masqué",
        AssistantProposalKind.Define => "Ajouté au lexique",
        _ => "Ajouté",
    };
}
