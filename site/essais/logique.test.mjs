// La logique des simulations, comparée aux valeurs des essais de l'application (AnswerComparisonTests, HoleHintTests,
// ForgottenReviewTests). À lancer par : node --test site/essais/
import assert from "node:assert/strict";
import { test } from "node:test";
import { court, dater, direRepli, etapes, iso, jourDe, jourDeSemaine, lireIso, long, ouvrir, semaines, valider } from "../scripts/logique/calendrier.js";
import { ecrit, indice, lettresMontrees } from "../scripts/logique/indice.js";
import { ecrire, lire, trous } from "../scripts/logique/markdown.js";
import { comparer, phrase, phraseLue } from "../scripts/logique/reponse.js";
import { pointsUniques, simuler } from "../scripts/logique/reseau.js";
import { SCHEMA } from "../scripts/logique/schema.js";

const J = jourDe(2026, 12, 24);
const dates = (liste) => liste.map((e) => iso(e.jour));

test("les jours se comptent sans fuseau ni heure d'été", () => {
  assert.equal(iso(jourDe(2027, 3, 28) + 1), "2027-03-29");
  assert.equal(lireIso("2027-02-29"), null);
  assert.equal(lireIso("2028-02-29"), jourDe(2028, 2, 29));
  assert.equal(jourDeSemaine(J), 3);
  assert.equal(court(J), "jeu. 24 déc.");
  assert.equal(long(J), "jeudi 24 décembre");
});

test("chaque écart part de la révision précédente : un cycle ponctuel dure 55 jours", () => {
  const liste = etapes(J);
  assert.deepEqual(liste.map((e) => e.libelle), ["J0", "J1", "J3", "J7", "J14", "J30"]);
  assert.deepEqual(liste.map((e) => e.jour - J), [0, 1, 4, 11, 25, 55]);
});

test("un jour manqué décale la suite d'autant", () => {
  const liste = etapes(J, { retards: [0, 0, 2] });
  assert.deepEqual(liste.map((e) => e.jour - J), [0, 1, 6, 13, 27, 57]);
  assert.deepEqual(liste.map((e) => e.sansRetard - J), [0, 1, 4, 11, 25, 55]);
  assert.equal(liste[2].retard, 2);
});

test("une étape ne tombe pas après la veille d'un examen à venir", () => {
  const liste = etapes(J, { examen: J + 20 });
  assert.deepEqual(liste.map((e) => e.jour - J), [0, 1, 4, 11, 19, 49]);
  assert.deepEqual(liste.map((e) => e.apresExamen), [false, false, false, false, false, true]);
  assert.deepEqual(liste.map((e) => e.ramenee), [false, false, false, false, true, false]);
  assert.deepEqual(dates(etapes(J, { examen: J - 3 })), dates(etapes(J)));
});

test("la fiche terminée revient la veille de l'examen, si ce jour suit J30", () => {
  const veille = (options) => etapes(J, options).slice(6).map((e) => [e.libelle, e.jour - J, e.apresExamen]);
  assert.deepEqual(veille({ examen: J + 100 }), [["Veille", 99, false]]);
  assert.deepEqual(veille({ examen: J + 57 }), [["Veille", 56, false]]);
  assert.deepEqual(veille({ examen: J + 56 }), []);
  assert.deepEqual(veille({ examen: J + 20 }), []);
  assert.deepEqual(veille({}), []);
  assert.deepEqual(veille({ examen: J + 60, retards: [0, 0, 0, 0, 0, 3] }), [["Veille", 59, false]]);
  assert.deepEqual(veille({ examen: J + 60, retards: [0, 0, 0, 0, 0, 4] }), []);
  assert.deepEqual(veille({ examen: J + 60, retards: [0, 0, 0, 0, 0, 9] }), []);
});

test("les semaines sans rien se replient dès deux, et le disent", () => {
  const vues = (jours) => semaines(J, Math.max(...jours.map((j) => J + j)), jours.map((j) => J + j)).map((s) => s.semaines ?? iso(s.lundi));
  assert.deepEqual(vues([0, 1]), ["2026-12-21"]);
  assert.deepEqual(vues([0, 14]), ["2026-12-21", "2026-12-28", "2027-01-04"]);
  assert.deepEqual(vues([0, 21]), ["2026-12-21", 2, "2027-01-11"]);
  for (const ecart of [20, 150, 485, 1826]) {
    const liste = etapes(J, { examen: J + ecart }).map((e) => e.jour - J);
    assert.ok(vues([...liste, ecart]).length <= 11, String(ecart));
  }
  const repli = (de, a) => direRepli({ de: jourDe(...de), a: jourDe(...a), semaines: 11 }, 2027);
  assert.equal(repli([2027, 3, 1], [2027, 5, 16]), "11 semaines sans révision, de mars à mai");
  assert.equal(repli([2027, 4, 5], [2027, 4, 25]), "11 semaines sans révision, en avril");
  assert.equal(repli([2028, 8, 7], [2028, 10, 22]), "11 semaines sans révision, d'août à octobre 2028");
  assert.equal(repli([2027, 10, 4], [2028, 1, 2]), "11 semaines sans révision, d'octobre 2027 à janvier 2028");
});

test("l'année s'écrit quand ce n'est pas celle en cours", () => {
  assert.equal(dater(long, J, 2026), "jeudi 24 décembre");
  assert.equal(dater(court, J + 30, 2026), "sam. 23 janv. 2027");
});

test("valider avance, oublier recule d'un cran, jamais sous J1", () => {
  let cycle = ouvrir(J);
  cycle = valider(cycle, J + 1);
  assert.deepEqual([cycle.etape, cycle.echeance], [2, J + 4]);
  cycle = valider(valider(cycle, J + 4), J + 11, { oubli: true });
  assert.deepEqual([cycle.etape, cycle.echeance], [2, J + 14]);
  cycle = valider(valider(cycle, J + 14, { oubli: true }), J + 15, { oubli: true });
  assert.deepEqual([cycle.etape, cycle.echeance], [1, J + 16]);
  assert.throws(() => valider(cycle, J + 15), RangeError);
  assert.equal(valider({ etape: 5, derniere: J, echeance: J + 30 }, J + 30).archivee, true);
});

const montre = (r) => r.morceaux.map((m) => (m.marque === "trop" ? `[${m.texte}]` : m.marque === "manque" ? `_${m.texte}_` : m.texte)).join("");

test("ce qui ne compte pas : majuscules, accents, article, espaces, ponctuation", () => {
  for (const [attendu, tape] of [
    ["la membrane plasmique", "membrane plasmique"],
    ["l'ADN", "adn"],
    ["l’ADN", "l'adn"],
    ["L'acide désoxyribonucléique.", "  acide   desoxyribonucleique "],
    ["« Physique »", "physique"],
    ["Transport, puis session", "transport puis session"],
    ["la", "La"],
  ]) assert.equal(comparer(attendu, tape).verdict, "identique", attendu);
  assert.equal(comparer("Noyau", "noyau").autreForme, true);
  assert.equal(comparer("la  membrane", "la membrane").autreForme, false);
});

test("une lettre d'écart fait un « presque », et se voit", () => {
  assert.equal(montre(comparer("la membrane plasmique", "membranne plasmique")), "membran[n]e plasmique");
  assert.equal(montre(comparer("Mitochondrie", "Mitochndrie")), "Mitoch_o_ndrie");
  assert.equal(montre(comparer("Transport", "Transpert")), "Transp[e]_o_rt");
  assert.equal(montre(comparer("Physique", "Physiqu")), "Physiqu_e_");
  const lu = comparer("chloroplastes", "chloroplaste");
  assert.equal(phrase(lu).avant, "une lettre en moins. Tapé : «\u00a0");
  assert.equal(phraseLue(lu, "chloroplastes", "chloroplaste"), "Presque. Une lettre en moins : s. Attendu : chloroplastes.");
});

test("le reste est différent", () => {
  for (const [attendu, tape] of [["Rein", "Reins"], ["Réseau", "Résaux"], ["Transport", "Tarnsport"], ["255.255.255.0", "255.255.255.1"], ["couche3x", "couche4x"], ["noyau", "   "]]) {
    assert.equal(comparer(attendu, tape).verdict, "different", attendu);
  }
  assert.equal(montre(comparer("membrane plasmique", "membrane très plasmique")), "membrane [très] plasmique");
  assert.equal(comparer("membrane plasmique externe", "membrane externe").motManquant, "plasmique");
});

test("l'indice montre 30, 50 puis 70 % des lettres, sans en changer", () => {
  assert.deepEqual([[1, 0.7], [2, 0.7], [3, 0.3], [3, 0.7], [10, 0.3], [10, 0.5], [10, 0.7]].map(([n, p]) => lettresMontrees(n, p)), [0, 0, 1, 2, 3, 5, 7]);
  const paliers = [0, 1, 2].map((p) => indice("dioxyde de carbone", "gras:1", iso(J), p));
  for (const p of [1, 2]) paliers[p - 1].forEach((s, i) => assert.ok(!s.vu || paliers[p][i].vu));
  assert.equal(ecrit(paliers[0]).length, "dioxyde de carbone".length);
  assert.equal(ecrit(paliers[2]).split(" ")[1], "__");
});

test("le Markdown fait l'aller-retour, et le gras donne les trous", () => {
  const texte = "# La cellule\n\nLe **noyau** contient l'*ADN* et **un *seul* nucléole**.\n\n- **Membrane** : la limite\n- Cytoplasme";
  assert.equal(ecrire(lire(texte)), texte);
  assert.deepEqual(trous(lire(texte)), ["noyau", "un seul nucléole", "Membrane"]);
  assert.equal(ecrire(lire("2 * 3 * 4, un ** seul")), "2 * 3 * 4, un ** seul");
  assert.equal(ecrire([{ genre: "texte", morceaux: [{ texte: "un ", gras: true }, { texte: "mot", gras: true }, { texte: " ici" }] }]), "**un mot** ici");
});

test("une panne : relayée par le second pare-feu, sauf là où il n'y a qu'un chemin", () => {
  const nu = simuler(SCHEMA);
  assert.deepEqual([nu.coupes, nu.relayes], [[], []]);
  const parefeu = simuler(SCHEMA, ["fw1"]);
  assert.deepEqual(parefeu.coupes, []);
  assert.deepEqual(new Set(parefeu.relayes.map((r) => r.par)), new Set(["fw2"]));
  assert.deepEqual(parefeu.inchanges, ["fw2"]);
  assert.equal(parefeu.relayes.length, SCHEMA.equipements.length - 3);
  assert.deepEqual(simuler(SCHEMA, ["fw1", "fw2"]).coupes.length, SCHEMA.equipements.length - 3);
  assert.deepEqual(simuler(SCHEMA, ["c-web"]).coupes, ["web"]);
  assert.equal(pointsUniques(SCHEMA).points[0].id, "coeur");
  assert.equal(pointsUniques(SCHEMA).points.some((p) => p.id.startsWith("fw")), false);
});
