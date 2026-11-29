import { afterEach, describe, expect, it } from "vitest";
import {
  boiteDe,
  cadreAnnotation,
  COTE,
  coteDe,
  courbureParDefaut,
  courbureVers,
  dessinerAnnotation,
  dessinerSchema,
  estCoude,
  estCourbe,
  formeDeRelation,
  mettreEnPage,
  milieu,
  seRedimensionne,
  traceCourbe,
} from "./dessin";
import { ecrireDrawio, traceCourbePourDrawio } from "./drawio";
import { ecrireSchema, lireSchema, NOM_IMAGE } from "./format";
import { lireImport } from "./importation";
import { chargerImage, chargerImages, imageDe, lireImagesAvec, oublierImages, retenirImage, typeDuFichier } from "./images";
import { type Annotation, FORMAT, reglerTraceCables, type Schema, schemaVide, traceCablesDe } from "./modele";
import { ajouterInterface, connecter, creerEquipement, relier } from "./operations";
import { vue } from "./vues";

// 37C : élargir le module schémas. Trois tailles d'équipement, des images (de fond ou objets), des formes, des câbles et
// des relations courbes. Un schéma qui ne s'en sert pas s'écrit comme avant, octet pour octet.

/** Deux équipements reliés par un câble, et une relation entre eux. */
function deux(): Schema {
  const s = schemaVide("Bâtiment B");
  const a = creerEquipement(s, "switch", { x: 0, y: 0 });
  const b = creerEquipement(s, "point-acces", { x: 400, y: 0 });
  const ia = ajouterInterface(s, a.id, { nom: "1/0/1" });
  const ib = ajouterInterface(s, b.id, { nom: "eth0" });
  connecter(s, { equipement: a.id, interface: ia.id }, { equipement: b.id, interface: ib.id });
  relier(s, { genre: "dependance", de: a.id, vers: b.id });
  return s;
}

/** Un PNG d'un pixel, en adresse data. */
const PIXEL = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=";

const image = (champs: Partial<Annotation> = {}): Annotation => ({
  id: "n_plan",
  texte: "Plan du rez-de-chaussée",
  forme: "image",
  fichier: "batiment-b-rdc.png",
  position: { x: -100, y: -80 },
  largeur: 1200,
  hauteur: 560,
  ...champs,
});

afterEach(() => {
  oublierImages();
  lireImagesAvec(null);
});

describe("le format des schémas élargis (37C)", () => {
  it("garde octet pour octet un schéma qui ne se sert d'aucune nouvelle clé", () => {
    const texte = ecrireSchema(deux());
    expect(ecrireSchema(lireSchema(texte).schema)).toBe(texte);
    for (const cle of ["taille", "cablesCourbes", "courbure", "remplissage", "fichier", "opacite", "inverser", '"fond"'])
      expect(texte).not.toContain(cle);
  });

  it("écrit les nouvelles clés quand elles servent, et reste au format 2 qu'une version précédente sait lire", () => {
    const s = deux();
    const [a, b] = s.equipements;
    if (!a || !b) throw new Error("deux équipements attendus");
    a.taille = "grand";
    b.taille = "petit";
    reglerTraceCables(s, "courbes");
    const lien = s.liens[0];
    const relation = s.relations[0];
    if (!lien || !relation) throw new Error("un câble et une relation attendus");
    lien.forme = "courbe";
    lien.courbure = -42.34;
    relation.forme = "coudee";
    relation.courbure = 12;
    s.annotations.push(
      image({ fond: true, opacite: 0.5, inverser: true }),
      { id: "n_nuage", texte: "Internet", forme: "nuage", position: { x: 500, y: 0 }, largeur: 120, hauteur: 80, couleur: "#1f62b0", remplissage: "#1f62b0" },
      { id: "n_cyl", texte: "Sauvegarde hors site", forme: "cylindre", position: { x: 500, y: 200 } },
    );
    const texte = ecrireSchema(s);
    const relu = lireSchema(texte).schema;
    expect(relu.format).toBe(FORMAT);
    expect(JSON.parse(texte).format).toBe(2);
    expect(relu.equipements.map((e) => e.taille)).toEqual(["grand", "petit"]);
    expect(traceCablesDe(relu)).toBe("courbes");
    expect(relu.liens[0]).toMatchObject({ forme: "courbe", courbure: -42.3 });
    expect(relu.relations[0]).toMatchObject({ forme: "coudee", courbure: 12 });
    expect(relu.annotations.find((n) => n.id === "n_plan")).toMatchObject({ forme: "image", fichier: "batiment-b-rdc.png", fond: true, opacite: 0.5, inverser: true });
    expect(relu.annotations.find((n) => n.id === "n_nuage")).toMatchObject({ forme: "nuage", remplissage: "#1f62b0" });
    expect(relu.annotations.find((n) => n.id === "n_cyl")?.forme).toBe("cylindre");
    expect(ecrireSchema(relu)).toBe(texte);
  });

  it("écarte ce qui ne vaut rien : une taille inconnue, une opacité pleine, un fichier qui sort du dossier, un remplissage de note", () => {
    const s = deux();
    const brut = JSON.parse(ecrireSchema(s));
    brut.equipements[0].taille = "enorme";
    brut.equipements[1].taille = "normal";
    brut.liens[0].forme = "spirale";
    brut.liens[0].courbure = 1e9;
    brut.cablesCourbes = "oui";
    brut.annotations = [
      { id: "n_1", texte: "", forme: "image", fichier: "../coffre.json", opacite: 1, fond: true, position: { x: 0, y: 0 } },
      { id: "n_2", texte: "", forme: "image", fichier: "plan.png", opacite: 0.01, position: { x: 0, y: 0 } },
      { id: "n_3", texte: "Note", remplissage: "#ff0000", fichier: "plan.png", fond: true, position: { x: 0, y: 0 } },
    ];
    const relu = lireSchema(brut).schema;
    expect(relu.equipements.map((e) => e.taille)).toEqual([undefined, undefined]);
    expect(relu.liens[0]?.forme).toBeUndefined();
    expect(relu.liens[0]?.courbure).toBe(2000);
    expect(relu.cablesCourbes).toBeUndefined();
    const [n1, n2, n3] = relu.annotations;
    expect(n1).toMatchObject({ forme: "image", fond: true });
    expect(n1?.fichier).toBeUndefined();
    expect(n1?.opacite).toBeUndefined();
    expect(n2?.opacite).toBe(0.1);
    expect(n3?.forme).toBeUndefined();
    expect(n3?.remplissage).toBeUndefined();
    expect(n3?.fichier).toBeUndefined();
    expect(n3?.fond).toBeUndefined();
  });

  it("n'accepte comme nom d'image que des noms simples d'images", () => {
    for (const bon of ["plan.png", "batiment-b-rdc.jpg", "baie~2.jpeg", "logo.svg"]) expect(NOM_IMAGE.test(bon)).toBe(true);
    for (const mauvais of ["../plan.png", "Plan.png", "plan.gif", "plan", "a b.png", "plan.png.exe", "-plan.png"])
      expect(NOM_IMAGE.test(mauvais)).toBe(false);
    expect(typeDuFichier("x.JPG")).toBe("image/jpeg");
    expect(typeDuFichier("x.svg")).toBe("image/svg+xml");
    expect(typeDuFichier("x.gif")).toBeUndefined();
  });

  it("règle le tracé des câbles du schéma avec une seule clé", () => {
    const s = deux();
    reglerTraceCables(s, "coudes");
    expect([s.cablesCoudes, s.cablesCourbes]).toEqual([true, undefined]);
    reglerTraceCables(s, "courbes");
    expect([s.cablesCoudes, s.cablesCourbes]).toEqual([undefined, true]);
    reglerTraceCables(s, "droits");
    expect("cablesCoudes" in s || "cablesCourbes" in s).toBe(false);
    expect(traceCablesDe({ cablesCoudes: true, cablesCourbes: true })).toBe("courbes");
  });
});

describe("la taille d'un équipement (37C)", () => {
  it("donne trois côtés, l'illustration de 24, 38 ou 52 pixels ; le nom garde sa taille", () => {
    expect(coteDe({})).toBe(COTE);
    expect(coteDe({ taille: "petit" }) / COTE).toBeCloseTo(24 / 38);
    expect(coteDe({ taille: "grand" }) / COTE).toBeCloseTo(52 / 38);
    const normal = boiteDe({ type: "switch", position: { x: 0, y: 0 } }, 0);
    const grand = boiteDe({ type: "switch", position: { x: 0, y: 0 }, taille: "grand" }, 0);
    expect((grand.x1 - grand.x0) / (normal.x1 - normal.x0)).toBeCloseTo(52 / 38);
    const s = deux();
    const e = s.equipements[0];
    if (!e) throw new Error("un équipement attendu");
    e.taille = "grand";
    const svg = dessinerSchema(s);
    expect(svg).toContain(`scale(${+((COTE * 52) / 38 / 64).toFixed(5)})`);
    // Le nom reste en 13 pixels.
    expect(svg).toContain('font-size="13" font-weight="600"');
  });
});

describe("les câbles et les relations courbes (37C)", () => {
  it("part du bord des équipements, et son milieu s'écarte de la courbure", () => {
    const de = { x: 0, y: 0 };
    const vers = { x: 400, y: 0 };
    const bornes = [
      { x0: -20, y0: -20, x1: 20, y1: 20 },
      { x0: 380, y0: -20, x1: 420, y1: 20 },
    ] as const;
    const trace = traceCourbe(de, vers, [], 0, [bornes[0], bornes[1]], 60);
    expect(trace.length).toBeGreaterThan(10);
    const premier = trace[0];
    const dernier = trace.at(-1);
    expect(Math.abs(Math.abs(premier?.x ?? 0) - 20) < 0.5 || Math.abs(Math.abs(premier?.y ?? 0) - 20) < 0.5).toBe(true);
    expect(Math.abs((dernier?.x ?? 0) - 380) < 0.5 || Math.abs(Math.abs(dernier?.y ?? 0) - 20) < 0.5).toBe(true);
    // À gauche de A vers B, ici vers le bas (y croît vers le bas) ; le milieu de la courbe est à 60 de la droite.
    const m = milieu(traceCourbe(de, vers, [], 0, [undefined, undefined], 60));
    expect(m.y).toBeCloseTo(60, 0);
    expect(courbureVers(de, vers, { x: 200, y: 60 })).toBe(60);
    expect(courbureVers(de, vers, { x: 200, y: -35 })).toBe(-35);
  });

  it("se courbe vers le bas par défaut, dans un sens comme dans l'autre", () => {
    expect(courbureParDefaut({ x: 0, y: 0 }, { x: 400, y: 0 })).toBe(80);
    expect(courbureParDefaut({ x: 400, y: 0 }, { x: 0, y: 0 })).toBe(-80);
    const aller = milieu(traceCourbe({ x: 0, y: 0 }, { x: 400, y: 0 }, []));
    const retour = milieu(traceCourbe({ x: 400, y: 0 }, { x: 0, y: 0 }, []));
    expect(aller.y).toBeGreaterThan(0);
    expect(retour.y).toBeCloseTo(aller.y, 3);
    expect(courbureParDefaut({ x: 0, y: 0 }, { x: 0, y: 0 })).toBe(0);
    expect(courbureParDefaut({ x: 0, y: 0 }, { x: 0, y: 1000 })).toBe(-90);
  });

  it("passe par ses points de passage, et se décale de côté pour un câble parallèle", () => {
    const passage = { x: 200, y: 150 };
    const trace = traceCourbe({ x: 0, y: 0 }, { x: 400, y: 0 }, [passage]);
    expect(Math.min(...trace.map((p) => Math.hypot(p.x - passage.x, p.y - passage.y)))).toBeLessThan(1);
    const decale = traceCourbe({ x: 0, y: 0 }, { x: 400, y: 0 }, [], 10, [undefined, undefined], 0);
    expect(decale.every((p) => Math.abs(p.y - 10) < 1e-9)).toBe(true);
    // Deux bouts au même point : un tracé droit, pas une courbe sans longueur.
    expect(traceCourbe({ x: 5, y: 5 }, { x: 5, y: 5 }, [])).toHaveLength(2);
  });

  it("suit le schéma : les câbles courbes du schéma, la relation courbe avec eux, droite sinon", () => {
    const s = deux();
    const lien = s.liens[0];
    const relation = s.relations[0];
    if (!lien || !relation) throw new Error("un câble et une relation attendus");
    expect(estCourbe(s, lien)).toBe(false);
    reglerTraceCables(s, "coudes");
    expect(estCoude(s, lien)).toBe(true);
    // Une relation n'a jamais suivi les câbles à angle : elle reste droite.
    expect(formeDeRelation(s, relation)).toBe("droite");
    reglerTraceCables(s, "courbes");
    expect(estCourbe(s, lien)).toBe(true);
    expect(estCoude(s, lien)).toBe(false);
    expect(formeDeRelation(s, relation)).toBe("courbe");
    lien.forme = "droite";
    expect(estCourbe(s, lien)).toBe(false);
    const page = mettreEnPage(s, vue("logique"), new Set());
    expect(page.relations[0]?.courbe).toBe(true);
    expect(page.relations[0]?.trace.length).toBeGreaterThan(10);
    relation.forme = "coudee";
    relation.points = [{ x: 200, y: 200 }];
    const coudee = mettreEnPage(s, vue("logique"), new Set()).relations[0];
    expect(coudee?.courbe).toBe(false);
    expect(coudee?.trace.every((p, i, t) => i === 0 || p.x === t[i - 1]?.x || p.y === t[i - 1]?.y)).toBe(true);
  });
});

describe("draw.io garde les images, les formes et les courbes (37C)", () => {
  it("écrit l'image dans le fichier, les formes en nuage et cylindre, les courbes en connecteurs courbes, et les relit", async () => {
    const s = deux();
    reglerTraceCables(s, "courbes");
    const e = s.equipements[0];
    if (e) e.taille = "grand";
    s.annotations.push(
      image({ fond: true, opacite: 0.5 }),
      { id: "n_nuage", texte: "Internet", forme: "nuage", position: { x: 500, y: 0 }, largeur: 120, hauteur: 80 },
      { id: "n_cyl", texte: "Sauvegarde", forme: "cylindre", position: { x: 500, y: 200 }, remplissage: "#6a3fb0" },
    );
    retenirImage("batiment-b-rdc.png", PIXEL, 1200, 560);
    const xml = ecrireDrawio(s);
    expect(xml).toContain("curved=1;");
    expect(xml).toContain("shape=cloud;");
    expect(xml).toContain("shape=cylinder3;");
    expect(xml).toContain(`image=data:image/png,${PIXEL.slice(PIXEL.indexOf(",") + 1)};`);
    expect(xml).toContain("opacity=50;");
    expect(xml).toContain("locked=1;");
    // L'image de fond vient avant tout le reste dans le fichier : draw.io la dessine dessous.
    expect(xml.indexOf("n_plan")).toBeLessThan(xml.indexOf("n_nuage"));
    const relu = await lireImport(xml, "Bâtiment B.drawio");
    expect(relu.erreurs).toEqual([]);
    expect(relu.schema.cablesCourbes).toBe(true);
    expect(relu.schema.liens[0]?.forme).toBeUndefined();
    expect(relu.schema.liens[0]?.points).toEqual([]);
    expect(relu.schema.equipements[0]?.taille).toBe("grand");
    expect(relu.schema.annotations.map((n) => n.forme)).toEqual(["image", "nuage", "cylindre"]);
    // Le tracé d'une courbe tient en cinq points : ses bouts, et trois points de passage lisses.
    const trace = traceCourbePourDrawio(traceCourbe({ x: 0, y: 0 }, { x: 400, y: 0 }, []));
    expect(trace).toHaveLength(5);
    expect(trace[2]?.y).toBeCloseTo(80, 0);
    expect(traceCourbePourDrawio([{ x: 0, y: 0 }, { x: 1, y: 1 }])).toHaveLength(2);
  });
});

describe("les formes et les images (37C)", () => {
  it("dessine un nuage, un cylindre, une ellipse et un rectangle, leur texte au milieu", () => {
    const forme = (f: Annotation["forme"]): Annotation => ({ id: "n", texte: "Sauvegarde hors site", forme: f, position: { x: 0, y: 0 }, largeur: 160, hauteur: 100 });
    expect(dessinerAnnotation(forme("nuage"))).toMatch(/<path d="M[^"]+C[^"]+Z"/);
    expect(dessinerAnnotation(forme("cylindre"))).toContain(" A80 ");
    expect(dessinerAnnotation(forme("ovale"))).toContain("<ellipse");
    const boite = dessinerAnnotation({ ...forme("boite"), remplissage: "#6a3fb0", couleur: "#6a3fb0" });
    expect(boite).toContain('fill="#6a3fb0" fill-opacity="0.22"');
    expect(boite).toContain('text-anchor="middle"');
    expect(boite).toContain('x="80.0"');
    expect(cadreAnnotation({ id: "n", texte: "", forme: "nuage", position: { x: 3, y: 4 } })).toEqual({ x: 3, y: 4, largeur: 160, hauteur: 100 });
    expect(seRedimensionne(forme("nuage"))).toBe(true);
    expect(seRedimensionne(image({ fond: true }))).toBe(false);
    expect(seRedimensionne(image())).toBe(true);
  });

  it("dessine une image lue, sous tout quand elle est de fond, avec son opacité et sa description", () => {
    const s = deux();
    s.groupes.push({ id: "g_1", nom: "Salle 101", genre: "salle", membres: [], position: { x: 0, y: 0 }, taille: { largeur: 100, hauteur: 100 } });
    s.annotations.push(image({ fond: true, opacite: 0.5, inverser: true }));
    // Pas encore lue : rien ne se dessine.
    expect(dessinerSchema(s)).not.toContain("<image");
    retenirImage("batiment-b-rdc.png", PIXEL, 1200, 560);
    const svg = dessinerSchema(s);
    expect(svg).toContain(`<image href="${PIXEL}" x="-100" y="-80" width="1200" height="560" preserveAspectRatio="none" opacity="0.5" role="img" aria-label="Plan du rez-de-chaussée">`);
    expect(svg.indexOf("<image")).toBeLessThan(svg.indexOf("Salle 101"));
    // L'export reste en clair : seul le canevas demande l'inversion.
    expect(svg).not.toContain("invert(1)");
    expect(dessinerAnnotation(image({ inverser: true }), true)).toContain("filter: invert(1) hue-rotate(180deg)");
    expect(dessinerAnnotation(image({ texte: "" }))).toContain('aria-hidden="true"');
    // Le cadre du dessin tient l'image entière.
    expect(svg).toMatch(/viewBox="-140 -120 /);
  });

  it("lit chaque image une fois, et toutes avant une sortie ; une image illisible ne se dessine pas", async () => {
    const demandes: string[] = [];
    lireImagesAvec(async (fichier) => {
      demandes.push(fichier);
      if (fichier === "absente.png") throw new Error("absente");
      if (fichier === "drole.png") return { type: "text/html", donnees: "" };
      return { type: "image/png", donnees: PIXEL.slice(PIXEL.indexOf(",") + 1) };
    });
    const s = deux();
    s.annotations.push(image(), image({ id: "n_2" }), image({ id: "n_3", fichier: "absente.png" }), image({ id: "n_4", fichier: "drole.png" }));
    await chargerImages(s);
    expect(demandes.sort()).toEqual(["absente.png", "batiment-b-rdc.png", "drole.png"]);
    expect(imageDe("batiment-b-rdc.png")?.url).toBe(PIXEL);
    expect(imageDe("absente.png")).toBeUndefined();
    expect(imageDe("drole.png")).toBeUndefined();
    await chargerImage("batiment-b-rdc.png");
    expect(demandes).toHaveLength(3);
    lireImagesAvec(null);
    expect(await chargerImage("autre.png")).toBeUndefined();
  });
});
