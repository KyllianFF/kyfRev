<script lang="ts">
  import { definition } from "../../lib/topologie/catalogue";
  import { type Description, type Pose, resumeDeLaPose } from "../../lib/topologie/description";
  import { GENRES_RELATION, type Schema } from "../../lib/topologie/modele";

  // « Décrire un réseau en une phrase » (59A) : le tiroir dit ce qui a été compris, ce qui ne l'a pas été, et attend
  // « Appliquer ». Le plan montre l'aperçu en pointillés ; rien n'est écrit avant.
  type Etat = { genre: "repos" } | { genre: "encours" } | { genre: "fait"; description: Description } | { genre: "panne"; titre: string; aide: string };
  let {
    etat,
    apercu,
    assistant,
    onappliquer,
    onredemander,
    onsansassistant,
    onarreter,
    onfermer,
  }: {
    etat: Etat;
    /** La description posée sur une copie : ce que le plan montre. */
    apercu: { schema: Schema; pose: Pose } | null;
    /** L'assistant est là : c'est lui qui lit la phrase. */
    assistant: boolean;
    onappliquer: () => void;
    onredemander: () => void;
    onsansassistant: () => void;
    onarreter: () => void;
    onfermer: () => void;
  } = $props();

  const description = $derived(etat.genre === "fait" ? etat.description : null);
  const posees = $derived(apercu ? apercu.pose.equipements + apercu.pose.cables + apercu.pose.relations + apercu.pose.zones + apercu.pose.vlans : 0);

  /** Ce qui a été compris, en lignes : les équipements par type, les relations, les zones, les VLAN. */
  const lignes = $derived.by((): string[] => {
    if (!apercu || !description) return [];
    const nouveaux = apercu.schema.equipements.filter((e) => apercu.pose.nouveaux.has(e.id));
    const parType = new Map<string, string[]>();
    for (const e of nouveaux) parType.set(e.type, [...(parType.get(e.type) ?? []), e.nom]);
    const nomDe = (id: string) => apercu.schema.equipements.find((e) => e.id === id)?.nom ?? "?";
    const relies = (id: string) => apercu.schema.liens.filter((l) => apercu.pose.nouveaux.has(l.id) && (l.a.equipement === id || l.b.equipement === id)).length;
    return [
      ...[...parType].map(([type, noms]) => {
        const cables = noms.reduce((n, nom) => n + relies(nouveaux.find((e) => e.nom === nom)?.id ?? ""), 0);
        const nomDuType = definition(type).nom.toLowerCase();
        // « Internet » n'a pas besoin de dire qu'il est Internet.
        const genre = noms.every((nom) => nom.toLowerCase() === nomDuType) ? "" : nomDuType;
        const precisions = [genre, cables > 0 ? `${cables} câble${cables > 1 ? "s" : ""}` : ""].filter(Boolean).join(", ");
        return precisions ? `${noms.join(", ")} : ${precisions}` : noms.join(", ");
      }),
      ...apercu.schema.relations
        .filter((r) => apercu.pose.nouveaux.has(r.id))
        .map((r) => `${nomDe(r.de)} ↔ ${nomDe(r.vers)} : ${(GENRES_RELATION.find((g) => g.valeur === r.genre)?.nom ?? r.genre).toLowerCase()}`),
      ...apercu.schema.groupes.filter((g) => apercu.pose.nouveaux.has(g.id)).map((g) => `Zone « ${g.nom} » : ${g.membres.map(nomDe).join(", ")}`),
      ...apercu.schema.vlans.slice(apercu.schema.vlans.length - apercu.pose.vlans).map((v) => `VLAN ${v.numero} « ${v.nom} »`),
    ];
  });
  const pasRepris = $derived(description && apercu ? [...description.nonRepris, ...apercu.pose.refus] : []);
</script>

<div class="panneau" data-decrire={etat.genre}>
  <header>
    <h3 class="titre">{etat.genre === "fait" && description?.lecteur === "application" ? "Ce que j'ai lu" : "Ce que j'ai compris"}</h3>
    <button type="button" class="bouton petit discret" data-geste="fermer-decrire" onclick={onfermer}>Fermer</button>
  </header>

  <div class="defile">
    {#if etat.genre === "repos"}
      <p class="aide">
        Écrivez le réseau en haut du plan, puis Entrée. {assistant
          ? "L'assistant dit quoi poser et quoi relier ; l'application place tout."
          : "Sans assistant sur ce poste, l'application lit les nombres et les types, et pose les équipements rangés par rôle, sans câbles."}
      </p>
      <p class="aide">Rien n'est écrit avant « Appliquer », et Ctrl+Z défait l'ensemble.</p>
    {:else if etat.genre === "encours"}
      <p class="aide" role="status" data-decrire-encours>L'assistant lit la phrase… Le plan reste à vous.</p>
    {:else if etat.genre === "panne"}
      <p class="aide" role="alert"><b>{etat.titre}</b>{#if etat.aide}{" "}{etat.aide}{/if}</p>
    {:else if description && apercu}
      <p class="resume" data-resume>
        {resumeDeLaPose(apercu.pose)}{#if description.lecteur === "application"}{" "}· rangés par rôle{/if}
      </p>
      {#if lignes.length > 0}
        <ul class="compris" data-compris={lignes.length}>
          {#each lignes as ligne, k (k)}<li>{ligne}</li>{/each}
        </ul>
      {/if}
      {#if pasRepris.length > 0}
        <section class="pas-repris" data-pas-repris={pasRepris.length} aria-label="Pas repris">
          <h4>Pas repris</h4>
          <ul>
            {#each pasRepris as raison, k (k)}<li>{raison}</li>{/each}
          </ul>
        </section>
      {/if}
      {#if posees === 0}
        <p class="aide" data-rien>Rien à poser : la phrase ne nomme aucun équipement que je puisse placer.</p>
      {/if}
    {/if}
  </div>

  <footer class:vide={etat.genre === "repos"}>
    {#if etat.genre === "encours"}
      <button type="button" class="bouton petit" data-geste="arreter-decrire" onclick={onarreter}>Annuler</button>
    {:else if etat.genre === "panne"}
      <span class="gestes">
        <button type="button" class="bouton petit" data-geste="redemander" onclick={onredemander}>Redemander</button>
        <button type="button" class="bouton petit" data-geste="sans-assistant" onclick={onsansassistant}>Lire sans l'assistant</button>
      </span>
    {:else if etat.genre === "fait"}
      <span class="gestes">
        <button type="button" class="bouton petit principal" data-geste="appliquer-decrire" disabled={posees === 0} onclick={onappliquer}>
          {description?.lecteur === "application" ? "Poser" : "Appliquer"}
        </button>
        {#if description?.lecteur === "assistant"}
          <button type="button" class="bouton petit" data-geste="redemander" onclick={onredemander}>Redemander</button>
        {/if}
        <button type="button" class="bouton petit" data-geste="annuler-decrire" onclick={onfermer}>Annuler</button>
      </span>
      <p class="aide">Ctrl+Entrée dans la phrase applique ; Ctrl+Z retire tout.</p>
    {/if}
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
    gap: 10px;
    min-height: 0;
    overflow-y: auto;
  }

  .aide,
  .resume {
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 12px;
    overflow-wrap: anywhere;
  }

  .resume {
    font-size: 13px;
  }

  ul {
    display: flex;
    flex-direction: column;
    gap: 4px;
    margin: 0;
    padding-left: 18px;
    font-size: 13px;
  }

  li {
    overflow-wrap: anywhere;
  }

  .pas-repris {
    display: flex;
    flex-direction: column;
    gap: 6px;
    padding: 9px 11px;
    border-radius: var(--rayon);
    background: var(--fond);
  }

  .pas-repris ul {
    font-size: 12px;
  }

  h4 {
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 11px;
    font-weight: 700;
    letter-spacing: 0.04em;
    text-transform: uppercase;
  }

  footer {
    display: flex;
    flex: none;
    flex-direction: column;
    gap: 6px;
    padding-top: 8px;
    border-top: 1px solid var(--bordure);
  }

  footer.vide {
    display: none;
  }

  .gestes {
    display: flex;
    flex-wrap: wrap;
    gap: 8px;
  }
</style>
