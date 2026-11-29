<script lang="ts">
  import { onMount } from "svelte";
  import { type Marquage, marquageDe, type Schema } from "../../lib/topologie/modele";

  // « Marquer dans les fiches » (34D) : ce que ce schéma marque dans les fiches, d'un tiret vert. Chaque case s'applique
  // tout de suite (Ctrl+Z la reprend) ; « Fermer » ferme. Un schéma de TP qu'on recopie souvent peut ne rien marquer.
  let {
    schema,
    onchanger,
    onfermer,
  }: {
    schema: Schema;
    onchanger: (marquage: Marquage) => void;
    onfermer: () => void;
  } = $props();

  let dialogue: HTMLDialogElement;
  const marquage = $derived(marquageDe(schema));

  const CHOIX: { cle: keyof Marquage; nom: string; aide: string }[] = [
    { cle: "noms", nom: "Noms d'équipements et noms d'hôtes", aide: "(« SW-Étage2 », « sw-etage2 »)" },
    { cle: "adresses", nom: "Adresses", aide: ", avec ou sans masque (« 10.0.99.12 », « 10.0.99.12/24 »)" },
    { cle: "vlan", nom: "VLAN", aide: ", écrits « VLAN 30 » ou « vlan 30 » ; jamais « 30 » seul" },
  ];

  onMount(() => dialogue.showModal());
</script>

<dialog bind:this={dialogue} class="dialogue-marquage" aria-labelledby="titre-marquage" aria-describedby="note-marquage" onclose={onfermer}>
  <h2 id="titre-marquage">Marquer dans les fiches</h2>
  <p class="pour">Pour « {schema.titre} »</p>
  <fieldset>
    <legend class="invisible">Ce qui se marque</legend>
    {#each CHOIX as c (c.cle)}
      <label class="case">
        <input type="checkbox" checked={marquage[c.cle]} onchange={(e) => onchanger({ ...marquage, [c.cle]: e.currentTarget.checked })} />
        <span><b>{c.nom}</b>{c.aide.startsWith("(") ? " " : ""}{c.aide}</span>
      </label>
    {/each}
  </fieldset>
  <p id="note-marquage" class="note">
    Noms exacts seulement : « le switch de l'étage 2 » n'est pas marqué. Une adresse présente dans deux schémas : la carte
    montre les deux.
  </p>
  <div class="actions">
    <!-- svelte-ignore a11y_autofocus -->
    <button type="button" class="bouton" autofocus onclick={() => dialogue.close()}>Fermer</button>
  </div>
</dialog>

<style>
  dialog {
    width: min(500px, calc(100vw - 32px));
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
    margin: 0 0 4px;
    font-size: 18px;
  }

  .pour {
    margin: 0 0 14px;
    color: var(--texte-secondaire);
    font-size: 13px;
  }

  fieldset {
    display: flex;
    flex-direction: column;
    gap: 10px;
    min-width: 0;
    margin: 0;
    padding: 0;
    border: none;
  }

  .invisible {
    position: absolute;
    width: 1px;
    height: 1px;
    overflow: hidden;
    clip-path: inset(50%);
  }

  .case {
    display: flex;
    align-items: flex-start;
    gap: 10px;
    min-height: 28px;
    font-size: 13px;
    line-height: 19px;
  }

  .case input {
    flex: none;
    width: 16px;
    height: 16px;
    margin: 2px 0 0;
    accent-color: var(--principale);
  }

  .note {
    margin: 16px 0 0;
    padding: 8px 12px;
    border-radius: var(--rayon);
    background: var(--avertissement-fond);
    color: var(--texte);
    font-size: 12px;
  }

  .actions {
    display: flex;
    justify-content: flex-end;
    margin-top: 16px;
  }
</style>
