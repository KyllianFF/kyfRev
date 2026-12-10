// La revue d'un schéma (rangée 47C) : des points de vigilance, en trois familles. La cohérence (adresses en double,
// masques, VLAN) et une part de la lisibilité (câbles qui se croisent, équipements qui se chevauchent) se calculent ici,
// sans assistant ; le jugement (sécurité, lisibilité d'ensemble) vient de l'assistant, à qui ne part qu'une description :
// noms, types, adresses, VLAN et liens. Rien n'est modifié tout seul : un point se montre, se corrige à la main ou s'ignore.

import { definition } from "./catalogue";
import { type Constat, diagnostiquer, type GenreConstat } from "./diagnostic";
import { CLE_REVUE_MAX as CLE_MAX, lireIgnores } from "./format";
import type { Equipement, Lien, Point, Schema } from "./modele";
import { equipementDe, interfaceDe, TAILLES_EQUIPEMENT } from "./modele";
import { pageDeLObjet } from "./pages";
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
  /** Des câbles se croisent : « Corriger » propose une disposition (49B). */
  ranger?: true;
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
  passerelle: "Une passerelle hors du réseau de l'équipement ne peut pas être jointe.",
  "vlan-differents": "Les deux bouts d'un câble portent les mêmes VLAN, sinon le trafic se perd d'un côté.",
  "vlan-trunk": "Le VLAN sert de part et d'autre : sans lui dans le trunk, les deux côtés ne se voient pas.",
  vitesse: "Deux ports reliés négocient la même vitesse.",
  support: "Le support du câble ne va pas sur ce genre de port.",
  "interface-desactivee": "Un câble branché sur une interface désactivée ne porte rien.",
};

/** La cohérence : ce que le diagnostic du schéma relève déjà, hors structure et informations manquantes. */
function coherence(schema: Schema): PointDeRevue[] {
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

/** La lisibilité qui se calcule : des équipements l'un sur l'autre, des câbles qui se croisent sur la même page. */
function lisibilite(schema: Schema): PointDeRevue[] {
  const points: PointDeRevue[] = [];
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
  const croisees = pairesCroisees(traitsDe(schema, pages), pages);
  const premiere = croisees[0];
  if (premiere) {
    const n = croisees.length;
    points.push({
      cle: cleDe("calcul", "croisements"),
      famille: "lisibilite",
      titre: `${n} croisement${n > 1 ? "s" : ""} de câbles`,
      detail: `${premiere[0].a.nom} ↔ ${premiere[0].b.nom} croise ${premiere[1].a.nom} ↔ ${premiere[1].b.nom}${n > 1 ? ", entre autres" : ""}. Des câbles qui se croisent se suivent mal du regard.`,
      objets: [premiere[0].lien.id, premiere[1].lien.id],
      ranger: true,
      source: "calcul",
    });
  }
  return points;
}

/** Les points que l'éditeur calcule seul, cohérence d'abord. */
export const pointsCalcules = (schema: Schema): PointDeRevue[] => [...coherence(schema), ...lisibilite(schema)];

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
  const tous = [...juges, ...pointsCalcules(schema)].sort((a, b) => ordre.indexOf(a.famille) - ordre.indexOf(b.famille));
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
export function numerosDuPlan(points: readonly PointDeRevue[]): { objet: string; numero: number; titre: string }[] {
  const poses = new Map<string, { objet: string; numero: number; titre: string }>();
  points.forEach((p, rang) => {
    const objet = p.objets[0];
    if (objet && !poses.has(objet)) poses.set(objet, { objet, numero: rang + 1, titre: `${rang + 1} : ${p.titre}` });
  });
  return [...poses.values()];
}

// --- Ce qui part à l'assistant --------------------------------------------------------------------------------------------

const une = (texte: string | undefined) => (texte ?? "").replace(/\s+/g, " ").trim();

/**
 * La description d'un schéma pour l'assistant : les noms, les types, les adresses, les VLAN et les liens, chaque élément
 * sous son identifiant entre crochets. Ni les notes, ni l'inventaire, ni les numéros de série, ni les configurations.
 */
export function decrireSchema(schema: Schema): { texte: string; elements: string[] } {
  const lignes: string[] = [];
  if (schema.equipements.length > 0) lignes.push("Équipements :");
  for (const e of schema.equipements) {
    const adresses = new Set<string>();
    if (e.gestion?.adresse) adresses.add(une(e.gestion.adresse));
    for (const i of e.interfaces) for (const a of i.adresses) adresses.add(a.prefixe === undefined ? une(a.adresse) : `${une(a.adresse)}/${a.prefixe}`);
    const morceaux = [`- [${e.id}] ${une(e.nom)} (${definition(e.type).nom.toLowerCase()})`];
    if (une(e.role)) morceaux.push(`rôle : ${une(e.role)}`);
    if (adresses.size > 0) morceaux.push(`adresses : ${[...adresses].join(", ")}`);
    if (une(e.passerelle)) morceaux.push(`passerelle : ${une(e.passerelle)}`);
    lignes.push(morceaux.join(" ; "));
  }
  if (schema.vlans.length > 0) lignes.push("", "VLAN :");
  for (const v of schema.vlans) {
    lignes.push(`- VLAN ${v.numero} ${une(v.nom)}${v.sousReseaux.length > 0 ? ` : ${v.sousReseaux.map(une).join(", ")}` : ""}`);
  }
  if (schema.liens.length > 0) lignes.push("", "Liens :");
  for (const l of schema.liens) {
    const bout = (x: Lien["a"]) => {
      const { nonTague, tagues } = champsDe(configDuBout(schema, x));
      const vlan = [nonTague !== undefined ? `VLAN ${nonTague}` : "", tagues ? `tagués ${tagues}` : ""].filter(Boolean).join(", ");
      return `${une(equipementDe(schema, x.equipement)?.nom) || "?"} ${une(interfaceDe(schema, x)?.nom)}${vlan ? ` (${vlan})` : ""}`.trim();
    };
    lignes.push(`- [${l.id}] ${bout(l.a)} ↔ ${bout(l.b)} ; ${l.support.replaceAll("-", " ")}`);
  }
  if (schema.groupes.length > 0) lignes.push("", "Zones :");
  for (const g of schema.groupes) {
    const membres = g.membres.map((id) => une(equipementDe(schema, id)?.nom)).filter(Boolean);
    lignes.push(`- ${une(g.nom)} (${g.genre}) : ${membres.join(", ") || "vide"}`);
  }
  return { texte: lignes.join("\n"), elements: [...schema.equipements.map((e) => e.id), ...schema.liens.map((l) => l.id)] };
}

// --- La disposition qui défait les croisements (49B) ---------------------------------------------------------------------

/** L'écart entre deux équipements d'un même niveau, et entre deux niveaux. */
const PAS_X = 180;
const PAS_Y = 150;

/** Déplacer le moins d'équipements possible, ou tout ranger par niveaux. */
export type FaconDeRanger = "peu" | "niveaux";

export type Disposition = {
  /** Les nouvelles places, par équipement ; seuls ceux qui bougent y sont. */
  places: Map<string, Point>;
  /** Les croisements de la page, avant et après. */
  avant: number;
  apres: number;
  /** Les équipements de la page qui peuvent bouger. */
  libres: number;
};

/** Les équipements d'une page qui peuvent bouger : ni verrouillés, ni rangés dans une zone. */
function libresDe(schema: Schema, page: string | undefined): Equipement[] {
  const enZone = new Set(schema.groupes.flatMap((g) => g.membres));
  return schema.equipements.filter((e) => (page === undefined || (pageDeLObjet(schema, e.id) ?? "") === page) && !e.verrou && !enZone.has(e.id));
}

/** Au-delà, échanger les places deux à deux coûterait trop : le plan se range par niveaux. */
const ECHANGES_MAX = 40;

/**
 * Échange des places deux à deux, le meilleur échange d'abord, tant que des croisements disparaissent. À gain égal, ce
 * sont les équipements les moins reliés qui bougent : deux postes plutôt que deux switches.
 */
function parEchanges(schema: Schema, page: string | undefined, libres: Equipement[]): Map<string, Point> {
  const places = new Map(libres.map((e) => [e.id, e.position]));
  // Les câbles et les pages ne changent pas pendant les échanges : calculés une fois.
  const pages = pagesDe(schema);
  const traits = traitsDe(schema, pages).filter((t) => page === undefined || pages.get(t.a.id) === page);
  const compter = () => pairesCroisees(traits, pages, places).length;
  const liens = new Map<string, number>();
  for (const t of traits) for (const id of [t.a.id, t.b.id]) liens.set(id, (liens.get(id) ?? 0) + 1);
  let compte = compter();
  for (let tour = 0; tour < 40 && compte > 0; tour++) {
    let meilleur: { a: string; b: string; compte: number; poids: number } | null = null;
    for (const [rang, x] of libres.entries()) {
      for (const y of libres.slice(rang + 1)) {
        const [px, py] = [places.get(x.id) as Point, places.get(y.id) as Point];
        places.set(x.id, py).set(y.id, px);
        const essai = compter();
        const poids = (liens.get(x.id) ?? 0) + (liens.get(y.id) ?? 0);
        if (essai < compte && (!meilleur || essai < meilleur.compte || (essai === meilleur.compte && poids < meilleur.poids))) {
          meilleur = { a: x.id, b: y.id, compte: essai, poids };
        }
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

/** Range par niveaux depuis l'équipement le plus relié ; chaque niveau dans l'ordre de ses voisins du dessus. */
function parNiveaux(schema: Schema, libres: Equipement[]): Map<string, Point> {
  const ids = new Set(libres.map((e) => e.id));
  const voisins = new Map<string, Set<string>>(libres.map((e) => [e.id, new Set<string>()]));
  for (const l of schema.liens) {
    const [a, b] = [l.a.equipement, l.b.equipement];
    if (a === b || !ids.has(a) || !ids.has(b)) continue;
    voisins.get(a)?.add(b);
    voisins.get(b)?.add(a);
  }
  const degre = (id: string) => voisins.get(id)?.size ?? 0;
  const parPlace = (a: Equipement, b: Equipement) => a.position.x - b.position.x || a.position.y - b.position.y;
  const racines = [...libres].sort((a, b) => degre(b.id) - degre(a.id) || a.position.y - b.position.y || parPlace(a, b));
  const gauche = Math.min(...libres.map((e) => e.position.x));
  const haut = Math.min(...libres.map((e) => e.position.y));
  const places = new Map<string, Point>();
  let depart = gauche;
  for (const racine of racines) {
    if (places.has(racine.id)) continue;
    const niveaux: string[][] = [[racine.id]];
    const vus = new Set([racine.id]);
    for (let n = 0; n < niveaux.length; n++) {
      const suivant: string[] = [];
      for (const id of niveaux[n] as string[]) {
        const proches = [...(voisins.get(id) ?? [])].filter((v) => !vus.has(v));
        proches.sort((x, y) => parPlace(equipementDe(schema, x) as Equipement, equipementDe(schema, y) as Equipement));
        for (const v of proches) {
          vus.add(v);
          suivant.push(v);
        }
      }
      if (suivant.length > 0) niveaux.push(suivant);
    }
    // Chaque niveau se range sous ses voisins du dessus : la moyenne de leurs rangs.
    for (let n = 1; n < niveaux.length; n++) {
      const dessus = niveaux[n - 1] as string[];
      const rang = (id: string) => {
        const rangs = dessus.map((d, k) => (voisins.get(id)?.has(d) ? k : -1)).filter((k) => k >= 0);
        return rangs.length > 0 ? rangs.reduce((x, y) => x + y, 0) / rangs.length : dessus.length;
      };
      const ordre = new Map((niveaux[n] as string[]).map((id, k) => [id, rang(id) + k / 1000]));
      (niveaux[n] as string[]).sort((x, y) => (ordre.get(x) as number) - (ordre.get(y) as number));
    }
    const largeur = Math.max(...niveaux.map((n) => n.length));
    niveaux.forEach((niveau, n) => {
      const debut = depart + ((largeur - niveau.length) * PAS_X) / 2;
      niveau.forEach((id, k) => places.set(id, { x: Math.round(debut + k * PAS_X), y: Math.round(haut + n * PAS_Y) }));
    });
    depart += largeur * PAS_X;
  }
  return places;
}

/**
 * Une disposition d'une page qui défait des croisements. « peu » échange des places, le moins possible ; « niveaux » range
 * tout par niveaux, puis échange encore si des croisements restent. Seules les places changent : ni les liens, ni les
 * noms. Un équipement verrouillé ou rangé dans une zone garde sa place. Rien : rien ne bouge, ou rien n'y gagne.
 */
export function proposerDisposition(schema: Schema, page: string | undefined, facon: FaconDeRanger = "peu"): Disposition | null {
  const libres = libresDe(schema, page);
  if (libres.length < 3) return null;
  const avant = croisementsDe(schema, page);
  let places = facon === "peu" && libres.length <= ECHANGES_MAX ? parEchanges(schema, page, libres) : parNiveaux(schema, libres);
  if (facon === "niveaux" && libres.length <= ECHANGES_MAX && croisementsDe(schema, page, places) > 0) {
    // Les niveaux gardés, on échange encore deux à deux ce qui se croise.
    const ranges = libres.map((e) => ({ ...e, position: places.get(e.id) as Point }));
    const copie: Schema = { ...schema, equipements: schema.equipements.map((e) => ranges.find((r) => r.id === e.id) ?? e) };
    places = parEchanges(copie, page, ranges);
  }
  const bouges = new Map<string, Point>();
  for (const e of libres) {
    const place = places.get(e.id) as Point;
    if (Math.abs(place.x - e.position.x) > 1 || Math.abs(place.y - e.position.y) > 1) bouges.set(e.id, { x: place.x, y: place.y });
  }
  const apres = croisementsDe(schema, page, bouges);
  if (bouges.size === 0 || (facon === "peu" && apres >= avant)) return null;
  return { places: bouges, avant, apres, libres: libres.length };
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
