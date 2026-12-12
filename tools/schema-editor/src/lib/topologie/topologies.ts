// Les topologies d'un réseau (rangée 51, reprise) : reconnaître celle d'une page à ses câbles, et la disposition qui lui
// va. Dix noms, ceux du métier : bus, anneau, étoile, étoile étendue, ligne, point à point, maillage partiel, maillage
// complet, arbre, hybride. Tout est calculé ici, sur le poste ; l'assistant, s'il est demandé, ne fait que recommander
// un de ces dix noms, et c'est encore ce module qui place.

import type { Equipement, Point } from "./modele";

export type Topologie = "bus" | "anneau" | "etoile" | "etoile-etendue" | "ligne" | "point-a-point" | "maillage-partiel" | "maillage-complet" | "arbre" | "hybride";

export const TOPOLOGIES: { valeur: Topologie; nom: string; quand: string }[] = [
  { valeur: "point-a-point", nom: "Point à point", quand: "deux équipements, un lien" },
  { valeur: "ligne", nom: "Ligne", quand: "des équipements en chaîne, l'un après l'autre" },
  { valeur: "bus", nom: "Bus", quand: "une dorsale, et des équipements branchés dessus" },
  { valeur: "anneau", nom: "Anneau", quand: "une boucle fermée, chacun relié à ses deux voisins" },
  { valeur: "etoile", nom: "Étoile", quand: "un équipement central, tous les autres reliés à lui" },
  { valeur: "etoile-etendue", nom: "Étoile étendue", quand: "un centre, des switches autour, et leurs équipements" },
  { valeur: "arbre", nom: "Arbre", quand: "des niveaux hiérarchiques : cœur, distribution, accès" },
  { valeur: "maillage-partiel", nom: "Maillage partiel", quand: "plusieurs chemins entre équipements, sans que tous soient reliés" },
  { valeur: "maillage-complet", nom: "Maillage complet", quand: "chaque équipement relié à tous les autres" },
  { valeur: "hybride", nom: "Hybride", quand: "plusieurs de ces formes à la fois, par exemple un arbre au cœur doublé" },
];
export const nomDeLaTopologie = (t: Topologie): string => TOPOLOGIES.find((x) => x.valeur === t)?.nom ?? t;

/** La façon de poser les équipements sur le plan. */
export type Disposition = "hierarchie" | "etoile" | "anneau" | "ligne" | "maillage";
export const DISPOSITIONS: { valeur: Disposition; nom: string; aide: string }[] = [
  { valeur: "hierarchie", nom: "Hiérarchie", aide: "Par niveaux, de l'opérateur aux terminaux : arbre, étoile étendue, hybride" },
  { valeur: "etoile", nom: "Étoile", aide: "Le plus relié au centre, les autres autour" },
  { valeur: "anneau", nom: "Anneau", aide: "En cercle, dans l'ordre de la boucle" },
  { valeur: "ligne", nom: "Ligne ou bus", aide: "La chaîne à l'horizontale, ce qui s'y branche dessous" },
  { valeur: "maillage", nom: "Maillage", aide: "En cercle, pour que chaque lien se voie" },
];
export const nomDeLaDisposition = (d: Disposition): string => DISPOSITIONS.find((x) => x.valeur === d)?.nom ?? d;

/** La disposition qui montre le mieux une topologie. */
export const dispositionDe = (t: Topologie): Disposition =>
  t === "etoile" ? "etoile" : t === "anneau" ? "anneau" : t === "ligne" || t === "bus" || t === "point-a-point" ? "ligne" : t === "maillage-complet" || t === "maillage-partiel" ? "maillage" : "hierarchie";

export type Reconnue = {
  topologie: Topologie;
  /** La forme de base d'un hybride : ce qu'il serait sans ses équipements doublés. */
  base?: Topologie;
  /** Ce qui l'a fait reconnaître, en une phrase. */
  pourquoi: string;
};

type Graphe = Map<string, Set<string>>;

const aretesDe = (g: Graphe) => [...g.values()].reduce((n, v) => n + v.size, 0) / 2;

/** La plus grande partie d'un seul tenant : un équipement sans câble ne décide pas de la topologie. */
function composantePrincipale(g: Graphe): Graphe {
  const vus = new Set<string>();
  let meilleure: string[] = [];
  for (const depart of g.keys()) {
    if (vus.has(depart)) continue;
    const partie = [depart];
    vus.add(depart);
    for (let k = 0; k < partie.length; k++) for (const v of g.get(partie[k] as string) ?? []) if (!vus.has(v)) (vus.add(v), partie.push(v));
    if (partie.length > meilleure.length) meilleure = partie;
  }
  const garde = new Set(meilleure);
  return new Map(meilleure.map((id) => [id, new Set([...(g.get(id) ?? [])].filter((v) => garde.has(v)))]));
}

/** Un arbre, par sa forme : point à point, ligne, étoile, étoile étendue, bus ou arbre. */
function formeDeLArbre(g: Graphe, niveauDe: (id: string) => number): { topologie: Topologie; pourquoi: string } {
  const n = g.size;
  const degres = [...g.values()].map((v) => v.size);
  const maximum = Math.max(...degres);
  if (n === 2) return { topologie: "point-a-point", pourquoi: "deux équipements, un seul lien" };
  if (maximum <= 2) return { topologie: "ligne", pourquoi: "les équipements se suivent en chaîne" };
  if (maximum === n - 1) return { topologie: "etoile", pourquoi: "tout part d'un seul équipement central" };
  // Sans ses feuilles, que reste-t-il ? Un seul équipement : c'était une étoile. Une chaîne : un bus. Une étoile : une
  // étoile étendue.
  const internes = new Map([...g].filter(([, v]) => v.size > 1).map(([id, v]) => [id, new Set([...v].filter((x) => (g.get(x)?.size ?? 0) > 1))] as const));
  const degresInternes = [...internes.values()].map((v) => v.size);
  // Une dorsale de trois a la forme d'une étoile étendue : c'est un bus si ses maillons sont des pairs, de même niveau.
  const dorsale = internes.size >= 3 && Math.max(...degresInternes) <= 2;
  const pairs = new Set([...internes.keys()].map(niveauDe)).size === 1;
  const bus = { topologie: "bus" as const, pourquoi: "une dorsale de plusieurs équipements, les autres branchés dessus" };
  if (dorsale && pairs) return bus;
  if (Math.max(...degresInternes) === internes.size - 1) return { topologie: "etoile-etendue", pourquoi: "un centre, des équipements autour, et ce qui se branche sur eux" };
  return dorsale ? bus : { topologie: "arbre", pourquoi: "plusieurs niveaux, sans boucle" };
}

/**
 * La topologie d'un ensemble d'équipements reliés par des câbles. `niveau` dit le rôle de chacun : deux équipements de
 * même niveau qui ont les mêmes voisins se doublent (deux cœurs, deux serveurs reliés aux deux), et comptent pour un
 * quand on cherche la forme de base d'un hybride.
 */
export function reconnaitre(equipements: readonly Equipement[], cables: readonly (readonly [string, string])[], niveau: (e: Equipement) => number): Reconnue | null {
  const tout: Graphe = new Map(equipements.map((e) => [e.id, new Set<string>()]));
  for (const [a, b] of cables) {
    if (a === b || !tout.has(a) || !tout.has(b)) continue;
    tout.get(a)?.add(b);
    tout.get(b)?.add(a);
  }
  const g = composantePrincipale(tout);
  const n = g.size;
  if (n < 2) return null;
  const m = aretesDe(g);
  const parId = new Map(equipements.map((e) => [e.id, e]));
  const niveauDe = (id: string) => niveau(parId.get(id) as Equipement);
  if (m === n - 1) return formeDeLArbre(g, niveauDe);
  if (n >= 3 && m === (n * (n - 1)) / 2) return { topologie: "maillage-complet", pourquoi: "chaque équipement est relié à tous les autres" };
  if ([...g.values()].every((v) => v.size === 2)) return { topologie: "anneau", pourquoi: "une boucle fermée, chacun relié à ses deux voisins" };

  // Les équipements doublés comptent pour un : reste-t-il un arbre ?
  const chef = new Map<string, string>([...g.keys()].map((id) => [id, id]));
  const chefDe = (id: string): string => (chef.get(id) === id ? id : chefDe(chef.get(id) as string));
  const ids = [...g.keys()];
  let doubles = 0;
  for (const [k, a] of ids.entries()) {
    for (const b of ids.slice(k + 1)) {
      const [va, vb] = [g.get(a) as Set<string>, g.get(b) as Set<string>];
      if (va.size < 2 || niveauDe(a) !== niveauDe(b)) continue;
      const [sansB, sansA] = [[...va].filter((x) => x !== b).sort(), [...vb].filter((x) => x !== a).sort()];
      if (sansB.length === 0 || sansB.join("|") !== sansA.join("|") || chefDe(a) === chefDe(b)) continue;
      chef.set(chefDe(b), chefDe(a));
      doubles++;
    }
  }
  if (doubles > 0) {
    const reduit: Graphe = new Map();
    for (const [id, voisins] of g) {
      const moi = chefDe(id);
      const les = reduit.get(moi) ?? new Set<string>();
      for (const v of voisins) if (chefDe(v) !== moi) les.add(chefDe(v));
      reduit.set(moi, les);
    }
    if (reduit.size >= 3 && aretesDe(reduit) === reduit.size - 1) {
      const base = formeDeLArbre(reduit, niveauDe);
      return { topologie: "hybride", base: base.topologie, pourquoi: `${base.pourquoi}, avec des équipements doublés et reliés deux fois pour la redondance` };
    }
  }
  const feuilles = [...g.values()].some((v) => v.size === 1);
  return feuilles
    ? { topologie: "hybride", base: "maillage-partiel", pourquoi: "un maillage au centre, et des équipements branchés en bout" }
    : { topologie: "maillage-partiel", pourquoi: "plusieurs chemins entre les équipements, sans que tous soient reliés entre eux" };
}

/** Le nom d'une topologie reconnue, sa forme de base comprise : « Hybride (étoile étendue, équipements doublés) ». */
export const nomReconnu = (r: Reconnue): string =>
  r.topologie === "hybride" && r.base ? `Hybride (${nomDeLaTopologie(r.base).toLowerCase()}${r.base === "maillage-partiel" ? " et arbre" : ", équipements doublés"})` : nomDeLaTopologie(r.topologie);

const PAS = 180;

/** L'ordre d'une chaîne ou d'une boucle : de proche en proche, en partant du bout le plus en amont. */
function parcours(ids: readonly string[], voisins: ReadonlyMap<string, readonly string[]>, depart: string): string[] {
  const ordre: string[] = [];
  const vus = new Set<string>();
  const aller = (id: string) => {
    vus.add(id);
    ordre.push(id);
    for (const v of voisins.get(id) ?? []) if (!vus.has(v)) aller(v);
  };
  aller(depart);
  for (const id of ids) if (!vus.has(id)) aller(id);
  return ordre;
}

/**
 * Les places d'une disposition qui n'est pas la hiérarchie : étoile, anneau, ligne ou maillage, autour du milieu des
 * équipements à ranger. `amont` range du plus en amont (l'opérateur) au plus en aval.
 */
export function placer(disposition: Exclude<Disposition, "hierarchie">, libres: readonly Equipement[], cables: readonly (readonly [string, string])[], amont: (e: Equipement) => number): Map<string, Point> {
  const ids = new Set(libres.map((e) => e.id));
  const voisins = new Map<string, string[]>(libres.map((e) => [e.id, []]));
  for (const [a, b] of cables) {
    if (a === b || !ids.has(a) || !ids.has(b)) continue;
    voisins.get(a)?.push(b);
    voisins.get(b)?.push(a);
  }
  const degre = (e: Equipement) => voisins.get(e.id)?.length ?? 0;
  const tries = [...libres].sort((x, y) => amont(x) - amont(y) || x.position.x - y.position.x || x.id.localeCompare(y.id));
  const centre = { x: Math.round(libres.reduce((s, e) => s + e.position.x, 0) / libres.length), y: Math.round(libres.reduce((s, e) => s + e.position.y, 0) / libres.length) };
  const places = new Map<string, Point>();
  const enCercle = (ordre: readonly string[]) => {
    const rayon = Math.max(170, Math.round((ordre.length * PAS) / (2 * Math.PI)));
    ordre.forEach((id, k) => {
      const angle = -Math.PI / 2 + (2 * Math.PI * k) / ordre.length;
      places.set(id, { x: Math.round(centre.x + rayon * Math.cos(angle)), y: Math.round(centre.y + rayon * Math.sin(angle)) });
    });
  };
  if (disposition === "etoile") {
    const moyeu = [...tries].sort((x, y) => degre(y) - degre(x))[0] as Equipement;
    places.set(moyeu.id, centre);
    // Les voisins du moyeu d'abord, puis ce qui se branche sur eux, juste après eux sur le cercle.
    const autour = parcours(tries.map((e) => e.id), voisins, moyeu.id).filter((id) => id !== moyeu.id);
    enCercle(autour);
    return places;
  }
  const bouts = tries.filter((e) => degre(e) === 1);
  const depart = (bouts[0] ?? tries[0]) as Equipement;
  if (disposition === "anneau" || disposition === "maillage") {
    enCercle(parcours(tries.map((e) => e.id), voisins, depart.id));
    return places;
  }
  // Ligne ou bus : la dorsale (ce qui a plus d'un voisin, ou tout s'il n'y a qu'une chaîne) à l'horizontale, les bouts dessous.
  const dorsale = tries.filter((e) => degre(e) > 1);
  const chaine = dorsale.length >= 2 && dorsale.length < tries.length && bouts.length > 2 ? dorsale : tries;
  const dansLaChaine = new Set(chaine.map((e) => e.id));
  const entreEux = new Map([...voisins].filter(([id]) => dansLaChaine.has(id)).map(([id, v]) => [id, v.filter((x) => dansLaChaine.has(x))] as const));
  const premier = chaine.find((e) => (entreEux.get(e.id)?.length ?? 0) <= 1) ?? (chaine[0] as Equipement);
  const ordre = parcours(chaine.map((e) => e.id), entreEux, premier.id);
  // La place de chaque maillon dépend de ce qui pend dessous : chacun a la largeur de ses branchés.
  const branches = new Map(ordre.map((id) => [id, tries.filter((e) => !dansLaChaine.has(e.id) && (voisins.get(e.id) ?? [])[0] === id)] as const));
  const largeur = (id: string) => Math.max(1, branches.get(id)?.length ?? 0);
  const total = ordre.reduce((s, id) => s + largeur(id), 0);
  let x = centre.x - ((total - 1) * PAS) / 2;
  for (const id of ordre) {
    const l = largeur(id);
    const milieu = x + ((l - 1) * PAS) / 2;
    places.set(id, { x: Math.round(milieu), y: centre.y });
    (branches.get(id) ?? []).forEach((e, k) => places.set(e.id, { x: Math.round(x + k * PAS), y: centre.y + 150 }));
    x += l * PAS;
  }
  // Ce qui n'a aucun câble : une rangée à part, dessous.
  tries.filter((e) => !places.has(e.id)).forEach((e, k) => places.set(e.id, { x: Math.round(centre.x + k * PAS), y: centre.y + 300 }));
  return places;
}
