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

/** `aLAplomb` : une ligne faite seulement de machines hébergées dont l'hôte est connu, posée sous leurs hôtes ; elle ne se décale pas. */
type Ligne = { strate: number; equipements: Equipement[]; aLAplomb?: true };

/**
 * Le niveau de chacun dans sa strate, par rangs : 0 pour qui n'est câblé à personne de sa strate d'un rang plus petit,
 * sinon une ligne sous le plus bas de ceux-là. Le pare-feu derrière sa CPE, la distribution derrière le cœur, les
 * serveurs derrière leur switch d'accès : chaque niveau prend sa ligne, le câble descend au lieu de longer la ligne
 * (retour de l'essai.75). Rien ne dépend de la strate du dessus : sans Internet dessiné, avec un équipement du dessus
 * verrouillé, dans une zone ou sur une autre page, ou pour les seuls nouveaux de « Décrire », la box passe quand même
 * au-dessus du pare-feu.
 *
 * Un câble entre deux équipements de même rang ne fait descendre ni l'un ni l'autre : deux cœurs, une paire de pare-feu,
 * des switches en chaîne, un modem et son routeur. Ceux qu'il relie prennent la ligne du plus bas d'entre eux, comme
 * deux jumeaux que la revue reconnaît (`jumeaux` : une haute disponibilité déclarée entre eux, ou deux voisins en
 * commun), câblés entre eux ou non. Une paire de pare-feu dont un seul est câblé à la CPE reste sur une ligne, sous
 * elle, au lieu de se couper.
 *
 * Le niveau d'un équipement ne dépend que d'équipements d'un rang plus petit : calculé du plus petit rang au plus grand,
 * il ne tourne jamais en rond.
 */
function niveauxDe(membres: readonly Equipement[], cables: ReadonlyMap<string, readonly string[]>, jumeaux: (a: Equipement, b: Equipement) => boolean): Map<string, number> {
  const parId = new Map(membres.map((e) => [e.id, e]));
  const niveaux = new Map<string, number>();
  const rangs = [...new Set(membres.map(rangDe))].sort((a, b) => a - b);
  for (const rang of rangs) {
    const duRang = membres.filter((e) => rangDe(e) === rang);
    /** Ses voisins de câble dans sa strate : ceux d'un rang donné, ou de tout rang plus petit. */
    const relies = (e: Equipement, garder: (f: Equipement) => boolean) =>
      (cables.get(e.id) ?? []).flatMap((v) => {
        const f = parId.get(v);
        return f && strateDe(f) === strateDe(e) && garder(f) ? [f] : [];
      });
    const propre = (e: Equipement) => Math.max(0, ...relies(e, (f) => rangDe(f) < rang).map((f) => (niveaux.get(f.id) as number) + 1));
    // Ceux de ce rang que des câbles ou des jumelages relient de proche en proche : un seul niveau pour tous.
    for (const e of duRang) {
      if (niveaux.has(e.id)) continue;
      const ensemble = [e];
      for (let k = 0; k < ensemble.length; k++) {
        const x = ensemble[k] as Equipement;
        const proches = [...relies(x, (f) => rangDe(f) === rang), ...duRang.filter((f) => strateDe(f) === strateDe(x) && jumeaux(x, f))];
        for (const proche of proches) if (!ensemble.includes(proche)) ensemble.push(proche);
      }
      const niveau = Math.max(...ensemble.map(propre));
      for (const f of ensemble) niveaux.set(f.id, niveau);
    }
  }
  return niveaux;
}

/**
 * Les lignes d'une page, de haut en bas : une par niveau de chaque strate, ou plusieurs quand un niveau dépasse six de
 * front. Une strate sur plusieurs niveaux donne d'abord une ligne à ses machines hébergées : sur celle d'un point
 * d'accès, elles ne seraient plus posées sous leur hôte.
 */
function lignesDe(libres: readonly Equipement[], hotes: ReadonlyMap<string, string>, reseauDessus: boolean, niveaux: ReadonlyMap<string, number>): Ligne[] {
  const lignes: Ligne[] = [];
  const parStrate = (strate: number) => libres.filter((e) => strateDe(e) === strate).sort((x, y) => x.position.x - y.position.x || x.position.y - y.position.y);
  // Un groupe par niveau, du plus haut au plus bas, chacun rangé comme une strate.
  const niveauDe = (e: Equipement) => niveaux.get(e.id) as number;
  const parNiveau = (membres: readonly Equipement[]) => [...new Set(membres.map(niveauDe))].sort((a, b) => a - b).map((n) => membres.filter((e) => niveauDe(e) === n));
  const heberge = (e: Equipement) => HEBERGES.has(e.type) && hotes.has(e.id);
  const groupes = Array.from(STRATES, (_, strate) => {
    const membres = parStrate(strate);
    const heberges = membres.filter(heberge);
    if (heberges.length === 0 || new Set(membres.map(niveauDe)).size <= 1) return parNiveau(membres);
    return [heberges, ...parNiveau(membres.filter((e) => !heberges.includes(e)))];
  });
  for (const [strate, membresDesGroupes] of groupes.entries()) {
    for (const membres of membresDesGroupes) ranger(strate, membres);
  }
  return lignes;

  function ranger(strate: number, membres: Equipement[]): void {
    if (membres.length === 0) return;
    // Une ligne faite seulement de machines hébergées dont l'hôte est connu se pose sous leurs hôtes, qu'elle soit en tête
    // d'une strate sur plusieurs niveaux ou que la strate, d'un seul niveau, la leur donne au-delà de six de front.
    const ligne = (equipements: Equipement[]): Ligne => (equipements.every(heberge) ? { strate, equipements, aLAplomb: true } : { strate, equipements });
    // Des machines sans hôte restent à part des autres, quelle que soit la largeur de la strate.
    const aPart = strate === 4 && membres.some((e) => familleDe(e, hotes) === 1) && membres.some((e) => familleDe(e, hotes) !== 1);
    if (membres.length <= PAR_LIGNE && !aPart) {
      lignes.push(ligne(membres));
      return;
    }
    // Dans la strate 3, à un même niveau (des serveurs et des switches d'accès que rien ne câble entre eux), les serveurs
    // au-dessus des switches, ou l'inverse : le meilleur des deux est gardé. Un serveur câblé à un switch d'accès est
    // d'un niveau plus bas : il reste toujours dessous.
    for (const famille of strate === 3 && reseauDessus ? [1, 0, 2] : [0, 1, 2]) {
      const groupe = membres.filter((e) => familleDe(e, hotes) === famille);
      const nombre = Math.ceil(groupe.length / PAR_LIGNE);
      const parLigne = Math.ceil(groupe.length / Math.max(1, nombre));
      for (let debut = 0; debut < groupe.length; debut += parLigne) lignes.push(ligne(groupe.slice(debut, debut + parLigne)));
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

function placesParStrates(schema: Schema, page: string | undefined, libres: Equipement[], reseauDessus: boolean, angle: boolean): { places: Map<string, Point>; lignes: Ligne[]; cout: number; deCote: number } {
  const prepare = preparer(schema, page);
  const ids = new Set(libres.map((e) => e.id));
  const lier = (carte: Map<string, string[]>, a: string, b: string) => {
    if (a === b || !ids.has(a) || !ids.has(b)) return;
    carte.get(a)?.push(b);
    carte.get(b)?.push(a);
  };
  // Les câbles seuls disent le niveau dans une strate : un hébergement relie une machine à son hôte sans la faire descendre.
  const cables = new Map<string, string[]>(libres.map((e) => [e.id, []]));
  for (const t of prepare.traits) lier(cables, t.a.id, t.b.id);
  // Les voisins rapprochent : les câbles, et l'hébergement en plus.
  const voisins = new Map([...cables].map(([id, relies]) => [id, [...relies]]));
  const hotes = hotesDe(schema, libres);
  for (const [heberge, hote] of hotes) lier(voisins, heberge, hote);

  // Une strate 3 trop large : serveurs et stockage quittent les lignes pour se poser de part et d'autre du cœur, comme
  // on dessine un cœur de réseau. Leurs câbles n'ont alors aucune rangée à traverser, quel que soit le tracé.
  const pivots = libres.filter((e) => strateDe(e) === 2);
  const troisieme = libres.filter((e) => strateDe(e) === 3);
  const ressources = troisieme.filter((e) => definition(e.type).categorie !== "reseau");
  const deCote = new Set(troisieme.length > PAR_LIGNE && pivots.length > 0 && ressources.length < troisieme.length ? ressources.map((e) => e.id) : []);
  for (const [heberge, hote] of hotes) if (deCote.has(hote)) deCote.add(heberge);
  // Ce qui est posé de côté n'a pas de ligne : il ne fait descendre personne sous la sienne.
  const surLesLignes = libres.filter((e) => !deCote.has(e.id));
  const niveaux = niveauxDe(surLesLignes, cables, prepare.jumeaux);
  const lignes = lignesDe(surLesLignes, hotes, reseauDessus, niveaux);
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

  // Une strate sur plusieurs lignes : les câbles d'une ligne traversent celle d'à côté. Chaque ligne peut se décaler d'un
  // quart ou d'un demi-pas pour glisser entre eux. Toutes les combinaisons sont essayées : de proche en proche, une ligne
  // bougerait pour une autre et s'y tiendrait. Les lignes d'un même niveau (plus de six de front : l'accès, les postes)
  // passent d'abord ; les places qui restent vont aux autres (le pare-feu sous sa box, un serveur sous son switch), pour
  // que la descente d'au-dessus ne tombe pas sur eux. Une ligne de machines hébergées reste sous leurs hôtes : elle ne se
  // décale pas. Elle compte pourtant dans son niveau : les postes à côté desquels elle a pris sa ligne, au-delà de six de
  // front, passent avant les lignes d'un seul équipement (une box, un pare-feu, un cœur, une distribution en chaîne), sans
  // quoi ils ne seraient plus essayés et leurs descentes tomberaient sur les VM.
  const niveauDeLaLigne = (l: Ligne) => niveaux.get((l.equipements[0] as Equipement).id);
  const deSaStrate = (l: Ligne) => lignes.filter((x) => x.strate === l.strate);
  const decalable = (l: Ligne) => l.aLAplomb !== true;
  const larges = lignes.flatMap((l, k) => (decalable(l) && deSaStrate(l).filter((x) => niveauDeLaLigne(x) === niveauDeLaLigne(l)).length > 1 ? [k] : []));
  const etagees = lignes.flatMap((l, k) => (decalable(l) && deSaStrate(l).length > 1 && !larges.includes(k) ? [k] : []));
  const coupees = [...larges, ...etagees].slice(0, COUPEES_MAX);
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
    // La hauteur de la ligne la plus haute des pivots : les cœurs, quand la distribution est sur la ligne d'en dessous,
    // dans quelque ordre qu'ils aient été créés.
    const [gauche, droite, niveau] = [Math.min(...coeur.map((p) => p.x)), Math.max(...coeur.map((p) => p.x)), Math.min(...coeur.map((p) => p.y))];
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
 * `cablesDroits` : les câbles resteront droits quoi qu'il arrive (aucun préréglage ne sera appliqué), les places se
 * cherchent pour eux.
 */
export function reorganiser(schema: Schema, page: string | undefined, demandee?: Disposition, options: { cablesDroits?: boolean } = {}): Reorganisation | null {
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
  const [dessous, dessus] = [placesParStrates(schema, page, libres, false, angle), placesParStrates(schema, page, libres, true, angle)];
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
    // Des câbles qui doivent rester droits ne passent pas à angle : comme `angle`, les places se sont cherchées pour eux.
    cables: dense && trace === "droits" && options.cablesDroits !== true,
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
