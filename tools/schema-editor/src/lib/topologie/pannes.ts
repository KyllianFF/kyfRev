// « Trouver la panne » (34B) : une copie d'un schéma, une à trois fautes posées dedans, à désigner. La copie ne vit
// qu'en mémoire : rien n'est écrit, ni sur l'original ni ailleurs. Chaque faute posée est une de celles que le diagnostic
// sait reconnaître, et la correction reprend sa phrase.

import { reseauDe } from "./adressage";
import {
  adressesIpv4,
  type Constat,
  diagnostiquer,
  type GenreConstat,
  listeDesVlans,
  separerAdresse,
  vlansDeLaListe,
  vlansManquantsDuTrunk,
} from "./diagnostic";
import type { Equipement, Extremite, Lien, Schema } from "./modele";
import { equipementDe, interfaceDe } from "./modele";
import { pageValide, surLaPage } from "./pages";
import { champsDe, configDepuis, configDuBout, ecrireConfigDuBout, estTrunk } from "./vlans";

export type GenrePanne = "vlan-natif" | "vlan-trunk" | "masque" | "passerelle" | "adresse-double" | "port-coupe";

/** Une faute : son nom dans la liste des fautes possibles, sa question dans le volet, ce qu'elle touche, et son constat. */
export type DefinitionPanne = {
  valeur: GenrePanne;
  nom: string;
  question: string;
  cible: "lien" | "equipement";
  constat: GenreConstat;
};

/** Dans l'ordre de la planche : deux colonnes, les liens à gauche, les équipements à droite. */
export const PANNES: DefinitionPanne[] = [
  { valeur: "vlan-natif", nom: "VLAN natif différent", question: "VLAN natif différent aux deux bouts", cible: "lien", constat: "vlan-differents" },
  { valeur: "vlan-trunk", nom: "VLAN absent d'un trunk", question: "Un VLAN absent du trunk", cible: "lien", constat: "vlan-trunk" },
  { valeur: "masque", nom: "Masque faux", question: "Masque faux", cible: "equipement", constat: "masque" },
  { valeur: "passerelle", nom: "Passerelle hors du réseau", question: "Passerelle hors du réseau", cible: "equipement", constat: "passerelle" },
  { valeur: "adresse-double", nom: "Adresse en double", question: "Adresse en double", cible: "equipement", constat: "adresse-double" },
  { valeur: "port-coupe", nom: "Port coupé", question: "Port coupé", cible: "lien", constat: "interface-desactivee" },
];

export const definitionPanne = (genre: GenrePanne): DefinitionPanne =>
  PANNES.find((p) => p.valeur === genre) ?? (PANNES[0] as DefinitionPanne);

/** Le nombre de fautes : un, deux ou trois, ou tiré au hasard entre un et trois. */
export type NombreDePannes = 1 | 2 | 3 | "hasard";
export const NOMBRE_PAR_DEFAUT: NombreDePannes = 2;

export type ReglagesExercice = {
  /** La page où les fautes se posent ; vide : la première. */
  page: string;
  nombre: NombreDePannes;
  genres: GenrePanne[];
};

/** Une faute posée : ce qu'elle touche (le premier est celui à montrer) et la phrase du diagnostic qui la dit. */
export type Panne = { genre: GenrePanne; objets: string[]; message: string };

export type Exercice = { schema: Schema; pannes: Panne[]; /** Ce que le diagnostic disait déjà de l'original. */ deja: Constat[] };

/** Un tirage entre 0 (compris) et 1 (exclu) : `Math.random`, ou un tirage réglé dans les essais. */
export type Tirage = () => number;

function melanger<T>(liste: T[], tirage: Tirage): T[] {
  const copie = [...liste];
  for (let i = copie.length - 1; i > 0; i--) {
    const j = Math.floor(tirage() * (i + 1));
    [copie[i], copie[j]] = [copie[j] as T, copie[i] as T];
  }
  return copie;
}

const cle = (c: Constat) => `${c.genre}|${c.message}`;

/** Les bouts d'un lien qui portent une adresse ou une configuration : ses deux extrémités. */
const extremites = (lien: Lien): Extremite[] => [lien.a, lien.b];

// --- Poser une faute ----------------------------------------------------------------------------------------------------

/** Pose une faute sur un objet de la copie ; faux si elle ne s'y pose pas. */
function poser(schema: Schema, genre: GenrePanne, objet: string, tirage: Tirage): boolean {
  const lien = schema.liens.find((l) => l.id === objet);
  const equipement = equipementDe(schema, objet);
  switch (genre) {
    case "vlan-natif":
      return lien ? changerNatif(schema, lien, tirage) : false;
    case "vlan-trunk":
      return lien ? retirerUnVlan(schema, lien, tirage) : false;
    case "port-coupe":
      return lien ? couperUnPort(schema, lien, tirage) : false;
    case "masque":
      return equipement ? elargirLeMasque(equipement, tirage) : false;
    case "passerelle":
      return equipement ? deplacerLaPasserelle(schema, equipement, tirage) : false;
    case "adresse-double":
      return equipement ? doublerUneAdresse(schema, equipement, tirage) : false;
  }
}

function changerNatif(schema: Schema, lien: Lien, tirage: Tirage): boolean {
  if (!estTrunk(schema, lien)) return false;
  const bout = tirage() < 0.5 ? lien.a : lien.b;
  const config = configDuBout(schema, bout);
  const { nonTague, tagues } = champsDe(config);
  const connus = schema.vlans.map((v) => v.numero).filter((n) => n !== nonTague);
  const autre = nonTague === undefined || nonTague !== 1 ? 1 : (connus[0] ?? 999);
  ecrireConfigDuBout(schema, bout, configDepuis({ nonTague: autre, ...(tagues ? { tagues } : {}) }, config));
  return true;
}

function retirerUnVlan(schema: Schema, lien: Lien, tirage: Tirage): boolean {
  if (!estTrunk(schema, lien)) return false;
  // Un VLAN tagué, dont les deux côtés se servent : une fois retiré des deux bouts, il manque au trunk.
  const tagues = [...vlansDeLaListe(champsDe(configDuBout(schema, lien.a)).tagues)];
  const candidats = melanger(tagues, tirage);
  for (const v of candidats) {
    const essai = structuredClone(schema);
    const copie = essai.liens.find((l) => l.id === lien.id) as Lien;
    for (const bout of extremites(copie)) {
      const config = configDuBout(essai, bout);
      const { nonTague, tagues: liste } = champsDe(config);
      const reste = [...vlansDeLaListe(liste)].filter((n) => n !== v);
      if (reste.length === 0) return false;
      ecrireConfigDuBout(
        essai,
        bout,
        configDepuis({ tagues: listeDesVlans(reste), ...(nonTague !== undefined ? { nonTague } : {}) }, config),
      );
    }
    if (vlansManquantsDuTrunk(essai, copie).includes(v)) {
      Object.assign(schema, essai);
      return true;
    }
  }
  return false;
}

function couperUnPort(schema: Schema, lien: Lien, tirage: Tirage): boolean {
  const actifs = extremites(lien)
    .map((bout) => interfaceDe(schema, bout))
    .filter((i) => i !== undefined && i.admin === "actif");
  const iface = melanger(actifs, tirage)[0];
  if (!iface) return false;
  iface.admin = "desactive";
  return true;
}

/** Une adresse de l'équipement, réécrite : celle d'une interface, ou celle de gestion. */
function reecrire(e: Equipement, adresse: string, changer: (prefixe: number) => { adresse: string; prefixe: number }): boolean {
  for (const i of e.interfaces) {
    const a = i.adresses.find((x) => x.adresse.trim() === adresse && x.prefixe !== undefined);
    if (!a || a.prefixe === undefined) continue;
    const nouvelle = changer(a.prefixe);
    a.adresse = nouvelle.adresse;
    a.prefixe = nouvelle.prefixe;
    // La même adresse écrite aussi comme adresse de gestion suit.
    if (e.gestion?.adresse && separerAdresse(e.gestion.adresse).adresse === adresse) {
      e.gestion.adresse = `${nouvelle.adresse}/${nouvelle.prefixe}`;
    }
    return true;
  }
  if (!e.gestion?.adresse) return false;
  const { adresse: actuelle, prefixe } = separerAdresse(e.gestion.adresse);
  if (actuelle !== adresse || prefixe === undefined) return false;
  const nouvelle = changer(prefixe);
  e.gestion.adresse = `${nouvelle.adresse}/${nouvelle.prefixe}`;
  return true;
}

function elargirLeMasque(e: Equipement, tirage: Tirage): boolean {
  const adresse = melanger(
    adressesIpv4(e).filter((a) => a.prefixe >= 16 && a.prefixe <= 30),
    tirage,
  )[0];
  if (!adresse) return false;
  return reecrire(e, adresse.adresse, (p) => ({ adresse: adresse.adresse, prefixe: p - 8 }));
}

function deplacerLaPasserelle(schema: Schema, e: Equipement, tirage: Tirage): boolean {
  const sienne = adressesIpv4(e)[0];
  if (!sienne || !e.passerelle) return false;
  const ici = reseauDe(sienne.adresse, sienne.prefixe);
  // La passerelle d'un autre réseau du schéma, comme celle d'à côté recopiée par erreur ; sinon la fin d'un autre réseau.
  const autres = schema.equipements
    .filter((x) => x.id !== e.id && x.passerelle)
    .map((x) => separerAdresse(x.passerelle as string).adresse)
    .filter((p) => reseauDe(p, sienne.prefixe) !== ici);
  const reseaux = schema.equipements
    .flatMap((x) => adressesIpv4(x))
    .map((a) => reseauDe(a.adresse, a.prefixe))
    .filter((r): r is string => r !== null && r !== ici);
  const finDe = (reseau: string) => {
    const [base = "", prefixe = "24"] = reseau.split("/");
    const parties = base.split(".").map(Number);
    if (Number(prefixe) > 24 || parties.length !== 4) return null;
    return `${parties[0]}.${parties[1]}.${parties[2]}.254`;
  };
  const choix = melanger([...new Set(autres)], tirage)[0] ?? melanger(reseaux.map(finDe).filter((p) => p !== null), tirage)[0];
  if (!choix) return false;
  e.passerelle = choix;
  return true;
}

function doublerUneAdresse(schema: Schema, e: Equipement, tirage: Tirage): boolean {
  for (const sienne of melanger(adressesIpv4(e), tirage)) {
    const reseau = reseauDe(sienne.adresse, sienne.prefixe);
    const voisines = schema.equipements
      .filter((x) => x.id !== e.id)
      .flatMap((x) => adressesIpv4(x))
      .filter((a) => reseauDe(a.adresse, sienne.prefixe) === reseau && a.adresse !== sienne.adresse);
    const prise = melanger(voisines, tirage)[0];
    if (prise) return reecrire(e, sienne.adresse, (p) => ({ adresse: prise.adresse, prefixe: p }));
  }
  return false;
}

// --- L'exercice -----------------------------------------------------------------------------------------------------------

/** Les objets de la page où une faute de ce genre pourrait se poser. */
function candidats(schema: Schema, page: string, genre: GenrePanne): string[] {
  const vue = surLaPage(schema, page);
  if (definitionPanne(genre).cible === "equipement") return vue.equipements.map((e) => e.id);
  // Un lien dont les deux bouts sont sur la page : son panneau montre ses deux bouts.
  const ici = new Set(vue.equipements.map((e) => e.id));
  return schema.liens.filter((l) => ici.has(l.a.equipement) && ici.has(l.b.equipement)).map((l) => l.id);
}

/** Le nombre de fautes voulu : tiré entre un et trois au hasard. */
export const nombreVoulu = (nombre: NombreDePannes, tirage: Tirage): number =>
  nombre === "hasard" ? 1 + Math.min(2, Math.floor(tirage() * 3)) : nombre;

/**
 * Prépare un exercice : une copie du schéma (l'original n'est pas touché), et autant de fautes que voulu, chacune sur
 * un objet différent de la page, chacune reconnue par le diagnostic sans rien changer à ce qu'il disait déjà. Moins
 * de fautes que voulu quand le schéma ne s'y prête pas ; aucune s'il n'a rien où les poser.
 */
export function preparerExercice(original: Schema, reglages: ReglagesExercice, tirage: Tirage = Math.random): Exercice {
  let schema = structuredClone(original);
  const page = pageValide(schema, reglages.page);
  const deja = diagnostiquer(schema).filter((c) => c.niveau === "avertissement");
  // Un objet que le diagnostic signale déjà ne reçoit pas de faute : on ne saurait pas laquelle on désigne.
  const signales = new Set(deja.flatMap((c) => c.objets));
  const voulu = nombreVoulu(reglages.nombre, tirage);
  const genres = reglages.genres.length > 0 ? reglages.genres : PANNES.map((p) => p.valeur);
  const essais = melanger(
    genres.flatMap((genre) => candidats(schema, page, genre).filter((id) => !signales.has(id)).map((objet) => ({ genre, objet }))),
    tirage,
  );
  // Les genres d'abord variés : une faute de chaque genre coché, avant d'en reprendre un.
  const parGenre = new Map<GenrePanne, { genre: GenrePanne; objet: string }[]>();
  for (const e of essais) parGenre.set(e.genre, [...(parGenre.get(e.genre) ?? []), e]);
  const ordreDesGenres = melanger([...parGenre.keys()], tirage);
  const alternes: { genre: GenrePanne; objet: string }[] = [];
  for (let rang = 0; alternes.length < essais.length; rang++) {
    for (const g of ordreDesGenres) {
      const e = parGenre.get(g)?.[rang];
      if (e) alternes.push(e);
    }
  }

  const pannes: Panne[] = [];
  const touches = new Set<string>();
  let avant = new Set(diagnostiquer(schema).map(cle));
  for (const { genre, objet } of alternes) {
    if (pannes.length >= voulu) break;
    if (touches.has(objet)) continue;
    const essai = structuredClone(schema);
    if (!poser(essai, genre, objet, tirage)) continue;
    const apres = diagnostiquer(essai);
    const nouveaux = apres.filter((c) => !avant.has(cle(c)));
    const perdus = [...avant].filter((k) => !apres.some((c) => cle(c) === k));
    const attendu = definitionPanne(genre).constat;
    // La faute se reconnaît à un seul constat neuf, du bon genre, sur cet objet ; rien de ce qui était dit ne disparaît.
    const sien = nouveaux[0];
    if (nouveaux.length !== 1 || !sien || sien.genre !== attendu || !sien.objets.includes(objet) || perdus.length > 0) continue;
    // Une adresse en double se désigne sur l'un ou l'autre des deux équipements ; une faute de lien, sur le lien.
    const autres = definitionPanne(genre).cible === "lien" ? [] : sien.objets.filter((o) => o !== objet && equipementDe(essai, o));
    const objets = [objet, ...autres];
    if (objets.some((o) => touches.has(o))) continue;
    schema = essai;
    avant = new Set(apres.map(cle));
    pannes.push({ genre, objets, message: sien.message });
    for (const o of objets) touches.add(o);
  }
  return { schema, pannes, deja };
}

// --- Désigner, puis corriger -------------------------------------------------------------------------------------------------

/** Ce que l'on a désigné : un objet et la faute qu'on y voit. */
export type Designation = { objet: string; genre: GenrePanne };

/** Une ligne de la correction : la faute, trouvée ou manquée, et ce qu'on avait désigné à sa place. */
export type LigneCorrection = {
  panne: Panne;
  trouvee: boolean;
  /** Le bon objet, une autre faute : celle qu'on avait désignée. */
  autreFaute?: GenrePanne;
};

export type Correction = {
  lignes: LigneCorrection[];
  trouvees: number;
  /** Désignés là où rien n'avait été posé : ce qu'en disait déjà l'original, sinon rien. */
  enTrop: { designation: Designation; deja?: string }[];
};

export function corriger(exercice: Exercice, designations: Designation[]): Correction {
  const utilisees = new Set<Designation>();
  const lignes = exercice.pannes.map((panne): LigneCorrection => {
    const ici = designations.filter((d) => panne.objets.includes(d.objet));
    const bonne = ici.find((d) => d.genre === panne.genre);
    for (const d of ici) utilisees.add(d);
    if (bonne) return { panne, trouvee: true };
    const autre = ici[0];
    return autre ? { panne, trouvee: false, autreFaute: autre.genre } : { panne, trouvee: false };
  });
  const enTrop = designations
    .filter((d) => !utilisees.has(d))
    .map((designation) => {
      const deja = exercice.deja.find((c) => c.objets.includes(designation.objet) && c.genre === definitionPanne(designation.genre).constat);
      return deja ? { designation, deja: deja.message } : { designation };
    });
  return { lignes, trouvees: lignes.filter((l) => l.trouvee).length, enTrop };
}

/** Le nom d'un objet du schéma, pour la correction : « PC-Prof », « le lien Cœur ↔ SW-Étage2 ». */
export function nomDeLObjet(schema: Schema, id: string): string {
  const e = equipementDe(schema, id);
  if (e) return e.nom;
  const lien = schema.liens.find((l) => l.id === id);
  if (!lien) return "?";
  return `le lien ${equipementDe(schema, lien.a.equipement)?.nom ?? "?"} ↔ ${equipementDe(schema, lien.b.equipement)?.nom ?? "?"}`;
}

/** Ce que dit la correction sous une faute. */
export function texteDeLaLigne(schema: Schema, ligne: LigneCorrection): string {
  if (ligne.trouvee) return "Trouvée.";
  if (!ligne.autreFaute) return "Manquée.";
  const objet = nomDeLObjet(schema, ligne.panne.objets[0] ?? "");
  const lequel = definitionPanne(ligne.panne.genre).cible === "lien" ? "Le bon lien" : "Le bon équipement";
  return `Manquée : vous aviez désigné « ${definitionPanne(ligne.autreFaute).nom} » sur ${objet}. ${lequel}, pas la bonne faute.`;
}

/**
 * Un repère numéroté sur le plan : une faute désignée (pendant l'exercice), trouvée ou manquée (après la correction) ; un écart
 * d'un schéma refait de mémoire (34C).
 */
/** `critique` : un point critique de la revue (52B), « ! » tant que le volet est fermé. */
export type Repere = { objet: string; numero: number | "!"; ton: "designe" | "trouvee" | "manquee" | "ecart" | "critique"; titre: string };
