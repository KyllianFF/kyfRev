using KyfRev.Application;

namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>Ce qui n'est pas enregistré.</summary>
public enum UnsavedKind
{
    /// <summary>Une fiche du coffre.</summary>
    Sheet,

    /// <summary>Un fichier Markdown ouvert d'ailleurs.</summary>
    OutsideFile,

    /// <summary>Un schéma réseau.</summary>
    Schema,

    /// <summary>Une définition, dans l'onglet « Définitions » ou dans la saisie ouverte d'une fiche.</summary>
    Definition,

    /// <summary>Le commentaire d'un passage, dans la saisie ouverte d'une fiche.</summary>
    Comment,

    /// <summary>Une citation, dans le formulaire ouvert de la vue « Citations ».</summary>
    Quote,
}

/// <summary>Pourquoi un élément n'est pas enregistré : c'est ce qui décide d'attendre, de réessayer ou de demander.</summary>
public enum UnsavedCause
{
    /// <summary>Un autre programme tient le fichier : il le rendra.</summary>
    Held,

    /// <summary>Il n'y a plus de place sur le disque.</summary>
    DiskFull,

    /// <summary>Le dossier du coffre, ou celui du fichier, est introuvable.</summary>
    Unreachable,

    /// <summary>Le coffre ou le disque l'a refusé pour une autre raison, donnée quand elle est connue.</summary>
    Refused,

    /// <summary>L'élément a changé ailleurs : une des deux versions est à choisir.</summary>
    Conflict,

    /// <summary>
    /// L'éditeur ne répond plus : ce que kyfRev avait reçu est enregistré, mais les tout derniers mots manquent peut-être.
    /// </summary>
    Silent,

    /// <summary>La saisie n'est pas finie : il manque le terme, ou l'explication ; ou le texte d'une citation.</summary>
    Incomplete,

    /// <summary>
    /// Une autre opération de kyfRev tient le coffre (un gros import) : l'enregistrement attend qu'elle finisse. Seule la
    /// fermeture le constate, quand l'essai en cours ne revient pas.
    /// </summary>
    Busy,
}

/// <summary>Un élément qui reste à enregistrer.</summary>
/// <param name="Kind">Ce que c'est.</param>
/// <param name="Name">
/// Son titre, tel que l'utilisateur le connaît : celui de la fiche pour un commentaire, le terme pour une définition ; vide
/// s'il n'en a pas encore. Jamais son texte, ni son chemin ; une citation n'a pas de titre : le début de son texte en tient lieu.
/// </param>
/// <param name="Cause">Ce qui l'en empêche.</param>
/// <param name="Reason">
/// Pour <see cref="UnsavedCause.Refused"/>, la phrase de kyfRev qui dit pourquoi ; rien quand elle n'est pas connue, ou
/// qu'elle nommerait un chemin.
/// </param>
public sealed record Unsaved(UnsavedKind Kind, string Name, UnsavedCause Cause, string? Reason = null)
{
    /// <summary>Son titre, sur une ligne et coupé s'il est long ; vide s'il n'en a pas encore.</summary>
    public string Name { get; } = UnsavedText.Name(Name);

    /// <summary>Pour <see cref="UnsavedCause.Refused"/>, la phrase de kyfRev qui dit pourquoi, sur une ligne ; rien sinon.</summary>
    public string? Reason { get; } = Cause == UnsavedCause.Refused ? UnsavedText.Reason(Reason) : null;

    /// <summary>
    /// Son dernier texte est gardé à part dans le coffre, et reviendra au lancement suivant : kyfRev peut se fermer sans rien
    /// demander. Le même élément, gardé ou non, reste le même : l'égalité n'en tient pas compte.
    /// </summary>
    public bool IsKept { get; init; }

    /// <summary>La même sorte, le même nom, la même cause et la même raison.</summary>
    public bool Equals(Unsaved? other) =>
        other is not null && (Kind, Name, Cause, Reason) == (other.Kind, other.Name, other.Cause, other.Reason);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Kind, Name, Cause, Reason);

    /// <summary>La sorte et la cause seulement : écrit par mégarde dans le journal, il n'y mettrait pas le titre d'une fiche chiffrée.</summary>
    public override string ToString() => $"{Kind}, {Cause}";
}

/// <summary>D'un refus du coffre ou du disque à ce qui reste à enregistrer.</summary>
internal static class UnsavedCauses
{
    /// <summary>La cause d'un refus, telle que la fermeture la comprend.</summary>
    public static UnsavedCause Of(RefusalCause cause) => cause switch
    {
        RefusalCause.Held => UnsavedCause.Held,
        RefusalCause.DiskFull => UnsavedCause.DiskFull,
        RefusalCause.Unreachable => UnsavedCause.Unreachable,
        _ => UnsavedCause.Refused,
    };

    /// <summary>Cet élément, refusé pour cette raison ; sa phrase ne suit que si elle dit une règle de kyfRev, jamais une erreur du disque.</summary>
    public static Unsaved Because(UnsavedKind kind, string name, Refusal refusal) =>
        new(kind, name, Of(refusal.Cause), refusal.IsRule ? refusal.Error : null);
}

/// <summary>Un enregistrement refusé, retenu tant qu'aucun autre n'a réussi.</summary>
/// <param name="Cause">Ce qui l'a empêché.</param>
/// <param name="Error">Son message, tel qu'il s'affiche là où l'enregistrement a été demandé.</param>
/// <param name="IsRule">Ce message dit une règle de kyfRev, et peut se redire ailleurs.</param>
internal readonly record struct Refusal(RefusalCause Cause, string Error, bool IsRule)
{
    /// <summary>Le refus de cette issue ; rien si elle a abouti.</summary>
    public static Refusal? Of<T>(Outcome<T> outcome) =>
        outcome.Error is { } error ? new Refusal(outcome.Cause ?? RefusalCause.Refused, error, outcome.IsRule) : null;

    /// <summary>La cause seulement : le message nomme souvent une fiche, ou son fichier.</summary>
    public override string ToString() => Cause.ToString();
}
