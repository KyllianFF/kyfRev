import { afterEach, describe, expect, it } from "vitest";
import { erreursStructurelles } from "./format";
import { imageDe, oublierImages } from "./images";
import { bilanImport, choixRetenus, lireFichierAImporter, remarquesImport, retenirChoix } from "./importation";
import { appliquerChoix, lireVisio, nomNormalise, PHRASE_VSD, prefixeDuMasque, typePropose, typeReconnu } from "./visio";
import { ecrireZip, partiesDeReference, PNG_PIXEL, vsdxDeReference } from "./visio.exemple";
import { ArchiveZip } from "./zip";

// 37B : ouvrir un fichier Visio (.vsdx) sans Visio. Le fichier de référence est écrit à la main (visio.exemple.ts).

afterEach(() => oublierImages());

/** Un stockage du poste en mémoire, le temps d'un essai. */
function stockage(): Storage {
  const valeurs = new Map<string, string>();
  return {
    get length() {
      return valeurs.size;
    },
    clear: () => valeurs.clear(),
    getItem: (cle) => valeurs.get(cle) ?? null,
    key: (i) => [...valeurs.keys()][i] ?? null,
    removeItem: (cle) => void valeurs.delete(cle),
    setItem: (cle, valeur) => void valeurs.set(cle, valeur),
  };
}

describe("l'archive ZIP", () => {
  it("lit des entrées compressées et stockées, et refuse ce qui n'en est pas une", async () => {
    for (const compresser of [true, false]) {
      const zip = new ArchiveZip(await ecrireZip([["a/b.txt", "bonjour"], ["c.png", PNG_PIXEL]], compresser));
      expect(zip.noms).toEqual(["a/b.txt", "c.png"]);
      expect(zip.a("a/b.txt")).toBe(true);
      expect(await zip.texte("a/b.txt")).toBe("bonjour");
      expect(await zip.octets("c.png")).toEqual(PNG_PIXEL);
      expect(await zip.octets("absent")).toBeUndefined();
    }
    expect(() => new ArchiveZip(new TextEncoder().encode("pas une archive du tout, vraiment pas"))).toThrow("ce n'est pas une archive ZIP");
  });
});

describe("les formes reconnues de Visio", () => {
  it("reconnaît le nom universel et le nom français, sans numéro d'instance ni accent", () => {
    expect(nomNormalise("Point d'accès.12")).toBe("point d'acces");
    expect(typeReconnu(["Switch.4"])).toBe("switch");
    expect(typeReconnu(["Commutateur"])).toBe("switch");
    expect(typeReconnu(["Rack server"])).toBe("serveur");
    expect(typeReconnu(["Station de travail"])).toBe("pc");
    expect(typeReconnu(["Ordinateur portable"])).toBe("portable");
    expect(typeReconnu(["Wireless access point"])).toBe("point-acces");
    expect(typeReconnu(["Nuage"])).toBe("internet");
    expect(typeReconnu(["Pare-feu"])).toBe("pare-feu");
    expect(typeReconnu(["Catalyst 9300-48P"])).toBeUndefined();
  });

  it("propose un type d'après le nom d'une forme inconnue, et dit le mot qui le propose", () => {
    expect(typePropose("Catalyst 9300-48P")).toEqual({ type: "switch", mot: "Catalyst" });
    expect(typePropose("Baie 42U")).toEqual({ type: "baie", mot: "Baie" });
    expect(typePropose("Lecteur de badges")).toBeUndefined();
    expect(typePropose("Écran de salle")).toBeUndefined();
  });

  it("donne le préfixe d'un masque en points", () => {
    expect(prefixeDuMasque("255.255.255.0")).toBe(24);
    expect(prefixeDuMasque("255.255.252.0")).toBe(22);
    expect(prefixeDuMasque("255.255.255.255")).toBe(32);
    expect(prefixeDuMasque("255.0.255.0")).toBeUndefined();
    expect(prefixeDuMasque("pas un masque")).toBeUndefined();
  });
});

describe("l'import d'un fichier Visio (37B)", () => {
  it("fait des pages des pages, des formes des équipements, des connecteurs des câbles, des conteneurs des zones", async () => {
    const { schema, erreurs, compteRendu, images } = await lireVisio(await vsdxDeReference(), "C:\\Réseaux\\Réseau siège.vsdx");
    expect(erreurs).toEqual([]);
    expect(erreursStructurelles(schema)).toEqual([]);
    expect(schema.titre).toBe("Réseau siège");
    // L'arrière-plan « Cartouche » n'est pas une page.
    expect(schema.pages?.map((p) => p.nom)).toEqual(["Rez-de-chaussée", "Étage 1"]);
    const [rdc, etage] = schema.pages ?? [];
    const parNom = (nom: string) => schema.equipements.find((e) => e.nom === nom);

    // Reconnus à leur forme, nommés par leur texte, leurs données lues ; les pouces deviennent des pixels (96 par pouce).
    expect(parNom("SW-RDC")).toMatchObject({
      type: "switch",
      page: rdc?.id,
      position: { x: 192, y: 240 },
      gestion: { adresse: "10.1.0.2/24" },
      nomHote: "sw-rdc.siege.local",
      fabricant: "Cisco",
      reference: "C9200-24T",
    });
    expect(parNom("R-RDC")?.type).toBe("routeur");
    expect(parNom("AP-E1-01")).toMatchObject({ type: "point-acces", page: etage?.id });
    // Inconnues : le nom propose un type (Catalyst : switch), sinon Générique ; un groupe sans maître se lit dedans.
    expect(parNom("SW-E1-B")?.type).toBe("switch");
    expect(parNom("Lecteur de badges")).toMatchObject({ type: "generique", position: { x: 768, y: 240 } });

    // Le conteneur est une zone, avec ce qu'il contient.
    expect(schema.groupes).toHaveLength(1);
    expect(schema.groupes[0]).toMatchObject({ nom: "Bureaux nord", genre: "zone", membres: [parNom("SW-E1-B")?.id], page: rdc?.id });

    // Les connecteurs gardent leur tracé : droit, à angle (son coin gardé), courbe ; un connecteur libre est laissé.
    const entre = (a: string, b: string) =>
      schema.liens.find((l) => [l.a.equipement, l.b.equipement].sort().join() === [parNom(a)?.id, parNom(b)?.id].sort().join());
    expect(entre("SW-RDC", "R-RDC")?.forme).toBeUndefined();
    expect(entre("SW-E1-B", "R-RDC")).toMatchObject({ forme: "coudee", points: [{ x: 480, y: 624 }] });
    expect(entre("AP-E1-01", "SW-E1")).toMatchObject({ forme: "courbe", points: [] });

    // Le texte, la forme simple, l'image (posée comme image du schéma, gardée en mémoire jusqu'à « Garder »).
    expect(schema.annotations.find((n) => n.forme === "texte")?.texte).toBe("Rez-de-chaussée");
    expect(schema.annotations.find((n) => n.forme === "boite")?.texte).toBe("Sauvegarde");
    const image = schema.annotations.find((n) => n.forme === "image");
    expect(image).toMatchObject({ fichier: "reseau-siege-image1.png", largeur: 96, hauteur: 72 });
    expect(images).toEqual([{ nom: "reseau-siege-image1.png", octets: PNG_PIXEL }]);
    expect(imageDe("reseau-siege-image1.png")?.url).toMatch(/^data:image\/png;base64,/);

    // Le compte rendu.
    const v = compteRendu.visio;
    expect(compteRendu).toMatchObject({ equipements: 6, cables: 3, sansExtremite: 1, pages: 2, textes: 1 });
    expect(v).toMatchObject({ fichier: "Réseau siège.vsdx", nomsPages: ["Rez-de-chaussée", "Étage 1"], reconnus: 3, adresses: 1, nomsHotes: 1, conteneurs: 1, formes: 1, images: 1, imagesLaissees: 0, arrierePlans: ["Cartouche"], trace: "divers" });
    expect(v?.inconnues.map((f) => [f.nom, f.ids.length, f.type, f.mot])).toEqual([
      ["Catalyst 9300-48P", 2, "switch", "Catalyst"],
      ["Lecteur de badges", 1, "generique", undefined],
    ]);
    expect(bilanImport(compteRendu)).toEqual([
      "6 équipements, dont 3 reconnus à leur forme Visio",
      "3 câbles, tirés des connecteurs, chacun avec son tracé du fichier",
      "1 adresse et 1 nom d'hôte, lus dans les données des formes",
      "1 conteneur devenu une zone, 1 texte, 1 forme",
    ]);
    expect(remarquesImport(compteRendu).map((r) => r.texte)).toEqual([
      "1 connecteur sans extrémité, laissé de côté",
      "1 image, posée comme image",
      "L'arrière-plan « Cartouche », les calques, les couleurs et les polices de Visio ne sont pas repris",
    ]);
  });

  it("applique les types choisis aux formes inconnues, et retient ces choix pour le prochain import", async () => {
    const globalAvecStockage = globalThis as unknown as { localStorage?: Storage };
    const avant = globalAvecStockage.localStorage;
    globalAvecStockage.localStorage = stockage();
    try {
      const lu = await lireVisio(await vsdxDeReference(false), "Réseau siège.vsdx");
      const inconnues = lu.compteRendu.visio?.inconnues ?? [];
      const choix = new Map([["Lecteur de badges", "iot"], ["Catalyst 9300-48P", "switch"]]);
      expect(appliquerChoix(lu.schema, inconnues, choix)).toBe(1);
      expect(lu.schema.equipements.find((e) => e.nom === "Lecteur de badges")?.type).toBe("iot");
      // Un type inconnu du catalogue ne s'applique pas.
      expect(appliquerChoix(lu.schema, inconnues, new Map([["Lecteur de badges", "fusée"]]))).toBe(0);

      expect(choixRetenus()).toEqual({});
      retenirChoix(choix);
      expect(choixRetenus()).toEqual({ "lecteur de badges": "iot", "catalyst 9300-48p": "switch" });
      const relu = await lireVisio(await vsdxDeReference(), "Réseau siège.vsdx", choixRetenus());
      const lecteur = relu.compteRendu.visio?.inconnues.find((f) => f.nom === "Lecteur de badges");
      expect(lecteur).toMatchObject({ type: "iot", retenu: true });
      expect(relu.schema.equipements.find((e) => e.nom === "Lecteur de badges")?.type).toBe("iot");
      // Un stockage illisible ne retient rien.
      globalAvecStockage.localStorage?.setItem("kyfrev.schemas.choix-visio", "[1,2]");
      expect(choixRetenus()).toEqual({});
    } finally {
      globalAvecStockage.localStorage = avant;
    }
  });

  it("refuse un ancien .vsd avec la phrase qui dit quoi faire, et ce qui n'est pas un dessin Visio", async () => {
    const lecteurs = { texte: async () => "{}", visio: async () => "" };
    await expect(lireFichierAImporter("C:\\a\\vieux.VSD", lecteurs)).rejects.toThrow(PHRASE_VSD);
    expect(PHRASE_VSD).toBe("Un ancien fichier Visio (.vsd) ne se lit pas : dans Visio, « Enregistrer sous », type « Dessin Visio (*.vsdx) ».");
    await expect(lireVisio(new Uint8Array([1, 2, 3]), "x.vsdx")).rejects.toThrow("ce n'est pas un dessin Visio (.vsdx) : l'archive est illisible");
    await expect(lireVisio(await ecrireZip([["a.txt", "x"]]), "x.vsdx")).rejects.toThrow("il n'a pas de document Visio");
    const sansPages = await ecrireZip(partiesDeReference(["visio/pages/pages.xml"]));
    await expect(lireVisio(sansPages, "x.vsdx")).rejects.toThrow("ce dessin Visio n'a aucune page");
    // Le .vsdx passe par le lecteur des octets, en base 64.
    const octets = await vsdxDeReference();
    let binaire = "";
    for (const o of octets) binaire += String.fromCharCode(o);
    const importe = await lireFichierAImporter("C:\\a\\Réseau siège.vsdx", { texte: async () => "{}", visio: async () => btoa(binaire) });
    expect(importe.compteRendu?.visio?.fichier).toBe("Réseau siège.vsdx");
  });

  it("lit une page seule sans faire de pages, et laisse une image d'un format qu'il ne montre pas", async () => {
    const parties = partiesDeReference(["visio/pages/page2.xml"]).map(([nom, contenu]): [string, Uint8Array | string] => {
      if (nom === "visio/pages/pages.xml") return [nom, (contenu as string).replace(/<Page ID="1"[\s\S]*?<\/Page>/, "")];
      if (nom === "visio/media/image1.png") return [nom, new Uint8Array([0x01, 0x00, 0x00, 0x00])];
      return [nom, contenu];
    });
    const lu = await lireVisio(await ecrireZip(parties), "Plan.vsdx");
    expect(lu.schema.pages).toBeUndefined();
    expect(lu.schema.format).toBe(2);
    expect(lu.compteRendu.visio?.nomsPages).toEqual(["Rez-de-chaussée"]);
    expect(lu.compteRendu.visio?.imagesLaissees).toBe(1);
    expect(lu.images).toEqual([]);
    expect(remarquesImport(lu.compteRendu).map((r) => r.texte)).toContain("1 image d'un format que kyfRev ne montre pas (EMF, WMF), laissée de côté");
  });
});
