// Le petit Markdown de la simulation « Écrire » : titres, gras, italique, listes à puces, paragraphes. Rend des données,
// jamais du HTML : la page en fait des éléments un à un, et rien de ce qui est tapé n'est interprété.

/** Un texte en morceaux : [{ texte, gras, italique }]. Un signe sans son pareil reste écrit tel quel. */
export function lireLigne(ligne, gras = false, italique = false) {
  const trouve = /\*\*(?=\S)(.+?)(?<=\S)\*\*(?!\*)|\*(?=[^\s*])(.+?)(?<=[^\s*])\*(?!\*)/.exec(ligne);
  if (!trouve) return ligne ? [{ texte: ligne, gras, italique }] : [];
  const enGras = trouve[1] !== undefined;
  return [
    ...(trouve.index > 0 ? [{ texte: ligne.slice(0, trouve.index), gras, italique }] : []),
    ...lireLigne(trouve[1] ?? trouve[2], gras || enGras, italique || !enGras),
    ...lireLigne(ligne.slice(trouve.index + trouve[0].length), gras, italique),
  ];
}

/** Un texte en blocs : { genre: "titre" | "texte" | "liste", niveau?, morceaux? , points? }. */
export function lire(markdown) {
  const blocs = [];
  let suite = null;
  for (const ligne of markdown.replace(/\r\n?/g, "\n").split("\n")) {
    const titre = /^(#{1,3})\s+(.+?)\s*$/.exec(ligne);
    const point = /^\s*[-*]\s+(.*)$/.exec(ligne);
    if (!ligne.trim()) {
      suite = null;
    } else if (titre) {
      blocs.push({ genre: "titre", niveau: titre[1].length, morceaux: lireLigne(titre[2]) });
      suite = null;
    } else if (point) {
      if (suite?.genre !== "liste") blocs.push((suite = { genre: "liste", points: [] }));
      suite.points.push(lireLigne(point[1].trim()));
    } else if (suite?.genre === "texte") {
      suite.brut += ` ${ligne.trim()}`;
      suite.morceaux = lireLigne(suite.brut);
    } else {
      blocs.push((suite = { genre: "texte", brut: ligne.trim(), morceaux: lireLigne(ligne.trim()) }));
    }
  }
  return blocs;
}

/** Entoure un texte d'un signe, les espaces de bord dehors : « ** mot** » ne serait pas du gras. */
function entourer(signe, texte) {
  const [, avant, corps, apres] = /^(\s*)(.*?)(\s*)$/s.exec(texte);
  return corps ? `${avant}${signe}${corps}${signe}${apres}` : texte;
}

/** Les morceaux voisins de même valeur, réunis. */
function grouper(morceaux, cle) {
  const groupes = [];
  for (const m of morceaux) {
    if (groupes.length > 0 && Boolean(groupes.at(-1)[0][cle]) === Boolean(m[cle])) groupes.at(-1).push(m);
    else groupes.push([m]);
  }
  return groupes;
}

/** Des morceaux en Markdown. */
export const ecrireLigne = (morceaux) =>
  grouper(morceaux, "gras")
    .map((groupe) => {
      const dedans = grouper(groupe, "italique")
        .map((g) => {
          const texte = g.map((m) => m.texte).join("");
          return g[0].italique ? entourer("*", texte) : texte;
        })
        .join("");
      return groupe[0].gras ? entourer("**", dedans) : dedans;
    })
    .join("");

export const ecrire = (blocs) =>
  blocs
    .map((bloc) => {
      if (bloc.genre === "titre") return `${"#".repeat(bloc.niveau)} ${ecrireLigne(bloc.morceaux).trim()}`;
      if (bloc.genre === "liste") return bloc.points.map((point) => `- ${ecrireLigne(point).trim()}`).join("\n");
      return ecrireLigne(bloc.morceaux).trim();
    })
    .filter((texte) => texte && !/^#+\s*$/.test(texte))
    .join("\n\n");

/** Les groupes de mots en gras, hors des titres : ce sont les trous de la révision. */
export function trous(blocs) {
  const lignes = blocs.flatMap((b) => (b.genre === "liste" ? b.points : b.genre === "texte" ? [b.morceaux] : []));
  return lignes.flatMap((ligne) => {
    const trouves = [];
    let avant = false;
    for (const m of ligne) {
      if (m.gras && avant) trouves[trouves.length - 1] += m.texte;
      else if (m.gras) trouves.push(m.texte);
      avant = m.gras;
    }
    return trouves;
  });
}
