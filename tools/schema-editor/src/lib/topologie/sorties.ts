// Sorties d'un schéma réseau (D40, D39) : export (PNG, SVG, draw.io, JSON), partage (l'image va dans le
// presse-papiers) et impression. L'éditeur, la liste des schémas et le détail d'un schéma s'en servent.
// Ce qui sort est clair, avec sa légende, quel que soit le thème de l'écran ; une image peut aussi sortir dans ce thème (53B).

import { api } from "../api";
import { type Cartouche, dessinerSchema } from "./dessin";
import { chargerImages } from "./images";
import { ecrireBibliothequeDrawio, ecrireDrawio, type IconesDrawio, NOM_BIBLIOTHEQUE } from "./drawio";
import { ecrireSchema } from "./format";
import type { Schema, Vue } from "./modele";
import { aPlusieursPages, equipementsParPage, nomDeLaPage, pagesDe, pageValide } from "./pages";
import { vue as vueDe } from "./vues";

export type FormatExport = "png" | "svg" | "pdf" | "drawio" | "json";

/** Les formats proposés à l'export ; une image demande un schéma qui a au moins un équipement. */
export const FORMATS_EXPORT: { valeur: FormatExport; nom: string; aide: string; image: boolean }[] = [
  { valeur: "png", nom: "Image PNG", aide: "Pour un message, un document ou une fiche.", image: true },
  { valeur: "svg", nom: "Image SVG", aide: "Vectorielle : nette à toute taille.", image: true },
  { valeur: "pdf", nom: "PDF", aide: "Par la fenêtre « Imprimer » : choisissez-y l'imprimante PDF de Windows. Une page par feuille.", image: true },
  { valeur: "drawio", nom: "draw.io", aide: "À retoucher dans draw.io, ou dans Visio en passant par draw.io.", image: false },
  { valeur: "json", nom: "Modèle complet", aide: "JSON, à réimporter dans kyfRev.", image: false },
];

/** Le PDF (53B) ne s'écrit pas ici : il passe par la fenêtre « Imprimer » de l'application, comme le dossier technique. */
export const estPdf = (format: FormatExport): boolean => format === "pdf";

/** Un format d'image : il demande un schéma qui a au moins un équipement, et sort tel qu'on le voit. */
export const estImage = (format: FormatExport): boolean => FORMATS_EXPORT.some((f) => f.valeur === format && f.image);

const NOM_PAR_DEFAUT = "Schéma réseau";
const NOMS_RESERVES = /^(con|prn|aux|nul|com\d|lpt\d)$/i;
/** Côté le plus long d'une image PNG, en pixels. */
const COTE_MAX_PNG = 8000;
/** Côté le plus long de l'image à imprimer, au moins : de quoi rester net sur une feuille A4 à 300 points par pouce. */
const COTE_IMPRESSION = 3600;

/** Dans la fenêtre d'export, quand le coffre est chiffré : dit avant que le fichier ne soit écrit. */
export const AVIS_EXPORT_EN_CLAIR =
  "Ce coffre est chiffré, mais pas ce que vous exportez : le fichier créé est en clair, lisible par quiconque y accède.";

/** Ce qui vient de sortir du coffre sans passer par la fenêtre d'export. */
export type Sortie = "fichier" | "image";

/** La phrase qui suit l'annonce d'une sortie quand le coffre est chiffré ; rien sinon. */
export const avisEnClair = (chiffre: boolean, sortie: Sortie): string =>
  !chiffre
    ? ""
    : sortie === "image"
      ? " Ce coffre est chiffré, pas cette image : dans le presse-papiers, elle est en clair."
      : " Ce coffre est chiffré, pas ce fichier : il est en clair.";

/**
 * Le coffre ouvert est-il chiffré ? Demandé à l'application à chaque sortie : le coffre peut avoir changé depuis l'ouverture
 * de la vue. Sans réponse, rien n'est annoncé : l'export, lui, ne doit pas échouer pour un avis.
 */
export async function coffreChiffre(): Promise<boolean> {
  try {
    return (await api.coffreChiffre()) === true;
  } catch {
    return false;
  }
}

/** Un schéma sans équipement n'a rien à montrer : ni image, ni page à imprimer. */
export const estVide = (schema: Schema): boolean => schema.equipements.length === 0;

/**
 * Nom de fichier sûr depuis le titre : sans caractère interdit par Windows, sans point ni espace à la fin,
 * 80 caractères au plus. L'application refait ce ménage de son côté ; ici, le nom montré est déjà le bon.
 */
export function nomDeFichier(titre: string, extension: string): string {
  const propre = titre
    .replace(/:/g, " -")
    .replace(/"/g, "'")
    .replace(/[/\\|]/g, "-")
    .replace(/[<>?*]/g, "")
    .replace(/[\p{Cc}\s]+/gu, " ")
    .trim();
  const coupe = [...propre]
    .slice(0, 80)
    .join("")
    .replace(/[. ]+$/, "");
  const nom = coupe === "" ? NOM_PAR_DEFAUT : NOMS_RESERVES.test(coupe) ? `${NOM_PAR_DEFAUT} ${coupe}` : coupe;
  return `${nom}.${extension}`;
}

/** Échelle d'une image PNG : deux fois la taille du dessin, moins si un côté dépasserait 8000 pixels. */
export function echellePng(largeur: number, hauteur: number): number {
  return Math.min(2, COTE_MAX_PNG / Math.max(largeur, hauteur, 1));
}

/** Les couleurs du thème remplacées par leur valeur claire par défaut : le SVG ne dépend plus de la page. */
export const couleursClaires = (svg: string): string => svg.replace(/var\(--[\w-]+,\s*([^)]+)\)/g, "$1");

/** La valeur d'une couleur du thème à l'écran ; vide si la page ne la définit pas. */
export type LireCouleur = (nom: string) => string;
const couleurALEcran: LireCouleur = (nom) => {
  const racine = globalThis.document?.documentElement;
  return racine ? globalThis.getComputedStyle(racine).getPropertyValue(nom).trim() : "";
};

/**
 * Les couleurs du thème remplacées par celles de l'écran (53B, « Fond clair » décoché) : l'image sort telle qu'on la voit,
 * sur le fond du thème. Une couleur que la page ne définit pas garde sa valeur claire.
 */
export function couleursDuTheme(svg: string, lire: LireCouleur = couleurALEcran): string {
  const peint = svg.replace(/var\((--[\w-]+),\s*([^)]+)\)/g, (_tout, nom: string, defaut: string) => lire(nom) || defaut);
  const fond = lire("--fond") || "#ffffff";
  return peint.replace(
    /^(<svg\b[^>]*\sviewBox="(-?[\d.]+) (-?[\d.]+) ([\d.]+) ([\d.]+)"[^>]*>)/,
    (_tout, balise: string, x: string, y: string, largeur: string, hauteur: string) =>
      `${balise}<rect data-fond="" x="${x}" y="${y}" width="${largeur}" height="${hauteur}" fill="${fond}"/>`,
  );
}

/**
 * Ce qu'une feuille sortie porte en plus du plan (52E) : son cartouche, sa légende. Ni l'un ni l'autre n'est un objet du
 * plan : ils se posent dans la bande du bas au moment de l'export ou de l'impression. « Établi par » est vide tant qu'on
 * ne l'a pas saisi : aucun nom n'est écrit sans son auteur.
 */
export type Feuille = {
  cartouche: boolean;
  legende: boolean;
  etabliPar: string;
  /** « Fond clair, pour l'impression » (53B) : coché sans qu'on le dise ; décoché, l'image sort dans le thème à l'écran. */
  clair?: boolean;
};
/** Une image exportée : sa légende, comme toujours ; le cartouche se demande. */
export const FEUILLE_IMAGE: Feuille = { cartouche: false, legende: true, etabliPar: "", clair: true };
/** Une feuille imprimée : cartouche et légende. */
export const FEUILLE_IMPRESSION: Feuille = { cartouche: true, legende: true, etabliPar: "", clair: true };

const CLE_ETABLI_PAR = "kyfrev.schemas.etabli-par";
export const ETABLI_PAR_MAX = 60;

/** Le nom saisi la dernière fois dans « Établi par », sur ce poste ; vide si rien n'a été saisi. */
export function lireEtabliPar(): string {
  try {
    return (globalThis.localStorage?.getItem(CLE_ETABLI_PAR) ?? "").trim().slice(0, ETABLI_PAR_MAX);
  } catch {
    return "";
  }
}

/** Garde le nom saisi pour les sorties suivantes, sur ce poste seulement ; un nom vide l'oublie. */
export function retenirEtabliPar(nom: string): void {
  const propre = nom.trim().slice(0, ETABLI_PAR_MAX);
  try {
    if (propre) globalThis.localStorage?.setItem(CLE_ETABLI_PAR, propre);
    else globalThis.localStorage?.removeItem(CLE_ETABLI_PAR);
  } catch {
    // Sans stockage, le nom vaut pour cette sortie seulement.
  }
}

/** Le cartouche d'une page : titre, vue, page et son rang, date du jour, révision, et l'auteur s'il s'est nommé. */
export function cartoucheDe(schema: Schema, vue: Vue | undefined, page: string | undefined, etabliPar: string, jour = new Date()): Cartouche {
  const pages = pagesDe(schema);
  const id = pageValide(schema, page);
  const rang = Math.max(0, pages.findIndex((p) => p.id === id)) + 1;
  const deux = (n: number) => String(n).padStart(2, "0");
  return {
    titre: schema.titre || NOM_PAR_DEFAUT,
    sousTitre: `Schéma réseau · vue ${(vue ?? vueDe(schema.vue)).nom.toLowerCase()}`,
    page: `${nomDeLaPage(schema, id)} · ${rang} / ${pages.length}`,
    date: `${deux(jour.getDate())}/${deux(jour.getMonth() + 1)}/${jour.getFullYear()}`,
    ...(schema.revision ? { revision: schema.revision } : {}),
    ...(etabliPar.trim() ? { etabliPar: etabliPar.trim().slice(0, ETABLI_PAR_MAX) } : {}),
  };
}

/**
 * SVG autonome d'un schéma : couleurs claires (ou celles de l'écran, « Fond clair » décoché), et ce que `feuille` demande
 * (la légende, sans plus de précision). Sans `vue`, celle du schéma ; sans `page`, sa première page.
 */
export function svgAutonome(schema: Schema, vue?: Vue, page?: string, feuille: Feuille = FEUILLE_IMAGE, jour?: Date, lire?: LireCouleur): string {
  const peindre = feuille.clair === false ? (svg: string) => couleursDuTheme(svg, lire) : couleursClaires;
  return peindre(
    dessinerSchema(schema, {
      ...(vue ? { vue } : {}),
      legende: feuille.legende,
      ...(page !== undefined ? { page } : {}),
      ...(feuille.cartouche ? { cartouche: cartoucheDe(schema, vue, page, feuille.etabliPar, jour) } : {}),
    }),
  );
}

/** Le titre d'une image sortie d'un schéma à plusieurs pages porte le nom de sa page (« Réseau - Étage 2 »). */
export function titreDeLaSortie(schema: Schema, page?: string): string {
  const titre = schema.titre || NOM_PAR_DEFAUT;
  return aPlusieursPages(schema) ? `${titre} - ${nomDeLaPage(schema, pageValide(schema, page))}` : titre;
}

/** Taille déclarée par un SVG (attributs `width` et `height` de sa racine). */
export function dimensionsSvg(svg: string): { largeur: number; hauteur: number } {
  const racine = /^\s*<svg\b[^>]*>/.exec(svg)?.[0] ?? "";
  const nombre = (attribut: string) => Number(new RegExp(`\\s${attribut}="([\\d.]+)"`).exec(racine)?.[1] ?? 0) || 0;
  return { largeur: nombre("width"), hauteur: nombre("height") };
}

/**
 * Échelle de l'image à imprimer : assez grande pour que le côté le plus long fasse 3600 pixels (deux fois la
 * taille du dessin au moins), sans dépasser 8000 pixels.
 */
export function echelleImpression(largeur: number, hauteur: number): number {
  const cote = Math.max(largeur, hauteur, 1);
  return Math.min(COTE_MAX_PNG / cote, Math.max(2, COTE_IMPRESSION / cote));
}

/** Durée d'affichage d'un message de réussite : 5 s, plus selon sa longueur, 12 s au plus. */
export function dureeAnnonce(texte: string): number {
  return Math.min(12000, 5000 + texte.length * 50);
}

/** Image PNG (fond blanc, deux fois la taille par défaut) d'un SVG. */
export async function enPng(svg: string, echelleDe = echellePng): Promise<Uint8Array> {
  const image = new Image();
  image.src = `data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`;
  await image.decode();
  const toile = document.createElement("canvas");
  const echelle = echelleDe(image.width, image.height);
  toile.width = Math.round(image.width * echelle);
  toile.height = Math.round(image.height * echelle);
  const contexte = toile.getContext("2d");
  if (!contexte) throw new Error("dessin impossible");
  contexte.fillStyle = "#ffffff";
  contexte.fillRect(0, 0, toile.width, toile.height);
  contexte.drawImage(image, 0, 0, toile.width, toile.height);
  const blob = await new Promise<Blob | null>((ok) => toile.toBlob(ok, "image/png"));
  if (!blob) throw new Error("image vide");
  return new Uint8Array(await blob.arrayBuffer());
}

/** Les octets d'un export, dans le format voulu : une image montre une page, draw.io et le modèle les gardent toutes. */
async function octetsDe(schema: Schema, format: FormatExport, vue?: Vue, icones?: IconesDrawio, page?: string, feuille?: Feuille): Promise<Uint8Array> {
  if (format === "json") return new TextEncoder().encode(ecrireSchema(schema));
  // Les images du coffre (37C) entrent dans le fichier : elles se lisent toutes d'abord.
  await chargerImages(schema);
  if (format === "drawio") return new TextEncoder().encode(ecrireDrawio(schema, icones, vue));
  if (format === "svg") return new TextEncoder().encode(svgAutonome(schema, vue, page, feuille));
  return enPng(svgAutonome(schema, vue, page, feuille));
}

/**
 * Demande un dossier, y écrit l'export, et rend le chemin du fichier écrit (l'application n'écrase rien).
 * Rend `null` si le choix du dossier a été annulé : rien n'est écrit. Une image d'un schéma à plusieurs pages
 * montre `page` (sinon la première) et porte son nom.
 */
export async function exporterSchema(
  schema: Schema,
  format: FormatExport,
  vue?: Vue,
  icones?: IconesDrawio,
  page?: string,
  feuille?: Feuille,
): Promise<string | null> {
  if (estPdf(format)) throw new Error("Le PDF passe par la fenêtre « Imprimer ».");
  const dossier = await api.choisirDossier("Dossier où enregistrer l'export du schéma");
  if (!dossier) return null;
  const titre = estImage(format) ? titreDeLaSortie(schema, page) : schema.titre;
  return api.exporterSchema(dossier, nomDeFichier(titre, format), await octetsDe(schema, format, vue, icones, page, feuille));
}

/**
 * La bibliothèque d'icônes de kyfRev pour draw.io (45E) : demande un dossier, y écrit « Icônes kyfRev.xml » et rend le
 * chemin du fichier écrit (l'application n'écrase rien). Rend `null` si le choix du dossier a été annulé. Elle ne
 * dépend d'aucun schéma et ne porte rien du coffre : seulement le catalogue des icônes.
 */
export async function exporterBibliothequeDrawio(): Promise<string | null> {
  const dossier = await api.choisirDossier("Dossier où enregistrer la bibliothèque d'icônes pour draw.io");
  if (!dossier) return null;
  return api.exporterSchema(dossier, `${NOM_BIBLIOTHEQUE}.xml`, new TextEncoder().encode(ecrireBibliothequeDrawio()));
}

/** Un chemin réduit à son dernier dossier et à son fichier (« Documents\Icônes kyfRev.xml ») : de quoi tenir sur une ligne. */
export function cheminCourt(chemin: string): string {
  return chemin
    .split(/[/\\]/)
    .filter((morceau) => morceau !== "")
    .slice(-2)
    .join("\\");
}

/**
 * Plusieurs schémas d'un coup (31B) : le dossier se demande une fois, puis chaque schéma y devient son propre fichier,
 * sous son titre (l'application n'écrase rien : deux titres pareils donnent deux fichiers). Une image montre la première
 * page, et ne sort pas d'un schéma vide, qui est sauté. Rend le dossier, les fichiers écrits et les schémas sautés, ou
 * `null` si le choix du dossier a été annulé : rien n'est écrit.
 */
export async function exporterSchemas(
  schemas: readonly Schema[],
  format: FormatExport,
  icones?: IconesDrawio,
  feuille?: Feuille,
): Promise<{ dossier: string; ecrits: number; sautes: number } | null> {
  if (estPdf(format)) throw new Error("Le PDF se fait un schéma à la fois.");
  const dossier = await api.choisirDossier("Dossier où enregistrer l'export des schémas");
  if (!dossier) return null;
  let ecrits = 0;
  let sautes = 0;
  for (const schema of schemas) {
    if (estImage(format) && estVide(schema)) {
      sautes++;
      continue;
    }
    const titre = estImage(format) ? titreDeLaSortie(schema) : schema.titre;
    await api.exporterSchema(dossier, nomDeFichier(titre, format), await octetsDe(schema, format, undefined, icones, undefined, feuille));
    ecrits++;
  }
  return { dossier, ecrits, sautes };
}

/** Copie l'image PNG du schéma (sa première page, ou `page`) dans le presse-papiers, prête à être collée ailleurs. */
export async function partagerSchema(schema: Schema, vue?: Vue, page?: string): Promise<void> {
  await chargerImages(schema);
  await api.copierImageSchema(await enPng(svgAutonome(schema, vue, page)));
}

/** Une feuille imprimée : une page du schéma, sous son titre. */
export type FeuilleImprimee = { page: string; titre: string };

/**
 * Les feuilles à imprimer : une par page, dans l'ordre des onglets, chacune sous le titre du schéma et le nom de sa
 * page (« Réseau - Étage 2 »). Une page sans équipement n'a rien à montrer : elle ne s'imprime pas. Un schéma d'une
 * page en a une, sous son titre seul.
 */
export function feuillesAImprimer(schema: Schema): FeuilleImprimee[] {
  if (!aPlusieursPages(schema)) return [{ page: pageValide(schema, undefined), titre: titreDeLaSortie(schema) }];
  const equipements = equipementsParPage(schema);
  return pagesDe(schema)
    .filter((p) => (equipements.get(p.id) ?? 0) > 0)
    .map((p) => ({ page: p.id, titre: titreDeLaSortie(schema, p.id) }));
}

/** La feuille où l'aperçu s'ouvre, à partir de 1 : celle de la page montrée, sinon la première. */
export function feuilleMontree(feuilles: readonly FeuilleImprimee[], page?: string): number {
  return Math.max(0, feuilles.findIndex((f) => f.page === page)) + 1;
}

/**
 * Imprime le schéma seul par la fenêtre « Imprimer » de l'application, comme une fiche : toutes ses pages, une par
 * feuille, dans l'ordre des onglets, chacune sous son titre, en image assez fine pour le papier, ajustée à la feuille.
 * L'imprimante, le papier, les marges, la couleur (ou le noir et blanc) et les feuilles à imprimer s'y choisissent,
 * avec l'aperçu, ouvert sur `page` (la page montrée) : « Certaines » y propose déjà son numéro. Rend ce qu'il faut dire
 * du travail parti, ou rien.
 */
export async function imprimerSchema(schema: Schema, vue?: Vue, page?: string, feuille: Feuille = FEUILLE_IMPRESSION): Promise<string | null> {
  const feuilles = feuillesAImprimer(schema);
  await chargerImages(schema);
  const images: [string, Uint8Array][] = [];
  for (const f of feuilles) {
    images.push([f.titre, await enPng(svgAutonome(schema, vue, f.page, feuille), echelleImpression)]);
  }
  return api.imprimerSchema(schema.titre || NOM_PAR_DEFAUT, images, feuilleMontree(feuilles, page));
}
