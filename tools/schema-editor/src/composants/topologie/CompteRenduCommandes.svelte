<script lang="ts">
  import { onMount } from "svelte";
  import type { Bilan } from "../../lib/topologie/commandes";

  // « Avant de garder » (35B) : ce que l'import des sorties va créer (les voisins inconnus et leurs câbles, cochés), compléter,
  // les VLAN, la configuration jointe, et ce qui est à regarder. « Garder » l'applique (Ctrl+Z le défait) ; « Annuler
  // l'import » ne change rien.
  let {
    bilan,
    sorties,
    ongarder,
    onannuler,
  }: {
    bilan: Bilan;
    /** Le nombre de sorties lues. */
    sorties: number;
    ongarder: (cochees: Set<string>) => void;
    onannuler: () => void;
  } = $props();

  let dialogue: HTMLDialogElement;
  let cochees = $state(new Set<string>());
  let garder = false;

  onMount(() => {
    cochees = new Set(bilan.creer.map((c) => c.cle).filter(Boolean));
    dialogue.showModal();
  });

  function basculer(cle: string, oui: boolean) {
    const autres = new Set(cochees);
    if (oui) autres.add(cle);
    else autres.delete(cle);
    cochees = autres;
  }
</script>

<dialog
  bind:this={dialogue}
  class="compte-rendu-commandes"
  aria-labelledby="titre-avant-garder"
  aria-describedby="lues-avant-garder"
  onclose={() => (garder ? ongarder(cochees) : onannuler())}
>
  <h2 id="titre-avant-garder">Avant de garder</h2>
  <p id="lues-avant-garder" class="lues">{sorties} {sorties > 1 ? "sorties" : "sortie"} de {bilan.nomEquipement}, lue{sorties > 1 ? "s" : ""}</p>
  <ul class="bilan">
    {#if bilan.creer.length > 0}
      <li>
        <strong>À créer</strong> :
        {#if bilan.creer.every((c) => !c.cle)}
          {bilan.creer.map((c) => c.texte).join(" ; ")}
        {:else}
          <ul class="creer">
            {#each bilan.creer as c (c.cle || c.texte)}
              <li>
                {#if c.cle}
                  <label><input type="checkbox" checked={cochees.has(c.cle)} onchange={(e) => basculer(c.cle, e.currentTarget.checked)} /> {c.texte}</label>
                {:else}
                  {c.texte}
                {/if}
              </li>
            {/each}
          </ul>
        {/if}
      </li>
    {/if}
    {#if bilan.completer.length > 0}<li><strong>À compléter</strong> : {bilan.completer.join(" ; ")}</li>{/if}
    {#if bilan.vlans}<li><strong>VLAN</strong> : {bilan.vlans}</li>{/if}
    {#if bilan.configuration}<li><strong>Configuration</strong> : {bilan.configuration}</li>{/if}
    {#if bilan.creer.length + bilan.completer.length === 0 && !bilan.vlans && !bilan.configuration}<li>Rien à créer ni à compléter : le schéma dit déjà tout cela.</li>{/if}
  </ul>
  {#if bilan.regarder.length > 0}
    <h3>À regarder</h3>
    <ul class="remarques">
      {#each bilan.regarder as r (r)}<li>{r}</li>{/each}
    </ul>
  {/if}
  <div class="actions">
    <button type="button" class="bouton" onclick={() => dialogue.close()}>Annuler l'import</button>
    <!-- svelte-ignore a11y_autofocus -->
    <button
      type="button"
      class="bouton principal"
      autofocus
      onclick={() => {
        garder = true;
        dialogue.close();
      }}>Garder</button
    >
  </div>
</dialog>

<style>
  dialog {
    width: min(520px, calc(100vw - 32px));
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
    margin: 0;
    font-size: 18px;
  }

  h3 {
    margin: 14px 0 6px;
    font-size: 14px;
  }

  .lues {
    margin: 2px 0 10px;
    color: var(--texte-secondaire);
    font-size: 13px;
  }

  ul {
    display: grid;
    gap: 4px;
    margin: 0;
    padding-left: 20px;
    font-size: 13px;
  }

  li {
    overflow-wrap: anywhere;
  }

  .creer {
    margin-top: 4px;
    padding-left: 0;
    list-style: none;
  }

  .creer label {
    display: flex;
    align-items: flex-start;
    gap: 8px;
    cursor: pointer;
  }

  .creer input {
    flex: none;
    width: 16px;
    height: 16px;
    margin: 2px 0 0;
    accent-color: var(--principale);
  }

  .remarques {
    padding: 8px 10px 8px 28px;
    border-left: 2px solid var(--avertissement);
    border-radius: var(--rayon);
    background: var(--avertissement-fond);
  }

  .actions {
    display: flex;
    flex-wrap: wrap;
    justify-content: flex-end;
    gap: 8px;
    margin-top: 16px;
  }

  /* Étroit (35E) : le compte rendu prend toute la largeur, en bas ; « Garder » reste visible. */
  @media (max-width: 620px) {
    dialog {
      width: calc(100vw - 16px);
      max-width: none;
      margin: auto 8px 8px;
      display: flex;
      flex-direction: column;
    }

    dialog:not([open]) {
      display: none;
    }

    .actions {
      position: sticky;
      bottom: -20px;
      margin: 16px -24px -20px;
      padding: 12px 24px;
      background: var(--surface);
    }
  }
</style>
