// Les menus du clic droit : mêmes entrées, même ordre et mêmes filets que dans l'application, selon ce qui est sous le pointeur.
import assert from "node:assert/strict";
import { test } from "node:test";

import { menuFeuille, menuLecture, menuMarkdown, menuPassage } from "../scripts/logique/menus-fiche.js";

/** Une ligne par entrée : « — » pour un filet, « * » devant ce que la page ne fait pas. */
const dire = (entrees) => entrees.map((e) => (e.sorte === "filet" ? "—" : `${e.app ? "*" : ""}${e.nom}`));
const TETE = ["Couper", "Copier", "Coller"];
const OUTILS = ["Gras (Ctrl+B)", "Italique (Ctrl+I)", "Souligné (Ctrl+U)", "Barré"];

test("dans un tableau, le menu de l'application", () => {
  const entrees = menuFeuille({ tableau: true, paragraphe: "|  |\n| --- |" });
  assert.deepEqual(dire(entrees), [
    ...TETE, ...OUTILS, "—",
    "Coller sans mise en forme", "Autres mises en forme", "*Lien", "—",
    "Insérer une ligne au-dessus", "Insérer une ligne en dessous", "Insérer une colonne à gauche", "Insérer une colonne à droite",
    "Supprimer la ligne", "Supprimer la colonne", "Supprimer le tableau", "—",
    "*Assistant",
  ]);
  assert.deepEqual(dire(entrees.find((e) => e.nom === "Autres mises en forme").sous), ["Exposant", "Indice", "Code dans le texte", "Citation", "Effacer la mise en forme"]);
});

test("dans du texte : les marques allumées, le lien, et l'Assistant s'il y a de quoi lui donner", () => {
  const entrees = menuFeuille({ marques: { gras: true }, lien: true, paragraphe: "Un **mot** et sa suite" });
  assert.deepEqual(dire(entrees), [...TETE, ...OUTILS, "—", "Coller sans mise en forme", "Autres mises en forme", "*Modifier le lien", "Retirer le lien", "—", "*Assistant"]);
  assert.deepEqual(entrees.filter((e) => e.coche).map((e) => e.cle), ["gras"]);
  assert.ok(!dire(menuFeuille({ paragraphe: "  " })).includes("*Assistant"));
  const assistant = (passage) => dire(menuFeuille(passage).at(-1).sous);
  assert.ok(!assistant({ paragraphe: "Un mot et sa suite" }).includes("*Définir ce mot"));
  assert.ok(assistant({ choisi: "Ancien Régime", paragraphe: "Un mot et sa suite" }).includes("*Définir ce mot"));
  assert.ok(assistant({ paragraphe: "Un" }).every((nom) => nom === "—" || nom.startsWith("*")));
});

test("un bloc de code et le texte Markdown ont un menu court", () => {
  assert.deepEqual(dire(menuFeuille({ brut: true, code: true, paragraphe: "```" })), [...TETE, "—", "Coller sans mise en forme", "—", "Supprimer ce bloc de code"]);
  assert.deepEqual(dire(menuMarkdown({ paragraphe: "du texte" })), [...TETE, "—", "*Assistant"]);
  assert.deepEqual(dire(menuMarkdown({ paragraphe: "" })), TETE);
});

test("en lecture et en révision : la sélection, un passage, un tableau, ou la fiche", () => {
  assert.deepEqual(dire(menuLecture({ mode: "lire", choisi: true })), ["Copier", "*Surligner", "*Annoter…", "*Définir…", "—", "*Écouter d'ici", "Tout sélectionner", "—", "Fiche"]);
  assert.ok(!dire(menuLecture({ mode: "reviser", choisi: true })).includes("*Écouter d'ici"));
  assert.deepEqual(dire(menuLecture({ mode: "lire", tableau: true })), ["Copier le tableau", "—", "Fiche"]);
  assert.deepEqual(dire(menuLecture({ mode: "reviser", passage: { terme: true } })), [...dire(menuPassage({ terme: true })), "—", "Fiche"]);
  assert.deepEqual(dire(menuPassage({ terme: false })), ["Afficher le passage", "*Modifier le commentaire…", "—", "*Modifier le passage…", "—", "*Supprimer le passage…"]);
  const fiche = menuLecture({ mode: "reviser" });
  assert.deepEqual(dire(fiche).slice(0, 4), ["Lire", "Réviser", "Écrire", "—"]);
  assert.deepEqual(fiche.filter((e) => e.coche).map((e) => e.nom), ["Réviser"]);
  assert.equal(dire(fiche).at(-1), "*Supprimer…");
  assert.equal(dire(menuLecture({ mode: "lire" })).at(-1), "*Écouter d'ici");
});
