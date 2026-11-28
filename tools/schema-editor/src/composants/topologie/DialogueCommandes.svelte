<script lang="ts">
  import { onMount } from "svelte";
  import { COMMANDES, equipementNomme, type GenreSortie, type Lecture, lireSorties } from "../../lib/topologie/commandes";
  import type { EditeurSchema } from "../../lib/topologie/etat.svelte";
  import { pagesDe } from "../../lib/topologie/pages";

  // « Importer des sorties de commandes » (35B) : coller ce que le switch a répondu, telles quelles, avec l'invite (ou
  // déposer un fichier .txt) ; à droite, ce que kyfRev y lit, et l'équipement reconnu. « Lire » mène au compte rendu :
  // rien ne change avant « Garder ».
  let {
    editeur,
    onlire,
    onfermer,
  }: {
    editeur: EditeurSchema;
    onlire: (lecture: Lecture, cible: string | null, page: string) => void;
    onfermer: () => void;
  } = $props();

  let dialogue: HTMLDialogElement;
  let texte = $state("");
  const lecture = $derived(lireSorties(texte));
  const reconnu = $derived(equipementNomme(editeur.schema, lecture.hote));
  /** L'équipement choisi : celui que l'invite reconnaît, tant qu'on n'en choisit pas un autre ; « » : un nouveau. */
  let choix = $state<string | null>(null);
  const cible = $derived(choix ?? reconnu?.id ?? "");
  const pages = $derived(pagesDe(editeur.schema));
  let page = $state<string | null>(null);
  const dans = $derived(page ?? editeur.pageDe(cible) ?? editeur.pageMontree);
  const lues = $derived(lecture.sorties.filter((s) => s.genre !== null).length);
  const lisible = $derived(lecture.sorties.some((s) => s.genre !== null) && (cible !== "" || Boolean(lecture.hote)));
  let valide = false;

  const NOMS: Record<GenreSortie, (n: number) => string> = {
    cdp: (n) => `${n} ${n > 1 ? "voisins" : "voisin"}`,
    lldp: (n) => `${n} ${n > 1 ? "voisins" : "voisin"}`,
    vlan: (n) => `${n} VLAN`,
    trunk: (n) => `${n} ${n > 1 ? "trunks" : "trunk"}`,
    config: () => "jointe, datée",
    ip: (n) => `${n} ${n > 1 ? "interfaces" : "interface"}`,
  };
  /** Les commandes lues, dans l'ordre ; LLDP seulement s'il y en a. */
  const lignes = $derived(
    COMMANDES.filter((c) => c.genre !== "lldp" || lecture.sorties.some((s) => s.genre === "lldp")).map((c) => {
      const sorties = lecture.sorties.filter((s) => s.genre === c.genre);
      return { ...c, presente: sorties.length > 0, nombre: sorties.reduce((n, s) => n + s.nombre, 0) };
    }),
  );

  onMount(() => dialogue.showModal());

  function lire() {
    if (!lisible) return;
    valide = true;
    dialogue.close();
  }

  /** Un fichier .txt déposé sur la zone : son texte s'ajoute à ce qui est collé. */
  async function deposer(evenement: DragEvent) {
    const fichier = evenement.dataTransfer?.files[0];
    if (!fichier) return;
    evenement.preventDefault();
    const lu = await fichier.text();
    texte = texte.trim() ? `${texte.trimEnd()}\n\n${lu}` : lu;
  }
</script>

<dialog
  bind:this={dialogue}
  class="dialogue-commandes"
  aria-labelledby="titre-commandes"
  onclose={() => {
    if (valide) onlire(lecture, cible || null, dans);
    onfermer();
  }}
>
  <form
    onsubmit={(e) => {
      e.preventDefault();
      lire();
    }}
  >
    <section class="coller">
      <h2 id="titre-commandes">Importer des sorties de commandes</h2>
      <label for="sorties-commandes" class="aide">Collez une ou plusieurs sorties, telles quelles, avec l'invite.</label>
      <div class="zone">
        <!-- svelte-ignore a11y_autofocus -->
        <textarea
          id="sorties-commandes"
          class="champ"
          spellcheck="false"
          autofocus
          bind:value={texte}
          placeholder={"SW-Etage2#show cdp neighbors detail\n…"}
          ondragover={(e) => {
            if (e.dataTransfer?.types.includes("Files")) e.preventDefault();
          }}
          ondrop={(e) => void deposer(e)}
          onkeydown={(e) => {
            if (e.key === "Enter" && (e.ctrlKey || e.metaKey)) {
              e.preventDefault();
              lire();
            }
          }}
        ></textarea>
        <span class="compte" aria-live="polite">{lecture.sorties.length} {lecture.sorties.length > 1 ? "sorties" : "sortie"} · {lecture.lignes} {lecture.lignes > 1 ? "lignes" : "ligne"}</span>
      </div>
    </section>
    <section class="lu" aria-labelledby="titre-lu">
      <h3 id="titre-lu">Ce que kyfRev y lit</h3>
      <label class="champ-libelle">
        <span>{lecture.invite ? `Équipement (reconnu par l'invite « ${lecture.invite} »)` : "Équipement"}</span>
        <select class="champ" value={cible} onchange={(e) => (choix = e.currentTarget.value)}>
          {#if !reconnu}<option value="" disabled={!lecture.hote}>{lecture.hote ? `Nouvel équipement « ${lecture.hote} »` : "Choisir…"}</option>{/if}
          {#each editeur.schema.equipements as e (e.id)}<option value={e.id}>{e.nom}</option>{/each}
        </select>
      </label>
      <label class="champ-libelle">
        <span>Dans</span>
        <select class="champ" value={dans} disabled={pages.length < 2} onchange={(e) => (page = e.currentTarget.value)}>
          {#each pages as p (p.id)}<option value={p.id}>{editeur.schema.titre}{pages.length > 1 ? ` › ${p.nom}` : ""}</option>{/each}
        </select>
      </label>
      <ul class="commandes">
        {#each lignes as l (l.genre)}
          <li class:absente={!l.presente}>
            <span class="point" aria-hidden="true"></span>
            <span class="commande">{l.commande}</span>
            <span class="nombre">{l.presente ? NOMS[l.genre](l.nombre) : "aucune ici"}</span>
          </li>
        {/each}
      </ul>
      <p class="aide">Cisco IOS pour commencer. Une sortie non reconnue est laissée de côté, et le compte rendu le dit.</p>
      {#if texte.trim() && lues === 0}<p class="alerte" role="status">Aucune sortie reconnue : collez-les avec leur invite (« SW-Etage2#show vlan brief »).</p>{/if}
      <div class="actions">
        <button type="button" class="bouton" onclick={() => dialogue.close()}>Annuler</button>
        <button type="submit" class="bouton principal" disabled={!lisible}>Lire <span class="touche">(Ctrl+Entrée)</span></button>
      </div>
    </section>
  </form>
</dialog>

<style>
  dialog {
    width: min(1060px, calc(100vw - 32px));
    max-height: calc(100vh - 32px);
    padding: 0;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon-carte);
    background: var(--surface);
    color: var(--texte);
    box-shadow: 0 16px 48px rgb(0 0 0 / 0.2);
    overflow: auto;
  }

  dialog::backdrop {
    background: var(--voile);
  }

  form {
    display: grid;
    grid-template-columns: minmax(0, 1.65fr) minmax(280px, 1fr);
    gap: 20px;
    padding: 20px 24px;
  }

  h2 {
    margin: 0 0 6px;
    font-size: 18px;
  }

  h3 {
    margin: 2px 0 10px;
    color: var(--texte-secondaire);
    font-size: 11px;
    font-weight: 700;
    letter-spacing: 0.02em;
    text-transform: uppercase;
  }

  .aide {
    display: block;
    margin: 0 0 10px;
    color: var(--texte-secondaire);
    font-size: 13px;
  }

  .zone {
    position: relative;
  }

  textarea {
    width: 100%;
    height: min(320px, 46vh);
    min-height: 180px;
    padding: 10px 12px;
    font-family: var(--police-code);
    font-size: 12px;
    line-height: 18px;
    white-space: pre;
    resize: vertical;
  }

  .compte {
    display: block;
    margin-top: 4px;
    text-align: right;
    color: var(--texte-secondaire);
    font-size: 12px;
    pointer-events: none;
  }

  .champ-libelle {
    display: grid;
    gap: 4px;
    margin-bottom: 10px;
    font-size: 12px;
  }

  .champ-libelle > span {
    color: var(--texte-secondaire);
  }

  .champ-libelle .champ {
    height: 34px;
  }

  .commandes {
    display: grid;
    gap: 6px;
    margin: 4px 0 10px;
    padding: 0;
    list-style: none;
  }

  .commandes li {
    display: flex;
    align-items: center;
    gap: 8px;
    min-height: 32px;
    padding: 0 10px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    font-size: 12px;
  }

  .point {
    flex: none;
    width: 7px;
    height: 7px;
    border-radius: 50%;
    background: var(--succes);
  }

  .commande {
    flex: 1;
    min-width: 0;
    overflow: hidden;
    font-family: var(--police-code);
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .nombre {
    flex: none;
    color: var(--texte-secondaire);
  }

  .absente {
    color: var(--texte-secondaire);
  }

  .absente .point {
    background: transparent;
  }

  .absente .nombre {
    font-style: italic;
  }

  .alerte {
    margin: 0 0 10px;
    color: var(--retard);
    font-size: 12px;
  }

  .actions {
    display: flex;
    flex-wrap: wrap;
    justify-content: flex-end;
    gap: 8px;
  }

  .touche {
    font-weight: 400;
    opacity: 0.85;
  }

  /* Étroit : la zone de texte d'abord, « Ce que kyfRev y lit » dessous. */
  @media (max-width: 760px) {
    form {
      grid-template-columns: minmax(0, 1fr);
      padding: 16px;
    }

    textarea {
      height: 34vh;
    }
  }
</style>
