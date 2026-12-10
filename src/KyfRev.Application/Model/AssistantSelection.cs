using System.Text.Json;

namespace KyfRev.Application.Model;

/// <summary>Ce que l'assistant fait d'un passage choisi (rangée 47B), dans l'ordre du menu.</summary>
public enum AssistantSelectionAction
{
    /// <summary>L'écrire autrement.</summary>
    Rephrase,

    /// <summary>Le dire plus simplement.</summary>
    Simplify,

    /// <summary>Le développer.</summary>
    Expand,

    /// <summary>Corriger l'orthographe, et rien d'autre.</summary>
    Correct,

    /// <summary>Mettre en gras ce qu'il faut retrouver de mémoire.</summary>
    Mask,

    /// <summary>Définir ce mot : la réponse va au lexique de la fiche.</summary>
    Define,

    /// <summary>Une demande libre.</summary>
    Free,
}

/// <summary>Le passage confié à l'assistant, et le paragraphe qui l'entoure : rien d'autre de la fiche ne part.</summary>
/// <param name="Text">Le passage : une partie du paragraphe, ou le paragraphe entier.</param>
/// <param name="Paragraph">Le paragraphe, tel qu'il est écrit dans la fiche.</param>
public sealed record AssistantPassage(string Text, string Paragraph)
{
    /// <summary>Le passage est tout le paragraphe.</summary>
    public bool IsWhole => Text == Paragraph;
}

/// <summary>
/// Les demandes sur un passage choisi : ce qui part, la lecture de la réponse, et ce qu'elle donne une fois prise. Le
/// passage se remplace dans son paragraphe, jamais ailleurs dans la fiche.
/// </summary>
public static class AssistantSelection
{
    /// <summary>Au-delà de cette longueur, un passage n'est pas envoyé : c'est le volet de la fiche entière qui sert.</summary>
    public const int MaximumLength = 8000;

    /// <summary>Une demande libre ne dépasse pas cette longueur.</summary>
    public const int MaximumFree = 500;

    /// <summary>La forme de la réponse attendue.</summary>
    public const string Schema = """{"type":"object","properties":{"texte":{"type":"string"}},"required":["texte"],"additionalProperties":false}""";

    private const int MaximumTerm = 80;

    /// <summary>Les actions, dans l'ordre du menu.</summary>
    public static IReadOnlyList<AssistantSelectionAction> All { get; } = Enum.GetValues<AssistantSelectionAction>();

    /// <summary>
    /// Le passage visé : la sélection si elle se trouve une seule fois dans son paragraphe, sinon le paragraphe entier (sans
    /// sélection, ou quand rien ne dit laquelle de ses occurrences est choisie). Rien : pas de texte à cet endroit.
    /// </summary>
    public static AssistantPassage? Of(string? selection, string? paragraph)
    {
        var around = (paragraph ?? string.Empty).ReplaceLineEndings("\n").Trim('\n');
        var chosen = (selection ?? string.Empty).ReplaceLineEndings("\n").Trim();
        if (around.Trim().Length == 0)
        {
            return null;
        }
        var first = chosen.Length == 0 ? -1 : around.IndexOf(chosen, StringComparison.Ordinal);
        var once = first >= 0 && around.IndexOf(chosen, first + 1, StringComparison.Ordinal) < 0;
        return new AssistantPassage(once ? chosen : around, around);
    }

    /// <summary>« Définir ce mot » a un sens : un à trois mots, sur une ligne.</summary>
    public static bool CanDefine(AssistantPassage passage)
    {
        ArgumentNullException.ThrowIfNull(passage);
        var term = Term(passage);
        return term.Length is > 0 and <= MaximumTerm
            && !term.Contains('\n', StringComparison.Ordinal)
            && term.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 3;
    }

    /// <summary>Le mot à définir, sans sa mise en forme.</summary>
    public static string Term(AssistantPassage passage)
    {
        ArgumentNullException.ThrowIfNull(passage);
        return passage.Text.Replace("**", string.Empty, StringComparison.Ordinal).Trim().Trim('*', '_', '`');
    }

    /// <summary>La demande : le passage, son paragraphe et l'action, avec les textes en vigueur sur ce poste.</summary>
    public static AssistantRequest Request(NamedValues custom, AssistantSelectionAction action, AssistantPassage passage, string? free = null)
    {
        ArgumentNullException.ThrowIfNull(passage);
        var asked = (free ?? string.Empty).ReplaceLineEndings(" ").Trim();
        if (asked.Length > MaximumFree)
        {
            asked = asked[..MaximumFree];
        }
        var content = "Action : " + ActionOf(action) + "\n";
        if (action == AssistantSelectionAction.Free)
        {
            content += "\n<demande>\n" + asked + "\n</demande>\n";
        }
        content += "\n<passage>\n" + passage.Text + "\n</passage>";
        if (!passage.IsWhole)
        {
            content += "\n\n<paragraphe>\n" + passage.Paragraph + "\n</paragraphe>";
        }
        return new AssistantRequest(AssistantContexts.Instructions(custom, AssistantContextKind.Selection) + "\n\n" + FormatOf(action), content, Schema);
    }

    /// <summary>Le texte rendu par l'assistant ; rien : la réponse n'a pas la forme attendue, ou elle est vide.</summary>
    public static string? Read(string answer, AssistantSelectionAction action)
    {
        ArgumentNullException.ThrowIfNull(answer);
        try
        {
            using var document = JsonDocument.Parse(answer);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("texte", out var value)
                || value.ValueKind != JsonValueKind.String)
            {
                return null;
            }
            var text = (value.GetString() ?? string.Empty).ReplaceLineEndings("\n").Trim('\n');
            if (action == AssistantSelectionAction.Define)
            {
                text = text.ReplaceLineEndings(" ").Trim();
            }
            return text.Trim().Length == 0 ? null : text;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Le paragraphe une fois le passage remplacé par ce texte.</summary>
    public static string Replaced(AssistantPassage passage, string text)
    {
        ArgumentNullException.ThrowIfNull(passage);
        ArgumentNullException.ThrowIfNull(text);
        var start = passage.Paragraph.IndexOf(passage.Text, StringComparison.Ordinal);
        return string.Concat(passage.Paragraph.AsSpan(0, start), text, passage.Paragraph.AsSpan(start + passage.Text.Length));
    }

    /// <summary>Le paragraphe suivi de ce texte, en paragraphe à part : les deux restent.</summary>
    public static string Below(AssistantPassage passage, string text)
    {
        ArgumentNullException.ThrowIfNull(passage);
        ArgumentNullException.ThrowIfNull(text);
        return passage.Paragraph + "\n\n" + text;
    }

    private static string ActionOf(AssistantSelectionAction action) => action switch
    {
        AssistantSelectionAction.Rephrase => "reformuler le passage",
        AssistantSelectionAction.Simplify => "simplifier le passage",
        AssistantSelectionAction.Expand => "développer le passage",
        AssistantSelectionAction.Correct => "corriger l'orthographe et la grammaire du passage",
        AssistantSelectionAction.Mask => "masquer l'essentiel du passage",
        AssistantSelectionAction.Define => "définir ce mot",
        _ => "la demande ci-dessous, appliquée au passage",
    };

    private static string FormatOf(AssistantSelectionAction action) => action switch
    {
        AssistantSelectionAction.Correct =>
            "Forme de la réponse : « texte » est le passage corrigé, sans autre changement de mots ni de mise en forme.",
        AssistantSelectionAction.Mask =>
            "Forme de la réponse : « texte » est le passage, inchangé, avec **…** (le gras) autour de ce qu'il faut retrouver de mémoire.",
        AssistantSelectionAction.Define =>
            "Forme de la réponse : « texte » est la définition du mot en une phrase, dans le sens qu'il a dans ce paragraphe, sans reprendre le mot en tête.",
        _ =>
            "Forme de la réponse : « texte » est ce qui remplace le passage, et seulement lui : le reste du paragraphe n'y figure pas.",
    };
}
