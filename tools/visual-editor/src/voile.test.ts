// Le voile de la bascule vers Écrire : posé avant que la page ne se montre, effacé en fondu une fois à l'écran.

import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { CLASSE_VOILE, type ImageDuVoile, PART_DU_DEPART, PATIENCE_VOILE, STYLE_VOILE, Voile } from "./voile";

/** Une image de page pour les essais : elle dit ce qu'on lui a fait. */
function nouvelleImage(decodage: Promise<void> = Promise.resolve()) {
  const fondus: { images: Keyframe[]; rythme: KeyframeAnimationOptions; finir: () => void }[] = [];
  const image = {
    src: "",
    className: "",
    style: { cssText: "", transform: "" },
    retiree: false,
    decode: () => decodage,
    animate(images: Keyframe[], rythme: KeyframeAnimationOptions) {
      let finir = () => {};
      const finished = new Promise<unknown>((resolve) => {
        finir = () => resolve(undefined);
      });
      fondus.push({ images, rythme, finir });
      return { finished };
    },
    remove() {
      image.retiree = true;
    },
  };
  return { image, fondus };
}

function nouveauVoile(image: ImageDuVoile) {
  const posees: ImageDuVoile[] = [];
  const arrivees: { images: Keyframe[]; rythme: KeyframeAnimationOptions; annulee: boolean }[] = [];
  const texte = {
    animate(images: Keyframe[], rythme: KeyframeAnimationOptions) {
      const arrivee = { images, rythme, annulee: false };
      arrivees.push(arrivee);
      return { cancel: () => void (arrivee.annulee = true) };
    },
  };
  const voile = new Voile({ creerImage: () => image, poser: (posee) => posees.push(posee), textes: () => [texte] });
  return { voile, posees, arrivees };
}

describe("le voile de la bascule", () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it("se pose sur toute la vue, sans prendre la souris, avec l'image de la lecture", async () => {
    const { image } = nouvelleImage();
    const { voile, posees } = nouveauVoile(image);
    voile.poser("data:image/jpeg;base64,AAAA", 200);
    expect(posees).toEqual([image]);
    expect(image.src).toBe("data:image/jpeg;base64,AAAA");
    expect(image.className).toBe(CLASSE_VOILE);
    expect(image.style.cssText).toBe(STYLE_VOILE);
    expect(STYLE_VOILE).toContain("pointer-events:none");
    expect(STYLE_VOILE).toContain("position:fixed");
    expect(voile.pose).toBe(true);
    await voile.quandPret();
  });

  it("suit le texte quand il n'a pas pu aller tout à fait à l'ancre", () => {
    const { image } = nouvelleImage();
    const { voile } = nouveauVoile(image);
    voile.poser("data:,", 200);
    voile.decaler(24);
    expect(image.style.transform).toBe("translateY(24px)");
    voile.decaler(0.2);
    expect(image.style.transform).toBe("");
  });

  it("s'efface sur la feuille, puis le texte paraît, sans que les deux se voient ensemble (rangée 42B)", async () => {
    const { image, fondus } = nouvelleImage();
    const { voile, arrivees } = nouveauVoile(image);
    voile.poser("data:,", 220);
    voile.lever();
    expect(fondus).toHaveLength(1);
    expect(fondus[0]?.images).toEqual([{ opacity: 1 }, { opacity: 0 }]);
    // Le voile part en 90 ms ; le texte reste caché jusque-là, puis paraît pendant les 130 ms qui restent.
    expect(fondus[0]?.rythme.duration).toBeCloseTo(90);
    expect(arrivees).toHaveLength(1);
    expect(arrivees[0]?.rythme.duration).toBe(220);
    expect(arrivees[0]?.images).toEqual([{ opacity: 0 }, { opacity: 0, offset: PART_DU_DEPART }, { opacity: 1 }]);
    expect(PART_DU_DEPART * 220).toBeCloseTo(90);
    expect(image.retiree).toBe(false);
    fondus[0]?.finir();
    await vi.runAllTimersAsync();
    expect(image.retiree).toBe(true);
    expect(voile.pose).toBe(false);
    expect(arrivees[0]?.annulee).toBe(false);
  });

  it("rend le texte tout de suite à un geste pendant le relais", () => {
    const { image } = nouvelleImage();
    const { voile, arrivees } = nouveauVoile(image);
    voile.poser("data:,", 220);
    voile.lever();
    voile.retirer();
    expect(arrivees[0]?.annulee).toBe(true);
    expect(image.retiree).toBe(true);
  });

  it("s'efface seul quand la page ne dit pas où est son texte", () => {
    const { image, fondus } = nouvelleImage();
    const voile = new Voile({ creerImage: () => image, poser: () => {} });
    voile.poser("data:,", 220);
    voile.lever();
    expect(fondus).toHaveLength(1);
  });

  it("s'en va d'un coup sans fondu (animations coupées), à un geste, ou au bout de sa patience", () => {
    const sans = nouvelleImage();
    const coupe = nouveauVoile(sans.image);
    coupe.voile.poser("data:,", 0);
    coupe.voile.lever();
    expect(sans.fondus).toHaveLength(0);
    expect(sans.image.retiree).toBe(true);

    const oublie = nouvelleImage();
    const patient = nouveauVoile(oublie.image);
    patient.voile.poser("data:,", 200);
    vi.advanceTimersByTime(PATIENCE_VOILE - 1);
    expect(oublie.image.retiree).toBe(false);
    vi.advanceTimersByTime(1);
    expect(oublie.image.retiree).toBe(true);

    const touche = nouvelleImage();
    const geste = nouveauVoile(touche.image);
    geste.voile.poser("data:,", 200);
    geste.voile.retirer();
    expect(touche.image.retiree).toBe(true);
    geste.voile.lever();
    expect(touche.fondus).toHaveLength(0);
  });

  it("ne retient pas la page si son image ne se décode pas", async () => {
    const { image } = nouvelleImage(Promise.reject(new Error("illisible")));
    const { voile } = nouveauVoile(image);
    voile.poser("data:,", 200);
    await voile.quandPret();
    expect(image.retiree).toBe(true);
    expect(voile.pose).toBe(false);
  });
});
