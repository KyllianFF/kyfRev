// Garder un import (29E, 37B) : ce qui se fait au moment de « Garder », dans la liste comme dans l'éditeur. Les types
// choisis pour les formes inconnues s'appliquent (et se retiennent si on l'a demandé) ; les images tirées d'un fichier
// Visio entrent alors seulement dans le coffre, et le schéma suit leur nom s'il a fallu le changer.

import { api } from "../api";
import { imageDe, retenirImage } from "./images";
import { type ImageImportee, type Importe, choixRetenus, lireFichierAImporter, retenirChoix } from "./importation";
import type { Schema } from "./modele";
import { appliquerChoix } from "./visio";

/** Lit le fichier choisi pour l'import, par l'application (texte, ou octets d'un .vsdx), avec les choix retenus du poste. */
export const lireFichierChoisi = (chemin: string): Promise<Importe> =>
  lireFichierAImporter(chemin, { texte: (c) => api.lireImportSchema(c), visio: (c) => api.lireImportVisio(c) }, choixRetenus());

/** Range les images d'un import dans le coffre ; rend les noms qui ont changé (une image du même nom y était déjà). */
export async function rangerImages(images: readonly ImageImportee[]): Promise<Map<string, string>> {
  const renommees = new Map<string, string>();
  for (const image of images) {
    const nom = await api.ajouterImageSchema(image.nom, image.octets);
    if (nom !== image.nom) {
      renommees.set(image.nom, nom);
      const lue = imageDe(image.nom);
      if (lue) retenirImage(nom, lue.url, lue.largeur, lue.hauteur);
    }
  }
  return renommees;
}

/** Les images du schéma suivent leur nouveau nom ; rend vrai si l'une a changé. */
export function renommerImages(schema: Schema, renommees: ReadonlyMap<string, string>): boolean {
  let change = false;
  for (const n of schema.annotations) {
    const nouveau = n.fichier ? renommees.get(n.fichier) : undefined;
    if (nouveau) {
      n.fichier = nouveau;
      change = true;
    }
  }
  return change;
}

/**
 * Ce que « Garder » fait au schéma importé, avant qu'il entre : les types choisis (retenus si on l'a demandé). Rend le
 * nombre d'équipements changés.
 */
export function appliquerLesChoix(schema: Schema, importe: Pick<Importe, "compteRendu">, choix: ReadonlyMap<string, string>, retenir: boolean): number {
  const inconnues = importe.compteRendu?.visio?.inconnues ?? [];
  if (retenir && inconnues.length > 0) {
    // Tous les types montrés se retiennent, ceux qu'on a laissés comme ceux qu'on a changés.
    retenirChoix(new Map(inconnues.map((f) => [f.nom, choix.get(f.nom) ?? f.type])));
  }
  return appliquerChoix(schema, inconnues, choix);
}
