import { describe, expect, it } from "vitest";
import {
  type Annexes,
  compteDe,
  composerDossier,
  dateCourte,
  deplacerSection,
  dossierEnMarkdown,
  feuillesDeLApercu,
  imagesDuDossier,
  nomDeVignette,
  partiesRetenues,
  type Reglages,
  SAUT_DE_PAGE,
  SECTIONS_PAR_DEFAUT,
  titreParDefaut,
} from "./dossier";
import { type Equipement, schemaVide } from "./modele";
import { connecter, creerEquipement } from "./operations";

const port = (e: Equipement, nom: string) => {
  const i = e.interfaces.find((x) => x.nom === nom);
  if (!i) throw new Error(`port ${nom} absent`);
  return { equipement: e.id, interface: i.id };
};

/** Un petit lycée : un routeur sur un bâton, un switch, un PC, deux VLAN et leurs réseaux. */
function lycee() {
  const schema = schemaVide("Réseau du lycée");
  schema.vlans.push(
    { id: "v_1", numero: 10, nom: "Administration", sousReseaux: ["10.0.10.0/24"] },
    { id: "v_2", numero: 99, nom: "Gestion", sousReseaux: ["10.0.99.0/24"], description: "Natif des trunks" },
  );
  const sw = creerEquipement(schema, "switch", { x: 0, y: 0 });
  sw.nom = "SW-Étage1";
  sw.reference = "C2960";
  sw.gestion = { adresse: "10.0.99.11/24", vlan: 99 };
  const pc = creerEquipement(schema, "pc", { x: 0, y: 200 });
  pc.nom = "PC-Accueil";
  pc.passerelle = "10.0.10.254";
  const pcEth = pc.interfaces[0];
  if (pcEth) pcEth.adresses.push({ adresse: "10.0.10.31", prefixe: 24 });
  const routeur = creerEquipement(schema, "routeur", { x: 300, y: 0 });
  routeur.nom = "R-Lycée";
  routeur.gestion = { adresse: "10.0.99.254/24", vlan: 99 };
  routeur.interfaces.push(
    { id: "i_s10", nom: "g0/1.10", genre: "cuivre", nature: "sous-interface", admin: "actif", macs: [], adresses: [{ adresse: "10.0.10.254", prefixe: 24 }] },
    { id: "i_s99", nom: "g0/1.99", genre: "cuivre", nature: "sous-interface", admin: "actif", macs: [], adresses: [{ adresse: "10.0.99.254", prefixe: 24 }], vlan: { mode: "acces", acces: 99 } },
  );
  const lien = connecter(schema, port(sw, "1/5"), port(pc, pcEth?.nom ?? "Ethernet"));
  const swPort = sw.interfaces.find((i) => i.nom === "1/5");
  if (swPort) swPort.vlan = { mode: "acces", acces: 10 };
  const trunk = sw.interfaces.find((i) => i.nom === "1/1");
  if (trunk) trunk.vlan = { mode: "trunk", natif: 99, tagues: "10,99" };
  return { schema, sw, pc, routeur, lien };
}

const sansAnnexes: Annexes = { configs: [], fiches: [], nombreFiches: 0 };
const reglages = (sections = SECTIONS_PAR_DEFAUT): Reglages => ({
  titre: "Réseau du lycée — dossier technique",
  sousTitre: "Projet de fin d'année",
  auteur: "Lina",
  date: "28/11/2026",
  sections,
});

describe("Dossier technique (35A)", () => {
  it("par défaut : tout est coché sauf les fiches liées et le diagnostic, et le titre suit le schéma", () => {
    expect(SECTIONS_PAR_DEFAUT.filter((s) => !s.coche).map((s) => s.cle)).toEqual(["fiches", "diagnostic"]);
    expect(titreParDefaut({ titre: "Réseau du lycée" })).toBe("Réseau du lycée — dossier technique");
    expect(titreParDefaut({ titre: "" })).toBe("Schéma réseau — dossier technique");
    expect(dateCourte(new Date(2026, 10, 8))).toBe("08/11/2026");
  });

  it("compte ce que chaque partie reprend, comme la liste de la fenêtre", () => {
    const { schema } = lycee();
    const annexes: Annexes = {
      configs: [{ equipement: "x", config: { nom: "a.txt", libelle: "running-config", origine: "importee", le: "2026-11-28T14:02:00" }, texte: "hostname SW" }],
      fiches: [],
      nombreFiches: 3,
    };
    expect(compteDe("garde", schema, annexes)).toBe("");
    expect(compteDe("schema", schema, annexes)).toBe("1");
    expect(compteDe("adressage", schema, annexes)).toBe("2 réseaux");
    expect(compteDe("vlan", schema, annexes)).toBe("2");
    expect(compteDe("inventaire", schema, annexes)).toBe("3 équipements");
    expect(compteDe("ports", schema, annexes)).toBe("1 switch");
    expect(compteDe("configs", schema, annexes)).toBe("1, datées");
    expect(compteDe("configs", schema, sansAnnexes)).toBe("0");
    expect(compteDe("fiches", schema, annexes)).toBe("3");
    expect(compteDe("diagnostic", schema, annexes)).toMatch(/^\d+ points?$/);
    schema.pages = [
      { id: "p1", nom: "Cœur" },
      { id: "p2", nom: "Étage 2" },
    ];
    for (const e of schema.equipements) e.page = "p1";
    const pc = schema.equipements.find((e) => e.nom === "PC-Accueil");
    if (pc) pc.page = "p2";
    expect(compteDe("schema", schema, annexes)).toBe("2, une par feuille");
  });

  it("compose les pages dans l'ordre choisi : garde et sommaire, schéma, adressage avec ses passerelles", () => {
    const { schema } = lycee();
    const pages = composerDossier(schema, reglages(), sansAnnexes);
    expect(pages.map((p) => p.section)).toEqual(["garde", "garde", "schema", "adressage", "vlan", "inventaire", "ports", "configs"]);
    const sommaire = pages[1]?.blocs.find((b) => b.genre === "liste");
    expect(sommaire).toEqual({
      genre: "liste",
      numerotee: true,
      elements: ["Pages du schéma", "Plan d'adressage", "VLAN", "Inventaire", "Ports par switch", "Configurations jointes"],
    });
    const adressage = pages[3];
    expect(adressage?.blocs[0]).toEqual({ genre: "titre", niveau: 2, texte: "2. Plan d'adressage" });
    const reseaux = adressage?.blocs.find((b) => b.genre === "tableau");
    expect(reseaux?.genre === "tableau" && reseaux.lignes).toEqual([
      ["10.0.10.0/24", "10", "Administration", "10.0.10.254", ".31 – .254", "2"],
      ["10.0.99.0/24", "99", "Gestion", "—", ".11 – .254", "2"],
    ]);
    const titres = adressage?.blocs.filter((b) => b.genre === "titre").map((b) => (b.genre === "titre" ? b.texte : ""));
    expect(titres).toContain("Équipements administrables (VLAN 99)");
    expect(titres).toContain("Passerelles : sous-interfaces de R-Lycée");
    const passerelles = adressage?.blocs.at(-1);
    expect(passerelles?.genre === "tableau" && passerelles.lignes).toEqual([
      ["g0/1.10", "10", "10.0.10.254/24", "Administration"],
      ["g0/1.99", "99", "10.0.99.254/24", "Gestion"],
    ]);
  });

  it("les ports des switchs disent leur mode et ce qui est au bout du câble", () => {
    const { schema } = lycee();
    const pages = composerDossier(schema, reglages(), sansAnnexes);
    const ports = pages.find((p) => p.section === "ports");
    const tableau = ports?.blocs.find((b) => b.genre === "tableau");
    expect(tableau?.genre === "tableau" && tableau.lignes).toContainEqual(["1/5", "Accès 10", expect.stringContaining("PC-Accueil"), ""]);
    expect(tableau?.genre === "tableau" && tableau.lignes).toContainEqual(["1/1", "Trunk · natif 99 · T 10,99", "—", ""]);
    expect(ports?.blocs.at(-1)).toMatchObject({ genre: "texte", discret: true });
  });

  it("l'ordre glissé se garde, la garde reste en tête, et les fiches vont en annexe à la demande", () => {
    const sections = deplacerSection(
      SECTIONS_PAR_DEFAUT.map((s) => (s.cle === "fiches" || s.cle === "diagnostic" ? { ...s, coche: true } : s)),
      0,
      3,
    );
    expect(partiesRetenues(sections)[0]).toBe("garde");
    expect(deplacerSection(sections, 0, 0)).toEqual(sections);
    expect(deplacerSection(sections, -1, 2)).toEqual(sections);
    const { schema } = lycee();
    const pages = composerDossier(schema, reglages(sections), { configs: [], fiches: [{ titre: "VLAN et trunks", corps: "## Rappel\n\nUn trunk transporte plusieurs VLAN." }], nombreFiches: 1 });
    const annexe = pages.filter((p) => p.section === "fiches");
    expect(annexe[0]?.blocs[0]).toMatchObject({ texte: expect.stringContaining("Annexe : fiches liées") });
    expect(annexe[1]?.blocs[1]).toEqual({ genre: "markdown", texte: "## Rappel\n\nUn trunk transporte plusieurs VLAN." });
    expect(pages.at(-1)?.section).toBe("diagnostic");
    const vide = composerDossier(schema, reglages(sections), sansAnnexes).filter((p) => p.section === "fiches");
    expect(vide).toHaveLength(1);
  });

  it("le Markdown sépare les pages par un saut de page, protège le texte et nomme les images", () => {
    const { schema, sw } = lycee();
    sw.nom = "SW|*Cœur*";
    const pages = composerDossier(schema, reglages(), {
      configs: [{ equipement: sw.id, config: { nom: "c.txt", libelle: "running-config", origine: "importee", le: "2026-11-28T14:02:00" }, texte: "hostname SW\n```\n" }],
      fiches: [],
      nombreFiches: 0,
    });
    const md = dossierEnMarkdown(pages);
    expect(md.split(SAUT_DE_PAGE)).toHaveLength(pages.length);
    expect(md.startsWith("# Réseau du lycée — dossier technique\n\nProjet de fin d'année\n\nLina\n\n*28/11/2026*")).toBe(true);
    expect(md).toContain("![Réseau du lycée](images/schema-1.png)");
    expect(md).toContain("SW\\|\\*Cœur\\*");
    expect(md).toContain("````text\nhostname SW\n```\n````");
    expect(md).toContain("Jointe le 28/11/2026, 14:02.");
    expect(imagesDuDossier(pages)).toEqual([{ fichier: "images/schema-1.png", titre: "Réseau du lycée", page: expect.any(String) }]);
  });

  it("un schéma vide le dit dans chaque partie, sans tableau vide", () => {
    const schema = schemaVide("Vide");
    const pages = composerDossier(schema, reglages(SECTIONS_PAR_DEFAUT.map((s) => ({ ...s, coche: s.cle !== "garde" }))), sansAnnexes);
    for (const page of pages.filter((p) => p.section !== "schema")) {
      expect(page.blocs.some((b) => b.genre === "texte" && b.discret)).toBe(true);
    }
    expect(pages[0]?.blocs[0]).toEqual({ genre: "titre", niveau: 2, texte: "1. Pages du schéma" });
    expect(compteDe("diagnostic", schema, sansAnnexes)).toBe("0 point");
  });

  it("le diagnostic liste ses constats, et ne dit rien quand il n'y a rien", () => {
    const { schema, pc } = lycee();
    pc.passerelle = "192.168.5.1";
    const pages = composerDossier(schema, reglages(SECTIONS_PAR_DEFAUT.map((s) => ({ ...s, coche: s.cle === "diagnostic" }))), sansAnnexes);
    expect(pages[0]?.blocs[1]).toMatchObject({ genre: "liste" });
  });

  it("l'aperçu coupe un long tableau en feuilles et nomme les vignettes", () => {
    const schema = schemaVide("Grand");
    for (let n = 0; n < 70; n++) creerEquipement(schema, "pc", { x: n * 10, y: 0 });
    const pages = composerDossier(schema, reglages(), sansAnnexes);
    const feuilles = feuillesDeLApercu(pages);
    const inventaire = feuilles.filter((f) => f.section === "inventaire");
    expect(inventaire.length).toBeGreaterThan(1);
    expect(inventaire.flatMap((f) => f.blocs.filter((b) => b.genre === "tableau").flatMap((b) => (b.genre === "tableau" ? b.lignes : []))).length).toBe(70);
    const rang = feuilles.indexOf(inventaire[1] as (typeof feuilles)[number]);
    expect(nomDeVignette(feuilles, rang)).toBe("Inventaire 2");
    expect(nomDeVignette(feuilles, 0)).toBe("Garde");
    expect(nomDeVignette(feuilles, 1)).toBe("Sommaire");
    expect(nomDeVignette(feuilles, 99)).toBe("");
    expect(nomDeVignette(feuilles, feuilles.findIndex((f) => f.section === "configs"))).toBe("Config.");
  });

  it("les interfaces VLAN d'un switch de cœur sont ses passerelles, leur VLAN tiré de leur nom", () => {
    const { schema, sw } = lycee();
    sw.interfaces.push({ id: "i_v20", nom: "Vlan20", genre: "virtuel", nature: "vlan", admin: "actif", macs: [], adresses: [{ adresse: "10.0.20.254", prefixe: 24 }] });
    const adressage = composerDossier(schema, reglages(), sansAnnexes).find((p) => p.section === "adressage");
    const titres = adressage?.blocs.flatMap((b) => (b.genre === "titre" ? [b.texte] : []));
    expect(titres).toContain("Passerelles : interfaces VLAN de SW-Étage1");
    const tableau = adressage?.blocs[adressage.blocs.findIndex((b) => b.genre === "titre" && b.texte.includes("SW-Étage1")) + 1];
    expect(tableau?.genre === "tableau" && tableau.lignes[0]?.slice(0, 2)).toEqual(["Vlan20", "20"]);
    const routeur = schema.equipements.find((e) => e.nom === "R-Lycée");
    routeur?.interfaces.push({ id: "i_svi", nom: "Loopback", genre: "virtuel", nature: "vlan", admin: "actif", macs: [], adresses: [{ adresse: "10.9.9.9", prefixe: 32 }] });
    const melange = composerDossier(schema, reglages(), sansAnnexes).find((p) => p.section === "adressage");
    expect(melange?.blocs.some((b) => b.genre === "titre" && b.texte === "Passerelles : interfaces de R-Lycée")).toBe(true);
  });
});
