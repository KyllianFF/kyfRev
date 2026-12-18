namespace KyfRev.Application;

/// <summary>
/// Ce qui a empêché une opération, pour qui doit décider de la suite : attendre, réessayer, ou demander. Le message du refus,
/// lui, s'adresse à l'utilisateur.
/// </summary>
public enum RefusalCause
{
    /// <summary>Une règle de kyfRev, ou un refus du disque sans autre précision : réessayer n'y changera sans doute rien.</summary>
    Refused,

    /// <summary>Un autre programme tient le fichier (la synchronisation, l'antivirus) : il le rendra.</summary>
    Held,

    /// <summary>Il n'y a plus de place sur le disque, ou plus dans ce qui en est permis.</summary>
    DiskFull,

    /// <summary>Le dossier du coffre, ou celui d'un fichier d'ailleurs, est introuvable : un disque débranché, un réseau coupé.</summary>
    Unreachable,
}
