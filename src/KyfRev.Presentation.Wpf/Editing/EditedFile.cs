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

    /// <summary>
    /// Garde le texte tapé avant de recharger celui du disque, ou de partir sans lui : il va dans l'historique, et ce qui en était
    /// gardé à part (<see cref="KeepApart"/>) ne revient plus. Demandé dès l'appel : partir sans attendre l'issue n'y change rien.
    /// </summary>
    /// <param name="body">Le texte laissé.</param>
    /// <param name="known">Le texte de la copie que l'écriture connaît ; rien s'il n'y en a pas.</param>
    /// <param name="mustKeep">Faux : l'utilisateur part sans ce texte, même si l'historique n'en veut pas.</param>
    Task<Outcome<Done>> LetGoAsync(string body, string? known, bool mustKeep);

    /// <summary>
    /// Garde à part, dans le coffre, un texte que le fichier n'a pas pu prendre ; il revient au lancement suivant. Hors du coffre,
    /// il n'y a pas de place pour lui. Vrai s'il y est bien, relu, et que le lancement suivant saura le rendre.
    /// </summary>
    /// <param name="body">Le texte à garder.</param>
    /// <param name="fingerprint">L'empreinte dont il est parti.</param>
    /// <param name="known">Le texte de la copie que l'écriture connaît déjà ; rien s'il n'y en a pas.</param>
    /// <param name="wanted">Redemandé au moment d'écrire, hors du fil de l'interface : faux, rien ne s'écrit.</param>
    Outcome<bool> KeepApart(string body, string fingerprint, string? known, Func<bool> wanted) => Outcome.Refused<bool>(EditingText.NoHistoryOutside);

    /// <summary>Efface le texte gardé à part : le fichier porte maintenant ce qu'il faut.</summary>
    Outcome<Done> ForgetKept(string known) => Outcome.Done();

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

    public Task<Outcome<Done>> LetGoAsync(string body, string? known, bool mustKeep) => Editing.SetKeptAsideAsync(SheetId, body, known, mustKeep);

    public Outcome<bool> KeepApart(string body, string fingerprint, string? known, Func<bool> wanted) => Editing.KeepApart(SheetId, body, fingerprint, known, wanted);

    public Outcome<Done> ForgetKept(string known) => Editing.ForgetKept(SheetId, known);

    public Outcome<SaveResult> RestoreVersion(string name, string fingerprint) => Editing.RestoreVersion(SheetId, name, fingerprint);

    public Outcome<byte[]> ReadResource(string path) => AllSheets.ReadResource(path);

    public Outcome<IReadOnlyList<VaultSheet>> Sheets() => AllSheets.List();
}
