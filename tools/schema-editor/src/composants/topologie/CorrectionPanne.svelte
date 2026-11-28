<script lang="ts">
  import { onMount } from "svelte";
  import type { Schema } from "../../lib/topologie/modele";
  import { type Correction, definitionPanne, nomDeLObjet, texteDeLaLigne } from "../../lib/topologie/pannes";

  // La correction d'un exercice de dépannage (34B) : chaque faute posée, dans les mots du diagnostic, trouvée ou manquée ;
  // et ce qu'on a désigné là où il n'y avait rien. « Montrer sur le plan » ferme et montre les fautes ; « Recommencer,
  // autres fautes » tire un autre exercice ; « Fermer » quitte (rien n'est enregistré).
  let {
    schema,
    correction,
    onmontrer,
    onrecommencer,
    onfermer,
  }: {
    schema: Schema;
    correction: Correction;
    onmontrer: () => void;
    onrecommencer: () => void;
    onfermer: () => void;
  } = $props();

  let dialogue: HTMLDialogElement;
  /** Échap ferme la fenêtre de correction et revient au plan, comme « Montrer sur le plan ». */
  let issue: "montrer" | "recommencer" | "fermer" = "montrer";

  onMount(() => dialogue.showModal());

  function fermer(choix: typeof issue) {
    issue = choix;
    dialogue.close();
  }
</script>

<dialog
  bind:this={dialogue}
  class="correction-panne"
  aria-labelledby="titre-correction"
  onclose={() => {
    if (issue === "recommencer") onrecommencer();
    else if (issue === "fermer") onfermer();
    else onmontrer();
  }}
>
  <header>
    <h2 id="titre-correction">Correction <span class="score">{correction.trouvees} sur {correction.lignes.length}</span></h2>
    <p class="source">Le texte est celui du diagnostic</p>
  </header>
  {#if correction.lignes.length === 0}
    <p class="aide">Aucune faute n'a pu être posée dans cette page.</p>
  {/if}
  <ol class="lignes">
    {#each correction.lignes as ligne, rang (rang)}
      <li class:trouvee={ligne.trouvee}>
        <span class="numero" aria-hidden="true">{rang + 1}</span>
        <div>
          <p class="message">{ligne.panne.message}</p>
          <p class="verdict">{texteDeLaLigne(schema, ligne)}</p>
        </div>
      </li>
    {/each}
  </ol>
  {#if correction.enTrop.length > 0}
    <ul class="en-trop">
      {#each correction.enTrop as { designation, deja }, rang (rang)}
        <li>
          Aussi désigné : « {definitionPanne(designation.genre).nom} » sur {nomDeLObjet(schema, designation.objet)}.
          {deja ? `L'original le disait déjà : ${deja}` : "Il n'y avait rien ici."}
        </li>
      {/each}
    </ul>
  {/if}
  <div class="actions">
    <button type="button" class="bouton" onclick={() => fermer("montrer")}>Montrer sur le plan</button>
    <button type="button" class="bouton" onclick={() => fermer("recommencer")}>Recommencer, autres fautes</button>
    <!-- svelte-ignore a11y_autofocus -->
    <button type="button" class="bouton principal" autofocus onclick={() => fermer("fermer")}>Fermer</button>
  </div>
</dialog>

<style>
  dialog {
    width: min(620px, calc(100vw - 32px));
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

  header {
    display: flex;
    flex-wrap: wrap;
    align-items: baseline;
    justify-content: space-between;
    gap: 4px 12px;
    margin-bottom: 8px;
  }

  h2 {
    margin: 0;
    font-size: 18px;
  }

  .score {
    margin-left: 6px;
    color: var(--texte-secondaire);
    font-size: 14px;
    font-weight: 600;
  }

  .source,
  .aide {
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .lignes {
    margin: 0;
    padding: 0;
    list-style: none;
  }

  .lignes li {
    display: grid;
    grid-template-columns: auto minmax(0, 1fr);
    gap: 10px;
    padding: 12px 0;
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

  .trouvee .numero {
    background: var(--succes);
  }

  .message {
    margin: 0;
    font-size: 13px;
    overflow-wrap: anywhere;
  }

  .verdict {
    margin: 4px 0 0;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .en-trop {
    margin: 10px 0 0;
    padding-left: 18px;
    color: var(--texte-secondaire);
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
