import { describe, expect, it } from "vitest";
import {
  boiteDe,
  boiteEtiquette,
  cadreEtiquette,
  dessinerAvecChamps,
  dessinerSchema,
  type Etiquette,
  etiquettesDuBrin,
  mettreEnPage,
  occupationDuBloc,
} from "./dessin";
import { ecrireDrawio } from "./drawio";
import { placer } from "./etiquettes";
import { type Densite, type Equipement, type Lien, type Schema, schemaVide } from "./modele";
import { connecter, creerEquipement } from "./operations";
import { creerAgregat, ecrireConfigDuBout, suiteDe } from "./vlans";
import { vue } from "./vues";

// Des câbles parallèles sans agrégat entre deux mêmes équipements (rangée 45) : un badge par bout, écrit en
// plage ou en pile dans l'ordre où l'on voit les câbles, et une pilule par configuration.

function equipement(schema: Schema, id: string, nom: string, x: number, y: number, prefixe: string) {
  const e = creerEquipement(schema, "switch", { x, y });
  // Des identifiants fixes : l'ordre des câbles côte à côte en dépend, il ne doit rien au hasard.
  e.id = id;
  e.nom = nom;
  e.gestion = { adresse: `10.0.99.${id === "sw1" ? 1 : 2}/24` };
  e.interfaces.forEach((i, k) => {
    i.nom = `${prefixe}${k + 1}`;
    i.nomAuto = false;
  });
  return e;
}
const port = (e: Equipement, nom: string) => {
  const i = e.interfaces.find((x) => x.nom === nom);
  if (!i) throw new Error(`port ${nom} absent de ${e.nom}`);
  return { equipement: e.id, interface: i.id };
};

/** Un câble : son port sur SW 1, son port sur SW 2, sa configuration (« a:10 » accès, « t:999|100,101 » trunk, « » rien). */
type Cable = [string, string, string];
type Options = { vertical?: boolean; prefixe?: string; ecart?: number; densite?: Densite };

function construire(cables: Cable[], { vertical = false, prefixe = "1/", ecart = 520, densite }: Options = {}) {
  const s = schemaVide("Campus");
  s.vue = "physique";
  if (densite) s.affichage = { densite };
  s.vlans = [
    { id: "v10", numero: 10, nom: "Utilisateurs", couleur: "#2563eb", sousReseaux: [] },
    { id: "v20", numero: 20, nom: "Voix", couleur: "#b4530f", sousReseaux: [] },
  ];
  const a = equipement(s, "sw1", "SW 1", 0, 0, prefixe);
  const b = equipement(s, "sw2", "SW 2", vertical ? 0 : ecart, vertical ? ecart : 0, prefixe);
  const liens = cables.map(([pa, pb, config]) => {
    const lien = connecter(s, port(a, pa), port(b, pb));
    for (const bout of [lien.a, lien.b]) {
      if (config.startsWith("t:")) {
        const [natif, tagues] = config.slice(2).split("|");
        ecrireConfigDuBout(s, bout, { mode: "trunk", natif: Number(natif), tagues: tagues as string });
      } else if (config) ecrireConfigDuBout(s, bout, { mode: "acces", acces: Number(config.slice(2)) });
    }
    return lien;
  });
  return { s, a, b, liens };
}

const A10 = "a:10";
const TRUNK = "t:999|100,101";
const suite = (prefixe = "1/", config = A10): Cable[] => [1, 2, 3, 4].map((k) => [`${prefixe}${k}`, `${prefixe}${k}`, config]);
/** L'exemple de la demande : de haut en bas, SW 1 en 1/4, 1/1, 1/2, 1/3 et SW 2 en 1/4, 1/1, 1/3, 1/2. */
const CROISES: [string, string][] = [
  ["1/4", "1/4"],
  ["1/1", "1/1"],
  ["1/2", "1/3"],
  ["1/3", "1/2"],
];
const croises = (config = A10): Cable[] => CROISES.map(([a, b]) => [a, b, config]);
/** Trois configurations : accès 10 (câbles 1 et 2), trunk (câble 3), accès 20 (câble 4). */
const DIVERS: Cable[] = [
  ["1/4", "1/4", A10],
  ["1/1", "1/1", A10],
  ["1/2", "1/3", TRUNK],
  ["1/3", "1/2", "a:20"],
];

const page = (s: Schema, options: Parameters<typeof mettreEnPage>[4] = {}) =>
  mettreEnPage(s, vue("physique"), new Set(), undefined, options);
const toutes = (s: Schema) => [...page(s).etiquettes.values()].flat();
const badges = (s: Schema) => toutes(s).filter((e) => e.genre === "port");
const pilules = (s: Schema) => toutes(s).filter((e) => e.genre === "vlan");
const lignesDe = (e: Etiquette | undefined) => e?.lignes ?? [e?.texte];
const bout = (s: Schema, cle: "port-a" | "port-b") => badges(s).find((e) => e.cle === cle);
const croisent = (a: { x0: number; y0: number; x1: number; y1: number }, b: typeof a) =>
  a.x0 < b.x1 && b.x0 < a.x1 && a.y0 < b.y1 && b.y0 < a.y1;

describe("une suite de noms d'interfaces", () => {
  it("monte, descend, ou ni l'un ni l'autre", () => {
    expect(suiteDe(["1/1", "1/2", "1/3", "1/4"])).toBe("montante");
    expect(suiteDe(["G1/0/4", "G1/0/3"])).toBe("descendante");
    // Un trou, un autre préfixe, un nom sans numéro, un seul nom : pas une suite.
    expect(suiteDe(["1/1", "1/2", "1/4"])).toBeUndefined();
    expect(suiteDe(["1/1", "2/2"])).toBeUndefined();
    expect(suiteDe(["LAN", "WAN"])).toBeUndefined();
    expect(suiteDe(["1/1"])).toBeUndefined();
    expect(suiteDe(["1/4", "1/1", "1/2", "1/3"])).toBeUndefined();
  });
});

describe("câbles parallèles sans agrégat : un badge par bout (45A)", () => {
  it("des ports consécutifs dans l'ordre : une plage à chaque bout, une seule pilule sans préfixe", () => {
    const { s, liens } = construire(suite());
    expect(badges(s).map((e) => [e.cle, e.texte, e.lignes])).toEqual([
      ["port-a", "1/1–4 · 4×1G", undefined],
      ["port-b", "1/1–4 · 4×1G", undefined],
    ]);
    expect(pilules(s).map((e) => [e.texte, e.couleur])).toEqual([["Access · U 10", "#2563eb"]]);
    // Tout est porté par le premier câble ; les quatre sont du même faisceau, sans cercle.
    const mise = page(s);
    expect([...mise.etiquettes.keys()]).toEqual([liens[0]?.id]);
    expect(new Set(liens.map((l) => mise.paralleles.get(l.id))).size).toBe(1);
    expect(mise.paralleles.size).toBe(4);
    expect(mise.liens.some((l) => l.cercle)).toBe(false);
  });

  it("des noms longs, deux câbles seulement", () => {
    expect(badges(construire(suite("G1/0/", TRUNK), { prefixe: "G1/0/" }).s).map((e) => e.texte)).toEqual([
      "G1/0/1–4 · 4×1G",
      "G1/0/1–4 · 4×1G",
    ]);
    const deux = construire([
      ["1/1", "1/1", A10],
      ["1/2", "1/2", A10],
    ]).s;
    expect(badges(deux).map((e) => e.texte)).toEqual(["1/1–2 · 2×1G", "1/1–2 · 2×1G"]);
    expect(pilules(deux)).toHaveLength(1);
  });

  it("les badges et la pilule sont hors des câbles, hors des icônes et hors du bloc du nom et de l'adresse", () => {
    for (const cables of [suite(), croises(), DIVERS]) {
      const { s } = construire(cables);
      const mise = page(s);
      const hauteurs = mise.liens.map((l) => l.trace[0]?.y ?? 0);
      const [haut, bas] = [Math.min(...hauteurs), Math.max(...hauteurs)];
      const boites = toutes(s).map((e) => boiteEtiquette(e, 0));
      for (const b of boites) {
        expect(b.y1 < haut - 1 || b.y0 > bas + 1).toBe(true);
        for (const e of s.equipements) {
          expect(croisent(b, boiteDe(e, 0))).toBe(false);
          expect(croisent(b, occupationDuBloc(e, true))).toBe(false);
        }
      }
      // Aucune étiquette n'en recouvre une autre.
      for (const [i, x] of boites.entries()) for (const y of boites.slice(i + 1)) expect(croisent(x, y)).toBe(false);
    }
  });

  it("le badge part après le bord de l'équipement : il ne déborde pas sur son icône", () => {
    const { s, a, b } = construire(suite());
    const [gauche, droite] = [bout(s, "port-a"), bout(s, "port-b")].map((e) => boiteEtiquette(e as Etiquette, 0));
    expect(gauche?.x0).toBeGreaterThan(boiteDe(a, 0).x1);
    expect(droite?.x1).toBeLessThan(boiteDe(b, 0).x0);
  });
});

describe("ports croisés ou non consécutifs : une pile dans l'ordre des câbles (45B)", () => {
  it("l'exemple de la demande : les lignes suivent les câbles de haut en bas", () => {
    const { s, liens } = construire(croises());
    expect(bout(s, "port-a")?.lignes).toEqual(["1/4 · 1G", "1/1 · 1G", "1/2 · 1G", "1/3 · 1G"]);
    expect(bout(s, "port-b")?.lignes).toEqual(["1/4 · 1G", "1/1 · 1G", "1/3 · 1G", "1/2 · 1G"]);
    // Le texte, pour un lecteur d'écran : les mêmes ports, à la suite.
    expect(bout(s, "port-a")?.texte).toBe("1/4 · 1G, 1/1 · 1G, 1/2 · 1G, 1/3 · 1G");
    // C'est bien l'ordre qu'on voit : les câbles rangés par hauteur, et le port de chacun sur SW 1.
    const mise = page(s);
    const vus = [...mise.liens].sort((x, y) => (x.trace[0]?.y ?? 0) - (y.trace[0]?.y ?? 0)).map((l) => l.lien.id);
    const nomSur = (id: string, cote: "a" | "b") => {
      const lien = liens.find((l) => l.id === id) as Lien;
      return s.equipements.flatMap((e) => e.interfaces).find((i) => i.id === lien[cote].interface)?.nom;
    };
    expect(vus.map((id) => `${nomSur(id, "a")} · 1G`)).toEqual(bout(s, "port-a")?.lignes);
    expect(vus.map((id) => `${nomSur(id, "b")} · 1G`)).toEqual(bout(s, "port-b")?.lignes);
    // Les câbles ont tous la même configuration : une seule pilule, sans préfixe.
    expect(pilules(s).map((e) => e.texte)).toEqual(["Access · U 10"]);
  });

  it("un trou dans la suite : en pile aussi", () => {
    const { s } = construire([
      ["1/1", "1/1", A10],
      ["1/2", "1/2", A10],
      ["1/4", "1/4", A10],
    ]);
    expect(lignesDe(bout(s, "port-a"))).toEqual(["1/1 · 1G", "1/2 · 1G", "1/4 · 1G"]);
  });

  it("la pile est un seul cadre, une ligne de 12 px par câble, à côté du faisceau", () => {
    const { s } = construire(croises());
    const pile = bout(s, "port-a") as Etiquette;
    const cadre = cadreEtiquette(pile, 0);
    expect(cadre.y1 - cadre.y0).toBe(4 * 12 + 6);
    expect(cadre.x1 - cadre.x0).toBeCloseTo("1/4 · 1G".length * 10 * 0.58 + 10, 5);
    const svg = dessinerSchema(s, { vue: vue("physique") });
    expect(svg).toMatch(/<rect [^>]*height="54\.0" rx="8\.0"/);
    for (const ligne of ["1/4 · 1G", "1/1 · 1G", "1/2 · 1G", "1/3 · 1G"]) expect(svg).toContain(`>${ligne}</text>`);
    // L'image est cadrée assez large pour la pile entière.
    const [, y] = (/viewBox="([^"]+)"/.exec(svg)?.[1] ?? "").split(" ").map(Number);
    expect(y).toBeLessThanOrEqual(cadre.y0 - 8);
  });

  it("un faisceau vertical : la pile se lit de haut en bas comme les câbles de gauche à droite", () => {
    const { s, liens } = construire(croises(), { vertical: true, ecart: 330 });
    const mise = page(s);
    const vus = [...mise.liens].sort((x, y) => (x.trace[0]?.x ?? 0) - (y.trace[0]?.x ?? 0)).map((l) => l.lien.id);
    const nomSur = (id: string, cote: "a" | "b") => {
      const lien = liens.find((l) => l.id === id) as Lien;
      return s.equipements.flatMap((e) => e.interfaces).find((i) => i.id === lien[cote].interface)?.nom;
    };
    expect(bout(s, "port-a")?.lignes).toEqual(vus.map((id) => `${nomSur(id, "a")} · 1G`));
    expect(bout(s, "port-b")?.lignes).toEqual(vus.map((id) => `${nomSur(id, "b")} · 1G`));
    // Les piles sont à côté du faisceau, pas sur un câble, et sous le bloc du nom de SW 1.
    const xs = mise.liens.map((l) => l.trace[0]?.x ?? 0);
    for (const e of badges(s)) {
      const b = boiteEtiquette(e, 0);
      expect(b.x0 > Math.max(...xs) + 1 || b.x1 < Math.min(...xs) - 1).toBe(true);
      for (const eq of s.equipements) expect(croisent(b, occupationDuBloc(eq, true))).toBe(false);
    }
  });

  it("deux suites en sens inverse : celle qui descend s'écrit en pile (B2)", () => {
    const inverse = construire([1, 2, 3, 4].map((k) => [`1/${k}`, `1/${5 - k}`, A10] as Cable)).s;
    expect(lignesDe(bout(inverse, "port-a"))).toEqual(["1/1–4 · 4×1G"]);
    expect(lignesDe(bout(inverse, "port-b"))).toEqual(["1/4 · 1G", "1/3 · 1G", "1/2 · 1G", "1/1 · 1G"]);
    // Deux câbles qui se croisent : même règle.
    const deux = construire([
      ["1/1", "1/2", A10],
      ["1/2", "1/1", A10],
    ]).s;
    expect(lignesDe(bout(deux, "port-a"))).toEqual(["1/1–2 · 2×1G"]);
    expect(lignesDe(bout(deux, "port-b"))).toEqual(["1/2 · 1G", "1/1 · 1G"]);
  });

  it("les deux bouts descendent ensemble : rien n'est croisé, deux plages", () => {
    const { s } = construire([1, 2, 3, 4].map((k) => [`1/${5 - k}`, `1/${5 - k}`, A10] as Cable));
    expect(badges(s).map((e) => [e.texte, e.lignes])).toEqual([
      ["1/1–4 · 4×1G", undefined],
      ["1/1–4 · 4×1G", undefined],
    ]);
  });

  it("une suite qui descend face à un bout en désordre : elle reste une plage", () => {
    const { s } = construire([
      ["1/4", "1/4", A10],
      ["1/3", "1/1", A10],
      ["1/2", "1/3", A10],
      ["1/1", "1/2", A10],
    ]);
    expect(lignesDe(bout(s, "port-a"))).toEqual(["1/1–4 · 4×1G"]);
    expect(lignesDe(bout(s, "port-b"))).toEqual(["1/4 · 1G", "1/1 · 1G", "1/3 · 1G", "1/2 · 1G"]);
  });
});

describe("des configurations différentes : une pilule par configuration, avec ses ports (45C)", () => {
  it("l'exemple : accès 10 sur deux câbles, un trunk, un accès 20", () => {
    const { s, liens } = construire(DIVERS);
    expect(pilules(s).map((e) => [e.texte, e.couleur])).toEqual([
      ["1/1,4 : Access · U 10", "#2563eb"],
      ["1/2 ↔ 1/3 : Trunk · U 999 · T 100,101", undefined],
      ["1/3 ↔ 1/2 : Access · U 20", "#b4530f"],
    ]);
    // Les badges de bout restent regroupés.
    expect(bout(s, "port-a")?.lignes).toEqual(["1/4 · 1G", "1/1 · 1G", "1/2 · 1G", "1/3 · 1G"]);
    expect(bout(s, "port-b")?.lignes).toEqual(["1/4 · 1G", "1/1 · 1G", "1/3 · 1G", "1/2 · 1G"]);
    // Chaque pilule est au premier câble de sa configuration.
    const mise = page(s);
    expect(liens.map((l) => (mise.etiquettes.get(l.id) ?? []).filter((e) => e.cle === "vlan").length)).toEqual([1, 0, 1, 1]);
  });

  it("les pilules s'empilent à côté du faisceau, dans l'ordre des câbles, sans se toucher", () => {
    const { s } = construire(DIVERS);
    const mise = page(s);
    // Le haut du faisceau le long du trajet (ses bouts se posent sur l'icône, en éventail : 46A).
    const boites = pilules(s).map((e) => boiteEtiquette(e, 0));
    // De haut en bas comme les câbles, centrées l'une sous l'autre, 3 px entre deux, la dernière à 3 px du faisceau.
    expect(boites.map((b) => Math.round(b.y1 - b.y0))).toEqual([16, 16, 16]);
    // Du côté resté libre : au-dessus du faisceau ou, comme ici où les badges « port · débit » sont au-dessus, en dessous.
    const bas = Math.max(...mise.liens.map((l) => l.trace[1]?.y ?? 0));
    expect(boites.map((b) => Math.round(b.y0 - bas))).toEqual([3, 22, 41]);
    expect(new Set(pilules(s).map((e) => Math.round(e.x))).size).toBe(1);
  });

  it("des ports dans l'ordre : les préfixes sont des plages", () => {
    const { s } = construire([
      ["1/1", "1/1", A10],
      ["1/2", "1/2", A10],
      ["1/3", "1/3", TRUNK],
      ["1/4", "1/4", TRUNK],
    ]);
    expect(pilules(s).map((e) => e.texte)).toEqual(["1/1–2 : Access · U 10", "1/3–4 : Trunk · U 999 · T 100,101"]);
    expect(badges(s).map((e) => e.texte)).toEqual(["1/1–4 · 4×1G", "1/1–4 · 4×1G"]);
  });

  it("un seul câble a une configuration : sa pilule dit lequel", () => {
    const { s } = construire([
      ["1/1", "1/1", A10],
      ["1/2", "1/2", ""],
    ]);
    expect(pilules(s).map((e) => e.texte)).toEqual(["1/1 : Access · U 10"]);
  });

  it("plusieurs câbles croisés pour une même configuration : toutes leurs paires de ports", () => {
    const { s } = construire([
      ["1/1", "1/1", ""],
      ["1/2", "1/3", TRUNK],
      ["1/3", "1/2", TRUNK],
    ]);
    expect(pilules(s).map((e) => e.texte)).toEqual(["1/2 ↔ 1/3, 1/3 ↔ 1/2 : Trunk · U 999 · T 100,101"]);
  });

  it("une longue liste de VLAN se coupe, jamais les ports ; le titre garde tout", () => {
    const { s } = construire([
      ["1/1", "1/1", A10],
      ["1/2", "1/3", "t:1|10,20,30-40,50,60,70,80,90,100"],
    ]);
    const trunk = pilules(s).find((e) => e.texte.includes("Trunk"));
    expect(trunk).toMatchObject({
      texte: "1/2 ↔ 1/3 : Trunk · U 1 · T 10,20,30-40,50,…",
      titre: "1/2 ↔ 1/3 : Trunk · U 1 · T 10,20,30-40,50,60,70,80,90,100",
    });
  });

  it("un faisceau vertical : les pilules se suivent de haut en bas, toutes contre le faisceau", () => {
    const { s } = construire(DIVERS, { vertical: true, ecart: 420 });
    const mise = page(s);
    const droite = Math.max(...mise.liens.map((l) => l.trace[0]?.x ?? 0));
    const boites = pilules(s).map((e) => boiteEtiquette(e, 0));
    expect(boites).toHaveLength(3);
    expect(boites.map((b) => Math.round(b.x0 - droite))).toEqual([3, 3, 3]);
    const hauts = boites.map((b) => b.y0).sort((x, y) => x - y);
    expect(hauts.slice(1).map((y, i) => Math.round(y - (hauts[i] as number)))).toEqual([19, 19]);
  });

  it("en « Épuré » : pas de badge de port, et seul le trunk garde son badge court, avec ses ports", () => {
    const { s } = construire(DIVERS, { densite: "epure" });
    expect(toutes(s).map((e) => [e.cle, e.texte])).toEqual([["vlan", "1/2 ↔ 1/3 : Trunk"]]);
    // Tous en trunk, même avec des VLAN différents : un seul badge court, sans préfixe.
    const trunks = construire(
      [
        ["1/1", "1/1", TRUNK],
        ["1/2", "1/2", "t:1|30"],
      ],
      { densite: "epure" },
    ).s;
    expect(toutes(trunks).map((e) => e.texte)).toEqual(["Trunk"]);
  });

  it("dans l'éditeur, une pile qui manque de place attend le survol en entier ; une image l'écrit quand même", () => {
    const { s } = construire(DIVERS, { ecart: 150 });
    const editeur = page(s, { survol: true });
    const montrees = [...editeur.etiquettes.values()].flat().filter((e) => e.cle === "vlan");
    const serrees = [...editeur.auSurvol.values()].flat().filter((e) => e.cle === "vlan");
    expect([montrees.length, serrees.length]).toEqual([0, 3]);
    expect(pilules(s)).toHaveLength(3);
  });
});

describe("ce qui reste hors du faisceau", () => {
  it("un câble qui a son propre réglage « Libellés » garde ses étiquettes", () => {
    const { s, liens } = construire(suite());
    (liens[1] as Lien).libelles = "ports";
    const mise = page(s);
    expect(mise.paralleles.has(liens[1]?.id ?? "")).toBe(false);
    expect((mise.etiquettes.get(liens[1]?.id ?? "") ?? []).map((e) => [e.cle, e.texte])).toEqual([
      ["port-a", "1/2 · 1G"],
      ["port-b", "1/2 · 1G"],
      ["vlan", "Access · U 10"],
    ]);
    // Les trois autres forment le faisceau : 1/1, 1/3, 1/4 ne se suivent plus, ils s'écrivent en pile.
    expect(lignesDe(mise.etiquettes.get(liens[0]?.id ?? "")?.find((e) => e.cle === "port-a"))).toEqual(["1/1 · 1G", "1/3 · 1G", "1/4 · 1G"]);
  });

  it("un câble dont un port a été déplacé à la main garde ses étiquettes ; déplacer le badge du faisceau ne le défait pas", () => {
    const { s, liens } = construire(suite());
    placer(s, { genre: "lien", id: liens[2]?.id ?? "", cle: "port-a" }, { t: 0.2, x: 0, y: -40 });
    let mise = page(s);
    expect(mise.paralleles.has(liens[2]?.id ?? "")).toBe(false);
    expect(mise.paralleles.size).toBe(3);
    // Le badge du faisceau, lui, est au premier câble : placé à la main, il reste celui du faisceau.
    placer(s, { genre: "lien", id: liens[0]?.id ?? "", cle: "port-a" }, { t: 0.3, x: 0, y: -60 });
    mise = page(s);
    expect(mise.paralleles.size).toBe(3);
    const badge = mise.etiquettes.get(liens[0]?.id ?? "")?.find((e) => e.cle === "port-a");
    expect(lignesDe(badge)).toEqual(["1/1 · 1G", "1/2 · 1G", "1/4 · 1G"]);
    expect(badge?.ancre).toBeDefined();
  });

  it("une pilule déplacée à la main reste celle de sa configuration ; les autres gardent leur pile", () => {
    const { s, liens } = construire(DIVERS);
    placer(s, { genre: "lien", id: liens[2]?.id ?? "", cle: "vlan" }, { t: 0.5, x: 0, y: 70 });
    const mise = page(s);
    expect(mise.paralleles.size).toBe(4);
    const lus = [...mise.etiquettes.values()].flat().filter((e) => e.cle === "vlan");
    expect(lus.map((e) => e.texte).sort()).toEqual([
      "1/1,4 : Access · U 10",
      "1/2 ↔ 1/3 : Trunk · U 999 · T 100,101",
      "1/3 ↔ 1/2 : Access · U 20",
    ]);
    expect(lus.filter((e) => e.ancre).map((e) => e.texte)).toEqual(["1/2 ↔ 1/3 : Trunk · U 999 · T 100,101"]);
  });

  it("un agrégat garde son cercle et son nom ; un câble à point de passage reste seul", () => {
    const { s, liens } = construire(suite());
    creerAgregat(s, liens[0]?.id ?? "");
    (liens[3] as Lien).points = [{ x: 260, y: 120 }];
    const mise = page(s);
    // Restent deux câbles ordinaires côte à côte : eux seuls forment un faisceau de câbles parallèles.
    expect([...mise.paralleles.keys()]).toEqual([liens[1]?.id, liens[2]?.id]);
    expect(mise.liens.filter((l) => l.cercle).map((l) => l.lien.id)).toEqual([liens[0]?.id]);
    expect((mise.etiquettes.get(liens[1]?.id ?? "") ?? []).filter((e) => e.genre === "port").map((e) => e.texte)).toEqual([
      "1/2–3 · 2×1G",
      "1/2–3 · 2×1G",
    ]);
  });

  it("en révision, un port ou un VLAN caché est un champ par câble : le faisceau ne les regroupe pas", () => {
    const { s } = construire(croises());
    const interfaces = dessinerAvecChamps(s, { masque: { genres: ["interfaces"] } }).champs;
    expect(interfaces.filter((c) => c.genre === "interfaces").map((c) => c.valeur).sort()).toEqual(
      ["1/1", "1/1", "1/2", "1/2", "1/3", "1/3", "1/4", "1/4"].sort(),
    );
    const vlans = dessinerAvecChamps(construire(DIVERS).s, { masque: { genres: ["vlan"] } });
    expect(vlans.svg).not.toContain(" : Trunk");
    // Seuls les noms sont cachés : le faisceau reste regroupé.
    expect(dessinerAvecChamps(s, { masque: { genres: ["noms"] } }).svg).toContain('rx="8.0"');
    expect(page(s, { sansParalleles: true }).paralleles.size).toBe(0);
  });

  it("là où la vue ne montre pas les ports, pas de nom de port devant une pilule : chaque câble garde la sienne", () => {
    // Le mode simplifié ne montre aucune interface.
    const simple = mettreEnPage(construire(DIVERS).s, vue("simplifiee"), new Set());
    expect(simple.paralleles.size).toBe(0);
    const textes = [...simple.etiquettes.values()].flat().map((e) => e.texte);
    expect(textes.filter((t) => t.includes("U ")).sort()).toEqual([
      "Access · U 10",
      "Access · U 10",
      "Access · U 20",
      "Trunk · U 999 · T 100,101",
    ]);
    expect(textes.filter((t) => t.includes("1/"))).toEqual([]);
    // Le schéma masque ses ports, dans la vue physique : pareil.
    const { s } = construire(DIVERS);
    s.affichage = { ports: false };
    expect(page(s).paralleles.size).toBe(0);
    expect(badges(s)).toEqual([]);
    expect(pilules(s).map((e) => e.texte).sort()).toEqual([
      "Access · U 10",
      "Access · U 10",
      "Access · U 20",
      "Trunk · U 999 · T 100,101",
    ]);
  });
});

describe("un brin pris seul (45D)", () => {
  it("ses deux ports et sa configuration, sur lui", () => {
    const { s, liens } = construire(DIVERS);
    const mise = page(s);
    const brin = liens[2] as Lien;
    const trace = mise.liens.find((l) => l.lien.id === brin.id)?.trace ?? [];
    const siennes = etiquettesDuBrin(s, new Set(), mise, brin.id);
    expect(siennes.map((e) => [e.cle, e.texte, e.id])).toEqual([
      ["port-a", "1/2 · 1G", brin.id],
      ["port-b", "1/3 · 1G", brin.id],
      ["vlan", "Trunk · U 999 · T 100,101", brin.id],
    ]);
    // Sur le trajet du brin : son premier point, lui, est posé sur l'icône (46A).
    for (const e of siennes) expect(e.y).toBeCloseTo(trace[1]?.y ?? Number.NaN, 5);
    // Les ports près de leur bout, hors des icônes ; la configuration au milieu.
    const [a, b, vlan] = siennes as [Etiquette, Etiquette, Etiquette];
    expect(a.x).toBeLessThan(vlan.x);
    expect(vlan.x).toBeLessThan(b.x);
    for (const e of siennes) for (const eq of s.equipements) expect(croisent(boiteEtiquette(e, 0), boiteDe(eq, 0))).toBe(false);
  });

  it("rien pour un câble qui n'est pas d'un faisceau de câbles parallèles, ni quand le schéma masque les ports", () => {
    const seul = construire([["1/1", "1/1", A10]]);
    expect(etiquettesDuBrin(seul.s, new Set(), page(seul.s), seul.liens[0]?.id ?? "")).toEqual([]);
    expect(etiquettesDuBrin(seul.s, new Set(), page(seul.s), "inconnu")).toEqual([]);
    const { s, liens } = construire(DIVERS);
    s.affichage = { ports: false, vlans: false };
    expect(etiquettesDuBrin(s, new Set(), page(s), liens[2]?.id ?? "")).toEqual([]);
  });
});

describe("draw.io : la pile de ports", () => {
  it("s'écrit sur plusieurs lignes, à sa taille, avec ses coins de 8 px", () => {
    const { s, liens } = construire(croises());
    const fichier = ecrireDrawio(s, "kyfrev", vue("physique"));
    const cellule = new RegExp(`<object id="${liens[0]?.id}-port-a" label="([^"]*)"[^>]*><mxCell style="([^"]*)"[^>]*><mxGeometry [^>]*height="([^"]*)"`).exec(fichier);
    expect(cellule?.[1]).toBe("1/4 · 1G&#10;1/1 · 1G&#10;1/2 · 1G&#10;1/3 · 1G");
    expect(cellule?.[2]).toContain("absoluteArcSize=1;arcSize=16;");
    expect(Number(cellule?.[3])).toBe(54);
    // Une pilule sur une ligne garde ses bouts ronds.
    expect(new RegExp(`<object id="${liens[0]?.id}-vlan" label="Access · U 10"[^>]*><mxCell style="rounded=1;arcSize=50;`).test(fichier)).toBe(true);
  });
});
