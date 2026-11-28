// Masquer dans un schéma (34A) : en révision, un schéma inséré dans une fiche cache ce que la fiche a choisi (ligne
// `reviser-cache:` de son bloc) : adresses, VLAN des ports, noms d'interfaces, noms d'équipements. Chaque champ caché
// prend une largeur fixe pour son genre, qui ne trahit pas la longueur de la réponse ; la page des dessins y pose
// ensuite une barre, et dit où elle est. Le schéma lui-même ne change pas.

import type { Etiquette } from "./dessin";
import type { Equipement, Schema } from "./modele";

/** Ce que la révision peut cacher dans un schéma, sous les noms de la ligne `reviser-cache:`. */
export type GenreCache = "noms" | "adresses" | "interfaces" | "vlan";

/** Les genres, dans l'ordre où leurs champs se listent. */
export const GENRES_CACHES: readonly GenreCache[] = ["noms", "adresses", "interfaces", "vlan"];

/** Ce qui est caché, et ce qui est déjà dévoilé (par l'identifiant de chaque champ). */
export type Masquage = { genres: readonly GenreCache[]; devoiles?: readonly string[] };

/** Un champ qu'un genre caché couvre : dévoilé, il se dessine comme d'habitude. */
export type ChampCache = {
  id: string;
  genre: GenreCache;
  /** Ce que la liste et le lecteur d'écran en disent : « Adresse de SW-Étage2 ». */
  libelle: string;
  /** Ce qu'il cache : la réponse attendue. */
  valeur: string;
  devoile: boolean;
  /** Sa place sur le plan, pour l'ordre de la liste et de Tab. */
  x: number;
  y: number;
};

/** Un morceau du texte d'une étiquette ou d'un nom : du texte, ou un champ (caché ou dévoilé). */
export type Morceau = string | { champ: string; valeur: string; cache: boolean; largeur: number };

/** L'espace d'un chiffre : ce que contient un champ caché, sa largeur fixée par leur nombre. */
export const BLANC = " ";

/** La largeur d'un champ caché, en chiffres : la même pour tous ceux d'un genre. */
export const LARGEURS = { nom: 8, adresse: 10, interface: 4, natif: 3, tagues: 5, vlan: 6 } as const;

/** Le texte que montre un morceau : sa valeur, ou des blancs. */
export const texteDuMorceau = (m: Morceau): string =>
  typeof m === "string" ? m : m.cache ? BLANC.repeat(m.largeur) : m.valeur;

/** La ligne `reviser-cache:` lue : ses genres connus, dans l'ordre ; un mot inconnu est ignoré. */
export function genresDe(ligne: string): GenreCache[] {
  const mots = new Set(
    ligne
      .split(/[,;\s]+/)
      .map((m) => m.trim().toLowerCase())
      .filter(Boolean),
  );
  return GENRES_CACHES.filter((g) => mots.has(g));
}

/** Les champs d'un dessin, au fur et à mesure qu'il se fait. */
export class Champs {
  readonly #liste: ChampCache[] = [];
  readonly #masque: Masquage;
  readonly #schema: Schema;

  constructor(schema: Schema, masque: Masquage) {
    this.#schema = schema;
    this.#masque = masque;
  }

  /** Ce genre est caché. */
  cache(genre: GenreCache): boolean {
    return this.#masque.genres.includes(genre);
  }

  /** Les champs, par genre, puis de haut en bas et de gauche à droite : l'ordre du plan. */
  get liste(): ChampCache[] {
    const rang = (g: GenreCache) => GENRES_CACHES.indexOf(g);
    return [...this.#liste].sort(
      (a, b) => rang(a.genre) - rang(b.genre) || Math.round(a.y - b.y) || a.x - b.x || a.id.localeCompare(b.id),
    );
  }

  /** Comment la liste désigne un équipement : son nom, ou, les noms cachés, son rang dans le schéma. */
  designation(id: string): string {
    const rang = this.#schema.equipements.findIndex((e) => e.id === id);
    const e = this.#schema.equipements[rang];
    if (!e) return "?";
    return this.cache("noms") ? `l'équipement n° ${rang + 1}` : e.nom;
  }

  /** Un champ : il prend place dans la liste, et rend le morceau à dessiner. */
  champ(id: string, genre: GenreCache, libelle: string, valeur: string, largeur: number, x: number, y: number): Morceau {
    const devoile = this.#masque.devoiles?.includes(id) ?? false;
    this.#liste.push({ id, genre, libelle, valeur, devoile, x, y });
    return { champ: id, valeur, cache: !devoile, largeur };
  }

  /** Le nom et l'adresse d'un équipement, si leur genre est caché. */
  equipement(e: Equipement, adresse: string): { nom?: Morceau; adresse?: Morceau } {
    const designation = this.designation(e.id);
    const { x, y } = e.position;
    return {
      ...(this.cache("noms") ? { nom: this.champ(`nom:${e.id}`, "noms", `Nom de ${designation}`, e.nom, LARGEURS.nom, x, y) } : {}),
      ...(this.cache("adresses") && adresse
        ? { adresse: this.champ(`adresse:${e.id}`, "adresses", `Adresse de ${designation}`, adresse, LARGEURS.adresse, x, y + 1) }
        : {}),
    };
  }

  /**
   * Une étiquette de câble : le nom d'un port, ou le VLAN (« Access · U 30 », « Trunk · U 99 · T 10,20,30 »). Le reste du
   * texte reste en vue : seuls le numéro du VLAN natif et la liste des tagués deviennent des champs.
   */
  etiquette(e: Etiquette): void {
    const lien = this.#schema.liens.find((l) => l.id === e.id);
    if (!lien) return;
    const [a, b] = [this.designation(lien.a.equipement), this.designation(lien.b.equipement)];
    if ((e.cle === "port-a" || e.cle === "port-b") && this.cache("interfaces")) {
      const [de, vers] = e.cle === "port-a" ? [a, b] : [b, a];
      const valeur = e.texte;
      poser(e, [this.champ(`interface:${lien.id}:${e.cle}`, "interfaces", `Interface de ${de}, vers ${vers}`, valeur, LARGEURS.interface, e.x, e.y)]);
      return;
    }
    if (e.cle !== "vlan" || !this.cache("vlan")) return;
    const entier = e.titre ?? e.texte;
    const lu = /^(Access|Trunk)(?: · U (\d+))?(?: · T (.+))?$/.exec(entier);
    const court = /^(?:Access|Trunk)(?: · U \d+)?(?: · T (.+))?$/.exec(e.texte);
    const paire = `${a} – ${b}`;
    if (!lu) {
      poser(e, [this.champ(`vlan:${lien.id}`, "vlan", `VLAN, ${paire}`, entier, LARGEURS.vlan, e.x, e.y)]);
      return;
    }
    const [, mode, natif, tagues] = lu;
    const morceaux: Morceau[] = [mode as string];
    if (natif !== undefined) {
      morceaux.push(" · U ");
      morceaux.push(
        mode === "Access"
          ? this.champ(`vlan-acces:${lien.id}`, "vlan", `VLAN d'accès, ${paire}`, natif, LARGEURS.natif, e.x, e.y)
          : this.champ(`vlan-natif:${lien.id}`, "vlan", `VLAN natif, ${paire}`, natif, LARGEURS.natif, e.x, e.y),
      );
    }
    if (tagues !== undefined) {
      morceaux.push(" · T ");
      const champ = this.champ(`vlan-tagues:${lien.id}`, "vlan", `VLAN tagués, ${paire}`, tagues, LARGEURS.tagues, e.x + 1, e.y);
      // Dévoilée, une longue liste reste coupée comme avant : la liste des champs la donne entière.
      if (typeof champ !== "string" && court?.[1]) champ.valeur = court[1];
      morceaux.push(champ);
    }
    poser(e, morceaux);
  }
}

/** L'étiquette se dessine de ces morceaux ; son texte entier, au survol, ne se donne plus. */
function poser(e: Etiquette, morceaux: Morceau[]): void {
  e.morceaux = morceaux;
  e.texte = morceaux.map(texteDuMorceau).join("");
  delete e.titre;
}

/** Les champs, pour la page qui les mesure : ce qu'en garde l'image (leur place s'y ajoute). */
export const descriptionDesChamps = (champs: ChampCache[]) =>
  champs.map(({ id, genre, libelle, valeur, devoile }) => ({ id, genre, libelle, valeur, devoile }));
