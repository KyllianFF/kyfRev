// La simulation « Écrire » : la barre de la fiche, le ruban, la feuille, le plan et les passages de kyfRev, sur une vraie
// petite fiche. Le navigateur ne met rien en forme lui-même : chaque geste change des données (logique/mise-en-forme.js), et
// la feuille se redessine d'après elles. Rien n'est enregistré, rien ne quitte la page.
import { creerBulle, griser } from "./ecrire-bulle.js";
import { creerContexte } from "./ecrire-contexte.js";
import { dessiner, elementDe, enElement, fondre, lireSelection, poserSelection, rectangleDe } from "./ecrire-feuille.js";
import { icone } from "./ecrire-icones.js";
import { barreAuClavier, menu } from "./ecrire-menus.js";
import { CASSES } from "./logique/casse.js";
import { FICHE, PASSAGES } from "./logique/fiche-exemple.js";
import { creerHistorique } from "./logique/historique.js";
import { ecrire, gras, lire, texteDe } from "./logique/markdown.js";
import { menuFeuille, menuLecture, menuMarkdown, menuPassage } from "./logique/menus-fiche.js";
import * as gestes from "./logique/mise-en-forme.js";
import * as signes from "./logique/signes.js";
import { versFeuille, versMarkdown } from "./logique/vues.js";
import { el, pluriel } from "./outils.js";

const STYLES = ["Texte normal", "Titre 1", "Titre 2", "Titre 3", "Titre 4"];
const COULEURS = [
  ["Rouge", "#d0021b"],
  ["Orange", "#b85c00"],
  ["Or", "#8a7300"],
  ["Vert", "#2e7d32"],
  ["Émeraude", "#00796b"],
  ["Cyan", "#00708c"],
  ["Bleu", "#1565c0"],
  ["Indigo", "#4338ca"],
  ["Violet", "#7b1fa2"],
  ["Rose", "#c2185b"],
  ["Brun", "#6d4c41"],
  ["Gris", "#616161"],
];
const MARQUES = { gras: "Gras (Ctrl+B)", italique: "Italique (Ctrl+I)", souligne: "Souligné (Ctrl+U)", barre: "Barré", exposant: "Exposant", indice: "Indice", code: "Code dans le texte" };
const LISTES = { puces: "Liste à puces", numeros: "Liste numérotée", taches: "Liste de tâches", citation: "Citation" };
const ALIGNEMENTS = { gauche: ["left", "Aligner à gauche"], centrer: ["center", "Centrer"], droite: ["right", "Aligner à droite"], justifier: ["justify", "Justifier"] };
const TABLEAU = {
  "ligne-avant": "Ligne au-dessus",
  "ligne-apres": "Ligne en dessous",
  "ligne-moins": "Retirer la ligne",
  "colonne-avant": "Colonne à gauche",
  "colonne-apres": "Colonne à droite",
  "colonne-moins": "Retirer la colonne",
  "tableau-moins": "Retirer le tableau",
};
/** La touche des raccourcis : ⌘ sur un Mac. */
const TOUCHE = /Mac|iPhone|iPad/.test(navigator.platform) ? "⌘" : "Ctrl+";
const NOM_COURT = (nom) => nom.replace(/ \(.*\)$/, "");

/** Les largeurs, en pixels, où l'éditeur change de forme : comme dans l'application, c'est la sienne qui compte. */
const ETROIT = 600;
const RUBAN = 760;
const LARGE = 1000;
const UNE_RANGEE = 1160;

export function monterEcrire(atelier) {
  let unites = gestes.finir(lire(FICHE));
  let sel = gestes.curseur({ u: 0, o: 0 });
  let texte = FICHE;
  let attente = null;
  let vue = "feuille";
  let mode = "ecrire";
  let forme = "";
  let vus = new Set();
  /** Le passage que le clic droit vient d'afficher. */
  let montre = null;
  const panneaux = { plan: false, passages: false };
  const deDepart = new Set(trous().map((t) => t.texte));
  const historique = creerHistorique(tel());
  const suivis = [];
  const bulle = creerBulle(atelier);
  const contexte = creerContexte(atelier);

  function tel() {
    return { unites, sel, texte, source: null };
  }

  // --- Les gestes ------------------------------------------------------------

  /** Le doc change : il se garde, se redessine, et l'enregistrement repart. */
  function appliquer(suivant, { suite = null, garde = null } = {}) {
    const change = suivant.unites !== unites;
    ({ unites, sel } = suivant);
    attente = garde;
    if (change) {
      texte = ecrire(unites);
      historique.noter(tel(), { suite });
      signalerModifie();
    }
    montrerFeuille();
  }

  const selectionSource = () => ({ texte: source.value, de: source.selectionStart, a: source.selectionEnd });
  function appliquerSource(suivant, { suite = null, ecrit = false } = {}) {
    const change = suivant.texte !== texte;
    texte = suivant.texte;
    if (!ecrit) source.value = texte;
    source.setSelectionRange(suivant.de, suivant.a);
    suivreSource();
    if (change) {
      historique.noter({ ...tel(), source: { de: suivant.de, a: suivant.a } }, { suite });
      signalerModifie();
    }
    ajusterSource();
    rafraichir();
  }
  function suivreSource() {
    ({ unites, sel } = versFeuille(source.value, source.selectionStart, source.selectionEnd));
  }

  /** Un geste du ruban, dans la vue où l'on écrit : la feuille, ou le Markdown. */
  function agir(dansLaFeuille, dansLeMarkdown) {
    if (vue === "markdown") appliquerSource(dansLeMarkdown(selectionSource()));
    else appliquer(dansLaFeuille({ unites, sel }));
  }
  /** Une marque sans sélection attend le prochain caractère. */
  function marquer(cle, valeur, dansLeMarkdown) {
    if (vue === "feuille" && gestes.estVide(sel)) {
      const marques = attente ?? gestes.marquesIci({ unites, sel });
      attente = gestes.basculer(marques, cle, valeur === undefined ? !marques[cle] : valeur);
      rafraichir();
    } else agir((doc) => gestes.marquer(doc, cle, valeur === undefined ? !gestes.etat(doc).marques[cle] : valeur), dansLeMarkdown);
  }
  function dimensionner(voulu) {
    const ici = gestes.etat({ unites, sel }, attente).points;
    const points = voulu.points ?? gestes.pasDeTaille(ici, voulu.pas);
    const em = gestes.tailleIci({ unites, sel }, points);
    if (vue === "feuille" && gestes.estVide(sel)) marquer("taille", em ?? null);
    else agir((doc) => gestes.dimensionner(doc, voulu), (e) => signes.styliser(e, "font-size", em));
  }
  const revenir = (sens) => {
    const avant = sens < 0 ? historique.annuler() : historique.retablir();
    if (!avant) return;
    ({ unites, sel, texte } = avant);
    attente = null;
    signalerModifie();
    if (vue === "markdown") {
      source.value = texte;
      const { de, a } = avant.source ?? versMarkdown({ unites, sel }, texte);
      source.setSelectionRange(de, a);
      ajusterSource();
      rafraichir();
    } else montrerFeuille();
    dire(sens < 0 ? "Annulé." : "Rétabli.");
  };

  const ACTIONS = {
    annuler: () => revenir(-1),
    retablir: () => revenir(1),
    citation: () => agir(gestes.citer, signes.citer),
    ligne: () => agir(gestes.insererLigne, (e) => signes.inserer(e, "---")),
    plus: () => dimensionner({ pas: 1 }),
    moins: () => dimensionner({ pas: -1 }),
  };
  for (const cle of Object.keys(MARQUES)) ACTIONS[cle] = () => marquer(cle, undefined, (e) => signes.marquer(e, cle));
  for (const cle of ["puces", "numeros", "taches"]) ACTIONS[cle] = () => agir((doc) => gestes.lister(doc, cle), (e) => signes.lister(e, cle));
  for (const [cle, [valeur]] of Object.entries(ALIGNEMENTS)) ACTIONS[cle] = () => agir((doc) => gestes.aligner(doc, valeur), (e) => signes.aligner(e, valeur));
  for (const cle of Object.keys(TABLEAU)) ACTIONS[cle] = () => agir((doc) => gestes.changerTableau(doc, cle), (e) => e);
  ACTIONS["lien-moins"] = () => appliquer(gestes.retirerLien({ unites, sel }));
  ACTIONS["bloc-moins"] = () => appliquer(gestes.retirerBloc({ unites, sel }));
  ACTIONS["forme-moins"] = () => {
    if (!gestes.estVide(sel)) return appliquer(gestes.effacerForme({ unites, sel }));
    attente = gestes.nettoyer(attente ?? gestes.marquesIci({ unites, sel }));
    rafraichir();
  };

  /** Après un bouton cliqué, on continue d'écrire ; choisi au clavier, le bouton garde la main. */
  const reprendre = () => {
    if (!sansClavier()) (vue === "markdown" ? source : feuille).focus({ preventScroll: true });
  };
  /** Au doigt, le volet ouvert prend la place du clavier de l'écran : la feuille le retrouve quand on la touche. */
  const sansClavier = () => atelier.dataset.ruban === "court" && ruban.classList.contains("ouvert") && matchMedia("(pointer: coarse)").matches;
  function lancer(cle, auClavier, bouton) {
    if (bouton?.getAttribute("aria-disabled") === "true") return;
    if (!auClavier) reprendre();
    ACTIONS[cle]();
    if (auClavier) bouton.focus({ preventScroll: true });
  }

  // --- Les boutons du ruban --------------------------------------------------

  const suivre = (bouton, regard) => {
    suivis.push([bouton, regard]);
    return bouton;
  };
  const sansTexte = (e) => e.brut;
  const horsParagraphe = (e) => e.brut || e.tableau;
  const boutonNu = (nom, classe, ...contenu) => el("button", { type: "button", class: classe, "aria-label": nom, title: nom }, ...contenu);

  /** Un outil : une icône, un nom, et ce qui l'allume ou l'éteint. */
  function outil(cle, { grand = false, nom: nomme } = {}) {
    const nom = nomme ?? MARQUES[cle] ?? LISTES[cle] ?? ALIGNEMENTS[cle]?.[1] ?? TABLEAU[cle] ?? { annuler: "Annuler (Ctrl+Z)", retablir: "Rétablir (Ctrl+Y)", plus: "Agrandir le texte", moins: "Réduire le texte", ligne: "Ligne" }[cle];
    const lettres = { plus: "A+", moins: "A−" }[cle];
    const dessin = lettres ? el("span", { "aria-hidden": "true" }, lettres) : icone(cle);
    const bouton = boutonNu(nom, grand ? "ed-outil grand" : "ed-outil", dessin, grand ? el("span", { "aria-hidden": "true" }, nom) : null);
    bouton.addEventListener("click", ({ detail }) => lancer(cle, detail === 0, bouton));
    return suivre(bouton, (e) => {
      if (cle === "annuler") return { inactif: !historique.peutAnnuler };
      if (cle === "retablir") return { inactif: !historique.peutRetablir };
      if (MARQUES[cle]) return { allume: Boolean(e.marques[cle]), inactif: sansTexte(e) };
      if (LISTES[cle]) return { allume: e[cle], inactif: horsParagraphe(e) };
      if (ALIGNEMENTS[cle]) return { allume: e.align === ALIGNEMENTS[cle][0], inactif: sansTexte(e) || (cle === "justifier" && e.tableau) };
      if (cle === "plus" || cle === "moins") return { inactif: sansTexte(e) };
      return {};
    });
  }

  /**
   * Un outil que seule l'application fait marcher : il se lit, grisé, et sa bulle le dit. `allume` : le réglage de départ.
   * `inactif(etat)` : l'application le grise aussi, ici.
   */
  function outilApp(nom, contenu, { classe = "ed-outil", allume, inactif = () => false } = {}) {
    const bouton = el("button", { type: "button", class: classe, "aria-label": nom }, ...[contenu].flat().map((c) => (typeof c === "string" ? el("span", {}, c) : c)));
    return suivre(bouton, (e) => ({ allume, inactif: inactif(e), app: nom }));
  }
  const grandApp = (nom, dessin, aide = nom, menu = false) =>
    outilApp(aide, [icone(dessin), el("span", { "aria-hidden": "true" }, nom, menu ? icone("chevron", 14) : null)], { classe: "ed-outil grand" });
  const petitApp = (nom, dessin, options) => outilApp(nom, icone(dessin), options);

  const apresMenu = (auClavier) => {
    reprendre();
    if (auClavier && vue === "feuille") poserSelection(feuille, sel);
  };
  function menuStyle(court = false) {
    const nom = el("span");
    const bouton = boutonNu("Style du paragraphe", "ed-outil ed-style", nom, icone("chevron", 16));
    suivre(bouton, (e) => {
      const style = STYLES[e.niveau] ?? `Titre ${e.niveau}`;
      nom.textContent = court && e.niveau === 0 ? "Texte" : style;
      bouton.setAttribute("aria-label", `Style du paragraphe : ${style}`);
      return { inactif: horsParagraphe(e) };
    });
    return menu(bouton, {
      nom: "Style du paragraphe",
      classe: "ed-styles",
      choix: () => STYLES.map((style, valeur) => ({ nom: style, valeur, coche: etat().niveau === valeur, classe: valeur ? `ed-t${valeur}` : null })),
      auChoix: (valeur, auClavier) => {
        apresMenu(auClavier);
        agir((doc) => gestes.styler(doc, valeur), (e) => signes.styler(e, valeur));
      },
    });
  }
  function menuTaille() {
    const nom = el("span");
    const bouton = boutonNu("Taille de la police", "ed-outil ed-large", nom, icone("chevron", 16));
    suivre(bouton, (e) => {
      nom.textContent = String(e.points);
      bouton.setAttribute("aria-label", `Taille de la police : ${e.points}`);
      return { inactif: sansTexte(e) };
    });
    return menu(bouton, {
      nom: "Taille de la police",
      choix: () => gestes.TAILLES.map((points) => ({ nom: points === 12 ? "12 (normale)" : String(points), valeur: points, coche: etat().points === points })),
      auChoix: (points, auClavier) => {
        apresMenu(auClavier);
        dimensionner({ points });
      },
    });
  }
  function menuCouleur() {
    const trait = el("span", { class: "ed-trait ed-couleur", "aria-hidden": "true" });
    const bouton = boutonNu("Couleur du texte", "ed-outil ed-large", el("span", { class: "ed-a", "aria-hidden": "true" }, "A", trait), icone("chevron", 16));
    suivre(bouton, (e) => {
      trait.style.setProperty("--couleur", e.marques.couleur ?? "");
      trait.classList.toggle("ed-couleur", Boolean(e.marques.couleur));
      return { inactif: sansTexte(e) };
    });
    return menu(bouton, {
      nom: "Couleur du texte",
      classe: "ed-couleurs",
      colonnes: () => 6,
      choix: () => {
        const ici = etat().marques.couleur;
        const pastilles = COULEURS.map(([nom, valeur]) => {
          const pastille = el("span", { class: "ed-couleur", "aria-hidden": "true" });
          pastille.style.setProperty("--couleur", valeur);
          return { nom, valeur, coche: ici === valeur, contenu: pastille };
        });
        return [...pastilles, { nom: "Automatique", valeur: null, coche: !ici, classe: "ed-toute" }, { nom: "Autre couleur (#rrggbb)", app: true, classe: "ed-toute" }];
      },
      auChoix: (valeur, auClavier) => {
        apresMenu(auClavier);
        marquer("couleur", valeur, (e) => signes.styliser(e, "color", valeur));
      },
    });
  }
  function menuCasse() {
    const bouton = boutonNu("Modifier la casse (Maj+F3 : la suivante)", "ed-outil ed-large", el("span", { "aria-hidden": "true" }, "Aa"), icone("chevron", 16));
    suivre(bouton, (e) => ({ inactif: sansTexte(e) }));
    return menu(bouton, {
      nom: "Modifier la casse",
      choix: () => CASSES.map(([valeur, nom]) => ({ nom, valeur })),
      auChoix: (casse, auClavier) => {
        apresMenu(auClavier);
        agir((doc) => gestes.ecrireCasse(doc, casse), (e) => signes.ecrireCasse(e, casse));
      },
    });
  }
  function menuTableau() {
    const cote = () => (forme === "etroit" ? 6 : 8);
    const nom = (colonnes, lignes) => `${pluriel(colonnes, "colonne")} × ${pluriel(lignes, "ligne")}`;
    const bouton = boutonNu("Tableau", "ed-outil grand", icone("tableau"), el("span", { "aria-hidden": "true" }, "Tableau"));
    suivre(bouton, (e) => ({ inactif: vue === "markdown" && e.tableau }));
    return menu(bouton, {
      nom: "Taille du tableau : flèches pour choisir, Entrée pour insérer",
      classe: "ed-tailles",
      colonnes: cote,
      depart: () => 2 * cote() + 2,
      choix: () => Array.from({ length: cote() ** 2 }, (_, i) => [(i % cote()) + 1, Math.floor(i / cote()) + 1]).map((valeur) => ({ nom: nom(...valeur), valeur, contenu: "" })),
      survol: (boite, entrees, rang) => {
        const n = cote();
        entrees.forEach((e, i) => e.classList.toggle("pris", i % n <= rang % n && Math.floor(i / n) <= Math.floor(rang / n)));
        boite.dataset.taille = nom((rang % n) + 1, Math.floor(rang / n) + 1);
      },
      auChoix: ([colonnes, lignes], auClavier) => {
        apresMenu(auClavier);
        agir((doc) => gestes.insererTableau(doc, lignes, colonnes), (e) => signes.inserer(e, signes.tableau(lignes, colonnes)));
        dire(`Tableau inséré : ${nom(colonnes, Math.max(2, lignes))}.`);
      },
    });
  }

  const vignette = (theme) => el("span", { class: `ed-theme ${theme}`, "aria-hidden": "true" });
  const enFeuille = { inactif: () => true };
  const trait = () => el("span", { class: "ed-filet", "aria-hidden": "true" });

  const groupe = (nom, ...rangees) => el("div", { class: "ed-groupe", role: "group", "aria-label": nom }, el("div", { class: "ed-rangees" }, ...rangees.map((r) => el("div", { class: "ed-rangee" }, ...r))), el("span", { class: "ed-nom", "aria-hidden": "true" }, nom));

  const ONGLETS = {
    accueil: [
      "Accueil",
      groupe("Historique", [outil("annuler"), outil("retablir")]),
      groupe("Style", [menuStyle()]),
      groupe("Police", [menuTaille(), outil("plus"), outil("moins"), menuCouleur(), menuCasse()], Object.keys(MARQUES).map((cle) => outil(cle))),
      groupe(
        "Paragraphe",
        [
          outil("puces"),
          outil("numeros"),
          petitApp("À réviser dans l'ordre : en révision, la liste numérotée se retrouve élément par élément, celui d'avant en vue", "dans-l-ordre", { inactif: (e) => !e.numeros }),
          outil("taches"),
          outil("citation"),
        ],         Object.keys(ALIGNEMENTS).map((cle) => outil(cle)),
      ),
    ],
    insertion: [
      "Insertion",
      groupe("Blocs", [menuTableau(), grandApp("Code", "code")]),
      groupe("Illustrations", [grandApp("Schéma", "schema"), grandApp("Graphique", "graphique"), grandApp("Réseau", "reseau"), grandApp("Diagramme", "diagramme")]),
      groupe("Liens et médias", [grandApp("Lien", "lien"), grandApp("Images", "images")]),
      groupe("Autres", [grandApp("Formule", "formule"), outil("ligne", { grand: true })]),
      groupe("Révision", [grandApp("Exercice", "exercice", "Insérer un exercice : un énoncé neuf à chaque révision", true)]),
    ],
    page: [
      "Mise en page",
      groupe("Feuille", [petitApp("Feuille sans fin", "sans-fin", { allume: true }), petitApp("A4 (21 × 29,7 cm)", "a4", { allume: false })], [petitApp("A5 (14,8 × 21 cm)", "a5", { allume: false }), petitApp("A6 (10,5 × 14,8 cm)", "a6", { allume: false })]),
      groupe("Orientation", [petitApp("Portrait", "portrait", enFeuille)], [petitApp("Paysage", "paysage", enFeuille)]),
      groupe(
        "Marges",
        [petitApp("Marges étroites (1,27 cm)", "marges-etroites", enFeuille), petitApp("Marges normales (2 cm)", "marges-normales", enFeuille), petitApp("Marges larges (3 cm)", "marges-larges", enFeuille)],
        [
          el("span", { class: "ed-glyphe" }, icone("marges-choisies")),
          outilApp("Réduire les marges", el("span", { "aria-hidden": "true" }, "−"), enFeuille),
          outilApp("Marges sur mesure : 2 centimètres", el("span", { "aria-hidden": "true" }, "2"), { classe: "ed-outil ed-champ", ...enFeuille }),
          outilApp("Agrandir les marges", el("span", { "aria-hidden": "true" }, "+"), enFeuille),
          el("span", { class: "ed-unite", "aria-hidden": "true" }, "cm"),
        ],
      ),
      groupe(
        "Papier",
        [petitApp("Montrer le papier", "papier", { allume: false }), trait(), petitApp("Papier uni", "papier-uni", { allume: true }), petitApp("Petits carreaux (5 mm)", "petits-carreaux", { allume: false }), petitApp("Grands carreaux (réglure Seyès)", "grands-carreaux", { allume: false })],
        [petitApp("Lignes (cahier)", "papier-lignes", { allume: false }), petitApp("Points (5 mm)", "papier-points", { allume: false }), petitApp("Millimétré", "millimetre", { allume: false })],
      ),
      groupe("S'applique", [outilApp("À cette fiche", "À cette fiche", { classe: "ed-outil ed-mots", allume: true })], [outilApp("À toutes les fiches", "À toutes les fiches", { classe: "ed-outil ed-mots", allume: false })]),
    ],
    tableau: [
      "Tableau",
      groupe("En-têtes", [petitApp("Première ligne", "tete-ligne", { allume: true }), petitApp("Première colonne", "tete-colonne", { allume: false })], [petitApp("Dernière ligne", "tete-fin", { allume: false })]),
      groupe("Bandes", [petitApp("Aucune", "bandes-aucune", { allume: true }), petitApp("Lignes", "bandes-lignes", { allume: false })], [petitApp("Colonnes", "bandes-colonnes", { allume: false })]),
      groupe(
        "Traits",
        [petitApp("Tous", "traits-tous", { allume: true }), petitApp("Horizontaux", "traits-horizontaux", { allume: false }), petitApp("Verticaux", "traits-verticaux", { allume: false })],
        [petitApp("Contour", "traits-contour", { allume: false }), petitApp("Sous l'en-tête", "traits-tete", { allume: false }), petitApp("Aucun", "traits-aucun", { allume: false })],
      ),
      groupe(
        "Thème",
        ...[["Sobre", "Forêt", "Ambre"], ["Ardoise", "Prune", "Encre"]].map((noms) => noms.map((nom) => outilApp(nom, vignette(nom.normalize("NFD").replace(/\p{M}/gu, "").toLowerCase()), { allume: nom === "Sobre" }))),
      ),
      groupe(
        "Colonne",
        [outil("gauche", { nom: "Aligner la colonne à gauche" }), outil("centrer", { nom: "Centrer la colonne" }), outil("droite", { nom: "Aligner la colonne à droite" })],
        [petitApp("Cacher en révision", "colonne-cachee", { allume: false }), petitApp("Trier A → Z", "trier")],
      ),
      groupe(
        "Lignes et colonnes",
        ["ligne-avant", "ligne-apres", "ligne-moins", "colonne-avant"].map((cle) => outil(cle)),
        ["colonne-apres", "colonne-moins", "tableau-moins"].map((cle) => outil(cle)),
      ),
      groupe("Largeur", [petitApp("Pleine page", "largeur-page", { allume: true })], [petitApp("Ajustée", "largeur-ajustee", { allume: false })]),
    ],
  };
  let onglet = "accueil";
  const onglets = {};
  const volets = {};
  for (const [cle, [nom, ...groupes]] of Object.entries(ONGLETS)) {
    onglets[cle] = el("button", { type: "button", role: "tab", id: `ed-onglet-${cle}`, "aria-controls": `ed-volet-${cle}`, onclick: () => choisirOnglet(cle) }, nom);
    const barre = el("div", { class: "ed-outils", role: "toolbar", "aria-label": nom }, ...groupes);
    volets[cle] = el("div", { id: `ed-volet-${cle}`, role: "tabpanel", "aria-labelledby": `ed-onglet-${cle}` }, barre);
  }
  const listeOnglets = el("div", { class: "ed-onglets", role: "tablist", "aria-label": "Ruban" }, ...Object.values(onglets));
  const boutonMarkdown = el("button", { type: "button", class: "ed-outil ed-vue", "aria-pressed": "false", onclick: ({ detail }) => basculerVue(detail === 0) }, "Afficher le Markdown");
  const enTete = (nom, ...contenu) => outilApp(nom, contenu, { classe: "ed-outil ed-vue" });
  const boutonApercu = enTete("Aperçu", "Aperçu");
  const actionsDeTete = el("div", { class: "ed-actions", role: "toolbar", "aria-label": "Affichage de la fiche" }, enTete("Assistant", icone("assistant", 18), el("span", { class: "ed-mot-assistant" }, "Assistant")), enTete("Historique", "Historique"), boutonApercu, boutonMarkdown);
  const affichageDuRuban = outilApp("Affichage du ruban", icone("chevron", 16), { classe: "ed-outil ed-replier" });

  // La barre courte des fenêtres étroites : l'essentiel, puis « Mise en forme » pour tout le ruban, et « Affichage ».
  const boutonForme = boutonNu("Mise en forme", "ed-outil", icone("annotation"));
  boutonForme.setAttribute("aria-expanded", "false");
  boutonForme.setAttribute("aria-controls", "ed-ruban-entier");
  boutonForme.addEventListener("click", () => ouvrirVolet(boutonForme.getAttribute("aria-expanded") !== "true"));
  const entreesDesPanneaux = () => [
    { nom: "Plan", valeur: "plan", coche: panneaux.plan, sorte: "menuitemcheckbox" },
    { nom: `Passages · ${PASSAGES.length}`, valeur: "passages", coche: panneaux.passages, sorte: "menuitemcheckbox" },
  ];
  const menuAffichage = (classe, avecMarkdown) =>
    menu(boutonNu("Affichage", `ed-outil ${classe}`, icone("affichage")), {
      nom: "Affichage",
      choix: () => [
        ...(avecMarkdown
          ? [
              { nom: "Historique", app: true },
              { nom: "Afficher le Markdown", valeur: "markdown", coche: vue === "markdown", sorte: "menuitemcheckbox" },
              ...(vue === "markdown" ? [{ nom: "Aperçu", app: true }] : []),
            ]
          : []),
        ...(forme === "etroit" ? entreesDesPanneaux() : []),
      ],
      auChoix: (valeur, auClavier) => (valeur === "markdown" ? basculerVue(auClavier) : ouvrirPanneau(valeur)),
    });
  const seulement = (bouton, classe) => {
    bouton.classList.add(classe);
    return bouton;
  };
  const boutonTableau = boutonNu("Outils du tableau", "ed-outil ed-pousse", icone("tableau"));
  boutonTableau.addEventListener("click", () => {
    onglet = "tableau";
    ouvrirVolet(true);
  });
  const barreCourte = el(
    "div",
    { class: "ed-courte", role: "toolbar", "aria-label": "Mise en forme rapide" },
    outil("annuler"),
    seulement(outil("retablir"), "ed-si-520"),
    menuStyle(true),
    outil("gras"),
    outil("italique"),
    seulement(outil("puces"), "ed-si-450"),
    seulement(petitApp("Lien", "lien"), "ed-si-520"),
    seulement(boutonTableau, "ed-si-450"),
    boutonForme,
    menuAffichage("", true),
  );
  const rubanEntier = el("div", { class: "ed-entier", id: "ed-ruban-entier" }, el("div", { class: "ed-tete" }, listeOnglets, actionsDeTete), el("div", { class: "ed-volets" }, ...Object.values(volets), affichageDuRuban));
  const ruban = el("div", { class: "ed-ruban" }, barreCourte, rubanEntier);
  const entrerCourte = barreAuClavier(barreCourte);
  const entrerActions = barreAuClavier(actionsDeTete);
  const entrerOnglets = barreAuClavier(listeOnglets, { auChoix: (bouton) => bouton.click() });
  const entrerVolets = Object.values(volets).map((volet) => barreAuClavier(volet.firstElementChild));
  // Un clic sur un outil ne prend pas la main à la feuille : la sélection y reste.
  ruban.addEventListener("mousedown", (evenement) => evenement.preventDefault());

  function choisirOnglet(cle) {
    onglet = cle;
    for (const [nom, bouton] of Object.entries(onglets)) {
      bouton.setAttribute("aria-selected", String(nom === cle));
      bouton.tabIndex = nom === cle ? 0 : -1;
      volets[nom].classList.toggle("ed-cache", nom !== cle);
    }
    // Sur une barre trop courte pour les quatre, l'onglet choisi vient en vue.
    const { offsetLeft: debut, offsetWidth: large } = onglets[cle];
    listeOnglets.scrollLeft = Math.min(Math.max(listeOnglets.scrollLeft, debut + large - listeOnglets.clientWidth), debut);
    onglets[cle].closest(".ed-entier").querySelector(".ed-volets").scrollTop = 0;
    for (const entrer of entrerVolets) entrer();
  }
  function ouvrirVolet(ouvert) {
    boutonForme.setAttribute("aria-expanded", String(ouvert));
    ruban.classList.toggle("ouvert", ouvert);
    if (sansClavier()) document.activeElement?.blur();
    choisirOnglet(onglet);
  }

  // --- La barre de la fiche --------------------------------------------------

  const enregistrement = el("span", { class: "ed-enregistrement", role: "status" });
  let minuterie = 0;
  function direEnregistrement(nom, cle) {
    enregistrement.replaceChildren(icone(cle, 20), el("span", { class: "cache" }, nom));
    enregistrement.title = nom;
    enregistrement.dataset.etat = cle;
  }
  function signalerModifie() {
    if (enregistrement.dataset.etat !== "modifie") direEnregistrement("Modifié", "modifie");
    clearTimeout(minuterie);
    minuterie = setTimeout(() => direEnregistrement("Enregistré", "enregistre"), 1200);
  }
  const boutonPanneau = (cle, nom) => el("button", { type: "button", class: "ed-panneau-bouton", "aria-pressed": "false", onclick: () => ouvrirPanneau(cle) }, nom);
  const boutonsPanneaux = { plan: boutonPanneau("plan", "Plan"), passages: boutonPanneau("passages", `Passages · ${PASSAGES.length}`) };
  const modes = Object.fromEntries(
    [["lire", "Lire"], ["reviser", "Réviser"], ["ecrire", "Écrire"]].map(([cle, nom]) => [cle, el("button", { type: "button", "aria-pressed": "false", onclick: () => choisirMode(cle) }, icone(cle, 18), nom)]),
  );
  const affichageDeLecture = menuAffichage("", false);
  affichageDeLecture.classList.add("ed-lecture");
  const barre = el("div", { class: "ed-barre" }, enregistrement, affichageDeLecture, ...Object.values(boutonsPanneaux), el("div", { class: "ed-modes", role: "group", "aria-label": "Mode de la fiche" }, ...Object.values(modes)));

  // --- Le plan, les passages, la feuille -------------------------------------

  const plan = el("section", { class: "ed-panneau", "aria-label": "Plan" });
  const passages = el("section", { class: "ed-panneau ed-passages", "aria-label": "Passages" });
  const feuille = el("div", { class: "ed-texte", contenteditable: "true", role: "textbox", "aria-multiline": "true", "aria-label": "Texte de la fiche", spellcheck: "false" });
  const source = el("textarea", { class: "ed-source", "aria-label": "Texte Markdown de la fiche", "aria-describedby": "ed-markdown-aide", spellcheck: "false", autocomplete: "off", autocapitalize: "off", rows: "20" });
  const aide = el("p", { id: "ed-markdown-aide" }, "Le Markdown est un texte ordinaire où quelques signes notent la mise en forme : ", el("code", {}, "**"), " autour d'un mot en gras, ", el("code", {}, "#"), " devant un titre.");
  const lecture = el("div", { class: "ed-texte ed-lue" });
  const centre = el("div", { class: "ed-centre" }, el("div", { class: "ed-page" }, feuille, source), lecture);
  const consigne = el("div", { class: "ed-consigne" });
  const compte = el("p", { role: "status" });
  const boutonsTrous = el("div", { class: "ed-consigne-boutons" }, el("button", { type: "button", class: "ed-outil", onclick: () => toutMontrer(true) }, "Tout afficher"), el("button", { type: "button", class: "ed-outil", onclick: () => toutMontrer(false) }, "Remasquer"));
  const conseil = el("p", { class: "ed-conseil" });
  consigne.append(el("div", {}, compte, conseil), boutonsTrous);
  const suite = el("p", { role: "status" });
  const versReviser = el("button", { type: "button", class: "bouton petit", onclick: () => choisirMode("reviser", true) }, "Réviser cette fiche");
  // La phrase du Markdown et le compte des trous se partagent une place : rien ne bouge quand l'une remplace l'autre.
  const pied = el("div", { class: "ed-pied" }, el("div", { class: "ed-pile" }, suite, aide), versReviser);
  const annonce = el("p", { class: "cache", role: "status" });
  const travail = el("div", { class: "ed-travail" }, plan, centre, passages);
  atelier.replaceChildren(barre, ruban, consigne, travail, pied, annonce, ...bulle.elements);

  function dire(message) {
    annonce.textContent = "";
    requestAnimationFrame(() => (annonce.textContent = message));
  }
  centre.addEventListener("pointerdown", () => {
    if (sansClavier()) ouvrirVolet(false);
  });
  const etat = () => gestes.etat({ unites, sel }, attente);

  /** Les mots à retrouver : les passages surlignés, et le gras qui n'est pas dedans ; pas les titres, qui sont les indices. */
  function trous() {
    const surlignes = PASSAGES.filter((p) => !p.terme).map((p) => ({ ...gestes.trouver(unites, p.extrait), passage: true }));
    const comptes = new Map();
    return gestes.endroits(unites).flatMap((endroit) => {
      if (["titre", "brut"].includes(unites[endroit.u].genre)) return [];
      const morceaux = gestes.contenu(unites, endroit);
      const ici = surlignes.filter((s) => s.endroit && gestes.memeEndroit(s.endroit, endroit));
      const enGras = gras(morceaux).filter((g) => !ici.some((s) => s.de < g.a && g.de < s.a));
      return [...ici, ...enGras]
        .sort((a, b) => a.de - b.de)
        .map(({ de, a, passage }) => {
          const mots = texteDe(gestes.trancher(morceaux, de, a));
          comptes.set(mots, (comptes.get(mots) ?? 0) + 1);
          return { endroit, de, a, passage, texte: mots, cle: `${mots} ${comptes.get(mots)}` };
        });
    });
  }

  /** La feuille d'après les données, puis le curseur, amené à l'écran. */
  function montrerFeuille({ defiler = true } = {}) {
    fondre(feuille, dessiner(unites, { ecriture: true }));
    if (document.activeElement === feuille || feuille.contains(document.activeElement)) {
      poserSelection(feuille, sel);
      if (defiler) amener();
    }
    rafraichir();
  }
  function amener(rectangle = rectangleDe(feuille, sel.a), marge = 24) {
    if (forme === "etroit") {
      const bas = (window.visualViewport?.height ?? innerHeight) - marge;
      const haut = ruban.getBoundingClientRect().bottom + 8;
      if (rectangle.bottom > bas) scrollBy({ top: rectangle.bottom - bas, behavior: "instant" });
      else if (rectangle.top < haut) scrollBy({ top: rectangle.top - haut, behavior: "instant" });
      return;
    }
    const cadre = centre.getBoundingClientRect();
    if (rectangle.bottom > cadre.bottom - marge) centre.scrollTop += rectangle.bottom - cadre.bottom + marge;
    else if (rectangle.top < cadre.top + marge) centre.scrollTop += rectangle.top - cadre.top - marge;
  }
  /** La hauteur du texte Markdown suit ses lignes, là où le navigateur ne le fait pas seul. */
  function ajusterSource() {
    if (CSS.supports("field-sizing", "content")) return;
    source.style.height = "auto";
    source.style.height = `${source.scrollHeight}px`;
  }

  function rafraichir() {
    const e = etat();
    for (const [bouton, regard] of suivis) {
      const { allume, inactif, app } = regard(e);
      if (allume !== undefined) bouton.setAttribute("aria-pressed", String(allume));
      const gris = inactif ? { "aria-disabled": "true" } : app ? griser(app) : {};
      for (const nom of ["aria-disabled", "aria-describedby", "data-app"]) {
        if (gris[nom] === undefined) bouton.removeAttribute(nom);
        else if (bouton.getAttribute(nom) !== gris[nom]) bouton.setAttribute(nom, gris[nom]);
      }
      // Sans bulle, le nom se lit au survol.
      if (app) bouton.title = inactif ? app : "";
    }
    const dansTableau = e.tableau && vue === "feuille";
    boutonTableau.classList.toggle("ed-cache", !dansTableau);
    onglets.tableau.hidden = !dansTableau;
    if (!dansTableau && onglet === "tableau") choisirOnglet("accueil");
    dessinerPlan();
    dessinerPassages();
    const nombre = trous().length;
    const dit = nombre === 0 ? "Mettez un mot en gras : il deviendra un trou à retrouver en révision." : `${pluriel(nombre, "trou")} à retrouver en révision : vos mots en gras, et ce qui est surligné.`;
    if (suite.textContent !== dit) suite.textContent = dit;
    versReviser.hidden = nombre === 0;
  }

  function dessinerPlan() {
    const titres = gestes.plan(unites);
    const courant = mode === "ecrire" ? titres.findLast((t) => t.u <= sel.de.u) : null;
    const entrees = titres.map((t) => el("li", { class: `niveau-${Math.min(t.niveau, 4)}` }, el("button", { type: "button", "aria-current": t === courant ? "true" : null, "data-u": t.u }, t.texte)));
    fondre(plan, [el("h3", {}, "Plan"), titres.length > 0 ? el("ul", {}, ...entrees) : el("p", {}, "Les titres de la fiche paraissent ici.")]);
  }
  plan.addEventListener("click", ({ target }) => {
    const bouton = target.closest("[data-u]");
    if (bouton) montrerEndroit({ endroit: { u: Number(bouton.dataset.u) }, de: 0, a: 0 });
  });

  function dessinerPassages() {
    const caches = mode === "reviser" ? trous().filter((t) => !vus.has(t.cle)) : [];
    const cartes = PASSAGES.map((passage, rang) => {
      const la = gestes.trouver(unites, passage.extrait);
      const cache = la && caches.some((t) => gestes.memeEndroit(t.endroit, la.endroit) && t.de <= la.de && la.a <= t.a);
      const nom = cache ? (passage.terme ? "Terme à retrouver" : "Passage à retrouver") : (passage.terme ?? passage.extrait);
      const tete = la && vue === "feuille" ? el("button", { type: "button", "data-passage": rang }, nom) : el("span", {}, nom);
      return el("li", { class: `${passage.terme ? "terme" : "extrait"}${rang === montre ? " montre" : ""}`, "data-note": rang }, tete, cache ? null : el("p", {}, la ? passage.note : "Ce texte n'est plus dans la fiche."));
    });
    fondre(passages, [el("h3", {}, `Passages · ${PASSAGES.length}`), el("ul", {}, ...cartes)]);
  }
  passages.addEventListener("click", ({ target }) => {
    const bouton = target.closest("[data-passage]");
    const la = bouton && gestes.trouver(unites, PASSAGES[bouton.dataset.passage].extrait);
    if (la) montrerEndroit(la);
  });

  /** Depuis le plan ou les passages : la fiche y va, et en écriture le curseur aussi. */
  function montrerEndroit({ endroit, de, a }) {
    if (forme === "etroit") for (const cle of Object.keys(panneaux)) panneaux[cle] = false;
    montrerPanneaux();
    if (mode === "ecrire" && vue === "markdown") {
      const debut = versMarkdown({ unites, sel: gestes.curseur({ ...endroit, o: de }) }, texte).de;
      source.focus({ preventScroll: true });
      source.setSelectionRange(debut, debut);
      const haut = source.value.slice(0, debut).split("\n").length / source.value.split("\n").length;
      centre.scrollTop = haut * source.offsetHeight - 80;
      return;
    }
    const cible = elementDe(mode === "ecrire" ? feuille : lecture, endroit);
    if (mode === "ecrire") {
      feuille.focus({ preventScroll: true });
      sel = { de: { ...endroit, o: de }, a: { ...endroit, o: a } };
      attente = null;
      poserSelection(feuille, sel);
      rafraichir();
    }
    const { top } = cible.getBoundingClientRect();
    if (forme === "etroit") scrollBy({ top: top - ruban.getBoundingClientRect().bottom - (mode === "ecrire" ? 24 : 96), behavior: "instant" });
    else centre.scrollTop += top - centre.getBoundingClientRect().top - 24;
  }

  // --- Lire, Réviser, Écrire -------------------------------------------------

  /** Le texte coupé aux passages et aux trous ; un trou pas encore vu est un bouton. */
  const enLecture = (reviser) => (endroit, morceaux) => {
    const marques = [
      ...(["titre", "brut"].includes(unites[endroit.u].genre) ? [] : PASSAGES.map((p, rang) => ({ ...gestes.trouver(unites, p.extrait), terme: p.terme, note: p.note, rang, fond: true }))),
      ...(reviser ? trous() : []),
    ].filter((m) => m.endroit && gestes.memeEndroit(m.endroit, endroit));
    const bords = [...new Set([0, texteDe(morceaux).length, ...marques.flatMap((m) => [m.de, m.a])])].sort((a, b) => a - b);
    const elements = [];
    for (let i = 0; i < bords.length - 1; i++) {
      const [de, a] = [bords[i], bords[i + 1]];
      const ici = marques.filter((m) => m.de <= de && a <= m.a);
      const trou = ici.find((m) => m.cle);
      if (trou && !vus.has(trou.cle)) {
        if (trou.de === de) elements.push(enTrou(trou));
        continue;
      }
      const contenus = gestes.trancher(morceaux, de, a).map(enElement);
      const fond = ici.find((m) => m.fond);
      const mis = fond ? [el("mark", { class: fond.terme ? "ed-terme" : "ed-extrait", title: fond.note, "data-note": fond.rang }, ...contenus)] : contenus;
      elements.push(...(trou ? [el("span", { class: "ed-vu", "data-vu": trou.cle, tabindex: "-1" }, ...mis)] : mis));
    }
    // La ponctuation reste contre son trou : elle ne commence pas une ligne.
    return elements.flatMap((element, i) => {
      const suite = elements[i - 1]?.dataset?.trou && typeof element === "string" ? /^\u00a0?[.,;:!?)»]+/.exec(element) : null;
      const collee = element.dataset?.trou && typeof elements[i + 1] === "string" ? /^\u00a0?[.,;:!?)»]+/.exec(elements[i + 1]) : null;
      return collee ? [el("span", { class: "ed-lie" }, element, collee[0])] : suite ? [element.slice(suite[0].length)] : [element];
    });
  };
  function enTrou(trou) {
    const tous = trous();
    const rang = tous.findIndex((t) => t.cle === trou.cle) + 1;
    const neuf = !trou.passage && !deDepart.has(trou.texte);
    const bouton = el("button", { type: "button", class: `trou${trou.passage ? " passage" : ""}${neuf ? " ed-neuf" : ""}`, "data-trou": trou.cle, "aria-label": `Trou ${rang} sur ${tous.length}${neuf ? ", que vous venez d'écrire" : ""} : afficher`, title: "Afficher" });
    bouton.style.width = `${Math.min(18, Math.max(trou.texte.length * 0.54 + 1, 3.5))}em`;
    return bouton;
  }
  lecture.addEventListener("click", ({ target }) => {
    const bouton = target.closest("[data-trou]");
    if (!bouton) return;
    const { trou } = bouton.dataset;
    vus.add(trou);
    const montre = trous().find((t) => t.cle === trou);
    montrerLecture();
    dire(`Réponse : ${montre.texte}.`);
    // La main passe au trou suivant ; au dernier, elle reste sur la réponse.
    const boutons = [...lecture.querySelectorAll("[data-trou], [data-vu]")];
    const ici = boutons.findIndex((b) => b.dataset.vu === trou);
    (boutons.slice(ici).find((b) => b.dataset.trou) ?? lecture.querySelector("[data-trou]") ?? boutons[ici]).focus({ preventScroll: true });
  });
  function toutMontrer(oui) {
    vus = new Set(oui ? trous().map((t) => t.cle) : []);
    montrerLecture();
  }
  function montrerLecture() {
    const reviser = mode === "reviser";
    const jour = new Intl.DateTimeFormat("fr", { day: "numeric", month: "long", year: "numeric" }).format(new Date());
    const derniers = unites.findLastIndex((u) => u.genre !== "texte" || u.morceaux.length > 0) + 1;
    lecture.replaceChildren(el("p", { class: "ed-infos" }, `Histoire · #histoire · créée le ${jour.replace(/^1 /, "1er ")}`), ...dessiner(unites.slice(0, derniers), { interieur: enLecture(reviser) }));
    consigne.hidden = !reviser;
    if (reviser) {
      const tous = trous();
      const affiches = tous.filter((t) => vus.has(t.cle)).length;
      const neufs = tous.filter((t) => !t.passage && !deDepart.has(t.texte)).length;
      compte.textContent = `Texte à trous : ${affiches} sur ${tous.length} ${affiches > 1 ? "affichés" : "affiché"}.`;
      conseil.textContent = tous.length === 0 ? "Rien à cacher : dans Écrire, mettez un mot en gras." : neufs > 0 ? `Dont ${neufs > 1 ? `${neufs} que vous venez de mettre` : "un que vous venez de mettre"} en gras. Cliquez sur un trou pour l'afficher.` : "Retrouvez le mot, puis cliquez sur le trou, ou Entrée, pour l'afficher.";
      boutonsTrous.hidden = tous.length === 0;
    }
    dessinerPassages();
    dessinerPlan();
  }

  function choisirMode(voulu, amenerEnHaut = false) {
    if (voulu === mode) return;
    mode = voulu;
    montre = null;
    vus = new Set();
    centre.scrollTop = 0;
    montrerMode();
    if (amenerEnHaut) {
      modes[mode].focus({ preventScroll: true });
      if (atelier.getBoundingClientRect().top < 0) atelier.scrollIntoView({ block: "start", behavior: "instant" });
    }
  }
  function montrerMode() {
    const ecrit = mode === "ecrire";
    atelier.dataset.mode = mode;
    for (const [cle, bouton] of Object.entries(modes)) bouton.setAttribute("aria-pressed", String(cle === mode));
    enregistrement.hidden = !ecrit;
    affichageDeLecture.hidden = ecrit || forme !== "etroit";
    ruban.hidden = !ecrit;
    pied.hidden = !ecrit;
    centre.firstElementChild.hidden = !ecrit;
    lecture.hidden = ecrit;
    consigne.hidden = mode !== "reviser";
    montrerVue();
    if (ecrit) rafraichir();
    else montrerLecture();
  }

  function basculerVue(auClavier) {
    if (vue === "feuille") {
      vue = "markdown";
      source.value = texte;
      const { de, a } = versMarkdown({ unites, sel }, texte);
      montrerVue();
      source.setSelectionRange(de, a);
      suivreSource();
      ajusterSource();
    } else {
      suivreSource();
      vue = "feuille";
      attente = null;
      montrerVue();
      montrerFeuille();
    }
    centre.scrollTop = 0;
    if (!auClavier || forme === "etroit") {
      reprendre();
      if (vue === "feuille") poserSelection(feuille, sel);
    }
    rafraichir();
    dire(vue === "markdown" ? "Le texte Markdown est affiché." : "La feuille mise en forme est affichée.");
  }
  function montrerVue() {
    feuille.hidden = vue === "markdown";
    source.hidden = vue === "feuille";
    aide.classList.toggle("ed-cache", vue === "feuille");
    suite.classList.toggle("ed-cache", vue === "markdown");
    boutonApercu.hidden = vue === "feuille";
    boutonMarkdown.setAttribute("aria-pressed", String(vue === "markdown"));
  }

  function ouvrirPanneau(cle) {
    panneaux[cle] = !panneaux[cle];
    // Sans la place pour deux, l'un ferme l'autre.
    if (panneaux[cle] && forme !== "large") panneaux[cle === "plan" ? "passages" : "plan"] = false;
    montrerPanneaux();
  }
  function montrerPanneaux() {
    plan.hidden = !panneaux.plan;
    passages.hidden = !panneaux.passages;
    for (const [cle, bouton] of Object.entries(boutonsPanneaux)) bouton.setAttribute("aria-pressed", String(panneaux[cle]));
  }

  function mesurer() {
    const largeur = atelier.clientWidth;
    const voulue = largeur < ETROIT ? "etroit" : largeur < LARGE ? "moyen" : "large";
    atelier.classList.toggle("ed-sans-520", largeur < 520);
    atelier.classList.toggle("ed-sans-450", largeur < 450);
    if (largeur === 0) return;
    atelier.classList.toggle("ed-large", largeur >= UNE_RANGEE);
    const entier = largeur < RUBAN ? "court" : "entier";
    if (atelier.dataset.ruban !== entier) {
      atelier.dataset.ruban = entier;
      ouvrirVolet(false);
      entrerCourte();
      entrerOnglets();
      entrerActions();
    }
    if (voulue === forme) return;
    forme = voulue;
    atelier.dataset.forme = forme;
    panneaux.plan = panneaux.passages = forme === "large";
    montrerPanneaux();
    affichageDeLecture.hidden = mode === "ecrire" || forme !== "etroit";
  }

  // --- Écrire dans la feuille ------------------------------------------------

  let compose = false;
  let laisse = false;
  let collageBrut = false;

  document.addEventListener("selectionchange", () => {
    if (compose || mode !== "ecrire") return;
    if (document.activeElement === source) {
      suivreSource();
      rafraichir();
      return;
    }
    const lue = vue === "feuille" ? lireSelection(feuille) : null;
    if (!lue || JSON.stringify(lue) === JSON.stringify(sel)) return;
    sel = lue;
    attente = null;
    historique.marquer(tel());
    rafraichir();
  });

  const segments = new Intl.Segmenter("fr", { granularity: "grapheme" });
  /** Jusqu'où efface une touche, sans sélection : un caractère, un mot ou la ligne. */
  function etendueEffacee(type) {
    const ligne = texteDe(gestes.contenu(unites, sel.de));
    const arriere = type.includes("Backward");
    const cote = arriere ? ligne.slice(0, sel.de.o) : ligne.slice(sel.de.o);
    let n = cote.length;
    if (type.includes("Word")) n = (arriere ? /[\p{L}\p{N}\p{M}]*[^\p{L}\p{N}]*$/u : /^[^\p{L}\p{N}]*[\p{L}\p{N}\p{M}]*/u).exec(cote)[0].length;
    else if (!type.includes("Line")) {
      const lettres = [...segments.segment(cote)];
      n = (arriere ? lettres.at(-1) : lettres[0])?.segment.length ?? 0;
    }
    const autre = { ...sel.de, o: sel.de.o + (arriere ? -n : n) };
    return n === 0 ? null : arriere ? { de: autre, a: sel.de } : { de: sel.de, a: autre };
  }
  function supprimer(type) {
    const doc = { unites, sel };
    if (!gestes.estVide(sel)) return appliquer(gestes.effacer(doc));
    const etendue = etendueEffacee(type);
    if (etendue) appliquer(gestes.effacer({ unites, sel: etendue }), { suite: "efface" });
    else appliquer(type.includes("Backward") ? gestes.joindreAvant(doc) : gestes.joindreApres(doc));
  }
  function taper(mis) {
    const garde = attente;
    appliquer(gestes.ecrireTexte({ unites, sel }, mis, garde), { suite: "frappe" });
    // « ## » puis Espace : un geste à part, que Ctrl+Z défait seul.
    const regle = mis === " " ? gestes.regleDeSaisie({ unites, sel }) : null;
    if (regle) appliquer(regle);
  }

  feuille.addEventListener("beforeinput", (evenement) => {
    const { inputType: type } = evenement;
    // La saisie composée (accents, claviers tactiles) se fait dans la page ; la fiche la relit ensuite.
    laisse = evenement.isComposing || type === "insertCompositionText" || !evenement.cancelable;
    if (laisse) return;
    evenement.preventDefault();
    if (type === "insertText" || type === "insertReplacementText") {
      const mis = evenement.data ?? evenement.dataTransfer?.getData("text/plain") ?? "";
      const [cible] = type === "insertReplacementText" ? evenement.getTargetRanges() : [];
      if (cible) {
        document.getSelection().setBaseAndExtent(cible.startContainer, cible.startOffset, cible.endContainer, cible.endOffset);
        sel = lireSelection(feuille) ?? sel;
      }
      if (mis) taper(mis);
    } else if (type === "insertParagraph") appliquer(gestes.couper({ unites, sel }));
    else if (type === "insertLineBreak") appliquer(gestes.sautDeLigne({ unites, sel }));
    else if (type.startsWith("delete") && type !== "deleteByDrag") supprimer(type);
    else if (type === "historyUndo") revenir(-1);
    else if (type === "historyRedo") revenir(1);
    else if (type === "formatBold") ACTIONS.gras();
    else if (type === "formatItalic") ACTIONS.italique();
    else if (type === "formatUnderline") ACTIONS.souligne();
  });

  /** Ce que le navigateur a écrit lui-même : la différence, reportée dans la fiche. */
  function relire() {
    const place = elementDe(feuille, sel.de);
    if (!place) return;
    const avant = texteDe(gestes.contenu(unites, sel.de));
    const apres = place.textContent;
    if (avant === apres) return;
    let debut = 0;
    while (debut < avant.length && avant[debut] === apres[debut]) debut++;
    let fin = 0;
    while (fin < avant.length - debut && fin < apres.length - debut && avant.at(-1 - fin) === apres.at(-1 - fin)) fin++;
    const etendue = { de: { ...sel.de, o: debut }, a: { ...sel.de, o: avant.length - fin } };
    const mis = apres.slice(debut, apres.length - fin);
    const doc = { unites, sel: etendue };
    ({ unites } = mis ? gestes.ecrireTexte(doc, mis, attente) : gestes.effacer(doc));
    sel = lireSelection(feuille) ?? gestes.curseur({ ...sel.de, o: debut + mis.length });
    texte = ecrire(unites);
    historique.noter(tel(), { suite: "frappe" });
    signalerModifie();
  }
  feuille.addEventListener("compositionstart", () => {
    // Une sélection sur plusieurs blocs s'efface d'abord : la composition, elle, n'en touche qu'un.
    if (!gestes.memeEndroit(sel.de, sel.a)) appliquer(gestes.effacer({ unites, sel }));
    compose = true;
  });
  feuille.addEventListener("input", () => {
    if (!laisse) return;
    relire();
    if (compose) rafraichir();
    else montrerFeuille();
  });
  feuille.addEventListener("compositionend", () => {
    compose = false;
    relire();
    attente = null;
    montrerFeuille();
  });

  feuille.addEventListener("paste", (evenement) => {
    evenement.preventDefault();
    poserColle(evenement.clipboardData.getData("text/plain"), collageBrut);
    collageBrut = false;
  });
  /** Un texte collé, par Ctrl+V ou par le menu : le même chemin, qui n'y lit que du Markdown, ou rien du tout. */
  function poserColle(colle, brut) {
    if (!colle) return;
    if (vue === "markdown") {
      const { texte: avant, de, a } = selectionSource();
      const la = de + colle.replaceAll("\r\n", "\n").length;
      appliquerSource({ texte: avant.slice(0, de) + colle.replaceAll("\r\n", "\n") + avant.slice(a), de: la, a: la });
    } else appliquer((brut ? gestes.collerBrut : gestes.coller)({ unites, sel }, colle));
  }
  for (const type of ["dragstart", "dragover", "drop"]) feuille.addEventListener(type, (evenement) => evenement.preventDefault());
  feuille.addEventListener("click", ({ target }) => {
    const coche = target.closest("[data-case]");
    if (!coche) return;
    const u = Number(coche.dataset.case);
    appliquer(gestes.cocher({ unites, sel }, u));
    dire(unites[u].faite ? "Tâche faite." : "Tâche à faire.");
  });

  /** Les raccourcis communs à la feuille et au Markdown. */
  function raccourci(evenement) {
    const { key, shiftKey, altKey } = evenement;
    if (key === "F3" && shiftKey) {
      evenement.preventDefault();
      agir((doc) => gestes.ecrireCasse(doc), (e) => signes.ecrireCasse(e));
      return true;
    }
    if (!(evenement.ctrlKey || evenement.metaKey) || altKey) return false;
    const touche = key.toLowerCase();
    const cle = touche === "z" ? (shiftKey ? "retablir" : "annuler") : shiftKey ? undefined : { b: "gras", i: "italique", u: "souligne", y: "retablir" }[touche];
    if (!cle) return false;
    evenement.preventDefault();
    if (MARQUES[cle] && etat().brut) return true;
    ACTIONS[cle]();
    if (MARQUES[cle]) dire(`${NOM_COURT(MARQUES[cle])} : ${etat().marques[cle] ? "oui" : "non"}.`);
    return true;
  }
  feuille.addEventListener("keydown", (evenement) => {
    // Ctrl+Maj+V : le navigateur colle ensuite, sans dire que c'était sans mise en forme.
    collageBrut = (evenement.ctrlKey || evenement.metaKey) && evenement.shiftKey && evenement.key.toLowerCase() === "v";
    if (evenement.isComposing || evenement.target !== feuille || raccourci(evenement)) return;
    if (evenement.key === "Enter" && (evenement.ctrlKey || evenement.metaKey)) {
      evenement.preventDefault();
      appliquer(gestes.sautDeLigne({ unites, sel }));
    } else if (evenement.key === "Tab" && etat().tableau) {
      // Au bout du tableau, Tab continue dans la page : le clavier n'y reste pas pris.
      const voisine = gestes.caseVoisine({ unites, sel }, evenement.shiftKey ? -1 : 1);
      if (!voisine) return;
      evenement.preventDefault();
      sel = voisine;
      poserSelection(feuille, sel);
      amener();
      rafraichir();
    }
  });
  feuille.addEventListener("focus", () => {
    if (!lireSelection(feuille) && mode === "ecrire") poserSelection(feuille, sel);
  });

  source.addEventListener("keydown", raccourci);
  source.addEventListener("beforeinput", (evenement) => {
    if (evenement.inputType === "historyUndo" || evenement.inputType === "historyRedo") {
      evenement.preventDefault();
      revenir(evenement.inputType === "historyUndo" ? -1 : 1);
    }
  });
  source.addEventListener("input", ({ inputType }) => appliquerSource(selectionSource(), { ecrit: true, suite: inputType?.startsWith("delete") ? "efface" : inputType === "insertText" ? "frappe" : null }));

  // --- Le clic droit ---------------------------------------------------------

  // Au doigt, l'appui long garde le menu du système ; avec Maj, le clic droit garde celui du navigateur.
  let pointeur = null;
  atelier.addEventListener("pointerdown", ({ pointerType }) => (pointeur = pointerType), true);
  atelier.addEventListener("keydown", () => (pointeur = null), true);
  const auNavigateur = (evenement) => pointeur === "touch" || (pointeur !== null && evenement.shiftKey);

  /** Un clic droit hors de la sélection y amène le curseur ; dedans, il la garde. */
  function placerCurseur(x, y) {
    const selection = document.getSelection();
    const garde =
      selection.rangeCount > 0 &&
      !selection.isCollapsed &&
      feuille.contains(selection.anchorNode) &&
      [...selection.getRangeAt(0).getClientRects()].some((r) => x >= r.left && x <= r.right && y >= r.top && y <= r.bottom);
    if (!garde) {
      const la = document.caretPositionFromPoint?.(x, y) ?? document.caretRangeFromPoint?.(x, y);
      const [noeud, rang] = [la?.offsetNode ?? la?.startContainer, la?.offset ?? la?.startOffset];
      if (noeud && feuille.contains(noeud)) selection.collapse(noeud, rang);
      attente = null;
    }
    sel = lireSelection(feuille) ?? sel;
    historique.marquer(tel());
    rafraichir();
  }
  const aLEndroit = (evenement, element) => {
    if (pointeur !== null) return { x: evenement.clientX, y: evenement.clientY };
    const la = element.getBoundingClientRect();
    return { x: la.left + 16, y: Math.min(la.bottom, la.top + 40) };
  };

  function menuEnEcriture(evenement) {
    if (vue === "markdown") {
      const { texte: tout, de, a } = selectionSource();
      const fin = tout.indexOf("\n", a);
      const point = pointeur === null && (evenement.clientX || evenement.clientY) ? { x: evenement.clientX, y: evenement.clientY } : aLEndroit(evenement, source);
      ouvrirMenu(menuMarkdown({ choisi: tout.slice(de, a), paragraphe: tout.slice(tout.lastIndexOf("\n", de - 1) + 1, fin < 0 ? undefined : fin) }), "Texte Markdown", point, () => {
        source.focus({ preventScroll: true });
        source.setSelectionRange(de, a);
      });
      return;
    }
    let point = { x: evenement.clientX, y: evenement.clientY };
    if (pointeur === null) {
      const la = rectangleDe(feuille, sel.a);
      point = { x: la.left, y: la.bottom + 4 };
    } else placerCurseur(point.x, point.y);
    const e = etat();
    const brut = e.brut && unites[sel.de.u];
    const entrees = menuFeuille({
      marques: e.marques,
      brut: Boolean(brut),
      code: Boolean(brut) && /^\s*(```|~~~)/.test(brut.texte),
      tableau: e.tableau,
      lien: gestes.lienIci({ unites, sel }) !== null,
      choisi: gestes.estVide(sel) ? "" : gestes.texteChoisi({ unites, sel }),
      paragraphe: ecrire(unites.slice(sel.de.u, sel.a.u + 1)),
    });
    ouvrirMenu(entrees, "Texte de la fiche", point, () => {
      feuille.focus({ preventScroll: true });
      poserSelection(feuille, sel);
    });
  }

  function menuEnLecture(evenement) {
    const { target } = evenement;
    const selection = document.getSelection();
    const plage = selection.rangeCount > 0 && !selection.isCollapsed && lecture.contains(selection.anchorNode) ? selection.getRangeAt(0).cloneRange() : null;
    const cache = target.closest?.("[data-trou]");
    const trou = cache && trous().find((t) => t.cle === cache.dataset.trou && t.passage);
    const rang = trou ? PASSAGES.findIndex((p) => p.extrait.toLowerCase() === trou.texte.toLowerCase()) : Number(target.closest?.("[data-note]")?.dataset.note ?? -1);
    const tableau = target.closest?.("table");
    const main = document.activeElement;
    ouvrirMenu(
      menuLecture({ mode, choisi: plage !== null, passage: rang >= 0 ? { terme: Boolean(PASSAGES[rang].terme) } : null, tableau: Boolean(tableau) }),
      "Fiche",
      aLEndroit(evenement, target === centre ? lecture : target),
      () => {
        if (main && main !== document.body) main.focus({ preventScroll: true });
        else document.activeElement?.blur();
        if (!plage) return;
        selection.removeAllRanges();
        selection.addRange(plage);
      },
      { rang, tableau },
    );
  }

  function ouvrirMenu(entrees, nom, point, rendre, { rang, tableau } = {}) {
    contexte.ouvrir(entrees, {
      ...point,
      nom,
      clavier: pointeur === null,
      rendre,
      faire: (cle) => {
        if (cle === "copier") copier(point);
        else if (cle === "couper") copier(point) && enlever();
        else if (cle === "coller" || cle === "coller-brut") collerDuMenu(cle === "coller-brut", point);
        else if (cle === "copier-tableau") copierTableau(tableau, point);
        else if (cle === "tout") document.getSelection().selectAllChildren(lecture);
        else if (cle === "passage") afficherPassage(rang);
        else if (cle.startsWith("mode-")) {
          choisirMode(cle.slice(5));
          modes[mode].focus({ preventScroll: true });
        } else ACTIONS[cle]();
      },
    });
  }
  function prevenir(message, point) {
    bulle.dire(message, point);
    dire(message);
  }
  function copier(point) {
    const vide = mode !== "ecrire" ? document.getSelection().isCollapsed : vue === "markdown" ? source.selectionStart === source.selectionEnd : gestes.estVide(sel);
    if (vide) prevenir("Sélectionnez d'abord du texte.", point);
    else if (document.execCommand("copy")) return true;
    else prevenir(`Le navigateur n'a pas copié : faites ${TOUCHE}C.`, point);
    return false;
  }
  function enlever() {
    if (vue !== "markdown") return appliquer(gestes.effacer({ unites, sel }));
    const { texte: avant, de, a } = selectionSource();
    appliquerSource({ texte: avant.slice(0, de) + avant.slice(a), de, a: de });
  }
  async function collerDuMenu(brut, point) {
    let colle;
    try {
      colle = await navigator.clipboard.readText();
    } catch {
      prevenir(`Le navigateur garde le presse-papiers : faites ${TOUCHE}${brut ? "Maj+" : ""}V.`, point);
      return;
    }
    if (colle) poserColle(colle, brut);
    else prevenir("Le presse-papiers ne contient pas de texte.", point);
  }
  async function copierTableau(tableau, point) {
    const lignes = [...tableau.rows].map((rangee) => [...rangee.cells].map((c) => c.textContent.replaceAll(/\s+/g, " ").trim()).join("\t"));
    try {
      await navigator.clipboard.writeText(lignes.join("\n"));
      prevenir("Tableau copié.", point);
    } catch {
      prevenir(`Le navigateur n'a pas copié : sélectionnez le tableau, puis ${TOUCHE}C.`, point);
    }
  }
  /** « Afficher le passage » : le découvrir s'il est caché, et montrer sa note. */
  function afficherPassage(rang) {
    const la = gestes.trouver(unites, PASSAGES[rang].extrait);
    if (mode === "ecrire") return montrerEndroit(la);
    for (const trou of trous()) if (gestes.memeEndroit(trou.endroit, la.endroit) && trou.de < la.a && la.de < trou.a) vus.add(trou.cle);
    montre = rang;
    if (!panneaux.passages) ouvrirPanneau("passages");
    montrerLecture();
    dire(`${PASSAGES[rang].terme ?? PASSAGES[rang].extrait} : ${PASSAGES[rang].note}`);
  }

  centre.addEventListener("contextmenu", (evenement) => {
    if (auNavigateur(evenement)) return;
    evenement.preventDefault();
    if (mode === "ecrire") menuEnEcriture(evenement);
    else menuEnLecture(evenement);
  });
  passages.addEventListener("contextmenu", (evenement) => {
    const carte = evenement.target.closest("[data-note]");
    if (!carte || auNavigateur(evenement)) return;
    evenement.preventDefault();
    const rang = Number(carte.dataset.note);
    const main = document.activeElement;
    const perdu = !gestes.trouver(unites, PASSAGES[rang].extrait);
    ouvrirMenu(menuPassage({ terme: Boolean(PASSAGES[rang].terme), perdu }), "Passage", aLEndroit(evenement, carte), () => main?.focus({ preventScroll: true }), { rang });
  });

  // --- Le départ -------------------------------------------------------------

  direEnregistrement("Enregistré", "enregistre");
  choisirOnglet("accueil");
  mesurer();
  montrerMode();
  montrerFeuille();
  new ResizeObserver(mesurer).observe(atelier);
}
