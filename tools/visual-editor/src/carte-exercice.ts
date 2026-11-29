// La carte d'un exercice dans l'éditeur visuel (rangée 38A) : elle paraît comme en lecture (son type, ses réglages en
// clair, un exemple d'énoncé, les champs grisés), ne se tape pas, et se choisit d'un clic. Choisie, l'onglet Exercice la
// règle ; Entrée l'y envoie, Échap rend le texte, Suppr la retire. Le bloc du fichier, lui, ne change pas de forme.

import { closeHistory } from "prosemirror-history";
import type { Node } from "prosemirror-model";
import { type Command, type EditorState, NodeSelection, Plugin, Selection, type Transaction } from "prosemirror-state";
import type { EditorView, NodeView } from "prosemirror-view";
import { aDire, blocNeuf, enClair, exemple, graineDe, inconnu, lire, nomDuType, regler, TYPES, type TypeExercice } from "./exercice";
import { schema } from "./schema";

const n = schema.nodes;

/** Ce que l'onglet Exercice affiche de l'exercice choisi. */
export type EtatExercice = {
  position: number;
  /** Son type (un des `TYPES`), vide s'il n'est pas connu. */
  kind: string;
  maskLow: number;
  maskHigh: number;
  network: number;
  needs: number;
  everywhere: boolean;
  bits: number;
  digits: number;
  questions: number;
  /** Ses réglages en clair : « masques /24 à /30 · adresses privées ». */
  summary: string;
};

/** L'exercice choisi : sa place et son nœud ; rien si la sélection n'en est pas un. */
export function exerciceChoisi(etat: EditorState): { position: number; noeud: Node } | null {
  const { selection } = etat;
  return selection instanceof NodeSelection && selection.node.type === n.exercice ? { position: selection.from, noeud: selection.node } : null;
}

/** L'état de l'onglet Exercice ; rien si aucun exercice n'est choisi. */
export function etatExercice(etat: EditorState): EtatExercice | null {
  const choisi = exerciceChoisi(etat);
  if (!choisi) return null;
  const lecture = lire(choisi.noeud.attrs.info as string, choisi.noeud.attrs.code as string);
  return {
    position: choisi.position,
    kind: lecture.type ?? "",
    maskLow: lecture.masques[0],
    maskHigh: lecture.masques[1],
    network: lecture.reseau[0],
    needs: lecture.besoins,
    everywhere: lecture.toutes,
    bits: lecture.bits,
    digits: lecture.chiffres,
    questions: lecture.questions,
    summary: enClair(lecture).join(" · "),
  };
}

/** Échap : le curseur revient au texte, juste après l'exercice choisi. */
export const sortirDeLExercice: Command = (etat, dispatch) => {
  const choisi = exerciceChoisi(etat);
  if (!choisi) return false;
  dispatch?.(etat.tr.setSelection(Selection.near(etat.doc.resolve(choisi.position + choisi.noeud.nodeSize), 1)).scrollIntoView());
  return true;
};

/** Entrée sur l'exercice choisi : ses réglages s'ouvrent. */
export const ouvrirLesReglages =
  (ouvrir: () => void): Command =>
  (etat) => {
    if (!exerciceChoisi(etat)) return false;
    ouvrir();
    return true;
  };

/**
 * Un réglage de l'onglet Exercice (voir `regler`) sur l'exercice choisi : un pas d'historique à lui seul, que Ctrl+Z
 * défait ; l'exercice reste choisi. Rien si rien ne change.
 */
export function reglage(etat: EditorState, changement: string, valeur: string | null): Transaction | null {
  const choisi = exerciceChoisi(etat);
  if (!choisi) return null;
  const info = choisi.noeud.attrs.info as string;
  const code = choisi.noeud.attrs.code as string;
  const apres = regler({ info, code }, changement, valeur);
  if (!apres || (apres.info === info && apres.code === code)) return null;
  const tr = etat.tr;
  if (apres.info !== info) tr.setNodeAttribute(choisi.position, "info", apres.info);
  if (apres.code !== code) tr.setNodeAttribute(choisi.position, "code", apres.code);
  return closeHistory(tr);
}

/**
 * Un exercice neuf, sans réglage écrit : à la place du paragraphe vide du curseur, ou après le bloc où il est. Il est
 * choisi : l'onglet Exercice s'ouvre sur lui. Un paragraphe le suit toujours en fin de fiche.
 */
export function insertionExercice(etat: EditorState, type: string): Transaction | null {
  const nom = TYPES.find((connu) => connu === type);
  if (!nom) return null;
  const carte = n.exercice.create(blocNeuf(nom as TypeExercice));
  const { $from } = etat.selection;
  const remplaceLeVide = $from.parent.isTextblock && $from.parent.content.size === 0 && $from.depth > 0 && $from.node(-1).canReplaceWith($from.index(-1), $from.indexAfter(-1), n.exercice);
  const position = remplaceLeVide ? $from.before() : $from.depth > 0 ? $from.after(1) : etat.selection.to;
  const tr = remplaceLeVide ? etat.tr.replaceWith(position, $from.after(), carte) : etat.tr.insert(position, carte);
  if (position + carte.nodeSize === tr.doc.content.size) tr.insert(position + carte.nodeSize, n.paragraph.create());
  return tr.setSelection(NodeSelection.create(tr.doc, position)).scrollIntoView();
}

/** Les cartes affichées, par leur élément : « Un autre exemple » redessine celle qui est choisie. */
const cartes = new WeakMap<Element, VueExercice>();

/** L'exercice sous la souris, pour le clic droit : sa place. */
export function exerciceSous(vue: EditorView, cible: EventTarget | null): number | null {
  const carte = cible instanceof Element ? cible.closest(".exercice") : null;
  if (!carte || !vue.dom.contains(carte)) return null;
  let position: number | null = null;
  vue.state.doc.descendants((noeud, ici) => {
    if (position !== null) return false;
    if (noeud.type === n.exercice && vue.nodeDOM(ici) === carte) position = ici;
    return !noeud.isLeaf;
  });
  return position;
}

/** « Un autre exemple » : la carte choisie tire un autre énoncé. Rien ne s'écrit. */
export function autreExemple(vue: EditorView): boolean {
  const choisi = exerciceChoisi(vue.state);
  const carte = choisi ? vue.nodeDOM(choisi.position) : null;
  const dessin = carte instanceof Element ? cartes.get(carte) : undefined;
  dessin?.tirerDeNouveau();
  return dessin !== undefined;
}

const ICONE =
  '<svg viewBox="0 0 24 24" width="14" height="14" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M9 4h6v3H9zM7 5.5H5v15h14v-15h-2M8.5 11h7M8.5 14.5h7M8.5 18h4"/></svg>';

/** L'élément d'un morceau de la carte. */
function element(balise: string, classe: string, texte?: string): HTMLElement {
  const nouveau = document.createElement(balise);
  nouveau.className = classe;
  if (texte !== undefined) nouveau.textContent = texte;
  return nouveau;
}

/** La carte d'un exercice : rien ne s'y tape, tout s'y lit. */
export class VueExercice implements NodeView {
  dom: HTMLElement;
  private graine: number;

  constructor(private noeud: Node) {
    this.dom = element("div", "exercice");
    this.dom.contentEditable = "false";
    this.dom.setAttribute("role", "group");
    this.graine = graineDe(`${noeud.attrs.info as string}\n${noeud.attrs.code as string}`);
    cartes.set(this.dom, this);
    this.dessiner();
  }

  /** Un autre énoncé, aux mêmes réglages. */
  tirerDeNouveau(): void {
    this.graine = (this.graine + 0x9e3779b9) >>> 0;
    this.dessiner();
  }

  private dessiner(): void {
    const lecture = lire(this.noeud.attrs.info as string, this.noeud.attrs.code as string);
    this.dom.setAttribute("aria-label", aDire(lecture));
    this.dom.classList.toggle("exercice-inconnu", !lecture.type);
    const pastille = element("span", "exercice-pastille", "Exercice");
    const tete = element("div", "exercice-tete");
    const icone = element("span", "exercice-icone");
    icone.innerHTML = ICONE;
    tete.append(icone, element("span", "exercice-titre", lecture.type ? `Exercice · ${nomDuType(lecture.type)}` : "Exercice"));
    const morceaux: HTMLElement[] = [pastille, tete];
    const exemplaire = exemple(lecture, this.graine);
    if (!lecture.type || !exemplaire) {
      morceaux.push(element("p", "exercice-enonce", inconnu(lecture.typeEcrit)));
    } else {
      tete.append(element("span", "exercice-reglages", enClair(lecture).join(" · ")));
      const enonce = element("p", "exercice-enonce");
      for (const morceau of exemplaire.enonce) enonce.append(morceau.valeur ? element("b", "exercice-valeur", morceau.texte) : document.createTextNode(morceau.texte));
      const champs = element("div", "exercice-champs");
      for (const champ of exemplaire.champs) {
        const case_ = element("div", "exercice-champ");
        case_.append(element("span", "exercice-libelle", champ), element("span", "exercice-case"));
        champs.append(case_);
      }
      morceaux.push(enonce, champs, element("p", "exercice-note", "En révision : un autre énoncé chaque jour, corrigé pas à pas."));
    }
    for (const morceau of morceaux) morceau.setAttribute("aria-hidden", "true");
    this.dom.replaceChildren(...morceaux);
  }

  update(noeud: Node): boolean {
    if (noeud.type !== this.noeud.type) return false;
    const change = noeud.attrs.info !== this.noeud.attrs.info || noeud.attrs.code !== this.noeud.attrs.code;
    this.noeud = noeud;
    if (change) this.dessiner();
    return true;
  }

  selectNode(): void {
    this.dom.classList.add("choisie");
  }

  deselectNode(): void {
    this.dom.classList.remove("choisie");
  }

  /** La carte se redessine seule : ce n'est pas une frappe. */
  ignoreMutation(): boolean {
    return true;
  }
}

/** Ce que dit le lecteur d'écran quand un exercice est choisi : la carte n'a pas le focus, le texte l'a. */
export function annonceDesExercices(): Plugin {
  return new Plugin({
    view(vue) {
      const annonce = element("div", "exercice-annonce");
      annonce.setAttribute("aria-live", "polite");
      vue.dom.parentElement?.append(annonce);
      let dernier: Node | null = null;
      return {
        update(vueAJour) {
          const choisi = exerciceChoisi(vueAJour.state);
          if (choisi?.noeud === dernier) return;
          dernier = choisi?.noeud ?? null;
          annonce.textContent = choisi ? aDire(lire(choisi.noeud.attrs.info as string, choisi.noeud.attrs.code as string)) : "";
        },
        destroy() {
          annonce.remove();
        },
      };
    },
  });
}
