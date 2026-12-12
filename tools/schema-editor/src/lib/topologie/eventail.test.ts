import { describe, expect, it } from "vitest";
import { type Boite, boiteDe, cheminDe, dessinerSchema, ecartsParalleles, enEventail, mettreEnPage, traceDuLien } from "./dessin";
import { ecrireDrawio } from "./drawio";
import { ecrireSchema } from "./format";
import { lireImport } from "./importation";
import { type Equipement, type Point, type Schema, schemaVide } from "./modele";
import { connecter, creerEquipement } from "./operations";
import { agreger } from "./simplifie";
import { vue } from "./vues";

// Un faisceau de câbles parallèles plus large que le côté de l'icône où il arrive (planche 46A, piste A1) : les
// câbles gardent leurs 16 px le long du trajet, et se rapprochent sur les derniers pixels pour se poser sur ce
// côté. Avant, ceux du bord passaient à côté de l'icône, et celui du bas barrait le nom.

function equipement(s: Schema, id: string, type: string, x: number, y: number, ports: number) {
  const e = creerEquipement(s, type, { x, y });
  // Des identifiants fixes : l'ordre des câbles côte à côte en dépend.
  e.id = id;
  while (e.interfaces.length < ports) {
    const modele = e.interfaces[0];
    if (!modele) throw new Error(`aucune interface sur ${type}`);
    e.interfaces.push({ ...structuredClone(modele), id: `${id}_i${e.interfaces.length + 1}` });
  }
  e.interfaces.forEach((i, k) => {
    i.nom = `1/${k + 1}`;
    i.nomAuto = false;
  });
  return e;
}
const port = (e: Equipement, k: number) => ({ equipement: e.id, interface: (e.interfaces[k - 1] as Equipement["interfaces"][number]).id });

type Cas = { cables: number; vers: [number, number]; type?: string; forme?: "coudee" | "courbe"; agregat?: boolean };

/** SW 1 à l'origine, relié par `cables` câbles à un second équipement (un switch, sauf mention). */
function construire(c: Cas) {
  const s = schemaVide("Campus");
  s.vue = "physique";
  if (c.forme === "coudee") s.cablesCoudes = true;
  if (c.forme === "courbe") s.cablesCourbes = true;
  const a = equipement(s, "sw1", "switch", 0, 0, c.cables);
  const b = equipement(s, "sw2", c.type ?? "switch", c.vers[0], c.vers[1], c.cables);
  for (let k = 1; k <= c.cables; k++) connecter(s, port(a, k), port(b, k));
  if (c.agregat) agreger(s, s.liens.map((l) => l.id));
  return { s, a, b };
}

const page = (s: Schema) => mettreEnPage(s, vue("physique"), new Set());
/** Le tracé sans éventail : ce que le plan dessinait avant. */
const avant = (s: Schema, a: Equipement, b: Equipement) => {
  const ecarts = ecartsParalleles(s.liens);
  return s.liens.map((l) => traceDuLien(s, l, a, b, ecarts.get(l.id) ?? 0));
};
/** Le point est sur le bord de l'icône (à un centième près). */
function touche(p: Point | undefined, boite: Boite): boolean {
  if (!p) return false;
  const dedans = p.x >= boite.x0 - 0.01 && p.x <= boite.x1 + 0.01 && p.y >= boite.y0 - 0.01 && p.y <= boite.y1 + 0.01;
  const auBord = [p.x - boite.x0, p.x - boite.x1, p.y - boite.y0, p.y - boite.y1].some((d) => Math.abs(d) < 0.01);
  return dedans && auBord;
}
const arrondi = (n: number) => Math.round(n * 100) / 100;
const pas = (valeurs: number[]) => valeurs.slice(1).map((v, i) => arrondi(v - (valeurs[i] as number)));

describe("un faisceau qui tient sur le côté de l'icône : rien ne change", () => {
  it("deux câbles entre deux switchs", () => {
    const { s, a, b } = construire({ cables: 2, vers: [460, 0] });
    const mise = page(s);
    expect(mise.liens.map((l) => l.trace)).toEqual(avant(s, a, b));
    expect(mise.liens.every((l) => l.ossature === undefined && l.trace.length === 2)).toBe(true);
  });

  it("quatre câbles à la verticale, par le dessus d'un switch, large de 57 px", () => {
    const { s, a, b } = construire({ cables: 4, vers: [0, 300] });
    const mise = page(s);
    expect(mise.liens.map((l) => l.trace)).toEqual(avant(s, a, b));
    expect(mise.liens.every((l) => l.ossature === undefined)).toBe(true);
  });

  it("un câble seul, et un faisceau sans largeur", () => {
    const { s, a, b } = construire({ cables: 1, vers: [460, 0] });
    expect(page(s).liens[0]?.trace).toEqual(avant(s, a, b)[0]);
    const droit = (e: number) => [
      { x: 30, y: e },
      { x: 430, y: e },
    ];
    expect(enEventail(droit, a, b, 0, 0)).toEqual(droit(0));
  });
});

describe("quatre câbles entre deux switchs (46A) : l'éventail", () => {
  const { s, a, b } = construire({ cables: 4, vers: [460, 0] });
  const mise = page(s);
  const traces = mise.liens.map((l) => l.trace).sort((x, y) => (x[1]?.y ?? 0) - (y[1]?.y ?? 0));
  const [boiteA, boiteB] = [boiteDe(a), boiteDe(b)];

  it("chaque câble se pose sur le côté de l'icône, à ses deux bouts", () => {
    expect(traces.map((t) => t.length)).toEqual([4, 4, 4, 4]);
    for (const t of traces) {
      expect(touche(t[0], boiteA)).toBe(true);
      expect(touche(t.at(-1), boiteB)).toBe(true);
      expect(t[0]?.x).toBeCloseTo(boiteA.x1, 5);
      expect(t.at(-1)?.x).toBeCloseTo(boiteB.x0, 5);
    }
  });

  it("les câbles gardent 16 px le long du trajet, et leur ordre sur l'icône", () => {
    expect(traces.map((t) => [t[1]?.y, t[2]?.y])).toEqual([
      [-24, -24],
      [-8, -8],
      [8, 8],
      [24, 24],
    ]);
    // Sur le côté de l'icône (29 px, moins 2,5 px à chaque coin) : à intervalles égaux, dans le même ordre.
    const poses = traces.map((t) => t[0]?.y ?? Number.NaN);
    expect(boiteA.y1 - boiteA.y0).toBeCloseTo(29.39, 1);
    expect(poses[0]).toBeCloseTo(boiteA.y0 + 2.5, 5);
    expect(poses[3]).toBeCloseTo(boiteA.y1 - 2.5, 5);
    expect(pas(poses)).toEqual([8.13, 8.13, 8.13]);
  });

  it("ils se rapprochent sur 20 à 30 px, pas davantage", () => {
    for (const t of traces) {
      const [depart, arrivee] = [(t[1]?.x ?? 0) - (t[0]?.x ?? 0), (t[3]?.x ?? 0) - (t[2]?.x ?? 0)];
      for (const longueur of [depart, arrivee]) {
        expect(longueur).toBeGreaterThanOrEqual(20);
        expect(longueur).toBeLessThanOrEqual(30);
      }
    }
  });

  it("le tracé d'avant reste connu : le canevas y lit le segment qu'on saisit", () => {
    expect(mise.liens.map((l) => l.ossature)).toEqual(avant(s, a, b));
  });

  it("les badges du faisceau restent au-dessus de lui", () => {
    const badges = [...mise.etiquettes.values()].flat().filter((e) => e.genre === "port");
    expect(badges.map((e) => e.texte)).toEqual(["1/1–4 · 4×1G", "1/1–4 · 4×1G"]);
    // Au-dessus du câble du haut, comme sur la planche : jamais sur les câbles qui se rapprochent.
    for (const e of badges) expect(e.y).toBeLessThan(-24);
  });
});

describe("aux limites (46B)", () => {
  it.each([
    [6, 4.88],
    [8, 3.48],
  ])("%i câbles : 16 px sur le trajet, %f px entre deux câbles sur l'icône", (cables, ecart) => {
    const { s, a, b } = construire({ cables, vers: [460, 0] });
    const traces = page(s)
      .liens.map((l) => l.trace)
      .sort((x, y) => (x[1]?.y ?? 0) - (y[1]?.y ?? 0));
    expect(new Set(pas(traces.map((t) => t[1]?.y ?? Number.NaN)))).toEqual(new Set([16]));
    for (const v of pas(traces.map((t) => t[0]?.y ?? Number.NaN))) expect(v).toBeCloseTo(ecart, 1);
    for (const t of traces) {
      expect(touche(t[0], boiteDe(a))).toBe(true);
      expect(touche(t.at(-1), boiteDe(b))).toBe(true);
    }
  });

  it("un lien court : l'éventail se raccourcit, les deux bouts ne se croisent pas", () => {
    const { s } = construire({ cables: 4, vers: [110, 0] });
    for (const { trace } of page(s).liens) {
      expect(trace.length).toBe(4);
      expect((trace[1]?.x ?? 0) - (trace[0]?.x ?? 0)).toBeLessThan(20);
      expect(trace[1]?.x).toBeLessThan(trace[2]?.x ?? Number.NaN);
    }
  });

  it("deux icônes qui se touchent presque : un trait droit d'un côté à l'autre", () => {
    const { s, a, b } = construire({ cables: 4, vers: [60, 0] });
    expect(boiteDe(b).x0 - boiteDe(a).x1).toBeLessThan(3);
    for (const { trace } of page(s).liens) {
      expect(trace.length).toBe(2);
      expect(touche(trace[0], boiteDe(a))).toBe(true);
      expect(touche(trace[1], boiteDe(b))).toBe(true);
    }
  });

  it("vers une icône étroite, à la verticale : l'éventail ne se forme que du côté du serveur", () => {
    const { s, a, b } = construire({ cables: 4, vers: [0, 300], type: "serveur" });
    const sans = avant(s, a, b);
    const boite = boiteDe(b);
    expect(boite.x1 - boite.x0).toBeLessThan(48);
    page(s).liens.forEach(({ trace }, i) => {
      expect(trace.length).toBe(3);
      // Du côté du switch, large : le bout d'avant.
      expect(trace[0]).toEqual(sans[i]?.[0]);
      expect(trace[1]?.x).toBe(sans[i]?.[0]?.x);
      expect(touche(trace[2], boite)).toBe(true);
      expect(trace[2]?.y).toBeCloseTo(boite.y0, 5);
    });
  });

  it("un faisceau qui tient mais dépasse d'un côté glisse sans se serrer", () => {
    const { a, b } = construire({ cables: 2, vers: [460, 10] });
    b.position = { x: 460, y: 10 };
    // Deux traits à 16 px, dont l'axe passe 10 px sous le centre de SW 1 : celui du bas dépasse le coin.
    const droit = (e: number) => [
      { x: boiteDe(a).x1, y: 10 + e },
      { x: boiteDe(b).x0, y: 10 + e },
    ];
    const [haut, bas] = [enEventail(droit, a, b, -8, 8), enEventail(droit, a, b, 8, 8)];
    expect(bas[0]?.y).toBeCloseTo(boiteDe(a).y1 - 2.5, 5);
    expect((bas[0]?.y ?? 0) - (haut[0]?.y ?? 0)).toBeCloseTo(16, 5);
    // À l'autre bout, le faisceau est centré sur l'icône : il n'est pas touché.
    expect(haut.at(-1)).toEqual(droit(-8)[1]);
    expect(bas.at(-1)).toEqual(droit(8)[1]);
  });
});

describe("les autres tracés", () => {
  it("six câbles coudés : chaque câble garde ses coins, et part du côté de l'icône", () => {
    const { s, a, b } = construire({ cables: 6, vers: [400, 220], forme: "coudee" });
    for (const { trace, ossature, coude } of page(s).liens) {
      expect(coude).toBe(true);
      expect(ossature?.length).toBe(4);
      expect(trace.length).toBe(6);
      // Les deux coins du Z sont ceux d'avant ; l'éventail n'ajoute qu'un point par bout, sur le premier segment.
      expect(trace.slice(2, 4)).toEqual(ossature?.slice(1, 3));
      expect(trace[1]?.x).toBe(ossature?.[1]?.x);
      expect(trace[4]?.x).toBe(ossature?.[2]?.x);
      expect(touche(trace[0], boiteDe(a))).toBe(true);
      expect(touche(trace.at(-1), boiteDe(b))).toBe(true);
    }
  });

  it.each([
    [4, [460, 0]],
    [6, [400, 190]],
  ] as [number, [number, number]][])("%i câbles courbes : aucun ne manque plus l'icône", (cables, vers) => {
    const { s, a, b } = construire({ cables, vers, forme: "courbe" });
    const sans = avant(s, a, b);
    // Avant : la courbe du bord commençait à côté de l'icône.
    expect(sans.every((t) => touche(t[0], boiteDe(a)))).toBe(false);
    const mise = page(s);
    for (const { trace, courbe } of mise.liens) {
      expect(courbe).toBe(true);
      expect(touche(trace[0], boiteDe(a))).toBe(true);
      expect(touche(trace.at(-1), boiteDe(b))).toBe(true);
    }
    // Le milieu de chaque courbe est celui d'avant.
    mise.liens.forEach(({ trace }, i) => {
      const milieu = (sans[i] as Point[])[Math.floor((sans[i] as Point[]).length / 2)];
      expect(trace).toContainEqual(milieu);
    });
  });

  it("un agrégat de six ports : ses traits se posent sur le côté, son cercle ne bouge pas", () => {
    const { s, a, b } = construire({ cables: 6, vers: [460, 0], agregat: true });
    const [entree, ...autres] = page(s).liens;
    expect(autres).toEqual([]);
    expect(entree?.brins?.length).toBe(6);
    // L'axe du câble (sa prise sous le pointeur) se pose au milieu de ses traits.
    expect(entree?.trace.length).toBe(4);
    for (const brin of entree?.brins ?? []) {
      expect(brin.length).toBe(4);
      expect(touche(brin[0], boiteDe(a))).toBe(true);
      expect(touche(brin.at(-1), boiteDe(b))).toBe(true);
    }
    // 8 px entre deux traits sur le trajet, sous le cercle.
    expect(new Set(pas((entree?.brins ?? []).map((t) => t[1]?.y ?? Number.NaN)))).toEqual(new Set([8]));
    // Son cercle se place sur l'axe d'avant, au milieu des deux icônes : il ne bouge pas.
    expect(entree?.ossature).toEqual(avant(s, a, b)[0]);
    expect(entree?.cercle).toMatchObject({ x: (boiteDe(a).x1 + boiteDe(b).x0) / 2, y: 0 });
  });

  it("un agrégat de quatre ports : son trait du haut passait 0,4 px au-dessus de l'icône, le faisceau glisse sans se serrer", () => {
    const { s, a, b } = construire({ cables: 4, vers: [460, 0], agregat: true });
    const brins = page(s).liens[0]?.brins ?? [];
    expect(avant(s, a, b).length).toBe(1);
    expect(boiteDe(a).y0).toBeGreaterThan(-12);
    expect(brins.map((t) => t[1]?.y)).toEqual([-12, -4, 4, 12]);
    // Toujours 8 px entre deux traits sur l'icône, 2,9 px plus bas.
    expect(pas(brins.map((t) => t[0]?.y ?? Number.NaN))).toEqual([8, 8, 8]);
    expect(brins[0]?.[0]?.y).toBeCloseTo(boiteDe(a).y0 + 2.5, 5);
    for (const brin of brins) expect(touche(brin[0], boiteDe(a))).toBe(true);
  });

  it("trois câbles en biais : celui qui partait d'au-dessus de l'icône part de son bord, sur la même ligne", () => {
    const { s, a, b } = construire({ cables: 3, vers: [400, 190] });
    const sans = avant(s, a, b);
    const mise = page(s);
    const manquait = sans.findIndex((t) => !touche(t[0], boiteDe(a)));
    expect(manquait).toBeGreaterThanOrEqual(0);
    const [trace, ancien] = [mise.liens[manquait]?.trace as Point[], sans[manquait] as Point[]];
    expect(trace.length).toBe(2);
    expect(touche(trace[0], boiteDe(a))).toBe(true);
    // Sur la droite d'avant : le câble n'a pas tourné.
    const pente = (p: Point, q: Point) => (q.y - p.y) / (q.x - p.x);
    expect(pente(trace[0] as Point, trace[1] as Point)).toBeCloseTo(pente(ancien[0] as Point, ancien[1] as Point), 5);
  });

  it("un câble qui a un point de passage suit sa route, hors de l'éventail", () => {
    const { s, a, b } = construire({ cables: 4, vers: [460, 0] });
    const detourne = s.liens[0];
    if (!detourne) throw new Error("vide");
    detourne.points = [{ x: 230, y: -120 }];
    const mise = page(s);
    const sien = mise.liens.find((l) => l.lien.id === detourne.id);
    expect(sien?.ossature).toBeUndefined();
    expect(sien?.trace).toEqual(traceDuLien(s, detourne, a, b, 0));
    // Les trois autres font encore un faisceau plus large que le côté (32 px pour 28).
    for (const l of mise.liens.filter((x) => x.lien.id !== detourne.id)) expect(touche(l.trace[0], boiteDe(a))).toBe(true);
  });

  it.each([3, 4, 5, 6, 7, 8])("%i câbles, droits, coudés ou courbes, dans huit directions : tous touchent les deux icônes", (cables) => {
    for (const forme of [undefined, "coudee", "courbe"] as const)
      for (const vers of [
        [460, 0],
        [-460, 0],
        [0, 300],
        [0, -300],
        [400, 190],
        [-400, 190],
        [180, 420],
        [-180, -420],
      ] as [number, number][]) {
        const { s, a, b } = construire({ cables, vers, ...(forme ? { forme } : {}) });
        for (const { trace } of page(s).liens) {
          expect(touche(trace[0], boiteDe(a)), `${forme ?? "droite"} vers ${vers} : départ`).toBe(true);
          expect(touche(trace.at(-1), boiteDe(b)), `${forme ?? "droite"} vers ${vers} : arrivée`).toBe(true);
        }
      }
  });
});

describe("à l'export", () => {
  const { s, a } = construire({ cables: 4, vers: [460, 0] });

  it("l'image dessine les mêmes tracés que le plan", () => {
    const svg = dessinerSchema(s, { vue: vue("physique") });
    for (const { trace } of page(s).liens) expect(svg).toContain(`d="${cheminDe(trace)}"`);
  });

  it("dans draw.io, chaque câble reste un connecteur attaché aux deux équipements, fixé à sa place sur l'icône", () => {
    const xml = ecrireDrawio(s);
    for (const { lien, trace } of page(s).liens) {
      const debut = xml.indexOf(`<object id="${lien.id}"`);
      const cellule = xml.slice(debut, xml.indexOf("</object>", debut));
      expect(cellule).toContain(`source="${a.id}"`);
      expect(cellule).toContain('target="sw2"');
      expect(cellule).toMatch(/exitX=[0-9.]+;exitY=[0-9.]+;exitPerimeter=0/);
      expect(cellule).toMatch(/entryX=[0-9.]+;entryY=[0-9.]+;entryPerimeter=0/);
      // Un point de passage par bout : là où le câble rejoint son trajet.
      expect(cellule.match(/<mxPoint /g)?.length).toBe(2);
      expect(cellule).toContain(`<mxPoint x="${arrondi(trace[1]?.x ?? 0)}" y="${trace[1]?.y}"`);
    }
  });

  it("au retour de draw.io, rien n'a bougé : les câbles n'ont toujours aucun point de passage", async () => {
    const importe = await lireImport(ecrireDrawio(s));
    expect(importe.erreurs).toEqual([]);
    expect(importe.schema.liens.map((l) => l.points)).toEqual([[], [], [], []]);
    expect(ecrireSchema({ ...importe.schema, id: s.id })).toBe(ecrireSchema(s));
  });
});
