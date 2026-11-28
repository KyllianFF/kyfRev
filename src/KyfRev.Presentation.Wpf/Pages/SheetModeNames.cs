namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Les noms sous lesquels le mode d'une fiche se retient sur ce poste : « lire », « reviser », « ecrire ».</summary>
internal static class SheetModeNames
{
    /// <summary>Le nom d'un mode ; rien pour une fiche qui n'est pas ouverte.</summary>
    public static string? Name(SheetMode mode) => mode switch
    {
        SheetMode.Read => "lire",
        SheetMode.Revise => "reviser",
        SheetMode.Write => "ecrire",
        _ => null,
    };

    /// <summary>Le mode que dit un nom ; tout autre texte, et rien, donnent la lecture.</summary>
    public static SheetMode Parse(string? name) => name switch
    {
        "reviser" => SheetMode.Revise,
        "ecrire" => SheetMode.Write,
        _ => SheetMode.Read,
    };
}
