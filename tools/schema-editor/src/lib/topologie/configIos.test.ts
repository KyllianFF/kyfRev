import { describe, expect, it } from "vitest";
import {
  adresseEtMasque,
  ecartsAvecLaConfiguration,
  enAscii,
  equipementsConfigurables,
  estConfigurable,
  fichierDuSquelette,
  lireConfiguration,
  listeDeVlans,
  nomCisco,
  nomDHote,
  squeletteIos,
  typeDe,
  vlansDeLaListe,
} from "./configIos";
import { type Equipement, type Interface, type Schema, schemaVide } from "./modele";
import { ajouterInterface, connecter, creerEquipement } from "./operations";

// Exporter une configuration (rangée 59, lot 6B) : le squelette Cisco IOS de ce que le schéma sait, et les écarts avec une
// running-config jointe, sur ce que le schéma sait seulement.

const LE = new Date(2026, 11, 13);

function poste(schema: Schema, type: string, nom: string): Equipement {
  const e = creerEquipement(schema, type, { x: 0, y: 0 });
  e.nom = nom;
  return e;
}
function port(schema: Schema, e: Equipement, nom: string, reglage: Partial<Interface> = {}): Interface {
  const i = ajouterInterface(schema, e.id);
  i.nom = nom;
  Object.assign(i, reglage);
  return i;
}

/** SW-A : un port vers le NAS en accès 20, deux uplinks en trunk agrégés vers CŒUR-1, la gestion en VLAN 99. */
function salle() {
  const schema = schemaVide("Salle serveurs");
  schema.vlans.push({ id: "v10", numero: 10, nom: "Bureaux", sousReseaux: [] }, { id: "v20", numero: 20, nom: "Serveurs Prod", sousReseaux: [] });
  const sw = poste(schema, "switch", "SW-A");
  sw.interfaces = [];
  const coeur = poste(schema, "switch-coeur", "CŒUR-1");
  coeur.interfaces = [];
  const nas = poste(schema, "nas", "NAS");
  nas.interfaces = [];
  const versNas = port(schema, sw, "Gi1/0/1", { vlan: { mode: "acces", acces: 20, voix: 30 } });
  const u1 = port(schema, sw, "1/1/1", { vitesse: 10_000 });
  const u2 = port(schema, sw, "1/1/2", { vitesse: 10_000 });
  port(schema, sw, "Gi1/0/2");
  port(schema, sw, "Gi1/0/48", { admin: "desactive" });
  port(schema, sw, "eth0", { description: "Console déportée", adresses: [{ adresse: "192.0.2.10", prefixe: 28 }] });
  port(schema, sw, "Vlan99", { adresses: [{ adresse: "10.0.99.11/24" }] });
  const c1 = port(schema, coeur, "Te1/1/3");
  const c2 = port(schema, coeur, "Te1/1/4");
  const n1 = port(schema, nas, "1/1");
  connecter(schema, { equipement: sw.id, interface: versNas.id }, { equipement: nas.id, interface: n1.id });
  connecter(schema, { equipement: sw.id, interface: u1.id }, { equipement: coeur.id, interface: c1.id });
  connecter(schema, { equipement: sw.id, interface: u2.id }, { equipement: coeur.id, interface: c2.id });
  schema.agregats.push({ id: "a1", equipement: sw.id, nom: "Po1", mode: "lacp", lacp: "actif", membres: [u1.id, u2.id], vlan: { mode: "trunk", natif: 99, tagues: "10,20,30-32" } });
  sw.gestion = { vlan: 99, adresse: "10.0.99.11/24" };
  sw.passerelle = "10.0.99.1";
  sw.dns = "10.0.20.5, 10.0.20.6";
  sw.referenceSecret = "coffre://reseau/sw-a";
  return { schema, sw, coeur, nas, versNas, u1, u2 };
}

describe("écrire pour un équipement Cisco", () => {
  it("retire accents et caractères hors ASCII, et donne un nom d'hôte valide", () => {
    expect(enAscii("CŒUR-1 · salle Été  ")).toBe("COEUR-1 salle Ete");
    expect(enAscii("æ ß Æ œ")).toBe("ae ss AE oe");
    const e = { nom: "Cœur salle_1.b", nomHote: undefined } as unknown as Equipement;
    expect(nomDHote(e)).toBe("Coeur-salle-1-b");
    expect(nomDHote({ nom: "1er étage" } as Equipement)).toBe("R-1er-etage");
    expect(nomDHote({ nom: "…" } as Equipement)).toBe("R-");
    expect(nomDHote({ nom: "x", nomHote: "sw-a.lan" } as Equipement)).toBe("sw-a-lan");
  });

  it("complète les noms de ports, et dit quand il les devine", () => {
    expect(nomCisco("Gi1/0/1")).toEqual({ nom: "GigabitEthernet1/0/1", sur: true });
    expect(nomCisco("te 1/1/1")).toEqual({ nom: "TenGigabitEthernet1/1/1", sur: true });
    expect(nomCisco("Po12")).toEqual({ nom: "Port-channel12", sur: true });
    expect(nomCisco("1/0/5", 100)).toEqual({ nom: "FastEthernet1/0/5", sur: true });
    for (const [v, p] of [[100_000, "HundredGigE"], [40_000, "FortyGigabitEthernet"], [25_000, "TwentyFiveGigE"], [2500, "TwoGigabitEthernet"], [1000, "GigabitEthernet"]] as const) {
      expect(nomCisco("1/1", v).nom).toBe(`${p}1/1`);
    }
    expect(nomCisco("24")).toEqual({ nom: "GigabitEthernet1/0/24", sur: false });
    expect(nomCisco("LAN1")).toEqual({ nom: "LAN1", sur: false });
    expect(nomCisco("port1")).toEqual({ nom: "port1", sur: false });
  });

  it("écrit les masques et les listes de VLAN comme un équipement les lit", () => {
    expect(adresseEtMasque("10.0.0.1/24")).toBe("10.0.0.1 255.255.255.0");
    expect(adresseEtMasque("10.0.0.1", 28)).toBe("10.0.0.1 255.255.255.240");
    expect(adresseEtMasque("10.0.0.1")).toBe("10.0.0.1 255.255.255.0");
    expect(adresseEtMasque("10.0.0.1/0")).toBe("10.0.0.1 0.0.0.0");
    expect(adresseEtMasque("fe80::1/64")).toBeNull();
    expect(adresseEtMasque("10.0.0.300")).toBeNull();
    expect(adresseEtMasque("10.0.0.1/33")).toBeNull();
    expect(vlansDeLaListe("10, 20;30-32,5000,x,1-9999")).toEqual([10, 20, 30, 31, 32]);
    expect(vlansDeLaListe(undefined)).toEqual([]);
    expect(listeDeVlans([32, 10, 31, 30, 20, 21])).toBe("10,20,21,30-32");
  });
});

describe("le squelette", () => {
  it("écrit ce que le schéma sait d'un switch, et rien d'autre", () => {
    const { schema, sw } = salle();
    expect(squeletteIos(schema, sw, LE)).toBe(
      [
        '! SW-A - squelette tire du schema "Salle serveurs", le 13/12/2026',
        "! Le schema ne sait pas : mots de passe, comptes, AAA, routage, ACL, spanning-tree.",
        "! Rien de tout cela n'est ecrit ici : a completer avant de l'appliquer.",
        "hostname SW-A",
        "!",
        "vlan 10",
        " name Bureaux",
        "vlan 20",
        " name Serveurs_Prod",
        "vlan 30-32,99",
        "!",
        "interface Port-channel1",
        " description Po1",
        " switchport mode trunk",
        " switchport trunk native vlan 99",
        " switchport trunk allowed vlan 10,20,30-32",
        "!",
        "interface GigabitEthernet1/0/1",
        " description vers NAS 1/1",
        " switchport mode access",
        " switchport access vlan 20",
        " switchport voice vlan 30",
        "!",
        "interface TenGigabitEthernet1/1/1",
        " description vers COEUR-1 Te1/1/3",
        " channel-group 1 mode active",
        "!",
        "interface TenGigabitEthernet1/1/2",
        " description vers COEUR-1 Te1/1/4",
        " channel-group 1 mode active",
        "!",
        "interface GigabitEthernet1/0/48",
        " shutdown",
        "!",
        "interface Ethernet0",
        " description Console deportee",
        " no switchport",
        " ip address 192.0.2.10 255.255.255.240",
        "!",
        "interface Vlan99",
        " ip address 10.0.99.11 255.255.255.0",
        "!",
        "ip default-gateway 10.0.99.1",
        "ip name-server 10.0.20.5",
        "ip name-server 10.0.20.6",
        "end",
        "",
      ].join("\n"),
    );
    // La référence de secret ne sort jamais.
    expect(squeletteIos(schema, sw, LE)).not.toContain("coffre://");
  });

  it("écrit la gestion sur une interface VLAN, un port, ou en commentaire ; et la passerelle d'un routeur en commentaire", () => {
    const schema = schemaVide("Agence");
    const r = poste(schema, "routeur", "R1");
    r.interfaces = [];
    const wan = port(schema, r, "Gi0/0/0", { adresses: [{ adresse: "203.0.113.2", prefixe: 30 }] });
    r.gestion = { interface: wan.id, adresse: "203.0.113.2/30" };
    r.passerelle = "203.0.113.1";
    const texte = squeletteIos(schema, r, LE);
    expect(texte).toContain("interface GigabitEthernet0/0/0\n ip address 203.0.113.2 255.255.255.252\n!");
    expect(texte).not.toContain("no switchport");
    expect(texte).toContain("! Passerelle documentee : 203.0.113.1 (route par defaut a ecrire).");
    // Une gestion sur un port sans adresse : elle s'y écrit.
    const sw = poste(schema, "switch", "SW 2");
    sw.interfaces = [];
    const g = port(schema, sw, "Gi1/0/24", { description: "Gestion" });
    sw.gestion = { interface: g.id, adresse: "10.1.1.2" };
    expect(squeletteIos(schema, sw, LE)).toContain("interface GigabitEthernet1/0/24\n description Gestion\n!\ninterface GigabitEthernet1/0/24\n no switchport\n ip address 10.1.1.2 255.255.255.0\n!");
    // Ni port ni VLAN : un commentaire.
    const seul = poste(schema, "switch", "SW-3");
    seul.interfaces = [];
    seul.gestion = { adresse: "10.1.1.3/24" };
    expect(squeletteIos(schema, seul, LE)).toContain("! Adresse de gestion documentee : 10.1.1.3 255.255.255.0 (interface a choisir).");
    // Un pare-feu le dit en tête ; un agrégat statique est « on », passif « passive ».
    const fw = poste(schema, "pare-feu", "FW");
    fw.interfaces = [];
    const f1 = port(schema, fw, "Gi0/1");
    const f2 = port(schema, fw, "Gi0/2");
    schema.agregats.push({ id: "a", equipement: fw.id, nom: "LAG", mode: "statique", membres: [f1.id] }, { id: "b", equipement: fw.id, nom: "", mode: "lacp", lacp: "passif", membres: [f2.id] });
    const pf = squeletteIos(schema, fw, LE);
    expect(pf).toContain("! Syntaxe Cisco IOS : un pare-feu (ASA, FTD...) en a une autre, a adapter.");
    expect(pf).toContain(" channel-group 1 mode on");
    expect(pf).toContain("interface Port-channel2\n!");
    expect(pf).toContain(" channel-group 2 mode passive");
  });

  it("ne garde que les équipements qui ont des ports réglés, et nomme leur fichier", () => {
    const { schema, sw, coeur, nas } = salle();
    expect(equipementsConfigurables(schema)).toEqual([sw, coeur]);
    expect([estConfigurable(sw), estConfigurable(nas)]).toEqual([true, false]);
    expect(fichierDuSquelette(coeur)).toBe("COEUR-1.txt");
    expect(fichierDuSquelette({ nom: 'a/b:c*"d' } as Equipement)).toBe("a-b-c-d.txt");
    expect(fichierDuSquelette({ nom: "…" } as Equipement)).toBe("equipement.txt");
    expect(typeDe(sw)).toBe("Switch administrable");
    // Un VLAN sans nom au schéma s'écrit seul ; un trunk sans liste n'en écrit pas.
    const s = schemaVide();
    const x = poste(s, "switch", "X");
    x.interfaces = [];
    port(s, x, "Gi1/0/1", { vlan: { mode: "trunk" } });
    port(s, x, "Gi1/0/2", { vlan: { mode: "hybride", acces: 5, tagues: "7" } });
    port(s, x, "Gi1/0/3", { vlan: { mode: "acces" } });
    const t = squeletteIos(s, x, LE);
    expect(t).toContain("vlan 5,7\n!");
    expect(t).toContain("interface GigabitEthernet1/0/1\n switchport mode trunk\n!");
    expect(t).toContain("interface GigabitEthernet1/0/2\n switchport mode trunk\n switchport trunk native vlan 5\n switchport trunk allowed vlan 7\n!");
    expect(t).toContain("interface GigabitEthernet1/0/3\n switchport mode access\n!");
    expect(t).toContain('"Schema reseau"');
  });
});

describe("les écarts avec la configuration jointe (E1)", () => {
  const JOINTE = [
    "hostname SW-A",
    "!",
    "interface GigabitEthernet1/0/1",
    " description NAS",
    " switchport access vlan 30",
    " switchport mode access",
    "!",
    "interface TenGigabitEthernet1/1/1",
    " channel-group 2 mode active",
    "!",
    "interface Port-channel1",
    " switchport mode trunk",
    "!",
    "interface TenGigabitEthernet1/1/4",
    " switchport mode trunk",
    " switchport trunk allowed vlan 10",
    " switchport trunk allowed vlan add 20",
    "!",
    "interface Gi1/0/2",
    " switchport mode trunk",
    "!",
    "interface eth0",
    " ip address 192.0.2.11 255.255.255.240",
    "line vty 0 4",
    " password secret",
    "end",
  ].join("\r\n");

  it("lit ce que le schéma sait, et seulement cela", () => {
    const lue = lireConfiguration(JOINTE);
    expect(lue.hostname).toBe("SW-A");
    expect(lue.interfaces.get("gigabitethernet1/0/1")).toEqual({ nom: "GigabitEthernet1/0/1", mode: "acces", acces: 30 });
    expect(lue.interfaces.get("tengigabitethernet1/1/4")?.tagues).toEqual([10, 20]);
    expect(lue.interfaces.get("ethernet0")?.adresse).toBe("192.0.2.11");
    const tous = lireConfiguration("interface Gi1/0/9\n switchport trunk native vlan 7\n switchport trunk allowed vlan all\n");
    expect(tous.interfaces.get("gigabitethernet1/0/9")).toEqual({ nom: "Gi1/0/9", natif: 7 });
  });

  it("dit chaque écart, port par port, et un trunk qu'aucun câble du schéma ne porte", () => {
    const { schema, sw, versNas, u1, u2 } = salle();
    const ecarts = ecartsAvecLaConfiguration(schema, sw, JOINTE);
    expect(ecarts.map((e) => `${e.port} · ${e.quoi} : ${e.detail}`)).toEqual([
      "Po1 · VLAN natif : Le schéma dit 99, la configuration dit 1.",
      "Po1 · VLAN autorisés : Le schéma dit 10,20,30-32, la configuration dit tous.",
      "Gi1/0/1 · VLAN d'accès : Le schéma dit 20 (Serveurs Prod), la configuration dit 30.",
      "Te1/1/1 · agrégat : Le schéma dit Po1, la configuration dit Po2.",
      "Te1/1/2 · absente : Le schéma la règle, la configuration jointe ne la nomme pas.",
      "Ethernet0 · adresse : Le schéma dit 192.0.2.10, la configuration dit 192.0.2.11.",
      "Te1/1/4 · trunk : Dans la configuration, ce port n'est pas sur le schéma.",
      "Gi1/0/2 · trunk : Dans la configuration, absent du schéma : aucun câble n'y est branché.",
    ]);
    // « Montrer » un écart d'agrégat montre son premier port.
    expect(ecarts[0]?.interface).toBe(u1.id);
    expect(ecarts[2]?.interface).toBe(versNas.id);
    expect(ecarts[4]?.interface).toBe(u2.id);
    expect(ecarts[6]?.interface).toBeUndefined();
    // Sans agrégat dans la configuration : il est dit absent.
    expect(ecartsAvecLaConfiguration(schema, sw, "hostname SW-A\n")[0]).toMatchObject({ port: "Po1", quoi: "absente" });
  });

  it("compare le mode, le VLAN natif et les VLAN autorisés d'un trunk", () => {
    const s = schemaVide();
    s.vlans.push({ id: "v", numero: 10, nom: "Bureaux", sousReseaux: [] });
    const x = poste(s, "switch", "X");
    x.interfaces = [];
    port(s, x, "Gi1/0/1", { vlan: { mode: "trunk", natif: 10, tagues: "10,20" } });
    port(s, x, "Gi1/0/2", { vlan: { mode: "trunk", tagues: "10" } });
    port(s, x, "Gi1/0/3", { vlan: { mode: "acces", acces: 10 } });
    port(s, x, "Gi1/0/4", { vlan: { mode: "trunk", tagues: "10" } });
    port(s, x, "Gi1/0/5", { vlan: { mode: "acces" } });
    port(s, x, "Gi1/0/6", { vlan: { mode: "hybride", acces: 10 } });
    const config = [
      "interface GigabitEthernet1/0/1",
      " switchport trunk allowed vlan 10,20,30",
      "interface GigabitEthernet1/0/2",
      " switchport mode trunk",
      "interface GigabitEthernet1/0/3",
      " switchport mode trunk",
      "interface GigabitEthernet1/0/4",
      " switchport mode trunk",
      " switchport trunk allowed vlan none",
      "interface GigabitEthernet1/0/5",
      "interface GigabitEthernet1/0/6",
      " switchport trunk native vlan 10",
    ].join("\n");
    expect(ecartsAvecLaConfiguration(s, x, config).map((e) => `${e.port} · ${e.quoi} : ${e.detail}`)).toEqual([
      "Gi1/0/1 · VLAN natif : Le schéma dit 10 (Bureaux), la configuration dit 1.",
      "Gi1/0/1 · VLAN autorisés : Le schéma dit 10,20, la configuration dit 10,20,30.",
      "Gi1/0/2 · VLAN autorisés : Le schéma dit 10, la configuration dit tous.",
      "Gi1/0/3 · mode : Le schéma dit accès, la configuration dit trunk.",
      "Gi1/0/4 · VLAN autorisés : Le schéma dit 10, la configuration dit aucun.",
    ]);
  });
});
