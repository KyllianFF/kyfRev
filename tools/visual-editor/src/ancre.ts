// L'ancre de position, commune à la lecture et à l'écriture : le bloc de texte en haut de la vue, et sa distance au haut de
// la vue. Quand on passe d'un mode à l'autre, la vue qui arrive met ce bloc au même endroit : la fiche ne saute pas. Le
// bloc se retrouve par son texte, ramené à une clé que l'application calcule exactement de la même façon
// (SheetAnchor.KeyOf, et les exemples communs d'ancre.exemples.json) ; s'il ne se retrouve pas, par son rang.

/** Le nombre de caractères gardés du texte d'un bloc. */
export const LONGUEUR_CLE = 40;

/** Un haut de bloc à moins de cela au-dessus de la vue compte encore comme dans la vue. */
const TOLERANCE = 1;

/** L'ancre : la clé du bloc, son rang parmi ceux de même clé, son rang parmi tous, et son haut depuis le haut de la vue. */
export interface Ancre {
  key: string;
  occurrence: number;
  rank: number;
  offset: number;
}

/** Un bloc de texte mesuré : sa clé, le haut de sa première ligne depuis le haut de la vue ; NaN s'il n'est pas affiché. */
export interface BlocMesure {
  cle: string;
  haut: number;
}

/**
 * La clé d'un texte : décomposé (NFD), les lettres A à Z mises en minuscules, puis seulement a-z et 0-9, et les 40
 * premiers. Les accents tombent avec la décomposition ; tout autre signe tombe aussi, des deux côtés, sans règle de casse
 * propre à une langue.
 */
export function cleDuTexte(texte: string): string {
  let cle = "";
  for (const signe of texte.normalize("NFD")) {
    const code = signe.charCodeAt(0);
    const lettre = code >= 65 && code <= 90 ? code + 32 : code;
    if ((lettre >= 97 && lettre <= 122) || (lettre >= 48 && lettre <= 57)) {
      cle += String.fromCharCode(lettre);
      if (cle.length === LONGUEUR_CLE) break;
    }
  }
  return cle;
}

/**
 * Relève l'ancre parmi les blocs, dans l'ordre du texte : le premier dont le haut est dans la vue (ou le dernier parti
 * au-dessus, si le suivant commence plus bas que la vue). Les blocs sans clé (vides, une image seule) ne comptent pas.
 */
export function releverAncre(blocs: readonly BlocMesure[], hauteurVue: number): Ancre | null {
  const textes = blocs.filter((bloc) => bloc.cle.length > 0);
  const places = textes.map((bloc, rang) => ({ bloc, rang })).filter(({ bloc }) => Number.isFinite(bloc.haut));
  if (places.length === 0) return null;
  let choisi = places.findIndex(({ bloc }) => bloc.haut >= -TOLERANCE);
  if (choisi < 0) choisi = places.length - 1;
  else if (choisi > 0 && (places[choisi]?.bloc.haut ?? 0) > hauteurVue) choisi--;
  const { bloc, rang } = places[choisi] as { bloc: BlocMesure; rang: number };
  let occurrence = 0;
  for (let avant = 0; avant < rang; avant++) if (textes[avant]?.cle === bloc.cle) occurrence++;
  return { key: bloc.cle, occurrence, rank: rang, offset: bloc.haut };
}

/**
 * Le rang du bloc de l'ancre parmi les clés des blocs de texte (les vides ôtés) : celui de même clé à la même
 * occurrence ; s'il y en a moins, celui de même clé le plus proche de son rang ; sans aucun, le même rang, borné ;
 * -1 sans bloc de texte.
 */
export function retrouver(cles: readonly string[], ancre: Pick<Ancre, "key" | "occurrence" | "rank">): number {
  if (cles.length === 0) return -1;
  const memes: number[] = [];
  cles.forEach((cle, rang) => {
    if (cle === ancre.key) memes.push(rang);
  });
  const juste = memes[ancre.occurrence];
  if (juste !== undefined) return juste;
  if (memes.length > 0) {
    return memes.reduce((meilleur, rang) => (Math.abs(rang - ancre.rank) < Math.abs(meilleur - ancre.rank) ? rang : meilleur));
  }
  return Math.min(Math.max(ancre.rank, 0), cles.length - 1);
}
