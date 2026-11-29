// Les formules que la lecture de kyfRev ne sait pas dessiner elle-même (WpfMath) : KaTeX les
// compose dans la page cachée, puis elles deviennent une image comme un schéma. Une image SVG
// ne charge rien du dehors : la feuille de KaTeX et les polices qu'elle emploie y entrent
// écrites en toutes lettres.

/** Une face de police de la feuille de KaTeX : sa famille, et la règle entière. */
export type Face = { famille: string; regle: string };

/** La feuille de KaTeX, séparée en ses faces de police et le reste. */
export function separe(feuille: string): { faces: Face[]; reste: string } {
  const faces: Face[] = [];
  const reste = feuille.replace(/@font-face\s*\{[^}]*\}/g, (regle) => {
    const famille = /font-family:\s*["']?([\w-]+)/.exec(regle)?.[1];
    if (famille) faces.push({ famille, regle: woff2Seulement(regle) });
    return "";
  });
  return { faces, reste };
}

/** WebView2 n'a besoin que du WOFF2 : les deux autres formats ne seraient jamais lus. */
export function woff2Seulement(regle: string): string {
  return regle.replace(/,\s*url\([^)]*\.woff\) format\("woff"\)|,\s*url\([^)]*\.ttf\) format\("truetype"\)/g, "");
}

/** Le nom du fichier d'une police dans la feuille (`fonts/KaTeX_Main-Regular.woff2`), sans son dossier. */
function fichier(chemin: string): string {
  return chemin.slice(chemin.lastIndexOf("/") + 1);
}

/** Les adresses des polices d'une règle, chacune remplacée par ce que donne `adresse` de son nom de fichier. */
export function readresse(regle: string, adresse: (nom: string) => string | undefined): string {
  return regle.replace(/url\(([^)]+)\)/g, (tout, chemin: string) => {
    const nouvelle = adresse(fichier(chemin.replace(/["']/g, "")));
    return nouvelle ? `url(${nouvelle})` : tout;
  });
}

/** La première famille d'une liste de polices calculée, sans guillemets. */
export function premiereFamille(liste: string): string {
  return (liste.split(",")[0] ?? "").trim().replace(/^["']|["']$/g, "");
}

/** Le style de la formule : la taille du texte (sans l'agrandissement habituel de KaTeX) et sa couleur. */
export const CLASSE = "kyf-formule";

export const AJUSTEMENTS = `.${CLASSE} .katex{font-size:1em}.${CLASSE} .katex-display{margin:0}`;

/** Une couleur sûre à écrire dans un style : `#rrggbb`, sinon le noir. */
export function couleurSure(couleur: string): string {
  return /^#[0-9a-f]{6}$/i.test(couleur) ? couleur : "#000000";
}

/** Une taille sûre, en pixels : entre 4 et 200. */
export function tailleSure(taille: number): number {
  return Number.isFinite(taille) ? Math.min(200, Math.max(4, taille)) : 16;
}

/**
 * Le SVG qui montre la formule déjà composée : son HTML (en XHTML), la feuille de KaTeX et ses
 * polices, à l'intérieur d'un objet étranger de la taille mesurée.
 */
export function enveloppe(xhtml: string, feuille: string, largeur: number, hauteur: number): string {
  const style = feuille.replaceAll("]]>", "");
  return (
    `<svg xmlns="http://www.w3.org/2000/svg" width="${largeur}" height="${hauteur}" viewBox="0 0 ${largeur} ${hauteur}">` +
    `<style><![CDATA[${style}]]></style>` +
    `<foreignObject x="0" y="0" width="${largeur}" height="${hauteur}">${xhtml}</foreignObject></svg>`
  );
}
