using System.Text.Json;
using KyfRev.Application.Text;

namespace KyfRev.Application.Model;

/// <summary>Les familles de propositions de l'assistant sur une fiche (rangée 47A).</summary>
public enum AssistantProposalKind
{
    /// <summary>Un passage à écrire autrement.</summary>
    Rewrite,

    /// <summary>Un passage à masquer en révision.</summary>
    Mask,

    /// <summary>Un mot à définir, dans le lexique de la fiche.</summary>
    Define,

    /// <summary>Un manque ou une erreur : un texte à ajouter après un passage.</summary>
    Gap,
}

/// <summary>Une proposition de l'assistant : rien n'est écrit tant que la personne ne l'a pas acceptée.</summary>
/// <param name="Kind">Sa famille.</param>
/// <param name="Excerpt">L'extrait exact de la fiche : le passage visé, ou le mot à définir.</param>
/// <param name="Text">Le texte proposé : le remplacement, la définition, ou l'ajout.</param>
/// <param name="Reason">Pourquoi, en une phrase.</param>
public sealed record AssistantProposal(AssistantProposalKind Kind, string Excerpt, string Text, string Reason);

/// <summary>
/// Les propositions sur une fiche entière : la demande faite à l'assistant, la lecture de sa réponse, et ce que donne une
/// proposition acceptée. La réponse est une donnée : tout ce qui ne vise pas un extrait exact de la fiche est écarté.
/// </summary>
public static partial class AssistantProposals
{
    /// <summary>Au plus ce nombre de propositions est gardé.</summary>
    public const int Maximum = 8;

    /// <summary>Au-delà de cette longueur, une fiche n'est pas envoyée entière.</summary>
    public const int MaximumSheetLength = 60_000;

    /// <summary>La forme de la réponse attendue.</summary>
    public const string Schema =
        """{"type":"object","properties":{"propositions":{"type":"array","maxItems":8,"items":{"type":"object","properties":{"famille":{"type":"string","enum":["reformulation","masquer","definir","manque"]},"extrait":{"type":"string"},"propose":{"type":"string"},"raison":{"type":"string"}},"required":["famille","extrait","propose","raison"],"additionalProperties":false}}},"required":["propositions"],"additionalProperties":false}""";

    /// <summary>Ce qui dit à l'assistant comment remplir la réponse : ajouté aux consignes, que la personne ne récrit pas.</summary>
    internal const string Format =
        "Forme de la réponse, pour chaque proposition :\n"
        + "- « extrait » est copié de la fiche caractère pour caractère, mise en forme comprise, et assez long pour n'y figurer qu'une fois ;\n"
        + "- famille « reformulation » : « propose » remplace l'extrait ;\n"
        + "- famille « masquer » : « propose » est l'extrait, inchangé, avec **…** (le gras) autour de ce qu'il faut retrouver de mémoire ;\n"
        + "- famille « definir » : « extrait » est le mot ou l'expression tel qu'il est écrit dans la fiche, « propose » sa définition en une phrase ;\n"
        + "- famille « manque » : « extrait » est le passage après lequel ajouter, « propose » le texte à ajouter ;\n"
        + "- « raison » tient en une phrase.";

    private const int MaximumReason = 300;
    private const int MaximumTerm = 80;

    /// <summary>La demande pour cette fiche, avec les textes en vigueur sur ce poste.</summary>
    public static AssistantRequest Request(NamedValues custom, string title, string markdown)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(markdown);
        return new AssistantRequest(
            AssistantContexts.Instructions(custom, AssistantContextKind.Sheet) + "\n\n" + Format,
            "Titre de la fiche : " + title + "\n\n<fiche>\n" + markdown + "\n</fiche>",
            Schema);
    }

    /// <summary>
    /// Les propositions lues dans la réponse, pour ce texte de fiche : au plus <see cref="Maximum"/>, chacune sur un extrait
    /// qui s'y trouve vraiment. Rien : la réponse n'a pas la forme attendue.
    /// </summary>
    public static IReadOnlyList<AssistantProposal>? Read(string answer, string markdown)
    {
        ArgumentNullException.ThrowIfNull(answer);
        ArgumentNullException.ThrowIfNull(markdown);
        try
        {
            using var document = JsonDocument.Parse(answer);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("propositions", out var entries)
                || entries.ValueKind != JsonValueKind.Array)
            {
                return null;
            }
            var kept = new List<AssistantProposal>();
            foreach (var entry in entries.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object))
            {
                if (kept.Count < Maximum && Proposal(entry, markdown) is { } proposal && !kept.Exists(other => other.Kind == proposal.Kind && other.Excerpt == proposal.Excerpt))
                {
                    kept.Add(proposal);
                }
            }
            return kept;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Le texte de la fiche une fois la proposition acceptée ; rien si son extrait n'y est plus (la fiche a changé depuis).
    /// Un mot à définir va dans la section « Lexique » de la fiche.
    /// </summary>
    public static string? Apply(string markdown, AssistantProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        ArgumentNullException.ThrowIfNull(proposal);
        var start = proposal.Excerpt.Length == 0 ? -1 : markdown.IndexOf(proposal.Excerpt, StringComparison.Ordinal);
        if (start < 0)
        {
            return null;
        }
        return proposal.Kind == AssistantProposalKind.Define
            ? Lexicon.Insert(markdown, proposal.Excerpt, proposal.Text).Body
            : string.Concat(markdown.AsSpan(0, start), Replacement(proposal), markdown.AsSpan(start + proposal.Excerpt.Length));
    }

    /// <summary>Ce qui prend la place de l'extrait : le texte proposé, ou l'extrait suivi de l'ajout.</summary>
    public static string Replacement(AssistantProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        return proposal.Kind == AssistantProposalKind.Gap ? proposal.Excerpt + "\n\n" + proposal.Text : proposal.Text;
    }

    private static AssistantProposal? Proposal(JsonElement entry, string markdown)
    {
        var excerpt = Text(entry, "extrait");
        var text = Text(entry, "propose").Trim('\n');
        var reason = Text(entry, "raison").ReplaceLineEndings(" ").Trim();
        AssistantProposalKind? kind = Text(entry, "famille") switch
        {
            "reformulation" => AssistantProposalKind.Rewrite,
            "masquer" => AssistantProposalKind.Mask,
            "definir" => AssistantProposalKind.Define,
            "manque" => AssistantProposalKind.Gap,
            _ => null,
        };
        if (kind == AssistantProposalKind.Define)
        {
            excerpt = excerpt.Trim();
        }
        if (!excerpt.Contains("==", StringComparison.Ordinal))
        {
            // kyfRev ne masque que le gras : un « ==…== » venu de l'assistant s'écrirait tel quel dans la fiche.
            text = Highlighted().Replace(text, "**$1**");
        }
        if (kind is not { } family || excerpt.Trim().Length == 0 || text.Trim().Length == 0 || !markdown.Contains(excerpt, StringComparison.Ordinal))
        {
            return null;
        }
        if (family == AssistantProposalKind.Define)
        {
            if (excerpt.Length > MaximumTerm || excerpt.Contains('\n', StringComparison.Ordinal))
            {
                return null;
            }
        }
        else if (family != AssistantProposalKind.Gap && text == excerpt)
        {
            return null;
        }
        // Un « masquage » qui change aussi les mots est une reformulation : la carte le dit.
        if (family == AssistantProposalKind.Mask && Unmarked(text) != Unmarked(excerpt))
        {
            family = AssistantProposalKind.Rewrite;
        }
        return new AssistantProposal(family, excerpt, text, reason.Length > MaximumReason ? reason[..MaximumReason] : reason);
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"==(?=\S)(.+?)(?<=\S)==", System.Text.RegularExpressions.RegexOptions.CultureInvariant, 1000)]
    private static partial System.Text.RegularExpressions.Regex Highlighted();

    private static string Unmarked(string text) => text.Replace("==", string.Empty, StringComparison.Ordinal).Replace("**", string.Empty, StringComparison.Ordinal);

    private static string Text(JsonElement entry, string name) =>
        entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? (value.GetString() ?? string.Empty).ReplaceLineEndings("\n") : string.Empty;
}
