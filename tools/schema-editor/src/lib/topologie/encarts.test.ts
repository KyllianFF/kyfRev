import { describe, expect, it } from "vitest";
import { badgeDeZone, cadreAnnotation, dessinerAnnotation, dessinerSchema } from "./dessin";
import { ecrireSchema, lireSchema } from "./format";
import { type Annotation, schemaVide } from "./modele";

// Zones en badge et notes en encarts (57B).

const note = (plus: Partial<Annotation> = {}): Annotation => ({ id: "n1", texte: "Sauvegarde chaque nuit", position: { x: 100, y: 200 }, ...plus });
const zone = (plus: Partial<Annotation> = {}): Annotation => ({ id: "z1", texte: "DMZ", forme: "rectangle", position: { x: 0, y: 100 }, largeur: 300, hauteur: 200, couleur: "#2563eb", ...plus });

describe("le nom d'une zone", () => {
  it("est un badge à cheval sur la bordure, et le fond de la zone est léger", () => {
    const b = badgeDeZone(zone());
    expect(b).toEqual({ x0: 12, y0: 90, x1: 12 + 3 * 7.2 + 16, y1: 110 });
    const svg = dessinerAnnotation(zone());
    expect(svg).toContain('fill-opacity="0.05"');
    expect(svg).toContain(`<rect x="12" y="90"`);
    expect(svg).toContain(">DMZ<");
  });

  it("est centré sur une ellipse, et absent d'une zone sans nom", () => {
    const b = badgeDeZone(zone({ forme: "ellipse" }));
    expect(((b?.x0 ?? 0) + (b?.x1 ?? 0)) / 2).toBeCloseTo(150);
    expect(badgeDeZone(zone({ texte: "" }))).toBeNull();
    expect(dessinerAnnotation(zone({ texte: "" })).match(/<rect/g)).toHaveLength(1);
  });
});

describe("une note", () => {
  it("est un encart « Info » par défaut : barre, titre, texte", () => {
    const svg = dessinerAnnotation(note());
    expect(svg).toContain(">INFO<");
    expect(svg).toContain('width="4"');
    expect(svg).toContain("Sauvegarde chaque nuit");
    expect(cadreAnnotation(note())).toEqual({ x: 100, y: 200, largeur: 200, hauteur: 26 + 17 });
  });

  it("prend le titre et la couleur de son genre", () => {
    expect(dessinerAnnotation(note({ genre: "attention" }))).toContain(">ATTENTION<");
    expect(dessinerAnnotation(note({ genre: "attention" }))).toContain("var(--avertissement");
    expect(dessinerAnnotation(note({ genre: "routage" }))).toContain(">ROUTAGE<");
    // La couleur choisie à la main reste celle de la barre d'une note « Info ».
    expect(dessinerAnnotation(note({ couleur: "#7c3aed" }))).toContain('fill="#7c3aed"');
  });

  it("repliée, n'est qu'une pastille de 22 px, sans son texte", () => {
    const svg = dessinerAnnotation(note({ replie: true, genre: "attention" }));
    expect(svg).toContain("<circle");
    expect(svg).not.toContain("Sauvegarde");
    expect(svg).toContain(">!<");
    expect(cadreAnnotation(note({ replie: true }))).toEqual({ x: 100, y: 200, largeur: 22, hauteur: 22 });
  });

  it("n'écrit son genre et son repli que quand ils servent, et les relit", () => {
    const schema = schemaVide("Encarts");
    schema.annotations.push(note(), note({ id: "n2", genre: "routage", replie: true }), { ...zone(), genre: "attention", replie: true } as Annotation);
    const texte = ecrireSchema(schema);
    expect(texte.match(/"genre"/g)).toHaveLength(1);
    expect(texte.match(/"replie"/g)).toHaveLength(1);
    const relu = lireSchema(texte);
    if (!relu.schema) throw new Error("illisible");
    const [n1, n2, z] = relu.schema.annotations;
    expect([n1?.genre, n1?.replie]).toEqual([undefined, undefined]);
    expect([n2?.genre, n2?.replie]).toEqual(["routage", true]);
    // Sur autre chose qu'une note, ces clés ne veulent rien dire : elles ne sont pas gardées.
    expect([z?.genre, z?.replie]).toEqual([undefined, undefined]);
    expect(lireSchema(texte.replace('"routage"', '"n-importe"')).schema?.annotations[1]?.genre).toBeUndefined();
  });

  it("l'export la montre comme sur le plan", () => {
    const schema = schemaVide("Encarts");
    schema.annotations.push(note({ genre: "routage" }), zone());
    const svg = dessinerSchema(schema);
    expect(svg).toContain(">ROUTAGE<");
    expect(svg).toContain(">DMZ<");
  });
});
