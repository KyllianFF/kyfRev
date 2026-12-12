import { type Fragment, Slice } from "prosemirror-model";
import { describe, expect, it } from "vitest";
import { echangeDExtrait, passageDe } from "./extrait";
import { depuisMarkdown, versMarkdown } from "./markdown";

/** Le texte de la fiche après l'échange, ou rien s'il n'y en a pas. */
function apres(texte: string, extrait: string, propose: string): string | null {
  const origine = depuisMarkdown(texte);
  const echange = echangeDExtrait(origine.doc, origine, extrait, propose);
  if (!echange) return null;
  return versMarkdown(origine.doc.replace(echange.de, echange.a, sliceDe(echange.contenu)), origine);
}

const sliceDe = (contenu: Fragment) => new Slice(contenu, 0, 0);

const fiche = "# Titre\n\nLa mitose a *quatre* phases.\n\n- prophase\n- métaphase\n\nFin du cours.\n";

describe("remplacer un extrait de Markdown", () => {
  it("ne récrit que le bloc touché", () => {
    expect(apres(fiche, "a *quatre* phases", "comporte **quatre** phases")).toBe(
      "# Titre\n\nLa mitose comporte **quatre** phases.\n\n- prophase\n- métaphase\n\nFin du cours.\n",
    );
  });

  it("masque un passage par le surlignage", () => {
    expect(apres(fiche, "Fin du cours.", "Fin du ==cours==.")).toBe(
      "# Titre\n\nLa mitose a *quatre* phases.\n\n- prophase\n- métaphase\n\nFin du ==cours==.\n",
    );
  });

  it("ajoute un bloc après un autre", () => {
    expect(apres(fiche, "Fin du cours.", "Fin du cours.\n\nÀ revoir : la méiose.")).toBe(
      "# Titre\n\nLa mitose a *quatre* phases.\n\n- prophase\n- métaphase\n\nFin du cours.\n\nÀ revoir : la méiose.\n",
    );
  });

  it("remplace un extrait à cheval sur deux blocs", () => {
    expect(apres(fiche, "phases.\n\n- prophase", "phases :\n\n- interphase\n- prophase")).toBe(
      "# Titre\n\nLa mitose a *quatre* phases :\n\n- interphase\n- prophase\n- métaphase\n\nFin du cours.\n",
    );
  });

  it("retire un bloc entier", () => {
    expect(apres(fiche, "Fin du cours.\n", "")).toBe("# Titre\n\nLa mitose a *quatre* phases.\n\n- prophase\n- métaphase\n");
  });

  it("ne fait rien sans l'extrait, sans changement ou sans extrait", () => {
    expect(apres(fiche, "absent", "x")).toBeNull();
    expect(apres(fiche, "Fin du cours.", "Fin du cours.")).toBeNull();
    expect(apres(fiche, "", "x")).toBeNull();
  });

  it("prend la première occurrence", () => {
    expect(apres("un mot\n\nun mot\n", "mot", "terme")).toBe("un terme\n\nun mot\n");
  });
});

/** Le passage visé quand on choisit ce texte dans la fiche (du début de `debut` à la fin de `fin`). */
function vise(texte: string, debut: string, fin = debut) {
  const origine = depuisMarkdown(texte);
  const ou = (mot: string, apresLui: boolean) => {
    let trouve = -1;
    origine.doc.descendants((noeud, position) => {
      if (trouve < 0 && noeud.isText && noeud.text!.includes(mot)) trouve = position + noeud.text!.indexOf(mot) + (apresLui ? mot.length : 0);
    });
    return trouve;
  };
  return passageDe(origine.doc, origine, ou(debut, false), fin === "" ? ou(debut, false) : ou(fin, true));
}

describe("le passage visé pour l'assistant", () => {
  const cours = "# Titre\n\nLa mitose a *quatre* phases, __bien__ distinctes.\n\n- prophase\n- métaphase\n\n```\ncode ici\n```\n\nFin du cours.\n";

  it("rend la sélection et son paragraphe, tel que la fiche l'écrit", () => {
    expect(vise(cours, "mitose", "phases")).toEqual({
      selection: "mitose a *quatre* phases",
      paragraph: "La mitose a *quatre* phases, __bien__ distinctes.",
    });
  });

  it("sans sélection, rend le paragraphe du curseur", () => {
    expect(vise(cours, "Fin du", "")).toEqual({ selection: null, paragraph: "Fin du cours." });
  });

  it("à cheval sur plusieurs blocs, rend ces blocs entiers", () => {
    expect(vise(cours, "distinctes", "prophase")).toEqual({
      selection: null,
      paragraph: "La mitose a *quatre* phases, __bien__ distinctes.\n\n- prophase\n- métaphase",
    });
  });

  it("dans une liste, rend la liste", () => {
    expect(vise(cours, "métaphase")).toEqual({ selection: "métaphase", paragraph: "- prophase\n- métaphase" });
  });

  it("ne rend rien dans du code", () => {
    expect(vise(cours, "code ici")).toEqual({ selection: null, paragraph: null });
  });

  it("ne rend rien dans une fiche vide", () => {
    const vide = depuisMarkdown("");
    expect(passageDe(vide.doc, vide, 0, 0).paragraph).toBeNull();
  });

  it("le paragraphe rendu se remplace dans la fiche", () => {
    const passage = vise(cours, "mitose", "phases");
    expect(apres(cours, passage.paragraph!, passage.paragraph!.replace(passage.selection!, "division compte *quatre* phases"))).toBe(
      // Le bloc récrit prend l'écriture de l'éditeur (le gras en **) ; les autres gardent la leur.
      cours.replace("mitose a *quatre* phases", "division compte *quatre* phases").replace("__bien__", "**bien**"),
    );
  });
});
