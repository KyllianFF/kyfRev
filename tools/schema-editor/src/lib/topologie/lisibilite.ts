// Lisibilité d'un plan dense (rangée 44) : les câbles d'un même agrégat lus comme un seul faisceau, ce qui
// est mis en évidence quand on survole ou choisit un câble ou un équipement, et le branchement d'un câble
// dit en clair. Rien ici ne touche au schéma enregistré : tout se calcule à l'affichage.

import type { Extremite, Lien, Relation, Schema } from "./modele";
import { equipementDe, interfaceDe, SUPPORTS } from "./modele";
import { agregatDe, champsDe, configDuBout, estTrunk, plages, vlanDAcces } from "./vlans";

/**
 * La clé du faisceau d'un câble : les câbles de mêmes agrégats entre deux mêmes équipements n'en font qu'un.
 * Un câble hors agrégat est seul dans le sien.
 */
export function cleDuFaisceau(schema: Pick<Schema, "agregats">, lien: Lien): string {
  const [a, b] = [agregatDe(schema, lien.a), agregatDe(schema, lien.b)];
  if (!a && !b) return `c:${lien.id}`;
  // Dans un sens ou dans l'autre : deux câbles tirés à l'envers l'un de l'autre restent du même faisceau.
  const bouts = [`${lien.a.equipement}:${a?.id ?? ""}`, `${lien.b.equipement}:${b?.id ?? ""}`].sort();
  return `a:${bouts.join("|")}`;
}

/** Les câbles du faisceau d'un câble, lui compris, dans l'ordre du schéma. */
export function cablesDuFaisceau(schema: Pick<Schema, "agregats">, liens: Lien[], lien: Lien): Lien[] {
  const cle = cleDuFaisceau(schema, lien);
  return liens.filter((l) => cleDuFaisceau(schema, l) === cle);
}

/** Ce que l'on survole ou que l'on a choisi : des câbles ou relations, des équipements. */
export type Foyer = { liens: string[]; equipements: string[] };

/**
 * Ce qui reste net quand un foyer est mis en évidence ; le reste du plan s'estompe.
 * `liens` : câbles et relations en évidence ; `accentues` : les équipements cerclés d'accent ;
 * `nets` : ceux qui gardent leur opacité (les accentués, et les voisins d'un équipement choisi).
 */
export type Evidence = { liens: Set<string>; accentues: Set<string>; nets: Set<string> };

/**
 * Un câble : tout son faisceau et ses deux équipements. Un équipement : ses câbles et relations, lui-même
 * accentué, ses voisins nets. Rien si le foyer est vide.
 */
export function enEvidence(
  schema: Pick<Schema, "agregats">,
  liens: Lien[],
  relations: Relation[],
  foyer: Foyer,
): Evidence | undefined {
  const evidence: Evidence = { liens: new Set(), accentues: new Set(), nets: new Set() };
  for (const id of foyer.liens) {
    const lien = liens.find((l) => l.id === id);
    if (lien) {
      for (const cable of cablesDuFaisceau(schema, liens, lien)) evidence.liens.add(cable.id);
      evidence.accentues.add(lien.a.equipement).add(lien.b.equipement);
      continue;
    }
    const relation = relations.find((r) => r.id === id);
    if (!relation) continue;
    evidence.liens.add(relation.id);
    evidence.accentues.add(relation.de).add(relation.vers);
  }
  for (const id of foyer.equipements) {
    evidence.accentues.add(id);
    for (const lien of liens) {
      if (lien.a.equipement !== id && lien.b.equipement !== id) continue;
      evidence.liens.add(lien.id);
      evidence.nets.add(lien.a.equipement).add(lien.b.equipement);
    }
    for (const relation of relations) {
      if (relation.de !== id && relation.vers !== id) continue;
      evidence.liens.add(relation.id);
      evidence.nets.add(relation.de).add(relation.vers);
    }
  }
  if (evidence.liens.size === 0 && evidence.accentues.size === 0) return undefined;
  for (const id of evidence.accentues) evidence.nets.add(id);
  return evidence;
}

/** Un bout de branchement : l'équipement, ses interfaces en plages, et son agrégat s'il en a un. */
export type BoutDeBranchement = { equipement: string; interfaces: string; agregat?: string };

/** Le branchement d'un câble ou de son faisceau, dit en clair (44B). « Source » est le bout A du câble. */
export type Branchement = {
  source: BoutDeBranchement;
  destination: BoutDeBranchement;
  /** « Trunk », « Access » ; rien si le câble n'a pas de réglage VLAN. */
  mode?: string;
  /** « natif 999 · tagués 100, 101, 102 », « VLAN 30 ». */
  vlans?: string;
  /** « 4 câbles · LACP · Cuivre (Ethernet) ». */
  precisions: string;
};

const nomDe = (schema: Schema, bout: Extremite) => equipementDe(schema, bout.equipement)?.nom || "Sans nom";

/** Le bout d'un faisceau du côté d'un équipement : ses interfaces, dans l'ordre des câbles. */
function boutDe(schema: Schema, cables: Lien[], equipement: string, reference: Extremite): BoutDeBranchement {
  const bouts = cables.map((c) => (c.a.equipement === equipement ? c.a : c.b));
  const agregat = agregatDe(schema, reference);
  // Un agrégat dit tous ses ports, même si un seul câble le représente au modèle.
  const interfaces = agregat
    ? agregat.membres.map((m) => interfaceDe(schema, { equipement, interface: m })?.nom)
    : bouts.map((b) => interfaceDe(schema, b)?.nom);
  return {
    equipement: nomDe(schema, reference),
    interfaces: plages(interfaces.filter((n): n is string => Boolean(n))),
    ...(agregat ? { agregat: agregat.nom } : {}),
  };
}

export function branchementDe(schema: Schema, liens: Lien[], id: string): Branchement | undefined {
  const lien = liens.find((l) => l.id === id);
  if (!lien) return undefined;
  const cables = cablesDuFaisceau(schema, liens, lien);
  const agregats = [agregatDe(schema, lien.a), agregatDe(schema, lien.b)];
  const ports = Math.max(cables.length, ...agregats.map((a) => a?.membres.length ?? 0));
  const acces = estTrunk(schema, lien) ? undefined : vlanDAcces(schema, lien);
  const mode = estTrunk(schema, lien) ? "Trunk" : acces !== undefined ? "Access" : undefined;
  let vlans: string | undefined;
  if (acces !== undefined) vlans = `VLAN ${acces}`;
  else if (mode === "Trunk") {
    const champs = [lien.a, lien.b].map((b) => champsDe(configDuBout(schema, b))).find((c) => c.nonTague !== undefined || c.tagues);
    vlans =
      [
        champs?.nonTague !== undefined ? `natif ${champs.nonTague}` : "",
        champs?.tagues ? `tagués ${champs.tagues.split(",").join(", ")}` : "",
      ]
        .filter(Boolean)
        .join(" · ") || undefined;
  }
  const protocole = agregats.some((a) => a?.mode === "lacp") ? "LACP" : agregats.some(Boolean) ? "Statique" : "";
  return {
    source: boutDe(schema, cables, lien.a.equipement, lien.a),
    destination: boutDe(schema, cables, lien.b.equipement, lien.b),
    ...(mode ? { mode } : {}),
    ...(vlans ? { vlans } : {}),
    precisions: [
      ports > 1 ? `${ports} câbles` : "1 câble",
      protocole,
      SUPPORTS.find((s) => s.valeur === lien.support)?.nom ?? "",
    ]
      .filter(Boolean)
      .join(" · "),
  };
}

const texteDuBout = (b: BoutDeBranchement) =>
  `${b.equipement} [${[b.interfaces, b.agregat].filter(Boolean).join(" · ")}]`;

/** Le branchement en une phrase, pour les lecteurs d'écran et l'infobulle. */
export const texteDuBranchement = (b: Branchement): string =>
  [
    `Source : ${texteDuBout(b.source)} ↔ Destination : ${texteDuBout(b.destination)}`,
    b.mode ? `Mode : ${b.mode}${b.vlans ? ` (${b.vlans})` : ""}` : "",
    b.precisions,
  ]
    .filter(Boolean)
    .join(" | ");

/** Le badge court d'un faisceau en densité « Épuré » : « Po12 · Trunk », « Trunk », « Po12 ». */
export function badgeCourt(schema: Schema, lien: Lien, avecMode = true): string | undefined {
  const noms = [...new Set([agregatDe(schema, lien.a)?.nom, agregatDe(schema, lien.b)?.nom].filter(Boolean))];
  const texte = [noms.join(" ↔ "), avecMode && estTrunk(schema, lien) ? "Trunk" : ""].filter(Boolean).join(" · ");
  return texte || undefined;
}
