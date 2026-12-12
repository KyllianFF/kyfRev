import { describe, expect, it } from "vitest";
import { correctionDe } from "./corrections";
import { diagnostiquer, type GenreConstat } from "./diagnostic";
import { type Equipement, type Interface, type Schema, schemaVide } from "./modele";
import { connecter, creerEquipement } from "./operations";

// « Corriger » corrige (rangée 49A) : la valeur proposée de chaque côté, puis le constat qui disparaît une fois appliquée.

function equipement(schema: Schema, type: string, nom: string, adresse = ""): Equipement {
  const e = creerEquipement(schema, type, { x: schema.equipements.length * 200, y: 0 });
  e.nom = nom;
  if (adresse) e.gestion = { adresse };
  return e;
}
const iface = (e: Equipement, rang = 0) => e.interfaces[rang] as Interface;
const port = (e: Equipement, rang = 0) => ({ equipement: e.id, interface: iface(e, rang).id });
const constats = (schema: Schema, genre: GenreConstat) => diagnostiquer(schema).filter((c) => c.genre === genre);

/** La correction du premier constat de ce genre ; l'applique, et rend ce qu'il reste de constats de ce genre. */
function corriger(schema: Schema, genre: GenreConstat, valeurs?: Record<string, string>) {
  const constat = constats(schema, genre)[0];
  if (!constat) throw new Error(`aucun constat « ${genre} »`);
  const correction = correctionDe(schema, genre, constat.objets);
  correction?.appliquer(schema, valeurs);
  return { correction, reste: constats(schema, genre).length };
}

function deuxSwitches() {
  const schema = schemaVide("Essai");
  const a = equipement(schema, "switch", "SW1");
  const b = equipement(schema, "switch", "SW2");
  const lien = connecter(schema, port(a), port(b));
  return { schema, a, b, lien };
}

describe("la correction d'un constat", () => {
  it("aligne les vitesses sur la plus haute, ou sur celle qu'on choisit", () => {
    const { schema, a, b } = deuxSwitches();
    iface(a).vitesse = 100;
    iface(b).vitesse = 1000;
    const { correction, reste } = corriger(schema, "vitesse");
    expect(correction?.lignes).toEqual([
      { cle: "a", ou: `SW1 · ${iface(a).nom}`, avant: "100 Mbit/s", apres: "1 Gbit/s", choix: ["1 Gbit/s", "100 Mbit/s"] },
      { cle: "b", ou: `SW2 · ${iface(b).nom}`, avant: "1 Gbit/s", apres: "1 Gbit/s", choix: ["1 Gbit/s", "100 Mbit/s"] },
    ]);
    expect(correction?.raison).toContain("auto-négociation");
    expect([iface(a).vitesse, iface(b).vitesse, reste]).toEqual([1000, 1000, 0]);

    iface(a).vitesse = 100;
    expect(corriger(schema, "vitesse", { a: "100 Mbit/s", b: "100 Mbit/s" }).reste).toBe(0);
    expect([iface(a).vitesse, iface(b).vitesse]).toEqual([100, 100]);
    expect(correctionDe(schema, "vitesse", [schema.liens[0]?.id ?? ""])).toBeNull();
  });

  it("donne au bout sans VLAN ceux de l'autre, et réunit deux réglages différents", () => {
    const { schema, a, b } = deuxSwitches();
    iface(a).vlan = { mode: "acces", acces: 10 };
    const copie = corriger(schema, "vlan-differents");
    expect(copie.correction?.lignes.map((l) => [l.avant, l.apres])).toEqual([
      ["non tagué 10", "non tagué 10"],
      ["aucun VLAN", "non tagué 10"],
    ]);
    expect(copie.correction?.raison).toBe("Le bout sans réglage prend ceux de l'autre.");
    expect([iface(b).vlan, copie.reste]).toEqual([{ mode: "acces", acces: 10 }, 0]);

    iface(a).vlan = { mode: "trunk", natif: 1, tagues: "10,20" };
    iface(b).vlan = { mode: "trunk", natif: 1, tagues: "20,30" };
    const reunion = corriger(schema, "vlan-differents");
    expect(reunion.correction?.raison).toContain("réunion");
    expect([iface(a).vlan?.tagues, iface(b).vlan?.tagues, reunion.reste]).toEqual(["10,20,30", "10,20,30", 0]);
  });

  it("ajoute au trunk le VLAN qui sert des deux côtés", () => {
    const { schema, a, b } = deuxSwitches();
    const [pc1, pc2] = [equipement(schema, "pc", "PC1"), equipement(schema, "pc", "PC2")];
    connecter(schema, port(a, 1), port(pc1));
    connecter(schema, port(b, 1), port(pc2));
    iface(a, 1).vlan = { mode: "acces", acces: 30 };
    iface(b, 1).vlan = { mode: "acces", acces: 30 };
    iface(a).vlan = { mode: "trunk", tagues: "10" };
    iface(b).vlan = { mode: "trunk", tagues: "10" };
    const { correction, reste } = corriger(schema, "vlan-trunk");
    expect(correction?.lignes.map((l) => l.apres)).toEqual(["tagués 10,30", "tagués 10,30"]);
    expect(correction?.raison).toContain("trunk");
    expect([iface(a).vlan?.tagues, reste]).toEqual(["10,30", 0]);
  });

  it("réactive une interface câblée et change le support qui ne va pas sur les ports", () => {
    const { schema, a, lien } = deuxSwitches();
    iface(a).admin = "desactive";
    const active = corriger(schema, "interface-desactivee");
    expect(active.correction?.lignes).toEqual([{ cle: "i0", ou: `SW1 · ${iface(a).nom}`, avant: "désactivée", apres: "active" }]);
    expect([iface(a).admin, active.reste]).toEqual(["actif", 0]);

    lien.support = "fibre-multimode";
    const support = corriger(schema, "support");
    expect(support.correction?.lignes[0]).toMatchObject({ avant: "fibre multimode", apres: "cuivre" });
    expect([lien.support, support.reste]).toEqual(["cuivre", 0]);
    expect(correctionDe(schema, "support", [lien.id])).toBeNull();
    expect(correctionDe(schema, "interface-desactivee", [lien.id])).toBeNull();
  });

  it("met le masque du réseau, celui de la passerelle", () => {
    const schema = schemaVide();
    equipement(schema, "routeur", "R1", "192.168.1.1/24");
    const pc = equipement(schema, "pc", "PC1", "192.168.1.20/16");
    pc.passerelle = "192.168.1.1";
    const gestion = corriger(schema, "masque");
    expect(gestion.correction?.lignes).toEqual([{ cle: "masque", ou: "PC1", avant: "192.168.1.20/16", apres: "192.168.1.20/24" }]);
    expect([pc.gestion?.adresse, gestion.reste]).toEqual(["192.168.1.20/24", 0]);

    const srv = equipement(schema, "serveur", "SRV1");
    srv.passerelle = "192.168.1.1";
    iface(srv).adresses = [{ adresse: "192.168.1.30", prefixe: 25 }];
    const interfaceCorrigee = corriger(schema, "masque");
    expect(interfaceCorrigee.correction?.lignes[0]?.ou).toBe(`SRV1 · ${iface(srv).nom}`);
    expect([iface(srv).adresses[0]?.prefixe, interfaceCorrigee.reste]).toEqual([24, 0]);
    expect(correctionDe(schema, "masque", [srv.id])).toBeNull();
  });

  it("propose pour passerelle le seul équipement qui route dans le réseau, sinon rien", () => {
    const schema = schemaVide();
    const r1 = equipement(schema, "routeur", "R1", "192.168.1.1/24");
    const pc = equipement(schema, "pc", "PC1", "192.168.1.20/24");
    pc.passerelle = "192.168.2.254";
    const { correction, reste } = corriger(schema, "passerelle");
    expect(correction?.lignes).toEqual([{ cle: "passerelle", ou: "PC1", avant: "192.168.2.254", apres: "192.168.1.1", libre: true }]);
    expect(correction?.raison).toBe("L'adresse de R1, le seul équipement qui route dans 192.168.1.0/24.");
    expect([pc.passerelle, reste]).toEqual(["192.168.1.1", 0]);

    // Une valeur écrite à la main l'emporte ; illisible, elle laisse la proposée.
    correctionDe(schema, "passerelle", [pc.id])?.appliquer(schema, { passerelle: "192.168.1.9" });
    expect(pc.passerelle).toBe("192.168.1.9");
    correctionDe(schema, "passerelle", [pc.id])?.appliquer(schema, { passerelle: "n'importe quoi" });
    expect(pc.passerelle).toBe("192.168.1.1");

    equipement(schema, "pare-feu", "FW1", "192.168.1.2/24");
    expect(correctionDe(schema, "passerelle", [pc.id])).toBeNull();
    r1.gestion = { adresse: "" };
    pc.gestion = { adresse: "" };
    expect(correctionDe(schema, "passerelle", [pc.id])).toBeNull();
  });

  it("donne au second équipement la première adresse libre du réseau", () => {
    const schema = schemaVide();
    const a = equipement(schema, "switch", "SW1", "192.168.1.2/24");
    const b = equipement(schema, "switch", "SW2", "192.168.1.2/24");
    equipement(schema, "switch", "SW3", "192.168.1.3/24");
    const { correction, reste } = corriger(schema, "adresse-double");
    expect(correction?.lignes).toEqual([{ cle: "adresse", ou: "SW2", avant: "192.168.1.2/24", apres: "192.168.1.4/24", libre: true }]);
    expect(correction?.raison).toBe("La première adresse libre de 192.168.1.0/24 après celle-ci. SW1 garde la sienne.");
    expect([a.gestion?.adresse, b.gestion?.adresse, reste]).toEqual(["192.168.1.2/24", "192.168.1.4/24", 0]);

    // Sur une interface, et une valeur écrite à la main.
    const [c, d] = [equipement(schema, "serveur", "SRV1"), equipement(schema, "serveur", "SRV2")];
    iface(c).adresses = [{ adresse: "10.0.0.5", prefixe: 30 }];
    iface(d).adresses = [{ adresse: "10.0.0.5", prefixe: 30 }];
    const surInterface = correctionDe(schema, "adresse-double", [c.id, d.id]);
    expect(surInterface?.lignes[0]?.apres).toBe("10.0.0.6");
    surInterface?.appliquer(schema, { adresse: "10.0.0.9" });
    expect(iface(d).adresses[0]?.adresse).toBe("10.0.0.9");

    // Plus de place dans le réseau, ou rien en commun : pas de proposition.
    iface(c).adresses = [{ adresse: "10.0.0.6", prefixe: 30 }];
    iface(d).adresses = [{ adresse: "10.0.0.6", prefixe: 30 }];
    expect(correctionDe(schema, "adresse-double", [c.id, d.id])).toBeNull();
    expect(correctionDe(schema, "adresse-double", [a.id, c.id])).toBeNull();
    expect(correctionDe(schema, "adresse-double", [a.id])).toBeNull();
  });

  it("ne devine pas ce qui ne se devine pas", () => {
    const { schema, a, lien } = deuxSwitches();
    expect(correctionDe(schema, "mac-double", [a.id])).toBeNull();
    expect(correctionDe(schema, undefined, [lien.id])).toBeNull();
    for (const genre of ["vitesse", "vlan-differents", "vlan-trunk", "interface-desactivee", "support", "masque", "passerelle"] as const) {
      expect(correctionDe(schema, genre, ["inconnu"])).toBeNull();
      expect(correctionDe(schema, genre, [genre === "masque" || genre === "passerelle" ? a.id : lien.id])).toBeNull();
    }
  });
});
