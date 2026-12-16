// « Sécuriser ce schéma » (rangées 49C, 51C et 55) : trois profils, chacun une liste d'ajouts expliqués. La liste vient
// des règles ci-dessous, ou de l'assistant quand il est là. Dans les deux cas elle se dit en opérations sans coordonnées
// (voir intention.ts) : c'est l'application qui les vérifie, place les équipements et les relie. Les ajouts se montrent
// d'abord sur le plan, en prévisualisation : rien n'est écrit avant « Appliquer ». Tout ce qui est ajouté est « prévu »,
// sans adresse : un schéma de principe.

import { definition } from "./catalogue";
import { ecrireSchema, lireSchema } from "./format";
import { type Chantier, estExterieur, estUnRefus, executer, jumeauxDe, liensDe, type Operation, type OperationProposee, OPERATIONS_MAX, titreDeLOperation, verifier, voisinDe } from "./intention";
import type { Equipement, Lien, Point, Schema } from "./modele";
import { equipementDe } from "./modele";
import { reorganiser } from "./reorganiser";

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

/** Les douze ajouts que les règles connaissent. L'assistant peut en proposer d'autres, dans les six opérations (55A). */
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

/**
 * L'ordre où les ajouts se dessinent : chacun s'appuie sur les précédents. Ce qui se met en coupure vient d'abord (le
 * pare-feu, la prévention, la paire), puis ce qui se pose de côté : une zone ou un bastion se relient ainsi aux deux
 * pare-feu, et rien ne contourne la prévention.
 */
const ORDRE: GenreAjout[] = ["pare-feu", "ips", "pare-feu-ha", "vlan-invites", "vlan-gestion", "dmz", "bastion", "lien-double", "annuaire-double", "ids", "wan-double", "coeur-double"];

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

/**
 * Un ajout proposé. `cle` le désigne : son genre quand c'est un des douze, sinon un nom tiré de l'opération. `libre` :
 * proposé par l'assistant hors des douze, donc jamais gardé d'office (55A, L1).
 */
export type Ajout = { cle: string; genre: GenreAjout | null; titre: string; raison: string; pourquoi: Pourquoi | null; libre: boolean; proposee?: OperationProposee };
/** Ce que l'application n'a pas retenu d'une intention, et pourquoi (55C, R1). */
export type NonRetenu = { titre: string; raison: string };

// --- Lire le schéma ---------------------------------------------------------------------------------------------------

const estReseau = (e: Equipement) => definition(e.type).categorie === "reseau";
const COEURS = new Set(["switch-coeur", "switch-distribution", "switch"]);
const SORTIES = new Set(["routeur", "cpe", "modem", "sd-wan", "cato-socket"]);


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

// --- Dire quoi ajouter : les douze ajouts, en opérations --------------------------------------------------------------

/** Un équipement et ceux qui le doublent : une patte de plus se relie à toute la paire. */
const avecSesDoubles = (schema: Schema, e: Equipement): string[] => [e.id, ...jumeauxDe(schema, e.id).map((j) => j.id)];

/**
 * Ce que chaque ajout demande au schéma tel qu'il est : des opérations sans aucune coordonnée, les mêmes que celles que
 * l'assistant peut écrire. C'est intention.ts qui les place.
 */
const OPERATIONS_DE: Record<GenreAjout, (schema: Schema) => Operation[]> = {
  "pare-feu": (schema) => {
    const [sortie, coeur] = [sortieDe(schema), coeurDe(schema)];
    // Vers l'intérieur : le câble de la sortie qui ne quitte pas le site, celui du cœur d'abord.
    const dedans = sortie
      ? liensDe(schema, sortie.id)
          .filter((l) => !estExterieur(equipementDe(schema, voisinDe(l, sortie.id)) as Equipement))
          .sort((a, b) => Number(voisinDe(b, sortie.id) === coeur?.id) - Number(voisinDe(a, sortie.id) === coeur?.id))
      : [];
    const suivant = sortie && dedans[0] ? equipementDe(schema, voisinDe(dedans[0], sortie.id)) : undefined;
    if (sortie && suivant) {
      return [{ op: "inserer", type: "pare-feu", nom: "FW", role: "Filtrage en tête", entre: [sortie.id, suivant.id], amont: sortie.id, description: "Vers le réseau interne", sansContournement: true }];
    }
    const pres = (sortie ?? coeur) as Equipement;
    return [{ op: "ajouter", type: "pare-feu", nom: "FW", role: "Filtrage en tête", relieA: [pres.id], description: "Vers le réseau interne", indice: { genre: "dessus" } }];
  },
  "vlan-invites": () => [{ op: "vlan", nom: "Invités", description: "Isolé du réseau interne : Internet seulement.", numero: 90 }],
  "vlan-gestion": () => [{ op: "vlan", nom: "Gestion", description: "Administration des équipements, à part du trafic des utilisateurs.", numero: 99 }],
  dmz: (schema) => [
    { op: "zone", nom: "DMZ", derriere: (pareFeuDe(schema) as Equipement).id, membres: [{ type: "switch", nom: "SW-DMZ", role: "Serveurs joignables d'Internet" }], description: "Patte DMZ du pare-feu" },
  ],
  bastion: (schema) => {
    const [fw, coeur] = [pareFeuDe(schema) as Equipement, coeurDe(schema)];
    return [
      {
        op: "ajouter",
        type: "serveur",
        nom: "Bastion",
        role: "Bastion d'administration",
        relieA: avecSesDoubles(schema, fw),
        description: "Patte d'administration du pare-feu",
        indice: { genre: "cote", sens: -1, pas: 2 },
        ...(coeur ? { relations: [{ genre: "administration" as const, vers: coeur.id, nom: "Administration par le bastion" }] } : {}),
      },
    ];
  },
  "wan-double": (schema) => {
    const sortie = sortieDe(schema) as Equipement;
    const acces = liensDe(schema, sortie.id).map((l) => voisinDe(l, sortie.id)).find((id) => estExterieur(equipementDe(schema, id) as Equipement)) as string;
    return [{ op: "doubler-lien", entre: [acces, sortie.id], nom: "Second accès WAN", role: "Second opérateur", description: "Second lien WAN, par un autre opérateur" }];
  },
  "lien-double": (schema) => [
    { op: "doubler-lien", entre: [(pareFeuDe(schema) as Equipement).id, (coeurDe(schema) as Equipement).id], nom: "", role: "", description: "Second lien, à agréger au premier (LACP)" },
  ],
  ids: (schema) => [
    {
      op: "ajouter",
      type: "equipement-reseau",
      nom: "IDS",
      role: "Détection d'intrusion (IDS)",
      relieA: [(coeurDe(schema) as Equipement).id],
      description: "Port miroir : copie du trafic",
      indice: { genre: "cote", sens: -1, pas: 1 },
    },
  ],
  ips: (schema) => {
    const [coeur, fw] = [coeurDe(schema) as Equipement, pareFeuDe(schema)];
    const role = "Prévention d'intrusion (IPS), en coupure";
    if (fw && liensDe(schema, fw.id).some((l) => voisinDe(l, fw.id) === coeur.id)) {
      return [{ op: "inserer", type: "equipement-reseau", nom: "IPS", role, entre: [fw.id, coeur.id], amont: fw.id, description: "Trafic filtré vers le cœur", sansContournement: true }];
    }
    return [{ op: "ajouter", type: "equipement-reseau", nom: "IPS", role, relieA: [coeur.id], description: "En coupure devant le cœur", indice: { genre: "cote", sens: -1, pas: 1 } }];
  },
  "pare-feu-ha": (schema) => {
    const fw = pareFeuDe(schema) as Equipement;
    return [{ op: "doubler", quoi: fw.id, nom: `${fw.nom}-2`, role: "Second pare-feu, haute disponibilité", mode: "Actif / passif", paire: true }];
  },
  "annuaire-double": (schema) => {
    const premier = annuaireSeul(schema) as Equipement;
    const clients = [...new Set(schema.relations.filter((r) => r.genre === "authentification" && r.vers === premier.id).map((r) => r.de))];
    const voisin = liensDe(schema, premier.id).map((l) => voisinDe(l, premier.id))[0];
    return [
      {
        op: "doubler",
        quoi: premier.id,
        nom: `${premier.nom}-2`,
        role: "Second serveur d'authentification",
        mode: "Annuaire répliqué",
        voisins: voisin ? [voisin] : [],
        relations: clients.map((de) => ({ genre: "authentification" as const, de })),
        paire: true,
      },
    ];
  },
  "coeur-double": (schema) => {
    const coeur = coeurDe(schema) as Equipement;
    const voisins = [...new Set(liensDe(schema, coeur.id).map((l) => voisinDe(l, coeur.id)))]
      .map((id) => equipementDe(schema, id) as Equipement)
      .filter((e) => estReseau(e) && !/\bids\b/i.test(e.nom));
    return [{ op: "doubler", quoi: coeur.id, nom: `${coeur.nom}-2`, role: "Second cœur", mode: "Cœurs redondants", voisins: voisins.map((e) => e.id), entreEux: "Lien entre les deux cœurs", paire: true }];
  },
};

/** Auquel des douze ajouts une opération de l'assistant revient, si elle revient à l'un d'eux. */
function genreDe(schema: Schema, o: Operation): GenreAjout | null {
  const dit = "nom" in o ? `${o.nom} ${"role" in o ? o.role : ""}` : "";
  switch (o.op) {
    case "ajouter":
    case "inserer":
      if (o.type === "pare-feu") return "pare-feu";
      if (/\bips\b/i.test(dit)) return "ips";
      if (/\bids\b/i.test(dit)) return "ids";
      return o.op === "ajouter" && /bastion/i.test(dit) ? "bastion" : null;
    case "zone":
      return /dmz/i.test(o.nom) ? "dmz" : null;
    case "vlan":
      return /invit|guest|visiteur/i.test(o.nom) ? "vlan-invites" : /gestion|admin|management|mgmt/i.test(o.nom) ? "vlan-gestion" : null;
    case "doubler": {
      const original = equipementDe(schema, o.quoi) as Equipement;
      if (original.type === "pare-feu") return "pare-feu-ha";
      if (original.id === coeurDe(schema)?.id) return "coeur-double";
      return original.id === annuaireSeul(schema)?.id ? "annuaire-double" : null;
    }
    case "doubler-lien": {
      const [a, b] = o.entre.map((id) => equipementDe(schema, id) as Equipement) as [Equipement, Equipement];
      if (estExterieur(a) !== estExterieur(b)) return "wan-double";
      return [pareFeuDe(schema)?.id, coeurDe(schema)?.id].every((id) => id === a.id || id === b.id) ? "lien-double" : null;
    }
    case "relier":
      return null;
  }
}

/** Ce dont un ajout a besoin pour se dessiner, s'il n'est pas déjà sur le schéma. */
const REQUIERT: Partial<Record<GenreAjout, GenreAjout>> = { dmz: "pare-feu", bastion: "pare-feu", "lien-double": "pare-feu", "pare-feu-ha": "pare-feu" };

// --- Proposer, vérifier, dessiner -------------------------------------------------------------------------------------

/** Ce qu'on demande de dessiner : un des douze ajouts, ou une opération de l'assistant. */
type Demande = { genre: GenreAjout | null; proposee?: OperationProposee };
type Fait = { cle: string; genre: GenreAjout | null; proposee?: OperationProposee };
/** Ce qu'un dessin a fait au schéma : ce qui est nouveau, par ajout, et les câbles existants qu'il a rebranchés. */
type Suivi = { nouveaux: Map<string, string>; rebranches: Set<string> };

const boutsDe = (l: Lien) => `${l.a.equipement}/${l.a.interface}|${l.b.equipement}/${l.b.interface}`;
const idsDe = (schema: Schema) => [...schema.equipements, ...schema.liens, ...schema.groupes, ...schema.relations, ...schema.vlans].map((x) => x.id);
const RAISON_MAX = 240;
const propre = (texte: unknown, max: number) => (typeof texte === "string" ? texte.replace(/\s+/g, " ").trim().slice(0, max) : "");
const cleLibre = (p: OperationProposee) => `libre:${propre(p.op, 12)}:${(propre(p.nom, 40) || propre(p.quoi, 40) || (p.entre ?? []).map((n) => propre(n, 40)).join("+")).toLowerCase()}`;

/**
 * Dessine sur ce schéma ce qui peut l'être parmi `demandes` : les douze ajouts dans leur ordre, les opérations de
 * l'assistant dans le sien. Rend ce qui a été dessiné, et ce qui a été refusé avec sa raison. `sauf` : les clés de ce
 * qu'on ne veut pas ; ce qui en dépendait n'est alors pas dessiné non plus.
 */
function dessiner(schema: Schema, demandes: readonly Demande[], sauf: readonly string[] = [], suivi?: Suivi): { faits: Fait[]; refus: NonRetenu[] } {
  const chantier: Chantier = { nouveaux: new Set() };
  const [faits, refus]: [Fait[], NonRetenu[]] = [[], []];
  const ordonnees = demandes.some((d) => d.proposee) ? demandes : ORDRE.flatMap((g) => demandes.filter((d) => d.genre === g));
  for (const d of ordonnees) {
    let [genre, operations]: [GenreAjout | null, Operation[]] = [d.genre, []];
    if (d.proposee) {
      const refuser = (raison: string) => refus.push({ titre: titreDeLOperation(d.proposee as OperationProposee), raison });
      const o = verifier(schema, d.proposee);
      if (estUnRefus(o)) {
        refuser(o.refus);
        continue;
      }
      genre = genreDe(schema, o);
      if (genre && !utile(schema, genre)) {
        const requis = REQUIERT[genre];
        refuser(requis && !pareFeuDe(schema) ? "Il lui faut d'abord un pare-feu." : "Le schéma l'a déjà.");
        continue;
      }
      if (o.op === "vlan" && genre) o.numero = genre === "vlan-invites" ? 90 : 99;
      operations = [o];
    } else if (!genre || !utile(schema, genre) || (genre === "ids" && demandes.some((x) => x.genre === "ips"))) {
      // La prévention en coupure remplace la sonde : jamais les deux.
      continue;
    }
    const cle = genre ?? cleLibre(d.proposee as OperationProposee);
    if (faits.some((f) => f.cle === cle)) {
      refus.push({ titre: titreDeLOperation(d.proposee as OperationProposee), raison: "Proposé deux fois." });
      continue;
    }
    if (sauf.includes(cle)) continue;
    if (!d.proposee) operations = OPERATIONS_DE[genre as GenreAjout](schema);
    const connus = new Set(idsDe(schema));
    const bouts = new Map(schema.liens.map((l) => [l.id, boutsDe(l)]));
    for (const o of operations) executer(schema, o, chantier);
    faits.push({ cle, genre, ...(d.proposee ? { proposee: d.proposee } : {}) });
    if (!suivi) continue;
    for (const id of idsDe(schema)) if (!connus.has(id)) suivi.nouveaux.set(id, cle);
    for (const l of schema.liens) if (bouts.has(l.id) && bouts.get(l.id) !== boutsDe(l) && !suivi.nouveaux.has(l.id)) suivi.rebranches.add(l.id);
  }
  return { faits, refus };
}

const copieDe = (schema: Schema): Schema => lireSchema(ecrireSchema(schema)).schema;

const ajoutDe = (f: Fait): Ajout => ({
  cle: f.cle,
  genre: f.genre,
  titre: f.genre ? TEXTES[f.genre].titre : titreDeLOperation(f.proposee as OperationProposee),
  raison: propre(f.proposee?.raison, RAISON_MAX) || (f.genre ? TEXTES[f.genre].raison : ""),
  pourquoi: f.genre ? POURQUOI[f.genre] : null,
  libre: f.genre === null,
  ...(f.proposee ? { proposee: f.proposee } : {}),
});

/** Ceux des douze ajouts qui manquent à ce schéma, parmi `genres` : par les règles de l'application. */
export function ajoutsChoisis(schema: Schema, genres: readonly GenreAjout[], sauf: readonly string[] = []): Ajout[] {
  return dessiner(copieDe(schema), genres.map((genre) => ({ genre })), sauf).faits.map(ajoutDe);
}

/** Les ajouts d'un niveau pour ce schéma, par les règles de l'application : seuls ceux qui lui manquent. */
export function ajoutsParRegles(schema: Schema, niveau: NiveauDeSecurite, sauf: readonly string[] = []): Ajout[] {
  return ajoutsChoisis(schema, PAR_NIVEAU[niveau], sauf);
}

/**
 * L'intention de l'assistant pour un niveau, vérifiée contre le schéma : ce qui se dessine devient un ajout, ce qui ne
 * tient pas est rendu à part, avec sa raison. Au-delà de douze opérations, la suite n'est pas lue.
 */
export function ajoutsDeLAssistant(schema: Schema, proposees: readonly OperationProposee[], sauf: readonly string[] = []): { ajouts: Ajout[]; nonRetenus: NonRetenu[] } {
  const lues = proposees.slice(0, OPERATIONS_MAX);
  const { faits, refus } = dessiner(copieDe(schema), lues.map((proposee) => ({ genre: null, proposee })), sauf);
  const deTrop = proposees.length - lues.length;
  if (deTrop > 0) refus.push({ titre: `${deTrop} opération${deTrop > 1 ? "s" : ""} de plus`, raison: `Au-delà de ${OPERATIONS_MAX}, elles ne sont pas lues.` });
  return { ajouts: faits.map(ajoutDe), nonRetenus: refus };
}

// --- La prévisualisation sur le plan (51C, 55) ------------------------------------------------------------------------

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
  /** Les équipements qui étaient là et qui changent de place, avec leur ancienne place (55B, M1). */
  deplaces: Map<string, Point>;
};

/** Ce qu'on fait de plus que dessiner : ranger toute la page, seulement si c'est demandé (55B, P1). */
export type FaconDAppliquer = { ranger?: boolean; page?: string | undefined };

/** Range toute une page comme le ferait « Réorganiser », les places seulement. */
function rangerLaPage(schema: Schema, page: string | undefined): void {
  const rangee = reorganiser(schema, page);
  if (!rangee) return;
  for (const e of schema.equipements) {
    const place = rangee.places.get(e.id);
    if (place && !e.verrou) e.position = { x: place.x, y: place.y };
  }
}

const demandesDe = (ajouts: readonly Ajout[]): Demande[] => ajouts.map((a) => ({ genre: a.proposee ? null : a.genre, ...(a.proposee ? { proposee: a.proposee } : {}) }));

/** Le calque de prévisualisation : les ajouts dessinés sur une copie, et ce qui les distingue du schéma. */
export function apercuDe(schema: Schema, ajouts: readonly Ajout[], facon: FaconDAppliquer = {}): Apercu {
  const copie = copieDe(schema);
  // La copie relue n'a pas d'identifiant de moins : c'est le même schéma, que le plan montre à la place de l'autre.
  const suivi: Suivi = { nouveaux: new Map(), rebranches: new Set() };
  const avant = new Map(schema.equipements.map((e) => [e.id, { x: e.position.x, y: e.position.y }]));
  const { faits } = dessiner(copie, demandesDe(ajouts), [], suivi);
  const descendu = copie.equipements.some((e) => avant.has(e.id) && avant.get(e.id)?.y !== e.position.y);
  if (facon.ranger) rangerLaPage(copie, facon.page);
  const marques = new Map<string, MarqueApercu>();
  for (const id of suivi.nouveaux.keys()) marques.set(id, "ajout");
  for (const id of suivi.rebranches) marques.set(id, "rebranche");
  let numero = 0;
  const cartes = faits.flatMap((f): CarteAjout[] => {
    const a = ajouts.find((x) => x.cle === f.cle);
    if (!a) return [];
    const siens = [...suivi.nouveaux].filter(([, cle]) => cle === f.cle).map(([id]) => id);
    const ancre = copie.equipements.find((e) => siens.includes(e.id))?.id ?? copie.liens.find((l) => siens.includes(l.id))?.id;
    const requis = a.genre && !a.proposee ? REQUIERT[a.genre] : undefined;
    const avec = requis && faits.some((x) => x.cle === requis) ? [requis] : [];
    return [ancre ? { ...a, numero: ++numero, ancre, avec } : { ...a, avec }];
  });
  const deplaces = new Map<string, Point>();
  for (const e of copie.equipements) {
    const ancienne = avant.get(e.id);
    if (ancienne && (Math.abs(ancienne.x - e.position.x) > 1 || Math.abs(ancienne.y - e.position.y) > 1)) deplaces.set(e.id, ancienne);
  }
  return { schema: copie, marques, cartes, descendu, deplaces };
}

/**
 * Écrit des ajouts sur le schéma lui-même ; un des douze, donné par son seul genre, emmène celui dont il a besoin. Rend
 * les clés de ceux qui ont été dessinés.
 */
export function appliquerAjouts(schema: Schema, quoi: readonly (GenreAjout | Ajout)[], facon: FaconDAppliquer = {}): string[] {
  const ajouts = quoi.filter((x): x is Ajout => typeof x !== "string");
  const voulus = new Set<GenreAjout>(quoi.filter((x): x is GenreAjout => typeof x === "string"));
  for (const g of [...voulus]) if (REQUIERT[g]) voulus.add(REQUIERT[g] as GenreAjout);
  const { faits } = dessiner(schema, [...demandesDe(ajouts), ...[...voulus].map((genre) => ({ genre }))]);
  if (facon.ranger) rangerLaPage(schema, facon.page);
  return faits.map((f) => f.cle);
}

export type CopieSecurisee = { schema: Schema; equipements: number; liens: number };

/**
 * La copie sécurisée : le schéma tel qu'il est, plus les ajouts, tous « prévus ». L'original n'est pas touché ; la copie
 * n'a pas d'identifiant, c'est un nouveau schéma.
 */
export function copieSecurisee(schema: Schema, niveau: NiveauDeSecurite, ajouts: readonly Ajout[]): CopieSecurisee {
  const copie = copieDe(schema);
  const [equipements, liens] = [copie.equipements.length, copie.liens.length];
  dessiner(copie, demandesDe(ajouts));
  copie.id = "";
  copie.titre = `${schema.titre || "Schéma"} · ${nomDuNiveau(niveau)}`;
  return { schema: copie, equipements: copie.equipements.length - equipements, liens: copie.liens.length - liens };
}
