<script lang="ts">
  import { ETABLI_PAR_MAX, type Feuille } from "../../lib/topologie/sorties";

  // Ce qu'une feuille sortie porte en plus du plan (52E) : le cartouche et la légende, deux cases ; et « Établi par », vide
  // tant qu'on ne l'a pas saisi. La même rangée sert à « Exporter… » et à « Imprimer… ».
  // « Fond clair » (53B) ne se propose que pour une image : une feuille imprimée est toujours claire.
  let { feuille = $bindable(), groupe, couleurs = false }: { feuille: Feuille; groupe: string; couleurs?: boolean } = $props();
</script>

<fieldset class="feuille" data-feuille>
  <legend>Sur la feuille</legend>
  <label class="case">
    <input type="checkbox" name="{groupe}-cartouche" bind:checked={feuille.cartouche} />
    <span class="nom">Cartouche</span>
    <span class="aide">Titre, vue, page, date du jour et révision. En bas à droite.</span>
  </label>
  <label class="case">
    <input type="checkbox" name="{groupe}-legende" bind:checked={feuille.legende} />
    <span class="nom">Légende</span>
    <span class="aide">Seulement ce que cette page contient. En bas à gauche.</span>
  </label>
  {#if feuille.cartouche}
    <label class="etabli-par">
      <span class="nom">Établi par</span>
      <input type="text" name="{groupe}-etabli-par" maxlength={ETABLI_PAR_MAX} placeholder="Nom ou service (facultatif)" autocomplete="off" bind:value={feuille.etabliPar} />
      <span class="aide">Vide au départ : rien n'est écrit sans vous. Gardé pour les sorties suivantes, sur ce poste.</span>
    </label>
  {/if}
</fieldset>
{#if couleurs}
  <fieldset class="feuille" data-couleurs>
    <legend>Couleurs</legend>
    <label class="case">
      <input type="checkbox" name="{groupe}-fond-clair" checked={feuille.clair !== false} onchange={(e) => (feuille.clair = e.currentTarget.checked)} />
      <span class="nom">Fond clair, pour l'impression</span>
      <span class="aide">Décoché : l'image sort dans le thème à l'écran.</span>
    </label>
  </fieldset>
{/if}

<style>
  .feuille {
    display: grid;
    gap: 6px;
    min-width: 0;
    margin: 14px 0 0;
    padding: 0;
    border: none;
  }

  legend {
    margin-bottom: 6px;
    padding: 0;
    color: var(--texte-secondaire);
    font-size: 12px;
    font-weight: 700;
  }

  .case {
    display: grid;
    grid-template-columns: auto minmax(0, 1fr);
    align-items: center;
    gap: 0 10px;
    min-height: 44px;
    padding: 6px 12px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    cursor: pointer;
  }

  .case:hover {
    background: var(--surface-2);
  }

  .case:has(input:checked) {
    border-color: var(--principale);
  }

  .case input {
    grid-row: span 2;
    width: 16px;
    height: 16px;
    margin: 0;
    accent-color: var(--principale);
  }

  .nom {
    font-weight: 600;
  }

  .aide {
    grid-column: 2;
    color: var(--texte-secondaire);
    font-size: 13px;
    overflow-wrap: anywhere;
  }

  .etabli-par {
    display: grid;
    gap: 4px;
    padding: 4px 0 0 38px;
  }

  .etabli-par .aide {
    grid-column: 1;
  }

  .etabli-par input {
    min-width: 0;
    min-height: 32px;
    padding: 4px 10px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    background: var(--surface);
    color: var(--texte);
    font: inherit;
  }

  .etabli-par input:focus-visible {
    outline: 2px solid var(--focus);
    outline-offset: 1px;
  }
</style>
