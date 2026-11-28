import { describe, expect, it } from "vitest";
import { adoucir, englobante, glissement, partieVisible } from "./recadrage";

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
