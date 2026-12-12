import { describe, expect, it } from "vitest";
import { affichageDe, type Etiquette, mettreEnPage, PLACE_DU_PORT } from "./dessin";
import { debitCourt, debitDuLien, type Equipement, type Lien, type Schema, schemaVide } from "./modele";
import { ajouterInterface, connecter, creerEquipement } from "./operations";
import { vue } from "./vues";

// La pilule « port · débit » (51B) : partout où un port s'écrit, le débit de son câble s'écrit avec lui, à 22 % et à 78 %
// du câble.
function deux(ecart = 600): { s: Schema; a: Equipement; b: Equipement; lien: Lien } {
  const s = schemaVide("Pilule");
  const a = creerEquipement(s, "switch", { x: 0, y: 0 });
  const b = creerEquipement(s, "switch", { x: ecart, y: 0 });
  const bout = (e: Equipement, nom: string, vitesse?: number) => {
    const i = ajouterInterface(s, e.id);
    i.nom = nom;
    if (vitesse) i.vitesse = vitesse;
    else delete i.vitesse;
    return { equipement: e.id, interface: i.id };
  };
  const lien = connecter(s, bout(a, "Gi0/1", 10000), bout(b, "Te1/0/1", 10000));
  s.affichage = { ports: true };
  return { s, a, b, lien };
}
const ports = (s: Schema, options = {}): Etiquette[] =>
  [...mettreEnPage(s, vue("physique"), new Set(), undefined, options).etiquettes.values()].flat().filter((e) => e.genre === "port");

describe("le débit en court", () => {
  it("s'écrit en G ou en M, avec une décimale au plus", () => {
    expect([10000, 1000, 2500, 100, 40000, 10].map(debitCourt)).toEqual(["10G", "1G", "2,5G", "100M", "40G", "10M"]);
    expect([undefined, 0, -5].map(debitCourt)).toEqual(["", "", ""]);
  });

  it("est celui que le câble documente, sinon le plus lent de ses deux ports", () => {
    const { s, a, lien } = deux();
    // Le câble reprend le débit de ses ports quand on le branche.
    expect(lien.debit).toBe(10000);
    delete lien.debit;
    expect(debitDuLien(s, lien)).toBe(10000);
    const port = a.interfaces.find((i) => i.id === lien.a.interface);
    if (port) port.vitesse = 1000;
    expect(debitDuLien(s, lien)).toBe(1000);
    if (port) delete port.vitesse;
    expect(debitDuLien(s, lien)).toBe(10000);
    lien.debit = 100;
    expect(debitDuLien(s, lien)).toBe(100);
  });
});

describe("la pilule « port · débit »", () => {
  it("écrit le débit après le port, aux deux bouts, à 22 % et à 78 % du câble", () => {
    const { s, lien } = deux();
    const page = mettreEnPage(s, vue("physique"), new Set());
    const [pa, pb] = ["port-a", "port-b"].map((cle) => page.etiquettes.get(lien.id)?.find((e) => e.cle === cle)) as [Etiquette, Etiquette];
    expect([pa.texte, pb.texte]).toEqual(["Gi0/1 · 10G", "Te1/0/1 · 10G"]);
    const trace = page.liens[0]?.trace ?? [];
    const [debut, fin] = [trace[0]?.x ?? 0, trace.at(-1)?.x ?? 0];
    const part = (e: Etiquette) => (e.x - debut) / (fin - debut);
    expect(PLACE_DU_PORT).toBe(0.22);
    expect(Math.abs(part(pa) - 0.22)).toBeLessThan(0.01);
    expect(Math.abs(part(pb) - 0.78)).toBeLessThan(0.01);
  });

  it("ne dit rien d'un câble sans débit connu, et coupe le nom du port, jamais le débit", () => {
    const { s, a, b, lien } = deux();
    for (const e of [a, b]) for (const i of e.interfaces) delete i.vitesse;
    delete lien.debit;
    expect(ports(s).map((e) => e.texte)).toEqual(["Gi0/1", "Te1/0/1"]);
    lien.debit = 2500;
    const long = a.interfaces.find((i) => i.id === lien.a.interface);
    if (long) long.nom = "TenGigabitEthernet1/0/48-uplink";
    const [pa] = ports(s) as [Etiquette];
    expect(pa.texte.endsWith(" · 2,5G")).toBe(true);
    expect(pa.texte).toContain("…");
  });

  it("se tait en révision, où la pastille d'un port caché est un champ, et en « Épuré », où les ports sont tus", () => {
    const { s } = deux();
    expect(ports(s, { sansParalleles: true }).map((e) => e.texte)).toEqual(["Gi0/1", "Te1/0/1"]);
    s.affichage = { ports: true, densite: "epure" };
    expect(ports(s)).toEqual([]);
  });

  it("sur un faisceau, ne dit le débit que si le schéma le demande : compté, et aucun si les débits diffèrent", () => {
    const s = schemaVide("Faisceau");
    const a = creerEquipement(s, "switch", { x: 0, y: 0 });
    const b = creerEquipement(s, "switch", { x: 600, y: 0 });
    const bout = (e: Equipement, nom: string) => {
      const i = ajouterInterface(s, e.id);
      i.nom = nom;
      i.vitesse = 1000;
      return { equipement: e.id, interface: i.id };
    };
    const liens = ["1/1", "1/2"].map((nom) => connecter(s, bout(a, nom), bout(b, nom)));
    s.affichage = { ports: true };
    // L'option est éteinte au départ : le badge du faisceau ne dit que ses ports.
    expect(affichageDe(s, vue("physique")).debitFaisceaux).toBe(false);
    expect(ports(s).map((e) => e.texte)).toEqual(["1/1–2", "1/1–2"]);
    s.affichage = { ports: true, debitFaisceaux: true };
    expect(ports(s).map((e) => e.texte)).toEqual(["1/1–2 · 2×1G", "1/1–2 · 2×1G"]);
    (liens[1] as Lien).debit = 100;
    expect(ports(s).map((e) => e.texte)).toEqual(["1/1–2", "1/1–2"]);
  });
});
