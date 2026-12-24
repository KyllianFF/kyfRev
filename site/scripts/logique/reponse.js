// La comparaison d'une réponse tapée, portée de src/KyfRev.Domain/Answers/AnswerComparison.cs. Ne comptent pas : les
// majuscules, les accents, les espaces en trop, l'article en tête, la ponctuation autour des mots. « Presque » : une seule
// lettre en trop, en moins ou changée, dans un mot d'au moins cinq lettres, jamais dans un nombre.

const ARTICLES = new Set(["LE", "LA", "LES", "UN", "UNE", "DES"]);
const BORD = /[.,;:!?…«»"“”()[\]{}\u00a0\u202f]/;
const LETTRES_MINIMUM = 5;

function plier(lettre) {
  if ("’‘ʼ`´".includes(lettre)) return "'";
  const haute = lettre.toUpperCase();
  if (haute.length !== 1) return lettre;
  return haute.normalize("NFD")[0] ?? haute;
}

function mots(texte) {
  const liste = [];
  for (const trouve of texte.matchAll(/\S+/g)) {
    let [de, a] = [trouve.index, trouve.index + trouve[0].length];
    while (de < a && BORD.test(texte[de])) de++;
    while (a > de && BORD.test(texte[a - 1])) a--;
    if (a > de) liste.push({ plie: [...texte.slice(de, a)].map(plier).join(""), debut: de, longueur: a - de });
  }
  if (liste.length > 1 && ARTICLES.has(liste[0].plie)) liste.shift();
  else if (liste.length > 0 && /^L'./.test(liste[0].plie)) {
    liste[0] = { plie: liste[0].plie.slice(2), debut: liste[0].debut + 2, longueur: liste[0].longueur - 2 };
  }
  return liste;
}

const sans = (mot, i) => mot.slice(0, i) + mot.slice(i + 1);

/** L'écart d'une seule lettre entre deux mots, et sa place ; rien s'il y en a plus d'une. */
function ecartDeLettre(attendu, tape) {
  let i = 0;
  while (i < attendu.length && i < tape.length && attendu[i] === tape[i]) i++;
  if (tape.length === attendu.length + 1) return sans(tape, i) === attendu ? { genre: "trop", i } : null;
  if (tape.length + 1 === attendu.length) return sans(attendu, i) === tape ? { genre: "moins", i } : null;
  return tape.length === attendu.length && i < attendu.length && attendu.slice(i + 1) === tape.slice(i + 1) ? { genre: "changee", i } : null;
}

function presque(attendu, motAttendu, tape, motTape) {
  const lettres = [...motAttendu.plie].filter((l) => /\p{L}/u.test(l)).length;
  if (lettres < LETTRES_MINIMUM || /\d/.test(motAttendu.plie) || /\d/.test(motTape.plie)) return null;
  const ecart = ecartDeLettre(motAttendu.plie, motTape.plie);
  if (!ecart) return null;
  const ici = motTape.debut + ecart.i;
  const manque = attendu[motAttendu.debut + ecart.i];
  const morceaux = [{ texte: tape.slice(0, ici), marque: null }];
  if (ecart.genre !== "moins") morceaux.push({ texte: tape[ici], marque: "trop" });
  if (ecart.genre !== "trop") morceaux.push({ texte: manque, marque: "manque" });
  morceaux.push({ texte: tape.slice(ecart.genre === "moins" ? ici : ici + 1), marque: null });
  const lettre = { genre: ecart.genre, tapee: ecart.genre === "moins" ? null : tape[ici], attendue: ecart.genre === "trop" ? null : manque };
  return { verdict: "presque", morceaux: morceaux.filter((m) => m.texte), lettre };
}

/** La place du seul mot de `long` absent de `court` ; -1 s'il n'y en a pas un seul. */
function unDePlus(long, court) {
  let i = 0;
  while (i < court.length && long[i].plie === court[i].plie) i++;
  for (let j = i; j < court.length; j++) if (long[j + 1].plie !== court[j].plie) return -1;
  return i;
}

const barrer = (tape, mot) =>
  [
    { texte: tape.slice(0, mot.debut), marque: null },
    { texte: tape.slice(mot.debut, mot.debut + mot.longueur), marque: "trop" },
    { texte: tape.slice(mot.debut + mot.longueur), marque: null },
  ].filter((m) => m.texte);

/** Compare ce qui a été tapé à ce qui était masqué : « identique », « presque » ou « different ». */
export function comparer(attendu, saisie) {
  const tape = saisie.trim();
  const [veut, a] = [mots(attendu), mots(tape)];
  const entier = tape ? [{ texte: tape, marque: null }] : [];
  if (veut.length === a.length) {
    const ecarts = veut.flatMap((mot, i) => (mot.plie === a[i].plie ? [] : [i]));
    if (ecarts.length === 0) {
      const serre = (t) => t.trim().split(/\s+/).join(" ");
      return { verdict: "identique", morceaux: entier, autreForme: serre(tape) !== serre(attendu) };
    }
    if (ecarts.length === 1) {
      const [i] = ecarts;
      return presque(attendu, veut[i], tape, a[i]) ?? { verdict: "different", morceaux: barrer(tape, a[i]) };
    }
  }
  if (a.length === veut.length + 1) {
    const i = unDePlus(a, veut);
    if (i >= 0) return { verdict: "different", morceaux: barrer(tape, a[i]), motEnTrop: true };
  }
  if (veut.length === a.length + 1) {
    const i = unDePlus(veut, a);
    if (i >= 0) return { verdict: "different", morceaux: entier, motManquant: attendu.slice(veut[i].debut, veut[i].debut + veut[i].longueur) };
  }
  return { verdict: "different", morceaux: entier };
}

const ECART = { trop: "une lettre en trop", moins: "une lettre en moins", changee: "une lettre changée" };

/** Ce qui s'écrit sous la fiche, dans les mots de l'application : le libellé, puis la phrase autour de la réponse. */
export function phrase(resultat) {
  if (resultat.verdict === "identique") {
    return { signe: "✓", libelle: "Identique", avant: "«\u00a0", apres: resultat.autreForme ? "\u00a0». Majuscules, accents et espaces ne comptent pas." : "\u00a0»." };
  }
  if (resultat.verdict === "presque") return { signe: "≈", libelle: "Presque", avant: `${ECART[resultat.lettre.genre]}. Tapé : «\u00a0`, apres: "\u00a0»." };
  const suite = resultat.motEnTrop ? " ; un mot en trop" : resultat.motManquant ? ` ; il manque «\u00a0${resultat.motManquant}\u00a0»` : "";
  return { signe: "✗", libelle: "Différent", avant: "tapé «\u00a0", apres: `\u00a0»${suite}.` };
}

/** La même chose pour un lecteur d'écran, sans les marques. */
export function phraseLue(resultat, attendu, tape) {
  if (resultat.verdict === "identique") return `Identique : ${tape.trim()}.`;
  if (resultat.verdict === "different") return `Différent. Tapé : ${tape.trim()}. Attendu : ${attendu}.`;
  const { genre, tapee, attendue } = resultat.lettre;
  const detail = { trop: `Une lettre en trop : ${tapee}`, moins: `Une lettre en moins : ${attendue}`, changee: `Une lettre changée : ${tapee} au lieu de ${attendue}` };
  return `Presque. ${detail[genre]}. Attendu : ${attendu}.`;
}
