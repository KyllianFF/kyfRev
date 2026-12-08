import { beforeEach, describe, expect, it, vi } from "vitest";

const appels = vi.hoisted(() => ({
  dossier: "C:\\Users\\moi\\Documents" as string | null,
  titres: [] as string[],
  ecrits: [] as { dossier: string; nom: string; octets: Uint8Array }[],
  refus: "",
}));
vi.mock("../api", () => ({
  api: {
    choisirDossier: async (titre: string) => {
      appels.titres.push(titre);
      return appels.dossier;
    },
    exporterSchema: async (dossier: string, nom: string, octets: Uint8Array) => {
      if (appels.refus) throw new Error(appels.refus);
      appels.ecrits.push({ dossier, nom, octets });
      return `${dossier}\\${nom}`;
    },
  },
}));

const { TYPES } = await import("./catalogue");
const { COTE } = await import("./dessin");
const { ecrireBibliothequeDrawio, ecrireDrawio, entreesDeBibliotheque, imageDuType, NOM_BIBLIOTHEQUE } = await import("./drawio");
const { lireImport } = await import("./importation");
const { schemaVide } = await import("./modele");
const { creerEquipement } = await import("./operations");
const { cheminCourt, exporterBibliothequeDrawio } = await import("./sorties");
const { echapperXml, lireXml } = await import("./xml");
type ElementXml = import("./xml").ElementXml;
type Entree = import("./drawio").EntreeDeBibliotheque;

/** Ce que draw.io lit d'une bibliothèque : le texte de `<mxlibrary>`, qui est une liste en JSON. */
function lireBibliotheque(fichier: string): Entree[] {
  const racine = lireXml(fichier);
  if (racine.nom !== "mxlibrary") throw new Error("pas une bibliothèque");
  return JSON.parse(racine.texte) as Entree[];
}

/** La forme d'une entrée : la cellule que draw.io pose sur le dessin quand l'icône y est glissée. */
function formeDe(entree: Entree): { objet: ElementXml; cellule: ElementXml; geometrie: ElementXml; autres: ElementXml[] } {
  const modele = lireXml(entree.xml);
  const racine = modele.enfants[0];
  if (modele.nom !== "mxGraphModel" || racine?.nom !== "root") throw new Error("structure inattendue");
  const objet = racine.enfants.find((e) => e.nom === "object");
  const cellule = objet?.enfants.find((e) => e.nom === "mxCell");
  const geometrie = cellule?.enfants.find((e) => e.nom === "mxGeometry");
  if (!objet || !cellule || !geometrie) throw new Error("forme absente");
  return { objet, cellule, geometrie, autres: racine.enfants.filter((e) => e !== objet) };
}

describe("bibliothèque d'icônes pour draw.io (45E) : le fichier", () => {
  it("est un `<mxlibrary>` bien formé, dont le texte est une liste JSON", () => {
    const fichier = ecrireBibliothequeDrawio();
    const racine = lireXml(fichier);
    expect(racine.nom).toBe("mxlibrary");
    expect(racine.attributs).toEqual({});
    expect(racine.enfants).toEqual([]);
    // Rien que du texte entre les deux balises : le JSON y est échappé, draw.io le retrouve tel quel.
    expect(fichier).toMatch(/^<mxlibrary>[^<>]+<\/mxlibrary>$/);
    expect(fichier.startsWith("<mxlibrary>[{&quot;xml&quot;:&quot;&lt;mxGraphModel&gt;")).toBe(true);
    const entrees = JSON.parse(racine.texte) as unknown;
    expect(Array.isArray(entrees)).toBe(true);
    expect(entrees).toEqual(entreesDeBibliotheque());
  });

  it("porte tout le catalogue : une entrée par type, dans l'ordre de la palette, sans doublon", () => {
    const entrees = lireBibliotheque(ecrireBibliothequeDrawio());
    expect(TYPES).toHaveLength(52);
    expect(entrees).toHaveLength(TYPES.length);
    expect(entrees.map((e) => e.title)).toEqual(TYPES.map((t) => t.nom));
    const types = entrees.map((e) => formeDe(e).objet.attributs.type);
    expect(types).toEqual(TYPES.map((t) => t.type));
    expect(new Set(types).size).toBe(TYPES.length);
  });

  it("donne à chaque entrée sa taille, ses proportions gardées et son nom de la palette", () => {
    for (const entree of lireBibliotheque(ecrireBibliothequeDrawio())) {
      expect(Object.keys(entree).sort()).toEqual(["aspect", "h", "title", "w", "xml"]);
      expect(entree.w, entree.title).toBe(COTE);
      expect(entree.h, entree.title).toBe(COTE);
      expect(entree.aspect, entree.title).toBe("fixed");
      expect(entree.title.trim(), entree.title).not.toBe("");
    }
  });

  it("écrit chaque forme comme une page de draw.io : les deux cellules de base, puis l'icône seule", () => {
    TYPES.forEach((t, i) => {
      const entree = entreesDeBibliotheque()[i];
      if (!entree) throw new Error(t.type);
      const { objet, cellule, geometrie, autres } = formeDe(entree);
      expect(autres.map((c) => [c.nom, c.attributs.id, c.attributs.parent])).toEqual([
        ["mxCell", "0", undefined],
        ["mxCell", "1", "0"],
      ]);
      expect(objet.attributs.label, t.type).toBe(`<span style="font-weight:600">${t.nom.replaceAll("&", "&amp;")}</span>`);
      expect(cellule.attributs.vertex, t.type).toBe("1");
      expect(cellule.attributs.parent, t.type).toBe("1");
      expect(cellule.attributs.edge, t.type).toBeUndefined();
      expect([geometrie.attributs.width, geometrie.attributs.height, geometrie.attributs.as], t.type).toEqual([String(COTE), String(COTE), "geometry"]);
      expect(cellule.attributs.style, t.type).toContain(`image=${imageDuType(t.type)};`);
    });
  });

  it("garde le style et la taille de l'export .drawio, pour chaque type", () => {
    const schema = schemaVide("Tout le catalogue");
    const equipements = TYPES.map((t, i) => creerEquipement(schema, t.type, { x: (i % 8) * 160, y: Math.floor(i / 8) * 160 }));
    schema.equipements.push(...equipements);
    const page = lireXml(ecrireDrawio(schema, "kyfrev")).enfants[0]?.enfants[0]?.enfants[0]?.enfants ?? [];
    const entrees = entreesDeBibliotheque();
    equipements.forEach((e, i) => {
      const exporte = page.find((c) => c.attributs.id === e.id);
      const cellule = exporte?.enfants.find((c) => c.nom === "mxCell");
      const geometrie = cellule?.enfants.find((c) => c.nom === "mxGeometry");
      const entree = entrees[i];
      if (!cellule || !geometrie || !entree) throw new Error(e.type);
      const forme = formeDe(entree);
      expect(forme.cellule.attributs.style, e.type).toBe(cellule.attributs.style);
      expect([forme.geometrie.attributs.width, forme.geometrie.attributs.height], e.type).toEqual([geometrie.attributs.width, geometrie.attributs.height]);
      expect(forme.objet.attributs.type, e.type).toBe(exporte?.attributs.type);
    });
  });

  it("ne dépend d'aucun schéma : deux écritures donnent le même fichier", () => {
    expect(ecrireBibliothequeDrawio()).toBe(ecrireBibliothequeDrawio());
  });
});

describe("bibliothèque d'icônes pour draw.io (45E) : une icône glissée dans draw.io revient dans kyfRev", () => {
  it("est reconnue à l'import, avec son type et son nom", async () => {
    // Ce que draw.io enregistre après avoir posé chaque icône sur une page, relevé dans draw.io 32.8.3 : la même
    // cellule, ses attributs dans son ordre à lui, un identifiant à lui, et pas de `x` ni de `y` quand ils valent zéro.
    const posees = entreesDeBibliotheque().map((entree, i) => {
      const { objet, cellule } = formeDe(entree);
      const [x, y] = [(i % 8) * 160, Math.floor(i / 8) * 160];
      const place = `${x ? ` x="${x}"` : ""}${y ? ` y="${y}"` : ""}`;
      return (
        `<object label="${echapperXml(objet.attributs.label ?? "")}" type="${objet.attributs.type}" id="QXTS9dTUX3kCO_o1ClnQ-${i + 2}">` +
        `<mxCell parent="1" style="${echapperXml(cellule.attributs.style ?? "")}" vertex="1">` +
        `<mxGeometry height="56" width="56"${place} as="geometry"/></mxCell></object>`
      );
    });
    const fichier = [
      '<mxfile host="app.diagrams.net" agent="Mozilla/5.0" version="32.8.3"><diagram name="Page-1" id="p1">',
      '<mxGraphModel dx="2107" dy="1174" grid="1" gridSize="10" guides="1" tooltips="1" connect="1" arrows="1" fold="1" page="1" pageScale="1" pageWidth="850" pageHeight="1100" math="0" shadow="0">',
      '<root><mxCell id="0"/><mxCell id="1" parent="0"/>',
      ...posees,
      "</root></mxGraphModel></diagram></mxfile>",
    ].join("");
    expect(fichier).toContain('<mxGeometry height="56" width="56" as="geometry"/>');
    expect(fichier).toContain('<mxGeometry height="56" width="56" x="160" as="geometry"/>');
    const importe = await lireImport(fichier, "Essai.drawio");
    expect(importe.erreurs).toEqual([]);
    expect(importe.schema.equipements.map((e) => e.type)).toEqual(TYPES.map((t) => t.type));
    expect(importe.schema.equipements.map((e) => e.nom)).toEqual(TYPES.map((t) => t.nom));
  });
});

describe("bibliothèque d'icônes pour draw.io (45E) : l'export", () => {
  beforeEach(() => {
    appels.dossier = "C:\\Users\\moi\\Documents";
    appels.titres = [];
    appels.ecrits = [];
    appels.refus = "";
  });

  it("demande un dossier, y écrit « Icônes kyfRev.xml » et rend le chemin écrit", async () => {
    expect(await exporterBibliothequeDrawio()).toBe("C:\\Users\\moi\\Documents\\Icônes kyfRev.xml");
    expect(appels.titres).toEqual(["Dossier où enregistrer la bibliothèque d'icônes pour draw.io"]);
    expect(appels.ecrits).toHaveLength(1);
    expect(appels.ecrits[0]?.dossier).toBe("C:\\Users\\moi\\Documents");
    expect(appels.ecrits[0]?.nom).toBe(`${NOM_BIBLIOTHEQUE}.xml`);
    expect(new TextDecoder().decode(appels.ecrits[0]?.octets)).toBe(ecrireBibliothequeDrawio());
  });

  it("n'écrit rien si le choix du dossier est annulé", async () => {
    appels.dossier = null;
    expect(await exporterBibliothequeDrawio()).toBeNull();
    expect(appels.ecrits).toEqual([]);
  });

  it("laisse passer le refus de l'application", async () => {
    appels.refus = "dossier protégé";
    await expect(exporterBibliothequeDrawio()).rejects.toThrow("dossier protégé");
  });

  it("raccourcit le chemin écrit à son dernier dossier et à son fichier", () => {
    expect(cheminCourt("C:\\Users\\moi\\Documents\\Icônes kyfRev.xml")).toBe("Documents\\Icônes kyfRev.xml");
    expect(cheminCourt("C:/Users/moi/Documents/Icônes kyfRev (2).xml")).toBe("Documents\\Icônes kyfRev (2).xml");
    expect(cheminCourt("D:\\Icônes kyfRev.xml")).toBe("D:\\Icônes kyfRev.xml");
    expect(cheminCourt("Icônes kyfRev.xml")).toBe("Icônes kyfRev.xml");
    expect(cheminCourt("")).toBe("");
  });

  it("échappe le JSON comme le reste du XML de kyfRev", () => {
    expect(ecrireBibliothequeDrawio()).toBe(`<mxlibrary>${echapperXml(JSON.stringify(entreesDeBibliotheque()))}</mxlibrary>`);
  });
});
