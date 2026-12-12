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
        AssistantContextKind.Selection => "Un passage choisi",
        AssistantContextKind.Schema => "Schéma réseau",
        _ => "À propos de moi",
    };

    /// <summary>Ce que dit un texte.</summary>
    public static string HelpOf(AssistantContextKind kind) => kind switch
    {
        AssistantContextKind.Common => "Rôle, langue, syntaxe des fiches, ne rien inventer.",
        AssistantContextKind.Sheet => "Quelles propositions faire, combien, sous quelle forme.",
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
}
