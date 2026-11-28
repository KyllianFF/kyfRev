using System.Globalization;
using System.Text.RegularExpressions;

namespace KyfRev.Application.Model;

/// <summary>
/// La mise en page propre à une fiche, écrite dans la fiche elle-même, en première ligne de son texte, comme un commentaire
/// que les autres outils Markdown n'affichent pas : <c>&lt;!-- kyfrev page A5 paysage marges=1,27 --&gt;</c> (rangée 36E).
/// Une ligne vide la sépare de la suite, pour qu'elle reste seule dans son paragraphe. Une fiche sans cette ligne suit la
/// mise en page de toutes les fiches, rangée dans le coffre.
/// </summary>
public static partial class SheetPageLine
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>La ligne qui écrit cette mise en page : « &lt;!-- kyfrev page A4 portrait marges=2 --&gt; ».</summary>
    public static string Of(PageLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return layout.IsPaged
            ? string.Create(French, $"<!-- kyfrev page {layout.Format} {(layout.Landscape ? "paysage" : "portrait")} marges={layout.EffectiveMarginCm:0.##} -->")
            : "<!-- kyfrev page sans-fin -->";
    }

    /// <summary>La mise en page que dit une ligne ; rien si ce n'est pas une ligne de mise en page.</summary>
    public static PageLayout? Parse(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var match = Line().Match(line);
        if (!match.Success)
        {
            return null;
        }
        var words = match.Groups["mots"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var format = PageFormat.Endless;
        var landscape = false;
        var margin = PageLayout.NormalMargin;
        foreach (var word in words)
        {
            if (word.Equals("sans-fin", StringComparison.OrdinalIgnoreCase))
            {
                format = PageFormat.Endless;
            }
            else if (Enum.TryParse<PageFormat>(word, ignoreCase: true, out var read) && Enum.IsDefined(read) && word.Length == 2)
            {
                format = read;
            }
            else if (word.Equals("paysage", StringComparison.OrdinalIgnoreCase))
            {
                landscape = true;
            }
            else if (word.StartsWith("marges=", StringComparison.OrdinalIgnoreCase)
                && double.TryParse(word["marges=".Length..].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var cm) && double.IsFinite(cm) && cm > 0)
            {
                margin = cm;
            }
        }
        var layout = new PageLayout(format, landscape, margin);
        return layout with { MarginCm = layout.EffectiveMarginCm };
    }

    /// <summary>La mise en page écrite en première ligne de ce texte ; rien s'il n'en porte pas.</summary>
    public static PageLayout? Read(string body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var end = body.IndexOf('\n', StringComparison.Ordinal);
        return Parse((end < 0 ? body : body[..end]).TrimEnd('\r'));
    }

    /// <summary>Le texte sans sa ligne de mise en page, ni la ligne vide qui la suit ; le même texte s'il n'en a pas.</summary>
    public static string Without(string body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (Read(body) is null)
        {
            return body;
        }
        var rest = body.IndexOf('\n', StringComparison.Ordinal) is var end and >= 0 ? body[(end + 1)..] : string.Empty;
        // La ligne vide qui la séparait de la suite part avec elle.
        return rest.StartsWith("\r\n", StringComparison.Ordinal) ? rest[2..] : rest.StartsWith('\n') ? rest[1..] : rest;
    }

    /// <summary>
    /// Le texte avec cette mise en page en première ligne, à la place de celle qu'il avait ; sans mise en page, le texte sans
    /// la sienne. Les fins de ligne suivent celles du texte.
    /// </summary>
    public static string With(string body, PageLayout? layout)
    {
        ArgumentNullException.ThrowIfNull(body);
        var rest = Without(body);
        if (layout is null)
        {
            return rest;
        }
        var newline = body.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        return Of(layout) + newline + newline + rest;
    }

    [GeneratedRegex(@"^\s{0,3}<!--\s*kyfrev page(?<mots>(?:\s+[^\s>]+)*?)\s*-->\s*$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Line();
}
