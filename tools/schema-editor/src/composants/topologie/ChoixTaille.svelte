<script lang="ts">
  import { definition } from "../../lib/topologie/catalogue";
  import { couleurDuType } from "../../lib/topologie/dessin";
  import { illustration } from "../../lib/topologie/illustrations";
  import { type Equipement, TAILLES_EQUIPEMENT, type TailleEquipement } from "../../lib/topologie/modele";

  // La taille d'un équipement sur le plan (37C) : petit, normal ou grand ; la baie et le cœur se voient, les postes
  // restent discrets. Le nom et l'adresse gardent leur taille. L'illustration se montre aux trois tailles.
  let { equipement, onchoisir }: { equipement: Equipement; onchoisir: (taille: TailleEquipement | undefined) => void } = $props();

  const id = $props.id();
  const actuelle = $derived(equipement.taille ?? "normal");
  const dessin = $derived(illustration(definition(equipement.type).icone, couleurDuType(equipement.type)));
</script>

<div class="taille">
  <span class="etiquette-champ" id="taille-{id}">Taille sur le plan</span>
  <div class="segments" role="group" aria-labelledby="taille-{id}">
    {#each TAILLES_EQUIPEMENT as t (t.valeur)}
      <button type="button" aria-pressed={actuelle === t.valeur} data-taille={t.valeur} onclick={() => onchoisir(t.valeur === "normal" ? undefined : t.valeur)}>{t.nom}</button>
    {/each}
  </div>
  <div class="apercu" aria-hidden="true">
    {#each TAILLES_EQUIPEMENT as t (t.valeur)}
      {@const cote = (t.pixels * 64) / 38}
      <figure class:choisie={actuelle === t.valeur}>
        <svg width={cote} height={cote} viewBox="0 0 64 64">{@html dessin}</svg>
        <figcaption>{t.nom} · {t.pixels} px</figcaption>
      </figure>
    {/each}
  </div>
  <p class="aide">Le nom et l'adresse gardent leur taille. Au clavier : <kbd>Maj+F10</kbd> › Taille.</p>
</div>

<style>
  .taille {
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
    border: 1px solid transparent;
    border-radius: 6px;
    background: transparent;
    color: var(--texte);
    font-size: 12px;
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

  .apercu {
    display: grid;
    grid-template-columns: repeat(3, minmax(0, 1fr));
    align-items: end;
    padding: 8px 4px;
    border-radius: var(--rayon);
    background: var(--surface-2);
  }

  figure {
    display: grid;
    justify-items: center;
    gap: 4px;
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 11px;
  }

  figure.choisie {
    color: var(--texte);
    font-weight: 700;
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
