using System.IO;
using System.Security.Cryptography;
using System.Text;
using KyfRev.Application.Model;
using KyfRev.Application.UseCases;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>
/// La mise en page rangée dans le coffre (rangée 36E). À l'ouverture d'un coffre, celle de toutes ses fiches devient celle
/// que lisent les vues. La première fois, sur chaque poste et pour chaque coffre, ce que le poste retenait jusque-là y est
/// versé : la mise en page de toutes les fiches dans le coffre s'il n'en a pas, et celle de chaque fiche en tête de la fiche
/// si elle n'en porte pas. En cas de désaccord, le coffre et la fiche gagnent, sans question.
/// </summary>
public static class VaultPageLayouts
{
    /// <summary>Le début du nom sous lequel ce poste retient qu'il a versé ses mises en page dans un coffre.</summary>
    public const string Mark = "mise-en-page-coffre-";

    /// <summary>
    /// Lit la mise en page du coffre ouvert, et y verse une fois celles de ce poste ; rend ce qu'il faut en dire, ou rien
    /// s'il n'y avait rien à verser. Un coffre en lecture seule, ou une fiche qui refuse d'être écrite, garde ce qui restait
    /// à verser pour une prochaine ouverture.
    /// </summary>
    public static string? Open(string root, MachineSettings machine, SettingsUseCases settings, SheetUseCases sheets, EditingUseCases editing, FirstUse memory)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(sheets);
        ArgumentNullException.ThrowIfNull(editing);
        ArgumentNullException.ThrowIfNull(memory);
        if (settings.Get() is not { Succeeded: true } read)
        {
            machine.SetVaultPage(null);
            return null;
        }
        machine.SetVaultPage(read.Value.Page);
        var mark = Mark + Fingerprint(root);
        if (memory.Has(mark))
        {
            return null;
        }
        var common = false;
        var complete = true;
        var local = machine.Current.Page;
        if (local.IsPaged && !read.Value.Page.IsPaged)
        {
            if (settings.Update(preferences => preferences with { Page = local }) is { Succeeded: true })
            {
                machine.SetVaultPage(local);
                common = true;
            }
            else
            {
                complete = false;
            }
        }
        var moved = 0;
        var present = sheets.List() is { Succeeded: true } listed ? listed.Value.Select(sheet => sheet.Id).ToHashSet(StringComparer.Ordinal) : [];
        foreach (var (id, layout) in machine.Current.SheetPages.Items.Where(entry => present.Contains(entry.Key)).ToList())
        {
            if (sheets.Open(id) is not { Succeeded: true } sheet)
            {
                complete = false;
                continue;
            }
            // La fiche qui porte déjà la sienne (écrite par un autre poste) l'emporte : celle de ce poste s'oublie.
            if (SheetPageLine.Read(sheet.Value.Body) is null)
            {
                var written = editing.WritePage(id, layout);
                if (!written.Succeeded)
                {
                    complete = false;
                    continue;
                }
                moved += written.Value ? 1 : 0;
            }
            machine.Update(preferences => preferences with { SheetPages = preferences.SheetPages.With(id, null) });
        }
        if (complete)
        {
            memory.Remember(mark);
        }
        return moved > 0 || common ? NewSettingsText.LayoutsMoved(moved, common) : null;
    }

    /// <summary>Le coffre, nommé sans son chemin : un chemin peut contenir le séparateur de ce que retient le poste.</summary>
    private static string Fingerprint(string root) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)).ToUpperInvariant())))[..16];
}
