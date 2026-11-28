import { describe, expect, it } from "vitest";
import { diagnostiquer, listeDesVlans, vlansDeLaListe, vlansManquantsDuTrunk } from "./diagnostic";
import { GABARITS } from "./gabarits";
import { LYCEE, lycee } from "./lycee.exemple";
import type { Schema } from "./modele";
import {
  corriger,
  definitionPanne,
  nomDeLObjet,
  nombreVoulu,
  PANNES,
  preparerExercice,
  texteDeLaLigne,
  type Tirage,
} from "./pannes";

/** Un tirage réglé : la même suite à chaque essai. */
function tirage(graine: number): Tirage {
  let x = graine;
  return () => {
    x = (x * 1103515245 + 12345) % 2147483648;
    return x / 2147483648;
  };
}

const avertissements = (schema: Schema) => diagnostiquer(schema).filter((c) => c.niveau === "avertissement");
const equipement = (schema: Schema, nom: string) => {
  const e = schema.equipements.find((x) => x.nom === nom);
  if (!e) throw new Error(nom);
  return e;
};

describe("diagnostic : ce qu'il sait depuis 34B", () => {
  it("ne dit rien du lycée ni des modèles de topologie", () => {
    expect(avertissements(lycee())).toEqual([]);
    for (const g of GABARITS) {
      const contenu = g.construire();
      const schema = { ...lycee(), equipements: contenu.equipements, liens: contenu.liens, agregats: contenu.agregats ?? [] } as Schema;
      expect(avertissements(schema).filter((c) => ["vlan-trunk", "masque", "passerelle"].includes(c.genre))).toEqual([]);
    }
  });

  it("lit et écrit une liste de VLAN", () => {
    expect([...vlansDeLaListe("10, 20,30-33;x")]).toEqual([10, 20, 30, 31, 32, 33]);
    expect(vlansDeLaListe(undefined).size).toBe(0);
    expect(listeDesVlans([30, 10, 31, 32, 20, 21])).toBe("10,20,21,30-32");
    expect(listeDesVlans([])).toBe("");
  });

  it("voit un VLAN absent d'un trunk, dont les deux côtés se servent", () => {
    const schema = lycee();
    for (const i of [equipement(schema, "Cœur").interfaces[1], equipement(schema, "SW-Étage1").interfaces[0]]) {
      if (i?.vlan) i.vlan.tagues = "10,30";
    }
    const lien = schema.liens.find((l) => l.id === "l_e1");
    if (!lien) throw new Error("lien");
    expect(vlansManquantsDuTrunk(schema, lien)).toEqual([20]);
    const constats = avertissements(schema);
    expect(constats.map((c) => c.genre)).toEqual(["vlan-trunk"]);
    expect(constats[0]?.message).toBe("Lien « 1/0/1 ↔ 1/25 » : le VLAN 20 sert des deux côtés, mais n'est pas dans le trunk.");
    expect(constats[0]?.objets).toEqual(["l_e1", "d_coeur", "d_sw1"]);

    // Deux à la fois ; et un autre câble entre les mêmes équipements qui les porte les fait oublier.
    for (const i of [equipement(schema, "Cœur").interfaces[1], equipement(schema, "SW-Étage1").interfaces[0]]) {
      if (i?.vlan) i.vlan = { mode: "trunk", natif: 10, tagues: "30" };
    }
    expect(avertissements(schema)[0]?.message).toContain("les VLAN 20, 99 servent des deux côtés, mais ne sont pas dans le trunk.");
    const coeur = equipement(schema, "Cœur");
    const sw1 = equipement(schema, "SW-Étage1");
    coeur.interfaces.push({ id: "i_c9", nom: "1/0/9", genre: "cuivre", nature: "physique", admin: "actif", macs: [], adresses: [], vlan: { mode: "trunk", tagues: "20,99" } });
    sw1.interfaces.push({ id: "i_s9", nom: "1/26", genre: "cuivre", nature: "physique", admin: "actif", macs: [], adresses: [], vlan: { mode: "trunk", tagues: "20,99" } });
    schema.liens.push({ id: "l_bis", a: { equipement: "d_sw1", interface: "i_s9" }, b: { equipement: "d_coeur", interface: "i_c9" }, support: "cuivre", statut: "actif", points: [] });
    expect(vlansManquantsDuTrunk(schema, lien)).toEqual([]);
    // Un câble qui n'est pas un trunk ne manque de rien.
    expect(vlansManquantsDuTrunk(schema, schema.liens.find((l) => l.id === "l_pc1") as never)).toEqual([]);
  });

  it("voit un masque faux, d'après la passerelle ou d'après les voisins", () => {
    const schema = lycee();
    const prof = equipement(schema, "PC-Prof");
    const adresse = prof.interfaces[0]?.adresses[0];
    if (!adresse) throw new Error("adresse");
    adresse.prefixe = 16;
    expect(avertissements(schema).map((c) => c.message)).toEqual([
      "« PC-Prof » : masque /16 différent de celui de son réseau 10.0.30.0/24.",
    ]);
    // Sans passerelle : la plupart des adresses du même réseau ont un /24.
    adresse.prefixe = 24;
    const sw2 = equipement(schema, "SW-Étage2");
    sw2.gestion = { adresse: "10.0.99.12/25" };
    delete sw2.passerelle;
    expect(avertissements(schema).map((c) => [c.genre, c.message])).toEqual([
      ["masque", "« SW-Étage2 » : masque /25 différent de celui de son réseau 10.0.99.0/24."],
    ]);
    // Une adresse de point à point ne se compare pas.
    sw2.gestion = { adresse: "10.0.99.12/31" };
    expect(avertissements(schema)).toEqual([]);
  });

  it("voit une passerelle hors du réseau, avec la phrase de la planche", () => {
    const schema = lycee();
    equipement(schema, "PC-Prof").passerelle = "10.0.20.254";
    expect(avertissements(schema).map((c) => [c.genre, c.message, c.objets])).toEqual([
      ["passerelle", "« PC-Prof » : passerelle 10.0.20.254 hors de son réseau 10.0.30.0/24.", ["d_pc2"]],
    ]);
  });
});

describe("Trouver la panne (34B)", () => {
  it("pose deux fautes par défaut, sur une copie : l'original ne change pas", () => {
    const original = lycee();
    const avant = JSON.stringify(original);
    const exercice = preparerExercice(original, { page: "", nombre: 2, genres: PANNES.map((p) => p.valeur) }, tirage(7));
    expect(JSON.stringify(original)).toBe(avant);
    expect(exercice.pannes).toHaveLength(2);
    expect(exercice.deja).toEqual([]);
    const constats = avertissements(exercice.schema);
    expect(constats).toHaveLength(2);
    for (const panne of exercice.pannes) {
      const sien = constats.find((c) => c.message === panne.message);
      expect(sien?.genre).toBe(definitionPanne(panne.genre).constat);
      expect(sien?.objets).toContain(panne.objets[0]);
    }
    expect(new Set(exercice.pannes.flatMap((p) => p.objets)).size).toBe(exercice.pannes.flatMap((p) => p.objets).length);
  });

  it("sait poser chacune des six fautes", () => {
    for (const p of PANNES) {
      let posee = false;
      for (let graine = 1; graine < 40 && !posee; graine++) {
        const exercice = preparerExercice(lycee(), { page: "", nombre: 1, genres: [p.valeur] }, tirage(graine));
        posee = exercice.pannes.length === 1 && exercice.pannes[0]?.genre === p.valeur;
        if (posee) expect(avertissements(exercice.schema).map((c) => c.genre)).toEqual([p.constat]);
      }
      expect(posee, p.valeur).toBe(true);
    }
  });

  it("trois fautes au plus, au hasard entre une et trois", () => {
    expect(nombreVoulu(3, Math.random)).toBe(3);
    expect(nombreVoulu("hasard", () => 0)).toBe(1);
    expect(nombreVoulu("hasard", () => 0.99)).toBe(3);
    const trois = preparerExercice(lycee(), { page: "", nombre: 3, genres: [] }, tirage(3));
    expect(trois.pannes).toHaveLength(3);
    expect(avertissements(trois.schema)).toHaveLength(3);
  });

  it("ne pose rien là où rien ne se pose, et ne touche pas à ce que le diagnostic disait déjà", () => {
    const vide = JSON.parse(LYCEE) as Schema;
    vide.liens = [];
    vide.equipements = vide.equipements.filter((e) => e.nom === "Cœur");
    expect(preparerExercice(lireSeul(vide), { page: "", nombre: 3, genres: ["port-coupe", "vlan-natif"] }, tirage(1)).pannes).toEqual([]);

    const signale = lycee();
    const port = equipement(signale, "SW-Étage2").interfaces[1];
    if (port) port.admin = "desactive";
    const exercice = preparerExercice(signale, { page: "", nombre: 1, genres: ["port-coupe"] }, tirage(5));
    expect(exercice.deja.map((c) => c.genre)).toEqual(["interface-desactivee"]);
    expect(exercice.pannes[0]?.objets).not.toContain("l_pc2");
  });

  it("corrige : trouvée, le bon objet mais pas la bonne faute, manquée, et désignée en trop", () => {
    const exercice = preparerExercice(lycee(), { page: "", nombre: 3, genres: [] }, tirage(11));
    const [une, deux, trois] = exercice.pannes;
    if (!une || !deux || !trois) throw new Error("trois fautes");
    const autre = PANNES.find((p) => p.cible === definitionPanne(deux.genre).cible && p.valeur !== deux.genre);
    if (!autre) throw new Error("autre faute");
    const libre = exercice.schema.equipements.find((e) => !exercice.pannes.some((p) => p.objets.includes(e.id)));
    if (!libre) throw new Error("équipement libre");
    const correction = corriger(exercice, [
      { objet: une.objets[0] as string, genre: une.genre },
      { objet: deux.objets[0] as string, genre: autre.valeur },
      { objet: libre.id, genre: "masque" },
    ]);
    expect(correction.trouvees).toBe(1);
    expect(correction.lignes.map((l) => texteDeLaLigne(exercice.schema, l))).toEqual([
      "Trouvée.",
      `Manquée : vous aviez désigné « ${autre.nom} » sur ${nomDeLObjet(exercice.schema, deux.objets[0] as string)}. ${definitionPanne(deux.genre).cible === "lien" ? "Le bon lien" : "Le bon équipement"}, pas la bonne faute.`,
      "Manquée.",
    ]);
    expect(correction.enTrop).toEqual([{ designation: { objet: libre.id, genre: "masque" } }]);
  });

  it("dit ce que l'original disait déjà d'un objet désigné en trop", () => {
    const signale = lycee();
    const port = equipement(signale, "SW-Étage2").interfaces[1];
    if (port) port.admin = "desactive";
    const exercice = preparerExercice(signale, { page: "", nombre: 1, genres: ["masque"] }, tirage(2));
    const correction = corriger(exercice, [{ objet: "l_pc2", genre: "port-coupe" }]);
    expect(correction.enTrop[0]?.deja).toBe("Lien « 1/7 ↔ eth0 » : l'interface « 1/7 » est désactivée.");
  });

  it("nomme les objets", () => {
    const schema = lycee();
    expect(nomDeLObjet(schema, "d_pc2")).toBe("PC-Prof");
    expect(nomDeLObjet(schema, "l_e2")).toBe("le lien Cœur ↔ SW-Étage2");
    expect(nomDeLObjet(schema, "x")).toBe("?");
  });
});

function lireSeul(schema: Schema): Schema {
  return lycee().equipements.length ? { ...lycee(), equipements: lycee().equipements.filter((e) => schema.equipements.some((x) => x.id === e.id)), liens: [] } : schema;
}
