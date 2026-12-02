namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Ce qu'une fiche montrée a fait de ce que la synchronisation vient de changer sur le disque.</summary>
public enum SyncedSheet
{
    /// <summary>Rien : elle n'est pas concernée, ou on y fait quelque chose qu'il ne faut pas interrompre.</summary>
    Untouched,

    /// <summary>Elle s'est relue (en lecture), ou l'éditeur a repris le texte du disque (sans changement ici).</summary>
    Reloaded,

    /// <summary>Elle avait des changements ici : le conflit habituel est montré.</summary>
    InConflict,
}
