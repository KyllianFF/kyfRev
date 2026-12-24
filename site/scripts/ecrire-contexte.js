// Le menu du clic droit : une carte flottante, ses actions rapides et ses outils en tête, puis la liste (Menus.xaml,
// ActionMenuPanel.cs). Il reste dans l'écran, se parcourt aux flèches, et rend la main où elle était.
import { griser } from "./ecrire-bulle.js";
import { icone } from "./ecrire-icones.js";
import { el } from "./outils.js";

const MARGE = 8;
const ATTENTE = 200;

export function creerContexte(atelier) {
  let ouverts = [];
  let auRetour = null;
  let minuterie = 0;
  let depart = 0;
  let debut = 0;

  const surEcran = () => [document.documentElement.clientWidth, innerHeight];
  function fermerApres(niveau) {
    clearTimeout(minuterie);
    for (const { boite, parent } of ouverts.splice(niveau)) {
      boite.remove();
      parent?.setAttribute("aria-expanded", "false");
    }
  }
  function fermer(rendre = true) {
    if (ouverts.length === 0) return;
    fermerApres(0);
    document.removeEventListener("pointerdown", ailleurs, true);
    removeEventListener("scroll", defile, true);
    removeEventListener("resize", surRetaille);
    removeEventListener("blur", surRetaille);
    const retour = auRetour;
    auRetour = null;
    if (rendre) retour?.();
  }
  const dedans = (element) => ouverts.some(({ boite }) => boite.contains(element));
  const ailleurs = ({ target }) => !dedans(target) && fermer(false);
  // Un défilement qui finit de s'arrêter ne ferme rien ; un vrai, si.
  const defile = ({ target }) => !dedans(target) && !(target === document && (Math.abs(scrollY - depart) < MARGE || performance.now() - debut < 500)) && fermer();
  const surRetaille = () => fermer();

  /** Construit un menu ; `rangees` garde ses boutons ligne par ligne, pour les flèches. */
  function construire(entrees, nom, niveau, faire) {
    const rangees = [];
    const enfants = [];
    const enRangee = (sorte, classe) => {
      const liste = entrees.filter((e) => e.sorte === sorte).map((e) => bouton(e, niveau, faire));
      if (liste.length === 0) return;
      rangees.push(liste);
      enfants.push(el("div", { class: classe, role: "none" }, ...liste));
    };
    enRangee("rapide", "ed-rapides");
    enRangee("outil", "ed-petits");
    for (const entree of entrees) {
      if (entree.sorte === "filet") enfants.push(el("div", { role: "separator" }));
      else if (entree.sorte === "entree") {
        const element = bouton(entree, niveau, faire);
        rangees.push([element]);
        enfants.push(element);
      }
    }
    const liste = entrees.filter((e) => e.sorte === "entree");
    const classes = ["ed-contexte", liste.some((e) => e.icone) && "avec-icone", liste.some((e) => e.geste) && "avec-geste"];
    const boite = el("div", { class: classes.filter(Boolean).join(" "), role: "menu", "aria-label": nom, tabindex: "-1" }, ...enfants);
    boite.addEventListener("keydown", (evenement) => auClavier(evenement, niveau));
    boite.addEventListener("contextmenu", (evenement) => evenement.preventDefault());
    return { boite, rangees };
  }

  function bouton(entree, niveau, faire) {
    const { sorte, nom, icone: dessin, coche, choix, geste, sous, app } = entree;
    const role = coche === undefined ? "menuitem" : choix ? "menuitemradio" : "menuitemcheckbox";
    const element = el(
      "button",
      {
        type: "button",
        role,
        tabindex: "-1",
        class: sorte === "entree" ? "ed-entree" : null,
        "aria-checked": coche === undefined ? null : String(coche),
        "aria-label": sorte === "outil" ? nom : null,
        "aria-keyshortcuts": geste ? geste.replace("Ctrl", "Control").replace("Espace", "Space") : null,
        "aria-haspopup": sous ? "menu" : null,
        "aria-expanded": sous ? "false" : null,
        title: sorte === "outil" ? nom : null,
        ...(app ? griser() : {}),
      },
      dessin ? icone(dessin, sorte === "entree" ? 18 : 20) : null,
      sorte === "outil" ? null : el("span", { class: "nom" }, nom),
      geste ? el("span", { class: "geste", "aria-hidden": "true" }, geste) : null,
      sous ? icone("chevron-droit", 14) : null,
    );
    // Le sous-menu grisé s'ouvre quand même : on voit ce que l'application propose. Ce sont ses entrées qui s'expliquent.
    if (sous) delete element.dataset.app;
    element.addEventListener("pointerenter", ({ pointerType }) => {
      if (pointerType === "touch") return;
      element.focus({ preventScroll: true });
      clearTimeout(minuterie);
      minuterie = setTimeout(() => (sous ? ouvrirSous(element, entree, niveau, faire, false) : fermerApres(niveau + 1)), ATTENTE);
    });
    element.addEventListener("click", ({ detail }) => {
      if (sous) ouvrirSous(element, entree, niveau, faire, detail === 0);
      else if (!app) {
        fermer();
        faire(entree.cle);
      }
    });
    return element;
  }

  /** Pose un menu à droite et en dessous d'un point ; faute de place, il recule, et défile s'il est trop haut. */
  function placer(boite, x, y, { gauche = null } = {}) {
    const [large, haut] = surEcran();
    boite.style.maxHeight = `${haut - 2 * MARGE}px`;
    const { offsetWidth: width, offsetHeight: height } = boite;
    const tient = x + width <= large - MARGE;
    const vers = tient ? x : gauche === null ? x - width : gauche - width;
    boite.style.left = `${Math.round(Math.max(MARGE, Math.min(vers < MARGE ? large - width - MARGE : vers, large - width - MARGE)))}px`;
    boite.style.top = `${Math.round(Math.max(MARGE, Math.min(y, haut - height - MARGE)))}px`;
  }

  function ouvrirSous(parent, { nom, sous }, niveau, faire, auClavier) {
    if (ouverts[niveau + 1]?.parent !== parent) {
      fermerApres(niveau + 1);
      const { boite, rangees } = construire(sous, nom, niveau + 1, faire);
      boite.classList.toggle("a-la-souris", !auClavier);
      ouverts.push({ boite, rangees, parent });
      atelier.append(boite);
      parent.setAttribute("aria-expanded", "true");
      const la = parent.getBoundingClientRect();
      const tientACote = la.right + boite.offsetWidth < surEcran()[0] - MARGE || la.left - boite.offsetWidth > MARGE;
      placer(boite, tientACote ? la.right - 2 : la.left + 24, tientACote ? la.top - 5 : la.bottom + 2, { gauche: la.left + 2 });
    }
    if (auClavier) ouverts[niveau + 1].rangees[0][0].focus({ preventScroll: true });
  }

  function auClavier(evenement, niveau) {
    evenement.stopPropagation();
    const { boite, rangees, parent } = ouverts[niveau];
    for (const menu of ouverts) menu.boite.classList.remove("a-la-souris");
    const ligne = rangees.findIndex((r) => r.includes(document.activeElement));
    const colonne = ligne < 0 ? 0 : rangees[ligne].indexOf(document.activeElement);
    const aller = (l, c) => {
      const element = rangees[l][Math.min(c, rangees[l].length - 1)];
      element.focus({ preventScroll: true });
      // Dans son menu seulement : la page, elle, ne bouge pas.
      const [la, cadre] = [element.getBoundingClientRect(), boite.getBoundingClientRect()];
      if (la.top < cadre.top) boite.scrollTop += la.top - cadre.top - 4;
      else if (la.bottom > cadre.bottom) boite.scrollTop += la.bottom - cadre.bottom + 4;
    };
    const { key } = evenement;
    const ici = document.activeElement;
    if (key === "ArrowDown") aller((ligne + 1) % rangees.length, colonne);
    else if (key === "ArrowUp") aller((ligne <= 0 ? rangees.length : ligne) - 1, colonne);
    else if (key === "Home") aller(0, 0);
    else if (key === "End") aller(rangees.length - 1, 0);
    else if (key === "ArrowRight" && ici.getAttribute("aria-haspopup")) ici.click();
    else if (key === "ArrowRight" && ligne >= 0) aller(ligne, (colonne + 1) % rangees[ligne].length);
    else if (key === "ArrowLeft" && rangees[ligne]?.length > 1) aller(ligne, (colonne || rangees[ligne].length) - 1);
    else if (key === "ArrowLeft" || (key === "Escape" && parent)) {
      if (parent) {
        parent.focus({ preventScroll: true });
        fermerApres(niveau);
      }
    } else if (key === "Escape" || key === "Tab") fermer();
    else if (key === "ContextMenu" || (key === "F10" && evenement.shiftKey)) boite.focus({ preventScroll: true });
    else return;
    evenement.preventDefault();
  }

  return {
    fermer,
    /** Ouvre le menu en { x, y }. `faire(cle)` reçoit l'entrée choisie ; `rendre()` remet la main où elle était, à chaque fermeture. */
    ouvrir(entrees, { x, y, nom, clavier, faire, rendre }) {
      fermer(false);
      if (entrees.length === 0) return;
      const menu = construire(entrees, nom, 0, faire);
      menu.boite.classList.toggle("a-la-souris", !clavier);
      ouverts = [{ ...menu, parent: null }];
      auRetour = rendre;
      depart = scrollY;
      debut = performance.now();
      atelier.append(menu.boite);
      placer(menu.boite, x, y);
      (clavier ? menu.rangees[0][0] : menu.boite).focus({ preventScroll: true });
      document.addEventListener("pointerdown", ailleurs, true);
      addEventListener("scroll", defile, true);
      addEventListener("resize", surRetaille);
      addEventListener("blur", surRetaille);
    },
  };
}
