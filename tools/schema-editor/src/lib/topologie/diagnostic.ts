// Diagnostic d'un schéma (D39), en trois niveaux :
// - erreur : structure impossible (le schéma ne s'enregistre pas tel quel) ;
// - avertissement : incohérence réseau possible, signalée sans bloquer (on
//   peut documenter une anomalie réelle) ;
// - manque : information utile absente.

import { ipv4, reseauDe } from "./adressage";
import { definition } from "./catalogue";
import { erreursStructurelles } from "./format";
import type { ConfigVlan, Equipement, Extremite, Interface, Lien, Schema } from "./modele";
import { interfaceDe, vitesseEnClair } from "./modele";
import { champsDe, configDuBout, estTrunk, memesVlans } from "./vlans";

export type Niveau = "erreur" | "avertissement" | "manque";
/**
 * Ce que dit un constat, pour le reconnaître sans lire sa phrase (34B : la correction d'un exercice de dépannage
 * retrouve la faute posée par son genre et son objet).
 */
export type GenreConstat =
  | "structure"
  | "vitesse"
  | "vlan-differents"
  | "vlan-trunk"
  | "support"
  | "interface-desactivee"
  | "adresse-double"
  | "mac-double"
  | "masque"
  | "passerelle"
  | "sous-reseaux"
  | "adresse-reservee"
  | "gestion";
export type Constat = {
  niveau: Niveau;
  genre: GenreConstat;
  message: string;
  /** Objets concernés (équipements, liens), pour les montrer. */
  objets: string[];
  /** Adresse partagée par deux équipements : peut-être une paire haute disponibilité (D51). */
  paire?: [string, string];
  /** Niveau 3 (52C) : l'adresse en cause, par objet, pour l'écrire sous l'équipement pendant la revue. */
  adresses?: { objet: string; texte: string }[];
};

/**
 * Paires haute disponibilité (D51) : les équipements reliés par une relation
 * « haute disponibilité », de proche en proche, forment une grappe ; ses
 * membres partagent légitimement une adresse (VIP) ou une MAC.
 */
export function grappesHauteDispo(schema: Schema): Map<string, string> {
  const parent = new Map<string, string>();
  const racine = (id: string): string => {
    let r = id;
    while (parent.has(r) && parent.get(r) !== r) r = parent.get(r) as string;
    return r;
  };
  for (const r of schema.relations) {
    if (r.genre !== "haute-disponibilite") continue;
    const [a, b] = [racine(r.de), racine(r.vers)];
    if (a !== b) parent.set(a, b);
  }
  const grappes = new Map<string, string>();
  for (const e of schema.equipements) grappes.set(e.id, racine(e.id));
  return grappes;
}

const FIBRE = new Set(["fibre-monomode", "fibre-multimode", "aoc"]);

/** Un support ne va pas sur ce port : de la fibre sur du cuivre, du cuivre sur de la fibre ou du stockage. */
export function supportIncompatible(support: string, i: Interface): boolean {
  if (FIBRE.has(support)) return i.genre === "cuivre";
  if (support === "cuivre") return i.genre === "fibre" || i.genre === "stockage";
  if (support === "fibre-channel") return i.genre === "cuivre";
  return false;
}

export function diagnostiquer(schema: Schema): Constat[] {
  const constats: Constat[] = erreursStructurelles(schema).map((message) => ({
    niveau: "erreur",
    genre: "structure",
    message,
    objets: [],
  }));

  for (const lien of schema.liens) {
    const a = interfaceDe(schema, lien.a);
    const b = interfaceDe(schema, lien.b);
    if (!a || !b) continue;
    const nom = lien.nom || `${a.nom} ↔ ${b.nom}`;
    const objets = [lien.id, lien.a.equipement, lien.b.equipement];
    if (a.vitesse && b.vitesse && a.vitesse !== b.vitesse) {
      constats.push({
        niveau: "avertissement",
        genre: "vitesse",
        message: `Lien « ${nom} » : vitesses différentes aux extrémités (${vitesseEnClair(a.vitesse)} et ${vitesseEnClair(b.vitesse)}).`,
        objets,
      });
    }
    if (!memesVlans(schema, lien)) {
      const texte = (bout: typeof lien.a) => {
        const { nonTague, tagues } = champsDe(configDuBout(schema, bout));
        return (
          [nonTague !== undefined ? `non tagué ${nonTague}` : "", tagues ? `tagués ${tagues}` : ""]
            .filter(Boolean)
            .join(", ") || "aucun VLAN"
        );
      };
      constats.push({
        niveau: "avertissement",
        genre: "vlan-differents",
        message: `Lien « ${nom} » : VLAN différents aux extrémités (${texte(lien.a)} ; ${texte(lien.b)}).`,
        objets,
      });
    }
    for (const iface of [a, b]) {
      if (supportIncompatible(lien.support, iface)) {
        constats.push({
          niveau: "avertissement",
          genre: "support",
          message: `Lien « ${nom} » : support ${lien.support.replace("-", " ")} sur l'interface ${iface.genre} « ${iface.nom} ».`,
          objets,
        });
      }
      if (iface.admin === "desactive") {
        constats.push({
          niveau: "avertissement",
          genre: "interface-desactivee",
          message: `Lien « ${nom} » : l'interface « ${iface.nom} » est désactivée.`,
          objets,
        });
      }
    }
  }

  // Adresses IP et MAC en double.
  const adresses = new Map<string, string[]>();
  const macs = new Map<string, string[]>();
  // Une adresse IPv4 se compare nue : « 10.0.0.1/24 » en gestion et « 10.0.0.1 » sur un port sont la même (52C).
  const ecrites = new Map<string, string>();
  const vlansDe = new Map<string, Map<string, number | undefined>>();
  const noterAdresse = (e: Equipement, texte: string, vlan: number | undefined, noter: (carte: Map<string, string[]>, cle: string) => void) => {
    const nue = separerAdresse(texte).adresse;
    const cle = ipv4(nue) !== null ? nue : texte;
    if (!cle) return;
    if (!ecrites.has(cle)) ecrites.set(cle, texte);
    const vus = vlansDe.get(cle) ?? new Map<string, number | undefined>();
    if (!vus.has(e.id)) vus.set(e.id, vlan);
    vlansDe.set(cle, vus);
    noter(adresses, cle);
  };
  for (const e of schema.equipements) {
    const vues = new Set<string>();
    const noter = (carte: Map<string, string[]>, cle: string) => {
      if (!cle || vues.has(`${carte === macs ? "m" : "a"}${cle}`)) return;
      vues.add(`${carte === macs ? "m" : "a"}${cle}`);
      carte.set(cle, [...(carte.get(cle) ?? []), e.id]);
    };
    if (e.gestion?.adresse) noterAdresse(e, e.gestion.adresse.trim(), e.gestion.vlan, noter);
    for (const i of e.interfaces) {
      for (const a of i.adresses) noterAdresse(e, a.adresse.trim(), i.vlan?.acces, noter);
      for (const m of i.macs) noter(macs, m.trim().toLowerCase().replaceAll("-", ":"));
    }
  }
  const nomDe = (id: string) => schema.equipements.find((e) => e.id === id)?.nom ?? id;
  // Une adresse partagée au sein d'une paire haute disponibilité n'est pas un doublon.
  const grappes = grappesHauteDispo(schema);
  const partagee = (ids: string[]) => new Set(ids.map((id) => grappes.get(id) ?? id)).size === 1;
  // Le même équipement redessiné sur une autre page (même nom, même type : l'opérateur, un cœur rappelé d'une page à
  // l'autre) porte la même adresse sans que ce soit un doublon : on n'en garde qu'un. Sur une même page, deux
  // homonymes restent deux équipements.
  const parId = new Map(schema.equipements.map((e) => [e.id, e]));
  const unParEquipement = (ids: string[]) =>
    ids.filter((id, rang) => {
      const e = parId.get(id) as Equipement;
      const nom = e.nom.trim().toLowerCase();
      return !ids.slice(0, rang).some((autre) => {
        const a = parId.get(autre) as Equipement;
        return nom !== "" && a.page !== e.page && a.type === e.type && a.nom.trim().toLowerCase() === nom;
      });
    });
  for (const [cle, tous] of adresses) {
    // Dans le même VLAN, ou sans VLAN connu : la même adresse dans deux VLAN distincts n'est pas un doublon.
    const vlans = vlansDe.get(cle);
    const memeVlan = (a: string, b: string) => vlans?.get(a) === undefined || vlans.get(b) === undefined || vlans.get(a) === vlans.get(b);
    const ids = unParEquipement(tous.filter((a) => tous.some((b) => b !== a && memeVlan(a, b))));
    if (ids.length > 1 && !partagee(ids)) {
      const adresse = ecrites.get(cle) ?? cle;
      constats.push({
        niveau: "avertissement",
        genre: "adresse-double",
        message: `Adresse ${adresse} utilisée par ${ids.map(nomDe).join(", ")}.`,
        objets: ids,
        ...(ids.length === 2 ? { paire: [ids[0], ids[1]] as [string, string] } : {}),
        adresses: ids.map((objet) => ({ objet, texte: adresse })),
      });
    }
  }
  for (const [mac, toutes] of macs) {
    const ids = unParEquipement(toutes);
    if (ids.length > 1 && !partagee(ids)) {
      constats.push({
        niveau: "avertissement",
        genre: "mac-double",
        message: `Adresse MAC ${mac} en double (${ids.map(nomDe).join(", ")}).`,
        objets: ids,
      });
    }
  }

  constats.push(...vlansAbsentsDesTrunks(schema), ...masquesEtPasserelles(schema), ...sousReseauxDesLiens(schema), ...adressesReservees(schema));

  // Informations manquantes : l'adresse de gestion d'un équipement administrable.
  for (const e of schema.equipements) {
    const def = definition(e.type);
    const administrable =
      (def.categorie === "reseau" && e.type !== "switch-non-administrable") ||
      ["serveur", "esxi", "proxmox", "hyper-v", "nas", "san", "baie-stockage", "onduleur", "pdu"].includes(
        e.type,
      );
    if (administrable && e.statut !== "hors-service" && !e.gestion?.adresse) {
      constats.push({
        niveau: "manque",
        genre: "gestion",
        message: `« ${e.nom} » : adresse de gestion non renseignée.`,
        objets: [e.id],
      });
    }
  }
  return constats;
}

// --- VLAN absent d'un trunk (34B) ---------------------------------------------------------------------------------------

/** Les numéros d'une liste de VLAN (« 10,20,30-40 ») ; une liste illisible n'en donne aucun. */
export function vlansDeLaListe(texte: string | undefined): Set<number> {
  const vlans = new Set<number>();
  for (const morceau of (texte ?? "").split(/[\s,;]+/)) {
    const [debut, fin] = morceau.split("-").map(Number);
    if (debut === undefined || !Number.isInteger(debut) || debut < 1) continue;
    const dernier = fin !== undefined && Number.isInteger(fin) ? Math.min(fin, 4094) : debut;
    for (let n = debut; n <= dernier; n++) vlans.add(n);
  }
  return vlans;
}

/** Une liste de VLAN écrite au plus court : « 10,20,30-40 ». */
export function listeDesVlans(vlans: Iterable<number>): string {
  const tries = [...new Set(vlans)].sort((a, b) => a - b);
  const morceaux: string[] = [];
  for (let i = 0; i < tries.length; ) {
    let j = i;
    while (j + 1 < tries.length && (tries[j + 1] as number) === (tries[j] as number) + 1) j++;
    morceaux.push(j - i >= 2 ? `${tries[i]}-${tries[j]}` : tries.slice(i, j + 1).join(","));
    i = j + 1;
  }
  return morceaux.join(",");
}

/** Les VLAN que porte un bout : son VLAN d'accès, ou le natif et les tagués d'un trunk. */
export function vlansDuBout(config: ConfigVlan | undefined): Set<number> {
  const { nonTague, tagues } = champsDe(config);
  const vlans = vlansDeLaListe(tagues);
  if (nonTague !== undefined) vlans.add(nonTague);
  return vlans;
}

const bouts = (lien: Lien): [Extremite, Extremite][] => [
  [lien.a, lien.b],
  [lien.b, lien.a],
];

/** Les VLAN dont un équipement se sert par ses autres câbles (ceux qui ne mènent pas à `sauf`). */
function vlansServis(schema: Schema, equipement: string, sauf: string, hors: Lien): Set<number> {
  const vlans = new Set<number>();
  for (const l of schema.liens) {
    if (l.id === hors.id) continue;
    for (const [ici, la] of bouts(l)) {
      if (ici.equipement !== equipement || la.equipement === sauf) continue;
      for (const v of vlansDuBout(configDuBout(schema, ici))) vlans.add(v);
    }
  }
  return vlans;
}

/**
 * Les VLAN qu'un trunk devrait porter et ne porte pas : un VLAN dont les deux équipements du trunk se servent par
 * leurs autres câbles (de part et d'autre), absent des deux bouts du trunk et d'un autre trunk entre eux.
 */
export function vlansManquantsDuTrunk(schema: Schema, lien: Lien): number[] {
  if (!estTrunk(schema, lien)) return [];
  const portes = new Set([...vlansDuBout(configDuBout(schema, lien.a)), ...vlansDuBout(configDuBout(schema, lien.b))]);
  // Un autre câble entre les deux mêmes équipements (une redondance) porte peut-être ce qui manque ici.
  for (const l of schema.liens) {
    if (l.id === lien.id) continue;
    const memes = bouts(l).some(([x, y]) => x.equipement === lien.a.equipement && y.equipement === lien.b.equipement);
    if (memes) for (const v of vlansDuBout(configDuBout(schema, l.a))) portes.add(v);
  }
  const ici = vlansServis(schema, lien.a.equipement, lien.b.equipement, lien);
  const la = vlansServis(schema, lien.b.equipement, lien.a.equipement, lien);
  return [...ici].filter((v) => la.has(v) && !portes.has(v)).sort((a, b) => a - b);
}

function vlansAbsentsDesTrunks(schema: Schema): Constat[] {
  const constats: Constat[] = [];
  for (const lien of schema.liens) {
    const manquants = vlansManquantsDuTrunk(schema, lien);
    if (manquants.length === 0) continue;
    const a = interfaceDe(schema, lien.a);
    const b = interfaceDe(schema, lien.b);
    const nom = lien.nom || `${a?.nom ?? "?"} ↔ ${b?.nom ?? "?"}`;
    const liste = manquants.join(", ");
    constats.push({
      niveau: "avertissement",
      genre: "vlan-trunk",
      message:
        manquants.length === 1
          ? `Lien « ${nom} » : le VLAN ${liste} sert des deux côtés, mais n'est pas dans le trunk.`
          : `Lien « ${nom} » : les VLAN ${liste} servent des deux côtés, mais ne sont pas dans le trunk.`,
      objets: [lien.id, lien.a.equipement, lien.b.equipement],
    });
  }
  return constats;
}

// --- Masque et passerelle (34B) ---------------------------------------------------------------------------------------------

/** Une adresse IPv4 d'un équipement, avec son masque : celles de ses interfaces (hors bouclage), puis celle de gestion. */
export type AdresseIpv4 = { adresse: string; prefixe: number; interface?: string };

/** « 10.0.0.1/24 » ou « 10.0.0.1 » : l'adresse et son préfixe, s'il est écrit. */
export function separerAdresse(texte: string): { adresse: string; prefixe?: number } {
  const [adresse = "", prefixe] = texte.trim().split("/");
  const p = prefixe !== undefined && /^\d{1,3}$/.test(prefixe) ? Number(prefixe) : Number.NaN;
  return Number.isInteger(p) && p >= 0 && p <= 32 ? { adresse, prefixe: p } : { adresse };
}

export function adressesIpv4(e: Equipement): AdresseIpv4[] {
  const vues = new Set<string>();
  const adresses: AdresseIpv4[] = [];
  for (const i of e.interfaces) {
    if (i.nature === "boucle") continue;
    for (const a of i.adresses) {
      const adresse = a.adresse.trim();
      if (a.prefixe === undefined || ipv4(adresse) === null || vues.has(adresse)) continue;
      vues.add(adresse);
      adresses.push({ adresse, prefixe: a.prefixe, interface: i.id });
    }
  }
  if (e.gestion?.adresse) {
    const { adresse, prefixe } = separerAdresse(e.gestion.adresse);
    if (prefixe !== undefined && ipv4(adresse) !== null && !vues.has(adresse)) adresses.push({ adresse, prefixe });
  }
  return adresses;
}

/** L'adresse est-elle dans le réseau `reseau`/`prefixe` ? */
const dans = (adresse: string, reseau: string, prefixe: number) =>
  reseauDe(adresse, prefixe) !== null && reseauDe(adresse, prefixe) === reseauDe(reseau, prefixe);

/**
 * Le masque d'une adresse, comparé à celui de son réseau : celui de sa passerelle quand elle en a une dans le schéma,
 * sinon celui qu'ont la plupart des autres adresses du même réseau (deux au moins). Rend le réseau attendu quand le
 * masque n'est pas le bon ; une adresse de point à point (/31, /32) ne se compare pas.
 */
export function reseauAttendu(schema: Schema, e: Equipement, a: AdresseIpv4): string | null {
  if (a.prefixe >= 31) return null;
  const autres = schema.equipements.filter((x) => x.id !== e.id).flatMap((x) => adressesIpv4(x));
  const passerelle = e.passerelle ? separerAdresse(e.passerelle).adresse : "";
  const sienne = autres.find((x) => x.adresse === passerelle);
  if (sienne && sienne.prefixe < 31) {
    if (sienne.prefixe === a.prefixe || !dans(a.adresse, sienne.adresse, sienne.prefixe)) return null;
    return reseauDe(a.adresse, sienne.prefixe);
  }
  const voisins = new Map<number, number>();
  for (const x of autres) {
    if (x.prefixe >= 31 || !dans(a.adresse, x.adresse, x.prefixe)) continue;
    voisins.set(x.prefixe, (voisins.get(x.prefixe) ?? 0) + 1);
  }
  const [prefixe, nombre] = [...voisins.entries()].sort((x, y) => y[1] - x[1] || y[0] - x[0])[0] ?? [a.prefixe, 0];
  if (prefixe === a.prefixe || nombre < 2 || nombre <= (voisins.get(a.prefixe) ?? 0)) return null;
  return reseauDe(a.adresse, prefixe);
}

function masquesEtPasserelles(schema: Schema): Constat[] {
  const constats: Constat[] = [];
  for (const e of schema.equipements) {
    const adresses = adressesIpv4(e);
    for (const a of adresses) {
      const attendu = reseauAttendu(schema, e, a);
      if (!attendu) continue;
      constats.push({
        niveau: "avertissement",
        genre: "masque",
        message: `« ${e.nom} » : masque /${a.prefixe} différent de celui de son réseau ${attendu}.`,
        objets: [e.id],
        adresses: [{ objet: e.id, texte: `${a.adresse}/${a.prefixe}` }],
      });
    }
    const passerelle = e.passerelle ? separerAdresse(e.passerelle).adresse : "";
    const premiere = adresses[0];
    if (!premiere || ipv4(passerelle) === null) continue;
    const sienne = adresses.find((a) => dans(passerelle, a.adresse, a.prefixe));
    if (sienne) {
      // Dans son réseau, mais portée par personne alors qu'un équipement qui route y a une autre adresse (52C) : sans
      // routeur dessiné dans ce réseau, rien à dire, la passerelle est peut-être hors du schéma.
      const autres = schema.equipements.filter((x) => x.id !== e.id);
      const portee = autres.some((x) => adressesNues(x).has(passerelle));
      const routeurs = autres.filter((x) => ROUTEURS.has(x.type) && adressesIpv4(x).some((a) => dans(a.adresse, sienne.adresse, sienne.prefixe)));
      if (portee || routeurs.length === 0) continue;
      constats.push({
        niveau: "avertissement",
        genre: "passerelle",
        message: `« ${e.nom} » : passerelle ${passerelle} portée par aucun équipement du schéma.`,
        objets: [e.id],
        adresses: [{ objet: e.id, texte: `passerelle ${passerelle}` }],
      });
      continue;
    }
    constats.push({
      niveau: "avertissement",
      genre: "passerelle",
      message: `« ${e.nom} » : passerelle ${passerelle} hors de son réseau ${reseauDe(premiere.adresse, premiere.prefixe)}.`,
      objets: [e.id],
      adresses: [{ objet: e.id, texte: `passerelle ${passerelle}` }],
    });
  }
  return constats;
}

// --- Niveau 3 (52C) -------------------------------------------------------------------------------------------------------

/** Les équipements qui routent : une passerelle est l'un d'eux. */
export const ROUTEURS = new Set(["routeur", "pare-feu", "cpe", "sd-wan", "switch-coeur", "modem", "passerelle-vpn"]);

/** Toutes les adresses IPv4 écrites sur un équipement, nues, avec ou sans masque. */
export function adressesNues(e: Equipement): Set<string> {
  const textes = [e.gestion?.adresse ?? "", ...e.interfaces.flatMap((i) => i.adresses.map((a) => a.adresse))];
  return new Set(textes.map((t) => separerAdresse(t).adresse).filter((a) => ipv4(a) !== null));
}

/** Les adresses IPv4 à masque d'une interface (hors point à point : un /31 ou un /32 ne se compare pas). */
export function adressesDuPort(i: Interface | undefined): AdresseIpv4[] {
  return (i?.adresses ?? []).flatMap((a) => {
    const adresse = a.adresse.trim();
    return a.prefixe !== undefined && a.prefixe < 31 && ipv4(adresse) !== null ? [{ adresse, prefixe: a.prefixe, interface: i?.id ?? "" }] : [];
  });
}

/** Un câble dont les deux ports ont une adresse, sans sous-réseau commun : rien ne passe de l'un à l'autre. */
function sousReseauxDesLiens(schema: Schema): Constat[] {
  const constats: Constat[] = [];
  for (const lien of schema.liens) {
    const [a, b] = [adressesDuPort(interfaceDe(schema, lien.a)), adressesDuPort(interfaceDe(schema, lien.b))];
    const [pa, pb] = [a[0], b[0]];
    if (!pa || !pb) continue;
    if (a.some((x) => b.some((y) => dans(x.adresse, y.adresse, y.prefixe) || dans(y.adresse, x.adresse, x.prefixe)))) continue;
    const nom = (id: string) => schema.equipements.find((e) => e.id === id)?.nom ?? "?";
    constats.push({
      niveau: "avertissement",
      genre: "sous-reseaux",
      message: `Un lien, deux sous-réseaux : ${nom(lien.a.equipement)} en ${pa.adresse}/${pa.prefixe}, ${nom(lien.b.equipement)} en ${pb.adresse}/${pb.prefixe}.`,
      objets: [lien.id, lien.a.equipement, lien.b.equipement],
      adresses: [
        { objet: lien.a.equipement, texte: `${pa.adresse}/${pa.prefixe}` },
        { objet: lien.b.equipement, texte: `${pb.adresse}/${pb.prefixe}` },
      ],
    });
  }
  return constats;
}

/** L'adresse du réseau ou celle de diffusion, donnée à une interface : aucune machine ne peut la porter. */
function adressesReservees(schema: Schema): Constat[] {
  const constats: Constat[] = [];
  for (const e of schema.equipements) {
    for (const a of adressesIpv4(e)) {
      if (a.prefixe >= 31) continue;
      const [n, reseau] = [ipv4(a.adresse), ipv4((reseauDe(a.adresse, a.prefixe) ?? "").split("/")[0] ?? "")];
      if (n === null || reseau === null) continue;
      const diffusion = reseau + 2 ** (32 - a.prefixe) - 1;
      if (n !== reseau && n !== diffusion) continue;
      constats.push({
        niveau: "avertissement",
        genre: "adresse-reservee",
        message: `« ${e.nom} » : ${a.adresse}/${a.prefixe} est l'adresse ${n === reseau ? "du réseau" : "de diffusion"}, elle ne se donne pas à une interface.`,
        objets: [e.id],
        adresses: [{ objet: e.id, texte: `${a.adresse}/${a.prefixe}` }],
      });
    }
  }
  return constats;
}
