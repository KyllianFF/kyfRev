import { describe, expect, it } from "vitest";
import { ecrireSchema, IGNORES_REVUE_MAX, lireIgnores, lireSchema } from "./format";
import { type Equipement, type Schema, schemaVide } from "./modele";
import { connecter, creerEquipement } from "./operations";
import {
  appliquerDisposition,
  cleAssistant,
  type ConstatAssistant,
  decrireSchema,
  ignorer,
  numerosDuPlan,
  parFamille,
  pointsCalcules,
  proposerDisposition,
  retablir,
  revueDe,
  seCroisent,
  texteDeLaDisposition,
} from "./revue";

// La revue d'un schéma (rangée 47C) : ce que l'éditeur calcule seul, ce qui part à l'assistant, et la disposition rangée.

function equipement(schema: Schema, type: string, nom: string, x: number, y: number, adresse = ""): Equipement {
  const e = creerEquipement(schema, type, { x, y });
  e.nom = nom;
  if (adresse) e.gestion = { adresse };
  return e;
}
const port = (e: Equipement, rang = 0) => ({ equipement: e.id, interface: (e.interfaces[rang] as { id: string }).id });

/** Un petit réseau : un routeur, deux switches, deux postes ; les câbles des postes se croisent. */
function reseau() {
  const schema = schemaVide("Siège");
  const r1 = equipement(schema, "routeur", "R1", 400, 0, "192.168.1.1/24");
  const sw1 = equipement(schema, "switch", "SW1", 200, 200, "192.168.1.2/24");
  const sw2 = equipement(schema, "switch", "SW2", 600, 200, "192.168.1.2/24");
  const pc1 = equipement(schema, "poste", "PC1", 600, 400);
  const pc2 = equipement(schema, "poste", "PC2", 200, 400);
  const liens = [
    connecter(schema, port(r1, 0), port(sw1, 0)),
    connecter(schema, port(r1, 1), port(sw2, 0)),
    connecter(schema, port(sw1, 1), port(pc1, 0)),
    connecter(schema, port(sw2, 1), port(pc2, 0)),
  ];
  return { schema, r1, sw1, sw2, pc1, pc2, liens };
}

describe("ce que l'éditeur calcule seul", () => {
  it("relève une adresse en double et des câbles qui se croisent, chacun sous une clé stable", () => {
    const { schema, sw1, sw2, liens } = reseau();
    const points = pointsCalcules(schema);
    const double = points.find((p) => p.cle.startsWith("calcul:adresse-double"));
    expect(double).toMatchObject({ famille: "coherence", objets: [sw1.id, sw2.id], corriger: sw1.id, source: "calcul" });
    expect(double?.titre).toBe("Adresse 192.168.1.2/24 utilisée par SW1, SW2");
    expect(double?.detail).not.toBe("");
    const croisement = points.find((p) => p.cle.startsWith("calcul:croisement|"));
    expect(croisement).toMatchObject({ famille: "lisibilite", objets: [liens[2]?.id, liens[3]?.id] });
    expect(croisement?.corriger).toBeUndefined();
    expect(pointsCalcules(schema).map((p) => p.cle)).toEqual(points.map((p) => p.cle));
    expect(parFamille(points)).toEqual({ securite: 0, coherence: 1, lisibilite: 1 });
  });

  it("relève deux équipements l'un sur l'autre, sur la même page seulement", () => {
    const schema = schemaVide();
    const a = equipement(schema, "switch", "A", 100, 100);
    const b = equipement(schema, "switch", "B", 110, 105);
    equipement(schema, "switch", "C", 400, 100);
    expect(pointsCalcules(schema).map((p) => p.titre)).toEqual(["« A » et « B » se chevauchent"]);
    schema.pages = [{ id: "p1", nom: "Étage 1" }, { id: "p2", nom: "Étage 2" }];
    a.page = "p1";
    b.page = "p2";
    expect(pointsCalcules(schema)).toEqual([]);
  });

  it("résume un plan emmêlé en un seul point", () => {
    const schema = schemaVide();
    const hauts = [0, 1, 2, 3, 4].map((k) => equipement(schema, "switch", `H${k}`, k * 200, 0));
    const bas = [0, 1, 2, 3, 4].map((k) => equipement(schema, "poste", `B${k}`, k * 200, 300));
    hauts.forEach((h, k) => connecter(schema, port(h), port(bas[4 - k] as Equipement)));
    const points = pointsCalcules(schema).filter((p) => p.famille === "lisibilite");
    expect(points).toHaveLength(1);
    expect(points[0]).toMatchObject({ cle: "calcul:croisements", titre: "10 croisements de câbles", objets: [] });
  });

  it("ne voit un croisement que franc", () => {
    const p = (x: number, y: number) => ({ x, y });
    expect(seCroisent(p(0, 0), p(10, 10), p(0, 10), p(10, 0))).toBe(true);
    expect(seCroisent(p(0, 0), p(10, 0), p(0, 5), p(10, 5))).toBe(false);
    expect(seCroisent(p(0, 0), p(10, 0), p(10, 0), p(20, 5))).toBe(false);
  });
});

describe("la revue", () => {
  const juges: ConstatAssistant[] = [
    { famille: "lisibilite", element: "inconnu", titre: "Deux zones se confondent", detail: "" },
    { famille: "securite", element: "", titre: "Aucun pare-feu", detail: "Le routeur est exposé." },
  ];

  it("range la sécurité d'abord, pose les numéros sur le plan et oublie un élément inconnu", () => {
    const { schema, r1, sw1 } = reseau();
    const avec = [...juges, { famille: "securite" as const, element: r1.id, titre: "Lien unique vers Internet", detail: "" }];
    const { points, ignores } = revueDe(schema, avec);
    expect(points.map((p) => p.famille)).toEqual(["securite", "securite", "coherence", "lisibilite", "lisibilite"]);
    expect(points[0]).toMatchObject({ source: "assistant", objets: [], titre: "Aucun pare-feu" });
    expect(points.find((p) => p.titre === "Deux zones se confondent")?.objets).toEqual([]);
    expect(ignores).toBe(0);
    const numeros = numerosDuPlan(points);
    expect(numeros.find((n) => n.objet === r1.id)).toEqual({ objet: r1.id, numero: 2, titre: "2 : Lien unique vers Internet" });
    expect(numeros.find((n) => n.objet === sw1.id)?.numero).toBe(3);
    expect(new Set(numeros.map((n) => n.objet)).size).toBe(numeros.length);
  });

  it("un point ignoré ne revient pas, s'enregistre avec le schéma et se rétablit", () => {
    const { schema } = reseau();
    const avant = revueDe(schema, juges).points;
    ignorer(schema, (avant[0] as { cle: string }).cle);
    ignorer(schema, (avant[1] as { cle: string }).cle);
    ignorer(schema, (avant[1] as { cle: string }).cle);
    expect(schema.revueIgnores).toHaveLength(2);
    const relu = lireSchema(JSON.parse(ecrireSchema(schema))).schema;
    expect(relu.revueIgnores).toEqual(schema.revueIgnores);
    const apres = revueDe(relu, juges);
    expect([apres.points.length, apres.ignores]).toEqual([avant.length - 2, 2]);
    retablir(relu);
    expect(revueDe(relu, juges)).toMatchObject({ ignores: 0 });
    expect(ecrireSchema(relu)).not.toContain("revueIgnores");
    expect(cleAssistant({ ...juges[1], titre: "  AUCUN   pare-feu " } as ConstatAssistant)).toBe(cleAssistant(juges[1] as ConstatAssistant));
  });

  it("ne garde des clés ignorées que des textes bornés", () => {
    expect(lireIgnores("x")).toBeUndefined();
    expect(lireIgnores([])).toBeUndefined();
    expect(lireIgnores([" a ", "a", 3, "", "x".repeat(300)])).toEqual(["a"]);
    expect(lireIgnores(Array.from({ length: 500 }, (_, k) => `c${k}`))).toHaveLength(IGNORES_REVUE_MAX);
  });
});

describe("ce qui part à l'assistant", () => {
  it("décrit les noms, les types, les adresses, les VLAN et les liens, sans les notes ni l'inventaire", () => {
    const { schema, r1, sw1, liens } = reseau();
    r1.notes = "mot de passe sous le clavier";
    r1.inventaire = "INV-0042";
    r1.serie = "SN-SECRET";
    r1.role = "Sortie\nInternet";
    r1.passerelle = "192.168.1.254";
    (r1.interfaces[0] as { adresses: unknown[] }).adresses.push({ adresse: "10.0.0.1", prefixe: 30 });
    (sw1.interfaces[0] as { vlan?: unknown }).vlan = { mode: "trunk", natif: 1, tagues: "10,20" };
    schema.vlans.push({ id: "v1", numero: 10, nom: "Postes", sousReseaux: ["192.168.10.0/24"] });
    schema.groupes.push({ id: "g1", nom: "DMZ", genre: "zone", membres: [r1.id], position: { x: 0, y: 0 }, taille: { x: 10, y: 10 } } as never);
    const { texte, elements } = decrireSchema(schema);
    expect(texte).toContain(`- [${r1.id}] R1 (routeur) ; rôle : Sortie Internet ; adresses : 192.168.1.1/24, 10.0.0.1/30 ; passerelle : 192.168.1.254`);
    expect(texte).toContain("- VLAN 10 Postes : 192.168.10.0/24");
    expect(texte).toContain(`- [${liens[0]?.id}] R1`);
    expect(texte).toContain("(VLAN 1, tagués 10,20)");
    expect(texte).toContain("- DMZ (zone) : R1");
    for (const secret of ["mot de passe", "INV-0042", "SN-SECRET"]) expect(texte).not.toContain(secret);
    expect(elements).toEqual([...schema.equipements.map((e) => e.id), ...schema.liens.map((l) => l.id)]);
    expect(decrireSchema(schemaVide())).toEqual({ texte: "", elements: [] });
  });
});

describe("« Proposer une disposition »", () => {
  it("range par niveaux sous l'équipement le plus relié, sans toucher aux liens", () => {
    const { schema, r1, sw1, sw2, pc1, pc2 } = reseau();
    const liens = JSON.stringify(schema.liens);
    const proposee = proposerDisposition(schema, undefined);
    expect(proposee).not.toBeNull();
    expect(JSON.stringify(schema.liens)).toBe(liens);
    expect(schema.equipements.map((e) => e.position.y)).toEqual([0, 200, 200, 400, 400]);
    expect(proposee?.apercu.points).toHaveLength(5);
    expect(proposee?.apercu.traits).toHaveLength(4);
    const nombre = appliquerDisposition(schema, proposee?.places ?? new Map());
    expect(nombre).toBe(proposee?.places.size);
    expect(texteDeLaDisposition(nombre)).toBe(`${nombre} équipements déplacés, aucun lien changé.`);
    expect(texteDeLaDisposition(1)).toBe("1 équipement déplacé, aucun lien changé.");
    expect(JSON.stringify(schema.liens)).toBe(liens);
    expect(new Set([sw1.position.y, sw2.position.y]).size).toBe(1);
    expect(r1.position.y).toBeLessThan(sw1.position.y);
    expect(pc1.position.y).toBeGreaterThan(sw1.position.y);
    // Chaque poste sous son switch : plus de croisement.
    expect(Math.sign(pc1.position.x - pc2.position.x)).toBe(Math.sign(sw1.position.x - sw2.position.x));
    expect(pointsCalcules(schema).filter((p) => p.cle.startsWith("calcul:croisement"))).toEqual([]);
    expect(proposerDisposition(schema, undefined)).toBeNull();
  });

  it("laisse en place un équipement verrouillé ou rangé dans une zone, et ne range pas presque rien", () => {
    const { schema, pc1, pc2, sw1 } = reseau();
    pc1.verrou = true;
    schema.groupes.push({ id: "g1", nom: "Salle", genre: "salle", membres: [pc2.id], position: { x: 0, y: 0 }, taille: { x: 10, y: 10 } } as never);
    const proposee = proposerDisposition(schema, undefined);
    expect([...(proposee?.places.keys() ?? [])]).not.toContain(pc1.id);
    expect([...(proposee?.places.keys() ?? [])]).not.toContain(pc2.id);
    expect(appliquerDisposition(schema, new Map([[pc1.id, { x: 1, y: 1 }], ["inconnu", { x: 0, y: 0 }]]))).toBe(0);
    sw1.verrou = true;
    expect(proposerDisposition(schema, undefined)).toBeNull();
    const seul = schemaVide();
    equipement(seul, "switch", "A", 0, 0);
    expect(proposerDisposition(seul, undefined)).toBeNull();
  });
});
