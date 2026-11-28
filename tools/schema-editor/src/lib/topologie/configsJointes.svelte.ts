// Les configurations jointes à un équipement (35B) : des fichiers texte du coffre, datés, jamais remplacés. Ici, ce qui se
// lit sans le coffre : leur date, leur origine, et la comparaison de deux d'entre elles.

import type { OrigineConfig } from "../api";

/** Une configuration de plus a été jointe : les listes ouvertes se relisent. */
export const configs = $state({ revision: 0 });

export const ORIGINES: Record<OrigineConfig, string> = { importee: "importée", collee: "collée", jointe: "jointe" };

/** « 2026-11-28T14:02:00 » → « 28/11/2026, 14:02 ». */
export function dateDeLaConfig(le: string): string {
  const m = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})/.exec(le);
  return m ? `${m[3]}/${m[2]}/${m[1]}, ${m[4]}:${m[5]}` : le;
}

export type LigneComparee = { genre: "egale" | "retiree" | "ajoutee"; texte: string };

/** Au-delà, les deux textes se montrent l'un après l'autre plutôt que ligne à ligne. */
const LIGNES_MAX = 6000;

/** Compare deux configurations ligne à ligne (plus longue suite commune) : ce qui reste, ce qui part, ce qui arrive. */
export function comparerLignes(avant: string, apres: string): LigneComparee[] {
  const a = avant.replace(/\r\n?/g, "\n").split("\n");
  const b = apres.replace(/\r\n?/g, "\n").split("\n");
  if (a.length > LIGNES_MAX || b.length > LIGNES_MAX) {
    return [...a.map((texte) => ({ genre: "retiree" as const, texte })), ...b.map((texte) => ({ genre: "ajoutee" as const, texte }))];
  }
  // longueurs[i][j] : la plus longue suite commune de a[i..] et b[j..].
  const longueurs = Array.from({ length: a.length + 1 }, () => new Uint16Array(b.length + 1));
  for (let i = a.length - 1; i >= 0; i--) {
    const ligne = longueurs[i] as Uint16Array;
    const suivante = longueurs[i + 1] as Uint16Array;
    for (let j = b.length - 1; j >= 0; j--) {
      ligne[j] = a[i] === b[j] ? (suivante[j + 1] as number) + 1 : Math.max(suivante[j] as number, ligne[j + 1] as number);
    }
  }
  const lignes: LigneComparee[] = [];
  let [i, j] = [0, 0];
  while (i < a.length && j < b.length) {
    if (a[i] === b[j]) {
      lignes.push({ genre: "egale", texte: a[i] as string });
      i++;
      j++;
    } else if (((longueurs[i + 1] as Uint16Array)[j] as number) >= ((longueurs[i] as Uint16Array)[j + 1] as number)) {
      lignes.push({ genre: "retiree", texte: a[i++] as string });
    } else lignes.push({ genre: "ajoutee", texte: b[j++] as string });
  }
  while (i < a.length) lignes.push({ genre: "retiree", texte: a[i++] as string });
  while (j < b.length) lignes.push({ genre: "ajoutee", texte: b[j++] as string });
  return lignes;
}
