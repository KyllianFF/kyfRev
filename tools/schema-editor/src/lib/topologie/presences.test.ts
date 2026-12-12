// @vitest-environment node
// Un équipement sur plusieurs pages (52F) : le même, dessiné deux fois. Sa place et le tracé de ses câbles par page,
// le schéma tourné vers la page montrée, le fichier qui n'en dépend pas, et « Découper en pages ».
import { describe, expect, it, vi } from "vitest";
import { proposerDecoupage, SEUIL_DE_DECOUPAGE, seulsSurLaPage } from "./decoupage";
import { decouper } from "./decouper";
import { dessinerSchema } from "./dessin";
import { EditeurSchema } from "./etat.svelte";
import { ecrireSchema, lireSchema } from "./format";
import { type Equipement, FORMAT, FORMAT_PAGES, FORMAT_PRESENCES, type Schema, schemaVide } from "./modele";
import { modeleDepuisSchema } from "./modelesDeSchema";
import { ajouterInterface, collerEquipements, connecter, copierEquipements, creerEquipement, Refus, relier, retirerEquipements } from "./operations";
import {
  aDesPresences,
  ajouterPage,
  dupliquerPage,
  equipementsParPage,
  estSurLaPage,
  pageDeLObjet,
  pagesDe,
  pagesDeLEquipement,
  placeSurLaPage,
  projeter,
  rangerLesPresences,
  renommerPage,
  renvoisDeLaPage,
  supprimerPage,
  surLaPage,
} from "./pages";
import { pointsCalcules } from "./revue";
import { effacer } from "./simplifie";
import { copierPages, schemaDeLaPage } from "./transfert";

vi.mock("../api", () => ({
  api: { enregistrerSchema: vi.fn() },
  messageErreur: (erreur: unknown) => (erreur instanceof Error ? erreur.message : String(erreur)),
}));

const port = (e: Equipement, rang = 0) => ({ equipement: e.id, interface: e.interfaces[rang]?.id ?? "" });
/** Les pages des tracés qu'un câble garde pour ses autres pages. */
const tracesDe = (trait: { ailleurs?: { page: string }[] }) => trait.ailleurs?.map((t) => t.page);
const pose = (schema: Schema, type: string, nom: string, x: number, y: number) => Object.assign(creerEquipement(schema, type, { x, y }), { nom });

/**
 * Une salle : Internet, un routeur, un cœur, un serveur, un hyperviseur et ses deux machines, deux postes sur un switch.
 * Une seule page, pas encore déclarée.
 */
function salle() {
  const schema: Schema = { ...schemaVide("Salle"), id: "s_1" };
  const net = pose(schema, "internet", "Internet", 300, 0);
  const routeur = pose(schema, "routeur", "RTR-01", 300, 120);
  const coeur = pose(schema, "switch-coeur", "Cœur", 300, 240);
  const sw = pose(schema, "switch", "SW 1", 100, 360);
  const serveur = pose(schema, "serveur", "Serveur 1", 300, 360);
  const esx = pose(schema, "esxi", "ESXi 1", 500, 360);
  const vm1 = pose(schema, "machine-virtuelle", "VM 1", 440, 480);
  const vm2 = pose(schema, "machine-virtuelle", "VM 2", 560, 480);
  const pc1 = pose(schema, "pc", "PC 1", 40, 480);
  const pc2 = pose(schema, "pc", "PC 2", 160, 480);
  const cables = {
    sortie: connecter(schema, port(net), port(routeur)),
    montee: connecter(schema, port(routeur, 1), port(coeur)),
    acces: connecter(schema, port(coeur, 1), port(sw)),
    versServeur: connecter(schema, port(coeur, 2), port(serveur)),
    versEsx: connecter(schema, port(coeur, 3), port(esx)),
    pc1: connecter(schema, port(sw, 1), port(pc1)),
    pc2: connecter(schema, port(sw, 2), port(pc2)),
  };
  const h1 = relier(schema, { genre: "hebergement", de: esx.id, vers: vm1.id });
  const h2 = relier(schema, { genre: "hebergement", de: esx.id, vers: vm2.id });
  return { schema, net, routeur, coeur, sw, serveur, esx, vm1, vm2, pc1, pc2, cables, h1, h2 };
}

/** La salle découpée comme le propose l'application : la vue d'ensemble, puis une page par rôle. */
function decoupee() {
  const s = salle();
  const proposition = proposerDecoupage(s.schema);
  const creees = decouper(s.schema, "", { vueDEnsemble: "Vue d'ensemble", pages: proposition.pages });
  const [ensemble] = pagesDe(s.schema);
  const page = (nom: string) => creees.find((p) => p.nom === nom)?.id ?? "";
  return {
    ...s,
    proposition,
    creees,
    ensemble: ensemble?.id ?? "",
    coeurEtAcces: page("Cœur et accès"),
    serveurs: page("Serveurs et stockage"),
    virtualisation: page("Virtualisation"),
    postes: page("Postes et périphériques"),
  };
}

describe("découper en pages : la proposition", () => {
  it("une page par rôle, les charnières sur les deux pages qu'elles relient", () => {
    const { schema, net, routeur, coeur, sw, serveur, esx, vm1, vm2, pc1, pc2 } = salle();
    const p = proposerDecoupage(schema);
    expect(p).toMatchObject({ page: "", nom: "Page 1", equipements: 10, cables: 7 });
    expect(p.pages.map((x) => [x.role, x.nom, x.equipements])).toEqual([
      ["coeur", "Cœur et accès", [net.id, routeur.id, coeur.id, sw.id]],
      ["serveurs", "Serveurs et stockage", [serveur.id, esx.id]],
      ["virtualisation", "Virtualisation", [esx.id, vm1.id, vm2.id]],
      ["postes", "Postes et périphériques", [sw.id, pc1.id, pc2.id]],
    ]);
    expect(p.pages.map((x) => x.quoi)).toEqual([
      "Internet, RTR-01, Cœur, SW 1.",
      "Serveur 1, ESXi 1.",
      "ESXi 1 et ses 2 machines hébergées.",
      "2 postes et périphériques, avec SW 1.",
    ]);
  });

  it("au-delà de quatre noms, la phrase compte ; sans relation d'hébergement, le seul hyperviseur est l'hôte", () => {
    const { schema, esx, h1, h2 } = salle();
    for (let k = 2; k <= 6; k++) pose(schema, "switch", `SW ${k}`, k * 100, 600);
    schema.relations = schema.relations.filter((r) => r.id !== h1.id && r.id !== h2.id);
    const p = proposerDecoupage(schema);
    expect(p.pages[0]?.quoi).toBe("Internet, RTR-01, Cœur et 6 autres.");
    expect(p.pages.find((x) => x.role === "virtualisation")?.equipements[0]).toBe(esx.id);
  });

  it("une page qui n'a qu'un rôle ne se découpe pas ; une machine seule n'a pas sa page", () => {
    const schema = schemaVide("Réseau");
    const a = pose(schema, "switch", "A", 0, 0);
    const b = pose(schema, "switch", "B", 200, 0);
    connecter(schema, port(a), port(b));
    expect(proposerDecoupage(schema).pages).toEqual([]);
    // Un serveur et une machine sans hôte : deux rôles d'un seul équipement, donc aucune page de deux.
    pose(schema, "serveur", "S", 0, 200);
    pose(schema, "machine-virtuelle", "VM", 200, 200);
    expect(proposerDecoupage(schema).pages).toEqual([]);
    // Deux machines sans hôte ni hyperviseur : leur page les énumère, et le réseau a la sienne.
    pose(schema, "machine-virtuelle", "VM 2", 400, 200);
    expect(proposerDecoupage(schema).pages.map((x) => [x.role, x.quoi])).toEqual([
      ["coeur", "A, B."],
      ["virtualisation", "VM, VM 2."],
    ]);
    // Des postes sans câble : leur page les énumère aussi.
    pose(schema, "pc", "P1", 0, 400);
    pose(schema, "pc", "P2", 200, 400);
    expect(proposerDecoupage(schema).pages.at(-1)).toMatchObject({ role: "postes", quoi: "P1, P2." });
    const seul = schemaVide("Seul");
    const poste = pose(seul, "pc", "Poste", 0, 0);
    connecter(seul, port(pose(seul, "switch", "SW", 0, 100)), port(poste));
    pose(seul, "serveur", "S1", 100, 0);
    pose(seul, "serveur", "S2", 200, 0);
    expect(proposerDecoupage(seul).pages.find((x) => x.role === "postes")?.quoi).toBe("1 poste, avec SW.");
    // Une seule machine sur son hôte.
    const hote = pose(seul, "esxi", "ESX", 300, 0);
    relier(seul, { genre: "hebergement", de: hote.id, vers: pose(seul, "machine-virtuelle", "VM", 300, 100).id });
    expect(proposerDecoupage(seul).pages.find((x) => x.role === "virtualisation")?.quoi).toBe("ESX et sa machine hébergée.");
    relier(seul, { genre: "hebergement", de: pose(seul, "esxi", "ESX 2", 400, 0).id, vers: pose(seul, "machine-virtuelle", "VM 2", 400, 100).id });
    expect(proposerDecoupage(seul).pages.find((x) => x.role === "virtualisation")?.quoi).toBe("ESX, ESX 2 et leurs 2 machines hébergées.");
  });
});

describe("découper en pages : le geste", () => {
  it("la page d'origine garde tout, renommée ; les pages par rôle la suivent, leurs équipements rangés", () => {
    const d = decoupee();
    expect(pagesDe(d.schema).map((p) => p.nom)).toEqual(["Vue d'ensemble", "Cœur et accès", "Serveurs et stockage", "Virtualisation", "Postes et périphériques"]);
    expect(d.schema.equipements).toHaveLength(10);
    // Rien n'a bougé sur la vue d'ensemble.
    expect(d.esx.position).toEqual({ x: 500, y: 360 });
    expect(d.esx.page).toBe(d.ensemble);
    expect(pagesDeLEquipement(d.schema, d.esx)).toEqual([d.ensemble, d.serveurs, d.virtualisation]);
    expect(pagesDeLEquipement(d.schema, d.sw)).toEqual([d.ensemble, d.coeurEtAcces, d.postes]);
    expect(estSurLaPage(d.schema, d.vm1, d.virtualisation)).toBe(true);
    expect(estSurLaPage(d.schema, d.vm1, d.serveurs)).toBe(false);
    expect([...equipementsParPage(d.schema).values()]).toEqual([10, 4, 2, 3, 3]);
    // Sur sa page, chacun a une place à lui, et deux équipements n'y sont pas l'un sur l'autre.
    const places = surLaPage(d.schema, d.virtualisation).equipements.map((e) => `${e.position.x},${e.position.y}`);
    expect(new Set(places).size).toBe(3);
    expect(placeSurLaPage(d.schema, d.vm1, d.postes)).toBeUndefined();
    expect(aDesPresences(d.schema)).toBe(true);
    // Les câbles dessinés sur deux pages disent laquelle porte leur tracé d'aujourd'hui.
    expect(d.cables.montee.pageDuTrace).toBe(d.ensemble);
  });

  it("seules les pages cochées se créent, sous leur nom ; sans page, ou sans ses équipements, c'est refusé", () => {
    const { schema, esx, vm1, vm2 } = salle();
    expect(() => decouper(schema, "", { vueDEnsemble: "Tout", pages: [] })).toThrow(Refus);
    expect(() => decouper(schema, "", { vueDEnsemble: "Tout", pages: [{ nom: "Rien", equipements: ["d_inconnu"] }] })).toThrow("Ces équipements ne sont plus sur cette page.");
    const { schema: neuf, esx: e2, vm1: a2, vm2: b2 } = salle();
    const creees = decouper(neuf, undefined, {
      vueDEnsemble: "  ",
      pages: [
        { nom: "Les machines", equipements: [e2.id, a2.id, b2.id] },
        { nom: "Vide", equipements: [] },
      ],
    });
    expect(creees.map((p) => p.nom)).toEqual(["Les machines"]);
    // Un nom vide laisse le sien à la page d'origine.
    expect(pagesDe(neuf).map((p) => p.nom)).toEqual(["Page 1", "Les machines"]);
    expect(neuf.relations.every((r) => r.pageDuTrace === pagesDe(neuf)[0]?.id)).toBe(true);
    expect([esx, vm1, vm2].every((e) => e.ailleurs === undefined)).toBe(true);
  });

  it("une page d'un schéma qui en a déjà plusieurs se découpe sur place, ses pages juste après elle", () => {
    const { schema, esx, vm1, vm2, serveur } = salle();
    renommerPage(schema, "", "Montfictif");
    const autre = ajouterPage(schema, "Sudvil");
    const montfictif = pagesDe(schema)[0]?.id ?? "";
    decouper(schema, montfictif, {
      vueDEnsemble: "Montfictif",
      pages: [
        { nom: "Serveurs", equipements: [serveur.id, esx.id] },
        { nom: "Machines", equipements: [esx.id, vm1.id, vm2.id] },
      ],
    });
    expect(pagesDe(schema).map((p) => p.nom)).toEqual(["Montfictif", "Serveurs", "Machines", "Sudvil"]);
    expect(pagesDe(schema).at(-1)?.id).toBe(autre.id);
  });

  it("dans l'éditeur : un seul Ctrl+Z retire les pages créées, et le fichier retrouve ses octets", () => {
    const { schema } = salle();
    const editeur = new EditeurSchema();
    editeur.schema = schema;
    const avant = ecrireSchema(editeur.schema);
    const proposition = proposerDecoupage(editeur.schema, editeur.pageMontree);
    expect(editeur.agir((s) => void decouper(s, editeur.pageMontree, { vueDEnsemble: "Vue d'ensemble", pages: proposition.pages }))).toBe(true);
    expect(editeur.pages).toHaveLength(5);
    editeur.annuler();
    expect(editeur.pages).toHaveLength(1);
    expect(ecrireSchema(editeur.schema)).toBe(avant);
  });
});

describe("un équipement sur plusieurs pages : la vue d'une page", () => {
  it("chaque page dessine ses équipements à leur place d'ici, avec les câbles entre eux", () => {
    const d = decoupee();
    const vue = surLaPage(d.schema, d.virtualisation);
    expect(vue.equipements.map((e) => e.nom)).toEqual(["ESXi 1", "VM 1", "VM 2"]);
    // Une copie, à sa place d'ici : l'équipement du schéma, lui, n'a pas bougé.
    const copie = vue.equipements[0];
    expect(copie).not.toBe(d.esx);
    expect(copie?.page).toBe(d.virtualisation);
    expect(copie?.position).toEqual(placeSurLaPage(d.schema, d.esx, d.virtualisation));
    expect(vue.relations.map((r) => r.id)).toEqual([d.h1.id, d.h2.id]);
    expect(vue.liens).toEqual([]);
    expect(surLaPage(d.schema, d.coeurEtAcces).liens.map((l) => l.id)).toEqual([d.cables.sortie.id, d.cables.montee.id, d.cables.acces.id]);
    // La vue d'ensemble, vers laquelle le schéma est tourné, n'a que les objets du schéma.
    expect(surLaPage(d.schema, d.ensemble).equipements.every((e, k) => e === d.schema.equipements[k])).toBe(true);
    expect(dessinerSchema(d.schema, { page: d.virtualisation })).toContain("VM 1");
  });

  it("un câble qui sort de la page finit en renvoi, vers la page du rôle d'en face plutôt que la vue d'ensemble", () => {
    const d = decoupee();
    expect(renvoisDeLaPage(d.schema, d.ensemble)).toEqual([]);
    expect(renvoisDeLaPage(d.schema, d.serveurs).map((r) => r.page.nom)).toEqual(["Cœur et accès", "Cœur et accès"]);
    expect(renvoisDeLaPage(d.schema, d.serveurs)[0]?.texte).toMatch(/^→ Cœur et accès · Cœur · /);
    // SW 1 est sur « Cœur et accès » et sur « Postes » : ses postes ne sont que sur la seconde (et sur la vue d'ensemble).
    // Les deux câbles d'un même équipement vers une même page partagent une pastille, qui les compte.
    const groupes = renvoisDeLaPage(d.schema, d.coeurEtAcces);
    expect(groupes.map((r) => [r.texte, r.detail])).toEqual([
      ["→ Serveurs et stockage · 2 câbles", expect.stringMatching(/^Serveur 1 · .+, ESXi 1 · .+$/)],
      ["→ Postes et périphériques · 2 câbles", expect.stringMatching(/^PC 1 · .+, PC 2 · .+$/)],
    ]);
    expect(groupes[0]).toMatchObject({ lien: d.cables.versServeur, liens: [d.cables.versServeur.id, d.cables.versEsx.id], versEquipements: [d.serveur.id, d.esx.id], equipement: d.coeur.id });
    // Un seul câble : la pastille dit l'équipement et le port d'en face.
    expect(renvoisDeLaPage(d.schema, d.postes).map((r) => r.liens.length)).toEqual([1]);
    expect(renvoisDeLaPage(d.schema, d.postes)[0]?.texte).toMatch(/^→ Cœur et accès · Cœur · /);
    // La pastille part de la place d'ici.
    expect(renvoisDeLaPage(d.schema, d.serveurs)[0]?.depart).toEqual(placeSurLaPage(d.schema, d.serveur, d.serveurs));
    // Un câble ou une relation se montre là où il est dessiné.
    expect(pageDeLObjet(d.schema, d.cables.pc1.id)).toBe(d.ensemble);
    projeter(d.schema, d.postes);
    expect(pageDeLObjet(d.schema, d.cables.pc1.id)).toBe(d.postes);
    expect(pageDeLObjet(d.schema, d.cables.versServeur.id)).toBe(d.ensemble);
    expect(pageDeLObjet(d.schema, "l_inconnu")).toBeUndefined();
  });
});

describe("un équipement sur plusieurs pages : le schéma tourné vers une page", () => {
  it("tourner vers une page y met chacun à sa place d'ici ; y revenir rend tout, et deux fois ne fait rien", () => {
    const d = decoupee();
    const avant = JSON.stringify(d.schema);
    const ici = placeSurLaPage(d.schema, d.esx, d.virtualisation);
    projeter(d.schema, d.virtualisation);
    expect(d.esx.page).toBe(d.virtualisation);
    expect(d.esx.position).toEqual(ici);
    expect(d.esx.ailleurs?.map((p) => p.page)).toEqual([d.ensemble, d.serveurs]);
    expect(d.esx.ailleurs?.[0]?.position).toEqual({ x: 500, y: 360 });
    // Ce qui n'est pas sur cette page ne change pas.
    expect(d.serveur.page).toBe(d.ensemble);
    const tourne = JSON.stringify(d.schema);
    projeter(d.schema, d.virtualisation);
    expect(JSON.stringify(d.schema)).toBe(tourne);
    // Tourné vers elle, la page n'a plus que les objets du schéma : les déplacer déplace ceux du schéma.
    expect(surLaPage(d.schema, d.virtualisation).equipements[0]).toBe(d.esx);
    projeter(d.schema, d.ensemble);
    expect(JSON.parse(JSON.stringify(d.schema))).toEqual(JSON.parse(avant));
  });

  it("le tracé d'un câble est celui de la page : ses points de passage ne suivent pas sur l'autre", () => {
    const d = decoupee();
    d.cables.montee.points = [{ x: 250, y: 180 }];
    d.cables.montee.courbure = 12;
    d.cables.montee.palier = { axe: "y", position: 200 };
    d.cables.montee.poses = { nom: { place: { x: 4, y: 4 } } };
    d.h1.points = [{ x: 480, y: 420 }];
    // La page « Cœur et accès » le dessine sans rien de tout cela…
    expect(surLaPage(d.schema, d.coeurEtAcces).liens.find((l) => l.id === d.cables.montee.id)).toMatchObject({ points: [] });
    expect(surLaPage(d.schema, d.virtualisation).relations[0]?.points).toEqual([]);
    projeter(d.schema, d.coeurEtAcces);
    expect(d.cables.montee).toMatchObject({ points: [], pageDuTrace: d.coeurEtAcces });
    expect(d.cables.montee.courbure).toBeUndefined();
    expect(d.cables.montee.palier).toBeUndefined();
    expect(d.cables.montee.poses).toBeUndefined();
    expect(d.cables.montee.ailleurs).toEqual([
      { page: d.ensemble, courbure: 12, points: [{ x: 250, y: 180 }], palier: { axe: "y", position: 200 }, poses: { nom: { place: { x: 4, y: 4 } } } },
    ]);
    // … et garde le sien : réglé ici, retrouvé ici.
    d.cables.montee.points = [{ x: 10, y: 10 }];
    projeter(d.schema, d.ensemble);
    expect(d.cables.montee).toMatchObject({ points: [{ x: 250, y: 180 }], courbure: 12, pageDuTrace: d.ensemble });
    expect(surLaPage(d.schema, d.coeurEtAcces).liens.find((l) => l.id === d.cables.montee.id)?.points).toEqual([{ x: 10, y: 10 }]);
    projeter(d.schema, d.virtualisation);
    expect(d.h1).toMatchObject({ points: [], pageDuTrace: d.virtualisation });
  });

  it("la place d'un renvoi reste au câble, quelle que soit la page", () => {
    const d = decoupee();
    d.cables.montee.poses = { "renvoi-a": { place: { x: 5, y: 6 } }, nom: { place: { x: 1, y: 1 } } };
    projeter(d.schema, d.coeurEtAcces);
    expect(d.cables.montee.poses).toEqual({ "renvoi-a": { place: { x: 5, y: 6 } } });
    expect(d.cables.montee.ailleurs?.[0]?.poses).toEqual({ nom: { place: { x: 1, y: 1 } } });
  });

  it("un câble tiré sur une page y a son tracé ; ce qui ne tient plus est oublié", () => {
    const d = decoupee();
    projeter(d.schema, d.postes);
    const prise = (e: Equipement) => ({ equipement: e.id, interface: ajouterInterface(d.schema, e.id).id });
    const neuf = connecter(d.schema, prise(d.pc1), prise(d.pc2));
    neuf.points = [{ x: 1, y: 1 }];
    projeter(d.schema, d.postes, d.postes);
    expect(neuf.pageDuTrace).toBe(d.postes);
    projeter(d.schema, d.ensemble);
    expect(neuf).toMatchObject({ points: [], pageDuTrace: d.ensemble });
    // Sans page dite, le tracé d'un câble sans marque est celui de sa première page.
    delete neuf.pageDuTrace;
    delete neuf.ailleurs;
    neuf.points = [{ x: 6, y: 6 }];
    projeter(d.schema, d.postes);
    expect(tracesDe(neuf)).toEqual([d.ensemble]);
    expect(neuf.points).toEqual([]);
    // Une présence sur une page inconnue, une présence en double, un tracé d'une page où le câble n'est plus : oubliés.
    d.pc1.ailleurs = [...(d.pc1.ailleurs ?? []), { page: "p_inconnue", position: { x: 0, y: 0 } }, { page: d.ensemble, position: { x: 9, y: 9 } }];
    neuf.ailleurs = [...(neuf.ailleurs ?? []), { page: d.serveurs, points: [{ x: 8, y: 8 }] }, { page: d.ensemble, points: [{ x: 7, y: 7 }] }];
    projeter(d.schema, d.postes);
    expect(d.pc1.ailleurs?.map((p) => p.page)).toEqual([d.ensemble]);
    expect(neuf.ailleurs?.map((t) => t.page)).toEqual([d.ensemble]);
    // La page de son tracé n'est plus une des siennes : il prend celui de sa première page.
    projeter(d.schema, d.ensemble);
    neuf.pageDuTrace = d.serveurs;
    projeter(d.schema, d.ensemble);
    expect(neuf.pageDuTrace).toBe(d.ensemble);
    // Plus qu'une page commune : un seul tracé, celui de cette page.
    delete d.pc1.ailleurs;
    d.pc1.page = d.ensemble;
    neuf.pageDuTrace = d.postes;
    neuf.ailleurs = [{ page: d.ensemble, points: [{ x: 3, y: 3 }] }];
    projeter(d.schema, d.ensemble);
    expect(neuf.pageDuTrace).toBeUndefined();
    expect(neuf.ailleurs).toBeUndefined();
    expect(neuf.points).toEqual([{ x: 3, y: 3 }]);
  });

  it("l'éditeur tient le schéma tourné vers la page montrée, et l'annulation aussi", () => {
    const d = decoupee();
    const editeur = new EditeurSchema();
    editeur.schema = d.schema;
    const de = (id: string) => editeur.schema.equipements.find((e) => e.id === id) as Equipement;
    editeur.montrerPage(d.virtualisation);
    expect(de(d.esx.id).page).toBe(d.virtualisation);
    expect(editeur.vuePage.equipements).toContain(de(d.esx.id));
    // Déplacé ici : sa place de la vue d'ensemble ne bouge pas.
    editeur.agir(() => void (de(d.esx.id).position = { x: 1000, y: 1000 }));
    editeur.montrerPage(d.ensemble);
    expect(de(d.esx.id).position).toEqual({ x: 500, y: 360 });
    editeur.annuler();
    expect(de(d.esx.id).page).toBe(d.ensemble);
    editeur.montrerPage(d.virtualisation);
    expect(de(d.esx.id).position).not.toEqual({ x: 1000, y: 1000 });
    // Un câble tiré sur la page montrée y a son tracé.
    editeur.agir((s) => void (connecter(s, port(de(d.vm1.id)), port(de(d.vm2.id))).points = [{ x: 2, y: 2 }]));
    expect(editeur.schema.liens.at(-1)?.pageDuTrace).toBe(d.virtualisation);
    editeur.page = d.ensemble;
    expect(editeur.schema.liens.at(-1)).toMatchObject({ points: [], pageDuTrace: d.ensemble });
  });
});

describe("un équipement sur plusieurs pages : le fichier", () => {
  it("s'écrit au format 4, tourné vers la première page de chacun, quelle que soit la page montrée", () => {
    const d = decoupee();
    d.cables.montee.points = [{ x: 250, y: 180 }];
    const texte = ecrireSchema(d.schema);
    expect(JSON.parse(texte).format).toBe(FORMAT_PRESENCES);
    projeter(d.schema, d.virtualisation);
    projeter(d.schema, d.coeurEtAcces);
    expect(ecrireSchema(d.schema)).toBe(texte);
    const relu = lireSchema(texte).schema;
    expect(ecrireSchema(relu)).toBe(texte);
    const esx = relu.equipements.find((e) => e.id === d.esx.id);
    expect(esx?.page).toBe(d.ensemble);
    expect(esx?.ailleurs?.map((p) => p.page)).toEqual([d.serveurs, d.virtualisation]);
    expect(relu.liens.find((l) => l.id === d.cables.montee.id)).toMatchObject({ pageDuTrace: d.ensemble, points: [{ x: 250, y: 180 }] });
  });

  it("ce qui est mal écrit est laissé : présences illisibles, en double, sur une page inconnue", () => {
    const d = decoupee();
    const brut = JSON.parse(ecrireSchema(d.schema));
    const esx = brut.equipements.find((e: { id: string }) => e.id === d.esx.id);
    esx.ailleurs = [{ page: d.serveurs, position: { x: 1, y: 2 } }, { page: d.serveurs, position: { x: 3, y: 4 } }, { page: "p_inconnue" }, { position: { x: 0, y: 0 } }, "rien"];
    const montee = brut.liens.find((l: { id: string }) => l.id === d.cables.montee.id);
    montee.ailleurs = [
      { page: d.coeurEtAcces, points: [{ x: 1, y: 1 }], courbure: 3.14159, palier: { axe: "x", position: 10 }, poses: { nom: { place: { t: 0.5, x: 1, y: 1 } }, "renvoi-a": { place: { x: 1, y: 1 } } } },
      { page: d.coeurEtAcces, points: [] },
      { points: [] },
    ];
    brut.equipements.find((e: { id: string }) => e.id === d.vm1.id).ailleurs = "non";
    brut.relations[0].ailleurs = [{ page: d.virtualisation, points: [{ x: 2, y: 2 }], palier: { axe: "x", position: 10 } }];
    brut.relations[1].ailleurs = 3;
    const relu = lireSchema(brut).schema;
    expect(relu.equipements.find((e) => e.id === d.esx.id)?.ailleurs).toEqual([{ page: d.serveurs, position: { x: 1, y: 2 } }]);
    expect(relu.equipements.find((e) => e.id === d.vm1.id)?.ailleurs).toBeUndefined();
    expect(relu.liens.find((l) => l.id === d.cables.montee.id)?.ailleurs).toEqual([
      { page: d.coeurEtAcces, courbure: 3.1, points: [{ x: 1, y: 1 }], palier: { axe: "x", position: 10 }, poses: { nom: { place: { t: 0.5, x: 1, y: 1 } } } },
    ]);
    // La première relation n'est plus dessinée que sur la vue d'ensemble : son tracé d'ailleurs est oublié.
    expect(relu.relations[0]?.ailleurs).toBeUndefined();
  });

  it("sans présence, un schéma à pages reste au format 3 ; revenu à une page, il n'en garde aucune trace", () => {
    const d = decoupee();
    for (const e of d.schema.equipements) delete e.ailleurs;
    expect(JSON.parse(ecrireSchema(d.schema)).format).toBe(FORMAT_PAGES);
    expect(ecrireSchema(d.schema)).not.toContain("pageDuTrace");
    const e = decoupee();
    for (const p of e.creees) supprimerPage(e.schema, p.id);
    expect(e.schema.format).toBe(FORMAT);
    expect(JSON.stringify(e.schema)).not.toMatch(/ailleurs|pageDuTrace/);
    expect(e.schema.equipements).toHaveLength(10);
    // Un schéma d'une page qui en porterait par erreur les oublie.
    e.esx.ailleurs = [{ page: "p_x", position: { x: 0, y: 0 } }];
    e.cables.montee.pageDuTrace = "p_x";
    e.cables.montee.ailleurs = [{ page: "p_y", points: [] }];
    rangerLesPresences(e.schema);
    expect(JSON.stringify(e.schema)).not.toMatch(/ailleurs|pageDuTrace/);
    expect(aDesPresences(e.schema)).toBe(false);
    // Un schéma à pages sans rien de partagé n'est pas touché.
    const f = decoupee();
    for (const x of f.schema.equipements) delete x.ailleurs;
    for (const l of [...f.schema.liens, ...f.schema.relations]) delete l.pageDuTrace;
    const avant = JSON.stringify(f.schema);
    rangerLesPresences(f.schema);
    expect(JSON.stringify(f.schema)).toBe(avant);
  });
});

describe("un équipement sur plusieurs pages : retirer, copier, dupliquer", () => {
  it("retiré d'une page, il reste sur les autres avec ses câbles ; retiré de la dernière, il quitte le schéma", () => {
    const d = decoupee();
    d.schema.groupes.push({ id: "g_1", nom: "Baie", genre: "zone", page: d.ensemble, membres: [d.esx.id, d.serveur.id], position: { x: 0, y: 0 }, taille: { largeur: 10, hauteur: 10 } });
    retirerEquipements(d.schema, new Set([d.esx.id, d.serveur.id]));
    // Ils quittent la vue d'ensemble, pas le schéma.
    expect(d.schema.equipements).toHaveLength(10);
    expect(pagesDeLEquipement(d.schema, d.esx)).toEqual([d.serveurs, d.virtualisation]);
    expect(pagesDeLEquipement(d.schema, d.serveur)).toEqual([d.serveurs]);
    expect(d.schema.groupes[0]?.membres).toEqual([]);
    expect(d.schema.liens).toHaveLength(7);
    projeter(d.schema, d.ensemble);
    expect(d.cables.versEsx.pageDuTrace).toBeUndefined();
    projeter(d.schema, d.serveurs);
    retirerEquipements(d.schema, new Set([d.serveur.id]));
    expect(d.schema.equipements).toHaveLength(9);
    expect(d.schema.liens).toHaveLength(6);
    // « Partout » ne regarde pas les pages.
    retirerEquipements(d.schema, new Set([d.sw.id]), true);
    expect(d.schema.equipements).toHaveLength(8);
    expect(d.schema.liens).toHaveLength(3);
  });

  it("en mode simplifié, un équipement qui reste ailleurs garde ses câbles", () => {
    const d = decoupee();
    effacer(d.schema, new Set([d.sw.id]));
    expect(d.schema.equipements).toHaveLength(10);
    expect(d.schema.liens).toHaveLength(7);
    for (const p of [d.coeurEtAcces, d.postes]) {
      projeter(d.schema, p);
      effacer(d.schema, new Set([d.sw.id]));
    }
    expect(d.schema.equipements).toHaveLength(9);
    expect(d.schema.liens).toHaveLength(4);
  });

  it("supprimer une page n'emporte que ce qui n'était que sur elle", () => {
    const d = decoupee();
    const seul = pose(d.schema, "serveur", "Seul", 0, 0);
    seul.page = d.serveurs;
    d.schema.ensembles = [{ id: "e_1", membres: [d.esx.id, d.serveur.id] }];
    supprimerPage(d.schema, d.serveurs);
    expect(d.schema.equipements.map((e) => e.nom)).not.toContain("Seul");
    expect(d.schema.equipements).toHaveLength(10);
    expect(pagesDeLEquipement(d.schema, d.esx)).toEqual([d.ensemble, d.virtualisation]);
    expect(d.schema.ensembles).toEqual([{ id: "e_1", membres: [d.esx.id, d.serveur.id] }]);
    // La vue d'ensemble supprimée : chacun reste sur la page de son rôle ; le serveur, qui n'en a plus, part.
    supprimerPage(d.schema, d.ensemble);
    expect(d.schema.equipements).toHaveLength(9);
    expect(d.schema.equipements.find((e) => e.id === d.serveur.id)).toBeUndefined();
    expect(pagesDeLEquipement(d.schema, d.sw)).toEqual([d.coeurEtAcces, d.postes]);
  });

  it("une copie n'est que sur la page où elle arrive ; une page dupliquée prend les places d'ici", () => {
    const d = decoupee();
    d.h1.points = [{ x: 480, y: 420 }];
    const contenu = copierEquipements(d.schema, new Set([d.esx.id, d.vm1.id, d.routeur.id, d.coeur.id]));
    const colles = collerEquipements(d.schema, contenu);
    const copies = d.schema.equipements.filter((e) => colles.includes(e.id));
    expect(copies.every((e) => e.ailleurs === undefined && e.page === undefined)).toBe(true);
    expect(d.schema.liens.at(-1)?.pageDuTrace).toBeUndefined();
    expect(d.schema.relations.at(-1)).toMatchObject({ points: [{ x: 520, y: 460 }] });
    expect(d.schema.relations.at(-1)?.pageDuTrace).toBeUndefined();
    retirerEquipements(d.schema, new Set(colles));

    const ici = placeSurLaPage(d.schema, d.esx, d.virtualisation);
    const copie = dupliquerPage(d.schema, d.virtualisation);
    const double = d.schema.equipements.find((e) => e.page === copie.id && e.nom.startsWith("ESXi 1"));
    expect(double?.position).toEqual(ici);
    expect(double?.ailleurs).toBeUndefined();
    expect(surLaPage(d.schema, copie.id).equipements).toHaveLength(3);
  });

  it("des pages copiées vers un autre schéma emportent leurs équipements, une fois, avec leurs présences entre elles", () => {
    const d = decoupee();
    const cible = schemaVide("Autre");
    const transfert = copierPages(d.schema, [d.serveurs, d.virtualisation], cible);
    expect(transfert.pages.map((p) => p.nom)).toEqual(["Serveurs et stockage", "Virtualisation"]);
    expect(cible.equipements.map((e) => e.nom).sort()).toEqual(["ESXi 1", "Serveur 1", "VM 1", "VM 2"]);
    const esx = cible.equipements.find((e) => e.nom === "ESXi 1") as Equipement;
    expect(pagesDeLEquipement(cible, esx)).toEqual(pagesDe(cible).map((p) => p.id));
    expect(esx.position).toEqual(placeSurLaPage(d.schema, d.esx, d.serveurs));
    expect(lireSchema(ecrireSchema(cible)).schema.format).toBe(FORMAT_PRESENCES);
    // Le schéma d'origine n'a pas bougé.
    expect(d.esx.page).toBe(d.ensemble);
    // Une seule page prise : l'équipement n'y est qu'une fois, à sa place de cette page.
    const { schema: seule } = schemaDeLaPage(d.schema, d.virtualisation);
    expect(seule.equipements).toHaveLength(3);
    expect(JSON.stringify(seule)).not.toMatch(/ailleurs|pageDuTrace/);
    expect(seule.equipements.find((e) => e.nom === "ESXi 1")?.position).toEqual(placeSurLaPage(d.schema, d.esx, d.virtualisation));
    // Le schéma entier, lui, garde tout.
    const tout = schemaVide("Tout");
    copierPages(
      d.schema,
      pagesDe(d.schema).map((p) => p.id),
      tout,
    );
    expect(tout.equipements).toHaveLength(10);
    expect([...equipementsParPage(tout).values()]).toEqual([10, 4, 2, 3, 3]);
  });

  it("un modèle tiré d'une page n'a qu'une page ; tiré du schéma, il garde les présences sous ses nouveaux identifiants", () => {
    const d = decoupee();
    const page = modeleDepuisSchema(d.schema, "Machines", "", d.virtualisation);
    expect(page.equipements).toHaveLength(3);
    expect(JSON.stringify(page)).not.toMatch(/ailleurs|pageDuTrace/);
    const tout = modeleDepuisSchema(d.schema, "Salle", "");
    const ids = new Set(pagesDe(tout).map((p) => p.id));
    const esx = tout.equipements.find((e) => e.nom === "ESXi 1");
    expect(esx?.ailleurs?.every((p) => ids.has(p.page))).toBe(true);
    expect(esx?.ailleurs).toHaveLength(2);
    expect(tout.liens.every((l) => l.pageDuTrace === undefined || ids.has(l.pageDuTrace))).toBe(true);
    expect(ids.has(d.ensemble)).toBe(false);
  });
});

describe("découper en pages : la revue le propose à partir de vingt équipements", () => {
  it("une page de vingt équipements à elle a sa carte « Lisibilité » ; découpée, elle ne l'a plus", () => {
    const { schema, sw } = salle();
    const carte = () => pointsCalcules(schema).find((p) => p.decouper !== undefined);
    expect(carte()).toBeUndefined();
    for (let k = 3; k <= 12; k++) connecter(schema, port(sw, k), port(pose(schema, "pc", `PC ${k}`, k * 120, 700)));
    expect(seulsSurLaPage(schema, "")).toBe(SEUIL_DE_DECOUPAGE);
    expect(carte()).toMatchObject({
      famille: "lisibilite",
      titre: "La page « Page 1 » porte 20 équipements",
      detail: "Au-delà de 20 équipements, un plan ne se lit plus d'un regard. Elle peut se découper en 4 pages par rôle : celle-ci reste, en vue d'ensemble.",
      decouper: "",
      objets: [],
    });
    decouper(schema, "", { vueDEnsemble: "Vue d'ensemble", pages: proposerDecoupage(schema).pages });
    expect(carte()).toBeUndefined();
    // Une page de vingt équipements d'un seul rôle : rien à proposer.
    const plat = schemaVide("Plat");
    for (let k = 0; k < 20; k++) pose(plat, "switch", `SW ${k}`, k * 100, 0);
    expect(pointsCalcules(plat).find((p) => p.decouper !== undefined)).toBeUndefined();
  });
});
