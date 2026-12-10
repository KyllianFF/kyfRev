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
