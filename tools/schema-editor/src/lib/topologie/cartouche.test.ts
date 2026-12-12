import { afterEach, describe, expect, it, vi } from "vitest";
import { dessinerSchema, largeurDuCartouche } from "./dessin";
import { ecrireSchema, lireSchema } from "./format";
import { schemaVide } from "./modele";
import { creerEquipement } from "./operations";
import { cartoucheDe, dimensionsSvg, FEUILLE_IMAGE, FEUILLE_IMPRESSION, lireEtabliPar, retenirEtabliPar, svgAutonome } from "./sorties";
import { vue } from "./vues";

// Rangée 52E : le cartouche et la légende d'une feuille exportée ou imprimée. Ils ne sont pas des objets du plan.

const jour = new Date(2026, 11, 12);

function salle(titre = "BIDULAB") {
  const schema = schemaVide(titre);
  creerEquipement(schema, "routeur", { x: 0, y: 0 });
  creerEquipement(schema, "switch", { x: 900, y: 300 });
  return schema;
}

describe("le cartouche (52E)", () => {
  it("lit ce que le schéma sait déjà : titre, vue, page et son rang, date du jour, révision", () => {
    const schema = salle();
    schema.revision = 7;
    expect(cartoucheDe(schema, undefined, undefined, "", jour)).toEqual({
      titre: "BIDULAB",
      sousTitre: "Schéma réseau · vue physique",
      page: "Page 1 · 1 / 1",
      date: "12/12/2026",
      revision: 7,
    });
    schema.pages = [
      { id: "p1", nom: "Montfictif" },
      { id: "p2", nom: "Sudvil" },
    ];
    expect(cartoucheDe(schema, vue("logique"), "p2", "  Service réseau  ", new Date(2027, 0, 5))).toEqual({
      titre: "BIDULAB",
      sousTitre: "Schéma réseau · vue logique et vlan",
      page: "Sudvil · 2 / 2",
      date: "05/01/2027",
      revision: 7,
      etabliPar: "Service réseau",
    });
    // Une page inconnue : la première ; un schéma sans titre ni révision : son nom par défaut, pas de numéro.
    schema.titre = "";
    delete schema.revision;
    expect(cartoucheDe(schema, undefined, "ailleurs", "", jour)).toMatchObject({ titre: "Schéma réseau", page: "Montfictif · 1 / 2" });
    expect(cartoucheDe(schema, undefined, undefined, "", jour).revision).toBeUndefined();
  });

  it("se pose sous le plan, à droite, sans rien recouvrir ; « Établi par » reste un tiret tant qu'on ne l'a pas saisi", () => {
    const schema = salle();
    schema.revision = 3;
    const sans = svgAutonome(schema, undefined, undefined, { cartouche: false, legende: false, etabliPar: "Moi" });
    const avec = svgAutonome(schema, undefined, undefined, { cartouche: true, legende: false, etabliPar: "" }, jour);
    expect(sans).not.toContain("data-cartouche");
    expect(sans).not.toContain("Moi");
    expect(avec).toContain("data-cartouche");
    for (const texte of [">BIDULAB<", ">Schéma réseau · vue physique<", ">PAGE<", ">Page 1 · 1 / 1<", ">DATE<", ">12/12/2026<", ">RÉVISION<", ">3<", ">ÉTABLI PAR<", ">—<"]) expect(avec).toContain(texte);
    // La bande du bas s'ajoute sous le plan : la feuille grandit, le plan garde sa place.
    expect(dimensionsSvg(avec).hauteur).toBe(dimensionsSvg(sans).hauteur + 62);
    expect(dimensionsSvg(avec).largeur).toBe(dimensionsSvg(sans).largeur);
    const y = Number(/data-cartouche=""><rect x="[-\d.]+" y="([-\d.]+)"/.exec(avec)?.[1]);
    const [, , , bas] = (/viewBox="([-\d. ]+)"/.exec(sans)?.[1] ?? "").split(" ").map(Number);
    const haut = Number((/viewBox="([-\d. ]+)"/.exec(sans)?.[1] ?? "").split(" ")[1]);
    expect(y).toBe(haut + (bas ?? 0) + 8);
    const nomme = svgAutonome(schema, undefined, undefined, { cartouche: true, legende: false, etabliPar: "Service <réseau>" }, jour);
    expect(nomme).toContain(">Service &lt;réseau&gt;<");
  });

  it("à côté de la légende s'il y a la place, dessous sinon ; une feuille étroite s'élargit pour lui", () => {
    const large = salle();
    const legende = svgAutonome(large, undefined, undefined, FEUILLE_IMAGE);
    const tout = svgAutonome(large, undefined, undefined, { ...FEUILLE_IMPRESSION }, jour);
    expect(legende).not.toContain("data-cartouche");
    expect(dimensionsSvg(tout).hauteur).toBe(Math.max(dimensionsSvg(legende).hauteur, dimensionsSvg(svgAutonome(large, undefined, undefined, { cartouche: false, legende: false, etabliPar: "" })).hauteur + 62));

    const etroit = schemaVide("Un très long titre de schéma pour une toute petite page");
    creerEquipement(etroit, "routeur", { x: 0, y: 0 });
    const seul = svgAutonome(etroit, undefined, undefined, FEUILLE_IMAGE);
    const dessous = svgAutonome(etroit, undefined, undefined, FEUILLE_IMPRESSION, jour);
    const cartouche = cartoucheDe(etroit, undefined, undefined, "", jour);
    expect(dimensionsSvg(dessous).largeur).toBe(largeurDuCartouche(cartouche) + 24);
    expect(dimensionsSvg(dessous).largeur).toBeGreaterThan(dimensionsSvg(seul).largeur);
    expect(dimensionsSvg(dessous).hauteur).toBe(dimensionsSvg(seul).hauteur + 62);
    // Un titre démesuré est coupé : le cartouche garde une largeur raisonnable.
    const long = dessinerSchema(etroit, { cartouche: { ...cartouche, titre: "x".repeat(200), etabliPar: "y".repeat(200), page: "z".repeat(200) } });
    expect(long).toContain(`>${"x".repeat(47)}…<`);
    expect(long).toContain(`>${"y".repeat(39)}…<`);
  });

  it("la révision s'écrit dans le schéma et se relit ; une valeur absurde est laissée", () => {
    const schema = salle();
    expect(ecrireSchema(schema)).not.toContain("revision");
    schema.revision = 12;
    expect(lireSchema(ecrireSchema(schema)).schema.revision).toBe(12);
    expect(lireSchema(JSON.stringify({ ...JSON.parse(ecrireSchema(schema)), revision: "douze" })).schema.revision).toBeUndefined();
  });
});

describe("« Établi par » (52E)", () => {
  afterEach(() => vi.unstubAllGlobals());

  it("vide au départ ; gardé sur ce poste une fois saisi, oublié quand on le vide", () => {
    const garde = new Map<string, string>();
    vi.stubGlobal("localStorage", {
      getItem: (cle: string) => garde.get(cle) ?? null,
      setItem: (cle: string, valeur: string) => void garde.set(cle, valeur),
      removeItem: (cle: string) => void garde.delete(cle),
    });
    expect(lireEtabliPar()).toBe("");
    retenirEtabliPar(`  ${"n".repeat(80)}  `);
    expect(lireEtabliPar()).toBe("n".repeat(60));
    retenirEtabliPar("   ");
    expect([lireEtabliPar(), garde.size]).toEqual(["", 0]);
  });

  it("sans stockage, ou s'il refuse, rien ne casse", () => {
    vi.stubGlobal("localStorage", undefined);
    retenirEtabliPar("Moi");
    expect(lireEtabliPar()).toBe("");
    const refus = () => {
      throw new Error("refusé");
    };
    vi.stubGlobal("localStorage", { getItem: refus, setItem: refus, removeItem: refus });
    retenirEtabliPar("Moi");
    retenirEtabliPar("");
    expect(lireEtabliPar()).toBe("");
  });
});
