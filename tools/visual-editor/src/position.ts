// L'ancre de position dans la vue de l'éditeur (ancre.ts) : relevée sur ses blocs de texte, et retrouvée pour y défiler.
// La page compte en pixels CSS depuis le haut de sa fenêtre ; l'application fait la conversion vers les siennes.

import type { Node } from "prosemirror-model";
import type { EditorView } from "prosemirror-view";
import { type Ancre, cleDuTexte, releverAncre, retrouver } from "./ancre";
import { ascenseur } from "./defilement";

/** Un bloc de texte de la fiche : sa clé, sa place dans le document et son élément. */
interface BlocDeTexte {
  cle: string;
  position: number;
  element: HTMLElement;
}

/** Un code montré en dessin n'est pas du texte à lire : la lecture le montre en image. */
function estUnDessin(element: HTMLElement): boolean {
  return element.classList.contains("bloc-dessin") && !element.classList.contains("en-edition") && !element.classList.contains("dessin-impossible");
}

/** Les blocs de texte de la fiche, dans l'ordre : paragraphes (des listes et des tableaux aussi), titres, code. */
function blocsDeTexte(vue: EditorView): BlocDeTexte[] {
  const blocs: BlocDeTexte[] = [];
  vue.state.doc.descendants((noeud: Node, position: number) => {
    if (!noeud.isTextblock) return true;
    const element = vue.nodeDOM(position);
    const cle = cleDuTexte(noeud.textContent);
    if (cle.length > 0 && element instanceof HTMLElement && !estUnDessin(element)) blocs.push({ cle, position, element });
    return false;
  });
  return blocs;
}

/**
 * Le haut de la première ligne du bloc, depuis le haut de la fenêtre : le haut de sa boîte de ligne, comme la lecture le
 * mesure, et non celui des lettres. NaN s'il n'est pas affiché (une section repliée).
 */
function hautDuBloc(vue: EditorView, bloc: BlocDeTexte): number {
  if (bloc.element.getClientRects().length === 0) return Number.NaN;
  let lettres: { top: number; bottom: number };
  try {
    lettres = vue.coordsAtPos(bloc.position + 1, 1);
  } catch {
    return bloc.element.getBoundingClientRect().top;
  }
  const ligne = Number.parseFloat(getComputedStyle(bloc.element).lineHeight);
  const hauteur = lettres.bottom - lettres.top;
  return Number.isFinite(ligne) && ligne > hauteur ? lettres.top - (ligne - hauteur) / 2 : lettres.top;
}

/** L'ancre de la vue : le bloc de texte en haut, et son haut ; rien sans texte. */
export function ancreDeLaVue(vue: EditorView): Ancre | null {
  const blocs = blocsDeTexte(vue);
  return releverAncre(
    blocs.map((bloc) => ({ cle: bloc.cle, haut: hautDuBloc(vue, bloc) })),
    vue.dom.ownerDocument.defaultView?.innerHeight ?? 0,
  );
}

/**
 * Fait défiler la vue pour que le bloc de l'ancre soit à son haut, d'un coup. Rend le haut où il est arrivé (plus bas que
 * voulu en haut de la fiche, plus haut en bas), ou rien s'il n'y a pas de bloc à retrouver.
 */
export function allerAlAncre(vue: EditorView, ancre: Ancre): number | null {
  const blocs = blocsDeTexte(vue);
  const bloc = blocs[retrouver(blocs.map((candidat) => candidat.cle), ancre)];
  if (!bloc) return null;
  const avant = hautDuBloc(vue, bloc);
  if (!Number.isFinite(avant)) return null;
  const zone = ascenseur(bloc.element);
  zone.scrollTop += avant - ancre.offset;
  return hautDuBloc(vue, bloc);
}
