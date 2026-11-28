using System.Collections.Frozen;

namespace KyfRev.Presentation.Wpf.Schemas;

/// <summary>
/// Le nom en clair des types d'équipement du catalogue de l'éditeur (<c>tools/schema-editor/src/lib/topologie/catalogue.ts</c>),
/// sans leur précision entre parenthèses, comme le volet de l'équipement les écrit : la carte d'un équipement marqué dans une
/// fiche (34D) le dit sans ouvrir l'éditeur. Un essai vérifie que la table suit le catalogue. Un type inconnu se dit comme un
/// équipement générique, comme dans l'éditeur.
/// </summary>
public static class DeviceTypes
{
    private const string Generic = "Équipement générique";

    private static readonly FrozenDictionary<string, string> Names = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["switch"] = "Switch administrable",
        ["switch-non-administrable"] = "Switch non administrable",
        ["switch-coeur"] = "Switch de cœur (core)",
        ["switch-distribution"] = "Switch de distribution",
        ["routeur"] = "Routeur",
        ["pare-feu"] = "Pare-feu",
        ["cpe"] = "CPE opérateur",
        ["modem"] = "Modem ou ONT",
        ["sd-wan"] = "Équipement SD-WAN",
        ["cato-socket"] = "Cato Socket",
        ["passerelle-vpn"] = "Concentrateur ou passerelle VPN",
        ["point-acces"] = "Point d'accès Wi-Fi",
        ["controleur-wifi"] = "Contrôleur Wi-Fi",
        ["repartiteur"] = "Répartiteur de charge",
        ["equipement-reseau"] = "Équipement réseau générique",
        ["serveur"] = "Serveur physique",
        ["esxi"] = "Hôte VMware ESXi",
        ["proxmox"] = "Hôte Proxmox",
        ["hyper-v"] = "Hôte Hyper-V",
        ["hyperviseur"] = "Hyperviseur générique",
        ["cluster-virtualisation"] = "Cluster de virtualisation",
        ["machine-virtuelle"] = "Machine virtuelle",
        ["hote-docker"] = "Hôte Docker",
        ["conteneur"] = "Conteneur Docker",
        ["compose"] = "Groupe Docker Compose",
        ["cluster-kubernetes"] = "Cluster Kubernetes",
        ["noeud-kubernetes"] = "Nœud Kubernetes",
        ["nas"] = "NAS",
        ["san"] = "SAN",
        ["baie-stockage"] = "Baie de stockage",
        ["controleur-stockage"] = "Contrôleur de stockage",
        ["switch-stockage"] = "Switch de stockage",
        ["sauvegarde"] = "Serveur ou appliance de sauvegarde",
        ["bibliotheque-bandes"] = "Bibliothèque de bandes",
        ["pc"] = "PC fixe",
        ["portable"] = "Ordinateur portable",
        ["client-leger"] = "Client léger",
        ["telephone-ip"] = "Téléphone IP",
        ["mobile"] = "Téléphone mobile ou tablette",
        ["imprimante"] = "Imprimante ou multifonction",
        ["camera-ip"] = "Caméra IP",
        ["iot"] = "Équipement IoT",
        ["generique"] = Generic,
        ["baie"] = "Baie ou rack",
        ["panneau-brassage"] = "Panneau de brassage",
        ["prise-reseau"] = "Prise réseau",
        ["onduleur"] = "Onduleur",
        ["pdu"] = "PDU",
        ["internet"] = "Internet",
        ["reseau-operateur"] = "Réseau opérateur",
        ["reseau-distant"] = "Réseau distant",
        ["cloud"] = "Service cloud",
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Les types connus et leur nom, tel que le catalogue l'écrit.</summary>
    internal static IReadOnlyDictionary<string, string> Catalogue => Names;

    /// <summary>« Switch de cœur » : le nom du type, sans sa précision entre parenthèses ; un type inconnu, « Équipement générique ».</summary>
    public static string NameOf(string type)
    {
        var name = Names.GetValueOrDefault(type ?? string.Empty, Generic);
        var bracket = name.IndexOf(" (", StringComparison.Ordinal);
        return bracket > 0 && name.EndsWith(')') ? name[..bracket] : name;
    }
}
