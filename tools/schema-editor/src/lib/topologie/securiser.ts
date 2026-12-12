// « Sécuriser ce schéma » (rangée 49C) : trois niveaux, chacun une liste d'ajouts expliqués. La liste vient des règles
// ci-dessous, ou de l'assistant quand il est là : dans les deux cas c'est l'application qui la vérifie, place les
// équipements et les relie, sur une copie. Tout ce qui est ajouté est « prévu », sans adresse : un schéma de principe.

import { definition } from "./catalogue";
import { ecrireSchema, lireSchema } from "./format";
import type { Equipement, Extremite, Lien, Point, Schema } from "./modele";
import { equipementDe, nouvelId } from "./modele";
import { ajouterInterface, connecter, creerEquipement, interfaceIndisponible, rebrancher, relier } from "./operations";

export type NiveauDeSecurite = "essentiel" | "standard" | "renforce";
export const NIVEAUX: { valeur: NiveauDeSecurite; nom: string; resume: string }[] = [
  { valeur: "essentiel", nom: "Essentiel", resume: "Le minimum : filtrer l'entrée, isoler les invités et la gestion." },
  { valeur: "standard", nom: "Standard", resume: "Essentiel, plus une DMZ, la détection d'intrusion et un lien doublé." },
  { valeur: "renforce", nom: "Renforcé", resume: "Standard, plus la haute disponibilité et la prévention d'intrusion en coupure." },
];

/** Ce qui peut s'ajouter. L'assistant ne choisit que dans cette liste : rien d'autre ne se dessine. */
export type GenreAjout =
  | "pare-feu"
  | "vlan-invites"
  | "vlan-gestion"
  | "dmz"
  | "lien-double"
  | "ids"
  | "ips"
  | "pare-feu-ha"
  | "coeur-double"
  | "annuaire-double";

/** L'ordre où les ajouts se dessinent : chacun s'appuie sur les précédents. */
const ORDRE: GenreAjout[] = ["pare-feu", "vlan-invites", "vlan-gestion", "dmz", "lien-double", "annuaire-double", "ids", "ips", "pare-feu-ha", "coeur-double"];

const TEXTES: Record<GenreAjout, { titre: string; raison: string }> = {
  "pare-feu": { titre: "Un pare-feu en tête", raison: "Tout ce qui entre et sort passe par un seul point, où il est filtré." },
  "vlan-invites": { titre: "Un VLAN pour les invités", raison: "Un appareil de passage ne voit ni les postes ni les serveurs." },
  "vlan-gestion": { titre: "Un VLAN de gestion", raison: "L'administration des équipements est séparée du trafic des utilisateurs." },
  dmz: { titre: "Une DMZ", raison: "Ce qui est joignable d'Internet vit à part : une faille n'ouvre pas le réseau interne." },
  "lien-double": { titre: "Un second lien vers le cœur", raison: "À agréger (LACP) : un câble débranché ne coupe plus tout le site." },
  ids: { titre: "Une sonde de détection (IDS)", raison: "Sur un port miroir du cœur, elle signale une intrusion sans gêner le trafic." },
  ips: { titre: "Une prévention d'intrusion (IPS) en coupure", raison: "Entre le pare-feu et le cœur, elle bloque ce qu'elle reconnaît, au lieu de seulement le signaler." },
  "pare-feu-ha": { titre: "Deux pare-feu en haute disponibilité", raison: "Le second reprend si le premier tombe : la sortie ne dépend plus d'un seul boîtier." },
  "coeur-double": { titre: "Deux cœurs, les liens doublés", raison: "Chaque switch est relié aux deux cœurs : la panne de l'un ne coupe personne." },
  "annuaire-double": { titre: "Un second serveur d'authentification", raison: "L'annuaire est répliqué : la panne du premier n'empêche plus personne de s'authentifier." },
};

const PAR_NIVEAU: Record<NiveauDeSecurite, GenreAjout[]> = {
  essentiel: ["pare-feu", "vlan-invites", "vlan-gestion"],
  standard: ["pare-feu", "vlan-invites", "vlan-gestion", "dmz", "lien-double", "annuaire-double", "ids"],
  renforce: ["pare-feu", "vlan-invites", "vlan-gestion", "dmz", "lien-double", "annuaire-double", "ips", "pare-feu-ha", "coeur-double"],
};

export type Ajout = { genre: GenreAjout; titre: string; raison: string };

// --- Lire le schéma ---------------------------------------------------------------------------------------------------

const estReseau = (e: Equipement) => definition(e.type).categorie === "reseau";
const estExterieur = (e: Equipement) => definition(e.type).categorie === "contexte";
const COEURS = new Set(["switch-coeur", "switch-distribution", "switch"]);
const SORTIES = new Set(["routeur", "cpe", "modem", "sd-wan", "cato-socket"]);

const liensDe = (schema: Schema, id: string) => schema.liens.filter((l) => l.a.equipement === id || l.b.equipement === id);
const voisinDe = (l: Lien, id: string) => (l.a.equipement === id ? l.b.equipement : l.a.equipement);

/** Le plus relié d'une liste ; à égalité, le premier du schéma. */
function plusRelie(schema: Schema, candidats: Equipement[]): Equipement | null {
  let meilleur: Equipement | null = null;
  for (const e of candidats) {
    if (!meilleur || liensDe(schema, e.id).length > liensDe(schema, meilleur.id).length) meilleur = e;
  }
  return meilleur;
}

/** Le cœur : un switch de cœur, sinon le switch le plus relié ; jamais celui d'une DMZ. */
export function coeurDe(schema: Schema): Equipement | null {
  const enDmz = new Set(schema.groupes.filter((g) => /dmz/i.test(g.nom)).flatMap((g) => g.membres));
  const switches = schema.equipements.filter((e) => COEURS.has(e.type) && !enDmz.has(e.id));
  return plusRelie(schema, switches.filter((e) => e.type === "switch-coeur")) ?? plusRelie(schema, switches);
}

const pareFeuDe = (schema: Schema) => plusRelie(schema, schema.equipements.filter((e) => e.type === "pare-feu"));

/** Par où le site sort : l'équipement relié à l'extérieur, sinon le routeur le plus relié. */
function sortieDe(schema: Schema): Equipement | null {
  const relies = schema.liens.flatMap((l) => {
    const [a, b] = [equipementDe(schema, l.a.equipement), equipementDe(schema, l.b.equipement)];
    if (!a || !b || estExterieur(a) === estExterieur(b)) return [];
    return [estExterieur(a) ? b : a];
  });
  return plusRelie(schema, relies) ?? plusRelie(schema, schema.equipements.filter((e) => SORTIES.has(e.type)));
}

const aUnVlan = (schema: Schema, mots: RegExp) => schema.vlans.some((v) => mots.test(v.nom));
const enHauteDispo = (schema: Schema, id: string) =>
  schema.relations.some((r) => r.genre === "haute-disponibilite" && (r.de === id || r.vers === id));

/** Le serveur auprès duquel tout le schéma s'authentifie, s'il est seul : ni second, ni paire, ni grappe (50C). */
export function annuaireSeul(schema: Schema): Equipement | null {
  const serveurs = [...new Set(schema.relations.filter((r) => r.genre === "authentification").map((r) => r.vers))];
  const seul = serveurs.length === 1 ? equipementDe(schema, serveurs[0] as string) : undefined;
  if (!seul) return null;
  const double = schema.relations.some((r) => (r.genre === "haute-disponibilite" || r.genre === "cluster") && (r.de === seul.id || r.vers === seul.id));
  return double ? null : seul;
}

/** Ce qu'un ajout suppose du schéma tel qu'il est, les ajouts d'avant compris. */
function utile(schema: Schema, genre: GenreAjout): boolean {
  const [coeur, pareFeu] = [coeurDe(schema), pareFeuDe(schema)];
  switch (genre) {
    case "pare-feu":
      return !pareFeu && (coeur !== null || sortieDe(schema) !== null);
    case "vlan-invites":
      return schema.equipements.some(estReseau) && !aUnVlan(schema, /invit|guest|visiteur/i);
    case "vlan-gestion":
      return schema.equipements.some(estReseau) && !aUnVlan(schema, /gestion|admin|management|mgmt/i);
    case "dmz":
      return pareFeu !== null && !schema.groupes.some((g) => /dmz/i.test(g.nom)) && !aUnVlan(schema, /dmz/i);
    case "lien-double":
      // Un seul câble du pare-feu au cœur, et rien en coupure entre eux qui en porterait déjà un autre.
      return (
        pareFeu !== null &&
        coeur !== null &&
        liensDe(schema, pareFeu.id).filter((l) => voisinDe(l, pareFeu.id) === coeur.id).length === 1 &&
        !schema.equipements.some((e) => e.id !== pareFeu.id && e.id !== coeur.id && [pareFeu.id, coeur.id].every((id) => liensDe(schema, e.id).some((l) => voisinDe(l, e.id) === id)))
      );
    case "ids":
    case "ips":
      return coeur !== null && !schema.equipements.some((e) => /\b(ids|ips)\b/i.test(`${e.nom} ${e.role ?? ""}`));
    case "pare-feu-ha":
      return pareFeu !== null && !enHauteDispo(schema, pareFeu.id) && schema.equipements.filter((e) => e.type === "pare-feu").length === 1;
    case "annuaire-double":
      return annuaireSeul(schema) !== null;
    case "coeur-double":
      return coeur !== null && !enHauteDispo(schema, coeur.id) && schema.equipements.filter((e) => e.type === "switch-coeur").length < 2;
  }
}

// --- Dessiner ---------------------------------------------------------------------------------------------------------

const ECART = 150;

/** La place la plus proche de `voulue` où rien n'est posé, en s'écartant vers la droite puis vers le bas. */
function placeLibre(schema: Schema, voulue: Point, page: string | undefined): Point {
  const pris = (p: Point) =>
    schema.equipements.some((e) => e.page === page && Math.abs(e.position.x - p.x) < ECART - 30 && Math.abs(e.position.y - p.y) < ECART - 50);
  for (let tour = 0; tour < 40; tour++) {
    for (const [dx, dy] of [[tour, 0], [-tour, 0], [tour, 1], [-tour, 1]] as const) {
      const p = { x: Math.round(voulue.x + dx * ECART), y: Math.round(voulue.y + dy * ECART) };
      if (!pris(p)) return p;
    }
  }
  return voulue;
}

function prevu(schema: Schema, type: string, nom: string, voulue: Point, modele: Equipement | null, role: string): Equipement {
  const e = creerEquipement(schema, type, placeLibre(schema, voulue, modele?.page));
  e.nom = schema.equipements.some((x) => x.id !== e.id && x.nom === nom) ? `${nom} (prévu)` : nom;
  e.statut = "prevu";
  e.role = role;
  if (modele?.page) e.page = modele.page;
  return e;
}

/** Un port où brancher un câble : le premier libre, sinon un nouveau. */
function port(schema: Schema, e: Equipement): Extremite {
  const libre = e.interfaces.find((i) => interfaceIndisponible(schema, { equipement: e.id, interface: i.id }) === null);
  return { equipement: e.id, interface: (libre ?? ajouterInterface(schema, e.id)).id };
}

function cabler(schema: Schema, a: Equipement, b: Equipement, description: string): Lien {
  return connecter(schema, port(schema, a), port(schema, b), { statut: "prevu", description });
}

const milieu = (a: Point, b: Point): Point => ({ x: (a.x + b.x) / 2, y: (a.y + b.y) / 2 });

/** Pose `nouveau` en coupure sur le câble entre `de` et `vers` : le câble va à lui, un second en repart. */
function enCoupure(schema: Schema, lien: Lien, vers: Equipement, nouveau: Equipement, description: string): void {
  rebrancher(schema, lien.id, lien.a.equipement === vers.id ? "a" : "b", port(schema, nouveau));
  cabler(schema, nouveau, vers, description);
}

function vlanLibre(schema: Schema, voulu: number): number {
  let n = voulu;
  while (schema.vlans.some((v) => v.numero === n)) n++;
  return n;
}

const DESSINS: Record<GenreAjout, (schema: Schema) => void> = {
  "pare-feu": (schema) => {
    const [sortie, coeur] = [sortieDe(schema), coeurDe(schema)];
    // Vers l'intérieur : le câble de la sortie qui va au cœur, sinon son premier câble qui ne sort pas du site.
    const dedans = sortie
      ? (liensDe(schema, sortie.id).find((l) => voisinDe(l, sortie.id) === coeur?.id) ??
        liensDe(schema, sortie.id).find((l) => !estExterieur(equipementDe(schema, voisinDe(l, sortie.id)) as Equipement)))
      : undefined;
    const suivant = dedans && sortie ? equipementDe(schema, voisinDe(dedans, sortie.id)) : undefined;
    if (sortie && dedans && suivant) {
      const fw = prevu(schema, "pare-feu", "FW", milieu(sortie.position, suivant.position), sortie, "Filtrage en tête");
      enCoupure(schema, dedans, suivant, fw, "Vers le réseau interne");
      return;
    }
    const pres = (sortie ?? coeur) as Equipement;
    const fw = prevu(schema, "pare-feu", "FW", { x: pres.position.x, y: pres.position.y - ECART }, pres, "Filtrage en tête");
    cabler(schema, fw, pres, "Vers le réseau interne");
  },
  "vlan-invites": (schema) => {
    schema.vlans.push({ id: nouvelId("v"), numero: vlanLibre(schema, 90), nom: "Invités (prévu)", description: "Isolé du réseau interne : Internet seulement.", sousReseaux: [] });
  },
  "vlan-gestion": (schema) => {
    schema.vlans.push({ id: nouvelId("v"), numero: vlanLibre(schema, 99), nom: "Gestion (prévu)", description: "Administration des équipements, à part du trafic des utilisateurs.", sousReseaux: [] });
  },
  dmz: (schema) => {
    const fw = pareFeuDe(schema) as Equipement;
    const sw = prevu(schema, "switch", "SW-DMZ", { x: fw.position.x + 2 * ECART, y: fw.position.y }, fw, "Serveurs joignables d'Internet");
    cabler(schema, fw, sw, "Patte DMZ du pare-feu");
    schema.groupes.push({
      id: nouvelId("g"),
      ...(fw.page ? { page: fw.page } : {}),
      nom: "DMZ (prévue)",
      genre: "zone",
      membres: [sw.id],
      position: { x: sw.position.x - 90, y: sw.position.y - 80 },
      taille: { largeur: 180, hauteur: 170 },
    });
  },
  "lien-double": (schema) => {
    cabler(schema, pareFeuDe(schema) as Equipement, coeurDe(schema) as Equipement, "Second lien, à agréger au premier (LACP)");
  },
  ids: (schema) => {
    const coeur = coeurDe(schema) as Equipement;
    const sonde = prevu(schema, "equipement-reseau", "IDS", { x: coeur.position.x - ECART, y: coeur.position.y }, coeur, "Détection d'intrusion (IDS)");
    cabler(schema, coeur, sonde, "Port miroir : copie du trafic");
  },
  ips: (schema) => {
    const [coeur, fw] = [coeurDe(schema) as Equipement, pareFeuDe(schema)];
    const amont = fw ? liensDe(schema, fw.id).find((l) => voisinDe(l, fw.id) === coeur.id) : undefined;
    const pres = fw ?? coeur;
    const ips = prevu(schema, "equipement-reseau", "IPS", fw ? milieu(fw.position, coeur.position) : { x: coeur.position.x - ECART, y: coeur.position.y }, pres, "Prévention d'intrusion (IPS), en coupure");
    if (amont) enCoupure(schema, amont, coeur, ips, "Trafic filtré vers le cœur");
    else cabler(schema, ips, coeur, "En coupure devant le cœur");
  },
  "pare-feu-ha": (schema) => {
    const fw = pareFeuDe(schema) as Equipement;
    const voisins = [...new Set(liensDe(schema, fw.id).map((l) => voisinDe(l, fw.id)))];
    const second = prevu(schema, "pare-feu", `${fw.nom}-2`, { x: fw.position.x + ECART, y: fw.position.y }, fw, "Second pare-feu, haute disponibilité");
    relier(schema, { genre: "haute-disponibilite", de: fw.id, vers: second.id, statut: "prevu", nom: "Actif / passif" });
    for (const id of voisins) cabler(schema, second, equipementDe(schema, id) as Equipement, "Lien doublé");
  },
  "annuaire-double": (schema) => {
    const premier = annuaireSeul(schema) as Equipement;
    const clients = [...new Set(schema.relations.filter((r) => r.genre === "authentification" && r.vers === premier.id).map((r) => r.de))];
    const voisin = equipementDe(schema, liensDe(schema, premier.id).map((l) => voisinDe(l, premier.id))[0] ?? "");
    const second = prevu(schema, premier.type, `${premier.nom}-2`, { x: premier.position.x + ECART, y: premier.position.y }, premier, "Second serveur d'authentification");
    relier(schema, { genre: "haute-disponibilite", de: premier.id, vers: second.id, statut: "prevu", nom: "Annuaire répliqué" });
    if (voisin) cabler(schema, second, voisin, "Lien du second annuaire");
    for (const client of clients) relier(schema, { genre: "authentification", de: client, vers: second.id, statut: "prevu" });
  },
  "coeur-double": (schema) => {
    const coeur = coeurDe(schema) as Equipement;
    const voisins = [...new Set(liensDe(schema, coeur.id).map((l) => voisinDe(l, coeur.id)))]
      .map((id) => equipementDe(schema, id) as Equipement)
      .filter((e) => estReseau(e) && !/\bids\b/i.test(e.nom));
    const second = prevu(schema, coeur.type, `${coeur.nom}-2`, { x: coeur.position.x + ECART, y: coeur.position.y }, coeur, "Second cœur");
    relier(schema, { genre: "haute-disponibilite", de: coeur.id, vers: second.id, statut: "prevu", nom: "Cœurs redondants" });
    cabler(schema, coeur, second, "Lien entre les deux cœurs");
    for (const e of voisins) cabler(schema, second, e, "Lien doublé");
  },
};

// --- Proposer, vérifier, créer ----------------------------------------------------------------------------------------

/** Dessine les ajouts possibles parmi `genres`, dans l'ordre, sur ce schéma ; rend ceux qui ont été dessinés. */
function dessiner(schema: Schema, genres: readonly GenreAjout[]): GenreAjout[] {
  const faits: GenreAjout[] = [];
  for (const genre of ORDRE) {
    if (!genres.includes(genre) || !utile(schema, genre)) continue;
    // La prévention en coupure remplace la sonde : jamais les deux.
    if (genre === "ids" && genres.includes("ips")) continue;
    DESSINS[genre](schema);
    faits.push(genre);
  }
  return faits;
}

const copieDe = (schema: Schema): Schema => lireSchema(ecrireSchema(schema)).schema;

/** Les ajouts d'un niveau pour ce schéma, par les règles de l'application : seuls ceux qui lui manquent. */
export function ajoutsParRegles(schema: Schema, niveau: NiveauDeSecurite): Ajout[] {
  return dessiner(copieDe(schema), PAR_NIVEAU[niveau]).map((genre) => ({ genre, ...TEXTES[genre] }));
}

/** Ce que l'assistant a rendu pour un niveau : des genres de la liste, chacun avec sa raison. */
export type AjoutPropose = { genre: string; raison: string };

const RAISON_MAX = 240;

/**
 * La liste de l'assistant, vérifiée : seuls les genres connus et utiles à ce schéma restent, une fois chacun, dans
 * l'ordre où ils se dessinent ; sa raison est gardée (bornée), sinon celle de l'application.
 */
export function ajoutsVerifies(schema: Schema, proposes: readonly AjoutPropose[]): Ajout[] {
  const raisons = new Map<GenreAjout, string>();
  for (const p of proposes) {
    const genre = ORDRE.find((g) => g === p.genre);
    if (genre && !raisons.has(genre)) raisons.set(genre, p.raison.trim().slice(0, RAISON_MAX));
  }
  return dessiner(copieDe(schema), [...raisons.keys()]).map((genre) => ({
    genre,
    titre: TEXTES[genre].titre,
    raison: raisons.get(genre) || TEXTES[genre].raison,
  }));
}

export type CopieSecurisee = { schema: Schema; equipements: number; liens: number };

/**
 * La copie sécurisée : le schéma tel qu'il est, plus les ajouts, tous « prévus ». L'original n'est pas touché ; la copie
 * n'a pas d'identifiant, c'est un nouveau schéma.
 */
export function copieSecurisee(schema: Schema, niveau: NiveauDeSecurite, ajouts: readonly Ajout[]): CopieSecurisee {
  const copie = copieDe(schema);
  const [equipements, liens] = [copie.equipements.length, copie.liens.length];
  dessiner(copie, ajouts.map((a) => a.genre));
  const nom = NIVEAUX.find((n) => n.valeur === niveau)?.nom ?? "";
  copie.id = "";
  copie.titre = `${schema.titre || "Schéma"} · sécurité ${nom.toLowerCase()}`;
  return { schema: copie, equipements: copie.equipements.length - equipements, liens: copie.liens.length - liens };
}

/** Ce que l'assistant doit savoir de la liste : les genres permis, en clair. */
export const GENRES_PERMIS: { genre: GenreAjout; titre: string }[] = ORDRE.map((genre) => ({ genre, titre: TEXTES[genre].titre }));
