// Aperçu d'un schéma réseau en SVG nettoyé (vue Schémas réseau, D40). Rangé
// avec le module (D61) : le reste de l'application ne le charge pas.

import DOMPurify from "dompurify";
import { dessinerSchema } from "./dessin";
import type { Schema, Vue } from "./modele";

/**
 * Le schéma tel que la vignette de l'accueil le dessine (56B) : sans ce qui ne se lit pas à cette taille (adresses,
 * ports, VLAN, noms et débits des câbles). Les noms des équipements restent. C'est une copie : le schéma n'est pas touché.
 */
export function schemaDeVignette(schema: Schema): Schema {
  return {
    ...schema,
    liens: schema.liens.map(({ libelles: _libelles, ...lien }) => lien),
    affichage: { ...schema.affichage, densite: "epure", ports: false, vlans: false, adresses: false, nomsCables: false, debitFaisceaux: false },
  };
}

/** La vignette d'un schéma sur l'accueil : son aperçu, allégé. */
export function vignetteSchema(schema: Schema, page?: string): string {
  return apercuSchema(schemaDeVignette(schema), undefined, false, page);
}

/** L'aperçu d'un schéma ; un schéma à plusieurs pages montre `page` (sinon sa première), avec ses renvois. */
export function apercuSchema(schema: Schema, vue?: Vue, legende = false, page?: string): string {
  return DOMPurify.sanitize(
    dessinerSchema(schema, { ...(vue ? { vue } : {}), legende, ...(page !== undefined ? { page } : {}) }),
    { USE_PROFILES: { svg: true, svgFilters: true } },
  );
}
