namespace KyfRev.Application.Model;

/// <summary>
/// Une fiche dont un outil de synchronisation a posé une copie de conflit à côté (rangée 37A) : deux postes l'ont modifiée
/// sans se voir. La copie porte le même identifiant ; elle se compare et se fusionne.
/// </summary>
/// <param name="Id">L'identifiant de la fiche.</param>
/// <param name="Title">Son titre.</param>
/// <param name="CopyPath">Le chemin de la copie dans le coffre.</param>
/// <param name="Source">Le poste d'où vient la copie, tel que son nom le dit ; rien s'il ne le dit pas.</param>
/// <param name="CopyModifiedAt">La dernière écriture de la copie.</param>
/// <param name="Differences">Les parties qui diffèrent.</param>
public sealed record SheetConflictSummary(string Id, string Title, string CopyPath, string? Source, DateTimeOffset? CopyModifiedAt, int Differences);

/// <summary>Les deux copies d'une fiche, lues pour la fusion.</summary>
/// <param name="Id">L'identifiant de la fiche.</param>
/// <param name="Title">Son titre.</param>
/// <param name="Path">Le chemin de la fiche.</param>
/// <param name="CopyPath">Celui de la copie.</param>
/// <param name="Source">Le poste d'où vient la copie ; rien si son nom ne le dit pas.</param>
/// <param name="HereModifiedAt">La dernière écriture de la fiche.</param>
/// <param name="CopyModifiedAt">Celle de la copie.</param>
/// <param name="HereText">Le texte de la fiche.</param>
/// <param name="CopyText">Celui de la copie.</param>
/// <param name="HereFingerprint">L'empreinte de la fiche lue : rien ne s'écrit si elle a changé depuis.</param>
/// <param name="CopyFingerprint">Celle de la copie lue.</param>
public sealed record SheetConflict(
    string Id,
    string Title,
    string Path,
    string CopyPath,
    string? Source,
    DateTimeOffset? HereModifiedAt,
    DateTimeOffset? CopyModifiedAt,
    string HereText,
    string CopyText,
    string HereFingerprint,
    string CopyFingerprint);

/// <summary>Une fusion écrite : la fiche garde son identifiant et son suivi, la copie et la fiche d'avant vont dans la corbeille.</summary>
/// <param name="Record">Ce qui permet de la défaire.</param>
/// <param name="Path">Le chemin de la fiche.</param>
/// <param name="At">L'instant de l'écriture.</param>
public sealed record SheetMergeDone(string Record, string Path, DateTimeOffset At);

/// <summary>Une révision dite dans le compte rendu d'un suivi fusionné : son étape et son jour.</summary>
public sealed record ReviewMark(string Step, DateOnly Day);

/// <summary>
/// Le suivi d'une fiche, en conflit, fusionné seul (rangée 37A) : chaque révision des deux postes gardée une fois, l'étape
/// attendue recalculée ; la copie du suivi est dans la corbeille.
/// </summary>
/// <param name="Record">Ce qui permet de la défaire.</param>
/// <param name="SheetId">La fiche.</param>
/// <param name="Title">Son titre.</param>
/// <param name="At">L'instant de la fusion.</param>
/// <param name="Source">Le poste d'où venait la copie ; rien si son nom ne le dit pas.</param>
/// <param name="Here">Les révisions du cycle en cours sur ce poste.</param>
/// <param name="Copy">Celles que seule la copie avait.</param>
/// <param name="NextStep">L'étape attendue après la fusion (« J14 ») ; rien pour une fiche archivée.</param>
/// <param name="NextDue">Son échéance.</param>
public sealed record MergedTrackingNotice(
    string Record,
    string SheetId,
    string Title,
    DateTimeOffset At,
    string? Source,
    IReadOnlyList<ReviewMark> Here,
    IReadOnlyList<ReviewMark> Copy,
    string? NextStep,
    DateOnly? NextDue);

/// <summary>Une copie de schéma ou de citation, et le fichier dont elle est la copie : on garde l'une ou l'autre.</summary>
public sealed record KeepableConflict(string CopyPath, string OriginalPath);

/// <summary>Ce qu'un conflit réglé a fait.</summary>
public enum SettledConflictKind
{
    /// <summary>Une fiche fusionnée.</summary>
    Sheet,

    /// <summary>Un suivi fusionné seul.</summary>
    Tracking,

    /// <summary>L'une des deux copies d'un schéma ou d'une citation gardée.</summary>
    File,
}

/// <summary>Un conflit réglé, dans la corbeille : ce qu'il a mis de côté se remet en le défaisant (Paramètres › Données).</summary>
/// <param name="Record">Son identifiant.</param>
/// <param name="Kind">Ce qu'il a fait.</param>
/// <param name="Title">Le titre de la fiche, ou le nom du fichier.</param>
/// <param name="Path">Le fichier gardé.</param>
/// <param name="CopyPath">L'ancien chemin de la copie.</param>
/// <param name="Source">Le poste d'où venait la copie.</param>
/// <param name="At">L'instant du règlement.</param>
/// <param name="KeptCopy">Pour un fichier : c'est la copie qui a été gardée.</param>
public sealed record SettledConflict(string Record, SettledConflictKind Kind, string Title, string Path, string CopyPath, string? Source, DateTimeOffset At, bool KeptCopy = false);
