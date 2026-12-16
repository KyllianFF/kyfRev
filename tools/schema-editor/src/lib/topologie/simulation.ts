// Simuler une panne (rangée 52D) : un équipement ou un câble tombe, et l'on voit ce qui tombe avec lui. Rien n'est écrit
// dans le schéma : c'est un calcul, que le plan montre en calque.
//
// « Coupé » (choix D1) veut dire sans chemin de câbles vers l'extérieur (Internet, opérateur, service cloud), plus ce
// qui est hébergé par un hôte tombé ou coupé. Sans extérieur sur la page, c'est le chemin vers le cœur qui compte ; sans
// cœur non plus, le plus gros morceau du réseau qui reste.

import type { Relation, Schema } from "./modele";
import { RELATIONS_DE_SERVICE } from "./modele";
import { coeurDe } from "./securiser";

const actif = (x: { statut: string }) => x.statut !== "prevu" && x.statut !== "indisponible" && x.statut !== "hors-service";
const DEHORS = new Set(["internet", "reseau-operateur", "cloud"]);

/** Ce que la simulation compare : l'extérieur, à défaut le cœur, à défaut le reste du réseau. */
export type Repere = "exterieur" | "coeur" | "reste";

export type Simulation = {
  /** Ce qu'on a mis en panne : des équipements, des câbles. */
  pannes: string[];
  /** Les équipements que la panne coupe, sans ceux qu'on a mis en panne ; dans l'ordre du schéma. */
  coupes: string[];
  /** Parmi eux, ceux qui s'arrêtent avec leur hôte. */
  heberges: string[];
  /** Les câbles morts : ceux qu'on a coupés, et ceux des équipements en panne. */
  cables: string[];
  /** Les relations de services (rangée 50) qui ne passent plus. */
  flux: Relation[];
  repere: Repere;
  /** Les noms de ce qui sert de repère : « Internet 1 », ou le cœur. */
  vers: string[];
};

export type Etat = { vivants: Set<string>; arretes: Set<string>; morceau: Map<string, number> };

export function contexteDe(schema: Schema) {
  const equipements = schema.equipements.filter(actif);
  const ids = new Set(equipements.map((e) => e.id));
  const liens = schema.liens.filter((l) => actif(l) && ids.has(l.a.equipement) && ids.has(l.b.equipement) && l.a.equipement !== l.b.equipement);
  const hotes = new Map<string, string[]>();
  for (const r of schema.relations) {
    if (r.genre !== "hebergement" || !actif(r) || !ids.has(r.de) || !ids.has(r.vers)) continue;
    hotes.set(r.vers, [...(hotes.get(r.vers) ?? []), r.de]);
  }
  const dehors = equipements.filter((e) => DEHORS.has(e.type));
  const coeur = dehors.length === 0 ? coeurDe(schema) : null;
  const sources = dehors.length > 0 ? dehors : coeur && ids.has(coeur.id) ? [coeur] : [];
  const repere: Repere = dehors.length > 0 ? "exterieur" : sources.length > 0 ? "coeur" : "reste";
  return { equipements, liens, hotes, sources, repere };
}
export type Contexte = ReturnType<typeof contexteDe>;

/** L'état du réseau une fois ces éléments tombés : qui vit encore, et dans quel morceau de câbles. */
export function etatDe({ equipements, liens, hotes, sources, repere }: Contexte, pannes: ReadonlySet<string>): Etat {
  // Tombé : mis en panne, ou hébergé par des hôtes tous tombés.
  const arretes = new Set(equipements.filter((e) => pannes.has(e.id)).map((e) => e.id));
  for (let change = true; change; ) {
    change = false;
    for (const [id, de] of hotes) {
      if (!arretes.has(id) && de.every((h) => arretes.has(h))) change = arretes.add(id) !== null;
    }
  }
  const voisins = new Map<string, string[]>(equipements.map((e) => [e.id, []]));
  for (const l of liens) {
    const [a, b] = [l.a.equipement, l.b.equipement];
    if (pannes.has(l.id) || arretes.has(a) || arretes.has(b)) continue;
    voisins.get(a)?.push(b);
    voisins.get(b)?.push(a);
  }
  // Les morceaux du réseau câblé qui reste.
  const morceau = new Map<string, number>();
  const tailles: number[] = [];
  for (const e of equipements) {
    if (arretes.has(e.id) || morceau.has(e.id)) continue;
    const numero = tailles.length;
    const file = [e.id];
    morceau.set(e.id, numero);
    for (let i = 0; i < file.length; i++) {
      for (const v of voisins.get(file[i] as string) ?? []) {
        if (!morceau.has(v)) {
          morceau.set(v, numero);
          file.push(v);
        }
      }
    }
    tailles.push(file.length);
  }
  const bons =
    repere === "reste"
      ? new Set(tailles.length > 0 ? [tailles.indexOf(Math.max(...tailles))] : [])
      : new Set(sources.flatMap((s) => (morceau.has(s.id) ? [morceau.get(s.id) as number] : [])));
  const vivants = new Set(equipements.filter((e) => !arretes.has(e.id) && bons.has(morceau.get(e.id) ?? -1)).map((e) => e.id));
  // Une machine hébergée sans câble à elle vit par son hôte.
  for (let change = true; change; ) {
    change = false;
    for (const [id, de] of hotes) {
      if (!vivants.has(id) && !arretes.has(id) && de.some((h) => vivants.has(h))) change = vivants.add(id) !== null;
    }
  }
  return { vivants, arretes, morceau };
}

/** Deux équipements se joignent : aucun n'est tombé, et un chemin de câbles les relie, par leur hôte au besoin. */
function seJoignent({ hotes }: Contexte, etat: Etat, a: string, b: string): boolean {
  const ancre = (id: string, vus = new Set<string>()): number | undefined => {
    if (etat.arretes.has(id) || vus.has(id)) return undefined;
    vus.add(id);
    const ici = etat.morceau.get(id);
    for (const h of hotes.get(id) ?? []) {
      const par = ancre(h, vus);
      if (par !== undefined) return par;
    }
    return ici;
  };
  if (etat.arretes.has(a) || etat.arretes.has(b)) return false;
  const [ma, mb] = [ancre(a), ancre(b)];
  return etat.morceau.get(a) === etat.morceau.get(b) || (ma !== undefined && ma === mb);
}

function simulerDans(schema: Schema, contexte: Contexte, avant: Etat, demandees: readonly string[]): Simulation {
  const connus = new Set([...contexte.equipements.map((e) => e.id), ...contexte.liens.map((l) => l.id)]);
  const pannes = [...new Set(demandees)].filter((id) => connus.has(id));
  const apres = etatDe(contexte, new Set(pannes));
  const tombes = new Set(pannes);
  const coupes = contexte.equipements.filter((e) => !tombes.has(e.id) && avant.vivants.has(e.id) && !apres.vivants.has(e.id)).map((e) => e.id);
  const ids = new Set(contexte.equipements.map((e) => e.id));
  return {
    pannes,
    coupes,
    heberges: coupes.filter((id) => apres.arretes.has(id)),
    cables: contexte.liens.filter((l) => tombes.has(l.id) || tombes.has(l.a.equipement) || tombes.has(l.b.equipement)).map((l) => l.id),
    flux: schema.relations.filter(
      (r) =>
        RELATIONS_DE_SERVICE.has(r.genre) &&
        actif(r) &&
        ids.has(r.de) &&
        ids.has(r.vers) &&
        seJoignent(contexte, avant, r.de, r.vers) &&
        !seJoignent(contexte, apres, r.de, r.vers),
    ),
    repere: contexte.repere,
    vers: contexte.sources.map((s) => s.nom),
  };
}

/** Ce que coupe la panne de ces éléments (équipements ou câbles) ; un identifiant inconnu ou inactif est laissé. */
export function simuler(schema: Schema, pannes: readonly string[]): Simulation {
  const contexte = contexteDe(schema);
  return simulerDans(schema, contexte, etatDe(contexte, new Set()), pannes);
}

export type PointUnique = { id: string; nom: string; coupes: number; flux: number };

/**
 * Chaque équipement mis en panne tour à tour : ceux dont la panne coupe quelque chose, du plus grave au moins grave, et
 * le nombre de ceux qui ne coupent rien. L'extérieur ne s'essaie pas : sa panne n'est pas celle du site.
 */
export function pointsUniques(schema: Schema): { points: PointUnique[]; sansEffet: number } {
  const contexte = contexteDe(schema);
  const avant = etatDe(contexte, new Set());
  const essais = contexte.equipements
    .filter((e) => !DEHORS.has(e.type))
    .map((e) => {
      const s = simulerDans(schema, contexte, avant, [e.id]);
      return { id: e.id, nom: e.nom, coupes: s.coupes.length, flux: s.flux.length };
    });
  const points = essais.filter((p) => p.coupes + p.flux > 0).sort((a, b) => b.coupes - a.coupes || b.flux - a.flux);
  return { points, sansEffet: essais.length - points.length };
}

const liste = (noms: readonly string[], max = 3) =>
  noms.length <= max ? noms.join(", ") : `${noms.slice(0, max).join(", ")} et ${noms.length - max} autre${noms.length - max > 1 ? "s" : ""}`;

export type CarteDePanne = { genre: "heberges" | "coupes" | "flux" | "rien"; nombre: number; titre: string; detail: string; objets: string[] };

/** Les cartes du volet : ce qui s'arrête avec son hôte, ce qui perd son chemin, les flux coupés ; ou « rien ». */
export function cartesDeLaPanne(schema: Schema, s: Simulation): CarteDePanne[] {
  const nom = (id: string) => schema.equipements.find((e) => e.id === id)?.nom ?? schema.liens.find((l) => l.id === id)?.nom ?? "ce câble";
  const tombes = s.pannes.filter((id) => schema.equipements.some((e) => e.id === id)).map(nom);
  const arretes = new Set(s.heberges);
  const isoles = s.coupes.filter((id) => !arretes.has(id));
  const but = s.repere === "exterieur" ? liste(s.vers, 2) : s.repere === "coeur" ? `le cœur (${liste(s.vers, 1)})` : "le reste du réseau";
  const cartes: CarteDePanne[] = [];
  if (s.heberges.length > 0) {
    const n = s.heberges.length;
    cartes.push({
      genre: "heberges",
      nombre: n,
      titre: `${liste(s.heberges.map(nom))} ${n > 1 ? "s'arrêtent" : "s'arrête"}`,
      detail: `${n > 1 ? "Hébergées" : "Hébergée"} par ${tombes.length > 0 ? liste(tombes) : "un hôte coupé"}, sans autre hôte.`,
      objets: s.heberges,
    });
  }
  if (isoles.length > 0) {
    const n = isoles.length;
    cartes.push({
      genre: "coupes",
      nombre: n,
      titre: `${liste(isoles.map(nom))} ${n > 1 ? "perdent" : "perd"} ${n > 1 ? "leur" : "son"} chemin vers ${but}`,
      detail: `Plus aucun câble en service ne ${n > 1 ? "les" : "le"} relie à ${but}.`,
      objets: isoles,
    });
  }
  if (s.coupes.length === 0 && s.pannes.length > 0) {
    cartes.push({
      genre: "rien",
      nombre: 0,
      titre: "Rien n'est coupé",
      detail: `Chaque équipement garde un chemin vers ${but} : la redondance tient.`,
      objets: [],
    });
  }
  if (s.pannes.length > 0) {
    const n = s.flux.length;
    cartes.push({
      genre: "flux",
      nombre: n,
      titre: n === 0 ? "Aucun flux coupé" : `${n} flux coupé${n > 1 ? "s" : ""}`,
      detail: n === 0 ? "Aucune relation de services ne passe par là." : s.flux.map((r) => `${r.nom ? `« ${r.nom} » : ` : ""}${nom(r.de)} → ${nom(r.vers)}`).join(" ; "),
      objets: [...new Set(s.flux.flatMap((r) => [r.de, r.vers]))],
    });
  }
  return cartes;
}

/** La ligne du bandeau : « ESXi 1 en panne · 3 équipements coupés · 0 flux ». */
export function resumeDeLaPanne(schema: Schema, s: Simulation): string {
  if (s.pannes.length === 0) return "Cliquez un équipement ou un câble pour le mettre en panne.";
  const noms = s.pannes.map((id) => schema.equipements.find((e) => e.id === id)?.nom ?? "un câble");
  const coupes = s.coupes.length === 0 ? "rien n'est coupé" : `${s.coupes.length} équipement${s.coupes.length > 1 ? "s" : ""} coupé${s.coupes.length > 1 ? "s" : ""}`;
  return `${liste(noms)} en panne · ${coupes} · ${s.flux.length} flux`;
}
