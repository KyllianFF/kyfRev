using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Application.UseCases;
using KyfRev.Modules.Schemas;
using KyfRev.Presentation.Wpf.Reading;
using KyfRev.Presentation.Wpf.Schemas;
using KyfRev.Rendering;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// Le dossier technique d'un schéma (35A), composé par l'îlot : son texte Markdown et une image par page du schéma. Le PDF passe
/// par la fenêtre « Imprimer » de l'application, sur des feuilles A4 ; la page web est celle d'une fiche partagée, un seul
/// fichier, images comprises ; le Markdown est un dossier, le texte et ses images. Hors ligne : rien n'est envoyé.
/// </summary>
public sealed partial class SchemasPageViewModel
{
    /// <summary>Les fiches qui citent un schéma, titre et texte, pour l'annexe de son dossier ; rien sans elles.</summary>
    public Func<string, IReadOnlyList<(string Title, string Body)>>? LinkedSheets { get; init; }

    /// <summary>L'horloge, pour la date d'une page web ; celle du système sauf dans les essais.</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>
    /// Les fiches qui citent le schéma <paramref name="schemaId"/> (un bloc <c>reseau</c> qui le désigne), dans l'ordre de la
    /// liste des schémas, chacune avec son titre et son texte ; une fiche illisible est sautée. Lire une fiche ne valide rien.
    /// </summary>
    public static IReadOnlyList<(string Title, string Body)> SheetsCiting(SchemaUseCases schemas, SheetUseCases sheets, string schemaId)
    {
        ArgumentNullException.ThrowIfNull(schemas);
        ArgumentNullException.ThrowIfNull(sheets);
        var summary = new[] { schemas.Schemas(), schemas.Aside() }
            .Where(list => list.Succeeded)
            .SelectMany(list => list.Value)
            .FirstOrDefault(schema => schema.Id == schemaId);
        return summary is null
            ? []
            : [.. summary.Sheets.Select(sheet => sheets.Open(sheet.Id)).Where(opened => opened.Succeeded).Select(opened => (opened.Value.Title, opened.Value.Body))];
    }

    private async Task<IReadOnlyList<LinkedSheet>> LinkedSheetsAsync(string schemaId)
    {
        if (LinkedSheets is not { } read)
        {
            return [];
        }
        var sheets = await Task.Run(() => read(schemaId)).ConfigureAwait(true);
        return [.. sheets.Select(sheet => new LinkedSheet(sheet.Title, sheet.Body))];
    }

    /// <summary>
    /// Sort le dossier : la fenêtre « Imprimer » pour le PDF, rendue une fois fermée (ce qu'il faut dire du travail parti, ou
    /// rien) ; sinon le fichier ou le dossier écrit, sans rien écraser. Un refus du coffre devient l'erreur de l'appel.
    /// </summary>
    internal Task<string?> DossierAsync(DossierRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Format switch
        {
            "pdf" => PrintDossierAsync(request),
            "web" => SaveAsync(() => _schemas.ExportDossierPage(request.Folder, request.Title, Encoding.UTF8.GetBytes(DossierPage(request))), SchemaText.DossierPageSaved),
            _ => SaveAsync(() => _schemas.ExportDossier(request.Folder, request.Title, request.Markdown, request.Images), SchemaText.DossierSaved),
        };
    }

    private static async Task<string?> SaveAsync(Func<Outcome<string>> save, Func<string, string> said)
    {
        var outcome = await Task.Run(save).ConfigureAwait(true);
        return outcome.Succeeded ? said(outcome.Value) : throw new InvalidOperationException(outcome.Error);
    }

    private Task<string?> PrintDossierAsync(DossierRequest request)
    {
        // Une fenêtre déjà ouverte pour autre chose : celle-là n'imprimera pas.
        _printing?.TrySetResult(null);
        var done = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _printing = done;
        Print.Printed = said => done.TrySetResult(said);
        Print.Open(DossierReading(request), new PageLayout(PageFormat.A4), DossierRunning(request));
        return done.Task;
    }

    /// <summary>
    /// L'en-tête et le pied du dossier imprimé : son titre et la partie en cours en haut, la date et « page 3 sur 14 » en bas ;
    /// son sommaire prend les numéros des pages, une fois le dossier mis en page.
    /// </summary>
    internal PrintRunning DossierRunning(DossierRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var date = Time.GetLocalNow().ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        return new PrintRunning(request.Title, date, parts => NumberedContents(request.Markdown, parts) is { } numbered ? DossierReading(request with { Markdown = numbered }) : null);
    }

    /// <summary>
    /// Le sommaire du dossier, avec la page où commence chaque partie : la liste « 1. Pages du schéma » devient un tableau, la
    /// partie et sa page, alignée à droite. La partie n se retrouve par son titre « n. … ». Rien sans sommaire.
    /// </summary>
    internal static string? NumberedContents(string markdown, IReadOnlyList<(string Title, int Page)> parts)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        ArgumentNullException.ThrowIfNull(parts);
        var list = ContentsList().Match(markdown).Groups["liste"];
        if (!list.Success)
        {
            return null;
        }
        var table = new StringBuilder($"| {SchemaText.DossierPart} | {SchemaText.DossierPage} |\n| --- | ---: |\n");
        foreach (Match item in ContentsItem().Matches(list.Value))
        {
            var number = item.Groups["numero"].Value;
            var page = parts.FirstOrDefault(part => part.Title.StartsWith(number + ". ", StringComparison.Ordinal)).Page;
            table.Append(CultureInfo.InvariantCulture, $"| {number}. {item.Groups["texte"].Value.TrimEnd()} | {(page > 0 ? page.ToString(CultureInfo.InvariantCulture) : string.Empty)} |\n");
        }
        return string.Concat(markdown.AsSpan(0, list.Index), table.ToString(), markdown.AsSpan(list.Index + list.Length));
    }

    [GeneratedRegex("^## Sommaire\\n\\n(?<liste>(?:\\d+\\. [^\\n]*(?:\\n|$))+)", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex ContentsList();

    [GeneratedRegex("^(?<numero>\\d+)\\. (?<texte>[^\\n]*)$", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex ContentsItem();

    /// <summary>Le dossier, prêt à lire : ses images viennent de l'appel, jamais du coffre ni du disque.</summary>
    internal static SheetReading DossierReading(DossierRequest request)
    {
        var images = request.Images.ToDictionary(image => image.Key, image => image.Value, StringComparer.Ordinal);
        var sheet = new OpenedSheet("dossier", request.Title, "dossier.md", string.Empty, [], request.Markdown, 1, "dossier", null, DateTimeOffset.UnixEpoch, null!, []);
        return SheetReading.Of(sheet, path => images.TryGetValue(path, out var png) ? Outcome.Of(png) : Outcome.Refused<byte[]>(SchemaText.Unavailable));
    }

    /// <summary>
    /// La page web du dossier : celle d'une fiche partagée, toujours claire, sans script ni adresse ; chaque image d'une page du
    /// schéma y est intégrée, les autres sont retirées.
    /// </summary>
    internal string DossierPage(DossierRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var root = SheetRenderer.Render(request.Markdown, request.Title);
        var facts = new SharedFacts(request.Title, string.Empty, DateOnly.FromDateTime(Time.GetLocalNow().DateTime));
        var images = request.Images.ToDictionary(image => image.Key, image => image.Value, StringComparer.Ordinal);
        return VaultImage().Replace(SharedSheet.Page(root, facts, SharedDrawings.None), match =>
            images.TryGetValue(System.Net.WebUtility.HtmlDecode(match.Groups[1].Value), out var png)
                ? $"src=\"data:image/png;base64,{Convert.ToBase64String(png)}\""
                : string.Empty);
    }

    [GeneratedRegex("data-coffre=\"([^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex VaultImage();
}
