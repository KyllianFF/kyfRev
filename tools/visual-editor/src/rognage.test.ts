import { describe, expect, it } from "vitest";
import { annonce, deplacementDe, ecritCadre, ENTIERE, imposer, memeCadre, nomDe, ORDRE, rapportEnParts, tirer } from "./rognage";

const proche = (a: number, b: number) => expect(Math.abs(a - b)).toBeLessThan(1e-9);

describe("le rognage sur place (36A)", () => {
  it("va de poignée en poignée, puis au cadre", () => {
    expect(ORDRE).toEqual(["no", "n", "ne", "e", "se", "s", "so", "o", "cadre"]);
    expect(nomDe("e")).toBe("Bord droit du cadre");
  });

  it("tire un bord, un coin, ou déplace le cadre, sans sortir de l'image", () => {
    const bord = tirer(ENTIERE, "e", -0.18, 0.5);
    expect([bord.x, bord.y, bord.hauteur]).toEqual([0, 0, 1]);
    proche(bord.largeur, 0.82);
    const coin = tirer(ENTIERE, "no", 0.1, 0.2);
    proche(coin.x, 0.1);
    proche(coin.y, 0.2);
    proche(coin.largeur, 0.9);
    proche(coin.hauteur, 0.8);
    // Un bord ne passe jamais de l'autre côté : il s'arrête au plus petit côté.
    proche(tirer(ENTIERE, "o", 5, 0).largeur, 0.02);
    // Le cadre se déplace sans changer de taille, et reste dans l'image.
    const cadre = { x: 0.1, y: 0.1, largeur: 0.5, hauteur: 0.5 };
    expect(tirer(cadre, "cadre", 0.9, -0.9)).toEqual({ x: 0.5, y: 0, largeur: 0.5, hauteur: 0.5 });
    expect(tirer(cadre, "s", 0.3, 2)).toEqual({ x: 0.1, y: 0.1, largeur: 0.5, hauteur: 0.9 });
  });

  it("garde les proportions imposées, le bord opposé tenu", () => {
    // Une image deux fois plus large que haute : un carré y fait 0,5 sur 1 en parts.
    const carre = rapportEnParts("carre", 200, 100);
    expect(carre).toBe(0.5);
    expect(rapportEnParts("libre", 200, 100)).toBeNull();
    expect(rapportEnParts("origine", 200, 100)).toBe(1);
    proche(rapportEnParts("16:9", 160, 90) as number, 1);
    const depart = imposer(ENTIERE, carre);
    expect(depart).toEqual({ x: 0.25, y: 0, largeur: 0.5, hauteur: 1 });
    // Le coin bas droit tiré vers l'intérieur : le carré rapetisse depuis le coin haut gauche.
    const coin = tirer(depart, "se", -0.25, 0, carre);
    proche(coin.x, 0.25);
    proche(coin.y, 0);
    proche(coin.largeur, 0.25);
    proche(coin.hauteur, 0.5);
    // Le bord droit : la hauteur suit autour du milieu.
    const bord = tirer(depart, "e", -0.25, 0, carre);
    proche(bord.hauteur, 0.5);
    proche(bord.y, 0.25);
    // Le bord du bas : la largeur suit autour du milieu.
    const bas = tirer(depart, "s", 0, -0.5, carre);
    proche(bas.largeur, 0.25);
    proche(bas.x, 0.375);
    // Trop grand pour l'image : il s'arrête à ce qu'elle permet.
    const grand = tirer({ x: 0, y: 0, largeur: 0.25, hauteur: 0.5 }, "se", 2, 0, carre);
    proche(grand.hauteur, 1);
    proche(grand.largeur, 0.5);
    const large = tirer({ x: 0.4, y: 0.25, largeur: 0.2, hauteur: 0.4 }, "e", 2, 0, carre);
    // Au plus ce que le milieu laisse en hauteur (0,45 de chaque côté), et la largeur en suit.
    proche(large.hauteur, 0.9);
    proche(large.y, 0);
    proche(large.largeur, 0.45);
    proche(large.x, 0.4);
    const haut = tirer({ x: 0.45, y: 0.4, largeur: 0.1, hauteur: 0.2 }, "n", 0, -1, carre);
    proche(haut.hauteur, 0.6);
    proche(haut.largeur, 0.3);
    proche(haut.x, 0.35);
    // Plus large que ce que le milieu laisse : la hauteur se réduit d'autant, depuis le bord tenu.
    const etroit = tirer({ x: 0.85, y: 0.4, largeur: 0.1, hauteur: 0.2 }, "n", 0, -1, carre);
    proche(etroit.largeur, 0.2);
    proche(etroit.hauteur, 0.4);
    proche(etroit.y, 0.2);
    expect(imposer(ENTIERE, null)).toBe(ENTIERE);
    expect(imposer(ENTIERE, 2)).toEqual({ x: 0, y: 0.25, largeur: 1, hauteur: 0.5 });
  });

  it("déplace de 1 % aux flèches, de 10 % avec Maj", () => {
    expect(deplacementDe("ArrowRight", false)).toEqual({ dx: 0.01, dy: 0 });
    expect(deplacementDe("ArrowLeft", true)).toEqual({ dx: -0.1, dy: 0 });
    expect(deplacementDe("ArrowUp", false)).toEqual({ dx: 0, dy: -0.01 });
    expect(deplacementDe("ArrowDown", true)).toEqual({ dx: 0, dy: 0.1 });
    expect(deplacementDe("a", false)).toBeNull();
  });

  it("dit la poignée et sa place au lecteur d'écran", () => {
    const cadre = { x: 0.1, y: 0.05, largeur: 0.72, hauteur: 0.9 };
    expect(annonce("e", cadre)).toBe("Bord droit du cadre, à 82 % de la largeur de l'image.");
    expect(annonce("o", cadre)).toBe("Bord gauche du cadre, à 10 % de la largeur de l'image.");
    expect(annonce("n", cadre)).toBe("Bord haut du cadre, à 5 % de la hauteur de l'image.");
    expect(annonce("s", cadre)).toBe("Bord bas du cadre, à 95 % de la hauteur de l'image.");
    expect(annonce("se", cadre)).toBe("Coin bas droit du cadre, à 82 % de la largeur et 95 % de la hauteur de l'image.");
    expect(annonce("cadre", cadre)).toBe("Le cadre garde 72 % de la largeur et 90 % de la hauteur de l'image.");
  });

  it("écrit le cadre comme le ruban, au dixième de pourcent", () => {
    expect(ecritCadre({ x: 0.1, y: 0.05, largeur: 0.8, hauteur: 0.9 })).toBe("10,5,80,90");
    expect(memeCadre({ x: 0.10001, y: 0, largeur: 1, hauteur: 1 }, { x: 0.1, y: 0, largeur: 1, hauteur: 1 })).toBe(true);
    expect(memeCadre(ENTIERE, { x: 0.1, y: 0, largeur: 0.9, hauteur: 1 })).toBe(false);
  });
});
