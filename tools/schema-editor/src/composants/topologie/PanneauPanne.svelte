<script lang="ts">
  import { definition } from "../../lib/topologie/catalogue";
  import { adressesIpv4, separerAdresse } from "../../lib/topologie/diagnostic";
  import type { EditeurSchema } from "../../lib/topologie/etat.svelte";
  import { equipementDe, interfaceDe, SUPPORTS, vitesseEnClair } from "../../lib/topologie/modele";
  import { type Designation, type GenrePanne, nomDeLObjet, PANNES } from "../../lib/topologie/pannes";
  import { champsDe, configDuBout } from "../../lib/topologie/vlans";

  // Le volet d'un exercice de dépannage (34B) : la configuration de l'objet choisi (les deux bouts d'un lien ; les
  // adresses, les masques et la passerelle d'un équipement), et la question « Qu'est-ce qui ne va pas ici ? ».
  let {
    editeur,
    designations,
    corrige,
    ondesigner,
  }: {
    editeur: EditeurSchema;
    designations: Designation[];
    /** La correction est faite : on regarde, on ne désigne plus. */
    corrige: boolean;
    /** Désigne une faute sur un objet ; « Rien ici » (`null`) retire ce qui y était désigné. */
    ondesigner: (objet: string, genre: GenrePanne | null) => void;
  } = $props();

  const schema = $derived(editeur.schema);
  const choisi = $derived(editeur.selection.length === 1 ? editeur.selection[0] : undefined);
  const lien = $derived(choisi ? schema.liens.find((l) => l.id === choisi) : undefined);
  const equipement = $derived(choisi ? equipementDe(schema, choisi) : undefined);
  const objet = $derived(lien?.id ?? equipement?.id);
  const deja = $derived(designations.find((d) => d.objet === objet));
  const numero = $derived(deja ? designations.indexOf(deja) + 1 : 0);
  const questions = $derived(PANNES.filter((p) => p.cible === (lien ? "lien" : "equipement")));

  let reponse = $state<GenrePanne | "rien" | null>(null);
  // Un autre objet : la réponse repart de ce qui y est désigné.
  $effect(() => {
    void objet;
    reponse = deja?.genre ?? null;
  });

  const MODES = { acces: "Accès", trunk: "Trunk", hybride: "Hybride" } as const;
  const nomDuSupport = (valeur: string) => SUPPORTS.find((s) => s.valeur === valeur)?.nom.replace(/\s*\(.*\)$/, "").toLowerCase() ?? valeur;

  /** Un masque lisible : « /24 · 255.255.255.0 ». */
  function masque(prefixe: number): string {
    const bits = prefixe === 0 ? 0 : (0xffffffff << (32 - prefixe)) >>> 0;
    return `/${prefixe} · ${[24, 16, 8, 0].map((d) => (bits >>> d) & 255).join(".")}`;
  }

  /** Entrée sur un choix désigne, comme le bouton. */
  function entree(evenement: KeyboardEvent & { currentTarget: HTMLInputElement }) {
    if (evenement.key !== "Enter") return;
    evenement.preventDefault();
    evenement.currentTarget.form?.requestSubmit();
  }

  function designer(evenement: SubmitEvent) {
    evenement.preventDefault();
    if (!objet || reponse === null) return;
    ondesigner(objet, reponse === "rien" ? null : reponse);
  }
</script>

<div class="panneau panneau-panne">
  {#if lien}
    {@const a = interfaceDe(schema, lien.a)}
    {@const b = interfaceDe(schema, lien.b)}
    {@const debit = vitesseEnClair(lien.debit ?? a?.vitesse ?? b?.vitesse)}
    <header>
      <h3 class="nom">{equipementDe(schema, lien.a.equipement)?.nom ?? "?"} ↔ {equipementDe(schema, lien.b.equipement)?.nom ?? "?"}</h3>
      <p class="sous-titre">Lien · {nomDuSupport(lien.support)}{debit ? ` · ${debit}` : ""}</p>
    </header>
    <table class="config">
      <thead>
        <tr><th scope="col">Bout</th><th scope="col">Port</th><th scope="col" class="mode">Mode</th><th scope="col">Natif</th><th scope="col">Tagués</th><th scope="col">État</th></tr>
      </thead>
      <tbody>
        {#each [lien.a, lien.b] as bout, rang (rang)}
          {@const iface = interfaceDe(schema, bout)}
          {@const config = configDuBout(schema, bout)}
          {@const { nonTague, tagues } = champsDe(config)}
          <tr>
            <th scope="row">{equipementDe(schema, bout.equipement)?.nom ?? "?"}</th>
            <td class="code">{iface?.nom ?? "?"}</td>
            <td class="mode">{config ? MODES[config.mode] : "—"}</td>
            <td class="code">{nonTague ?? "—"}</td>
            <td class="code">{tagues ?? "—"}</td>
            <td class:coupe={iface?.admin === "desactive"}>{iface?.admin === "desactive" ? "Désactivé" : "Actif"}</td>
          </tr>
        {/each}
      </tbody>
    </table>
  {:else if equipement}
    {@const adresses = adressesIpv4(equipement)}
    <header>
      <h3 class="nom">{equipement.nom}</h3>
      <p class="sous-titre">{definition(equipement.type).nom.replace(/\s*\(.*\)$/, "")}</p>
    </header>
    {#if adresses.length > 0}
      <table class="config">
        <thead><tr><th scope="col">Interface</th><th scope="col">Adresse</th><th scope="col">Masque</th></tr></thead>
        <tbody>
          {#each adresses as a (a.adresse)}
            <tr>
              <th scope="row">{a.interface ? (equipement.interfaces.find((i) => i.id === a.interface)?.nom ?? "?") : "Gestion"}</th>
              <td class="code">{a.adresse}</td>
              <td class="code">{masque(a.prefixe)}</td>
            </tr>
          {/each}
        </tbody>
      </table>
    {:else}
      <p class="aide">Aucune adresse IPv4 avec son masque.</p>
    {/if}
    <p class="passerelle">Passerelle : <span class="code">{equipement.passerelle ? separerAdresse(equipement.passerelle).adresse : "aucune"}</span></p>
  {:else}
    <p class="aide invite">Choisissez un câble ou un équipement sur le plan : sa configuration s'affiche ici.</p>
  {/if}

  {#if objet && !corrige}
    <form class="question" onsubmit={designer}>
      <fieldset>
        <legend>Qu'est-ce qui ne va pas ici ?</legend>
        {#each questions as q (q.valeur)}
          <label class="choix">
            <input type="radio" name="faute-ici" value={q.valeur} checked={reponse === q.valeur} onchange={() => (reponse = q.valeur)} onkeydown={entree} />
            {q.question}
          </label>
        {/each}
        <label class="choix">
          <input type="radio" name="faute-ici" value="rien" checked={reponse === "rien"} onchange={() => (reponse = "rien")} onkeydown={entree} />
          Rien ici
        </label>
      </fieldset>
      {#if deja}
        <p class="aide" role="status">{numero} : déjà désigné, « {PANNES.find((p) => p.valeur === deja.genre)?.nom} » sur {nomDeLObjet(schema, deja.objet)}.</p>
      {/if}
      <div class="actions">
        <button type="submit" class="bouton principal" disabled={reponse === null}>Désigner <span class="touche">(Entrée)</span></button>
      </div>
    </form>
  {/if}
</div>

<style>
  .panneau {
    display: flex;
    flex-direction: column;
    gap: 12px;
    height: 100%;
    min-height: 0;
    padding: 14px;
    overflow-y: auto;
    border-left: 1px solid var(--bordure);
    background: var(--surface);
  }

  header {
    min-width: 0;
  }

  .nom {
    margin: 0;
    font-size: 15px;
    font-weight: 700;
    overflow-wrap: anywhere;
  }

  .sous-titre {
    margin: 4px 0 0;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .config {
    width: 100%;
    border-collapse: collapse;
    font-size: 12px;
  }

  .config th,
  .config td {
    padding: 6px 6px 6px 0;
    border-bottom: 1px solid var(--bordure);
    text-align: left;
    vertical-align: top;
    overflow-wrap: anywhere;
  }

  .config thead th {
    color: var(--texte-secondaire);
    font-weight: 600;
  }

  .config tbody th {
    font-weight: 400;
  }

  .code {
    font-family: var(--police-code);
  }

  .coupe {
    color: var(--retard);
    font-weight: 600;
  }

  .passerelle {
    margin: 0;
    font-size: 13px;
  }

  .aide {
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .invite {
    font-size: 13px;
  }

  fieldset {
    display: grid;
    gap: 6px;
    min-width: 0;
    margin: 0;
    padding: 0;
    border: none;
  }

  legend {
    margin-bottom: 8px;
    color: var(--texte-secondaire);
    font-size: 11px;
    font-weight: 700;
    letter-spacing: 0.02em;
    text-transform: uppercase;
  }

  .choix {
    display: flex;
    align-items: center;
    gap: 10px;
    min-height: 34px;
    padding: 4px 10px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    font-size: 13px;
    cursor: pointer;
  }

  .choix:hover {
    background: var(--surface-2);
  }

  .choix:has(input:checked) {
    border-color: var(--principale);
    background: var(--surface-2);
    font-weight: 600;
  }

  .choix input {
    width: 16px;
    height: 16px;
    margin: 0;
    accent-color: var(--principale);
  }

  .question {
    display: grid;
    gap: 8px;
  }

  .actions {
    display: flex;
    justify-content: flex-end;
  }

  .touche {
    font-weight: 400;
    opacity: 0.85;
  }

  /* Étroit : la colonne du mode se tait, le reste tient dans la largeur. */
  @media (max-width: 620px) {
    .panneau {
      border-left: none;
    }

    .mode {
      display: none;
    }
  }
</style>
