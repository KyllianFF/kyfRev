import { describe, expect, it } from "vitest";
import { adoucir, cadrageAGarder, cadrageAuRetour, englobante, garderLeMilieu, glissement, partieVisible } from "./recadrage";

const plan = { x: 100, y: 50, largeur: 800, hauteur: 600 };

describe("garder la sélection visible (36F)", () => {
  it("la partie visible : le plan, moins le volet à droite ou le tiroir en bas", () => {
    expect(partieVisible(plan, null)).toEqual({ x: 0, y: 0, largeur: 800, hauteur: 600 });
    expect(partieVisible(plan, { x: 560, y: 50, largeur: 340, hauteur: 600 })).toEqual({ x: 0, y: 0, largeur: 460, hauteur: 600 });
    expect(partieVisible(plan, { x: 100, y: 440, largeur: 800, hauteur: 210 })).toEqual({ x: 0, y: 0, largeur: 800, hauteur: 390 });
    // À côté du plan (une colonne à part) : il ne le recouvre pas.
    expect(partieVisible(plan, { x: 900, y: 50, largeur: 340, hauteur: 600 })).toEqual({ x: 0, y: 0, largeur: 800, hauteur: 600 });
    expect(partieVisible(plan, { x: 0, y: 0, largeur: 0, hauteur: 0 })).toEqual({ x: 0, y: 0, largeur: 800, hauteur: 600 });
  });

  it("glisse du plus court, avec la marge, et rien si elle est déjà visible", () => {
    const visible = { x: 0, y: 0, largeur: 460, hauteur: 600 };
    expect(glissement({ x: 100, y: 100, largeur: 60, hauteur: 60 }, visible)).toEqual({ x: 0, y: 0 });
    // Sous le volet : le plan glisse vers la gauche juste assez pour la sélection et 24 px.
    expect(glissement({ x: 600, y: 100, largeur: 60, hauteur: 60 }, visible)).toEqual({ x: 224, y: 0 });
    // Sous le tiroir, et au-dessus du haut.
    expect(glissement({ x: 100, y: 590, largeur: 60, hauteur: 40 }, { x: 0, y: 0, largeur: 800, hauteur: 390 })).toEqual({ x: 0, y: 264 });
    expect(glissement({ x: 100, y: -30, largeur: 60, hauteur: 40 }, visible, 10)).toEqual({ x: 0, y: -40 });
  });

  it("une sélection plus grande que la partie visible ne bouge que si elle en est sortie", () => {
    const visible = { x: 0, y: 0, largeur: 300, hauteur: 300 };
    expect(glissement({ x: -100, y: 30, largeur: 600, hauteur: 100 }, visible)).toEqual({ x: 0, y: 0 });
    expect(glissement({ x: 400, y: 30, largeur: 600, hauteur: 100 }, visible)).toEqual({ x: 376, y: 0 });
  });

  it("l'englobante, et l'adoucissement", () => {
    expect(englobante([])).toBeNull();
    expect(englobante([{ x: 0, y: 10, largeur: 10, hauteur: 10 }, { x: 40, y: -5, largeur: 5, hauteur: 5 }])).toEqual({ x: 0, y: -5, largeur: 45, hauteur: 25 });
    expect(adoucir(0)).toBe(0);
    expect(adoucir(1)).toBe(1);
    expect(adoucir(2)).toBe(1);
    expect(adoucir(0.5)).toBeCloseTo(0.875);
  });
});

describe("garder le milieu quand le plan change de taille", () => {
  it("décale le cadrage de la moitié de l'écart, au même zoom, pour que le milieu reste au milieu", () => {
    const camera = { x: 100, y: -50, zoom: 2 };
    const milieu = (c: typeof camera, l: number, h: number) => ({ x: c.x + l / 2 / c.zoom, y: c.y + h / 2 / c.zoom });
    const reduite = garderLeMilieu(camera, { largeur: 2400, hauteur: 900 }, { largeur: 1000, hauteur: 700 });
    expect(reduite).toEqual({ x: 450, y: 0, zoom: 2 });
    expect(milieu(reduite, 1000, 700)).toEqual(milieu(camera, 2400, 900));
  });

  it("ne bouge rien tant qu'une des deux tailles est inconnue", () => {
    const camera = { x: 10, y: 20, zoom: 1 };
    expect(garderLeMilieu(camera, { largeur: 0, hauteur: 600 }, { largeur: 800, hauteur: 600 })).toBe(camera);
    expect(garderLeMilieu(camera, { largeur: 800, hauteur: 600 }, { largeur: 800, hauteur: 0 })).toBe(camera);
  });
});

describe("le cadrage d'une page revue", () => {
  const garde = { camera: { x: 100, y: -50, zoom: 2 }, plan: { largeur: 2400, hauteur: 900 }, fenetre: { largeur: 2400, hauteur: 1000 } };

  it("n'est pas gardé quand la page est quittée avant d'avoir été cadrée : elle sera cadrée entière à son retour", () => {
    const parDefaut = { x: -400, y: -300, zoom: 1 };
    expect(cadrageAGarder(false, parDefaut, { largeur: 800, hauteur: 600 }, garde.fenetre)).toBeNull();
  });

  it("est gardé, à part du plan qui continue de bouger, quand la page a été cadrée", () => {
    const camera = { ...garde.camera };
    const gardee = cadrageAGarder(true, camera, garde.plan, garde.fenetre);
    expect(gardee).toEqual(garde);
    camera.x = 0;
    expect(gardee?.camera.x).toBe(100);
  });

  it("revient tel quel quand seul le plan a changé de taille, la fenêtre non (le volet élargi sur une autre page)", () => {
    expect(cadrageAuRetour(garde, { largeur: 2280, hauteur: 900 }, { largeur: 2400, hauteur: 1000 })).toBe(garde.camera);
  });

  it("garde son milieu quand la fenêtre a changé de taille entre-temps", () => {
    expect(cadrageAuRetour(garde, { largeur: 1000, hauteur: 700 }, { largeur: 1000, hauteur: 800 })).toEqual({ x: 450, y: 0, zoom: 2 });
    // Seule la hauteur de la fenêtre a changé : c'est assez.
    expect(cadrageAuRetour(garde, { largeur: 2400, hauteur: 700 }, { largeur: 2400, hauteur: 800 })).toEqual({ x: 100, y: 0, zoom: 2 });
  });
});
