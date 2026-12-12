// Le bus entre l'éditeur et l'application : messages typés (./messages.ts est généré
// depuis le C#), aucun objet de l'hôte exposé à la page.

import type { Ancre } from "./ancre";
import type { ActionTableau, Dessin, EtatOutils, NomMarque } from "./editeur";
import { EditeurVisuel } from "./editeur";
import { apresDessin, hautDuTexte, paraitre } from "./entree";
import type { Casse } from "./casse";
import type { DepuisEditeur, VersEditeur } from "./messages";
import { pasDEcriture } from "./lignes";
import { poserPapier } from "./papier";
import { type ImageDuVoile, Voile } from "./voile";

declare const chrome: {
  webview: {
    postMessage(message: unknown): void;
    addEventListener(type: "message", ecoute: (evenement: { data: unknown }) => void): void;
  };
};

/** Taille maximale d'une image, comme l'hôte : au-delà, elle n'est pas lue. */
const IMAGE_MAX = 50 * 1024 * 1024;

/** Le texte part peu après la frappe : l'hôte n'a jamais qu'un instant de retard. */
const DELAI_TEXTE = 250;

/**
 * Le temps pendant lequel l'éditeur, ouvert à la place de la lecture, y reste : une image ou un dessin qui prend sa taille
 * au-dessus ne fait pas glisser le texte. La molette, une touche ou un clic le rendent tout de suite à l'utilisateur.
 */
const TENUE_ANCRE = 1500;

/** Tous les combien la place est revue pendant ce temps. */
const PAS_TENUE = 100;

/** Les gestes qui rendent la fiche à l'utilisateur. */
const GESTES = ["wheel", "keydown", "mousedown", "touchstart"] as const;

const MARQUES: Record<string, NomMarque> = {
  bold: "strong",
  italic: "em",
  underline: "underline",
  strike: "strike",
  superscript: "sup",
  subscript: "sub",
  code: "code",
};

const CASSES: Record<string, Casse> = {
  sentence: "phrase",
  lower: "minuscules",
  upper: "capitales",
  words: "mots",
  invert: "inversee",
  alternate: "alternee",
};

const envoyer = (message: DepuisEditeur) => chrome.webview.postMessage(message);

/** L'image de la lecture, par-dessus le texte, le temps de la bascule vers Écrire (voile.ts). */
const voile = new Voile({
  creerImage: () => document.createElement("img") as unknown as ImageDuVoile,
  poser: (image) => document.body.appendChild(image as unknown as HTMLImageElement),
  // Le texte seul : la feuille, ses coupures et son papier restent, et ne clignotent pas (rangée 42B).
  textes: () => Array.from(document.querySelectorAll<HTMLElement>("#fiche > .editeur-visuel")),
});
// Le moindre geste rend la page tout de suite : le voile ne cache jamais ce qu'on touche.
for (const geste of GESTES) document.addEventListener(geste, () => voile.retirer(), { capture: true, passive: true });
// La racine ne défile jamais (page.css) : un défilement programmé qui la déplacerait quand même (un élément amené en vue)
// est défait aussitôt. Seul le corps défile, avec sa barre au bord droit.
window.addEventListener("scroll", () => {
  const racine = document.documentElement;
  if (racine.scrollTop !== 0 || racine.scrollLeft !== 0) racine.scrollTo(0, 0);
});

let listeOuverte = false;
let minuterie: ReturnType<typeof setTimeout> | undefined;
let dernierEtat = "";
let derniereSaisie: string | null = null;

/** Les dessins demandés à l'hôte : le même bloc n'est demandé qu'une fois à la fois. */
const dessins = new Map<string, { promesse: Promise<Dessin>; repondre: (dessin: Dessin) => void }>();
const cleDessin = (langage: string, code: string) => `${langage}\n${code}`;

function demanderDessin(langage: string, code: string): Promise<Dessin> {
  const cle = cleDessin(langage, code);
  const deja = dessins.get(cle);
  if (deja) return deja.promesse;
  let repondre: (dessin: Dessin) => void = () => {};
  const promesse = new Promise<Dessin>((fin) => {
    repondre = fin;
  });
  dessins.set(cle, { promesse, repondre });
  envoyer({ kind: "askDiagram", language: langage, code });
  return promesse;
}

function envoyerTexte(id: number | null): void {
  clearTimeout(minuterie);
  envoyer({ kind: "text", id, markdown: editeur.texte() });
}

function deposer(fichiers: File[], position: number | null): void {
  let ici = position;
  for (const fichier of fichiers) {
    const nom = fichier.name || `image.${fichier.type.split("/")[1] ?? "png"}`;
    const lieu = ici;
    ici = null;
    if (fichier.size > IMAGE_MAX) {
      envoyer({ kind: "dropped", name: nom, base64: null, position: lieu });
      continue;
    }
    const lecteur = new FileReader();
    lecteur.onload = () => {
      const adresse = String(lecteur.result);
      envoyer({ kind: "dropped", name: nom, base64: adresse.slice(adresse.indexOf(",") + 1), position: lieu });
    };
    lecteur.readAsDataURL(fichier);
  }
}

const parent = document.getElementById("fiche") as HTMLElement;

const editeur: EditeurVisuel = new EditeurVisuel(parent, {
  onmodification: () => {
    envoyer({ kind: "edited" });
    clearTimeout(minuterie);
    minuterie = setTimeout(() => envoyerTexte(null), DELAI_TEXTE);
  },
  onenregistrer: () => {
    envoyerTexte(null);
    envoyer({ kind: "save" });
  },
  ondeposer: deposer,
  onetat: (etat: EtatOutils) => {
    const nouveau = JSON.stringify(etat);
    if (nouveau !== dernierEtat) {
      dernierEtat = nouveau;
      envoyer({ kind: "tools", ...etat });
    }
  },
  onlien: () => demanderLien(),
  onformule: (formule) => envoyer({ kind: "askFormula", ...formule }),
  onsaisielien: (saisie) => {
    if (!saisie && derniereSaisie === null) return;
    derniereSaisie = saisie?.requete ?? null;
    envoyer({ kind: "linkInput", query: saisie?.requete ?? null, start: saisie?.debut ?? 0, x: saisie?.x ?? 0, y: saisie?.y ?? 0 });
  },
  clavierlien: (touche) => {
    if (!listeOuverte) return false;
    envoyer({ kind: "listKey", key: touche });
    return true;
  },
  onmenu: (vise, image, marque, exercice) => {
    const etat = editeur.etatOutils();
    const dessin = vise ?? editeur.dessinSousLeCurseur();
    envoyer({
      kind: "menu",
      ...editeur.contexteDuMenu(),
      ...(vise || image || marque || exercice != null ? { selection: null, paragraph: null } : editeur.passageVise()),
      inCode: !vise && etat.inCode,
      inTable: !vise && etat.table,
      onLink: !vise && etat.link,
      drawingPosition: dessin?.position ?? null,
      drawingLanguage: dessin?.language ?? null,
      drawingCode: dessin?.code ?? null,
      bold: etat.bold,
      italic: etat.italic,
      underline: etat.underline,
      strike: etat.strike,
      codePosition: editeur.positionDuCode(),
      imagePosition: image?.position ?? null,
      imageAddress: image?.address ?? null,
      imageTitle: image?.title ?? null,
      pageMarkPosition: marque?.position ?? null,
      pageMarkBlank: marque?.blank ?? false,
      exercisePosition: exercice ?? null,
    });
  },
  onassistant: () => envoyer({ kind: "assistant", ...editeur.passageVise() }),
  onreglerexercice: () => envoyer({ kind: "exerciseSettings" }),
  dessin: demanderDessin,
  ondessin: (language, code, position) => envoyer({ kind: "editDiagram", language, code, position }),
  onpages: (count, current) => envoyer({ kind: "pages", count, current }),
});

/** La tenue de l'ancre en cours ; la suivante, ou un autre texte, la remplace. */
let tenue: AbortController | null = null;

function lacherAncre(): void {
  tenue?.abort();
  tenue = null;
}

/** Garde le bloc de l'ancre à sa place un moment, sans ranger de nouveau les pages à chaque fois. */
function tenirAncre(ancre: Ancre): void {
  lacherAncre();
  const ici = new AbortController();
  tenue = ici;
  for (const geste of GESTES) document.addEventListener(geste, lacherAncre, { once: true, capture: true, signal: ici.signal });
  const fin = performance.now() + TENUE_ANCRE;
  const tenir = () => {
    if (ici.signal.aborted) return;
    if (performance.now() >= fin) {
      ici.abort();
      return;
    }
    editeur.allerAlAncre(ancre, false);
    setTimeout(tenir, PAS_TENUE);
  };
  setTimeout(tenir, PAS_TENUE);
}

function demanderLien(): void {
  const { texte, adresse } = editeur.lienCourant();
  envoyer({ kind: "askLink", label: texte, address: adresse });
}

function traiter(message: VersEditeur): void {
  switch (message.kind) {
    case "load":
      lacherAncre();
      voile.retirer();
      editeur.remplacer(message.text, message.folder, message.drawn);
      // Un texte arrive : la feuille paraît en fondu, au lieu de surgir.
      paraitre(parent);
      // L'application garde la fiche lue à l'écran jusque-là : elle peut maintenant montrer celle-ci.
      envoyer({ kind: "loaded", top: hautDuTexte(parent) });
      break;
    case "diagram": {
      const cle = cleDessin(message.language, message.code);
      dessins.get(cle)?.repondre({ svg: message.svg, image: message.image, editable: message.editable });
      dessins.delete(cle);
      break;
    }
    case "insertDiagram":
      editeur.insererDessin(message.language, message.code, message.position);
      break;
    case "deleteBlock":
      editeur.supprimerBloc(message.position);
      break;
    case "setImageTitle":
      editeur.titreImage(message.position, message.title ?? null);
      break;
    case "showBlockCode":
      editeur.voirCodeBloc(message.position);
      break;
    case "theme":
      for (const [nom, valeur] of Object.entries(message.variables)) {
        document.documentElement.style.setProperty(nom, valeur);
      }
      document.dispatchEvent(new Event("theme"));
      break;
    case "sync":
      envoyerTexte(message.id);
      break;
    case "mark":
      editeur.marque(MARQUES[message.mark] as NomMarque);
      break;
    case "heading":
      editeur.titre(message.level);
      break;
    case "quote":
      editeur.citation();
      break;
    case "list":
      editeur.liste(message.list);
      break;
    case "inOrder":
      editeur.basculerOrdre();
      break;
    case "case":
      editeur.changerCasse(message.style === null ? null : (CASSES[message.style] as Casse));
      break;
    case "table":
      editeur.insererTableau(message.rows, message.columns);
      break;
    case "tableAction":
      editeur.tableau(message.action as ActionTableau);
      break;
    case "tableLook":
      editeur.apparenceTableau(message.change, message.value);
      break;
    case "imageLook":
      editeur.apparenceImage(message.change, message.value);
      break;
    case "code":
      editeur.insererCode(message.language);
      break;
    case "rule":
      editeur.insererLigne();
      break;
    case "askFormula":
      envoyer({ kind: "askFormula", ...(editeur.formuleSelectionnee() ?? { position: null, tex: "", block: false }) });
      break;
    case "formula":
      editeur.formule(message.tex, message.block, message.position);
      break;
    case "askLink":
      demanderLien();
      break;
    case "link":
      editeur.lien(message.label, message.address);
      break;
    case "unlink":
      editeur.retirerLien();
      break;
    case "clearFormat":
      editeur.effacerMiseEnForme();
      break;
    case "color":
      editeur.couleur(message.color);
      break;
    case "size":
      editeur.taille(message.size);
      break;
    case "align":
      editeur.aligner(message.align);
      break;
    case "image":
      editeur.insererImage(message.link, message.alternative, message.position);
      break;
    case "sheetLink":
      editeur.insererLienFiche(message.label, message.address);
      break;
    case "replaceExcerpt":
      envoyer({ kind: "excerpt", id: message.id, done: editeur.remplacerExtrait(message.excerpt, message.text) });
      break;
    case "replaceWord":
      editeur.remplacerMot(message.start, message.end, message.text);
      break;
    case "undo":
      editeur.annuler();
      break;
    case "redo":
      editeur.retablir();
      break;
    case "focus":
      editeur.focus();
      break;
    case "goToAnchor": {
      // La lecture que l'éditeur remplace avait ce bloc à ce haut : il s'y met avant de se montrer, et le garde un instant.
      const ancre: Ancre = { key: message.key, occurrence: message.occurrence, rank: message.rank, offset: message.offset };
      const haut = editeur.allerAlAncre(ancre);
      tenirAncre(ancre);
      // En haut de la fiche, le texte n'a pas pu aller tout à fait à l'ancre : la lecture glisse jusqu'à lui, le voile aussi.
      voile.decaler(haut === null ? 0 : haut - ancre.offset);
      // L'application montre la page sur cette réponse : le voile décodé et le texte dessiné à sa nouvelle place, pas avant.
      void voile.quandPret().then(() => apresDessin(() => envoyer({ kind: "anchored", top: haut })));
      break;
    }
    case "veil":
      // La lecture qu'on quitte, posée par-dessus le texte avant que la page ne se montre.
      voile.poser(message.image, message.duration);
      break;
    case "unveil":
      // La page est à l'écran, sous le voile : il s'efface en fondu enchaîné sur elle.
      voile.lever();
      break;
    case "askAnchor": {
      const ancre = editeur.ancre();
      envoyer({ kind: "anchor", id: message.id, key: ancre?.key ?? null, occurrence: ancre?.occurrence ?? 0, rank: ancre?.rank ?? 0, offset: ancre?.offset ?? 0 });
      break;
    }
    case "goToHeading":
      lacherAncre();
      editeur.allerAuTitre(message.title, message.occurrence);
      break;
    case "clipboard":
      editeur.focus();
      if (message.action === "cut" || message.action === "copy") document.execCommand(message.action);
      else void editeur.coller(message.action === "pastePlain");
      break;
    case "paper":
      // Le papier reste d'une fiche à l'autre. Son dessin est un habillage de la page ; s'il a des lignes, le texte
      // s'y pose, au pas que donne l'application : le Markdown, lui, ne change pas.
      editeur.lignes(pasDEcriture(poserPapier(document.documentElement, message.style), message.step));
      break;
    case "pageBreak":
      editeur.sautDePage(message.blank);
      break;
    case "page":
      editeur.page(message.width, message.height, message.margin);
      break;
    case "goToPage":
      lacherAncre();
      editeur.allerALaPage(message.page);
      break;
    case "crop":
      editeur.rognage(message.action, message.value ?? null);
      break;
    case "insertExercise":
      editeur.insererExercice(message.type);
      break;
    case "exercise":
      editeur.exercice(message.change, message.value ?? null);
      break;
    case "listOpen":
      listeOuverte = message.open;
      break;
  }
}

chrome.webview.addEventListener("message", (evenement) => traiter(evenement.data as VersEditeur));

// Ctrl+molette règle le zoom de la fiche, que l'application tient : le zoom propre au moteur n'a pas à s'y ajouter.
window.addEventListener(
  "wheel",
  (evenement) => {
    if (!evenement.ctrlKey || evenement.deltaY === 0) return;
    evenement.preventDefault();
    envoyer({ kind: "zoom", step: evenement.deltaY < 0 ? 1 : -1 });
  },
  { passive: false },
);
envoyer({ kind: "ready" });
