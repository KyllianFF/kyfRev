// Les icônes du ruban, sur la grille de 24 et au trait de 1,5 de kyfRev (RibbonIcons.cs). Celles que l'application prend à
// la police de Windows sont redessinées ici : cette police ne se distribue pas.
import { el, svg } from "./outils.js";

const TABLEAU = "M5 4h14a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2z";
const LIGNES = "M5 4h14a2 2 0 0 1 2 2v5a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2z";

const TRACES = {
  annuler: "M4 4.5V10h5.5M4.4 9.6C7.4 5.4 12.4 3.8 16 6.6c3.7 3 3.2 7.2.4 10.2L13 20.3",
  retablir: "M20 4.5V10h-5.5M19.6 9.6C16.6 5.4 11.6 3.8 8 6.6c-3.7 3-3.2 7.2-.4 10.2l3.4 3.5",
  italique: "M10.5 4.5H19M5 19.5h8.5M15.2 4.5 9 19.5",
  souligne: "M7 4v8a5 5 0 0 0 10 0V4M5.5 20h13",
  barre: "M16.8 7.2C16 5.3 14.3 4.2 12 4.2c-2.9 0-4.9 1.5-4.9 3.7 0 1.9 1.3 3 3.6 3.7M3.5 12h17M15.5 12c1.2.8 1.8 1.9 1.8 3.4 0 2.7-2.2 4.4-5.3 4.4-2.7 0-4.7-1.2-5.5-3.3",
  code: "M9 4C6.8 4 6 5 6 6.8V9.5c0 1.6-.7 2.5-2.2 2.5C5.3 12 6 12.9 6 14.5v2.7C6 19 6.8 20 9 20M15 4c2.2 0 3 1 3 2.8V9.5c0 1.6.7 2.5 2.2 2.5-1.5 0-2.2.9-2.2 2.5v2.7c0 1.8-.8 2.8-3 2.8",
  puces: "M9 6h12M9 12h12M9 18h12M4 6h.01M4 12h.01M4 18h.01",
  numeros: "M2.5 9.3 4.5 8v8M7.5 16h.01M11 6h10M11 12h10M11 18h10",
  taches: "M2.5 6 4 7.5 7 4.5M2.5 12 4 13.5 7 10.5M2.5 18 4 19.5 7 16.5M11 6h10M11 12h10M11 18h10",
  citation: "M3.2 16.2 4 13a7 7 0 1 1 3 2.7zM9 9h5M9 11.7h3M12.5 18.8a6 6 0 0 0 5.2 1l3.1.9-.8-3a6 6 0 0 0-1.5-7.4",
  gauche: "M3 6.5h18M3 12h11.5M3 17.5h15",
  centrer: "M3 6.5h18M7 12h10M5 17.5h14",
  droite: "M3 6.5h18M9.5 12H21M6 17.5h15",
  justifier: "M3 6.5h18M3 12h18M3 17.5h18",
  tableau: `${TABLEAU}M9 4v16M15 4v16M3 9.3h18M3 14.7h18`,
  ligne: "M3 9h18M3 15h18",
  "ligne-avant": "M5 11h14a2 2 0 0 1 2 2v5a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-5a2 2 0 0 1 2-2zM9 11v9M15 11v9M12 2v6M9 5h6",
  "ligne-apres": `${LIGNES}M9 4v9M15 4v9M12 16v6M9 19h6`,
  "ligne-moins": "M5 5h14a2 2 0 0 1 2 2v5a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2zM9 5v9M15 5v9M9 19h6",
  "colonne-avant": "M13 4h6a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-6a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2zM11 9.3h10M11 14.7h10M2 12h6M5 9v6",
  "colonne-apres": "M5 4h6a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2zM3 9.3h10M3 14.7h10M16 12h6M19 9v6",
  "colonne-moins": "M7 4h5a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2zM5 9.3h9M5 14.7h9M16.5 12h6",
  "tableau-moins": "M7 7l10 10M17 7 7 17",
  lire: "M12 5.3C10.8 4.4 9.6 4 8 4H4.5A1.5 1.5 0 0 0 3 5.5v13A1.5 1.5 0 0 0 4.5 20H8c1.6 0 2.8.2 4 1 1.2-.8 2.4-1 4-1h3.5a1.5 1.5 0 0 0 1.5-1.5v-13A1.5 1.5 0 0 0 19.5 4H16c-1.6 0-2.8.4-4 1.3zM12 5.3V21",
  reviser: "M12 5 1.8 10 12 15l10.2-5zM6 12.2V17c3.4 2.7 8.6 2.7 12 0v-4.8M22.2 10v5.5",
  ecrire: "M3.5 20.5 4.8 15.7 16.3 4.2a2.2 2.2 0 0 1 3.1 0l.4.4a2.2 2.2 0 0 1 0 3.1L8.3 19.2zM14.5 6l3.5 3.5",
  enregistre: "M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18zM8 12.3l2.7 2.7L16 9.5",
  modifie: "M20 11.5A8 8 0 0 0 5.6 7.2L4 9M4 4.5V9h4.5M4 12.5a8 8 0 0 0 14.4 4.3L20 15M20 19.5V15h-4.5",
  chevron: "M7 10l5 5 5-5",
  affichage: "M5.5 12h.01M12 12h.01M18.5 12h.01",
  annotation: "M4 20 9.5 5h1L16 20M6 15h8M16.5 20l3-8h.5l3 8M17.5 17.5h4.5",
};
const EPAISSES = { puces: ".01", affichage: ".01", numeros: ".01" };

export function icone(nom, taille = 20) {
  if (nom === "gras") return dessin(taille, svg("path", { d: "M7.5 5h5.3a3.4 3.4 0 0 1 0 6.9H7.5zM7.5 11.9h6.2a3.55 3.55 0 0 1 0 7.1H7.5z", "stroke-width": "2.5" }));
  if (nom === "exposant") return el("span", { class: "ed-lettre", "aria-hidden": "true" }, "x", el("sup", {}, "2"));
  if (nom === "indice") return el("span", { class: "ed-lettre", "aria-hidden": "true" }, "x", el("sub", {}, "2"));
  if (nom === "tableau-moins") return dessin(taille, svg("path", { d: TRACES.tableau, opacity: ".35" }), svg("path", { d: TRACES[nom] }));
  // Les points sont des traits sans longueur, au bout rond : ils sont plus épais que le reste.
  const points = EPAISSES[nom] ? (TRACES[nom].match(/M[\d. ]+h\.01/g) ?? []) : [];
  const traits = points.reduce((reste, point) => reste.replace(point, ""), TRACES[nom]);
  return dessin(taille, traits && svg("path", { d: traits }), points.length > 0 && svg("path", { d: points.join(""), "stroke-width": "2.6" }));
}

const dessin = (taille, ...traces) =>
  svg("svg", { viewBox: "0 0 24 24", width: taille, height: taille, fill: "none", stroke: "currentColor", "stroke-width": "1.5", "stroke-linecap": "round", "stroke-linejoin": "round", "aria-hidden": "true", focusable: "false" }, ...traces);
