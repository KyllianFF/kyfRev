using KyfRev.Application.Model;
using KyfRev.Application.UseCases;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// Découper et ranger la fiche d'une page (rangée 48B), par les cas d'usage du coffre : c'est le découpage de « Qui
/// résistent », avec un titre et un dossier par fiche créée.
/// </summary>
internal static class AssistantSplitting
{
    /// <summary>Ce qu'il faut au volet pour découper la fiche de cette page.</summary>
    public static AssistantSplitTarget Target(Func<SheetPageViewModel?> page, SheetUseCases sheets, FolderUseCases folders) =>
        new(() => SourceAsync(page(), sheets, folders), (groups, folder) => ApplyAsync(page(), sheets, groups, folder));

    /// <summary>Enregistre la fiche en cours d'écriture, puis lit dans le coffre ses parties, son dossier et les dossiers.</summary>
    private static async Task<AssistantSplitSource?> SourceAsync(SheetPageViewModel? page, SheetUseCases sheets, FolderUseCases folders)
    {
        if (page?.Editor is not { } editor)
        {
            return null;
        }
        await editor.SaveAsync().ConfigureAwait(true);
        var id = page.SheetId;
        return await Task.Run(() =>
        {
            var (opened, plan, names) = (sheets.Open(id), sheets.SplitPlan(id), folders.Folders());
            if (!opened.Succeeded || !plan.Succeeded || !names.Succeeded)
            {
                return null;
            }
            var segments = opened.Value.Path.Split('/');
            return new AssistantSplitSource(plan.Value, string.Join('/', segments.Skip(1).SkipLast(1)), names.Value);
        }).ConfigureAwait(true);
    }

    /// <summary>
    /// Découpe et range : la page quitte l'écriture (son texte est enregistré), le coffre crée les fiches et déplace celle
    /// qui reste, puis la page se relit et dit ce qui a été fait. Rend l'erreur, ou rien.
    /// </summary>
    private static async Task<string?> ApplyAsync(SheetPageViewModel? page, SheetUseCases sheets, IReadOnlyList<SheetSplitGroup> groups, string? folder)
    {
        if (page is null)
        {
            return AssistantText.NotRead;
        }
        if (page.IsWriting)
        {
            await page.ToggleWritingCommand.ExecuteAsync(null).ConfigureAwait(true);
        }
        var id = page.SheetId;
        var error = page.IsWriting
            ? AssistantText.NotRead
            : await Task.Run(() =>
            {
                if (groups.Count > 0 && sheets.SplitInto(id, groups) is { Succeeded: false } split)
                {
                    return split.Error;
                }
                return folder is not null && sheets.Move(id, folder) is { Succeeded: false } moved ? moved.Error : null;
            }).ConfigureAwait(true);
        await page.LoadCommand.ExecuteAsync(null).ConfigureAwait(true);
        if (error is not null)
        {
            page.ShowProblem(error);
            return error;
        }
        page.ShowDone(AssistantText.SplitDone(groups.Count, folder));
        return null;
    }
}
