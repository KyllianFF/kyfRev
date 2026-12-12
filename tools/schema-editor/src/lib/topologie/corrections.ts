// « Corriger » corrige (rangée 49A) : pour un constat du diagnostic, la valeur proposée de chaque côté, la raison de ce
// choix, et ce qui l'applique. Tout se calcule ici, sans assistant. Depuis la rangée 52A, le bouton du point dit ce
// qu'il fait et le fait (« Passer les 14 en cuivre ») : un Ctrl+Z défait.

import { ipv4, reseauDe } from "./adressage";
import {
  adressesDuPort,
  adressesIpv4,
  adressesNues,
  type GenreConstat,
  ROUTEURS,
  listeDesVlans,
  reseauAttendu,
  separerAdresse,
  supportIncompatible,
  vlansDeLaListe,
  vlansManquantsDuTrunk,
} from "./diagnostic";
import type { ConfigVlan, Equipement, Extremite, Interface, Lien, Schema, Support } from "./modele";
import { equipementDe, interfaceDe, nouvelId, vitesseEnClair } from "./modele";
import { champsDe, configDepuis, configDuBout, ecrireConfigDuBout } from "./vlans";

/** Une valeur à changer : où, ce qu'elle vaut, ce qu'elle vaudrait. */
export type LigneDeCorrection = {
  cle: string;
  /** « R1 · G0/1 ». */
  ou: string;
  avant: string;
  apres: string;
  /** Les valeurs entre lesquelles choisir ; aucune : la valeur proposée est la seule. */
  choix?: string[];
  /** La valeur s'écrit à la main (une adresse). */
  libre?: boolean;
};

export type Correction = {
  lignes: LigneDeCorrection[];
  /** Pourquoi ces valeurs. */
  raison: string;
  /** Ce que dit le bouton : « Passer en cuivre ». */
  geste: string;
  /** Ce qui s'annonce une fois fait : « Support passé en cuivre ». */
  fait: string;
  /** Écrit les valeurs (celles proposées, ou celles choisies par leur clé) ; une valeur illisible laisse la proposée. */
  appliquer: (schema: Schema, valeurs?: Record<string, string>) => void;
};

const nomDuBout = (schema: Schema, bout: Extremite) =>
  `${equipementDe(schema, bout.equipement)?.nom ?? "?"} · ${interfaceDe(schema, bout)?.nom ?? "?"}`;

const texteVlans = (config: ConfigVlan | undefined) => {
  const { nonTague, tagues } = champsDe(config);
  return [nonTague !== undefined ? `non tagué ${nonTague}` : "", tagues ? `tagués ${tagues}` : ""].filter(Boolean).join(", ") || "aucun VLAN";
};

const texteIpv4 = (n: number) => [24, 16, 8, 0].map((d) => Math.floor(n / 2 ** d) % 256).join(".");

function vitesse(schema: Schema, lien: Lien): Correction | null {
  const [a, b] = [interfaceDe(schema, lien.a), interfaceDe(schema, lien.b)];
  if (!a?.vitesse || !b?.vitesse || a.vitesse === b.vitesse) return null;
  const [haute, basse] = [Math.max(a.vitesse, b.vitesse), Math.min(a.vitesse, b.vitesse)];
  const choix = [vitesseEnClair(haute), vitesseEnClair(basse)];
  const ligne = (cle: string, bout: Extremite, i: Interface): LigneDeCorrection => ({
    cle,
    ou: nomDuBout(schema, bout),
    avant: vitesseEnClair(i.vitesse),
    apres: choix[0] as string,
    choix,
  });
  return {
    lignes: [ligne("a", lien.a, a), ligne("b", lien.b, b)],
    raison: "La plus haute des deux vitesses, aux deux bouts. Sur du vrai matériel, on laisse plutôt l'auto-négociation choisir.",
    geste: `Aligner sur ${choix[0]}`,
    fait: "Vitesse alignée aux deux bouts",
    appliquer: (s, valeurs = {}) => {
      const lue = (cle: string) => (valeurs[cle] === choix[1] ? basse : haute);
      const [x, y] = [interfaceDe(s, lien.a), interfaceDe(s, lien.b)];
      if (x) x.vitesse = lue("a");
      if (y) y.vitesse = lue("b");
    },
  };
}

function vlans(schema: Schema, lien: Lien, manquants: number[]): Correction | null {
  const [ca, cb] = [configDuBout(schema, lien.a), configDuBout(schema, lien.b)];
  const [xa, xb] = [champsDe(ca), champsDe(cb)];
  const tagues = listeDesVlans([...vlansDeLaListe(xa.tagues), ...vlansDeLaListe(xb.tagues), ...manquants]);
  const nonTague = xa.nonTague ?? xb.nonTague;
  const voulu = (avant: ConfigVlan | undefined) =>
    configDepuis({ ...(nonTague !== undefined ? { nonTague } : {}), ...(tagues ? { tagues } : {}) }, avant);
  const [va, vb] = [voulu(ca), voulu(cb)];
  if (texteVlans(va) === texteVlans(ca) && texteVlans(vb) === texteVlans(cb)) return null;
  const copie = !ca || !cb;
  return {
    lignes: [
      { cle: "a", ou: nomDuBout(schema, lien.a), avant: texteVlans(ca), apres: texteVlans(va) },
      { cle: "b", ou: nomDuBout(schema, lien.b), avant: texteVlans(cb), apres: texteVlans(vb) },
    ],
    raison:
      manquants.length > 0
        ? "Le VLAN qui sert des deux côtés est ajouté aux VLAN tagués des deux bouts du trunk."
        : copie
          ? "Le bout sans réglage prend ceux de l'autre."
          : "Les deux bouts portent la réunion de leurs VLAN ; le non tagué du premier bout l'emporte. À vérifier.",
    geste: manquants.length > 0 ? `Ajouter ${manquants.length > 1 ? "les VLAN" : "le VLAN"} ${manquants.join(", ")} au trunk` : copie ? "Copier les VLAN de l'autre bout" : "Réunir les VLAN des deux bouts",
    fait: "VLAN accordés aux deux bouts",
    appliquer: (s) => {
      ecrireConfigDuBout(s, lien.a, voulu(configDuBout(s, lien.a)));
      ecrireConfigDuBout(s, lien.b, voulu(configDuBout(s, lien.b)));
    },
  };
}

function masque(schema: Schema, e: Equipement): Correction | null {
  for (const a of adressesIpv4(e)) {
    const attendu = reseauAttendu(schema, e, a);
    const prefixe = Number(attendu?.split("/")[1]);
    if (!attendu || !Number.isInteger(prefixe)) continue;
    const iface = a.interface ? e.interfaces.find((i) => i.id === a.interface) : undefined;
    return {
      lignes: [{ cle: "masque", ou: `${e.nom}${iface ? ` · ${iface.nom}` : ""}`, avant: `${a.adresse}/${a.prefixe}`, apres: `${a.adresse}/${prefixe}` }],
      raison: `Le masque de son réseau, ${attendu} : celui de sa passerelle, sinon celui de ses voisins.`,
      geste: `Passer ${e.nom} en /${prefixe}`,
      fait: `Masque de ${e.nom} passé en /${prefixe}`,
      appliquer: (s) => {
        const cible = equipementDe(s, e.id);
        const entree = cible?.interfaces.find((i) => i.id === a.interface)?.adresses.find((x) => x.adresse.trim() === a.adresse);
        if (entree) entree.prefixe = prefixe;
        else if (cible?.gestion?.adresse) cible.gestion.adresse = `${a.adresse}/${prefixe}`;
      },
    };
  }
  return null;
}

function passerelle(schema: Schema, e: Equipement): Correction | null {
  const premiere = adressesIpv4(e)[0];
  if (!premiere) return null;
  const reseau = reseauDe(premiere.adresse, premiere.prefixe);
  const candidates = schema.equipements
    .filter((x) => x.id !== e.id && ROUTEURS.has(x.type))
    .flatMap((x) => adressesIpv4(x).map((a) => ({ nom: x.nom, adresse: a.adresse })))
    .filter((a) => reseauDe(a.adresse, premiere.prefixe) === reseau);
  if (candidates.length !== 1) return null;
  const { nom, adresse } = candidates[0] as { nom: string; adresse: string };
  return {
    lignes: [{ cle: "passerelle", ou: e.nom, avant: e.passerelle ?? "", apres: adresse, libre: true }],
    raison: `L'adresse de ${nom}, le seul équipement qui route dans ${reseau}.`,
    geste: `Mettre la passerelle ${adresse}`,
    fait: `Passerelle de ${e.nom} : ${adresse}`,
    appliquer: (s, valeurs = {}) => {
      const cible = equipementDe(s, e.id);
      const voulue = (valeurs.passerelle ?? "").trim();
      if (cible) cible.passerelle = ipv4(voulue) !== null ? voulue : adresse;
    },
  };
}

function adresseDouble(schema: Schema, ids: string[]): Correction | null {
  const [premier, second] = [equipementDe(schema, ids[0] ?? ""), equipementDe(schema, ids[1] ?? "")];
  if (!premier || !second) return null;
  const ecrites = (e: Equipement) => [e.gestion?.adresse?.trim() ?? "", ...e.interfaces.flatMap((i) => i.adresses.map((a) => a.adresse.trim()))].filter(Boolean);
  // À l'adresse nue : « 10.0.0.1/24 » en gestion et « 10.0.0.1 » sur un port sont la même.
  const nues = new Set(ecrites(premier).map((a) => separerAdresse(a).adresse));
  const double = ecrites(second).find((a) => nues.has(separerAdresse(a).adresse));
  if (!double) return null;
  const { adresse: nue, prefixe: ecrit } = separerAdresse(double);
  const entree = second.interfaces.flatMap((i) => i.adresses).find((a) => a.adresse.trim() === double);
  const prefixe = ecrit ?? entree?.prefixe;
  const depart = ipv4(nue);
  if (depart === null) return null;
  const prises = adressesPrises(schema);
  const reseau = prefixe === undefined ? null : reseauDe(nue, prefixe);
  let libre: string | null = null;
  for (let n = depart + 1; n < depart + 1024 && libre === null; n++) {
    const candidate = texteIpv4(n);
    if (prises.has(candidate)) continue;
    if (prefixe !== undefined && (reseauDe(candidate, prefixe) !== reseau || reseauDe(texteIpv4(n + 1), prefixe) !== reseau)) break;
    libre = candidate;
  }
  if (libre === null) return null;
  const suffixe = ecrit === undefined ? "" : `/${ecrit}`;
  const proposee = `${libre}${suffixe}`;
  return {
    lignes: [{ cle: "adresse", ou: second.nom, avant: double, apres: proposee, libre: true }],
    raison: `La première adresse libre${reseau ? ` de ${reseau}` : ""} après celle-ci. ${premier.nom} garde la sienne.`,
    geste: `Donner ${libre} à ${second.nom}`,
    fait: `${second.nom} passe en ${libre}`,
    appliquer: (s, valeurs = {}) => {
      const cible = equipementDe(s, second.id);
      if (!cible) return;
      const saisie = (valeurs.adresse ?? "").trim();
      const voulue = ipv4(separerAdresse(saisie).adresse) !== null ? saisie : proposee;
      if (cible.gestion?.adresse?.trim() === double) {
        cible.gestion.adresse = voulue;
        return;
      }
      const ici = cible.interfaces.flatMap((i) => i.adresses).find((a) => a.adresse.trim() === double);
      if (ici) ici.adresse = separerAdresse(voulue).adresse;
    },
  };
}

/** Toutes les adresses déjà prises du schéma, nues : celles des équipements, et les passerelles qu'ils désignent. */
function adressesPrises(schema: Schema): Set<string> {
  const prises = new Set<string>();
  for (const e of schema.equipements) {
    for (const a of adressesNues(e)) prises.add(a);
    const passerelle = separerAdresse(e.passerelle ?? "").adresse;
    if (ipv4(passerelle) !== null) prises.add(passerelle);
  }
  return prises;
}

/** La première adresse libre d'un sous-réseau, hors adresse du réseau et de diffusion ; rien : il est plein. */
export function premiereLibre(schema: Schema, dedans: string, prefixe: number): string | null {
  const reseau = ipv4((reseauDe(dedans, prefixe) ?? "").split("/")[0] ?? "");
  if (reseau === null || prefixe >= 31) return null;
  const prises = adressesPrises(schema);
  const fin = reseau + 2 ** (32 - prefixe) - 1;
  for (let n = reseau + 1; n < fin && n <= reseau + 4096; n++) {
    if (!prises.has(texteIpv4(n))) return texteIpv4(n);
  }
  return null;
}

/** Un lien, deux sous-réseaux (52C) : le bout dont le réseau compte le moins d'adresses rejoint celui de l'autre. */
function sousReseaux(schema: Schema, lien: Lien): Correction | null {
  const bouts = [lien.a, lien.b].map((bout) => ({ bout, adresse: adressesDuPort(interfaceDe(schema, bout))[0] }));
  const [x, y] = bouts;
  if (!x?.adresse || !y?.adresse) return null;
  // Déjà dans le même sous-réseau, à l'un des deux masques : rien à aligner.
  const meme = (p: number) => reseauDe(x.adresse?.adresse ?? "", p) === reseauDe(y.adresse?.adresse ?? "", p);
  if (meme(x.adresse.prefixe) || meme(y.adresse.prefixe)) return null;
  const poids = (a: { adresse: string; prefixe: number }) =>
    schema.equipements.flatMap((e) => adressesIpv4(e)).filter((v) => reseauDe(v.adresse, a.prefixe) === reseauDe(a.adresse, a.prefixe)).length;
  // À égalité, le second bout bouge : le premier est celui d'où le câble a été tiré.
  const [garde, bouge] = poids(x.adresse) >= poids(y.adresse) ? [x, y] : [y, x];
  if (!garde.adresse || !bouge.adresse) return null;
  const prefixe = garde.adresse.prefixe;
  const libre = premiereLibre(schema, garde.adresse.adresse, prefixe);
  const nom = equipementDe(schema, bouge.bout.equipement)?.nom ?? "?";
  if (libre === null) return null;
  const avant = bouge.adresse.adresse;
  return {
    lignes: [{ cle: "adresse", ou: nomDuBout(schema, bouge.bout), avant: `${avant}/${bouge.adresse.prefixe}`, apres: `${libre}/${prefixe}`, libre: true }],
    raison: `La première adresse libre de ${reseauDe(garde.adresse.adresse, prefixe)}, le réseau de l'autre bout, où il y a le plus d'adresses.`,
    geste: `Passer ${nom} en ${libre}`,
    fait: `${nom} passe en ${libre}/${prefixe}`,
    appliquer: (s, valeurs = {}) => {
      const entree = interfaceDe(s, bouge.bout)?.adresses.find((a) => a.adresse.trim() === avant);
      if (!entree) return;
      const saisie = separerAdresse((valeurs.adresse ?? "").trim());
      const lue = ipv4(saisie.adresse) !== null ? saisie : { adresse: libre, prefixe };
      entree.adresse = lue.adresse;
      entree.prefixe = lue.prefixe ?? prefixe;
    },
  };
}

/** Une adresse de réseau ou de diffusion sur une interface (52C) : la première adresse libre du même réseau. */
function adresseReservee(schema: Schema, e: Equipement): Correction | null {
  for (const a of adressesIpv4(e)) {
    if (a.prefixe >= 31) continue;
    const [n, reseau] = [ipv4(a.adresse), ipv4((reseauDe(a.adresse, a.prefixe) ?? "").split("/")[0] ?? "")];
    if (n === null || reseau === null || (n !== reseau && n !== reseau + 2 ** (32 - a.prefixe) - 1)) continue;
    const libre = premiereLibre(schema, a.adresse, a.prefixe);
    if (libre === null) return null;
    const iface = a.interface ? e.interfaces.find((i) => i.id === a.interface) : undefined;
    return {
      lignes: [{ cle: "adresse", ou: `${e.nom}${iface ? ` · ${iface.nom}` : ""}`, avant: `${a.adresse}/${a.prefixe}`, apres: `${libre}/${a.prefixe}`, libre: true }],
      raison: `La première adresse libre de ${reseauDe(a.adresse, a.prefixe)}, passerelles et adresses réservées écartées.`,
      geste: `Donner ${libre} à ${e.nom}`,
      fait: `${e.nom} passe en ${libre}`,
      appliquer: (s, valeurs = {}) => {
        const cible = equipementDe(s, e.id);
        const saisie = separerAdresse((valeurs.adresse ?? "").trim()).adresse;
        const voulue = ipv4(saisie) !== null ? saisie : libre;
        const entree = cible?.interfaces.find((i) => i.id === a.interface)?.adresses.find((x) => x.adresse.trim() === a.adresse);
        if (entree) entree.adresse = voulue;
        else if (cible?.gestion?.adresse) cible.gestion.adresse = `${voulue}/${a.prefixe}`;
      },
    };
  }
  return null;
}

function desactivee(schema: Schema, lien: Lien): Correction | null {
  const bouts = [lien.a, lien.b].filter((b) => interfaceDe(schema, b)?.admin === "desactive");
  if (bouts.length === 0) return null;
  return {
    lignes: bouts.map((b, k) => ({ cle: `i${k}`, ou: nomDuBout(schema, b), avant: "désactivée", apres: "active" })),
    raison: "Un câble y est branché : l'interface sert, elle est réactivée.",
    geste: bouts.length > 1 ? "Réactiver les deux interfaces" : "Réactiver l'interface",
    fait: bouts.length > 1 ? "Interfaces réactivées" : "Interface réactivée",
    appliquer: (s) => {
      for (const b of bouts) {
        const i = interfaceDe(s, b);
        if (i) i.admin = "actif";
      }
    },
  };
}

const NOMS_SUPPORT: Partial<Record<Support, string>> = { cuivre: "cuivre", "fibre-multimode": "fibre multimode" };

function support(schema: Schema, lien: Lien): Correction | null {
  const [a, b] = [interfaceDe(schema, lien.a), interfaceDe(schema, lien.b)];
  if (!a || !b) return null;
  const voulu = (["cuivre", "fibre-multimode"] as Support[]).find((s) => s !== lien.support && !supportIncompatible(s, a) && !supportIncompatible(s, b));
  if (!voulu || (!supportIncompatible(lien.support, a) && !supportIncompatible(lien.support, b))) return null;
  return {
    lignes: [{ cle: "support", ou: lien.nom || `${a.nom} ↔ ${b.nom}`, avant: lien.support.replaceAll("-", " "), apres: NOMS_SUPPORT[voulu] ?? voulu }],
    raison: "Le support qui va sur les deux ports.",
    geste: `Passer en ${NOMS_SUPPORT[voulu] ?? voulu}`,
    fait: `Support passé en ${NOMS_SUPPORT[voulu] ?? voulu}`,
    appliquer: (s) => {
      const cible = s.liens.find((l) => l.id === lien.id);
      if (cible) cible.support = voulu;
    },
  };
}

/**
 * La correction d'un constat, quand elle est sûre et simple. Rien : la vraie valeur ne se devine pas (une adresse MAC en
 * double, une passerelle quand plusieurs équipements routent), et le point ouvre seulement les propriétés.
 */
export function correctionDe(schema: Schema, genre: GenreConstat | undefined, objets: readonly string[]): Correction | null {
  const lien = schema.liens.find((l) => l.id === objets[0]);
  const equipement = equipementDe(schema, objets[0] ?? "");
  switch (genre) {
    case "vitesse":
      return lien ? vitesse(schema, lien) : null;
    case "vlan-differents":
      return lien ? vlans(schema, lien, []) : null;
    case "vlan-trunk":
      return lien ? vlans(schema, lien, vlansManquantsDuTrunk(schema, lien)) : null;
    case "interface-desactivee":
      return lien ? desactivee(schema, lien) : null;
    case "support":
      return lien ? support(schema, lien) : null;
    case "masque":
      return equipement ? masque(schema, equipement) : null;
    case "passerelle":
      return equipement ? passerelle(schema, equipement) : null;
    case "adresse-double":
      return adresseDouble(schema, [...objets]);
    case "sous-reseaux":
      return lien ? sousReseaux(schema, lien) : null;
    case "adresse-reservee":
      return equipement ? adresseReservee(schema, equipement) : null;
    default:
      return null;
  }
}


/** Ce qu'un point de la revue dit de sa correction : un constat, plusieurs du même genre réunis, ou un hôte à déclarer. */
export type PointACorriger = { genre?: GenreConstat; objets: readonly string[]; membres?: readonly (readonly string[])[]; rattacher?: string };

/** Rattache des machines hébergées au seul hyperviseur du schéma : une relation « Hébergement » chacune. */
function rattachement(schema: Schema, hote: string, machines: readonly string[]): Correction | null {
  const h = equipementDe(schema, hote);
  const libres = (s: Schema) => {
    const dejaLa = new Set(s.relations.filter((r) => r.genre === "hebergement").map((r) => r.vers));
    return machines.filter((id) => equipementDe(s, id) && !dejaLa.has(id));
  };
  const seules = libres(schema);
  if (!h || seules.length === 0) return null;
  return {
    lignes: seules.map((id) => ({ cle: id, ou: equipementDe(schema, id)?.nom ?? "?", avant: "aucun hôte", apres: h.nom })),
    raison: `${h.nom} est le seul hyperviseur du schéma : une relation « Hébergement » le dit, et sa panne montrera ce qu'elle emporte.`,
    geste: `${seules.length > 1 ? "Les" : "La"} rattacher à ${h.nom}`,
    fait: `${seules.length > 1 ? `${seules.length} machines rattachées` : "Machine rattachée"} à ${h.nom}`,
    appliquer: (s) => {
      for (const id of libres(s)) s.relations.push({ id: nouvelId("r"), genre: "hebergement", de: hote, vers: id, statut: "actif", proprietes: {}, points: [] });
    },
  };
}

/** Plusieurs constats du même genre, corrigés d'un geste : chacun se recalcule sur le schéma déjà corrigé. */
function ensemble(schema: Schema, genre: GenreConstat | undefined, membres: readonly (readonly string[])[]): Correction | null {
  const unes = membres.flatMap((objets, k) => {
    const c = correctionDe(schema, genre, objets);
    return c ? [{ c, k }] : [];
  });
  const premiere = unes[0]?.c;
  if (!premiere) return null;
  const n = unes.length;
  const vers = premiere.lignes[0]?.apres ?? "";
  return {
    lignes: unes.flatMap(({ c, k }) => c.lignes.map((l) => ({ cle: `${k}:${l.cle}`, ou: l.ou, avant: l.avant, apres: l.apres }))),
    raison: premiere.raison,
    geste: n > 1 ? `Passer les ${n} en ${vers}` : premiere.geste,
    fait: n > 1 ? `${n} liens passés en ${vers}` : premiere.fait,
    appliquer: (s) => {
      for (const objets of membres) correctionDe(s, genre, objets)?.appliquer(s);
    },
  };
}

/** La correction d'un point de la revue, quand elle est sûre : rien, et le point ouvre seulement les propriétés. */
export function correctionDuPoint(schema: Schema, point: PointACorriger): Correction | null {
  if (point.rattacher) return rattachement(schema, point.rattacher, point.objets);
  if (point.membres) return ensemble(schema, point.genre, point.membres);
  return point.genre ? correctionDe(schema, point.genre, point.objets) : null;
}

/** La correction demande-t-elle un choix (deux vitesses possibles, une adresse à relire) ? Alors « Modifier… » l'ouvre. */
export const aChoisir = (c: Correction): boolean => c.lignes.some((l) => l.choix !== undefined || l.libre === true);
