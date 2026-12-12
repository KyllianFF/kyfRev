// Dossier technique d'un schéma (35A) : un document qui réunit ses pages, le plan d'adressage, les VLAN, l'inventaire,
// les ports de chaque switch, les configurations jointes et, si on le veut, les fiches qui le citent (en annexe) et le
// diagnostic. Tout est tiré du schéma : rien à recopier. Un seul modèle sert à l'aperçu de la fenêtre et au texte
// Markdown que l'application imprime (PDF), met en page web ou enregistre tel quel. Rien n'est envoyé nulle part.

import { api, type ConfigJointe } from "../api";
import { pluriel } from "../format";
import { ipv4, planIp, type SousReseau } from "./adressage";
import { definition } from "./catalogue";
import { adresseAffichee } from "./dessin";
import { diagnostiquer } from "./diagnostic";
import { chargerImages } from "./images";
import { type Equipement, equipementDe, type Interface, liensDeLInterface, type Schema, STATUTS, type Vue } from "./modele";
import { nomDeLaPage, pagesDeLEquipement } from "./pages";
import { dimensionsSvg, echelleImpression, enPng, feuillesAImprimer, svgAutonome } from "./sorties";
import { champsDe } from "./vlans";

/** Les parties du dossier, dans l'ordre proposé par défaut. */
export type CleSection = "garde" | "schema" | "adressage" | "vlan" | "inventaire" | "ports" | "configs" | "fiches" | "diagnostic";

/** Une partie du dossier, cochée ou non, à sa place dans l'ordre choisi. */
export type ChoixSection = { cle: CleSection; coche: boolean };

/** Les noms des parties, tels que la fenêtre et le sommaire les disent. */
export const NOMS_SECTIONS: Record<CleSection, string> = {
  garde: "Page de garde et sommaire",
  schema: "Pages du schéma",
  adressage: "Plan d'adressage",
  vlan: "VLAN",
  inventaire: "Inventaire",
  ports: "Ports par switch",
  configs: "Configurations jointes",
  fiches: "Fiches liées",
  diagnostic: "Diagnostic",
};

/** Le contenu coché par défaut : tout, sauf les fiches liées (en annexe, à la demande) et le diagnostic. */
export const SECTIONS_PAR_DEFAUT: readonly ChoixSection[] = [
  { cle: "garde", coche: true },
  { cle: "schema", coche: true },
  { cle: "adressage", coche: true },
  { cle: "vlan", coche: true },
  { cle: "inventaire", coche: true },
  { cle: "ports", coche: true },
  { cle: "configs", coche: true },
  { cle: "fiches", coche: false },
  { cle: "diagnostic", coche: false },
];

/** Le format du fichier : PDF (par la fenêtre « Imprimer »), page web d'un seul fichier, ou Markdown (un dossier). */
export type FormatDossier = "pdf" | "web" | "markdown";

export const FORMATS_DOSSIER: { valeur: FormatDossier; nom: string; aide: string; action: string }[] = [
  {
    valeur: "pdf",
    nom: "PDF",
    aide: "PDF : la fenêtre « Imprimer » s'ouvre ; choisissez « Microsoft Print to PDF » pour l'enregistrer.",
    action: "Enregistrer le PDF…",
  },
  {
    valeur: "web",
    nom: "Page web",
    aide: "Page web : un seul fichier, images comprises, à ouvrir dans n'importe quel navigateur.",
    action: "Enregistrer la page web…",
  },
  {
    valeur: "markdown",
    nom: "Markdown",
    aide: "Markdown : un dossier, le texte et une image par page du schéma, à relire et compléter dans kyfRev.",
    action: "Enregistrer le dossier…",
  },
];

/** Les pages du schéma, sur le papier : en paysage (l'image tourne d'un quart de tour sur la feuille) ou en portrait. */
export type SensSchema = "paysage" | "portrait";

/** Un morceau de page : titre, paragraphe, liste, tableau, image d'une page du schéma, code, ou texte Markdown repris tel quel. */
export type Bloc =
  | { genre: "titre"; niveau: 1 | 2 | 3; texte: string }
  | { genre: "texte"; texte: string; discret?: boolean }
  | { genre: "liste"; elements: string[]; numerotee?: boolean }
  | { genre: "tableau"; entetes: string[]; lignes: string[][] }
  | { genre: "image"; fichier: string; titre: string; page: string }
  | { genre: "code"; texte: string }
  | { genre: "markdown"; texte: string };

/** Une page du dossier (le Markdown les sépare par un saut de page). Une longue page en fait plusieurs à l'impression. */
export type PageDossier = { section: CleSection; titre: string; blocs: Bloc[] };

/** Une configuration jointe, avec son texte. */
export type ConfigLue = { equipement: string; config: ConfigJointe; texte: string };

/** Une fiche qui cite le schéma, avec son texte, pour l'annexe. */
export type FicheLiee = { titre: string; corps: string };

/** Ce que le dossier reprend, au-delà du schéma : ce que l'application seule peut lire dans le coffre. */
export type Annexes = { configs: readonly ConfigLue[]; fiches: readonly FicheLiee[]; nombreFiches: number };

/** Ce que l'on règle dans la fenêtre. */
export type Reglages = {
  titre: string;
  sousTitre: string;
  auteur: string;
  /** La date de la page de garde, déjà écrite (« 28/11/2026 »). */
  date: string;
  sections: readonly ChoixSection[];
};

/** Le titre proposé : « Réseau du lycée — dossier technique ». */
export const titreParDefaut = (schema: Pick<Schema, "titre">): string => `${schema.titre || "Schéma réseau"} — dossier technique`;

/** Une date « 28/11/2026 », à l'heure du poste. */
export const dateCourte = (jour: Date): string =>
  `${String(jour.getDate()).padStart(2, "0")}/${String(jour.getMonth() + 1).padStart(2, "0")}/${jour.getFullYear()}`;

// --- Ce que chaque partie compte, pour la liste de la fenêtre ---

const estSwitch = (e: Equipement): boolean => e.type.startsWith("switch");
const reseauxConnus = (schema: Schema): SousReseau[] => planIp(schema).sousReseaux.filter((s) => s.reseau !== null);

/** Ce que la liste montre au bout de chaque partie (« 4, une par feuille », « 5 réseaux », « 3, datées »). */
export function compteDe(cle: CleSection, schema: Schema, annexes: Annexes): string {
  switch (cle) {
    case "garde":
      return "";
    case "schema": {
      const n = feuillesAImprimer(schema).length;
      return n > 1 ? `${n}, une par feuille` : "1";
    }
    case "adressage":
      return pluriel(reseauxConnus(schema).length, "réseau", "réseaux");
    case "vlan":
      return String(schema.vlans.length);
    case "inventaire":
      return pluriel(schema.equipements.length, "équipement");
    case "ports":
      return pluriel(schema.equipements.filter(estSwitch).length, "switch", "switchs");
    case "configs":
      return annexes.configs.length > 0 ? `${annexes.configs.length}, datées` : "0";
    case "fiches":
      return String(annexes.nombreFiches);
    case "diagnostic":
      return pluriel(diagnostiquer(schema).length, "point");
  }
}

// --- Les parties ---

/** Le nom du fichier image d'une page du schéma, dans le dossier Markdown (« images/schema-1.png »). */
export const fichierImage = (rang: number): string => `images/schema-${rang}.png`;

/** La plage utilisée d'un réseau, par le dernier octet : « .1 – .40 ». */
function plageUtilisee(s: SousReseau): string {
  const octets = s.lignes
    .map((l) => ipv4(l.adresse))
    .filter((n): n is number => n !== null)
    .map((n) => n % 256)
    .sort((a, b) => a - b);
  if (octets.length === 0) return "—";
  const premier = octets[0] as number;
  const dernier = octets[octets.length - 1] as number;
  return premier === dernier ? `.${premier}` : `.${premier} – .${dernier}`;
}

/** Le nom du VLAN d'un réseau (« Administration »), d'après les sous-réseaux déclarés dans les VLAN. */
function vlanDuReseau(schema: Schema, s: SousReseau): { numero: string; nom: string } {
  const declare = schema.vlans.find((v) => v.sousReseaux.some((r) => r.trim() === s.reseau));
  if (declare) return { numero: String(declare.numero), nom: declare.nom };
  const numero = s.vlans[0]?.split(" ")[0] ?? "";
  const vlan = schema.vlans.find((v) => String(v.numero) === numero);
  return { numero: numero || "—", nom: vlan?.nom ?? "" };
}

/** Une feuille par page du schéma ; le nom de la page en tête, s'il y en a plusieurs. */
function pagesDuSchema(schema: Schema): PageDossier[] {
  const feuilles = feuillesAImprimer(schema);
  return feuilles.map((feuille, rang) => ({
    section: "schema",
    titre: feuille.titre,
    blocs: [
      ...(feuilles.length > 1 ? [{ genre: "titre" as const, niveau: 3 as const, texte: feuille.titre }] : []),
      { genre: "image", fichier: fichierImage(rang + 1), titre: feuille.titre, page: feuille.page },
    ],
  }));
}

function adressage(schema: Schema): Bloc[] {
  const reseaux = reseauxConnus(schema);
  const blocs: Bloc[] = [];
  if (reseaux.length === 0) {
    blocs.push({ genre: "texte", texte: "Aucune adresse IPv4 avec son masque dans ce schéma.", discret: true });
  } else {
    blocs.push({
      genre: "tableau",
      entetes: ["Réseau", "VLAN", "Nom", "Passerelle", "Utilisées", "Équip."],
      lignes: reseaux.map((s) => {
        const vlan = vlanDuReseau(schema, s);
        const equipements = new Set(s.lignes.map((l) => l.equipement)).size;
        return [s.reseau ?? "", vlan.numero, vlan.nom, s.passerelles.join(", ") || "—", plageUtilisee(s), String(equipements)];
      }),
    });
  }
  const administrables = schema.equipements.filter((e) => e.gestion?.adresse || e.gestion?.interface);
  if (administrables.length > 0) {
    const vlansDeGestion = new Set(administrables.map((e) => e.gestion?.vlan).filter((v) => v !== undefined));
    const enTete = vlansDeGestion.size === 1 ? `Équipements administrables (VLAN ${[...vlansDeGestion][0]})` : "Équipements administrables";
    blocs.push({ genre: "titre", niveau: 3, texte: enTete });
    blocs.push({
      genre: "tableau",
      entetes: ["Équipement", "Type", "Adresse", "Page du schéma"],
      lignes: administrables.map((e) => [e.nom, definition(e.type).nom, adresseAffichee(e) || "—", pagesDeLEquipement(schema, e).map((p) => nomDeLaPage(schema, p)).join(", ")]),
    });
  }
  // Les passerelles : les sous-interfaces (un routeur sur un bâton) et les interfaces VLAN adressées, équipement par équipement.
  for (const e of schema.equipements) {
    const sousInterfaces = e.interfaces.filter((i) => (i.nature === "sous-interface" || i.nature === "vlan") && i.adresses.some((a) => a.adresse.trim()));
    if (sousInterfaces.length === 0) continue;
    const genre = sousInterfaces.every((i) => i.nature === "sous-interface") ? "sous-interfaces" : sousInterfaces.every((i) => i.nature === "vlan") ? "interfaces VLAN" : "interfaces";
    blocs.push({ genre: "titre", niveau: 3, texte: `Passerelles : ${genre} de ${e.nom}` });
    blocs.push({
      genre: "tableau",
      entetes: ["Interface", "VLAN", "Adresse", "Réseau"],
      lignes: sousInterfaces.flatMap((i) =>
        i.adresses
          .filter((a) => a.adresse.trim())
          .map((a) => {
            const vlan = vlanDeLInterface(i);
            const reseau = reseaux.find((s) => s.lignes.some((l) => l.equipement === e.id && l.adresse === a.adresse.trim()));
            return [i.nom, vlan, `${a.adresse}${a.prefixe !== undefined ? `/${a.prefixe}` : ""}`, reseau ? vlanDuReseau(schema, reseau).nom || (reseau.reseau ?? "") : "—"];
          }),
      ),
    });
  }
  return blocs;
}

/** Le VLAN d'une sous-interface ou d'une interface VLAN : son VLAN d'accès, sinon le numéro de son nom (« g0/1.20 », « Vlan20 »). */
function vlanDeLInterface(i: Interface): string {
  const champs = champsDe(i.vlan);
  if (champs.nonTague !== undefined) return String(champs.nonTague);
  const suffixe = /(?:\.|vlan\s*)(\d+)$/i.exec(i.nom)?.[1];
  return suffixe ?? "—";
}

function vlans(schema: Schema): Bloc[] {
  if (schema.vlans.length === 0) return [{ genre: "texte", texte: "Aucun VLAN déclaré dans ce schéma.", discret: true }];
  const ports = (numero: number) =>
    schema.equipements.reduce((n, e) => n + e.interfaces.filter((i) => i.vlan?.mode === "acces" && i.vlan.acces === numero).length, 0);
  return [
    {
      genre: "tableau",
      entetes: ["VLAN", "Nom", "Sous-réseaux", "Ports d'accès", "Description"],
      lignes: [...schema.vlans]
        .sort((a, b) => a.numero - b.numero)
        .map((v) => [String(v.numero), v.nom, v.sousReseaux.join(", ") || "—", String(ports(v.numero)), v.description ?? ""]),
    },
  ];
}

function inventaire(schema: Schema): Bloc[] {
  if (schema.equipements.length === 0) return [{ genre: "texte", texte: "Aucun équipement dans ce schéma.", discret: true }];
  const lieu = (e: Equipement) => [e.site, e.salle, e.baie].filter(Boolean).join(", ");
  return [
    {
      genre: "tableau",
      entetes: ["Équipement", "Type", "Modèle", "Adresse", "Emplacement", "Statut"],
      lignes: [...schema.equipements]
        .sort((a, b) => a.nom.localeCompare(b.nom, "fr"))
        .map((e) => [
          e.nom,
          `${definition(e.type).nom}${e.membres.length > 1 ? ` (stack ×${e.membres.length})` : ""}`,
          [e.fabricant, e.reference].filter(Boolean).join(" ") || "—",
          adresseAffichee(e) || "—",
          lieu(e) || "—",
          STATUTS.find((s) => s.valeur === e.statut)?.nom ?? "",
        ]),
    },
  ];
}

/** Ce qui est au bout du câble d'une interface : « SW-Étage1 Gi1/0/1 ». */
function reliee(schema: Schema, e: Equipement, i: Interface): string {
  return liensDeLInterface(schema, e.id, i.id)
    .map((l) => (l.a.equipement === e.id && l.a.interface === i.id ? l.b : l.a))
    .map((bout) => {
      const autre = equipementDe(schema, bout.equipement);
      const port = autre?.interfaces.find((x) => x.id === bout.interface);
      return [autre?.nom, port?.nom].filter(Boolean).join(" ");
    })
    .join(", ");
}

function modeDe(i: Interface): string {
  if (!i.vlan) return "—";
  const { nonTague, tagues } = champsDe(i.vlan);
  if (i.vlan.mode === "acces") return nonTague !== undefined ? `Accès ${nonTague}` : "Accès";
  const nom = i.vlan.mode === "trunk" ? "Trunk" : "Hybride";
  return [nom, nonTague !== undefined ? `natif ${nonTague}` : "", tagues ? `T ${tagues}` : ""].filter(Boolean).join(" · ");
}

function ports(schema: Schema): Bloc[] {
  const switchs = schema.equipements.filter(estSwitch);
  if (switchs.length === 0) return [{ genre: "texte", texte: "Aucun switch dans ce schéma.", discret: true }];
  return switchs.flatMap<Bloc>((e) => {
    const physiques = e.interfaces.filter((i) => i.nature === "physique");
    // Les ports utiles d'abord : reliés, réglés ou décrits ; les autres se comptent.
    const utiles = physiques.filter((i) => i.vlan || i.description || liensDeLInterface(schema, e.id, i.id).length > 0);
    const libres = physiques.length - utiles.length;
    return [
      { genre: "titre", niveau: 3, texte: `${e.nom}${e.reference ? ` (${e.reference})` : ""}` },
      utiles.length === 0
        ? { genre: "texte", texte: "Aucun port relié ni réglé.", discret: true }
        : {
            genre: "tableau",
            entetes: ["Port", "Mode", "Relié à", "Description"],
            lignes: utiles.map((i) => [i.nom, modeDe(i), reliee(schema, e, i) || "—", i.description ?? (i.admin === "desactive" ? "Désactivé" : "")]),
          },
      ...(libres > 0 ? [{ genre: "texte" as const, texte: `${pluriel(libres, "autre port libre", "autres ports libres")}.`, discret: true }] : []),
    ];
  });
}

function configs(schema: Schema, lues: readonly ConfigLue[]): Bloc[] {
  if (lues.length === 0) return [{ genre: "texte", texte: "Aucune configuration jointe aux équipements de ce schéma.", discret: true }];
  return lues.flatMap<Bloc>((c) => [
    { genre: "titre", niveau: 3, texte: `${equipementDe(schema, c.equipement)?.nom ?? c.equipement} — ${c.config.libelle}` },
    { genre: "texte", texte: `Jointe le ${dateDeLaConfig(c.config.le)}.`, discret: true },
    { genre: "code", texte: c.texte },
  ]);
}

/** « 28/11/2026, 14:02 » d'un horodatage ISO ; tel quel s'il ne se lit pas. */
function dateDeLaConfig(le: string): string {
  const jour = new Date(le);
  if (Number.isNaN(jour.getTime())) return le;
  return `${dateCourte(jour)}, ${String(jour.getHours()).padStart(2, "0")}:${String(jour.getMinutes()).padStart(2, "0")}`;
}

function diagnostic(schema: Schema): Bloc[] {
  const constats = diagnostiquer(schema);
  if (constats.length === 0) return [{ genre: "texte", texte: "Rien à signaler : le diagnostic ne trouve aucun point à vérifier.", discret: true }];
  const niveau = { erreur: "Erreur", avertissement: "À vérifier", manque: "Manque" } as const;
  return [{ genre: "liste", elements: constats.map((c) => `${niveau[c.niveau]} : ${c.message}`) }];
}

// --- Le dossier ---

/** Les parties cochées, dans l'ordre choisi ; la page de garde, si elle est cochée, reste en tête. */
export function partiesRetenues(sections: readonly ChoixSection[]): CleSection[] {
  const cochees = sections.filter((s) => s.coche).map((s) => s.cle);
  return cochees.includes("garde") ? ["garde", ...cochees.filter((c) => c !== "garde")] : cochees;
}

/** Les pages du dossier, dans l'ordre : chaque partie commence une page ; les pages du schéma en prennent une chacune. */
export function composerDossier(schema: Schema, reglages: Reglages, annexes: Annexes): PageDossier[] {
  const parties = partiesRetenues(reglages.sections);
  const numerotees: CleSection[] = parties.filter((c) => c !== "garde");
  const numero = (cle: CleSection) => numerotees.indexOf(cle) + 1;
  const entete = (cle: CleSection): string => {
    const nom = cle === "fiches" ? "Annexe : fiches liées" : NOMS_SECTIONS[cle];
    return `${numero(cle)}. ${nom}`;
  };
  const pages: PageDossier[] = [];
  for (const cle of parties) {
    switch (cle) {
      case "garde":
        pages.push({
          section: "garde",
          titre: "Garde",
          blocs: [
            { genre: "titre", niveau: 1, texte: reglages.titre.trim() || titreParDefaut(schema) },
            ...(reglages.sousTitre.trim() ? [{ genre: "texte" as const, texte: reglages.sousTitre.trim() }] : []),
            ...(reglages.auteur.trim() ? [{ genre: "texte" as const, texte: reglages.auteur.trim() }] : []),
            { genre: "texte", texte: reglages.date, discret: true },
          ],
        });
        if (numerotees.length > 0) {
          pages.push({
            section: "garde",
            titre: "Sommaire",
            blocs: [
              { genre: "titre", niveau: 2, texte: "Sommaire" },
              { genre: "liste", numerotee: true, elements: numerotees.map((c) => (c === "fiches" ? "Annexe : fiches liées" : NOMS_SECTIONS[c])) },
            ],
          });
        }
        break;
      case "schema": {
        const feuilles = pagesDuSchema(schema);
        feuilles.forEach((p, rang) => {
          // Le numéro de la partie se dit sur sa première page.
          if (rang === 0) p.blocs.unshift({ genre: "titre", niveau: 2, texte: entete("schema") });
          pages.push(p);
        });
        break;
      }
      case "fiches": {
        const blocs: Bloc[] = [{ genre: "titre", niveau: 2, texte: entete("fiches") }];
        if (annexes.fiches.length === 0) blocs.push({ genre: "texte", texte: "Aucune fiche ne cite ce schéma.", discret: true });
        pages.push({ section: "fiches", titre: NOMS_SECTIONS.fiches, blocs });
        for (const fiche of annexes.fiches) {
          pages.push({
            section: "fiches",
            titre: fiche.titre,
            blocs: [{ genre: "titre", niveau: 3, texte: fiche.titre }, { genre: "markdown", texte: fiche.corps }],
          });
        }
        break;
      }
      default: {
        const contenu =
          cle === "adressage"
            ? adressage(schema)
            : cle === "vlan"
              ? vlans(schema)
              : cle === "inventaire"
                ? inventaire(schema)
                : cle === "ports"
                  ? ports(schema)
                  : cle === "configs"
                    ? configs(schema, annexes.configs)
                    : diagnostic(schema);
        pages.push({ section: cle, titre: NOMS_SECTIONS[cle], blocs: [{ genre: "titre", niveau: 2, texte: entete(cle) }, ...contenu] });
      }
    }
  }
  return pages;
}

/** Les images que le dossier montre : une par page du schéma, dans l'ordre. */
export const imagesDuDossier = (pages: readonly PageDossier[]): { fichier: string; titre: string; page: string }[] =>
  pages.flatMap((p) => p.blocs.flatMap((b) => (b.genre === "image" ? [{ fichier: b.fichier, titre: b.titre, page: b.page }] : [])));

// --- Le texte Markdown ---

/** La ligne d'un saut de page, comme l'écrit kyfRev (PageMarks) : seule la mise en pages la lit. */
export const SAUT_DE_PAGE = "<!-- kyfrev saut-de-page -->";

/** Le texte d'une cellule : sur une ligne, sans barre qui couperait le tableau. */
const cellule = (texte: string): string => texte.replace(/\r?\n/g, " ").replace(/\|/g, "\\|").trim() || " ";

/** Un texte ordinaire : ce qui ferait une balise ou une mise en forme est protégé. */
const texteSur = (texte: string): string => texte.replace(/([\\`*_[\]<>#|])/g, "\\$1");

/** Une barrière de code plus longue que toute suite d'accents graves du texte. */
function barriere(texte: string): string {
  const plusLongue = Math.max(2, ...[...texte.matchAll(/`+/g)].map((m) => m[0].length));
  return "`".repeat(plusLongue + 1);
}

function blocEnMarkdown(b: Bloc): string {
  switch (b.genre) {
    case "titre":
      return `${"#".repeat(b.niveau)} ${texteSur(b.texte)}`;
    case "texte":
      return b.discret ? `*${texteSur(b.texte)}*` : texteSur(b.texte);
    case "liste":
      return b.elements.map((e, rang) => `${b.numerotee ? `${rang + 1}.` : "-"} ${texteSur(e)}`).join("\n");
    case "tableau":
      return [
        `| ${b.entetes.map(cellule).join(" | ")} |`,
        `| ${b.entetes.map(() => "---").join(" | ")} |`,
        ...b.lignes.map((l) => `| ${l.map(cellule).join(" | ")} |`),
      ].join("\n");
    case "image":
      return `![${texteSur(b.titre)}](${b.fichier})`;
    case "code": {
      const fin = barriere(b.texte);
      return `${fin}text\n${b.texte.replace(/\r\n/g, "\n").replace(/\n+$/, "")}\n${fin}`;
    }
    case "markdown":
      return b.texte.replace(/\r\n/g, "\n").trim();
  }
}

/** Le dossier en Markdown : les pages séparées par un saut de page, les images par leur chemin relatif. */
export function dossierEnMarkdown(pages: readonly PageDossier[]): string {
  return `${pages.map((p) => p.blocs.map(blocEnMarkdown).join("\n\n")).join(`\n\n${SAUT_DE_PAGE}\n\n`)}\n`;
}

// --- L'aperçu : des feuilles A4 ---

/** La place d'une feuille A4 de l'aperçu, en lignes de texte. Une estimation : l'impression fait ses propres pages. */
const LIGNES_PAR_FEUILLE = 46;

const hauteurDe = (b: Bloc): number => {
  switch (b.genre) {
    case "titre":
      return b.niveau === 1 ? 4 : 3;
    case "texte":
      return 1 + Math.floor(b.texte.length / 110);
    case "liste":
      return b.elements.length;
    case "tableau":
      return 2 + b.lignes.length;
    case "image":
      return LIGNES_PAR_FEUILLE - 6;
    case "code":
      return 2 + b.texte.split("\n").length;
    case "markdown":
      return b.texte.split("\n").length;
  }
};

/** Une feuille de l'aperçu : ses blocs, et la page du dossier d'où elle vient. */
export type FeuilleApercu = { section: CleSection; titre: string; blocs: Bloc[] };

/**
 * Les feuilles de l'aperçu : chaque page du dossier en fait une, ou plus si elle déborde ; un tableau trop long se coupe
 * entre deux lignes et répète son en-tête. Le compte est une estimation : la fenêtre « Imprimer » montre les vraies.
 */
export function feuillesDeLApercu(pages: readonly PageDossier[]): FeuilleApercu[] {
  const feuilles: FeuilleApercu[] = [];
  for (const page of pages) {
    let courante: FeuilleApercu = { section: page.section, titre: page.titre, blocs: [] };
    let reste = LIGNES_PAR_FEUILLE;
    const nouvelle = () => {
      feuilles.push(courante);
      courante = { section: page.section, titre: page.titre, blocs: [] };
      reste = LIGNES_PAR_FEUILLE;
    };
    for (const bloc of page.blocs) {
      if (bloc.genre === "tableau" && hauteurDe(bloc) > reste) {
        let lignes = bloc.lignes;
        while (lignes.length > 0) {
          if (reste < 4) nouvelle();
          const prises = lignes.slice(0, Math.max(1, reste - 2));
          courante.blocs.push({ ...bloc, lignes: prises });
          reste -= 2 + prises.length;
          lignes = lignes.slice(prises.length);
          if (lignes.length > 0) nouvelle();
        }
        continue;
      }
      const hauteur = Math.min(hauteurDe(bloc), LIGNES_PAR_FEUILLE);
      if (hauteur > reste && courante.blocs.length > 0) nouvelle();
      courante.blocs.push(bloc);
      reste -= hauteur;
    }
    feuilles.push(courante);
  }
  return feuilles;
}

/** Le nom court d'une vignette : « Garde », « Schéma 1 », « Adressage »… */
export function nomDeVignette(feuilles: readonly FeuilleApercu[], rang: number): string {
  const f = feuilles[rang];
  if (!f) return "";
  const courts: Record<CleSection, string> = {
    garde: "Garde",
    schema: "Schéma",
    adressage: "Adressage",
    vlan: "VLAN",
    inventaire: "Inventaire",
    ports: "Ports",
    configs: "Config.",
    fiches: "Annexe",
    diagnostic: "Diagnostic",
  };
  if (f.section === "garde") return f.titre === "Sommaire" ? "Sommaire" : "Garde";
  const memes = feuilles.slice(0, rang + 1).filter((x) => x.section === f.section).length;
  const total = feuilles.filter((x) => x.section === f.section).length;
  return total > 1 ? `${courts[f.section]} ${memes}` : courts[f.section];
}

/** Déplace une partie d'un cran (au clavier, Alt+flèche) ou à une place (glissée) ; l'ordre se garde tel quel sinon. */
export function deplacerSection(sections: readonly ChoixSection[], depuis: number, vers: number): ChoixSection[] {
  const copie = [...sections];
  if (depuis < 0 || depuis >= copie.length || vers < 0 || vers >= copie.length || depuis === vers) return copie;
  const [pris] = copie.splice(depuis, 1);
  if (pris) copie.splice(vers, 0, pris);
  return copie;
}


// --- La sortie ---

/** L'image PNG d'une page du schéma tournée d'un quart de tour : en paysage sur une feuille en portrait. */
async function enPngTourne(svg: string): Promise<Uint8Array> {
  const image = new Image();
  image.src = `data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`;
  await image.decode();
  const echelle = echelleImpression(image.width, image.height);
  const largeur = Math.round(image.width * echelle);
  const hauteur = Math.round(image.height * echelle);
  const toile = document.createElement("canvas");
  toile.width = hauteur;
  toile.height = largeur;
  const contexte = toile.getContext("2d");
  if (!contexte) throw new Error("dessin impossible");
  contexte.fillStyle = "#ffffff";
  contexte.fillRect(0, 0, toile.width, toile.height);
  // Un quart de tour vers la droite : le haut du schéma regarde le bord droit de la feuille.
  contexte.translate(toile.width, 0);
  contexte.rotate(Math.PI / 2);
  contexte.drawImage(image, 0, 0, largeur, hauteur);
  const blob = await new Promise<Blob | null>((ok) => toile.toBlob(ok, "image/png"));
  if (!blob) throw new Error("image vide");
  return new Uint8Array(await blob.arrayBuffer());
}

/** Une image plus large que haute tourne, en paysage ; une image en hauteur reste droite. */
const plusLarge = (svg: string): boolean => {
  const { largeur, hauteur } = dimensionsSvg(svg);
  return largeur > hauteur;
};

/**
 * Enregistre le dossier : les images des pages du schéma (claires, assez fines pour le papier ; tournées en paysage pour le
 * PDF si on le veut), puis l'application fait le reste. Pour une page web ou un dossier Markdown, le dossier où l'écrire se
 * demande d'abord ; rien n'est écrit si on y renonce. Rend ce qu'il faut dire, ou rien.
 */
export async function enregistrerDossier(
  schema: Schema,
  vue: Vue | undefined,
  reglages: Reglages,
  annexes: Annexes,
  format: FormatDossier,
  sens: SensSchema,
): Promise<string | null> {
  const pages = composerDossier(schema, reglages, annexes);
  const titre = reglages.titre.trim() || titreParDefaut(schema);
  let dossier = "";
  if (format !== "pdf") {
    const choisi = await api.choisirDossier(format === "web" ? "Dossier où enregistrer la page web du dossier technique" : "Dossier où enregistrer le dossier technique");
    if (!choisi) return null;
    dossier = choisi;
  }
  const images: [string, Uint8Array][] = [];
  await chargerImages(schema);
  for (const image of imagesDuDossier(pages)) {
    const svg = svgAutonome(schema, vue, image.page);
    const tourne = format === "pdf" && sens === "paysage" && plusLarge(svg);
    images.push([image.fichier, tourne ? await enPngTourne(svg) : await enPng(svg, echelleImpression)]);
  }
  return api.dossierTechnique(format, dossier, titre, dossierEnMarkdown(pages), images);
}
