<script lang="ts">
  import { onMount } from "svelte";
  import { couleurDuType } from "../../lib/topologie/dessin";
  import { illustration } from "../../lib/topologie/illustrations";
  import { type Tuile, trouverPourInserer } from "../../lib/topologie/plateau";

  // L'insertion rapide (54C) : « / » sur le plan ouvre cette ligne sous le pointeur. Quelques lettres, Entrée : l'équipement
  // est posé là, sans la souris.
  let {
    x,
    y,
    onchoisir,
    onfermer,
  }: {
    /** Où paraît la ligne, dans l'éditeur. */
    x: number;
    y: number;
    onchoisir: (genre: string) => void;
    onfermer: () => void;
  } = $props();

  let texte = $state("");
  let rang = $state(0);
  let champ = $state<HTMLInputElement>();
  const trouves = $derived<Tuile[]>(trouverPourInserer(texte));

  $effect(() => {
    void texte;
    rang = 0;
  });

  onMount(() => champ?.focus());

  function clavier(evenement: KeyboardEvent) {
    if (evenement.key === "ArrowDown" || evenement.key === "ArrowUp") {
      evenement.preventDefault();
      evenement.stopPropagation();
      if (trouves.length > 0) rang = (rang + (evenement.key === "ArrowDown" ? 1 : trouves.length - 1)) % trouves.length;
    } else if (evenement.key === "Enter") {
      evenement.preventDefault();
      evenement.stopPropagation();
      const choisi = trouves[rang];
      if (choisi) onchoisir(choisi.genre);
    } else if (evenement.key === "Escape") {
      evenement.preventDefault();
      evenement.stopPropagation();
      onfermer();
    }
  }
</script>

<div class="insertion" role="dialog" aria-label="Insérer un équipement" style:left="{x}px" style:top="{y}px">
  <div class="saisie">
    <span class="barre" aria-hidden="true">/</span>
    <input
      bind:this={champ}
      bind:value={texte}
      type="text"
      role="combobox"
      aria-label="Équipement à insérer"
      aria-expanded="true"
      aria-controls="insertion-trouves"
      aria-activedescendant={trouves[rang] ? `insertion-${rang}` : undefined}
      autocomplete="off"
      spellcheck="false"
      placeholder="switch, pare-feu, serveur…"
      onkeydown={clavier}
      onblur={onfermer}
    />
    <kbd aria-hidden="true">Échap</kbd>
  </div>
  <div class="trouves" id="insertion-trouves" role="listbox" aria-label="Équipements trouvés">
    {#each trouves as t, i (t.genre)}
      <!-- Le champ garde le clavier : la souris choisit sans le lui prendre. -->
      <!-- svelte-ignore a11y_click_events_have_key_events -->
      <div
        class="trouve"
        id="insertion-{i}"
        role="option"
        tabindex="-1"
        aria-selected={i === rang}
        data-genre={t.genre}
        onpointerdown={(e) => e.preventDefault()}
        onpointerenter={() => (rang = i)}
        onclick={() => onchoisir(t.genre)}
      >
        {#if t.type}
          <svg viewBox="2 2 60 60" width="26" height="26" aria-hidden="true">{@html illustration(t.type.icone, couleurDuType(t.type.type))}</svg>
        {:else}
          <svg class="trait" viewBox="0 0 24 24" width="22" height="22" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">
            {@html t.icone}
          </svg>
        {/if}
        <span class="nom">{t.titre.split(".")[0]}</span>
        {#if !t.type}<span class="genre">modèle</span>{:else if i === rang}<span class="genre">Entrée</span>{/if}
      </div>
    {:else}
      <p class="vide">Aucun équipement ne correspond.</p>
    {/each}
  </div>
  <p class="aide" aria-hidden="true"><span>↑ ↓ choisir</span><span>Entrée : poser sous le pointeur</span></p>
</div>

<style>
  .insertion {
    position: absolute;
    z-index: 9;
    display: flex;
    flex-direction: column;
    gap: 6px;
    width: min(340px, calc(100% - 20px));
    padding: 8px;
    border: 1px solid var(--bordure);
    border-radius: 14px;
    background: color-mix(in srgb, var(--surface) 94%, transparent);
    backdrop-filter: blur(12px);
    box-shadow: 0 12px 32px rgb(0 0 0 / 0.28);
    animation: paraitre 150ms cubic-bezier(0.2, 0, 0, 1);
  }

  @keyframes paraitre {
    from {
      opacity: 0;
      transform: translateY(4px);
    }
  }

  @media (prefers-reduced-motion: reduce) {
    .insertion {
      animation: none;
    }
  }

  @media (prefers-reduced-transparency: reduce) {
    .insertion {
      background: var(--surface);
      backdrop-filter: none;
    }
  }

  .saisie {
    display: flex;
    align-items: center;
    gap: 8px;
    min-height: 36px;
    padding: 0 10px;
    border: 1.5px solid var(--principale);
    border-radius: 10px;
    background: var(--fond);
  }

  .barre {
    color: var(--texte-secondaire);
    font-weight: 600;
  }

  input {
    flex: 1;
    min-width: 0;
    border: none;
    outline: none;
    background: none;
    color: var(--texte);
    font: inherit;
  }

  input::placeholder {
    color: var(--texte-secondaire);
  }

  kbd {
    padding: 1px 5px;
    border: 1px solid var(--bordure);
    border-radius: 5px;
    color: var(--texte-secondaire);
    font: inherit;
    font-size: 11px;
    font-weight: 600;
  }

  .trouves {
    display: flex;
    flex-direction: column;
    gap: 2px;
  }

  .trouve {
    display: flex;
    align-items: center;
    gap: 10px;
    min-height: 36px;
    padding: 0 8px;
    border-radius: 9px;
    cursor: pointer;
  }

  .trouve[aria-selected="true"] {
    background: var(--actif);
    box-shadow: inset 0 0 0 1.5px var(--principale);
  }

  .trouve svg {
    flex: none;
  }

  .trouve .trait {
    color: var(--texte-secondaire);
  }

  .nom {
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .genre {
    margin-left: auto;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .vide,
  .aide {
    margin: 0;
    padding: 2px 8px;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .aide {
    display: flex;
    gap: 12px;
  }
</style>
