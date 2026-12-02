// Un exercice dans l'éditeur visuel (rangée 38A) : le bloc « ```exercice type=sous-reseau » de la rangée 33D, lu et réglé
// comme côté application (KyfRev.Domain/Exercises). Le bloc garde sa forme : sa ligne d'ouverture, puis une ligne
// « clé: valeur » par réglage ; un réglage remis à sa valeur conseillée s'efface, et une ligne qu'on ne connaît pas reste.
// Ici, seulement le texte du bloc, sans la page : la carte et l'onglet Exercice s'en servent.

/** Les types livrés, tels qu'ils s'écrivent après `type=`. */
export const TYPES = ["sous-reseau", "vlsm", "binaire", "hexadecimal"] as const;

export type TypeExercice = (typeof TYPES)[number];

/** Ce que demande chaque type, dans une phrase : « Exercice · sous-réseaux IPv4 ». Comme `ExerciseText.KindOf`. */
const NOMS: Record<TypeExercice, string> = {
  "sous-reseau": "sous-réseaux IPv4",
  vlsm: "découpage VLSM",
  binaire: "binaire et décimal",
  hexadecimal: "hexadécimal et décimal",
};

/** Un réglage qui se compte : ses bornes, et sa valeur conseillée, qui ne s'écrit pas. */
type Borne = { min: number; max: number; defaut: [number, number] };

const BORNES = {
  masques: { min: 8, max: 30, defaut: [24, 30] },
  reseau: { min: 16, max: 28, defaut: [24, 24] },
  besoins: { min: 2, max: 5, defaut: [3, 3] },
  bits: { min: 4, max: 16, defaut: [8, 8] },
  chiffres: { min: 1, max: 4, defaut: [2, 2] },
  questions: { min: 1, max: 6, defaut: [3, 3] },
} satisfies Record<string, Borne>;

type Compte = keyof typeof BORNES;

/** Les réglages de chaque type ; changer de type garde ceux qui servent encore. */
const CLES: Record<TypeExercice, readonly string[]> = {
  "sous-reseau": ["masques", "adresses"],
  vlsm: ["reseau", "besoins", "adresses"],
  binaire: ["bits", "questions"],
  hexadecimal: ["chiffres", "questions"],
};

/** Toutes les clés que kyfRev écrit : une autre ligne du bloc n'est jamais touchée. */
const CONNUES = new Set(Object.values(CLES).flat());

/** Le texte sans accent, en minuscules, sans espaces de bord : comme `ExerciseBlock.Plain`. */
export function simple(texte: string): string {
  return texte.trim().normalize("NFD").replace(/\p{Mn}/gu, "").toLowerCase().normalize("NFC");
}

/** Le type écrit après `type=` dans la ligne d'ouverture, tel quel ; vide s'il n'y en a pas. */
export function typeEcrit(info: string): string {
  for (const mot of info.split(/\s+/)) {
    const egal = mot.indexOf("=");
    if (egal > 0 && simple(mot.slice(0, egal)) === "type") return mot.slice(egal + 1).replace(/^["']+|["']+$/g, "");
  }
  return "";
}

/** Le type d'un bloc, comme l'application le lit ; rien s'il manque ou n'est pas connu. */
export function typeDe(info: string): TypeExercice | null {
  switch (simple(typeEcrit(info))) {
    case "sous-reseau":
    case "sous-reseaux":
    case "subnet":
    case "ipv4":
      return "sous-reseau";
    case "vlsm":
      return "vlsm";
    case "binaire":
      return "binaire";
    case "hexadecimal":
    case "hexa":
    case "hex":
      return "hexadecimal";
    default:
      return null;
  }
}

/** Une ligne d'ouverture est celle d'un exercice : son premier mot est `exercice`. */
export const estExercice = (info: string) => simple(info.split(/\s+/)[0] ?? "") === "exercice";

/** La clé d'une ligne « clé: valeur », sans accent ; rien si ce n'en est pas une. */
function cleDe(ligne: string): string | null {
  const deux = ligne.indexOf(":");
  if (deux <= 0) return null;
  const cle = simple(ligne.slice(0, deux));
  return cle.length > 0 && ligne.slice(deux + 1).trim().length > 0 ? cle : null;
}

/** Les réglages écrits, par clé sans accent ; la dernière ligne d'une clé l'emporte, comme côté application. */
function reglages(code: string): Map<string, string> {
  const lus = new Map<string, string>();
  for (const ligne of code.split("\n")) {
    const cle = cleDe(ligne);
    if (cle) lus.set(cle, simple(ligne.slice(ligne.indexOf(":") + 1)));
  }
  return lus;
}

/** « /24 à /30 », « 24-30 », « /26 » : les nombres de la valeur, bornés et remis dans l'ordre. Rien d'écrit : le conseillé. */
function intervalle(lus: Map<string, string>, cle: Compte): [number, number] {
  const { min, max, defaut } = BORNES[cle];
  const nombres = (lus.get(cle) ?? "").match(/\d+/g)?.map(Number) ?? [];
  if (nombres.length === 0) return defaut;
  const borner = (n: number) => Math.min(Math.max(n, min), max);
  const bas = borner(nombres[0] as number);
  const haut = borner(nombres[nombres.length - 1] as number);
  return bas <= haut ? [bas, haut] : [haut, bas];
}

/** Les réglages d'un exercice, valeurs conseillées comprises. */
export type Lecture = {
  type: TypeExercice | null;
  /** Le type tel qu'il est écrit, pour le dire quand il n'est pas connu. */
  typeEcrit: string;
  masques: [number, number];
  reseau: [number, number];
  besoins: number;
  /** Les adresses du monde entier, et non les seules plages privées. */
  toutes: boolean;
  bits: number;
  chiffres: number;
  questions: number;
};

/** Lit un bloc : sa ligne d'ouverture (`exercice type=vlsm`) et son contenu. */
export function lire(info: string, code: string): Lecture {
  const lus = reglages(code);
  return {
    type: typeDe(info),
    typeEcrit: typeEcrit(info),
    masques: intervalle(lus, "masques"),
    reseau: intervalle(lus, "reseau"),
    besoins: intervalle(lus, "besoins")[0],
    toutes: (lus.get("adresses") ?? "").startsWith("tout"),
    bits: intervalle(lus, "bits")[0],
    chiffres: intervalle(lus, "chiffres")[0],
    questions: intervalle(lus, "questions")[0],
  };
}

const prefixe = ([bas, haut]: [number, number]) => (bas === haut ? `/${bas}` : `/${bas} à /${haut}`);
const pluriel = (nombre: number, mot: string) => `${nombre} ${mot}${nombre > 1 ? "s" : ""}`;

/** Le nom du type dans une phrase : « sous-réseaux IPv4 ». */
export const nomDuType = (type: TypeExercice) => NOMS[type];

/** Les réglages en clair, comme sur la carte : « masques /24 à /30 · adresses privées ». Rien pour un type inconnu. */
export function enClair(lecture: Lecture): string[] {
  const adresses = lecture.toutes ? "toutes les adresses" : "adresses privées";
  switch (lecture.type) {
    case "sous-reseau":
      return [`${lecture.masques[0] === lecture.masques[1] ? "masque" : "masques"} ${prefixe(lecture.masques)}`, adresses];
    case "vlsm":
      return [`réseau ${prefixe(lecture.reseau)}`, pluriel(lecture.besoins, "besoin"), adresses];
    case "binaire":
      return [pluriel(lecture.bits, "bit"), pluriel(lecture.questions, "question")];
    case "hexadecimal":
      return [pluriel(lecture.chiffres, "chiffre"), pluriel(lecture.questions, "question")];
    default:
      return [];
  }
}

/** Ce que dit le lecteur d'écran : « Exercice, sous-réseaux IPv4, masques /24 à /30, adresses privées. Entrée pour le régler. » */
export function aDire(lecture: Lecture): string {
  if (!lecture.type) return `Exercice, ${inconnu(lecture.typeEcrit)} Entrée pour le régler.`;
  return `Exercice, ${[nomDuType(lecture.type), ...enClair(lecture)].join(", ")}. Entrée pour le régler.`;
}

/** Un type inconnu : ce que dit la carte. Comme `ExerciseText.UnknownOf`. */
export function inconnu(type: string): string {
  const types = TYPES.join(", ");
  return type.length === 0
    ? `Bloc d'exercice sans type : écrivez « type= » suivi de ${types}.`
    : `Type d'exercice « ${type} » inconnu : ${types}.`;
}

/** La ligne écrite d'un réglage ; rien s'il revient à sa valeur conseillée, qui ne s'écrit pas. */
function ligneDe(cle: string, lecture: Lecture): string | null {
  switch (cle) {
    case "masques":
    case "reseau": {
      const valeur = lecture[cle];
      const defaut = BORNES[cle].defaut;
      return valeur[0] === defaut[0] && valeur[1] === defaut[1] ? null : `${cle}: ${prefixe(valeur)}`;
    }
    case "adresses":
      return lecture.toutes ? "adresses: toutes" : null;
    case "besoins":
    case "bits":
    case "chiffres":
    case "questions":
      return lecture[cle] === BORNES[cle].defaut[0] ? null : `${cle}: ${lecture[cle]}`;
    default:
      return null;
  }
}

/** Réécrit une clé dans le contenu : à la place de sa première ligne, les autres retirées ; à la fin si elle n'y était pas. */
function remplacer(code: string, cle: string, ligne: string | null): string {
  const lignes = code === "" ? [] : code.split("\n");
  const sortie: string[] = [];
  let posee = false;
  for (const actuelle of lignes) {
    if (cleDe(actuelle) !== cle) sortie.push(actuelle);
    else if (!posee && ligne !== null) {
      // Déjà écrite ainsi (à la casse, aux accents et aux espaces près) : elle ne bouge pas, à l'octet près.
      const valeur = (texte: string) => simple(texte.slice(texte.indexOf(":") + 1));
      sortie.push(valeur(actuelle) === valeur(ligne) ? actuelle : ligne);
      posee = true;
    }
  }
  if (!posee && ligne !== null) sortie.push(ligne);
  return sortie.join("\n");
}

/** Un nombre écrit par l'onglet, borné ; rien s'il ne se lit pas. */
function nombre(valeur: string | null, cle: Compte): number | null {
  const lu = Number.parseInt((valeur ?? "").replace(/^\//, ""), 10);
  if (!Number.isFinite(lu)) return null;
  return Math.min(Math.max(lu, BORNES[cle].min), BORNES[cle].max);
}

/** Un bloc d'exercice : sa ligne d'ouverture et son contenu. */
export type Bloc = { info: string; code: string };

/**
 * Applique un réglage de l'onglet Exercice : `type` (un des `TYPES`), `masques-de` et `masques-a` (une borne ; l'autre
 * suit si elles se croisent), `reseau`, `besoins`, `bits`, `chiffres`, `questions` (un nombre), `adresses`
 * (`privees` ou `toutes`). Rend le bloc réécrit, ou rien si la demande n'est pas comprise ou ne sert pas à ce type.
 */
export function regler(bloc: Bloc, changement: string, valeur: string | null): Bloc | null {
  if (changement === "type") return changerType(bloc, valeur);
  const lecture = lire(bloc.info, bloc.code);
  if (!lecture.type) return null;
  let cle: string;
  switch (changement) {
    case "masques-de":
    case "masques-a": {
      const borne = nombre(valeur, "masques");
      if (borne === null) return null;
      const [bas, haut] = lecture.masques;
      lecture.masques = changement === "masques-de" ? [borne, Math.max(borne, haut)] : [Math.min(bas, borne), borne];
      cle = "masques";
      break;
    }
    case "reseau": {
      const borne = nombre(valeur, "reseau");
      if (borne === null) return null;
      lecture.reseau = [borne, borne];
      cle = "reseau";
      break;
    }
    case "besoins":
    case "bits":
    case "chiffres":
    case "questions": {
      const compte = nombre(valeur, changement);
      if (compte === null) return null;
      lecture[changement] = compte;
      cle = changement;
      break;
    }
    case "adresses":
      if (valeur !== "privees" && valeur !== "toutes") return null;
      lecture.toutes = valeur === "toutes";
      cle = "adresses";
      break;
    default:
      return null;
  }
  if (!CLES[lecture.type].includes(cle)) return null;
  return { info: bloc.info, code: remplacer(bloc.code, cle, ligneDe(cle, lecture)) };
}

/** Un autre type : la ligne d'ouverture le dit, et les réglages qui ne servent plus s'en vont ; les autres lignes restent. */
function changerType(bloc: Bloc, valeur: string | null): Bloc | null {
  const type = TYPES.find((nom) => nom === valeur);
  if (!type) return null;
  const mots = bloc.info.split(" ");
  const ici = mots.findIndex((mot) => {
    const egal = mot.indexOf("=");
    return egal > 0 && simple(mot.slice(0, egal)) === "type";
  });
  if (ici >= 0) mots[ici] = `type=${type}`;
  else mots.splice(1, 0, `type=${type}`);
  const gardees = (bloc.code === "" ? [] : bloc.code.split("\n")).filter((ligne) => {
    const cle = cleDe(ligne);
    return cle === null || !CONNUES.has(cle) || CLES[type].includes(cle);
  });
  return { info: mots.join(" "), code: gardees.join("\n") };
}

/** Le bloc d'un exercice neuf : sa seule ligne d'ouverture, sans réglage. */
export const blocNeuf = (type: TypeExercice): Bloc => ({ info: `exercice type=${type}`, code: "" });

// --- L'exemple de la carte -----------------------------------------------------

/** Un morceau d'énoncé : du texte, ou une valeur, en gras. */
export type Morceau = { texte: string; valeur?: boolean };

/** Un exemple d'énoncé : ce qu'il donne, et les champs à remplir, comme en lecture. */
export type Exemple = { enonce: Morceau[]; champs: string[] };

/** Un tirage reproductible : le même exemple pour la même graine (mulberry32). */
function tirage(graine: number): (bas: number, haut: number) => number {
  let etat = graine >>> 0;
  return (bas, haut) => {
    etat = (etat + 0x6d2b79f5) >>> 0;
    let t = etat;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    const hasard = ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    return bas + Math.floor(hasard * (haut - bas + 1));
  };
}

/** Une graine tirée du texte d'un bloc : deux exercices différents ne montrent pas le même exemple. */
export function graineDe(texte: string): number {
  let graine = 2166136261;
  for (let i = 0; i < texte.length; i++) graine = Math.imul(graine ^ texte.charCodeAt(i), 16777619);
  return graine >>> 0;
}

const adresse = (valeur: number) => [24, 16, 8, 0].map((decalage) => (valeur >>> decalage) & 255).join(".");
const masque = (prefixe: number) => (prefixe === 0 ? 0 : (0xffffffff << (32 - prefixe)) >>> 0);

/** Les plages privées (RFC 1918) : leur début et leur préfixe. */
const PRIVEES: [number, number][] = [
  [0x0a000000, 8],
  [0xac100000, 12],
  [0xc0a80000, 16],
];

/** Le début d'un réseau de ce préfixe : dans une plage privée qui le tient, ou n'importe où hors de 0, 127 et 224 et plus. */
function reseauAuHasard(hasard: (bas: number, haut: number) => number, prefixe: number, toutes: boolean): number {
  if (toutes) {
    const premier = hasard(1, 222);
    return ((((premier === 127 ? 128 : premier) << 24) | hasard(0, 0xffffff)) & masque(prefixe)) >>> 0;
  }
  const possibles = PRIVEES.filter(([, longueur]) => longueur <= prefixe);
  const [debut, longueur] = possibles[hasard(0, possibles.length - 1)] as [number, number];
  return ((debut | (hasard(0, 0x7fffffff) & ~masque(longueur))) & masque(prefixe)) >>> 0;
}

/** Des besoins d'hôtes qui tiennent dans le réseau, tous différents, chacun plus que la moitié de son sous-réseau. */
function besoins(hasard: (bas: number, haut: number) => number, espace: number, voulus: number): number[] {
  let reste = 2 ** espace;
  const hotes: number[] = [];
  for (let rang = 0; rang < voulus; rang++) {
    const reserve = 4 * (voulus - rang - 1);
    const plusGrand = Math.min(espace - 1, Math.floor(Math.log2(Math.max(1, reste - reserve))));
    if (plusGrand < 2) break;
    const bits = hasard(2, plusGrand);
    const libres: number[] = [];
    for (let compte = 2 ** (bits - 1) - 1; compte <= 2 ** bits - 2; compte++) if (!hotes.includes(compte)) libres.push(compte);
    if (libres.length === 0) continue;
    hotes.push(libres[hasard(0, libres.length - 1)] as number);
    reste -= 2 ** bits;
  }
  return hotes.length >= 2 ? hotes : [2 ** (espace - 1) - 2, 2 ** (espace - 2) - 2];
}

const liste = (mots: Morceau[]): Morceau[] =>
  mots.flatMap((mot, rang) => (rang === 0 ? [mot] : [{ texte: rang === mots.length - 1 ? " et " : ", " }, mot]));

/** « 1011 0110 » sur ses bits (par quatre au-delà de 8), ou « 0x2F ». */
function ecrit(hexa: boolean, largeur: number, valeur: number): string {
  if (hexa) return `0x${valeur.toString(16).toUpperCase().padStart(largeur, "0")}`;
  const bits = valeur.toString(2).padStart(largeur, "0");
  if (largeur <= 8) return bits;
  const groupes: string[] = [];
  for (let fin = bits.length; fin > 0; fin -= 4) groupes.unshift(bits.slice(Math.max(0, fin - 4), fin));
  return groupes.join(" ");
}

/** Un exemple d'énoncé pour ces réglages ; rien pour un type inconnu. La même graine donne le même exemple. */
export function exemple(lecture: Lecture, graine: number): Exemple | null {
  const hasard = tirage(graine);
  switch (lecture.type) {
    case "sous-reseau": {
      const prefixe = hasard(lecture.masques[0], lecture.masques[1]);
      const reseau = reseauAuHasard(hasard, prefixe, lecture.toutes);
      const poste = (reseau + hasard(1, Math.min(2 ** (32 - prefixe) - 2, 0x7fffffff))) >>> 0;
      return {
        enonce: [
          { texte: "Exemple : " },
          { texte: `${adresse(poste)}/${prefixe}`, valeur: true },
          { texte: ". Donnez le réseau, la diffusion, la première adresse et le nombre d'hôtes." },
        ],
        champs: ["Réseau", "Diffusion", "Première adresse", "Nombre d'hôtes"],
      };
    }
    case "vlsm": {
      const prefixe = hasard(lecture.reseau[0], lecture.reseau[1]);
      const reseau = reseauAuHasard(hasard, prefixe, lecture.toutes);
      const demandes = besoins(hasard, 32 - prefixe, lecture.besoins);
      return {
        enonce: [
          { texte: "Exemple : découpez " },
          { texte: `${adresse(reseau)}/${prefixe}`, valeur: true },
          { texte: " pour " },
          ...liste(demandes.map((compte) => ({ texte: String(compte), valeur: true }))),
          { texte: " hôtes, du plus grand au plus petit." },
        ],
        champs: [...demandes].sort((a, b) => b - a).map((compte) => `Pour ${compte} hôtes`),
      };
    }
    case "binaire":
    case "hexadecimal": {
      const hexa = lecture.type === "hexadecimal";
      const largeur = hexa ? lecture.chiffres : lecture.bits;
      const bas = hexa ? (largeur === 1 ? 2 : 2 ** (4 * (largeur - 1))) : 2 ** (largeur - 2);
      const haut = 2 ** (hexa ? 4 * largeur : largeur) - 1;
      const valeurs: number[] = [];
      while (valeurs.length < lecture.questions && valeurs.length < haut - bas + 1) {
        const valeur = hasard(bas, haut);
        if (!valeurs.includes(valeur)) valeurs.push(valeur);
      }
      const base = hexa ? "hexadécimal" : "binaire";
      return {
        enonce: [{ texte: `Exemple : convertissez chaque nombre, du décimal ${hexa ? "à l'hexadécimal" : "au binaire"}, ou l'inverse.` }],
        champs: valeurs.map((valeur) => (hasard(0, 1) === 1 ? `${valeur} en ${base}` : `${ecrit(hexa, largeur, valeur)} en décimal`)),
      };
    }
    default:
      return null;
  }
}
