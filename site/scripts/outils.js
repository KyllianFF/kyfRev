// Fabriquer un élément sans jamais passer par du HTML : ce qu'un visiteur tape reste du texte.

/** `el("p", { class: "x", onclick: f }, "texte", autreElement)`. Une valeur nulle ou fausse ne pose pas l'attribut. */
export function el(nom, attributs = {}, ...enfants) {
  return garnir(document.createElement(nom), attributs, enfants);
}

export function svg(nom, attributs = {}, ...enfants) {
  return garnir(document.createElementNS("http://www.w3.org/2000/svg", nom), attributs, enfants);
}

function garnir(element, attributs, enfants) {
  for (const [cle, valeur] of Object.entries(attributs)) {
    if (cle.startsWith("on")) element.addEventListener(cle.slice(2), valeur);
    else if (valeur !== null && valeur !== undefined && valeur !== false) element.setAttribute(cle, valeur === true ? "" : valeur);
  }
  element.append(...enfants.flat().filter((enfant) => enfant !== null && enfant !== undefined && enfant !== false));
  return element;
}

export const pluriel = (nombre, un, plusieurs = `${un}s`) => `${nombre} ${nombre > 1 ? plusieurs : un}`;
