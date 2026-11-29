import { describe, expect, it } from "vitest";
import { couleurSure, enveloppe, premiereFamille, readresse, separe, tailleSure, woff2Seulement } from "./formules";

const FEUILLE =
  '@font-face{font-family:KaTeX_AMS;font-weight:400;src:url(fonts/KaTeX_AMS-Regular.woff2) format("woff2"),url(fonts/KaTeX_AMS-Regular.woff) format("woff"),url(fonts/KaTeX_AMS-Regular.ttf) format("truetype")}' +
  ".katex{font-size:1.21em}" +
  '@font-face{font-family:"KaTeX_Main";src:url(fonts/KaTeX_Main-Regular.woff2) format("woff2")}';

describe("les formules de la page cachée", () => {
  it("sépare les faces de police du reste de la feuille, en ne gardant que le WOFF2", () => {
    const { faces, reste } = separe(FEUILLE);

    expect(faces.map((face) => face.famille)).toEqual(["KaTeX_AMS", "KaTeX_Main"]);
    expect(faces[0]?.regle).not.toContain(".woff)");
    expect(faces[0]?.regle).not.toContain(".ttf");
    expect(reste).toBe(".katex{font-size:1.21em}");
  });

  it("garde une règle qui n'a que le WOFF2", () => {
    const regle = '@font-face{src:url(a.woff2) format("woff2")}';
    expect(woff2Seulement(regle)).toBe(regle);
  });

  it("donne à chaque police l'adresse choisie, et laisse celle qu'il ne connaît pas", () => {
    const regle = 'src:url(fonts/KaTeX_AMS-Regular.woff2) format("woff2"),url("fonts/Autre.woff2")';
    const adresse = (nom: string) => (nom === "KaTeX_AMS-Regular.woff2" ? "data:font/woff2;base64,AAAA" : undefined);

    expect(readresse(regle, adresse)).toBe('src:url(data:font/woff2;base64,AAAA) format("woff2"),url("fonts/Autre.woff2")');
    expect(readresse(regle, (nom) => `polices/${nom}`)).toBe('src:url(polices/KaTeX_AMS-Regular.woff2) format("woff2"),url(polices/Autre.woff2)');
  });

  it("lit la première famille d'une liste calculée", () => {
    expect(premiereFamille('"KaTeX_Main", "Times New Roman", serif')).toBe("KaTeX_Main");
    expect(premiereFamille("KaTeX_Math")).toBe("KaTeX_Math");
    expect(premiereFamille("")).toBe("");
  });

  it("n'écrit dans un style qu'une couleur et une taille sûres", () => {
    expect(couleurSure("#1A2b3c")).toBe("#1A2b3c");
    expect(couleurSure("red;background:url(x)")).toBe("#000000");
    expect(tailleSure(17)).toBe(17);
    expect(tailleSure(1)).toBe(4);
    expect(tailleSure(5000)).toBe(200);
    expect(tailleSure(Number.NaN)).toBe(16);
  });

  it("met la formule et sa feuille dans un SVG de la taille mesurée", () => {
    const svg = enveloppe('<div xmlns="http://www.w3.org/1999/xhtml">x</div>', ".a>b{color:red}]]>", 30, 12);

    expect(svg).toContain('width="30" height="12" viewBox="0 0 30 12"');
    expect(svg).toContain("<style><![CDATA[.a>b{color:red}]]></style>");
    expect(svg).toContain('<foreignObject x="0" y="0" width="30" height="12"><div xmlns="http://www.w3.org/1999/xhtml">x</div></foreignObject>');
    expect(svg.indexOf("]]>")).toBe(svg.lastIndexOf("]]>"));
  });
});
