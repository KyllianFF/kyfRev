using System.Globalization;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Les textes de « Réapprendre dans la séance » (rangée 32C) : la barre de séance, la bande, le bilan et le réglage.</summary>
public static class RelearnText
{
    /// <summary>« revient à J3, lun. 30 nov. », et, si l'élément revient en fin de séance, « · et une fois en fin de séance ».</summary>
    public static string ComesBackOf(string step, string day, bool later) =>
        later ? $"revient à {step}, {day} · et une fois en fin de séance" : $"revient à {step}, {day}";

    /// <summary>« 2 à revoir en fin de séance ».</summary>
    public static string ToRelearnOf(int count) => string.Create(CultureInfo.InvariantCulture, $"{count} à revoir en fin de séance");

    /// <summary>« 2 à revoir à la fin », à l'étroit.</summary>
    public static string ToRelearnShortOf(int count) => string.Create(CultureInfo.InvariantCulture, $"{count} à revoir à la fin");

    /// <summary>« Pour finir : à revoir · 1 / 2 ».</summary>
    public static string FinalProgressOf(int position, int total) => string.Create(CultureInfo.InvariantCulture, $"Pour finir : à revoir · {position} / {total}");

    /// <summary>« Pour finir, oubli à revoir 1 sur 2 », pour le lecteur d'écran.</summary>
    public static string FinalProgressNameOf(int position, int total) => string.Create(CultureInfo.InvariantCulture, $"Pour finir, oubli à revoir {position} sur {total}");

    /// <summary>« 9 éléments faits ».</summary>
    public static string DoneOf(int count) => count == 1 ? "1 élément fait" : string.Create(CultureInfo.InvariantCulture, $"{count} éléments faits");

    /// <summary>Le titre de la bande, au second passage.</summary>
    public const string SecondPassTitle = "Deuxième passage";

    /// <summary>Ce que dit la bande, au second passage.</summary>
    public const string SecondPassDetail = "Le calendrier ne change pas : seul le premier essai compte.";

    /// <summary>« Je l'ai retrouvé ».</summary>
    public const string Found = "Je l'ai retrouvé";

    /// <summary>« Encore à revoir ».</summary>
    public const string Again = "Encore à revoir";

    /// <summary>Ce que fait « Encore à revoir », tant qu'il peut revenir.</summary>
    public const string AgainHelp = "Il revient une fois de plus, avant la fin de la séance.";

    /// <summary>Ce que fait « Encore à revoir » au dernier retour.</summary>
    public const string AgainLastHelp = "C'était son dernier retour : il ne revient plus dans cette séance.";

    /// <summary>Ce que dit la barre des trous au second passage, avant le compte.</summary>
    public const string HolesAgain = "De nouveau masqué : retrouvez-le, puis affichez (Entrée). ";

    /// <summary>« 2 oublis revus en fin de séance, retrouvés au second passage. ».</summary>
    public static string SummaryOf(int relearned, int found)
    {
        var seen = relearned == 1 ? "1 oubli revu en fin de séance" : string.Create(CultureInfo.InvariantCulture, $"{relearned} oublis revus en fin de séance");
        var result = found == relearned ? (relearned == 1 ? "retrouvé au second passage" : "retrouvés au second passage")
            : found == 0 ? "aucun retrouvé au second passage"
            : found == 1 ? "1 retrouvé au second passage"
            : string.Create(CultureInfo.InvariantCulture, $"{found} retrouvés au second passage");
        return $"{seen}, {result}.";
    }

    /// <summary>Le titre de la carte du réglage, dans Paramètres › Révisions.</summary>
    public const string SettingTitle = "En fin de séance";

    /// <summary>Le réglage qui fait revenir les oublis.</summary>
    public const string Enabled = "Revoir en fin de séance ce que j'avais oublié";

    /// <summary>Ce que fait le réglage.</summary>
    public const string EnabledHelp = "Après « J'avais oublié », l'élément revient avant la fin de la séance, sans toucher au calendrier.";

    /// <summary>« Retours par élément, au plus ».</summary>
    public const string Returns = "Retours par élément, au plus";

    /// <summary>Ce que règle le nombre de retours.</summary>
    public const string ReturnsHelp = "« Encore à revoir » le remet une fois de plus.";

    /// <summary>« Éléments revus à la fin, au plus ».</summary>
    public const string Maximum = "Éléments revus à la fin, au plus";

    /// <summary>Ce que règle le plafond.</summary>
    public const string MaximumHelp = "Au-delà, les plus anciens oublis d'abord.";

    /// <summary>Où le réglage est retenu.</summary>
    public const string OnThisComputer = "Retenu sur cet ordinateur dès qu'il change ; hors séance, rien ne revient.";

    /// <summary>« Un nombre de 1 à 5. ».</summary>
    public static string RangeOf(int minimum, int maximum) => string.Create(CultureInfo.InvariantCulture, $"Un nombre de {minimum} à {maximum}.");
}

/// <summary>Les textes des notions à ne pas confondre (rangée 33E) : la séance, la comparaison et la fenêtre qui déclare un groupe.</summary>
public static class ConfusablesText
{
    /// <summary>« Notions à ne pas confondre… », au clic droit.</summary>
    public const string Declare = "Notions à ne pas confondre…";

    /// <summary>Le titre de la fenêtre.</summary>
    public const string DialogTitle = "Notions à ne pas confondre";

    /// <summary>« Nom du groupe ».</summary>
    public const string Name = "Nom du groupe";

    /// <summary>« Ce qui en fait partie ».</summary>
    public const string Members = "Ce qui en fait partie";

    /// <summary>Le champ qui cherche ce qu'on ajoute.</summary>
    public const string Add = "+ Ajouter une fiche, un passage, une définition…";

    /// <summary>Le nom du champ, pour le lecteur d'écran.</summary>
    public const string AddName = "Ajouter une fiche, un passage ou une définition";

    /// <summary>Rien ne correspond.</summary>
    public const string NoCandidate = "Rien ne correspond.";

    /// <summary>« En séance, les faire venir à la suite quand l'une est due ».</summary>
    public const string BringsOthers = "En séance, les faire venir à la suite quand l'une est due";

    /// <summary>Ce que fait la case décochée.</summary>
    public const string BringsOthersHelp = "Décochée, seules celles qui sont dues se suivent.";

    /// <summary>« Enregistrer ».</summary>
    public const string Save = "Enregistrer";

    /// <summary>Où le groupe s'écrit.</summary>
    public const string WrittenIn = "Écrit dans la fiche « Notions à ne pas confondre », à la racine du coffre : elle se lit et se modifie à la main.";

    /// <summary>« Retirer OSPF ».</summary>
    public static string RemoveOf(string label) => $"Retirer {label}";

    /// <summary>« Définition · Réseau ».</summary>
    public static string KindOf(Application.Model.ConfusableKind kind, string folder)
    {
        var name = kind switch
        {
            Application.Model.ConfusableKind.Sheet => "Fiche",
            Application.Model.ConfusableKind.Passage => "Passage",
            _ => "Définition",
        };
        return folder.Length > 0 ? $"{name} · {RetentionViewModel.FolderLabel(folder)}" : name;
    }

    /// <summary>« Groupe « Routage dynamique » enregistré. ».</summary>
    public static string SavedOf(string name) => $"Groupe « {name} » enregistré.";

    /// <summary>« Il faut au moins deux notions. ».</summary>
    public const string TwoAtLeast = "Il faut au moins deux notions.";

    /// <summary>« Routage dynamique · 3 sur 3 », dans la barre de séance.</summary>
    public static string PositionOf(string group, int position, int total) =>
        string.Create(CultureInfo.InvariantCulture, $"{group} · {position} sur {total}");

    /// <summary>« Groupe Routage dynamique, notion 3 sur 3 », pour le lecteur d'écran.</summary>
    public static string PositionNameOf(string group, int position, int total) =>
        string.Create(CultureInfo.InvariantCulture, $"Groupe {group}, notion {position} sur {total}");

    /// <summary>Le titre de la bande d'une notion venue sans compter.</summary>
    public static string CompanionTitleOf(string group) => $"Revue avec « {group} »";

    /// <summary>Ce que dit la bande d'une notion venue sans compter.</summary>
    public const string CompanionDetail = "Elle n'était pas due : ce passage ne compte pas pour le calendrier.";

    /// <summary>« Continuer ».</summary>
    public const string Continue = "Continuer";

    /// <summary>« Notions à ne pas confondre · Réseau ».</summary>
    public static string CaptionOf(string folder) => folder.Length > 0 ? $"{DialogTitle} · {RetentionViewModel.FolderLabel(folder)}" : DialogTitle;

    /// <summary>« Qu'est-ce qui les distingue ? ».</summary>
    public const string Question = "Qu'est-ce qui les distingue ?";

    /// <summary>« OSPF, EIGRP et RIP viennent d'être revus à la suite. Dites ce qui les sépare, si vous voulez, puis comparez. ».</summary>
    public static string IntroOf(IReadOnlyList<string> labels) =>
        $"{Joined(labels)} viennent d'être revus à la suite. Dites ce qui les sépare, si vous voulez, puis comparez.";

    /// <summary>Le nom du champ, pour le lecteur d'écran.</summary>
    public const string AnswerName = "Ce qui les distingue, si vous voulez l'écrire";

    /// <summary>« Leurs définitions, côte à côte ».</summary>
    public const string SideBySide = "Leurs définitions, côte à côte";

    /// <summary>Ce que dit le bas de la comparaison.</summary>
    public const string NotCounted = "Cette comparaison ne compte pas pour le calendrier : chacune a déjà été validée ou oubliée.";

    /// <summary>Le titre de la bande de la comparaison.</summary>
    public const string Compare = "Comparer le groupe";

    /// <summary>« Routage dynamique : OSPF, EIGRP, RIP ».</summary>
    public static string BandOf(string group, IReadOnlyList<string> labels) => $"{group} : {string.Join(", ", labels)}";

    /// <summary>« Grouper avec « EIGRP »… », dans « Qui résistent ».</summary>
    public static string GroupWithOf(string other) => $"Grouper avec « {other} »…";

    /// <summary>Ce que fait « Grouper avec… ».</summary>
    public const string GroupWithHelp = "Ouvre « Notions à ne pas confondre » avec les deux : en séance, elles se suivront.";

    /// <summary>« OSPF, EIGRP et RIP ».</summary>
    public static string Joined(IReadOnlyList<string> labels)
    {
        ArgumentNullException.ThrowIfNull(labels);
        return labels.Count switch
        {
            0 => string.Empty,
            1 => labels[0],
            _ => $"{string.Join(", ", labels.Take(labels.Count - 1))} et {labels[^1]}",
        };
    }
}
