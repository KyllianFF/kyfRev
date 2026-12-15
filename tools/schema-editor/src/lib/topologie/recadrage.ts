// Garder la sélection visible (36F) : quand le volet s'ouvre, que la sélection change ou que la fenêtre change de taille,
// le plan glisse du plus court pour que la sélection et une marge tiennent dans la partie qu'il laisse voir. Jamais de
// zoom, jamais de recentrage : rien ne bouge si elle est déjà visible.
//
// Garder le dessin entier quand la fenêtre change de taille : c'est l'autre moitié du fichier, et elle seule zoome.

import type { Point } from "./modele";

/** Un rectangle, en pixels de l'écran (ou dans une même unité pour les deux). */
export type Boite = { x: number; y: number; largeur: number; hauteur: number };

/** La marge autour de la sélection, en pixels de l'écran. */
export const MARGE_VISIBLE = 24;

/** La durée du glissement ; il est immédiat quand les animations sont réduites. */
export const DUREE_GLISSEMENT = 200;

/**
 * La partie du plan qu'on voit : le plan entier, moins ce qui le recouvre (le volet par-dessus, à droite dans une fenêtre
 * moyenne, en tiroir par le bas dans une fenêtre étroite). Les deux rectangles sont dans les coordonnées de la fenêtre ;
 * le résultat, dans celles du plan (son coin en haut à gauche en 0, 0).
 */
export function partieVisible(plan: Boite, couvert: Boite | null): Boite {
  const visible = { x: 0, y: 0, largeur: plan.largeur, hauteur: plan.hauteur };
  if (!couvert || couvert.largeur <= 0 || couvert.hauteur <= 0) return visible;
  const droite = plan.x + plan.largeur;
  const bas = plan.y + plan.hauteur;
  const separes = couvert.x >= droite || couvert.x + couvert.largeur <= plan.x || couvert.y >= bas || couvert.y + couvert.hauteur <= plan.y;
  if (separes) return visible;
  // Un tiroir par le bas : il commence plus bas que le haut du plan et prend toute la largeur ; un volet, à droite.
  if (couvert.y > plan.y + 1 && couvert.x <= plan.x + 1) visible.hauteur = Math.max(0, couvert.y - plan.y);
  else if (couvert.x > plan.x + 1) visible.largeur = Math.max(0, couvert.x - plan.x);
  return visible;
}

/** Sur un axe : le glissement qui ramène [debut, fin] (marge comprise) entre [min, max]. */
function surUnAxe(debut: number, fin: number, min: number, max: number, marge: number): number {
  const [a, b] = [debut - marge, fin + marge];
  if (b - a <= max - min) {
    if (a < min) return a - min;
    if (b > max) return b - max;
    return 0;
  }
  // Plus grande que la partie visible : on ne la ramène que si elle en est tout à fait sortie, par son début.
  if (fin < min || debut > max) return a - min;
  return 0;
}

/**
 * De combien faire glisser le champ (dans l'unité des rectangles) pour que `selection`, avec `marge` autour, tienne dans
 * `visible` ; zéro sur un axe où elle y tient déjà.
 */
export function glissement(selection: Boite, visible: Boite, marge = MARGE_VISIBLE): Point {
  return {
    x: surUnAxe(selection.x, selection.x + selection.largeur, visible.x, visible.x + visible.largeur, marge),
    y: surUnAxe(selection.y, selection.y + selection.hauteur, visible.y, visible.y + visible.hauteur, marge),
  };
}

/** Le rectangle qui contient tous ceux donnés ; rien s'il n'y en a pas. */
export function englobante(boites: Boite[]): Boite | null {
  if (boites.length === 0) return null;
  const x = Math.min(...boites.map((b) => b.x));
  const y = Math.min(...boites.map((b) => b.y));
  const droite = Math.max(...boites.map((b) => b.x + b.largeur));
  const bas = Math.max(...boites.map((b) => b.y + b.hauteur));
  return { x, y, largeur: droite - x, hauteur: bas - y };
}

/** Un glissement doux : vite au début, lent à la fin. */
export const adoucir = (t: number): number => 1 - (1 - Math.min(1, Math.max(0, t))) ** 3;

/** Un cadrage du plan : le point du dessin en haut à gauche de la vue, et le zoom. */
export type Camera = { x: number; y: number; zoom: number };
/** La taille du plan à l'écran, en pixels. */
export type Taille = { largeur: number; hauteur: number };

/**
 * Le cadrage qui garde au milieu de la vue ce qui y était, au même zoom, quand le plan passe d'une taille à une autre (la
 * fenêtre redimensionnée, ou réduite pendant qu'on regardait une autre page). Gardé par son coin haut-gauche, le dessin
 * filait hors de la vue quand la fenêtre se réduisait. Une taille encore inconnue (nulle) ne déplace rien.
 */
export function garderLeMilieu(camera: Camera, avant: Taille, apres: Taille): Camera {
  if (inconnue(avant) || inconnue(apres)) return camera;
  return { ...camera, x: camera.x - (apres.largeur - avant.largeur) / 2 / camera.zoom, y: camera.y - (apres.hauteur - avant.hauteur) / 2 / camera.zoom };
}

const inconnue = (t: Taille): boolean => t.largeur <= 0 || t.hauteur <= 0;

export const memeTaille = (a: Taille, b: Taille): boolean => a.largeur === b.largeur && a.hauteur === b.hauteur;

// --- Voir tout le dessin ------------------------------------------------------------------------------------------------

/**
 * La partie du plan où « Tout voir » pose le dessin, en pixels depuis le coin du plan : ce qu'on en voit, à côté du
 * tiroir ouvert par-dessus lui (54D), entre l'en-tête et la barre flottants (54B), tant qu'il reste de quoi voir ;
 * `couvert` est ce qui recouvre le plan, depuis le même coin ; `degager`, ce qui est posé sous l'en-tête (la phrase de
 * « Décrire », le bandeau d'une simulation). Sans assez de place dessous, le dessin passe d'abord sous ce dernier, et
 * sous l'en-tête seulement s'il en manque encore.
 */
export function partieCadree(plan: Taille, couvert: Boite | null, marges: { haut: number; bas: number }, degager = 0): Boite {
  const vu = partieVisible({ x: 0, y: 0, ...plan }, couvert);
  const large = vu.largeur >= 200 ? vu.largeur : plan.largeur;
  const fond = vu.hauteur >= 160 ? vu.hauteur : plan.hauteur;
  const bas = Math.min(fond, plan.hauteur - marges.bas);
  const haut = [marges.haut + degager, marges.haut].find((y) => bas - y >= 160);
  return haut === undefined ? { x: 0, y: 0, largeur: large, hauteur: fond } : { x: 0, y: haut, largeur: large, hauteur: bas - haut };
}

/** L'air que « Tout voir » laisse de chaque côté du dessin, en unités du plan. */
const AIR = 40;

/**
 * Le zoom de « Tout voir » : `dessin` (son cadre, sans air) en entier dans `vue`, avec un peu d'air autour ; jamais sous
 * 15 %, où plus rien ne se lit.
 */
export const zoomEntier = (dessin: Boite, vue: Boite): number =>
  Math.max(0.15, Math.min((vue.largeur / (dessin.largeur + 2 * AIR)) * 0.94, (vue.hauteur / (dessin.hauteur + 2 * AIR)) * 0.94));

/** Le cadrage qui met `dessin` au milieu de `vue`, au zoom donné. */
export function auMilieu(dessin: Boite, vue: Boite, zoom: number): Camera {
  return {
    x: dessin.x - (vue.largeur / zoom - dessin.largeur) / 2 - vue.x / zoom,
    y: dessin.y - (vue.hauteur / zoom - dessin.hauteur) / 2 - vue.y / zoom,
    zoom,
  };
}

/** Un demi-pixel : un dessin au ras du bord y tient, quoi que les arrondis en disent. */
const AU_RAS = 0.5;

/** Le dessin (en unités du plan) se voit entier dans `vue` (en pixels, depuis le coin du plan) au cadrage donné. */
export function dessinEntier(dessin: Boite, camera: Camera, vue: Boite): boolean {
  const [gauche, haut] = [(dessin.x - camera.x) * camera.zoom, (dessin.y - camera.y) * camera.zoom];
  const [droite, bas] = [gauche + dessin.largeur * camera.zoom, haut + dessin.hauteur * camera.zoom];
  return gauche >= vue.x - AU_RAS && haut >= vue.y - AU_RAS && droite <= vue.x + vue.largeur + AU_RAS && bas <= vue.y + vue.hauteur + AU_RAS;
}

/**
 * Le zoom qui montre tout le dessin sans dépasser `plafond` : le plafond lui-même tant que le dessin y tient en taille
 * (un petit dessin n'est que ramené dans la vue), sinon celui de « Tout voir », avec son air.
 */
function zoomSousLePlafond(dessin: Boite, vue: Boite, plafond: number): number {
  if (dessin.largeur * plafond <= vue.largeur + AU_RAS && dessin.hauteur * plafond <= vue.hauteur + AU_RAS) return plafond;
  return Math.min(plafond, zoomEntier(dessin, vue));
}

// --- La fenêtre change de taille ----------------------------------------------------------------------------------------

/** La taille du plan, et celle de la fenêtre quand il l'a prise : seule la seconde fait recadrer. */
export type EtatDuPlan = { plan: Taille; fenetre: Taille };

/**
 * Un cadrage, et ce qu'il en reste à savoir quand le plan bouge sans qu'on y touche : quand la fenêtre change de taille,
 * ou quand il glisse pour sortir ce qui est choisi de sous le tiroir. Un zoom ou un glissement voulus effacent le reste.
 */
export type Cadrage = {
  camera: Camera;
  /**
   * Le dessin se voyait entier, et personne n'a zoomé ni glissé depuis : il doit le rester. Un glissement du plan seul
   * peut en avoir sorti un bout, le tiroir en cacher un autre ; ce n'est pas un choix.
   */
  entier: boolean;
  /** Recadré par la fenêtre réduite : le cadrage d'avant et le dessin qu'il montrait, à reprendre une fois rendue. */
  avant: (EtatDuPlan & { camera: Camera; dessin: Boite }) | null;
};

/**
 * Le cadrage tel qu'il est avant de bouger tout seul. `libre` est la partie du plan entre l'en-tête et la barre, sans ce
 * qui s'est ouvert par-dessus : un bout du dessin caché par le tiroir n'est pas « hors de vue », personne ne l'y a mis.
 */
export function cadrageSuivi(cadrage: Cadrage, libre: Boite, dessin: Boite | null): Cadrage {
  return cadrage.entier || !dessin || !dessinEntier(dessin, cadrage.camera, libre) ? cadrage : { ...cadrage, entier: true };
}

const memeBoite = (a: Boite, b: Boite): boolean => a.x === b.x && a.y === b.y && memeTaille(a, b);

/** `a` est moins large ou moins haute que `b`. */
const reduite = (a: Taille, b: Taille): boolean => a.largeur < b.largeur || a.hauteur < b.hauteur;

/**
 * Le cadrage après un changement de taille de la fenêtre. `dessin` est le cadre du dessin, sans air autour ; rien pour un
 * schéma vide. `apres.vue` est la partie du plan qu'on voit désormais, à côté du tiroir.
 *
 * - Le dessin n'était pas entier (on avait zoomé, ou glissé) : on regardait un endroit du plan, son milieu et son zoom
 *   restent.
 * - Il l'était : le milieu et le zoom restent aussi, tant qu'il y tient. Sinon il est recadré en entier, jamais plus gros
 *   qu'il n'était, et le cadrage d'avant est gardé. Chaque taille suivante repart de celui-là, pas du dernier recadrage :
 *   le résultat ne dépend pas des étapes, et la fenêtre rendue le retrouve tel quel. Le dessin modifié entre-temps peut ne
 *   plus y tenir (un équipement descendu dans la place libre) : il est alors recadré en entier, comme pour une réduction.
 *
 * Seul le plan a changé de taille (le volet, l'onglet Ports), ou sa taille est inconnue : rien ne bouge.
 */
export function cadrageApresLaFenetre(cadrage: Cadrage, avant: EtatDuPlan, apres: EtatDuPlan & { vue: Boite }, dessin: Boite | null): Cadrage {
  if (memeTaille(avant.fenetre, apres.fenetre) || inconnue(avant.plan) || inconnue(apres.plan)) return cadrage;
  const { camera, entier } = cadrage;
  const surPlace = { ...cadrage, camera: garderLeMilieu(camera, avant.plan, apres.plan) };
  if (!dessin || !entier) return surPlace;

  const depart = cadrage.avant ?? { camera, dessin, plan: avant.plan, fenetre: avant.fenetre };
  const rendu = { camera: garderLeMilieu(depart.camera, depart.plan, apres.plan), entier, avant: null };
  if (!reduite(apres.fenetre, depart.fenetre) && memeBoite(dessin, depart.dessin)) return rendu;

  const voulu = zoomSousLePlafond(dessin, apres.vue, depart.camera.zoom);
  // Un tiroir ouvert entre-temps peut ne plus laisser la place du zoom courant : agrandir ne dézoome pas pour autant.
  if (!reduite(apres.fenetre, avant.fenetre) && voulu < camera.zoom) return surPlace;
  // Refermé, il en laisse plus : réduire ne grossit pas pour autant.
  const zoom = reduite(avant.fenetre, apres.fenetre) ? voulu : Math.min(camera.zoom, voulu);
  if (zoom === depart.camera.zoom && dessinEntier(dessin, rendu.camera, apres.vue)) return rendu;
  return { camera: auMilieu(dessin, apres.vue, zoom), entier, avant: depart };
}

// --- Une page quittée, puis revue ---------------------------------------------------------------------------------------

/** Ce qu'une page garde en la quittant : son cadrage, et l'état du plan à ce moment-là. */
export type CadrageGarde = { cadrage: Cadrage; etat: EtatDuPlan };

/**
 * Ce que garde une page qu'on quitte. Jamais cadrée sur la vraie taille du plan (quittée avant que le plan ait reçu sa
 * première mesure), elle ne garde rien : son cadrage est celui par défaut, fait pour une taille supposée, et le garder la
 * ramènerait décalée. Revue, elle est cadrée entière, comme une page jamais vue.
 */
export function cadrageAGarder(cadree: boolean, cadrage: Cadrage, etat: EtatDuPlan): CadrageGarde | null {
  return cadree ? { cadrage: { ...cadrage, camera: { ...cadrage.camera } }, etat } : null;
}

/**
 * Le cadrage d'une page qu'on revoit : la fenêtre a pu changer de taille depuis, pendant qu'on en regardait une autre. La
 * page suit alors la même règle que celle qu'on regardait, comme si on ne l'avait pas quittée.
 */
export function cadrageAuRetour(garde: CadrageGarde, etat: EtatDuPlan & { vue: Boite }, dessin: Boite | null): Cadrage {
  return cadrageApresLaFenetre(garde.cadrage, garde.etat, etat, dessin);
}
