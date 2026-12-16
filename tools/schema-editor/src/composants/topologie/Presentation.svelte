<script lang="ts">
  import ChevronLeft from "@lucide/svelte/icons/chevron-left";
  import ChevronRight from "@lucide/svelte/icons/chevron-right";
  import Maximize from "@lucide/svelte/icons/maximize";
  import ZoomIn from "@lucide/svelte/icons/zoom-in";
  import ZoomOut from "@lucide/svelte/icons/zoom-out";
  import type { Cartouche } from "../../lib/topologie/dessin";
  import { LEGENDE_CERCLE, type Legende, type VuePresentee, VUES_PRESENTEES } from "../../lib/topologie/presentation";

  // Ce que le mode présentation (53B) pose sur le plan : le cartouche en haut à droite, la légende à la demande (L), une
  // bulle pour l'équipement ou le point de revue cliqué, et la pilule du bas (vues, zoom, quitter). Rien ne s'y modifie.
  let {
    cartouche,
    legende,
    vue,
    vues = true,
    pages = null,
    onpage,
    zoom,
    bulle,
    menu,
    onvue,
    onzoomer,
    onreelle,
    onajuster,
    onsimuler,
    onfermerMenu,
    onquitter,
    trafic = false,
    ontrafic,
  }: {
    cartouche: Cartouche;
    /** La légende de la page, quand elle est montrée ; rien sinon. */
    legende: Legende | null;
    vue: VuePresentee;
    /** Le mode simplifié n'a qu'une vue : la pilule ne propose pas d'en changer. */
    vues?: boolean;
    /** Les pages du schéma, quand il en a plusieurs : la bascule de la pilule passe de l'une à l'autre, comme ← et →. */
    pages?: { nom: string; rang: number; total: number } | null;
    onpage?: (sens: -1 | 1) => void;
    zoom: number;
    /** Ce qu'un clic vient d'ouvrir, à cet endroit du plan (en pixels, depuis son coin). */
    bulle: { titre: string; lignes: string[]; x: number; y: number } | null;
    /** Le clic droit sur un équipement : « Simuler une panne ». */
    menu: { nom: string; x: number; y: number } | null;
    onvue: (vue: VuePresentee) => void;
    onzoomer: (facteur: number) => void;
    onreelle: () => void;
    onajuster: () => void;
    onsimuler: () => void;
    onfermerMenu: () => void;
    onquitter: () => void;
    /** « Trafic » (58C) : les chemins vers l'extérieur et leurs secours, sur le plan présenté. */
    trafic?: boolean;
    ontrafic?: () => void;
  } = $props();

  const cases = $derived([
    ["Page", cartouche.page],
    ["Date", cartouche.date],
    ["Révision", cartouche.revision ? String(cartouche.revision) : "—"],
    ...(cartouche.etabliPar ? [["Établi par", cartouche.etabliPar]] : []),
  ] as [string, string][]);
</script>

<div class="cartouche" data-presentation="cartouche">
  <div class="titres">
    <b>{cartouche.titre}</b>
    <span>{cartouche.sousTitre}</span>
  </div>
  {#each cases as [nom, valeur] (nom)}
    <div class="case">
      <span>{nom}</span>
      <b>{valeur}</b>
    </div>
  {/each}
</div>

{#if legende}
  <div class="legende" data-presentation="legende" role="note" aria-label="Légende de la page">
    <b class="titre">Légende</b>
    {#each legende.familles as f (f.nom)}
      <span class="ligne"><span class="pave" style:background={f.couleur}></span>{f.nom}</span>
    {/each}
    {#each legende.traits as t (t.nom)}
      <span class="ligne">
        <svg width="40" height="10" viewBox="0 0 40 10" aria-hidden="true">
          <path d="M1 5H39" fill="none" stroke={t.couleur} stroke-width={Math.max(2, t.epaisseur)} stroke-dasharray={t.tirets} stroke-linecap="round" />
        </svg>
        {t.nom}
      </span>
    {/each}
    {#if legende.cercle}
      <span class="ligne">
        <svg width="40" height="10" viewBox="0 0 40 10" aria-hidden="true">
          <path d="M1 5H39" class="neutre" />
          <ellipse cx="20" cy="5" rx="4" ry="4.5" class="neutre" />
        </svg>
        {LEGENDE_CERCLE}
      </span>
    {/if}
    {#if legende.familles.length + legende.traits.length === 0}<span class="ligne">Cette page ne montre rien à légender.</span>{/if}
  </div>
{/if}

{#if bulle}
  <div class="bulle" data-presentation="bulle" role="status" style:left="{bulle.x}px" style:top="{bulle.y}px">
    <b>{bulle.titre}</b>
    {#each bulle.lignes as ligne (ligne)}<span>{ligne}</span>{/each}
  </div>
{/if}

{#if menu}
  <!-- svelte-ignore a11y_no_static_element_interactions : le voile ne fait que fermer le menu, qu'Échap ferme aussi -->
  <div class="voile" onpointerdown={onfermerMenu}></div>
  <div class="menu" role="menu" aria-label="Actions sur {menu.nom}" data-presentation="menu" style:left="{menu.x}px" style:top="{menu.y}px">
    <!-- svelte-ignore a11y_autofocus : le menu vient d'être demandé, il prend le clavier -->
    <button type="button" role="menuitem" autofocus onclick={onsimuler}>Simuler une panne</button>
  </div>
{/if}

<div class="pilule" role="toolbar" aria-label="Présentation" data-presentation="pilule">
  {#if pages && pages.total > 1}
    <div class="bascule" role="group" aria-label="Page" data-presentation="pages">
      <button type="button" class="carre" aria-label="Page précédente" title="Page précédente (←)" disabled={pages.rang <= 1} onclick={() => onpage?.(-1)}><ChevronLeft size={16} aria-hidden="true" /></button>
      <span class="page" aria-live="polite" title={pages.nom}><span class="nom-page">{pages.nom}</span><span class="rang">{pages.rang} / {pages.total}</span></span>
      <button type="button" class="carre" aria-label="Page suivante" title="Page suivante (→)" disabled={pages.rang >= pages.total} onclick={() => onpage?.(1)}><ChevronRight size={16} aria-hidden="true" /></button>
    </div>
    <span class="filet" aria-hidden="true"></span>
  {/if}
  {#if vues}
    <div class="vues" role="group" aria-label="Vue">
      {#each VUES_PRESENTEES as v (v.id)}
        <button type="button" aria-pressed={vue === v.id} data-vue={v.id} onclick={() => onvue(v.id)}>{v.nom}</button>
      {/each}
    </div>
    <select class="vue-liste" aria-label="Vue" value={vue} onchange={(e) => onvue(e.currentTarget.value as VuePresentee)}>
      {#each VUES_PRESENTEES as v (v.id)}<option value={v.id}>{v.nom}</option>{/each}
    </select>
    <span class="filet" aria-hidden="true"></span>
  {/if}
  <button type="button" class="carre" aria-label="Zoom arrière" title="Zoom arrière (−)" onclick={() => onzoomer(0.8)}><ZoomOut size={16} aria-hidden="true" /></button>
  <button type="button" class="niveau" aria-label="Zoom {Math.round(zoom * 100)} % : revenir à la taille réelle" title="Taille réelle (1)" onclick={onreelle}>{Math.round(zoom * 100)} %</button>
  <button type="button" class="carre" aria-label="Zoom avant" title="Zoom avant (+)" onclick={() => onzoomer(1.25)}><ZoomIn size={16} aria-hidden="true" /></button>
  <button type="button" class="carre" aria-label="Tout voir" title="Ajuster : tout voir (0)" onclick={onajuster}><Maximize size={16} aria-hidden="true" /></button>
  {#if ontrafic}
    <span class="filet" aria-hidden="true"></span>
    <button type="button" aria-pressed={trafic} data-geste="trafic" title="Montrer par où passe le trafic (T)" onclick={ontrafic}>Trafic</button>
  {/if}
  <span class="filet" aria-hidden="true"></span>
  <button type="button" data-geste="quitter-presentation" title="Quitter la présentation (Échap, ou F)" onclick={onquitter}>Quitter <kbd>Échap</kbd></button>
</div>

<style>
  .cartouche,
  .legende,
  .bulle,
  .menu,
  .pilule {
    position: absolute;
    z-index: 4;
    border: 1px solid var(--bordure);
    background: var(--surface);
    color: var(--texte);
    box-shadow: 0 2px 10px rgb(0 0 0 / 0.14);
  }

  .cartouche {
    top: 18px;
    right: 18px;
    display: flex;
    max-width: calc(100% - 36px);
    border-color: var(--trait-fort, var(--bordure));
    border-radius: 6px;
    overflow: hidden;
  }

  .titres,
  .case {
    display: grid;
    align-content: center;
    gap: 2px;
    min-width: 0;
    padding: 6px 12px;
  }

  .case {
    border-left: 1px solid var(--trait-fort, var(--bordure));
    white-space: nowrap;
  }

  .titres b {
    font-size: 15px;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .titres span {
    color: var(--texte-secondaire);
    font-size: 11.5px;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .case span {
    color: var(--texte-secondaire);
    font-size: 10px;
    font-weight: 700;
    letter-spacing: 0.04em;
    text-transform: uppercase;
  }

  .case b {
    font-size: 12.5px;
    font-weight: 600;
  }

  .legende {
    top: 18px;
    left: 18px;
    display: grid;
    gap: 6px;
    max-width: min(280px, calc(100% - 36px));
    max-height: calc(100% - 110px);
    padding: 10px 14px;
    border-radius: var(--rayon);
    overflow: auto;
    font-size: 13px;
  }

  .legende .titre {
    color: var(--texte-secondaire);
    font-size: 11px;
    letter-spacing: 0.04em;
    text-transform: uppercase;
  }

  .ligne {
    display: flex;
    align-items: center;
    gap: 8px;
  }

  .pave {
    flex: none;
    width: 12px;
    height: 12px;
    border-radius: 3px;
  }

  .ligne svg {
    flex: none;
  }

  .neutre {
    fill: none;
    stroke: var(--texte-secondaire);
    stroke-width: 2;
  }

  .bulle {
    display: grid;
    gap: 2px;
    max-width: min(320px, calc(100% - 24px));
    padding: 8px 12px;
    border-radius: var(--rayon);
    font-size: 13px;
    transform: translate(-50%, 10px);
    pointer-events: none;
  }

  .bulle span {
    color: var(--texte-secondaire);
  }

  .voile {
    position: absolute;
    inset: 0;
    z-index: 4;
  }

  .menu {
    z-index: 5;
    padding: 4px;
    border-radius: var(--rayon);
  }

  .menu button {
    min-height: 34px;
    padding: 0 12px;
    border: none;
    border-radius: 6px;
    background: none;
    color: inherit;
    white-space: nowrap;
  }

  .menu button:hover,
  .menu button:focus-visible {
    background: var(--surface-2);
  }

  .pilule {
    bottom: 12px;
    left: 50%;
    display: flex;
    align-items: center;
    gap: 2px;
    max-width: calc(100% - 16px);
    padding: 3px 6px;
    border-radius: 999px;
    transform: translateX(-50%);
  }

  .pilule button {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    gap: 6px;
    min-height: 34px;
    padding: 0 12px;
    border: none;
    border-radius: 999px;
    background: none;
    color: inherit;
    white-space: nowrap;
    transition: background var(--duree);
  }

  .pilule button:hover:not(:disabled) {
    background: var(--surface-2);
  }

  .pilule button:disabled {
    opacity: 0.4;
    cursor: default;
  }

  .bascule {
    display: flex;
    align-items: center;
    gap: 2px;
  }

  .page {
    display: inline-flex;
    align-items: baseline;
    gap: 8px;
    padding: 0 4px;
    white-space: nowrap;
  }

  .nom-page {
    max-width: 160px;
    overflow: hidden;
    font-weight: 600;
    text-overflow: ellipsis;
  }

  .rang {
    color: var(--texte-secondaire);
    font-variant-numeric: tabular-nums;
  }

  .pilule .carre {
    width: 34px;
    padding: 0;
  }

  .pilule .niveau {
    min-width: 56px;
    padding: 0 6px;
    color: var(--texte-secondaire);
    font-variant-numeric: tabular-nums;
  }

  .vues {
    display: flex;
    gap: 2px;
  }

  .vues button[aria-pressed="true"],
  .pilule > button[aria-pressed="true"] {
    background: var(--principale);
    color: var(--sur-principale);
    font-weight: 600;
  }

  .vue-liste {
    display: none;
    min-height: 34px;
    max-width: 150px;
    padding: 0 8px;
    border: 1px solid var(--bordure);
    border-radius: 999px;
    background: var(--surface);
    color: inherit;
    font: inherit;
  }

  .filet {
    flex: none;
    align-self: stretch;
    width: 1px;
    margin: 6px 4px;
    background: var(--bordure);
  }

  kbd {
    display: inline-flex;
    align-items: center;
    height: 18px;
    padding: 0 4px;
    border: 1px solid var(--bordure);
    border-radius: 5px;
    color: var(--texte-secondaire);
    font: inherit;
    font-size: 11px;
    font-weight: 600;
    line-height: 1;
  }

  /* Fenêtre moyenne : le cartouche garde son titre et sa page ; la bascule ne garde que le rang. */
  @media (max-width: 900px) {
    .nom-page {
      display: none;
    }

    .case + .case {
      display: none;
    }
  }

  /* Fenêtre étroite : les vues deviennent une liste ; le cartouche se réduit à son titre. */
  @media (max-width: 620px) {
    .vues {
      display: none;
    }

    .vue-liste {
      display: block;
    }

    .case,
    kbd {
      display: none;
    }

    .cartouche {
      top: 10px;
      right: 10px;
      max-width: calc(100% - 20px);
    }

    .legende {
      top: 10px;
      left: 10px;
    }

    .pilule button {
      padding: 0 8px;
    }

    .pilule .carre {
      width: 30px;
    }

    /* Avec la bascule de page, le pourcentage du zoom laisse sa place : − et + restent. */
    .bascule ~ .niveau {
      display: none;
    }

    .filet {
      margin: 6px 1px;
    }

    .pilule .niveau {
      min-width: 44px;
    }
  }

  @media (prefers-reduced-motion: reduce) {
    .pilule button {
      transition: none;
    }
  }
</style>
