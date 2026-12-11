import { describe, expect, it } from "vitest";
import type { Equipement } from "./modele";
import { dispositionDe, nomReconnu, placer, reconnaitre, TOPOLOGIES } from "./topologies";

// Les dix topologies du métier, reconnues aux câbles, et les dispositions qui ne sont pas la hiérarchie.

const eq = (id: string, x = 0, y = 0): Equipement => ({ id, nom: id, type: "switch", position: { x, y }, interfaces: [] }) as unknown as Equipement;
const niveau = (e: Equipement) => (e.id.startsWith("c") ? 2 : e.id.startsWith("r") ? 1 : 3);
const lire = (noms: string, cables: string) =>
  reconnaitre(
    noms.split(" ").map((n) => eq(n)),
    cables.split(" ").map((c) => c.split("-") as [string, string]),
    niveau,
  );

describe("reconnaître une topologie", () => {
  it("nomme les dix topologies du métier", () => {
    expect(TOPOLOGIES.map((t) => t.nom)).toEqual(["Point à point", "Ligne", "Bus", "Anneau", "Étoile", "Étoile étendue", "Arbre", "Maillage partiel", "Maillage complet", "Hybride"]);
  });

  it("reconnaît les formes simples", () => {
    expect(lire("a b", "a-b")?.topologie).toBe("point-a-point");
    expect(lire("a b d e", "a-b b-d d-e")?.topologie).toBe("ligne");
    expect(lire("a b d e", "a-b b-d d-e e-a")?.topologie).toBe("anneau");
    expect(lire("h a b d e", "h-a h-b h-d h-e")?.topologie).toBe("etoile");
    expect(lire("a b d e", "a-b a-d a-e b-d b-e d-e")?.topologie).toBe("maillage-complet");
    expect(lire("a b d e", "a-b b-d d-e e-a a-d")?.topologie).toBe("maillage-partiel");
  });

  it("distingue le bus, l'étoile étendue et l'arbre parmi les arbres", () => {
    // Une dorsale de trois switches, des postes sur chacun.
    expect(lire("s1 s2 s3 p1 p2 p3 p4", "s1-s2 s2-s3 s1-p1 s2-p2 s3-p3 s3-p4")?.topologie).toBe("bus");
    // Un centre, trois switches, leurs postes.
    expect(lire("h s1 s2 s3 p1 p2 p3", "h-s1 h-s2 h-s3 s1-p1 s2-p2 s3-p3")?.topologie).toBe("etoile-etendue");
    // Trois niveaux sous la racine, et des branches qui se ramifient.
    expect(lire("r d1 d2 a1 a2 a3 a4 p1 p2 p3 p4", "r-d1 r-d2 d1-a1 d1-a2 d2-a3 d2-a4 a1-p1 a2-p2 a3-p3 a4-p4")?.topologie).toBe("arbre");
  });

  it("voit un hybride dans un réseau au cœur doublé, et dit sa forme de base", () => {
    // Un routeur, deux cœurs, quatre switches et deux serveurs reliés aux deux cœurs, un hyperviseur sur les serveurs.
    const cables = ["net-r", "r-c1", "r-c2", ...["s1", "s2", "s3", "s4", "v1", "v2"].flatMap((s) => [`${s}-c1`, `${s}-c2`]), "h-v1", "h-v2"].join(" ");
    const reconnue = lire("net r c1 c2 s1 s2 s3 s4 v1 v2 h", cables);
    expect(reconnue).toMatchObject({ topologie: "hybride", base: "etoile-etendue" });
    expect(reconnue?.pourquoi).toContain("doublés");
    expect(nomReconnu(reconnue as NonNullable<typeof reconnue>)).toBe("Hybride (étoile étendue, équipements doublés)");
    expect(dispositionDe("hybride")).toBe("hierarchie");
    // Un anneau avec un équipement en bout : un maillage et un arbre à la fois.
    const queue = lire("a b d e g f", "a-b b-d d-e e-g g-a a-f");
    expect(queue).toMatchObject({ topologie: "hybride", base: "maillage-partiel" });
    expect(nomReconnu(queue as NonNullable<typeof queue>)).toBe("Hybride (maillage partiel et arbre)");
  });

  it("ne juge que la partie reliée, et ne dit rien d'un équipement seul", () => {
    expect(lire("a b d seul", "a-b b-d")?.topologie).toBe("ligne");
    expect(lire("a b", "a-a")).toBeNull();
    expect(lire("a", "a-b")).toBeNull();
  });

  it("donne à chaque topologie sa disposition", () => {
    expect(["etoile", "anneau", "ligne", "bus", "point-a-point", "maillage-complet", "maillage-partiel", "arbre", "etoile-etendue", "hybride"].map((t) => dispositionDe(t as never))).toEqual([
      "etoile", "anneau", "ligne", "ligne", "ligne", "maillage", "maillage", "hierarchie", "hierarchie", "hierarchie",
    ]);
  });
});

describe("placer hors de la hiérarchie", () => {
  const cables = (texte: string) => texte.split(" ").map((c) => c.split("-") as [string, string]);
  const amont = () => 0;

  it("met le moyeu d'une étoile au centre, les autres en cercle à égale distance", () => {
    const libres = ["h", "a", "b", "d", "e"].map((n, k) => eq(n, k * 100, 0));
    const places = placer("etoile", libres, cables("h-a h-b h-d h-e"), amont);
    const centre = places.get("h") as { x: number; y: number };
    expect(centre).toEqual({ x: 200, y: 0 });
    const rayons = ["a", "b", "d", "e"].map((n) => Math.round(Math.hypot((places.get(n)?.x ?? 0) - centre.x, (places.get(n)?.y ?? 0) - centre.y)));
    expect(new Set(rayons)).toEqual(new Set([170]));
  });

  it("pose un anneau dans l'ordre de sa boucle : deux voisins de câble sont voisins sur le cercle", () => {
    const libres = ["a", "d", "b", "e", "f", "g"].map((n, k) => eq(n, k * 10, 0));
    const places = placer("anneau", libres, cables("a-b b-d d-e e-f f-g g-a"), amont);
    const d = (x: string, y: string) => Math.hypot((places.get(x)?.x ?? 0) - (places.get(y)?.x ?? 0), (places.get(x)?.y ?? 0) - (places.get(y)?.y ?? 0));
    const cote = d("a", "b");
    for (const [x, y] of cables("b-d d-e e-f f-g g-a")) expect(Math.abs(d(x, y) - cote)).toBeLessThan(3);
    expect(placer("maillage", libres, cables("a-b b-d d-e e-f f-g g-a a-d"), amont).size).toBe(6);
  });

  it("étire une ligne à l'horizontale, dans l'ordre de la chaîne", () => {
    const libres = ["b", "a", "e", "d"].map((n, k) => eq(n, k * 10, 50));
    const places = placer("ligne", libres, cables("a-b b-d d-e"), amont);
    const ordre = [...places].sort((x, y) => x[1].x - y[1].x).map(([id]) => id);
    expect([ordre.join(""), [...ordre].reverse().join("")]).toContain("abde");
    expect(new Set([...places.values()].map((p) => p.y)).size).toBe(1);
  });

  it("pose un bus : la dorsale en haut, chaque branché sous son switch, le reste à part", () => {
    const libres = ["s1", "s2", "s3", "p1", "p2", "p3", "p4", "seul"].map((n, k) => eq(n, k * 10, 0));
    const places = placer("ligne", libres, cables("s1-s2 s2-s3 s1-p1 s2-p2 s3-p3 s3-p4"), amont);
    const y = (n: string) => places.get(n)?.y ?? 0;
    const x = (n: string) => places.get(n)?.x ?? 0;
    expect(new Set(["s1", "s2", "s3"].map(y)).size).toBe(1);
    expect(["p1", "p2", "p3", "p4"].map((n) => y(n) - y("s1"))).toEqual([150, 150, 150, 150]);
    expect(x("p1")).toBe(x("s1"));
    expect((x("p3") + x("p4")) / 2).toBe(x("s3"));
    expect(y("seul") - y("s1")).toBe(300);
  });
});
