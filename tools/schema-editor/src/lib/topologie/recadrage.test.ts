import { describe, expect, it } from "vitest";
import {
  adoucir,
  auMilieu,
  type Boite,
  type Cadrage,
  cadrageAGarder,
  cadrageApresLaFenetre,
  cadrageAuRetour,
  cadrageSuivi,
  dessinEntier,
  englobante,
  type EtatDuPlan,
  garderLeMilieu,
  glissement,
  partieCadree,
  partieVisible,
  zoomEntier,
} from "./recadrage";

const plan = { x: 100, y: 50, largeur: 800, hauteur: 600 };

describe("garder la sélection visible (36F)", () => {
  it("la partie visible : le plan, moins le volet à droite ou le tiroir en bas", () => {
    expect(partieVisible(plan, null)).toEqual({ x: 0, y: 0, largeur: 800, hauteur: 600 });
    expect(partieVisible(plan, { x: 560, y: 50, largeur: 340, hauteur: 600 })).toEqual({ x: 0, y: 0, largeur: 460, hauteur: 600 });
    expect(partieVisible(plan, { x: 100, y: 440, largeur: 800, hauteur: 210 })).toEqual({ x: 0, y: 0, largeur: 800, hauteur: 390 });
    // À côté du plan (une colonne à part) : il ne le recouvre pas.
    expect(partieVisible(plan, { x: 900, y: 50, largeur: 340, hauteur: 600 })).toEqual({ x: 0, y: 0, largeur: 800, hauteur: 600 });
    expect(partieVisible(plan, { x: 0, y: 0, largeur: 0, hauteur: 0 })).toEqual({ x: 0, y: 0, largeur: 800, hauteur: 600 });
  });

  it("glisse du plus court, avec la marge, et rien si elle est déjà visible", () => {
    const visible = { x: 0, y: 0, largeur: 460, hauteur: 600 };
    expect(glissement({ x: 100, y: 100, largeur: 60, hauteur: 60 }, visible)).toEqual({ x: 0, y: 0 });
    // Sous le volet : le plan glisse vers la gauche juste assez pour la sélection et 24 px.
    expect(glissement({ x: 600, y: 100, largeur: 60, hauteur: 60 }, visible)).toEqual({ x: 224, y: 0 });
    // Sous le tiroir, et au-dessus du haut.
    expect(glissement({ x: 100, y: 590, largeur: 60, hauteur: 40 }, { x: 0, y: 0, largeur: 800, hauteur: 390 })).toEqual({ x: 0, y: 264 });
    expect(glissement({ x: 100, y: -30, largeur: 60, hauteur: 40 }, visible, 10)).toEqual({ x: 0, y: -40 });
  });

  it("une sélection plus grande que la partie visible ne bouge que si elle en est sortie", () => {
    const visible = { x: 0, y: 0, largeur: 300, hauteur: 300 };
    expect(glissement({ x: -100, y: 30, largeur: 600, hauteur: 100 }, visible)).toEqual({ x: 0, y: 0 });
    expect(glissement({ x: 400, y: 30, largeur: 600, hauteur: 100 }, visible)).toEqual({ x: 376, y: 0 });
  });

  it("l'englobante, et l'adoucissement", () => {
    expect(englobante([])).toBeNull();
    expect(englobante([{ x: 0, y: 10, largeur: 10, hauteur: 10 }, { x: 40, y: -5, largeur: 5, hauteur: 5 }])).toEqual({ x: 0, y: -5, largeur: 45, hauteur: 25 });
    expect(adoucir(0)).toBe(0);
    expect(adoucir(1)).toBe(1);
    expect(adoucir(2)).toBe(1);
    expect(adoucir(0.5)).toBeCloseTo(0.875);
  });
});

describe("garder le milieu quand le plan change de taille", () => {
  it("décale le cadrage de la moitié de l'écart, au même zoom, pour que le milieu reste au milieu", () => {
    const camera = { x: 100, y: -50, zoom: 2 };
    const milieu = (c: typeof camera, l: number, h: number) => ({ x: c.x + l / 2 / c.zoom, y: c.y + h / 2 / c.zoom });
    const reduite = garderLeMilieu(camera, { largeur: 2400, hauteur: 900 }, { largeur: 1000, hauteur: 700 });
    expect(reduite).toEqual({ x: 450, y: 0, zoom: 2 });
    expect(milieu(reduite, 1000, 700)).toEqual(milieu(camera, 2400, 900));
  });

  it("ne bouge rien tant qu'une des deux tailles est inconnue", () => {
    const camera = { x: 10, y: 20, zoom: 1 };
    expect(garderLeMilieu(camera, { largeur: 0, hauteur: 600 }, { largeur: 800, hauteur: 600 })).toBe(camera);
    expect(garderLeMilieu(camera, { largeur: 800, hauteur: 600 }, { largeur: 800, hauteur: 0 })).toBe(camera);
  });
});

describe("« Tout voir »", () => {
  const marges = { haut: 60, bas: 64 };

  it("cadre entre l'en-tête et la barre, à côté du tiroir, tant qu'il reste de quoi voir", () => {
    const plan = { largeur: 1300, hauteur: 860 };
    expect(partieCadree(plan, null, marges)).toEqual({ x: 0, y: 60, largeur: 1300, hauteur: 736 });
    expect(partieCadree(plan, { x: 948, y: 64, largeur: 340, hauteur: 784 }, marges)).toEqual({ x: 0, y: 60, largeur: 948, hauteur: 736 });
    expect(partieCadree(plan, null, marges, 100)).toEqual({ x: 0, y: 160, largeur: 1300, hauteur: 636 });
    // Un tiroir par le bas, dans une petite fenêtre : entre les deux, il ne resterait rien à voir ; au-dessus de lui, si.
    expect(partieCadree({ largeur: 470, hauteur: 540 }, { x: 0, y: 189, largeur: 470, hauteur: 351 }, marges)).toEqual({ x: 0, y: 0, largeur: 470, hauteur: 189 });
    // Le bandeau d'une simulation, tiroir ouvert à 470 × 700 : sous lui, il ne reste pas de quoi voir. Le dessin passe sous
    // le bandeau, pas sous l'en-tête en plus.
    const tiroir = (hauteur: number) => ({ x: 0, y: Math.round(hauteur * 0.35), largeur: 470, hauteur: Math.round(hauteur * 0.65) });
    expect(partieCadree({ largeur: 470, hauteur: 860 }, tiroir(860), marges, 60)).toEqual({ x: 0, y: 120, largeur: 470, hauteur: 181 });
    expect(partieCadree({ largeur: 470, hauteur: 700 }, tiroir(700), marges, 60)).toEqual({ x: 0, y: 60, largeur: 470, hauteur: 185 });
    expect(partieCadree({ largeur: 470, hauteur: 540 }, tiroir(540), marges, 60)).toEqual({ x: 0, y: 0, largeur: 470, hauteur: 189 });
    // Un volet qui couvre presque tout le plan : le plan entier.
    expect(partieCadree({ largeur: 400, hauteur: 860 }, { x: 60, y: 0, largeur: 340, hauteur: 860 }, marges).largeur).toBe(400);
  });

  it("met le dessin au milieu de ce qu'on voit, en entier, avec un peu d'air", () => {
    const dessin = { x: 100, y: 50, largeur: 920, hauteur: 320 };
    const vue = { x: 0, y: 60, largeur: 500, hauteur: 736 };
    const zoom = zoomEntier(dessin, vue);
    expect(zoom).toBeCloseTo(0.47);
    const camera = auMilieu(dessin, vue, zoom);
    expect((dessin.x + dessin.largeur / 2 - camera.x) * zoom).toBeCloseTo(250);
    expect((dessin.y + dessin.hauteur / 2 - camera.y) * zoom).toBeCloseTo(60 + 368);
    expect(dessinEntier(dessin, camera, vue)).toBe(true);
    // Un immense dessin : plus rien ne se lirait sous 15 %.
    expect(zoomEntier({ x: 0, y: 0, largeur: 90_000, hauteur: 10 }, vue)).toBe(0.15);
  });

  it("le dessin se voit entier : dans la partie visible, bords compris", () => {
    const dessin = { x: 0, y: 0, largeur: 1000, hauteur: 500 };
    expect(dessinEntier(dessin, { x: 0, y: 0, zoom: 1 }, { x: 0, y: 0, largeur: 1000, hauteur: 500 })).toBe(true);
    // Sous l'en-tête, hors de chacun des bords, ou trop gros : il en sort.
    expect(dessinEntier(dessin, { x: 0, y: 0, zoom: 1 }, { x: 0, y: 60, largeur: 1000, hauteur: 500 })).toBe(false);
    expect(dessinEntier(dessin, { x: 10, y: 0, zoom: 1 }, { x: 0, y: 0, largeur: 1200, hauteur: 600 })).toBe(false);
    expect(dessinEntier(dessin, { x: -300, y: 0, zoom: 1 }, { x: 0, y: 0, largeur: 1200, hauteur: 600 })).toBe(false);
    expect(dessinEntier(dessin, { x: 0, y: -200, zoom: 1 }, { x: 0, y: 0, largeur: 1200, hauteur: 600 })).toBe(false);
    expect(dessinEntier(dessin, { x: 0, y: 0, zoom: 1.3 }, { x: 0, y: 0, largeur: 1200, hauteur: 600 })).toBe(false);
  });
});

// Un dessin de 1000 × 400, au zoom 1, au milieu d'un plan de 2400 × 900 où tout se voit.
const dessin: Boite = { x: 0, y: 0, largeur: 1000, hauteur: 400 };
type Etat = EtatDuPlan & { vue: Boite };
/** Un plan qui prend toute la fenêtre ; `tiroir` est la largeur que le tiroir en cache, à droite. */
const etat = (largeur: number, hauteur = 900, tiroir = 0): Etat => ({
  plan: { largeur, hauteur },
  fenetre: { largeur, hauteur },
  vue: { x: 0, y: 0, largeur: largeur - tiroir, hauteur },
});
/** Un cadrage qu'on vient de choisir. */
const voulu = (x: number, y: number, zoom: number): Cadrage => ({ camera: { x, y, zoom }, entier: false, avant: null });
/** La fenêtre passe d'une taille à l'autre, comme l'éditeur le fait : il regarde d'abord si le dessin se voyait entier. */
const passer = (c: Cadrage, avant: Etat, apres: Etat, d: Boite | null = dessin): Cadrage =>
  cadrageApresLaFenetre(cadrageSuivi(c, { x: 0, y: 0, ...avant.plan }, d), avant, apres, d);
const glisser = (c: Cadrage, x: number, y = 0): Cadrage => ({ ...c, camera: { ...c.camera, x: c.camera.x + x, y: c.camera.y + y } });
const centre = voulu(-700, -250, 1);
/** Le dessin au milieu de la vue, à un millième près. */
const auCentre = (c: Cadrage, e: Etat) => {
  expect((500 - c.camera.x) * c.camera.zoom).toBeCloseTo(e.vue.x + e.vue.largeur / 2);
  expect((200 - c.camera.y) * c.camera.zoom).toBeCloseTo(e.vue.y + e.vue.hauteur / 2);
};

describe("le cadrage avant que le plan bouge tout seul", () => {
  const libre = { x: 0, y: 60, largeur: 2400, hauteur: 776 };

  it("se souvient que le dessin se voyait entier, et le retient quand le plan a glissé tout seul", () => {
    const suivi = cadrageSuivi(centre, libre, dessin);
    expect(suivi).toEqual({ ...centre, entier: true });
    // La sélection sortie de sous le tiroir a poussé le dessin hors du plan : personne ne l'y a mis.
    const glisse = glisser(suivi, 900);
    expect(dessinEntier(dessin, glisse.camera, libre)).toBe(false);
    expect(cadrageSuivi(glisse, libre, dessin)).toBe(glisse);
  });

  it("ne l'invente pas : zoomé, glissé à la main ou vide, il ne l'était pas", () => {
    for (const c of [voulu(100, 50, 3), voulu(200, -250, 1), voulu(-700, -59, 1)]) expect(cadrageSuivi(c, libre, dessin)).toBe(c);
    expect(cadrageSuivi(centre, libre, null)).toBe(centre);
  });
});

describe("la fenêtre rétrécit", () => {
  it("recadre tout le dessin s'il se voyait entier et ne tiendrait plus au milieu gardé", () => {
    const reduit = passer(centre, etat(2400), etat(800));
    expect(reduit.camera.zoom).toBeCloseTo((800 / 1080) * 0.94);
    expect(reduit.avant).toEqual({ camera: centre.camera, dessin, plan: etat(2400).plan, fenetre: etat(2400).fenetre });
    expect(dessinEntier(dessin, reduit.camera, etat(800).vue)).toBe(true);
    auCentre(reduit, etat(800));
    // Moins haute seulement : c'est aussi rétrécir.
    const bas = passer(centre, etat(2400), etat(2400, 300));
    expect(bas.camera.zoom).toBeCloseTo((300 / 480) * 0.94);
    auCentre(bas, etat(2400, 300));
  });

  it("recadre à côté du tiroir, même s'il cachait déjà un bout du dessin", () => {
    const reduit = passer(centre, etat(2400, 900, 1000), etat(1200, 900, 352));
    expect(reduit.camera.zoom).toBeCloseTo((848 / 1080) * 0.94);
    auCentre(reduit, etat(1200, 900, 352));
    // Au-dessus de lui, dans une fenêtre étroite, et sous l'en-tête.
    const etroite = { ...etat(470, 860), vue: { x: 0, y: 60, largeur: 470, hauteur: 241 } };
    const serre = passer(voulu(-150, -230, 1), etat(1300, 860, 352), etroite);
    expect(dessinEntier(dessin, serre.camera, etroite.vue)).toBe(true);
    auCentre(serre, etroite);
  });

  it("recadre aussi quand le plan avait glissé tout seul pour sortir la sélection de sous le tiroir", () => {
    const glisse = glisser(cadrageSuivi(centre, etat(2400).vue, dessin), 900);
    const reduit = passer(glisse, etat(2400, 900, 1000), etat(1200, 900, 352));
    auCentre(reduit, etat(1200, 900, 352));
    // Rendue, elle retrouve le plan tel qu'il avait glissé ; agrandie sans avoir été réduite, elle ne recadre rien.
    expect(passer(reduit, etat(1200, 900, 352), etat(2400, 900, 1000))).toEqual(glisse);
    expect(passer(glisse, etat(2400, 900, 1000), etat(2500, 900, 1000))).toEqual(glisser(glisse, -50));
  });

  it("garde le milieu et le zoom tant que le dessin y tient", () => {
    // Posé un peu à gauche, il y reste : il n'est pas ramené au milieu sans raison.
    expect(passer(voulu(-620, -250, 1), etat(2400), etat(1200))).toEqual({ ...voulu(-20, -250, 1), entier: true });
  });

  it("ne grossit jamais : un petit dessin poussé contre un bord revient dans la vue au même zoom", () => {
    const petit = { x: 0, y: 0, largeur: 300, hauteur: 100 };
    // À gauche de la vue : le milieu gardé le laisserait dehors ; le cadrer comme « Tout voir » le grossirait trois fois.
    const colle = voulu(-20, -300, 0.5);
    expect(passer(colle, etat(2400), etat(800), petit).camera).toEqual({ x: 150 - 800, y: 50 - 900, zoom: 0.5 });
    // Moins large mais plus haute, pareil.
    expect(passer(colle, etat(2400), etat(800, 1400), petit).camera.zoom).toBe(0.5);
    // Plus gros que « Tout voir » ne le ferait, il tient encore en taille : le même zoom.
    expect(passer(voulu(-10, -50, 2), etat(2400), etat(800), petit).camera.zoom).toBe(2);
    // Rendue, la fenêtre le remet contre son bord.
    expect(passer(passer(colle, etat(2400), etat(800), petit), etat(800), etat(2400), petit).camera).toEqual(colle.camera);
  });

  it("ne grossit pas non plus quand le tiroir refermé laisse plus de place : encore réduite, elle garde le zoom", () => {
    const avecTiroir = passer(centre, etat(2400), etat(1000, 900, 352));
    expect(avecTiroir.camera.zoom).toBeCloseTo((648 / 1080) * 0.94);
    // Tiroir refermé, 980 px : le dessin pourrait être bien plus gros. Elle rétrécit, il attend qu'elle s'agrandisse.
    const encore = passer(avecTiroir, etat(1000), etat(980));
    expect(encore.camera.zoom).toBe(avecTiroir.camera.zoom);
    auCentre(encore, etat(980));
    expect(passer(encore, etat(980), etat(990)).camera.zoom).toBeCloseTo((990 / 1080) * 0.94);
    // Même là où il tiendrait au zoom d'avant : 2300 px, tiroir refermé.
    const aPeine = passer(centre, etat(2400, 900, 1400), etat(2380, 900, 1400));
    expect(aPeine.camera.zoom).toBeLessThan(1);
    expect(passer(aPeine, etat(2380), etat(2300)).camera.zoom).toBe(aPeine.camera.zoom);
  });

  it("moins large mais plus haute : recadre quand le dessin ne tient plus en largeur, sans le grossir", () => {
    const reduit = passer(centre, etat(2400), etat(800, 1400));
    expect(reduit.camera.zoom).toBeCloseTo((800 / 1080) * 0.94);
    auCentre(reduit, etat(800, 1400));
  });

  it("garde le milieu et le zoom si l'on avait zoomé ou glissé de sorte qu'un bout du dessin était hors de vue", () => {
    const zoome = voulu(100, 50, 3);
    expect(passer(zoome, etat(2400), etat(800))).toEqual({ ...zoome, camera: garderLeMilieu(zoome.camera, etat(2400).plan, etat(800).plan) });
    expect(passer(voulu(200, -250, 1), etat(2400), etat(800))).toEqual(voulu(1000, -250, 1));
  });
});

describe("la fenêtre s'agrandit", () => {
  it("garde le milieu et le zoom qu'on a voulus, même pour un petit dessin", () => {
    expect(passer(voulu(-100, -250, 0.5), etat(800), etat(2400)).camera).toEqual({ x: -1700, y: -250, zoom: 0.5 });
  });

  it("après une réduction, le zoom remonte avec elle jusqu'à celui d'avant, et pas plus haut", () => {
    const reduit = passer(centre, etat(2400), etat(600));
    const remonte = passer(reduit, etat(600), etat(800));
    expect(remonte.camera.zoom).toBeCloseTo((800 / 1080) * 0.94);
    auCentre(remonte, etat(800));
    // Rendue, elle retrouve exactement le cadrage de départ ; plus grande encore, le zoom ne bouge plus.
    const rendu = passer(remonte, etat(800), etat(2400));
    expect(rendu).toEqual({ ...centre, entier: true });
    expect(passer(rendu, etat(2400), etat(3400)).camera).toEqual({ x: -1200, y: -250, zoom: 1 });
  });

  it("le cadrage ne dépend pas des étapes, à l'aller comme au retour", () => {
    let cadrage = centre;
    for (let l = 2400; l > 500; l -= 20) {
      cadrage = passer(cadrage, etat(l), etat(l - 20));
      expect(dessinEntier(dessin, cadrage.camera, etat(l - 20).vue)).toBe(true);
      const direct = passer(centre, etat(2400), etat(l - 20)).camera;
      for (const cle of ["x", "y", "zoom"] as const) expect(cadrage.camera[cle]).toBeCloseTo(direct[cle]);
    }
    for (let l = 500; l < 2400; l += 20) {
      cadrage = passer(cadrage, etat(l), etat(l + 20));
      expect(cadrage.camera.zoom).toBeCloseTo(passer(centre, etat(2400), etat(l + 20)).camera.zoom);
    }
    for (const cle of ["x", "y", "zoom"] as const) expect(cadrage.camera[cle]).toBeCloseTo(centre.camera[cle]);
  });

  it("retrouve le zoom d'avant quand le plan a glissé tout seul entre-temps (un équipement choisi)", () => {
    const reduit = passer(centre, etat(2400), etat(800));
    expect(passer(glisser(reduit, 300, 40), etat(800, 900, 352), etat(2400))).toEqual({ ...centre, entier: true });
  });

  it("recadre le dessin modifié entre-temps s'il ne tient plus dans le cadrage d'avant, et le retrouve s'il y tient", () => {
    const reduit = passer(centre, etat(2400), etat(800));
    // Un équipement descendu dans la place libre sous le dessin : au cadrage d'avant, il serait sous le bas de la fenêtre.
    const descendu = { ...dessin, hauteur: 1100 };
    const rendu = passer(reduit, etat(800), etat(2400), descendu);
    expect(rendu.camera.zoom).toBeCloseTo((900 / 1180) * 0.94);
    expect(dessinEntier(descendu, rendu.camera, etat(2400).vue)).toBe(true);
    // Agrandie encore, il remonte jusqu'au zoom d'avant ; remis en place (Ctrl+Z), il retrouve le cadrage d'avant.
    const grand = passer(rendu, etat(2400), etat(2400, 1200), descendu);
    expect(grand.camera.zoom).toBe(1);
    expect(dessinEntier(descendu, grand.camera, etat(2400, 1200).vue)).toBe(true);
    expect(passer(rendu, etat(2400), etat(2500)).camera).toEqual({ x: -750, y: -250, zoom: 1 });
    // Modifié, mais entier dans le cadrage d'avant : c'est lui.
    expect(passer(reduit, etat(800), etat(2400), { ...dessin, hauteur: 500 })).toEqual({ ...centre, entier: true });
  });

  it("accrochée à un bord de l'écran puis rendue, elle retrouve son zoom : moins haute, mais plus large", () => {
    const accrochee = passer(centre, etat(2400), etat(800, 1400));
    expect(passer(accrochee, etat(800, 1400), etat(2400))).toEqual({ ...centre, entier: true });
  });

  it("oublie le zoom d'avant dès qu'on a touché au cadrage : il garde son milieu", () => {
    const reduit = passer(centre, etat(2400), etat(800));
    expect(passer({ ...reduit, entier: false, avant: null }, etat(800), etat(2400)).camera.zoom).toBe(reduit.camera.zoom);
  });

  it("ne dézoome pas quand un tiroir ouvert entre-temps ne laisse plus la place, et remonte une fois refermé", () => {
    const reduit = passer(centre, etat(2400), etat(800));
    const garde = passer(reduit, etat(800, 900, 352), etat(850, 900, 352));
    expect(garde).toEqual({ ...reduit, camera: garderLeMilieu(reduit.camera, etat(800).plan, etat(850).plan) });
    expect(passer(garde, etat(850), etat(2400))).toEqual({ ...centre, entier: true });
  });
});

describe("la fenêtre change de taille, le dessin ne bouge pas", () => {
  it("quand seul le plan a changé (le volet, l'onglet Ports)", () => {
    expect(cadrageApresLaFenetre(centre, etat(2400), { ...etat(800), fenetre: etat(2400).fenetre }, dessin)).toBe(centre);
  });

  it("quand la taille du plan est nulle, avant ou après", () => {
    const cache = { ...etat(800), plan: { largeur: 0, hauteur: 0 } };
    const entier = { ...centre, entier: true };
    expect(cadrageApresLaFenetre(entier, etat(2400), cache, dessin)).toBe(entier);
    expect(cadrageApresLaFenetre(entier, cache, etat(2400), dessin)).toBe(entier);
  });

  it("schéma vide : son milieu est gardé", () => {
    expect(passer(centre, etat(2400), etat(800), null)).toEqual(voulu(100, -250, 1));
    expect(cadrageApresLaFenetre({ ...centre, entier: true }, etat(2400), etat(800), null).camera).toEqual({ x: 100, y: -250, zoom: 1 });
  });
});

describe("le cadrage d'une page revue", () => {
  const garde = { cadrage: voulu(100, -50, 2), etat: { plan: { largeur: 2400, hauteur: 900 }, fenetre: { largeur: 2400, hauteur: 1000 } } };
  const revue = (largeur: number, hauteur: number, fenetre: { largeur: number; hauteur: number }): Etat => ({ plan: { largeur, hauteur }, fenetre, vue: { x: 0, y: 0, largeur, hauteur } });

  it("n'est pas gardé quand la page est quittée avant d'avoir été cadrée : elle sera cadrée entière à son retour", () => {
    const parDefaut = voulu(-400, -300, 1);
    expect(cadrageAGarder(false, parDefaut, { ...garde.etat, plan: { largeur: 800, hauteur: 600 } })).toBeNull();
  });

  it("est gardé, à part du plan qui continue de bouger, quand la page a été cadrée", () => {
    const cadrage = { ...garde.cadrage, camera: { ...garde.cadrage.camera } };
    const gardee = cadrageAGarder(true, cadrage, garde.etat);
    expect(gardee).toEqual(garde);
    cadrage.camera.x = 0;
    expect(gardee?.cadrage.camera.x).toBe(100);
  });

  it("revient tel quel quand seul le plan a changé de taille, la fenêtre non (le volet élargi sur une autre page)", () => {
    expect(cadrageAuRetour(garde, revue(2280, 900, { largeur: 2400, hauteur: 1000 }), dessin)).toBe(garde.cadrage);
  });

  it("garde son milieu quand la fenêtre a changé de taille entre-temps et qu'on avait zoomé dans le dessin", () => {
    expect(cadrageAuRetour(garde, revue(1000, 700, { largeur: 1000, hauteur: 800 }), dessin)).toEqual(voulu(450, 0, 2));
    // Seule la hauteur de la fenêtre a changé : c'est assez.
    expect(cadrageAuRetour(garde, revue(2400, 700, { largeur: 2400, hauteur: 800 }), dessin)).toEqual(voulu(100, 0, 2));
  });

  it("montre tout le dessin après une réduction faite sur une autre page, comme si on ne l'avait pas quittée", () => {
    const entiere = cadrageAGarder(true, { ...centre, entier: true }, etat(2400));
    if (!entiere) throw new Error("la page a été cadrée");
    const reduite = cadrageAuRetour(entiere, etat(800), dessin);
    expect(reduite).toEqual(passer(centre, etat(2400), etat(800)));
    expect(dessinEntier(dessin, reduite.camera, etat(800).vue)).toBe(true);
    // Quittée réduite et revue dans la fenêtre rendue, elle retrouve aussi son zoom.
    const quittee = cadrageAGarder(true, reduite, etat(800));
    expect(quittee && cadrageAuRetour(quittee, etat(2400), dessin).camera).toEqual(centre.camera);
  });
});
