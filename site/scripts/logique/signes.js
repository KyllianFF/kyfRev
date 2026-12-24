// Les gestes du ruban sur le Markdown lui-même : les règles de kyfRev (MarkdownEdits.cs). Chacun reçoit { texte, de, a } et
// rend le suivant ; rien d'autre n'est reformaté.
import { changerCasse, casseSuivante, motAutour } from "./casse.js";

const SIGNES = { souligne: ["<u>", "</u>"], barre: ["~~", "~~"], exposant: ["<sup>", "</sup>"], indice: ["<sub>", "</sub>"], code: ["`", "`"] };
const changer = (texte, de, a, mis, debut, fin = debut) => ({ texte: texte.slice(0, de) + mis + texte.slice(a), de: debut, a: fin });

function sansBords({ texte, de, a }) {
  while (de < a && /\s/.test(texte[de])) de++;
  while (a > de && /\s/.test(texte[a - 1])) a--;
  return [de, a];
}

/** Marque la sélection, ou retire la marque qui l'entoure déjà. */
export function marquer(etat, cle) {
  const { texte } = etat;
  const [de, a] = sansBords(etat);
  const choisi = texte.slice(de, a);
  let [ouvre, ferme] = SIGNES[cle] ?? [];
  let present;
  if (ouvre) present = texte.slice(0, de).endsWith(ouvre) && texte.startsWith(ferme, a);
  else {
    // « **gras** » et « *italique* » partagent leur signe : on compte ceux qui entourent la sélection.
    const autour = Math.min(/\**$/.exec(texte.slice(0, de))[0].length, /^\**/.exec(texte.slice(a))[0].length);
    ouvre = ferme = cle === "gras" ? "**" : "*";
    present = cle === "gras" ? autour >= 2 : autour % 2 === 1;
  }
  if (present) return changer(texte, de - ouvre.length, a + ferme.length, choisi, de - ouvre.length, a - ouvre.length);
  return changer(texte, de, a, ouvre + choisi + ferme, de + ouvre.length, a + ouvre.length);
}

/** Pose une couleur (`color`) ou une taille (`font-size`) ; sans valeur, la retire. */
export function styliser(etat, propriete, valeur) {
  const { texte } = etat;
  const [de, a] = sansBords(etat);
  const choisi = texte.slice(de, a);
  const deja = new RegExp(`<span style="${propriete}:[^">]*">$`).exec(texte.slice(0, de));
  const entoure = deja && texte.startsWith("</span>", a);
  const debut = entoure ? deja.index : de;
  const fin = entoure ? a + 7 : a;
  if (!valeur) return entoure ? changer(texte, debut, fin, choisi, debut, debut + choisi.length) : etat;
  const ouvre = `<span style="${propriete}:${valeur}">`;
  return changer(texte, debut, fin, `${ouvre}${choisi}</span>`, debut + ouvre.length, debut + ouvre.length + choisi.length);
}

/** Les lignes que touche la sélection ; une sélection qui s'arrête en début de ligne n'y entre pas. */
function lignesDe({ texte, de, a }) {
  const fin = texte.indexOf("\n", a > de && texte[a - 1] === "\n" ? a - 1 : a);
  return [de === 0 ? 0 : texte.lastIndexOf("\n", de - 1) + 1, fin < 0 ? texte.length : fin];
}

function recrire(etat, changement) {
  const { texte, de, a } = etat;
  const [debut, fin] = lignesDe(etat);
  const avant = texte.slice(debut, fin).split("\n");
  const apres = avant.map(changement);
  const ecrit = apres.join("\n");
  const borner = (o) => Math.max(debut, Math.min(o, debut + ecrit.length));
  const nouveauDe = a > de && de === debut ? debut : borner(de + apres[0].length - avant[0].length);
  return changer(texte, debut, fin, ecrit, nouveauDe, Math.max(nouveauDe, borner(a + ecrit.length - (fin - debut))));
}

const TITRE = /^ {0,3}#{1,6}(?:[ \t]+|$)/;
const CITATION = /^ {0,3}> ?/;
const POINT = /^(\s*)(?:[-*+]\s+|\d+[.)]\s+)?(?:\[[ xX]\](?:\s+|$))?/;
const SORTES = { puces: /^\s*[-*+]\s(?!\[[ xX]\](?:\s|$))/, taches: /^\s*[-*+]\s\[[ xX]\](?:\s|$)/, numeros: /^\s*\d+[.)]\s/ };
const ecrites = (etat) => etat.texte.slice(...lignesDe(etat)).split("\n").filter((l) => l.trim());

export const styler = (etat, niveau) => recrire(etat, (ligne) => (niveau ? `${"#".repeat(niveau)} ` : "") + ligne.replace(TITRE, ""));

export function citer(etat) {
  const lignes = ecrites(etat);
  const retirer = lignes.length > 0 && lignes.every((l) => CITATION.test(l));
  return recrire(etat, (l) => (retirer ? l.replace(CITATION, "") : l.trim() ? `> ${l}` : ">"));
}

export function lister(etat, sorte) {
  const retirer = ecrites(etat).every((l) => SORTES[sorte].test(l));
  let rang = 0;
  return recrire(etat, (ligne) => {
    // Une ligne vide seule commence la liste ; entre deux autres, elle le reste.
    if (!ligne.trim() && ecrites(etat).length > 0) return ligne;
    const [tout, retrait] = POINT.exec(ligne);
    const suite = ligne.slice(tout.length);
    rang++;
    if (retirer && ecrites(etat).length > 0) return `${retrait}${sorte === "taches" ? "- " : ""}${suite}`;
    return `${retrait}${sorte === "puces" ? "- " : sorte === "taches" ? "- [ ] " : `${rang}. `}${suite}`;
  });
}

const OUVRE = /^<div align="(?:center|right|justify)">[ \t]*$/;

/** Le plus petit passage aligné qui contient ces lignes. */
function passageAutour(texte, debut, fin) {
  const ouverts = [];
  let o = 0;
  let trouve = null;
  for (const ligne of texte.split("\n")) {
    const bout = o + ligne.length;
    if (OUVRE.test(ligne)) ouverts.push([o, bout]);
    else if (ligne.trimEnd() === "</div>" && ouverts.length > 0) {
      const [de, a] = ouverts.pop();
      if (de <= debut && fin <= bout && (!trouve || de > trouve.de)) trouve = { de, a, ferme: o, fin: bout };
    }
    o = bout + 1;
  }
  return trouve;
}

/** Dans un tableau, l'alignement est celui de la colonne : il s'écrit sous l'en-tête. */
function alignerColonne({ texte, de, a }, valeur) {
  const lignes = texte.split("\n");
  const ici = texte.slice(0, de).split("\n").length - 1;
  let haut = ici;
  while (haut > 0 && lignes[haut - 1].trim().startsWith("|")) haut--;
  const separation = lignes[haut + 1];
  if (!lignes[ici].trim().startsWith("|") || !/^\|(?:\s*:?-+:?\s*\|)+\s*$/.test(separation ?? "")) return null;
  const colonne = Math.max(0, lignes[ici].slice(0, de - (texte.lastIndexOf("\n", de - 1) + 1)).split(/(?<!\\)\|/).length - 2);
  const cases = separation.trim().slice(1, -1).split("|");
  if (colonne < cases.length) cases[colonne] = ` ${{ center: ":---:", right: "---:" }[valeur] ?? "---"} `;
  const ecrite = `|${cases.join("|")}|`;
  const ecart = ecrite.length - separation.length;
  lignes[haut + 1] = ecrite;
  const suivre = (o) => (ici > haut + 1 ? o + ecart : o);
  return { texte: lignes.join("\n"), de: suivre(de), a: suivre(a) };
}

/** Aligne les lignes de la sélection dans un passage à elles, isolé par des lignes vides. */
export function aligner(etat, valeur) {
  const { texte, de, a } = etat;
  const tableau = alignerColonne(etat, valeur);
  if (tableau) return tableau;
  const [debut, fin] = lignesDe(etat);
  const ouvre = `<div align="${valeur}">`;
  const passage = passageAutour(texte, debut, fin);
  if (passage && valeur !== "left") {
    const ecart = ouvre.length - (passage.a - passage.de);
    return changer(texte, passage.de, passage.a, ouvre, de + ecart, a + ecart);
  }
  if (passage) {
    const dedans = texte.slice(passage.a, passage.ferme).replace(/^\n+|\n+$/g, "");
    const nouveau = Math.max(passage.de, de - (texte.indexOf(dedans, passage.a) - passage.de));
    return changer(texte, passage.de, passage.fin, dedans, nouveau, nouveau + a - de);
  }
  if (valeur === "left") return etat;
  const avant = debut === 0 || (debut >= 2 && texte[debut - 2] === "\n") ? "" : "\n";
  const apres = fin === texte.length || texte.startsWith("\n\n", fin) ? "" : "\n";
  const tete = `${avant}${ouvre}\n\n`;
  return changer(texte, debut, fin, `${tete}${texte.slice(debut, fin)}\n\n</div>${apres}`, de + tete.length, a + tete.length);
}

export function ecrireCasse(etat, casse) {
  const mot = etat.de === etat.a ? motAutour(etat.texte, etat.de) : etat;
  if (!mot) return etat;
  const choisi = etat.texte.slice(mot.de, mot.a);
  return changer(etat.texte, mot.de, mot.a, changerCasse(choisi, casse ?? casseSuivante(choisi)), etat.de, etat.a);
}

/** Pose un bloc sur ses propres lignes, après celui où est le curseur ; le curseur reprend après lui. */
export function inserer(etat, bloc) {
  const { texte, a } = etat;
  const fin = /\n[ \t]*\n|$/.exec(texte.slice(a)).index + a;
  const avant = texte.slice(0, fin).trimEnd();
  const apres = texte.slice(fin).trimStart();
  const debut = (avant ? `${avant}\n\n` : "") + bloc;
  return { texte: `${debut}\n\n${apres}`, de: debut.length + 2, a: debut.length + 2 };
}

/** Un tableau vide : une ligne d'en-tête, puis les autres. */
export function tableau(lignes, colonnes) {
  const rangee = (texteDe) => `| ${Array.from({ length: colonnes }, (_, i) => texteDe(i)).join(" | ")} |`;
  return [rangee((i) => `Colonne ${i + 1}`), rangee(() => "---"), ...Array(Math.max(1, lignes - 1)).fill(rangee(() => " "))].join("\n");
}
