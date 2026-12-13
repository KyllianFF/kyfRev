// La revue d'un schéma (rangée 47C) : des points de vigilance, en trois familles. La cohérence (adresses en double,
// masques, VLAN) et une part de la lisibilité (câbles qui se croisent, équipements qui se chevauchent) se calculent ici,
// sans assistant ; le jugement (sécurité, lisibilité d'ensemble) vient de l'assistant, à qui ne part qu'une description :
// noms, types, adresses, VLAN et liens. Rien n'est modifié tout seul : un point se montre, se corrige à la main ou s'ignore.

import { definition } from "./catalogue";
import { correctionDe } from "./corrections";
import { type Constat, diagnostiquer, type GenreConstat } from "./diagnostic";
import { CLE_REVUE_MAX as CLE_MAX, lireIgnores } from "./format";
import type { Equipement, Lien, Point, Schema } from "./modele";
import { equipementDe, interfaceDe, nomDuGenreDeRelation, RELATIONS_DE_SERVICE, TAILLES_EQUIPEMENT, vitesseEnClair } from "./modele";
import { criticiteDe, nomDeLUsage, usageDe, HEBERGES } from "./usages";
import { proposerDecoupage, SEUIL_DE_DECOUPAGE, seulsSurLaPage } from "./decoupage";
import { pageDeLObjet, pagesDe as lesPages } from "./pages";
import { reglesDeServices } from "./regles";
import { champsDe, configDuBout } from "./vlans";

export type Famille = "securite" | "coherence" | "lisibilite";
export const FAMILLES: { valeur: Famille; nom: string }[] = [
  { valeur: "securite", nom: "Sécurité" },
  { valeur: "coherence", nom: "Cohérence" },
  { valeur: "lisibilite", nom: "Lisibilité" },
];

/** Un point de la revue. */
export type PointDeRevue = {
  /** Ce qui le reconnaît d'une revue à l'autre : un point ignoré ne revient pas. */
  cle: string;
  famille: Famille;
  titre: string;
  detail: string;
  /** Les objets concernés (équipements, liens) ; le premier se montre sur le plan. Aucun : le schéma entier. */
  objets: string[];
  /** L'équipement ou le lien dont une propriété est à changer : « Corriger » propose la valeur, ou ouvre ses propriétés. */
  corriger?: string;
  /** Le genre du constat du diagnostic, pour en calculer la correction (49A). */
  genre?: GenreConstat;
  /** Plusieurs constats du même genre réunis en un point (52A) : les objets de chacun, corrigés d'un seul geste. */
  membres?: string[][];
  /** Des machines hébergées à rattacher à cet hyperviseur, le seul du schéma (52A). */
  rattacher?: string;
  /** L'équipement dont la panne prouve le point (52D) : « Simuler la panne » le met en panne sur le plan. */
  panne?: string;
  /** Critique (52B) : en tête de la revue, dans la couleur d'alerte, et sa pastille reste sur le plan volet fermé. */
  critique?: true;
  /** Le chemin de câbles d'un flux exposé, tracé en pointillés d'alerte pendant la revue. */
  chemin?: string[];
  /** Les remèdes d'un point critique : chacun ouvre la prévisualisation de « Sécuriser » sur ces seuls ajouts. */
  remedes?: { nom: string; genres: string[] }[];
  /** Niveau 3 (52C) : l'adresse en cause, par objet, écrite sous l'équipement pendant la revue. */
  adresses?: { objet: string; texte: string }[];
  /** Deux équipements partagent une adresse : peut-être exprès (VRRP, HSRP, cluster), et la carte le propose. */
  virtuelle?: [string, string];
  /** Des câbles se croisent : « Corriger » propose une disposition (49B). */
  ranger?: true;
  /** Une page trop chargée (52F) : « Découper en pages… » ouvre la proposition pour cette page. */
  decouper?: string;
  /** Le remède est un ajout : « Sécuriser… » ouvre « Sécuriser ce schéma » (50C). */
  securiser?: true | "renforce";
  /** « Montrer » cadre tous les objets du point, pas seulement le premier (50C). */
  cadrer?: true;
  /** Calculé par l'éditeur, ou jugé par l'assistant. */
  source: "calcul" | "assistant";
};

/** Un constat rendu par l'assistant, déjà lu comme une donnée par l'application. */
export type ConstatAssistant = { famille: "securite" | "lisibilite"; element: string; titre: string; detail: string };

const cleDe = (prefixe: string, ...morceaux: string[]) => `${prefixe}:${morceaux.join("|")}`.slice(0, CLE_MAX);

/** La clé d'un constat de l'assistant : sa famille, son élément et son titre, à la casse et aux espaces près. */
export const cleAssistant = (c: ConstatAssistant) =>
  cleDe("ia", c.famille, c.element, c.titre.toLocaleLowerCase("fr-FR").replace(/\s+/g, " ").trim());

const DETAILS: Partial<Record<Constat["genre"], string>> = {
  "adresse-double": "Deux équipements ne peuvent pas répondre à la même adresse, sauf une paire haute disponibilité déclarée.",
  "mac-double": "Une adresse MAC est unique sur un réseau : l'une des deux est sans doute mal recopiée.",
  masque: "Un masque différent de celui du réseau coupe l'équipement d'une partie de ses voisins.",
  passerelle: "Une passerelle hors du réseau de l'équipement, ou que personne ne porte, ne peut pas être jointe.",
  "sous-reseaux": "Les deux bouts d'un câble adressé sont dans le même sous-réseau, sinon rien ne passe de l'un à l'autre.",
  "adresse-reservee": "L'adresse du réseau et celle de diffusion ne se donnent à aucune machine.",
  "vlan-differents": "Les deux bouts d'un câble portent les mêmes VLAN, sinon le trafic se perd d'un côté.",
  "vlan-trunk": "Le VLAN sert de part et d'autre : sans lui dans le trunk, les deux côtés ne se voient pas.",
  vitesse: "Deux ports reliés négocient la même vitesse.",
  support: "Le support du câble ne va pas sur ce genre de port.",
  "interface-desactivee": "Un câble branché sur une interface désactivée ne porte rien.",
};

/**
 * Les câbles dont le support ne va pas, réunis par remède (52A) : « 14 liens : support fibre monomode à passer en
 * cuivre » tient en une carte et se corrige d'un geste. Un câble seul, ou sans remède sûr, garde son point.
 */
function reunirLesSupports(schema: Schema, points: PointDeRevue[]): PointDeRevue[] {
  const lots = new Map<string, PointDeRevue[]>();
  for (const p of points) {
    const ligne = p.genre === "support" ? correctionDe(schema, "support", p.objets)?.lignes[0] : undefined;
    if (!ligne) continue;
    const cle = `${ligne.avant}→${ligne.apres}`;
    lots.set(cle, [...(lots.get(cle) ?? []), p]);
  }
  const reunis = new Map<PointDeRevue, PointDeRevue | null>();
  for (const [cle, lot] of lots) {
    const liens = [...new Set(lot.map((p) => p.objets[0] as string))];
    if (liens.length < 2) continue;
    const [avant, apres] = cle.split("→");
    lot.forEach((p, rang) =>
      reunis.set(
        p,
        rang > 0
          ? null
          : {
              cle: cleDe("calcul", "supports", cle, ...[...liens].sort()),
              famille: "coherence",
              titre: `${liens.length} liens : support ${avant} à passer en ${apres}`,
              detail: "Le support du câble ne va pas avec ses deux ports.",
              objets: liens,
              genre: "support",
              membres: liens.map((id) => [id]),
              cadrer: true,
              source: "calcul",
            },
      ),
    );
  }
  return points.flatMap((p) => {
    const r = reunis.get(p);
    return r === undefined ? [p] : r ? [r] : [];
  });
}

/** La cohérence : ce que le diagnostic du schéma relève déjà, hors structure et informations manquantes. */
function coherence(schema: Schema): PointDeRevue[] {
  return reunirLesSupports(schema, coherencePointParPoint(schema));
}

function coherencePointParPoint(schema: Schema): PointDeRevue[] {
  return diagnostiquer(schema)
    .filter((c) => c.niveau === "avertissement")
    .map((c): PointDeRevue => {
      const objets = c.objets.filter((id, rang) => c.objets.indexOf(id) === rang);
      return {
        cle: cleDe("calcul", c.genre, ...[...objets].sort()),
        famille: "coherence",
        titre: c.message.replace(/\.$/, ""),
        detail: DETAILS[c.genre] ?? "",
        objets,
        ...(objets[0] ? { corriger: objets[0] } : {}),
        genre: c.genre,
        ...(c.adresses ? { adresses: c.adresses } : {}),
        ...(c.paire ? { virtuelle: c.paire } : {}),
        ...(c.genre === "sous-reseaux" ? { cadrer: true as const } : {}),
        source: "calcul",
      };
    });
}

const pixels = (e: Equipement) =>
  (TAILLES_EQUIPEMENT.find((t) => t.valeur === (e.taille ?? "normal")) ?? { pixels: 38 }).pixels;

/** Le sens du virage a → b → c : positif, négatif, ou nul s'ils sont alignés. */
const virage = (a: Point, b: Point, c: Point) => Math.sign((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x));

/** Deux segments se coupent franchement : chacun passe d'un côté à l'autre de l'autre. */
export const seCroisent = (a: Point, b: Point, c: Point, d: Point): boolean =>
  virage(a, b, c) * virage(a, b, d) < 0 && virage(c, d, a) * virage(c, d, b) < 0;

/** Un câble entre deux équipements, vu comme la droite qui les joint ; plusieurs câbles entre les mêmes n'en font qu'un. */
type Trait = { lien: Lien; a: Equipement; b: Equipement };

function traitsDe(schema: Schema, pages: ReadonlyMap<string, string>): Trait[] {
  const traits = new Map<string, Trait>();
  for (const lien of schema.liens) {
    const [x, y] = [equipementDe(schema, lien.a.equipement), equipementDe(schema, lien.b.equipement)];
    if (!x || !y || x.id === y.id || pages.get(x.id) !== pages.get(y.id)) continue;
    const cle = [x.id, y.id].sort().join("|");
    if (!traits.has(cle)) traits.set(cle, { lien, a: x, b: y });
  }
  return [...traits.values()];
}

const pagesDe = (schema: Schema) => new Map(schema.equipements.map((e) => [e.id, pageDeLObjet(schema, e.id) ?? ""]));

/** Les paires de câbles qui se croisent, les équipements pris à leur place ou à celle qu'on leur propose. */
function pairesCroisees(traits: readonly Trait[], pages: ReadonlyMap<string, string>, places?: ReadonlyMap<string, Point>): [Trait, Trait][] {
  const ou = (e: Equipement) => places?.get(e.id) ?? e.position;
  const paires: [Trait, Trait][] = [];
  for (const [rang, x] of traits.entries()) {
    for (const y of traits.slice(rang + 1)) {
      if (pages.get(x.a.id) !== pages.get(y.a.id)) continue;
      if (x.a.id === y.a.id || x.a.id === y.b.id || x.b.id === y.a.id || x.b.id === y.b.id) continue;
      if (seCroisent(ou(x.a), ou(x.b), ou(y.a), ou(y.b))) paires.push([x, y]);
    }
  }
  return paires;
}

/** Le nombre de croisements de câbles d'une page (de toutes, sans page), les équipements à la place proposée s'il y en a. */
export function croisementsDe(schema: Schema, page?: string, places?: ReadonlyMap<string, Point>): number {
  const pages = pagesDe(schema);
  return pairesCroisees(traitsDe(schema, pages), pages, places).filter(([x]) => page === undefined || pages.get(x.a.id) === page).length;
}

/**
 * Le rang d'un équipement dans un plan de réseau, du haut vers le bas : l'extérieur, la sortie, le pare-feu, le cœur, la
 * distribution, l'accès, les serveurs et le stockage, ce qu'ils hébergent, les postes.
 */
const RANGS_RESEAU: Record<string, number> = {
  modem: 1,
  cpe: 1,
  routeur: 1,
  "sd-wan": 1,
  "cato-socket": 1,
  "passerelle-vpn": 1,
  "pare-feu": 2,
  "switch-coeur": 3,
  "switch-distribution": 4,
};

export function rangDe(e: Equipement): number {
  const categorie = definition(e.type).categorie;
  if (categorie === "contexte") return 0;
  if (categorie === "reseau") return RANGS_RESEAU[e.type] ?? 5;
  if (categorie === "terminaux") return 8;
  return HEBERGES.has(e.type) ? 7 : 6;
}

/**
 * Les jumeaux : deux équipements de même rang qui se doublent, parce qu'une haute disponibilité est déclarée entre eux
 * ou qu'ils ont au moins deux voisins en commun (deux cœurs, deux switches reliés aux deux cœurs). Les câbles qui vont
 * à l'un et à l'autre se croisent forcément, en éventail : ce croisement-là se lit bien.
 */
function jumeauxDe(schema: Schema, traits: readonly Trait[]): (a: Equipement, b: Equipement) => boolean {
  const voisins = new Map<string, Set<string>>();
  for (const t of traits) {
    for (const [x, y] of [[t.a.id, t.b.id], [t.b.id, t.a.id]] as const) voisins.set(x, (voisins.get(x) ?? new Set()).add(y));
  }
  const doubles = new Set(schema.relations.filter((r) => r.genre === "haute-disponibilite").flatMap((r) => [`${r.de}|${r.vers}`, `${r.vers}|${r.de}`]));
  const connus = new Map<string, boolean>();
  return (a, b) => {
    if (a.id === b.id || rangDe(a) !== rangDe(b)) return false;
    const cle = `${a.id}|${b.id}`;
    let reponse = connus.get(cle);
    if (reponse === undefined) {
      const siens = voisins.get(b.id);
      reponse = doubles.has(cle) || [...(voisins.get(a.id) ?? [])].filter((v) => siens?.has(v)).length >= 2;
      connus.set(cle, reponse);
    }
    return reponse;
  };
}

/** Un câble passe sur un équipement qui n'est pas l'un de ses bouts : son icône ou son nom se lisent sous le trait. */
function survole(a: Point, b: Point, e: Equipement, ou: Point): boolean {
  const [dx, dy] = [b.x - a.x, b.y - a.y];
  const carre = dx * dx + dy * dy;
  if (carre === 0) return false;
  const t = ((ou.x - a.x) * dx + (ou.y - a.y) * dy) / carre;
  if (t <= 0.05 || t >= 0.95) return false;
  return Math.hypot(ou.x - (a.x + t * dx), ou.y - (a.y + t * dy)) < pixels(e) / 2 + 8;
}

/** Ce qui se lit mal sur un plan, et ce qui se croise sans gêner. */
export type Genes = {
  /** Les croisements à défaire : deux câbles sans rapport qui se coupent. */
  croisements: number;
  /** Les câbles qui passent sur un équipement. */
  survols: number;
  /** Les croisements entre liens redondants : laissés, ils se lisent bien. */
  redondants: number;
};

type Lecture = Genes & { premier?: [Trait, Trait]; survol?: { trait: Trait; sur: Equipement } };

export function lireLePlan(schema: Schema, page: string | undefined, places?: ReadonlyMap<string, Point>, prepare?: Preparation): Lecture {
  const { pages, traits, jumeaux, equipements } = prepare ?? preparer(schema, page);
  const ou = (e: Equipement) => places?.get(e.id) ?? e.position;
  const lecture: Lecture = { croisements: 0, survols: 0, redondants: 0 };
  for (const [x, y] of pairesCroisees(traits, pages, places)) {
    if (jumeaux(x.a, y.a) || jumeaux(x.a, y.b) || jumeaux(x.b, y.a) || jumeaux(x.b, y.b)) lecture.redondants++;
    else {
      lecture.croisements++;
      lecture.premier ??= [x, y];
    }
  }
  for (const t of traits) {
    for (const e of equipements) {
      if (e.id === t.a.id || e.id === t.b.id || pages.get(e.id) !== pages.get(t.a.id)) continue;
      if (!survole(ou(t.a), ou(t.b), e, ou(e))) continue;
      lecture.survols++;
      lecture.survol ??= { trait: t, sur: e };
    }
  }
  return lecture;
}

type Preparation = {
  pages: ReadonlyMap<string, string>;
  traits: Trait[];
  jumeaux: (a: Equipement, b: Equipement) => boolean;
  equipements: Equipement[];
};

/** Ce qui ne change pas quand on déplace des équipements : les pages, les câbles, les jumeaux. */
export function preparer(schema: Schema, page: string | undefined): Preparation {
  const pages = pagesDe(schema);
  const traits = traitsDe(schema, pages).filter((t) => page === undefined || pages.get(t.a.id) === page);
  return {
    pages,
    traits,
    jumeaux: jumeauxDe(schema, traits),
    equipements: schema.equipements.filter((e) => page === undefined || pages.get(e.id) === page),
  };
}

/** Ce qui gêne la lecture d'une page (de toutes, sans page), les équipements à la place proposée s'il y en a. */
export function genesDe(schema: Schema, page?: string, places?: ReadonlyMap<string, Point>): Genes {
  const { croisements, survols, redondants } = lireLePlan(schema, page, places);
  return { croisements, survols, redondants };
}

/**
 * La lisibilité qui se calcule : une page trop chargée, des équipements l'un sur l'autre, des câbles qui se croisent sur
 * la même page.
 */
function lisibilite(schema: Schema): PointDeRevue[] {
  const points: PointDeRevue[] = [];
  // Une page qui porte à elle seule vingt équipements : la découper est proposé, jamais fait tout seul (52F). Ceux qui
  // sont déjà dessinés sur une autre page ne comptent pas : une vue d'ensemble n'est pas à redécouper.
  for (const page of lesPages(schema)) {
    const n = seulsSurLaPage(schema, page.id);
    if (n < SEUIL_DE_DECOUPAGE) continue;
    const proposees = proposerDecoupage(schema, page.id).pages.length;
    if (proposees === 0) continue;
    points.push({
      cle: cleDe("calcul", "page-chargee", page.id),
      famille: "lisibilite",
      titre: `La page « ${page.nom} » porte ${n} équipements`,
      detail: `Au-delà de ${SEUIL_DE_DECOUPAGE} équipements, un plan ne se lit plus d'un regard. Elle peut se découper en ${proposees} pages par rôle : celle-ci reste, en vue d'ensemble.`,
      objets: [],
      decouper: page.id,
      source: "calcul",
    });
  }
  const pages = pagesDe(schema);
  for (const [rang, a] of schema.equipements.entries()) {
    for (const b of schema.equipements.slice(rang + 1)) {
      if (pages.get(a.id) !== pages.get(b.id)) continue;
      const seuil = (pixels(a) + pixels(b)) / 2;
      if (Math.abs(a.position.x - b.position.x) >= seuil || Math.abs(a.position.y - b.position.y) >= seuil) continue;
      points.push({
        cle: cleDe("calcul", "chevauchement", ...[a.id, b.id].sort()),
        famille: "lisibilite",
        titre: `« ${a.nom} » et « ${b.nom} » se chevauchent`,
        detail: "Leurs noms et leurs adresses se lisent l'un sur l'autre : écartez-les.",
        objets: [a.id, b.id],
        source: "calcul",
      });
    }
  }
  // Seul ce qui gêne est relevé : des câbles sans rapport qui se coupent, un câble sur un équipement. Les croisements
  // entre liens redondants sont dits, et laissés.
  const lecture = lireLePlan(schema, undefined);
  if (lecture.croisements + lecture.survols > 0) {
    const n = lecture.croisements;
    const m = lecture.survols;
    const titres = [
      n > 0 ? `${n} croisement${n > 1 ? "s" : ""} de câbles` : "",
      m > 0 ? `${m} câble${m > 1 ? "s" : ""} sur un équipement` : "",
    ].filter(Boolean);
    const exemple = lecture.premier
      ? `${lecture.premier[0].a.nom} ↔ ${lecture.premier[0].b.nom} croise ${lecture.premier[1].a.nom} ↔ ${lecture.premier[1].b.nom}${n > 1 ? ", entre autres" : ""}.`
      : `${lecture.survol?.trait.a.nom} ↔ ${lecture.survol?.trait.b.nom} passe sur ${lecture.survol?.sur.nom}${m > 1 ? ", entre autres" : ""}.`;
    const laisses =
      lecture.redondants > 0
        ? ` ${lecture.redondants} autre${lecture.redondants > 1 ? "s" : ""} croisement${lecture.redondants > 1 ? "s" : ""} entre liens redondants se lisent bien : ils sont laissés.`
        : "";
    points.push({
      cle: cleDe("calcul", "croisements"),
      famille: "lisibilite",
      titre: titres.join(", "),
      detail: `${exemple} Des câbles sans rapport qui se coupent se suivent mal du regard.${laisses}`,
      objets: lecture.premier ? [lecture.premier[0].lien.id, lecture.premier[1].lien.id] : [lecture.survol?.trait.lien.id ?? "", lecture.survol?.sur.id ?? ""],
      ranger: true,
      source: "calcul",
    });
  }
  return points;
}

/** Les points que l'éditeur calcule seul, cohérence d'abord. */
export const pointsCalcules = (schema: Schema): PointDeRevue[] => [...coherence(schema), ...reglesDeServices(schema), ...lisibilite(schema)];

/**
 * La revue : les points de l'assistant (sécurité), puis ceux de l'éditeur (cohérence, lisibilité), puis la lisibilité vue
 * par l'assistant ; sans les points ignorés, comptés à part. Un constat de l'assistant dont l'élément n'est plus dans le
 * schéma garde son texte et perd sa place sur le plan.
 */
export function revueDe(schema: Schema, assistant: readonly ConstatAssistant[] = []): { points: PointDeRevue[]; ignores: number } {
  const connus = new Set([...schema.equipements.map((e) => e.id), ...schema.liens.map((l) => l.id)]);
  const juges = assistant.map(
    (c): PointDeRevue => ({
      cle: cleAssistant(c),
      famille: c.famille,
      titre: c.titre,
      detail: c.detail,
      objets: connus.has(c.element) ? [c.element] : [],
      source: "assistant",
    }),
  );
  const ordre: Famille[] = ["securite", "coherence", "lisibilite"];
  // Le critique d'abord, puis par famille ; le tri garde l'ordre de chaque groupe.
  const rangDe = (p: PointDeRevue) => (p.critique ? 0 : 10) + ordre.indexOf(p.famille);
  const tous = [...juges, ...pointsCalcules(schema)].sort((a, b) => rangDe(a) - rangDe(b));
  const ecartes = new Set(schema.revueIgnores ?? []);
  const vus = new Set<string>();
  const points = tous.filter((p) => !ecartes.has(p.cle) && !vus.has(p.cle) && vus.add(p.cle));
  return { points, ignores: tous.length - tous.filter((p) => !ecartes.has(p.cle)).length };
}

/** Le nombre de points par famille, pour les filtres. */
export const parFamille = (points: readonly PointDeRevue[]): Record<Famille, number> => ({
  securite: points.filter((p) => p.famille === "securite").length,
  coherence: points.filter((p) => p.famille === "coherence").length,
  lisibilite: points.filter((p) => p.famille === "lisibilite").length,
});

/** Ignore un point pour ce schéma : il ne revient pas à la revue suivante. */
export function ignorer(schema: Schema, cle: string): void {
  schema.revueIgnores = lireIgnores([...(schema.revueIgnores ?? []), cle]);
}

/** Rétablit tous les points ignorés. */
export function retablir(schema: Schema): void {
  delete schema.revueIgnores;
}

/** Les numéros à poser sur le plan : un par objet, celui du premier point qui le concerne. */
export function numerosDuPlan(points: readonly PointDeRevue[]): { objet: string; numero: number; titre: string; critique?: true }[] {
  const poses = new Map<string, { objet: string; numero: number; titre: string; critique?: true }>();
  points.forEach((p, rang) => {
    const objet = p.objets[0];
    if (objet && !poses.has(objet)) poses.set(objet, { objet, numero: rang + 1, titre: `${rang + 1} : ${p.titre}`, ...(p.critique ? { critique: true as const } : {}) });
  });
  return [...poses.values()];
}

// --- Ce qui part à l'assistant --------------------------------------------------------------------------------------------

const une = (texte: string | undefined) => (texte ?? "").replace(/\s+/g, " ").trim();

/**
 * La description d'un schéma pour l'assistant : les noms, les types, les adresses, les VLAN et les liens, chaque élément
 * sous son identifiant entre crochets. Ni les notes, ni l'inventaire, ni les numéros de série, ni les configurations.
 */
export function decrireSchema(schema: Schema, facon: { nomsSeuls?: boolean } = {}): { texte: string; elements: string[] } {
  // « Sécuriser » (55A) : l'assistant désigne les équipements par leur nom et ne place rien. Ni identifiant, ni adresse,
  // ni passerelle, ni sous-réseau ne partent alors du poste.
  const nomsSeuls = facon.nomsSeuls === true;
  const lignes: string[] = [];
  if (schema.equipements.length > 0) lignes.push("Équipements :");
  for (const e of schema.equipements) {
    const adresses = new Set<string>();
    if (e.gestion?.adresse) adresses.add(une(e.gestion.adresse));
    for (const i of e.interfaces) for (const a of i.adresses) adresses.add(a.prefixe === undefined ? une(a.adresse) : `${une(a.adresse)}/${a.prefixe}`);
    const morceaux = [`- ${nomsSeuls ? "" : `[${e.id}] `}${une(e.nom)} (${definition(e.type).nom.toLowerCase()})`];
    if (une(e.role)) morceaux.push(`rôle : ${une(e.role)}`);
    if (adresses.size > 0 && !nomsSeuls) morceaux.push(`adresses : ${[...adresses].join(", ")}`);
    if (une(e.passerelle) && !nomsSeuls) morceaux.push(`passerelle : ${une(e.passerelle)}`);
    const { criticite, deduit } = criticiteDe(e);
    if (criticite !== "normale") morceaux.push(`criticité : ${criticite}${deduit ? " (déduit)" : ""}`);
    lignes.push(morceaux.join(" ; "));
  }
  if (schema.vlans.length > 0) lignes.push("", "VLAN :");
  for (const v of schema.vlans) {
    const usage = usageDe(v);
    const dit = usage ? ` ; usage : ${nomDeLUsage(usage.usage).toLowerCase()}${usage.deduit ? " (déduit)" : ""}` : "";
    lignes.push(`- VLAN ${v.numero} ${une(v.nom)}${v.sousReseaux.length > 0 && !nomsSeuls ? ` : ${v.sousReseaux.map(une).join(", ")}` : ""}${dit}`);
  }
  if (schema.liens.length > 0) lignes.push("", "Liens :");
  for (const l of schema.liens) {
    const bout = (x: Lien["a"]) => {
      const { nonTague, tagues } = champsDe(configDuBout(schema, x));
      const vlan = [nonTague !== undefined ? `VLAN ${nonTague}` : "", tagues ? `tagués ${tagues}` : ""].filter(Boolean).join(", ");
      return `${une(equipementDe(schema, x.equipement)?.nom) || "?"} ${une(interfaceDe(schema, x)?.nom)}${vlan ? ` (${vlan})` : ""}`.trim();
    };
    lignes.push(`- ${nomsSeuls ? "" : `[${l.id}] `}${bout(l.a)} ↔ ${bout(l.b)} ; ${l.support.replaceAll("-", " ")}`);
  }
  // Services et flux (50B) : qui parle à qui, une relation par ligne.
  const services = schema.relations.filter((r) => RELATIONS_DE_SERVICE.has(r.genre) && equipementDe(schema, r.de) && equipementDe(schema, r.vers));
  if (services.length > 0) lignes.push("", "Relations :");
  for (const r of services) {
    const quoi = [nomDuGenreDeRelation(r.genre).toLowerCase(), une(r.nom)].filter(Boolean).join(" ");
    const debit = r.genre === "flux" && r.debit ? `, ${vitesseEnClair(r.debit)}` : "";
    lignes.push(`- ${quoi} : ${une(equipementDe(schema, r.de)?.nom)} → ${une(equipementDe(schema, r.vers)?.nom)}${debit}`);
  }
  if (schema.groupes.length > 0) lignes.push("", "Zones :");
  for (const g of schema.groupes) {
    const membres = g.membres.map((id) => une(equipementDe(schema, id)?.nom)).filter(Boolean);
    lignes.push(`- ${une(g.nom)} (${g.genre}) : ${membres.join(", ") || "vide"}`);
  }
  return { texte: lignes.join("\n"), elements: [...schema.equipements.map((e) => e.id), ...schema.liens.map((l) => l.id)] };
}

// --- La disposition qui rend le plan lisible (49B) -----------------------------------------------------------------------

/** L'écart entre deux équipements d'un même niveau, et entre deux niveaux. */
export const PAS_X = 180;
export const PAS_Y = 150;
/** Un niveau plus long passe à la ligne : une rangée de trente postes ne se lit pas. */
const PAR_RANGEE = 12;

/** Déplacer le moins d'équipements possible, ou tout ranger par niveaux. */
export type FaconDeRanger = "peu" | "niveaux";

export type Disposition = {
  /** Les nouvelles places, par équipement ; seuls ceux qui bougent y sont. */
  places: Map<string, Point>;
  /** Ce qui gêne la lecture de la page (croisements à défaire et câbles sur un équipement), avant et après. */
  avant: number;
  apres: number;
  /** Les croisements entre liens redondants qui restent : ils se lisent bien. */
  laisses: number;
  /** Les équipements de la page qui peuvent bouger. */
  libres: number;
};

/** Les équipements d'une page qui peuvent bouger : ni verrouillés, ni rangés dans une zone. */
export function libresDe(schema: Schema, page: string | undefined): Equipement[] {
  const enZone = new Set(schema.groupes.flatMap((g) => g.membres));
  return schema.equipements.filter((e) => (page === undefined || (pageDeLObjet(schema, e.id) ?? "") === page) && !e.verrou && !enZone.has(e.id));
}

/** Au-delà, échanger les places deux à deux coûterait trop : le plan se range par niveaux. */
const ECHANGES_MAX = 40;

/** Ce que coûte un plan à lire : un câble sur un équipement plus qu'un croisement, un croisement redondant presque rien. */
export const coutDe = (l: Genes) => l.survols * 50 + l.croisements * 30 + l.redondants;

const longueurDe = (traits: readonly Trait[], ou: (e: Equipement) => Point) =>
  traits.reduce((somme, t) => somme + Math.hypot(ou(t.a).x - ou(t.b).x, ou(t.a).y - ou(t.b).y), 0);

/**
 * Échange des places deux à deux, le meilleur échange d'abord, tant que la lecture y gagne. Seuls deux équipements de
 * même rang s'échangent (deux postes, deux switches d'accès) : un cœur ne part pas au milieu des postes. Un échange qui
 * allonge nettement les câbles est écarté. À gain égal, ce sont les moins reliés qui bougent.
 */
function parEchanges(schema: Schema, page: string | undefined, libres: Equipement[]): Map<string, Point> {
  const places = new Map(libres.map((e) => [e.id, e.position]));
  const prepare = preparer(schema, page);
  const ou = (e: Equipement) => places.get(e.id) ?? e.position;
  const compter = () => coutDe(lireLePlan(schema, page, places, prepare));
  const liens = new Map<string, number>();
  for (const t of prepare.traits) for (const id of [t.a.id, t.b.id]) liens.set(id, (liens.get(id) ?? 0) + 1);
  const longueurMax = longueurDe(prepare.traits, ou) * 1.15;
  let compte = compter();
  for (let tour = 0; tour < 40 && compte > 0; tour++) {
    let meilleur: { a: string; b: string; compte: number; poids: number } | null = null;
    for (const [rang, x] of libres.entries()) {
      for (const y of libres.slice(rang + 1)) {
        if (rangDe(x) !== rangDe(y)) continue;
        const [px, py] = [places.get(x.id) as Point, places.get(y.id) as Point];
        places.set(x.id, py).set(y.id, px);
        const essai = compter();
        const poids = (liens.get(x.id) ?? 0) + (liens.get(y.id) ?? 0);
        const mieux = !meilleur || essai < meilleur.compte || (essai === meilleur.compte && poids < meilleur.poids);
        if (essai < compte && mieux && longueurDe(prepare.traits, ou) <= longueurMax) meilleur = { a: x.id, b: y.id, compte: essai, poids };
        places.set(x.id, px).set(y.id, py);
      }
    }
    if (!meilleur) break;
    const [pa, pb] = [places.get(meilleur.a) as Point, places.get(meilleur.b) as Point];
    places.set(meilleur.a, pb).set(meilleur.b, pa);
    compte = meilleur.compte;
  }
  return places;
}

/**
 * Range comme on dessine un réseau : un niveau par rang (l'extérieur en haut, puis la sortie, le pare-feu, les cœurs
 * côte à côte, les switches, les serveurs, les postes), chaque niveau centré sous le précédent. Dans un niveau, chacun
 * se place sous la moyenne de ses voisins : les jumeaux se retrouvent côte à côte, et les câbles descendent en éventail.
 * L'ordre de départ est celui du plan, de gauche à droite : ce qui était à gauche y reste autant que possible.
 */
function parNiveaux(schema: Schema, page: string | undefined, libres: Equipement[]): Map<string, Point> {
  const prepare = preparer(schema, page);
  const ids = new Set(libres.map((e) => e.id));
  const voisins = new Map<string, string[]>(libres.map((e) => [e.id, []]));
  for (const t of prepare.traits) {
    if (!ids.has(t.a.id) || !ids.has(t.b.id)) continue;
    voisins.get(t.a.id)?.push(t.b.id);
    voisins.get(t.b.id)?.push(t.a.id);
  }
  const rangs = [...new Set(libres.map(rangDe))].sort((x, y) => x - y);
  const niveaux = rangs.map((r) => libres.filter((e) => rangDe(e) === r).sort((x, y) => x.position.x - y.position.x || x.position.y - y.position.y));
  const milieu = (Math.min(...libres.map((e) => e.position.x)) + Math.max(...libres.map((e) => e.position.x))) / 2;
  const haut = Math.min(...libres.map((e) => e.position.y));

  const placer = (): Map<string, Point> => {
    const places = new Map<string, Point>();
    let y = haut;
    for (const niveau of niveaux) {
      for (let debut = 0; debut < niveau.length; debut += PAR_RANGEE) {
        const rangee = niveau.slice(debut, debut + PAR_RANGEE);
        // Une rangée de suite se décale d'un demi-pas : les câbles de la suivante passent entre ses équipements.
        const quinconce = (debut / PAR_RANGEE) % 2 === 1 ? PAS_X / 2 : 0;
        rangee.forEach((e, k) => places.set(e.id, { x: Math.round(milieu + quinconce + (k - (rangee.length - 1) / 2) * PAS_X), y: Math.round(y) }));
        y += PAS_Y;
      }
    }
    return places;
  };

  let places = placer();
  let meilleur = { places, ordre: niveaux.map((n) => [...n]), cout: coutDe(lireLePlan(schema, page, places, prepare)) };
  for (let tour = 0; tour < 8 && meilleur.cout > 0; tour++) {
    // Un passage vers le bas, puis vers le haut : chaque niveau se range sous (ou sur) la moyenne de ses voisins.
    const ordre = tour % 2 === 0 ? niveaux.map((_, k) => k) : niveaux.map((_, k) => niveaux.length - 1 - k);
    for (const k of ordre) {
      const niveau = niveaux[k] as Equipement[];
      const cible = new Map(
        niveau.map((e, rang) => {
          const xs = (voisins.get(e.id) ?? []).map((v) => (places.get(v) as Point).x);
          return [e.id, xs.length > 0 ? xs.reduce((x, y) => x + y, 0) / xs.length + rang / 1000 : (places.get(e.id) as Point).x] as const;
        }),
      );
      niveau.sort((x, y) => (cible.get(x.id) as number) - (cible.get(y.id) as number));
      places = placer();
    }
    const cout = coutDe(lireLePlan(schema, page, places, prepare));
    if (cout < meilleur.cout) meilleur = { places, ordre: niveaux.map((n) => [...n]), cout };
  }
  // Ce qu'un flux, une administration ou une authentification relie dans un même niveau se met côte à côte, si les câbles
  // n'y perdent rien : la flèche reste courte et ne passe sur personne.
  meilleur.ordre.forEach((ordre, k) => (niveaux[k] = [...ordre]));
  for (const r of schema.relations) {
    if (!RELATIONS_DE_SERVICE.has(r.genre) || r.de === r.vers) continue;
    const k = niveaux.findIndex((n) => n.some((e) => e.id === r.de));
    const niveau = niveaux[k];
    const [de, vers] = [niveau?.findIndex((e) => e.id === r.de) ?? -1, niveau?.findIndex((e) => e.id === r.vers) ?? -1];
    if (!niveau || vers < 0 || Math.abs(de - vers) === 1) continue;
    const avant = [...niveau];
    const [bouge] = niveau.splice(vers, 1) as [Equipement];
    const ancre = niveau.findIndex((e) => e.id === r.de);
    niveau.splice(vers > de ? ancre + 1 : ancre, 0, bouge);
    const essai = placer();
    const cout = coutDe(lireLePlan(schema, page, essai, prepare));
    if (cout <= meilleur.cout) meilleur = { places: essai, ordre: niveaux.map((n) => [...n]), cout };
    else niveaux[k] = avant;
  }
  return ecarterDesObstacles(schema, page, libres, meilleur.places);
}

/** Ce qui ne bouge pas (une zone, un équipement verrouillé) garde sa place : le plan rangé se pose à côté, pas dessus. */
export function ecarterDesObstacles(schema: Schema, page: string | undefined, libres: Equipement[], places: Map<string, Point>): Map<string, Point> {
  const ids = new Set(libres.map((e) => e.id));
  const marge = 70;
  const obstacles = [
    ...schema.groupes
      .filter((g) => page === undefined || (g.page ?? "") === page || g.page === undefined)
      .map((g) => ({ x0: g.position.x, y0: g.position.y, x1: g.position.x + g.taille.largeur, y1: g.position.y + g.taille.hauteur })),
    ...schema.equipements
      .filter((e) => !ids.has(e.id) && (page === undefined || (pageDeLObjet(schema, e.id) ?? "") === page))
      .map((e) => ({ x0: e.position.x, y0: e.position.y, x1: e.position.x, y1: e.position.y })),
  ];
  const points = [...places.values()];
  const touches = (dx: number, dy: number) =>
    obstacles.filter((o) => points.some((p) => p.x + dx > o.x0 - marge && p.x + dx < o.x1 + marge && p.y + dy > o.y0 - marge && p.y + dy < o.y1 + marge));
  const genants = touches(0, 0);
  if (genants.length === 0) return places;
  // Le plus court des quatre chemins qui dégagent tout : à droite, à gauche, en dessous, au-dessus.
  const [gauche, droite] = [Math.min(...points.map((p) => p.x)), Math.max(...points.map((p) => p.x))];
  const [haut, bas] = [Math.min(...points.map((p) => p.y)), Math.max(...points.map((p) => p.y))];
  const pas = marge + 20;
  const chemins = [
    { dx: Math.max(...genants.map((o) => o.x1)) + pas - gauche, dy: 0 },
    { dx: Math.min(...genants.map((o) => o.x0)) - pas - droite, dy: 0 },
    { dx: 0, dy: Math.max(...genants.map((o) => o.y1)) + pas - haut },
    { dx: 0, dy: Math.min(...genants.map((o) => o.y0)) - pas - bas },
  ]
    .filter((c) => touches(c.dx, c.dy).length === 0)
    .sort((x, y) => Math.abs(x.dx) + Math.abs(x.dy) - Math.abs(y.dx) - Math.abs(y.dy));
  const choisi = chemins[0];
  // Rien ne dégage tout d'un seul pas : le plan rangé reste où il est, l'aperçu en tirets le montre avant d'appliquer.
  if (!choisi) return places;
  return new Map([...places].map(([id, p]) => [id, { x: Math.round(p.x + choisi.dx), y: Math.round(p.y + choisi.dy) }]));
}

/**
 * Une disposition d'une page qui se lit mieux. « peu » échange des places entre équipements de même rang, le moins
 * possible ; « niveaux » range tout par rangs, comme on dessine un réseau. Le but n'est pas zéro croisement : les
 * croisements entre liens redondants sont laissés, seuls ceux qui gênent comptent. Seules les places changent : ni les
 * liens, ni les noms. Un équipement verrouillé ou rangé dans une zone garde sa place. Rien : rien ne bouge, ou la
 * lecture n'y gagne pas.
 */
export function proposerDisposition(schema: Schema, page: string | undefined, facon: FaconDeRanger = "peu"): Disposition | null {
  const libres = libresDe(schema, page);
  if (libres.length < 3) return null;
  const genes = (places?: ReadonlyMap<string, Point>) => {
    const l = genesDe(schema, page, places);
    return { compte: l.croisements + l.survols, laisses: l.redondants };
  };
  const avant = genes().compte;
  const places = facon === "peu" && libres.length <= ECHANGES_MAX ? parEchanges(schema, page, libres) : parNiveaux(schema, page, libres);
  const bouges = new Map<string, Point>();
  for (const e of libres) {
    const place = places.get(e.id) as Point;
    if (Math.abs(place.x - e.position.x) > 1 || Math.abs(place.y - e.position.y) > 1) bouges.set(e.id, { x: place.x, y: place.y });
  }
  const apres = genes(bouges);
  if (bouges.size === 0 || apres.compte > avant || (facon === "peu" && apres.compte >= avant)) return null;
  return { places: bouges, avant, apres: apres.compte, laisses: apres.laisses, libres: libres.length };
}

/** Applique une disposition : les équipements vont à leur place, rien d'autre ne change. Rend le nombre d'équipements déplacés. */
export function appliquerDisposition(schema: Schema, places: ReadonlyMap<string, Point>): number {
  let nombre = 0;
  for (const e of schema.equipements) {
    const place = places.get(e.id);
    if (!place || e.verrou) continue;
    e.position = { x: place.x, y: place.y };
    nombre++;
  }
  return nombre;
}

/** « 9 équipements déplacés, aucun lien changé. » */
export const texteDeLaDisposition = (nombre: number): string =>
  `${nombre} équipement${nombre > 1 ? "s" : ""} déplacé${nombre > 1 ? "s" : ""}, aucun lien changé.`;

/**
 * Ce que la revue écrit sur le plan pour le niveau 3 (52C) : sous chaque équipement, l'adresse en cause ; et les câbles
 * dont les deux bouts ne sont pas dans le même sous-réseau, à épaissir.
 */
export function alertesDuPlan(points: readonly PointDeRevue[]): { adresses: Map<string, string>; liens: Set<string>; chemins: Set<string>; cibles: Set<string> } {
  const adresses = new Map<string, string>();
  const liens = new Set<string>();
  // 52B : le chemin d'un flux exposé en pointillés d'alerte, sa cible entourée.
  const chemins = new Set<string>();
  const cibles = new Set<string>();
  for (const p of points) {
    for (const a of p.adresses ?? []) if (!adresses.has(a.objet)) adresses.set(a.objet, a.texte);
    if (p.genre === "sous-reseaux" && p.objets[0]) liens.add(p.objets[0]);
    for (const l of p.chemin ?? []) chemins.add(l);
    if (p.critique && p.objets[0]) cibles.add(p.objets[0]);
  }
  return { adresses, liens, chemins, cibles };
}
