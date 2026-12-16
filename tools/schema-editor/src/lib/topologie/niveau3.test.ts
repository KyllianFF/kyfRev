import { describe, expect, it } from "vitest";
import { correctionDe, premiereLibre } from "./corrections";
import { diagnostiquer, type GenreConstat } from "./diagnostic";
import { type Equipement, type Schema, schemaVide } from "./modele";
import { ajouterInterface, connecter, creerEquipement, relier } from "./operations";
import { alertesDuPlan, revueDe } from "./revue";

// La vérification de niveau 3 (rangée 52C) : cinq règles fixes lisent les adresses IPv4 déjà saisies, et proposent la
// correction. Rien n'est déduit d'un champ vide ; une adresse IPv6 est laissée sans avis.

let colonne = 0;
function poser(schema: Schema, type: string, nom: string): Equipement {
  const e = creerEquipement(schema, type, { x: 200 * colonne++, y: 0 });
  e.nom = nom;
  e.interfaces = [];
  return e;
}
/** Un port de plus, avec son adresse « a.b.c.d/p » (ou sans masque), et son VLAN d'accès s'il en a un. */
function port(schema: Schema, e: Equipement, adresse?: string, vlan?: number) {
  const i = ajouterInterface(schema, e.id);
  if (adresse) {
    const [ip = "", prefixe] = adresse.split("/");
    i.adresses = [{ adresse: ip, ...(prefixe ? { prefixe: Number(prefixe) } : {}) }];
  }
  if (vlan !== undefined) i.vlan = { mode: "acces", acces: vlan };
  return { equipement: e.id, interface: i.id };
}
const constats = (schema: Schema, genre: GenreConstat) => diagnostiquer(schema).filter((c) => c.genre === genre);
const adresseDe = (e: Equipement, rang = 0) => {
  const a = e.interfaces[rang]?.adresses[0];
  return a ? `${a.adresse}${a.prefixe !== undefined ? `/${a.prefixe}` : ""}` : "";
};

describe("adresse en double", () => {
  it("se compare nue : la gestion avec son masque et le port sans masque sont la même adresse", () => {
    const schema = schemaVide("Essai");
    const [a, b] = [poser(schema, "serveur", "SRV 1"), poser(schema, "nas", "Baie 1")];
    a.gestion = { adresse: "10.2.7.10/24" };
    port(schema, b, "10.2.7.10");
    const [constat] = constats(schema, "adresse-double");
    expect(constat).toMatchObject({
      message: "Adresse 10.2.7.10/24 utilisée par SRV 1, Baie 1.",
      objets: [a.id, b.id],
      paire: [a.id, b.id],
      adresses: [
        { objet: a.id, texte: "10.2.7.10/24" },
        { objet: b.id, texte: "10.2.7.10/24" },
      ],
    });
  });

  it("le même équipement redessiné sur une autre page n'est pas un doublon de lui-même", () => {
    const schema = schemaVide("Trois sites");
    const sur = (page: string, type: string, nom: string, adresse: string, mac?: string) => {
      const e = poser(schema, type, nom);
      e.page = page;
      const { interface: id } = port(schema, e, adresse);
      if (mac) (e.interfaces.find((i) => i.id === id) as Equipement["interfaces"][0]).macs = [mac];
      return e;
    };
    // L'opérateur, dessiné sur chacune des trois pages, avec la même adresse et la même MAC.
    const nuages = ["p1", "p2", "p3"].map((page) => sur(page, "internet", "Opérateur", "10.200.100.160", "00:11:22:33:44:55"));
    expect(constats(schema, "adresse-double")).toEqual([]);
    expect(constats(schema, "mac-double")).toEqual([]);
    // Un autre équipement à cette adresse reste un doublon, et l'opérateur n'y est nommé qu'une fois.
    const intrus = sur("p2", "serveur", "SRV 9", "10.200.100.160");
    expect(constats(schema, "adresse-double")).toMatchObject([{ message: "Adresse 10.200.100.160 utilisée par Opérateur, SRV 9.", objets: [(nuages[0] as Equipement).id, intrus.id] }]);
    // Deux homonymes sur la même page, ou d'un autre type : deux équipements, donc un doublon.
    const memePage = schemaVide("Une page");
    for (const nom of ["SW", "SW"]) port(memePage, poser(memePage, "switch", nom), "192.168.1.2/24");
    expect(constats(memePage, "adresse-double")).toHaveLength(1);
    const autreType = schemaVide("Deux types");
    const routeur = poser(autreType, "routeur", "CŒUR");
    routeur.page = "p2";
    port(autreType, routeur, "192.168.1.2/24");
    const commutateur = poser(autreType, "switch", "CŒUR");
    commutateur.page = "p1";
    port(autreType, commutateur, "192.168.1.2/24");
    expect(constats(autreType, "adresse-double")).toHaveLength(1);
  });

  it("dans deux VLAN distincts ce n'est pas un doublon ; dans le même, ou sans VLAN connu, si", () => {
    const schema = schemaVide("Essai");
    const [a, b, c] = [poser(schema, "pc", "PC 1"), poser(schema, "pc", "PC 2"), poser(schema, "pc", "PC 3")];
    port(schema, a, "192.168.1.5/24", 10);
    port(schema, b, "192.168.1.5/24", 20);
    expect(constats(schema, "adresse-double")).toEqual([]);
    port(schema, c, "192.168.1.5/24", 20);
    expect(constats(schema, "adresse-double")[0]?.objets).toEqual([b.id, c.id]);
    (c.interfaces[0] as Equipement["interfaces"][0]).vlan = undefined;
    expect(constats(schema, "adresse-double")[0]?.objets).toEqual([a.id, b.id, c.id]);
  });

  it("donne au second la première adresse libre, passerelles écartées, et une paire déclarée fait taire la règle", () => {
    const schema = schemaVide("Essai");
    const [a, b, c, d] = [poser(schema, "serveur", "SRV 1"), poser(schema, "nas", "Baie 1"), poser(schema, "serveur", "SRV 2"), poser(schema, "pc", "PC 1")];
    port(schema, a, "10.2.7.10/24");
    port(schema, b, "10.2.7.10/24");
    port(schema, c, "10.2.7.11/24");
    d.passerelle = "10.2.7.12";
    const correction = correctionDe(schema, "adresse-double", [a.id, b.id]);
    expect(correction).toMatchObject({ geste: "Donner 10.2.7.13 à Baie 1", fait: "Baie 1 passe en 10.2.7.13" });
    correction?.appliquer(schema);
    expect([adresseDe(b), constats(schema, "adresse-double").length]).toEqual(["10.2.7.13/24", 0]);

    (b.interfaces[0] as Equipement["interfaces"][0]).adresses = [{ adresse: "10.2.7.10", prefixe: 24 }];
    relier(schema, { genre: "haute-disponibilite", de: a.id, vers: b.id });
    expect(constats(schema, "adresse-double")).toEqual([]);
  });

  it("une adresse IPv6 en double se signale comme avant, sans autre avis", () => {
    const schema = schemaVide("Essai");
    const [a, b] = [poser(schema, "pc", "PC 1"), poser(schema, "pc", "PC 2")];
    port(schema, a, "fd00::1/64");
    port(schema, b, "fd00::1/64");
    expect(diagnostiquer(schema).filter((c) => c.niveau === "avertissement").map((c) => c.genre)).toEqual(["adresse-double"]);
  });
});

describe("un lien, deux sous-réseaux", () => {
  function routeurEtCoeur() {
    const schema = schemaVide("Essai");
    const [r, c1, c2] = [poser(schema, "routeur", "RTR-01"), poser(schema, "switch-coeur", "SwitchTST01"), poser(schema, "switch-coeur", "SwitchTST02")];
    const lien = connecter(schema, port(schema, r, "10.2.7.254/24"), port(schema, c1, "10.3.1.2/24"));
    connecter(schema, port(schema, r), port(schema, c2, "10.2.7.1/24"));
    return { schema, r, c1, c2, lien };
  }

  it("relève le câble dont les deux ports adressés n'ont pas de sous-réseau commun", () => {
    const { schema, r, c1, lien } = routeurEtCoeur();
    expect(constats(schema, "sous-reseaux")).toEqual([
      {
        niveau: "avertissement",
        genre: "sous-reseaux",
        message: "Un lien, deux sous-réseaux : RTR-01 en 10.2.7.254/24, SwitchTST01 en 10.3.1.2/24.",
        objets: [lien.id, r.id, c1.id],
        adresses: [
          { objet: r.id, texte: "10.2.7.254/24" },
          { objet: c1.id, texte: "10.3.1.2/24" },
        ],
      },
    ]);
  });

  it("aligne le bout minoritaire sur la première adresse libre de l'autre réseau", () => {
    const { schema, c1, lien } = routeurEtCoeur();
    const correction = correctionDe(schema, "sous-reseaux", [lien.id]);
    expect(correction).toMatchObject({ geste: "Passer SwitchTST01 en 10.2.7.2", fait: "SwitchTST01 passe en 10.2.7.2/24" });
    expect(correction?.lignes).toEqual([{ cle: "adresse", ou: `SwitchTST01 · ${c1.interfaces[0]?.nom}`, avant: "10.3.1.2/24", apres: "10.2.7.2/24", libre: true }]);
    correction?.appliquer(schema);
    expect([adresseDe(c1), constats(schema, "sous-reseaux").length]).toEqual(["10.2.7.2/24", 0]);
    expect(correctionDe(schema, "sous-reseaux", [lien.id])).toBeNull();
  });

  it("prend l'adresse écrite à la main quand elle se lit, et à égalité c'est le second bout qui bouge", () => {
    const schema = schemaVide("Essai");
    const [a, b] = [poser(schema, "routeur", "R1"), poser(schema, "routeur", "R2")];
    const lien = connecter(schema, port(schema, a, "10.0.0.1/30"), port(schema, b, "10.0.1.1/30"));
    expect(correctionDe(schema, "sous-reseaux", [lien.id])?.geste).toBe("Passer R2 en 10.0.0.2");
    correctionDe(schema, "sous-reseaux", [lien.id])?.appliquer(schema, { adresse: "illisible" });
    expect(adresseDe(b)).toBe("10.0.0.2/30");
    (b.interfaces[0] as Equipement["interfaces"][0]).adresses = [{ adresse: "10.0.1.1", prefixe: 30 }];
    correctionDe(schema, "sous-reseaux", [lien.id])?.appliquer(schema, { adresse: "10.0.0.2/29" });
    expect(adresseDe(b)).toBe("10.0.0.2/29");
  });

  it("ne dit rien d'un port sans adresse, d'un masque absent, d'un point à point ou de deux masques qui se contiennent", () => {
    const schema = schemaVide("Essai");
    const [a, b] = [poser(schema, "routeur", "R1"), poser(schema, "routeur", "R2")];
    connecter(schema, port(schema, a, "10.0.0.1/24"), port(schema, b));
    connecter(schema, port(schema, a, "10.0.1.1"), port(schema, b, "10.9.1.1/24"));
    connecter(schema, port(schema, a, "10.0.2.0/31"), port(schema, b, "10.9.2.1/31"));
    connecter(schema, port(schema, a, "10.0.3.1/16"), port(schema, b, "10.0.3.2/24"));
    expect(constats(schema, "sous-reseaux")).toEqual([]);
  });

  it("un réseau plein n'a pas de correction", () => {
    const schema = schemaVide("Essai");
    const [a, b, c] = [poser(schema, "routeur", "R1"), poser(schema, "routeur", "R2"), poser(schema, "routeur", "R3")];
    const lien = connecter(schema, port(schema, a, "10.0.0.1/30"), port(schema, b, "10.0.1.1/30"));
    port(schema, c, "10.0.0.2/30");
    port(schema, c, "10.0.0.5/30");
    expect(correctionDe(schema, "sous-reseaux", [lien.id])).toBeNull();
  });
});

describe("adresse réservée", () => {
  it("relève l'adresse du réseau et celle de diffusion, et donne la première adresse libre", () => {
    const schema = schemaVide("Essai");
    const [a, b, c] = [poser(schema, "serveur", "SRV 1"), poser(schema, "serveur", "SRV 2"), poser(schema, "serveur", "SRV 3")];
    port(schema, a, "10.2.7.0/24");
    port(schema, b, "10.2.7.255/24");
    port(schema, c, "10.2.7.1/24");
    expect(constats(schema, "adresse-reservee").map((x) => [x.message, x.objets, x.adresses])).toEqual([
      ["« SRV 1 » : 10.2.7.0/24 est l'adresse du réseau, elle ne se donne pas à une interface.", [a.id], [{ objet: a.id, texte: "10.2.7.0/24" }]],
      ["« SRV 2 » : 10.2.7.255/24 est l'adresse de diffusion, elle ne se donne pas à une interface.", [b.id], [{ objet: b.id, texte: "10.2.7.255/24" }]],
    ]);
    const correction = correctionDe(schema, "adresse-reservee", [a.id]);
    expect(correction).toMatchObject({ geste: "Donner 10.2.7.2 à SRV 1", fait: "SRV 1 passe en 10.2.7.2" });
    expect(correction?.lignes[0]).toMatchObject({ avant: "10.2.7.0/24", apres: "10.2.7.2/24", libre: true });
    correction?.appliquer(schema, { adresse: "10.2.7.9" });
    expect(adresseDe(a)).toBe("10.2.7.9/24");
    correctionDe(schema, "adresse-reservee", [b.id])?.appliquer(schema);
    expect([adresseDe(b), constats(schema, "adresse-reservee").length]).toEqual(["10.2.7.2/24", 0]);
    expect(correctionDe(schema, "adresse-reservee", [c.id])).toBeNull();
  });

  it("vaut aussi pour l'adresse de gestion ; un /31 n'a pas d'adresse réservée", () => {
    const schema = schemaVide("Essai");
    const [a, b] = [poser(schema, "switch", "SW 1"), poser(schema, "routeur", "R1")];
    a.gestion = { adresse: "192.168.5.255/24" };
    port(schema, b, "10.0.0.0/31");
    expect(constats(schema, "adresse-reservee").map((x) => x.objets)).toEqual([[a.id]]);
    correctionDe(schema, "adresse-reservee", [a.id])?.appliquer(schema);
    expect(a.gestion.adresse).toBe("192.168.5.1/24");
  });

  it("la première adresse libre : rien dans un réseau plein ou de point à point", () => {
    const schema = schemaVide("Essai");
    const a = poser(schema, "routeur", "R1");
    port(schema, a, "10.0.0.1/30");
    port(schema, a, "10.0.0.2/30");
    expect([premiereLibre(schema, "10.0.0.1", 30), premiereLibre(schema, "10.0.0.1", 31), premiereLibre(schema, "illisible", 24)]).toEqual([null, null, null]);
    expect(premiereLibre(schema, "10.0.0.77", 24)).toBe("10.0.0.3");
  });
});

describe("passerelle", () => {
  it("dans le réseau mais portée par personne : signalée quand un routeur y a une autre adresse", () => {
    const schema = schemaVide("Essai");
    const [pc, r] = [poser(schema, "pc", "PC 1"), poser(schema, "routeur", "R1")];
    port(schema, pc, "192.168.1.20/24");
    pc.passerelle = "192.168.1.1";
    // Aucun routeur dessiné dans ce réseau : la passerelle est peut-être hors du schéma, rien à dire.
    expect(constats(schema, "passerelle")).toEqual([]);
    port(schema, r, "192.168.1.254/24");
    expect(constats(schema, "passerelle")).toEqual([
      {
        niveau: "avertissement",
        genre: "passerelle",
        message: "« PC 1 » : passerelle 192.168.1.1 portée par aucun équipement du schéma.",
        objets: [pc.id],
        adresses: [{ objet: pc.id, texte: "passerelle 192.168.1.1" }],
      },
    ]);
    const correction = correctionDe(schema, "passerelle", [pc.id]);
    expect(correction?.geste).toBe("Mettre la passerelle 192.168.1.254");
    correction?.appliquer(schema);
    expect([pc.passerelle, constats(schema, "passerelle").length]).toEqual(["192.168.1.254", 0]);
  });

  it("portée par un équipement, même sans masque écrit : rien à dire ; hors du réseau, comme avant, avec son adresse", () => {
    const schema = schemaVide("Essai");
    const [pc, r, sw] = [poser(schema, "pc", "PC 1"), poser(schema, "routeur", "R1"), poser(schema, "switch", "SW 1")];
    port(schema, pc, "192.168.1.20/24");
    port(schema, r, "192.168.1.254/24");
    port(schema, sw, "192.168.1.1");
    pc.passerelle = "192.168.1.1";
    expect(constats(schema, "passerelle")).toEqual([]);
    pc.passerelle = "10.0.0.1";
    expect(constats(schema, "passerelle")[0]).toMatchObject({
      message: "« PC 1 » : passerelle 10.0.0.1 hors de son réseau 192.168.1.0/24.",
      adresses: [{ objet: pc.id, texte: "passerelle 10.0.0.1" }],
    });
  });
});

describe("masque, et ce que la revue écrit sur le plan", () => {
  it("le masque minoritaire porte son adresse, et son bouton dit l'équipement", () => {
    const schema = schemaVide("Essai");
    const [a, b, c, lto] = [poser(schema, "serveur", "SRV 1"), poser(schema, "serveur", "SRV 2"), poser(schema, "serveur", "SRV 3"), poser(schema, "serveur", "LTO 1")];
    port(schema, a, "10.2.7.10/24");
    port(schema, b, "10.2.7.11/24");
    port(schema, c, "10.2.7.12/24");
    port(schema, lto, "10.2.7.21/25");
    expect(constats(schema, "masque")[0]).toMatchObject({ objets: [lto.id], adresses: [{ objet: lto.id, texte: "10.2.7.21/25" }] });
    expect(correctionDe(schema, "masque", [lto.id])?.geste).toBe("Passer LTO 1 en /24");
  });

  it("la revue porte les adresses en cause, propose l'adresse virtuelle, et dit au plan quoi écrire et quoi épaissir", () => {
    const schema = schemaVide("Essai");
    const [r, c1, s1, s2] = [poser(schema, "routeur", "RTR-01"), poser(schema, "switch-coeur", "SwitchTST01"), poser(schema, "serveur", "SRV 1"), poser(schema, "nas", "Baie 1")];
    const lien = connecter(schema, port(schema, r, "10.2.7.254/24"), port(schema, c1, "10.3.1.2/24"));
    port(schema, s1, "10.2.7.10/24");
    port(schema, s2, "10.2.7.10/24");
    const points = revueDe(schema).points;
    const double = points.find((p) => p.genre === "adresse-double");
    const deux = points.find((p) => p.genre === "sous-reseaux");
    expect(double).toMatchObject({ famille: "coherence", virtuelle: [s1.id, s2.id], adresses: [{ objet: s1.id, texte: "10.2.7.10" }, { objet: s2.id, texte: "10.2.7.10" }] });
    expect(deux).toMatchObject({ famille: "coherence", cadrer: true, objets: [lien.id, r.id, c1.id] });
    expect(deux?.virtuelle).toBeUndefined();
    expect(deux?.detail).toContain("même sous-réseau");
    const alertes = alertesDuPlan(points);
    expect([...alertes.adresses]).toEqual([
      [s1.id, "10.2.7.10"],
      [s2.id, "10.2.7.10"],
      [r.id, "10.2.7.254/24"],
      [c1.id, "10.3.1.2/24"],
    ]);
    expect([...alertes.liens]).toEqual([lien.id]);
    expect(alertesDuPlan([])).toEqual({ adresses: new Map(), liens: new Set(), chemins: new Set(), cibles: new Set() });
  });
});
