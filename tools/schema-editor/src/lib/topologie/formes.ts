// Formes et images d'un schéma (37C) : ce que pose le menu « Forme ▾ », ce que fait « Image… », et les réglages d'une
// image (fond ou objet, une seule de fond par page, « Ajuster à la page »). Le canevas et le volet s'en servent ; rien
// ici ne touche au disque.

import { cadreAnnotation, courbureParDefaut, estFond, estImage, formeDeRelation, formeDuLien } from "./dessin";
import {
  type Annotation,
  COURBURE_MAX,
  type FormeLibre,
  FORMES_LIBRES,
  nouvelId,
  OPACITE_MIN,
  type Point,
  type Schema,
} from "./modele";
import { pageDeLElement, placeSurLaPage } from "./pages";

/** Ce que l'outil « Forme » dessine : une zone (rectangulaire ou ronde) ou une forme. */
export type FormeOutil = "rectangle" | "ellipse" | FormeLibre;

/** Une entrée du menu « Forme ▾ » : ce qu'elle pose, son nom. */
export type EntreeForme = { valeur: FormeOutil | "note" | "fleche"; nom: string };

/** Les formes, nouvelles (37C). */
export const MENU_FORMES: EntreeForme[] = FORMES_LIBRES.map((f) => ({ valeur: f.valeur, nom: f.nom }));

/** Les zones et annotations d'avant, au même menu. */
export const MENU_ZONES: EntreeForme[] = [
  { valeur: "rectangle", nom: "Zone" },
  { valeur: "ellipse", nom: "Zone ronde" },
  { valeur: "note", nom: "Note" },
  { valeur: "fleche", nom: "Flèche" },
];

/** Le nom de ce que dessine l'outil (la consigne le dit). */
export const nomDeLaForme = (forme: FormeOutil): string =>
  [...MENU_FORMES, ...MENU_ZONES].find((f) => f.valeur === forme)?.nom ?? "Forme";

/** Une zone se pose avec ces dimensions, une forme avec celles-ci, quand on clique sans tirer. */
const TAILLE_ZONE = { largeur: 240, hauteur: 160 };
const TAILLE_FORME = { largeur: 160, hauteur: 100 };

/** Une zone est bleue, une forme grise, comme avant. */
const COULEUR_ZONE = "#1f62b0";
const COULEUR_FORME = "#4b5563";

const estZoneOutil = (forme: FormeOutil) => forme === "rectangle" || forme === "ellipse";

/** La taille d'une forme posée d'un simple clic. */
export const tailleParDefaut = (forme: FormeOutil) => (estZoneOutil(forme) ? TAILLE_ZONE : TAILLE_FORME);

/** Une zone ou une forme neuve, à cette place. */
export function nouvelleForme(forme: FormeOutil, position: Point, taille = tailleParDefaut(forme)): Annotation {
  const zone = estZoneOutil(forme);
  return {
    id: nouvelId("n"),
    texte: zone ? "Zone" : nomDeLaForme(forme),
    forme,
    position,
    largeur: taille.largeur,
    hauteur: taille.hauteur,
    couleur: zone ? COULEUR_ZONE : COULEUR_FORME,
  };
}

/** Les images d'une page (de son schéma vu par la page). */
export const imagesDe = (schema: Pick<Schema, "annotations">): Annotation[] => schema.annotations.filter(estImage);

/** L'image de fond d'une page, s'il y en a une. */
export const fondDe = (schema: Pick<Schema, "annotations">): Annotation | undefined => schema.annotations.find(estFond);

/** Le cadre de ce qui est posé sur une page, hors l'image `sauf` ; rien sur une page vide. */
function cadreDuContenu(schema: Schema, page: string, sauf: string): { x: number; y: number; largeur: number; hauteur: number } | null {
  const xs: number[] = [];
  const ys: number[] = [];
  for (const e of schema.equipements) {
    // Un équipement dessiné sur plusieurs pages compte sur chacune, à sa place de cette page.
    const place = placeSurLaPage(schema, e, page);
    if (!place) continue;
    xs.push(place.x - 60, place.x + 60);
    ys.push(place.y - 50, place.y + 70);
  }
  for (const g of schema.groupes) {
    if (pageDeLElement(schema, g) !== page) continue;
    xs.push(g.position.x, g.position.x + g.taille.largeur);
    ys.push(g.position.y, g.position.y + g.taille.hauteur);
  }
  for (const n of schema.annotations) {
    if (n.id === sauf || estImage(n) || pageDeLElement(schema, n) !== page) continue;
    const c = cadreAnnotation(n);
    xs.push(c.x, c.x + c.largeur);
    ys.push(c.y, c.y + c.hauteur);
  }
  if (xs.length === 0) return null;
  const [x0, y0] = [Math.min(...xs), Math.min(...ys)];
  return { x: x0, y: y0, largeur: Math.max(...xs) - x0, hauteur: Math.max(...ys) - y0 };
}

/** La place d'une image de cette taille naturelle, sa proportion gardée, qui couvre au mieux `cadre` et y est centrée. */
function placeDans(cadre: { x: number; y: number; largeur: number; hauteur: number }, naturelle: { largeur: number; hauteur: number }) {
  const rapport = naturelle.largeur > 0 && naturelle.hauteur > 0 ? naturelle.hauteur / naturelle.largeur : cadre.hauteur / Math.max(1, cadre.largeur);
  let largeur = cadre.largeur;
  let hauteur = largeur * rapport;
  if (hauteur < cadre.hauteur) {
    hauteur = cadre.hauteur;
    largeur = hauteur / rapport;
  }
  return {
    position: { x: Math.round(cadre.x + (cadre.largeur - largeur) / 2), y: Math.round(cadre.y + (cadre.hauteur - hauteur) / 2) },
    largeur: Math.max(20, Math.round(largeur)),
    hauteur: Math.max(20, Math.round(hauteur)),
  };
}

/** L'opacité de départ d'une image de fond (53E) : claire, elle laisse lire les câbles à 85 % ; foncée, il faut 50 %. */
export const OPACITE_FOND_CLAIR = 0.85;
export const OPACITE_FOND_FONCE = 0.5;

/** Une image ne se pose pas plus grande que ceci : un plan de 6000 pixels se ramène à une taille de plan. */
const COTE_MAX_POSEE = 1200;

/**
 * Pose une image choisie (37C) sur la page `page`, au centre `centre` : de fond si la page n'en a pas encore (sous tout,
 * verrouillée), sinon objet. Sa taille est sa taille naturelle, ramenée à 1 200 pixels au plus ; une image de fond
 * couvre ce qui est déjà sur la page, sa proportion gardée. Un fond clair se pose à 85 %, un fond foncé à 50 % : à 85 %,
 * un plan foncé mangerait les câbles (53E). Rend l'image posée.
 */
export function poserImage(
  schema: Schema,
  page: string,
  fichier: string,
  naturelle: { largeur: number; hauteur: number },
  centre: Point,
  claire = false,
): Annotation {
  const surLaPage = schema.annotations.filter((n) => pageDeLElement(schema, n) === page);
  const fond = !fondDe({ annotations: surLaPage });
  const echelle = Math.min(1, COTE_MAX_POSEE / Math.max(naturelle.largeur, naturelle.hauteur, 1));
  const largeur = Math.max(20, Math.round((naturelle.largeur || 320) * echelle));
  const hauteur = Math.max(20, Math.round((naturelle.hauteur || 240) * echelle));
  const contenu = fond ? cadreDuContenu(schema, page, "") : null;
  const place = contenu
    ? placeDans({ x: contenu.x - 40, y: contenu.y - 40, largeur: contenu.largeur + 80, hauteur: contenu.hauteur + 80 }, { largeur, hauteur })
    : { position: { x: Math.round(centre.x - largeur / 2), y: Math.round(centre.y - hauteur / 2) }, largeur, hauteur };
  const image: Annotation = {
    id: nouvelId("n"),
    ...(page ? { page } : {}),
    texte: "",
    forme: "image",
    fichier,
    ...place,
    ...(fond ? { fond: true as const, opacite: claire ? OPACITE_FOND_CLAIR : OPACITE_FOND_FONCE } : {}),
  };
  schema.annotations.push(image);
  return image;
}

/**
 * Met une image en fond ou en objet. En fond, elle passe sous tout ; une autre image de fond de la même page redevient
 * objet (une seule par page). Rend l'image qui a cédé sa place, s'il y en a une.
 */
export function placerImage(schema: Schema, id: string, fond: boolean): Annotation | undefined {
  const image = schema.annotations.find((n) => n.id === id && estImage(n));
  if (!image) return undefined;
  if (!fond) {
    delete image.fond;
    delete image.libre;
    return undefined;
  }
  const page = pageDeLElement(schema, image);
  const ancienne = schema.annotations.find((n) => n.id !== id && estFond(n) && pageDeLElement(schema, n) === page);
  if (ancienne) delete ancienne.fond;
  // Le dessin pose l'image de fond sous tout, où qu'elle soit dans la liste.
  image.fond = true;
  return ancienne;
}

/**
 * Verrouille ou déverrouille une image de fond (53E). Verrouillée, les clics la traversent et elle ne bouge pas ;
 * déverrouillée, elle se saisit comme un objet, toujours sous tout. Rend vrai si quelque chose a changé.
 */
export function verrouillerFond(image: Annotation, verrou: boolean): boolean {
  if (!estFond(image) || (image.libre !== true) === verrou) return false;
  if (verrou) delete image.libre;
  else image.libre = true;
  return true;
}

/** Règle l'opacité d'une image, en pour cent (10 à 100) ; 100 ne s'écrit pas. */
export function reglerOpacite(image: Annotation, pourcent: number): void {
  const valeur = Math.round(Math.max(OPACITE_MIN * 100, Math.min(100, pourcent))) / 100;
  if (valeur >= 1) delete image.opacite;
  else image.opacite = valeur;
}

/**
 * « Ajuster à la page » : l'image couvre ce qui est posé sur sa page (40 pixels de marge), sa proportion gardée ; sur une
 * page vide, elle ne bouge pas. Rend vrai si elle a changé.
 */
export function ajusterALaPage(schema: Schema, id: string, naturelle: { largeur: number; hauteur: number }): boolean {
  const image = schema.annotations.find((n) => n.id === id && estImage(n));
  if (!image) return false;
  const contenu = cadreDuContenu(schema, pageDeLElement(schema, image), id);
  if (!contenu) return false;
  const proportion =
    naturelle.largeur > 0 ? naturelle : { largeur: image.largeur ?? 160, hauteur: image.hauteur ?? 100 };
  const place = placeDans({ x: contenu.x - 40, y: contenu.y - 40, largeur: contenu.largeur + 80, hauteur: contenu.hauteur + 80 }, proportion);
  image.position = place.position;
  image.largeur = place.largeur;
  image.hauteur = place.hauteur;
  return true;
}

/** « Remplacer… » : une autre image à la même place, à la même largeur, sa hauteur selon sa proportion. */
export function remplacerImage(image: Annotation, fichier: string, naturelle: { largeur: number; hauteur: number }): void {
  image.fichier = fichier;
  if (naturelle.largeur > 0 && naturelle.hauteur > 0) {
    image.hauteur = Math.max(20, Math.round((image.largeur ?? 160) * (naturelle.hauteur / naturelle.largeur)));
  }
}

/**
 * Alt+flèches sur un câble ou une relation courbe, sans point de passage (37C) : la courbure change de `pas` pixels ;
 * partie de la courbure par défaut si elle n'était pas réglée. Rend la nouvelle courbure, ou rien si l'objet n'est pas
 * une courbe qui se règle ainsi.
 */
export function courber(schema: Schema, id: string, pas: number, direction?: Point): number | undefined {
  const lien = schema.liens.find((l) => l.id === id);
  const relation = lien ? undefined : schema.relations.find((r) => r.id === id);
  const objet = lien ?? relation;
  if (!objet || objet.points.length > 0) return undefined;
  const courbe = lien ? formeDuLien(schema, lien) === "courbe" : relation ? formeDeRelation(schema, relation) === "courbe" : false;
  if (!courbe) return undefined;
  const de = schema.equipements.find((e) => e.id === (lien ? lien.a.equipement : relation?.de));
  const vers = schema.equipements.find((e) => e.id === (lien ? lien.b.equipement : relation?.vers));
  if (!de || !vers) return undefined;
  const depart = objet.courbure ?? courbureParDefaut(de.position, vers.position);
  // La flèche dit où va le milieu de la courbe à l'écran (↓ : vers le bas) ; la courbure se compte à gauche de A vers B.
  let sens = 1;
  if (direction) {
    const l = Math.hypot(vers.position.x - de.position.x, vers.position.y - de.position.y) || 1;
    const n = { x: -(vers.position.y - de.position.y) / l, y: (vers.position.x - de.position.x) / l };
    const projection = n.x * direction.x + n.y * direction.y;
    sens = Math.abs(projection) >= 0.2 ? Math.sign(projection) : direction.x + direction.y >= 0 ? 1 : -1;
  }
  objet.courbure = Math.max(-COURBURE_MAX, Math.min(COURBURE_MAX, depart + pas * sens));
  return objet.courbure;
}
