using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Application.Text;

namespace KyfRev.Application.UseCases;

/// <summary>Où écrire un terme qui n'est écrit nulle part : la fiche « Lexique » d'un dossier, ou la section « Lexique » d'une fiche.</summary>
/// <param name="Folder">Le dossier de la fiche « Lexique », relatif à <c>fiches/</c> ; vide : la racine du coffre.</param>
/// <param name="SheetId">La fiche dont la section « Lexique » reçoit le terme ; rien : la fiche « Lexique » du dossier.</param>
public sealed record LexiconTarget(string Folder, string? SheetId = null);

/// <summary>Le lexique (rangée 36D) : un mot défini qui n'est écrit dans aucune fiche s'écrit d'abord dans un lexique.</summary>
public sealed partial class SheetUseCases
{
    /// <summary>La fiche « Lexique » de ce dossier, si elle existe déjà ; rien sinon.</summary>
    public Outcome<string?> LexiconOf(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        return host.Use(vault => LexiconIn(vault, folder));
    }

    /// <summary>Ce que l'écriture de ce terme donnerait, sans rien écrire : le titre, le terme d'avant, le nouveau, celui d'après.</summary>
    public Outcome<LexiconInsertion> PreviewLexicon(LexiconTarget target, string term, string explanation)
    {
        ArgumentNullException.ThrowIfNull(target);
        var day = Present.Of(time).Now.Day;
        return host.Use(vault => (target.SheetId ?? LexiconIn(vault, target.Folder)) is { } id
            ? Lexicon.Insert(vault.OpenSheet(id, day).Body, term, explanation)
            : Lexicon.Insert(string.Empty, term, explanation));
    }

    /// <summary>
    /// Écrit ce terme et son explication à sa place dans le lexique visé ; la fiche « Lexique » d'un dossier est créée au
    /// besoin, en simple note (elle ne se révise pas, ses définitions oui). Rend la fiche où le terme est écrit.
    /// </summary>
    public Outcome<string> WriteInLexicon(LexiconTarget target, string term, string explanation)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(term);
        ArgumentNullException.ThrowIfNull(explanation);
        var now = Present.Of(time).Now;
        return host.Use(vault =>
        {
            if ((target.SheetId ?? LexiconIn(vault, target.Folder)) is not { } id)
            {
                var created = vault.CreateSheet(target.Folder.Length == 0 ? null : target.Folder, Lexicon.Title, Lexicon.NewBody(term, explanation), now);
                vault.MakeNote(created, now);
                return created;
            }
            var sheet = vault.OpenSheet(id, now.Day);
            var body = Lexicon.Insert(sheet.Body, term, explanation).Body;
            return vault.SaveBody(id, body, sheet.Fingerprint, EditingUseCases.NewSession(), now) is SheetSaved
                ? id
                : throw new RefusedException("La fiche a changé pendant l'écriture du terme : rien n'a été écrit, réessayez.");
        });
    }

    private static string? LexiconIn(IVault vault, string folder) =>
        vault.SheetList().FirstOrDefault(sheet => !sheet.Archived && sheet.Title == Lexicon.Title && sheet.Folder == folder)?.Id;
}
