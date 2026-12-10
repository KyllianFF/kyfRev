import { describe, expect, it } from "vitest";
import { ecrireSchema, IGNORES_REVUE_MAX, lireIgnores, lireSchema } from "./format";
import { type Equipement, type Schema, schemaVide } from "./modele";
import { ajouterInterface, connecter, creerEquipement } from "./operations";
import {
  appliquerDisposition,
  cleAssistant,
  croisementsDe,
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
    expect(double?.genre).toBe("adresse-double");
    const croisement = points.find((p) => p.cle === "calcul:croisements");
    expect(croisement).toMatchObject({ famille: "lisibilite", titre: "1 croisement de câbles", objets: [liens[2]?.id, liens[3]?.id], ranger: true });
    expect(croisement?.detail).toContain("SW1 ↔ PC1 croise SW2 ↔ PC2.");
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
    expect(points[0]).toMatchObject({ cle: "calcul:croisements", titre: "10 croisements de câbles", ranger: true });
    expect(points[0]?.detail).toContain(", entre autres.");
    expect(croisementsDe(schema)).toBe(10);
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

describe("la disposition qui défait les croisements", () => {
  it("échange le moins de places possible, sans toucher aux liens", () => {
    const { schema, pc1, pc2 } = reseau();
    const liens = JSON.stringify(schema.liens);
    const proposee = proposerDisposition(schema, undefined);
    expect(proposee).toMatchObject({ avant: 1, apres: 0, libres: 5 });
    // Deux postes échangent leurs places : rien d'autre ne bouge.
    expect([...(proposee?.places.keys() ?? [])].sort()).toEqual([pc1.id, pc2.id].sort());
    expect(proposee?.places.get(pc1.id)).toEqual({ x: 200, y: 400 });
    expect(JSON.stringify(schema.liens)).toBe(liens);
    expect(croisementsDe(schema)).toBe(1);
    expect(croisementsDe(schema, undefined, proposee?.places)).toBe(0);
    const nombre = appliquerDisposition(schema, proposee?.places ?? new Map());
    expect(nombre).toBe(2);
    expect(texteDeLaDisposition(nombre)).toBe("2 équipements déplacés, aucun lien changé.");
    expect(texteDeLaDisposition(1)).toBe("1 équipement déplacé, aucun lien changé.");
    expect(JSON.stringify(schema.liens)).toBe(liens);
    expect(croisementsDe(schema)).toBe(0);
    // Plus rien à gagner : pas de proposition.
    expect(proposerDisposition(schema, undefined)).toBeNull();
  });

  it("range tout par niveaux sous l'équipement le plus relié", () => {
    const { schema, r1, sw1, sw2, pc1, pc2 } = reseau();
    r1.position = { x: 90, y: -40 };
    sw2.position = { x: 610, y: 260 };
    const proposee = proposerDisposition(schema, undefined, "niveaux");
    expect(proposee).toMatchObject({ avant: croisementsDe(schema), apres: 0 });
    appliquerDisposition(schema, proposee?.places ?? new Map());
    expect(new Set([sw1.position.y, sw2.position.y]).size).toBe(1);
    expect(r1.position.y).toBeLessThan(sw1.position.y);
    expect(pc1.position.y).toBeGreaterThan(sw1.position.y);
    expect(pc1.position.y).toBe(pc2.position.y);
    expect(Math.sign(pc1.position.x - pc2.position.x)).toBe(Math.sign(sw1.position.x - sw2.position.x));
    // Déjà rangé : rien ne bouge.
    expect(proposerDisposition(schema, undefined, "niveaux")).toBeNull();
  });

  it("laisse en place ce qui est verrouillé ou rangé dans une zone, et dit ce qui reste", () => {
    const { schema, pc1, pc2 } = reseau();
    pc1.verrou = true;
    const proposee = proposerDisposition(schema, undefined);
    expect(proposee?.places.has(pc1.id)).toBe(false);
    expect(proposee?.apres).toBe(0);
    expect(appliquerDisposition(schema, new Map([[pc1.id, { x: 1, y: 1 }]]))).toBe(0);

    const autre = reseau();
    autre.schema.groupes.push({ id: "g1", nom: "Zone", genre: "zone", position: { x: 0, y: 0 }, taille: { largeur: 900, hauteur: 600 }, membres: [autre.pc1.id, autre.pc2.id, autre.sw1.id], proprietes: {} } as never);
    expect(proposerDisposition(autre.schema, undefined)).toBeNull();
    expect(pc2.verrou).toBeFalsy();
  });

  it("ne range que la page montrée", () => {
    const { schema, pc1, pc2 } = reseau();
    schema.pages = [{ id: "p1", nom: "Étage 1" }, { id: "p2", nom: "Étage 2" }];
    for (const e of schema.equipements) e.page = "p1";
    expect(croisementsDe(schema, "p1")).toBe(1);
    expect(croisementsDe(schema, "p2")).toBe(0);
    expect(proposerDisposition(schema, "p2")).toBeNull();
    expect([...(proposerDisposition(schema, "p1")?.places.keys() ?? [])].sort()).toEqual([pc1.id, pc2.id].sort());
  });

  it("range par niveaux un plan trop grand pour échanger des places", () => {
    const schema = schemaVide();
    const coeurs = [equipement(schema, "switch-coeur", "C1", 0, 0), equipement(schema, "switch-coeur", "C2", 1500, 0)];
    connecter(schema, port(coeurs[0] as Equipement), port(coeurs[1] as Equipement));
    // Les postes de chaque cœur sont posés sous l'autre : tout se croise.
    const postes = Array.from({ length: 44 }, (_, k) => equipement(schema, "pc", `P${k}`, (k % 2 === 0 ? 1500 : 0) + Math.floor(k / 2) * 10, 300));
    for (const [k, p] of postes.entries()) {
      const coeur = coeurs[k % 2] as Equipement;
      connecter(schema, { equipement: coeur.id, interface: ajouterInterface(schema, coeur.id).id }, port(p));
    }
    const avant = croisementsDe(schema);
    expect(avant).toBeGreaterThan(100);
    const proposee = proposerDisposition(schema, undefined);
    expect(proposee).toMatchObject({ avant, apres: 0, libres: 46 });
    expect(new Set(postes.map((p) => proposee?.places.get(p.id)?.y ?? p.position.y)).size).toBe(2);
  });
});
