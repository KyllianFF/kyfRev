// Les images des schémas (37C) : un plan d'étage, une photo de baie, rangés dans `schemas/images/` du coffre. L'îlot
// ne lit pas le disque : il demande chaque image à l'application, une fois, et la garde ici, en adresse `data:` que le
// dessin pose telle quelle (à l'écran, à l'export, à l'impression). Le dessin est synchrone : une image pas encore
// lue ne se dessine pas ; `chargerImages` les lit toutes avant une sortie.

import type { Annotation, Schema } from "./modele";

/** Une image lue : son adresse `data:`, et sa taille naturelle (0 tant qu'elle n'est pas mesurée). */
export type ImageLue = { url: string; largeur: number; hauteur: number };

/** Les types d'image qu'un schéma accepte, et leur type MIME. */
export const TYPES_IMAGE: Record<string, string> = {
  png: "image/png",
  jpg: "image/jpeg",
  jpeg: "image/jpeg",
  svg: "image/svg+xml",
};

const lues = new Map<string, ImageLue>();
const enCours = new Map<string, Promise<ImageLue | undefined>>();
const ecouteurs = new Set<() => void>();

/** Ce qui lit une image du coffre : le pont vers l'application, sauf dans les essais. */
export type Lecteur = (fichier: string) => Promise<{ type: string; donnees: string }>;
let lecteur: Lecteur | null = null;

/** Donne ce qui lit les images du coffre (l'application). */
export function lireImagesAvec(nouveau: Lecteur | null): void {
  lecteur = nouveau;
}

/** Prévient `ecouteur` à chaque image qui arrive ; rend de quoi ne plus l'écouter. */
export function ecouterImages(ecouteur: () => void): () => void {
  ecouteurs.add(ecouteur);
  return () => ecouteurs.delete(ecouteur);
}

const prevenir = () => {
  for (const ecouteur of ecouteurs) ecouteur();
};

/** L'image d'un fichier, si elle est lue. */
export const imageDe = (fichier: string | undefined): ImageLue | undefined => (fichier ? lues.get(fichier) : undefined);

/** Le type MIME d'après l'extension d'un nom de fichier ; rien pour ce qui n'est pas une image acceptée. */
export function typeDuFichier(nom: string): string | undefined {
  const extension = /\.([a-z0-9]+)$/i.exec(nom)?.[1]?.toLowerCase() ?? "";
  return TYPES_IMAGE[extension];
}

/** Garde une image déjà en main (lue d'un fichier importé, ou dans un essai), sous son nom. */
export function retenirImage(fichier: string, url: string, largeur = 0, hauteur = 0): ImageLue {
  const image = { url, largeur, hauteur };
  lues.set(fichier, image);
  prevenir();
  if (largeur === 0) void mesurer(fichier, image);
  return image;
}

/** La taille naturelle d'une image, mesurée par le moteur quand il y en a un. */
async function mesurer(fichier: string, image: ImageLue): Promise<void> {
  if (typeof Image === "undefined") return;
  const element = new Image();
  element.src = image.url;
  try {
    await element.decode();
  } catch {
    // Une image illisible garde une taille inconnue : elle reste à la place qu'on lui donne.
    return;
  }
  if (lues.get(fichier) !== image) return;
  lues.set(fichier, { ...image, largeur: element.naturalWidth, hauteur: element.naturalHeight });
  prevenir();
}

/** Une image est claire quand la moyenne de ce qu'elle montre dépasse ce seuil de luminance (0 : noir, 1 : blanc). */
export const SEUIL_CLAIR = 0.6;

/**
 * Dit si des pixels (rouge, vert, bleu, alpha, de 0 à 255) font une image claire (53E). Ce qui est transparent laisse
 * voir le plan et ne cache rien : il compte comme du blanc. Sans pixel, l'image est claire.
 */
export function estClaire(pixels: ArrayLike<number>): boolean {
  let somme = 0;
  let nombre = 0;
  for (let i = 0; i + 3 < pixels.length; i += 4) {
    const alpha = (pixels[i + 3] ?? 0) / 255;
    const luminance = 0.2126 * (pixels[i] ?? 0) + 0.7152 * (pixels[i + 1] ?? 0) + 0.0722 * (pixels[i + 2] ?? 0);
    somme += alpha * luminance + (1 - alpha) * 255;
    nombre++;
  }
  return nombre === 0 || somme / nombre / 255 >= SEUIL_CLAIR;
}

/** Le côté de la vignette sur laquelle la clarté se mesure : une moyenne n'a pas besoin de plus. */
const COTE_MESURE = 32;

/**
 * Mesure si une image est claire, à son import (53E) : elle est réduite à une vignette, dont on fait la moyenne. Sans
 * moteur pour la dessiner (les essais), ou si elle ne se lit pas : foncée, le réglage prudent.
 */
export async function clarteDe(url: string): Promise<boolean> {
  if (typeof Image === "undefined" || typeof document === "undefined") return false;
  const element = new Image();
  element.src = url;
  try {
    await element.decode();
    const toile = document.createElement("canvas");
    toile.width = COTE_MESURE;
    toile.height = COTE_MESURE;
    const pinceau = toile.getContext("2d");
    if (!pinceau) return false;
    pinceau.drawImage(element, 0, 0, COTE_MESURE, COTE_MESURE);
    return estClaire(pinceau.getImageData(0, 0, COTE_MESURE, COTE_MESURE).data);
  } catch {
    // Une image illisible, ou que le moteur refuse de relire : foncée, à 50 %, où rien ne se perd.
    return false;
  }
}

/** Lit une image du coffre (une seule fois, même demandée plusieurs fois) ; rien si elle ne se lit pas. */
export function chargerImage(fichier: string): Promise<ImageLue | undefined> {
  const deja = lues.get(fichier);
  if (deja) return Promise.resolve(deja);
  const attente = enCours.get(fichier);
  if (attente) return attente;
  if (!lecteur) return Promise.resolve(undefined);
  const lire = lecteur;
  const promesse = (async () => {
    try {
      const { type, donnees } = await lire(fichier);
      if (!Object.values(TYPES_IMAGE).includes(type)) return undefined;
      const image = { url: `data:${type};base64,${donnees}`, largeur: 0, hauteur: 0 };
      lues.set(fichier, image);
      // Mesurée avant d'être rendue : qui la pose connaît sa proportion.
      await mesurer(fichier, image);
      prevenir();
      return lues.get(fichier);
    } catch {
      // Une image absente ou refusée ne se dessine pas ; le reste du schéma, si.
      return undefined;
    } finally {
      enCours.delete(fichier);
    }
  })();
  enCours.set(fichier, promesse);
  return promesse;
}

/** Les images d'un schéma (ses annotations « image »). */
export const imagesDuSchema = (schema: Pick<Schema, "annotations">): Annotation[] =>
  schema.annotations.filter((n) => n.forme === "image");

/** Lit toutes les images d'un schéma, avant de le dessiner pour une sortie (export, impression). */
export async function chargerImages(schema: Pick<Schema, "annotations">): Promise<void> {
  const fichiers = new Set(imagesDuSchema(schema).flatMap((n) => (n.fichier ? [n.fichier] : [])));
  await Promise.all([...fichiers].map(chargerImage));
}

/** Oublie les images lues (dans les essais). */
export function oublierImages(): void {
  lues.clear();
  enCours.clear();
  prevenir();
}
