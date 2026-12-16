// Modèle métier des schémas réseau (D39, format 2). Il ne dépend d'aucun
// dessin : le canevas et l'aperçu le lisent, ils ne le définissent pas.
//
// Un schéma est rangé dans `schemas/<id>.json` du coffre ; une fiche n'en
// garde qu'une référence. Les objets ont des identifiants internes stables
// (« d_… », « i_… »…), indépendants des noms affichés : renommer un
// équipement ou une interface ne casse aucun lien.

export const FORMAT = 2;
/**
 * Format d'un schéma à plusieurs pages (30A). Seul un schéma qui a au moins deux pages s'écrit ainsi : une
 * version qui ne connaît pas les pages le refuse, au lieu de le relire en une seule page et d'en perdre le
 * rangement. Un schéma d'une page reste au format 2, octet pour octet.
 */
export const FORMAT_PAGES = 3;
/**
 * Format d'un schéma dont un équipement est sur plusieurs pages (52F). Seul un tel schéma s'écrit ainsi : une version
 * qui ne connaît pas ces présences le refuse, au lieu de le relire avec des pages vidées et de les perdre.
 */
export const FORMAT_PRESENCES = 4;
export type NumeroFormat = typeof FORMAT | typeof FORMAT_PAGES | typeof FORMAT_PRESENCES;

export type Point = { x: number; y: number };

/** Statut documenté d'un équipement (rien n'est supervisé). */
export type Statut = "prevu" | "actif" | "maintenance" | "hors-service";
export const STATUTS: { valeur: Statut; nom: string }[] = [
  { valeur: "prevu", nom: "Prévu" },
  { valeur: "actif", nom: "Actif" },
  { valeur: "maintenance", nom: "En maintenance" },
  { valeur: "hors-service", nom: "Hors service" },
];

/** Statut documenté d'un lien ou d'une relation. */
export type StatutLien = "prevu" | "actif" | "indisponible";
export const STATUTS_LIEN: { valeur: StatutLien; nom: string }[] = [
  { valeur: "prevu", nom: "Prévu" },
  { valeur: "actif", nom: "Actif" },
  { valeur: "indisponible", nom: "Indisponible" },
];

// --- Interfaces ---------------------------------------------------------------

/** Nature physique d'une interface (support du port). */
export type GenreInterface =
  | "cuivre"
  | "fibre"
  | "radio"
  | "virtuel"
  | "console"
  | "stockage"
  | "usb"
  | "autre";
export const GENRES_INTERFACE: { valeur: GenreInterface; nom: string }[] = [
  { valeur: "cuivre", nom: "Cuivre (RJ45)" },
  { valeur: "fibre", nom: "Fibre / logement optique" },
  { valeur: "radio", nom: "Radio (Wi-Fi, cellulaire)" },
  { valeur: "virtuel", nom: "Virtuelle" },
  { valeur: "console", nom: "Console" },
  { valeur: "stockage", nom: "Stockage (Fibre Channel, SAS)" },
  { valeur: "usb", nom: "USB" },
  { valeur: "autre", nom: "Autre" },
];

/** Place de l'interface dans l'équipement. */
export type NatureInterface = "physique" | "sous-interface" | "vlan" | "virtuelle" | "boucle";
export const NATURES_INTERFACE: { valeur: NatureInterface; nom: string }[] = [
  { valeur: "physique", nom: "Physique" },
  { valeur: "sous-interface", nom: "Sous-interface" },
  { valeur: "vlan", nom: "Interface VLAN (SVI)" },
  { valeur: "virtuelle", nom: "Virtuelle" },
  { valeur: "boucle", nom: "Bouclage (loopback)" },
];

export type RoleInterface = "acces" | "uplink" | "gestion" | "wan" | "lan" | "stockage" | "console";
export const ROLES_INTERFACE: { valeur: RoleInterface; nom: string }[] = [
  { valeur: "acces", nom: "Accès" },
  { valeur: "uplink", nom: "Uplink" },
  { valeur: "gestion", nom: "Gestion" },
  { valeur: "wan", nom: "WAN" },
  { valeur: "lan", nom: "LAN" },
  { valeur: "stockage", nom: "Stockage" },
  { valeur: "console", nom: "Console" },
];

/** Adresse IP (v4 ou v6, reconnue à son écriture) et longueur de préfixe. */
export type Adresse = { adresse: string; prefixe?: number };

export type ModeVlan = "acces" | "trunk" | "hybride";
/**
 * Configuration VLAN d'une extrémité (une interface ou un agrégat). Les
 * listes s'écrivent comme on les lit : « 10,20,30-40 ».
 */
export type ConfigVlan = {
  mode: ModeVlan;
  /** VLAN non tagué d'un port d'accès (ou d'un port hybride). */
  acces?: number;
  /** VLAN natif d'un trunk. */
  natif?: number;
  /** VLAN tagués autorisés. */
  tagues?: string;
  voix?: number;
  pvid?: number;
};

export type Poe = { fournit?: boolean; recoit?: boolean; norme?: string; puissanceW?: number };

export type Interface = {
  id: string;
  nom: string;
  /** Membre de stack (1, 2…) ; absent pour un équipement seul. */
  membre?: number;
  module?: string;
  numero?: number;
  /**
   * Clé de génération (« 1:0:5 » : membre, groupe de ports, numéro) d'une
   * interface créée d'après un profil ; sert à la régénération. Absente pour
   * une interface ajoutée à la main.
   */
  origine?: string;
  /** Nom tiré du motif du profil (il suit le motif) ; faux une fois renommé à la main. */
  nomAuto?: boolean;
  genre: GenreInterface;
  nature: NatureInterface;
  connecteur?: string;
  /** Vitesse nominale, en Mbit/s. */
  vitesse?: number;
  role?: RoleInterface;
  /** Interface parente (sous-interface, interface VLAN). */
  parent?: string;
  admin: "actif" | "desactive";
  /** État documenté (pas mesuré). */
  oper?: "up" | "down" | "inconnu";
  description?: string;
  macs: string[];
  adresses: Adresse[];
  vlan?: ConfigVlan;
  poe?: Poe;
  /**
   * Exception explicite : accepte plusieurs câbles (concentrateur, bus,
   * nuage opérateur). Une interface physique point à point n'en prend qu'un.
   */
  multiConnexion?: boolean;
};

// --- Modèles matériels et membres ------------------------------------------------

/**
 * Un groupe de ports d'un profil : `motif` donne le nom affiché, avec
 * `{m}` pour le membre et `{p}` pour le numéro (« {m}/{p}», « Gi{m}/0/{p} »,
 * « LAN{p} », « vmnic{p} »).
 */
export type GroupePorts = {
  nom: string;
  motif: string;
  nombre: number;
  premier: number;
  genre: GenreInterface;
  connecteur?: string;
  vitesse?: number;
  role?: RoleInterface;
  poe?: boolean;
};

/** Caractéristiques communes, partagées par plusieurs équipements. */
export type ModeleMateriel = {
  id: string;
  /** Type d'équipement du catalogue (« switch »…). */
  type: string;
  fabricant?: string;
  reference: string;
  description?: string;
  groupes: GroupePorts[];
};

/** Membre d'un stack, ou l'équipement lui-même (membre 1). */
export type Membre = {
  numero: number;
  nom?: string;
  /** Modèle matériel du membre ; sinon, ses propres groupes de ports. */
  modele?: string;
  groupes?: GroupePorts[];
  serie?: string;
};

// --- Équipements -----------------------------------------------------------------

export type Valeur = string | number | boolean;

/** Taille d'un équipement sur le plan (37C) : trois tailles fixes, la normale par défaut. */
export type TailleEquipement = "petit" | "grand";
export const TAILLES_EQUIPEMENT: { valeur: TailleEquipement | "normal"; nom: string; pixels: number }[] = [
  { valeur: "petit", nom: "Petit", pixels: 24 },
  { valeur: "normal", nom: "Normal", pixels: 38 },
  { valeur: "grand", nom: "Grand", pixels: 52 },
];

/** Ce qui compte le plus (50A) : absente, la criticité se déduit du type. */
export type Criticite = "normale" | "importante" | "critique";
export const CRITICITES: { valeur: Criticite; nom: string }[] = [
  { valeur: "normale", nom: "Normale" },
  { valeur: "importante", nom: "Importante" },
  { valeur: "critique", nom: "Critique" },
];

export type Equipement = {
  id: string;
  /** La page où il est dessiné, dans un schéma à plusieurs pages. */
  page?: string;
  /** Type du catalogue (catalogue.ts) ; un type inconnu reste lisible (« générique »). */
  type: string;
  nom: string;
  nomHote?: string;
  fabricant?: string;
  reference?: string;
  description?: string;
  role?: string;
  inventaire?: string;
  serie?: string;
  site?: string;
  salle?: string;
  baie?: string;
  positionRack?: string;
  statut: Statut;
  criticite?: Criticite;
  systeme?: string;
  contact?: string;
  tags: string[];
  notes?: string;
  documentation?: string;
  garantie?: string;
  /** Référence dans un gestionnaire de secrets (jamais le secret lui-même). */
  referenceSecret?: string;
  gestion?: { interface?: string; adresse?: string; vlan?: number };
  passerelle?: string;
  dns?: string;
  vrf?: string;
  poeBudgetW?: number;
  /** Propriétés propres au type (champs du catalogue). */
  proprietes: Record<string, Valeur>;
  membres: Membre[];
  interfaces: Interface[];
  position: Point;
  /**
   * Sa taille sur le plan (37C) : petit ou grand ; absente, normale. Le nom et l'adresse gardent leur taille. La clé ne
   * s'écrit que pour un équipement qui n'est pas de taille normale.
   */
  taille?: TailleEquipement;
  /** Le bloc de son nom et de son adresse, placé ou tourné à la main. */
  pose?: PoseEtiquette;
  verrou?: boolean;
  /** Hôte replié : ce qu'il héberge est masqué. */
  replie?: boolean;
  /**
   * Les autres pages où il est dessiné (52F), avec sa place sur chacune : c'est le même équipement, modifié partout à
   * la fois. `page` et `position` sont sa présence sur la page que l'éditeur montre ; dans le fichier, sur la
   * première de ses pages.
   */
  ailleurs?: Presence[];
};

/** Un équipement sur une autre de ses pages : la page, et sa place sur elle. */
export type Presence = { page: string; position: Point };

// --- Liens physiques et relations logiques ---------------------------------------

export type Extremite = { equipement: string; interface: string };

/** Support physique d'un lien (distinct du protocole et de la configuration). */
export type Support =
  | "cuivre"
  | "fibre-monomode"
  | "fibre-multimode"
  | "dac"
  | "aoc"
  | "radio"
  | "cellulaire"
  | "fibre-channel"
  | "usb"
  | "console"
  | "virtuel"
  | "operateur"
  | "haute-disponibilite"
  | "personnalise";
export const SUPPORTS: { valeur: Support; nom: string }[] = [
  { valeur: "cuivre", nom: "Cuivre (Ethernet)" },
  { valeur: "fibre-monomode", nom: "Fibre monomode" },
  { valeur: "fibre-multimode", nom: "Fibre multimode" },
  { valeur: "dac", nom: "Câble DAC" },
  { valeur: "aoc", nom: "Câble AOC" },
  { valeur: "radio", nom: "Liaison radio point à point" },
  { valeur: "cellulaire", nom: "Cellulaire" },
  { valeur: "fibre-channel", nom: "Fibre Channel" },
  { valeur: "usb", nom: "USB" },
  { valeur: "console", nom: "Console" },
  { valeur: "virtuel", nom: "Connexion virtuelle" },
  { valeur: "operateur", nom: "Interconnexion opérateur / WAN" },
  { valeur: "haute-disponibilite", nom: "Lien de haute disponibilité (HA)" },
  { valeur: "personnalise", nom: "Personnalisé" },
];

export type StyleTrait = "plein" | "tirets" | "points";
/** Tracé d'un câble : droit, coudé à angle droit (D44), ou courbe (37C). */
export type FormeLien = "droite" | "coudee" | "courbe";
export const FORMES_LIEN: { valeur: FormeLien; nom: string }[] = [
  { valeur: "droite", nom: "Droit" },
  { valeur: "coudee", nom: "À angle" },
  { valeur: "courbe", nom: "Courbe" },
];
/** La courbure d'un tracé courbe, en pixels, de part et d'autre de la droite entre ses bouts : bornée. */
export const COURBURE_MAX = 2000;
export type AffichageLibelles = "aucun" | "ports" | "nom" | "tout";

export type Lien = {
  id: string;
  a: Extremite;
  b: Extremite;
  support: Support;
  supportPerso?: string;
  /** Catégorie d'un câble cuivre (« Cat6a »). */
  categorie?: string;
  /** Technologie ou protocole (« 1000BASE-T », « 10GBASE-SR »). */
  technologie?: string;
  /** Débit nominal documenté, en Mbit/s. */
  debit?: number;
  longueurM?: number;
  /** Référence ou étiquette du câble. */
  etiquette?: string;
  nom?: string;
  description?: string;
  statut: StatutLien;
  /** Fibre : connecteurs et modules optiques à chaque extrémité. */
  optique?: { connecteurA?: string; connecteurB?: string; moduleA?: string; moduleB?: string };
  /** Données mesurées (distinctes du documenté) : valeur, date, source. */
  mesure?: { debit?: number; date?: string; source?: string };
  couleur?: string;
  trait?: StyleTrait;
  libelles?: AffichageLibelles;
  /** Tracé propre à ce câble ; sinon, celui du schéma. */
  forme?: FormeLien;
  /**
   * Un câble courbe sans point de passage (37C) : l'écart du milieu de sa courbe à la droite entre ses bouts, en
   * pixels, compté à gauche dans le sens de A vers B ; absent, la courbure par défaut. Réglé par la poignée du milieu.
   */
  courbure?: number;
  /** Points de passage du tracé. */
  points: Point[];
  /**
   * Palier d'un câble coudé en Z, coulissé à la main (D53) : la position de
   * son segment du milieu (une ordonnée pour un Z vertical, une abscisse pour
   * un Z horizontal). Il reste en place quand les équipements bougent.
   */
  palier?: { axe: "x" | "y"; position: number };
  /** Étiquettes du câble placées ou tournées à la main ; les autres gardent leur place calculée. */
  poses?: PosesDuLien;
  notes?: string;
  /** La page du tracé ci-dessus, pour un câble dessiné sur plusieurs pages (52F) ; ses autres tracés sont dans `ailleurs`. */
  pageDuTrace?: string;
  ailleurs?: TraceAilleurs[];
};

/**
 * Le tracé d'un câble ou d'une relation sur une autre page (52F) : ses bouts n'y sont pas aux mêmes places, il y a donc
 * ses propres points de passage, sa courbure, son palier et ses étiquettes.
 */
export type TraceAilleurs = {
  page: string;
  courbure?: number;
  points: Point[];
  palier?: { axe: "x" | "y"; position: number };
  poses?: Partial<Record<CleEtiquette, PoseEtiquette>>;
};

/**
 * Une étiquette placée ou tournée à la main. Sur un câble ou une relation, `place` l'accroche au tracé : `t`
 * est la fraction de sa longueur où elle s'attache, `x` et `y` son écart à ce point, le long du tracé et en
 * travers (elle suit donc son câble quand les équipements bougent). Sur un équipement, `t` manque et `x`,
 * `y` décalent le bloc du nom et de l'adresse de sa place calculée. `angle` est en degrés, entre −90 et 90 :
 * le texte ne se lit jamais à l'envers. Sans `place`, l'étiquette garde sa place calculée.
 */
export type PoseEtiquette = { place?: { t?: number; x: number; y: number }; angle?: number };

/** Les étiquettes d'un câble : ses deux ports, son nom, son VLAN. */
export type CleEtiquette = "port-a" | "port-b" | "nom" | "vlan";
export const CLES_ETIQUETTE: CleEtiquette[] = ["port-a", "port-b", "nom", "vlan"];
/**
 * Les renvois d'un câble entre deux pages (30A), un à chaque bout : celui de la page de son bout A, celui de la
 * page de son bout B. Leur `place` n'a pas de fraction : `x` et `y` décalent la pastille de sa place calculée,
 * à côté de son équipement, qu'elle suit quand il bouge. Seul un schéma à plusieurs pages les écrit.
 */
export type CleRenvoi = "renvoi-a" | "renvoi-b";
export const CLES_RENVOI: CleRenvoi[] = ["renvoi-a", "renvoi-b"];
export type PosesDuLien = Partial<Record<CleEtiquette | CleRenvoi, PoseEtiquette>>;

/** Un angle ramené entre −90 (compris) et 90 (exclu) : au-delà, le texte se retourne pour se lire à l'endroit. */
export function angleLisible(angle: number): number {
  const a = (((angle + 90) % 180) + 180) % 180 - 90;
  // −0 et les poussières d'arrondi ne s'écrivent pas.
  return Math.abs(a) < 1e-9 ? 0 : Math.round(a * 10) / 10;
}

/** Relations logiques : jamais confondues avec un câble. */
export type GenreRelation =
  | "hebergement"
  | "cluster"
  | "association-wifi"
  | "tunnel"
  | "stockage"
  | "reseau-docker"
  | "volume"
  | "dependance"
  | "operateur"
  | "haute-disponibilite"
  | "flux"
  | "administration"
  | "authentification";
export const GENRES_RELATION: { valeur: GenreRelation; nom: string }[] = [
  { valeur: "hebergement", nom: "Hébergement" },
  { valeur: "cluster", nom: "Appartenance à un cluster" },
  { valeur: "association-wifi", nom: "Association Wi-Fi" },
  { valeur: "tunnel", nom: "Tunnel VPN" },
  { valeur: "stockage", nom: "Accès au stockage" },
  { valeur: "reseau-docker", nom: "Réseau Docker" },
  { valeur: "volume", nom: "Volume" },
  { valeur: "dependance", nom: "Dépendance applicative" },
  { valeur: "operateur", nom: "Service opérateur" },
  { valeur: "haute-disponibilite", nom: "Haute disponibilité (paire actif/passif)" },
  { valeur: "flux", nom: "Flux de données" },
  { valeur: "administration", nom: "Administration / Supervision" },
  { valeur: "authentification", nom: "Authentification / Annuaire" },
];
/** Le menu « Relation » (50B) : les genres rangés en quatre groupes, séparés par un filet. */
export const GROUPES_RELATION: { nom: string; genres: GenreRelation[] }[] = [
  { nom: "Hébergement et grappes", genres: ["hebergement", "cluster", "haute-disponibilite"] },
  { nom: "Réseau", genres: ["association-wifi", "tunnel", "operateur"] },
  { nom: "Stockage et conteneurs", genres: ["stockage", "volume", "reseau-docker"] },
  { nom: "Services et flux", genres: ["dependance", "flux", "administration", "authentification"] },
];
/** Les flèches de « Services et flux » : elles se masquent d'un geste (réglage d'affichage « flux »). */
export const RELATIONS_DE_SERVICE = new Set<GenreRelation>(["dependance", "flux", "administration", "authentification"]);
/** Les noms proposés pour un flux de données ; tout autre mot se saisit. */
export const NOMS_DE_FLUX = ["Sauvegarde", "Réplication", "Supervision", "Synchronisation"];
export const nomDuGenreDeRelation = (genre: GenreRelation): string => GENRES_RELATION.find((g) => g.valeur === genre)?.nom ?? "Relation";
/** Relations sans sens : dessinées sans flèche. */
export const RELATIONS_SYMETRIQUES = new Set<GenreRelation>(["haute-disponibilite"]);

export type Relation = {
  id: string;
  genre: GenreRelation;
  de: string;
  vers: string;
  deInterface?: string;
  versInterface?: string;
  nom?: string;
  description?: string;
  /** Un flux de données : son débit annoncé, en Mbit/s. */
  debit?: number;
  statut: StatutLien;
  proprietes: Record<string, Valeur>;
  /**
   * Son tracé (37C) ; absent, celui du schéma quand ses câbles sont courbes, sinon droit (une relation n'a jamais
   * suivi les câbles à angle).
   */
  forme?: FormeLien;
  /** L'écart du milieu de sa courbe, comme pour un câble. */
  courbure?: number;
  points: Point[];
  /** Son nom, placé ou tourné à la main. */
  poses?: Pick<PosesDuLien, "nom">;
  /** Comme pour un câble : la page du tracé ci-dessus, et ses tracés sur ses autres pages. */
  pageDuTrace?: string;
  ailleurs?: TraceAilleurs[];
};

// --- VLAN, agrégats, groupes, annotations, vues ----------------------------------

/** Ce que transporte un VLAN (50A) : la revue s'en sert, les équipements en héritent par les VLAN de leurs ports. */
export type UsageVlan = "utilisateurs" | "voix" | "serveurs" | "stockage" | "gestion" | "invites" | "dmz" | "production";
export const USAGES_VLAN: { valeur: UsageVlan; nom: string }[] = [
  { valeur: "utilisateurs", nom: "Utilisateurs" },
  { valeur: "voix", nom: "Voix" },
  { valeur: "serveurs", nom: "Serveurs" },
  { valeur: "stockage", nom: "Stockage et sauvegarde" },
  { valeur: "gestion", nom: "Gestion" },
  { valeur: "invites", nom: "Invités" },
  { valeur: "dmz", nom: "DMZ" },
  { valeur: "production", nom: "Production" },
];

export type Vlan = {
  id: string;
  numero: number;
  nom: string;
  /** Ce qu'il transporte ; absent, l'usage se déduit du nom, à confirmer. */
  usage?: UsageVlan;
  description?: string;
  couleur?: string;
  sousReseaux: string[];
  /** Site ou périmètre : deux VLAN de même numéro dans deux périmètres sont distincts. */
  perimetre?: string;
};

export type Agregat = {
  id: string;
  equipement: string;
  nom: string;
  mode: "statique" | "lacp";
  lacp?: "actif" | "passif";
  membres: string[];
  vlan?: ConfigVlan;
  /** Représentation condensée : un seul trait pour les liens membres. */
  condense?: boolean;
};

export type GenreGroupe = "site" | "batiment" | "salle" | "zone" | "groupe";
export const GENRES_GROUPE: { valeur: GenreGroupe; nom: string }[] = [
  { valeur: "site", nom: "Site" },
  { valeur: "batiment", nom: "Bâtiment" },
  { valeur: "salle", nom: "Salle" },
  { valeur: "zone", nom: "Zone" },
  { valeur: "groupe", nom: "Groupe visuel" },
];

export type Groupe = {
  id: string;
  /** La page où il est dessiné, dans un schéma à plusieurs pages. */
  page?: string;
  nom: string;
  genre: GenreGroupe;
  /** Groupe englobant (groupes imbriqués). */
  parent?: string;
  /** Équipements du groupe (l'appartenance ne dépend pas de la géométrie). */
  membres: string[];
  position: Point;
  taille: { largeur: number; hauteur: number };
  couleur?: string;
  replie?: boolean;
  verrou?: boolean;
};

/**
 * Éléments groupés : ils se choisissent, se déplacent, se copient et se retirent ensemble, et se dégroupent sans rien
 * changer d'autre. Rien n'est dessiné. Un élément (équipement, annotation ou cadre) n'est que dans un ensemble.
 */
export type Ensemble = {
  id: string;
  membres: string[];
};

/**
 * Annotations libres (D46) : note (cadre et texte), texte seul, zone
 * rectangulaire ou elliptique (largeur × hauteur, texte en légende), flèche
 * (de `position` à `vers`, texte au milieu).
 */
/** Le genre d'une note, dessinée en encart (57B). « info » ne s'écrit pas : c'est le genre par défaut. */
export type GenreEncart = "attention" | "routage";
export const GENRES_ENCART: { valeur: GenreEncart | "info"; nom: string; signe: string }[] = [
  { valeur: "info", nom: "Info", signe: "i" },
  { valeur: "attention", nom: "Attention", signe: "!" },
  { valeur: "routage", nom: "Routage", signe: "↳" },
];

export type FormeAnnotation = "note" | "texte" | "rectangle" | "ellipse" | "fleche" | FormeLibre | "image";
export const FORMES_ANNOTATION: { valeur: FormeAnnotation; nom: string }[] = [
  { valeur: "note", nom: "Note" },
  { valeur: "texte", nom: "Texte libre" },
  { valeur: "rectangle", nom: "Zone rectangulaire" },
  { valeur: "ellipse", nom: "Zone ronde" },
  { valeur: "fleche", nom: "Flèche" },
];
/**
 * Les formes (37C) : un rectangle, une ellipse, un nuage, un cylindre. Une forme porte un texte (au milieu), une couleur
 * (son trait et son texte) et un remplissage ; elle ne prend aucun port. Une version qui ne les connaît pas les lit
 * comme des notes.
 */
export type FormeLibre = "boite" | "ovale" | "nuage" | "cylindre";
export const FORMES_LIBRES: { valeur: FormeLibre; nom: string }[] = [
  { valeur: "boite", nom: "Rectangle" },
  { valeur: "ovale", nom: "Ellipse" },
  { valeur: "nuage", nom: "Nuage" },
  { valeur: "cylindre", nom: "Cylindre" },
];
/** Toutes les formes d'annotation qu'un fichier peut porter. */
export const FORMES_CONNUES: { valeur: FormeAnnotation }[] = [...FORMES_ANNOTATION, ...FORMES_LIBRES, { valeur: "image" }];
/** Couleurs proposées pour les annotations (celles des familles, et un jaune). */
export const COULEURS_ANNOTATION: { valeur: string; nom: string }[] = [
  { valeur: "#1f62b0", nom: "Bleu" },
  { valeur: "#c0392b", nom: "Rouge" },
  { valeur: "#167a5a", nom: "Vert" },
  { valeur: "#a35a00", nom: "Orange" },
  { valeur: "#6a3fb0", nom: "Violet" },
  { valeur: "#b7950b", nom: "Jaune" },
  { valeur: "#4b5563", nom: "Gris" },
];
export type Annotation = {
  id: string;
  /** La page où elle est dessinée, dans un schéma à plusieurs pages. */
  page?: string;
  texte: string;
  position: Point;
  largeur?: number;
  forme?: FormeAnnotation;
  hauteur?: number;
  couleur?: string;
  /** Pointe d'une flèche. */
  vers?: Point;
  /** Taille du texte (texte libre). */
  taille?: number;
  /** Une note (57B) : son genre, quand ce n'est pas « Info » ; il donne la couleur de sa barre et son titre. */
  genre?: GenreEncart;
  /** Une note repliée en pastille ; la clé n'est écrite que si elle l'est. */
  replie?: true;
  /** Une forme (37C) : la couleur de son remplissage ; absente, le fond du plan. */
  remplissage?: string;
  /**
   * Une image (37C) : son fichier, rangé dans `schemas/images/` du coffre. Son `texte` est sa description pour le lecteur
   * d'écran (vide : décorative), sa `largeur` et sa `hauteur` sa place sur le plan.
   */
  fichier?: string;
  /** Une image de fond : sous tout, verrouillée, les clics la traversent ; une seule par page. */
  fond?: true;
  /** Une image de fond déverrouillée (53E) : elle se saisit, se déplace et se redimensionne, tout en restant sous tout. */
  libre?: true;
  /** L'opacité d'une image, de 0,1 à 1 ; absente, 1. */
  opacite?: number;
  /** En thème sombre, les couleurs de l'image s'inversent (un plan noir sur blanc). */
  inverser?: true;
};

/** L'opacité d'une image ne descend pas sous ce seuil : elle se verrait à peine. */
export const OPACITE_MIN = 0.1;

/** Une vue filtre un même modèle : rien n'est copié. */
export type IdVue = "physique" | "logique" | "virtualisation" | "stockage" | "simplifiee";
export type Vue = {
  id: IdVue;
  nom: string;
  /** Liens physiques montrés. */
  liens: boolean;
  /** Genres de relations logiques montrés. */
  relations: GenreRelation[];
  /** Noms d'interfaces aux extrémités des liens. */
  ports: boolean;
  /** Couleurs de VLAN sur les liens. */
  vlans: boolean;
};

/**
 * Une page du schéma (30A) : comme dans draw.io, un schéma peut avoir plusieurs plans (Étage 1, Étage 2, Salle
 * serveurs…). Chaque équipement, cadre et annotation est sur une page ; un câble dont les deux bouts sont sur
 * deux pages se dessine sur chacune en renvoi vers l'autre.
 */
export type Page = { id: string; nom: string };

export type Schema = {
  format: NumeroFormat;
  id: string;
  titre: string;
  description?: string;
  /** Les pages, dans l'ordre des onglets ; absent : une seule page, implicite. */
  pages?: Page[];
  modeles: ModeleMateriel[];
  equipements: Equipement[];
  liens: Lien[];
  relations: Relation[];
  vlans: Vlan[];
  agregats: Agregat[];
  groupes: Groupe[];
  annotations: Annotation[];
  /** Éléments groupés ; la clé n'est écrite que s'il y en a. */
  ensembles?: Ensemble[];
  /** Vue affichée à l'ouverture et dans l'aperçu des fiches. */
  vue: IdVue;
  /** Câbles coudés à angle droit par défaut (D44). */
  cablesCoudes?: boolean;
  /**
   * Câbles courbes par défaut (37C) ; la clé ne s'écrit que s'ils le sont, et l'emporte alors sur `cablesCoudes`. Une
   * version qui ne la connaît pas trace des câbles droits.
   */
  cablesCourbes?: true;
  /**
   * Câbles à angle rangés en peignes (51B) : entre deux rangées, chaque équipement du haut a son palier, juste sous lui,
   * et ses câbles en descendent. « Réorganiser » l'écrit avec ses rangées ; elle ne joue que pour les câbles à angle, et
   * reste quand on passe par un autre tracé.
   */
  cablesEnPeigne?: true;
  /** Ce qui est affiché (D50) ; sinon, ce que prévoit la vue. */
  affichage?: Partial<Affichage> & { densite?: Densite };
  /**
   * Étiquettes de classement posées à la main sur l'accueil (31E : « Lycée », « Client »…), pas celles des câbles ;
   * la clé n'est écrite que s'il y en a. Une version qui ne les connaît pas les perd en réécrivant le schéma.
   */
  etiquettes?: string[];
  /** Épinglé en tête de l'accueil (31A) ; la clé n'est écrite que s'il l'est. */
  epingle?: true;
  /**
   * Ce que ce schéma marque dans les fiches (34D), quand ce n'est pas le réglage par défaut (noms et adresses, sans les
   * VLAN) : seul ce qui diffère s'écrit, et un schéma qui garde le défaut n'a pas la clé.
   */
  marquage?: Partial<Marquage>;
  /**
   * Les points de la revue ignorés pour ce schéma (47C), par leur clé : ils ne reviennent pas à la revue suivante. La clé
   * n'est écrite que s'il y en a ; une version qui ne la connaît pas la perd en réécrivant le schéma.
   */
  revueIgnores?: string[];
  /**
   * Le numéro de révision (52E) : compté à chaque enregistrement, il se lit dans le cartouche d'une feuille exportée ou
   * imprimée. Un schéma jamais réenregistré depuis n'en a pas.
   */
  revision?: number;
};

/** Le tracé des câbles d'un schéma (37C) : droits, à angle ou courbes. */
export type TraceCables = "droits" | "coudes" | "courbes";
export const TRACES_CABLES: { valeur: TraceCables; nom: string }[] = [
  { valeur: "droits", nom: "Droits" },
  { valeur: "coudes", nom: "À angle" },
  { valeur: "courbes", nom: "Courbes" },
];
export const traceCablesDe = (schema: Pick<Schema, "cablesCoudes" | "cablesCourbes">): TraceCables =>
  schema.cablesCourbes ? "courbes" : schema.cablesCoudes ? "coudes" : "droits";
/** Règle le tracé des câbles du schéma : seule la clé qui sert s'écrit. */
export function reglerTraceCables(schema: Schema, trace: TraceCables): void {
  delete schema.cablesCoudes;
  delete schema.cablesCourbes;
  if (trace === "coudes") schema.cablesCoudes = true;
  if (trace === "courbes") schema.cablesCourbes = true;
}

/** Ce qu'un schéma marque dans les fiches (34D) : noms d'équipements et d'hôtes, adresses, VLAN. */
export type Marquage = { noms: boolean; adresses: boolean; vlan: boolean };

/** Le réglage par défaut : noms et adresses marqués, VLAN non. */
export const MARQUAGE_PAR_DEFAUT: Marquage = { noms: true, adresses: true, vlan: false };

/** Le réglage d'un schéma, défaut compris. */
export const marquageDe = (schema: Pick<Schema, "marquage">): Marquage => ({ ...MARQUAGE_PAR_DEFAUT, ...schema.marquage });

/** Informations affichées sur le schéma (D50), à l'écran comme à l'export. */
export type Affichage = {
  ports: boolean;
  vlans: boolean;
  adresses: boolean;
  nomsCables: boolean;
  annotations: boolean;
  zones: boolean;
  /** Les flèches de services et flux (dépendance, flux, administration, authentification). */
  flux: boolean;
  /** Le débit compté sur le badge d'un faisceau ou d'un agrégat (« 4×10G ») : une option, éteinte au départ. */
  debitFaisceaux: boolean;
};
export const AFFICHAGES: { valeur: keyof Affichage; nom: string }[] = [
  { valeur: "ports", nom: "Noms des ports" },
  { valeur: "vlans", nom: "VLAN des câbles" },
  { valeur: "adresses", nom: "Adresses IP" },
  { valeur: "nomsCables", nom: "Noms des câbles et relations" },
  { valeur: "annotations", nom: "Notes, textes et flèches" },
  { valeur: "zones", nom: "Zones" },
  { valeur: "flux", nom: "Flèches de services et flux" },
  { valeur: "debitFaisceaux", nom: "Débit des faisceaux (4×10G)" },
];

/**
 * Densité des étiquettes des câbles (44D). Épuré : un badge court par agrégat ou trunk, les interfaces au
 * survol ; Équilibré : les interfaces aux bouts et la pilule du mode ; Détaillé : en plus, nom et note des
 * câbles, et les étiquettes qui manquent de place montrées quand même.
 */
export type Densite = "epure" | "equilibre" | "detaille";
export const DENSITES: { valeur: Densite; nom: string }[] = [
  { valeur: "epure", nom: "Épuré" },
  { valeur: "equilibre", nom: "Équilibré" },
  { valeur: "detaille", nom: "Détaillé" },
];
/** La densité d'un schéma : « Équilibré » s'il n'en dit rien. */
export const densiteDe = (schema: Pick<Schema, "affichage">): Densite => schema.affichage?.densite ?? "equilibre";

export const schemaVide = (titre = "Schéma réseau"): Schema => ({
  format: FORMAT,
  id: "",
  titre,
  modeles: [],
  equipements: [],
  liens: [],
  relations: [],
  vlans: [],
  agregats: [],
  groupes: [],
  annotations: [],
  vue: "physique",
});

// --- Identifiants -------------------------------------------------------------------

const ALPHABET = "0123456789abcdefghijklmnopqrstuvwxyz";

/** Identifiant interne neuf (« d_k3x9… ») ; jamais réutilisé ni recalculé. */
export function nouvelId(prefixe: "d" | "i" | "l" | "r" | "v" | "a" | "g" | "n" | "m" | "e" | "p"): string {
  const octets = new Uint8Array(10);
  crypto.getRandomValues(octets);
  let suite = "";
  for (const octet of octets) suite += ALPHABET[octet % ALPHABET.length];
  return `${prefixe}_${suite}`;
}

/** L'équipement d'identifiant `id`. */
export const equipementDe = (schema: Schema, id: string): Equipement | undefined =>
  schema.equipements.find((e) => e.id === id);

/** L'interface `id` de l'équipement `equipement`. */
export function interfaceDe(schema: Schema, extremite: Extremite): Interface | undefined {
  return equipementDe(schema, extremite.equipement)?.interfaces.find((i) => i.id === extremite.interface);
}

/** Liens physiques branchés sur une interface. */
export const liensDeLInterface = (schema: Schema, equipement: string, interfaceId: string): Lien[] =>
  schema.liens.filter(
    (l) =>
      (l.a.equipement === equipement && l.a.interface === interfaceId) ||
      (l.b.equipement === equipement && l.b.interface === interfaceId),
  );

/** Une interface est-elle occupée (un câble y est branché) ? */
export const interfaceOccupee = (schema: Schema, equipement: string, interfaceId: string): boolean =>
  liensDeLInterface(schema, equipement, interfaceId).length > 0;

/** Le débit en court, pour la pilule d'un port (51B) : « 10G », « 2,5G », « 100M ». */
export function debitCourt(mbits: number | undefined): string {
  if (!mbits || mbits <= 0) return "";
  return mbits >= 1000 ? `${(mbits / 1000).toLocaleString("fr-FR", { maximumFractionDigits: 1 })}G` : `${mbits}M`;
}

/** Le débit d'un câble, en Mbit/s : celui qu'il documente, sinon le plus lent de ses deux ports qui en ont un. */
export function debitDuLien(schema: Schema, lien: Lien): number | undefined {
  if (lien.debit) return lien.debit;
  const vitesses = [lien.a, lien.b].map((bout) => interfaceDe(schema, bout)?.vitesse).filter((v): v is number => Boolean(v));
  return vitesses.length > 0 ? Math.min(...vitesses) : undefined;
}

/** Vitesse lisible : « 1 Gbit/s », « 100 Mbit/s ». */
export function vitesseEnClair(mbits: number | undefined): string {
  if (!mbits) return "";
  if (mbits >= 1000) return `${(mbits / 1000).toLocaleString("fr-FR", { maximumFractionDigits: 1 })} Gbit/s`;
  return `${mbits} Mbit/s`;
}
