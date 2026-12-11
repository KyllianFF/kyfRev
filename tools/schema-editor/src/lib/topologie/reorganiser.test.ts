import { describe, expect, it } from "vitest";
import type { Equipement, Schema } from "./modele";
import { choisirRoutes } from "./dessin";
import { lireSchema } from "./format";
import { reglerTraceCables, schemaVide, traceCablesDe } from "./modele";
import { ajouterInterface, connecter, creerEquipement, relier } from "./operations";
import { reglesDeServices } from "./regles";
import { appliquerReorganisation, PAR_LIGNE, reorganiser, strateDe, texteDeLaReorganisation } from "./reorganiser";

// « Réorganiser » (rangée 51) : les strates, six de front au plus, les préréglages qui respectent les réglages faits à la main.

function poser(schema: Schema, type: string, nom: string, x = 0, y = 0): Equipement {
  const e = creerEquipement(schema, type, { x, y });
  e.nom = nom;
  return e;
}
function cabler(schema: Schema, a: Equipement, b: Equipement) {
  const port = (e: Equipement) => ({ equipement: e.id, interface: ajouterInterface(schema, e.id).id });
  return connecter(schema, port(a), port(b));
}

/** Une salle serveurs à deux cœurs, tout doublé : un routeur, quatre switches, deux serveurs, un hyperviseur, du stockage, trois VM. */
function salle() {
  const schema = schemaVide("Salle serveurs");
  const e: Record<string, Equipement> = {};
  const types: [string, string, number, number][] = [
    ["rout", "routeur", 80, -220], ["net", "internet", 80, -380], ["c1", "switch-coeur", 240, -40], ["c2", "switch-coeur", -100, -40],
    ["sp2", "serveur", -260, -120], ["sp1", "serveur", -260, 60], ["sw1", "switch", -180, 240], ["sw2", "switch", -20, 240],
    ["sw3", "switch", 140, 240], ["sw4", "switch", 300, 240], ["baie", "baie-stockage", 420, -120], ["lto", "bibliotheque-bandes", 420, 60],
    ["vm1", "machine-virtuelle", -960, -140], ["vm2", "machine-virtuelle", -960, -20], ["esxi", "esxi", -420, -40], ["vm3", "machine-virtuelle", -960, 100],
  ];
  for (const [nom, type, x, y] of types) e[nom] = poser(schema, type, nom, x, y);
  const lien = (a: string, b: string) => cabler(schema, e[a] as Equipement, e[b] as Equipement);
  lien("net", "rout");
  for (const coeur of ["c1", "c2"]) {
    lien(coeur, "rout");
    for (const bas of ["sp1", "sp2", "sw1", "sw2", "sw3", "sw4", "baie", "lto"]) lien(bas, coeur);
  }
  lien("esxi", "sp2");
  lien("esxi", "sp1");
  return { schema, e };
}

const lignesDe = (schema: Schema, places: ReadonlyMap<string, { x: number; y: number }>) => {
  const parY = new Map<number, string[]>();
  for (const e of [...schema.equipements].sort((a, b) => (places.get(a.id)?.x ?? 0) - (places.get(b.id)?.x ?? 0))) {
    const y = places.get(e.id)?.y ?? 0;
    parY.set(y, [...(parY.get(y) ?? []), e.nom]);
  }
  return [...parY.entries()].sort((a, b) => a[0] - b[0]).map(([, noms]) => noms);
};

describe("les strates", () => {
  it("range chaque type dans sa strate, de l'extérieur aux terminaux", () => {
    const schema = schemaVide("Types");
    const strate = (type: string) => strateDe(poser(schema, type, type));
    expect(["internet", "cloud", "reseau-operateur"].map(strate)).toEqual([0, 0, 0]);
    expect(["routeur", "pare-feu", "modem", "cpe"].map(strate)).toEqual([1, 1, 1, 1]);
    expect(["switch-coeur", "switch-distribution"].map(strate)).toEqual([2, 2]);
    expect(["switch", "serveur", "esxi", "nas", "baie-stockage", "bibliotheque-bandes"].map(strate)).toEqual([3, 3, 3, 3, 3, 3]);
    expect(["machine-virtuelle", "conteneur", "pc", "imprimante", "point-acces"].map(strate)).toEqual([4, 4, 4, 4, 4]);
  });

  it("range la salle serveurs en cinq strates, jamais plus de six de front, les semblables ensemble", () => {
    const { schema, e } = salle();
    const r = reorganiser(schema, undefined);
    expect(r).not.toBeNull();
    if (!r) return;
    const lignes = lignesDe(schema, r.places);
    expect(lignes.map((l) => [...l].sort())).toEqual([["net"], ["rout"], ["c1", "c2"], ["sw1", "sw2", "sw3", "sw4"], ["baie", "esxi", "lto", "sp1", "sp2"], ["vm1", "vm2", "vm3"]]);
    expect(Math.max(...lignes.map((l) => l.length))).toBeLessThanOrEqual(PAR_LIGNE);
    expect(r).toMatchObject({ strates: 5, lignes: 6, bouges: 16 });
    // L'hyperviseur entre les deux serveurs qu'un câble lui relie.
    const serveurs = lignes[4] as string[];
    expect(Math.abs(serveurs.indexOf("esxi") - serveurs.indexOf("sp1"))).toBe(1);
    expect(Math.abs(serveurs.indexOf("esxi") - serveurs.indexOf("sp2"))).toBe(1);
    const x = (nom: string) => r.places.get((e[nom] as Equipement).id)?.x ?? 0;
    // Un seul hyperviseur : les trois VM sous lui, sans relation « Hébergement ».
    expect(x("vm2")).toBe(x("esxi"));
    expect(reglesDeServices(schema).some((p) => p.cle.startsWith("calcul:sans-hote:"))).toBe(false);
    // À angle, chaque câble descend droit de son palier : aucune descente ne tombe sur un équipement d'une rangée traversée.
    const place = (id: string) => r.places.get(id) as { x: number; y: number };
    for (const lien of schema.liens) {
      const [a, b] = [place(lien.a.equipement), place(lien.b.equipement)];
      const [haut, bas] = a.y < b.y ? [a, b] : [b, a];
      for (const autre of r.places.values()) expect(autre.y > haut.y && autre.y < bas.y && Math.abs(autre.x - bas.x) < 40).toBe(false);
    }
    appliquerReorganisation(schema, r);
    expect(schema.cablesEnPeigne).toBe(true);
  });

  it("laisse à part les VM sans hôte quand il y a plusieurs hyperviseurs, et la revue le dit", () => {
    const { schema, e } = salle();
    const second = poser(schema, "proxmox", "pve", 500, 200);
    cabler(schema, second, e.c1 as Equipement);
    relier(schema, { genre: "hebergement", de: second.id, vers: (e.vm3 as Equipement).id });
    const r = reorganiser(schema, undefined);
    const x = (nom: Equipement) => r?.places.get(nom.id)?.x ?? 0;
    expect(x(e.vm3 as Equipement)).toBe(x(second));
    const point = reglesDeServices(schema).find((p) => p.cle.startsWith("calcul:sans-hote:"));
    expect(point?.titre).toBe("Conseil : rattacher 2 machines à leur hyperviseur");
    expect(point?.detail).toContain("vm1 et vm2 n'ont pas de relation « Hébergement »");
    expect(point?.objets).toEqual([(e.vm1 as Equipement).id, (e.vm2 as Equipement).id]);
    relier(schema, { genre: "hebergement", de: (e.esxi as Equipement).id, vers: (e.vm1 as Equipement).id });
    expect(reglesDeServices(schema).find((p) => p.cle.startsWith("calcul:sans-hote:"))?.titre).toBe("Conseil : rattacher « vm2 » à son hyperviseur");
  });

  it("met côte à côte ce qu'un flux ou un accès au stockage relie, et coupe en lignes égales une famille de plus de six", () => {
    const schema = schemaVide("Étage");
    const coeur = poser(schema, "switch-coeur", "core", 0, 0);
    const switches = Array.from({ length: 8 }, (_, k) => poser(schema, "switch", `sw${k}`, k * 100, 200));
    for (const s of switches) cabler(schema, s, coeur);
    const [esxi, nas] = [poser(schema, "esxi", "esxi", -300, 200), poser(schema, "nas", "nas", 1200, 200)];
    const [a, b] = [poser(schema, "serveur", "a", 300, 210), poser(schema, "serveur", "b", 600, 210)];
    for (const s of [esxi, nas, a, b]) cabler(schema, s, coeur);
    relier(schema, { genre: "stockage", de: esxi.id, vers: nas.id });
    relier(schema, { genre: "flux", de: esxi.id, vers: esxi.id });
    const r = reorganiser(schema, undefined);
    if (!r) throw new Error("rien");
    const lignes = lignesDe(schema, r.places);
    expect(lignes.map((l) => l.length)).toEqual([1, 4, 4, 4]);
    const serveurs = lignes[1] as string[];
    expect(Math.abs(serveurs.indexOf("esxi") - serveurs.indexOf("nas"))).toBe(1);
  });

  it("ne déplace ni un équipement verrouillé ni un équipement rangé dans une zone, et ne propose rien d'un équipement seul", () => {
    const { schema, e } = salle();
    // Les trois VM dans un cadre dessiné, sans en être membres : elles y restent.
    schema.annotations.push({ id: "n_1", texte: "Virtualisation", position: { x: -1020, y: -220 }, largeur: 200, hauteur: 400, forme: "rectangle" });
    expect(reorganiser(schema, undefined)?.places.has((e.vm1 as Equipement).id)).toBe(false);
    (e.rout as Equipement).verrou = true;
    schema.groupes.push({ id: "g_1", nom: "Baie A", genre: "zone", membres: [(e.lto as Equipement).id], position: { x: 380, y: 20 }, taille: { largeur: 100, hauteur: 90 } });
    const r = reorganiser(schema, undefined);
    expect(r?.places.has((e.rout as Equipement).id)).toBe(false);
    expect(r?.places.has((e.lto as Equipement).id)).toBe(false);
    const seul = schemaVide("Seul");
    poser(seul, "switch", "sw");
    expect(reorganiser(seul, undefined)).toBeNull();
  });
});

describe("les préréglages d'un schéma dense", () => {
  it("passe les câbles à angle, les étiquettes en épuré et les tailles par rôle, en un geste", () => {
    const { schema, e } = salle();
    const r = reorganiser(schema, undefined);
    if (!r) throw new Error("rien");
    expect(r).toMatchObject({ cables: true, epure: true });
    expect(texteDeLaReorganisation(r)).toBe("Rangé en 5 strates · câbles à angle · étiquettes épurées · tailles par rôle. Ctrl+Z pour annuler.");
    appliquerReorganisation(schema, r);
    expect(traceCablesDe(schema)).toBe("coudes");
    expect(schema.affichage?.densite).toBe("epure");
    const taille = (nom: string) => (e[nom] as Equipement).taille;
    expect(["rout", "c1", "c2"].map(taille)).toEqual(["grand", "grand", "grand"]);
    expect(["sw1", "sw4", "vm1", "lto"].map(taille)).toEqual(["petit", "petit", "petit", "petit"]);
    expect(["net", "sp1", "esxi", "baie"].map(taille)).toEqual([undefined, undefined, undefined, undefined]);
  });

  it("ne touche à rien de ce qui a été réglé à la main", () => {
    const { schema, e } = salle();
    schema.cablesCourbes = true;
    schema.affichage = { densite: "detaille" };
    (e.c1 as Equipement).taille = "petit";
    (e.sw1 as Equipement).taille = "grand";
    const r = reorganiser(schema, undefined);
    if (!r) throw new Error("rien");
    expect(r).toMatchObject({ cables: false, epure: false, densiteGardee: "detaille" });
    expect(texteDeLaReorganisation(r)).toBe("Rangé en 5 strates · tailles par rôle. Étiquettes laissées en « Détaillé », votre réglage. Ctrl+Z pour annuler.");
    appliquerReorganisation(schema, r);
    expect(traceCablesDe(schema)).toBe("courbes");
    expect(schema.affichage?.densite).toBe("detaille");
    expect(schema.cablesEnPeigne).toBeUndefined();
    expect([(e.c1 as Equipement).taille, (e.sw1 as Equipement).taille, (e.c2 as Equipement).taille]).toEqual(["petit", "grand", "grand"]);
    schema.affichage = { densite: "epure" };
    expect(reorganiser(schema, undefined)?.densiteGardee).toBeUndefined();
  });

  it("garde en taille normale un switch d'accès de plus de huit câbles, et ne prérègle rien d'un petit schéma", () => {
    const { schema, e } = salle();
    const postes = Array.from({ length: 8 }, (_, k) => poser(schema, "pc", `pc${k}`, k * 60, 500));
    for (const p of postes) cabler(schema, p, e.sw1 as Equipement);
    const r = reorganiser(schema, undefined);
    expect(r?.tailles.has((e.sw1 as Equipement).id)).toBe(false);
    expect(r?.tailles.get((e.sw2 as Equipement).id)).toBe("petit");

    const petit = schemaVide("Petit");
    const [routeur, sw, pc] = [poser(petit, "routeur", "r", 300, 300), poser(petit, "switch", "sw", 0, 0), poser(petit, "pc", "pc", 100, -200)];
    cabler(petit, routeur, sw);
    cabler(petit, sw, pc);
    const rp = reorganiser(petit, undefined);
    if (!rp) throw new Error("rien");
    expect(rp).toMatchObject({ cables: false, epure: false, strates: 3, lignes: 3 });
    expect(rp.tailles.size).toBe(0);
    expect(texteDeLaReorganisation(rp)).toBe("Rangé en 3 strates. Ctrl+Z pour annuler.");
    const seule = schemaVide("Une strate");
    poser(seule, "pc", "a");
    poser(seule, "pc", "b", 50, 0);
    expect(texteDeLaReorganisation(reorganiser(seule, undefined) as NonNullable<ReturnType<typeof reorganiser>>)).toBe("Rangé en 1 strate. Ctrl+Z pour annuler.");
  });

  it("reconnaît une maille sous dix équipements : deux cœurs et trois switches reliés aux deux", () => {
    const schema = schemaVide("Maille");
    const coeurs = [poser(schema, "switch-coeur", "c1", 0, 0), poser(schema, "switch-coeur", "c2", 200, 0)];
    const switches = ["a", "b", "c"].map((nom, k) => poser(schema, "switch", nom, k * 100, 200));
    for (const s of switches) for (const c of coeurs) cabler(schema, s, c);
    expect(reorganiser(schema, undefined)?.cables).toBe(true);
    schema.liens.pop();
    expect(reorganiser(schema, undefined)?.cables).toBe(false);
  });
});

describe("les câbles à angle en peignes", () => {
  it("donne à chaque cœur son palier, juste sous lui, et pose côte à côte les deux câbles d'un même switch", () => {
    const { schema, e } = salle();
    appliquerReorganisation(schema, reorganiser(schema, undefined) as NonNullable<ReturnType<typeof reorganiser>>);
    const routes = choisirRoutes(schema, schema.liens, schema.equipements, new Map());
    const [gauche, droite] = [e.c1 as Equipement, e.c2 as Equipement].sort((a, b) => a.position.x - b.position.x) as [Equipement, Equipement];
    const routeDe = (haut: Equipement, bas: Equipement) => {
      const lien = schema.liens.find((l) => [l.a.equipement, l.b.equipement].includes(haut.id) && [l.a.equipement, l.b.equipement].includes(bas.id));
      const route = routes.get(lien?.id ?? "");
      // Vue du haut vers le bas, quel que soit le sens où le câble a été tiré.
      return { forme: route?.forme, palier: route?.palier, enBas: lien?.a.equipement === haut.id ? route?.arrivee : route?.depart };
    };
    for (const bas of ["sw1", "sw2", "sw3", "sw4", "sp1", "baie"].map((nom) => e[nom] as Equipement)) {
      expect(routeDe(gauche, bas)).toEqual({ forme: "z-vertical", palier: gauche.position.y + 72, enBas: -5 });
      expect(routeDe(droite, bas)).toEqual({ forme: "z-vertical", palier: droite.position.y + 86, enBas: 5 });
    }
    // Les deux cœurs sous le routeur : un seul palier, chacun son arrivée au milieu.
    expect(routeDe(e.rout as Equipement, gauche)).toEqual({ forme: "z-vertical", palier: (e.rout as Equipement).position.y + 72, enBas: 0 });

    // Un équipement posé sur la descente : ce câble-là reprend le tracé ordinaire, sans palier imposé.
    const sw1 = e.sw1 as Equipement;
    poser(schema, "pc", "obstacle", sw1.position.x - 5, sw1.position.y - 40);
    const apres = choisirRoutes(schema, schema.liens, schema.equipements, new Map());
    const gene = schema.liens.find((l) => [l.a.equipement, l.b.equipement].includes(gauche.id) && [l.a.equipement, l.b.equipement].includes(sw1.id));
    expect(apres.get(gene?.id ?? "")?.palier).toBeUndefined();
  });

  it("s'écrit dans le schéma, se relit, et s'efface dès qu'un autre tracé est choisi", () => {
    const { schema } = salle();
    appliquerReorganisation(schema, reorganiser(schema, undefined) as NonNullable<ReturnType<typeof reorganiser>>);
    expect(lireSchema(JSON.parse(JSON.stringify(schema))).schema.cablesEnPeigne).toBe(true);
    reglerTraceCables(schema, "coudes");
    expect(schema.cablesEnPeigne).toBeUndefined();
    expect(traceCablesDe(schema)).toBe("coudes");
    // Sans la clé, le tracé à angle reste celui d'avant : aucun palier imposé.
    expect([...choisirRoutes(schema, schema.liens, schema.equipements, new Map()).values()].every((r) => r.palier === undefined)).toBe(true);
  });
});
