<script lang="ts">
  import { onMount } from "svelte";
  import { apercuSchema } from "../../lib/topologie/apercu";
  import { definition, TYPES } from "../../lib/topologie/catalogue";
  import { coteDe, couleurDuType } from "../../lib/topologie/dessin";
  import { ecouterImages } from "../../lib/topologie/images";
  import { illustration } from "../../lib/topologie/illustrations";
  import { bilanImport, type CompteRendu, remarquesImport } from "../../lib/topologie/importation";
  import type { Schema } from "../../lib/topologie/modele";
  import { pageDeLElement, pagesDe } from "../../lib/topologie/pages";
  import { appliquerChoix } from "../../lib/topologie/visio";

  // « Avant de garder » (29E, 37B) : ce qui entre, et ce qu'il vaut la peine de regarder. « Annuler l'import » ne
  // garde rien ; « Garder » le garde ; « Les montrer » (draw.io) le garde et choisit, sur le plan, les formes posées en
  // « Générique ». Un fichier Visio a de plus le tableau de ses formes inconnues, chacune à faire devenir un type (son
  // nom en propose un), et « Les montrer sur le plan » : la page telle qu'importée, ses formes inconnues entourées.
  let {
    titre,
    compteRendu,
    schema = null,
    onannuler,
    ongarder,
    onmontrer,
  }: {
    titre: string;
    compteRendu: CompteRendu;
    /** Le schéma importé, pour montrer ses pages (Visio). */
    schema?: Schema | null;
    onannuler: () => void;
    /** Garder : les types choisis pour les formes inconnues (nom de la forme vers type), et s'il faut les retenir. */
    ongarder: (choix: Map<string, string>, retenir: boolean) => void;
    /** Choisir les formes inconnues sur le plan ; sans lui, le lien n'est pas proposé. */
    onmontrer?: () => void;
  } = $props();

  let dialogue: HTMLDialogElement;
  /** Ce que la fenêtre fait en se fermant : Échap annule, comme le bouton. */
  let issue: "annuler" | "garder" | "montrer" = "annuler";
  const visio = $derived(compteRendu.visio);
  const bilan = $derived(bilanImport(compteRendu));
  const remarques = $derived(remarquesImport(compteRendu));
  const inconnues = $derived(visio?.inconnues ?? []);
  const surLePlan = $derived(inconnues.reduce((n, f) => n + f.ids.length, 0));
  const types = [...TYPES].sort((a, b) => a.nom.localeCompare(b.nom, "fr"));

  /** Le type choisi pour chaque forme inconnue (d'abord celui posé). */
  let choix = $state<Record<string, string>>({});
  let retenir = $state(false);
  const typeDe = (nom: string, defaut: string) => choix[nom] ?? defaut;

  /** « Les montrer sur le plan » : la page montrée, ses formes inconnues entourées et numérotées. */
  let montrees = $state(false);
  let pageMontree = $state("");
  let lues = $state(0);
  onMount(() => ecouterImages(() => lues++));

  const apercu = $derived.by(() => {
    void lues;
    if (!montrees || !schema) return { svg: "", ici: 0 };
    const copie = JSON.parse(JSON.stringify(schema)) as Schema;
    appliquerChoix(copie, inconnues, new Map(Object.entries(choix)));
    const page = pageMontree || pagesDe(copie)[0]?.id || "";
    const ici = copie.equipements.filter((e) => inconnues.some((f) => f.ids.includes(e.id)) && pageDeLElement(copie, e) === page);
    const svg = apercuSchema(copie, undefined, false, page || undefined);
    // Les formes inconnues de la page, entourées d'un cercle orangé et numérotées dans l'ordre du tableau.
    const ordre = inconnues.flatMap((f) => f.ids);
    const cercles = ici
      .map((e) => {
        const r = coteDe(e) / 2 + 12;
        const n = ordre.indexOf(e.id) + 1;
        return `<g class="inconnue"><circle cx="${e.position.x}" cy="${e.position.y}" r="${r}" fill="none" stroke="var(--avertissement)" stroke-width="2.5" stroke-dasharray="5 4"/><circle cx="${e.position.x + r * 0.72}" cy="${e.position.y - r * 0.72}" r="11" fill="var(--avertissement)"/><text x="${e.position.x + r * 0.72}" y="${e.position.y - r * 0.72 + 4}" text-anchor="middle" font-size="12" font-weight="700" fill="var(--surface)">${n}</text></g>`;
      })
      .join("");
    return { svg: svg.replace(/<\/svg>\s*$/, `${cercles}</svg>`), ici: ici.length };
  });
  const pages = $derived(schema ? pagesDe(schema) : []);
  const compteDeLaPage = (page: string) => (schema ? schema.equipements.filter((e) => pageDeLElement(schema, e) === page).length : 0);

  onMount(() => dialogue.showModal());

  function fermer(choisie: typeof issue) {
    issue = choisie;
    dialogue.close();
  }

  function montrer() {
    // La première page qui a une forme inconnue.
    const premiere = schema ? schema.equipements.find((e) => inconnues.some((f) => f.ids.includes(e.id))) : undefined;
    pageMontree = premiere && schema ? pageDeLElement(schema, premiere) : "";
    montrees = true;
  }

  const id = $props.id();
</script>

<dialog
  bind:this={dialogue}
  class="compte-rendu-import"
  class:visio={visio !== undefined}
  aria-labelledby="titre-compte-rendu"
  aria-describedby="schema-compte-rendu"
  onclose={() => {
    if (issue === "garder") ongarder(new Map(Object.entries(choix).filter(([nom, type]) => inconnues.find((f) => f.nom === nom)?.type !== type)), retenir);
    else if (issue === "montrer") onmontrer?.();
    else onannuler();
  }}
>
  {#if montrees && schema}
    <!-- « Les montrer sur le plan » : la page telle qu'importée, pas encore gardée. -->
    <header class="entete-apercu">
      <h2 id="titre-compte-rendu">{pages.find((p) => p.id === pageMontree)?.nom ?? titre}</h2>
      <p id="schema-compte-rendu" class="schema">
        {apercu.ici === 0 ? "Aucune forme inconnue ici" : apercu.ici > 1 ? `${apercu.ici} formes inconnues ici, entourées` : "1 forme inconnue ici, entourée"}
      </p>
      <!-- svelte-ignore a11y_autofocus -->
      <button type="button" class="bouton" autofocus onclick={() => (montrees = false)}>Revenir au compte rendu</button>
    </header>
    <figure class="apercu" aria-label="La page {pages.find((p) => p.id === pageMontree)?.nom ?? ''}, telle qu'importée">
      {@html apercu.svg}
    </figure>
    <div class="pages-apercu" role="tablist" aria-label="Pages importées">
      {#each pages as p (p.id)}
        <button type="button" role="tab" aria-selected={p.id === pageMontree} onclick={() => (pageMontree = p.id)}>{p.nom} <span class="compte">{compteDeLaPage(p.id)}</span></button>
      {/each}
      <span class="pas-garde">importé, pas encore gardé</span>
    </div>
  {:else}
    <h2 id="titre-compte-rendu">Avant de garder</h2>
    <p id="schema-compte-rendu" class="schema">
      {#if visio}
        « {visio.fichier} » · {visio.nomsPages.length > 1 ? `${visio.nomsPages.length} pages : ${visio.nomsPages.join(", ")}` : `1 page : ${visio.nomsPages[0] ?? ""}`}
      {:else}
        « {titre} »
      {/if}
    </p>
    <h3>Ce qui entre</h3>
    <ul class="bilan">
      {#each bilan as ligne (ligne)}<li>{ligne}</li>{/each}
    </ul>
    {#if inconnues.length > 0}
      <div class="entete-choix">
        <h3 id="choisir-{id}">À choisir : {inconnues.length > 1 ? `${inconnues.length} formes inconnues` : "1 forme inconnue"}, {surLePlan} sur le plan</h3>
        {#if schema}<button type="button" class="lien-texte" onclick={montrer}>Les montrer sur le plan</button>{/if}
      </div>
      <table class="inconnues" aria-labelledby="choisir-{id}">
        <thead>
          <tr><th scope="col">Nom de la forme dans Visio</th><th scope="col" class="nombre">Sur le plan</th><th scope="col">Devient</th><th scope="col"><span class="visuellement-cache">D'où vient le type</span></th></tr>
        </thead>
        <tbody>
          {#each inconnues as f, rang (f.nom)}
            {@const type = typeDe(f.nom, f.type)}
            {@const origine = f.retenu && type === f.type ? "retenu" : f.mot && type === f.type ? `proposé : « ${f.mot} »` : ""}
            <tr class:proposee={origine !== ""}>
              <th scope="row" class="nom-forme">{f.nom}</th>
              <td class="nombre">{f.ids.length}</td>
              <td class="devient">
                <span class="icone" aria-hidden="true"><svg width="20" height="20" viewBox="0 0 64 64">{@html illustration(definition(type).icone, couleurDuType(type))}</svg></span>
                <select
                  class="champ"
                  aria-label="{f.nom}, {f.ids.length} sur le plan, devient"
                  aria-describedby={origine ? `origine-${id}-${rang}` : undefined}
                  value={type}
                  onchange={(e) => (choix = { ...choix, [f.nom]: e.currentTarget.value })}
                >
                  {#each types as t (t.type)}<option value={t.type}>{t.nom}</option>{/each}
                </select>
              </td>
              <td class="origine" id="origine-{id}-{rang}">{origine}</td>
            </tr>
          {/each}
        </tbody>
      </table>
      <label class="retenir"><input type="checkbox" bind:checked={retenir} /> Retenir ces choix pour les prochains imports Visio</label>
    {/if}
    {#if remarques.length > 0}
      <h3>À regarder</h3>
      <ul class="remarques">
        {#each remarques as remarque (remarque.texte)}
          <li>
            {remarque.texte}{#if remarque.montrer && onmontrer}{" · "}<button type="button" class="lien-texte" onclick={() => fermer("montrer")}>Les montrer</button>{/if}
          </li>
        {/each}
      </ul>
    {/if}
    <div class="actions">
      <button type="button" class="bouton" onclick={() => fermer("annuler")}>Annuler l'import</button>
      <!-- svelte-ignore a11y_autofocus -->
      <button type="button" class="bouton principal" autofocus onclick={() => fermer("garder")}>Garder</button>
    </div>
  {/if}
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

  /* Un fichier Visio a son tableau : la fenêtre s'élargit, sans dépasser la fenêtre de kyfRev. */
  dialog.visio {
    width: min(620px, calc(100vw - 32px));
  }

  dialog::backdrop {
    background: var(--voile);
  }

  h2 {
    font-size: 18px;
  }

  h3 {
    margin: 16px 0 6px;
    font-size: 14px;
  }

  .schema {
    margin: 4px 0 12px;
    color: var(--texte-secondaire);
    overflow-wrap: anywhere;
  }

  ul {
    display: grid;
    gap: 4px;
    margin: 0;
    padding-left: 20px;
  }

  .remarques {
    padding: 8px 10px 8px 28px;
    border-left: 2px solid var(--avertissement);
    border-radius: var(--rayon);
    background: var(--avertissement-fond);
    font-size: 13px;
  }

  li {
    overflow-wrap: anywhere;
  }

  .lien-texte {
    padding: 0;
    border: none;
    background: none;
    color: var(--lien);
    font: inherit;
    font-weight: 600;
    text-decoration: underline;
    cursor: pointer;
  }

  .entete-choix {
    display: flex;
    flex-wrap: wrap;
    align-items: baseline;
    justify-content: space-between;
    gap: 4px 12px;
  }

  .entete-choix .lien-texte {
    font-size: 13px;
  }

  .inconnues {
    width: 100%;
    border-collapse: collapse;
    font-size: 13px;
  }

  .inconnues th,
  .inconnues td {
    padding: 6px;
    border-bottom: 1px solid var(--bordure);
    text-align: left;
    vertical-align: middle;
  }

  .inconnues thead th {
    color: var(--texte-secondaire);
    font-size: 12px;
    font-weight: 600;
  }

  .inconnues .nom-forme {
    font-weight: 400;
    overflow-wrap: anywhere;
  }

  .inconnues tr.proposee {
    background: var(--surface-2);
  }

  .nombre {
    text-align: center;
    white-space: nowrap;
  }

  .devient {
    display: flex;
    align-items: center;
    gap: 6px;
  }

  .devient .champ {
    min-width: 0;
    max-width: 180px;
    height: 30px;
    font-size: 13px;
  }

  .icone {
    display: inline-grid;
    flex: none;
  }

  .origine {
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .retenir {
    display: flex;
    align-items: center;
    gap: 8px;
    margin-top: 10px;
    font-size: 13px;
  }

  .retenir input {
    width: 16px;
    height: 16px;
    margin: 0;
    accent-color: var(--principale);
  }

  .actions {
    display: flex;
    flex-wrap: wrap;
    justify-content: flex-end;
    gap: 8px;
    margin-top: 16px;
  }

  /* « Les montrer sur le plan » : la page telle qu'importée. */
  .entete-apercu {
    display: grid;
    grid-template-columns: minmax(0, 1fr) auto;
    align-items: center;
    gap: 0 12px;
  }

  .entete-apercu h2 {
    grid-column: 1;
  }

  .entete-apercu .schema {
    grid-column: 1;
    margin: 0;
  }

  .entete-apercu .bouton {
    grid-row: 1 / span 2;
    grid-column: 2;
  }

  .apercu {
    margin: 12px 0;
    padding: 8px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    background: var(--fond);
  }

  .apercu :global(svg) {
    display: block;
    width: 100%;
    height: auto;
    max-height: calc(100vh - 260px);
  }

  .pages-apercu {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 6px;
    font-size: 13px;
  }

  .pages-apercu button {
    min-height: 30px;
    padding: 0 10px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    background: var(--surface);
    color: var(--texte);
  }

  .pages-apercu button[aria-selected="true"] {
    border-color: var(--principale);
    background: var(--navigation-active-fond);
    color: var(--navigation-active-texte);
    font-weight: 600;
  }

  .compte {
    color: var(--texte-secondaire);
    font-size: 11px;
  }

  .pages-apercu button[aria-selected="true"] .compte {
    color: inherit;
  }

  .pas-garde {
    margin-left: auto;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  /* Fenêtre étroite (37D) : le compte rendu prend toute la hauteur ; chaque forme inconnue passe sur deux lignes. */
  @media (max-width: 620px) {
    dialog,
    dialog.visio {
      width: calc(100vw - 16px);
      max-height: calc(100vh - 16px);
      padding: 16px;
    }

    .inconnues thead {
      position: absolute;
      width: 1px;
      height: 1px;
      overflow: hidden;
      clip-path: inset(50%);
    }

    .inconnues tr {
      display: grid;
      grid-template-columns: minmax(0, 1fr) auto;
      padding: 6px 0;
      border-bottom: 1px solid var(--bordure);
    }

    .inconnues th,
    .inconnues td {
      padding: 2px 6px;
      border: none;
    }

    .inconnues .devient {
      grid-column: 1 / -1;
    }

    .inconnues .devient .champ {
      max-width: none;
      flex: 1 1 auto;
    }

    .inconnues .origine {
      grid-column: 1 / -1;
    }
  }
</style>
