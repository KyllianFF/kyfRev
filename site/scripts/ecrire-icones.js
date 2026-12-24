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
  lire: "M12 5.3C10.8 4.4 9.6 4 8 4H4.5A1.5 1.5 0 0 0 3 5.5v13A1.5 1.5 0 0 0 4.5 20H8c1.6 0 2.8.2 4 1 1.2-.8 2.4-1 4-1h3.5a1.5 1.5 0 0 0 1.5-1.5v-13A1.5 1.5 0 0 0 19.5 4H16c-1.6 0-2.8.4-4 1.3zM12 5.3V21",
  reviser: "M12 5 1.8 10 12 15l10.2-5zM6 12.2V17c3.4 2.7 8.6 2.7 12 0v-4.8M22.2 10v5.5",
  ecrire: "M3.5 20.5 4.8 15.7 16.3 4.2a2.2 2.2 0 0 1 3.1 0l.4.4a2.2 2.2 0 0 1 0 3.1L8.3 19.2zM14.5 6l3.5 3.5",
  enregistre: "M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18zM8 12.3l2.7 2.7L16 9.5",
  modifie: "M20 11.5A8 8 0 0 0 5.6 7.2L4 9M4 4.5V9h4.5M4 12.5a8 8 0 0 0 14.4 4.3L20 15M20 19.5V15h-4.5",
  chevron: "M7 10l5 5 5-5",
  affichage: "M5.5 12h.01M12 12h.01M18.5 12h.01",
  "chevron-droit": "M9.5 7l5 5-5 5",
  couper: "M7 3l8.2 12.6M17 3 8.8 15.6M7 15a3 3 0 1 0 0 6 3 3 0 0 0 0-6zM17 15a3 3 0 1 0 0 6 3 3 0 0 0 0-6z",
  copier: "M10.5 3H18a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2h-7.500a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2zM8.5 7H6a2 2 0 0 0-2 2v10a2 2 0 0 0 2 2h7a2 2 0 0 0 2-2v-3",
  coller: "M9 3h5a1 1 0 0 1 1 1v1.500a1 1 0 0 1-1 1H9a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1zM8 4.500H4.500V21H11M15 4.500h3.500V8M11 9.500h8.500V21H11z",
  assistant: "M9 17.500h6M9.8 21h4.400M9 17.500c0-2.4-3.5-3.9-3.5-8a6.5 6.5 0 0 1 13 0c0 4.1-3.5 5.6-3.5 8",
  surligner: "M4 21h7M8.5 17.5 6 15 15.5 4.500a2 2 0 0 1 2.9 0l1.1 1.100a2 2 0 0 1 0 2.900L9.5 18.500zM13.5 7l3.8 3.8",
  commentaire: "M4 5h16v11.500h-8.500L7 20.500v-4H4zM8 9h8M8 12.500h5",
  dictionnaire: "M6.5 3H19v18H6.500A2.5 2.5 0 0 1 4 18.500v-13A2.5 2.5 0 0 1 6.5 3zM4 18.500A2.5 2.5 0 0 1 6.5 16H19M9 7h6M9 10.500h4",
  afficher: "M2.5 12.500C4.5 8 8 5.8 12 5.800s7.5 2.2 9.5 6.700M12 9.500a4 4 0 1 0 0 8 4 4 0 0 0 0-8z",
  lien: "M10 8H7.500a4 4 0 0 0 0 8H10M14 8h2.500a4 4 0 0 1 0 8H14M8.5 12h7",
  images: "M5 5h14a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2zM3 16l5-5 4 4 3-3 6 6",
  schema: "M9 3.500h6v5H9zM3 15.500h6v5H3zM15 15.500h6v5h-6zM12 8.500V12M6 15.500V12h12v3.5",
  graphique: "M4 3.500V20h16.500M8.5 16.500V12M13 16.500V7M17.5 16.500V10",
  reseau: "M12 3.500a2.5 2.5 0 1 0 0 5 2.5 2.5 0 0 0 0-5zM5.5 15.500a2.5 2.5 0 1 0 0 5 2.5 2.5 0 0 0 0-5zM18.5 15.500a2.5 2.5 0 1 0 0 5 2.5 2.5 0 0 0 0-5zM10.8 8.2 6.8 15.800M13.2 8.200l4 7.600M8 18h8",
  diagramme: "M3 4h7v5H3zM14 9.500l4 3.5-4 3.5-4-3.500zM14 19h7M6.5 9v4H10M18 13h3v6",
  formule: "M17.5 7V4.500h-12L12 12l-6.5 7.500h12V17",
  annotation: "M4 20 9.5 5h1L16 20M6 15h8M16.5 20l3-8h.5l3 8M17.5 17.5h4.5",
};
/** Le contour d'un rectangle arrondi, écrit comme une forme. */
const boite = (x, y, l, h, r = 0) =>
  r ? `M${x + r} ${y}h${l - 2 * r}a${r} ${r} 0 0 1 ${r} ${r}v${h - 2 * r}a${r} ${r} 0 0 1-${r} ${r}h${2 * r - l}a${r} ${r} 0 0 1-${r}-${r}v${2 * r - h}a${r} ${r} 0 0 1 ${r}-${r}z` : `M${x} ${y}h${l}v${h}h${-l}z`;
const point = (x, y, r = 0.9) => `M${x - r} ${y}a${r} ${r} 0 1 0 ${2 * r} 0a${r} ${r} 0 1 0 ${-2 * r} 0z`;
const CADRE = boite(3, 4, 18, 16, 2);
const GRILLE = "M9 4v16M15 4v16M3 9.3h18M3 14.7h18";
const FEUILLE = boite(4, 3, 16, 18, 1.5);

/** Les icônes à plusieurs encres : les traits, l'aplat plein, l'aplat léger et les traits estompés. */
const COMPOSEES = {
  "tete-ligne": { traits: TABLEAU + GRILLE, plein: boite(3, 4, 18, 5.3) },
  "tete-colonne": { traits: TABLEAU + GRILLE, plein: boite(3, 4, 6, 16) },
  "tete-fin": { traits: TABLEAU + GRILLE, plein: boite(3, 14.7, 18, 5.3) },
  "bandes-aucune": { traits: TABLEAU + GRILLE },
  "bandes-lignes": { traits: TABLEAU + GRILLE, leger: boite(3, 9.3, 18, 5.4) },
  "bandes-colonnes": { traits: TABLEAU + GRILLE, leger: boite(9, 4, 6, 16) },
  "traits-tous": { traits: TABLEAU + GRILLE },
  "traits-horizontaux": { traits: "M3 4h18M3 9.3h18M3 14.7h18M3 20h18", estompe: "M3 4v16M9 4v16M15 4v16M21 4v16" },
  "traits-verticaux": { traits: "M3 4v16M9 4v16M15 4v16M21 4v16", estompe: "M3 4h18M3 9.3h18M3 14.7h18M3 20h18" },
  "traits-contour": { traits: CADRE, estompe: GRILLE },
  "traits-tete": { traits: "M3 9.3h18M3 9.9h18", estompe: "M3 4h18v16H3zM9 4v16M15 4v16M3 14.7h18" },
  "traits-aucun": { estompe: `M3 4h18v16H3z${GRILLE}` },
  "colonne-cachee": { traits: `${CADRE}M9 4v16M15 4v16M5 21 19 3`, leger: boite(9, 4, 6, 16) },
  trier: { traits: "M5 10 7.5 4l2.5 6M5.8 8h3.4M5 14h5l-5 6h5M17 4v16M14 17l3 3 3-3" },
  "tableau-moins": { traits: "M7 7l10 10M17 7 7 17", estompe: TABLEAU + GRILLE },
  "largeur-page": { traits: `${boite(2, 8, 20, 10, 2)}M9 8v10M15 8v10M2 2.5v3M22 2.5v3M2 4h20` },
  "largeur-ajustee": { traits: `${boite(6, 7, 12, 10, 2)}M10 7v10M14 7v10M1.5 12h3M19.5 12h3M3 10.5 4.5 12 3 13.5M21 10.5 19.5 12 21 13.5` },
  "sans-fin": { traits: "M6 2h12v20M6 2v20M6 22l2-1.5 2 1.5 2-1.5 2 1.5 2-1.5 2 1.5" },
  a4: { traits: `${boite(5, 2, 14, 20, 1.5)}M9 15l1.5-5 1.5 5M9.5 13.5h2M14.5 10v5M14.5 10l-2 3.5h3` },
  a5: { traits: `${boite(6, 4, 12, 16, 1.5)}M8.5 15l1.5-5 1.5 5M9 13.5h2M15.5 10h-2v2.3c1.5-.6 2.3 0 2.3 1.2 0 1.3-1.3 1.8-2.5 1.2` },
  a6: { traits: boite(7.5, 6, 9, 12, 1.5) },
  portrait: { traits: `${boite(6, 3, 12, 18, 1.5)}${point(12, 9.5, 2)}M8.5 17c.5-2.5 6.5-2.5 7 0` },
  paysage: { traits: `${boite(3, 6, 18, 12, 1.5)}M3 15l5-4 4 3 3-2 6 4` },
  "marges-etroites": { traits: FEUILLE, estompe: "M6 3v18M18 3v18M4 5h16M4 19h16" },
  "marges-normales": { traits: FEUILLE, estompe: "M7.5 3v18M16.5 3v18M4 6.5h16M4 17.5h16" },
  "marges-larges": { traits: FEUILLE, estompe: "M9.5 3v18M14.5 3v18M4 8h16M4 16h16" },
  "marges-choisies": { traits: `${FEUILLE}M13 13h5M15.5 10.5v5`, estompe: "M8 3v18M4 7h16" },
  "dans-l-ordre": { traits: "M5 4v15M2.5 16.5 5 19l2.5-2.5M11 6h10M11 12h10M11 18h10" },
  papier: { traits: "M14 2H6v20h12V6zM14 2v4h4", estompe: "M9 10h6M9 13.5h6M9 17h6" },
  "papier-uni": { traits: FEUILLE },
  "petits-carreaux": { traits: FEUILLE, estompe: "M8 3v18M12 3v18M16 3v18M4 7.5h16M4 12h16M4 16.5h16" },
  "grands-carreaux": { traits: `${FEUILLE}M4 9h16M4 15h16M8 3v18`, estompe: "M4 6h16M4 12h16M4 18h16M14 3v18" },
  "papier-lignes": { traits: `${FEUILLE}M8 3v18`, estompe: "M4 7.5h16M4 12h16M4 16.5h16" },
  "papier-points": { traits: FEUILLE, plein: [8, 12, 16].flatMap((x) => [7.5, 12, 16.5].map((y) => point(x, y))).join("") },
  millimetre: { traits: `${FEUILLE}M12 3v18M4 12h16`, estompe: "M6.7 3v18M9.3 3v18M14.7 3v18M17.3 3v18M4 6h16M4 9h16M4 15h16M4 18h16" },
  exercice: { traits: `${boite(5, 4, 14, 17, 2)}M9 2.5h6v3H9zM8.5 10.5h7M8.5 14h7M8.5 17.5h4` },
};
const EPAISSES = { puces: ".01", affichage: ".01", numeros: ".01" };

export function icone(nom, taille = 20) {
  if (nom === "gras") return dessin(taille, svg("path", { d: "M7.5 5h5.3a3.4 3.4 0 0 1 0 6.9H7.5zM7.5 11.9h6.2a3.55 3.55 0 0 1 0 7.1H7.5z", "stroke-width": "2.5" }));
  if (nom === "exposant") return el("span", { class: "ed-lettre", "aria-hidden": "true" }, "x", el("sup", {}, "2"));
  if (nom === "indice") return el("span", { class: "ed-lettre", "aria-hidden": "true" }, "x", el("sub", {}, "2"));
  if (COMPOSEES[nom]) {
    const { traits, plein, leger, estompe } = COMPOSEES[nom];
    return dessin(
      taille,
      leger && svg("path", { d: leger, fill: "currentColor", stroke: "none", opacity: ".45" }),
      plein && svg("path", { d: plein, fill: "currentColor", stroke: "none" }),
      estompe && svg("path", { d: estompe, opacity: ".35" }),
      traits && svg("path", { d: traits }),
    );
  }
  // Les points sont des traits sans longueur, au bout rond : ils sont plus épais que le reste.
  const points = EPAISSES[nom] ? (TRACES[nom].match(/M[\d. ]+h\.01/g) ?? []) : [];
  const traits = points.reduce((reste, point) => reste.replace(point, ""), TRACES[nom]);
  return dessin(taille, traits && svg("path", { d: traits }), points.length > 0 && svg("path", { d: points.join(""), "stroke-width": "2.6" }));
}

const dessin = (taille, ...traces) =>
  svg("svg", { viewBox: "0 0 24 24", width: taille, height: taille, fill: "none", stroke: "currentColor", "stroke-width": "1.5", "stroke-linecap": "round", "stroke-linejoin": "round", "aria-hidden": "true", focusable: "false" }, ...traces);
