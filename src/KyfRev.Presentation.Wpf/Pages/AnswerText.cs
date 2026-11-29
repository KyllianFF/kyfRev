using System.Globalization;
using KyfRev.Domain.Answers;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Les textes de la réponse tapée en révision (rangées 33A à 33C) : ce qui s'affiche et ce que dit le lecteur d'écran.</summary>
public static class AnswerText
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>Ce que dit la barre des trous quand un champ est ouvert.</summary>
    public const string TypingHint = "Tapez dans le trou, puis Entrée. Entrée seule l'affiche, comme avant.";

    /// <summary>Ce que dit le champ d'une carte (définition, passage).</summary>
    public const string CardHint = "Tapez votre réponse, puis Entrée pour comparer. Entrée seule l'affiche, comme le bouton.";

    /// <summary>Le nom du champ d'un trou.</summary>
    public const string Field = "Votre réponse";

    /// <summary>Le bouton qui fait compter un écart comme retrouvé.</summary>
    public const string Accept = "Je l'avais quand même";

    /// <summary>La question de la bulle posée sur un trou cliqué.</summary>
    public const string AskQuestion = "Vous le savez ?";

    /// <summary>Le bouton de la bulle qui ouvre le champ dans le trou.</summary>
    public const string AskYes = "Oui, je l'écris";

    /// <summary>Le bouton de la bulle qui affiche le trou.</summary>
    public const string AskNo = "Non, montrer";

    /// <summary>Les raccourcis de la bulle.</summary>
    public const string AskKeys = "O / N";

    /// <summary>« Trou 3 sur 9 : vous le savez ? » : ce que dit le lecteur d'écran à l'ouverture de la bulle.</summary>
    public static string AskSpoken(int hole, int count) => string.Create(French, $"Trou {hole} sur {count} : vous le savez ?");

    /// <summary>Le mode des listes à réviser dans l'ordre.</summary>
    public const string InOrderCaption = "Liste dans l'ordre : retrouvez chaque élément, celui d'avant en vue.";

    /// <summary>Le mode des commandes, avec la table du coffre.</summary>
    public const string CommandsCaption = "Mode « commandes » : comparé avec la table des abréviations du coffre.";

    /// <summary>Le mode des commandes, sans table dans le coffre.</summary>
    public const string CommandsWithoutTable = "Mode « commandes » : le coffre n'a pas de table des abréviations ; chaque commande se compare telle qu'elle est écrite.";

    /// <summary>Le bouton qui crée la table, remplie pour Cisco IOS.</summary>
    public const string CreateTable = "Créer la table (Cisco IOS)";

    /// <summary>Ce que dit la barre une fois la table créée.</summary>
    public const string TableCreated = "Table des abréviations créée : « Abréviations des commandes », une simple note du coffre à compléter.";

    /// <summary>« ✓ juste avant » : l'élément d'une liste qui précède celui qui est demandé.</summary>
    public const string JustBefore = "juste avant";

    /// <summary>« Identique », « Acceptée », « Presque », « Différent », ou, compté par l'utilisateur, « Retrouvé ».</summary>
    public static string Label(HoleAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        return answer switch
        {
            { Check: null } => "Tapé",
            { Accepted: true } => "Retrouvé",
            _ => answer.Check.Verdict switch
            {
                AnswerVerdict.Identical => "Identique",
                AnswerVerdict.Accepted => "Acceptée",
                AnswerVerdict.Almost => "Presque",
                _ => "Différent",
            },
        };
    }

    /// <summary>Le signe de la réponse, avec sa forme : ✓ retrouvé, ≈ presque, ✗ différent ; la couleur n'en dit jamais plus.</summary>
    public static string Sign(HoleAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        return answer switch
        {
            { Check: null } => "✎",
            { Accepted: true } => "✓",
            _ => answer.Check.Verdict switch
            {
                AnswerVerdict.Almost => "≈",
                AnswerVerdict.Different => "✗",
                _ => "✓",
            },
        };
    }

    /// <summary>Ce qui suit le libellé, avant la réponse tapée : « une lettre en trop. Tapé : ».</summary>
    /// <param name="answer">La réponse.</param>
    /// <param name="expected">Ce qui était masqué.</param>
    /// <returns>Le début de la phrase, la réponse est-elle à citer, la fin de la phrase.</returns>
    public static (string Before, bool QuotesTyped, string After) Detail(HoleAnswer answer, string expected)
    {
        ArgumentNullException.ThrowIfNull(answer);
        if (answer.Check is not { } check)
        {
            return ("votre réponse « ", true, " ». Comparez avec la zone affichée.");
        }
        if (answer.Accepted)
        {
            return ("compté comme retrouvé ; tapé « ", true, " ».");
        }
        return check.Verdict switch
        {
            AnswerVerdict.Identical => ("« ", true, check.DiffersInForm ? " ». Majuscules, accents et espaces ne comptent pas." : " »."),
            AnswerVerdict.Accepted => ("« ", true, $" » vaut « {expected} »."),
            AnswerVerdict.Almost when check.Letter is { } letter => ($"{Slip(letter.Slip)}. Tapé : « ", true, " »."),
            AnswerVerdict.Almost => ("tapé « ", true, $" » ; « {check.Word?.Typed} » n'est pas dans la table."),
            _ => ($"{Found(check)}tapé « ", true, $" »{WordGap(check.Word)}."),
        };
    }

    /// <summary>La phrase entière, sans les marques : ce que dit le lecteur d'écran.</summary>
    /// <param name="answer">La réponse.</param>
    /// <param name="expected">Ce qui était masqué.</param>
    public static string Spoken(HoleAnswer answer, string expected)
    {
        ArgumentNullException.ThrowIfNull(answer);
        var label = Label(answer);
        if (answer.Check is not { } check || answer.Accepted)
        {
            return $"{label}. Tapé : {answer.Typed}.";
        }
        return check.Verdict switch
        {
            AnswerVerdict.Identical => $"{label} : {answer.Typed}.",
            AnswerVerdict.Accepted => $"{label}. {answer.Typed} vaut {expected}.",
            AnswerVerdict.Almost when check.Letter is { } letter => $"{label}. {SpokenSlip(letter)}. Attendu : {expected}.",
            AnswerVerdict.Almost => $"{label}. {check.Word?.Typed} n'est pas dans la table. Attendu : {expected}.",
            _ => $"{label}. {Found(check)}Tapé : {answer.Typed}. Attendu : {expected}.",
        };
    }

    /// <summary>« 1 identique, 1 presque, 1 différent » : ce que disent les réponses tapées, pour la bande ; rien sans réponse.</summary>
    public static string? Summary(IEnumerable<HoleAnswer> answers)
    {
        ArgumentNullException.ThrowIfNull(answers);
        var counted = answers.Where(answer => answer.Check is not null).ToList();
        if (counted.Count == 0)
        {
            return null;
        }
        int Count(AnswerVerdict verdict) => counted.Count(answer => !answer.Accepted && answer.Check!.Verdict == verdict);
        var parts = new List<string>();
        Add(parts, Count(AnswerVerdict.Identical), "identique", "identiques");
        Add(parts, Count(AnswerVerdict.Accepted), "acceptée", "acceptées");
        Add(parts, Count(AnswerVerdict.Almost), "presque", "presque");
        Add(parts, Count(AnswerVerdict.Different), "différent", "différents");
        Add(parts, counted.Count(answer => answer.Accepted), "compté retrouvé", "comptés retrouvés");
        return string.Join(", ", parts);
    }

    /// <summary>« · 4 sur 7 » : où l'on en est dans une liste dans l'ordre.</summary>
    public static string ListProgress(int item, int count) => string.Create(French, $" · {item} sur {count}");

    /// <summary>« · 6 sur 7 du premier coup ; Session à revoir » : la liste finie.</summary>
    /// <param name="first">Les éléments retrouvés du premier coup.</param>
    /// <param name="count">Les éléments de la liste.</param>
    /// <param name="missed">Ceux à revoir.</param>
    public static string ListDone(int first, int count, IReadOnlyList<string> missed)
    {
        ArgumentNullException.ThrowIfNull(missed);
        var done = string.Create(French, $" · {first} sur {count} du premier coup");
        return missed.Count == 0 ? done : $"{done} ; {string.Join(", ", missed)} à revoir";
    }

    /// <summary>« Liste dans l'ordre, élément 4 sur 7. Juste avant : Réseau. » : le nom du champ d'un élément.</summary>
    public static string ListField(int item, int count, string? before) =>
        before is null
            ? string.Create(French, $"Liste dans l'ordre, élément {item} sur {count}.")
            : string.Create(French, $"Liste dans l'ordre, élément {item} sur {count}. Juste avant : {before}.");

    /// <summary>« Votre réponse pour la zone 2 de l'image ».</summary>
    public static string ZoneField(int zone) => string.Create(French, $"Votre réponse pour la zone {zone} de l'image");

    /// <summary>« Zone 2 » : le numéro de la zone, sous l'image.</summary>
    public static string Zone(int zone) => string.Create(French, $"Zone {zone}");

    private static string Slip(LetterSlip slip) => slip switch
    {
        LetterSlip.Extra => "une lettre en trop",
        LetterSlip.Missing => "une lettre en moins",
        _ => "une lettre changée",
    };

    private static string SpokenSlip(LetterGap letter) => letter.Slip switch
    {
        LetterSlip.Extra => $"Une lettre en trop : {letter.Typed}",
        LetterSlip.Missing => $"Une lettre en moins : {letter.Expected}",
        _ => $"Une lettre changée : {letter.Typed} au lieu de {letter.Expected}",
    };

    /// <summary>« 6 mots sur 8 retrouvés ; » pour une phrase d'au moins quatre mots ; rien pour une réponse courte.</summary>
    private static string Found(AnswerCheck check) =>
        check.ExpectedWords >= 4 ? string.Create(French, $"{check.FoundWords} mots sur {check.ExpectedWords} retrouvés ; ") : string.Empty;

    private static string WordGap(WordGap? gap) => gap switch
    {
        { Slip: WordSlip.Extra } => " ; un mot en trop",
        { Slip: WordSlip.Missing, Expected: { } word } => $" ; il manque « {word} »",
        _ => string.Empty,
    };

    private static void Add(List<string> parts, int count, string one, string many)
    {
        if (count > 0)
        {
            parts.Add(string.Create(French, $"{count} {(count > 1 ? many : one)}"));
        }
    }
}
