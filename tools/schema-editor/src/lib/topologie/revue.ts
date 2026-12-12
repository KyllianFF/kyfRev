// La revue d'un schéma (rangée 47C) : des points de vigilance, en trois familles. La cohérence (adresses en double,
// masques, VLAN) et une part de la lisibilité (câbles qui se croisent, équipements qui se chevauchent) se calculent ici,
// sans assistant ; le jugement (sécurité, lisibilité d'ensemble) vient de l'assistant, à qui ne part qu'une description :
// noms, types, adresses, VLAN et liens. Rien n'est modifié tout seul : un point se montre, se corrige à la main ou s'ignore.

import { definition } from "./catalogue";
import { type Constat, diagnostiquer } from "./diagnostic";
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
  /** L'équipement ou le lien dont une propriété est à changer, quand la correction est sûre et simple. */
  corriger?: string;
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

/** Au-delà, les croisements ne se comptent plus un à un : un plan aussi emmêlé se range d'un coup. */
const CROISEMENTS_MAX = 6;

/** La lisibilité qui se calcule : des équipements l'un sur l'autre, des câbles qui se croisent sur la même page. */
function lisibilite(schema: Schema): PointDeRevue[] {
  const points: PointDeRevue[] = [];
  const pages = new Map(schema.equipements.map((e) => [e.id, pageDeLObjet(schema, e.id) ?? ""]));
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
  // Un câble entre deux équipements, vu comme la droite qui les joint ; plusieurs câbles entre les mêmes n'en font qu'un.
  const traits = new Map<string, { lien: Lien; a: Equipement; b: Equipement }>();
  for (const lien of schema.liens) {
    const [a, b] = [equipementDe(schema, lien.a.equipement), equipementDe(schema, lien.b.equipement)];
    if (!a || !b || a.id === b.id || pages.get(a.id) !== pages.get(b.id)) continue;
    const cle = [a.id, b.id].sort().join("|");
    if (!traits.has(cle)) traits.set(cle, { lien, a, b });
  }
  const liste = [...traits.values()];
  const croisements: PointDeRevue[] = [];
  for (const [rang, x] of liste.entries()) {
    for (const y of liste.slice(rang + 1)) {
      if (pages.get(x.a.id) !== pages.get(y.a.id)) continue;
      if (new Set([x.a.id, x.b.id, y.a.id, y.b.id]).size < 4) continue;
      if (!seCroisent(x.a.position, x.b.position, y.a.position, y.b.position)) continue;
      croisements.push({
        cle: cleDe("calcul", "croisement", ...[x.lien.id, y.lien.id].sort()),
        famille: "lisibilite",
        titre: `Le câble ${x.a.nom} ↔ ${x.b.nom} croise ${y.a.nom} ↔ ${y.b.nom}`,
        detail: "Deux câbles qui se croisent se suivent mal du regard : déplacez un équipement, ou rangez le plan.",
        objets: [x.lien.id, y.lien.id],
        source: "calcul",
      });
    }
  }
  if (croisements.length > CROISEMENTS_MAX) {
    points.push({
      cle: cleDe("calcul", "croisements"),
      famille: "lisibilite",
      titre: `${croisements.length} croisements de câbles`,
      detail: "Le plan est emmêlé : « Proposer une disposition » le range par niveaux, sans toucher aux liens.",
      objets: [],
      source: "calcul",
    });
  } else {
    points.push(...croisements);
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

// --- « Proposer une disposition » -----------------------------------------------------------------------------------------

/** L'écart entre deux équipements d'un même niveau, et entre deux niveaux. */
const PAS_X = 180;
const PAS_Y = 150;

export type Disposition = {
  /** Les nouvelles places, par équipement ; seuls ceux qui bougent y sont. */
  places: Map<string, Point>;
  /** Le plan rangé, pour l'aperçu : tous les équipements de la page, et les câbles entre eux. */
  apercu: { points: { id: string; x: number; y: number; bouge: boolean }[]; traits: [Point, Point][] };
};

/**
 * Une disposition rangée d'une page : par niveaux depuis l'équipement le plus relié, chaque niveau centré sous le
 * précédent, dans l'ordre de ses voisins du dessus. Seules les places changent : ni les liens, ni les noms. Un équipement
 * verrouillé ou rangé dans une zone garde sa place. Rien à ranger (moins de trois équipements libres) : rien.
 */
export function proposerDisposition(schema: Schema, page: string | undefined): Disposition | null {
  const surLaPage = schema.equipements.filter((e) => page === undefined || (pageDeLObjet(schema, e.id) ?? "") === page);
  const enZone = new Set(schema.groupes.flatMap((g) => g.membres));
  const libres = surLaPage.filter((e) => !e.verrou && !enZone.has(e.id));
  if (libres.length < 3) return null;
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
  // Les racines : la plus reliée d'abord, la plus haute sur le plan à égalité.
  const racines = [...libres].sort((a, b) => degre(b.id) - degre(a.id) || a.position.y - b.position.y || parPlace(a, b));
  const gauche = Math.min(...libres.map((e) => e.position.x));
  const haut = Math.min(...libres.map((e) => e.position.y));
  const places = new Map<string, Point>();
  let depart = gauche;
  for (const racine of racines) {
    if (places.has(racine.id)) continue;
    // Les niveaux de ce morceau du réseau, en largeur d'abord.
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
    const largeur = Math.max(...niveaux.map((n) => n.length));
    niveaux.forEach((niveau, n) => {
      const debut = depart + ((largeur - niveau.length) * PAS_X) / 2;
      niveau.forEach((id, k) => places.set(id, { x: Math.round(debut + k * PAS_X), y: Math.round(haut + n * PAS_Y) }));
    });
    depart += largeur * PAS_X;
  }
  const bouges = new Map<string, Point>();
  for (const e of libres) {
    const place = places.get(e.id) as Point;
    if (Math.abs(place.x - e.position.x) > 1 || Math.abs(place.y - e.position.y) > 1) bouges.set(e.id, place);
  }
  if (bouges.size === 0) return null;
  const placeDe = (e: Equipement) => bouges.get(e.id) ?? e.position;
  const traits: [Point, Point][] = [];
  const surPage = new Set(surLaPage.map((e) => e.id));
  for (const l of schema.liens) {
    const [a, b] = [equipementDe(schema, l.a.equipement), equipementDe(schema, l.b.equipement)];
    if (a && b && a.id !== b.id && surPage.has(a.id) && surPage.has(b.id)) traits.push([placeDe(a), placeDe(b)]);
  }
  return {
    places: bouges,
    apercu: { points: surLaPage.map((e) => ({ id: e.id, ...placeDe(e), bouge: bouges.has(e.id) })), traits },
  };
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
