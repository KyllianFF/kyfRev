import { describe, expect, it } from "vitest";
import { type Schema, schemaVide } from "./modele";
import { ajouterInterface, connecter, creerEquipement } from "./operations";
import { cartesDuRelais, couvertureDe, traficDe } from "./trafic";

// Le plan de la planche 58A : deux pare-feu, deux cœurs, trois switchs, un NAS branché sur un seul cœur.
function site() {
  const schema = schemaVide("Site");
  const pose = (type: string, nom: string) => {
    const e = creerEquipement(schema, type, { x: 0, y: 0 });
    e.nom = nom;
    return e;
  };
  const e = {
    net: pose("internet", "Internet"),
    fw1: pose("pare-feu", "FW-1"),
    fw2: pose("pare-feu", "FW-2"),
    c1: pose("switch-coeur", "CŒUR-1"),
    c2: pose("switch-coeur", "CŒUR-2"),
    nas: pose("nas", "NAS"),
    a: pose("switch", "SW-A"),
    b: pose("switch", "SW-B"),
    c: pose("switch", "SW-C"),
  };
  const cable = (x: { id: string }, y: { id: string }) =>
    connecter(schema, { equipement: x.id, interface: ajouterInterface(schema, x.id).id }, { equipement: y.id, interface: ajouterInterface(schema, y.id).id }).id;
  const k = {
    i1: cable(e.net, e.fw1),
    i2: cable(e.net, e.fw2),
    f1: cable(e.fw1, e.c1),
    f2: cable(e.fw2, e.c2),
    x: cable(e.c1, e.c2),
    a1: cable(e.c1, e.a),
    a2: cable(e.c2, e.a),
    b1: cable(e.c1, e.b),
    b2: cable(e.c2, e.b),
    c2: cable(e.c2, e.c),
    n1: cable(e.c1, e.nas),
  };
  return { schema, e, k };
}
const noms = (schema: Schema, ids: Iterable<string>) => [...ids].map((id) => schema.equipements.find((x) => x.id === id)?.nom);

describe("le trafic de tous les jours", () => {
  it("prend le plus court chemin vers l'extérieur, et laisse les câbles doublés en secours", () => {
    const { schema, e, k } = site();
    const t = traficDe(schema);
    expect(new Set(t.sens.keys())).toEqual(new Set([k.i1, k.i2, k.f1, k.f2, k.a1, k.b1, k.c2, k.n1]));
    expect(t.secours).toEqual(new Set([k.x, k.a2, k.b2]));
    // Le sens : vers le bout du côté de l'extérieur.
    expect([t.sens.get(k.a1), t.sens.get(k.f1), t.sens.get(k.i1)]).toEqual([e.c1.id, e.fw1.id, e.net.id]);
    expect([t.relayes, [...t.relais]]).toEqual([[], []]);
    expect(t.sansRepere).toBe(false);
  });

  it("sans extérieur, va vers le cœur ; sans cœur non plus, ne montre rien", () => {
    const schema = schemaVide("Deux PC");
    const [p1, p2] = [creerEquipement(schema, "pc", { x: 0, y: 0 }), creerEquipement(schema, "pc", { x: 100, y: 0 })];
    connecter(schema, { equipement: p1.id, interface: ajouterInterface(schema, p1.id).id }, { equipement: p2.id, interface: ajouterInterface(schema, p2.id).id });
    const t = traficDe(schema);
    expect([t.sansRepere, t.sens.size, t.secours.size]).toEqual([true, 0, 0]);
  });
});

describe("le relais après une panne", () => {
  it("CŒUR-1 tombe : SW-A et SW-B passent par CŒUR-2, SW-C ne change pas, le NAS n'a plus de chemin", () => {
    const { schema, e, k } = site();
    const t = traficDe(schema, [e.c1.id]);
    expect(noms(schema, t.relayes.map((r) => r.id))).toEqual(["SW-A", "SW-B"]);
    expect(noms(schema, t.relais)).toEqual(["CŒUR-2"]);
    expect(noms(schema, t.relayes.map((r) => r.avant))).toEqual(["CŒUR-1", "CŒUR-1"]);
    expect(noms(schema, t.relayes[0]?.chemin.equipements ?? [])).toEqual(["SW-A", "CŒUR-2", "FW-2", "Internet"]);
    expect(noms(schema, t.inchanges)).toEqual(["FW-1", "FW-2", "CŒUR-2", "SW-C"]);
    expect(new Set(t.sens.keys())).toEqual(new Set([k.i1, k.i2, k.f2, k.a2, k.b2, k.c2]));
    // Un câble d'un équipement tombé n'est ni chemin ni secours.
    expect([t.sens.has(k.x), t.secours.has(k.x), t.sens.has(k.n1), t.secours.size]).toEqual([false, false, false, 0]);
  });

  it("un câble coupé seul : le relais se fait par le câble doublé", () => {
    const { schema, e, k } = site();
    const t = traficDe(schema, [k.a1]);
    expect(noms(schema, t.relayes.map((r) => r.id))).toEqual(["SW-A"]);
    expect(noms(schema, t.relais)).toEqual(["CŒUR-2"]);
    expect(t.sens.get(k.a2)).toBe(e.c2.id);
  });

  it("écrit les cartes du tiroir : relayés avec leur chemin, puis inchangés", () => {
    const { schema, e } = site();
    const cartes = cartesDuRelais(schema, traficDe(schema, [e.c1.id]), [e.c1.id]);
    expect(cartes.map((c) => [c.genre, c.nombre, c.titre, c.detail, c.chemin])).toEqual([
      ["relayes", 2, "SW-A, SW-B : relayés", "Passaient par CŒUR-1, passent par CŒUR-2.", "SW-A → CŒUR-2 → FW-2 → Internet"],
      ["inchanges", 4, "FW-1, FW-2, CŒUR-2 et 1 autre : inchangés", "Leur chemin ne passait pas par CŒUR-1.", undefined],
    ]);
    expect(noms(schema, cartes[0]?.objets ?? [])).toEqual(["SW-A", "SW-B", "CŒUR-2"]);
    // Sans panne : ni relayé, ni carte.
    expect(cartesDuRelais(schema, traficDe(schema), [])).toEqual([]);
    const seul = cartesDuRelais(schema, traficDe(schema, [schema.liens[5]?.id ?? ""]), [schema.liens[5]?.id ?? ""]);
    expect([seul[0]?.titre, seul[0]?.detail, seul[1]?.detail.endsWith("par ce câble.")]).toEqual(["SW-A : relayé", "Passait par CŒUR-1, passe par CŒUR-2.", true]);
  });

  it("dit ce qui couvrirait un équipement qui n'a qu'un câble", () => {
    const { schema, e } = site();
    expect(couvertureDe(schema, e.nas.id)).toBe("Un seul câble, vers CŒUR-1 : un second, vers un autre équipement, le couvrirait.");
    expect(couvertureDe(schema, e.a.id)).toBeNull();
  });
});

describe("la flèche fixe du trafic", () => {
  it("pointe dans le sens du trafic, au milieu du dernier segment parcouru", async () => {
    const { flecheDuTrafic } = await import("./trafic");
    const trace = [{ x: 0, y: 0 }, { x: 0, y: 100 }, { x: 200, y: 100 }];
    // Vers la fin : dernier segment horizontal, pointe à droite.
    expect(flecheDuTrafic(trace, true)).toBe("M105.0 100.0L95.0 105.0L95.0 95.0Z");
    // Vers le début : le dernier segment parcouru est le premier du tracé, pointe vers le haut.
    expect(flecheDuTrafic(trace, false)).toBe("M0.0 45.0L5.0 55.0L-5.0 55.0Z");
    expect(flecheDuTrafic([{ x: 3, y: 3 }], true)).toBe("");
    expect(flecheDuTrafic([{ x: 3, y: 3 }, { x: 3, y: 3 }], true)).toBe("");
  });
});
