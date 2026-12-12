// Le geste de « Découper en pages » (52F) : ce que decoupage.ts propose, écrit dans le schéma en une seule opération.

import { type Equipement, type Page, type Point, type Schema, schemaVide } from "./modele";
import { Refus } from "./operations";
import { ajouterPage, aPlusieursPages, NOM_PAGE_MAX, nomDeLaPage, pageDeLElement, pagesDe, pageValide, projeter, renommerPage } from "./pages";
import { reorganiser } from "./reorganiser";

/** Les places d'une page créée : ses équipements seuls, avec les câbles entre eux, rangés comme le ferait « Réorganiser ». */
function placesRangees(schema: Schema, membres: readonly Equipement[]): Map<string, Point> {
  const ids = new Set(membres.map((e) => e.id));
  const seule: Schema = {
    ...schemaVide(""),
    vue: schema.vue,
    modeles: schema.modeles,
    vlans: schema.vlans,
    ...(schema.cablesCoudes ? { cablesCoudes: true } : {}),
    equipements: membres.map((e) => {
      const { page: _page, verrou: _verrou, ailleurs: _ailleurs, ...libre } = e;
      return { ...libre, position: { ...e.position } };
    }),
    liens: schema.liens.filter((l) => ids.has(l.a.equipement) && ids.has(l.b.equipement)).map((l) => ({ ...l, points: [] })),
    relations: schema.relations.filter((r) => ids.has(r.de) && ids.has(r.vers)).map((r) => ({ ...r, points: [] })),
    agregats: schema.agregats.filter((a) => ids.has(a.equipement)),
  };
  return reorganiser(seule, undefined)?.places ?? new Map();
}

/** Ce qui est demandé : le nom de la vue d'ensemble, et les pages à créer avec leurs équipements. */
export type ChoixDeDecoupage = {
  vueDEnsemble: string;
  pages: { nom: string; equipements: string[] }[];
};

/**
 * Découpe une page : elle garde tout, sous le nom de la vue d'ensemble, et les pages demandées sont créées juste après
 * elle, chacune avec ses équipements rangés et leurs câbles. Un seul geste, qu'un seul « Annuler » défait. Rend les
 * pages créées.
 */
export function decouper(schema: Schema, page: string | undefined, choix: ChoixDeDecoupage): Page[] {
  const voulues = choix.pages.filter((p) => p.equipements.length > 0);
  if (voulues.length === 0) throw new Refus("Aucune page à créer : cochez-en au moins une.");
  const visee = pageValide(schema, page);
  projeter(schema, visee);
  const nom = choix.vueDEnsemble.replace(/\s+/g, " ").trim().slice(0, NOM_PAGE_MAX);
  if (nom && nom !== nomDeLaPage(schema, visee)) renommerPage(schema, visee, nom);
  // La page implicite d'un schéma qui n'en déclarait pas vient de recevoir un identifiant.
  const origine = aPlusieursPages(schema) || visee !== "" ? visee : (pagesDe(schema)[0]?.id ?? "");
  const surLOrigine = (e: Equipement) => !aPlusieursPages(schema) || pageDeLElement(schema, e) === origine;
  const dessus = new Set(schema.equipements.filter(surLOrigine).map((e) => e.id));

  const creees: Page[] = [];
  const presences: { page: string; places: Map<string, Point>; membres: Equipement[] }[] = [];
  for (const voulue of voulues) {
    const ids = new Set(voulue.equipements);
    const membres = schema.equipements.filter((e) => ids.has(e.id) && dessus.has(e.id));
    if (membres.length === 0) continue;
    const cree = ajouterPage(schema, voulue.nom, creees.at(-1)?.id ?? (origine || undefined));
    creees.push(cree);
    presences.push({ page: cree.id, places: placesRangees(schema, membres), membres });
  }
  if (creees.length === 0) throw new Refus("Ces équipements ne sont plus sur cette page.");
  // La première page créée a fait déclarer celle d'origine : c'est elle qui porte désormais les tracés d'aujourd'hui.
  const declaree = pagesDe(schema).find((p) => !creees.includes(p) && (p.id === origine || origine === ""))?.id ?? origine;
  for (const trait of [...schema.liens.map((l) => ({ trait: l, a: l.a.equipement, b: l.b.equipement })), ...schema.relations.map((r) => ({ trait: r, a: r.de, b: r.vers }))]) {
    if (dessus.has(trait.a) && dessus.has(trait.b) && trait.trait.pageDuTrace === undefined) trait.trait.pageDuTrace = declaree;
  }
  for (const { page: creee, places, membres } of presences) {
    for (const e of membres) e.ailleurs = [...(e.ailleurs ?? []), { page: creee, position: { ...(places.get(e.id) ?? e.position) } }];
  }
  // Les traits qui ne sont finalement dessinés que sur la page d'origine n'ont pas à dire laquelle.
  projeter(schema, declaree);
  return creees;
}
