// Décrire un réseau en une phrase (rangée 59, lot 6A). L'assistant, ou à défaut l'application elle-même (D1), dit quels
// équipements poser, et comment les relier ; tout ce fichier fait le reste : il vérifie chaque nom et chaque type contre
// le schéma, refuse ce qui ne tient pas en disant pourquoi, puis place les nouveaux comme « Réorganiser » le ferait, à
// côté de ce qui est déjà sur la page, sans rien y déplacer. Rien n'est écrit avant « Appliquer ».

import { definition, typeConnu } from "./catalogue";
import { ecrireSchema, lireSchema } from "./format";
import { type Equipement, type Extremite, GENRES_RELATION, type GenreRelation, nouvelId, type Point, reglerTraceCables, type Schema, schemaVide, traceCablesDe } from "./modele";
import { ajouterInterface, connecter, creerEquipement, interfaceIndisponible, relier } from "./operations";
import { aPlusieursPages, pageDeLElement, pageValide } from "./pages";
import { reorganiser } from "./reorganiser";

/** Au-delà, les équipements d'une phrase ne sont pas posés : le tiroir le dit. */
export const EQUIPEMENTS_MAX = 40;
const NOM_MAX = 40;

/** Ce qu'une phrase décrit : des noms et des types, jamais de place ni d'adresse. */
export type Description = {
  equipements: { type: string; nom: string; role?: string }[];
  liens: { de: string; vers: string }[];
  relations: { genre: string; de: string; vers: string }[];
  zones: { nom: string; membres: string[] }[];
  vlans: { numero?: number; nom: string }[];
  /** Ce que la phrase dit et qui n'est pas posé, déjà écrit pour le tiroir. */
  nonRepris: string[];
  /** Qui a lu la phrase : l'assistant, ou l'application sans lui (D1). */
  lecteur: "assistant" | "application";
};

const sansAccents = (s: string) => s.normalize("NFD").replace(/\p{M}/gu, "").toLowerCase();
const net = (texte: unknown, max = NOM_MAX): string => (typeof texte === "string" ? texte.replace(/\s+/g, " ").trim().slice(0, max) : "");
const cite = (texte: string) => `« ${texte} »`;

// --- Lire une phrase sans assistant (D1) -------------------------------------------------------------------------------

const NOMBRES: Record<string, number> = { un: 1, une: 1, deux: 2, trois: 3, quatre: 4, cinq: 5, six: 6, sept: 7, huit: 8, neuf: 9, dix: 10, onze: 11, douze: 12, quinze: 15, vingt: 20 };
const APOSTROPHE = "['’]";
/** Les mots d'un type, du plus long au plus court : « switch de cœur » avant « switch ». Sur un texte sans accents. */
const VOCABULAIRE: readonly [string, RegExp][] = [
  ["switch-coeur", new RegExp(`(?:switch(?:s|es)?|commutateurs?)\\s+(?:de\\s+)?c(?:oe|œ)urs?|c(?:oe|œ)urs?(?:\\s+de\\s+reseau)?`)],
  ["switch-distribution", /(?:switch(?:s|es)?|commutateurs?)\s+de\s+distribution/],
  ["switch", new RegExp(`(?:switch(?:s|es)?|commutateurs?)(?:\\s+d${APOSTROPHE}acces)?`)],
  ["pare-feu", /pare[-\s]?feux?|firewalls?/],
  ["routeur", /routeurs?/],
  ["sauvegarde", /serveurs?\s+de\s+sauvegarde/],
  ["esxi", /(?:serveurs?\s+)?esxi/],
  ["proxmox", /(?:serveurs?\s+)?proxmox/],
  ["hyperviseur", /hyperviseurs?/],
  ["serveur", /serveurs?/],
  ["nas", /nas/],
  ["san", /san/],
  ["controleur-wifi", /controleurs?\s+wi-?fi/],
  ["point-acces", new RegExp(`bornes?(?:\\s+wi-?fi)?|points?\\s+d${APOSTROPHE}acces(?:\\s+wi-?fi)?`)],
  ["portable", /(?:ordinateurs?\s+)?portables?/],
  ["pc", /postes?(?:\s+de\s+travail)?|pcs?|ordinateurs?(?:\s+fixes?)?/],
  ["imprimante", /imprimantes?/],
  ["telephone-ip", /telephones?(?:\s+ip)?/],
  ["camera-ip", /cameras?(?:\s+ip)?/],
  ["modem", /modems?|box/],
  ["onduleur", /onduleurs?/],
  ["passerelle-vpn", /passerelles?\s+vpn/],
  ["machine-virtuelle", /machines?\s+virtuelles?|vms?/],
  ["repartiteur", /repartiteurs?\s+de\s+charge|load\s+balancers?/],
];
const NOMBRE = `(\\d{1,2}|${Object.keys(NOMBRES).join("|")})\\s+`;
const TYPES_LUS = new RegExp(`(?<![\\p{L}\\d-])(?:${NOMBRE})?(${VOCABULAIRE.map(([, r]) => `(${r.source})`).join("|")})(?![\\p{L}\\d])`, "gu");
/** Ce qui relie, ou dit comment : la suite du morceau n'est pas lue sans assistant. */
const LIAISON = /(?<![\p{L}])(?:reli|connect|branch|cabl|synchronis|doubl|redond|agreg|en haute dispo|derriere|vers|sur l|sur un|sur une|entre|en vlan|vlan)/u;

/** Le nom court d'un type, qui préfixe les noms posés : FW-1, CŒUR-1, SW-1. */
const PREFIXES: Record<string, string> = {
  "pare-feu": "FW",
  routeur: "RTR",
  "switch-coeur": "CŒUR",
  "switch-distribution": "DIST",
  switch: "SW",
  serveur: "SRV",
  sauvegarde: "SAUV",
  esxi: "ESXi",
  proxmox: "PVE",
  hyperviseur: "HYP",
  nas: "NAS",
  san: "SAN",
  "controleur-wifi": "WLC",
  "point-acces": "AP",
  pc: "PC",
  portable: "PORTABLE",
  imprimante: "IMP",
  "telephone-ip": "TEL",
  "camera-ip": "CAM",
  modem: "MODEM",
  onduleur: "ONDULEUR",
  "passerelle-vpn": "VPN",
  "machine-virtuelle": "VM",
  repartiteur: "LB",
};

/** Les noms à donner à `n` équipements d'un type : « NAS » seul, « SW-1 » à « SW-3 » à plusieurs ; jamais un nom pris. */
function nomsPour(type: string, n: number, pris: Set<string>): string[] {
  const prefixe = type === "internet" ? "Internet" : (PREFIXES[type] ?? definition(type).court.toUpperCase());
  const noms: string[] = [];
  if (n === 1 && !pris.has(sansAccents(prefixe))) noms.push(prefixe);
  for (let k = 1; noms.length < n; k++) if (!pris.has(sansAccents(`${prefixe}-${k}`))) noms.push(`${prefixe}-${k}`);
  for (const nom of noms) pris.add(sansAccents(nom));
  return noms;
}

/**
 * Lit une phrase sans assistant (D1) : les nombres et les types seulement, morceau par morceau (entre virgules, points
 * et « et »). Ce qui relie (« reliés aux deux cœurs », « vers Internet ») n'est pas lu, et le tiroir le dit : sans
 * assistant, les câbles se tirent à la main. Internet, nommé n'importe où, est posé une fois s'il n'y est pas déjà.
 */
export function lirePhrase(texte: string, existants: readonly string[] = []): Description {
  const pris = new Set(existants.map(sansAccents));
  const compte = new Map<string, number>();
  const nonRepris: string[] = [];
  const phrase = texte.replace(/^[\s«"“]+|[\s»"”.]+$/g, "");
  for (const brut of phrase.split(/[,;.]|\s+et\s+/u)) {
    const morceau = brut.trim();
    if (!morceau) continue;
    const plat = sansAccents(morceau);
    const liaison = LIAISON.exec(plat);
    const lu = liaison ? plat.slice(0, liaison.index) : plat;
    let trouve = false;
    for (const m of lu.matchAll(TYPES_LUS)) {
      const k = m.slice(3).findIndex((g) => g !== undefined);
      const type = VOCABULAIRE[k]?.[0];
      if (!type) continue;
      trouve = true;
      const nombre = m[1] ? (NOMBRES[m[1]] ?? Number.parseInt(m[1], 10)) : 1;
      compte.set(type, (compte.get(type) ?? 0) + Math.max(1, nombre));
    }
    if (liaison) nonRepris.push(`${cite(morceau.slice(liaison.index).trim())} : sans assistant, les câbles se tirent à la main.`);
    else if (!trouve) nonRepris.push(`${cite(morceau)} : je n'y ai reconnu aucun équipement.`);
  }
  if (/(?<![\p{L}])internet(?![\p{L}])/u.test(sansAccents(phrase)) && !pris.has("internet")) compte.set("internet", 1);
  // Dans l'ordre de la phrase, Internet d'abord.
  const equipements = [...compte]
    .sort(([a], [b]) => Number(b === "internet") - Number(a === "internet"))
    .flatMap(([type, n]) => nomsPour(type, n, pris).map((nom) => ({ type, nom })));
  return { equipements, liens: [], relations: [], zones: [], vlans: [], nonRepris, lecteur: "application" };
}

// --- Lire la réponse de l'assistant -----------------------------------------------------------------------------------

/** La réponse de l'assistant, lue comme des données : seuls les champs connus, chaque texte borné. */
export function descriptionDeLAssistant(reponse: unknown): Description {
  const objet = (reponse && typeof reponse === "object" ? reponse : {}) as Record<string, unknown>;
  const liste = (nom: string) => (Array.isArray(objet[nom]) ? (objet[nom] as unknown[]) : []).filter((x): x is Record<string, unknown> => !!x && typeof x === "object");
  return {
    equipements: liste("equipements").map((e) => ({ type: net(e.type), nom: net(e.nom), ...(net(e.role, 80) ? { role: net(e.role, 80) } : {}) })),
    liens: liste("liens").map((l) => ({ de: net(l.de), vers: net(l.vers) })),
    relations: liste("relations").map((r) => ({ genre: net(r.genre), de: net(r.de), vers: net(r.vers) })),
    zones: liste("zones").map((z) => ({ nom: net(z.nom), membres: (Array.isArray(z.membres) ? z.membres : []).map((m) => net(m)).filter(Boolean) })),
    vlans: liste("vlans").map((v) => ({ nom: net(v.nom), ...(typeof v.numero === "number" && Number.isInteger(v.numero) ? { numero: v.numero } : {}) })),
    nonRepris: liste("non_repris").map((n) => `${cite(net(n.texte, 160))} : ${net(n.raison, 240)}`),
    lecteur: "assistant",
  };
}

/** Ce qui part vers l'assistant de ce qui est déjà sur la page : des noms et des types, ni adresse ni place. */
export function existantsDeLaPage(schema: Schema, page: string | undefined): string {
  return surLaPage(schema, page)
    .slice(0, 200)
    .map((e) => `- ${e.nom} (${e.type})`)
    .join("\n");
}

// --- Poser ------------------------------------------------------------------------------------------------------------

export type Pose = {
  /** Les objets posés : équipements, câbles, relations et zones. */
  nouveaux: Set<string>;
  equipements: number;
  cables: number;
  relations: number;
  zones: number;
  vlans: number;
  /** Ce qui n'est pas posé, et pourquoi : ajouté à ce que la phrase n'a pas repris. */
  refus: string[];
};

/** Un port où brancher un câble : le premier libre, sinon un nouveau. */
function portLibre(schema: Schema, e: Equipement): Extremite {
  const libre = e.interfaces.find((i) => interfaceIndisponible(schema, { equipement: e.id, interface: i.id }) === null);
  return { equipement: e.id, interface: (libre ?? ajouterInterface(schema, e.id)).id };
}

/** Les équipements dessinés sur la page montrée : tous, dans un schéma d'une seule page. */
const surLaPage = (schema: Schema, page: string | undefined) => {
  const ici = pageValide(schema, page);
  return schema.equipements.filter((e) => pageDeLElement(schema, e) === ici);
};

/**
 * Les places des nouveaux : rangés entre eux comme « Réorganiser » le ferait (par strates, six de front au plus), puis
 * posés d'un bloc à droite de ce qui est déjà sur la page, à hauteur du plus haut des existants qu'ils touchent. Ce qui
 * est derrière un autre de sa strate (le pare-feu derrière sa CPE) prend une ligne plus bas que lui.
 *
 * Sur un schéma vide (`vierge`), les préréglages de « Réorganiser » valent aussi, comme sur la maquette 59A : câbles à
 * angle en peignes, étiquettes épurées, tailles par rôle, quand le plan est dense, et seulement là où rien n'a été
 * réglé à la main. Sur un schéma déjà dessiné, rien de son tracé ni de son affichage ne change : les places se
 * cherchent pour les câbles tels qu'il les dessine.
 */
function placer(schema: Schema, nouveaux: readonly Equipement[], page: string | undefined, vierge: boolean): void {
  if (nouveaux.length === 0) return;
  const ids = new Set(nouveaux.map((e) => e.id));
  // Le tracé et l'affichage du vrai schéma, même vide : « Réorganiser » ne propose rien sur ce qui y a été réglé à la
  // main (des câbles courbes, une densité d'étiquettes choisie).
  const seuls = schemaVide();
  reglerTraceCables(seuls, traceCablesDe(schema));
  if (schema.affichage) seuls.affichage = { ...schema.affichage };
  seuls.equipements = nouveaux.map((e) => ({ ...e, page: undefined, position: { x: 0, y: 0 } }));
  seuls.liens = schema.liens.filter((l) => ids.has(l.a.equipement) && ids.has(l.b.equipement));
  seuls.relations = schema.relations.filter((r) => ids.has(r.de) && ids.has(r.vers));
  // Sans câble entre eux, « Réorganiser » range quand même par strates : une ligne par rôle.
  seuls.equipements.forEach((e, k) => (e.position = { x: k * 10, y: 0 }));
  const rangement = nouveaux.length >= 2 ? reorganiser(seuls, undefined, "hierarchie", { cablesDroits: !vierge && traceCablesDe(schema) === "droits" }) : null;
  if (vierge && rangement) {
    if (rangement.cables) reglerTraceCables(schema, "coudes");
    if (rangement.peignes) schema.cablesEnPeigne = true;
    if (rangement.epure) schema.affichage = { ...(schema.affichage ?? {}), densite: "epure" };
    for (const e of nouveaux) {
      const taille = rangement.tailles.get(e.id);
      if (taille && !e.taille) e.taille = taille;
    }
  }
  const places = new Map<string, Point>(nouveaux.map((e) => [e.id, rangement?.places.get(e.id) ?? { x: 0, y: 0 }]));
  const autres = surLaPage(schema, page).filter((e) => !ids.has(e.id));
  let [dx, dy] = [0, 0];
  if (autres.length > 0) {
    const [gauche, haut] = [Math.min(...[...places.values()].map((p) => p.x)), Math.min(...[...places.values()].map((p) => p.y))];
    const touches = autres.filter((e) => schema.liens.some((l) => (l.a.equipement === e.id && ids.has(l.b.equipement)) || (l.b.equipement === e.id && ids.has(l.a.equipement))));
    dx = Math.max(...autres.map((e) => e.position.x)) + 260 - gauche;
    dy = Math.min(...(touches.length > 0 ? touches : autres).map((e) => e.position.y)) + (touches.length > 0 ? 150 : 0) - haut;
  }
  for (const e of nouveaux) {
    const p = places.get(e.id) as Point;
    e.position = { x: Math.round(p.x + dx), y: Math.round(p.y + dy) };
  }
}

/**
 * Écrit une description sur un schéma : vérifie chaque nom et chaque type, pose ce qui tient, dit ce qui ne tient pas.
 * Rien de ce qui est déjà sur la page ne bouge. Sert à l'aperçu (sur une copie) et à « Appliquer » (sur le schéma).
 */
export function poser(schema: Schema, d: Description, page: string | undefined): Pose {
  const pose: Pose = { nouveaux: new Set(), equipements: 0, cables: 0, relations: 0, zones: 0, vlans: 0, refus: [] };
  const vierge = schema.equipements.length === 0 && schema.liens.length === 0;
  const parNom = new Map<string, Equipement>();
  for (const e of surLaPage(schema, page)) if (!parNom.has(sansAccents(e.nom.trim()))) parNom.set(sansAccents(e.nom.trim()), e);
  const crees: Equipement[] = [];
  for (const [k, voulu] of d.equipements.entries()) {
    if (k >= EQUIPEMENTS_MAX) {
      pose.refus.push(`Au-delà de ${EQUIPEMENTS_MAX} équipements, la phrase n'est pas posée : ${d.equipements.length - EQUIPEMENTS_MAX} de plus.`);
      break;
    }
    const [type, nom] = [net(voulu.type), net(voulu.nom)];
    if (!typeConnu(type)) {
      pose.refus.push(`${cite(nom || "?")} : le type ${cite(type || "?")} n'est pas au catalogue.`);
      continue;
    }
    if (nom && parNom.has(sansAccents(nom))) {
      pose.refus.push(`${cite(nom)} existe déjà : pas posé deux fois.`);
      continue;
    }
    const e = creerEquipement(schema, type, { x: 0, y: 0 });
    if (nom) e.nom = nom;
    if (voulu.role) e.role = net(voulu.role, 80);
    if (aPlusieursPages(schema)) e.page = pageValide(schema, page);
    parNom.set(sansAccents(e.nom.trim()), e);
    crees.push(e);
    pose.nouveaux.add(e.id);
  }
  pose.equipements = crees.length;
  const trouver = (nom: string) => parNom.get(sansAccents(net(nom)));
  const bouts = (de: string, vers: string, quoi: string): [Equipement, Equipement] | null => {
    const [a, b] = [trouver(de), trouver(vers)];
    if (!a || !b) {
      pose.refus.push(`${quoi} ${cite(net(de) || "?")} – ${cite(net(vers) || "?")} : ${cite(net(a ? vers : de) || "?")} n'est ni dans la phrase ni sur la page.`);
      return null;
    }
    if (a.id === b.id) {
      pose.refus.push(`${quoi} de ${cite(a.nom)} vers lui-même : pas posé.`);
      return null;
    }
    return [a, b];
  };
  for (const l of d.liens.slice(0, 3 * EQUIPEMENTS_MAX)) {
    const deux = bouts(l.de, l.vers, "Câble");
    if (!deux) continue;
    pose.nouveaux.add(connecter(schema, portLibre(schema, deux[0]), portLibre(schema, deux[1])).id);
    pose.cables++;
  }
  for (const r of d.relations.slice(0, EQUIPEMENTS_MAX)) {
    const genre = GENRES_RELATION.find((g) => g.valeur === r.genre)?.valeur;
    if (!genre) {
      pose.refus.push(`Relation ${cite(r.genre || "?")} : ce genre n'existe pas.`);
      continue;
    }
    const deux = bouts(r.de, r.vers, "Relation");
    if (!deux) continue;
    pose.nouveaux.add(relier(schema, { genre: genre as GenreRelation, de: deux[0].id, vers: deux[1].id }).id);
    pose.relations++;
  }
  placer(schema, crees, page, vierge);
  for (const z of d.zones.slice(0, 10)) {
    const nom = net(z.nom);
    const membres = z.membres.flatMap((m) => trouver(m) ?? []).filter((e) => pose.nouveaux.has(e.id));
    if (!nom || membres.length === 0) {
      pose.refus.push(`Zone ${cite(nom || "?")} : aucun de ses équipements n'est posé par la phrase.`);
      continue;
    }
    const xs = membres.map((e) => e.position.x);
    const ys = membres.map((e) => e.position.y);
    const [x, y] = [Math.min(...xs) - 90, Math.min(...ys) - 70];
    const groupe = { id: nouvelId("g"), ...(aPlusieursPages(schema) ? { page: pageValide(schema, page) } : {}), nom, genre: "zone" as const, membres: membres.map((e) => e.id), position: { x, y }, taille: { largeur: Math.max(...xs) + 90 - x, hauteur: Math.max(...ys) + 80 - y } };
    schema.groupes.push(groupe);
    pose.nouveaux.add(groupe.id);
    pose.zones++;
  }
  for (const v of d.vlans.slice(0, 20)) {
    const nom = net(v.nom);
    if (!nom) continue;
    if (v.numero !== undefined && (v.numero < 1 || v.numero > 4094)) {
      pose.refus.push(`VLAN ${cite(nom)} : ${v.numero} n'est pas un numéro de VLAN.`);
      continue;
    }
    if (schema.vlans.some((x) => (v.numero !== undefined && x.numero === v.numero) || sansAccents(x.nom) === sansAccents(nom))) {
      pose.refus.push(`Le VLAN ${cite(nom)} existe déjà.`);
      continue;
    }
    let numero = v.numero ?? 10;
    while (schema.vlans.some((x) => x.numero === numero)) numero += 10;
    schema.vlans.push({ id: nouvelId("v"), numero, nom, sousReseaux: [] });
    pose.vlans++;
  }
  return pose;
}

export type ApercuDescription = { schema: Schema; marques: Map<string, "ajout">; pose: Pose };

/** L'aperçu : la description posée sur une copie ; le plan la montre à la place du schéma, rien n'est écrit. */
export function apercuDeLaDescription(schema: Schema, d: Description, page: string | undefined): ApercuDescription {
  const copie = lireSchema(ecrireSchema(schema)).schema;
  const pose = poser(copie, d, page);
  return { schema: copie, marques: new Map([...pose.nouveaux].map((id) => [id, "ajout" as const])), pose };
}

const pluriel = (n: number, mot: string, mots = `${mot}s`) => `${n} ${n > 1 ? mots : mot}`;

/** « 10 équipements, 12 câbles, une relation » : la ligne d'en-tête du tiroir, et ce que lit le lecteur d'écran. */
export function resumeDeLaPose(p: Pose): string {
  const faits = [
    pluriel(p.equipements, "équipement"),
    p.cables > 0 ? pluriel(p.cables, "câble") : "",
    p.relations > 0 ? (p.relations === 1 ? "une relation" : pluriel(p.relations, "relation")) : "",
    p.zones > 0 ? (p.zones === 1 ? "une zone" : pluriel(p.zones, "zone")) : "",
    p.vlans > 0 ? pluriel(p.vlans, "VLAN", "VLAN") : "",
  ].filter(Boolean);
  return faits.join(", ");
}
