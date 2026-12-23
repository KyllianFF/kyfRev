using KyfRev.Application.Model;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// Ce que kyfRev dit des textes de fiches gardés à part (rangée 60, lot 3) : la ligne d'Aujourd'hui, et l'avis à l'ouverture du
/// coffre. Le nom d'une fiche y est celui des messages de la fermeture : sur une ligne, coupé s'il est long, isolé de la phrase.
/// </summary>
public static class KeptLines
{
    /// <summary>La fiche que nomme la ligne : d'abord celles où il faut choisir ; rien si aucun texte n'attend.</summary>
    public static KeptText? FirstOf(IReadOnlyList<KeptText> kept) => kept.FirstOrDefault(text => text.SheetChanged) ?? (kept.Count > 0 ? kept[0] : null);

    /// <summary>« « X » a un texte en attente, et la fiche a changé depuis. », ou combien attendent ; rien si aucun.</summary>
    public static string? LineOf(IReadOnlyList<KeptText> kept) => FirstOf(kept) is not { } first
        ? null
        : kept.Count switch
        {
            1 when first.SheetChanged => DashboardText.KeptChangedOf(Named(first.Title)),
            1 => DashboardText.KeptWaitingOf(Named(first.Title)),
            2 => DashboardText.KeptAndOneOf(Named(first.Title)),
            _ => DashboardText.KeptAndOthersOf(Named(first.Title), kept.Count - 1),
        };

    /// <summary>
    /// L'avis de l'ouverture : ce qui est maintenant enregistré, puis ce qui demande un choix ; rien sinon. Une fiche encore tenue
    /// n'a rien à demander : la ligne d'Aujourd'hui suffit.
    /// </summary>
    public static string? NoticeOf(KeptReturn back)
    {
        var saved = back.Saved.Count switch
        {
            0 => null,
            1 => DashboardText.KeptSavedOf(Named(back.Saved[0])),
            2 => DashboardText.KeptSavedAndOneOf(Named(back.Saved[0])),
            _ => DashboardText.KeptSavedAndOthersOf(Named(back.Saved[0]), back.Saved.Count - 1),
        };
        var toChoose = LineOf([.. back.ToChoose.Where(text => text.SheetChanged)]);
        return saved is null ? toChoose : toChoose is null ? saved : $"{saved} {toChoose}";
    }

    private static string Named(string title) => ClosingText.Isolated(UnsavedText.Name(title));
}
