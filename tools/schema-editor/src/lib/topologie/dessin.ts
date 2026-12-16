// Dessin d'un schéma réseau en SVG (D39) : aperçu dans les fiches, export
// SVG et PNG. Géométrie et styles sont partagés avec le canevas de l'éditeur.
// Tout texte venant du schéma est échappé : rien n'y est interprété.
//
// Les couleurs suivent le thème (variables CSS de kyfRev) avec des valeurs
// claires de repli pour un fichier exporté. Les différences ne reposent
// jamais sur la seule couleur : épaisseur, tirets et libellés distinguent
// supports et relations.

import { definition } from "./catalogue";
import { DEFINITIONS_ILLUSTRATIONS, emprise, illustration } from "./illustrations";
import { imageDe } from "./images";
import type {
  Affichage,
  Annotation,
  CleEtiquette,
  Densite,
  Equipement,
  FormeLien,
  Groupe,
  Lien,
  Point,
  PoseEtiquette,
  PosesDuLien,
  Relation,
  Schema,
  Support,
  Vue,
} from "./modele";
import { cheminArrondi, pontsDesTraces } from "./arrondi";
import { COURBURE_MAX, GENRES_ENCART, debitCourt, debitDuLien, densiteDe, interfaceDe, RELATIONS_DE_SERVICE, RELATIONS_SYMETRIQUES, vitesseEnClair } from "./modele";
import { badgeCourt } from "./lisibilite";
import {
  agregatDe,
  configDuBout,
  enAgregat,
  estTrunk,
  plages,
  suiteDe,
  texteAcces,
  texteAgregat,
  texteTrunk,
  texteVlan,
  vlanDAcces,
} from "./vlans";
import { liensVisibles, relationVisible, vue as vueDe } from "./vues";
import { type Renvoi, renvoisDeLaPage, surLaPage } from "./pages";
import { type ChampCache, Champs, type Masquage, type Morceau, texteDuMorceau } from "./masquage";

export { icone } from "./pictogrammes";

/**
 * Familles d'équipements et couleur de leur tuile (pictogramme blanc dessus,
 * comme dans les schémas réseau professionnels). Palette vérifiée (écart entre
 * familles, daltonisme, contraste du blanc) ; postes et infrastructure en gris
 * neutre, que leur pictogramme distingue. Mêmes couleurs en thème clair et
 * sombre : un schéma se lit pareil partout, exporté compris.
 */
export type Famille = "reseau" | "securite" | "serveurs" | "stockage" | "exterieur" | "neutre";
export const FAMILLES: { valeur: Famille; nom: string; couleur: string }[] = [
  { valeur: "reseau", nom: "Réseau", couleur: "#1f62b0" },
  { valeur: "securite", nom: "Sécurité", couleur: "#c0392b" },
  { valeur: "serveurs", nom: "Serveurs et virtualisation", couleur: "#6a3fb0" },
  { valeur: "stockage", nom: "Stockage", couleur: "#a35a00" },
  { valeur: "exterieur", nom: "Réseaux extérieurs", couleur: "#167a5a" },
  { valeur: "neutre", nom: "Postes et infrastructure", couleur: "#4b5563" },
];
const SECURITE = new Set(["pare-feu", "passerelle-vpn", "cato-socket"]);

export function familleDe(type: string): Famille {
  if (SECURITE.has(type)) return "securite";
  const categorie = definition(type).categorie;
  if (categorie === "reseau") return "reseau";
  if (categorie === "serveurs") return "serveurs";
  if (categorie === "stockage") return "stockage";
  if (categorie === "contexte") return "exterieur";
  return "neutre";
}

export const couleurDuType = (type: string): string =>
  FAMILLES.find((f) => f.valeur === familleDe(type))?.couleur ?? "#4b5563";

export const couleurDe = (equipement: Pick<Equipement, "type">): string => couleurDuType(equipement.type);

/** Repère de statut : prévu (tirets), maintenance (pastille orange), hors service (grisé). */
export const COULEUR_MAINTENANCE = "#d97706";

/** Côté du pavé d'un équipement de taille normale ; sa position est son centre. */
export const COTE = 56;

/**
 * Le côté du pavé d'un équipement, selon sa taille (37C) : l'illustration d'un équipement normal mesure 38 pixels, celle
 * d'un petit 24, d'un grand 52 ; le pavé grandit d'autant. Le nom et l'adresse, eux, gardent leur taille.
 */
export function coteDe(e: Pick<Equipement, "taille">): number {
  if (e.taille === "petit") return (COTE * 24) / 38;
  if (e.taille === "grand") return (COTE * 52) / 38;
  return COTE;
}
const POLICE = "Segoe UI, system-ui, sans-serif";
const TEXTE = "var(--texte, #221d2e)";
const SECONDAIRE = "var(--texte-secondaire, #5d566d)";
const SURFACE = "var(--surface, #ffffff)";
const BORDURE = "var(--bordure, #dedae8)";
const FOND = "var(--fond, #ffffff)";
const PRINCIPALE_CLAIRE = "#2e6a4e";
const PRINCIPALE = `var(--principale, ${PRINCIPALE_CLAIRE})`;
/** Un texte dans la couleur principale : en « Ardoise », une nuance plus claire, qui se lit. */
const PRINCIPALE_TEXTE = `var(--principale-texte, ${PRINCIPALE_CLAIRE})`;
const AVERTISSEMENT = "var(--avertissement, #b45309)";

/** Échappe un texte pour du SVG (contenu ou attribut). */
export const echapper = (texte: string): string =>
  texte.replaceAll("&", "&amp;").replaceAll("<", "&lt;").replaceAll(">", "&gt;").replaceAll('"', "&quot;");

export type Trait = { couleur: string; epaisseur: number; tirets?: string; nom: string };

/** Trait d'un support : épaisseur et tirets distinguent, la couleur s'ajoute. */
export function traitDuSupport(support: Support): Trait {
  switch (support) {
    case "fibre-monomode":
      return { couleur: "var(--graphique-3, #c27c0e)", epaisseur: 3.5, nom: "Fibre monomode" };
    case "fibre-multimode":
      return {
        couleur: "var(--graphique-3, #c27c0e)",
        epaisseur: 3.5,
        tirets: "14 3",
        nom: "Fibre multimode",
      };
    case "dac":
    case "aoc":
      return { couleur: "var(--graphique-4, #5b6fc4)", epaisseur: 3, nom: support === "dac" ? "DAC" : "AOC" };
    case "fibre-channel":
      return {
        couleur: "var(--graphique-5, #c4553a)",
        epaisseur: 3.5,
        tirets: "2 2 10 2",
        nom: "Fibre Channel",
      };
    case "radio":
    case "cellulaire":
      return {
        couleur: SECONDAIRE,
        epaisseur: 2,
        tirets: "1 6",
        nom: support === "radio" ? "Radio" : "Cellulaire",
      };
    case "virtuel":
      return { couleur: "var(--graphique-2, #2a8c80)", epaisseur: 2, tirets: "6 4", nom: "Virtuel" };
    case "operateur":
      return {
        couleur: "var(--graphique-7, #4f7a2e)",
        epaisseur: 2.5,
        tirets: "12 6",
        nom: "Opérateur / WAN",
      };
    case "haute-disponibilite":
      // Le câble qui relie les deux membres d'une paire (pare-feu actif/passif) : son tiret long-court se lit
      // aussi en noir et blanc.
      return {
        couleur: "var(--graphique-6, #8b5d8f)",
        epaisseur: 3,
        tirets: "16 4 3 4",
        nom: "Haute disponibilité",
      };
    case "console":
    case "usb":
      return {
        couleur: SECONDAIRE,
        epaisseur: 1.5,
        tirets: "3 3",
        nom: support === "usb" ? "USB" : "Console",
      };
    default:
      return {
        couleur: SECONDAIRE,
        epaisseur: 2,
        nom: support === "personnalise" ? "Personnalisé" : "Cuivre",
      };
  }
}

export function traitDuLien(lien: Lien): Trait {
  const base = traitDuSupport(lien.support);
  const tirets = lien.trait === "tirets" ? "8 5" : lien.trait === "points" ? "1 5" : base.tirets;
  return { ...base, ...(lien.couleur ? { couleur: lien.couleur } : {}), ...(tirets ? { tirets } : {}) };
}

/** Ce qu'une relation écrit sur le plan : son nom, le SSID d'une association Wi-Fi, le débit d'un flux à la suite. */
export function nomAffiche(relation: Relation): string {
  const nom = relation.nom || (typeof relation.proprietes.ssid === "string" ? relation.proprietes.ssid : "");
  const debit = relation.genre === "flux" ? vitesseEnClair(relation.debit) : "";
  return [nom, debit].filter(Boolean).join(" · ");
}

/** Relations : traits fins et fléchés, jamais confondus avec un câble. */
export function traitDeRelation(relation: Relation): Trait {
  switch (relation.genre) {
    case "tunnel":
      return { couleur: "var(--graphique-2, #2a8c80)", epaisseur: 2, tirets: "10 4 2 4", nom: "Tunnel VPN" };
    case "association-wifi":
      return { couleur: SECONDAIRE, epaisseur: 1.5, tirets: "1 4", nom: "Association Wi-Fi" };
    case "stockage":
      return {
        couleur: "var(--graphique-3, #c27c0e)",
        epaisseur: 1.5,
        tirets: "6 3",
        nom: "Accès au stockage",
      };
    case "hebergement":
      return { couleur: "var(--graphique-4, #5b6fc4)", epaisseur: 1.5, tirets: "2 3", nom: "Hébergement" };
    case "haute-disponibilite":
      return {
        couleur: "var(--graphique-5, #c4553a)",
        epaisseur: 2.5,
        tirets: "1 4",
        nom: "Haute disponibilité",
      };
    // Services et flux (50B) : tirets pour un flux, pointillés pour l'administration, tiret-point pour l'authentification :
    // les trois se distinguent aussi sans la couleur.
    case "flux":
      return { couleur: "var(--graphique-1, #2f6f4f)", epaisseur: 2, tirets: "8 4", nom: "Flux de données" };
    case "administration":
      return { couleur: SECONDAIRE, epaisseur: 2, tirets: "2 4", nom: "Administration / Supervision" };
    case "authentification":
      return { couleur: "var(--graphique-3, #c27c0e)", epaisseur: 2, tirets: "9 3 2 3", nom: "Authentification / Annuaire" };
    default:
      return {
        couleur: "var(--graphique-6, #8b5d8f)",
        epaisseur: 1.5,
        tirets: "4 4",
        nom: "Relation logique",
      };
  }
}

/** Point du bord du pavé de centre `de`, sur la droite vers `vers`. */
export function bordVers(de: Point, vers: Point, demi = COTE / 2 + 2): Point {
  const dx = vers.x - de.x;
  const dy = vers.y - de.y;
  if (dx === 0 && dy === 0) return de;
  const echelle = demi / Math.max(Math.abs(dx), Math.abs(dy));
  return { x: de.x + dx * Math.min(1, echelle), y: de.y + dy * Math.min(1, echelle) };
}

/** Rectangle du plan (bornes). */
export type Boite = { x0: number; y0: number; x1: number; y1: number };

/** Ce qu'occupe l'illustration d'un équipement dans le plan, à `marge` près (D50). */
export function boiteDe(e: Pick<Equipement, "type" | "position" | "taille">, marge = 2): Boite {
  const [x0, y0, x1, y1] = emprise(definition(e.type).icone);
  const cote = coteDe(e);
  const k = cote / 64;
  const ox = e.position.x - cote / 2;
  const oy = e.position.y - cote / 2;
  return {
    x0: ox + x0 * k - marge,
    y0: oy + y0 * k - marge,
    x1: ox + x1 * k + marge,
    y1: oy + y1 * k + marge,
  };
}

/** Point où la demi-droite de `de` vers `vers` sort de la boîte (`de` dedans, sinon `de` lui-même). */
function bordDe(b: Boite, de: Point, vers: Point): Point {
  const dx = vers.x - de.x;
  const dy = vers.y - de.y;
  if ((dx === 0 && dy === 0) || de.x < b.x0 || de.x > b.x1 || de.y < b.y0 || de.y > b.y1) return de;
  let t = Number.POSITIVE_INFINITY;
  if (dx > 0) t = Math.min(t, (b.x1 - de.x) / dx);
  if (dx < 0) t = Math.min(t, (b.x0 - de.x) / dx);
  if (dy > 0) t = Math.min(t, (b.y1 - de.y) / dy);
  if (dy < 0) t = Math.min(t, (b.y0 - de.y) / dy);
  t = Math.min(1, t);
  return { x: de.x + dx * t, y: de.y + dy * t };
}

/** Bornes des deux bouts d'un tracé ; sans boîte, le carré de l'équipement. */
export type Bornes = [Boite | undefined, Boite | undefined];
const borne = (b: Boite | undefined, de: Point, vers: Point) =>
  b ? bordDe(b, de, vers) : bordVers(de, vers);

/**
 * Tracé d'un lien (ou d'une relation) entre deux pavés, par ses points de
 * passage. `ecart` décale un tracé droit de côté : les câbles parallèles
 * entre deux mêmes équipements restent distincts.
 */
export function traceEntre(
  de: Point,
  vers: Point,
  passages: Point[],
  ecart = 0,
  bornes: Bornes = [undefined, undefined],
): Point[] {
  if (ecart !== 0 && passages.length === 0) {
    const longueur = Math.hypot(vers.x - de.x, vers.y - de.y) || 1;
    const nx = (-(vers.y - de.y) / longueur) * ecart;
    const ny = ((vers.x - de.x) / longueur) * ecart;
    const de2 = { x: de.x + nx, y: de.y + ny };
    const vers2 = { x: vers.x + nx, y: vers.y + ny };
    return [borne(bornes[0], de2, vers2), borne(bornes[1], vers2, de2)];
  }
  if (ecart !== 0) {
    // Avec des points de passage : chaque segment se décale, comme des rails (les traits d'un faisceau).
    const rail = decaler([de, ...passages, vers], ecart);
    return [
      borne(bornes[0], rail[0] as Point, rail[1] as Point),
      ...rail.slice(1, -1),
      borne(bornes[1], rail.at(-1) as Point, rail.at(-2) as Point),
    ];
  }
  const premier = passages[0] ?? vers;
  const dernier = passages.at(-1) ?? de;
  return [borne(bornes[0], de, premier), ...passages, borne(bornes[1], vers, dernier)];
}

/**
 * Route d'un câble coudé sans point de passage (D44, D52), d'un centre à
 * l'autre : en Z (vertical, horizontal au milieu, vertical ; ou l'inverse)
 * ou en L (un seul coude). `depart` et `arrivee` décalent le premier et le
 * dernier segment (en pixels, sur le côté de l'équipement), `milieu` le
 * palier d'un Z : deux câbles ne partagent ainsi aucun segment.
 */
export type FormeRoute = "z-vertical" | "z-horizontal" | "l-vertical" | "l-horizontal";
export type Route = {
  forme: FormeRoute;
  depart?: number;
  arrivee?: number;
  milieu?: number;
  /** Position du segment du milieu d'un Z, placée à la main (D53) : remplace le milieu calculé. */
  palier?: number;
};
const FORMES_ROUTE: FormeRoute[] = ["z-vertical", "z-horizontal", "l-vertical", "l-horizontal"];

/** Route habituelle : verticale entre deux rangées (schémas hiérarchiques), horizontale sur une même rangée. */
export const routeParDefaut = (p: Point, q: Point): Route => ({
  forme: Math.abs(q.y - p.y) < COTE ? "z-horizontal" : "z-vertical",
});

/** La même route, vue de l'autre bout (un L vertical d'un côté est horizontal de l'autre). */
export const routeInverse = (r: Route): Route => ({
  forme: r.forme === "l-vertical" ? "l-horizontal" : r.forme === "l-horizontal" ? "l-vertical" : r.forme,
  depart: r.arrivee ?? 0,
  arrivee: r.depart ?? 0,
  milieu: r.milieu ?? 0,
  ...(r.palier !== undefined ? { palier: r.palier } : {}),
});

/** Le premier (puis le dernier) segment d'une forme est-il vertical ? */
const departVertical = (f: FormeRoute) => f === "z-vertical" || f === "l-vertical";
const arriveeVerticale = (f: FormeRoute) => f === "z-vertical" || f === "l-horizontal";

function polyligne(p: Point, q: Point, route: Route): Point[] {
  const d = route.depart ?? 0;
  const a = route.arrivee ?? 0;
  const mx = route.palier ?? Math.round((p.x + q.x) / 2) + (route.milieu ?? 0);
  const my = route.palier ?? Math.round((p.y + q.y) / 2) + (route.milieu ?? 0);
  if (route.forme === "z-vertical")
    return [
      { x: p.x + d, y: p.y },
      { x: p.x + d, y: my },
      { x: q.x + a, y: my },
      { x: q.x + a, y: q.y },
    ];
  if (route.forme === "z-horizontal")
    return [
      { x: p.x, y: p.y + d },
      { x: mx, y: p.y + d },
      { x: mx, y: q.y + a },
      { x: q.x, y: q.y + a },
    ];
  if (route.forme === "l-vertical")
    return [
      { x: p.x + d, y: p.y },
      { x: p.x + d, y: q.y + a },
      { x: q.x, y: q.y + a },
    ];
  return [
    { x: p.x, y: p.y + d },
    { x: q.x + a, y: p.y + d },
    { x: q.x + a, y: q.y },
  ];
}

/** Sans doublons ni points alignés au milieu d'un segment (un demi-tour, lui, reste). */
function nettoyer(brut: Point[]): Point[] {
  const net: Point[] = [];
  for (const p of brut) {
    const a = net.at(-2);
    const b = net.at(-1);
    if (b && b.x === p.x && b.y === p.y) continue;
    const dansLaLancee =
      a &&
      b &&
      ((a.x === b.x && b.x === p.x && (b.y - a.y) * (p.y - b.y) > 0) ||
        (a.y === b.y && b.y === p.y && (b.x - a.x) * (p.x - b.x) > 0));
    if (dansLaLancee) net.pop();
    net.push(p);
  }
  return net;
}

/**
 * Polyligne décalée de `ecart` sur la normale de chaque segment (comme des
 * rails) : des câbles parallèles restent côte à côte et ne se croisent pas
 * aux coudes (D52). Même normale que le décalage d'un câble droit.
 */
function decaler(points: Point[], ecart: number): Point[] {
  if (ecart === 0 || points.length < 2) return points;
  const normales = points.slice(1).map((q, i) => {
    const p = points[i] as Point;
    const l = Math.hypot(q.x - p.x, q.y - p.y) || 1;
    return { x: -(q.y - p.y) / l, y: (q.x - p.x) / l };
  });
  return points.map((p, i) => {
    const avant = normales[i - 1];
    const apres = normales[i];
    if (!avant || !apres) {
      const n = (avant ?? apres) as Point;
      return { x: p.x + n.x * ecart, y: p.y + n.y * ecart };
    }
    // Coin : là où se rejoignent les deux segments décalés.
    // (Un demi-tour n'a pas de coin : le point se décale comme un bout.)
    const produit = avant.x * apres.x + avant.y * apres.y;
    if (produit < -0.999) return { x: p.x + avant.x * ecart, y: p.y + avant.y * ecart };
    const k = ecart / (1 + produit);
    return { x: p.x + (avant.x + apres.x) * k, y: p.y + (avant.y + apres.y) * k };
  });
}

/**
 * Tracé coudé à angle droit (D44) : d'un équipement à l'autre selon `route`
 * (par défaut en Z, vertical d'abord entre deux rangées, horizontal sur une
 * même rangée) ; avec des points de passage, en L entre chacun. `ecart`
 * décale le tracé côte à côte, pour les câbles parallèles (D52).
 */
export function traceCoudee(
  de: Point,
  vers: Point,
  passages: Point[],
  ecart = 0,
  bornes: Bornes = [undefined, undefined],
  route?: Route,
): Point[] {
  let brut: Point[];
  if (passages.length === 0) brut = polyligne(de, vers, route ?? routeParDefaut(de, vers));
  else {
    // Entre deux points non alignés, un coude (D55) : au point de passage, le
    // câble tourne (s'il revenait sur ses pas, le point ne serait plus sur le
    // tracé) ; au départ d'un équipement, le petit côté d'abord, pour que le
    // décalage reste contre l'équipement.
    const centres = [de, ...passages, vers];
    brut = [de];
    let precedent: "h" | "v" | null = null;
    for (let i = 1; i < centres.length; i++) {
      const p = centres[i - 1] as Point;
      const q = centres[i] as Point;
      if (p.x !== q.x && p.y !== q.y) {
        const horizontalDAbord: boolean = precedent
          ? precedent === "v"
          : Math.abs(q.x - p.x) < Math.abs(q.y - p.y);
        brut.push(horizontalDAbord ? { x: q.x, y: p.y } : { x: p.x, y: q.y });
        precedent = horizontalDAbord ? "v" : "h";
      } else if (p.x !== q.x || p.y !== q.y) precedent = p.x === q.x ? "v" : "h";
      brut.push(q);
    }
  }
  const net = nettoyer(brut);
  if (net.length < 2) return traceEntre(de, vers, passages, ecart, bornes);
  const decale = decaler(net, ecart);
  const premier = decale[1] as Point;
  const dernier = decale.at(-2) as Point;
  const trace = [
    borne(bornes[0], decale[0] as Point, premier),
    ...decale.slice(1, -1),
    borne(bornes[1], decale.at(-1) as Point, dernier),
  ];
  // Un coin caché sous l'équipement : le tracé part de lui (pas de segment nul).
  return trace.filter((p, i) => i === 0 || p.x !== trace[i - 1]?.x || p.y !== trace[i - 1]?.y);
}

/** Le tracé d'un câble : coudé, courbe ou droit (le sien, sinon celui du schéma). */
export function traceDuLien(
  schema: Pick<Schema, "cablesCoudes" | "cablesCourbes">,
  lien: Lien,
  de: Pick<Equipement, "type" | "position" | "taille">,
  vers: Pick<Equipement, "type" | "position" | "taille">,
  ecart = 0,
  route?: Route,
): Point[] {
  const bornes: Bornes = [boiteDe(de), boiteDe(vers)];
  if (estCourbe(schema, lien)) return traceCourbe(de.position, vers.position, lien.points, ecart, bornes, lien.courbure);
  return estCoude(schema, lien)
    ? traceCoudee(de.position, vers.position, lien.points, ecart, bornes, routeDuPalier(lien) ?? route)
    : traceEntre(de.position, vers.position, lien.points, ecart, bornes);
}

/** Ce qu'un câble garde entre lui et le coin de l'icône, sur le côté où il se pose (46A). */
const MARGE_EVENTAIL = 2.5;
/** La longueur de l'éventail le long du câble : 20 pixels quand la place y est, jamais moins de 4. */
const [EVENTAIL_COURT, EVENTAIL_LONG] = [4, 20];

/** Les bornes de la boîte sur l'axe `n` qui passe par `c`. */
function etendueSur(boite: Boite, c: Point, n: Point): [number, number] {
  const coins = [
    [boite.x0, boite.y0],
    [boite.x1, boite.y0],
    [boite.x0, boite.y1],
    [boite.x1, boite.y1],
  ].map(([x, y]) => ((x as number) - c.x) * n.x + ((y as number) - c.y) * n.y);
  return [Math.min(...coins), Math.max(...coins)];
}

/** Où la droite qui part de `o` dans la direction `u` sort de la boîte (en pixels depuis `o`) ; rien si elle la manque. */
function sortieDe(boite: Boite, o: Point, u: Point): number | undefined {
  let [t0, t1] = [Number.NEGATIVE_INFINITY, Number.POSITIVE_INFINITY];
  for (const [p, d, min, max] of [
    [o.x, u.x, boite.x0, boite.x1],
    [o.y, u.y, boite.y0, boite.y1],
  ] as [number, number, number, number][]) {
    if (Math.abs(d) < 1e-9) {
      if (p < min || p > max) return undefined;
      continue;
    }
    const [x, y] = [(min - p) / d, (max - p) / d];
    t0 = Math.max(t0, Math.min(x, y));
    t1 = Math.min(t1, Math.max(x, y));
  }
  return t1 >= t0 ? t1 : undefined;
}

/**
 * Le bout d'un trait d'un faisceau plus large que le côté de l'icône : le point où il se pose sur ce côté, à sa
 * place parmi les autres, et le point où il rejoint son trajet. `points` et `axe` partent de l'équipement ;
 * `suite` est le rang du premier point gardé ensuite. Rien si le faisceau tient sur le côté. `bords` : le
 * premier point des deux traits du bord du faisceau ; l'un d'eux hors de l'icône, et le faisceau la manque, même
 * s'il tiendrait sur son côté (un trait en biais qui part d'au-dessus d'elle, une courbe décalée selon sa corde).
 */
function boutEnEventail(
  points: Point[],
  axe: Point[],
  equipement: Pick<Equipement, "type" | "position" | "taille">,
  demi: number,
  courbe: boolean,
  bords: Point[],
): { tete: Point[]; suite: number } | undefined {
  const [depart, suivant, premier] = [axe[0] as Point, axe[1] as Point, points[0] as Point];
  const longueur = Math.hypot(suivant.x - depart.x, suivant.y - depart.y);
  if (longueur === 0) return undefined;
  const c = equipement.position;
  const u = { x: (suivant.x - depart.x) / longueur, y: (suivant.y - depart.y) / longueur };
  const n = { x: -u.y, y: u.x };
  const deCote = (p: Point) => (p.x - c.x) * n.x + (p.y - c.y) * n.y;
  const enLong = (p: Point) => (p.x - c.x) * u.x + (p.y - c.y) * u.y;
  const boite = boiteDe(equipement);
  const [m0, m1] = etendueSur(boite, c, n);
  const [bas, haut] = [m0 + MARGE_EVENTAIL, m1 - MARGE_EVENTAIL];
  const milieu = deCote(depart);
  const dehors = (p: Point) => p.x < boite.x0 - 0.01 || p.x > boite.x1 + 0.01 || p.y < boite.y0 - 0.01 || p.y > boite.y1 + 0.01;
  if (milieu - demi >= bas - 0.01 && milieu + demi <= haut + 0.01 && !bords.some(dehors)) return undefined;
  // Le faisceau se serre s'il est plus large que le côté ; s'il y tient mais en déborde, il glisse seulement.
  const moitie = Math.min(demi, Math.max(0, haut - bas) / 2);
  const centre = haut < bas ? (m0 + m1) / 2 : Math.max(bas + moitie, Math.min(haut - moitie, milieu));
  const sien = deCote(premier);
  const pose = centre + Math.max(-1, Math.min(1, (sien - milieu) / demi)) * moitie;
  // Un trait déjà posé sur l'icône, à sa place : il y reste.
  if (!dehors(premier) && Math.abs(pose - sien) < 0.01) return undefined;
  const origine = { x: c.x + n.x * pose, y: c.y + n.y * pose };
  const t = sortieDe(boite, origine, u);
  if (t === undefined) return undefined;
  const sur = { x: origine.x + u.x * t, y: origine.y + u.y * t };
  // La place le long du trait : jusqu'à son premier coin, ou jusqu'à la moitié d'un trait droit ou courbe (l'autre
  // moitié revient à l'autre bout).
  const libre = (courbe || points.length === 2 ? enLong(points.at(-1) as Point) / 2 : enLong(points[1] as Point)) - t;
  // Trop peu de place, ou un trait qui garde sa ligne (seul son départ manquait l'icône) : il part du côté, sans coude.
  if (libre <= EVENTAIL_COURT || (!courbe && Math.abs(pose - sien) < 0.01)) return { tete: [sur], suite: 1 };
  // Assez long pour que la pente reste douce quand le trait vient de loin.
  const cible = t + Math.max(EVENTAIL_COURT, Math.min(Math.max(EVENTAIL_LONG, Math.abs(sien - pose) * 1.6), libre * 0.6));
  if (!courbe) return { tete: [sur, { x: c.x + n.x * sien + u.x * cible, y: c.y + n.y * sien + u.y * cible }], suite: 1 };
  // Une courbe : elle se rejoint là où elle est assez loin de l'icône.
  const j = points.findIndex((p, i) => i > 0 && enLong(p) >= cible);
  if (j < 1) return undefined;
  const [avant, apres] = [points[j - 1] as Point, points[j] as Point];
  const k = Math.max(0, Math.min(1, (cible - enLong(avant)) / (enLong(apres) - enLong(avant) || 1)));
  return { tete: [sur, { x: avant.x + (apres.x - avant.x) * k, y: avant.y + (apres.y - avant.y) * k }], suite: j };
}

/**
 * L'éventail (46A). Des câbles parallèles sont écartés de 16 pixels, et le côté de l'icône d'un switch n'en fait
 * que 29 : à partir de trois câbles, ceux du bord passaient à côté de l'icône. Ils gardent ici leur écart le long
 * du trajet, et se rapprochent sur les derniers pixels pour se poser sur le côté de l'icône, chacun à sa place.
 *
 * `tracer` rend le tracé d'un trait décalé de `ecart` ; `demi` est la demi-largeur du faisceau entier. Chaque bout
 * se règle à part, et un faisceau qui tient sur le côté n'est pas touché : le tracé rendu est alors celui de `tracer`.
 */
export function enEventail(
  tracer: (ecart: number) => Point[],
  de: Pick<Equipement, "type" | "position" | "taille">,
  vers: Pick<Equipement, "type" | "position" | "taille">,
  ecart: number,
  demi: number,
  courbe = false,
): Point[] {
  const brut = tracer(ecart);
  if (demi <= 0 || brut.length < 2) return brut;
  const axe = tracer(0);
  if (axe.length < 2) return brut;
  const bords = [tracer(demi), tracer(-demi)];
  const debut = boutEnEventail(
    brut,
    axe,
    de,
    demi,
    courbe,
    bords.map((b) => b[0] as Point),
  );
  const fin = boutEnEventail(
    [...brut].reverse(),
    [...axe].reverse(),
    vers,
    demi,
    courbe,
    bords.map((b) => b.at(-1) as Point),
  );
  if (!debut && !fin) return brut;
  const [d, f] = [debut ?? { tete: [brut[0] as Point], suite: 1 }, fin ?? { tete: [brut.at(-1) as Point], suite: 1 }];
  // Deux éventails qui se chevaucheraient (une courbe très courte) : le tracé reste comme il était.
  if (d.suite > brut.length - f.suite) return brut;
  return [...d.tete, ...brut.slice(d.suite, brut.length - f.suite), ...[...f.tete].reverse()];
}

/** Le tracé qu'un câble suit vraiment : le sien, sinon celui du schéma. */
export function formeDuLien(schema: Pick<Schema, "cablesCoudes" | "cablesCourbes">, lien: Pick<Lien, "forme">): FormeLien {
  if (lien.forme) return lien.forme;
  return schema.cablesCourbes ? "courbe" : schema.cablesCoudes ? "coudee" : "droite";
}

/** Le tracé d'une relation : le sien ; sinon courbe quand les câbles du schéma le sont, droit autrement (comme avant 37C). */
export function formeDeRelation(schema: Pick<Schema, "cablesCourbes">, relation: Pick<Relation, "forme">): FormeLien {
  return relation.forme ?? (schema.cablesCourbes ? "courbe" : "droite");
}

/** Un câble courbe (37C) : le sien, sinon celui du schéma. */
export const estCourbe = (schema: Pick<Schema, "cablesCoudes" | "cablesCourbes">, lien: Pick<Lien, "forme">): boolean =>
  formeDuLien(schema, lien) === "courbe";

/** Le nombre de segments d'une courbe dessinée : assez pour qu'elle paraisse lisse, même agrandie. */
const PAS_COURBE = 32;

/**
 * La courbure par défaut d'un câble courbe entre `p` et `q` : un cinquième de la distance (90 pixels au plus), du côté
 * du bas (ou de la droite pour un câble vertical), quel que soit le sens du câble. Comptée à gauche de `p` vers `q`.
 */
export function courbureParDefaut(p: Point, q: Point): number {
  const l = Math.hypot(q.x - p.x, q.y - p.y);
  if (l === 0) return 0;
  const n = { x: -(q.y - p.y) / l, y: (q.x - p.x) / l };
  const sens = Math.abs(n.y) > 0.01 ? Math.sign(n.y) : Math.sign(n.x) || 1;
  return Math.round(Math.min(l * 0.2, 90)) * sens;
}

/** La normale à gauche de `p` vers `q`, unitaire. */
function normale(p: Point, q: Point): Point {
  const l = Math.hypot(q.x - p.x, q.y - p.y) || 1;
  return { x: -(q.y - p.y) / l, y: (q.x - p.x) / l };
}

/** Une courbe de Catmull-Rom par des points (passant par chacun), échantillonnée. */
function catmullRom(centres: Point[]): Point[] {
  const resultat: Point[] = [centres[0] as Point];
  const pas = Math.max(6, Math.round(PAS_COURBE / (centres.length - 1)));
  for (let i = 0; i < centres.length - 1; i++) {
    const p0 = centres[i - 1] ?? (centres[i] as Point);
    const p1 = centres[i] as Point;
    const p2 = centres[i + 1] as Point;
    const p3 = centres[i + 2] ?? p2;
    for (let k = 1; k <= pas; k++) {
      const t = k / pas;
      const t2 = t * t;
      const t3 = t2 * t;
      const f = (a: number, b: number, c: number, d: number) =>
        0.5 * (2 * b + (-a + c) * t + (2 * a - 5 * b + 4 * c - d) * t2 + (-a + 3 * b - 3 * c + d) * t3);
      resultat.push({ x: f(p0.x, p1.x, p2.x, p3.x), y: f(p0.y, p1.y, p2.y, p3.y) });
    }
  }
  return resultat;
}

/** Une courbe quadratique de `p` à `q`, dont le milieu s'écarte de `ecartMilieu` à gauche de la droite, échantillonnée. */
function quadratique(p: Point, q: Point, ecartMilieu: number): Point[] {
  const n = normale(p, q);
  // Le milieu d'une courbe quadratique est à mi-chemin de son point de contrôle : le contrôle va deux fois plus loin.
  const c = { x: (p.x + q.x) / 2 + n.x * ecartMilieu * 2, y: (p.y + q.y) / 2 + n.y * ecartMilieu * 2 };
  return Array.from({ length: PAS_COURBE + 1 }, (_, k) => {
    const t = k / PAS_COURBE;
    const u = 1 - t;
    return { x: u * u * p.x + 2 * u * t * c.x + t * t * q.x, y: u * u * p.y + 2 * u * t * c.y + t * t * q.y };
  });
}

const dedans = (b: Boite, p: Point) => p.x > b.x0 && p.x < b.x1 && p.y > b.y0 && p.y < b.y1;

/** Une courbe coupée aux bords des deux équipements : elle part de leur bord, pas de leur centre. */
function rogner(courbe: Point[], bornes: Bornes): Point[] {
  let debut = 0;
  const [a, b] = bornes;
  if (a) while (debut < courbe.length - 2 && dedans(a, courbe[debut + 1] as Point)) debut++;
  let fin = courbe.length - 1;
  if (b) while (fin > debut + 1 && dedans(b, courbe[fin - 1] as Point)) fin--;
  const milieu = courbe.slice(debut + 1, fin);
  const premier = a ? bordDe(a, courbe[debut] as Point, courbe[debut + 1] as Point) : (courbe[debut] as Point);
  const dernier = b ? bordDe(b, courbe[fin] as Point, courbe[fin - 1] as Point) : (courbe[fin] as Point);
  return [premier, ...milieu, dernier];
}

/**
 * Tracé courbe (37C) : sans point de passage, une courbe dont le milieu s'écarte de `courbure` (sinon de la courbure par
 * défaut) ; avec des points de passage, une courbe lisse qui passe par chacun. `ecart` décale le tracé de côté, pour les
 * câbles parallèles et les traits d'un agrégat. Le tracé est une suite de points, comme les autres : les étiquettes,
 * la prise du pointeur et les exports s'en servent tels quels.
 */
export function traceCourbe(
  de: Point,
  vers: Point,
  passages: Point[],
  ecart = 0,
  bornes: Bornes = [undefined, undefined],
  courbure?: number,
): Point[] {
  if (de.x === vers.x && de.y === vers.y && passages.length === 0) return traceEntre(de, vers, passages, ecart, bornes);
  let courbe: Point[];
  if (passages.length === 0) {
    const n = normale(de, vers);
    const p = { x: de.x + n.x * ecart, y: de.y + n.y * ecart };
    const q = { x: vers.x + n.x * ecart, y: vers.y + n.y * ecart };
    courbe = quadratique(p, q, courbure ?? courbureParDefaut(de, vers));
  } else courbe = decaler(catmullRom([de, ...passages, vers]), ecart);
  return rogner(courbe, bornes);
}

/** Le point de la poignée de courbure : le milieu du tracé. */
export const poigneeDeCourbure = (trace: Point[]): Point => milieu(trace);

/**
 * La courbure qui amène le milieu d'une courbe de `de` à `vers` au point `ici` : son écart à la droite, compté à gauche,
 * arrondi au pixel.
 */
export function courbureVers(de: Point, vers: Point, ici: Point): number {
  const n = normale(de, vers);
  const m = { x: (de.x + vers.x) / 2, y: (de.y + vers.y) / 2 };
  const c = (ici.x - m.x) * n.x + (ici.y - m.y) * n.y;
  return Math.max(-COURBURE_MAX, Math.min(COURBURE_MAX, Math.round(c)));
}

/** Route d'un câble dont le palier a été coulissé à la main (D53). */
export const routeDuPalier = (lien: Lien): Route | undefined =>
  lien.palier && lien.points.length === 0
    ? { forme: lien.palier.axe === "y" ? "z-vertical" : "z-horizontal", palier: lien.palier.position }
    : undefined;

export const estCoude = (schema: Pick<Schema, "cablesCoudes" | "cablesCourbes">, lien: Pick<Lien, "forme">) =>
  formeDuLien(schema, lien) === "coudee";

type Segment = [Point, Point];

/** Longueur sur laquelle un segment horizontal ou vertical longe un autre, à moins de `tolerance`. */
function longe(s: Segment, o: Segment, tolerance: number): number {
  const [a, b] = s;
  const [c, d] = o;
  if (a.y === b.y && c.y === d.y && Math.abs(a.y - c.y) < tolerance)
    return Math.max(
      0,
      Math.min(Math.max(a.x, b.x), Math.max(c.x, d.x)) - Math.max(Math.min(a.x, b.x), Math.min(c.x, d.x)),
    );
  if (a.x === b.x && c.x === d.x && Math.abs(a.x - c.x) < tolerance)
    return Math.max(
      0,
      Math.min(Math.max(a.y, b.y), Math.max(c.y, d.y)) - Math.max(Math.min(a.y, b.y), Math.min(c.y, d.y)),
    );
  return 0;
}

/** Deux segments se croisent-ils (hors de leurs bouts) ? */
function croisent(s: Segment, o: Segment): boolean {
  const cote = (p: Point, q: Point, r: Point) =>
    Math.sign((q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x));
  const [a, b] = s;
  const [c, d] = o;
  return cote(a, b, c) * cote(a, b, d) < 0 && cote(c, d, a) * cote(c, d, b) < 0;
}

/** Un segment horizontal ou vertical traverse-t-il une boîte ? */
function traverse([a, b]: Segment, boite: Boite): boolean {
  return (
    Math.min(a.x, b.x) < boite.x1 &&
    Math.max(a.x, b.x) > boite.x0 &&
    Math.min(a.y, b.y) < boite.y1 &&
    Math.max(a.y, b.y) > boite.y0
  );
}

const segmentsDe = (trace: Point[]): Segment[] =>
  trace.slice(1).map((q, i) => [trace[i] as Point, q] as Segment);

/**
 * Routes des câbles coudés sans point de passage (D52) : pour chaque paire
 * d'équipements, la route en Z ou en L qui ne longe pas un autre câble (deux
 * câbles fondus en un ne se lisent plus), ne traverse pas un équipement et
 * croise le moins de câbles ; à égalité, la route habituelle en Z. Les câbles
 * parallèles d'une paire partagent la route, chacun sur sa voie.
 */
export function choisirRoutes(
  schema: Pick<Schema, "cablesCoudes" | "cablesEnPeigne">,
  liens: Lien[],
  presents: Equipement[],
  ecarts: Map<string, number>,
  faisceaux?: Map<string, Faisceau>,
): Map<string, Route> {
  const parId = new Map(presents.map((e) => [e.id, e]));
  const routes = new Map<string, Route>();
  // Câbles déjà tracés et équipements, rangés par cases : on ne compare qu'aux voisins.
  const occupes = new Repartition<Segment>();
  const boites = new Repartition<{ id: string; boite: Boite }>();
  for (const e of presents) {
    const boite = boiteDe(e, 6);
    boites.ajouter(boite, { id: e.id, boite });
  }
  const occuper = (trace: Point[]) => {
    for (const s of segmentsDe(trace)) occupes.ajouter(boiteSegment(s, 40), s);
  };
  const groupes = new Map<string, Lien[]>();
  // Les tracés imposés d'abord (droits, à points de passage, alignés) : les autres les évitent.
  for (const lien of liens) {
    const a = parId.get(lien.a.equipement);
    const b = parId.get(lien.b.equipement);
    if (!a || !b) continue;
    const libre =
      estCoude(schema, lien) &&
      lien.points.length === 0 &&
      !lien.palier &&
      a.position.x !== b.position.x &&
      a.position.y !== b.position.y;
    if (!libre) {
      occuper(traceDuLien(schema, lien, a, b, ecarts.get(lien.id) ?? 0));
      continue;
    }
    const cle = [lien.a.equipement, lien.b.equipement].sort().join("|");
    groupes.set(cle, [...(groupes.get(cle) ?? []), lien]);
  }
  const peignes = schema.cablesEnPeigne ? peignesDe([...groupes.keys()], parId) : null;
  for (const [cle, groupe] of groupes) {
    const [idP = "", idQ = ""] = cle.split("|");
    const eqP = parId.get(idP);
    const eqQ = parId.get(idQ);
    if (!eqP || !eqQ) continue;
    const [p, q] = [eqP.position, eqQ.position];
    // Demi-largeur de la paire : du câble le plus écarté, avec les traits de son faisceau.
    const voies = Math.max(
      0,
      ...groupe.map(
        (l) =>
          Math.abs(ecarts.get(l.id) ?? 0) + (((faisceaux?.get(l.id)?.brins ?? 1) - 1) * PAS_FAISCEAU) / 2,
      ),
    );
    const tolerance = voies + 9;
    const habituelle = routeParDefaut(p, q).forme;
    // Toutes les routes possibles, avec leur coût propre : un coude coûte ; un L,
    // moins habituel qu'un Z, un peu plus ; un décalage (sortie, arrivée ou
    // palier, tant que le câble reste sur le côté de l'équipement), un peu.
    const [bp, bq] = [boiteDe(eqP, 0), boiteDe(eqQ, 0)];
    const tient = (b: Boite, vertical: boolean, decalage: number) =>
      decalage === 0 || Math.abs(decalage) + voies <= (vertical ? b.x1 - b.x0 : b.y1 - b.y0) / 2 - 2;
    const candidates: { route: Route; segments: Segment[]; propre: number }[] = [];
    for (const forme of [habituelle, ...FORMES_ROUTE.filter((f) => f !== habituelle)])
      for (const depart of [0, 12, -12])
        for (const arrivee of [0, 12, -12])
          for (const milieu of forme.startsWith("z") ? [0, 16, -16] : [0]) {
            if (!tient(bp, departVertical(forme), depart) || !tient(bq, arriveeVerticale(forme), arrivee))
              continue;
            const route: Route = { forme, depart, arrivee, milieu };
            const segments = segmentsDe(nettoyer(polyligne(p, q, route)));
            const propre =
              (segments.length - 1) * 40 +
              (forme.startsWith("l") ? 60 : 0) +
              (forme === habituelle ? 0 : 30) +
              Math.abs(depart) +
              Math.abs(arrivee) +
              Math.abs(milieu);
            candidates.push({ route, segments, propre });
          }
    candidates.sort((a, b) => a.propre - b.propre);
    // La moins coûteuse, gênes comprises (longer un câble, traverser un équipement,
    // croiser un câble) ; une gêne ne fait qu'ajouter : on s'arrête dès qu'aucune
    // candidate restante ne peut faire mieux.
    let meilleure: Route = { forme: habituelle };
    let moindre = Number.POSITIVE_INFINITY;
    // En peigne, la route est dite d'avance : elle vaut si elle ne passe sur aucun équipement.
    const peigne = peignes?.get(cle);
    if (peigne && tient(bp, departVertical(peigne.forme), peigne.depart ?? 0) && tient(bq, arriveeVerticale(peigne.forme), peigne.arrivee ?? 0)) {
      let libre = true;
      for (const s of segmentsDe(nettoyer(polyligne(p, q, peigne))))
        boites.parcourir(boiteSegment(s, tolerance), ({ id, boite }) => {
          if (id !== idP && id !== idQ && traverse(s, boite)) libre = false;
        });
      if (libre) {
        meilleure = peigne;
        moindre = 0;
      }
    }
    for (const c of candidates) {
      if (c.propre >= moindre) break;
      let cout = c.propre;
      for (const s of c.segments) {
        const zone = boiteSegment(s, tolerance);
        boites.parcourir(zone, ({ id, boite }) => {
          if (id !== idP && id !== idQ && traverse(s, boite)) cout += 500;
        });
        if (cout >= moindre) break;
        occupes.parcourir(zone, (o) => {
          cout += longe(s, o, tolerance) * 4 + (croisent(s, o) ? 25 : 0);
        });
        if (cout >= moindre) break;
      }
      if (cout < moindre) {
        moindre = cout;
        meilleure = c.route;
      }
    }
    for (const lien of groupe) {
      const route = lien.a.equipement === idP ? meilleure : routeInverse(meilleure);
      routes.set(lien.id, route);
      const a = parId.get(lien.a.equipement);
      const b = parId.get(lien.b.equipement);
      if (a && b) occuper(traceDuLien(schema, lien, a, b, ecarts.get(lien.id) ?? 0, route));
    }
  }
  return routes;
}

/** Sous un équipement, la place de son nom et de son adresse avant le premier palier ; puis l'écart entre deux paliers. */
const SOUS_LE_NOM = 72;
const PAS_PALIERS = 14;
/** Entre deux rangées plus proches que cela, pas de peigne : le palier n'aurait pas sa place. */
const RANGEES_PROCHES = 110;
/** De côté : à au moins cette distance, à l'horizontale, de l'équipement réseau où le câble arrive. */
const COTE_LOIN = 150;

/**
 * Les routes en peigne (51B) : pour chaque paire d'équipements de deux rangées, un Z dont le palier est juste sous
 * l'équipement du haut. Les équipements d'une même rangée ont chacun leur palier, de gauche à droite ; les câbles qui
 * arrivent sur un même équipement s'y posent côte à côte, dans l'ordre de ceux d'où ils viennent.
 */
function peignesDe(paires: string[], parId: ReadonlyMap<string, Equipement>): Map<string, Route> {
  const liaisons = paires.flatMap((cle) => {
    const [idP = "", idQ = ""] = cle.split("|");
    const [p, q] = [parId.get(idP), parId.get(idQ)];
    if (!p || !q) return [];
    const [haut, bas] = p.position.y < q.position.y ? [p, q] : [q, p];
    // Un serveur ou un stockage posé à côté du cœur, un peu au-dessus : son câble part à l'horizontale et descend sur lui.
    const deCote = definition(bas.type).categorie === "reseau" && !["reseau", "contexte"].includes(definition(haut.type).categorie) && Math.abs(haut.position.x - bas.position.x) >= COTE_LOIN;
    if (!deCote && Math.abs(p.position.y - q.position.y) < RANGEES_PROCHES) return [];
    return [{ cle, haut, bas, hautEnPremier: haut === p, deCote }];
  });
  const routes = new Map<string, Route>();
  for (const { cle, haut, bas, hautEnPremier } of liaisons.filter((l) => l.deCote)) {
    const sens = Math.sign(bas.position.x - haut.position.x);
    // Au départ : le câble du cœur le plus lointain passe au-dessus de l'autre. À l'arrivée : celui de l'équipement le
    // plus haut se pose le plus près du milieu du cœur, pour ne couper aucun autre.
    const coeurs = liaisons.filter((l) => l.deCote && l.haut === haut).map((l) => l.bas).sort((a, b) => Math.abs(b.position.x - haut.position.x) - Math.abs(a.position.x - haut.position.x));
    const depart = Math.round((coeurs.indexOf(bas) - (coeurs.length - 1) / 2) * 10);
    const voisins = liaisons.filter((l) => l.deCote && l.bas === bas && Math.sign(bas.position.x - l.haut.position.x) === sens).map((l) => l.haut).sort((a, b) => a.position.y - b.position.y || a.id.localeCompare(b.id));
    const arrivee = -sens * (8 + 7 * voisins.indexOf(haut));
    routes.set(cle, hautEnPremier ? { forme: "l-horizontal", depart, arrivee } : { forme: "l-vertical", depart: arrivee, arrivee: depart });
  }
  const rangees0 = liaisons.filter((l) => !l.deCote);
  const parX = (a: Equipement, b: Equipement) => a.position.x - b.position.x || a.id.localeCompare(b.id);
  // Les paliers : un par équipement du haut, étagés dans sa rangée.
  const paliers = new Map<string, number>();
  const rangees = new Map<number, Equipement[]>();
  for (const { haut } of rangees0) {
    const rangee = rangees.get(Math.round(haut.position.y)) ?? [];
    if (!rangee.includes(haut)) rangees.set(Math.round(haut.position.y), [...rangee, haut]);
  }
  for (const rangee of rangees.values()) {
    const pas = rangee.length > 1 ? Math.min(PAS_PALIERS, 28 / (rangee.length - 1)) : 0;
    rangee.sort(parX).forEach((e, k) => paliers.set(e.id, Math.round(e.position.y + SOUS_LE_NOM + k * pas)));
  }
  for (const { cle, haut, bas, hautEnPremier } of rangees0) {
    const venus = rangees0.filter((l) => l.bas === bas).map((l) => l.haut).sort(parX);
    const largeur = boiteDe(bas, 0).x1 - boiteDe(bas, 0).x0;
    const pas = venus.length > 1 ? Math.min(10, (largeur - 8) / (venus.length - 1)) : 0;
    const arrivee = Math.round((venus.indexOf(haut) - (venus.length - 1) / 2) * pas);
    routes.set(cle, { forme: "z-vertical", depart: hautEnPremier ? 0 : arrivee, arrivee: hautEnPremier ? arrivee : 0, palier: paliers.get(haut.id) as number });
  }
  return routes;
}

/** Boîte d'un segment, élargie de `marge`. */
const boiteSegment = ([a, b]: Segment, marge: number): Boite => ({
  x0: Math.min(a.x, b.x) - marge,
  y0: Math.min(a.y, b.y) - marge,
  x1: Math.max(a.x, b.x) + marge,
  y1: Math.max(a.y, b.y) + marge,
});

/** Objets rangés par cases de 120 px, parcourus d'après une zone. */
class Repartition<T> {
  private cases = new Map<number, { objet: T; vu: number }[]>();
  private passage = 0;

  /** Appelle `action` pour chaque case de la boîte (clé numérique : x, y décalés). */
  private static cases(b: Boite, action: (cle: number) => void): void {
    const c = 120;
    const [x0, x1] = [Math.floor(b.x0 / c), Math.floor(b.x1 / c)];
    const [y0, y1] = [Math.floor(b.y0 / c), Math.floor(b.y1 / c)];
    for (let x = x0; x <= x1; x++)
      for (let y = y0; y <= y1; y++) action((x + 50_000) * 100_000 + (y + 50_000));
  }

  ajouter(b: Boite, objet: T): void {
    const entree = { objet, vu: 0 };
    Repartition.cases(b, (cle) => {
      const liste = this.cases.get(cle);
      if (liste) liste.push(entree);
      else this.cases.set(cle, [entree]);
    });
  }

  /** Chaque objet dont une case touche la zone, une seule fois. */
  parcourir(zone: Boite, action: (objet: T) => void): void {
    const passage = ++this.passage;
    Repartition.cases(zone, (cle) => {
      for (const entree of this.cases.get(cle) ?? []) {
        if (entree.vu === passage) continue;
        entree.vu = passage;
        action(entree.objet);
      }
    });
  }
}

/** Écart entre deux câbles ordinaires, et entre deux traits d'un même faisceau (les ports d'un agrégat). */
const PAS_CABLES = 16;
export const PAS_FAISCEAU = 8;
/** Traits dessinés au plus pour un seul câble (un agrégat de nombreux ports reste lisible). */
const BRINS_MAX = 8;

/**
 * Faisceau d'un câble d'agrégat de liens : les câbles de même `cle` entre deux mêmes équipements
 * partagent un cercle ; `brins` est le nombre de traits du câble (un par port de son agrégat).
 */
export type Faisceau = { cle: string; brins: number };

/**
 * Les faisceaux des agrégats de liens. Un agrégat n'a qu'un câble au modèle, qui vaut pour tous ses
 * ports : il se dessine en autant de traits, sous un cercle. Un trunk n'est pas un agrégat : sans
 * agrégat, des câbles en trunk restent des câbles ordinaires, annotés. Des câbles au tracé différent
 * (droit ou coudé, palier, points de passage) ne partagent pas de cercle.
 */
export function faisceauxDe(schema: Schema, liens: Lien[]): Map<string, Faisceau> {
  const agregatDuLien = (lien: Lien) => {
    const [a, b] = [agregatDe(schema, lien.a), agregatDe(schema, lien.b)];
    if (!a && !b) return null;
    return {
      cle: `a:${a?.id ?? ""}:${b?.id ?? ""}`,
      ports: Math.max(a?.membres.length ?? 0, b?.membres.length ?? 0),
    };
  };
  const cables = new Map<string, number>();
  for (const lien of liens) {
    const agregat = agregatDuLien(lien);
    if (agregat) cables.set(agregat.cle, (cables.get(agregat.cle) ?? 0) + 1);
  }
  const faisceaux = new Map<string, Faisceau>();
  for (const lien of liens) {
    const agregat = agregatDuLien(lien);
    if (!agregat) continue;
    const trace = [
      estCoude(schema, lien) ? "c" : "d",
      lien.palier ? `${lien.palier.axe}${lien.palier.position}` : "",
      lien.points.length > 0 ? lien.id : "",
    ].join("|");
    faisceaux.set(lien.id, {
      cle: `${agregat.cle}|${trace}`,
      brins: cables.get(agregat.cle) === 1 ? Math.max(1, Math.min(BRINS_MAX, agregat.ports)) : 1,
    });
  }
  return faisceaux;
}

/**
 * Écart de chaque câble droit parmi ceux qui relient deux mêmes équipements : 16 px entre deux câbles,
 * 8 px entre deux traits d'un même faisceau (`faisceaux` : les agrégats, dont les traits se serrent
 * sous leur cercle ; chaque faisceau est regroupé à la place de son premier câble).
 */
export function ecartsParalleles(liens: Lien[], faisceaux?: Map<string, Faisceau>): Map<string, number> {
  const paires = new Map<string, Lien[]>();
  for (const lien of liens) {
    if (lien.points.length > 0) continue;
    const [x, y] = [lien.a.equipement, lien.b.equipement].sort();
    const cle = `${x}|${y}`;
    paires.set(cle, [...(paires.get(cle) ?? []), lien]);
  }
  const ecarts = new Map<string, number>();
  for (const groupe of paires.values()) {
    if (groupe.length < 2) continue;
    const cleDe = (lien: Lien) => faisceaux?.get(lien.id)?.cle;
    const ordonnes = groupe.flatMap((lien, i) => {
      const cle = cleDe(lien);
      if (cle === undefined) return [lien];
      return groupe.findIndex((l) => cleDe(l) === cle) === i ? groupe.filter((l) => cleDe(l) === cle) : [];
    });
    // Le centre de chaque câble, de proche en proche ; le tout est ensuite centré sur l'axe de la paire.
    const centres: number[] = [];
    let curseur = 0;
    ordonnes.forEach((lien, i) => {
      const avant = ordonnes[i - 1];
      if (avant)
        curseur += cleDe(lien) !== undefined && cleDe(lien) === cleDe(avant) ? PAS_FAISCEAU : PAS_CABLES;
      const largeur = ((faisceaux?.get(lien.id)?.brins ?? 1) - 1) * PAS_FAISCEAU;
      centres.push(curseur + largeur / 2);
      curseur += largeur;
    });
    ordonnes.forEach((lien, i) => {
      // Même sens pour tous (sinon la normale s'inverse avec le sens du lien).
      const sens = lien.a.equipement <= lien.b.equipement ? 1 : -1;
      ecarts.set(lien.id, ((centres[i] as number) - curseur / 2) * sens);
    });
  }
  return ecarts;
}

export const cheminDe = (points: Point[]): string =>
  points.map((p, i) => `${i === 0 ? "M" : "L"}${p.x.toFixed(1)} ${p.y.toFixed(1)}`).join(" ");

/** Position d'un libellé de port, près du bout `de` d'un tracé. */
export function prochePorte(trace: Point[], depuisDebut: boolean): Point {
  const a = depuisDebut ? trace[0] : trace.at(-1);
  const b = depuisDebut ? trace[1] : trace.at(-2);
  if (!a || !b) return a ?? { x: 0, y: 0 };
  const longueur = Math.hypot(b.x - a.x, b.y - a.y) || 1;
  // Vers le bas, le nom et l'adresse de l'équipement occupent la place : la pastille s'écarte.
  const versLeBas = b.y - a.y > Math.abs(b.x - a.x);
  const t = Math.min(0.45, (versLeBas ? 44 : 20) / longueur);
  return { x: a.x + (b.x - a.x) * t, y: a.y + (b.y - a.y) * t };
}

/** Milieu d'un tracé (pour le nom d'un lien). */
export function milieu(trace: Point[]): Point {
  if (trace.length === 0) return { x: 0, y: 0 };
  const longueurs = trace
    .slice(1)
    .map((p, i) => Math.hypot(p.x - (trace[i] as Point).x, p.y - (trace[i] as Point).y));
  let reste = longueurs.reduce((a, b) => a + b, 0) / 2;
  for (let i = 0; i < longueurs.length; i++) {
    const l = longueurs[i] as number;
    if (reste <= l) {
      const a = trace[i] as Point;
      const b = trace[i + 1] as Point;
      const t = l === 0 ? 0 : reste / l;
      return { x: a.x + (b.x - a.x) * t, y: a.y + (b.y - a.y) * t };
    }
    reste -= l;
  }
  return trace.at(-1) as Point;
}

/** Équipements masqués : ceux hébergés par un hôte replié. */
export function masques(schema: Schema): Set<string> {
  const replies = new Set(schema.equipements.filter((e) => e.replie).map((e) => e.id));
  const caches = new Set<string>();
  const groupesReplies = schema.groupes.filter((g) => g.replie);
  for (const g of groupesReplies) for (const m of g.membres) caches.add(m);
  let change = true;
  while (change) {
    change = false;
    for (const r of schema.relations) {
      if (r.genre !== "hebergement") continue;
      if ((replies.has(r.de) || caches.has(r.de)) && !caches.has(r.vers)) {
        caches.add(r.vers);
        change = true;
      }
    }
  }
  return caches;
}

/** Flèche des relations, ombre et reflet des tuiles (partagés par l'aperçu et le canevas). */
export const DEFINITIONS = [
  '<marker id="fleche" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse"><path d="M0 0 10 5 0 10z" fill="#6b6578"/></marker>',
  '<filter id="ombre" x="-20%" y="-20%" width="140%" height="150%"><feDropShadow dx="0" dy="1.5" stdDeviation="1.6" flood-color="#000000" flood-opacity="0.28"/></filter>',
  DEFINITIONS_ILLUSTRATIONS,
].join("");

export type Cadre = { x: number; y: number; largeur: number; hauteur: number };

/** Cadre de tout ce qui est dessiné (pavés, noms, groupes, annotations, points de passage). */
export function cadreDuSchema(schema: Schema, marge = 40): Cadre {
  const xs: number[] = [];
  const ys: number[] = [];
  for (const e of schema.equipements) {
    const cote = coteDe(e);
    xs.push(e.position.x - Math.max(COTE, cote), e.position.x + Math.max(COTE, cote));
    ys.push(e.position.y - cote / 2, e.position.y + cote / 2 + 34);
    // Un nom placé à la main loin de son équipement reste dans le cadre.
    if (e.pose) {
      const b = occupationDuBloc(e, true);
      xs.push(b.x0, b.x1);
      ys.push(b.y0, b.y1);
    }
  }
  for (const g of schema.groupes) {
    xs.push(g.position.x, g.position.x + g.taille.largeur);
    ys.push(g.position.y - 6, g.position.y + g.taille.hauteur);
  }
  for (const n of schema.annotations) {
    const c = cadreAnnotation(n);
    xs.push(c.x, c.x + c.largeur);
    ys.push(c.y, c.y + c.hauteur);
  }
  for (const l of [...schema.liens, ...schema.relations]) {
    for (const p of l.points) {
      xs.push(p.x);
      ys.push(p.y);
    }
  }
  if (xs.length === 0) return { x: 0, y: 0, largeur: 400, hauteur: 200 };
  const x = Math.min(...xs) - marge;
  const y = Math.min(...ys) - marge;
  return { x, y, largeur: Math.max(...xs) + marge - x, hauteur: Math.max(...ys) + marge - y };
}

/** Lignes d'une annotation, coupées à sa largeur. */
export function lignes(texte: string, largeur: number): string[] {
  const parLigne = Math.max(8, Math.floor(largeur / 7));
  const resultat: string[] = [];
  for (const paragraphe of texte.split("\n")) {
    let ligne = "";
    for (const mot of paragraphe.split(/\s+/).filter(Boolean)) {
      if (ligne && `${ligne} ${mot}`.length > parLigne) {
        resultat.push(ligne);
        ligne = mot;
      } else ligne = ligne ? `${ligne} ${mot}` : mot;
    }
    resultat.push(ligne);
  }
  return resultat;
}

/** Adresse affichée sous un équipement : sa gestion, sinon sa première adresse. */
export function adresseAffichee(equipement: Equipement): string {
  if (equipement.gestion?.adresse) return equipement.gestion.adresse;
  const premiere = equipement.interfaces.flatMap((i) => i.adresses)[0];
  return premiere ? `${premiere.adresse}${premiere.prefixe !== undefined ? `/${premiere.prefixe}` : ""}` : "";
}

const texteSvg = (x: number, y: number, contenu: string, attributs = ""): string =>
  `<text x="${x.toFixed(1)}" y="${y.toFixed(1)}" ${attributs}>${echapper(contenu)}</text>`;

/** Le contenu d'un texte fait de morceaux (34A) : chaque champ dans son `tspan`, que la page des dessins retrouve. */
const contenuDesMorceaux = (morceaux: Morceau[]): string =>
  morceaux
    .map((m) =>
      typeof m === "string" ? echapper(m) : `<tspan data-champ="${echapper(m.champ)}">${echapper(texteDuMorceau(m))}</tspan>`,
    )
    .join("");

/** Un texte fait de morceaux, comme `texteSvg` le ferait du texte entier. */
const texteDeMorceaux = (x: number, y: number, morceaux: Morceau[], attributs = ""): string =>
  `<text x="${x.toFixed(1)}" y="${y.toFixed(1)}" ${attributs}>${contenuDesMorceaux(morceaux)}</text>`;

function dessinerGroupe(g: Groupe): string {
  const couleur = g.couleur ?? "var(--graphique-1, #7f4ea8)";
  return [
    `<rect x="${g.position.x}" y="${g.position.y}" width="${g.taille.largeur}" height="${g.taille.hauteur}" rx="10" fill="${couleur}" fill-opacity="0.06" stroke="${couleur}" stroke-dasharray="6 4"/>`,
    texteSvg(g.position.x + 10, g.position.y + 18, g.nom, `fill="${TEXTE}" font-size="13" font-weight="600"`),
  ].join("");
}

export const estZone = (n: Annotation): boolean => n.forme === "rectangle" || n.forme === "ellipse";

/** Une forme (37C) : rectangle, ellipse, nuage ou cylindre, avec son texte au milieu. */
export const estForme = (n: Pick<Annotation, "forme">): boolean =>
  n.forme === "boite" || n.forme === "ovale" || n.forme === "nuage" || n.forme === "cylindre";

/** Une image (37C), de fond ou objet. */
export const estImage = (n: Pick<Annotation, "forme">): boolean => n.forme === "image";

/** L'image de fond d'une page : sous tout, verrouillée. */
export const estFond = (n: Pick<Annotation, "forme" | "fond">): boolean => n.forme === "image" && n.fond === true;

/** Une image de fond verrouillée (53E) : les clics la traversent, elle ne se déplace ni ne se redimensionne. */
export const estVerrouillee = (n: Pick<Annotation, "forme" | "fond" | "libre">): boolean => estFond(n) && n.libre !== true;

/** Ce qui se redimensionne par ses poignées : les zones, les formes, les images objets et le fond déverrouillé. */
export const seRedimensionne = (n: Annotation): boolean => estZone(n) || estForme(n) || (estImage(n) && !estVerrouillee(n));

/** Ce qui se dessine sous les câbles : les zones, les formes et les images. */
export const sousLesCables = (n: Annotation): boolean => estZone(n) || estForme(n) || estImage(n);

/** La taille d'une forme ou d'une image sans taille écrite. */
const LARGEUR_FORME = 160;
const HAUTEUR_FORME = 100;

/** Le chemin d'un nuage dans son cadre. */
function cheminNuage(x: number, y: number, l: number, h: number): string {
  const p = (u: number, v: number) => `${(x + u * l).toFixed(1)} ${(y + v * h).toFixed(1)}`;
  return [
    `M${p(0.25, 0.86)}`,
    `C${p(0.06, 0.86)} ${p(0.02, 0.58)} ${p(0.18, 0.5)}`,
    `C${p(0.12, 0.26)} ${p(0.36, 0.14)} ${p(0.48, 0.28)}`,
    `C${p(0.56, 0.06)} ${p(0.86, 0.1)} ${p(0.82, 0.38)}`,
    `C${p(1.02, 0.4)} ${p(1.02, 0.86)} ${p(0.78, 0.86)}`,
    "Z",
  ].join(" ");
}

/** Le dessin d'une forme : son contour, son remplissage, et son texte au milieu (centré, coupé à sa largeur). */
function dessinerForme(n: Annotation): string {
  const l = n.largeur ?? LARGEUR_FORME;
  const h = n.hauteur ?? HAUTEUR_FORME;
  const { x, y } = n.position;
  const couleur = n.couleur ?? "#4b5563";
  const fond = n.remplissage ? `fill="${n.remplissage}" fill-opacity="0.22"` : `fill="${SURFACE}"`;
  const trait = `stroke="${couleur}" stroke-width="1.8"`;
  let figure: string;
  let haut = y;
  if (n.forme === "ovale") figure = `<ellipse cx="${x + l / 2}" cy="${y + h / 2}" rx="${l / 2}" ry="${h / 2}" ${fond} ${trait}/>`;
  else if (n.forme === "nuage") figure = `<path d="${cheminNuage(x, y, l, h)}" ${fond} ${trait}/>`;
  else if (n.forme === "cylindre") {
    const r = Math.min(h / 5, 18);
    haut = y + r;
    figure = [
      `<path d="M${x} ${y + r} A${l / 2} ${r} 0 0 1 ${x + l} ${y + r} V${y + h - r} A${l / 2} ${r} 0 0 1 ${x} ${y + h - r} Z" ${fond} ${trait}/>`,
      `<path d="M${x} ${y + r} A${l / 2} ${r} 0 0 0 ${x + l} ${y + r}" fill="none" ${trait}/>`,
    ].join("");
  } else figure = `<rect x="${x}" y="${y}" width="${l}" height="${h}" rx="6" ${fond} ${trait}/>`;
  const contenu = n.texte ? lignes(n.texte, l - 12).slice(0, 8) : [];
  const milieuY = (haut + y + h) / 2;
  const premiere = milieuY - ((contenu.length - 1) * 16) / 2 + 4.5;
  return [
    figure,
    ...contenu.map((ligne, i) =>
      texteSvg(x + l / 2, premiere + i * 16, ligne, `text-anchor="middle" fill="${TEXTE}" font-size="13" font-weight="600"`),
    ),
  ].join("");
}

/**
 * Le dessin d'une image (37C), à sa place, avec son opacité ; une description la nomme pour le lecteur d'écran. Une
 * image pas encore lue ne se dessine pas (le canevas montre son cadre). `inverser` : le thème est sombre et l'image
 * demande à s'inverser (un plan noir sur blanc) ; seul le canevas le demande, un fichier exporté reste en clair.
 */
export function dessinerImage(n: Annotation, inverser = false): string {
  const image = imageDe(n.fichier);
  if (!image) return "";
  const l = n.largeur ?? LARGEUR_FORME;
  const h = n.hauteur ?? HAUTEUR_FORME;
  const description = n.texte.trim();
  const opacite = n.opacite !== undefined ? ` opacity="${n.opacite}"` : "";
  const filtre = inverser && n.inverser ? ' style="filter: invert(1) hue-rotate(180deg)"' : "";
  const nom = description ? ` role="img" aria-label="${echapper(description)}"` : ' aria-hidden="true"';
  return `<image href="${image.url}" x="${n.position.x}" y="${n.position.y}" width="${l}" height="${h}" preserveAspectRatio="none"${opacite}${filtre}${nom}>${description ? `<title>${echapper(description)}</title>` : ""}</image>`;
}

/** Taille du texte libre. */
const tailleTexte = (n: Annotation) => n.taille ?? 16;

/** Cadre d'une annotation (sélection, cadrage). */
/** Diamètre de la pastille d'une note repliée. */
const PASTILLE_NOTE = 22;

/** Le badge du nom d'une zone, posé sur sa bordure : en haut à gauche d'un rectangle, en haut au milieu d'une ellipse. */
export function badgeDeZone(n: Annotation): Boite | null {
  const nom = n.texte.split("\n")[0] ?? "";
  if (!nom) return null;
  const largeur = nom.length * 7.2 + 16;
  const x = n.forme === "ellipse" ? n.position.x + (n.largeur ?? 240) / 2 - largeur / 2 : n.position.x + 12;
  return { x0: x, y0: n.position.y - 10, x1: x + largeur, y1: n.position.y + 10 };
}

export function cadreAnnotation(n: Annotation): Cadre {
  const forme = n.forme ?? "note";
  if (forme === "fleche") {
    const vers = n.vers ?? { x: n.position.x + 120, y: n.position.y };
    const x = Math.min(n.position.x, vers.x);
    const y = Math.min(n.position.y, vers.y);
    return {
      x: x - 8,
      y: y - 8,
      largeur: Math.abs(vers.x - n.position.x) + 16,
      hauteur: Math.abs(vers.y - n.position.y) + 16,
    };
  }
  if (forme === "rectangle" || forme === "ellipse") {
    return { x: n.position.x, y: n.position.y, largeur: n.largeur ?? 240, hauteur: n.hauteur ?? 160 };
  }
  if (estForme(n) || estImage(n)) {
    return { x: n.position.x, y: n.position.y, largeur: n.largeur ?? LARGEUR_FORME, hauteur: n.hauteur ?? HAUTEUR_FORME };
  }
  if (forme === "texte") {
    const t = tailleTexte(n);
    const contenu = (n.texte || "Texte").split("\n");
    const plusLongue = Math.max(...contenu.map((l) => l.length));
    return {
      x: n.position.x,
      y: n.position.y,
      largeur: Math.max(40, plusLongue * t * 0.58),
      hauteur: contenu.length * t * 1.3 + 4,
    };
  }
  if (n.replie) return { x: n.position.x, y: n.position.y, largeur: PASTILLE_NOTE, hauteur: PASTILLE_NOTE };
  const largeur = n.largeur ?? 200;
  // Le titre de l'encart, puis ses lignes.
  return { x: n.position.x, y: n.position.y, largeur, hauteur: 26 + lignes(n.texte, largeur - 8).length * 17 };
}

/** Dessin SVG d'une annotation ; une zone se dessine sous les câbles, le reste au-dessus. */
export function dessinerAnnotation(n: Annotation, inverser = false): string {
  const forme = n.forme ?? "note";
  if (estForme(n)) return dessinerForme(n);
  if (estImage(n)) return dessinerImage(n, inverser);
  const couleur = n.couleur ?? (forme === "note" ? "" : "#4b5563");
  if (forme === "rectangle" || forme === "ellipse") {
    const l = n.largeur ?? 240;
    const h = n.hauteur ?? 160;
    const figure =
      forme === "rectangle"
        ? `<rect x="${n.position.x}" y="${n.position.y}" width="${l}" height="${h}" rx="8" fill="${couleur}" fill-opacity="0.05" stroke="${couleur}" stroke-width="1.2"/>`
        : `<ellipse cx="${n.position.x + l / 2}" cy="${n.position.y + h / 2}" rx="${l / 2}" ry="${h / 2}" fill="${couleur}" fill-opacity="0.05" stroke="${couleur}" stroke-width="1.2"/>`;
    // Le nom, en badge posé sur la bordure (57B) : il ne prend pas de place dans la zone, et rien ne passe dessus.
    const b = badgeDeZone(n);
    const legende = b
      ? `<rect x="${b.x0}" y="${b.y0}" width="${b.x1 - b.x0}" height="${b.y1 - b.y0}" rx="6" fill="${FOND}" stroke="${couleur}" stroke-width="1.2"/>` +
        texteSvg(b.x0 + 8, b.y1 - 6, n.texte.split("\n")[0] ?? "", `fill="${couleur}" font-size="12" font-weight="700"`)
      : "";
    return figure + legende;
  }
  if (forme === "fleche") {
    const de = n.position;
    const vers = n.vers ?? { x: de.x + 120, y: de.y };
    const l = Math.hypot(vers.x - de.x, vers.y - de.y) || 1;
    const [ux, uy] = [(vers.x - de.x) / l, (vers.y - de.y) / l];
    const base = { x: vers.x - ux * 12, y: vers.y - uy * 12 };
    const pointe = [
      [vers.x, vers.y],
      [base.x - uy * 6, base.y + ux * 6],
      [base.x + uy * 6, base.y - ux * 6],
    ]
      .map(([x, y]) => `${(x ?? 0).toFixed(1)},${(y ?? 0).toFixed(1)}`)
      .join(" ");
    const m = { x: (de.x + vers.x) / 2, y: (de.y + vers.y) / 2 };
    return [
      `<line x1="${de.x}" y1="${de.y}" x2="${base.x.toFixed(1)}" y2="${base.y.toFixed(1)}" stroke="${couleur}" stroke-width="2.5" stroke-linecap="round"/>`,
      `<polygon points="${pointe}" fill="${couleur}"/>`,
      n.texte ? etiquette({ x: m.x, y: m.y - 4 }, n.texte.split("\n")[0] ?? "", 11) : "",
    ].join("");
  }
  if (forme === "texte") {
    const t = tailleTexte(n);
    return (n.texte || "Texte")
      .split("\n")
      .map((ligne, i) =>
        texteSvg(
          n.position.x,
          n.position.y + t + i * t * 1.3,
          ligne,
          `fill="${n.couleur ?? TEXTE}" font-size="${t}" font-weight="600"`,
        ),
      )
      .join("");
  }
  // Une note est un encart (57B) : fond translucide, barre de la couleur de son genre, un titre court ; repliée, une pastille.
  const genre = GENRES_ENCART.find((g) => g.valeur === (n.genre ?? "info")) ?? (GENRES_ENCART[0] as (typeof GENRES_ENCART)[number]);
  const barre = n.genre === "attention" ? AVERTISSEMENT : n.genre === "routage" ? PRINCIPALE : (n.couleur ?? SECONDAIRE);
  const { x, y } = n.position;
  if (n.replie) {
    return (
      `<circle cx="${x + PASTILLE_NOTE / 2}" cy="${y + PASTILLE_NOTE / 2}" r="${PASTILLE_NOTE / 2 - 0.8}" fill="${SURFACE}" stroke="${barre}" stroke-width="1.6"/>` +
      texteSvg(x + PASTILLE_NOTE / 2, y + PASTILLE_NOTE / 2 + 4.5, genre.signe, `text-anchor="middle" fill="${TEXTE}" font-size="12" font-weight="700"`)
    );
  }
  const cadre = cadreAnnotation(n);
  return [
    `<rect x="${x}" y="${y}" width="${cadre.largeur}" height="${cadre.hauteur}" rx="6" fill="${SURFACE}" fill-opacity="0.88" stroke="${BORDURE}"/>`,
    `<rect x="${x}" y="${y}" width="4" height="${cadre.hauteur}" rx="2" fill="${barre}"/>`,
    texteSvg(x + 12, y + 15, genre.nom.toUpperCase(), `fill="${SECONDAIRE}" font-size="10" font-weight="700" letter-spacing="0.5"`),
    ...lignes(n.texte, cadre.largeur - 8).map((ligne, i) => texteSvg(x + 12, y + 33 + i * 17, ligne, `fill="${TEXTE}" font-size="12"`)),
  ].join("");
}

/** Badge « ×2 » d'un stack, en haut à droite de la tuile. */
export const nombreDeMembres = (e: Equipement): number => e.membres.length;

/** Liseré de la couleur du fond autour d'un texte : lisible même sur un câble. */
const LISERE = `stroke="${FOND}" stroke-width="4" stroke-linejoin="round" paint-order="stroke"`;

/** Position du nom (puis de l'adresse) sous l'illustration. */
export const ligneDuNom = (b: Boite, rang: 0 | 1): number => b.y1 + 13 + rang * 14;

/**
 * Le bloc du nom et de l'adresse d'un équipement, à sa place calculée (sous l'illustration) : ce qu'il
 * occupe, et son centre, autour duquel il tourne.
 */
export function blocDuNom(e: Equipement, adresses: boolean): Boite & { cx: number; cy: number } {
  const b = boiteDe(e, 1);
  const adresse = adresses ? adresseAffichee(e) : "";
  const demi = Math.max(e.nom.length * 7.6, adresse.length * 6.8) / 2 + 3;
  const bloc = { x0: e.position.x - demi, y0: b.y1, x1: e.position.x + demi, y1: ligneDuNom(b, adresse ? 1 : 0) + 6 };
  return { ...bloc, cx: e.position.x, cy: (bloc.y0 + bloc.y1) / 2 };
}

/** La transformation SVG du bloc du nom d'un équipement placé ou tourné à la main ; sinon, rien. */
export function transformeDuBloc(e: Equipement, adresses: boolean): string {
  const pose = e.pose;
  if (!pose?.place && !pose?.angle) return "";
  const { cx, cy } = blocDuNom(e, adresses);
  const [dx, dy] = [pose.place?.x ?? 0, pose.place?.y ?? 0];
  return [
    dx || dy ? `translate(${dx} ${dy})` : "",
    pose.angle ? `rotate(${pose.angle} ${cx.toFixed(1)} ${cy.toFixed(1)})` : "",
  ]
    .filter(Boolean)
    .join(" ");
}

/** Ce qu'occupe une boîte tournée de `angle` degrés autour de son centre (la boîte droite qui l'enserre). */
function boiteTournee(b: Boite, angle: number | undefined): Boite {
  if (!angle) return b;
  const r = (angle * Math.PI) / 180;
  const [l, h] = [(b.x1 - b.x0) / 2, (b.y1 - b.y0) / 2];
  const [cx, cy] = [(b.x0 + b.x1) / 2, (b.y0 + b.y1) / 2];
  const dl = Math.abs(l * Math.cos(r)) + Math.abs(h * Math.sin(r));
  const dh = Math.abs(l * Math.sin(r)) + Math.abs(h * Math.cos(r));
  return { x0: cx - dl, y0: cy - dh, x1: cx + dl, y1: cy + dh };
}

/** Ce qu'occupe le bloc du nom d'un équipement, là où il est (placé ou tourné à la main, ou à sa place). */
export function occupationDuBloc(e: Equipement, adresses: boolean): Boite {
  const bloc = blocDuNom(e, adresses);
  const [dx, dy] = [e.pose?.place?.x ?? 0, e.pose?.place?.y ?? 0];
  return boiteTournee({ x0: bloc.x0 + dx, y0: bloc.y0 + dy, x1: bloc.x1 + dx, y1: bloc.y1 + dy }, e.pose?.angle);
}

function dessinerEquipement(e: Equipement, adresses = true, champs?: Champs): string {
  const def = definition(e.type);
  const couleur = couleurDe(e);
  const cote = coteDe(e);
  const x = e.position.x - cote / 2;
  const y = e.position.y - cote / 2;
  const b = boiteDe(e, 0);
  const adresse = adresses ? adresseAffichee(e) : "";
  const bloc = transformeDuBloc(e, adresses);
  const membres = nombreDeMembres(e);
  const statut =
    e.statut !== "actif"
      ? ` (${e.statut === "prevu" ? "prévu" : e.statut === "maintenance" ? "maintenance" : "hors service"})`
      : "";
  // En révision (34A), le nom et l'adresse peuvent être des champs : leur texte n'est dessiné que dévoilé.
  const caches = champs?.equipement(e, adresse) ?? {};
  const nomCache = typeof caches.nom === "object" && caches.nom.cache;
  return [
    `<g${e.statut === "hors-service" ? ' opacity="0.45"' : ""}>`,
    `<title>${echapper(nomCache ? `${def.nom}${statut}` : `${e.nom} — ${def.nom}${statut}`)}</title>`,
    `<g filter="url(#ombre)"${e.statut === "prevu" ? ' opacity="0.55"' : ""}><g transform="translate(${+x.toFixed(2)} ${+y.toFixed(2)}) scale(${+(cote / 64).toFixed(5)})">${illustration(def.icone, couleur)}</g></g>`,
    e.statut === "prevu"
      ? `<rect x="${(b.x0 - 5).toFixed(1)}" y="${(b.y0 - 5).toFixed(1)}" width="${(b.x1 - b.x0 + 10).toFixed(1)}" height="${(b.y1 - b.y0 + 10).toFixed(1)}" rx="8" fill="none" stroke="${SECONDAIRE}" stroke-width="1.5" stroke-dasharray="5 3"/>`
      : "",
    membres > 1
      ? `<rect x="${(b.x1 - 16).toFixed(1)}" y="${(b.y0 - 10).toFixed(1)}" width="24" height="15" rx="7.5" fill="${SURFACE}" stroke="${couleur}" stroke-width="1.5"/>${texteSvg(b.x1 - 4, b.y0 + 1, `×${membres}`, `text-anchor="middle" fill="${couleur}" font-size="10" font-weight="700"`)}`
      : "",
    e.statut === "maintenance"
      ? `<circle cx="${b.x0.toFixed(1)}" cy="${b.y0.toFixed(1)}" r="6" fill="${COULEUR_MAINTENANCE}" stroke="${SURFACE}" stroke-width="2"/>`
      : "",
    bloc ? `<g transform="${bloc}">` : "",
    texteDeMorceaux(
      e.position.x,
      ligneDuNom(b, 0),
      [caches.nom ?? e.nom, statut],
      `text-anchor="middle" fill="${TEXTE}" font-size="13" font-weight="600" ${LISERE}`,
    ),
    adresse
      ? texteDeMorceaux(
          e.position.x,
          ligneDuNom(b, 1),
          [caches.adresse ?? adresse],
          `text-anchor="middle" fill="${SECONDAIRE}" font-size="11" font-family="Cascadia Mono, Consolas, monospace" ${LISERE}`,
        )
      : "",
    bloc ? `</g>` : "",
    `</g>`,
  ].join("");
}

function dessinerTrace(trace: Point[], trait: Trait, fleche = false, chemin?: string): string {
  return `<path d="${chemin ?? cheminDe(trace)}" fill="none" stroke="${trait.couleur}" stroke-width="${trait.epaisseur}"${trait.tirets ? ` stroke-dasharray="${trait.tirets}"` : ""} stroke-linecap="round" stroke-linejoin="round"${fleche ? ' marker-end="url(#fleche)"' : ""}/>`;
}

function etiquette(p: Point, contenu: string, taille = 11): string {
  return dessinerEtiquette({ x: p.x, y: p.y, texte: contenu, taille, genre: "nom" });
}

/**
 * Une étiquette posée sur un câble (D50) : nom de port, nom du câble, VLAN.
 * `x`, `y` : son centre.
 */
export type Etiquette = {
  x: number;
  y: number;
  texte: string;
  taille: number;
  genre: "port" | "nom" | "vlan";
  couleur?: string;
  /** Le texte entier, quand l'étiquette l'abrège (une longue liste de VLAN) : il se lit au survol. */
  titre?: string;
  /** Tournée à la main, en degrés. */
  angle?: number;
  /** Le câble ou la relation qui la porte, et laquelle de ses étiquettes elle est. */
  id?: string;
  cle?: CleEtiquette;
  /** Placée à la main : le point du tracé où elle s'accroche. */
  ancre?: Point;
  /** En révision (34A) : son texte en morceaux, dont des champs ; `texte` est alors ce qui se voit. */
  morceaux?: Morceau[];
  /**
   * Écrite sur plusieurs lignes (45B) : les ports d'un bout de faisceau, un par ligne, dans l'ordre où l'on
   * voit ses câbles. `texte` les dit alors à la suite, séparés d'une virgule.
   */
  lignes?: string[];
};

const largeurDe = (texte: string, taille: number) => texte.length * taille * 0.58 + 10;

/** Hauteur d'une ligne dans une étiquette qui en a plusieurs, et rayon de ses coins. */
const PAS_LIGNE = 12;
export const RAYON_PILE = 8;

/** Le cadre d'une étiquette, droit (avant sa rotation). */
export function cadreEtiquette(e: Etiquette, marge = 1): Boite {
  const l = (e.lignes ? Math.max(...e.lignes.map((t) => largeurDe(t, e.taille))) : largeurDe(e.texte, e.taille)) / 2 + marge;
  const h = (e.lignes ? e.lignes.length * PAS_LIGNE + 6 : e.taille + 6) / 2 + marge;
  return { x0: e.x - l, y0: e.y - h, x1: e.x + l, y1: e.y + h };
}

/** Ce qu'occupe une étiquette, tournée comprise. */
export const boiteEtiquette = (e: Etiquette, marge = 1): Boite => boiteTournee(cadreEtiquette(e, marge), e.angle);

export function dessinerEtiquette(e: Etiquette): string {
  const b = cadreEtiquette(e, 0);
  const contour = e.couleur ?? BORDURE;
  const tournee = e.angle ? ` transform="rotate(${e.angle} ${e.x.toFixed(1)} ${e.y.toFixed(1)})"` : "";
  const attributs = `text-anchor="middle" fill="${e.genre === "vlan" && e.couleur ? e.couleur : SECONDAIRE}" font-size="${e.taille}"${e.genre === "port" ? "" : ' font-weight="600"'}`;
  return [
    e.titre || tournee ? `<g${tournee}>${e.titre ? `<title>${echapper(e.titre)}</title>` : ""}` : "",
    `<rect x="${b.x0.toFixed(1)}" y="${b.y0.toFixed(1)}" width="${(b.x1 - b.x0).toFixed(1)}" height="${(b.y1 - b.y0).toFixed(1)}" rx="${(e.lignes ? RAYON_PILE : (b.y1 - b.y0) / 2).toFixed(1)}" fill="${SURFACE}" stroke="${contour}"${e.couleur ? ' stroke-width="1.5"' : ""}/>`,
    e.lignes
      ? e.lignes
          .map((ligne, i) => texteSvg(e.x, b.y0 + 3 + PAS_LIGNE * (i + 0.5) + e.taille * 0.36, ligne, attributs))
          .join("")
      : texteDeMorceaux(e.x, e.y + e.taille * 0.36, e.morceaux ?? [e.texte], attributs),
    e.titre || tournee ? "</g>" : "",
  ].join("");
}

/** Le point d'un tracé où s'accroche une étiquette placée à la main, et où elle se trouve. */
export function pointDeLaPlace(trace: Point[], place: { t?: number; x: number; y: number }): { ancre: Point; centre: Point } {
  const parcours = parcourir(trace);
  const { p, n } = parcours.a((place.t ?? 0) * parcours.total);
  // Le long du tracé (u) et en travers (n) : u se déduit de la normale.
  const u = { x: n.y, y: -n.x };
  return { ancre: p, centre: { x: p.x + u.x * place.x + n.x * place.y, y: p.y + u.y * place.x + n.y * place.y } };
}

/**
 * La place d'une étiquette posée au point `centre`, accrochée au point le plus proche du tracé : la fraction
 * du tracé où il se trouve, et l'écart du centre à ce point, le long du tracé et en travers.
 */
export function placeSurLeTrace(trace: Point[], centre: Point): { t: number; x: number; y: number } {
  const parcours = parcourir(trace);
  let meilleure = { d: 0, distance: Number.POSITIVE_INFINITY };
  let cumul = 0;
  for (const [i, a] of trace.slice(0, -1).entries()) {
    const b = trace[i + 1] as Point;
    const l = Math.hypot(b.x - a.x, b.y - a.y);
    const s = l ? Math.max(0, Math.min(1, ((centre.x - a.x) * (b.x - a.x) + (centre.y - a.y) * (b.y - a.y)) / (l * l))) : 0;
    const distance = Math.hypot(a.x + (b.x - a.x) * s - centre.x, a.y + (b.y - a.y) * s - centre.y);
    if (distance < meilleure.distance) meilleure = { d: cumul + s * l, distance };
    cumul += l;
  }
  // La fraction arrondie d'abord : le point d'accroche relu est celui qui sert à mesurer l'écart.
  const t = parcours.total ? Math.round((meilleure.d / parcours.total) * 10_000) / 10_000 : 0;
  const { p, n } = parcours.a(t * parcours.total);
  const u = { x: n.y, y: -n.x };
  const [dx, dy] = [centre.x - p.x, centre.y - p.y];
  const dixieme = (v: number) => Math.round(v * 10) / 10;
  return { t, x: dixieme(dx * u.x + dy * u.y), y: dixieme(dx * n.x + dy * n.y) };
}

const chevauche = (a: Boite, b: Boite) => a.x0 < b.x1 && b.x0 < a.x1 && a.y0 < b.y1 && b.y0 < a.y1;
/** Surface commune de deux boîtes. */
const recouvrement = (a: Boite, b: Boite) =>
  Math.max(0, Math.min(a.x1, b.x1) - Math.max(a.x0, b.x0)) *
  Math.max(0, Math.min(a.y1, b.y1) - Math.max(a.y0, b.y0));
/** Un texte d'étiquette trop long, coupé d'un « … » (l'export draw.io le compare au nom qui revient). */
export const abreger = (texte: string, maximum = 28) =>
  texte.length > maximum ? `${texte.slice(0, maximum - 1)}…` : texte;

/** Largeur d'une étiquette de VLAN, en caractères : au-delà, la liste est coupée. */
const VLAN_MAX = 32;

/**
 * Une liste de VLAN trop longue pour son étiquette, coupée après un numéro entier :
 * « Trunk · U 1 · T 10,20,30-40,… ». Le texte entier reste dans le titre de l'étiquette.
 */
export function abregerVlans(texte: string, maximum = VLAN_MAX): string {
  if (texte.length <= maximum) return texte;
  const debut = texte.slice(0, maximum - 1);
  const virgule = debut.lastIndexOf(",");
  return virgule > 0 ? `${debut.slice(0, virgule + 1)}…` : `${debut}…`;
}

/** Où se pose la pastille d'un port, en part de la longueur du câble depuis son bout : à 22 % et à 78 % (51B). */
export const PLACE_DU_PORT = 0.22;

/** Ce qu'il faut étiqueter sur un tracé. */
export type ATaguer = {
  id: string;
  trace: Point[];
  /** Le texte de chaque bout ; plusieurs lignes (séparées d'un retour) pour les ports d'un faisceau écrits en pile. */
  ports?: [string | undefined, string | undefined];
  /**
   * Le débit du câble, en court (« 10G ») : il s'écrit dans la pastille de chaque port, « Gi0/1 · 10G » (51B). Partout
   * où le port se montre, son débit se montre avec lui : jamais l'un sans l'autre faute de place.
   */
  debit?: string;
  /** Sur le badge d'un faisceau écrit en une ligne : le débit de ses câbles, compté (« 4×10G »). */
  debitGroupe?: string;
  nom?: string;
  /** `prefixe` : les ports que cette configuration concerne (45C), écrits devant elle et jamais coupés. */
  vlan?: { texte: string; couleur?: string; prefixe?: string };
  /** Ses étiquettes placées ou tournées à la main. */
  poses?: PosesDuLien;
  /**
   * Le porteur des étiquettes d'un faisceau (44A) : l'axe du faisceau, sa demi-largeur et son cercle. Ses
   * badges de bout se posent hors du faisceau, sa pilule contre le cercle.
   */
  axe?: Point[];
  demi?: number;
  cercle?: Marque;
  /** Son faisceau : les traits de ce faisceau-là ne gênent pas ses propres étiquettes, posées juste à côté. */
  faisceau?: string;
  /**
   * Des câbles parallèles sans agrégat (45A) : les badges de bout se posent en entier après le bord de
   * l'équipement, jamais à cheval sur son icône.
   */
  paralleles?: boolean;
  /**
   * Sa pilule fait partie d'une pile (45C), une par configuration du faisceau : `rang` est sa place dans la
   * pile `cle`, dans l'ordre où l'on voit les câbles. Les pilules d'une pile se posent ensemble.
   */
  pile?: { cle: string; rang: number };
  /**
   * Un brin lu seul dans son faisceau (45D) : ses étiquettes se posent sur lui, jamais à côté, où elles
   * seraient sur le câble voisin.
   */
  surLeTrace?: boolean;
};

/** Un obstacle des étiquettes ; `faisceau` : les traits d'un faisceau, que ses propres étiquettes longent. */
export type Obstacle = Boite & { faisceau?: string };

/** Réglages du placement : zones où aucune étiquette ne se pose, et où ranger celles qui manquent de place. */
export type OptionsDePlacement = {
  /** Les blocs « nom + adresse IP » : une étiquette calculée ne les couvre jamais. */
  interdits?: Boite[];
  /** Si donné, une étiquette qui en chevaucherait une autre y est rangée au lieu d'être montrée. */
  serrees?: Map<string, Etiquette[]>;
};

/** Gêne au-delà de laquelle une étiquette manque de place (surface commune pondérée, en px²). */
const GENE_TOLEREE = 48;

/** Une place possible ; `avec` : les autres étiquettes d'une pile, qui se posent avec elle ou pas du tout. */
type Candidat = { e: Etiquette; cout: number; avec?: Etiquette[] };

/**
 * Places possibles d'une étiquette le long d'un tracé, chacune avec son coût :
 * sur le câble, juste à côté (au-dessus d'un câble horizontal, à droite d'un
 * câble vertical d'abord), puis un cran plus loin. Les moins coûteuses d'abord.
 */
function autourDuTrace(
  parcours: ReturnType<typeof parcourir>,
  distances: { d: number; cout: number }[],
  base: Omit<Etiquette, "x" | "y">,
  demiFaisceau = 0,
  surLeTrace = false,
): Candidat[] {
  const demi = boiteEtiquette({ ...base, x: 0, y: 0 }, 0);
  const candidats: Candidat[] = [];
  for (const { d, cout } of distances) {
    const { p, n } = parcours.a(d);
    // Sur un faisceau, jamais sur ses traits : l'étiquette se pose à côté.
    if (demiFaisceau === 0) candidats.push({ e: { ...base, x: p.x, y: p.y }, cout });
    if (surLeTrace) continue;
    const etendue = Math.abs(n.x) * demi.x1 + Math.abs(n.y) * demi.y1;
    const prefere = n.y < -0.1 || (Math.abs(n.y) <= 0.1 && n.x > 0) ? 1 : -1;
    for (const sens of [prefere, -prefere]) {
      for (const [ecart, surcout] of [
        [demiFaisceau + etendue + 3, demiFaisceau ? 0 : 14],
        [demiFaisceau + 3 * etendue + 10, 120],
        // Plus loin encore, quand un câble court porte déjà ses deux pastilles « port · débit » (51B).
        [demiFaisceau + 5 * etendue + 16, 220],
      ] as const) {
        candidats.push({
          e: { ...base, x: p.x + n.x * sens * ecart, y: p.y + n.y * sens * ecart },
          cout: cout + surcout + (sens === prefere ? 0 : 2),
        });
      }
    }
  }
  return candidats.sort((a, b) => a.cout - b.cout);
}

/**
 * Places de la pilule d'un faisceau : contre son cercle, d'un côté puis de l'autre, puis en glissant le long
 * de l'axe. Jamais sur le cercle, qu'elle cacherait avec les traits.
 */
function contreLeCercle(
  parcours: ReturnType<typeof parcourir>,
  ou: number,
  cercle: Marque,
  base: Omit<Etiquette, "x" | "y">,
): Candidat[] {
  const demi = boiteEtiquette({ ...base, x: 0, y: 0 }, 0);
  const candidats: Candidat[] = [];
  for (const glisse of [0, 8, -8, 16, -16, 24, -24, 32, -32, 48, -48]) {
    const d = ou + glisse;
    if (d < 0 || d > parcours.total) continue;
    const { p, n } = parcours.a(d);
    const etendue = Math.abs(n.x) * demi.x1 + Math.abs(n.y) * demi.y1;
    const prefere = n.y < -0.1 || (Math.abs(n.y) <= 0.1 && n.x > 0) ? 1 : -1;
    for (const sens of [prefere, -prefere]) {
      const ecart = cercle.rx + 3 + etendue;
      candidats.push({
        e: { ...base, x: p.x + n.x * sens * ecart, y: p.y + n.y * sens * ecart },
        cout: Math.abs(glisse) + (sens === prefere ? 0 : 2),
      });
    }
  }
  return candidats;
}

/**
 * Places d'une pile de pilules (45C), à côté de son faisceau : autour du milieu, d'un côté puis de l'autre.
 * Le long d'un faisceau plutôt horizontal, elles s'empilent en travers, la première en haut ; le long d'un
 * faisceau plutôt vertical, elles se suivent de haut en bas, toutes contre lui.
 */
function enPile(
  parcours: ReturnType<typeof parcourir>,
  bases: Omit<Etiquette, "x" | "y">[],
  demiFaisceau: number,
): Candidat[] {
  const candidats: Candidat[] = [];
  const demis = bases.map((base) => boiteEtiquette({ ...base, x: 0, y: 0 }, 0));
  // Le haut de chaque pilule dans la pile, 3 px entre deux, et la hauteur du tout.
  const hauts: number[] = [];
  let hauteur = -3;
  for (const demi of demis) {
    hauts.push(hauteur + 3);
    hauteur += 2 * demi.y1 + 3;
  }
  for (const d of autourDuMilieu(parcours.total)) {
    const { p, n } = parcours.a(d);
    const couche = Math.abs(n.y) >= Math.abs(n.x);
    const prefere = n.y < -0.1 || (Math.abs(n.y) <= 0.1 && n.x > 0) ? 1 : -1;
    for (const sens of [prefere, -prefere]) {
      const dessus = n.y * sens < 0;
      const es = bases.map((base, rang) => {
        const demi = demis[rang] as Boite;
        const haut = hauts[rang] as number;
        const ecart = demiFaisceau + Math.abs(n.x) * demi.x1 + Math.abs(n.y) * demi.y1 + 3;
        // En travers : la dernière pilule contre le faisceau quand la pile est au-dessus de lui, la première
        // quand elle est en dessous. Le long : la pile centrée sur le point.
        const glisse = couche
          ? dessus
            ? haut + 2 * demi.y1 - hauteur
            : haut
          : haut + demi.y1 - hauteur / 2;
        return { ...base, x: p.x + n.x * sens * ecart, y: p.y + n.y * sens * ecart + glisse };
      });
      const [premiere, ...avec] = es;
      if (premiere)
        candidats.push({ e: premiere, avec, cout: Math.abs(d - parcours.total / 2) + (sens === prefere ? 0 : 2) });
    }
  }
  return candidats;
}

/**
 * Place les étiquettes (D50, D51) sans qu'elles se chevauchent ni couvrent un
 * équipement ou son nom. Une pastille de port part du bout de son câble et
 * glisse le long du tracé ; faute de place, elle se met à côté du câble, puis
 * un peu plus loin. Nom et VLAN : autour du milieu, puis de côté. Faute de
 * place libre, la moins recouverte (couvrir un nom, qui la cacherait, coûte
 * plus que frôler une autre étiquette).
 */
export function placerEtiquettes(
  elements: ATaguer[],
  obstacles: Obstacle[],
  options: OptionsDePlacement = {},
): Map<string, Etiquette[]> {
  const poses: Boite[] = [];
  const resultat = new Map<string, Etiquette[]>();
  const interdits = options.interdits ?? [];
  const choisir = (tous: Candidat[], faisceau?: string): { choix: Candidat; gene: number } | undefined => {
    // Une candidate, et celles de sa pile : elles se posent ensemble.
    const ensemble = (c: Candidat) => (c.avec ? [c.e, ...c.avec] : [c.e]);
    // Aucune place ne couvre un nom ni une adresse IP : ces candidates sont écartées d'emblée.
    const candidats = interdits.length
      ? tous.filter(
          (c) =>
            !ensemble(c).some((e) => {
              const b = boiteEtiquette(e, 1);
              return interdits.some((i) => chevauche(i, b));
            }),
        )
      : tous;
    if (candidats.length === 0) return undefined;
    // Seuls comptent les obstacles et étiquettes proches des candidates.
    const boites = candidats.map((c) => ensemble(c).map((e) => boiteEtiquette(e, 2)));
    const zone = boites.flat().reduce((z, b) => ({
      x0: Math.min(z.x0, b.x0),
      y0: Math.min(z.y0, b.y0),
      x1: Math.max(z.x1, b.x1),
      y1: Math.max(z.y1, b.y1),
    }));
    const proches = obstacles.filter((o) => chevauche(o, zone) && (o.faisceau === undefined || o.faisceau !== faisceau));
    const posees = poses.filter((o) => chevauche(o, zone));
    let meilleur: Candidat | undefined;
    let moindre = Number.POSITIVE_INFINITY;
    for (const [k, c] of candidats.entries()) {
      let gene = 0;
      for (const b of boites[k] as Boite[]) {
        for (const o of proches) gene += 3 * recouvrement(b, o);
        for (const o of posees) gene += 2 * recouvrement(b, o);
      }
      if (gene === 0) return { choix: c, gene };
      if (gene < moindre) {
        moindre = gene;
        meilleur = c;
      }
    }
    return meilleur ? { choix: meilleur, gene: moindre } : undefined;
  };
  const poser = (id: string, e: Etiquette | undefined, gene = 0) => {
    if (!e) return;
    // Faute de place, elle attend le survol de son câble : elle ne gêne alors pas les suivantes.
    if (options.serrees && gene > GENE_TOLEREE) {
      options.serrees.set(id, [...(options.serrees.get(id) ?? []), e]);
      return;
    }
    poses.push(boiteEtiquette(e, 2));
    resultat.set(id, [...(resultat.get(id) ?? []), e]);
  };
  // Ce qu'il y a à étiqueter, dans l'ordre : les ports d'abord (au plus près des équipements, en suivant le
  // tracé même coudé), puis noms et VLAN autour du milieu.
  type Aplacer = {
    el: ATaguer;
    cle: CleEtiquette;
    base: Omit<Etiquette, "x" | "y">;
    distances: (parcours: ReturnType<typeof parcourir>) => { d: number; cout: number }[];
  };
  const aPlacer: Aplacer[] = [];
  for (const el of elements) {
    for (const [rang, texte] of (el.ports ?? []).entries()) {
      if (!texte) continue;
      // Les ports d'un bout de faisceau écrits en pile (45B) : une ligne par câble, dans l'ordre où on les voit.
      // Le débit suit le port, après lui : le nom se coupe s'il le faut, jamais le débit.
      const enPile = texte.includes("\n");
      const debit = enPile ? el.debit : (el.debitGroupe ?? el.debit);
      const suite = debit ? ` · ${debit}` : "";
      const lignes = texte.split("\n").map((ligne) => ligne + suite);
      const base: Omit<Etiquette, "x" | "y"> =
        lignes.length > 1
          ? { texte: lignes.join(", "), taille: 10, genre: "port", lignes }
          : // Le badge d'un faisceau s'écrit en entier (« Po12 (G1/0/1–4) »), jamais coupé d'un « … ».
            { texte: (el.axe || el.cercle ? texte : abreger(texte, 22)) + suite, taille: 10, genre: "port" };
      aPlacer.push({
        el,
        cle: rang === 0 ? "port-a" : "port-b",
        base,
        distances: ({ total, a }) => {
          const fin = Math.max(10, Math.min(total * 0.45, 160));
          const distances: { d: number; cout: number }[] = [];
          // Passé la moitié du câble, la pastille se rapprocherait de l'autre bout : plus coûteux.
          // Au-delà, une pastille n'appartiendrait plus visiblement à son bout.
          const loin = Math.max(8, Math.min(total - 8, fin + 140));
          // Le badge de câbles parallèles part en entier après le bord de l'équipement (45A).
          let debut = 8;
          if (el.paralleles) {
            const { n } = a(rang === 0 ? 0 : total);
            const demi = boiteEtiquette({ ...base, x: 0, y: 0 }, 0);
            debut = Math.min(loin, 7 + Math.abs(n.y) * demi.x1 + Math.abs(n.x) * demi.y1);
          }
          // À 22 % du câble depuis son bout (51B), jamais au milieu, où les mailles se croisent : la place libre la
          // plus proche de ce point, d'un côté ou de l'autre.
          const cible = Math.max(debut, Math.min(loin, total * PLACE_DU_PORT));
          for (let d = debut; d <= loin; d += 4)
            distances.push({ d: rang === 0 ? d : total - d, cout: Math.abs(d - cible) + Math.max(0, d - fin) * 2 });
          return distances.sort((x, y) => x.cout - y.cout);
        },
      });
    }
  }
  for (const el of elements) {
    for (const [genre, texte, couleur] of [
      ["nom", el.nom, undefined],
      ["vlan", el.vlan?.texte, el.vlan?.couleur],
    ] as const) {
      if (!texte) continue;
      const court = genre === "vlan" ? abregerVlans(texte) : abreger(texte);
      // Les ports d'une configuration (45C) s'écrivent devant elle, en entier : seule la liste des VLAN se coupe.
      const prefixe = genre === "vlan" && el.vlan?.prefixe ? `${el.vlan.prefixe} : ` : "";
      aPlacer.push({
        el,
        cle: genre,
        base: {
          texte: prefixe + court,
          taille: genre === "nom" ? 11 : 10,
          genre,
          ...(couleur ? { couleur } : {}),
          ...(court !== texte ? { titre: prefixe + texte } : {}),
        },
        distances: ({ total }) => autourDuMilieu(total).map((d) => ({ d, cout: Math.abs(d - total / 2) })),
      });
    }
  }
  const pose = (a: Aplacer): PoseEtiquette | undefined => a.el.poses?.[a.cle];
  // Les étiquettes placées à la main d'abord, là où elles ont été posées : les autres s'écartent d'elles.
  for (const a of aPlacer) {
    const place = pose(a)?.place;
    if (!place) continue;
    const { ancre, centre } = pointDeLaPlace(a.el.trace, place);
    const angle = pose(a)?.angle;
    poser(a.el.id, { ...a.base, ...centre, ...(angle ? { angle } : {}), id: a.el.id, cle: a.cle, ancre });
  }
  // Tournée seulement : elle garde sa place calculée, la place qu'il lui faut tournée.
  const baseDe = (a: Aplacer) => {
    const angle = pose(a)?.angle;
    return { ...a.base, ...(angle ? { angle } : {}), id: a.el.id, cle: a.cle };
  };
  const enPileDe = (a: Aplacer) => (a.cle === "vlan" && !pose(a)?.place ? a.el.pile : undefined);
  const piles = new Set<string>();
  for (const a of aPlacer) {
    if (pose(a)?.place) continue;
    const axe = a.el.axe ?? a.el.trace;
    const parcours = parcourir(axe);
    const pile = enPileDe(a);
    if (pile) {
      // Les pilules d'une pile (45C) se posent ensemble, à la première rencontrée : toutes, ou aucune.
      if (piles.has(pile.cle)) continue;
      piles.add(pile.cle);
      const siennes = aPlacer
        .filter((x) => enPileDe(x)?.cle === pile.cle)
        .sort((x, y) => (enPileDe(x)?.rang ?? 0) - (enPileDe(y)?.rang ?? 0));
      const ensemble = choisir(enPile(parcours, siennes.map(baseDe), a.el.demi ?? 0), a.el.faisceau);
      for (const [rang, e] of [ensemble?.choix.e, ...(ensemble?.choix.avec ?? [])].entries())
        poser((siennes[rang] as Aplacer).el.id, e, ensemble?.gene);
      continue;
    }
    const base = baseDe(a);
    const autour = autourDuTrace(parcours, a.distances(parcours), base, a.el.demi ?? 0, a.el.surLeTrace);
    const cercle = a.cle === "vlan" ? a.el.cercle : undefined;
    const choix = choisir(
      cercle
        ? [
            ...contreLeCercle(parcours, placeSurLeTrace(axe, cercle).t * parcours.total, cercle, base),
            ...autour.map((c) => ({ ...c, cout: c.cout + 200 })),
          ]
        : autour,
      a.el.faisceau,
    );
    poser(a.el.id, choix?.choix.e, choix?.gene);
  }
  return resultat;
}

/** Distances du milieu vers les bouts (8 px de pas, 240 px au plus de part et d'autre). */
function autourDuMilieu(total: number): number[] {
  const distances = [total / 2];
  for (let pas = 8; pas < Math.min(total / 2 - 12, 240); pas += 8)
    distances.push(total / 2 - pas, total / 2 + pas);
  return distances;
}

/** Un tracé parcouru à distance donnée de son début : le point et la normale du segment. */
function parcourir(trace: Point[]) {
  const longueurs = trace
    .slice(1)
    .map((p, i) => Math.hypot(p.x - (trace[i]?.x ?? 0), p.y - (trace[i]?.y ?? 0)));
  const total = longueurs.reduce((a, b) => a + b, 0);
  const a = (d: number): { p: Point; n: Point } => {
    let reste = Math.max(0, Math.min(total, d));
    for (let i = 0; i < longueurs.length; i++) {
      const l = longueurs[i] ?? 0;
      const debut = trace[i] as Point;
      const fin = trace[i + 1] as Point;
      if (reste <= l || i === longueurs.length - 1) {
        const t = l ? reste / l : 0;
        const n = l ? { x: -(fin.y - debut.y) / l, y: (fin.x - debut.x) / l } : { x: 0, y: -1 };
        return { p: { x: debut.x + (fin.x - debut.x) * t, y: debut.y + (fin.y - debut.y) * t }, n };
      }
      reste -= l;
    }
    return { p: trace[0] ?? { x: 0, y: 0 }, n: { x: 0, y: -1 } };
  };
  return { total, a };
}

/** L'annotation VLAN d'un câble : son texte, et la couleur du VLAN déclaré pour un câble en accès. */
export type AnnotationVlan = { texte: string; couleur?: string };

/** Un câble qui s'annote de son mode VLAN : en trunk, ou en accès avec son VLAN. */
export const sAnnoteDeSonVlan = (schema: Schema, lien: Lien): boolean =>
  estTrunk(schema, lien) || vlanDAcces(schema, lien) !== undefined;

/** L'annotation VLAN d'un câble, la sienne, qu'un câble parallèle dise la même ou non. */
export function annotationDuLien(schema: Schema, lien: Lien): AnnotationVlan | undefined {
  const acces = estTrunk(schema, lien) ? undefined : vlanDAcces(schema, lien);
  if (acces === undefined) return estTrunk(schema, lien) ? { texte: texteTrunk(schema, lien) } : undefined;
  const couleur = schema.vlans.find((v) => v.numero === acces)?.couleur;
  return { texte: texteAcces(acces), ...(couleur ? { couleur } : {}) };
}

/**
 * Les annotations VLAN des câbles, par câble : « Trunk · U 1 · T 10,20 » pour un trunk, « Access · U 30 »
 * pour un câble en accès qui a son VLAN. Des câbles parallèles aux mêmes VLAN n'en portent qu'une, sur le
 * premier ; s'ils diffèrent, chacun a la sienne. Un agrégat a la sienne (un seul câble au modèle, un seul
 * réglage VLAN).
 */
export function annotationsDeVlan(schema: Schema, liens: Lien[]): Map<string, AnnotationVlan> {
  const paires = new Map<string, { lien: Lien; annotation: AnnotationVlan }[]>();
  const annotations = new Map<string, AnnotationVlan>();
  for (const lien of liens) {
    const annotation = annotationDuLien(schema, lien);
    if (!annotation) continue;
    if (enAgregat(schema, lien)) {
      annotations.set(lien.id, annotation);
      continue;
    }
    const cle = [lien.a.equipement, lien.b.equipement].sort().join("|");
    paires.set(cle, [...(paires.get(cle) ?? []), { lien, annotation }]);
  }
  for (const groupe of paires.values()) {
    const memes = groupe.every((g) => g.annotation.texte === groupe[0]?.annotation.texte);
    for (const [rang, g] of groupe.entries()) if (!memes || rang === 0) annotations.set(g.lien.id, g.annotation);
  }
  return annotations;
}

/** VLAN d'un câble, d'après la configuration de l'un de ses bouts (son agrégat, sinon son port). */
export function vlanDuLien(schema: Schema, lien: Lien): { texte: string; couleur?: string } | undefined {
  for (const bout of [lien.a, lien.b]) {
    const texte = texteVlan(schema, configDuBout(schema, bout));
    if (texte) return texte;
  }
  return undefined;
}

/**
 * Repère d'un agrégat de liens (D51) : l'ellipse qui enserre ses câbles, en travers du tracé. `rx` est son
 * demi-axe en travers des câbles, `ry` le long. Le cercle n'a pas de libellé ; un trunk, lui, s'annote.
 */
export type Marque = { x: number; y: number; angle: number; rx: number; ry: number };

/**
 * Le cercle d'un faisceau, posé sur le tracé de son axe : `etendue` est la distance entre ses deux traits
 * extrêmes. Il se met au milieu du tracé si c'est sur un segment droit, loin d'un coude ; sinon au milieu
 * du plus long segment.
 */
export function marqueDeFaisceau(trace: Point[], etendue = 0): Marque {
  const rx = Math.max(12, etendue / 2 + 8);
  const ry = 5;
  const segments = segmentsDe(trace).map(([a, b]) => ({ a, b, l: Math.hypot(b.x - a.x, b.y - a.y) }));
  const poser = (s: (typeof segments)[number], d: number): Marque => {
    const t = s.l ? d / s.l : 0;
    // L'angle de la normale du segment : le grand axe de l'ellipse est en travers du câble.
    const angle = s.l ? (Math.atan2(s.b.x - s.a.x, -(s.b.y - s.a.y)) * 180) / Math.PI : -90;
    return { x: s.a.x + (s.b.x - s.a.x) * t, y: s.a.y + (s.b.y - s.a.y) * t, angle, rx, ry };
  };
  const premier = segments[0];
  if (!premier) return { x: trace[0]?.x ?? 0, y: trace[0]?.y ?? 0, angle: -90, rx, ry };
  // Place qu'il faut de part et d'autre : le cercle, et un peu d'air avant le coude.
  const garde = ry + 9;
  let reste = segments.reduce((n, s) => n + s.l, 0) / 2;
  for (const s of segments) {
    if (reste <= s.l) {
      if (segments.length === 1 || (reste >= garde && s.l - reste >= garde)) return poser(s, reste);
      break;
    }
    reste -= s.l;
  }
  const long = segments.reduce((m, s) => (s.l > m.l ? s : m), premier);
  return poser(long, long.l / 2);
}

export const dessinerMarque = (m: Marque, couleur: string): string =>
  `<ellipse cx="${m.x.toFixed(1)}" cy="${m.y.toFixed(1)}" rx="${m.rx}" ry="${m.ry}" transform="rotate(${m.angle.toFixed(1)} ${m.x.toFixed(1)} ${m.y.toFixed(1)})" fill="none" stroke="${couleur}" stroke-width="1.6"/>`;

const boiteMarque = (m: Marque): Boite => ({
  x0: m.x - m.rx - 1,
  y0: m.y - m.rx - 1,
  x1: m.x + m.rx + 1,
  y1: m.y + m.rx + 1,
});

/** Ce qu'occupent les traits d'un faisceau, en carrés le long de son axe (obstacles des étiquettes). */
function emprisesDuFaisceau(axe: Point[], demi: number): Boite[] {
  const parcours = parcourir(axe);
  const pas = Math.max(8, demi * 2);
  const boites: Boite[] = [];
  for (let d = pas / 2; d < parcours.total; d += pas) {
    const { p } = parcours.a(d);
    boites.push({ x0: p.x - demi - 1, y0: p.y - demi - 1, x1: p.x + demi + 1, y1: p.y + demi + 1 });
  }
  return boites;
}

/** Épaisseur au plus des traits d'un faisceau qui en compte plusieurs : serrés, ils restent distincts. */
const EPAISSEUR_FAISCEAU = 2.4;
/** Ce que la légende dit du cercle. */
export const LEGENDE_CERCLE = "Cercle : agrégat de liens";

/** Ce qui est affiché : les choix du schéma, sinon ceux de la vue. */
export function affichageDe(schema: Pick<Schema, "affichage">, v: Vue): Affichage {
  const choix = schema.affichage ?? {};
  return {
    ports: choix.ports ?? v.ports,
    vlans: choix.vlans ?? v.vlans,
    adresses: choix.adresses ?? true,
    nomsCables: choix.nomsCables ?? true,
    annotations: choix.annotations ?? true,
    zones: choix.zones ?? true,
    flux: choix.flux ?? true,
    debitFaisceaux: choix.debitFaisceaux ?? false,
  };
}

/** Ce qu'occupent un équipement et son nom (obstacles des étiquettes). */
export function occupationDe(e: Equipement, adresses: boolean): Boite[] {
  const b = boiteDe(e, 1);
  const badge: Boite[] =
    e.membres.length > 1 ? [{ x0: b.x1 - 17, y0: b.y0 - 11, x1: b.x1 + 9, y1: b.y0 + 6 }] : [];
  return [...badge, b, occupationDuBloc(e, adresses)];
}

/** Les chemins des câbles à angle (57A) : coins arrondis, ponts entre eux. Les autres câbles ne sont pas touchés. */
function arrondirLesCoudes(liens: MiseEnPage["liens"]): void {
  const coudes = liens.filter((l) => l.coude);
  const traits = coudes.flatMap((l, k) => (l.brins ?? [l.trace]).map((trace) => ({ trace, k })));
  const ponts = pontsDesTraces(
    traits.map((t) => t.trace),
    traits.map((t) => t.k),
  );
  coudes.forEach((l, k) => {
    l.chemins = traits.flatMap((t, i) => (t.k === k ? [cheminArrondi(t.trace, ponts[i])] : []));
  });
}

export type MiseEnPage = {
  /**
   * `trace` : l'axe du câble (étiquettes, prise du pointeur) ; `brins` : ses traits, s'il en a plusieurs
   * (un par port de son agrégat) ; `cercle` : le repère de l'agrégat, porté par le premier câble du
   * faisceau ; `coude` : tracé à angle droit ; `route` : sa route, s'il n'a pas de point de passage.
   */
  liens: {
    lien: Lien;
    trace: Point[];
    trait: Trait;
    coude: boolean;
    /** Tracé courbe (37C) : le canevas en montre la poignée de courbure. */
    courbe: boolean;
    route?: Route;
    brins?: Point[][];
    /**
     * Un câble à angle (57A) : le chemin SVG de chacun de ses traits (un par brin, sinon un seul), coins arrondis,
     * avec un pont là où il enjambe un autre câble à angle. Absent pour un câble droit ou courbe.
     */
    chemins?: string[];
    cercle?: Marque;
    /**
     * Le tracé d'avant l'éventail (46A), quand le câble en a un : ses coins sont ceux de sa route, sans les deux
     * points que l'éventail ajoute à un bout. Le canevas s'en sert pour savoir quel segment on saisit.
     */
    ossature?: Point[];
  }[];
  /** `fleche` : relation orientée (une paire haute disponibilité n'en a pas). */
  relations: { relation: Relation; trace: Point[]; trait: Trait; nom: string; fleche: boolean; courbe: boolean }[];
  etiquettes: Map<string, Etiquette[]>;
  /**
   * Dans l'éditeur seulement : les étiquettes qui manquent de place en « Épuré » et « Équilibré ». Elles ne se
   * montrent qu'au survol ou à la sélection de leur câble. Un aperçu ou un export n'en a pas : il dessine tout.
   */
  auSurvol: Map<string, Etiquette[]>;
  /**
   * Les câbles parallèles sans agrégat regroupés (45A), chacun avec la clé de son faisceau : leurs badges de
   * bout et leurs pilules sont au faisceau, portés par l'un d'eux ; seul le nom d'un câble reste à lui.
   */
  paralleles: Map<string, string>;
  affichage: Affichage;
  densite: Densite;
};

/** Tracés et étiquettes d'un schéma : la même mise en page à l'écran et à l'export (D50). */
export function mettreEnPage(
  schema: Schema,
  v: Vue,
  caches: Set<string>,
  sauf?: string,
  /**
   * `survol` : l'éditeur, où une étiquette qui manque de place peut attendre le survol de son câble.
   * `sansParalleles` : chaque câble garde ses étiquettes (en révision, où un port caché est un champ à lui).
   */
  options: { survol?: boolean; sansParalleles?: boolean } = {},
): MiseEnPage {
  const affichage = affichageDe(schema, v);
  const debitFaisceaux = affichage.debitFaisceaux;
  const densite = densiteDe(schema);
  const [epure, detaille] = [densite === "epure", densite === "detaille"];
  const parId = new Map(schema.equipements.map((e) => [e.id, e]));
  const visibles = liensVisibles(schema, v).filter(
    (l) => !caches.has(l.a.equipement) && !caches.has(l.b.equipement) && l.id !== sauf,
  );
  const faisceaux = faisceauxDe(schema, visibles);
  const ecarts = ecartsParalleles(visibles, faisceaux);
  // La demi-largeur de chaque faisceau de câbles parallèles, traits d'agrégat compris : s'il est plus large que
  // le côté de l'icône, ses câbles s'y posent en éventail (46A).
  const demiTraits = (l: Lien) => (((faisceaux.get(l.id)?.brins ?? 1) - 1) * PAS_FAISCEAU) / 2;
  const paireDe = (l: Lien) => [l.a.equipement, l.b.equipement].sort().join("|");
  const largeurs = new Map<string, number>();
  for (const l of visibles) {
    if (l.points.length > 0) continue;
    const cle = paireDe(l);
    largeurs.set(cle, Math.max(largeurs.get(cle) ?? 0, Math.abs(ecarts.get(l.id) ?? 0) + demiTraits(l)));
  }
  const routes = choisirRoutes(
    schema,
    visibles,
    schema.equipements.filter((e) => !caches.has(e.id)),
    ecarts,
    faisceaux,
  );
  const liens: MiseEnPage["liens"] = [];
  // Une interface partagée par plusieurs câbles (un nuage) n'a qu'une pastille.
  const nommees = new Set<string>();
  const portUnique = (bout: Lien["a"]) => {
    const cle = `${bout.equipement}/${bout.interface}`;
    if (nommees.has(cle)) return undefined;
    nommees.add(cle);
    // Bout d'un agrégat : son nom et ses ports (« Trk1 · 1/1,2/1 »).
    return texteAgregat(schema, bout) ?? interfaceDe(schema, bout)?.nom;
  };
  const aTaguer: ATaguer[] = [];
  const elements = new Map<string, ATaguer>();
  const marques: Obstacle[] = [];
  // Le trunk, et le câble en accès qui a son VLAN, s'annotent sur le câble dans toutes les vues, sauf si le
  // schéma masque les VLAN des câbles.
  const annotationsVlan =
    schema.affichage?.vlans !== false ? annotationsDeVlan(schema, visibles) : new Map<string, AnnotationVlan>();
  // Ce qu'un câble écrit de son VLAN, d'après son annotation : en « Épuré », le badge court d'un trunk seulement.
  const vlanAffiche = (lien: Lien, annotation: AnnotationVlan | undefined): AnnotationVlan | undefined => {
    // Une seule étiquette par câble : celle du mode (trunk, accès) tient lieu d'étiquette de VLAN.
    const court = epure && (enAgregat(schema, lien) || (estTrunk(schema, lien) && annotation !== undefined));
    return epure
      ? court
        ? { texte: badgeCourt(schema, lien, schema.affichage?.vlans !== false) ?? "" }
        : undefined
      : sAnnoteDeSonVlan(schema, lien)
        ? annotation
        : affichage.vlans
          ? vlanDuLien(schema, lien)
          : undefined;
  };
  // Les câbles d'un même agrégat : ils partagent un cercle.
  const grappes = new Map<string, { rang: number; lien: Lien; ecart: number; brins: number }[]>();
  for (const lien of visibles) {
    const a = parId.get(lien.a.equipement);
    const b = parId.get(lien.b.equipement);
    if (!a || !b) continue;
    const ecart = ecarts.get(lien.id) ?? 0;
    const faisceau = faisceaux.get(lien.id);
    // Un câble qui a des points de passage suit sa propre route : seuls ses traits comptent.
    const demi = lien.points.length > 0 ? demiTraits(lien) : (largeurs.get(paireDe(lien)) ?? 0);
    const courbe = estCourbe(schema, lien);
    const tracer = (e: number) => traceDuLien(schema, lien, a, b, e, routes.get(lien.id));
    const ossature = tracer(ecart);
    const trace = enEventail(tracer, a, b, ecart, demi, courbe);
    // Un agrégat : un trait par port, de part et d'autre de l'axe du câble.
    const brins =
      faisceau && faisceau.brins > 1
        ? Array.from({ length: faisceau.brins }, (_, k) =>
            enEventail(tracer, a, b, ecart + (k - (faisceau.brins - 1) / 2) * PAS_FAISCEAU, demi, courbe),
          )
        : undefined;
    if (faisceau) {
      const cle = `${[lien.a.equipement, lien.b.equipement].sort().join("|")}|${faisceau.cle}`;
      grappes.set(cle, [
        ...(grappes.get(cle) ?? []),
        { rang: liens.length, lien, ecart, brins: faisceau.brins },
      ]);
    }
    // Route d'un câble coudé sans point de passage : le canevas en coulisse le palier (D53).
    const coude = estCoude(schema, lien);
    const route =
      coude && lien.points.length === 0
        ? (routeDuPalier(lien) ?? routes.get(lien.id) ?? routeParDefaut(a.position, b.position))
        : undefined;
    liens.push({
      lien,
      trace,
      trait: traitDuLien(lien),
      coude,
      courbe,
      ...(route ? { route } : {}),
      ...(brins ? { brins } : {}),
      ...(trace.length === ossature.length && trace.every((p, i) => p.x === ossature[i]?.x && p.y === ossature[i]?.y)
        ? {}
        : { ossature }),
    });
    // Le réglage propre au câble passe avant la densité du schéma (44D) : « Épuré » tait les interfaces,
    // « Détaillé » les montre toutes, avec le nom et la note du câble, qu'il est seul à écrire.
    const libelles = lien.libelles;
    const ports = libelles
      ? libelles === "ports" || libelles === "tout"
      : !epure && (affichage.ports || (detaille && schema.affichage?.ports !== false));
    const nom = libelles ? libelles === "nom" || libelles === "tout" : detaille && affichage.nomsCables;
    const texteDuNom = [lien.nom, detaille ? lien.description : ""].filter(Boolean).join(" · ");
    const vlan = vlanAffiche(lien, annotationsVlan.get(lien.id));
    // En révision, la pastille d'un port caché est un champ : elle ne dit que le nom du port.
    const debit = ports && !options.sansParalleles ? debitCourt(debitDuLien(schema, lien)) : "";
    const element: ATaguer = {
      id: lien.id,
      trace,
      ...(lien.poses ? { poses: lien.poses } : {}),
      ...(ports
        ? {
            ports: [portUnique(lien.a), portUnique(lien.b)] as [string | undefined, string | undefined],
          }
        : {}),
      ...(debit ? { debit } : {}),
      ...(nom && texteDuNom ? { nom: texteDuNom } : {}),
      ...(vlan?.texte ? { vlan } : {}),
    };
    aTaguer.push(element);
    elements.set(lien.id, element);
  }
  // Le cercle de chaque faisceau, sur son axe, assez large pour entourer tous ses traits.
  for (const [cle, grappe] of grappes) {
    const premier = grappe[0];
    const entree = premier ? liens[premier.rang] : undefined;
    const a = premier ? parId.get(premier.lien.a.equipement) : undefined;
    const b = premier ? parId.get(premier.lien.b.equipement) : undefined;
    if (!premier || !entree || !a || !b) continue;
    // Dans le sens du premier câble (l'écart d'un câble tracé dans l'autre sens est de signe opposé).
    const direct = premier.lien.a.equipement <= premier.lien.b.equipement;
    const sens = (l: Lien) => (l.a.equipement <= l.b.equipement === direct ? 1 : -1);
    const bords = grappe.flatMap((g) => {
      const demi = ((g.brins - 1) * PAS_FAISCEAU) / 2;
      return [g.ecart * sens(g.lien) - demi, g.ecart * sens(g.lien) + demi];
    });
    const [bas, haut] = [Math.min(...bords), Math.max(...bords)];
    // L'axe du faisceau, sans l'éventail de ses bouts (46A) : son cercle et ses étiquettes ne bougent pas.
    const axe =
      grappe.length === 1
        ? (entree.ossature ?? entree.trace)
        : traceDuLien(schema, premier.lien, a, b, (bas + haut) / 2, routes.get(premier.lien.id));
    entree.cercle = marqueDeFaisceau(axe, haut - bas);
    marques.push(boiteMarque(entree.cercle));
    // Les traits d'un faisceau large : l'étiquette d'un autre câble ne s'y pose pas.
    if (haut - bas > 0)
      marques.push(...emprisesDuFaisceau(axe, (haut - bas) / 2).map((b) => ({ ...b, faisceau: cle })));
    // Les étiquettes du faisceau (44A) : le premier câble les porte toutes, une fois ; ses badges de bout
    // se posent hors des traits, sa pilule contre le cercle.
    // Tout ce qui s'écrit sur un câble du faisceau se pose à côté de ses traits, jamais dessus.
    for (const g of grappe) {
      const membre = elements.get(g.lien.id);
      if (!membre) continue;
      membre.axe = axe;
      membre.demi = (haut - bas) / 2;
      membre.faisceau = cle;
    }
    const porteur = elements.get(premier.lien.id);
    if (porteur) {
      porteur.cercle = entree.cercle;
      if (grappe.length > 1) {
        const boutDe = (bout: Lien["a"]) =>
          texteAgregat(schema, bout) ??
          plages(
            grappe
              .map((g) => (g.lien.a.equipement === bout.equipement ? g.lien.a : g.lien.b))
              .map((x) => interfaceDe(schema, x)?.nom)
              .filter((n): n is string => Boolean(n)),
          );
        if (porteur.ports) porteur.ports = [boutDe(premier.lien.a), boutDe(premier.lien.b)];
        // Un seul débit pour le badge de l'agrégat : celui de tous ses câbles, ou aucun s'ils diffèrent.
        if (grappe.some((g) => elements.get(g.lien.id)?.debit !== porteur.debit)) delete porteur.debit;
      }
      // Compté, si le schéma le demande : « Po12 (G1/0/1–4) · 4×10G ». Sinon le badge d'un agrégat ne dit que ses ports.
      const nombre = grappe.reduce((n, g) => n + g.brins, 0);
      if (nombre > 1 && !debitFaisceaux) delete porteur.debit;
      if (porteur.debit && nombre > 1) porteur.debitGroupe = `${nombre}×${porteur.debit}`;
      if (grappe.length > 1) {
        for (const g of grappe.slice(1)) {
          const membre = elements.get(g.lien.id);
          if (!membre) continue;
          if (!porteur.vlan && membre.vlan) porteur.vlan = membre.vlan;
          delete membre.ports;
          delete membre.vlan;
        }
      }
    }
    // Plusieurs traits sous un même cercle : affinés, pour rester distincts.
    if (haut - bas > 0)
      for (const g of grappe) {
        const e = liens[g.rang];
        if (e) e.trait = { ...e.trait, epaisseur: Math.min(e.trait.epaisseur, EPAISSEUR_FAISCEAU) };
      }
  }
  // Des câbles parallèles sans agrégat (rangée 45) : un badge par bout, une pilule par configuration. Là où la vue
  // montre les interfaces seulement : ailleurs (mode simplifié, vue logique, ports masqués par le schéma), chaque
  // câble garde sa pilule sur lui, sans nom de port devant.
  const paralleles = new Map<string, string>();
  const cotes = new Map<string, { rang: number; lien: Lien; ecart: number }[]>();
  for (const [rang, { lien }] of options.sansParalleles || !affichage.ports ? [] : liens.entries()) {
    // Ceux que le plan dessine déjà côte à côte : mêmes équipements, même tracé, sans point de passage.
    if (faisceaux.has(lien.id) || lien.points.length > 0 || lien.a.equipement === lien.b.equipement) continue;
    const cle = [
      "p",
      ...[lien.a.equipement, lien.b.equipement].sort(),
      formeDuLien(schema, lien),
      lien.palier ? `${lien.palier.axe}${lien.palier.position}` : "",
      lien.courbure ?? "",
    ].join("|");
    cotes.set(cle, [...(cotes.get(cle) ?? []), { rang, lien, ecart: ecarts.get(lien.id) ?? 0 }]);
  }
  for (const [cle, tous] of cotes) {
    // Un câble qui a son propre réglage « Libellés », ou un port déplacé à la main, garde ses étiquettes. Le
    // premier porte les badges du faisceau : les déplacer ne l'en sort pas.
    const membres = tous
      .filter((g) => !g.lien.libelles)
      .filter((g, i) => i === 0 || !(g.lien.poses?.["port-a"] || g.lien.poses?.["port-b"]));
    const premier = membres[0];
    const porteur = premier ? elements.get(premier.lien.id) : undefined;
    const a = premier ? parId.get(premier.lien.a.equipement) : undefined;
    const b = premier ? parId.get(premier.lien.b.equipement) : undefined;
    if (membres.length < 2 || !premier || !porteur || !a || !b) continue;
    // Dans le sens du premier câble (l'écart d'un câble tracé dans l'autre sens est de signe opposé).
    const memeSens = (l: Lien) => l.a.equipement === premier.lien.a.equipement;
    const decalages = membres.map((g) => g.ecart * (memeSens(g.lien) ? 1 : -1));
    const [bas, haut] = [Math.min(...decalages), Math.max(...decalages)];
    const axe = traceDuLien(schema, premier.lien, a, b, (bas + haut) / 2, routes.get(premier.lien.id));
    const [debut, suivant, avant, fin] = [axe[0], axe[1], axe.at(-2), axe.at(-1)];
    if (!debut || !suivant || !avant || !fin) continue;
    const demi = (haut - bas) / 2;
    // L'étiquette d'un autre câble ne se pose pas sur les traits du faisceau.
    marques.push(...emprisesDuFaisceau(axe, demi).map((boite) => ({ ...boite, faisceau: cle })));
    for (const g of tous) {
      const element = elements.get(g.lien.id);
      if (element) element.faisceau = cle;
    }
    for (const g of membres) {
      const element = elements.get(g.lien.id);
      if (!element) continue;
      element.axe = axe;
      element.demi = demi;
      element.paralleles = true;
      paralleles.set(g.lien.id, cle);
    }
    // L'ordre où l'on voit les câbles, à un endroit du faisceau : de haut en bas, ou de gauche à droite là où
    // il est plutôt vertical.
    const vertical = (p: Point, q: Point) => Math.abs(q.y - p.y) > Math.abs(q.x - p.x);
    const ranger = (ou: (trace: Point[], direct: boolean) => Point | undefined, enColonne: boolean) =>
      membres
        .map((g) => {
          const p = ou(liens[g.rang]?.trace ?? [], memeSens(g.lien));
          return { g, v: (enColonne ? p?.x : p?.y) ?? 0 };
        })
        .sort((x, y) => x.v - y.v)
        .map((x) => x.g);
    const ordres = [
      ranger((trace, direct) => (direct ? trace[0] : trace.at(-1)), vertical(debut, suivant)),
      ranger((trace, direct) => (direct ? trace.at(-1) : trace[0]), vertical(avant, fin)),
    ] as const;
    const boutDe = (l: Lien, k: number) => (memeSens(l) === (k === 0) ? l.a : l.b);
    const nomDe = (l: Lien, k: number) => interfaceDe(schema, boutDe(l, k))?.nom ?? "";
    if (porteur.ports) {
      const noms = ordres.map((ordre, k) => ordre.map((g) => nomDe(g.lien, k)).filter(Boolean));
      const suites = noms.map(suiteDe);
      const anciens = membres.map((g) => ({ lien: g.lien, ports: elements.get(g.lien.id)?.ports }));
      porteur.ports = [0, 1].map((k) => {
        // Une seule interface pour tous ces câbles (un nuage) : sa pastille, si aucun autre câble ne l'a déjà.
        if (new Set(membres.map((g) => boutDe(g.lien, k).interface)).size === 1)
          return anciens.map((x) => x.ports?.[memeSens(x.lien) ? k : 1 - k]).find(Boolean);
        // Une suite continue s'écrit en plage ; deux suites en sens inverse se croisent : celle qui descend
        // s'écrit en pile (45B). Tout autre ordre : en pile, une ligne par câble.
        const compact = suites[k] === "montante" || (suites[k] === "descendante" && suites[1 - k] !== "montante");
        return (compact ? plages(noms[k] ?? []) : (noms[k] ?? []).join("\n")) || undefined;
      }) as [string | undefined, string | undefined];
      // Un seul débit pour le badge du faisceau : celui de tous ses câbles, ou aucun s'ils diffèrent.
      // Et seulement si le schéma le demande (« Débit des faisceaux »).
      if (!debitFaisceaux || membres.some((g) => elements.get(g.lien.id)?.debit !== porteur.debit)) delete porteur.debit;
      else if (porteur.debit) porteur.debitGroupe = `${membres.length}×${porteur.debit}`;
      for (const g of membres.slice(1)) delete elements.get(g.lien.id)?.ports;
    }
    // Les pilules : une par configuration, dans l'ordre où l'on voit les câbles au milieu du faisceau.
    const parcours = parcourir(axe);
    const { n } = parcours.a(parcours.total / 2);
    const auMilieu = ranger((trace) => milieu(trace), Math.abs(n.x) > Math.abs(n.y));
    const annoter = schema.affichage?.vlans !== false;
    const propre = (l: Lien) => {
      const vlan = vlanAffiche(l, annoter ? annotationDuLien(schema, l) : undefined);
      return vlan?.texte ? vlan : undefined;
    };
    const configurations: { signature: string; vlan?: AnnotationVlan; cables: Lien[] }[] = [];
    for (const g of auMilieu) {
      const vlan = propre(g.lien);
      const signature = vlan ? `${vlan.texte}|${vlan.couleur ?? ""}` : "";
      let configuration = configurations.find((c) => c.signature === signature);
      if (!configuration) {
        configuration = { signature, ...(vlan ? { vlan } : {}), cables: [] };
        configurations.push(configuration);
      }
      configuration.cables.push(g.lien);
    }
    // Les ports se lisent comme le plan : le bout de gauche d'abord, ou celui du haut.
    const [d1, d2] = (vertical(debut, fin) ? debut.y <= fin.y : debut.x <= fin.x) ? [0, 1] : [1, 0];
    const prefixeDe = (cables: Lien[]) => {
      const bouts = cables.map((l) => [nomDe(l, d1), nomDe(l, d2)] as const);
      return bouts.every(([x, y]) => x === y)
        ? plages(bouts.map(([x]) => x).filter(Boolean))
        : bouts.map(([x, y]) => (x === y || !x || !y ? x || y : `${x} ↔ ${y}`)).join(", ");
    };
    for (const g of membres) {
      const element = elements.get(g.lien.id);
      if (element) delete element.vlan;
    }
    const ecrites = configurations.filter((c) => c.vlan);
    for (const [rang, configuration] of ecrites.entries()) {
      // La pilule est au premier câble de sa configuration, dans l'ordre du schéma : la déplacer ne change rien d'autre.
      const sien = membres.find((g) => configuration.cables.includes(g.lien));
      const element = sien ? elements.get(sien.lien.id) : undefined;
      if (!element || !configuration.vlan) continue;
      const prefixe = configurations.length > 1 ? prefixeDe(configuration.cables) : "";
      element.vlan = { ...configuration.vlan, ...(prefixe ? { prefixe } : {}) };
      if (ecrites.length > 1) element.pile = { cle, rang };
    }
    // Un câble resté hors du faisceau dit son VLAN lui-même : la pilule du faisceau ne parle pas pour lui.
    for (const g of tous) {
      const element = membres.includes(g) ? undefined : elements.get(g.lien.id);
      const vlan = element ? propre(g.lien) : undefined;
      if (element && vlan) element.vlan = vlan;
    }
  }
  // Une relation entre deux équipements déjà reliés par des câbles droits passe à côté d'eux.
  const paires = new Map<string, number>();
  for (const l of visibles) {
    if (l.points.length > 0) continue;
    const cle = [l.a.equipement, l.b.equipement].sort().join("|");
    paires.set(cle, (paires.get(cle) ?? 0) + 1);
  }
  const relations: MiseEnPage["relations"] = [];
  for (const relation of schema.relations) {
    if (!relationVisible(relation, v) || caches.has(relation.de) || caches.has(relation.vers)) continue;
    if (!affichage.flux && RELATIONS_DE_SERVICE.has(relation.genre)) continue;
    const de = parId.get(relation.de);
    const vers = parId.get(relation.vers);
    if (!de || !vers) continue;
    const cables = paires.get([relation.de, relation.vers].sort().join("|")) ?? 0;
    const ecart =
      cables > 0 && relation.points.length === 0
        ? (((cables - 1) / 2) * 16 + 14) * (relation.de <= relation.vers ? 1 : -1)
        : 0;
    const bornes: Bornes = [boiteDe(de), boiteDe(vers)];
    const forme = formeDeRelation(schema, relation);
    const trace =
      forme === "courbe"
        ? traceCourbe(de.position, vers.position, relation.points, ecart, bornes, relation.courbure)
        : forme === "coudee"
          ? traceCoudee(de.position, vers.position, relation.points, ecart, bornes)
          : traceEntre(de.position, vers.position, relation.points, ecart, bornes);
    const nom = nomAffiche(relation);
    const fleche = !RELATIONS_SYMETRIQUES.has(relation.genre);
    relations.push({ relation, trace, trait: traitDeRelation(relation), nom, fleche, courbe: forme === "courbe" });
    if (nom && affichage.nomsCables)
      aTaguer.push({ id: relation.id, trace, nom, ...(relation.poses ? { poses: relation.poses } : {}) });
  }
  // Légendes des zones et noms des groupes : aucune étiquette ne les couvre.
  const legendes: Boite[] = [
    ...(affichage.zones ? schema.annotations.filter((n) => estZone(n) && n.texte) : []).flatMap((n) => {
      const b = badgeDeZone(n);
      return b ? [b] : [];
    }),
    ...schema.groupes.map((g) => ({
      x0: g.position.x + 8,
      y0: g.position.y + 4,
      x1: g.position.x + 12 + (g.nom || "Groupe").length * 8,
      y1: g.position.y + 23,
    })),
  ];
  const obstacles = [
    ...schema.equipements
      .filter((e) => !caches.has(e.id))
      .flatMap((e) => occupationDe(e, affichage.adresses)),
    ...marques,
    ...legendes,
  ];
  // Aucune étiquette ne couvre un nom ni son adresse IP. Dans l'éditeur, hors « Détaillé », celle qui manque de
  // place attend le survol de son câble ; un aperçu ou un export, qu'on ne survole pas, les dessine toutes.
  const auSurvol = new Map<string, Etiquette[]>();
  const etiquettes = placerEtiquettes(aTaguer, obstacles, {
    interdits: schema.equipements
      .filter((e) => !caches.has(e.id))
      .map((e) => occupationDuBloc(e, affichage.adresses)),
    ...(options.survol && !detaille ? { serrees: auSurvol } : {}),
  });
  arrondirLesCoudes(liens);
  return { liens, relations, etiquettes, auSurvol, paralleles, affichage, densite };
}

/**
 * Les étiquettes d'un câble pris seul dans un faisceau de câbles parallèles (45D) : ses deux ports et sa
 * configuration, sur lui, comme s'il était seul entre ses deux équipements. L'éditeur les montre quand on
 * le survole ou qu'on le choisit ; rien d'autre ne bouge.
 */
export function etiquettesDuBrin(schema: Schema, caches: Set<string>, page: MiseEnPage, id: string): Etiquette[] {
  const entree = page.liens.find((l) => l.lien.id === id);
  if (!entree || !page.paralleles.has(id)) return [];
  const { lien, trace } = entree;
  const ports: ATaguer["ports"] =
    schema.affichage?.ports !== false
      ? [interfaceDe(schema, lien.a)?.nom || undefined, interfaceDe(schema, lien.b)?.nom || undefined]
      : undefined;
  const vlan = sAnnoteDeSonVlan(schema, lien)
    ? schema.affichage?.vlans !== false
      ? annotationDuLien(schema, lien)
      : undefined
    : page.affichage.vlans
      ? vlanDuLien(schema, lien)
      : undefined;
  const presents = schema.equipements.filter((e) => !caches.has(e.id));
  const debit = ports ? debitCourt(debitDuLien(schema, lien)) : "";
  const etiquettes = placerEtiquettes(
    [{ id, trace, surLeTrace: true, ...(ports ? { ports } : {}), ...(debit ? { debit } : {}), ...(vlan?.texte ? { vlan } : {}) }],
    presents.flatMap((e) => occupationDe(e, page.affichage.adresses)),
    { interdits: presents.map((e) => occupationDuBloc(e, page.affichage.adresses)) },
  );
  return etiquettes.get(id) ?? [];
}

/** Un cadre agrandi pour contenir aussi ces boîtes (des étiquettes placées à la main loin du reste). */
function elargir(cadre: Cadre, boites: Boite[]): Cadre {
  if (boites.length === 0) return cadre;
  const x0 = Math.floor(Math.min(cadre.x, ...boites.map((b) => b.x0)));
  const y0 = Math.floor(Math.min(cadre.y, ...boites.map((b) => b.y0)));
  const x1 = Math.ceil(Math.max(cadre.x + cadre.largeur, ...boites.map((b) => b.x1)));
  const y1 = Math.ceil(Math.max(cadre.y + cadre.hauteur, ...boites.map((b) => b.y1)));
  return { x: x0, y: y0, largeur: x1 - x0, hauteur: y1 - y0 };
}

/** Ce qu'occupe la pastille d'un renvoi. */
export const boiteDuRenvoi = (r: Renvoi, marge = 0): Boite => ({
  x0: r.centre.x - r.largeur / 2 - marge,
  y0: r.centre.y - r.hauteur / 2 - marge,
  x1: r.centre.x + r.largeur / 2 + marge,
  y1: r.centre.y + r.hauteur / 2 + marge,
});

/** Le trait d'un renvoi : du bord de l'équipement au côté de la pastille qui lui fait face. */
export function traitDuRenvoi(r: Renvoi): [Point, Point] {
  const b = boiteDuRenvoi(r);
  const bout = { x: r.centre.x >= r.depart.x ? b.x0 : b.x1, y: r.centre.y };
  return [bordVers(r.depart, bout), bout];
}

/**
 * Un câble vers une autre page (30A) : un trait en pointillé de l'équipement à une pastille, elle aussi en
 * pointillé, qui dit la page, l'équipement et le port d'en face.
 */
export function dessinerRenvoi(r: Renvoi): string {
  const b = boiteDuRenvoi(r);
  const [debut, fin] = traitDuRenvoi(r);
  return [
    `<g data-renvoi="${echapper(r.lien.id)}">`,
    `<line x1="${debut.x.toFixed(1)}" y1="${debut.y.toFixed(1)}" x2="${fin.x.toFixed(1)}" y2="${fin.y.toFixed(1)}" stroke="${PRINCIPALE}" stroke-width="1.6" stroke-dasharray="5 4" stroke-linecap="round"/>`,
    `<rect x="${b.x0.toFixed(1)}" y="${b.y0.toFixed(1)}" width="${r.largeur.toFixed(1)}" height="${r.hauteur.toFixed(1)}" rx="${(r.hauteur / 2).toFixed(1)}" fill="${SURFACE}" stroke="${PRINCIPALE}" stroke-width="1.4" stroke-dasharray="4 3"/>`,
    texteSvg(r.centre.x, r.centre.y + 3.8, r.texte, `text-anchor="middle" fill="${PRINCIPALE_TEXTE}" font-size="10.5" font-weight="600"`),
    "</g>",
  ].join("");
}

/**
 * Le SVG complet d'un schéma, cadré sur son contenu. Un schéma à plusieurs pages se dessine page par page :
 * `page` (sinon la première), avec ses renvois vers les autres.
 */
/**
 * Le cartouche d'une feuille sortie (52E) : ce que le schéma sait déjà. Il n'est pas un objet du plan : il se pose sous
 * le dessin, à droite, au moment de l'export ou de l'impression. « Établi par » reste un tiret tant qu'on ne l'a pas saisi.
 */
export type Cartouche = { titre: string; sousTitre: string; page: string; date: string; revision?: number; etabliPar?: string };

const HAUTEUR_CARTOUCHE = 42;
const couper = (texte: string, max: number) => (texte.length > max ? `${texte.slice(0, max - 1).trimEnd()}…` : texte);
const largeurDuTexte = (texte: string, taille: number) => Math.ceil(texte.length * taille * 0.6) + 22;

/** Les cases du cartouche, de gauche à droite : le titre d'abord, puis la page, la date, la révision et l'auteur. */
function casesDuCartouche(c: Cartouche): { nom: string; valeur: string; largeur: number }[] {
  return [
    ["PAGE", couper(c.page, 40)],
    ["DATE", c.date],
    ["RÉVISION", c.revision ? String(c.revision) : "—"],
    ["ÉTABLI PAR", couper(c.etabliPar?.trim() || "—", 40)],
  ].map(([nom = "", valeur = ""]) => ({ nom, valeur, largeur: Math.max(largeurDuTexte(nom, 8.5), largeurDuTexte(valeur, 11.5), 64) }));
}

/** Le cartouche dessiné, son coin haut gauche en (x, y) ; `largeur` est celle de `largeurDuCartouche`. */
function dessinerCartouche(c: Cartouche, x: number, y: number): string {
  const titre = couper(c.titre, 48);
  const sousTitre = couper(c.sousTitre, 60);
  const largeurTitre = Math.max(largeurDuTexte(titre, 15), largeurDuTexte(sousTitre, 10.5), 130);
  const cases = casesDuCartouche(c);
  const largeur = largeurTitre + cases.reduce((somme, k) => somme + k.largeur, 0);
  const parties = [
    `<g data-cartouche="">`,
    `<rect x="${x}" y="${y}" width="${largeur}" height="${HAUTEUR_CARTOUCHE}" fill="${SURFACE}" stroke="${TEXTE}" stroke-width="1.2"/>`,
    texteSvg(x + 11, y + 18, titre, `fill="${TEXTE}" font-size="15" font-weight="700"`),
    texteSvg(x + 11, y + 33, sousTitre, `fill="${SECONDAIRE}" font-size="10.5"`),
  ];
  let gauche = x + largeurTitre;
  for (const k of cases) {
    parties.push(
      `<path d="M${gauche} ${y}V${y + HAUTEUR_CARTOUCHE}" stroke="${TEXTE}" stroke-width="1.2"/>`,
      texteSvg(gauche + 11, y + 15, k.nom, `fill="${SECONDAIRE}" font-size="8.5" font-weight="700" letter-spacing="0.5"`),
      texteSvg(gauche + 11, y + 32, k.valeur, `fill="${TEXTE}" font-size="11.5" font-weight="600"`),
    );
    gauche += k.largeur;
  }
  parties.push("</g>");
  return parties.join("");
}

export function largeurDuCartouche(c: Cartouche): number {
  return (
    Math.max(largeurDuTexte(couper(c.titre, 48), 15), largeurDuTexte(couper(c.sousTitre, 60), 10.5), 130) +
    casesDuCartouche(c).reduce((somme, k) => somme + k.largeur, 0)
  );
}

/** La place que la légende prend en largeur, à gauche de la bande du bas. */
const LARGEUR_LEGENDE = 240;

export function dessinerSchema(complet: Schema, options: { vue?: Vue; legende?: boolean; page?: string; cartouche?: Cartouche } = {}): string {
  return dessinerAvecChamps(complet, options).svg;
}

/**
 * Le dessin d'un schéma et ses champs : en révision (34A), `masque` dit ce qui est caché et ce qui est déjà dévoilé ;
 * sans lui, aucun champ, et le dessin est celui de `dessinerSchema`.
 */
export function dessinerAvecChamps(
  complet: Schema,
  options: { vue?: Vue; legende?: boolean; page?: string; masque?: Masquage; cartouche?: Cartouche } = {},
): { svg: string; champs: ChampCache[] } {
  const schema = surLaPage(complet, options.page);
  const v = options.vue ?? vueDe(schema.vue);
  const caches = masques(schema);
  const champs = options.masque && options.masque.genres.length > 0 ? new Champs(schema, options.masque) : undefined;
  // Un port ou un VLAN caché est un champ à remplir, câble par câble : le faisceau ne les regroupe pas.
  const page = mettreEnPage(schema, v, caches, undefined, {
    sansParalleles: champs !== undefined && (champs.cache("interfaces") || champs.cache("vlan")),
  });
  if (champs) for (const etiquettes of page.etiquettes.values()) for (const e of etiquettes) champs.etiquette(e);
  const renvois = renvoisDeLaPage(complet, options.page, caches);
  const cadre = elargir(cadreDuSchema(schema), [
    // Les étiquettes placées à la main, et celles d'un faisceau de câbles parallèles, dont une pile dépasse la marge.
    ...[...page.etiquettes.values()]
      .flat()
      .filter((e) => e.ancre || (e.id !== undefined && page.paralleles.has(e.id)))
      .map((e) => boiteEtiquette(e, 8)),
    ...renvois.map((r) => boiteDuRenvoi(r, 12)),
  ]);
  const parties: string[] = [];
  // L'image de fond d'abord (37C), sous tout ; puis les cadres, les zones, les images objets et les formes.
  for (const n of schema.annotations) if (estFond(n)) parties.push(dessinerImage(n));
  for (const g of schema.groupes) parties.push(dessinerGroupe(g));
  if (affichageDe(schema, v).zones)
    for (const n of schema.annotations) if (estZone(n)) parties.push(dessinerAnnotation(n));
  for (const n of schema.annotations) if ((estImage(n) && !n.fond) || estForme(n)) parties.push(dessinerAnnotation(n));
  const legende = new Map<string, Trait>();
  let cercles = false;
  for (const { lien, trace, trait, brins, cercle, chemins } of page.liens) {
    legende.set(trait.nom, traitDuLien(lien));
    (brins ?? [trace]).forEach((brin, k) => parties.push(dessinerTrace(brin, trait, false, chemins?.[k])));
    if (cercle) parties.push(dessinerMarque(cercle, trait.couleur));
    cercles ||= cercle !== undefined;
  }
  for (const { trace, trait, fleche } of page.relations) {
    legende.set(trait.nom, trait);
    parties.push(dessinerTrace(trace, trait, fleche));
  }
  for (const etiquettes of page.etiquettes.values())
    for (const e of etiquettes) parties.push(dessinerEtiquette(e));
  for (const r of renvois) parties.push(dessinerRenvoi(r));

  for (const e of schema.equipements)
    if (!caches.has(e.id)) parties.push(dessinerEquipement(e, page.affichage.adresses, champs));
  if (page.affichage.annotations)
    for (const n of schema.annotations) if (!sousLesCables(n)) parties.push(dessinerAnnotation(n));

  let hauteur = cadre.hauteur;
  if (options.legende) {
    const presentes = FAMILLES.filter((f) => schema.equipements.some((e) => familleDe(e.type) === f.valeur));
    presentes.forEach((f, i) => {
      const y = cadre.y + hauteur + 14 + i * 18;
      parties.push(
        `<rect x="${cadre.x + 12}" y="${y - 6}" width="12" height="12" rx="3" fill="${f.couleur}"/>`,
        texteSvg(cadre.x + 30, y + 4, f.nom, `fill="${SECONDAIRE}" font-size="11"`),
      );
    });
    hauteur += presentes.length * 18 + (presentes.length ? 8 : 0);
  }
  if (options.legende && legende.size > 0) {
    const y0 = cadre.y + hauteur;
    [...legende.values()].forEach((trait, i) => {
      const y = y0 + 14 + i * 18;
      parties.push(
        dessinerTrace(
          [
            { x: cadre.x + 12, y },
            { x: cadre.x + 52, y },
          ],
          trait,
        ),
        texteSvg(cadre.x + 60, y + 4, trait.nom, `fill="${SECONDAIRE}" font-size="11"`),
      );
    });
    hauteur += 20 + legende.size * 18;
  }
  if (options.legende && cercles) {
    // Le cercle n'a pas de libellé sur le dessin : la légende dit ce qu'il veut dire.
    const y = cadre.y + hauteur + (legende.size > 0 ? -6 : 14);
    const trait: Trait = { couleur: SECONDAIRE, epaisseur: 2, nom: LEGENDE_CERCLE };
    parties.push(
      dessinerTrace(
        [
          { x: cadre.x + 12, y },
          { x: cadre.x + 52, y },
        ],
        trait,
      ),
      dessinerMarque({ x: cadre.x + 32, y, angle: 90, rx: 9, ry: 4 }, SECONDAIRE),
      texteSvg(cadre.x + 60, y + 4, LEGENDE_CERCLE, `fill="${SECONDAIRE}" font-size="11"`),
    );
    hauteur += legende.size > 0 ? 18 : 34;
  }
  let largeur = cadre.largeur;
  if (options.cartouche) {
    // Dans la bande du bas, à droite de la légende s'il y a la place, sinon dessous : rien ne recouvre le plan.
    const large = largeurDuCartouche(options.cartouche);
    const bande = hauteur - cadre.hauteur;
    const aCote = bande === 0 || cadre.largeur >= large + 24 + LARGEUR_LEGENDE;
    largeur = Math.max(cadre.largeur, large + 24);
    const y = cadre.y + (aCote ? cadre.hauteur : hauteur) + 8;
    parties.push(dessinerCartouche(options.cartouche, cadre.x + largeur - large - 12, y));
    hauteur = Math.max(hauteur, y - cadre.y + HAUTEUR_CARTOUCHE + 12);
  }

  const svg = [
    `<svg xmlns="http://www.w3.org/2000/svg" viewBox="${cadre.x} ${cadre.y} ${largeur} ${hauteur}" width="${largeur}" height="${hauteur}" font-family="${POLICE}">`,
    `<defs>${DEFINITIONS}</defs>`,
    ...parties,
    "</svg>",
  ].join("");
  return { svg, champs: champs?.liste ?? [] };
}

/** Description accessible d'un schéma (lecteurs d'écran). */
export function descriptionDuSchema(schema: Schema): string {
  const noms = schema.equipements.slice(0, 12).map((e) => e.nom);
  const reste = schema.equipements.length - noms.length;
  return `Schéma réseau « ${schema.titre} » : ${schema.equipements.length} équipement(s), ${schema.liens.length} lien(s)${noms.length ? ` — ${noms.join(", ")}${reste > 0 ? `, et ${reste} autre(s)` : ""}` : ""}.`;
}
