// L'entrée de la feuille : la durée que l'application donne à la page.

import { describe, expect, it, vi } from "vitest";
import { apresDessin, dureeEnMs } from "./entree";

describe("la durée d'entrée de la feuille", () => {
  it("se lit en millisecondes ou en secondes", () => {
    expect(dureeEnMs("220ms")).toBe(220);
    expect(dureeEnMs(" 220ms ")).toBe(220);
    expect(dureeEnMs("0.22s")).toBeCloseTo(220);
  });

  it("est nulle quand les animations sont coupées, ou quand elle manque", () => {
    expect(dureeEnMs("0ms")).toBe(0);
    expect(dureeEnMs("")).toBe(0);
    expect(dureeEnMs("vite")).toBe(0);
    expect(dureeEnMs("-220ms")).toBe(0);
  });
});

describe("la réponse après le dessin", () => {
  it("vient deux images plus tard, une seule fois", () => {
    vi.useFakeTimers();
    try {
      const images: FrameRequestCallback[] = [];
      const vue = { requestAnimationFrame: (rappel: FrameRequestCallback) => images.push(rappel) };
      let reponses = 0;
      apresDessin(() => reponses++, vue, 150);
      images.shift()?.(0);
      expect(reponses).toBe(0);
      images.shift()?.(0);
      expect(reponses).toBe(1);
      vi.advanceTimersByTime(500);
      expect(reponses).toBe(1);
    } finally {
      vi.useRealTimers();
    }
  });

  it("vient quand même au bout de sa patience, si la page ne dessine pas", () => {
    vi.useFakeTimers();
    try {
      const images: FrameRequestCallback[] = [];
      const vue = { requestAnimationFrame: (rappel: FrameRequestCallback) => images.push(rappel) };
      let reponses = 0;
      apresDessin(() => reponses++, vue, 150);
      vi.advanceTimersByTime(149);
      expect(reponses).toBe(0);
      vi.advanceTimersByTime(1);
      expect(reponses).toBe(1);
      images.shift()?.(0);
      images.shift()?.(0);
      expect(reponses).toBe(1);
    } finally {
      vi.useRealTimers();
    }
  });
});
