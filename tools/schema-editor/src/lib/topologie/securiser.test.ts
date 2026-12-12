import { describe, expect, it } from "vitest";
import { diagnostiquer } from "./diagnostic";
import { ecrireSchema } from "./format";
import { type Equipement, type Schema, schemaVide } from "./modele";
import { connecter, creerEquipement, relier } from "./operations";
import { ajoutsParRegles, ajoutsVerifies, coeurDe, copieSecurisee, GENRES_PERMIS, NIVEAUX } from "./securiser";

// « Sécuriser ce schéma » (rangée 49C) : ce que chaque niveau ajoute, vérifié et dessiné par l'application, sur une copie.

function equipement(schema: Schema, type: string, nom: string, x: number, y: number): Equipement {
  const e = creerEquipement(schema, type, { x, y });
  e.nom = nom;
  return e;
}
const port = (e: Equipement, rang = 0) => ({ equipement: e.id, interface: (e.interfaces[rang] as { id: string }).id });

/** Un petit site : Internet, un routeur, un cœur, deux switches d'accès, un poste. */
function site() {
  const schema = schemaVide("Siège");
  const internet = equipement(schema, "internet", "Internet", 400, 0);
  const r1 = equipement(schema, "routeur", "R1", 400, 150);
  const coeur = equipement(schema, "switch-coeur", "CŒUR", 400, 450);
  const sw1 = equipement(schema, "switch", "SW1", 200, 600);
  const sw2 = equipement(schema, "switch", "SW2", 600, 600);
  const pc = equipement(schema, "pc", "PC1", 200, 750);
  connecter(schema, port(internet), port(r1, 0));
  connecter(schema, port(r1, 1), port(coeur, 0));
  connecter(schema, port(coeur, 1), port(sw1, 0));
  connecter(schema, port(coeur, 2), port(sw2, 0));
  connecter(schema, port(sw1, 1), port(pc));
  return { schema, internet, r1, coeur, sw1, sw2, pc };
}

const genres = (schema: Schema, niveau: "essentiel" | "standard" | "renforce") => ajoutsParRegles(schema, niveau).map((a) => a.genre);
const nomme = (schema: Schema, nom: string) => schema.equipements.find((e) => e.nom === nom) as Equipement;
const relies = (schema: Schema, a: string, b: string) =>
  schema.liens.filter((l) => [l.a.equipement, l.b.equipement].sort().join() === [nomme(schema, a).id, nomme(schema, b).id].sort().join()).length;

describe("les trois niveaux", () => {
  it("propose à chaque niveau ce qui manque, sans toucher au schéma", () => {
    const { schema } = site();
    const avant = ecrireSchema(schema);
    expect(NIVEAUX.map((n) => n.valeur)).toEqual(["essentiel", "standard", "renforce"]);
    expect(genres(schema, "essentiel")).toEqual(["pare-feu", "vlan-invites", "vlan-gestion"]);
    expect(genres(schema, "standard")).toEqual(["pare-feu", "vlan-invites", "vlan-gestion", "dmz", "lien-double", "ids"]);
    expect(genres(schema, "renforce")).toEqual(["pare-feu", "vlan-invites", "vlan-gestion", "dmz", "lien-double", "ips", "pare-feu-ha", "coeur-double"]);
    expect(ajoutsParRegles(schema, "essentiel")[0]).toEqual({ genre: "pare-feu", titre: "Un pare-feu en tête", raison: "Tout ce qui entre et sort passe par un seul point, où il est filtré." });
    expect(ecrireSchema(schema)).toBe(avant);
    expect(GENRES_PERMIS).toHaveLength(10);
  });

  it("ne propose pas ce que le schéma a déjà", () => {
    const { schema, r1, coeur } = site();
    const fw = equipement(schema, "pare-feu", "FW-A", 500, 300);
    const fw2 = equipement(schema, "pare-feu", "FW-B", 650, 300);
    connecter(schema, port(fw, 0), port(coeur, 5));
    connecter(schema, port(fw, 1), port(coeur, 6));
    connecter(schema, port(fw, 2), port(r1, 2));
    relier(schema, { genre: "haute-disponibilite", de: fw.id, vers: fw2.id });
    schema.vlans.push({ id: "v1", numero: 50, nom: "Wi-Fi invités", sousReseaux: [] }, { id: "v2", numero: 99, nom: "Management", sousReseaux: [] }, { id: "v3", numero: 30, nom: "DMZ", sousReseaux: [] });
    equipement(schema, "equipement-reseau", "Sonde IDS", 100, 450);
    const second = equipement(schema, "switch-coeur", "CŒUR-B", 550, 450);
    relier(schema, { genre: "haute-disponibilite", de: coeur.id, vers: second.id });
    expect(genres(schema, "renforce")).toEqual([]);
    expect(genres(schemaVide(), "renforce")).toEqual([]);
    // Des postes seuls : rien à sécuriser par le réseau.
    const postes = schemaVide();
    equipement(postes, "pc", "PC1", 0, 0);
    expect(genres(postes, "renforce")).toEqual([]);
  });
});

describe("la copie sécurisée", () => {
  it("pose le pare-feu en coupure entre la sortie et le cœur, en « prévu », sans adresse", () => {
    const { schema } = site();
    const avant = ecrireSchema(schema);
    const { schema: copie, equipements, liens } = copieSecurisee(schema, "essentiel", ajoutsParRegles(schema, "essentiel"));
    expect(ecrireSchema(schema)).toBe(avant);
    expect([copie.id, copie.titre]).toEqual(["", "Siège · sécurité essentiel"]);
    expect([equipements, liens]).toEqual([1, 1]);
    const fw = nomme(copie, "FW");
    expect(fw).toMatchObject({ type: "pare-feu", statut: "prevu", role: "Filtrage en tête", position: { x: 400, y: 300 } });
    expect(fw.gestion?.adresse).toBeUndefined();
    expect([relies(copie, "R1", "FW"), relies(copie, "FW", "CŒUR"), relies(copie, "R1", "CŒUR")]).toEqual([1, 1, 0]);
    expect(copie.liens.find((l) => l.description === "Vers le réseau interne")?.statut).toBe("prevu");
    expect(copie.vlans.map((v) => [v.numero, v.nom])).toEqual([[90, "Invités (prévu)"], [99, "Gestion (prévu)"]]);
    expect(diagnostiquer(copie).filter((c) => c.niveau === "erreur")).toEqual([]);
  });

  it("ajoute au niveau standard la DMZ, le second lien et la sonde sur le cœur", () => {
    const { schema } = site();
    schema.vlans.push({ id: "v1", numero: 90, nom: "Imprimantes", sousReseaux: [] });
    const { schema: copie, equipements, liens } = copieSecurisee(schema, "standard", ajoutsParRegles(schema, "standard"));
    expect([equipements, liens]).toEqual([3, 4]);
    expect(copie.vlans.find((v) => v.nom === "Invités (prévu)")?.numero).toBe(91);
    expect(relies(copie, "FW", "CŒUR")).toBe(2);
    expect(relies(copie, "FW", "SW-DMZ")).toBe(1);
    expect(relies(copie, "CŒUR", "IDS")).toBe(1);
    const dmz = copie.groupes.find((g) => g.nom === "DMZ (prévue)");
    expect(dmz).toMatchObject({ genre: "zone", membres: [nomme(copie, "SW-DMZ").id] });
    // Rien n'est posé sur un équipement qui était là.
    const places = copie.equipements.map((e) => `${e.position.x},${e.position.y}`);
    expect(new Set(places).size).toBe(places.length);
    expect(diagnostiquer(copie).filter((c) => c.niveau === "erreur")).toEqual([]);
  });

  it("double au niveau renforcé le pare-feu et le cœur, et met l'IPS en coupure", () => {
    const { schema } = site();
    const { schema: copie } = copieSecurisee(schema, "renforce", ajoutsParRegles(schema, "renforce"));
    expect(copie.equipements.some((e) => e.nom === "IDS")).toBe(false);
    expect([relies(copie, "FW", "IPS"), relies(copie, "IPS", "CŒUR")]).toEqual([1, 1]);
    expect(copie.relations.filter((r) => r.genre === "haute-disponibilite").map((r) => r.nom)).toEqual(["Actif / passif", "Cœurs redondants"]);
    expect(nomme(copie, "FW-2")).toMatchObject({ type: "pare-feu", statut: "prevu" });
    expect(nomme(copie, "CŒUR-2")).toMatchObject({ type: "switch-coeur", statut: "prevu" });
    // Le second pare-feu a les mêmes voisins que le premier ; chaque switch va aux deux cœurs.
    for (const voisin of ["R1", "IPS", "CŒUR", "SW-DMZ"]) expect(relies(copie, "FW-2", voisin)).toBe(1);
    for (const voisin of ["SW1", "SW2", "CŒUR", "IPS", "FW", "FW-2"]) expect(relies(copie, "CŒUR-2", voisin)).toBe(1);
    expect(relies(copie, "CŒUR-2", "PC1")).toBe(0);
    expect(copie.equipements.filter((e) => e.statut === "prevu")).toHaveLength(5);
    expect(diagnostiquer(copie).filter((c) => c.niveau === "erreur")).toEqual([]);
    // La copie n'a plus rien à recevoir.
    expect(ajoutsParRegles(copie, "renforce")).toEqual([]);
  });

  it("se passe de sortie ou de cœur, et garde un nom libre et la page", () => {
    const sansSortie = schemaVide();
    const sw = equipement(sansSortie, "switch", "SW1", 300, 300);
    equipement(sansSortie, "pc", "FW", 0, 0);
    sansSortie.pages = [{ id: "p0", nom: "Accueil" }, { id: "p1", nom: "Étage" }];
    sw.page = "p1";
    expect(coeurDe(sansSortie)?.id).toBe(sw.id);
    const { schema: copie } = copieSecurisee(sansSortie, "standard", ajoutsParRegles(sansSortie, "standard"));
    const fw = nomme(copie, "FW (prévu)");
    expect(fw).toMatchObject({ type: "pare-feu", page: "p1", position: { x: 300, y: 150 } });
    expect(relies(copie, "FW (prévu)", "SW1")).toBe(2);
    expect(copie.groupes.find((g) => g.nom === "DMZ (prévue)")?.page).toBe("p1");
    expect(copie.titre).toBe("Schéma réseau · sécurité standard");

    // Un routeur sans cœur : le pare-feu se pose sur son câble vers l'intérieur ; pas de sonde sans cœur.
    const sansCoeur = schemaVide("Agence");
    const r = equipement(sansCoeur, "routeur", "R1", 0, 0);
    const srv = equipement(sansCoeur, "serveur", "SRV", 0, 300);
    connecter(sansCoeur, port(r, 1), port(srv));
    expect(coeurDe(sansCoeur)).toBeNull();
    expect(genres(sansCoeur, "renforce")).toEqual(["pare-feu", "vlan-invites", "vlan-gestion", "dmz", "pare-feu-ha"]);
    const agence = copieSecurisee(sansCoeur, "renforce", ajoutsParRegles(sansCoeur, "renforce")).schema;
    expect([relies(agence, "R1", "FW"), relies(agence, "FW", "SRV"), relies(agence, "FW-2", "SRV")]).toEqual([1, 1, 1]);

    // Un routeur seul : le pare-feu se pose au-dessus de lui.
    const seul = schemaVide();
    equipement(seul, "routeur", "R1", 0, 0);
    expect(relies(copieSecurisee(seul, "essentiel", ajoutsParRegles(seul, "essentiel")).schema, "FW", "R1")).toBe(1);
  });
});

describe("la liste de l'assistant, vérifiée", () => {
  it("ne garde que les genres connus et utiles, une fois chacun, dans l'ordre du dessin", () => {
    const { schema } = site();
    const verifies = ajoutsVerifies(schema, [
      { genre: "ids", raison: "  Le cœur porte tout le trafic entre VLAN.  " },
      { genre: "bastion", raison: "Inconnu : ignoré." },
      { genre: "pare-feu", raison: "" },
      { genre: "ids", raison: "Doublon." },
      { genre: "pare-feu-ha", raison: "x".repeat(400) },
    ]);
    expect(verifies.map((a) => a.genre)).toEqual(["pare-feu", "ids", "pare-feu-ha"]);
    expect(verifies[0]?.raison).toBe("Tout ce qui entre et sort passe par un seul point, où il est filtré.");
    expect(verifies[1]).toEqual({ genre: "ids", titre: "Une sonde de détection (IDS)", raison: "Le cœur porte tout le trafic entre VLAN." });
    expect(verifies[2]?.raison).toHaveLength(240);
    // Sans pare-feu, ni DMZ ni second lien ne se dessinent : ils sont écartés.
    expect(ajoutsVerifies(schema, [{ genre: "dmz", raison: "" }, { genre: "lien-double", raison: "" }])).toEqual([]);
    // La prévention en coupure remplace la sonde.
    expect(ajoutsVerifies(schema, [{ genre: "ids", raison: "" }, { genre: "ips", raison: "" }]).map((a) => a.genre)).toEqual(["ips"]);
    const { schema: copie, equipements } = copieSecurisee(schema, "standard", verifies);
    expect(equipements).toBe(3);
    expect(copie.equipements.filter((e) => e.statut === "prevu").map((e) => e.nom)).toEqual(["FW", "IDS", "FW-2"]);
  });
});
