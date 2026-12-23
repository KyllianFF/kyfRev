namespace KyfRev.Application.Model;

/// <summary>La sorte d'une conversion du coffre, qui dit ce que son dossier temporaire contient (rangée 61).</summary>
public enum ConversionKind
{
    /// <summary>Un chiffrement : le dossier temporaire contient un coffre chiffré inachevé.</summary>
    Encryption,

    /// <summary>Un déchiffrement : le dossier temporaire contient une partie du coffre en clair.</summary>
    Decryption,

    /// <summary>Un renouvellement des clés : le dossier temporaire contient un coffre chiffré inachevé.</summary>
    Renewal,
}

/// <summary>
/// Le dossier temporaire d'une conversion, noté sur ce poste dès sa création, avant tout fichier : coupée net, la conversion
/// le laisse, et kyfRev le signale au lancement suivant (rangée 61).
/// </summary>
/// <param name="Folder">Le chemin complet exact du dossier temporaire, liens résolus.</param>
/// <param name="Destination">La destination de la conversion, dans le même dossier parent.</param>
/// <param name="Kind">La sorte de conversion.</param>
/// <param name="NotedAt">Quand il a été noté : l'ordre des signalements, du plus ancien au plus récent.</param>
public sealed record ConversionLeftover(string Folder, string Destination, ConversionKind Kind, DateTimeOffset NotedAt)
{
    /// <summary>
    /// Le nom du poste qui l'a noté : une copie portable emporte ses réglages d'un poste à l'autre, et seul ce poste-là le
    /// vérifie et le signale. Par défaut, ce poste.
    /// </summary>
    public string Machine { get; init; } = Environment.MachineName;

    /// <summary>
    /// L'identifiant du dossier, lu à sa création : un autre dossier qui porterait son nom n'est ni signalé, ni effacé. Rien si
    /// le volume n'en donne pas (FAT32, exFAT), ou si la note a été écrite avant lui : le chemin et le nom le désignent seuls.
    /// </summary>
    public FolderIdentity? Identity { get; init; }

    /// <summary>Le nom du dossier, sans son chemin : ce que la bande montre.</summary>
    public string Name => Path.GetFileName(Path.TrimEndingDirectorySeparator(Folder));

    /// <summary>Vrai s'il a été noté sur ce poste-ci, sans tenir compte de la casse du nom du poste.</summary>
    public bool IsOnThisMachine => string.Equals(Machine, Environment.MachineName, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Les dossiers temporaires de conversion notés sur ce poste, du plus ancien au plus récent, comparés par leur contenu : deux
/// listes de même contenu sont égales, pour que les préférences qui les portent se comparent toujours par leur valeur. Un
/// dossier n'y figure qu'une fois, sans tenir compte de la casse (sous Windows, « Coffre » et « coffre » sont le même
/// dossier). Au-delà de <see cref="Maximum"/> dossiers, les plus anciens laissent la place aux nouveaux.
/// </summary>
public sealed class ConversionLeftovers : IEquatable<ConversionLeftovers>
{
    /// <summary>Le nombre de dossiers retenus au plus.</summary>
    public const int Maximum = 100;

    private readonly ConversionLeftover[] _items;

    private ConversionLeftovers(ConversionLeftover[] items)
    {
        _items = items;
        Items = Array.AsReadOnly(items);
    }

    /// <summary>Aucun dossier.</summary>
    public static ConversionLeftovers None { get; } = new([]);

    /// <summary>Les dossiers notés, du plus ancien au plus récent, en lecture seule.</summary>
    public IReadOnlyList<ConversionLeftover> Items { get; }

    /// <summary>
    /// Les dossiers <paramref name="leftovers"/>, rangés du plus ancien au plus récent (puis par chemin, sans la casse) : un
    /// dossier déjà vu, sans tenir compte de la casse, n'est pas retenu ; au-delà de <see cref="Maximum"/>, les plus récents
    /// seulement.
    /// </summary>
    public static ConversionLeftovers Of(IEnumerable<ConversionLeftover> leftovers)
    {
        ArgumentNullException.ThrowIfNull(leftovers);
        var items = leftovers
            .OrderBy(leftover => leftover.NotedAt)
            .ThenBy(leftover => leftover.Folder, StringComparer.OrdinalIgnoreCase)
            .DistinctBy(leftover => leftover.Folder, StringComparer.OrdinalIgnoreCase)
            .TakeLast(Maximum)
            .ToArray();
        return items.Length == 0 ? None : new ConversionLeftovers(items);
    }

    /// <summary>Vrai si le dossier <paramref name="folder"/> est noté, sans tenir compte de la casse.</summary>
    public bool Contains(string folder) => _items.Any(leftover => string.Equals(leftover.Folder, folder, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Note un dossier, à sa place dans l'ordre ; noté déjà sous le même chemin, il prend la place de l'ancienne note. La liste
    /// pleine (<see cref="Maximum"/>), le plus ancien des autres est oublié pour lui faire place : un nouveau est toujours
    /// retenu.
    /// </summary>
    public ConversionLeftovers With(ConversionLeftover leftover)
    {
        ArgumentNullException.ThrowIfNull(leftover);
        var others = _items.Where(item => !string.Equals(item.Folder, leftover.Folder, StringComparison.OrdinalIgnoreCase)).ToArray();
        return Of([.. others.Skip(others.Length - (Maximum - 1)), leftover]);
    }

    /// <summary>Oublie le dossier <paramref name="folder"/>, sans tenir compte de la casse ; rien ne change s'il n'est pas noté.</summary>
    public ConversionLeftovers Without(string folder) =>
        Contains(folder) ? Of(_items.Where(leftover => !string.Equals(leftover.Folder, folder, StringComparison.OrdinalIgnoreCase))) : this;

    /// <inheritdoc/>
    public bool Equals(ConversionLeftovers? other) => other is not null && _items.SequenceEqual(other._items);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as ConversionLeftovers);

    /// <inheritdoc/>
    public override int GetHashCode() => _items.Aggregate(_items.Length, HashCode.Combine);
}
