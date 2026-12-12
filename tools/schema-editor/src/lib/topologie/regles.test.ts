import { describe, expect, it } from "vitest";
import type { Equipement, Relation, Schema } from "./modele";
import { schemaVide } from "./modele";
import { ajouterInterface, connecter, creerEquipement, relier } from "./operations";
import { pointsCritiques, reglesDeServices } from "./regles";
import { alertesDuPlan, ignorer, numerosDuPlan, pointsCalcules, proposerDisposition, revueDe } from "./revue";
import { ajoutsParRegles, annuaireSeul, copieSecurisee } from "./securiser";

// Les règles fixes de la rangée 50C : ce que l'usage des VLAN, la criticité et les relations de services font dire à la
// revue, sans assistant.

let colonne = 0;
function poser(schema: Schema, type: string, nom: string, adresse?: string): Equipement {
  const e = creerEquipement(schema, type, { x: 200 * colonne++, y: 0 });
  e.nom = nom;
  if (adresse) {
    const [ip = "", prefixe] = adresse.split("/");
    const port = e.interfaces[0] ?? ajouterInterface(schema, e.id);
    port.adresses = [{ adresse: ip, ...(prefixe ? { prefixe: Number(prefixe) } : {}) }];
  }
  return e;
}

function cabler(schema: Schema, a: Equipement, b: Equipement, debit?: number) {
  const port = (e: Equipement) => ({ equipement: e.id, interface: ajouterInterface(schema, e.id).id });
  return connecter(schema, port(a), port(b), debit ? { debit } : {});
}

const cles = (schema: Schema) => reglesDeServices(schema).map((p) => p.cle.split(":")[1]);
const pointDe = (schema: Schema, regle: string) => reglesDeServices(schema).find((p) => p.cle.startsWith(`calcul:${regle}:`));

describe("l'authentification", () => {
  it("alerte quand tout s'authentifie auprès d'un seul serveur, et se tait dès qu'il a un second ou une paire", () => {
    const schema = schemaVide("Siège");
    const [sw1, sw2, ad] = [poser(schema, "switch", "SW-1"), poser(schema, "switch", "SW-2"), poser(schema, "serveur", "AD-1")];
    relier(schema, { genre: "authentification", de: sw1.id, vers: ad.id });
    relier(schema, { genre: "authentification", de: sw2.id, vers: ad.id });
    const point = pointDe(schema, "auth-unique");
    expect(point?.titre).toBe("Un seul serveur d'authentification");
    expect(point?.detail).toContain("SW-1 et SW-2 dépendent de AD-1");
    expect(point).toMatchObject({ famille: "securite", securiser: "renforce", objets: [ad.id, sw1.id, sw2.id], source: "calcul" });
    expect(pointsCalcules(schema).some((p) => p.cle === point?.cle)).toBe(true);
    expect(annuaireSeul(schema)?.id).toBe(ad.id);

    const ad2 = poser(schema, "serveur", "AD-2");
    const paire = relier(schema, { genre: "haute-disponibilite", de: ad.id, vers: ad2.id });
    expect(cles(schema)).not.toContain("auth-unique");
    expect(annuaireSeul(schema)).toBeNull();
    schema.relations = schema.relations.filter((r) => r.id !== paire.id);
    relier(schema, { genre: "authentification", de: sw2.id, vers: ad2.id });
    expect(cles(schema)).not.toContain("auth-unique");
    expect(annuaireSeul(schema)).toBeNull();
  });

  it("propose un second serveur au profil Haute Dispo, prévu, en paire, et chaque client s'y authentifie", () => {
    const schema = schemaVide("Siège");
    const [coeur, sw, ad] = [poser(schema, "switch-coeur", "CORE"), poser(schema, "switch", "SW-1"), poser(schema, "serveur", "AD-1")];
    cabler(schema, coeur, sw);
    cabler(schema, coeur, ad);
    relier(schema, { genre: "authentification", de: sw.id, vers: ad.id });
    expect(ajoutsParRegles(schema, "standard").map((a) => a.genre)).not.toContain("annuaire-double");
    expect(ajoutsParRegles(schema, "renforce").map((a) => a.genre)).toContain("annuaire-double");
    const copie = copieSecurisee(schema, "renforce", ajoutsParRegles(schema, "renforce")).schema;
    const second = copie.equipements.find((e) => e.nom === "AD-1-2");
    expect(second).toMatchObject({ type: "serveur", statut: "prevu", role: "Second serveur d'authentification" });
    expect(copie.relations.some((r) => r.genre === "haute-disponibilite" && r.vers === second?.id && r.nom === "Annuaire répliqué")).toBe(true);
    expect(copie.relations.some((r) => r.genre === "authentification" && r.de === sw.id && r.vers === second?.id && r.statut === "prevu")).toBe(true);
    expect(copie.liens.some((l) => [l.a.equipement, l.b.equipement].includes(second?.id ?? "") && [l.a.equipement, l.b.equipement].includes(coeur.id))).toBe(true);
    expect(reglesDeServices(copie).map((p) => p.cle.split(":")[1])).not.toContain("auth-unique");
  });

  it("conseille le 802.1X sur un switch d'accès qui porte un VLAN d'utilisateurs confirmé, jamais sur un usage déduit", () => {
    const schema = schemaVide("Étage");
    const [sw1, sw2, ad] = [poser(schema, "switch", "SW-1"), poser(schema, "switch", "SW-2"), poser(schema, "serveur", "AD-1")];
    schema.vlans.push({ id: "v_10", numero: 10, nom: "Postes", usage: "utilisateurs", sousReseaux: [] }, { id: "v_15", numero: 15, nom: "VoIP", sousReseaux: [] });
    (sw1.interfaces[0] ?? ajouterInterface(schema, sw1.id)).vlan = { mode: "acces", acces: 10 };
    (sw2.interfaces[0] ?? ajouterInterface(schema, sw2.id)).vlan = { mode: "trunk", tagues: "14-16" };
    const point = pointDe(schema, "acces-sans-auth");
    expect(point?.titre).toBe("Conseil : authentifier l'accès (802.1X) sur SW-1");
    expect(point?.objets).toEqual([sw1.id]);
    relier(schema, { genre: "authentification", de: sw1.id, vers: ad.id });
    expect(cles(schema)).not.toContain("acces-sans-auth");
  });
});

describe("l'administration", () => {
  function site() {
    const schema = schemaVide("Site");
    schema.vlans.push(
      { id: "v_10", numero: 10, nom: "Postes", usage: "utilisateurs", sousReseaux: ["10.0.10.0/24"] },
      { id: "v_20", numero: 20, nom: "Serveurs", usage: "serveurs", sousReseaux: ["10.0.20.0/24"] },
      { id: "v_99", numero: 99, nom: "Admin", usage: "gestion", sousReseaux: ["10.0.99.0/24"] },
    );
    return schema;
  }

  it("relève une cible hors du VLAN de gestion, et une source dans un VLAN d'utilisateurs", () => {
    const schema = site();
    const [pc, srv] = [poser(schema, "pc", "PC-Admin", "10.0.10.5/24"), poser(schema, "serveur", "SRV-1", "10.0.20.8/24")];
    relier(schema, { genre: "administration", de: pc.id, vers: srv.id });
    const hors = pointDe(schema, "admin-hors-gestion");
    expect(hors?.titre).toBe("Administration reçue hors du VLAN de gestion");
    expect(hors?.detail).toBe("SRV-1 est administré par PC-Admin, mais n'est que dans VLAN 20 « Serveurs ».");
    expect(hors).toMatchObject({ corriger: srv.id, objets: [srv.id, pc.id] });
    const depuis = pointDe(schema, "admin-depuis");
    expect(depuis?.titre).toBe("Administration depuis le VLAN 10 « Postes »");
    expect(depuis?.detail).toContain("un VLAN d'utilisateurs");

    // La cible reçoit une adresse de gestion, la source passe par un bastion : plus rien.
    srv.gestion = { adresse: "10.0.99.8/24" };
    pc.gestion = { vlan: 99 };
    expect(cles(schema).filter((c) => c?.startsWith("admin"))).toEqual([]);
  });

  it("n'en fait qu'un conseil quand l'usage est déduit du nom, et ne conclut rien sans VLAN ni adresse", () => {
    const schema = schemaVide("Site");
    schema.vlans.push({ id: "v_30", numero: 30, nom: "Invités", sousReseaux: ["10.0.30.0/24"] }, { id: "v_99", numero: 99, nom: "MGMT", sousReseaux: [] });
    const [pc, sw, nu] = [poser(schema, "pc", "Portable", "10.0.30.4/24"), poser(schema, "switch", "SW-1", "10.0.30.2/24"), poser(schema, "switch", "SW-2")];
    relier(schema, { genre: "administration", de: pc.id, vers: sw.id });
    relier(schema, { genre: "administration", de: nu.id, vers: nu.id });
    schema.relations.push({ ...structuredClone(schema.relations[0] as Relation), id: "r_perdue", vers: "absent" });
    const points = reglesDeServices(schema);
    expect(points.map((p) => p.titre)).toEqual(["Conseil : administration reçue hors du VLAN de gestion", "Conseil : administration depuis le VLAN 30 « Invités »"]);
    expect(points[0]?.detail).toContain("déduit de son nom");
    expect(points[1]?.detail).toContain("un VLAN d'invités");
  });

  it("dit qu'il n'y a aucun VLAN de gestion, et envoie vers « Sécuriser »", () => {
    const schema = schemaVide("Site");
    const [pc, sw, fw] = [poser(schema, "pc", "PC"), poser(schema, "switch", "SW-1"), poser(schema, "pare-feu", "FW")];
    relier(schema, { genre: "administration", de: pc.id, vers: sw.id });
    expect(pointDe(schema, "admin-sans-gestion")?.detail).toContain("1 relation d'administration est tracée");
    relier(schema, { genre: "administration", de: pc.id, vers: fw.id });
    const point = pointDe(schema, "admin-sans-gestion");
    expect(point?.detail).toContain("2 relations d'administration sont tracées");
    expect(point).toMatchObject({ securiser: true, objets: [sw.id, pc.id, fw.id] });
  });
});

describe("les flux", () => {
  it("relève un flux plus rapide que le câble le plus lent de son chemin", () => {
    const schema = schemaVide("Salle");
    const [esxi, sw, nas, seul] = [poser(schema, "esxi", "ESXi"), poser(schema, "switch", "SW-1"), poser(schema, "nas", "NAS"), poser(schema, "nas", "NAS-2")];
    cabler(schema, esxi, sw, 10000);
    const lent = cabler(schema, sw, nas, 1000);
    const flux = relier(schema, { genre: "flux", de: esxi.id, vers: nas.id, nom: "Sauvegarde", debit: 10000 });
    relier(schema, { genre: "flux", de: esxi.id, vers: seul.id, debit: 10000 });
    relier(schema, { genre: "flux", de: esxi.id, vers: nas.id });
    const point = pointDe(schema, "flux-debit");
    expect(point?.titre).toBe("Flux « Sauvegarde » plus rapide que son chemin");
    expect(point?.detail).toBe("ESXi → NAS annonce 10 Gbit/s ; le câble SW-1 ↔ NAS est à 1 Gbit/s.");
    expect(point?.objets).toEqual([lent.id, esxi.id, nas.id]);
    expect(cles(schema).filter((c) => c === "flux-debit")).toHaveLength(1);
    flux.debit = 1000;
    expect(cles(schema)).not.toContain("flux-debit");
    // Sans débit documenté, celui du port le plus lent fait foi.
    delete lent.debit;
    flux.debit = 2500;
    const port = sw.interfaces.find((i) => i.id === lent.a.interface);
    if (port) port.vitesse = 100;
    expect(pointDe(schema, "flux-debit")?.detail).toContain("100 Mbit/s");
    flux.nom = "";
    expect(pointDe(schema, "flux-debit")?.titre).toBe("Flux plus rapide que son chemin");
  });

  it("relève un flux entre deux réseaux que rien ne route, et « Montrer » cadre ses deux bouts", () => {
    const schema = schemaVide("Salle");
    const [a, sw, b] = [poser(schema, "serveur", "SRV-A", "10.0.20.5/24"), poser(schema, "switch", "SW-1"), poser(schema, "nas", "NAS", "10.0.30.9/24")];
    cabler(schema, a, sw);
    cabler(schema, sw, b);
    const flux = relier(schema, { genre: "flux", de: a.id, vers: b.id, nom: "Réplication" });
    const point = pointDe(schema, "flux-routage");
    expect(point?.titre).toBe("Flux « Réplication » sans routage entre ses deux réseaux");
    expect(point?.detail).toBe("SRV-A (10.0.20.0/24) et NAS (10.0.30.0/24) ne sont pas dans le même réseau, et aucun équipement qui route ne les relie : ce flux ne peut pas passer.");
    expect(point).toMatchObject({ cadrer: true, objets: [a.id, b.id], famille: "coherence" });

    // Un routeur sans adresse écrite : le doute lui profite.
    const routeur = poser(schema, "routeur", "R1");
    cabler(schema, sw, routeur);
    expect(cles(schema)).not.toContain("flux-routage");
    // Ses adresses disent qu'il ne connaît qu'un des deux réseaux : le flux ne passe pas.
    (routeur.interfaces[0] ?? ajouterInterface(schema, routeur.id)).adresses = [{ adresse: "10.0.20.1", prefixe: 24 }];
    flux.nom = "";
    expect(pointDe(schema, "flux-routage")?.titre).toBe("Flux sans routage entre ses deux réseaux");
    expect(pointDe(schema, "flux-routage")?.detail).toContain("R1 n'a pas d'adresse dans les deux");
    ajouterInterface(schema, routeur.id).adresses = [{ adresse: "10.0.30.1", prefixe: 24 }];
    expect(cles(schema)).not.toContain("flux-routage");
  });

  it("ne dit rien d'un flux dans un même réseau, sans préfixe, ou dont un bout route lui-même", () => {
    const schema = schemaVide("Salle");
    const [a, b, c, fw] = [poser(schema, "serveur", "A", "10.0.20.5/24"), poser(schema, "serveur", "B", "10.0.20.6/24"), poser(schema, "serveur", "C", "10.0.40.6"), poser(schema, "pare-feu", "FW", "10.0.50.1/24")];
    a.gestion = { adresse: "pas une adresse/24" };
    b.gestion = { adresse: "10.0.99.6/40" };
    relier(schema, { genre: "flux", de: a.id, vers: b.id });
    relier(schema, { genre: "flux", de: a.id, vers: c.id });
    relier(schema, { genre: "flux", de: a.id, vers: fw.id });
    schema.relations.push({ ...structuredClone(schema.relations[0] as Relation), id: "r_perdue", vers: "absent" });
    expect(cles(schema)).toEqual([]);
  });

  it("relève une sauvegarde hébergée par la machine qu'elle sauvegarde", () => {
    const schema = schemaVide("Salle");
    const [esxi, vm, sauvegarde, nas] = [poser(schema, "esxi", "ESXi"), poser(schema, "vm", "VM-Compta"), poser(schema, "vm", "VM-Backup"), poser(schema, "nas", "NAS")];
    relier(schema, { genre: "hebergement", de: esxi.id, vers: vm.id });
    relier(schema, { genre: "hebergement", de: esxi.id, vers: sauvegarde.id });
    relier(schema, { genre: "flux", de: vm.id, vers: sauvegarde.id, nom: "Sauvegarde" });
    relier(schema, { genre: "flux", de: vm.id, vers: nas.id, nom: "Sauvegarde externe" });
    relier(schema, { genre: "flux", de: vm.id, vers: sauvegarde.id, nom: "Réplication" });
    const points = reglesDeServices(schema).filter((p) => p.cle.startsWith("calcul:sauvegarde-sur-soi:"));
    expect(points).toHaveLength(1);
    expect(points[0]?.detail).toBe("VM-Compta se sauvegarde vers VM-Backup, sur le même hôte (ESXi) : sa panne emporte les données et leur copie.");
  });
});

describe("la criticité", () => {
  it("relève un équipement critique qui tient par un seul câble, ou par un seul voisin", () => {
    const schema = schemaVide("Salle");
    const [sw1, sw2, srv, isole, pc] = [poser(schema, "switch", "SW-1"), poser(schema, "switch", "SW-2"), poser(schema, "serveur", "ERP"), poser(schema, "serveur", "Isolé"), poser(schema, "pc", "PC")];
    srv.criticite = "critique";
    isole.criticite = "critique";
    cabler(schema, srv, sw1);
    cabler(schema, pc, sw1);
    expect(pointDe(schema, "critique-seul")).toMatchObject({ titre: "« ERP » est critique et tient par un seul câble", objets: [srv.id, sw1.id] });
    expect(pointDe(schema, "critique-seul")?.detail).toContain("Son seul câble va à SW-1");
    cabler(schema, srv, sw1);
    expect(pointDe(schema, "critique-seul")?.titre).toBe("« ERP » est critique et tient par un seul voisin");
    expect(pointDe(schema, "critique-seul")?.detail).toContain("Ses 2 câbles vont tous à SW-1 : sa panne le coupe");
    const prevu = cabler(schema, srv, sw2);
    prevu.statut = "prevu";
    expect(cles(schema)).toContain("critique-seul");
    prevu.statut = "actif";
    expect(cles(schema)).toEqual([]);
  });
});

describe("le rangement", () => {
  it("rapproche dans leur niveau deux équipements qu'un flux relie", () => {
    const schema = schemaVide("Salle");
    colonne = 0;
    const coeur = poser(schema, "switch-coeur", "CORE");
    const serveurs = ["A", "B", "C", "D", "E"].map((nom) => poser(schema, "serveur", nom));
    serveurs.forEach((s, k) => {
      s.position = { x: k * 180, y: 300 + (k % 2) * 40 };
      cabler(schema, coeur, s);
    });
    coeur.position = { x: 360, y: 0 };
    // Un serveur posé hors de sa rangée : de quoi proposer un rangement.
    (serveurs[2] as Equipement).position = { x: 360, y: 150 };
    relier(schema, { genre: "flux", de: (serveurs[0] as Equipement).id, vers: (serveurs[4] as Equipement).id, nom: "Sauvegarde" });
    const rangee = proposerDisposition(schema, undefined, "niveaux");
    expect(rangee).not.toBeNull();
    const x = (k: number) => (rangee?.places.get((serveurs[k] as Equipement).id) ?? (serveurs[k] as Equipement).position).x;
    expect(Math.abs(x(0) - x(4))).toBe(180);
  });
});

describe("les machines sans hôte déclaré (52A)", () => {
  it("un seul hyperviseur : le point porte de quoi les y rattacher, et s'en va une fois fait", () => {
    const schema = schemaVide("Essai");
    const hote = poser(schema, "esxi", "ESXi 1");
    const [vm1, vm2] = [poser(schema, "machine-virtuelle", "VM 1"), poser(schema, "machine-virtuelle", "VM 2")];
    expect(pointDe(schema, "sans-hote-seul")).toMatchObject({
      famille: "coherence",
      titre: "2 machines sans hyperviseur déclaré",
      detail: "VM 1 et VM 2 ; un seul hyperviseur sur le schéma, ESXi 1.",
      objets: [vm1.id, vm2.id],
      rattacher: hote.id,
      cadrer: true,
    });
    relier(schema, { genre: "hebergement", de: hote.id, vers: vm1.id });
    expect(pointDe(schema, "sans-hote-seul")).toMatchObject({ titre: "« VM 2 » sans hyperviseur déclaré", objets: [vm2.id] });
    relier(schema, { genre: "hebergement", de: hote.id, vers: vm2.id });
    expect(cles(schema)).not.toContain("sans-hote-seul");
  });

  it("plusieurs hyperviseurs : le conseil reste, sans correction ; aucun : rien à dire", () => {
    const schema = schemaVide("Essai");
    poser(schema, "machine-virtuelle", "VM 1");
    expect(cles(schema)).toEqual([]);
    poser(schema, "esxi", "ESXi 1");
    poser(schema, "proxmox", "PVE 1");
    expect(cles(schema)).toEqual(["sans-hote"]);
    expect(pointDe(schema, "sans-hote")?.rattacher).toBeUndefined();
  });
});

// Rangée 52B : un flux venu de l'extérieur, suivi le long des câbles.
describe("le flux exposé (52B)", () => {
  function site(avecPareFeu = false) {
    const schema = schemaVide("Essai");
    const net = poser(schema, "internet", "Internet 1");
    const routeur = poser(schema, "routeur", "RTR-01");
    const coeur = poser(schema, "switch-coeur", "SwitchTST01");
    const serveur = poser(schema, "serveur", "Serveur Maquette 1");
    const liens = [cabler(schema, net, routeur)];
    if (avecPareFeu) {
      const fw = poser(schema, "pare-feu", "FW");
      liens.push(cabler(schema, routeur, fw), cabler(schema, fw, coeur));
    } else {
      liens.push(cabler(schema, routeur, coeur));
    }
    liens.push(cabler(schema, coeur, serveur));
    return { schema, net, routeur, coeur, serveur, liens };
  }

  it("critique : aucun pare-feu sur le chemin, la cible hors DMZ ; un routeur seul ne filtre pas", () => {
    const { schema, net, serveur, liens } = site();
    const flux = relier(schema, { genre: "flux", de: net.id, vers: serveur.id, nom: "HTTPS 443" });
    expect(pointDe(schema, "flux-expose")).toEqual({
      cle: `calcul:flux-expose:${flux.id}`,
      famille: "securite",
      critique: true,
      titre: "Serveur Maquette 1 est joignable depuis Internet 1 sans filtrage",
      detail:
        "Flux « HTTPS 443 » de Internet 1 vers lui : aucun pare-feu sur le chemin, et il n'est pas en DMZ. Le serveur et son réseau sont à un rebond de l'extérieur. Chemin : Internet 1 → RTR-01 → SwitchTST01 → Serveur Maquette 1.",
      objets: [serveur.id, net.id],
      chemin: liens.map((l) => l.id),
      remedes: [
        { nom: "Un pare-feu en tête", genres: ["pare-feu"] },
        { nom: "Une DMZ derrière le pare-feu", genres: ["pare-feu", "dmz"] },
      ],
      cadrer: true,
      source: "calcul",
    });
    expect(pointsCritiques(schema).map((p) => p.cle)).toEqual([`calcul:flux-expose:${flux.id}`]);
  });

  it("passe en tête de la revue, donne au plan son chemin et sa cible, et s'ignore pour ce schéma", () => {
    const { schema, net, serveur, liens } = site();
    const double = poser(schema, "serveur", "SRV 2", "10.0.0.5/24");
    poser(schema, "serveur", "SRV 3", "10.0.0.5/24");
    relier(schema, { genre: "flux", de: net.id, vers: serveur.id });
    const points = revueDe(schema, [{ famille: "securite", element: double.id, titre: "Vu par l'assistant", detail: "" }]).points;
    expect(points.map((p) => [p.critique ?? false, p.famille])[0]).toEqual([true, "securite"]);
    expect(points[0]?.detail.startsWith("Flux de Internet 1 vers lui")).toBe(true);
    expect(numerosDuPlan(points)[0]).toEqual({ objet: serveur.id, numero: 1, titre: `1 : ${points[0]?.titre}`, critique: true });
    expect(numerosDuPlan(points)[1]?.critique).toBeUndefined();
    const alertes = alertesDuPlan(points);
    expect([[...alertes.chemins], [...alertes.cibles]]).toEqual([liens.map((l) => l.id), [serveur.id]]);
    ignorer(schema, points[0]?.cle ?? "");
    expect([pointsCritiques(schema), revueDe(schema).points.some((p) => p.critique)]).toEqual([[], false]);
  });

  it("ne dit rien derrière un pare-feu, en DMZ, sans chemin de câbles, vers l'extérieur, ou sans flux dessiné", () => {
    const filtre = site(true);
    relier(filtre.schema, { genre: "flux", de: filtre.net.id, vers: filtre.serveur.id });
    expect(cles(filtre.schema)).not.toContain("flux-expose");

    const { schema, net, routeur, serveur } = site();
    expect(pointsCritiques(schema)).toEqual([]);
    const flux = relier(schema, { genre: "flux", de: net.id, vers: serveur.id });
    schema.groupes.push({ id: "g_dmz", nom: "DMZ publique", position: { x: 0, y: 0 }, taille: { largeur: 10, hauteur: 10 }, membres: [serveur.id] } as Schema["groupes"][0]);
    expect(pointsCritiques(schema)).toEqual([]);
    schema.groupes = [];
    const cloud = poser(schema, "cloud", "Cloud");
    const seul = poser(schema, "serveur", "Sans câble");
    schema.relations = schema.relations.filter((r) => r.id !== flux.id);
    relier(schema, { genre: "flux", de: net.id, vers: seul.id });
    relier(schema, { genre: "flux", de: net.id, vers: cloud.id });
    relier(schema, { genre: "flux", de: routeur.id, vers: serveur.id });
    relier(schema, { genre: "dependance", de: net.id, vers: serveur.id });
    expect(pointsCritiques(schema)).toEqual([]);
  });

  it("un second chemin qui évite le pare-feu expose quand même", () => {
    const { schema, net, routeur, coeur, serveur } = site(true);
    relier(schema, { genre: "flux", de: net.id, vers: serveur.id });
    const direct = cabler(schema, routeur, coeur);
    expect(pointDe(schema, "flux-expose")?.chemin).toContain(direct.id);
  });

  it("SSH ou RDP venus de l'extérieur : critique même derrière un pare-feu, avec le bastion pour remède", () => {
    const { schema, net, serveur } = site(true);
    const ssh = relier(schema, { genre: "flux", de: net.id, vers: serveur.id, nom: "SSH 22" });
    expect(pointDe(schema, "admin-expose")).toMatchObject({
      cle: `calcul:admin-expose:${ssh.id}`,
      famille: "securite",
      critique: true,
      titre: "Serveur Maquette 1 s'administre depuis Internet 1 sans bastion ni VPN",
      objets: [serveur.id, net.id],
      remedes: [{ nom: "Passer par un bastion", genres: ["pare-feu", "bastion"] }],
    });
    expect(pointDe(schema, "admin-expose")?.detail).toContain("Chemin : Internet 1 → RTR-01 → FW → SwitchTST01 → Serveur Maquette 1.");
    expect(cles(schema)).not.toContain("flux-expose");
    for (const nom of ["RDP", "rdp/3389", "Accès VNC", "telnet"]) {
      ssh.nom = nom;
      expect(cles(schema)).toContain("admin-expose");
    }
    // « Transfert » contient « rdp » sans le dire : un mot entier seulement.
    ssh.nom = "Transferdp";
    expect(cles(schema)).not.toContain("admin-expose");
  });

  it("une relation « Administration » venue de l'extérieur compte aussi ; un bastion ou une passerelle VPN la font taire", () => {
    const { schema, net, routeur, coeur, serveur, liens } = site();
    relier(schema, { genre: "administration", de: net.id, vers: serveur.id });
    expect(pointDe(schema, "admin-expose")?.detail.startsWith("Flux de Internet 1 vers lui")).toBe(true);
    serveur.nom = "Bastion d'administration";
    expect(cles(schema)).not.toContain("admin-expose");
    serveur.nom = "Serveur Maquette 1";
    // Le seul chemin passe maintenant par une passerelle VPN.
    const vpn = poser(schema, "passerelle-vpn", "VPN");
    schema.liens = schema.liens.filter((l) => l.id !== liens[1]?.id);
    cabler(schema, routeur, vpn);
    cabler(schema, vpn, coeur);
    expect(cles(schema)).not.toContain("admin-expose");
  });
});
