import { describe, expect, it } from "vitest";
import { apercuDeLaDescription, type Description, descriptionDeLAssistant, EQUIPEMENTS_MAX, existantsDeLaPage, lirePhrase, poser, resumeDeLaPose } from "./description";
import { ecrireSchema } from "./format";
import { type Equipement, reglerTraceCables, type Schema, schemaVide, traceCablesDe } from "./modele";
import { creerEquipement } from "./operations";
import { reorganiser, strateDe } from "./reorganiser";

// Décrire un réseau en une phrase (rangée 59, lot 6A) : la phrase lue par l'application seule (D1), la réponse de
// l'assistant lue comme des données, puis la pose vérifiée, rangée comme « Réorganiser », sans toucher à l'existant.

const PHRASE =
  "Deux pare-feu vers Internet, synchronisés entre eux, deux cœurs, trois switchs d'accès reliés aux deux cœurs, un NAS sur le premier cœur, et du Wi-Fi invités.";

const types = (d: Description) => d.equipements.map((e) => `${e.nom}:${e.type}`);
const nomme = (schema: Schema, nom: string) => schema.equipements.find((e) => e.nom === nom) as Equipement;
const vide = (): Description => ({ equipements: [], liens: [], relations: [], zones: [], vlans: [], nonRepris: [], lecteur: "assistant" });

/** La réponse de l'assistant pour la phrase de la planche 59A. */
function reponse59(): Description {
  return descriptionDeLAssistant({
    equipements: [
      { type: "internet", nom: "Internet" },
      { type: "pare-feu", nom: "FW-1", role: "Pare-feu principal" },
      { type: "pare-feu", nom: "FW-2" },
      { type: "switch-coeur", nom: "CŒUR-1" },
      { type: "switch-coeur", nom: "CŒUR-2" },
      { type: "switch", nom: "SW-A" },
      { type: "switch", nom: "SW-B" },
      { type: "switch", nom: "SW-C" },
      { type: "nas", nom: "NAS" },
    ],
    liens: [
      { de: "FW-1", vers: "Internet" },
      { de: "FW-2", vers: "Internet" },
      { de: "CŒUR-1", vers: "FW-1" },
      { de: "CŒUR-2", vers: "FW-2" },
      { de: "CŒUR-1", vers: "CŒUR-2" },
      ...["SW-A", "SW-B", "SW-C"].flatMap((sw) => [
        { de: sw, vers: "CŒUR-1" },
        { de: sw, vers: "CŒUR-2" },
      ]),
      { de: "NAS", vers: "CŒUR-1" },
    ],
    relations: [{ genre: "haute-disponibilite", de: "FW-1", vers: "FW-2" }],
    zones: [],
    vlans: [{ numero: 20, nom: "Serveurs" }],
    non_repris: [{ texte: "du Wi-Fi invités", raison: "ni borne ni nombre. Dites combien de bornes, et où." }],
    // Un champ inconnu n'est pas lu.
    positions: { "FW-1": { x: 9 } },
  });
}

describe("lire une phrase sans assistant (D1)", () => {
  it("compte les types et dit ce qu'il ne lit pas, morceau par morceau", () => {
    const d = lirePhrase(PHRASE);
    expect(d.lecteur).toBe("application");
    expect(types(d)).toEqual(["Internet:internet", "FW-1:pare-feu", "FW-2:pare-feu", "CŒUR-1:switch-coeur", "CŒUR-2:switch-coeur", "SW-1:switch", "SW-2:switch", "SW-3:switch", "NAS:nas"]);
    expect(d.liens).toEqual([]);
    expect(d.nonRepris).toEqual([
      "« vers Internet » : sans assistant, les câbles se tirent à la main.",
      "« synchronisés entre eux » : sans assistant, les câbles se tirent à la main.",
      "« reliés aux deux cœurs » : sans assistant, les câbles se tirent à la main.",
      "« sur le premier cœur » : sans assistant, les câbles se tirent à la main.",
      "« du Wi-Fi invités » : je n'y ai reconnu aucun équipement.",
    ]);
  });

  it("lit les chiffres, les mots composés, et ne reprend pas un nom déjà pris", () => {
    const d = lirePhrase("12 postes de travail, une borne Wi-Fi ; 2 serveurs ESXi et un switch de cœur.", ["PC-1", "CŒUR"]);
    expect(types(d)).toEqual([...Array.from({ length: 12 }, (_, k) => `PC-${k + 2}:pc`), "AP:point-acces", "ESXi-1:esxi", "ESXi-2:esxi", "CŒUR-1:switch-coeur"]);
    expect(d.nonRepris).toEqual([]);
  });

  it("ne pose pas Internet deux fois, et ne lit rien dans une phrase vide", () => {
    expect(types(lirePhrase("un routeur vers internet", ["Internet"]))).toEqual(["RTR:routeur"]);
    expect(lirePhrase("  ").equipements).toEqual([]);
    expect(lirePhrase("Bonjour").nonRepris).toEqual(["« Bonjour » : je n'y ai reconnu aucun équipement."]);
  });
});

describe("lire la réponse de l'assistant", () => {
  it("garde les champs connus, borne les textes, et met en forme ce qui n'est pas repris", () => {
    const d = reponse59();
    expect(d.lecteur).toBe("assistant");
    expect(d.equipements).toHaveLength(9);
    expect(d.equipements[1]).toEqual({ type: "pare-feu", nom: "FW-1", role: "Pare-feu principal" });
    expect(d.nonRepris).toEqual(["« du Wi-Fi invités » : ni borne ni nombre. Dites combien de bornes, et où."]);
    expect(JSON.stringify(d)).not.toContain("positions");
    const bornee = descriptionDeLAssistant({ equipements: [{ type: "switch", nom: "x".repeat(200) }], vlans: [{ nom: "V", numero: 2.5 }] });
    expect(bornee.equipements[0]?.nom).toHaveLength(40);
    expect(bornee.vlans).toEqual([{ nom: "V" }]);
    expect(descriptionDeLAssistant(null).equipements).toEqual([]);
    expect(descriptionDeLAssistant({ equipements: "rien" }).equipements).toEqual([]);
  });

  it("décrit l'existant de la page en noms et types seulement", () => {
    const schema = schemaVide();
    const fw = creerEquipement(schema, "pare-feu", { x: 0, y: 0 });
    fw.nom = "FW-1";
    fw.gestion = { adresse: "10.0.0.1" };
    // Sur un schéma de deux pages, seulement ceux de la page montrée.
    schema.pages = [
      { id: "p1", nom: "Salle" },
      { id: "p2", nom: "Étage" },
    ];
    fw.page = "p1";
    const ailleurs = creerEquipement(schema, "switch", { x: 0, y: 0 });
    ailleurs.page = "p2";
    expect(existantsDeLaPage(schema, "p1")).toBe("- FW-1 (pare-feu)");
    expect(existantsDeLaPage(schema, "p2")).toBe("- SW 1 (switch)");
  });
});

describe("poser une description", () => {
  it("pose les équipements, câbles, relations et VLAN, rangés par rôle comme « Réorganiser »", () => {
    const schema = schemaVide();
    const pose = poser(schema, reponse59(), undefined);
    expect(pose.refus).toEqual([]);
    expect([pose.equipements, pose.cables, pose.relations, pose.zones, pose.vlans]).toEqual([9, 12, 1, 0, 1]);
    expect(resumeDeLaPose(pose)).toBe("9 équipements, 12 câbles, une relation, 1 VLAN");
    expect(schema.vlans.map((v) => `${v.numero} ${v.nom}`)).toEqual(["20 Serveurs"]);
    expect(nomme(schema, "FW-1").role).toBe("Pare-feu principal");
    // Une strate par ligne : l'extérieur en haut, les pare-feu, puis les cœurs, puis l'accès.
    const y = (nom: string) => nomme(schema, nom).position.y;
    expect(y("Internet")).toBeLessThan(y("FW-1"));
    expect(y("FW-1")).toBe(y("FW-2"));
    expect(y("FW-1")).toBeLessThan(y("CŒUR-1"));
    expect(y("CŒUR-1")).toBe(y("CŒUR-2"));
    expect(y("CŒUR-1")).toBeLessThan(y("SW-A"));
    expect(new Set(schema.equipements.map((e) => strateDe(e))).size).toBeGreaterThanOrEqual(4);
    // Chaque câble a deux ports à lui ; Internet seul en prend plusieurs sur un même accès.
    const internet = nomme(schema, "Internet").id;
    const ports = schema.liens.flatMap((l) => [l.a, l.b]).filter((x) => x.equipement !== internet).map((x) => `${x.equipement}/${x.interface}`);
    expect(new Set(ports).size).toBe(ports.length);
    expect(schema.relations[0]?.genre).toBe("haute-disponibilite");
  });

  it("refuse ce qui ne tient pas, en disant pourquoi, et pose le reste", () => {
    const schema = schemaVide();
    creerEquipement(schema, "switch", { x: 0, y: 0 }).nom = "SW-A";
    schema.vlans.push({ id: "v1", numero: 20, nom: "Serveurs", sousReseaux: [] });
    const d: Description = {
      ...vide(),
      equipements: [
        { type: "switch", nom: "SW-A" },
        { type: "frigo", nom: "F1" },
        { type: "serveur", nom: "SRV-1" },
      ],
      liens: [
        { de: "SRV-1", vers: "SW-A" },
        { de: "SRV-1", vers: "SW-Z" },
        { de: "SRV-1", vers: "srv-1" },
      ],
      relations: [
        { genre: "amitie", de: "SRV-1", vers: "SW-A" },
        { genre: "flux", de: "SW-A", vers: "SRV-1" },
      ],
      zones: [
        { nom: "DMZ", membres: ["SRV-1", "SW-A"] },
        { nom: "Vide", membres: ["SW-A"] },
      ],
      vlans: [{ numero: 20, nom: "Autre" }, { numero: 5000, nom: "Trop" }, { nom: "Invités" }],
    };
    const pose = poser(schema, d, undefined);
    expect(pose.refus).toEqual([
      "« SW-A » existe déjà : pas posé deux fois.",
      "« F1 » : le type « frigo » n'est pas au catalogue.",
      "Câble « SRV-1 » – « SW-Z » : « SW-Z » n'est ni dans la phrase ni sur la page.",
      "Câble de « SRV-1 » vers lui-même : pas posé.",
      "Relation « amitie » : ce genre n'existe pas.",
      "Zone « Vide » : aucun de ses équipements n'est posé par la phrase.",
      "Le VLAN « Autre » existe déjà.",
      "VLAN « Trop » : 5000 n'est pas un numéro de VLAN.",
    ]);
    expect([pose.equipements, pose.cables, pose.relations, pose.zones, pose.vlans]).toEqual([1, 1, 1, 1, 1]);
    // Un câble vers un équipement déjà sur la page ; la zone n'entoure que ce que la phrase a posé ; le VLAN libre suivant.
    expect(schema.groupes[0]?.membres).toEqual([nomme(schema, "SRV-1").id]);
    expect(schema.vlans.map((v) => v.numero)).toEqual([20, 10]);
  });

  it("pose à droite de l'existant, sans le déplacer, à hauteur de ce qu'il touche", () => {
    const schema = schemaVide();
    const fw = creerEquipement(schema, "pare-feu", { x: 300, y: 200 });
    fw.nom = "FW-1";
    const sw = creerEquipement(schema, "switch", { x: 500, y: 400 });
    sw.nom = "SW-A";
    const avant = ecrireSchema(schema);
    const apercu = apercuDeLaDescription(
      schema,
      { ...vide(), equipements: [{ type: "serveur", nom: "WEB-1" }, { type: "serveur", nom: "WEB-2" }], liens: [{ de: "WEB-1", vers: "FW-1" }, { de: "WEB-2", vers: "FW-1" }], zones: [{ nom: "DMZ", membres: ["WEB-1", "WEB-2"] }] },
      undefined,
    );
    // L'aperçu est une copie : le schéma n'a pas changé.
    expect(ecrireSchema(schema)).toBe(avant);
    const copie = apercu.schema;
    expect(nomme(copie, "FW-1").position).toEqual({ x: 300, y: 200 });
    expect(nomme(copie, "SW-A").position).toEqual({ x: 500, y: 400 });
    for (const nom of ["WEB-1", "WEB-2"]) {
      expect(nomme(copie, nom).position.x).toBeGreaterThanOrEqual(760);
      expect(nomme(copie, nom).position.y).toBe(350);
    }
    expect(resumeDeLaPose(apercu.pose)).toBe("2 équipements, 2 câbles, une zone");
    // Les marques : deux équipements, deux câbles, la zone.
    expect(apercu.marques.size).toBe(5);
    expect([...apercu.marques.values()].every((m) => m === "ajout")).toBe(true);
  });

  it("sur un schéma vide, range la CPE au-dessus du pare-feu et prend les préréglages de « Réorganiser », comme la maquette", () => {
    // Un grand réseau inventé : un opérateur, trois box, deux pare-feu, une passerelle SD-WAN vers l'agence, deux cœurs, des ESXi.
    const reseau: Description = {
      ...vide(),
      equipements: [
        { type: "internet", nom: "INTERNET" },
        { type: "reseau-operateur", nom: "OPERATEUR" },
        { type: "reseau-distant", nom: "AGENCE" },
        ...["BOX-1", "BOX-2", "BOX-3"].map((nom) => ({ type: "cpe", nom })),
        ...["FW-1", "FW-2"].map((nom) => ({ type: "pare-feu", nom })),
        { type: "cato-socket", nom: "SDWAN-1" },
        ...["CŒUR-1", "CŒUR-2"].map((nom) => ({ type: "switch-coeur", nom })),
        ...["HYPER-1", "HYPER-2", "HYPER-3", "HYPER-4"].map((nom) => ({ type: "esxi", nom })),
        { type: "baie-stockage", nom: "BAIE" },
      ],
      liens: [
        { de: "INTERNET", vers: "OPERATEUR" },
        ...["BOX-1", "BOX-2", "BOX-3"].flatMap((box) => [{ de: "OPERATEUR", vers: box }, ...["FW-1", "FW-2"].map((fw) => ({ de: box, vers: fw }))]),
        ...["FW-1", "FW-2", "SDWAN-1", "HYPER-1", "HYPER-2", "HYPER-3"].flatMap((x) => ["CŒUR-1", "CŒUR-2"].map((c) => ({ de: x, vers: c }))),
        { de: "SDWAN-1", vers: "AGENCE" },
        { de: "HYPER-4", vers: "CŒUR-2" },
      ],
      relations: ["HYPER-1", "HYPER-2", "HYPER-3"].map((de) => ({ genre: "stockage", de, vers: "BAIE" })),
    };
    const schema = schemaVide();
    expect(poser(schema, reseau, undefined).refus).toEqual([]);
    const y = (nom: string) => nomme(schema, nom).position.y;
    // L'opérateur, puis les box avec la passerelle (câblée à l'agence) sur une ligne, puis les pare-feu derrière les box, puis les cœurs.
    expect(y("OPERATEUR")).toBeLessThan(y("BOX-1"));
    expect([y("BOX-2"), y("BOX-3"), y("SDWAN-1")]).toEqual([y("BOX-1"), y("BOX-1"), y("BOX-1")]);
    expect(y("BOX-1")).toBeLessThan(y("FW-1"));
    expect(y("FW-2")).toBe(y("FW-1"));
    expect(y("FW-1")).toBeLessThan(y("CŒUR-1"));
    expect(y("CŒUR-1")).toBeLessThan(y("HYPER-1"));
    // Dense (dix équipements ou plus) et vide : câbles à angle en peignes, étiquettes épurées, tailles par rôle.
    expect([schema.cablesCoudes, schema.cablesEnPeigne, schema.affichage?.densite]).toEqual([true, true, "epure"]);
    expect([nomme(schema, "FW-1").taille, nomme(schema, "CŒUR-1").taille]).toEqual(["grand", "grand"]);

    // Sur un schéma déjà dessiné, son tracé et ses étiquettes ne changent pas ; la CPE passe quand même au-dessus.
    const dessine = schemaVide();
    creerEquipement(dessine, "switch", { x: 0, y: 0 }).nom = "SW-A";
    poser(dessine, reseau, undefined);
    expect([dessine.cablesCoudes, dessine.cablesEnPeigne, dessine.affichage?.densite, nomme(dessine, "FW-1").taille]).toEqual([undefined, undefined, undefined, undefined]);
    expect(nomme(dessine, "BOX-1").position.y).toBeLessThan(nomme(dessine, "FW-1").position.y);

    // « Réorganiser » range de même (décidé le 14/12) : la CPE reste au-dessus du pare-feu.
    const reorganise = reorganiser(schema, undefined, "hierarchie");
    expect(reorganise?.places.get(nomme(schema, "BOX-1").id)?.y).toBeLessThan(reorganise?.places.get(nomme(schema, "FW-1").id)?.y as number);
  });

  it("sur un schéma vide déjà réglé à la main, garde son tracé et ses étiquettes", () => {
    const schema = schemaVide();
    reglerTraceCables(schema, "courbes");
    schema.affichage = { densite: "detaille" };
    // Dix équipements : un plan dense, pour lequel « Réorganiser » proposerait ses préréglages.
    const d = reponse59();
    d.equipements.push({ type: "switch", nom: "SW-D" });
    d.liens.push({ de: "SW-D", vers: "CŒUR-1" });
    expect(poser(schema, d, undefined).equipements).toBe(10);
    expect([traceCablesDe(schema), schema.cablesEnPeigne, schema.affichage?.densite]).toEqual(["courbes", undefined, "detaille"]);
    // Les tailles par rôle, qu'aucun réglage ne contredit, sont données.
    expect(nomme(schema, "FW-1").taille).toBe("grand");
  });

  it("pose sur la page montrée, et pas plus de quarante équipements", () => {
    const schema = schemaVide();
    schema.pages = [
      { id: "p1", nom: "Salle" },
      { id: "p2", nom: "Étage" },
    ];
    const beaucoup: Description = { ...vide(), equipements: Array.from({ length: EQUIPEMENTS_MAX + 3 }, (_, k) => ({ type: "pc", nom: `PC-${k + 1}` })) };
    const pose = poser(schema, beaucoup, "p2");
    expect(pose.equipements).toBe(EQUIPEMENTS_MAX);
    expect(pose.refus).toEqual(["Au-delà de 40 équipements, la phrase n'est pas posée : 3 de plus."]);
    expect(schema.equipements.every((e) => e.page === "p2")).toBe(true);
    // Un seul équipement : rien à ranger, il est posé tel quel.
    const seul = schemaVide();
    expect(poser(seul, { ...vide(), equipements: [{ type: "nas", nom: "NAS" }] }, undefined).equipements).toBe(1);
    expect(resumeDeLaPose(poser(schemaVide(), vide(), undefined))).toBe("0 équipement");
  });
});
