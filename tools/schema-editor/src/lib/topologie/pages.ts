// Les pages d'un schéma (30A) : comme dans draw.io, un schéma peut avoir plusieurs plans (Étage 1, Étage 2,
// Salle serveurs…), en onglets sous le plan. Chaque équipement, cadre et annotation est sur une page ; un câble
// suit ses équipements, et un câble dont les deux bouts sont sur deux pages se dessine sur chacune en renvoi
// (« → Étage 2 · SW-Étage2 · 1/48 ») : c'est la bonne pratique des plans en plusieurs feuilles, chaque bout
// garde son port.
//
// Un schéma sans pages en a une, implicite, d'identifiant vide : il ne change pas d'un octet tant qu'on n'en
// ajoute pas une deuxième. Les vues (Physique, Logique…) valent pour la page montrée ; le plan IP et le
// diagnostic regardent tout le schéma.
//
// Un équipement peut être dessiné sur plusieurs pages (52F) : une vue d'ensemble et la page de son rôle, ou les
// deux pages qu'il relie. C'est le même équipement, il n'existe qu'une fois ; seules sa place et le tracé de ses
// câbles changent d'une page à l'autre. `page` et `position` disent sa présence sur une page, `ailleurs` les
// autres. L'éditeur garde le schéma « tourné » vers la page qu'il montre (`projeter`) : tout ce qui lit ou écrit
// `position` travaille alors sur la bonne page sans rien savoir des présences. Le fichier, lui, est toujours
// tourné vers la première page de chacun : il ne dépend pas de la page regardée en dernier.

import {
  CLES_ETIQUETTE,
  CLES_RENVOI,
  type CleRenvoi,
  type Equipement,
  equipementDe,
  FORMAT,
  FORMAT_PAGES,
  type Groupe,
  interfaceDe,
  type Lien,
  nouvelId,
  type Page,
  type Point,
  type PosesDuLien,
  type Presence,
  type Schema,
  type TraceAilleurs,
} from "./modele";
import { collerEquipements, copierEquipements, Refus, retirerEquipements } from "./operations";

/** Le nom de la page d'un schéma qui n'en déclare pas. */
export const NOM_PREMIERE_PAGE = "Page 1";
/** Un nom de page, au plus. */
export const NOM_PAGE_MAX = 80;

type SurUnePage = { page?: string };

/** Le schéma a-t-il plusieurs pages (des onglets à montrer, un renvoi possible) ? */
export const aPlusieursPages = (schema: Pick<Schema, "pages">): boolean => (schema.pages?.length ?? 0) >= 2;

/** Les pages, dans l'ordre des onglets ; un schéma qui n'en déclare pas en a une, d'identifiant vide. */
export function pagesDe(schema: Pick<Schema, "pages">): Page[] {
  return schema.pages && schema.pages.length > 0 ? schema.pages : [{ id: "", nom: NOM_PREMIERE_PAGE }];
}

const premiere = (schema: Pick<Schema, "pages">): string => pagesDe(schema)[0]?.id ?? "";

/** `page` si le schéma l'a, sinon sa première page. */
export function pageValide(schema: Pick<Schema, "pages">, page: string | undefined): string {
  return pagesDe(schema).some((p) => p.id === page) ? (page ?? "") : premiere(schema);
}

/** La page d'un équipement, d'un cadre ou d'une annotation. */
export function pageDeLElement(schema: Pick<Schema, "pages">, element: SurUnePage): string {
  return aPlusieursPages(schema) ? pageValide(schema, element.page) : premiere(schema);
}

/** La page d'un objet du schéma (équipement, cadre, annotation, câble ou relation) ; rien s'il n'existe pas. */
export function pageDeLObjet(schema: Schema, id: string): string | undefined {
  const element =
    schema.equipements.find((e) => e.id === id) ??
    schema.groupes.find((g) => g.id === id) ??
    schema.annotations.find((n) => n.id === id);
  if (element) return pageDeLElement(schema, element);
  const lien = schema.liens.find((l) => l.id === id);
  const relation = schema.relations.find((r) => r.id === id);
  const bout = lien?.a.equipement ?? relation?.de;
  const autre = lien?.b.equipement ?? relation?.vers;
  const equipement = bout ? equipementDe(schema, bout) : undefined;
  if (!equipement) return undefined;
  // Un trait se montre là où il est dessiné : sur une page de ses deux bouts, celle du premier si elle en est.
  const sienne = pageDeLElement(schema, equipement);
  const dessine = pagesCommunes(schema, equipement, autre ? equipementDe(schema, autre) : undefined);
  return dessine.length === 0 || dessine.includes(sienne) ? sienne : dessine[0];
}

// --- Présences : un équipement sur plusieurs pages (52F) ---------------------------------------------------

/** Les pages où un équipement est dessiné : la sienne d'abord, puis ses autres présences. */
export function pagesDeLEquipement(schema: Pick<Schema, "pages">, equipement: SurUnePage & { ailleurs?: Presence[] }): string[] {
  const sienne = pageDeLElement(schema, equipement);
  if (!equipement.ailleurs?.length || !aPlusieursPages(schema)) return [sienne];
  const connues = new Set(pagesDe(schema).map((p) => p.id));
  const pages = [sienne];
  for (const p of equipement.ailleurs) if (connues.has(p.page) && !pages.includes(p.page)) pages.push(p.page);
  return pages;
}

/** L'équipement est-il dessiné sur cette page ? */
export const estSurLaPage = (schema: Pick<Schema, "pages">, equipement: SurUnePage & { ailleurs?: Presence[] }, page: string): boolean =>
  pagesDeLEquipement(schema, equipement).includes(page);

/** Sa place sur une de ses pages ; rien s'il n'y est pas. */
export function placeSurLaPage(schema: Pick<Schema, "pages">, equipement: Equipement, page: string): Point | undefined {
  if (pageDeLElement(schema, equipement) === page) return equipement.position;
  return aPlusieursPages(schema) ? equipement.ailleurs?.find((p) => p.page === page)?.position : undefined;
}

/** Les pages où deux équipements sont tous les deux : celles où leur câble se dessine en entier, dans l'ordre des onglets. */
function pagesCommunes(schema: Pick<Schema, "pages">, a: Equipement | undefined, b: Equipement | undefined): string[] {
  if (!a || !b) return [];
  const [pa, pb] = [pagesDeLEquipement(schema, a), pagesDeLEquipement(schema, b)];
  if (pa.length === 1 && pb.length === 1) return pa[0] === pb[0] ? pa : [];
  return pagesDe(schema)
    .map((p) => p.id)
    .filter((p) => pa.includes(p) && pb.includes(p));
}

/** Un câble ou une relation, pour ce qui est de son tracé. */
type Trait = {
  pageDuTrace?: string;
  ailleurs?: TraceAilleurs[];
  courbure?: number;
  points: Point[];
  palier?: Lien["palier"];
  poses?: PosesDuLien;
};

/** Le tracé qu'un trait porte, à ranger sous le nom de sa page. La place de ses renvois n'en fait pas partie. */
function traceDe(trait: Trait, page: string): TraceAilleurs {
  const poses: NonNullable<TraceAilleurs["poses"]> = {};
  for (const cle of CLES_ETIQUETTE) {
    const pose = trait.poses?.[cle];
    if (pose) poses[cle] = pose;
  }
  return {
    page,
    ...(trait.courbure === undefined ? {} : { courbure: trait.courbure }),
    points: trait.points,
    ...(trait.palier ? { palier: trait.palier } : {}),
    ...(Object.keys(poses).length > 0 ? { poses } : {}),
  };
}

/** Un tracé sans rien de réglé (ni point de passage, ni courbure, ni palier, ni étiquette placée) : il ne se garde pas. */
const sansReglage = (trace: TraceAilleurs): boolean => trace.points.length === 0 && trace.courbure === undefined && !trace.palier && !trace.poses;

/** Donne à un trait le tracé d'une page (ou le tracé par défaut, sans rien de réglé) ; ses renvois gardent leur place. */
function poserTrace(trait: Trait, trace: TraceAilleurs | undefined): void {
  trait.points = trace?.points ?? [];
  if (trace?.courbure === undefined) delete trait.courbure;
  else trait.courbure = trace.courbure;
  if (trace?.palier) trait.palier = trace.palier;
  else delete trait.palier;
  const poses: PosesDuLien = { ...(trace?.poses ?? {}) };
  for (const cle of CLES_RENVOI) {
    const pose = trait.poses?.[cle];
    if (pose) poses[cle] = pose;
  }
  if (Object.keys(poses).length > 0) trait.poses = poses;
  else delete trait.poses;
}

/** Les traits du schéma, avec leurs deux bouts. */
const traitsDe = (schema: Schema): [Trait, string, string][] => [
  ...schema.liens.map((l): [Trait, string, string] => [l, l.a.equipement, l.b.equipement]),
  ...schema.relations.map((r): [Trait, string, string] => [r as Trait, r.de, r.vers]),
];

/** Un schéma d'une seule page n'a ni présences ni tracés par page. */
export function oublierLesPresences(schema: Schema): void {
  for (const e of schema.equipements) if (e.ailleurs) delete e.ailleurs;
  for (const [t] of traitsDe(schema)) {
    if (t.pageDuTrace !== undefined) delete t.pageDuTrace;
    if (t.ailleurs) delete t.ailleurs;
  }
}

/**
 * Tourne le schéma vers une page : chaque équipement qui y est dessiné y prend sa place (`page`, `position`), sa
 * présence d'avant passe dans `ailleurs` ; de même le tracé de chaque câble et relation dessinés sur cette page.
 * Rien d'autre ne change, et tourner deux fois vers la même page ne fait rien. Au passage, ce qui ne tient plus (une
 * présence sur une page disparue, le tracé d'une page où le câble ne se dessine plus) est oublié. `auteur` : la
 * page où viennent d'être tracés les câbles qui n'en disent encore aucune.
 */
export function projeter(schema: Schema, page?: string, auteur?: string): void {
  if (!aPlusieursPages(schema)) {
    oublierLesPresences(schema);
    return;
  }
  const ici = pageValide(schema, page);
  const ordre = pagesDe(schema).map((p) => p.id);
  const rang = (p: string) => ordre.indexOf(p);
  let partages = false;
  for (const e of schema.equipements) {
    if (!e.ailleurs) continue;
    const sienne = pageDeLElement(schema, e);
    const vues = new Set([sienne]);
    const gardees = e.ailleurs.filter((p) => rang(p.page) >= 0 && !vues.has(p.page) && Boolean(vues.add(p.page)));
    const la = gardees.findIndex((p) => p.page === ici);
    if (la >= 0) {
      const [presence] = gardees.splice(la, 1) as [Presence];
      gardees.push({ page: sienne, position: e.position });
      e.page = ici;
      e.position = presence.position;
    }
    if (gardees.length === 0) delete e.ailleurs;
    else if (la >= 0 || gardees.length !== e.ailleurs.length) e.ailleurs = gardees.sort((x, y) => rang(x.page) - rang(y.page));
    partages ||= gardees.length > 0;
  }
  const parId = new Map(schema.equipements.map((e) => [e.id, e]));
  for (const [t, a, b] of traitsDe(schema)) {
    if (!partages && t.pageDuTrace === undefined && !t.ailleurs) continue;
    const communes = pagesCommunes(schema, parId.get(a), parId.get(b));
    if (communes.length < 2) {
      // Dessiné sur une seule page (ou en renvoi) : un seul tracé, celui de cette page.
      const seule = communes[0];
      if (seule !== undefined && t.pageDuTrace !== undefined && t.pageDuTrace !== seule) poserTrace(t, t.ailleurs?.find((x) => x.page === seule));
      if (t.pageDuTrace !== undefined) delete t.pageDuTrace;
      if (t.ailleurs) delete t.ailleurs;
      continue;
    }
    let sienne = t.pageDuTrace;
    if (sienne === undefined) sienne = auteur !== undefined && communes.includes(auteur) ? auteur : (communes[0] as string);
    else if (!communes.includes(sienne)) {
      sienne = communes[0] as string;
      poserTrace(t, t.ailleurs?.find((x) => x.page === sienne));
    }
    const vues = new Set([sienne]);
    let autres = (t.ailleurs ?? []).filter((x) => communes.includes(x.page) && !vues.has(x.page) && Boolean(vues.add(x.page)) && !sansReglage(x));
    const change = communes.includes(ici) && sienne !== ici;
    if (change) {
      const la = autres.find((x) => x.page === ici);
      autres = autres.filter((x) => x.page !== ici);
      const quittee = traceDe(t, sienne);
      if (!sansReglage(quittee)) autres.push(quittee);
      poserTrace(t, la);
      sienne = ici;
    }
    if (t.pageDuTrace !== sienne) t.pageDuTrace = sienne;
    if (autres.length === 0) {
      if (t.ailleurs) delete t.ailleurs;
    } else if (change || autres.length !== (t.ailleurs?.length ?? 0)) t.ailleurs = autres.sort((x, y) => rang(x.page) - rang(y.page));
  }
}

/**
 * Le schéma tel qu'il s'écrit : chaque équipement tourné vers la première de ses pages, chaque trait vers la première
 * où il se dessine. Le fichier ne dépend donc pas de la page que l'éditeur montrait.
 */
export function rangerLesPresences(schema: Schema): void {
  if (!aPlusieursPages(schema)) {
    oublierLesPresences(schema);
    return;
  }
  if (!schema.equipements.some((e) => e.ailleurs) && !traitsDe(schema).some(([t]) => t.pageDuTrace !== undefined || t.ailleurs)) return;
  for (const p of [...pagesDe(schema)].reverse()) projeter(schema, p.id);
}

/** Les identifiants de pages cités par les présences et les tracés, passés par `ref` (des identifiants refaits). */
export function renommerLesPagesDesPresences(schema: Schema, ref: (page: string) => string): void {
  for (const e of schema.equipements) for (const p of e.ailleurs ?? []) p.page = ref(p.page);
  for (const [t] of traitsDe(schema)) {
    if (t.pageDuTrace !== undefined) t.pageDuTrace = ref(t.pageDuTrace);
    for (const x of t.ailleurs ?? []) x.page = ref(x.page);
  }
}

/** Le schéma a-t-il un équipement dessiné sur plusieurs pages (il s'écrit alors au format 4) ? */
export const aDesPresences = (schema: Schema): boolean => aPlusieursPages(schema) && schema.equipements.some((e) => (e.ailleurs?.length ?? 0) > 0);

/** Le nom d'une page. */
export const nomDeLaPage = (schema: Pick<Schema, "pages">, id: string): string =>
  pagesDe(schema).find((p) => p.id === id)?.nom ?? NOM_PREMIERE_PAGE;

/** Le nombre d'équipements de chaque page (pour les onglets). */
export function equipementsParPage(schema: Schema): Map<string, number> {
  const compte = new Map(pagesDe(schema).map((p) => [p.id, 0]));
  for (const e of schema.equipements) {
    for (const page of pagesDeLEquipement(schema, e)) compte.set(page, (compte.get(page) ?? 0) + 1);
  }
  return compte;
}

/**
 * Le schéma vu d'une page : ses équipements, cadres et annotations, les câbles et relations entre eux, leurs
 * agrégats. Les objets sont ceux du schéma (pas des copies) : les déplacer déplace ceux du schéma. Un schéma
 * d'une seule page est rendu tel quel.
 *
 * Un équipement qui est aussi sur cette page sans que le schéma soit tourné vers elle (52F) est rendu en copie, à sa
 * place d'ici, et ses câbles avec leur tracé d'ici : de quoi dessiner n'importe quelle page. La page que l'éditeur
 * montre, vers laquelle il a tourné le schéma, n'a que les objets du schéma.
 */
export function surLaPage(schema: Schema, page?: string): Schema {
  if (!aPlusieursPages(schema)) return schema;
  const ici = pageValide(schema, page);
  const surCettePage = (element: SurUnePage) => pageDeLElement(schema, element) === ici;
  const equipements: Equipement[] = [];
  let copies = false;
  for (const e of schema.equipements) {
    if (surCettePage(e)) equipements.push(e);
    else {
      const presence = e.ailleurs?.find((p) => p.page === ici);
      if (presence) {
        copies = true;
        equipements.push({ ...e, page: ici, position: presence.position });
      }
    }
  }
  const ids = new Set(equipements.map((e) => e.id));
  const parId = new Map(schema.equipements.map((e) => [e.id, e]));
  // Le tracé d'ici : celui que le trait porte si c'est sa page, sinon celui qu'il garde pour elle (ou aucun réglage).
  const dIci = <T extends Trait>(trait: T, a: string, b: string): T => {
    if (!copies && trait.pageDuTrace === undefined) return trait;
    const communes = pagesCommunes(schema, parId.get(a), parId.get(b));
    if (communes.length < 2 || (trait.pageDuTrace ?? communes[0]) === ici) return trait;
    const copie = { ...trait };
    poserTrace(copie, trait.ailleurs?.find((x) => x.page === ici));
    return copie;
  };
  const groupes = schema.groupes.filter(surCettePage);
  const annotations = schema.annotations.filter(surCettePage);
  const presents = new Set([...ids, ...groupes.map((g) => g.id), ...annotations.map((n) => n.id)]);
  const ensembles = schema.ensembles?.filter((e) => e.membres.some((m) => presents.has(m)));
  return {
    ...schema,
    equipements,
    liens: schema.liens.filter((l) => ids.has(l.a.equipement) && ids.has(l.b.equipement)).map((l) => dIci(l, l.a.equipement, l.b.equipement)),
    relations: schema.relations.filter((r) => ids.has(r.de) && ids.has(r.vers)).map((r) => dIci(r, r.de, r.vers)),
    agregats: schema.agregats.filter((a) => ids.has(a.equipement)),
    groupes,
    annotations,
    ...(ensembles ? { ensembles } : {}),
  };
}

// --- Renvois entre pages ---------------------------------------------------------------------------------

/** Un câble dont l'autre bout est sur une autre page, tel qu'il se dessine sur celle-ci. */
export type Renvoi = {
  /** Le câble montré ; quand plusieurs partagent la pastille, le premier : c'est lui qui garde sa place. */
  lien: Lien;
  /** Tous les câbles de la pastille : ceux de cet équipement vers cette page. */
  liens: string[];
  /** Le bout du câble qui est sur cette page : la place de sa pastille, déplacée à la main, est gardée sous cette clé. */
  cle: CleRenvoi;
  /** L'équipement de cette page. */
  equipement: string;
  /** La page, l'équipement et le port d'en face. */
  page: Page;
  versEquipement: string;
  nomEquipement: string;
  port: string;
  /** Les équipements d'en face, et le détail à dire : « SW 2 · 1/3, SwitchTST01 · 1/9 ». */
  versEquipements: string[];
  detail: string;
  /** « → Étage 2 · SW-Étage2 · 1/48 », ou « → Étage 2 · 3 câbles » quand plusieurs partagent la pastille. */
  texte: string;
  /** D'où part le trait (le centre de l'équipement) et où est la pastille (son centre, sa taille). */
  depart: Point;
  centre: Point;
  /** La place calculée de la pastille, avant l'écart choisi à la main. */
  base: Point;
  largeur: number;
  hauteur: number;
};

const DEMI_COTE = 28;
const TAILLE_RENVOI = 10.5;
const HAUTEUR_RENVOI = 20;
const ECART_RENVOIS = 26;

/** La largeur d'une pastille de renvoi, d'après son texte. */
export const largeurDuRenvoi = (texte: string): number => Math.round(texte.length * TAILLE_RENVOI * 0.58 + 22);

/**
 * Les renvois d'une page : un par équipement et par page d'en face, pour les câbles qui la quittent. La pastille se pose à côté de l'équipement, du côté où il
 * est sur la page (vers le bord le plus proche), un peu au-dessus de son centre : assez bas pour ne pas passer
 * sous la barre d'actions d'un équipement choisi. Plusieurs renvois d'un même équipement s'empilent vers le bas.
 * Une pastille déplacée à la main garde son écart à cette place : elle suit son équipement.
 */
export function renvoisDeLaPage(schema: Schema, page?: string, caches: Set<string> = new Set()): Renvoi[] {
  if (!aPlusieursPages(schema)) return [];
  const ici = pageValide(schema, page);
  const parId = new Map(schema.equipements.map((e) => [e.id, e]));
  const places = new Map<string, Point>();
  for (const e of schema.equipements) {
    const place = placeSurLaPage(schema, e, ici);
    if (place) places.set(e.id, place);
  }
  if (places.size === 0) return [];
  const milieuX = [...places.values()].reduce((somme, p) => somme + p.x, 0) / places.size;
  const charges = equipementsParPage(schema);
  // Les câbles qui quittent la page, groupés : ceux d'un même équipement vers une même page partagent une pastille.
  type Sortie = { lien: Lien; cle: CleRenvoi; local: Equipement; distant: Equipement; port: string; page: string };
  const groupes = new Map<string, Sortie[]>();
  for (const lien of schema.liens) {
    for (const [bout, autre, cle] of [
      [lien.a, lien.b, "renvoi-a"],
      [lien.b, lien.a, "renvoi-b"],
    ] as const) {
      const local = parId.get(bout.equipement);
      const distant = parId.get(autre.equipement);
      if (!local || !distant || caches.has(local.id)) continue;
      if (!places.has(local.id) || places.has(distant.id)) continue;
      // L'autre bout peut être sur plusieurs pages : le renvoi mène à celle où ce bout-ci n'est pas, sinon à la moins
      // chargée (la page de son rôle plutôt que la vue d'ensemble).
      const siennes = pagesDeLEquipement(schema, local);
      const lesSiennes = pagesDeLEquipement(schema, distant);
      const page =
        lesSiennes.find((p) => !siennes.includes(p)) ??
        lesSiennes.reduce((choisie, p) => ((charges.get(p) ?? 0) < (charges.get(choisie) ?? 0) ? p : choisie), lesSiennes[0] as string);
      const sortie: Sortie = { lien, cle, local, distant, port: interfaceDe(schema, autre)?.nom ?? "", page };
      const groupe = groupes.get(`${local.id}|${page}`);
      if (groupe) groupe.push(sortie);
      else groupes.set(`${local.id}|${page}`, [sortie]);
    }
  }
  const rangs = new Map<string, number>();
  const renvois: Renvoi[] = [];
  for (const groupe of groupes.values()) {
    const { lien, cle, local, distant, port, page: pageDistante } = groupe[0] as Sortie;
    const position = places.get(local.id) as Point;
    const nomPage = nomDeLaPage(schema, pageDistante);
    // Un seul câble dit l'équipement et le port d'en face ; plusieurs, leur nombre : le détail est dans l'infobulle.
    const texte = groupe.length > 1 ? `→ ${nomPage} · ${groupe.length} câbles` : `→ ${[nomPage, distant.nom, port].filter(Boolean).join(" · ")}`;
    const largeur = largeurDuRenvoi(texte);
    const rang = rangs.get(local.id) ?? 0;
    rangs.set(local.id, rang + 1);
    const cote = places.size > 1 && position.x < milieuX ? -1 : 1;
    const base = {
      x: position.x + cote * (DEMI_COTE + 44 + largeur / 2),
      y: position.y - 20 + rang * ECART_RENVOIS,
    };
    const place = lien.poses?.[cle]?.place;
    renvois.push({
      lien,
      cle,
      liens: groupe.map((s) => s.lien.id),
      equipement: local.id,
      page: { id: pageDistante, nom: nomPage },
      versEquipement: distant.id,
      versEquipements: [...new Set(groupe.map((s) => s.distant.id))],
      nomEquipement: distant.nom,
      port,
      detail: groupe.map((s) => [s.distant.nom, s.port].filter(Boolean).join(" · ")).join(", "),
      texte,
      depart: { ...position },
      centre: place ? { x: base.x + place.x, y: base.y + place.y } : base,
      base,
      largeur,
      hauteur: HAUTEUR_RENVOI,
    });
  }
  return renvois;
}

// --- Les pages elles-mêmes : ajouter, renommer, dupliquer, déplacer, supprimer ----------------------------

/** « Page 3 » : le premier numéro libre. */
export function nomDePageLibre(schema: Pick<Schema, "pages">): string {
  const pris = new Set(pagesDe(schema).map((p) => p.nom));
  let n = pagesDe(schema).length + 1;
  while (pris.has(`Page ${n}`)) n++;
  return `Page ${n}`;
}

/** Un nom de page saisi : sans espaces autour, borné ; vide, il est refusé. */
function nomPropre(nom: string): string {
  const propre = nom.replace(/\s+/g, " ").trim().slice(0, NOM_PAGE_MAX);
  if (!propre) throw new Refus("Une page doit avoir un nom.");
  return propre;
}

/** Le schéma déclare ses pages (au moins la première) ; avec deux pages ou plus, chaque élément porte la sienne. */
function declarerPages(schema: Schema): Page[] {
  if (!schema.pages || schema.pages.length === 0) schema.pages = [{ id: nouvelId("p"), nom: NOM_PREMIERE_PAGE }];
  return schema.pages;
}

/** Passe le schéma en plusieurs pages : chaque élément sans page valable rejoint la première (format 3). */
function rangerSurLesPages(schema: Schema): void {
  const pages = schema.pages ?? [];
  if (pages.length < 2) return;
  const connues = new Set(pages.map((p) => p.id));
  const premiereId = pages[0]?.id ?? "";
  for (const element of [...schema.equipements, ...schema.groupes, ...schema.annotations]) {
    if (!element.page || !connues.has(element.page)) element.page = premiereId;
  }
  schema.format = FORMAT_PAGES;
}

/** Ajoute une page à la fin (ou après `apres`) ; rend la page créée. */
export function ajouterPage(schema: Schema, nom?: string, apres?: string): Page {
  const pages = declarerPages(schema);
  const page: Page = { id: nouvelId("p"), nom: nom === undefined ? nomDePageLibre(schema) : nomPropre(nom) };
  const rang = apres === undefined ? -1 : pages.findIndex((p) => p.id === apres);
  if (rang < 0) pages.push(page);
  else pages.splice(rang + 1, 0, page);
  rangerSurLesPages(schema);
  return page;
}

/** Renomme une page (la page implicite d'un schéma qui n'en déclare pas devient déclarée). */
export function renommerPage(schema: Schema, id: string, nom: string): void {
  const propre = nomPropre(nom);
  const page = id === "" && !schema.pages?.length ? declarerPages(schema)[0] : schema.pages?.find((p) => p.id === id);
  if (!page) throw new Refus("Cette page n'existe plus.");
  page.nom = propre;
}

/** Déplace une page au rang `rang` (0 : la première). */
export function deplacerPage(schema: Schema, id: string, rang: number): void {
  const pages = schema.pages ?? [];
  const depart = pages.findIndex((p) => p.id === id);
  if (depart < 0) throw new Refus("Cette page n'existe plus.");
  const arrivee = Math.max(0, Math.min(pages.length - 1, Math.round(rang)));
  if (arrivee === depart) return;
  const [page] = pages.splice(depart, 1);
  if (page) pages.splice(arrivee, 0, page);
}

/**
 * Duplique une page juste après elle : ses équipements (noms suivis de « copie », sans adresses ni numéros
 * de série, comme Ctrl+D), les câbles et relations entre eux, ses cadres, ses annotations et ses ensembles
 * groupés. Un câble vers une autre page ne se copie pas : son port, à l'autre bout, est déjà pris.
 */
export function dupliquerPage(schema: Schema, id: string): Page {
  const pages = declarerPages(schema);
  const source = pages.find((p) => p.id === id) ?? (id === "" ? pages[0] : undefined);
  if (!source) throw new Refus("Cette page n'existe plus.");
  // Ce qui est aussi sur d'autres pages se copie à sa place d'ici, avec ses tracés d'ici.
  projeter(schema, source.id);
  const vue = surLaPage(schema, source.id);
  const equipements = aPlusieursPages(schema) ? vue.equipements : schema.equipements;
  const annotations = aPlusieursPages(schema) ? vue.annotations : schema.annotations;
  const groupes = aPlusieursPages(schema) ? vue.groupes : schema.groupes;
  const copie = ajouterPage(schema, `${source.nom} (copie)`.slice(0, NOM_PAGE_MAX), source.id);

  const correspondance = new Map<string, string>();
  const avant = schema.annotations.length;
  const contenu = copierEquipements(schema, new Set([...equipements, ...annotations].map((x) => x.id)));
  const colles = collerEquipements(schema, contenu, { x: 0, y: 0 });
  contenu.equipements.forEach((e, rang) => {
    const nouveau = colles[rang];
    if (nouveau) correspondance.set(e.id, nouveau);
  });
  (contenu.annotations ?? []).forEach((n, rang) => {
    const nouvelle = schema.annotations[avant + rang];
    if (nouvelle) correspondance.set(n.id, nouvelle.id);
  });
  for (const e of schema.equipements) if (colles.includes(e.id)) e.page = copie.id;
  for (const n of schema.annotations.slice(avant)) n.page = copie.id;

  for (const g of groupes) correspondance.set(g.id, nouvelId("g"));
  for (const g of groupes) {
    const cadre: Groupe = {
      ...(JSON.parse(JSON.stringify(g)) as Groupe),
      id: correspondance.get(g.id) ?? nouvelId("g"),
      page: copie.id,
      membres: g.membres.map((m) => correspondance.get(m)).filter((m): m is string => Boolean(m)),
    };
    const parent = g.parent ? correspondance.get(g.parent) : undefined;
    if (parent) cadre.parent = parent;
    else delete cadre.parent;
    delete cadre.verrou;
    schema.groupes.push(cadre);
  }
  const ensembles = (schema.ensembles ?? [])
    .filter((e) => e.membres.every((m) => correspondance.has(m)))
    .map((e) => ({ id: nouvelId("e"), membres: e.membres.map((m) => correspondance.get(m) ?? m) }));
  if (ensembles.length > 0) schema.ensembles = [...(schema.ensembles ?? []), ...ensembles];
  return copie;
}

/**
 * Supprime une page et tout ce qui y est (câbles vers les autres pages compris). Un schéma garde au moins une
 * page ; revenu à une seule, il repasse au format 2 et ne garde que le nom de sa page.
 */
export function supprimerPage(schema: Schema, id: string): void {
  const pages = schema.pages ?? [];
  if (pages.length < 2) throw new Refus("Un schéma garde au moins une page.");
  if (!pages.some((p) => p.id === id)) throw new Refus("Cette page n'existe plus.");
  // Un équipement qui est aussi sur une autre page (52F) ne quitte que celle-ci : il reste dans le schéma, avec ses câbles.
  projeter(schema, id);
  const ici = (element: SurUnePage) => pageDeLElement(schema, element) === id;
  const dessines = schema.equipements.filter(ici);
  const equipements = new Set(dessines.filter((e) => !e.ailleurs?.length).map((e) => e.id));
  const autres = new Set([...schema.groupes.filter(ici).map((g) => g.id), ...schema.annotations.filter(ici).map((n) => n.id)]);
  retirerEquipements(schema, new Set(dessines.map((e) => e.id)));
  schema.groupes = schema.groupes.filter((g) => !autres.has(g.id));
  for (const g of schema.groupes) if (g.parent && autres.has(g.parent)) delete g.parent;
  schema.annotations = schema.annotations.filter((n) => !autres.has(n.id));
  const ensembles = (schema.ensembles ?? [])
    .map((e) => ({ ...e, membres: e.membres.filter((m) => !equipements.has(m) && !autres.has(m)) }))
    .filter((e) => e.membres.length >= 2);
  if (ensembles.length > 0) schema.ensembles = ensembles;
  else delete schema.ensembles;
  schema.pages = pages.filter((p) => p.id !== id);
  if (schema.pages.length < 2) {
    for (const element of [...schema.equipements, ...schema.groupes, ...schema.annotations]) delete element.page;
    oublierLesPresences(schema);
    schema.format = FORMAT;
    // La page qui reste n'a que le nom par défaut : le schéma redevient celui d'avant les pages.
    if (schema.pages[0]?.nom === NOM_PREMIERE_PAGE) delete schema.pages;
  }
}

/**
 * Après une opération : ce qui vient d'apparaître (`connus` : les identifiants d'avant) sans page valable va
 * sur la page montrée. Ainsi un équipement posé, collé ou importé d'un modèle arrive où l'on regarde.
 */
export function rattacherALaPage(schema: Schema, page: string, connus: Set<string>): void {
  if (!aPlusieursPages(schema)) return;
  const ici = pageValide(schema, page);
  const connues = new Set(pagesDe(schema).map((p) => p.id));
  for (const element of [...schema.equipements, ...schema.groupes, ...schema.annotations]) {
    if (!connus.has(element.id) && (!element.page || !connues.has(element.page))) element.page = ici;
  }
}

/** Les identifiants des éléments posés sur une page (équipements, cadres, annotations). */
export const elementsDuSchema = (schema: Schema): Set<string> =>
  new Set([...schema.equipements, ...schema.groupes, ...schema.annotations].map((x) => x.id));
