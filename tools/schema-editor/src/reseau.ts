// Le dessin d'un schéma réseau, pour la page cachée qui fait les images des fiches : elle n'a pas besoin de l'éditeur.

import { dessinerAvecChamps, echapper } from "./lib/topologie/dessin";
import { lireSchema } from "./lib/topologie/format";
import { retenirImage } from "./lib/topologie/images";
import { type ChampCache, descriptionDesChamps, genresDe, type Masquage } from "./lib/topologie/masquage";

/**
 * La clé que l'application ajoute au texte d'un schéma inséré dans une fiche en révision (34A) : ce qu'il faut cacher, et ce
 * qui est déjà dévoilé. Elle n'est jamais écrite dans le coffre : elle ne vit que le temps du dessin.
 */
export const CLE_MASQUE = "kyfrevMasque";

/** Le texte du schéma sans la clé du masque, et le masque qu'elle portait ; sans elle, le texte tel quel. */
export function extraireMasque(texte: string): { texte: string; masque?: Masquage } {
  if (!texte.includes(CLE_MASQUE)) return { texte };
  const brut = JSON.parse(texte) as Record<string, unknown>;
  const demande = brut[CLE_MASQUE] as { genres?: unknown; devoiles?: unknown } | undefined;
  delete brut[CLE_MASQUE];
  const genres = Array.isArray(demande?.genres) ? genresDe(demande.genres.filter((g) => typeof g === "string").join(",")) : [];
  const devoiles = Array.isArray(demande?.devoiles) ? demande.devoiles.filter((d): d is string => typeof d === "string") : [];
  return { texte: JSON.stringify(brut), ...(genres.length > 0 ? { masque: { genres, devoiles } } : {}) };
}

/** Les couleurs données à la place des variables de la page : une image n'a pas accès à celles-ci. */
const colorer = (svg: string, couleurs: Record<string, string>): string =>
  svg.replace(/var\((--[a-z0-9-]+),\s*([^)]+)\)/g, (_, nom: string, defaut: string) => couleurs[nom] ?? defaut);

/** Une place sur l'image, en fraction de sa largeur et de sa hauteur : la fiche la retrouve quelle que soit sa taille. */
type Place = [number, number, number, number];

/** L'identifiant de la balise des champs, que l'application relit dans l'image. */
export const ID_CHAMPS = "kyfrev-champs";

/** Les champs, et leur place sur l'image s'ils ont pu se mesurer, en JSON. */
export const listeDesChamps = (champs: ChampCache[], places: Map<string, Place>): string =>
  JSON.stringify(descriptionDesChamps(champs).map((c) => ({ ...c, boite: places.get(c.id) ?? null })));

/** La balise des champs, en texte. */
export const metadonnees = (champs: ChampCache[], places: Map<string, Place>): string =>
  `<metadata id="${ID_CHAMPS}">${echapper(listeDesChamps(champs, places))}</metadata>`;

/**
 * Pose une barre sur chaque champ caché, là où ses blancs se dessinent, et mesure la place de chaque champ, caché ou
 * dévoilé. Il faut une page pour mesurer : sans elle, les champs sont dits sans leur place.
 */
export function poserBarres(svg: string, champs: ChampCache[], couleurs: Record<string, string>): string {
  const fin = svg.lastIndexOf("</svg>");
  if (typeof document === "undefined" || !document.body) {
    return `${svg.slice(0, fin)}${metadonnees(champs, new Map())}</svg>`;
  }
  const lu = new DOMParser().parseFromString(svg, "image/svg+xml").documentElement;
  const racine = document.importNode(lu, true) as unknown as SVGSVGElement;
  const hote = document.createElement("div");
  hote.style.cssText = "position:absolute;left:0;top:0;visibility:hidden;pointer-events:none";
  hote.append(racine);
  document.body.append(hote);
  const places = new Map<string, Place>();
  try {
    const cadre = racine.getBoundingClientRect();
    const fond = couleurs["--cache"] ?? "#ecdcc4";
    const trait = couleurs["--cache-trait"] ?? "#b5835a";
    for (const morceau of Array.from(racine.querySelectorAll<SVGTSpanElement>("tspan[data-champ]"))) {
      const id = morceau.getAttribute("data-champ") ?? "";
      const texte = morceau.parentNode as SVGTextElement | null;
      const nombre = morceau.getNumberOfChars();
      if (!texte || nombre === 0) continue;
      let [x0, y0, x1, y1] = [Number.POSITIVE_INFINITY, Number.POSITIVE_INFINITY, Number.NEGATIVE_INFINITY, Number.NEGATIVE_INFINITY];
      for (let i = 0; i < nombre; i++) {
        const r = morceau.getExtentOfChar(i);
        [x0, y0, x1, y1] = [Math.min(x0, r.x), Math.min(y0, r.y), Math.max(x1, r.x + r.width), Math.max(y1, r.y + r.height)];
      }
      const cache = champs.find((c) => c.id === id)?.devoile === false;
      const barre = document.createElementNS("http://www.w3.org/2000/svg", "rect");
      const marge = (y1 - y0) * 0.16;
      barre.setAttribute("x", (x0 - 1).toFixed(1));
      barre.setAttribute("y", (y0 + marge).toFixed(1));
      barre.setAttribute("width", (x1 - x0 + 2).toFixed(1));
      barre.setAttribute("height", (y1 - y0 - 2 * marge).toFixed(1));
      barre.setAttribute("rx", "3");
      barre.setAttribute("data-champ", id);
      if (cache) {
        barre.setAttribute("fill", fond);
        barre.setAttribute("stroke", trait);
        barre.setAttribute("stroke-width", "0.8");
      } else barre.setAttribute("fill", "none");
      texte.after(barre);
      const r = barre.getBoundingClientRect();
      if (cadre.width > 0 && cadre.height > 0)
        places.set(id, [
          (r.left - cadre.left) / cadre.width,
          (r.top - cadre.top) / cadre.height,
          r.width / cadre.width,
          r.height / cadre.height,
        ]);
      if (!cache) barre.remove();
    }
    const balise = document.createElementNS("http://www.w3.org/2000/svg", "metadata");
    balise.setAttribute("id", ID_CHAMPS);
    balise.textContent = listeDesChamps(champs, places);
    racine.append(balise);
    return new XMLSerializer().serializeToString(racine);
  } finally {
    hote.remove();
  }
}

/**
 * La clé où l'application joint les images d'un schéma (37C) au texte à dessiner : la page qui dessine les fiches ne lit
 * pas le coffre. Jamais écrite dans le coffre.
 */
export const CLE_IMAGES = "kyfrevImages";

/** Le texte sans la clé des images, chaque image (une adresse `data:` d'image, et rien d'autre) gardée pour le dessin. */
export function extraireImages(texte: string): string {
  if (!texte.includes(CLE_IMAGES)) return texte;
  const brut = JSON.parse(texte) as Record<string, unknown>;
  const images = brut[CLE_IMAGES];
  delete brut[CLE_IMAGES];
  if (typeof images === "object" && images !== null) {
    for (const [fichier, url] of Object.entries(images)) {
      if (typeof url === "string" && /^data:image\/(png|jpeg|svg\+xml);base64,[A-Za-z0-9+/=]+$/.test(url)) retenirImage(fichier, url);
    }
  }
  return JSON.stringify(brut);
}

/** Le SVG d'un schéma, aux couleurs données ; en révision, ses champs cachés barrés et décrits (34A). */
export function dessinerReseau(texte: string, couleurs: Record<string, string>): string {
  const { texte: propre, masque } = extraireMasque(extraireImages(texte));
  const { svg, champs } = dessinerAvecChamps(lireSchema(propre).schema, masque ? { masque } : {});
  const colore = colorer(svg, couleurs);
  return masque ? poserBarres(colore, champs, couleurs) : colore;
}

(window as unknown as { kyfRevReseau: typeof dessinerReseau }).kyfRevReseau = dessinerReseau;
