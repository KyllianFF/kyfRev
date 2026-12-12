// Les règles fixes de la revue qui lisent ce que le dessin ne dit pas (50C) : l'usage des VLAN, la criticité, et les
// relations de services et flux. Tout est calculé ici, sans assistant : le même résultat à chaque fois, rien ne part.
// Une valeur déduite (un usage tiré du nom d'un VLAN) ne fait jamais une alerte : le point devient un conseil.

import { ipv4, reseauDe } from "./adressage";
import { routeEntreVlan } from "./configuration";
import { CLE_REVUE_MAX } from "./format";
import type { Equipement, Lien, Relation, Schema, UsageVlan, Vlan } from "./modele";
import { equipementDe, interfaceDe, vitesseEnClair } from "./modele";
import type { PointDeRevue } from "./revue";
import { HEBERGES, HYPERVISEURS, usageDe } from "./usages";

const cle = (regle: string, ...ids: string[]) => `calcul:${regle}:${ids.join("|")}`.slice(0, CLE_REVUE_MAX);
const liste = (noms: string[]) => (noms.length <= 1 ? (noms[0] ?? "") : `${noms.slice(0, -1).join(", ")} et ${noms.at(-1)}`);
const actif = (x: { statut: string }) => x.statut !== "prevu" && x.statut !== "indisponible" && x.statut !== "hors-service";

// --- Ce qu'un équipement porte : ses réseaux, ses VLAN, leurs usages -----------------------------------------------------

type Reseau = { ip: number; prefixe: number; reseau: string };

/** Les adresses d'un équipement dont le réseau se connaît (un préfixe est écrit). */
function reseauxDe(e: Equipement): Reseau[] {
  const brutes = e.interfaces.flatMap((i) => i.adresses.map((a) => (a.prefixe === undefined ? a.adresse : `${a.adresse}/${a.prefixe}`)));
  if (e.gestion?.adresse) brutes.push(e.gestion.adresse);
  const lus: Reseau[] = [];
  for (const brute of brutes) {
    const [adresse = "", bits] = brute.trim().split("/");
    const ip = ipv4(adresse);
    const prefixe = Number(bits);
    if (ip === null || !Number.isInteger(prefixe) || prefixe < 1 || prefixe > 32) continue;
    const reseau = reseauDe(adresse, prefixe);
    if (reseau) lus.push({ ip, prefixe, reseau });
  }
  return lus;
}

/** Un sous-réseau écrit « 10.0.99.0/24 » contient-il cette adresse ? */
function contient(sousReseau: string, ip: number): boolean {
  const [base = "", bits] = sousReseau.trim().split("/");
  const [debut, prefixe] = [ipv4(base), Number(bits)];
  if (debut === null || !Number.isInteger(prefixe) || prefixe < 1 || prefixe > 32) return false;
  const masque = prefixe === 32 ? 0xffffffff : ~(0xffffffff >>> prefixe) >>> 0;
  return (ip & masque) >>> 0 === (debut & masque) >>> 0;
}

/** « 10,20,30-40 » : les numéros, un à un. */
function numerosDe(texte: string | undefined): number[] {
  const numeros: number[] = [];
  for (const morceau of (texte ?? "").split(",")) {
    const [a, b] = morceau.split("-").map((n) => Number(n.trim()));
    if (a === undefined || !Number.isInteger(a) || a < 1) continue;
    const fin = b !== undefined && Number.isInteger(b) && b >= a ? Math.min(b, a + 4094) : a;
    for (let n = a; n <= fin; n++) numeros.push(n);
  }
  return numeros;
}

/** Les VLAN qu'un équipement porte : ceux de ses ports, celui de sa gestion, ceux dont un sous-réseau contient une de ses adresses. */
function vlansDe(schema: Schema, e: Equipement): Vlan[] {
  const numeros = new Set<number>();
  if (e.gestion?.vlan) numeros.add(e.gestion.vlan);
  for (const i of e.interfaces) {
    const c = i.vlan;
    if (!c) continue;
    for (const n of [c.acces, c.natif, c.voix]) if (n) numeros.add(n);
    for (const n of numerosDe(c.tagues)) numeros.add(n);
  }
  const adresses = reseauxDe(e);
  return schema.vlans.filter((v) => numeros.has(v.numero) || v.sousReseaux.some((s) => adresses.some((a) => contient(s, a.ip))));
}

type Usages = Map<UsageVlan, { vlan: Vlan; deduit: boolean }>;

/** Les usages des VLAN qu'un équipement porte ; un usage confirmé passe devant le même, déduit. */
function usagesDe(schema: Schema, e: Equipement): Usages {
  const usages: Usages = new Map();
  for (const vlan of vlansDe(schema, e)) {
    const u = usageDe(vlan);
    if (!u) continue;
    const connu = usages.get(u.usage);
    if (!connu || (connu.deduit && !u.deduit)) usages.set(u.usage, { vlan, deduit: u.deduit });
  }
  return usages;
}

// --- Les câbles : voisins, chemins ---------------------------------------------------------------------------------------

type Graphe = Map<string, { voisin: string; lien: Lien }[]>;

function grapheDe(schema: Schema): Graphe {
  const graphe: Graphe = new Map(schema.equipements.map((e) => [e.id, []]));
  for (const lien of schema.liens) {
    const [a, b] = [lien.a.equipement, lien.b.equipement];
    if (a === b || !actif(lien) || !graphe.has(a) || !graphe.has(b)) continue;
    graphe.get(a)?.push({ voisin: b, lien });
    graphe.get(b)?.push({ voisin: a, lien });
  }
  return graphe;
}

/** Le plus court chemin de câbles entre deux équipements ; rien s'ils ne sont pas reliés. */
function cheminDe(graphe: Graphe, de: string, vers: string, sauf?: (id: string) => boolean): Lien[] | null {
  const venu = new Map<string, { avant: string; lien: Lien } | null>([[de, null]]);
  const file = [de];
  for (let rang = 0; rang < file.length; rang++) {
    const ici = file[rang] as string;
    if (ici === vers) break;
    for (const { voisin, lien } of graphe.get(ici) ?? []) {
      if (venu.has(voisin) || (voisin !== vers && sauf?.(voisin))) continue;
      venu.set(voisin, { avant: ici, lien });
      file.push(voisin);
    }
  }
  if (!venu.has(vers)) return null;
  const chemin: Lien[] = [];
  for (let pas = venu.get(vers); pas; pas = venu.get(pas.avant)) chemin.unshift(pas.lien);
  return chemin;
}

/** Tout ce qu'un équipement atteint par les câbles, lui compris. */
function atteintsDe(graphe: Graphe, de: string): Set<string> {
  const vus = new Set([de]);
  const file = [de];
  for (let rang = 0; rang < file.length; rang++) {
    for (const { voisin } of graphe.get(file[rang] as string) ?? []) {
      if (!vus.has(voisin)) {
        vus.add(voisin);
        file.push(voisin);
      }
    }
  }
  return vus;
}

/** Le débit d'un câble : celui qui est documenté, sinon le plus lent de ses deux ports. */
function debitDe(schema: Schema, lien: Lien): number | undefined {
  if (lien.debit) return lien.debit;
  const vitesses = [interfaceDe(schema, lien.a)?.vitesse, interfaceDe(schema, lien.b)?.vitesse].filter((v): v is number => !!v);
  return vitesses.length > 0 ? Math.min(...vitesses) : undefined;
}

// --- Les règles ----------------------------------------------------------------------------------------------------------

type Contexte = { schema: Schema; graphe: Graphe; nom: (id: string) => string; relations: Relation[] };

const point = (p: Omit<PointDeRevue, "source">): PointDeRevue => ({ ...p, source: "calcul" });
const conseil = (deduit: boolean, titre: string) => (deduit ? `Conseil : ${titre.charAt(0).toLowerCase()}${titre.slice(1)}` : titre);
const DEDUIT = " L'usage du VLAN est déduit de son nom : confirmez-le dans « VLAN du schéma » pour en faire une alerte.";

/** Tous les équipements s'authentifient auprès d'un seul serveur, sans second ni paire. */
function serveurDAuthentificationUnique({ schema, nom, relations }: Contexte): PointDeRevue[] {
  const demandes = relations.filter((r) => r.genre === "authentification");
  const serveurs = [...new Set(demandes.map((r) => r.vers))];
  const seul = serveurs[0];
  if (serveurs.length !== 1 || !seul) return [];
  // Une paire seulement prévue compte : le remède est déjà dessiné.
  const double = schema.relations.some((r) => (r.genre === "haute-disponibilite" || r.genre === "cluster") && (r.de === seul || r.vers === seul));
  if (double) return [];
  const clients = [...new Set(demandes.map((r) => r.de))];
  return [
    point({
      cle: cle("auth-unique", seul),
      famille: "securite",
      titre: "Un seul serveur d'authentification",
      detail: `${liste(clients.map(nom))} ${clients.length > 1 ? "dépendent" : "dépend"} de ${nom(seul)}, sans second annuaire ni paire. S'il tombe, plus personne ne s'authentifie.`,
      objets: [seul, ...clients],
      // Le second annuaire est une redondance : il est au profil « Haute Dispo » (51C).
      securiser: "renforce",
    }),
  ];
}

const ACCES = new Set(["switch", "switch-acces", "borne-wifi", "point-acces"]);

/** Un VLAN d'utilisateurs ou de voix, confirmé, dont les switches d'accès n'authentifient personne : un conseil, jamais une alerte. */
function accesSansAuthentification({ schema, relations }: Contexte): PointDeRevue[] {
  const authentifies = new Set(relations.filter((r) => r.genre === "authentification").map((r) => r.de));
  const ouverts = schema.equipements.filter((e) => {
    if (!ACCES.has(e.type) || authentifies.has(e.id) || !actif(e)) return false;
    const usages = usagesDe(schema, e);
    return [usages.get("utilisateurs"), usages.get("voix")].some((u) => u && !u.deduit);
  });
  if (ouverts.length === 0) return [];
  return [
    point({
      cle: cle("acces-sans-auth", ...ouverts.map((e) => e.id).sort()),
      famille: "securite",
      titre: `Conseil : authentifier l'accès (802.1X) sur ${liste(ouverts.map((e) => e.nom))}`,
      detail: "Ces équipements portent un VLAN d'utilisateurs ou de voix, et aucune relation d'authentification n'en part : un appareil branché sur une prise entre sans être reconnu.",
      objets: ouverts.map((e) => e.id),
    }),
  ];
}

/** L'administration passe hors du VLAN de gestion, ou part d'un VLAN d'utilisateurs ou d'invités. */
function administrationIsolee({ schema, relations }: Contexte): PointDeRevue[] {
  const admins = relations.filter((r) => r.genre === "administration");
  if (admins.length === 0) return [];
  const gestion = schema.vlans.map((v) => ({ v, u: usageDe(v) })).filter((x) => x.u?.usage === "gestion");
  if (gestion.length === 0) {
    return [
      point({
        cle: cle("admin-sans-gestion"),
        famille: "securite",
        titre: "Des accès d'administration, mais aucun VLAN de gestion",
        detail: `${admins.length} relation${admins.length > 1 ? "s" : ""} d'administration ${admins.length > 1 ? "sont tracées" : "est tracée"}, et aucun VLAN du schéma n'a l'usage « Gestion » : l'administration circule avec le reste du trafic.`,
        objets: [...new Set(admins.flatMap((r) => [r.vers, r.de]))],
        securiser: true,
      }),
    ];
  }
  const gestionDeduite = gestion.every((x) => x.u?.deduit);
  const points: PointDeRevue[] = [];
  for (const r of admins) {
    const [source, cible] = [equipementDe(schema, r.de), equipementDe(schema, r.vers)];
    if (!source || !cible) continue;
    const [duSource, deLaCible] = [usagesDe(schema, source), usagesDe(schema, cible)];
    // Sans VLAN ni adresse lisible sur la cible, rien ne se conclut.
    if (deLaCible.size > 0 && !deLaCible.has("gestion")) {
      const ou = [...deLaCible.values()].map((u) => `VLAN ${u.vlan.numero} « ${u.vlan.nom} »`);
      const deduit = gestionDeduite || [...deLaCible.values()].every((u) => u.deduit);
      points.push(
        point({
          cle: cle("admin-hors-gestion", r.vers, r.de),
          famille: "securite",
          titre: conseil(deduit, "Administration reçue hors du VLAN de gestion"),
          detail: `${cible.nom} est administré par ${source.nom}, mais n'est que dans ${liste(ou)}.${deduit ? DEDUIT : ""}`,
          objets: [r.vers, r.de],
          corriger: r.vers,
        }),
      );
    }
    const depuis = (["invites", "utilisateurs"] as const).map((u) => duSource.get(u)).find((u) => u);
    if (depuis && !duSource.has("gestion")) {
      points.push(
        point({
          cle: cle("admin-depuis", r.de, r.vers),
          famille: "securite",
          titre: conseil(depuis.deduit, `Administration depuis le VLAN ${depuis.vlan.numero} « ${depuis.vlan.nom} »`),
          detail: `${source.nom} administre ${cible.nom} depuis un VLAN d'${depuis === duSource.get("invites") ? "invités" : "utilisateurs"} : un poste compromis atteint l'administration. Un bastion dans le VLAN de gestion l'évite.${depuis.deduit ? DEDUIT : ""}`,
          objets: [r.de, r.vers],
          corriger: r.de,
        }),
      );
    }
  }
  return points;
}

/** Un flux annonce plus de débit que le câble le plus lent de son chemin. */
function fluxPlusRapideQueSonChemin({ schema, graphe, nom, relations }: Contexte): PointDeRevue[] {
  const points: PointDeRevue[] = [];
  for (const r of relations) {
    if (r.genre !== "flux" || !r.debit) continue;
    const chemin = cheminDe(graphe, r.de, r.vers) ?? [];
    const lents = chemin.map((lien) => ({ lien, debit: debitDe(schema, lien) })).filter((x): x is { lien: Lien; debit: number } => x.debit !== undefined);
    const lent = lents.sort((x, y) => x.debit - y.debit)[0];
    if (!lent || lent.debit >= r.debit) continue;
    points.push(
      point({
        cle: cle("flux-debit", r.id),
        famille: "coherence",
        titre: `Flux ${r.nom ? `« ${r.nom} » ` : ""}plus rapide que son chemin`,
        detail: `${nom(r.de)} → ${nom(r.vers)} annonce ${vitesseEnClair(r.debit)} ; le câble ${nom(lent.lien.a.equipement)} ↔ ${nom(lent.lien.b.equipement)} est à ${vitesseEnClair(lent.debit)}.`,
        objets: [lent.lien.id, r.de, r.vers],
      }),
    );
  }
  return points;
}

/** Un flux entre deux réseaux, sans équipement qui route entre eux : il ne peut pas passer. */
function fluxSansRoutage({ schema, graphe, nom, relations }: Contexte): PointDeRevue[] {
  const points: PointDeRevue[] = [];
  for (const r of relations) {
    if (r.genre !== "flux") continue;
    const [source, cible] = [equipementDe(schema, r.de), equipementDe(schema, r.vers)];
    if (!source || !cible) continue;
    const [a, b] = [reseauxDe(source), reseauxDe(cible)];
    if (a.length === 0 || b.length === 0 || a.some((x) => b.some((y) => x.reseau === y.reseau))) continue;
    if (routeEntreVlan(source) || routeEntreVlan(cible)) continue;
    const atteints = atteintsDe(graphe, r.de);
    // Un équipement qui route et que les deux atteignent fait passer le flux, sauf si ses adresses disent le contraire :
    // sans adresse écrite, le doute lui profite.
    const routeurs = schema.equipements.filter((e) => atteints.has(e.id) && atteints.has(r.vers) && routeEntreVlan(e));
    const passe = routeurs.some((e) => {
      const siens = new Set(reseauxDe(e).map((x) => x.reseau));
      return siens.size === 0 || (a.some((x) => siens.has(x.reseau)) && b.some((y) => siens.has(y.reseau)));
    });
    if (passe) continue;
    points.push(
      point({
        cle: cle("flux-routage", r.id),
        famille: "coherence",
        titre: `Flux ${r.nom ? `« ${r.nom} » ` : ""}sans routage entre ses deux réseaux`,
        detail: `${nom(r.de)} (${a[0]?.reseau}) et ${nom(r.vers)} (${b[0]?.reseau}) ne sont pas dans le même réseau, et ${
          routeurs.length > 0 ? `${liste(routeurs.map((e) => e.nom))} n'a pas d'adresse dans les deux` : "aucun équipement qui route ne les relie"
        } : ce flux ne peut pas passer.`,
        objets: [r.de, r.vers],
        cadrer: true,
      }),
    );
  }
  return points;
}

/** Une sauvegarde posée sur la machine qu'elle sauvegarde : la panne de l'une emporte l'autre. */
function sauvegardeSurSoi({ schema, nom, relations }: Contexte): PointDeRevue[] {
  const hote = new Map(schema.relations.filter((r) => r.genre === "hebergement").map((r) => [r.vers, r.de]));
  const racine = (id: string) => {
    let ici = id;
    for (let tour = 0; tour < 8 && hote.has(ici); tour++) ici = hote.get(ici) as string;
    return ici;
  };
  return relations
    .filter((r) => r.genre === "flux" && /sauvegard|backup/i.test(r.nom ?? "") && r.de !== r.vers && racine(r.de) === racine(r.vers))
    .map((r) =>
      point({
        cle: cle("sauvegarde-sur-soi", r.id),
        famille: "securite",
        titre: "Une sauvegarde sur la machine qu'elle sauvegarde",
        detail: `${nom(r.de)} se sauvegarde vers ${nom(r.vers)}, sur le même hôte (${nom(racine(r.de))}) : sa panne emporte les données et leur copie.`,
        objets: [r.vers, r.de],
      }),
    );
}

/** Un équipement dit « critique » qui tient par un seul câble, ou par un seul voisin. */
function critiqueSansSecours({ schema, graphe }: Contexte): PointDeRevue[] {
  const points: PointDeRevue[] = [];
  for (const e of schema.equipements) {
    if (e.criticite !== "critique" || !actif(e)) continue;
    const cables = graphe.get(e.id) ?? [];
    const voisins = new Set(cables.map((c) => c.voisin));
    if (cables.length === 0 || voisins.size > 1) continue;
    const voisin = equipementDe(schema, [...voisins][0] ?? "");
    points.push(
      point({
        cle: cle("critique-seul", e.id),
        famille: "securite",
        titre: `« ${e.nom} » est critique et tient par ${cables.length > 1 ? "un seul voisin" : "un seul câble"}`,
        detail: `${cables.length > 1 ? `Ses ${cables.length} câbles vont tous` : "Son seul câble va"} à ${voisin?.nom ?? "un équipement"} : ${cables.length > 1 ? "sa panne" : "ce câble débranché, ou la panne de ce voisin,"} le coupe du réseau. Un second lien vers un autre équipement l'évite.`,
        objets: [e.id, ...(voisin ? [voisin.id] : [])],
        ...(voisin ? { panne: voisin.id } : {}),
      }),
    );
  }
  return points;
}

/**
 * Des machines hébergées sans hôte. Avec plusieurs hyperviseurs, « Réorganiser » ne sait pas sous lequel les ranger, et
 * la panne d'un hôte ne dit pas ce qu'elle emporte. Avec un seul, il n'y a pas de doute : le point porte sa correction,
 * « Les rattacher à ESXi 1 » (52A).
 */
function hebergesSansHote({ schema }: Contexte): PointDeRevue[] {
  const hyperviseurs = schema.equipements.filter((e) => HYPERVISEURS.has(e.type));
  if (hyperviseurs.length === 0) return [];
  const rattaches = new Set(schema.relations.filter((r) => r.genre === "hebergement").flatMap((r) => [r.de, r.vers]));
  const seuls = schema.equipements.filter((e) => HEBERGES.has(e.type) && !rattaches.has(e.id));
  if (seuls.length === 0) return [];
  const hote = hyperviseurs[0];
  if (hyperviseurs.length === 1 && hote) {
    return [
      point({
        cle: cle("sans-hote-seul", ...seuls.map((e) => e.id).sort()),
        famille: "coherence",
        titre: seuls.length > 1 ? `${seuls.length} machines sans hyperviseur déclaré` : `« ${seuls[0]?.nom} » sans hyperviseur déclaré`,
        detail: `${liste(seuls.map((e) => e.nom))} ; un seul hyperviseur sur le schéma, ${hote.nom}.`,
        objets: seuls.map((e) => e.id),
        rattacher: hote.id,
        cadrer: true,
      }),
    ];
  }
  return [
    point({
      cle: cle("sans-hote", ...seuls.map((e) => e.id).sort()),
      famille: "coherence",
      titre: seuls.length > 1 ? `Conseil : rattacher ${seuls.length} machines à leur hyperviseur` : `Conseil : rattacher « ${seuls[0]?.nom} » à son hyperviseur`,
      detail: `${liste(seuls.map((e) => e.nom))} ${seuls.length > 1 ? "n'ont" : "n'a"} pas de relation « Hébergement », et le schéma a plusieurs hyperviseurs : « Réorganiser » ${seuls.length > 1 ? "les" : "la"} laisse à part, faute de savoir sous lequel ${seuls.length > 1 ? "les" : "la"} ranger.`,
      objets: seuls.map((e) => e.id),
    }),
  ];
}

/** Ce qui est hors du site : Internet, un opérateur, un service cloud. */
const DEHORS = new Set(["internet", "reseau-operateur", "cloud"]);
/** Un flux d'administration, à son nom : SSH, RDP et leurs cousins. */
const ADMINISTRATION = /(^|[^a-z0-9])(ssh|rdp|telnet|vnc|winrm|3389)([^a-z0-9]|$)/i;

/**
 * Un flux venu de l'extérieur vers l'intérieur (52B), suivi le long des câbles. Critique quand un chemin évite tout
 * pare-feu et que la cible n'est pas dans une zone DMZ : un routeur seul ne filtre pas. Un flux d'administration (SSH,
 * RDP, ou une relation « Administration ») venu de l'extérieur l'est aussi, pare-feu ou non, tant qu'il ne passe pas par
 * une passerelle VPN ou n'arrive pas sur un bastion. Sans flux dessiné, la règle ne dit rien.
 */
function fluxExposes({ schema, graphe, nom, relations }: Contexte): PointDeRevue[] {
  const type = (id: string) => equipementDe(schema, id)?.type ?? "";
  const enDmz = new Set(schema.groupes.filter((g) => /dmz/i.test(g.nom)).flatMap((g) => g.membres));
  const points: PointDeRevue[] = [];
  for (const r of relations) {
    if ((r.genre !== "flux" && r.genre !== "administration") || !DEHORS.has(type(r.de)) || DEHORS.has(type(r.vers))) continue;
    const admin = r.genre === "administration" || ADMINISTRATION.test(r.nom ?? "");
    const bastion = /bastion/i.test(nom(r.vers));
    if (admin ? bastion : enDmz.has(r.vers)) continue;
    const chemin = cheminDe(graphe, r.de, r.vers, (id) => type(id) === (admin ? "passerelle-vpn" : "pare-feu"));
    if (!chemin) continue;
    // Le chemin, équipement par équipement, depuis la source.
    const etapes = [r.de];
    for (const l of chemin) etapes.push(l.a.equipement === etapes[etapes.length - 1] ? l.b.equipement : l.a.equipement);
    const flux = r.nom ? `« ${r.nom} » ` : "";
    points.push(
      point({
        cle: cle(admin ? "admin-expose" : "flux-expose", r.id),
        famille: "securite",
        critique: true,
        titre: admin ? `${nom(r.vers)} s'administre depuis ${nom(r.de)} sans bastion ni VPN` : `${nom(r.vers)} est joignable depuis ${nom(r.de)} sans filtrage`,
        detail: admin
          ? `Flux ${flux}de ${nom(r.de)} vers lui : un accès d'administration ouvert sur l'extérieur est la première chose qu'on y cherche. Chemin : ${etapes.map(nom).join(" → ")}.`
          : `Flux ${flux}de ${nom(r.de)} vers lui : aucun pare-feu sur le chemin, et il n'est pas en DMZ. Le serveur et son réseau sont à un rebond de l'extérieur. Chemin : ${etapes.map(nom).join(" → ")}.`,
        objets: [r.vers, r.de],
        chemin: chemin.map((l) => l.id),
        remedes: admin
          ? [{ nom: "Passer par un bastion", genres: ["pare-feu", "bastion"] }]
          : [
              { nom: "Un pare-feu en tête", genres: ["pare-feu"] },
              { nom: "Une DMZ derrière le pare-feu", genres: ["pare-feu", "dmz"] },
            ],
        cadrer: true,
      }),
    );
  }
  return points;
}

/** Les points critiques seuls (52B) : leur pastille reste sur le plan, revue fermée ; sans ceux qu'on a ignorés. */
export function pointsCritiques(schema: Schema): PointDeRevue[] {
  const ignores = new Set(schema.revueIgnores ?? []);
  const contexte: Contexte = {
    schema,
    graphe: grapheDe(schema),
    nom: (id) => equipementDe(schema, id)?.nom ?? "?",
    relations: schema.relations.filter((r) => actif(r) && equipementDe(schema, r.de) && equipementDe(schema, r.vers)),
  };
  return fluxExposes(contexte).filter((p) => !ignores.has(p.cle));
}

/** Les points que donnent les règles de services, la sécurité d'abord. */
export function reglesDeServices(schema: Schema): PointDeRevue[] {
  const contexte: Contexte = {
    schema,
    graphe: grapheDe(schema),
    nom: (id) => equipementDe(schema, id)?.nom ?? "?",
    relations: schema.relations.filter((r) => actif(r) && equipementDe(schema, r.de) && equipementDe(schema, r.vers)),
  };
  return [
    ...fluxExposes(contexte),
    ...serveurDAuthentificationUnique(contexte),
    ...administrationIsolee(contexte),
    ...sauvegardeSurSoi(contexte),
    ...critiqueSansSecours(contexte),
    ...accesSansAuthentification(contexte),
    ...fluxPlusRapideQueSonChemin(contexte),
    ...fluxSansRoutage(contexte),
    ...hebergesSansHote(contexte),
  ];
}
