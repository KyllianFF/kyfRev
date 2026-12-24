// Les menus du ruban, et les barres qui se parcourent aux flèches avec une seule tabulation.
import { el } from "./outils.js";

/** Une barre : Tab y entre une fois, les flèches vont d'un bouton à l'autre, Début et Fin aux deux bouts. */
export function barreAuClavier(barre, { auChoix } = {}) {
  const boutons = () => [...barre.querySelectorAll("button:not([role^=menuitem])")].filter((b) => b.offsetParent !== null);
  const garder = (bouton) => {
    for (const b of barre.querySelectorAll("button:not([role^=menuitem])")) b.tabIndex = b === bouton ? 0 : -1;
  };
  barre.addEventListener("focusin", ({ target }) => {
    if (boutons().includes(target)) garder(target);
  });
  barre.addEventListener("keydown", (evenement) => {
    const liste = boutons();
    const ici = liste.indexOf(evenement.target);
    if (ici < 0 || evenement.ctrlKey || evenement.altKey || evenement.metaKey) return;
    const vers = { ArrowRight: ici + 1, ArrowLeft: ici - 1, Home: 0, End: liste.length - 1 }[evenement.key];
    if (vers === undefined) return;
    evenement.preventDefault();
    const bouton = liste.at(vers % liste.length);
    bouton.focus();
    auChoix?.(bouton);
  });
  /** Toujours un bouton où entrer, même quand celui qui l'était a disparu. */
  return () => {
    const liste = boutons();
    if (!liste.some((b) => b.tabIndex === 0)) garder(liste[0]);
  };
}

/**
 * Un menu sous son bouton. `choix()` donne les entrées à l'ouverture : { nom, valeur, coche?, contenu?, classe?, sorte? }.
 * `colonnes` les range en grille, que les flèches parcourent dans les deux sens. Échap, Tab ou un clic ailleurs ferment.
 */
export function menu(bouton, { nom, choix, colonnes = () => 1, classe = "", depart = null, survol = null, auChoix }) {
  const boite = el("div", { class: "ed-menu-place" }, bouton);
  bouton.setAttribute("aria-haspopup", "menu");
  bouton.setAttribute("aria-expanded", "false");
  let ouvert = null;

  const fermer = (rendre) => {
    if (!ouvert) return;
    ouvert.remove();
    ouvert = null;
    bouton.setAttribute("aria-expanded", "false");
    document.removeEventListener("pointerdown", ailleurs, true);
    if (rendre) bouton.focus({ preventScroll: true });
  };
  const ailleurs = ({ target }) => {
    if (!boite.contains(target)) fermer(false);
  };
  const entrees = () => [...ouvert.querySelectorAll("[role^=menuitem]")];
  const aller = (rang) => {
    const liste = entrees();
    liste.forEach((e, i) => (e.tabIndex = i === rang ? 0 : -1));
    liste[rang]?.focus({ preventScroll: true });
    // Dans son menu seulement : la page, elle, ne bouge pas.
    const { offsetTop: haut, offsetHeight: hauteur } = liste[rang];
    if (haut < ouvert.scrollTop) ouvert.scrollTop = haut;
    else if (haut + hauteur > ouvert.scrollTop + ouvert.clientHeight) ouvert.scrollTop = haut + hauteur - ouvert.clientHeight;
    survol?.(ouvert, liste, rang);
  };

  function ouvrir(auClavier) {
    const liste = choix();
    const n = colonnes();
    ouvert = el(
      "div",
      { class: `ed-menu ${classe}`, role: "menu", "aria-label": nom },
      ...liste.map((entree, rang) =>
        el(
          "button",
          {
            type: "button",
            class: entree.classe,
            role: entree.sorte ?? (entree.coche === undefined ? "menuitem" : "menuitemradio"),
            "aria-checked": entree.coche === undefined ? null : String(entree.coche),
            "aria-label": entree.contenu === undefined ? null : entree.nom,
            title: entree.contenu === undefined ? null : entree.nom,
            tabindex: "-1",
            onpointerenter: () => survol?.(ouvert, entrees(), rang),
            onclick: ({ detail }) => {
              fermer(detail === 0);
              auChoix(entree.valeur, detail === 0);
            },
          },
          entree.contenu ?? entree.nom,
        ),
      ),
    );
    ouvert.style.setProperty("--colonnes", n);
    boite.append(ouvert);
    // Il s'ouvre vers la droite ; près du bord, il recule juste assez pour rester dans l'éditeur.
    const bord = boite.closest("[data-ecrire]").getBoundingClientRect().right - 8;
    ouvert.style.insetInlineStart = `${Math.min(0, Math.round(bord - ouvert.getBoundingClientRect().right))}px`;
    bouton.setAttribute("aria-expanded", "true");
    document.addEventListener("pointerdown", ailleurs, true);
    const coche = liste.findIndex((e) => e.coche && e.sorte !== "menuitemcheckbox");
    aller(depart?.() ?? Math.max(0, coche));
    if (!auClavier && depart === null) ouvert.classList.add("a-la-souris");
  }

  bouton.addEventListener("click", ({ detail }) => (ouvert ? fermer(true) : bouton.getAttribute("aria-disabled") !== "true" && ouvrir(detail === 0)));
  bouton.addEventListener("keydown", (evenement) => {
    if (evenement.key !== "ArrowDown" || ouvert || bouton.getAttribute("aria-disabled") === "true") return;
    evenement.preventDefault();
    ouvrir(true);
  });
  boite.addEventListener("keydown", (evenement) => {
    if (!ouvert || !ouvert.contains(evenement.target)) return;
    evenement.stopPropagation();
    const liste = entrees();
    const ici = liste.indexOf(evenement.target);
    const n = colonnes();
    const pas = { ArrowDown: n, ArrowUp: -n, ArrowRight: 1, ArrowLeft: -1 }[evenement.key];
    if (evenement.key === "Escape") {
      evenement.preventDefault();
      fermer(true);
    } else if (evenement.key === "Tab") fermer(true);
    else if (pas !== undefined) {
      evenement.preventDefault();
      const vers = ici + pas;
      if (n === 1) aller((vers + liste.length) % liste.length);
      else if (vers >= 0 && vers < liste.length) aller(vers);
    } else if (evenement.key === "Home" || evenement.key === "End") {
      evenement.preventDefault();
      aller(evenement.key === "Home" ? 0 : liste.length - 1);
    }
  });
  return boite;
}
