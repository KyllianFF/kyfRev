<script lang="ts">
  import { api, type FicheQuiEnParle, messageErreur } from "../../lib/api";
  import type { EditeurSchema } from "../../lib/topologie/etat.svelte";
  import type { Equipement } from "../../lib/topologie/modele";

  // « Fiches qui en parlent » (34D), dans l'onglet Général : les fiches où le nom de l'équipement, son nom d'hôte ou son
  // adresse est marqué, d'après le réglage du schéma. Un clic ouvre la fiche au premier endroit où il est cité.
  let { editeur, equipement }: { editeur: EditeurSchema; equipement: Equipement } = $props();

  let liste = $state<FicheQuiEnParle[] | null>(null);
  let erreur = $state<string | null>(null);
  const schemaId = $derived(editeur.id);

  $effect(() => {
    const [schema, id] = [schemaId, equipement.id];
    if (!schema) {
      liste = [];
      return;
    }
    let actuel = true;
    liste = null;
    api
      .fichesEquipement(schema, id)
      .then((lues) => {
        if (actuel) [liste, erreur] = [lues, null];
      })
      .catch((e: unknown) => {
        if (actuel) [liste, erreur] = [[], messageErreur(e)];
      });
    return () => {
      actuel = false;
    };
  });

  function ouvrir(f: FicheQuiEnParle) {
    void api.ouvrirFicheA(f.id, f.debut, f.fin).catch((e: unknown) => (erreur = messageErreur(e)));
  }
</script>

{#if schemaId}
  <section class="fiches" aria-labelledby="titre-fiches-equipement">
    <h4 id="titre-fiches-equipement" class="titre-section">Fiches qui en parlent{liste?.length ? ` · ${liste.length}` : ""}</h4>
    {#if liste && liste.length > 0}
      <ul>
        {#each liste as f (f.id)}
          <li>
            <button type="button" class="ligne" aria-label="{f.titre}, {f.quoi}. Ouvrir la fiche là où il est cité" onclick={() => ouvrir(f)}>
              <span class="titre">{f.titre}</span>
              <span class="quoi">{f.quoi}</span>
            </button>
          </li>
        {/each}
      </ul>
      <p class="aide">Un clic ouvre la fiche au premier endroit où il est cité.</p>
    {:else if liste}
      <p class="aide">Aucune fiche n'en parle : ni son nom, ni son nom d'hôte, ni son adresse n'y sont écrits.</p>
    {:else}
      <p class="aide" aria-live="polite">Recherche dans les fiches…</p>
    {/if}
    {#if erreur}<p class="erreur" role="alert">{erreur}</p>{/if}
  </section>
{/if}

<style>
  .fiches {
    display: grid;
    gap: 6px;
    margin: 14px 0 6px;
  }

  .titre-section {
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 11px;
    font-weight: 700;
    letter-spacing: 0.02em;
    text-transform: uppercase;
  }

  ul {
    margin: 0;
    padding: 0;
    list-style: none;
    border-top: 1px solid var(--bordure);
  }

  li {
    border-bottom: 1px solid var(--bordure);
  }

  .ligne {
    display: flex;
    flex-wrap: wrap;
    align-items: baseline;
    justify-content: space-between;
    gap: 2px 10px;
    width: 100%;
    min-height: 36px;
    padding: 7px 4px;
    border: none;
    background: none;
    color: var(--texte);
    font: inherit;
    font-size: 13px;
    text-align: start;
    cursor: pointer;
  }

  .ligne:hover {
    background: var(--surface-2);
  }

  .ligne:focus-visible {
    outline: 2px solid var(--focus);
    outline-offset: -2px;
  }

  .titre {
    min-width: 0;
    overflow-wrap: anywhere;
  }

  .quoi {
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .aide {
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .erreur {
    margin: 0;
    color: var(--retard);
    font-size: 12px;
  }
</style>
