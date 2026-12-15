<script lang="ts" module>
  import type { PressePapiers } from "../../lib/topologie/operations";

  // Presse-papiers des schémas (D42) : il survit à la fermeture de l'éditeur,
  // pour coller dans un autre schéma.
  let pressePapiers: PressePapiers | null = null;
  let collages = 0;
</script>

<script lang="ts">
  import { appliquerEspacement, espacement, peutResserrer, RAPPORT_ESPACER, texteDeLEspacement } from "../../lib/topologie/espacer";
  import { adoucir, bouge, etapeEntre } from "../../lib/topologie/glissade";
  import { appliquerReorganisation, reorganiser, texteDeLaReorganisation } from "../../lib/topologie/reorganiser";
  import { pointsCritiques } from "../../lib/topologie/regles";
  import { decrireSchema } from "../../lib/topologie/revue";
  import { type ChoixDeDecoupage, decouper } from "../../lib/topologie/decouper";
  import { resumeDeLaPanne, simuler } from "../../lib/topologie/simulation";
  import { traficDe, traficDeCeuxLa } from "../../lib/topologie/trafic";
  import { apercuDeLaDescription, type Description, descriptionDeLAssistant, existantsDeLaPage, lirePhrase, poser, resumeDeLaPose } from "../../lib/topologie/description";
  import MessageSquareText from "@lucide/svelte/icons/message-square-text";
  import { equipementsConfigurables, fichierDuSquelette, squeletteIos, typeDe } from "../../lib/topologie/configIos";
  import { type Disposition, DISPOSITIONS, dispositionDe, nomDeLaDisposition, nomDeLaTopologie, nomReconnu, type Topologie, TOPOLOGIES } from "../../lib/topologie/topologies";
  import ArrowLeft from "@lucide/svelte/icons/arrow-left";
  import ChevronDown from "@lucide/svelte/icons/chevron-down";
  import ChevronLeft from "@lucide/svelte/icons/chevron-left";
  import ChevronRight from "@lucide/svelte/icons/chevron-right";
  import MousePointer2 from "@lucide/svelte/icons/mouse-pointer-2";
  import Plus from "@lucide/svelte/icons/plus";
  import X from "@lucide/svelte/icons/x";
  import Workflow from "@lucide/svelte/icons/workflow";
  import Grid3x3 from "@lucide/svelte/icons/grid-3x3";
  import Ellipsis from "@lucide/svelte/icons/ellipsis";
  import Expand from "@lucide/svelte/icons/expand";
  import Eye from "@lucide/svelte/icons/eye";
  import Hand from "@lucide/svelte/icons/hand";
  import LayoutDashboard from "@lucide/svelte/icons/layout-dashboard";
  import Search from "@lucide/svelte/icons/search";
  import Shrink from "@lucide/svelte/icons/shrink";
  import Maximize from "@lucide/svelte/icons/maximize";
  import Redo2 from "@lucide/svelte/icons/redo-2";
  import Undo2 from "@lucide/svelte/icons/undo-2";
  import ZoomIn from "@lucide/svelte/icons/zoom-in";
  import ZoomOut from "@lucide/svelte/icons/zoom-out";
  import { onMount, tick } from "svelte";
  import { api, messageErreur } from "../../lib/api";
  import { inscrireEditeur } from "../../lib/fin";
  import { definition, TYPES } from "../../lib/topologie/catalogue";
  import { affichageDe, COTE, estVerrouillee, traitDuSupport } from "../../lib/topologie/dessin";
  import { EditeurSchema } from "../../lib/topologie/etat.svelte";
  import { chargerImage, clarteDe } from "../../lib/topologie/images";
  import { courber, type EntreeForme, type FormeOutil, MENU_FORMES, MENU_ZONES, poserImage } from "../../lib/topologie/formes";
  import {
    AFFICHAGES,
    type Affichage,
    type Densite,
    DENSITES,
    densiteDe,
    type Annotation,
    reglerTraceCables,
    type TraceCables,
    traceCablesDe,
    TRACES_CABLES,
    GROUPES_RELATION,
    type GenreRelation,
    nomDuGenreDeRelation,
    RELATIONS_DE_SERVICE,
    type IdVue,
    nouvelId,
    type Point,
    type Schema,
    SUPPORTS,
    type Support,
  } from "../../lib/topologie/modele";
  import {
    collerEquipements,
    copierEquipements,
    creerEquipement,
    dupliquerEquipements,
    retirerEquipements,
  } from "../../lib/topologie/operations";
  import {
    effacer,
    epurer,
    lireMode,
    MODES,
    type ModeEdition,
    type Outil,
    retenirMode,
  } from "../../lib/topologie/simplifie";
  import type { IconesDrawio } from "../../lib/topologie/drawio";
  import { ecrireSchema } from "../../lib/topologie/format";
  import { type Branchement, texteDuBranchement } from "../../lib/topologie/lisibilite";
  import { type CompteRendu, type ImageImportee, type Importe } from "../../lib/topologie/importation";
  import { appliquerLesChoix, lireFichierChoisi, rangerImages, renommerImages } from "../../lib/topologie/garder";
  import { avisEnClair, coffreChiffre, cartoucheDe, estImage, estPdf, estVide, exporterSchema, type Feuille, type FormatExport, imprimerSchema } from "../../lib/topologie/sorties";
  import { VUES, vue as vueDe } from "../../lib/topologie/vues";
  import Canevas from "./Canevas.svelte";
  import { GABARITS } from "../../lib/topologie/gabarits";
  import { chercherDansSchema } from "../../lib/topologie/recherche";
  import DialogueConnexion from "./DialogueConnexion.svelte";
  import CompteRenduImport from "./CompteRenduImport.svelte";
  import DialogueExport from "./DialogueExport.svelte";
  import DialogueImpression from "./DialogueImpression.svelte";
  import DialogueImport from "./DialogueImport.svelte";
  import DialogueEnregistrerModele from "./DialogueEnregistrerModele.svelte";
  import DialogueModeles from "./DialogueModeles.svelte";
  import InsertionRapide from "./InsertionRapide.svelte";
  import OngletsPages from "./OngletsPages.svelte";
  import DialogueAjouterPages from "./DialogueAjouterPages.svelte";
  import DialogueEnvoyerPage from "./DialogueEnvoyerPage.svelte";
  import DialogueReunir from "./DialogueReunir.svelte";
  import { creerEchange, inscrireSchemaOuvert } from "../../lib/topologie/echanges";
  import { compte, schemaDeLaPage } from "../../lib/topologie/transfert";
  import { pagesDe } from "../../lib/topologie/pages";
  import type { ModeleDeSchema } from "../../lib/topologie/modelesDeSchema";
  import PlanIp from "./PlanIp.svelte";
  import DialogueMarquage from "./DialogueMarquage.svelte";
  import Plateau from "./Plateau.svelte";
  import RechercheSchema from "./RechercheSchema.svelte";
  import PanneauRevue from "./PanneauRevue.svelte";
  import PanneauDecoupage from "./PanneauDecoupage.svelte";
  import PanneauSimulation from "./PanneauSimulation.svelte";
  import PanneauDecrire from "./PanneauDecrire.svelte";
  import ChampDecrire from "./ChampDecrire.svelte";
  import Presentation from "./Presentation.svelte";
  import { ficheDe, legendeDe, nomDeLaVue, pageVoisine, pointsDeSecurite, vueDeDepart, vueDuModele, type VuePresentee } from "../../lib/topologie/presentation";
  import PanneauProprietes from "./PanneauProprietes.svelte";
  import ActionsEquipement from "./ActionsEquipement.svelte";
  import MenuEquipement from "./MenuEquipement.svelte";
  import { type ActionEquipement, entreesEquipement } from "../../lib/topologie/menuEquipement";
  import { configurationCopiee } from "../../lib/topologie/volet.svelte";
  import { lireMarquage, lireSchema } from "../../lib/topologie/format";
  import {
    type Correction,
    corriger,
    type Designation,
    definitionPanne,
    type Exercice,
    type GenrePanne,
    nomDeLObjet,
    preparerExercice,
    type ReglagesExercice,
    type Repere,
  } from "../../lib/topologie/pannes";
  import CorrectionPanne from "./CorrectionPanne.svelte";
  import CompteRenduCommandes from "./CompteRenduCommandes.svelte";
  import DialogueCommandes from "./DialogueCommandes.svelte";
  import { type Bilan, importerSorties, type Lecture } from "../../lib/topologie/commandes";
  import { configs } from "../../lib/topologie/configsJointes.svelte";
  import PanneauPanne from "./PanneauPanne.svelte";
  import PanneauMemoire from "./PanneauMemoire.svelte";
  import {
    type Comparaison,
    comparer,
    type Issue,
    preparerMemoire,
    type ReglagesMemoire,
    reperesDesEcarts,
    texteDesEcarts,
    texteDesJustes,
    texteDuTemps,
    tonsDesEcarts,
  } from "../../lib/topologie/memoire";

  // Éditeur de schémas réseau (D39), en plein écran au-dessus de la fiche.
  // Le schéma vit dans schemas/<id>.json : il s'enregistre seul, et la fiche
  // n'en garde qu'une référence (rien à y écrire pour le modifier).
  //
  // Deux modes de création (11A, 12) sur le même modèle : simplifié (poser, relier, nommer) et avancé
  // (interfaces, VLAN, vues, diagnostic). Passer de l'un à l'autre ne change rien au schéma.
  let {
    id = null,
    ancien = null,
    retour = "Fermer",
    onconverti,
    choisis = [],
    page = null,
    exercice = null,
    memoire = null,
    enRevision = false,
    onouvrir,
    onfermer,
  }: {
    /** Schéma du coffre à ouvrir. */
    id?: string | null;
    /** Schéma au format 1 (bloc ```reseau de la fiche), à convertir. */
    ancien?: string | null;
    /** Où mène le bouton de retour : « Schémas » depuis la liste, « Fermer » quand on vient d'ailleurs. */
    retour?: string;
    /** Le schéma ancien format vient d'être créé dans le coffre : la fiche doit le citer. */
    onconverti?: (id: string) => void;
    /** Éléments à choisir dès l'ouverture (les formes inconnues d'un import draw.io). */
    choisis?: string[];
    /** Page à montrer dès l'ouverture, quand rien n'est choisi (un VLAN trouvé par la recherche dans tous les schémas). */
    page?: string | null;
    /**
     * « Trouver la panne » (34B) : le schéma s'ouvre en copie, avec des fautes posées selon ces réglages ; la copie se
     * regarde et ne s'enregistre jamais.
     */
    exercice?: ReglagesExercice | null;
    /**
     * « Refaire ce schéma de mémoire » (34C) : une copie de la page, vidée de ce qu'il faut refaire, se remplit puis se compare
     * au modèle ; elle ne s'enregistre jamais.
     */
    memoire?: ReglagesMemoire | null;
    /** Le schéma vient d'une fiche en révision : l'issue de la reconstruction s'écrit dans sa révision. */
    enRevision?: boolean;
    /** Ouvrir un autre schéma à la place de celui-ci (un import « dans un nouveau schéma »), ces éléments choisis, cette page. */
    onouvrir?: (id: string, choisis: string[], page?: string) => void;
    onfermer: () => void;
  } = $props();

  const editeur = new EditeurSchema();
  let dialogue: HTMLDialogElement;
  let canevas = $state<Canevas>();
  let grille = $state(true);
  let main = $state(false);
  let miniCarte = $state(true);
  let zoom = $state(1);
  let erreur = $state<string | null>(null);
  let pret = $state(false);
  let connexion = $state<{ source: string | null; destination: string | null } | null>(null);
  let exportOuvert = $state(false);
  let impressionOuverte = $state(false);
  /** Le menu ouvert de la barre d'outils, un seul à la fois. */
  let menu = $state<"cables" | "relations" | "formes" | "medias" | "affichage" | "plus" | "pilule" | "reorganiser" | "catalogue" | null>(null);
  /** Les actions sur les équipements, pour « ⋯ » du volet et le clic droit sur le plan. */
  let actions = $state<ActionsEquipement>();
  /** Le menu d'un clic droit sur un équipement : ses actions, au pointeur. */
  let menuEquipement = $state<{ ids: string[]; ancre: Point; origine: SVGElement } | null>(null);

  // --- « Trouver la panne » (34B) ---

  /** L'original lu du coffre, d'où chaque exercice tire sa copie. */
  let original = $state.raw<Schema | null>(null);
  let enCours = $state<Exercice | null>(null);
  let designations = $state<Designation[]>([]);
  let correction = $state<Correction | null>(null);
  let correctionOuverte = $state(false);
  let menuExercice = $state(false);

  /** Une copie neuve de l'original, d'autres fautes ; rien de ce qui était désigné ne reste. */
  function tirerExercice(reglages: ReglagesExercice) {
    if (!original) return;
    const tire = preparerExercice(original, reglages);
    enCours = tire;
    designations = [];
    correction = null;
    editeur.ouvrirCopie(tire.schema);
    editeur.page = reglages.page;
    editeur.selection = [];
    editeur.annonce =
      tire.pannes.length === 0
        ? "Aucune faute n'a pu être posée dans cette page : choisissez-en une autre, ou d'autres fautes."
        : null;
    requestAnimationFrame(() => canevas?.toutVoir());
  }

  function designer(objet: string, genre: GenrePanne | null) {
    const autres = designations.filter((d) => d.objet !== objet);
    designations = genre ? [...autres, { objet, genre }] : autres;
    editeur.annonce = genre
      ? `Désigné : « ${definitionPanne(genre).nom} » sur ${nomDeLObjet(editeur.schema, objet)}.`
      : `Rien de désigné sur ${nomDeLObjet(editeur.schema, objet)}.`;
  }

  function corrigerExercice() {
    if (!enCours) return;
    correction = corriger(enCours, designations);
    correctionOuverte = true;
  }

  /** Les repères du plan : ce qu'on a désigné ; après la correction, les fautes, trouvées ou manquées. */
  const reperes = $derived.by((): Repere[] => {
    if (!enCours) return [];
    if (correction) {
      return correction.lignes.map((l, rang) => ({
        objet: l.panne.objets[0] ?? "",
        numero: rang + 1,
        ton: l.trouvee ? "trouvee" : "manquee",
        titre: `${rang + 1} : ${l.panne.message}`,
      }));
    }
    return designations.map((d, rang) => ({
      objet: d.objet,
      numero: rang + 1,
      ton: "designe",
      titre: `${rang + 1} : déjà désigné, « ${definitionPanne(d.genre).nom} » sur ${nomDeLObjet(editeur.schema, d.objet)}`,
    }));
  });

  const compteExercice = $derived(
    enCours
      ? correction
        ? `Correction · ${correction.trouvees} sur ${correction.lignes.length}`
        : `${enCours.pannes.length} ${enCours.pannes.length > 1 ? "fautes" : "faute"} · ${designations.length} ${designations.length > 1 ? "désignées" : "désignée"}`
      : "",
  );

  // --- « Refaire ce schéma de mémoire » (34C) ---

  /** La comparaison faite ; rien tant que l'on refait. */
  let comparaison = $state<Comparaison | null>(null);
  /** Ce que montre le plan une fois comparé : les écarts sur le modèle, le modèle seul, ou ce que l'on a refait. */
  let vueMemoire = $state<"ecarts" | "modele" | "mien">("ecarts");
  let mien = $state.raw<Schema | null>(null);
  let debutMemoire = $state(Date.now());
  let maintenant = $state(Date.now());
  let menuMemoire = $state(false);
  const VUES_MEMOIRE: { valeur: "ecarts" | "modele" | "mien"; nom: string }[] = [
    { valeur: "ecarts", nom: "Écarts" },
    { valeur: "modele", nom: "Le modèle" },
    { valeur: "mien", nom: "Le mien" },
  ];

  $effect(() => {
    if (!memoire) return;
    const minuterie = setInterval(() => (maintenant = Date.now()), 15_000);
    return () => clearInterval(minuterie);
  });

  /** Une copie vide de la page, d'après les réglages : on recommence de zéro. */
  function demarrerMemoire() {
    if (!original || !memoire) return;
    comparaison = null;
    mien = null;
    vueMemoire = "ecarts";
    menuMemoire = false;
    editeur.ouvrirCopie(preparerMemoire(original, memoire), true);
    editeur.page = memoire.page;
    editeur.selection = [];
    editeur.annonce = null;
    debutMemoire = Date.now();
    maintenant = debutMemoire;
    voletOuvert = false;
    requestAnimationFrame(() => canevas?.toutVoir());
  }

  /** « Comparer » : le modèle passe sous le travail, les écarts se numérotent ; le plan se regarde, il ne se modifie plus. */
  function comparerMemoire() {
    if (!original || !memoire) return;
    reposer();
    const copie = $state.snapshot(editeur.schema) as Schema;
    mien = copie;
    comparaison = comparer(original, copie, memoire, { ports: mode === "avance" });
    menuMemoire = false;
    montrerVueMemoire("ecarts");
    editeur.annonce = `${texteDesEcarts(comparaison.ecarts.length)} · ${texteDesJustes(comparaison)}.`;
  }

  function montrerVueMemoire(vue: "ecarts" | "modele" | "mien") {
    const montre = vue === "mien" ? mien : original;
    if (!montre || !memoire) return;
    vueMemoire = vue;
    editeur.ouvrirCopie(structuredClone(montre));
    editeur.page = memoire.page;
    editeur.selection = [];
    // À l'étroit, le volet des écarts recouvre le plan : il revient avec « Écarts », et laisse voir le modèle ou le sien.
    voletOuvert = vue === "ecarts";
    requestAnimationFrame(() => canevas?.toutVoir());
  }

  /** Un écart de la liste : son objet amené au centre du plan, sur la vue des écarts. */
  function montrerEcart(objet: string) {
    if (vueMemoire !== "ecarts") montrerVueMemoire("ecarts");
    requestAnimationFrame(() => canevas?.montrer(objet));
  }

  /** L'issue, dans la révision de la fiche : l'application l'écrit une fois revenue à la fiche. */
  async function choisirIssue(issue: Issue) {
    try {
      await api.issueMemoire(issue === "oublie" ? "oublie" : "valide");
    } catch (e) {
      editeur.annonce = `L'issue n'a pas pu être transmise : ${messageErreur(e)}.`;
      return;
    }
    dialogue.close();
  }

  const tempsMemoire = $derived(texteDuTemps(debutMemoire, maintenant));
  const ecartsDuPlan = $derived(comparaison && vueMemoire === "ecarts" ? tonsDesEcarts(comparaison.ecarts) : null);
  const reperesMemoire = $derived(
    comparaison && vueMemoire === "ecarts"
      ? reperesDesEcarts(comparaison.ecarts).map((r): Repere => ({ ...r, ton: "ecart" }))
      : [],
  );

  // Dans l'exercice, choisir un objet ouvre le volet de sa configuration.
  $effect(() => {
    if (exercice && editeur.selection.length > 0) voletOuvert = true;
  });

  // La sélection reste visible (36F) : quand elle change, quand le volet s'ouvre ou change de taille.
  let volet = $state<HTMLDivElement>();
  $effect(() => {
    void editeur.selection;
    void tiroirOuvert;
    void voletLarge;
    void hauteurTiroir;
    const image = requestAnimationFrame(() => canevas?.garderVisible());
    return () => cancelAnimationFrame(image);
  });
  /** Le volet, quand il recouvre le plan (par-dessus, ou en tiroir) ; à côté du plan, il ne le recouvre pas. */
  const recouvrement = () => {
    if (!volet || volet.offsetWidth <= 0 || volet.offsetHeight <= 0) return null;
    return placePosee(volet);
  };
  /** La place d'un élément une fois posé : pendant qu'il glisse à l'ouverture (54D), sa boîte à l'écran est encore décalée. */
  function placePosee(element: HTMLElement): DOMRect {
    const parent = element.offsetParent?.getBoundingClientRect();
    const parentElement = element.offsetParent as HTMLElement | null;
    if (!parent || !parentElement) return element.getBoundingClientRect();
    return new DOMRect(parent.left + parentElement.clientLeft + element.offsetLeft, parent.top + parentElement.clientTop + element.offsetTop, element.offsetWidth, element.offsetHeight);
  }

  function agirSurEquipements(action: ActionEquipement, ids: string[], origine: HTMLElement | SVGElement | null) {
    if (action === "simuler-panne") {
      ouvrirSimulation(ids.slice(0, 1));
      return;
    }
    actions?.agir(action, ids, origine);
  }

  // --- Mode de création, outil en cours, tuile en attente ---

  let mode = $state<ModeEdition>(lireMode());
  // Un exercice de dépannage se fait toujours en mode avancé : le volet y montre les configurations.
  const simplifie = $derived(!exercice && mode === "simplifie");
  let outil = $state<Outil>("choisir");
  /** Tuile du plateau cliquée : le prochain clic sur le plan la pose. */
  let pose = $state<string | null>(null);
  let genreRelation = $state<GenreRelation>("dependance");
  /**
   * Le tiroir demandé sans rien choisir : les propriétés du schéma (54D). Dans l'exercice et la comparaison, où le volet
   * reste à côté du plan, c'est son ouverture en fenêtre moyenne.
   */
  let voletOuvert = $state(false);
  /** Le cadre flottant (rangée 54) : la barre unique en bas, le tiroir par-dessus le plan. Pas dans l'exercice ni la comparaison. */
  const flottant = $derived(!exercice && !comparaison);
  /** Le tiroir refermé à la main (Échap, ✕) : la sélection reste ; il revient quand elle change. */
  let tiroirEcarte = $state(false);
  /**
   * Le tiroir s'ouvre dès qu'on choisit un équipement ou un câble (O1), pour la revue, le découpage et la panne simulée,
   * et quand les propriétés du schéma sont demandées.
   */
  const tiroirOuvert = $derived.by(() =>
    !flottant
      ? voletOuvert
      : !tiroirEcarte &&
        (voletOuvert || revueOuverte || decoupageOuvert || pannes !== null || decrire !== null || (editeur.selection.length > 0 && outil === "choisir" && !editeur.cable)),
  );
  $effect(() => {
    const choisis = editeur.selection.length;
    void revueOuverte;
    void decoupageOuvert;
    void pannes;
    tiroirEcarte = false;
    // Le tiroir suit la sélection : la vider le referme, sauf si les propriétés du schéma viennent d'être demandées.
    if (flottant && choisis > 0) voletOuvert = false;
  });
  /** Échap ou ✕ : le tiroir se referme, ce qui est choisi le reste. */
  function fermerTiroir() {
    tiroirEcarte = true;
    voletOuvert = false;
    canevas?.focus();
  }

  // --- Les pages dans l'en-tête, l'insertion rapide (54B, 54C) ---

  let pagesOuvertes = $state(false);
  /** Ce qui s'ouvre en haut du plan, sous l'en-tête : la barre des pages, la recherche, la phrase de « Décrire ». */
  const ouvertsEnHaut = () => [...(dialogue?.querySelectorAll<HTMLElement>(".fenetre-pages, .recherche-schema, .champ-decrire") ?? [])];
  // Les consignes du plan se posent dessous, et à côté du tiroir : elles suivent dès que l'un d'eux s'ouvre, se ferme ou
  // change de taille. Au changement de taille de la fenêtre aussi, avant que le plan se recadre sous le bandeau.
  $effect(() => {
    void pagesOuvertes;
    void rechercheOuverte;
    void phraseOuverte;
    const placer = () => canevas?.placerLesConsignes();
    placer();
    const observateur = new ResizeObserver(placer);
    for (const element of [volet, ...ouvertsEnHaut()]) if (element) observateur.observe(element);
    window.addEventListener("resize", placer);
    return () => {
      observateur.disconnect();
      window.removeEventListener("resize", placer);
    };
  });
  const pageCourante = $derived.by(() => {
    const pages = pagesDe(editeur.schema);
    const rang = Math.max(
      0,
      pages.findIndex((p) => p.id === editeur.pageMontree),
    );
    return { nom: pages[rang]?.nom ?? "Page", rang: rang + 1, total: Math.max(1, pages.length) };
  });
  /** « / » : la ligne d'insertion, là où est le pointeur ; « plan » : le point du plan où l'équipement sera posé. */
  let insertion = $state<{ x: number; y: number; plan?: Point } | null>(null);

  function ouvrirInsertion() {
    void connaitreLAssistant();
    const ici = canevas?.sousLePointeur();
    const borner = (n: number, max: number) => Math.round(Math.max(10, Math.min(max, n)));
    menu = null;
    pagesOuvertes = false;
    insertion = ici
      ? { x: borner(ici.fenetre.x + 6, window.innerWidth - 350), y: borner(ici.fenetre.y + 6, window.innerHeight - 330), plan: ici.plan }
      : { x: borner(window.innerWidth / 2 - 170, window.innerWidth - 350), y: borner(window.innerHeight / 2 - 150, window.innerHeight - 330) };
  }

  /** S et F : un switch, un pare-feu, sous le pointeur ; sinon à une place libre près du centre. */
  function poserSousLePointeur(genre: string) {
    ajouter(genre, canevas?.sousLePointeur()?.plan);
  }
  /** L'onglet Ports d'un équipement : le volet s'élargit quand la place le permet (30D). */
  let voletLarge = $state(false);
  /** Fenêtre étroite (30F) : la hauteur du tiroir des propriétés, tiré par sa poignée ; sinon, les deux tiers du plan. */
  let hauteurTiroir = $state<number | null>(null);
  let tiroirTire: { depart: number; hauteur: number; bouge: boolean } | null = null;

  /** La poignée du tiroir : tirée, elle le règle ; touchée sans bouger (ou Entrée), il passe des deux tiers à presque tout. */
  function tirerTiroir(evenement: PointerEvent) {
    const volet = (evenement.currentTarget as HTMLElement).parentElement;
    if (!volet) return;
    (evenement.currentTarget as HTMLElement).setPointerCapture(evenement.pointerId);
    tiroirTire = { depart: evenement.clientY, hauteur: volet.getBoundingClientRect().height, bouge: false };
  }

  function bougerTiroir(evenement: PointerEvent) {
    const corps = (evenement.currentTarget as HTMLElement).closest(".corps");
    if (!tiroirTire || !corps) return;
    const ecart = tiroirTire.depart - evenement.clientY;
    if (Math.abs(ecart) > 4) tiroirTire.bouge = true;
    if (tiroirTire.bouge) hauteurTiroir = Math.round(Math.max(140, Math.min(corps.clientHeight - 24, tiroirTire.hauteur + ecart)));
  }

  function lacherTiroir(evenement: PointerEvent) {
    const bouge = tiroirTire?.bouge ?? false;
    tiroirTire = null;
    if (!bouge) basculerTiroir(evenement.currentTarget as HTMLElement);
  }

  function basculerTiroir(poignee: HTMLElement) {
    const corps = poignee.closest(".corps");
    if (!corps) return;
    const grand = hauteurTiroir !== null && hauteurTiroir > corps.clientHeight * 0.7;
    hauteurTiroir = grand ? null : Math.round(corps.clientHeight - 24);
  }

  /** Change de mode : le schéma et la sélection restent, l'outil en cours se repose. */
  function changerMode(nouveau: ModeEdition) {
    if (nouveau === mode) return;
    mode = nouveau;
    retenirMode(nouveau);
    reposer();
    main = false;
    voletOuvert = nouveau === "avance" && editeur.selection.length > 0;
    editeur.annonce =
      nouveau === "simplifie"
        ? "Mode simplifié : poser, relier, nommer. Le schéma n'a pas changé."
        : "Mode avancé : interfaces, VLAN, vues et diagnostic. Le schéma n'a pas changé.";
  }

  /** Repose tout outil : câble en main, tuile en attente, menus. */
  function reposer() {
    outil = "choisir";
    pose = null;
    editeur.cable = null;
    menu = null;
  }

  function prendreOutil(nouveau: Outil) {
    // Reprendre un outil, c'est revenir au dessin : la simulation de panne se quitte.
    quitterSimulation();
    reposer();
    outil = nouveau;
    if (nouveau !== "choisir") editeur.selection = [];
  }

  const OUTILS_SIMPLES: { valeur: Outil; nom: string; aide: string }[] = [
    { valeur: "choisir", nom: "Choisir", aide: "Choisir, déplacer, régler" },
    { valeur: "cable", nom: "Câble", aide: "Tirer un câble : cliquer un équipement, puis un autre" },
    { valeur: "texte", nom: "Texte", aide: "Écrire un texte libre sur le plan" },
    { valeur: "zone", nom: "Zone", aide: "Dessiner une zone : cliquer, ou tirer un rectangle" },
    { valeur: "effacer", nom: "Effacer", aide: "Effacer ce sur quoi on clique (Ctrl+Z annule)" },
  ];

  /** Tracé des câbles du schéma : droits, à angle droit ou courbes (37C). Le réglage est celui du schéma, pas du mode. */
  /**
   * « Réorganiser » (rangée 51) : la topologie de la page montrée est reconnue à ses câbles, et la disposition qui lui va
   * est conseillée ; une autre peut être demandée. Le calcul est fait ici. L'assistant, s'il est demandé, recommande une
   * des dix topologies et dit pourquoi : c'est encore ce calcul qui place.
   */
  const apercuReorganisation = $derived(menu === "reorganiser" ? reorganiser(editeur.schema, editeur.pageMontree) : null);
  let assistantSchema = $state<{ disponible: boolean; moteur: string } | null>(null);
  let demandeTopologie = $state(false);

  function reorganiserLaPage(demandee?: Disposition, dit = "") {
    menu = null;
    const reorganisation = reorganiser(editeur.schema, editeur.pageMontree, demandee);
    if (!reorganisation) {
      editeur.annonce = "Rien à réorganiser : il faut au moins deux équipements libres sur cette page.";
      return;
    }
    const depart = $state.snapshot(editeur.schema) as Schema;
    if (!editeur.agir((s) => appliquerReorganisation(s, reorganisation), dit + texteDeLaReorganisation(reorganisation))) return;
    const arrivee = $state.snapshot(editeur.schema) as Schema;
    const reduit = typeof matchMedia === "function" && matchMedia("(prefers-reduced-motion: reduce)").matches;
    if (reduit || !bouge(depart, arrivee)) {
      requestAnimationFrame(() => canevas?.toutVoir());
      return;
    }
    // Le geste est écrit ; le plan le montre en glissant (57C), par un calque qui part des places d'avant.
    cancelAnimationFrame(glissementDeReorganisation);
    const debut = performance.now();
    const pas = (maintenant: number) => {
      const t = (maintenant - debut) / DUREE_GLISSADE;
      if (t >= 1) {
        editeur.apercu = null;
        canevas?.toutVoir();
        return;
      }
      editeur.apercu = { schema: etapeEntre(depart, arrivee, adoucir(t)), marques: new Map() };
      glissementDeReorganisation = requestAnimationFrame(pas);
    };
    glissementDeReorganisation = requestAnimationFrame(pas);
  }
  const DUREE_GLISSADE = 220;
  let glissementDeReorganisation = 0;

  // --- Espacer, resserrer (53D) : tout s'écarte du centre de 18 %, ou y revient ; les tailles ne changent pas. ---
  const DUREE_ESPACEMENT = 220;
  const peutEspacer = $derived(!editeur.fige && espacement(editeur.schema, editeur.pageMontree, editeur.selection, RAPPORT_ESPACER) !== null);
  const peutSeResserrer = $derived(!editeur.fige && peutResserrer(editeur.schema, editeur.pageMontree, editeur.selection));
  let glissementDEspacement = 0;

  function espacerLaPage(rapport: number) {
    menu = null;
    const page = editeur.pageMontree;
    const plan = espacement(editeur.schema, page, editeur.selection, rapport);
    if (!plan || (rapport < 1 && !peutSeResserrer)) {
      editeur.annonce = plan ? "Resserrer ferait se toucher deux équipements : rien n'a bougé." : "Rien à espacer : il faut au moins deux équipements non verrouillés sur cette page.";
      return;
    }
    const depart = $state.snapshot(editeur.schema) as Schema;
    const annonce = texteDeLEspacement(plan);
    if (!editeur.agir((s) => appliquerEspacement(s, page, plan), annonce)) return;
    editeur.annulable = annonce;
    const reduit = typeof matchMedia === "function" && matchMedia("(prefers-reduced-motion: reduce)").matches;
    if (reduit) {
      requestAnimationFrame(() => canevas?.voirSiDeborde());
      return;
    }
    // Le geste est écrit ; le plan le montre en glissant, par un calque qui part de l'état d'avant.
    cancelAnimationFrame(glissementDEspacement);
    const debut = performance.now();
    const pas = (maintenant: number) => {
      const t = Math.min(1, (maintenant - debut) / DUREE_ESPACEMENT);
      if (t >= 1) {
        editeur.apercu = null;
        canevas?.voirSiDeborde();
        return;
      }
      const etape = structuredClone(depart);
      // Départ rapide, arrivée douce.
      appliquerEspacement(etape, page, plan, 1 + (plan.rapport - 1) * (1 - (1 - t) ** 3));
      editeur.apercu = { schema: etape, marques: new Map() };
      glissementDEspacement = requestAnimationFrame(pas);
    };
    glissementDEspacement = requestAnimationFrame(pas);
  }

  function ouvrirReorganiser() {
    menu = menu === "reorganiser" ? null : "reorganiser";
    if (menu === "reorganiser" && assistantSchema === null)
      api
        .assistantSchema()
        .then((reponse) => (assistantSchema = reponse))
        .catch(() => (assistantSchema = { disponible: false, moteur: "" }));
  }

  /** L'assistant recommande une topologie ; la page est rangée dans la disposition qui lui va. */
  async function demanderLaTopologie() {
    if (demandeTopologie) return;
    demandeTopologie = true;
    try {
      const reponse = await api.topologieSchema(editeur.schema.titre, decrireSchema(editeur.schema).texte);
      if (reponse.etat === "ok" && TOPOLOGIES.some((t) => t.valeur === reponse.topologie)) {
        const topologie = reponse.topologie as Topologie;
        reorganiserLaPage(dispositionDe(topologie), `L'assistant recommande : ${nomDeLaTopologie(topologie).toLowerCase()}. ${reponse.raison} `);
      } else if (reponse.etat === "panne") {
        editeur.annonce = `${reponse.titre} ${reponse.aide}`.trim();
      }
    } catch (erreur) {
      editeur.annonce = `La demande n'a pas abouti : ${messageErreur(erreur)}`;
    } finally {
      demandeTopologie = false;
    }
  }

  function reglerCables(trace: TraceCables) {
    if (traceCablesDe(editeur.schema) === trace) return;
    editeur.agir(
      (s) => reglerTraceCables(s, trace),
      trace === "coudes" ? "Câbles à angle droit." : trace === "courbes" ? "Câbles courbes." : "Câbles droits.",
    );
  }

  // --- « Forme ▾ » et « Image… » (37C) ---

  /** Ce que dessine l'outil Forme : une zone, ou une des formes nouvelles. */
  let formeOutil = $state<FormeOutil>("rectangle");

  /** Une entrée du menu « Forme ▾ » : une zone ou une forme se dessine sur le plan, une note ou une flèche se pose au centre. */
  function prendreForme(valeur: EntreeForme["valeur"]) {
    menu = null;
    if (valeur === "note" || valeur === "fleche") {
      reposer();
      ajouter(`annotation:${valeur}`);
      return;
    }
    prendreOutil("zone");
    formeOutil = valeur;
  }

  /**
   * « Image… » : la fenêtre de Windows, puis l'image, copiée dans schemas/images/ du coffre, se pose sur la page montrée
   * (de fond si la page n'en a pas, objet sinon) ; Ctrl+Z la retire du schéma (le fichier, lui, reste dans le coffre).
   */
  async function poserUneImage() {
    menu = null;
    reposer();
    let fichier: string | null;
    try {
      fichier = await api.choisirImageSchema();
    } catch (e) {
      editeur.annonce = `Image refusée : ${messageErreur(e)}`;
      return;
    }
    if (!fichier) return;
    const lue = await chargerImage(fichier);
    const naturelle = { largeur: lue?.largeur ?? 0, hauteur: lue?.hauteur ?? 0 };
    // Un plan clair se pose à 85 %, un plan foncé à 50 % : mesuré ici, une fois (53E).
    const claire = lue ? await clarteDe(lue.url) : false;
    const centre = canevas?.centre() ?? { x: 0, y: 0 };
    let posee: Annotation | null = null;
    const nom = fichier;
    editeur.agir((s) => {
      posee = poserImage(s, editeur.pageMontree, nom, naturelle, centre, claire);
    });
    const image = posee as Annotation | null;
    if (!image) return;
    editeur.selection = [image.id];
    if (!simplifie) voletOuvert = true;
    editeur.annonce = image.fond
      ? `Image posée en fond, à ${Math.round((image.opacite ?? 1) * 100)} % : sous tout, verrouillée (Alt+clic la choisit, le volet la déverrouille). Ctrl+Z pour la retirer.`
      : "Image posée : elle se déplace et se redimensionne comme le reste. Ctrl+Z pour la retirer.";
  }

  /** Une information affichée ou masquée (D50) : réglage du schéma, aperçus et exports compris. */
  function basculerAffichage(cle: keyof Affichage, valeur: boolean) {
    editeur.agir((s) => {
      s.affichage = { ...(s.affichage ?? {}), [cle]: valeur };
    });
  }
  /** La densité des étiquettes (44D) : réglage du schéma ; « Équilibré », le défaut, ne s'écrit pas. */
  function reglerDensite(densite: Densite) {
    editeur.agir((s) => {
      const { densite: _avant, ...reste } = s.affichage ?? {};
      const affichage = densite === "equilibre" ? reste : { ...reste, densite };
      if (Object.keys(affichage).length > 0) s.affichage = affichage;
      else delete s.affichage;
    });
  }
  /** « Selon la vue » : les cases reviennent aux choix de la vue ; la densité, elle, reste. */
  function affichageSelonLaVue() {
    editeur.agir((s) => {
      if (s.affichage?.densite) s.affichage = { densite: s.affichage.densite };
      else delete s.affichage;
    });
  }
  /** Le branchement du câble survolé ou choisi (44B), dit dans la barre au bas du plan. */
  let branchement = $state<Branchement | null>(null);
  let hauteurDuDetail = $state(0);
  /** Pas pendant un exercice : la barre dirait ce qu'il faut retrouver. */
  const detailMontre = $derived(branchement !== null && !exercice && !memoire);
  let planIpOuvert = $state(false);
  /** « Marquer dans les fiches… » (34D) : ce que ce schéma marque dans les fiches. */
  let marquageOuvert = $state(false);

  // --- Modèles de schéma (31E) ---

  /** « Nouveau schéma depuis un modèle… » : le dialogue des modèles. */
  let modelesOuverts = $state(false);
  /** « + », « Pages depuis un modèle… » : la fenêtre des modèles, qui ajoute ici au lieu de créer. */
  let pagesModeleOuvert = $state(false);

  /** Les pages d'un modèle rejoignent celles du schéma, en une opération que Ctrl+Z annule. */
  function ajouterPagesModele(modele: ModeleDeSchema) {
    const ids = pagesDe(modele.schema).map((p) => p.id);
    const fait = editeur.recevoirPages(modele.schema, ids);
    if (fait) {
      const n = fait.pages.length;
      editeur.annonce = `${compte(n, "page ajoutée", "pages ajoutées")} depuis le modèle « ${modele.nom} » : Ctrl+Z pour ${n > 1 ? "les retirer" : "la retirer"}.`;
    }
  }
  /** « Enregistrer comme modèle… » : le schéma entier, ou une de ses pages. */
  let aEnregistrerCommeModele = $state<{ page?: string } | null>(null);

  /** Le modèle se tire de ce qui est dans le coffre : ce qui attendait de s'enregistrer part d'abord. */
  async function enregistrerCommeModele(page?: string) {
    menu = null;
    await editeur.enregistrer();
    if (!editeur.id) {
      editeur.annonce = "Ce schéma n'est pas encore dans le coffre : il ne peut pas servir de modèle.";
      return;
    }
    aEnregistrerCommeModele = page === undefined ? {} : { page };
  }

  /** Ouvre un autre schéma à la place de celui-ci (enregistré d'abord), ces éléments choisis. */
  async function ouvrirAutre(autre: string, choisis: string[] = [], page?: string) {
    await editeur.enregistrer();
    if (onouvrir) onouvrir(autre, choisis, page);
    else editeur.annonce = "Le schéma est créé : il est dans la liste des schémas.";
  }

  /** Un résultat de la recherche dans tous les schémas : ici, il est montré ; ailleurs, son schéma s'ouvre. */
  function ouvrirTrouve(schemaId: string, page?: string, objet?: string) {
    if (schemaId !== editeur.id) {
      void ouvrirAutre(schemaId, objet ? [objet] : [], page);
      return;
    }
    rechercheOuverte = false;
    if (page !== undefined) editeur.montrerPage(page);
    if (objet) requestAnimationFrame(() => montrer(objet));
  }

  let rechercheOuverte = $state(false);
  let texteRecherche = $state("");
  const trouves = $derived(
    rechercheOuverte && texteRecherche.trim()
      ? new Set(chercherDansSchema(editeur.schema, texteRecherche, 500).map((t) => t.id))
      : null,
  );

  /** La revue du schéma (47C) : son volet prend la place des propriétés, et ses numéros se posent sur le plan. */
  let revueOuverte = $state(false);
  let reperesRevue = $state<Repere[]>([]);
  /** Ce que la carte survolée de la revue concerne (52A) : entouré sur le plan. */
  let haloRevue = $state<readonly string[] | null>(null);
  let panneauRevue = $state<{ ouvrirLePoint: (objet: string) => void }>();
  /** Niveau 3 (52C) : les adresses en cause, écrites sous les équipements pendant la revue, et les câbles fautifs. */
  let alertesRevue = $state.raw<{ adresses: Map<string, string>; liens: Set<string>; chemins: Set<string>; cibles: Set<string> } | null>(null);
  /** Ce qu'on a mis en panne (52D) ; `null` hors simulation. */
  let pannes = $state<string[] | null>(null);
  /** Un point critique garde sa pastille « ! » sur le plan, revue fermée (52B, choix B1) : un clic ouvre sa carte. */
  const reperesCritiques = $derived<Repere[]>(
    revueOuverte || exercice || memoire || pannes !== null ? [] : pointsCritiques(editeur.schema).flatMap((p) => (p.objets[0] ? [{ objet: p.objets[0], numero: "!" as const, ton: "critique" as const, titre: p.titre }] : [])),
  );
  // --- Simuler une panne (52D) : un mode de la revue, en calque sur le plan ; rien n'est écrit dans le schéma ---

  let retourALaRevue = $state(false);
  let figeAvantLaSimulation = false;
  const simulation = $derived(pannes ? simuler(editeur.schema, pannes) : null);
  /** La vue présentée (53B) ; `null` hors présentation. */
  let presente = $state<VuePresentee | null>(null);
  // --- Le trafic et son relais (58A, 58C) : en simulation et en présentation seulement (T1) ; un calcul, rien d'écrit ---
  let traficAllume = $state(false);
  /** Une carte du tiroir cliquée : seuls les chemins de ces équipements restent allumés. */
  let traficDeCeux = $state<string[] | null>(null);
  const traficCalcule = $derived(traficAllume && (pannes !== null || presente !== null) ? traficDe(editeur.schema, pannes ?? []) : null);
  const calqueTrafic = $derived(traficCalcule && traficDeCeux ? traficDeCeuxLa(traficCalcule, traficDeCeux) : traficCalcule);
  function basculerTrafic() {
    traficAllume = !traficAllume;
    traficDeCeux = null;
    editeur.annonce = !traficAllume ? "Trafic masqué." : traficDe(editeur.schema).sansRepere ? "Trafic : cette page n'a ni extérieur ni cœur, aucun chemin à montrer." : "Trafic montré : en vert le chemin vers l'extérieur, en pointillés gris les câbles en secours.";
  }
  $effect(() => {
    void pannes;
    traficDeCeux = null;
  });
  // --- Décrire un réseau en une phrase (59A, lot 6A) : un aperçu sur le plan ; rien n'est écrit avant « Appliquer » ---
  type EtatDecrire = { genre: "repos" } | { genre: "encours" } | { genre: "fait"; description: Description } | { genre: "panne"; titre: string; aide: string };
  let decrire = $state<{ phrase: string; etat: EtatDecrire } | null>(null);
  const phraseOuverte = $derived(decrire !== null);
  let demandeDecrire = 0;
  const apercuDecrire = $derived(
    decrire?.etat.genre === "fait" ? apercuDeLaDescription(editeur.schema, decrire.etat.description, editeur.pageMontree) : null,
  );
  $effect(() => {
    if (decrire === null) return;
    editeur.apercu = apercuDecrire ? { schema: apercuDecrire.schema, marques: apercuDecrire.marques } : null;
  });
  /** L'assistant de ce poste, demandé une fois : « / » et « Décrire » disent qui lira la phrase. */
  async function connaitreLAssistant() {
    if (assistantSchema) return assistantSchema;
    try {
      assistantSchema = await api.assistantSchema();
    } catch {
      assistantSchema = { disponible: false, moteur: "" };
    }
    return assistantSchema;
  }
  /** Ouvre « Décrire » ; une phrase déjà tapée (dans « / ») est lue tout de suite. */
  function ouvrirDecrire(phrase = "") {
    menu = null;
    insertion = null;
    pagesOuvertes = false;
    revueOuverte = false;
    decoupageOuvert = false;
    editeur.selection = [];
    decrire = { phrase, etat: { genre: "repos" } };
    void connaitreLAssistant();
    if (phrase.trim()) void lireLaPhrase();
  }
  function fermerDecrire() {
    if (decrire === null) return;
    if (decrire.etat.genre === "encours") void api.arreterRevueSchema();
    demandeDecrire++;
    decrire = null;
    editeur.apercu = null;
    canevas?.focus();
  }
  /** L'aperçu arrive : le plan le cadre sous la phrase, et le lecteur d'écran lit ce qui est proposé. */
  function annoncerDecrire() {
    if (!apercuDecrire || !decrire || decrire.etat.genre !== "fait") return;
    const pas = decrire.etat.description.nonRepris.length + apercuDecrire.pose.refus.length;
    const geste = decrire.etat.description.lecteur === "application" ? "Poser" : "Appliquer";
    editeur.annonce = `${resumeDeLaPose(apercuDecrire.pose)} : proposé${pas > 0 ? ` ; ${pas} élément${pas > 1 ? "s" : ""} pas repris` : ""}. Rien n'est écrit avant « ${geste} ».`;
    // Le tiroir peut encore glisser : le plan se cadre une fois sa place connue.
    void Promise.allSettled((volet?.getAnimations({ subtree: true }) ?? []).map((x) => x.finished)).then(() =>
      requestAnimationFrame(() => requestAnimationFrame(() => canevas?.toutVoir())),
    );
  }
  /** Sans assistant (D1) : l'application lit les nombres et les types, et pose sans câbles. */
  function lireSansAssistant() {
    if (!decrire) return;
    demandeDecrire++;
    decrire.etat = { genre: "fait", description: lirePhrase(decrire.phrase, editeur.schema.equipements.map((e) => e.nom)) };
    void tick().then(annoncerDecrire);
  }
  async function lireLaPhrase() {
    if (!decrire || !decrire.phrase.trim()) return;
    const numero = ++demandeDecrire;
    const assistant = await connaitreLAssistant();
    if (numero !== demandeDecrire || !decrire) return;
    if (!assistant.disponible) {
      lireSansAssistant();
      return;
    }
    decrire.etat = { genre: "encours" };
    editeur.annonce = "L'assistant lit la phrase…";
    try {
      const reponse = await api.decrireReseau(
        editeur.schema.titre,
        decrire.phrase.trim().slice(0, 1200),
        existantsDeLaPage(editeur.schema, editeur.pageMontree),
        TYPES.map((t) => `${t.type} (${t.nom})`),
      );
      if (numero !== demandeDecrire || !decrire) return;
      if (reponse.etat === "ok") {
        decrire.etat = { genre: "fait", description: descriptionDeLAssistant(reponse.description) };
        void tick().then(annoncerDecrire);
      } else if (reponse.etat === "panne") decrire.etat = { genre: "panne", titre: reponse.titre, aide: reponse.aide };
      else decrire.etat = { genre: "repos" };
    } catch (erreur) {
      if (numero === demandeDecrire && decrire) decrire.etat = { genre: "panne", titre: "La demande n'a pas abouti.", aide: messageErreur(erreur) };
    }
  }
  function arreterDecrire() {
    if (!decrire) return;
    void api.arreterRevueSchema();
    demandeDecrire++;
    decrire.etat = { genre: "repos" };
  }
  /** Pose d'un seul geste ce que l'aperçu montre : un Ctrl+Z retire le tout. */
  function appliquerDecrire() {
    if (!decrire || decrire.etat.genre !== "fait" || !apercuDecrire) return;
    const p = apercuDecrire.pose;
    if (p.equipements + p.cables + p.relations + p.zones + p.vlans === 0) return;
    const [description, page, resume] = [decrire.etat.description, editeur.pageMontree, resumeDeLaPose(p)];
    if (!editeur.appliquerDeLApercu((s) => void poser(s, description, page), `${resume} : posés. Ctrl+Z retire le tout.`)) return;
    demandeDecrire++;
    decrire = null;
    editeur.apercu = null;
    requestAnimationFrame(() => canevas?.toutVoir());
  }
  const calquePanne = $derived(
    simulation
      ? {
          pannes: new Set(simulation.pannes),
          coupes: new Set(simulation.coupes),
          cables: new Set(simulation.cables),
          resume:
            resumeDeLaPanne(editeur.schema, simulation) +
            (traficCalcule && simulation.pannes.length > 0 ? ` · ${traficCalcule.relayes.length} relayé${traficCalcule.relayes.length > 1 ? "s" : ""}` : ""),
        }
      : null,
  );
  // --- Présentation (53B) : le plan seul, en lecture ; rien n'est écrit dans le schéma ---

  /** La vue présentée ; `null` hors présentation. */
  let legendeMontree = $state(false);
  /** Ce qu'un clic vient d'ouvrir : la fiche d'un équipement, ou la phrase d'un point de la revue. */
  let bulle = $state<{ titre: string; lignes: string[]; x: number; y: number } | null>(null);
  let menuPresente = $state<{ id: string; nom: string; x: number; y: number } | null>(null);
  let cadreDuPlan = $state<HTMLDivElement>();
  const peutPresenter = $derived(pret && !exercice && !memoire && !comparaison && !editeur.fige && presente === null && !estVide(editeur.schema));
  const pointsPresentes = $derived(presente === "securite" ? pointsDeSecurite(editeur.schema) : []);
  const cartouchePresente = $derived.by(() => {
    if (presente === null) return null;
    const c = cartoucheDe(editeur.schema, simplifie ? vueDe("simplifiee") : vueDe(vueDuModele(presente)), editeur.pageMontree, "");
    return presente === "securite" && !simplifie ? { ...c, sousTitre: `Schéma réseau · vue ${nomDeLaVue(presente).toLowerCase()}` } : c;
  });
  const legendePresente = $derived(
    presente !== null && legendeMontree ? legendeDe(editeur.apercu?.schema ?? editeur.schema, simplifie ? vueDe("simplifiee") : vueDe(vueDuModele(presente)), editeur.pageMontree) : null,
  );

  /** La vue présentée se dessine sur une copie du schéma : la vue du schéma, elle, ne change pas. */
  function montrerLaVue(vue: VuePresentee) {
    presente = vue;
    bulle = null;
    editeur.apercu = { schema: { ...($state.snapshot(editeur.schema) as Schema), vue: vueDuModele(vue) }, marques: new Map() };
  }
  /**
   * Le plan vient de changer de taille : il se cadre une fois sa nouvelle place mesurée, puis encore quand la fenêtre a
   * pris ou quitté le plein écran (elle change de taille après). Les autres pages oublient leur cadrage : vues dans
   * l'autre mode, elles garderaient un zoom fait pour une autre taille ; elles se cadrent entières à leur prochaine visite.
   */
  function cadrerApresLaMiseEnPage() {
    canevas?.toutVoirApresLeRedimensionnement();
    void tick().then(() => requestAnimationFrame(() => requestAnimationFrame(() => canevas?.toutVoir())));
  }
  function presenter() {
    if (!peutPresenter) return;
    menu = null;
    menuEquipement = null;
    reposer();
    revueOuverte = false;
    decoupageOuvert = false;
    rechercheOuverte = false;
    editeur.selection = [];
    // Ce qui attendait d'être enregistré part d'abord : un plan présenté ne s'enregistre plus.
    void editeur.enregistrer();
    montrerLaVue(vueDeDepart(editeur.schema));
    void api.presenterSchema(true).catch(() => undefined);
    cadrerApresLaMiseEnPage();
  }
  function quitterPresentation() {
    if (presente === null) return;
    presente = null;
    pannes = null;
    bulle = null;
    menuPresente = null;
    legendeMontree = false;
    editeur.apercu = null;
    void api.presenterSchema(false).catch(() => undefined);
    cadrerApresLaMiseEnPage();
  }
  /** La page d'à côté, en présentation : par ← et →, ou par la bascule de la pilule. Au bout, rien ne bouge. */
  function tournerLaPage(sens: -1 | 1) {
    const voisine = pageVoisine(editeur.schema, editeur.pageMontree, sens);
    if (!voisine) return;
    bulle = null;
    menuPresente = null;
    pannes = null;
    editeur.montrerPage(voisine);
    cadrerApresLaMiseEnPage();
  }
  const pagesPresentees = $derived.by(() => {
    const pages = pagesDe(editeur.schema);
    const rang = pages.findIndex((p) => p.id === editeur.pageMontree);
    return presente !== null && pages.length > 1 && rang >= 0 ? { nom: pages[rang]?.nom ?? "", rang: rang + 1, total: pages.length } : null;
  });
  /** Échap, en présentation : ce qui est ouvert se ferme d'abord, puis la simulation, puis la présentation. */
  function echapEnPresentation() {
    if (menuPresente) menuPresente = null;
    else if (bulle) bulle = null;
    else if (pannes !== null) pannes = null;
    else quitterPresentation();
  }
  /** Où poser une bulle : sous l'objet du plan, en pixels depuis le coin du plan. */
  function sousLObjet(selecteur: string): { x: number; y: number } | null {
    const objet = cadreDuPlan?.querySelector(selecteur)?.getBoundingClientRect();
    const cadre = cadreDuPlan?.getBoundingClientRect();
    if (!objet || !cadre) return null;
    return { x: Math.min(Math.max(objet.left + objet.width / 2 - cadre.left, 90), cadre.width - 90), y: Math.min(objet.bottom - cadre.top, cadre.height - 130) };
  }
  /** Un clic sur un équipement, en présentation : son nom, son adresse, son rôle. */
  function montrerLaFiche(id: string) {
    const equipement = editeur.vuePage.equipements.find((e) => e.id === id);
    const ou = equipement ? sousLObjet(`svg.canevas g.equipement[data-id="${CSS.escape(id)}"]`) : null;
    if (!equipement || !ou) return;
    const fiche = ficheDe(equipement);
    bulle = bulle?.titre === fiche.nom && bulle.lignes.includes(fiche.role) ? null : { titre: fiche.nom, lignes: [...(fiche.adresse ? [fiche.adresse] : []), fiche.role], ...ou };
  }
  /** Un clic sur une pastille de la vue « Sécurité » : le point, en une phrase. */
  function direLePoint(objet: string) {
    const point = pointsPresentes.find((p) => p.objet === objet);
    const ou = point ? sousLObjet(`svg.canevas g.repere[data-repere="${CSS.escape(objet)}"]`) : null;
    if (!point || !ou) return;
    bulle = { titre: `Point ${point.numero}`, lignes: [point.phrase], ...ou };
  }
  onMount(() => {
    // Le menu de l'application se replie pendant qu'un schéma se modifie (rangée 54, N1), et revient à la fermeture.
    void api.editerSchema(true).catch(() => undefined);
    return () => {
      void api.editerSchema(false).catch(() => undefined);
      // L'éditeur se ferme en pleine présentation : la fenêtre de l'application revient comme elle était.
      if (presente !== null) void api.presenterSchema(false).catch(() => undefined);
    };
  });

  // --- Découper en pages (52F) : une proposition dans le volet ; rien n'est écrit avant « Créer » ---

  let decoupageOuvert = $state(false);
  /** Ouvre la proposition pour une page : celle montrée, ou celle que désigne une carte de la revue. */
  function ouvrirDecoupage(page = editeur.pageMontree) {
    menu = null;
    if (page !== editeur.pageMontree) editeur.montrerPage(page);
    editeur.selection = [];
    decoupageOuvert = true;
    voletOuvert = true;
  }
  function creerLesPages(choix: ChoixDeDecoupage) {
    const n = choix.pages.length;
    if (!editeur.agir((s) => void decouper(s, editeur.pageMontree, choix), `${n} page${n > 1 ? "s créées" : " créée"} d'après les rôles : Ctrl+Z ${n > 1 ? "les" : "la"} retire.`)) return;
    decoupageOuvert = false;
    requestAnimationFrame(() => canevas?.toutVoir());
  }

  function ouvrirSimulation(ids: string[]) {
    decoupageOuvert = false;
    if (pannes === null) {
      retourALaRevue = revueOuverte;
      figeAvantLaSimulation = editeur.fige;
    }
    reposer();
    revueOuverte = false;
    editeur.selection = [];
    // Ce qui attendait d'être enregistré part d'abord : un schéma figé ne s'enregistre plus.
    void editeur.enregistrer();
    editeur.fige = true;
    voletOuvert = true;
    pannes = ids;
  }
  function quitterSimulation() {
    if (pannes === null) return;
    pannes = null;
    editeur.fige = figeAvantLaSimulation;
    if (retourALaRevue) ouvrirRevue(true);
  }
  /** Un clic sur le plan : cet élément seul en panne ; Maj+clic l'ajoute aux autres, ou l'en retire. */
  function mettreEnPanne(id: string, ajouter: boolean) {
    if (pannes === null || !(editeur.schema.equipements.some((e) => e.id === id) || editeur.schema.liens.some((l) => l.id === id))) return;
    pannes = !ajouter ? [id] : pannes.includes(id) ? pannes.filter((p) => p !== id) : [...pannes, id];
  }

  function ouvrirLaCarte(objet: string) {
    if (revueOuverte) {
      panneauRevue?.ouvrirLePoint(objet);
      return;
    }
    ouvrirRevue(true);
    void tick().then(() => panneauRevue?.ouvrirLePoint(objet));
  }
  let placesProposees = $state<ReadonlyMap<string, { x: number; y: number }> | null>(null);
  function ouvrirRevue(ouverte = !revueOuverte) {
    menu = null;
    revueOuverte = ouverte;
    decoupageOuvert = false;
    if (ouverte) voletOuvert = true;
  }

  /** Choisit un objet et l'amène au centre du plan. */
  function montrer(id: string) {
    editeur.selection = [id];
    canevas?.montrer(id);
  }

  async function exporterPlanIp(csv: string) {
    const dossier = await api.choisirDossier("Dossier où enregistrer le plan d'adressage");
    if (!dossier) return;
    try {
      // Marque UTF-8 : un tableur lit alors les accents.
      const octets = new TextEncoder().encode(`﻿${csv}`);
      const chemin = await api.exporterSchema(dossier, `${schema.titre || "Schéma réseau"} - plan IP.csv`, octets);
      editeur.annonce = `Plan IP exporté : ${chemin}.${avisEnClair(await coffreChiffre(), "fichier")}`;
    } catch (err) {
      editeur.annonce = `Export impossible : ${messageErreur(err)}`;
    }
  }

  /** Câbles proposés à l'outil Câble du mode avancé (comme la boîte des simulateurs). */
  const TYPES_CABLE: { valeur: Support | "auto"; nom: string }[] = [
    { valeur: "auto", nom: "Automatique (d'après les ports)" },
    ...SUPPORTS.filter((x) => x.valeur !== "personnalise"),
  ];

  function prendreCable(support: Support | "auto") {
    reposer();
    editeur.selection = [];
    editeur.cable = { support, depart: null };
  }

  function prendreRelation(genre: GenreRelation) {
    prendreOutil("relation");
    genreRelation = genre;
  }

  /** Équipements de la sélection, hors verrouillés quand on les retire. */
  const equipementsChoisis = () =>
    new Set(editeur.selection.filter((x) => schema.equipements.some((e) => e.id === x)));

  function retirerSelection() {
    if (editeur.selection.length === 0) return;
    const choisis = new Set(editeur.selection);
    editeur.agir((s) => {
      // Mode simplifié : un port libéré ne garde pas le trunk posé par l'interrupteur de la bulle.
      if (simplifie) {
        effacer(s, choisis);
        return;
      }
      retirerEquipements(
        s,
        new Set(s.equipements.filter((e) => choisis.has(e.id) && !e.verrou).map((e) => e.id)),
      );
      s.liens = s.liens.filter((l) => !choisis.has(l.id));
      s.relations = s.relations.filter((r) => !choisis.has(r.id));
      s.groupes = s.groupes.filter((g) => !choisis.has(g.id) || g.verrou);
      s.annotations = s.annotations.filter((n) => !choisis.has(n.id));
    }, "Retiré : Ctrl+Z pour annuler.");
    editeur.selection = [];
    canevas?.focus();
  }

  function dupliquerSelection() {
    const ids = equipementsChoisis();
    if (ids.size) editeur.agir((s) => (editeur.selection = dupliquerEquipements(s, ids)), "Dupliqué.");
  }

  function copierSelection() {
    const ids = equipementsChoisis();
    if (ids.size === 0) return;
    pressePapiers = copierEquipements(schema, ids);
    collages = 0;
    editeur.annonce = `Copié (${ids.size}) : Ctrl+V pour coller, ici ou dans un autre schéma.`;
  }

  /** Colle au centre du champ visible ; chaque collage suivant se décale un peu. */
  function coller() {
    const contenu = pressePapiers;
    if (!contenu || contenu.equipements.length === 0) return;
    const centre = canevas?.centre() ?? { x: 0, y: 0 };
    const xs = contenu.equipements.map((e) => e.position.x);
    const ys = contenu.equipements.map((e) => e.position.y);
    const milieu = { x: (Math.min(...xs) + Math.max(...xs)) / 2, y: (Math.min(...ys) + Math.max(...ys)) / 2 };
    collages++;
    const pas = (collages - 1) * (COTE / 2);
    const decalage = { x: Math.round(centre.x - milieu.x + pas), y: Math.round(centre.y - milieu.y + pas) };
    editeur.agir((s) => (editeur.selection = collerEquipements(s, contenu, decalage)), "Collé.");
  }
  let importOuvert = $state(false);

  // --- Sorties de commandes (35B) ---

  let commandesOuvertes = $state(false);
  /** Ce qui a été lu, et le compte rendu calculé sur une copie : rien n'est changé avant « Garder ». */
  let avantDeGarder = $state<{ lecture: Lecture; cible: string | null; page: string; bilan: Bilan; maintenant: Date } | null>(null);

  function lireCommandes(lecture: Lecture, cible: string | null, page: string) {
    const maintenant = new Date();
    const essai = $state.snapshot(editeur.schema) as Schema;
    const bilan = importerSorties(essai, lecture, { cible, page, maintenant });
    avantDeGarder = { lecture, cible, page, bilan, maintenant };
  }

  /** « Garder » : l'import, en une opération que Ctrl+Z défait ; la configuration lue est jointe à l'équipement. */
  async function garderCommandes(cochees: Set<string>) {
    const a = avantDeGarder;
    avantDeGarder = null;
    if (!a) return;
    let fait: Bilan | null = null;
    const reussi = editeur.agir((s) => {
      fait = importerSorties(s, a.lecture, { cible: a.cible, page: a.page, cochees, maintenant: a.maintenant, placer: placeLibre });
    });
    const bilan = fait as Bilan | null;
    if (!reussi || !bilan) return;
    editeur.selection = [bilan.equipement];
    canevas?.montrer(bilan.equipement);
    let jointe = "";
    if (a.lecture.configuration && editeur.id) {
      try {
        await editeur.enregistrer();
        await api.joindreConfig(editeur.id, bilan.equipement, "running-config", "importee", a.lecture.configuration);
        configs.revision++;
        jointe = " La configuration est jointe, dans l'onglet Inventaire.";
      } catch (e) {
        jointe = ` La configuration n'a pas pu être jointe : ${messageErreur(e)}.`;
      }
    }
    editeur.annonce = `Sorties de ${bilan.nomEquipement} importées : Ctrl+Z pour annuler.${jointe}`;
  }
  /** Le compte rendu d'un import draw.io : remplacé (déjà appliqué, annulable) ou à créer (rien encore dans le coffre). */
  let compteRendu = $state<{ schema: Schema; resultat: CompteRendu; remplace: boolean; images: ImageImportee[] } | null>(null);

  const schema = $derived(editeur.schema);
  /** Des flèches de services et flux existent : leur bouton se montre dans la barre d'outils. */
  const aDesFlux = $derived(schema.relations.some((r) => RELATIONS_DE_SERVICE.has(r.genre)));
  const fluxMontres = $derived(affichageDe(schema, vueDe(schema.vue)).flux);

  const nombreAvertissements = $derived(editeur.constats.filter((c) => c.niveau !== "manque").length);

  onMount(() => {
    dialogue.showModal();
    (async () => {
      try {
        if (id && (exercice || memoire)) {
          // L'exercice et la reconstruction lisent l'original, puis ne travaillent que sur leur copie en mémoire.
          original = lireSchema((await api.lireSchema(id)).texte).schema;
          if (exercice) tirerExercice(exercice);
          else demarrerMemoire();
        } else if (id) await editeur.ouvrir(id);
        else if (ancien !== null) editeur.ouvrirAncien(ancien, (nouveau) => onconverti?.(nouveau));
        pret = true;
        // Ce qui est à regarder d'un import est choisi d'emblée.
        const presents = choisis.filter((x) => editeur.schema.equipements.some((e) => e.id === x));
        if (presents.length > 0) {
          editeur.page = editeur.pageDe(presents[0] ?? "") ?? "";
          editeur.selection = presents;
          // Un équipement ouvert depuis une fiche (34D) ou trouvé : en mode avancé, son volet s'ouvre sur lui.
          if (!simplifie && presents.length === 1) voletOuvert = true;
        } else if (page && pagesDe(editeur.schema).some((p) => p.id === page)) {
          editeur.montrerPage(page);
        }
        // Le plan prend la main dès qu'il est posé, dans le même élan : les raccourcis du clavier valent tout de suite, et
        // rien de ce qu'on ouvre aussitôt après (un menu, une fenêtre) ne se voit reprendre la main une image plus tard.
        await tick();
        canevas?.focus();
      } catch (e) {
        erreur = `Ouverture impossible : ${messageErreur(e)}`;
      }
    })();
  });

  // Avant le verrouillage du coffre, l'application demande de finir : le schéma ouvert s'enregistre, et dit ce qu'il en reste.
  onMount(() => inscrireEditeur(() => editeur.finir()));
  // Les échanges de pages entre schémas (31D) lisent et modifient le schéma ouvert par l'éditeur, jamais par son fichier.
  onMount(() => inscrireSchemaOuvert(editeur));

  // --- Échanges entre schémas : réunir (31C), ajouter des pages d'un autre, envoyer une page ailleurs (31D) ---

  let reunirOuvert = $state(false);
  let autresPagesOuvert = $state(false);
  let envoi = $state<{ page: string; deplacer: boolean } | null>(null);

  /**
   * Une fenêtre d'échange fermée : ce qui avait la main (un menu, un onglet) a pu disparaître ; le plan la reprend, et
   * Ctrl+Z y annule tout de suite ce qui vient d'être fait.
   */
  function rendreLaMain() {
    requestAnimationFrame(() => {
      if (!dialogue?.contains(document.activeElement)) canevas?.focus();
    });
  }

  /**
   * « Copier dans un nouveau schéma » : il est créé dans le coffre, celui-ci ne change pas. « Détacher en un nouveau
   * schéma » : la page quitte ensuite celui-ci, avec ses câbles vers les autres pages ; Ctrl+Z l'y rend (le nouveau
   * schéma, lui, reste). Rien n'est retiré si la création échoue.
   */
  async function nouveauSchemaDeLaPage(page: string, detacher = false) {
    try {
      const { schema: nouveau, transfert } = schemaDeLaPage($state.snapshot(editeur.schema) as Schema, page);
      await creerEchange(nouveau);
      const n = transfert.cablesRetires;
      if (detacher) {
        const coupes = n > 0 ? ` ${n > 1 ? `${n} câbles vers d'autres pages sont retirés` : "1 câble vers une autre page est retiré"}.` : "";
        editeur.retirerPages(
          [page],
          `Page détachée : « ${nouveau.titre} » est un schéma à part, dans la liste des schémas.${coupes} Ctrl+Z la rend ici.`,
        );
        // Son onglet est parti avec elle : le plan reprend la main, et Ctrl+Z vaut tout de suite.
        rendreLaMain();
        return;
      }
      const reste = n > 0 ? ` ${n > 1 ? `${n} câbles vers d'autres pages n'y sont pas` : "1 câble vers une autre page n'y est pas"}.` : "";
      editeur.annonce = `Nouveau schéma « ${nouveau.titre} » créé : il est dans la liste des schémas.${reste}`;
    } catch (e) {
      editeur.annonce = `Nouveau schéma impossible : ${messageErreur(e)}`;
    }
  }

  // L'annonce disparaît d'elle-même.
  $effect(() => {
    if (!editeur.annonce) return;
    const minuterie = setTimeout(() => (editeur.annonce = null), 5000);
    return () => clearTimeout(minuterie);
  });

  async function fermer() {
    await editeur.enregistrer();
    if (editeur.sauvegarde === "erreur" || editeur.sauvegarde === "conflit") {
      editeur.annonce =
        "Le schéma n'est pas enregistré : réglez le problème indiqué en haut avant de fermer.";
      return;
    }
    dialogue.close();
  }

  /** Une place libre près de `centre` (en spirale, de 120 en 120), pour ne recouvrir aucun équipement. */
  function placeLibre(centre: Point): Point {
    const occupee = (p: Point) =>
      editeur.vuePage.equipements.some((e) => Math.abs(e.position.x - p.x) < 100 && Math.abs(e.position.y - p.y) < 90);
    for (let rayon = 0; rayon <= 6; rayon++) {
      for (let dx = -rayon; dx <= rayon; dx++) {
        for (let dy = -rayon; dy <= rayon; dy++) {
          if (Math.max(Math.abs(dx), Math.abs(dy)) !== rayon) continue;
          const p = { x: centre.x + dx * 120, y: centre.y + dy * 120 };
          if (!occupee(p)) return p;
        }
      }
    }
    return centre;
  }

  function ajouter(genre: string, ou?: Point) {
    const centre = canevas?.centre() ?? { x: 0, y: 0 };
    const point = ou ?? (genre.startsWith("type:") ? placeLibre(centre) : centre);
    let nouveau = "";
    let colles: string[] = [];
    editeur.agir((s) => {
      if (genre.startsWith("type:")) {
        nouveau = creerEquipement(s, genre.slice(5), point).id;
      } else if (genre.startsWith("groupe:")) {
        nouveau = nouvelId("g");
        const genreGroupe = genre.slice(7) as "site";
        s.groupes.push({
          id: nouveau,
          nom:
            { site: "Site", batiment: "Bâtiment", salle: "Salle", zone: "Zone", groupe: "Groupe" }[
              genreGroupe
            ] ?? "Groupe",
          genre: genreGroupe,
          membres: [],
          position: { x: point.x - 160, y: point.y - 100 },
          taille: { largeur: 320, hauteur: 200 },
        });
      } else if (genre.startsWith("gabarit:")) {
        // Modèle de topologie (D48) : collé centré sur le point, noms et adresses gardés.
        const contenu = GABARITS.find((g) => g.id === genre.slice(8))?.construire();
        if (!contenu) return;
        const xs = contenu.equipements.map((x) => x.position.x);
        const ys = contenu.equipements.map((x) => x.position.y);
        const decalage = {
          x: Math.round(point.x - (Math.min(...xs) + Math.max(...xs)) / 2),
          y: Math.round(point.y - (Math.min(...ys) + Math.max(...ys)) / 2),
        };
        colles = collerEquipements(s, contenu, decalage, { suffixe: "", adresses: true });
      } else if (genre.startsWith("annotation")) {
        nouveau = nouvelId("n");
        const forme = genre.split(":")[1] ?? "note";
        if (forme === "rectangle" || forme === "ellipse") {
          s.annotations.push({
            id: nouveau,
            texte: "Zone",
            forme,
            position: { x: point.x - 120, y: point.y - 80 },
            largeur: 240,
            hauteur: 160,
            couleur: "#1f62b0",
          });
        } else if (forme === "fleche") {
          s.annotations.push({
            id: nouveau,
            texte: "",
            forme,
            position: { x: point.x - 80, y: point.y },
            vers: { x: point.x + 80, y: point.y },
            couleur: "#c0392b",
          });
        } else if (forme === "texte") {
          s.annotations.push({ id: nouveau, texte: "Texte", forme, position: point, taille: 18 });
        } else s.annotations.push({ id: nouveau, texte: "Annotation", position: point });
      }
    });
    if (nouveau) editeur.selection = [nouveau];
    if (colles.length) {
      editeur.selection = colles;
      editeur.annonce = "Modèle inséré : Ctrl+Z pour le retirer.";
    }
    // Posé depuis le plateau au clavier : on dit ce qui est arrivé, et où.
    if (nouveau && !ou && genre.startsWith("type:")) {
      const nom = schema.equipements.find((e) => e.id === nouveau)?.nom ?? "";
      editeur.annonce = `${definition(genre.slice(5)).nom} posé au centre du plan : ${nom}.`;
    }
  }

  function clavier(evenement: KeyboardEvent) {
    const cible = evenement.target as HTMLElement;
    const saisie = cible.closest("input, textarea, select, [contenteditable]");
    const ctrl = evenement.ctrlKey || evenement.metaKey;
    // La présentation (53B) se regarde : Échap, P ou F la quitte, L montre la légende, ← et → changent de page.
    if (presente !== null) {
      if (saisie || ctrl || evenement.altKey) return;
      const touche = evenement.key.toLowerCase();
      if (evenement.key === "Escape") {
        evenement.preventDefault();
        echapEnPresentation();
      } else if (touche === "f" || touche === "p") {
        evenement.preventDefault();
        quitterPresentation();
      } else if (touche === "l") {
        evenement.preventDefault();
        legendeMontree = !legendeMontree;
      } else if (touche === "t") {
        evenement.preventDefault();
        basculerTrafic();
      } else if ((evenement.key === "ArrowLeft" || evenement.key === "ArrowRight") && !evenement.shiftKey) {
        evenement.preventDefault();
        tournerLaPage(evenement.key === "ArrowLeft" ? -1 : 1);
      }
      return;
    }
    // La simulation de panne se regarde : Échap la quitte, rien d'autre ne sert.
    if (pannes !== null) {
      if (!saisie && evenement.key === "Escape" && !menu && !menuEquipement) {
        evenement.preventDefault();
        quitterSimulation();
      } else if (!saisie && !ctrl && !evenement.altKey && evenement.key.toLowerCase() === "t") {
        // T : le trafic et son relais (58C).
        evenement.preventDefault();
        basculerTrafic();
      }
      return;
    }
    // « Décrire » se ferme d'un Échap, sans rien poser.
    if (decrire && !saisie && evenement.key === "Escape" && !menu && !menuEquipement) {
      evenement.preventDefault();
      fermerDecrire();
      return;
    }
    // La proposition de découpage se ferme d'un Échap, comme un menu.
    if (decoupageOuvert && !saisie && evenement.key === "Escape" && !menu && !menuEquipement && editeur.selection.length === 0) {
      evenement.preventDefault();
      decoupageOuvert = false;
      return;
    }
    // L'exercice, et un schéma refait une fois comparé, se regardent : seuls Échap (rien de choisi) et la recherche servent.
    if (exercice || comparaison) {
      if (ctrl && evenement.key.toLowerCase() === "f") {
        evenement.preventDefault();
        rechercheOuverte = true;
      } else if (!saisie && evenement.key === "Escape" && editeur.selection.length > 0) {
        evenement.preventDefault();
        editeur.selection = [];
      }
      return;
    }
    if (ctrl && evenement.key.toLowerCase() === "s") {
      evenement.preventDefault();
      void editeur.enregistrer();
      return;
    }
    if (ctrl && evenement.key.toLowerCase() === "f") {
      evenement.preventDefault();
      rechercheOuverte = true;
      return;
    }
    if (saisie) return;
    // P : présenter (53B) ; F pose un pare-feu depuis la rangée 54.
    if (!ctrl && !evenement.altKey && !evenement.shiftKey && evenement.key.toLowerCase() === "p" && peutPresenter) {
      evenement.preventDefault();
      presenter();
      return;
    }
    if (ctrl && !evenement.shiftKey && evenement.key.toLowerCase() === "z") {
      evenement.preventDefault();
      editeur.annuler();
    } else if (
      ctrl &&
      (evenement.key.toLowerCase() === "y" || (evenement.shiftKey && evenement.key.toLowerCase() === "z"))
    ) {
      evenement.preventDefault();
      editeur.retablir();
    } else if (ctrl && evenement.key.toLowerCase() === "a") {
      evenement.preventDefault();
      editeur.toutChoisir();
    } else if (ctrl && evenement.key.toLowerCase() === "g") {
      // Ctrl+G groupe la sélection, Ctrl+Maj+G la dégroupe.
      evenement.preventDefault();
      if (evenement.shiftKey) editeur.degrouper();
      else editeur.grouper();
    } else if (ctrl && evenement.key.toLowerCase() === "d") {
      evenement.preventDefault();
      dupliquerSelection();
    } else if (ctrl && evenement.key.toLowerCase() === "c") {
      if (equipementsChoisis().size === 0) return;
      evenement.preventDefault();
      copierSelection();
    } else if (ctrl && evenement.key.toLowerCase() === "v") {
      if (!pressePapiers) return;
      evenement.preventDefault();
      coller();
    } else if (evenement.key === "Delete" || evenement.key === "Backspace") {
      if (editeur.selection.length === 0) return;
      evenement.preventDefault();
      retirerSelection();
    } else if (evenement.key === "Escape" && pagesOuvertes) {
      evenement.preventDefault();
      pagesOuvertes = false;
    } else if (evenement.key === "Escape" && (menu || pose || outil !== "choisir")) {
      // Échap repose d'abord ce qu'on tenait : un menu, une tuile, un outil.
      evenement.preventDefault();
      if (menu) menu = null;
      else reposer();
    } else if (evenement.key === "Escape" && flottant && tiroirOuvert && !revueOuverte && !decoupageOuvert && (editeur.selection.length > 0 || voletOuvert)) {
      // Échap referme d'abord le tiroir : ce qui est choisi le reste (54D). Un second Échap le lâche.
      evenement.preventDefault();
      fermerTiroir();
    } else if (evenement.key === "Escape" && editeur.selection.length > 0) {
      evenement.preventDefault();
      editeur.selection = [];
    } else if (evenement.key.startsWith("Arrow") && evenement.altKey && editeur.selection.length === 1) {
      // Alt+flèches sur un câble ou une relation courbe (37C) : la courbure, de 10 en 10 (Maj : au pixel). Alt+←
      // ne ramène jamais en arrière dans le moteur.
      evenement.preventDefault();
      const id = editeur.selection[0] ?? "";
      const direction = {
        x: evenement.key === "ArrowRight" ? 1 : evenement.key === "ArrowLeft" ? -1 : 0,
        y: evenement.key === "ArrowDown" ? 1 : evenement.key === "ArrowUp" ? -1 : 0,
      };
      const pas = evenement.shiftKey ? 1 : 10;
      // Rien ne s'annule quand rien ne change : on essaie d'abord sur une copie.
      let courbure = courber($state.snapshot(editeur.schema) as Schema, id, pas, direction);
      if (courbure !== undefined)
        editeur.agir((s) => {
          courbure = courber(s, id, pas, direction);
        });
      editeur.annonce =
        courbure === undefined
          ? "Alt+flèches règle la courbure d'un câble ou d'une relation courbe, sans point de passage."
          : `Courbure : ${courbure} pixels.`;
    } else if (evenement.key.startsWith("Arrow") && editeur.selection.length > 0) {
      evenement.preventDefault();
      const choisis = new Set(editeur.selection);
      // Des textes et des zones seuls : petits pas, Maj pour les grands. Avec des équipements : la grille, Maj au pixel.
      const libres = schema.annotations.filter((n) => choisis.has(n.id)).length === choisis.size;
      const pas = libres ? (evenement.shiftKey ? 50 : 10) : evenement.shiftKey ? 1 : 20;
      const dx = evenement.key === "ArrowLeft" ? -pas : evenement.key === "ArrowRight" ? pas : 0;
      const dy = evenement.key === "ArrowUp" ? -pas : evenement.key === "ArrowDown" ? pas : 0;
      editeur.agir((s) => {
        for (const e of s.equipements)
          if (choisis.has(e.id) && !e.verrou) e.position = { x: e.position.x + dx, y: e.position.y + dy };
        for (const n of s.annotations) {
          // Un fond verrouillé ne bouge pas, même choisi (53E).
          if (!choisis.has(n.id) || estVerrouillee(n)) continue;
          n.position = { x: n.position.x + dx, y: n.position.y + dy };
          if (n.vers) n.vers = { x: n.vers.x + dx, y: n.vers.y + dy };
        }
      });
    } else if (
      !simplifie &&
      evenement.key.toLowerCase() === "c" &&
      !ctrl &&
      editeur.selection.length === 1 &&
      schema.equipements.some((e) => e.id === editeur.selection[0])
    ) {
      evenement.preventDefault();
      connexion = { source: editeur.selection[0] ?? null, destination: null };
    } else if (!ctrl && !evenement.altKey && !evenement.defaultPrevented && !editeur.fige && (evenement.key === "/" || evenement.key.toLowerCase() === "a")) {
      // « / » : l'insertion rapide sous le pointeur ; A : le catalogue (54C). Dans les deux modes.
      evenement.preventDefault();
      if (evenement.key === "/") ouvrirInsertion();
      else {
        pagesOuvertes = false;
        menu = menu === "catalogue" ? null : "catalogue";
      }
    } else if (!simplifie && !exercice && !comparaison && !ctrl && !evenement.altKey && !evenement.defaultPrevented && !editeur.fige && !canevas?.uneEtiquetteEstChoisie()) {
      // Les lettres des outils (53C) : V toujours ; C, R, Z, T, et S et F (un switch, un pare-feu : Q1) quand rien n'est choisi, pour garder leur sens d'avant
      // sur un équipement (la boîte de connexion) ou une étiquette (la tourner).
      const lettre = evenement.key.toLowerCase();
      const libre = editeur.selection.length === 0;
      if (lettre === "v") prendreOutil("choisir");
      else if (lettre === "c" && libre) prendreCable("auto");
      else if (lettre === "r" && libre) prendreRelation(genreRelation);
      else if (lettre === "z" && libre) prendreForme(formeOutil);
      else if (lettre === "t" && libre) prendreOutil("texte");
      else if (lettre === "s" && libre) poserSousLePointeur("type:switch");
      else if (lettre === "f" && libre) poserSousLePointeur("type:pare-feu");
      else return;
      evenement.preventDefault();
    }
  }

  /**
   * Ce qui sort (image, impression) est ce qu'on voit : la page montrée, et en mode simplifié la vue simplifiée,
   * sans ports ni VLAN.
   */
  function sortie(image: boolean) {
    const instantane = $state.snapshot(schema);
    const page = editeur.pageMontree;
    return simplifie && image
      ? { schema: epurer(instantane), vue: vueDe("simplifiee"), page }
      : { schema: instantane, vue: undefined, page };
  }

  /** Exporte le schéma tel qu'il est à l'écran (SVG et PNG : couleurs claires, légende). */
  async function exporter(format: FormatExport, icones: IconesDrawio, feuille: Feuille) {
    // Le PDF (53B) passe par la fenêtre « Imprimer » : on y choisit l'imprimante PDF de Windows.
    if (estPdf(format)) return imprimer({ ...feuille, clair: true });
    try {
      // Le fichier draw.io porte le modèle entier, toutes ses pages, comme le JSON : il ne sort pas épuré.
      const { schema: aExporter, vue, page } = sortie(estImage(format));
      const chemin = await exporterSchema(aExporter, format, vue, icones, page, feuille);
      if (chemin) editeur.annonce = `Exporté : ${chemin}`;
    } catch (e) {
      editeur.annonce = `Export impossible : ${messageErreur(e)}`;
    }
  }

  /** « Configuration (texte) » (59B) : un squelette par équipement choisi, dans un même dossier. */
  async function exporterConfigs(ids: string[]) {
    const equipements = ids.flatMap((id) => editeur.schema.equipements.find((e) => e.id === id) ?? []);
    if (equipements.length === 0) return;
    const dossier = await api.choisirDossier(`Dossier où enregistrer ${equipements.length > 1 ? "les configurations" : "la configuration"}`);
    if (!dossier) return;
    const le = new Date();
    try {
      for (const e of equipements) await api.exporterSchema(dossier, fichierDuSquelette(e), new TextEncoder().encode(squeletteIos(editeur.schema, e, le)));
      editeur.annonce = `${equipements.length} configuration${equipements.length > 1 ? "s enregistrées" : " enregistrée"} : ${dossier}`;
    } catch (e) {
      editeur.annonce = `Export impossible : ${messageErreur(e)}`;
    }
  }

  /** « Imprimer… » : d'abord ce que la feuille porte (52E), puis la fenêtre « Imprimer » de l'application. */
  function demanderImpression() {
    menu = null;
    if (estVide(schema)) {
      editeur.annonce = "Ce schéma est vide : rien à imprimer.";
      return;
    }
    impressionOuverte = true;
  }

  async function imprimer(feuille: Feuille) {
    menu = null;
    // Toutes les pages s'impriment, une par feuille : seul un schéma sans aucun équipement n'a rien à imprimer.
    if (estVide(schema)) {
      editeur.annonce = "Ce schéma est vide : rien à imprimer.";
      return;
    }
    try {
      const { schema: aImprimer, vue, page } = sortie(true);
      const parti = await imprimerSchema(aImprimer, vue, page, feuille);
      if (parti) editeur.annonce = parti;
    } catch (e) {
      editeur.annonce = `Impression impossible : ${messageErreur(e)}`;
    }
  }

  function importer() {
    menu = null;
    importOuvert = true;
  }

  /**
   * Le fichier choisi, dans un nouveau schéma ou à la place de celui-ci. Un modèle de kyfRev entre tout de suite ;
   * un fichier draw.io passe par son compte rendu : à la place de celui-ci, il est déjà appliqué (Ctrl+Z le défait) ;
   * dans un nouveau schéma, rien n'est créé avant « Garder ».
   */
  async function choisirImport(remplacer: boolean) {
    const chemin = await api.choisirFichierSchema();
    if (!chemin) return;
    let importe: Importe;
    try {
      importe = await lireFichierChoisi(chemin);
    } catch (e) {
      editeur.annonce = `Import impossible : ${messageErreur(e)}`;
      return;
    }
    if (importe.erreurs.length > 0) {
      editeur.annonce = `Import refusé : ${importe.erreurs.length} erreur(s) de structure, dont « ${importe.erreurs[0]} ». Rien n'a été modifié.`;
      return;
    }
    const images = importe.images ?? [];
    if (!remplacer) {
      if (importe.compteRendu) compteRendu = { schema: importe.schema, resultat: importe.compteRendu, remplace: false, images };
      else await ouvrirImporte(importe.schema, []);
      return;
    }
    const refus = editeur.importer(ecrireSchema(importe.schema));
    if (refus) {
      editeur.annonce = refus;
      return;
    }
    requestAnimationFrame(() => canevas?.toutVoir());
    if (importe.compteRendu) compteRendu = { schema: importe.schema, resultat: importe.compteRendu, remplace: true, images };
    else editeur.annonce = "Schéma importé : le contenu a été remplacé (Ctrl+Z pour annuler).";
  }

  /** Crée dans le coffre la copie sécurisée (49C), puis l'ouvre à la place de ce schéma, enregistré d'abord et laissé tel quel. */
  async function ouvrirCopieSecurisee(copie: Schema) {
    try {
      const cree = await api.creerSchema(ecrireSchema({ ...copie, id: "" }));
      await editeur.enregistrer();
      ouvrirRevue(false);
      if (onouvrir) onouvrir(cree.id, []);
      else editeur.annonce = `« ${copie.titre} » créé : il est dans la liste des schémas.`;
    } catch (e) {
      editeur.annonce = `Copie impossible : ${messageErreur(e)}`;
    }
  }

  /** Crée le schéma importé dans le coffre, puis l'ouvre à la place de celui-ci (enregistré d'abord). */
  async function ouvrirImporte(importe: Schema, aChoisir: string[]) {
    try {
      const cree = await api.creerSchema(ecrireSchema({ ...importe, id: "" }));
      await editeur.enregistrer();
      if (onouvrir) onouvrir(cree.id, aChoisir);
      else editeur.annonce = `Schéma « ${importe.titre} » importé : il est dans la liste des schémas.`;
    } catch (e) {
      editeur.annonce = `Import impossible : ${messageErreur(e)}`;
    }
  }

  /**
   * La réponse au compte rendu : annuler ne garde rien, garder garde (les types choisis pour les formes inconnues, les
   * images d'un fichier Visio rangées dans le coffre), montrer garde et choisit les formes inconnues.
   */
  async function conclureImport(issue: "annuler" | "garder" | "montrer", choix = new Map<string, string>(), retenir = false) {
    if (!compteRendu) return;
    const { schema: importe, resultat, remplace, images } = compteRendu;
    compteRendu = null;
    if (issue === "annuler") {
      if (remplace) editeur.annuler();
      editeur.annonce = remplace ? "Import annulé : le contenu d'avant est revenu." : "Import annulé : rien n'a été créé.";
      return;
    }
    let renommees = new Map<string, string>();
    try {
      renommees = await rangerImages(images);
    } catch (e) {
      editeur.annonce = `Les images n'ont pas pu entrer dans le coffre : ${messageErreur(e)}`;
    }
    const aChoisir = issue === "montrer" ? resultat.inconnus : [];
    if (!remplace) {
      appliquerLesChoix(importe, { compteRendu: resultat }, choix, retenir);
      renommerImages(importe, renommees);
      void ouvrirImporte(importe, aChoisir);
      return;
    }
    // À la place : le contenu est déjà là ; les choix (et les noms d'images changés) s'y appliquent, Ctrl+Z les défait.
    const aFaire = choix.size > 0 || renommees.size > 0 || retenir;
    if (aFaire)
      editeur.agir((s) => {
        appliquerLesChoix(s, { compteRendu: resultat }, choix, retenir);
        renommerImages(s, renommees);
      });
    editeur.annonce = "Schéma importé : le contenu a été remplacé (Ctrl+Z pour annuler).";
    if (aChoisir.length > 0) {
      editeur.selection = aChoisir;
      const premier = aChoisir[0];
      if (premier) canevas?.montrer(premier);
    }
  }

  const libelleSauvegarde = $derived(
    {
      enregistre: "Enregistré",
      modifie: "Modifications en attente…",
      enregistrement: "Enregistrement…",
      erreur: "Non enregistré",
      conflit: "Conflit",
    }[editeur.sauvegarde],
  );
</script>

{#snippet iconeForme(valeur: EntreeForme["valeur"])}
  <svg width="30" height="22" viewBox="0 0 30 22" aria-hidden="true">
    {#if valeur === "boite"}<rect x="3" y="4" width="24" height="14" rx="2" />
    {:else if valeur === "ovale"}<ellipse cx="15" cy="11" rx="12" ry="7" />
    {:else if valeur === "nuage"}<path d="M8 18c-4 0-5-5-2-6-1-4 4-6 6-3 1-4 8-4 9 1 4 0 5 8 0 8z" />
    {:else if valeur === "cylindre"}<path d="M7 5c0-3 16-3 16 0v12c0 3-16 3-16 0zM7 5c0 3 16 3 16 0" />
    {:else if valeur === "rectangle"}<rect x="3" y="4" width="24" height="14" rx="3" stroke-dasharray="3 2" />
    {:else if valeur === "ellipse"}<ellipse cx="15" cy="11" rx="12" ry="7" stroke-dasharray="3 2" />
    {:else if valeur === "note"}<path d="M4 4h22v11H12l-5 4v-4H4z" />
    {:else}<path d="M5 17L24 5M24 5h-6M24 5v6" />{/if}
  </svg>
{/snippet}

<!-- « Forme ▾ » (37C) : il remplace « Zone » ; les formes, puis les zones et annotations d'avant. -->
{#snippet segmentsDeDensite(titre: string)}
  <div class="segments" role="group" aria-labelledby={titre}>
    {#each DENSITES as d (d.valeur)}
      <button
        type="button"
        aria-pressed={densiteDe(schema) === d.valeur}
        data-densite={d.valeur}
        title={d.valeur === "epure"
          ? "Un badge court par agrégat ou trunk ; les interfaces au survol"
          : d.valeur === "equilibre"
            ? "Les interfaces aux bouts des câbles et la pilule du mode"
            : "Tout ce qui est écrit sur les câbles, notes comprises"}
        onclick={() => reglerDensite(d.valeur)}>{d.nom}</button
      >
    {/each}
  </div>
{/snippet}

{#snippet segmentsDeTrace(etiquette: string)}
  <div class="segments" role="group" aria-labelledby={etiquette}>
    {#each TRACES_CABLES as t (t.valeur)}
      <button type="button" aria-pressed={traceCablesDe(schema) === t.valeur} data-trace={t.valeur} title="Câbles {t.nom.toLowerCase()}, pour tout le schéma ; un câble peut faire autrement, dans son volet" onclick={() => reglerCables(t.valeur)}>{t.nom}</button>
    {/each}
  </div>
{/snippet}

{#snippet boutonAjouter()}
  <button
    type="button"
    class="outil b-ajouter"
    aria-pressed={pose !== null}
    aria-expanded={menu === "catalogue"}
    aria-haspopup="dialog"
    data-outil="ajouter"
    title="Ajouter un équipement, un cadre ou un modèle (A) ; « / » sur le plan insère sous le pointeur"
    disabled={editeur.fige}
    onclick={() => (menu = menu === "catalogue" ? null : "catalogue")}
  >
    <Plus size={16} aria-hidden="true" />Ajouter <kbd class="touche" aria-hidden="true">A</kbd>
  </button>
{/snippet}

{#snippet boutonReorganiser()}
            <span class="ancre b-reorganiser">
              <button
                type="button"
                class="outil"
                aria-expanded={menu === "reorganiser"}
                aria-haspopup="menu"
                title="Réorganiser cette page : la topologie est reconnue à ses câbles, et la disposition qui lui va est proposée. Un seul geste, que Ctrl+Z annule."
                aria-label="Réorganiser"
                data-outil="reorganiser"
                disabled={editeur.fige}
                onclick={ouvrirReorganiser}
              >
                <LayoutDashboard size={16} aria-hidden="true" /><span class="nom-pilule">Réorganiser</span> <ChevronDown size={14} aria-hidden="true" />
              </button>
              {#if menu === "reorganiser"}
                <div class="menu menu-reorganiser" role="menu" aria-label="Réorganiser la page">
                  {#if apercuReorganisation}
                    <span class="titre-menu" aria-hidden="true">Topologie reconnue</span>
                    <p class="reconnue" data-topologie={apercuReorganisation.reconnue?.topologie ?? "aucune"}>
                      {#if apercuReorganisation.reconnue}
                        <strong>{nomReconnu(apercuReorganisation.reconnue)}</strong>
                        <span>{apercuReorganisation.reconnue.pourquoi.charAt(0).toUpperCase() + apercuReorganisation.reconnue.pourquoi.slice(1)}.</span>
                      {:else}
                        <span>Aucun câble sur cette page : rien à reconnaître.</span>
                      {/if}
                    </p>
                    <button type="button" role="menuitem" class="conseillee" data-disposition="conseillee" onclick={() => reorganiserLaPage()}>
                      Ranger en {nomDeLaDisposition(apercuReorganisation.conseillee).toLowerCase()} <span class="note">conseillé</span>
                    </button>
                    <hr />
                    <span class="titre-menu" aria-hidden="true">Autre disposition</span>
                    {#each DISPOSITIONS.filter((d) => d.valeur !== apercuReorganisation.conseillee) as d (d.valeur)}
                      <button type="button" role="menuitem" data-disposition={d.valeur} title={d.aide} onclick={() => reorganiserLaPage(d.valeur)}>{d.nom}</button>
                    {/each}
                    <hr />
                    <span class="titre-menu" aria-hidden="true">Assistant</span>
                    {#if assistantSchema?.disponible}
                      <button type="button" role="menuitem" data-geste="demander-topologie" aria-busy={demandeTopologie} disabled={demandeTopologie} onclick={() => void demanderLaTopologie()}>
                        {demandeTopologie ? "L'assistant lit le schéma…" : "Demander la topologie à l'assistant"}
                      </button>
                      <p class="aide-menu">Il recommande une des dix topologies et dit pourquoi ; l'application place.</p>
                    {:else}
                      <p class="aide-menu" data-assistant="absent">L'assistant n'est pas activé sur ce poste : la topologie est reconnue par l'application.</p>
                    {/if}
                  {:else}
                    <p class="aide-menu">Rien à réorganiser : il faut au moins deux équipements libres sur cette page.</p>
                  {/if}
                  <hr />
                  <span class="titre-menu" aria-hidden="true">Sans changer la disposition</span>
                  <button type="button" role="menuitem" data-geste="espacer" title="Tout s'écarte du centre de 18 % : les distances changent, pas les tailles. Sur les équipements choisis s'il y en a au moins deux, sinon sur toute la page." disabled={!peutEspacer} onclick={() => espacerLaPage(RAPPORT_ESPACER)}>Espacer</button>
                  <button type="button" role="menuitem" data-geste="resserrer" title="L'inverse exact d'« Espacer ». Grisé quand deux équipements se toucheraient." disabled={!peutSeResserrer} onclick={() => espacerLaPage(1 / RAPPORT_ESPACER)}>Resserrer</button>
                  <hr />
                  <button type="button" role="menuitem" data-geste="decouper-en-pages" title="Propose des pages d'après les rôles des équipements : rien n'est créé avant votre accord" onclick={() => ouvrirDecoupage()}>Découper en pages…</button>
                </div>
              {/if}
            </span>
{/snippet}

{#snippet menuAffichage()}
              {@const actuel = affichageDe(schema, vueDe(schema.vue))}
              <!-- Le seul endroit des étiquettes, du style des câbles et de la mini-carte. -->
              <div class="menu menu-affichage" role="group" aria-label="Affichage">
                <span class="titre-menu" id="etiquette-densite-menu">Étiquettes</span>
                <div class="densite-menu">{@render segmentsDeDensite("etiquette-densite-menu")}</div>
                <hr />
                {#each AFFICHAGES as a (a.valeur)}
                  <label>
                    <input type="checkbox" checked={actuel[a.valeur]} onchange={(ev) => basculerAffichage(a.valeur, ev.currentTarget.checked)} />
                    {a.nom}
                  </label>
                {/each}
                {#if AFFICHAGES.some((a) => schema.affichage?.[a.valeur] !== undefined)}
                  <hr />
                  <button type="button" onclick={affichageSelonLaVue}>Selon la vue</button>
                {/if}
                <hr />
                <span class="titre-menu" id="etiquette-cables-menu">Câbles</span>
                <div class="densite-menu">{@render segmentsDeTrace("etiquette-cables-menu")}</div>
                <hr />
                <span class="titre-menu" aria-hidden="true">Plan</span>
                <label>
                  <input type="checkbox" data-option="mini-carte" checked={miniCarte} onchange={(ev) => (miniCarte = ev.currentTarget.checked)} />
                  Mini-carte
                </label>
                <label>
                  <input type="checkbox" data-option="grille" checked={grille} onchange={(ev) => (grille = ev.currentTarget.checked)} />
                  Grille et aimantation
                </label>
              </div>
{/snippet}

{#snippet menuPlus()}
      <span class="ancre plus">
        <button type="button" class="outil carre" aria-label="Plus" aria-expanded={menu === "plus"} aria-haspopup="menu" title="Les autres outils et actions" onclick={() => (menu = menu === "plus" ? null : "plus")}>
          <Ellipsis size={18} aria-hidden="true" />
        </button>
        {#if menu === "plus"}
          <div class="menu a-droite menu-plus" class:vers-le-haut={memoire !== null} role="menu" aria-label="Autres outils et actions">
            {#if !memoire}
              <!-- Le mode de création (54B) : il quitte l'en-tête pour ce menu. -->
              <div class="segments mode" role="group" aria-label="Mode de création">
                {#each MODES as m (m.valeur)}
                  <button type="button" aria-pressed={mode === m.valeur} data-mode={m.valeur} onclick={() => changerMode(m.valeur)}>
                    {m.nom}
                  </button>
                {/each}
              </div>
              <hr />
            {/if}
            {#if !simplifie}
              <button
                type="button"
                role="menuitem"
                data-outil="diagnostic"
                title="Le schéma : {schema.equipements.length} équipement(s) · {schema.liens.length} lien(s) · {nombreAvertissements} point(s) à vérifier, dans le tiroir"
                onclick={() => {
                  menu = null;
                  editeur.selection = [];
                  voletOuvert = true;
                }}
              >
                Propriétés du schéma <span class="note">{nombreAvertissements} à vérifier</span>
              </button>
            {/if}
            <button type="button" role="menuitemcheckbox" aria-checked={rechercheOuverte} data-menu="chercher" onclick={() => { menu = null; rechercheOuverte = !rechercheOuverte; }}>
              Chercher dans le schéma <span class="note">Ctrl+F</span>
            </button>
            <hr />
            {#if simplifie}
              <button type="button" role="menuitemradio" aria-checked={outil === "effacer"} onclick={() => prendreOutil("effacer")}>Effacer</button>
              <hr />
            {:else}
              <!-- Fenêtre étroite (37D) : Texte, Relation et la vue passent ici ; la barre garde Choisir, Câble, Forme et Image. -->
              <span class="etroit-seulement">
                <span class="titre-menu" aria-hidden="true">Texte et média</span>
                <button type="button" role="menuitemradio" aria-checked={outil === "texte"} onclick={() => prendreOutil("texte")}>Texte</button>
                <button type="button" role="menuitem" onclick={() => prendreForme("note")}>Note</button>
                <button type="button" role="menuitem" onclick={() => prendreForme("fleche")}>Flèche</button>
                <button type="button" role="menuitem" data-menu="image" onclick={() => { menu = null; void poserUneImage(); }}>Image…</button>
                <hr />
                {#each GROUPES_RELATION as groupe, rang (groupe.nom)}
                  {#if rang > 0}<hr />{/if}
                  <span class="titre-menu" aria-hidden="true">Relation · {groupe.nom.toLowerCase()}</span>
                  {#each groupe.genres as g (g)}
                    <button type="button" role="menuitemradio" aria-checked={outil === "relation" && genreRelation === g} onclick={() => prendreRelation(g)}>{nomDuGenreDeRelation(g)}</button>
                  {/each}
                {/each}
                <hr />
                <span class="titre-menu" aria-hidden="true">Vues</span>
                {#each VUES as v (v.id)}
                  <button type="button" role="menuitemradio" aria-checked={schema.vue === v.id} onclick={() => { menu = null; editeur.changerVue(v.id); }}>Vue {v.nom.toLowerCase()}</button>
                {/each}
                <hr />
              </span>
              <!-- Sous 1000 px, « Revue » quitte l'en-tête pour ce menu. -->
              <button type="button" role="menuitemcheckbox" aria-checked={revueOuverte} data-menu="revue" onclick={() => ouvrirRevue()}>Revue du schéma</button>
              <button type="button" role="menuitem" data-menu="reorganiser" disabled={editeur.fige} onclick={() => { menu = null; reorganiserLaPage(); }}>Réorganiser</button>
              <button type="button" role="menuitem" data-menu="decouper" disabled={editeur.fige} onclick={() => ouvrirDecoupage()}>Découper en pages…</button>
              <hr />
            {/if}
            <!-- Des titres de section (retour du 11/12) : la liste ne se lit plus d'une traite. -->
            {#if simplifie}
              <span class="titre-menu" aria-hidden="true">Câbles</span>
              {#each TRACES_CABLES as t (t.valeur)}
                <button type="button" role="menuitemradio" aria-checked={traceCablesDe(schema) === t.valeur} onclick={() => { menu = null; reglerCables(t.valeur); }}>Câbles {t.nom.toLowerCase()}</button>
              {/each}
              <hr />
              <button type="button" role="menuitem" onclick={() => canevas?.zoomer(0.8)}>Réduire</button>
              <button type="button" role="menuitem" onclick={() => canevas?.zoomer(1.25)}>Agrandir</button>
              <button type="button" role="menuitem" onclick={() => { menu = null; canevas?.toutVoir(); }}>Ajuster</button>
              <hr />
            {/if}
            <span class="titre-menu" aria-hidden="true">Édition</span>
            <button type="button" role="menuitem" disabled={!editeur.peutAnnuler} onclick={() => editeur.annuler()}>Annuler</button>
            <button type="button" role="menuitem" disabled={!editeur.peutRetablir} onclick={() => editeur.retablir()}>Rétablir</button>
            {#if !memoire}
            <hr />
            <span class="titre-menu" aria-hidden="true">Fichier</span>
            {#if !simplifie}
              <button type="button" role="menuitem" onclick={() => { menu = null; planIpOuvert = true; }}>Plan IP</button>
              <button type="button" role="menuitem" onclick={importer}>Importer…</button>
              <button type="button" role="menuitem" onclick={() => { menu = null; reunirOuvert = true; }}>Réunir avec d'autres schémas…</button>
            {/if}
            <button type="button" role="menuitem" data-menu="presenter" disabled={!peutPresenter} onclick={() => { menu = null; presenter(); }}>Présenter</button>
            <button type="button" role="menuitem" onclick={() => { menu = null; exportOuvert = true; }}>Exporter…</button>
            <button type="button" role="menuitem" onclick={demanderImpression}>Imprimer…</button>
            <button type="button" role="menuitem" onclick={() => { menu = null; marquageOuvert = true; }}>Marquer dans les fiches…</button>
            <hr />
            <button type="button" role="menuitem" onclick={() => void enregistrerCommeModele()}>Enregistrer comme modèle…</button>
            <button type="button" role="menuitem" onclick={() => { menu = null; modelesOuverts = true; }}>Nouveau schéma depuis un modèle…</button>
            {/if}
          </div>
        {/if}
      </span>
{/snippet}

{#snippet boutonForme(simple: boolean)}
  <span class="ancre ancre-formes">
    <button
      type="button"
      class="outil"
      aria-pressed={outil === "zone"}
      aria-expanded={menu === "formes"}
      aria-haspopup="menu"
      data-outil="forme"
      title={simple ? "Dessiner une forme, une zone, une note ou une flèche" : "Dessiner une zone ou une forme autour d'équipements (Z)"}
      onclick={() => (menu = menu === "formes" ? null : "formes")}
    >
      {#if simple}Forme{:else}Zone <kbd class="touche" aria-hidden="true">Z</kbd>{/if} <ChevronDown size={14} aria-hidden="true" />
    </button>
    {#if menu === "formes"}
      <div class="menu menu-formes" role="menu" aria-label={simple ? "Forme" : "Zone"}>
        {#if !simple}
          <span class="titre-menu" id="titre-zones">Zones</span>
          <div class="tuiles" role="group" aria-labelledby="titre-zones">
            {#each MENU_ZONES.filter((z) => z.valeur !== "note" && z.valeur !== "fleche") as f (f.valeur)}
              <button type="button" role="menuitemradio" aria-checked={outil === "zone" && formeOutil === f.valeur} data-forme={f.valeur} onclick={() => prendreForme(f.valeur)}>
                {@render iconeForme(f.valeur)}{f.nom}
              </button>
            {/each}
          </div>
        {/if}
        <span class="titre-menu" id="titre-formes">Formes</span>
        <div class="tuiles" role="group" aria-labelledby="titre-formes">
          {#each MENU_FORMES as f (f.valeur)}
            <button type="button" role="menuitemradio" aria-checked={outil === "zone" && formeOutil === f.valeur} data-forme={f.valeur} onclick={() => prendreForme(f.valeur)}>
              {@render iconeForme(f.valeur)}{f.nom}
            </button>
          {/each}
        </div>
        {#if simple}
          <span class="titre-menu" id="titre-zones">Zones et annotations, comme avant</span>
          <div class="tuiles" role="group" aria-labelledby="titre-zones">
            {#each MENU_ZONES as f (f.valeur)}
              <button type="button" role="menuitemradio" aria-checked={outil === "zone" && formeOutil === f.valeur} data-forme={f.valeur} onclick={() => prendreForme(f.valeur)}>
                {@render iconeForme(f.valeur)}{f.nom}
              </button>
            {/each}
          </div>
        {/if}
        <p class="aide-menu">Une forme porte un texte, une couleur et un remplissage ; elle ne prend aucun port.</p>
        {#if simple}
          <hr />
          <button type="button" role="menuitem" onclick={() => void poserUneImage()}>Image…</button>
        {/if}
      </div>
    {/if}
  </span>
{/snippet}

<dialog
  bind:this={dialogue}
  class="editeur-topologie"
  class:presente={presente !== null}
  class:flottant
  class:cadre={flottant && !memoire}
  class:avec-tiroir={flottant && tiroirOuvert}
  class:tiroir-large={voletLarge && !memoire}
  aria-labelledby="titre-topologie"
  oncancel={(e) => {
    e.preventDefault();
    if (presente !== null) {
      echapEnPresentation();
      return;
    }
    if (editeur.cable) {
      editeur.cable = null;
      return;
    }
    if (insertion) {
      insertion = null;
      return;
    }
    if (pagesOuvertes) {
      pagesOuvertes = false;
      return;
    }
    if (rechercheOuverte) {
      rechercheOuverte = false;
      return;
    }
    if (menu || pose || outil !== "choisir") {
      if (menu) menu = null;
      else reposer();
      return;
    }
    if (connexion || importOuvert || compteRendu || exportOuvert || impressionOuverte || correctionOuverte || commandesOuvertes || avantDeGarder) return;
    void fermer();
  }}
  onclose={onfermer}
  onkeydown={clavier}
>
  {#if exercice}
  <header class="entete exercice">
    <h2 id="titre-topologie" class="titre-exercice">
      <span class="nom-exercice">Dépannage</span>
      {#if original}<span class="copie">copie de « {original.titre} », jamais enregistrée</span>{/if}
    </h2>
    <span class="ressort"></span>
    <span class="compte-exercice" role="status">{compteExercice}</span>
    {#if correction}
      <button type="button" class="bouton principal" onclick={() => (correctionOuverte = true)}>Correction</button>
      <button type="button" class="bouton" onclick={() => dialogue.close()}>Fermer</button>
    {:else}
      <button type="button" class="bouton principal" disabled={!enCours} onclick={corrigerExercice}>Corriger</button>
      <button type="button" class="bouton abandon" onclick={() => dialogue.close()}>Abandonner</button>
      <span class="ancre plus-exercice">
        <button type="button" class="outil carre" aria-label="Autres actions de l'exercice" aria-haspopup="menu" aria-expanded={menuExercice} onclick={() => (menuExercice = !menuExercice)}>⋯</button>
        {#if menuExercice}
          <div class="menu a-droite" role="menu" aria-label="Exercice">
            <button type="button" role="menuitem" onclick={() => dialogue.close()}>Abandonner</button>
          </div>
        {/if}
      </span>
    {/if}
  </header>
  {:else if memoire}
  <header class="entete exercice memoire">
    {#if comparaison}
      <h2 id="titre-topologie" class="titre-exercice">
        <span class="nom-exercice">Comparé au modèle</span>
        <span class="copie">{texteDesJustes(comparaison)}</span>
      </h2>
      <span class="ressort"></span>
      <div class="segments vues-memoire" role="group" aria-label="Ce que montre le plan">
        {#each VUES_MEMOIRE as v (v.valeur)}
          <button type="button" aria-pressed={vueMemoire === v.valeur} onclick={() => montrerVueMemoire(v.valeur)}>{v.nom}</button>
        {/each}
      </div>
    {:else}
      <h2 id="titre-topologie" class="titre-exercice">
        <span class="nom-exercice">De mémoire</span>
        {#if original}<span class="copie">{original.titre}</span>{/if}
      </h2>
      <span class="ressort"></span>
      <span class="compte-exercice" role="status" title="Le temps passé à refaire ce schéma">{tempsMemoire}</span>
      <button type="button" class="bouton principal" disabled={!original} onclick={comparerMemoire}>Comparer</button>
      <button type="button" class="bouton abandon" onclick={() => dialogue.close()}>Abandonner</button>
    {/if}
    <span class="ancre plus-memoire">
      <button type="button" class="outil carre" aria-label="Autres actions" aria-haspopup="menu" aria-expanded={menuMemoire} onclick={() => (menuMemoire = !menuMemoire)}>⋯</button>
      {#if menuMemoire}
        <div class="menu a-droite" role="menu" aria-label="De mémoire">
          {#if comparaison}
            <button type="button" role="menuitem" onclick={() => { menuMemoire = false; demarrerMemoire(); }}>Refaire</button>
            <button type="button" role="menuitem" onclick={() => dialogue.close()}>Fermer</button>
          {:else}
            {#each MODES as m (m.valeur)}
              <button type="button" role="menuitemradio" aria-checked={mode === m.valeur} onclick={() => { menuMemoire = false; changerMode(m.valeur); }}>Mode {m.nom.toLowerCase()}</button>
            {/each}
            <hr />
            <button type="button" role="menuitem" onclick={() => dialogue.close()}>Abandonner</button>
          {/if}
        </div>
      {/if}
    </span>
  </header>
  {:else}
  <header class="entete flottante">
    <div class="ilot gauche">
      <button type="button" class="outil carre retour" title="Enregistrer et quitter l'éditeur" onclick={fermer}>
        <ArrowLeft size={18} aria-hidden="true" /><span class="visuellement-cache">{retour}</span>
      </button>
    <h2 id="titre-topologie" class="visuellement-cache">Schéma réseau</h2>
    <input
      class="champ titre"
      aria-label="Titre du schéma"
      value={schema.titre}
      onchange={(e) => {
        const nom = e.currentTarget.value.trim();
        if (!nom) {
          e.currentTarget.value = schema.titre;
          editeur.annonce = "Un schéma doit avoir un nom.";
        } else editeur.agir((s) => (s.titre = nom));
      }}
    />
    <span
      class="sauvegarde {editeur.sauvegarde}"
      role="status"
      title={editeur.messageSauvegarde ?? "Le schéma s'enregistre seul dans le dossier « schemas » du coffre."}
    >
      {libelleSauvegarde}
    </span>
      <button type="button" class="outil carre e-annuler" title="Annuler (Ctrl+Z)" aria-label="Annuler" disabled={!editeur.peutAnnuler} onclick={() => editeur.annuler()}>
        <Undo2 size={16} aria-hidden="true" />
      </button>
      <button type="button" class="outil carre e-annuler" title="Rétablir (Ctrl+Y)" aria-label="Rétablir" disabled={!editeur.peutRetablir} onclick={() => editeur.retablir()}>
        <Redo2 size={16} aria-hidden="true" />
      </button>
      <span class="filet" aria-hidden="true"></span>
      <div class="pagination" role="group" aria-label="Pages du schéma">
        {#if pageCourante.total > 1}
          <button type="button" class="outil carre e-voisine" aria-label="Page précédente" title="Page précédente" disabled={pageCourante.rang <= 1} onclick={() => tournerLaPage(-1)}>
            <ChevronLeft size={16} aria-hidden="true" />
          </button>
        {/if}
        <button
          type="button"
          class="outil page-courante"
          aria-expanded={pagesOuvertes}
          aria-haspopup="true"
          data-outil="pages"
          title="Les pages du schéma : en changer, en ajouter, les renommer"
          onclick={() => {
            menu = null;
            pagesOuvertes = !pagesOuvertes;
          }}
        >
          <span class="nom-page">{pageCourante.nom}</span> <span class="rang-page">{pageCourante.rang}/{pageCourante.total}</span> <ChevronDown size={14} aria-hidden="true" />
        </button>
        {#if pageCourante.total > 1}
          <button type="button" class="outil carre e-voisine" aria-label="Page suivante" title="Page suivante" disabled={pageCourante.rang >= pageCourante.total} onclick={() => tournerLaPage(1)}>
            <ChevronRight size={16} aria-hidden="true" />
          </button>
        {/if}
      </div>
    </div>
    <div class="ilot droite">
      {#if !simplifie}
          <select class="champ vue-liste" aria-label="Vue" value={schema.vue} onchange={(e) => editeur.changerVue(e.currentTarget.value as IdVue)}>
            {#each VUES as v (v.id)}<option value={v.id}>{v.nom}</option>{/each}
          </select>
      <button type="button" class="outil e-revue" aria-pressed={revueOuverte} title="Revue du schéma : les points de vigilance, numérotés sur le plan" data-outil="revue" onclick={() => ouvrirRevue()}>
        Revue
      </button>
      {/if}
    <button type="button" class="outil e-presenter" title="Présenter : le schéma seul à l'écran, en lecture (P)" data-outil="presenter" disabled={!peutPresenter} onclick={presenter}>
      Présenter
    </button>
    <button type="button" class="outil e-exporter" title="Exporter : image PNG, SVG ou PDF, ou modèle complet" onclick={() => (exportOuvert = true)}>
      Exporter…
    </button>
      {@render menuPlus()}
    </div>
  </header>
  {/if}

  {#if editeur.conflit}
    <div class="bandeau avertissement" role="alert">
      Ce schéma a été modifié ailleurs depuis son ouverture.
      <button type="button" class="bouton petit" onclick={() => editeur.garderMaVersion()}>Garder ma version</button>
      <button type="button" class="bouton petit" onclick={() => editeur.reprendreLeDisque()}>Reprendre l'autre version</button>
    </div>
  {:else if editeur.messageSauvegarde && editeur.sauvegarde !== "enregistre"}
    <div class="bandeau {editeur.sauvegarde === 'erreur' ? 'erreur' : 'info'}" role="status">
      {editeur.messageSauvegarde}
      {#if editeur.sauvegarde === "erreur"}<button type="button" class="bouton petit" onclick={() => { editeur.sauvegarde = "modifie"; void editeur.enregistrer(); }}>Réessayer</button>{/if}
    </div>
  {/if}

  {#if erreur}
    <p class="bandeau erreur" role="alert">{erreur}</p>
  {:else if !pret}
    <p class="chargement" aria-busy="true">Ouverture du schéma…</p>
  {:else}
    {#if !exercice && !comparaison}
    <div class="socle">
      {#if menu === "catalogue"}
        <!-- Le catalogue (54C) : le plateau d'avant, dans une fenêtre qui se referme une fois la tuile prise. -->
        <div class="catalogue" role="dialog" aria-label="Ajouter un équipement">
          <button type="button" class="entree-decrire" data-geste="decrire" onclick={() => ouvrirDecrire()}>
            <MessageSquareText size={18} aria-hidden="true" />
            <span><b>Décrire…</b> le réseau en une phrase : ce qui manque est posé et relié d'un coup</span>
          </button>
          <Plateau
            fenetre
            avance={!simplifie}
            bind:pose
            onposer={(genre) => ajouter(genre)}
            onchoisi={(garde) => {
              if (!garde) menu = null;
            }}
          />
          <p class="aide-catalogue" aria-hidden="true">
            <span>Cliquer, puis cliquer sur le plan ; ou glisser</span><span><kbd class="touche">Maj</kbd> pose tout de suite et garde ouvert</span><span><kbd class="touche">/</kbd> insère sous le pointeur</span>
          </p>
        </div>
      {/if}
    <nav class="outils" class:avance={!simplifie} aria-label="Outils">
      {#if simplifie}
        {#each OUTILS_SIMPLES as o (o.valeur)}
          {#if o.valeur === "cable"}{@render boutonAjouter()}{/if}
          {#if o.valeur === "zone"}
            {@render boutonForme(true)}
          {:else}
            <button
              type="button"
              class="outil"
              class:large={o.valeur === "effacer"}
              aria-pressed={outil === o.valeur}
              data-outil={o.valeur}
              title={o.aide}
              onclick={() => prendreOutil(o.valeur)}
            >
              {o.nom}
            </button>
          {/if}
        {/each}
      {:else}
        <button type="button" class="outil" aria-pressed={outil === "choisir" && !editeur.cable} data-outil="choisir" aria-label="Sélection" title="Sélection : choisir, déplacer, régler (V)" onclick={() => prendreOutil("choisir")}>
          <MousePointer2 size={16} aria-hidden="true" /><span class="nom-barre b-nom-selection">Sélection</span> <kbd class="touche" aria-hidden="true">V</kbd>
        </button>
        <button type="button" class="outil carre b-main" aria-pressed={main} aria-label="Déplacer le plan" title="Déplacer le plan : glisser fait défiler (H, ou maintenir Espace)" onclick={() => (main = !main)}><Hand size={16} aria-hidden="true" /></button>
        {@render boutonAjouter()}
        <span class="ancre">
          <button type="button" class="outil" aria-pressed={editeur.cable !== null} aria-expanded={menu === "cables"} aria-haspopup="menu" data-outil="cable" title="Connecter : prendre un câble en main, puis cliquer les deux équipements et choisir leurs ports (C, quand rien n'est choisi)" onclick={() => (menu = menu === "cables" ? null : "cables")}>
            Connecter <kbd class="touche" aria-hidden="true">C</kbd> <ChevronDown size={14} aria-hidden="true" />
          </button>
          {#if menu === "cables"}
            <div class="menu menu-cables" role="menu" aria-label="Connecter">
              <button
                type="button"
                role="menuitem"
                data-geste="connecter-interfaces"
                title="Choisir les deux interfaces et les propriétés du lien dans une boîte (C sur un équipement choisi)"
                onclick={() => {
                  menu = null;
                  connexion = { source: schema.equipements.find((e) => editeur.selection.includes(e.id))?.id ?? null, destination: null };
                }}
              >
                Connecter des interfaces…
              </button>
              <hr />
              <span class="titre-menu" aria-hidden="true">Tirer un câble</span>
              {#each TYPES_CABLE as t (t.valeur)}
                {@const trait = traitDuSupport(t.valeur === "auto" ? "cuivre" : t.valeur)}
                <button type="button" role="menuitem" onclick={() => prendreCable(t.valeur)}>
                  <svg width="28" height="10" aria-hidden="true">
                    <line x1="2" y1="5" x2="26" y2="5" stroke={trait.couleur} stroke-width={Math.min(trait.epaisseur, 4)} stroke-dasharray={t.valeur === "auto" ? "3 3" : trait.tirets} stroke-linecap="round" />
                  </svg>
                  {t.nom}
                </button>
              {/each}
            </div>
          {/if}
        </span>
        <span class="ancre b-relation">
          <button type="button" class="outil" aria-pressed={outil === "relation"} aria-expanded={menu === "relations"} aria-haspopup="menu" data-outil="relation" title="Tracer une relation logique entre deux équipements : elle n'occupe aucun port (R, quand aucune étiquette n'est choisie)" onclick={() => (menu = menu === "relations" ? null : "relations")}>
            Relation <kbd class="touche" aria-hidden="true">R</kbd> <ChevronDown size={14} aria-hidden="true" />
          </button>
          {#if menu === "relations"}
            <div class="menu menu-relations" role="menu" aria-label="Genre de relation">
              {#each GROUPES_RELATION as groupe, rang (groupe.nom)}
                {#if rang > 0}<hr />{/if}
                <span class="titre-menu" aria-hidden="true">{groupe.nom}</span>
                {#each groupe.genres as g (g)}
                  <button type="button" role="menuitem" data-relation={g} onclick={() => prendreRelation(g)}>{nomDuGenreDeRelation(g)}</button>
                {/each}
              {/each}
            </div>
          {/if}
        </span>
        {#if aDesFlux}
          <button
            type="button"
            class="outil carre b-flux"
            aria-pressed={fluxMontres}
            aria-label="Flèches de services et flux"
            data-outil="flux"
            title={fluxMontres ? "Masquer les flèches de services et flux (dépendances, flux, administration, authentification)" : "Montrer les flèches de services et flux"}
            onclick={() => basculerAffichage("flux", !fluxMontres)}
          >
            <Workflow size={16} aria-hidden="true" />
          </button>
        {/if}
        {@render boutonForme(false)}
        <span class="ancre b-texte">
          <button type="button" class="outil" aria-pressed={outil === "texte"} aria-expanded={menu === "medias"} aria-haspopup="menu" data-outil="texte" title="Texte, note, flèche ou image (T : un texte libre)" onclick={() => (menu = menu === "medias" ? null : "medias")}>
            Texte <kbd class="touche" aria-hidden="true">T</kbd> <ChevronDown size={14} aria-hidden="true" />
          </button>
          {#if menu === "medias"}
            <div class="menu menu-medias" role="menu" aria-label="Texte et média">
              <button type="button" role="menuitemradio" aria-checked={outil === "texte"} data-media="texte" title="Écrire un texte libre sur le plan" onclick={() => prendreOutil("texte")}>Texte</button>
              <button type="button" role="menuitem" data-media="note" onclick={() => prendreForme("note")}>Note</button>
              <button type="button" role="menuitem" data-media="fleche" onclick={() => prendreForme("fleche")}>Flèche</button>
              <hr />
              <button type="button" role="menuitem" data-outil="image" title="Poser une image : un plan d'étage ou une photo, copiés dans le coffre (schemas/images)" onclick={() => { menu = null; void poserUneImage(); }}>Image…</button>
            </div>
          {/if}
        </span>
        {#if !memoire}
          <span class="filet b-reorganiser" aria-hidden="true"></span>
          {@render boutonReorganiser()}
        {/if}
      {/if}
      {#if simplifie}
        <span class="groupe separe large">
          <span class="etiquette" id="etiquette-cables">Câbles</span>
          {@render segmentsDeTrace("etiquette-cables")}
        </span>
      {/if}
      <span class="filet b-zoom" aria-hidden="true"></span>
      <div class="zoom" role="group" aria-label="Zoom">
        <button type="button" class="outil carre b-zoom" aria-label={simplifie ? "Réduire" : "Zoom arrière"} title="Zoom arrière (−, Ctrl+molette ou pincer)" onclick={() => canevas?.zoomer(0.8)}><ZoomOut size={16} aria-hidden="true" /></button>
        <button type="button" class="outil niveau b-niveau" aria-label="Zoom {Math.round(zoom * 100)} % : revenir à la taille réelle" title="Taille réelle (1)" onclick={() => canevas?.tailleReelle()}>{Math.round(zoom * 100)} %</button>
        <button type="button" class="outil carre b-zoom" aria-label={simplifie ? "Agrandir" : "Zoom avant"} title="Zoom avant (+, Ctrl+molette ou pincer)" onclick={() => canevas?.zoomer(1.25)}><ZoomIn size={16} aria-hidden="true" /></button>
        <button type="button" class="outil b-ajuster" aria-label="Tout voir" title="Ajuster : tout voir (0)" onclick={() => canevas?.toutVoir()}><Maximize size={16} aria-hidden="true" /><span class="nom-barre">Ajuster</span></button>
      </div>
      {#if !simplifie}
        <span class="filet b-affichage" aria-hidden="true"></span>
        <span class="ancre b-affichage">
          <button type="button" class="outil" aria-expanded={menu === "affichage"} aria-haspopup="true" aria-label="Affichage" title="Ce qui est affiché : étiquettes, ports, VLAN, adresses, zones, câbles, grille, mini-carte" onclick={() => (menu = menu === "affichage" ? null : "affichage")}>
            <Eye size={16} aria-hidden="true" /><span class="nom-barre">Affichage</span> <ChevronDown size={14} aria-hidden="true" />
          </button>
        </span>
        <!-- Fenêtre étroite : ce qui ne tient plus dans la barre passe sous « ⋯ ». -->
        <button type="button" class="outil carre b-reste" aria-expanded={menu === "pilule"} aria-haspopup="menu" aria-label="Autres commandes du plan" title="Déplacer le plan, relation, réorganiser, zoom, affichage" data-geste="pilule-plus" onclick={() => (menu = menu === "pilule" ? null : "pilule")}><Ellipsis size={16} aria-hidden="true" /></button>
        {#if menu === "pilule"}
          <div class="menu menu-pilule" role="menu" aria-label="Autres commandes du plan">
            <button type="button" role="menuitemcheckbox" aria-checked={main} onclick={() => { menu = null; main = !main; }}>Déplacer le plan</button>
            <button type="button" role="menuitem" data-menu="relation" onclick={() => prendreRelation(genreRelation)}>Relation : {nomDuGenreDeRelation(genreRelation).toLowerCase()}</button>
            <hr />
            <button type="button" role="menuitem" data-menu="espacer" disabled={!peutEspacer} onclick={() => espacerLaPage(RAPPORT_ESPACER)}>Espacer</button>
            <button type="button" role="menuitem" data-menu="resserrer" disabled={!peutSeResserrer} onclick={() => espacerLaPage(1 / RAPPORT_ESPACER)}>Resserrer</button>
            {#if !memoire}
              <button type="button" role="menuitem" disabled={editeur.fige} onclick={() => { menu = null; reorganiserLaPage(); }}>Réorganiser</button>
            {/if}
            <hr />
            <button type="button" role="menuitem" onclick={() => canevas?.zoomer(0.8)}>Zoom arrière</button>
            <button type="button" role="menuitem" onclick={() => canevas?.zoomer(1.25)}>Zoom avant</button>
            <button type="button" role="menuitem" data-menu="affichage" onclick={() => (menu = "affichage")}>Affichage…</button>
          </div>
        {/if}
        {#if menu === "affichage"}
          {@render menuAffichage()}
        {/if}
      {/if}
      {#if memoire}
        {@render menuPlus()}
      {/if}
    </nav>
    </div>
    {/if}

    <div class="corps" class:avance={!simplifie || comparaison !== null}>
      <!-- Un clic sur le plan referme ce qui flotte au-dessus : le catalogue, les pages. Pas sur le bouton d'une consigne :
           elle remonterait à la place des pages, et le bouton ne serait plus sous le pointeur au relâchement. -->
      <div
        bind:this={cadreDuPlan}
        class="plan"
        class:avance={!simplifie}
        style="--leve: {detailMontre ? hauteurDuDetail : 0}px"
        onpointerdowncapture={(evenement) => {
          if (evenement.target instanceof Element && evenement.target.closest(".consigne-cable")) return;
          if (menu === "catalogue") menu = null;
          pagesOuvertes = false;
        }}
      >
        <Canevas
          bind:branchement
          bind:this={canevas}
          bind:grille
          bind:main
          bind:miniCarte
          bind:zoom
          bind:outil
          bind:pose
          {simplifie}
          {genreRelation}
          {formeOutil}
          marges={flottant && presente === null ? { haut: memoire ? 0 : 60, bas: 64 } : { haut: 0, bas: 0 }}
          ouvertEnHaut={() => ouvertsEnHaut().map(placePosee)}
          {trouves}
          {editeur}
          reperes={presente !== null ? pointsPresentes : memoire ? reperesMemoire : revueOuverte && !exercice ? reperesRevue : exercice ? reperes : reperesCritiques}
          lecture={presente !== null}
          halo={revueOuverte && !exercice && !memoire ? haloRevue : null}
          alertes={revueOuverte && !exercice && !memoire ? alertesRevue : null}
          onrepere={presente !== null ? direLePoint : !exercice && !memoire ? ouvrirLaCarte : undefined}
          panne={calquePanne}
          trafic={calqueTrafic}
          traficPropose={pannes !== null}
          ontrafic={basculerTrafic}
          onpanne={pannes !== null ? mettreEnPanne : presente !== null ? montrerLaFiche : undefined}
          ecarts={ecartsDuPlan}
          deplaces={revueOuverte && !exercice && !memoire ? placesProposees : null}
          {recouvrement}
          phrase={() => cadreDuPlan?.querySelector("[data-champ-decrire]")?.getBoundingClientRect() ?? null}
          onretirer={retirerSelection}
          oncopier={copierSelection}
          ondupliquer={dupliquerSelection}
          onconnecter={(source, destination) => (connexion = { source, destination: destination ?? null })}
          ondeposer={(genre, point) => {
            if (menu === "catalogue") menu = null;
            ajouter(genre, point);
          }}
          onavance={() => changerMode("avance")}
          onmenu={(ids, ancre, origine) => {
            if (presente !== null) {
              // En présentation, le clic droit n'offre que la simulation de panne (52D).
              const id = ids[0] ?? "";
              const cadre = cadreDuPlan?.getBoundingClientRect();
              const nom = editeur.vuePage.equipements.find((e) => e.id === id)?.nom;
              if (nom !== undefined && cadre) {
                bulle = null;
                menuPresente = { id, nom, x: Math.min(ancre.x - cadre.left, cadre.width - 190), y: Math.min(ancre.y - cadre.top, cadre.height - 60) };
              }
            } else if (!exercice && !memoire) menuEquipement = { ids, ancre, origine };
          }}
        />
        {#if presente !== null && cartouchePresente}
          <Presentation
            cartouche={cartouchePresente}
            legende={legendePresente}
            trafic={traficAllume}
            ontrafic={basculerTrafic}
            vue={presente}
            vues={!simplifie}
            pages={pagesPresentees}
            onpage={tournerLaPage}
            {zoom}
            {bulle}
            menu={menuPresente}
            onvue={montrerLaVue}
            onzoomer={(facteur) => canevas?.zoomer(facteur)}
            onreelle={() => canevas?.tailleReelle()}
            onajuster={() => canevas?.toutVoir()}
            onsimuler={() => {
              const id = menuPresente?.id;
              menuPresente = null;
              if (id) pannes = [id];
              canevas?.focus();
            }}
            onfermerMenu={() => (menuPresente = null)}
            onquitter={quitterPresentation}
          />
        {/if}
        {#if exercice || comparaison}
          <!-- Mode avancé : l'affichage du plan, sur le plan (la barre d'outils garde les outils et les vues). -->
          <!-- Une seule pilule, au centre (53C) : voir, ranger, afficher. En fenêtre étroite, zoom et Ajuster ; le reste sous « ⋯ ». -->
          <div class="pied">
          <div class="commandes pilule" role="toolbar" aria-label="Affichage du plan">
            <button type="button" class="outil carre pilule-large" aria-label="Chercher dans le schéma" aria-pressed={rechercheOuverte} title="Chercher un équipement, une adresse, un port (Ctrl+F)" onclick={() => (rechercheOuverte = !rechercheOuverte)}><Search size={16} aria-hidden="true" /></button>
            <button type="button" class="outil carre pilule-large" aria-pressed={main} aria-label="Déplacer le plan" title="Déplacer le plan : glisser fait défiler (H, ou maintenir Espace)" onclick={() => (main = !main)}><Hand size={16} aria-hidden="true" /></button>
            <span class="filet pilule-large" aria-hidden="true"></span>
            <button type="button" class="outil carre" aria-label="Zoom arrière" title="Zoom arrière (−, Ctrl+molette ou pincer)" onclick={() => canevas?.zoomer(0.8)}><ZoomOut size={16} aria-hidden="true" /></button>
            <button type="button" class="outil niveau" aria-label="Zoom {Math.round(zoom * 100)} % : revenir à la taille réelle" title="Taille réelle (1)" onclick={() => canevas?.tailleReelle()}>{Math.round(zoom * 100)} %</button>
            <button type="button" class="outil carre" aria-label="Zoom avant" title="Zoom avant (+, Ctrl+molette ou pincer)" onclick={() => canevas?.zoomer(1.25)}><ZoomIn size={16} aria-hidden="true" /></button>
            <button type="button" class="outil" aria-label="Tout voir" title="Ajuster : tout voir (0)" onclick={() => canevas?.toutVoir()}><Maximize size={16} aria-hidden="true" /><span class="nom-pilule">Ajuster</span></button>
            <span class="filet pilule-large" aria-hidden="true"></span>
            <button type="button" class="outil pilule-large" data-geste="espacer" aria-label="Espacer" title="Espacer : tout s'écarte du centre de 18 %, sans changer les tailles (les équipements choisis, sinon toute la page)" disabled={!peutEspacer} onclick={() => espacerLaPage(RAPPORT_ESPACER)}><Expand size={16} aria-hidden="true" /><span class="nom-pilule">Espacer</span></button>
            <button type="button" class="outil pilule-large" data-geste="resserrer" aria-label="Resserrer" title="Resserrer : l'inverse exact d'« Espacer »" disabled={!peutSeResserrer} onclick={() => espacerLaPage(1 / RAPPORT_ESPACER)}><Shrink size={16} aria-hidden="true" /><span class="nom-pilule">Resserrer</span></button>
            <span class="filet pilule-large" aria-hidden="true"></span>
            <button type="button" class="outil pilule-large" aria-expanded={menu === "affichage"} aria-haspopup="true" aria-label="Affichage" title="Ce qui est affiché : étiquettes, ports, VLAN, adresses, zones, style des câbles, mini-carte" onclick={() => (menu = menu === "affichage" ? null : "affichage")}>
              <Eye size={16} aria-hidden="true" /><span class="nom-pilule">Affichage</span> <ChevronDown size={14} aria-hidden="true" />
            </button>
            <button type="button" class="outil pilule-large" aria-pressed={grille} title="Grille et aimantation (Alt maintenu pendant un déplacement : au pixel près, sans grille ni aimantation)" aria-label="Grille et aimantation" onclick={() => (grille = !grille)}><Grid3x3 size={16} aria-hidden="true" /><span class="nom-pilule">Grille</span></button>
            <span class="filet pilule-etroite" aria-hidden="true"></span>
            <button type="button" class="outil carre pilule-etroite" aria-expanded={menu === "pilule"} aria-haspopup="menu" aria-label="Autres commandes du plan" title="Chercher, espacer, réorganiser, affichage, grille" data-geste="pilule-plus" onclick={() => (menu = menu === "pilule" ? null : "pilule")}><Ellipsis size={16} aria-hidden="true" /></button>
            {#if menu === "pilule"}
              <div class="menu menu-pilule" role="menu" aria-label="Autres commandes du plan">
                <button type="button" role="menuitemcheckbox" aria-checked={rechercheOuverte} onclick={() => { menu = null; rechercheOuverte = !rechercheOuverte; }}>Chercher</button>
                <button type="button" role="menuitemcheckbox" aria-checked={main} onclick={() => { menu = null; main = !main; }}>Déplacer le plan</button>
                <hr />
                <button type="button" role="menuitem" data-menu="espacer" disabled={!peutEspacer} onclick={() => espacerLaPage(RAPPORT_ESPACER)}>Espacer</button>
                <button type="button" role="menuitem" data-menu="resserrer" disabled={!peutSeResserrer} onclick={() => espacerLaPage(1 / RAPPORT_ESPACER)}>Resserrer</button>
                <hr />
                <button type="button" role="menuitem" data-menu="affichage" onclick={() => (menu = "affichage")}>Affichage…</button>
                <button type="button" role="menuitemcheckbox" aria-checked={grille} onclick={() => { menu = null; grille = !grille; }}>Grille et aimantation</button>
              </div>
            {/if}
            {#if menu === "affichage"}
              {@render menuAffichage()}
            {/if}
          </div>
          </div>
        {/if}
        {#if detailMontre && branchement}
          <!-- Le branchement du câble survolé ou choisi (44B) : par-dessus le bas du plan, qui ne change pas de taille. -->
          <div class="detail-branchement" role="status" aria-label={texteDuBranchement(branchement)} bind:clientHeight={hauteurDuDetail}>
            {#each [["Source", branchement.source], ["Destination", branchement.destination]] as const as [role, bout], rang (role)}
              {#if rang === 1}<span class="fleche" aria-hidden="true">↔</span>{/if}
              <span class="bout" aria-hidden="true">
                <span class="role">{role}</span>
                <b>{bout.equipement}</b>
                <code>{[bout.interfaces, bout.agregat].filter(Boolean).join(" · ")}</code>
              </span>
            {/each}
            {#if branchement.mode}
              <span class="bout" aria-hidden="true">
                <span class="role">Mode</span>
                <b>{branchement.mode}</b>
                {#if branchement.vlans}<span class="vlans">({branchement.vlans})</span>{/if}
              </span>
            {/if}
            <span class="precisions" aria-hidden="true">{branchement.precisions}</span>
          </div>
        {/if}
        {#if rechercheOuverte}
          <RechercheSchema
            {schema}
            bind:texte={texteRecherche}
            onchoisir={(t) => montrer(t.id)}
            onouvrir={ouvrirTrouve}
            onfermer={() => {
              rechercheOuverte = false;
              canevas?.focus();
            }}
          />
        {/if}
        {#if decrire}
          <ChampDecrire
            bind:phrase={decrire.phrase}
            assistant={assistantSchema?.disponible === true}
            encours={decrire.etat.genre === "encours"}
            onlire={() => void lireLaPhrase()}
            onappliquer={appliquerDecrire}
            onfermer={fermerDecrire}
          />
        {:else if editeur.vuePage.equipements.length === 0 && !pose && !exercice}
          <div class="invite">
            <p>{#if flottant}Commencez par « Ajouter », en bas (A) : choisissez un équipement, puis cliquez sur le plan. Ou tapez / sur le plan.{:else}Ce schéma est vide.{/if}</p>
            {#if flottant && !editeur.fige}
              <button type="button" class="bouton" data-geste="decrire" onclick={() => ouvrirDecrire()}>
                <MessageSquareText size={16} aria-hidden="true" />Décrire le réseau en une phrase…
              </button>
            {/if}
          </div>
        {/if}
      </div>
      {#if !simplifie || comparaison}
        <div bind:this={volet} class="volet" class:ouvert={tiroirOuvert} class:large={voletLarge && !exercice && !memoire} style:--hauteur-tiroir={hauteurTiroir === null ? null : `${hauteurTiroir}px`}>
          <!-- Fenêtre étroite (30F) : le volet est un tiroir, tiré par sa poignée. -->
          <button
            type="button"
            class="poignee-tiroir"
            aria-label="Agrandir ou réduire le tiroir des propriétés"
            aria-expanded={hauteurTiroir !== null}
            title="Tirer pour régler la hauteur"
            onpointerdown={tirerTiroir}
            onpointermove={bougerTiroir}
            onpointerup={lacherTiroir}
            onpointercancel={() => (tiroirTire = null)}
            onkeydown={(e) => {
              if (e.key !== "Enter" && e.key !== " ") return;
              e.preventDefault();
              basculerTiroir(e.currentTarget);
            }}
          ><span aria-hidden="true"></span></button>
          {#if comparaison}
            <PanneauMemoire
              {comparaison}
              {enRevision}
              onmontrer={montrerEcart}
              onrefaire={demarrerMemoire}
              onissue={(issue) => void choisirIssue(issue)}
              onfermer={() => dialogue.close()}
            />
          {:else if exercice}
            <PanneauPanne {editeur} {designations} corrige={correction !== null} ondesigner={designer} />
          {:else if simulation}
            <PanneauSimulation
              schema={editeur.schema}
              {simulation}
              retour={retourALaRevue}
              onpannes={(ids) => (pannes = ids)}
              oncadrer={(objets) => canevas?.cadrer(objets)}
              trafic={traficCalcule}
              ontrafic={basculerTrafic}
              ceux={traficDeCeux}
              onceux={(objets) => {
                traficDeCeux = objets;
                if (objets) canevas?.cadrer(objets);
              }}
              onquitter={quitterSimulation}
            />
          {:else if decrire}
            <PanneauDecrire
              etat={decrire.etat}
              apercu={apercuDecrire}
              assistant={assistantSchema?.disponible === true}
              onappliquer={appliquerDecrire}
              onredemander={() => void lireLaPhrase()}
              onsansassistant={lireSansAssistant}
              onarreter={arreterDecrire}
              onfermer={fermerDecrire}
            />
          {:else if decoupageOuvert}
            <PanneauDecoupage schema={editeur.schema} page={editeur.pageMontree} fige={editeur.fige} oncreer={creerLesPages} onfermer={() => (decoupageOuvert = false)} />
          {:else if revueOuverte}
            <PanneauRevue
              bind:this={panneauRevue}
              {editeur}
              onhalo={(objets) => (haloRevue = objets)}
              onvoir={(objets) => canevas?.cadrer(objets)}
              onalertes={(alertes) => (alertesRevue = alertes)}
              onmontrer={montrer}
              oncadrer={(objets) => {
                editeur.selection = objets;
                canevas?.cadrer(objets);
              }}
              oncorriger={(objet) => {
                ouvrirRevue(false);
                montrer(objet);
                voletOuvert = true;
              }}
              onnumeros={(numeros) => (reperesRevue = numeros.map((n): Repere => ({ ...n, ton: n.ton ?? "ecart" })))}
              onapercu={(places) => (placesProposees = places)}
              onrange={() => requestAnimationFrame(() => canevas?.toutVoir())}
              oncopie={(copie) => void ouvrirCopieSecurisee(copie)}
              onsimuler={ouvrirSimulation}
              ondecouper={ouvrirDecoupage}
              onfermer={() => ouvrirRevue(false)}
            />
          {:else}
            <PanneauProprietes {editeur} bind:large={voletLarge} onaction={agirSurEquipements} onmontrer={(x) => canevas?.montrer(x)} />
            {#if flottant}
              <button type="button" class="outil carre fermer-tiroir" aria-label="Fermer le tiroir" title="Fermer le tiroir (Échap) : ce qui est choisi le reste" onclick={fermerTiroir}>
                <X size={16} aria-hidden="true" />
              </button>
            {/if}
          {/if}
        </div>
      {/if}
    </div>

    {#if !exercice && !memoire && pagesOuvertes}
      <!-- Les pages (54B) : la bande d'onglets d'avant, dans une fenêtre sous l'en-tête. -->
      <div class="fenetre-pages" role="dialog" aria-label="Pages du schéma">
    <OngletsPages
      {editeur}
      onautresPages={() => (autresPagesOuvert = true)}
      onenvoyer={(page, deplacer) => (envoi = { page, deplacer })}
      onnouveauSchema={(page, detacher) => void nouveauSchemaDeLaPage(page, detacher)}
      onmodele={(page) => void enregistrerCommeModele(page)}
      onpagesModele={() => (pagesModeleOuvert = true)}
    />
      </div>
    {/if}
    {#if insertion}
      <InsertionRapide
        x={insertion.x}
        y={insertion.y}
        onchoisir={(genre) => {
          const ou = insertion?.plan;
          insertion = null;
          ajouter(genre, ou);
          canevas?.focus();
        }}
        onfermer={() => (insertion = null)}
        ondecrire={(phrase) => ouvrirDecrire(phrase)}
        assistant={assistantSchema?.disponible === true}
      />
    {/if}
  {/if}

  {#if menuEquipement}
    {@const m = menuEquipement}
    <MenuEquipement
      entrees={entreesEquipement(schema, m.ids, { simplifie, copiee: configurationCopiee.valeur, simuler: !exercice && !comparaison && !memoire })}
      libelle={m.ids.length === 1
        ? `Actions sur ${schema.equipements.find((e) => e.id === m.ids[0])?.nom ?? ""}`
        : `Actions sur ${m.ids.length} équipements`}
      ancre={m.ancre}
      onchoisir={(action) => {
        // Lu avant de fermer le menu : `m` le suit, et ne vaut plus rien une fois le menu fermé.
        const { ids, origine } = m;
        menuEquipement = null;
        agirSurEquipements(action, ids, origine);
      }}
      onfermer={(rendreLaMain) => {
        const { origine } = m;
        menuEquipement = null;
        if (rendreLaMain && origine.isConnected) origine.focus();
      }}
    />
  {/if}
  <ActionsEquipement
    bind:this={actions}
    {editeur}
    {simplifie}
    oncopier={copierSelection}
    onconnecter={(source) => (connexion = { source, destination: null })}
    onrendre={() => canevas?.focus()}
  />

  {#if editeur.annonce}
    <!-- Sans blanc autour du texte : il se lit tel quel. -->
    <p class="annonce" role="status">{editeur.annonce}{#if editeur.annulable === editeur.annonce && editeur.peutAnnuler}
        <button
          type="button"
          class="annuler-annonce"
          data-geste="annuler-annonce"
          onclick={() => {
            editeur.annuler();
            editeur.annonce = null;
          }}>Annuler</button
        >{/if}</p>
  {/if}

</dialog>

{#if marquageOuvert}
  <DialogueMarquage
    {schema}
    onchanger={(choix) =>
      editeur.agir((s) => {
        const marquage = lireMarquage(choix);
        if (marquage) s.marquage = marquage;
        else delete s.marquage;
      }, "Réglage des marques dans les fiches changé.")}
    onfermer={() => (marquageOuvert = false)}
  />
{/if}

{#if planIpOuvert}
  <PlanIp
    {schema}
    onfermer={() => (planIpOuvert = false)}
    onexporter={exporterPlanIp}
    onmontrer={(id) => {
      planIpOuvert = false;
      montrer(id);
    }}
  />
{/if}

{#if connexion}
  <DialogueConnexion
    {editeur}
    source={connexion.source}
    destination={connexion.destination}
    onfermer={(lien) => {
      connexion = null;
      if (lien) editeur.selection = [lien];
    }}
  />
{/if}

{#if exportOuvert}
  <DialogueExport
    titre={schema.titre}
    vide={estVide(editeur.vuePage)}
    configurables={equipementsConfigurables(editeur.schema).map((e) => ({ id: e.id, nom: e.nom, type: typeDe(e) }))}
    apercuConfig={(id) => {
      const e = editeur.schema.equipements.find((x) => x.id === id);
      return e ? squeletteIos(editeur.schema, e, new Date()) : "";
    }}
    onconfigs={(ids) => void exporterConfigs(ids)}
    onvalider={(format, icones, feuille) => void exporter(format, icones, feuille)}
    onfermer={() => (exportOuvert = false)}
  />
{/if}

{#if impressionOuverte}
  <DialogueImpression titre={schema.titre} onvalider={(feuille) => void imprimer(feuille)} onfermer={() => (impressionOuverte = false)} />
{/if}

<DialogueReunir
  ids={editeur.id ? [editeur.id] : []}
  ouvert={reunirOuvert}
  onFermer={() => {
    reunirOuvert = false;
    rendreLaMain();
  }}
  onFait={(nouveau) => {
    reunirOuvert = false;
    // Le schéma réuni s'ouvre à la place de celui-ci, s'il y a où l'ouvrir.
    if (onouvrir) onouvrir(nouveau, []);
    else editeur.annonce = "Schéma réuni créé : il est dans la liste des schémas.";
  }}
/>

<DialogueAjouterPages
  cible={editeur.id || null}
  sources={[]}
  ouvert={autresPagesOuvert}
  onFermer={() => {
    autresPagesOuvert = false;
    rendreLaMain();
  }}
  onFait={() => {
    autresPagesOuvert = false;
    rendreLaMain();
  }}
/>

{#if envoi}
  <DialogueEnvoyerPage
    {editeur}
    page={envoi.page}
    deplacer={envoi.deplacer}
    onfermer={() => {
      envoi = null;
      rendreLaMain();
    }}
  />
{/if}

<DialogueModeles ouvert={modelesOuverts} onFermer={() => (modelesOuverts = false)} onCree={(cree) => void ouvrirAutre(cree)} />
<DialogueModeles
  ouvert={pagesModeleOuvert}
  onFermer={() => {
    pagesModeleOuvert = false;
    rendreLaMain();
  }}
  onPages={ajouterPagesModele}
/>

{#if aEnregistrerCommeModele && editeur.id}
  <DialogueEnregistrerModele
    schemaId={editeur.id}
    pageId={aEnregistrerCommeModele.page}
    ouvert={true}
    onFermer={() => (aEnregistrerCommeModele = null)}
  />
{/if}

{#if importOuvert}
  <DialogueImport
    titre={schema.titre}
    onvalider={(destination) => {
      if (destination === "commandes") commandesOuvertes = true;
      else void choisirImport(destination === "remplacer");
    }}
    onfermer={() => (importOuvert = false)}
  />
{/if}

{#if correctionOuverte && correction && enCours}
  <CorrectionPanne
    schema={editeur.schema}
    {correction}
    onmontrer={() => {
      correctionOuverte = false;
      editeur.selection = correction?.lignes.map((l) => l.panne.objets[0] ?? "") ?? [];
      if (correction?.lignes.length) voletOuvert = true;
      requestAnimationFrame(() => canevas?.focus());
    }}
    onrecommencer={() => {
      correctionOuverte = false;
      if (exercice) tirerExercice(exercice);
    }}
    onfermer={() => {
      correctionOuverte = false;
      dialogue.close();
    }}
  />
{/if}

{#if commandesOuvertes}
  <DialogueCommandes {editeur} onlire={lireCommandes} onfermer={() => (commandesOuvertes = false)} />
{/if}

{#if avantDeGarder}
  <CompteRenduCommandes
    bilan={avantDeGarder.bilan}
    sorties={avantDeGarder.lecture.sorties.length}
    ongarder={(cochees) => void garderCommandes(cochees)}
    onannuler={() => {
      avantDeGarder = null;
      editeur.annonce = "Import annulé : rien n'a changé.";
      rendreLaMain();
    }}
  />
{/if}

{#if compteRendu}
  <CompteRenduImport
    titre={compteRendu.schema.titre}
    compteRendu={compteRendu.resultat}
    onannuler={() => void conclureImport("annuler")}
    schema={compteRendu.resultat.visio ? compteRendu.schema : null}
    ongarder={(choix, retenir) => void conclureImport("garder", choix, retenir)}
    onmontrer={() => void conclureImport("montrer")}
  />
{/if}

<style>
  .editeur-topologie {
    /* Bord des boutons et des champs, plus marqué que les filets : tiré des couleurs du thème. */
    --trait-fort: color-mix(in srgb, var(--texte-secondaire) 75%, var(--surface));
    display: flex;
    flex-direction: column;
    width: 100vw;
    max-width: none;
    height: 100vh;
    max-height: none;
    margin: 0;
    padding: 0;
    border: none;
    border-radius: 0;
    background: var(--fond);
    color: var(--texte);
    line-height: 20px;
    overflow: hidden;
  }

  .editeur-topologie:not([open]) {
    display: none;
  }

  .editeur-topologie::backdrop {
    background: var(--voile);
  }

  .entete,
  .outils {
    display: flex;
    flex: none;
    flex-wrap: wrap;
    align-items: center;
    gap: 8px;
    padding: 8px 14px;
    border-bottom: 1px solid var(--bordure);
    background: var(--surface);
  }

  .ressort {
    flex: 1;
  }

  /* L'en-tête d'un exercice de dépannage (34B) : ce que c'est, ce qui est fait, Corriger et Abandonner. */
  .entete.exercice {
    flex-wrap: nowrap;
    gap: 10px;
    min-height: 53px;
  }

  .titre-exercice {
    display: flex;
    flex: 0 1 auto;
    align-items: baseline;
    gap: 10px;
    min-width: 0;
    margin: 0;
    font-size: 15px;
  }

  .nom-exercice {
    flex: none;
    font-weight: 700;
  }

  .copie {
    min-width: 0;
    overflow: hidden;
    color: var(--texte-secondaire);
    font-size: 13px;
    font-weight: 400;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .compte-exercice {
    flex: none;
    color: var(--texte-secondaire);
    font-size: 13px;
    white-space: nowrap;
  }

  .entete.exercice .bouton {
    flex: none;
  }

  .ancre.plus-exercice {
    display: none;
  }

  /* Un schéma refait de mémoire (34C) : « ⋯ » garde le mode et « Abandonner », à toutes les largeurs. */
  .ancre.plus-memoire {
    display: inline-flex;
    flex: none;
  }

  .vues-memoire {
    flex: none;
  }

  @media (max-width: 620px) {
    .copie,
    .entete.exercice .bouton.abandon {
      display: none;
    }

    .ancre.plus-exercice {
      display: inline-flex;
    }
  }

  /* Boutons de l'en-tête et de la barre d'outils (11A) : discrets, encadrés quand ils sont actifs. */
  .outil {
    display: inline-flex;
    flex: none;
    align-items: center;
    justify-content: center;
    gap: 6px;
    min-height: 36px;
    padding: 0 12px;
    border: 1px solid transparent;
    border-radius: 10px;
    background: transparent;
    color: var(--texte);
    white-space: nowrap;
    transition: background var(--duree), transform var(--duree) cubic-bezier(0.2, 0.7, 0.3, 1);
  }

  .outil:hover:not(:disabled) {
    background: var(--surface-2);
  }

  .outil:disabled {
    opacity: 0.5;
  }

  .outil.cadre {
    border-color: var(--trait-fort);
    background: var(--surface);
  }

  .outil[aria-pressed="true"] {
    border-color: var(--principale);
    background: var(--navigation-active-fond);
    color: var(--navigation-active-texte);
    font-weight: 600;
  }

  .outil.carre {
    width: 36px;
    padding: 0;
  }

  .outil.alerte {
    color: var(--avertissement);
  }

  .retour {
    padding: 0 10px;
  }

  .champ.titre {
    flex: 0 1 auto;
    width: auto;
    min-width: 90px;
    max-width: 340px;
    height: 36px;
    padding: 0 6px;
    border-color: transparent;
    background: transparent;
    font-size: 18px;
    font-weight: 700;
    field-sizing: content;
    text-overflow: ellipsis;
  }

  .champ.titre:hover,
  .champ.titre:focus-visible {
    border-color: var(--trait-fort);
    background: var(--surface);
  }

  /* Groupe de deux boutons ou plus dont un seul est actif (mode, tracé des câbles, vue). */
  .segments {
    display: flex;
    flex: none;
    border: 1px solid var(--trait-fort);
    border-radius: 10px;
    overflow: hidden;
  }

  .segments button {
    min-height: 34px;
    padding: 0 14px;
    border: none;
    background: var(--surface);
    color: var(--texte);
    white-space: nowrap;
    transition:
      background var(--duree),
      color var(--duree);
  }

  .segments button:hover {
    background: var(--surface-2);
  }

  .segments button[aria-pressed="true"] {
    background: var(--principale);
    color: var(--sur-principale);
    font-weight: 600;
  }

  .segments button:focus-visible {
    outline-offset: -3px;
  }

  .etiquette,
  .sauvegarde {
    color: var(--texte-secondaire);
    font-size: 12px;
    white-space: nowrap;
  }

  .sauvegarde.erreur,
  .sauvegarde.conflit {
    padding: 2px 8px;
    border-radius: 999px;
    background: var(--retard-fond);
    color: var(--retard);
  }

  /* Le filet qui sépare un groupe de ce qui le précède : il passe à la ligne avec lui. */
  .groupe.separe::before {
    flex: none;
    width: 1px;
    height: 24px;
    margin: 0 4px;
    background: var(--bordure);
    content: "";
  }

  .zoom {
    display: flex;
    align-items: center;
    gap: 8px;
  }

  .niveau {
    min-width: 54px;
    padding: 0 4px;
    color: var(--texte-secondaire);
    font-size: 12px;
    font-variant-numeric: tabular-nums;
  }

  .icone-etroite {
    display: none;
  }

  .vue-liste {
    display: none;
    flex: none;
    width: auto;
    border-color: var(--trait-fort);
    border-radius: 10px;
  }

  .ancre {
    position: relative;
    display: inline-flex;
    flex: none;
  }

  /* Un libellé et sa commande : ils passent à la ligne ensemble. */
  .groupe {
    display: inline-flex;
    flex: none;
    align-items: center;
    gap: 8px;
  }

  /* « Plus » et « Propriétés » : pour les fenêtres étroites seulement. */
  .ancre.plus,
  .bouton-volet {
    display: none;
  }

  .menu {
    position: absolute;
    top: calc(100% + 4px);
    left: 0;
    z-index: 8;
    display: flex;
    flex-direction: column;
    min-width: 220px;
    max-height: min(calc(100vh - 116px), 520px);
    padding: 4px;
    border: 1px solid var(--trait-fort);
    border-radius: 12px;
    background: var(--surface);
    box-shadow: 0 8px 24px rgb(0 0 0 / 0.16);
    overflow-y: auto;
  }

  .menu.a-droite {
    right: 0;
    left: auto;
  }

  .menu button {
    display: flex;
    align-items: center;
    gap: 10px;
    flex: none;
    min-height: 34px;
    padding: 0 10px;
    border: none;
    border-radius: 8px;
    background: transparent;
    color: var(--texte);
    text-align: left;
  }

  .menu button:hover:not(:disabled) {
    background: var(--surface-2);
  }

  .menu button:disabled {
    opacity: 0.5;
  }

  .menu button[aria-checked="true"] {
    background: var(--navigation-active-fond);
    color: var(--navigation-active-texte);
    font-weight: 600;
  }

  .menu hr {
    width: 100%;
    margin: 4px 0;
    border: none;
    border-top: 1px solid var(--bordure);
  }

  .menu-cables {
    min-width: 270px;
  }

  /* « Relation ▾ » (50B) : treize genres en quatre groupes ; le menu défile si la fenêtre est basse. */
  .menu-reorganiser {
    right: 0;
    left: auto;
    width: min(340px, calc(100vw - 24px));
    max-height: min(660px, calc(100vh - 110px));
    overflow-y: auto;
  }

  .menu-reorganiser .reconnue {
    display: grid;
    gap: 2px;
    margin: 0;
    padding: 0 6px 8px;
    font-size: 12.5px;
    line-height: 1.4;
  }

  .menu-reorganiser .reconnue span,
  .menu-reorganiser .aide-menu {
    color: var(--texte-secondaire);
  }

  .menu-reorganiser .aide-menu {
    margin: 0;
    padding: 2px 6px 6px;
    font-size: 12px;
    line-height: 1.4;
  }

  .menu-reorganiser .conseillee {
    font-weight: 700;
  }

  .menu-reorganiser .note {
    margin-left: 6px;
    color: var(--texte-secondaire);
    font-size: 11px;
    font-weight: 400;
  }

  .menu-relations {
    min-width: 280px;
    max-height: min(660px, calc(100vh - 150px));
    overflow-y: auto;
  }

  /* « Forme ▾ » (37C) : des tuiles, quatre par rang, les formes puis les zones et annotations d'avant. */
  .menu-formes {
    width: min(344px, calc(100vw - 24px));
    padding: 10px;
  }

  .titre-menu {
    padding: 4px 6px 6px;
    color: var(--texte-secondaire);
    font-size: 11px;
    font-weight: 700;
    letter-spacing: 0.02em;
  }

  .tuiles {
    display: grid;
    grid-template-columns: repeat(4, minmax(0, 1fr));
    gap: 6px;
    margin-bottom: 8px;
  }

  .menu .tuiles button {
    flex-direction: column;
    justify-content: center;
    gap: 4px;
    min-height: 62px;
    padding: 6px 2px;
    border: 1px solid transparent;
    font-size: 12px;
    text-align: center;
  }

  .menu .tuiles button[aria-checked="true"] {
    border-color: var(--principale);
  }

  .tuiles svg {
    fill: none;
    stroke: currentColor;
    stroke-width: 1.6;
  }

  .aide-menu {
    margin: 0 4px 4px;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  /* Fenêtre étroite seulement (37D) : ce que la barre ne montre plus, dans « Plus ». */
  .etroit-seulement {
    display: none;
    flex-direction: column;
  }

  .menu-affichage {
    min-width: 250px;
  }

  .menu-affichage label {
    display: flex;
    align-items: center;
    gap: 8px;
    min-height: 34px;
    padding: 0 10px;
    border-radius: 8px;
    cursor: pointer;
  }

  .menu-affichage label:hover {
    background: var(--surface-2);
  }

  .corps {
    display: grid;
    flex: 1;
    grid-template-rows: minmax(0, 1fr);
    grid-template-columns: minmax(0, 1fr);
    min-height: 0;
    position: relative;
  }

  .corps.avance {
    grid-template-columns: minmax(0, 1fr) 340px;
  }

  /* Présentation (53B) : le plan seul. Barres, volet, pages et plateau se retirent ; Échap ou F les ramène. */
  .presente .entete,
  .presente .outils,
  .presente .bandeau,
  .presente .volet,
  .presente .pied,
  .presente .invite,
  .presente :global(.pages),
  .presente :global(.plateau) {
    display: none;
  }

  .presente .corps.avance {
    grid-template-columns: minmax(0, 1fr);
  }

  .presente .plan {
    animation: entree-presentation 200ms ease-out;
  }

  @keyframes entree-presentation {
    from {
      opacity: 0.4;
    }
  }

  @media (prefers-reduced-motion: reduce) {
    .presente .plan {
      animation: none;
    }
  }

  .plan {
    position: relative;
    min-width: 0;
    min-height: 0;
    overflow: hidden;
  }

  /* Le branchement du câble survolé ou choisi (44B) : une barre au bas du plan, qui ne prend pas le pointeur. */
  .detail-branchement {
    position: absolute;
    right: 0;
    bottom: 0;
    left: 0;
    z-index: 4;
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 4px 14px;
    min-height: 44px;
    padding: 6px 12px;
    border-top: 1px solid var(--bordure);
    background: var(--surface);
    color: var(--texte);
    font-size: 13px;
    pointer-events: none;
  }

  .detail-branchement .bout {
    display: grid;
    grid-template-columns: auto auto auto;
    align-items: baseline;
    column-gap: 5px;
    min-width: 0;
  }

  .detail-branchement .role {
    grid-column: 1 / -1;
    color: var(--texte-secondaire);
    font-size: 10.5px;
    line-height: 13px;
  }

  .detail-branchement b {
    font-weight: 600;
  }

  .detail-branchement code {
    padding: 1px 6px;
    border-radius: 6px;
    background: var(--surface-2);
    font-family: var(--police-code);
    font-size: 12px;
    overflow-wrap: anywhere;
  }

  .detail-branchement .fleche {
    color: var(--principale);
    font-size: 15px;
    font-weight: 700;
  }

  .detail-branchement .precisions {
    margin-left: auto;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  /* Les commandes du plan passent au-dessus de la barre, le temps qu'elle est là. */
  .plan .pied {
    transform: translate(-50%, calc(-1 * var(--leve, 0px)));
    transition: transform var(--duree);
  }

  @media (prefers-reduced-motion: reduce) {
    .plan .pied {
      transition: none;
    }
  }

  .densite-menu {
    display: flex;
    padding: 0 6px 4px;
  }

  .densite-menu :global(.segments) {
    flex: 1;
  }

  /* Trois segments dans la largeur du menu, qui garde la sienne : il tient dans un plan de 470 pixels. */
  .densite-menu :global(.segments button) {
    flex: 1;
    min-height: 30px;
    padding: 0 6px;
  }

  .volet {
    display: grid;
    grid-template-rows: minmax(0, 1fr);
    min-height: 0;
    overflow: hidden;
  }

  .poignee-tiroir {
    display: none;
  }

  /* L'onglet Ports d'un équipement (30D) : le volet passe à 460 pixels quand le plan garde sa place. */
  @media (min-width: 1024px) {
    .corps.avance:has(.volet.large) {
      grid-template-columns: minmax(0, 1fr) 460px;
    }
  }

  /* La lettre d'un outil, à côté de son nom. */
  .touche {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    min-width: 18px;
    height: 18px;
    padding: 0 4px;
    border: 1px solid var(--bordure);
    border-radius: 5px;
    color: var(--texte-secondaire);
    font: inherit;
    font-size: 11px;
    font-weight: 600;
    line-height: 1;
  }

  /* Mode avancé : la pilule du plan, au centre, au-dessus du plateau. */
  .pied {
    position: absolute;
    bottom: 8px;
    left: 50%;
    justify-content: center;
    width: max-content;
    z-index: 3;
    display: flex;
    flex-wrap: wrap-reverse;
    align-items: center;
    gap: 6px 10px;
    max-width: calc(100% - 16px);
    pointer-events: none;
  }

  .pied > :global(*) {
    pointer-events: auto;
  }

  .commandes {
    display: flex;
    flex-wrap: wrap;
    padding: 3px;
    border: 1px solid var(--bordure);
    border-radius: 12px;
    background: var(--surface);
    box-shadow: 0 2px 8px rgb(0 0 0 / 0.12);
  }

  /* Leur menu s'ouvre vers le haut. */
  .commandes .menu {
    top: auto;
    bottom: calc(100% + 6px);
    max-height: min(calc(100vh - 230px), 520px);
  }

  .pilule {
    position: relative;
    flex-wrap: nowrap;
    align-items: center;
    gap: 2px;
    border-radius: 999px;
    padding: 3px 6px;
  }

  .pilule .outil {
    gap: 6px;
    border-radius: 999px;
    white-space: nowrap;
  }

  .pilule .filet {
    align-self: stretch;
    width: 1px;
    margin: 6px 4px;
    background: var(--bordure);
  }

  /* « Affichage » et « ⋯ » : leur menu s'accroche au bord droit de la pilule. */
  .pilule > .menu {
    right: 0;
    left: auto;
  }

  .pilule-etroite {
    display: none;
  }

  /* La mini-carte se pose au-dessus de la pilule, qui prend le bas du plan. */
  .corps.avance .plan :global(.mini-carte) {
    bottom: 58px;
  }

  /* Fenêtre moyenne : les noms s'en vont, les icônes restent. */
  @media (max-width: 1599px) {
    .pilule .nom-pilule {
      display: none;
    }
  }

  .commandes .outil {
    min-height: 32px;
  }

  .commandes .outil.carre {
    width: 32px;
  }

  .invite {
    position: absolute;
    top: 40%;
    left: 50%;
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 12px;
    width: min(420px, calc(100% - 32px));
    transform: translate(-50%, -50%);
    margin: 0;
    color: var(--texte-secondaire);
    text-align: center;
    pointer-events: none;
  }

  .invite p {
    margin: 0;
  }

  .invite .bouton {
    display: inline-flex;
    align-items: center;
    gap: 8px;
    pointer-events: auto;
  }

  .lien-texte {
    padding: 0;
    border: none;
    background: none;
    color: var(--avertissement);
    font-size: 12px;
    text-decoration: underline;
    cursor: pointer;
  }

  .bandeau {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 8px;
    margin: 0;
    padding: 6px 14px;
    font-size: 13px;
  }

  .bandeau.avertissement,
  .bandeau.info {
    background: var(--avertissement-fond);
    color: var(--avertissement);
  }

  .bandeau.erreur {
    background: var(--retard-fond);
    color: var(--retard);
  }

  .bouton.petit {
    height: 26px;
    padding: 0 10px;
    font-size: 12px;
  }

  .chargement {
    padding: 32px;
    color: var(--texte-secondaire);
  }

  /* Au-dessus du plateau et des onglets des pages, sur le bas du plan. */
  .annonce {
    position: absolute;
    bottom: 192px;
    left: 50%;
    z-index: 9;
    width: max-content;
    max-width: min(70%, calc(100% - 32px));
    transform: translateX(-50%);
    margin: 0;
    padding: 8px 14px;
    border-radius: var(--rayon);
    background: var(--texte);
    color: var(--surface);
    font-size: 13px;
    box-shadow: 0 8px 24px rgb(0 0 0 / 0.2);
  }

  /* « Annuler » dans l'annonce d'une correction (52A). */
  .annuler-annonce {
    margin-left: 8px;
    padding: 2px 6px;
    border: 0;
    border-radius: 6px;
    background: none;
    color: inherit;
    font: inherit;
    font-weight: 700;
    text-decoration: underline;
    cursor: pointer;
  }

  .annuler-annonce:focus-visible {
    outline: 2px solid var(--surface);
    outline-offset: 1px;
  }

  /* Les cinq vues tiennent côte à côte dans une fenêtre large ; sinon, une liste. */
  @media (max-width: 1400px) {
    .segments.vues {
      display: none;
    }

    .vue-liste {
      display: block;
    }
  }

  /* Fenêtre moyenne : Annuler et Rétablir gardent leur icône (et leur nom pour les lecteurs d'écran) ;
     en mode avancé, « Importer… » rejoint « Plus ». */
  @media (max-width: 1000px) {
    .nom-large {
      display: none;
    }

    .icone-etroite {
      display: inline-flex;
    }

    .tres-large {
      display: none;
    }

    .ancre.plus.avance {
      display: inline-flex;
    }
  }

  /* Mode avancé, fenêtre moyenne : le volet des propriétés s'ouvre par-dessus le plan. */
  @media (max-width: 860px) {
    .corps.avance {
      grid-template-columns: minmax(0, 1fr);
    }

    .bouton-volet {
      display: inline-flex;
    }

    .volet {
      position: absolute;
      top: 0;
      right: 0;
      bottom: 0;
      z-index: 6;
      display: none;
      width: min(340px, 100%);
      box-shadow: -8px 0 24px rgb(0 0 0 / 0.16);
    }

    .volet.ouvert {
      display: grid;
    }

    .volet.large {
      width: min(460px, 100%);
    }
  }

  /* Fenêtre étroite (30F) : le volet devient un tiroir par le bas ; le plan reste visible au-dessus. */
  @media (max-width: 620px) {
    .volet,
    .volet.large {
      top: auto;
      left: 0;
      width: auto;
      height: var(--hauteur-tiroir, 65%);
      max-height: calc(100% - 24px);
      grid-template-rows: auto minmax(0, 1fr);
      border-top: 1px solid var(--bordure);
      border-radius: 14px 14px 0 0;
      background: var(--surface);
      box-shadow: 0 -10px 28px rgb(0 0 0 / 0.18);
    }

    .volet :global(.panneau) {
      border-left: none;
    }

    .poignee-tiroir {
      display: grid;
      width: 100%;
      height: 18px;
      padding: 0;
      border: none;
      background: var(--surface);
      cursor: ns-resize;
      touch-action: none;
      place-items: center;
    }

    .poignee-tiroir span {
      width: 36px;
      height: 4px;
      border-radius: 2px;
      background: var(--bordure);
    }
  }

  /* Fenêtre étroite (11D) : l'en-tête garde le retour, le titre et le mode ; le reste passe sous « Plus ». */
  @media (max-width: 620px) {
    .entete,
    .outils {
      padding: 8px 10px;
    }

    /* La mini-carte prendrait la place des commandes du plan. */
    .plan :global(.mini-carte) {
      display: none;
    }

    .large,
    .touche,
    .pilule-large {
      display: none;
    }

    .pilule-etroite {
      display: inline-flex;
    }

    /* Le plan est bas : les menus de la pilule ne montent pas plus haut que lui. */
    .commandes .menu {
      max-height: calc(100vh - 330px);
    }

    .ancre.plus {
      display: inline-flex;
    }

    .etroit-seulement {
      display: flex;
    }

    /* « Forme ▾ » : son menu se pose sous toute la barre, d'un bord à l'autre, pour tenir dans 470 pixels. */
    .outils {
      position: relative;
    }

    .ancre.ancre-formes {
      position: static;
    }

    .menu-formes {
      right: 8px;
      left: 8px;
      width: auto;
    }

    .nom-retour {
      position: absolute;
      width: 1px;
      height: 1px;
      overflow: hidden;
      clip-path: inset(50%);
      white-space: nowrap;
    }

    .sauvegarde.enregistre,
    .sauvegarde.modifie,
    .sauvegarde.enregistrement {
      position: absolute;
      width: 1px;
      height: 1px;
      overflow: hidden;
      clip-path: inset(50%);
    }

    .champ.titre {
      flex: 1 1 0;
      min-width: 60px;
    }

    /* Le titre prend la place ; « Plus » suit les trois outils gardés (11D). */
    .ressort {
      display: none;
    }

    .annonce {
      max-width: calc(100% - 24px);
    }
  }

  /* ------------------------------------------------------------------------------------------------------------------
     Le cadre flottant (rangée 54) : le plan prend toute la fenêtre ; l'en-tête en deux îlots, la barre unique en bas et
     le tiroir flottent au-dessus de lui. L'exercice et la comparaison gardent leurs barres et le volet à côté du plan.
     ------------------------------------------------------------------------------------------------------------------ */
  .editeur-topologie {
    --verre: color-mix(in srgb, var(--surface) 86%, transparent);
    --tiroir: 0px;
  }

  @media (min-width: 901px) {
    .avec-tiroir {
      --tiroir: 352px;
    }
  }

  @media (min-width: 901px) {
    .avec-tiroir.tiroir-large:has(.volet.large) {
      --tiroir: 472px;
    }
  }

  .ilot,
  .socle .outils,
  .catalogue,
  .fenetre-pages {
    border: 1px solid var(--bordure);
    border-radius: 14px;
    background: var(--verre);
    backdrop-filter: blur(14px);
    box-shadow: 0 8px 24px rgb(0 0 0 / 0.18);
  }

  @media (prefers-reduced-transparency: reduce) {
    .editeur-topologie {
      --verre: var(--surface);
    }

    .ilot,
    .socle .outils,
    .catalogue,
    .fenetre-pages {
      backdrop-filter: none;
    }
  }

  .filet {
    flex: none;
    align-self: stretch;
    width: 1px;
    margin: 8px 4px;
    background: var(--bordure);
  }

  .ancre.plus {
    display: inline-flex;
  }

  /* --- L'en-tête : le schéma à gauche, ce qu'on en fait à droite --- */
  .entete.flottante {
    position: absolute;
    top: 12px;
    right: 12px;
    left: 12px;
    z-index: 9;
    flex-wrap: nowrap;
    align-items: flex-start;
    justify-content: space-between;
    padding: 0;
    border: none;
    background: none;
    pointer-events: none;
  }

  .ilot {
    display: flex;
    align-items: center;
    gap: 2px;
    min-width: 0;
    padding: 4px 6px;
    pointer-events: auto;
  }

  .ilot.gauche {
    flex: 0 1 auto;
  }

  .ilot.droite {
    flex: none;
    gap: 4px;
  }

  .ilot .champ.titre {
    max-width: 260px;
    font-size: 16px;
  }

  .ilot .sauvegarde {
    padding: 0 6px;
  }

  .ilot .vue-liste {
    display: block;
    height: 36px;
  }

  .pagination {
    display: flex;
    align-items: center;
    min-width: 0;
  }

  .page-courante {
    flex: 0 1 auto;
    min-width: 0;
    padding: 0 8px;
  }

  .nom-page {
    max-width: 160px;
    overflow: hidden;
    text-overflow: ellipsis;
  }

  .rang-page {
    color: var(--texte-secondaire);
    font-size: 12px;
    font-variant-numeric: tabular-nums;
  }

  .menu-plus {
    min-width: 290px;
  }

  .menu-plus .segments.mode {
    margin: 4px;
  }

  .menu-plus .segments.mode button {
    flex: 1;
  }

  .menu .note {
    margin-left: auto;
    padding-left: 12px;
    white-space: nowrap;
    color: var(--texte-secondaire);
    font-size: 12px;
    font-weight: 400;
  }

  .menu-reorganiser .note {
    margin-left: 6px;
    padding-left: 0;
  }

  /* De mémoire : « ⋯ » est dans la barre du bas, son menu monte. */
  .menu-plus.vers-le-haut {
    top: auto;
    bottom: calc(100% + 8px);
  }

  .cadre .bandeau {
    position: absolute;
    top: 64px;
    right: 12px;
    left: 12px;
    z-index: 8;
    border: 1px solid var(--bordure);
    border-radius: 12px;
    box-shadow: 0 8px 24px rgb(0 0 0 / 0.18);
  }

  .fenetre-pages {
    position: absolute;
    top: 64px;
    left: 12px;
    z-index: 9;
    max-width: calc(100% - 24px - var(--tiroir));
    padding: 4px;
    animation: descendre 150ms cubic-bezier(0.2, 0, 0, 1);
  }

  .fenetre-pages :global(.pages) {
    border-top: none;
    background: none;
  }

  /* --- La barre unique, en bas au centre de ce que le tiroir laisse voir --- */
  .socle {
    position: absolute;
    right: calc(12px + var(--tiroir));
    bottom: 12px;
    left: 12px;
    z-index: 7;
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 8px;
    pointer-events: none;
    container-type: inline-size;
    transition: right 150ms cubic-bezier(0.2, 0, 0, 1);
  }

  .socle > :global(*) {
    pointer-events: auto;
  }

  .socle .outils {
    position: relative;
    flex-wrap: nowrap;
    gap: 2px;
    max-width: 100%;
    padding: 4px 6px;
  }

  .socle .outils .outil {
    padding: 0 10px;
  }

  .socle .outils .outil.carre {
    padding: 0;
  }

  .socle .zoom {
    gap: 0;
  }

  .socle .niveau {
    min-width: 48px;
  }

  .b-ajouter {
    color: var(--principale-texte);
    font-weight: 600;
  }

  .b-reste {
    display: none;
  }

  /* Les menus de la barre montent. */
  .socle .menu {
    top: auto;
    bottom: calc(100% + 8px);
    max-height: min(calc(100vh - 150px), 560px);
  }

  .socle .outils > .menu {
    right: 0;
    left: auto;
  }

  .socle .menu-reorganiser {
    right: auto;
    left: 50%;
    max-height: min(660px, calc(100vh - 150px));
    transform: translateX(-50%);
  }

  .catalogue {
    display: flex;
    flex-direction: column;
    gap: 8px;
    width: min(580px, 100%);
    padding: 10px;
    animation: monter 150ms cubic-bezier(0.2, 0, 0, 1);
  }

  .entree-decrire {
    display: flex;
    align-items: center;
    gap: 10px;
    min-height: 40px;
    padding: 6px 12px;
    border: 1px solid var(--bordure);
    border-radius: 10px;
    background: var(--fond);
    color: var(--texte-secondaire);
    font: inherit;
    font-size: 13px;
    text-align: left;
    cursor: pointer;
  }

  .entree-decrire b {
    color: var(--texte);
  }

  .entree-decrire:hover {
    background: var(--actif);
  }

  .entree-decrire:focus-visible {
    outline: 2px solid var(--focus);
    outline-offset: 2px;
  }

  .aide-catalogue {
    display: flex;
    flex-wrap: wrap;
    gap: 4px 14px;
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .aide-catalogue span {
    display: inline-flex;
    align-items: center;
    gap: 5px;
  }

  @keyframes monter {
    from {
      opacity: 0;
      transform: translateY(6px);
    }
  }

  @keyframes descendre {
    from {
      opacity: 0;
      transform: translateY(-6px);
    }
  }

  @keyframes glisser {
    from {
      opacity: 0;
      transform: translateX(10px);
    }
  }

  /* La barre se serre par paliers, d'après la place que le tiroir lui laisse. */
  @container (max-width: 1180px) {
    .socle .touche,
    .socle .b-reorganiser .nom-pilule,
    .socle .b-affichage .nom-barre,
    .socle .b-ajuster .nom-barre {
      display: none;
    }
  }

  @container (max-width: 860px) {
    .socle .b-zoom,
    .socle .b-flux,
    .socle .b-nom-selection {
      display: none;
    }
  }

  @container (max-width: 660px) {
    .socle .b-main,
    .socle .b-relation,
    .socle .b-reorganiser,
    .socle .b-niveau,
    .socle .b-affichage,
    .socle .groupe {
      display: none;
    }

    .socle .b-reste {
      display: inline-flex;
    }

    .socle .outils .outil {
      padding: 0 8px;
    }

    .socle .outils .outil.carre {
      padding: 0;
    }

    /* Les menus prennent la largeur de la barre : ils ne sortent pas de la fenêtre. */
    .socle .ancre {
      position: static;
    }

    .socle .menu,
    .socle .menu-reorganiser {
      right: 0;
      left: 0;
      width: auto;
      min-width: 0;
      transform: none;
    }
  }

  /* --- Le plan sous le cadre --- */
  .flottant .corps.avance {
    grid-template-columns: minmax(0, 1fr);
  }

  .flottant .plan :global(.mini-carte) {
    right: calc(10px + var(--tiroir));
    bottom: 70px;
  }

  .cadre .plan :global(.recherche-schema) {
    top: 64px;
    right: calc(12px + var(--tiroir));
  }

  .flottant .detail-branchement {
    right: calc(12px + var(--tiroir));
    bottom: 68px;
    left: 12px;
    border: 1px solid var(--bordure);
    border-radius: 12px;
    box-shadow: 0 8px 24px rgb(0 0 0 / 0.18);
  }

  /* L'avis flotte au-dessus du plan : il ne lui prend ni le survol ni le clic ; son bouton « Annuler » reste un bouton. */
  .flottant .annonce {
    bottom: 76px;
    pointer-events: none;
  }

  .flottant .annonce .annuler-annonce {
    pointer-events: auto;
  }

  /* --- Le tiroir (54D) : par-dessus le plan, sous l'îlot de droite --- */
  .flottant .volet {
    z-index: 8;
  }

  .fermer-tiroir {
    position: absolute;
    top: 6px;
    right: 8px;
    z-index: 1;
    width: 32px;
    min-height: 32px;
    color: var(--texte-secondaire);
  }

  /* La croix a sa place dans l'en-tête du panneau : le titre, l'état et « ⋯ » lui laissent le coin. */
  .volet:has(:global(.panneau.equipement)) .fermer-tiroir {
    top: 20px;
  }

  .flottant .volet :global(.panneau .tete) {
    padding-right: 46px;
  }

  .flottant .volet :global(.panneau > .titre) {
    min-height: 26px;
    padding-right: 34px;
  }

  @media (max-width: 620px) {
    .fermer-tiroir {
      top: 22px;
    }

    .volet:has(:global(.panneau.equipement)) .fermer-tiroir {
      top: 36px;
    }
  }

  @media (min-width: 621px) {
    .flottant .volet {
      position: absolute;
      top: 12px;
      right: 12px;
      bottom: 12px;
      display: none;
      width: min(340px, calc(100% - 24px));
      border: 1px solid var(--bordure);
      border-radius: 14px;
      background: var(--surface);
      box-shadow: 0 12px 32px rgb(0 0 0 / 0.24);
    }

    .cadre .volet {
      top: 64px;
    }

    .flottant .volet.ouvert {
      display: grid;
      animation: glisser 150ms cubic-bezier(0.2, 0, 0, 1);
    }

    .flottant .volet :global(.panneau) {
      border-left: none;
    }
  }

  /* L'onglet Ports d'un équipement (30D) : le tiroir s'élargit, il ne prend rien au plan. */
  @media (min-width: 621px) {
    .flottant .volet.large {
      width: min(460px, calc(100% - 24px));
    }
  }

  /* --- Fenêtres moyennes et étroites : l'en-tête se serre --- */
  @media (max-width: 1180px) {
    .ilot .sauvegarde.enregistre,
    .ilot .sauvegarde.modifie,
    .ilot .sauvegarde.enregistrement {
      position: absolute;
      width: 1px;
      height: 1px;
      overflow: hidden;
      clip-path: inset(50%);
    }

    .nom-page {
      max-width: 110px;
    }
  }

  @media (max-width: 980px) {
    .e-presenter,
    .e-exporter {
      display: none;
    }

    .ilot .champ.titre {
      max-width: 200px;
    }
  }

  @media (max-width: 760px) {
    .e-voisine,
    .e-annuler,
    .ilot.gauche .filet {
      display: none;
    }
  }

  @media (max-width: 620px) {
    .entete.flottante {
      top: 8px;
      right: 8px;
      left: 8px;
      padding: 0;
    }

    .socle {
      right: 8px;
      bottom: 8px;
      left: 8px;
    }

    .e-revue,
    .ilot .vue-liste {
      display: none;
    }

    .nom-page {
      display: none;
    }

    .ilot .champ.titre {
      flex: 1 1 0;
      min-width: 60px;
    }

    .fenetre-pages {
      top: 58px;
      left: 8px;
      max-width: calc(100% - 16px);
    }

    .flottant .plan :global(.mini-carte) {
      display: none;
    }
  }

  @media (prefers-reduced-motion: reduce) {
    .socle {
      transition: none;
    }

    .catalogue,
    .fenetre-pages,
    .flottant .volet.ouvert {
      animation: none;
    }
  }

  .presente .socle,
  .presente .fenetre-pages {
    display: none;
  }
</style>
