// @vitest-environment node
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { ResultatEnregistrement } from "../generes/ResultatEnregistrement";
import { EditeurSchema } from "./etat.svelte";
import { schemaVide } from "./modele";

const { enregistrerSchema } = vi.hoisted(() => ({
  enregistrerSchema: vi.fn<(id: string, texte: string, empreinte: string) => Promise<ResultatEnregistrement>>(),
}));

vi.mock("../api", () => ({
  api: { enregistrerSchema },
  messageErreur: (erreur: unknown) => (erreur instanceof Error ? erreur.message : String(erreur)),
}));

/** Un schéma ouvert, déjà enregistré. */
function ouvert() {
  const editeur = new EditeurSchema();
  editeur.schema = { ...schemaVide("Réseau"), id: "s_1" };
  editeur.id = "s_1";
  editeur.empreinte = "e1";
  return editeur;
}

const ENREGISTRE: ResultatEnregistrement = { statut: "enregistre", empreinte: "e2" };

beforeEach(() => {
  enregistrerSchema.mockReset();
});

describe("finir avant le verrouillage", () => {
  it("rien n'attendait : rien ne s'écrit", async () => {
    expect(await ouvert().finir()).toBe("enregistre");
    expect(enregistrerSchema).not.toHaveBeenCalled();
  });

  it("ce qui attendait s'enregistre tout de suite, sans attendre le délai", async () => {
    enregistrerSchema.mockResolvedValue(ENREGISTRE);
    const editeur = ouvert();
    editeur.agir((s) => {
      s.titre = "Lycée";
    });
    expect(editeur.sauvegarde).toBe("modifie");

    expect(await editeur.finir()).toBe("enregistre");

    expect(enregistrerSchema).toHaveBeenCalledOnce();
    expect(enregistrerSchema.mock.calls[0]?.[1]).toContain("Lycée");
    expect(editeur.empreinte).toBe("e2");
  });

  it("une modification arrivée pendant l'écriture part à son tour", async () => {
    const editeur = ouvert();
    enregistrerSchema.mockImplementationOnce(async () => {
      editeur.agir((s) => {
        s.titre = "Lycée, bâtiment B";
      });
      return ENREGISTRE;
    });
    enregistrerSchema.mockResolvedValueOnce({ statut: "enregistre", empreinte: "e3" });
    editeur.agir((s) => {
      s.titre = "Lycée";
    });

    expect(await editeur.finir()).toBe("enregistre");

    expect(enregistrerSchema).toHaveBeenCalledTimes(2);
    expect(enregistrerSchema.mock.calls[1]?.[1]).toContain("bâtiment B");
  });

  it("un enregistrement refusé est retenté ; refusé encore, il le dit", async () => {
    const editeur = ouvert();
    enregistrerSchema.mockRejectedValueOnce(new Error("disque plein"));
    editeur.agir((s) => {
      s.titre = "Lycée";
    });
    await editeur.enregistrer();
    expect(editeur.sauvegarde).toBe("erreur");

    enregistrerSchema.mockResolvedValueOnce(ENREGISTRE);
    expect(await editeur.finir()).toBe("enregistre");

    editeur.agir((s) => {
      s.titre = "Lycée, bâtiment B";
    });
    enregistrerSchema.mockRejectedValue(new Error("disque plein"));
    expect(await editeur.finir()).toBe("erreur");
  });

  it("un schéma modifié ailleurs attend le choix de l'utilisateur", async () => {
    const editeur = ouvert();
    enregistrerSchema.mockResolvedValue({ statut: "conflit", empreinteDisque: "e9", corpsDisque: "{}" });
    editeur.agir((s) => {
      s.titre = "Lycée";
    });

    expect(await editeur.finir()).toBe("conflit");
    expect(await editeur.finir()).toBe("conflit");
    expect(enregistrerSchema).toHaveBeenCalledOnce();
  });
});

describe("copie d'un exercice de dépannage (34B)", () => {
  it("ne s'enregistre jamais, et rien ne la modifie", async () => {
    const editeur = new EditeurSchema();
    editeur.ouvrirCopie({ ...schemaVide("Copie"), id: "s_1" });
    expect(editeur.fige).toBe(true);
    expect(editeur.id).toBe("");
    expect(editeur.agir((s) => (s.titre = "Autre"))).toBe(false);
    expect(editeur.schema.titre).toBe("Copie");
    const avant = editeur.commencerGeste();
    editeur.schema.titre = "Déplacé";
    editeur.finirGeste(avant);
    expect(editeur.schema.titre).toBe("Copie");
    expect(editeur.peutAnnuler).toBe(false);
    editeur.changerVue("logique");
    await editeur.enregistrer();
    expect(await editeur.finir()).toBe("enregistre");
    expect(enregistrerSchema).not.toHaveBeenCalled();
  });
});

describe("copie à refaire de mémoire (34C)", () => {
  it("se modifie, s'annule, et ne s'enregistre jamais", async () => {
    const editeur = new EditeurSchema();
    editeur.ouvrirCopie({ ...schemaVide("Copie"), id: "s_1" }, true);
    expect([editeur.fige, editeur.enMemoire, editeur.id]).toEqual([false, true, ""]);
    expect(editeur.agir((s) => (s.titre = "Autre"))).toBe(true);
    expect(editeur.schema.titre).toBe("Autre");
    expect(editeur.peutAnnuler).toBe(true);
    expect(editeur.sauvegarde).toBe("enregistre");
    editeur.annuler();
    expect(editeur.schema.titre).toBe("Copie");
    await editeur.enregistrer();
    expect(await editeur.finir()).toBe("enregistre");
    expect(enregistrerSchema).not.toHaveBeenCalled();
    // Une autre copie repart d'un historique neuf.
    editeur.agir((s) => (s.titre = "Encore"));
    editeur.ouvrirCopie({ ...schemaVide("Neuve"), id: "s_1" }, true);
    expect([editeur.peutAnnuler, editeur.peutRetablir]).toEqual([false, false]);
  });
});

describe("la révision (52E)", () => {
  it("chaque enregistrement en compte une, même après un Ctrl+Z ; un refus n'en compte pas", async () => {
    enregistrerSchema.mockResolvedValue(ENREGISTRE);
    const editeur = ouvert();
    const revisionEcrite = () => (JSON.parse(enregistrerSchema.mock.calls.at(-1)?.[1] ?? "{}") as { revision?: number }).revision;
    editeur.agir((s) => void (s.titre = "Lycée"));
    await editeur.finir();
    expect([revisionEcrite(), editeur.schema.revision]).toEqual([1, 1]);
    editeur.agir((s) => void (s.titre = "Collège"));
    await editeur.finir();
    expect(revisionEcrite()).toBe(2);
    // Ctrl+Z ramène le schéma d'avant, avec son ancien numéro : le compte, lui, ne redescend pas.
    editeur.annuler();
    await editeur.finir();
    expect([revisionEcrite(), editeur.schema.revision]).toEqual([3, 3]);
    enregistrerSchema.mockRejectedValueOnce(new Error("disque plein"));
    editeur.agir((s) => void (s.titre = "École"));
    await editeur.enregistrer();
    expect([editeur.sauvegarde, editeur.schema.revision]).toEqual(["erreur", 3]);
  });

  it("un schéma déjà révisé repart de son numéro", async () => {
    enregistrerSchema.mockResolvedValue(ENREGISTRE);
    const editeur = ouvert();
    editeur.schema.revision = 41;
    editeur.agir((s) => void (s.titre = "Lycée"));
    await editeur.finir();
    expect(editeur.schema.revision).toBe(42);
  });
});
