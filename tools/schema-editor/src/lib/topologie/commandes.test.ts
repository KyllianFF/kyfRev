import { describe, expect, it } from "vitest";
import {
  commandeLue,
  dateLisible,
  decomposer,
  equipementNomme,
  importerSorties,
  lireSorties,
  nomCompare,
  nomCourt,
  portNomme,
  prefixeDuMasque,
  typeDuVoisin,
} from "./commandes";
import { diagnostiquer } from "./diagnostic";
import { lycee } from "./lycee.exemple";
import { equipementDe, interfaceDe, type Schema } from "./modele";

/** Les sorties de la planche 35B : SW-Etage2, quatre commandes. */
export const SORTIES_ETAGE2 = `SW-Etage2#show cdp neighbors detail
-------------------------
Device ID: Coeur.lycee.local
  IP address: 10.0.99.1
Platform: cisco WS-C3850-24T,  Capabilities: Switch IGMP
Interface: GigabitEthernet1/0/25,  Port ID (outgoing port): GigabitEthernet1/0/2
Native VLAN: 99
-------------------------
Device ID: AP-Etage2
  IP address: 10.0.99.40
Platform: cisco AIR-AP2802I-E-K9,  Capabilities: Trans-Bridge
Interface: GigabitEthernet1/0/12,  Port ID (outgoing port): GigabitEthernet0

SW-Etage2#show vlan brief
VLAN Name                 Status    Ports
---- -------------------- --------- --------------------
1    default              active    Gi1/0/1-6
10   ADMIN                active    Gi1/0/8-10
20   ELEVES               active    Gi1/0/13-20
30   PROFS                active    Gi1/0/7, Gi1/0/11
99   GESTION              active
1002 fddi-default         act/unsup

SW-Etage2#show interfaces trunk

Port        Mode             Encapsulation  Status        Native vlan
Gi1/0/25    on               802.1q         trunking      99

Port        Vlans allowed on trunk
Gi1/0/25    10,20,30,99

Port        Vlans allowed and active in management domain
Gi1/0/25    10,20,30,99

SW-Etage2#show running-config
Building configuration...

Current configuration : 4523 bytes
!
hostname SW-Etage2
!
interface GigabitEthernet1/0/7
 switchport access vlan 30
!
interface Vlan99
 ip address 10.0.99.12 255.255.255.0
!
ip default-gateway 10.0.99.254
end
`;

const MAINTENANT = new Date(2026, 10, 28, 14, 2);

describe("lire des sorties de commandes Cisco (35B)", () => {
  it("reconnaît les commandes, même abrégées, et celles qu'il ne lit pas", () => {
    expect(commandeLue("sh cdp nei det")).toBe("cdp");
    expect(commandeLue("show run | section interface")).toBe("config");
    expect(commandeLue("sh run")).toBe("config");
    expect(commandeLue("show int trunk")).toBe("trunk");
    expect(commandeLue("sh ip int br")).toBe("ip");
    expect(commandeLue("show vlan")).toBe("vlan");
    expect(commandeLue("show lldp neighbors detail")).toBe("lldp");
    expect(commandeLue("show ip route")).toBeNull();
    expect(commandeLue("")).toBeNull();
  });

  it("lit les quatre sorties de la planche", () => {
    const lecture = lireSorties(SORTIES_ETAGE2);
    expect(lecture.hote).toBe("SW-Etage2");
    expect(lecture.invite).toBe("SW-Etage2#");
    expect(lecture.sorties.map((s) => [s.genre, s.nombre])).toEqual([["cdp", 2], ["vlan", 5], ["trunk", 1], ["config", 1]]);
    expect(lecture.voisins).toEqual([
      { nom: "Coeur.lycee.local", adresse: "10.0.99.1", plateforme: "WS-C3850-24T", capacites: "Switch IGMP", local: "GigabitEthernet1/0/25", distant: "GigabitEthernet1/0/2" },
      { nom: "AP-Etage2", adresse: "10.0.99.40", plateforme: "AIR-AP2802I-E-K9", capacites: "Trans-Bridge", local: "GigabitEthernet1/0/12", distant: "GigabitEthernet0" },
    ]);
    expect(lecture.vlans.map((v) => [v.numero, v.nom, v.ports.length])).toEqual([
      [1, "default", 6],
      [10, "ADMIN", 3],
      [20, "ELEVES", 8],
      [30, "PROFS", 2],
      [99, "GESTION", 0],
    ]);
    expect(lecture.trunks).toEqual([{ port: "Gi1/0/25", natif: 99, autorises: "10,20,30,99" }]);
    expect(lecture.passerelle).toBe("10.0.99.254");
    expect(lecture.adressesVlan).toEqual([{ vlan: 99, adresse: "10.0.99.12", prefixe: 24 }]);
    expect(lecture.configuration?.startsWith("Building configuration...")).toBe(true);
  });

  it("lit LLDP, show ip interface brief, une suite de ports, et un texte sans invite", () => {
    const lldp = lireSorties(`------------------------------------------------
Local Intf: Gi1/0/3
Chassis id: 0011.2233.4455
Port id: Gi0/1
System Name: R-Site

System Description:
Cisco IOS Software, C1100 Software

System Capabilities: B,R
Management Addresses:
    IP: 10.1.0.1
`);
    expect(lldp.sorties.map((s) => s.genre)).toEqual(["lldp"]);
    expect(lldp.voisins).toEqual([{ nom: "R-Site", local: "Gi1/0/3", distant: "Gi0/1", capacites: "B,R", adresse: "10.1.0.1", plateforme: "Cisco IOS Software, C1100 Software" }]);
    const ip = lireSorties(`R1>sh ip int br
Interface              IP-Address      OK? Method Status                Protocol
Vlan99                 10.0.99.12      YES NVRAM  up                    up
GigabitEthernet1/0/1   unassigned      YES unset  administratively down down
R1>show clock
*10:02:03.123 UTC Sat Nov 28 2026`);
    expect(ip.interfaces).toEqual([
      { nom: "Vlan99", adresse: "10.0.99.12", coupee: false },
      { nom: "GigabitEthernet1/0/1", coupee: true },
    ]);
    expect(ip.sorties.map((s) => [s.genre, s.commande])).toEqual([["ip", "sh ip int br"], [null, "show clock"]]);
    const suite = lireSorties(`VLAN Name                             Status    Ports
---- -------------------------------- --------- -------------------------------
20   ELEVES                           active    Gi1/0/1, Gi1/0/2, Gi1/0/3
                                                Gi1/0/4
VLAN Type  SAID       MTU
20   enet  100020     1500`);
    expect(suite.vlans).toEqual([{ numero: 20, nom: "ELEVES", ports: ["Gi1/0/1", "Gi1/0/2", "Gi1/0/3", "Gi1/0/4"] }]);
    expect(lireSorties("rien de reconnu").sorties.map((s) => s.genre)).toEqual([null]);
  });

  it("rapproche les noms de ports et d'équipements", () => {
    expect(decomposer("GigabitEthernet1/0/25")).toEqual({ prefixe: "Gi", numeros: [1, 0, 25] });
    expect(decomposer("1/25")).toEqual({ prefixe: "", numeros: [1, 25] });
    expect(decomposer("Gig 1/0/2")).toEqual({ prefixe: "Gi", numeros: [1, 0, 2] });
    expect(decomposer("eth0")).toEqual({ prefixe: "Eth", numeros: [0] });
    expect(decomposer("xyz")).toBeNull();
    expect(nomCourt("TenGigabitEthernet1/1/1")).toBe("Te1/1/1");
    expect(nomCourt("Port-channel1")).toBe("Po1");
    expect(nomCourt("Inconnu")).toBe("Inconnu");
    const schema = lycee();
    const sw2 = equipementDe(schema, "d_sw2");
    if (!sw2) throw new Error("SW-Étage2");
    expect(portNomme(sw2, "GigabitEthernet1/0/25")?.id).toBe("i_s2u");
    expect(portNomme(sw2, "1/7")?.id).toBe("i_s27");
    expect(portNomme(sw2, "Gi1/0/48")).toBeUndefined();
    expect(portNomme(equipementDe(schema, "d_pc2") as never, "GigabitEthernet0")?.nom).toBe("eth0");
    expect(nomCompare("Coeur.lycee.local")).toBe(nomCompare("Cœur"));
    expect(equipementNomme(schema, "SW-Etage2")?.id).toBe("d_sw2");
    expect(equipementNomme(schema, undefined)).toBeUndefined();
    expect(prefixeDuMasque("255.255.255.0")).toBe(24);
    expect(prefixeDuMasque("255.255.255.255")).toBe(32);
    expect(prefixeDuMasque("255.0.255.0")).toBeUndefined();
    expect(prefixeDuMasque("x")).toBeUndefined();
    expect(dateLisible(MAINTENANT)).toBe("28/11/2026, 14:02");
  });

  it("devine le type d'un voisin inconnu", () => {
    const voisin = (capacites: string, plateforme?: string) => ({ nom: "x", local: "a", distant: "b", capacites, ...(plateforme ? { plateforme } : {}) });
    expect(typeDuVoisin(voisin("Trans-Bridge", "AIR-AP2802I"))).toBe("point-acces");
    expect(typeDuVoisin(voisin("Router Switch IGMP"))).toBe("switch");
    expect(typeDuVoisin(voisin("Router"))).toBe("routeur");
    expect(typeDuVoisin(voisin("Host Phone"))).toBe("telephone-ip");
    expect(typeDuVoisin(voisin("Host"))).toBe("pc");
    expect(typeDuVoisin(voisin(""))).toBe("generique");
  });
});

describe("importer les sorties dans le schéma (35B)", () => {
  const importer = (schema: Schema, cochees?: Set<string>) =>
    importerSorties(schema, lireSorties(SORTIES_ETAGE2), { cible: "d_sw2", page: "", cochees: cochees ?? null, maintenant: MAINTENANT });

  it("le compte rendu de la planche", () => {
    const bilan = importer(lycee());
    expect(bilan.nomEquipement).toBe("SW-Étage2");
    expect(bilan.creer).toEqual([{ cle: "voisin:ap-etage2", texte: "AP-Etage2 (borne Wi-Fi, 10.0.99.40), et son câble Gi1/0/12 ↔ Gi0" }]);
    expect(bilan.completer).toEqual([
      "SW-Étage2, nom d'hôte SW-Etage2, VLAN de 13 ports, 1 trunk, 13 ports ajoutés",
      "le câble Cœur 1/0/2 ↔ SW-Étage2 Gi1/0/25 : trunk, natif 99",
    ]);
    expect(bilan.vlans).toBe("10, 20, 30, 99 existent déjà ; leurs noms gardés");
    expect(bilan.configuration).toBe("running-config jointe, datée du 28/11/2026, 14:02");
    expect(bilan.regarder).toEqual([
      "« Coeur.lycee.local » est votre « Cœur » : même adresse 10.0.99.1",
      "2 ports prennent leur nom dans IOS (1/25 devient Gi1/0/25…)",
    ]);
  });

  it("« Garder » crée la borne et son câble, règle le trunk et les ports, sans rien d'autre à signaler", () => {
    const schema = lycee();
    importer(schema);
    const sw2 = equipementDe(schema, "d_sw2");
    const ap = schema.equipements.find((e) => e.nom === "AP-Etage2");
    if (!sw2 || !ap) throw new Error("équipements");
    expect(ap.type).toBe("point-acces");
    expect(ap.gestion?.adresse).toBe("10.0.99.40");
    expect(ap.reference).toBe("AIR-AP2802I-E-K9");
    const cable = schema.liens.find((l) => l.b.equipement === ap.id || l.a.equipement === ap.id);
    expect(cable && interfaceDe(schema, cable.a)?.nom).toBe("Gi1/0/12");
    expect(cable && interfaceDe(schema, cable.b)?.nom).toBe("Gi0");
    expect(sw2.interfaces.find((i) => i.nom === "Gi1/0/25")?.vlan).toEqual({ mode: "trunk", natif: 99, tagues: "10,20,30" });
    expect(sw2.interfaces.find((i) => i.nom === "Gi1/0/13")?.vlan).toEqual({ mode: "acces", acces: 20 });
    expect(sw2.nomHote).toBe("SW-Etage2");
    expect(schema.vlans).toHaveLength(4);
    expect(diagnostiquer(schema).filter((c) => c.niveau === "avertissement" && c.genre !== "vlan-differents")).toEqual([]);
  });

  it("un voisin décoché n'est pas créé ; un nouvel équipement prend le nom de l'invite", () => {
    const schema = lycee();
    importer(schema, new Set());
    expect(schema.equipements.some((e) => e.nom === "AP-Etage2")).toBe(false);
    expect(equipementDe(schema, "d_sw2")?.interfaces.some((i) => i.nom === "Gi1/0/12")).toBe(false);

    const autre = lycee();
    autre.equipements = autre.equipements.filter((e) => e.id !== "d_sw2");
    autre.liens = autre.liens.filter((l) => l.a.equipement !== "d_sw2" && l.b.equipement !== "d_sw2");
    const bilan = importerSorties(autre, lireSorties(SORTIES_ETAGE2), { cible: null, page: "", placer: (p) => ({ x: p.x + 1, y: p.y }) });
    expect(bilan.creer.map((c) => c.cle)).toEqual(["", "cable:coeur:Gi1/0/25", "voisin:ap-etage2"]);
    expect(bilan.creer[0]?.texte).toBe("SW-Etage2 (switch)");
    expect(bilan.creer[1]?.texte).toBe("le câble SW-Etage2 Gi1/0/25 ↔ Cœur 1/0/2");
    const cree = equipementDe(autre, bilan.equipement);
    expect(cree?.nom).toBe("SW-Etage2");
    expect(autre.liens.some((l) => l.a.equipement === cree?.id && l.b.equipement === "d_coeur")).toBe(true);
  });

  it("dit ce qui est déjà câblé ailleurs et ce qu'il laisse de côté", () => {
    const schema = lycee();
    const texte = `SW-Etage2#show cdp neighbors detail
-------------------------
Device ID: PC-Prof
Interface: GigabitEthernet1/0/25,  Port ID (outgoing port): eth0
-------------------------
Device ID: R-Lycée
Interface: GigabitEthernet1/0/30,  Port ID (outgoing port): g0/0
SW-Etage2#show ip route
Gateway of last resort is 10.0.99.254`;
    const bilan = importerSorties(schema, lireSorties(texte), { cible: "d_sw2", page: "" });
    expect(bilan.regarder).toEqual([
      "Gi1/0/25 est déjà câblé vers Cœur 1/0/2 ; PC-Prof y est annoncé",
      "R-Lycée g0/0 est déjà câblé ailleurs ; pas de câble vers SW-Étage2 Gi1/0/30",
      "Le port 1/25 devient Gi1/0/25, son nom dans IOS",
      "« show ip route » : pas lue, laissée de côté",
    ]);
    expect(bilan.vlans).toBeNull();
    expect(bilan.configuration).toBeNull();
  });
});
