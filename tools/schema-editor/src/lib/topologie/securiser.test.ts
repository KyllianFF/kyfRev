import { describe, expect, it } from "vitest";
import { diagnostiquer } from "./diagnostic";
import { ecrireSchema } from "./format";
import { type Equipement, type Schema, schemaVide } from "./modele";
import { ajouterInterface, connecter, creerEquipement, interfaceIndisponible, relier } from "./operations";
import { ajoutsChoisis, ajoutsDeLAssistant, ajoutsParRegles, apercuDe, appliquerAjouts, coeurDe, copieSecurisee, type GenreAjout, NIVEAUX, nomDuNiveau } from "./securiser";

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
    // Ce qui se met en coupure d'abord : la prévention, puis la paire. Avec la prévention en coupure, pas de second lien
    // du pare-feu au cœur : il la contournerait.
    expect(genres(schema, "renforce")).toEqual(["pare-feu", "ips", "pare-feu-ha", "vlan-invites", "vlan-gestion", "dmz", "bastion", "wan-double", "coeur-double"]);
    expect(ajoutsParRegles(schema, "standard")[0]).toEqual({
      cle: "pare-feu",
      libre: false,
      genre: "pare-feu",
      titre: "Un pare-feu en tête",
      raison: "Tout ce qui entre et sort passe par un seul point, où il est filtré.",
      pourquoi: { risque: expect.stringContaining("filtré"), spof: expect.stringContaining("Haute Dispo"), reseau: expect.stringContaining("routage") },
    });
    // Ce qui est ignoré ne se propose plus, ni ce qui en dépend.
    expect(ajoutsParRegles(schema, "standard", ["pare-feu"]).map((a) => a.genre)).toEqual(["vlan-invites", "vlan-gestion", "ids"]);
    expect(ecrireSchema(schema)).toBe(avant);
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
    const trois = ajoutsChoisis(schema, ["pare-feu", "vlan-invites", "vlan-gestion"]);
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
    for (const voisin of ["R1", "IPS", "SW-DMZ", "Bastion"]) expect(relies(copie, "FW-2", voisin)).toBe(1);
    // Rien ne contourne la prévention : ni l'un ni l'autre pare-feu ne va droit au cœur.
    expect([relies(copie, "FW", "CŒUR"), relies(copie, "FW-2", "CŒUR")]).toEqual([0, 0]);
    // Le second accès, par un autre opérateur, arrive sur le même routeur.
    expect(nomme(copie, "Second accès WAN")).toMatchObject({ type: "internet", statut: "prevu", role: "Second opérateur", position: { x: 560, y: 0 } });
    expect(relies(copie, "Second accès WAN", "R1")).toBe(1);
    for (const voisin of ["SW1", "SW2", "CŒUR", "IPS"]) expect(relies(copie, "CŒUR-2", voisin)).toBe(1);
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
    expect(genres(sansCoeur, "renforce")).toEqual(["pare-feu", "pare-feu-ha", "vlan-invites", "vlan-gestion", "dmz", "bastion"]);
    const agence = copieSecurisee(sansCoeur, "renforce", ajoutsParRegles(sansCoeur, "renforce")).schema;
    expect([relies(agence, "R1", "FW"), relies(agence, "FW", "SRV"), relies(agence, "FW-2", "SRV")]).toEqual([1, 1, 1]);

    // Un routeur seul : le pare-feu se pose au-dessus de lui.
    const seul = schemaVide();
    equipement(seul, "routeur", "R1", 0, 0);
    expect(relies(copieSecurisee(seul, "standard", ajoutsParRegles(seul, "standard")).schema, "FW", "R1")).toBe(1);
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
    schema.annotations.push({ id: "n1", texte: "Accès", position: { x: 100, y: 480 } });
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
    const apercu = apercuDe(schema, ajoutsChoisis(schema, ["pare-feu"]));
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
    const copie = apercuDe(schema, ajoutsChoisis(schema, ["pare-feu"])).schema;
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
    appliquerAjouts(schema, suite.cartes.map((c) => c.genre as GenreAjout));
    expect(ajoutsParRegles(schema, "standard")).toEqual([]);
    expect(diagnostiquer(schema).filter((c) => c.niveau === "erreur")).toEqual([]);
  });
});

describe("l'intention de l'assistant (55A)", () => {
  it("garde ce qui se lit contre le schéma, reconnaît les douze ajouts, et marque le reste « libre »", () => {
    const { schema } = site();
    const avant = ecrireSchema(schema);
    const { ajouts, nonRetenus } = ajoutsDeLAssistant(schema, [
      { op: "inserer", type: "pare-feu", nom: "FW-1", entre: ["R1", "cœur"], raison: "  R1 est seul face à Internet.  " },
      { op: "doubler", quoi: "FW-1", mode: "actif-passif" },
      { op: "zone", nom: "DMZ", derriere: "FW-1", membres: [{ type: "switch", nom: "SW-DMZ" }] },
      { op: "ajouter", type: "serveur", nom: "Journal", role: "Collecte des journaux", relie_a: ["SW-DMZ"] },
      { op: "vlan", nom: "Caméras", usage: "Vidéoprotection" },
      { op: "vlan", nom: "Invités" },
      { op: "relier", entre: ["SW1", "SW2"] },
      { op: "doubler", quoi: "lien", entre: ["Internet", "R1"] },
    ]);
    expect(ecrireSchema(schema)).toBe(avant);
    expect(nonRetenus).toEqual([]);
    expect(ajouts.map((a) => [a.cle, a.libre])).toEqual([
      ["pare-feu", false],
      ["pare-feu-ha", false],
      ["dmz", false],
      ["libre:ajouter:journal", true],
      ["libre:vlan:caméras", true],
      ["vlan-invites", false],
      ["libre:relier:sw1+sw2", true],
      ["wan-double", false],
    ]);
    // Un des douze garde son titre et son « pourquoi » ; la raison est celle de l'assistant, sinon celle de l'application.
    expect(ajouts[0]).toMatchObject({ titre: "Un pare-feu en tête", raison: "R1 est seul face à Internet.", pourquoi: { spof: expect.stringContaining("Haute Dispo") } });
    expect(ajouts[1]?.raison).toBe("Le second reprend si le premier tombe : la sortie ne dépend plus d'un seul boîtier.");
    expect(ajouts[3]).toMatchObject({ titre: "« Journal » (serveur physique)", raison: "", pourquoi: null });
    expect([ajouts[4]?.titre, ajouts[6]?.titre]).toEqual(["Un VLAN « Caméras »", "Un câble entre « SW1 » et « SW2 »"]);

    const { schema: copie } = copieSecurisee(schema, "renforce", ajouts);
    // Rien ne contourne le pare-feu ; la paire a les mêmes voisins ; la zone se relie aux deux.
    expect([relies(copie, "R1", "FW-1"), relies(copie, "FW-1", "CŒUR"), relies(copie, "R1", "CŒUR"), relies(copie, "FW-1-2", "CŒUR")]).toEqual([1, 1, 0, 1]);
    expect([relies(copie, "FW-1", "SW-DMZ"), relies(copie, "FW-1-2", "SW-DMZ"), relies(copie, "SW-DMZ", "Journal"), relies(copie, "SW1", "SW2")]).toEqual([1, 1, 1, 1]);
    expect(copie.relations.map((r) => [r.genre, r.nom])).toEqual([["haute-disponibilite", "actif-passif"]]);
    // Le serveur relié à un équipement de la zone y entre, et la zone grandit vers le haut.
    const dmz = copie.groupes.find((g) => g.nom === "DMZ (prévue)");
    expect(dmz?.membres).toEqual([nomme(copie, "SW-DMZ").id, nomme(copie, "Journal").id]);
    expect(dmz?.taille.hauteur).toBe(270);
    expect(nomme(copie, "Journal").position).toEqual({ x: nomme(copie, "SW-DMZ").position.x, y: nomme(copie, "SW-DMZ").position.y - 100 });
    expect(copie.vlans.map((v) => [v.numero, v.nom, v.description])).toEqual([[100, "Caméras (prévu)", "Vidéoprotection"], [90, "Invités (prévu)", undefined]]);
    expect(nomme(copie, "Second accès WAN")).toMatchObject({ type: "internet", position: { x: 560, y: 0 } });
    expect(copie.equipements.filter((e) => e.statut === "prevu")).toHaveLength(5);
    expect(diagnostiquer(copie).filter((c) => c.niveau === "erreur")).toEqual([]);
  });

  it("refuse en disant pourquoi : nom inconnu ou double, type hors catalogue, doublon, rien à relier", () => {
    const { schema } = site();
    equipement(schema, "pc", "PC1", 600, 750);
    const proposees = [
      { op: "inserer", type: "pare-feu", nom: "FW-1", entre: ["R1", "SW-9"] },
      { op: "ajouter", type: "pot-de-miel", nom: "Leurre", relie_a: ["CŒUR"] },
      { op: "ajouter", type: "serveur", nom: "SRV", relie_a: ["PC1"] },
      { op: "ajouter", type: "serveur", nom: "CŒUR", relie_a: ["SW1"] },
      { op: "ajouter", type: "serveur", nom: "Seul" },
      { op: "ajouter", type: "serveur", relie_a: ["SW1"] },
      { op: "inserer", type: "switch", nom: "SW-X", entre: ["SW1", "SW2"] },
      { op: "inserer", type: "switch", nom: "SW-Y", entre: ["SW1"] },
      { op: "relier", entre: ["SW1", "SW1"] },
      { op: "zone", nom: "DMZ", derriere: "CŒUR", membres: [{ type: "switch", nom: "SW-DMZ" }] },
      { op: "téléporter", nom: "X" },
      { op: "vlan", nom: "" },
    ];
    const { ajouts, nonRetenus } = ajoutsDeLAssistant(schema, [...proposees, { op: "vlan", nom: "Treizième" }]);
    expect(ajouts).toEqual([]);
    expect(nonRetenus).toEqual([
      { titre: "« FW-1 » (pare-feu), en coupure", raison: "« SW-9 » n'est pas sur le schéma." },
      { titre: "« Leurre »", raison: "Le type « pot-de-miel » n'est pas au catalogue." },
      { titre: "« SRV » (serveur physique)", raison: "Plusieurs équipements s'appellent « PC1 »." },
      { titre: "« CŒUR » (serveur physique)", raison: "« CŒUR » existe déjà." },
      { titre: "« Seul » (serveur physique)", raison: "Il n'est relié à rien." },
      { titre: "« ? » (serveur physique)", raison: "Il lui manque un nom." },
      { titre: "« SW-X » (switch administrable), en coupure", raison: "« SW1 » et « SW2 » ne sont pas reliés." },
      { titre: "« SW-Y » (switch administrable), en coupure", raison: "Il faut dire entre quels deux équipements." },
      { titre: "Un câble entre « SW1 » et « SW1 »", raison: "Les deux bouts sont le même équipement." },
      { titre: "Une zone « DMZ »", raison: "Il lui faut d'abord un pare-feu." },
      { titre: "Opération « téléporter »", raison: "Cette opération n'existe pas : ajouter, insérer, doubler, zone, VLAN ou relier." },
      { titre: "Un VLAN « ? »", raison: "Il lui manque un nom." },
      { titre: "1 opération de plus", raison: "Au-delà de 12, elles ne sont pas lues." },
    ]);
  });

  it("refuse ce que le schéma a déjà, ce qui est proposé deux fois, et ignore les coordonnées", () => {
    const { schema } = site();
    schema.vlans.push({ id: "v1", numero: 20, nom: "Caméras", sousReseaux: [] });
    schema.groupes.push({ id: "g1", nom: "Salle serveurs", genre: "zone", membres: [], position: { x: 900, y: 900 }, taille: { largeur: 100, hauteur: 100 } });
    const avecPlace = { op: "inserer", type: "pare-feu", nom: "FW-1", entre: ["R1", "CŒUR"], position: { x: 9000, y: 9000 } };
    const { ajouts, nonRetenus } = ajoutsDeLAssistant(schema, [
      avecPlace,
      { op: "ajouter", type: "pare-feu", nom: "FW-3", relie_a: ["R1"] },
      { op: "vlan", nom: "Caméras" },
      { op: "zone", nom: "Salle serveurs", derriere: "FW-1", membres: [{ type: "serveur", nom: "SRV" }] },
      { op: "zone", nom: "Labo", derriere: "FW-1", membres: [] },
      { op: "zone", nom: "Labo", derriere: "FW-1", membres: [{ type: "serveur", nom: "A" }, { type: "serveur", nom: "a" }] },
      { op: "zone", nom: "", derriere: "FW-1", membres: [{ type: "serveur", nom: "A" }] },
      { op: "zone", nom: "Labo", derriere: "Nulle part", membres: [{ type: "serveur", nom: "A" }] },
      { op: "doubler", quoi: "SW1", nom: "SW2" },
      { op: "doubler", quoi: "Absent" },
      { op: "doubler", quoi: "lien", entre: ["SW1", "SW2"] },
      { op: "relier", entre: ["SW1", "Absent"] },
    ]);
    expect(ajouts.map((a) => a.cle)).toEqual(["pare-feu"]);
    expect(nonRetenus.map((n) => n.raison)).toEqual([
      "Le schéma l'a déjà.",
      "Le VLAN « Caméras » existe déjà.",
      "La zone « Salle serveurs » existe déjà.",
      "Une zone a besoin d'au moins un équipement.",
      "Deux de ses équipements portent le même nom.",
      "Il lui manque un nom.",
      "« Nulle part » n'est pas sur le schéma.",
      "« SW2 » existe déjà.",
      "« Absent » n'est pas sur le schéma.",
      "« SW1 » et « SW2 » ne sont pas reliés.",
      "« Absent » n'est pas sur le schéma.",
    ]);
    // La place demandée n'est pas lue : le pare-feu se pose entre R1 et le cœur.
    expect(nomme(apercuDe(schema, ajouts).schema, "FW-1").position).toEqual({ x: 400, y: 300 });
    // La même opération deux fois : la seconde est refusée, pas dessinée en double.
    const deuxFois = ajoutsDeLAssistant(schema, [{ op: "vlan", nom: "Labo" }, { op: "vlan", nom: "labo" }]);
    expect([deuxFois.ajouts.length, deuxFois.nonRetenus]).toEqual([1, [{ titre: "Un VLAN « labo »", raison: "Le VLAN « labo » existe déjà." }]]);
  });

  it("ne dessine pas ce qui est écarté, ni ce qui en dépendait", () => {
    const { schema } = site();
    const proposees = [
      { op: "inserer", type: "pare-feu", nom: "FW-1", entre: ["R1", "CŒUR"] },
      { op: "zone", nom: "DMZ", derriere: "FW-1", membres: [{ type: "switch", nom: "SW-DMZ" }] },
      { op: "ajouter", type: "serveur", nom: "Journal", relie_a: ["CŒUR"] },
    ];
    expect(ajoutsDeLAssistant(schema, proposees, ["pare-feu"]).ajouts.map((a) => a.cle)).toEqual(["libre:ajouter:journal"]);
    expect(ajoutsDeLAssistant(schema, proposees, ["libre:ajouter:journal"]).ajouts.map((a) => a.cle)).toEqual(["pare-feu", "dmz"]);
    // Écrire sur le schéma ce qui est gardé : les opérations de l'assistant, pas celles des règles.
    const gardes = ajoutsDeLAssistant(schema, proposees).ajouts;
    expect(appliquerAjouts(schema, gardes)).toEqual(["pare-feu", "dmz", "libre:ajouter:journal"]);
    expect(schema.equipements.filter((e) => e.statut === "prevu").map((e) => e.nom)).toEqual(["FW-1", "SW-DMZ", "Journal"]);
    expect(relies(schema, "CŒUR", "Journal")).toBe(1);
  });
});

describe("le placement (55B)", () => {
  const libres = (schema: Schema) => {
    const places = schema.equipements.map((e) => e.position);
    return places.every((p, i) => places.every((q, j) => i === j || Math.abs(p.x - q.x) >= 120 || Math.abs(p.y - q.y) >= 100));
  };

  it("ouvre un rang pour la prévention, recentre la paire de pare-feu, et dit ce qui a bougé", () => {
    const { schema, r1, coeur, sw1, sw2, pc } = site();
    const apercu = apercuDe(schema, ajoutsParRegles(schema, "renforce"));
    const copie = apercu.schema;
    const place = (nom: string) => nomme(copie, nom).position;
    // Le pare-feu tenait entre R1 et le cœur ; la prévention non : un rang s'ouvre, le cœur et l'accès descendent.
    expect(place("IPS")).toEqual({ x: 400, y: 460 });
    expect([place("FW"), place("FW-2")]).toEqual([{ x: 325, y: 300 }, { x: 475, y: 300 }]);
    expect([place("CŒUR"), place("CŒUR-2"), place("SW1").y, place("PC1").y]).toEqual([{ x: 400, y: 620 }, { x: 550, y: 620 }, 770, 920]);
    // La zone se pose à droite de la paire, le bastion à gauche ; rien n'est posé sur rien.
    expect(place("SW-DMZ")).toEqual({ x: 775, y: 300 });
    expect(place("Bastion").x).toBeLessThan(place("FW").x - 120);
    expect(libres(copie)).toBe(true);
    // Ce qui était là et a changé de place, avec sa place d'avant ; R1 n'a pas bougé.
    expect([...apercu.deplaces].sort()).toEqual([[coeur.id, { x: 400, y: 450 }], [pc.id, { x: 200, y: 750 }], [sw1.id, { x: 200, y: 600 }], [sw2.id, { x: 600, y: 600 }]].sort());
    expect(apercu.deplaces.has(r1.id)).toBe(false);
    expect(apercu.descendu).toBe(true);
  });

  it("écarte la colonne qui gêne une zone, pas le reste du plan", () => {
    const { schema, sw2 } = site();
    const fw = equipement(schema, "pare-feu", "FW", 400, 300);
    const baie = equipement(schema, "nas", "Baie", 700, 250);
    const lto = equipement(schema, "nas", "LTO", 700, 400);
    const loin = equipement(schema, "nas", "Archive", 700, 900);
    // Les deux côtés du pare-feu sont pris : la zone va à droite, et c'est la colonne de droite qui s'écarte.
    const gauche = equipement(schema, "nas", "Sauvegarde", 100, 300);
    connecter(schema, port(fw, 0), port(schema.equipements[2] as Equipement, 5));
    const avant = baie.position.x;
    const apercu = apercuDe(schema, ajoutsChoisis(schema, ["dmz"]));
    const x = (id: string) => apercu.schema.equipements.find((e) => e.id === id)?.position.x;
    // La baie et la bibliothèque, à l'aplomb l'une de l'autre, s'écartent ensemble ; ce qui est loin dessous reste.
    expect(x(baie.id)).toBeGreaterThan(avant);
    expect(x(lto.id)).toBe(x(baie.id));
    expect([x(loin.id), x(sw2.id), x(gauche.id)]).toEqual([700, 600, 100]);
    expect(libres(apercu.schema)).toBe(true);
    const dmz = apercu.schema.groupes.find((g) => g.nom === "DMZ (prévue)");
    expect((x(baie.id) as number) - ((dmz?.position.x ?? 0) + (dmz?.taille.largeur ?? 0))).toBeGreaterThanOrEqual(90);
    expect([...apercu.deplaces.keys()].sort()).toEqual([baie.id, lto.id].sort());
  });

  it("pose un double à côté de l'original sans le bouger, en écartant ce qui tenait la place", () => {
    const { schema, coeur } = site();
    const voisin = equipement(schema, "serveur", "SRV", 550, 450);
    const apercu = apercuDe(schema, ajoutsChoisis(schema, ["coeur-double"]));
    const place = (id: string) => apercu.schema.equipements.find((e) => e.id === id)?.position;
    expect(place(coeur.id)).toEqual({ x: 400, y: 450 });
    expect(nomme(apercu.schema, "CŒUR-2").position).toEqual({ x: 550, y: 450 });
    expect(place(voisin.id)).toEqual({ x: 700, y: 450 });
  });

  it("pose un ajout libre d'après son rôle : sur le rang de ses semblables, sinon un rang plus bas", () => {
    const { schema } = site();
    const { ajouts } = ajoutsDeLAssistant(schema, [
      { op: "ajouter", type: "switch", nom: "SW3", relie_a: ["CŒUR"] },
      { op: "ajouter", type: "serveur", nom: "SRV", relie_a: ["CŒUR"] },
      { op: "ajouter", type: "switch-coeur", nom: "CŒUR-B", relie_a: ["CŒUR"] },
    ]);
    const copie = apercuDe(schema, ajouts).schema;
    // Un switch d'accès : sur le rang de SW1 et SW2, à l'aplomb du cœur. Un serveur : même strate, la place d'à côté.
    expect(nomme(copie, "SW3").position).toEqual({ x: 400, y: 600 });
    expect(nomme(copie, "SRV").position.y).toBe(600);
    expect(nomme(copie, "CŒUR-B").position).toEqual({ x: 550, y: 450 });
    expect(libres(copie)).toBe(true);
  });

  it("pose le bastion à côté du pare-feu du côté voulu, avec ou sans la prévention en coupure (essai du 13/12)", () => {
    // Le Datacenter de l'essai : deux opérateurs, deux pare-feu en paire, deux cœurs, chaque pare-feu relié aux deux.
    const schema = schemaVide();
    const libre = (e: Equipement) => {
      const i = e.interfaces.find((x) => interfaceIndisponible(schema, { equipement: e.id, interface: x.id }) === null);
      return { equipement: e.id, interface: (i ?? ajouterInterface(schema, e.id)).id };
    };
    const relie = (a: Equipement, b: Equipement) => connecter(schema, libre(a), libre(b));
    const internet = equipement(schema, "internet", "Internet 1", 0, -620);
    const operateurs = [equipement(schema, "reseau-operateur", "OPER-A", -120, -430), equipement(schema, "reseau-operateur", "LOREMTEL", 120, -430)];
    const [fw1, fw2] = [equipement(schema, "pare-feu", "FW-1", -120, -230), equipement(schema, "pare-feu", "FW-2", 120, -230)];
    const coeurs = [equipement(schema, "switch-coeur", "Cœur", -120, -30), equipement(schema, "switch-coeur", "Cœur 2", 120, -30)];
    for (const op of operateurs) {
      relie(internet, op);
      for (const fw of [fw1, fw2]) relie(op, fw);
    }
    relie(fw1, fw2);
    relier(schema, { genre: "haute-disponibilite", de: fw1.id, vers: fw2.id });
    for (const fw of [fw1, fw2]) for (const c of coeurs) relie(fw, c);
    relie(coeurs[0] as Equipement, coeurs[1] as Equipement);
    for (const niveau of ["standard", "renforce"] as const) {
      const copie = apercuDe(schema, ajoutsParRegles(schema, niveau)).schema;
      // À gauche de FW-1, sur son rang : jamais en biais depuis FW-2, par-dessus son jumeau.
      expect(nomme(copie, "Bastion").position).toEqual({ x: fw1.position.x - 300, y: fw1.position.y });
    }
  });

  it("range toute la page seulement si on le demande", () => {
    const { schema, sw1 } = site();
    sw1.position = { x: 1500, y: 40 };
    const ajouts = ajoutsChoisis(schema, ["pare-feu"]);
    const laisse = apercuDe(schema, ajouts).schema.equipements.find((e) => e.id === sw1.id)?.position;
    expect(laisse).toEqual({ x: 1500, y: 40 });
    const range = apercuDe(schema, ajouts, { ranger: true });
    expect(range.schema.equipements.find((e) => e.id === sw1.id)?.position).not.toEqual({ x: 1500, y: 40 });
    expect(range.deplaces.get(sw1.id)).toEqual({ x: 1500, y: 40 });
    appliquerAjouts(schema, ajouts, { ranger: true });
    expect(sw1.position).not.toEqual({ x: 1500, y: 40 });
    expect(libres(schema)).toBe(true);
  });
});

describe("le placement sur un plan dessiné de côté, avec des zones (55B, retours d'essai)", () => {
  /** Câble deux équipements, sur leur premier port libre ou sur un port de plus. */
  const cable = (schema: Schema, a: Equipement, b: Equipement) => {
    const libre = (e: Equipement) => ({ equipement: e.id, interface: (e.interfaces.find((p) => interfaceIndisponible(schema, { equipement: e.id, interface: p.id }) === null) ?? ajouterInterface(schema, e.id)).id });
    return connecter(schema, libre(a), libre(b));
  };

  /** Deux baies côte à côte : le cœur et le pare-feu sur un même rang dans une zone, le secours et l'accès dans une autre. */
  function deCote() {
    const schema = schemaVide("Deux baies");
    const nuage = equipement(schema, "internet", "Opérateur", 700, 0);
    const cpe1 = equipement(schema, "routeur", "CPE 1", 300, 200);
    const cpe2 = equipement(schema, "routeur", "CPE 2", 1100, 200);
    const coeur = equipement(schema, "switch-coeur", "SWITCH-DE-LA-BAIE-A", 300, 450);
    const fw1 = equipement(schema, "pare-feu", "FW_Pilote1", 750, 450);
    const fw2 = equipement(schema, "pare-feu", "FW_Reserve", 1100, 450);
    const acces = equipement(schema, "switch", "SWITCH-DE-LA-BAIE-B", 1100, 650);
    cable(schema, nuage, cpe1);
    cable(schema, nuage, cpe2);
    cable(schema, cpe1, coeur);
    cable(schema, coeur, fw1);
    cable(schema, coeur, fw1);
    cable(schema, cpe2, fw2);
    cable(schema, fw2, acces);
    const bas = cable(schema, coeur, acces);
    bas.points = [{ x: 300, y: 700 }, { x: 1100, y: 700 }];
    relier(schema, { genre: "haute-disponibilite", de: fw1.id, vers: fw2.id });
    const zone = (nom: string, membres: Equipement[], x: number, y: number, largeur: number, hauteur: number) =>
      schema.groupes.push({ id: `g_${nom}`, nom, genre: "zone", membres: membres.map((m) => m.id), position: { x, y }, taille: { largeur, hauteur } });
    zone("Baie A", [coeur, fw1], 200, 380, 650, 160);
    zone("Baie B", [cpe2, fw2, acces], 1010, 130, 180, 600);
    return { schema, coeur, fw1, fw2, acces, cpe1 };
  }

  const distance = (p: { x: number; y: number }, a: { x: number; y: number }, b: { x: number; y: number }) => {
    const [dx, dy] = [b.x - a.x, b.y - a.y];
    const t = Math.max(0, Math.min(1, ((p.x - a.x) * dx + (p.y - a.y) * dy) / (dx * dx + dy * dy || 1)));
    return Math.hypot(p.x - (a.x + t * dx), p.y - (a.y + t * dy));
  };
  const place = (schema: Schema, id: string) => (schema.equipements.find((e) => e.id === id) as Equipement).position;
  const trace = (schema: Schema, l: Schema["liens"][number]) => [place(schema, l.a.equipement), ...l.points, place(schema, l.b.equipement)];
  /** Les équipements sur lesquels passe un câble qui n'est pas le leur. */
  const traverses = (schema: Schema) =>
    schema.liens.flatMap((l) => {
      const t = trace(schema, l);
      return schema.equipements
        .filter((e) => e.id !== l.a.equipement && e.id !== l.b.equipement && t.slice(1).some((b, k) => distance(e.position, t[k] as { x: number; y: number }, b) < 40))
        .map((e) => `${nomme(schema, (schema.equipements.find((x) => x.id === l.a.equipement) as Equipement).nom).nom} ↔ ${(schema.equipements.find((x) => x.id === l.b.equipement) as Equipement).nom} sur ${e.nom}`);
    });
  /** Les équipements posés dans le cadre d'une zone sans en être. */
  const intrus = (schema: Schema) =>
    schema.groupes.flatMap((g) =>
      schema.equipements
        .filter((e) => !g.membres.includes(e.id) && e.position.x > g.position.x && e.position.x < g.position.x + g.taille.largeur && e.position.y > g.position.y && e.position.y < g.position.y + g.taille.hauteur)
        .map((e) => `${e.nom} dans ${g.nom}`),
    );
  /** Les voisins de rang dont les noms se toucheraient. */
  const serres = (schema: Schema) =>
    schema.equipements.flatMap((a, i) =>
      schema.equipements
        .slice(i + 1)
        .filter((b) => Math.abs(a.position.y - b.position.y) < 60 && Math.abs(a.position.x - b.position.x) < Math.max(120, (a.nom.length + b.nom.length) * 4))
        .map((b) => `${a.nom} / ${b.nom}`),
    );

  it("ouvre une colonne pour la prévention entre le pare-feu et le cœur, et la zone s'élargit", () => {
    const { schema, coeur, fw1, fw2, acces } = deCote();
    const copie = apercuDe(schema, ajoutsChoisis(schema, ["ips"])).schema;
    const ips = nomme(copie, "IPS").position;
    // Le cœur ne bouge pas ; la prévention est sur le rang, à un écart au moins de chacun ; tout ce qui est à droite s'écarte du même pas.
    expect(place(copie, coeur.id)).toEqual({ x: 300, y: 450 });
    expect(ips.y).toBe(450);
    expect(ips.x - 300).toBeGreaterThanOrEqual(150);
    expect(place(copie, fw1.id).x - ips.x).toBeGreaterThanOrEqual(150);
    const pas = place(copie, fw1.id).x - 750;
    expect([place(copie, fw2.id).x, place(copie, acces.id).x]).toEqual([1100 + pas, 1100 + pas]);
    expect(copie.groupes.map((g) => [g.position.x, g.taille.largeur])).toEqual([[200, 650 + pas], [1010 + pas, 180]]);
    expect(traverses(copie)).toEqual([]);
  });

  it("pose le double du cœur du côté où aucun câble ne court, à l'écart de son nom, dans sa zone", () => {
    const { schema, coeur, fw1, acces } = deCote();
    const copie = apercuDe(schema, ajoutsChoisis(schema, ["coeur-double"])).schema;
    const second = nomme(copie, "SWITCH-DE-LA-BAIE-A-2");
    // À gauche : à droite, les deux câbles vers le pare-feu courent sur le rang. Les deux noms tiennent côte à côte.
    expect(second.position.y).toBe(450);
    expect(300 - second.position.x).toBeGreaterThanOrEqual(190);
    expect(place(copie, coeur.id)).toEqual({ x: 300, y: 450 });
    // Il entre dans la baie de son original, qui grandit vers lui.
    const baie = copie.groupes[0] as Schema["groupes"][number];
    expect(baie.membres).toContain(second.id);
    expect(baie.position.x).toBeLessThanOrEqual(second.position.x - 90);
    expect(baie.position.x + baie.taille.largeur).toBe(850);
    // Son câble vers le pare-feu passe au-dessus du cœur ; celui vers l'accès reprend le tracé du câble d'origine.
    const vers = (id: string) => copie.liens.find((l) => [l.a.equipement, l.b.equipement].includes(second.id) && [l.a.equipement, l.b.equipement].includes(id)) as Schema["liens"][number];
    expect(vers(fw1.id).points).toEqual([{ x: 300, y: 380 }]);
    expect(vers(acces.id).points).toEqual([{ x: 284, y: 716 }, { x: 1084, y: 716 }]);
    expect(traverses(copie)).toEqual([]);
    expect(serres(copie)).toEqual([]);
  });

  it.each(["standard", "renforce"] as const)("au profil %s, rien n'est posé sur un câble, dans une zone étrangère ni sur un nom", (niveau) => {
    const { schema } = deCote();
    const copie = apercuDe(schema, ajoutsParRegles(schema, niveau)).schema;
    expect(traverses(copie)).toEqual([]);
    expect(intrus(copie)).toEqual([]);
    expect(serres(copie)).toEqual([]);
  });

  it("ne pose pas le double d'un switch sur le câble qui le relie à son voisin de rang", () => {
    const schema = schemaVide("Trunk");
    const sw1 = equipement(schema, "switch", "SW1", 300, 300);
    const sw2 = equipement(schema, "switch", "SW2", 620, 300);
    const postes = [100, 300, 500, 700].map((x, k) => equipement(schema, "pc", `PC${k + 1}`, x + 60, 500));
    cable(schema, sw1, sw2);
    postes.forEach((pc, k) => cable(schema, k < 2 ? sw1 : sw2, pc));
    const copie = apercuDe(schema, ajoutsParRegles(schema, "renforce")).schema;
    expect(traverses(copie)).toEqual([]);
    expect(serres(copie)).toEqual([]);
  });
});
