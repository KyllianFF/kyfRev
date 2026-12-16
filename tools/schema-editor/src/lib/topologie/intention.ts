// L'intention (rangée 55) : ce que « Sécuriser » ajoute à un schéma se dit en six opérations, sans aucune coordonnée.
// L'assistant, ou les règles de l'application, disent quoi ajouter et à quoi le relier ; tout ce fichier fait le reste :
// il vérifie chaque opération contre le schéma, refuse ce qui ne tient pas en disant pourquoi, puis pose les équipements
// d'après leur rôle, en n'écartant que les voisins qui gênent. Rien de ce que l'assistant écrit ne décide d'une place.

import { definition, typeConnu } from "./catalogue";
import type { Equipement, Extremite, Lien, Point, Relation, Schema } from "./modele";
import { equipementDe, nouvelId } from "./modele";
import { ajouterInterface, connecter, creerEquipement, interfaceIndisponible, rebrancher, relier } from "./operations";
import { strateDe } from "./reorganiser";

/** Les six opérations, et rien d'autre. */
export const OPERATIONS = ["ajouter", "inserer", "doubler", "zone", "vlan", "relier"] as const;
/** Au-delà, les opérations d'une intention ne sont pas lues. */
export const OPERATIONS_MAX = 12;
const NOM_MAX = 40;
const MEMBRES_MAX = 4;

/** Une opération telle que l'assistant l'écrit : des noms, jamais d'identifiant ni de place. */
export type OperationProposee = {
  op: string;
  type?: string;
  nom?: string;
  role?: string;
  /** « inserer », « relier », ou « doubler » un lien : les deux équipements, par leur nom. */
  entre?: readonly string[];
  /** « doubler » : le nom de l'équipement à doubler, ou « lien ». */
  quoi?: string;
  mode?: string;
  relie_a?: readonly string[];
  derriere?: string;
  membres?: readonly { type?: string; nom?: string }[];
  usage?: string;
  raison?: string;
};

/** Où poser un ajout quand son rôle ne suffit pas à le dire : à côté de son appui, ou au-dessus. */
type Indice = { genre: "cote"; sens: -1 | 1; pas: number } | { genre: "dessus" };
type RelationVoulue = Pick<Relation, "genre"> & { de?: string; vers?: string; nom?: string };

/** Une opération vérifiée : les équipements y sont désignés par leur identifiant. */
export type Operation =
  | { op: "ajouter"; type: string; nom: string; role: string; relieA: string[]; description: string; indice?: Indice; relations?: RelationVoulue[] }
  | { op: "inserer"; type: string; nom: string; role: string; entre: [string, string]; amont?: string; description: string; sansContournement: boolean }
  | { op: "doubler"; quoi: string; nom: string; role: string; mode: string; voisins?: string[]; entreEux?: string; relations?: RelationVoulue[]; paire: boolean }
  | { op: "doubler-lien"; entre: [string, string]; nom: string; role: string; description: string }
  | { op: "zone"; nom: string; derriere: string; membres: { type: string; nom: string; role: string }[]; description: string }
  | { op: "vlan"; nom: string; description: string; numero: number }
  | { op: "relier"; entre: [string, string]; description: string };

// --- Lire le schéma ---------------------------------------------------------------------------------------------------

export const estExterieur = (e: Equipement) => definition(e.type).categorie === "contexte";
export const liensDe = (schema: Schema, id: string) => schema.liens.filter((l) => l.a.equipement === id || l.b.equipement === id);
export const voisinDe = (l: Lien, id: string) => (l.a.equipement === id ? l.b.equipement : l.a.equipement);
const lienEntre = (schema: Schema, a: string, b: string) => liensDe(schema, a).find((l) => voisinDe(l, a) === b);
const eq = (schema: Schema, id: string) => equipementDe(schema, id) as Equipement;
const enZone = (schema: Schema, id: string) => schema.groupes.some((g) => g.membres.includes(id));

/** Ceux qui doublent un équipement : la haute disponibilité déclarée avec lui. */
export function jumeauxDe(schema: Schema, id: string): Equipement[] {
  return schema.relations
    .filter((r) => r.genre === "haute-disponibilite" && (r.de === id || r.vers === id))
    .flatMap((r) => equipementDe(schema, r.de === id ? r.vers : r.de) ?? []);
}

// --- Vérifier ---------------------------------------------------------------------------------------------------------

const net = (texte: unknown, max = NOM_MAX): string => (typeof texte === "string" ? texte.replace(/\s+/g, " ").trim().slice(0, max) : "");
const cite = (nom: string) => `« ${nom} »`;

/** Ce qu'une opération ajoute, en quelques mots : le titre de sa carte, qu'elle soit gardée ou refusée. */
export function titreDeLOperation(p: OperationProposee): string {
  const [nom, entre] = [net(p.nom), (p.entre ?? []).map((n) => net(n)).filter(Boolean)];
  const type = typeConnu(net(p.type)) ? ` (${definition(net(p.type)).nom.toLowerCase()})` : "";
  switch (p.op) {
    case "ajouter":
      return `${cite(nom || "?")}${type}`;
    case "inserer":
      return `${cite(nom || "?")}${type}, en coupure`;
    case "doubler":
      return net(p.quoi).toLowerCase() === "lien" ? `Un second lien entre ${entre.map(cite).join(" et ") || "?"}` : `Un double de ${cite(net(p.quoi) || "?")}`;
    case "zone":
      return `Une zone ${cite(nom || "?")}`;
    case "vlan":
      return `Un VLAN ${cite(nom || "?")}`;
    case "relier":
      return `Un câble entre ${entre.map(cite).join(" et ") || "?"}`;
    default:
      return `Opération ${cite(net(p.op) || "?")}`;
  }
}

/** Une opération que l'application ne dessinera pas, et pourquoi. */
export type Refus = { refus: string };
export const estUnRefus = (x: Operation | Refus): x is Refus => "refus" in x;

/**
 * Lit une opération de l'assistant contre le schéma tel qu'il est : chaque nom doit désigner un équipement, un seul ;
 * chaque type doit être au catalogue ; ce qui est créé ne doit pas déjà exister. Tout champ inconnu (une position, une
 * adresse) est ignoré sans être lu.
 */
export function verifier(schema: Schema, p: OperationProposee): Operation | Refus {
  const trouver = (nom: unknown): Equipement | Refus => {
    const voulu = net(nom).toLowerCase();
    const trouves = voulu ? schema.equipements.filter((e) => e.nom.trim().toLowerCase() === voulu) : [];
    if (trouves.length === 1) return trouves[0] as Equipement;
    return { refus: trouves.length > 1 ? `Plusieurs équipements s'appellent ${cite(net(nom))}.` : `${cite(net(nom) || "?")} n'est pas sur le schéma.` };
  };
  const neuf = (nom: string): Refus | null => {
    if (!nom) return { refus: "Il lui manque un nom." };
    return schema.equipements.some((e) => e.nom.trim().toLowerCase() === nom.toLowerCase()) ? { refus: `${cite(nom)} existe déjà.` } : null;
  };
  const connu = (type: string): Refus | null => (typeConnu(type) ? null : { refus: `Le type ${cite(type || "?")} n'est pas au catalogue.` });
  const deux = (noms: readonly string[] | undefined, relies: boolean): [Equipement, Equipement] | Refus => {
    if (!Array.isArray(noms) || noms.length !== 2) return { refus: "Il faut dire entre quels deux équipements." };
    const [a, b] = [trouver(noms[0]), trouver(noms[1])];
    if ("refus" in a) return a;
    if ("refus" in b) return b;
    if (a.id === b.id) return { refus: "Les deux bouts sont le même équipement." };
    if (relies && !lienEntre(schema, a.id, b.id)) return { refus: `${cite(a.nom)} et ${cite(b.nom)} ne sont pas reliés.` };
    return [a, b];
  };
  const [type, nom, role] = [net(p.type), net(p.nom), net(p.role, 80)];
  switch (p.op) {
    case "ajouter": {
      const appuis = (Array.isArray(p.relie_a) ? p.relie_a : []).slice(0, MEMBRES_MAX).map(trouver);
      const refus = connu(type) ?? neuf(nom) ?? appuis.find((a): a is Refus => "refus" in a) ?? (appuis.length === 0 ? { refus: "Il n'est relié à rien." } : null);
      if (refus) return refus;
      return { op: "ajouter", type, nom, role, relieA: [...new Set((appuis as Equipement[]).map((e) => e.id))], description: "" };
    }
    case "inserer": {
      const bouts = deux(p.entre, true);
      const refus = connu(type) ?? neuf(nom) ?? ("refus" in bouts ? bouts : null);
      if (refus) return refus;
      const [a, b] = bouts as [Equipement, Equipement];
      return { op: "inserer", type, nom, role, entre: [a.id, b.id], description: "", sansContournement: type === "pare-feu" || /\bips\b/i.test(`${nom} ${role}`) };
    }
    case "doubler": {
      if (net(p.quoi).toLowerCase() === "lien") {
        const bouts = deux(p.entre, true);
        if ("refus" in bouts) return bouts;
        const exterieur = bouts.some(estExterieur);
        const refus = exterieur && nom ? neuf(nom) : null;
        if (refus) return refus;
        return { op: "doubler-lien", entre: [bouts[0].id, bouts[1].id], nom, role, description: "" };
      }
      const original = trouver(p.quoi);
      if ("refus" in original) return original;
      const second = nom || `${original.nom}-2`;
      const refus = neuf(second);
      if (refus) return refus;
      return { op: "doubler", quoi: original.id, nom: second, role, mode: net(p.mode), paire: true };
    }
    case "zone": {
      const porteur = trouver(p.derriere);
      if ("refus" in porteur) return porteur;
      if (!nom) return { refus: "Il lui manque un nom." };
      if (schema.groupes.some((g) => g.nom.toLowerCase().startsWith(nom.toLowerCase()))) return { refus: `La zone ${cite(nom)} existe déjà.` };
      const membres = (Array.isArray(p.membres) ? p.membres : []).slice(0, MEMBRES_MAX).map((m) => ({ type: net(m?.type), nom: net(m?.nom), role: "" }));
      if (membres.length === 0) return { refus: "Une zone a besoin d'au moins un équipement." };
      if (new Set(membres.map((m) => m.nom.toLowerCase())).size !== membres.length) return { refus: "Deux de ses équipements portent le même nom." };
      for (const m of membres) {
        const refus = connu(m.type) ?? neuf(m.nom);
        if (refus) return refus;
      }
      return { op: "zone", nom, derriere: porteur.id, membres, description: "" };
    }
    case "vlan": {
      if (!nom) return { refus: "Il lui manque un nom." };
      if (schema.vlans.some((v) => v.nom.toLowerCase().startsWith(nom.toLowerCase()))) return { refus: `Le VLAN ${cite(nom)} existe déjà.` };
      return { op: "vlan", nom, description: net(p.usage, 120), numero: 100 };
    }
    case "relier": {
      const bouts = deux(p.entre, false);
      if ("refus" in bouts) return bouts;
      return { op: "relier", entre: [bouts[0].id, bouts[1].id], description: "" };
    }
    default:
      return { refus: "Cette opération n'existe pas : ajouter, insérer, doubler, zone, VLAN ou relier." };
  }
}

// --- Placer -----------------------------------------------------------------------------------------------------------

/** L'écart entre deux équipements d'un même rang, et la hauteur d'un rang ouvert pour une insertion. */
export const ECART = 150;
export const RANG = 160;

const surLaPage = (schema: Schema, page: string | undefined) => schema.equipements.filter((e) => e.page === page);
const prisPar = (schema: Schema, p: Point, page: string | undefined, dx = ECART - 30, dy = ECART - 50): Equipement[] =>
  surLaPage(schema, page).filter((e) => Math.abs(e.position.x - p.x) < dx && Math.abs(e.position.y - p.y) < dy);

/**
 * La place la plus proche de `voulue` où rien n'est posé, en s'écartant vers la droite puis vers le bas : le dernier
 * recours, quand ni le rang ni l'appui ne disent où aller.
 */
function placeLibre(schema: Schema, voulue: Point, page: string | undefined): Point {
  for (let tour = 0; tour < 40; tour++) {
    for (const [dx, dy] of [[tour, 0], [-tour, 0], [tour, 1], [-tour, 1]] as const) {
      const p = { x: Math.round(voulue.x + dx * ECART), y: Math.round(voulue.y + dy * ECART) };
      if (prisPar(schema, p, page).length === 0) return p;
    }
  }
  return voulue;
}

/** La distance d'un point à un segment. */
function distanceAuSegment(p: Point, a: Point, b: Point): number {
  const [dx, dy] = [b.x - a.x, b.y - a.y];
  const t = dx === 0 && dy === 0 ? 0 : Math.max(0, Math.min(1, ((p.x - a.x) * dx + (p.y - a.y) * dy) / (dx * dx + dy * dy)));
  return Math.hypot(p.x - (a.x + t * dx), p.y - (a.y + t * dy));
}

/** Le tracé d'un câble : ses deux bouts et ses points de passage. */
const traceDe = (schema: Schema, l: Lien): Point[] => [eq(schema, l.a.equipement).position, ...l.points, eq(schema, l.b.equipement).position];

/** Un équipement posé là serait sur un câble de la page. */
function surUnCable(schema: Schema, p: Point, page: string | undefined): boolean {
  return schema.liens.some((l) => {
    if (eq(schema, l.a.equipement).page !== page || eq(schema, l.b.equipement).page !== page) return false;
    const trace = traceDe(schema, l);
    return trace.slice(1).some((b, k) => distanceAuSegment(p, trace[k] as Point, b) < 45);
  });
}

/** Un équipement posé là serait dans le cadre d'une zone, sans en être. */
const dansUneZone = (schema: Schema, p: Point, page: string | undefined) =>
  schema.groupes.some((g) => g.page === page && p.x > g.position.x - 30 && p.x < g.position.x + g.taille.largeur + 30 && p.y > g.position.y - 30 && p.y < g.position.y + g.taille.hauteur + 30);

/** Entre deux places d'un même rang, quelqu'un est posé : un câble tiré de l'une à l'autre lui passerait dessus. */
const enjambe = (schema: Schema, a: Point, b: Point, page: string | undefined) =>
  a.y === b.y && surLaPage(schema, page).some((e) => Math.abs(e.position.y - a.y) < 50 && e.position.x > Math.min(a.x, b.x) + 30 && e.position.x < Math.max(a.x, b.x) - 30);

/**
 * La place d'un ajout « à côté » de son appui : sur son rang, dans le sens voulu, si rien n'y est et si son câble n'y
 * enjambe personne ; sinon en biais, au-dessus puis au-dessous, puis de l'autre côté. Jamais sur un câble ni dans le
 * cadre d'une zone. En dernier recours seulement, plus loin sur le rang.
 */
function aCoteDe(schema: Schema, depuis: Point, sens: -1 | 1, pas: number, page: string | undefined): Point {
  const cotes: (-1 | 1)[] = [sens, sens > 0 ? -1 : 1];
  const essais = cotes.flatMap((c) => [[c * pas, 0], [c * pas, -1], [c * pas, 1], ...(pas > 1 ? [[c, -1], [c, 1]] : [])] as [number, number][]);
  for (const [kx, ky] of essais) {
    const p = { x: Math.round(depuis.x + kx * ECART), y: Math.round(depuis.y + ky * ECART) };
    if (prisPar(schema, p, page).length === 0 && !dansUneZone(schema, p, page) && !surUnCable(schema, p, page) && !enjambe(schema, depuis, p, page)) return p;
  }
  return surLeRang(schema, depuis, sens, pas, page);
}

/** Sur le rang de `depuis`, la première place libre en s'éloignant dans un sens, à partir de `pas` écarts. */
function surLeRang(schema: Schema, depuis: Point, sens: -1 | 1, pas: number, page: string | undefined): Point {
  for (let k = pas; k < pas + 12; k++) {
    const p = { x: Math.round(depuis.x + sens * k * ECART), y: depuis.y };
    if (prisPar(schema, p, page).length === 0) return p;
  }
  return placeLibre(schema, { x: depuis.x + sens * pas * ECART, y: depuis.y }, page);
}

/** Les équipements posés dans le cadre d'une zone, membres ou non. */
const dansLeCadre = (schema: Schema, g: Schema["groupes"][number]) =>
  schema.equipements.filter(
    (e) => e.page === g.page && e.position.x >= g.position.x && e.position.x <= g.position.x + g.taille.largeur && e.position.y >= g.position.y && e.position.y <= g.position.y + g.taille.hauteur,
  );

/**
 * Fait de la place sous `seuil` sur une page : tout ce qui est plus bas descend de `dy` (équipements, zones, notes,
 * points de passage des câbles). Une zone ne s'allonge que si elle tient des équipements des deux côtés du seuil.
 */
export function faireLaPlace(schema: Schema, seuil: number, dy: number, page: string | undefined): void {
  const ici = (x: { page?: string }) => x.page === page;
  const descendre = (p: Point) => {
    if (p.y >= seuil) p.y += dy;
  };
  for (const g of schema.groupes.filter(ici)) {
    if (g.position.y >= seuil) g.position.y += dy;
    else if (g.position.y + g.taille.hauteur > seuil) {
      const dedans = dansLeCadre(schema, g);
      const [dessus, dessous] = [dedans.some((e) => e.position.y < seuil), dedans.some((e) => e.position.y >= seuil)];
      if (dessous && dessus) g.taille.hauteur += dy;
      else if (dessous) g.position.y += dy;
    }
  }
  const sur = new Set(schema.equipements.filter(ici).map((e) => e.id));
  for (const e of schema.equipements.filter(ici)) descendre(e.position);
  for (const n of schema.annotations.filter(ici)) {
    descendre(n.position);
    if (n.vers) descendre(n.vers);
  }
  for (const l of schema.liens) if (sur.has(l.a.equipement)) l.points.forEach(descendre);
  for (const x of schema.relations) if (sur.has(x.de)) x.points.forEach(descendre);
}

/**
 * Fait de la place à droite de `seuil` sur une page : tout ce qui est plus à droite s'écarte de `dx` (équipements,
 * zones, notes, points de passage des câbles). Une zone ne s'élargit que si elle tient des équipements des deux côtés.
 */
export function faireLaPlaceDeCote(schema: Schema, seuil: number, dx: number, page: string | undefined): void {
  const ici = (x: { page?: string }) => x.page === page;
  const pousser = (p: Point) => {
    if (p.x >= seuil) p.x += dx;
  };
  for (const g of schema.groupes.filter(ici)) {
    if (g.position.x >= seuil) g.position.x += dx;
    else if (g.position.x + g.taille.largeur > seuil) {
      const dedans = dansLeCadre(schema, g);
      const [avant, apres] = [dedans.some((e) => e.position.x < seuil), dedans.some((e) => e.position.x >= seuil)];
      if (avant && apres) g.taille.largeur += dx;
      else if (apres) g.position.x += dx;
    }
  }
  const sur = new Set(schema.equipements.filter(ici).map((e) => e.id));
  for (const e of schema.equipements.filter(ici)) if (!e.verrou) pousser(e.position);
  for (const n of schema.annotations.filter(ici)) {
    pousser(n.position);
    if (n.vers) pousser(n.vers);
  }
  for (const l of schema.liens) if (sur.has(l.a.equipement)) l.points.forEach(pousser);
  for (const x of schema.relations) if (sur.has(x.de)) x.points.forEach(pousser);
}

/** La largeur d'un nom sous son icône, à peu près : de quoi écarter deux voisins pour que leurs noms ne se touchent pas. */
const largeurDuNom = (nom: string) => nom.length * 8;
/** L'écart entre deux voisins de rang : celui de la grille, ou plus si leurs noms sont longs. */
export const ecartPour = (a: string, b: string) => Math.max(ECART, Math.ceil(((largeurDuNom(a) + largeurDuNom(b)) / 2 + 30) / 10) * 10);

/** Écarte de `dx` des équipements et ce qui va avec eux : la zone dont tout le contenu bouge, les points de leurs câbles. */
function ecarter(schema: Schema, ids: ReadonlySet<string>, dx: number): void {
  if (ids.size === 0 || dx === 0) return;
  const zones = schema.groupes.filter((g) => {
    const dedans = [...new Set([...dansLeCadre(schema, g).map((e) => e.id), ...g.membres])];
    return dedans.length > 0 && dedans.every((id) => ids.has(id));
  });
  for (const g of zones) g.position.x += dx;
  for (const e of schema.equipements) if (ids.has(e.id)) e.position.x += dx;
  for (const l of schema.liens) if (ids.has(l.a.equipement) && ids.has(l.b.equipement)) for (const p of l.points) p.x += dx;
}

/**
 * Ceux qui doivent bouger avec `premiers` quand on les écarte dans un sens : le reste de leur colonne (à l'aplomb, à
 * moins de deux rangs) et ce qui est plus loin sur leur rang, pour que rien ne se retrouve posé sur un autre.
 */
function avecEux(schema: Schema, premiers: readonly Equipement[], sens: -1 | 1, page: string | undefined): Set<string> {
  const pousses = new Map(premiers.map((e) => [e.id, e]));
  let grandi = true;
  while (grandi) {
    grandi = false;
    for (const e of surLaPage(schema, page)) {
      if (pousses.has(e.id) || e.verrou) continue;
      const suit = [...pousses.values()].some(
        (p) =>
          (Math.abs(e.position.x - p.position.x) < 60 && Math.abs(e.position.y - p.position.y) < 220) ||
          (Math.abs(e.position.y - p.position.y) < 70 && (e.position.x - p.position.x) * sens > 0),
      );
      if (suit) {
        pousses.set(e.id, e);
        grandi = true;
      }
    }
  }
  return new Set(pousses.keys());
}

/** Ce qu'une suite d'opérations a déjà posé : ce qui n'est pas encore écrit peut se recentrer, pas le reste. */
export type Chantier = { nouveaux: Set<string> };

/**
 * La place d'un équipement en coupure entre `haut` et ce qu'il y a sous lui : au milieu d'un rang libre, qu'on ouvre en
 * faisant descendre le dessous s'il n'y en a pas. Sans dessus ni dessous (un plan dessiné de côté) : le milieu des deux.
 */
function enCoupure(schema: Schema, haut: Equipement, bas: Equipement): Point {
  if (Math.abs(bas.position.y - haut.position.y) < 70 && bas.page === haut.page) {
    // Un plan dessiné de côté : les deux sont sur un rang. La colonne s'ouvre entre eux, ce qui est plus à droite s'écarte.
    const [gauche, droite] = haut.position.x <= bas.position.x ? [haut, bas] : [bas, haut];
    const manque = 2 * ECART - (droite.position.x - gauche.position.x);
    if (manque > 0) faireLaPlaceDeCote(schema, droite.position.x - 1, manque, haut.page);
    const milieu = { x: Math.round((gauche.position.x + droite.position.x) / 2), y: Math.round((gauche.position.y + droite.position.y) / 2) };
    return prisPar(schema, milieu, haut.page).length === 0 ? milieu : placeLibre(schema, milieu, haut.page);
  }
  const dessous = [bas, ...liensDe(schema, haut.id).map((l) => eq(schema, voisinDe(l, haut.id)))].filter((e) => !estExterieur(e) && e.page === haut.page && e.position.y > haut.position.y + 40);
  if (bas.position.y <= haut.position.y + 40 || dessous.length === 0) {
    return placeLibre(schema, { x: (haut.position.x + bas.position.x) / 2, y: (haut.position.y + bas.position.y) / 2 }, haut.page);
  }
  // Un rang et demi suffit à loger un équipement ; en dessous, on en ouvre deux.
  const ecart = Math.min(...dessous.map((e) => e.position.y)) - haut.position.y;
  const ouvert = ecart < 1.5 * RANG ? 2 * RANG : ecart;
  if (ouvert > ecart) faireLaPlace(schema, haut.position.y + 40, ouvert - ecart, haut.page);
  // À l'aplomb de ce qui est au-dessus : d'une paire, son milieu.
  const paire = [haut, ...jumeauxDe(schema, haut.id).filter((j) => Math.abs(j.position.y - haut.position.y) < 70)];
  const voulue = { x: Math.round(paire.reduce((x, e) => x + e.position.x, 0) / paire.length), y: Math.round(haut.position.y + ouvert / 2) };
  if (prisPar(schema, voulue, haut.page).length === 0) return voulue;
  // Le rang existait mais la place est prise : un rang de plus s'ouvre, plutôt que de se poser sur un autre.
  faireLaPlace(schema, voulue.y - 40, RANG, haut.page);
  return voulue;
}

/** Les voisins câblés d'un équipement qui sont sur son rang, d'un côté. */
const voisinsDeRang = (schema: Schema, e: Equipement, sens: -1 | 1) =>
  liensDe(schema, e.id)
    .map((l) => eq(schema, voisinDe(l, e.id)))
    .filter((v) => v.page === e.page && Math.abs(v.position.y - e.position.y) < 70 && (v.position.x - e.position.x) * sens > 0);

/**
 * La place d'un double : à côté de l'original, sur son rang, à l'écart de son nom. À droite, sauf si un câble de
 * l'original court sur le rang de ce côté-là seulement : le double se poserait dessus. Si l'original vient d'être posé
 * par cette même suite d'opérations, la paire se recentre sur sa place ; sinon il ne bouge pas. Ce qui occupait la
 * place s'écarte.
 */
function aCoteDeLOriginal(schema: Schema, original: Equipement, chantier: Chantier, recentrer: boolean, nom: string): Point {
  const page = original.page;
  const ecart = ecartPour(original.nom, `${nom} (prévu)`);
  const sens: -1 | 1 = voisinsDeRang(schema, original, 1).length > 0 && voisinsDeRang(schema, original, -1).length === 0 ? -1 : 1;
  if (recentrer && chantier.nouveaux.has(original.id) && prisPar(schema, { x: original.position.x - (sens * ecart) / 2, y: original.position.y }, page).every((e) => e.id === original.id)) {
    original.position.x -= (sens * ecart) / 2;
  }
  const voulue = { x: original.position.x + sens * ecart, y: original.position.y };
  const genants = prisPar(schema, voulue, page, ecart - 30).filter((e) => e.id !== original.id && !e.verrou);
  if (genants.length > 0) {
    const pres = sens > 0 ? Math.min(...genants.map((e) => e.position.x)) : Math.max(...genants.map((e) => e.position.x));
    ecarter(schema, avecEux(schema, genants, sens, page), voulue.x + sens * ECART - pres);
  }
  return prisPar(schema, voulue, page).some((e) => e.id !== original.id) ? placeLibre(schema, voulue, page) : voulue;
}

/**
 * Le câble d'un double vers un voisin de l'original ne lui passe pas dessus : il reprend le tracé du câble d'origine,
 * décalé d'un rien. Sans tracé à reprendre, « cabler » lui a déjà fait contourner ce qui est sur son rang.
 */
function detourner(schema: Schema, lien: Lien, original: Equipement, second: Equipement, voisin: Equipement): void {
  const modele = lienEntre(schema, original.id, voisin.id);
  if (modele && modele.points.length > 0) {
    const decalage = second.position.x < original.position.x ? -16 : 16;
    const points = modele.points.map((p) => ({ x: p.x + decalage, y: p.y + 16 }));
    lien.points = modele.a.equipement === original.id ? points : points.reverse();
    return;
  }
}

/** Les zones dont un membre vient d'être posé ou déplacé s'agrandissent pour le contenir ; aucune ne rétrécit. */
function contenir(schema: Schema, touches: ReadonlySet<string>): void {
  for (const g of schema.groupes) {
    if (!g.membres.some((id) => touches.has(id))) continue;
    // Un membre qui tient déjà dans le cadre n'y change rien : seuls ceux qui en sortent le font grandir.
    const dedans = (p: Point) => p.x > g.position.x + 30 && p.x < g.position.x + g.taille.largeur - 30 && p.y > g.position.y + 20 && p.y < g.position.y + g.taille.hauteur - 20;
    const places = g.membres.flatMap((id) => (equipementDe(schema, id) ? [eq(schema, id).position] : [])).filter((p) => !dedans(p));
    if (places.length === 0) continue;
    const [x0, y0] = [Math.min(g.position.x, ...places.map((p) => p.x - 90)), Math.min(g.position.y, ...places.map((p) => p.y - 70))];
    const [x1, y1] = [Math.max(g.position.x + g.taille.largeur, ...places.map((p) => p.x + 90)), Math.max(g.position.y + g.taille.hauteur, ...places.map((p) => p.y + 80))];
    g.position = { x: x0, y: y0 };
    g.taille = { largeur: x1 - x0, hauteur: y1 - y0 };
  }
}

/** Le rang d'un équipement d'après son seul type : ce que « Réorganiser » en ferait. */
const strateDuType = (type: string) => strateDe({ type } as Equipement);

/**
 * La place d'un ajout d'après son rôle : sur le rang de ses semblables, au plus près de son appui ; sans semblable sur
 * la page, un rang au-dessus ou au-dessous de l'appui, selon qu'il est plus près de l'extérieur ou des terminaux.
 */
function selonLeRole(schema: Schema, type: string, appui: Equipement): Point {
  const page = appui.page;
  const [strate, celleDeLAppui] = [strateDuType(type), strateDe(appui)];
  if (strate === celleDeLAppui) return surLeRang(schema, appui.position, 1, 1, page);
  const semblables = surLaPage(schema, page).filter((e) => e.id !== appui.id && strateDe(e) === strate && !enZone(schema, e.id));
  const proche = semblables.sort((a, b) => Math.abs(a.position.x - appui.position.x) - Math.abs(b.position.x - appui.position.x))[0];
  // Un semblable sur le rang même de l'appui (des serveurs de côté) ne dit pas où est leur rang.
  const y = proche && Math.abs(proche.position.y - appui.position.y) > 70 ? proche.position.y : appui.position.y + (strate > celleDeLAppui ? ECART : -ECART);
  const voulue = { x: appui.position.x, y };
  if (prisPar(schema, voulue, page).length === 0) return voulue;
  const [droite, gauche] = [surLeRang(schema, voulue, 1, 1, page), surLeRang(schema, voulue, -1, 1, page)];
  return Math.abs(gauche.x - voulue.x) < Math.abs(droite.x - voulue.x) ? gauche : droite;
}

const LARGEUR_ZONE = 180;
const HAUTEUR_ZONE = 170;
const PAS_DANS_LA_ZONE = 100;
/** De l'équipement qui porte une zone au milieu de celle-ci. */
const RECUL_DE_ZONE = 2 * ECART;

/**
 * Le cadre d'une zone neuve derrière `porteur` : du côté où rien ne gêne, à droite d'abord ; si les deux côtés sont
 * pris, à droite, et la colonne qui gêne s'écarte juste ce qu'il faut. Rend la place du premier membre.
 */
function placeDeZone(schema: Schema, porteur: Equipement, membres: number): { premier: Point; cadre: { x: number; y: number; largeur: number; hauteur: number } } {
  const page = porteur.page;
  const paire = [porteur, ...jumeauxDe(schema, porteur.id).filter((j) => Math.abs(j.position.y - porteur.position.y) < 70)];
  const hauteur = HAUTEUR_ZONE + (membres - 1) * PAS_DANS_LA_ZONE;
  const cadreDe = (sens: -1 | 1) => {
    const bord = sens > 0 ? Math.max(...paire.map((e) => e.position.x)) : Math.min(...paire.map((e) => e.position.x));
    const milieu = bord + sens * RECUL_DE_ZONE;
    return { x: milieu - LARGEUR_ZONE / 2, y: porteur.position.y - 80 - (membres - 1) * PAS_DANS_LA_ZONE, largeur: LARGEUR_ZONE, hauteur };
  };
  const genantsDe = (c: ReturnType<typeof cadreDe>) =>
    surLaPage(schema, page).filter((e) => e.position.x > c.x - 70 && e.position.x < c.x + c.largeur + 70 && e.position.y > c.y - 50 && e.position.y < c.y + c.hauteur + 50);
  const [droite, gauche] = [cadreDe(1), cadreDe(-1)];
  const sens = genantsDe(droite).length === 0 || genantsDe(gauche).length > 0 ? 1 : -1;
  const cadre = sens > 0 ? droite : gauche;
  const genants = genantsDe(cadre).filter((e) => !e.verrou);
  if (genants.length > 0) {
    // Seul ce qui est du côté où l'on pousse peut s'écarter ; le reste (du côté du porteur) reste, la zone se pose plus loin.
    const bord = Math.min(...genants.map((e) => e.position.x));
    ecarter(schema, avecEux(schema, genants, 1, page), cadre.x + cadre.largeur + 90 - bord);
  }
  return { premier: { x: cadre.x + LARGEUR_ZONE / 2, y: porteur.position.y }, cadre };
}

// --- Dessiner ---------------------------------------------------------------------------------------------------------

function prevu(schema: Schema, chantier: Chantier, type: string, nom: string, place: Point, modele: Equipement, role: string): Equipement {
  const e = creerEquipement(schema, type, { x: Math.round(place.x), y: Math.round(place.y) });
  e.nom = schema.equipements.some((x) => x.id !== e.id && x.nom === nom) ? `${nom} (prévu)` : nom;
  e.statut = "prevu";
  if (role) e.role = role;
  if (modele.page) e.page = modele.page;
  chantier.nouveaux.add(e.id);
  return e;
}

/** Un port où brancher un câble : le premier libre, sinon un nouveau. */
function port(schema: Schema, e: Equipement): Extremite {
  const libre = e.interfaces.find((i) => interfaceIndisponible(schema, { equipement: e.id, interface: i.id }) === null);
  return { equipement: e.id, interface: (libre ?? ajouterInterface(schema, e.id)).id };
}

/**
 * Tire un câble prévu. S'il devait passer tout droit sur un autre équipement (ils sont trois sur un rang, ou dans une
 * colonne), il le contourne : par le dessus sur un rang, par la droite dans une colonne.
 */
function cabler(schema: Schema, a: Equipement, b: Equipement, description: string): Lien {
  const lien = connecter(schema, port(schema, a), port(schema, b), { statut: "prevu", ...(description ? { description } : {}) });
  const dessous = surLaPage(schema, a.page).filter((e) => e.id !== a.id && e.id !== b.id && b.page === a.page && distanceAuSegment(e.position, a.position, b.position) < 40);
  if (dessous.length === 0) return lien;
  const deRang = Math.abs(a.position.y - b.position.y) < 70;
  if (!deRang && Math.abs(a.position.x - b.position.x) >= 70) return lien;
  const long = (e: Equipement) => (deRang ? (e.position.x - a.position.x) * Math.sign(b.position.x - a.position.x) : (e.position.y - a.position.y) * Math.sign(b.position.y - a.position.y));
  const tries = dessous.sort((x, y) => long(x) - long(y));
  const [premier, dernier] = [tries[0] as Equipement, tries[tries.length - 1] as Equipement];
  const detour = (e: Equipement) => (deRang ? { x: e.position.x, y: e.position.y - 70 } : { x: e.position.x + 80, y: e.position.y });
  lien.points = premier.id === dernier.id ? [detour(premier)] : [detour(premier), detour(dernier)];
  return lien;
}

function vlanLibre(schema: Schema, voulu: number): number {
  let n = voulu;
  while (schema.vlans.some((v) => v.numero === n)) n++;
  return n;
}

function declarer(schema: Schema, relations: readonly RelationVoulue[] | undefined, moi: string): void {
  for (const r of relations ?? []) relier(schema, { genre: r.genre, de: r.de ?? moi, vers: r.vers ?? moi, statut: "prevu", ...(r.nom ? { nom: r.nom } : {}) });
}

/** Écrit une opération vérifiée sur le schéma : ce qu'elle ajoute est « prévu », sans adresse, et placé ici. */
export function executer(schema: Schema, o: Operation, chantier: Chantier): void {
  const avant = new Map(schema.equipements.map((e) => [e.id, `${e.position.x},${e.position.y}`]));
  ecrire(schema, o, chantier);
  contenir(schema, new Set(schema.equipements.filter((e) => avant.get(e.id) !== `${e.position.x},${e.position.y}`).map((e) => e.id)));
}

/** Le double rejoint la zone de son original. */
function avecLOriginal(schema: Schema, original: Equipement, second: Equipement): void {
  schema.groupes.find((g) => g.membres.includes(original.id))?.membres.push(second.id);
}

function ecrire(schema: Schema, o: Operation, chantier: Chantier): void {
  switch (o.op) {
    case "ajouter": {
      const appuis = o.relieA.map((id) => eq(schema, id));
      // À côté d'une paire (le bastion des deux pare-feu), du côté voulu : à côté de celui de la paire qui est de ce
      // côté-là. Depuis l'autre, il partait en biais par-dessus son jumeau.
      const indice = o.indice;
      const appui = (indice?.genre === "cote" ? appuis.reduce((a, b) => (b.page === a.page && b.position.x * indice.sens > a.position.x * indice.sens ? b : a)) : appuis[0]) as Equipement;
      const zone = schema.groupes.find((g) => g.membres.includes(appui.id));
      let place: Point;
      if (o.indice?.genre === "cote") place = aCoteDe(schema, appui.position, o.indice.sens, o.indice.pas, appui.page);
      else if (o.indice?.genre === "dessus") place = placeLibre(schema, { x: appui.position.x, y: appui.position.y - ECART }, appui.page);
      else if (zone) {
        // Relié à un équipement d'une zone : il y entre, au-dessus de lui, et la zone grandit vers le haut.
        const haut = Math.min(...zone.membres.map((id) => eq(schema, id).position.y));
        place = { x: appui.position.x, y: haut - PAS_DANS_LA_ZONE };
        zone.position.y -= PAS_DANS_LA_ZONE;
        zone.taille.hauteur += PAS_DANS_LA_ZONE;
      } else place = selonLeRole(schema, o.type, appui);
      const e = prevu(schema, chantier, o.type, o.nom, place, appui, o.role);
      if (zone && !o.indice) zone.membres.push(e.id);
      for (const a of appuis) cabler(schema, a, e, o.description);
      declarer(schema, o.relations, e.id);
      return;
    }
    case "inserer": {
      const [a, b] = [eq(schema, o.entre[0]), eq(schema, o.entre[1])];
      // L'amont : celui qui touche l'extérieur, sinon le plus haut des deux.
      const versDehors = (e: Equipement) => liensDe(schema, e.id).some((l) => estExterieur(eq(schema, voisinDe(l, e.id))));
      const [amont, aval] = o.amont ? (o.amont === a.id ? [a, b] : [b, a]) : versDehors(a) !== versDehors(b) ? (versDehors(a) ? [a, b] : [b, a]) : a.position.y <= b.position.y ? [a, b] : [b, a];
      const lien = lienEntre(schema, amont.id, aval.id) as Lien;
      // Rien ne contourne un pare-feu ni une prévention en coupure : les autres câbles de l'amont vers l'intérieur
      // (pour un pare-feu), ou vers les semblables de l'aval (les deux cœurs), passent aussi par lui.
      const autres = !o.sansContournement
        ? []
        : liensDe(schema, amont.id).filter((l) => {
            const v = eq(schema, voisinDe(l, amont.id));
            if (l.id === lien.id || estExterieur(v)) return false;
            return o.type === "pare-feu" ? true : v.id !== aval.id && strateDe(v) === strateDe(aval) && !enZone(schema, v.id);
          });
      const nouveau = prevu(schema, chantier, o.type, o.nom, enCoupure(schema, amont, aval), amont, o.role);
      // Entre deux équipements d'une même zone, il en est aussi.
      schema.groupes.find((g) => g.membres.includes(amont.id) && g.membres.includes(aval.id))?.membres.push(nouveau.id);
      // Les câbles tirés en parallèle entre les deux (un agrégat) passent tous par lui : aucun ne le contourne.
      const paralleles = o.sansContournement ? liensDe(schema, amont.id).filter((l) => l.id !== lien.id && voisinDe(l, amont.id) === aval.id) : [];
      for (const l of [lien, ...paralleles]) {
        rebrancher(schema, l.id, l.a.equipement === aval.id ? "a" : "b", port(schema, nouveau));
        l.points = [];
        cabler(schema, nouveau, aval, o.description);
      }
      for (const l of autres) rebrancher(schema, l.id, l.a.equipement === amont.id ? "a" : "b", port(schema, nouveau));
      return;
    }
    case "doubler": {
      const original = eq(schema, o.quoi);
      const voisins = o.voisins ?? [...new Set(liensDe(schema, original.id).map((l) => voisinDe(l, original.id)))];
      const second = prevu(schema, chantier, original.type, o.nom, aCoteDeLOriginal(schema, original, chantier, o.paire, o.nom), original, o.role);
      avecLOriginal(schema, original, second);
      if (o.paire) relier(schema, { genre: "haute-disponibilite", de: original.id, vers: second.id, statut: "prevu", ...(o.mode ? { nom: o.mode } : {}) });
      if (o.entreEux) cabler(schema, original, second, o.entreEux);
      for (const id of voisins) detourner(schema, cabler(schema, second, eq(schema, id), "Lien doublé"), original, second, eq(schema, id));
      declarer(schema, o.relations, second.id);
      return;
    }
    case "doubler-lien": {
      const [a, b] = [eq(schema, o.entre[0]), eq(schema, o.entre[1])];
      if (estExterieur(a) === estExterieur(b)) {
        cabler(schema, a, b, o.description || "Second lien, à agréger au premier");
        return;
      }
      // Un second accès : un autre opérateur, à côté du premier, relié au même équipement.
      const [acces, sortie] = estExterieur(a) ? [a, b] : [b, a];
      const second = prevu(schema, chantier, acces.type, o.nom || "Second accès WAN", aCoteDeLOriginal(schema, acces, chantier, false, o.nom || "Second accès WAN"), acces, o.role || "Second opérateur");
      cabler(schema, second, sortie, o.description || "Second lien WAN, par un autre opérateur");
      return;
    }
    case "zone": {
      const porteur = eq(schema, o.derriere);
      const { premier, cadre } = placeDeZone(schema, porteur, o.membres.length);
      const membres = o.membres.map((m, k) => prevu(schema, chantier, m.type, m.nom, { x: premier.x, y: premier.y - k * PAS_DANS_LA_ZONE }, porteur, m.role));
      const tete = membres[0] as Equipement;
      for (const p of [porteur, ...jumeauxDe(schema, porteur.id)]) cabler(schema, p, tete, o.description);
      for (const m of membres.slice(1)) cabler(schema, tete, m, "");
      schema.groupes.push({
        id: nouvelId("g"),
        ...(porteur.page ? { page: porteur.page } : {}),
        nom: `${o.nom} (prévue)`,
        genre: "zone",
        membres: membres.map((m) => m.id),
        position: { x: cadre.x, y: cadre.y },
        taille: { largeur: cadre.largeur, hauteur: cadre.hauteur },
      });
      return;
    }
    case "vlan":
      schema.vlans.push({ id: nouvelId("v"), numero: vlanLibre(schema, o.numero), nom: `${o.nom} (prévu)`, ...(o.description ? { description: o.description } : {}), sousReseaux: [] });
      return;
    case "relier":
      cabler(schema, eq(schema, o.entre[0]), eq(schema, o.entre[1]), o.description);
  }
}
