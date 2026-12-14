import { describe, expect, it } from "vitest";
import type { Equipement, Schema } from "./modele";
import { choisirRoutes } from "./dessin";
import { lireSchema } from "./format";
import { reglerTraceCables, schemaVide, traceCablesDe } from "./modele";
import { ajouterInterface, connecter, creerEquipement, relier } from "./operations";
import { reglesDeServices } from "./regles";
import { genesDe } from "./revue";
import { appliquerReorganisation, reorganiser, strateDe, texteDeLaReorganisation } from "./reorganiser";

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

describe("la hiérarchie", () => {
  it("range chaque type dans sa strate, de l'extérieur aux terminaux", () => {
    const schema = schemaVide("Types");
    const strate = (type: string) => strateDe(poser(schema, type, type));
    expect(["internet", "cloud", "reseau-operateur"].map(strate)).toEqual([0, 0, 0]);
    expect(["routeur", "pare-feu", "modem", "cpe"].map(strate)).toEqual([1, 1, 1, 1]);
    expect(["switch-coeur", "switch-distribution"].map(strate)).toEqual([2, 2]);
    expect(["switch", "serveur", "esxi", "nas", "baie-stockage", "bibliotheque-bandes"].map(strate)).toEqual([3, 3, 3, 3, 3, 3]);
    expect(["machine-virtuelle", "conteneur", "pc", "imprimante", "point-acces"].map(strate)).toEqual([4, 4, 4, 4, 4]);
  });

  it("dessine la salle serveurs comme un cœur de réseau : l'accès dessous, serveurs à gauche, stockage à droite", () => {
    const { schema, e } = salle();
    const r = reorganiser(schema, undefined);
    if (!r) throw new Error("rien");
    expect(r.reconnue).toMatchObject({ topologie: "hybride", base: "etoile-etendue" });
    expect(r).toMatchObject({ disposition: "hierarchie", conseillee: "hierarchie", strates: 4, lignes: 4 });
    const ou = (nom: string) => r.places.get((e[nom] as Equipement).id) as { x: number; y: number };
    // Quatre rangées au milieu, jamais plus de six de front : Internet, le routeur, les deux cœurs, les quatre switches.
    const coeur = ou("c1").y;
    expect(ou("c2").y).toBe(coeur);
    expect(["sw1", "sw2", "sw3", "sw4"].map((n) => ou(n).y - coeur)).toEqual([150, 150, 150, 150]);
    expect(ou("rout").y).toBeLessThan(coeur);
    expect(ou("net").y).toBeLessThan(ou("rout").y);
    const [gauche, droite] = [Math.min(ou("c1").x, ou("c2").x), Math.max(ou("c1").x, ou("c2").x)];
    expect((ou("sw1").x + ou("sw2").x + ou("sw3").x + ou("sw4").x) / 4).toBe((gauche + droite) / 2);
    // Les serveurs à gauche du cœur, un peu au-dessus de lui, l'un sur l'autre ; le stockage en face, à droite.
    expect([ou("sp1").x, ou("sp2").x]).toEqual([gauche - 225, gauche - 225]);
    expect([ou("sp1").y, ou("sp2").y].sort((a, b) => a - b)).toEqual([coeur - 270, coeur - 110]);
    expect([ou("baie").x, ou("lto").x]).toEqual([droite + 225, droite + 225]);
    expect([ou("baie").y, ou("lto").y].sort((a, b) => a - b)).toEqual([coeur - 270, coeur - 110]);
    // L'hyperviseur, câblé aux deux serveurs et pas au cœur : une colonne plus loin, entre eux ; ses VM au-delà.
    expect(ou("esxi")).toEqual({ x: gauche - 225 - 180, y: coeur - 190 });
    expect(["vm1", "vm2", "vm3"].map((n) => ou(n).x)).toEqual([ou("esxi").x - 144, ou("esxi").x - 144, ou("esxi").x - 144]);
    expect(reglesDeServices(schema).some((p) => p.cle.startsWith("calcul:sans-hote:"))).toBe(false);
    // Avec des équipements de côté, le routeur monte : leurs câbles passent entre lui et le cœur.
    expect(coeur - ou("rout").y).toBe(210);
    // En câbles droits, aucun câble ne passe sur un équipement, et rien ne se croise hors des liens doublés.
    for (const equipement of schema.equipements) equipement.position = r.places.get(equipement.id) ?? equipement.position;
    expect(genesDe(schema)).toMatchObject({ croisements: 0, survols: 0 });
  });

  it("passe au-dessus ce qui en précède un autre de sa strate, sans compter ce qui est rangé de côté (essai.75)", () => {
    // Une CPE câblée au pare-feu : sur sa ligne, au-dessus de lui.
    const bordure = schemaVide("Bordure");
    const [net, cpe, fw, coeur] = [poser(bordure, "internet", "net"), poser(bordure, "cpe", "cpe", 10), poser(bordure, "pare-feu", "fw", 20), poser(bordure, "switch-coeur", "coeur", 30)];
    cabler(bordure, net, cpe);
    cabler(bordure, cpe, fw);
    cabler(bordure, fw, coeur);
    const rangee = reorganiser(bordure, undefined, "hierarchie");
    expect(lignesDe(bordure, rangee?.places ?? new Map())).toEqual([["net"], ["cpe"], ["fw"], ["coeur"]]);
    // Un switch d'accès câblé à l'hyperviseur rangé à côté du cœur : il reste sur la ligne des autres switches.
    const { schema, e } = salle();
    cabler(schema, e.sw2 as Equipement, e.esxi as Equipement);
    const r = reorganiser(schema, undefined);
    const y = (nom: string) => r?.places.get((e[nom] as Equipement).id)?.y;
    expect(new Set(["sw1", "sw2", "sw3", "sw4"].map(y)).size).toBe(1);
  });

  it("garde une seule rangée quand la strate tient en six, et laisse à part les VM sans hôte quand il y a plusieurs hyperviseurs", () => {
    const schema = schemaVide("Petit cœur");
    const coeur = poser(schema, "switch-coeur", "core", 0, 0);
    const bas = ["switch", "switch", "serveur", "esxi", "proxmox", "nas"].map((type, k) => poser(schema, type, `b${k}`, k * 70, 300));
    for (const b of bas) cabler(schema, b, coeur);
    const vms = [0, 1].map((k) => poser(schema, "machine-virtuelle", `vm${k}`, -500, k * 80));
    relier(schema, { genre: "hebergement", de: (bas[3] as Equipement).id, vers: (vms[0] as Equipement).id });
    const r = reorganiser(schema, undefined);
    if (!r) throw new Error("rien");
    const y = (x: Equipement) => r.places.get(x.id)?.y ?? 0;
    expect(new Set(bas.map(y)).size).toBe(1);
    expect(r.lignes).toBe(4);
    // vm0 sous son hôte ; vm1, sans hôte, sur sa ligne à elle.
    expect(r.places.get((vms[0] as Equipement).id)?.x).toBe(r.places.get((bas[3] as Equipement).id)?.x);
    expect(y(vms[1] as Equipement)).toBeGreaterThan(y(vms[0] as Equipement));
    const point = reglesDeServices(schema).find((p) => p.cle.startsWith("calcul:sans-hote:"));
    expect(point?.titre).toBe("Conseil : rattacher « vm1 » à son hyperviseur");
    const autre = poser(schema, "machine-virtuelle", "vm2", -500, 200);
    expect(reglesDeServices(schema).find((p) => p.cle.startsWith("calcul:sans-hote:"))?.titre).toBe("Conseil : rattacher 2 machines à leur hyperviseur");
    expect(reglesDeServices(schema).find((p) => p.cle.startsWith("calcul:sans-hote:"))?.detail).toContain("vm1 et vm2 n'ont pas de relation « Hébergement »");
    expect(autre.id).not.toBe("");
  });

  it("coupe en lignes égales une famille de plus de six, et met côte à côte ce qu'un flux relie", () => {
    const schema = schemaVide("Étage");
    const coeur = poser(schema, "switch-coeur", "core", 0, 0);
    const switches = Array.from({ length: 8 }, (_, k) => poser(schema, "switch", `sw${k}`, k * 100, 200));
    for (const s of switches) cabler(schema, s, coeur);
    const [esxi, nas] = [poser(schema, "esxi", "esxi", -300, 200), poser(schema, "nas", "nas", 1200, 200)];
    for (const s of [esxi, nas]) cabler(schema, s, coeur);
    relier(schema, { genre: "flux", de: (switches[0] as Equipement).id, vers: (switches[3] as Equipement).id });
    relier(schema, { genre: "flux", de: esxi.id, vers: esxi.id });
    const r = reorganiser(schema, undefined);
    if (!r) throw new Error("rien");
    // Le cœur, deux lignes de quatre switches, et les deux équipements de côté, à la même hauteur au-dessus du cœur.
    const lignes = lignesDe(schema, r.places);
    expect(lignes.map((l) => l.length)).toEqual([2, 1, 4, 4]);
    const premiere = lignes.find((l) => l.includes("sw0")) as string[];
    expect(Math.abs(premiere.indexOf("sw0") - premiere.indexOf("sw3"))).toBe(1);
    // Le serveur à gauche du cœur, le stockage à droite.
    expect(r.places.get(esxi.id)?.x).toBeLessThan(r.places.get(coeur.id)?.x ?? 0);
    expect(r.places.get(nas.id)?.x).toBeGreaterThan(r.places.get(coeur.id)?.x ?? 0);
  });

  it("ne déplace ni un équipement verrouillé, ni ce qui est dans une zone ou un cadre dessiné, et s'écarte du cadre", () => {
    const { schema, e } = salle();
    // Les trois VM dans un cadre dessiné, sans en être membres : elles y restent, et le plan rangé ne se pose pas dessus.
    schema.annotations.push({ id: "n_1", texte: "Virtualisation", position: { x: -1020, y: -220 }, largeur: 200, hauteur: 400, forme: "rectangle" });
    const avecCadre = reorganiser(schema, undefined);
    expect(avecCadre?.places.has((e.vm1 as Equipement).id)).toBe(false);
    expect(Math.min(...[...(avecCadre?.places.values() ?? [])].map((p) => p.x))).toBeGreaterThanOrEqual(-820 + 70);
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

describe("la topologie reconnue et les autres dispositions", () => {
  it("conseille l'anneau, l'étoile, la ligne ou le maillage entre pairs, et la hiérarchie dès que les rôles diffèrent", () => {
    const anneau = schemaVide("Anneau");
    const s = Array.from({ length: 5 }, (_, k) => poser(anneau, "switch", `s${k}`, k * 40, (k % 2) * 30));
    s.forEach((x, k) => cabler(anneau, x, s[(k + 1) % 5] as Equipement));
    const r = reorganiser(anneau, undefined);
    if (!r) throw new Error("rien");
    expect(r).toMatchObject({ disposition: "anneau", conseillee: "anneau", cables: false, peignes: false, strates: 0 });
    expect(r.reconnue?.topologie).toBe("anneau");
    expect(texteDeLaReorganisation(r)).toBe("Topologie : anneau. Rangé en anneau. Ctrl+Z pour annuler.");
    // Sur le cercle, deux voisins de câble sont à la même distance l'un de l'autre.
    const d = (a: Equipement, b: Equipement) => Math.round(Math.hypot((r.places.get(a.id)?.x ?? 0) - (r.places.get(b.id)?.x ?? 0), (r.places.get(a.id)?.y ?? 0) - (r.places.get(b.id)?.y ?? 0)));
    expect(new Set(s.map((x, k) => Math.round(d(x, s[(k + 1) % 5] as Equipement) / 4))).size).toBe(1);
    // La même page, rangée autrement à la demande.
    expect(reorganiser(anneau, undefined, "ligne")).toMatchObject({ disposition: "ligne", conseillee: "anneau" });
    expect(texteDeLaReorganisation(reorganiser(anneau, undefined, "hierarchie") as NonNullable<ReturnType<typeof reorganiser>>)).toBe("Topologie : anneau. Rangé en 1 strate. Ctrl+Z pour annuler.");

    // Un switch et ses postes : une étoile, mais deux rôles ; elle se dessine par niveaux.
    const etoile = schemaVide("Étoile");
    const centre = poser(etoile, "switch", "sw", 0, 0);
    for (let k = 0; k < 4; k++) cabler(etoile, poser(etoile, "pc", `pc${k}`, k * 30, 40), centre);
    expect(reorganiser(etoile, undefined)).toMatchObject({ disposition: "hierarchie", conseillee: "hierarchie", reconnue: { topologie: "etoile" } });
    expect(reorganiser(etoile, undefined, "etoile")?.places.get(centre.id)).toEqual({ x: 36, y: 32 });
  });
});

describe("les préréglages d'un schéma dense", () => {
  const prefixe = "Topologie : hybride (étoile étendue, équipements doublés). ";

  it("passe les câbles à angle, les étiquettes en épuré et les tailles par rôle, en un geste", () => {
    const { schema, e } = salle();
    const r = reorganiser(schema, undefined);
    if (!r) throw new Error("rien");
    expect(r).toMatchObject({ cables: true, epure: true, peignes: true });
    expect(texteDeLaReorganisation(r)).toBe(`${prefixe}Rangé en 4 strates · câbles à angle · étiquettes épurées · tailles par rôle. Ctrl+Z pour annuler.`);
    appliquerReorganisation(schema, r);
    expect(traceCablesDe(schema)).toBe("coudes");
    expect(schema.cablesEnPeigne).toBe(true);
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
    expect(r).toMatchObject({ cables: false, epure: false, peignes: false, densiteGardee: "detaille" });
    expect(texteDeLaReorganisation(r)).toBe(`${prefixe}Rangé en 4 strates · tailles par rôle. Étiquettes laissées en « Détaillé », votre réglage. Ctrl+Z pour annuler.`);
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
    expect(rp).toMatchObject({ cables: false, epure: false, peignes: false, strates: 3, lignes: 3, disposition: "hierarchie" });
    expect(rp.tailles.size).toBe(0);
    expect(texteDeLaReorganisation(rp)).toBe("Topologie : ligne. Rangé en 3 strates. Ctrl+Z pour annuler.");
    const seule = schemaVide("Sans câble");
    poser(seule, "pc", "a");
    poser(seule, "pc", "b", 50, 0);
    const rs = reorganiser(seule, undefined) as NonNullable<ReturnType<typeof reorganiser>>;
    expect(rs.reconnue).toBeNull();
    expect(texteDeLaReorganisation(rs)).toBe("Rangé en 1 strate. Ctrl+Z pour annuler.");
  });

  it("reconnaît une maille sous dix équipements : deux cœurs et trois switches reliés aux deux", () => {
    const schema = schemaVide("Maille");
    const coeurs = [poser(schema, "switch-coeur", "c1", 0, 0), poser(schema, "switch-coeur", "c2", 200, 0)];
    const switches = ["a", "b", "c"].map((nom, k) => poser(schema, "switch", nom, k * 100, 200));
    for (const s of switches) for (const c of coeurs) cabler(schema, s, c);
    expect(reorganiser(schema, undefined)).toMatchObject({ cables: true, disposition: "hierarchie", reconnue: { topologie: "maillage-partiel" } });
    schema.liens.pop();
    expect(reorganiser(schema, undefined)?.cables).toBe(false);
  });
});

describe("les câbles à angle en peignes", () => {
  it("donne à chaque cœur son palier, pose côte à côte les deux câbles d'un switch, et amène ceux de côté par le dessus", () => {
    const { schema, e } = salle();
    appliquerReorganisation(schema, reorganiser(schema, undefined) as NonNullable<ReturnType<typeof reorganiser>>);
    const routes = choisirRoutes(schema, schema.liens, schema.equipements, new Map());
    const [gauche, droite] = [e.c1 as Equipement, e.c2 as Equipement].sort((a, b) => a.position.x - b.position.x) as [Equipement, Equipement];
    const routeDe = (haut: Equipement, bas: Equipement) => {
      const lien = schema.liens.find((l) => [l.a.equipement, l.b.equipement].includes(haut.id) && [l.a.equipement, l.b.equipement].includes(bas.id));
      const route = routes.get(lien?.id ?? "");
      // Vue du haut vers le bas, quel que soit le sens où le câble a été tiré.
      const versLeBas = lien?.a.equipement === haut.id;
      return { forme: route?.forme, palier: route?.palier, enHaut: versLeBas ? route?.depart : route?.arrivee, enBas: versLeBas ? route?.arrivee : route?.depart, versLeBas };
    };
    // Les deux switches du bord ; ceux du milieu, à l'aplomb d'un cœur, ont un de leurs câbles tout droit.
    const bords = ["sw1", "sw2", "sw3", "sw4"].map((nom) => e[nom] as Equipement).sort((a, b) => a.position.x - b.position.x);
    for (const bas of [bords[0] as Equipement, bords[3] as Equipement]) {
      expect(routeDe(gauche, bas)).toMatchObject({ forme: "z-vertical", palier: gauche.position.y + 72, enBas: -5 });
      expect(routeDe(droite, bas)).toMatchObject({ forme: "z-vertical", palier: droite.position.y + 86, enBas: 5 });
    }
    // Les deux cœurs sous le routeur : un seul palier, chacun son arrivée au milieu.
    expect(routeDe(e.rout as Equipement, gauche)).toMatchObject({ forme: "z-vertical", palier: (e.rout as Equipement).position.y + 72, enBas: 0 });
    // Un serveur à gauche : à l'horizontale puis en descente sur chaque cœur. Le câble du cœur lointain part au-dessus de
    // l'autre ; le serveur du haut arrive plus près du milieu du cœur que celui du bas.
    const [basse, haute] = [e.sp1 as Equipement, e.sp2 as Equipement].sort((a, b) => b.position.y - a.position.y) as [Equipement, Equipement];
    const pres = routeDe(haute, gauche);
    expect(pres.forme).toBe(pres.versLeBas ? "l-horizontal" : "l-vertical");
    expect(pres).toMatchObject({ palier: undefined, enHaut: 5, enBas: -8 });
    expect(routeDe(haute, droite)).toMatchObject({ enHaut: -5, enBas: -8 });
    expect(routeDe(basse, gauche)).toMatchObject({ enHaut: 5, enBas: -15 });
    // Le stockage à droite : le miroir.
    const stock = [e.baie as Equipement, e.lto as Equipement].sort((a, b) => a.position.y - b.position.y)[0] as Equipement;
    expect(routeDe(stock, droite)).toMatchObject({ enHaut: 5, enBas: 8 });

    // Un équipement posé sur la descente : ce câble-là reprend le tracé ordinaire, sans palier imposé.
    const sw1 = e.sw1 as Equipement;
    poser(schema, "pc", "obstacle", sw1.position.x - 5, sw1.position.y - 40);
    const apres = choisirRoutes(schema, schema.liens, schema.equipements, new Map());
    const gene = schema.liens.find((l) => [l.a.equipement, l.b.equipement].includes(gauche.id) && [l.a.equipement, l.b.equipement].includes(sw1.id));
    expect(apres.get(gene?.id ?? "")?.palier).toBeUndefined();
  });

  it("s'écrit dans le schéma, se relit, et revient quand on repasse à angle après un autre tracé", () => {
    const { schema } = salle();
    appliquerReorganisation(schema, reorganiser(schema, undefined) as NonNullable<ReturnType<typeof reorganiser>>);
    expect(lireSchema(JSON.parse(JSON.stringify(schema))).schema.cablesEnPeigne).toBe(true);
    const paliers = () => [...choisirRoutes(schema, schema.liens, schema.equipements, new Map()).values()].filter((r) => r.palier !== undefined).length;
    expect(paliers()).toBe(8);
    reglerTraceCables(schema, "droits");
    reglerTraceCables(schema, "coudes");
    expect(schema.cablesEnPeigne).toBe(true);
    expect(paliers()).toBe(8);
    // Sans la clé, le tracé à angle reste celui d'avant : aucun palier imposé.
    delete schema.cablesEnPeigne;
    expect(paliers()).toBe(0);
  });
});
