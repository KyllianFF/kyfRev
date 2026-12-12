// Espacer, resserrer (planche 53D) : tout s'écarte du centre, ou s'en rapproche, du même rapport. Les distances changent,
// pas les tailles : icônes, textes et épaisseur des câbles restent les mêmes, alignements et symétries sont gardés.

import { coteDe } from "./dessin";
import type { Annotation, Point, Schema } from "./modele";
import { pageDeLObjet } from "./pages";

/** Le rapport d'« Espacer » : +18 %. « Resserrer » est son inverse exact, pour qu'un aller-retour rende le plan. */
export const RAPPORT_ESPACER = 1.18;

export type Espacement = {
  /** Le centre dont tout s'écarte : celui des équipements qui bougent. */
  centre: Point;
  rapport: number;
  /** Les équipements qui bougent. */
  bouges: Set<string>;
  /** Toute la page (rien n'était choisi, ou un seul équipement) : zones, notes et formes suivent. */
  page: boolean;
  /** Les équipements verrouillés, restés en place. */
  verrouilles: number;
};

/** Une place sans poussière d'arrondi : au millionième, et l'entier quand elle en est à moins d'un dix-millième. */
function net(valeur: number): number {
  const entier = Math.round(valeur);
  return Math.abs(valeur - entier) < 1e-4 ? entier : Math.round(valeur * 1e6) / 1e6;
}

const sur = (centre: Point, rapport: number, p: Point): Point => ({ x: net(centre.x + rapport * (p.x - centre.x)), y: net(centre.y + rapport * (p.y - centre.y)) });

const ici = (schema: Schema, page: string | undefined, id: string) => page === undefined || (pageDeLObjet(schema, id) ?? "") === page;

/**
 * Ce qu'« Espacer » ou « Resserrer » ferait : sur les équipements choisis s'il y en a au moins deux sur la page, sinon
 * sur toute la page. Un équipement verrouillé reste en place. Rien : moins de deux équipements à bouger.
 */
export function espacement(schema: Schema, page: string | undefined, choisis: readonly string[], rapport: number): Espacement | null {
  const surLaPage = schema.equipements.filter((e) => ici(schema, page, e.id));
  const voulus = surLaPage.filter((e) => choisis.includes(e.id));
  const toute = voulus.length < 2;
  const cibles = toute ? surLaPage : voulus;
  const libres = cibles.filter((e) => !e.verrou);
  if (libres.length < 2) return null;
  const centre = {
    x: libres.reduce((somme, e) => somme + e.position.x, 0) / libres.length,
    y: libres.reduce((somme, e) => somme + e.position.y, 0) / libres.length,
  };
  return { centre, rapport, bouges: new Set(libres.map((e) => e.id)), page: toute, verrouilles: cibles.length - libres.length };
}

/** Une forme dessinée qui peut servir de cadre : ni une note, ni un texte, ni une flèche, ni une image. */
const estUnCadre = (n: Annotation) => n.forme !== undefined && n.forme !== "note" && n.forme !== "texte" && n.forme !== "fleche" && !n.fichier;

/** Écrit un espacement dans le schéma : un seul geste, qu'un seul « Annuler » défait. */
export function appliquerEspacement(schema: Schema, page: string | undefined, e: Espacement, rapport = e.rapport): void {
  const place = (p: Point) => sur(e.centre, rapport, p);
  const avant = new Map(schema.equipements.filter((x) => e.bouges.has(x.id)).map((x) => [x.id, x.position]));
  for (const equipement of schema.equipements) if (e.bouges.has(equipement.id)) equipement.position = place(equipement.position);

  // Un câble ou une relation entre deux équipements qui bougent : ses coudes et sa courbure suivent le même écart.
  const suit = (a: string, b: string) => e.bouges.has(a) && e.bouges.has(b);
  for (const lien of schema.liens) {
    if (!suit(lien.a.equipement, lien.b.equipement) || (lien.pageDuTrace !== undefined && page !== undefined && lien.pageDuTrace !== page)) continue;
    lien.points = lien.points.map(place);
    if (lien.palier) lien.palier = { axe: lien.palier.axe, position: net(e.centre[lien.palier.axe] + rapport * (lien.palier.position - e.centre[lien.palier.axe])) };
    if (lien.courbure !== undefined) lien.courbure = net(lien.courbure * rapport);
  }
  for (const relation of schema.relations) {
    if (!suit(relation.de, relation.vers)) continue;
    relation.points = relation.points.map(place);
    if (relation.courbure !== undefined) relation.courbure = net(relation.courbure * rapport);
  }

  if (e.page) {
    // Toute la page : les zones suivent, place et taille ; les notes et les textes suivent leur place, pas leur taille.
    for (const groupe of schema.groupes) {
      if (groupe.verrou || !ici(schema, page, groupe.id)) continue;
      const coin = place({ x: groupe.position.x + groupe.taille.largeur, y: groupe.position.y + groupe.taille.hauteur });
      groupe.position = place(groupe.position);
      groupe.taille = { largeur: net(coin.x - groupe.position.x), hauteur: net(coin.y - groupe.position.y) };
    }
    for (const note of schema.annotations) {
      if (note.fond || !ici(schema, page, note.id)) continue;
      const [largeur, hauteur] = [note.largeur ?? 0, note.hauteur ?? 0];
      const contient = [...avant.values()].some((p) => p.x > note.position.x && p.x < note.position.x + largeur && p.y > note.position.y && p.y < note.position.y + hauteur);
      if (note.forme === "fleche") {
        note.position = place(note.position);
        if (note.vers) note.vers = place(note.vers);
      } else if (estUnCadre(note) && contient) {
        // Un cadre dessiné autour d'équipements grandit avec eux, pour continuer à les contenir.
        const coin = place({ x: note.position.x + largeur, y: note.position.y + hauteur });
        note.position = place(note.position);
        note.largeur = net(coin.x - note.position.x);
        note.hauteur = net(coin.y - note.position.y);
      } else {
        const milieu = place({ x: note.position.x + largeur / 2, y: note.position.y + hauteur / 2 });
        note.position = { x: net(milieu.x - largeur / 2), y: net(milieu.y - hauteur / 2) };
      }
    }
    return;
  }

  // Quelques équipements seulement : une zone grandit s'il le faut pour garder les siens, avec la marge qu'elle leur laissait.
  for (const groupe of schema.groupes) {
    if (groupe.verrou) continue;
    const siens = schema.equipements.filter((x) => groupe.membres.includes(x.id) && e.bouges.has(x.id));
    if (siens.length === 0) continue;
    const [droite, bas] = [groupe.position.x + groupe.taille.largeur, groupe.position.y + groupe.taille.hauteur];
    const etendue = (lire: (x: (typeof siens)[number]) => Point, axe: "x" | "y") => [Math.min(...siens.map((x) => lire(x)[axe])), Math.max(...siens.map((x) => lire(x)[axe]))] as const;
    const cote = (axe: "x" | "y", debut: number, fin: number) => {
      const [min0, max0] = etendue((x) => avant.get(x.id) ?? x.position, axe);
      const [min1, max1] = etendue((x) => x.position, axe);
      return [Math.min(debut, min1 - Math.max(0, min0 - debut)), Math.max(fin, max1 + Math.max(0, fin - max0))] as const;
    };
    const [gauche, aDroite] = cote("x", groupe.position.x, droite);
    const [haut, enBas] = cote("y", groupe.position.y, bas);
    groupe.position = { x: net(gauche), y: net(haut) };
    groupe.taille = { largeur: net(aDroite - gauche), hauteur: net(enBas - haut) };
  }
}

/**
 * « Resserrer » peut-il se faire ? Non quand rien ne bougerait, ni quand deux équipements de la page se toucheraient
 * (icône contre icône, ou une icône sur le nom d'une autre).
 */
export function peutResserrer(schema: Schema, page: string | undefined, choisis: readonly string[]): boolean {
  const e = espacement(schema, page, choisis, 1 / RAPPORT_ESPACER);
  if (!e) return false;
  const apres = schema.equipements
    .filter((x) => ici(schema, page, x.id))
    .map((x) => ({ bouge: e.bouges.has(x.id), cote: coteDe(x), place: e.bouges.has(x.id) ? sur(e.centre, e.rapport, x.position) : x.position }));
  for (let i = 0; i < apres.length; i++) {
    for (let j = i + 1; j < apres.length; j++) {
      const [a, b] = [apres[i]!, apres[j]!];
      if (!a.bouge && !b.bouge) continue;
      const demi = (a.cote + b.cote) / 2;
      if (Math.abs(a.place.x - b.place.x) < demi + 16 && Math.abs(a.place.y - b.place.y) < demi + 30) return false;
    }
  }
  return true;
}

/** Ce que le geste a fait, en une phrase. */
export function texteDeLEspacement(e: Espacement): string {
  const plus = e.rapport > 1;
  const quoi = e.page
    ? `Page ${plus ? `espacée de ${Math.round((e.rapport - 1) * 100)} %` : "resserrée"}`
    : `${e.bouges.size} équipements ${plus ? `espacés de ${Math.round((e.rapport - 1) * 100)} %` : "resserrés"}`;
  const restes = e.verrouilles === 0 ? "" : e.verrouilles === 1 ? " 1 équipement verrouillé est resté en place." : ` ${e.verrouilles} équipements verrouillés sont restés en place.`;
  return `${quoi}.${restes} Ctrl+Z pour annuler.`;
}
