import { describe, expect, it } from "vitest";
import { adoucir, bouge, etapeEntre } from "./glissade";
import { schemaVide } from "./modele";
import { creerEquipement } from "./operations";

describe("la glissade de « Réorganiser » (57C)", () => {
  const paire = () => {
    const depart = schemaVide("Essai");
    const a = creerEquipement(depart, "switch", { x: 0, y: 0 });
    const b = creerEquipement(depart, "switch", { x: 100, y: 0 });
    depart.annotations.push({ id: "n1", texte: "Note", position: { x: 10, y: 10 } });
    const arrivee = structuredClone(depart);
    (arrivee.equipements[0] as (typeof arrivee.equipements)[number]).position = { x: 200, y: 400 };
    return { depart, arrivee, a, b };
  };

  it("part de la place d'avant et finit à la nouvelle, sans toucher aux deux états", () => {
    const { depart, arrivee, a, b } = paire();
    const [avant, apres] = [JSON.stringify(depart), JSON.stringify(arrivee)];
    expect(etapeEntre(depart, arrivee, 0).equipements.find((e) => e.id === a.id)?.position).toEqual({ x: 0, y: 0 });
    expect(etapeEntre(depart, arrivee, 0.5).equipements.find((e) => e.id === a.id)?.position).toEqual({ x: 100, y: 200 });
    expect(etapeEntre(depart, arrivee, 1)).toEqual(arrivee);
    expect(etapeEntre(depart, arrivee, 0.5).equipements.find((e) => e.id === b.id)?.position).toEqual({ x: 100, y: 0 });
    expect([JSON.stringify(depart), JSON.stringify(arrivee)]).toEqual([avant, apres]);
  });

  it("un équipement né à l'arrivée est tout de suite à sa place", () => {
    const { depart, arrivee } = paire();
    const neuf = creerEquipement(arrivee, "routeur", { x: 50, y: 50 });
    expect(etapeEntre(depart, arrivee, 0.2).equipements.find((e) => e.id === neuf.id)?.position).toEqual({ x: 50, y: 50 });
  });

  it("dit s'il y a quelque chose à faire glisser, et adoucit l'arrivée", () => {
    const { depart, arrivee } = paire();
    expect(bouge(depart, arrivee)).toBe(true);
    expect(bouge(depart, structuredClone(depart))).toBe(false);
    expect([adoucir(-1), adoucir(0), adoucir(1), adoucir(2)]).toEqual([0, 0, 1, 1]);
    expect(adoucir(0.5)).toBeCloseTo(0.875);
  });
});
