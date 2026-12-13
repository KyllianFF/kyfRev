// Le plan qui glisse d'un état à un autre (57C) : « Réorganiser » montre où va chaque équipement au lieu de tout poser
// d'un coup. Rien n'est écrit ici : c'est un état intermédiaire, pour le calque de prévisualisation.

import type { Point, Schema } from "./modele";

/** Départ rapide, arrivée douce. */
export const adoucir = (t: number): number => 1 - (1 - Math.min(1, Math.max(0, t))) ** 3;

const entre = (a: Point, b: Point, t: number): Point => ({ x: a.x + (b.x - a.x) * t, y: a.y + (b.y - a.y) * t });

/**
 * L'état du plan à la fraction `t` du chemin entre `depart` et `arrivee` : celui d'arrivée (ses câbles, ses points de
 * passage), où les équipements, les groupes et les annotations qui existaient au départ sont encore en route.
 */
export function etapeEntre(depart: Schema, arrivee: Schema, t: number): Schema {
  const etape = structuredClone(arrivee);
  const avant = new Map<string, Point>();
  for (const o of [...depart.equipements, ...depart.groupes, ...depart.annotations]) avant.set(o.id, o.position);
  for (const o of [...etape.equipements, ...etape.groupes, ...etape.annotations]) {
    const d = avant.get(o.id);
    if (d) o.position = entre(d, o.position, t);
  }
  return etape;
}

/** Vrai si quelque chose change de place entre les deux états : sinon, rien à faire glisser. */
export function bouge(depart: Schema, arrivee: Schema): boolean {
  const avant = new Map(depart.equipements.map((e) => [e.id, e.position]));
  return arrivee.equipements.some((e) => {
    const d = avant.get(e.id);
    return d !== undefined && (Math.abs(d.x - e.position.x) > 0.5 || Math.abs(d.y - e.position.y) > 0.5);
  });
}
