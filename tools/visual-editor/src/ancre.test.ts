// L'ancre de position : la même clé que l'application, le bloc relevé en haut de la vue, retrouvé par son texte ou son rang.

import { describe, expect, it } from "vitest";
import cles from "../../../tests/fixtures/ancre-de-position/cles.json";
import { cleDuTexte, LONGUEUR_CLE, releverAncre, retrouver } from "./ancre";

describe("la clé d'un bloc", () => {
  it.each(cles)("« $texte » donne « $cle », comme dans l'application", ({ texte, cle }) => {
    expect(cleDuTexte(texte)).toBe(cle);
  });

  it("garde 40 caractères au plus, sans accent ni ponctuation", () => {
    expect(cleDuTexte("é".repeat(100))).toBe("e".repeat(LONGUEUR_CLE));
    expect(cleDuTexte("Où ? Là !")).toBe("oula");
    expect(cleDuTexte("")).toBe("");
  });
});

describe("relever l'ancre", () => {
  const blocs = [
    { cle: "titre", haut: -300 },
    { cle: "", haut: -120 },
    { cle: "premier", haut: -40 },
    { cle: "repete", haut: 30 },
    { cle: "repete", haut: 90 },
    { cle: "fin", haut: 700 },
  ];

  it("prend le bloc de texte dont le haut est le plus près du tiers de la vue, là où l'on regarde", () => {
    expect(releverAncre(blocs, 600)).toEqual({ key: "repete", occurrence: 1, rank: 3, offset: 90 });
    expect(releverAncre([{ cle: "haut", haut: 10 }, { cle: "milieu", haut: 230 }, { cle: "bas", haut: 500 }], 600)).toEqual({ key: "milieu", occurrence: 0, rank: 1, offset: 230 });
    expect(releverAncre([{ cle: "a", haut: 150 }, { cle: "b", haut: 250 }], 600)).toEqual({ key: "a", occurrence: 0, rank: 0, offset: 150 });
  });

  it("compte un bloc tout juste au-dessus comme dans la vue", () => {
    expect(releverAncre([{ cle: "a", haut: -0.5 }, { cle: "b", haut: 700 }], 600)).toEqual({ key: "a", occurrence: 0, rank: 0, offset: -0.5 });
  });

  it("prend le premier quand tous sont sous la vue", () => {
    expect(releverAncre([{ cle: "a", haut: 800 }, { cle: "b", haut: 900 }], 600)).toEqual({ key: "a", occurrence: 0, rank: 0, offset: 800 });
  });

  it("prend le dernier parti au-dessus quand le suivant commence sous la vue", () => {
    expect(releverAncre([{ cle: "long", haut: -900 }, { cle: "suite", haut: 900 }], 600)).toEqual({ key: "long", occurrence: 0, rank: 0, offset: -900 });
  });

  it("prend le dernier quand tous sont au-dessus", () => {
    expect(releverAncre([{ cle: "a", haut: -900 }, { cle: "a", haut: -400 }], 600)).toEqual({ key: "a", occurrence: 1, rank: 1, offset: -400 });
  });

  it("garde le rang d'un bloc caché sans pouvoir le choisir", () => {
    expect(releverAncre([{ cle: "replie", haut: Number.NaN }, { cle: "vu", haut: 10 }], 600)).toEqual({ key: "vu", occurrence: 0, rank: 1, offset: 10 });
  });

  it("ne rend rien sans texte", () => {
    expect(releverAncre([], 600)).toBeNull();
    expect(releverAncre([{ cle: "", haut: 0 }], 600)).toBeNull();
    expect(releverAncre([{ cle: "x", haut: Number.NaN }], 600)).toBeNull();
  });
});

describe("retrouver le bloc de l'ancre", () => {
  const cles = ["titre", "repete", "milieu", "repete", "fin"];

  it("par son texte, à la même occurrence", () => {
    expect(retrouver(cles, { key: "repete", occurrence: 1, rank: 0 })).toBe(3);
    expect(retrouver(cles, { key: "milieu", occurrence: 0, rank: 4 })).toBe(2);
  });

  it("par le plus proche de son rang quand l'occurrence manque", () => {
    expect(retrouver(cles, { key: "repete", occurrence: 5, rank: 4 })).toBe(3);
    expect(retrouver(cles, { key: "repete", occurrence: 5, rank: 0 })).toBe(1);
  });

  it("par son rang quand le texte ne se retrouve pas", () => {
    expect(retrouver(cles, { key: "change", occurrence: 0, rank: 2 })).toBe(2);
    expect(retrouver(cles, { key: "change", occurrence: 0, rank: 99 })).toBe(4);
    expect(retrouver(cles, { key: "change", occurrence: 0, rank: -3 })).toBe(0);
  });

  it("rien dans une fiche sans texte", () => {
    expect(retrouver([], { key: "a", occurrence: 0, rank: 0 })).toBe(-1);
  });
});
