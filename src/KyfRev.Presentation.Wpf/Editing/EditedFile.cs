using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Application.UseCases;

namespace KyfRev.Presentation.Wpf.Editing;

/// <summary>
/// Ce que l'écriture fait du fichier qu'elle écrit : une fiche du coffre, ou un fichier pris d'ailleurs (rangée 35C), écrit à sa
/// place avec les mêmes protections (écriture atomique, conflit si le fichier a changé depuis sa lecture).
/// </summary>
public interface IEditedFile
{
    /// <summary>L'historique des versions de la fiche ; rien hors du coffre, où il n'y en a pas.</summary>
    EditingUseCases? Versions { get; }

    /// <summary>Enregistre le texte, sauf si le fichier a changé depuis la lecture dont <paramref name="fingerprint"/> est l'empreinte.</summary>
    Outcome<SaveResult> Save(string body, string fingerprint, ulong session);

    /// <summary>Copie une image à côté du fichier ; rend le lien à écrire.</summary>
    Outcome<string> AddImage(string name, ReadOnlyMemory<byte> content);

    /// <summary>Garde le texte tapé avant de recharger celui du disque.</summary>
    Outcome<Done> KeepAsVersion(string body);

    /// <summary>Remet une version, sauf si le fichier a changé depuis sa lecture.</summary>
    Outcome<SaveResult> RestoreVersion(string name, string fingerprint);

    /// <summary>Une image que montre le texte, désignée comme dans le texte depuis le dossier du fichier.</summary>
    Outcome<byte[]> ReadResource(string path);

    /// <summary>Les fiches vers lesquelles un lien peut mener ; aucune hors du coffre.</summary>
    Outcome<IReadOnlyList<VaultSheet>> Sheets();
}

/// <summary>Une fiche du coffre : tout passe par le coffre ouvert.</summary>
/// <param name="SheetId">La fiche.</param>
/// <param name="Editing">L'écriture dans le coffre.</param>
/// <param name="AllSheets">Les fiches du coffre.</param>
internal sealed record VaultEditedFile(string SheetId, EditingUseCases Editing, SheetUseCases AllSheets) : IEditedFile
{
    public EditingUseCases? Versions => Editing;

    public Outcome<SaveResult> Save(string body, string fingerprint, ulong session) => Editing.Save(SheetId, body, fingerprint, session);

    public Outcome<string> AddImage(string name, ReadOnlyMemory<byte> content) => Editing.AddImage(SheetId, name, content);

    public Outcome<Done> KeepAsVersion(string body) => Editing.KeepAsVersion(SheetId, body);

    public Outcome<SaveResult> RestoreVersion(string name, string fingerprint) => Editing.RestoreVersion(SheetId, name, fingerprint);

    public Outcome<byte[]> ReadResource(string path) => AllSheets.ReadResource(path);

    public Outcome<IReadOnlyList<VaultSheet>> Sheets() => AllSheets.List();
}
