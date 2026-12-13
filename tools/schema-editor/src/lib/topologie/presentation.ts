// Le mode présentation d'un schéma (53B) : le plan seul à l'écran, en lecture, avec son cartouche et une pilule pour
// changer de vue. Rien ici ne modifie le schéma : ce module dit seulement quoi montrer.

import { definition } from "./catalogue";
import { adresseAffichee, FAMILLES, familleDe, LEGENDE_CERCLE, masques, mettreEnPage, type Trait } from "./dessin";
import type { Equipement, IdVue, Schema, Vue } from "./modele";
import { pagesDe, pageValide, surLaPage } from "./pages";
import type { Repere } from "./pannes";
import { numerosDuPlan, revueDe } from "./revue";
import { vue as vueDe } from "./vues";

/** Les vues de la pilule. « Sécurité » n'est pas une vue du modèle (choix S1) : la vue physique, avec les pastilles de la revue. */
export type VuePresentee = "physique" | "logique" | "securite";

export const VUES_PRESENTEES: { id: VuePresentee; nom: string }[] = [
  { id: "physique", nom: "Physique" },
  { id: "logique", nom: "Logique et VLAN" },
  { id: "securite", nom: "Sécurité" },
];

/** La vue du modèle qui se dessine sous une vue présentée. */
export const vueDuModele = (presentee: VuePresentee): IdVue => (presentee === "logique" ? "logique" : "physique");

/** La vue d'où l'on part : celle du schéma si la pilule l'a, sinon la vue physique. */
export const vueDeDepart = (schema: Pick<Schema, "vue">): VuePresentee => (schema.vue === "logique" ? "logique" : "physique");

/** Le nom à écrire dans le cartouche, sous le titre. */
export const nomDeLaVue = (presentee: VuePresentee): string => VUES_PRESENTEES.find((v) => v.id === presentee)?.nom ?? "Physique";

/** Un point de la revue montré sur le plan : sa pastille, et la phrase qu'un clic en dit. */
export type PointMontre = Repere & { phrase: string };

/** Le titre d'un point, fini comme une phrase. */
const enPhrase = (titre: string): string => {
  const propre = titre.replace(/\s+/g, " ").trim();
  return /[.!?…]$/.test(propre) ? propre : `${propre}.`;
};

/**
 * Les pastilles de la vue « Sécurité » : une par objet que la revue signale, numérotée comme dans le volet. Un point
 * critique garde sa couleur d'alerte. La phrase est le titre du point : le détail reste dans le volet de la revue.
 */
export function pointsDeSecurite(schema: Schema): PointMontre[] {
  const { points } = revueDe(schema);
  return numerosDuPlan(points).map((n) => ({
    objet: n.objet,
    numero: n.numero,
    ton: n.critique ? ("critique" as const) : ("ecart" as const),
    titre: n.titre,
    phrase: enPhrase(points[n.numero - 1]?.titre ?? n.titre),
  }));
}

/** Ce que la bulle d'un équipement dit en présentation : son nom, son adresse, son rôle. */
export type Fiche = { nom: string; adresse: string; role: string };

export function ficheDe(equipement: Equipement): Fiche {
  return {
    nom: equipement.nom,
    adresse: adresseAffichee(equipement),
    role: equipement.role?.trim() || definition(equipement.type).nom,
  };
}

/** La page d'à côté (← ou →), ou rien au bout : les pages ne tournent pas en rond. */
export function pageVoisine(schema: Pick<Schema, "pages">, page: string | undefined, sens: -1 | 1): string | null {
  const pages = pagesDe(schema);
  const rang = pages.findIndex((p) => p.id === pageValide(schema, page));
  return pages[rang + sens]?.id ?? null;
}

/** La légende d'une page, comme celle d'une image exportée : seulement ce que la page montre. */
export type Legende = { familles: { nom: string; couleur: string }[]; traits: Trait[]; cercle: boolean };

export function legendeDe(complet: Schema, vue?: Vue, page?: string): Legende {
  const schema = surLaPage(complet, page);
  const mise = mettreEnPage(schema, vue ?? vueDe(schema.vue), masques(schema));
  const traits = new Map<string, Trait>();
  for (const { trait } of mise.liens) traits.set(trait.nom, trait);
  for (const { trait } of mise.relations) traits.set(trait.nom, trait);
  return {
    familles: FAMILLES.filter((f) => schema.equipements.some((e) => familleDe(e.type) === f.valeur)).map((f) => ({ nom: f.nom, couleur: f.couleur })),
    traits: [...traits.values()],
    cercle: mise.liens.some((l) => l.cercle !== undefined),
  };
}

export { LEGENDE_CERCLE };
