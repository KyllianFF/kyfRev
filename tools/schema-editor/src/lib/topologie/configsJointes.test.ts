import { describe, expect, it } from "vitest";
import { comparerLignes, dateDeLaConfig, ORIGINES } from "./configsJointes.svelte";

describe("configurations jointes (35B)", () => {
  it("datées comme on les lit, avec leur origine", () => {
    expect(dateDeLaConfig("2026-11-28T14:02:00")).toBe("28/11/2026, 14:02");
    expect(dateDeLaConfig("hier")).toBe("hier");
    expect(ORIGINES.importee).toBe("importée");
  });

  it("se comparent ligne à ligne", () => {
    expect(comparerLignes("hostname A\n!\nvlan 10\nend", "hostname A\r\n!\r\nvlan 20\r\nend")).toEqual([
      { genre: "egale", texte: "hostname A" },
      { genre: "egale", texte: "!" },
      { genre: "retiree", texte: "vlan 10" },
      { genre: "ajoutee", texte: "vlan 20" },
      { genre: "egale", texte: "end" },
    ]);
    expect(comparerLignes("a\nb", "")).toEqual([
      { genre: "retiree", texte: "a" },
      { genre: "retiree", texte: "b" },
      { genre: "ajoutee", texte: "" },
    ]);
    expect(comparerLignes("", "x")).toEqual([
      { genre: "retiree", texte: "" },
      { genre: "ajoutee", texte: "x" },
    ]);
    const long = Array.from({ length: 6001 }, (_, i) => `l${i}`).join("\n");
    expect(comparerLignes(long, "z").filter((l) => l.genre === "ajoutee")).toEqual([{ genre: "ajoutee", texte: "z" }]);
  });
});
