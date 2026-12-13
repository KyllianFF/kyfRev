// Le tracé d'une relation au clavier (53E) : Tab passe d'une cible possible à l'autre, dans l'ordre de lecture du plan.

import type { Point } from "./modele";

/** Ce qu'il faut d'un équipement pour le ranger : son identifiant et sa place. */
export type Cible = { id: string; position: Point };

/** Les cibles dans l'ordre de lecture : de haut en bas, puis de gauche à droite ; à place égale, par identifiant. */
export function ciblesEnOrdre(cibles: readonly Cible[]): Cible[] {
  return [...cibles].sort((a, b) => a.position.y - b.position.y || a.position.x - b.position.x || a.id.localeCompare(b.id));
}

/**
 * La cible d'après `actuelle` (ou d'avant, `sens` à -1), en faisant le tour. Sans cible actuelle, ou si elle n'est plus
 * là : la première (la dernière en reculant). Rien quand il n'y a aucune cible.
 */
export function cibleSuivante(cibles: readonly Cible[], actuelle: string | null, sens: -1 | 1 = 1): string | null {
  const rangees = ciblesEnOrdre(cibles);
  if (rangees.length === 0) return null;
  const rang = actuelle === null ? -1 : rangees.findIndex((c) => c.id === actuelle);
  if (rang < 0) return (sens === 1 ? rangees[0] : rangees[rangees.length - 1])?.id ?? null;
  return rangees[(rang + sens + rangees.length) % rangees.length]?.id ?? null;
}
