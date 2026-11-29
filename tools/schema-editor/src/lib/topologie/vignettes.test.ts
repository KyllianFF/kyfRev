import { describe, expect, it } from "vitest";
import { definition, TYPES } from "./catalogue";
import { couleurDuType } from "./dessin";
import { illustration } from "./illustrations";
import { illustrationAutonome, illustrationsDesTypes } from "./vignettes";

describe("les illustrations des types, pour l'application", () => {
  it("une par type du catalogue, en SVG autonome, à la couleur de sa famille", () => {
    const toutes = illustrationsDesTypes();
    expect(Object.keys(toutes).sort()).toEqual(TYPES.map((t) => t.type).sort());
    for (const t of TYPES) {
      const svg = toutes[t.type] ?? "";
      expect(svg.startsWith('<svg xmlns="http://www.w3.org/2000/svg"')).toBe(true);
      expect(svg.endsWith("</svg>")).toBe(true);
      expect(svg).toContain(illustration(definition(t.type).icone, couleurDuType(t.type)));
      // Ni script ni adresse : l'application en fait une image hors de toute page.
      expect(svg).not.toMatch(/<script|href=|url\((?!#)/);
    }
  });

  it("cadrée sur son emprise : un switch est plus large que haut", () => {
    const switchSvg = illustrationAutonome("switch");
    const [, , largeur, hauteur] = (/viewBox="([^"]+)"/.exec(switchSvg)?.[1] ?? "").split(" ").map(Number);
    expect(largeur).toBeGreaterThan(hauteur ?? 0);
    expect(switchSvg).toContain(`width="${largeur}" height="${hauteur}"`);
  });

  it("un type inconnu prend l'illustration d'un équipement générique", () => {
    expect(illustrationAutonome("inconnu")).toBe(illustrationAutonome("generique"));
  });
});
