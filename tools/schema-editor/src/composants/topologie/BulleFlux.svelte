<script lang="ts">
  import type { EditeurSchema } from "../../lib/topologie/etat.svelte";
  import { NOMS_DE_FLUX, type Relation } from "../../lib/topologie/modele";

  // Le petit champ d'un flux de données tout juste tracé (50B) : son nom, avec quatre propositions, et un débit
  // facultatif. Entrée valide, Échap laisse le flux sans nom ; tout se retrouve ensuite dans ses propriétés.
  let { editeur, relation, de, vers, onfini }: { editeur: EditeurSchema; relation: Relation; de: string; vers: string; onfini: () => void } = $props();

  // Un flux tout juste tracé n'a encore ni nom ni débit.
  let nom = $state("");
  let debit = $state("");

  function valider(evenement?: Event) {
    evenement?.preventDefault();
    const propre = nom.trim().slice(0, 80);
    const mbits = Math.round(Number(debit.replace(",", ".").replace(/\s/g, "")));
    const valide = Number.isFinite(mbits) && mbits >= 1 && mbits <= 1_000_000;
    if (propre || valide) {
      editeur.agir((s) => {
        const r = s.relations.find((x) => x.id === relation.id);
        if (!r) return;
        if (propre) r.nom = propre;
        if (valide) r.debit = mbits;
      }, `Flux ${propre ? `« ${propre} » ` : ""}de ${de} vers ${vers}${valide ? `, ${mbits} Mbit/s` : ""}.`);
    }
    onfini();
  }
</script>

<form class="flux" data-bulle-flux onsubmit={valider}>
  <strong>Flux de données · {de} → {vers}</strong>
  <label>
    <span>Nom</span>
    <input class="champ" data-champ="nom" maxlength="80" placeholder="Sauvegarde, réplication…" bind:value={nom} />
  </label>
  <div class="propositions" role="group" aria-label="Noms proposés">
    {#each NOMS_DE_FLUX as n (n)}
      <button type="button" aria-pressed={nom.trim() === n} data-nom={n} onclick={() => (nom = n)}>{n}</button>
    {/each}
  </div>
  <div class="bas">
    <label>
      <span>Débit, en Mbit/s (facultatif)</span>
      <input class="champ" data-champ="debit" inputmode="numeric" placeholder="1000" bind:value={debit} />
    </label>
    <button type="submit" class="bouton principal" data-geste="valider-flux">Valider</button>
  </div>
</form>

<style>
  .flux {
    display: grid;
    gap: 8px;
    width: 272px;
    max-width: 100%;
    font-size: 13px;
  }

  label {
    display: grid;
    gap: 3px;
    min-width: 0;
  }

  label span {
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .propositions {
    display: flex;
    flex-wrap: wrap;
    gap: 6px;
  }

  .propositions button {
    min-height: 26px;
    padding: 0 10px;
    border: 1px solid var(--bordure);
    border-radius: 13px;
    background: var(--surface);
    color: var(--texte);
    font-size: 12px;
  }

  .propositions button[aria-pressed="true"] {
    border-color: var(--principale);
    background: var(--navigation-active-fond);
    color: var(--navigation-active-texte);
    font-weight: 600;
  }

  .propositions button:focus-visible {
    outline: 2px solid var(--focus);
    outline-offset: 1px;
  }

  .bas {
    display: flex;
    gap: 8px;
    align-items: flex-end;
  }

  .bas label {
    flex: 1;
  }
</style>
