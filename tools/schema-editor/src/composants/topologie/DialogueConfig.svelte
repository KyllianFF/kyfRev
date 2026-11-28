<script lang="ts">
  import { onMount } from "svelte";
  import { comparerLignes } from "../../lib/topologie/configsJointes.svelte";

  // Une configuration jointe, lue telle qu'elle est ; ou deux, comparées ligne à ligne (ce qui part, ce qui arrive).
  let {
    titre,
    texte = undefined,
    avant = undefined,
    apres = undefined,
    onfermer,
  }: { titre: string; texte?: string; avant?: string; apres?: string; onfermer: () => void } = $props();

  let dialogue: HTMLDialogElement;
  const lignes = $derived(avant !== undefined && apres !== undefined ? comparerLignes(avant, apres) : null);
  const changees = $derived(lignes?.filter((l) => l.genre !== "egale").length ?? 0);

  onMount(() => dialogue.showModal());
</script>

<dialog bind:this={dialogue} class="dialogue-config" aria-labelledby="titre-config" onclose={onfermer}>
  <header>
    <h2 id="titre-config">{titre}</h2>
    {#if lignes}<p class="aide">{changees === 0 ? "Les deux sont identiques." : `${changees} ligne(s) changent : en moins, puis en plus.`}</p>{/if}
  </header>
  {#if lignes}
    <pre class="texte comparaison">{#each lignes as l, rang (rang)}<span class={l.genre}><span class="signe" aria-hidden="true">{l.genre === "retiree" ? "−" : l.genre === "ajoutee" ? "+" : " "}</span>{#if l.genre !== "egale"}<span class="visuellement-cache">{l.genre === "retiree" ? "En moins : " : "En plus : "}</span>{/if}{l.texte}</span>{/each}</pre>
  {:else}
    <pre class="texte">{texte}</pre>
  {/if}
  <div class="actions">
    <!-- svelte-ignore a11y_autofocus -->
    <button type="button" class="bouton principal" autofocus onclick={() => dialogue.close()}>Fermer</button>
  </div>
</dialog>

<style>
  dialog {
    display: flex;
    flex-direction: column;
    width: min(760px, calc(100vw - 32px));
    max-height: calc(100vh - 32px);
    padding: 20px 24px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon-carte);
    background: var(--surface);
    color: var(--texte);
    box-shadow: 0 16px 48px rgb(0 0 0 / 0.2);
  }

  dialog:not([open]) {
    display: none;
  }

  dialog::backdrop {
    background: var(--voile);
  }

  h2 {
    margin: 0;
    font-size: 16px;
    overflow-wrap: anywhere;
  }

  .aide {
    margin: 4px 0 0;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .texte {
    flex: 1;
    min-height: 0;
    margin: 12px 0 0;
    padding: 10px 12px;
    overflow: auto;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    background: var(--fond);
    font-family: var(--police-code);
    font-size: 12px;
    line-height: 18px;
    white-space: pre;
  }

  .comparaison > span {
    display: block;
    min-height: 18px;
  }

  .signe {
    display: inline-block;
    width: 1.5em;
  }

  .retiree {
    background: var(--retard-fond);
    color: var(--retard);
  }

  .ajoutee {
    background: var(--succes-fond);
    color: var(--succes);
  }

  .actions {
    display: flex;
    justify-content: flex-end;
    margin-top: 12px;
  }
</style>
