// Exporter une configuration (rangée 59, lot 6B) : ce que le schéma sait d'un équipement, écrit en Cisco IOS (S1). Un
// squelette, jamais une configuration complète : trois lignes de commentaire disent ce qui manque, et rien n'est inventé
// pour combler. Avec une running-config jointe (35B), les écarts sur ce que le schéma sait (E1).

import { definition } from "./catalogue";
import type { Agregat, ConfigVlan, Equipement, Interface, Schema } from "./modele";

/** Les types qui ont des ports réglés : un serveur ou un poste n'en a pas. */
const CONFIGURABLES = new Set(["switch", "switch-coeur", "switch-distribution", "switch-stockage", "routeur", "pare-feu", "equipement-reseau"]);
const COMMUTATEURS = new Set(["switch", "switch-coeur", "switch-distribution", "switch-stockage"]);

/** Les équipements dont on peut tirer un squelette : ceux qui ont des ports réglés. */
export function equipementsConfigurables(schema: Schema): Equipement[] {
  return schema.equipements.filter((e) => CONFIGURABLES.has(e.type));
}

export const estConfigurable = (e: Equipement): boolean => CONFIGURABLES.has(e.type);

// --- Écrire pour un équipement Cisco -----------------------------------------------------------------------------------

/** Sans accent ni caractère hors ASCII : un équipement Cisco refuse le reste (CŒUR-1 devient COEUR-1). */
export function enAscii(texte: string): string {
  return texte
    .replace(/Œ/g, "OE")
    .replace(/œ/g, "oe")
    .replace(/Æ/g, "AE")
    .replace(/æ/g, "ae")
    .replace(/ß/g, "ss")
    .normalize("NFD")
    .replace(/\p{M}/gu, "")
    .replace(/[^\x20-\x7e]/g, "")
    .replace(/\s+/g, " ")
    .trim();
}

/** Un nom d'hôte valide : lettres, chiffres et tirets, une lettre en tête, 63 au plus. */
export function nomDHote(e: Equipement): string {
  const brut = enAscii(e.nomHote || e.nom)
    .replace(/[\s_.]+/g, "-")
    .replace(/[^A-Za-z0-9-]/g, "")
    .replace(/^-+|-+$/g, "");
  const nom = /^[A-Za-z]/.test(brut) ? brut : `R-${brut}`;
  return nom.slice(0, 63) || "equipement";
}

const ABREGES: [RegExp, string][] = [
  [/^(?:hu|hundredgige?)$/i, "HundredGigE"],
  [/^(?:fo|fortygigabitethernet)$/i, "FortyGigabitEthernet"],
  [/^(?:twe|twentyfivegige)$/i, "TwentyFiveGigE"],
  [/^(?:te|tengigabitethernet|tengige)$/i, "TenGigabitEthernet"],
  [/^(?:tw|twogigabitethernet)$/i, "TwoGigabitEthernet"],
  [/^(?:gi|ge|gig|gigabitethernet)$/i, "GigabitEthernet"],
  [/^(?:fa|fastethernet)$/i, "FastEthernet"],
  [/^(?:eth|ethernet)$/i, "Ethernet"],
  [/^(?:po|port-channel)$/i, "Port-channel"],
  [/^(?:vl|vlan)$/i, "Vlan"],
];

/** Le préfixe Cisco d'après la vitesse d'un port, quand son nom n'est qu'un numéro. */
function prefixeDeVitesse(vitesse: number | undefined): string {
  if (vitesse === undefined) return "GigabitEthernet";
  if (vitesse >= 100_000) return "HundredGigE";
  if (vitesse >= 40_000) return "FortyGigabitEthernet";
  if (vitesse >= 25_000) return "TwentyFiveGigE";
  if (vitesse >= 10_000) return "TenGigabitEthernet";
  if (vitesse >= 2500) return "TwoGigabitEthernet";
  if (vitesse >= 1000) return "GigabitEthernet";
  return "FastEthernet";
}

/** Le nom Cisco d'un port : « Gi1/0/1 » ou « 1/0/1 » deviennent « GigabitEthernet1/0/1 » ; `sur` : faux s'il est deviné. */
export function nomCisco(nom: string, vitesse?: number): { nom: string; sur: boolean } {
  const net = nom.trim();
  const m = /^([A-Za-z-]+)\s*(\d+(?:[/.:]\d+)*)$/.exec(net);
  if (m) {
    const complet = ABREGES.find(([re]) => re.test(m[1] as string))?.[1];
    return complet ? { nom: `${complet}${m[2]}`, sur: true } : { nom: net, sur: false };
  }
  if (/^\d+(?:\/\d+)+$/.test(net)) return { nom: `${prefixeDeVitesse(vitesse)}${net}`, sur: true };
  if (/^\d+$/.test(net)) return { nom: `${prefixeDeVitesse(vitesse)}1/0/${net}`, sur: false };
  return { nom: net, sur: false };
}

/** Le nom d'une interface lu dans une configuration, pour comparer : complet et en minuscules. */
const cleDInterface = (nom: string) => nomCisco(nom).nom.toLowerCase();

const MASQUES = (prefixe: number) => {
  const bits = prefixe <= 0 ? 0 : (0xffffffff << (32 - Math.min(32, prefixe))) >>> 0;
  return [24, 16, 8, 0].map((d) => (bits >>> d) & 255).join(".");
};

/** « 10.0.0.1/24 » ou une adresse et son préfixe → « 10.0.0.1 255.255.255.0 » ; rien pour une adresse IPv6 ou illisible. */
export function adresseEtMasque(adresse: string, prefixe?: number): string | null {
  const [ip, avecBarre] = adresse.trim().split("/");
  if (!ip || !/^(\d{1,3}\.){3}\d{1,3}$/.test(ip) || ip.split(".").some((o) => Number(o) > 255)) return null;
  const p = prefixe ?? (avecBarre !== undefined ? Number(avecBarre) : 24);
  if (!Number.isInteger(p) || p < 0 || p > 32) return null;
  return `${ip} ${MASQUES(p)}`;
}

/** Les VLAN d'une liste « 10,20,30-32 », un à un ; une plage démesurée n'est pas dépliée. */
export function vlansDeLaListe(liste: string | undefined): number[] {
  const vus: number[] = [];
  for (const morceau of (liste ?? "").split(/[\s,;]+/).filter(Boolean)) {
    const [debut, fin] = morceau.split("-").map(Number);
    if (debut === undefined || !Number.isInteger(debut)) continue;
    const dernier = fin !== undefined && Number.isInteger(fin) ? fin : debut;
    if (dernier - debut > 4094) continue;
    for (let n = debut; n <= dernier; n++) if (n >= 1 && n <= 4094) vus.push(n);
  }
  return [...new Set(vus)].sort((a, b) => a - b);
}

/** « 10,20,30,31,32 » → « 10,20,30-32 ». */
export function listeDeVlans(vlans: readonly number[]): string {
  const tries = [...new Set(vlans)].sort((a, b) => a - b);
  const morceaux: string[] = [];
  for (let k = 0; k < tries.length; ) {
    let fin = k;
    while (fin + 1 < tries.length && (tries[fin + 1] as number) === (tries[fin] as number) + 1) fin++;
    morceaux.push(fin - k >= 2 ? `${tries[k]}-${tries[fin]}` : tries.slice(k, fin + 1).join(","));
    k = fin + 1;
  }
  return morceaux.join(",");
}

type Port = { iface: Interface; nom: string; sur: boolean; config?: ConfigVlan; agregat?: Agregat; voisin?: string; adresse?: string };

/** Ce que le schéma sait des ports d'un équipement, dans l'ordre de ses interfaces : seulement ceux qui ont quelque chose. */
function portsDe(schema: Schema, e: Equipement): Port[] {
  const ports: Port[] = [];
  for (const iface of e.interfaces) {
    if (/^vlan\s*\d+$/i.test(iface.nom.trim())) continue;
    const lien = schema.liens.find((l) => (l.a.equipement === e.id && l.a.interface === iface.id) || (l.b.equipement === e.id && l.b.interface === iface.id));
    const autre = lien ? (lien.a.equipement === e.id ? lien.b : lien.a) : undefined;
    const voisin = autre ? schema.equipements.find((x) => x.id === autre.equipement) : undefined;
    const sonPort = voisin?.interfaces.find((i) => i.id === autre?.interface);
    const agregat = schema.agregats.find((a) => a.equipement === e.id && a.membres.includes(iface.id));
    const adresse = iface.adresses[0] ? (adresseEtMasque(iface.adresses[0].adresse, iface.adresses[0].prefixe) ?? undefined) : undefined;
    const config = agregat?.vlan ?? iface.vlan;
    if (!lien && !config && !agregat && !adresse && iface.admin !== "desactive" && !iface.description) continue;
    const { nom, sur } = nomCisco(iface.nom, iface.vitesse);
    ports.push({
      iface,
      nom,
      sur,
      ...(config ? { config } : {}),
      ...(agregat ? { agregat } : {}),
      ...(voisin ? { voisin: enAscii(`vers ${voisin.nom}${sonPort ? ` ${sonPort.nom}` : ""}`) } : {}),
      ...(adresse ? { adresse } : {}),
    });
  }
  return ports;
}

/** Le numéro d'un agrégat : les chiffres de son nom (« Po1 », « LAG 2 »), sinon son rang. */
const numeroDAgregat = (schema: Schema, a: Agregat) => Number(/(\d+)\s*$/.exec(a.nom)?.[1] ?? schema.agregats.filter((x) => x.equipement === a.equipement).indexOf(a) + 1);

function lignesVlan(config: ConfigVlan | undefined): string[] {
  if (!config) return [];
  if (config.mode === "acces") {
    return [" switchport mode access", ...(config.acces !== undefined ? [` switchport access vlan ${config.acces}`] : []), ...(config.voix !== undefined ? [` switchport voice vlan ${config.voix}`] : [])];
  }
  const natif = config.natif ?? (config.mode === "hybride" ? config.acces : undefined);
  const tagues = vlansDeLaListe(config.tagues);
  return [
    " switchport mode trunk",
    ...(natif !== undefined && natif !== 1 ? [` switchport trunk native vlan ${natif}`] : []),
    ...(tagues.length > 0 ? [` switchport trunk allowed vlan ${listeDeVlans(tagues)}`] : []),
  ];
}

/** Les VLAN que les ports de l'équipement emploient, et celui de sa gestion. */
function vlansEmployes(e: Equipement, ports: readonly Port[], agregats: readonly Agregat[]): number[] {
  const vus = new Set<number>();
  const ajouter = (c: ConfigVlan | undefined) => {
    if (!c) return;
    for (const n of [c.acces, c.natif, c.voix]) if (n !== undefined) vus.add(n);
    for (const n of vlansDeLaListe(c.tagues)) vus.add(n);
  };
  for (const p of ports) ajouter(p.config);
  for (const a of agregats) ajouter(a.vlan);
  if (e.gestion?.vlan !== undefined) vus.add(e.gestion.vlan);
  vus.delete(1);
  return [...vus].sort((a, b) => a - b);
}

/**
 * Le squelette Cisco IOS d'un équipement : son nom d'hôte, ses VLAN, chaque port réglé ou câblé (accès, trunk, voix,
 * agrégat, description de l'équipement d'en face), ses adresses, sa passerelle et son DNS. Rien d'autre : ni mot de
 * passe, ni AAA, ni routage, ni spanning-tree, et l'en-tête le dit. Les références de secrets ne sortent jamais.
 */
export function squeletteIos(schema: Schema, e: Equipement, le: Date): string {
  const date = `${String(le.getDate()).padStart(2, "0")}/${String(le.getMonth() + 1).padStart(2, "0")}/${le.getFullYear()}`;
  const ports = portsDe(schema, e);
  const agregats = schema.agregats.filter((a) => a.equipement === e.id);
  const commutateur = COMMUTATEURS.has(e.type);
  const lignes = [
    `! ${nomDHote(e)} - squelette tire du schema "${enAscii(schema.titre || "Schema reseau")}", le ${date}`,
    "! Le schema ne sait pas : mots de passe, comptes, AAA, routage, ACL, spanning-tree.",
    "! Rien de tout cela n'est ecrit ici : a completer avant de l'appliquer.",
    ...(e.type === "pare-feu" ? ["! Syntaxe Cisco IOS : un pare-feu (ASA, FTD...) en a une autre, a adapter."] : []),
    `hostname ${nomDHote(e)}`,
    "!",
  ];
  const employes = vlansEmployes(e, ports, agregats);
  if (employes.length > 0) {
    const sansNom: number[] = [];
    for (const n of employes) {
      const v = schema.vlans.find((x) => x.numero === n);
      const nom = v ? enAscii(v.nom).replace(/\s+/g, "_").replace(/[^\w-]/g, "").slice(0, 32) : "";
      if (nom) lignes.push(`vlan ${n}`, ` name ${nom}`);
      else sansNom.push(n);
    }
    if (sansNom.length > 0) lignes.push(`vlan ${listeDeVlans(sansNom)}`);
    lignes.push("!");
  }
  for (const a of agregats) {
    lignes.push(`interface Port-channel${numeroDAgregat(schema, a)}`, ...(a.nom ? [` description ${enAscii(a.nom).slice(0, 240)}`] : []), ...lignesVlan(a.vlan), "!");
  }
  for (const p of ports) {
    if (!p.sur) lignes.push(`! "${enAscii(p.iface.nom)}" : nom d'interface ${/^\d+$/.test(p.iface.nom.trim()) ? "devine" : "qui n'est pas Cisco"}, a verifier.`);
    lignes.push(`interface ${enAscii(p.nom)}`);
    const description = p.voisin ?? (p.iface.description ? enAscii(p.iface.description) : "");
    if (description) lignes.push(` description ${description.slice(0, 240)}`);
    if (p.adresse) lignes.push(...(commutateur ? [" no switchport"] : []), ` ip address ${p.adresse}`);
    else if (!p.agregat) lignes.push(...lignesVlan(p.config));
    if (p.agregat) {
      const mode = p.agregat.mode === "statique" ? "on" : p.agregat.lacp === "passif" ? "passive" : "active";
      lignes.push(` channel-group ${numeroDAgregat(schema, p.agregat)} mode ${mode}`);
    }
    if (p.iface.admin === "desactive") lignes.push(" shutdown");
    lignes.push("!");
  }
  // Les interfaces VLAN du schéma, puis l'adresse de gestion si aucune ne la porte.
  const svis = e.interfaces.filter((i) => /^vlan\s*\d+$/i.test(i.nom.trim()));
  const ecrites = new Set<string>();
  for (const i of svis) {
    const a = i.adresses[0] ? adresseEtMasque(i.adresses[0].adresse, i.adresses[0].prefixe) : null;
    const nom = nomCisco(i.nom).nom;
    ecrites.add(nom.toLowerCase());
    lignes.push(`interface ${nom}`, ...(a ? [` ip address ${a}`] : []), "!");
    if (a) ecrites.add(a.split(" ")[0] as string);
  }
  const gestion = e.gestion?.adresse ? adresseEtMasque(e.gestion.adresse) : null;
  const portDeGestion = e.gestion?.interface ? ports.find((p) => p.iface.id === e.gestion?.interface) : undefined;
  if (gestion && !ecrites.has(gestion.split(" ")[0] as string) && !portDeGestion?.adresse) {
    if (portDeGestion) lignes.push(`interface ${enAscii(portDeGestion.nom)}`, ...(commutateur ? [" no switchport"] : []), ` ip address ${gestion}`, "!");
    else if (e.gestion?.vlan !== undefined && !ecrites.has(`vlan${e.gestion.vlan}`)) lignes.push(`interface Vlan${e.gestion.vlan}`, ` ip address ${gestion}`, "!");
    else lignes.push(`! Adresse de gestion documentee : ${gestion} (interface a choisir).`);
  }
  if (e.passerelle?.trim()) {
    const passerelle = enAscii(e.passerelle.trim());
    lignes.push(commutateur ? `ip default-gateway ${passerelle}` : `! Passerelle documentee : ${passerelle} (route par defaut a ecrire).`);
  }
  for (const dns of (e.dns ?? "").split(/[\s,;]+/).filter(Boolean)) lignes.push(`ip name-server ${enAscii(dns)}`);
  lignes.push("end", "");
  return lignes.join("\n");
}

/** Le nom du fichier d'un squelette : le nom de l'équipement, sans ce que Windows refuse. */
export function fichierDuSquelette(e: Equipement): string {
  const nom = enAscii(e.nom).replace(/[\\/:*?"<>|]+/g, "-").replace(/^\.+/, "").trim() || "equipement";
  return `${nom}.txt`;
}

// --- Comparer avec la configuration jointe (E1) -----------------------------------------------------------------------

type PortLu = { mode?: "acces" | "trunk"; acces?: number; natif?: number; tagues?: number[]; groupe?: number; adresse?: string };
export type ConfigurationLue = { hostname?: string; interfaces: Map<string, PortLu & { nom: string }> };

/** Une running-config, lue sur ce que le schéma sait seulement : le mode des ports, leurs VLAN, leur agrégat, leurs adresses. */
export function lireConfiguration(texte: string): ConfigurationLue {
  const lue: ConfigurationLue = { interfaces: new Map() };
  let courant: (PortLu & { nom: string }) | null = null;
  for (const brute of texte.replace(/\r\n?/g, "\n").split("\n")) {
    const ligne = brute.replace(/\s+$/, "");
    const m = /^interface\s+(\S+)/i.exec(ligne);
    if (m) {
      courant = { nom: m[1] as string };
      lue.interfaces.set(cleDInterface(m[1] as string), courant);
      continue;
    }
    if (!/^\s/.test(ligne)) {
      courant = null;
      const h = /^hostname\s+(\S+)/i.exec(ligne);
      if (h) lue.hostname = h[1] as string;
      continue;
    }
    if (!courant) continue;
    const l = ligne.trim();
    let r: RegExpExecArray | null;
    if ((r = /^switchport mode (access|trunk)/i.exec(l))) courant.mode = r[1]?.toLowerCase() === "access" ? "acces" : "trunk";
    else if ((r = /^switchport access vlan (\d+)/i.exec(l))) courant.acces = Number(r[1]);
    else if ((r = /^switchport trunk native vlan (\d+)/i.exec(l))) courant.natif = Number(r[1]);
    else if ((r = /^switchport trunk allowed vlan add (\S+)/i.exec(l))) courant.tagues = [...(courant.tagues ?? []), ...vlansDeLaListe(r[1])];
    else if ((r = /^switchport trunk allowed vlan (\S+)/i.exec(l))) courant.tagues = /^(all)$/i.test(r[1] ?? "") ? undefined : vlansDeLaListe(r[1]);
    else if ((r = /^channel-group (\d+)/i.exec(l))) courant.groupe = Number(r[1]);
    else if ((r = /^ip address (\S+) (\S+)/i.exec(l))) courant.adresse = r[1];
  }
  return lue;
}

export type Ecart = { port: string; quoi: string; detail: string; interface?: string };

const court = (nom: string) =>
  nom.replace(/^GigabitEthernet/i, "Gi").replace(/^TenGigabitEthernet/i, "Te").replace(/^FastEthernet/i, "Fa").replace(/^TwentyFiveGigE/i, "Twe").replace(/^TwoGigabitEthernet/i, "Tw").replace(/^FortyGigabitEthernet/i, "Fo").replace(/^HundredGigE/i, "Hu").replace(/^Port-channel/i, "Po");

/**
 * Les écarts entre le schéma et une running-config jointe, sur ce que le schéma sait seulement : le mode d'un port, son
 * VLAN d'accès, son VLAN natif et ses VLAN autorisés, son agrégat, son adresse ; et un trunk de la configuration qu'aucun
 * câble du schéma ne porte. Le reste de la configuration (mots de passe, routage…) n'est pas comparé.
 */
export function ecartsAvecLaConfiguration(schema: Schema, e: Equipement, texte: string): Ecart[] {
  const lue = lireConfiguration(texte);
  const ecarts: Ecart[] = [];
  const nomDuVlan = (n: number) => schema.vlans.find((v) => v.numero === n)?.nom;
  const dit = (n: number) => (nomDuVlan(n) ? `${n} (${nomDuVlan(n)})` : String(n));
  /** Le mode et les VLAN d'un port d'accès ou d'un trunk, contre ce que la configuration en dit. */
  const comparerVlan = (c: ConfigVlan, r: PortLu, ecart: (quoi: string, detail: string) => void) => {
    const modeLu = r.mode ?? (r.tagues || r.natif !== undefined ? "trunk" : "acces");
    const voulu = c.mode === "acces" ? "acces" : "trunk";
    if (modeLu !== voulu) {
      ecart("mode", `Le schéma dit ${voulu === "acces" ? "accès" : "trunk"}, la configuration dit ${modeLu === "acces" ? "accès" : "trunk"}.`);
      return;
    }
    if (voulu === "acces") {
      const [schemaDit, configDit] = [c.acces ?? 1, r.acces ?? 1];
      if (schemaDit !== configDit) ecart("VLAN d'accès", `Le schéma dit ${dit(schemaDit)}, la configuration dit ${dit(configDit)}.`);
      return;
    }
    const [natifSchema, natifConfig] = [c.natif ?? (c.mode === "hybride" ? c.acces : undefined) ?? 1, r.natif ?? 1];
    if (natifSchema !== natifConfig) ecart("VLAN natif", `Le schéma dit ${dit(natifSchema)}, la configuration dit ${dit(natifConfig)}.`);
    const [autorisesSchema, autorisesConfig] = [vlansDeLaListe(c.tagues), r.tagues];
    if (autorisesSchema.length > 0 && (!autorisesConfig || listeDeVlans(autorisesSchema) !== listeDeVlans(autorisesConfig))) {
      ecart("VLAN autorisés", `Le schéma dit ${listeDeVlans(autorisesSchema)}, la configuration dit ${autorisesConfig ? listeDeVlans(autorisesConfig) || "aucun" : "tous"}.`);
    }
  };
  const vus = new Set<string>();
  // Un agrégat porte les VLAN de ses ports : il se compare sous son nom, Port-channel.
  for (const a of schema.agregats.filter((x) => x.equipement === e.id)) {
    const nom = `Port-channel${numeroDAgregat(schema, a)}`;
    vus.add(nom.toLowerCase());
    const r = lue.interfaces.get(nom.toLowerCase());
    const ecart = (quoi: string, detail: string) => ecarts.push({ port: court(nom), quoi, detail, ...(a.membres[0] ? { interface: a.membres[0] } : {}) });
    if (!r) {
      if (a.vlan) ecart("absente", "Le schéma la règle, la configuration jointe ne la nomme pas.");
    } else if (a.vlan) comparerVlan(a.vlan, r, ecart);
  }
  const ports = portsDe(schema, e);
  for (const p of ports) {
    const cle = p.nom.toLowerCase();
    vus.add(cle);
    const r = lue.interfaces.get(cle);
    const port = court(p.nom);
    const ecart = (quoi: string, detail: string) => ecarts.push({ port, quoi, detail, interface: p.iface.id });
    if (!r) {
      if (p.config || p.adresse || p.agregat) ecart("absente", "Le schéma la règle, la configuration jointe ne la nomme pas.");
      continue;
    }
    if (p.adresse && r.adresse !== p.adresse.split(" ")[0]) ecart("adresse", `Le schéma dit ${p.adresse.split(" ")[0]}, la configuration dit ${r.adresse ?? "aucune"}.`);
    if (p.agregat) {
      const n = numeroDAgregat(schema, p.agregat);
      if (r.groupe !== n) ecart("agrégat", `Le schéma dit Po${n}, la configuration dit ${r.groupe !== undefined ? `Po${r.groupe}` : "aucun"}.`);
    }
    // Les VLAN d'un port d'agrégat sont ceux de l'agrégat, comparés plus haut.
    if (p.config && !p.adresse && !p.agregat) comparerVlan(p.config, r, ecart);
  }
  for (const [cle, r] of lue.interfaces) {
    if (vus.has(cle) || r.mode !== "trunk" || /^port-channel/i.test(r.nom)) continue;
    const sienne = e.interfaces.find((i) => nomCisco(i.nom, i.vitesse).nom.toLowerCase() === cle);
    ecarts.push({
      port: court(nomCisco(r.nom).nom),
      quoi: "trunk",
      detail: sienne ? "Dans la configuration, absent du schéma : aucun câble n'y est branché." : "Dans la configuration, ce port n'est pas sur le schéma.",
      ...(sienne ? { interface: sienne.id } : {}),
    });
  }
  return ecarts;
}

/** Le nom d'un type, pour la liste des équipements à exporter. */
export const typeDe = (e: Equipement) => definition(e.type).nom;
