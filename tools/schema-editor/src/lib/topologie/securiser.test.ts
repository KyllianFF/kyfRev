import { describe, expect, it } from "vitest";
import { diagnostiquer } from "./diagnostic";
import { ecrireSchema } from "./format";
import { type Equipement, type Schema, schemaVide } from "./modele";
import { connecter, creerEquipement, relier } from "./operations";
import { ajoutsParRegles, ajoutsVerifies, apercuDe, appliquerAjouts, coeurDe, copieSecurisee, GENRES_PERMIS, NIVEAUX, nomDuNiveau } from "./securiser";

// « Sécuriser ce schéma » (rangées 49C et 51C) : ce que chaque profil ajoute, vérifié et dessiné par l'application ; montré
// d'abord sur le plan, en prévisualisation, puis écrit ajout par ajout, ou dupliqué vers une variante.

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
    // Les noms de la rangée 51 : le premier profil n'ajoute aucun matériel, le pare-feu commence au deuxième.
    expect(NIVEAUX.map((n) => nomDuNiveau(n.valeur))).toEqual(["Durcissement logique", "Standard (Périmètre & DMZ)", "Haute Dispo (Critique / NIS 2)"]);
    expect(genres(schema, "essentiel")).toEqual(["vlan-invites", "vlan-gestion"]);
    expect(genres(schema, "standard")).toEqual(["pare-feu", "vlan-invites", "vlan-gestion", "dmz", "bastion", "ids"]);
    expect(genres(schema, "renforce")).toEqual(["pare-feu", "vlan-invites", "vlan-gestion", "dmz", "bastion", "lien-double", "ips", "pare-feu-ha", "wan-double", "coeur-double"]);
    expect(ajoutsParRegles(schema, "standard")[0]).toEqual({
      genre: "pare-feu",
      titre: "Un pare-feu en tête",
      raison: "Tout ce qui entre et sort passe par un seul point, où il est filtré.",
      pourquoi: { risque: expect.stringContaining("filtré"), spof: expect.stringContaining("Haute Dispo"), reseau: expect.stringContaining("routage") },
    });
    // Ce qui est ignoré ne se propose plus, ni ce qui en dépend.
    expect(ajoutsParRegles(schema, "standard", ["pare-feu"]).map((a) => a.genre)).toEqual(["vlan-invites", "vlan-gestion", "ids"]);
    expect(ecrireSchema(schema)).toBe(avant);
    expect(GENRES_PERMIS).toHaveLength(12);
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
    equipement(schema, "serveur", "Bastion", 100, 300);
    connecter(schema, port(equipement(schema, "internet", "Internet B", 550, 0)), port(r1, 3));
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
    const trois = ajoutsVerifies(schema, [{ genre: "pare-feu", raison: "" }, { genre: "vlan-invites", raison: "" }, { genre: "vlan-gestion", raison: "" }]);
    const { schema: copie, equipements, liens } = copieSecurisee(schema, "essentiel", trois);
    expect(ecrireSchema(schema)).toBe(avant);
    expect([copie.id, copie.titre]).toEqual(["", "Siège · Durcissement logique"]);
    expect([equipements, liens]).toEqual([1, 1]);
    const fw = nomme(copie, "FW");
    expect(fw).toMatchObject({ type: "pare-feu", statut: "prevu", role: "Filtrage en tête", position: { x: 400, y: 300 } });
    expect(fw.gestion?.adresse).toBeUndefined();
    expect([relies(copie, "R1", "FW"), relies(copie, "FW", "CŒUR"), relies(copie, "R1", "CŒUR")]).toEqual([1, 1, 0]);
    expect(copie.liens.find((l) => l.description === "Vers le réseau interne")?.statut).toBe("prevu");
    expect(copie.vlans.map((v) => [v.numero, v.nom])).toEqual([[90, "Invités (prévu)"], [99, "Gestion (prévu)"]]);
    expect(diagnostiquer(copie).filter((c) => c.niveau === "erreur")).toEqual([]);
  });

  it("ajoute au profil Standard la DMZ, le bastion et la sonde sur le cœur", () => {
    const { schema } = site();
    schema.vlans.push({ id: "v1", numero: 90, nom: "Imprimantes", sousReseaux: [] });
    const { schema: copie, equipements, liens } = copieSecurisee(schema, "standard", ajoutsParRegles(schema, "standard"));
    expect([equipements, liens]).toEqual([4, 4]);
    expect(copie.vlans.find((v) => v.nom === "Invités (prévu)")?.numero).toBe(91);
    expect(relies(copie, "FW", "CŒUR")).toBe(1);
    // Le bastion : sur une patte du pare-feu, et c'est par lui qu'on administre le cœur.
    expect(nomme(copie, "Bastion")).toMatchObject({ type: "serveur", statut: "prevu", role: "Bastion d'administration" });
    expect(relies(copie, "FW", "Bastion")).toBe(1);
    expect(copie.relations.map((x) => [x.genre, x.de, x.vers, x.statut])).toEqual([["administration", nomme(copie, "Bastion").id, nomme(copie, "CŒUR").id, "prevu"]]);
    expect(relies(copie, "FW", "SW-DMZ")).toBe(1);
    expect(relies(copie, "CŒUR", "IDS")).toBe(1);
    const dmz = copie.groupes.find((g) => g.nom === "DMZ (prévue)");
    expect(dmz).toMatchObject({ genre: "zone", membres: [nomme(copie, "SW-DMZ").id] });
    // Rien n'est posé sur un équipement qui était là.
    const places = copie.equipements.map((e) => `${e.position.x},${e.position.y}`);
    expect(new Set(places).size).toBe(places.length);
    expect(diagnostiquer(copie).filter((c) => c.niveau === "erreur")).toEqual([]);
  });

  it("double au profil Haute Dispo le pare-feu, le lien WAN et le cœur, et met l'IPS en coupure", () => {
    const { schema } = site();
    const { schema: copie } = copieSecurisee(schema, "renforce", ajoutsParRegles(schema, "renforce"));
    expect(copie.equipements.some((e) => e.nom === "IDS")).toBe(false);
    expect([relies(copie, "FW", "IPS"), relies(copie, "IPS", "CŒUR")]).toEqual([1, 1]);
    expect(copie.relations.filter((r) => r.genre === "haute-disponibilite").map((r) => r.nom)).toEqual(["Actif / passif", "Cœurs redondants"]);
    expect(nomme(copie, "FW-2")).toMatchObject({ type: "pare-feu", statut: "prevu" });
    expect(nomme(copie, "CŒUR-2")).toMatchObject({ type: "switch-coeur", statut: "prevu" });
    // Le second pare-feu a les mêmes voisins que le premier ; chaque switch va aux deux cœurs.
    for (const voisin of ["R1", "IPS", "CŒUR", "SW-DMZ", "Bastion"]) expect(relies(copie, "FW-2", voisin)).toBe(1);
    // Le second accès, par un autre opérateur, arrive sur le même routeur.
    expect(nomme(copie, "Second accès WAN")).toMatchObject({ type: "internet", statut: "prevu", role: "Second opérateur", position: { x: 550, y: 0 } });
    expect(relies(copie, "Second accès WAN", "R1")).toBe(1);
    for (const voisin of ["SW1", "SW2", "CŒUR", "IPS", "FW", "FW-2"]) expect(relies(copie, "CŒUR-2", voisin)).toBe(1);
    expect(relies(copie, "CŒUR-2", "PC1")).toBe(0);
    expect(copie.equipements.filter((e) => e.statut === "prevu")).toHaveLength(7);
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
    expect(relies(copie, "FW (prévu)", "SW1")).toBe(1);
    expect(copie.groupes.find((g) => g.nom === "DMZ (prévue)")?.page).toBe("p1");
    expect(copie.titre).toBe("Schéma réseau · Standard (Périmètre & DMZ)");

    // Un routeur sans cœur : le pare-feu se pose sur son câble vers l'intérieur ; pas de sonde sans cœur.
    const sansCoeur = schemaVide("Agence");
    const r = equipement(sansCoeur, "routeur", "R1", 0, 0);
    const srv = equipement(sansCoeur, "serveur", "SRV", 0, 300);
    connecter(sansCoeur, port(r, 1), port(srv));
    expect(coeurDe(sansCoeur)).toBeNull();
    expect(genres(sansCoeur, "renforce")).toEqual(["pare-feu", "vlan-invites", "vlan-gestion", "dmz", "bastion", "pare-feu-ha"]);
    const agence = copieSecurisee(sansCoeur, "renforce", ajoutsParRegles(sansCoeur, "renforce")).schema;
    expect([relies(agence, "R1", "FW"), relies(agence, "FW", "SRV"), relies(agence, "FW-2", "SRV")]).toEqual([1, 1, 1]);

    // Un routeur seul : le pare-feu se pose au-dessus de lui.
    const seul = schemaVide();
    equipement(seul, "routeur", "R1", 0, 0);
    expect(relies(copieSecurisee(seul, "standard", ajoutsParRegles(seul, "standard")).schema, "FW", "R1")).toBe(1);
  });
});

describe("la liste de l'assistant, vérifiée", () => {
  it("ne garde que les genres connus et utiles, une fois chacun, dans l'ordre du dessin", () => {
    const { schema } = site();
    const verifies = ajoutsVerifies(schema, [
      { genre: "ids", raison: "  Le cœur porte tout le trafic entre VLAN.  " },
      { genre: "honeypot", raison: "Inconnu : ignoré." },
      { genre: "pare-feu", raison: "" },
      { genre: "ids", raison: "Doublon." },
      { genre: "pare-feu-ha", raison: "x".repeat(400) },
    ]);
    expect(verifies.map((a) => a.genre)).toEqual(["pare-feu", "ids", "pare-feu-ha"]);
    expect(verifies[0]?.raison).toBe("Tout ce qui entre et sort passe par un seul point, où il est filtré.");
    expect(verifies[1]).toMatchObject({ genre: "ids", titre: "Une sonde de détection (IDS)", raison: "Le cœur porte tout le trafic entre VLAN." });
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

describe("la prévisualisation sur le plan (51C)", () => {
  /** Un cas courant : un routeur relié à deux cœurs, un rang seulement entre eux. */
  function deuxCoeurs() {
    const schema = schemaVide("Labo");
    const internet = equipement(schema, "internet", "Internet", 400, 0);
    const r1 = equipement(schema, "routeur", "R1", 400, 160);
    const c1 = equipement(schema, "switch-coeur", "C1", 300, 320);
    const c2 = equipement(schema, "switch-coeur", "C2", 500, 320);
    const sw = equipement(schema, "switch", "SW1", 400, 480);
    connecter(schema, port(internet), port(r1, 0));
    const [l1, l2] = [connecter(schema, port(r1, 1), port(c1, 0)), connecter(schema, port(r1, 2), port(c2, 0))];
    connecter(schema, port(c1, 1), port(sw, 0));
    connecter(schema, port(c2, 1), port(sw, 1));
    schema.groupes.push({ id: "g1", nom: "Salle", genre: "zone", membres: [sw.id], position: { x: 300, y: 420 }, taille: { largeur: 200, hauteur: 120 } });
    schema.annotations.push({ id: "n1", genre: "texte", texte: "Accès", position: { x: 100, y: 480 } } as Schema["annotations"][number]);
    return { schema, r1, c1, c2, sw, l1, l2 };
  }

  it("dessine les ajouts sur une copie, les marque, les numérote, et ne touche pas au schéma", () => {
    const { schema } = site();
    const avant = ecrireSchema(schema);
    const apercu = apercuDe(schema, ajoutsParRegles(schema, "standard"));
    expect(ecrireSchema(schema)).toBe(avant);
    // Le même schéma, pas un autre : il garde son identifiant, et le plan le montre à la place.
    expect(apercu.schema.id).toBe(schema.id);
    expect(apercu.cartes.map((c) => [c.genre, c.numero, c.avec])).toEqual([
      ["pare-feu", 1, []],
      ["vlan-invites", undefined, []],
      ["vlan-gestion", undefined, []],
      ["dmz", 2, ["pare-feu"]],
      ["bastion", 3, ["pare-feu"]],
      ["ids", 4, []],
    ]);
    // Le numéro se pose sur l'équipement ajouté.
    expect(apercu.cartes.filter((c) => c.ancre).map((c) => nomme(apercu.schema, { "pare-feu": "FW", dmz: "SW-DMZ", bastion: "Bastion", ids: "IDS" }[c.genre as "ids"]).id)).toEqual(apercu.cartes.filter((c) => c.ancre).map((c) => c.ancre));
    // Tout ce qui est nouveau est marqué « ajout » ; le câble de R1, désormais vers le pare-feu, « rebranché ».
    const nouveaux = apercu.schema.equipements.filter((e) => !schema.equipements.some((x) => x.id === e.id));
    expect(nouveaux.map((e) => apercu.marques.get(e.id))).toEqual(["ajout", "ajout", "ajout", "ajout"]);
    const rebranches = [...apercu.marques].filter(([, m]) => m === "rebranche").map(([id]) => id);
    expect(rebranches).toEqual([schema.liens[1]?.id]);
    expect(apercu.marques.get(apercu.schema.groupes[0]?.id ?? "")).toBe("ajout");
    // Rien de ce qui était là n'est marqué, et il y avait la place : le plan ne descend pas.
    for (const e of schema.equipements) expect(apercu.marques.has(e.id)).toBe(false);
    expect(apercu.descendu).toBe(false);
  });

  it("fait descendre ce qui est sous la sortie quand la place manque, zones et notes comprises, et ne laisse aucun câble contourner le pare-feu", () => {
    const { schema, r1, c1, c2, sw, l1, l2 } = deuxCoeurs();
    const apercu = apercuDe(schema, ajoutsVerifies(schema, [{ genre: "pare-feu", raison: "" }]));
    expect(apercu.descendu).toBe(true);
    const copie = apercu.schema;
    const y = (id: string) => copie.equipements.find((e) => e.id === id)?.position.y;
    // Un rang s'ouvre : les cœurs et l'accès descendent de 160, le routeur reste, le pare-feu se pose entre les deux.
    expect([y(r1.id), y(c1.id), y(c2.id), y(sw.id)]).toEqual([160, 480, 480, 640]);
    expect(nomme(copie, "FW").position).toEqual({ x: 400, y: 320 });
    expect(copie.groupes[0]?.position.y).toBe(580);
    expect(copie.annotations[0]?.position.y).toBe(640);
    expect([relies(copie, "R1", "FW"), relies(copie, "FW", "C1"), relies(copie, "FW", "C2"), relies(copie, "R1", "C1"), relies(copie, "R1", "C2")]).toEqual([1, 1, 1, 0, 0]);
    // Les deux câbles du routeur existaient : ils sont rebranchés, pas ajoutés ; le troisième est nouveau.
    expect([l1.id, l2.id].map((id) => apercu.marques.get(id))).toEqual(["rebranche", "rebranche"]);
    expect([...apercu.marques.values()].filter((m) => m === "ajout")).toHaveLength(2);
  });

  it("allonge une zone à cheval sur le rang qui s'ouvre", () => {
    const { schema } = deuxCoeurs();
    schema.groupes.push({ id: "g2", nom: "Tout", genre: "zone", membres: [], position: { x: 200, y: 100 }, taille: { largeur: 400, hauteur: 460 } });
    const copie = apercuDe(schema, ajoutsVerifies(schema, [{ genre: "pare-feu", raison: "" }])).schema;
    expect(copie.groupes.find((g) => g.id === "g2")).toMatchObject({ position: { y: 100 }, taille: { hauteur: 620 } });
  });

  it("écrit un ajout sur le schéma avec ce dont il a besoin, et la prévisualisation suivante ne le propose plus", () => {
    const { schema } = site();
    expect(appliquerAjouts(schema, ["dmz"])).toEqual(["pare-feu", "dmz"]);
    expect(schema.equipements.filter((e) => e.statut === "prevu").map((e) => e.nom)).toEqual(["FW", "SW-DMZ"]);
    const suite = apercuDe(schema, ajoutsParRegles(schema, "standard"));
    expect(suite.cartes.map((c) => [c.genre, c.numero, c.avec])).toEqual([
      ["vlan-invites", undefined, []],
      ["vlan-gestion", undefined, []],
      ["bastion", 1, []],
      ["ids", 2, []],
    ]);
    // Tout appliquer : plus rien à proposer.
    appliquerAjouts(schema, suite.cartes.map((c) => c.genre));
    expect(ajoutsParRegles(schema, "standard")).toEqual([]);
    expect(diagnostiquer(schema).filter((c) => c.niveau === "erreur")).toEqual([]);
  });
});
