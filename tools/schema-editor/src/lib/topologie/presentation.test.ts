import { describe, expect, it } from "vitest";
import { schemaVide } from "./modele";
import { connecter, creerEquipement } from "./operations";
import { ficheDe, legendeDe, nomDeLaVue, pageVoisine, pointsDeSecurite, vueDeDepart, vueDuModele, VUES_PRESENTEES } from "./presentation";
import { numerosDuPlan, revueDe } from "./revue";
import { couleursDuTheme, estImage, estPdf, exporterSchema, exporterSchemas, FEUILLE_IMAGE, FORMATS_EXPORT, svgAutonome } from "./sorties";
import { vue } from "./vues";

function salle() {
  const schema = schemaVide("BIDULAB");
  creerEquipement(schema, "routeur", { x: 0, y: 0 });
  creerEquipement(schema, "switch", { x: 300, y: 200 });
  creerEquipement(schema, "nas", { x: 600, y: 400 });
  const [routeur, , nas] = schema.equipements;
  if (!routeur || !nas) throw new Error("équipements absents");
  return { schema, routeur, nas };
}

describe("le mode présentation (53B)", () => {
  it("propose trois vues ; « Sécurité » se dessine sur la vue physique", () => {
    expect(VUES_PRESENTEES.map((v) => v.nom)).toEqual(["Physique", "Logique et VLAN", "Sécurité"]);
    expect(vueDuModele("physique")).toBe("physique");
    expect(vueDuModele("logique")).toBe("logique");
    expect(vueDuModele("securite")).toBe("physique");
    expect(nomDeLaVue("securite")).toBe("Sécurité");
    expect(nomDeLaVue("logique")).toBe("Logique et VLAN");
  });

  it("part de la vue du schéma quand la pilule l'a, de la vue physique sinon", () => {
    expect(vueDeDepart({ vue: "logique" })).toBe("logique");
    expect(vueDeDepart({ vue: "physique" })).toBe("physique");
    expect(vueDeDepart({ vue: "stockage" })).toBe("physique");
  });

  it("dit d'un équipement son nom, son adresse et son rôle ; sans rôle saisi, son type", () => {
    const { routeur: e } = salle();
    expect(ficheDe(e)).toEqual({ nom: e.nom, adresse: "", role: "Routeur" });
    e.role = "  Passerelle du site  ";
    e.gestion = { ...e.gestion, adresse: "10.0.0.1" };
    expect(ficheDe(e)).toEqual({ nom: e.nom, adresse: "10.0.0.1", role: "Passerelle du site" });
  });

  it("tourne les pages sans faire le tour", () => {
    const { schema } = salle();
    expect(pageVoisine(schema, undefined, 1)).toBeNull();
    schema.pages = [
      { id: "p1", nom: "Salle" },
      { id: "p2", nom: "Annexe" },
    ];
    expect(pageVoisine(schema, "p1", 1)).toBe("p2");
    expect(pageVoisine(schema, "p2", 1)).toBeNull();
    expect(pageVoisine(schema, "p2", -1)).toBe("p1");
    expect(pageVoisine(schema, "p1", -1)).toBeNull();
    // Une page inconnue vaut la première.
    expect(pageVoisine(schema, "ailleurs", 1)).toBe("p2");
  });

  it("pose une pastille par objet que la revue signale, avec le titre du point en une phrase", () => {
    const { schema, nas } = salle();
    const commutateur = schema.equipements[1];
    if (!commutateur) throw new Error("commutateur absent");
    // Un équipement critique qui tient par un seul câble : la revue le signale.
    nas.criticite = "critique";
    connecter(schema, { equipement: nas.id, interface: nas.interfaces[0]?.id ?? "" }, { equipement: commutateur.id, interface: commutateur.interfaces[0]?.id ?? "" });
    const attendus = numerosDuPlan(revueDe(schema).points);
    const points = pointsDeSecurite(schema);
    expect(points.map((p) => [p.objet, p.numero])).toEqual(attendus.map((n) => [n.objet, n.numero]));
    expect(points.length).toBeGreaterThan(0);
    for (const p of points) {
      expect(p.phrase).toMatch(/[.!?…]$/);
      expect(p.ton).toBe(attendus.find((n) => n.objet === p.objet)?.critique ? "critique" : "ecart");
      expect(p.titre.startsWith(`${p.numero} : `)).toBe(true);
    }
    // Un schéma sans rien à signaler : aucune pastille.
    expect(pointsDeSecurite(schemaVide("Vide"))).toEqual([]);
  });

  it("légende seulement ce que la page montre", () => {
    const { schema } = salle();
    const legende = legendeDe(schema);
    expect(legende.familles.map((f) => f.nom)).toEqual(["Réseau", "Stockage"]);
    expect(legende.traits).toEqual([]);
    expect(legende.cercle).toBe(false);
    expect(legendeDe(schemaVide("Vide"), vue("logique"))).toEqual({ familles: [], traits: [], cercle: false });
  });
});

describe("l'export (53B)", () => {
  it("propose le PDF parmi les images, et ne l'écrit pas lui-même", async () => {
    expect(FORMATS_EXPORT.map((f) => f.valeur)).toEqual(["png", "svg", "pdf", "drawio", "json"]);
    expect(estPdf("pdf")).toBe(true);
    expect(estPdf("png")).toBe(false);
    expect(estImage("pdf")).toBe(true);
    const { schema } = salle();
    await expect(exporterSchema(schema, "pdf")).rejects.toThrow("Imprimer");
    await expect(exporterSchemas([schema], "pdf")).rejects.toThrow("un schéma à la fois");
  });

  it("garde le fond clair tant que la case est cochée, et prend les couleurs de l'écran sinon", () => {
    const { schema } = salle();
    const clair = svgAutonome(schema, undefined, undefined, FEUILLE_IMAGE);
    expect(clair).not.toContain("var(--");
    expect(clair).not.toContain("data-fond");
    expect(svgAutonome(schema, undefined, undefined, { cartouche: false, legende: true, etabliPar: "" })).toBe(clair);

    const ecran: Record<string, string> = { "--fond": "#1c1b22", "--texte": "#f2eee6" };
    const sombre = svgAutonome(schema, undefined, undefined, { ...FEUILLE_IMAGE, clair: false }, undefined, (nom) => ecran[nom] ?? "");
    expect(sombre).not.toContain("var(--");
    expect(sombre).toMatch(/^<svg[^>]*><rect data-fond="" x="-?[\d.]+" y="-?[\d.]+" width="[\d.]+" height="[\d.]+" fill="#1c1b22"\/>/);
    expect(sombre).toContain('fill="#f2eee6"');
    // Une couleur que la page ne définit pas garde sa valeur claire ; sans fond défini, il est blanc.
    expect(couleursDuTheme('<svg viewBox="0 0 10 10"><path stroke="var(--bordure, #dedae8)"/></svg>', () => "")).toBe(
      '<svg viewBox="0 0 10 10"><rect data-fond="" x="0" y="0" width="10" height="10" fill="#ffffff"/><path stroke="#dedae8"/></svg>',
    );
    // Hors d'une page (pas de document), rien ne se lit : les valeurs claires restent.
    expect(couleursDuTheme('<svg viewBox="0 0 1 1"><path stroke="var(--texte, #221d2e)"/></svg>')).toContain('stroke="#221d2e"');
  });
});
