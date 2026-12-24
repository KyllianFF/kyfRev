// L'indice d'un trou quand on hésite, porté de src/KyfRev.Presentation.Wpf/Pages/HoleHint.cs : 30 %, 50 % puis 70 % des
// lettres de chaque mot, à leur place. Un palier ajoute des lettres sans changer celles déjà montrées. Le même trou garde le
// même indice toute la journée.

export const PARTS = [0.3, 0.5, 0.7];

export const lettresMontrees = (longueur, part) => (longueur < 3 ? 0 : Math.min(Math.max(Math.round(longueur * part), 1), longueur - 1));

function graine(texte) {
  let h = 2166136261;
  for (let i = 0; i < texte.length; i++) h = Math.imul(h ^ texte.charCodeAt(i), 16777619) >>> 0;
  return h === 0 ? 0x9e3779b9 : h;
}

function placesMontrees(longueur, part, depart) {
  const ordre = Array.from({ length: longueur }, (_, i) => i);
  let etat = depart;
  for (let dernier = longueur - 1; dernier > 0; dernier--) {
    etat = (etat ^ (etat << 13)) >>> 0;
    etat = (etat ^ (etat >>> 17)) >>> 0;
    etat = (etat ^ (etat << 5)) >>> 0;
    const autre = etat % (dernier + 1);
    [ordre[dernier], ordre[autre]] = [ordre[autre], ordre[dernier]];
  }
  return new Set(ordre.slice(0, lettresMontrees(longueur, part)));
}

/** Les signes de l'indice : chaque lettre, et si elle se voit. Espaces et ponctuation se voient toujours. */
export function indice(attendu, cle, jourIso, palier) {
  const part = PARTS[Math.min(Math.max(palier, 0), PARTS.length - 1)];
  const signes = [];
  let mot = 0;
  for (const morceau of attendu.match(/[\p{L}\p{N}]+|[^\p{L}\p{N}]/gu) ?? []) {
    if (!/[\p{L}\p{N}]/u.test(morceau)) {
      signes.push({ signe: morceau, lettre: false, vu: true });
      continue;
    }
    const vues = placesMontrees(morceau.length, part, graine(`${cle}|${jourIso}|${mot++}`));
    for (let i = 0; i < morceau.length; i++) signes.push({ signe: morceau[i], lettre: true, vu: vues.has(i) });
  }
  return signes;
}

export const ecrit = (signes) => signes.map((s) => (s.vu ? s.signe : "_")).join("");
