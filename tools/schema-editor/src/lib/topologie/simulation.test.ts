import { describe, expect, it } from "vitest";
import { entreesEquipement } from "./menuEquipement";
import type { Equipement, Schema } from "./modele";
import { schemaVide } from "./modele";
import { ajouterInterface, connecter, creerEquipement, relier } from "./operations";
import { reglesDeServices } from "./regles";
import { cartesDeLaPanne, pointsUniques, resumeDeLaPanne, simuler } from "./simulation";

// Rangée 52D : un équipement ou un câble tombe, et l'on compte ce qui tombe avec lui (choix D1).

let colonne = 0;
function poser(schema: Schema, type: string, nom: string): Equipement {
  const e = creerEquipement(schema, type, { x: 200 * colonne++, y: 0 });
  e.nom = nom;
  return e;
}
function cabler(schema: Schema, a: Equipement, b: Equipement) {
  const port = (e: Equipement) => ({ equipement: e.id, interface: ajouterInterface(schema, e.id).id });
  return connecter(schema, port(a), port(b), {});
}

/** Internet → RTR-01 → deux cœurs redondants → SW 1 (relié aux deux) et ESXi 1 (relié aux deux), qui héberge trois VM ; un PC sur SW 1. */
function site() {
  const schema = schemaVide("BIDULAB");
  const net = poser(schema, "internet", "Internet 1");
  const routeur = poser(schema, "routeur", "RTR-01");
  const c1 = poser(schema, "switch-coeur", "SwitchTST01");
  const c2 = poser(schema, "switch-coeur", "SwitchTST02");
  const sw = poser(schema, "switch", "SW 1");
  const esx = poser(schema, "hyperviseur", "ESXi 1");
  const pc = poser(schema, "pc", "PC 1");
  const vms = ["VM 1", "VM 2", "VM 3"].map((n) => poser(schema, "machine-virtuelle", n));
  const wan = cabler(schema, net, routeur);
  for (const c of [c1, c2]) for (const e of [routeur, sw, esx]) cabler(schema, c, e);
  const prise = cabler(schema, sw, pc);
  for (const vm of vms) relier(schema, { genre: "hebergement", de: esx.id, vers: vm.id });
  return { schema, net, routeur, c1, c2, sw, esx, pc, vms, wan, prise };
}

describe("simuler une panne (52D)", () => {
  it("un hôte en panne : ses machines s'arrêtent, ses câbles sont morts, rien d'autre", () => {
    const { schema, esx, vms } = site();
    const s = simuler(schema, [esx.id]);
    expect([s.pannes, s.coupes, s.heberges, s.cables.length, s.flux, s.repere, s.vers]).toEqual([[esx.id], vms.map((v) => v.id), vms.map((v) => v.id), 2, [], "exterieur", ["Internet 1"]]);
    expect(cartesDeLaPanne(schema, s)).toEqual([
      { genre: "heberges", nombre: 3, titre: "VM 1, VM 2, VM 3 s'arrêtent", detail: "Hébergées par ESXi 1, sans autre hôte.", objets: vms.map((v) => v.id) },
      { genre: "flux", nombre: 0, titre: "Aucun flux coupé", detail: "Aucune relation de services ne passe par là.", objets: [] },
    ]);
    expect(resumeDeLaPanne(schema, s)).toBe("ESXi 1 en panne · 3 équipements coupés · 0 flux");
  });

  it("la redondance se prouve : un cœur sur deux ne coupe rien, les deux coupent tout", () => {
    const { schema, c1, c2 } = site();
    const un = simuler(schema, [c1.id]);
    expect([un.coupes, un.cables.length]).toEqual([[], 3]);
    expect(cartesDeLaPanne(schema, un)[0]).toEqual({ genre: "rien", nombre: 0, titre: "Rien n'est coupé", detail: "Chaque équipement garde un chemin vers Internet 1 : la redondance tient.", objets: [] });
    expect(resumeDeLaPanne(schema, un)).toBe("SwitchTST01 en panne · rien n'est coupé · 0 flux");
    const deux = simuler(schema, [c1.id, c2.id, c1.id]);
    expect([deux.pannes.length, deux.coupes.length, deux.heberges]).toEqual([2, 6, []]);
    expect(resumeDeLaPanne(schema, deux)).toBe("SwitchTST01, SwitchTST02 en panne · 6 équipements coupés · 0 flux");
  });

  it("le seul chemin vers l'extérieur : tout le site est coupé, et les flux qui y passaient aussi", () => {
    const { schema, net, routeur, pc, vms, esx, sw } = site();
    const web = relier(schema, { genre: "flux", de: net.id, vers: vms[0]?.id ?? "", nom: "HTTPS 443" });
    relier(schema, { genre: "dependance", de: pc.id, vers: vms[1]?.id ?? "" });
    const s = simuler(schema, [routeur.id]);
    expect([s.coupes.length, s.heberges, s.flux.map((r) => r.id)]).toEqual([8, [], [web.id]]);
    const cartes = cartesDeLaPanne(schema, s);
    expect(cartes.map((c) => [c.genre, c.nombre])).toEqual([["coupes", 8], ["flux", 1]]);
    expect(cartes[0]?.titre).toBe("SwitchTST01, SwitchTST02, SW 1 et 5 autres perdent leur chemin vers Internet 1");
    expect(cartes[0]?.detail).toBe("Plus aucun câble en service ne les relie à Internet 1.");
    expect(cartes[1]).toMatchObject({ titre: "1 flux coupé", detail: "« HTTPS 443 » : Internet 1 → VM 1", objets: [net.id, vms[0]?.id] });
    // La dépendance du PC à la VM 2 passe par SW 1 et l'hôte : elle tombe avec l'un ou l'autre, et sans nom.
    expect(simuler(schema, [esx.id]).flux).toHaveLength(2);
    const parLeSwitch = simuler(schema, [sw.id]);
    expect([parLeSwitch.coupes, cartesDeLaPanne(schema, parLeSwitch).map((c) => c.titre)]).toEqual([[pc.id], ["PC 1 perd son chemin vers Internet 1", "1 flux coupé"]]);
    expect(cartesDeLaPanne(schema, parLeSwitch)[1]?.detail).toBe("PC 1 → VM 2");
  });

  it("un câble aussi se met en panne ; l'inconnu, le prévu et le hors-service sont laissés", () => {
    const { schema, wan, prise, pc, sw } = site();
    const s = simuler(schema, [prise.id, "inconnu"]);
    expect([s.pannes, s.coupes, s.cables]).toEqual([[prise.id], [pc.id], [prise.id]]);
    expect(resumeDeLaPanne(schema, s)).toBe("un câble en panne · 1 équipement coupé · 0 flux");
    expect(cartesDeLaPanne(schema, s)[0]?.detail).toBe("Plus aucun câble en service ne le relie à Internet 1.");
    expect(simuler(schema, [wan.id]).coupes).toHaveLength(9);
    sw.statut = "prevu";
    expect([simuler(schema, [sw.id]).pannes, simuler(schema, [prise.id]).pannes]).toEqual([[], []]);
    expect(resumeDeLaPanne(schema, simuler(schema, []))).toBe("Cliquez un équipement ou un câble pour le mettre en panne.");
    expect(cartesDeLaPanne(schema, simuler(schema, []))).toEqual([]);
  });

  it("deux hôtes : la machine ne s'arrête qu'avec les deux ; l'hôte coupé garde sa machine en marche, mais isolée", () => {
    const { schema, esx, vms, c1, c2 } = site();
    const second = poser(schema, "hyperviseur", "ESXi 2");
    cabler(schema, c1, second);
    relier(schema, { genre: "hebergement", de: second.id, vers: vms[0]?.id ?? "" });
    expect(simuler(schema, [esx.id]).heberges).toEqual([vms[1]?.id, vms[2]?.id]);
    expect(simuler(schema, [esx.id, second.id]).heberges).toHaveLength(3);
    // Les deux cœurs tombés : les hôtes vivent, coupés, et leurs machines avec eux, sans s'arrêter.
    const s = simuler(schema, [c1.id, c2.id]);
    expect([s.heberges, vms.every((v) => s.coupes.includes(v.id))]).toEqual([[], true]);
    // Une machine dont l'hôte est coupé, par ricochet : la carte parle d'« un hôte coupé » si rien de tombé n'est un équipement.
    expect(cartesDeLaPanne(schema, { ...s, pannes: [], heberges: [vms[0]?.id ?? ""] })[0]?.detail).toBe("Hébergée par un hôte coupé, sans autre hôte.");
  });

  it("sans extérieur, le cœur sert de repère ; sans cœur, le plus gros morceau qui reste", () => {
    const schema = schemaVide("Salle");
    const coeur = poser(schema, "switch-coeur", "Cœur");
    const sw = poser(schema, "switch", "SW");
    const [a, b] = [poser(schema, "pc", "A"), poser(schema, "pc", "B")];
    cabler(schema, coeur, sw);
    cabler(schema, sw, a);
    cabler(schema, sw, b);
    const s = simuler(schema, [sw.id]);
    expect([s.repere, s.vers, s.coupes]).toEqual(["coeur", ["Cœur"], [a.id, b.id]]);
    expect(cartesDeLaPanne(schema, s)[0]?.titre).toBe("A, B perdent leur chemin vers le cœur (Cœur)");

    const nu = schemaVide("Postes");
    const [p1, p2, p3, p4] = ["P1", "P2", "P3", "P4"].map((n) => poser(nu, "pc", n)) as [Equipement, Equipement, Equipement, Equipement];
    cabler(nu, p1, p2);
    cabler(nu, p2, p3);
    cabler(nu, p3, p4);
    const reste = simuler(nu, [p2.id]);
    expect([reste.repere, reste.coupes]).toEqual(["reste", [p1.id]]);
    expect(cartesDeLaPanne(nu, reste)[0]?.titre).toBe("P1 perd son chemin vers le reste du réseau");
    expect(simuler(schemaVide("Vide"), ["x"])).toMatchObject({ pannes: [], coupes: [], repere: "reste" });
  });

  it("les points de défaillance uniques : chaque équipement tour à tour, du plus grave au moins grave", () => {
    const { schema, net, routeur, esx, sw, vms } = site();
    relier(schema, { genre: "flux", de: net.id, vers: vms[0]?.id ?? "" });
    expect(pointsUniques(schema)).toEqual({
      points: [
        { id: routeur.id, nom: "RTR-01", coupes: 8, flux: 1 },
        { id: esx.id, nom: "ESXi 1", coupes: 3, flux: 1 },
        { id: sw.id, nom: "SW 1", coupes: 1, flux: 0 },
        { id: vms[0]?.id, nom: "VM 1", coupes: 0, flux: 1 },
      ],
      sansEffet: 5,
    });
  });

  it("la revue et le clic droit y mènent", () => {
    const { schema, pc, sw, esx } = site();
    pc.criticite = "critique";
    expect(reglesDeServices(schema).find((p) => p.cle.includes("critique-seul"))?.panne).toBe(sw.id);
    const noms = (simuler: boolean) => entreesEquipement(schema, [esx.id], { simplifie: false, copiee: null, simuler }).map((e) => e.action);
    expect([noms(true).includes("simuler-panne"), noms(false).includes("simuler-panne")]).toEqual([true, false]);
    expect(entreesEquipement(schema, [esx.id], { simplifie: true, copiee: null, simuler: true }).map((e) => e.action)).not.toContain("simuler-panne");
    expect(entreesEquipement(schema, [esx.id, sw.id], { simplifie: false, copiee: null, simuler: true }).map((e) => e.action)).not.toContain("simuler-panne");
  });
});
