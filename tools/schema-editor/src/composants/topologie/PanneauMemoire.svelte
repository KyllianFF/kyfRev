<script lang="ts">
  import { type Comparaison, type Issue, issueProposee, NOMS_ISSUE, texteDesEcarts } from "../../lib/topologie/memoire";

  // Le volet d'un schéma refait de mémoire (34C), après « Comparer » : les écarts numérotés comme sur le plan, et l'issue.
  // Dans une fiche en révision, l'issue s'écrit dans sa révision ; ailleurs, rien ne s'écrit : on refait, ou on ferme.
  let {
    comparaison,
    enRevision,
    onmontrer,
    onrefaire,
    onissue,
    onfermer,
  }: {
    comparaison: Comparaison;
    /** Le schéma vient d'une fiche en révision : « Valider » et « J'avais oublié » s'écrivent dans sa révision. */
    enRevision: boolean;
    /** Montre sur le plan l'objet d'un écart. */
    onmontrer: (objet: string) => void;
    onrefaire: () => void;
    onissue: (issue: Issue) => void;
    onfermer: () => void;
  } = $props();

  const n = $derived(comparaison.ecarts.length);
  const proposee = $derived(issueProposee(comparaison));
  /** Les issues, la proposée en dernier (le bouton principal, à droite). */
  const issues = $derived.by((): Issue[] => {
    if (proposee === "valider") return ["valider"];
    return proposee === "oublie" ? ["valider-quand-meme", "oublie"] : ["oublie", "valider-quand-meme"];
  });
</script>

<div class="panneau panneau-memoire">
  <header>
    <h3 class="titre">{texteDesEcarts(n)}</h3>
    {#if enRevision}
      <p class="proposee">l'issue proposée : « {NOMS_ISSUE[proposee]} »</p>
    {:else}
      <p class="proposee">Hors d'une fiche en révision : rien n'est enregistré.</p>
    {/if}
  </header>
  {#if n === 0}
    <p class="aide">Le schéma est refait sans écart.</p>
  {:else}
    <ol class="ecarts">
      {#each comparaison.ecarts as ecart, rang (rang)}
        <li>
          <span class="numero" aria-hidden="true">{rang + 1}</span>
          <div class="textes">
            {#if ecart.objet}
              <button type="button" class="lien-ecart" title="Montrer sur le plan" onclick={() => onmontrer(ecart.objet ?? "")}>{ecart.texte}</button>
            {:else}
              <span class="texte">{ecart.texte}</span>
            {/if}
            {#if ecart.detail}<span class="detail">{ecart.detail}</span>{/if}
          </div>
        </li>
      {/each}
    </ol>
  {/if}
  <div class="actions">
    <button type="button" class="bouton" onclick={onrefaire}>Refaire</button>
    {#if enRevision}
      {#each issues as issue (issue)}
        <button type="button" class="bouton" class:principal={issue === proposee} onclick={() => onissue(issue)}>{NOMS_ISSUE[issue]}</button>
      {/each}
    {:else}
      <button type="button" class="bouton principal" onclick={onfermer}>Fermer</button>
    {/if}
  </div>
</div>

<style>
  .panneau {
    display: flex;
    flex-direction: column;
    gap: 12px;
    height: 100%;
    min-height: 0;
    padding: 14px;
    overflow: hidden;
    border-left: 1px solid var(--bordure);
    background: var(--surface);
  }

  header {
    display: flex;
    flex-wrap: wrap;
    align-items: baseline;
    gap: 2px 10px;
  }

  .titre {
    margin: 0;
    font-size: 15px;
    font-weight: 700;
  }

  .proposee,
  .aide {
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  /* La liste défile ; l'issue reste en bas, toujours visible. */
  .ecarts {
    flex: 1 1 auto;
    min-height: 0;
    margin: 0;
    padding: 0;
    overflow-y: auto;
    list-style: none;
  }

  .ecarts li {
    display: grid;
    grid-template-columns: auto minmax(0, 1fr);
    gap: 10px;
    padding: 10px 0;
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

  .textes {
    display: grid;
    gap: 2px;
    min-width: 0;
  }

  .texte,
  .lien-ecart {
    font-size: 13px;
    overflow-wrap: anywhere;
  }

  .lien-ecart {
    padding: 0;
    border: none;
    background: none;
    color: var(--texte);
    text-align: left;
    cursor: pointer;
  }

  .lien-ecart:hover {
    text-decoration: underline;
  }

  .lien-ecart:focus-visible {
    outline: 2px solid var(--focus);
    outline-offset: 2px;
  }

  .detail {
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .actions {
    display: flex;
    flex: none;
    flex-wrap: wrap;
    justify-content: flex-end;
    gap: 8px;
    margin-top: auto;
    padding-top: 4px;
  }
</style>
