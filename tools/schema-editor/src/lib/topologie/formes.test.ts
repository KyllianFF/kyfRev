import { describe, expect, it, vi } from "vitest";
import { ajusterALaPage, courber, fondDe, imagesDe, MENU_FORMES, MENU_ZONES, nomDeLaForme, nouvelleForme, placerImage, poserImage, reglerOpacite, remplacerImage, tailleParDefaut } from "./formes";
import { appliquerLesChoix, rangerImages, renommerImages } from "./garder";
import { imageDe, oublierImages, retenirImage } from "./images";
import { reglerTraceCables, schemaVide } from "./modele";
import { ajouterInterface, connecter, creerEquipement, relier } from "./operations";
import { ajouterPage } from "./pages";

vi.mock("../api", () => ({
  api: { ajouterImageSchema: vi.fn(async (nom: string) => (nom === "plan.png" ? "plan~2.png" : nom)) },
}));

// 37C : « Forme ▾ », « Image… » et le volet d'une image ; Alt+flèches sur une courbe.

describe("le menu « Forme ▾ »", () => {
  it("propose les formes, puis les zones et annotations d'avant", () => {
    expect(MENU_FORMES.map((f) => f.nom)).toEqual(["Rectangle", "Ellipse", "Nuage", "Cylindre"]);
    expect(MENU_ZONES.map((f) => f.nom)).toEqual(["Zone", "Zone ronde", "Note", "Flèche"]);
    expect(nomDeLaForme("nuage")).toBe("Nuage");
    expect(nomDeLaForme("rectangle")).toBe("Zone");
  });

  it("pose une zone bleue de 240 × 160 et une forme grise de 160 × 100, à son nom", () => {
    expect(tailleParDefaut("ellipse")).toEqual({ largeur: 240, hauteur: 160 });
    expect(nouvelleForme("rectangle", { x: 0, y: 0 })).toMatchObject({ forme: "rectangle", texte: "Zone", largeur: 240, couleur: "#1f62b0" });
    expect(nouvelleForme("cylindre", { x: 5, y: 6 }, { largeur: 80, hauteur: 90 })).toMatchObject({
      forme: "cylindre",
      texte: "Cylindre",
      position: { x: 5, y: 6 },
      largeur: 80,
      hauteur: 90,
      couleur: "#4b5563",
    });
  });
});

describe("« Image… » et le volet d'une image", () => {
  it("pose la première image de la page en fond, à 50 %, sur ce qui y est ; la suivante en objet", () => {
    const s = schemaVide();
    creerEquipement(s, "switch", { x: 0, y: 0 });
    creerEquipement(s, "pc", { x: 400, y: 200 });
    const fond = poserImage(s, "", "plan.png", { largeur: 1200, hauteur: 560 }, { x: 0, y: 0 });
    expect(fond).toMatchObject({ forme: "image", fichier: "plan.png", fond: true, opacite: 0.5, texte: "" });
    // Elle couvre les équipements (40 de marge), sa proportion gardée.
    expect(fond.largeur && fond.hauteur ? fond.largeur / fond.hauteur : 0).toBeCloseTo(1200 / 560, 1);
    expect(fond.position.x).toBeLessThanOrEqual(-100);
    expect(fondDe(s)?.id).toBe(fond.id);
    const objet = poserImage(s, "", "baie.jpg", { largeur: 3000, hauteur: 6000 }, { x: 100, y: 100 });
    expect(objet.fond).toBeUndefined();
    // Ramenée à 1 200 pixels au plus, centrée où l'on regarde.
    expect([objet.largeur, objet.hauteur]).toEqual([600, 1200]);
    expect(objet.position).toEqual({ x: -200, y: -500 });
    expect(imagesDe(s)).toHaveLength(2);
    // Une page vide : l'image garde sa taille, au centre ; sans taille connue, 320 × 240.
    const vide = schemaVide();
    expect(poserImage(vide, "", "x.png", { largeur: 0, hauteur: 0 }, { x: 0, y: 0 })).toMatchObject({ largeur: 320, hauteur: 240, position: { x: -160, y: -120 } });
  });

  it("garde une seule image de fond par page", () => {
    const s = schemaVide();
    const a = ajouterPage(s);
    const b = ajouterPage(s);
    const p1 = poserImage(s, a.id, "un.png", { largeur: 100, hauteur: 100 }, { x: 0, y: 0 });
    const p2 = poserImage(s, a.id, "deux.png", { largeur: 100, hauteur: 100 }, { x: 0, y: 0 });
    const p3 = poserImage(s, b.id, "trois.png", { largeur: 100, hauteur: 100 }, { x: 0, y: 0 });
    expect([p1.fond, p2.fond, p3.fond]).toEqual([true, undefined, true]);
    expect(placerImage(s, p2.id, true)?.id).toBe(p1.id);
    expect([p1.fond, p2.fond, p3.fond]).toEqual([undefined, true, true]);
    expect(placerImage(s, p2.id, false)).toBeUndefined();
    expect(p2.fond).toBeUndefined();
    expect(placerImage(s, "absente", true)).toBeUndefined();
  });

  it("règle l'opacité de 10 à 100 %, ajuste à la page, remplace en gardant la place", () => {
    const s = schemaVide();
    creerEquipement(s, "switch", { x: 0, y: 0 });
    const image = poserImage(s, "", "plan.png", { largeur: 200, hauteur: 100 }, { x: 0, y: 0 });
    reglerOpacite(image, 35);
    expect(image.opacite).toBe(0.35);
    reglerOpacite(image, 2);
    expect(image.opacite).toBe(0.1);
    reglerOpacite(image, 100);
    expect(image.opacite).toBeUndefined();
    image.position = { x: 5000, y: 5000 };
    expect(ajusterALaPage(s, image.id, { largeur: 200, hauteur: 100 })).toBe(true);
    expect(image.position.x).toBeLessThan(0);
    expect(ajusterALaPage(s, "absente", { largeur: 0, hauteur: 0 })).toBe(false);
    expect(ajusterALaPage(schemaVide(), image.id, { largeur: 0, hauteur: 0 })).toBe(false);
    image.largeur = 300;
    remplacerImage(image, "autre.png", { largeur: 100, hauteur: 50 });
    expect([image.fichier, image.largeur, image.hauteur]).toEqual(["autre.png", 300, 150]);
    remplacerImage(image, "encore.png", { largeur: 0, hauteur: 0 });
    expect([image.fichier, image.hauteur]).toEqual(["encore.png", 150]);
  });
});

describe("Alt+flèches sur une courbe (37C)", () => {
  it("change la courbure d'un câble ou d'une relation courbe, depuis celle par défaut", () => {
    const s = schemaVide();
    const a = creerEquipement(s, "switch", { x: 0, y: 0 });
    const b = creerEquipement(s, "pc", { x: 400, y: 0 });
    const lien = connecter(s, { equipement: a.id, interface: ajouterInterface(s, a.id).id }, { equipement: b.id, interface: ajouterInterface(s, b.id).id });
    const relation = relier(s, { genre: "dependance", de: a.id, vers: b.id });
    // Droits : rien à courber.
    expect(courber(s, lien.id, 10)).toBeUndefined();
    reglerTraceCables(s, "courbes");
    expect(courber(s, lien.id, 10)).toBe(90);
    expect(courber(s, lien.id, -1)).toBe(89);
    expect(courber(s, relation.id, -10)).toBe(70);
    // La flèche dit où va le milieu à l'écran : ↓ l'abaisse, quel que soit le sens du câble.
    lien.courbure = 0;
    expect(courber(s, lien.id, 10, { x: 0, y: 1 })).toBe(10);
    const retour = connecter(s, { equipement: b.id, interface: ajouterInterface(s, b.id).id }, { equipement: a.id, interface: ajouterInterface(s, a.id).id }, { courbure: 0 });
    expect(courber(s, retour.id, 10, { x: 0, y: 1 })).toBe(-10);
    // Une flèche le long du câble : à droite et en bas, plus ; à gauche et en haut, moins.
    expect(courber(s, retour.id, 10, { x: 1, y: 0 })).toBe(0);
    expect(courber(s, retour.id, 10, { x: -1, y: 0 })).toBe(-10);
    lien.courbure = 1995;
    expect(courber(s, lien.id, 10)).toBe(2000);
    // Avec un point de passage, la courbe passe par lui : la courbure ne se règle pas ainsi.
    lien.points = [{ x: 200, y: 100 }];
    expect(courber(s, lien.id, 10)).toBeUndefined();
    expect(courber(s, "absent", 10)).toBeUndefined();
  });
});

describe("garder un import (37B)", () => {
  it("range les images dans le coffre, et le schéma suit un nom changé", async () => {
    oublierImages();
    retenirImage("plan.png", "data:image/png;base64,AAAA", 10, 20);
    const renommees = await rangerImages([
      { nom: "plan.png", octets: new Uint8Array([1]) },
      { nom: "logo.png", octets: new Uint8Array([2]) },
    ]);
    expect([...renommees]).toEqual([["plan.png", "plan~2.png"]]);
    expect(imageDe("plan~2.png")).toEqual({ url: "data:image/png;base64,AAAA", largeur: 10, hauteur: 20 });
    const s = schemaVide();
    s.annotations.push({ id: "n_1", texte: "", forme: "image", fichier: "plan.png", position: { x: 0, y: 0 } });
    expect(renommerImages(s, renommees)).toBe(true);
    expect(s.annotations[0]?.fichier).toBe("plan~2.png");
    expect(renommerImages(s, new Map())).toBe(false);
    expect(appliquerLesChoix(s, { compteRendu: null }, new Map(), true)).toBe(0);
    oublierImages();
  });
});
