using System.Globalization;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Textes de la fusion de deux copies de conflit (rangée 37A), et de ce que Santé du coffre en dit.</summary>
public static class MergeText
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>« Santé du coffre » : le retour.</summary>
    public const string Back = "Santé du coffre";

    /// <summary>« Revenir à Santé du coffre » : le nom du bouton de retour.</summary>
    public const string BackName = "Revenir à Santé du coffre";

    /// <summary>« Côte à côte ».</summary>
    public const string SideBySide = "Côte à côte";

    /// <summary>« Écarts », à l'étroit.</summary>
    public const string Gaps = "Écarts";

    /// <summary>« Résultat ».</summary>
    public const string Result = "Résultat";

    /// <summary>« Ce que montre la fusion ».</summary>
    public const string ViewName = "Ce que montre la fusion";

    /// <summary>« Annuler ».</summary>
    public const string Cancel = "Annuler";

    /// <summary>« Fusionner ».</summary>
    public const string Merge = "Fusionner";

    /// <summary>« Parties de la fiche ».</summary>
    public const string PartsTitle = "Parties de la fiche";

    /// <summary>La note sous les parties.</summary>
    public const string PartsHelp = "Les parties sont les titres de la fiche. Les identiques sont gardées sans rien demander.";

    /// <summary>« Partie de la fiche » : le nom de la liste déroulante, à l'étroit.</summary>
    public const string PartChoice = "Partie de la fiche";

    /// <summary>« Sur ce poste ».</summary>
    public const string HereHeading = "Sur ce poste";

    /// <summary>« La copie ».</summary>
    public const string CopyHeading = "La copie";

    /// <summary>« En-tête (étiquettes) ».</summary>
    public const string HeaderPart = "En-tête (étiquettes)";

    /// <summary>« Début de la fiche ».</summary>
    public const string StartPart = "Début de la fiche";

    /// <summary>« Garder ceci ».</summary>
    public const string KeepThis = "Garder ceci";

    /// <summary>« Garder cela ».</summary>
    public const string KeepThat = "Garder cela";

    /// <summary>« Gardée ».</summary>
    public const string Kept = "Gardée";

    /// <summary>« Les deux ».</summary>
    public const string Both = "Les deux";

    /// <summary>« Les deux : ce poste, puis la copie ».</summary>
    public const string BothHereFirst = "Les deux : ce poste, puis la copie";

    /// <summary>« Les deux : la copie, puis ce poste ».</summary>
    public const string BothCopyFirst = "Les deux : la copie, puis ce poste";

    /// <summary>« Écrire à la main… ».</summary>
    public const string WriteByHand = "Écrire à la main…";

    /// <summary>« Texte écrit à la main ».</summary>
    public const string HandName = "Texte écrit à la main";

    /// <summary>« Changer ».</summary>
    public const string Change = "Changer";

    /// <summary>« Laisser » : une partie qui n'est que d'un côté ne passe pas dans la fiche.</summary>
    public const string Leave = "Laisser";

    /// <summary>« Reprendre ».</summary>
    public const string TakeBack = "Reprendre";

    /// <summary>« Absente de ce poste. ».</summary>
    public const string AbsentHere = "Absente de ce poste.";

    /// <summary>« Absente de la copie. ».</summary>
    public const string AbsentCopy = "Absente de la copie.";

    /// <summary>« Identique sur les deux postes. ».</summary>
    public const string SameOnBoth = "Identique sur les deux postes.";

    /// <summary>« Alt+1 ».</summary>
    public const string KeyHere = "Alt+1";

    /// <summary>« Alt+2 ».</summary>
    public const string KeyCopy = "Alt+2";

    /// <summary>« Alt+3 ».</summary>
    public const string KeyBoth = "Alt+3";

    /// <summary>« F8 ».</summary>
    public const string KeyNext = "F8";

    /// <summary>« garder ceci ».</summary>
    public const string HintHere = "garder ceci";

    /// <summary>« garder cela ».</summary>
    public const string HintCopy = "garder cela";

    /// <summary>« les deux ».</summary>
    public const string HintBoth = "les deux";

    /// <summary>« différence suivante ».</summary>
    public const string HintNext = "différence suivante";

    /// <summary>« Rien n'est écrit avant « Fusionner ». ».</summary>
    public const string NothingWritten = "Rien n'est écrit avant « Fusionner ».";

    /// <summary>« identique ».</summary>
    public const string StatusSame = "identique";

    /// <summary>« à régler ».</summary>
    public const string StatusPending = "à régler";

    /// <summary>« ce poste ».</summary>
    public const string StatusHere = "ce poste";

    /// <summary>« la copie ».</summary>
    public const string StatusCopy = "la copie";

    /// <summary>« les deux ».</summary>
    public const string StatusBoth = "les deux";

    /// <summary>« à la main ».</summary>
    public const string StatusHand = "à la main";

    /// <summary>« reprise ».</summary>
    public const string StatusTaken = "reprise";

    /// <summary>« gardée ».</summary>
    public const string StatusKept = "gardée";

    /// <summary>« laissée ».</summary>
    public const string StatusLeft = "laissée";

    /// <summary>« Celle de ce poste ».</summary>
    public const string LongHere = "Celle de ce poste";

    /// <summary>« Celle de la copie ».</summary>
    public const string LongCopy = "Celle de la copie";

    /// <summary>« Les deux : celle de ce poste, puis celle de la copie ».</summary>
    public const string LongBothHereFirst = "Les deux : celle de ce poste, puis celle de la copie";

    /// <summary>« Les deux : celle de la copie, puis celle de ce poste ».</summary>
    public const string LongBothCopyFirst = "Les deux : celle de la copie, puis celle de ce poste";

    /// <summary>« Écrite à la main ».</summary>
    public const string LongHand = "Écrite à la main";

    /// <summary>« À régler ».</summary>
    public const string LongPending = "À régler";

    /// <summary>« seulement dans la copie : reprise ».</summary>
    public const string LongTaken = "seulement dans la copie : reprise";

    /// <summary>« seulement dans la copie : laissée ».</summary>
    public const string LongCopyLeft = "seulement dans la copie : laissée";

    /// <summary>« seulement sur ce poste : gardée ».</summary>
    public const string LongKept = "seulement sur ce poste : gardée";

    /// <summary>« seulement sur ce poste : laissée ».</summary>
    public const string LongHereLeft = "seulement sur ce poste : laissée";

    /// <summary>« Défaire la fusion ».</summary>
    public const string Undo = "Défaire la fusion";

    /// <summary>« Ouvrir la fiche ».</summary>
    public const string OpenSheet = "Ouvrir la fiche";

    /// <summary>La note après la fusion.</summary>
    public const string DoneNote = "La copie et la fiche d'avant la fusion sont dans la corbeille, restaurables depuis Paramètres › Données. La fiche garde son identifiant et son suivi.";

    /// <summary>« La fusion est défaite : la fiche d'avant et la copie ont repris leur place. ».</summary>
    public const string Undone = "La fusion est défaite : la fiche d'avant et la copie ont repris leur place.";

    /// <summary>« Comparer et fusionner… ».</summary>
    public const string Compare = "Comparer et fusionner…";

    /// <summary>« Garder l'original ».</summary>
    public const string KeepOriginal = "Garder l'original";

    /// <summary>« Garder la copie ».</summary>
    public const string KeepCopy = "Garder la copie";

    /// <summary>« Deux postes ont modifié la même fiche sans se voir. ».</summary>
    public const string SheetsHelp = "Deux postes ont modifié la même fiche sans se voir.";

    /// <summary>« Défaire ».</summary>
    public const string UndoShort = "Défaire";

    /// <summary>« Ici ».</summary>
    public const string HereChip = "Ici";

    /// <summary>« → prochaine ».</summary>
    public const string NextChip = "→ prochaine";

    /// <summary>« l'autre poste ».</summary>
    public const string OtherComputer = "l'autre poste";

    /// <summary>« aucune révision perdue ».</summary>
    public const string NothingLost = "aucune révision perdue";

    /// <summary>« La copie du suivi est dans la corbeille (Paramètres › Données). ».</summary>
    public const string TrackingNote = "La copie du suivi est dans la corbeille (Paramètres › Données).";

    /// <summary>« Le suivi d'avant et la copie ont repris leur place. ».</summary>
    public const string TrackingUndone = "Le suivi d'avant et la copie ont repris leur place.";

    /// <summary>« Le fichier gardé est en place ; l'autre est dans la corbeille. ».</summary>
    public const string SideKept = "Le fichier gardé est en place ; l'autre est dans la corbeille (Paramètres › Données).";

    /// <summary>« Fusion ».</summary>
    public const string SettledSheet = "Fiche fusionnée";

    /// <summary>« Suivi fusionné seul ».</summary>
    public const string SettledTracking = "Suivi fusionné seul";

    /// <summary>« Copie de conflit écartée ».</summary>
    public const string SettledFile = "Copie de conflit réglée";

    /// <summary>« Conflit défait : tout a repris sa place. ».</summary>
    public const string SettledUndone = "Conflit défait : tout a repris sa place.";

    /// <summary>L'avis quand la synchronisation apporte un suivi révisé ailleurs en même temps qu'ici, et qu'il est réuni.</summary>
    public static string TrackingRereadOf(int count) => count == 1
        ? "Une fiche révisée ici et sur un autre poste : ses révisions sont réunies, aucune n'est perdue (Santé du coffre)."
        : $"{count} fiches révisées ici et sur un autre poste : leurs révisions sont réunies, aucune n'est perdue (Santé du coffre).";

    /// <summary>« Fusionner deux copies de « La mitose » ».</summary>
    public static string TitleOf(string title) => $"Fusionner deux copies de « {title} »";

    /// <summary>« Fusionner « La mitose » », à l'étroit.</summary>
    public static string ShortTitleOf(string title) => $"Fusionner « {title} »";

    /// <summary>« Biologie · 7 parties, 4 diffèrent ».</summary>
    public static string SubtitleOf(string folder, int parts, int differences)
    {
        var shape = $"{Plural(parts, "partie", "parties")}, {(differences <= 1 ? $"{differences} diffère" : $"{differences} diffèrent")}";
        return folder.Length == 0 ? shape : $"{folder} · {shape}";
    }

    /// <summary>« 4 différences · 3 réglées », à l'étroit.</summary>
    public static string ShortSubtitleOf(int differences, int settled) =>
        $"{Plural(differences, "différence", "différences")} · {Plural(settled, "réglée", "réglées")}";

    /// <summary>« 3 sur 4 réglées ».</summary>
    public static string ProgressOf(int settled, int differences) => $"{settled} sur {differences} {(differences <= 1 ? "réglée" : "réglées")}";

    /// <summary>« reste : À retenir ».</summary>
    public static string RemainingOf(IReadOnlyList<string> titles) => titles.Count switch
    {
        0 => "tout est réglé",
        1 => $"reste : {titles[0]}",
        _ => $"reste : {titles[0]} et {Plural(titles.Count - 1, "autre", "autres")}",
    };

    /// <summary>« différence 2 sur 4 ».</summary>
    public static string PositionOf(int position, int count) => $"différence {position} sur {count}";

    /// <summary>« Partie 4 sur 7 : Métaphase ».</summary>
    public static string PickOf(int number, int count, string title) => $"Partie {number} sur {count} : {title}";

    /// <summary>« 4 · Métaphase ».</summary>
    public static string NumberedOf(int number, string title) => $"{number} · {title}";

    /// <summary>« La copie, venue de PORTABLE ».</summary>
    public static string CopyFromOf(string? source) => source is null ? CopyHeading : $"La copie, venue de {source}";

    /// <summary>« La copie, de PORTABLE · 27/11, 18:40 », à l'étroit.</summary>
    public static string CopyShortOf(string? source, DateTimeOffset? at) =>
        (source is null ? CopyHeading : $"La copie, de {source}") + (at is { } when ? $" · {Short(when)}" : string.Empty);

    /// <summary>« Sur ce poste · 27/11, 18:42 », à l'étroit.</summary>
    public static string HereShortOf(DateTimeOffset? at) => HereHeading + (at is { } when ? $" · {Short(when)}" : string.Empty);

    /// <summary>« modifiée le 27/11 à 18:42 ».</summary>
    public static string ModifiedOf(DateTimeOffset? at) => at is { } when ? $"modifiée le {when.ToLocalTime().ToString("dd/MM 'à' HH:mm", French)}" : string.Empty;

    /// <summary>Ce que le lecteur d'écran dit d'une partie : son nom, puis les deux versions.</summary>
    public static string SpokenOf(string part, string status, string here, string copy) => $"{part}, {status}. Sur ce poste : {here} La copie : {copy}";

    /// <summary>« « La mitose » est fusionnée ».</summary>
    public static string DoneTitleOf(string title) => $"« {title} » est fusionnée";

    /// <summary>« fiches/Biologie/La mitose.md, écrite ce matin à 08:20 ».</summary>
    public static string DonePathOf(string path, DateTimeOffset at, DateTimeOffset now) => $"{path}, écrite {WhenOf(at, now)}";

    /// <summary>« 3 parties identiques, gardées telles quelles ».</summary>
    public static string SameLineOf(int count) => count == 1 ? "1 partie identique, gardée telle quelle" : $"{count} parties identiques, gardées telles quelles";

    /// <summary>« Prophase : les deux, celle de ce poste puis celle de la copie ».</summary>
    public static string DoneLineOf(string title, string what) => $"{title} : {what}";

    /// <summary>Ce que le lecteur d'écran dit après « Fusionner ».</summary>
    public static string AnnouncedOf(string title, int differences) =>
        $"« {title} » est fusionnée. {Capitalized(Words(differences))} {(differences <= 1 ? "différence réglée" : "différences réglées")}. La copie est dans la corbeille.";

    /// <summary>« copie de PORTABLE, 27/11 à 18:40 · 4 différences ».</summary>
    public static string ConflictDetailOf(string? source, DateTimeOffset? at, int differences)
    {
        var from = $"copie de {source ?? OtherComputer}";
        if (at is { } when)
        {
            from += $", {when.ToLocalTime().ToString("dd/MM 'à' HH:mm", French)}";
        }
        return $"{from} · {Plural(differences, "différence", "différences")}";
    }

    /// <summary>« Comparer et fusionner… : La mitose ».</summary>
    public static string CompareNameOf(string title) => $"Comparer et fusionner : {title}";

    /// <summary>« Suivi de « La mitose » : fusionné seul ».</summary>
    public static string TrackingTitleOf(string title) => $"Suivi de « {title} » : fusionné seul";

    /// <summary>« ce matin à 08:12 · aucune révision perdue ».</summary>
    public static string TrackingDetailOf(DateTimeOffset at, DateTimeOffset now) => $"{WhenOf(at, now)} · {NothingLost}";

    /// <summary>« J0 12/11 ».</summary>
    public static string ReviewChipOf(string step, DateOnly day) => $"{step} {day.ToString("dd/MM", French)}";

    /// <summary>« J14, le 6/12 ».</summary>
    public static string NextChipOf(string step, DateOnly day) => $"{step}, le {day.ToString("d/MM", French)}";

    /// <summary>« Défaire : La mitose ».</summary>
    public static string UndoNameOf(string title) => $"Défaire : {title}";

    /// <summary>« Garder l'original : Camus.md ».</summary>
    public static string KeepNameOf(string action, string title) => $"{action} : {title}";

    /// <summary>« Fiche fusionnée · le 27 novembre 2026 · copie de PORTABLE ».</summary>
    public static string SettledDetailOf(string kind, DateTimeOffset at, string? source) =>
        $"{kind} · le {at.ToLocalTime().ToString("d MMMM yyyy", French)} · copie de {source ?? OtherComputer}";

    /// <summary>« ce matin à 08:12 », « hier à 18:40 », « le 27/11 à 18:40 ».</summary>
    public static string WhenOf(DateTimeOffset at, DateTimeOffset now)
    {
        var (local, today) = (at.ToLocalTime(), now.ToLocalTime());
        var time = local.ToString("HH:mm", French);
        if (local.Date == today.Date)
        {
            return local.Hour switch
            {
                < 12 => $"ce matin à {time}",
                < 18 => $"cet après-midi à {time}",
                _ => $"ce soir à {time}",
            };
        }
        return local.Date == today.Date.AddDays(-1) ? $"hier à {time}" : $"le {local.ToString("dd/MM", French)} à {time}";
    }

    private static string Short(DateTimeOffset at) => at.ToLocalTime().ToString("dd/MM, HH:mm", French);

    private static string Plural(int count, string one, string many) => $"{count} {(count <= 1 ? one : many)}";

    private static string Words(int count) => count switch
    {
        0 => "aucune",
        1 => "une",
        2 => "deux",
        3 => "trois",
        4 => "quatre",
        5 => "cinq",
        6 => "six",
        7 => "sept",
        8 => "huit",
        9 => "neuf",
        10 => "dix",
        _ => count.ToString(French),
    };

    private static string Capitalized(string text) => char.ToUpper(text[0], French) + text[1..];
}
