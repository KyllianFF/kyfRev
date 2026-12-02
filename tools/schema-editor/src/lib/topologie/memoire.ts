// « Refaire ce schéma de mémoire » (34C) : une copie d'une page, vidée de ce qu'il faut refaire (les câbles, les VLAN, les
// adresses ; ou tout, équipements compris, avec « le plateau seul »), que l'on remplit de mémoire. La copie ne vit qu'en
// mémoire : rien n'est écrit, ni sur l'original ni ailleurs. « Comparer » la pose contre le modèle : chaque écart est dit,
// numéroté, et la page du modèle le montre à sa place.

import { definition } from "./catalogue";
import { adresseAffichee, traitDuSupport } from "./dessin";
import { listeDesVlans, vlansDeLaListe } from "./diagnostic";
import type { Equipement, Lien, Schema } from "./modele";
import { interfaceDe } from "./modele";
import { pageValide, surLaPage } from "./pages";
import { agregatDe, champsDe, configDuBout, estTrunk, vlanDAcces } from "./vlans";

/** D'où l'on part : les équipements à leur place, sans câbles ni adresses ; ou le plateau vide. */
export type Depart = "equipements" | "plateau";

/** Ce qu'il faut refaire, et donc ce que « Comparer » regarde. */
export type ARefaire = { cables: boolean; vlan: boolean; adresses: boolean };

export type ReglagesMemoire = {
  /** La page à refaire ; vide : la première. */
  page: string;
  depart: Depart;
  aRefaire: ARefaire;
};

export const A_REFAIRE_PAR_DEFAUT: ARefaire = { cables: true, vlan: true, adresses: true };

/** Il reste quelque chose à refaire : un plateau vide, ou au moins une case cochée. */
export const reglagesValides = (r: Pick<ReglagesMemoire, "depart" | "aRefaire">): boolean =>
  r.depart === "plateau" || r.aRefaire.cables || r.aRefaire.vlan || r.aRefaire.adresses;

/**
 * La copie à remplir : la page seule (les autres pages n'y sont pas), et ce qu'il faut refaire retiré. Avec le plateau seul,
 * la page est vide. L'original n'est pas touché.
 */
export function preparerMemoire(original: Schema, reglages: ReglagesMemoire): Schema {
  const copie = structuredClone(original);
  const page = pageValide(copie, reglages.page);
  const vue = surLaPage(copie, page);
  const schema: Schema = {
    ...copie,
    equipements: vue.equipements,
    liens: vue.liens,
    relations: vue.relations,
    agregats: vue.agregats,
    groupes: vue.groupes,
    annotations: vue.annotations,
  };
  delete schema.ensembles;
  if (reglages.depart === "plateau") {
    return { ...schema, equipements: [], liens: [], relations: [], agregats: [], groupes: [], annotations: [] };
  }
  if (reglages.aRefaire.cables) {
    schema.liens = [];
    schema.agregats = [];
  }
  for (const e of schema.equipements) {
    if (reglages.aRefaire.vlan) {
      for (const i of e.interfaces) delete i.vlan;
      if (e.gestion) delete e.gestion.vlan;
    }
    if (reglages.aRefaire.adresses) {
      for (const i of e.interfaces) i.adresses = [];
      if (e.gestion) delete e.gestion.adresse;
      delete e.passerelle;
    }
    if (e.gestion && Object.keys(e.gestion).length === 0) delete e.gestion;
  }
  if (reglages.aRefaire.vlan) for (const a of schema.agregats) delete a.vlan;
  return schema;
}

// --- Comparer -------------------------------------------------------------------------------------------------------------

/** Ce que l'écart dit sur le plan du modèle : ce qui manque (en tirets), ou ce qui est faux. */
export type TonEcart = "manquant" | "faux";

export type GenreEcart = "equipement" | "cable" | "ports" | "vlan" | "adresse";

/**
 * Un écart : sa phrase, un détail, et l'objet du modèle où il se montre (un équipement ou un câble) ; un objet posé en trop,
 * qui n'est pas dans le modèle, se montre sur l'équipement du modèle où il est branché, ou nulle part.
 */
export type Ecart = { genre: GenreEcart; ton: TonEcart; texte: string; detail?: string; objet?: string };

/** Les écarts, dans l'ordre où la liste les dit, et ce qui est juste. Le total est la somme des deux. */
export type Comparaison = { ecarts: Ecart[]; justes: number; total: number };

/** Le nom, pour reconnaître un équipement posé : sans casse, sans accents, les espaces réduits. */
export function cleDuNom(nom: string): string {
  return nom
    .toLowerCase()
    .replace(/œ/g, "oe")
    .replace(/æ/g, "ae")
    .normalize("NFD")
    .replace(/\p{M}/gu, "")
    .replace(/\s+/g, " ")
    .trim();
}

/** Chaque équipement du modèle, et celui de la copie qui le refait : le même (même identifiant), sinon le même nom. */
function apparier(modele: Equipement[], mien: Equipement[]): Map<string, Equipement> {
  const paires = new Map<string, Equipement>();
  const pris = new Set<string>();
  for (const e of modele) {
    const meme = mien.find((x) => x.id === e.id);
    if (meme) {
      paires.set(e.id, meme);
      pris.add(meme.id);
    }
  }
  for (const e of modele) {
    if (paires.has(e.id)) continue;
    const cle = cleDuNom(e.nom);
    const meme = mien.find((x) => !pris.has(x.id) && cleDuNom(x.nom) === cle);
    if (meme) {
      paires.set(e.id, meme);
      pris.add(meme.id);
    }
  }
  return paires;
}

const paireDe = (a: string, b: string): string => (a < b ? `${a}|${b}` : `${b}|${a}`);

function nomDe(schema: Schema, id: string): string {
  return schema.equipements.find((e) => e.id === id)?.nom ?? "?";
}

function portDe(schema: Schema, lien: Lien, cote: "a" | "b"): string {
  return interfaceDe(schema, lien[cote])?.nom ?? "?";
}

/** « Cœur 1/0/2 ↔ SW-Étage2 1/25 », le bout `premier` d'abord. */
function boutsDuCable(schema: Schema, lien: Lien, premier?: string): string {
  const [a, b] = premier && lien.b.equipement === premier ? (["b", "a"] as const) : (["a", "b"] as const);
  return `${nomDe(schema, lien[a].equipement)} ${portDe(schema, lien, a)} ↔ ${nomDe(schema, lien[b].equipement)} ${portDe(schema, lien, b)}`;
}

/** Les deux ports d'un câble, sans ordre : « 1/0/2|1/25 ». */
function portsDuCable(schema: Schema, lien: Lien, premier: string): string {
  const [a, b] = lien.b.equipement === premier ? (["b", "a"] as const) : (["a", "b"] as const);
  return `${portDe(schema, lien, a)}|${portDe(schema, lien, b)}`;
}

/** Le VLAN d'un câble : en trunk, son natif et ses VLAN tagués ; en accès, son VLAN ; rien sans VLAN. */
type VlanDuCable = { mode: "trunk"; natif?: number; tagues: number[] } | { mode: "acces"; vlan: number } | null;

function vlanDuCable(schema: Schema, lien: Lien): VlanDuCable {
  if (estTrunk(schema, lien)) {
    for (const bout of [lien.a, lien.b]) {
      const { nonTague, tagues } = champsDe(configDuBout(schema, bout));
      if (nonTague === undefined && !tagues) continue;
      return { mode: "trunk", ...(nonTague !== undefined ? { natif: nonTague } : {}), tagues: [...vlansDeLaListe(tagues)].sort((x, y) => x - y) };
    }
    return { mode: "trunk", tagues: [] };
  }
  const vlan = vlanDAcces(schema, lien);
  return vlan === undefined ? null : { mode: "acces", vlan };
}

const memeVlan = (x: VlanDuCable, y: VlanDuCable): boolean => JSON.stringify(x) === JSON.stringify(y);

/** Le type d'un câble, en peu de mots : « fibre », « cuivre », « console »… */
function typeDuCable(lien: Lien): string {
  if (lien.support === "cuivre") return "cuivre";
  if (lien.support.startsWith("fibre")) return "fibre";
  return traitDuSupport(lien.support).nom.toLowerCase();
}

/** Ce que porte un câble attendu : « fibre, trunk », « cuivre, VLAN 20 ». */
function detailDuCable(schema: Schema, lien: Lien): string {
  const vlan = vlanDuCable(schema, lien);
  const quoi = vlan === null ? "" : vlan.mode === "trunk" ? "trunk" : `VLAN ${vlan.vlan}`;
  return [typeDuCable(lien), quoi].filter(Boolean).join(", ");
}

/** Le nom à donner à un écart de VLAN d'accès : l'équipement qui n'est pas du réseau (un PC, un serveur), sinon le câble. */
function sujetDuCable(schema: Schema, lien: Lien): string {
  const [a, b] = [lien.a.equipement, lien.b.equipement].map((id) => schema.equipements.find((e) => e.id === id));
  const terminal = [a, b].find((e) => e && definition(e.type).categorie !== "reseau");
  return terminal ? terminal.nom : `${a?.nom ?? "?"} ↔ ${b?.nom ?? "?"}`;
}

const texteDesVlans = (vlans: number[]): string => (vlans.length === 0 ? "aucun" : listeDesVlans(vlans));

/** La phrase d'un écart de VLAN ; rien s'ils sont les mêmes. */
function ecartDeVlan(schema: Schema, lien: Lien, attendu: VlanDuCable, pose: VlanDuCable): string | null {
  if (memeVlan(attendu, pose)) return null;
  const entre = `${nomDe(schema, lien.a.equipement)} ↔ ${nomDe(schema, lien.b.equipement)}`;
  if (attendu?.mode === "trunk" && pose?.mode === "trunk") {
    const morceaux: string[] = [];
    if (attendu.natif !== pose.natif) {
      morceaux.push(`natif ${pose.natif ?? "absent"} posé, ${attendu.natif ?? "aucun"} attendu`);
    }
    if (JSON.stringify(attendu.tagues) !== JSON.stringify(pose.tagues)) {
      morceaux.push(`VLAN ${texteDesVlans(pose.tagues)} posés, ${texteDesVlans(attendu.tagues)} attendus`);
    }
    return `Trunk ${entre} : ${morceaux.join(" ; ")}`;
  }
  if (attendu?.mode === "trunk") return `Câble ${entre} : ${pose ? "accès" : "sans VLAN"} posé, trunk attendu`;
  if (pose?.mode === "trunk") return `Câble ${entre} : trunk posé, ${attendu ? "accès" : "sans VLAN"} attendu`;
  const sujet = sujetDuCable(schema, lien);
  if (!pose) return `${sujet} : VLAN absent, ${attendu?.vlan ?? "aucun"} attendu`;
  return `${sujet} : VLAN ${pose.vlan} posé, ${attendu ? attendu.vlan : "aucun"} attendu`;
}

/** Une adresse affichée, et son masque s'il est écrit. */
function lireAdresse(texte: string): { ip: string; prefixe?: string } {
  const [ip = "", prefixe] = texte.trim().split("/");
  return prefixe === undefined ? { ip } : { ip, prefixe };
}

/** La phrase d'un écart d'adresse ; rien si elles se valent (sans masque au modèle, l'adresse seule compte). */
function ecartDAdresse(nom: string, attendue: string, posee: string): string | null {
  const [a, p] = [lireAdresse(attendue), lireAdresse(posee)];
  if (attendue === "" && posee === "") return null;
  if (attendue === "") return `${nom} : adresse ${posee} posée, aucune attendue`;
  if (posee === "") return `${nom} : adresse absente, ${attendue} attendue`;
  if (a.ip === p.ip) {
    if (a.prefixe === undefined || a.prefixe === p.prefixe) return null;
    return `${nom} : masque ${p.prefixe === undefined ? "absent" : `/${p.prefixe}`} posé, /${a.prefixe} attendu`;
  }
  return `${nom} : ${posee} posée, ${attendue} attendue`;
}

/**
 * Compare la copie au modèle, sur la page refaite. Les équipements se reconnaissent par leur nom (le plateau seul) ; les
 * câbles par les équipements qu'ils relient, puis par leurs ports quand `ports` est vrai (en mode simplifié, les ports ne
 * se choisissent pas : ils ne comptent pas) ; les VLAN et les adresses, s'ils étaient à refaire.
 */
export function comparer(original: Schema, copie: Schema, reglages: ReglagesMemoire, options: { ports: boolean }): Comparaison {
  const page = pageValide(original, reglages.page);
  const modele = surLaPage(original, page);
  const mien = surLaPage(copie, pageValide(copie, page));
  const paires = apparier(modele.equipements, mien.equipements);
  const versModele = new Map([...paires].map(([m, x]) => [x.id, m]));
  const groupes: Record<"equipements" | "manquants" | "nombres" | "ports" | "enTrop" | "vlan" | "adresses", Ecart[]> = {
    equipements: [],
    manquants: [],
    nombres: [],
    ports: [],
    enTrop: [],
    vlan: [],
    adresses: [],
  };
  let justes = 0;

  // Les équipements : posés, du bon type, avec le plateau seul ; présents, sinon.
  for (const e of modele.equipements) {
    const sien = paires.get(e.id);
    if (!sien) {
      groupes.equipements.push({ genre: "equipement", ton: "manquant", texte: `Équipement manquant : ${e.nom}`, detail: definition(e.type).nom, objet: e.id });
    } else if (reglages.depart === "plateau") {
      if (sien.type === e.type) justes++;
      else {
        groupes.equipements.push({
          genre: "equipement",
          ton: "faux",
          texte: `${e.nom} : ${definition(sien.type).nom.toLowerCase()} posé, ${definition(e.type).nom.toLowerCase()} attendu`,
          objet: e.id,
        });
      }
    }
  }
  for (const x of mien.equipements) {
    if (!versModele.has(x.id)) groupes.equipements.push({ genre: "equipement", ton: "faux", texte: `Équipement en trop : ${x.nom}` });
  }

  // Les câbles, par paire d'équipements du modèle.
  if (reglages.depart === "plateau" || reglages.aRefaire.cables || reglages.aRefaire.vlan) {
    const attendus = new Map<string, Lien[]>();
    for (const l of modele.liens) {
      const cle = paireDe(l.a.equipement, l.b.equipement);
      attendus.set(cle, [...(attendus.get(cle) ?? []), l]);
    }
    const poses = new Map<string, Lien[]>();
    for (const l of mien.liens) {
      const [a, b] = [versModele.get(l.a.equipement), versModele.get(l.b.equipement)];
      // Un câble vers un équipement en trop : l'équipement en trop le dit déjà.
      if (!a || !b) continue;
      const cle = paireDe(a, b);
      poses.set(cle, [...(poses.get(cle) ?? []), l]);
    }
    const aComparerCables = reglages.depart === "plateau" || reglages.aRefaire.cables;
    for (const [cle, liste] of attendus) {
      const [premier = ""] = cle.split("|");
      const siens = poses.get(cle) ?? [];
      const entre = `${nomDe(modele, liste[0]?.a.equipement ?? "")} ↔ ${nomDe(modele, liste[0]?.b.equipement ?? "")}`;
      if (siens.length === 0) {
        if (!aComparerCables) continue;
        for (const l of liste) {
          groupes.manquants.push({ genre: "cable", ton: "manquant", texte: `Câble manquant : ${boutsDuCable(modele, l)}`, detail: detailDuCable(modele, l), objet: l.id });
        }
        continue;
      }
      // Les câbles se répondent d'abord par leurs ports, puis dans l'ordre.
      const sienPremier = paires.get(premier)?.id ?? "";
      const restants = [...siens];
      const couples: [Lien, Lien][] = [];
      const seuls: Lien[] = [];
      for (const l of liste) {
        const k = restants.findIndex((x) => portsDuCable(mien, x, sienPremier) === portsDuCable(modele, l, premier));
        if (k >= 0) couples.push([l, ...restants.splice(k, 1)] as [Lien, Lien]);
        else seuls.push(l);
      }
      const sansPaire: Lien[] = [];
      for (const l of seuls) {
        const x = restants.shift();
        if (x) couples.push([l, x]);
        else sansPaire.push(l);
      }
      if (aComparerCables) {
        if (sansPaire.length > 0) {
          const agregat = liste.some((l) => agregatDe(modele, l.a) || agregatDe(modele, l.b));
          const n = siens.length;
          groupes.nombres.push({
            genre: "cable",
            ton: "manquant",
            texte: `${agregat ? "Agrégat" : "Câbles"} ${entre} : ${n} ${n > 1 ? "câbles posés" : "câble posé"}, ${liste.length} attendus`,
            objet: sansPaire[0]?.id,
          });
        }
        if (restants.length > 0) {
          groupes.nombres.push({
            genre: "cable",
            ton: "faux",
            texte: `Câbles ${entre} : ${siens.length} posés, ${liste.length} ${liste.length > 1 ? "attendus" : "attendu"}`,
            objet: liste[0]?.id,
          });
        }
      }
      for (const [attendu, pose] of couples) {
        if (aComparerCables) {
          if (options.ports && portsDuCable(mien, pose, sienPremier) !== portsDuCable(modele, attendu, premier)) {
            groupes.ports.push({
              genre: "ports",
              ton: "faux",
              texte: `Câble ${entre} : ports ${portsDuCable(mien, pose, sienPremier).replace("|", " ↔ ")} posés, ${portsDuCable(modele, attendu, premier).replace("|", " ↔ ")} attendus`,
              objet: attendu.id,
            });
          } else justes++;
        }
        if (reglages.depart === "plateau" || reglages.aRefaire.vlan) {
          const [v, w] = [vlanDuCable(modele, attendu), vlanDuCable(mien, pose)];
          if (v === null && w === null) continue;
          const texte = ecartDeVlan(modele, attendu, v, w);
          if (texte) groupes.vlan.push({ genre: "vlan", ton: "faux", texte, objet: attendu.id });
          else justes++;
        }
      }
    }
    if (aComparerCables) {
      for (const [cle, siens] of poses) {
        if (attendus.has(cle)) continue;
        const [a = "", b = ""] = cle.split("|");
        for (let n = 0; n < siens.length; n++) {
          groupes.enTrop.push({ genre: "cable", ton: "faux", texte: `Câble en trop : ${nomDe(modele, a)} ↔ ${nomDe(modele, b)}`, objet: a });
        }
      }
    }
  }

  // Les adresses, sur chaque équipement refait.
  if (reglages.depart === "plateau" || reglages.aRefaire.adresses) {
    for (const e of modele.equipements) {
      const sien = paires.get(e.id);
      if (!sien) continue;
      const [attendue, posee] = [adresseAffichee(e), adresseAffichee(sien)];
      if (attendue === "" && posee === "") continue;
      const texte = ecartDAdresse(e.nom, attendue, posee);
      if (texte) groupes.adresses.push({ genre: "adresse", ton: "faux", texte, objet: e.id });
      else justes++;
    }
  }

  const ecarts = [
    ...groupes.equipements,
    ...groupes.manquants,
    ...groupes.nombres,
    ...groupes.ports,
    ...groupes.enTrop,
    ...groupes.vlan,
    ...groupes.adresses,
  ];
  return { ecarts, justes, total: justes + ecarts.length };
}

// --- L'issue -----------------------------------------------------------------------------------------------------------------

/** À partir de ce nombre d'écarts, « J'avais oublié » est l'issue proposée. */
export const SEUIL_OUBLI = 3;

export type Issue = "valider" | "valider-quand-meme" | "oublie";

/** Sans écart : « Valider » ; jusqu'au seuil : « Valider quand même » ; au-delà : « J'avais oublié ». */
export const issueProposee = (c: Pick<Comparaison, "ecarts">): Issue =>
  c.ecarts.length === 0 ? "valider" : c.ecarts.length >= SEUIL_OUBLI ? "oublie" : "valider-quand-meme";

export const NOMS_ISSUE: Record<Issue, string> = {
  valider: "Valider",
  "valider-quand-meme": "Valider quand même",
  oublie: "J'avais oublié",
};

/** « 5 écarts », « 1 écart », « Aucun écart ». */
export const texteDesEcarts = (n: number): string => (n === 0 ? "Aucun écart" : `${n} ${n > 1 ? "écarts" : "écart"}`);

/** « 14 justes sur 19 ». */
export const texteDesJustes = (c: Pick<Comparaison, "justes" | "total">): string =>
  `${c.justes} ${c.justes > 1 ? "justes" : "juste"} sur ${c.total}`;

/** Ce que les écarts montrent sur le plan du modèle : le ton de chaque objet touché (ce qui manque l'emporte). */
export function tonsDesEcarts(ecarts: Ecart[]): Map<string, TonEcart> {
  const tons = new Map<string, TonEcart>();
  for (const e of ecarts) {
    if (!e.objet) continue;
    if (tons.get(e.objet) !== "manquant") tons.set(e.objet, e.ton);
  }
  return tons;
}

/** Les numéros des écarts sur le plan : un par objet, le premier ; son titre dit tous ceux qui le touchent. */
export function reperesDesEcarts(ecarts: Ecart[]): { objet: string; numero: number; titre: string }[] {
  const parObjet = new Map<string, { objet: string; numero: number; titre: string }>();
  ecarts.forEach((e, rang) => {
    if (!e.objet) return;
    const deja = parObjet.get(e.objet);
    const ligne = `${rang + 1} : ${e.texte}`;
    if (deja) deja.titre = `${deja.titre}\n${ligne}`;
    else parObjet.set(e.objet, { objet: e.objet, numero: rang + 1, titre: ligne });
  });
  return [...parObjet.values()];
}

/** « 11 min », « moins d'une minute » : le temps passé depuis `debut`. */
export function texteDuTemps(debut: number, maintenant: number): string {
  const minutes = Math.floor(Math.max(0, maintenant - debut) / 60_000);
  return minutes < 1 ? "moins d'une minute" : `${minutes} min`;
}
