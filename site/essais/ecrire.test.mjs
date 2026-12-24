// L'éditeur de la simulation « Écrire » : le Markdown de chaque format, les gestes du ruban dans la feuille et dans le
// Markdown, les tableaux, le plan. Les textes attendus sont ceux qu'écrit l'éditeur de kyfRev.
import assert from "node:assert/strict";
import { test } from "node:test";
import { changerCasse, casseSuivante } from "../scripts/logique/casse.js";
import { FICHE, PASSAGES } from "../scripts/logique/fiche-exemple.js";
import { creerHistorique } from "../scripts/logique/historique.js";
import { ecrire, lire, trous } from "../scripts/logique/markdown.js";
import * as feuille from "../scripts/logique/mise-en-forme.js";
import * as signes from "../scripts/logique/signes.js";
import { versFeuille, versMarkdown } from "../scripts/logique/vues.js";

const neuves = (unites) => unites.map(({ src: _, ...unite }) => unite);
/** Un texte avec sa sélection entre « [| » et « |] », ou son curseur « | » : lu, puis placé dans la feuille. */
const ouvrir = (texte, de, a = de) => ({ unites: feuille.finir(lire(texte)), sel: { de, a } });
const p = (u, o) => ({ u, o });
const c = (u, l, k, o) => ({ u, l, k, o });
const texte = (doc) => ecrire(doc.unites);

test("chaque format fait l'aller-retour, même récrit à neuf", () => {
  for (const md of [
    "**gras** *italique* <u>souligné</u> ~~barré~~",
    "x<sup>2</sup> et H<sub>2</sub>O, `du code`",
    "***les deux* puis gras**",
    '<span style="color:#d0021b">rouge</span> et <span style="font-size:1.17em">**grand**</span>',
    "# Un\n\n## Deux\n\n### Trois\n\n#### Quatre",
    "- a\n- b\n\n1. c\n2. d\n\n- [ ] à faire\n- [x] fait",
    "3. trois\n4. quatre",
    "> Une citation\n>\n> - et sa liste",
    '<div align="center">\n\n# Au centre\n\nLui aussi\n\n</div>\n\nÀ gauche',
    "| a | b | c |\n| --- | :---: | ---: |\n| **d** | x\\|y |  |",
    "Une ligne\\\nl'autre\nla suite",
    "Avant\n\n---\n\nAprès",
    "[un **lien**](https://exemple.org)",
    "\\*pas en italique\\*, 5 \\$ et \\[ \\]",
    "\\# pas un titre\n\n\\- ni une liste\n\n1\\. ni un numéro",
  ]) {
    assert.equal(ecrire(neuves(lire(md))), md);
    assert.deepEqual(neuves(lire(ecrire(neuves(lire(md))))), neuves(lire(md)));
  }
});

test("ce que la simulation ne présente pas reste en Markdown, à la lettre", () => {
  for (const md of ["- a\n  - b\n- c", "```js\nlet a;\n\n\nlet b;\n```", "Une formule $x^2$ ici", "![image](a.png)", "    du code", "<!-- kyfrev tableau theme=foret -->\n| a |\n| --- |\n| b |", "> > deux fois"]) {
    assert.deepEqual(lire(md).map((u) => u.genre), ["brut"]);
    assert.equal(ecrire(lire(md)), md);
  }
  assert.deepEqual(lire('<b>gras</b> <img src=x onerror="a()"> <u onclick="a()">x</u>')[0].morceaux.length, 1);
});

test("un bloc que personne n'a touché se réécrit tel quel", () => {
  const doc = ouvrir("Un _italique_ et __du gras__\n\nTitre\n=====\n\nAutre", p(2, 5));
  assert.equal(texte(feuille.ecrireTexte(doc, " mot")), "Un _italique_ et __du gras__\n\nTitre\n=====\n\nAutre mot");
});

test("dans la feuille, une marque se pose et s'enlève", () => {
  const doc = ouvrir("Prise de la Bastille", p(0, 12), p(0, 20));
  for (const [cle, attendu] of [["gras", "**Bastille**"], ["italique", "*Bastille*"], ["souligne", "<u>Bastille</u>"], ["barre", "~~Bastille~~"], ["exposant", "<sup>Bastille</sup>"], ["indice", "<sub>Bastille</sub>"], ["code", "`Bastille`"]]) {
    const pose = feuille.marquer(doc, cle);
    assert.equal(texte(pose), `Prise de la ${attendu}`);
    assert.equal(feuille.etat(pose).marques[cle], true);
    assert.equal(texte(feuille.marquer(pose, cle)), "Prise de la Bastille");
  }
  assert.equal(texte(feuille.marquer(feuille.marquer(doc, "exposant"), "indice")), "Prise de la <sub>Bastille</sub>");
  assert.equal(texte(feuille.marquer({ ...doc, sel: { de: p(0, 5), a: p(0, 12) } }, "gras")), "Prise **de la** Bastille");
  assert.equal(texte(feuille.marquer(doc, "couleur", "#1565c0")), 'Prise de la <span style="color:#1565c0">Bastille</span>');
  assert.equal(texte(feuille.marquer(feuille.marquer(doc, "couleur", "#1565c0"), "couleur", null)), "Prise de la Bastille");
});

test("la taille se compte depuis celle du style, et la taille normale ne s'écrit pas", () => {
  const doc = ouvrir("Bastille", p(0, 0), p(0, 8));
  const grand = feuille.dimensionner(doc, { points: 14 });
  assert.equal(texte(grand), '<span style="font-size:1.17em">Bastille</span>');
  assert.equal(feuille.etat(grand).points, 14);
  assert.equal(texte(feuille.dimensionner(grand, { pas: -1 })), "Bastille");
  const titre = ouvrir("# Bastille", p(0, 0), p(0, 8));
  assert.equal(feuille.etat(titre).points, 20);
  assert.equal(texte(feuille.dimensionner(titre, { pas: 1 })), '# <span style="font-size:1.2em">Bastille</span>');
});

test("styles, listes, citation et alignements", () => {
  const doc = ouvrir("Un\n\nDeux\n\nTrois", p(0, 1), p(1, 2));
  assert.equal(texte(feuille.styler(doc, 2)), "## Un\n\n## Deux\n\nTrois");
  assert.equal(texte(feuille.styler(feuille.styler(doc, 2), 0)), "Un\n\nDeux\n\nTrois");
  assert.equal(texte(feuille.lister(doc, "puces")), "- Un\n- Deux\n\nTrois");
  assert.equal(texte(feuille.lister(doc, "numeros")), "1. Un\n2. Deux\n\nTrois");
  const taches = feuille.lister(doc, "taches");
  assert.equal(texte(taches), "- [ ] Un\n- [ ] Deux\n\nTrois");
  assert.equal(texte(feuille.cocher(taches, 1)), "- [ ] Un\n- [x] Deux\n\nTrois");
  assert.equal(texte(feuille.lister(taches, "taches")), "- Un\n- Deux\n\nTrois");
  assert.equal(texte(feuille.lister(feuille.lister(doc, "puces"), "puces")), "Un\n\nDeux\n\nTrois");
  assert.equal(texte(feuille.citer(doc)), "> Un\n>\n> Deux\n\nTrois");
  assert.equal(texte(feuille.citer(feuille.citer(doc))), "Un\n\nDeux\n\nTrois");
  assert.equal(texte(feuille.aligner(doc, "center")), '<div align="center">\n\nUn\n\nDeux\n\n</div>\n\nTrois');
  assert.equal(texte(feuille.aligner(feuille.aligner(doc, "right"), "left")), "Un\n\nDeux\n\nTrois");
  assert.equal(texte(feuille.aligner(ouvrir("- a\n- b", p(1, 0)), "center")), '<div align="center">\n\n- a\n- b\n\n</div>');
});

test("Entrée coupe, Retour arrière et Suppr rejoignent", () => {
  assert.equal(texte(feuille.couper(ouvrir("- **ab**", p(0, 1)))), "- **a**\n- **b**");
  assert.equal(texte(feuille.ecrireTexte(feuille.couper(ouvrir("# Titre", p(0, 5))), "suite")), "# Titre\n\nsuite");
  const sorti = feuille.couper(feuille.couper(ouvrir("- a", p(0, 1))));
  assert.deepEqual(sorti.unites.map((u) => u.genre), ["puce", "texte"]);
  assert.equal(texte(feuille.joindreAvant(ouvrir("- a\n- b", p(1, 0)))), "- a\n\nb");
  assert.equal(texte(feuille.joindreAvant(ouvrir("Un\n\n**Deux**", p(1, 0)))), "Un**Deux**");
  assert.equal(texte(feuille.joindreApres(ouvrir("Un\n\nDeux", p(0, 2)))), "UnDeux");
  assert.equal(texte(feuille.joindreAvant(ouvrir("Un\n\n---\n\nDeux", p(2, 0)))), "Un\n\nDeux");
  assert.equal(texte(feuille.effacer(ouvrir("Un\n\n- Deux\n- Trois", p(0, 1), p(2, 3)))), "Uis");
  assert.equal(texte(feuille.sautDeLigne(ouvrir("ab", p(0, 1)))), "a\\\nb");
});

test("les signes tapés en début de ligne deviennent leur forme", () => {
  const taper = (debut) => feuille.regleDeSaisie(ouvrir("mot", p(0, 0)).unites && feuille.ecrireTexte(ouvrir("mot", p(0, 0)), debut));
  for (const [signe, attendu] of [["## ", "## mot"], ["- ", "- mot"], ["1. ", "1. mot"], ["> ", "> mot"], ["[ ] ", "- [ ] mot"], ["--- ", "---\n\nmot"]]) assert.equal(texte(taper(signe)), attendu);
  assert.equal(taper("un "), null);
});

test("coller lit le Markdown, et rien d'autre", () => {
  assert.equal(texte(feuille.coller(ouvrir("ab", p(0, 1)), " **c** ")), "a **c** b");
  assert.equal(texte(feuille.coller(ouvrir("ab", p(0, 1)), "# T\r\n\r\n- x")), "a\n\n# T\n\n- x\n\nb");
  assert.equal(texte(feuille.coller(ouvrir("", p(0, 0)), "<script>alert(1)</script>")), "\\<script>alert(1)\\</script>");
  assert.equal(texte(feuille.coller(ouvrir("| a |\n| --- |\n| b |", c(0, 1, 0, 1)), "c\nd")), "| a |\n| --- |\n| bc d |");
});

test("coller sans mise en forme garde le texte à la lettre, une ligne par paragraphe", () => {
  const colle = (doc, mis) => feuille.collerBrut(doc, mis);
  const doc = colle(ouvrir("ab", p(0, 1)), "**c**\r\n\r\n# T");
  assert.deepEqual(neuves(doc.unites).map((u) => u.morceaux.map((m) => m.texte).join("")), ["a**c**", "# Tb"]);
  assert.deepEqual(neuves(lire(texte(doc))).map((u) => [u.genre, u.morceaux.map((m) => m.texte).join("")]), [["texte", "a**c**"], ["texte", "# Tb"]]);
  assert.equal(texte(colle(ouvrir("- a", p(0, 1)), "b\nc")), "- ab\n- c");
  assert.equal(texte(colle(ouvrir("| a |\n| --- |\n| b |", c(0, 1, 0, 1)), "c\nd")), "| a |\n| --- |\n| bc d |");
});

test("effacer la mise en forme garde les mots et leur lien ; retirer le lien garde le reste", () => {
  const doc = ouvrir("**un** *deux* [**trois**](https://exemple.fr) fin", p(0, 0));
  const tout = { ...doc, sel: { de: { u: 0, o: 0 }, a: { u: 0, o: 13 } } };
  assert.equal(texte(feuille.effacerForme(tout)), "un deux [trois](https://exemple.fr) fin");
  const dedans = { ...doc, sel: feuille.curseur({ u: 0, o: 10 }) };
  assert.equal(feuille.lienIci(dedans)?.lien, "https://exemple.fr");
  assert.equal(feuille.lienIci(doc), null);
  assert.equal(texte(feuille.retirerLien(dedans)), "**un** *deux* **trois** fin");
});

test("un tableau s'insère, grandit, s'aligne et s'en va", () => {
  let doc = feuille.insererTableau(ouvrir("Un", p(0, 1)), 2, 2);
  assert.equal(texte(doc), "Un\n\n|  |  |\n| --- | --- |\n|  |  |");
  assert.equal(doc.unites.at(-1).genre, "texte");
  doc = feuille.ecrireTexte(doc, "Date");
  doc = feuille.ecrireTexte({ ...doc, sel: feuille.caseVoisine(doc, 1) }, "Fait");
  doc = feuille.changerTableau(doc, "ligne-apres");
  doc = feuille.changerTableau(doc, "colonne-apres");
  assert.equal(texte(doc), "Un\n\n| Date | Fait |  |\n| --- | --- | --- |\n|  |  |  |\n|  |  |  |");
  doc = feuille.changerTableau(doc, "colonne-moins");
  doc = feuille.changerTableau(doc, "ligne-moins");
  doc = feuille.aligner(doc, "center");
  assert.equal(texte(doc), "Un\n\n| Date | Fait |\n| --- | :---: |\n|  |  |");
  assert.equal(texte(feuille.changerTableau(doc, "tableau-moins")), "Un");
  assert.equal(texte(feuille.insererLigne(ouvrir("Un\n\nDeux", p(0, 1)))), "Un\n\n---\n\nDeux");
});

test("les mêmes gestes, sur le Markdown lui-même", () => {
  const e = (t) => ({ texte: t.replaceAll("|", ""), de: t.indexOf("|"), a: t.lastIndexOf("|") - (t.indexOf("|") === t.lastIndexOf("|") ? 0 : 1) });
  const md = (x) => x.texte;
  const doc = e("Prise de la |Bastille|");
  for (const [cle, attendu] of [["gras", "**Bastille**"], ["italique", "*Bastille*"], ["souligne", "<u>Bastille</u>"], ["barre", "~~Bastille~~"], ["exposant", "<sup>Bastille</sup>"], ["indice", "<sub>Bastille</sub>"], ["code", "`Bastille`"]]) {
    assert.equal(md(signes.marquer(doc, cle)), `Prise de la ${attendu}`);
    assert.equal(md(signes.marquer(signes.marquer(doc, cle), cle)), "Prise de la Bastille");
  }
  assert.equal(md(signes.styliser(doc, "color", "#1565c0")), 'Prise de la <span style="color:#1565c0">Bastille</span>');
  assert.equal(md(signes.styliser(signes.styliser(doc, "color", "#1565c0"), "color", null)), "Prise de la Bastille");
  assert.equal(md(signes.styler(e("# T|"), 2)), "## T");
  assert.equal(md(signes.styler(e("# T|"), 0)), "T");
  assert.equal(md(signes.lister(e("|a\nb|"), "numeros")), "1. a\n2. b");
  assert.equal(md(signes.lister(e("|- a\n- b|"), "puces")), "a\nb");
  assert.equal(md(signes.lister(e("|- a|"), "taches")), "- [ ] a");
  assert.equal(md(signes.citer(e("a|"))), "> a");
  assert.equal(md(signes.aligner(e("a\nb|\nc"), "center")), 'a\n\n<div align="center">\n\nb\n\n</div>\n\nc');
  assert.equal(md(signes.aligner(signes.aligner(e("b|"), "center"), "left")), "b");
  assert.equal(md(signes.aligner({ texte: "| a | b |\n| --- | --- |\n| c | d |", de: 31, a: 31 }, "right")), "| a | b |\n| --- | ---: |\n| c | d |");
  assert.equal(md(signes.inserer(e("a|b\n\nc"), signes.tableau(2, 2))), "ab\n\n| Colonne 1 | Colonne 2 |\n| --- | --- |\n|   |   |\n\nc");
});

test("la casse suit les règles de l'application", () => {
  assert.equal(changerCasse("LOUIS XVI. il règne", "phrase"), "Louis xvi. Il règne");
  assert.equal(changerCasse("l'école d'aujourd'hui", "mots"), "L'école D'aujourd'hui");
  assert.equal(changerCasse("Straße", "capitales"), "STRAßE");
  assert.equal(changerCasse("bastille", "alternee"), "BaStIlLe");
  assert.deepEqual(["un mot", "Un mot", "UN MOT"].map(casseSuivante), ["capitales", "minuscules", "mots"]);
  assert.equal(texte(feuille.ecrireCasse(ouvrir("La **prise** ici", p(0, 5)), "capitales")), "La **PRISE** ici");
  assert.equal(texte(feuille.ecrireCasse(ouvrir("un **mot**\n\ndeux", p(0, 0), p(1, 4)), "phrase")), "Un **mot**\n\nDeux");
});

test("annuler et rétablir : la frappe suivie ne fait qu'une étape", () => {
  const h = creerHistorique("a");
  h.noter("ab", { suite: "frappe", heure: 0 });
  h.noter("abc", { suite: "frappe", heure: 200 });
  h.noter("**abc**", { heure: 300 });
  h.noter("**abc**d", { suite: "frappe", heure: 400 });
  h.noter("**abc**de", { suite: "frappe", heure: 5000 });
  assert.deepEqual([h.annuler(), h.annuler(), h.annuler(), h.annuler(), h.annuler()], ["**abc**d", "**abc**", "abc", "a", null]);
  assert.deepEqual([h.retablir(), h.peutRetablir], ["abc", true]);
  h.noter("x", { heure: 9000 });
  assert.equal(h.peutRetablir, false);
  assert.equal(h.annuler(), "abc");
});

test("la fiche d'exemple : son plan, ses passages, ses trous", () => {
  const unites = lire(FICHE);
  assert.equal(ecrire(neuves(unites)), FICHE);
  assert.equal(unites.some((u) => u.genre === "brut"), false);
  assert.equal(feuille.plan(unites).length, 2);
  for (const passage of PASSAGES) assert.ok(feuille.trouver(unites, passage.extrait), passage.extrait);
  assert.ok(trous(unites).length >= 4);
  const doc = { unites, sel: { de: p(0, 0), a: p(0, 0) } };
  const avec = feuille.ecrireTexte(feuille.styler(feuille.insererLigne(doc), 2), "Les suites");
  assert.deepEqual(feuille.plan(avec.unites)[0].texte, "Les suites");
});

test("d'une vue à l'autre, la sélection reste sur ses mots", () => {
  const md = "# Un titre\n\nLa **prise de la Bastille**, le 14\n\n- un *point*\n\n| a | b |\n| --- | --- |\n| c | **d** |";
  const unites = feuille.finir(lire(md));
  for (const [de, a, attendu] of [[p(1, 3), p(1, 23), "prise de la Bastille"], [p(1, 0), p(1, 3), "La "], [p(2, 3), p(2, 8), "point"], [c(3, 1, 1, 0), c(3, 1, 1, 1), "d"]]) {
    const la = versMarkdown({ unites, sel: { de, a } }, md);
    assert.equal(md.slice(la.de, la.a), attendu);
    assert.deepEqual(versFeuille(md, la.de, la.a).sel, { de, a });
  }
  assert.deepEqual(versFeuille(md, 0, 0).sel.de, p(0, 0));
  const espace = feuille.ecrireTexte({ unites, sel: { de: p(1, 30), a: p(1, 30) } }, " ");
  const ecrit = texte(espace);
  assert.equal(versMarkdown(espace, ecrit).de, ecrit.indexOf("\n\n- un"));
  assert.equal(new Set(feuille.insererLigne(ouvrir("| a |\n| --- |\n| b |", c(0, 0, 0, 0))).unites).size, 3);
});
