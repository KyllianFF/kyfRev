namespace KyfRev.Application.Model;

/// <summary>La vue qui s'ouvre avec kyfRev (rangée 36C).</summary>
public enum StartView
{
    /// <summary>Aujourd'hui : la vue d'arrivée, comme avant ce réglage.</summary>
    Today,

    /// <summary>Le Carnet des fiches.</summary>
    Sheets,

    /// <summary>La dernière vue ouverte du menu, là où l'on s'était arrêté.</summary>
    Last,
}

/// <summary>Le mode dans lequel s'ouvre une fiche choisie dans le Carnet, Aujourd'hui ou la recherche (rangée 36C).</summary>
public enum SheetOpening
{
    /// <summary>Lire : comme avant ce réglage.</summary>
    Read,

    /// <summary>Réviser si elle est due, sinon Lire.</summary>
    ReviseIfDue,

    /// <summary>Écrire.</summary>
    Write,

    /// <summary>Le mode quitté en dernier, fiche par fiche ; Lire pour une fiche jamais ouverte.</summary>
    Last,
}

/// <summary>Les langues du correcteur d'orthographe, en écriture.</summary>
public enum SpellingLanguages
{
    /// <summary>Le français seul : comme avant ce réglage.</summary>
    French,

    /// <summary>Le français et l'anglais : un mot juste dans l'une d'elles n'est pas souligné.</summary>
    FrenchAndEnglish,

    /// <summary>L'anglais seul.</summary>
    English,
}

/// <summary>Le recto verso proposé d'abord par la fenêtre « Imprimer ».</summary>
public enum PrintDuplex
{
    /// <summary>Recto seul.</summary>
    None,

    /// <summary>Recto verso, retourné sur le bord long.</summary>
    LongEdge,

    /// <summary>Recto verso, retourné sur le bord court.</summary>
    ShortEdge,
}

/// <summary>Les marges proposées d'abord par la fenêtre « Imprimer ».</summary>
public enum PrintMarginChoice
{
    /// <summary>Celles de la mise en page de la fiche.</summary>
    Sheet,

    /// <summary>Étroites : 1,27 cm.</summary>
    Narrow,

    /// <summary>Normales : 2 cm.</summary>
    Normal,

    /// <summary>Larges : 3 cm.</summary>
    Wide,
}

/// <summary>
/// Ce que la fenêtre « Imprimer » (Ctrl+P) propose d'abord ; on peut toujours changer d'avis dedans. Un réglage de
/// l'ordinateur.
/// </summary>
/// <param name="Duplex">Le recto verso.</param>
/// <param name="Numbers">Les numéros de page en bas de chaque feuille.</param>
/// <param name="Margins">Les marges.</param>
/// <param name="Endless">Le papier sur lequel s'imprime une fiche restée en feuille sans fin, coupée en feuilles.</param>
public sealed record PrintDefaults(PrintDuplex Duplex = PrintDuplex.None, bool Numbers = true, PrintMarginChoice Margins = PrintMarginChoice.Sheet, PageFormat Endless = PageFormat.A4)
{
    /// <summary>Ce que la fenêtre proposait avant ce réglage : recto seul, numéros, marges de la fiche, A4.</summary>
    public static PrintDefaults Default { get; } = new();
}

/// <summary>
/// Des valeurs retenues par nom (une fiche, un coffre), comparées par leur contenu : deux listes de même contenu sont égales,
/// pour que les préférences qui les portent se comparent toujours par leur valeur. Au-delà de <see cref="Maximum"/> entrées,
/// une nouvelle n'est plus retenue.
/// </summary>
public sealed class NamedValues : IEquatable<NamedValues>
{
    /// <summary>Le nombre d'entrées retenues au plus.</summary>
    public const int Maximum = 2000;

    private readonly SortedDictionary<string, string> _values;

    private NamedValues(SortedDictionary<string, string> values)
    {
        _values = values;
    }

    /// <summary>Aucune valeur.</summary>
    public static NamedValues None { get; } = new(new SortedDictionary<string, string>(StringComparer.Ordinal));

    /// <summary>Les entrées, dans l'ordre de leurs noms.</summary>
    public IReadOnlyCollection<KeyValuePair<string, string>> Items => _values;

    /// <summary>La valeur retenue sous ce nom ; rien s'il n'y en a pas.</summary>
    public string? Of(string name) => _values.GetValueOrDefault(name);

    /// <summary>Retient une valeur sous ce nom ; sans valeur (ou vide), le nom est oublié.</summary>
    public NamedValues With(string name, string? value)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (string.IsNullOrEmpty(value) ? !_values.ContainsKey(name) : _values.GetValueOrDefault(name) == value)
        {
            return this;
        }
        var values = new SortedDictionary<string, string>(_values, StringComparer.Ordinal);
        if (string.IsNullOrEmpty(value))
        {
            values.Remove(name);
        }
        else if (values.ContainsKey(name) || values.Count < Maximum)
        {
            values[name] = value;
        }
        return new NamedValues(values);
    }

    /// <inheritdoc/>
    public bool Equals(NamedValues? other) => other is not null && _values.SequenceEqual(other._values);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as NamedValues);

    /// <inheritdoc/>
    public override int GetHashCode() => _values.Aggregate(_values.Count, (hash, pair) => HashCode.Combine(hash, pair.Key, pair.Value));
}
