import { type Fragment, Slice } from "prosemirror-model";
import { describe, expect, it } from "vitest";
import { echangeDExtrait } from "./extrait";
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
