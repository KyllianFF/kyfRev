<script lang="ts">
  import { onDestroy, onMount, tick } from "svelte";
  import { api, messageErreur } from "../../lib/api";
  import Check from "@lucide/svelte/icons/check";
  import { aChoisir, correctionDuPoint } from "../../lib/topologie/corrections";
  import type { EditeurSchema } from "../../lib/topologie/etat.svelte";
  import { TYPES } from "../../lib/topologie/catalogue";
  import type { OperationProposee } from "../../lib/topologie/intention";
  import type { Point, Schema } from "../../lib/topologie/modele";
  import { relier } from "../../lib/topologie/operations";
  import {
    type Ajout,
    ajoutsDeLAssistant,
    ajoutsParRegles,
    apercuDe,
    appliquerAjouts,
    type CarteAjout,
    copieSecurisee,
    type NonRetenu,
    NIVEAUX,
    type NiveauDeSecurite,
    nomDuNiveau,
  } from "../../lib/topologie/securiser";
  import {
    alertesDuPlan,
    appliquerDisposition,
    type ConstatAssistant,
    decrireSchema,
    FAMILLES,
    type FaconDeRanger,
    type Famille,
    ignorer,
    numerosDuPlan,
    parFamille,
    type PointDeRevue,
    proposerDisposition,
    retablir,
    revueDe,
    texteDeLaDisposition,
  } from "../../lib/topologie/revue";

  // Le volet « Revue du schéma » (rangées 47C et 49) : des points de vigilance numérotés comme sur le plan. La cohérence
  // et les croisements sont calculés par l'éditeur ; la sécurité vient de l'assistant, à la demande. « Corriger » propose
  // la valeur de chaque côté, ou les places qui défont les croisements : rien n'est écrit avant « Appliquer ».
  // Rangée 52A : le bouton d'un point dit ce qu'il fait et le fait (« Passer les 14 en cuivre »), un Ctrl+Z défait ; la
  // carte survolée entoure sur le plan ce dont elle parle, et un numéro du plan ramène à sa carte.
  let {
    editeur,
    onmontrer,
    oncadrer,
    oncorriger,
    onnumeros,
    onhalo,
    onalertes,
    onvoir,
    onapercu,
    onrange,
    oncopie,
    onsimuler,
    ondecouper,
    onfermer,
  }: {
    editeur: EditeurSchema;
    /** Montre un objet sur le plan. */
    onmontrer: (objet: string) => void;
    /** « Montrer » d'un point qui en désigne plusieurs : tous dans le champ. */
    oncadrer: (objets: string[]) => void;
    /** Ouvre les propriétés d'un objet, pour le corriger à la main. */
    oncorriger: (objet: string) => void;
    /** Les numéros à poser sur le plan. */
    onnumeros: (numeros: { objet: string; numero: number; titre: string; ton?: "trouvee" | "critique" }[]) => void;
    /** Ce que la carte survolée, ou qui a le focus, concerne : à entourer sur le plan. Rien : plus de halo. */
    onhalo: (objets: readonly string[] | null) => void;
    /** Niveau 3 (52C) : les adresses en cause à écrire sous les équipements, les câbles à épaissir. Rien : plus d'alerte. */
    onalertes: (alertes: { adresses: Map<string, string>; liens: Set<string>; chemins: Set<string>; cibles: Set<string> } | null) => void;
    /** Fenêtre étroite : la carte du tiroir change, le plan se cadre sur ce dont elle parle, sans rien choisir. */
    onvoir: (objets: string[]) => void;
    /** Les places proposées, à montrer en tirets sur le plan ; rien : plus d'aperçu. */
    onapercu: (places: ReadonlyMap<string, Point> | null) => void;
    /** Le plan vient d'être rangé : il se montre en entier. */
    onrange: () => void;
    /** « Dupliquer vers une variante » : crée dans le coffre la copie sécurisée, puis l'ouvre ; l'original reste tel quel. */
    oncopie: (copie: Schema) => void;
    /** Ouvre la simulation de panne (52D), sur ces éléments déjà en panne. */
    onsimuler: (pannes: string[]) => void;
    /** Une page trop chargée (52F) : ouvre la proposition de découpage pour elle. */
    ondecouper: (page: string) => void;
    onfermer: () => void;
  } = $props();

  type Etat = { genre: "repos" } | { genre: "encours" } | { genre: "fait" } | { genre: "panne"; titre: string; aide: string };

  let assistant = $state<{ disponible: boolean; moteur: string } | null>(null);
  let etat = $state<Etat>({ genre: "repos" });
  let constats = $state<ConstatAssistant[]>([]);
  let filtre = $state<Famille | "tout">("tout");
  /** Le point dont la correction est ouverte (sa clé), les valeurs choisies, la façon de ranger. */
  let ouvert = $state<string | null>(null);
  let valeurs = $state<Record<string, string>>({});
  let facon = $state<FaconDeRanger>("peu");
  let toutCorriger = $state(false);
  let rang = $state(0);
  /** La carte survolée, ou qui a le focus (sa clé) : son halo est sur le plan. */
  let survol = $state<string | null>(null);
  /** Les points corrigés depuis l'ouverture du volet : repliés en « Corrigé » tant qu'un Ctrl+Z ne les ramène pas. */
  let faits = $state<{ cle: string; titre: string }[]>([]);
  /** « Sécuriser ce schéma » (49C, 55) : le niveau choisi, et l'intention de l'assistant pour chacun, s'il a été demandé. */
  let securiser = $state(false);
  let niveau = $state<NiveauDeSecurite>("standard");
  let proposes = $state.raw<Record<NiveauDeSecurite, OperationProposee[]> | null>(null);
  /** Les ajouts écartés de la prévisualisation, par leur clé : leur carte reste, « Garder » les ramène. */
  let ignores = $state<string[]>([]);
  /** « Réorganiser toute la page » (55B, P1) : proposé dans le pied, jamais fait d'office. */
  let toutRanger = $state(false);
  let etatAjouts = $state<Etat>({ genre: "repos" });
  let etroit = $state(false);
  let racine = $state<HTMLElement>();
  let demande = 0;

  const revue = $derived(revueDe(editeur.schema, constats));
  const nombres = $derived(parFamille(revue.points));
  /** Les points montrés, chacun avec son numéro : celui de la liste entière, le même que sur le plan. */
  const montres = $derived(
    revue.points.map((point, k) => ({ point, numero: k + 1 })).filter((x) => filtre === "tout" || x.point.famille === filtre),
  );
  const courant = $derived(Math.min(rang, Math.max(0, montres.length - 1)));
  const visibles = $derived(etroit ? montres.slice(courant, courant + 1) : montres);
  const nomFamille = (f: Famille) => FAMILLES.find((x) => x.valeur === f)?.nom ?? "";

  /** Ce qui se corrige tout seul, par point : la valeur proposée de chaque côté. */
  const corrections = $derived(
    new Map(revue.points.flatMap((p) => {
      const c = correctionDuPoint(editeur.schema, p);
      return c ? [[p.cle, c] as const] : [];
    })),
  );
  const pointOuvert = $derived(revue.points.find((p) => p.cle === ouvert) ?? null);
  const corriges = $derived(etroit ? [] : faits.filter((f) => !revue.points.some((p) => p.cle === f.cle)));
  $effect(() => onalertes(securiser ? null : alertesDuPlan(revue.points)));
  // Le halo : la carte survolée ; en fenêtre étroite, la seule carte montrée.
  $effect(() => {
    const point = securiser ? undefined : (visibles.find((v) => v.point.cle === survol)?.point ?? (etroit ? visibles[0]?.point : undefined));
    onhalo(point && point.objets.length > 0 ? point.objets : null);
  });
  /** La disposition proposée, tant que le point des croisements est ouvert. */
  const disposition = $derived(pointOuvert?.ranger && !editeur.fige ? proposerDisposition(editeur.schema, editeur.pageMontree, facon) : null);

  $effect(() =>
    onnumeros(
      securiser
        ? cartes.flatMap((c) => (c.numero && c.ancre ? [{ objet: c.ancre, numero: c.numero, titre: c.titre, ton: "trouvee" as const }] : []))
        : numerosDuPlan(revue.points).map((n) => ({ objet: n.objet, numero: n.numero, titre: n.titre, ...(n.critique ? { ton: "critique" as const } : {}) })),
    ),
  );
  // Le plan se montre en entier quand le calque paraît, change de profil ou s'en va : il a pu descendre d'un rang.
  let dejaVu = false;
  $effect(() => {
    void securiser;
    void niveau;
    if (dejaVu) onrange();
    dejaVu = true;
  });
  // La prévisualisation (51C) : le plan montre le schéma tel qu'il serait ; rien n'est écrit avant « Appliquer ».
  $effect(() => {
    editeur.apercu = apercu ? { schema: apercu.schema, marques: apercu.marques, deplaces: apercu.deplaces } : null;
  });
  $effect(() => onapercu(disposition?.places ?? null));

  function ouvrir(point: PointDeRevue) {
    toutCorriger = false;
    valeurs = {};
    facon = "peu";
    ouvert = point.cle;
    if (point.objets[0]) onmontrer(point.objets[0]);
    // La correction s'ouvre sous son point : elle vient à la vue, où que la liste en soit.
    void tick().then(() => racine?.querySelector("[data-correction]")?.scrollIntoView({ block: "nearest" }));
  }

  function fermerCorrection() {
    ouvert = null;
    valeurs = {};
  }

/** Annonce ce qui vient d'être corrigé, avec « Annuler », et replie les cartes en « Corrigé ». */
  function noter(points: readonly PointDeRevue[], annonce: string) {
    editeur.annulable = annonce;
    const cles = new Set(points.map((p) => p.cle));
    faits = [...faits.filter((f) => !cles.has(f.cle)), ...points.map((p) => ({ cle: p.cle, titre: p.titre }))];
  }

  function appliquerCorrection(point: PointDeRevue) {
    const choisies = { ...valeurs };
    const annonce = "Corrigé.";
    if (editeur.agir((s) => correctionDuPoint(s, point)?.appliquer(s, choisies), annonce)) noter([point], annonce);
    fermerCorrection();
  }

  /** Le bouton du point (52A) : il dit ce qu'il fait, et le fait avec les valeurs proposées. */
  function corrigerDUnGeste(point: PointDeRevue) {
    const correction = corrections.get(point.cle);
    if (!correction) return;
    const annonce = `${correction.fait}.`;
    if (editeur.agir((s) => correctionDuPoint(s, point)?.appliquer(s), annonce)) noter([point], annonce);
    fermerCorrection();
  }

  const SAISIES: Partial<Record<NonNullable<PointDeRevue["genre"]>, string>> = {
    passerelle: "Saisir la passerelle…",
    "mac-double": "Saisir l'adresse MAC…",
    "adresse-double": "Saisir l'adresse…",
    masque: "Saisir le masque…",
    "sous-reseaux": "Saisir l'adresse…",
    "adresse-reservee": "Saisir l'adresse…",
  };
  /** Ce qui n'a pas de correction sûre ne fait pas semblant : le bouton dit ce qu'il reste à écrire. */
  const saisieDe = (point: PointDeRevue) => (point.genre ? SAISIES[point.genre] : undefined) ?? "Ouvrir ses propriétés…";

  /** Deux équipements partagent une adresse exprès (VRRP, HSRP, cluster) : une relation le dit, la règle se tait (52C). */
  function declarerVirtuelle(point: PointDeRevue) {
    const paire = point.virtuelle;
    if (!paire) return;
    const annonce = "Adresse virtuelle déclarée : elle n'est plus signalée.";
    const fait = editeur.agir((s) => void relier(s, { genre: "haute-disponibilite", de: paire[0], vers: paire[1], nom: "Adresse virtuelle" }), annonce);
    if (fait) editeur.annulable = annonce;
  }

  /** Passe à une autre carte du tiroir : le plan suit, pour que son halo se voie au-dessus. */
  function allerAuPoint(place: number) {
    rang = place;
    const objets = montres[place]?.point.objets ?? [];
    if (objets.length > 0) onvoir([...objets]);
  }

  /** Un numéro du plan ramène à sa carte : elle vient à la vue et prend le focus. */
  export function ouvrirLePoint(objet: string) {
    if (securiser) return;
    const trouve = (liste: typeof montres) => liste.findIndex((x) => x.point.objets[0] === objet);
    if (trouve(montres) < 0) filtre = "tout";
    void tick().then(() => {
      const place = trouve(montres);
      const cle = montres[place]?.point.cle;
      if (cle === undefined) return;
      rang = place;
      void tick().then(() => {
        const carte = [...(racine?.querySelectorAll<HTMLElement>("li[data-cle]") ?? [])].find((li) => li.dataset.cle === cle);
        carte?.scrollIntoView({ block: "nearest" });
        (carte?.querySelector<HTMLElement>("button") ?? carte)?.focus();
      });
    });
  }

  function appliquerTout() {
    const points = revue.points.filter((p) => corrections.has(p.cle));
    // Chaque correction se recalcule sur le schéma déjà corrigé : deux points peuvent toucher la même interface.
    const annonce = `${points.length} point${points.length > 1 ? "s" : ""} corrigé${points.length > 1 ? "s" : ""}.`;
    const fait = editeur.agir((s) => {
      for (const p of points) correctionDuPoint(s, p)?.appliquer(s);
    }, annonce);
    if (fait) noter(points, annonce);
    toutCorriger = false;
    fermerCorrection();
  }

  let media: MediaQueryList | undefined;
  const mesurer = () => (etroit = media?.matches ?? false);
  onMount(() => {
    media = window.matchMedia("(max-width: 620px)");
    mesurer();
    media.addEventListener("change", mesurer);
    void api
      .assistantSchema()
      .then((reponse) => (assistant = reponse))
      .catch(() => (assistant = { disponible: false, moteur: "" }));
  });
  onDestroy(() => {
    media?.removeEventListener("change", mesurer);
    onnumeros([]);
    onhalo(null);
    onalertes(null);
    onapercu(null);
    editeur.apercu = null;
    if (etat.genre === "encours" || etatAjouts.genre === "encours") void api.arreterRevueSchema().catch(() => undefined);
  });

  async function demander() {
    if (etat.genre === "encours") return;
    const numero = ++demande;
    const { texte, elements } = decrireSchema(editeur.schema);
    etat = { genre: "encours" };
    try {
      const reponse = await api.revueSchema(editeur.schema.titre, texte, elements);
      if (numero !== demande) return;
      if (reponse.etat === "ok") {
        constats = reponse.constats;
        etat = { genre: "fait" };
      } else if (reponse.etat === "panne") {
        etat = { genre: "panne", titre: reponse.titre, aide: reponse.aide };
      } else {
        etat = constats.length > 0 ? { genre: "fait" } : { genre: "repos" };
      }
    } catch (erreur) {
      if (numero === demande) etat = { genre: "panne", titre: "La revue n'a pas abouti.", aide: messageErreur(erreur) };
    }
  }

  function arreter() {
    void api.arreterRevueSchema().catch(() => undefined);
  }

  function ranger() {
    if (!disposition) return;
    const places = disposition.places;
    editeur.agir((s) => void appliquerDisposition(s, places), `${texteDeLaDisposition(places.size)} Ctrl+Z pour revenir.`);
    fermerCorrection();
    onrange();
  }

  /** L'intention du niveau, vérifiée par l'éditeur : celle de l'assistant, sinon celle des règles. `sauf` : ce qui est écarté. */
  const intention = (schema: Schema, pour: NiveauDeSecurite, sauf: readonly string[]): { ajouts: Ajout[]; nonRetenus: NonRetenu[] } =>
    proposes ? ajoutsDeLAssistant(schema, proposes[pour], sauf) : { ajouts: ajoutsParRegles(schema, pour, sauf), nonRetenus: [] };
  /** Tout ce qui est proposé pour le niveau, écarté ou non : une carte chacun, et ce qui n'a pas été retenu (55C, R1). */
  const candidats = $derived(securiser ? intention(editeur.schema, niveau, []) : { ajouts: [], nonRetenus: [] });
  /** Ce qui est gardé : c'est cela que le plan montre, et qu'« Appliquer » écrit. */
  const ajouts = $derived<Ajout[]>(securiser ? intention(editeur.schema, niveau, ignores).ajouts : []);
  const comment = $derived({ ranger: toutRanger, page: editeur.pageMontree });
  /** Le calque : les ajouts dessinés sur le schéma tel qu'il serait, et leurs cartes numérotées comme sur le plan. */
  const apercu = $derived(securiser && ajouts.length > 0 ? apercuDe(editeur.schema, ajouts, comment) : null);
  const cartes = $derived<CarteAjout[]>(apercu?.cartes ?? []);
  /** Une ligne du volet : gardée (dessinée sur le plan), écartée, ou sans appui parce que ce dont elle dépend est écarté. */
  type Ligne = { ajout: Ajout; carte?: CarteAjout; etat: "garde" | "ecarte" | "depend" };
  const lignes = $derived<Ligne[]>(
    candidats.ajouts.map((ajout) => {
      const carte = cartes.find((c) => c.cle === ajout.cle);
      return carte ? { ajout, carte, etat: "garde" } : { ajout, etat: ignores.includes(ajout.cle) ? "ecarte" : "depend" };
    }),
  );
  /** Ce qu'« Appliquer » fera, en une ligne : ce qui s'ajoute, et ce qui change de place. */
  const bilan = $derived.by(() => {
    if (!apercu) return "";
    const nouveaux = (ids: { id: string }[]) => ids.filter((x) => apercu.marques.get(x.id) === "ajout").length;
    const [equipements, zones, cables] = [nouveaux(apercu.schema.equipements), nouveaux(apercu.schema.groupes), nouveaux(apercu.schema.liens)];
    const vlans = apercu.schema.vlans.length - editeur.schema.vlans.length;
    const faits = [equipements > 0 ? pluriel(equipements, "équipement") : "", zones > 0 ? pluriel(zones, "zone") : "", vlans > 0 ? `${vlans} VLAN` : ""].filter(Boolean);
    if (faits.length === 0 && cables > 0) faits.push(pluriel(cables, "câble"));
    const deplaces = apercu.deplaces.size;
    return [faits.join(", "), deplaces > 0 ? `${deplaces} déplacé${deplaces > 1 ? "s" : ""}` : "", "rien n'est écrit"].filter(Boolean).join(" · ");
  });

  /** Écrit sur le schéma ce qui est gardé, d'un seul geste : un Ctrl+Z retire tout. */
  function toutAppliquer() {
    const [n, gardes, ainsi] = [cartes.length, ajouts, comment];
    if (n === 0) return;
    editeur.selection = [];
    toutRanger = false;
    editeur.appliquerDeLApercu((s) => void appliquerAjouts(s, gardes, ainsi), `${n} ajout${n > 1 ? "s" : ""} appliqué${n > 1 ? "s" : ""}, en « prévu » sur le schéma. Ctrl+Z pour ${n > 1 ? "les" : "le"} retirer.`);
  }
  /** Garde ou écarte un ajout : le plan se replace aussitôt, et ce qui en dépendait s'en va avec lui. */
  function basculer(ligne: Ligne) {
    if (ligne.etat === "depend") return;
    ignores = ligne.etat === "garde" ? [...ignores, ligne.ajout.cle] : ignores.filter((cle) => cle !== ligne.ajout.cle);
  }
  /** « Montrer » : l'ajout et ce à quoi il se relie, dans le champ. */
  function montrerLAjout(carte: CarteAjout) {
    if (!apercu || !carte.ancre) return;
    const voisins = apercu.schema.liens.flatMap((l) => (l.a.equipement === carte.ancre ? [l.b.equipement] : l.b.equipement === carte.ancre ? [l.a.equipement] : []));
    oncadrer([carte.ancre, ...voisins].filter((id) => apercu.schema.equipements.some((e) => e.id === id)));
  }
  /** Sur une carte : Espace garde ou écarte, Entrée applique ; Échap, partout dans le volet, annule la prévisualisation. */
  function toucheSurLaCarte(evenement: KeyboardEvent, ligne: Ligne) {
    if (evenement.target !== evenement.currentTarget) return;
    if (evenement.key === " ") {
      evenement.preventDefault();
      basculer(ligne);
    } else if (evenement.key === "Enter") {
      evenement.preventDefault();
      toutAppliquer();
    }
  }
  function toucheDansSecuriser(evenement: KeyboardEvent) {
    if (evenement.key !== "Escape") return;
    evenement.stopPropagation();
    quitterSecuriser();
  }
  function quitterSecuriser() {
    securiser = false;
    toutRanger = false;
    ignores = [];
  }
  function dupliquer() {
    if (ajouts.length > 0) oncopie(copieSecurisee(editeur.schema, niveau, ajouts).schema);
  }

  async function demanderAjouts() {
    if (etatAjouts.genre === "encours" || etat.genre === "encours") return;
    const numero = ++demande;
    // Ce qui part : des noms, des types, des rôles, des liens et des VLAN. Ni adresse ni place (55A).
    const { texte } = decrireSchema(editeur.schema, { nomsSeuls: true });
    etatAjouts = { genre: "encours" };
    try {
      const reponse = await api.securiserSchema(editeur.schema.titre, texte, TYPES.map((t) => `${t.type} (${t.nom})`));
      if (numero !== demande) return;
      if (reponse.etat === "ok") {
        proposes = reponse.niveaux;
        // Ce qui sort des douze ajouts connus n'est jamais gardé d'office : c'est à vous de le cocher (L1).
        const libres = NIVEAUX.flatMap((n) => ajoutsDeLAssistant(editeur.schema, reponse.niveaux[n.valeur] ?? []).ajouts.filter((a) => a.libre).map((a) => a.cle));
        ignores = [...new Set([...ignores, ...libres])];
        etatAjouts = { genre: "fait" };
      } else if (reponse.etat === "panne") {
        etatAjouts = { genre: "panne", titre: reponse.titre, aide: reponse.aide };
      } else {
        etatAjouts = proposes ? { genre: "fait" } : { genre: "repos" };
      }
    } catch (erreur) {
      if (numero === demande) etatAjouts = { genre: "panne", titre: "La demande n'a pas abouti.", aide: messageErreur(erreur) };
    }
  }

  /** Ouvre « Sécuriser » ; depuis un point de la revue, au profil qui porte son remède. */
  /** Le remède d'un point critique (52B) : la prévisualisation du profil Standard, réduite à ces ajouts-là. */
  function ouvrirRemede(genres: readonly string[]) {
    ouvrirSecuriser("standard");
    ignores = intention(editeur.schema, "standard", []).ajouts.map((a) => a.cle).filter((cle) => !genres.includes(cle));
  }

  function ouvrirSecuriser(profil?: NiveauDeSecurite) {
    fermerCorrection();
    editeur.selection = [];
    toutCorriger = false;
    toutRanger = false;
    if (profil) niveau = profil;
    securiser = true;
  }

  const pluriel = (n: number, mot: string) => `${n} ${mot}${n > 1 ? "s" : ""}`;
</script>

<!-- svelte-ignore a11y_no_static_element_interactions -->
<div class="panneau panneau-revue" data-revue bind:this={racine} onkeydown={(ev) => (securiser ? toucheDansSecuriser(ev) : undefined)}>
  {#if securiser}
    <header>
      <h3 class="titre">Sécuriser ce schéma</h3>
      <button type="button" class="bouton petit discret" data-geste="revue" onclick={quitterSecuriser}>‹ Revue</button>
    </header>
    <div class="puces profils" role="radiogroup" aria-label="Profil de sécurité">
      {#each NIVEAUX as n (n.valeur)}
        <button type="button" class="puce profil" role="radio" aria-checked={niveau === n.valeur} aria-label={nomDuNiveau(n.valeur)} data-niveau={n.valeur} onclick={() => (niveau = n.valeur)}>
          <b>{n.nom}</b><span>{n.precision}</span>
        </button>
      {/each}
    </div>
    <p class="aide">{NIVEAUX.find((n) => n.valeur === niveau)?.resume}</p>

    <div class="defile">
    {#if lignes.length === 0}
      <p class="aide vide" data-ajouts="0">Ce schéma a déjà ce que ce profil ajouterait, ou n'a pas d'équipement réseau où l'ajouter.</p>
    {:else}
      <p class="aide" data-apercu-etat>
        Sur le plan, en pointillés verts : rien n'est écrit tant que vous n'appliquez pas.{#if apercu?.descendu}{" "}Ce qui est sous l'ajout descend d'un rang pour lui faire place.{/if}{#if apercu && apercu.deplaces.size > 0}{" "}Ce qui change de place garde un contour pointillé à son ancienne place.{/if}
      </p>
      <ol class="points ajouts" data-ajouts={cartes.length}>
        {#each lignes as ligne (ligne.ajout.cle)}
          {@const garde = ligne.etat === "garde"}
          <!-- svelte-ignore a11y_no_noninteractive_tabindex, a11y_no_noninteractive_element_interactions -->
          <li data-ajout={ligne.ajout.cle} data-etat={ligne.etat} class:ecarte={!garde} tabindex="0" onkeydown={(ev) => toucheSurLaCarte(ev, ligne)}>
            <span class="numero prevu" class:sans={!ligne.carte?.numero} aria-hidden="true">{ligne.carte?.numero ?? (garde ? "+" : "–")}</span>
            <div class="textes">
              <span class="texte">{ligne.ajout.titre}</span>
              {#if ligne.ajout.libre}
                <span class="origine" data-origine="assistant">proposé par l'assistant</span>
              {/if}
              {#if ligne.ajout.raison}
                <span class="detail">{ligne.ajout.raison}</span>
              {/if}
              {#if garde && !ligne.carte?.numero}
                <span class="detail">Sans dessin sur le plan : il s'ajoute aux VLAN du schéma.</span>
              {:else if ligne.etat === "depend"}
                <span class="detail">Il s'appuie sur un ajout que vous avez écarté.</span>
              {/if}
              {#if ligne.ajout.pourquoi}
                <details class="pourquoi">
                  <summary>Pourquoi cette recommandation ?</summary>
                  <dl>
                    <dt>Risque couvert</dt>
                    <dd>{ligne.ajout.pourquoi.risque}</dd>
                    <dt>Point de panne unique</dt>
                    <dd>{ligne.ajout.pourquoi.spof}</dd>
                    <dt>VLAN et routage</dt>
                    <dd>{ligne.ajout.pourquoi.reseau}</dd>
                  </dl>
                </details>
              {/if}
              <span class="gestes">
                <button type="button" class="bouton petit" class:actif={garde} data-geste="garder-ajout" aria-pressed={garde} disabled={ligne.etat === "depend"} onclick={() => basculer(ligne)}>
                  {#if garde}<Check size={13} aria-hidden="true" /> Gardé{:else}Garder{/if}
                </button>
                {#if ligne.carte?.ancre}
                  {@const carte = ligne.carte}
                  <button type="button" class="bouton petit" data-geste="montrer-ajout" onclick={() => montrerLAjout(carte)}>Montrer</button>
                {/if}
              </span>
            </div>
          </li>
        {/each}
      </ol>
    {/if}
    {#if candidats.nonRetenus.length > 0}
      <section class="non-retenus" data-non-retenus={candidats.nonRetenus.length} aria-label="Non retenu">
        <h4>Non retenu · {candidats.nonRetenus.length}</h4>
        <ul>
          {#each candidats.nonRetenus as refus, rang (rang)}
            <li>
              <span class="texte">{refus.titre}</span>
              <span class="detail">{refus.raison}</span>
            </li>
          {/each}
        </ul>
      </section>
    {/if}

    <div class="assistant" data-etat={assistant?.disponible ? etatAjouts.genre : "absent"}>
      {#if !assistant?.disponible}
        <p class="aide">Proposé par les règles de l'application : rien ne part de ce poste.</p>
      {:else if etatAjouts.genre === "encours"}
        <p class="aide" aria-busy="true">L'assistant lit le schéma…</p>
        <button type="button" class="bouton petit" onclick={arreter}>Arrêter</button>
      {:else if etatAjouts.genre === "panne"}
        <p class="panne" role="alert"><strong>{etatAjouts.titre}</strong> {etatAjouts.aide} Les ajouts ci-dessus viennent des règles de l'application.</p>
        <button type="button" class="bouton petit" onclick={() => void demanderAjouts()}>Réessayer</button>
      {:else if etatAjouts.genre === "fait"}
        <p class="aide">L'assistant dit quoi ajouter et à quoi le relier ; l'application vérifie, place et relie.</p>
        <button type="button" class="bouton petit discret" onclick={() => void demanderAjouts()}>Redemander</button>
      {:else}
        <p class="aide">Proposé par les règles de l'application. L'assistant peut dire quoi ajouter pour ce schéma-ci : il ne reçoit ni adresse ni place.</p>
        <button type="button" class="bouton petit" data-geste="demander-ajouts" onclick={() => void demanderAjouts()}>Demander à l'assistant</button>
      {/if}
    </div>

    {#if ajouts.length > 0}
      <div class="creer">
        <button type="button" class="lien" data-geste="copie" title="Crée un autre schéma avec ces ajouts : celui-ci reste tel quel" onclick={dupliquer}>Dupliquer vers une variante…</button>
      </div>
    {/if}
    </div>
    {#if apercu && cartes.length > 0}
      <div class="pied" data-apercu>
        <p class="detail" data-bilan>{bilan}</p>
        <div class="gestes">
          <button type="button" class="bouton petit principal" data-geste="tout-appliquer-ajouts" onclick={toutAppliquer}>Appliquer</button>
          <button type="button" class="bouton petit" data-geste="annuler-apercu" onclick={quitterSecuriser}>Annuler</button>
          <button
            type="button"
            class="bouton petit"
            class:actif={toutRanger}
            data-geste="ranger-la-page"
            aria-pressed={toutRanger}
            title="Range aussi tout le reste de la page, comme « Réorganiser » : vos places faites à la main changent"
            onclick={() => (toutRanger = !toutRanger)}>Réorganiser toute la page</button>
        </div>
      </div>
    {/if}
  {:else}
  <header>
    {#if etroit && montres.length > 0}
      <h3 class="titre">Revue · {courant + 1} sur {montres.length}</h3>
      <span class="pas">
        <button type="button" class="bouton petit" aria-label="Point précédent" disabled={courant === 0} onclick={() => allerAuPoint(courant - 1)}>‹</button>
        <button type="button" class="bouton petit" aria-label="Point suivant" disabled={courant >= montres.length - 1} onclick={() => allerAuPoint(courant + 1)}>›</button>
      </span>
    {:else}
      <h3 class="titre">Revue du schéma</h3>
    {/if}
    <button type="button" class="bouton petit discret fermer" title="Fermer la revue" onclick={onfermer}>Fermer</button>
  </header>

  <div class="puces" role="group" aria-label="Familles de points">
    <button type="button" class="puce" aria-pressed={filtre === "tout"} onclick={() => { filtre = "tout"; rang = 0; }}>Tout · {revue.points.length}</button>
    {#each FAMILLES as f (f.valeur)}
      <button type="button" class="puce" aria-pressed={filtre === f.valeur} onclick={() => { filtre = f.valeur; rang = 0; }}>{f.nom} · {nombres[f.valeur]}</button>
    {/each}
  </div>

  {#if assistant}
    <div class="assistant" data-etat={assistant.disponible ? etat.genre : "absent"}>
      {#if !assistant.disponible}
        <p class="aide">La sécurité n'est pas jugée : l'assistant n'est pas activé pour ce coffre (Paramètres, Assistant). Les points ci-dessous sont calculés par l'éditeur.</p>
      {:else if etat.genre === "encours"}
        <p class="aide" aria-busy="true">L'assistant lit le schéma…</p>
        <button type="button" class="bouton petit" onclick={arreter}>Arrêter</button>
      {:else if etat.genre === "panne"}
        <p class="panne" role="alert"><strong>{etat.titre}</strong> {etat.aide}</p>
        <button type="button" class="bouton petit" onclick={() => void demander()}>Réessayer</button>
      {:else if etat.genre === "fait"}
        <p class="aide">Sécurité et lisibilité jugées par l'assistant.</p>
        <button type="button" class="bouton petit discret" onclick={() => void demander()}>Redemander</button>
      {:else}
        <p class="aide">La sécurité se juge avec l'assistant. Part : les noms, les types, les adresses, les VLAN et les liens.</p>
        <button type="button" class="bouton petit principal" onclick={() => void demander()}>Demander à l'assistant</button>
      {/if}
    </div>
  {/if}

  <div class="tout" data-tout>
    {#if toutCorriger}
      <p class="aide">Appliquer les {corrections.size} corrections proposées, d'un seul geste ?</p>
      <span class="gestes">
        <button type="button" class="bouton petit" onclick={() => (toutCorriger = false)}>Annuler</button>
        <button type="button" class="bouton petit principal" data-geste="tout-appliquer" onclick={appliquerTout}>Appliquer</button>
      </span>
    {:else}
      <button type="button" class="bouton petit" data-geste="securiser" title="VLAN, pare-feu, DMZ, redondance : trois profils, en prévisualisation sur le plan" onclick={() => ouvrirSecuriser()}>Sécuriser ce schéma…</button>
      <button type="button" class="bouton petit" data-geste="simuler" title="Un équipement ou un câble tombe : le plan montre ce qui tombe avec lui, sans rien écrire" onclick={() => onsimuler([])}>Simuler une panne…</button>
      {#if corrections.size > 1 && !editeur.fige}
        <button type="button" class="bouton petit" data-geste="tout-corriger" title="Les corrections qui n'ajoutent rien au plan, d'un seul geste" onclick={() => { fermerCorrection(); toutCorriger = true; }}>Tout corriger ({corrections.size})…</button>
      {/if}
    {/if}
  </div>

  {#if montres.length === 0}
    <p class="aide vide">{revue.points.length === 0 ? "Rien à signaler sur ce schéma." : "Aucun point dans cette famille."}</p>
  {:else}
    <ol class="points">
      {#each visibles as { point, numero } (point.cle)}
        <li
          data-point={point.famille}
          data-cle={point.cle}
          class:vif={survol === point.cle}
          class:critique={point.critique}
          onpointerenter={() => (survol = point.cle)}
          onpointerleave={() => {
            if (survol === point.cle) survol = null;
          }}
          onfocusin={() => (survol = point.cle)}
          onfocusout={() => {
            if (survol === point.cle) survol = null;
          }}
        >
          <span class="numero" aria-hidden="true">{numero}</span>
          <div class="textes">
            <span class="famille">{point.critique ? "Critique · " : ""}{nomFamille(point.famille)}{point.source === "assistant" ? " · assistant" : ""}</span>
            <span class="texte">{point.titre}</span>
            {#if point.detail}<span class="detail">{point.detail}</span>{/if}
            {#if ouvert === point.cle && corrections.has(point.cle)}
              {@const correction = corrections.get(point.cle)}
              <div class="correction" data-correction>
                {#each correction?.lignes ?? [] as ligne (ligne.cle)}
                  <div class="ligne">
                    <span class="ou">{ligne.ou}</span>
                    <span class="valeurs">
                      <s>{ligne.avant || "aucune"}</s>
                      <span aria-hidden="true">→</span>
                      {#if ligne.choix}
                        <select aria-label="Nouvelle valeur, {ligne.ou}" value={valeurs[ligne.cle] ?? ligne.apres} onchange={(e) => (valeurs[ligne.cle] = e.currentTarget.value)}>
                          {#each ligne.choix as c (c)}<option value={c}>{c}</option>{/each}
                        </select>
                      {:else if ligne.libre}
                        <input type="text" spellcheck="false" aria-label="Nouvelle valeur, {ligne.ou}" value={valeurs[ligne.cle] ?? ligne.apres} oninput={(e) => (valeurs[ligne.cle] = e.currentTarget.value)} />
                      {:else}
                        <strong>{ligne.apres}</strong>
                      {/if}
                    </span>
                  </div>
                {/each}
                <p class="aide">{correction?.raison}</p>
                <span class="gestes fin">
                  <button type="button" class="bouton petit" onclick={fermerCorrection}>Annuler</button>
                  <button type="button" class="bouton petit principal" data-geste="appliquer" onclick={() => appliquerCorrection(point)}>Appliquer</button>
                </span>
              </div>
            {:else if ouvert === point.cle && point.ranger}
              <div class="correction" data-correction="ranger">
                <div class="facons" role="radiogroup" aria-label="Façon de ranger">
                  <label><input type="radio" name="facon" value="peu" bind:group={facon} /> Déplacer le moins possible</label>
                  <label><input type="radio" name="facon" value="niveaux" bind:group={facon} /> Tout ranger par niveaux, l'extérieur en haut</label>
                </div>
                {#if disposition}
                  <p class="bilan" data-bilan>
                    <s>{disposition.avant} passage{disposition.avant > 1 ? "s" : ""} gênant{disposition.avant > 1 ? "s" : ""}</s> <span aria-hidden="true">→</span> <strong>{disposition.apres}</strong>
                  </p>
                  <p class="aide">
                    {texteDeLaDisposition(disposition.places.size)} Les nouvelles places se voient en tirets sur le plan.
                    {#if disposition.laisses > 0}{pluriel(disposition.laisses, "croisement")} entre liens redondants {disposition.laisses > 1 ? "restent : ils se lisent bien, ils sont laissés" : "reste : il se lit bien, il est laissé"}.{/if}
                    {#if disposition.apres > 0}Il reste {disposition.apres} passage{disposition.apres > 1 ? "s" : ""} que ces places ne défont pas : un équipement verrouillé ou rangé dans une zone ne bouge pas.{/if}
                  </p>
                {:else}
                  <p class="aide" role="status">
                    {facon === "peu" ? "Échanger deux équipements de même rang n'y gagne rien sur cette page. Essayez « Tout ranger par niveaux »." : "Ranger par niveaux n'y gagnerait rien : le plan reste comme il est."}
                  </p>
                {/if}
                <span class="gestes fin">
                  <button type="button" class="bouton petit" onclick={fermerCorrection}>Annuler</button>
                  <button type="button" class="bouton petit principal" data-geste="appliquer" disabled={!disposition} onclick={ranger}>Appliquer</button>
                </span>
              </div>
            {:else}
              <span class="gestes">
                {#if !editeur.fige && corrections.has(point.cle)}
                  {@const correction = corrections.get(point.cle)}
                  <button type="button" class="bouton petit contour" data-geste="corriger-direct" title="{correction?.raison} Ctrl+Z défait." onclick={() => corrigerDUnGeste(point)}>{correction?.geste}</button>
                {/if}
                {#if !editeur.fige}
                  {#each point.remedes ?? [] as remede, k (remede.nom)}
                    <button type="button" class="bouton petit" class:contour={k === 0} data-geste="remede" title="Montre l'ajout sur le plan, en prévisualisation : rien n'est écrit avant « Appliquer »" onclick={() => ouvrirRemede(remede.genres)}>{remede.nom}</button>
                  {/each}
                {/if}
                {#if point.decouper !== undefined && !editeur.fige}
                  <button type="button" class="bouton petit contour" data-geste="decouper-point" title="Propose des pages d'après les rôles : rien n'est créé avant votre accord" onclick={() => ondecouper(point.decouper ?? "")}>Découper en pages…</button>
                {/if}
                {#if point.objets[0]}
                  <button
                    type="button"
                    class="bouton petit"
                    data-geste="montrer"
                    title={point.cadrer ? "Cadre les équipements concernés" : undefined}
                    onclick={() => (point.cadrer ? oncadrer(point.objets) : onmontrer(point.objets[0] ?? ""))}>Montrer</button
                  >
                {/if}
                {#if point.panne}
                  <button type="button" class="bouton petit" data-geste="simuler-point" title="Met ce voisin en panne sur le plan, pour voir ce qui tombe : rien n'est écrit" onclick={() => onsimuler(point.panne ? [point.panne] : [])}>Simuler la panne</button>
                {/if}
                {#if point.securiser && !editeur.fige}
                  <button type="button" class="bouton petit" data-geste="securiser-point" title="Montre les ajouts sur le plan, en prévisualisation : rien n'est écrit avant « Appliquer »" onclick={() => ouvrirSecuriser(point.securiser === "renforce" ? "renforce" : undefined)}>Sécuriser…</button>
                {/if}
                {#if !editeur.fige && corrections.has(point.cle)}
                  {#if aChoisir(corrections.get(point.cle) ?? { lignes: [], raison: "", geste: "", fait: "", appliquer: () => undefined })}
                    <button type="button" class="bouton petit" data-geste="corriger" title="Une autre valeur que celle proposée : rien n'est écrit avant « Appliquer »" onclick={() => ouvrir(point)}>Modifier…</button>
                  {/if}
                {:else if !editeur.fige && point.ranger}
                  <button type="button" class="bouton petit" data-geste="corriger" title="Propose la correction : rien n'est écrit avant « Appliquer »" onclick={() => ouvrir(point)}>Corriger</button>
                {:else if point.corriger && !editeur.fige}
                  <button type="button" class="bouton petit" data-geste="proprietes" title="La valeur ne se devine pas : ouvre ses propriétés" onclick={() => oncorriger(point.corriger ?? "")}>{saisieDe(point)}</button>
                {/if}
                {#if point.virtuelle && !editeur.fige}
                  <button type="button" class="bouton petit" data-geste="adresse-virtuelle" title="VRRP, HSRP, cluster : les deux la partagent exprès. Une relation « Haute disponibilité » le dit, et la règle se tait." onclick={() => declarerVirtuelle(point)}>C'est une adresse virtuelle</button>
                {/if}
                {#if !editeur.fige}
                  <button type="button" class="bouton petit discret" title="Ce point ne reviendra pas pour ce schéma" onclick={() => editeur.agir((s) => ignorer(s, point.cle), "Point ignoré : Ctrl+Z pour l'annuler.")}>Ignorer</button>
                {/if}
              </span>
            {/if}
          </div>
        </li>
      {/each}
      {#each corriges as f (f.cle)}
        <li class="fait" data-fait>
          <span class="numero fait" aria-hidden="true"><Check size={14} /></span>
          <div class="textes">
            <span class="famille">Corrigé</span>
            <span class="texte">{f.titre}</span>
          </div>
        </li>
      {/each}
    </ol>
  {/if}

  <footer>
    {#if assistant?.disponible}<span class="moteur">{assistant.moteur}</span>{/if}
    {#if revue.ignores > 0 && !editeur.fige}
      <button type="button" class="lien" onclick={() => editeur.agir((s) => retablir(s), "Points ignorés rétablis.")}>
        {revue.ignores} point{revue.ignores > 1 ? "s" : ""} ignoré{revue.ignores > 1 ? "s" : ""} · Rétablir
      </button>
    {/if}
  </footer>
  {/if}
</div>

<style>
  .panneau {
    display: flex;
    flex-direction: column;
    gap: 12px;
    height: 100%;
    min-height: 0;
    padding: 14px;
    overflow: hidden;
    border-left: 1px solid var(--bordure);
    background: var(--surface);
  }

  header {
    display: flex;
    align-items: center;
    gap: 8px;
  }

  .titre {
    flex: 1 1 auto;
    min-width: 0;
    margin: 0;
    font-size: 15px;
    font-weight: 700;
  }

  .pas {
    display: flex;
    gap: 4px;
  }

  .bouton.petit {
    min-height: 28px;
    padding: 2px 10px;
    font-size: 12px;
  }

  .puces {
    display: flex;
    flex: none;
    flex-wrap: wrap;
    gap: 6px;
  }

  .puce {
    min-height: 26px;
    padding: 2px 10px;
    border: 1px solid var(--bordure);
    border-radius: 999px;
    background: var(--surface);
    color: var(--texte-secondaire);
    font: inherit;
    font-size: 12px;
    cursor: pointer;
  }

  .puce[aria-pressed="true"],
  .puce[aria-checked="true"] {
    border-color: var(--principale);
    background: var(--navigation-active-fond);
    color: var(--navigation-active-texte);
    font-weight: 600;
  }

  .puce:focus-visible,
  .lien:focus-visible {
    outline: 2px solid var(--focus);
    outline-offset: 2px;
  }

  .assistant {
    display: flex;
    flex: none;
    flex-wrap: wrap;
    align-items: center;
    justify-content: space-between;
    gap: 8px;
    padding: 10px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    background: var(--surface-2);
  }

  .assistant p {
    flex: 1 1 180px;
    min-width: 0;
  }

  .aide,
  .panne {
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 12px;
    overflow-wrap: anywhere;
  }

  .panne strong {
    color: var(--texte);
  }

  .vide {
    flex: 1 1 auto;
  }

  /* La liste défile ; le pied reste en bas, toujours visible. */
  .points {
    flex: 1 1 auto;
    min-height: 0;
    margin: 0;
    padding: 0;
    overflow-y: auto;
    list-style: none;
  }

  .points li {
    display: grid;
    grid-template-columns: auto minmax(0, 1fr);
    gap: 10px;
    padding: 10px 0;
    border-bottom: 1px solid var(--bordure);
  }

  .numero {
    display: grid;
    width: 22px;
    height: 22px;
    border-radius: 50%;
    background: var(--avertissement);
    color: var(--surface);
    font-size: 12px;
    font-weight: 700;
    place-items: center;
  }

  /* La carte dont le halo est sur le plan (52A). */
  .points li.vif {
    background: var(--surface-2);
    box-shadow: -8px 0 0 var(--surface-2), 8px 0 0 var(--surface-2);
  }

  /* Un point corrigé : replié, jusqu'à ce qu'un Ctrl+Z le ramène. */
  .points li.fait {
    opacity: 0.6;
  }

  .numero.fait {
    background: var(--succes);
  }

  /* Un point critique (52B) : son numéro dans la couleur d'alerte, comme sa pastille sur le plan. */
  .points li.critique .numero {
    background: var(--retard);
  }

  .points li.critique .famille {
    color: var(--retard);
    font-weight: 700;
  }

  /* Les numéros de la prévisualisation, de la couleur du calque sur le plan. */
  .numero.prevu {
    background: var(--succes);
    color: var(--surface);
  }

  .numero.prevu.sans {
    border: 1px solid var(--bordure);
    background: var(--surface-2);
    color: var(--texte-secondaire);
  }

  .profils {
    flex-wrap: nowrap;
  }

  /* « Sécuriser » : les profils et « Tout appliquer » restent en vue, le reste défile d'un bloc. */
  .defile {
    display: flex;
    flex: 1 1 auto;
    flex-direction: column;
    gap: 12px;
    min-height: 0;
    overflow-y: auto;
  }

  .defile .points {
    flex: none;
    overflow: visible;
  }

  .puce.profil {
    display: grid;
    flex: 1 1 0;
    gap: 1px;
    min-width: 0;
    padding: 5px 6px;
    border-radius: var(--rayon);
    line-height: 1.2;
    text-align: center;
  }

  .puce.profil span {
    font-size: 11px;
    font-weight: 400;
  }

  .pourquoi summary {
    color: var(--lien);
    font-size: 12px;
    cursor: pointer;
  }

  .pourquoi summary:focus-visible {
    outline: 2px solid var(--focus);
    outline-offset: 2px;
  }

  .pourquoi dl {
    display: grid;
    gap: 2px;
    margin: 6px 0 0;
    padding: 8px;
    border-radius: var(--rayon);
    background: var(--surface-2);
    font-size: 12px;
  }

  .pourquoi dt {
    font-weight: 600;
  }

  .pourquoi dd {
    margin: 0 0 4px;
    color: var(--texte-secondaire);
  }

  /* Une carte écartée, ou sans appui : elle reste lisible, en retrait, pour pouvoir la reprendre. */
  .ajouts li.ecarte .texte,
  .ajouts li.ecarte .detail {
    color: var(--texte-secondaire);
  }

  .ajouts li.ecarte .numero.prevu {
    border: 1px solid var(--bordure);
    background: none;
    color: var(--texte-secondaire);
  }

  .ajouts li:focus-visible {
    outline: 2px solid var(--focus);
    outline-offset: 2px;
    border-radius: var(--rayon);
  }

  .origine {
    justify-self: start;
    padding: 0 7px;
    border: 1px solid var(--bordure);
    border-radius: 9px;
    color: var(--texte-secondaire);
    font-size: 11px;
  }

  /* La correction d'un point (56A) : une bordure fine à la couleur principale. Le seul bouton plein du tiroir est
     celui qui attend un accord (« Demander à l'assistant », puis « Appliquer »). */
  .gestes .bouton.contour {
    border-color: var(--principale);
    box-shadow: inset 0 0 0 0.5px var(--principale);
    font-weight: 600;
  }

  .gestes .bouton.actif {
    border-color: var(--succes);
    color: var(--succes);
  }

  .gestes .bouton :global(svg) {
    vertical-align: -2px;
  }

  .non-retenus {
    display: grid;
    flex: none;
    gap: 6px;
  }

  .non-retenus h4 {
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 11px;
    font-weight: 700;
    letter-spacing: 0.04em;
    text-transform: uppercase;
  }

  .non-retenus ul {
    display: grid;
    gap: 8px;
    margin: 0;
    padding: 0;
    list-style: none;
  }

  .non-retenus li {
    display: grid;
    gap: 2px;
    padding-left: 10px;
    border-left: 2px solid var(--bordure);
  }

  .non-retenus .texte {
    color: var(--texte-secondaire);
  }

  /* Le pied : ce qu'« Appliquer » fera, toujours en vue sous ce qui défile. */
  .pied {
    display: grid;
    flex: none;
    gap: 6px;
    padding-top: 10px;
    border-top: 1px solid var(--bordure);
  }

  .pied .gestes {
    margin: 0;
  }

  .creer .lien {
    justify-self: start;
    cursor: pointer;
    font-size: 12px;
    text-align: left;
    text-decoration: underline;
  }

  .creer {
    display: grid;
    flex: none;
    gap: 8px;
  }

  .textes {
    display: grid;
    gap: 3px;
    min-width: 0;
  }

  .famille {
    color: var(--texte-secondaire);
    font-size: 11px;
    font-weight: 600;
  }

  .texte {
    font-size: 13px;
    font-weight: 600;
    overflow-wrap: anywhere;
  }

  .detail {
    color: var(--texte-secondaire);
    font-size: 12px;
    overflow-wrap: anywhere;
  }

  .gestes {
    display: flex;
    flex-wrap: wrap;
    gap: 6px;
    margin-top: 4px;
  }

  .gestes.fin {
    justify-content: flex-end;
  }

  .tout {
    display: flex;
    flex: none;
    flex-wrap: wrap;
    align-items: center;
    gap: 8px;
  }

  .tout .gestes {
    margin: 0;
  }

  .correction {
    display: grid;
    gap: 8px;
    margin-top: 6px;
    padding: 10px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    background: var(--surface-2);
  }

  .ligne {
    display: grid;
    gap: 2px;
    min-width: 0;
  }

  .ou {
    color: var(--texte-secondaire);
    font-size: 11px;
    font-weight: 600;
    overflow-wrap: anywhere;
  }

  .valeurs {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 6px;
    min-width: 0;
    font-size: 13px;
  }

  .valeurs s,
  .bilan s {
    color: var(--texte-secondaire);
  }

  .valeurs select,
  .valeurs input {
    flex: 1 1 110px;
    min-width: 0;
    min-height: 28px;
    padding: 2px 6px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    background: var(--surface);
    color: var(--texte);
    font: inherit;
    font-size: 13px;
  }

  .valeurs select:focus-visible,
  .valeurs input:focus-visible {
    outline: 2px solid var(--focus);
    outline-offset: 1px;
  }

  .facons {
    display: grid;
    gap: 4px;
    font-size: 12px;
  }

  .facons label {
    display: flex;
    align-items: center;
    gap: 6px;
  }

  .bilan {
    margin: 0;
    font-size: 14px;
  }

  footer {
    display: flex;
    flex: none;
    flex-wrap: wrap;
    align-items: center;
    justify-content: space-between;
    gap: 4px 10px;
    min-height: 18px;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .lien {
    padding: 0;
    border: none;
    background: none;
    color: var(--lien);
    font: inherit;
    cursor: pointer;
  }

  .lien:hover {
    text-decoration: underline;
  }

  /* Fenêtre étroite : un tiroir. Le point montré vient d'abord, le reste défile dessous. */
  @media (max-width: 620px) {
    .panneau {
      overflow-y: auto;
    }

    .points,
    .vide {
      flex: none;
      order: 1;
      overflow: visible;
    }

    .puces {
      order: 2;
    }

    .assistant {
      order: 3;
    }

    .tout,
    .creer {
      order: 4;
    }

    footer {
      order: 5;
    }

    /* « Sécuriser » en tiroir : dans l'ordre où on le lit ; le pied reste collé au bas de la feuille. */
    .puces.profils {
      order: 0;
    }

    .pied {
      position: sticky;
      bottom: -14px;
      order: 6;
      margin-bottom: -14px;
      padding-bottom: 14px;
      background: var(--surface);
    }

    .defile {
      flex: none;
      overflow: visible;
    }

    .defile .assistant,
    .defile .creer,
    .defile .points,
    .defile .vide {
      order: 0;
    }
  }
</style>
