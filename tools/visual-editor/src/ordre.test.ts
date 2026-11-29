// « À réviser dans l'ordre » (rangée 33C) : la ligne au-dessus d'une liste numérotée, lue et réécrite sans rien perdre.

import type { Node } from "prosemirror-model";
import { history, undo } from "prosemirror-history";
import { EditorState, TextSelection, type Transaction } from "prosemirror-state";
import { describe, expect, it } from "vitest";
import { depuisMarkdown, versMarkdown } from "./markdown";
import { avecLigneOrdre, estLigneOrdre, listeDansLOrdre, sansLigneOrdre } from "./ordre";
import { schema } from "./schema";

const n = schema.nodes;

/** Les genres de tous les nœuds du document, dans l'ordre. */
const genres = (doc: Node) => {
  const liste: string[] = [];
  doc.descendants((noeud) => void liste.push(noeud.type.name));
  return liste;
};

/** Les listes numérotées du document et leur attribut. */
const listes = (doc: Node) => {
  const trouvees: boolean[] = [];
  doc.descendants((noeud) => void (noeud.type === n.ordered_list && trouvees.push(noeud.attrs.ordre as boolean)));
  return trouvees;
};

/** Un état dont le curseur est au début du premier texte `texte`, avec l'historique. */
function etatSur(source: string, texte: string): EditorState {
  const { doc } = depuisMarkdown(source);
  let position = -1;
  doc.descendants((noeud, debut) => {
    if (position < 0 && noeud.isText && noeud.text?.includes(texte)) position = debut + (noeud.text?.indexOf(texte) ?? 0);
    return position < 0;
  });
  expect(position).toBeGreaterThan(0);
  return EditorState.create({ doc, plugins: [history()], selection: TextSelection.create(doc, position) });
}

/** Ce que fait le bouton : l'attribut basculé sur la liste du curseur. */
function basculer(etat: EditorState): Transaction {
  const liste = listeDansLOrdre(etat);
  expect(liste).not.toBeNull();
  return etat.tr.setNodeAttribute(liste?.pos ?? 0, "ordre", !liste?.noeud.attrs.ordre);
}

const OSI = "## Les sept couches, de bas en haut\n<!-- kyfrev liste ordre -->\n1. Physique\n2. Liaison de données\n3. Réseau\n";

describe("la ligne d'une liste à réviser dans l'ordre", () => {
  it("se reconnaît avec la tolérance de la lecture, et rien d'autre", () => {
    expect(estLigneOrdre("<!-- kyfrev liste ordre -->")).toBe(true);
    expect(estLigneOrdre("   <!--kyfrev liste ordre-->  ")).toBe(true);
    expect(estLigneOrdre("    <!-- kyfrev liste ordre -->")).toBe(false);
    expect(estLigneOrdre("<!-- kyfrev liste -->")).toBe(false);
    expect(estLigneOrdre("<!-- kyfrev liste ordre --> et du texte")).toBe(false);
  });

  it("va à la liste : plus de paragraphe ni de bloc Markdown, et la fiche se réécrit à l'octet", () => {
    const origine = depuisMarkdown(OSI);
    expect(genres(origine.doc)).not.toContain("brut");
    expect(origine.doc.childCount).toBe(2);
    expect(origine.doc.child(1).type).toBe(n.ordered_list);
    expect(origine.doc.child(1).attrs.ordre).toBe(true);
    expect(origine.doc.textContent).not.toContain("kyfrev");
    expect(versMarkdown(origine.doc, origine)).toBe(OSI);
    // Réécrite de zéro, la liste garde sa ligne, juste au-dessus d'elle ; les blocs sont séparés d'une ligne vide.
    expect(versMarkdown(origine.doc, null)).toBe(OSI.replace("haut\n", "haut\n\n"));
  });

  it("se lit aussi séparée par une ligne vide, devant une liste qui ne commence pas à 1, ou dans une citation", () => {
    for (const texte of [
      "Avant.\n\n<!-- kyfrev liste ordre -->\n\n1. Un\n2. Deux\n",
      "<!-- kyfrev liste ordre -->\n\n3. Trois\n4. Quatre\n",
      "> <!-- kyfrev liste ordre -->\n> 1. Un\n> 2. Deux\n",
      "  <!--kyfrev liste ordre -->\n1) Un\n2) Deux\n",
    ]) {
      const origine = depuisMarkdown(texte);
      expect(listes(origine.doc)).toEqual([true]);
      expect(genres(origine.doc)).not.toContain("brut");
      expect(versMarkdown(origine.doc, origine)).toBe(texte);
      // Réécrite de zéro puis relue, elle est toujours à réviser dans l'ordre.
      expect(listes(depuisMarkdown(versMarkdown(origine.doc, null)).doc)).toEqual([true]);
    }
  });

  it("reste un paragraphe ordinaire ailleurs : au-dessus d'une liste à puces, d'un paragraphe, ou au milieu d'un paragraphe", () => {
    for (const texte of [
      "<!-- kyfrev liste ordre -->\n- Un\n- Deux\n",
      "<!-- kyfrev liste ordre -->\n\nUn paragraphe.\n",
      "Un texte\n<!-- kyfrev liste ordre -->\n\n1. Un\n",
      "<!-- kyfrev liste ordre -->\n<!-- kyfrev liste ordre -->\n1. Un\n",
    ]) {
      const origine = depuisMarkdown(texte);
      expect(listes(origine.doc).includes(true)).toBe(false);
      expect(versMarkdown(origine.doc, origine)).toBe(texte);
    }
  });

  it("ne change rien à une fiche qui ne s'en sert pas", () => {
    const texte = "# Titre\n\n1.  Un  \n2) Deux\n\n3. Trois\n   suite\n\n- puce\n\n10. Dix\n";
    const origine = depuisMarkdown(texte);
    expect(listes(origine.doc).includes(true)).toBe(false);
    expect(versMarkdown(origine.doc, origine)).toBe(texte);
  });
});

describe("le bouton « À réviser dans l'ordre »", () => {
  it("pose la ligne au-dessus de la liste, sans toucher à son texte, et Ctrl+Z la retire", () => {
    const source = "# Titre\n\nAvant.\n\n1.  Physique *forte*\n2) Liaison\n\nAprès.\n";
    const origine = depuisMarkdown(source);
    const etat = etatSur(source, "Physique");
    const apres = etat.apply(basculer(etat));
    expect(versMarkdown(apres.doc, origine)).toBe(
      "# Titre\n\nAvant.\n\n<!-- kyfrev liste ordre -->\n1.  Physique *forte*\n2) Liaison\n\nAprès.\n",
    );
    let defait: EditorState = apres;
    undo(apres, (tr) => {
      defait = apres.apply(tr);
    });
    expect(versMarkdown(defait.doc, origine)).toBe(source);
  });

  it("la retire, avec les lignes vides qui la séparaient de la liste", () => {
    for (const [source, attendu] of [
      [OSI, "## Les sept couches, de bas en haut\n1. Physique\n2. Liaison de données\n3. Réseau\n"],
      ["Avant.\n\n<!-- kyfrev liste ordre -->\n\n3. Trois\n4. Quatre\n", "Avant.\n\n3. Trois\n4. Quatre\n"],
    ] as const) {
      const origine = depuisMarkdown(source);
      const etat = etatSur(source, source.includes("Physique") ? "Physique" : "Trois");
      expect(listeDansLOrdre(etat)?.noeud.attrs.ordre).toBe(true);
      const apres = etat.apply(basculer(etat));
      expect(versMarkdown(apres.doc, origine)).toBe(attendu);
      // Remise, la fiche redevient celle d'origine.
      expect(versMarkdown(apres.apply(basculer(apres)).doc, origine)).toBe(source);
    }
  });

  it("sépare la ligne d'un paragraphe collé à la liste, mais la laisse collée sous un titre", () => {
    const sousParagraphe = "Les couches :\n1. Physique\n2. Liaison\n";
    const origine = depuisMarkdown(sousParagraphe);
    const etat = etatSur(sousParagraphe, "Physique");
    const ecrit = versMarkdown(etat.apply(basculer(etat)).doc, origine);
    expect(ecrit).toBe("Les couches :\n\n<!-- kyfrev liste ordre -->\n1. Physique\n2. Liaison\n");
    expect(listes(depuisMarkdown(ecrit).doc)).toEqual([true]);

    const sousTitre = "## Couches\n1. Physique\n";
    const etatTitre = etatSur(sousTitre, "Physique");
    expect(versMarkdown(etatTitre.apply(basculer(etatTitre)).doc, depuisMarkdown(sousTitre))).toBe(
      "## Couches\n<!-- kyfrev liste ordre -->\n1. Physique\n",
    );
  });

  it("laisse une ligne vide devant une liste qui ne pourrait pas suivre la ligne", () => {
    expect(avecLigneOrdre("3. Trois", 3)).toBe("<!-- kyfrev liste ordre -->\n\n3. Trois");
    expect(avecLigneOrdre("1.\n2. Deux", 1)).toBe("<!-- kyfrev liste ordre -->\n\n1.\n2. Deux");
    expect(avecLigneOrdre("1. Un", 1)).toBe("<!-- kyfrev liste ordre -->\n1. Un");
    expect(sansLigneOrdre("<!-- kyfrev liste ordre -->\n\n\n3. Trois")).toBe("3. Trois");
    expect(sansLigneOrdre("1. Un")).toBe("1. Un");
    const source = "Avant.\n\n3. Trois\n4. Quatre\n";
    const etat = etatSur(source, "Trois");
    const ecrit = versMarkdown(etat.apply(basculer(etat)).doc, depuisMarkdown(source));
    expect(ecrit).toBe("Avant.\n\n<!-- kyfrev liste ordre -->\n\n3. Trois\n4. Quatre\n");
    expect(listes(depuisMarkdown(ecrit).doc)).toEqual([true]);
  });

  it("écrit la liste changée aussi quand elle est réécrite, et ses voisines restent telles quelles", () => {
    const source = "1. Un\n2. Deux\n\nEntre.\n\n1. Autre\n";
    const origine = depuisMarkdown(source);
    const etat = etatSur(source, "Deux");
    let apres = etat.apply(basculer(etat));
    // Le texte d'un élément change : la liste se réécrit, avec sa ligne.
    apres = apres.apply(apres.tr.insertText(" bis", apres.selection.from + 4));
    expect(versMarkdown(apres.doc, origine)).toBe("<!-- kyfrev liste ordre -->\n1. Un\n2. Deux bis\n\nEntre.\n\n1. Autre\n");
  });

  it("ne vise que la liste du dehors : jamais une liste rangée dans une autre, ni sous une liste à puces", () => {
    const source = "1. Un\n\n   1. Sous-point\n\n2. Deux\n\n- Puce\n\n  1. Dans une puce\n\n> 1. Cité\n\nTexte.\n";
    const dans = (texte: string) => listeDansLOrdre(etatSur(source, texte));
    const exterieure = dans("Un");
    expect(exterieure?.noeud.childCount).toBe(2);
    expect(dans("Sous-point")?.pos).toBe(exterieure?.pos);
    expect(dans("Dans une puce")).toBeNull();
    expect(dans("Puce")).toBeNull();
    expect(dans("Texte.")).toBeNull();
    expect(dans("Cité")?.noeud.type).toBe(n.ordered_list);
  });

  it("garde une liste rangée dans une liste serrée lisible, en la séparant d'une ligne vide", () => {
    const { doc } = depuisMarkdown("1. Un\n   1. Sous-point\n2. Deux\n");
    const exterieure = doc.child(0);
    expect(exterieure.attrs.tight).toBe(true);
    let interieure = -1;
    doc.descendants((noeud, position) => {
      if (noeud.type === n.ordered_list && noeud !== exterieure) interieure = position;
    });
    expect(doc.nodeAt(interieure)?.type).toBe(n.ordered_list);
    const ecrit = versMarkdown(EditorState.create({ doc }).tr.setNodeAttribute(interieure, "ordre", true).doc, null);
    expect(ecrit).toBe("1. Un\n\n   <!-- kyfrev liste ordre -->\n   1. Sous-point\n2. Deux\n");
    expect(listes(depuisMarkdown(ecrit).doc)).toEqual([false, true]);
  });
});
