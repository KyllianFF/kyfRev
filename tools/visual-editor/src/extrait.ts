// Remplacement d'un extrait de Markdown dans le document de l'éditeur.
//
// L'extrait est cherché dans le texte que l'éditeur rendrait à cet instant. Le
// texte corrigé est relu, et seuls les blocs de premier niveau qui diffèrent
// sont échangés : le reste du document garde ses nœuds, donc son écriture
// d'origine, et l'échange est une seule transaction que Ctrl+Z annule.

import { Fragment, type Node } from "prosemirror-model";
import { depuisMarkdown, type Origine, versMarkdown } from "./markdown";

/**
 * Le passage entre deux positions : le Markdown de la sélection quand elle tient dans un seul bloc de texte, et celui des
 * blocs de premier niveau touchés, tels que l'éditeur les rendrait (donc tels que `echangeDExtrait` les retrouve). Rien
 * dans du code, ni quand un bloc touché n'est pas du texte (dessin, image, formule, exercice).
 */
export function passageDe(doc: Node, origine: Origine | null, de: number, a: number): { selection: string | null; paragraph: string | null } {
  const rien = { selection: null, paragraph: null };
  if (doc.childCount === 0) return rien;
  const $de = doc.resolve(Math.min(de, a));
  const $a = doc.resolve(Math.max(de, a));
  if ($de.depth === 0 || $a.depth === 0) return rien;
  const premier = $de.index(0);
  const dernier = $a.index(0);
  const blocs: Node[] = [];
  for (let rang = premier; rang <= dernier; rang++) {
    const bloc = doc.child(rang);
    if (bloc.isAtom || bloc.type.spec.code) return rien;
    blocs.push(bloc);
  }
  const paragraph = versMarkdown(doc.type.create(doc.attrs, Fragment.fromArray(blocs)), origine).trim();
  if (paragraph === "") return rien;
  let selection: string | null = null;
  if ($de.pos !== $a.pos && $de.sameParent($a) && $de.parent.isTextblock && !$de.parent.type.spec.code) {
    try {
      const morceau = doc.type.schema.nodes.paragraph!.create(null, doc.slice($de.pos, $a.pos).content);
      selection = versMarkdown(doc.type.create(null, morceau), null).trim() || null;
    } catch {
      // Un contenu qu'un paragraphe ne peut pas porter : c'est le bloc entier qui est visé.
      selection = null;
    }
  }
  return { selection, paragraph };
}

/** Ce qu'il faut échanger dans le document : de `de` à `a`, par `contenu`. */
export type Echange = { de: number; a: number; contenu: Fragment };

/** L'échange qui remplace la première occurrence de `extrait` par `propose` ; rien si l'extrait n'y est pas ou si rien ne change. */
export function echangeDExtrait(doc: Node, origine: Origine | null, extrait: string, propose: string): Echange | null {
  if (extrait === "") return null;
  const texte = versMarkdown(doc, origine);
  const ou = texte.indexOf(extrait);
  if (ou < 0) return null;
  const voulu = depuisMarkdown(texte.slice(0, ou) + propose + texte.slice(ou + extrait.length)).doc;
  const avant = doc.childCount;
  const apres = voulu.childCount;
  let tete = 0;
  while (tete < avant && tete < apres && doc.child(tete).eq(voulu.child(tete))) tete++;
  let queue = 0;
  while (queue < avant - tete && queue < apres - tete && doc.child(avant - 1 - queue).eq(voulu.child(apres - 1 - queue))) queue++;
  if (tete === avant && tete === apres) return null;
  let de = 0;
  for (let rang = 0; rang < tete; rang++) de += doc.child(rang).nodeSize;
  let a = de;
  for (let rang = tete; rang < avant - queue; rang++) a += doc.child(rang).nodeSize;
  const blocs: Node[] = [];
  for (let rang = tete; rang < apres - queue; rang++) blocs.push(voulu.child(rang));
  return { de, a, contenu: Fragment.fromArray(blocs) };
}
