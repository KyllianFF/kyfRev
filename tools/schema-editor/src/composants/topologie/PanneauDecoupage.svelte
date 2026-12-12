<script lang="ts">
  import { NOM_VUE_D_ENSEMBLE, proposerDecoupage, type RoleDePage } from "../../lib/topologie/decoupage";
  import type { ChoixDeDecoupage } from "../../lib/topologie/decouper";
  import type { Schema } from "../../lib/topologie/modele";
  import { NOM_PAGE_MAX } from "../../lib/topologie/pages";

  // Le volet « Découper en pages » (rangée 52F) : une proposition de pages par rôle pour la page montrée. On coche, on
  // renomme, puis « Créer » : la page d'origine reste, en vue d'ensemble. Rien n'est écrit avant.
  let {
    schema,
    page,
    fige,
    oncreer,
    onfermer,
  }: {
    schema: Schema;
    page: string;
    /** Un schéma qui ne se modifie pas : la proposition se lit, sans se créer. */
    fige: boolean;
    oncreer: (choix: ChoixDeDecoupage) => void;
    onfermer: () => void;
  } = $props();

  /** Combien de points une vignette montre au plus : au-delà, elle ne dit plus rien. */
  const POINTS_MAX = 24;

  const proposition = $derived(proposerDecoupage(schema, page));
  /** Ce qui a été renommé ou décoché ici, par rôle : la proposition peut changer dessous sans l'oublier. */
  let noms = $state<Partial<Record<RoleDePage | "ensemble", string>>>({});
  let decochees = $state<RoleDePage[]>([]);
  const retenues = $derived(proposition.pages.filter((p) => !decochees.includes(p.role)));
  const pluriel = (n: number, mot: string) => `${n} ${mot}${n > 1 ? "s" : ""}`;
  const points = (n: number) => Array.from({ length: Math.min(n, POINTS_MAX) }, (_, k) => k);

  function cocher(role: RoleDePage, cochee: boolean) {
    decochees = cochee ? decochees.filter((r) => r !== role) : [...decochees, role];
  }

  function creer() {
    oncreer({
      vueDEnsemble: noms.ensemble ?? NOM_VUE_D_ENSEMBLE,
      pages: retenues.map((p) => ({ nom: (noms[p.role] ?? "").trim() || p.nom, equipements: p.equipements })),
    });
  }
</script>

<div class="panneau" data-decoupage>
  <header>
    <h3 class="titre">Découper en pages</h3>
    <button type="button" class="bouton petit discret" data-geste="fermer-decoupage" title="Fermer sans rien créer" onclick={onfermer}>Fermer</button>
  </header>

  <div class="defile">
    {#if proposition.pages.length === 0}
      <p class="aide" data-proposition="aucune" role="status">
        La page « {proposition.nom} » a {pluriel(proposition.equipements, "équipement")} et {pluriel(proposition.cables, "câble")}. Rien à découper : il faut au moins deux rôles
        (cœur et accès, serveurs, virtualisation, postes) de deux équipements chacun.
      </p>
    {:else}
      <p class="aide" data-proposition={proposition.pages.length}>
        La page « {proposition.nom} » a {pluriel(proposition.equipements, "équipement")} et {pluriel(proposition.cables, "câble")}. Proposition, d'après les rôles :
      </p>
      <ul class="pages">
        <li data-page="ensemble">
          <input type="checkbox" checked disabled aria-label="La page d'aujourd'hui reste" />
          <span class="vignette" aria-hidden="true">{#each points(proposition.equipements) as k (k)}<i></i>{/each}</span>
          <div class="texte">
            <input
              type="text"
              class="nom"
              aria-label="Nom de la page d'aujourd'hui"
              maxlength={NOM_PAGE_MAX}
              value={noms.ensemble ?? NOM_VUE_D_ENSEMBLE}
              oninput={(e) => (noms.ensemble = e.currentTarget.value)}
            />
            <small>La page d'aujourd'hui, laissée telle quelle.</small>
          </div>
        </li>
        {#each proposition.pages as p (p.role)}
          {@const cochee = !decochees.includes(p.role)}
          <li data-page={p.role} class:laissee={!cochee}>
            <input type="checkbox" checked={cochee} aria-label="Créer la page {noms[p.role] ?? p.nom}" onchange={(e) => cocher(p.role, e.currentTarget.checked)} />
            <span class="vignette" aria-hidden="true">{#each points(p.equipements.length) as k (k)}<i></i>{/each}</span>
            <div class="texte">
              <input
                type="text"
                class="nom"
                aria-label="Nom de la page {p.nom}"
                maxlength={NOM_PAGE_MAX}
                disabled={!cochee}
                value={noms[p.role] ?? p.nom}
                oninput={(e) => (noms[p.role] = e.currentTarget.value)}
              />
              <small>{p.quoi}</small>
            </div>
          </li>
        {/each}
      </ul>
    {/if}
  </div>

  <div class="gestes">
    {#if proposition.pages.length > 0}
      <button type="button" class="bouton principal" data-geste="creer-pages" disabled={fige || retenues.length === 0} onclick={creer}>
        {retenues.length === 0 ? "Créer" : `Créer ${pluriel(retenues.length, "page")}`}
      </button>
    {/if}
    <button type="button" class="bouton" data-geste="annuler-decoupage" onclick={onfermer}>Annuler</button>
  </div>

  <footer>
    <p class="aide">
      Un câble entre deux pages devient un renvoi à chaque bout ; ceux d'un même équipement vers une même page partagent le leur. Un seul Ctrl+Z retire les pages créées. Renommer une page se fait ici ou sur l'onglet.
    </p>
  </footer>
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
    align-items: center;
    gap: 8px;
  }

  .titre {
    flex: 1 1 auto;
    min-width: 0;
    margin: 0;
    font-size: 15px;
    font-weight: 700;
  }

  .bouton.petit {
    min-height: 28px;
    padding: 2px 10px;
    font-size: 12px;
  }

  .defile {
    display: flex;
    flex: 0 1 auto;
    flex-direction: column;
    gap: 10px;
    min-height: 0;
    overflow-y: auto;
  }

  .aide {
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 13px;
    line-height: 18px;
    overflow-wrap: anywhere;
  }

  .pages {
    display: flex;
    flex-direction: column;
    margin: 0;
    padding: 0;
    list-style: none;
  }

  .pages li {
    display: grid;
    grid-template-columns: auto 44px minmax(0, 1fr);
    align-items: center;
    gap: 10px;
    padding: 8px 0;
    border-bottom: 1px solid var(--bordure);
  }

  .pages li > input {
    width: 16px;
    height: 16px;
    margin: 0;
    accent-color: var(--principale);
  }

  /* La mini-vignette : un point par équipement de la page. */
  .vignette {
    display: flex;
    flex-wrap: wrap;
    align-content: center;
    gap: 2px;
    width: 44px;
    min-height: 32px;
    padding: 4px;
    border: 1px solid var(--bordure);
    border-radius: 4px;
    background: var(--surface-2);
  }

  .vignette i {
    width: 4px;
    height: 4px;
    border-radius: 50%;
    background: var(--principale);
  }

  .laissee .vignette i {
    background: var(--texte-secondaire);
  }

  .texte {
    display: flex;
    flex-direction: column;
    gap: 2px;
    min-width: 0;
  }

  .nom {
    min-width: 0;
    margin-left: -5px;
    padding: 2px 4px;
    border: 1px solid transparent;
    border-radius: 4px;
    background: none;
    color: var(--texte);
    font: inherit;
    font-size: 13px;
    font-weight: 700;
    text-overflow: ellipsis;
  }

  .nom:hover:not(:disabled) {
    border-color: var(--bordure);
  }

  .nom:focus-visible {
    border-color: var(--bordure);
    background: var(--surface);
    outline: 2px solid var(--focus);
    outline-offset: 1px;
  }

  .nom:disabled {
    color: var(--texte-secondaire);
  }

  small {
    color: var(--texte-secondaire);
    font-size: 12px;
    overflow-wrap: anywhere;
  }

  .gestes {
    display: flex;
    flex: none;
    flex-wrap: wrap;
    gap: 8px;
  }

  footer {
    flex: none;
    padding-top: 8px;
    border-top: 1px solid var(--bordure);
  }

  footer .aide {
    font-size: 12px;
  }
</style>
