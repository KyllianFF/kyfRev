// Un exercice dans l'éditeur visuel (rangée 38A) : ce que la carte lit du bloc, ce que l'onglet Exercice y écrit, et le
// Markdown qui ne change pas de forme.

import { history, undo } from "prosemirror-history";
import { EditorState, NodeSelection, TextSelection } from "prosemirror-state";
import { describe, expect, it } from "vitest";
import { etatExercice, exerciceChoisi, insertionExercice, ouvrirLesReglages, reglage, sortirDeLExercice } from "./carte-exercice";
import { aDire, enClair, estExercice, exemple, graineDe, inconnu, lire, regler, typeDe } from "./exercice";
import { depuisMarkdown, versMarkdown } from "./markdown";
import { schema } from "./schema";

const bloc = (info: string, code = "") => ({ info, code });

describe("le bloc d'un exercice", () => {
  it("se lit comme côté application : types, accents, casse, valeurs conseillées", () => {
    expect(typeDe("exercice type=sous-reseau")).toBe("sous-reseau");
    expect(typeDe("exercice type=Sous-réseaux")).toBe("sous-reseau");
    expect(typeDe('exercice type="ipv4"')).toBe("sous-reseau");
    expect(typeDe("exercice type=hexa")).toBe("hexadecimal");
    expect(typeDe("exercice type=VLSM")).toBe("vlsm");
    expect(typeDe("exercice type=binaire")).toBe("binaire");
    expect(typeDe("exercice type=autre")).toBeNull();
    expect(typeDe("exercice")).toBeNull();
    expect(estExercice("exercice type=vlsm")).toBe(true);
    expect(estExercice("Exercice")).toBe(true);
    expect(estExercice("exercices")).toBe(false);

    const neuf = lire("exercice type=sous-reseau", "");
    expect(neuf).toMatchObject({ masques: [24, 30], reseau: [24, 24], besoins: 3, toutes: false, bits: 8, chiffres: 2, questions: 3 });
    const regle = lire("exercice type=vlsm", "Réseau : /20\nbesoins: 9\nAdresses: Toutes\nune ligne libre\nmasques: 30-12");
    expect(regle).toMatchObject({ reseau: [20, 20], besoins: 5, toutes: true, masques: [12, 30] });
    expect(lire("exercice type=binaire", "bits: 2\nquestions: 0").bits).toBe(4);
    expect(lire("exercice type=binaire", "bits: 2\nquestions: 0").questions).toBe(1);
    expect(lire("exercice type=binaire", "bits: beaucoup").bits).toBe(8);
  });

  it("dit ses réglages en clair, et au lecteur d'écran", () => {
    expect(enClair(lire("exercice type=sous-reseau", "masques: /26 à /30"))).toEqual(["masques /26 à /30", "adresses privées"]);
    expect(enClair(lire("exercice type=sous-reseau", "masques: /26\nadresses: toutes"))).toEqual(["masque /26", "toutes les adresses"]);
    expect(enClair(lire("exercice type=vlsm", "besoins: 4"))).toEqual(["réseau /24", "4 besoins", "adresses privées"]);
    expect(enClair(lire("exercice type=binaire", "questions: 1"))).toEqual(["8 bits", "1 question"]);
    expect(enClair(lire("exercice type=hexa", "chiffres: 1"))).toEqual(["1 chiffre", "3 questions"]);
    expect(enClair(lire("exercice type=autre", ""))).toEqual([]);
    expect(aDire(lire("exercice type=sous-reseau", "masques: /26 à /30"))).toBe(
      "Exercice, sous-réseaux IPv4, masques /26 à /30, adresses privées. Entrée pour le régler.",
    );
    expect(aDire(lire("exercice type=autre", ""))).toBe(
      "Exercice, Type d'exercice « autre » inconnu : sous-reseau, vlsm, binaire, hexadecimal. Entrée pour le régler.",
    );
    expect(inconnu("")).toBe("Bloc d'exercice sans type : écrivez « type= » suivi de sous-reseau, vlsm, binaire, hexadecimal.");
  });
});

describe("l'onglet Exercice", () => {
  it("écrit chaque réglage, et l'efface quand il revient à sa valeur conseillée", () => {
    const sousReseau = bloc("exercice type=sous-reseau");
    const masques = regler(sousReseau, "masques-de", "26");
    expect(masques).toEqual(bloc("exercice type=sous-reseau", "masques: /26 à /30"));
    expect(regler(masques!, "masques-a", "26")).toEqual(bloc("exercice type=sous-reseau", "masques: /26"));
    // Le plus grand passe sous le plus petit : le plus petit suit.
    expect(regler(masques!, "masques-a", "20")).toEqual(bloc("exercice type=sous-reseau", "masques: /20"));
    expect(regler(masques!, "masques-de", "24")).toEqual(sousReseau);
    expect(regler(sousReseau, "adresses", "toutes")).toEqual(bloc("exercice type=sous-reseau", "adresses: toutes"));
    expect(regler(bloc("exercice type=sous-reseau", "adresses: toutes"), "adresses", "privees")).toEqual(sousReseau);

    const vlsm = bloc("exercice type=vlsm");
    expect(regler(vlsm, "reseau", "22")).toEqual(bloc("exercice type=vlsm", "reseau: /22"));
    expect(regler(bloc("exercice type=vlsm", "reseau: /22"), "reseau", "24")).toEqual(vlsm);
    expect(regler(vlsm, "besoins", "5")).toEqual(bloc("exercice type=vlsm", "besoins: 5"));
    expect(regler(bloc("exercice type=vlsm", "besoins: 5"), "besoins", "3")).toEqual(vlsm);
    expect(regler(vlsm, "adresses", "toutes")).toEqual(bloc("exercice type=vlsm", "adresses: toutes"));

    const binaire = bloc("exercice type=binaire");
    expect(regler(binaire, "bits", "12")).toEqual(bloc("exercice type=binaire", "bits: 12"));
    expect(regler(bloc("exercice type=binaire", "bits: 12"), "bits", "8")).toEqual(binaire);
    expect(regler(binaire, "questions", "6")).toEqual(bloc("exercice type=binaire", "questions: 6"));
    expect(regler(bloc("exercice type=binaire", "questions: 6"), "questions", "3")).toEqual(binaire);

    const hexa = bloc("exercice type=hexadecimal");
    expect(regler(hexa, "chiffres", "4")).toEqual(bloc("exercice type=hexadecimal", "chiffres: 4"));
    expect(regler(bloc("exercice type=hexadecimal", "chiffres: 4"), "chiffres", "2")).toEqual(hexa);
    expect(regler(hexa, "questions", "1")).toEqual(bloc("exercice type=hexadecimal", "questions: 1"));
  });

  it("borne les nombres, et refuse ce qui ne sert pas à ce type", () => {
    expect(regler(bloc("exercice type=binaire"), "bits", "40")).toEqual(bloc("exercice type=binaire", "bits: 16"));
    expect(regler(bloc("exercice type=sous-reseau"), "masques-de", "/2")).toEqual(bloc("exercice type=sous-reseau", "masques: /8 à /30"));
    expect(regler(bloc("exercice type=binaire"), "bits", "beaucoup")).toBeNull();
    expect(regler(bloc("exercice type=binaire"), "chiffres", "3")).toBeNull();
    expect(regler(bloc("exercice type=binaire"), "masques-de", "26")).toBeNull();
    expect(regler(bloc("exercice type=sous-reseau"), "adresses", "ailleurs")).toBeNull();
    expect(regler(bloc("exercice type=sous-reseau"), "inconnu", "1")).toBeNull();
    expect(regler(bloc("exercice type=autre"), "bits", "12")).toBeNull();
    expect(regler(bloc("exercice type=sous-reseau"), "masques-de", null)).toBeNull();
    expect(regler(bloc("exercice type=vlsm"), "reseau", "x")).toBeNull();
    expect(regler(bloc("exercice type=sous-reseau"), "masques-de", "x")).toBeNull();
  });

  it("garde à sa place une ligne déjà écrite, et les lignes qu'il ne connaît pas", () => {
    const ecrit = bloc("exercice type=sous-reseau", "% mon commentaire\nMasques: /26 à /30\nadresses: privées\nmasques: /25");
    // Deux lignes pour la même clé : la dernière valait (/25, comme côté application) ; la première prend la nouvelle
    // valeur, la seconde s'en va, et « adresses: privées », écrit à la main, ne bouge pas.
    expect(regler(ecrit, "masques-de", "27")).toEqual(bloc("exercice type=sous-reseau", "% mon commentaire\nmasques: /27\nadresses: privées"));
    // Déjà écrit ainsi, à la casse et aux espaces près : la ligne reste telle quelle.
    expect(regler(bloc("exercice type=sous-reseau", "Masques : /26 à /30"), "masques-a", "30")).toEqual(bloc("exercice type=sous-reseau", "Masques : /26 à /30"));
  });

  it("change de type en gardant ce qui sert encore", () => {
    const sousReseau = bloc("exercice type=sous-reseau", "masques: /26 à /30\nadresses: toutes\nune note");
    expect(regler(sousReseau, "type", "vlsm")).toEqual(bloc("exercice type=vlsm", "adresses: toutes\nune note"));
    expect(regler(bloc("exercice type=binaire", "bits: 12\nquestions: 5"), "type", "hexadecimal")).toEqual(bloc("exercice type=hexadecimal", "questions: 5"));
    expect(regler(bloc("exercice   type=Binaire  autre=1", ""), "type", "vlsm")).toEqual(bloc("exercice   type=vlsm  autre=1", ""));
    expect(regler(bloc("exercice", ""), "type", "binaire")).toEqual(bloc("exercice type=binaire", ""));
    expect(regler(bloc("exercice type=autre", ""), "type", "sous-reseau")).toEqual(bloc("exercice type=sous-reseau", ""));
    expect(regler(sousReseau, "type", "chimie")).toBeNull();
  });
});

describe("l'exemple de la carte", () => {
  it("suit les réglages, et ne change qu'avec la graine", () => {
    const graine = graineDe("exercice type=sous-reseau\n");
    const sousReseau = exemple(lire("exercice type=sous-reseau", "masques: /27"), graine)!;
    expect(sousReseau.champs).toEqual(["Réseau", "Diffusion", "Première adresse", "Nombre d'hôtes"]);
    const donne = sousReseau.enonce.find((morceau) => morceau.valeur)!.texte;
    expect(donne).toMatch(/^(10|172|192)\.\d+\.\d+\.\d+\/27$/);
    expect(exemple(lire("exercice type=sous-reseau", "masques: /27"), graine)).toEqual(sousReseau);
    const autres = new Set(Array.from({ length: 8 }, (_, rang) => exemple(lire("exercice type=sous-reseau", ""), rang + 1)!.enonce[1]!.texte));
    expect(autres.size).toBeGreaterThan(1);
    for (let rang = 0; rang < 40; rang++) {
      const ailleurs = exemple(lire("exercice type=sous-reseau", "masques: /8 à /30\nadresses: toutes"), rang)!.enonce[1]!.texte;
      const [premier, prefixe] = [Number(ailleurs.split(".")[0]), Number(ailleurs.split("/")[1])];
      expect(premier).toBeGreaterThanOrEqual(1);
      expect(premier).toBeLessThanOrEqual(223);
      expect(premier).not.toBe(127);
      expect(prefixe).toBeGreaterThanOrEqual(8);
    }

    const vlsm = exemple(lire("exercice type=vlsm", "besoins: 4"), 7)!;
    expect(vlsm.enonce.map((morceau) => morceau.texte).join("")).toMatch(/^Exemple : découpez .+\/24 pour .+ hôtes, du plus grand au plus petit\.$/);
    expect(vlsm.champs.length).toBeGreaterThanOrEqual(2);
    const comptes = vlsm.champs.map((champ) => Number(/\d+/.exec(champ)![0]));
    expect([...comptes].sort((a, b) => b - a)).toEqual(comptes);

    const binaire = exemple(lire("exercice type=binaire", "bits: 12\nquestions: 6"), 3)!;
    expect(binaire.champs).toHaveLength(6);
    for (const champ of binaire.champs) expect(champ).toMatch(/^(\d+ en binaire|[01]{4} [01]{4} [01]{4} en décimal)$/);
    const hexa = exemple(lire("exercice type=hexadecimal", "chiffres: 1\nquestions: 6"), 5)!;
    for (const champ of hexa.champs) expect(champ).toMatch(/^(\d+ en hexadécimal|0x[0-9A-F] en décimal)$/);
    expect(exemple(lire("exercice type=binaire", "bits: 4"), 1)!.champs.every((champ) => /^(\d+ en binaire|[01]{4} en décimal)$/.test(champ))).toBe(true);
    expect(exemple(lire("exercice type=autre", ""), 1)).toBeNull();
  });
});

describe("la carte dans la fiche", () => {
  const etat = (texte: string) => EditorState.create({ doc: depuisMarkdown(texte).doc, plugins: [history()] });
  const choisir = (avant: EditorState) => {
    let position = -1;
    avant.doc.descendants((noeud, ici) => {
      if (noeud.type === schema.nodes.exercice) position = ici;
      return position < 0;
    });
    return avant.apply(avant.tr.setSelection(NodeSelection.create(avant.doc, position)));
  };
  const markdown = (apres: EditorState, origine = depuisMarkdown("")) => versMarkdown(apres.doc, origine);

  it("s'insère au curseur, sans réglage écrit, et reste choisie", () => {
    const avant = etat("## S'entraîner\n\nPlacez le curseur ici\n\n");
    const vide = avant.apply(avant.tr.insert(avant.doc.content.size, schema.nodes.paragraph.create()));
    const ici = vide.apply(vide.tr.setSelection(TextSelection.create(vide.doc, vide.doc.content.size - 1)));
    const insere = ici.apply(insertionExercice(ici, "vlsm")!);
    expect(versMarkdown(insere.doc, null)).toBe("## S'entraîner\n\nPlacez le curseur ici\n\n```exercice type=vlsm\n```\n");
    expect(exerciceChoisi(insere)?.noeud.attrs.info).toBe("exercice type=vlsm");
    expect(etatExercice(insere)).toMatchObject({ kind: "vlsm", network: 24, needs: 3, everywhere: false, summary: "réseau /24 · 3 besoins · adresses privées" });
    // Dans un paragraphe écrit : après lui ; un paragraphe suit en fin de fiche.
    const ecrit = etat("Un texte.");
    const apres = ecrit.apply(insertionExercice(ecrit.apply(ecrit.tr.setSelection(TextSelection.create(ecrit.doc, 3))), "binaire")!);
    expect(apres.doc.child(1).type).toBe(schema.nodes.exercice);
    expect(apres.doc.lastChild?.type).toBe(schema.nodes.paragraph);
    expect(insertionExercice(ecrit, "chimie")).toBeNull();
  });

  it("s'écrit dans le bloc à chaque réglage, et Ctrl+Z défait chaque changement", () => {
    const texte = "## S'entraîner\n\n```exercice type=sous-reseau\n```\n\nSuite.\n";
    const origine = depuisMarkdown(texte);
    let courant = choisir(EditorState.create({ doc: origine.doc, plugins: [history()] }));
    expect(markdown(courant, origine)).toBe(texte);
    for (const [changement, valeur] of [["masques-de", "26"], ["adresses", "toutes"], ["type", "vlsm"], ["besoins", "4"]] as const) {
      courant = courant.apply(reglage(courant, changement, valeur)!);
      expect(exerciceChoisi(courant), "l'exercice reste choisi").not.toBeNull();
    }
    expect(versMarkdown(courant.doc, origine)).toBe("## S'entraîner\n\n```exercice type=vlsm\nadresses: toutes\nbesoins: 4\n```\n\nSuite.\n");
    expect(reglage(courant, "besoins", "4"), "rien ne change : rien à défaire").toBeNull();
    const defaits: string[] = [];
    let pas = courant;
    undo(pas, (tr) => {
      pas = pas.apply(tr);
    });
    defaits.push(versMarkdown(pas.doc, origine));
    undo(pas, (tr) => {
      pas = pas.apply(tr);
    });
    defaits.push(versMarkdown(pas.doc, origine));
    expect(defaits).toEqual([
      "## S'entraîner\n\n```exercice type=vlsm\nadresses: toutes\n```\n\nSuite.\n",
      "## S'entraîner\n\n```exercice type=sous-reseau\nmasques: /26 à /30\nadresses: toutes\n```\n\nSuite.\n",
    ]);
    // Remis aux valeurs conseillées : le bloc redevient celui d'origine, à l'octet.
    let remis = choisir(EditorState.create({ doc: depuisMarkdown("```exercice type=sous-reseau\nmasques: /26 à /30\n```\n").doc }));
    remis = remis.apply(reglage(remis, "masques-de", "24")!);
    expect(versMarkdown(remis.doc, null)).toBe("```exercice type=sous-reseau\n```\n");
  });

  it("rend le texte avec Échap, ouvre ses réglages avec Entrée, et rien hors d'un exercice", () => {
    const choisi = choisir(etat("```exercice type=binaire\n```\n\nSuite.\n"));
    let ouvert = 0;
    expect(ouvrirLesReglages(() => ouvert++)(choisi)).toBe(true);
    expect(ouvert).toBe(1);
    let apres = choisi;
    expect(sortirDeLExercice(choisi, (tr) => (apres = choisi.apply(tr)))).toBe(true);
    expect(apres.selection).toBeInstanceOf(TextSelection);
    expect(apres.selection.$from.parent.textContent).toBe("Suite.");
    expect(sortirDeLExercice(apres)).toBe(false);
    expect(ouvrirLesReglages(() => ouvert++)(apres)).toBe(false);
    expect(etatExercice(apres)).toBeNull();
    expect(reglage(apres, "bits", "12")).toBeNull();
    expect(reglage(choisi, "bits", "x")).toBeNull();
  });

  it("se copie en texte tel qu'il s'écrit, et se recolle en carte", () => {
    const doc = depuisMarkdown("```exercice type=hexadecimal\nchiffres: 3\n```\n").doc;
    expect(doc.textBetween(0, doc.content.size, "\n\n")).toBe("```exercice type=hexadecimal\nchiffres: 3\n```");
    const carte = doc.firstChild!;
    const dom = schema.nodes.exercice.spec.toDOM!(carte) as unknown as [string, Record<string, string>, unknown];
    expect(dom[1]).toEqual({ "data-exercice": "exercice type=hexadecimal", "data-code": "chiffres: 3", "data-fence": "```" });
    const regle = schema.nodes.exercice.spec.parseDOM![0]!;
    const attributs = { "data-exercice": "exercice type=vlsm", "data-code": "besoins: 4", "data-fence": "~~~" } as Record<string, string>;
    const element = { getAttribute: (nom: string) => attributs[nom] ?? null } as unknown as HTMLElement;
    expect(regle.getAttrs!(element)).toEqual({ info: "exercice type=vlsm", code: "besoins: 4", fence: "~~~" });
    const nu = { getAttribute: () => null } as unknown as HTMLElement;
    expect(regle.getAttrs!(nu)).toEqual({ info: "exercice", code: "", fence: "```" });
  });
});
