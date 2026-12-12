<script lang="ts">
  import { onMount } from "svelte";
  import { type Feuille, FEUILLE_IMPRESSION, lireEtabliPar, retenirEtabliPar } from "../../lib/topologie/sorties";
  import OptionsDeFeuille from "./OptionsDeFeuille.svelte";

  // « Imprimer le schéma » (52E) : ce que la feuille porte en plus du plan, avant la fenêtre « Imprimer » de
  // l'application, où se choisissent l'imprimante, le papier et les marges.
  let {
    titre,
    onvalider,
    onfermer,
  }: {
    titre: string;
    onvalider: (feuille: Feuille) => void;
    onfermer: () => void;
  } = $props();

  let dialogue: HTMLDialogElement;
  let feuille = $state<Feuille>({ ...FEUILLE_IMPRESSION, etabliPar: lireEtabliPar() });
  let valide = false;

  onMount(() => dialogue.showModal());

  function valider(evenement: SubmitEvent) {
    evenement.preventDefault();
    valide = true;
    dialogue.close();
  }
</script>

<dialog
  bind:this={dialogue}
  data-impression
  aria-labelledby="titre-impression"
  aria-describedby="schema-impression"
  onclose={() => {
    if (valide) {
      if (feuille.cartouche) retenirEtabliPar(feuille.etabliPar);
      onvalider($state.snapshot(feuille));
    }
    onfermer();
  }}
>
  <form onsubmit={valider}>
    <h2 id="titre-impression">Imprimer le schéma</h2>
    <p id="schema-impression" class="schema">« {titre} »</p>
    <OptionsDeFeuille bind:feuille groupe="impression" />
    <p class="note">L'imprimante, le papier, les marges et les feuilles se choisissent ensuite, avec l'aperçu.</p>
    <div class="actions">
      <button type="button" class="bouton" onclick={() => dialogue.close()}>Annuler</button>
      <!-- svelte-ignore a11y_autofocus -->
      <button type="submit" class="bouton principal" autofocus>Continuer…</button>
    </div>
  </form>
</dialog>

<style>
  dialog {
    width: min(460px, calc(100vw - 32px));
    max-height: calc(100vh - 32px);
    padding: 24px;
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
    font-size: 18px;
  }

  .schema {
    margin: 4px 0 0;
    color: var(--texte-secondaire);
    overflow-wrap: anywhere;
  }

  .note {
    margin: 10px 0 0;
    color: var(--texte-secondaire);
    font-size: 13px;
  }

  .actions {
    display: flex;
    flex-wrap: wrap;
    justify-content: flex-end;
    gap: 8px;
    margin-top: 16px;
  }
</style>
