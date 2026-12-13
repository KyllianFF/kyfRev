// Le trafic et son relais (rangée 58) : par où chaque équipement joint l'extérieur, et par où il passe une fois la panne
// tombée. Rien n'est écrit dans le schéma : c'est un calcul, que le plan montre en calque, comme la simulation de panne.
//
// Le chemin est déduit des câbles (choix M1) : le plus court vers l'extérieur (à défaut le cœur), et à égalité celui de
// l'ordre du schéma. Le schéma ne sait rien de HSRP, de STP ni du routage : le réseau réel peut en choisir un autre. On
// parle donc de « relais », jamais d'un protocole.

import type { Schema } from "./modele";
import { type Contexte, contexteDe, etatDe } from "./simulation";

/** Le chemin d'un équipement : les équipements traversés, de lui jusqu'au repère, et les câbles empruntés. */
export type Chemin = { equipements: string[]; cables: string[] };

type Arbre = {
  /** Pour chaque équipement joint : le câble qu'il emprunte, et l'équipement d'après, vers le repère. */
  vers: Map<string, { cable: string; suivant: string }>;
  sources: Set<string>;
};

/** L'arbre des plus courts chemins vers le repère, câbles et équipements tombés retirés. Sans repère : rien. */
function arbreDe(contexte: Contexte, pannes: ReadonlySet<string>): Arbre {
  const etat = etatDe(contexte, pannes);
  const vers: Arbre["vers"] = new Map();
  const sources = new Set(contexte.repere === "reste" ? [] : contexte.sources.filter((s) => !etat.arretes.has(s.id)).map((s) => s.id));
  const vus = new Set(sources);
  const file = [...sources];
  for (let i = 0; i < file.length; i++) {
    const ici = file[i] as string;
    for (const l of contexte.liens) {
      const [a, b] = [l.a.equipement, l.b.equipement];
      const voisin = a === ici ? b : b === ici ? a : null;
      if (voisin === null || vus.has(voisin) || pannes.has(l.id) || etat.arretes.has(voisin)) continue;
      vus.add(voisin);
      vers.set(voisin, { cable: l.id, suivant: ici });
      file.push(voisin);
    }
  }
  return { vers, sources };
}

function cheminDans(arbre: Arbre, id: string): Chemin | null {
  if (arbre.sources.has(id)) return { equipements: [id], cables: [] };
  const chemin: Chemin = { equipements: [id], cables: [] };
  for (let pas = arbre.vers.get(id); pas; pas = arbre.vers.get(pas.suivant)) {
    chemin.cables.push(pas.cable);
    chemin.equipements.push(pas.suivant);
  }
  return chemin.cables.length > 0 ? chemin : null;
}

/** Un équipement dont le chemin a changé : par qui il passait, et qui prend le relais. */
export type Relaye = { id: string; avant: string; par: string; chemin: Chemin };

export type Trafic = {
  /** Le chemin de chaque équipement joint, repère compris. */
  chemins: Map<string, Chemin>;
  /** Les câbles empruntés, avec l'équipement vers lequel le trafic y va (le bout du côté de l'extérieur). */
  sens: Map<string, string>;
  /** Les câbles en service entre deux équipements joints, que personne n'emprunte : le secours. */
  secours: Set<string>;
  /** Ceux dont le chemin a changé avec la panne, dans l'ordre du schéma. */
  relayes: Relaye[];
  /** Les équipements qui prennent le relais. */
  relais: Set<string>;
  /** Ceux qui gardent leur chemin, sans compter le repère ni ce qui est tombé. */
  inchanges: string[];
  /** Vrai s'il n'y a ni extérieur ni cœur sur la page : aucun chemin à montrer. */
  sansRepere: boolean;
};

/** Le trafic de la page, ces éléments tombés ; sans panne, le trafic de tous les jours et ses secours. */
export function traficDe(schema: Schema, pannes: readonly string[] = []): Trafic {
  const contexte = contexteDe(schema);
  const tombes = new Set(pannes);
  const [avant, apres] = [arbreDe(contexte, new Set()), arbreDe(contexte, tombes)];
  const sens = new Map<string, string>();
  for (const pas of apres.vers.values()) sens.set(pas.cable, pas.suivant);
  const joint = (id: string) => apres.sources.has(id) || apres.vers.has(id);
  const secours = new Set(contexte.liens.filter((l) => !sens.has(l.id) && !tombes.has(l.id) && joint(l.a.equipement) && joint(l.b.equipement)).map((l) => l.id));
  const relayes: Relaye[] = [];
  const inchanges: string[] = [];
  const chemins = new Map<string, Chemin>();
  for (const e of contexte.equipements) {
    const chemin = tombes.has(e.id) ? null : cheminDans(apres, e.id);
    if (chemin) chemins.set(e.id, chemin);
  }
  for (const e of contexte.equipements) {
    if (tombes.has(e.id) || apres.sources.has(e.id)) continue;
    const [hier, chemin] = [cheminDans(avant, e.id), cheminDans(apres, e.id)];
    if (!hier || !chemin) continue;
    if (hier.cables.join() === chemin.cables.join()) {
      inchanges.push(e.id);
      continue;
    }
    // Le premier équipement que le nouveau chemin a de neuf prend le relais ; le premier que l'ancien avait de plus le tenait.
    const par = chemin.equipements.find((id) => !hier.equipements.includes(id)) ?? (chemin.equipements[1] as string);
    const tenait = hier.equipements.find((id) => !chemin.equipements.includes(id)) ?? (hier.equipements[1] as string);
    relayes.push({ id: e.id, avant: tenait, par, chemin });
  }
  return { chemins, sens, secours, relayes, relais: new Set(tombes.size > 0 ? relayes.map((r) => r.par) : []), inchanges, sansRepere: contexte.repere === "reste" };
}

const liste = (noms: readonly string[], max = 3) =>
  noms.length <= max ? noms.join(", ") : `${noms.slice(0, max).join(", ")} et ${noms.length - max} autre${noms.length - max > 1 ? "s" : ""}`;

export type CarteDeRelais = { genre: "relayes" | "inchanges"; cle: string; nombre: number; titre: string; detail: string; chemin?: string; objets: string[] };

/** Les cartes du tiroir : les relayés, groupés par relais, avec leur nouveau chemin écrit en clair ; puis les inchangés. */
export function cartesDuRelais(schema: Schema, trafic: Trafic, pannes: readonly string[]): CarteDeRelais[] {
  const nom = (id: string) => schema.equipements.find((e) => e.id === id)?.nom ?? "?";
  const groupes = new Map<string, Relaye[]>();
  for (const r of trafic.relayes) groupes.set(`${r.avant}>${r.par}`, [...(groupes.get(`${r.avant}>${r.par}`) ?? []), r]);
  const cartes: CarteDeRelais[] = [...groupes].map(([cle, groupe]) => {
    const premier = groupe[0] as Relaye;
    const n = groupe.length;
    return {
      genre: "relayes",
      cle,
      nombre: n,
      titre: `${liste(groupe.map((r) => nom(r.id)))} : relayé${n > 1 ? "s" : ""}`,
      detail: `${n > 1 ? "Passaient" : "Passait"} par ${nom(premier.avant)}, ${n > 1 ? "passent" : "passe"} par ${nom(premier.par)}.`,
      chemin: premier.chemin.equipements.map(nom).join(" → "),
      objets: [...groupe.map((r) => r.id), premier.par],
    };
  });
  if (pannes.length > 0 && trafic.inchanges.length > 0) {
    const n = trafic.inchanges.length;
    const tombes = pannes.map((id) => schema.equipements.find((e) => e.id === id)?.nom ?? "ce câble");
    cartes.push({
      genre: "inchanges",
      cle: "inchanges",
      nombre: n,
      titre: `${liste(trafic.inchanges.map(nom))} : inchangé${n > 1 ? "s" : ""}`,
      detail: `${n > 1 ? "Leur" : "Son"} chemin ne passait pas par ${liste(tombes)}.`,
      objets: trafic.inchanges,
    });
  }
  return cartes;
}

/** Ce qui couvrirait un équipement coupé : dit seulement quand il n'a qu'un câble. */
export function couvertureDe(schema: Schema, id: string): string | null {
  const cables = contexteDe(schema).liens.filter((l) => l.a.equipement === id || l.b.equipement === id);
  if (cables.length !== 1) return null;
  const l = cables[0] as (typeof cables)[number];
  const autre = l.a.equipement === id ? l.b.equipement : l.a.equipement;
  return `Un seul câble, vers ${schema.equipements.find((e) => e.id === autre)?.nom ?? "?"} : un second, vers un autre équipement, le couvrirait.`;
}

/** Le trafic de ces équipements seuls : leurs chemins restent allumés, le reste s'éteint (une carte du tiroir cliquée). */
export function traficDeCeuxLa(trafic: Trafic, ids: readonly string[]): Pick<Trafic, "sens" | "secours" | "relais"> {
  const cables = new Set(ids.flatMap((id) => trafic.chemins.get(id)?.cables ?? []));
  return { sens: new Map([...trafic.sens].filter(([cable]) => cables.has(cable))), secours: new Set(), relais: new Set([...trafic.relais].filter((id) => ids.includes(id))) };
}

/** La limite du calcul, dite une fois dans le tiroir. */
export const LIMITE_DU_RELAIS = "Chemins déduits des câbles : le réseau réel peut en choisir un autre (HSRP, STP, routage).";

/** Au-delà de ce nombre de câbles empruntés, les tirets ne bougent plus : des flèches fixes donnent le sens (58B). */
export const CABLES_ANIMES_MAX = 150;

/**
 * La pointe de flèche qui donne le sens du trafic quand rien ne bouge (animations réduites, plan chargé) : un triangle
 * au milieu du dernier segment parcouru. `versLaFin` : le trafic va du premier point du tracé vers le dernier.
 */
export function flecheDuTrafic(trace: readonly { x: number; y: number }[], versLaFin: boolean): string {
  const points = versLaFin ? trace : [...trace].reverse();
  const [a, b] = [points[points.length - 2], points[points.length - 1]];
  if (!a || !b) return "";
  const longueur = Math.hypot(b.x - a.x, b.y - a.y);
  if (longueur < 1) return "";
  const [ux, uy] = [(b.x - a.x) / longueur, (b.y - a.y) / longueur];
  const [mx, my] = [(a.x + b.x) / 2 + ux * 5, (a.y + b.y) / 2 + uy * 5];
  const n = (v: number) => v.toFixed(1);
  return `M${n(mx)} ${n(my)}L${n(mx - ux * 10 - uy * 5)} ${n(my - uy * 10 + ux * 5)}L${n(mx - ux * 10 + uy * 5)} ${n(my - uy * 10 - ux * 5)}Z`;
}
