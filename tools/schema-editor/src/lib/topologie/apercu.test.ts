import { describe, expect, it } from "vitest";
import { schemaDeVignette } from "./apercu";
import { dessinerSchema } from "./dessin";
import { schemaVide } from "./modele";
import { ajouterInterface, connecter, creerEquipement } from "./operations";

describe("la vignette de l'accueil (56B)", () => {
  const exemple = () => {
    const schema = schemaVide("Essai");
    const a = creerEquipement(schema, "switch", { x: 0, y: 0 });
    const b = creerEquipement(schema, "serveur", { x: 300, y: 0 });
    a.nom = "SW-CŒUR";
    b.nom = "SRV-1";
    a.gestion = { adresse: "10.9.8.7/24" };
    const [ia, ib] = [ajouterInterface(schema, a.id), ajouterInterface(schema, b.id)];
    ia.nom = "Gi0/41";
    ib.adresses = [{ adresse: "10.9.8.20", prefixe: 24 }];
    const lien = connecter(schema, { equipement: a.id, interface: ia.id }, { equipement: b.id, interface: ib.id });
    return { schema, lien };
  };

  it("garde les noms, sans adresses ni ports, même quand un câble demande ses libellés", () => {
    const { schema, lien } = exemple();
    schema.affichage = { densite: "detaille", ports: true };
    lien.libelles = "tout";
    const entier = dessinerSchema(schema);
    expect(entier).toContain("10.9.8.7");
    expect(entier).toContain("Gi0/41");
    const vignette = dessinerSchema(schemaDeVignette(schema));
    expect(vignette).toContain("SW-CŒUR");
    expect(vignette).toContain("SRV-1");
    expect(vignette).not.toContain("10.9.8.");
    expect(vignette).not.toContain("Gi0/41");
  });

  it("ne touche pas au schéma", () => {
    const { schema, lien } = exemple();
    lien.libelles = "ports";
    const avant = JSON.stringify(schema);
    dessinerSchema(schemaDeVignette(schema));
    expect(JSON.stringify(schema)).toBe(avant);
  });
});
