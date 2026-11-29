// Les illustrations des types d'équipements, chacune en SVG autonome, pour l'application : la carte d'un équipement marqué
// dans une fiche (34D) montre celle du catalogue sans ouvrir l'éditeur. La construction de l'îlot les écrit dans
// `illustrations.json`, à côté du dessin des schémas ; l'application en fait une image par la page cachée des dessins.

import { definition, TYPES } from "./catalogue";
import { couleurDuType } from "./dessin";
import { DEFINITIONS_ILLUSTRATIONS, emprise, illustration } from "./illustrations";

/** Le blanc laissé autour de l'emprise de l'illustration, dans son carré de 64. */
const MARGE = 2;

/**
 * L'illustration d'un type, à la couleur de sa famille, cadrée sur son emprise (un switch est plus large que haut) : elle
 * se pose à côté d'un nom sans blanc autour. Un type inconnu prend celle d'un équipement générique, comme dans l'éditeur.
 */
export function illustrationAutonome(type: string): string {
  const def = definition(type);
  const [x0, y0, x1, y1] = emprise(def.icone);
  const [x, y] = [Math.max(0, x0 - MARGE), Math.max(0, y0 - MARGE)];
  const [largeur, hauteur] = [Math.min(64, x1 + MARGE) - x, Math.min(64, y1 + MARGE) - y];
  return `<svg xmlns="http://www.w3.org/2000/svg" width="${largeur}" height="${hauteur}" viewBox="${x} ${y} ${largeur} ${hauteur}"><defs>${DEFINITIONS_ILLUSTRATIONS}</defs>${illustration(def.icone, couleurDuType(type))}</svg>`;
}

/** Toutes les illustrations du catalogue, par type. */
export const illustrationsDesTypes = (): Record<string, string> =>
  Object.fromEntries(TYPES.map((t) => [t.type, illustrationAutonome(t.type)]));
