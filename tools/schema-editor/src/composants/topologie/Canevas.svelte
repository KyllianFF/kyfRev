<script lang="ts">
  import AlignHorizontalDistributeCenter from "@lucide/svelte/icons/align-horizontal-distribute-center";
  import AlignStartVertical from "@lucide/svelte/icons/align-start-vertical";
  import AlignVerticalDistributeCenter from "@lucide/svelte/icons/align-vertical-distribute-center";
  import Cable from "@lucide/svelte/icons/cable";
  import Copy from "@lucide/svelte/icons/copy";
  import CopyPlus from "@lucide/svelte/icons/copy-plus";
  import Group from "@lucide/svelte/icons/group";
  import Ungroup from "@lucide/svelte/icons/ungroup";
  import Spline from "@lucide/svelte/icons/spline";
  import Trash2 from "@lucide/svelte/icons/trash-2";
  import Undo2 from "@lucide/svelte/icons/undo-2";
  import { onMount, tick, untrack } from "svelte";
  import { nomDeLaPage, type Renvoi } from "../../lib/topologie/pages";
  import type { Zone } from "../../lib/placement";
  import { definition } from "../../lib/topologie/catalogue";
  import {
    adresseAffichee,
    blocDuNom,
    badgeDeZone,
    boiteDe,
    coteDe,
    COULEUR_MAINTENANCE,
    cadreAnnotation,
    cadreDuSchema,
    cadreEtiquette,
    cheminDe,
    couleurDe,
    courbureParDefaut,
    courbureVers,
    dessinerAnnotation,
    estCoude,
    estFond,
    estVerrouillee,
    estForme,
    estImage,
    poigneeDeCourbure,
    seRedimensionne,
    sousLesCables,
    dessinerEtiquette,
    etiquettesDuBrin,
    dessinerRenvoi,
    dessinerMarque,
    type Etiquette,
    estZone,
    ligneDuNom,
    masques,
    mettreEnPage,
    milieu,
    placeSurLeTrace,
    traceEntre,
    traitDuSupport,
    transformeDuBloc,
  } from "../../lib/topologie/dessin";
  import type { EditeurSchema } from "../../lib/topologie/etat.svelte";
  import {
    angleDeLaPoignee,
    type CibleEtiquette,
    CRAN,
    cranSuivant,
    memeCible,
    placer,
    poseDe,
    remettre,
    tourner,
  } from "../../lib/topologie/etiquettes";
  import { illustration } from "../../lib/topologie/illustrations";
  import { chargerImage, ecouterImages, imageDe } from "../../lib/topologie/images";
  import { type FormeOutil, nomDeLaForme, nouvelleForme, tailleParDefaut } from "../../lib/topologie/formes";
  import {
    type Annotation,
    COULEURS_ANNOTATION,
    type Equipement,
    equipementDe,
    GENRES_RELATION,
    type GenreRelation,
    type Lien,
    nouvelId,
    type Point,
    SUPPORTS,
    type Support,
  } from "../../lib/topologie/modele";
  import {
    ALIGNEMENTS,
    type Alignement,
    ajouterInterface,
    aligner,
    connecter,
    rebrancher,
    relier,
    repartir,
  } from "../../lib/topologie/operations";
  import {
    cablesEntre,
    effacer,
    epurer,
    groupeDeCables,
    type Outil,
    tirerCable,
  } from "../../lib/topologie/simplifie";
  import { type Branchement, branchementDe, cablesDuFaisceau, enEvidence } from "../../lib/topologie/lisibilite";
  import type { Repere } from "../../lib/topologie/pannes";
  import { CABLES_ANIMES_MAX, flecheDuTrafic } from "../../lib/topologie/trafic";
  import type { TonEcart } from "../../lib/topologie/memoire";
  import {
    adoucir,
    auMilieu,
    type Boite,
    type Cadrage,
    cadrageAGarder,
    cadrageApresLaFenetre,
    cadrageAuRetour,
    type CadrageGarde,
    cadrageSuivi,
    type Camera,
    dessinEntier,
    DUREE_GLISSEMENT,
    englobante,
    type EtatDuPlan,
    glissement,
    memeTaille,
    partieCadree,
    partieVisible,
    type Taille,
    zoomEntier,
  } from "../../lib/topologie/recadrage";
  import { agregatDe, champsDe, configDuBout, estTrunk, texteTrunk } from "../../lib/topologie/vlans";
  import { VUES, vue as vueDe } from "../../lib/topologie/vues";
  import Bulle from "./Bulle.svelte";
  import { cibleSuivante } from "../../lib/topologie/visee";
  import BulleCable from "./BulleCable.svelte";
  import BulleFlux from "./BulleFlux.svelte";
  import BulleEquipement from "./BulleEquipement.svelte";
  import MenuPorts from "./MenuPorts.svelte";

  // Canevas de l'éditeur de schémas réseau (D39). Le modèle est la seule
  // source : le canevas le lit et ne fait qu'y appliquer des gestes.
  let {
    editeur,
    grille = $bindable(true),
    main = $bindable(false),
    miniCarte = $bindable(true),
    zoom = $bindable(1),
    trouves = null,
    simplifie = false,
    outil = $bindable("choisir"),
    branchement = $bindable(null),
    pose = $bindable(null),
    marges = { haut: 0, bas: 0 },
    ouvertEnHaut,
    genreRelation = "dependance",
    formeOutil = "rectangle",
    onconnecter,
    ondeposer,
    onretirer,
    oncopier,
    ondupliquer,
    onavance,
    onmenu,
    recouvrement,
    phrase,
    reperes = [],
    halo = null,
    alertes = null,
    panne = null,
    onpanne,
    trafic = null,
    traficPropose = false,
    ontrafic,
    lecture = false,
    onrepere,
    ecarts = null,
    deplaces = null,
  }: {
    editeur: EditeurSchema;
    /** Mode simplifié (11A) : vue simplifiée, câbles sans choix de port, bulles près de l'objet choisi. */
    simplifie?: boolean;
    /** L'outil de la barre d'outils. */
    outil?: Outil;
    /** Tuile du plateau cliquée : le prochain clic sur le plan la pose. */
    pose?: string | null;
    /** Ce que l'en-tête et la barre flottants (54B) recouvrent du plan, en haut et en bas : « Ajuster » cadre entre les deux. */
    marges?: { haut: number; bas: number };
    /**
     * Ce qui s'est ouvert en haut du plan, sous l'en-tête (la barre des pages, la recherche, la phrase de « Décrire »), dans
     * les coordonnées de la fenêtre : les consignes se posent dessous.
     */
    ouvertEnHaut?: () => DOMRect[];
    /** Genre de la relation que trace l'outil Relation. */
    genreRelation?: GenreRelation;
    /** Ce que dessine l'outil « Forme » (37C) : une zone ou une forme. */
    formeOutil?: FormeOutil;
    /** Passer en mode avancé (lien d'une bulle), la sélection gardée. */
    onavance?: () => void;
    /** Aimantation à la grille. */
    grille?: boolean;
    /** Outil « main » : tout glissement déplace le plan. */
    main?: boolean;
    /** Mini-carte affichée en bas à droite. */
    miniCarte?: boolean;
    /** Niveau de zoom (lecture seule pour le parent). */
    zoom?: number;
    /** Recherche en cours (D49) : les autres équipements sont estompés. */
    trouves?: Set<string> | null;
    /** Geste de connexion : de `source`, vers `destination` si lâché sur un équipement. */
    onconnecter: (source: string, destination?: string) => void;
    /** Un élément de la bibliothèque est déposé sur le plan. */
    ondeposer: (genre: string, point: Point) => void;
    /** Actions rapides sur la sélection (barre au-dessus de l'objet choisi). */
    onretirer: () => void;
    oncopier: () => void;
    ondupliquer: () => void;
    /**
     * Clic droit sur un équipement (ou touche Menu, Maj+F10) : le menu de ses actions, au point `ancre` de la fenêtre,
     * sur les équipements choisis `ids` ; `origine` reprend la main quand il se ferme.
     */
    onmenu?: (ids: string[], ancre: Point, origine: SVGElement) => void;
    /**
     * Ce qui recouvre le plan (le volet ouvert par-dessus, ou en tiroir), dans les coordonnées de la fenêtre : la sélection
     * se garde visible dans ce qu'il laisse voir (36F). Rien : le plan est vu en entier.
     */
    recouvrement?: () => DOMRect | null;
    /** La phrase de « Décrire », posée en haut du plan (59A), dans les coordonnées de la fenêtre : le dessin se cadre dessous. */
    phrase?: () => DOMRect | null;
    /** Des repères numérotés sur des objets du plan (les fautes désignées d'un exercice de dépannage, 34B). */
    reperes?: Repere[];
    /** Ce que la carte survolée de la revue concerne (52A) : équipements entourés, câbles accentués. */
    halo?: readonly string[] | null;
    /** Niveau 3 de la revue (52C) : l'adresse en cause sous chaque équipement, les câbles fautifs épaissis. */
    alertes?: { adresses: ReadonlyMap<string, string>; liens: ReadonlySet<string>; chemins?: ReadonlySet<string>; cibles?: ReadonlySet<string> } | null;
    /** La simulation de panne (52D), en calque : ce qui est en panne se barre, ce qui est coupé se grise, les câbles morts passent en pointillés d'alerte. */
    panne?: { pannes: ReadonlySet<string>; coupes: ReadonlySet<string>; cables: ReadonlySet<string>; resume: string } | null;
    /** En présentation (53B), le plan se regarde : le fond se fait glisser, la mini-carte s'en va, les traits et les noms grossissent. */
    lecture?: boolean;
    /** En simulation, un clic sur un équipement ou un câble le met en panne ; Maj+clic l'ajoute aux autres. */
    onpanne?: ((id: string, ajouter: boolean) => void) | undefined;
    /** Le trafic (58A) : les câbles empruntés vers l'extérieur, ceux en secours, les équipements qui prennent le relais. */
    trafic?: { sens: ReadonlyMap<string, string>; secours: ReadonlySet<string>; relais: ReadonlySet<string> } | null;
    /** L'interrupteur « Trafic » du bandeau de la simulation. */
    traficPropose?: boolean;
    ontrafic?: (() => void) | undefined;
    /** Un repère du plan vient d'être désigné : la revue ouvre sa carte. */
    onrepere?: ((objet: string) => void) | undefined;
    /** Les places proposées par la revue (49B) : chaque équipement déplacé se voit en tirets là où il irait. */
    deplaces?: ReadonlyMap<string, Point> | null;
    /** Les écarts d'un schéma refait de mémoire (34C), sur le plan du modèle : ce qui manque en tirets, ce qui est faux. */
    ecarts?: Map<string, TonEcart> | null;
    /** Le branchement du câble (ou du faisceau) survolé ou seul choisi, dit en clair (44B) ; lu par le parent. */
    branchement?: Branchement | null;
  } = $props();

  const PAS = 20;
  // La page montrée (30A) : le plan ne dessine et ne touche qu'elle ; ses câbles vers les autres pages sont des renvois.
  const schema = $derived(editeur.vuePage);
  /** La prévisualisation de « Sécuriser » (51C) : ce qui est ajouté se montre en pointillés verts, ce qui est rebranché en gris. */
  const marques = $derived(editeur.apercu?.marques ?? null);
  /** Ce que la prévisualisation de « Sécuriser » déplace, avec l'ancienne place : un contour y reste (55B, M1). */
  const anciennesPlaces = $derived(editeur.apercu?.deplaces ?? null);
  // Le mode simplifié dessine la vue simplifiée, sans changer la vue du schéma.
  const v = $derived(vueDe(simplifie ? "simplifiee" : schema.vue));
  const dessine = $derived(simplifie ? epurer(schema) : schema);
  const caches = $derived(masques(schema));
  const parId = $derived(new Map(schema.equipements.map((e) => [e.id, e])));

  // Les images (37C) : lues dans le coffre une fois chacune ; le plan se redessine quand l'une arrive.
  let imagesLues = $state(0);
  onMount(() => ecouterImages(() => imagesLues++));
  $effect(() => {
    for (const n of editeur.vuePage.annotations) if (n.fichier) void chargerImage(n.fichier);
  });
  /** Le thème est sombre : un plan noir sur blanc qui le demande s'y inverse. */
  let sombre = $state(false);
  const lireTheme = () => {
    sombre = getComputedStyle(document.documentElement).getPropertyValue("--schema").trim() === "dark";
  };
  onMount(() => {
    lireTheme();
    document.addEventListener("theme", lireTheme);
    return () => document.removeEventListener("theme", lireTheme);
  });

  let svg = $state<SVGSVGElement>();
  let largeur = $state(800);
  /** La largeur de la barre posée sur le plan : elle reste dans le cadre, même près d'un bord (petite fenêtre). */
  let largeurBarre = $state(0);
  let hauteur = $state(600);
  let camera = $state<Camera>({ x: -400, y: -300, zoom: 1 });
  let espace = $state(false);
  const plan = $derived(espace || main);

  $effect(() => {
    zoom = camera.zoom;
  });

  // Chaque page garde son cadrage : on la retrouve comme on l'a laissée ; une page jamais vue est cadrée entière. L'état
  // du plan est gardé avec : si la fenêtre a changé de taille entre-temps, la page suit la même règle que celle qu'on
  // regardait.
  const cameras = new Map<string, CadrageGarde>();
  /**
   * La page montrée a été cadrée sur la vraie taille du plan : par « Tout voir » fait sur une taille lue à l'écran (à la
   * première mesure de l'observateur, ou plus tôt), ou en reprenant son cadrage gardé. Jusque-là, son cadrage est celui
   * par défaut, fait pour une taille supposée (800 × 600) : quittée avant, elle ne le garde pas.
   */
  let cadree = false;
  let pageAffichee = untrack(() => editeur.pageMontree);
  /** L'objet à amener au centre une fois la page changée (un renvoi suivi, une recherche). */
  let aMontrer: string | null = null;
  /** La taille de la fenêtre, en pixels : elle dit si c'est la fenêtre, ou seulement le plan, qui a changé de taille. */
  const tailleDeLaFenetre = (): Taille => ({ largeur: window.innerWidth, hauteur: window.innerHeight });
  /** La taille de la fenêtre quand `largeur` et `hauteur` ont été mesurées. */
  let fenetre = tailleDeLaFenetre();
  const etatDuPlan = (): EtatDuPlan => ({ plan: { largeur, hauteur }, fenetre });

  /** Ce qui recouvre le plan (le volet par-dessus, le tiroir), en pixels depuis son coin. */
  function couvert(): Boite | null {
    const cadre = svg?.getBoundingClientRect();
    const r = recouvrement?.() ?? null;
    return cadre && r ? { x: r.left - cadre.left, y: r.top - cadre.top, largeur: r.width, hauteur: r.height } : null;
  }
  /** La place des consignes et du bandeau de la simulation : leur haut (celui du style hors du cadre flottant), ce que le tiroir leur prend à droite. */
  let placeDesConsignes = $state<{ haut: number | null; droite: number; serree: boolean }>({ haut: null, droite: 0, serree: false });
  /**
   * Pose les consignes et le bandeau sous ce qui est ouvert en haut du cadre flottant (l'en-tête, que `marges` compte déjà
   * pour le cadrage, et ce qui s'est ouvert dessous), au milieu de ce que le tiroir laisse voir du plan : la même mesure que
   * pour le cadrage. En présentation, rien de cela ne flotte, et le bandeau est en bas.
   */
  export function placerLesConsignes(): void {
    const cadre = svg?.getBoundingClientRect();
    if (!cadre || cadre.width <= 0) return;
    const bas = (ouvertEnHaut?.() ?? []).filter((r) => r.height > 0).map((r) => r.bottom - cadre.top + 4);
    const vu = partieVisible({ x: 0, y: 0, largeur: cadre.width, hauteur: cadre.height }, lecture ? null : couvert());
    placeDesConsignes = {
      haut: marges.haut > 0 ? Math.max(marges.haut, ...bas) + 4 : null,
      droite: cadre.width - vu.largeur,
      serree: vu.largeur < 200,
    };
  }
  const styleDesConsignes = $derived(`${placeDesConsignes.haut === null ? "" : `top: ${placeDesConsignes.haut}px; `}--droite: ${placeDesConsignes.droite}px`);
  /** Le bandeau de la simulation ; en présentation, il est en bas, au-dessus de la pilule. */
  let bandeau = $state<HTMLDivElement>();
  /** Ce qui est posé sous l'en-tête, en pixels : le bandeau de la simulation, la phrase de « Décrire ». Rien n'y est cadré. */
  function poseSousLEntete(): number {
    const cadre = svg?.getBoundingClientRect();
    if (!cadre) return 0;
    const bas = [lecture ? undefined : bandeau?.getBoundingClientRect(), phrase?.()].map((r) => (r && r.height > 0 ? r.bottom + 2 - cadre.top - marges.haut : 0));
    return Math.max(0, ...bas);
  }
  /** La partie du plan qu'on voit, où tout le dessin se cadre : entre l'en-tête et la barre, à côté du tiroir. */
  const partieVue = (): Boite => partieCadree({ largeur, hauteur }, couvert(), marges, poseSousLEntete());

  /** Le cadre du dessin de la page (équipements, noms, cadres, textes, points de passage), sans air ; rien si elle est vide. */
  const leDessin = (): Boite | null =>
    schema.equipements.length + schema.groupes.length + schema.annotations.length === 0 ? null : cadreDuSchema(schema, 0);

  // Toute caméra se pose par l'une de ces deux fonctions, qui arrêtent le glissement en cours (36F) : il ramènerait sinon
  // le plan là où il allait.
  /** Ce que le cadrage garde tant que le plan ne bouge que tout seul ; rien de gardé après un cadrage voulu. */
  const VOULU = { entier: false, avant: null };
  let suite: Omit<Cadrage, "camera"> = VOULU;
  /** Un cadrage voulu : un zoom, un glissement, une recherche, un clic sur la mini-carte. */
  function cadrerSur(voulue: Camera): void {
    cancelAnimationFrame(glisse);
    camera = voulue;
    suite = VOULU;
  }
  /** Un cadrage que personne n'a demandé : la fenêtre a changé de taille, ou la sélection passait sous le tiroir. */
  function suivreSeul(cadrage: Cadrage): void {
    cancelAnimationFrame(glisse);
    ({ camera, ...suite } = cadrage);
  }
  const cadrageCourant = (): Cadrage => cadrageSuivi({ camera, ...suite }, partieCadree({ largeur, hauteur }, null, marges), leDessin());

  $effect(() => {
    const ici = editeur.pageMontree;
    if (ici === pageAffichee) return;
    untrack(() => {
      // L'état du plan tel que l'observateur l'a donné : la même mesure au départ et au retour, sans quoi un écart entre
      // deux façons de mesurer ferait glisser le dessin. Une page quittée avant d'avoir été cadrée ne garde rien.
      const garde = cadrageAGarder(cadree, cadrageCourant(), etatDuPlan());
      if (garde) cameras.set(pageAffichee, garde);
      else cameras.delete(pageAffichee);
      cadree = false;
      pageAffichee = ici;
      const cible = aMontrer;
      aMontrer = null;
      geste = null;
      // Le câble en main reste (il se branche sur cette page) ; le menu des ports et l'étiquette choisie étaient sur l'autre.
      menuPorts = null;
      etiquette = null;
      // Une relation ne va pas d'une page à l'autre (elle ne s'y dessinerait pas) : celle commencée est lâchée.
      if (outil === "relation") tirage = null;
      const connue = cameras.get(ici);
      // Une page jamais vue est cadrée entière : ce qu'on y cherche y est déjà ; une page revue, son cadrage d'avant, l'objet ramené au centre.
      if (!connue) toutVoir();
      else {
        // La fenêtre a changé de taille depuis (réduite sur une autre page) : la même règle qu'au redimensionnement, sinon
        // le dessin filerait hors de la vue. Seul le plan a changé (le volet élargi par l'onglet Ports) : le cadrage
        // revient tel quel, le dessin ne glisse pas.
        suivreSeul(cadrageAuRetour(connue, { ...etatDuPlan(), vue: partieVue() }, leDessin()));
        cadree = true;
        if (cible) amenerAuCentre(cible);
      }
    });
  });

  /** Suit un renvoi : la page d'en face, son équipement choisi et amené au centre. Juste après l'avoir tiré, non. */
  function suivreRenvoi(r: Renvoi): void {
    if (renvoiTire) return;
    aMontrer = r.versEquipement;
    editeur.montrerPage(r.page.id);
    editeur.selection = [...r.versEquipements];
    editeur.annonce = r.liens.length > 1 ? `${r.page.nom} : ${r.detail}.` : `${r.page.nom} : ${r.nomEquipement}${r.port ? `, port ${r.port}` : ""}.`;
  }

  type Geste =
    /** Le plan pris à la main ; `dernier` : le pointeur au mouvement précédent. */
    | { genre: "plan"; dernier: Point }
    | { genre: "rectangle"; depart: Point; courant: Point; ajouter: boolean }
    | {
        genre: "deplacement";
        depart: Point;
        origines: Map<string, Point>;
        avant: string;
        bouge: boolean;
        /** Élément d'un ensemble déjà choisi, cliqué de nouveau : relâché sans avoir bougé, il se choisit seul. */
        affiner?: string;
        /** Objet saisi : c'est lui qui s'aligne sur les autres. */
        meneur: string;
      }
    | { genre: "pointe"; annotation: string; bout: "position" | "vers"; avant: string }
    | {
        genre: "coulisse";
        lien: string;
        depart: Point;
        avant: string;
        bouge: boolean;
        /** Ce que le geste fait glisser, décidé au premier mouvement (D53). */
        mode: Coulisse | null;
      }
    | { genre: "connexion"; source: string; courant: Point }
    /** Outil Câble ou Relation : d'un équipement vers un autre, cliqué ou tiré. */
    | { genre: "tirage"; source: string; depart: Point; bouge: boolean }
    /** Outil Zone : le rectangle tiré sur le plan. */
    | { genre: "zone"; depart: Point; courant: Point }
    /** Outil Texte : le texte naît où le bouton est relâché. */
    | { genre: "texte"; point: Point }
    | { genre: "passage"; lien: string; indice: number; avant: string; relation: boolean }
    /**
     * La poignée de courbure d'un câble ou d'une relation courbe (37C) : le milieu du tracé suit le pointeur. `decal` est
     * l'écart de côté du tracé (un câble parallèle), qui ne compte pas dans la courbure.
     */
    | { genre: "courbure"; id: string; relation: boolean; decal: number; avant: string }
    /** Une étiquette saisie : elle suit le pointeur, accrochée à son tracé (ou décalée de son équipement). */
    | { genre: "etiquette"; cible: CibleEtiquette; depart: Point; centre: Point; avant: string; bouge: boolean }
    /** La poignée de rotation d'une étiquette : par crans de 15°, Alt maintenu au degré près. */
    | { genre: "rotation"; cible: CibleEtiquette; centre: Point; avant: string }
    /** La pastille d'un renvoi saisie : un clic mène à l'autre page, un glissement la déplace. */
    | { genre: "renvoi"; cible: Extract<CibleEtiquette, { genre: "renvoi" }>; depart: Point; centre: Point; avant: string; bouge: boolean }
    | {
        genre: "taille";
        groupe: string;
        /** Poignée saisie : un coin ou un côté (D51). */
        poignee: Poignee;
        depart: Point;
        position: Point;
        taille: { largeur: number; hauteur: number };
        avant: string;
        /** Une zone (annotation) plutôt qu'un groupe. */
        annotation?: boolean;
      };
  let geste = $state<Geste | null>(null);

  /**
   * Coulisser un câble (D53) : le palier d'un Z (son segment du milieu) ; un
   * autre segment d'un câble coudé (ses coins deviennent des points de
   * passage) ; un câble droit (un point de passage naît sous le pointeur).
   */
  type Coulisse =
    | { genre: "palier"; axe: "x" | "y"; base: number }
    | { genre: "coins"; coins: Point[]; decales: number[]; axe: "x" | "y" }
    | { genre: "passage"; indice: number }
    /** Un câble courbe sans point de passage (37C) : tiré par son corps, il se courbe comme par sa poignée. */
    | { genre: "courbure"; decal: number };

  /** Poignées d'une zone ou d'un groupe choisi : quatre coins, quatre côtés (D51). */
  type Poignee = "nw" | "n" | "ne" | "e" | "se" | "s" | "sw" | "w";
  const POIGNEES: { poignee: Poignee; u: number; v: number; curseur: string }[] = [
    { poignee: "nw", u: 0, v: 0, curseur: "nwse-resize" },
    { poignee: "n", u: 0.5, v: 0, curseur: "ns-resize" },
    { poignee: "ne", u: 1, v: 0, curseur: "nesw-resize" },
    { poignee: "e", u: 1, v: 0.5, curseur: "ew-resize" },
    { poignee: "se", u: 1, v: 1, curseur: "nwse-resize" },
    { poignee: "s", u: 0.5, v: 1, curseur: "ns-resize" },
    { poignee: "sw", u: 0, v: 1, curseur: "nesw-resize" },
    { poignee: "w", u: 0, v: 0.5, curseur: "ew-resize" },
  ];

  const visibles = $derived.by(() => {
    // Au-delà de quelques centaines d'équipements, seuls ceux du champ sont dessinés.
    const tous = schema.equipements.filter((e) => !caches.has(e.id));
    if (tous.length < 250) return tous;
    const marge = 120 / camera.zoom;
    const x0 = camera.x - marge;
    const y0 = camera.y - marge;
    const x1 = camera.x + largeur / camera.zoom + marge;
    const y1 = camera.y + hauteur / camera.zoom + marge;
    return tous.filter(
      (e) => e.position.x >= x0 && e.position.x <= x1 && e.position.y >= y0 && e.position.y <= y1,
    );
  });

  // Tracés et étiquettes : la même mise en page que les aperçus et les exports (D50).
  const page = $derived(mettreEnPage(dessine, v, caches, editeur.cable?.lien, { survol: true }));
  const affichage = $derived(page.affichage);
  const traces = $derived(page.liens);
  const tracesRelations = $derived(page.relations);
  const etiquettes = $derived([...page.etiquettes.values()].flat());

  // --- Étiquettes placées et tournées à la main (rangée 17) ---

  /** L'étiquette choisie : elle seule, ni son câble ni son équipement. */
  let etiquette = $state<CibleEtiquette | null>(null);
  $effect(() => {
    if (editeur.selection.length > 0) etiquette = null;
  });

  /** L'étiquette d'un câble ou d'une relation, telle que le dessin la nomme. */
  function cibleDe(e: Etiquette): CibleEtiquette | null {
    if (!e.id || !e.cle) return null;
    if (schema.liens.some((l) => l.id === e.id)) return { genre: "lien", id: e.id, cle: e.cle };
    return e.cle === "nom" ? { genre: "relation", id: e.id, cle: "nom" } : null;
  }

  /**
   * Où est une étiquette : son centre, son cadre droit (avant rotation), son angle ; son point d'accroche si
   * elle a été déplacée à la main ; le tracé qui la porte.
   */
  type Geometrie = {
    cx: number;
    cy: number;
    l: number;
    h: number;
    angle: number;
    ancre: Point | null;
    trace: Point[] | null;
    texte: string;
  };
  function geometrieDe(cible: CibleEtiquette): Geometrie | null {
    if (cible.genre === "renvoi") {
      const r = renvoiDe(cible);
      if (!r) return null;
      return { cx: r.centre.x, cy: r.centre.y, l: r.largeur, h: r.hauteur, angle: 0, ancre: null, trace: null, texte: r.texte };
    }
    if (cible.genre === "equipement") {
      const e = parId.get(cible.id);
      if (!e || caches.has(e.id)) return null;
      const bloc = blocDuNom(e, affichage.adresses);
      const place = e.pose?.place;
      return {
        cx: bloc.cx + (place?.x ?? 0),
        cy: bloc.cy + (place?.y ?? 0),
        l: bloc.x1 - bloc.x0,
        h: bloc.y1 - bloc.y0,
        angle: e.pose?.angle ?? 0,
        ancre: place ? { x: e.position.x, y: boiteDe(e, 0).y1 } : null,
        trace: null,
        texte: e.nom,
      };
    }
    const e = etiquettes.find((x) => x.id === cible.id && x.cle === cible.cle);
    if (!e) return null;
    const c = cadreEtiquette(e, 0);
    const trace =
      cible.genre === "lien"
        ? traces.find((t) => t.lien.id === cible.id)?.trace
        : tracesRelations.find((t) => t.relation.id === cible.id)?.trace;
    return {
      cx: e.x,
      cy: e.y,
      l: c.x1 - c.x0,
      h: c.y1 - c.y0,
      angle: e.angle ?? 0,
      ancre: e.ancre ?? null,
      trace: trace ?? null,
      texte: e.titre ?? e.texte,
    };
  }
  const etiquetteChoisie = $derived(etiquette ? geometrieDe(etiquette) : null);
  /** Les étiquettes se prennent avec l'outil Choisir, quand rien d'autre n'est en main. */
  const etiquettesPrenables = $derived(outil === "choisir" && !editeur.cable && pose === null && !plan && !editeur.fige);

  function choisirEtiquette(cible: CibleEtiquette) {
    editeur.selection = [];
    bulleAuClavier = false;
    etiquette = cible;
  }

  /** La place d'une étiquette dont le centre irait en `centre` : sur son tracé, ou par rapport à son équipement. */
  function placeVers(cible: CibleEtiquette, centre: Point): { t?: number; x: number; y: number } | null {
    if (cible.genre === "renvoi") {
      const r = renvoiDe(cible);
      return r ? { x: Math.round(centre.x - r.base.x), y: Math.round(centre.y - r.base.y) } : null;
    }
    if (cible.genre === "equipement") {
      const e = parId.get(cible.id);
      if (!e) return null;
      const bloc = blocDuNom(e, affichage.adresses);
      return { x: Math.round(centre.x - bloc.cx), y: Math.round(centre.y - bloc.cy) };
    }
    const trace = geometrieDe(cible)?.trace;
    return trace ? placeSurLeTrace(trace, centre) : null;
  }

  function appuiSurEtiquette(evenement: PointerEvent, cible: CibleEtiquette) {
    if (evenement.button !== 0 || !etiquettesPrenables) return;
    const vue = geometrieDe(cible);
    if (!vue) return;
    evenement.stopPropagation();
    svg?.focus();
    capturer(evenement);
    choisirEtiquette(cible);
    geste = {
      genre: "etiquette",
      cible,
      depart: dansLePlan(evenement),
      centre: { x: vue.cx, y: vue.cy },
      avant: editeur.commencerGeste(),
      bouge: false,
    };
  }

  /**
   * Le nom d'un équipement : un premier clic choisit l'équipement (et le tirer le déplace, comme avant) ; une
   * fois l'équipement choisi seul, le nom se prend à son tour, comme une étiquette.
   */
  function appuiSurBloc(evenement: PointerEvent, e: Equipement) {
    const cible: CibleEtiquette = { genre: "equipement", id: e.id };
    const seul = editeur.selection.length === 1 && editeur.selection[0] === e.id;
    if (seul || memeCible(etiquette, cible)) appuiSurEtiquette(evenement, cible);
  }

  // --- Renvois vers une autre page (30A) : la pastille se déplace comme une étiquette ---

  /**
   * Le nom d'un équipement, pris dans le schéma entier : un câble commencé sur une page peut finir sur une autre.
   * `page` : suivi du nom de sa page, quand ce n'est pas celle montrée.
   */
  function nomDeLEquipement(id: string, page = false): string {
    const e = equipementDe(editeur.schema, id);
    if (!e) return "?";
    const sienne = editeur.pageDe(id);
    return page && sienne !== undefined && sienne !== editeur.pageMontree ? `${e.nom} (${nomDeLaPage(editeur.schema, sienne)})` : e.nom;
  }

  /** Le renvoi de la page montrée qui porte cette pastille. */
  const renvoiDe = (cible: { id: string; cle: string }): Renvoi | undefined =>
    editeur.renvois.find((r) => r.lien.id === cible.id && r.cle === cible.cle);
  const cibleDuRenvoi = (r: Renvoi): Extract<CibleEtiquette, { genre: "renvoi" }> => ({ genre: "renvoi", id: r.lien.id, cle: r.cle });
  /** Un glissement de la pastille vient de finir : le clic qui le suit ne mène pas à l'autre page. */
  let renvoiTire = false;

  /** L'appui sur une pastille : relâchée sans bouger, elle mène à l'autre page (au clic) ; tirée, elle se déplace. */
  function appuiSurRenvoi(evenement: PointerEvent, r: Renvoi) {
    evenement.stopPropagation();
    if (evenement.button !== 0 || !etiquettesPrenables) return;
    capturer(evenement);
    geste = {
      genre: "renvoi",
      cible: cibleDuRenvoi(r),
      depart: dansLePlan(evenement),
      centre: { ...r.centre },
      avant: editeur.commencerGeste(),
      bouge: false,
    };
  }

  /** Au clavier : Entrée y mène ; une flèche choisit la pastille, puis les flèches la déplacent comme une étiquette. */
  function toucheSurRenvoi(evenement: KeyboardEvent, r: Renvoi) {
    if (evenement.target !== evenement.currentTarget) return;
    if (evenement.key === "Enter" || evenement.key === " ") {
      evenement.preventDefault();
      evenement.stopPropagation();
      suivreRenvoi(r);
    } else if (evenement.key.startsWith("Arrow") && etiquettesPrenables && !evenement.ctrlKey && !evenement.metaKey && !evenement.altKey) {
      // La pastille est choisie ; la flèche elle-même la déplace aussitôt (le clavier du plan la reçoit ensuite).
      const cible = cibleDuRenvoi(r);
      if (!memeCible(etiquette, cible)) choisirEtiquette(cible);
    }
  }

  function appuiSurRotation(evenement: PointerEvent) {
    if (evenement.button !== 0 || !etiquette || !etiquetteChoisie) return;
    evenement.stopPropagation();
    capturer(evenement);
    geste = {
      genre: "rotation",
      cible: etiquette,
      centre: { x: etiquetteChoisie.cx, y: etiquetteChoisie.cy },
      avant: editeur.commencerGeste(),
    };
  }

  /** Double-clic sur la poignée : l'étiquette à plat, à sa place. */
  function aPlat(evenement: MouseEvent) {
    evenement.stopPropagation();
    const cible = etiquette;
    if (cible) editeur.agir((s) => tourner(s, cible, 0));
  }

  function remettreEtiquette() {
    const cible = etiquette;
    if (!cible) return;
    editeur.agir((s) => remettre(s, cible), "Étiquette remise à sa place.");
    svg?.focus();
  }

  /** Entrée ou Espace sur une étiquette : elle est choisie. */
  function toucheSurEtiquette(evenement: KeyboardEvent, cible: CibleEtiquette) {
    if ((evenement.key !== "Enter" && evenement.key !== " ") || evenement.target !== evenement.currentTarget) return;
    evenement.preventDefault();
    evenement.stopPropagation();
    if (etiquettesPrenables) choisirEtiquette(cible);
  }

  /**
   * Le clavier, une étiquette choisie : les flèches la déplacent (1 px, Maj : 10 px), R la fait pivoter d'un
   * cran (Maj+R : dans l'autre sens), Échap la lâche. Rend vrai si la touche a servi.
   */
  function clavierDeLEtiquette(evenement: KeyboardEvent): boolean {
    const cible = etiquette;
    const vue = etiquetteChoisie;
    if (!cible || !vue || evenement.ctrlKey || evenement.metaKey || evenement.altKey) return false;
    if (evenement.key === "Escape") {
      evenement.preventDefault();
      etiquette = null;
      return true;
    }
    if (evenement.key.startsWith("Arrow")) {
      evenement.preventDefault();
      const pas = evenement.shiftKey ? 10 : 1;
      const dx = evenement.key === "ArrowLeft" ? -pas : evenement.key === "ArrowRight" ? pas : 0;
      const dy = evenement.key === "ArrowUp" ? -pas : evenement.key === "ArrowDown" ? pas : 0;
      const place = placeVers(cible, { x: vue.cx + dx, y: vue.cy + dy });
      if (place) editeur.agir((s) => placer(s, cible, place));
      return true;
    }
    // Un renvoi se déplace, il ne pivote pas.
    if (evenement.key.toLowerCase() === "r" && cible.genre !== "renvoi") {
      evenement.preventDefault();
      editeur.agir((s) => tourner(s, cible, cranSuivant(vue.angle, evenement.shiftKey ? -1 : 1)));
      return true;
    }
    return false;
  }
  /** Équipement survolé : ses câbles ressortent. */
  let survole = $state<string | null>(null);
  /** Câble ou relation survolé : son faisceau et ses deux équipements ressortent (44B). */
  let survolLien = $state<string | null>(null);

  // --- Mise en évidence (rangée 44) : ce que l'on survole, sinon ce que l'on a choisi, ressort ; le reste s'estompe. ---

  /** Rien n'est mis en évidence pendant qu'on tire un câble, qu'on pose un objet ou qu'on fait glisser quelque chose. */
  const evidencePossible = $derived(
    outil === "choisir" && !editeur.cable && pose === null && !plan && !(geste && (!("bouge" in geste) || geste.bouge)),
  );
  /** Le câble dont on lit le branchement : celui survolé, sinon le seul faisceau choisi. */
  const lienDuFoyer = $derived.by(() => {
    if (!evidencePossible || survole) return null;
    const cables = dessine.liens;
    if (survolLien) return cables.some((l) => l.id === survolLien) ? survolLien : null;
    const choisi = cables.filter((l) => editeur.selection.includes(l.id));
    const [premier] = choisi;
    if (!premier || choisi.length !== editeur.selection.length) return null;
    const faisceau = new Set(cablesDuFaisceau(dessine, cables, premier).map((l) => l.id));
    return choisi.every((l) => faisceau.has(l.id)) ? premier.id : null;
  });
  const evidence = $derived.by(() => {
    if (!evidencePossible) return undefined;
    const foyer = survolLien
      ? { liens: [survolLien], equipements: [] }
      : survole
        ? { liens: [], equipements: [survole] }
        : {
            liens: editeur.selection.filter((id) => !parId.has(id)),
            equipements: editeur.selection.filter((id) => parId.has(id)),
          };
    return enEvidence(
      dessine,
      traces.map((t) => t.lien),
      tracesRelations.map((t) => t.relation),
      foyer,
    );
  });
  // La mise en page « Détaillé » ne se calcule qu'au premier survol, puis se garde tant que le schéma ne change pas :
  // passer d'un câble à l'autre ne recalcule rien.
  const pageDetaillee = $derived(
    page.densite === "detaille"
      ? page
      : mettreEnPage({ ...dessine, affichage: { ...dessine.affichage, densite: "detaille" } }, v, caches, editeur.cable?.lien),
  );
  /**
   * Le câble du foyer, quand il est l'un des brins d'un faisceau de câbles parallèles (45D) : lui seul ressort,
   * avec ses deux ports et sa configuration ; les étiquettes du faisceau, qui parlent pour tous, s'estompent.
   */
  const brinDuFoyer = $derived(lienDuFoyer !== null && page.paralleles.has(lienDuFoyer) ? lienDuFoyer : null);
  /** Une étiquette du faisceau portée par le brin du foyer : elle n'est pas la sienne, elle s'estompe avec les autres. */
  const duFaisceau = (e: Etiquette) => brinDuFoyer !== null && e.id === brinDuFoyer && e.cle !== "nom";
  /** Les étiquettes détaillées de ce qui est en évidence, que le repos ne montre pas déjà telles quelles. */
  const etiquettesDeDetail = $derived.by(() => {
    if (!evidence) return [];
    const detail: Etiquette[] = brinDuFoyer ? etiquettesDuBrin(dessine, caches, page, brinDuFoyer) : [];
    if (page.densite === "detaille") return detail;
    for (const id of evidence.liens) {
      const repos = page.etiquettes.get(id) ?? [];
      for (const e of pageDetaillee.etiquettes.get(id) ?? []) {
        // Du brin, « Détaillé » n'ajoute que son nom : ses ports et son VLAN viennent d'être écrits sur lui.
        if (duFaisceau(e)) continue;
        if (!repos.some((x) => x.cle === e.cle && x.texte === e.texte)) detail.push(e);
      }
    }
    return detail;
  });
  /** Les étiquettes du repos qu'une étiquette détaillée remplace le temps du survol (le badge court d'« Épuré »). */
  const remplacees = $derived(
    new Set(etiquettesDeDetail.filter((e) => !duFaisceau(e)).map((e) => `${e.id}|${e.cle}`)),
  );
  $effect(() => {
    const dit = lienDuFoyer ? (branchementDe(dessine, dessine.liens, lienDuFoyer) ?? null) : null;
    untrack(() => (branchement = dit));
  });

  const groupesTries = $derived(
    [...schema.groupes].sort(
      (a, b) => b.taille.largeur * b.taille.hauteur - a.taille.largeur * a.taille.hauteur,
    ),
  );

  /** Jusqu'à quand un changement de taille recadre le plan entier, quoi qu'on en voyait avant. */
  let recadrerJusqua = 0;
  /** Le temps laissé à la fenêtre pour prendre sa nouvelle taille : une seconde ne suffisait pas à une machine chargée. */
  const RECADRER_PENDANT = 3000;

  /**
   * La fenêtre va changer de taille d'elle-même (le plein écran de la présentation, pris ou quitté) : sa nouvelle taille
   * arrive après le recadrage demandé, d'autant plus tard que la machine est chargée. Chaque changement des trois
   * secondes qui suivent recadre donc le plan entier : le plan change déjà de taille quand les barres disparaissent ou
   * reviennent, et le plein écran peut arriver en plusieurs étapes après. Les pages oublient aussi leur cadrage gardé :
   * vues dans l'autre mode, elles garderaient un zoom fait pour une autre taille ; elles se cadrent entières à leur
   * prochaine visite.
   */
  export function toutVoirApresLeRedimensionnement(): void {
    recadrerJusqua = performance.now() + RECADRER_PENDANT;
    cameras.clear();
  }

  onMount(() => {
    if (!svg) return;
    const observateur = new ResizeObserver(([entree]) => {
      if (!entree) return;
      const [avant, trouve] = [etatDuPlan(), cadrageCourant()];
      largeur = entree.contentRect.width;
      hauteur = entree.contentRect.height;
      fenetre = tailleDeLaFenetre();
      if (!cadree && largeur > 0 && hauteur > 0) {
        // La page montrée est cadrée dès que le plan connaît sa vraie taille (avant, elle se cadrerait sur une taille
        // supposée). Déjà cadrée plus tôt sur la taille lue à l'écran, elle ne l'est pas une seconde fois.
        toutVoir();
      } else if (cadree && performance.now() < recadrerJusqua) {
        // La fenêtre prend ou quitte le plein écran de la présentation : le plan se cadre entier à sa nouvelle taille.
        toutVoir();
      } else if (cadree) {
        // La fenêtre a changé de taille : le dessin reste entier s'il l'était, sinon ce qui était au milieu y reste. Seul
        // le plan a changé (le volet ouvert, élargi par l'onglet Ports) : le dessin ne bouge pas.
        const [dessin, vue] = [leDessin(), partieVue()];
        if (!memeTaille(avant.fenetre, fenetre)) suivreSeul(cadrageApresLaFenetre(trouve, avant, { ...etatDuPlan(), vue }, dessin));
        // La sélection reste visible, sans attendre (36F). Le dessin entier la montre déjà : glisser pour les 24 px d'air
        // autour d'elle en sortirait un bout de l'autre côté.
        if (!dessin || !dessinEntier(dessin, camera, vue)) garderVisible(false);
      }
    });
    observateur.observe(svg);
    return () => observateur.disconnect();
  });

  /** Point du plan sous le pointeur. */
  function dansLePlan(evenement: { clientX: number; clientY: number }): Point {
    const cadre = svg?.getBoundingClientRect();
    return {
      x: camera.x + (evenement.clientX - (cadre?.left ?? 0)) / camera.zoom,
      y: camera.y + (evenement.clientY - (cadre?.top ?? 0)) / camera.zoom,
    };
  }

  /** Sur la grille, sauf Alt maintenu (déplacement libre, D54). */
  const aimanter = (n: number) => (grille && !sansAimant ? Math.round(n / PAS) * PAS : Math.round(n));

  /** Centre du champ visible (où poser un nouvel élément). */
  export function centre(): Point {
    return {
      x: aimanter(camera.x + largeur / camera.zoom / 2),
      y: aimanter(camera.y + hauteur / camera.zoom / 2),
    };
  }

  /** Une étiquette est choisie : R la tourne, et ne prend donc pas l'outil « Relation » (53C). */
  export function uneEtiquetteEstChoisie(): boolean {
    return etiquette !== null;
  }

  /** Cadre le schéma entier, seulement si une partie du dessin est sortie de la vue (après « Espacer », 53D). */
  export function voirSiDeborde(): void {
    if (schema.equipements.length === 0 || largeur <= 0 || hauteur <= 0) return;
    const dessin = cadreDuSchema(schema);
    const [droite, bas] = [camera.x + largeur / camera.zoom, camera.y + hauteur / camera.zoom];
    if (dessin.x < camera.x || dessin.y < camera.y || dessin.x + dessin.largeur > droite || dessin.y + dessin.hauteur > bas) toutVoir();
  }

  /** Cadre tout le dessin dans ce qu'on voit du plan. */
  export function toutVoir(): void {
    // La taille du plan telle qu'il est à l'écran : avant sa première mesure, l'observateur n'a donné que la taille
    // supposée (800 × 600), et un « Tout voir » demandé si tôt se cadrait sur elle. Elle devient la taille connue : le
    // signal de l'observateur qui suit, s'il dit la même, ne décale pas une seconde fois un cadrage déjà juste. Sans
    // taille lue (le plan pas encore posé, ou caché), le cadrage est fait pour une taille supposée : la page n'est pas
    // cadrée pour autant, et le sera à la première vraie mesure.
    const cadre = svg?.getBoundingClientRect();
    const reelle = cadre !== undefined && cadre.width > 0 && cadre.height > 0;
    if (reelle) [largeur, hauteur] = [cadre.width, cadre.height];
    cadree = reelle;
    fenetre = tailleDeLaFenetre();
    const dessin = leDessin();
    if (!dessin) {
      cadrerSur({ x: -largeur / 2, y: -hauteur / 2, zoom: 1 });
      return;
    }
    // Un petit dessin ne grossit pas au-delà de 150 %.
    const vue = partieVue();
    cadrerSur(auMilieu(dessin, vue, Math.min(1.5, zoomEntier(dessin, vue))));
    // Entier parce qu'on l'a demandé, même si le plan, tout petit, n'en laisse pas la place entre l'en-tête et la barre.
    suite = { entier: true, avant: null };
  }

  /**
   * Le point du plan sous le pointeur, et sa place dans la fenêtre (54C : « / », S et F posent là) ; rien si le pointeur
   * n'est pas sur le plan.
   */
  export function sousLePointeur(): { plan: Point; fenetre: Point } | null {
    const cadre = svg?.getBoundingClientRect();
    if (!cadre || !survolDuPlan) return null;
    const { clientX: x, clientY: y } = survolDuPlan;
    if (x < cadre.left || x > cadre.right || y < cadre.top || y > cadre.bottom) return null;
    const ici = dansLePlan(survolDuPlan);
    return { plan: { x: aimanter(ici.x), y: aimanter(ici.y) }, fenetre: { x, y } };
  }

  // --- Garder la sélection visible (36F) ---------------------------------------------------------------------------------

  /** Le cadre d'un objet du plan, dans le plan : un équipement et son nom, un câble, une annotation, un cadre. */
  function cadreDeLObjet(id: string): Boite | null {
    const e = parId.get(id);
    if (e) return { x: e.position.x - coteDe(e) / 2 - 24, y: e.position.y - coteDe(e) / 2, largeur: coteDe(e) + 48, hauteur: coteDe(e) + 36 };
    const trace = traces.find((t) => t.lien.id === id)?.trace ?? tracesRelations.find((t) => t.relation.id === id)?.trace;
    // Un câble : son milieu, là où sont son nom et ses VLAN ; un long câble ne tiendrait pas entier sous un tiroir.
    if (trace && trace.length > 0) {
      const m = milieu(trace);
      return { x: m.x - 80, y: m.y - 24, largeur: 160, hauteur: 48 };
    }
    const note = schema.annotations.find((n) => n.id === id);
    if (note) return cadreAnnotation(note);
    const g = schema.groupes.find((x) => x.id === id);
    return g ? { x: g.position.x, y: g.position.y, largeur: g.taille.largeur, hauteur: g.taille.hauteur } : null;
  }

  const aura = $derived(halo && halo.length > 0 ? new Set(halo) : null);

  /** Où se pose le repère d'un objet : en haut à gauche d'un équipement, au tiers d'un câble depuis son premier bout. */
  function placeDuRepere(id: string): Point | null {
    const e = parId.get(id);
    if (e) return { x: e.position.x - coteDe(e) / 2 - 6, y: e.position.y - coteDe(e) / 2 - 2 };
    const trace = traces.find((t) => t.lien.id === id)?.trace;
    if (!trace || trace.length < 2) return null;
    const longueurs = trace.slice(1).map((p, i) => Math.hypot(p.x - (trace[i] as Point).x, p.y - (trace[i] as Point).y));
    let reste = longueurs.reduce((a, b) => a + b, 0) / 3;
    for (let i = 0; i < longueurs.length; i++) {
      const l = longueurs[i] as number;
      const [a, b] = [trace[i] as Point, trace[i + 1] as Point];
      if (reste <= l || i === longueurs.length - 1) {
        const t = l === 0 ? 0 : Math.min(1, reste / l);
        return { x: a.x + (b.x - a.x) * t - 16, y: a.y + (b.y - a.y) * t };
      }
      reste -= l;
    }
    return null;
  }

  /** Une demande arrivée pendant un glissement : elle attend le relâchement. */
  let recadrageEnAttente = false;
  let glisse = 0;

  /**
   * Si la sélection (et 24 px autour) n'est plus dans la partie visible du plan, il glisse du plus court pour l'y ramener :
   * en 200 ms, ou tout de suite (`anime` faux, animations réduites). Jamais de zoom ; rien pendant un glissement.
   */
  export function garderVisible(anime = true): void {
    if (geste) {
      recadrageEnAttente = true;
      return;
    }
    const cadre = svg?.getBoundingClientRect();
    const choix = englobante(editeur.selection.map(cadreDeLObjet).filter((b): b is Boite => b !== null));
    if (!cadre || !choix || largeur <= 0 || hauteur <= 0) return;
    const couvert = recouvrement?.() ?? null;
    const visible = partieVisible(
      { x: cadre.left, y: cadre.top, largeur: cadre.width, hauteur: cadre.height },
      couvert ? { x: couvert.left, y: couvert.top, largeur: couvert.width, hauteur: couvert.height } : null,
    );
    const z = camera.zoom;
    const ecran = { x: (choix.x - camera.x) * z, y: (choix.y - camera.y) * z, largeur: choix.largeur * z, hauteur: choix.hauteur * z };
    const d = glissement(ecran, visible);
    if (d.x === 0 && d.y === 0) return;
    const depart = { x: camera.x, y: camera.y };
    const arrivee = { x: camera.x + d.x / z, y: camera.y + d.y / z };
    // Le plan glisse tout seul : s'il montrait tout le dessin, c'est encore ce qu'on a choisi.
    suivreSeul(cadrageCourant());
    const reduit = typeof matchMedia === "function" && matchMedia("(prefers-reduced-motion: reduce)").matches;
    if (!anime || reduit) {
      camera = { ...camera, ...arrivee };
      return;
    }
    const debut = performance.now();
    const pas = (maintenant: number) => {
      // Un geste commencé entre-temps (le plan pris à la main) l'emporte.
      if (geste) return;
      const t = adoucir((maintenant - debut) / DUREE_GLISSEMENT);
      camera = { ...camera, x: depart.x + (arrivee.x - depart.x) * t, y: depart.y + (arrivee.y - depart.y) * t };
      if (t < 1) glisse = requestAnimationFrame(pas);
    };
    glisse = requestAnimationFrame(pas);
  }

  /** Rend la main au plan (clavier). */
  export function focus(): void {
    svg?.focus();
  }

  /** Amène un objet (équipement, câble, annotation) au centre du champ ; sur une autre page, montre d'abord sa page. */
  export function montrer(id: string): void {
    const sienne = editeur.pageDe(id);
    if (sienne !== undefined && sienne !== editeur.pageMontree) {
      const choisis = editeur.selection;
      aMontrer = id;
      editeur.montrerPage(sienne);
      editeur.selection = choisis;
      return;
    }
    amenerAuCentre(id);
  }

  /**
   * Cadre plusieurs objets à la fois (50C) : les deux bouts d'un flux qui ne peut pas passer. Le zoom ne dépasse pas la
   * taille réelle ; ce qui est sur une autre page que le premier reste hors champ.
   */
  export function cadrer(ids: string[]): void {
    const premier = ids[0];
    if (!premier) return;
    const sienne = editeur.pageDe(premier);
    if (sienne !== undefined && sienne !== editeur.pageMontree) {
      montrer(premier);
      return;
    }
    const cadres = ids.map(cadreDeLObjet).filter((c): c is Boite => c !== null);
    if (cadres.length === 0) return;
    const [x, y] = [Math.min(...cadres.map((c) => c.x)), Math.min(...cadres.map((c) => c.y))];
    const [w, h] = [Math.max(...cadres.map((c) => c.x + c.largeur)) - x, Math.max(...cadres.map((c) => c.y + c.hauteur)) - y];
    // Dans ce que le volet ou le tiroir laisse voir du plan : ce qu'on cadre ne tombe pas dessous.
    const cadre = svg?.getBoundingClientRect();
    const couvert = recouvrement?.() ?? null;
    const vu = cadre
      ? partieVisible(
          { x: cadre.left, y: cadre.top, largeur: cadre.width, hauteur: cadre.height },
          couvert ? { x: couvert.left, y: couvert.top, largeur: couvert.width, hauteur: couvert.height } : null,
        )
      : null;
    const [lv, hv] = vu && vu.largeur > 0 && vu.hauteur > 0 ? [vu.largeur, vu.hauteur] : [largeur, hauteur];
    const zoom = Math.max(0.15, Math.min(1, (lv / w) * 0.7, (hv / h) * 0.7));
    cadrerSur({ x: x - (lv / zoom - w) / 2, y: y - (hv / zoom - h) / 2, zoom });
  }

  function amenerAuCentre(id: string): void {
    const trace = traces.find((t) => t.lien.id === id)?.trace;
    const note = schema.annotations.find((n) => n.id === id);
    const cadre = note ? cadreAnnotation(note) : null;
    const p =
      parId.get(id)?.position ??
      (trace
        ? milieu(trace)
        : cadre
          ? { x: cadre.x + cadre.largeur / 2, y: cadre.y + cadre.hauteur / 2 }
          : null);
    if (!p) return;
    cadrerSur({ ...camera, x: p.x - largeur / camera.zoom / 2, y: p.y - hauteur / camera.zoom / 2 });
  }

  export function zoomer(facteur: number, autour?: Point): void {
    const nouveau = Math.max(0.1, Math.min(3, camera.zoom * facteur));
    const pivot = autour ?? {
      x: camera.x + largeur / camera.zoom / 2,
      y: camera.y + hauteur / camera.zoom / 2,
    };
    cadrerSur({
      zoom: nouveau,
      x: pivot.x - ((pivot.x - camera.x) * camera.zoom) / nouveau,
      y: pivot.y - ((pivot.y - camera.y) * camera.zoom) / nouveau,
    });
  }

  /** Taille réelle (100 %), autour du centre du champ. */
  export function tailleReelle(): void {
    zoomer(1 / camera.zoom);
  }

  /** Fait glisser le champ de `dx`, `dy` pixels d'écran. */
  export function deplacer(dx: number, dy: number): void {
    // Le moteur rejoue parfois un mouvement sur place : ce n'est pas un glissement.
    if (dx === 0 && dy === 0) return;
    cadrerSur({ ...camera, x: camera.x + dx / camera.zoom, y: camera.y + dy / camera.zoom });
  }

  /**
   * Molette et pavé tactile, comme dans les logiciels de dessin : défiler
   * (deux doigts, molette, Maj+molette à l'horizontale) fait glisser le plan ;
   * pincer ou Ctrl+molette zoome autour du pointeur, d'autant plus que le geste
   * est ample (un pincement suit les doigts, un cran de molette vaut 25 %).
   */
  function molette(evenement: WheelEvent) {
    evenement.preventDefault();
    const echelle = evenement.deltaMode === 1 ? 16 : evenement.deltaMode === 2 ? hauteur : 1;
    const dx = evenement.deltaX * echelle;
    const dy = evenement.deltaY * echelle;
    if (evenement.ctrlKey || evenement.metaKey) {
      zoomer(Math.min(1.25, Math.max(0.8, Math.exp(-dy / 100))), dansLePlan(evenement));
    } else if (evenement.shiftKey && dx === 0) {
      deplacer(dy, 0);
    } else {
      deplacer(dx, dy);
    }
  }

  /** Clavier du plan, quand rien n'est choisi : flèches pour le parcourir, + − 0 1 pour le zoom, H pour la main. */
  function clavierDuPlan(evenement: KeyboardEvent) {
    if (evenement.defaultPrevented || evenement.ctrlKey || evenement.metaKey || evenement.altKey) return;
    const seul = editeur.selection.length === 1 ? editeur.selection[0] : undefined;
    if (evenement.key === "F2" && seul && schema.equipements.some((e) => e.id === seul)) {
      evenement.preventDefault();
      renommerSurLePlan(seul);
      return;
    }
    const pas = evenement.shiftKey ? 400 : 80;
    if (evenement.key.startsWith("Arrow") && editeur.selection.length === 0) {
      evenement.preventDefault();
      deplacer(
        evenement.key === "ArrowLeft" ? -pas : evenement.key === "ArrowRight" ? pas : 0,
        evenement.key === "ArrowUp" ? -pas : evenement.key === "ArrowDown" ? pas : 0,
      );
    } else if (evenement.key === "+" || evenement.key === "=") {
      evenement.preventDefault();
      zoomer(1.25);
    } else if (evenement.key === "-") {
      evenement.preventDefault();
      zoomer(0.8);
    } else if (evenement.key === "0") {
      evenement.preventDefault();
      toutVoir();
    } else if (evenement.key === "1") {
      evenement.preventDefault();
      tailleReelle();
    } else if (evenement.key.toLowerCase() === "h") {
      evenement.preventDefault();
      main = !main;
    }
  }

  // Défilement automatique : un objet (ou un fil, un rectangle de sélection)
  // amené près du bord du plan le fait glisser, sans lâcher.
  const BORD = 40;
  let dernierPointeur: { clientX: number; clientY: number } | null = null;
  /** Où est le pointeur, geste ou non (54C). */
  let survolDuPlan: { clientX: number; clientY: number } | null = null;
  /**
   * Alt maintenu (D54), comme dans les logiciels de dessin : tout ce qui se
   * déplace, se redimensionne ou coulisse (équipements, zones, annotations,
   * points de passage, paliers, bouts de flèche) va au pixel près, sans grille
   * ni aimantation. Réglé à chaque mouvement du pointeur et à chaque appui
   * ou relâchement de la touche.
   */
  let sansAimant = false;
  /** Guides d'alignement affichés pendant un déplacement. */
  let guides = $state<{ x: number | null; y: number | null } | null>(null);
  let defilement = 0;

  function vitesseAuBord(): Point {
    const cadre = svg?.getBoundingClientRect();
    if (!cadre || !dernierPointeur) return { x: 0, y: 0 };
    const axe = (p: number, debut: number, fin: number) =>
      Math.max(
        -BORD,
        Math.min(BORD, p < debut + BORD ? p - debut - BORD : p > fin - BORD ? p - fin + BORD : 0),
      );
    return {
      x: axe(dernierPointeur.clientX, cadre.left, cadre.right),
      y: axe(dernierPointeur.clientY, cadre.top, cadre.bottom),
    };
  }

  function avancerAuBord() {
    defilement = 0;
    if (!geste || geste.genre === "plan" || !dernierPointeur) return;
    const vitesse = vitesseAuBord();
    if (vitesse.x === 0 && vitesse.y === 0) return;
    deplacer(vitesse.x * 0.3, vitesse.y * 0.3);
    suivre(dernierPointeur);
    defilement = requestAnimationFrame(avancerAuBord);
  }

  function arreterDefilement() {
    if (defilement) cancelAnimationFrame(defilement);
    defilement = 0;
    dernierPointeur = null;
  }

  function capturer(evenement: PointerEvent) {
    (evenement.currentTarget as Element).setPointerCapture?.(evenement.pointerId);
  }

  function appuiSurLePlan(evenement: PointerEvent) {
    if (evenement.button === 2) return;
    svg?.focus();
    capturer(evenement);
    menuPorts = null;
    bulleAuClavier = false;
    if (evenement.button === 0 && !plan) {
      const ici = dansLePlan(evenement);
      // Tuile du plateau en attente : elle se pose ici.
      if (pose) {
        sansAimant = evenement.altKey;
        ondeposer(pose, { x: aimanter(ici.x), y: aimanter(ici.y) });
        sansAimant = false;
        pose = null;
        return;
      }
      if (outil === "texte") {
        geste = { genre: "texte", point: ici };
        return;
      }
      if (outil === "zone") {
        geste = { genre: "zone", depart: ici, courant: ici };
        return;
      }
    }
    // Câble commencé au premier clic : le second, tout près d'un équipement (sur son nom, à côté de son
    // icône), le lui tire ; pas besoin de viser l'illustration au pixel près.
    if (evenement.button === 0 && !plan && tirage && vise()) {
      const cible = equipementSous(dansLePlan(evenement), tirage.depart);
      if (cible) {
        viser(cible.id);
        return;
      }
    }
    // Câble en main, ou outil qui vise un objet : le plan se fait glisser, on ne sélectionne pas.
    if (evenement.button === 1 || plan || lecture || editeur.cable || outil !== "choisir") {
      // Un clic dans le vide lâche le câble commencé.
      tirage = null;
      geste = {
        genre: "plan",
        dernier: { x: evenement.clientX, y: evenement.clientY },
      };
      return;
    }
    // Alt+clic (37C) : l'image de fond de la page, que les clics traversent d'ordinaire, se choisit.
    const fond = evenement.altKey ? schema.annotations.find(estFond) : undefined;
    if (fond) {
      editeur.selection = [fond.id];
      etiquette = null;
      return;
    }
    const point = dansLePlan(evenement);
    const zone = zoneSous(point);
    if (zone && editeur.estChoisi(zone) && !evenement.shiftKey && !evenement.ctrlKey && !editeur.fige) {
      geste = {
        genre: "deplacement",
        depart: point,
        origines: origines(),
        avant: editeur.commencerGeste(),
        bouge: false,
        meneur: zone,
      };
      return;
    }
    if (!evenement.shiftKey && !evenement.ctrlKey) {
      editeur.selection = [];
      etiquette = null;
    }
    geste = {
      genre: "rectangle",
      depart: point,
      courant: point,
      ajouter: evenement.shiftKey || evenement.ctrlKey,
    };
  }

  /**
   * La zone (ou le groupe) sous un point du plan, sans équipement ni câble
   * dessus : la plus petite qui le contient (D51).
   */
  function zoneSous(point: Point): string | null {
    let trouvee: string | null = null;
    let plusPetite = Number.POSITIVE_INFINITY;
    const essayer = (id: string, x: number, y: number, l: number, h: number, ellipse: boolean) => {
      const [u, v] = [(point.x - x) / l - 0.5, (point.y - y) / h - 0.5];
      const dedans = ellipse ? u * u + v * v <= 0.25 : Math.abs(u) <= 0.5 && Math.abs(v) <= 0.5;
      if (dedans && l * h < plusPetite) {
        plusPetite = l * h;
        trouvee = id;
      }
    };
    for (const n of zones)
      essayer(n.id, n.position.x, n.position.y, n.largeur ?? 240, n.hauteur ?? 160, n.forme === "ellipse");
    for (const g of schema.groupes)
      if (!g.verrou) essayer(g.id, g.position.x, g.position.y, g.taille.largeur, g.taille.hauteur, false);
    return trouvee;
  }

  /** Ce qui bouge avec la sélection : équipements non verrouillés, groupes (et leurs membres), annotations. */
  function origines(): Map<string, Point> {
    const choisis = new Set(editeur.selection);
    const resultat = new Map<string, Point>();
    for (const g of schema.groupes) {
      if (!choisis.has(g.id) || g.verrou) continue;
      resultat.set(g.id, { ...g.position });
      for (const m of g.membres) choisis.add(m);
    }
    for (const e of schema.equipements)
      if (choisis.has(e.id) && !e.verrou) resultat.set(e.id, { ...e.position });
    for (const n of schema.annotations) {
      // Un fond verrouillé ne bouge pas, même choisi (53E).
      if (!choisis.has(n.id) || estVerrouillee(n)) continue;
      resultat.set(n.id, { ...n.position });
      if (n.vers) resultat.set(`${n.id}>vers`, { ...n.vers });
    }
    for (const l of schema.liens) {
      if (!resultat.has(l.a.equipement) || !resultat.has(l.b.equipement)) continue;
      l.points.forEach((p, i) => {
        resultat.set(`${l.id}#${i}`, { ...p });
      });
      if (l.palier) resultat.set(`${l.id}>palier`, { x: l.palier.position, y: l.palier.position });
    }
    return resultat;
  }

  /** Une tuile attend d'être posée, ou l'outil dessine sur le plan : l'appui va au plan, même sur un objet. */
  const versLePlan = () => pose !== null || outil === "texte" || outil === "zone";
  /** L'outil vise un équipement : Câble (mode simplifié) ou Relation. */
  const vise = () => outil === "cable" || outil === "relation";

  function appuiSurObjet(evenement: PointerEvent, id: string) {
    if (evenement.button !== 0 || plan || versLePlan()) return;
    bulleAuClavier = false;
    if (onpanne) {
      // En simulation de panne (52D), le plan ne se modifie pas : un clic désigne ce qui tombe.
      if (!parId.has(id)) return;
      evenement.stopPropagation();
      onpanne(id, evenement.shiftKey);
      return;
    }
    if (outil === "effacer") {
      evenement.stopPropagation();
      gommer(id);
      return;
    }
    if (vise()) {
      if (!parId.has(id)) return;
      evenement.stopPropagation();
      svg?.focus();
      capturer(evenement);
      viser(id, dansLePlan(evenement));
      return;
    }
    if (editeur.cable) {
      // Câble en main : un équipement cliqué ouvre le menu de ses ports.
      if (!parId.has(id)) return;
      evenement.stopPropagation();
      ouvrirPorts(id, evenement);
      return;
    }
    evenement.stopPropagation();
    svg?.focus();
    capturer(evenement);
    if (evenement.shiftKey || evenement.ctrlKey) {
      editeur.choisir(id, true);
      return;
    }
    const dejaChoisi = editeur.estChoisi(id);
    if (!dejaChoisi) editeur.choisir(id);
    // Un exercice de dépannage (34B) se regarde : rien ne s'y déplace.
    if (editeur.fige) return;
    geste = {
      genre: "deplacement",
      depart: dansLePlan(evenement),
      origines: origines(),
      avant: editeur.commencerGeste(),
      bouge: false,
      affiner: dejaChoisi && editeur.selection.length > 1 && editeur.estGroupe(id) ? id : undefined,
      meneur: id,
    };
  }

  function appuiSurPoignee(evenement: PointerEvent, equipement: Equipement) {
    if (evenement.button !== 0 || plan || editeur.cable || outil !== "choisir" || pose || editeur.fige) return;
    evenement.stopPropagation();
    capturer(evenement);
    geste = { genre: "connexion", source: equipement.id, courant: dansLePlan(evenement) };
  }

  function appuiSurLien(evenement: PointerEvent, id: string) {
    if (evenement.button !== 0 || plan || editeur.cable || versLePlan() || vise()) return;
    evenement.stopPropagation();
    bulleAuClavier = false;
    if (onpanne) {
      onpanne(id, evenement.shiftKey);
      return;
    }
    if (outil === "effacer") {
      gommer(id);
      return;
    }
    svg?.focus();
    const ajouter = evenement.shiftKey || evenement.ctrlKey;
    // Un câble se choisit seul ; Ctrl+clic (ou Maj+clic) en ajoute un autre, pour les régler ensemble.
    editeur.choisir(id, ajouter);
    // Un câble saisi puis tiré coulisse (D53), dans les deux modes ; pas dans un exercice de dépannage.
    if (ajouter || editeur.fige || !schema.liens.some((l) => l.id === id)) return;
    capturer(evenement);
    geste = {
      genre: "coulisse",
      lien: id,
      depart: dansLePlan(evenement),
      avant: editeur.commencerGeste(),
      bouge: false,
      mode: null,
    };
  }

  /** Indice du segment d'un tracé le plus proche d'un point. */
  function segmentProche(trace: Point[], p: Point): number {
    let meilleur = 0;
    let distance = Number.POSITIVE_INFINITY;
    for (let i = 0; i < trace.length - 1; i++) {
      const a = trace[i] as Point;
      const b = trace[i + 1] as Point;
      const l2 = (b.x - a.x) ** 2 + (b.y - a.y) ** 2 || 1;
      const t = Math.max(0, Math.min(1, ((p.x - a.x) * (b.x - a.x) + (p.y - a.y) * (b.y - a.y)) / l2));
      const d = Math.hypot(a.x + (b.x - a.x) * t - p.x, a.y + (b.y - a.y) * t - p.y);
      if (d < distance) {
        distance = d;
        meilleur = i;
      }
    }
    return meilleur;
  }

  /** Ce que fait glisser un câble saisi en `point` (voir `Coulisse`). */
  function modeDeCoulisse(lien: Lien, point: Point): Coulisse | null {
    const t = traces.find((x) => x.lien.id === lien.id);
    const a = parId.get(lien.a.equipement);
    const b = parId.get(lien.b.equipement);
    if (!t || !a || !b) return null;
    if (t.courbe && lien.points.length === 0) {
      const bouts = boutsCourbes(lien.id, false);
      if (!bouts) return null;
      // L'écart entre le point saisi et la courbe ne compte pas : la courbe ne saute pas sous le pointeur.
      return { genre: "courbure", decal: courbureVers(bouts.de, bouts.vers, point) - bouts.courbure };
    }
    // Les segments de sa route : l'éventail d'un faisceau large (46A) ajoute des points à ses bouts, pas des coins.
    const trace = t.ossature ?? t.trace;
    const k = segmentProche(trace, point);
    const debut = trace[k] as Point;
    const fin = trace[k + 1] as Point;
    // Le segment du milieu d'un Z : son palier, qui reste en place quand les équipements bougent.
    if (t.route?.forme.startsWith("z") && trace.length === 4 && k === 1) {
      const axe = t.route.forme === "z-vertical" ? "y" : "x";
      const base =
        t.route.palier ?? Math.round((a.position[axe] + b.position[axe]) / 2) + (t.route.milieu ?? 0);
      return { genre: "palier", axe, base };
    }
    // Un autre segment d'un câble coudé : ses coins deviennent des points de passage.
    const vertical = Math.abs(debut.x - fin.x) < 0.5;
    if (t.coude && (vertical || Math.abs(debut.y - fin.y) < 0.5)) {
      const coins = (trace.length === 2 ? trace : trace.slice(1, -1)).map((p) => ({
        x: Math.round(p.x),
        y: Math.round(p.y),
      }));
      const decales = trace.length === 2 ? [0, 1] : [k - 1, k].filter((i) => i >= 0 && i < coins.length);
      return { genre: "coins", coins, decales, axe: vertical ? "x" : "y" };
    }
    // Un câble droit : un point de passage là où on l'a saisi, dans le segment le plus proche.
    const centres = [a.position, ...lien.points, b.position];
    const indice = segmentProche(centres, point);
    lien.points.splice(indice, 0, { x: aimanter(point.x), y: aimanter(point.y) });
    return { genre: "passage", indice };
  }

  /** Les deux bouts d'un câble ou d'une relation, et sa courbure actuelle. */
  function boutsCourbes(id: string, relation: boolean): { de: Point; vers: Point; courbure: number } | null {
    const objet = relation ? schema.relations.find((r) => r.id === id) : schema.liens.find((l) => l.id === id);
    if (!objet) return null;
    const de = parId.get(relation ? (objet as { de: string }).de : (objet as Lien).a.equipement);
    const vers = parId.get(relation ? (objet as { vers: string }).vers : (objet as Lien).b.equipement);
    if (!de || !vers) return null;
    return { de: de.position, vers: vers.position, courbure: objet.courbure ?? courbureParDefaut(de.position, vers.position) };
  }

  /** La poignée de courbure saisie (37C) : elle suit le pointeur, et la courbe avec elle. */
  function appuiSurCourbure(evenement: PointerEvent, id: string, relation: boolean, trace: Point[]) {
    if (evenement.button !== 0 || plan || versLePlan() || editeur.fige) return;
    const bouts = boutsCourbes(id, relation);
    if (!bouts) return;
    evenement.stopPropagation();
    capturer(evenement);
    const decal = courbureVers(bouts.de, bouts.vers, poigneeDeCourbure(trace)) - bouts.courbure;
    geste = { genre: "courbure", id, relation, decal, avant: editeur.commencerGeste() };
  }

  function appuiSurPassage(evenement: PointerEvent, lien: string, indice: number, relation: boolean) {
    if (evenement.button !== 0 || plan || versLePlan() || editeur.fige) return;
    evenement.stopPropagation();
    capturer(evenement);
    geste = { genre: "passage", lien, indice, avant: editeur.commencerGeste(), relation };
  }

  /** Double-clic sur un tracé : un point de passage de plus ; sur un point : il est retiré. */
  function ajouterPassage(evenement: MouseEvent, id: string, relation: boolean) {
    // Le tracé d'un câble se retouche en mode avancé.
    if (simplifie || outil !== "choisir" || editeur.fige) return;
    evenement.stopPropagation();
    const point = dansLePlan(evenement);
    sansAimant = evenement.altKey;
    editeur.agir((s) => {
      const objet = relation ? s.relations.find((r) => r.id === id) : s.liens.find((l) => l.id === id);
      if (!objet) return;
      const de = parId.get(
        relation ? (objet as { de: string }).de : (objet as { a: { equipement: string } }).a.equipement,
      );
      const vers = parId.get(
        relation ? (objet as { vers: string }).vers : (objet as { b: { equipement: string } }).b.equipement,
      );
      if (!de || !vers) return;
      const trace = [de.position, ...objet.points, vers.position];
      // Le point s'insère dans le segment le plus proche.
      let meilleur = 0;
      let distance = Number.POSITIVE_INFINITY;
      for (let i = 0; i < trace.length - 1; i++) {
        const a = trace[i] as Point;
        const b = trace[i + 1] as Point;
        const d = Math.hypot((a.x + b.x) / 2 - point.x, (a.y + b.y) / 2 - point.y);
        if (d < distance) {
          distance = d;
          meilleur = i;
        }
      }
      objet.points.splice(meilleur, 0, { x: aimanter(point.x), y: aimanter(point.y) });
    });
  }

  function retirerPassage(evenement: MouseEvent, id: string, indice: number, relation: boolean) {
    evenement.stopPropagation();
    editeur.agir((s) => {
      const objet = relation ? s.relations.find((r) => r.id === id) : s.liens.find((l) => l.id === id);
      objet?.points.splice(indice, 1);
    });
  }

  function appuiSurTaille(evenement: PointerEvent, groupe: string, poignee: Poignee, annotation = false) {
    if (evenement.button !== 0 || plan || versLePlan() || editeur.fige) return;
    evenement.stopPropagation();
    capturer(evenement);
    const n = annotation ? schema.annotations.find((x) => x.id === groupe) : undefined;
    const g = annotation ? undefined : schema.groupes.find((x) => x.id === groupe);
    const cadre = n ? cadreAnnotation(n) : undefined;
    const taille = cadre ? { largeur: cadre.largeur, hauteur: cadre.hauteur } : g?.taille;
    const position = n?.position ?? g?.position;
    if (!taille || !position) return;
    geste = {
      genre: "taille",
      groupe,
      poignee,
      depart: dansLePlan(evenement),
      position: { ...position },
      taille: { ...taille },
      avant: editeur.commencerGeste(),
      annotation,
    };
  }

  /** Cadre d'une zone ou d'un groupe tiré par une poignée : le côté opposé ne bouge pas. */
  function cadreTire(
    g: Extract<Geste, { genre: "taille" }>,
    point: Point,
    minimum: { largeur: number; hauteur: number },
  ) {
    const dx = point.x - g.depart.x;
    const dy = point.y - g.depart.y;
    let { x, y } = g.position;
    let { largeur, hauteur } = g.taille;
    if (g.poignee.includes("e"))
      largeur = Math.max(minimum.largeur, aimanter(g.position.x + largeur + dx) - x);
    if (g.poignee.includes("s"))
      hauteur = Math.max(minimum.hauteur, aimanter(g.position.y + hauteur + dy) - y);
    if (g.poignee.includes("w")) {
      const droite = g.position.x + g.taille.largeur;
      x = Math.min(aimanter(g.position.x + dx), droite - minimum.largeur);
      largeur = droite - x;
    }
    if (g.poignee.includes("n")) {
      const bas = g.position.y + g.taille.hauteur;
      y = Math.min(aimanter(g.position.y + dy), bas - minimum.hauteur);
      hauteur = bas - y;
    }
    return { position: { x, y }, taille: { largeur, hauteur } };
  }

  function appuiSurPointe(evenement: PointerEvent, annotation: string, bout: "position" | "vers") {
    if (evenement.button !== 0 || plan || versLePlan() || editeur.fige) return;
    evenement.stopPropagation();
    capturer(evenement);
    geste = { genre: "pointe", annotation, bout, avant: editeur.commencerGeste() };
  }

  function mouvement(evenement: PointerEvent) {
    survolDuPlan = { clientX: evenement.clientX, clientY: evenement.clientY };
    if (editeur.cable) pointeur = dansLePlan(evenement);
    if (tirage) {
      tirage.courant = dansLePlan(evenement);
      // Le pointeur reprend la main sur la cible désignée au clavier, s'il a vraiment bougé : le moteur rejoue un
      // mouvement sur place quand le dessin change sous lui.
      const ici = { x: evenement.clientX, y: evenement.clientY };
      if (cibleAuClavier && pointeurDeLaCible && (ici.x !== pointeurDeLaCible.x || ici.y !== pointeurDeLaCible.y)) cibleAuClavier = null;
      if (cibleAuClavier) pointeurDeLaCible ??= ici;
      dernierPointeurDuTirage = ici;
    }
    if (!geste) return;
    if (geste.genre === "plan") {
      // D'un mouvement au suivant, jamais depuis le départ : la fenêtre a pu recadrer le plan pendant qu'on le tenait.
      deplacer(geste.dernier.x - evenement.clientX, geste.dernier.y - evenement.clientY);
      geste.dernier = { x: evenement.clientX, y: evenement.clientY };
      return;
    }
    dernierPointeur = { clientX: evenement.clientX, clientY: evenement.clientY };
    sansAimant = evenement.altKey;
    suivre(evenement);
    const vitesse = vitesseAuBord();
    if (!defilement && (vitesse.x !== 0 || vitesse.y !== 0))
      defilement = requestAnimationFrame(avancerAuBord);
  }

  /** Le geste en cours suit le pointeur (aussi pendant le défilement automatique). */
  function suivre(pointeur: { clientX: number; clientY: number }) {
    if (!geste || geste.genre === "plan") return;
    const point = dansLePlan(pointeur);
    if (geste.genre === "rectangle" || geste.genre === "zone") geste.courant = point;
    else if (geste.genre === "connexion") geste.courant = point;
    else if (geste.genre === "tirage") {
      if (Math.hypot(point.x - geste.depart.x, point.y - geste.depart.y) > 8 / camera.zoom) geste.bouge = true;
      if (tirage) tirage.courant = point;
    } else if (geste.genre === "texte") geste.point = point;
    else if (geste.genre === "deplacement") {
      const dx = point.x - geste.depart.x;
      const dy = point.y - geste.depart.y;
      if (!geste.bouge && Math.hypot(dx, dy) < 3 / camera.zoom) return;
      geste.bouge = true;
      // L'équipement saisi s'aligne sur le centre d'un autre (à 8 px d'écran
      // près) ; sinon sur la grille. Tout le reste suit du même décalage.
      // Alt maintenu : ni aimantation, ni grille.
      const meneur = parId.has(geste.meneur) ? geste.origines.get(geste.meneur) : undefined;
      let decalage: Point | null = null;
      guides = null;
      if (meneur) {
        const voulu = { x: meneur.x + dx, y: meneur.y + dy };
        const seuil = 8 / camera.zoom;
        let gx: number | null = null;
        let gy: number | null = null;
        if (!sansAimant) {
          for (const e of schema.equipements) {
            if (geste.origines.has(e.id) || caches.has(e.id)) continue;
            if (
              Math.abs(e.position.x - voulu.x) < seuil &&
              (gx === null || Math.abs(e.position.x - voulu.x) < Math.abs(gx - voulu.x))
            )
              gx = e.position.x;
            if (
              Math.abs(e.position.y - voulu.y) < seuil &&
              (gy === null || Math.abs(e.position.y - voulu.y) < Math.abs(gy - voulu.y))
            )
              gy = e.position.y;
          }
        }
        decalage = { x: (gx ?? aimanter(voulu.x)) - meneur.x, y: (gy ?? aimanter(voulu.y)) - meneur.y };
        if (gx !== null || gy !== null) guides = { x: gx, y: gy };
      }
      for (const [id, origine] of geste.origines) {
        // Un texte libre saisi seul va où on le pose, hors de la grille.
        const libre = !decalage && textesLibres.has(id);
        const cible = decalage
          ? { x: origine.x + decalage.x, y: origine.y + decalage.y }
          : libre
            ? { x: Math.round(origine.x + dx), y: Math.round(origine.y + dy) }
            : { x: aimanter(origine.x + dx), y: aimanter(origine.y + dy) };
        if (id.endsWith(">vers")) {
          const n = schema.annotations.find((x) => x.id === id.slice(0, -5));
          if (n) n.vers = cible;
          continue;
        }
        if (id.endsWith(">palier")) {
          const l = schema.liens.find((x) => x.id === id.slice(0, -7));
          if (l?.palier) l.palier = { ...l.palier, position: l.palier.axe === "y" ? cible.y : cible.x };
          continue;
        }
        if (id.includes("#")) {
          const [lienId, indice] = id.split("#");
          const lien = schema.liens.find((l) => l.id === lienId);
          if (lien) lien.points[Number(indice)] = cible;
          continue;
        }
        const objet =
          parId.get(id) ??
          schema.groupes.find((g) => g.id === id) ??
          schema.annotations.find((n) => n.id === id);
        if (objet) objet.position = cible;
      }
    } else if (geste.genre === "coulisse") {
      const g = geste;
      const dx = point.x - g.depart.x;
      const dy = point.y - g.depart.y;
      if (!g.bouge && Math.hypot(dx, dy) < 3 / camera.zoom) return;
      const lien = schema.liens.find((l) => l.id === g.lien);
      if (!lien) return;
      if (!g.bouge) {
        g.bouge = true;
        g.mode = modeDeCoulisse(lien, g.depart);
      }
      const mode = g.mode;
      if (mode?.genre === "palier") {
        lien.palier = { axe: mode.axe, position: aimanter(mode.base + (mode.axe === "y" ? dy : dx)) };
      } else if (mode?.genre === "coins") {
        lien.points = mode.coins.map((c, i) =>
          !mode.decales.includes(i)
            ? c
            : mode.axe === "x"
              ? { x: aimanter(c.x + dx), y: c.y }
              : { x: c.x, y: aimanter(c.y + dy) },
        );
        delete lien.palier;
      } else if (mode?.genre === "passage") {
        lien.points[mode.indice] = { x: aimanter(point.x), y: aimanter(point.y) };
      } else if (mode?.genre === "courbure") {
        const bouts = boutsCourbes(lien.id, false);
        if (bouts) lien.courbure = courbureVers(bouts.de, bouts.vers, point) - mode.decal;
      }
    } else if (geste.genre === "etiquette") {
      const g = geste;
      const dx = point.x - g.depart.x;
      const dy = point.y - g.depart.y;
      if (!g.bouge && Math.hypot(dx, dy) < 3 / camera.zoom) return;
      g.bouge = true;
      // Au pixel près, sans la grille : une étiquette se pose là où on la lâche.
      const place = placeVers(g.cible, { x: g.centre.x + dx, y: g.centre.y + dy });
      if (place) placer(schema, g.cible, place);
    } else if (geste.genre === "renvoi") {
      const g = geste;
      const dx = point.x - g.depart.x;
      const dy = point.y - g.depart.y;
      // Un clic qui tremble reste un clic : la pastille ne part qu'au-delà de quelques pixels.
      if (!g.bouge && Math.hypot(dx, dy) < 5 / camera.zoom) return;
      if (!g.bouge) choisirEtiquette(g.cible);
      g.bouge = true;
      // Le câble va d'une page à l'autre : il n'est que dans le schéma entier, pas dans la vue de la page.
      const place = placeVers(g.cible, { x: g.centre.x + dx, y: g.centre.y + dy });
      if (place) placer(editeur.schema, g.cible, place);
    } else if (geste.genre === "rotation") {
      tourner(schema, geste.cible, angleDeLaPoignee(geste.centre, point, sansAimant));
    } else if (geste.genre === "passage") {
      const g = geste;
      const objet = g.relation
        ? schema.relations.find((r) => r.id === g.lien)
        : schema.liens.find((l) => l.id === g.lien);
      if (objet) objet.points[g.indice] = { x: aimanter(point.x), y: aimanter(point.y) };
    } else if (geste.genre === "courbure") {
      const g = geste;
      const bouts = boutsCourbes(g.id, g.relation);
      const objet = g.relation ? schema.relations.find((r) => r.id === g.id) : schema.liens.find((l) => l.id === g.id);
      if (bouts && objet) objet.courbure = courbureVers(bouts.de, bouts.vers, point) - g.decal;
    } else if (geste.genre === "pointe") {
      const g = geste;
      const n = schema.annotations.find((x) => x.id === g.annotation);
      if (n) n[g.bout] = { x: aimanter(point.x), y: aimanter(point.y) };
    } else if (geste.genre === "taille" && geste.annotation) {
      const g = geste;
      const n = schema.annotations.find((x) => x.id === g.groupe);
      if (n) {
        const cadre = cadreTire(g, point, { largeur: estImage(n) ? 20 : 40, hauteur: estImage(n) ? 20 : 30 });
        // Une image tirée par un coin garde sa proportion (Alt : libre) ; par un côté, elle s'étire.
        if (estImage(n) && g.poignee.length === 2 && !sansAimant) {
          const hauteur = Math.max(20, Math.round(cadre.taille.largeur * (g.taille.hauteur / Math.max(1, g.taille.largeur))));
          if (g.poignee.includes("n")) cadre.position.y = g.position.y + g.taille.hauteur - hauteur;
          cadre.taille.hauteur = hauteur;
        }
        n.position = cadre.position;
        n.largeur = cadre.taille.largeur;
        n.hauteur = cadre.taille.hauteur;
      }
    } else if (geste.genre === "taille") {
      const g = geste;
      const groupe = schema.groupes.find((x) => x.id === g.groupe);
      if (groupe) {
        const cadre = cadreTire(g, point, { largeur: 80, hauteur: 60 });
        groupe.position = cadre.position;
        groupe.taille = cadre.taille;
      }
    }
  }

  function relachement(evenement: PointerEvent) {
    arreterDefilement();
    guides = null;
    sansAimant = false;
    const fini = geste;
    geste = null;
    if (recadrageEnAttente) {
      recadrageEnAttente = false;
      requestAnimationFrame(() => garderVisible());
    }
    if (!fini) return;
    if (fini.genre === "rectangle") {
      const x0 = Math.min(fini.depart.x, fini.courant.x);
      const x1 = Math.max(fini.depart.x, fini.courant.x);
      const y0 = Math.min(fini.depart.y, fini.courant.y);
      const y1 = Math.max(fini.depart.y, fini.courant.y);
      if (x1 - x0 < 4 && y1 - y0 < 4) {
        const zone = zoneSous(fini.depart);
        const lot = zone ? editeur.avecEnsembles([zone]) : [];
        if (zone) editeur.selection = fini.ajouter ? [...new Set([...editeur.selection, ...lot])] : lot;
        return;
      }
      // Le cadre de sélection prend les équipements dont le centre est dedans, les annotations qu'il contient en
      // entier, et, avec chacun, l'ensemble dont il fait partie.
      const dedans = editeur.avecEnsembles([
        ...visibles
          .filter((e) => e.position.x >= x0 && e.position.x <= x1 && e.position.y >= y0 && e.position.y <= y1)
          .map((e) => e.id),
        ...schema.annotations
          .filter((n) => {
            // L'image de fond verrouillée : seul Alt+clic (ou le clavier) la choisit.
            if (estVerrouillee(n)) return false;
            const c = cadreAnnotation(n);
            return c.x >= x0 && c.x + c.largeur <= x1 && c.y >= y0 && c.y + c.hauteur <= y1;
          })
          .map((n) => n.id),
      ]);
      editeur.selection = fini.ajouter ? [...new Set([...editeur.selection, ...dedans])] : dedans;
    } else if (
      fini.genre === "deplacement" ||
      fini.genre === "passage" ||
      fini.genre === "courbure" ||
      fini.genre === "taille" ||
      fini.genre === "pointe" ||
      fini.genre === "coulisse" ||
      fini.genre === "etiquette" ||
      fini.genre === "rotation"
    ) {
      editeur.finirGeste(fini.avant);
      // Comme dans un logiciel de dessin : un second clic sur un élément d'un groupe le choisit seul.
      if (fini.genre === "deplacement" && !fini.bouge && fini.affiner) editeur.selection = [fini.affiner];
    } else if (fini.genre === "renvoi") {
      // Tirée : elle reste là, choisie (« Remettre à sa place » est sous elle) ; le clic qui suit ne change pas de page.
      // Relâchée sans bouger : le clic mène à l'autre page.
      if (fini.bouge) {
        editeur.finirGeste(fini.avant);
        renvoiTire = true;
        setTimeout(() => (renvoiTire = false));
        svg?.querySelector<SVGGElement>(`g.renvoi[data-renvoi="${CSS.escape(fini.cible.id)}"]`)?.focus();
      }
    } else if (fini.genre === "connexion") {
      onconnecter(fini.source, equipementSous(dansLePlan(evenement), fini.source)?.id);
    } else if (fini.genre === "tirage") {
      // Lâché sur un autre équipement : le câble est tiré. Dans le vide après un glissement : on renonce.
      // Sans avoir bougé : c'était un clic, le prochain équipement cliqué recevra le câble.
      const cible = equipementSous(dansLePlan(evenement), fini.source);
      if (cible) {
        tirage = null;
        relierDepuis(fini.source, cible.id);
      } else if (fini.bouge) tirage = null;
    } else if (fini.genre === "texte") {
      commencerTexte(fini.point);
    } else if (fini.genre === "zone") {
      poserZone(fini.depart, fini.courant);
    }
  }

  /** L'équipement sous un point du plan, hors `sauf`. */
  const equipementSous = (point: Point, sauf: string) =>
    visibles.find(
      (e) =>
        e.id !== sauf &&
        Math.abs(e.position.x - point.x) <= coteDe(e) / 2 + 6 &&
        Math.abs(e.position.y - point.y) <= coteDe(e) / 2 + 6,
    );

  // --- Outils Câble et Relation : d'un équipement à un autre, sans choisir de port ---

  /** Le câble (ou la relation) commencé : son équipement de départ, et où en est le pointeur. */
  let tirage = $state<{ depart: string; courant: Point } | null>(null);

  $effect(() => {
    if (outil !== "cable" && outil !== "relation") tirage = null;
  });

  /** Un équipement est désigné (clic, ou Entrée au clavier) : le premier est le départ, le second l'arrivée. */
  function viser(id: string, point?: Point) {
    if (tirage && tirage.depart !== id) {
      const depart = tirage.depart;
      tirage = null;
      relierDepuis(depart, id);
      return;
    }
    if (tirage) {
      // Le même, désigné de nouveau : on renonce.
      tirage = null;
      return;
    }
    tirage = { depart: id, courant: point ?? parId.get(id)?.position ?? { x: 0, y: 0 } };
    if (point) geste = { genre: "tirage", source: id, depart: point, bouge: false };
    else editeur.annonce = `${parId.get(id)?.nom ?? "Équipement"} : départ choisi. Désignez l'autre équipement.`;
  }

  function relierDepuis(de: string, vers: string) {
    // Le câble a pu partir d'une autre page (30A) : les noms viennent du schéma entier.
    const [a, b] = [nomDeLEquipement(de), nomDeLEquipement(vers)];
    if (outil === "relation") {
      const genre = genreRelation;
      let creee = "";
      const fait = editeur.agir((s) => {
        creee = relier(s, { genre, de, vers }).id;
      });
      if (!fait) return;
      editeur.selection = [creee];
      outil = "choisir";
      // Un flux de données demande aussitôt son nom et son débit (50B).
      fluxNouveau = genre === "flux" ? creee : null;
      const nom = GENRES_RELATION.find((g) => g.valeur === genre)?.nom ?? "Relation";
      const ailleurs = v.relations.includes(genre) ? "" : ` Elle se voit en vue « ${vueQuiMontre(genre)} ».`;
      // Le champ du flux dit déjà d'où il part et où il va : un message par-dessus le cacherait.
      if (genre === "flux") editeur.annonce = "";
      else editeur.annonce = `${nom} : relation tracée de ${a} vers ${b}.${ailleurs}`;
      return;
    }
    let nombre = 0;
    const fait = editeur.agir((s) => {
      tirerCable(s, de, vers);
      nombre = cablesEntre(s, de, vers).length;
    });
    if (fait) {
      editeur.annonce =
        nombre > 1
          ? `Câble tiré entre ${a} et ${b} : ${nombre} câbles les relient, chacun réglé à part.`
          : `Câble tiré entre ${a} et ${b}.`;
    }
  }

  /** Le flux de données tout juste tracé : son petit champ est ouvert tant qu'il reste choisi. */
  let fluxNouveau = $state<string | null>(null);
  const bulleFlux = $derived.by(() => {
    if (!fluxNouveau || editeur.fige || editeur.selection.length !== 1 || editeur.selection[0] !== fluxNouveau) return null;
    const trace = tracesRelations.find((t) => t.relation.id === fluxNouveau);
    if (!trace) return null;
    const centre = milieu(trace.trace);
    return {
      relation: trace.relation,
      de: nomDeLEquipement(trace.relation.de),
      vers: nomDeLEquipement(trace.relation.vers),
      objet: zoneEcran({ x0: centre.x - 16, y0: centre.y - 14, x1: centre.x + 16, y1: centre.y + 14 }),
    };
  });

  /** Nom de la première vue qui montre ce genre de relation. */
  const vueQuiMontre = (genre: GenreRelation) =>
    VUES.find((x) => x.relations.includes(genre))?.nom ?? "Logique et VLAN";

  /** La cible désignée au clavier pendant le tracé d'une relation (53E) : Tab passe de l'une à l'autre. */
  let cibleAuClavier = $state<string | null>(null);
  /** Où était le pointeur quand Tab a désigné la cible : il ne la reprend qu'en bougeant de là. */
  let pointeurDeLaCible: Point | null = null;
  let dernierPointeurDuTirage: Point | null = null;
  $effect(() => {
    if (!tirage) cibleAuClavier = null;
  });
  /**
   * L'équipement où la relation en cours finirait (53E) : celui que Tab désigne, sinon celui que le pointeur survole.
   * Tout équipement de la page, hors le départ, peut la recevoir.
   */
  const cibleDuTirage = $derived.by(() => {
    if (!tirage || outil !== "relation") return null;
    const depart = tirage.depart;
    if (cibleAuClavier) return visibles.find((e) => e.id === cibleAuClavier && e.id !== depart) ?? null;
    return equipementSous(tirage.courant, depart) ?? null;
  });
  /** Tab pendant le tracé d'une relation : la cible suivante prend le halo et la main ; Entrée y pose la relation. */
  function ciblerAuClavier(sens: -1 | 1) {
    if (!tirage) return;
    const depart = tirage.depart;
    const suivante = cibleSuivante(visibles.filter((e) => e.id !== depart), cibleDuTirage?.id ?? null, sens);
    if (!suivante) return;
    cibleAuClavier = suivante;
    pointeurDeLaCible = dernierPointeurDuTirage;
    svg?.querySelector<SVGGElement>(`g.equipement[data-id="${CSS.escape(suivante)}"]`)?.focus();
    editeur.annonce = `Cible : ${nomDeLEquipement(suivante, true)}. Entrée pose la relation, Tab passe à la suivante.`;
  }

  /** Le fil du câble commencé, de son équipement au pointeur ; une relation s'accroche au bord de sa cible (53E). */
  const filDuTirage = $derived.by(() => {
    const source = tirage ? parId.get(tirage.depart) : undefined;
    if (!tirage || !source) return null;
    if (cibleDuTirage) {
      const trace = traceEntre(source.position, cibleDuTirage.position, [], 0, [boiteDe(source), boiteDe(cibleDuTirage)]);
      return { de: trace[0] ?? source.position, vers: trace[trace.length - 1] ?? cibleDuTirage.position, accroche: true };
    }
    const depart = traceEntre(source.position, tirage.courant, [], 0, [boiteDe(source), undefined])[0];
    return { de: depart ?? source.position, vers: tirage.courant, accroche: false };
  });

  // --- Outil Effacer ---

  function gommer(id: string) {
    const equipement = parId.get(id);
    if (equipement?.verrou) {
      editeur.annonce = `« ${equipement.nom} » est verrouillé : il ne s'efface pas.`;
      return;
    }
    if (editeur.agir((s) => effacer(s, new Set([id])), "Effacé : Ctrl+Z pour annuler.")) {
      editeur.selection = editeur.selection.filter((x) => x !== id);
    }
  }

  // --- Mode simplifié : bulles ---

  /** Ce qu'un lecteur d'écran dit d'un câble. */
  function libelleDuCable(lien: Lien): string {
    const [a, b] = [parId.get(lien.a.equipement)?.nom ?? "?", parId.get(lien.b.equipement)?.nom ?? "?"];
    const type = (SUPPORTS.find((x) => x.valeur === lien.support)?.nom ?? lien.support).toLowerCase();
    const debut = "Câble";
    // L'agrégat et le trunk sont deux choses : chacun se dit, avec ses mots.
    const ports = Math.max(agregatDe(schema, lien.a)?.membres.length ?? 0, agregatDe(schema, lien.b)?.membres.length ?? 0);
    const agregat = ports > 0 ? `, agrégat de ${ports} lien(s)` : "";
    let trunk = "";
    if (estTrunk(schema, lien)) {
      const { nonTague, tagues } = champsDe(configDuBout(schema, lien.a));
      trunk = `, en trunk${nonTague !== undefined ? `, VLAN non tagué ${nonTague}` : ""}${tagues ? `, VLAN tagués ${tagues}` : ""}`;
    }
    return `${debut} entre ${a} et ${b}, ${type}${agregat}${trunk}`;
  }

  /** La bulle vient d'être ouverte au clavier : son premier champ prend la main. */
  let bulleAuClavier = $state(false);

  /** Entrée ou Espace sur un objet du plan : ce que ferait un clic avec l'outil en cours. */
  // --- Le menu d'un équipement : clic droit, touche Menu, Maj+F10 ------------------------------------------------------

  /** La touche Menu (ou Maj+F10) ouvre le menu ; Windows envoie ensuite son propre clic droit, qui ne le rouvre pas. */
  let menuAuClavier = Number.NEGATIVE_INFINITY;
  const estToucheMenu = (e: KeyboardEvent) => e.key === "ContextMenu" || (e.key === "F10" && e.shiftKey);

  /**
   * Ouvre le menu sur l'équipement `id` : il est choisi d'abord s'il ne l'était pas ; choisi avec d'autres, le menu
   * agit sur eux tous. Rien pendant un geste qui vise un objet (câble en main, outil, tuile à poser).
   */
  function ouvrirMenu(id: string, element: SVGElement, pointeur: Point | null) {
    if (!onmenu || !parId.has(id) || pose || editeur.cable || outil !== "choisir" || tirage) return;
    if (!editeur.estChoisi(id)) editeur.choisir(id);
    bulleAuClavier = false;
    const ids = editeur.selection.filter((x) => parId.has(x));
    const cadre = (element.querySelector(".pave") ?? element).getBoundingClientRect();
    onmenu(ids, pointeur ?? { x: cadre.left + cadre.width / 2, y: cadre.bottom }, element);
  }

  function clicDroitSurEquipement(evenement: MouseEvent, id: string) {
    evenement.preventDefault();
    evenement.stopPropagation();
    if (performance.now() - menuAuClavier < 600) return;
    // Sans position (le clic droit que Windows tire d'une touche) : le menu s'ouvre sous l'équipement.
    const sansPosition = evenement.clientX === 0 && evenement.clientY === 0;
    ouvrirMenu(id, evenement.currentTarget as SVGElement, sansPosition ? null : { x: evenement.clientX, y: evenement.clientY });
  }

  function toucheMenuSurEquipement(evenement: KeyboardEvent, id: string): boolean {
    if (!estToucheMenu(evenement) || evenement.target !== evenement.currentTarget || !parId.has(id)) return false;
    evenement.preventDefault();
    evenement.stopPropagation();
    menuAuClavier = performance.now();
    ouvrirMenu(id, evenement.currentTarget as SVGElement, null);
    return true;
  }

  /** Le plan a la main, des équipements sont choisis : la touche Menu ouvre leur menu, sous le premier. */
  function toucheMenuSurLePlan(evenement: KeyboardEvent): boolean {
    if (!estToucheMenu(evenement)) return false;
    const premier = editeur.selection.find((x) => parId.has(x));
    const element = premier ? svg?.querySelector<SVGElement>(`g.equipement[data-id="${CSS.escape(premier)}"]`) : null;
    if (!premier || !element) return false;
    evenement.preventDefault();
    menuAuClavier = performance.now();
    ouvrirMenu(premier, element, null);
    return true;
  }

  function toucheSurObjet(evenement: KeyboardEvent, id: string) {
    if (toucheMenuSurEquipement(evenement, id)) return;
    if ((evenement.key !== "Enter" && evenement.key !== " ") || evenement.target !== evenement.currentTarget) return;
    evenement.preventDefault();
    evenement.stopPropagation();
    if (pose || outil === "texte" || outil === "zone") return;
    if (onpanne) {
      onpanne(id, evenement.shiftKey);
      return;
    }
    if (outil === "effacer") {
      gommer(id);
      svg?.focus();
      return;
    }
    if (vise()) {
      if (parId.has(id)) viser(id);
      return;
    }
    if (editeur.cable) {
      if (parId.has(id)) ouvrirPorts(id);
      return;
    }
    const note = schema.annotations.find((n) => n.id === id);
    if (note && editeur.estChoisi(id) && seModifieEnPlace(note)) {
      modifierTexte(note);
      return;
    }
    bulleAuClavier = true;
    // Ctrl+Entrée (ou Maj+Entrée) ajoute l'objet aux autres choisis, comme Ctrl+clic.
    editeur.choisir(id, evenement.ctrlKey || evenement.shiftKey);
  }

  /** Rend la main à un objet du plan (ou au plan, s'il n'est plus là). */
  function rendreLaMain(id: string | undefined) {
    void tick().then(() => {
      const objet = id ? svg?.querySelector<SVGElement>(`[data-id="${CSS.escape(id)}"]`) : null;
      (objet ?? svg)?.focus();
    });
  }

  function fermerBulle(id: string) {
    editeur.selection = [];
    bulleAuClavier = false;
    rendreLaMain(id);
  }

  /** Ce qu'occupe un équipement choisi, son nom et son adresse compris (cadre de sélection, bulle). */
  /**
   * Le relief de l'icône (53G) : choisie, elle se soulève franchement ; survolée, ou au bout d'un câble mis en
   * évidence, à peine. Au repos, l'ombre fine de toujours.
   */
  function reliefDe(id: string): "releve" | "effleure" | "ombre" {
    if (choisis.has(id)) return "releve";
    return survole === id || evidence?.accentues.has(id) ? "effleure" : "ombre";
  }

  function cadreDe(e: Equipement): Zone {
    const b = boiteDe(e, 0);
    const adresse = affichage.adresses ? adresseAffichee(e) : "";
    // Un nom placé ou tourné à la main n'est plus sous l'illustration : le cadre ne prend que l'équipement.
    if (e.pose) return { x0: e.position.x - 42, y0: b.y0 - 8, x1: e.position.x + 42, y1: b.y1 + 7 };
    const demi = Math.max(42, Math.max(e.nom.length * 7.6, adresse.length * 6.8) / 2 + 6);
    return { x0: e.position.x - demi, y0: b.y0 - 8, x1: e.position.x + demi, y1: ligneDuNom(b, adresse ? 1 : 0) + 7 };
  }

  const zoneEcran = (z: Zone): Zone => {
    const [a, b] = [versEcran({ x: z.x0, y: z.y0 }), versEcran({ x: z.x1, y: z.y1 })];
    return { x0: a.x, y0: a.y, x1: b.x, y1: b.y };
  };

  /**
   * Les câbles choisis (mode simplifié), un seul ou plusieurs avec Ctrl+clic : ce qu'ils ont en commun, et
   * où poser leur bulle : près du dernier choisi, sur son cercle s'il en a un, sinon au milieu de son tracé.
   * Rien n'est dessiné autour : le câble choisi a son halo.
   */
  const cablesChoisis = $derived.by(() => {
    const ids = editeur.selection;
    if (!simplifie || ids.length === 0 || !ids.every((id) => schema.liens.some((l) => l.id === id))) return null;
    const groupe = groupeDeCables(schema, ids);
    const dernier = traces.find((t) => t.lien.id === ids.at(-1));
    if (!groupe || !dernier) return null;
    const centre = dernier.cercle ?? milieu(dernier.trace);
    return { groupe, ancre: { x0: centre.x - 23, y0: centre.y - 20, x1: centre.x + 23, y1: centre.y + 20 } };
  });

  const bulle = $derived.by(() => {
    // Une copie qui se regarde seulement (un dépannage, un schéma refait puis comparé) n'a rien à régler.
    if (!simplifie || outil !== "choisir" || pose || edition || editeur.fige) return null;
    // Pendant un geste, la bulle s'efface : elle revient où l'objet s'arrête. Un simple clic ne la fait pas clignoter.
    if (geste && !((geste.genre === "deplacement" || geste.genre === "coulisse") && !geste.bouge)) return null;
    const seul = editeur.selection.length === 1 ? parId.get(editeur.selection[0] ?? "") : undefined;
    if (seul && !caches.has(seul.id)) {
      return { genre: "equipement" as const, cle: seul.id, equipement: seul, objet: zoneEcran(cadreDe(seul)) };
    }
    if (cablesChoisis) {
      const { cables } = cablesChoisis.groupe;
      return {
        genre: "cables" as const,
        cle: cables.map((l) => l.id).join("|"),
        retour: cables.at(-1)?.id ?? "",
        groupe: cablesChoisis.groupe,
        objet: zoneEcran(cablesChoisis.ancre),
      };
    }
    return null;
  });

  // --- Texte en place : un texte libre naît sous l'outil Texte, et se modifie au double-clic ---

  /** Le texte en cours de saisie : `id` nul pour un texte qui n'existe pas encore. */
  let edition = $state<{ id: string | null; position: Point; valeur: string; taille: number; equipement?: true } | null>(null);
  let champTexte = $state<HTMLInputElement>();
  const TAILLE_TEXTE = 15;

  /** Les annotations dont le texte se change sur place : texte libre et nom d'une zone. */
  const seModifieEnPlace = (n: Annotation) => n.forme === "texte" || estZone(n) || estForme(n);

  function commencerTexte(point: Point) {
    edition = {
      id: null,
      position: { x: Math.round(point.x), y: Math.round(point.y - TAILLE_TEXTE * 0.65) },
      valeur: "",
      taille: TAILLE_TEXTE,
    };
    void tick().then(() => champTexte?.focus());
  }

  function modifierTexte(n: Annotation) {
    if (!seModifieEnPlace(n) || outil !== "choisir" || editeur.fige) return;
    const zone = estZone(n);
    const c = cadreAnnotation(n);
    edition = {
      id: n.id,
      position: zone
        ? { x: (badgeDeZone(n)?.x0 ?? n.position.x + 12) + 8, y: n.position.y - 9 }
        : estForme(n)
          ? { x: c.x + 8, y: c.y + c.hauteur / 2 - 10 }
          : { ...n.position },
      valeur: n.texte.split("\n")[0] ?? "",
      taille: zone ? 12 : estForme(n) ? 13 : (n.taille ?? 16),
    };
    void tick().then(() => {
      champTexte?.focus();
      champTexte?.select();
    });
  }

  /** Renommer un équipement là où son nom est écrit (57C) : double-clic, ou F2 quand il est choisi. */
  function renommerSurLePlan(id: string) {
    const e = schema.equipements.find((x) => x.id === id);
    if (!e || outil !== "choisir" || editeur.fige || editeur.cable || pose || onpanne) return;
    edition = { id, position: { x: e.position.x, y: ligneDuNom(boiteDe(e, 0), 0) - 13 }, valeur: e.nom, taille: 13, equipement: true };
    editeur.selection = [id];
    void tick().then(() => {
      champTexte?.focus();
      champTexte?.select();
    });
  }

  /** Le nom saisi est posé. Vide, il est refusé : le champ reste ouvert si on le demande, sinon l'ancien nom reste. */
  function validerNom(saisie: { id: string; valeur: string }, rester: boolean): boolean {
    const nom = saisie.valeur.trim();
    const avant = schema.equipements.find((x) => x.id === saisie.id);
    if (!avant) {
      edition = null;
      return false;
    }
    if (!nom) {
      editeur.annonce = "Un équipement doit avoir un nom.";
      if (!rester) {
        edition = null;
        rendreLaMain(saisie.id);
      }
      return false;
    }
    edition = null;
    if (nom !== avant.nom) {
      editeur.agir((s) => {
        const e = s.equipements.find((x) => x.id === saisie.id);
        if (e) e.nom = nom;
      }, `Renommé : ${nom}.`);
    }
    return true;
  }

  /** Tab : le nom est posé, et celui de l'équipement suivant de la page s'ouvre (Maj+Tab : le précédent). */
  function nomSuivant(recul: boolean) {
    const saisie = edition;
    if (!saisie?.equipement || saisie.id === null) return;
    const i = visibles.findIndex((e) => e.id === saisie.id);
    if (!validerNom({ id: saisie.id, valeur: saisie.valeur }, true)) return;
    const suivant = visibles[(i + (recul ? -1 : 1) + visibles.length) % visibles.length];
    if (suivant && visibles.length > 1) renommerSurLePlan(suivant.id);
    else rendreLaMain(saisie.id);
  }

  /** Entrée, ou le champ quitté : le texte est posé (un texte vide n'est pas gardé). */
  function validerTexte() {
    const saisie = edition;
    if (!saisie) return;
    if (saisie.equipement && saisie.id !== null) {
      // Entrée garde le champ ouvert sur un nom vide ; le champ quitté rend l'ancien nom.
      if (validerNom({ id: saisie.id, valeur: saisie.valeur }, document.activeElement === champTexte)) rendreLaMain(saisie.id);
      return;
    }
    edition = null;
    const texte = saisie.valeur.trim();
    if (saisie.id === null) {
      outil = "choisir";
      if (!texte) {
        svg?.focus();
        return;
      }
      const id = nouvelId("n");
      editeur.agir((s) => {
        s.annotations.push({ id, texte, forme: "texte", position: saisie.position, taille: saisie.taille });
      }, "Texte posé. Il se déplace à la souris ou aux flèches (Maj : grands pas) ; double-clic pour le modifier.");
      editeur.selection = [id];
      rendreLaMain(id);
      return;
    }
    const id = saisie.id;
    const avant = schema.annotations.find((n) => n.id === id);
    if (!avant) return;
    if (!texte && avant.forme === "texte") {
      editeur.agir((s) => {
        s.annotations = s.annotations.filter((n) => n.id !== id);
      }, "Texte vide : retiré. Ctrl+Z pour le retrouver.");
      editeur.selection = editeur.selection.filter((x) => x !== id);
      svg?.focus();
      return;
    }
    if (texte !== (avant.texte.split("\n")[0] ?? "")) {
      editeur.agir((s) => {
        const n = s.annotations.find((x) => x.id === id);
        if (n) n.texte = [texte, ...n.texte.split("\n").slice(1)].join("\n");
      });
    }
    // Le texte modifié reste choisi : les flèches le déplacent, Suppr le retire.
    editeur.selection = [id];
    rendreLaMain(id);
  }

  /** Échap : rien n'est gardé de la saisie. */
  /** Le clic sur la barre d'une note, ou sur sa pastille : repliée ou rouverte. Un clic qui finit un déplacement ne compte pas. */
  let placeAuClic: Point | null = null;
  function replierNote(n: Annotation) {
    const depart = placeAuClic;
    placeAuClic = null;
    if (depart && (Math.abs(depart.x - n.position.x) > 1 || Math.abs(depart.y - n.position.y) > 1)) return;
    const id = n.id;
    editeur.agir((s) => {
      const note = s.annotations.find((x) => x.id === id);
      if (!note) return;
      if (note.replie) delete note.replie;
      else note.replie = true;
    }, n.replie ? "Note rouverte." : "Note repliée en pastille : son texte revient au survol.");
  }

  function annulerTexte() {
    const saisie = edition;
    edition = null;
    if (saisie?.id === null) outil = "choisir";
    rendreLaMain(saisie?.id ?? undefined);
  }

  // --- Outil Zone ---

  /**
   * Une zone ou une forme (37C) : le rectangle tiré, ou une de taille courante autour d'un simple clic. L'outil « Forme »
   * dit laquelle.
   */
  function poserZone(depart: Point, fin: Point) {
    const [l, h] = [Math.abs(fin.x - depart.x), Math.abs(fin.y - depart.y)];
    const clic = l < 12 / camera.zoom && h < 12 / camera.zoom;
    const courante = tailleParDefaut(formeOutil);
    const position = clic
      ? { x: aimanter(depart.x - courante.largeur / 2), y: aimanter(depart.y - courante.hauteur / 2) }
      : { x: aimanter(Math.min(depart.x, fin.x)), y: aimanter(Math.min(depart.y, fin.y)) };
    const taille = clic ? courante : { largeur: Math.max(40, aimanter(l)), hauteur: Math.max(30, aimanter(h)) };
    const nouvelle = nouvelleForme(formeOutil, position, taille);
    const zone = formeOutil === "rectangle" || formeOutil === "ellipse";
    editeur.agir(
      (s) => {
        s.annotations.push(nouvelle);
      },
      zone
        ? "Zone posée : ses poignées la redimensionnent, un double-clic sur son bord change son nom."
        : `Forme « ${nomDeLaForme(formeOutil)} » posée : ses poignées la redimensionnent, un double-clic change son texte.`,
    );
    editeur.selection = [nouvelle.id];
    outil = "choisir";
    rendreLaMain(nouvelle.id);
  }

  /** Ce que l'outil en cours attend (dit aussi aux lecteurs d'écran). */
  const consigneOutil = $derived.by(() => {
    if (pose) {
      const nom = pose.startsWith("type:") ? definition(pose.slice(5)).nom : "Élément";
      return `${nom} : cliquez sur le plan à l'endroit voulu. Échap pour renoncer.`;
    }
    const depart = tirage ? nomDeLEquipement(tirage.depart, true) : "";
    if (outil === "cable") {
      return depart
        ? editeur.pages.length > 1
          ? `Câble depuis ${depart} : choisissez l'autre équipement, sur cette page ou une autre.`
          : `Câble depuis ${depart} : cliquez l'autre équipement.`
        : "Câble : cliquez un équipement, puis un autre (ou glissez de l'un à l'autre). Échap pour arrêter.";
    }
    if (outil === "relation") {
      return depart
        ? `Relation depuis ${depart} : cliquez l'autre équipement, ou Tab puis Entrée.`
        : "Relation : cliquez un équipement, puis celui dont il dépend. Échap pour arrêter.";
    }
    if (outil === "texte") return edition ? null : "Texte : cliquez à l'endroit voulu. Échap pour arrêter.";
    if (outil === "zone") return `${nomDeLaForme(formeOutil)} : cliquez, ou tirez un rectangle. Échap pour arrêter.`;
    if (outil === "effacer") return "Effacer : cliquez ce qu'il faut retirer. Ctrl+Z annule, Échap arrête.";
    return null;
  });

  function deposer(evenement: DragEvent) {
    const genre = evenement.dataTransfer?.getData("application/x-kyfrev-topologie");
    if (!genre) return;
    evenement.preventDefault();
    const point = dansLePlan(evenement);
    sansAimant = evenement.altKey;
    ondeposer(genre, { x: aimanter(point.x), y: aimanter(point.y) });
    sansAimant = false;
  }

  const rectangle = $derived(
    geste?.genre === "rectangle" || geste?.genre === "zone"
      ? {
          x: Math.min(geste.depart.x, geste.courant.x),
          y: Math.min(geste.depart.y, geste.courant.y),
          l: Math.abs(geste.courant.x - geste.depart.x),
          h: Math.abs(geste.courant.y - geste.depart.y),
        }
      : null,
  );
  const fil = $derived.by(() => {
    if (filDuTirage) return filDuTirage;
    if (geste?.genre !== "connexion") return null;
    const source = parId.get(geste.source);
    return source ? { de: source.position, vers: geste.courant, accroche: false } : null;
  });

  // Mini-carte : tout le schéma et le champ visible ; un clic ou un glissement
  // y amène le champ. L'étendue est figée pendant le glissement (sinon elle
  // suivrait le champ qui bouge).
  let carte = $state<SVGSVGElement>();
  type Etendue = { x: number; y: number; largeur: number; hauteur: number };
  let carteFigee = $state<Etendue | null>(null);
  const etendueCalculee = $derived.by((): Etendue | null => {
    const presents = schema.equipements.filter((e) => !caches.has(e.id));
    if (presents.length === 0) return null;
    const xs = [camera.x, camera.x + largeur / camera.zoom];
    const ys = [camera.y, camera.y + hauteur / camera.zoom];
    for (const e of presents) xs.push(e.position.x - coteDe(e) / 2, e.position.x + coteDe(e) / 2);
    for (const e of presents) ys.push(e.position.y - coteDe(e) / 2, e.position.y + coteDe(e) / 2);
    for (const g of schema.groupes) {
      xs.push(g.position.x, g.position.x + g.taille.largeur);
      ys.push(g.position.y, g.position.y + g.taille.hauteur);
    }
    const x = Math.min(...xs) - 40;
    const y = Math.min(...ys) - 40;
    return { x, y, largeur: Math.max(...xs) + 40 - x, hauteur: Math.max(...ys) + 40 - y };
  });
  const etendue = $derived(carteFigee ?? etendueCalculee);

  function centrerSur(evenement: PointerEvent) {
    const matrice = carte?.getScreenCTM();
    if (!carte || !matrice) return;
    const p = new DOMPoint(evenement.clientX, evenement.clientY).matrixTransform(matrice.inverse());
    cadrerSur({ ...camera, x: p.x - largeur / camera.zoom / 2, y: p.y - hauteur / camera.zoom / 2 });
  }

  function appuiSurCarte(evenement: PointerEvent) {
    if (evenement.button !== 0) return;
    (evenement.currentTarget as Element).setPointerCapture?.(evenement.pointerId);
    carteFigee = etendueCalculee;
    centrerSur(evenement);
  }

  // Câble en main (D42) : il suit le pointeur ; un équipement cliqué ouvre le
  // menu de ses ports ; le second port choisi branche le câble.
  let pointeur = $state<Point | null>(null);
  let menuPorts = $state<{ equipement: string; x: number; y: number } | null>(null);

  $effect(() => {
    if (!editeur.cable) {
      menuPorts = null;
      pointeur = null;
    }
  });

  const versEcran = (p: Point) => ({ x: (p.x - camera.x) * camera.zoom, y: (p.y - camera.y) * camera.zoom });

  function ouvrirPorts(equipement: string, evenement?: { clientX: number; clientY: number }) {
    const cadre = svg?.getBoundingClientRect();
    const e = parId.get(equipement);
    if (!cadre || !e) return;
    const ecran = evenement
      ? { x: evenement.clientX - cadre.left, y: evenement.clientY - cadre.top }
      : versEcran({ x: e.position.x + coteDe(e) / 2, y: e.position.y });
    menuPorts = {
      equipement,
      x: Math.max(8, Math.min(ecran.x + 12, cadre.width - 308)),
      y: Math.max(8, Math.min(ecran.y - 20, cadre.height - 380)),
    };
  }

  /** Prend un câble en main depuis un équipement (barre rapide) : son menu de ports s'ouvre. */
  function cableDepuis(equipement: string) {
    editeur.cable = { support: "auto", depart: null };
    editeur.selection = [];
    ouvrirPorts(equipement);
  }

  /** Bout d'un câble existant pris en main : l'autre bout reste branché. */
  function detacher(evenement: PointerEvent, lien: string, bout: "a" | "b") {
    if (evenement.button !== 0 || plan || editeur.fige) return;
    evenement.stopPropagation();
    const l = schema.liens.find((x) => x.id === lien);
    if (!l) return;
    editeur.selection = [];
    editeur.cable = { support: l.support, depart: { ...(bout === "a" ? l.b : l.a) }, lien, bout };
    pointeur = dansLePlan(evenement);
  }

  function brancher(interfaceId: string) {
    const menu = menuPorts;
    const cable = editeur.cable;
    if (!menu || !cable) return;
    const vers = { equipement: menu.equipement, interface: interfaceId };
    menuPorts = null;
    if (!cable.depart) {
      editeur.cable = { ...cable, depart: vers };
      return;
    }
    const depart = cable.depart;
    // Le bout branché est sur une autre page : le câble passe d'une page à l'autre, un renvoi sur chacune.
    const autrePage = editeur.pageDe(depart.equipement);
    const entrePages =
      autrePage !== undefined && autrePage !== editeur.pageMontree
        ? ` vers « ${nomDeLaPage(editeur.schema, autrePage)} » : un renvoi le montre sur chaque page`
        : "";
    if (cable.lien && cable.bout) {
      const { lien, bout } = cable;
      if (editeur.agir((s) => rebrancher(s, lien, bout, vers), `Câble rebranché${entrePages}.`)) {
        editeur.cable = null;
        editeur.selection = [lien];
      }
      return;
    }
    let cree = "";
    const ok = editeur.agir((s) => {
      cree = connecter(s, depart, vers, cable.support === "auto" ? {} : { support: cable.support }).id;
    }, `Câble branché${entrePages}.`);
    if (ok) {
      editeur.cable = null;
      editeur.selection = [cree];
    }
  }

  /** Aucun port libre (un PC n'en a qu'un) : un port de plus, où le câble se branche aussitôt. */
  function ajouterPortEtBrancher() {
    const menu = menuPorts;
    if (!menu) return;
    let nouveau = "";
    const fibre = editeur.cable?.support.startsWith("fibre") ?? false;
    const ok = editeur.agir((s) => {
      nouveau = ajouterInterface(s, menu.equipement, fibre ? { genre: "fibre" } : {}).id;
    });
    if (ok && nouveau) brancher(nouveau);
  }

  const nomDuSupport = (support: Support | "auto") =>
    support === "auto"
      ? "automatique"
      : (SUPPORTS.find((x) => x.valeur === support)?.nom ?? support).toLowerCase();

  /**
   * Ce que dit la consigne du câble en main. Son bout branché peut être sur une autre page (30A) : son nom vient du
   * schéma entier, suivi de sa page quand ce n'est pas celle-ci ; et, le schéma ayant plusieurs pages, la consigne
   * dit que l'on peut le brancher sur l'une ou l'autre.
   */
  const consigneCable = $derived.by(() => {
    const cable = editeur.cable;
    if (!cable) return null;
    const depart = cable.depart ? equipementDe(editeur.schema, cable.depart.equipement) : undefined;
    const sienne = depart ? editeur.pageDe(depart.id) : undefined;
    const ailleurs = sienne !== undefined && sienne !== editeur.pageMontree;
    const nom = depart ? `${depart.nom}${ailleurs ? ` (${nomDeLaPage(editeur.schema, sienne)})` : ""}` : "?";
    const pages = editeur.pages.length > 1;
    if (cable.lien) {
      return pages
        ? `Bout de câble en main (l'autre reste sur ${nom}) : choisissez un équipement, sur cette page ou une autre.`
        : `Bout de câble en main (l'autre reste sur ${nom}) : cliquez l'équipement où le brancher.`;
    }
    if (!cable.depart) return `Câble ${nomDuSupport(cable.support)} en main : cliquez le premier équipement.`;
    return pages
      ? `Câble en main depuis ${nom} : choisissez un équipement, sur cette page ou une autre.`
      : `Câble ${nomDuSupport(cable.support)} branché sur ${nom} : cliquez le second équipement.`;
  });

  /** Le câble en main : de son bout branché jusqu'au pointeur. */
  const cableEnMain = $derived.by(() => {
    const cable = editeur.cable;
    if (!cable || !pointeur) return null;
    const trait = traitDuSupport(cable.support === "auto" ? "cuivre" : cable.support);
    const de = cable.depart ? parId.get(cable.depart.equipement) : undefined;
    return {
      trait,
      depart: de
        ? (traceEntre(de.position, pointeur, [], 0, [boiteDe(de), undefined])[0] ?? de.position)
        : null,
      bout: pointeur,
    };
  });

  /** Bouts d'un câble (pour le détacher) : juste au bord de chaque équipement. */
  function boutsDe(trace: Point[]): [Point, Point] {
    const pres = (a: Point | undefined, b: Point | undefined): Point => {
      if (!a) return { x: 0, y: 0 };
      if (!b) return a;
      const l = Math.hypot(b.x - a.x, b.y - a.y) || 1;
      const t = Math.min(0.3, 8 / l);
      return { x: a.x + (b.x - a.x) * t, y: a.y + (b.y - a.y) * t };
    };
    return [pres(trace[0], trace[1]), pres(trace.at(-1), trace.at(-2))];
  }

  // Barre d'actions rapides, au-dessus de l'objet choisi.
  const barre = $derived.by(() => {
    // Mode simplifié : les bulles la remplacent.
    if (simplifie || outil !== "choisir" || edition || editeur.fige) return null;
    if (geste || editeur.cable || editeur.selection.length === 0) return null;
    const equipements = editeur.selection.map((id) => parId.get(id)).filter((e) => e !== undefined);
    if (editeur.selection.length === 1 && equipements.length === 1) {
      const e = equipements[0] as Equipement;
      const haut = versEcran({ x: e.position.x, y: e.position.y - coteDe(e) / 2 });
      return { genre: "equipement" as const, equipement: e, x: haut.x, y: haut.y - 10 };
    }
    const note =
      editeur.selection.length === 1
        ? schema.annotations.find((n) => n.id === editeur.selection[0])
        : undefined;
    if (note) {
      const c = cadreAnnotation(note);
      const haut = versEcran({ x: c.x + c.largeur / 2, y: c.y });
      return { genre: "annotation" as const, annotation: note, x: haut.x, y: haut.y - 10 };
    }
    if (editeur.selection.length === 1) {
      const t = traces.find((x) => x.lien.id === editeur.selection[0]);
      if (!t) return null;
      const m = versEcran(milieu(t.trace));
      return { genre: "lien" as const, lien: t.lien, x: m.x, y: m.y + 16 };
    }
    // Le haut de chaque élément choisi : équipements, annotations, cadres.
    const hauts: Point[] = [
      ...equipements.map((e) => ({ x: e.position.x, y: e.position.y - coteDe(e) / 2 })),
      ...schema.annotations
        .filter((n) => editeur.selection.includes(n.id))
        .map((n) => {
          const c = cadreAnnotation(n);
          return { x: c.x + c.largeur / 2, y: c.y };
        }),
      ...schema.groupes
        .filter((g) => editeur.selection.includes(g.id))
        .map((g) => ({ x: g.position.x + g.taille.largeur / 2, y: g.position.y })),
    ];
    if (hauts.length === 0) return null;
    const x = hauts.reduce((n, p) => n + p.x, 0) / hauts.length;
    const y = Math.min(...hauts.map((p) => p.y));
    const haut = versEcran({ x, y });
    return {
      genre: "plusieurs" as const,
      nombre: editeur.selection.length,
      equipements: equipements.length,
      x: haut.x,
      y: haut.y - 10,
    };
  });

  let menuAligner = $state(false);
  $effect(() => {
    if (barre?.genre !== "plusieurs") menuAligner = false;
  });

  function alignerSelection(mode: Alignement | "repartir-x" | "repartir-y") {
    menuAligner = false;
    const ids = new Set(editeur.selection);
    editeur.agir(
      (s) => {
        if (mode === "repartir-x") repartir(s, ids, "x");
        else if (mode === "repartir-y") repartir(s, ids, "y");
        else aligner(s, ids, mode);
      },
      mode.startsWith("repartir") ? "Répartis à intervalles égaux." : "Alignés.",
    );
  }

  function modifierAnnotation(id: string, changer: (n: Annotation) => void) {
    editeur.agir((s) => {
      const n = s.annotations.find((x) => x.id === id);
      if (n) changer(n);
    });
  }

  const textesLibres = $derived(
    new Set(schema.annotations.filter((n) => n.forme === "texte").map((n) => n.id)),
  );
  const zones = $derived(affichage.zones ? schema.annotations.filter(estZone) : []);
  const autresAnnotations = $derived(
    affichage.annotations ? schema.annotations.filter((n) => !sousLesCables(n)) : [],
  );
  /** L'image de fond de la page (37C), sous tout ; les images objets et les formes, avec les zones. */
  const fonds = $derived(schema.annotations.filter(estFond));
  const objetsPoses = $derived(schema.annotations.filter((n) => estForme(n) || (estImage(n) && !n.fond)));
  /** Le nom d'une image, dit au lecteur d'écran : sa description, sinon son fichier. */
  const nomDeLImage = (n: Annotation) =>
    `${n.fond ? "Image de fond" : "Image"} : ${n.texte.trim() || n.fichier || "sans fichier"}`;

  function renommer(equipement: Equipement, champ: HTMLInputElement) {
    const nom = champ.value.trim();
    if (!nom) {
      champ.value = equipement.nom;
      editeur.annonce = "Un équipement doit avoir un nom.";
      return;
    }
    const id = equipement.id;
    editeur.agir((s) => {
      const e = s.equipements.find((x) => x.id === id);
      if (e) e.nom = nom;
    });
  }

  const choisis = $derived(new Set(editeur.selection));
</script>

<svelte:window
  onkeydown={(e) => {
    // Alt pendant un geste : libre tout de suite, sans attendre un mouvement (et sans réveiller le menu de la fenêtre).
    if (e.key === "Alt" && geste && geste.genre !== "plan") {
      e.preventDefault();
      sansAimant = true;
      if (dernierPointeur) suivre(dernierPointeur);
      return;
    }
    if (e.key === "Escape" && editeur.cable) {
      e.preventDefault();
      editeur.cable = null;
      return;
    }
    // Pendant le tracé d'une relation (53E), Tab passe d'une cible possible à l'autre ; Entrée, sur elle, pose.
    if (e.key === "Tab" && tirage && outil === "relation" && !e.ctrlKey && !e.altKey && !e.defaultPrevented && svg?.contains(document.activeElement)) {
      e.preventDefault();
      ciblerAuClavier(e.shiftKey ? -1 : 1);
      return;
    }
    if (e.key === "Escape" && tirage && !e.defaultPrevented) {
      e.preventDefault();
      tirage = null;
      return;
    }
    // Une étiquette choisie, le plan ou l'une de ses étiquettes ayant la main : les touches sont pour elle.
    if (etiquette && !e.defaultPrevented && svg?.contains(document.activeElement) && clavierDeLEtiquette(e)) return;
    if (document.activeElement !== svg) return;
    if (toucheMenuSurLePlan(e)) return;
    if (e.key === " ") {
      espace = true;
      e.preventDefault();
    } else clavierDuPlan(e);
  }}
  onkeyup={(e) => {
    if (e.key === " ") espace = false;
    if (e.key === "Alt" && geste && geste.genre !== "plan") {
      e.preventDefault();
      sansAimant = false;
      if (dernierPointeur) suivre(dernierPointeur);
    }
  }}
/>

<!-- svelte-ignore a11y_no_noninteractive_tabindex -->
<svg
  bind:this={svg}
  class="canevas"
  class:deplacement={geste?.genre === "plan"}
  class:main={plan}
  class:cable={editeur.cable !== null || outil === "cable" || outil === "relation"}
  class:pose={pose !== null || outil === "zone"}
  class:texte={outil === "texte"}
  class:effacer={outil === "effacer"}
  class:simplifie
  class:lecture
  class:trafic-montre={trafic !== null}
  class:trafic-fige={trafic !== null && trafic.sens.size > CABLES_ANIMES_MAX}
  class:foyer={evidence !== undefined}
  role="application"
  aria-label="Plan du schéma réseau : faites glisser un équipement du plateau, ou choisissez-le puis cliquez ici. Tab passe d'un objet à l'autre, Entrée le choisit, Suppr retire la sélection, Ctrl+Z annule. Se déplacer : molette ou deux doigts, flèches, Espace ou H et glisser ; zoom : Ctrl+molette ou pincer, + et −, 0 pour tout voir ; Alt maintenu pendant un déplacement : sans grille ni aimantation. Une étiquette se prend et se tire ; sa poignée la fait pivoter par crans de 15° (R au clavier, Alt : au degré près)"
  tabindex="0"
  viewBox="{camera.x} {camera.y} {largeur / camera.zoom} {hauteur / camera.zoom}"
  onpointerdown={appuiSurLePlan}
  onpointermove={mouvement}
  onpointerup={relachement}
  onpointercancel={() => {
    arreterDefilement();
    geste = null;
  }}
  onwheel={molette}
  ondragover={(e) => {
    if (e.dataTransfer?.types.includes("application/x-kyfrev-topologie")) e.preventDefault();
  }}
  ondrop={deposer}
>
  <defs>
    <pattern id="grille-topologie" width={PAS} height={PAS} patternUnits="userSpaceOnUse">
      <circle cx="0" cy="0" r={1 / camera.zoom} class="point-grille" />
    </pattern>
    <marker id="fleche-topologie" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse">
      <path d="M0 0 10 5 0 10z" class="pointe" />
    </marker>
    <filter id="ombre" x="-20%" y="-20%" width="140%" height="150%">
      <feDropShadow dx="0" dy="1.5" stdDeviation="1.6" flood-color="#000000" flood-opacity="0.28" />
    </filter>
    <!--
      Le relief d'un équipement choisi ou survolé (53G) : un liseré net qui suit la silhouette de l'icône, et la même
      forme, pleine, décalée en bas à droite. Aucun flou : la marque change donc de forme avec chaque équipement.
    -->
    <filter id="releve" x="-40%" y="-40%" width="190%" height="200%" color-interpolation-filters="sRGB">
      <feMorphology in="SourceAlpha" operator="dilate" radius="2.2" result="silhouette" />
      <feFlood class="teinte-relief" result="teinte" />
      <feComposite in="teinte" in2="silhouette" operator="in" result="lisere" />
      <feOffset in="silhouette" dx="5" dy="6" result="decalee" />
      <feFlood class="teinte-relief" flood-opacity="0.55" result="teinte-portee" />
      <feComposite in="teinte-portee" in2="decalee" operator="in" result="portee" />
      <feMerge>
        <feMergeNode in="portee" />
        <feMergeNode in="lisere" />
        <feMergeNode in="SourceGraphic" />
      </feMerge>
    </filter>
    <filter id="effleure" x="-40%" y="-40%" width="190%" height="200%" color-interpolation-filters="sRGB">
      <feMorphology in="SourceAlpha" operator="dilate" radius="1.4" result="silhouette" />
      <feFlood class="teinte-relief" flood-opacity="0.7" result="teinte" />
      <feComposite in="teinte" in2="silhouette" operator="in" result="lisere" />
      <feOffset in="silhouette" dx="3" dy="3.5" result="decalee" />
      <feFlood class="teinte-relief" flood-opacity="0.4" result="teinte-portee" />
      <feComposite in="teinte-portee" in2="decalee" operator="in" result="portee" />
      <feMerge>
        <feMergeNode in="portee" />
        <feMergeNode in="lisere" />
        <feMergeNode in="SourceGraphic" />
      </feMerge>
    </filter>
    <linearGradient id="dalle" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0" stop-color="#7cc0f0" />
      <stop offset="1" stop-color="#2f6fb7" />
    </linearGradient>
  </defs>
  {#if grille}
    <rect x={camera.x} y={camera.y} width={largeur / camera.zoom} height={hauteur / camera.zoom} fill="url(#grille-topologie)" />
  {/if}

  <!-- L'image de fond (37C) : sous tout, verrouillée, les clics la traversent ; Alt+clic ou le clavier la choisissent.
       Déverrouillée depuis son volet (53E), elle se saisit comme un objet. -->
  {#each fonds as n (n.id)}
    {@const c = cadreAnnotation(n)}
    <g
      class="annotation image-fond"
      class:choisi={choisis.has(n.id)}
      data-id={n.id}
      role="button"
      tabindex="0"
      aria-label={nomDeLImage(n)}
      class:libre={n.libre === true}
      pointer-events={n.libre === true ? undefined : "none"}
      onpointerdown={(ev) => {
        if (n.libre === true) appuiSurObjet(ev, n.id);
      }}
      onkeydown={(ev) => toucheSurObjet(ev, n.id)}
    >
      {#key imagesLues}{@html dessinerAnnotation(n, sombre)}{/key}
      {#if !imageDe(n.fichier)}
        <rect x={c.x} y={c.y} width={c.largeur} height={c.hauteur} class="image-absente" />
      {/if}
      {#if n.libre === true}
        <!-- Déverrouillée (53E) : elle se saisit par toute sa surface, comme un objet. -->
        <rect x={c.x} y={c.y} width={c.largeur} height={c.hauteur} class="prise-objet" />
      {/if}
    </g>
  {/each}

  {#each groupesTries as g (g.id)}
    <g class="groupe" class:choisi={choisis.has(g.id)} class:apercu-ajout={marques?.get(g.id) === "ajout"}>
      <rect
        x={g.position.x}
        y={g.position.y}
        width={g.taille.largeur}
        height={g.taille.hauteur}
        rx="10"
        fill={g.couleur ?? "var(--graphique-1)"}
        fill-opacity="0.06"
        stroke={g.couleur ?? "var(--graphique-1)"}
        stroke-dasharray="6 4"
        class="cadre-groupe"
      />
      <!-- svelte-ignore a11y_no_static_element_interactions -->
      <text
        x={g.position.x + 10}
        y={g.position.y + 18}
        class="nom-groupe"
        onpointerdown={(e) => appuiSurObjet(e, g.id)}
      >{g.nom || "Groupe"}{g.replie ? " (replié)" : ""}{g.verrou ? " 🔒" : ""}</text>
      {#if choisis.has(g.id) && !g.verrou}
        {@const cote = 11 / camera.zoom}
        {#each POIGNEES as p (p.poignee)}
          <!-- svelte-ignore a11y_no_static_element_interactions -->
          <rect
            x={g.position.x + p.u * g.taille.largeur - cote / 2}
            y={g.position.y + p.v * g.taille.hauteur - cote / 2}
            width={cote}
            height={cote}
            class="poignee-taille"
            style="cursor: {p.curseur}"
            onpointerdown={(e) => appuiSurTaille(e, g.id, p.poignee)}
          />
        {/each}
      {/if}
    </g>
  {/each}

  {#each zones as n (n.id)}
    <g
      class="annotation zone"
      class:choisi={choisis.has(n.id)}
      data-id={n.id}
      role="button"
      tabindex="0"
      aria-label="Zone : {n.texte.split('\n')[0] || 'sans nom'}"
      onpointerdown={(ev) => appuiSurObjet(ev, n.id)}
      ondblclick={() => modifierTexte(n)}
      onkeydown={(ev) => toucheSurObjet(ev, n.id)}
    >
      {@html dessinerAnnotation(n)}
      {#if n.forme === "ellipse"}
        <ellipse
          cx={n.position.x + (n.largeur ?? 240) / 2}
          cy={n.position.y + (n.hauteur ?? 160) / 2}
          rx={(n.largeur ?? 240) / 2}
          ry={(n.hauteur ?? 160) / 2}
          class="prise-zone"
        />
      {:else}
        <rect x={n.position.x} y={n.position.y} width={n.largeur ?? 240} height={n.hauteur ?? 160} rx="8" class="prise-zone" />
      {/if}
    </g>
  {/each}

  <!-- Les images objets et les formes (37C) : elles se prennent entières, se déplacent et se redimensionnent. -->
  {#each objetsPoses as n (n.id)}
    {@const c = cadreAnnotation(n)}
    <g
      class="annotation objet-pose"
      class:choisi={choisis.has(n.id)}
      class:image={estImage(n)}
      data-id={n.id}
      role="button"
      tabindex="0"
      aria-label={estImage(n) ? nomDeLImage(n) : `Forme : ${n.texte.split("\n")[0] || "sans texte"}`}
      onpointerdown={(ev) => appuiSurObjet(ev, n.id)}
      ondblclick={() => modifierTexte(n)}
      onkeydown={(ev) => toucheSurObjet(ev, n.id)}
    >
      {#key imagesLues}{@html dessinerAnnotation(n, sombre)}{/key}
      {#if estImage(n) && !imageDe(n.fichier)}
        <rect x={c.x} y={c.y} width={c.largeur} height={c.hauteur} class="image-absente" />
      {/if}
      <rect x={c.x} y={c.y} width={c.largeur} height={c.hauteur} class="prise-objet" />
    </g>
  {/each}

  {#each traces as t (t.lien.id)}
    <!-- Chaque câble se choisit seul, à la souris comme au clavier ; Ctrl+clic ou Ctrl+Entrée en ajoute un autre. -->
    <g
      class="lien"
      class:choisi={choisis.has(t.lien.id)}
      class:prevu={t.lien.statut === "prevu"}
      class:apercu-ajout={marques?.get(t.lien.id) === "ajout"}
      class:apercu-rebranche={marques?.get(t.lien.id) === "rebranche"}
      class:halo={aura?.has(t.lien.id)}
      class:alerte={alertes?.liens.has(t.lien.id)}
      class:chemin-critique={alertes?.chemins?.has(t.lien.id)}
      class:cable-mort={panne?.cables.has(t.lien.id)}
      class:chemin-trafic={trafic?.sens.has(t.lien.id)}
      class:secours={trafic?.secours.has(t.lien.id)}
      class:ecart-manquant={ecarts?.get(t.lien.id) === "manquant"}
      class:ecart-faux={ecarts?.get(t.lien.id) === "faux"}
      class:relie={survole !== null && (t.lien.a.equipement === survole || t.lien.b.equipement === survole)}
      class:vif={evidence?.liens.has(t.lien.id)}
      style="--epaisseur: {t.trait.epaisseur}px"
      onpointerenter={() => (survolLien = t.lien.id)}
      onpointerleave={() => {
        if (survolLien === t.lien.id) survolLien = null;
      }}
      data-id={t.lien.id}
      role="button"
      tabindex="0"
      aria-label={libelleDuCable(t.lien)}
      onkeydown={(e) => toucheSurObjet(e, t.lien.id)}
    >
      {#if estTrunk(schema, t.lien)}
        <!-- L'étiquette abrège une longue liste de VLAN : la liste entière se lit au survol du câble. -->
        <title>{texteTrunk(schema, t.lien)}</title>
      {/if}
      <!-- Le câble choisi, seul en surbrillance : un halo sous son trait (ses traits, pour un agrégat). -->
      {#if choisis.has(t.lien.id)}
        {#each t.brins ?? [t.trace] as brin, k (k)}
          <path class="halo-choisi" d={t.chemins?.[k] ?? cheminDe(brin)} style="stroke-width: {t.trait.epaisseur + 8}px" />
        {/each}
      {/if}
      <!-- Un trait par câble : ceux d'un agrégat se voient tous, sous leur cercle. -->
      {#each t.brins ?? [t.trace] as brin, k (k)}
        <path
          class="trait"
          d={t.chemins?.[k] ?? cheminDe(brin)}
          fill="none"
          stroke={t.trait.couleur}
          stroke-width={lecture ? Math.max(2, t.trait.epaisseur) : t.trait.epaisseur}
          stroke-dasharray={t.trait.tirets}
          stroke-linecap="round"
          stroke-linejoin="round"
        />
      {/each}
      {#if trafic?.sens.has(t.lien.id) && !panne?.cables.has(t.lien.id)}
        <!-- Le sens du trafic (58B) : des tirets qui avancent ; une flèche fixe quand rien ne doit bouger. -->
        {@const versB = trafic.sens.get(t.lien.id) === t.lien.b.equipement}
        {#each t.brins ?? [t.trace] as brin, k (k)}
          <path class="flux" class:inverse={!versB} d={t.chemins?.[k] ?? cheminDe(brin)} />
        {/each}
        <path class="fleche-trafic" d={flecheDuTrafic(t.trace, versB)} />
      {/if}
      {#if t.cercle}
        <g pointer-events="none">{@html dessinerMarque(t.cercle, t.trait.couleur)}</g>
      {/if}
      <!-- svelte-ignore a11y_no_static_element_interactions -->
      <path
        d={cheminDe(t.trace)}
        class="prise"
        style="stroke-width: {14 + ((t.brins?.length ?? 1) - 1) * 8}px"
        onpointerdown={(e) => appuiSurLien(e, t.lien.id)}
        ondblclick={(e) => ajouterPassage(e, t.lien.id, false)}
      />
      {#each simplifie ? [] : boutsDe(t.trace) as p, i (i)}
        <!-- svelte-ignore a11y_no_static_element_interactions -->
        <g class="bout" onpointerdown={(e) => detacher(e, t.lien.id, i === 0 ? "a" : "b")}>
          <title>Détacher ce bout du câble (puis cliquer l'équipement où le brancher)</title>
          <circle cx={p.x} cy={p.y} r="11" class="prise-bout" />
          <circle cx={p.x} cy={p.y} r="5" class="pastille-bout" stroke={t.trait.couleur} />
        </g>
      {/each}
      <!-- Les points de passage du câble choisi : ils se tirent, et un double-clic en retire un. -->
      {#if choisis.has(t.lien.id)}
        {#each t.lien.points as p, i (i)}
          <!-- svelte-ignore a11y_no_static_element_interactions -->
          <circle
            cx={p.x}
            cy={p.y}
            r="6"
            class="passage"
            onpointerdown={(e) => appuiSurPassage(e, t.lien.id, i, false)}
            ondblclick={(e) => retirerPassage(e, t.lien.id, i, false)}
          />
        {/each}
        {#if t.courbe && t.lien.points.length === 0 && !simplifie && !editeur.fige}
          {@const m = poigneeDeCourbure(t.trace)}
          <!-- svelte-ignore a11y_no_static_element_interactions -->
          <circle cx={m.x} cy={m.y} r={7 / camera.zoom} class="poignee-courbure" onpointerdown={(e) => appuiSurCourbure(e, t.lien.id, false, t.trace)}>
            <title>Faire glisser pour régler la courbure (Alt+flèches au clavier)</title>
          </circle>
        {/if}
      {/if}
    </g>
  {/each}

  {#each tracesRelations as t (t.relation.id)}
    <!-- svelte-ignore a11y_no_static_element_interactions -->
    <g
      class="relation"
      class:choisi={choisis.has(t.relation.id)}
      class:vif={evidence?.liens.has(t.relation.id)}
      style="--epaisseur: {t.trait.epaisseur}px"
      onpointerenter={() => (survolLien = t.relation.id)}
      onpointerleave={() => {
        if (survolLien === t.relation.id) survolLien = null;
      }}
    >
      <path
        d={cheminDe(t.trace)}
        fill="none"
        stroke={t.trait.couleur}
        stroke-width={t.trait.epaisseur}
        stroke-dasharray={t.trait.tirets}
        marker-end={t.fleche ? "url(#fleche-topologie)" : undefined}
      />
      <!-- svelte-ignore a11y_no_static_element_interactions -->
      <path
        d={cheminDe(t.trace)}
        class="prise"
        onpointerdown={(e) => appuiSurLien(e, t.relation.id)}
        ondblclick={(e) => ajouterPassage(e, t.relation.id, true)}
      />
      {#if choisis.has(t.relation.id)}
        {#each t.relation.points as p, i (i)}
          <!-- svelte-ignore a11y_no_static_element_interactions -->
          <circle
            cx={p.x}
            cy={p.y}
            r="6"
            class="passage"
            onpointerdown={(e) => appuiSurPassage(e, t.relation.id, i, true)}
            ondblclick={(e) => retirerPassage(e, t.relation.id, i, true)}
          />
        {/each}
        {#if t.courbe && t.relation.points.length === 0 && !editeur.fige}
          {@const m = poigneeDeCourbure(t.trace)}
          <!-- svelte-ignore a11y_no_static_element_interactions -->
          <circle cx={m.x} cy={m.y} r={7 / camera.zoom} class="poignee-courbure" onpointerdown={(e) => appuiSurCourbure(e, t.relation.id, true, t.trace)}>
            <title>Faire glisser pour régler la courbure (Alt+flèches au clavier)</title>
          </circle>
        {/if}
      {/if}
    </g>
  {/each}

  {#if etiquetteChoisie?.trace}
    <!-- Le câble (ou la relation) qui porte l'étiquette choisie garde un halo léger : on voit à qui elle est. -->
    <path d={cheminDe(etiquetteChoisie.trace)} class="halo-porteur" />
  {/if}
  {#if etiquetteChoisie?.ancre}
    <!-- L'étiquette déplacée, choisie : un fil la relie au point où elle s'accroche. -->
    <line
      x1={etiquetteChoisie.ancre.x}
      y1={etiquetteChoisie.ancre.y}
      x2={etiquetteChoisie.cx}
      y2={etiquetteChoisie.cy}
      class="attache"
    />
    <circle cx={etiquetteChoisie.ancre.x} cy={etiquetteChoisie.ancre.y} r={3 / camera.zoom} class="point-attache" />
  {/if}

  <g class="etiquettes" class:prenables={etiquettesPrenables}>
    {#each etiquettes as e, i (e.id && e.cle ? `${e.id}|${e.cle}` : i)}
      {@const cible = cibleDe(e)}
      {#if cible}
        <g
          class="etiquette"
          class:vif={e.id !== undefined && evidence?.liens.has(e.id) && !duFaisceau(e)}
          class:remplacee={remplacees.has(`${e.id}|${e.cle}`)}
          class:choisie={memeCible(etiquette, cible)}
          data-etiquette="{e.id}|{e.cle}"
          role="button"
          tabindex={choisis.has(cible.id) || memeCible(etiquette, cible) ? 0 : -1}
          aria-label="Étiquette « {e.titre ?? e.texte} » : glisser pour la déplacer"
          onpointerdown={(ev) => appuiSurEtiquette(ev, cible)}
          onkeydown={(ev) => toucheSurEtiquette(ev, cible)}
        >
          {@html dessinerEtiquette(e)}
        </g>
      {:else}
        <g class="etiquette" class:vif={e.id !== undefined && evidence?.liens.has(e.id) && !duFaisceau(e)}>{@html dessinerEtiquette(e)}</g>
      {/if}
    {/each}
  </g>
  <!-- Le détail de ce qui est en évidence : il paraît sans rien déplacer, et ne se prend pas à la main. -->
  {#if etiquettesDeDetail.length > 0}
    <g class="etiquettes detail" aria-hidden="true">
      {#each etiquettesDeDetail as e (`${e.id}|${e.cle}`)}
        <g class="etiquette vif">{@html dessinerEtiquette(e)}</g>
      {/each}
    </g>
  {/if}

  <!-- Les câbles vers une autre page (30A) : un clic mène à l'équipement d'en face. -->
  {#each editeur.renvois.filter((r) => !caches.has(r.equipement)) as r (`${r.lien.id}|${r.cle}`)}
    <!-- svelte-ignore a11y_click_events_have_key_events -->
    <g
      class="renvoi"
      class:choisi={r.liens.some((id) => choisis.has(id))}
      class:tire={geste?.genre === "renvoi" && geste.bouge && geste.cible.id === r.lien.id}
      data-renvoi={r.lien.id}
      role="link"
      tabindex="0"
      aria-label="{r.liens.length > 1 ? `${r.liens.length} câbles` : 'Câble'} vers la page « {r.page.nom} » : {r.liens.length > 1 ? r.detail : `${r.nomEquipement}${r.port ? `, port ${r.port}` : ''}`}. Entrée : y aller ; flèches : déplacer la pastille"
      onpointerdown={(ev) => appuiSurRenvoi(ev, r)}
      onclick={() => suivreRenvoi(r)}
      onkeydown={(ev) => toucheSurRenvoi(ev, r)}
    >
      <title>Aller à la page « {r.page.nom} », sur {r.liens.length > 1 ? r.detail : r.nomEquipement} ; glisser pour déplacer la pastille</title>
      {@html dessinerRenvoi(r)}
    </g>
  {/each}

  {#if panne}
    {#each visibles as e (e.id)}
      {#if panne.pannes.has(e.id)}
        {@const b = boiteDe(e, 0)}
        <path class="croix-panne" data-croix={e.id} d="M{b.x0 - 4} {b.y0 - 4}L{b.x1 + 4} {b.y1 + 4}M{b.x1 + 4} {b.y0 - 4}L{b.x0 - 4} {b.y1 + 4}" />
      {/if}
    {/each}
  {/if}
  {#if alertes?.cibles && alertes.cibles.size > 0}
    {#each visibles as e (e.id)}
      {#if alertes.cibles.has(e.id)}
        {@const b = boiteDe(e, 0)}
        <rect class="cible-critique" data-cible={e.id} x={b.x0 - 9} y={b.y0 - 9} width={b.x1 - b.x0 + 18} height={b.y1 - b.y0 + 18} rx="10" />
      {/if}
    {/each}
  {/if}
  {#if aura}
    {#each visibles as e (e.id)}
      {#if aura.has(e.id)}
        {@const b = boiteDe(e, 0)}
        <rect class="aura" data-aura={e.id} x={b.x0 - 14} y={b.y0 - 14} width={b.x1 - b.x0 + 28} height={b.y1 - b.y0 + 28} rx="14" />
      {/if}
    {/each}
  {/if}
  {#if anciennesPlaces}
    {#each visibles as e (e.id)}
      {@const ancienne = anciennesPlaces.get(e.id)}
      {#if ancienne}
        {@const b = boiteDe(e, 0)}
        <rect
          class="ancienne-place"
          data-ancienne-place={e.id}
          x={b.x0 - 6 + ancienne.x - e.position.x}
          y={b.y0 - 6 + ancienne.y - e.position.y}
          width={b.x1 - b.x0 + 12}
          height={b.y1 - b.y0 + 12}
          rx="8"
          pointer-events="none"
        />
      {/if}
    {/each}
  {/if}
  {#each visibles as e (e.id)}
    {@const def = definition(e.type)}
    {@const couleur = couleurDe(e)}
    {@const adresse = affichage.adresses ? adresseAffichee(e) : ""}
    {@const fautive = alertes?.adresses.get(e.id)}
    {@const b = boiteDe(e, 0)}
    {@const relief = reliefDe(e.id)}
    <g
      class="equipement"
      class:choisi={choisis.has(e.id)}
      class:verrouille={e.verrou}
      class:estompe={trouves !== null && !trouves.has(e.id)}
      class:vif={evidence?.nets.has(e.id)}
      class:designe={aura?.has(e.id)}
      class:depart={tirage?.depart === e.id}
      class:cible={cibleDuTirage?.id === e.id}
      class:en-panne={panne?.pannes.has(e.id)}
      class:relais={trafic?.relais.has(e.id)}
      class:coupe={panne?.coupes.has(e.id)}
      class:ecart-manquant={ecarts?.get(e.id) === "manquant"}
      class:ecart-faux={ecarts?.get(e.id) === "faux"}
      data-id={e.id}
      role="button"
      tabindex="0"
      aria-label="{e.nom}, {def.nom}{adresse ? `, ${adresse}` : ''}{e.verrou ? ', verrouillé' : ''}"
      class:en-saisie={edition?.equipement && edition.id === e.id}
      onpointerdown={(ev) => appuiSurObjet(ev, e.id)}
      ondblclick={() => renommerSurLePlan(e.id)}
      oncontextmenu={(ev) => clicDroitSurEquipement(ev, e.id)}
      onpointerenter={() => (survole = e.id)}
      onpointerleave={() => (survole = null)}
      onkeydown={(ev) => {
        if (ev.key === "F2" && ev.target === ev.currentTarget) {
          ev.preventDefault();
          ev.stopPropagation();
          renommerSurLePlan(e.id);
        } else toucheSurObjet(ev, e.id);
      }}
    >
      <title>{e.nom} — {def.nom}{e.verrou ? " (verrouillé)" : ""}</title>
      <rect
        x={b.x0 - 6}
        y={b.y0 - 6}
        width={b.x1 - b.x0 + 12}
        height={b.y1 - b.y0 + 12}
        rx="8"
        class="pave"
        class:prevu={e.statut === "prevu"}
        class:apercu-ajout={marques?.get(e.id) === "ajout"}
      />
      <g
        class="icone"
        class:leve={relief === "releve"}
        class:effleure={relief === "effleure"}
        data-relief={relief}
        filter="url(#{relief})"
        opacity={e.statut === "hors-service" ? 0.45 : e.statut === "prevu" ? 0.55 : 1}
        pointer-events="none"
      >
        <g transform="translate({e.position.x - coteDe(e) / 2} {e.position.y - coteDe(e) / 2}) scale({coteDe(e) / 64})">
          {@html illustration(def.icone, couleur)}
        </g>
      </g>
      {#if e.membres.length > 1}
        <rect x={b.x1 - 16} y={b.y0 - 10} width="24" height="15" rx="7.5" class="badge" stroke={couleur} />
        <text x={b.x1 - 4} y={b.y0 + 1} class="texte-badge" fill={couleur}>×{e.membres.length}</text>
      {/if}
      {#if e.statut === "maintenance"}
        <circle cx={b.x0} cy={b.y0} r="6" fill={COULEUR_MAINTENANCE} class="pastille-statut" />
      {/if}
      <!-- svelte-ignore a11y_no_static_element_interactions -->
      <g
        class="bloc-nom"
        class:prenable={etiquettesPrenables && ((choisis.has(e.id) && choisis.size === 1) || memeCible(etiquette, { genre: "equipement", id: e.id }))}
        data-bloc={e.id}
        transform={transformeDuBloc(e, affichage.adresses) || undefined}
        onpointerdown={(ev) => appuiSurBloc(ev, e)}
      >
        <text x={e.position.x} y={ligneDuNom(b, 0)} class="nom">{e.nom}{e.statut === "hors-service" ? " (hors service)" : e.statut === "prevu" ? " (prévu)" : ""}</text>
        {#if adresse}
          <text x={e.position.x} y={ligneDuNom(b, 1)} class="adresse" class:fautive={fautive !== undefined && fautive.split("/")[0] === adresse.split("/")[0]}>{adresse}</text>
        {/if}
        {#if fautive !== undefined && !(adresse && fautive.split("/")[0] === adresse.split("/")[0])}
          <text x={e.position.x} y={ligneDuNom(b, 1) + (adresse ? 14 : 0)} class="adresse fautive" data-alerte={e.id}>{fautive}</text>
        {/if}
        {#if trafic?.relais.has(e.id)}
          <text x={e.position.x} y={ligneDuNom(b, 1) + (adresse ? 14 : 0)} class="note-trafic" data-relais={e.id}>prend le relais</text>
        {:else if trafic && panne?.coupes.has(e.id)}
          <text x={e.position.x} y={ligneDuNom(b, 1) + (adresse ? 14 : 0)} class="note-trafic sans-chemin" data-sans-chemin={e.id}>plus de chemin</text>
        {/if}
      </g>
      {#if e.replie}
        <text x={b.x1 + 2} y={b.y0 + 8} class="replie">+</text>
      {/if}
      {#if choisis.has(e.id)}
        {@const c = cadreDe(e)}
        <!-- Choisi, l'équipement se soulève (53G). Ce cadre ne sert qu'en contraste élevé, où le système retire les filtres. -->
        <rect x={c.x0} y={c.y0} width={c.x1 - c.x0} height={c.y1 - c.y0} rx="9" class="cadre-objet secours" />
      {/if}
      {#if !simplifie && !e.verrou && def.ports.length + e.interfaces.length > 0}
        <!-- svelte-ignore a11y_no_static_element_interactions -->
        <circle
          cx={b.x1 + 4}
          cy={(b.y0 + b.y1) / 2}
          r="7"
          class="poignee"
          onpointerdown={(ev) => appuiSurPoignee(ev, e)}
        >
          <title>Glisser vers un autre équipement pour le connecter</title>
        </circle>
      {/if}
    </g>
  {/each}

  {#each autresAnnotations as n (n.id)}
    <g
      class="annotation"
      class:choisi={choisis.has(n.id)}
      class:en-saisie={edition?.id === n.id}
      data-id={n.id}
      role="button"
      tabindex="0"
      aria-label="{n.forme === 'texte' ? 'Texte' : n.forme === 'fleche' ? 'Flèche' : 'Note'} : {n.texte.split('\n')[0] || 'vide'}"
      onpointerdown={(ev) => appuiSurObjet(ev, n.id)}
      ondblclick={() => modifierTexte(n)}
      onkeydown={(ev) => toucheSurObjet(ev, n.id)}
    >
      {@html dessinerAnnotation(n.texte || n.forme ? n : { ...n, texte: "Annotation" })}
      {#if !n.forme && n.replie}
        <!-- Une note repliée (57B) : son texte revient au survol et au clavier, à côté de la pastille. -->
        <g class="note-depliee" aria-hidden="true">{@html dessinerAnnotation({ ...n, replie: undefined, position: { x: n.position.x + 28, y: n.position.y } })}</g>
      {/if}
      {#if n.forme === "fleche"}
        {@const vers = n.vers ?? { x: n.position.x + 120, y: n.position.y }}
        <line x1={n.position.x} y1={n.position.y} x2={vers.x} y2={vers.y} class="prise-fleche" />
      {:else}
        {@const c = cadreAnnotation(n)}
        <rect x={c.x} y={c.y} width={c.largeur} height={c.hauteur} class="prise-note" />
        {#if !n.forme && !editeur.fige && outil === "choisir"}
          <!-- Un clic sur la barre replie la note en pastille ; un clic sur la pastille la rouvre. -->
          <!-- svelte-ignore a11y_click_events_have_key_events, a11y_no_static_element_interactions -->
          <rect x={c.x} y={c.y} width={n.replie ? c.largeur : 8} height={c.hauteur} class="prise-barre" onpointerdown={() => (placeAuClic = { ...n.position })} onclick={() => replierNote(n)}>
            <title>{n.replie ? "Rouvrir la note" : "Replier la note en pastille"}</title>
          </rect>
        {/if}
      {/if}
    </g>
  {/each}

  {#each schema.annotations.filter((n) => choisis.has(n.id)) as n (n.id)}
    {#if n.forme === "fleche"}
      {@const vers = n.vers ?? { x: n.position.x + 120, y: n.position.y }}
      {#each [["position", n.position], ["vers", vers]] as const as [bout, p] (bout)}
        <!-- svelte-ignore a11y_no_static_element_interactions -->
        <circle cx={p.x} cy={p.y} r="6" class="passage" onpointerdown={(e) => appuiSurPointe(e, n.id, bout)}>
          <title>Faire glisser pour déplacer {bout === "vers" ? "la pointe" : "le départ"} de la flèche</title>
        </circle>
      {/each}
    {:else}
      {@const c = cadreAnnotation(n)}
      <rect x={c.x - 4} y={c.y - 4} width={c.largeur + 8} height={c.hauteur + 8} rx="6" class="cadre-choisi" />
      {#if n.forme === "texte" && edition?.id !== n.id}
        <!-- Texte libre choisi (11A) : cadre en tirets, repères de coin, et une poignée pour le saisir. -->
        {#each [[c.x - 4, c.y - 4], [c.x + c.largeur + 4, c.y - 4], [c.x - 4, c.y + c.hauteur + 4], [c.x + c.largeur + 4, c.y + c.hauteur + 4]] as [x = 0, y = 0], k (k)}
          <rect x={x - 3.5} y={y - 3.5} width="7" height="7" class="coin-texte" />
        {/each}
        {@const px = c.x + c.largeur / 2}
        {@const py = c.y - 21}
        <!-- svelte-ignore a11y_no_static_element_interactions -->
        <g class="poignee-texte" onpointerdown={(e) => appuiSurObjet(e, n.id)}>
          <title>Faire glisser pour déplacer le texte (ou les flèches du clavier)</title>
          <circle cx={px} cy={py} r="11" />
          <path d="M{px} {py - 7}v14M{px - 7} {py}h14M{px} {py - 7}l-3 3M{px} {py - 7}l3 3M{px} {py + 7}l-3 -3M{px} {py + 7}l3 -3M{px - 7} {py}l3 -3M{px - 7} {py}l3 3M{px + 7} {py}l-3 -3M{px + 7} {py}l-3 3" />
        </g>
      {/if}
      {#if estFond(n)}
        <!-- L'image de fond choisie : ce qu'elle est, et son opacité, en haut à gauche (37C). -->
        {@const z = 1 / camera.zoom}
        {@const texte = `Image de fond · ${Math.round((n.opacite ?? 1) * 100)} %${n.libre === true ? "" : " · verrouillée"}`}
        <g transform="translate({c.x} {c.y - 4 - 22 * z}) scale({z})" class="pastille-fond" aria-hidden="true">
          <rect width={texte.length * 6.6 + 18} height="20" rx="10" />
          <text x="9" y="14">{texte}</text>
        </g>
      {/if}
      {#if seRedimensionne(n)}
        {@const cote = 11 / camera.zoom}
        {#each POIGNEES as p (p.poignee)}
          <!-- svelte-ignore a11y_no_static_element_interactions -->
          <rect
            x={c.x + p.u * c.largeur - cote / 2}
            y={c.y + p.v * c.hauteur - cote / 2}
            width={cote}
            height={cote}
            class="poignee-taille"
            style="cursor: {p.curseur}"
            onpointerdown={(e) => appuiSurTaille(e, n.id, p.poignee, true)}
          >
            <title>{estImage(n) ? "Faire glisser pour redimensionner l'image (par un coin, elle garde sa proportion ; Alt : libre)" : estForme(n) ? "Faire glisser pour redimensionner la forme" : "Faire glisser pour redimensionner la zone"}</title>
          </rect>
        {/each}
      {/if}
    {/if}
  {/each}

  {#if etiquetteChoisie}
    {@const v = etiquetteChoisie}
    {@const z = 1 / camera.zoom}
    {@const haut = v.cy - v.h / 2 - 4}
    {@const p = haut - 20 * z}
    {#if geste?.genre === "rotation"}
      <!-- Pendant le geste : les crans de 15°, et l'angle en clair. -->
      {@const rayon = Math.hypot(v.l / 2, v.h / 2) + 30 * z}
      <g class="crans" aria-hidden="true">
        {#each Array.from({ length: 180 / CRAN + 1 }, (_, k) => -90 + k * CRAN) as a (a)}
          {@const r = ((a - 90) * Math.PI) / 180}
          <line
            x1={v.cx + Math.cos(r) * rayon}
            y1={v.cy + Math.sin(r) * rayon}
            x2={v.cx + Math.cos(r) * (rayon + (a === v.angle ? 12 : 7) * z)}
            y2={v.cy + Math.sin(r) * (rayon + (a === v.angle ? 12 : 7) * z)}
            class:atteint={a === v.angle}
          />
        {/each}
        <g transform="translate({v.cx} {v.cy - rayon - 26 * z}) scale({z})" class="bulle-angle">
          <rect x="-24" y="-11" width="48" height="22" rx="11" />
          <text y="4">{v.angle.toLocaleString("fr-FR").replace("-", "−")}°</text>
        </g>
      </g>
    {/if}
    <g transform="rotate({v.angle} {v.cx} {v.cy})" class="etiquette-choisie">
      <rect
        x={v.cx - v.l / 2 - 4}
        y={v.cy - v.h / 2 - 4}
        width={v.l + 8}
        height={v.h + 8}
        rx={etiquette?.genre === "equipement" ? 6 : (v.h + 8) / 2}
        class="cadre-choisi"
      />
      <!-- Un renvoi se déplace sans pivoter : pas de poignée. -->
      {#if etiquette?.genre !== "renvoi"}
        <line x1={v.cx} y1={haut} x2={v.cx} y2={p + 9 * z} class="tige" />
        <!-- svelte-ignore a11y_no_static_element_interactions -->
        <g class="poignee-rotation" onpointerdown={appuiSurRotation} ondblclick={aPlat}>
          <title>Faire pivoter par crans de 15° (Alt : au degré près ; R au clavier) ; double-clic : à plat</title>
          <circle cx={v.cx} cy={p} r={9 * z} />
          <path
            transform="translate({v.cx} {p}) scale({z})"
            d="M3.6 -2.6A4.4 4.4 0 1 0 4.4 1.2M4.2 -5.6v3.2h-3.2"
          />
        </g>
      {/if}
    </g>
  {/if}

  {#if guides}
    {#if guides.x !== null}
      <line x1={guides.x} y1={camera.y} x2={guides.x} y2={camera.y + hauteur / camera.zoom} class="guide" />
    {/if}
    {#if guides.y !== null}
      <line x1={camera.x} y1={guides.y} x2={camera.x + largeur / camera.zoom} y2={guides.y} class="guide" />
    {/if}
  {/if}

  {#if rectangle}
    <rect x={rectangle.x} y={rectangle.y} width={rectangle.l} height={rectangle.h} class="rectangle" />
  {/if}
  {#if fil}
    <line x1={fil.de.x} y1={fil.de.y} x2={fil.vers.x} y2={fil.vers.y} class="fil" class:accroche={fil.accroche} />
    {#if fil.accroche}
      <circle cx={fil.vers.x} cy={fil.vers.y} r={5 / camera.zoom} class="accroche-du-fil" />
    {/if}
  {/if}
  {#if cableEnMain}
    <g class="cable-en-main" pointer-events="none">
      {#if cableEnMain.depart}
        <line
          x1={cableEnMain.depart.x}
          y1={cableEnMain.depart.y}
          x2={cableEnMain.bout.x}
          y2={cableEnMain.bout.y}
          stroke={cableEnMain.trait.couleur}
          stroke-width={cableEnMain.trait.epaisseur}
          stroke-dasharray={cableEnMain.trait.tirets}
          stroke-linecap="round"
        />
      {/if}
      <rect x={cableEnMain.bout.x - 5} y={cableEnMain.bout.y - 7} width="10" height="14" rx="2" class="prise-cable" stroke={cableEnMain.trait.couleur} />
    </g>
  {/if}
  {#if deplaces}
    <g class="deplaces" pointer-events="none" aria-hidden="true">
      {#each deplaces as [id, place] (id)}
        {@const e = parId.get(id)}
        {#if e}
          {@const cote = coteDe(e)}
          <line x1={e.position.x} y1={e.position.y} x2={place.x} y2={place.y} />
          <rect data-deplace={id} x={place.x - cote / 2} y={place.y - cote / 2} width={cote} height={cote} rx="8"><title>{e.nom} irait ici</title></rect>
        {/if}
      {/each}
    </g>
  {/if}
  {#each reperes as r (r.objet)}
    {@const ou = placeDuRepere(r.objet)}
    {#if ou}
      <!-- svelte-ignore a11y_no_static_element_interactions : la carte du volet, qui dit la même chose, se joint au clavier -->
      <g
        class="repere {r.ton}"
        class:ouvre={onrepere !== undefined}
        data-repere={r.objet}
        pointer-events="visiblePainted"
        onpointerdown={(ev) => {
          if (!onrepere || ev.button !== 0) return;
          ev.stopPropagation();
          onrepere(r.objet);
        }}
      >
        <title>{r.titre}</title>
        <circle cx={ou.x} cy={ou.y} r="10" />
        <text x={ou.x} y={ou.y} dy="0.35em" text-anchor="middle">{r.numero}</text>
      </g>
    {/if}
  {/each}
</svg>

{#if panne}
  <div bind:this={bandeau} class="consigne-cable consigne-outil bandeau-panne" class:au-dessus-de-la-pilule={lecture} class:serree={placeDesConsignes.serree} style={styleDesConsignes}>
    <p role="status" data-bandeau-panne><b>Simulation.</b> {panne.resume}</p>
    {#if traficPropose && ontrafic}
      <button type="button" class="interrupteur" role="switch" aria-checked={trafic !== null} data-geste="trafic" title="Montrer par où passe le trafic, et qui prend le relais (T)" onclick={ontrafic}><span class="glissiere" aria-hidden="true"></span>Trafic</button>
    {/if}
  </div>
{:else if consigneCable}
  <div class="consigne-cable" role="status" class:serree={placeDesConsignes.serree} style={styleDesConsignes}>
    <Cable size={16} aria-hidden="true" />
    <span>{consigneCable}</span>
    <button type="button" class="bouton petit" onclick={() => (editeur.cable = null)}>Reposer (Échap)</button>
  </div>
{:else if consigneOutil}
  <p class="consigne-cable consigne-outil" role="status" class:serree={placeDesConsignes.serree} style={styleDesConsignes}>{consigneOutil}</p>
{/if}

{#if trafic}
  <!-- La légende du trafic (58A) : trois traits. En fenêtre étroite, le tiroir la porte. -->
  <ul class="legende-trafic" class:lecture data-legende-trafic aria-label="Légende du trafic">
    <li><svg viewBox="0 0 34 8" aria-hidden="true"><path class="chemin" d="M1 4H33" /></svg>Chemin vers l'extérieur</li>
    <li><svg viewBox="0 0 34 8" aria-hidden="true"><path class="secours" d="M1 4H33" /></svg>En secours, prêt</li>
    <li><svg viewBox="0 0 34 8" aria-hidden="true"><path class="coupe" d="M1 4H33" /></svg>Coupé</li>
  </ul>
{/if}

{#if edition}
  {@const ou = versEcran(edition.position)}
  <input
    bind:this={champTexte}
    class="texte-en-place"
    class:nom-en-place={edition.equipement}
    style="left: {ou.x}px; top: {ou.y}px; font-size: {Math.max(11, edition.taille * camera.zoom)}px"
    aria-label={edition.equipement ? "Nom de l'équipement" : edition.id === null ? "Texte à poser sur le plan" : "Texte"}
    placeholder={edition.id === null ? "Texte" : ""}
    maxlength="200"
    autocomplete="off"
    bind:value={edition.valeur}
    onkeydown={(e) => {
      // Entrée valide, Échap renonce ; aucune touche de la saisie ne touche le schéma.
      e.stopPropagation();
      if (e.key === "Enter") {
        e.preventDefault();
        validerTexte();
      } else if (e.key === "Escape") {
        e.preventDefault();
        annulerTexte();
      } else if (e.key === "Tab" && edition?.equipement) {
        e.preventDefault();
        nomSuivant(e.shiftKey);
      }
    }}
    onblur={validerTexte}
  />
{/if}

{#if bulle}
  {#key bulle.cle}
    {#if bulle.genre === "equipement"}
      {@const choisi = bulle.equipement}
      <Bulle
        objet={bulle.objet}
        libelle="Réglages de {choisi.nom}"
        auClavier={bulleAuClavier}
        onfermer={() => fermerBulle(choisi.id)}
      >
        <BulleEquipement
          {editeur}
          equipement={choisi}
          {ondupliquer}
          {onretirer}
          onavance={() => onavance?.()}
        />
      </Bulle>
    {:else}
      {@const retour = bulle.retour}
      <Bulle
        objet={bulle.objet}
        cotes={["dessous", "dessus", "droite", "gauche"]}
        libelle={bulle.groupe.cables.length > 1
          ? bulle.groupe.memePaire
            ? `Réglages des ${bulle.groupe.cables.length} câbles choisis entre ${bulle.groupe.a.nom} et ${bulle.groupe.b.nom}`
            : `Réglages des ${bulle.groupe.cables.length} câbles choisis`
          : `Réglages du câble entre ${bulle.groupe.a.nom} et ${bulle.groupe.b.nom}`}
        auClavier={bulleAuClavier}
        onfermer={() => fermerBulle(retour)}
      >
        <BulleCable {editeur} groupe={bulle.groupe} {onretirer} onavance={() => onavance?.()} />
      </Bulle>
    {/if}
  {/key}
{/if}

{#if bulleFlux}
  {#key bulleFlux.relation.id}
    <Bulle
      objet={bulleFlux.objet}
      cotes={["dessous", "droite", "gauche", "dessus"]}
      libelle="Nom et débit du flux de {bulleFlux.de} vers {bulleFlux.vers}"
      auClavier
      onfermer={() => (fluxNouveau = null)}
    >
      <BulleFlux {editeur} relation={bulleFlux.relation} de={bulleFlux.de} vers={bulleFlux.vers} onfini={() => (fluxNouveau = null)} />
    </Bulle>
  {/key}
{/if}

{#if menuPorts && editeur.cable}
  {@const cible = parId.get(menuPorts.equipement)}
  {#if cible}
    <!-- Le schéma entier : un port déjà pris par un câble vers une autre page n'est pas libre. -->
    <MenuPorts
      schema={editeur.schema}
      equipement={cible}
      x={menuPorts.x}
      y={menuPorts.y}
      sauf={editeur.cable.lien}
      titre={`Brancher sur ${cible.nom}`}
      onchoisir={brancher}
      onajouter={ajouterPortEtBrancher}
      onfermer={() => (menuPorts = null)}
    />
  {/if}
{/if}

{#if etiquette && etiquetteChoisie && !geste}
  {@const v = etiquetteChoisie}
  <!-- Juste sous l'étiquette, telle qu'elle est tournée : la poignée, au-dessus, reste libre. -->
  {@const r = (v.angle * Math.PI) / 180}
  {@const demiHauteur = Math.abs((v.l / 2) * Math.sin(r)) + Math.abs((v.h / 2) * Math.cos(r))}
  {@const bas = versEcran({ x: v.cx, y: v.cy + demiHauteur + 8 / camera.zoom })}
  {@const choisie = etiquette}
  <div
    class="barre-rapide a-cote barre-etiquette"
    style="left: {Math.max(100, Math.min(largeur - 100, bas.x))}px; top: {bas.y}px"
    role="toolbar"
    aria-label="Actions de l'étiquette « {v.texte} »"
  >
    <button
      type="button"
      class="bouton discret"
      data-action="remettre"
      disabled={!poseDe(editeur.schema, choisie)}
      title="Oublie sa position et son angle : elle retrouve sa place calculée"
      onclick={remettreEtiquette}
    >
      <Undo2 size={16} aria-hidden="true" /><span>Remettre à sa place</span>
    </button>
  </div>
{/if}

{#if barre}
  <div
    class="barre-rapide"
    class:a-cote={barre.genre === "lien"}
    bind:offsetWidth={largeurBarre}
    style="left: {Math.max(largeurBarre / 2 + 8, Math.min(largeur - largeurBarre / 2 - 8, barre.x))}px; top: {barre.y}px"
    role="toolbar"
    aria-label="Actions rapides"
  >
    {#if barre.genre === "equipement"}
      {@const choisi = barre.equipement}
      {#key choisi.id}
        <input
          class="champ nom-rapide"
          aria-label="Nom de l'équipement"
          value={choisi.nom}
          onchange={(e) => renommer(choisi, e.currentTarget)}
          onkeydown={(e) => {
            // Entrée valide (le changement part au départ du champ), Échap rétablit ;
            // dans les deux cas le plan reprend la main (Ctrl+Z y annule).
            if (e.key === "Escape") {
              e.preventDefault();
              e.currentTarget.value = choisi.nom;
            }
            if (e.key === "Enter" || e.key === "Escape") svg?.focus();
          }}
        />
      {/key}
      <!-- Le nom et Connecter (30C) : le reste est dans le volet, sous « ⋯ ». -->
      <button type="button" class="bouton discret connecter" data-action="connecter" title="Brancher un câble (puis choisir le port)" onclick={() => cableDepuis(choisi.id)}>
        <Cable size={16} aria-hidden="true" /> Connecter
      </button>
    {:else if barre.genre === "lien"}
      {@const lien = barre.lien}
      <select
        class="champ"
        aria-label="Type de câble"
        value={lien.support}
        onchange={(e) => {
          const id = lien.id;
          const support = e.currentTarget.value as Support;
          editeur.agir((s) => {
            const l = s.liens.find((x) => x.id === id);
            if (l) l.support = support;
          });
        }}
      >
        {#each SUPPORTS as x (x.valeur)}<option value={x.valeur}>{x.nom}</option>{/each}
      </select>
      {@const coude = estCoude(schema, lien)}
      <button
        type="button"
        class="bouton discret"
        aria-pressed={coude}
        aria-label="Câble coudé à angle droit"
        title={coude ? "Câble coudé : cliquer pour le tracer droit" : "Câble droit : cliquer pour le couder à angle droit"}
        onclick={() => {
          const id = lien.id;
          editeur.agir((s) => {
            const l = s.liens.find((x) => x.id === id);
            if (l) l.forme = coude ? "droite" : "coudee";
          });
        }}
      >
        <Spline size={16} aria-hidden="true" />
      </button>
    {:else if barre.genre === "annotation"}
      {@const note = barre.annotation}
      {#if estImage(note)}<span class="nombre-rapide">{note.fond ? "Image de fond" : "Image"}</span>{:else}
      <span class="couleurs-rapides" role="group" aria-label="Couleur">
        {#each COULEURS_ANNOTATION as c (c.valeur)}
          <button
            type="button"
            class="pastille-couleur"
            class:choisie={note.couleur === c.valeur}
            style="background: {c.valeur}"
            aria-label={c.nom}
            aria-pressed={note.couleur === c.valeur}
            title={c.nom}
            onclick={() => modifierAnnotation(note.id, (n) => (n.couleur = c.valeur))}
          ></button>
        {/each}
      </span>{/if}
    {:else}
      <span class="nombre-rapide">{editeur.groupement.unSeul ? `Groupe de ${barre.nombre} éléments` : `${barre.nombre} éléments`}</span>
      {#if editeur.groupement.peutGrouper}
        <button type="button" class="bouton discret" title="Grouper (Ctrl+G) : les éléments choisis se manipulent ensemble" aria-label="Grouper" onclick={() => editeur.grouper()}>
          <Group size={16} aria-hidden="true" />
        </button>
      {/if}
      {#if editeur.groupement.peutDegrouper}
        <button type="button" class="bouton discret" title="Dégrouper (Ctrl+Maj+G)" aria-label="Dégrouper" onclick={() => editeur.degrouper()}>
          <Ungroup size={16} aria-hidden="true" />
        </button>
      {/if}
      {#if barre.equipements >= 2}
        <span class="ancre-aligner">
          <button
            type="button"
            class="bouton discret"
            aria-label="Aligner ou répartir"
            aria-haspopup="menu"
            aria-expanded={menuAligner}
            title="Aligner ou répartir les équipements choisis"
            onclick={() => (menuAligner = !menuAligner)}
          >
            <AlignStartVertical size={16} aria-hidden="true" />
          </button>
          {#if menuAligner}
            <div class="menu-aligner" role="menu" aria-label="Aligner">
              {#each ALIGNEMENTS as a (a.valeur)}
                <button type="button" role="menuitem" onclick={() => alignerSelection(a.valeur)}>{a.nom}</button>
              {/each}
              <button type="button" role="menuitem" disabled={barre.equipements < 3} onclick={() => alignerSelection("repartir-x")}>
                <AlignHorizontalDistributeCenter size={14} aria-hidden="true" /> Répartir en largeur
              </button>
              <button type="button" role="menuitem" disabled={barre.equipements < 3} onclick={() => alignerSelection("repartir-y")}>
                <AlignVerticalDistributeCenter size={14} aria-hidden="true" /> Répartir en hauteur
              </button>
            </div>
          {/if}
        </span>
      {/if}
    {/if}
    {#if barre.genre === "plusieurs" && barre.equipements > 0}
      <button type="button" class="bouton discret" title="Copier (Ctrl+C), puis Ctrl+V pour coller, ici ou dans un autre schéma" aria-label="Copier" onclick={oncopier}>
        <Copy size={16} aria-hidden="true" />
      </button>
      <button type="button" class="bouton discret" title="Dupliquer (Ctrl+D)" aria-label="Dupliquer" onclick={ondupliquer}>
        <CopyPlus size={16} aria-hidden="true" />
      </button>
    {/if}
    {#if barre.genre !== "equipement"}
      <button type="button" class="bouton discret danger" title="Supprimer (Suppr) ; Ctrl+Z annule" aria-label="Supprimer" onclick={onretirer}>
        <Trash2 size={16} aria-hidden="true" />
      </button>
    {/if}
  </div>
{/if}

{#if miniCarte && etendue && !simplifie && !lecture}
  <!-- Aide au pointeur : le clavier a les flèches, + − et 0. -->
  <svg
    bind:this={carte}
    class="mini-carte"
    aria-hidden="true"
    viewBox="{etendue.x} {etendue.y} {etendue.largeur} {etendue.hauteur}"
    preserveAspectRatio="xMidYMid meet"
    onpointerdown={appuiSurCarte}
    onpointermove={(e) => {
      if (carteFigee) centrerSur(e);
    }}
    onpointerup={() => (carteFigee = null)}
    onpointercancel={() => (carteFigee = null)}
    onwheel={molette}
  >
    <title>Mini-carte : cliquez ou faites glisser pour vous déplacer</title>
    {#each schema.groupes as g (g.id)}
      <rect x={g.position.x} y={g.position.y} width={g.taille.largeur} height={g.taille.hauteur} class="carte-groupe" vector-effect="non-scaling-stroke" />
    {/each}
    {#each schema.equipements as e (e.id)}
      {#if !caches.has(e.id)}
        <rect x={e.position.x - coteDe(e) / 2} y={e.position.y - coteDe(e) / 2} width={coteDe(e)} height={coteDe(e)} rx="8" fill={couleurDe(e)} />
      {/if}
    {/each}
    <rect
      x={camera.x}
      y={camera.y}
      width={largeur / camera.zoom}
      height={hauteur / camera.zoom}
      class="carte-champ"
      vector-effect="non-scaling-stroke"
    />
  </svg>
{/if}

<style>
  .canevas {
    display: block;
    width: 100%;
    height: 100%;
    background: var(--surface);
    font-family: var(--police);
    touch-action: none;
    user-select: none;
    cursor: default;
  }

  /* Le plan qui a la main après un clic : pas de contour (le moteur en met un aux SVG) ; au clavier, si. */
  .canevas:focus {
    outline: none;
  }

  .canevas:focus-visible {
    outline: 2px solid var(--focus);
    outline-offset: -2px;
  }

  .canevas.main,
  .canevas.main * {
    cursor: grab;
  }

  .canevas.deplacement,
  .canevas.deplacement * {
    cursor: grabbing;
  }

  .canevas.cable,
  .canevas.pose,
  .canevas.pose * {
    cursor: crosshair;
  }

  .canevas.texte,
  .canevas.texte * {
    cursor: text;
  }

  .canevas.effacer .equipement,
  .canevas.effacer .annotation,
  .canevas.effacer .prise,
  .canevas.effacer .nom-groupe {
    cursor: not-allowed;
  }

  .canevas.effacer .equipement:hover .pave {
    fill: var(--retard);
    fill-opacity: 0.12;
    stroke: var(--retard);
    stroke-width: 2;
  }

  .canevas.effacer .lien:hover .trait {
    filter: drop-shadow(0 0 3px var(--retard));
  }

  /* Le clavier : l'objet qui a la main se voit, sans dépendre du contour par défaut du moteur. */
  .equipement,
  .lien,
  .annotation {
    outline: none;
  }

  .equipement:focus-visible .pave {
    stroke: var(--focus);
    stroke-width: 2.5;
    stroke-dasharray: 3 3;
  }

  .lien:focus-visible .prise {
    stroke: var(--focus);
    stroke-opacity: 0.3;
  }

  /* Une annotation choisie a déjà son cadre : le repère du clavier ne s'y ajoute pas. */
  .annotation:not(.choisi):focus-visible .prise-note,
  .annotation:not(.choisi):focus-visible .prise-fleche,
  .annotation:not(.choisi):focus-visible .prise-zone {
    stroke: var(--focus);
    stroke-opacity: 0.45;
    stroke-width: 3;
  }

  /* L'équipement d'où part le câble commencé. */
  .equipement.depart .pave {
    fill: var(--focus);
    fill-opacity: 0.15;
    stroke: var(--focus);
    stroke-width: 2.5;
  }

  /* La cible d'une relation en cours (53E) : un halo à la couleur d'accent, où le fil s'accroche. */
  .equipement.cible .pave {
    fill: var(--principale);
    fill-opacity: 0.16;
    stroke: var(--principale);
    stroke-width: 2.5;
  }

  /* En présentation (53B), le haut est au cartouche : le bandeau de la simulation se pose au-dessus de la pilule. */
  /* Le trafic (58A) : le chemin vers l'extérieur, le secours prêt ; un câble mort reste rouge. */
  .lien.chemin-trafic:not(.cable-mort) > .trait {
    stroke: var(--succes);
    stroke-width: calc(var(--epaisseur) + 0.8px);
    opacity: 1;
  }

  .lien.secours:not(.cable-mort) > .trait {
    stroke: var(--texte-secondaire);
    stroke-dasharray: 2 7;
    opacity: 0.75;
  }

  /* Le mouvement (58B) : de fins tirets avancent vers l'extérieur ; l'ancien chemin s'éteint, le nouveau s'allume. */
  .canevas.trafic-montre .lien > .trait {
    transition:
      stroke 200ms ease,
      stroke-width 200ms ease;
  }

  .flux {
    fill: none;
    stroke: var(--surface);
    stroke-width: 2px;
    stroke-dasharray: 3 13;
    stroke-linecap: round;
    pointer-events: none;
    animation: flux-du-trafic 1.4s linear infinite;
  }

  .flux.inverse {
    animation-direction: reverse;
  }

  .fleche-trafic {
    display: none;
    fill: var(--succes);
    stroke: var(--surface);
    stroke-width: 1px;
    pointer-events: none;
  }

  /* Plan chargé : les tirets s'arrêtent, les flèches donnent le sens. */
  .canevas.trafic-fige .flux {
    display: none;
  }

  .canevas.trafic-fige .fleche-trafic {
    display: inline;
  }

  /* Le câble qui tombe bat deux fois, puis reste rouge, immobile. */
  .lien.cable-mort > .trait {
    animation: battement-de-panne 0.6s ease-in-out 2;
  }

  @keyframes flux-du-trafic {
    to {
      stroke-dashoffset: -16;
    }
  }

  @keyframes battement-de-panne {
    50% {
      opacity: 0.25;
    }
  }

  @media (prefers-reduced-motion: reduce) {
    .canevas.trafic-montre .lien > .trait {
      transition: none;
    }

    .flux {
      display: none;
      animation: none;
    }

    .fleche-trafic {
      display: inline;
    }

    .lien.cable-mort > .trait {
      animation: none;
    }
  }

  .equipement.relais .nom {
    fill: var(--succes);
  }

  .note-trafic {
    font-size: 11.5px;
    font-weight: 700;
    text-anchor: middle;
    pointer-events: none;
    fill: var(--succes);
    paint-order: stroke;
    stroke: var(--fond, var(--surface));
    stroke-width: 3px;
    stroke-linejoin: round;
  }

  .note-trafic.sans-chemin {
    fill: var(--texte);
    font-weight: 600;
  }

  .bandeau-panne p {
    margin: 0;
  }

  .interrupteur {
    display: inline-flex;
    flex: none;
    align-items: center;
    gap: 7px;
    padding: 3px 6px;
    border: 0;
    border-radius: var(--rayon);
    background: none;
    color: var(--texte);
    font: inherit;
    font-weight: 600;
    cursor: pointer;
  }

  .interrupteur:focus-visible {
    outline: 2px solid var(--focus);
    outline-offset: 1px;
  }

  .interrupteur .glissiere {
    position: relative;
    width: 30px;
    height: 17px;
    border-radius: 9px;
    background: var(--bordure);
  }

  .interrupteur .glissiere::after {
    position: absolute;
    top: 2px;
    left: 2px;
    width: 13px;
    height: 13px;
    border-radius: 50%;
    background: var(--surface);
    content: "";
  }

  .interrupteur[aria-checked="true"] .glissiere {
    background: var(--succes);
  }

  .interrupteur[aria-checked="true"] .glissiere::after {
    left: 15px;
  }

  .legende-trafic {
    position: absolute;
    bottom: 68px;
    left: 12px;
    z-index: 2;
    display: flex;
    flex-direction: column;
    gap: 4px;
    margin: 0;
    padding: 8px 11px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    background: var(--surface);
    color: var(--texte);
    font-size: 12px;
    list-style: none;
    pointer-events: none;
  }

  .legende-trafic li {
    display: flex;
    align-items: center;
    gap: 8px;
  }

  .legende-trafic svg {
    flex: none;
    width: 34px;
    height: 8px;
  }

  .legende-trafic path {
    fill: none;
    stroke-width: 2.4;
  }

  .legende-trafic .chemin {
    stroke: var(--succes);
  }

  .legende-trafic .secours {
    stroke: var(--texte-secondaire);
    stroke-dasharray: 2 7;
  }

  .legende-trafic .coupe {
    stroke: var(--retard);
    stroke-dasharray: 5 6;
  }

  @media (max-width: 720px) {
    .legende-trafic {
      display: none;
    }
  }

  .consigne-cable.au-dessus-de-la-pilule {
    top: auto;
    bottom: 64px;
  }

  .consigne-outil {
    margin: 0 auto;
    padding: 6px 12px;
    border-color: var(--bordure);
    color: var(--texte);
  }

  .texte-en-place {
    position: absolute;
    z-index: 4;
    min-width: 90px;
    max-width: calc(100% - 16px);
    padding: 0 4px;
    margin: -1px 0 0 -5px;
    border: 1.5px dashed var(--focus);
    border-radius: 5px;
    background: var(--surface);
    color: var(--texte);
    font-family: var(--police);
    font-weight: 600;
    line-height: 1.3;
    field-sizing: content;
  }

  .texte-en-place.nom-en-place {
    transform: translateX(-50%);
    margin-left: 0;
    text-align: center;
  }

  .texte-en-place:focus-visible {
    outline: none;
    border-style: solid;
  }

  /* Le texte en cours de saisie : le champ le remplace. */
  .annotation.en-saisie {
    visibility: hidden;
  }

  /* Cadre de l'objet choisi (11A, 12) : un contour, qui prend aussi le nom et l'adresse. */
  .cadre-objet {
    fill: none;
    stroke: var(--focus);
    stroke-width: 2.2;
    pointer-events: none;
  }

  .coin-texte {
    fill: var(--surface);
    stroke: var(--focus);
    stroke-width: 1.5;
    pointer-events: none;
  }

  .poignee-texte {
    cursor: move;
  }

  .poignee-texte circle {
    fill: transparent;
  }

  .poignee-texte path {
    fill: none;
    stroke: var(--focus);
    stroke-width: 1.6;
    stroke-linecap: round;
  }

  .equipement.estompe {
    opacity: 0.25;
  }

  .canevas.cable .equipement {
    cursor: copy;
  }

  .canevas.cable .equipement:hover .pave {
    fill: var(--focus);
    fill-opacity: 0.15;
    stroke: var(--focus);
    stroke-width: 2.5;
  }

  .bout {
    cursor: grab;
    opacity: 0;
  }

  .lien:hover .bout,
  .lien.choisi .bout {
    opacity: 1;
  }

  .canevas.cable .bout {
    display: none;
  }

  .prise-bout {
    fill: transparent;
  }

  .pastille-bout {
    fill: var(--surface);
    stroke-width: 2.5;
  }

  .prise-cable {
    fill: var(--surface);
    stroke-width: 2;
  }

  .consigne-cable {
    position: absolute;
    top: 10px;
    /* Centrée sans « left: 50% », qui ne lui laissait que la moitié de la largeur : en fenêtre étroite, elle s'étirait en
       hauteur. À côté du tiroir ouvert par-dessus le plan, pas dessous (`placerLesConsignes`). */
    right: calc(12px + var(--droite));
    left: 12px;
    z-index: 3;
    display: flex;
    align-items: center;
    gap: 8px;
    width: fit-content;
    max-width: calc(100% - 24px - var(--droite));
    margin: 0 auto;
    padding: 6px 8px 6px 12px;
    border: 1px solid var(--focus);
    border-radius: var(--rayon);
    background: var(--surface);
    box-shadow: 0 4px 12px rgb(0 0 0 / 0.15);
    font-size: 13px;
    /* Elle ne prend que les clics de son bouton : un équipement caché derrière elle se vise quand même. */
    pointer-events: none;
  }

  .consigne-cable button {
    pointer-events: auto;
  }

  /* Une panne simulée depuis l'onglet Ports garde le tiroir large, qui ne laisse presque rien d'une fenêtre à peine plus large
     qu'étroite : « Trafic » passe sous le texte, au lieu de dépasser sur le tiroir. */
  .consigne-cable.serree {
    flex-wrap: wrap;
  }

  /* Une consigne longue passe à la ligne ; l'icône et le bouton, eux, restent d'un seul tenant. */
  .consigne-cable .bouton,
  .consigne-cable > :global(svg) {
    flex: none;
    white-space: nowrap;
  }

  .barre-rapide {
    position: absolute;
    z-index: 3;
    display: flex;
    align-items: center;
    gap: 2px;
    padding: 4px;
    transform: translate(-50%, -100%);
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    background: var(--surface);
    box-shadow: 0 4px 12px rgb(0 0 0 / 0.15);
    white-space: nowrap;
  }

  /* Sous le milieu d'un câble : le câble et ses bouts restent visibles. */
  .barre-rapide.a-cote {
    transform: translateX(-50%);
  }

  .barre-rapide .champ {
    width: auto;
    height: 30px;
  }

  .nom-rapide {
    width: 140px;
  }

  .barre-rapide .connecter {
    height: 30px;
    padding: 0 10px;
    font-size: 13px;
  }

  .nombre-rapide {
    padding: 0 6px;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .barre-rapide .danger:hover {
    color: var(--retard);
  }

  .mini-carte {
    /* La barre de détail d'un câble (44B) la soulève, le temps qu'elle est là. */
    transform: translateY(calc(-1 * var(--leve, 0px)));
    position: absolute;
    right: 10px;
    bottom: 10px;
    width: min(200px, 40%);
    height: min(130px, 30%);
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    background: var(--surface);
    box-shadow: 0 2px 8px rgb(0 0 0 / 0.12);
    cursor: pointer;
    touch-action: none;
  }

  .carte-groupe {
    fill: none;
    stroke: var(--bordure);
    stroke-width: 1;
  }

  .carte-champ {
    fill: var(--focus);
    fill-opacity: 0.1;
    stroke: var(--focus);
    stroke-width: 1.5;
  }

  .point-grille {
    fill: var(--bordure);
  }

  .pointe {
    fill: var(--texte-secondaire);
  }

  /* Renvoi vers une autre page : la pastille se clique ; survolée ou au clavier, elle se marque. */
  .renvoi {
    outline: none;
    cursor: pointer;
  }

  /* Tirée, elle se déplace : la main qui tient. */
  .renvoi.tire {
    cursor: grabbing;
  }

  .renvoi :global(rect) {
    transition: fill var(--duree);
  }

  .renvoi:hover :global(rect),
  .renvoi:focus-visible :global(rect) {
    fill: var(--navigation-active-fond);
  }

  .renvoi:focus-visible :global(rect) {
    stroke: var(--focus);
    stroke-width: 2.5;
  }

  /* Cadre de l'équipement : invisible (il reçoit le pointeur), visible choisi ou prévu. */
  .pave {
    fill: transparent;
    stroke: none;
  }

  /* L'icône se soulève (53G) : sa marque est un filtre, son déplacement une transition courte. */
  .icone {
    transition: transform 120ms ease-out;
  }

  .icone.effleure {
    transform: translate(-1px, -2px);
  }

  .icone.leve {
    transform: translate(-2px, -4px);
  }

  .teinte-relief {
    flood-color: var(--principale);
  }

  .equipement.choisi .nom {
    fill: var(--principale-texte);
    font-weight: 700;
  }

  /* En contraste élevé, le système retire les filtres : le cadre revient. */
  .cadre-objet.secours {
    display: none;
  }

  @media (forced-colors: active) {
    .cadre-objet.secours {
      display: inline;
      stroke: Highlight;
    }
  }

  .pave.prevu {
    stroke: var(--texte-secondaire);
    stroke-width: 1.5;
    stroke-dasharray: 5 3;
  }

  .badge {
    fill: var(--surface);
    stroke-width: 1.5;
  }

  .texte-badge {
    font-size: 10px;
    font-weight: 700;
    text-anchor: middle;
    pointer-events: none;
  }

  .pastille-statut {
    stroke: var(--surface);
    stroke-width: 2;
  }

  .equipement {
    cursor: move;
  }

  .equipement.verrouille {
    cursor: default;
  }


  /* Liseré de la couleur du fond : un nom reste lisible sur un câble (D50). */
  .nom,
  .adresse {
    paint-order: stroke;
    stroke: var(--surface);
    stroke-width: 4px;
    stroke-linejoin: round;
  }

  .nom {
    fill: var(--texte);
    font-size: 13px;
    font-weight: 600;
    text-anchor: middle;
  }

  /* En présentation (53B), pour la salle : les noms un cran plus gros. */
  .lecture .nom {
    font-size: 14.5px;
  }

  .etiquettes {
    pointer-events: none;
  }

  /* Avec l'outil Choisir, une étiquette se prend à la main (rangée 17) ; sinon, le clic passe au câble dessous. */
  .etiquettes.prenables .etiquette {
    pointer-events: auto;
    cursor: move;
  }

  .etiquette:focus,
  .bloc-nom:focus {
    outline: none;
  }

  /* Au clavier, l'étiquette qui a la main ; choisie, son cadre en tirets suffit. */
  .etiquette:not(.choisie):focus-visible :global(rect) {
    stroke: var(--focus);
    stroke-width: 2;
  }

  .bloc-nom.prenable {
    cursor: move;
  }

  .halo-porteur {
    fill: none;
    stroke: var(--focus);
    stroke-opacity: 0.22;
    stroke-width: 10;
    stroke-linecap: round;
    stroke-linejoin: round;
    pointer-events: none;
  }

  .attache {
    stroke: var(--focus);
    stroke-width: 1.2;
    stroke-dasharray: 3 3;
    vector-effect: non-scaling-stroke;
    pointer-events: none;
  }

  .point-attache {
    fill: var(--focus);
    pointer-events: none;
  }

  .etiquette-choisie .tige {
    stroke: var(--focus);
    stroke-width: 1.5;
    vector-effect: non-scaling-stroke;
    pointer-events: none;
  }

  .poignee-rotation {
    cursor: grab;
  }

  .poignee-rotation circle {
    fill: var(--surface);
    stroke: var(--focus);
    stroke-width: 1.8;
    vector-effect: non-scaling-stroke;
  }

  .poignee-rotation path {
    fill: none;
    stroke: var(--focus);
    stroke-width: 1.6;
    stroke-linecap: round;
    stroke-linejoin: round;
    vector-effect: non-scaling-stroke;
    pointer-events: none;
  }

  .crans {
    pointer-events: none;
  }

  .crans line {
    stroke: var(--bordure);
    stroke-width: 1;
    opacity: 0.6;
    vector-effect: non-scaling-stroke;
  }

  .crans line.atteint {
    stroke: var(--focus);
    stroke-width: 2;
    opacity: 1;
  }

  .bulle-angle rect {
    fill: var(--focus);
  }

  .bulle-angle text {
    fill: var(--surface);
    font-size: 11px;
    font-weight: 700;
    text-anchor: middle;
  }

  .barre-etiquette .bouton {
    display: inline-flex;
    align-items: center;
    gap: 6px;
  }

  .lien.relie > .trait {
    filter: drop-shadow(0 0 2.5px var(--focus));
  }

  /* Mise en évidence (rangée 44) : ce qui est survolé ou choisi garde sa netteté, épaissi et à la couleur d'accent ;
     le reste s'estompe. Seules des opacités et des traits changent : rien ne se déplace. */
  .lien,
  .relation,
  .equipement,
  .etiquette {
    transition: opacity 120ms ease-out 60ms;
  }

  /* Ce que désigne la carte survolée de la revue (« .halo », « .designe ») reste plein, même quand un autre objet est choisi. */
  .canevas.foyer .lien:not(.vif, .halo),
  .canevas.foyer .relation:not(.vif),
  .canevas.foyer .equipement:not(.vif, .designe),
  .canevas.foyer .etiquette:not(.vif) {
    opacity: 0.25;
  }

  .canevas.foyer .lien.vif > .trait,
  .canevas.foyer .relation.vif > path:first-child {
    stroke: var(--principale);
    stroke-width: calc(var(--epaisseur) + 1.2px);
  }

  .canevas.foyer .lien.vif :global(ellipse) {
    stroke: var(--principale);
    stroke-width: 2.2px;
  }

  /* Le halo des câbles de l'équipement survolé ferait double emploi avec l'accent. */
  .canevas.foyer .lien.relie > .trait {
    filter: none;
  }

  .canevas.foyer .etiquette.remplacee {
    opacity: 0;
  }

  .etiquettes.detail :global(rect) {
    stroke: var(--principale);
  }

  @media (prefers-reduced-motion: reduce) {
    .lien,
    .relation,
    .equipement,
    .icone,
    .etiquette {
      transition: none;
    }
  }

  .adresse {
    fill: var(--texte-secondaire);
    font-family: var(--police-code);
    font-size: 11px;
    text-anchor: middle;
  }

  .replie {
    fill: var(--texte-secondaire);
    font-size: 14px;
    font-weight: 700;
    text-anchor: middle;
  }

  .poignee {
    fill: var(--surface);
    stroke: var(--principale);
    stroke-width: 2;
    cursor: crosshair;
    opacity: 0;
  }

  .equipement:hover .poignee,
  .equipement.choisi .poignee {
    opacity: 1;
  }

  .prise {
    fill: none;
    stroke: transparent;
    stroke-width: 14;
    cursor: pointer;
    pointer-events: stroke;
  }

  /* Un câble choisi se tire pour coulisser (D53). */
  .lien.choisi .prise {
    cursor: move;
  }

  .lien.choisi .trait,
  .relation.choisi path:first-child {
    filter: drop-shadow(0 0 3px var(--focus));
  }

  /* Le halo du câble choisi : sa couleur de repère, sous son trait, sans cadre autour. Son nom n'est qu'à lui : un câble
     désigné par la revue est un « .lien.halo », qui prendrait sinon ce voile et pâlirait au lieu de ressortir. */
  .halo-choisi {
    fill: none;
    stroke: var(--focus);
    stroke-linecap: round;
    stroke-linejoin: round;
    stroke-opacity: 0.35;
    pointer-events: none;
  }

  .lien.prevu .trait {
    opacity: 0.6;
  }

  /* La prévisualisation de « Sécuriser » (51C) : rien de ceci n'est encore écrit sur le schéma. */
  .pave.apercu-ajout {
    stroke: var(--succes);
    stroke-width: 2;
    stroke-dasharray: 6 4;
    fill: var(--succes-fond);
    fill-opacity: 0.6;
  }

  .ancienne-place {
    fill: none;
    stroke: var(--texte-secondaire);
    stroke-width: 1.5;
    stroke-dasharray: 3 4;
    opacity: 0.75;
  }

  .lien.apercu-ajout .trait {
    stroke: var(--succes);
    stroke-dasharray: 7 5;
    opacity: 1;
  }

  .lien.apercu-rebranche .trait {
    stroke: var(--texte-secondaire);
    stroke-dasharray: 2 5;
    opacity: 1;
  }

  .groupe.apercu-ajout .cadre-groupe {
    stroke: var(--succes);
    stroke-width: 2;
    fill: var(--succes);
  }

  .passage {
    fill: var(--surface);
    stroke: var(--focus);
    stroke-width: 2;
    cursor: move;
  }




  .nom-groupe {
    fill: var(--texte);
    font-size: 13px;
    font-weight: 600;
    cursor: move;
  }

  .groupe.choisi .cadre-groupe {
    stroke-width: 2.5;
    stroke-dasharray: none;
  }

  .poignee-taille {
    fill: var(--surface);
    stroke: var(--focus);
    stroke-width: 2;
    vector-effect: non-scaling-stroke;
  }

  .annotation {
    cursor: move;
  }

  /* Le dessin d'une annotation ne prend pas le pointeur : sa prise (invisible) le fait. */
  .annotation :global(:not(.prise-zone, .prise-fleche, .prise-note, .prise-objet, .prise-barre)) {
    pointer-events: none;
  }

  .prise-barre {
    fill: transparent;
    cursor: pointer;
  }

  /* Une note repliée (57B) : le texte n'est là qu'au survol et au clavier. */
  .note-depliee {
    display: none;
  }

  .annotation:hover .note-depliee,
  .annotation:focus-visible .note-depliee,
  .annotation.choisi .note-depliee {
    display: inline;
  }

  /* Le nom en cours de saisie (57C) : le champ le remplace. */
  .equipement.en-saisie .nom {
    visibility: hidden;
  }

  .prise-note,
  .prise-objet {
    fill: transparent;
  }

  /* L'image de fond (37C) : les clics la traversent ; au clavier, elle a son repère comme le reste. */
  .image-fond {
    outline: none;
  }

  .image-fond:not(.libre) {
    pointer-events: none;
  }

  /* Déverrouillée (53E), elle se saisit ; au clavier, son repère suit son cadre. */
  .image-fond.libre .prise-objet {
    cursor: move;
  }

  .image-fond.libre:not(.choisi):focus-visible .prise-objet {
    stroke: var(--focus);
    stroke-width: 3;
    vector-effect: non-scaling-stroke;
  }

  .image-fond:not(.choisi):focus-visible .image-absente,
  .annotation.objet-pose:not(.choisi):focus-visible .prise-objet {
    stroke: var(--focus);
    stroke-width: 3;
    vector-effect: non-scaling-stroke;
  }

  /* Une image pas encore lue (ou absente du coffre) : son cadre seul, en tirets. */
  .image-absente {
    fill: var(--surface-2);
    fill-opacity: 0.5;
    stroke: var(--texte-secondaire);
    stroke-dasharray: 6 4;
    vector-effect: non-scaling-stroke;
  }

  .pastille-fond rect {
    fill: var(--principale);
  }

  .pastille-fond text {
    fill: var(--sur-principale);
    font-size: 11px;
    font-weight: 600;
  }

  /* La poignée du milieu d'une courbe (37C). */
  .poignee-courbure {
    fill: var(--surface);
    stroke: var(--focus);
    stroke-width: 2;
    vector-effect: non-scaling-stroke;
    cursor: move;
  }

  /* Une zone se saisit par son bord ; un clic à l'intérieur la choisit, puis l'intérieur la fait glisser (D51). */
  .prise-zone {
    fill: none;
    stroke: transparent;
    stroke-width: 14;
    pointer-events: stroke;
  }

  .prise-fleche {
    stroke: transparent;
    stroke-width: 14;
    pointer-events: stroke;
  }

  .cadre-choisi {
    fill: none;
    stroke: var(--focus);
    stroke-width: 1.5;
    stroke-dasharray: 4 3;
    pointer-events: none;
  }

  .guide {
    stroke: var(--focus);
    stroke-width: 1;
    stroke-dasharray: 5 4;
    vector-effect: non-scaling-stroke;
    pointer-events: none;
  }

  /* Les écarts d'un schéma refait de mémoire (34C) : ce qui manque en tirets orangés, ce qui est faux en orangé. */
  .lien.ecart-manquant > .trait,
  .lien.ecart-faux > .trait {
    stroke: var(--avertissement);
  }

  .lien.ecart-manquant > .trait {
    stroke-dasharray: 7 5;
  }

  .equipement.ecart-faux .pave,
  .equipement.ecart-manquant .pave {
    fill: var(--avertissement-fond);
    stroke: var(--avertissement);
    stroke-width: 2;
  }

  .equipement.ecart-manquant .pave {
    stroke-dasharray: 6 4;
  }

  /* Les repères d'un exercice de dépannage (34B) : désigné, trouvé, manqué. */
  .deplaces line,
  .deplaces rect {
    fill: none;
    stroke: var(--principale);
    stroke-width: 2;
    stroke-dasharray: 6 5;
  }

  .deplaces rect {
    fill: color-mix(in srgb, var(--principale) 12%, transparent);
  }

  .repere.ouvre {
    cursor: pointer;
  }

  /* Le halo de la revue (52A) : ce dont parle la carte survolée. */
  .aura {
    fill: none;
    stroke: var(--principale);
    stroke-width: 10;
    opacity: 0.24;
    pointer-events: none;
    transition: opacity 140ms ease-out;

    @starting-style {
      opacity: 0;
    }
  }

  /* Niveau 3 de la revue (52C) : l'adresse en cause, et le câble dont les deux bouts ne s'entendent pas. */
  .adresse.fautive {
    fill: var(--retard);
    font-weight: 700;
  }

  .lien.alerte > .trait {
    stroke: var(--retard);
    stroke-width: calc(var(--epaisseur) + 1.6px);
    opacity: 1;
  }

  /* La simulation de panne (52D) : l'élément en panne se barre, ses câbles passent en pointillés d'alerte, ce qui est
     coupé se grise. Le grisé se propage en 200 ms ; d'un coup en animations réduites. */
  .equipement {
    transition: opacity 200ms ease-out;
  }

  .equipement.coupe {
    opacity: 0.3;
  }

  .equipement.en-panne {
    opacity: 0.55;
  }

  .croix-panne {
    fill: none;
    stroke: var(--retard);
    stroke-width: 4;
    stroke-linecap: round;
    pointer-events: none;
  }

  .lien.cable-mort > .trait {
    stroke: var(--retard);
    stroke-dasharray: 5 6;
    opacity: 1;
  }

  /* Un flux exposé (52B) : son chemin en pointillés d'alerte, sa cible entourée. */
  .lien.chemin-critique > .trait {
    stroke: var(--retard);
    stroke-width: calc(var(--epaisseur) + 1.2px);
    stroke-dasharray: 9 6;
    opacity: 1;
  }

  .cible-critique {
    fill: none;
    stroke: var(--retard);
    stroke-width: 2.5;
    pointer-events: none;
  }

  .lien.halo > .trait {
    stroke: var(--principale);
    stroke-width: calc(var(--epaisseur) + 1.2px);
    opacity: 1;
  }

  @media (prefers-reduced-motion: reduce) {
    .aura {
      transition: none;
    }
  }

  .repere circle {
    fill: var(--principale);
    stroke: var(--surface);
    stroke-width: 2;
  }

  .repere text {
    fill: var(--sur-principale);
    font-size: 11px;
    font-weight: 700;
    pointer-events: none;
  }

  .repere.critique circle {
    fill: var(--retard);
  }

  .repere.critique text {
    fill: var(--surface);
  }

  .repere.trouvee circle {
    fill: var(--succes);
  }

  .repere.manquee circle {
    fill: var(--avertissement);
  }

  .repere.ecart circle {
    fill: var(--avertissement);
  }

  .repere.trouvee text,
  .repere.manquee text,
  .repere.ecart text {
    fill: var(--surface);
  }

  .couleurs-rapides {
    display: flex;
    gap: 3px;
    padding: 0 4px;
  }

  .pastille-couleur {
    width: 20px;
    height: 20px;
    padding: 0;
    border: 2px solid var(--surface);
    border-radius: 50%;
    box-shadow: 0 0 0 1px var(--bordure);
    cursor: pointer;
  }

  .pastille-couleur.choisie {
    box-shadow: 0 0 0 2px var(--focus);
  }

  .ancre-aligner {
    position: relative;
  }

  .menu-aligner {
    position: absolute;
    top: calc(100% + 6px);
    left: 50%;
    z-index: 5;
    display: flex;
    flex-direction: column;
    min-width: 210px;
    padding: 4px;
    transform: translateX(-50%);
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    background: var(--surface);
    box-shadow: 0 8px 24px rgb(0 0 0 / 0.15);
  }

  .menu-aligner button {
    display: flex;
    align-items: center;
    gap: 8px;
    padding: 6px 10px;
    border: none;
    border-radius: 4px;
    background: transparent;
    color: var(--texte);
    text-align: left;
    cursor: pointer;
  }

  .menu-aligner button:hover:not(:disabled) {
    background: var(--surface-2);
  }

  .menu-aligner button:disabled {
    color: var(--texte-secondaire);
    cursor: not-allowed;
  }

  .rectangle {
    fill: var(--focus);
    fill-opacity: 0.08;
    stroke: var(--focus);
    stroke-dasharray: 4 3;
  }

  /* Le fil suit le pointeur jusque sous lui : il ne doit pas prendre le second clic, qui va à l'équipement. */
  .fil {
    stroke: var(--principale);
    stroke-width: 2;
    stroke-dasharray: 6 4;
    pointer-events: none;
  }

  .fil.accroche {
    stroke-width: 2.5;
  }

  .accroche-du-fil {
    fill: var(--principale);
    pointer-events: none;
  }
</style>
