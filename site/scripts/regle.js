// La règle : un trait par jour, à l'échelle, et les étapes posées dessus. Elle suit la fiche en révision.
import { court, DERNIERE, libelle, valider } from "./logique/calendrier.js";
import { el } from "./outils.js";

const ECART = 6;

export function monterRegle(regle) {
  const points = regle.querySelector("[data-regle-points]");
  const titre = document.querySelector("[data-regle-titre]");
  let etat = null;

  /** Les étapes faites, puis celles qui viendront si chacune est validée le jour dit. */
  function etapes({ faites, cycle, archivee }) {
    const liste = faites.map((f) => ({ jour: f.jour, texte: libelle(f.etape), genre: f.oubli ? "oubliee" : "faite" }));
    for (let suite = archivee ? null : cycle; suite; ) {
      liste.push({ jour: suite.echeance, texte: libelle(suite.etape), genre: suite === cycle ? "attendue" : "a-venir" });
      suite = suite.etape >= DERNIERE ? null : valider(suite, suite.echeance);
    }
    return liste;
  }

  function placer() {
    const liste = etapes(etat);
    const [premier, dernier] = [liste[0].jour, liste.at(-1).jour];
    const jours = dernier - premier;
    const largeur = regle.clientWidth;
    const place = (jour) => (Math.min(jour, dernier) - premier) * (largeur / jours);
    regle.style.setProperty("--jour", `${largeur / jours}px`);
    titre.textContent = etat.faites.some((f) => f.oubli) ? `Avec ce qui a été oublié : ${jours} jours` : `Une fiche, six étapes, ${jours} jours`;

    while (points.children.length > liste.length) points.lastElementChild.remove();
    while (points.children.length < liste.length) points.append(el("li", {}, el("i", { "aria-hidden": "true" }), el("span", { class: "etiquette" }, el("b"), el("small")), el("span", { class: "cache" })));
    liste.forEach((etape, i) => {
      const point = points.children[i];
      const [etiquette, lu] = [point.children[1], point.children[2]];
      const cejour = etape.jour === etat.jour;
      point.className = `${etape.genre}${cejour ? " ce-jour" : ""}`;
      point.style.transform = `translateX(${place(etape.jour)}px)`;
      etiquette.children[0].textContent = etape.texte;
      etiquette.children[1].textContent = cejour ? "aujourd'hui" : court(etape.jour).replace(/^\S+ /, "");
      const dit = { faite: "validée le", oubliee: "oubliée le", attendue: "attendue le", "a-venir": "prévue le" }[etape.genre];
      lu.textContent = ` ${etape.texte}, ${dit} ${court(etape.jour)}`;
      etiquette.setAttribute("aria-hidden", "true");
    });
    etiqueter(liste.map((etape, i) => ({ etape, point: points.children[i], x: place(etape.jour) })));
  }

  /** Une étiquette se pose dessous, sinon dessus, sinon s'efface ; aujourd'hui, l'étape attendue et la fin passent d'abord. */
  function etiqueter(poses) {
    const rang = ({ etape }) => (etape.jour === etat.jour ? 0 : etape.genre === "attendue" ? 1 : etape === poses.at(-1).etape ? 2 : 3);
    const prises = { dessous: [], dessus: [] };
    for (const { point, x } of poses.toSorted((a, b) => rang(a) - rang(b))) {
      const demi = point.children[1].offsetWidth / 2 + ECART / 2;
      const cote = Object.keys(prises).find((c) => prises[c].every(([de, a]) => x + demi <= de || x - demi >= a));
      point.dataset.cote = cote ?? "aucun";
      if (cote) prises[cote].push([x - demi, x + demi]);
    }
  }

  new ResizeObserver(() => etat && placer()).observe(regle);
  return {
    montrer(nouveau) {
      etat = { ...nouveau, faites: [...nouveau.faites] };
      placer();
    },
  };
}
