using KyfRev.Application.Model;
using KyfRev.Domain.Answers;
using Microsoft.Extensions.Logging;

namespace KyfRev.Application.UseCases;

/// <summary>
/// Fiches : création (vide ou d'après un modèle), lecture, titre, étiquettes, rangement, adoption
/// d'un fichier, import d'un dossier de notes et partage. Ouvrir une fiche ne valide rien.
/// </summary>
public sealed partial class SheetUseCases(VaultHost host, TimeProvider time, ILogger<SheetUseCases> logger)
{
    /// <summary>Crée une fiche, vide ou d'après le modèle <paramref name="template"/> ; rend son identifiant.</summary>
    /// <param name="folder">Dossier relatif à <c>fiches/</c> ; vide ou rien : la racine.</param>
    /// <param name="title">Titre.</param>
    /// <param name="template">Nom du modèle ; vide ou rien : une fiche vide.</param>
    [ZeroXCommand("creer_fiche")]
    public Outcome<string> Create(string? folder, string title, string? template)
    {
        var present = Present.Of(time);
        var target = string.IsNullOrWhiteSpace(folder) ? null : folder;
        return host.Use(vault =>
        {
            var body = string.IsNullOrWhiteSpace(template) ? string.Empty : vault.TemplateBody(template, title, target ?? string.Empty, present.Now.Day);
            return vault.CreateSheet(target, title, body, present.Now);
        });
    }

    /// <summary>
    /// Crée une simple note : une fiche comme les autres, avec le même éditeur, mais tenue hors des révisions dès sa
    /// création. « Mettre en révision » en fait une fiche à apprendre.
    /// </summary>
    /// <param name="folder">Dossier relatif à <c>fiches/</c> ; vide ou rien : la racine.</param>
    /// <param name="title">Titre.</param>
    /// <param name="template">Nom du modèle ; vide ou rien : une note vide.</param>
    public Outcome<string> CreateNote(string? folder, string title, string? template)
    {
        var present = Present.Of(time);
        var target = string.IsNullOrWhiteSpace(folder) ? null : folder;
        return host.Use(vault =>
        {
            var body = string.IsNullOrWhiteSpace(template) ? string.Empty : vault.TemplateBody(template, title, target ?? string.Empty, present.Now.Day);
            var id = vault.CreateSheet(target, title, body, present.Now);
            vault.MakeNote(id, present.Now);
            return id;
        });
    }

    /// <summary>
    /// La table des abréviations des commandes du coffre (rangée 33B) : celle de la première fiche, par titre, qui porte la
    /// ligne <see cref="CommandAbbreviations.MarkerLine"/> ; rien si aucune ne la porte. Les commandes se tapent alors en entier.
    /// </summary>
    /// <param name="cancellationToken">Annulée, la recherche rend ce qu'elle a déjà trouvé.</param>
    public Outcome<CommandAbbreviations?> Abbreviations(CancellationToken cancellationToken)
    {
        var day = Present.Of(time).Now.Day;
        return host.Use(vault =>
        {
            foreach (var hit in vault.SearchSheets("kyfrev abreviations", cancellationToken).OrderBy(hit => hit.Title, StringComparer.CurrentCulture).ThenBy(hit => hit.Id, StringComparer.Ordinal))
            {
                if (CommandAbbreviations.Read(vault.OpenSheet(hit.Id, day).Body) is { } table)
                {
                    return table;
                }
            }
            return null;
        });
    }

    /// <summary>
    /// Crée la fiche de la table des abréviations, remplie pour Cisco IOS, quand l'utilisateur le demande : une simple note à
    /// la racine des fiches, qu'il complète comme une autre ; rend son identifiant.
    /// </summary>
    public Outcome<string> CreateAbbreviations()
    {
        var present = Present.Of(time);
        return host.Use(vault =>
        {
            var id = vault.CreateSheet(null, CommandAbbreviations.SheetTitle, CommandAbbreviations.CiscoIosSheet, present.Now);
            vault.MakeNote(id, present.Now);
            return id;
        });
    }

    /// <summary>Les parties d'une fiche, pour la découper (rangée 32B) ; rien n'est écrit.</summary>
    public Outcome<IReadOnlyList<SheetSplitPart>> SplitPlan(string id) => host.Use<IReadOnlyList<SheetSplitPart>>(vault => vault.SplitPlanOf(id));

    /// <summary>
    /// Découpe une fiche : chacune des parties <paramref name="parts"/> devient une fiche du même dossier, qui garde l'étape ;
    /// l'ancien texte de la fiche reste dans ses versions. Rend les identifiants des nouvelles fiches.
    /// </summary>
    public Outcome<IReadOnlyList<string>> Split(string id, IReadOnlyCollection<int> parts)
    {
        var present = Present.Of(time);
        return host.Use<IReadOnlyList<string>>(vault => vault.SplitSheet(id, parts, present.Now));
    }

    /// <summary>
    /// Découpe une fiche en groupes de parties (rangée 48B) : chaque groupe devient une fiche, avec son titre, dans son
    /// dossier, qui garde l'étape. Rend les identifiants des nouvelles fiches.
    /// </summary>
    public Outcome<IReadOnlyList<string>> SplitInto(string id, IReadOnlyList<SheetSplitGroup> groups)
    {
        ArgumentNullException.ThrowIfNull(groups);
        var present = Present.Of(time);
        return host.Use<IReadOnlyList<string>>(vault => vault.SplitSheetInto(id, groups, present.Now));
    }

    /// <summary>Contenu d'une image d'une fiche, pour l'afficher ; seul le dossier des fiches est lisible.</summary>
    public Outcome<byte[]> ReadResource(string path) => host.Use(vault => vault.ReadResource(path));

    /// <summary>Toutes les fiches, par dossier puis par titre.</summary>
    [ZeroXCommand("liste_des_fiches")]
    public Outcome<IReadOnlyList<VaultSheet>> List() => host.Use(vault => vault.SheetList());

    /// <summary>
    /// Les fiches qui contiennent tous les mots de <paramref name="query"/> (titre, étiquettes et texte), chacune avec un
    /// extrait de son texte. Annulée, la recherche rend ce qu'elle a déjà trouvé : à qui l'a annulée de ne pas s'en servir.
    /// </summary>
    [ZeroXCommand("chercher_dans_les_fiches")]
    public Outcome<IReadOnlyList<SheetHit>> Search(string query, CancellationToken cancellationToken) => host.Use(vault => vault.SearchSheets(query, cancellationToken));

    /// <summary>Ouvre une fiche pour la lire ou la réviser.</summary>
    [ZeroXCommand("ouvrir_fiche")]
    public Outcome<OpenedSheet> Open(string id)
    {
        var day = Present.Of(time).Now.Day;
        return host.Use(vault => vault.OpenSheet(id, day));
    }

    /// <summary>Identifiant de la fiche située à <paramref name="path"/> (lien d'une fiche vers une autre).</summary>
    [ZeroXCommand("id_de_fiche")]
    public Outcome<string?> IdAt(string path) => host.Use(vault => vault.SheetIdAt(path));

    /// <summary>Les fiches qui mènent à la fiche <paramref name="id"/>, par titre, avec le texte autour de leur premier lien.</summary>
    /// <param name="id">La fiche.</param>
    /// <param name="cancellation">Annule la recherche : une demande plus récente la remplace.</param>
    /// <exception cref="OperationCanceledException">La recherche a été annulée.</exception>
    [ZeroXCommand("retroliens")]
    public Outcome<IReadOnlyList<Backlink>> Backlinks(string id, CancellationToken cancellation) => host.Use(vault => vault.Backlinks(id, cancellation));

    /// <summary>Le début de la fiche située à <paramref name="path"/>, pour l'aperçu au survol d'un lien ; rien si aucune fiche n'y est.</summary>
    [ZeroXCommand("apercu_fiche")]
    public Outcome<SheetPreview?> Preview(string path)
    {
        var day = Present.Of(time).Now.Day;
        return host.Use(vault => vault.PreviewOf(path, day));
    }

    /// <summary>Nouveau titre : l'en-tête est mis à jour et le fichier renommé, liens compris.</summary>
    [ZeroXCommand("changer_titre_fiche")]
    public Outcome<Done> ChangeTitle(string id, string title)
    {
        var now = Present.Of(time).Now;
        return host.Use(vault => vault.ChangeTitle(id, title, now));
    }

    /// <summary>Remplace les étiquettes ; rend celles réellement enregistrées (sans « # », sans doublon).</summary>
    [ZeroXCommand("modifier_etiquettes_fiche")]
    public Outcome<IReadOnlyList<string>> SetTags(string id, IReadOnlyList<string> tags)
    {
        var now = Present.Of(time).Now;
        return host.Use(vault => vault.SetTags(id, tags, now));
    }

    /// <summary>Range la fiche dans <paramref name="folder"/> (relatif à <c>fiches/</c>, vide : la racine).</summary>
    [ZeroXCommand("deplacer_fiche")]
    public Outcome<Done> Move(string id, string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        var now = Present.Of(time).Now;
        var target = folder.Trim() is { Length: > 0 } trimmed ? trimmed : null;
        return host.Use(vault => vault.MoveSheet(id, target, now));
    }

    /// <summary>« Suivre cette fiche » : un fichier <c>.md</c> sans identifiant entre en révision (J0) ; rend son identifiant.</summary>
    [ZeroXCommand("suivre_fichier")]
    public Outcome<string> Track(string path)
    {
        var now = Present.Of(time).Now;
        return host.Use(vault => vault.TrackFile(path, now));
    }

    /// <summary>
    /// Importe un dossier de notes Markdown (Obsidian…) dans <c>fiches/&lt;son nom&gt;</c> ;
    /// <paramref name="track"/> : les fiches commencent leur cycle aujourd'hui.
    /// </summary>
    [ZeroXCommand("importer_dossier")]
    public Outcome<ImportReport> Import(string source, bool track)
    {
        ArgumentNullException.ThrowIfNull(source);
        var now = Present.Of(time).Now;
        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(source)) is { Length: > 0 } last ? last : "Import";
        var outcome = host.Use(vault => vault.ImportFolder(source, name, track, now));
        if (outcome.Succeeded)
        {
            var report = outcome.Value;
            LogImported(logger, report.Sheets, report.Tracked, report.Resources, report.Ignored.Count);
        }
        return outcome;
    }

    /// <summary>
    /// « Ajouter au coffre… » (rangée 35C) : le fichier <paramref name="source"/>, pris hors du coffre, y entre dans
    /// <paramref name="folder"/>, avec ses images si <paramref name="withImages"/>, en fiche de révision (ce jour vaut J0) ou en
    /// simple note. Copié, l'original reste où il est ; déplacé (<paramref name="move"/>), c'est lui qui entre dans le coffre.
    /// </summary>
    public Outcome<OutsideFileAdded> AddOutside(string source, string? folder, bool withImages, bool asNote, bool move = false)
    {
        ArgumentNullException.ThrowIfNull(source);
        var now = Present.Of(time).Now;
        var target = string.IsNullOrWhiteSpace(folder) ? null : folder;
        return host.Use(vault => vault.AddOutsideFile(source, target, withImages, asNote, move, now));
    }

    /// <summary>Partage : le fichier créé dans <paramref name="folder"/>, choisi par l'utilisateur hors du coffre ; rend son chemin.</summary>
    [ZeroXCommand("partager_fiche")]
    public Outcome<string> Share(string id, ShareFormat format, string folder, string? content)
    {
        ArgumentNullException.ThrowIfNull(folder);
        return Path.IsPathFullyQualified(folder)
            ? host.Use(vault => vault.ShareSheet(id, format, folder, content))
            : Outcome.Refused<string>("Choisissez un dossier où enregistrer la fiche.");
    }

    /// <summary>Partage en PDF : le document, préparé par l'interface, écrit dans <paramref name="folder"/>, hors du coffre ; rend son chemin.</summary>
    public Outcome<string> SharePdf(string id, string folder, ReadOnlyMemory<byte> pdf)
    {
        ArgumentNullException.ThrowIfNull(folder);
        return Path.IsPathFullyQualified(folder)
            ? host.Use(vault => vault.ShareSheetAsPdf(id, folder, pdf))
            : Outcome.Refused<string>("Choisissez un dossier où enregistrer la fiche.");
    }

    /// <summary>Une page préparée pour le partage, ses images du coffre intégrées : pour l'imprimer ou la copier.</summary>
    public Outcome<string> EmbedSharedImages(string page) => host.Use(vault => vault.EmbedSharedImages(page));

    [LoggerMessage(Level = LogLevel.Information, Message = "Dossier importé : {Sheets} fiche(s), {Tracked} suivie(s), {Resources} ressource(s), {Ignored} élément(s) ignoré(s).")]
    private static partial void LogImported(ILogger logger, int sheets, int tracked, int resources, int ignored);
}
