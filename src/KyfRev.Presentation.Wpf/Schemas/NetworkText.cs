using System.Globalization;

namespace KyfRev.Presentation.Wpf.Schemas;

/// <summary>
/// Les textes des schémas insérés dans les fiches : les champs cachés en révision (rangée 34A), les équipements marqués dans
/// les fiches (34D) et ce que le clic droit sur un schéma propose. Ce qui s'affiche et ce que dit le lecteur d'écran.
/// </summary>
public static class NetworkText
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>Le titre d'un schéma qui n'en a pas.</summary>
    public const string UntitledSchema = "Schéma réseau";

    /// <summary>« nom » : un équipement nommé dans une fiche.</summary>
    public const string MentionName = "nom";

    /// <summary>« nom d'hôte ».</summary>
    public const string MentionHost = "nom d'hôte";

    /// <summary>« adresse ».</summary>
    public const string MentionAddress = "adresse";

    /// <summary>« VLAN ».</summary>
    public const string MentionVlan = "VLAN";

    /// <summary>Ce que dit la carte d'un équipement marqué : le clic l'ouvre.</summary>
    public const string OpenAtDevice = "Clic : ouvrir à cet équipement";

    /// <summary>Ce que dit la carte d'un VLAN marqué.</summary>
    public const string OpenSchema = "Clic : ouvrir le schéma";

    /// <summary>Le bouton de la carte d'un VLAN marqué.</summary>
    public const string OpenSchemaButton = "Ouvrir le schéma";

    /// <summary>L'entrée du clic droit sur un équipement marqué.</summary>
    public const string OpenDeviceMenu = "Ouvrir le schéma à cet équipement";

    /// <summary>L'entrée du clic droit qui montre la carte d'un équipement marqué.</summary>
    public const string ShowDeviceCard = "Montrer la carte";

    /// <summary>Le bouton « Liste » d'un schéma qui cache des champs.</summary>
    public const string List = "Liste";

    /// <summary>Le bouton « Tout dévoiler ».</summary>
    public const string RevealAll = "Tout dévoiler";

    /// <summary>Le titre de la liste des champs.</summary>
    public const string FieldsTitle = "Champs cachés";

    /// <summary>Ce que dit le pied de la liste : les touches.</summary>
    public const string FieldsKeys = "Tab : champ suivant · Entrée : dévoiler · R : taper la réponse · Ctrl+Entrée : tout dévoiler.";

    /// <summary>Le bouton qui tape la réponse d'un champ, dans la liste.</summary>
    public const string TypeAnswer = "Taper la réponse";

    /// <summary>Le bouton qui dévoile un champ, dans la liste.</summary>
    public const string Reveal = "Dévoiler";

    /// <summary>Ce que dit le champ ouvert sur une barre.</summary>
    public const string TypingKeys = "Entrée vérifie · Échap revient";

    /// <summary>Ce que dit l'état d'un champ dont la réponse se tape.</summary>
    public const string AnswerInProgress = "réponse en cours";

    /// <summary>« Une réponse fausse : « J'avais oublié » est proposé, sans être imposé. ».</summary>
    public const string ForgotOffered = "Réponse fausse : « J'avais oublié » est proposé ; Valider reste possible.";

    /// <summary>L'entrée du clic droit qui ouvre l'éditeur du schéma.</summary>
    public const string EditSchema = "Modifier le schéma";

    /// <summary>L'entrée du clic droit qui lance le dépannage (34B).</summary>
    public const string Troubleshoot = "S'entraîner au dépannage…";

    /// <summary>L'entrée du clic droit qui ouvre la reconstruction de mémoire (34C).</summary>
    public const string RebuildFromMemory = "Refaire ce schéma de mémoire…";

    /// <summary>Le titre du bandeau d'un schéma que la fiche demande de refaire de mémoire, en révision (34C).</summary>
    public const string FromMemoryTitle = "À refaire de mémoire";

    /// <summary>Ce que dit ce bandeau.</summary>
    public const string FromMemoryText = "Cette fiche demande de reconstruire ce schéma avant de le revoir. Comparé au modèle, il propose « Valider » ou « J'avais oublié » pour cette révision.";

    /// <summary>Le bouton du bandeau qui ouvre la reconstruction.</summary>
    public const string FromMemoryButton = "Reconstruire de mémoire";

    /// <summary>Le groupe du ruban où la fiche demande la reconstruction (34C).</summary>
    public const string ReviseGroup = "En révision";

    /// <summary>La case du ruban qui pose la ligne <c>reviser: de-memoire</c>.</summary>
    public const string FromMemoryOption = "Refaire de mémoire";

    /// <summary>Ce que fait cette case.</summary>
    public const string FromMemoryHelp = "En révision, le schéma ne se montre pas d'emblée : la fiche propose de le reconstruire de mémoire, puis de le comparer au modèle (ligne « reviser: de-memoire » du bloc).";

    /// <summary>Le bouton du bandeau qui montre le schéma sans le refaire.</summary>
    public const string ShowSchemaAnyway = "Voir le schéma";

    /// <summary>L'onglet « Schéma » du ruban, et son groupe « En révision, cacher ».</summary>
    public const string RibbonTab = "Schéma";

    /// <summary>Le groupe du ruban qui règle ce qui est caché en révision.</summary>
    public const string HiddenGroup = "En révision, cacher";

    /// <summary>Le groupe du ruban qui choisit la page montrée.</summary>
    public const string PageGroup = "Page";

    /// <summary>Le groupe du ruban qui ouvre l'éditeur.</summary>
    public const string SchemaGroup = "Schéma";

    /// <summary>Le bouton du ruban qui ouvre l'éditeur.</summary>
    public const string Modify = "Modifier…";

    /// <summary>Ce que dit le ruban sous les cases : sans la ligne, rien n'est caché.</summary>
    public const string HiddenHelp = "S'écrit dans le bloc, sous schema: (ligne reviser-cache). Sans cette ligne, rien n'est caché.";

    /// <summary>La case « Adresses et masques ».</summary>
    public const string HideAddresses = "Adresses et masques";

    /// <summary>La case « VLAN des ports ».</summary>
    public const string HideVlans = "VLAN des ports";

    /// <summary>La case « Noms d'interfaces ».</summary>
    public const string HideInterfaces = "Noms d'interfaces";

    /// <summary>La case « Noms d'équipements ».</summary>
    public const string HideNames = "Noms d'équipements";

    /// <summary>« 15 champs cachés · 2 dévoilés ».</summary>
    public static string FieldsCount(int all, int revealed) =>
        string.Create(French, $"{all} {(all > 1 ? "champs cachés" : "champ caché")} · {revealed} {(revealed > 1 ? "dévoilés" : "dévoilé")}");

    /// <summary>L'état d'un champ encore caché, accordé à ce qu'il cache : « masquée », « masqué », « masqués ».</summary>
    public static string HiddenState(string id) =>
        id.StartsWith("adresse:", StringComparison.Ordinal) || id.StartsWith("interface:", StringComparison.Ordinal) ? "masquée"
        : id.StartsWith("vlan-tagues:", StringComparison.Ordinal) ? "masqués"
        : "masqué";

    /// <summary>« Adresse de SW-Étage2, masquée » : ce que dit le lecteur d'écran d'un champ.</summary>
    public static string FieldName(string label, string state) => $"{label}, {state}";

    /// <summary>Le conseil d'un champ caché, au survol.</summary>
    public static string FieldHint(string label) => $"{label} : clic ou Entrée pour dévoiler, R pour taper la réponse.";

    /// <summary>« Votre réponse : Adresse de SW-Étage2 ».</summary>
    public static string AnswerField(string label) => $"Votre réponse : {label}";

    /// <summary>« VLAN 10, 20, 30 · natif 99 · 26 ports » : la ligne des VLAN d'un équipement, sur sa carte.</summary>
    public static string VlanLine(IReadOnlyList<string> vlans, string? native, int ports)
    {
        ArgumentNullException.ThrowIfNull(vlans);
        var parts = new List<string>();
        if (vlans.Count > 0)
        {
            parts.Add($"VLAN {string.Join(", ", vlans)}");
        }
        if (native is not null)
        {
            parts.Add($"natif {native}");
        }
        if (ports > 0)
        {
            parts.Add(string.Create(French, $"{ports} {(ports > 1 ? "ports" : "port")}"));
        }
        return string.Join(" · ", parts);
    }

    /// <summary>« Réseau du lycée › Cœur et étages », ou le titre seul pour un schéma d'une page.</summary>
    public static string Where(string title, string? page) => page is null ? title : $"{title} › {page}";

    /// <summary>« VLAN 30 · PROFS ».</summary>
    public static string VlanTitle(int number, string name) =>
        string.IsNullOrWhiteSpace(name) ? string.Create(French, $"VLAN {number}") : string.Create(French, $"VLAN {number} · {name}");
}
