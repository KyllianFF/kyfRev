// « Corriger » corrige (rangée 49A) : pour un constat du diagnostic, la valeur proposée de chaque côté, la raison de ce
// choix, et ce qui l'applique. Tout se calcule ici, sans assistant ; rien n'est écrit avant « Appliquer ».

import { ipv4, reseauDe } from "./adressage";
import {
  adressesIpv4,
  type GenreConstat,
  listeDesVlans,
  reseauAttendu,
  separerAdresse,
  supportIncompatible,
  vlansDeLaListe,
  vlansManquantsDuTrunk,
} from "./diagnostic";
import type { ConfigVlan, Equipement, Extremite, Interface, Lien, Schema, Support } from "./modele";
import { equipementDe, interfaceDe, vitesseEnClair } from "./modele";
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

/** Les équipements qui routent : une passerelle est l'un d'eux. */
const ROUTEURS = new Set(["routeur", "pare-feu", "cpe", "sd-wan", "switch-coeur", "modem", "passerelle-vpn"]);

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
  const double = ecrites(second).find((a) => ecrites(premier).includes(a));
  if (!double) return null;
  const { adresse: nue, prefixe: ecrit } = separerAdresse(double);
  const entree = second.interfaces.flatMap((i) => i.adresses).find((a) => a.adresse.trim() === double);
  const prefixe = ecrit ?? entree?.prefixe;
  const depart = ipv4(nue);
  if (depart === null) return null;
  const prises = new Set(schema.equipements.flatMap((e) => ecrites(e).map((a) => separerAdresse(a).adresse)));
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

function desactivee(schema: Schema, lien: Lien): Correction | null {
  const bouts = [lien.a, lien.b].filter((b) => interfaceDe(schema, b)?.admin === "desactive");
  if (bouts.length === 0) return null;
  return {
    lignes: bouts.map((b, k) => ({ cle: `i${k}`, ou: nomDuBout(schema, b), avant: "désactivée", apres: "active" })),
    raison: "Un câble y est branché : l'interface sert, elle est réactivée.",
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
    default:
      return null;
  }
}

