// Annuler et rétablir : une pile d'états. Ce qui se tape d'affilée ne fait qu'une étape, comme dans l'éditeur de kyfRev.
const PAUSE = 500;
const LIMITE = 200;

export function creerHistorique(depart) {
  let etats = [depart];
  let rang = 0;
  let dernier = null;
  return {
    get peutAnnuler() {
      return rang > 0;
    },
    get peutRetablir() {
      return rang < etats.length - 1;
    },
    /** Garde un nouvel état. `suite` : ce qui se répète (« frappe », « efface ») se réunit tant qu'on ne s'arrête pas. */
    noter(etat, { suite = null, heure = Date.now() } = {}) {
      const reuni = suite !== null && dernier?.suite === suite && heure - dernier.heure < PAUSE && rang > 0 && rang === etats.length - 1;
      etats = [...etats.slice(0, reuni ? rang : rang + 1), etat].slice(-LIMITE);
      rang = etats.length - 1;
      dernier = { suite, heure };
    },
    /** Le curseur a bougé : la frappe qui suit fera une étape à elle. L'état gardé prend la nouvelle sélection. */
    marquer(etat) {
      etats[rang] = etat;
      dernier = null;
    },
    annuler() {
      dernier = null;
      return rang > 0 ? etats[--rang] : null;
    },
    retablir() {
      dernier = null;
      return rang < etats.length - 1 ? etats[++rang] : null;
    },
  };
}
