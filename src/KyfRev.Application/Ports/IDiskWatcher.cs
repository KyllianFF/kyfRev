namespace KyfRev.Application.Ports;

/// <summary>
/// Ce qui regarde un dossier du disque : ce qu'y écrit la synchronisation (un autre poste), comme ce qu'y écrit ce poste.
/// </summary>
public interface IDiskWatcher
{
    /// <summary>
    /// Regarde <paramref name="folder"/> et ses sous-dossiers jusqu'à ce que le résultat soit libéré. Après un moment de
    /// calme, <paramref name="changed"/> reçoit, hors du fil de l'interface, les chemins changés depuis la dernière fois,
    /// relatifs au dossier et séparés par <c>/</c> ; <see cref="Everything"/> seul si le système en a perdu le compte.
    /// </summary>
    IDisposable Watch(string folder, Action<IReadOnlyList<string>> changed);

    /// <summary>Le chemin qui dit « tout a pu changer ».</summary>
    const string Everything = "*";
}
