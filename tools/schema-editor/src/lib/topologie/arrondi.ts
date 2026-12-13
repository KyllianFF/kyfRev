// Le chemin SVG d'un câble « à angle » (57A) : ses coins arrondis, et un petit pont là où il enjambe un autre câble.
// Seul le dessin change : le tracé (ses points, ses étiquettes, la prise du pointeur) reste celui de la mise en page.

import type { Point } from "./modele";

/** Rayon d'un coin ; plus petit quand un des deux segments est court. */
export const RAYON_DES_COINS = 8;
/** Rayon du demi-cercle d'un pont. */
export const RAYON_DU_PONT = 6;
/** En deçà de cette distance d'un bout de segment, pas de pont : il mordrait sur le coin ou sur l'icône. */
const GARDE = RAYON_DES_COINS + RAYON_DU_PONT;

const f = (v: number) => v.toFixed(1);
const horizontal = (a: Point, b: Point) => Math.abs(a.y - b.y) < 0.5 && Math.abs(a.x - b.x) > 0.5;
const vertical = (a: Point, b: Point) => Math.abs(a.x - b.x) < 0.5 && Math.abs(a.y - b.y) > 0.5;

/**
 * Le chemin d'un tracé, coins arrondis. `ponts` : les points de ce tracé, sur ses segments horizontaux, où il
 * passe par-dessus un autre câble.
 */
export function cheminArrondi(points: Point[], ponts: Point[] = [], rayon = RAYON_DES_COINS): string {
  const premier = points[0];
  if (!premier) return "";
  let d = `M${f(premier.x)} ${f(premier.y)}`;
  for (let i = 1; i < points.length; i++) {
    const [a, b, c] = [points[i - 1] as Point, points[i] as Point, points[i + 1]];
    const longueur = Math.hypot(b.x - a.x, b.y - a.y);
    if (longueur < 0.01) continue;
    const suivante = c ? Math.hypot(c.x - b.x, c.y - b.y) : 0;
    // Le coin prend au plus la moitié de chacun de ses deux segments.
    const r = c ? Math.min(rayon, longueur / 2, suivante / 2) : 0;
    if (horizontal(a, b)) {
      const sens = b.x > a.x ? 1 : -1;
      const sur = ponts
        .filter((p) => Math.abs(p.y - a.y) < 0.5 && (p.x - a.x) * sens > GARDE && (b.x - p.x) * sens > GARDE)
        .sort((p, q) => (p.x - q.x) * sens);
      let dernier = Number.NEGATIVE_INFINITY;
      for (const p of sur) {
        // Deux câbles trop serrés pour deux ponts : un seul, sur le premier.
        if (Math.abs(p.x - dernier) < 2 * RAYON_DU_PONT + 1) continue;
        d += ` L${f(p.x - sens * RAYON_DU_PONT)} ${f(a.y)} A${RAYON_DU_PONT} ${RAYON_DU_PONT} 0 0 ${sens > 0 ? 1 : 0} ${f(p.x + sens * RAYON_DU_PONT)} ${f(a.y)}`;
        dernier = p.x;
      }
    }
    if (!c || r < 0.5) {
      d += ` L${f(b.x)} ${f(b.y)}`;
      continue;
    }
    const avant = { x: b.x - ((b.x - a.x) / longueur) * r, y: b.y - ((b.y - a.y) / longueur) * r };
    const apres = { x: b.x + ((c.x - b.x) / suivante) * r, y: b.y + ((c.y - b.y) / suivante) * r };
    d += ` L${f(avant.x)} ${f(avant.y)} Q${f(b.x)} ${f(b.y)} ${f(apres.x)} ${f(apres.y)}`;
  }
  return d;
}

/**
 * Les ponts de chaque tracé : là où un de ses segments horizontaux croise un segment vertical d'un autre tracé.
 * Entre deux câbles à angle, un croisement oppose toujours un segment horizontal à un vertical : c'est
 * l'horizontal qui enjambe, donc un seul pont par croisement.
 */
export function pontsDesTraces(traces: Point[][], groupes?: number[]): Point[][] {
  const verticaux = traces.flatMap((trace, k) =>
    trace.slice(1).flatMap((b, i) => {
      const a = trace[i] as Point;
      return vertical(a, b) ? [{ k, x: a.x, y0: Math.min(a.y, b.y), y1: Math.max(a.y, b.y) }] : [];
    }),
  );
  return traces.map((trace, k) => {
    const ponts: Point[] = [];
    for (let i = 1; i < trace.length; i++) {
      const [a, b] = [trace[i - 1] as Point, trace[i] as Point];
      if (!horizontal(a, b)) continue;
      const [x0, x1] = [Math.min(a.x, b.x), Math.max(a.x, b.x)];
      for (const v of verticaux) {
        // Les brins d'un même câble ne s'enjambent pas entre eux.
        if (v.k === k || (groupes && groupes[v.k] === groupes[k])) continue;
        // Un vrai croisement : l'autre continue des deux côtés, à distance de ses propres bouts.
        if (v.x > x0 + GARDE && v.x < x1 - GARDE && a.y > v.y0 + RAYON_DU_PONT && a.y < v.y1 - RAYON_DU_PONT) ponts.push({ x: v.x, y: a.y });
      }
    }
    return ponts;
  });
}
