// Les gestes de la feuille « Écrire » : chacun reçoit { unites, sel } et rend le suivant, sans rien changer sur place.
// Une position est { u, l, k, o } : l'unité, la ligne et la colonne dans un tableau, le rang dans le texte. Une sélection
// est { de, a }, dans l'ordre du texte.
import { changerCasse, casseSuivante, motAutour } from "./casse.js";
import { estPoint, lire, memeListe, MARQUES, reunir, texteDe } from "./markdown.js";

export const TAILLES = [8, 9, 10, 11, 12, 14, 16, 18, 20, 24, 28, 36];
const BASES = { 1: 20, 2: 16, 3: 14 };
/** Un paragraphe vide, neuf à chaque fois : la feuille reconnaît chaque unité à son objet. */
const neuf = () => ({ genre: "texte", morceaux: [] });

// --- Le texte par endroits ---------------------------------------------------

/** Les endroits où l'on écrit, dans l'ordre : un par paragraphe, titre ou point, un par case de tableau. */
export const endroits = (unites) =>
  unites.flatMap((unite, u) => {
    if (unite.genre === "tableau") return unite.lignes.flatMap((ligne, l) => ligne.map((_, k) => ({ u, l, k })));
    return unite.genre === "ligne" ? [] : [{ u }];
  });

export const memeEndroit = (a, b) => a.u === b.u && a.l === b.l && a.k === b.k;

export function contenu(unites, { u, l, k }) {
  const unite = unites[u];
  if (unite?.genre === "tableau") return unite.lignes[l]?.[k] ?? [];
  return unite?.genre === "brut" ? reunir([{ texte: unite.texte }]) : (unite?.morceaux ?? []);
}

export const longueur = (unites, endroit) => texteDe(contenu(unites, endroit)).length;

const remplacer = (unites, u, ...nouvelles) => [...unites.slice(0, u), ...nouvelles, ...unites.slice(u + 1)];
/** Une unité changée : son écriture d'origine ne vaut plus. */
const changee = (unite, valeurs) => {
  const { src: _, ...reste } = { ...unite, ...valeurs };
  return reste;
};

function poser(unites, { u, l, k }, morceaux) {
  const unite = unites[u];
  if (unite.genre === "brut") return remplacer(unites, u, { ...unite, texte: texteDe(morceaux) });
  if (unite.genre !== "tableau") return remplacer(unites, u, changee(unite, { morceaux: reunir(morceaux) }));
  const lignes = unite.lignes.map((ligne, i) => (i === l ? ligne.map((c, j) => (j === k ? reunir(morceaux) : c)) : ligne));
  return remplacer(unites, u, changee(unite, { lignes }));
}

/** Les morceaux entre deux rangs du texte. */
export function trancher(morceaux, de, a = Infinity) {
  let o = 0;
  const pris = [];
  for (const m of morceaux) {
    const texte = m.texte.slice(Math.max(0, de - o), Math.max(0, a - o));
    if (texte) pris.push({ ...m, texte });
    o += m.texte.length;
  }
  return pris;
}

export const curseur = (position) => ({ de: position, a: position });
export const estVide = ({ de, a }) => memeEndroit(de, a) && de.o === a.o;

/** Une fiche garde toujours un paragraphe où écrire, à la fin. */
export function finir(unites) {
  const derniere = unites.at(-1);
  return !derniere || ["tableau", "ligne", "brut"].includes(derniere.genre) ? [...unites, neuf()] : unites;
}

/** Les endroits que touche la sélection, avec leur étendue : [{ endroit, de, a }]. */
export function etendues({ unites, sel }) {
  const tous = endroits(unites);
  const premier = tous.findIndex((e) => memeEndroit(e, sel.de));
  const dernier = tous.findIndex((e) => memeEndroit(e, sel.a));
  return tous.slice(premier, dernier + 1).map((endroit, i, liste) => ({
    endroit,
    de: i === 0 ? sel.de.o : 0,
    a: i === liste.length - 1 ? sel.a.o : longueur(unites, endroit),
  }));
}

export const texteChoisi = (doc) => etendues(doc).map(({ endroit, de, a }) => texteDe(contenu(doc.unites, endroit)).slice(de, a)).join("\n");

// --- L'état du ruban ---------------------------------------------------------

/** Les marques qu'un caractère tapé ici prendrait. */
export function marquesIci({ unites, sel }) {
  const morceaux = contenu(unites, sel.de);
  const [avant] = trancher(morceaux, sel.de.o - 1, sel.de.o);
  const [apres] = trancher(morceaux, sel.de.o, sel.de.o + 1);
  const { texte: _t, dur: _d, lien, ...marques } = (sel.de.o > 0 ? avant : apres) ?? {};
  return lien && avant?.lien === apres?.lien && sel.de.o > 0 ? { ...marques, lien } : marques;
}

const base = (unite) => (unite.genre === "titre" ? (BASES[unite.niveau] ?? 12) : 12);
const enPoints = (unite, taille) => Math.round(base(unite) * (taille ? Number.parseFloat(taille) : 1));
const enEm = (unite, points) => {
  const em = Math.min(3, Math.max(0.5, Math.round((points / base(unite)) * 100) / 100));
  return em === 1 ? undefined : `${em}em`;
};

/** Ce que le ruban allume : les marques, le style, la liste, l'alignement, la taille et la couleur. */
export function etat(doc, attente = null) {
  const { unites, sel } = doc;
  const unite = unites[sel.de.u] ?? neuf();
  let marques = attente ?? marquesIci(doc);
  if (!estVide(sel)) {
    const choisis = etendues(doc).flatMap(({ endroit, de, a }) => trancher(contenu(unites, endroit), de, a)).filter((m) => m.texte.trim());
    marques = Object.fromEntries(MARQUES.map((cle) => [cle, choisis.length > 0 && choisis.every((m) => m[cle] === choisis[0][cle]) ? choisis[0][cle] : undefined]));
  }
  const touchees = unites.slice(sel.de.u, sel.a.u + 1);
  const toutes = (test) => touchees.length > 0 && touchees.every(test);
  return {
    marques,
    genre: unite.genre,
    niveau: unite.genre === "titre" ? unite.niveau : 0,
    puces: toutes((u) => u.genre === "puce" && u.faite === undefined),
    taches: toutes((u) => u.genre === "puce" && u.faite !== undefined),
    numeros: toutes((u) => u.genre === "numero"),
    citation: toutes((u) => Boolean(u.cite)),
    align: unite.genre === "tableau" ? (unite.colonnes[sel.de.k] ?? "left") : (unite.align ?? "left"),
    tableau: unite.genre === "tableau" && sel.de.u === sel.a.u,
    points: enPoints(unite, marques.taille),
    brut: unite.genre === "brut",
  };
}

// --- Les marques -------------------------------------------------------------

function surEtendues(doc, changer) {
  let { unites } = doc;
  for (const { endroit, de, a } of etendues(doc)) {
    if (a <= de || unites[endroit.u].genre === "brut") continue;
    const morceaux = contenu(unites, endroit);
    const pris = changer(trancher(morceaux, de, a), unites[endroit.u]);
    unites = poser(unites, endroit, [...trancher(morceaux, 0, de), ...pris, ...trancher(morceaux, a)]);
  }
  return { ...doc, unites };
}

/** Une marque de plus ou de moins dans un jeu de marques ; exposant et indice s'excluent. */
export function basculer(marques, cle, valeur) {
  const autre = { exposant: "indice", indice: "exposant" }[cle];
  return { ...marques, [cle]: valeur || undefined, ...(autre && valeur ? { [autre]: undefined } : {}) };
}

/** Pose une marque sur la sélection, ou l'enlève si elle y est déjà partout ; `valeur` pour la couleur. */
export function marquer(doc, cle, valeur = !etat(doc).marques[cle]) {
  return surEtendues(doc, (morceaux) => morceaux.map((m) => (m.dur ? m : { ...basculer(m, cle, valeur), texte: m.texte })));
}

/** Donne une taille en points ; `pas` : la suivante (1) ou la précédente (-1) dans la liste. */
export function dimensionner(doc, { points, pas }) {
  return surEtendues(doc, (morceaux, unite) => {
    const voulus = points ?? pasDeTaille(enPoints(unite, morceaux[0]?.taille), pas);
    return morceaux.map((m) => ({ ...m, taille: enEm(unite, voulus) }));
  });
}
export const pasDeTaille = (points, pas) => (pas > 0 ? (TAILLES.find((t) => t > points) ?? points) : (TAILLES.findLast((t) => t < points) ?? points));
export const tailleIci = ({ unites, sel }, points) => enEm(unites[sel.de.u], points);

/** Change la casse de la sélection, ou du mot sous le curseur ; sans `casse`, la suivante (Maj+F3). */
export function ecrireCasse(doc, casse) {
  let { sel } = doc;
  if (estVide(sel)) {
    const mot = motAutour(texteDe(contenu(doc.unites, sel.de)), sel.de.o);
    if (!mot) return doc;
    sel = { de: { ...sel.de, o: mot.de }, a: { ...sel.de, o: mot.a } };
  }
  const texte = texteChoisi({ ...doc, sel });
  const change = changerCasse(texte, casse ?? casseSuivante(texte));
  let o = 0;
  const apres = etendues({ ...doc, sel }).reduce((unites, { endroit, de, a }) => {
    const debut = o;
    o += a - de + 1;
    if (unites[endroit.u].genre === "brut") return unites;
    let rang = 0;
    const morceaux = contenu(unites, endroit).map((m) => {
      const ecrit = [...Array(m.texte.length).keys()].map((i) => (rang + i >= de && rang + i < a ? change[debut + rang + i - de] : m.texte[i])).join("");
      rang += m.texte.length;
      return { ...m, texte: ecrit };
    });
    return poser(unites, endroit, morceaux);
  }, doc.unites);
  return { ...doc, unites: apres };
}

const FORMES = ["couleur", "taille", "gras", "italique", "souligne", "barre", "exposant", "indice", "code"];
/** « Effacer la mise en forme » : les mots restent, leurs marques s'en vont ; un lien, lui, demeure. */
export const nettoyer = (marques) => Object.fromEntries(Object.entries(marques).filter(([cle]) => !FORMES.includes(cle)));
export const effacerForme = (doc) => surEtendues(doc, (morceaux) => morceaux.map(nettoyer));

/** Le lien sous le curseur, ou sous toute la sélection : { endroit, de, a, lien }. */
export function lienIci({ unites, sel }) {
  if (!memeEndroit(sel.de, sel.a)) return null;
  const liens = [];
  let o = 0;
  for (const { lien, texte } of contenu(unites, sel.de)) {
    const dernier = liens.at(-1);
    if (lien && dernier?.lien === lien && dernier.a === o) dernier.a += texte.length;
    else if (lien) liens.push({ endroit: sel.de, de: o, a: o + texte.length, lien });
    o += texte.length;
  }
  return liens.find(({ de, a }) => de <= sel.de.o && sel.a.o <= a) ?? null;
}
export function retirerLien(doc) {
  const la = lienIci(doc);
  if (!la) return doc;
  const { endroit, de, a } = la;
  const { unites } = marquer({ ...doc, sel: { de: { ...endroit, o: de }, a: { ...endroit, o: a } } }, "lien", null);
  return { ...doc, unites };
}

// --- Les paragraphes ---------------------------------------------------------

function surUnites(doc, changer) {
  const unites = doc.unites.map((u, i) => (i < doc.sel.de.u || i > doc.sel.a.u || !u.morceaux ? u : changer(u)));
  return { ...doc, unites };
}
const enGenre = (unite, genre, valeurs = {}) => {
  const { niveau: _n, faite: _f, depart: _d, ...reste } = unite;
  return changee(reste, { genre, ...valeurs });
};

/** Le style : 0 pour le texte normal, 1 à 4 pour un titre. */
export const styler = (doc, niveau) => surUnites(doc, (u) => (niveau ? enGenre(u, "titre", { niveau }) : enGenre(u, "texte")));

/** Une liste (« puces », « numeros », « taches »), ou plus de liste si c'en est déjà une. */
export function lister(doc, sorte) {
  const dejaFait = etat(doc)[sorte];
  // Une tâche redevient un point ordinaire : elle reste dans sa liste.
  if (dejaFait && sorte !== "taches") return surUnites(doc, (u) => enGenre(u, "texte"));
  if (sorte === "numeros") return surUnites(doc, (u) => enGenre(u, "numero"));
  return surUnites(doc, (u) => enGenre(u, "puce", sorte === "taches" && !dejaFait ? { faite: u.faite ?? false } : {}));
}

export const cocher = (doc, u) => ({ ...doc, unites: remplacer(doc.unites, u, changee(doc.unites[u], { faite: !doc.unites[u].faite })) });

export function citer(doc) {
  const dejaFait = etat(doc).citation;
  const unites = doc.unites.map((u, i) => {
    if (i < doc.sel.de.u || i > doc.sel.a.u) return u;
    const { cite: _, ...reste } = u;
    return dejaFait ? reste : { ...reste, cite: true };
  });
  return { ...doc, unites };
}

/** Aligne les blocs de la sélection : une liste, entière ; dans un tableau, les colonnes, qui ne se justifient pas. */
export function aligner(doc, valeur) {
  const { unites, sel } = doc;
  const tableau = unites[sel.de.u];
  if (tableau.genre === "tableau" && sel.de.u === sel.a.u) {
    const [de, a] = [Math.min(sel.de.k, sel.a.k), Math.max(sel.de.k, sel.a.k)];
    const colonnes = tableau.colonnes.map((c, k) => (k < de || k > a ? c : ["center", "right"].includes(valeur) ? valeur : null));
    return { ...doc, unites: remplacer(unites, sel.de.u, changee(tableau, { colonnes })) };
  }
  let [de, a] = [sel.de.u, sel.a.u];
  while (memeListe(unites[de - 1], unites[de])) de--;
  while (memeListe(unites[a], unites[a + 1])) a++;
  const alignees = unites.map((u, i) => {
    if (i < de || i > a) return u;
    const { align: _, ...reste } = u;
    return valeur === "left" ? reste : { ...reste, align: valeur };
  });
  return { ...doc, unites: alignees };
}

// --- Écrire, effacer ---------------------------------------------------------

/** Enlève la sélection. Dans un tableau, les cases se vident, elles ne s'en vont pas. */
export function effacer(doc) {
  const { unites, sel } = doc;
  if (estVide(sel)) return doc;
  const { de, a } = sel;
  if (memeEndroit(de, a)) {
    const morceaux = contenu(unites, de);
    return { unites: poser(unites, de, [...trancher(morceaux, 0, de.o), ...trancher(morceaux, a.o)]), sel: curseur(de) };
  }
  let suite = unites;
  for (const { endroit, de: d, a: f } of etendues(doc)) {
    const morceaux = contenu(suite, endroit);
    suite = poser(suite, endroit, [...trancher(morceaux, 0, d), ...trancher(morceaux, f)]);
  }
  if (de.u === a.u) return { unites: suite, sel: curseur(de) };
  const premiere = suite[de.u];
  const derniere = suite[a.u];
  const milieu = premiere.morceaux && derniere.morceaux ? [changee(premiere, { morceaux: reunir([...premiere.morceaux, ...derniere.morceaux]) })] : [premiere, derniere];
  return { unites: finir([...suite.slice(0, de.u), ...milieu, ...suite.slice(a.u + 1)]), sel: curseur(de) };
}

/** Écrit un texte à la place de la sélection, avec les marques en attente ou celles d'à côté. */
export function ecrireTexte(doc, texte, marques = null) {
  const la = effacer(doc);
  const position = la.sel.de;
  const morceaux = contenu(la.unites, position);
  const mis = { ...(marques ?? marquesIci(estVide(doc.sel) ? doc : { ...doc, sel: curseur({ ...doc.sel.de, o: doc.sel.de.o + 1 }) })), texte };
  const unites = poser(la.unites, position, [...trancher(morceaux, 0, position.o), mis, ...trancher(morceaux, position.o)]);
  return { unites, sel: curseur({ ...position, o: position.o + texte.length }) };
}

export const sautDeLigne = (doc) => (doc.unites[doc.sel.de.u].genre === "brut" ? ecrireTexte(doc, "\n", {}) : ecrireTexte(doc, "\n", { dur: true }));

/** Entrée : un nouveau paragraphe, un nouveau point ; sur un point vide, la liste s'arrête. */
export function couper(doc) {
  const { unites, sel } = effacer(doc);
  const { u, l, k, o } = sel.de;
  const unite = unites[u];
  if (unite.genre === "brut") return ecrireTexte({ unites, sel }, "\n", {});
  if (unite.genre === "tableau") return l + 1 < unite.lignes.length ? { unites, sel: curseur({ u, l: l + 1, k, o: 0 }) } : { unites, sel: curseur({ u: u + 1, o: 0 }) };
  const total = longueur(unites, sel.de);
  if (total === 0 && (estPoint(unite) || unite.cite)) {
    const { cite: _, ...sortie } = unite;
    return { unites: remplacer(unites, u, enGenre(estPoint(unite) ? unite : sortie, "texte")), sel };
  }
  const avant = trancher(unite.morceaux, 0, o);
  const apres = trancher(unite.morceaux, o);
  let premiere = changee(unite, { morceaux: avant });
  let seconde = changee(unite, { morceaux: apres });
  delete seconde.depart;
  if (unite.faite !== undefined) seconde.faite = false;
  if (unite.genre === "titre" && o === total) seconde = enGenre(seconde, "texte");
  else if (unite.genre === "titre" && o === 0) premiere = enGenre(premiere, "texte");
  return { unites: remplacer(unites, u, premiere, seconde), sel: curseur({ u: u + 1, o: 0 }) };
}

/** Retour arrière en début de bloc : le point quitte sa liste, la citation s'ouvre, sinon le bloc rejoint celui du dessus. */
export function joindreAvant(doc) {
  const { unites, sel } = doc;
  const { u } = sel.de;
  const unite = unites[u];
  if (unite.genre === "tableau") return doc;
  if (estPoint(unite)) return { ...doc, unites: remplacer(unites, u, enGenre(unite, "texte")) };
  if (unite.cite) return { ...doc, unites: remplacer(unites, u, (({ cite: _, ...reste }) => reste)(unite)) };
  const avant = unites[u - 1];
  if (!avant) return unite.genre === "titre" ? styler(doc, 0) : doc;
  if (avant.genre === "ligne") return { unites: remplacer(unites, u - 1), sel: curseur({ ...sel.de, u: u - 1 }) };
  const fin = endroits(unites).findLast((e) => e.u < u);
  const la = curseur({ ...fin, o: longueur(unites, fin) });
  if (longueur(unites, sel.de) === 0) return { unites: finir(remplacer(unites, u)), sel: la };
  if (!avant.morceaux || !unite.morceaux) return { ...doc, sel: la };
  if (avant.morceaux.length === 0) return { unites: remplacer(unites, u - 1), sel: curseur({ u: u - 1, o: 0 }) };
  return { unites: [...unites.slice(0, u - 1), changee(avant, { morceaux: reunir([...avant.morceaux, ...unite.morceaux]) }), ...unites.slice(u + 1)], sel: la };
}

/** Suppr en fin de bloc : le suivant le rejoint. */
export function joindreApres(doc) {
  const { unites, sel } = doc;
  const { u } = sel.de;
  const apres = unites[u + 1];
  if (!apres || unites[u].genre === "tableau") return doc;
  if (apres.genre === "ligne") return { unites: finir(remplacer(unites, u + 1)), sel };
  if (unites[u].morceaux?.length === 0) return { unites: remplacer(unites, u), sel: curseur({ ...endroits(unites).find((e) => e.u === u + 1), u, o: 0 }) };
  if (!apres.morceaux || !unites[u].morceaux) return doc;
  return { unites: [...unites.slice(0, u), changee(unites[u], { morceaux: reunir([...unites[u].morceaux, ...apres.morceaux]) }), ...unites.slice(u + 2)], sel };
}

/** Après une espace : « ## », « - », « 1. », « > », « [ ] » ou « --- » en début de paragraphe deviennent leur forme. */
export function regleDeSaisie(doc) {
  const { unites, sel } = doc;
  const { u, o } = sel.de;
  const unite = unites[u];
  if (!unite?.morceaux) return null;
  const debut = texteDe(unite.morceaux).slice(0, o);
  const regle = /^(#{1,4}|[-+*]|1\.|>|\[([ xX]?)\]|---) $/.exec(debut);
  if (!regle || (unite.genre !== "texte" && !(unite.genre === "puce" && regle[1][0] === "["))) return null;
  const sans = { unites: poser(unites, sel.de, trancher(unite.morceaux, o)), sel: curseur({ u, o: 0 }) };
  const [, signe] = regle;
  if (signe[0] === "#") return styler(sans, signe.length);
  if (signe === ">") return unite.cite ? null : citer(sans);
  if (signe === "1.") return lister(sans, "numeros");
  if (signe === "---") return { unites: [...sans.unites.slice(0, u), { genre: "ligne" }, ...sans.unites.slice(u)], sel: curseur({ u: u + 1, o: 0 }) };
  if (signe[0] === "[") return { ...sans, unites: remplacer(sans.unites, u, enGenre(sans.unites[u], "puce", { faite: /x/i.test(signe) })) };
  return lister(sans, "puces");
}

const nettoyerTexte = (texte) => texte.replaceAll(/\r\n?/g, "\n").replaceAll(/\p{Cc}/gu, (c) => (c === "\n" || c === "\t" ? c : ""));

/** « Coller sans mise en forme » : le texte à la lettre, sans rien y lire ; chaque ligne fait un paragraphe. */
export function collerBrut(doc, texte) {
  const { u, l } = doc.sel.de;
  const net = nettoyerTexte(texte);
  if (doc.unites[u].genre === "brut") return ecrireTexte(doc, net, {});
  const lignes = net.split("\n").filter((ligne) => ligne.trim());
  if (l !== undefined) return ecrireTexte(doc, lignes.join(" "), {});
  return lignes.reduce((la, ligne, i) => ecrireTexte(i === 0 ? la : couper(la), ligne, {}), effacer(doc));
}

/** Un texte collé est lu comme du Markdown, comme dans kyfRev : ses mots gardent leur mise en forme. */
export function coller(doc, texte) {
  const la = effacer(doc);
  const { u, l, o } = la.sel.de;
  const unite = la.unites[u];
  const net = nettoyerTexte(texte);
  const collees = lire(net);
  if (l !== undefined || unite.genre === "brut" || collees.length === 0) return ecrireTexte(la, l === undefined ? net : net.trim().replaceAll(/\s+/g, " "));
  const morceaux = contenu(la.unites, la.sel.de);
  if (collees.length === 1 && collees[0].genre === "texte") {
    // Une espace au bord du texte collé compte : elle sépare deux mots.
    const [avant, apres] = [/^ */.exec(net)[0], / *$/.exec(net)[0]];
    const mis = reunir([{ texte: avant }, ...collees[0].morceaux, { texte: net.trim() ? apres : "" }]);
    const unites = poser(la.unites, la.sel.de, [...trancher(morceaux, 0, o), ...mis, ...trancher(morceaux, o)]);
    return { unites, sel: curseur({ u, o: o + texteDe(mis).length }) };
  }
  const avant = o > 0 ? [changee(unite, { morceaux: trancher(morceaux, 0, o) })] : [];
  const reste = trancher(morceaux, o);
  const apres = reste.length > 0 ? [changee(unite, { morceaux: reste })] : [];
  const unites = finir([...la.unites.slice(0, u), ...avant, ...collees, ...apres, ...la.unites.slice(u + 1)]);
  const fin = endroits(unites).findLast((e) => e.u < u + avant.length + collees.length) ?? endroits(unites)[0];
  return { unites, sel: curseur({ ...fin, o: longueur(unites, fin) }) };
}

// --- Les blocs et les tableaux -----------------------------------------------

/** Insère un bloc à la place d'un paragraphe vide, sinon après le bloc où est le curseur. */
function inserer(doc, bloc) {
  const { u } = doc.sel.a;
  const vide = doc.unites[u].morceaux?.length === 0;
  const unites = finir([...doc.unites.slice(0, vide ? u : u + 1), bloc, ...doc.unites.slice(u + 1)]);
  return { unites, rang: vide ? u : u + 1 };
}

export function insererTableau(doc, lignes, colonnes) {
  const rangee = () => Array.from({ length: colonnes }, () => []);
  const { unites, rang } = inserer(doc, { genre: "tableau", colonnes: Array(colonnes).fill(null), lignes: Array.from({ length: Math.max(2, lignes) }, rangee) });
  return { unites, sel: curseur({ u: rang, l: 0, k: 0, o: 0 }) };
}

export function insererLigne(doc) {
  const { unites, rang } = inserer(doc, { genre: "ligne" });
  const suivante = unites[rang + 1];
  const suite = suivante?.genre === "texte" && suivante.morceaux.length === 0 ? unites : [...unites.slice(0, rang + 1), neuf(), ...unites.slice(rang + 1)];
  return { unites: suite, sel: curseur({ u: rang + 1, o: 0 }) };
}

/** Les gestes de l'onglet « Tableau ». La première ligne est l'en-tête : rien ne passe au-dessus d'elle. */
export function changerTableau(doc, geste) {
  const { u, l, k } = doc.sel.de;
  const t = doc.unites[u];
  if (t?.genre !== "tableau") return doc;
  const aller = (tableau, ligne, colonne) => ({ unites: remplacer(doc.unites, u, changee(t, tableau)), sel: curseur({ u, l: ligne, k: colonne, o: 0 }) });
  const glisser = (liste, rang, valeur) => [...liste.slice(0, rang), valeur, ...liste.slice(rang)];
  const oter = (liste, rang) => liste.filter((_, i) => i !== rang);
  const neuve = t.colonnes.map(() => []);
  if (geste === "ligne-avant" || geste === "ligne-apres") {
    const rang = geste === "ligne-avant" ? l : l + 1;
    return aller({ lignes: glisser(t.lignes, rang, neuve) }, rang, k);
  }
  if (geste === "colonne-avant" || geste === "colonne-apres") {
    const rang = geste === "colonne-avant" ? k : k + 1;
    return aller({ colonnes: glisser(t.colonnes, rang, null), lignes: t.lignes.map((ligne) => glisser(ligne, rang, [])) }, l, rang);
  }
  if (geste === "ligne-moins" && t.lignes.length > 1) return aller({ lignes: oter(t.lignes, l) }, Math.min(l, t.lignes.length - 2), k);
  if (geste === "colonne-moins" && t.colonnes.length > 1) return aller({ colonnes: oter(t.colonnes, k), lignes: t.lignes.map((ligne) => oter(ligne, k)) }, l, Math.min(k, t.colonnes.length - 2));
  return retirerBloc(doc);
}

/** Retire un bloc entier, celui du curseur. */
export function retirerBloc(doc) {
  const { u } = doc.sel.de;
  const reste = remplacer(doc.unites, u);
  if (reste[u]?.morceaux) return { unites: reste, sel: curseur({ u, o: 0 }) };
  return { unites: remplacer(doc.unites, u, neuf()), sel: curseur({ u, o: 0 }) };
}

/** Tab : la case suivante (1) ou précédente (-1) ; rien au bout du tableau. */
export function caseVoisine({ unites, sel }, sens) {
  const cases = endroits(unites).filter((e) => e.u === sel.de.u);
  const voisine = cases[cases.findIndex((e) => memeEndroit(e, sel.de)) + sens];
  return voisine ? { de: { ...voisine, o: 0 }, a: { ...voisine, o: longueur(unites, voisine) } } : null;
}

// --- Le plan, les passages, les trous ----------------------------------------

/** Le plan : les titres sous le grand titre, avec leur texte. */
export const plan = (unites) => unites.flatMap((unite, u) => (unite.genre === "titre" && unite.niveau > 1 && texteDe(unite.morceaux).trim() ? [{ u, niveau: unite.niveau, texte: texteDe(unite.morceaux).trim() }] : []));

/** Où est un extrait dans la fiche : { endroit, de, a } ; rien s'il n'y est plus. */
export function trouver(unites, extrait) {
  for (const endroit of endroits(unites)) {
    if (unites[endroit.u].genre === "titre" || unites[endroit.u].genre === "brut") continue;
    const de = texteDe(contenu(unites, endroit)).toLocaleLowerCase("fr").indexOf(extrait.toLocaleLowerCase("fr"));
    if (de >= 0) return { endroit, de, a: de + extrait.length };
  }
  return null;
}
