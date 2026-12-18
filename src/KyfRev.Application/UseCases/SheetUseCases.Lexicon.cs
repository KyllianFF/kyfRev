using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Application.Text;

namespace KyfRev.Application.UseCases;

/// <summary>Où écrire un terme qui n'est écrit nulle part : la fiche « Lexique » d'un dossier, ou la section « Lexique » d'une fiche.</summary>
/// <param name="Folder">Le dossier de la fiche « Lexique », relatif à <c>fiches/</c> ; vide : la racine du coffre.</param>
/// <param name="SheetId">La fiche dont la section « Lexique » reçoit le terme ; rien : la fiche « Lexique » du dossier.</param>
public sealed record LexiconTarget(string Folder, string? SheetId = null);

/// <summary>Un terme écrit dans un lexique.</summary>
/// <param name="SheetId">La fiche où il est.</param>
/// <param name="Line">La ligne écrite, telle quelle ; rien si elle y était déjà : elle n'est alors pas de qui vient de la demander.</param>
public sealed record LexiconEntry(string SheetId, string? Line);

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
    /// <param name="target">Le lexique visé.</param>
    /// <param name="term">Le terme.</param>
    /// <param name="explanation">Son explication.</param>
    /// <param name="mine">La ligne déjà écrite pour lui, que celle-ci remplacerait ; rien : aucune.</param>
    public Outcome<LexiconInsertion> PreviewLexicon(LexiconTarget target, string term, string explanation, LexiconEntry? mine = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        var day = Present.Of(time).Now.Day;
        return host.Use(vault => (target.SheetId ?? LexiconIn(vault, target.Folder)) is { } id && vault.OpenSheet(id, day).Body is var body
            ? Lexicon.Insert(WithoutMine(id, body, mine) ?? body, term, explanation)
            : Lexicon.Insert(string.Empty, term, explanation));
    }

    /// <summary>
    /// Écrit ce terme et son explication à sa place dans le lexique visé ; la fiche « Lexique » d'un dossier est créée au
    /// besoin, en simple note (elle ne se révise pas, ses définitions oui). Rend la fiche où le terme est écrit. Quand la
    /// définition n'a pas pu s'y accrocher et que l'essai recommence, le terme n'est pas écrit deux fois : sa ligne reste, ou
    /// laisse la place à la nouvelle si le terme ou l'explication ont été retouchés.
    /// </summary>
    /// <param name="target">Le lexique visé.</param>
    /// <param name="term">Le terme.</param>
    /// <param name="explanation">Son explication.</param>
    /// <param name="mine">
    /// La ligne écrite par l'essai d'avant, à remplacer ; rien : aucune. Changée depuis, elle n'est plus à cet essai : elle reste,
    /// comme toutes celles que l'utilisateur a écrites lui-même.
    /// </param>
    public Outcome<LexiconEntry> WriteInLexicon(LexiconTarget target, string term, string explanation, LexiconEntry? mine = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(term);
        ArgumentNullException.ThrowIfNull(explanation);
        var now = Present.Of(time).Now;
        var line = Lexicon.Line(term, explanation);
        return host.Use(vault =>
        {
            if ((target.SheetId ?? LexiconIn(vault, target.Folder)) is not { } id)
            {
                var created = vault.CreateSheet(target.Folder.Length == 0 ? null : target.Folder, Lexicon.Title, Lexicon.NewBody(term, explanation), now);
                vault.MakeNote(created, now);
                return new LexiconEntry(created, line);
            }
            var sheet = vault.OpenSheet(id, now.Day);
            var without = mine?.Line == line ? null : WithoutMine(id, sheet.Body, mine);
            var already = Lexicon.Has(without ?? sheet.Body, term, explanation);
            if (already && without is null)
            {
                return new LexiconEntry(id, null);
            }
            var body = already ? without! : Lexicon.Insert(without ?? sheet.Body, term, explanation).Body;
            return vault.SaveBody(id, body, sheet.Fingerprint, EditingUseCases.NewSession(), now) is SheetSaved
                ? new LexiconEntry(id, already ? null : line)
                : throw new RefusedException("La fiche a changé pendant l'écriture du terme : rien n'a été écrit, réessayez.");
        });
    }

    /// <summary>Le texte de cette fiche sans la ligne de l'essai d'avant ; rien si elle n'y est pas, ou plus telle qu'il l'a écrite.</summary>
    private static string? WithoutMine(string id, string body, LexiconEntry? mine) =>
        mine is { Line: { } line } && mine.SheetId == id ? Lexicon.Without(body, line) : null;

    private static string? LexiconIn(IVault vault, string folder) =>
        vault.SheetList().FirstOrDefault(sheet => !sheet.Archived && sheet.Title == Lexicon.Title && sheet.Folder == folder)?.Id;
}
