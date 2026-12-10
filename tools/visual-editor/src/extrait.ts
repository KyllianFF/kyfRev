// Remplacement d'un extrait de Markdown dans le document de l'éditeur.
//
// L'extrait est cherché dans le texte que l'éditeur rendrait à cet instant. Le
// texte corrigé est relu, et seuls les blocs de premier niveau qui diffèrent
// sont échangés : le reste du document garde ses nœuds, donc son écriture
// d'origine, et l'échange est une seule transaction que Ctrl+Z annule.

import { Fragment, type Node } from "prosemirror-model";
import { depuisMarkdown, type Origine, versMarkdown } from "./markdown";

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
