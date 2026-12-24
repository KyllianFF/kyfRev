// La simulation « Réviser » : les trous d'une fiche, la réponse comparée, l'indice, puis l'étape qui avance ou recule.
import { aujourdhui, court, iso, libelle, SEQUENCE, valider } from "./logique/calendrier.js";
import { ecrit, indice, PARTS } from "./logique/indice.js";
import { comparer, phrase, phraseLue } from "./logique/reponse.js";
import { el, pluriel } from "./outils.js";
import { monterRegle } from "./regle.js";

export function monterReviser(fiche) {
  const chercher = (nom) => fiche.querySelector(`[data-${nom}]`);
  const geste = (nom) => fiche.querySelector(`[data-geste="${nom}"]`);
  const annonce = document.querySelector("[data-annonce]");
  const [bulle, verdicts, compte] = [chercher("bulle"), chercher("verdicts"), chercher("compte")];
  const [frise, attendue, decision, suite, message] = [chercher("frise"), chercher("attendue"), chercher("decision"), chercher("suite"), chercher("message")];
  const regle = monterRegle(document.querySelector("[data-regle]"));

  const trous = [...fiche.querySelectorAll("[data-trou]")].map((origine, rang) => {
    const place = el("span", { class: "place" });
    origine.replaceWith(place);
    return { rang, attendu: origine.textContent, passage: origine.localName === "mark", place };
  });

  let cycle;
  let jour;
  let faites;
  let actif;

  // Les trous

  const champ = () => trous[actif]?.place.querySelector("input") ?? null;
  const nomDuTrou = (trou) => `Trou ${trou.rang + 1} sur ${trous.length}`;
  const suivant = (depuis) => {
    const ordre = [...trous.slice(depuis + 1), ...trous.slice(0, depuis + 1)];
    return ordre.find((trou) => !trou.vu)?.rang ?? null;
  };

  function dessinerTrou(trou) {
    if (trou.vu) {
      trou.place.replaceChildren(el(trou.passage ? "mark" : "strong", { class: "trouve" }, trou.attendu));
      return;
    }
    const largeur = `${Math.max(trou.attendu.length * 0.56 + 1.4, 6)}em`;
    if (trou.rang === actif && trou.champ) {
      const saisie = el("input", {
        type: "text",
        class: "trou-champ",
        "aria-label": `${nomDuTrou(trou)}, votre réponse${trou.palier >= 0 ? ", avec l'indice" : ""}`,
        "aria-describedby": "aide-trou",
        autocomplete: "off",
        autocapitalize: "off",
        autocorrect: "off",
        spellcheck: "false",
        enterkeyhint: "done",
        onkeydown: (evenement) => {
          if (evenement.key === "Enter") {
            evenement.preventDefault();
            verifier(true);
          } else if (evenement.key === "Escape") {
            evenement.preventDefault();
            if (trou.palier >= 0) montrer(trou, true);
            else choisir(trou.rang, { ecrire: false, viser: true });
          } else if (evenement.key === "ArrowDown" && trou.palier >= 0) {
            evenement.preventDefault();
            plusDIndice();
          }
        },
        oninput: nommerVerifier,
      });
      saisie.style.width = largeur;
      trou.place.replaceChildren(saisie);
      return;
    }
    const bouton = el("button", {
      type: "button",
      class: `trou${trou.passage ? " passage" : ""}`,
      "aria-label": `${nomDuTrou(trou)}, masqué`,
      "aria-current": trou.rang === actif ? "true" : null,
      onclick: () => choisir(trou.rang, { ecrire: true, viser: true }),
    });
    bouton.style.width = largeur;
    trou.place.replaceChildren(bouton);
  }

  function choisir(rang, { ecrire, viser }) {
    const avant = actif;
    actif = rang;
    if (avant !== null && avant !== undefined && avant !== rang) dessinerTrou(trous[avant]);
    if (rang !== null) {
      trous[rang].champ = ecrire;
      dessinerTrou(trous[rang]);
    }
    dessinerBulle();
    if (!viser) return;
    if (rang === null) geste("valider").focus();
    else trous[rang].place.firstElementChild.focus({ preventScroll: false });
  }

  function montrer(trou, viser) {
    trou.vu = true;
    dessinerTrou(trou);
    dessinerVerdicts();
    choisir(suivant(trou.rang), { ecrire: true, viser });
    dessinerCompte();
  }

  function verifier(viser) {
    const trou = trous[actif];
    const saisie = champ()?.value ?? "";
    if (saisie.trim()) {
      trou.tape = saisie;
      trou.resultat = comparer(trou.attendu, saisie);
      annonce.textContent = phraseLue(trou.resultat, trou.attendu, saisie);
    } else {
      annonce.textContent = `Affiché : ${trou.attendu}.`;
    }
    montrer(trou, viser);
  }

  function direSur() {
    const trou = trous[actif];
    trou.confiance = "sûr";
    annonce.textContent = `Affiché : ${trou.attendu}. Noté : sûr.`;
    montrer(trou, true);
  }

  function hesiter() {
    const trou = trous[actif];
    trou.confiance = "hésitant";
    trou.palier = 0;
    choisir(actif, { ecrire: true, viser: true });
    lireIndice(trou);
  }

  function plusDIndice() {
    const trou = trous[actif];
    if (trou.palier === PARTS.length - 1) {
      annonce.textContent = `Affiché : ${trou.attendu}.`;
      montrer(trou, true);
      return;
    }
    trou.palier++;
    dessinerBulle();
    lireIndice(trou);
    champ()?.focus();
  }

  const lettresDe = (trou) => indice(trou.attendu, `trou:${trou.rang}`, iso(jour), trou.palier);
  const lireIndice = (trou) => {
    annonce.textContent = `Indice ${trou.palier + 1} sur ${PARTS.length} : ${ecrit(lettresDe(trou))}, un trait par lettre cachée.`;
  };

  // La bulle

  const bouton = (texte, onclick, { touche, plein = false } = {}) =>
    el("button", { type: "button", class: `bouton${plein ? " plein" : ""}`, onclick }, texte, touche ? el("kbd", { "aria-hidden": "true" }, touche) : null);

  function nommerVerifier() {
    const verifie = bulle.querySelector("[data-verifier]");
    if (!verifie) return;
    // Tant que rien n'est tapé, ce bouton donne la réponse : il ne se met en avant que pour comparer.
    const tape = Boolean(champ()?.value.trim());
    verifie.textContent = tape ? "Comparer" : "Afficher";
    verifie.classList.toggle("plein", tape);
  }

  function dessinerBulle() {
    const trou = trous[actif];
    bulle.hidden = !trou;
    if (!trou) return;
    const verifie = el("button", { type: "button", class: "bouton", "data-verifier": true, onclick: () => verifier(true) }, "Afficher");
    if (trou.palier >= 0) {
      const cases = lettresDe(trou).map((s) => el("span", { class: !s.lettre ? "blanc" : s.vu ? "lettre" : "lettre vide" }, s.vu ? s.signe : ""));
      const dernier = trou.palier === PARTS.length - 1;
      bulle.replaceChildren(
        el("p", { class: "bulle-titre" }, "Un indice, puis votre réponse"),
        el("div", { class: "indice", "aria-hidden": "true" }, ...cases),
        el("div", { class: "choix" }, verifie, bouton(dernier ? "Voir" : "Plus d'indice", plusDIndice, { touche: dernier ? null : "↓" })),
        el("p", { class: "bulle-aide", id: "aide-trou" }, `Palier ${trou.palier + 1} sur ${PARTS.length}, noté «\u00a0hésitant\u00a0». Entrée : vérifier.`),
      );
    } else {
      bulle.replaceChildren(
        el("p", { class: "bulle-aide", id: "aide-trou" }, trou.champ ? "Tapez le mot, puis Entrée. Ou dites où vous en êtes\u00a0: «\u00a0Hésitant\u00a0» donne un indice." : "Avant de voir, vous êtes\u00a0: «\u00a0Hésitant\u00a0» donne un indice."),
        el(
          "div",
          { class: "choix" },
          bouton("Sûr", direSur, { touche: "1" }),
          bouton("Hésitant", hesiter, { touche: "2" }),
          trou.champ ? verifie : bouton("L'écrire", () => choisir(actif, { ecrire: true, viser: true }), { touche: "O" }),
        ),
      );
    }
    nommerVerifier();
  }

  function dessinerVerdicts() {
    verdicts.replaceChildren(
      ...trous
        .filter((trou) => trou.resultat || (trou.vu && trou.confiance))
        .map((trou) => {
          if (!trou.resultat) {
            return el("li", { class: "note" }, el("span", { class: "signe", "aria-hidden": "true" }, String(trou.rang + 1)), el("span", {}, el("b", {}, `Noté : ${trou.confiance}`), `. La réponse était «\u00a0${trou.attendu}\u00a0».`));
          }
          const lu = trou.accepte ? { signe: "✓", libelle: "Retrouvé", avant: "compté comme retrouvé ; tapé «\u00a0", apres: "\u00a0»." } : phrase(trou.resultat);
          const verdict = trou.accepte ? "identique" : trou.resultat.verdict;
          const morceaux = trou.accepte ? [trou.tape.trim()] : trou.resultat.morceaux.map((m) => (m.marque ? el(m.marque === "trop" ? "del" : "ins", {}, m.texte) : m.texte));
          return el(
            "li",
            { class: verdict },
            el("span", { class: "signe", "aria-hidden": "true" }, lu.signe),
            el("span", {}, el("b", {}, lu.libelle), `${trou.confiance ? `, noté ${trou.confiance}` : ""} : ${lu.avant}`, ...morceaux, lu.apres),
            verdict === "different"
              ? el("button", {
                  type: "button",
                  class: "lien",
                  onclick: () => {
                    trou.accepte = true;
                    dessinerVerdicts();
                    dessinerCompte();
                    annonce.textContent = "Compté comme retrouvé.";
                    (champ() ?? geste("valider")).focus();
                  },
                }, "Je l'avais quand même")
              : null,
          );
        }),
    );
  }

  function resume() {
    const comptes = { identique: 0, presque: 0, different: 0, accepte: 0 };
    for (const trou of trous) if (trou.resultat) comptes[trou.accepte ? "accepte" : trou.resultat.verdict]++;
    return [
      comptes.identique && pluriel(comptes.identique, "identique"),
      comptes.presque && `${comptes.presque} presque`,
      comptes.different && pluriel(comptes.different, "différent"),
      comptes.accepte && pluriel(comptes.accepte, "compté retrouvé", "comptés retrouvés"),
    ]
      .filter(Boolean)
      .join(", ");
  }

  function dessinerCompte() {
    const vus = trous.filter((trou) => trou.vu).length;
    compte.textContent = `Texte à trous : ${vus} sur ${trous.length} ${vus > 1 ? "affichés" : "affiché"}.`;
    geste("afficher").disabled = vus === trous.length;
    geste("remasquer").disabled = vus === 0;
    dessinerAttendue();
  }

  function masquer({ viser = false } = {}) {
    for (const trou of trous) Object.assign(trou, { vu: false, champ: false, tape: "", resultat: null, accepte: false, confiance: null, palier: -1 });
    actif = null;
    trous.forEach(dessinerTrou);
    dessinerVerdicts();
    choisir(0, { ecrire: true, viser });
    dessinerCompte();
  }

  // Les étapes

  function dessinerAttendue() {
    const quand = cycle.echeance === jour ? "prévue aujourd'hui" : `prévue ${court(cycle.echeance)}`;
    const ecart = `${pluriel(SEQUENCE[cycle.etape], "jour")} après la révision précédente`;
    const dit = resume();
    attendue.replaceChildren(el("b", {}, `Étape attendue : ${libelle(cycle.etape)}`), el("span", {}, `${quand}, ${ecart}`), dit ? el("span", {}, dit) : "");
  }

  function dessinerEtapes(archivee = false) {
    frise.replaceChildren(
      ...SEQUENCE.map((_, etape) => {
        const etat = archivee || etape < cycle.etape ? "faite" : etape === cycle.etape ? "attendue" : "a-venir";
        const dit = { faite: "validée", attendue: "étape attendue", "a-venir": "à venir" }[etat];
        return el("li", { class: etat }, el("i", { "aria-hidden": "true" }), libelle(etape), el("span", { class: "cache" }, ` : ${dit}`));
      }),
    );
    if (!archivee) dessinerAttendue();
    geste("valider").textContent = `Valider la révision ${libelle(cycle.etape)}`;
    regle.montrer({ jour, faites, cycle, archivee });
  }

  function decider(oubli) {
    const etape = libelle(cycle.etape);
    faites.push({ jour, etape: cycle.etape, oubli });
    const apres = valider(cycle, jour, { oubli });
    if (apres.archivee) {
      message.textContent = `${etape} validée : cycle terminé. La fiche est archivée ; un rappel de consolidation viendra dans deux mois.`;
      geste("avancer").textContent = "Recommencer la simulation";
      attendue.replaceChildren(el("b", {}, "Fiche archivée"));
    } else {
      cycle = apres;
      const [prochaine, date] = [libelle(cycle.etape), court(cycle.echeance)];
      message.textContent = oubli ? `${etape} revue, oubli noté. Elle reviendra à l'étape ${prochaine}, ${date}` : `${etape} validée. Prochaine étape : ${prochaine}, ${date}`;
      if (!message.textContent.endsWith(".")) message.textContent += ".";
      geste("avancer").textContent = `Passer au ${date}`;
    }
    dessinerEtapes(Boolean(apres.archivee));
    fiche.classList.add("revisee");
    bulle.hidden = true;
    decision.hidden = true;
    suite.hidden = false;
    suite.focus({ preventScroll: true });
    annonce.textContent = message.textContent;
    suite.dataset.fin = apres.archivee ? "oui" : "";
  }

  function avancer() {
    if (suite.dataset.fin) {
      commencer();
    } else {
      jour = cycle.echeance;
      dessinerEtapes();
    }
    fiche.classList.remove("revisee");
    suite.hidden = true;
    decision.hidden = false;
    masquer({ viser: true });
    annonce.textContent = `Nous sommes le ${court(jour)}. La fiche est de nouveau masquée, étape ${libelle(cycle.etape)}.`;
  }

  /** La fiche a quatre jours : J0 et J1 sont faites, J3 est pour aujourd'hui. */
  function commencer() {
    jour = aujourdhui();
    const debut = jour - SEQUENCE[1] - SEQUENCE[2];
    faites = [
      { jour: debut, etape: 0, oubli: false },
      { jour: debut + 1, etape: 1, oubli: false },
    ];
    cycle = { debut, etape: 2, derniere: debut + 1, echeance: jour };
    dessinerEtapes();
  }

  geste("valider").addEventListener("click", () => decider(false));
  geste("oublie").addEventListener("click", () => decider(true));
  geste("avancer").addEventListener("click", avancer);
  geste("remasquer").addEventListener("click", () => masquer({ viser: true }));
  geste("afficher").addEventListener("click", () => {
    for (const trou of trous) {
      trou.vu = true;
      dessinerTrou(trou);
    }
    dessinerVerdicts();
    choisir(null, { viser: true });
    dessinerCompte();
  });
  // Les touches de l'application, dès que l'on n'est pas en train d'écrire.
  fiche.addEventListener("keydown", (evenement) => {
    if (evenement.target.localName === "input" || evenement.ctrlKey || evenement.altKey || evenement.metaKey || actif === null || !decision.checkVisibility()) return;
    const action = { 1: direSur, 2: hesiter, o: () => choisir(actif, { ecrire: true, viser: true }) }[evenement.key.toLowerCase()];
    if (!action || trous[actif].palier >= 0) return;
    evenement.preventDefault();
    action();
  });

  commencer();
  masquer();
}

