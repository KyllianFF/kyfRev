import { describe, expect, it } from "vitest";
import { affichageDe, dessinerSchema, nomAffiche, traitDeRelation } from "./dessin";
import { ecrireSchema, lireSchema } from "./format";
import { GENRES_RELATION, GROUPES_RELATION, NOMS_DE_FLUX, RELATIONS_DE_SERVICE, schemaVide } from "./modele";
import { creerEquipement, relier } from "./operations";
import { decrireSchema } from "./revue";
import { criticiteDe, criticiteDeduite, nomDeLaCriticite, nomDeLUsage, usageDe, usageDeduit } from "./usages";
import { relationVisible, VUES, vue } from "./vues";

// Ce que le dessin ne dit pas (rangée 50) : l'usage des VLAN, la criticité, les trois relations de services et flux.

describe("l'usage d'un VLAN et la criticité d'un équipement", () => {
  it("déduit l'usage du nom du VLAN, et laisse le choix de l'utilisateur passer devant", () => {
    const deduits = { VoIP: "voix", "Téléphonie": "voix", MGMT: "gestion", Invités: "invites", Guest: "invites", DMZ: "dmz", Backup: "stockage", iSCSI: "stockage", Production: "production", Serveurs: "serveurs", Postes: "utilisateurs", "LAN bureaux": "utilisateurs" };
    for (const [nom, usage] of Object.entries(deduits)) expect(usageDeduit({ nom }), nom).toBe(usage);
    expect(usageDeduit({ nom: "VLAN 42" })).toBeUndefined();
    expect(usageDe({ nom: "VLAN 42" })).toBeUndefined();
    expect(usageDe({ nom: "VoIP" })).toEqual({ usage: "voix", deduit: true });
    expect(usageDe({ nom: "VoIP", usage: "production" })).toEqual({ usage: "production", deduit: false });
    expect(nomDeLUsage("stockage")).toBe("Stockage et sauvegarde");
  });

  it("déduit la criticité du type, jamais « critique »", () => {
    expect(criticiteDeduite({ type: "pare-feu" })).toBe("importante");
    expect(criticiteDeduite({ type: "switch-coeur" })).toBe("importante");
    expect(criticiteDeduite({ type: "switch" })).toBe("normale");
    expect(criticiteDeduite({ type: "serveur" })).toBe("importante");
    expect(criticiteDeduite({ type: "pc" })).toBe("normale");
    expect(criticiteDeduite({ type: "internet" })).toBe("normale");
    expect(criticiteDe({ type: "pc", criticite: "critique" })).toEqual({ criticite: "critique", deduit: false });
    expect(criticiteDe({ type: "serveur" })).toEqual({ criticite: "importante", deduit: true });
    expect(nomDeLaCriticite("critique")).toBe("Critique");
  });

  it("garde l'usage, la criticité et le débit d'un flux à l'écriture, et écarte ce qui n'est pas de la liste", () => {
    const schema = schemaVide("Salle serveurs");
    const esxi = creerEquipement(schema, "esxi", { x: 0, y: 0 });
    const nas = creerEquipement(schema, "nas", { x: 200, y: 0 });
    esxi.criticite = "critique";
    schema.vlans.push({ id: "v_1", numero: 30, nom: "Backup", usage: "stockage", sousReseaux: [] }, { id: "v_2", numero: 99, nom: "MGMT", sousReseaux: [] });
    relier(schema, { genre: "flux", de: esxi.id, vers: nas.id, nom: "Sauvegarde", debit: 1000 });
    relier(schema, { genre: "administration", de: nas.id, vers: esxi.id });
    const relu = lireSchema(ecrireSchema(schema)).schema;
    expect(relu.equipements.map((e) => e.criticite)).toEqual(["critique", undefined]);
    expect(relu.vlans.map((v) => v.usage)).toEqual(["stockage", undefined]);
    expect(relu.relations.map((r) => [r.genre, r.nom, r.debit])).toEqual([["flux", "Sauvegarde", 1000], ["administration", undefined, undefined]]);

    const brut = JSON.parse(ecrireSchema(schema));
    brut.equipements[0].criticite = "vitale";
    brut.vlans[0].usage = "autre";
    brut.relations[0].debit = -4;
    brut.relations[1].debit = 100;
    const propre = lireSchema(JSON.stringify(brut)).schema;
    expect(propre.equipements[0]?.criticite).toBeUndefined();
    expect(propre.vlans[0]?.usage).toBeUndefined();
    // Le débit n'appartient qu'à un flux.
    expect(propre.relations.map((r) => r.debit)).toEqual([undefined, undefined]);
  });
});

describe("les relations de services et flux", () => {
  it("range treize genres en quatre groupes, chacun une seule fois", () => {
    const ranges = GROUPES_RELATION.flatMap((g) => g.genres);
    expect(ranges).toHaveLength(13);
    expect([...ranges].sort()).toEqual(GENRES_RELATION.map((g) => g.valeur).sort());
    expect(GROUPES_RELATION.map((g) => g.nom)).toEqual(["Hébergement et grappes", "Réseau", "Stockage et conteneurs", "Services et flux"]);
    expect(GROUPES_RELATION.at(-1)?.genres).toEqual([...RELATIONS_DE_SERVICE]);
    expect(NOMS_DE_FLUX).toEqual(["Sauvegarde", "Réplication", "Supervision", "Synchronisation"]);
  });

  it("montre les trois nouveaux genres dans toutes les vues, d'un trait qui leur est propre", () => {
    const schema = schemaVide();
    const [a, b] = [creerEquipement(schema, "serveur", { x: 0, y: 0 }), creerEquipement(schema, "nas", { x: 200, y: 0 })];
    const traits = (["flux", "administration", "authentification"] as const).map((genre) => {
      const r = relier(schema, { genre, de: a.id, vers: b.id });
      for (const v of VUES) expect(relationVisible(r, v), `${genre} en ${v.nom}`).toBe(true);
      return traitDeRelation(r);
    });
    expect(traits.map((t) => t.nom)).toEqual(["Flux de données", "Administration / Supervision", "Authentification / Annuaire"]);
    expect(new Set(traits.map((t) => t.tirets)).size).toBe(3);
    for (const t of traits) expect(t.couleur).toMatch(/^var\(--/);
  });

  it("écrit le nom et le débit d'un flux sur le plan, et masque les flèches d'un réglage", () => {
    const schema = schemaVide();
    const [a, b] = [creerEquipement(schema, "serveur", { x: 0, y: 0 }), creerEquipement(schema, "nas", { x: 300, y: 0 })];
    const flux = relier(schema, { genre: "flux", de: a.id, vers: b.id, nom: "Sauvegarde", debit: 1000 });
    expect(nomAffiche(flux)).toBe("Sauvegarde · 1 Gbit/s");
    expect(nomAffiche({ ...flux, nom: undefined })).toBe("1 Gbit/s");
    expect(nomAffiche(relier(schema, { genre: "administration", de: a.id, vers: b.id, nom: "SSH", debit: 10 }))).toBe("SSH");
    const ha = relier(schema, { genre: "haute-disponibilite", de: a.id, vers: b.id, nom: "Paire" });

    expect(affichageDe(schema, vue("physique")).flux).toBe(true);
    const montre = dessinerSchema(schema, { vue: vue("physique") });
    expect(montre).toContain("Sauvegarde · 1 Gbit/s");
    schema.affichage = { flux: false };
    const masque = dessinerSchema(schema, { vue: vue("physique") });
    expect(masque).not.toContain("Sauvegarde");
    expect(masque).not.toContain("SSH");
    // Les autres relations ne sont pas des flèches de services : elles restent.
    expect(masque).toContain(ha.nom);
    expect(lireSchema(ecrireSchema(schema)).schema.affichage).toEqual({ flux: false });
  });

  it("dit à l'assistant l'usage, la criticité et qui parle à qui", () => {
    const schema = schemaVide();
    const esxi = creerEquipement(schema, "esxi", { x: 0, y: 0 });
    const nas = creerEquipement(schema, "nas", { x: 200, y: 0 });
    const pc = creerEquipement(schema, "pc", { x: 400, y: 0 });
    [esxi.nom, nas.nom, pc.nom] = ["ESXi 1", "NAS 1", "PC 1"];
    nas.criticite = "critique";
    schema.vlans.push({ id: "v_1", numero: 15, nom: "VoIP", sousReseaux: [] }, { id: "v_2", numero: 20, nom: "Serveurs", usage: "production", sousReseaux: ["10.0.20.0/24"] }, { id: "v_3", numero: 42, nom: "Divers", sousReseaux: [] });
    relier(schema, { genre: "flux", de: esxi.id, vers: nas.id, nom: "Sauvegarde", debit: 1000 });
    relier(schema, { genre: "authentification", de: pc.id, vers: esxi.id });
    relier(schema, { genre: "hebergement", de: esxi.id, vers: nas.id });
    const { texte } = decrireSchema(schema);
    expect(texte).toMatch(/ESXi 1 \([^)]+\) ; criticité : importante \(déduit\)/);
    expect(texte).toMatch(/NAS 1 \([^)]+\) ; criticité : critique$/m);
    expect(texte).toMatch(/PC 1 \([^)]+\)$/m);
    expect(texte).toContain("- VLAN 15 VoIP ; usage : voix (déduit)");
    expect(texte).toContain("- VLAN 20 Serveurs : 10.0.20.0/24 ; usage : production");
    expect(texte).toMatch(/^- VLAN 42 Divers$/m);
    expect(texte).toContain("Relations :\n- flux de données Sauvegarde : ESXi 1 → NAS 1, 1 Gbit/s\n- authentification / annuaire : PC 1 → ESXi 1");
    expect(texte).not.toContain("hébergement");
  });
});
