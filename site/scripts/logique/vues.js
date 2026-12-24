// D'une vue à l'autre : la sélection de la feuille retrouvée dans le Markdown, et l'inverse. On y pose deux repères qui ne
// sont pas du texte, on écrit (ou on lit), et on regarde où ils sont arrivés.
import { ecrire, lire, texteDe } from "./markdown.js";
import { contenu, curseur, ecrireTexte, endroits, estVide, finir, trancher } from "./mise-en-forme.js";

const DE = "\u{e000}";
const A = "\u{e001}";
const SIGNES = /^\s*(?:(?:>|#{1,6}|[-*+](?: \[[ xX]\])?|\d+[.)])[ \t]+|\|[ \t]?)+/;

/** Où est la sélection de la feuille dans son Markdown. */
export function versMarkdown({ unites, sel }, texte) {
  const { texte: _a, dur: _b, ...avant } = trancher(contenu(unites, sel.a), sel.a.o - 1, sel.a.o)[0] ?? {};
  const { texte: _c, dur: _d, ...apres } = trancher(contenu(unites, sel.de), sel.de.o, sel.de.o + 1)[0] ?? {};
  let marque = ecrireTexte({ unites, sel: curseur(sel.a) }, A, avant);
  marque = ecrireTexte({ ...marque, sel: curseur(sel.de) }, DE, estVide(sel) ? avant : apres);
  // Une espace en fin de ligne ne s'écrit pas ; le repère qui la suit ne la retient pas.
  const ecrit = ecrire(marque.unites).replace(/[ \t]+(?=[\u{e000}\u{e001}]*(?:\n|$))/gu, "");
  if (ecrit.replace(DE, "").replace(A, "") === texte) return { de: ecrit.indexOf(DE), a: ecrit.replace(DE, "").indexOf(A) };
  const debut = sel.de.u === 0 ? 0 : Math.min(texte.length, ecrire(unites.slice(0, sel.de.u)).length + 2);
  return { de: debut, a: debut };
}

/** Où est la sélection du Markdown dans la feuille. */
export function versFeuille(texte, de, a) {
  const unites = finir(lire(texte));
  const apresSignes = (o) => {
    const debut = o === 0 ? 0 : texte.lastIndexOf("\n", o - 1) + 1;
    return Math.max(o, debut + (SIGNES.exec(texte.slice(debut).split("\n", 1)[0])?.[0].length ?? 0));
  };
  const [d, f] = [apresSignes(de), Math.max(apresSignes(de), a)];
  const marquees = finir(lire(texte.slice(0, d) + DE + texte.slice(d, f) + A + texte.slice(f)));
  const trouver = (repere, autre) => {
    for (const endroit of endroits(marquees)) {
      const ici = texteDe(contenu(marquees, endroit)).replace(autre, "");
      if (ici.includes(repere)) return { ...endroit, o: ici.indexOf(repere) };
    }
    return null;
  };
  const [debut, fin] = [trouver(DE, A), trouver(A, DE)];
  if (marquees.length === unites.length && debut && fin && [debut, fin].every((p) => p.o <= texteDe(contenu(unites, p)).length && unites[p.u]?.genre === marquees[p.u].genre)) return { unites, sel: { de: debut, a: fin } };
  const u = Math.max(0, Math.min(unites.length, lire(texte.slice(0, d)).length) - 1);
  return { unites, sel: curseur({ ...(endroits(unites).find((e) => e.u >= u) ?? endroits(unites).at(-1)), o: 0 }) };
}
