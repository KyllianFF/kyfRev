// Importer des sorties de commandes Cisco IOS et IOS-XE (35B) : ce que le switch a répondu, collé tel quel avec son
// invite (ou un fichier .txt déposé). kyfRev y lit les voisins CDP et LLDP, les VLAN, les trunks, les interfaces et la
// configuration, puis crée ou complète équipements, ports, câbles et VLAN. Aucune connexion aux équipements : du texte
// seulement. Rien n'est fait sans le compte rendu : « Garder » l'applique (Ctrl+Z le défait).

import { ipv4 } from "./adressage";
import { listeDesVlans, separerAdresse, vlansDeLaListe } from "./diagnostic";
import type { Equipement, Extremite, Interface, Point, Schema } from "./modele";
import { equipementDe, interfaceDe, liensDeLInterface, nouvelId } from "./modele";
import { ajouterInterface, connecter, creerEquipement } from "./operations";
import { configDepuis, configDuBout, ecrireConfigDuBout } from "./vlans";

// --- Lire les sorties -------------------------------------------------------------------------------------------------

export type GenreSortie = "cdp" | "lldp" | "vlan" | "trunk" | "config" | "ip";

/** Les commandes que kyfRev lit, dans l'ordre du panneau « Ce que kyfRev y lit ». */
export const COMMANDES: { genre: GenreSortie; commande: string; mots: string[] }[] = [
  { genre: "cdp", commande: "show cdp neighbors detail", mots: ["show", "cdp", "neighbors", "detail"] },
  { genre: "lldp", commande: "show lldp neighbors detail", mots: ["show", "lldp", "neighbors", "detail"] },
  { genre: "vlan", commande: "show vlan brief", mots: ["show", "vlan", "brief"] },
  { genre: "trunk", commande: "show interfaces trunk", mots: ["show", "interfaces", "trunk"] },
  { genre: "config", commande: "show running-config", mots: ["show", "running-config"] },
  { genre: "ip", commande: "show ip interface brief", mots: ["show", "ip", "interface", "brief"] },
];

export type Voisin = {
  /** Le nom annoncé (« Coeur.lycee.local »). */
  nom: string;
  adresse?: string;
  plateforme?: string;
  capacites: string;
  /** Le port de l'équipement lu, et celui du voisin. */
  local: string;
  distant: string;
};
export type VlanLu = { numero: number; nom: string; ports: string[] };
export type TrunkLu = { port: string; natif?: number; autorises?: string };
export type InterfaceLue = { nom: string; adresse?: string; coupee: boolean };

/** Une sortie lue : sa commande, ses lignes, et ce qu'elle a donné (voisins, VLAN, trunks, interfaces ; 1 pour la configuration). */
export type Sortie = { genre: GenreSortie | null; commande: string; lignes: number; nombre: number };

export type Lecture = {
  /** Le nom de l'équipement, lu dans son invite (« SW-Etage2# ») ou dans sa configuration. */
  hote?: string;
  invite?: string;
  sorties: Sortie[];
  voisins: Voisin[];
  vlans: VlanLu[];
  trunks: TrunkLu[];
  interfaces: InterfaceLue[];
  /** La configuration (show running-config), telle quelle. */
  configuration?: string;
  /** Ce que dit la configuration : nom d'hôte, passerelle, adresses des interfaces VLAN. */
  passerelle?: string;
  adressesVlan: { vlan: number; adresse: string; prefixe: number }[];
  lignes: number;
};

const INVITE = /^([A-Za-z0-9][\w.-]*)(?:\([^)]*\))?[#>]\s*(.*)$/;

/** La commande tapée, développée : « sh cdp nei det » → la commande de cdp ; rien si kyfRev ne la lit pas. */
export function commandeLue(tapee: string): GenreSortie | null {
  const mots = tapee.split("|")[0]?.trim().toLowerCase().split(/\s+/).filter(Boolean) ?? [];
  if (mots.length === 0) return null;
  for (const c of COMMANDES) {
    const attendus = c.genre === "config" ? [["show", "running-config"], ["show", "run"]] : [c.mots];
    for (const forme of attendus) {
      if (mots.length !== forme.length) continue;
      if (mots.every((m, i) => (forme[i] as string).startsWith(m) && m.length >= Math.min(2, (forme[i] as string).length))) return c.genre;
    }
  }
  // « show vlan » montre aussi le tableau de « show vlan brief ».
  if (mots.length === 2 && "show".startsWith(mots[0] as string) && mots[1] === "vlan") return "vlan";
  return null;
}

/** Sans invite : ce que le texte lui-même dit de la commande qui l'a produit. */
function genreDuTexte(lignes: string[]): GenreSortie | null {
  const texte = lignes.join("\n");
  if (/^Device ID:/m.test(texte)) return "cdp";
  if (/^Local Intf:/m.test(texte)) return "lldp";
  if (/^VLAN\s+Name\s+Status\s+Ports/m.test(texte)) return "vlan";
  if (/Vlans allowed on trunk/.test(texte)) return "trunk";
  if (/^Building configuration|^Current configuration|^hostname\s/m.test(texte)) return "config";
  if (/^Interface\s+IP-Address\s+OK\?/m.test(texte)) return "ip";
  return null;
}

export function lireSorties(texte: string): Lecture {
  const toutes = texte.replace(/\r\n?/g, "\n").split("\n");
  const lecture: Lecture = { sorties: [], voisins: [], vlans: [], trunks: [], interfaces: [], adressesVlan: [], lignes: 0 };
  lecture.lignes = toutes.filter((l) => l.trim()).length;
  // Le texte se découpe à chaque invite suivie d'une commande ; ce qui précède la première invite est une sortie sans invite.
  const blocs: { commande: string; genre: GenreSortie | null; lignes: string[] }[] = [];
  let courant: { commande: string; genre: GenreSortie | null; lignes: string[] } | null = null;
  for (const ligne of toutes) {
    const invite = INVITE.exec(ligne.trimEnd());
    if (invite?.[2] && /^sh/i.test(invite[2])) {
      lecture.hote ??= invite[1];
      lecture.invite ??= ligne.trim().slice(0, (invite[1] as string).length + 1);
      courant = { commande: invite[2].trim(), genre: commandeLue(invite[2]), lignes: [] };
      blocs.push(courant);
      continue;
    }
    if (!courant) {
      courant = { commande: "", genre: null, lignes: [] };
      blocs.push(courant);
    }
    courant.lignes.push(ligne);
  }
  for (const bloc of blocs) {
    if (!bloc.commande && bloc.lignes.every((l) => !l.trim())) continue;
    const genre = bloc.genre ?? (bloc.commande ? null : genreDuTexte(bloc.lignes));
    const commande = bloc.commande || COMMANDES.find((c) => c.genre === genre)?.commande || "";
    let nombre = 0;
    const ajouter = <T>(liste: T[], lus: T[]) => {
      liste.push(...lus);
      nombre = lus.length;
    };
    if (genre === "cdp") ajouter(lecture.voisins, lireCdp(bloc.lignes));
    else if (genre === "lldp") ajouter(lecture.voisins, lireLldp(bloc.lignes));
    else if (genre === "vlan") ajouter(lecture.vlans, lireVlans(bloc.lignes));
    else if (genre === "trunk") ajouter(lecture.trunks, lireTrunks(bloc.lignes));
    else if (genre === "ip") ajouter(lecture.interfaces, lireInterfaces(bloc.lignes));
    else if (genre === "config") {
      lireConfiguration(lecture, bloc.lignes);
      nombre = 1;
    }
    lecture.sorties.push({ genre, commande, lignes: bloc.lignes.filter((l) => l.trim()).length, nombre });
  }
  return lecture;
}

/** Les blocs d'une sortie de voisins, séparés par une ligne de tirets. */
function parBlocs(lignes: string[]): string[][] {
  const blocs: string[][] = [[]];
  for (const l of lignes) {
    if (/^-{5,}\s*$/.test(l.trim())) blocs.push([]);
    else blocs.at(-1)?.push(l);
  }
  return blocs.filter((b) => b.some((l) => l.trim()));
}

const champ = (bloc: string[], motif: RegExp): string | undefined => {
  for (const l of bloc) {
    const m = motif.exec(l);
    if (m?.[1]) return m[1].trim();
  }
  return undefined;
};

function lireCdp(lignes: string[]): Voisin[] {
  const voisins: Voisin[] = [];
  for (const bloc of parBlocs(lignes)) {
    const nom = champ(bloc, /^\s*Device ID:\s*(\S+)/i);
    const ports = bloc.map((l) => /Interface:\s*([^,]+),\s*Port ID \(outgoing port\):\s*(\S+)/i.exec(l)).find((m) => m);
    if (!nom || !ports?.[1] || !ports[2]) continue;
    const plateforme = champ(bloc, /Platform:\s*([^,]+)/i);
    const adresse = champ(bloc, /IP(?:v4)? address:\s*(\d+\.\d+\.\d+\.\d+)/i);
    voisins.push({
      nom,
      capacites: champ(bloc, /Capabilities:\s*(.+)$/i) ?? "",
      local: ports[1].trim(),
      distant: ports[2].trim(),
      ...(adresse ? { adresse } : {}),
      ...(plateforme ? { plateforme: plateforme.replace(/^cisco\s+/i, "").trim() } : {}),
    });
  }
  return voisins;
}

function lireLldp(lignes: string[]): Voisin[] {
  const voisins: Voisin[] = [];
  for (const bloc of parBlocs(lignes)) {
    const local = champ(bloc, /^\s*Local Intf:\s*(\S+)/i);
    const distant = champ(bloc, /^\s*Port id:\s*(\S+)/i);
    const nom = champ(bloc, /^\s*System Name:\s*(\S+)/i) ?? champ(bloc, /^\s*Chassis id:\s*(\S+)/i);
    if (!local || !distant || !nom) continue;
    const adresse = champ(bloc, /^\s*IP:\s*(\d+\.\d+\.\d+\.\d+)/i);
    const capacites = champ(bloc, /^\s*System Capabilities:\s*(.+)$/i) ?? "";
    const description = bloc.findIndex((l) => /^\s*System Description:/i.test(l));
    const plateforme = description >= 0 ? bloc[description + 1]?.trim() : undefined;
    voisins.push({ nom, local, distant, capacites, ...(adresse ? { adresse } : {}), ...(plateforme ? { plateforme } : {}) });
  }
  return voisins;
}

/** Une liste de ports d'IOS (« Gi1/0/1, Gi1/0/2 », « Gi1/0/1-6 ») : chaque port. */
function portsDeLaListe(texte: string): string[] {
  const ports: string[] = [];
  for (const morceau of texte.split(/[\s,]+/).filter(Boolean)) {
    const plage = /^(.*?)(\d+)-(\d+)$/.exec(morceau);
    if (plage?.[1] && /\D$|\/$/.test(plage[1])) {
      for (let n = Number(plage[2]); n <= Number(plage[3]) && n - Number(plage[2]) < 512; n++) ports.push(`${plage[1]}${n}`);
    } else ports.push(morceau);
  }
  return ports;
}

function lireVlans(lignes: string[]): VlanLu[] {
  const vlans: VlanLu[] = [];
  let enTete = false;
  for (const l of lignes) {
    if (/^VLAN\s+Name\s+Status/i.test(l)) {
      enTete = true;
      continue;
    }
    if (!enTete || /^-+(\s+-+)*\s*$/.test(l.trim())) continue;
    // Le tableau des types qui suit dans « show vlan » : fini.
    if (/^VLAN\s+Type/i.test(l)) break;
    const ligne = /^(\d{1,4})\s+(\S+)\s+(active|act\/\S+|suspended|sus\/\S+)\s*(.*)$/i.exec(l);
    if (ligne) {
      const numero = Number(ligne[1]);
      if (numero >= 1002 && numero <= 1005) continue;
      vlans.push({ numero, nom: ligne[2] as string, ports: portsDeLaListe(ligne[4] ?? "") });
      continue;
    }
    // La suite des ports du VLAN précédent, sur la ligne d'après.
    const dernier = vlans.at(-1);
    if (dernier && /^\s{8,}\S/.test(l)) dernier.ports.push(...portsDeLaListe(l));
  }
  return vlans;
}

function lireTrunks(lignes: string[]): TrunkLu[] {
  const trunks = new Map<string, TrunkLu>();
  let section: "mode" | "autorises" | "autre" = "autre";
  for (const l of lignes) {
    if (/^Port\s+Mode\s+Encapsulation/i.test(l)) section = "mode";
    else if (/^Port\s+Vlans allowed on trunk/i.test(l)) section = "autorises";
    else if (/^Port\s+Vlans/i.test(l)) section = "autre";
    else {
      const m = /^(\S+)\s+(.+?)\s*$/.exec(l);
      if (!m?.[1] || !m[2] || section === "autre") continue;
      const port = m[1];
      const trunk = trunks.get(port) ?? { port };
      if (section === "mode") {
        const natif = /(\d+)\s*$/.exec(m[2]);
        if (natif) trunk.natif = Number(natif[1]);
      } else trunk.autorises = m[2].trim();
      trunks.set(port, trunk);
    }
  }
  return [...trunks.values()];
}

function lireInterfaces(lignes: string[]): InterfaceLue[] {
  const interfaces: InterfaceLue[] = [];
  for (const l of lignes) {
    const m = /^(\S+)\s+(\S+)\s+(?:YES|NO)\s+\S+\s+(administratively down|up|down)\s+(\S+)\s*$/i.exec(l);
    if (!m?.[1]) continue;
    interfaces.push({
      nom: m[1],
      coupee: /administratively/i.test(m[3] ?? ""),
      ...(m[2] && ipv4(m[2]) !== null ? { adresse: m[2] } : {}),
    });
  }
  return interfaces;
}

/** Un masque écrit en points (« 255.255.255.0 ») : sa longueur de préfixe. */
export function prefixeDuMasque(masque: string): number | undefined {
  const n = ipv4(masque);
  if (n === null) return undefined;
  const bits = n.toString(2).padStart(32, "0");
  return /^1*0*$/.test(bits) ? bits.indexOf("0") === -1 ? 32 : bits.indexOf("0") : undefined;
}

function lireConfiguration(lecture: Lecture, lignes: string[]): void {
  lecture.configuration = lignes.join("\n").replace(/^\n+|\s+$/g, "");
  let vlan: number | null = null;
  for (const l of lignes) {
    const hote = /^hostname\s+(\S+)/.exec(l);
    if (hote?.[1]) lecture.hote ??= hote[1];
    const passerelle = /^ip default-gateway\s+(\S+)/.exec(l);
    if (passerelle?.[1]) lecture.passerelle = passerelle[1];
    const iface = /^interface\s+(\S+)/i.exec(l);
    if (iface?.[1]) vlan = /^vlan(\d+)$/i.test(iface[1]) ? Number(/\d+/.exec(iface[1])?.[0]) : null;
    else if (!/^\s/.test(l)) vlan = null;
    const adresse = /^\s+ip address\s+(\d+\.\d+\.\d+\.\d+)\s+(\d+\.\d+\.\d+\.\d+)/.exec(l);
    const prefixe = adresse?.[2] ? prefixeDuMasque(adresse[2]) : undefined;
    if (vlan !== null && adresse?.[1] && prefixe !== undefined) lecture.adressesVlan.push({ vlan, adresse: adresse[1], prefixe });
  }
}

// --- Les noms des ports --------------------------------------------------------------------------------------------------

/** Les préfixes d'IOS, longs et courts, et leur forme courte. */
const PREFIXES: [RegExp, string][] = [
  [/^(twentyfivegige|twe)/, "Twe"],
  [/^(tengigabitethernet|tengige|te)/, "Te"],
  [/^(fortygigabitethernet|fortygige|fo)/, "Fo"],
  [/^(hundredgige|hu)/, "Hu"],
  [/^(appgigabitethernet|ap)/, "Ap"],
  [/^(gigabitethernet|gige|gig|gi)/, "Gi"],
  [/^(fastethernet|fa)/, "Fa"],
  [/^(ethernet|eth|et)/, "Eth"],
  [/^(port-channel|po)/, "Po"],
  [/^(vlan|vl)/, "Vlan"],
  [/^(loopback|lo)/, "Lo"],
  [/^(tunnel|tu)/, "Tu"],
  [/^(serial|se)/, "Se"],
];

/** Un nom de port, en préfixe court et numéros : « GigabitEthernet1/0/25 » → Gi, [1, 0, 25]. */
export function decomposer(nom: string): { prefixe: string; numeros: number[] } | null {
  const m = /^([A-Za-z][A-Za-z-]*?)?\s*(\d+(?:[/.:]\d+)*)$/.exec(nom.trim());
  if (!m?.[2]) return null;
  const brut = (m[1] ?? "").toLowerCase();
  const connu = PREFIXES.find(([motif]) => motif.test(brut) && (brut.match(motif)?.[0].length ?? 0) === brut.length);
  return { prefixe: brut ? (connu?.[1] ?? m[1] ?? "") : "", numeros: m[2].split(/[/.:]/).map(Number) };
}

/** Le nom court d'IOS : « GigabitEthernet1/0/25 » → « Gi1/0/25 ». */
export function nomCourt(nom: string): string {
  const d = decomposer(nom);
  const separateur = /\d([/.:])\d/.exec(nom)?.[1] ?? "/";
  return d && d.prefixe ? `${d.prefixe}${d.numeros.join(separateur)}` : nom.trim();
}

/** Les numéros, sans les zéros du milieu : « 1/0/25 » et « 1/25 » se valent. */
const sansZerosDuMilieu = (numeros: number[]) => numeros.filter((n, i) => n !== 0 || i === 0 || i === numeros.length - 1);

const memesNumeros = (a: number[], b: number[]) =>
  a.join("/") === b.join("/") || sansZerosDuMilieu(a).join("/") === sansZerosDuMilieu(b).join("/");

/**
 * Le port d'un équipement que nomme une sortie : de même nom ; de même préfixe et mêmes numéros (« Gi1/0/25 » et
 * « GigabitEthernet1/0/25 ») ; de mêmes numéros sans préfixe (« 1/25 ») ; enfin de mêmes numéros, si un seul port les a.
 */
export function portNomme(e: Equipement, nom: string): Interface | undefined {
  const exact = e.interfaces.find((i) => i.nom.trim().toLowerCase() === nom.trim().toLowerCase());
  if (exact) return exact;
  const lu = decomposer(nom);
  if (!lu) return undefined;
  const candidats = e.interfaces
    .map((i) => ({ i, d: decomposer(i.nom) ?? (i.numero !== undefined ? { prefixe: "", numeros: [i.membre ?? 1, i.numero] } : null) }))
    .filter((x): x is { i: Interface; d: { prefixe: string; numeros: number[] } } => x.d !== null && memesNumeros(x.d.numeros, lu.numeros));
  return (
    candidats.find((x) => x.d.prefixe === lu.prefixe)?.i ??
    candidats.find((x) => x.d.prefixe === "" || lu.prefixe === "")?.i ??
    (candidats.filter((x) => x.i.nature === "physique").length === 1 ? candidats.find((x) => x.i.nature === "physique")?.i : undefined)
  );
}

// --- L'équipement lu ---------------------------------------------------------------------------------------------------------

/** Un nom comparé sans accents, sans casse, sans domaine : « SW-Etage2 » et « SW-Étage2 » se valent. */
export function nomCompare(nom: string): string {
  return nom
    .normalize("NFD")
    .replace(/[̀-ͯ]/g, "")
    .toLowerCase()
    .replace(/œ/g, "oe")
    .split(".")[0]
    ?.replace(/[\s_]+/g, "-") ?? "";
}

/** L'équipement du schéma qui porte ce nom, ou son nom d'hôte. */
export function equipementNomme(schema: Schema, nom: string | undefined): Equipement | undefined {
  if (!nom) return undefined;
  const voulu = nomCompare(nom);
  return schema.equipements.find((e) => nomCompare(e.nomHote ?? "") === voulu) ?? schema.equipements.find((e) => nomCompare(e.nom) === voulu);
}

const adressesDe = (e: Equipement): string[] => [
  ...(e.gestion?.adresse ? [separerAdresse(e.gestion.adresse).adresse] : []),
  ...e.interfaces.flatMap((i) => i.adresses.map((a) => a.adresse.trim())),
];

/** Le type d'un voisin inconnu, d'après ce qu'il annonce. */
export function typeDuVoisin(v: Voisin): string {
  const texte = `${v.plateforme ?? ""} ${v.capacites}`.toLowerCase();
  if (/\bair-|\bap\b|trans-bridge|wlan|\bw\b/.test(texte)) return "point-acces";
  if (/phone|\bp\b|\bt\b/.test(texte) && !/switch|router/.test(texte)) return "telephone-ip";
  if (/router|\br\b/.test(texte) && !/switch/.test(texte)) return "routeur";
  if (/switch|\bs\b|\bb\b/.test(texte)) return "switch";
  if (/host|\bh\b|\bc\b/.test(texte)) return "pc";
  return "generique";
}

const NOMS_DES_TYPES: Record<string, string> = {
  "point-acces": "borne Wi-Fi",
  "telephone-ip": "téléphone IP",
  routeur: "routeur",
  switch: "switch",
  pc: "poste",
  generique: "équipement",
};

// --- Le plan de l'import ---------------------------------------------------------------------------------------------------

export type ReglagesImport = {
  /** L'équipement lu ; rien : un nouvel équipement, au nom de l'invite. */
  cible: string | null;
  /** La page où vont les équipements créés. */
  page: string;
  /** Les créations cochées dans le compte rendu ; rien : toutes. */
  cochees?: ReadonlySet<string> | null;
  /** Une place libre près d'un point, pour un équipement créé. */
  placer?: (pres: Point) => Point;
  /** Le moment de l'import, pour dater la configuration jointe. */
  maintenant?: Date;
};

export type Creation = { cle: string; texte: string };

export type Bilan = {
  /** « SW-Étage2 » : l'équipement lu. */
  equipement: string;
  nomEquipement: string;
  creer: Creation[];
  completer: string[];
  vlans: string | null;
  configuration: string | null;
  regarder: string[];
};

const vrai = () => true;

function texteDuBout(schema: Schema, bout: Extremite): string {
  return `${equipementDe(schema, bout.equipement)?.nom ?? "?"} ${interfaceDe(schema, bout)?.nom ?? "?"}`;
}

/**
 * Applique une lecture au schéma (à une copie pour le compte rendu, au schéma lui-même pour « Garder ») ; rend ce qui a
 * été créé, complété, et ce qui est à regarder. Les voisins inconnus et leurs câbles ne sont créés que cochés.
 */
export function importerSorties(schema: Schema, lecture: Lecture, reglages: ReglagesImport): Bilan {
  const coche = reglages.cochees ? (cle: string) => reglages.cochees?.has(cle) ?? false : vrai;
  const placer = reglages.placer ?? ((p: Point) => p);
  const bilan: Bilan = { equipement: "", nomEquipement: "", creer: [], completer: [], vlans: null, configuration: null, regarder: [] };
  const surLaPage = (e: Equipement) => {
    if (schema.pages && reglages.page) e.page = reglages.page;
  };

  // L'équipement lu : celui choisi, ou un nouveau.
  let cible = reglages.cible ? equipementDe(schema, reglages.cible) : undefined;
  if (!cible) {
    const voisinsConnus = lecture.voisins.map((v) => equipementNomme(schema, v.nom)).find((e) => e);
    cible = creerEquipement(schema, "switch", placer(voisinsConnus ? { x: voisinsConnus.position.x, y: voisinsConnus.position.y + 160 } : { x: 0, y: 0 }));
    cible.nom = lecture.hote ?? cible.nom;
    if (lecture.hote) cible.nomHote = lecture.hote;
    surLaPage(cible);
    bilan.creer.push({ cle: "", texte: `${cible.nom} (switch)` });
  }
  const ici = cible;
  bilan.equipement = ici.id;
  bilan.nomEquipement = ici.nom;

  // Les ports de l'équipement lu prennent leur nom dans IOS ; un port qu'il n'a pas encore est ajouté.
  const renommes: [string, string][] = [];
  let ajoutes = 0;
  const trouverIci = (nom: string): Interface | undefined => {
    const trouve = portNomme(ici, nom);
    const court = nomCourt(nom);
    if (trouve && trouve.nom !== court && decomposer(nom)?.prefixe) {
      renommes.push([trouve.nom, court]);
      trouve.nom = court;
      trouve.nomAuto = false;
    }
    return trouve;
  };
  const portIci = (nom: string): Interface => {
    const trouve = trouverIci(nom);
    if (trouve) return trouve;
    ajoutes++;
    return ajouterInterface(schema, ici.id, { nom: nomCourt(nom) });
  };

  // VLAN : ceux qui manquent au schéma sont créés ; les autres gardent leur nom.
  const existants: number[] = [];
  const crees: number[] = [];
  // Le VLAN 1 (« default ») est celui de tout port qu'on n'a pas réglé : rien à en dire.
  const vlansLus = lecture.vlans.filter((v) => v.numero !== 1);
  for (const v of vlansLus) {
    if (schema.vlans.some((x) => x.numero === v.numero)) existants.push(v.numero);
    else {
      schema.vlans.push({ id: nouvelId("v"), numero: v.numero, nom: v.nom, sousReseaux: [] });
      crees.push(v.numero);
    }
  }
  if (vlansLus.length > 0) {
    bilan.vlans = [
      crees.length ? `${crees.join(", ")} ${crees.length > 1 ? "créés" : "créé"}` : "",
      existants.length ? `${existants.join(", ")} ${existants.length > 1 ? "existent déjà ; leurs noms gardés" : "existe déjà ; son nom gardé"}` : "",
    ]
      .filter(Boolean)
      .join(" ; ");
  }

  // Les trunks, puis les ports d'accès de chaque VLAN.
  const enTrunk = new Set<string>();
  const cablesCompletes: string[] = [];
  for (const t of lecture.trunks) {
    const port = portIci(t.port);
    if (!port) continue;
    enTrunk.add(port.id);
    const bout = { equipement: ici.id, interface: port.id };
    const autorises = t.autorises && !/^none$/i.test(t.autorises) ? vlansDeLaListe(t.autorises) : new Set<number>();
    if (t.natif !== undefined) autorises.delete(t.natif);
    const tagues = listeDesVlans(autorises) || (t.autorises ?? "");
    ecrireConfigDuBout(
      schema,
      bout,
      configDepuis({ tagues: tagues || "1-4094", ...(t.natif !== undefined ? { nonTague: t.natif } : {}) }, configDuBout(schema, bout)),
    );
    for (const lien of liensDeLInterface(schema, ici.id, port.id)) {
      cablesCompletes.push(`le câble ${texteDuBout(schema, lien.a.equipement === ici.id ? lien.b : lien.a)} ↔ ${texteDuBout(schema, bout)} : trunk${t.natif !== undefined ? `, natif ${t.natif}` : ""}`);
    }
  }
  let ports = 0;
  for (const v of vlansLus) {
    for (const nom of v.ports) {
      const port = portIci(nom);
      if (!port || enTrunk.has(port.id)) continue;
      const bout = { equipement: ici.id, interface: port.id };
      ecrireConfigDuBout(schema, bout, configDepuis({ nonTague: v.numero }, configDuBout(schema, bout)));
      ports++;
    }
  }

  // Les interfaces : coupées ou non, et l'adresse de gestion.
  let coupes = 0;
  for (const i of lecture.interfaces) {
    if (/^(vlan|vl)\d/i.test(i.nom)) continue;
    const port = portNomme(ici, i.nom);
    if (!port) continue;
    const admin = i.coupee ? "desactive" : "actif";
    if (port.admin !== admin) {
      port.admin = admin;
      if (i.coupee) coupes++;
    }
  }
  const completeIci: string[] = [];
  if (lecture.hote && !ici.nomHote) {
    ici.nomHote = lecture.hote;
    completeIci.push(`nom d'hôte ${lecture.hote}`);
  }
  // L'adresse de gestion : celle d'une interface VLAN de la configuration (avec son masque), sinon de show ip interface brief.
  const svi = lecture.interfaces.find((i) => /^(vlan|vl)\d/i.test(i.nom) && i.adresse);
  const gestion = lecture.adressesVlan[0] ?? (svi?.adresse ? { vlan: Number(/\d+/.exec(svi.nom)?.[0]), adresse: svi.adresse } : undefined);
  if (gestion && !ici.gestion?.adresse) {
    const prefixe = "prefixe" in gestion ? `/${gestion.prefixe}` : "";
    ici.gestion = { ...(ici.gestion ?? {}), adresse: `${gestion.adresse}${prefixe}`, vlan: gestion.vlan };
    completeIci.push(`adresse de gestion ${gestion.adresse}`);
  }
  if (lecture.passerelle && !ici.passerelle) {
    ici.passerelle = lecture.passerelle;
    completeIci.push(`passerelle ${lecture.passerelle}`);
  }
  if (ports > 0) completeIci.push(`VLAN de ${ports} ${ports > 1 ? "ports" : "port"}`);
  if (lecture.trunks.length > 0) completeIci.push(`${lecture.trunks.length} ${lecture.trunks.length > 1 ? "trunks" : "trunk"}`);
  if (coupes > 0) completeIci.push(`${coupes} ${coupes > 1 ? "ports coupés" : "port coupé"}`);

  // Les voisins : reconnus par leur nom ou leur adresse ; un inconnu est proposé, coché, avec son câble.
  const vus = new Set<string>();
  for (const v of lecture.voisins) {
    if (vus.has(v.local.toLowerCase())) continue;
    vus.add(v.local.toLowerCase());
    const parAdresse = v.adresse ? schema.equipements.find((e) => e.id !== ici.id && adressesDe(e).includes(v.adresse as string)) : undefined;
    let voisin = equipementNomme(schema, v.nom) ?? parAdresse;
    if (voisin && voisin.id !== ici.id && (v.nom.split(".")[0] ?? v.nom) !== voisin.nom) {
      bilan.regarder.push(`« ${v.nom} » est votre « ${voisin.nom} » : ${parAdresse === voisin ? `même adresse ${v.adresse}` : "même nom"}`);
    }
    let local = trouverIci(v.local);
    const cle = `voisin:${nomCompare(v.nom)}`;
    const neuf = !voisin;
    if (!voisin) {
      const type = typeDuVoisin(v);
      const nom = v.nom.split(".")[0] ?? v.nom;
      bilan.creer.push({
        cle,
        texte: `${nom} (${NOMS_DES_TYPES[type] ?? "équipement"}${v.adresse ? `, ${v.adresse}` : ""}), et son câble ${nomCourt(v.local)} ↔ ${nomCourt(v.distant)}`,
      });
      if (!coche(cle)) continue;
      voisin = creerEquipement(schema, type, placer({ x: ici.position.x + 160, y: ici.position.y + 140 }));
      voisin.nom = nom;
      voisin.nomHote = v.nom;
      if (v.adresse) voisin.gestion = { adresse: v.adresse };
      if (v.plateforme) voisin.reference = v.plateforme;
      surLaPage(voisin);
    } else if (voisin.id === ici.id) continue;
    const loin = voisin;
    let distant = portNomme(loin, v.distant);
    const deja = local ? liensDeLInterface(schema, ici.id, local.id) : [];
    if (distant && deja.some((l) => [l.a, l.b].some((b) => b.equipement === loin.id && b.interface === distant?.id))) continue;
    if (deja.length > 0) {
      const autre = deja[0];
      const enFace = autre ? (autre.a.equipement === ici.id && autre.a.interface === local?.id ? autre.b : autre.a) : null;
      bilan.regarder.push(`${local?.nom} est déjà câblé vers ${enFace ? texteDuBout(schema, enFace) : "?"} ; ${v.nom.split(".")[0]} y est annoncé`);
      continue;
    }
    if (distant && liensDeLInterface(schema, loin.id, distant.id).length > 0 && !distant.multiConnexion) {
      bilan.regarder.push(`${loin.nom} ${distant.nom} est déjà câblé ailleurs ; pas de câble vers ${ici.nom} ${local?.nom ?? nomCourt(v.local)}`);
      continue;
    }
    const cleCable = `cable:${nomCompare(v.nom)}:${nomCourt(v.local)}`;
    if (!neuf) bilan.creer.push({ cle: cleCable, texte: `le câble ${ici.nom} ${local?.nom ?? nomCourt(v.local)} ↔ ${loin.nom} ${distant?.nom ?? nomCourt(v.distant)}` });
    if (!coche(neuf ? cle : cleCable)) continue;
    local ??= portIci(v.local);
    // Le port d'en face qui manque : un port libre renommé sur un équipement tout juste créé, sinon un port ajouté.
    if (!distant) {
      const libre = neuf ? loin.interfaces.find((i) => i.nature === "physique" && liensDeLInterface(schema, loin.id, i.id).length === 0) : undefined;
      if (libre) {
        libre.nom = nomCourt(v.distant);
        libre.nomAuto = false;
        distant = libre;
      } else distant = ajouterInterface(schema, loin.id, { nom: nomCourt(v.distant) });
    }
    connecter(schema, { equipement: ici.id, interface: local.id }, { equipement: loin.id, interface: distant.id });
  }

  if (ajoutes > 0) completeIci.push(`${ajoutes} ${ajoutes > 1 ? "ports ajoutés" : "port ajouté"}`);
  if (completeIci.length > 0) bilan.completer.unshift(`${ici.nom}, ${completeIci.join(", ")}`);
  bilan.completer.push(...cablesCompletes);

  // Ce qui reste à regarder : les ports renommés, les sorties laissées de côté.
  const [premier] = renommes;
  if (premier && renommes.length === 1) bilan.regarder.push(`Le port ${premier[0]} devient ${premier[1]}, son nom dans IOS`);
  else if (premier) bilan.regarder.push(`${renommes.length} ports prennent leur nom dans IOS (${premier[0]} devient ${premier[1]}…)`);
  for (const s of lecture.sorties.filter((x) => x.genre === null)) {
    bilan.regarder.push(s.commande ? `« ${s.commande} » : pas lue, laissée de côté` : "Un texte sans commande reconnue : laissé de côté");
  }
  if (lecture.configuration) {
    bilan.configuration = `running-config jointe, datée du ${dateLisible(reglages.maintenant ?? new Date())}`;
  }
  return bilan;
}

/** « 28/11/2026, 14:02 ». */
export const dateLisible = (date: Date): string =>
  `${date.toLocaleDateString("fr-FR")}, ${date.toLocaleTimeString("fr-FR", { hour: "2-digit", minute: "2-digit" })}`;