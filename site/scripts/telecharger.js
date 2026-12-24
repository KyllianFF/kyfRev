// Copier le lien pour un PC, et montrer la suite quand un fichier part.
import { el } from "./outils.js";

async function copier(bouton) {
  const texte = bouton.dataset.copier;
  const avant = bouton.textContent;
  try {
    await navigator.clipboard.writeText(texte);
  } catch {
    // Presse-papiers refusé : le lien s'écrit à la place du bouton, déjà choisi, à copier à la main.
    const champ = el("input", { type: "text", class: "lien-a-copier", readonly: true, value: texte, "aria-label": "Lien à copier" });
    bouton.replaceWith(champ);
    champ.select();
    return;
  }
  bouton.textContent = "Lien copié";
  setTimeout(() => (bouton.textContent = avant), 2500);
}

export function monterTelechargement(page) {
  for (const bouton of page.querySelectorAll("[data-copier]")) {
    bouton.setAttribute("aria-live", "polite");
    bouton.addEventListener("click", () => copier(bouton));
  }

  const section = page.querySelector("#telecharger");
  const depart = page.querySelector("[data-depart]");
  for (const lien of page.querySelectorAll("[data-telecharge]")) {
    lien.addEventListener("click", () => {
      // Le fichier part par le lien lui-même ; la page montre ce qui vient après, avertissement de Windows compris.
      setTimeout(() => {
        depart.hidden = false;
        if (!section.contains(lien)) section.focus({ preventScroll: true });
        depart.scrollIntoView({ block: "center" });
      }, 300);
    });
  }
}
