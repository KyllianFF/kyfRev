import { describe, expect, it } from "vitest";
import { cheminArrondi, pontsDesTraces } from "./arrondi";
import { dessinerSchema, mettreEnPage } from "./dessin";
import { vue } from "./vues";
import { schemaVide } from "./modele";
import { ajouterInterface, connecter, creerEquipement } from "./operations";

// Les câbles à angle (57A) : coins arrondis, et un pont là où l'horizontal enjambe le vertical.

const p = (x: number, y: number) => ({ x, y });

describe("le chemin d'un câble à angle", () => {
  it("arrondit chaque coin, et laisse droits les bouts", () => {
    const d = cheminArrondi([p(0, 0), p(0, 100), p(200, 100), p(200, 200)]);
    expect(d).toBe("M0.0 0.0 L0.0 92.0 Q0.0 100.0 8.0 100.0 L192.0 100.0 Q200.0 100.0 200.0 108.0 L200.0 200.0");
  });

  it("réduit le rayon quand un segment est court, et se passe de coin sur un tracé droit", () => {
    expect(cheminArrondi([p(0, 0), p(0, 6), p(100, 6)])).toBe("M0.0 0.0 L0.0 3.0 Q0.0 6.0 3.0 6.0 L100.0 6.0");
    expect(cheminArrondi([p(0, 0), p(50, 80)])).toBe("M0.0 0.0 L50.0 80.0");
    expect(cheminArrondi([])).toBe("");
  });

  it("fait un pont sur l'horizontal, dans le sens du tracé, et pas trop près d'un coin", () => {
    const versLaDroite = cheminArrondi([p(0, 50), p(200, 50)], [p(100, 50)]);
    expect(versLaDroite).toBe("M0.0 50.0 L94.0 50.0 A6 6 0 0 1 106.0 50.0 L200.0 50.0");
    const versLaGauche = cheminArrondi([p(200, 50), p(0, 50)], [p(100, 50)]);
    expect(versLaGauche).toBe("M200.0 50.0 L106.0 50.0 A6 6 0 0 0 94.0 50.0 L0.0 50.0");
    // À moins de 14 px d'un bout : pas de pont.
    expect(cheminArrondi([p(0, 50), p(200, 50)], [p(10, 50), p(195, 50)])).toBe("M0.0 50.0 L200.0 50.0");
    // Deux ponts qui se toucheraient : un seul.
    expect(cheminArrondi([p(0, 50), p(200, 50)], [p(100, 50), p(108, 50)]).match(/A6 6/g)).toHaveLength(1);
  });
});

describe("les ponts entre tracés", () => {
  it("un seul pont par croisement, sur le tracé horizontal", () => {
    const horizontalT = [p(0, 50), p(200, 50)];
    const verticalT = [p(100, 0), p(100, 100)];
    expect(pontsDesTraces([horizontalT, verticalT])).toEqual([[p(100, 50)], []]);
  });

  it("pas de pont quand l'autre s'arrête là, ni entre les brins d'un même câble, ni avec un tracé en biais", () => {
    // Un T : le vertical finit sur l'horizontal.
    expect(pontsDesTraces([[p(0, 50), p(200, 50)], [p(100, 0), p(100, 52)]])).toEqual([[], []]);
    // Deux brins du même câble.
    expect(pontsDesTraces([[p(0, 50), p(200, 50)], [p(100, 0), p(100, 100)]], [0, 0])).toEqual([[], []]);
    // Un câble droit, en biais : X1, pas de pont.
    expect(pontsDesTraces([[p(0, 50), p(200, 50)], [p(80, 0), p(120, 100)]])).toEqual([[], []]);
  });
});

describe("sur un schéma", () => {
  const croise = (coudes: boolean) => {
    const schema = schemaVide("Croisement");
    schema.cablesCoudes = coudes;
    const [a, b, c, d] = [
      creerEquipement(schema, "switch", { x: 0, y: 0 }),
      creerEquipement(schema, "switch", { x: 400, y: 300 }),
      creerEquipement(schema, "switch", { x: 400, y: 0 }),
      creerEquipement(schema, "switch", { x: 0, y: 300 }),
    ];
    for (const [x, y] of [[a, b], [c, d]] as const) {
      connecter(schema, { equipement: x.id, interface: ajouterInterface(schema, x.id).id }, { equipement: y.id, interface: ajouterInterface(schema, y.id).id });
    }
    return schema;
  };

  it("les câbles à angle portent leur chemin arrondi, les câbles droits non", () => {
    const angle = mettreEnPage(croise(true), vue("physique"), new Set());
    expect(angle.liens.every((l) => l.chemins?.length === 1 && (l.chemins[0] ?? "").includes("Q"))).toBe(true);
    const droit = mettreEnPage(croise(false), vue("physique"), new Set());
    expect(droit.liens.every((l) => l.chemins === undefined)).toBe(true);
    expect(dessinerSchema(croise(false))).not.toMatch(/ A6 6 /);
  });

  it("le dessin exporté porte les mêmes coins", () => {
    expect(dessinerSchema(croise(true))).toMatch(/ Q[\d.-]+ [\d.-]+ [\d.-]+ [\d.-]+/);
  });
});
