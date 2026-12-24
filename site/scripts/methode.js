// La simulation « La méthode des J » : une date de début, un examen s'il y en a un, des jours manqués ; le calendrier suit.
import { aujourdhui, court, etapes, iso, jourDeSemaine, lireIso, long, quantieme } from "./logique/calendrier.js";
import { el, pluriel } from "./outils.js";

const RETARD_MAXIMUM = 14;
const JOURS = ["lun", "mar", "mer", "jeu", "ven", "sam", "dim"];

export function monterMethode(section) {
  const reglages = section.querySelector("[data-methode-reglages]");
  const { debut: champDebut, examen: champExamen } = reglages.elements;
  const avecExamen = reglages.elements["avec-examen"];
  const echeances = section.querySelector("[data-echeances]");
  const note = section.querySelector("[data-methode-note]");
  const calendrier = section.querySelector("[data-calendrier]");
  const aLHeure = section.querySelector('[data-geste="a-l-heure"]');
  let retards = [];

  champDebut.value = iso(aujourdhui());
  champExamen.value = iso(aujourdhui() + 20);

  const lignes = Array.from({ length: 6 }, (_, etape) => {
    const date = el("span", { class: "date" });
    const detail = el("span", { class: "detail" });
    const manquer = etape === 0 ? null : el("button", { type: "button", class: "bouton petit", onclick: () => changer(etape) }, "Manquer un jour");
    const ligne = el("li", {}, el("span", { class: "jeton" }), el("span", { class: "quand" }, date, detail), manquer);
    return { ligne, date, detail, manquer };
  });
  echeances.replaceChildren(...lignes.map(({ ligne }) => ligne));

  function changer(etape) {
    retards[etape] = Math.min((retards[etape] ?? 0) + 1, RETARD_MAXIMUM);
    dessiner();
  }

  function dessiner() {
    const debut = lireIso(champDebut.value) ?? aujourdhui();
    const examen = avecExamen.checked ? lireIso(champExamen.value) : null;
    const liste = etapes(debut, { retards, examen });

    liste.forEach((e, etape) => {
      const { ligne, date, detail, manquer } = lignes[etape];
      ligne.firstElementChild.textContent = e.libelle;
      date.textContent = long(e.jour);
      detail.textContent = [
        etape === 0 ? "le jour du cours" : "",
        e.ramenee ? "ramenée à la veille de l'examen" : "",
        e.retard ? `${e.retard} j de retard` : "",
        e.apresExamen ? "après l'examen" : "",
      ]
        .filter(Boolean)
        .join(", ");
      detail.classList.toggle("tard", e.retard > 0);
      ligne.classList.toggle("apres", e.apresExamen);
      if (manquer) {
        manquer.setAttribute("aria-label", `Manquer un jour à ${e.libelle}`);
        manquer.disabled = e.retard >= RETARD_MAXIMUM;
      }
    });

    const manques = retards.reduce((somme, n) => somme + (n ?? 0), 0);
    aLHeure.hidden = manques === 0;
    const fin = liste.at(-1);
    const utiles = liste.filter((e) => !e.apresExamen).length;
    note.textContent =
      examen !== null && examen <= debut
        ? "L'examen doit tomber après le cours."
        : examen !== null
          ? `${pluriel(utiles, "étape")} avant l'examen, la dernière ${court(liste[utiles - 1].jour)}`
          : manques > 0
            ? `${pluriel(manques, "jour manqué", "jours manqués")} : le cycle finit le ${court(fin.jour)} au lieu du ${court(fin.sansRetard)}`
            : `Cycle complet : ${fin.jour - debut} jours. Manquez un jour pour voir la suite se décaler.`;
    dessinerCalendrier(liste, debut, examen);
  }

  function dessinerCalendrier(liste, debut, examen) {
    const dernier = Math.max(liste.at(-1).jour, examen ?? 0);
    const premier = debut - jourDeSemaine(debut);
    const semaines = Math.ceil((dernier - premier + 1) / 7);
    const parJour = new Map(liste.map((e) => [e.jour, e]));
    const prevus = new Map(liste.filter((e) => e.sansRetard !== e.jour).map((e) => [e.sansRetard, e]));
    const cases = [];
    for (let jour = premier; jour < premier + semaines * 7; jour++) {
      const [etape, prevu, estExamen] = [parJour.get(jour), prevus.get(jour), jour === examen];
      const classes = ["jour"];
      if (jour < debut || jour > dernier) classes.push("dehors");
      if (etape) classes.push("etape");
      else if (prevu) classes.push("prevu");
      if (estExamen) classes.push("examen");
      const premierDuMois = quantieme(jour) === 1 || jour === premier;
      cases.push(
        el(
          "div",
          { class: classes.join(" ") },
          el("span", { class: "numero" }, String(quantieme(jour)), premierDuMois ? el("span", { class: "mois" }, ` ${court(jour).split(" ").at(-1)}`) : null),
          estExamen ? el("b", {}, "Examen") : etape ? el("b", {}, etape.libelle) : prevu ? el("span", { class: "fantome" }, prevu.libelle) : null,
        ),
      );
    }
    calendrier.replaceChildren(...JOURS.map((nom) => el("div", { class: "nom" }, nom)), ...cases);
    calendrier.setAttribute("aria-label", `Calendrier : ${liste.map((e) => `${e.libelle} ${court(e.jour)}`).join(", ")}${examen === null ? "" : `, examen ${court(examen)}`}`);
  }

  reglages.addEventListener("input", () => {
    champExamen.disabled = !avecExamen.checked;
    dessiner();
  });
  reglages.addEventListener("submit", (evenement) => evenement.preventDefault());
  aLHeure.addEventListener("click", () => {
    retards = [];
    dessiner();
    champDebut.focus({ preventScroll: true });
  });
  dessiner();
}
