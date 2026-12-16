<script lang="ts">
  import Copy from "@lucide/svelte/icons/copy";
  import { api, type ConfigJointe, messageErreur } from "../../lib/api";
  import { ecartsAvecLaConfiguration, fichierDuSquelette, squeletteIos } from "../../lib/topologie/configIos";
  import { configs, dateDeLaConfig } from "../../lib/topologie/configsJointes.svelte";
  import type { EditeurSchema } from "../../lib/topologie/etat.svelte";
  import type { Equipement } from "../../lib/topologie/modele";
  import { cheminCourt } from "../../lib/topologie/sorties";

  // L'onglet « Configuration » d'un équipement (59B) : le squelette Cisco IOS de ce que le schéma sait, à copier ou à
  // enregistrer ; et, avec une configuration jointe (35B), les écarts sur ce que le schéma sait seulement (E1).
  let { editeur, equipement, onmontrer }: { editeur: EditeurSchema; equipement: Equipement; onmontrer?: (id: string) => void } = $props();

  const texte = $derived(squeletteIos(editeur.schema, equipement, new Date()));
  /** La configuration jointe la plus récente ; `null` tant qu'on la cherche, « aucune » s'il n'y en a pas. */
  let jointe = $state<{ config: ConfigJointe; texte: string } | "aucune" | null>(null);
  let erreur = $state<string | null>(null);
  let fait = $state<string | null>(null);

  $effect(() => {
    void configs.revision;
    const [schema, id] = [editeur.id, equipement.id];
    jointe = null;
    if (!schema) {
      jointe = "aucune";
      return;
    }
    let actuel = true;
    void (async () => {
      try {
        const [recente] = await api.configsEquipement(schema, id);
        const lue = recente ? { config: recente, texte: await api.lireConfig(schema, id, recente.nom) } : ("aucune" as const);
        if (actuel) jointe = lue;
      } catch (e) {
        if (actuel) [jointe, erreur] = ["aucune", messageErreur(e)];
      }
    })();
    return () => {
      actuel = false;
    };
  });

  const ecarts = $derived(jointe && jointe !== "aucune" ? ecartsAvecLaConfiguration(editeur.schema, equipement, jointe.texte) : []);
  /** Le câble d'un port : ce que « Montrer » amène au centre du plan. */
  const cableDe = (iface: string | undefined) =>
    iface ? editeur.schema.liens.find((l) => (l.a.equipement === equipement.id && l.a.interface === iface) || (l.b.equipement === equipement.id && l.b.interface === iface))?.id : undefined;

  async function copier() {
    try {
      await navigator.clipboard.writeText(texte);
      [fait, erreur] = ["Squelette copié.", null];
      editeur.annonce = `Squelette de ${equipement.nom} copié.`;
    } catch (e) {
      erreur = messageErreur(e);
    }
  }

  async function enregistrer() {
    const dossier = await api.choisirDossier(`Dossier où enregistrer la configuration de ${equipement.nom}`);
    if (!dossier) return;
    try {
      const chemin = await api.exporterSchema(dossier, fichierDuSquelette(equipement), new TextEncoder().encode(texte));
      [fait, erreur] = [`Enregistré : ${cheminCourt(chemin)}`, null];
    } catch (e) {
      erreur = messageErreur(e);
    }
  }
</script>

<div class="configuration" data-configuration>
  <p class="aide">Squelette Cisco IOS de ce que le schéma sait : ni mot de passe, ni routage, ni spanning-tree. À compléter avant de l'appliquer.</p>
  <div class="gestes">
    <button type="button" class="bouton petit principal" data-geste="copier-configuration" onclick={() => void copier()}>
      <Copy size={14} aria-hidden="true" />Copier
    </button>
    <button type="button" class="bouton petit" data-geste="enregistrer-configuration" onclick={() => void enregistrer()}>Enregistrer (.txt)…</button>
  </div>
  <div role="status" class="etat">
    {#if erreur}<p class="echec">{erreur}</p>{:else if fait}<p class="aide">{fait}</p>{/if}
  </div>

  {#if jointe && jointe !== "aucune"}
    <section class="ecarts" data-ecarts={ecarts.length} aria-label="Écarts avec la configuration jointe">
      <h4>
        Configuration jointe le {dateDeLaConfig(jointe.config.le)} · {ecarts.length === 0
          ? "aucun écart"
          : `${ecarts.length} écart${ecarts.length > 1 ? "s" : ""}`} sur ce que le schéma sait
      </h4>
      {#each ecarts as e, k (k)}
        {@const cable = cableDe(e.interface)}
        <div class="ecart" data-ecart={e.quoi}>
          <b>{e.port} · {e.quoi}</b>
          <span>{e.detail}</span>
          {#if cable && onmontrer}
            <button type="button" class="bouton petit" data-geste="montrer-ecart" onclick={() => onmontrer?.(cable)}>Montrer</button>
          {/if}
        </div>
      {/each}
      <p class="aide">Le reste de la configuration jointe (mots de passe, routage…) n'est pas comparé.</p>
    </section>
  {:else if jointe === "aucune"}
    <p class="aide" data-ecarts="sans">Aucune configuration jointe : joignez-en une dans « Inventaire » pour voir les écarts.</p>
  {/if}

  <!-- Le texte défile : le clavier doit pouvoir l'atteindre pour le faire défiler. -->
  <!-- svelte-ignore a11y_no_noninteractive_tabindex -->
  <pre class="code" data-squelette tabindex="0" aria-label="Squelette de configuration de {equipement.nom}">{texte}</pre>
</div>

<style>
  .configuration {
    display: flex;
    flex-direction: column;
    gap: 10px;
    min-width: 0;
  }

  .aide,
  .echec {
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 12px;
    overflow-wrap: anywhere;
  }

  .echec {
    color: var(--retard);
  }

  .etat:empty {
    display: none;
  }

  .gestes {
    display: flex;
    flex-wrap: wrap;
    gap: 8px;
  }

  .gestes .bouton {
    display: inline-flex;
    align-items: center;
    gap: 6px;
  }

  .bouton.petit {
    min-height: 28px;
    padding: 2px 10px;
    font-size: 12px;
  }

  .ecarts {
    display: flex;
    flex-direction: column;
    gap: 6px;
  }

  h4 {
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 12px;
    font-weight: 600;
  }

  .ecart {
    display: flex;
    flex-direction: column;
    align-items: flex-start;
    gap: 3px;
    padding: 8px 10px;
    border-radius: var(--rayon);
    background: var(--fond);
    font-size: 12px;
  }

  .ecart b {
    font-size: 13px;
  }

  .ecart span {
    color: var(--texte-secondaire);
    overflow-wrap: anywhere;
  }

  .code {
    max-height: 420px;
    margin: 0;
    padding: 10px 12px;
    overflow: auto;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    background: var(--fond);
    color: var(--texte);
    font-family: var(--police-code);
    font-size: 12px;
    line-height: 1.45;
    white-space: pre-wrap;
    overflow-wrap: anywhere;
  }

  .code:focus-visible {
    outline: 2px solid var(--focus);
    outline-offset: 2px;
  }
</style>
