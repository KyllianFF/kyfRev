// Import d'un fichier Visio (.vsdx, 37B), sans Visio et sans réseau : un .vsdx est une archive ZIP de fichiers XML
// (Open Packaging Conventions). On y lit les pages (les arrière-plans sont laissés), les formes, leurs données
// (« Shape Data »), les connecteurs et les conteneurs, et les images.
//
// Ce qui devient quoi : une forme réseau devient un équipement, reconnue à son nom universel (le même dans toutes les
// langues de Visio : « Switch », « Router »…) ou à son nom affiché en français ; une forme inconnue prend le type que
// propose son nom (« Catalyst » : Switch), sinon « Générique », et le compte rendu la fait choisir. Un connecteur
// entre deux équipements devient un câble qui garde son tracé (droit, à angle ou courbe) ; un conteneur une zone ; le
// texte d'une forme son nom ; une image une image du schéma (37C) ; une forme simple une forme, un texte un texte.
// Les adresses, noms d'hôtes et l'inventaire viennent des données des formes. Le résultat passe par la même lecture
// que tout schéma (format.ts).

import { definition, typeConnu } from "./catalogue";
import { courbureVers } from "./dessin";
import { typeDevine } from "./drawio";
import { ecrireSchema, lireSchema, PAGES_MAX } from "./format";
import { retenirImage } from "./images";
import type { CompteRendu, FormeInconnue, ImageImportee, Importe } from "./importation";
import { boutDeLien } from "./migration";
import {
  type Annotation,
  type Equipement,
  type FormeLien,
  type Groupe,
  type Lien,
  nouvelId,
  type Point,
  type Schema,
  schemaVide,
} from "./modele";
import { creerEquipement } from "./operations";
import { NOM_PAGE_MAX } from "./pages";
import { type ElementXml, enfantsNommes, lireXml } from "./xml";
import { ArchiveZip } from "./zip";

/** La phrase qui remplace un import refusé d'un ancien fichier Visio. */
export const PHRASE_VSD =
  "Un ancien fichier Visio (.vsd) ne se lit pas : dans Visio, « Enregistrer sous », type « Dessin Visio (*.vsdx) ».";

/** Un fichier Visio d'aujourd'hui (.vsdx), et un ancien (.vsd), à leur extension. */
export const estVisio = (chemin: string): boolean => /\.vsdx$/i.test(chemin.trim());
export const estAncienVisio = (chemin: string): boolean => /\.vsd$/i.test(chemin.trim());

/** Un pouce de Visio, en pixels du plan de kyfRev. */
const PIXELS_PAR_POUCE = 96;

// --- Les formes reconnues -------------------------------------------------------------------------------------

/** Un nom de forme ramené à l'essentiel : minuscules, sans accents ni numéro d'instance (« Switch.12 »). */
export function nomNormalise(nom: string): string {
  return nom
    .normalize("NFD")
    .replace(/\p{M}/gu, "")
    .toLowerCase()
    .replace(/\.\d+$/, "")
    .replace(/[’']/g, "'")
    .replace(/\s+/g, " ")
    .trim();
}

/**
 * Les formes réseau de Visio : leur nom universel (anglais), puis leur nom affiché en français, vers le type de kyfRev.
 * « Dynamic connector » (« Connecteur ») est un câble, lu à part.
 */
const RECONNUES: [string[], string][] = [
  [["switch", "commutateur", "workgroup switch", "commutateur de groupe de travail", "ethernet switch"], "switch"],
  [["multilayer switch", "layer 3 switch", "commutateur multicouche", "atm switch"], "switch-coeur"],
  [["router", "routeur"], "routeur"],
  [["firewall", "pare-feu", "pare feu"], "pare-feu"],
  [["server", "rack server", "serveur", "serveur rack", "file server", "serveur de fichiers", "web server", "serveur web", "database server", "serveur de base de donnees", "mainframe", "ordinateur central"], "serveur"],
  [["pc", "workstation", "station de travail", "desktop", "ordinateur", "computer", "ordinateur de bureau"], "pc"],
  [["laptop computer", "laptop", "ordinateur portable", "portable"], "portable"],
  [["printer", "imprimante", "laser printer", "imprimante laser"], "imprimante"],
  [["wireless access point", "access point", "point d'acces", "point d'acces sans fil", "borne wi-fi"], "point-acces"],
  [["cloud", "nuage"], "internet"],
  [["modem"], "modem"],
  [["hub", "concentrateur"], "switch-non-administrable"],
  [["rack", "baie", "cabinet", "armoire"], "baie"],
  [["telephone", "ip phone", "telephone ip"], "telephone-ip"],
  [["tablet", "tablette", "smart phone", "smartphone", "cell phone", "telephone portable"], "mobile"],
  [["patch panel", "panneau de brassage"], "panneau-brassage"],
  [["ups", "onduleur"], "onduleur"],
  [["nas", "storage", "stockage"], "nas"],
  [["load balancer", "repartiteur de charge"], "repartiteur"],
  [["wireless lan controller", "controleur wi-fi"], "controleur-wifi"],
  [["video camera", "camera", "camera ip"], "camera-ip"],
  [["virtual server", "serveur virtuel", "virtual machine", "machine virtuelle"], "machine-virtuelle"],
];
const PAR_NOM = new Map(RECONNUES.flatMap(([noms, type]) => noms.map((nom): [string, string] => [nom, type])));

/** Le type d'une forme reconnue à l'un de ses noms (universel ou affiché) ; rien sinon. */
export const typeReconnu = (noms: string[]): string | undefined =>
  noms.map(nomNormalise).map((nom) => PAR_NOM.get(nom)).find(Boolean);

/**
 * Ce que propose le nom d'une forme inconnue (« Catalyst 9300-48P » : un switch) : le type, et le mot qui le fait
 * proposer, tel qu'écrit. Rien quand rien ne s'y lit : elle reste « Générique ».
 */
const PROPOSITIONS: [RegExp, string][] = [
  [/\b(catalyst)\b/i, "switch"],
  [/\b(nexus)\b/i, "switch-coeur"],
  [/\b(isr|asr)\b/i, "routeur"],
  [/\b(asa|fortigate|palo alto|pfsense|stormshield)\b/i, "pare-feu"],
  [/\b(aironet|meraki mr|unifi ap)\b/i, "point-acces"],
  [/\b(proliant|poweredge|thinksystem)\b/i, "serveur"],
  [/\b(baie|rack)\b/i, "baie"],
  [/\b(switch|commutateur)\b/i, "switch"],
  [/\b(routeur|router)\b/i, "routeur"],
  [/\b(pare-feu|firewall)\b/i, "pare-feu"],
  [/\b(serveur|server)\b/i, "serveur"],
  [/\b(imprimante|printer)\b/i, "imprimante"],
  [/\b(cam[ée]ra)\b/i, "camera-ip"],
  [/\b(t[ée]l[ée]phone|phone)\b/i, "telephone-ip"],
  [/\b(onduleur|ups)\b/i, "onduleur"],
  [/\b(nas)\b/i, "nas"],
  [/\b(borne|wi-?fi)\b/i, "point-acces"],
  [/\b(portable|laptop)\b/i, "portable"],
];

export function typePropose(nom: string): { type: string; mot: string } | undefined {
  for (const [motif, type] of PROPOSITIONS) {
    const trouve = motif.exec(nom);
    if (trouve?.[1]) return { type, mot: trouve[1] };
  }
  const devine = typeDevine(nom.replace(/\s+/g, "_"));
  return devine && devine !== "generique" ? { type: devine, mot: nom.trim() } : undefined;
}

// --- Les données des formes ----------------------------------------------------------------------------------

/** Les données d'une forme qui comptent pour kyfRev, à leur nom de ligne ou à leur libellé (anglais ou français). */
const DONNEES: [RegExp, Cle][] = [
  [/^(ipaddress|ip|adresseip|adresse ip)$/, "ip"],
  [/^(subnetmask|masque|masquedesousreseau|masque de sous-reseau|mask)$/, "masque"],
  [/^(networkname|hostname|nomreseau|nom reseau|nomdhote|nom d'hote)$/, "hote"],
  [/^(manufacturer|fabricant)$/, "fabricant"],
  [/^(productnumber|numerodeproduit|numero de produit|model|modele)$/, "reference"],
  [/^(serialnumber|numerodeserie|numero de serie)$/, "serie"],
  [/^(assetnumber|numerodinventaire|numero d'inventaire)$/, "inventaire"],
  [/^(room|salle|piece)$/, "salle"],
  [/^(building|batiment)$/, "site"],
];
type Cle = "ip" | "masque" | "hote" | "fabricant" | "reference" | "serie" | "inventaire" | "salle" | "site";

/** La longueur du préfixe d'un masque écrit en points (« 255.255.255.0 » : 24) ; rien s'il n'en est pas un. */
export function prefixeDuMasque(masque: string): number | undefined {
  const parties = masque.trim().split(".").map(Number);
  if (parties.length !== 4 || parties.some((p) => !Number.isInteger(p) || p < 0 || p > 255)) return undefined;
  const bits = parties.map((p) => p.toString(2).padStart(8, "0")).join("");
  return /^1*0*$/.test(bits) ? bits.indexOf("0") === -1 ? 32 : bits.indexOf("0") : undefined;
}

// --- Lecture de l'archive ---------------------------------------------------------------------------------------

/** Les liens d'une partie (`_rels/x.xml.rels`) : identifiant vers chemin, résolu depuis le dossier de la partie. */
async function liensDe(zip: ArchiveZip, partie: string): Promise<Map<string, string>> {
  const dossier = partie.slice(0, partie.lastIndexOf("/") + 1);
  const nom = partie.slice(partie.lastIndexOf("/") + 1);
  const texte = await zip.texte(`${dossier}_rels/${nom}.rels`);
  const liens = new Map<string, string>();
  if (!texte) return liens;
  for (const lien of lireXml(texte).enfants) {
    const id = lien.attributs.Id;
    const cible = lien.attributs.Target;
    if (id && cible) liens.set(id, resoudre(dossier, cible));
  }
  return liens;
}

/** Un chemin relatif d'une partie, résolu (« ../media/image1.png » depuis « visio/pages/ »). */
function resoudre(dossier: string, cible: string): string {
  const morceaux = (cible.startsWith("/") ? cible.slice(1) : dossier + cible).split("/");
  const resultat: string[] = [];
  for (const m of morceaux) {
    if (m === "..") resultat.pop();
    else if (m !== "." && m !== "") resultat.push(m);
  }
  return resultat.join("/");
}

/** L'identifiant d'un lien (`r:id`, quel que soit le préfixe de l'espace de noms). */
const idDeLien = (e: ElementXml | undefined): string | undefined =>
  e ? Object.entries(e.attributs).find(([cle]) => cle === "r:id" || cle.endsWith(":id"))?.[1] : undefined;

/** Une forme de Visio, avec la forme de son maître (ce qu'elle ne redit pas, elle le tient de lui). */
type Forme = { el: ElementXml; maitre?: ElementXml; nomMaitre?: { universel: string; affiche: string } };

const cellules = (el: ElementXml | undefined): ElementXml[] => (el ? enfantsNommes(el, "Cell") : []);
const sections = (el: ElementXml | undefined, nom: string): ElementXml[] =>
  el ? enfantsNommes(el, "Section").filter((s) => s.attributs.N === nom) : [];

/** Une cellule d'une forme, sinon celle de son maître. */
function cellule(f: Forme, nom: string): string | undefined {
  return cellules(f.el).find((c) => c.attributs.N === nom)?.attributs.V ?? cellules(f.maitre).find((c) => c.attributs.N === nom)?.attributs.V;
}

function nombre(f: Forme, nom: string, defaut = 0): number {
  const n = Number(cellule(f, nom));
  return Number.isFinite(n) ? n : defaut;
}

/** Une ligne d'une section utilisateur (« User ») : sa valeur, de la forme ou de son maître. */
function utilisateur(f: Forme, ligne: string): string | undefined {
  for (const el of [f.el, f.maitre]) {
    for (const s of sections(el, "User")) {
      const row = enfantsNommes(s, "Row").find((r) => r.attributs.N === ligne);
      const v = row ? cellules(row).find((c) => c.attributs.N === "Value")?.attributs.V : undefined;
      if (v !== undefined) return v;
    }
  }
  return undefined;
}

/** Tout le texte d'un élément (le sien et celui de ses enfants : champs, paragraphes). */
function texteEntier(el: ElementXml | undefined): string {
  if (!el) return "";
  return el.texte + el.enfants.map(texteEntier).join("");
}

/** Le texte d'une forme, lignes nettoyées ; sinon celui de son maître. */
function texteDe(f: Forme): string {
  const brut = texteEntier(enfantsNommes(f.el, "Text")[0]) || texteEntier(f.maitre ? enfantsNommes(f.maitre, "Text")[0] : undefined);
  return brut
    .replace(/\r\n?/g, "\n")
    .replaceAll(String.fromCharCode(0x2028), "\n")
    .replaceAll(String.fromCharCode(0x2029), "\n")
    .split("\n")
    .map((l) => l.replace(/\s+/g, " ").trim())
    .filter(Boolean)
    .join("\n");
}

/** Les données (« Shape Data ») d'une forme qui comptent pour kyfRev ; celles de la forme l'emportent sur son maître. */
function donneesDe(f: Forme): Partial<Record<Cle, string>> {
  const resultat: Partial<Record<Cle, string>> = {};
  for (const el of [f.maitre, f.el]) {
    for (const s of sections(el, "Property")) {
      for (const row of enfantsNommes(s, "Row")) {
        const valeur = cellules(row).find((c) => c.attributs.N === "Value")?.attributs.V?.trim();
        if (!valeur) continue;
        const libelle = cellules(row).find((c) => c.attributs.N === "Label")?.attributs.V ?? "";
        for (const nom of [row.attributs.N ?? "", libelle]) {
          const cle = DONNEES.find(([motif]) => motif.test(nomNormalise(nom)))?.[1];
          if (cle) {
            resultat[cle] = valeur;
            break;
          }
        }
      }
    }
  }
  return resultat;
}

/** Les sommets de la géométrie d'une forme 1D (un connecteur), dans ses coordonnées locales, et si elle est courbe. */
function geometrie(f: Forme): { sommets: Point[]; courbe: boolean } {
  const sommets: Point[] = [];
  let courbe = false;
  const source = sections(f.el, "Geometry").length > 0 ? f.el : f.maitre;
  for (const s of sections(source, "Geometry")) {
    for (const row of enfantsNommes(s, "Row")) {
      const genre = row.attributs.T ?? "";
      if (/NURBSTo|ArcTo|EllipticalArcTo|SplineStart|SplineKnot/.test(genre)) courbe = true;
      const x = Number(cellules(row).find((c) => c.attributs.N === "X")?.attributs.V);
      const y = Number(cellules(row).find((c) => c.attributs.N === "Y")?.attributs.V);
      if (/MoveTo|LineTo|NURBSTo|ArcTo|EllipticalArcTo/.test(genre) && Number.isFinite(x) && Number.isFinite(y)) sommets.push({ x, y });
    }
  }
  return { sommets, courbe };
}

/** Une forme a-t-elle une ellipse pour géométrie ? */
const estEllipse = (f: Forme): boolean =>
  [f.el, f.maitre].some((el) => sections(el, "Geometry").some((s) => enfantsNommes(s, "Row").some((r) => r.attributs.T === "Ellipse")));

// --- Lecture d'une page ---------------------------------------------------------------------------------------

type Boite = { x: number; y: number; largeur: number; hauteur: number };

/** Ce qu'une page apporte, avant d'être posé dans le schéma. */
type Lu = {
  equipements: { forme: Forme; id: string; boite: Boite }[];
  connecteurs: { forme: Forme; debut: Point; fin: Point; points: Point[]; courbe: boolean }[];
  conteneurs: { forme: Forme; boite: Boite }[];
  images: { forme: Forme; boite: Boite }[];
  textes: { forme: Forme; boite: Boite; ellipse: boolean; simple: boolean }[];
};

/** Les noms d'une forme : le sien (universel, affiché), puis celui de son maître. */
const nomsDe = (f: Forme): string[] =>
  [f.el.attributs.NameU, f.el.attributs.Name, f.nomMaitre?.universel, f.nomMaitre?.affiche].filter((n): n is string => Boolean(n));

const CONNECTEURS = new Set(["dynamic connector", "connecteur dynamique", "connecteur", "connector", "line", "ligne"]);
const CONTENEURS = /^(container|conteneur)\b|^classic$|^classique$/;
const TEXTES = new Set(["text", "texte", "rectangle", "square", "carre", "ellipse", "circle", "cercle", "callout", "legende", "annotation"]);

/**
 * Parcourt les formes d'une page (et des groupes qui ne sont pas des équipements) ; `origine` : le coin bas gauche, en
 * pouces dans la page, du repère de leur parent.
 */
function parcourir(liste: ElementXml[], maitres: Map<string, { universel: string; affiche: string; forme?: ElementXml }>, origine: Point, lu: Lu): void {
  for (const el of liste) {
    if (el.nom !== "Shape") continue;
    const m = maitres.get(el.attributs.Master ?? "");
    const f: Forme = { el, ...(m?.forme ? { maitre: m.forme } : {}), ...(m ? { nomMaitre: { universel: m.universel, affiche: m.affiche } } : {}) };
    const largeur = nombre(f, "Width");
    const hauteur = nombre(f, "Height");
    const pin = { x: nombre(f, "PinX"), y: nombre(f, "PinY") };
    const loc = { x: nombre(f, "LocPinX", largeur / 2), y: nombre(f, "LocPinY", hauteur / 2) };
    const coin = { x: origine.x + pin.x - loc.x, y: origine.y + pin.y - loc.y };
    const boite = { x: coin.x, y: coin.y, largeur, hauteur };
    const noms = nomsDe(f).map(nomNormalise);
    const unD = cellule(f, "BeginX") !== undefined && cellule(f, "EndX") !== undefined;
    if (unD || noms.some((n) => CONNECTEURS.has(n))) {
      const { sommets, courbe } = geometrie(f);
      const local = (p: Point) => ({ x: coin.x + p.x, y: coin.y + p.y });
      const debut = cellule(f, "BeginX") !== undefined ? { x: origine.x + nombre(f, "BeginX"), y: origine.y + nombre(f, "BeginY") } : local(sommets[0] ?? { x: 0, y: 0 });
      const fin = cellule(f, "EndX") !== undefined ? { x: origine.x + nombre(f, "EndX"), y: origine.y + nombre(f, "EndY") } : local(sommets.at(-1) ?? { x: largeur, y: hauteur });
      const routeCourbe = cellule(f, "ConLineRouteExt") === "2" || cellule(f, "ShapeRouteStyle") === "16";
      lu.connecteurs.push({ forme: f, debut, fin, points: sommets.slice(1, -1).map(local), courbe: courbe || routeCourbe });
      continue;
    }
    if (el.attributs.Type === "Foreign") {
      lu.images.push({ forme: f, boite });
      continue;
    }
    if (utilisateur(f, "msvStructureType") === "Container" || noms.some((n) => CONTENEURS.test(n))) {
      lu.conteneurs.push({ forme: f, boite });
      continue;
    }
    const reconnu = typeReconnu(nomsDe(f));
    if (!reconnu && el.attributs.Type === "Group") {
      // Un groupe qui n'est pas un équipement : ses formes se lisent, dans son repère.
      const enfants = enfantsNommes(el, "Shapes")[0]?.enfants ?? [];
      if (enfants.length > 0) {
        parcourir(enfants, maitres, coin, lu);
        continue;
      }
    }
    if (reconnu || (m && !noms.some((n) => TEXTES.has(n)))) {
      lu.equipements.push({ forme: f, id: el.attributs.ID ?? "", boite });
      continue;
    }
    // Sans maître (ou d'un maître de forme simple) : un texte, ou une forme simple qui porte un texte.
    const sansTrait = cellule(f, "LinePattern") === "0";
    const sansFond = cellule(f, "FillPattern") === "0";
    const simple = sections(f.el, "Geometry").length + sections(f.maitre, "Geometry").length > 0 && !(sansTrait && sansFond);
    if (texteDe(f) || simple) lu.textes.push({ forme: f, boite, ellipse: estEllipse(f), simple });
  }
}

// --- Le schéma ---------------------------------------------------------------------------------------------------

/** Ce que l'import Visio rend : le schéma lu, son compte rendu, et les images à ranger si on le garde. */
export type LectureVisio = Importe & { compteRendu: CompteRendu; images: ImageImportee[] };

/** Les choix retenus d'un import à l'autre : nom de forme (normalisé) vers type. */
export type ChoixRetenus = Record<string, string>;

/** Un nom de fichier d'image du coffre tiré d'un texte (minuscules, chiffres, tirets). */
function slug(texte: string): string {
  return (
    texte
      .normalize("NFD")
      .replace(/\p{M}/gu, "")
      .toLowerCase()
      .replace(/[^a-z0-9]+/g, "-")
      .replace(/^-+|-+$/g, "")
      .slice(0, 40)
      .replace(/-+$/, "") || "visio"
  );
}

/** Le type d'une image à sa signature : PNG ou JPEG ; un autre format (EMF, WMF, BMP) ne se montre pas. */
function typeImage(octets: Uint8Array): "png" | "jpg" | undefined {
  if (octets[0] === 0x89 && octets[1] === 0x50 && octets[2] === 0x4e && octets[3] === 0x47) return "png";
  if (octets[0] === 0xff && octets[1] === 0xd8 && octets[2] === 0xff) return "jpg";
  return undefined;
}

function base64(octets: Uint8Array): string {
  let texte = "";
  for (let debut = 0; debut < octets.length; debut += 0x8000) texte += String.fromCharCode(...octets.subarray(debut, debut + 0x8000));
  return btoa(texte);
}

/**
 * Lit un fichier Visio (.vsdx) : le schéma qu'il donne (non enregistré), son compte rendu, et ses images. `retenus` :
 * les types choisis aux imports d'avant, pour les formes inconnues. Lève une erreur si le fichier n'est pas un dessin
 * Visio lisible.
 */
export async function lireVisio(octets: Uint8Array, chemin: string, retenus: ChoixRetenus = {}): Promise<LectureVisio> {
  let zip: ArchiveZip;
  try {
    zip = new ArchiveZip(octets);
  } catch {
    throw new Error("ce n'est pas un dessin Visio (.vsdx) : l'archive est illisible");
  }
  const document = zip.noms.find((n) => /^visio\/document\.xml$/i.test(n));
  if (!document) throw new Error("ce n'est pas un dessin Visio (.vsdx) : il n'a pas de document Visio");
  const nomFichier = (chemin.split(/[\\/]/).pop() ?? "").trim() || "dessin.vsdx";
  const titre = nomFichier.replace(/\.[^.]*$/, "").trim().slice(0, 200) || "Schéma importé";

  // Les maîtres : leurs noms, et leur forme (ce que leurs instances ne redisent pas).
  const maitres = new Map<string, { universel: string; affiche: string; forme?: ElementXml }>();
  const fichierMaitres = "visio/masters/masters.xml";
  const texteMaitres = await zip.texte(fichierMaitres);
  if (texteMaitres) {
    const liens = await liensDe(zip, fichierMaitres);
    for (const m of enfantsNommes(lireXml(texteMaitres), "Master")) {
      const partie = liens.get(idDeLien(enfantsNommes(m, "Rel")[0]) ?? "");
      const contenu = partie ? await zip.texte(partie) : undefined;
      const forme = contenu ? enfantsNommes(enfantsNommes(lireXml(contenu), "Shapes")[0] ?? lireXml("<a/>"), "Shape")[0] : undefined;
      maitres.set(m.attributs.ID ?? "", {
        universel: m.attributs.NameU ?? m.attributs.Name ?? "",
        affiche: m.attributs.Name ?? m.attributs.NameU ?? "",
        ...(forme ? { forme } : {}),
      });
    }
  }

  // Les pages : les arrière-plans ne sont pas repris (le compte rendu le dit).
  const fichierPages = "visio/pages/pages.xml";
  const textePages = await zip.texte(fichierPages);
  if (!textePages) throw new Error("ce dessin Visio n'a aucune page");
  const liensPages = await liensDe(zip, fichierPages);
  const toutes = enfantsNommes(lireXml(textePages), "Page");
  const arrierePlans = toutes.filter((p) => p.attributs.Background === "1").map((p) => (p.attributs.Name ?? p.attributs.NameU ?? "").trim()).filter(Boolean);
  const avant = toutes.filter((p) => p.attributs.Background !== "1");
  if (avant.length === 0) throw new Error("ce dessin Visio n'a aucune page de premier plan");
  if (avant.length > PAGES_MAX) throw new Error(`ce dessin Visio a plus de ${PAGES_MAX} pages`);

  const schema = schemaVide(titre);
  const plusieurs = avant.length > 1;
  if (plusieurs) {
    schema.pages = avant.map((p, rang) => ({ id: nouvelId("p"), nom: (p.attributs.Name ?? p.attributs.NameU ?? "").trim().slice(0, NOM_PAGE_MAX) || `Page ${rang + 1}` }));
  }
  const inconnues = new Map<string, FormeInconnue>();
  const images: ImageImportee[] = [];
  let sansExtremite = 0;
  let imagesLaissees = 0;
  let textes = 0;
  let formes = 0;
  const traces = new Set<FormeLien>();
  let numeroCable = 0;

  for (const [rang, p] of avant.entries()) {
    const page = schema.pages?.[rang]?.id;
    const partie = liensPages.get(idDeLien(enfantsNommes(p, "Rel")[0]) ?? "");
    const contenu = partie ? await zip.texte(partie) : undefined;
    if (!partie || !contenu) continue;
    const racine = lireXml(contenu);
    const feuille = enfantsNommes(p, "PageSheet")[0];
    const hauteurPage = Number(cellules(feuille).find((c) => c.attributs.N === "PageHeight")?.attributs.V) || 8.5;
    // De Visio (pouces, origine en bas à gauche) au plan de kyfRev (pixels, origine en haut à gauche).
    const versPlan = (q: Point): Point => ({ x: Math.round(q.x * PIXELS_PAR_POUCE), y: Math.round((hauteurPage - q.y) * PIXELS_PAR_POUCE) });
    const centre = (b: Boite): Point => versPlan({ x: b.x + b.largeur / 2, y: b.y + b.hauteur / 2 });
    const coinHaut = (b: Boite): Point => versPlan({ x: b.x, y: b.y + b.hauteur });
    const taille = (b: Boite) => ({ largeur: Math.max(20, Math.round(b.largeur * PIXELS_PAR_POUCE)), hauteur: Math.max(20, Math.round(b.hauteur * PIXELS_PAR_POUCE)) });
    const lu: Lu = { equipements: [], connecteurs: [], conteneurs: [], images: [], textes: [] };
    parcourir(enfantsNommes(racine, "Shapes")[0]?.enfants ?? [], maitres, { x: 0, y: 0 }, lu);
    const surLaPage = <T extends { page?: string }>(element: T): T => (page ? { ...element, page } : element);

    // Les conteneurs d'abord : des zones, où les équipements se rangent.
    const zones: { groupe: Groupe; boite: Boite }[] = [];
    for (const c of lu.conteneurs) {
      const groupe: Groupe = surLaPage<Groupe>({
        id: nouvelId("g"),
        nom: (texteDe(c.forme).split("\n")[0] ?? "").slice(0, 120),
        genre: "zone",
        membres: [],
        position: coinHaut(c.boite),
        taille: taille(c.boite),
      });
      schema.groupes.push(groupe);
      zones.push({ groupe, boite: c.boite });
    }

    // Les équipements : reconnus, sinon proposés ; leur texte est leur nom, leurs données leur adresse et leur inventaire.
    const parIdVisio = new Map<string, Equipement>();
    const boites = new Map<string, Boite>();
    for (const e of lu.equipements) {
      const noms = nomsDe(e.forme);
      const reconnu = typeReconnu(noms);
      const affiche = e.forme.nomMaitre?.affiche || e.forme.el.attributs.Name || e.forme.nomMaitre?.universel || "Forme";
      const nomForme = affiche.replace(/\.\d+$/, "").trim();
      let type = reconnu;
      if (!type) {
        const cle = nomNormalise(nomForme);
        const retenu = retenus[cle];
        const propose = retenu && typeConnu(retenu) ? undefined : typePropose(nomForme);
        type = retenu && typeConnu(retenu) ? retenu : (propose?.type ?? "generique");
        const connue = inconnues.get(cle) ?? {
          nom: nomForme,
          ids: [],
          type,
          ...(retenu && typeConnu(retenu) ? { retenu: true } : propose ? { mot: propose.mot } : {}),
        };
        inconnues.set(cle, connue);
        const equipement = creerEquipement(schema, type, centre(e.boite));
        connue.ids.push(equipement.id);
        parIdVisio.set(e.id, equipement);
      } else parIdVisio.set(e.id, creerEquipement(schema, type, centre(e.boite)));
      const equipement = parIdVisio.get(e.id) as Equipement;
      if (page) equipement.page = page;
      boites.set(equipement.id, e.boite);
      const texte = texteDe(e.forme);
      if (texte) equipement.nom = (texte.split("\n")[0] ?? "").slice(0, 120);
      const d = donneesDe(e.forme);
      if (d.ip) {
        const prefixe = d.masque ? prefixeDuMasque(d.masque) : undefined;
        equipement.gestion = { adresse: `${d.ip}${prefixe !== undefined ? `/${prefixe}` : ""}`.slice(0, 64) };
      }
      if (d.hote) equipement.nomHote = d.hote.slice(0, 120);
      if (d.fabricant) equipement.fabricant = d.fabricant.slice(0, 300);
      if (d.reference) equipement.reference = d.reference.slice(0, 300);
      if (d.serie) equipement.serie = d.serie.slice(0, 80);
      if (d.inventaire) equipement.inventaire = d.inventaire.slice(0, 80);
      if (d.salle) equipement.salle = d.salle.slice(0, 300);
      if (d.site) equipement.site = d.site.slice(0, 300);
      // Dans la plus petite zone qui contient son centre.
      const c = { x: e.boite.x + e.boite.largeur / 2, y: e.boite.y + e.boite.hauteur / 2 };
      const zone = zones
        .filter((z) => c.x >= z.boite.x && c.x <= z.boite.x + z.boite.largeur && c.y >= z.boite.y && c.y <= z.boite.y + z.boite.hauteur)
        .sort((a, b) => a.boite.largeur * a.boite.hauteur - b.boite.largeur * b.boite.hauteur)[0];
      zone?.groupe.membres.push(equipement.id);
    }

    // Les connecteurs : un câble entre deux équipements, collés (Connects) ou posés sur eux ; sinon laissés de côté.
    const colles = new Map<string, { debut?: string; fin?: string }>();
    for (const c of enfantsNommes(enfantsNommes(racine, "Connects")[0] ?? lireXml("<a/>"), "Connect")) {
      const de = c.attributs.FromSheet ?? "";
      const bout = colles.get(de) ?? {};
      if (/^Begin/.test(c.attributs.FromCell ?? "")) bout.debut = c.attributs.ToSheet;
      else if (/^End/.test(c.attributs.FromCell ?? "")) bout.fin = c.attributs.ToSheet;
      colles.set(de, bout);
    }
    const sous = (q: Point): Equipement | undefined =>
      [...boites.entries()]
        .filter(([, b]) => q.x >= b.x - 0.05 && q.x <= b.x + b.largeur + 0.05 && q.y >= b.y - 0.05 && q.y <= b.y + b.hauteur + 0.05)
        .map(([id]) => schema.equipements.find((x) => x.id === id))
        .find(Boolean);
    for (const c of lu.connecteurs) {
      const colle = colles.get(c.forme.el.attributs.ID ?? "") ?? {};
      const a = (colle.debut ? parIdVisio.get(colle.debut) : undefined) ?? sous(c.debut);
      const b = (colle.fin ? parIdVisio.get(colle.fin) : undefined) ?? sous(c.fin);
      if (!a || !b || a.id === b.id) {
        sansExtremite++;
        continue;
      }
      const points = c.points.map(versPlan);
      const axeDroit = (p: Point, q: Point) => Math.abs(p.x - q.x) < 1 || Math.abs(p.y - q.y) < 1;
      const chaine = [versPlan(c.debut), ...points, versPlan(c.fin)];
      const forme: FormeLien = c.courbe ? "courbe" : points.length > 0 && chaine.every((p, i) => i === 0 || axeDroit(chaine[i - 1] as Point, p)) ? "coudee" : "droite";
      traces.add(forme);
      const nom = texteDe(c.forme).split("\n")[0] ?? "";
      const lien: Lien = {
        id: nouvelId("l"),
        a: boutDeLien(schema, a, "", ++numeroCable, "cuivre"),
        b: boutDeLien(schema, b, "", numeroCable, "cuivre"),
        support: "cuivre",
        statut: "actif",
        ...(nom ? { nom: nom.slice(0, 300) } : {}),
        ...(forme !== "droite" ? { forme } : {}),
        // Une courbe garde sa courbure : son point du milieu, s'il en a un, dit de combien elle s'écarte.
        ...(forme === "courbe" && points.length > 0
          ? { courbure: courbureVers(a.position, b.position, points[Math.floor(points.length / 2)] as Point) }
          : {}),
        points: forme === "courbe" ? [] : points,
      };
      schema.liens.push(lien);
    }

    // Les images : posées comme images objets, à leur place ; un format que kyfRev ne montre pas est laissé.
    const liensPage = await liensDe(zip, partie);
    for (const im of lu.images) {
      const donnees = enfantsNommes(im.forme.el, "ForeignData")[0];
      const media = liensPage.get(idDeLien(donnees ? enfantsNommes(donnees, "Rel")[0] : undefined) ?? "");
      const contenuImage = media ? await zip.octets(media) : undefined;
      const extension = contenuImage ? typeImage(contenuImage) : undefined;
      if (!contenuImage || !extension) {
        imagesLaissees++;
        continue;
      }
      const nom = `${slug(titre)}-${slug(media?.split("/").pop()?.replace(/\.[^.]*$/, "") ?? "image")}.${extension}`;
      if (!images.some((i) => i.nom === nom)) {
        images.push({ nom, octets: contenuImage });
        retenirImage(nom, `data:${extension === "png" ? "image/png" : "image/jpeg"};base64,${base64(contenuImage)}`);
      }
      const annotation: Annotation = surLaPage<Annotation>({
        id: nouvelId("n"),
        texte: texteDe(im.forme).slice(0, 300),
        forme: "image",
        fichier: nom,
        position: coinHaut(im.boite),
        ...taille(im.boite),
      });
      schema.annotations.push(annotation);
    }

    // Les textes et les formes simples.
    for (const t of lu.textes) {
      const texte = texteDe(t.forme);
      if (t.simple) {
        formes++;
        schema.annotations.push(
          surLaPage<Annotation>({ id: nouvelId("n"), texte, forme: t.ellipse ? "ovale" : "boite", position: coinHaut(t.boite), ...taille(t.boite) }),
        );
      } else {
        textes++;
        schema.annotations.push(surLaPage<Annotation>({ id: nouvelId("n"), texte, forme: "texte", position: coinHaut(t.boite), taille: 14 }));
      }
    }
  }

  const lecture = lireSchema(JSON.parse(JSON.stringify(schema)));
  if (new TextEncoder().encode(ecrireSchema(lecture.schema)).length > 8 * 1024 * 1024) throw new Error("le schéma importé dépasserait 8 Mo");
  const formesInconnues = [...inconnues.values()];
  const inconnus = formesInconnues.flatMap((f) => f.ids);
  const equipements = lecture.schema.equipements;
  const compteRendu: CompteRendu = {
    equipements: equipements.length,
    cables: lecture.schema.liens.length,
    zones: lecture.schema.groupes.length,
    textes,
    inconnus,
    courbes: lecture.schema.liens.filter((l) => l.forme === "courbe").length,
    sansExtremite,
    pages: avant.length,
    visio: {
      fichier: nomFichier,
      nomsPages: plusieurs ? (lecture.schema.pages ?? []).map((p) => p.nom) : [(avant[0]?.attributs.Name ?? "").trim() || "Page 1"],
      reconnus: equipements.length - inconnus.length,
      inconnues: formesInconnues,
      trace: traces.size === 1 ? ([...traces][0] as FormeLien) : traces.size === 0 ? "droite" : "divers",
      adresses: equipements.filter((e) => e.gestion?.adresse).length,
      nomsHotes: equipements.filter((e) => e.nomHote).length,
      conteneurs: lecture.schema.groupes.length,
      formes,
      images: lecture.schema.annotations.filter((n) => n.forme === "image").length,
      imagesLaissees,
      arrierePlans,
    },
  };
  return { schema: lecture.schema, erreurs: lecture.erreurs, compteRendu, images };
}

/** Le nom d'un type, pour le compte rendu. */
export const nomDuType = (type: string): string => definition(type).nom;

/**
 * Applique les types choisis aux formes inconnues (« Devient ») : chaque équipement d'une forme prend le type choisi
 * pour elle. Rend le nombre d'équipements changés.
 */
export function appliquerChoix(schema: Schema, inconnues: readonly FormeInconnue[], choix: ReadonlyMap<string, string>): number {
  let changes = 0;
  for (const forme of inconnues) {
    const type = choix.get(forme.nom);
    if (!type || type === forme.type || !typeConnu(type)) continue;
    for (const e of schema.equipements) {
      if (forme.ids.includes(e.id)) {
        e.type = type;
        changes++;
      }
    }
  }
  return changes;
}
