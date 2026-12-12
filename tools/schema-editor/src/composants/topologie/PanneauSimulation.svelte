<script lang="ts">
  import type { Schema } from "../../lib/topologie/modele";
  import { cartesDeLaPanne, pointsUniques, type Simulation } from "../../lib/topologie/simulation";

  // Le volet de la simulation de panne (rangée 52D) : ce qu'on a mis en panne, ce que cela coupe, et la liste des points
  // de défaillance uniques de la page. Rien n'est écrit dans le schéma.
  let {
    schema,
    simulation,
    retour,
    onpannes,
    oncadrer,
    onquitter,
  }: {
    schema: Schema;
    simulation: Simulation;
    /** La simulation s'est ouverte depuis la revue : « ‹ Revue » y ramène. */
    retour: boolean;
    onpannes: (pannes: string[]) => void;
    oncadrer: (objets: string[]) => void;
    onquitter: () => void;
  } = $props();

  const cartes = $derived(cartesDeLaPanne(schema, simulation));
  const uniques = $derived(pointsUniques(schema));
  const nomDe = (id: string) => {
    const e = schema.equipements.find((x) => x.id === id);
    if (e) return e.nom;
    const l = schema.liens.find((x) => x.id === id);
    const bout = (b: string) => schema.equipements.find((x) => x.id === b)?.nom ?? "?";
    return l ? `Câble ${bout(l.a.equipement)} ↔ ${bout(l.b.equipement)}` : "?";
  };
  const effetDe = (p: { coupes: number; flux: number }) =>
    [p.coupes > 0 ? `${p.coupes} équipement${p.coupes > 1 ? "s" : ""}` : "", p.flux > 0 ? `${p.flux} flux` : ""].filter(Boolean).join(", ");
</script>

<div class="panneau" data-simulation>
  <header>
    <h3 class="titre">Simuler une panne</h3>
    <button type="button" class="bouton petit discret" data-geste="quitter-simulation" onclick={onquitter}>{retour ? "‹ Revue" : "Quitter"}</button>
  </header>

  <div class="defile">
    <h4>En panne</h4>
    {#if simulation.pannes.length === 0}
      <p class="aide" role="status">Cliquez un équipement ou un câble sur le plan. Maj+clic en ajoute un autre.</p>
    {:else}
      <ul class="pannes">
        {#each simulation.pannes as id (id)}
          <li data-panne={id}>
            <b>{nomDe(id)}</b>
            <button type="button" class="bouton petit discret" aria-label="Remettre {nomDe(id)} en service" onclick={() => onpannes(simulation.pannes.filter((p) => p !== id))}>Remettre</button>
          </li>
        {/each}
      </ul>
      <p class="aide">Un clic sur le plan change d'élément ; Maj+clic en ajoute un autre.</p>

      <h4>Ce que cela coupe</h4>
      <ul class="cartes" aria-live="polite">
        {#each cartes as carte (carte.genre)}
          <li data-carte={carte.genre} class:grave={carte.nombre > 0}>
            <span class="numero" aria-hidden="true">{carte.nombre}</span>
            <div class="texte">
              <b>{carte.titre}</b>
              <p class="aide">{carte.detail}</p>
              {#if carte.objets.length > 0}
                <button type="button" class="bouton petit" data-geste="montrer-coupes" onclick={() => oncadrer(carte.objets)}>Montrer</button>
              {/if}
            </div>
          </li>
        {/each}
      </ul>
    {/if}

    <h4>Points de défaillance uniques de la page</h4>
    {#if uniques.points.length === 0}
      <p class="aide" data-uniques="aucun">Aucun : la panne d'un équipement seul ne coupe rien.</p>
    {:else}
      <table class="uniques">
        <tbody>
          {#each uniques.points as p (p.id)}
            <tr data-unique={p.id}>
              <th scope="row">
                <button type="button" class="lien" aria-pressed={simulation.pannes.length === 1 && simulation.pannes[0] === p.id} title="Mettre {p.nom} en panne" onclick={() => onpannes([p.id])}>{p.nom}</button>
              </th>
              <td>{effetDe(p)}</td>
            </tr>
          {/each}
        </tbody>
      </table>
      {#if uniques.sansEffet > 0}
        <p class="aide" data-uniques="sans-effet">{uniques.sansEffet} autre{uniques.sansEffet > 1 ? "s" : ""} équipement{uniques.sansEffet > 1 ? "s" : ""} : rien n'est coupé.</p>
      {/if}
    {/if}
  </div>

  <footer>
    <p class="aide">Rien n'est écrit dans le schéma. Échap quitte la simulation.</p>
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
    flex: 1 1 auto;
    flex-direction: column;
    gap: 8px;
    min-height: 0;
    overflow-y: auto;
  }

  h4 {
    margin: 8px 0 0;
    color: var(--texte-secondaire);
    font-size: 11px;
    font-weight: 700;
    letter-spacing: 0.04em;
    text-transform: uppercase;
  }

  h4:first-child {
    margin-top: 0;
  }

  .aide {
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 12px;
    overflow-wrap: anywhere;
  }

  ul {
    display: flex;
    flex-direction: column;
    margin: 0;
    padding: 0;
    list-style: none;
  }

  .pannes {
    gap: 4px;
  }

  .pannes li {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 8px;
    padding: 4px 4px 4px 10px;
    border: 1px solid var(--retard);
    border-radius: var(--rayon);
    background: var(--retard-fond);
    font-size: 13px;
  }

  .pannes b {
    min-width: 0;
    overflow-wrap: anywhere;
  }

  .cartes li {
    display: grid;
    grid-template-columns: auto minmax(0, 1fr);
    gap: 10px;
    padding: 10px 0;
    border-bottom: 1px solid var(--bordure);
  }

  .numero {
    display: grid;
    min-width: 22px;
    height: 22px;
    padding: 0 4px;
    border-radius: 11px;
    background: var(--succes);
    color: var(--surface);
    font-size: 12px;
    font-weight: 700;
    place-items: center;
  }

  .grave .numero {
    background: var(--retard);
  }

  .texte {
    display: flex;
    flex-direction: column;
    align-items: flex-start;
    gap: 4px;
    min-width: 0;
    font-size: 13px;
  }

  .texte b {
    overflow-wrap: anywhere;
  }

  .uniques {
    width: 100%;
    border-collapse: collapse;
    font-size: 12px;
  }

  .uniques th,
  .uniques td {
    padding: 5px 0;
    border-bottom: 1px solid var(--bordure);
    text-align: left;
    vertical-align: top;
  }

  .uniques td {
    padding-left: 10px;
    color: var(--retard);
    font-weight: 600;
    text-align: right;
  }

  .lien {
    padding: 0;
    border: 0;
    background: none;
    color: var(--texte);
    font: inherit;
    font-weight: 600;
    text-align: left;
    text-decoration: underline;
    text-underline-offset: 2px;
    cursor: pointer;
    overflow-wrap: anywhere;
  }

  .lien[aria-pressed="true"] {
    color: var(--retard);
  }

  .lien:focus-visible {
    outline: 2px solid var(--focus);
    outline-offset: 2px;
  }

  footer {
    flex: none;
    padding-top: 8px;
    border-top: 1px solid var(--bordure);
  }
</style>
