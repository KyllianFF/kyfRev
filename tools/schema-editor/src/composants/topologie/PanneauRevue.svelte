<script lang="ts">
  import { onDestroy, onMount } from "svelte";
  import { api, messageErreur } from "../../lib/api";
  import type { EditeurSchema } from "../../lib/topologie/etat.svelte";
  import {
    appliquerDisposition,
    type ConstatAssistant,
    type Disposition,
    decrireSchema,
    FAMILLES,
    type Famille,
    ignorer,
    numerosDuPlan,
    parFamille,
    proposerDisposition,
    retablir,
    revueDe,
    texteDeLaDisposition,
  } from "../../lib/topologie/revue";

  // Le volet « Revue du schéma » (rangée 47C) : des points de vigilance numérotés comme sur le plan. La cohérence et les
  // croisements sont calculés par l'éditeur ; la sécurité vient de l'assistant, à la demande. Rien n'est modifié tout seul.
  let {
    editeur,
    onmontrer,
    oncorriger,
    onnumeros,
    onfermer,
  }: {
    editeur: EditeurSchema;
    /** Montre un objet sur le plan. */
    onmontrer: (objet: string) => void;
    /** Ouvre les propriétés d'un objet, pour le corriger à la main. */
    oncorriger: (objet: string) => void;
    /** Les numéros à poser sur le plan. */
    onnumeros: (numeros: { objet: string; numero: number; titre: string }[]) => void;
    onfermer: () => void;
  } = $props();

  type Etat = { genre: "repos" } | { genre: "encours" } | { genre: "fait" } | { genre: "panne"; titre: string; aide: string };

  let assistant = $state<{ disponible: boolean; moteur: string } | null>(null);
  let etat = $state<Etat>({ genre: "repos" });
  let constats = $state<ConstatAssistant[]>([]);
  let filtre = $state<Famille | "tout">("tout");
  let disposition = $state<Disposition | null>(null);
  let dejaRange = $state(false);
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

  $effect(() => onnumeros(numerosDuPlan(revue.points)));

  // Le schéma change sous la proposition : elle ne vaut plus.
  $effect(() => {
    void editeur.schema.equipements.length;
    void editeur.pageMontree;
    disposition = null;
    dejaRange = false;
  });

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

  function proposer() {
    disposition = proposerDisposition(editeur.schema, editeur.pageMontree);
    dejaRange = disposition === null;
  }

  function appliquer() {
    if (!disposition) return;
    const places = disposition.places;
    editeur.agir((s) => void appliquerDisposition(s, places), `${texteDeLaDisposition(places.size)} Ctrl+Z pour revenir.`);
    disposition = null;
  }

  /** Le cadre de l'aperçu : toutes les places, avec une marge. */
  const cadre = $derived.by(() => {
    const points = disposition?.apercu.points ?? [];
    if (points.length === 0) return "0 0 100 100";
    const [x0, x1] = [Math.min(...points.map((p) => p.x)), Math.max(...points.map((p) => p.x))];
    const [y0, y1] = [Math.min(...points.map((p) => p.y)), Math.max(...points.map((p) => p.y))];
    const marge = 40;
    return `${x0 - marge} ${y0 - marge} ${x1 - x0 + 2 * marge} ${y1 - y0 + 2 * marge}`;
  });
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
            <span class="gestes">
              {#if point.objets[0]}
                <button type="button" class="bouton petit" onclick={() => onmontrer(point.objets[0] ?? "")}>Montrer</button>
              {/if}
              {#if point.corriger && !editeur.fige}
                <button type="button" class="bouton petit" title="Ouvre ses propriétés : rien n'est modifié tout seul" onclick={() => oncorriger(point.corriger ?? "")}>Corriger…</button>
              {/if}
              {#if !editeur.fige}
                <button type="button" class="bouton petit discret" title="Ce point ne reviendra pas pour ce schéma" onclick={() => editeur.agir((s) => ignorer(s, point.cle), "Point ignoré : Ctrl+Z pour l'annuler.")}>Ignorer</button>
              {/if}
            </span>
          </div>
        </li>
      {/each}
    </ol>
  {/if}

  {#if !editeur.fige}
    <div class="disposition">
      {#if disposition}
        <svg class="apercu" viewBox={cadre} role="img" aria-label="Aperçu du plan rangé">
          {#each disposition.apercu.traits as [a, b], k (k)}
            <line x1={a.x} y1={a.y} x2={b.x} y2={b.y} />
          {/each}
          {#each disposition.apercu.points as p (p.id)}
            <circle cx={p.x} cy={p.y} r="12" class:bouge={p.bouge} />
          {/each}
        </svg>
        <p class="aide">{texteDeLaDisposition(disposition.places.size)}</p>
        <span class="gestes fin">
          <button type="button" class="bouton petit" onclick={() => (disposition = null)}>Revenir</button>
          <button type="button" class="bouton petit principal" onclick={appliquer}>Appliquer</button>
        </span>
      {:else}
        <button type="button" class="bouton petit" onclick={proposer}>Proposer une disposition</button>
        {#if dejaRange}<span class="aide" role="status">Rien à ranger sur cette page.</span>{/if}
      {/if}
    </div>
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

  /* La liste défile ; la disposition et le pied restent en bas, toujours visibles. */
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

  .disposition {
    display: flex;
    flex: none;
    flex-wrap: wrap;
    align-items: center;
    gap: 8px;
  }

  .disposition .gestes {
    flex: 1 1 100%;
    margin: 0;
  }

  .apercu {
    flex: 1 1 100%;
    width: 100%;
    height: 92px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    background: var(--fond);
  }

  .apercu line {
    stroke: var(--texte-secondaire);
    stroke-width: 2;
    vector-effect: non-scaling-stroke;
  }

  .apercu circle {
    fill: var(--texte-secondaire);
  }

  .apercu circle.bouge {
    fill: var(--principale);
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

    .disposition {
      order: 4;
    }

    footer {
      order: 5;
    }

    .apercu {
      height: 80px;
    }
  }
</style>
