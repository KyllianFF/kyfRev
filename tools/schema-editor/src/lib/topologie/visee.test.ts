import { describe, expect, it } from "vitest";
import { estVerrouillee, seRedimensionne } from "./dessin";
import { lireSchema } from "./format";
import { OPACITE_FOND_CLAIR, OPACITE_FOND_FONCE, placerImage, poserImage, verrouillerFond } from "./formes";
import { clarteDe, estClaire, SEUIL_CLAIR } from "./images";
import { schemaVide } from "./modele";
import { creerEquipement } from "./operations";
import { cibleSuivante, ciblesEnOrdre } from "./visee";

describe("le tracé d'une relation au clavier (53E)", () => {
  const cibles = [
    { id: "c", position: { x: 300, y: 200 } },
    { id: "a", position: { x: 400, y: 0 } },
    { id: "b", position: { x: 100, y: 200 } },
    { id: "d", position: { x: 100, y: 200 } },
  ];

  it("range les cibles de haut en bas, puis de gauche à droite", () => {
    expect(ciblesEnOrdre(cibles).map((c) => c.id)).toEqual(["a", "b", "d", "c"]);
    // La liste donnée n'est pas touchée.
    expect(cibles.map((c) => c.id)).toEqual(["c", "a", "b", "d"]);
  });

  it("passe à la suivante en faisant le tour, dans les deux sens", () => {
    expect(cibleSuivante(cibles, null)).toBe("a");
    expect(cibleSuivante(cibles, null, -1)).toBe("c");
    expect(cibleSuivante(cibles, "a")).toBe("b");
    expect(cibleSuivante(cibles, "c")).toBe("a");
    expect(cibleSuivante(cibles, "a", -1)).toBe("c");
    expect(cibleSuivante(cibles, "d", -1)).toBe("b");
    // Une cible qui n'est plus là : on repart du début.
    expect(cibleSuivante(cibles, "partie")).toBe("a");
    expect(cibleSuivante([], null)).toBeNull();
  });
});

describe("l'image de fond : son opacité de départ et son verrou (53E)", () => {
  const pixels = (...couleurs: [number, number, number, number][]) => couleurs.flat();

  it("dit claire une image dont la moyenne est claire ; le transparent compte comme du blanc", () => {
    expect(estClaire(pixels([255, 255, 255, 255], [240, 240, 240, 255]))).toBe(true);
    expect(estClaire(pixels([20, 24, 31, 255], [40, 40, 40, 255]))).toBe(false);
    // Un plan noir sur fond transparent : des traits, et du vide qui ne cache rien.
    expect(estClaire(pixels([0, 0, 0, 255], [0, 0, 0, 0], [0, 0, 0, 0], [0, 0, 0, 0]))).toBe(true);
    // Juste sous le seuil, juste dessus.
    const gris = (v: number) => pixels([v, v, v, 255]);
    expect(estClaire(gris(Math.floor(SEUIL_CLAIR * 255) - 1))).toBe(false);
    expect(estClaire(gris(Math.ceil(SEUIL_CLAIR * 255)))).toBe(true);
    expect(estClaire([])).toBe(true);
    // Des données tronquées : le pixel incomplet ne compte pas.
    expect(estClaire([0, 0, 0, 255, 9, 9])).toBe(false);
  });

  it("sans moteur pour la dessiner, une image passe pour foncée : 50 %, le réglage prudent", async () => {
    await expect(clarteDe("data:image/png;base64,AAAA")).resolves.toBe(false);
  });

  it("pose un fond clair à 85 %, un fond foncé à 50 %", () => {
    const clair = schemaVide();
    expect(poserImage(clair, "", "plan.png", { largeur: 800, hauteur: 600 }, { x: 0, y: 0 }, true).opacite).toBe(OPACITE_FOND_CLAIR);
    const fonce = schemaVide();
    expect(poserImage(fonce, "", "nuit.png", { largeur: 800, hauteur: 600 }, { x: 0, y: 0 }, false).opacite).toBe(OPACITE_FOND_FONCE);
    expect([OPACITE_FOND_CLAIR, OPACITE_FOND_FONCE]).toEqual([0.85, 0.5]);
    // La seconde image de la page est un objet : pas d'opacité, claire ou non.
    expect(poserImage(clair, "", "logo.png", { largeur: 80, hauteur: 80 }, { x: 0, y: 0 }, true).opacite).toBeUndefined();
  });

  it("verrouille et déverrouille le fond ; un objet n'a pas de verrou", () => {
    const s = schemaVide();
    creerEquipement(s, "switch", { x: 0, y: 0 });
    const fond = poserImage(s, "", "plan.png", { largeur: 800, hauteur: 600 }, { x: 0, y: 0 });
    const objet = poserImage(s, "", "logo.png", { largeur: 80, hauteur: 80 }, { x: 0, y: 0 });
    expect([estVerrouillee(fond), seRedimensionne(fond)]).toEqual([true, false]);
    expect([estVerrouillee(objet), seRedimensionne(objet)]).toEqual([false, true]);

    expect(verrouillerFond(fond, true)).toBe(false);
    expect(verrouillerFond(fond, false)).toBe(true);
    expect(fond.libre).toBe(true);
    expect([estVerrouillee(fond), seRedimensionne(fond)]).toEqual([false, true]);
    expect(verrouillerFond(fond, false)).toBe(false);
    expect(verrouillerFond(fond, true)).toBe(true);
    expect("libre" in fond).toBe(false);
    expect(verrouillerFond(objet, false)).toBe(false);
    expect(objet.libre).toBeUndefined();

    // Mise en objet, une image déverrouillée perd ce réglage : il ne vaut que pour un fond.
    verrouillerFond(fond, false);
    placerImage(s, fond.id, false);
    expect([fond.fond, fond.libre]).toEqual([undefined, undefined]);
  });

  it("garde le verrou ouvert à la relecture, pour un fond seulement", () => {
    const image = (plus: object) => ({ id: "n_1", texte: "", forme: "image", fichier: "plan.png", position: { x: 0, y: 0 }, largeur: 100, hauteur: 80, ...plus });
    const lu = (plus: object) => lireSchema(JSON.stringify({ format: 2, titre: "Plan", annotations: [image(plus)] })).schema.annotations[0];
    expect(lu({ fond: true, libre: true })?.libre).toBe(true);
    expect(lu({ fond: true })?.libre).toBeUndefined();
    expect(lu({ fond: true, libre: "oui" })?.libre).toBeUndefined();
    expect(lu({ libre: true })?.libre).toBeUndefined();
  });
});
