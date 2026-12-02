import { describe, expect, it } from "vitest";
import { lycee } from "./lycee.exemple";
import {
  A_REFAIRE_PAR_DEFAUT,
  cleDuNom,
  comparer,
  issueProposee,
  NOMS_ISSUE,
  preparerMemoire,
  type ReglagesMemoire,
  reglagesValides,
  reperesDesEcarts,
  SEUIL_OUBLI,
  texteDesEcarts,
  texteDesJustes,
  texteDuTemps,
  tonsDesEcarts,
} from "./memoire";
import type { Equipement, Lien, Schema } from "./modele";

const reglages = (r: Partial<ReglagesMemoire> = {}): ReglagesMemoire => ({ page: "", depart: "equipements", aRefaire: { ...A_REFAIRE_PAR_DEFAUT }, ...r });
const equipement = (schema: Schema, nom: string): Equipement => {
  const e = schema.equipements.find((x) => x.nom === nom);
  if (!e) throw new Error(nom);
  return e;
};
const lien = (schema: Schema, id: string): Lien => {
  const l = schema.liens.find((x) => x.id === id);
  if (!l) throw new Error(id);
  return l;
};
const textes = (schema: Schema, copie: Schema, r = reglages(), ports = false) => comparer(schema, copie, r, { ports }).ecarts.map((e) => e.texte);

describe("la copie à refaire", () => {
  it("retire les câbles, les VLAN et les adresses, garde les équipements à leur place", () => {
    const original = lycee();
    const copie = preparerMemoire(original, reglages());
    expect(copie.liens).toEqual([]);
    expect(copie.agregats).toEqual([]);
    expect(copie.equipements.map((e) => [e.id, e.position])).toEqual(original.equipements.map((e) => [e.id, e.position]));
    expect(copie.equipements.flatMap((e) => e.interfaces).some((i) => i.vlan || i.adresses.length > 0)).toBe(false);
    expect(copie.equipements.some((e) => e.gestion || e.passerelle)).toBe(false);
    // L'original ne change pas.
    expect(original.liens).toHaveLength(6);
    expect(equipement(original, "Cœur").gestion?.adresse).toBe("10.0.99.1/24");
  });

  it("ne retire que ce qui est coché", () => {
    const original = lycee();
    const sansAdresses = preparerMemoire(original, reglages({ aRefaire: { cables: false, vlan: true, adresses: false } }));
    expect(sansAdresses.liens).toHaveLength(6);
    expect(equipement(sansAdresses, "Cœur").gestion?.adresse).toBe("10.0.99.1/24");
    expect(equipement(sansAdresses, "Cœur").interfaces.some((i) => i.vlan)).toBe(false);
    const gestionVlan = lycee();
    const coeur = equipement(gestionVlan, "Cœur");
    coeur.gestion = { adresse: "10.0.99.1/24", vlan: 99 };
    gestionVlan.agregats = [{ id: "a_1", equipement: coeur.id, nom: "Po1", mode: "lacp", membres: ["i_c1"], vlan: { mode: "trunk", natif: 99 } }];
    const vlanSeul = preparerMemoire(gestionVlan, reglages({ aRefaire: { cables: false, vlan: true, adresses: false } }));
    expect(equipement(vlanSeul, "Cœur").gestion).toEqual({ adresse: "10.0.99.1/24" });
    expect(vlanSeul.agregats[0]?.vlan).toBeUndefined();
    const adressesSeules = preparerMemoire(gestionVlan, reglages({ aRefaire: { cables: false, vlan: false, adresses: true } }));
    expect(equipement(adressesSeules, "Cœur").gestion).toEqual({ vlan: 99 });
  });

  it("vide le plateau, et ne garde que la page choisie", () => {
    const original = lycee();
    original.pages = [
      { id: "p_1", nom: "Cœur" },
      { id: "p_2", nom: "Étages" },
    ];
    for (const e of original.equipements) e.page = ["PC-Accueil", "PC-Prof"].includes(e.nom) ? "p_2" : "p_1";
    original.ensembles = [{ id: "n_1", membres: ["d_rt"] }];
    const page2 = preparerMemoire(original, reglages({ page: "p_2", aRefaire: { cables: false, vlan: false, adresses: true } }));
    expect(page2.equipements.map((e) => e.nom)).toEqual(["PC-Accueil", "PC-Prof"]);
    expect(page2.liens).toEqual([]);
    expect(page2.ensembles).toBeUndefined();
    const plateau = preparerMemoire(original, reglages({ depart: "plateau" }));
    expect([plateau.equipements, plateau.liens, plateau.groupes, plateau.annotations]).toEqual([[], [], [], []]);
    expect(plateau.vlans).toHaveLength(4);
  });

  it("demande au moins une chose à refaire, sauf avec le plateau seul", () => {
    expect(reglagesValides({ depart: "equipements", aRefaire: { cables: false, vlan: false, adresses: false } })).toBe(false);
    expect(reglagesValides({ depart: "plateau", aRefaire: { cables: false, vlan: false, adresses: false } })).toBe(true);
    expect(reglagesValides({ depart: "equipements", aRefaire: { cables: false, vlan: false, adresses: true } })).toBe(true);
  });
});

describe("comparer", () => {
  it("ne trouve rien à redire au modèle lui-même", () => {
    const c = comparer(lycee(), lycee(), reglages(), { ports: true });
    expect(c.ecarts).toEqual([]);
    expect(c.justes).toBe(c.total);
    expect(c.total).toBeGreaterThan(10);
    expect(issueProposee(c)).toBe("valider");
  });

  it("dit les câbles manquants, avec leurs ports et ce qu'ils portent", () => {
    const copie = lycee();
    copie.liens = copie.liens.filter((l) => !["l_e2", "l_wifi"].includes(l.id));
    const c = comparer(lycee(), copie, reglages(), { ports: false });
    expect(c.ecarts.map((e) => [e.texte, e.detail, e.ton, e.objet])).toEqual([
      ["Câble manquant : Cœur 1/0/2 ↔ SW-Étage2 1/25", "fibre, trunk", "manquant", "l_e2"],
      ["Câble manquant : SW-Étage1 1/8 ↔ Wi-Fi Hall eth0", "cuivre, trunk", "manquant", "l_wifi"],
    ]);
    expect(issueProposee(c)).toBe("valider-quand-meme");
  });

  it("compte les câbles d'une paire : un agrégat incomplet, des câbles en trop", () => {
    const modele = lycee();
    const coeur = equipement(modele, "Cœur");
    const sw1 = equipement(modele, "SW-Étage1");
    coeur.interfaces.push({ id: "i_c3", nom: "1/0/3", genre: "fibre", nature: "physique", admin: "actif", macs: [], adresses: [] });
    sw1.interfaces.push({ id: "i_s1v", nom: "1/26", genre: "fibre", nature: "physique", admin: "actif", macs: [], adresses: [] });
    modele.liens.push({ ...structuredClone(lien(modele, "l_e1")), id: "l_e1b", a: { equipement: coeur.id, interface: "i_c3" }, b: { equipement: sw1.id, interface: "i_s1v" } });
    modele.agregats = [{ id: "a_1", equipement: coeur.id, nom: "Trk1", mode: "lacp", membres: ["i_c1", "i_c3"] }];
    const copie = structuredClone(modele);
    copie.liens = copie.liens.filter((l) => l.id !== "l_e1b");
    expect(textes(modele, copie)).toContain("Agrégat Cœur ↔ SW-Étage1 : 1 câble posé, 2 attendus");
    const sansAgregat = structuredClone(modele);
    sansAgregat.agregats = [];
    const copie2 = structuredClone(sansAgregat);
    copie2.liens = copie2.liens.filter((l) => l.id !== "l_e1b");
    expect(textes(sansAgregat, copie2)).toContain("Câbles Cœur ↔ SW-Étage1 : 1 câble posé, 2 attendus");
    const enTrop = lycee();
    enTrop.liens.push({ ...structuredClone(lien(enTrop, "l_pc2")), id: "l_x" });
    expect(textes(lycee(), enTrop)).toContain("Câbles SW-Étage2 ↔ PC-Prof : 2 posés, 1 attendu");
    const ailleurs = lycee();
    ailleurs.liens.push({ ...structuredClone(lien(ailleurs, "l_pc2")), id: "l_y", a: { equipement: "d_pc1", interface: "i_p1" } });
    const c = comparer(lycee(), ailleurs, reglages(), { ports: false });
    expect(c.ecarts.find((e) => e.texte === "Câble en trop : PC-Accueil ↔ PC-Prof")?.objet).toBe("d_pc1");
  });

  it("regarde les ports quand ils se choisissent", () => {
    const copie = lycee();
    const l = lien(copie, "l_e2");
    l.a.interface = "i_c1";
    expect(textes(lycee(), copie, reglages(), false)).toEqual([]);
    expect(textes(lycee(), copie, reglages(), true)).toEqual(["Câble Cœur ↔ SW-Étage2 : ports 1/0/1 ↔ 1/25 posés, 1/0/2 ↔ 1/25 attendus"]);
    // Un câble tiré dans l'autre sens est le même câble.
    const retourne = lycee();
    const r = lien(retourne, "l_pc1");
    [r.a, r.b] = [r.b, r.a];
    expect(textes(lycee(), retourne, reglages(), true)).toEqual([]);
  });

  it("dit les écarts de VLAN, d'accès et de trunk", () => {
    const copie = lycee();
    const pc = equipement(copie, "PC-Accueil").interfaces[0];
    const s13 = equipement(copie, "SW-Étage1").interfaces[1];
    if (pc?.vlan) pc.vlan.acces = 10;
    if (s13?.vlan) s13.vlan.acces = 10;
    for (const i of [equipement(copie, "Cœur").interfaces[2], equipement(copie, "SW-Étage2").interfaces[0]]) {
      if (i) i.vlan = { mode: "trunk", natif: 1, tagues: "10,20" };
    }
    const wifi = equipement(copie, "Wi-Fi Hall").interfaces[0];
    const s18 = equipement(copie, "SW-Étage1").interfaces[2];
    if (wifi && s18) {
      wifi.vlan = { mode: "acces", acces: 99 };
      s18.vlan = { mode: "acces", acces: 99 };
    }
    for (const i of equipement(copie, "PC-Prof").interfaces) delete i.vlan;
    for (const i of equipement(copie, "SW-Étage2").interfaces) if (i.vlan?.mode === "acces") delete i.vlan;
    expect(textes(lycee(), copie)).toEqual([
      "Trunk Cœur ↔ SW-Étage2 : natif 1 posé, 99 attendu ; VLAN 10,20 posés, 10,20,30 attendus",
      "PC-Accueil : VLAN 10 posé, 20 attendu",
      "Câble SW-Étage1 ↔ Wi-Fi Hall : accès posé, trunk attendu",
      "PC-Prof : VLAN absent, 30 attendu",
    ]);
  });

  it("dit un trunk posé là où il fallait un accès, ou rien", () => {
    const modele = lycee();
    for (const i of equipement(modele, "PC-Prof").interfaces) delete i.vlan;
    for (const i of equipement(modele, "SW-Étage2").interfaces) if (i.vlan?.mode === "acces") delete i.vlan;
    const copie = structuredClone(modele);
    const p2 = equipement(copie, "PC-Prof").interfaces[0];
    const s27 = equipement(copie, "SW-Étage2").interfaces[1];
    if (p2 && s27) {
      p2.vlan = { mode: "trunk", tagues: "30" };
      s27.vlan = { mode: "trunk", tagues: "30" };
    }
    expect(textes(modele, copie)).toEqual(["Câble SW-Étage2 ↔ PC-Prof : trunk posé, sans VLAN attendu"]);
    if (p2 && s27) {
      p2.vlan = { mode: "acces", acces: 30 };
      s27.vlan = { mode: "acces", acces: 30 };
    }
    expect(textes(modele, copie)).toEqual(["PC-Prof : VLAN 30 posé, aucun attendu"]);
    // Un trunk vide d'un côté, et sans rien de l'autre.
    const vide = structuredClone(modele);
    const s2 = equipement(vide, "SW-Étage2").interfaces[0];
    const c2 = equipement(vide, "Cœur").interfaces[2];
    if (s2 && c2) {
      s2.vlan = { mode: "trunk" };
      c2.vlan = { mode: "trunk" };
    }
    expect(textes(modele, vide)).toEqual(["Trunk Cœur ↔ SW-Étage2 : natif absent posé, 99 attendu ; VLAN aucun posés, 10,20,30 attendus"]);
    const sansRien = structuredClone(modele);
    for (const i of [equipement(sansRien, "SW-Étage2").interfaces[0], equipement(sansRien, "Cœur").interfaces[2]]) if (i) delete i.vlan;
    expect(textes(modele, sansRien)).toEqual(["Câble Cœur ↔ SW-Étage2 : sans VLAN posé, trunk attendu"]);
    // Le modèle sans VLAN, la copie en trunk sur un câble entre deux switchs.
    expect(textes(sansRien, modele)).toEqual(["Câble Cœur ↔ SW-Étage2 : trunk posé, sans VLAN attendu"]);
    // Un accès entre deux équipements du réseau : le câble est nommé.
    const reseau = lycee();
    const rt = equipement(reseau, "R-Lycée").interfaces[0];
    const c24 = equipement(reseau, "Cœur").interfaces[0];
    if (rt?.vlan && c24?.vlan) {
      rt.vlan.acces = 98;
      c24.vlan.acces = 98;
    }
    expect(textes(lycee(), reseau)).toEqual(["R-Lycée ↔ Cœur : VLAN 98 posé, 99 attendu"]);
  });

  it("dit les écarts d'adresse : masque, adresse, absente, en trop", () => {
    const copie = lycee();
    equipement(copie, "SW-Étage2").gestion = { adresse: "10.0.99.12/16" };
    equipement(copie, "SW-Étage1").gestion = { adresse: "10.0.99.13/24" };
    delete equipement(copie, "Wi-Fi Hall").gestion;
    equipement(copie, "PC-Prof").interfaces[0]?.adresses.splice(0);
    equipement(copie, "PC-Prof").gestion = { adresse: "10.0.30.21" };
    const c = comparer(lycee(), copie, reglages(), { ports: false });
    expect(c.ecarts.map((e) => e.texte)).toEqual([
      "SW-Étage1 : 10.0.99.13/24 posée, 10.0.99.11/24 attendue",
      "SW-Étage2 : masque /16 posé, /24 attendu",
      "Wi-Fi Hall : adresse absente, 10.0.99.41/24 attendue",
      "PC-Prof : masque absent posé, /24 attendu",
    ]);
    expect(issueProposee(c)).toBe("oublie");
    const modele = lycee();
    delete equipement(modele, "Wi-Fi Hall").gestion;
    const posee = lycee();
    expect(textes(modele, posee)).toEqual(["Wi-Fi Hall : adresse 10.0.99.41/24 posée, aucune attendue"]);
    // Sans masque au modèle, l'adresse seule compte.
    equipement(modele, "Cœur").gestion = { adresse: "10.0.99.1" };
    expect(textes(modele, posee).filter((t) => t.startsWith("Cœur"))).toEqual([]);
  });

  it("reconnaît les équipements posés sur le plateau par leur nom, sans casse ni accents", () => {
    const modele = lycee();
    const copie = structuredClone(modele);
    for (const e of copie.equipements) e.id = `${e.id}_neuf`;
    for (const l of copie.liens) {
      l.a.equipement = `${l.a.equipement}_neuf`;
      l.b.equipement = `${l.b.equipement}_neuf`;
    }
    equipement(copie, "Cœur").nom = " coeur ";
    equipement(copie, "SW-Étage1").nom = "sw-etage1";
    const c = comparer(modele, copie, reglages({ depart: "plateau" }), { ports: true });
    expect(c.ecarts).toEqual([]);
    expect(cleDuNom("Cœur  Étage")).toBe("coeur etage");
    expect(cleDuNom("Æther")).toBe("aether");
  });

  it("dit l'équipement manquant, en trop ou d'un autre type", () => {
    const modele = lycee();
    const copie = structuredClone(modele);
    copie.equipements = copie.equipements.filter((e) => e.nom !== "PC-Prof");
    copie.liens = copie.liens.filter((l) => l.id !== "l_pc2");
    equipement(copie, "SW-Étage2").type = "routeur";
    copie.equipements.push({ ...structuredClone(equipement(copie, "PC-Accueil")), id: "d_autre", nom: "Imprimante" });
    copie.liens.push({ ...structuredClone(lien(copie, "l_pc1")), id: "l_autre", b: { equipement: "d_autre", interface: "i_p1" } });
    const c = comparer(modele, copie, reglages({ depart: "plateau" }), { ports: false });
    expect(c.ecarts.slice(0, 3).map((e) => [e.texte, e.ton])).toEqual([
      ["SW-Étage2 : routeur posé, switch administrable attendu", "faux"],
      ["Équipement manquant : PC-Prof", "manquant"],
      ["Équipement en trop : Imprimante", "faux"],
    ]);
    // Les équipements à leur place : un équipement retiré manque, les autres ne se comptent pas.
    const retire = structuredClone(modele);
    retire.equipements = retire.equipements.filter((e) => e.nom !== "PC-Prof");
    retire.liens = retire.liens.filter((l) => l.id !== "l_pc2");
    expect(textes(modele, retire, reglages({ aRefaire: { cables: false, vlan: false, adresses: false } }))).toEqual(["Équipement manquant : PC-Prof"]);
  });

  it("ne regarde que ce qui était à refaire", () => {
    const copie = lycee();
    copie.liens = copie.liens.filter((l) => l.id !== "l_e2");
    equipement(copie, "SW-Étage2").gestion = { adresse: "10.0.99.12/16" };
    expect(textes(lycee(), copie, reglages({ aRefaire: { cables: false, vlan: true, adresses: false } }))).toEqual([]);
    expect(textes(lycee(), copie, reglages({ aRefaire: { cables: false, vlan: false, adresses: true } }))).toEqual(["SW-Étage2 : masque /16 posé, /24 attendu"]);
  });

  it("propose « J'avais oublié » à partir du seuil, et le dit en mots", () => {
    const ecart = { genre: "cable" as const, ton: "faux" as const, texte: "x" };
    expect(issueProposee({ ecarts: Array(SEUIL_OUBLI - 1).fill(ecart) })).toBe("valider-quand-meme");
    expect(issueProposee({ ecarts: Array(SEUIL_OUBLI).fill(ecart) })).toBe("oublie");
    expect(NOMS_ISSUE.oublie).toBe("J'avais oublié");
    expect([texteDesEcarts(0), texteDesEcarts(1), texteDesEcarts(5)]).toEqual(["Aucun écart", "1 écart", "5 écarts"]);
    expect([texteDesJustes({ justes: 14, total: 19 }), texteDesJustes({ justes: 1, total: 2 })]).toEqual(["14 justes sur 19", "1 juste sur 2"]);
    expect([texteDuTemps(0, 30_000), texteDuTemps(0, 11 * 60_000 + 5), texteDuTemps(10, 0)]).toEqual(["moins d'une minute", "11 min", "moins d'une minute"]);
  });

  it("montre chaque objet touché une fois, ce qui manque l'emportant", () => {
    const ecarts = [
      { genre: "cable" as const, ton: "faux" as const, texte: "a", objet: "l_1" },
      { genre: "vlan" as const, ton: "manquant" as const, texte: "b", objet: "l_1" },
      { genre: "adresse" as const, ton: "faux" as const, texte: "c", objet: "d_1" },
      { genre: "cable" as const, ton: "faux" as const, texte: "d" },
      { genre: "cable" as const, ton: "faux" as const, texte: "e", objet: "l_1" },
    ];
    expect([...tonsDesEcarts(ecarts)]).toEqual([
      ["l_1", "manquant"],
      ["d_1", "faux"],
    ]);
    expect(reperesDesEcarts(ecarts)).toEqual([
      { objet: "l_1", numero: 1, titre: "1 : a\n2 : b\n5 : e" },
      { objet: "d_1", numero: 3, titre: "3 : c" },
    ]);
  });
});
