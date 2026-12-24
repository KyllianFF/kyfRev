// La simulation « Écrire » : une feuille mise en forme et son Markdown, chacune tenue à jour par l'autre. Le texte passe
// toujours par des données (logique/markdown.js) : rien de ce qui est tapé ou collé n'est lu comme du HTML.
import { ecrire, lire, trous } from "./logique/markdown.js";
import { el, pluriel } from "./outils.js";

const TITRES = { 1: "h3", 2: "h4", 3: "h5" };
const NIVEAUX = { H1: 1, H2: 1, H3: 1, H4: 2, H5: 3, H6: 3 };
const BLOCS = new Set(["P", "DIV", "UL", "OL", "LI", "H1", "H2", "H3", "H4", "H5", "H6", "BLOCKQUOTE"]);

const enElements = (morceaux) =>
  morceaux.map(({ texte, gras, italique }) => {
    const dedans = italique ? el("em", {}, texte) : texte;
    return gras ? el("strong", {}, dedans) : dedans;
  });

const feuilleDe = (blocs) =>
  blocs.map((bloc) => {
    if (bloc.genre === "titre") return el(TITRES[bloc.niveau], {}, ...enElements(bloc.morceaux));
    if (bloc.genre === "liste") return el("ul", {}, ...bloc.points.map((point) => el("li", {}, ...enElements(point))));
    return el("p", {}, ...enElements(bloc.morceaux));
  });

/** La feuille telle qu'elle est, en blocs : ce qu'un navigateur y met en écrivant est ramené à ce que nous connaissons. */
function blocsDe(feuille) {
  const blocs = [];
  let ouvert = null;
  const ouvrir = (bloc) => {
    ouvert = bloc;
    blocs.push(bloc);
    return bloc;
  };
  const poser = (texte, style) => {
    if (!ouvert) ouvrir({ genre: "texte", morceaux: [] });
    const morceaux = ouvert.genre === "liste" ? ouvert.points.at(-1) : ouvert.morceaux;
    morceaux.push({ texte: texte.replaceAll("\u00a0", " ").replaceAll("\n", " "), ...style });
  };
  const parcourir = (noeud, style) => {
    for (const enfant of noeud.childNodes) {
      if (enfant.nodeType === Node.TEXT_NODE) {
        if (enfant.data) poser(enfant.data, style);
      } else if (enfant.nodeName === "BR") {
        if (ouvert?.genre === "texte") ouvert = null;
      } else if (enfant.nodeType === Node.ELEMENT_NODE) {
        const nom = enfant.nodeName;
        if (nom === "UL" || nom === "OL") {
          ouvert = null;
        } else if (nom === "LI") {
          if (blocs.at(-1)?.genre === "liste" && ouvert?.genre === "liste") ouvert.points.push([]);
          else ouvrir({ genre: "liste", points: [[]] });
        } else if (NIVEAUX[nom]) {
          ouvrir({ genre: "titre", niveau: NIVEAUX[nom], morceaux: [] });
        } else if (BLOCS.has(nom) && ouvert?.genre !== "liste") {
          ouvert = null;
        }
        const poids = enfant.style?.fontWeight;
        parcourir(enfant, {
          gras: (style.gras || nom === "B" || nom === "STRONG" || poids === "bold" || Number(poids) >= 600) && poids !== "normal",
          italique: style.italique || nom === "I" || nom === "EM" || enfant.style?.fontStyle === "italic",
        });
        if (BLOCS.has(nom) && nom !== "LI") ouvert = null;
      }
    }
  };
  parcourir(feuille, { gras: false, italique: false });
  return blocs;
}

export function monterEcrire(atelier) {
  const feuille = atelier.querySelector("[data-forme]");
  const source = atelier.querySelector("[data-markdown]");
  const compte = atelier.querySelector("[data-trous]");
  const boutons = [...atelier.querySelectorAll("[data-format]")];
  let dernier = feuille;
  let plage = null;

  const compter = (blocs) => {
    const mots = trous(blocs).length;
    const dit = mots === 0 ? "Mettez un mot en gras : il deviendra un trou à retrouver en révision." : `${pluriel(mots, "passage")} en gras : autant de trous à retrouver en révision.`;
    if (compte.textContent !== dit) compte.textContent = dit;
  };
  const deLaFeuille = () => {
    const blocs = blocsDe(feuille);
    source.value = ecrire(blocs);
    compter(blocs);
  };
  const duMarkdown = () => {
    const blocs = lire(source.value);
    feuille.replaceChildren(...feuilleDe(blocs));
    plage = null;
    compter(blocs);
  };

  // Dans la feuille : les commandes du navigateur, qui gardent l'annulation (Ctrl+Z).
  const commande = (nom, valeur) => document.execCommand(nom, false, valeur);
  const etat = (nom) => document.queryCommandState(nom);
  const dansUnTitre = () => {
    const noeud = document.getSelection()?.anchorNode;
    const element = noeud?.nodeType === Node.TEXT_NODE ? noeud.parentElement : noeud;
    return Boolean(element && feuille.contains(element) && element.closest("h3, h4, h5"));
  };
  function formerFeuille(format) {
    feuille.focus();
    if (plage) {
      const selection = document.getSelection();
      selection.removeAllRanges();
      selection.addRange(plage);
    }
    if (format === "gras") commande("bold");
    else if (format === "italique") commande("italic");
    else if (format === "liste") commande("insertUnorderedList");
    else commande("formatBlock", dansUnTitre() ? "p" : "h4");
    deLaFeuille();
    dessinerBoutons();
  }

  // Dans le Markdown : les signes, autour de la sélection ou en tête de ligne.
  function remplacer(de, a, texte, debut, fin) {
    source.focus();
    source.setSelectionRange(de, a);
    if (!commande("insertText", texte)) source.setRangeText(texte, de, a);
    source.setSelectionRange(debut, fin);
  }
  function formerSource(format) {
    const { selectionStart: de, selectionEnd: a, value } = source;
    if (format === "gras" || format === "italique") {
      const signe = format === "gras" ? "**" : "*";
      const n = signe.length;
      const choisi = value.slice(de, a);
      const entoure = value.slice(de - n, de) === signe && value.slice(a, a + n) === signe;
      if (entoure) remplacer(de - n, a + n, choisi, de - n, a - n);
      else remplacer(de, a, `${signe}${choisi}${signe}`, de + n, a + n);
    } else {
      const debut = value.lastIndexOf("\n", de - 1) + 1;
      const finLigne = value.indexOf("\n", a);
      const fin = finLigne < 0 ? value.length : finLigne;
      const signe = format === "titre" ? "## " : "- ";
      const lignes = value.slice(debut, fin).split("\n");
      const dejaFait = lignes.every((ligne) => ligne.startsWith(signe));
      const texte = lignes.map((ligne) => (dejaFait ? ligne.slice(signe.length) : signe + ligne.replace(/^(#{1,3}|[-*]) /, ""))).join("\n");
      remplacer(debut, fin, texte, debut, debut + texte.length);
    }
    duMarkdown();
  }

  const former = (format) => (dernier === source ? formerSource(format) : formerFeuille(format));

  function dessinerBoutons() {
    const ici = dernier === feuille && plage !== null;
    const actifs = { gras: ici && etat("bold"), italique: ici && etat("italic"), liste: ici && etat("insertUnorderedList"), titre: ici && dansUnTitre() };
    if (actifs.titre) actifs.gras = false;
    for (const bouton of boutons) bouton.setAttribute("aria-pressed", String(Boolean(actifs[bouton.dataset.format])));
  }

  for (const bouton of boutons) {
    bouton.addEventListener("pointerdown", (evenement) => evenement.preventDefault());
    bouton.addEventListener("mousedown", (evenement) => evenement.preventDefault());
    bouton.addEventListener("click", () => former(bouton.dataset.format));
  }
  document.addEventListener("selectionchange", () => {
    const selection = document.getSelection();
    if (!selection.rangeCount || !feuille.contains(selection.anchorNode)) return;
    plage = selection.getRangeAt(0).cloneRange();
    dessinerBoutons();
  });
  feuille.addEventListener("focus", () => {
    dernier = feuille;
    commande("defaultParagraphSeparator", "p");
    commande("styleWithCSS", false);
  });
  source.addEventListener("focus", () => {
    dernier = source;
    dessinerBoutons();
  });
  feuille.addEventListener("input", deLaFeuille);
  source.addEventListener("input", duMarkdown);
  // Collé ou déposé : le texte seul, jamais la mise en forme d'une autre page.
  feuille.addEventListener("paste", (evenement) => {
    evenement.preventDefault();
    commande("insertText", evenement.clipboardData.getData("text/plain"));
  });
  feuille.addEventListener("drop", (evenement) => evenement.preventDefault());
  source.addEventListener("keydown", (evenement) => {
    const format = { b: "gras", i: "italique" }[evenement.key.toLowerCase()];
    if (!format || !(evenement.ctrlKey || evenement.metaKey) || evenement.altKey || evenement.shiftKey) return;
    evenement.preventDefault();
    formerSource(format);
  });

  duMarkdown();
}
