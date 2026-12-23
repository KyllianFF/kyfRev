using KyfRev.Application.Model;

namespace KyfRev.Application.Ports;

/// <summary>
/// Le disque, pour un dossier temporaire de conversion noté sur ce poste (rangée 61) : le vérifier, le mesurer, et le retirer
/// à la demande expresse de la personne. Rien n'est effacé tant qu'une vérification échoue : le chemin noté exact, un dossier
/// et non un lien, celui que la conversion a créé, le nom d'un dossier temporaire de la destination notée, et aucune
/// conversion qui y travaille. Rien ici ne passe par le fil de l'interface ; rien n'est écrit au journal, et aucun message
/// ne nomme le chemin complet.
/// </summary>
public interface IConversionLeftovers
{
    /// <summary>Ce qu'est devenu le dossier noté, vérifications faites.</summary>
    LeftoverState Check(ConversionLeftover leftover);

    /// <summary>Ce que le dossier contient, sans entrer dans un lien ; rien s'il ne se compte pas, ou ne passe pas les vérifications.</summary>
    LeftoverContents? Measure(ConversionLeftover leftover);

    /// <summary>
    /// Retire le dossier, vérifications refaites au moment d'effacer, et rien si un coffre y est ouvert : son contenu, sans
    /// jamais suivre un lien (un lien, même posé pendant le retrait, est retiré comme lien), puis son marqueur, puis lui.
    /// S'arrête au premier élément qui ne s'efface pas, ou entre deux éléments quand <paramref name="cancellation"/> le
    /// demande : ce qui est retiré l'est.
    /// </summary>
    LeftoverPurge Purge(ConversionLeftover leftover, CancellationToken cancellation = default);
}

/// <summary>Ce qu'est devenu un dossier temporaire de conversion noté (<see cref="IConversionLeftovers.Check"/>).</summary>
public enum LeftoverState
{
    /// <summary>Il est là et passe toutes les vérifications : il est à signaler.</summary>
    Present,

    /// <summary>Il n'existe plus, son dossier parent si : il est à oublier.</summary>
    Gone,

    /// <summary>
    /// Son dossier parent ne répond pas (une clé débranchée, un réseau coupé), ou ce qu'il est ne se lit pas : la note est
    /// gardée, sans rien dire.
    /// </summary>
    Unreachable,

    /// <summary>
    /// Il a changé depuis la conversion (un autre chemin, un lien, un autre nom, un autre dossier du même nom) : kyfRev n'y touche pas, et l'oublie.
    /// </summary>
    Changed,

    /// <summary>Une conversion y travaille : son marqueur est tenu. La note est gardée, pour le lancement suivant.</summary>
    Busy,
}

/// <summary>Ce que contient un dossier temporaire de conversion, son marqueur excepté.</summary>
/// <param name="Files">Le nombre de fichiers, cachés compris ; un lien vers un dossier n'en est pas un.</param>
/// <param name="Bytes">Leur taille, en octets.</param>
public sealed record LeftoverContents(int Files, long Bytes);

/// <summary>L'issue du retrait d'un dossier temporaire de conversion (<see cref="IConversionLeftovers.Purge"/>).</summary>
public enum LeftoverOutcome
{
    /// <summary>Le dossier est retiré, tout entier : la note est à oublier.</summary>
    Done,

    /// <summary>Le dossier n'existait plus : la note est à oublier.</summary>
    Gone,

    /// <summary>Le dossier a changé depuis la conversion : rien n'est effacé, et la note est à oublier.</summary>
    Changed,

    /// <summary>
    /// Un élément est utilisé par un autre programme, une conversion tient son marqueur, ou un coffre est ouvert dedans (son
    /// verrou est tenu, et rien n'est effacé) : ce qui reste reste.
    /// </summary>
    Held,

    /// <summary>Un élément ne s'efface pas (un droit refusé, la lecture seule, le dossier injoignable) : ce qui reste reste.</summary>
    Refused,

    /// <summary>Le retrait a été arrêté entre deux éléments : ce qui est retiré l'est, ce qui reste reste.</summary>
    Stopped,
}

/// <summary>Ce qu'a fait le retrait d'un dossier temporaire de conversion.</summary>
/// <param name="Outcome">L'issue.</param>
/// <param name="Item">
/// Pour <see cref="LeftoverOutcome.Held"/> et <see cref="LeftoverOutcome.Refused"/> : l'élément qui ne s'efface pas, par son
/// chemin dans le dossier (le nom du dossier, s'il s'agit de lui ; le premier dossier de la branche, si elle est trop
/// profonde).
/// </param>
/// <param name="Reason">
/// Pour <see cref="LeftoverOutcome.Refused"/> : le message de Windows, dans sa langue, sans point final, à mettre entre
/// parenthèses ; jamais un chemin.
/// </param>
public sealed record LeftoverPurge(LeftoverOutcome Outcome, string? Item = null, string? Reason = null)
{
    /// <summary>La note est à oublier : le dossier est retiré, n'existe plus, ou a changé.</summary>
    public bool Forgets => Outcome is LeftoverOutcome.Done or LeftoverOutcome.Gone or LeftoverOutcome.Changed;
}
