// La fiche à l'écran, et la sélection du navigateur traduite en positions dans la fiche. Tout se fait élément par élément :
// rien de ce qui est tapé ou collé n'est lu comme du HTML.
import { grouper, memeListe, rangs, texteDe } from "./logique/markdown.js";
import { el } from "./outils.js";

const BALISES = [["indice", "sub"], ["exposant", "sup"], ["barre", "s"], ["souligne", "u"], ["italique", "em"], ["gras", "strong"]];

/** Un texte et ses marques, en éléments ; les plus intérieures d'abord. */
export function enElement(morceau) {
  let dedans = morceau.code ? el("code", {}, morceau.texte) : morceau.texte;
  for (const [cle, balise] of BALISES) if (morceau[cle]) dedans = el(balise, {}, dedans);
  if (morceau.taille) {
    dedans = el("span", {}, dedans);
    dedans.style.fontSize = morceau.taille;
  }
  if (morceau.couleur) {
    dedans = el("span", { class: "ed-couleur" }, dedans);
    dedans.style.setProperty("--couleur", morceau.couleur);
  }
  return morceau.lien ? el("span", { class: "ed-lien", title: morceau.lien }, dedans) : dedans;
}

const adresse = ({ u, l, k }) => (l === undefined ? `${u}` : `${u}.${l}.${k}`);

/** Un endroit où l'on écrit. Vide, ou fini par un saut de ligne, il lui faut un « br » pour garder sa hauteur. */
function place(balise, endroit, morceaux, { ecriture, interieur }, attributs = {}) {
  const elements = interieur?.(endroit, morceaux) ?? morceaux.map(enElement);
  const texte = texteDe(morceaux);
  return el(balise, { ...attributs, "data-e": adresse(endroit) }, ...elements, ecriture && (texte === "" || texte.endsWith("\n")) ? el("br") : null);
}

/** La fiche en éléments. `interieur(endroit, morceaux)` peut dessiner le texte autrement (les trous, les passages). */
export function dessiner(unites, options = {}) {
  const numeros = rangs(unites);
  const rang = new Map(unites.map((unite, u) => [unite, u]));

  const enBloc = (unite) => {
    const u = rang.get(unite);
    if (unite.genre === "titre") return place(`h${Math.min(6, unite.niveau + 2)}`, { u }, unite.morceaux, options, { class: `ed-t${unite.niveau}` });
    if (unite.genre === "ligne") return el("hr", { contenteditable: options.ecriture ? "false" : null });
    if (unite.genre === "brut") return place("div", { u }, unite.texte ? [{ texte: unite.texte }] : [], { ecriture: options.ecriture }, { class: "ed-brut" });
    if (unite.genre === "tableau") {
      const rangee = (ligne, l) =>
        el("tr", {}, ...ligne.map((c, k) => place(l === 0 ? "th" : "td", { u, l, k }, c, options, { scope: l === 0 ? "col" : null, class: unite.colonnes[k] ? `ed-${unite.colonnes[k]}` : null })));
      const [tete, ...corps] = unite.lignes.map(rangee);
      return el("div", { class: "ed-tableau" }, el("table", {}, el("thead", {}, tete), el("tbody", {}, ...corps)));
    }
    return place("p", { u }, unite.morceaux, options);
  };
  const enPoint = (unite) => {
    const u = rang.get(unite);
    const texte = place("div", { u }, unite.morceaux, options);
    if (unite.faite === undefined) return el("li", {}, texte);
    const attributs = { type: "button", role: "checkbox", class: "ed-case", contenteditable: "false", "aria-checked": String(unite.faite), "aria-label": "Fait", disabled: !options.ecriture, "data-case": u };
    return el("li", { class: "ed-tache" }, el("button", attributs), texte);
  };
  const enSuite = (suite) => {
    const elements = [];
    let liste = null;
    suite.forEach((unite, i) => {
      if (unite.genre !== "puce" && unite.genre !== "numero") {
        liste = null;
        elements.push(enBloc(unite));
        return;
      }
      if (!liste || !memeListe(suite[i - 1], unite)) {
        const numero = numeros[rang.get(unite)];
        liste = unite.genre === "puce" ? el("ul") : el("ol", { start: numero > 1 ? numero : null });
        elements.push(liste);
      }
      liste.append(enPoint(unite));
    });
    return elements;
  };
  return grouper(unites, (u) => u.align).flatMap(({ valeur, unites: alignees }) => {
    const elements = grouper(alignees, (u) => Boolean(u.cite)).flatMap(({ valeur: cite, unites: suite }) => (cite ? [el("blockquote", {}, ...enSuite(suite))] : enSuite(suite)));
    return valeur ? [el("div", { class: `ed-${valeur}` }, ...elements)] : elements;
  });
}

/** Amène un élément à ressembler au nouveau sans remplacer ce qui n'a pas changé : le curseur et la saisie en cours tiennent. */
export function fondre(ancien, nouveaux) {
  const voulus = [...nouveaux];
  voulus.forEach((voulu, i) => {
    const place = ancien.childNodes[i];
    if (!place) ancien.append(voulu);
    else if (place.nodeName !== voulu.nodeName) place.replaceWith(voulu);
    else if (place.nodeType === Node.TEXT_NODE) {
      if (place.data !== voulu.data) place.data = voulu.data;
    } else {
      for (const { name } of [...place.attributes]) if (name !== "style" && !voulu.hasAttribute(name)) place.removeAttribute(name);
      for (const { name, value } of voulu.attributes) if (name !== "style" && place.getAttribute(name) !== value) place.setAttribute(name, value);
      if (place.style.cssText !== voulu.style.cssText) place.style.cssText = voulu.style.cssText;
      fondre(place, voulu.childNodes);
    }
  });
  while (ancien.childNodes.length > voulus.length) ancien.lastChild.remove();
}

const enEndroit = (element) => {
  const [u, l, k] = element.dataset.e.split(".").map(Number);
  return l === undefined ? { u } : { u, l, k };
};

export const elementDe = (feuille, endroit) => feuille.querySelector(`[data-e="${adresse(endroit)}"]`);

function positionDe(feuille, noeud, decalage, fin) {
  const element = noeud.nodeType === Node.TEXT_NODE ? noeud.parentElement : noeud;
  const place = element.closest("[data-e]");
  const plage = document.createRange();
  if (place && feuille.contains(place)) {
    plage.setStart(place, 0);
    plage.setEnd(noeud, decalage);
    return { ...enEndroit(place), o: plage.toString().length };
  }
  // Entre deux blocs : le début du suivant, ou la fin du précédent pour la fin d'une sélection.
  const places = [...feuille.querySelectorAll("[data-e]")];
  plage.setStart(noeud, decalage);
  const suivante = places.findIndex((p) => plage.comparePoint(p, 0) >= 0);
  const avant = suivante < 0 ? places.at(-1) : places[Math.max(0, suivante - 1)];
  if (suivante < 0 || (fin && suivante > 0)) return { ...enEndroit(avant), o: avant.textContent.length };
  return { ...enEndroit(places[suivante]), o: 0 };
}

/** La sélection du navigateur dans la fiche ; rien si elle est ailleurs. */
export function lireSelection(feuille) {
  const selection = document.getSelection();
  if (!selection?.rangeCount) return null;
  const plage = selection.getRangeAt(0);
  if (!feuille.contains(plage.startContainer) || !feuille.contains(plage.endContainer)) return null;
  const de = positionDe(feuille, plage.startContainer, plage.startOffset, false);
  return { de, a: plage.collapsed ? de : positionDe(feuille, plage.endContainer, plage.endOffset, true) };
}

function pointDe(feuille, position) {
  const place = elementDe(feuille, position);
  let reste = position.o;
  let dernier = null;
  const textes = document.createTreeWalker(place, NodeFilter.SHOW_TEXT);
  while (textes.nextNode()) {
    dernier = textes.currentNode;
    if (reste <= dernier.length) return [dernier, reste];
    reste -= dernier.length;
  }
  return dernier ? [dernier, dernier.length] : [place, 0];
}

export function poserSelection(feuille, { de, a }) {
  document.getSelection().setBaseAndExtent(...pointDe(feuille, de), ...pointDe(feuille, a));
}

/** Le rectangle d'une position, pour l'amener à l'écran. */
export function rectangleDe(feuille, position) {
  const plage = document.createRange();
  plage.setStart(...pointDe(feuille, position));
  const [rectangle] = plage.getClientRects();
  return rectangle ?? elementDe(feuille, position).getBoundingClientRect();
}
