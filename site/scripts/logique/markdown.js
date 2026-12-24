// Le Markdown de la simulation « Écrire » : la même écriture que l'éditeur de kyfRev (tools/visual-editor/src/markdown.ts).
// Rend des données, jamais du HTML : la page en fait des éléments un à un, et rien de ce qui est tapé n'est interprété.
//
// Une fiche est une suite d'unités :
//   { genre: "texte" | "titre" (niveau) | "puce" (faite, pour une tâche) | "numero" (depart), morceaux }
//   { genre: "tableau", colonnes: [alignement], lignes: [[morceaux]] }, { genre: "ligne" }, { genre: "brut", texte }
// avec, au besoin, `align` (center, right, justify) et `cite` (dans une citation). `src` est l'écriture d'origine : une unité
// que personne n'a touchée se réécrit telle quelle. Ce que la simulation ne sait pas présenter reste en Markdown (« brut »).

/** Les marques, de la plus extérieure à la plus intérieure quand elles couvrent le même texte. */
export const MARQUES = ["lien", "couleur", "taille", "gras", "italique", "souligne", "barre", "exposant", "indice", "code"];
const CLES = [...MARQUES, "dur"];

export const memesMarques = (a, b) => CLES.every((cle) => (a[cle] || undefined) === (b[cle] || undefined));

/** Les morceaux voisins de mêmes marques n'en font qu'un ; les vides s'en vont. */
export function reunir(morceaux) {
  const unis = [];
  for (const morceau of morceaux) {
    if (!morceau.texte) continue;
    const avant = unis.at(-1);
    if (avant && memesMarques(avant, morceau)) unis[unis.length - 1] = { ...avant, texte: avant.texte + morceau.texte };
    else unis.push(morceau);
  }
  return unis;
}

export const texteDe = (morceaux) => morceaux.map((m) => m.texte).join("");
export const estPoint = (unite) => unite?.genre === "puce" || unite?.genre === "numero";

// --- Lire --------------------------------------------------------------------

/** Ce que la simulation ne présente pas : le bloc reste en Markdown. */
class NonPresente extends Error {}

const SPAN = /^<span style="(?:(color):(#[0-9a-fA-F]{6})|(font-size):((?:0\.[5-9][0-9]?|[12](?:\.[0-9]{1,2})?|3(?:\.0{1,2})?)em))">/;
const BALISE = /^<(\/?)(u|sup|sub)>/;
const NOMS = { u: "souligne", sup: "exposant", sub: "indice" };
const LIEN = /^\[((?:\\.|`[^`]*`|[^[\]\\`])+)\]\((<[^<>\n]*>|[^\s()<>]+)((?:\s+"(?:\\.|[^"\\])*")?)\)/;
const PONCTUATION = /[\p{P}\p{S}]/u;

/** Où un signe peut ouvrir et fermer, comme le dit CommonMark. */
function bords(signe, avant, apres) {
  const blancAvant = avant === "" || /\s/.test(avant);
  const blancApres = apres === "" || /\s/.test(apres);
  const signeAvant = PONCTUATION.test(avant);
  const signeApres = PONCTUATION.test(apres);
  const gauche = !blancApres && (!signeApres || blancAvant || signeAvant);
  const droite = !blancAvant && (!signeAvant || blancApres || signeApres);
  if (signe !== "_") return { ouvre: gauche, ferme: droite };
  return { ouvre: gauche && (!droite || signeAvant), ferme: droite && (!gauche || signeApres) };
}

/** Un texte en morceaux : [{ texte, gras, italique, couleur… }]. Un signe sans son pareil reste écrit tel quel. */
export function lireLigne(texte) {
  if (/!\[|\[\^|\^\[|<(?:https?:|mailto:|!--)/.test(texte) || /(?<!\\)\$(?=\S)[^$]*[^\s$\\]\$(?!\d)/.test(texte)) throw new NonPresente();
  const pieces = [];
  const ouvertes = { u: [], sup: [], sub: [], span: [] };
  const ecrire = (t, marques = {}) => pieces.push({ texte: t, marques });
  const poser = (de, a, cle, valeur, garder = false) => {
    for (let i = de; i < a; i++) if (!garder || pieces[i].marques[cle] === undefined) pieces[i].marques[cle] = valeur;
  };
  let i = 0;
  while (i < texte.length) {
    const c = texte[i];
    const reste = texte.slice(i);
    if (c === "\\" && texte[i + 1] === "\n") {
      ecrire("\n", { dur: true });
      i += 2;
    } else if (c === "\\" && /[!-/:-@[-`{-~]/.test(texte[i + 1] ?? "")) {
      ecrire(texte[i + 1]);
      i += 2;
    } else if (c === "`") {
      const [barriere] = /^`+/.exec(reste);
      const fin = new RegExp(`(?<!\`)${barriere}(?!\`)`).exec(reste.slice(barriere.length));
      if (fin) {
        const dedans = reste.slice(barriere.length, barriere.length + fin.index).replaceAll("\n", " ");
        ecrire(/^ .* $/.test(dedans) && dedans.trim() ? dedans.slice(1, -1) : dedans, { code: true });
        i += barriere.length * 2 + fin.index;
      } else {
        ecrire(barriere);
        i += barriere.length;
      }
    } else if (c === "*" || c === "_" || (c === "~" && texte[i + 1] === "~")) {
      const n = /^(\*+|_+|~+)/.exec(reste)[0].length;
      if (c === "~" && n !== 2) ecrire(reste.slice(0, n));
      else pieces.push({ signe: c, n, total: n, ...bords(c, texte[i - 1] ?? "", texte[i + n] ?? ""), marques: {} });
      i += n;
    } else if (c === "<") {
      const span = SPAN.exec(reste);
      const balise = BALISE.exec(reste);
      const nom = span || reste.startsWith("</span>") ? "span" : balise?.[2];
      const ferme = nom === "span" ? !span : balise?.[1] === "/";
      const tout = nom === "span" ? (span?.[0] ?? "</span>") : (balise?.[0] ?? "<");
      const debut = ferme && nom ? ouvertes[nom].pop() : undefined;
      if (debut !== undefined) {
        const { cle, valeur } = pieces[debut];
        pieces[debut].texte = "";
        poser(debut + 1, pieces.length, cle, valeur, true);
      } else {
        if (nom && !ferme) ouvertes[nom].push(pieces.length);
        const cle = nom === "span" ? (span?.[1] ? "couleur" : "taille") : NOMS[nom];
        pieces.push({ texte: tout, marques: {}, cle, valeur: nom === "span" ? (span?.[2] ?? span?.[4]) : true });
      }
      i += tout.length;
    } else if (c === "[" && LIEN.test(reste)) {
      const [tout, dedans, adresse, titre] = LIEN.exec(reste);
      for (const m of lireLigne(dedans)) {
        const { texte: t, ...marques } = m;
        ecrire(t, { ...marques, lien: adresse + titre });
      }
      i += tout.length;
    } else {
      const fin = /^(?: {2,}(?=\n)|[^\\`*_~<[ ]+|.)/s.exec(reste)[0];
      if (/^ {2,}$/.test(fin)) {
        ecrire("\n", { dur: true });
        i += fin.length + 1;
      } else {
        ecrire(fin);
        i += fin.length;
      }
    }
  }
  // Les étoiles et les tildes vont par paires, de la plus proche à la plus lointaine.
  for (let f = 0; f < pieces.length; f++) {
    const fermant = pieces[f];
    while (fermant.signe && fermant.ferme && fermant.n > 0) {
      let o = f - 1;
      for (; o >= 0; o--) {
        const p = pieces[o];
        if (p.signe !== fermant.signe || !p.ouvre || p.n === 0) continue;
        const trois = (p.ferme || fermant.ouvre) && (p.total + fermant.total) % 3 === 0 && (p.total % 3 !== 0 || fermant.total % 3 !== 0);
        if (!trois) break;
      }
      if (o < 0) break;
      const ouvrant = pieces[o];
      const pris = fermant.signe === "~" || (ouvrant.n > 1 && fermant.n > 1) ? 2 : 1;
      poser(o + 1, f, fermant.signe === "~" ? "barre" : pris === 2 ? "gras" : "italique", true);
      for (let k = o + 1; k < f; k++) if (pieces[k].signe) pieces[k].ouvre = pieces[k].ferme = false;
      ouvrant.n -= pris;
      fermant.n -= pris;
    }
  }
  return reunir(pieces.map((p) => ({ texte: p.signe ? p.signe.repeat(p.n) : p.texte, ...p.marques })));
}

const TITRE = /^ {0,3}(#{1,6})(?:[ \t]+(.*?))?(?:[ \t]+#+)?[ \t]*$/;
const LIGNE = /^ {0,3}([-*_])(?:[ \t]*\1){2,}[ \t]*$/;
const POINT = /^( {0,3})([-*+]|(\d{1,9})[.)])(?:([ \t]+)(.*)|[ \t]*)$/;
const BARRIERE = /^ {0,3}(`{3,}|~{3,})(.*)$/;
const OUVRE = /^<div align="(center|right|justify)">[ \t]*$/;
const FERME = /^<\/div>[ \t]*$/;
const SEPARATION = /^ {0,3}\|?[ \t]*:?-+:?[ \t]*(?:\|[ \t]*:?-+:?[ \t]*)*\|?[ \t]*$/;
const vide = (ligne) => ligne === undefined || ligne.trim() === "";

/** Les cases d'une ligne de tableau ; « \| » est un trait dans la case. */
function cases(ligne) {
  const nette = ligne.trim().replace(/^\|/, "").replace(/(?<!\\)\|$/, "");
  return nette.split(/(?<!\\)\|/).map((c) => c.trim().replaceAll("\\|", "|"));
}

const estTableau = (lignes, i) =>
  (lignes[i] ?? "").includes("|") && SEPARATION.test(lignes[i + 1] ?? "") && (lignes[i + 1].includes("|") || lignes[i + 1].includes(":")) && cases(lignes[i]).length === cases(lignes[i + 1]).length;

/** Cette ligne commence un autre bloc : elle ne continue pas le paragraphe du dessus. */
function commence(lignes, i) {
  const ligne = lignes[i];
  const point = POINT.exec(ligne);
  if (point && point[5] && (!point[3] || point[3] === "1")) return true;
  return TITRE.test(ligne) || LIGNE.test(ligne) || BARRIERE.test(ligne) || /^ {0,3}>/.test(ligne) || estTableau(lignes, i);
}

const essayer = (src, fabrique) => {
  try {
    return { ...fabrique(), src };
  } catch (erreur) {
    if (!(erreur instanceof NonPresente)) throw erreur;
    return { genre: "brut", texte: src };
  }
};

const lignesDe = (texte) => texte.replaceAll(/\r\n?/g, "\n").split("\n");
const enTexte = (lignes) => lignes.map((l) => l.replace(/^[ \t]+/, "")).join("\n").replace(/[ \t]+$/, "");

/** Un texte en unités. */
export const lire = (markdown) => blocs(lignesDe(markdown), {});

function blocs(lignes, cadre) {
  const unites = [];
  const ajouter = (...nouvelles) => unites.push(...nouvelles.map((u) => ({ ...u, ...cadre })));
  let i = 0;
  while (i < lignes.length) {
    const ligne = lignes[i];
    const debut = i;
    const jusquAuVide = () => {
      while (!vide(lignes[i])) i++;
      return lignes.slice(debut, i).join("\n");
    };
    const barriere = BARRIERE.exec(ligne);
    const titre = TITRE.exec(ligne);
    if (vide(ligne)) {
      i++;
    } else if (barriere) {
      i++;
      while (i < lignes.length && !(lignes[i].trim().startsWith(barriere[1]) && /^(`+|~+)$/.test(lignes[i].trim()))) i++;
      i = Math.min(i + 1, lignes.length);
      ajouter({ genre: "brut", texte: lignes.slice(debut, i).join("\n") });
    } else if (/^(?: {4}|\t)|^<!--|^ {0,3}(?:\$\$|\[[^\]]+\]:)/.test(ligne)) {
      ajouter({ genre: "brut", texte: jusquAuVide() });
    } else if (OUVRE.test(ligne) && fermeture(lignes, i) > 0) {
      const fin = fermeture(lignes, i);
      if (cadre.align || cadre.cite) ajouter({ genre: "brut", texte: lignes.slice(i, fin + 1).join("\n") });
      else ajouter(...blocs(lignes.slice(i + 1, fin), { align: OUVRE.exec(ligne)[1] }));
      i = fin + 1;
    } else if (/^ {0,3}>/.test(ligne)) {
      while (!vide(lignes[i]) && (/^ {0,3}>/.test(lignes[i]) || !commence(lignes, i))) i++;
      const dedans = lignes.slice(debut, i).map((l) => l.replace(/^ {0,3}> ?/, ""));
      if (cadre.cite || dedans.some((l) => OUVRE.test(l) || /^ {0,3}>/.test(l))) ajouter({ genre: "brut", texte: lignes.slice(debut, i).join("\n") });
      else ajouter(...blocs(dedans, { ...cadre, cite: true }));
    } else if (titre) {
      i++;
      ajouter(essayer(ligne, () => ({ genre: "titre", niveau: titre[1].length, morceaux: lireLigne(titre[2] ?? "") })));
    } else if (LIGNE.test(ligne)) {
      i++;
      ajouter({ genre: "ligne", src: ligne.trim() });
    } else if (POINT.test(ligne)) {
      const [points, fin] = liste(lignes, i);
      ajouter(...points);
      i = fin;
    } else if (estTableau(lignes, i)) {
      while (!vide(lignes[i]) && (i < debut + 2 || !commence(lignes, i))) i++;
      const [tete, separation, ...corps] = lignes.slice(debut, i);
      ajouter(
        essayer(lignes.slice(debut, i).join("\n"), () => {
          const colonnes = cases(separation).map((s) => (/^:-*:$/.test(s) ? "center" : s.endsWith(":") ? "right" : null));
          const rangee = (l) => colonnes.map((_, k) => lireLigne(cases(l)[k] ?? ""));
          return { genre: "tableau", colonnes, lignes: [tete, ...corps].map(rangee) };
        }),
      );
    } else {
      i++;
      let souligne = null;
      while (!vide(lignes[i])) {
        souligne = /^ {0,3}(=+|-+)[ \t]*$/.exec(lignes[i]);
        if (souligne || commence(lignes, i)) break;
        i++;
      }
      const texte = enTexte(lignes.slice(debut, i));
      if (souligne) i++;
      const forme = souligne ? { genre: "titre", niveau: souligne[1][0] === "=" ? 1 : 2 } : { genre: "texte" };
      ajouter(essayer(lignes.slice(debut, i).join("\n"), () => ({ ...forme, morceaux: lireLigne(texte) })));
    }
  }
  return unites;
}

/** La ligne « </div> » qui ferme le passage aligné ouvert ici ; -1 sans elle. */
function fermeture(lignes, debut) {
  let dedans = 0;
  for (let i = debut; i < lignes.length; i++) {
    if (OUVRE.test(lignes[i])) dedans++;
    else if (FERME.test(lignes[i]) && --dedans === 0) return i;
  }
  return -1;
}

/** Les points d'une liste, et où elle finit. Une liste dans une liste reste en Markdown, avec toute la sienne. */
function liste(lignes, debut) {
  const points = [];
  let brute = false;
  let i = debut;
  while (i < lignes.length) {
    const point = POINT.exec(lignes[i]);
    if (!point || LIGNE.test(lignes[i])) break;
    const retrait = point[1].length + point[2].length + Math.min(point[4]?.length ?? 1, 4);
    const de = i++;
    for (;;) {
      if (!vide(lignes[i])) {
        const colle = /^ */.exec(lignes[i])[0].length >= retrait;
        const [net] = [lignes[i].trimStart()];
        if (colle && (POINT.test(net) || BARRIERE.test(net) || TITRE.test(net) || /^>/.test(net))) brute = true;
        else if (!colle && (commence(lignes, i) || POINT.test(lignes[i]))) break;
        i++;
      } else {
        let suite = i;
        while (suite < lignes.length && vide(lignes[suite])) suite++;
        if (suite >= lignes.length || /^ */.exec(lignes[suite])[0].length < retrait) break;
        brute = true;
        i = suite;
      }
    }
    const texte = enTexte([point[5] ?? "", ...lignes.slice(de + 1, i)]);
    const tache = /^\[([ xX])\](?: |$)/.exec(texte);
    points.push(
      essayer(lignes.slice(de, i).join("\n"), () => ({
        ...(point[3] ? { genre: "numero", ...(points.length === 0 && point[3] !== "1" ? { depart: Number(point[3]) } : {}) } : { genre: "puce" }),
        ...(tache && !point[3] ? { faite: tache[1] !== " " } : {}),
        morceaux: lireLigne(tache && !point[3] ? texte.slice(tache[0].length) : texte),
      })),
    );
    let suite = i;
    while (suite < lignes.length && vide(lignes[suite])) suite++;
    if (suite < lignes.length && POINT.test(lignes[suite]) && !LIGNE.test(lignes[suite])) i = suite;
    else break;
  }
  if (brute || points.some((p) => p.genre === "brut")) return [[{ genre: "brut", texte: lignes.slice(debut, i).join("\n") }], i];
  return [points, i];
}

// --- Écrire ------------------------------------------------------------------

/** Échappe ce qui serait lu comme une syntaxe dans du texte ordinaire. */
export function echapper(texte, cellule = false) {
  const resultat = texte
    .replace(/[\\`*$[\]]/g, "\\$&")
    .replace(/_/g, (signe, rang, tout) => (/[\p{L}\p{N}]/u.test(tout[rang - 1] ?? "") && /[\p{L}\p{N}]/u.test(tout[rang + 1] ?? "") ? signe : "\\_"))
    .replace(/~(?=~)|(?<=~)~/g, "\\~")
    .replace(/<(?=[A-Za-z/!?])/g, "\\<")
    .replace(/&(?=#?[A-Za-z0-9]+;)/g, "\\&");
  return cellule ? resultat.replaceAll("|", "\\|") : resultat;
}

function codeEnLigne(texte, cellule) {
  const contenu = (cellule ? texte.replaceAll("|", "\\|") : texte).replaceAll("\n", " ");
  const barriere = "`".repeat(Math.max(0, ...[...contenu.matchAll(/`+/g)].map((r) => r[0].length)) + 1);
  const espace = /^`|`$|^ .* $/.test(contenu) && contenu.trim() ? " " : "";
  return `${barriere}${espace}${contenu}${espace}${barriere}`;
}

const DELIMITEURS = {
  lien: (v) => ["[", `](${v})`],
  couleur: (v) => [`<span style="color:${v}">`, "</span>"],
  taille: (v) => [`<span style="font-size:${v}">`, "</span>"],
  gras: () => ["**", "**"],
  italique: () => ["*", "*"],
  souligne: () => ["<u>", "</u>"],
  barre: () => ["~~", "~~"],
  exposant: () => ["<sup>", "</sup>"],
  indice: () => ["<sub>", "</sub>"],
};

/** Des morceaux en Markdown. Les espaces de bord restent hors des signes : « **mot ** » ne serait pas du gras. */
export function ecrireLigne(donnes, { uneLigne = false, cellule = false } = {}) {
  const morceaux = reunir(donnes);
  let sortie = "";
  const ouvertes = [];
  const porte = (m, { cle, valeur }) => (m[cle] || undefined) === valeur;
  const fermerJusqua = (garder) => {
    while (ouvertes.length > garder) {
      const { cle, valeur } = ouvertes.pop();
      const [, corps, espaces] = /^(.*?)(\s*)$/s.exec(sortie);
      sortie = corps + DELIMITEURS[cle](valeur)[1] + espaces;
    }
  };
  const etendue = (marque, depuis) => {
    let fin = depuis;
    while (fin < morceaux.length && porte(morceaux[fin], marque)) fin++;
    return fin - depuis;
  };
  morceaux.forEach((morceau, i) => {
    if (morceau.dur) {
      fermerJusqua(0);
      const suite = morceaux.slice(i + 1).some((m) => m.texte.trim());
      if (sortie.trim() && suite) sortie += uneLigne ? " " : "\\\n".repeat(morceau.texte.length);
      return;
    }
    const marques = MARQUES.filter((cle) => cle !== "code" && morceau[cle]).map((cle) => ({ cle, valeur: morceau[cle] }));
    let garder = 0;
    while (garder < ouvertes.length && porte(morceau, ouvertes[garder])) garder++;
    fermerJusqua(garder);
    let texte = uneLigne ? morceau.texte.replaceAll("\n", " ") : morceau.texte;
    const aOuvrir = texte.trim() ? marques.filter((m) => !ouvertes.some((o) => o.cle === m.cle)).sort((a, b) => etendue(b, i) - etendue(a, i)) : [];
    if (aOuvrir.length > 0) {
      const [espaces] = /^\s*/.exec(texte);
      sortie += espaces;
      texte = texte.slice(espaces.length);
    }
    for (const marque of aOuvrir) {
      sortie += DELIMITEURS[marque.cle](marque.valeur)[0];
      ouvertes.push(marque);
    }
    sortie += morceau.code ? codeEnLigne(texte, cellule) : echapper(texte, cellule);
  });
  fermerJusqua(0);
  // Rien, en début de ligne, ne doit y être lu comme un titre, une liste, une citation ; une ligne vide finirait le bloc.
  return sortie
    .split("\n")
    .filter((ligne) => ligne.trim() !== "" && ligne.trim() !== "\\")
    .map((ligne) => {
      const nette = ligne.trim();
      if (/^(#{1,6}|[-+])(\s|$)/.test(nette) || nette.startsWith(">") || /^(=+|-+)$/.test(nette)) return `\\${nette}`;
      return nette.replace(/^(\d{1,9})([.)])(?=\s|$)/, "$1\\$2");
    })
    .join("\n");
}

const SEPARATIONS = { center: ":---:", right: "---:" };

function ecrireUnite(unite, rang) {
  const { genre, src } = unite;
  if (genre === "puce") {
    if (src?.startsWith("- ")) return src;
    const signe = unite.faite === undefined ? "- " : unite.faite ? "- [x] " : "- [ ] ";
    return (signe + ecrireLigne(unite.morceaux).replaceAll("\n", "\n  ")).trimEnd();
  }
  if (genre === "numero") {
    const signe = `${rang}. `;
    return src?.startsWith(signe) ? src : (signe + ecrireLigne(unite.morceaux).replaceAll("\n", `\n${" ".repeat(signe.length)}`)).trimEnd();
  }
  if (genre === "brut") return unite.texte;
  if (src !== undefined) return src;
  if (genre === "ligne") return "---";
  if (genre === "titre") return `${"#".repeat(unite.niveau)} ${ecrireLigne(unite.morceaux, { uneLigne: true }).replace(/(\s)(#+)$/, "$1\\$2")}`.trimEnd();
  if (genre === "tableau") {
    const rangee = (cellules) => `| ${cellules.join(" | ")} |`;
    const [tete, ...corps] = unite.lignes.map((l) => rangee(l.map((c) => ecrireLigne(c, { uneLigne: true, cellule: true }))));
    return [tete, rangee(unite.colonnes.map((a) => SEPARATIONS[a] ?? "---")), ...corps].join("\n");
  }
  return ecrireLigne(unite.morceaux);
}

/** Le rang de chaque point numéroté dans sa liste. */
export function rangs(unites) {
  let rang = 0;
  return unites.map((u, i) => {
    if (u.genre !== "numero") return 0;
    const avant = unites[i - 1];
    rang = memeListe(avant, u) ? rang + 1 : (u.depart ?? 1);
    return rang;
  });
}

export const memeListe = (a, b) => Boolean(a && b) && estPoint(a) && a.genre === b.genre && a.align === b.align && Boolean(a.cite) === Boolean(b.cite);

/** Découpe une suite en groupes de voisins qui ont la même valeur : [{ valeur, unites }]. */
export function grouper(unites, valeurDe) {
  const groupes = [];
  for (const unite of unites) {
    const valeur = valeurDe(unite);
    if (groupes.length > 0 && groupes.at(-1).valeur === valeur) groupes.at(-1).unites.push(unite);
    else groupes.push({ valeur, unites: [unite] });
  }
  return groupes;
}

function ecrireSuite(unites) {
  const numeros = rangs(unites);
  let sortie = "";
  let avant = null;
  unites.forEach((unite, i) => {
    const texte = ecrireUnite(unite, numeros[i]);
    if (!texte.trim()) return;
    sortie += (avant ? (memeListe(avant, unite) && unites[i - 1] === avant ? "\n" : "\n\n") : "") + texte;
    avant = unite;
  });
  return sortie;
}

/** Des unités en Markdown. Un paragraphe resté vide ne s'écrit pas. */
export const ecrire = (unites) =>
  grouper(unites, (u) => u.align)
    .map(({ valeur, unites: alignees }) => {
      const texte = grouper(alignees, (u) => Boolean(u.cite))
        .map(({ valeur: cite, unites: suite }) => {
          const dedans = ecrireSuite(suite);
          return cite && dedans ? dedans.split("\n").map((l) => (l ? `> ${l}` : ">")).join("\n") : dedans;
        })
        .filter(Boolean)
        .join("\n\n");
      return valeur && texte ? `<div align="${valeur}">\n\n${texte}\n\n</div>` : texte;
    })
    .filter(Boolean)
    .join("\n\n");

/** Les étendues en gras d'un texte, sans leurs espaces de bord : [{ de, a, texte }]. */
export function gras(morceaux) {
  const trouves = [];
  let o = 0;
  for (const m of morceaux) {
    if (m.gras && trouves.at(-1)?.a === o) {
      trouves.at(-1).a += m.texte.length;
      trouves.at(-1).texte += m.texte;
    } else if (m.gras) trouves.push({ de: o, a: o + m.texte.length, texte: m.texte });
    o += m.texte.length;
  }
  return trouves
    .map(({ de, a, texte }) => ({ de: de + texte.length - texte.trimStart().length, a: a - (texte.length - texte.trimEnd().length), texte: texte.trim() }))
    .filter((t) => t.texte);
}

/** Les mots en gras, hors des titres : ce sont les trous de la révision. */
export const trous = (unites) =>
  unites
    .flatMap((u) => (u.genre === "tableau" ? u.lignes.flat() : u.genre === "titre" ? [] : [u.morceaux ?? []]))
    .flatMap((morceaux) => gras(morceaux).map((t) => t.texte));
