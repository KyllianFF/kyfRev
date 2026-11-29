// Rogner une image à sa place dans la fiche, comme dans un traitement de texte (rangée 36A). L'image entière se montre
// autour de son cadre, ce qui est écarté sous un voile, avec huit poignées en L ; le texte ne bouge pas pendant le geste.
// Entrée ou un clic hors de l'image garde le cadre, Échap rend l'image d'avant. Au clavier : Tab va d'une poignée à
// l'autre (huit, puis le cadre), les flèches la déplacent de 1 % (Maj : 10 %), et le lecteur d'écran dit où elle est.
// Le cadre s'écrit dans le titre de l'image (image.ts), comme depuis la fenêtre « Rogner l'image » : le fichier ne change pas.

import type { Zone } from "./image";

/** Une poignée du cadre, ou le cadre entier, qui se déplace d'une pièce. */
export type Poignee = "no" | "n" | "ne" | "e" | "se" | "s" | "so" | "o" | "cadre";

/** L'ordre de Tab : les quatre coins et les quatre bords, en tournant depuis le coin haut gauche, puis le cadre. */
export const ORDRE: readonly Poignee[] = ["no", "n", "ne", "e", "se", "s", "so", "o", "cadre"];

/** Les proportions qu'on peut imposer au cadre. */
export type Proportions = "libre" | "carre" | "4:3" | "16:9" | "origine";

export const PROPORTIONS: readonly Proportions[] = ["libre", "carre", "4:3", "16:9", "origine"];

/** Le plus petit côté d'un cadre, en parts de l'image, comme dans la fenêtre « Rogner l'image ». */
export const COTE_MIN = 0.02;

/** Un pas des flèches, et avec Maj. */
export const PAS = 0.01;
export const GRAND_PAS = 0.1;

export const ENTIERE: Zone = { x: 0, y: 0, largeur: 1, hauteur: 1 };

const GAUCHE = new Set<Poignee>(["no", "so", "o"]);
const DROITE = new Set<Poignee>(["ne", "se", "e"]);
const HAUT = new Set<Poignee>(["no", "n", "ne"]);
const BAS = new Set<Poignee>(["so", "s", "se"]);

const NOMS: Record<Poignee, string> = {
  no: "Coin haut gauche du cadre",
  n: "Bord haut du cadre",
  ne: "Coin haut droit du cadre",
  e: "Bord droit du cadre",
  se: "Coin bas droit du cadre",
  s: "Bord bas du cadre",
  so: "Coin bas gauche du cadre",
  o: "Bord gauche du cadre",
  cadre: "Le cadre",
};

/** Le nom d'une poignée, tel que le lecteur d'écran le dit. */
export const nomDe = (poignee: Poignee) => NOMS[poignee];

const borner = (valeur: number, min: number, max: number) => Math.min(Math.max(valeur, min), max);

/** « 82 % », avec l'espace insécable du français. */
const pourcent = (part: number) => `${Math.round(part * 100)} %`;

/**
 * Le rapport largeur sur hauteur imposé, compté en parts de l'image : une image deux fois plus large que haute a un
 * carré de 0,5 sur 1. Rien : le cadre est libre.
 */
export function rapportEnParts(proportions: Proportions, largeurImage: number, hauteurImage: number): number | null {
  if (proportions === "libre" || !(largeurImage > 0) || !(hauteurImage > 0)) return null;
  const voulu = proportions === "carre" ? 1 : proportions === "4:3" ? 4 / 3 : proportions === "16:9" ? 16 / 9 : largeurImage / hauteurImage;
  return (voulu * hauteurImage) / largeurImage;
}

/** Le plus grand cadre de ce rapport qui tient dans l'image, centré sur le cadre d'avant autant que possible. */
export function imposer(cadre: Zone, rapport: number | null): Zone {
  if (rapport === null || !(rapport > 0)) return cadre;
  let largeur = 1;
  let hauteur = 1 / rapport;
  if (hauteur > 1) {
    hauteur = 1;
    largeur = rapport;
  }
  const centreX = cadre.x + cadre.largeur / 2;
  const centreY = cadre.y + cadre.hauteur / 2;
  return {
    x: borner(centreX - largeur / 2, 0, 1 - largeur),
    y: borner(centreY - hauteur / 2, 0, 1 - hauteur),
    largeur,
    hauteur,
  };
}

/**
 * Le cadre après avoir tiré une poignée de `dx`, `dy` (en parts de l'image), depuis `depart`. Il reste dans l'image et
 * ne descend pas sous le plus petit côté ; des proportions imposées se gardent, le bord opposé restant où il est.
 */
export function tirer(depart: Zone, poignee: Poignee, dx: number, dy: number, rapport: number | null = null): Zone {
  if (poignee === "cadre") {
    return {
      ...depart,
      x: borner(depart.x + dx, 0, 1 - depart.largeur),
      y: borner(depart.y + dy, 0, 1 - depart.hauteur),
    };
  }
  let gauche = depart.x;
  let droite = depart.x + depart.largeur;
  let haut = depart.y;
  let bas = depart.y + depart.hauteur;
  if (GAUCHE.has(poignee)) gauche = borner(gauche + dx, 0, droite - COTE_MIN);
  if (DROITE.has(poignee)) droite = borner(droite + dx, gauche + COTE_MIN, 1);
  if (HAUT.has(poignee)) haut = borner(haut + dy, 0, bas - COTE_MIN);
  if (BAS.has(poignee)) bas = borner(bas + dy, haut + COTE_MIN, 1);
  if (rapport !== null && rapport > 0) {
    const horizontale = GAUCHE.has(poignee) || DROITE.has(poignee);
    const verticale = HAUT.has(poignee) || BAS.has(poignee);
    if (horizontale) {
      // La largeur mène ; la hauteur suit, depuis le bord tenu (un coin) ou autour du milieu (un bord de côté).
      let largeur = droite - gauche;
      let hauteur = largeur / rapport;
      const milieu = (depart.y + depart.y + depart.hauteur) / 2;
      const place = verticale ? (HAUT.has(poignee) ? bas : 1 - haut) : 2 * Math.min(milieu, 1 - milieu);
      if (hauteur > place) {
        hauteur = place;
        largeur = hauteur * rapport;
        if (GAUCHE.has(poignee)) gauche = droite - largeur;
        else droite = gauche + largeur;
      }
      if (!verticale) [haut, bas] = [milieu - hauteur / 2, milieu + hauteur / 2];
      else if (HAUT.has(poignee)) haut = bas - hauteur;
      else bas = haut + hauteur;
    } else {
      // Un bord du haut ou du bas : la hauteur mène, la largeur suit autour du milieu.
      let hauteur = bas - haut;
      let largeur = hauteur * rapport;
      const milieu = (depart.x + depart.x + depart.largeur) / 2;
      const place = 2 * Math.min(milieu, 1 - milieu);
      if (largeur > place) {
        largeur = place;
        hauteur = largeur / rapport;
        if (HAUT.has(poignee)) haut = bas - hauteur;
        else bas = haut + hauteur;
      }
      [gauche, droite] = [milieu - largeur / 2, milieu + largeur / 2];
    }
  }
  return { x: gauche, y: haut, largeur: droite - gauche, hauteur: bas - haut };
}

/** Le déplacement que donne une touche, ou rien pour une autre touche. */
export function deplacementDe(touche: string, maj: boolean): { dx: number; dy: number } | null {
  const pas = maj ? GRAND_PAS : PAS;
  switch (touche) {
    case "ArrowLeft":
      return { dx: -pas, dy: 0 };
    case "ArrowRight":
      return { dx: pas, dy: 0 };
    case "ArrowUp":
      return { dx: 0, dy: -pas };
    case "ArrowDown":
      return { dx: 0, dy: pas };
    default:
      return null;
  }
}

/** Ce que dit le lecteur d'écran d'une poignée : son nom et sa place dans l'image. */
export function annonce(poignee: Poignee, cadre: Zone): string {
  const gauche = cadre.x;
  const droite = cadre.x + cadre.largeur;
  const haut = cadre.y;
  const bas = cadre.y + cadre.hauteur;
  const nom = nomDe(poignee);
  switch (poignee) {
    case "o":
      return `${nom}, à ${pourcent(gauche)} de la largeur de l'image.`;
    case "e":
      return `${nom}, à ${pourcent(droite)} de la largeur de l'image.`;
    case "n":
      return `${nom}, à ${pourcent(haut)} de la hauteur de l'image.`;
    case "s":
      return `${nom}, à ${pourcent(bas)} de la hauteur de l'image.`;
    case "cadre":
      return `${nom} garde ${pourcent(cadre.largeur)} de la largeur et ${pourcent(cadre.hauteur)} de la hauteur de l'image.`;
    default: {
      const x = GAUCHE.has(poignee) ? gauche : droite;
      const y = HAUT.has(poignee) ? haut : bas;
      return `${nom}, à ${pourcent(x)} de la largeur et ${pourcent(y)} de la hauteur de l'image.`;
    }
  }
}

/** Le cadre tel que le ruban l'écrit : « x,y,largeur,hauteur » en pourcentages au dixième. */
export const ecritCadre = (cadre: Zone) => [cadre.x, cadre.y, cadre.largeur, cadre.hauteur].map((part) => Math.round(part * 1000) / 10).join(",");

/** Deux cadres à moins d'un dixième de pourcent l'un de l'autre sont les mêmes : c'est ce que le titre retient. */
export const memeCadre = (a: Zone, b: Zone) => ecritCadre(a) === ecritCadre(b);

// --- À l'écran ------------------------------------------------------------------

/** Ce que le rognage demande à l'éditeur. */
export type SuiteDuRognage = {
  /** Le cadre ou les proportions ont changé : le ruban le redit. */
  onchange: () => void;
  /** Le rognage est fini : `cadre` à garder, ou rien pour rendre l'image d'avant. */
  onfin: (cadre: Zone | null) => void;
};

/**
 * Le rognage en cours, posé par-dessus la fiche : il ne touche pas au texte. `boite` est l'image dans la fiche, à sa
 * taille ; `depart` son cadre d'aujourd'hui.
 */
export class RognageEnCours {
  readonly element: HTMLDivElement;
  cadre: Zone;
  proportions: Proportions = "libre";
  private readonly depart: Zone;
  private readonly fond: HTMLDivElement;
  private readonly voile: HTMLDivElement;
  private readonly contour: HTMLDivElement;
  private readonly annonceur: HTMLDivElement;
  private readonly poignees = new Map<Poignee, HTMLElement>();
  private courante: Poignee = "no";
  private fini = false;
  private readonly hors: (evenement: PointerEvent) => void;

  constructor(
    private readonly hote: HTMLElement,
    boite: HTMLElement,
    private readonly image: HTMLImageElement,
    depart: Zone | null,
    private readonly suite: SuiteDuRognage,
  ) {
    this.depart = depart ?? ENTIERE;
    this.cadre = { ...this.depart };
    const document = hote.ownerDocument;
    this.element = document.createElement("div");
    this.element.className = "rognage";
    // Le thème que donne l'application (« --schema ») : en sombre, le voile change de couleur.
    const sombre = getComputedStyle(document.documentElement).getPropertyValue("--schema").trim() === "dark";
    this.element.classList.toggle("sombre", sombre);
    this.element.setAttribute("role", "group");
    this.element.setAttribute("aria-label", "Rognage de l'image : Entrée garde, Échap annule");
    this.fond = document.createElement("div");
    this.fond.className = "rognage-fond";
    const entiere = document.createElement("img");
    entiere.src = image.currentSrc || image.src;
    entiere.alt = "";
    entiere.draggable = false;
    this.voile = document.createElement("div");
    this.voile.className = "rognage-voile";
    this.fond.append(entiere, this.voile);
    this.contour = document.createElement("div");
    this.contour.className = "rognage-cadre";
    this.contour.tabIndex = -1;
    this.contour.setAttribute("aria-label", nomDe("cadre"));
    const grille = document.createElement("span");
    grille.className = "rognage-grille";
    grille.setAttribute("aria-hidden", "true");
    this.contour.append(grille);
    this.poignees.set("cadre", this.contour);
    for (const poignee of ORDRE) {
      if (poignee === "cadre") continue;
      const prise = document.createElement("span");
      prise.className = `rognage-poignee ${poignee}`;
      prise.tabIndex = -1;
      prise.setAttribute("role", "slider");
      prise.setAttribute("aria-label", nomDe(poignee));
      prise.setAttribute("aria-valuemin", "0");
      prise.setAttribute("aria-valuemax", "100");
      this.poignees.set(poignee, prise);
      this.contour.append(prise);
    }
    this.annonceur = document.createElement("div");
    this.annonceur.className = "rognage-annonce";
    this.annonceur.setAttribute("aria-live", "polite");
    this.element.append(this.fond, this.contour, this.annonceur);
    // Rognée, la boîte a la taille de son cadre et cache le reste. Entière, l'image est à mesurer elle-même : sa boîte
    // compte aussi le bas de la ligne, sous elle, et l'image entière du rognage en était étirée vers le bas.
    this.poser(depart ? boite : image);
    hote.classList.add("en-rognage");
    hote.append(this.element);
    this.element.addEventListener("pointerdown", (appui) => this.saisir(appui));
    this.element.addEventListener("keydown", (touche) => this.clavier(touche));
    // Un clic hors de l'image garde le cadre, comme dans un traitement de texte.
    this.hors = (appui) => {
      if (!this.element.contains(appui.target as globalThis.Node | null)) this.finir(true);
    };
    document.addEventListener("pointerdown", this.hors, true);
    this.dessiner();
    this.choisir("no", false);
  }

  /** L'image entière, autour de la boîte qui montre son cadre : à la même échelle, aux mêmes places. */
  private poser(boite: HTMLElement): void {
    const ici = boite.getBoundingClientRect();
    const hote = this.hote.getBoundingClientRect();
    const largeur = ici.width / this.depart.largeur;
    const hauteur = ici.height / this.depart.hauteur;
    const style = this.element.style;
    style.left = `${ici.left - hote.left - this.hote.clientLeft - this.depart.x * largeur}px`;
    style.top = `${ici.top - hote.top - this.hote.clientTop - this.depart.y * hauteur}px`;
    style.width = `${largeur}px`;
    style.height = `${hauteur}px`;
  }

  /** Le cadre à l'écran, et ce que chaque poignée dit de sa place. */
  private dessiner(): void {
    const { x, y, largeur, hauteur } = this.cadre;
    for (const element of [this.voile, this.contour]) {
      element.style.left = `${x * 100}%`;
      element.style.top = `${y * 100}%`;
      element.style.width = `${largeur * 100}%`;
      element.style.height = `${hauteur * 100}%`;
    }
    for (const [poignee, prise] of this.poignees) {
      if (poignee === "cadre") continue;
      const valeur = GAUCHE.has(poignee) ? x : DROITE.has(poignee) ? x + largeur : HAUT.has(poignee) ? y : y + hauteur;
      prise.setAttribute("aria-valuenow", String(Math.round(valeur * 100)));
      prise.setAttribute("aria-valuetext", annonce(poignee, this.cadre));
    }
  }

  /** Le rapport imposé, en parts de l'image. */
  private get rapport(): number | null {
    return rapportEnParts(this.proportions, this.image.naturalWidth, this.image.naturalHeight);
  }

  /** Choisit une poignée : elle prend le focus, et le lecteur d'écran dit où elle est. */
  private choisir(poignee: Poignee, dire = true): void {
    this.courante = poignee;
    for (const [nom, prise] of this.poignees) prise.tabIndex = nom === poignee ? 0 : -1;
    this.poignees.get(poignee)?.focus({ preventScroll: true });
    if (dire) this.annoncer();
  }

  private annoncer(): void {
    this.annonceur.textContent = annonce(this.courante, this.cadre);
  }

  /** Remet le focus sur la poignée choisie : l'application le rend au texte, il revient au rognage. */
  reprendre(): void {
    this.poignees.get(this.courante)?.focus({ preventScroll: true });
  }

  private changer(cadre: Zone): void {
    this.cadre = cadre;
    this.dessiner();
    this.suite.onchange();
  }

  private saisir(appui: PointerEvent): void {
    if (appui.button !== 0) return;
    const cible = appui.target instanceof Element ? appui.target : null;
    const prise = cible?.closest<HTMLElement>(".rognage-poignee, .rognage-cadre");
    const poignee = prise ? ([...this.poignees].find(([, element]) => element === prise)?.[0] ?? null) : null;
    appui.preventDefault();
    appui.stopPropagation();
    if (!poignee || !prise) return;
    this.choisir(poignee, false);
    prise.setPointerCapture(appui.pointerId);
    const depart = { ...this.cadre };
    const boite = this.element.getBoundingClientRect();
    const [x0, y0] = [appui.clientX, appui.clientY];
    const tirerIci = (geste: PointerEvent) => {
      if (boite.width <= 0 || boite.height <= 0) return;
      this.changer(tirer(depart, poignee, (geste.clientX - x0) / boite.width, (geste.clientY - y0) / boite.height, this.rapport));
    };
    const lacher = () => {
      prise.removeEventListener("pointermove", tirerIci);
      prise.removeEventListener("pointerup", lacher);
      prise.removeEventListener("pointercancel", lacher);
      this.annoncer();
    };
    prise.addEventListener("pointermove", tirerIci);
    prise.addEventListener("pointerup", lacher);
    prise.addEventListener("pointercancel", lacher);
  }

  private clavier(touche: KeyboardEvent): void {
    const deplacement = deplacementDe(touche.key, touche.shiftKey);
    if (touche.key === "Tab") {
      const rang = ORDRE.indexOf(this.courante);
      const suivant = (rang + (touche.shiftKey ? ORDRE.length - 1 : 1)) % ORDRE.length;
      this.choisir(ORDRE[suivant] as Poignee);
    } else if (touche.key === "Enter") {
      this.finir(true);
    } else if (touche.key === "Escape") {
      this.finir(false);
    } else if (deplacement) {
      this.changer(tirer(this.cadre, this.courante, deplacement.dx, deplacement.dy, this.rapport));
      this.annoncer();
    } else {
      return;
    }
    touche.preventDefault();
    touche.stopPropagation();
  }

  /** Impose des proportions : le cadre prend le plus grand de ce rapport, autour de son milieu. */
  imposer(proportions: Proportions): void {
    this.proportions = proportions;
    this.changer(imposer(this.cadre, this.rapport));
    this.annoncer();
  }

  /** « Image entière » : le cadre reprend toute l'image ; il reste à le garder. */
  entiere(): void {
    this.proportions = "libre";
    this.changer({ ...ENTIERE });
    this.annoncer();
  }

  /** Garde le cadre, ou rend l'image d'avant ; le rognage s'en va. */
  finir(garder: boolean): void {
    if (this.fini) return;
    this.fini = true;
    this.hote.ownerDocument.removeEventListener("pointerdown", this.hors, true);
    this.element.remove();
    this.hote.classList.remove("en-rognage");
    this.suite.onfin(garder && !memeCadre(this.cadre, this.depart) ? this.cadre : null);
  }
}
