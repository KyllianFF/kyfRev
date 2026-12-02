using System.Globalization;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Les textes de « Sûr ou hésitant, avant de voir » (rangée 32D) : la question, le signal, le tableau et le réglage.</summary>
public static class ConfidenceText
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>La question posée avant de voir.</summary>
    public const string Question = "Avant de voir, vous êtes :";

    /// <summary>« Sûr ».</summary>
    public const string Sure = "Sûr";

    /// <summary>« Hésitant ».</summary>
    public const string Hesitant = "Hésitant";

    /// <summary>La touche de « Sûr ».</summary>
    public const string SureKey = "1";

    /// <summary>La touche de « Hésitant ».</summary>
    public const string HesitantKey = "2";

    /// <summary>« Sûr » lu au lecteur d'écran, avec sa touche.</summary>
    public const string SureName = "Sûr, touche 1";

    /// <summary>« Hésitant » lu au lecteur d'écran, avec sa touche.</summary>
    public const string HesitantName = "Hésitant, touche 2";

    /// <summary>Ce que fait Entrée, sous les deux boutons.</summary>
    public const string EnterShows = "Entrée : afficher sans rien dire";

    /// <summary>Ce que disent les boutons au survol.</summary>
    public const string Help = "Dites-le avant de voir : la réponse s'affiche aussitôt. Le calendrier n'en dépend pas.";

    /// <summary>Ce que dit la barre d'une fiche à trous, quand on dit si l'on est sûr.</summary>
    public const string SheetCaption = "Avant de voir : 1 sûr, 2 hésitant. Entrée : afficher sans rien dire.";

    /// <summary>Les touches de la bulle d'un trou, quand on dit si l'on est sûr.</summary>
    public const string BubbleKeys = "1 : sûr · 2 : hésitant · O : l'écrire";

    /// <summary>Au-dessus de l'indice, dans la bulle, après « Hésitant » (rangée 39).</summary>
    public const string HintTitle = "Indice :";

    /// <summary>Le bouton qui montre plus de lettres de l'indice.</summary>
    public const string MoreHint = "Plus d'indice";

    /// <summary>« Plus d'indice » lu au lecteur d'écran, avec sa touche.</summary>
    public const string MoreHintName = "Plus d'indice, flèche bas";

    /// <summary>Au dernier palier, le bouton affiche la réponse.</summary>
    public const string HintSee = "Voir";

    /// <summary>« Voir » lu au lecteur d'écran, avec sa touche.</summary>
    public const string SeeName = "Voir la réponse, Échap";

    /// <summary>Le nom du champ de la bulle.</summary>
    public const string HintField = "Votre réponse, avec l'indice";

    /// <summary>Les touches de la bulle avec l'indice.</summary>
    public const string HintKeys = "Entrée : vérifier · ↓ : plus d'indice · Échap : voir";

    /// <summary>Les touches de la bulle au dernier palier.</summary>
    public const string LastHintKeys = "Entrée : vérifier · Échap : voir";

    /// <summary>Sous la comparaison d'une réponse tapée avec l'indice.</summary>
    public const string NotedHesitant = "noté : hésitant";

    /// <summary>« 1 / 3 », ou, au dernier palier, « 3 / 3 : dernier indice ».</summary>
    public static string HintCountOf(int tier, int tiers) =>
        tier >= tiers ? string.Create(French, $"{tier} / {tiers} : dernier indice") : string.Create(French, $"{tier} / {tiers}");

    /// <summary>L'indice lu au lecteur d'écran : « Indice 1 sur 3 : l_ m_m_r__e, un trait par lettre cachée ».</summary>
    public static string HintSpokenOf(int tier, int tiers, string written) =>
        string.Create(French, $"Indice {tier} sur {tiers} : {written}, un trait par lettre cachée");

    /// <summary>« L'écrire » : le champ s'ouvre dans le trou, sans rien dire de sa confiance.</summary>
    public const string Write = "L'écrire";

    /// <summary>« Trou 3 sur 8 : avant de voir, vous êtes sûr ou hésitant ? », pour le lecteur d'écran.</summary>
    public static string BubbleSpoken(int hole, int count) => string.Create(French, $"Trou {hole} sur {count} : avant de voir, vous êtes sûr ou hésitant ?");

    /// <summary>« La dernière fois (J7, le 21 nov.), vous étiez sûr, et vous l'aviez oublié. ».</summary>
    public static string SureButForgottenOf(string step, DateOnly day) => $"La dernière fois ({step}, le {DayOf(day)}), vous étiez sûr, et vous l'aviez oublié.";

    /// <summary>« 21 nov. ».</summary>
    public static string DayOf(DateOnly day) => day.ToString("d MMM", French);

    /// <summary>« Sûr » ou « Hésitant », dit : ce que lit le lecteur d'écran une fois la réponse affichée.</summary>
    public static string SaidOf(bool sure) => sure ? "Vous avez dit : sûr." : "Vous avez dit : hésitant.";

    /// <summary>Le titre du tableau de Statistiques.</summary>
    public const string Title = "Sûr ou hésitant, avant de voir";

    /// <summary>« Sur 12 semaines, les révisions où vous l'avez dit. ».</summary>
    public static string IntroOf(int weeks) => string.Create(French, $"Sur {weeks} semaines, les révisions où vous l'avez dit.");

    /// <summary>En tête de la première colonne.</summary>
    public const string ConfidenceColumn = "Avant de voir";

    /// <summary>En tête de la deuxième colonne.</summary>
    public const string FoundColumn = "Retrouvées";

    /// <summary>En tête de la troisième colonne.</summary>
    public const string ForgottenColumn = "Oubliées";

    /// <summary>En tête de la dernière colonne.</summary>
    public const string ReviewsColumn = "Révisions";

    /// <summary>Le nom du tableau, pour le lecteur d'écran.</summary>
    public static string TableNameOf(int weeks) => string.Create(French, $"Sûr ou hésitant, avant de voir, sur {weeks} semaines");

    /// <summary>« 9 fois sur 10 » : une part retrouvée, en dixièmes.</summary>
    public static string TenthsOf(double share) => string.Create(French, $"{(int)Math.Round(share * 10, MidpointRounding.AwayFromZero)} fois sur 10");

    /// <summary>
    /// La phrase sous le tableau : « Quand vous êtes sûr, vous retrouvez 9 fois sur 10. Hésitant, 6 fois sur 10. » ; une seule
    /// ligne chiffrée, sa phrase seule ; aucune, rien n'est chiffré.
    /// </summary>
    public static string HeadlineOf(double? sure, double? hesitant) => (sure, hesitant) switch
    {
        ({ } s, { } h) => $"Quand vous êtes sûr, vous retrouvez {TenthsOf(s)}. Hésitant, {TenthsOf(h)}.",
        ({ } s, null) => $"Quand vous êtes sûr, vous retrouvez {TenthsOf(s)}.",
        (null, { } h) => $"Quand vous hésitez, vous retrouvez {TenthsOf(h)}.",
        _ => NotEnough,
    };

    /// <summary>Ni l'un ni l'autre n'a assez de révisions.</summary>
    public const string NotEnough = "Rien n'est chiffré sous 20 révisions : dites-le encore quelques fois.";

    /// <summary>« Sûr, mais oublié : ».</summary>
    public const string SureButForgottenLabel = "Sûr, mais oublié : ";

    /// <summary>« 11 éléments ».</summary>
    public static string ItemsOf(int count) => count == 1 ? "1 élément" : string.Create(French, $"{count} éléments");

    /// <summary>« Voir ».</summary>
    public const string See = "Voir";

    /// <summary>« Masquer ».</summary>
    public const string Hide = "Masquer";

    /// <summary>Ce que fait « Voir ».</summary>
    public const string SeeHelp = "Montrer les éléments oubliés alors que vous étiez sûr.";

    /// <summary>« J7, le 21 nov. » : l'étape et le jour du dernier « sûr mais oublié ».</summary>
    public static string WhenOf(string? step, DateOnly day) => step is null ? $"le {DayOf(day)}" : $"{step}, le {DayOf(day)}";
}
