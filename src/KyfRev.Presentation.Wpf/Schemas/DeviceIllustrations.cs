using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KyfRev.Presentation.Wpf.Editing;

namespace KyfRev.Presentation.Wpf.Schemas;

/// <summary>
/// Les illustrations des types d'équipement, celles du catalogue de l'éditeur : la construction de l'îlot les écrit dans
/// <c>illustrations.json</c>, un SVG par type, cadré sur le dessin. La carte d'un équipement marqué dans une fiche (34D) montre
/// la sienne ; la page cachée des dessins en fait une image, une fois par type, gardée tant que l'application tourne.
/// </summary>
internal static class DeviceIllustrations
{
    private const string Generic = "generique";

    private static readonly Lazy<FrozenDictionary<string, string>> Svgs = new(Read);

    private static readonly ConcurrentDictionary<string, ImageSource> Drawn = new(StringComparer.Ordinal);

    private static readonly ConcurrentDictionary<string, Task<ImageSource?>> Pending = new(StringComparer.Ordinal);

    /// <summary>Les types qui ont leur illustration.</summary>
    internal static IReadOnlyCollection<string> Types => Svgs.Value.Keys;

    /// <summary>Le SVG d'un type ; celui d'un équipement générique pour un type inconnu, comme dans l'éditeur.</summary>
    internal static string? SvgOf(string type) => Svgs.Value.GetValueOrDefault(type) ?? Svgs.Value.GetValueOrDefault(Generic);

    /// <summary>L'image d'un type, déjà faite ; rien tant qu'elle ne l'est pas.</summary>
    internal static ImageSource? Known(string type) => Drawn.GetValueOrDefault(type);

    /// <summary>
    /// L'image d'un type, faite par la page des dessins puis gardée ; rien si le type n'a pas d'illustration ou si le dessin
    /// échoue (la carte se montre alors sans elle, et la prochaine carte redemande). Les cartes d'une fiche se préparent
    /// ensemble : un type déjà demandé attend le même dessin.
    /// </summary>
    internal static Task<ImageSource?> ImageOfAsync(string type, IMermaidEngine engine)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(engine);
        if (Drawn.TryGetValue(type, out var known))
        {
            return Task.FromResult<ImageSource?>(known);
        }
        var drawing = Pending.GetOrAdd(type, _ => DrawAsync(type, engine));
        if (drawing.IsCompleted)
        {
            Pending.TryRemove(new KeyValuePair<string, Task<ImageSource?>>(type, drawing));
        }
        return drawing;
    }

    private static async Task<ImageSource?> DrawAsync(string type, IMermaidEngine engine)
    {
        try
        {
            return SvgOf(type) is { } svg && await engine.DrawSvgAsync(Encoding.UTF8.GetBytes(svg)).ConfigureAwait(true) is { } picture ? Decode(type, picture) : null;
        }
        finally
        {
            Pending.TryRemove(type, out _);
        }
    }

    /// <summary>L'image rendue par la page, gardée pour son type ; rien si elle ne se lit pas.</summary>
    private static BitmapFrame? Decode(string type, MermaidPicture picture)
    {
        try
        {
            using var stream = new MemoryStream(picture.Png.ToArray());
            var image = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            image.Freeze();
            Drawn[type] = image;
            return image;
        }
        catch (Exception exception) when (exception is NotSupportedException or FileFormatException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Les illustrations écrites par la construction de l'îlot, livrées avec l'application.</summary>
    private static FrozenDictionary<string, string> Read() =>
        (SchemaIsland.PageContent("/illustrations.json") is { } content ? JsonSerializer.Deserialize<Dictionary<string, string>>(content) : null)?.ToFrozenDictionary(StringComparer.Ordinal)
        ?? FrozenDictionary<string, string>.Empty;
}
