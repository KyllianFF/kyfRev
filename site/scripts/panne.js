// La simulation « Simuler une panne » : le plan en SVG, cliquable et au clavier, et le volet qui dit ce qui s'arrête.
import { liste, pointsUniques, simuler } from "./logique/reseau.js";
import { SCHEMA } from "./logique/schema.js";
import { el, pluriel, svg } from "./outils.js";

const DESSINS = {
  globe: "M-13 0a13 13 0 1 0 26 0a13 13 0 1 0-26 0M-13 0h26M0-13c-9 8-9 18 0 26M0-13c9 8 9 18 0 26",
  parefeu: "M-14-11h28v22h-28zM-14-4h28M-14 4h28M-4-11v7M6-11v7M-9-4v8M1-4v8M10-4v8M-4 4v7M6 4v7",
  commutateur: "M-15-8h30v16h-30zM-9 3h2M-3 3h2M3 3h2M9 3h1M-9-3h7M4-3h6",
  serveur: "M-10-14h20v28h-20zM-5-8h10M-5-2h10M0 8h.1",
  poste: "M-15-12h30v19h-30zM-6 13h12M0 7v6",
  borne: "M-12 10h24M0 10v-6M-5-1a7 7 0 0 1 10 0M-10-6a14 14 0 0 1 20 0M0 4h.1",
};
const nomDe = new Map(SCHEMA.equipements.map((e) => [e.id, e.nom]));
const lieux = new Map(SCHEMA.equipements.map((e) => [e.id, e]));
const nomDuLien = (l) => `Câble ${nomDe.get(l.a)} ↔ ${nomDe.get(l.b)}`;
for (const lien of SCHEMA.liens) nomDe.set(lien.id, nomDuLien(lien));

/** Un câble à angles arrondis, du bas d'un équipement au haut d'un autre ; droit entre deux équipements de même rang. */
function trace({ a, b }) {
  const [de, vers] = [lieux.get(a), lieux.get(b)];
  if (de.y === vers.y) return `M${de.x + 22} ${de.y}H${vers.x - 22}`;
  const cote = Math.sign(vers.x - de.x);
  const x1 = de.x + cote * 8;
  const x2 = vers.x - (vers.genre === "commutateur" && de.genre === "parefeu" ? cote * 8 : 0);
  const [y1, y2] = [de.y + 21, vers.y - 21];
  const milieu = Math.round((y1 + y2) / 2);
  return `M${x1} ${y1}V${milieu - 9}Q${x1} ${milieu} ${x1 + cote * 9} ${milieu}H${x2 - cote * 9}Q${x2} ${milieu} ${x2} ${milieu + 9}V${y2}`;
}

export function monterPanne(zone) {
  const plan = zone.querySelector("[data-plan]");
  const tiroir = zone.querySelector("[data-tiroir]");
  const resume = zone.querySelector("[data-resume]");
  const uniques = zone.querySelector("[data-uniques]");
  const annonce = zone.querySelector("[data-panne-annonce]");
  let pannes = [];

  // Sur un téléphone, la simulation reste repliée ; ailleurs, elle est ouverte et son titre ne se montre pas.
  const repli = zone.closest("[data-repli]");
  const large = matchMedia("(min-width: 40rem)");
  const deplier = () => (repli.open = large.matches);
  large.addEventListener("change", deplier);
  deplier();

  const activer = (id) => ({
    role: "button",
    tabindex: "0",
    onclick: (evenement) => basculer(id, evenement.shiftKey),
    onkeydown: (evenement) => {
      if (evenement.key !== "Enter" && evenement.key !== " ") return;
      evenement.preventDefault();
      basculer(id, evenement.shiftKey);
    },
  });

  const cables = SCHEMA.liens.map((lien) => {
    const d = trace(lien);
    // Le sens du trafic se lit dans les tirets : le tracé va de `a` (vers Internet) à `b`, le trafic remonte.
    return { ...lien, groupe: svg("g", { class: "cable", ...activer(lien.id) }, svg("path", { class: "prise", d }), svg("path", { class: "trait", d }), svg("path", { class: "flux", d })) };
  });
  const equipements = SCHEMA.equipements.map((e) => {
    const feuille = ["serveur", "poste", "borne"].includes(e.genre);
    const aGauche = !feuille && e.x < 200;
    const nom = feuille ? { x: 0, y: 36, "text-anchor": "middle" } : aGauche ? { x: -28, y: 0, "text-anchor": "end" } : { x: 28, y: 0 };
    const etat = svg("text", { ...nom, y: nom.y + 16, class: "etat" });
    const source = e.id === SCHEMA.source;
    const groupe = svg(
      "g",
      { class: "equipement", transform: `translate(${e.x} ${e.y})`, ...(source ? { role: "img", "aria-label": "Internet" } : activer(e.id)) },
      svg("rect", { x: -22, y: -21, width: 44, height: 42, rx: 10 }),
      svg("path", { class: "dessin", d: DESSINS[e.genre] }),
      svg("path", { class: "croix", d: "M-22-21L22 21M22-21L-22 21" }),
      svg("text", { ...nom, class: "nom" }, e.nom),
      etat,
    );
    return { ...e, groupe, etat, source };
  });
  plan.replaceChildren(...cables.map((c) => c.groupe), ...equipements.map((e) => e.groupe));

  function basculer(id, ajouter) {
    const deja = pannes.includes(id);
    if (ajouter) pannes = deja ? pannes.filter((p) => p !== id) : [...pannes, id];
    else pannes = deja && pannes.length === 1 ? [] : [id];
    dessiner();
  }

  const carte = (nombre, titre, details, genre = "") =>
    el("li", { class: genre }, el("span", { class: "nombre", "aria-hidden": "true" }, String(nombre)), el("div", {}, el("b", {}, titre), ...details));

  function cartesDuRelais({ relayes, inchanges }) {
    const groupes = Map.groupBy(relayes, (r) => `${r.avant}>${r.par}`);
    const cartes = [...groupes.values()].map((groupe) => {
      const [premier, n] = [groupe[0], groupe.length];
      return carte(n, `${liste(groupe.map((r) => nomDe.get(r.id)))} : relayé${n > 1 ? "s" : ""}`, [
        el("p", {}, `${n > 1 ? "Passaient" : "Passait"} par ${nomDe.get(premier.avant)}, ${n > 1 ? "passent" : "passe"} par ${nomDe.get(premier.par)}.`),
        el("p", { class: "chemin" }, premier.chemin.map((id) => nomDe.get(id)).join(" → ")),
      ]);
    });
    if (inchanges.length > 0) {
      const n = inchanges.length;
      cartes.push(carte(n, `${liste(inchanges.map((id) => nomDe.get(id)))} : inchangé${n > 1 ? "s" : ""}`, [], "neutre"));
    }
    return cartes;
  }

  function dessiner() {
    const s = simuler(SCHEMA, pannes);
    const relais = new Set(s.relayes.map((r) => r.par));
    for (const { id, groupe } of cables) {
      const etat = s.morts.includes(id) ? "coupe" : s.sens.has(id) ? "trafic" : s.secours.includes(id) ? "secours" : "eteint";
      groupe.setAttribute("class", `cable ${etat}`);
      groupe.setAttribute("aria-pressed", String(pannes.includes(id)));
      groupe.setAttribute("aria-label", `${nomDe.get(id)}, ${{ coupe: "coupé", trafic: "en service", secours: "en secours", eteint: "sans chemin" }[etat]}`);
    }
    for (const { id, nom, groupe, etat, source } of equipements) {
      if (source) continue;
      const dit = pannes.includes(id) ? "en panne" : s.coupes.includes(id) ? "coupé" : relais.has(id) ? "prend le relais" : "";
      groupe.setAttribute("class", `equipement ${dit.replaceAll(" ", "-")}`);
      groupe.setAttribute("aria-pressed", String(pannes.includes(id)));
      groupe.setAttribute("aria-label", dit ? `${nom}, ${dit}` : nom);
      etat.textContent = dit;
    }

    if (pannes.length === 0) {
      resume.textContent = "Cliquez un équipement ou un câble pour le mettre en panne.";
      tiroir.replaceChildren(el("p", {}, "Essayez FW-1 : le second pare-feu prend le relais. Puis SW-Core, et comptez."), raccourcis());
      annonce.textContent = "";
      return;
    }
    const noms = pannes.map((id) => nomDe.get(id));
    const n = s.coupes.length;
    const coupes = n === 0 ? "rien n'est coupé" : `${pluriel(n, "équipement coupé", "équipements coupés")}`;
    resume.replaceChildren(el("b", {}, "Simulation. "), `${liste(noms)} en panne, ${coupes}, ${pluriel(s.relayes.length, "relayé")}`);
    annonce.textContent = `${liste(noms)} en panne : ${coupes}, ${pluriel(s.relayes.length, "relayé")}.`;
    tiroir.replaceChildren(
      el(
        "ul",
        { class: "tombes" },
        ...pannes.map((id) =>
          el("li", {}, el("b", {}, nomDe.get(id)), el("button", { type: "button", class: "lien", "aria-label": `Remettre ${nomDe.get(id)} en service`, onclick: () => ((pannes = pannes.filter((p) => p !== id)), dessiner(), zone.querySelector(".tombes button, .raccourcis button")?.focus()) }, "Remettre")),
        ),
      ),
      el("h4", {}, "Ce que cela coupe"),
      el(
        "ul",
        { class: "cartes" },
        n === 0
          ? carte(0, "Rien n'est coupé", [el("p", {}, "Chaque équipement garde un chemin vers Internet : la redondance tient.")])
          : carte(n, `${liste(s.coupes.map((id) => nomDe.get(id)))} ${n > 1 ? "perdent leur" : "perd son"} chemin vers Internet`, [], "grave"),
      ),
      el("h4", {}, "Le relais"),
      s.relayes.length > 0 ? el("ul", { class: "cartes" }, ...cartesDuRelais(s)) : el("p", {}, "Personne n'est relayé : aucun chemin ne change."),
      raccourcis(),
    );
  }

  /** Ce que Maj+clic fait sur un ordinateur, à portée de doigt : le second pare-feu en plus du premier. */
  function raccourcis() {
    const essais = [
      ["FW-1", ["fw1"]],
      ["Les deux pare-feu", ["fw1", "fw2"]],
      ["Un câble d'étage", ["c-etage"]],
    ];
    const memes = (ids) => ids.length === pannes.length && ids.every((id) => pannes.includes(id));
    return el(
      "div",
      { class: "raccourcis", role: "group", "aria-label": "Mettre en panne" },
      ...essais.map(([nom, ids]) =>
        el("button", {
          type: "button",
          class: "bouton petit",
          "aria-pressed": String(memes(ids)),
          onclick: () => {
            pannes = ids;
            dessiner();
            [...zone.querySelectorAll(".raccourcis button")].find((b) => b.textContent === nom)?.focus({ preventScroll: true });
          },
        }, nom),
      ),
    );
  }

  const { points, sansEffet } = pointsUniques(SCHEMA);
  uniques.replaceChildren(
    ...points.map((p) =>
      el("li", {}, el("button", { type: "button", class: "lien", title: `Mettre ${p.nom} en panne`, onclick: () => ((pannes = [p.id]), dessiner()) }, p.nom), el("span", {}, pluriel(p.coupes, "équipement"))),
    ),
    el("li", { class: "sans-effet" }, `${pluriel(sansEffet, "autre équipement", "autres équipements")} : rien n'est coupé.`),
  );
  dessiner();
}
