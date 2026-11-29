// Une archive ZIP, lue sans dépendance (37B) : un fichier Visio (.vsdx) en est une, pleine de fichiers XML et d'images.
// Seules les méthodes « stockée » (0) et « deflate » (8) sont lues, par le moteur (DecompressionStream) ; une archive
// piégée ne remplit pas la mémoire : le nombre d'entrées et ce qui se décompresse en tout sont bornés.

/** Ce qui se décompresse au plus, toutes entrées ensemble. */
export const DECOMPRESSE_MAX = 64 * 1024 * 1024;
/** Le nombre d'entrées d'une archive, au plus. */
const ENTREES_MAX = 10_000;

/** Une entrée de l'archive : son nom (chemin avec « / »), sa méthode, ses tailles, où sont ses données. */
type Entree = { nom: string; methode: number; compressee: number; taille: number; debutEnTete: number };

/** Décompresse un flux « deflate » brut, sans dépasser `maximum` octets. */
export async function inflerBrut(octets: Uint8Array, maximum = DECOMPRESSE_MAX): Promise<Uint8Array> {
  if (typeof DecompressionStream === "undefined") {
    throw new Error("ce contenu est compressé, et ce moteur ne sait pas le décompresser");
  }
  const lecteur = new Blob([octets as BlobPart]).stream().pipeThrough(new DecompressionStream("deflate-raw")).getReader();
  const morceaux: Uint8Array[] = [];
  let total = 0;
  try {
    for (;;) {
      const { done, value } = await lecteur.read();
      if (done) break;
      total += value.length;
      if (total > maximum) {
        await lecteur.cancel();
        throw new Error("contenu compressé trop grand");
      }
      morceaux.push(value);
    }
  } catch (erreur) {
    throw erreur instanceof Error && erreur.message.includes("trop grand") ? erreur : new Error("contenu compressé illisible");
  }
  const resultat = new Uint8Array(total);
  let position = 0;
  for (const morceau of morceaux) {
    resultat.set(morceau, position);
    position += morceau.length;
  }
  return resultat;
}

/** Une archive ZIP ouverte : ses noms, et de quoi lire chaque entrée (une fois chacune suffit). */
export class ArchiveZip {
  readonly #octets: Uint8Array;
  readonly #vue: DataView;
  readonly #entrees = new Map<string, Entree>();
  #reste = DECOMPRESSE_MAX;

  constructor(octets: Uint8Array) {
    this.#octets = octets;
    this.#vue = new DataView(octets.buffer, octets.byteOffset, octets.byteLength);
    const fin = this.#finDuRepertoire();
    const nombre = this.#vue.getUint16(fin + 10, true);
    const debut = this.#vue.getUint32(fin + 16, true);
    if (nombre > ENTREES_MAX) throw new Error("archive de plus de 10 000 entrées");
    let i = debut;
    for (let n = 0; n < nombre; n++) {
      if (i + 46 > octets.length || this.#vue.getUint32(i, true) !== 0x02014b50) throw new Error("répertoire de l'archive illisible");
      const methode = this.#vue.getUint16(i + 10, true);
      const compressee = this.#vue.getUint32(i + 20, true);
      const taille = this.#vue.getUint32(i + 24, true);
      const longueurNom = this.#vue.getUint16(i + 28, true);
      const longueurExtra = this.#vue.getUint16(i + 30, true);
      const longueurCommentaire = this.#vue.getUint16(i + 32, true);
      const debutEnTete = this.#vue.getUint32(i + 42, true);
      const nom = new TextDecoder().decode(octets.subarray(i + 46, i + 46 + longueurNom));
      this.#entrees.set(nom.replace(/^\/+/, ""), { nom, methode, compressee, taille, debutEnTete });
      i += 46 + longueurNom + longueurExtra + longueurCommentaire;
    }
  }

  /** La fin du répertoire central : sa signature, cherchée depuis la fin (après un éventuel commentaire). */
  #finDuRepertoire(): number {
    const plusTot = Math.max(0, this.#octets.length - 22 - 0xffff);
    for (let i = this.#octets.length - 22; i >= plusTot; i--) {
      if (this.#vue.getUint32(i, true) === 0x06054b50) return i;
    }
    throw new Error("ce n'est pas une archive ZIP");
  }

  /** Les noms des entrées. */
  get noms(): string[] {
    return [...this.#entrees.keys()];
  }

  /** L'entrée existe-t-elle ? */
  a(nom: string): boolean {
    return this.#entrees.has(nom);
  }

  /** Les octets d'une entrée ; rien si elle n'existe pas. */
  async octets(nom: string): Promise<Uint8Array | undefined> {
    const entree = this.#entrees.get(nom);
    if (!entree) return undefined;
    const i = entree.debutEnTete;
    if (i + 30 > this.#octets.length || this.#vue.getUint32(i, true) !== 0x04034b50) throw new Error(`entrée « ${nom} » illisible`);
    const debut = i + 30 + this.#vue.getUint16(i + 26, true) + this.#vue.getUint16(i + 28, true);
    const donnees = this.#octets.subarray(debut, debut + entree.compressee);
    if (donnees.length < entree.compressee) throw new Error(`entrée « ${nom} » tronquée`);
    if (entree.methode === 0) {
      this.#reste -= donnees.length;
      if (this.#reste < 0) throw new Error("archive trop grande une fois décompressée");
      return donnees;
    }
    if (entree.methode !== 8) throw new Error(`entrée « ${nom} » compressée d'une façon inconnue`);
    const infle = await inflerBrut(donnees, this.#reste);
    this.#reste -= infle.length;
    return infle;
  }

  /** Le texte (UTF-8) d'une entrée ; rien si elle n'existe pas. */
  async texte(nom: string): Promise<string | undefined> {
    const octets = await this.octets(nom);
    return octets ? new TextDecoder().decode(octets) : undefined;
  }
}
