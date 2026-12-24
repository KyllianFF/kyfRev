// Changer la casse, avec les règles de l'éditeur de kyfRev (tools/visual-editor/src/casse.ts). Le texte garde sa longueur,
// caractère pour caractère : la mise en forme ne bouge pas.

/** Les casses, dans l'ordre du menu. */
export const CASSES = [
  ["phrase", "Majuscule en début de phrase"],
  ["minuscules", "minuscules"],
  ["capitales", "CAPITALES"],
  ["mots", "1re Lettre Des Mots En Majuscule"],
  ["inversee", "iNVERSER lA cASSE"],
  ["alternee", "uNe LeTtRe SuR dEuX"],
];
/** L'ordre de Maj+F3. */
const CYCLE = ["phrase", "minuscules", "capitales", "mots"];

const LETTRE = /\p{L}/u;
const DANS_UN_MOT = /[\p{L}\p{N}\p{M}'’]/u;
const memeLongueur = (avant, apres) => (apres.length === avant.length ? apres : avant);
const majuscule = (c) => memeLongueur(c, c.toUpperCase());
const minuscule = (c) => memeLongueur(c, c.toLowerCase());

export function changerCasse(texte, casse) {
  const lettres = [...texte];
  if (casse === "minuscules") return lettres.map(minuscule).join("");
  if (casse === "capitales") return lettres.map(majuscule).join("");
  if (casse === "mots") return lettres.map((c, i) => (!LETTRE.test(c) ? c : DANS_UN_MOT.test(lettres[i - 1] ?? "") ? minuscule(c) : majuscule(c))).join("");
  if (casse === "inversee") return lettres.map((c) => (c === majuscule(c) ? minuscule(c) : majuscule(c))).join("");
  if (casse === "alternee") {
    let rang = 0;
    return lettres.map((c) => (LETTRE.test(c) ? (rang++ % 2 === 0 ? majuscule(c) : minuscule(c)) : c)).join("");
  }
  let debut = true;
  let fin = false;
  return lettres
    .map((c) => {
      if (LETTRE.test(c)) {
        const ecrite = debut ? majuscule(c) : minuscule(c);
        debut = fin = false;
        return ecrite;
      }
      if (c === "\n") debut = true;
      else if (/[.!?…]/.test(c)) fin = true;
      else if (/\s/.test(c)) {
        debut ||= fin;
        fin = false;
      } else if (!(fin && /[»"”’')\]]/.test(c))) fin = false;
      return c;
    })
    .join("");
}

export function casseSuivante(texte) {
  const ici = CYCLE.findIndex((casse) => changerCasse(texte, casse) === texte);
  return ici < 0 ? "phrase" : CYCLE[(ici + 1) % CYCLE.length];
}

/** Le mot où est le curseur : { de, a } ; rien entre deux espaces. */
export function motAutour(texte, position) {
  let de = position;
  let a = position;
  while (de > 0 && DANS_UN_MOT.test(texte[de - 1])) de--;
  while (a < texte.length && DANS_UN_MOT.test(texte[a])) a++;
  return a > de ? { de, a } : null;
}
