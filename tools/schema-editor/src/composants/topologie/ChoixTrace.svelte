<script lang="ts">
  import { FORMES_LIEN, type FormeLien } from "../../lib/topologie/modele";

  // Le tracé d'un câble ou d'une relation (37C) : celui du schéma, droit, à angle ou courbe. La poignée du milieu d'une
  // courbe règle sa courbure ; au clavier, Alt+flèches.
  let {
    valeur,
    effectif,
    relation = false,
    onchoisir,
  }: {
    /** Le tracé propre à l'objet ; absent, celui du schéma. */
    valeur: FormeLien | undefined;
    /** Le tracé qu'il suit vraiment (le sien, ou celui du schéma). */
    effectif: FormeLien;
    relation?: boolean;
    onchoisir: (forme: FormeLien | undefined) => void;
  } = $props();

  const id = $props.id();
</script>

<div class="trace">
  <span class="etiquette-champ" id="trace-{id}">Tracé</span>
  <div class="segments" role="group" aria-labelledby="trace-{id}">
    <button type="button" aria-pressed={valeur === undefined} data-trace="" title={relation ? "Courbe si les câbles du schéma le sont, droit sinon" : "Celui choisi pour tout le schéma, dans « Câbles »"} onclick={() => onchoisir(undefined)}>Du schéma</button>
    {#each FORMES_LIEN as f (f.valeur)}
      <button type="button" aria-pressed={valeur === f.valeur} data-trace={f.valeur} onclick={() => onchoisir(f.valeur)}>{f.nom}</button>
    {/each}
  </div>
  {#if effectif === "courbe"}
    <p class="aide">La poignée du milieu règle la courbure (<kbd>Alt+flèches</kbd> au clavier).{relation ? "" : " Les relations aussi."}</p>
  {/if}
</div>

<style>
  .trace {
    display: grid;
    gap: 6px;
    margin: 0 0 12px;
  }

  .etiquette-champ {
    color: var(--texte-secondaire);
    font-size: 12px;
    font-weight: 600;
  }

  .segments {
    display: grid;
    grid-template-columns: repeat(4, minmax(0, 1fr));
    gap: 2px;
    padding: 2px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    background: var(--surface-2);
  }

  .segments button {
    min-width: 0;
    min-height: 30px;
    padding: 0 4px;
    border: 1px solid transparent;
    border-radius: 6px;
    background: transparent;
    color: var(--texte);
    font-size: 12px;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }

  .segments button:hover {
    background: var(--surface);
  }

  .segments button[aria-pressed="true"] {
    border-color: var(--principale);
    background: var(--navigation-active-fond);
    color: var(--navigation-active-texte);
    font-weight: 600;
  }

  .segments button:focus-visible {
    outline: 2px solid var(--focus);
    outline-offset: 1px;
  }

  .aide {
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  kbd {
    padding: 0 4px;
    border: 1px solid var(--bordure);
    border-radius: 4px;
    font-family: var(--police-code);
    font-size: 11px;
  }
</style>
