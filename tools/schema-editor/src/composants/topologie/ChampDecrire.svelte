<script lang="ts">
  import { onMount } from "svelte";

  // La phrase (59A) : en haut du plan, à côté du tiroir. Entrée la fait lire ; Maj+Entrée va à la ligne ; Ctrl+Entrée
  // applique ce qui est montré ; Échap ferme sans rien poser.
  let {
    phrase = $bindable(""),
    hauteur = $bindable(0),
    assistant,
    encours,
    onlire,
    onappliquer,
    onfermer,
  }: {
    phrase: string;
    /** La hauteur du champ : le plan se cadre dessous. */
    hauteur?: number;
    /** L'assistant est là : c'est lui qui lira la phrase. */
    assistant: boolean;
    /** L'assistant lit la phrase : elle ne change plus d'ici là. */
    encours: boolean;
    onlire: () => void;
    onappliquer: () => void;
    onfermer: () => void;
  } = $props();

  let champ = $state<HTMLTextAreaElement>();
  onMount(() => {
    champ?.focus();
    champ?.setSelectionRange(phrase.length, phrase.length);
  });

  function clavier(evenement: KeyboardEvent) {
    if (evenement.key === "Escape") {
      evenement.preventDefault();
      evenement.stopPropagation();
      onfermer();
    } else if (evenement.key === "Enter" && (evenement.ctrlKey || evenement.metaKey)) {
      evenement.preventDefault();
      evenement.stopPropagation();
      onappliquer();
    } else if (evenement.key === "Enter" && !evenement.shiftKey) {
      evenement.preventDefault();
      evenement.stopPropagation();
      if (!encours && phrase.trim()) onlire();
    }
  }
</script>

<div class="champ-decrire" role="group" aria-label="Décrire le réseau en une phrase" data-champ-decrire bind:clientHeight={hauteur}>
  <textarea
    bind:this={champ}
    bind:value={phrase}
    rows="2"
    maxlength="1200"
    spellcheck="true"
    readonly={encours}
    aria-label="Le réseau, en une phrase"
    placeholder="Deux pare-feu vers Internet, deux cœurs, trois switchs d'accès reliés aux deux cœurs…"
    onkeydown={clavier}
  ></textarea>
  <p class="legende" aria-hidden="true">
    <b>Décrire</b>
    <span>{encours ? "L'assistant lit la phrase…" : assistant ? "Entrée : demander à l'assistant" : "Entrée : lire la phrase (sans assistant : nombres et types)"}</span>
    <span class="echap">Échap : fermer</span>
  </p>
</div>

<style>
  .champ-decrire {
    position: absolute;
    z-index: 6;
    top: 64px;
    left: 14px;
    /* Le tiroir flottant : 340 px à 12 px du bord. */
    right: 366px;
    display: flex;
    flex-direction: column;
    gap: 6px;
    max-width: 640px;
    padding: 10px 12px;
    border: 1px solid var(--bordure);
    border-radius: 14px;
    background: var(--surface);
    box-shadow: 0 12px 30px rgb(0 0 0 / 0.22);
  }

  textarea {
    min-height: 44px;
    padding: 8px 10px;
    border: 1.5px solid var(--principale);
    border-radius: 10px;
    outline: none;
    background: var(--fond);
    color: var(--texte);
    font: inherit;
    font-size: 14px;
    line-height: 1.4;
    resize: vertical;
  }

  textarea:focus-visible {
    box-shadow: 0 0 0 2px var(--focus);
  }

  textarea[readonly] {
    color: var(--texte-secondaire);
  }

  .legende {
    display: flex;
    flex-wrap: wrap;
    gap: 4px 12px;
    margin: 0;
    color: var(--texte-secondaire);
    font-size: 12px;
  }

  .legende b {
    color: var(--texte);
  }

  @media (max-width: 620px) {
    .champ-decrire {
      top: 56px;
      left: 8px;
      right: 8px;
      gap: 4px;
      max-width: none;
      padding: 8px;
    }

    textarea {
      min-height: 40px;
      padding: 6px 8px;
      font-size: 13px;
    }

    /* À l'étroit, une ligne d'aide : Échap reste une touche, sans le dire. */
    .legende b,
    .legende .echap {
      display: none;
    }
  }
</style>
