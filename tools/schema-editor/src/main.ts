import { mount } from "svelte";
import VueSchemas from "./composants/topologie/VueSchemas.svelte";
import { api, type DepuisHote, recevoir, signaler } from "./lib/api";
import { suivreLesChamps } from "./lib/fin";
import { lireImagesAvec } from "./lib/topologie/images";
import "./page.css";

// Les images des schémas (37C) se lisent dans le coffre, par l'application.
lireImagesAvec((fichier) => api.lireImageSchema(fichier));

const vue = (window as unknown as { chrome: { webview: EventTarget } }).chrome.webview;
vue.addEventListener("message", (evenement) => recevoir((evenement as MessageEvent<DepuisHote>).data));
suivreLesChamps(document);

const ilot = document.getElementById("ilot");
if (ilot) {
  mount(VueSchemas, {
    target: ilot,
    props: {
      onouvrirfiche: (id: string) => {
        void api.ouvrirFiche(id);
      },
    },
  });
}
signaler("ready");
