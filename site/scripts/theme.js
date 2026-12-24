// Le thème suit le système ; le bouton de l'en-tête en change, et ce choix est retenu dans ce navigateur seulement.
// L'appareil se reconnaît ici aussi : kyfRev ne s'installe que sous Windows, et ailleurs la page ne propose aucun fichier.
// Chargé avant la page, pour qu'elle ne paraisse jamais dans l'autre thème ni avec le mauvais bouton.
(() => {
  "use strict";
  const racine = document.documentElement;
  const systeme = matchMedia("(prefers-color-scheme: dark)");
  const CLE = "kyfrev-theme";
  const lire = () => {
    try {
      return localStorage.getItem(CLE);
    } catch {
      return null; // Stockage refusé par le navigateur : on suit le système.
    }
  };
  const retenir = (theme) => {
    try {
      if (theme) localStorage.setItem(CLE, theme);
      else localStorage.removeItem(CLE);
    } catch {
      racine.dataset.themeNonRetenu = "";
    }
  };
  const actuel = () => racine.dataset.theme ?? (systeme.matches ? "sombre" : "clair");
  const nommer = () => {
    for (const bouton of document.querySelectorAll("[data-theme-bascule]")) {
      bouton.setAttribute("aria-label", actuel() === "sombre" ? "Passer au thème clair" : "Passer au thème sombre");
    }
  };

  racine.classList.add("js");
  // Un appareil que le navigateur ne nomme pas voit la page de tous, avec le téléchargement.
  const appareil = navigator.userAgentData?.platform || navigator.userAgent;
  if (!/windows/i.test(appareil) && /android|iphone|ipad|mac|linux|cros|chrome os/i.test(appareil)) racine.classList.add("est-hors-windows");
  const choisi = lire();
  if (choisi === "clair" || choisi === "sombre") racine.dataset.theme = choisi;

  systeme.addEventListener("change", nommer);
  document.addEventListener("DOMContentLoaded", () => {
    nommer();
    for (const bouton of document.querySelectorAll("[data-theme-bascule]")) {
      bouton.addEventListener("click", () => {
        const voulu = actuel() === "sombre" ? "clair" : "sombre";
        const commeLeSysteme = (voulu === "sombre") === systeme.matches;
        if (commeLeSysteme) delete racine.dataset.theme;
        else racine.dataset.theme = voulu;
        retenir(commeLeSysteme ? null : voulu);
        nommer();
      });
    }
  });
})();
