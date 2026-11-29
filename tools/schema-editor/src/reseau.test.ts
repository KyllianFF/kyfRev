// @vitest-environment node
import { describe, expect, it, vi } from "vitest";
import { LYCEE } from "./lib/topologie/lycee.exemple";

vi.stubGlobal("window", {});
const { CLE_MASQUE, dessinerReseau, extraireImages, extraireMasque, ID_CHAMPS } = await import("./reseau");

const SCHEMA = JSON.stringify({ format: 2, id: "s_x", titre: "Réseau", equipements: [], liens: [] });

describe("le dessin pour les fiches", () => {
  it("rend un SVG, dessiné aux couleurs données, et le défaut pour les autres", () => {
    const svg = dessinerReseau(SCHEMA, { "--texte": "#123456" });
    expect(svg).toMatch(/^<svg/);
    expect(svg).not.toContain("var(--");
  });

  it("refuse ce qui n'est pas un schéma", () => {
    expect(() => dessinerReseau("{ cassé", {})).toThrow();
  });

  it("dessine les images jointes par l'application (37C), et rien d'autre qu'une image", () => {
    const pixel = "data:image/png;base64,iVBORw0KGgo=";
    const texte = JSON.stringify({
      format: 2,
      id: "s_x",
      titre: "Réseau",
      equipements: [],
      liens: [],
      annotations: [
        { id: "n_1", texte: "Plan", forme: "image", fichier: "plan.png", fond: true, position: { x: 0, y: 0 }, largeur: 100, hauteur: 50 },
        { id: "n_2", texte: "", forme: "image", fichier: "piege.png", position: { x: 0, y: 0 } },
      ],
      kyfrevImages: { "plan.png": pixel, "piege.png": "javascript:alert(1)" },
    });
    expect(extraireImages(SCHEMA)).toBe(SCHEMA);
    expect(extraireImages(texte)).not.toContain("kyfrevImages");
    const svg = dessinerReseau(texte, {});
    expect(svg).toContain(`<image href="${pixel}"`);
    expect(svg).not.toContain("javascript");
  });
});

describe("le masque d'une révision (34A)", () => {
  const masque = (genres: unknown, devoiles: unknown = []) => {
    const brut = JSON.parse(LYCEE) as Record<string, unknown>;
    brut[CLE_MASQUE] = { genres, devoiles };
    return JSON.stringify(brut);
  };

  it("un texte sans masque passe tel quel", () => {
    expect(extraireMasque(SCHEMA)).toEqual({ texte: SCHEMA });
  });

  it("retire la clé du masque et rend ce qu'elle demande", () => {
    const lu = extraireMasque(masque(["vlan", "adresses", 3, "autre"], ["adresse:d_sw1", 4]));
    expect(lu.texte).not.toContain(CLE_MASQUE);
    expect(lu.masque).toEqual({ genres: ["adresses", "vlan"], devoiles: ["adresse:d_sw1"] });
  });

  it("un masque sans genre connu ne cache rien", () => {
    expect(extraireMasque(masque(["couleurs"])).masque).toBeUndefined();
  });

  it("sans page pour mesurer, les champs sont dits sans leur place, et la valeur cachée n'est pas dessinée", () => {
    const svg = dessinerReseau(masque(["adresses"]), {});
    expect(svg).toContain(`<metadata id="${ID_CHAMPS}">`);
    expect(svg).toContain("Adresse de SW-Étage2");
    expect(svg).toContain("&quot;boite&quot;:null");
    expect(svg.replace(/<metadata[\s\S]*<\/metadata>/, "")).not.toContain("10.0.99.12/24");
    expect(svg.endsWith("</svg>")).toBe(true);
  });
});
