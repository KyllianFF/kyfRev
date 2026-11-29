import { describe, expect, it } from "vitest";
import { dessinerAvecChamps, dessinerSchema } from "./dessin";
import { ecrireSchema, lireMarquage } from "./format";
import { lycee } from "./lycee.exemple";
import { marquageDe } from "./modele";
import { BLANC, genresDe, LARGEURS, type Masquage, texteDuMorceau } from "./masquage";

const champsDe = (options: { masque: Masquage }) => dessinerAvecChamps(lycee(), options);

describe("masquer dans un schéma (34A)", () => {
  it("lit la ligne reviser-cache : genres connus, dans l'ordre, le reste ignoré", () => {
    expect(genresDe("adresses, vlan")).toEqual(["adresses", "vlan"]);
    expect(genresDe("VLAN ; noms   interfaces, couleurs")).toEqual(["noms", "interfaces", "vlan"]);
    expect(genresDe("")).toEqual([]);
  });

  it("sans masque, le dessin est celui d'avant et n'a aucun champ", () => {
    const { svg, champs } = dessinerAvecChamps(lycee());
    expect(champs).toEqual([]);
    expect(svg).toBe(dessinerSchema(lycee()));
    expect(svg).not.toContain("data-champ");
    expect(svg).toContain("10.0.99.12/24");
  });

  it("cache les adresses : des blancs de même largeur à la place, la valeur dans la liste", () => {
    const { svg, champs } = champsDe({ masque: { genres: ["adresses"] } });
    expect(svg).not.toContain("10.0.99.12/24");
    expect(svg).toContain(`<tspan data-champ="adresse:d_sw2">${BLANC.repeat(LARGEURS.adresse)}</tspan>`);
    const sw2 = champs.find((c) => c.id === "adresse:d_sw2");
    expect(sw2).toMatchObject({ genre: "adresses", libelle: "Adresse de SW-Étage2", valeur: "10.0.99.12/24", devoile: false });
    expect(champs.every((c) => c.genre === "adresses")).toBe(true);
    // Le nom reste lisible.
    expect(svg).toContain(">SW-Étage2<");
  });

  it("un champ dévoilé se dessine avec sa valeur, toujours repéré", () => {
    const { svg, champs } = champsDe({ masque: { genres: ["adresses"], devoiles: ["adresse:d_sw1"] } });
    expect(svg).toContain(`<tspan data-champ="adresse:d_sw1">10.0.99.11/24</tspan>`);
    expect(champs.find((c) => c.id === "adresse:d_sw1")?.devoile).toBe(true);
    expect(champs.find((c) => c.id === "adresse:d_sw2")?.devoile).toBe(false);
  });

  it("cache les VLAN : le mode reste, le natif et les tagués deviennent des champs", () => {
    const { svg, champs } = champsDe({ masque: { genres: ["vlan"] } });
    expect(svg).not.toContain("T 10,20,30");
    expect(svg).toMatch(/Trunk · U <tspan data-champ="vlan-natif:[^"]+">/);
    const natif = champs.find((c) => c.id.startsWith("vlan-natif:") && c.libelle.includes("SW-Étage2"));
    expect(natif).toMatchObject({ valeur: "99", libelle: "VLAN natif, Cœur – SW-Étage2" });
    const tagues = champs.find((c) => c.id.startsWith("vlan-tagues:") && c.libelle.includes("SW-Étage2"));
    expect(tagues?.valeur).toBe("10,20,30");
    expect(champs.some((c) => c.libelle.startsWith("VLAN d'accès,"))).toBe(true);
  });

  it("cache les noms : la liste ne les trahit pas, ni le titre de l'équipement", () => {
    const { svg, champs } = champsDe({ masque: { genres: ["noms", "adresses"] } });
    expect(svg).not.toContain("SW-Étage2");
    expect(champs.find((c) => c.id === "nom:d_sw2")?.valeur).toBe("SW-Étage2");
    expect(champs.every((c) => !c.libelle.includes("SW-Étage2"))).toBe(true);
    expect(champs.find((c) => c.id === "adresse:d_sw2")?.libelle).toMatch(/^Adresse de l'équipement n° \d+$/);
  });

  it("cache les interfaces : chaque bout de câble", () => {
    const { svg, champs } = champsDe({ masque: { genres: ["interfaces"] } });
    expect(svg).not.toContain(">g0/0<");
    const routeur = champs.find((c) => c.valeur === "g0/0");
    expect(routeur?.libelle).toBe("Interface de R-Lycée, vers Cœur");
  });

  it("liste par genre, puis dans l'ordre du plan, de haut en bas", () => {
    const { champs } = champsDe({ masque: { genres: ["vlan", "adresses"] } });
    const genres = champs.map((c) => c.genre);
    expect(genres.indexOf("vlan")).toBeGreaterThan(genres.lastIndexOf("adresses"));
    const adresses = champs.filter((c) => c.genre === "adresses");
    expect(adresses.map((c) => c.y)).toEqual([...adresses.map((c) => c.y)].sort((a, b) => a - b));
  });

  it("le réglage des marques dans les fiches (34D) ne s'écrit que s'il diffère du défaut", () => {
    expect(lireMarquage({ noms: true, adresses: true, vlan: false })).toBeUndefined();
    expect(lireMarquage({ vlan: true, noms: "oui" })).toEqual({ vlan: true });
    expect(lireMarquage("tout")).toBeUndefined();
    expect(marquageDe({ marquage: { noms: false } })).toEqual({ noms: false, adresses: true, vlan: false });
    expect(ecrireSchema(lycee())).not.toContain("marquage");
    expect(ecrireSchema({ ...lycee(), marquage: { adresses: false } })).toContain('"marquage": {\n    "adresses": false\n  }');
  });

  it("un morceau montre sa valeur ou ses blancs", () => {
    expect(texteDuMorceau("x")).toBe("x");
    expect(texteDuMorceau({ champ: "c", valeur: "99", cache: true, largeur: 3 })).toBe(BLANC.repeat(3));
    expect(texteDuMorceau({ champ: "c", valeur: "99", cache: false, largeur: 3 })).toBe("99");
  });
});
