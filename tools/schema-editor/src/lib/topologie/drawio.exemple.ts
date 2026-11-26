// Un schéma d'essai inventé, qui réunit ce qu'un plan peut porter : un cœur en stack ×2, deux pare-feux en haute
// disponibilité, deux routeurs LOREMTEL chacun dans sa zone, un nuage INTERCO, des câbles en accès (VLAN 1234),
// deux câbles parallèles, deux agrégats (Trk1 en trunk, Trk7), un switch ×3 au nom long, et trois pages reliées
// par des renvois. Seuls les essais s'en servent.

import { type Equipement, type Lien, type Schema, schemaVide } from "./modele";
import { creerEquipement, renommerInterface } from "./operations";
import { agreger, ecrireVlanDAcces, ecrireVlansDuTrunk, mettreEnTrunk, tirerCable } from "./simplifie";

export function reseauDEssai(options: { coudes?: boolean } = {}): Schema {
  const schema = schemaVide("EXEMPLE");
  schema.id = "s_essai";
  if (options.coudes) schema.cablesCoudes = true;
  schema.pages = [
    { id: "p_siege", nom: "Siège" },
    { id: "p_bt02", nom: "BT02" },
    { id: "p_bt05", nom: "BT05" },
  ];
  schema.vlans.push({ id: "v_1234", numero: 1234, nom: "Utilisateurs", couleur: "#c2185b", sousReseaux: [] });
  const poser = (type: string, nom: string, x: number, y: number, adresse?: string, page = "p_siege"): Equipement => {
    const e = creerEquipement(schema, type, { x, y });
    e.nom = nom;
    e.page = page;
    if (adresse) e.gestion = { adresse };
    return e;
  };
  const coeur = poser("switch-coeur", "COEUR-EXEMPLE-BT05", 420, 320, "10.12.34.1/24");
  coeur.membres = [{ numero: 1 }, { numero: 2 }];
  const fwMaitre = poser("pare-feu", "FW_Pilote", 220, 110, "10.12.34.2");
  const fwSecours = poser("pare-feu", "FW_Double", 620, 110, "10.12.34.3");
  const bt02 = poser("routeur", "LOREMTEL", 140, 560, "192.168.2.1");
  const bt05 = poser("routeur", "LOREMTEL", 700, 560, "192.168.5.1");
  const nuage = poser("reseau-distant", "INTERCO", 420, 760);
  const distant = poser("switch", "ACCES-EXEMPLE-05", 900, 320, "10.12.34.20");
  distant.membres = [{ numero: 1 }, { numero: 2 }, { numero: 3 }];
  const salle = poser("switch", "SW-LOCAL", -80, 320, "10.12.34.30");

  const cable = (a: Equipement, b: Equipement, portA?: string, portB?: string, support?: Lien["support"]): Lien => {
    const l = tirerCable(schema, a.id, b.id, support ? { support } : {});
    if (portA) renommerInterface(schema, l.a.equipement === a.id ? l.a : l.b, portA);
    if (portB) renommerInterface(schema, l.a.equipement === a.id ? l.b : l.a, portB);
    return l;
  };
  const acces = [cable(coeur, fwMaitre, "1/1", "port3"), cable(coeur, fwSecours, "1/2", "port3"), cable(coeur, fwSecours, "2/2", "port4")];
  ecrireVlanDAcces(
    schema,
    acces.map((l) => l.id),
    1234,
  );
  cable(fwMaitre, bt02, "port1", "LAN1");
  cable(fwSecours, bt05, "port1", "LAN1");
  cable(bt02, nuage, "WAN", undefined, "operateur");
  cable(bt05, nuage, "WAN", undefined, "operateur");

  const agregat = (a: Equipement, b: Equipement, nom: string, portsA: string[], portsB: string[]) => {
    const cables = portsA.map((p, i) => cable(a, b, p, portsB[i]));
    const garde = agreger(
      schema,
      cables.map((l) => l.id),
    );
    for (const ag of schema.agregats) if (ag.membres.includes(garde.a.interface) || ag.membres.includes(garde.b.interface)) ag.nom = nom;
    return garde;
  };
  const trk1 = agregat(coeur, distant, "Trk1", ["1/5", "3/5"], ["1/47", "2/47"]);
  mettreEnTrunk(schema, [trk1.id], true);
  ecrireVlansDuTrunk(schema, [trk1.id], { nonTague: 1, tagues: "10,20,30" });
  agregat(coeur, salle, "Trk7", ["1/12", "2/12"], ["47", "48"]);

  schema.relations.push({ id: "r_ha", genre: "haute-disponibilite", de: fwMaitre.id, vers: fwSecours.id, statut: "actif", proprietes: {}, points: [] });
  schema.groupes.push(
    { id: "g_bt02", nom: "BT02", genre: "site", membres: [bt02.id], position: { x: 40, y: 480 }, taille: { largeur: 220, hauteur: 170 }, page: "p_siege" },
    { id: "g_bt05", nom: "BT05", genre: "site", membres: [bt05.id], position: { x: 590, y: 480 }, taille: { largeur: 220, hauteur: 170 }, page: "p_siege" },
  );

  // Deux autres pages : un switch sur chacune, relié au routeur de sa zone (un renvoi de chaque côté).
  const sw02 = poser("switch", "SW-BT02", 200, 200, "192.168.2.10", "p_bt02");
  const sw05 = poser("switch", "SW-BT05", 200, 200, "192.168.5.10", "p_bt05");
  cable(bt02, sw02, "LAN2", "1/48");
  cable(bt05, sw05, "LAN2", "1/48");
  return schema;
}
