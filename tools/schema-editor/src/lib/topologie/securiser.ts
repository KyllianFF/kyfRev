// « Sécuriser ce schéma » (rangées 49C et 51C) : trois profils, chacun une liste d'ajouts expliqués. La liste vient des
// règles ci-dessous, ou de l'assistant quand il est là : dans les deux cas c'est l'application qui la vérifie, place les
// équipements et les relie. Les ajouts se montrent d'abord sur le plan, en prévisualisation : rien n'est écrit avant
// « Appliquer ». Tout ce qui est ajouté est « prévu », sans adresse : un schéma de principe.

import { definition } from "./catalogue";
import { ecrireSchema, lireSchema } from "./format";
import type { Equipement, Extremite, Lien, Point, Schema } from "./modele";
import { equipementDe, nouvelId } from "./modele";
import { ajouterInterface, connecter, creerEquipement, interfaceIndisponible, rebrancher, relier } from "./operations";

export type NiveauDeSecurite = "essentiel" | "standard" | "renforce";
/**
 * Les trois profils (51C). Les clés sont celles de la rangée 49, que l'assistant connaît ; les noms sont ceux de la
 * rangée 51 : « nom » et « precision » se lisent ensemble (« Standard (Périmètre & DMZ) »).
 */
export const NIVEAUX: { valeur: NiveauDeSecurite; nom: string; precision: string; resume: string }[] = [
  { valeur: "essentiel", nom: "Durcissement logique", precision: "0 matériel", resume: "Aucun matériel à acheter : des VLAN qui isolent les invités et la gestion des équipements." },
  { valeur: "standard", nom: "Standard", precision: "Périmètre & DMZ", resume: "Le durcissement logique, plus un pare-feu à états en tête, une DMZ, un bastion d'administration et une sonde." },
  { valeur: "renforce", nom: "Haute Dispo", precision: "Critique / NIS 2", resume: "Le standard, sans plus aucun point de panne unique : pare-feu en paire actif/passif, second lien WAN, cœurs et annuaire doublés." },
];
/** Le nom entier d'un profil : « Standard (Périmètre & DMZ) ». */
export const nomDuNiveau = (niveau: NiveauDeSecurite): string => {
  const n = NIVEAUX.find((x) => x.valeur === niveau) as (typeof NIVEAUX)[number];
  return n.valeur === "essentiel" ? n.nom : `${n.nom} (${n.precision})`;
};

/** Ce qui peut s'ajouter. L'assistant ne choisit que dans cette liste : rien d'autre ne se dessine. */
export type GenreAjout =
  | "pare-feu"
  | "vlan-invites"
  | "vlan-gestion"
  | "dmz"
  | "bastion"
  | "wan-double"
  | "lien-double"
  | "ids"
  | "ips"
  | "pare-feu-ha"
  | "coeur-double"
  | "annuaire-double";

/** L'ordre où les ajouts se dessinent : chacun s'appuie sur les précédents. */
const ORDRE: GenreAjout[] = ["pare-feu", "vlan-invites", "vlan-gestion", "dmz", "bastion", "lien-double", "annuaire-double", "ids", "ips", "pare-feu-ha", "wan-double", "coeur-double"];

const TEXTES: Record<GenreAjout, { titre: string; raison: string }> = {
  "pare-feu": { titre: "Un pare-feu en tête", raison: "Tout ce qui entre et sort passe par un seul point, où il est filtré." },
  "vlan-invites": { titre: "Un VLAN pour les invités", raison: "Un appareil de passage ne voit ni les postes ni les serveurs." },
  "vlan-gestion": { titre: "Un VLAN de gestion", raison: "L'administration des équipements est séparée du trafic des utilisateurs." },
  dmz: { titre: "Une DMZ", raison: "Ce qui est joignable d'Internet vit à part : une faille n'ouvre pas le réseau interne." },
  bastion: { titre: "Un bastion d'administration", raison: "On n'administre plus les équipements que par lui : un seul point d'entrée, journalisé." },
  "wan-double": { titre: "Un second lien WAN", raison: "Par un autre opérateur : la panne d'un accès ne coupe plus le site d'Internet." },
  "lien-double": { titre: "Un second lien vers le cœur", raison: "À agréger (LACP) : un câble débranché ne coupe plus tout le site." },
  ids: { titre: "Une sonde de détection (IDS)", raison: "Sur un port miroir du cœur, elle signale une intrusion sans gêner le trafic." },
  ips: { titre: "Une prévention d'intrusion (IPS) en coupure", raison: "Entre le pare-feu et le cœur, elle bloque ce qu'elle reconnaît, au lieu de seulement le signaler." },
  "pare-feu-ha": { titre: "Deux pare-feu en haute disponibilité", raison: "Le second reprend si le premier tombe : la sortie ne dépend plus d'un seul boîtier." },
  "coeur-double": { titre: "Deux cœurs, les liens doublés", raison: "Chaque switch est relié aux deux cœurs : la panne de l'un ne coupe personne." },
  "annuaire-double": { titre: "Un second serveur d'authentification", raison: "L'annuaire est répliqué : la panne du premier n'empêche plus personne de s'authentifier." },
};

/** Chaque profil reprend le précédent. Le premier n'ajoute aucun matériel : le pare-feu commence au deuxième (51C). */
const PAR_NIVEAU: Record<NiveauDeSecurite, GenreAjout[]> = {
  essentiel: ["vlan-invites", "vlan-gestion"],
  standard: ["vlan-invites", "vlan-gestion", "pare-feu", "dmz", "bastion", "ids"],
  renforce: ["vlan-invites", "vlan-gestion", "pare-feu", "dmz", "bastion", "ips", "pare-feu-ha", "wan-double", "lien-double", "coeur-double", "annuaire-double"],
};

/** « Pourquoi cette recommandation ? » : le risque couvert, l'effet sur les points de panne uniques, sur les VLAN et le routage. */
export type Pourquoi = { risque: string; spof: string; reseau: string };
const POURQUOI: Record<GenreAjout, Pourquoi> = {
  "pare-feu": {
    risque: "Tout ce qui entre et sort est filtré en un seul point.",
    spof: "Il en crée un : un seul boîtier. « Haute Dispo » le lève avec une paire.",
    reseau: "Le routage entre VLAN et vers Internet passe par lui.",
  },
  "vlan-invites": {
    risque: "Un appareil de passage, peut-être infecté, n'atteint ni les postes ni les serveurs.",
    spof: "Aucun effet : rien n'est ajouté ni retiré du chemin.",
    reseau: "Un VLAN de plus, à porter sur les trunks et à limiter à Internet par une règle.",
  },
  "vlan-gestion": {
    risque: "L'interface d'administration des équipements n'est plus joignable depuis un poste d'utilisateur.",
    spof: "Aucun effet : rien n'est ajouté ni retiré du chemin.",
    reseau: "Un VLAN de plus, à porter sur les trunks ; les adresses de gestion y déménagent.",
  },
  dmz: {
    risque: "Un serveur exposé qui tombe aux mains d'un attaquant ne lui ouvre pas le réseau interne.",
    spof: "Aucun de plus pour le réseau interne ; le switch de la DMZ en est un pour elle seule.",
    reseau: "Une patte de plus sur le pare-feu, un sous-réseau à part, des règles DMZ vers interne fermées par défaut.",
  },
  bastion: {
    risque: "Un compte d'administration volé ne sert à rien sans passer par le bastion, où tout est journalisé.",
    spof: "Il en est un pour l'administration seulement : le trafic des utilisateurs ne passe pas par lui.",
    reseau: "Les accès d'administration (SSH, RDP, web) ne sont plus permis que depuis lui.",
  },
  "wan-double": {
    risque: "La panne ou la coupure d'un accès opérateur n'isole plus le site.",
    spof: "Il lève celui du lien vers Internet ; l'équipement qui porte les deux liens reste à doubler.",
    reseau: "Deux sorties : une bascule ou un partage de charge à régler, et des adresses publiques par opérateur.",
  },
  "lien-double": {
    risque: "Un câble débranché ou un port mort entre le pare-feu et le cœur ne coupe plus tout le site.",
    spof: "Il lève celui du câble ; les deux équipements qu'il relie restent chacun un point unique.",
    reseau: "Les deux liens s'agrègent (LACP) : le trunk et ses VLAN se règlent sur l'agrégat.",
  },
  ids: {
    risque: "Une intrusion ou un poste compromis se voit, au lieu de passer inaperçu.",
    spof: "Aucun : elle écoute une copie du trafic, sa panne ne coupe rien.",
    reseau: "Un port miroir sur le cœur ; aucun VLAN ni route ne change.",
  },
  ips: {
    risque: "Ce qu'elle reconnaît est bloqué avant d'atteindre le cœur, pas seulement signalé.",
    spof: "Elle en crée un : elle est en coupure. Un mode « laisser passer en cas de panne » le limite.",
    reseau: "Transparente : ni VLAN ni route ne change, mais tout le trafic du cœur la traverse.",
  },
  "pare-feu-ha": {
    risque: "La panne d'un pare-feu ne coupe plus ni Internet ni le routage entre VLAN.",
    spof: "Il lève celui du pare-feu : le second reprend, actif / passif.",
    reseau: "Une adresse virtuelle partagée et un lien de synchronisation entre les deux boîtiers.",
  },
  "coeur-double": {
    risque: "La panne d'un cœur ne coupe plus aucun switch d'accès.",
    spof: "Il lève celui du cœur : chaque switch est relié aux deux.",
    reseau: "Des boucles à tenir : empilement, MLAG ou spanning tree, et une passerelle redondante.",
  },
  "annuaire-double": {
    risque: "La panne du serveur d'authentification n'empêche plus personne d'ouvrir une session.",
    spof: "Il lève celui de l'annuaire : il est répliqué.",
    reseau: "Les clients connaissent les deux serveurs ; la réplication a besoin d'un flux ouvert entre eux.",
  },
};

export type Ajout = { genre: GenreAjout; titre: string; raison: string; pourquoi: Pourquoi };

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
    case "bastion":
      return pareFeu !== null && !schema.equipements.some((e) => /bastion/i.test(`${e.nom} ${e.role ?? ""}`));
    case "wan-double": {
      const sortie = sortieDe(schema);
      return sortie !== null && liensDe(schema, sortie.id).filter((l) => estExterieur(equipementDe(schema, voisinDe(l, sortie.id)) as Equipement)).length === 1;
    }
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

/**
 * La place la plus proche de `voulue` où rien n'est posé, en s'écartant vers la droite puis vers le bas. `large` : la
 * place d'une zone autour de l'équipement, pas seulement la sienne.
 */
function placeLibre(schema: Schema, voulue: Point, page: string | undefined, large = false): Point {
  const [dx, dy] = large ? [ECART + 40, ECART - 10] : [ECART - 30, ECART - 50];
  const pris = (p: Point) => schema.equipements.some((e) => e.page === page && Math.abs(e.position.x - p.x) < dx && Math.abs(e.position.y - p.y) < dy);
  for (let tour = 0; tour < 40; tour++) {
    for (const [dx, dy] of [[tour, 0], [-tour, 0], [tour, 1], [-tour, 1]] as const) {
      const p = { x: Math.round(voulue.x + dx * ECART), y: Math.round(voulue.y + dy * ECART) };
      if (!pris(p)) return p;
    }
  }
  return voulue;
}

function prevu(schema: Schema, type: string, nom: string, voulue: Point, modele: Equipement | null, role: string, large = false): Equipement {
  const e = creerEquipement(schema, type, placeLibre(schema, voulue, modele?.page, large));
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

/** La hauteur d'un rang : ce dont le plan descend pour qu'un équipement s'insère entre deux rangs. */
const RANG = 160;

/**
 * Fait de la place sous `seuil` sur une page : tout ce qui est plus bas descend de `dy` (équipements, zones, notes,
 * points de passage des câbles) ; une zone à cheval s'allonge d'autant.
 */
function faireLaPlace(schema: Schema, seuil: number, dy: number, page: string | undefined): void {
  const ici = (x: { page?: string }) => x.page === page;
  const descendre = (p: Point) => {
    if (p.y >= seuil) p.y += dy;
  };
  const sur = new Set(schema.equipements.filter(ici).map((e) => e.id));
  for (const e of schema.equipements.filter(ici)) descendre(e.position);
  for (const g of schema.groupes.filter(ici)) {
    if (g.position.y >= seuil) g.position.y += dy;
    else if (g.position.y + g.taille.hauteur > seuil) g.taille.hauteur += dy;
  }
  for (const n of schema.annotations.filter(ici)) {
    descendre(n.position);
    if (n.vers) descendre(n.vers);
  }
  for (const l of schema.liens) if (sur.has(l.a.equipement)) l.points.forEach(descendre);
  for (const x of schema.relations) if (sur.has(x.de)) x.points.forEach(descendre);
}

const DESSINS: Record<GenreAjout, (schema: Schema) => void> = {
  "pare-feu": (schema) => {
    const [sortie, coeur] = [sortieDe(schema), coeurDe(schema)];
    // Vers l'intérieur : tous les câbles de la sortie qui ne quittent pas le site, celui du cœur d'abord. Aucun ne doit
    // contourner le pare-feu.
    const dedans = sortie
      ? liensDe(schema, sortie.id)
          .filter((l) => !estExterieur(equipementDe(schema, voisinDe(l, sortie.id)) as Equipement))
          .sort((a, b) => Number(voisinDe(b, sortie.id) === coeur?.id) - Number(voisinDe(a, sortie.id) === coeur?.id))
      : [];
    const [premier, ...autres] = dedans;
    const suivant = premier && sortie ? equipementDe(schema, voisinDe(premier, sortie.id)) : undefined;
    if (sortie && premier && suivant) {
      const dessous = dedans.map((l) => (equipementDe(schema, voisinDe(l, sortie.id)) as Equipement).position.y);
      const haut = Math.min(...dessous);
      let place = milieu(sortie.position, suivant.position);
      // Un plan rangé de haut en bas : s'il n'y a pas un rang libre sous la sortie, tout ce qui est dessous descend.
      if (haut > sortie.position.y + 40) {
        // Un rang et demi suffit à loger un équipement ; en dessous, on en ouvre deux.
        const ecart = haut - sortie.position.y;
        const ouvert = ecart < 1.5 * RANG ? 2 * RANG : ecart;
        if (ouvert > ecart) faireLaPlace(schema, sortie.position.y + 40, ouvert - ecart, sortie.page);
        place = { x: sortie.position.x, y: Math.round(sortie.position.y + ouvert / 2) };
      }
      const fw = prevu(schema, "pare-feu", "FW", place, sortie, "Filtrage en tête");
      enCoupure(schema, premier, suivant, fw, "Vers le réseau interne");
      // Les autres câbles vers l'intérieur partent désormais du pare-feu.
      for (const l of autres) rebrancher(schema, l.id, l.a.equipement === sortie.id ? "a" : "b", port(schema, fw));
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
    const sw = prevu(schema, "switch", "SW-DMZ", { x: fw.position.x + 2 * ECART, y: fw.position.y }, fw, "Serveurs joignables d'Internet", true);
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
  bastion: (schema) => {
    const [fw, coeur] = [pareFeuDe(schema) as Equipement, coeurDe(schema)];
    const bastion = prevu(schema, "serveur", "Bastion", { x: fw.position.x - 2 * ECART, y: fw.position.y }, fw, "Bastion d'administration");
    cabler(schema, fw, bastion, "Patte d'administration du pare-feu");
    if (coeur) relier(schema, { genre: "administration", de: bastion.id, vers: coeur.id, statut: "prevu", nom: "Administration par le bastion" });
  },
  "wan-double": (schema) => {
    const sortie = sortieDe(schema) as Equipement;
    const acces = equipementDe(schema, liensDe(schema, sortie.id).map((l) => voisinDe(l, sortie.id)).find((id) => estExterieur(equipementDe(schema, id) as Equipement)) as string) as Equipement;
    const second = prevu(schema, acces.type, "Second accès WAN", { x: acces.position.x + ECART, y: acces.position.y }, acces, "Second opérateur");
    cabler(schema, second, sortie, "Second lien WAN, par un autre opérateur");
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

/** Ce qu'un dessin a fait au schéma : ce qui est nouveau, par ajout, et les câbles existants qu'il a rebranchés. */
type Suivi = { nouveaux: Map<string, GenreAjout>; rebranches: Set<string> };

const boutsDe = (l: Lien) => `${l.a.equipement}/${l.a.interface}|${l.b.equipement}/${l.b.interface}`;
const idsDe = (schema: Schema) => [...schema.equipements, ...schema.liens, ...schema.groupes, ...schema.relations, ...schema.vlans].map((x) => x.id);

/** Dessine les ajouts possibles parmi `genres`, dans l'ordre, sur ce schéma ; rend ceux qui ont été dessinés. */
function dessiner(schema: Schema, genres: readonly GenreAjout[], suivi?: Suivi): GenreAjout[] {
  const faits: GenreAjout[] = [];
  for (const genre of ORDRE) {
    if (!genres.includes(genre) || !utile(schema, genre)) continue;
    // La prévention en coupure remplace la sonde : jamais les deux.
    if (genre === "ids" && genres.includes("ips")) continue;
    const connus = new Set(idsDe(schema));
    const bouts = new Map(schema.liens.map((l) => [l.id, boutsDe(l)]));
    DESSINS[genre](schema);
    faits.push(genre);
    if (!suivi) continue;
    for (const id of idsDe(schema)) if (!connus.has(id)) suivi.nouveaux.set(id, genre);
    for (const l of schema.liens) if (bouts.has(l.id) && bouts.get(l.id) !== boutsDe(l) && !suivi.nouveaux.has(l.id)) suivi.rebranches.add(l.id);
  }
  return faits;
}

const copieDe = (schema: Schema): Schema => lireSchema(ecrireSchema(schema)).schema;

/** Les ajouts d'un niveau pour ce schéma, par les règles de l'application : seuls ceux qui lui manquent. */
export function ajoutsParRegles(schema: Schema, niveau: NiveauDeSecurite, sauf: readonly string[] = []): Ajout[] {
  return dessiner(copieDe(schema), PAR_NIVEAU[niveau].filter((g) => !sauf.includes(g))).map((genre) => ({ genre, ...TEXTES[genre], pourquoi: POURQUOI[genre] }));
}

/** Ce que l'assistant a rendu pour un niveau : des genres de la liste, chacun avec sa raison. */
export type AjoutPropose = { genre: string; raison: string };

const RAISON_MAX = 240;

/**
 * La liste de l'assistant, vérifiée : seuls les genres connus et utiles à ce schéma restent, une fois chacun, dans
 * l'ordre où ils se dessinent ; sa raison est gardée (bornée), sinon celle de l'application.
 */
export function ajoutsVerifies(schema: Schema, proposes: readonly AjoutPropose[], sauf: readonly string[] = []): Ajout[] {
  const raisons = new Map<GenreAjout, string>();
  for (const p of proposes) {
    const genre = ORDRE.find((g) => g === p.genre);
    if (genre && !sauf.includes(genre) && !raisons.has(genre)) raisons.set(genre, p.raison.trim().slice(0, RAISON_MAX));
  }
  return dessiner(copieDe(schema), [...raisons.keys()]).map((genre) => ({
    genre,
    titre: TEXTES[genre].titre,
    raison: raisons.get(genre) || TEXTES[genre].raison,
    pourquoi: POURQUOI[genre],
  }));
}

// --- La prévisualisation sur le plan (51C) ----------------------------------------------------------------------------

/** Comment un élément du calque se montre : ajouté (pointillés verts) ou câble existant rebranché (pointillés gris). */
export type MarqueApercu = "ajout" | "rebranche";

/** Une carte du volet : l'ajout, son numéro sur le plan s'il s'y dessine, et les ajouts qui s'appliquent avec lui. */
export type CarteAjout = Ajout & {
  /** Le numéro posé sur le plan ; rien : l'ajout ne s'y dessine pas (un VLAN). */
  numero?: number;
  /** L'équipement (ou la zone) qui porte le numéro. */
  ancre?: string;
  /** Les ajouts dont celui-ci a besoin et qui manquent encore : ils s'appliquent avec lui. */
  avec: GenreAjout[];
};

export type Apercu = {
  /** Le schéma tel qu'il serait, tous les ajouts dessinés : c'est lui que le plan montre, sans que rien soit écrit. */
  schema: Schema;
  marques: Map<string, MarqueApercu>;
  cartes: CarteAjout[];
  /** Le plan a dû descendre pour faire place à un ajout. */
  descendu: boolean;
};

/** Ce dont un ajout a besoin pour se dessiner, s'il n'est pas déjà sur le schéma. */
const REQUIERT: Partial<Record<GenreAjout, GenreAjout>> = { dmz: "pare-feu", bastion: "pare-feu", "lien-double": "pare-feu", "pare-feu-ha": "pare-feu" };

/** Le calque de prévisualisation : les ajouts dessinés sur une copie, et ce qui les distingue du schéma. */
export function apercuDe(schema: Schema, ajouts: readonly Ajout[]): Apercu {
  const copie = copieDe(schema);
  // La copie relue n'a pas d'identifiant de moins : c'est le même schéma, que le plan montre à la place de l'autre.
  const suivi: Suivi = { nouveaux: new Map(), rebranches: new Set() };
  const avant = new Map(schema.equipements.map((e) => [e.id, e.position.y]));
  const faits = dessiner(copie, ajouts.map((a) => a.genre), suivi);
  const marques = new Map<string, MarqueApercu>();
  for (const id of suivi.nouveaux.keys()) marques.set(id, "ajout");
  for (const id of suivi.rebranches) marques.set(id, "rebranche");
  let numero = 0;
  const cartes = ajouts
    .filter((a) => faits.includes(a.genre))
    .map((a): CarteAjout => {
      const siens = [...suivi.nouveaux].filter(([, g]) => g === a.genre).map(([id]) => id);
      const ancre = copie.equipements.find((e) => siens.includes(e.id))?.id ?? copie.liens.find((l) => siens.includes(l.id))?.id;
      const requis = REQUIERT[a.genre];
      const avec = requis && faits.includes(requis) ? [requis] : [];
      return ancre ? { ...a, numero: ++numero, ancre, avec } : { ...a, avec };
    });
  const descendu = copie.equipements.some((e) => avant.has(e.id) && avant.get(e.id) !== e.position.y);
  return { schema: copie, marques, cartes, descendu };
}

/** Écrit des ajouts sur le schéma lui-même, ceux dont ils ont besoin compris ; rend ceux qui ont été dessinés. */
export function appliquerAjouts(schema: Schema, genres: readonly GenreAjout[]): GenreAjout[] {
  const voulus = new Set<GenreAjout>(genres);
  for (const g of genres) if (REQUIERT[g]) voulus.add(REQUIERT[g] as GenreAjout);
  return dessiner(schema, [...voulus]);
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
  copie.id = "";
  copie.titre = `${schema.titre || "Schéma"} · ${nomDuNiveau(niveau)}`;
  return { schema: copie, equipements: copie.equipements.length - equipements, liens: copie.liens.length - liens };
}

/** Ce que l'assistant doit savoir de la liste : les genres permis, en clair. */
export const GENRES_PERMIS: { genre: GenreAjout; titre: string }[] = ORDRE.map((genre) => ({ genre, titre: TEXTES[genre].titre }));
