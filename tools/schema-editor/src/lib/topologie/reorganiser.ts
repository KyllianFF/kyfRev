// « Réorganiser » (51A, 51B) : range une page par strates, de l'opérateur vers les terminaux, en un geste. Seules les
// places changent, plus trois préréglages quand le schéma est dense (câbles à angle, étiquettes épurées, tailles par
// rôle), et seulement là où rien n'a été réglé à la main. Tout est calculé ici : le même résultat à chaque fois, rien ne
// part du poste.

import { definition } from "./catalogue";
import type { Densite, Equipement, Point, Schema, TailleEquipement } from "./modele";
import { DENSITES, reglerTraceCables, traceCablesDe } from "./modele";
import { pageDeLObjet } from "./pages";
import { type Disposition, dispositionDe, nomDeLaDisposition, nomReconnu, placer as placerAutrement, type Reconnue, reconnaitre } from "./topologies";
import { HEBERGES, HYPERVISEURS } from "./usages";
import { coutDe, ecarterDesObstacles, libresDe, lireLePlan, PAS_X, PAS_Y, preparer, rangDe } from "./revue";

/** Pas plus de six équipements de front : au-delà, la strate passe sur plusieurs lignes, les semblables ensemble. */
export const PAR_LIGNE = 6;
export const STRATES = ["Externe", "Bordure", "Cœur et distribution", "Accès, serveurs et stockage", "Terminaux et virtuel"] as const;
/** Les relations qui rapprochent deux équipements d'une même ligne. */
const PROCHES = new Set(["flux", "stockage"]);
/** De côté : l'écart au cœur, la hauteur du premier au-dessus du cœur, le pas entre deux, et combien par colonne. */
const ECART_DE_COTE = 225;
const MONTEE = 110;
const PAS_DE_COTE = 160;
/** Avec des équipements de côté, ce qui est au-dessus du cœur monte d'autant : leurs câbles passent sous le routeur. */
const DEGAGE_DU_HAUT = 60;
const PAR_COLONNE = 3;
/** Un équipement à cheval sur le bord d'un cadre n'est pas dedans : il faut y être de plus que cela. */
const BORD = 12;
/** La place qu'il faut à une descente pour passer à côté d'un équipement. */
const DEGAGEMENT = 40;
/** Les décalages qu'une ligne essaie, les plus petits d'abord. */
/** Au-delà de quatre lignes à décaler, les suivantes restent centrées : 625 essais suffisent. */
const COUPEES_MAX = 4;
const DECALAGES = [0, PAS_X / 4, -PAS_X / 4, PAS_X / 2, -PAS_X / 2];
/** Au-delà, un switch d'accès garde sa taille : ses ports n'auraient plus la place. */
const CABLES_DU_PETIT = 8;

/** La strate d'un équipement, de 0 (l'extérieur) à 4 (terminaux et machines hébergées). */
export function strateDe(e: Equipement): number {
  if (e.type === "point-acces") return 4;
  const rang = rangDe(e);
  return rang === 0 ? 0 : rang <= 2 ? 1 : rang <= 4 ? 2 : rang <= 6 ? 3 : 4;
}

/** Dans une strate trop large, ce qui va ensemble : serveurs et stockage avant l'accès, hébergés avant les terminaux. */
const familleDe = (e: Equipement, hotes: ReadonlyMap<string, string>): number =>
  strateDe(e) === 3 ? (definition(e.type).categorie === "reseau" ? 1 : 0) : strateDe(e) === 4 ? (!HEBERGES.has(e.type) ? 2 : hotes.has(e.id) ? 0 : 1) : 0;

type Ligne = { strate: number; equipements: Equipement[] };

/**
 * Ceux qui en précèdent d'autres dans leur strate : une CPE câblée au pare-feu, un cœur câblé à la distribution. Avec
 * l'option `chaines`, ils prennent une ligne au-dessus des autres : le câble descend au lieu de longer la ligne.
 */
function devantDe(libres: readonly Equipement[], voisins: ReadonlyMap<string, readonly string[]>): Set<string> {
  const parId = new Map(libres.map((e) => [e.id, e]));
  const devant = new Set<string>();
  for (const e of libres) {
    const apres = (voisins.get(e.id) ?? []).flatMap((v) => parId.get(v) ?? []);
    if (apres.some((f) => strateDe(f) === strateDe(e) && rangDe(f) > rangDe(e))) devant.add(e.id);
  }
  return devant;
}

/** Les lignes d'une page, de haut en bas : une par strate, ou plusieurs quand elle dépasse six de front. */
function lignesDe(libres: readonly Equipement[], hotes: ReadonlyMap<string, string>, reseauDessus: boolean, devant: ReadonlySet<string> = new Set()): Ligne[] {
  const lignes: Ligne[] = [];
  const parStrate = (strate: number) => libres.filter((e) => strateDe(e) === strate).sort((x, y) => x.position.x - y.position.x || x.position.y - y.position.y);
  // Une strate où certains en précèdent d'autres : deux groupes, chacun rangé comme une strate.
  const groupes = Array.from(STRATES, (_, strate) => {
    const membres = parStrate(strate);
    const premiers = membres.filter((e) => devant.has(e.id));
    return premiers.length > 0 && premiers.length < membres.length ? [premiers, membres.filter((e) => !devant.has(e.id))] : [membres];
  });
  for (const [strate, membresDesGroupes] of groupes.entries()) {
    for (const membres of membresDesGroupes) ranger(strate, membres);
  }
  return lignes;

  function ranger(strate: number, membres: Equipement[]): void {
    if (membres.length === 0) return;
    // Des machines sans hôte restent à part des autres, quelle que soit la largeur de la strate.
    const aPart = strate === 4 && membres.some((e) => familleDe(e, hotes) === 1) && membres.some((e) => familleDe(e, hotes) !== 1);
    if (membres.length <= PAR_LIGNE && !aPart) {
      lignes.push({ strate, equipements: membres });
      return;
    }
    // Dans la strate 3, les serveurs au-dessus des switches d'accès, ou l'inverse : le meilleur des deux est gardé.
    for (const famille of strate === 3 && reseauDessus ? [1, 0, 2] : [0, 1, 2]) {
      const groupe = membres.filter((e) => familleDe(e, hotes) === famille);
      const nombre = Math.ceil(groupe.length / PAR_LIGNE);
      const parLigne = Math.ceil(groupe.length / Math.max(1, nombre));
      for (let debut = 0; debut < groupe.length; debut += parLigne) lignes.push({ strate, equipements: groupe.slice(debut, debut + parLigne) });
    }
  }
}

/** L'hôte d'une machine hébergée : celui que dit la relation « Hébergement », sinon le seul hyperviseur de la page. */
function hotesDe(schema: Schema, libres: readonly Equipement[]): Map<string, string> {
  const hotes = new Map<string, string>();
  for (const r of schema.relations) if (r.genre === "hebergement") hotes.set(r.vers, r.de);
  const hyperviseurs = libres.filter((e) => HYPERVISEURS.has(e.type));
  const seul = hyperviseurs.length === 1 ? hyperviseurs[0] : undefined;
  if (seul) for (const e of libres) if (HEBERGES.has(e.type) && !hotes.has(e.id)) hotes.set(e.id, seul.id);
  return hotes;
}

const mediane = (valeurs: number[]): number => {
  const tri = [...valeurs].sort((x, y) => x - y);
  return tri.length % 2 === 1 ? (tri[(tri.length - 1) / 2] as number) : ((tri[tri.length / 2 - 1] as number) + (tri[tri.length / 2] as number)) / 2;
};

function placesParStrates(schema: Schema, page: string | undefined, libres: Equipement[], reseauDessus: boolean, angle: boolean, chaines: boolean): { places: Map<string, Point>; lignes: Ligne[]; cout: number; deCote: number } {
  const prepare = preparer(schema, page);
  const ids = new Set(libres.map((e) => e.id));
  const voisins = new Map<string, string[]>(libres.map((e) => [e.id, []]));
  const lier = (a: string, b: string) => {
    if (a === b || !ids.has(a) || !ids.has(b)) return;
    voisins.get(a)?.push(b);
    voisins.get(b)?.push(a);
  };
  for (const t of prepare.traits) lier(t.a.id, t.b.id);
  const hotes = hotesDe(schema, libres);
  for (const [heberge, hote] of hotes) lier(heberge, hote);

  // Une strate 3 trop large : serveurs et stockage quittent les lignes pour se poser de part et d'autre du cœur, comme
  // on dessine un cœur de réseau. Leurs câbles n'ont alors aucune rangée à traverser, quel que soit le tracé.
  const pivots = libres.filter((e) => strateDe(e) === 2);
  const troisieme = libres.filter((e) => strateDe(e) === 3);
  const ressources = troisieme.filter((e) => definition(e.type).categorie !== "reseau");
  const deCote = new Set(troisieme.length > PAR_LIGNE && pivots.length > 0 && ressources.length < troisieme.length ? ressources.map((e) => e.id) : []);
  for (const [heberge, hote] of hotes) if (deCote.has(hote)) deCote.add(heberge);
  const lignes = lignesDe(libres.filter((e) => !deCote.has(e.id)), hotes, reseauDessus, chaines ? devantDe(libres, voisins) : undefined);
  const milieu = mediane(libres.filter((e) => !deCote.has(e.id) && (!HEBERGES.has(e.type) || (voisins.get(e.id) ?? []).length > 0)).map((e) => e.position.x));
  const haut = Math.min(...libres.map((e) => e.position.y));

  /** Le décalage de chaque ligne, cherché à la fin : une ligne que des câbles traversent se glisse entre eux. */
  const decalages = lignes.map(() => 0);

  const placer = (): Map<string, Point> => {
    const places = new Map<string, Point>();
    lignes.forEach((ligne, k) => {
      const n = ligne.equipements.length;
      let centre = milieu;
      // Des machines hébergées se posent sous leur hôte, pas au milieu de la page.
      if (ligne.equipements.every((e) => HEBERGES.has(e.type))) {
        const xs = ligne.equipements.flatMap((e) => (hotes.has(e.id) && places.has(hotes.get(e.id) as string) ? [(places.get(hotes.get(e.id) as string) as Point).x] : []));
        if (xs.length > 0) centre = xs.reduce((x, y) => x + y, 0) / xs.length;
      }
      centre += decalages[k] as number;
      ligne.equipements.forEach((e, rang) => places.set(e.id, { x: Math.round(centre + (rang - (n - 1) / 2) * PAS_X), y: Math.round(haut + k * PAS_Y - (deCote.size > 0 && ligne.strate < 2 ? DEGAGE_DU_HAUT : 0)) }));
    });
    return places;
  };

  let places = placer();
  /** À angle : les descentes qu'un équipement d'une rangée traversée arrête, puis les croisements. Sinon, le plan lu droit. */
  const lire = (p: Map<string, Point>) => {
    const lecture = lireLePlan(schema, page, p, prepare);
    if (!angle) return coutDe(lecture);
    let arretees = 0;
    for (const t of prepare.traits) {
      const [a, b] = [p.get(t.a.id), p.get(t.b.id)];
      if (!a || !b) continue;
      if (a.y === b.y) {
        // Sur une même rangée, le câble passe sur ce qui est posé entre ses deux bouts.
        for (const autre of p.values()) if (autre.y === a.y && autre.x > Math.min(a.x, b.x) && autre.x < Math.max(a.x, b.x)) arretees++;
        continue;
      }
      const [haut, bas] = a.y < b.y ? [a, b] : [b, a];
      for (const autre of p.values()) if (autre.y > haut.y && autre.y < bas.y && Math.abs(autre.x - bas.x) < DEGAGEMENT) arretees++;
    }
    return arretees * 1000 + lecture.croisements * 30 + lecture.redondants;
  };
  let meilleur = { places, ordre: lignes.map((l) => [...l.equipements]), cout: lire(places) };
  for (let tour = 0; tour < 8; tour++) {
    // Un passage vers le bas, puis vers le haut : chaque ligne se range sous (ou sur) la moyenne de ses voisins.
    const ordre = tour % 2 === 0 ? lignes.map((_, k) => k) : lignes.map((_, k) => lignes.length - 1 - k);
    for (const k of ordre) {
      const ligne = (lignes[k] as Ligne).equipements;
      const cible = new Map(
        ligne.map((e, rang) => {
          const xs = (voisins.get(e.id) ?? []).flatMap((v) => (places.has(v) ? [(places.get(v) as Point).x] : []));
          return [e.id, xs.length > 0 ? xs.reduce((x, y) => x + y, 0) / xs.length + rang / 1000 : (places.get(e.id) as Point).x] as const;
        }),
      );
      ligne.sort((x, y) => (cible.get(x.id) as number) - (cible.get(y.id) as number));
      places = placer();
    }
    const cout = lire(places);
    if (cout < meilleur.cout) meilleur = { places, ordre: lignes.map((l) => [...l.equipements]), cout };
  }
  meilleur.ordre.forEach((ordre, k) => ((lignes[k] as Ligne).equipements = [...ordre]));

  // Une strate sur plusieurs lignes : les câbles de la ligne du bas traversent celle du haut. Chaque ligne peut se
  // décaler d'un quart ou d'un demi-pas pour glisser entre eux. Toutes les combinaisons sont essayées : de proche en
  // proche, une ligne bougerait pour une autre et s'y tiendrait.
  const coupees = lignes.flatMap((l, k) => (lignes.filter((x) => x.strate === l.strate).length > 1 ? [k] : [])).slice(0, COUPEES_MAX);
  /** Le meilleur placement de l'ordre courant des lignes, décalages compris. */
  const evaluer = (): { places: Map<string, Point>; cout: number } => {
    let trouve = { places: placer(), cout: lire(placer()), decalages: [...decalages] };
    const essayer = (rang: number): void => {
      if (rang === coupees.length) {
        const places = placer();
        const cout = lire(places);
        if (cout < trouve.cout) trouve = { places, cout, decalages: [...decalages] };
        return;
      }
      for (const d of DECALAGES) {
        decalages[coupees[rang] as number] = d;
        essayer(rang + 1);
      }
    };
    if (trouve.cout > 0 && coupees.length > 0) essayer(0);
    trouve.decalages.forEach((d, k) => (decalages[k] = d));
    return { places: trouve.places, cout: trouve.cout };
  };
  meilleur = { ...evaluer(), ordre: meilleur.ordre };

  // Ce qu'un flux, un accès au stockage ou un câble relie dans une même ligne se met côte à côte, si les autres câbles n'y
  // perdent rien : d'un côté ou de l'autre, le meilleur. À coût égal, seule une relation déplace : deux câbles se
  // disputeraient la place.
  const paires = [
    ...schema.relations.filter((r) => PROCHES.has(r.genre)).map((r) => [r.de, r.vers] as const),
    ...prepare.traits.map((t) => [t.a.id, t.b.id] as const),
  ];
  const relations = paires.length - prepare.traits.length;
  for (const [rang, [de, vers]] of paires.entries()) {
    const ligne = lignes.find((l) => l.equipements.some((e) => e.id === de));
    const [i, j] = [ligne?.equipements.findIndex((e) => e.id === de) ?? -1, ligne?.equipements.findIndex((e) => e.id === vers) ?? -1];
    if (!ligne || j < 0 || i === j || Math.abs(i - j) === 1) continue;
    const garde = { ordre: [...ligne.equipements], decalages: [...decalages] };
    const essais = [true, false].map((apres) => {
      const ordre = [...garde.ordre];
      const [bouge] = ordre.splice(j, 1) as [Equipement];
      const ancre = ordre.findIndex((e) => e.id === de);
      ordre.splice(apres ? ancre + 1 : ancre, 0, bouge);
      ligne.equipements = ordre;
      return { ordre, ...evaluer(), decalages: [...decalages] };
    });
    const choisi = essais.sort((x, y) => x.cout - y.cout)[0] as (typeof essais)[number];
    const retenu = choisi.cout < meilleur.cout || (choisi.cout === meilleur.cout && rang < relations);
    ligne.equipements = retenu ? choisi.ordre : garde.ordre;
    (retenu ? choisi : garde).decalages.forEach((d, k) => (decalages[k] = d));
    if (retenu) meilleur = { places: choisi.places, ordre: lignes.map((l) => [...l.equipements]), cout: choisi.cout };
  }
  const finales = new Map(meilleur.places);
  if (deCote.size > 0) {
    const coeur = pivots.map((e) => finales.get(e.id) as Point);
    const [gauche, droite, niveau] = [Math.min(...coeur.map((p) => p.x)), Math.max(...coeur.map((p) => p.x)), (coeur[0] as Point).y];
    const auCoeur = (e: Equipement) => (voisins.get(e.id) ?? []).some((v) => pivots.some((p) => p.id === v));
    for (const sens of [-1, 1]) {
      const bord = sens < 0 ? gauche : droite;
      const duCote = libres.filter((e) => deCote.has(e.id) && !HEBERGES.has(e.type) && (definition(e.type).categorie === "serveurs" ? -1 : 1) === sens);
      // Ceux que le cœur câble d'abord, en colonnes de trois qui montent ; les plus bas du plan d'origine au plus près.
      const relies = duCote.filter(auCoeur).sort((x, y) => y.position.y - x.position.y || x.position.x - y.position.x);
      relies.forEach((e, k) => finales.set(e.id, { x: Math.round(bord + sens * (ECART_DE_COTE + Math.floor(k / PAR_COLONNE) * PAS_X)), y: Math.round(niveau - MONTEE - (k % PAR_COLONNE) * PAS_DE_COTE) }));
      // Les autres (un hyperviseur câblé aux serveurs) : une colonne plus loin, à la hauteur de ce qui les relie.
      const colonnes = Math.max(1, Math.ceil(relies.length / PAR_COLONNE));
      const pris: Point[] = [];
      for (const e of duCote.filter((x) => !auCoeur(x))) {
        const ys = (voisins.get(e.id) ?? []).flatMap((v) => (finales.has(v) && deCote.has(v) ? [(finales.get(v) as Point).y] : []));
        const place = { x: Math.round(bord + sens * (ECART_DE_COTE + colonnes * PAS_X)), y: Math.round(ys.length > 0 ? ys.reduce((a, b) => a + b, 0) / ys.length : niveau - MONTEE) };
        while (pris.some((p) => Math.abs(p.y - place.y) < PAS_DE_COTE / 2)) place.y -= PAS_DE_COTE;
        pris.push(place);
        finales.set(e.id, place);
      }
      // Leurs machines hébergées : en colonne, encore un pas plus loin.
      for (const hote of duCote) {
        const heberges = libres.filter((e) => HEBERGES.has(e.type) && hotes.get(e.id) === hote.id);
        const ou = finales.get(hote.id) as Point;
        heberges.forEach((e, k) => finales.set(e.id, { x: Math.round(ou.x + sens * PAS_X * 0.8), y: Math.round(ou.y + (k - (heberges.length - 1) / 2) * 90) }));
      }
    }
  }
  return { places: ecarterDesObstacles(schema, page, libres, finales), lignes, cout: meilleur.cout, deCote: deCote.size };
}

/** Dense : dix équipements ou plus sur la page, ou une maille (deux cœurs, au moins trois switches reliés aux deux). */
function estDense(schema: Schema, page: string | undefined): boolean {
  const surLaPage = schema.equipements.filter((e) => page === undefined || (pageDeLObjet(schema, e.id) ?? "") === page);
  if (surLaPage.length >= 10) return true;
  const coeurs = new Set(surLaPage.filter((e) => strateDe(e) === 2).map((e) => e.id));
  if (coeurs.size < 2) return false;
  const doubles = surLaPage.filter((e) => {
    if (strateDe(e) !== 3 || definition(e.type).categorie !== "reseau") return false;
    const relies = new Set(schema.liens.flatMap((l) => (l.a.equipement === e.id ? [l.b.equipement] : l.b.equipement === e.id ? [l.a.equipement] : [])).filter((id) => coeurs.has(id)));
    return relies.size >= 2;
  });
  return doubles.length >= 3;
}

export type Reorganisation = {
  /** La topologie reconnue aux câbles de la page ; rien quand rien n'y est relié. */
  reconnue: Reconnue | null;
  /** La disposition appliquée : la conseillée, ou celle qui a été demandée. */
  disposition: Disposition;
  /** La disposition conseillée pour cette page. */
  conseillee: Disposition;
  /** Les places de tous les équipements libres de la page. */
  places: Map<string, Point>;
  strates: number;
  lignes: number;
  /** Combien changent de place. */
  bouges: number;
  /** Les tailles à donner, là où aucune n'a été choisie. */
  tailles: Map<string, TailleEquipement>;
  /** Passer les câbles à angle : ils étaient droits, rien n'avait été choisi. */
  cables: boolean;
  /** Ranger les câbles à angle en peignes : un palier par équipement du haut. */
  peignes: boolean;
  /** Passer les étiquettes en « Épuré » : aucune densité n'avait été choisie. */
  epure: boolean;
  /** La densité choisie à la main, laissée telle quelle. */
  densiteGardee?: Densite;
};

/**
 * Ce que « Réorganiser » ferait d'une page. Un équipement verrouillé ou rangé dans une zone garde sa place. Les
 * préréglages ne valent que pour un schéma dense, et ne touchent à rien de ce qui a été réglé à la main : des câbles
 * déjà à angle ou courbes, une densité d'étiquettes choisie, une taille donnée à un équipement. Rien : moins de deux
 * équipements à ranger.
 */
/** Le plan rangé ne se pose pas sur un cadre dessiné : il se décale d'un bloc, du côté le plus court. */
function ecarterDesCadres(places: Map<string, Point>, cadres: readonly { x: number; y: number; largeur: number; hauteur: number }[]): Map<string, Point> {
  const points = [...places.values()];
  if (points.length === 0) return places;
  const marge = 70;
  const [gauche, droite] = [Math.min(...points.map((p) => p.x)) - marge, Math.max(...points.map((p) => p.x)) + marge];
  const touche = (c: (typeof cadres)[number]) => points.some((p) => p.x > c.x - marge && p.x < c.x + c.largeur + marge && p.y > c.y - marge && p.y < c.y + c.hauteur + marge);
  const genants = cadres.filter(touche);
  if (genants.length === 0) return places;
  const versLaDroite = Math.max(...genants.map((c) => c.x + c.largeur)) + marge - gauche;
  const versLaGauche = Math.min(...genants.map((c) => c.x)) - marge - droite;
  const dx = Math.round(Math.abs(versLaGauche) < versLaDroite ? versLaGauche : versLaDroite);
  return new Map([...places].map(([id, p]) => [id, { x: p.x + dx, y: p.y }]));
}

/**
 * `chaines` : ce qui en précède un autre de sa strate (une CPE et son pare-feu) prend une ligne au-dessus. Seul « Décrire »
 * le demande pour l'instant ; « Réorganiser » garde ses strates validées (51A). `cablesDroits` : les câbles resteront
 * droits quoi qu'il arrive (aucun préréglage ne sera appliqué), les places se cherchent pour eux.
 */
export function reorganiser(schema: Schema, page: string | undefined, demandee?: Disposition, options: { chaines?: boolean; cablesDroits?: boolean } = {}): Reorganisation | null {
  // Un équipement posé dans une zone ou dans un cadre dessiné y reste, même s'il n'en est pas membre : ce rangement-là
  // a été voulu.
  const ici = (p: string | undefined) => page === undefined || p === undefined || p === page;
  const cadres = [
    ...schema.groupes.filter((g) => ici(g.page)).map((g) => ({ ...g.position, largeur: g.taille.largeur, hauteur: g.taille.hauteur })),
    ...schema.annotations.filter((n) => ici(n.page) && n.forme !== undefined && !n.fichier).map((n) => ({ ...n.position, largeur: n.largeur ?? 0, hauteur: n.hauteur ?? 0 })),
  ];
  const dessines = cadres.slice(schema.groupes.filter((g) => ici(g.page)).length);
  const dansUneZone = (e: Equipement) =>
    cadres.some((c) => e.position.x > c.x + BORD && e.position.x < c.x + c.largeur - BORD && e.position.y > c.y + BORD && e.position.y < c.y + c.hauteur - BORD);
  const libres = libresDe(schema, page).filter((e) => !dansUneZone(e));
  if (libres.length < 2) return null;
  const dense = estDense(schema, page);
  const trace = traceCablesDe(schema);
  // Les câbles seront à angle : en peignes, ce qui compte est qu'une descente ne tombe pas sur un équipement.
  const angle = trace === "coudes" || (dense && trace === "droits" && options.cablesDroits !== true);
  const cables = preparer(schema, page).traits.map((t) => [t.a.id, t.b.id] as const);
  const surLaPage = schema.equipements.filter((e) => page === undefined || (pageDeLObjet(schema, e.id) ?? "") === page);
  const reconnue = reconnaitre(surLaPage, cables, strateDe);
  // Des rôles différents (un cœur, de l'accès, des postes) se lisent par niveaux, quelle que soit la forme des câbles ;
  // l'étoile, l'anneau, la ligne et le maillage valent entre pairs.
  const relies = new Set(cables.flat());
  const pairs = new Set(surLaPage.filter((e) => relies.has(e.id)).map(strateDe)).size <= 1;
  const conseillee: Disposition = reconnue && pairs ? dispositionDe(reconnue.topologie) : "hierarchie";
  const disposition = demandee ?? conseillee;
  const densiteChoisie = schema.affichage?.densite;
  if (disposition !== "hierarchie") {
    // Étoile, anneau, ligne, maillage : des câbles droits se lisent mieux, rien d'autre ne change.
    const places = ecarterDesCadres(ecarterDesObstacles(schema, page, libres, placerAutrement(disposition, libres, cables, strateDe)), dessines);
    return {
      reconnue,
      disposition,
      conseillee,
      places,
      strates: 0,
      lignes: 0,
      bouges: libres.filter((e) => Math.abs((places.get(e.id) as Point).x - e.position.x) > 1 || Math.abs((places.get(e.id) as Point).y - e.position.y) > 1).length,
      tailles: new Map(),
      cables: false,
      peignes: false,
      epure: dense && densiteChoisie === undefined,
      ...(dense && densiteChoisie !== undefined && densiteChoisie !== "epure" ? { densiteGardee: densiteChoisie } : {}),
    };
  }
  const chaines = options.chaines === true;
  const [dessous, dessus] = [placesParStrates(schema, page, libres, false, angle, chaines), placesParStrates(schema, page, libres, true, angle, chaines)];
  const choisi = dessus.cout < dessous.cout ? dessus : dessous;
  const lignes = choisi.lignes;
  const places = ecarterDesCadres(choisi.places, dessines);
  const tailles = new Map<string, TailleEquipement>();
  if (dense) {
    for (const e of libres) {
      if (e.taille) continue;
      const strate = strateDe(e);
      const cables = schema.liens.filter((l) => l.a.equipement === e.id || l.b.equipement === e.id).length;
      if (strate === 1 || strate === 2) tailles.set(e.id, "grand");
      else if (HEBERGES.has(e.type) || e.type === "bibliotheque-bandes") tailles.set(e.id, "petit");
      else if (strate === 3 && definition(e.type).categorie === "reseau" && cables <= CABLES_DU_PETIT) tailles.set(e.id, "petit");
    }
  }
  const densite = schema.affichage?.densite;
  return {
    reconnue,
    disposition,
    conseillee,
    places,
    strates: new Set(lignes.map((l) => l.strate)).size,
    lignes: lignes.length,
    bouges: libres.filter((e) => Math.abs((places.get(e.id) as Point).x - e.position.x) > 1 || Math.abs((places.get(e.id) as Point).y - e.position.y) > 1).length,
    tailles,
    cables: dense && trace === "droits",
    peignes: angle,
    epure: dense && densite === undefined,
    ...(dense && densite !== undefined && densite !== "epure" ? { densiteGardee: densite } : {}),
  };
}

/** Écrit une réorganisation dans le schéma : un seul geste, qu'un seul « Annuler » défait. */
export function appliquerReorganisation(schema: Schema, r: Reorganisation): void {
  for (const e of schema.equipements) {
    const place = r.places.get(e.id);
    if (place && !e.verrou) e.position = { x: place.x, y: place.y };
    const taille = r.tailles.get(e.id);
    if (taille && !e.taille) e.taille = taille;
  }
  if (r.cables) reglerTraceCables(schema, "coudes");
  if (r.peignes) schema.cablesEnPeigne = true;
  if (r.epure) schema.affichage = { ...(schema.affichage ?? {}), densite: "epure" };
}

/** Ce que le geste a fait, en une phrase. */
export function texteDeLaReorganisation(r: Reorganisation): string {
  const faits = [r.disposition === "hierarchie" ? `Rangé en ${r.strates} strate${r.strates > 1 ? "s" : ""}` : `Rangé en ${nomDeLaDisposition(r.disposition).toLowerCase()}`];
  if (r.cables) faits.push("câbles à angle");
  if (r.epure) faits.push("étiquettes épurées");
  if (r.tailles.size > 0) faits.push("tailles par rôle");
  const garde = r.densiteGardee ? ` Étiquettes laissées en « ${DENSITES.find((d) => d.valeur === r.densiteGardee)?.nom ?? r.densiteGardee} », votre réglage.` : "";
  const topologie = r.reconnue ? `Topologie : ${nomReconnu(r.reconnue).toLowerCase()}. ` : "";
  return `${topologie}${faits.join(" · ")}.${garde} Ctrl+Z pour annuler.`;
}
