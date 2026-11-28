<script lang="ts">
  import { onMount, untrack } from "svelte";
  import type { Schema } from "../../lib/topologie/modele";
  import { pagesDe } from "../../lib/topologie/pages";
  import { type GenrePanne, NOMBRE_PAR_DEFAUT, type NombreDePannes, PANNES, type ReglagesExercice } from "../../lib/topologie/pannes";

  // « S'entraîner au dépannage » (34B) : la page où poser les fautes, leur nombre, celles qui peuvent tomber. Rien n'est
  // écrit : l'exercice travaille sur une copie en mémoire.
  let {
    schema,
    onvalider,
    onfermer,
  }: {
    schema: Schema;
    onvalider: (reglages: ReglagesExercice) => void;
    onfermer: () => void;
  } = $props();

  let dialogue: HTMLDialogElement;
  const pages = $derived(pagesDe(schema));
  let page = $state(untrack(() => pagesDe(schema)[0]?.id ?? ""));
  let nombre = $state<NombreDePannes>(NOMBRE_PAR_DEFAUT);
  let genres = $state<GenrePanne[]>(PANNES.map((p) => p.valeur));
  let valide = false;

  const NOMBRES: { valeur: NombreDePannes; nom: string }[] = [
    { valeur: 1, nom: "1" },
    { valeur: 2, nom: "2" },
    { valeur: 3, nom: "3" },
    { valeur: "hasard", nom: "Au hasard" },
  ];

  onMount(() => dialogue.showModal());

  function basculer(genre: GenrePanne, coche: boolean) {
    genres = coche ? PANNES.map((p) => p.valeur).filter((g) => g === genre || genres.includes(g)) : genres.filter((g) => g !== genre);
  }

  function valider(evenement: SubmitEvent) {
    evenement.preventDefault();
    if (genres.length === 0) return;
    valide = true;
    dialogue.close();
  }
</script>

<dialog
  bind:this={dialogue}
  class="dialogue-panne"
  aria-labelledby="titre-panne"
  aria-describedby="note-panne"
  onclose={() => {
    if (valide) onvalider({ page, nombre, genres: [...genres] });
    onfermer();
  }}
>
  <form onsubmit={valider}>
    <h2 id="titre-panne">S'entraîner au dépannage</h2>
    <div class="ligne">
      {#if pages.length > 1}
        <label class="page">
          <span>Page</span>
          <select class="champ" bind:value={page}>
            {#each pages as p (p.id)}<option value={p.id}>{p.nom}</option>{/each}
          </select>
        </label>
      {/if}
      <fieldset class="nombre">
        <legend>Fautes</legend>
        <div class="segments">
          {#each NOMBRES as n (n.valeur)}
            <label class:pris={nombre === n.valeur}>
              <input type="radio" name="nombre-fautes" value={n.valeur} checked={nombre === n.valeur} onchange={() => (nombre = n.valeur)} />
              {n.nom}
            </label>
          {/each}
        </div>
      </fieldset>
    </div>
    <fieldset class="possibles">
      <legend>Fautes possibles</legend>
      {#each PANNES as p (p.valeur)}
        <label class="case">
          <input type="checkbox" checked={genres.includes(p.valeur)} onchange={(e) => basculer(p.valeur, e.currentTarget.checked)} />
          {p.nom}
        </label>
      {/each}
    </fieldset>
    {#if genres.length === 0}
      <p class="alerte" role="status">Cochez au moins une faute.</p>
    {/if}
    <p id="note-panne" class="note">Une copie temporaire : l'original ne change pas, et rien n'est écrit sur le disque.</p>
    <div class="actions">
      <button type="button" class="bouton" onclick={() => dialogue.close()}>Annuler</button>
      <!-- svelte-ignore a11y_autofocus -->
      <button type="submit" class="bouton principal" disabled={genres.length === 0} autofocus>Commencer</button>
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
  }

  .ligne {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 10px 18px;
  }

  .page {
    display: flex;
    align-items: center;
    gap: 8px;
    min-width: 0;
    font-size: 13px;
  }

  .page .champ {
    min-width: 0;
    max-width: 220px;
    height: 32px;
  }

  fieldset {
    min-width: 0;
    margin: 0;
    padding: 0;
    border: none;
  }

  .nombre {
    display: flex;
    align-items: center;
    gap: 8px;
  }

  .nombre legend {
    float: left;
    margin-right: 8px;
    font-size: 13px;
  }

  .segments {
    display: inline-flex;
    padding: 2px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
  }

  .segments label {
    display: inline-flex;
    align-items: center;
    min-width: 30px;
    min-height: 28px;
    justify-content: center;
    padding: 0 10px;
    border-radius: 6px;
    font-size: 13px;
    cursor: pointer;
  }

  .segments label.pris {
    background: var(--surface-2);
    font-weight: 600;
  }

  .segments label:has(input:focus-visible) {
    outline: 2px solid var(--focus);
  }

  .segments input {
    position: absolute;
    opacity: 0;
    pointer-events: none;
  }

  .possibles {
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 8px 16px;
    margin-top: 16px;
  }

  .possibles legend {
    margin-bottom: 8px;
    color: var(--texte-secondaire);
    font-size: 11px;
    font-weight: 700;
    letter-spacing: 0.02em;
    text-transform: uppercase;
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

  @media (max-width: 420px) {
    .possibles {
      grid-template-columns: minmax(0, 1fr);
    }
  }
</style>
