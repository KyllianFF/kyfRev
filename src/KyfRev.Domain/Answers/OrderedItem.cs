namespace KyfRev.Domain.Answers;

/// <summary>
/// Un élément d'une liste à réviser dans l'ordre (rangée 33C) : seul ce qui précède le tiret est demandé ; la suite est une
/// explication, qui s'affiche avec la réponse. « Discover — le client cherche un serveur » demande « Discover ».
/// </summary>
public static class OrderedItem
{
    private static readonly string[] Dashes = [" — ", " – ", " - "];

    /// <summary>La longueur de ce qui est demandé dans le texte d'un élément : jusqu'au premier tiret entouré d'espaces, ou tout.</summary>
    /// <param name="text">Le texte de l'élément.</param>
    public static int AskedLength(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var cut = Dashes.Select(dash => text.IndexOf(dash, StringComparison.Ordinal)).Where(at => at > 0).DefaultIfEmpty(-1).Min();
        return cut > 0 && text[..cut].Trim().Length > 0 ? cut : text.Length;
    }

    /// <summary>Ce qui est demandé dans le texte d'un élément, sans ses espaces de bord.</summary>
    /// <param name="text">Le texte de l'élément.</param>
    public static string Asked(string text) => text[..AskedLength(text)].Trim();
}
