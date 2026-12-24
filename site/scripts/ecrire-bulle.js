// La petite bulle de l'éditeur : elle dit qu'un bouton grisé marche dans l'application, et porte les messages brefs. Elle
// paraît au survol, au clavier et au toucher ; Échap, un clic ailleurs ou le défilement la ferment.
import { el } from "./outils.js";

const ATTENTE = 350;
const MARGE = 8;
export const DANS_APP = "ed-dans-app";

export function creerBulle(atelier) {
  const bulle = el("div", { class: "ed-bulle", "aria-hidden": "true", hidden: true });
  // Le lecteur d'écran, lui, l'entend avec le nom du bouton.
  const texte = el("p", { id: DANS_APP, hidden: true }, "Dans l'application, pas sur cette page");
  let minuterie = 0;
  let cible = null;

  const cacher = () => {
    clearTimeout(minuterie);
    cible = null;
    bulle.hidden = true;
  };
  function poser(message, rectangle, aCote) {
    bulle.textContent = message;
    bulle.hidden = false;
    const { width, height } = bulle.getBoundingClientRect();
    const [large, haut] = [document.documentElement.clientWidth, innerHeight];
    const droite = aCote && rectangle.right + MARGE + width < large - MARGE;
    const x = droite ? rectangle.right + MARGE : rectangle.left + rectangle.width / 2 - width / 2;
    const dessous = rectangle.bottom + MARGE;
    const y = droite ? rectangle.top + rectangle.height / 2 - height / 2 : dessous + height < haut - MARGE ? dessous : rectangle.top - MARGE - height;
    bulle.style.left = `${Math.round(Math.max(MARGE, Math.min(x, large - width - MARGE)))}px`;
    bulle.style.top = `${Math.round(Math.max(MARGE, Math.min(y, haut - height - MARGE)))}px`;
  }
  function expliquer(bouton) {
    clearTimeout(minuterie);
    cible = bouton;
    const nom = bouton.dataset.app;
    poser(nom ? `${nom}\nDans l'application` : "Dans l'application", bouton.getBoundingClientRect(), Boolean(bouton.closest("[role=menu]")));
  }
  const grise = ({ target }) => target.closest?.("[data-app]");

  atelier.addEventListener("pointerover", (evenement) => {
    const bouton = grise(evenement);
    if (bouton === cible) return;
    if (cible) cacher();
    if (!bouton || evenement.pointerType === "touch") return;
    cible = bouton;
    minuterie = setTimeout(expliquer, ATTENTE, bouton);
  });
  atelier.addEventListener("pointerleave", () => cible && cacher());
  atelier.addEventListener("focusin", (evenement) => {
    const bouton = grise(evenement);
    if (bouton?.matches(":focus-visible") && !bouton.closest(".a-la-souris")) expliquer(bouton);
    else if (cible && cible !== bouton) cacher();
  });
  atelier.addEventListener("click", (evenement) => {
    const bouton = grise(evenement);
    if (bouton) expliquer(bouton);
  });
  document.addEventListener("pointerdown", (evenement) => !bulle.hidden && !grise(evenement) && cacher(), true);
  document.addEventListener("keydown", ({ key }) => key === "Escape" && cacher(), true);
  addEventListener("scroll", () => !bulle.hidden && cacher(), { capture: true, passive: true });

  return {
    elements: [bulle, texte],
    cacher,
    /** Un message bref, près d'un point de l'écran. */
    dire(message, { x, y }) {
      cacher();
      poser(message, new DOMRect(x, y, 0, 0), false);
      minuterie = setTimeout(cacher, 6000);
    },
  };
}

/** Ce qui fait d'un bouton une fonction de l'application : grisé, atteignable, expliqué. `nom` : dit dans la bulle s'il ne se lit pas sur le bouton. */
export const griser = (nom = "") => ({ "aria-disabled": "true", "aria-describedby": DANS_APP, "data-app": nom });
