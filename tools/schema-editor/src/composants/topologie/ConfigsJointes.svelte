<script lang="ts">
  import { api, type ConfigJointe, messageErreur } from "../../lib/api";
  import { configs, dateDeLaConfig, ORIGINES } from "../../lib/topologie/configsJointes.svelte";
  import type { EditeurSchema } from "../../lib/topologie/etat.svelte";
  import type { Equipement } from "../../lib/topologie/modele";
  import DialogueConfig from "./DialogueConfig.svelte";

  // Les configurations jointes à un équipement, dans l'onglet Inventaire (35B) : datées, de la plus récente à la plus
  // ancienne ; elles s'ouvrent, les deux dernières se comparent, un fichier texte se joint. Rien n'est jamais remplacé.
  let { editeur, equipement }: { editeur: EditeurSchema; equipement: Equipement } = $props();

  let liste = $state<ConfigJointe[] | null>(null);
  let erreur = $state<string | null>(null);
  let montree = $state<{ titre: string; texte: string } | { titre: string; avant: string; apres: string } | null>(null);

  const schemaId = $derived(editeur.id);
  const nomDe = (c: ConfigJointe) => `${c.libelle} · ${dateDeLaConfig(c.le)}`;

  $effect(() => {
    void configs.revision;
    const [schema, id] = [schemaId, equipement.id];
    if (!schema) {
      liste = [];
      return;
    }
    let actuel = true;
    api
      .configsEquipement(schema, id)
      .then((lues) => {
        if (actuel) [liste, erreur] = [lues, null];
      })
      .catch((e: unknown) => {
        if (actuel) [liste, erreur] = [[], messageErreur(e)];
      });
    return () => {
      actuel = false;
    };
  });

  async function ouvrir(c: ConfigJointe) {
    try {
      montree = { titre: `${nomDe(c)} — ${equipement.nom}`, texte: await api.lireConfig(schemaId, equipement.id, c.nom) };
    } catch (e) {
      erreur = messageErreur(e);
    }
  }

  async function comparer() {
    const [recente, avant] = liste ?? [];
    if (!recente || !avant) return;
    try {
      const [texteAvant, texteApres] = await Promise.all([
        api.lireConfig(schemaId, equipement.id, avant.nom),
        api.lireConfig(schemaId, equipement.id, recente.nom),
      ]);
      montree = { titre: `${equipement.nom} : ${dateDeLaConfig(avant.le)} → ${dateDeLaConfig(recente.le)}`, avant: texteAvant, apres: texteApres };
    } catch (e) {
      erreur = messageErreur(e);
    }
  }

  async function joindre() {
    try {
      const jointe = await api.joindreFichierConfig(schemaId, equipement.id);
      if (!jointe) return;
      configs.revision++;
      editeur.annonce = `Configuration jointe à ${equipement.nom} : ${nomDe(jointe)}.`;
    } catch (e) {
      erreur = messageErreur(e);
    }
  }
</script>

<section class="configs" aria-labelledby="titre-configs">
  <h4 id="titre-configs" class="titre-section">Configurations jointes{liste?.length ? ` · ${liste.length}` : ""}</h4>
  {#if !schemaId}
    <p class="aide">Une fois le schéma enregistré dans le coffre, des configurations peuvent s'y joindre.</p>
  {:else}
    {#if liste && liste.length > 0}
      <ul>
        {#each liste as c (c.nom)}
          <li>
            <span class="nom"><strong>{c.libelle}</strong> · {dateDeLaConfig(c.le)}</span>
            <span class="origine">{ORIGINES[c.origine]} · <button type="button" class="lien-texte" aria-label="Ouvrir {nomDe(c)}" onclick={() => void ouvrir(c)}>Ouvrir</button></span>
          </li>
        {/each}
      </ul>
    {:else if liste}
      <p class="aide">Aucune pour l'instant : importez les sorties de ses commandes, ou joignez un fichier.</p>
    {/if}
    {#if erreur}<p class="erreur" role="alert">{erreur}</p>{/if}
    <div class="actions">
      {#if (liste?.length ?? 0) >= 2}
        <button type="button" class="bouton petit" onclick={() => void comparer()}>Comparer les deux</button>
      {/if}
      <button type="button" class="bouton petit" onclick={() => void joindre()}>Joindre un fichier…</button>
    </div>
    <p class="aide">En texte ordinaire dans le coffre (schemas/configs/) ; ajoutées, jamais remplacées.</p>
  {/if}
</section>

{#if montree}
  <DialogueConfig {...montree} onfermer={() => (montree = null)} />
{/if}

<style>
  .configs {
    display: grid;
    gap: 8px;
    margin-bottom: 14px;
    padding-bottom: 12px;
    border-bottom: 1px solid var(--bordure);
  }

  .titre-section {
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 11px;
    font-weight: 700;
    letter-spacing: 0.02em;
    text-transform: uppercase;
  }

  ul {
    margin: 0;
    padding: 0;
    list-style: none;
  }

  li {
    display: flex;
    flex-wrap: wrap;
    align-items: baseline;
    justify-content: space-between;
    gap: 2px 10px;
    padding: 7px 0;
    border-bottom: 1px solid var(--bordure);
    font-size: 13px;
  }

  .nom {
    min-width: 0;
    overflow-wrap: anywhere;
  }

  .origine {
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .lien-texte {
    padding: 0;
    border: none;
    background: none;
    color: var(--lien);
    font: inherit;
    text-decoration: underline;
    cursor: pointer;
  }

  .actions {
    display: flex;
    flex-wrap: wrap;
    gap: 6px;
  }

  .bouton.petit {
    height: 30px;
    padding: 0 10px;
    font-size: 12px;
  }

  .aide {
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .erreur {
    margin: 0;
    color: var(--retard);
    font-size: 12px;
  }
</style>
