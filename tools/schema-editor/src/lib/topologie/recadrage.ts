// Garder la sélection visible (36F) : quand le volet s'ouvre, que la sélection change ou que la fenêtre change de taille,
// le plan glisse du plus court pour que la sélection et une marge tiennent dans la partie qu'il laisse voir. Jamais de
// zoom, jamais de recentrage : rien ne bouge si elle est déjà visible.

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
  if (avant.largeur <= 0 || avant.hauteur <= 0 || apres.largeur <= 0 || apres.hauteur <= 0) return camera;
  return { ...camera, x: camera.x - (apres.largeur - avant.largeur) / 2 / camera.zoom, y: camera.y - (apres.hauteur - avant.hauteur) / 2 / camera.zoom };
}

/** Ce qu'une page garde en la quittant : son cadrage, la taille du plan et celle de la fenêtre à ce moment-là. */
export type CadrageGarde = { camera: Camera; plan: Taille; fenetre: Taille };

/**
 * Ce que garde une page qu'on quitte. Jamais cadrée sur la vraie taille du plan (quittée avant que le plan ait reçu sa
 * première mesure), elle ne garde rien : son cadrage est celui par défaut, fait pour une taille supposée, et le garder la
 * ramènerait décalée. Revue, elle est cadrée entière, comme une page jamais vue.
 */
export function cadrageAGarder(cadree: boolean, camera: Camera, plan: Taille, fenetre: Taille): CadrageGarde | null {
  return cadree ? { camera: { ...camera }, plan: { ...plan }, fenetre: { ...fenetre } } : null;
}

const memeTaille = (a: Taille, b: Taille): boolean => a.largeur === b.largeur && a.hauteur === b.hauteur;

/**
 * Le cadrage d'une page qu'on revoit. La fenêtre a changé de taille depuis (réduite pendant qu'on regardait une autre
 * page) : ce qui était au milieu y revient. Seul le plan a changé (le volet élargi par l'onglet Ports sur une autre
 * page) : le cadrage revient tel quel, le dessin reste là où on l'avait laissé, comme sur la page qu'on regarde.
 */
export function cadrageAuRetour(garde: CadrageGarde, plan: Taille, fenetre: Taille): Camera {
  return memeTaille(garde.fenetre, fenetre) ? garde.camera : garderLeMilieu(garde.camera, garde.plan, plan);
}
