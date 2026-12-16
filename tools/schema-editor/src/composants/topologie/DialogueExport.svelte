<script lang="ts">
  import Book from "@lucide/svelte/icons/book";
  import Check from "@lucide/svelte/icons/check";
  import { onMount, untrack } from "svelte";
  import { messageErreur } from "../../lib/api";
  import { ICONES_DRAWIO, type IconesDrawio } from "../../lib/topologie/drawio";
  import {
    AVIS_EXPORT_EN_CLAIR,
    cheminCourt,
    coffreChiffre,
    estImage,
    estPdf,
    exporterBibliothequeDrawio,
    type Feuille,
    FEUILLE_IMAGE,
    FORMATS_EXPORT,
    type FormatExport,
    lireEtabliPar,
    retenirEtabliPar,
  } from "../../lib/topologie/sorties";
  import OptionsDeFeuille from "./OptionsDeFeuille.svelte";

  // « Exporter le schéma » : le format d'abord ; le dossier se choisit ensuite, dans la fenêtre de l'application.
  let {
    titre,
    vide = false,
    nombre = 1,
    configurables = [],
    apercuConfig,
    onconfigs,
    onvalider,
    onfermer,
  }: {
    /** Titre du schéma à exporter. */
    titre: string;
    /** Schéma sans équipement : pas d'image, seul le modèle s'exporte. */
    vide?: boolean;
    /** Plusieurs schémas choisis sur l'accueil (31B) : un fichier par schéma, dans le même dossier. */
    nombre?: number;
    /** Les équipements dont la configuration s'exporte (59B) : rien, et le format n'est pas offert. */
    configurables?: { id: string; nom: string; type: string }[];
    /** Le squelette d'un équipement, pour l'aperçu. */
    apercuConfig?: (id: string) => string;
    /** « Configuration (texte) » : un fichier par équipement choisi. */
    onconfigs?: (ids: string[]) => void;
    /** Le format choisi ; pour draw.io, les icônes aussi ; pour une image, ce que la feuille porte (52E). */
    onvalider: (format: FormatExport, icones: IconesDrawio, feuille: Feuille) => void;
    onfermer: () => void;
  } = $props();

  let dialogue: HTMLDialogElement;
  let format = $state<FormatExport | "config">(untrack(() => (vide ? "json" : "png")));
  /** Les équipements dont la configuration sort : tous au départ. */
  let choisis = $state<string[]>(untrack(() => configurables.map((c) => c.id)));
  const config = $derived(format === "config");
  const apercu = $derived(config && choisis[0] && apercuConfig ? apercuConfig(choisis[0]) : "");
  const image = $derived(format !== "config" && estImage(format));
  let icones = $state<IconesDrawio>("kyfrev");
  /** Cartouche et légende d'une image (52E) : la légende comme toujours, le cartouche à la demande. */
  let feuille = $state<Feuille>({ ...FEUILLE_IMAGE, etabliPar: lireEtabliPar() });
  let valide = false;
  /** Le coffre ouvert est chiffré : l'export, lui, sort en clair, et la fenêtre le dit avant le choix du dossier. */
  let chiffre = $state(false);

  onMount(() => {
    dialogue.showModal();
    void coffreChiffre().then((reponse) => (chiffre = reponse));
  });

  /**
   * La bibliothèque d'icônes pour draw.io (45E) : elle ne dépend pas du schéma, elle s'exporte à part et la fenêtre
   * reste ouverte. Ce qui vient d'arriver se dit sous le bouton : le fichier écrit, ou pourquoi il ne l'a pas été.
   */
  let bibliotheque = $state<{ chemin: string } | { erreur: string } | null>(null);
  let enCours = $state(false);

  async function exporterBibliotheque() {
    if (enCours) return;
    enCours = true;
    try {
      const chemin = await exporterBibliothequeDrawio();
      // Choix du dossier annulé : rien n'est écrit, et ce qui était dit le reste.
      if (chemin !== null) bibliotheque = { chemin };
    } catch (e) {
      bibliotheque = { erreur: messageErreur(e) };
    } finally {
      enCours = false;
    }
  }

  function valider(evenement: SubmitEvent) {
    evenement.preventDefault();
    valide = true;
    dialogue.close();
  }
</script>

<dialog
  bind:this={dialogue}
  class:large={config}
  aria-labelledby="titre-export"
  aria-describedby="schema-export"
  onclose={() => {
    if (valide) {
      if (format === "config") onconfigs?.([...choisis]);
      else {
        if (estImage(format) && feuille.cartouche) retenirEtabliPar(feuille.etabliPar);
        onvalider(format, icones, $state.snapshot(feuille));
      }
    }
    onfermer();
  }}
>
  <form onsubmit={valider}>
    {#if nombre > 1}
      <h2 id="titre-export">Exporter {nombre} schémas</h2>
      <p id="schema-export" class="schema">
        Un fichier par schéma, sous son titre, dans le dossier choisi ensuite. Une image montre la première page, et ne sort pas
        d'un schéma vide.
      </p>
    {:else}
      <h2 id="titre-export">Exporter le schéma</h2>
      <p id="schema-export" class="schema">« {titre} »</p>
    {/if}
    <fieldset>
      <legend class="visuellement-cache">Format de l'export</legend>
      {#each FORMATS_EXPORT as f (f.valeur)}
        <!-- svelte-ignore a11y_autofocus -->
        <label class="choix">
          <input
            type="radio"
            name="format-export"
            value={f.valeur}
            bind:group={format}
            disabled={(vide && f.image) || (nombre > 1 && estPdf(f.valeur))}
            autofocus={f.valeur === format}
          />
          <span class="nom">{f.nom}</span>
          <span class="aide">{f.aide}</span>
        </label>
        {#if f.valeur === "drawio" && format === "drawio"}
          <div class="icones" role="radiogroup" aria-label="Icônes du fichier draw.io">
            {#each ICONES_DRAWIO as i (i.valeur)}
              <label class="puce">
                <input type="radio" name="icones-drawio" value={i.valeur} bind:group={icones} />
                {i.nom}
              </label>
            {/each}
          </div>
          <div class="bibliotheque">
            <button type="button" class="bouton" disabled={enCours} onclick={exporterBibliotheque}>
              <Book size={15} aria-hidden="true" />
              Exporter la bibliothèque d'icônes (.xml)…
            </button>
            <!-- La zone d'annonce est là dès le départ : un lecteur d'écran dit ce qui y arrive. -->
            <div role="status">
              {#if bibliotheque && "chemin" in bibliotheque}
                <p class="faite" title={bibliotheque.chemin}>
                  <Check size={15} aria-hidden="true" />
                  <span>Bibliothèque enregistrée : {cheminCourt(bibliotheque.chemin)}</span>
                </p>
              {:else if bibliotheque}
                <p class="echec">Bibliothèque non enregistrée : {bibliotheque.erreur}</p>
              {/if}
            </div>
          </div>
        {/if}
      {/each}
      {#if configurables.length > 0 && nombre === 1}
        <label class="choix">
          <input type="radio" name="format-export" value="config" bind:group={format} data-format="config" />
          <span class="nom">Configuration (texte)</span>
          <span class="aide">Squelette Cisco IOS de ce que le schéma sait : un fichier .txt par équipement.</span>
        </label>
        {#if config}
          <div class="configs">
            <fieldset class="equipements" data-configurables={configurables.length}>
              <legend>Équipements · {choisis.length} sur {configurables.length}</legend>
              {#each configurables as c (c.id)}
                <label class="equipement-config">
                  <input type="checkbox" value={c.id} bind:group={choisis} />
                  <span>{c.nom}</span>
                  <span class="type">{c.type}</span>
                </label>
              {/each}
            </fieldset>
            {#if apercu}
              <div class="apercu-config">
                <span class="legende">Aperçu · {configurables.find((c) => c.id === choisis[0])?.nom}</span>
                <pre data-apercu-config>{apercu}</pre>
              </div>
            {/if}
          </div>
        {/if}
      {/if}
    </fieldset>
    {#if image && format !== "config"}<OptionsDeFeuille bind:feuille groupe="export" couleurs={!estPdf(format)} />{/if}
    {#if vide}<p class="note">Ce schéma est vide : il n'a pas d'image, seul son modèle s'exporte.</p>{/if}
    {#if chiffre}<p class="en-clair" role="note">{AVIS_EXPORT_EN_CLAIR}</p>{/if}
    <div class="actions">
      <button type="button" class="bouton" onclick={() => dialogue.close()}>Annuler</button>
      <button type="submit" class="bouton principal" disabled={config && choisis.length === 0}>
        {format === "config" ? `Exporter ${choisis.length} fichier${choisis.length > 1 ? "s" : ""}…` : estPdf(format) ? "Ouvrir « Imprimer »…" : "Choisir le dossier…"}
      </button>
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
    margin: 4px 0 14px;
    color: var(--texte-secondaire);
    overflow-wrap: anywhere;
  }

  fieldset {
    display: grid;
    gap: 6px;
    min-width: 0;
    margin: 0;
    padding: 0;
    border: none;
  }

  .choix {
    display: grid;
    grid-template-columns: auto minmax(0, 1fr);
    align-items: center;
    gap: 0 10px;
    min-height: 48px;
    padding: 6px 12px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    cursor: pointer;
  }

  .choix:hover {
    background: var(--surface-2);
  }

  .choix:has(input:checked) {
    border-color: var(--principale);
    background: var(--surface-2);
  }

  .choix:has(input:disabled) {
    opacity: 0.5;
    cursor: not-allowed;
  }

  .choix:has(input:disabled):hover {
    background: none;
  }

  .choix input {
    grid-row: span 2;
    width: 16px;
    height: 16px;
    margin: 0;
    accent-color: var(--principale);
  }

  .nom {
    font-weight: 600;
  }

  .aide {
    grid-column: 2;
    color: var(--texte-secondaire);
    font-size: 13px;
  }

  /* Les icônes d'un export draw.io : deux puces sous le format, en retrait comme son aide. */
  .icones {
    display: flex;
    flex-wrap: wrap;
    gap: 6px;
    padding: 0 0 4px 38px;
  }

  .puce {
    position: relative;
    display: inline-flex;
    align-items: center;
    min-height: 32px;
    padding: 0 12px;
    border: 1px solid var(--bordure);
    border-radius: 999px;
    font-size: 13px;
    cursor: pointer;
  }

  .puce:hover {
    background: var(--surface-2);
  }

  .puce:has(input:checked) {
    border-color: var(--principale);
    background: var(--surface-2);
    font-weight: 600;
  }

  .puce:has(input:focus-visible) {
    outline: 2px solid var(--principale);
    outline-offset: 2px;
  }

  /* Le rond du bouton est caché : la puce entière se choisit, et le clavier passe de l'une à l'autre. */
  .puce input {
    position: absolute;
    opacity: 0;
    pointer-events: none;
  }

  /* La bibliothèque d'icônes (45E) : un bouton sous les puces, au même retrait, et ce qu'il vient de faire dessous. */
  .bibliotheque {
    padding: 0 0 4px 38px;
  }

  .bibliotheque .bouton {
    gap: 7px;
    height: auto;
    min-height: 32px;
    padding: 3px 12px;
    font-size: 13px;
    text-align: left;
  }

  .bibliotheque .bouton :global(svg),
  .faite :global(svg) {
    flex: none;
  }

  .faite,
  .echec {
    margin: 6px 0 0;
    font-size: 13px;
    line-height: 18px;
    overflow-wrap: anywhere;
  }

  .faite {
    display: flex;
    align-items: flex-start;
    gap: 7px;
    color: var(--principale-texte);
  }

  .faite :global(svg) {
    margin-top: 2px;
  }

  .echec {
    color: var(--retard);
  }

  .note {
    margin: 10px 0 0;
    color: var(--texte-secondaire);
    font-size: 13px;
  }

  /* Un avertissement : il informe, il n'empêche rien. */
  .en-clair {
    margin: 12px 0 0;
    padding: 8px 10px;
    border-left: 2px solid var(--avertissement);
    border-radius: var(--rayon);
    background: var(--avertissement-fond);
    font-size: 13px;
  }

  dialog.large {
    width: min(720px, calc(100vw - 32px));
  }

  .configs {
    display: grid;
    grid-template-columns: minmax(180px, 220px) minmax(0, 1fr);
    gap: 12px;
    padding: 4px 0 4px 12px;
  }

  @media (max-width: 620px) {
    .configs {
      grid-template-columns: minmax(0, 1fr);
      padding-left: 0;
    }
  }

  .equipements {
    display: flex;
    flex-direction: column;
    gap: 2px;
    max-height: 260px;
    overflow-y: auto;
  }

  .equipements legend {
    margin-bottom: 4px;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .equipement-config {
    display: flex;
    align-items: center;
    gap: 8px;
    min-height: 30px;
    font-size: 13px;
    cursor: pointer;
  }

  .equipement-config .type {
    margin-left: auto;
    color: var(--texte-secondaire);
    font-size: 11px;
  }

  .apercu-config {
    display: flex;
    flex-direction: column;
    gap: 4px;
    min-width: 0;
  }

  .legende {
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .apercu-config pre {
    max-height: 260px;
    margin: 0;
    padding: 8px 10px;
    overflow: auto;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    background: var(--fond);
    font-family: var(--police-code);
    font-size: 11.5px;
    line-height: 1.45;
    white-space: pre;
  }

  .actions {
    display: flex;
    flex-wrap: wrap;
    justify-content: flex-end;
    gap: 8px;
    margin-top: 16px;
  }
</style>
