<script lang="ts">
  import ChevronLeft from "@lucide/svelte/icons/chevron-left";
  import ChevronRight from "@lucide/svelte/icons/chevron-right";
  import GripVertical from "@lucide/svelte/icons/grip-vertical";
  import { onMount, untrack } from "svelte";
  import { api } from "../../lib/api";
  import {
    type Annexes,
    type Bloc,
    type ChoixSection,
    type ConfigLue,
    compteDe,
    composerDossier,
    dateCourte,
    deplacerSection,
    type FeuilleApercu,
    type FicheLiee,
    FORMATS_DOSSIER,
    type FormatDossier,
    feuillesDeLApercu,
    NOMS_SECTIONS,
    nomDeVignette,
    type Reglages,
    SECTIONS_PAR_DEFAUT,
    type SensSchema,
    titreParDefaut,
  } from "../../lib/topologie/dossier";
  import type { Schema, Vue } from "../../lib/topologie/modele";
  import { AVIS_EXPORT_EN_CLAIR, coffreChiffre, svgAutonome } from "../../lib/topologie/sorties";

  // « Dossier technique… » (35A) : le contenu, dans l'ordre (à glisser, ou Alt+flèches), le format, et l'aperçu des
  // feuilles A4, sur papier blanc même en sombre, comme elles s'impriment. Rien n'est envoyé : le fichier est écrit là
  // où on le dit, ou la fenêtre « Imprimer » s'ouvre pour le PDF.
  let {
    schemaId,
    schema,
    vue,
    nombreFiches,
    onvalider,
    onfermer,
  }: {
    schemaId: string;
    schema: Schema;
    vue?: Vue | undefined;
    /** Les fiches qui citent le schéma, d'après la liste : leur texte ne se lit que si on les prend en annexe. */
    nombreFiches: number;
    onvalider: (reglages: Reglages, annexes: Annexes, format: FormatDossier, sens: SensSchema) => void;
    onfermer: () => void;
  } = $props();

  /** Sous cette largeur, l'aperçu passe sous les choix, une feuille à la fois. */
  const LARGEUR_ETROITE = 760;

  let dialogue: HTMLDialogElement;
  let titre = $state(untrack(() => titreParDefaut(schema)));
  let sousTitre = $state("");
  let auteur = $state("");
  let sections = $state<ChoixSection[]>(SECTIONS_PAR_DEFAUT.map((s) => ({ ...s })));
  let format = $state<FormatDossier>("pdf");
  let sens = $state<SensSchema>("paysage");
  let configs = $state<ConfigLue[]>([]);
  let fiches = $state<FicheLiee[]>([]);
  let fichesLues = false;
  let montree = $state(0);
  let chiffre = $state(false);
  let annonce = $state("");
  let largeur = $state(window.innerWidth);
  let glisse = $state<number | null>(null);
  let valide = false;
  const etroit = $derived(largeur < LARGEUR_ETROITE);
  const date = dateCourte(new Date());

  const annexes = $derived<Annexes>({ configs, fiches, nombreFiches });
  const reglages = $derived<Reglages>({ titre, sousTitre, auteur, date, sections });
  const pages = $derived(composerDossier(schema, reglages, annexes));
  const feuilles = $derived(feuillesDeLApercu(pages));
  const formatChoisi = $derived(FORMATS_DOSSIER.find((f) => f.valeur === format) ?? FORMATS_DOSSIER[0]);
  const avecSchema = $derived(sections.some((s) => s.cle === "schema" && s.coche));
  const rien = $derived(!sections.some((s) => s.coche));

  $effect(() => {
    // La feuille montrée reste dans le dossier quand il raccourcit.
    if (montree >= feuilles.length) montree = Math.max(0, feuilles.length - 1);
  });

  onMount(() => {
    dialogue.showModal();
    void coffreChiffre().then((reponse) => (chiffre = reponse));
    void lireConfigs();
    const suivre = () => (largeur = window.innerWidth);
    window.addEventListener("resize", suivre);
    return () => window.removeEventListener("resize", suivre);
  });

  /** Les configurations jointes de chaque équipement, la plus récente d'abord, avec leur texte. */
  async function lireConfigs() {
    const lues: ConfigLue[] = [];
    for (const e of schema.equipements) {
      try {
        for (const config of await api.configsEquipement(schemaId, e.id)) {
          lues.push({ equipement: e.id, config, texte: await api.lireConfig(schemaId, e.id, config.nom) });
        }
      } catch {
        // Une configuration illisible manque au dossier ; les autres y sont.
        annonce = "Une configuration jointe n'a pas pu être lue : elle manque au dossier.";
      }
    }
    configs = lues;
  }

  /** Les fiches liées ne se lisent que quand on les prend : leur texte va en annexe. */
  async function lireFiches() {
    if (fichesLues || nombreFiches === 0) return;
    fichesLues = true;
    try {
      fiches = await api.fichesDuSchema(schemaId);
    } catch {
      fichesLues = false;
      annonce = "Les fiches liées n'ont pas pu être lues.";
    }
  }

  function cocher(rang: number, coche: boolean) {
    sections = sections.map((s, i) => (i === rang ? { ...s, coche } : s));
    if (coche && sections[rang]?.cle === "fiches") void lireFiches();
  }

  /** Déplace une partie ; la page de garde reste en tête. */
  function deplacer(depuis: number, vers: number) {
    if (vers < 1 || depuis < 1 || vers >= sections.length) return;
    sections = deplacerSection(sections, depuis, vers);
    const partie = sections[vers];
    if (partie) annonce = `${NOMS_SECTIONS[partie.cle]} : place ${vers + 1} sur ${sections.length}.`;
  }

  function clavier(evenement: KeyboardEvent, rang: number) {
    if (!evenement.altKey || (evenement.key !== "ArrowUp" && evenement.key !== "ArrowDown")) return;
    evenement.preventDefault();
    const vers = evenement.key === "ArrowUp" ? rang - 1 : rang + 1;
    deplacer(rang, vers);
    // Le clavier suit la partie déplacée.
    requestAnimationFrame(() => document.getElementById(`partie-${sections[vers]?.cle ?? ""}`)?.focus());
  }

  function valider(evenement: SubmitEvent) {
    evenement.preventDefault();
    if (rien) return;
    valide = true;
    dialogue.close();
  }

  /** Une feuille de l'aperçu : ses blocs à leur taille relative (le papier se règle sur sa largeur). */
  const svgDe = (page: string) => svgAutonome(schema, vue, page);
  const total = $derived(feuilles.length);
  const feuilleMontree = $derived(feuilles[montree]);
  const resume = $derived(
    `${total} ${total > 1 ? "pages" : "page"} A4${avecSchema && format === "pdf" ? ` · les pages du schéma en ${sens}` : ""}`,
  );
</script>

{#snippet bloc(b: Bloc)}
  {#if b.genre === "titre"}
    {#if b.niveau === 1}<p class="b-titre1">{b.texte}</p>{:else if b.niveau === 2}<p class="b-titre2">{b.texte}</p>{:else}<p class="b-titre3">{b.texte}</p>{/if}
  {:else if b.genre === "texte"}
    <p class="b-texte" class:discret={b.discret}>{b.texte}</p>
  {:else if b.genre === "liste"}
    {#if b.numerotee}
      <ol class="b-liste">{#each b.elements as e, i (i)}<li>{e}</li>{/each}</ol>
    {:else}
      <ul class="b-liste">{#each b.elements as e, i (i)}<li>{e}</li>{/each}</ul>
    {/if}
  {:else if b.genre === "tableau"}
    <table class="b-tableau">
      <thead><tr>{#each b.entetes as e, i (i)}<th>{e}</th>{/each}</tr></thead>
      <tbody>
        {#each b.lignes as ligne, r (r)}<tr>{#each ligne as c, i (i)}<td>{c}</td>{/each}</tr>{/each}
      </tbody>
    </table>
  {:else if b.genre === "image"}
    <div class="b-image" class:tourne={format === "pdf" && sens === "paysage"}>{@html svgDe(b.page)}</div>
  {:else if b.genre === "code"}
    <pre class="b-code">{b.texte}</pre>
  {:else}
    <pre class="b-markdown">{b.texte}</pre>
  {/if}
{/snippet}

{#snippet feuille(f: FeuilleApercu, rang: number)}
  <div class="papier">
    {#if f.section !== "garde"}
      <p class="entete-feuille"><span>{titre || titreParDefaut(schema)}</span><span>{f.titre}</span></p>
    {/if}
    <div class="contenu-feuille" class:garde={f.section === "garde" && f.titre === "Garde"}>
      {#each f.blocs as b, i (i)}{@render bloc(b)}{/each}
    </div>
    <p class="pied-feuille"><span>{date}</span><span>page {rang + 1} sur {total}</span></p>
  </div>
{/snippet}

<dialog
  bind:this={dialogue}
  class:etroit
  aria-labelledby="titre-dossier"
  aria-describedby="schema-dossier"
  onclose={() => {
    if (valide) onvalider($state.snapshot(reglages), $state.snapshot(annexes), format, sens);
    onfermer();
  }}
>
  <form class="cadre" onsubmit={valider}>
    <div class="choix">
      <h2 id="titre-dossier">Dossier technique</h2>
      <p id="schema-dossier" class="sous-titre">de « {schema.titre} », tout le schéma</p>

      <label class="champ-libelle">
        <span>Titre</span>
        <input class="champ" bind:value={titre} maxlength="200" />
      </label>
      <div class="deux">
        <label class="champ-libelle">
          <span>Sous-titre</span>
          <input class="champ" bind:value={sousTitre} maxlength="200" placeholder="Épreuve, classe…" />
        </label>
        <label class="champ-libelle">
          <span>Auteur</span>
          <input class="champ" bind:value={auteur} maxlength="120" placeholder="Votre nom" />
        </label>
      </div>

      <h3 class="rubrique" id="titre-contenu">Contenu, dans cet ordre (à glisser)</h3>
      <p class="visuellement-cache" id="aide-contenu">Alt+flèche haut ou bas déplace la partie qui a le clavier.</p>
      <ul class="parties" aria-labelledby="titre-contenu" aria-describedby="aide-contenu">
        {#each sections as s, rang (s.cle)}
          {@const fixe = s.cle === "garde"}
          <li
            class="partie"
            class:glissee={glisse === rang}
            draggable={!fixe}
            ondragstart={(e) => {
              glisse = rang;
              e.dataTransfer?.setData("text/plain", s.cle);
            }}
            ondragover={(e) => {
              if (glisse !== null && !fixe) e.preventDefault();
            }}
            ondrop={(e) => {
              e.preventDefault();
              if (glisse !== null) deplacer(glisse, rang);
              glisse = null;
            }}
            ondragend={() => (glisse = null)}
          >
            <span class="poignee" class:invisible={fixe} aria-hidden="true"><GripVertical size={14} /></span>
            <label>
              <input
                id={`partie-${s.cle}`}
                type="checkbox"
                checked={s.coche}
                onchange={(e) => cocher(rang, e.currentTarget.checked)}
                onkeydown={(e) => clavier(e, rang)}
              />
              <span class="nom">{NOMS_SECTIONS[s.cle]}</span>
            </label>
            <span class="compte">{compteDe(s.cle, schema, annexes)}</span>
          </li>
        {/each}
      </ul>

      <h3 class="rubrique" id="titre-format">Format</h3>
      <div class="segments" role="radiogroup" aria-labelledby="titre-format">
        {#each FORMATS_DOSSIER as f (f.valeur)}
          <label class="segment">
            <input type="radio" name="format-dossier" value={f.valeur} bind:group={format} />
            {f.nom}
          </label>
        {/each}
      </div>
      {#if format === "pdf"}
        <div class="papier-choix">
          <label>
            <span>Papier</span>
            <select class="champ" aria-describedby="papier-a4"><option>A4</option></select>
          </label>
          <label>
            <span>Pages du schéma</span>
            <select class="champ" bind:value={sens}>
              <option value="paysage">Paysage</option>
              <option value="portrait">Portrait</option>
            </select>
          </label>
        </div>
        <p class="visuellement-cache" id="papier-a4">Le papier se change aussi dans la fenêtre « Imprimer ».</p>
      {/if}
      <p class="aide">{formatChoisi?.aide}</p>
      {#if chiffre}<p class="en-clair" role="note">{AVIS_EXPORT_EN_CLAIR}</p>{/if}
      <p class="visuellement-cache" aria-live="polite">{annonce}</p>
      {#if annonce && !annonce.includes("place")}<p class="aide" role="status">{annonce}</p>{/if}

      {#if !etroit}
        <div class="actions">
          <button type="button" class="bouton" onclick={() => dialogue.close()}>Annuler</button>
          <button type="submit" class="bouton principal" disabled={rien}>{formatChoisi?.action}</button>
        </div>
      {/if}
    </div>

    <section class="apercu" aria-label="Aperçu du dossier">
      <p class="titre-apercu"><strong>Aperçu</strong> <span>{resume}</span></p>
      {#if etroit}
        <div class="defile">
          <button
            type="button"
            class="bouton carre"
            aria-label="Feuille précédente"
            disabled={montree === 0}
            onclick={() => (montree = Math.max(0, montree - 1))}><ChevronLeft size={16} aria-hidden="true" /></button
          >
          <span aria-live="polite">{nomDeVignette(feuilles, montree)} · {montree + 1} sur {total}</span>
          <button
            type="button"
            class="bouton carre"
            aria-label="Feuille suivante"
            disabled={montree >= total - 1}
            onclick={() => (montree = Math.min(total - 1, montree + 1))}><ChevronRight size={16} aria-hidden="true" /></button
          >
        </div>
      {:else}
        <div class="vignettes" role="list" aria-label="Feuilles du dossier">
          {#each feuilles as f, rang (rang)}
            <div role="listitem">
              <button
                type="button"
                class="vignette"
                class:choisie={rang === montree}
                aria-label={`Feuille ${rang + 1} : ${nomDeVignette(feuilles, rang)}`}
                aria-current={rang === montree}
                onclick={() => (montree = rang)}
              >
                <span class="mini" aria-hidden="true">{@render feuille(f, rang)}</span>
                <span class="nom-vignette">{nomDeVignette(feuilles, rang)}</span>
              </button>
            </div>
          {/each}
        </div>
      {/if}
      {#if feuilleMontree}
        <div class="grande" aria-label={`Feuille ${montree + 1} sur ${total}`}>{@render feuille(feuilleMontree, montree)}</div>
      {:else}
        <p class="aide">Cochez au moins une partie.</p>
      {/if}
    </section>

    {#if etroit}
      <div class="actions bas">
        <button type="button" class="bouton" onclick={() => dialogue.close()}>Annuler</button>
        <button type="submit" class="bouton principal" disabled={rien}>{formatChoisi?.action}</button>
      </div>
    {/if}
  </form>
</dialog>

<style>
  dialog {
    width: min(1018px, calc(100vw - 32px));
    max-width: none;
    height: min(680px, calc(100vh - 32px));
    max-height: none;
    padding: 0;
    overflow: hidden;
    box-shadow: 0 16px 48px rgb(0 0 0 / 0.2);
  }

  dialog.etroit {
    width: calc(100vw - 16px);
    height: calc(100vh - 16px);
  }

  .cadre {
    display: grid;
    grid-template-columns: minmax(320px, 390px) minmax(0, 1fr);
    height: 100%;
  }

  .etroit .cadre {
    display: flex;
    flex-direction: column;
    overflow: auto;
  }

  .choix {
    display: flex;
    flex-direction: column;
    gap: 6px;
    min-height: 0;
    padding: 20px;
    overflow: auto;
  }

  .etroit .choix {
    flex: none;
    overflow: visible;
    padding: 16px;
  }

  h2 {
    font-size: 18px;
  }

  .sous-titre {
    margin: 0 0 8px;
    color: var(--texte-secondaire);
    font-size: 13px;
    overflow-wrap: anywhere;
  }

  .champ-libelle {
    display: grid;
    gap: 4px;
    min-width: 0;
    font-size: 13px;
    color: var(--texte-secondaire);
  }

  .champ-libelle input {
    width: 100%;
    min-height: 36px;
    color: var(--texte);
  }

  .deux {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(140px, 1fr));
    gap: 8px;
  }

  .rubrique {
    margin: 12px 0 2px;
    font-size: 12px;
    font-weight: 700;
    color: var(--texte-secondaire);
  }

  .parties {
    display: grid;
    margin: 0;
    padding: 0;
    list-style: none;
  }

  .partie {
    display: flex;
    align-items: center;
    gap: 6px;
    min-height: 30px;
    border-radius: var(--rayon);
  }

  .partie.glissee {
    opacity: 0.5;
  }

  .partie[draggable="true"] {
    cursor: grab;
  }

  .poignee {
    display: inline-flex;
    color: var(--texte-secondaire);
  }

  .poignee.invisible {
    visibility: hidden;
  }

  .partie label {
    display: flex;
    align-items: center;
    gap: 8px;
    flex: 1;
    min-width: 0;
    cursor: pointer;
  }

  .partie input {
    width: 16px;
    height: 16px;
    margin: 0;
    accent-color: var(--principale);
  }

  .partie .nom {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .partie:has(input:not(:checked)) .nom {
    color: var(--texte-secondaire);
  }

  .compte {
    flex: none;
    color: var(--texte-secondaire);
    font-size: 12px;
    font-variant-numeric: tabular-nums;
  }

  .segments {
    display: inline-flex;
    align-self: flex-start;
    gap: 2px;
    padding: 2px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
  }

  .segment {
    position: relative;
    display: inline-flex;
    align-items: center;
    min-height: 32px;
    padding: 0 12px;
    border-radius: 6px;
    font-size: 13px;
    cursor: pointer;
  }

  .segment:hover {
    background: var(--surface-2);
  }

  .segment:has(input:checked) {
    background: var(--navigation-active-fond);
    color: var(--navigation-active-texte);
    font-weight: 600;
  }

  .segment:has(input:focus-visible) {
    outline: 2px solid var(--focus);
    outline-offset: 1px;
  }

  .segment input {
    position: absolute;
    opacity: 0;
    pointer-events: none;
  }

  .papier-choix {
    display: flex;
    flex-wrap: wrap;
    gap: 8px 16px;
    margin-top: 8px;
  }

  .papier-choix label {
    display: flex;
    align-items: center;
    gap: 8px;
    font-size: 13px;
  }

  .aide {
    margin: 6px 0 0;
    color: var(--texte-secondaire);
    font-size: 12.5px;
  }

  .en-clair {
    margin: 8px 0 0;
    padding: 8px 10px;
    border-left: 2px solid var(--avertissement);
    border-radius: var(--rayon);
    background: var(--avertissement-fond);
    font-size: 13px;
  }

  /* Annuler et Enregistrer restent au bas de la colonne des choix, toujours visibles. */
  .actions {
    position: sticky;
    bottom: -20px;
    display: flex;
    flex-wrap: wrap;
    justify-content: flex-end;
    gap: 8px;
    margin: auto -20px -20px;
    padding: 12px 20px 20px;
    background: var(--surface);
  }

  /* En fenêtre étroite, Annuler et Enregistrer restent en bas, toujours visibles. */
  .actions.bas {
    position: sticky;
    bottom: 0;
    margin: 0;
    padding: 12px 16px;
    border-top: 1px solid var(--bordure);
    background: var(--surface);
  }

  .apercu {
    display: flex;
    flex-direction: column;
    gap: 10px;
    min-width: 0;
    min-height: 0;
    padding: 16px 20px;
    border-left: 1px solid var(--bordure);
    background: var(--surface-2);
    overflow: auto;
  }

  .etroit .apercu {
    flex: none;
    border-left: none;
    border-top: 1px solid var(--bordure);
    overflow: visible;
  }

  .titre-apercu {
    margin: 0;
    font-size: 13px;
  }

  .titre-apercu span {
    margin-left: 6px;
    color: var(--texte-secondaire);
  }

  .vignettes {
    display: flex;
    flex: none;
    gap: 8px;
    padding: 2px 2px 6px;
    overflow-x: auto;
    overflow-y: hidden;
  }

  .vignettes > div {
    flex: none;
  }

  .vignette {
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 4px;
    padding: 0;
    border: none;
    background: none;
    font-size: 11.5px;
    color: var(--texte-secondaire);
  }

  .vignette .mini {
    container-type: inline-size;
    display: block;
    width: 52px;
    border-radius: 2px;
    box-shadow: 0 0 0 1px var(--bordure);
    pointer-events: none;
  }

  .vignette.choisie .mini {
    box-shadow: 0 0 0 2px var(--principale);
  }

  .vignette.choisie .nom-vignette {
    color: var(--texte);
    font-weight: 700;
  }

  .defile {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 8px;
    font-size: 13px;
  }

  .grande {
    container-type: inline-size;
    width: min(100%, 352px);
    align-self: center;
    box-shadow: 0 1px 4px rgb(0 0 0 / 0.18);
  }

  /* Le papier : toujours clair, comme il s'imprime (couleurs du thème clair, envoyées par l'application). Tout se mesure
     sur sa largeur, si bien qu'une vignette est la même feuille en petit. */
  .papier {
    display: flex;
    flex-direction: column;
    aspect-ratio: 210 / 297;
    padding: 7cqw 7cqw 5cqw;
    overflow: hidden;
    background: var(--papier, #fff);
    color: var(--papier-texte, #1d2822);
    font-size: 2.2cqw;
    line-height: 1.35;
  }

  .entete-feuille,
  .pied-feuille {
    display: flex;
    justify-content: space-between;
    gap: 4cqw;
    margin: 0;
    color: var(--papier-secondaire, #4f5c54);
    font-size: 1.9cqw;
  }

  .entete-feuille {
    padding-bottom: 1.5cqw;
    border-bottom: 0.3cqw solid var(--papier-filet, #c9cfc6);
  }

  .pied-feuille {
    margin-top: auto;
    padding-top: 2cqw;
  }

  .contenu-feuille {
    flex: 1;
    min-height: 0;
    padding-top: 3cqw;
    overflow: hidden;
  }

  .contenu-feuille.garde {
    display: flex;
    flex-direction: column;
    justify-content: center;
    text-align: center;
  }

  .contenu-feuille :global(p) {
    margin: 0 0 1.5cqw;
  }

  .contenu-feuille :global(.b-titre1) {
    font-size: 6cqw;
    font-weight: 700;
    line-height: 1.15;
  }

  .contenu-feuille :global(.b-titre2) {
    font-size: 3.6cqw;
    font-weight: 700;
  }

  .contenu-feuille :global(.b-titre3) {
    margin-top: 2.5cqw;
    font-size: 2.6cqw;
    font-weight: 700;
  }

  .contenu-feuille :global(.discret) {
    color: var(--papier-secondaire, #4f5c54);
    font-style: italic;
  }

  .contenu-feuille :global(.b-liste) {
    margin: 0 0 1.5cqw;
    padding-left: 4cqw;
  }

  .contenu-feuille :global(.b-tableau) {
    width: 100%;
    margin-bottom: 2cqw;
    border-collapse: collapse;
    font-size: 1.9cqw;
  }

  .contenu-feuille :global(.b-tableau th) {
    border-bottom: 0.3cqw solid var(--papier-texte, #1d2822);
    text-align: left;
    font-weight: 700;
  }

  .contenu-feuille :global(.b-tableau td) {
    border-bottom: 0.2cqw solid var(--papier-filet, #c9cfc6);
    overflow-wrap: anywhere;
  }

  .contenu-feuille :global(.b-tableau th),
  .contenu-feuille :global(.b-tableau td) {
    padding: 0.8cqw 1cqw 0.8cqw 0;
    vertical-align: top;
  }

  .contenu-feuille :global(.b-code),
  .contenu-feuille :global(.b-markdown) {
    margin: 0 0 2cqw;
    padding: 1.5cqw;
    background: var(--papier-fond-2, #f1f3ef);
    font-family: var(--police-code);
    font-size: 1.7cqw;
    white-space: pre-wrap;
    overflow-wrap: anywhere;
  }

  .contenu-feuille :global(.b-markdown) {
    font-family: inherit;
    background: none;
    padding: 0;
  }

  .contenu-feuille :global(.b-image) {
    display: flex;
    align-items: center;
    justify-content: center;
    height: 78cqw;
  }

  .contenu-feuille :global(.b-image svg) {
    max-width: 100%;
    max-height: 100%;
    width: auto;
    height: auto;
  }

  /* En paysage, le schéma tourne d'un quart de tour sur la feuille, comme il s'imprimera. */
  .contenu-feuille :global(.b-image.tourne) {
    height: 120cqw;
  }

  .contenu-feuille :global(.b-image.tourne svg) {
    max-width: 120cqw;
    max-height: 86cqw;
    transform: rotate(90deg);
  }

  @media (prefers-reduced-motion: no-preference) {
    .vignette .mini {
      transition: box-shadow var(--duree);
    }
  }
</style>
