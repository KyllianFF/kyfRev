<script lang="ts">
  import { onDestroy, onMount } from "svelte";
  import { api, messageErreur } from "../../lib/api";
  import { correctionDe } from "../../lib/topologie/corrections";
  import type { EditeurSchema } from "../../lib/topologie/etat.svelte";
  import type { Point } from "../../lib/topologie/modele";
  import {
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
  let {
    editeur,
    onmontrer,
    oncorriger,
    onnumeros,
    onapercu,
    onfermer,
  }: {
    editeur: EditeurSchema;
    /** Montre un objet sur le plan. */
    onmontrer: (objet: string) => void;
    /** Ouvre les propriétés d'un objet, pour le corriger à la main. */
    oncorriger: (objet: string) => void;
    /** Les numéros à poser sur le plan. */
    onnumeros: (numeros: { objet: string; numero: number; titre: string }[]) => void;
    /** Les places proposées, à montrer en tirets sur le plan ; rien : plus d'aperçu. */
    onapercu: (places: ReadonlyMap<string, Point> | null) => void;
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
  let etroit = $state(false);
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
      const c = p.genre ? correctionDe(editeur.schema, p.genre, p.objets) : null;
      return c ? [[p.cle, c] as const] : [];
    })),
  );
  const pointOuvert = $derived(revue.points.find((p) => p.cle === ouvert) ?? null);
  /** La disposition proposée, tant que le point des croisements est ouvert. */
  const disposition = $derived(pointOuvert?.ranger && !editeur.fige ? proposerDisposition(editeur.schema, editeur.pageMontree, facon) : null);

  $effect(() => onnumeros(numerosDuPlan(revue.points)));
  $effect(() => onapercu(disposition?.places ?? null));

  function ouvrir(point: PointDeRevue) {
    toutCorriger = false;
    valeurs = {};
    facon = "peu";
    ouvert = point.cle;
    if (point.objets[0]) onmontrer(point.objets[0]);
  }

  function fermerCorrection() {
    ouvert = null;
    valeurs = {};
  }

  function appliquerCorrection(point: PointDeRevue) {
    const choisies = { ...valeurs };
    editeur.agir((s) => correctionDe(s, point.genre, point.objets)?.appliquer(s, choisies), "Corrigé. Ctrl+Z pour revenir.");
    fermerCorrection();
  }

  function appliquerTout() {
    const points = revue.points.filter((p) => corrections.has(p.cle));
    // Chaque correction se recalcule sur le schéma déjà corrigé : deux points peuvent toucher la même interface.
    editeur.agir(
      (s) => {
        for (const p of points) correctionDe(s, p.genre, p.objets)?.appliquer(s);
      },
      `${points.length} point${points.length > 1 ? "s" : ""} corrigé${points.length > 1 ? "s" : ""}. Ctrl+Z pour revenir.`,
    );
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
    onapercu(null);
    if (etat.genre === "encours") void api.arreterRevueSchema().catch(() => undefined);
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
  }

  const pluriel = (n: number, mot: string) => `${n} ${mot}${n > 1 ? "s" : ""}`;
</script>

<div class="panneau panneau-revue" data-revue>
  <header>
    {#if etroit && montres.length > 0}
      <h3 class="titre">Revue · {courant + 1} sur {montres.length}</h3>
      <span class="pas">
        <button type="button" class="bouton petit" aria-label="Point précédent" disabled={courant === 0} onclick={() => (rang = courant - 1)}>‹</button>
        <button type="button" class="bouton petit" aria-label="Point suivant" disabled={courant >= montres.length - 1} onclick={() => (rang = courant + 1)}>›</button>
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

  {#if corrections.size > 1 && !editeur.fige}
    <div class="tout" data-tout>
      {#if toutCorriger}
        <p class="aide">Appliquer les {corrections.size} corrections proposées, d'un seul geste ?</p>
        <span class="gestes">
          <button type="button" class="bouton petit" onclick={() => (toutCorriger = false)}>Annuler</button>
          <button type="button" class="bouton petit principal" data-geste="tout-appliquer" onclick={appliquerTout}>Appliquer</button>
        </span>
      {:else}
        <p class="aide">{corrections.size} points se corrigent d'eux-mêmes.</p>
        <button type="button" class="bouton petit" data-geste="tout-corriger" onclick={() => { fermerCorrection(); toutCorriger = true; }}>Tout corriger…</button>
      {/if}
    </div>
  {/if}

  {#if montres.length === 0}
    <p class="aide vide">{revue.points.length === 0 ? "Rien à signaler sur ce schéma." : "Aucun point dans cette famille."}</p>
  {:else}
    <ol class="points">
      {#each visibles as { point, numero } (point.cle)}
        <li data-point={point.famille}>
          <span class="numero" aria-hidden="true">{numero}</span>
          <div class="textes">
            <span class="famille">{nomFamille(point.famille)}{point.source === "assistant" ? " · assistant" : ""}</span>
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
                  <label><input type="radio" name="facon" value="niveaux" bind:group={facon} /> Tout ranger par niveaux</label>
                </div>
                {#if disposition}
                  <p class="bilan" data-bilan>
                    <s>{pluriel(disposition.avant, "croisement")}</s> <span aria-hidden="true">→</span> <strong>{disposition.apres}</strong>
                  </p>
                  <p class="aide">
                    {texteDeLaDisposition(disposition.places.size)} Les nouvelles places se voient en tirets sur le plan.
                    {#if disposition.apres > 0}Il en reste {disposition.apres} que ces places ne défont pas : des câbles se croisent forcément, ou un équipement verrouillé ou rangé dans une zone ne bouge pas.{/if}
                  </p>
                {:else}
                  <p class="aide" role="status">
                    {facon === "peu" ? "Échanger des places ne défait aucun croisement sur cette page. Essayez « Tout ranger par niveaux »." : "Rien à ranger sur cette page."}
                  </p>
                {/if}
                <span class="gestes fin">
                  <button type="button" class="bouton petit" onclick={fermerCorrection}>Annuler</button>
                  <button type="button" class="bouton petit principal" data-geste="appliquer" disabled={!disposition} onclick={ranger}>Appliquer</button>
                </span>
              </div>
            {:else}
              <span class="gestes">
                {#if point.objets[0]}
                  <button type="button" class="bouton petit" onclick={() => onmontrer(point.objets[0] ?? "")}>Montrer</button>
                {/if}
                {#if !editeur.fige && (corrections.has(point.cle) || point.ranger)}
                  <button type="button" class="bouton petit" data-geste="corriger" title="Propose la correction : rien n'est écrit avant « Appliquer »" onclick={() => ouvrir(point)}>Corriger</button>
                {:else if point.corriger && !editeur.fige}
                  <button type="button" class="bouton petit" data-geste="proprietes" title="La valeur ne se devine pas : ouvre ses propriétés" onclick={() => oncorriger(point.corriger ?? "")}>Corriger…</button>
                {/if}
                {#if !editeur.fige}
                  <button type="button" class="bouton petit discret" title="Ce point ne reviendra pas pour ce schéma" onclick={() => editeur.agir((s) => ignorer(s, point.cle), "Point ignoré : Ctrl+Z pour l'annuler.")}>Ignorer</button>
                {/if}
              </span>
            {/if}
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

  .puce[aria-pressed="true"] {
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
    justify-content: space-between;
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

    .tout {
      order: 4;
    }

    footer {
      order: 5;
    }
  }
</style>
