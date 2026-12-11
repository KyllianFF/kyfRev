<script lang="ts">
  import { CRITICITES, type Criticite, type Equipement } from "../../lib/topologie/modele";
  import { criticiteDe, nomDeLaCriticite } from "../../lib/topologie/usages";

  // La criticité d'un équipement (50A) : normale, importante ou critique. Sans choix, elle se déduit du type et se dit
  // « à confirmer » : la revue n'alerte que sur une criticité choisie. Choisir de nouveau la valeur en place la retire.
  let { equipement, onchoisir }: { equipement: Equipement; onchoisir: (criticite: Criticite | undefined) => void } = $props();

  const id = $props.id();
  const actuelle = $derived(criticiteDe(equipement));
</script>

<div class="criticite" data-criticite={actuelle.criticite}>
  <span class="etiquette-champ" id="criticite-{id}">Criticité</span>
  <div class="segments" role="group" aria-labelledby="criticite-{id}">
    {#each CRITICITES as c (c.valeur)}
      <button
        type="button"
        aria-pressed={equipement.criticite === c.valeur}
        class:deduite={actuelle.deduit && actuelle.criticite === c.valeur}
        data-valeur={c.valeur}
        onclick={() => onchoisir(equipement.criticite === c.valeur ? undefined : c.valeur)}>{c.nom}</button>
    {/each}
  </div>
  {#if actuelle.deduit}
    <p class="aide" data-deduit>Sans réponse : « {nomDeLaCriticite(actuelle.criticite)} », déduite du type. À confirmer.</p>
  {/if}
</div>

<style>
  .criticite {
    /* Toute la largeur du volet, quelle que soit la grille qui la reçoit. */
    grid-column: 1 / -1;
    display: grid;
    gap: 6px;
    margin: 4px 0 12px;
  }

  .etiquette-champ {
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .segments {
    display: grid;
    grid-template-columns: repeat(3, minmax(0, 1fr));
    gap: 2px;
    padding: 2px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    background: var(--surface-2);
  }

  .segments button {
    min-height: 30px;
    /* Trois mots entiers, même dans un demi-volet de fenêtre étroite : pas de marge intérieure, et le mot passe à la ligne
       plutôt que d'être coupé. */
    min-width: 0;
    padding: 2px 1px;
    overflow-wrap: anywhere;
    line-height: 1.15;
    border: 1px solid transparent;
    border-radius: 6px;
    background: transparent;
    color: var(--texte);
    font-size: 12px;
  }

  .segments button.deduite {
    border-color: var(--bordure);
    border-style: dashed;
    font-style: italic;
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
    font-style: italic;
  }
</style>
