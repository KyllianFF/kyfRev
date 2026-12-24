// La méthode des J, telle que kyfRev la calcule (src/KyfRev.Domain/Reviews/Tracking.cs et ReviewSequence.cs).
// Un jour est un entier : le nombre de jours depuis le 1er janvier 1970. Ni heure, ni fuseau, ni heure d'été.

export const SEQUENCE = [0, 1, 3, 7, 14, 30];
export const DERNIERE = SEQUENCE.length - 1;

const MS = 86_400_000;

export const jourDe = (annee, mois, jour) => Math.round(Date.UTC(annee, mois - 1, jour) / MS);
export const aujourdhui = (date = new Date()) => jourDe(date.getFullYear(), date.getMonth() + 1, date.getDate());

/** « 2026-12-24 » (un champ de date) en jour ; rien si la date n'existe pas. */
export function lireIso(texte) {
  const lu = /^(\d{4})-(\d{2})-(\d{2})$/.exec(texte ?? "");
  if (!lu) return null;
  const jour = jourDe(Number(lu[1]), Number(lu[2]), Number(lu[3]));
  return iso(jour) === texte ? jour : null;
}
export const iso = (jour) => new Date(jour * MS).toISOString().slice(0, 10);

const format = (options) => {
  const f = new Intl.DateTimeFormat("fr-FR", { ...options, timeZone: "UTC" });
  return (jour) => f.format(new Date(jour * MS));
};
/** « jeu. 31 déc. », comme dans l'application. */
export const court = format({ weekday: "short", day: "numeric", month: "short" });
/** « jeudi 31 décembre ». */
export const long = format({ weekday: "long", day: "numeric", month: "long" });
export const nomDuMois = format({ month: "long" });
/** Le jour de la semaine, lundi valant 0. */
export const jourDeSemaine = (jour) => (((jour + 3) % 7) + 7) % 7;
export const quantieme = (jour) => new Date(jour * MS).getUTCDate();

export const annee = (jour) => new Date(jour * MS).getUTCFullYear();

/** Une date (« court » ou « long »), avec son année quand ce n'est pas celle en cours. */
export const dater = (forme, jour, enCours = annee(aujourdhui())) => (annee(jour) === enCours ? forme(jour) : `${forme(jour)} ${annee(jour)}`);

const lundi = (jour) => jour - jourDeSemaine(jour);

/**
 * Les semaines du calendrier, du premier jour au dernier. Celles où tombe un jour de `marques` restent entières :
 * { lundi }. Au moins deux semaines de suite sans rien se replient : { de, a, semaines }.
 */
export function semaines(premier, dernier, marques) {
  const pleines = new Set(marques.map(lundi));
  const liste = [];
  for (let jour = lundi(premier); jour <= dernier; jour += 7) {
    const vide = !pleines.has(jour);
    const repli = liste.at(-1);
    if (vide && repli?.vide) Object.assign(repli, { a: jour + 6, semaines: repli.semaines + 1 });
    else liste.push({ vide, de: jour, a: jour + 6, semaines: 1 });
  }
  return liste.flatMap(({ vide, ...suite }) => (vide && suite.semaines > 1 ? [suite] : [{ lundi: suite.de }]));
}

/** « 11 semaines sans révision, de mars à mai » ; l'année quand il en faut une. */
export function direRepli({ de, a, semaines: nombre }, enCours = annee(aujourdhui())) {
  const [debut, fin] = [nomDuMois(de), nomDuMois(a)];
  const [anDebut, anFin] = [annee(de), annee(a)];
  const apres = anFin === enCours && anDebut === enCours ? "" : ` ${anFin}`;
  const depuis = (/^[ao]/.test(debut) ? "d'" : "de ") + debut + (anDebut === anFin ? "" : ` ${anDebut}`);
  return `${nombre} semaines sans révision, ${debut === fin && anDebut === anFin ? `en ${fin}` : `${depuis} à ${fin}`}${apres}`;
}

export const libelle = (etape) => `J${SEQUENCE[etape]}`;

/** Le jour de la création vaut J0 : J1 est attendu le lendemain. */
export const ouvrir = (jour) => ({ debut: jour, etape: 1, echeance: jour + SEQUENCE[1], derniere: jour });

/** Une échéance ne dépasse pas la veille de l'examen, tant que la révision la précède. */
function ramener(echeance, revision, examen) {
  const veille = examen !== null && examen > revision ? examen - 1 : null;
  return veille !== null && veille > revision && echeance > veille ? veille : echeance;
}

/**
 * Valide la révision de l'étape attendue, faite ce jour-là. L'étape suivante est due n jours après cette date, pas après
 * l'échéance. Un oubli fait reculer d'un cran, jamais sous J1. La dernière étape validée archive la fiche.
 */
export function valider(cycle, jour, { oubli = false, examen = null } = {}) {
  if (jour <= cycle.derniere) throw new RangeError("Une seule révision par jour, après la précédente.");
  if (!oubli && cycle.etape >= DERNIERE) return { archivee: true, le: jour };
  const etape = oubli ? Math.max(cycle.etape - 1, 1) : cycle.etape + 1;
  return { ...cycle, etape, derniere: jour, echeance: ramener(jour + SEQUENCE[etape], jour, examen) };
}

/**
 * Les étapes d'une fiche commencée ce jour-là : six, et « Veille » si l'examen tombe assez loin après la dernière. `retards` donne, par étape, le nombre de jours où la révision a été
 * repoussée ; `sansRetard` est la date qui serait tombée si aucune ne l'avait été.
 */
export function etapes(debut, { retards = [], examen = null } = {}) {
  const suivre = (avecRetards) => {
    const dates = [{ prevue: debut, faite: debut, ramenee: false }];
    let cycle = ouvrir(debut);
    while (true) {
      const faite = cycle.echeance + (avecRetards ? (retards[cycle.etape] ?? 0) : 0);
      dates.push({ prevue: cycle.echeance, faite, ramenee: cycle.echeance < cycle.derniere + SEQUENCE[cycle.etape] });
      const suite = valider(cycle, faite, { examen });
      if (suite.archivee) return dates;
      cycle = suite;
    }
  };
  const sansRetard = suivre(false);
  const liste = suivre(true).map((date, etape) => ({
    etape,
    libelle: libelle(etape),
    echeance: date.prevue,
    jour: date.faite,
    retard: date.faite - date.prevue,
    ramenee: date.ramenee,
    sansRetard: sansRetard[etape].faite,
    apresExamen: examen !== null && date.faite >= examen,
  }));
  // J30 validé, la fiche est terminée ; elle revient une dernière fois la veille de l'examen, si ce jour est encore à venir.
  const veille = examen === null ? null : examen - 1;
  if (veille === null || veille <= liste[DERNIERE].jour) return liste;
  return [...liste, { etape: DERNIERE + 1, libelle: "Veille", echeance: veille, jour: veille, retard: 0, ramenee: false, sansRetard: veille, apresExamen: false }];
}
