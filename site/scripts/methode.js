// La simulation « La méthode des J » : une date de début, un examen s'il y en a un, des jours manqués ; le calendrier suit.
import { annee, aujourdhui, court, dater, DERNIERE, direRepli, etapes, iso, lireIso, long, quantieme, semaines } from "./logique/calendrier.js";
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

  const lignes = [];
  /** La ligne d'une étape : elle se crée à la première qui en a besoin, puis reste, avec son bouton. */
  function ligneDe(etape) {
    if (lignes[etape]) return lignes[etape];
    const date = el("span", { class: "date" });
    const detail = el("span", { class: "detail" });
    const manquer = etape === 0 || etape > DERNIERE ? null : el("button", { type: "button", class: "bouton petit", onclick: () => changer(etape) }, "Manquer un jour");
    const ligne = el("li", {}, el("span", { class: "jeton" }), el("span", { class: "quand" }, date, detail), manquer);
    lignes[etape] = { ligne, date, detail, manquer };
    echeances.append(ligne);
    return lignes[etape];
  }

  function changer(etape) {
    retards[etape] = Math.min((retards[etape] ?? 0) + 1, RETARD_MAXIMUM);
    dessiner();
  }

  function dessiner() {
    const debut = lireIso(champDebut.value) ?? aujourdhui();
    const examen = avecExamen.checked ? lireIso(champExamen.value) : null;
    const liste = etapes(debut, { retards, examen });

    lignes.forEach(({ ligne }, etape) => (ligne.hidden = etape >= liste.length));
    liste.forEach((e, etape) => {
      const { ligne, date, detail, manquer } = ligneDe(etape);
      ligne.firstElementChild.textContent = e.libelle;
      ligne.firstElementChild.classList.toggle("mot", etape > DERNIERE);
      date.textContent = dater(long, e.jour);
      detail.textContent = [
        etape === 0 ? "le jour du cours" : "",
        etape > DERNIERE ? "avant l'examen, une dernière fois" : "",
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
    const fin = liste[DERNIERE];
    const utiles = liste.filter((e) => !e.apresExamen);
    const derniere = utiles.at(-1);
    note.textContent =
      examen !== null && examen <= debut
        ? "L'examen doit tomber après le cours."
        : examen !== null
          ? `${pluriel(utiles.length, "étape")} avant l'examen, la dernière ${derniere.jour === examen - 1 ? "la veille, " : ""}${dater(court, derniere.jour)}`
          : manques > 0
            ? `${pluriel(manques, "jour manqué", "jours manqués")} : le cycle finit le ${dater(court, fin.jour)} au lieu du ${dater(court, fin.sansRetard)}`
            : `Cycle complet : ${fin.jour - debut} jours. Manquez un jour pour voir la suite se décaler.`;
    dessinerCalendrier(liste, debut, examen);
  }

  function dessinerCalendrier(liste, debut, examen) {
    const dernier = Math.max(liste.at(-1).jour, examen ?? 0);
    const parJour = new Map(liste.map((e) => [e.jour, e]));
    const prevus = new Map(liste.filter((e) => e.sansRetard !== e.jour).map((e) => [e.sansRetard, e]));
    const suite = semaines(debut, dernier, [...parJour.keys(), ...prevus.keys(), ...(examen === null ? [] : [examen])]);
    let anneeDite = annee(aujourdhui());

    const uneCase = (jour, reprise) => {
      const [etape, prevu, estExamen] = [parJour.get(jour), prevus.get(jour), jour === examen];
      const classes = ["jour"];
      if (jour < debut || jour > dernier) classes.push("dehors");
      if (etape) classes.push("etape");
      else if (prevu) classes.push("prevu");
      if (estExamen) classes.push("examen");
      const numero = el("span", { class: "numero" }, String(quantieme(jour)));
      // Le mois se redit au premier du mois et après un repli ; l'année, quand elle change.
      if (reprise || quantieme(jour) === 1) {
        numero.append(el("span", { class: "mois" }, ` ${court(jour).split(" ").at(-1)}`));
        if (annee(jour) !== anneeDite) numero.append(el("span", { class: "annee" }, String(annee(jour))));
        anneeDite = annee(jour);
      }
      return el("div", { class: classes.join(" ") }, numero, estExamen ? el("b", {}, "Examen") : etape ? el("b", { class: etape.etape > DERNIERE ? "mot" : null }, etape.libelle) : prevu ? el("span", { class: "fantome" }, prevu.libelle) : null);
    };
    const cases = suite.flatMap((semaine, rang) =>
      semaine.lundi === undefined
        ? [el("div", { class: "semaines-vides" }, direRepli(semaine))]
        : Array.from({ length: 7 }, (_, i) => uneCase(semaine.lundi + i, i === 0 && suite[rang - 1]?.lundi === undefined)),
    );
    calendrier.replaceChildren(...JOURS.map((nom) => el("div", { class: "nom" }, nom)), ...cases);
    const dates = liste.map((e) => `${e.libelle} ${dater(court, e.jour)}${e.sansRetard === e.jour ? "" : ` au lieu du ${dater(court, e.sansRetard)}`}`);
    if (examen !== null) dates.push(`examen ${dater(court, examen)}`);
    const replis = suite.filter((s) => s.lundi === undefined).map((s) => direRepli(s));
    calendrier.setAttribute("aria-label", `Calendrier : ${[dates.join(", "), ...replis].join(" ; ")}`);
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
