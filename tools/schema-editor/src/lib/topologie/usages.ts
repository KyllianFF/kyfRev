// Ce que le dessin ne dit pas (50A) : l'usage d'un VLAN et la criticité d'un équipement. Dits par l'utilisateur, ils sont
// sûrs ; sinon ils se déduisent du nom du VLAN ou du type de l'équipement, et restent « à confirmer » : une valeur déduite
// ne déclenche jamais une alerte à elle seule.

import { definition } from "./catalogue";
import { type Criticite, CRITICITES, type Equipement, type UsageVlan, USAGES_VLAN, type Vlan } from "./modele";

const sansAccent = (texte: string) => texte.normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase();

/** Les mots d'un nom de VLAN qui disent son usage, du plus précis au plus vague. */
const INDICES: [UsageVlan, RegExp][] = [
  ["voix", /voip|voix|toip|telephon|phone/],
  ["gestion", /mgmt|mgt|gestion|management|admin|oob/],
  ["invites", /invit|guest|visiteur/],
  ["dmz", /dmz/],
  ["stockage", /backup|sauvegard|stockage|storage|iscsi|\bsan\b|\bnas\b/],
  ["production", /prod/],
  ["serveurs", /serveur|server|\bsrv/],
  ["utilisateurs", /poste|user|utilisateur|bureau|client|\blan\b|data/],
];

/** L'usage que le nom d'un VLAN laisse deviner ; rien si le nom ne dit rien. */
export function usageDeduit(vlan: Pick<Vlan, "nom">): UsageVlan | undefined {
  const nom = sansAccent(vlan.nom);
  return INDICES.find(([, motif]) => motif.test(nom))?.[0];
}

/** L'usage d'un VLAN : celui que l'utilisateur a choisi, sinon celui que son nom laisse deviner. */
export function usageDe(vlan: Pick<Vlan, "nom" | "usage">): { usage: UsageVlan; deduit: boolean } | undefined {
  if (vlan.usage) return { usage: vlan.usage, deduit: false };
  const usage = usageDeduit(vlan);
  return usage ? { usage, deduit: true } : undefined;
}

export const nomDeLUsage = (usage: UsageVlan): string => USAGES_VLAN.find((u) => u.valeur === usage)?.nom ?? usage;

const IMPORTANTS = new Set(["pare-feu", "routeur", "switch-coeur", "switch-distribution"]);

/** La criticité que le type laisse deviner : « importante » pour ce qui porte le réseau ou sert les autres, jamais « critique ». */
export function criticiteDeduite(equipement: Pick<Equipement, "type">): Criticite {
  const categorie = definition(equipement.type).categorie;
  if (categorie === "reseau") return IMPORTANTS.has(equipement.type) ? "importante" : "normale";
  return categorie === "terminaux" || categorie === "contexte" ? "normale" : "importante";
}

/** La criticité d'un équipement : celle que l'utilisateur a choisie, sinon celle de son type. */
export function criticiteDe(equipement: Pick<Equipement, "type" | "criticite">): { criticite: Criticite; deduit: boolean } {
  return equipement.criticite ? { criticite: equipement.criticite, deduit: false } : { criticite: criticiteDeduite(equipement), deduit: true };
}

export const nomDeLaCriticite = (criticite: Criticite): string => CRITICITES.find((c) => c.valeur === criticite)?.nom ?? criticite;

/** Ce qui tourne sur un hôte : machines virtuelles, conteneurs, nœuds. */
export const HEBERGES = new Set(["machine-virtuelle", "conteneur", "compose", "noeud-kubernetes"]);
/** Ce qui héberge. */
export const HYPERVISEURS = new Set(["esxi", "proxmox", "hyper-v", "hyperviseur", "cluster-virtualisation", "hote-docker"]);
