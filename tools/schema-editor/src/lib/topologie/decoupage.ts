// « Découper en pages » (52F) : un schéma chargé se lit mieux en plusieurs pages, une par rôle. L'application propose
// les pages d'après les types des équipements ; rien ne se fait sans accord. La page d'origine reste telle quelle, en
// vue d'ensemble : rien n'en est retiré, rien n'y bouge. Chaque page créée reprend ses équipements (les mêmes, dessinés
// une seconde fois : pages.ts), rangés par « Réorganiser », avec leurs câbles ; un câble qui sort de la page finit en
// renvoi. Un équipement charnière, comme un hyperviseur entre ses serveurs et ses machines, est sur les deux pages
// qu'il relie. Tout est calculé ici, sur le poste. Ce fichier dit ce qui est proposé ; decouper.ts le fait.

import { definition } from "./catalogue";
import type { Equipement, Schema } from "./modele";
import { nomDeLaPage, pagesDeLEquipement, pageValide, surLaPage } from "./pages";
import { HEBERGES, HYPERVISEURS } from "./usages";

/** À partir de combien d'équipements sur une page la revue propose d'elle-même de la découper. */
export const SEUIL_DE_DECOUPAGE = 20;
/** Le nom proposé à la page d'origine, qui devient la vue d'ensemble. */
export const NOM_VUE_D_ENSEMBLE = "Vue d'ensemble";

export type RoleDePage = "coeur" | "serveurs" | "virtualisation" | "postes";

/** Une page proposée : son rôle, son nom (à renommer), ses équipements et ce qu'elle porte, en une phrase. */
export type PageProposee = {
  role: RoleDePage;
  nom: string;
  equipements: string[];
  quoi: string;
};

export type Proposition = {
  /** La page à découper, son nom, ce qu'elle porte. */
  page: string;
  nom: string;
  equipements: number;
  cables: number;
  /** Les pages par rôle ; aucune quand la page n'a qu'un rôle : il n'y a rien à découper. */
  pages: PageProposee[];
};

const NOMS: Record<RoleDePage, string> = {
  coeur: "Cœur et accès",
  serveurs: "Serveurs et stockage",
  virtualisation: "Virtualisation",
  postes: "Postes et périphériques",
};

/** « Internet, RTR-01, SwitchTST01 et 5 autres. » */
function enumerer(noms: string[]): string {
  if (noms.length <= 4) return `${noms.join(", ")}.`;
  const reste = noms.length - 3;
  return `${noms.slice(0, 3).join(", ")} et ${reste} autres.`;
}

/** Le rôle d'un équipement sur le plan : le réseau (de l'opérateur à l'accès), les serveurs et le stockage, ce qui est hébergé, les postes. */
function roleDe(e: Equipement): RoleDePage {
  if (HEBERGES.has(e.type)) return "virtualisation";
  const categorie = definition(e.type).categorie;
  if (categorie === "reseau" || categorie === "contexte") return "coeur";
  if (categorie === "terminaux") return e.type === "point-acces" ? "coeur" : "postes";
  return "serveurs";
}

/**
 * Ce que « Découper en pages » propose pour une page : une page par rôle, les charnières sur les deux pages qu'elles
 * relient (l'hôte avec ses machines, le switch avec ses postes). Une page proposée a au moins deux équipements, et pas
 * tous ceux de la page ; s'il n'en reste pas deux, il n'y a rien à découper.
 */
export function proposerDecoupage(schema: Schema, page?: string): Proposition {
  const ici = pageValide(schema, page);
  const vue = surLaPage(schema, ici);
  const parId = new Map(vue.equipements.map((e) => [e.id, e]));
  const de = new Map<RoleDePage, Equipement[]>([
    ["coeur", []],
    ["serveurs", []],
    ["virtualisation", []],
    ["postes", []],
  ]);
  for (const e of vue.equipements) de.get(roleDe(e))?.push(e);

  // Les charnières : l'hôte de ce qui est hébergé (la relation le dit, sinon le seul hyperviseur de la page) ; le switch ou
  // la borne où un poste se branche.
  const heberges = new Set((de.get("virtualisation") ?? []).map((e) => e.id));
  const hotes = new Map<string, Equipement>();
  for (const r of vue.relations) {
    const hote = parId.get(r.de);
    if (r.genre === "hebergement" && hote && heberges.has(r.vers)) hotes.set(hote.id, hote);
  }
  const hyperviseurs = vue.equipements.filter((e) => HYPERVISEURS.has(e.type));
  if (heberges.size > 0 && hotes.size === 0 && hyperviseurs[0] && hyperviseurs.length === 1) hotes.set(hyperviseurs[0].id, hyperviseurs[0]);
  const postes = new Set((de.get("postes") ?? []).map((e) => e.id));
  const acces = new Map<string, Equipement>();
  for (const l of vue.liens) {
    for (const [poste, autre] of [
      [l.a.equipement, l.b.equipement],
      [l.b.equipement, l.a.equipement],
    ] as const) {
      const branche = parId.get(autre);
      if (postes.has(poste) && branche && roleDe(branche) === "coeur") acces.set(branche.id, branche);
    }
  }

  const propres = (role: RoleDePage) => de.get(role) ?? [];
  const candidates: { role: RoleDePage; equipements: Equipement[]; quoi: string }[] = [
    { role: "coeur", equipements: propres("coeur"), quoi: enumerer(propres("coeur").map((e) => e.nom)) },
    { role: "serveurs", equipements: propres("serveurs"), quoi: enumerer(propres("serveurs").map((e) => e.nom)) },
    {
      role: "virtualisation",
      equipements: [...hotes.values(), ...propres("virtualisation")],
      quoi:
        hotes.size > 0
          ? `${[...hotes.values()].map((e) => e.nom).join(", ")} et ${heberges.size === 1 ? "sa machine hébergée" : `${hotes.size > 1 ? "leurs" : "ses"} ${heberges.size} machines hébergées`}.`
          : enumerer(propres("virtualisation").map((e) => e.nom)),
    },
    {
      role: "postes",
      equipements: [...acces.values(), ...propres("postes")],
      quoi:
        acces.size > 0
          ? `${postes.size === 1 ? "1 poste" : `${postes.size} postes et périphériques`}, avec ${[...acces.values()].map((e) => e.nom).join(", ")}.`
          : enumerer(propres("postes").map((e) => e.nom)),
    },
  ];
  const pages = candidates
    .filter((c) => (de.get(c.role)?.length ?? 0) > 0 && c.equipements.length >= 2 && c.equipements.length < vue.equipements.length)
    .map((c): PageProposee => ({ role: c.role, nom: NOMS[c.role], equipements: c.equipements.map((e) => e.id), quoi: c.quoi }));
  return {
    page: ici,
    nom: nomDeLaPage(schema, ici),
    equipements: vue.equipements.length,
    cables: vue.liens.length,
    pages: pages.length >= 2 ? pages : [],
  };
}

/** Les équipements d'une page qui ne sont dessinés que sur elle : ce que la revue compte pour proposer de la découper. */
export const seulsSurLaPage = (schema: Schema, page: string): number =>
  schema.equipements.filter((e) => {
    const pages = pagesDeLEquipement(schema, e);
    return pages.length === 1 && pages[0] === page;
  }).length;
