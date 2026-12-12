import { describe, expect, it } from "vitest";
import { boiteEtiquette, dessinerSchema, type Etiquette, mettreEnPage, occupationDuBloc } from "./dessin";
import { ecrireSchema, lireSchema } from "./format";
import { branchementDe, cablesDuFaisceau, enEvidence, texteDuBranchement } from "./lisibilite";
import { type Densite, densiteDe, type Equipement, type Lien, type Schema, schemaVide } from "./modele";
import { connecter, creerEquipement } from "./operations";
import { agregatDe, creerAgregat, ecrireConfigDuBout, plages, texteAgregat } from "./vlans";
import { vue } from "./vues";

// Un plan dense (rangée 44) : des Port-Channel de deux à quatre câbles entre des switches. Chaque faisceau
// se lit d'un coup d'œil : un badge par bout, une pilule, rien sur les adresses IP.

function equipement(schema: Schema, type: string, nom: string, x: number, y: number, adresse: string, prefixe: string) {
  const e = creerEquipement(schema, type, { x, y });
  e.nom = nom;
  if (adresse) e.gestion = { adresse };
  e.interfaces.forEach((i, k) => {
    i.nom = `${prefixe}${k + (prefixe === "G0/" ? 0 : 1)}`;
    i.nomAuto = false;
  });
  return e;
}
const port = (e: Equipement, nom: string) => {
  const i = e.interfaces.find((x) => x.nom === nom);
  if (!i) throw new Error(`port ${nom} absent de ${e.nom}`);
  return { equipement: e.id, interface: i.id };
};

type Bout = [Equipement, string[]];
/** Des câbles port à port ; `noms` : l'agrégat de chaque bout ; `trunk` : « natif|tagués ». */
function relier(schema: Schema, [a, pa]: Bout, [b, pb]: Bout, noms?: [string, string], trunk?: string, acces?: number) {
  const liens = pa.map((p, k) => connecter(schema, port(a, p), port(b, pb[k] as string)));
  const premier = liens[0] as Lien;
  if (noms) {
    creerAgregat(schema, premier.id);
    for (const [cote, nom] of [
      ["a", noms[0]],
      ["b", noms[1]],
    ] as const) {
      const agregat = agregatDe(schema, premier[cote]);
      if (!agregat) continue;
      agregat.nom = nom;
      agregat.mode = "lacp";
      for (const l of liens.slice(1)) agregat.membres.push(l[cote].interface);
    }
  }
  for (const l of noms ? [premier] : liens)
    for (const bout of [l.a, l.b]) {
      if (trunk) {
        const [natif, tagues] = trunk.split("|");
        ecrireConfigDuBout(schema, bout, { mode: "trunk", natif: Number(natif), tagues: tagues as string });
      } else if (acces) ecrireConfigDuBout(schema, bout, { mode: "acces", acces });
    }
  return liens;
}

const g = (n: number[]) => n.map((k) => `G1/0/${k}`);

/** D1 et D2 reliés par Po12, quatre câbles en trunk. */
function paire(densite?: Densite) {
  const s = schemaVide("Paire");
  s.vue = "physique";
  const d1 = equipement(s, "switch-coeur", "D1", 0, 0, "10.0.99.1/24", "G1/0/");
  const d2 = equipement(s, "switch-coeur", "D2", 520, 0, "10.0.99.2/24", "G1/0/");
  const cables = relier(s, [d1, g([1, 2, 3, 4])], [d2, g([1, 2, 3, 4])], ["Po12", "Po12"], "999|100,101,102");
  if (densite) s.affichage = { densite };
  return { s, d1, d2, cables };
}

/** Deux cœurs, trois switches d'accès, un routeur, un poste : six faisceaux et quatre câbles seuls. */
function dense(densite?: Densite) {
  const s = schemaVide("Campus");
  s.vue = "physique";
  const d1 = equipement(s, "switch-coeur", "D1", 260, 140, "10.0.99.1/24", "G1/0/");
  const d2 = equipement(s, "switch-coeur", "D2", 720, 140, "10.0.99.2/24", "G1/0/");
  const a1 = equipement(s, "switch", "A1", 110, 430, "10.0.99.11/24", "F0/");
  const a2 = equipement(s, "switch", "A2", 490, 430, "10.0.99.12/24", "G1/0/");
  const a3 = equipement(s, "switch", "A3", 870, 430, "10.0.99.13/24", "G1/0/");
  const r1 = equipement(s, "routeur", "R1", 490, -70, "10.0.0.1/30", "G0/");
  const pc = equipement(s, "pc", "PC-Accueil", 1080, 430, "", "Eth");
  const po12 = relier(s, [d1, g([1, 2, 3, 4])], [d2, g([1, 2, 3, 4])], ["Po12", "Po12"], "999|100,101,102");
  relier(s, [a1, ["F0/1", "F0/2"]], [d1, g([5, 6])], ["Po1", "Po1"], "999|100,101");
  relier(s, [a1, ["F0/3"]], [d2, g([9])], undefined, "999|100,101");
  relier(s, [a2, g([1, 2])], [d1, g([7, 8])], ["Po2", "Po2"], "999|100,102");
  const po3 = relier(s, [a2, g([3, 4])], [d2, g([5, 6])], ["Po3", "Po3"], "999|100,102");
  relier(s, [a3, g([1, 2])], [d2, g([7, 8])], ["Po4", "Po4"], "999|100,101,102");
  relier(s, [a3, g([3])], [d1, g([9])], undefined, "999|100,101,102");
  relier(s, [r1, ["G0/0"]], [d1, g([24])]);
  relier(s, [r1, ["G0/1"]], [d2, g([24])]);
  const poste = relier(s, [pc, ["Eth1"]], [a3, g([10])], undefined, undefined, 100);
  if (densite) s.affichage = { densite };
  return { s, d1, d2, a1, a2, a3, r1, pc, po12, po3, poste };
}

const relire = (s: Schema): Schema => {
  const { schema } = lireSchema(ecrireSchema(s));
  if (!schema) throw new Error("schéma illisible");
  return schema;
};
/** La mise en page de l'éditeur : une étiquette qui manque de place y attend le survol. */
const pageDe = (s: Schema) => mettreEnPage(s, vue("physique"), new Set(), undefined, { survol: true });
const textes = (s: Schema) =>
  [...pageDe(s).etiquettes.values()]
    .flat()
    .map((e) => e.texte)
    .sort();
const chevauche = (a: ReturnType<typeof boiteEtiquette>, b: ReturnType<typeof boiteEtiquette>) =>
  a.x0 < b.x1 && b.x0 < a.x1 && a.y0 < b.y1 && b.y0 < a.y1;

describe("les interfaces d'un agrégat écrites en plages (44A)", () => {
  it("range les suites, garde les trous, sépare les membres d'une pile, sans jamais couper", () => {
    expect(plages(g([1, 2, 3, 4]))).toBe("G1/0/1–4");
    expect(plages(["F0/1", "F0/2"])).toBe("F0/1–2");
    expect(plages(g([1, 2, 5]))).toBe("G1/0/1–2,5");
    expect(plages(["G1/0/1", "G2/0/1"])).toBe("G1/0/1, G2/0/1");
    expect(plages(g([4, 2, 1, 3, 2]))).toBe("G1/0/1–4");
    expect(plages(["G1/0/7"])).toBe("G1/0/7");
    expect(plages(["wan", "lan", "lan"])).toBe("wan, lan");
    expect(plages([])).toBe("");
  });

  it("nomme le bout d'un agrégat en entier : « Po12 (G1/0/1–4) »", () => {
    const { s, cables } = paire();
    const [premier] = cables as [Lien];
    expect(texteAgregat(s, premier.a)).toBe("Po12 (G1/0/1–4)");
    expect(texteAgregat(s, premier.b)).toBe("Po12 (G1/0/1–4)");
  });
});

describe("un faisceau ne s'étiquette qu'une fois (44A)", () => {
  it("quatre câbles d'un même Port-Channel : un badge par bout et une pilule, sans le nom de l'agrégat", () => {
    const { s, cables } = paire();
    expect(textes(s)).toEqual(["Po12 (G1/0/1–4)", "Po12 (G1/0/1–4)", "Trunk · U 999 · T 100,101,102"]);
    // Le débit de l'agrégat, compté, est une option du schéma (51B).
    const avecDebit = { ...s, affichage: { ...s.affichage, debitFaisceaux: true } };
    expect(textes(avecDebit).slice(0, 2)).toEqual(["Po12 (G1/0/1–4) · 4×10G", "Po12 (G1/0/1–4) · 4×10G"]);
    // Le premier câble les porte toutes ; les trois autres n'en ont aucune.
    const page = pageDe(s);
    expect(page.etiquettes.get((cables[0] as Lien).id)).toHaveLength(3);
    for (const c of cables.slice(1)) expect(page.etiquettes.get(c.id)).toBeUndefined();
    expect(page.liens.filter((l) => l.cercle)).toHaveLength(1);
  });

  it("pose les badges hors des traits, et la pilule contre le cercle, jamais dessus", () => {
    const { s } = paire();
    const page = pageDe(s);
    const cercle = page.liens.find((l) => l.cercle)?.cercle;
    if (!cercle) throw new Error("cercle absent");
    const toutes = [...page.etiquettes.values()].flat();
    // Le faisceau est horizontal, centré sur y = 0, large de 24 px : aucune étiquette n'en couvre un trait.
    for (const e of toutes) {
      const b = boiteEtiquette(e, 0);
      expect(b.y1 < -12 || b.y0 > 12).toBe(true);
    }
    const pilule = toutes.find((e) => e.genre === "vlan") as Etiquette;
    expect(Math.abs(pilule.x - cercle.x)).toBeLessThan(1);
    // Contre le cercle : son bord à trois pixels de lui.
    expect(Math.abs(pilule.y - cercle.y)).toBeCloseTo(cercle.rx + 3 + (pilule.taille + 6) / 2, 1);
  });

  it("des agrégats de noms différents à chaque bout gardent chacun le leur", () => {
    const s = schemaVide("Mixte");
    s.vue = "physique";
    const d1 = equipement(s, "switch-coeur", "D1", 0, 0, "10.0.99.1/24", "G1/0/");
    const a1 = equipement(s, "switch", "A1", 520, 0, "10.0.99.11/24", "F0/");
    relier(s, [d1, g([5, 6])], [a1, ["F0/1", "F0/2"]], ["Po12", "Po1"], "999|100,101");
    expect(textes(s)).toEqual(["Po1 (F0/1–2)", "Po12 (G1/0/5–6)", "Trunk · U 999 · T 100,101"]);
  });

  it("un agrégat d'un seul côté : l'autre bout dit ses interfaces en plage", () => {
    const s = schemaVide("Serveur");
    s.vue = "physique";
    const d1 = equipement(s, "switch-coeur", "D1", 0, 0, "", "G1/0/");
    const d2 = equipement(s, "switch-coeur", "D2", 520, 0, "", "G1/0/");
    const cables = relier(s, [d1, g([1, 2])], [d2, g([3, 4])], ["Po7", "Po7"]);
    // L'agrégat du côté de D2 est défait : ses deux ports restent câblés.
    s.agregats = s.agregats.filter((a) => a.equipement !== d2.id);
    expect(textes(s)).toEqual(["G1/0/3–4", "Po7 (G1/0/1–2)"]);
    expect(cablesDuFaisceau(s, s.liens, cables[0] as Lien)).toHaveLength(2);
  });

  it("sans agrégat, des câbles parallèles ont un badge par bout et une seule pilule (rangée 45)", () => {
    const s = schemaVide("Parallèles");
    s.vue = "physique";
    const d1 = equipement(s, "switch-coeur", "D1", 0, 0, "", "G1/0/");
    const d2 = equipement(s, "switch-coeur", "D2", 520, 0, "", "G1/0/");
    relier(s, [d1, g([1, 2])], [d2, g([1, 2])], undefined, "999|100");
    expect(textes(s)).toEqual(["G1/0/1–2", "G1/0/1–2", "Trunk · U 999 · T 100"]);
  });

  it("sur un plan dense, chaque Port-Channel n'est écrit qu'une fois par bout", () => {
    const { s } = dense();
    const lus = textes(s);
    for (const badge of ["Po12 (G1/0/1–4)", "Po1 (F0/1–2)", "Po1 (G1/0/5–6)", "Po3 (G1/0/3–4)", "Po3 (G1/0/5–6)"])
      expect(lus.filter((t) => t === badge).length + [...pageDe(s).auSurvol.values()].flat().filter((e) => e.texte === badge).length).toBe(
        badge === "Po12 (G1/0/1–4)" ? 2 : 1,
      );
    expect(lus.some((t) => t.includes("…"))).toBe(false);
  });
});

describe("aucune étiquette ne couvre un nom ni son adresse IP (anti-collision)", () => {
  it.each(["epure", "equilibre", "detaille"] as Densite[])("en densité %s", (densite) => {
    const { s } = dense(densite);
    const page = pageDe(s);
    const blocs = s.equipements.map((e) => occupationDuBloc(e, true));
    for (const e of [...page.etiquettes.values(), ...page.auSurvol.values()].flat())
      for (const bloc of blocs) expect(chevauche(boiteEtiquette(e, 0), bloc)).toBe(false);
  });

  it("hors « Détaillé », les étiquettes montrées ne se chevauchent pas : celle qui manque de place attend le survol", () => {
    const { s } = dense();
    const page = pageDe(s);
    const montrees = [...page.etiquettes.values()].flat().map((e) => boiteEtiquette(e, 0));
    for (const [i, a] of montrees.entries()) for (const b of montrees.slice(i + 1)) expect(chevauche(a, b)).toBe(false);
  });
});

describe("trois densités d'étiquettes (44D)", () => {
  it("« Équilibré » par défaut ; la densité s'enregistre avec le schéma, sauf le défaut", () => {
    const { s } = paire();
    expect(densiteDe(s)).toBe("equilibre");
    expect(pageDe(s).densite).toBe("equilibre");
    for (const densite of ["epure", "detaille"] as Densite[]) {
      s.affichage = { densite, ports: false };
      const relu = relire(s);
      expect(relu.affichage).toEqual({ densite, ports: false });
      expect(densiteDe(relu)).toBe(densite);
    }
    s.affichage = { densite: "equilibre" };
    expect(relire(s).affichage).toBeUndefined();
    // Une valeur inconnue (un fichier écrit à la main) est ignorée.
    const brut = JSON.parse(ecrireSchema(s));
    brut.affichage = { densite: "touffu" };
    expect(lireSchema(brut).schema?.affichage).toBeUndefined();
  });

  it("« Épuré » : un badge court par agrégat ou trunk, aucune interface", () => {
    const { s } = dense("epure");
    expect(textes(s)).toEqual(["Po1 · Trunk", "Po12 · Trunk", "Po2 · Trunk", "Po3 · Trunk", "Po4 · Trunk", "Trunk", "Trunk"]);
    expect(pageDe(s).auSurvol.size).toBe(0);
  });

  it("« Épuré » : un agrégat sans trunk garde son nom ; VLAN masqués, le mode se tait", () => {
    const s = schemaVide("Sans trunk");
    s.vue = "physique";
    const d1 = equipement(s, "switch-coeur", "D1", 0, 0, "", "G1/0/");
    const d2 = equipement(s, "switch-coeur", "D2", 520, 0, "", "G1/0/");
    relier(s, [d1, g([1, 2])], [d2, g([1, 2])], ["Po5", "Po6"]);
    s.affichage = { densite: "epure" };
    expect(textes(s)).toEqual(["Po5 ↔ Po6"]);
    const { s: trunk } = paire("epure");
    expect(textes(trunk)).toEqual(["Po12 · Trunk"]);
    trunk.affichage = { densite: "epure", vlans: false };
    expect(textes(trunk)).toEqual(["Po12"]);
  });

  it("« Équilibré » : les interfaces aux bouts et la pilule du mode ; ni le nom du câble ni sa note", () => {
    const { s, cables } = paire();
    const [premier] = cables as [Lien];
    premier.nom = "Dorsale";
    premier.description = "fibre du local B";
    expect(textes(s)).toEqual(["Po12 (G1/0/1–4)", "Po12 (G1/0/1–4)", "Trunk · U 999 · T 100,101,102"]);
    // Le réglage propre au câble le montre quand même, sans la note, à la place de ses interfaces.
    premier.libelles = "nom";
    expect(textes(s)).toEqual(["Dorsale", "Trunk · U 999 · T 100,101,102"]);
  });

  it("« Détaillé » : en plus, le nom et la note du câble, et les interfaces même si la vue les tait", () => {
    const { s, cables } = paire("detaille");
    const [premier] = cables as [Lien];
    premier.nom = "Dorsale";
    premier.description = "fibre du local B";
    expect(textes(s)).toContain("Dorsale · fibre du local B");
    // La case « Noms des câbles et relations » décochée les tait, même en « Détaillé ».
    s.affichage = { densite: "detaille", nomsCables: false };
    expect(textes(s).some((t) => t.startsWith("Dorsale"))).toBe(false);
    s.affichage = { densite: "detaille" };
    const logique = mettreEnPage(s, vue("logique"), new Set());
    expect([...logique.etiquettes.values()].flat().map((e) => e.texte)).toContain("Po12 (G1/0/1–4)");
    // Le choix du schéma de masquer les ports reste le plus fort.
    s.affichage = { densite: "detaille", ports: false };
    expect(textes(s).some((t) => t.startsWith("Po12 ("))).toBe(false);
  });

  it("« Détaillé » montre aussi les étiquettes qui manquent de place ; les deux autres les gardent pour le survol", () => {
    const equilibre = pageDe(dense().s);
    const detaille = pageDe(dense("detaille").s);
    const nombre = (m: Map<string, Etiquette[]>) => [...m.values()].flat().length;
    expect(detaille.auSurvol.size).toBe(0);
    expect(nombre(detaille.etiquettes)).toBe(nombre(equilibre.etiquettes) + nombre(equilibre.auSurvol));
  });

  it("le réglage propre à un câble passe avant la densité", () => {
    const { s, poste } = dense("epure");
    const [cable] = poste as [Lien];
    cable.libelles = "ports";
    expect(textes(s)).toEqual(expect.arrayContaining(["Eth1 · 1G", "G1/0/10 · 1G"]));
  });

  it("un export suit la densité, et dessine toutes ses étiquettes : on ne le survole pas", () => {
    const { s } = dense("epure");
    const svg = dessinerSchema(s);
    expect(svg).toContain("Po12 · Trunk");
    expect(svg).not.toContain("Po12 (G1/0/1–4)");
    // Hors de l'éditeur, rien n'attend un survol : ce qui manque de place est dessiné quand même.
    const equilibre = dense().s;
    const [editeur, exporte] = [pageDe(equilibre), mettreEnPage(equilibre, vue("physique"), new Set())];
    const nombre = (m: Map<string, Etiquette[]>) => [...m.values()].flat().length;
    expect(exporte.auSurvol.size).toBe(0);
    expect(nombre(exporte.etiquettes)).toBe(nombre(editeur.etiquettes) + nombre(editeur.auSurvol));
  });
});

describe("mise en évidence au survol et à la sélection (44B, 44C)", () => {
  it("un câble : tout son faisceau et ses deux équipements, le reste s'estompe", () => {
    const { s, d1, d2, po12, po3 } = dense();
    const evidence = enEvidence(s, s.liens, s.relations, { liens: [(po12[2] as Lien).id], equipements: [] });
    expect([...(evidence?.liens ?? [])].sort()).toEqual(po12.map((l) => l.id).sort());
    expect([...(evidence?.accentues ?? [])].sort()).toEqual([d1.id, d2.id].sort());
    expect(evidence?.nets).toEqual(evidence?.accentues);
    expect(evidence?.liens.has((po3[0] as Lien).id)).toBe(false);
  });

  it("un câble seul n'entraîne que lui", () => {
    const { s, pc, a3, poste } = dense();
    const evidence = enEvidence(s, s.liens, s.relations, { liens: [(poste[0] as Lien).id], equipements: [] });
    expect([...(evidence?.liens ?? [])]).toEqual([(poste[0] as Lien).id]);
    expect([...(evidence?.accentues ?? [])].sort()).toEqual([pc.id, a3.id].sort());
  });

  it("un équipement : tous ses câbles, lui seul accentué, ses voisins nets", () => {
    const { s, d1, d2, a1, a2, a3, r1, pc } = dense();
    const evidence = enEvidence(s, s.liens, s.relations, { liens: [], equipements: [d1.id] });
    const attendus = s.liens.filter((l) => l.a.equipement === d1.id || l.b.equipement === d1.id).map((l) => l.id);
    expect([...(evidence?.liens ?? [])].sort()).toEqual(attendus.sort());
    expect(attendus).toHaveLength(10);
    expect([...(evidence?.accentues ?? [])]).toEqual([d1.id]);
    expect([...(evidence?.nets ?? [])].sort()).toEqual([d1.id, d2.id, a1.id, a2.id, a3.id, r1.id].sort());
    expect(evidence?.nets.has(pc.id)).toBe(false);
  });

  it("une relation : elle et ses deux équipements ; un équipement entraîne ses relations", () => {
    const { s, d1, d2, a1 } = dense();
    s.relations.push({ id: "r_ha", genre: "haute-disponibilite", de: d1.id, vers: d2.id, nom: "", points: [], proprietes: {} } as never);
    const relation = enEvidence(s, s.liens, s.relations, { liens: ["r_ha"], equipements: [] });
    expect([...(relation?.liens ?? [])]).toEqual(["r_ha"]);
    expect([...(relation?.accentues ?? [])].sort()).toEqual([d1.id, d2.id].sort());
    expect(enEvidence(s, s.liens, s.relations, { liens: [], equipements: [d2.id] })?.liens.has("r_ha")).toBe(true);
    expect(enEvidence(s, s.liens, s.relations, { liens: [], equipements: [a1.id] })?.liens.has("r_ha")).toBe(false);
  });

  it("rien de survolé ni de choisi, ou un identifiant inconnu : rien n'est mis en évidence", () => {
    const { s } = dense();
    expect(enEvidence(s, s.liens, s.relations, { liens: [], equipements: [] })).toBeUndefined();
    expect(enEvidence(s, s.liens, s.relations, { liens: ["absent"], equipements: [] })).toBeUndefined();
  });

  it("dit le branchement d'un faisceau en clair, bout A en source", () => {
    const { s, po12, po3 } = dense();
    const branchement = branchementDe(s, s.liens, (po12[1] as Lien).id);
    expect(branchement).toEqual({
      source: { equipement: "D1", interfaces: "G1/0/1–4", agregat: "Po12" },
      destination: { equipement: "D2", interfaces: "G1/0/1–4", agregat: "Po12" },
      mode: "Trunk",
      vlans: "natif 999 · tagués 100, 101, 102",
      precisions: "4 câbles · LACP · Fibre multimode",
    });
    const po3Dit = branchementDe(s, s.liens, (po3[0] as Lien).id);
    expect(po3Dit && texteDuBranchement(po3Dit)).toBe(
      "Source : A2 [G1/0/3–4 · Po3] ↔ Destination : D2 [G1/0/5–6 · Po3] | Mode : Trunk (natif 999 · tagués 100, 102) | 2 câbles · LACP · Fibre multimode",
    );
  });

  it("dit aussi un câble en accès, un câble sans VLAN, et rien pour un câble inconnu", () => {
    const { s, poste, r1 } = dense();
    const acces = branchementDe(s, s.liens, (poste[0] as Lien).id);
    expect(acces && texteDuBranchement(acces)).toBe(
      "Source : PC-Accueil [Eth1] ↔ Destination : A3 [G1/0/10] | Mode : Access (VLAN 100) | 1 câble · Cuivre (Ethernet)",
    );
    const nu = s.liens.find((l) => l.a.equipement === r1.id) as Lien;
    expect(texteDuBranchement(branchementDe(s, s.liens, nu.id) as never)).toBe(
      "Source : R1 [G0/0] ↔ Destination : D1 [G1/0/24] | 1 câble · Fibre multimode",
    );
    expect(branchementDe(s, s.liens, "absent")).toBeUndefined();
  });

  it("un agrégat statique, un trunk sans VLAN déclaré, un équipement sans nom", () => {
    const s = schemaVide("Statique");
    s.vue = "physique";
    const d1 = equipement(s, "switch-coeur", "", 0, 0, "", "G1/0/");
    const d2 = equipement(s, "switch-coeur", "D2", 520, 0, "", "G1/0/");
    const cables = relier(s, [d1, g([1, 2])], [d2, g([1, 2])], ["Po5", "Po5"]);
    for (const a of s.agregats) {
      a.mode = "statique";
      a.vlan = { mode: "trunk" };
    }
    expect(texteDuBranchement(branchementDe(s, s.liens, (cables[0] as Lien).id) as never)).toBe(
      "Source : Sans nom [G1/0/1–2 · Po5] ↔ Destination : D2 [G1/0/1–2 · Po5] | Mode : Trunk | 2 câbles · Statique · Fibre multimode",
    );
  });
});
