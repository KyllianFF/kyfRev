// Une liste numérotée à réviser élément par élément, dans l'ordre (rangée 33C) : une seule ligne juste au-dessus d'elle,
// « <!-- kyfrev liste ordre --> ». GitHub, Obsidian ou VS Code n'affichent pas ce commentaire ; une liste sans cette
// ligne reste ce qu'elle a toujours été. La lecture native (KyfRev.Rendering, ReviewMarks) lit la même ligne, avec la
// même tolérance, et rien d'autre dans son paragraphe.

import type { MarkdownIt, StateCore, Token } from "markdown-it";
import type { Node } from "prosemirror-model";
import type { EditorState } from "prosemirror-state";

/** La ligne telle qu'elle s'écrit. */
export const LIGNE_ORDRE = "<!-- kyfrev liste ordre -->";

const LIGNE = /^\s{0,3}<!--\s*kyfrev liste ordre\s*-->\s*$/;

/** La ligne est celle d'une liste à réviser dans l'ordre. */
export function estLigneOrdre(ligne: string): boolean {
  return LIGNE.test(ligne);
}

/**
 * La ligne posée au-dessus d'une liste. Collée à elle, elle n'en est séparée que si la liste ne peut pas interrompre un
 * paragraphe : une liste qui ne commence pas à 1, ou dont le premier élément est vide, serait lue comme la suite de la
 * ligne. Une ligne vide entre les deux se lit de la même façon, ici comme dans la lecture.
 */
export function avecLigneOrdre(liste: string, debut: number): string {
  const vide = /^\d{1,9}[.)][ \t]*(?:\n|$)/.test(liste);
  return `${LIGNE_ORDRE}${debut === 1 && !vide ? "\n" : "\n\n"}${liste}`;
}

/** Le texte d'une liste sans la ligne qui la précédait (et les lignes vides qui l'en séparaient). */
export function sansLigneOrdre(source: string): string {
  const fin = source.indexOf("\n");
  if (fin < 0 || !estLigneOrdre(source.slice(0, fin))) return source;
  return source.slice(fin + 1).replace(/^(?:[ \t]*\n)+/, "");
}

/**
 * La ligne juste au-dessus d'une liste numérotée quitte le texte et va à la liste : son bloc commence à cette ligne,
 * pour qu'une liste qu'on ne touche pas se réécrive à l'identique. Ailleurs, la même ligne reste un paragraphe.
 */
export function ordreDesListes(md: MarkdownIt): void {
  md.core.ruler.after("block", "ordre_des_listes", (etat: StateCore) => {
    const jetons = etat.tokens;
    for (let i = jetons.length - 4; i >= 0; i--) {
      const [ouvre, ligne, ferme, liste] = jetons.slice(i, i + 4) as [Token, Token, Token, Token];
      if (
        ouvre.type !== "paragraph_open" ||
        ligne.type !== "inline" ||
        ferme.type !== "paragraph_close" ||
        liste.type !== "ordered_list_open" ||
        liste.level !== ouvre.level ||
        !estLigneOrdre(ligne.content)
      )
        continue;
      liste.meta = { ...(liste.meta ?? {}), ordre: true };
      if (ouvre.map && liste.map) liste.map = [ouvre.map[0], liste.map[1]];
      jetons.splice(i, 3);
    }
    return true;
  });
}

/**
 * La liste numérotée que « À réviser dans l'ordre » change : la première qu'on rencontre en descendant de la fiche vers
 * le curseur, avant toute liste à puces. Une liste numérotée rangée dans un point d'une autre liste n'est pas proposée :
 * le bouton change alors celle du dehors ; sous une liste à puces, rien.
 */
export function listeDansLOrdre(etat: EditorState): { pos: number; noeud: Node } | null {
  const { $from } = etat.selection;
  for (let profondeur = 1; profondeur <= $from.depth; profondeur++) {
    const noeud = $from.node(profondeur);
    if (noeud.type.name === "ordered_list") return { pos: $from.before(profondeur), noeud };
    if (noeud.type.name === "bullet_list") return null;
  }
  return null;
}
