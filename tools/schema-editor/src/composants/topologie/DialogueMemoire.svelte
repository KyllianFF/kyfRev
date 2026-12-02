<script lang="ts">
  import { onMount, untrack } from "svelte";
  import { A_REFAIRE_PAR_DEFAUT, type ARefaire, type Depart, type ReglagesMemoire, reglagesValides } from "../../lib/topologie/memoire";
  import type { Schema } from "../../lib/topologie/modele";
  import { pagesDe } from "../../lib/topologie/pages";

  // « Refaire ce schéma de mémoire… » (34C) : d'où l'on part, et ce qu'il faut refaire. Rien n'est écrit : on travaille sur
  // une copie en mémoire, que « Comparer » pose ensuite contre le modèle.
  let {
    schema,
    onvalider,
    onfermer,
  }: {
    schema: Schema;
    onvalider: (reglages: ReglagesMemoire) => void;
    onfermer: () => void;
  } = $props();

  let dialogue: HTMLDialogElement;
  const pages = $derived(pagesDe(schema));
  let page = $state(untrack(() => pagesDe(schema)[0]?.id ?? ""));
  let depart = $state<Depart>("equipements");
  let aRefaire = $state<ARefaire>({ ...A_REFAIRE_PAR_DEFAUT });
  let valide = false;
  const possible = $derived(reglagesValides({ depart, aRefaire }));

  const DEPARTS: { valeur: Depart; nom: string; aide: string }[] = [
    { valeur: "equipements", nom: "Les équipements à leur place", aide: "Sans câbles, sans adresses ni VLAN." },
    { valeur: "plateau", nom: "Le plateau seul", aide: "Vous posez aussi les équipements ; ils sont reconnus par leur nom." },
  ];
  const CASES: { cle: keyof ARefaire; nom: string }[] = [
    { cle: "cables", nom: "Câbles et ports" },
    { cle: "vlan", nom: "VLAN" },
    { cle: "adresses", nom: "Adresses" },
  ];

  onMount(() => dialogue.showModal());

  function valider(evenement: SubmitEvent) {
    evenement.preventDefault();
    if (!possible) return;
    valide = true;
    dialogue.close();
  }
</script>

<dialog
  bind:this={dialogue}
  class="dialogue-memoire"
  aria-labelledby="titre-memoire"
  aria-describedby="note-memoire"
  onclose={() => {
    if (valide) onvalider({ page, depart, aRefaire: { ...aRefaire } });
    onfermer();
  }}
>
  <form onsubmit={valider}>
    <h2 id="titre-memoire">Reconstruire « {schema.titre} » de mémoire</h2>
    {#if pages.length > 1}
      <label class="page">
        <span>Page</span>
        <select class="champ" bind:value={page}>
          {#each pages as p (p.id)}<option value={p.id}>{p.nom}</option>{/each}
        </select>
      </label>
    {/if}
    <fieldset class="departs">
      <legend>Au départ</legend>
      {#each DEPARTS as d (d.valeur)}
        <label class="depart" class:pris={depart === d.valeur}>
          <input type="radio" name="depart-memoire" value={d.valeur} checked={depart === d.valeur} onchange={() => (depart = d.valeur)} />
          <span class="textes">
            <span class="nom">{d.nom}</span>
            <span class="aide">{d.aide}</span>
          </span>
        </label>
      {/each}
    </fieldset>
    <fieldset class="cases">
      <legend class="visuellement-cache">À refaire</legend>
      {#each CASES as c (c.cle)}
        <label class="case">
          <input type="checkbox" bind:checked={aRefaire[c.cle]} />
          {c.nom}
        </label>
      {/each}
    </fieldset>
    {#if !possible}
      <p class="alerte" role="status">Cochez au moins ce qu'il faut refaire.</p>
    {/if}
    <p id="note-memoire" class="note">Une copie temporaire : l'original ne change pas, et votre travail n'est jamais enregistré.</p>
    <div class="actions">
      <button type="button" class="bouton" onclick={() => dialogue.close()}>Annuler</button>
      <!-- svelte-ignore a11y_autofocus -->
      <button type="submit" class="bouton principal" disabled={!possible} autofocus>Commencer</button>
    </div>
  </form>
</dialog>

<style>
  dialog {
    width: min(460px, calc(100vw - 32px));
    max-height: calc(100vh - 32px);
    padding: 20px 24px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon-carte);
    background: var(--surface);
    color: var(--texte);
    box-shadow: 0 16px 48px rgb(0 0 0 / 0.2);
    overflow: auto;
  }

  dialog::backdrop {
    background: var(--voile);
  }

  h2 {
    margin: 0 0 14px;
    font-size: 18px;
    overflow-wrap: anywhere;
  }

  .page {
    display: flex;
    align-items: center;
    gap: 8px;
    margin-bottom: 12px;
    font-size: 13px;
  }

  .page .champ {
    min-width: 0;
    max-width: 240px;
    height: 32px;
  }

  fieldset {
    min-width: 0;
    margin: 0;
    padding: 0;
    border: none;
  }

  .departs {
    display: grid;
    gap: 8px;
  }

  .departs legend {
    margin-bottom: 8px;
    color: var(--texte-secondaire);
    font-size: 11px;
    font-weight: 700;
    letter-spacing: 0.02em;
    text-transform: uppercase;
  }

  .depart {
    display: grid;
    grid-template-columns: auto minmax(0, 1fr);
    align-items: start;
    gap: 10px;
    padding: 10px 12px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    cursor: pointer;
  }

  .depart.pris {
    border-color: var(--principale);
    background: var(--navigation-active-fond);
  }

  .depart:has(input:focus-visible) {
    outline: 2px solid var(--focus);
    outline-offset: 1px;
  }

  .depart input {
    width: 16px;
    height: 16px;
    margin: 2px 0 0;
    accent-color: var(--principale);
  }

  .textes {
    display: grid;
    gap: 2px;
    min-width: 0;
  }

  .nom {
    font-size: 14px;
    font-weight: 600;
  }

  .aide {
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .cases {
    display: flex;
    flex-wrap: wrap;
    gap: 6px 18px;
    margin-top: 14px;
  }

  .case {
    display: flex;
    align-items: center;
    gap: 8px;
    min-height: 28px;
    font-size: 13px;
  }

  .case input {
    width: 16px;
    height: 16px;
    margin: 0;
    accent-color: var(--principale);
  }

  .alerte {
    margin: 8px 0 0;
    color: var(--retard);
    font-size: 13px;
  }

  .note {
    margin: 14px 0 0;
    padding: 8px 12px;
    border-radius: var(--rayon);
    background: var(--avertissement-fond);
    color: var(--texte);
    font-size: 12px;
  }

  .actions {
    display: flex;
    flex-wrap: wrap;
    justify-content: flex-end;
    gap: 8px;
    margin-top: 16px;
  }
</style>
