// Ce que l'îlot demande à l'application : chaque appel part vers l'hôte WPF et sa réponse revient
// sous son numéro. L'îlot ne voit ni le coffre ni le disque : il n'a que ces méthodes.

import { type EtatFin, finir } from "./fin";
import type { OperationProposee } from "./topologie/intention";
import type { ResultatEnregistrement } from "./generes/ResultatEnregistrement";
import type { SchemaLu } from "./generes/SchemaLu";
import type { SchemaResume } from "./generes/SchemaResume";

/** Où un schéma est rangé : dans la liste, aux archives, ou à la corbeille (d'où il se restaure). */
export type EtatSchema = "actif" | "archive" | "corbeille";
export type SchemaRange = SchemaResume & { etat: EtatSchema };

/** D'où vient une configuration jointe : des sorties de commandes, collée, ou d'un fichier joint (35B). */
export type OrigineConfig = "importee" | "collee" | "jointe";
/** Une configuration jointe à un équipement : un fichier texte de schemas/configs/, daté (« le », heure du poste). */
export type ConfigJointe = { nom: string; libelle: string; origine: OrigineConfig; le: string };

/**
 * Une fiche où un équipement est marqué (34D) : ce qui l'y nomme (« nom, adresse »), et son premier endroit dans le texte
 * affiché de la fiche, où elle s'ouvre.
 */
export type FicheQuiEnParle = { id: string; titre: string; quoi: string; debut: number; fin: number };

/** Ce que l'application demande en ouvrant un schéma : l'éditeur, un équipement choisi (34D), ou le dépannage (34B). */
/**
 * Ce que l'application demande en ouvrant un schéma depuis une fiche : un équipement choisi (34D), le dépannage (34B), ou
 * le schéma à refaire de mémoire (34C), depuis une fiche en révision (`revision`) ou non.
 */
export type DemandeOuverture = { id: string; equipement?: string; page?: string; depannage?: boolean; memoire?: boolean; revision?: boolean };

type Attente = { resoudre: (valeur: never) => void; rejeter: (raison: unknown) => void };

type Reponse = { kind: "answer"; id: number; ok: true; value: unknown } | { kind: "answer"; id: number; ok: false; error: string };

export type DepuisHote =
  | Reponse
  | { kind: "theme"; variables: Record<string, string> }
  | ({ kind: "open" } & DemandeOuverture)
  | { kind: "finir"; numero: number }
  | { kind: "revenu" }
  | { kind: "inactive" };

const attentes = new Map<number, Attente>();
let suivant = 1;

function hote(): { postMessage: (message: unknown) => void } {
  const vue = (window as unknown as { chrome?: { webview?: { postMessage: (message: unknown) => void } } }).chrome?.webview;
  if (!vue) throw new Error("L'îlot n'a pas d'hôte.");
  return vue;
}

/** Envoie un message sans attendre de réponse. */
export function signaler(kind: string): void {
  hote().postMessage({ kind });
}

function appeler<T>(method: string, ...args: unknown[]): Promise<T> {
  return new Promise<T>((resoudre, rejeter) => {
    const id = suivant++;
    attentes.set(id, { resoudre: resoudre as (valeur: never) => void, rejeter });
    hote().postMessage({ kind: "call", id, method, args });
  });
}

/** Reçoit ce que l'hôte envoie : une réponse, le thème, un schéma à ouvrir, ou ce qui est en cours à finir. */
export function recevoir(message: DepuisHote): void {
  if (message.kind === "theme") {
    for (const [nom, valeur] of Object.entries(message.variables)) {
      document.documentElement.style.setProperty(nom, valeur);
    }
    document.dispatchEvent(new Event("theme"));
    return;
  }
  if (message.kind === "open") {
    const { kind: _, ...demande } = message;
    document.dispatchEvent(new CustomEvent<DemandeOuverture>("ouvrir-schema", { detail: demande }));
    return;
  }
  if (message.kind === "revenu") {
    // La vue est de nouveau affichée, l'îlot gardé ouvert depuis : la liste relit le coffre.
    document.dispatchEvent(new Event("schemas-revenus"));
    return;
  }
  if (message.kind === "inactive") {
    // La fenêtre de kyfRev a perdu la main : ce qui ne vaut que sous les yeux (un menu ouvert) se referme.
    document.dispatchEvent(new Event("fenetre-inactive"));
    return;
  }
  if (message.kind === "finir") {
    // Le coffre va se verrouiller : l'application attend de savoir ce qu'il reste, sous le numéro de sa demande.
    const numero = message.numero;
    void finir()
      .then((etat) => api.etatSauvegarde(numero, etat))
      .catch(() => undefined);
    return;
  }
  const attente = attentes.get(message.id);
  if (!attente) return;
  attentes.delete(message.id);
  if (message.ok) attente.resoudre(message.value as never);
  else attente.rejeter(message.error);
}

/** Des octets en base 64 : un message de l'hôte ne porte que du texte. */
function base64(octets: Uint8Array): string {
  let texte = "";
  for (let debut = 0; debut < octets.length; debut += 0x8000) {
    texte += String.fromCharCode(...octets.subarray(debut, debut + 0x8000));
  }
  return btoa(texte);
}

export const api = {
  schemas: () => appeler<SchemaResume[]>("schemas"),
  schemasRanges: () => appeler<SchemaRange[]>("schemasRanges"),
  rangerSchema: (id: string, etat: EtatSchema) => appeler<null>("rangerSchema", id, etat),
  lireSchema: (id: string) => appeler<SchemaLu>("lireSchema", id),
  creerSchema: (texte: string) => appeler<SchemaLu>("creerSchema", texte),
  enregistrerSchema: (id: string, texte: string, empreinte: string) =>
    appeler<ResultatEnregistrement>("enregistrerSchema", id, texte, empreinte),
  dupliquerSchema: (id: string) => appeler<SchemaLu>("dupliquerSchema", id),
  /** Les modèles de schéma de l'utilisateur (« Mes modèles »), rangés à part dans le coffre : ce ne sont pas des schémas. */
  modelesSchema: () => appeler<SchemaLu[]>("modelesSchema"),
  /** Enregistre un modèle de schéma ; le coffre lui donne son identifiant. */
  creerModeleSchema: (texte: string) => appeler<SchemaLu>("creerModeleSchema", texte),
  /** Retire un modèle : il n'est plus proposé (son fichier est rangé à part, pas effacé). */
  retirerModeleSchema: (id: string) => appeler<null>("retirerModeleSchema", id),
  exporterSchema: (dossier: string, nom: string, octets: Uint8Array) => appeler<string>("exporterSchema", dossier, nom, base64(octets)),
  /** L'image PNG d'un schéma va dans le presse-papiers ; une erreur dit pourquoi ce n'est pas fait. */
  copierImageSchema: (octets: Uint8Array) => appeler<null>("copierImageSchema", base64(octets)),
  /**
   * Ouvre la fenêtre « Imprimer » de l'application sur les pages d'un schéma, une par feuille, chacune en image PNG sous son
   * titre ; l'aperçu s'ouvre sur la feuille `montree` (à partir de 1). Le travail porte le titre du schéma. Répond quand la
   * fenêtre se ferme : ce qu'il faut dire du travail parti, ou rien s'il n'est pas parti.
   */
  imprimerSchema: (titre: string, feuilles: readonly (readonly [string, Uint8Array])[], montree = 1) =>
    appeler<string | null>(
      "imprimerSchema",
      titre,
      feuilles.map(([titreFeuille, octets]) => [titreFeuille, base64(octets)]),
      montree,
    ),
  /** Le coffre ouvert est chiffré : ce qui sort d'un schéma, lui, est en clair. */
  coffreChiffre: () => appeler<boolean>("coffreChiffre"),
  choisirDossier: (titre: string) => appeler<string | null>("choisirDossier", titre),
  choisirFichierSchema: () => appeler<string | null>("choisirFichierSchema"),
  lireImportSchema: (chemin: string) => appeler<string>("lireImportSchema", chemin),
  /** Un fichier Visio (.vsdx, 37B) choisi pour l'import : ses octets, en base 64. */
  lireImportVisio: (chemin: string) => appeler<string>("lireImportVisio", chemin),
  /** « Image… » (37C) : la fenêtre de Windows, puis l'image copiée dans schemas/images/ ; son nom, ou rien. */
  choisirImageSchema: () => appeler<string | null>("choisirImageSchema"),
  /** Range une image en main (tirée d'un fichier Visio) dans schemas/images/ ; son nom. */
  ajouterImageSchema: (nom: string, octets: Uint8Array) => appeler<string>("ajouterImageSchema", nom, base64(octets)),
  /** Une image de schemas/images/ : son type MIME et ses octets en base 64. */
  lireImageSchema: (nom: string) => appeler<{ type: string; donnees: string }>("lireImageSchema", nom),
  ouvrirFiche: (id: string) => appeler<null>("ouvrirFiche", id),
  /** Ouvre une fiche sur un endroit de son texte affiché (34D : là où un équipement est cité). */
  ouvrirFicheA: (id: string, debut: number, fin: number) => appeler<null>("ouvrirFicheA", id, debut, fin),
  /** Les fiches où un équipement du coffre est marqué (34D), d'après le réglage de son schéma enregistré. */
  fichesEquipement: (schema: string, equipement: string) => appeler<FicheQuiEnParle[]>("fichesEquipement", schema, equipement),
  /** L'assistant (47C) : peut-il servir dans ce coffre, et qui répond. */
  assistantSchema: () => appeler<{ disponible: boolean; moteur: string }>("assistantSchema"),
  /**
   * La revue d'un schéma par l'assistant : sa description part (noms, types, adresses, VLAN, liens), après la fenêtre de
   * l'application la première fois. « ok » avec des constats, « annule » si rien n'est parti, « panne » avec ce qu'il faut en dire.
   */
  revueSchema: (titre: string, description: string, elements: readonly string[]) =>
    appeler<
      | { etat: "ok"; constats: { famille: "securite" | "lisibilite"; element: string; titre: string; detail: string }[] }
      | { etat: "annule" }
      | { etat: "panne"; titre: string; aide: string }
    >("revueSchema", titre, description, elements),
  /**
   * « Sécuriser ce schéma » (rangées 49C et 55) : sur une description sans adresse ni place, et avec les types du
   * catalogue, l'assistant écrit pour chaque niveau une intention en six opérations. L'éditeur les vérifie, les place et
   * les dessine lui-même.
   */
  securiserSchema: (titre: string, description: string, types: string[]) =>
    appeler<
      | { etat: "ok"; niveaux: Record<"essentiel" | "standard" | "renforce", OperationProposee[]> }
      | { etat: "annule" }
      | { etat: "panne"; titre: string; aide: string }
    >("securiserSchema", titre, description, types),
  /**
   * « Réorganiser » avec l'assistant (rangée 51) : sur la même description, il recommande une des dix topologies et dit
   * pourquoi. L'éditeur place lui-même les équipements.
   */
  topologieSchema: (titre: string, description: string) =>
    appeler<{ etat: "ok"; topologie: string; raison: string } | { etat: "annule" } | { etat: "panne"; titre: string; aide: string }>("topologieSchema", titre, description),
  /**
   * « Décrire un réseau en une phrase » (rangée 59) : la phrase, les noms et types déjà sur la page, et les types du
   * catalogue. L'assistant dit quoi poser et comment le câbler ; l'éditeur vérifie, place et montre l'aperçu lui-même.
   */
  decrireReseau: (titre: string, phrase: string, existants: string, types: string[]) =>
    appeler<{ etat: "ok"; description: unknown } | { etat: "annule" } | { etat: "panne"; titre: string; aide: string }>("decrireReseau", titre, phrase, existants, types),
  arreterRevueSchema: () => appeler<null>("arreterRevueSchema"),
  editeurFerme: () => appeler<null>("editeurFerme"),
  /** L'issue d'un schéma refait de mémoire (34C), pour la révision de la fiche d'où il a été ouvert ; écrite à la fermeture. */
  issueMemoire: (issue: "valide" | "oublie") => appeler<null>("issueMemoire", issue),
  etatSauvegarde: (numero: number, etat: EtatFin) => appeler<null>("etatSauvegarde", numero, etat),
  /** Les configurations jointes à un équipement d'un schéma du coffre, la plus récente d'abord. */
  configsEquipement: (schema: string, equipement: string) => appeler<ConfigJointe[]>("configsEquipement", schema, equipement),
  /** Joint une configuration (du texte) à un équipement, datée de maintenant ; rien n'est remplacé. */
  joindreConfig: (schema: string, equipement: string, libelle: string, origine: OrigineConfig, texte: string) =>
    appeler<ConfigJointe>("joindreConfig", schema, equipement, libelle, origine, texte),
  /** « Joindre un fichier… » : la fenêtre de Windows, puis le fichier joint ; rien s'il n'est pas choisi. */
  joindreFichierConfig: (schema: string, equipement: string) => appeler<ConfigJointe | null>("joindreFichierConfig", schema, equipement),
  lireConfig: (schema: string, equipement: string, nom: string) => appeler<string>("lireConfig", schema, equipement, nom),
  /**
   * Le mode présentation (53B) : la fenêtre de l'application passe en plein écran, sans barre de titre ni menu, puis
   * revient comme elle était. Sans réponse de l'application, le plan se présente dans la fenêtre telle qu'elle est.
   */
  presenterSchema: (presente: boolean) => appeler<null>("presenterSchema", presente),
  /**
   * L'éditeur s'ouvre (vrai) ou se ferme (faux) : l'application replie son menu pendant qu'un schéma se modifie (rangée 54),
   * puis le rend. Sans réponse, la fenêtre reste telle qu'elle est.
   */
  editerSchema: (ouvert: boolean) => appeler<null>("editerSchema", ouvert),
  /** Les fiches du coffre qui citent ce schéma, avec leur texte, pour l'annexe d'un dossier technique (35A). */
  fichesDuSchema: (schema: string) => appeler<{ titre: string; corps: string }[]>("fichesDuSchema", schema),
  /**
   * Le dossier technique d'un schéma (35A) : « pdf » ouvre la fenêtre « Imprimer » de l'application (`dossier` vide), « web »
   * écrit une page d'un seul fichier, images comprises, « markdown » un dossier avec le texte et les images ; rien n'est
   * écrasé. Répond ce qu'il faut dire du fichier écrit ou du travail parti, ou rien (fenêtre fermée sans imprimer).
   */
  dossierTechnique: (
    format: "pdf" | "web" | "markdown",
    dossier: string,
    titre: string,
    markdown: string,
    images: readonly (readonly [string, Uint8Array])[],
  ) =>
    appeler<string | null>(
      "dossierTechnique",
      format,
      dossier,
      titre,
      markdown,
      images.map(([nom, octets]) => [nom, base64(octets)]),
    ),
};

export function messageErreur(erreur: unknown): string {
  if (typeof erreur === "string") return erreur;
  if (erreur instanceof Error) return erreur.message;
  return "Une erreur inattendue s'est produite.";
}
