<script lang="ts">
  import ImageIcone from "@lucide/svelte/icons/image";
  import Lock from "@lucide/svelte/icons/lock";
  import LockOpen from "@lucide/svelte/icons/lock-open";
  import { onMount } from "svelte";
  import { api, messageErreur } from "../../lib/api";
  import type { EditeurSchema } from "../../lib/topologie/etat.svelte";
  import { ajusterALaPage, placerImage, reglerOpacite, remplacerImage, verrouillerFond } from "../../lib/topologie/formes";
  import { chargerImage, ecouterImages, imageDe } from "../../lib/topologie/images";
  import type { Annotation } from "../../lib/topologie/modele";

  // Le volet d'une image (37C) : son fichier dans le coffre, sa place (fond ou objet), son opacité, sa description pour le
  // lecteur d'écran, l'inversion en sombre ; la remplacer, l'ajuster à la page, la retirer du schéma (le fichier reste).
  let { editeur, image }: { editeur: EditeurSchema; image: Annotation } = $props();

  let lues = $state(0);
  onMount(() => ecouterImages(() => lues++));
  const naturelle = $derived.by(() => {
    void lues;
    const lue = imageDe(image.fichier);
    return { largeur: lue?.largeur ?? 0, hauteur: lue?.hauteur ?? 0 };
  });
  const titre = $derived((image.fichier ?? "Image").replace(/\.[a-z]+$/i, ""));
  const pourcent = $derived(Math.round((image.opacite ?? 1) * 100));
  const id = $props.id();

  function modifier(changer: (n: Annotation) => void, annonce?: string) {
    const cible = image.id;
    editeur.agir((s) => {
      const n = s.annotations.find((x) => x.id === cible);
      if (n) changer(n);
    }, annonce);
  }

  function placer(fond: boolean) {
    if (Boolean(image.fond) === fond) return;
    const cible = image.id;
    let cedee: Annotation | undefined;
    editeur.agir((s) => {
      cedee = placerImage(s, cible, fond);
    });
    const autre = cedee as Annotation | undefined;
    editeur.annonce = fond
      ? `Image en fond : sous tout, verrouillée ; Alt+clic la choisit.${autre ? " L'ancienne image de fond de la page redevient un objet." : ""}`
      : "Image en objet : elle se déplace et se redimensionne comme le reste.";
  }

  /** Le verrou du fond (53E) : un bouton du volet, plus seulement Alt+clic. */
  function verrouiller(verrou: boolean) {
    modifier(
      (n) => void verrouillerFond(n, verrou),
      verrou ? "Fond verrouillé : les clics le traversent, il ne bouge plus." : "Fond déverrouillé : il se saisit, se déplace et se redimensionne. Il reste sous tout.",
    );
  }

  // L'opacité se règle d'un geste : un seul Ctrl+Z pour tout le glissement.
  let avant: string | null = null;
  function opaciteEnCours(valeur: number) {
    avant ??= editeur.commencerGeste();
    const n = editeur.schema.annotations.find((x) => x.id === image.id);
    if (n) reglerOpacite(n, valeur);
  }
  function opaciteFinie() {
    if (avant !== null) editeur.finirGeste(avant);
    avant = null;
  }

  async function remplacer() {
    let fichier: string | null;
    try {
      fichier = await api.choisirImageSchema();
    } catch (e) {
      editeur.annonce = `Image refusée : ${messageErreur(e)}`;
      return;
    }
    if (!fichier) return;
    const lue = await chargerImage(fichier);
    const nom = fichier;
    modifier((n) => remplacerImage(n, nom, { largeur: lue?.largeur ?? 0, hauteur: lue?.hauteur ?? 0 }), "Image remplacée : même place, même largeur. Ctrl+Z rend l'ancienne.");
  }

  function ajuster() {
    let fait = false;
    const cible = image.id;
    editeur.agir((s) => {
      fait = ajusterALaPage(s, cible, naturelle);
    });
    editeur.annonce = fait ? "Image ajustée à ce qui est sur la page, sa proportion gardée." : "La page est vide : l'image garde sa place.";
  }

  function retirer() {
    const cible = image.id;
    editeur.agir((s) => {
      s.annotations = s.annotations.filter((n) => n.id !== cible);
    }, "Image retirée du schéma ; son fichier reste dans le coffre. Ctrl+Z pour la remettre.");
    editeur.selection = [];
  }
</script>

<div class="image">
  <header class="tete">
    <span class="vignette" aria-hidden="true"><ImageIcone size={18} /></span>
    <div>
      <h3 class="titre">{titre}</h3>
      <p class="sous-titre">
        {image.fond ? "Image de fond" : "Image"}{naturelle.largeur > 0 ? ` · ${naturelle.largeur.toLocaleString("fr-FR")} × ${naturelle.hauteur.toLocaleString("fr-FR")} px` : ""}
      </p>
    </div>
  </header>

  <label class="ligne">
    <span>Fichier</span>
    <input class="champ code" readonly value="schemas/images/{image.fichier ?? ''}" />
  </label>

  <div class="ligne">
    <span id="place-{id}">Place</span>
    <div class="segments" role="group" aria-labelledby="place-{id}">
      <button type="button" aria-pressed={image.fond === true} data-place="fond" onclick={() => placer(true)}>Fond</button>
      <button type="button" aria-pressed={image.fond !== true} data-place="objet" onclick={() => placer(false)}>Objet</button>
    </div>
{#if image.fond}
      <button type="button" class="verrou" aria-pressed={image.libre !== true} data-verrou={image.libre === true ? "ouvert" : "ferme"} onclick={() => verrouiller(image.libre === true)}>
        {#if image.libre === true}<LockOpen size={14} aria-hidden="true" /> Fond déverrouillé{:else}<Lock size={14} aria-hidden="true" /> Fond verrouillé{/if}
      </button>
      <p class="aide">
        {image.libre === true
          ? "Déverrouillée : elle se saisit, se déplace et se redimensionne, toujours sous tout."
          : "Verrouillée : les clics la traversent, elle ne se déplace pas. Déverrouiller pour la bouger ou la redimensionner."}
      </p>
    {:else}
      <p class="aide">Elle se déplace et se redimensionne comme le reste.</p>
    {/if}
  </div>

  <div class="ligne">
    <span class="entre"><label for="opacite-{id}">Opacité</label><output for="opacite-{id}">{pourcent} %</output></span>
    <input
      id="opacite-{id}"
      type="range"
      min="10"
      max="100"
      step="5"
      value={pourcent}
      aria-valuetext="{pourcent} %"
      oninput={(e) => opaciteEnCours(Number(e.currentTarget.value))}
      onchange={opaciteFinie}
    />
  </div>

  <label class="ligne">
    <span>Description, pour le lecteur d'écran</span>
    <input
      class="champ"
      value={image.texte}
      placeholder={image.fond ? "Vide : l'image est décorative" : "Ce que montre l'image"}
      onchange={(e) => {
        const texte = e.currentTarget.value.trim();
        modifier((n) => (n.texte = texte));
      }}
    />
  </label>

  <label class="case">
    <input type="checkbox" checked={image.inverser === true} onchange={(e) => {
      const coche = e.currentTarget.checked;
      modifier((n) => {
        if (coche) n.inverser = true;
        else delete n.inverser;
      });
    }} />
    <span>En sombre, inverser ses couleurs <span class="precision">(plan noir sur blanc)</span></span>
  </label>

  <div class="actions">
    <button type="button" class="bouton petit" onclick={() => void remplacer()}>Remplacer…</button>
    <button type="button" class="bouton petit" title="L'image couvre ce qui est posé sur la page, sa proportion gardée" onclick={ajuster}>Ajuster à la page</button>
    <span class="ressort"></span>
    <button type="button" class="bouton petit attention" title="Retire l'image du schéma ; son fichier reste dans le coffre" onclick={retirer}>Retirer</button>
  </div>
</div>

<style>
  .image {
    display: grid;
    gap: 12px;
  }

  .tete {
    display: flex;
    align-items: center;
    gap: 10px;
  }

  .vignette {
    display: grid;
    flex: none;
    width: 36px;
    height: 36px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    background: var(--surface-2);
    color: var(--texte-secondaire);
    place-items: center;
  }

  .titre {
    margin: 0;
    font-size: 15px;
    overflow-wrap: anywhere;
  }

  .sous-titre {
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .ligne {
    display: grid;
    gap: 4px;
    min-width: 0;
    font-size: 12px;
  }

  .ligne > span,
  .entre label {
    color: var(--texte-secondaire);
  }

  .entre {
    display: flex;
    justify-content: space-between;
  }

  output {
    font-weight: 700;
  }

  .champ {
    height: 30px;
    font-size: 13px;
  }

  .code {
    font-family: var(--police-code);
    font-size: 12px;
  }

  input[type="range"] {
    width: 100%;
    accent-color: var(--principale);
  }

  .segments {
    display: grid;
    grid-template-columns: 1fr 1fr;
    gap: 2px;
    padding: 2px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    background: var(--surface-2);
  }

  .segments button {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    gap: 4px;
    min-height: 30px;
    border: 1px solid transparent;
    border-radius: 6px;
    background: transparent;
    color: var(--texte);
    font-size: 12px;
  }

  .segments button[aria-pressed="true"] {
    border-color: var(--principale);
    background: var(--navigation-active-fond);
    color: var(--navigation-active-texte);
    font-weight: 600;
  }

  /* Le verrou du fond (53E) : cerné quand il tient, comme un bouton enfoncé. */
  .verrou {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    gap: 6px;
    min-height: 32px;
    padding: 0 12px;
    border: 1px solid var(--bordure);
    border-radius: var(--rayon);
    background: var(--surface);
    color: var(--texte);
    font: inherit;
    font-weight: 600;
    cursor: pointer;
  }

  .verrou[aria-pressed="true"] {
    border-color: var(--principale);
    box-shadow: inset 0 0 0 0.5px var(--principale);
  }

  .verrou:hover {
    background: var(--surface-2);
  }

  .verrou:focus-visible {
    outline: 2px solid var(--focus);
    outline-offset: 1px;
  }

  .segments button:focus-visible {
    outline: 2px solid var(--focus);
    outline-offset: 1px;
  }

  .aide {
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .case {
    display: flex;
    align-items: center;
    gap: 8px;
    font-size: 13px;
  }

  .case input {
    width: 16px;
    height: 16px;
    margin: 0;
    accent-color: var(--principale);
  }

  .precision {
    color: var(--texte-secondaire);
  }

  .actions {
    display: flex;
    flex-wrap: wrap;
    gap: 6px;
  }

  .ressort {
    flex: 1 1 0;
  }

  .attention {
    color: var(--avertissement);
    border-color: var(--avertissement);
  }
</style>
