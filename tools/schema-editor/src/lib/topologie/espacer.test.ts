import { describe, expect, it } from "vitest";
import type { Equipement, Schema } from "./modele";
import { ecrireSchema, lireSchema } from "./format";
import { schemaVide } from "./modele";
import { ajouterInterface, connecter, creerEquipement } from "./operations";
import { appliquerEspacement, espacement, peutResserrer, RAPPORT_ESPACER, texteDeLEspacement } from "./espacer";

// Espacer, resserrer (planche 53D) : tout s'écarte du centre de 18 %, et « Resserrer » en est l'inverse exact.

function poser(schema: Schema, type: string, nom: string, x: number, y: number): Equipement {
  const e = creerEquipement(schema, type, { x, y });
  e.nom = nom;
  return e;
}
function cabler(schema: Schema, a: Equipement, b: Equipement) {
  const port = (e: Equipement) => ({ equipement: e.id, interface: ajouterInterface(schema, e.id).id });
  return connecter(schema, port(a), port(b));
}

/** Un routeur au-dessus de quatre switches alignés, un serveur de côté. */
function plan() {
  const schema = schemaVide("Plan");
  const routeur = poser(schema, "routeur", "R1", 300, 0);
  const switches = [0, 200, 400, 600].map((x, i) => poser(schema, "switch", `SW ${i + 1}`, x, 200));
  const serveur = poser(schema, "serveur", "SRV", 300, 400);
  const liens = switches.map((s) => cabler(schema, routeur, s));
  return { schema, routeur, switches, serveur, liens };
}
const places = (schema: Schema) => schema.equipements.map((e) => `${e.nom}:${e.position.x},${e.position.y}`).join(" ");

describe("Espacer", () => {
  it("écarte toute la page de son centre de 18 %, sans toucher aux tailles", () => {
    const { schema, routeur, switches } = plan();
    const e = espacement(schema, undefined, [], RAPPORT_ESPACER);
    expect(e).not.toBeNull();
    expect(e!.page).toBe(true);
    expect(e!.centre).toEqual({ x: 300, y: 200 });
    appliquerEspacement(schema, undefined, e!);
    expect(places(schema)).toBe("R1:300,-36 SW 1:-54,200 SW 2:182,200 SW 3:418,200 SW 4:654,200 SRV:300,436");
    // Les alignements sont gardés : les quatre switches restent sur une ligne, à intervalles égaux.
    expect(new Set(switches.map((s) => s.position.y)).size).toBe(1);
    expect(routeur.taille).toBeUndefined();
    expect(texteDeLEspacement(e!)).toBe("Page espacée de 18 %. Ctrl+Z pour annuler.");
  });

  it("puis Resserrer rend le plan, à la place près", () => {
    const { schema } = plan();
    const avant = places(schema);
    appliquerEspacement(schema, undefined, espacement(schema, undefined, [], RAPPORT_ESPACER)!);
    expect(places(schema)).not.toBe(avant);
    const retour = espacement(schema, undefined, [], 1 / RAPPORT_ESPACER)!;
    appliquerEspacement(schema, undefined, retour);
    expect(places(schema)).toBe(avant);
    expect(texteDeLEspacement(retour)).toBe("Page resserrée. Ctrl+Z pour annuler.");
  });

  it("ne bouge que les équipements choisis, quand il y en a au moins deux", () => {
    const { schema, routeur, switches, serveur } = plan();
    const e = espacement(schema, undefined, switches.map((s) => s.id), RAPPORT_ESPACER)!;
    expect(e.page).toBe(false);
    appliquerEspacement(schema, undefined, e);
    expect(switches.map((s) => s.position.x)).toEqual([-54, 182, 418, 654]);
    expect(routeur.position).toEqual({ x: 300, y: 0 });
    expect(serveur.position).toEqual({ x: 300, y: 400 });
    expect(texteDeLEspacement(e)).toBe("4 équipements espacés de 18 %. Ctrl+Z pour annuler.");
    // Un seul équipement choisi : c'est toute la page.
    expect(espacement(schema, undefined, [routeur.id], RAPPORT_ESPACER)!.page).toBe(true);
  });

  it("laisse en place un équipement verrouillé, et le dit", () => {
    const { schema, routeur, serveur } = plan();
    serveur.verrou = true;
    const e = espacement(schema, undefined, [], RAPPORT_ESPACER)!;
    appliquerEspacement(schema, undefined, e);
    expect(serveur.position).toEqual({ x: 300, y: 400 });
    expect(routeur.position.y).toBeLessThan(0);
    expect(texteDeLEspacement(e)).toBe("Page espacée de 18 %. 1 équipement verrouillé est resté en place. Ctrl+Z pour annuler.");
    for (const autre of schema.equipements.slice(0, 2)) autre.verrou = true;
    expect(texteDeLEspacement(espacement(schema, undefined, [], RAPPORT_ESPACER)!)).toContain("3 équipements verrouillés sont restés en place.");
    // Moins de deux équipements libres : rien à faire.
    for (const autre of schema.equipements) autre.verrou = true;
    expect(espacement(schema, undefined, [], RAPPORT_ESPACER)).toBeNull();
    expect(peutResserrer(schema, undefined, [])).toBe(false);
  });

  it("fait suivre les coudes, les paliers et la courbure des câbles réglés à la main", () => {
    const { schema, serveur, liens } = plan();
    const [droit, coude, courbe] = liens;
    coude!.points = [{ x: 100, y: 100 }];
    coude!.palier = { axe: "y", position: 100 };
    courbe!.courbure = 50;
    serveur.verrou = true;
    const versLeServeur = cabler(schema, schema.equipements[0]!, serveur);
    versLeServeur.points = [{ x: 350, y: 300 }];
    appliquerEspacement(schema, undefined, espacement(schema, undefined, [], RAPPORT_ESPACER)!);
    expect(droit!.points).toEqual([]);
    // Le serveur verrouillé ne compte pas dans le centre : (300, 160).
    expect(coude!.points).toEqual([{ x: 64, y: 89.2 }]);
    expect(coude!.palier).toEqual({ axe: "y", position: 89.2 });
    expect(courbe!.courbure).toBe(59);
    // Un bout est resté en place : le tracé fait à la main n'est pas touché.
    expect(versLeServeur.points).toEqual([{ x: 350, y: 300 }]);
  });

  it("fait suivre les relations entre deux équipements qui bougent", () => {
    const { schema, routeur, serveur } = plan();
    schema.relations.push({ id: "r1", genre: "flux", de: routeur.id, vers: serveur.id, statut: "actif", proprietes: {}, points: [{ x: 500, y: 200 }], courbure: 100 } as Schema["relations"][number]);
    appliquerEspacement(schema, undefined, espacement(schema, undefined, [], RAPPORT_ESPACER)!);
    expect(schema.relations[0]!.points).toEqual([{ x: 536, y: 200 }]);
    expect(schema.relations[0]!.courbure).toBe(118);
  });

  it("fait suivre les zones, place et taille, et les notes par leur place seulement", () => {
    const { schema, switches } = plan();
    schema.groupes.push({ id: "g1", nom: "Accès", genre: "zone", membres: switches.map((s) => s.id), position: { x: -100, y: 100 }, taille: { largeur: 800, hauteur: 200 } });
    schema.groupes.push({ id: "g2", nom: "Fixe", genre: "zone", membres: [], position: { x: 0, y: 0 }, taille: { largeur: 10, hauteur: 10 }, verrou: true });
    schema.annotations.push({ id: "n1", texte: "Note", position: { x: 500, y: 300 }, largeur: 100, hauteur: 40, forme: "note" });
    schema.annotations.push({ id: "n2", texte: "", position: { x: 250, y: -50 }, largeur: 100, hauteur: 100, forme: "rectangle" });
    schema.annotations.push({ id: "n3", texte: "", position: { x: 700, y: 0 }, largeur: 20, hauteur: 20, forme: "rectangle" });
    schema.annotations.push({ id: "n4", texte: "", position: { x: 0, y: 0 }, vers: { x: 100, y: 0 }, forme: "fleche" });
    schema.annotations.push({ id: "n5", texte: "", position: { x: 0, y: 0 }, largeur: 900, hauteur: 600, forme: "image", fichier: "fond.png", fond: true });
    schema.annotations.push({ id: "n6", texte: "Libre", position: { x: 300, y: 200 }, forme: "texte" });
    appliquerEspacement(schema, undefined, espacement(schema, undefined, [], RAPPORT_ESPACER)!);
    const [zone, fixe] = schema.groupes;
    expect(zone).toMatchObject({ position: { x: -172, y: 82 }, taille: { largeur: 944, hauteur: 236 } });
    expect(fixe).toMatchObject({ position: { x: 0, y: 0 }, taille: { largeur: 10, hauteur: 10 } });
    const [note, cadre, petit, fleche, fond, texte] = schema.annotations;
    // La note garde sa taille : son milieu (550, 320) passe à (595, 341,6).
    expect(note).toMatchObject({ position: { x: 545, y: 321.6 }, largeur: 100, hauteur: 40 });
    // Le cadre dessiné autour du routeur grandit avec lui.
    expect(cadre).toMatchObject({ position: { x: 241, y: -95 }, largeur: 118, hauteur: 118 });
    // Une forme qui n'entoure rien suit sa place, sans grandir.
    expect(petit).toMatchObject({ position: { x: 773.8, y: -34.2 }, largeur: 20, hauteur: 20 });
    expect(fleche).toMatchObject({ position: { x: -54, y: -36 }, vers: { x: 64, y: -36 } });
    expect(fond).toMatchObject({ position: { x: 0, y: 0 }, largeur: 900 });
    expect(texte!.position).toEqual({ x: 300, y: 200 });
  });

  it("agrandit une zone pour garder les siens quand quelques équipements seulement s'écartent", () => {
    const { schema, switches } = plan();
    schema.groupes.push({ id: "g1", nom: "Accès", genre: "zone", membres: switches.map((s) => s.id), position: { x: -60, y: 140 }, taille: { largeur: 720, hauteur: 120 } });
    schema.groupes.push({ id: "g2", nom: "Ailleurs", genre: "zone", membres: [], position: { x: 900, y: 0 }, taille: { largeur: 50, hauteur: 50 } });
    schema.groupes.push({ id: "g3", nom: "Verrouillée", genre: "zone", membres: [switches[0]!.id], position: { x: 0, y: 0 }, taille: { largeur: 5, hauteur: 5 }, verrou: true });
    appliquerEspacement(schema, undefined, espacement(schema, undefined, switches.map((s) => s.id), RAPPORT_ESPACER)!);
    const [zone, ailleurs, verrouillee] = schema.groupes;
    expect(zone!.position.x).toBeLessThan(-60);
    expect(zone!.position.x + zone!.taille.largeur).toBeGreaterThan(660);
    // Elle leur laissait 60 px de chaque côté : elle les leur laisse encore, et ne bouge pas en hauteur.
    expect(zone).toMatchObject({ position: { x: -114, y: 140 }, taille: { largeur: 828, hauteur: 120 } });
    expect(ailleurs).toMatchObject({ position: { x: 900, y: 0 }, taille: { largeur: 50, hauteur: 50 } });
    expect(verrouillee!.taille).toEqual({ largeur: 5, hauteur: 5 });
  });

  it("refuse de resserrer quand deux équipements se toucheraient", () => {
    const { schema, switches } = plan();
    expect(peutResserrer(schema, undefined, [])).toBe(true);
    // Deux switches à 80 px : resserrés, ils seraient à 68 px, icône contre icône.
    switches[1]!.position = { x: 80, y: 200 };
    expect(peutResserrer(schema, undefined, [])).toBe(false);
    // Les deux autres, loin l'un de l'autre, se resserrent encore entre eux.
    expect(peutResserrer(schema, undefined, [switches[2]!.id, switches[3]!.id])).toBe(true);
  });

  it("ne touche qu'à la page montrée", () => {
    const { schema, routeur, switches } = plan();
    schema.pages = [{ id: "p1", nom: "Page 1" }, { id: "p2", nom: "Page 2" }];
    for (const e of schema.equipements) e.page = "p1";
    switches[3]!.page = "p2";
    const e = espacement(schema, "p1", [], RAPPORT_ESPACER)!;
    expect(e.bouges.has(switches[3]!.id)).toBe(false);
    appliquerEspacement(schema, "p1", e);
    expect(switches[3]!.position).toEqual({ x: 600, y: 200 });
    expect(routeur.position).not.toEqual({ x: 300, y: 0 });
  });

  it("garde ses décimales dans le fichier : relu, le plan espacé se resserre encore jusqu'au départ", () => {
    const { schema, switches } = plan();
    switches[0]!.position = { x: 7, y: 200 };
    const avant = places(schema);
    appliquerEspacement(schema, undefined, espacement(schema, undefined, [], RAPPORT_ESPACER)!);
    const relu = lireSchema(ecrireSchema(schema)).schema;
    expect(places(relu)).toBe(places(schema));
    expect(Number.isInteger(relu.equipements[1]!.position.x)).toBe(false);
    appliquerEspacement(relu, undefined, espacement(relu, undefined, [], 1 / RAPPORT_ESPACER)!);
    expect(places(relu)).toBe(avant);
  });
});
