// Simuler une panne, porté de tools/schema-editor/src/lib/topologie/simulation.ts et trafic.ts. Le chemin d'un équipement est
// le plus court vers Internet ; à égalité, celui de l'ordre du schéma. « Coupé » : plus aucun chemin de câbles.

/** L'arbre des plus courts chemins vers la source, une fois ces éléments tombés. */
function arbre({ source, liens }, pannes) {
  const vers = new Map();
  if (pannes.has(source)) return vers;
  const vus = new Set([source]);
  const file = [source];
  for (const ici of file) {
    for (const { id, a, b } of liens) {
      const voisin = a === ici ? b : b === ici ? a : null;
      if (voisin === null || vus.has(voisin) || pannes.has(id) || pannes.has(voisin)) continue;
      vus.add(voisin);
      vers.set(voisin, { cable: id, suivant: ici });
      file.push(voisin);
    }
  }
  return vers;
}

function chemin(vers, id) {
  const [equipements, cables] = [[id], []];
  for (let pas = vers.get(id); pas; pas = vers.get(pas.suivant)) {
    cables.push(pas.cable);
    equipements.push(pas.suivant);
  }
  return cables.length > 0 ? { equipements, cables } : null;
}

/** Ce que fait la panne : qui est coupé, qui est relayé et par qui, quels câbles portent le trafic. */
export function simuler(schema, pannes = []) {
  const tombes = new Set(pannes);
  const [avant, apres] = [arbre(schema, new Set()), arbre(schema, tombes)];
  const [coupes, relayes, inchanges] = [[], [], []];
  for (const { id } of schema.equipements) {
    if (id === schema.source || tombes.has(id)) continue;
    const [hier, ici] = [chemin(avant, id), chemin(apres, id)];
    if (!ici) coupes.push(id);
    else if (hier.cables.join() === ici.cables.join()) inchanges.push(id);
    else {
      relayes.push({
        id,
        avant: hier.equipements.find((e) => !ici.equipements.includes(e)) ?? hier.equipements[1],
        par: ici.equipements.find((e) => !hier.equipements.includes(e)) ?? ici.equipements[1],
        chemin: ici.equipements,
      });
    }
  }
  const sens = new Map([...apres.values()].map((pas) => [pas.cable, pas.suivant]));
  const morts = schema.liens.filter((l) => tombes.has(l.id) || tombes.has(l.a) || tombes.has(l.b)).map((l) => l.id);
  const joint = (id) => id === schema.source || apres.has(id);
  const secours = schema.liens.filter((l) => !sens.has(l.id) && !morts.includes(l.id) && joint(l.a) && joint(l.b)).map((l) => l.id);
  return { pannes: [...tombes], coupes, relayes, inchanges, sens, morts, secours };
}

/** Les équipements dont la panne, seule, coupe quelque chose, du plus grave au moins grave. */
export function pointsUniques(schema) {
  const essais = schema.equipements.filter((e) => e.id !== schema.source).map((e) => ({ ...e, coupes: simuler(schema, [e.id]).coupes.length }));
  const points = essais.filter((p) => p.coupes > 0).sort((a, b) => b.coupes - a.coupes);
  return { points, sansEffet: essais.length - points.length };
}

export const liste = (noms, max = 3) =>
  noms.length <= max ? noms.join(", ") : `${noms.slice(0, max).join(", ")} et ${noms.length - max} autre${noms.length - max > 1 ? "s" : ""}`;
