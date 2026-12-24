// Les menus du clic droit d'une fiche : les entrées, l'ordre et les filets de kyfRev (VisualEditor.cs, MarkdownEditor.cs,
// SheetPage.xaml.cs, SheetMenu.cs, AssistantMenus.cs). « app » : l'application le fait, cette page non ; l'entrée reste, grisée.
const FILET = { sorte: "filet" };
const entree = (nom, cle, plus = {}) => ({ sorte: "entree", nom, cle, ...plus });
const rapide = (nom, icone, cle, plus = {}) => ({ sorte: "rapide", nom, icone, cle, ...plus });
const dansApp = (nom, plus = {}) => entree(nom, null, { app: true, ...plus });

const PRESSE_PAPIERS = [rapide("Couper", "couper", "couper"), rapide("Copier", "copier", "copier"), rapide("Coller", "coller", "coller")];
const OUTILS = [["Gras (Ctrl+B)", "gras"], ["Italique (Ctrl+I)", "italique"], ["Souligné (Ctrl+U)", "souligne"], ["Barré", "barre"]];
const MOTS_A_DEFINIR = 3;

/** « Assistant » et ce qu'il propose sur un passage ; rien sans texte à cet endroit. */
export function menuAssistant({ choisi = "", paragraphe = "" }) {
  if (!paragraphe.trim()) return [];
  const terme = (choisi.trim() || paragraphe.trim()).replaceAll("**", "");
  const definit = !terme.includes("\n") && terme.length <= 80 && terme.split(/\s+/).length <= MOTS_A_DEFINIR;
  return [
    dansApp("Reformuler"),
    dansApp("Simplifier"),
    dansApp("Développer"),
    dansApp("Corriger l'orthographe"),
    dansApp("Masquer l'essentiel"),
    ...(definit ? [dansApp("Définir ce mot")] : []),
    FILET,
    dansApp("Demander autre chose…"),
  ];
}
function assistant(passage) {
  const sous = menuAssistant(passage);
  return sous.length > 0 ? [FILET, dansApp("Assistant", { icone: "assistant", geste: "Ctrl+Espace", sous })] : [];
}

/** En écriture, sur la feuille. `brut` : un bloc resté en Markdown ; `code` : c'est un bloc de code. */
export function menuFeuille({ marques = {}, brut = false, code = false, tableau = false, lien = false, choisi, paragraphe }) {
  if (brut) return [...PRESSE_PAPIERS, FILET, entree("Coller sans mise en forme", "coller-brut"), ...(code ? [FILET, entree("Supprimer ce bloc de code", "bloc-moins")] : [])];
  return [
    ...PRESSE_PAPIERS,
    ...OUTILS.map(([nom, cle]) => ({ sorte: "outil", nom, icone: cle, cle, coche: Boolean(marques[cle]) })),
    FILET,
    entree("Coller sans mise en forme", "coller-brut"),
    entree("Autres mises en forme", null, {
      sous: [entree("Exposant", "exposant"), entree("Indice", "indice"), entree("Code dans le texte", "code"), entree("Citation", "citation"), entree("Effacer la mise en forme", "forme-moins")],
    }),
    dansApp(lien ? "Modifier le lien" : "Lien"),
    ...(lien ? [entree("Retirer le lien", "lien-moins")] : []),
    ...(tableau
      ? [
          FILET,
          entree("Insérer une ligne au-dessus", "ligne-avant"),
          entree("Insérer une ligne en dessous", "ligne-apres"),
          entree("Insérer une colonne à gauche", "colonne-avant"),
          entree("Insérer une colonne à droite", "colonne-apres"),
          entree("Supprimer la ligne", "ligne-moins"),
          entree("Supprimer la colonne", "colonne-moins"),
          entree("Supprimer le tableau", "tableau-moins"),
        ]
      : []),
    ...assistant({ choisi, paragraphe }),
  ];
}

/** En écriture, sur le texte Markdown. */
export const menuMarkdown = (passage) => [...PRESSE_PAPIERS, ...assistant(passage)];

/** Le menu de la fiche entière, le même partout dans kyfRev. */
function menuFiche(mode) {
  return [
    ...[["Lire", "lire"], ["Réviser", "reviser"], ["Écrire", "ecrire"]].map(([nom, cle]) => rapide(nom, cle, `mode-${cle}`, { coche: cle === mode, choix: true })),
    FILET,
    dansApp("Reporter à demain"),
    dansApp("Archiver…"),
    dansApp("Notions à ne pas confondre…"),
    FILET,
    dansApp("Renommer…"),
    dansApp("Étiquettes…"),
    dansApp("Déplacer vers…"),
    FILET,
    dansApp("Imprimer…", { geste: "Ctrl+P" }),
    dansApp("Partager…"),
    dansApp("Enregistrer comme modèle…"),
    FILET,
    dansApp("En faire une simple note"),
    FILET,
    dansApp("Supprimer…"),
  ];
}

/** Un passage surligné, ou un terme défini : dans le texte ou dans la colonne des passages. `perdu` : il n'est plus dans la fiche. */
export function menuPassage({ terme = false, perdu = false }) {
  return [
    ...(perdu ? [] : [rapide(terme ? "Afficher la définition" : "Afficher le passage", "afficher", "passage")]),
    rapide(terme ? "Modifier la définition…" : "Modifier le commentaire…", "commentaire", null, { app: true }),
    FILET,
    dansApp(perdu ? "Choisir un autre passage…" : "Modifier le passage…"),
    FILET,
    dansApp(terme ? "Supprimer la définition…" : "Supprimer le passage…"),
  ];
}

/** En lecture et en révision : selon ce qui est sous le pointeur, un texte choisi, un passage, un tableau, ou la fiche. */
export function menuLecture({ mode, choisi = false, passage = null, tableau = false }) {
  const fiche = [FILET, entree("Fiche", null, { sous: menuFiche(mode) })];
  const ecouter = mode === "lire" ? [dansApp("Écouter d'ici")] : [];
  if (choisi) {
    return [
      rapide("Copier", "copier", "copier"),
      rapide("Surligner", "surligner", null, { app: true }),
      rapide("Annoter…", "commentaire", null, { app: true }),
      rapide("Définir…", "dictionnaire", null, { app: true }),
      FILET,
      ...ecouter,
      entree("Tout sélectionner", "tout", { geste: "Ctrl+A" }),
      ...fiche,
    ];
  }
  if (passage) return [...menuPassage(passage), ...fiche];
  if (tableau) return [rapide("Copier le tableau", "tableau", "copier-tableau"), ...fiche];
  return [...menuFiche(mode), ...(ecouter.length > 0 ? [FILET, ...ecouter] : [])];
}
