// Chaque simulation se monte à part : si l'une échoue, les autres et la page restent.
import { monterEcrire } from "./ecrire.js";
import { monterMethode } from "./methode.js";
import { monterPanne } from "./panne.js";
import { monterReviser } from "./reviser.js";
import { monterTelechargement } from "./telecharger.js";

for (const [selecteur, monter] of [
  ["body", monterTelechargement],
  ["[data-reviser]", monterReviser],
  ["#methode", monterMethode],
  ["[data-ecrire]", monterEcrire],
  ["[data-panne]", monterPanne],
]) {
  const element = document.querySelector(selecteur);
  try {
    if (element) monter(element);
  } catch (erreur) {
    console.error(`La simulation ${selecteur} n'a pas démarré.`, erreur);
  }
}
